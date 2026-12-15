using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.BS3D
{
    /// <summary>
    /// Everything it takes to draw balls: the procedural sphere LODs and the
    /// <see cref="InstancedModelRenderer"/>s built on them with every figure of the balls' look, the
    /// (type × LOD) instance buckets each of which becomes exactly one <c>DrawInstancedPrimitives</c> call, and
    /// the one walk that issues them. It stood in all three executables — the Testbed's and the Game's
    /// <c>LoadContent</c>, the map editor's, with the bucket bookkeeping written out a fourth time inside
    /// <c>Testbed.cs</c> alone — until #76.
    /// <para>
    /// <b>The invariant this type exists to protect: every ball is visited exactly once per frame.</b> The
    /// occlusion ease, the attach glide and the ripple all advance state that lives on the ball itself
    /// (<c>Prazsky.BS3D.Physics.PhysicsBall</c>), so a second visit advances them twice — the shading eases at
    /// double speed, a landing ball's glide collapses in half the time, and the ripple runs through the cluster
    /// too fast — while a missed visit freezes them. Neither fails loudly. So the walk itself is not the
    /// caller's to write: <see cref="BeginFrame"/> is the only way to obtain a <see cref="BallDrawFrame"/>, and
    /// it resets the buckets on the way; the walk over a hanging cluster is
    /// <c>Prazsky.BS3D.Physics.ClusterCollector.Collect</c>'s and the walk over a static map is
    /// <see cref="BallDrawFrame.AddMap(BallsMap, Vector3)"/>'s. <see cref="BeginFrame"/> also refuses to open a second frame
    /// before <see cref="Draw"/> has closed the first, which is exactly the shape of the double-advance bug.
    /// </para>
    /// <para>
    /// <b>And the ambient-occlusion direction cannot be handed over undivided, because there is no code path
    /// that produces one.</b> <see cref="OcclusionTarget"/> is the only way to build the vector the shader
    /// reads, and it divides by <see cref="MAX_OCCLUDERS"/> inside itself. That direction arrives as a
    /// <i>sum</i> of unit vectors, one per occupied neighbour, so raw it is up to twelve times too long: the
    /// shader's dot against it then saturates over most of the ball and every surface ball wears a hard-edged
    /// black crescent instead of the soft inward shading that makes a cluster read as one body rather than a
    /// heap of spheres. The Game shipped without the division and it cost the cluster its whole look — the
    /// history is under "The ambient-occlusion direction" in docs/game-session.md. Paraphrased rather than
    /// quoted on purpose: a verbatim quotation of another file is one more thing that can drift out of step
    /// with it.
    /// </para>
    /// <para>
    /// <b>A caller with no physics is a first-class caller.</b> The map editor has no bodies, no pulse clock of
    /// the balls' own and no ripple: it hands its <see cref="BallsMap"/> to
    /// <see cref="BallDrawFrame.AddMap(BallsMap)"/>, passes its own scene clock to <see cref="Draw"/>, and constructs
    /// this with <c>ripples: false</c>. Nothing about the look is conditional on having a simulation — which is
    /// the point, since the whole reason that editor draws balls at all is that a map should look there the way
    /// it will play.
    /// </para>
    /// <para>
    /// <b>What deliberately stayed with the callers.</b> The <i>magazine</i>: the loaded queue goes through
    /// <see cref="BallDrawFrame.Add"/> like every other ball — asking for <c>still</c>, which is the one thing
    /// about it this type does know (#252: a loaded round must not breathe, and the pulse is a per-renderer
    /// uniform, so that has to be a draw of its own rather than a value on the instance) — but which colours are
    /// loaded, where the bore puts them (<see cref="BorePose"/>) and the Game's transmute cross-fade are three
    /// different questions and none of them is this type's. <i>Sky-lit enrolment</i>: <see cref="Renderers"/> is exposed for it and nothing
    /// else, for the reason <see cref="SkyLightRig"/> gives at length — which renderers take part is each
    /// executable's own list with its own reasons. And <i>where in the frame</i> the balls are drawn, which is
    /// load-bearing in all three (over the opaque scene, under the trails and the glass) and is why
    /// <see cref="Draw"/> is a separate call from the collection rather than folded into it.
    /// </para>
    /// <para>
    /// <b>Where the look stands (#1313).</b> This file holds the frame's machinery and the look every ball shares.
    /// The styles' figures, with <see cref="ShadingOf"/> and the method that hands them to the shader, are in
    /// <c>BallRenderSet.Styles.cs</c>; each special kind's figures, draw and store are in
    /// <c>BallRenderSet.&lt;Kind&gt;.cs</c>, named as the shader's parts in <c>Shaders/InstancedModel</c> are.
    /// </para>
    /// </summary>
    public sealed partial class BallRenderSet : IDisposable
    {
        #region The ball types and the LOD ladder

        /// <summary>
        /// How many ball colours there are: red/green/blue/white plus cyan/magenta/yellow/black, and since
        /// #152 orange/brown/silver/navy/olive. It sizes the instance buckets, bounds the draw walk, and is
        /// what a caller counting balls per colour wants (the Game's live census). The count itself is
        /// <see cref="BallTypes.Count"/>, derived from the enum — this used to be a hand-pinned
        /// <c>const (int)BallType.Type8</c>, and a member added without repointing it existed in logic and
        /// physics but was silently never drawn. Every consumer sizes, bounds or wraps at runtime, so
        /// nothing needed the compile-time constant.
        /// </summary>
        public static readonly int TYPE_COUNT = BallTypes.Count;

        /// <summary>
        /// The drawn radius. The same <see cref="Constants.HALF"/> that
        /// <c>Prazsky.BS3D.Physics.BallsConstraintsBuilder.BALL_RADIUS</c> is, from the same place, so the
        /// sphere that is drawn and the sphere that collides cannot disagree — the map editor used to spell this
        /// out with a comment saying as much, having no physics assembly to ask.
        /// </summary>
        public const float BALL_RADIUS = Constants.HALF;

        //Procedurally generated sphere LODs, finest first: {slices, stacks}. Per-pixel lighting shades even the
        //coarse levels smoothly, so only the SILHOUETTE reveals the polygons - which is the one thing the ladder
        //below is calibrated against, and the only thing worth calibrating it against.
        //
        //Stacks are half the slices throughout, which is the balanced ratio and not a saving made by eye: slices
        //divide 360 degrees around the equator while stacks divide 180 from pole to pole, so equal angular steps
        //want stacks = slices / 2. It matters because BOTH bound the silhouette - a sphere's outline is a full
        //circle whose left and right extremes fall on slice boundaries and whose top and bottom fall on stack
        //boundaries - so at this ratio one number (the slice count) describes the whole outline. The ladder this
        //replaced ran 4:3 ({32,24}, {16,12}, {10,7}), which spent a third more triangles on stacks that were
        //already finer than the slices they were paired with.
        private static readonly int[,] LOD_RESOLUTIONS = { { 64, 32 }, { 40, 20 }, { 24, 12 }, { 14, 7 } };

        /// <summary>
        /// How far a level's silhouette may fall short of a true circle before the next finer one is used, in
        /// <b>display</b> pixels. It is the whole of the ladder's calibration: every threshold below is derived
        /// from it and from the slice counts above, so there is no second table of distances to drift out of step
        /// with the meshes.
        /// <para>
        /// A polygonal outline sags off the circle it approximates by <c>r · (1 − cos(π / slices))</c> at the
        /// middle of each segment, which projects to <c>projectedRadius · (1 − cos(π / slices))</c> pixels
        /// whatever the distance and the lens — so a budget in pixels is the natural form, and the thresholds
        /// come out of inverting it.
        /// </para>
        /// <para>
        /// <b>Calibrated against the defect it fixes.</b> The ladder this replaced was keyed on raw camera
        /// distance with its coarsest level (10 slices) covering everything past 30 units, and the Game's play
        /// camera stands 33 out — so <i>every</i> ball in a played level was drawn at the coarsest mesh
        /// available. Measured on a 1616×939 window that is a projected radius of ~18 px and a sag of
        /// <b>0.88 px</b>, which is plainly faceted on screen: the outlines break into countable straight runs
        /// and the dark balls on the cluster's edge show corners against the sky. 0.35 is 2.5× inside that, with
        /// the margin deliberate — faceting is a <i>systematic</i> deviation the eye follows along an edge
        /// rather than isolated noise, so it is noticed well below the threshold where a single pixel of error
        /// would be.
        /// </para>
        /// </summary>
        private const float SILHOUETTE_BUDGET_PIXELS = 0.35f;

        /// <summary>How many mesh resolutions there are. Derived from <c>LOD_RESOLUTIONS</c>, so adding a row
        /// to that table is the whole of adding a level — the thresholds follow from it.</summary>
        public static readonly int LodCount = LOD_RESOLUTIONS.GetLength(0);

        /// <summary>How many slices round its axis the sphere of level <paramref name="lod"/> has (the finest is 0).</summary>
        public static int SphereSlices(int lod) => LOD_RESOLUTIONS[lod, 0];

        /// <summary>
        /// The projected ball radius, in display pixels, at or above which each level is used — one fewer than
        /// there are levels, the coarsest covering everything smaller.
        /// <para>
        /// Entry <c>i</c> is the largest projected radius at which level <c>i + 1</c> is still inside
        /// <see cref="SILHOUETTE_BUDGET_PIXELS"/>: a ball is drawn at level <c>i</c> exactly when the next
        /// coarser level would no longer do. That is why this is derived and not written out — it is a statement
        /// about <c>LOD_RESOLUTIONS</c>, and a hand-written copy of it would go stale the first time a row of
        /// that table moved. With the table above it comes out at {113.5, 40.9, 14.0}.
        /// </para>
        /// </summary>
        private static readonly float[] LOD_MIN_PIXEL_RADIUS = AdequateUpTo(LOD_RESOLUTIONS);

        /// <summary>
        /// The largest projected radius, in display pixels, at which a sphere of this many slices still keeps
        /// its silhouette sag inside <see cref="SILHOUETTE_BUDGET_PIXELS"/>. Skips the finest level: nothing is
        /// ever chosen for being too big for level 0, which covers everything above the last threshold.
        /// </summary>
        private static float[] AdequateUpTo(int[,] resolutions)
        {
            float[] limits = new float[resolutions.GetLength(0) - 1];

            for (int lod = 0; lod < limits.Length; lod++)
            {
                //The NEXT level down is the one whose adequacy this threshold is about
                int slices = resolutions[lod + 1, 0];

                limits[lod] = SILHOUETTE_BUDGET_PIXELS / (1f - MathF.Cos(MathF.PI / slices));
            }

            return limits;
        }

        #endregion

        #region The look

        /// <summary>
        /// Diffuse reflectance of the ball material, multiplying both pattern colours. It used to be a flat 1 —
        /// a surface that reflects every photon that reaches it, which nothing real does; white vinyl manages
        /// about this. In gamma space dropping it muted the colours, which is why it was raised in the first
        /// place, but that was the wrong composition talking: in linear light this scales radiance evenly and
        /// takes the glare off without touching the hue or the saturation. The one number to nudge if the balls
        /// want to be darker or lighter still.
        /// <para>
        /// The map editor was drawing at a flat 1 — twice the game's — while its own section comment said the
        /// balls are drawn exactly as the game draws them. That was drift, and hoisting ends it.
        /// </para>
        /// </summary>
        private const float ALBEDO = 0.5f;

        //Beach-ball pattern (concept art in issue #43): five gores in the type colour, each narrower than the
        //three the ball started out with, separated by narrower white ones, plus a white polar disc.
        private const int PATTERN_GORES = 5;

        /// <summary>
        /// How much of its own colour a ball radiates. Kept well under 1: the ball should read as lit from
        /// within, not as a lamp — past about a third it stops looking like a glowing object and starts looking
        /// like an unlit one with the brightness turned up, because the shading that gives it its shape gets
        /// drowned out. Since #303 the <b>resting</b> part of this follows the occlusion in the shader (see
        /// <c>BallEmission</c> in InstancedModel.fx): added flat, it was a floor under the whole pile that no
        /// amount of AO could take the cluster below, and the single biggest reason burial did not read.
        /// </summary>
        private const float EMISSION = 0.5f;

        /// <summary>How much light passes through the shell from a source behind the ball.</summary>
        private const float TRANSLUCENCY = 0.35f;

        /// <summary>
        /// How wide one cell of the dissolve's dither is, in <b>display</b> pixels — the blocks a ball being
        /// re-coloured goes away in, and the ones the landing preview's ghost is cut into. The shader wants it in
        /// target pixels, which the draw converts to by multiplying by <see cref="SupersampleFactor"/>.
        /// <para>
        /// A block of the screen and not a cube of the world, which is the whole point: cells in the ball's own
        /// object space turn with it and take its perspective, so they read as lumpy three-dimensional mottling
        /// of the surface rather than as pixelation of the picture, which is what the effect is saying.
        /// </para>
        /// <para>
        /// One display pixel — the literal floor, and it survives the resolve because every target sample
        /// inside one display pixel decides alike (that is what multiplying by the supersample factor buys).
        /// </para>
        /// <para>
        /// <b>It was three, on the argument that one would read as a haze or a film grain</b> — as the ball
        /// being <i>faint</i>, which is the reading the dither was chosen over a transparency to avoid. Played
        /// rather than reasoned about, that came out the other way round: at three the blocks are coarse
        /// enough to read as a <i>mosaic laid over</i> the ball instead of as the ball resolving, and the
        /// author asked for a cell that matches a monitor pixel. The old prediction is kept here because it is
        /// the thing to re-test if the transition ever stops reading as pixels at all — it is a claim about
        /// how a display size looks, and the display is what decides it.
        /// </para>
        /// </summary>
        private const float DISSOLVE_DISPLAY_PIXELS = 1f;

        /// <summary>
        /// A resting human heart, near enough. Slow on purpose — a fast pulse reads as an alarm rather than as
        /// something alive and calm.
        /// </summary>
        private const float PULSE_BEATS_PER_SECOND = 1.1f;

        /// <summary>
        /// World units one beat spans as it travels up the cluster. Comparable to the height of a full map, so
        /// a beat is visibly a wave crossing the structure rather than a uniform flash.
        /// </summary>
        private const float PULSE_WAVELENGTH = 14f;

        //Up the cluster, and the beat's phase is offset by position along it, which is what makes it read as a
        //wave passing through rather than as every ball flashing together.
        private static readonly Vector3 PULSE_DIRECTION = Vector3.Up;

        /// <summary>
        /// How deep the resting heartbeat swings where the cluster has nothing else to say with its own light.
        /// </summary>
        private const float PULSE_DEPTH_RESTING = 0.55f;

        /// <summary>
        /// How deep it swings where the ripple runs. Turned down from <see cref="PULSE_DEPTH_RESTING"/> once
        /// the ripple arrived: the cluster then has <i>two</i> things to say with its own light, and a breath
        /// that swings over half the emission drowns out the wave that runs through it on every landing. The
        /// breath is the idle state and should read as one — alive, but waiting — and the ripple is the event.
        /// <para>
        /// It is chosen by the <c>ripples</c> constructor flag rather than passed in, so the two cannot be got
        /// half-right: nobody can switch the wave on and leave the breath loud enough to hide it. The Testbed
        /// and the map editor have no ripple and keep the resting depth, which is what they drew before.
        /// </para>
        /// </summary>
        private const float PULSE_DEPTH_RIPPLING = 0.38f;

        /// <summary>
        /// How hard a ball flares as the ripple reaches it, as a multiple of its own colour at full peak. Over
        /// <c>GLARE_THRESHOLD</c> on purpose, so a lit ball blooms — that is what makes the wave read as light
        /// travelling through the cluster rather than as the balls changing shade.
        /// <para>
        /// <b>But only just over</b>, and that is the whole tuning problem here. The number of balls the wave
        /// has lit at once grows as the square of how far it has got, so a few hops in it is not one bright ball
        /// but a hundred of them — and at 1.1 that flooded the glare's bright pass, whose six streak arms then
        /// overlapped into a wash and, added before the ACES curve, blew the entire frame white for a frame. It
        /// measured as a single sample at 174 mean brightness against a 137 baseline, and it looked like a
        /// rendering fault rather than an effect.
        /// </para>
        /// </summary>
        private const float RIPPLE_STRENGTH = 0.85f;

        #endregion

        #region Neighbour-based ambient occlusion (issue #40)

        /// <summary>
        /// The most occluders a ball can have: the 12 touching neighbour cells — 4 on its own level and up to 4
        /// on each adjacent one. It is the <i>divisor</i> that makes the occlusion direction a direction and the
        /// occluder count a fraction, and <see cref="BallsMap.CountOccupiedNeighbors"/> examines exactly these
        /// twelve cells and no more, so the count it returns cannot exceed this.
        /// <para>
        /// That is why the count is <b>not</b> clamped here. The Game clamped it (<c>Math.Min(occluders,
        /// MAX_BALL_OCCLUDERS)</c>) and the Testbed and the map editor did not; the clamp can never bind, and a
        /// clamp that can never bind reads as a warning that the counter is not to be trusted — which invites
        /// the next reader to adjust the divisor instead. Both facts live in one place now: the counter's
        /// contract, and this figure.
        /// </para>
        /// </summary>
        public const int MAX_OCCLUDERS = 12;

        /// <summary>
        /// How dark a ball with a full first shell gets: its lighting is scaled down by up to this fraction.
        /// The whole of the occlusion until #303 — and the whole of the owner's report there: the twelve
        /// touching cells are all the count can see, so a ball one layer under the surface and one in the
        /// dead centre of the cluster read identically, and nothing past the first shell ever got darker.
        /// </summary>
        private const float OCCLUSION_STRENGTH = 0.55f;

        /// <summary>
        /// How much further burial takes it (#303): the W channel drops another this-much between a ball
        /// touching air and one <see cref="AirDepthField.MAX_DEPTH"/> shells in, so the factor bottoms out at
        /// <c>1 − OCCLUSION_STRENGTH − OCCLUSION_DEPTH_STRENGTH</c> = 0.10 — dark enough that depth finally
        /// reads, short enough of zero that a buried ball is still a ball rather than a hole.
        /// <para>
        /// <b>Mirrored in the shader</b> as <c>OcclusionFirstShellFloor</c>/<c>OcclusionDepthStrength</c>
        /// (InstancedModel.fx), which read the burial back out of W to pull the key light down — the two
        /// sides are one contract, and changing either alone reads wrong everywhere at once.
        /// </para>
        /// </summary>
        private const float OCCLUSION_DEPTH_STRENGTH = 0.35f;

        /// <summary>
        /// What a ball with nothing packed around it carries — a shot in flight, a released ball on its way
        /// down, a ball loaded in the barrel. The same value as
        /// <c>Prazsky.BS3D.Physics.PhysicsBall.UNOCCLUDED</c>, which is its twin in the physics assembly's
        /// vector space; there is nothing to keep in step because there is nothing in it but zeroes and a one.
        /// </summary>
        public static readonly Vector4 UNOCCLUDED = new(0f, 0f, 0f, 1f);

        /// <summary>
        /// The occlusion a ball's surroundings call for: XYZ the direction its occluders lie in, W how much
        /// light reaches it at all. <b>The one place either is derived</b>, and the reason it is a method rather
        /// than four lines at each of three call sites is the trap in the class remarks — the direction arrives
        /// as a <i>sum</i> of unit vectors, one per occupied neighbour, and the shader wants a direction with a
        /// weight. Nothing else can build this vector, so nothing else can forget to divide it.
        /// </summary>
        /// <param name="occluders">Occupied neighbouring cells, straight from
        /// <see cref="BallsMap.CountOccupiedNeighbors"/>. At most <see cref="MAX_OCCLUDERS"/> by that method's
        /// construction.</param>
        /// <param name="occluderDirectionSum">The sum of the unit vectors pointing at them, from the same call.
        /// Undivided — dividing it is this method's whole job.</param>
        /// <param name="airDepth">How many shells of balls stand between this cell and open air, from
        /// <see cref="AirDepthField.DepthAt"/> — the burial the neighbour count saturates too early to see
        /// (#303). Zero for every surface ball, so the first shell's own term is untouched by it.</param>
        public static Vector4 OcclusionTarget(int occluders, Vector3 occluderDirectionSum, int airDepth) =>
            new(occluderDirectionSum / MAX_OCCLUDERS,
                1f - OCCLUSION_STRENGTH * occluders / MAX_OCCLUDERS
                   - OCCLUSION_DEPTH_STRENGTH * Math.Min(airDepth, AirDepthField.MAX_DEPTH)
                       / (float)AirDepthField.MAX_DEPTH);

        //The burial field the static-map walk reads (#303), owned here so AddMap allocates nothing per call;
        //the hanging cluster's twin lives on ClusterCollector, which owns the walk over the physics array.
        private readonly AirDepthField _mapAirDepth = new();

        internal AirDepthField MapAirDepth => _mapAirDepth;

        #endregion

        #region The instance buckets

        //One bucket per (type, LOD) pair, each becoming a single instanced draw call. Allocated lazily - most
        //frames touch a handful of the fifty-two, and a map of one colour touches four - and doubled when a
        //bucket fills, so the arrays settle at whatever the scene actually needs within the first few frames
        //and nothing is allocated per frame after that. 256 is a couple of levels of a full map: big enough
        //that the common case never grows, small enough that fifty-two of them cost nothing.
        private const int BUCKET_INITIAL_CAPACITY = 256;

        //The buckets come in TWO planes of (type, LOD) since #252: the breathing balls and the STILL ones. The
        //still plane exists for the rounds loaded in the cannon, which the owner ruled must not pulse at all —
        //the muzzle round's colour is said by its halo and by the HUD strip, and a brightness animation on the
        //ball on top of those is the thing #236 set out to remove.
        //
        //A plane rather than a flag on the instance, and that is forced rather than chosen: the pulse is a
        //per-RENDERER uniform (EmissiveStrength, PulseDepth, PulseSpeed and the rest are pushed once per draw
        //call), so "this ball does not breathe" cannot travel with the ball. It has to be a different DRAW.
        //The alternative was a sixth float on ModelInstance for the shader to multiply the emission by, which
        //means a vertex-stream change and every producer of instances touched, for five balls a frame.
        //
        //It costs the still plane's own draw calls — at most one per type actually loaded, so up to five, and
        //they are five-instance calls. The buckets are lazy, so the plane costs nothing at all in a frame with
        //no magazine (the map editor's, the menu backdrop's).
        //static readonly and not const, because both of its factors are: TYPE_COUNT comes off the BallType enum
        //(#152, so a colour added cannot be forgotten) and LodCount off the LOD table's own length.
        private static readonly int STILL_PLANE_STRIDE = TYPE_COUNT * LodCount;

        //And a THIRD region after those two planes, for the rocks (#324), on exactly the argument the still
        //plane's comment above makes: what a rock is drawn by — the technique, the emission, the pulse depth —
        //is a per-RENDERER uniform, so "this ball is stone" cannot travel with the ball either. It has to be
        //its own draw.
        //
        //It is a region and not a plane, and the difference is the point: a rock has no COLOUR, so there is
        //nothing to bucket per type and this is LodCount buckets rather than TYPE_COUNT × LodCount. That is
        //the same fact the shading rests on — the stone ignores the per-draw tint — arriving here as four
        //draw calls instead of fifty-two. A rock is never loaded in the cannon, so it needs no still twin.
        private static readonly int ROCK_REGION_START = STILL_PLANE_STRIDE * 2;

        //And a FOURTH region, on the same argument once more, for the clear glass of the transparent kind
        //(#325): colourless like the rock, so LodCount buckets and no per-type split, and its own draw because
        //what it is made of is a set of per-renderer uniforms. What it does NOT share with the rock is the
        //order — glass is transparent, so it goes out last of the balls rather than first, and under the shell
        //states rather than the caller's. See DrawHollow.
        //
        //A ball mid-crossing puts an instance in here AND one in its colour's bucket (BallDrawFrame.Route), so
        //this region can hold more than the field's transparent balls for a third of a second at a time. It is
        //sized like every other bucket — they grow on demand — and the census counts BALLS, which is why
        //DrawHollow leaves DrawnCount alone the way a bubble's second wall does.
        private static readonly int HOLLOW_REGION_START = ROCK_REGION_START + LodCount;

        //And a FIFTH, for the live bombs of #326, on the same argument a third time — and this one leans on
        //it harder than either of the others. What says a bomb is ARMED is the BEAT: EmissiveStrength,
        //PulseDepth and PulseSpeed are per-renderer uniforms, so "this ball breathes twice as deep and three
        //times as fast as the cluster it is standing in" is not something that can travel on an instance at
        //all. It is exactly the still plane's own argument (#252) with the dial turned the other way.
        //
        //Colourless like the other two, so LodCount buckets rather than TYPE_COUNT × LodCount, and opaque, so
        //it goes out with the rocks rather than after the glass. A bomb is never loaded in the cannon, so it
        //needs no still twin either.
        private static readonly int BOMB_REGION_START = HOLLOW_REGION_START + LodCount;

        //And a SIXTH, for the zaps of #327, on the bomb's argument in full: colourless, opaque, never loaded
        //in the cannon, and read by a motion that is a set of per-renderer uniforms rather than anything an
        //instance could carry. It is its own region rather than a second use of the bomb's because the two
        //are different techniques with different figures - a zap is not a bomb that arcs, it is a dark shell
        //with a cage of arcs on it, and the two have to be told apart at a glance or the player cannot know
        //what a landing beside one will do.
        private static readonly int ZAP_REGION_START = BOMB_REGION_START + LodCount;

        //And a SEVENTH, for the acids of #328, on the bomb's and the zap's argument in full: colourless,
        //opaque, never loaded in the cannon, and read by a figure that is a technique plus a set of
        //per-renderer uniforms. Its own region rather than a second use of either, because the three dark
        //specials have to be told apart at a glance — a landing beside one of them does three different
        //things, and a player who cannot name which is looking at a lottery.
        private static readonly int ACID_REGION_START = ZAP_REGION_START + LodCount;

        //And an EIGHTH, for the frozen balls of #329 — and it is the first special region that is a PLANE, with
        //TYPE_COUNT × LodCount buckets like the two at the front, because a frozen ball has a COLOUR and the
        //five specials before it deliberately have none. That is the whole of the difference and it is the
        //kind's whole point: a rock, a bomb, a zap and an acid each carry a type nothing may read, so one
        //tintless draw serves the lot; a frozen ball is a ball that will be red when the ice breaks, and a
        //player who cannot see which colour cannot plan around it. So the tint has to be a per-draw uniform
        //again, which is a bucket per colour, exactly as for the ordinary balls.
        //
        //It costs thirteen more null references and, in a frame, one draw call per colour actually frozen —
        //which on a level with ice in it is one or two. The buckets are lazy like every other, so a level with
        //no ice pays nothing at all.
        private static readonly int FROZEN_REGION_START = ACID_REGION_START + LodCount;

        //And a NINTH, for the sick balls of #331 — a colour PLANE like the frozen one and for its reason: an
        //infectious ball is an ordinary ball of its colour that happens to be sick, it can be matched and shot
        //out like any other, so the player has to be able to read WHICH colour it is in order to plan the shot
        //that kills it. That is the difference between this kind and the four colourless ones, and it is the
        //same difference the frozen plane records.
        //
        //It is a region of its own rather than a second use of the frozen plane because the two are different
        //techniques saying opposite things — ice says "not yet", slime says "hurry" — and the whole value of a
        //special is that one glance names it.
        private static readonly int INFECTIOUS_REGION_START = FROZEN_REGION_START + STILL_PLANE_STRIDE;

        //And a TENTH, for the gravity wells of #332 — the third colour PLANE, on the frozen ball's and the
        //sick ball's argument in full: a well can be matched and shot out, so which colour it is, is the shot
        //that removes it. The three coloured planes and the four colourless regions now divide the specials
        //exactly along the line #323 drew: a kind whose colour the player may READ needs a bucket per colour,
        //and a kind whose colour nothing may read needs one draw.
        private static readonly int GRAVITY_REGION_START = INFECTIOUS_REGION_START + STILL_PLANE_STRIDE;

        //And an ELEVENTH, for the heavy balls of #333 — the fourth colour PLANE, and the line #323 drew still
        //decides it: a heavy ball is matchable, so shooting it out is the counterplay to its weight and the
        //player has to be able to read which colour does that. It is the last region this file needs for
        //#256's ten kinds.
        private static readonly int HEAVY_REGION_START = GRAVITY_REGION_START + STILL_PLANE_STRIDE;

        /// <summary>
        /// The wildcards (#632): a region of <see cref="LodCount"/> buckets for the live ones and as many again
        /// for the still ones (a wildcard is most often a loaded round, and a loaded round does not breathe,
        /// #252). No colour plane: every wildcard in a frame shows the same crossing, which is per-renderer
        /// (<see cref="SetWildcardCrossing"/>), so one bucket per LOD holds them all.
        /// </summary>
        private static readonly int WILDCARD_REGION_START = HEAVY_REGION_START + STILL_PLANE_STRIDE;

        /// <summary>
        /// Buckshot (#257): a region of <see cref="LodCount"/> buckets, the rock's shape of region - colourless, opaque,
        /// never loaded in the cannon - holding not one instance a ball but <see cref="BUCKSHOT_PELLETS"/>, the pellets
        /// the clump is drawn as. See <see cref="StoreBuckshot"/>.
        /// </summary>
        private static readonly int BUCKSHOT_REGION_START = WILDCARD_REGION_START + 2 * LodCount;

        /// <summary>
        /// The Cutters (#766), the Cut power-up's rounds: <see cref="LodCount"/> buckets for the ones in flight and as many
        /// again for the loaded one, whose blade turns slower (<see cref="CUTTER_SPIN_LOADED"/>). Colourless - a cutter
        /// matches nothing, its slot's dealt colour is never seen - and drawn by <see cref="DrawCutters"/>: the ball in
        /// its own technique, then its saw blade on the same instances. The last region, so the arrays are sized off it.
        /// </summary>
        private static readonly int CUTTER_REGION_START = BUCKSHOT_REGION_START + LodCount;

        //How much of a dead ball is dithered away (#620), at the end of its ease-in. A dead ball keeps its colour
        //and its level's own material and loses pixels, in display-pixel blocks, through the shader's dissolve —
        //which is the language the landing preview's ghost spoke until #794 gave the ghost a size of its own, and
        //the one the colour cross-fades still speak: "this is a ball that is not really there". Nothing about it is
        //blended, so it needs no sorting and no second draw; it goes out through its own colour's bucket with a
        //steady dissolve on its instance.
        //
        //It is #412's transparency turned round, and the reason is the one the owner gave from play: a see-through
        //ball is what the clear glass of the transparent kind is, so a player who met a dead ball inside the
        //first level's pyramid took it for a special and could not say what it did. The colour is what says the
        //ball is still one of theirs; the missing pixels say it has left the map.
        //
        //Steady where the ghost beats (the Game's GhostBeat, up to a whole ball and back every beat, #831), and a dither
        //where the ghost is a size: the two must not be taken for each other, and the ghost's whole job is to move.
        //Not much lower than half either — a ball with most of itself intact, standing still, reads as a ball that is
        //already there (the ghost's own remarks say it of a ghost that stood still), which is exactly the mistake a dead
        //ball is there to prevent.
        //It is a stage and not an end since #1191: a released ball still in the field a few seconds after its release goes
        //the rest of the way, the dither carried from here to the whole ball (Prazsky.BS3D.Physics.LooseBallTimeout), and is
        //retired.
        //Public for the pictures of a dead ball the Game draws beside its words (#1023): the tutorial's card and the Help page
        public const float DEAD_DISSOLVE = 0.5f;

        /// <summary>
        /// The dissolve an ordinary released ball is drawn with (#620, #1191): the dead weight's mark, <paramref name="deadWeight"/>
        /// of <see cref="DEAD_DISSOLVE"/>, carried on to the whole ball by <paramref name="vanish"/>, the ball's last dissolve.
        /// At no vanish it is the mark alone and at a whole one the ball is gone; in between the going spends its whole length
        /// on the pixels the mark left, so a dead ball does not stand still while the vanish climbs past the mark. A ball that
        /// never wore the mark is drawn at the vanish itself.
        /// </summary>
        public static float ReleasedDissolve(float deadWeight, float vanish)
        {
            float mark = deadWeight * DEAD_DISSOLVE;
            return mark + (1f - mark) * vanish;
        }

        private readonly ModelInstance[][] _buckets;
        private readonly int[] _counts;
        private readonly int[] _lodTotals;

        //The pulse depth the renderers were built with, kept so both passes can STATE the depth they draw at
        //rather than one of them relying on what the other left behind.
        private readonly float _pulseDepth;

        //What the balls are made of. Beach by construction, so a caller that never says anything draws exactly
        //what it drew before #258 — the Testbed and every map file authored without the field.
        private BallStyle _style = BallStyle.Beach;

        #endregion

        private SphereMesh[] _meshes;
        private InstancedModelRenderer[] _renderers;

        //THE MOTION RECORD (#402): every ball this frame collected, with the pose it had when the motion blur's
        //shutter opened — one entry per BALL, not per bucket, so a ball drawn twice for a crossing is in it once.
        //Kept apart from the buckets because the velocity pass wants none of what they sort by (type, LOD, look):
        //only where each ball is and was. Two lists, because they are drawn on different conditions — see
        //DrawMotion. Filled only while RecordMotion is on, so the Testbed, the map editor and the front end pay
        //nothing for it; grown, never shrunk, like the buckets.
        private MotionInstance[] _motionBalls = new MotionInstance[BUCKET_INITIAL_CAPACITY];
        private MotionInstance[] _motionRounds = new MotionInstance[8];
        private int _motionBallCount, _motionRoundCount;
        private bool _anyBallMoving;

        //The camera BeginFrame was given, and by being non-null it is also "a frame is open". One field for
        //both, deliberately: it makes the two guards below the same guard. The LODs were picked against this
        //camera's position, so it is also the camera the buckets must be drawn with.
        private ICamera _frameCamera;

        //Held for the two things the frame has to ask the device rather than the caller: the BACK BUFFER's
        //height, which is the display resolution the silhouette budget is stated in, and the bound viewport's,
        //which during the scene pass is the supersampled target and so gives the dither its pixel size. Both are
        //read per frame rather than cached, so a resize, a fullscreen switch and a quality change all just work.
        private readonly GraphicsDevice _device;

        //This frame's LOD_MIN_PIXEL_RADIUS turned into squared camera distances - the form the per-ball pick
        //wants, since it compares against Vector3.DistanceSquared and a square root per ball per frame is 3000
        //of them on the stress map. Allocated once and refilled by BeginFrame: the projection changes every
        //frame (precise aim leans the lens in, the recoil punches the FOV), so these cannot be static, but
        //nothing about them may allocate either.
        /// <summary>
        /// How much coarser than <c>LOD_MIN_PIXEL_RADIUS</c> asks the meshes may be: 1, the authored budget, everywhere
        /// but the Raspberry Pi build, whose Potato tier sets 2 (#789) - a ball's silhouette may then miss its true circle
        /// by twice the pixel budget before the next mesh up is taken. Measured on the Pi at 1080p on the 1204-ball
        /// Girandole: 30.8 ms a frame at 1, 25.0 at 2, and no further gain at 4 or at the coarsest mesh everywhere.
        /// </summary>
        public float LodBias { get; set; } = 1f;

        /// <summary>
        /// The height the balls' outlines are resolved at, when that is not the back buffer's (#801): a game drawing its 3D
        /// smaller than the display and scaling it up shows a ball's facets in those pixels, magnified, so the ladder budgets
        /// in them. Zero, the default, is the back buffer's height - see <see cref="SolveLodDistances"/>.
        /// </summary>
        public int LodReferenceHeight { get; set; }

        private readonly float[] _lodDistanceSquared;

        /// <param name="instancingEffect">The shared <c>InstancedModel.fx</c>. Handed in and never disposed
        /// here: the content manager owns its lifetime and the city, the island, the barrel and the ceiling all
        /// draw through the same copy, so disposing it would take the whole scene down with the balls.</param>
        /// <param name="ripples">Whether this caller runs the landing ripple through its cluster
        /// (<c>Prazsky.BS3D.Physics.ClusterCollector</c>'s ripple hook, and the Game's alone today). It sets
        /// <see cref="InstancedModelRenderer.RippleStrength"/> — zero switches the shader's whole term off on a
        /// branch over the uniform, so a caller that never ripples pays nothing — and it picks the pulse depth,
        /// for the reason <see cref="PULSE_DEPTH_RIPPLING"/> gives.</param>
        /// <param name="groundHeight">Y the ground-contact half of the ambient occlusion is measured against;
        /// the balls' bellies darken as they approach it, the same way the barrel's underside does. Defaults to
        /// the island every ball in this game hangs over, the map editor's included: it hangs a map where a session does
        /// (#1210). The shader's ground term reaches 2 units up, i.e. to y = −6.5.</param>
        public BallRenderSet(GraphicsDevice graphicsDevice, Effect instancingEffect, bool ripples = false,
            float groundHeight = ArenaIsland.TOP_Y)
        {
            _device = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));

            _meshes = new SphereMesh[LodCount];
            _renderers = new InstancedModelRenderer[LodCount];

            for (int lod = 0; lod < LodCount; lod++)
            {
                _meshes[lod] = new SphereMesh(graphicsDevice, BALL_RADIUS, LOD_RESOLUTIONS[lod, 0], LOD_RESOLUTIONS[lod, 1]);

                //The balls are alive: they radiate their own colour on a heartbeat and pass light through their
                //shell. The beat runs up the cluster rather than firing everywhere at once.
                _renderers[lod] = new InstancedModelRenderer(graphicsDevice, _meshes[lod], ALBEDO * Vector3.One, instancingEffect)
                {
                    PatternGoreCount = PATTERN_GORES,
                    EmissiveStrength = EMISSION,
                    TranslucencyStrength = TRANSLUCENCY,
                    PulseSpeed = PULSE_BEATS_PER_SECOND,
                    PulseDepth = ripples ? PULSE_DEPTH_RIPPLING : PULSE_DEPTH_RESTING,
                    PulseDirection = PULSE_DIRECTION,
                    PulseWavelength = PULSE_WAVELENGTH,
                    RippleStrength = ripples ? RIPPLE_STRENGTH : 0f,
                    GroundHeight = groundHeight,

                    //The forest's shaded lamps light the balls without their highlights (#1166): faint dots no pixel
                    //shows, at a fifth of what the lamps cost in the instanced effect over a full field
                    SceneLampHighlight = 0f
                };

                //The rims' strips (#804), on the Potato path alone: its effect is the one that has the technique. A level's
                //strip is as fine as the balls it is used for are big, and says how far its mesh falls short of a circle.
                if (_renderers[lod].Potato)
                {
                    _rimMeshes ??= new BallRimMesh[LodCount];
                    _rimMeshes[lod] = new BallRimMesh(graphicsDevice, RIM_SEGMENTS[Math.Min(lod, RIM_SEGMENTS.Length - 1)]);

                    _renderers[lod].RimMesh = _rimMeshes[lod];
                    _renderers[lod].RimMeshRadius = BALL_RADIUS;
                    _renderers[lod].RimMeshShortfall = 1f - MathF.Cos(MathF.PI / LOD_RESOLUTIONS[lod, 0]);

                    //The kinds' shapes (#863), the desktop's vertex shaders as meshes at this level's resolution: the rock's
                    //carve and the ice block in place of the sphere, the mine's studs over it
                    _kindMeshes ??= new PotatoKindMesh[LodCount * 3];
                    _kindMeshes[lod * 3] = PotatoKindMesh.Rock(graphicsDevice, BALL_RADIUS, LOD_RESOLUTIONS[lod, 0], LOD_RESOLUTIONS[lod, 1], STONE_SHAPE_DEPTH);
                    _kindMeshes[lod * 3 + 1] = PotatoKindMesh.IceBlock(graphicsDevice, BALL_RADIUS, LOD_RESOLUTIONS[lod, 0], LOD_RESOLUTIONS[lod, 1]);
                    _kindMeshes[lod * 3 + 2] = PotatoKindMesh.MineStuds(graphicsDevice, BALL_RADIUS);

                    _renderers[lod].PotatoRockMesh = _kindMeshes[lod * 3];
                    _renderers[lod].PotatoIceMesh = _kindMeshes[lod * 3 + 1];
                    _renderers[lod].PotatoStudMesh = _kindMeshes[lod * 3 + 2];
                }
            }

            //The Cutter's saw blade (#766): one mesh at every distance - a few hundred triangles, and there are at most two
            //cutters in a frame - drawn by a renderer of its own in the blade's technique, on both paths
            _bladeMesh = new SawBladeMesh(graphicsDevice);
            _bladeRenderer = new InstancedModelRenderer(graphicsDevice, _bladeMesh, ALBEDO * Vector3.One, instancingEffect)
            {
                PatternGoreCount = PATTERN_GORES,
                Shading = BallShading.CutterBlade,
                EmissiveStrength = CUTTER_EMISSION,
                PulseDepth = 0f,
                RippleStrength = 0f,
                GroundHeight = groundHeight
            };

            _enrolled = new InstancedModelRenderer[LodCount + 1];
            Array.Copy(_renderers, _enrolled, LodCount);
            _enrolled[LodCount] = _bladeRenderer;

            _pulseDepth = ripples ? PULSE_DEPTH_RIPPLING : PULSE_DEPTH_RESTING;

            //Two planes: the breathing balls, then the still ones (see STILL_PLANE_STRIDE), then a region
            //each for the five kinds that opt out of the level's style — the rocks (ROCK_REGION_START), the
            //clear glass, the bombs, the zaps and the acids — and last the frozen PLANE, which opts out of the
            //style and keeps the colour (#329) and so is sized like the two at the front rather than like the
            //regions between.
            //Sized off the LAST of them so a region added without moving this line would index past the end on
            //its first instance rather than draw wrong.
            _buckets = new ModelInstance[CUTTER_REGION_START + 2 * LodCount][];
            _counts = new int[CUTTER_REGION_START + 2 * LodCount];
            _lodTotals = new int[LodCount];
            _lodDistanceSquared = new float[LOD_MIN_PIXEL_RADIUS.Length];

            //The colour cue's paints for the default switch and style (#737): a caller that states neither still draws
            //the figures every ball carries by default
            PaintColourCues();
        }

        //Segments of a rim's strip by LOD (#804): the two finest levels are the close-ups, where a ball is a hundred
        //pixels across and a coarse strip would waste a strip's width of blended pixels at every corner; in play a ball is
        //a dozen pixels in radius and sixteen clear its outline by a fifth of a pixel. The ring's edge is round at any
        //count - its alpha is measured from the circle per pixel - so this is cost, not shape.
        private static readonly int[] RIM_SEGMENTS = { 32, 24, 16, 16 };

        private BallRimMesh[] _rimMeshes;

        //The kinds' meshes on the Potato path (#863), three per LOD: the rock, the ice block, the studs
        private PotatoKindMesh[] _kindMeshes;

        //The Cutter's saw blade (#766), its renderer, the blades of this frame's cutters (in flight, and loaded) and the wall
        //clock they turn on
        private SawBladeMesh _bladeMesh;
        private InstancedModelRenderer _bladeRenderer;
        private ModelInstance[] _blades = new ModelInstance[4];
        private ModelInstance[] _loadedBlades = new ModelInstance[2];
        private float _wallClock;

        /// <summary>
        /// How much further the <b>loaded</b> Cutter's saw has turned than its idle <c>clock × CUTTER_SPIN_LOADED</c>, radians
        /// (#767): the caller's whole story of the Cut's charge as one angle - the saw spun up from rest to the flight's speed
        /// and eased back - worked out in closed form from how long ago the press was, so the blade never jumps and is the same
        /// at any frame rate (changing the speed inside <c>clock × speed</c> would make it leap). 0, the idle turn, unless set.
        /// </summary>
        public float CutterSpinOffset { get; set; }

        /// <summary>
        /// How hot the <b>loaded</b> Cutter glows, as a multiple of its accent (#767): 1 at rest, more while the Cut charges.
        /// The accent is all the round's light (its saw's face, its slit, its blade's teeth), so scaling it is the whole of
        /// the charge's surge, on both paths, and touches nothing else the accent drives.
        /// </summary>
        public float CutterGlow { get; set; } = 1f;

        /// <summary>
        /// Tells the balls what their chapter's scene does to them: the neon city's lit band of towers for the metal to
        /// mirror (#1353, <see cref="NeonConfig.MetalSkyline"/>, in its two colours at unit luminance) and the meadow's sun
        /// for the glass bubble's dye to take its light from (#1374, <see cref="MeadowSceneConfig.BubbleSun"/>), and the
        /// aurora's curtains for the marble's polish to mirror (#1374, <see cref="AuroraLightingConfig.MarbleCurtains"/>), and
        /// the cavern's glowworms for the gem's facets to glitter with (#1374, <see cref="CavernLightingConfig.GemGlowworms"/>),
        /// and the big top's spots for the wool's crown to catch (#1374, <see cref="CircusLightingConfig.WoolSpotlight"/>),
        /// and the desert's dunes for the beach ball's gloss to mirror (#1374, <see cref="DesertSceneConfig.BallDunes"/>),
        /// and the mountains' sun for the ice's plates to flash with (#1374, <see cref="MountainSceneConfig.IceSunGlints"/>),
        /// nothing anywhere else. The scenes' own figures are read from <paramref name="scenes"/> (null states none). The Game calls
        /// it where it changes the scene, the Testbed and the editor before every ball draw; the buckshot's lead takes the
        /// metal's too, being drawn in the same shading on the same renderers.
        /// </summary>
        public void ApplyScene(SceneKind scene, NeonConfig neon, SceneRenderer scenes)
        {
            bool city = scene == SceneKind.NeonCity && neon != null;
            MeadowSceneConfig meadow = scene == SceneKind.Meadow ? scenes?.GetSceneConfig(SceneKind.Meadow) as MeadowSceneConfig : null;
            AuroraSceneConfig aurora = scene == SceneKind.Aurora ? scenes?.GetSceneConfig(SceneKind.Aurora) as AuroraSceneConfig : null;
            bool field = meadow != null;
            float sun = field ? meadow.BubbleSun : 0f;
            float sunSky = field ? meadow.BubbleSunSky : 1f;
            float curtains = aurora != null ? aurora.Lighting.MarbleCurtains : 0f;
            Vector3 curtainGreen = aurora != null ? AtUnitLuminance(aurora.Curtains.Green.ToVector3()) : Vector3.One;
            float bearing = MathHelper.ToRadians(aurora != null ? aurora.Curtains.BearingDegrees : 180f);
            CavernSceneConfig cavern = scene == SceneKind.Cavern ? scenes?.GetSceneConfig(SceneKind.Cavern) as CavernSceneConfig : null;
            float worms = cavern != null ? cavern.Lighting.GemGlowworms : 0f;
            Vector3 wormColour = cavern != null ? cavern.Air.GlowwormColor.ToVector3() : Vector3.One;
            CircusSceneConfig circus = scene == SceneKind.Circus ? scenes?.GetSceneConfig(SceneKind.Circus) as CircusSceneConfig : null;
            float spots = circus != null ? circus.Lighting.WoolSpotlight : 0f;
            Vector3 spotWhite = circus != null ? AtUnitLuminance(circus.Lighting.KeyTint.ToVector3()) : Vector3.One;
            DesertSceneConfig desert = scene == SceneKind.Desert ? scenes?.GetSceneConfig(SceneKind.Desert) as DesertSceneConfig : null;
            float dunes = desert != null ? desert.BallDunes : 0f;
            Vector3 sand = desert != null ? AtUnitLuminance(desert.SandColorPale.ToVector3()) : Vector3.One;
            MountainSceneConfig mountain = scene == SceneKind.Mountain ? scenes?.GetSceneConfig(SceneKind.Mountain) as MountainSceneConfig : null;
            float glints = mountain != null ? mountain.IceSunGlints : 0f;
            float skyline = city ? neon.MetalSkyline : 0f;
            Vector3 cyan = city ? AtUnitLuminance(neon.Cyan.ToVector3()) : Vector3.One;
            Vector3 magenta = city ? AtUnitLuminance(neon.Magenta.ToVector3()) : Vector3.One;
            Vector2 curtainBearing = new(MathF.Sin(bearing), MathF.Cos(bearing));

            foreach (InstancedModelRenderer renderer in _renderers)
            {
                renderer.MetalSkyline = skyline;
                renderer.MetalSkylineCyan = cyan;
                renderer.MetalSkylineMagenta = magenta;
                renderer.BubbleSun = sun;
                renderer.BubbleSunSky = sunSky;
                renderer.MarbleAurora = curtains;
                renderer.MarbleAuroraColour = curtainGreen;
                renderer.MarbleAuroraBearing = curtainBearing;
                renderer.GemGlowworms = worms;
                renderer.GemGlowwormColour = wormColour;
                renderer.WoolSpotlight = spots;
                renderer.WoolSpotlightColour = spotWhite;
                renderer.VinylDunes = dunes;
                renderer.VinylDunesColour = sand;
                renderer.IceSunGlints = glints;
            }
        }

        private static Vector3 AtUnitLuminance(Vector3 linear) => linear / MathF.Max(ColorSpace.Luminance(linear), 1e-4f);

        //The LOD census as the balls' own walk left it, kept across the rims' walk, which counts the same buckets again
        private int[] _rimLodTotals;

        /// <summary>
        /// Whether every ball's outline is finished with a <b>rim</b> (#804): the Potato path's anti-aliasing, a thin
        /// blended ring over each ball's outline drawn after all of the balls (see <c>PotatoModel.fx</c>'s
        /// <c>PotatoBallRim</c>). Off by default, and nothing on the desktop path, which multisamples or supersamples
        /// its target instead. The caller's order already serves it: <see cref="Draw"/> stands over the opaque scene.
        /// </summary>
        public bool Rims { get; set; }

        /// <summary>
        /// Whether the frames collected from now on keep a <b>motion record</b> for the motion blur's velocity pass
        /// (#402) — each ball's pose now and when the shutter opened. Off by default, so every caller that has no
        /// motion blur collects exactly as it always did; the Game turns it on for the frames it blurs. <b>Per
        /// frame</b>: <see cref="Draw"/> turns it back off, so it is stated before each <see cref="BeginFrame"/> it
        /// applies to. The record itself survives the draw, for <see cref="DrawMotion"/> after the scene.
        /// </summary>
        public bool RecordMotion { get; set; }

        /// <summary>
        /// How far a ball has to travel over the shutter, in world units, before it counts as moving and the cluster
        /// is drawn into the velocity pass at all. A fiftieth of a ball: well under a pixel from the play camera, so
        /// a cluster only settling after a hit costs nothing, and far under anything the eye would call motion.
        /// </summary>
        public const float MOTION_THRESHOLD = 0.02f;

        /// <summary>
        /// This frame's motion record into the open velocity pass (#402), drawn on the coarsest sphere: the pass
        /// wants the silhouette to within a pixel or two under a smear dozens long, and nothing of the shading.
        /// <para>
        /// <b>The cluster is drawn only on a frame where some ball actually moved.</b> A still ball's own motion is
        /// the camera's, and the pass reprojects everything it does not draw at the cluster's depth — which is where
        /// a still ball IS — so it comes out the same without the thousand-odd spheres. On a frame where one does
        /// move, all of them go in, still ones included: they are what hides a falling ball behind the cluster, and
        /// without them a ball dropping behind the lattice would smear the balls in front of it. The rounds in the
        /// barrel always go in, since they move with the gun (<see cref="BallDrawFrame.Add"/>).
        /// </para>
        /// </summary>
        public void DrawMotion(MotionBlur blur)
        {
            InstancedModelRenderer coarsest = _renderers[LodCount - 1];

            if (_motionRoundCount > 0) blur.Draw(coarsest, _motionRounds, _motionRoundCount);
            if (_anyBallMoving) blur.Draw(coarsest, _motionBalls, _motionBallCount);
        }

        internal void RecordBall(in Matrix world, in Matrix shutterWorld, bool moving)
        {
            if (_motionBallCount == _motionBalls.Length) Array.Resize(ref _motionBalls, _motionBalls.Length * 2);
            _motionBalls[_motionBallCount++] = new MotionInstance(world, shutterWorld);
            _anyBallMoving |= moving;
        }

        internal void RecordRound(in Matrix world, in Matrix shutterWorld)
        {
            if (_motionRoundCount == _motionRounds.Length) Array.Resize(ref _motionRounds, _motionRounds.Length * 2);
            _motionRounds[_motionRoundCount++] = new MotionInstance(world, shutterWorld);
        }

        /// <summary>
        /// The renderers, exposed for the one thing this type cannot do for a caller: enrolling them in that
        /// executable's sky light rig. Nothing else needs them.
        /// <para>
        /// The array itself, not a read-only view, and that is measured rather than careless: the Testbed
        /// rebuilds its enrolment list <i>every frame</i> (the overcast lerp re-applies the rig), and
        /// <c>foreach</c> over an array allocates no enumerator while <c>foreach</c> over an
        /// <see cref="IReadOnlyList{T}"/> boxes one per frame.
        /// </para>
        /// </summary>
        public InstancedModelRenderer[] Renderers => _enrolled;

        //Every renderer this set draws with, the LODs' and the Cutter's blade's (#766): what Renderers hands out to be lit.
        //The blade's was left out once, and its steel mirrored DefaultLighting's white sky under every dome.
        private InstancedModelRenderer[] _enrolled;

        /// <summary>
        /// The flat colour the cluster flares in when a wave carries the ceiling's meaning rather than a
        /// landing's — red by default, which is what a descent forced on the player is. Set it before
        /// starting a wave that means something else; a tall level's glass steps down to <i>hand</i> the
        /// player more of its column, and that is not an alarm.
        /// <para>
        /// One value for the whole set, which is honest: a ball can only be in one wave at a time (the
        /// newest to reach it takes it over), so there is never a frame with two meanings in the cluster.
        /// </para>
        /// </summary>
        public Vector3 RippleAlarmColor
        {
            get => _renderers[0].RippleAlarmColor;
            set { foreach (InstancedModelRenderer renderer in _renderers) renderer.RippleAlarmColor = value; }
        }

        /// <summary>
        /// What the balls are made of (#258): the moulded vinyl beach ball, or a hollow glass bubble. It picks
        /// the shading technique and, with it, the drawing states <see cref="Draw"/> puts the shell out under —
        /// which is why it lives here and not on the renderers, and why a caller sets it and then simply draws.
        /// <para>
        /// <b>State it, do not inherit it.</b> The Game has one set for the whole program and two screens hang
        /// clusters through it — the front end's preview and the played level, each carrying its own map's
        /// answer — so a screen that assumed the value it left last frame would draw the other one's style for
        /// however long it took the first one to notice. Assigning the same value again costs a comparison,
        /// deliberately, so stating it every frame is free.
        /// </para>
        /// </summary>
        public BallStyle Style
        {
            get => _style;
            set
            {
                if (_style == value) return;

                _style = value;
                ApplyStyle();

                //Each style draws its own figure set (#737), so the paints follow the style
                PaintColourCues();
            }
        }

        /// <summary>
        /// The colour cue (#737): the figure every colour carries painted on beside its hue. <see cref="ColourCues.BY_STYLE"/>
        /// by default - each style its own figure set (<see cref="ColourCues.SetOf"/>), on every style but the lava, which draws none -
        /// <see cref="ColourCues.NONE"/> to draw no figure (<c>colourcue=none</c>), or one set's number to put that set on
        /// every style for a comparison (<c>colourcue=motif:N</c>).
        /// <para>
        /// It reaches the cluster and the loaded rounds alike (both are <see cref="DrawPlane"/>), since a figure on the
        /// cluster alone would not help the player choosing a shot, and the HUD's queue paints the same figure on its
        /// discs from <see cref="ColourCueOf"/>. The special kinds keep their own looks: a frozen or a heavy ball is
        /// that kind first. The Potato path paints it through a program of its own (<c>PotatoBallCue</c>, #828).
        /// </para>
        /// </summary>
        public int ColourCue
        {
            get => _colourCue;
            set
            {
                if (value != ColourCues.BY_STYLE && (value < ColourCues.NONE || value > ColourCues.SET_COUNT))
                    throw new ArgumentOutOfRangeException(nameof(value), value, null);

                if (_colourCue == value) return;

                _colourCue = value;
                PaintColourCues();
            }
        }

        /// <summary>
        /// Whether the balls are drawn with a figure on: the set the cue gives this style is not none (the cue is not off,
        /// and the style is not the lava, which draws no figure), and the renderers' effect has the programs that paint
        /// one (the Potato effect's is <c>PotatoBallCue</c>, #828). The HUD's queue asks this before it paints a figure on a
        /// disc, so that the strip shows what the gun is loaded with and not a figure the balls do not carry.
        /// </summary>
        public bool DrawsColourCue => ColourCues.SetFor(_colourCue, _style) != ColourCues.NONE;

        /// <summary>
        /// The figure and its inks a <paramref name="type"/> ball carries under the current switch and style; the
        /// empty paint (<see cref="ColourCuePaint.IsNone"/>) where the cue is off. What <see cref="DrawPlane"/> hands
        /// the renderer for that colour's bucket, so a reader (the HUD's queue) paints the very figure the ball does.
        /// </summary>
        public ColourCuePaint ColourCueOf(BallType type) => _colourCuePaints[(int)type - 1];

        //Each colour's figure and inks for the current switch and style, worked out here once rather than per bucket per
        //frame: on construction, and whenever the switch or the style changes
        private void PaintColourCues()
        {
            int set = ColourCues.SetFor(_colourCue, _style);

            for (int typeIndex = 0; typeIndex < TYPE_COUNT; typeIndex++)
            {
                BallType type = (BallType)(typeIndex + 1);
                _colourCuePaints[typeIndex] = ColourCues.Paint(set, type, BasicEffectParamsProvider.GetDiffuseTintByType(type));
            }
        }

        private int _colourCue = ColourCues.DEFAULT;
        private readonly ColourCuePaint[] _colourCuePaints = new ColourCuePaint[TYPE_COUNT];

        /// <summary>
        /// How many pixels of the scene's render target make one pixel of the finished picture — the caller's
        /// supersampling factor. It exists for exactly one thing: sizing the dissolve's dither cell, which is
        /// authored in <see cref="DISSOLVE_DISPLAY_PIXELS"/> of the <i>display</i> while the shader can only
        /// measure the target it is drawing into.
        /// <para>
        /// The same shape as <see cref="SceneRenderer.SupersampleFactor"/>, deliberately — the space scene sizes
        /// its stars in output pixels for the same reason and is told the same way, so this is one more consumer
        /// of a number the three executables already keep. Left unset it is 1, which is right for a caller that
        /// does not supersample and merely coarse for one that does; it cannot be wrong in the direction that
        /// breaks the effect, since only a cell <i>under</i> a display pixel is averaged away by the resolve.
        /// </para>
        /// <para>
        /// Asked of the caller rather than measured off the device, though the ratio of the bound viewport to the
        /// back buffer would give it: <see cref="BeginFrame"/> runs <b>before</b> the scene target is bound (every
        /// executable collects its balls before the sun's shadow map, which casts them), so a device read here would
        /// see whatever an executable happened to leave bound, not the target the balls are drawn into — the same
        /// reason the LOD pick reads the back buffer's size, which is true whatever is bound (see
        /// <see cref="SolveLodDistances"/>).
        /// </para>
        /// </summary>
        public int SupersampleFactor { get; set; } = 1;

        /// <summary>
        /// Instances put out by the last <see cref="Draw"/> — bucket contents, the magazine preview included.
        /// There is no frustum culling (measured as saving nothing on this scene), so this differs from the
        /// number of bodies collected by the magazine balls and not by any cull.
        /// </summary>
        public int DrawnCount { get; private set; }

        /// <summary>
        /// Instances drawn per LOD level, for the Testbed's <c>autoshoot</c> log — the one reading that says
        /// whether the LOD ladder is doing anything at the distance the camera actually stands. Zeroed by
        /// <see cref="BeginFrame"/> and accumulated by <see cref="Draw"/>.
        /// <para>
        /// A read-only view here, unlike <see cref="Renderers"/>: this is read once a second by a diagnostic,
        /// so an enumerator costs nothing, and being unwritable is worth more.
        /// </para>
        /// </summary>
        public IReadOnlyList<int> LodTotals => _lodTotals;

        /// <summary>
        /// Opens this frame's collection: empties every bucket and hands back the only thing that can fill
        /// them. Call it once per frame, before anything is added, and see the class remarks for why that
        /// "once" is the whole point of the type.
        /// <para>
        /// It <b>throws</b> if the previous frame was collected and never drawn, which is the exact shape of
        /// the double-advance bug: a second collection in one frame runs the occlusion ease, the attach glide
        /// and the ripple twice over every ball while leaving the buckets looking perfectly correct.
        /// </para>
        /// </summary>
        /// <param name="camera">This frame's camera. Each ball's LOD is picked by its distance from here, so
        /// this is also the camera <see cref="Draw"/> puts the buckets out with — it is remembered rather than
        /// asked for twice, so the mesh a ball was bucketed for and the view it is drawn under cannot
        /// disagree.</param>
        public BallDrawFrame BeginFrame(ICamera camera)
        {
            if (_frameCamera != null) throw new InvalidOperationException(
                "The ball instances were collected twice in one frame: every ball would advance its occlusion " +
                "ease, its attach glide and its ripple twice while the buckets still looked correct. Collect " +
                "once, then Draw.");

            _frameCamera = camera ?? throw new ArgumentNullException(nameof(camera));

            for (int i = 0; i < _counts.Length; i++) _counts[i] = 0;
            for (int lod = 0; lod < _lodTotals.Length; lod++) _lodTotals[lod] = 0;

            _motionBallCount = 0;
            _motionRoundCount = 0;
            _anyBallMoving = false;

            SolveLodDistances(camera);

            return new BallDrawFrame(this, camera.Position);
        }

        /// <summary>
        /// Turns this frame's <see cref="LOD_MIN_PIXEL_RADIUS"/> into the squared camera distances the per-ball
        /// pick compares against, so the pick itself stays the two-compare scan it has always been while the
        /// thresholds it scans are stated in pixels.
        /// </summary>
        /// <remarks>
        /// <b>Why the pick is on projected size and not on raw distance.</b> A distance ladder is a statement
        /// about one camera, and there are three cameras here — the Testbed's free lens that can sit on top of a
        /// ball, the map editor's, and the Game's play lens fixed a solved 33-odd units out. The old ladder was
        /// calibrated for the first and put every ball of a played level on the coarsest mesh in the third
        /// (see <see cref="SILHOUETTE_BUDGET_PIXELS"/>). Projected size is the thing the eye actually judges, and
        /// a threshold in pixels is true for every lens, every window and every display at once.
        /// <para>
        /// The scale comes out of the projection matrix rather than a field of view, and that is what makes it
        /// free and what makes it correct: <c>Projection.M22</c> is <c>1 / tan(fov / 2)</c> for every
        /// <see cref="Matrix.CreatePerspectiveFieldOfView(float, float, float, float)"/>, and <c>RecoilCamera</c> rebuilds its projection
        /// each frame with precise aim's narrower lens and the recoil's FOV punch already folded in — so leaning
        /// in over the barrel raises the ball's projected size and sharpens its mesh with no wiring at all.
        /// A point at depth <c>d</c> and height <c>h</c> lands at NDC <c>h · M22 / d</c>, and NDC spans the
        /// viewport height over 2, so a ball's projected radius in pixels is
        /// <c>BALL_RADIUS · M22 · height / (2 · d)</c> — inverted here for the distance at which it equals a
        /// threshold.
        /// </para>
        /// <para>
        /// <b>The height is the back buffer's, not the render target's</b>, and that is the one subtle choice.
        /// The scene is drawn into a supersampled target and box-filtered down, so what the player sees is a
        /// display pixel — and a facet is a <i>systematic</i> deviation of the outline that averaging softens
        /// but does not remove, unlike the stair-stepping supersampling is there for. Budgeting in target pixels
        /// would therefore make the balls finer the moment supersampling was turned up, for no visible gain, and
        /// coarser on the weak machine that turned it off, where the outline is on show. The one exception is a 3D
        /// drawn SMALLER than the display and scaled up (#801, <see cref="LodReferenceHeight"/>): a pixel of it is
        /// several display pixels and a facet is magnified with it, so there the budget is stated in its pixels.
        /// </para>
        /// <para>
        /// It also happens to be the only reading that is <i>safe</i> here, and that is worth knowing before
        /// anyone reaches for <c>Viewport</c> instead. The back buffer's size is true whatever is bound; the
        /// viewport's is not, and the three executables do not agree about what is bound at this moment. The Game
        /// collects its balls <b>before</b> it binds the supersampled scene target, while the Testbed and the map
        /// editor bind it first and collect after — so a viewport read would mean the display in one and the
        /// supersampled target in the other two, and the same ladder would sit at different thresholds in each.
        /// </para>
        /// <para>
        /// Distance and not depth, deliberately: an off-axis ball is further from the eye than its depth, so its
        /// projected size is slightly <i>over</i>-estimated and it may take a finer mesh than it strictly needs.
        /// That is the harmless direction, and it costs one subtraction per ball instead of a view transform.
        /// </para>
        /// </remarks>
        private void SolveLodDistances(ICamera camera)
        {
            //Half the back buffer's height times the projection's vertical scale: pixels per world unit at unit
            //depth, which divided by a threshold in pixels is the distance at which a ball shrinks to it.
            int height = LodReferenceHeight > 0 ? LodReferenceHeight : _device.PresentationParameters.BackBufferHeight;
            float pixelScale = BALL_RADIUS * camera.Projection.M22 * height * Constants.HALF;

            for (int lod = 0; lod < _lodDistanceSquared.Length; lod++)
            {
                float distance = pixelScale / (LOD_MIN_PIXEL_RADIUS[lod] * LodBias);

                _lodDistanceSquared[lod] = distance * distance;
            }
        }

        //Per-LOD scratch for DrawShadow, merging every kind's bucket at one LOD into a single instanced draw
        //(see DrawShadow's own remarks on why the merge is worth its copy). Pooled the same way the buckets
        //themselves are - grown by doubling, never shrunk, sized on demand rather than up front, so a caller
        //that never casts (ShadowConfig.Strength 0, the common case today off the Testbed) allocates nothing.
        private ModelInstance[][] _shadowScratch;
        private int[] _shadowScratchCounts;

        /// <summary>
        /// Casts this frame's collected balls into the currently bound sun shadow map — #470's own remaining
        /// half, left open there behind a measurement. One depth-only instanced draw per LOD that has anything
        /// in it, merging every kind's bucket at that LOD first: a shadow map has no colour, so a bomb, a rock
        /// and a plain vinyl ball are the same solid to it, and the walk needs none of the per-kind branching
        /// <see cref="Draw"/> does for exactly that reason.
        /// <para>
        /// <b>What a ball's instance carries into the map is its place and its dissolve</b> (#920): the depth caster
        /// cuts the ball pass's own clip over cells of one shadow-map texel, so a ball dithered away (dead weight)
        /// casts a shadow thinned by the same amount, while a colour crossing, which puts one ball in two buckets at
        /// <c>+d</c> and <c>-d</c>, still casts one whole shadow because the two dithers are complements. The merge
        /// below copies the instances whole, dissolve included, and needs no knowledge of either. The aim ghost,
        /// whose size rides the same channel as a scale the caster does not apply, is collected after the map and
        /// casts nothing (#894).
        /// </para>
        /// <para>
        /// <b>The merge is not an optimisation of convenience.</b> The first cut called <c>DrawDepth</c> once
        /// per non-empty bucket directly — up to a dozen or so on a level with a few specials loaded — and
        /// every call switches <see cref="InstancedModelRenderer"/>'s shared effect to its depth technique and
        /// straight back to the main one, because every LOD's renderer wraps the very same <c>Effect</c>
        /// instance (see the constructor). On the reference desktop that measured in the noise, the way the
        /// island and the gun's own casters already do; on a weaker GPU it measured over two milliseconds on
        /// one 420-ball level, an order of magnitude past what receiving the same map costs the same cluster
        /// (docs/rendering.md, "the cluster" under #470). Copying every bucket's instances into one array per
        /// LOD first cuts the technique round-trip from once a bucket to at most once per <see cref="LodCount"/>,
        /// which is where the machine-dependent cost belonged all along: it is submission overhead, not fill
        /// rate, and submission overhead is what a slow CPU or driver pays for disproportionately.
        /// </para>
        /// <para>
        /// <b>Must be called after <see cref="BeginFrame"/> and whichever <c>Collect</c>/<c>Add</c> calls have
        /// populated the buckets, and before <see cref="Draw"/> closes the frame.</b> The sun's shadow map is
        /// drawn before the scene target is ever bound (<c>SceneRenderer.DrawShadowMaps</c>'s own rule), which
        /// in the Game already sits after the frame's own collection — the front end's preview collects the
        /// same way — but the Testbed had to move its collection earlier in the frame for there to be anything
        /// in the buckets yet to cast.
        /// </para>
        /// <para>
        /// <b>A bucket's own LOD is <c>bucketIndex % LodCount</c></b>, which is what lets one walk merge every
        /// kind without naming one of them: every region above starts on a multiple of <see cref="LodCount"/>
        /// (<c>STILL_PLANE_STRIDE</c> is <c>TYPE_COUNT * LodCount</c>, and every region after it is built by
        /// adding a further multiple of one or the other), so the remainder is always the LOD whichever kind
        /// or type a bucket belongs to.
        /// </para>
        /// </summary>
        public void DrawShadow(Matrix shadowViewProjection)
        {
            if (_frameCamera == null) throw new InvalidOperationException(
                "BeginFrame must open the frame, and its Collect/Add calls must have populated the buckets, " +
                "before the balls can be cast into a shadow map.");

            _shadowScratch ??= new ModelInstance[LodCount][];
            _shadowScratchCounts ??= new int[LodCount];

            Array.Clear(_shadowScratchCounts);

            for (int bucketIndex = 0; bucketIndex < _buckets.Length; bucketIndex++)
            {
                int count = _counts[bucketIndex];
                if (count == 0) continue;

                AppendToShadowScratch(bucketIndex % LodCount, _buckets[bucketIndex], count);
            }

            for (int lod = 0; lod < LodCount; lod++)
            {
                int count = _shadowScratchCounts[lod];
                if (count == 0) continue;

                _renderers[lod].DrawDepth(shadowViewProjection, _shadowScratch[lod], count);
            }
        }

        private void AppendToShadowScratch(int lod, ModelInstance[] source, int count)
        {
            ModelInstance[] scratch = _shadowScratch[lod];
            int existing = _shadowScratchCounts[lod];
            int needed = existing + count;

            if (scratch == null)
            {
                scratch = new ModelInstance[Math.Max(needed, BUCKET_INITIAL_CAPACITY)];
                _shadowScratch[lod] = scratch;
            }
            else if (needed > scratch.Length)
            {
                int newLength = scratch.Length * 2;
                while (newLength < needed) newLength *= 2;

                Array.Resize(ref scratch, newLength);
                _shadowScratch[lod] = scratch;
            }

            Array.Copy(source, 0, scratch, existing, count);
            _shadowScratchCounts[lod] = needed;
        }

        /// <summary>
        /// Puts out everything collected this frame: one instanced draw call per ball type and LOD level, with
        /// that type's material and diffuse tint — twice over for a glass bubble, which is a shell with two
        /// walls (see <see cref="DrawShell"/>). Closes the frame, so the next <see cref="BeginFrame"/> is legal
        /// again.
        /// <para>
        /// <b>Where</b> in the frame this is called is the caller's, and load-bearing in all three: over the
        /// opaque scene so the cluster and the gun are in the depth buffer, before the shots' additive smears
        /// and before any glass composites over them.
        /// </para>
        /// <para>
        /// <b>The drawing states are the caller's for the vinyl ball and this method's for the bubble</b>, which
        /// is the one asymmetry in here. An opaque ball is drawn under whatever the scene's own baseline is; a
        /// transparent one cannot be, because its correctness is in the states. They are put back as they were
        /// found, so the glass drawn after the balls still stands on the caller's baseline either way.
        /// </para>
        /// </summary>
        /// <param name="wallClockSeconds">Seconds of <b>wall clock</b>, driving the heartbeat. Not the
        /// simulation's step: the balls keep their pulse while the simulation is paused or slowed, because it is
        /// what they are and not something they are doing. Taken as a parameter rather than left as a property
        /// so a caller cannot end up with balls that do not breathe by never having set it.</param>
        public void Draw(float wallClockSeconds)
        {
            if (_frameCamera == null) throw new InvalidOperationException(
                "BeginFrame must open the frame before the ball instances are drawn; without it the buckets " +
                "still hold the frame before this one.");

            ICamera camera = _frameCamera;
            _frameCamera = null;

            //The motion record is a per-frame opt-in (#402): it is closed with the frame, so a caller that stops
            //asking — the session giving way to the front end — stops paying for it without having to say so
            RecordMotion = false;

            DrawnCount = 0;

            //The dither's cell, converted from the display pixels it is authored in to the target pixels the
            //shader can measure. Clamped at 1 so a caller that reported a nonsense factor still cuts on whole
            //target pixels rather than dividing the screen position by zero.
            float dissolvePixels = DISSOLVE_DISPLAY_PIXELS * Math.Max(1, SupersampleFactor);

            for (int lod = 0; lod < LodCount; lod++)
            {
                _renderers[lod].PulseTime = wallClockSeconds;
                _renderers[lod].DissolvePixelSize = dissolvePixels;
            }

            _bladeRenderer.PulseTime = wallClockSeconds;
            _bladeRenderer.DissolvePixelSize = dissolvePixels;
            _wallClock = wallClockSeconds;

            DrawBuckets(camera);

            //The rims (#804): every bucket once more, the renderers drawing each ball's ring in place of the ball - the
            //same walk with the same uniforms, so a ring is its ball's own colour and light, and after ALL the balls, so
            //a ring blends over the ball that is really behind it. The census of balls is the first walk's.
            if (Rims && _renderers[0].Potato)
            {
                int drawn = DrawnCount;
                _rimLodTotals ??= new int[LodCount];
                Array.Copy(_lodTotals, _rimLodTotals, LodCount);

                //The blade's renderer too (#766): it has no strip, so in the rims' pass it draws nothing, where it would
                //otherwise put the whole blade out a second time over the rings
                for (int lod = 0; lod < LodCount; lod++) _renderers[lod].RimPass = true;
                _bladeRenderer.RimPass = true;
                DrawBuckets(camera);
                for (int lod = 0; lod < LodCount; lod++) _renderers[lod].RimPass = false;
                _bladeRenderer.RimPass = false;

                DrawnCount = drawn;
                Array.Copy(_rimLodTotals, _lodTotals, LodCount);
            }
        }

        /// <summary>Fills a frame opened for <see cref="DrawAside"/>. A delegate made from an instance method allocates at every conversion, so a caller converts it once and keeps it (Help's <c>_collectBalls</c>) rather than passing a method group or a lambda each frame.</summary>
        public delegate void AsideCollector(BallDrawFrame frame);

        /// <summary>
        /// A second, small frame after the main one has been drawn (#856: Help's live balls, drawn into the sharp
        /// foreground layer after a session's or the backdrop's cluster): <see cref="BeginFrame"/>, the caller's
        /// <paramref name="collect"/>, <see cref="Draw"/> — with <b>the motion record of the frame before kept</b>, which
        /// <see cref="BeginFrame"/> would otherwise zero, so the velocity pass that rides the frame's close still finds
        /// the session's balls where they were recorded. Nothing the aside adds is recorded: its frame does not ask for
        /// the record, and <see cref="Draw"/> closed it.
        /// </summary>
        public void DrawAside(ICamera camera, float wallClockSeconds, AsideCollector collect)
        {
            int motionBalls = _motionBallCount, motionRounds = _motionRoundCount;
            bool anyMoving = _anyBallMoving;

            collect(BeginFrame(camera));
            Draw(wallClockSeconds);

            _motionBallCount = motionBalls;
            _motionRoundCount = motionRounds;
            _anyBallMoving = anyMoving;
        }

        /// <summary>
        /// Every bucket of the frame through its renderer, in the order the transparency of some of them needs.
        /// <see cref="Draw"/>'s body, a method of its own since the rims (#804) walk the same buckets a second time.
        /// </summary>
        private void DrawBuckets(ICamera camera)
        {
            //The rocks first, and OPAQUE first is the reason (#324): on a transparent style the films below are
            //blended over whatever is already in the target, so a rock drawn after them would be laid on top of
            //the bubbles it stands behind. It costs nothing on the opaque styles, where the order does not
            //matter, so it is stated once here rather than made conditional.
            DrawRocks(camera);

            //And the bombs with them (#326), on the same argument: opaque, so they belong on this side of the
            //films. After the rocks and not before, for no reason beyond a stable order — neither reads the
            //other's uniforms, both state their own.
            DrawBombs(camera);

            //And the zaps beside them (#327), same side of the frame and same argument: opaque.
            DrawZaps(camera);

            DrawAcids(camera);

            //And the buckshot's pellets (#257), opaque like the rest of this side of the frame
            DrawBuckshot(camera);

            //And the frozen balls beside them (#329), same side of the frame and same argument: a block of ice
            //is drawn OPAQUE here, which is a deliberate approximation and the reason this kind needed no
            //transparency work at all. What makes ice read as ice is its refraction, its rim and the colour
            //glowing out of the middle of it, and all three are things a surface can do; what a transparent
            //draw would add is seeing the cluster THROUGH the cube, which is worth less than it costs — see
            //DrawShell on why nothing in here is sorted, and what that would have meant for a kind whose
            //silhouette is a cube.
            DrawFrozen(camera);

            //And the sick balls beside them (#331), same side of the frame and same argument: opaque.
            DrawInfectious(camera);

            //And the wells (#332), same side and same argument. Its lens is a fake — the shell bends the
            //environment reflection rather than re-sampling the scene — precisely so it can stay opaque and
            //stay here, out of the transparency order DrawShell has to keep.
            DrawGravity(camera);

            //And the heavy balls (#333), which are opaque without needing an argument at all: a casting is the
            //one special in this list that light does not get into.
            DrawHeavy(camera);

            //And the wildcards (#632), opaque glossy marbles: same side of the frame.
            DrawWildcards(camera);

            //And the Cutters (#766), steel and their saw blades: opaque, same side
            DrawCutters(camera);

            //Asked as the question it IS — does light get through this material — and not as "is this the
            //bubble" (#304). The two were the same answer only while the bubble was the one transparent style.
            if (BallStyles.IsTransparent(_style)) DrawShell(camera);
            else DrawBoth(camera);

            //And the clear glass LAST (#325), which is the opposite end of the frame from the rocks and for the
            //mirror-image reason: it is transparent, so everything it should show through it has to be in the
            //target already — the opaque cluster above, the island and the gun under that. On a bubble level it
            //composites over the films for the same reason, which is the honest approximation the shell draw
            //already makes among the films themselves (see DrawShell on why nothing here is sorted).
            DrawHollow(camera);
        }

        /// <summary>
        /// One special kind drawn WITHOUT a tint (#584): a region of <see cref="LodCount"/> buckets, one per LOD, in
        /// the kind's own technique, emission and pulse, with its own material. The bomb, the zap and the acid were
        /// three line-for-line copies of this until #584, and a next kind like them should be one row of arguments rather
        /// than a fourth copy. (The Cutter, #766, is not like them: a frame built per draw and a second mesh make it
        /// <see cref="DrawCutters"/>.)
        /// <para>
        /// No TINT, for the stone's reason: a special wearing one of the thirteen colours is a lie the player acts
        /// on. Its own material all the same — passing null for both is what left the first rock lit by
        /// DefaultLighting's dim blue.
        /// </para>
        /// <para>
        /// <b>⚠ It puts the pulse SPEED back by hand, and that is the one thing <see cref="ApplyStyle"/> cannot
        /// do.</b> Depth is restored for free — <see cref="DrawPlane"/> states it on every ordinary draw — but the
        /// speed is set once when the renderers are built and nothing states it per frame, so a special left in
        /// it would put the whole cluster on its heartbeat (or, at a zap's speed, its flicker) for the rest of the
        /// frame. A region with nothing in it touches no renderer and pays one compare per LOD.
        /// </para>
        /// </summary>
        private void DrawTintlessRegion(ICamera camera, int regionStart, BallShading shading, float emission,
            float pulseDepth, float pulseSpeed, BasicEffectParams material, Vector3? tint = null, int instancesPerBall = 1)
        {
            bool any = false;
            for (int lod = 0; lod < LodCount && !any; lod++) any = _counts[regionStart + lod] > 0;

            if (!any) return;

            SetSpecialLook(shading, emission, pulseDepth, pulseSpeed);

            for (int lod = 0; lod < LodCount; lod++)
            {
                int bucketIndex = regionStart + lod;
                int count = _counts[bucketIndex];
                if (count == 0) continue;

                //The censuses count BALLS, as the bubble's two walls keep them: a clump of buckshot is BUCKSHOT_PELLETS instances and one
                //ball, counted at its pellets' level of detail
                DrawnCount += count / instancesPerBall;
                _lodTotals[lod] += count / instancesPerBall;

                _renderers[lod].Draw(camera, _buckets[bucketIndex], count, material, tint);
            }

            RestoreAfterSpecial();
        }

        /// <summary>
        /// One special kind drawn IN its colour (#584): a plane of buckets, one per colour and LOD, in the kind's
        /// own technique, emission and pulse, each with its colour's material and tint — the infection, the gravity
        /// well and the heavy ball, three line-for-line copies of this until #584. The colour is what these say,
        /// which is why they walk a plane rather than a region. The pulse speed is put back by hand afterwards, for
        /// <see cref="DrawTintlessRegion"/>'s reason.
        /// </summary>
        private void DrawTintedPlane(ICamera camera, int regionStart, BallShading shading, float emission,
            float pulseDepth, float pulseSpeed)
        {
            bool any = false;
            for (int i = regionStart; i < regionStart + STILL_PLANE_STRIDE && !any; i++) any = _counts[i] > 0;

            if (!any) return;

            SetSpecialLook(shading, emission, pulseDepth, pulseSpeed);

            for (int typeIndex = 0; typeIndex < TYPE_COUNT; typeIndex++)
                for (int lod = 0; lod < LodCount; lod++)
                {
                    int bucketIndex = regionStart + typeIndex * LodCount + lod;
                    int count = _counts[bucketIndex];
                    if (count == 0) continue;

                    DrawnCount += count;
                    _lodTotals[lod] += count;

                    BallType type = (BallType)(typeIndex + 1);

                    _renderers[lod].Draw(camera, _buckets[bucketIndex], count,
                        BasicEffectParamsProvider.GetEffectByType(type),
                        BasicEffectParamsProvider.GetDiffuseTintByType(type));
                }

            RestoreAfterSpecial();
        }

        /// <summary>A special kind's technique, emission and pulse, on every LOD's renderer.</summary>
        private void SetSpecialLook(BallShading shading, float emission, float pulseDepth, float pulseSpeed)
        {
            for (int lod = 0; lod < LodCount; lod++)
            {
                InstancedModelRenderer renderer = _renderers[lod];

                renderer.Shading = shading;
                renderer.EmissiveStrength = emission;
                renderer.PulseDepth = pulseDepth;
                renderer.PulseSpeed = pulseSpeed;
            }
        }

        /// <summary>The ordinary pulse speed back on every renderer, and the style's own look — see
        /// <see cref="DrawTintlessRegion"/>.</summary>
        private void RestoreAfterSpecial()
        {
            for (int lod = 0; lod < LodCount; lod++) _renderers[lod].PulseSpeed = PULSE_BEATS_PER_SECOND;

            ApplyStyle();
        }

        /// <summary>
        /// Both bucket planes at their own pulse depths — the whole of an opaque ball draw, and the near-wall
        /// and far-wall halves of a bubble one.
        /// <para>
        /// The ONLY thing that differs between the two passes is the pulse depth (#252): the balls loaded in
        /// the cannon are drawn with it at zero, so they radiate their colour steadily where the cluster
        /// breathes. Both state the depth they draw at rather than one inheriting whatever the other left on
        /// the renderer — the uniform belongs to the renderer, not to whoever set it, and that is the trap the
        /// shot trail's two callers already paid for once.
        /// </para>
        /// </summary>
        private void DrawBoth(ICamera camera)
        {
            DrawPlane(camera, still: false, pulseDepth: _pulseDepth, stillEmission: 1f);

            //#395: the still plane glows at the level the breathing one RESTS at, not at the top of its
            //swing. PulseDepth zero was doing both jobs and only the first was ever meant — see
            //InstancedModelRenderer.StillEmission for the arithmetic, and for why this is a second uniform
            //rather than a smaller depth.
            DrawPlane(camera, still: true, pulseDepth: 0f, stillEmission: 1f - _pulseDepth);
        }

        /// <summary>
        /// The glass bubble's shell, as its two walls (#258). <b>This method is the transparency</b>: the
        /// shading is <c>InstancedModelBubble</c>'s, but what makes a bubble a bubble rather than a tinted
        /// marble is the order these two draws arrive in and the depth states they arrive under.
        /// <para>
        /// <b>Why two passes and not one.</b> A hollow sphere shows the eye its far wall through its near one.
        /// One draw shows a single wall — whichever the cull mode keeps — so a bubble drawn once is a
        /// transparent disc with a rim, and the thing that says "hollow" (the second, smaller rim inside the
        /// first) is simply absent. The far wall goes first because it is behind.
        /// </para>
        /// <para>
        /// <b>Why the balls are not sorted, which is the honest limitation here.</b> Correct transparency wants
        /// the balls drawn back to front, and that is not merely expensive but structurally impossible in this
        /// renderer: a ball's colour is a per-DRAW uniform, so a bucket is one colour and one mesh, and a
        /// global order over three thousand balls cannot be expressed as fifty-two instanced calls. What is
        /// drawn instead is bucket order — deterministic within a frame, and moving only when a ball changes
        /// LOD. The near wall <i>does</i> write depth, so the front of the cluster resolves exactly; what the
        /// approximation costs is the layering of far walls among themselves, at the alphas
        /// <see cref="BUBBLE_BODY_OPACITY"/> holds them to, inside a mass of overlapping films. It reads as
        /// depth rather than as an error, which is the only reason it is acceptable.
        /// </para>
        /// <para>
        /// <b>Why the near wall writes depth at all</b>, when not writing it would let the bubbles show one
        /// another through. Because three things drawn after the balls read that depth and are wrong without
        /// it, and one of them is not negotiable: the aim beam is the overview's only word on where the gun
        /// points, and a beam that runs straight through the cluster instead of stopping at it is a guide that
        /// lies. The muzzle round's halo is carved into a ring by this same buffer (#236) and would go back to
        /// being a wash over the round, and the ceiling's glass and the floor's laser net both composite
        /// against it. A style is allowed to change how the game looks; it is not allowed to change what the
        /// player can tell from looking.
        /// </para>
        /// </summary>
        private void DrawShell(ICamera camera)
        {
            //Put back exactly what was found, the discipline every effect in this project that changes states
            //mid-frame keeps (the smears', the glass's): the caller set a translucent baseline for the whole
            //scene and the glass drawn after the balls still stands on it.
            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;
            RasterizerState raster = _device.RasterizerState;

            //Premultiplied, which is what the shader has always output and what the caller already has bound;
            //stated anyway, because this method's whole correctness is in its states and inheriting one of
            //them would make that a claim about the caller rather than a fact about this draw.
            _device.BlendState = BlendState.AlphaBlend;

            //The far wall: tested against the opaque scene so the island and the gun still hide it, writing
            //nothing, so the near wall of its own bubble is not rejected by it. Not on the Potato path (#797):
            //its balls are opaque, so the near wall covers this one pixel for pixel, and on the Pi it was a
            //second full draw of every ball for nothing
            if (!_renderers[0].Potato)
            {
                _device.DepthStencilState = DepthStencilState.DepthRead;
                _device.RasterizerState = RasterizerState.CullClockwise;
                SetShell(BUBBLE_FAR_WALL);
                DrawBoth(camera);

                //The censuses count BALLS, not draws. Zeroing between the walls is what keeps that true of a
                //style that puts every ball out twice: DrawnCount is what a caller compares against the number
                //of bodies it collected, and LodTotals is what says whether the ladder is doing anything at this
                //distance — both nonsense at twice their size, and neither is a measure of how much work the
                //frame did.
                ResetCounts();
            }

            //And the near one, in the ordinary cull and writing depth for everything that comes after the
            //balls. The procedural meshes wind clockwise seen from OUTSIDE — the convention in CLAUDE.md —
            //so this is the pair of cull modes, not the other way round.
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            SetShell(BUBBLE_NEAR_WALL);
            DrawBoth(camera);

            _device.BlendState = blend;
            _device.DepthStencilState = depth;
            _device.RasterizerState = raster;
        }

        //Back to nothing drawn: BeginFrame's own zeroing, reused between a bubble's two walls.
        private void ResetCounts()
        {
            DrawnCount = 0;

            for (int lod = 0; lod < _lodTotals.Length; lod++) _lodTotals[lod] = 0;
        }

        //Which wall the next draw puts out. It has to agree with the cull mode set beside it: the shader turns
        //the geometric normal by this sign so both walls go through one piece of arithmetic, and a sign that
        //disagrees lights the shell inside out.
        private void SetShell(float wall)
        {
            foreach (InstancedModelRenderer renderer in _renderers) renderer.BubbleShell = wall;
        }

        /// <summary>
        /// One plane of buckets, at one pulse depth — a single instanced draw call per (type, LOD) pair that has
        /// anything in it. Both of <see cref="Draw"/>'s passes are this, which is what keeps them from drifting:
        /// there is one loop over the buckets and one place that knows how a ball is shaded (#76).
        /// </summary>
        private void DrawPlane(ICamera camera, bool still, float pulseDepth, float stillEmission)
        {
            int plane = still ? STILL_PLANE_STRIDE : 0;

            //Nothing loaded, nothing to set up: a frame with no magazine — the editor's, the menu backdrop's —
            //never touches a renderer for the still plane at all.
            bool any = false;
            for (int i = plane; i < plane + STILL_PLANE_STRIDE && !any; i++) any = _counts[i] > 0;
            if (!any) return;

            for (int lod = 0; lod < LodCount; lod++)
            {
                _renderers[lod].PulseDepth = pulseDepth;
                _renderers[lod].StillEmission = stillEmission;
            }

            for (int typeIndex = 0; typeIndex < TYPE_COUNT; typeIndex++)
                for (int lod = 0; lod < LodCount; lod++)
                {
                    int bucketIndex = plane + typeIndex * LodCount + lod;
                    int count = _counts[bucketIndex];
                    if (count == 0) continue;

                    DrawnCount += count;
                    _lodTotals[lod] += count;

                    BallType type = (BallType)(typeIndex + 1);

                    //The colour's figure (#737), stated for every bucket like its tint: the renderer picks the cue's
                    //program only where one is asked for and its shading has one
                    _renderers[lod].ColourCue = _colourCuePaints[typeIndex];

                    _renderers[lod].Draw(camera, _buckets[bucketIndex], count,
                        BasicEffectParamsProvider.GetEffectByType(type),
                        BasicEffectParamsProvider.GetDiffuseTintByType(type));
                }

            //And off again, so no other draw through these renderers - a special kind's plane, the rocks - inherits
            //the last colour's figure
            for (int lod = 0; lod < LodCount; lod++) _renderers[lod].ColourCue = default;
        }

        /// <summary>
        /// Releases every sphere mesh and every renderer's instance buffer. <b>Not</b> the effect,
        /// which the content manager owns and everything else in the scene shares.
        /// </summary>
        public void Dispose()
        {
            if (_meshes != null) foreach (SphereMesh mesh in _meshes) mesh?.Dispose();
            if (_renderers != null) foreach (InstancedModelRenderer renderer in _renderers) renderer?.Dispose();
            if (_rimMeshes != null) foreach (BallRimMesh rim in _rimMeshes) rim?.Dispose();
            if (_kindMeshes != null) foreach (PotatoKindMesh kind in _kindMeshes) kind?.Dispose();
            _bladeRenderer?.Dispose();
            _bladeMesh?.Dispose();
            _bladeRenderer = null;
            _bladeMesh = null;

            _meshes = null;
            _renderers = null;
        }

        //Mesh resolution by distance from the camera: the first level whose reach covers this ball, and the
        //coarsest for everything past the last reach. A linear scan over three thresholds, which beats anything
        //cleverer at this length. The reaches are this frame's, solved from the projected-size thresholds by
        //SolveLodDistances - which is why this is no longer static.
        internal int LodFor(float distanceSquared)
        {
            int lod = 0;
            while (lod < _lodDistanceSquared.Length && distanceSquared > _lodDistanceSquared[lod]) lod++;

            return lod;
        }

        //The one write into the buckets, which stood four times over before #76. Lazy on first use and doubling
        //when full, so nothing is allocated per frame once a scene has settled.
        /// <param name="still">Into the still plane rather than the breathing one — the loaded rounds (#252).</param>
        internal void Store(int typeIndex, int lod, in ModelInstance instance, bool still = false) =>
            StoreAt((still ? STILL_PLANE_STRIDE : 0) + typeIndex * LodCount + lod, instance);

        private void StoreAt(int bucketIndex, in ModelInstance instance)
        {
            ModelInstance[] bucket = _buckets[bucketIndex];
            int count = _counts[bucketIndex];

            if (bucket == null)
            {
                bucket = new ModelInstance[BUCKET_INITIAL_CAPACITY];
                _buckets[bucketIndex] = bucket;
            }
            else if (count == bucket.Length)
            {
                Array.Resize(ref bucket, bucket.Length * 2);
                _buckets[bucketIndex] = bucket;
            }

            bucket[count] = instance;
            _counts[bucketIndex] = count + 1;
        }
    }
}
