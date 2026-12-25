using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using Prazsky.Core.Screens;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.IO;

namespace BS3D.Screens
{
    /// <summary>
    /// The setting the front end stands in, at the <b>bottom of the stack</b> for the whole life of the
    /// program. Every menu page sits over it with <see cref="Screen.DrawsUnderlying"/>, so "a menu with no
    /// session still shows the world" is the stack working rather than a special case in the host's
    /// <c>Draw</c>; while a level is being played the <see cref="GameplayScreen"/> above it draws the
    /// setting itself (its gameplay is <i>interleaved</i> with it), and this screen lies dormant underneath.
    /// <para>
    /// Its update is the front end's motion: the camera's flight around the scene, and the adaptive quality
    /// probe that watches the frame rate while the menu is what is being drawn. Both stop the moment a session
    /// is on the stack, because the pages above only let this screen update while no game stands over it.
    /// </para>
    /// <para>
    /// Since #249 the setting it draws is not empty of the game: a random level's map hangs over the island
    /// — no physics, just the cluster and the glass over it — so the player sees at launch what a
    /// juicy map awaits them to shoot apart. The map is drawn again at random on every return to the front
    /// end (<see cref="BS3DGame.ReturnToMainMenu"/>). And since #1040 the gun stands under it
    /// (<see cref="MenuGun"/>), loaded in the map's own colours, and the camera now and then comes to it
    /// (<see cref="BlendGunPass"/>). Since #1214 it now and then climbs over the glass instead and looks down through it at
    /// the map, closing in until the cut and what it bends fill the frame (<see cref="BlendGlassPass"/>).
    /// </para>
    /// <para>
    /// And since #254 the camera does more than turn: it is <b>framed for the map that is actually hanging</b>
    /// (see <see cref="FrameOrbitFor"/>) and it <b>flies in to look at it</b> once a cycle (see
    /// <see cref="AdvanceOrbit"/>). Both halves answer the same complaint — a preview hung under its glass and
    /// then watched from a fixed 44 units away through a 60 degree lens reads as a speck floating short of the
    /// ceiling, whatever size the map is.
    /// </para>
    /// <para>
    /// And since #408 the camera is <b>never inside the map</b>: the pass keeps a floor of air off the
    /// cluster's bounding sphere, and a map the level picker asks to hang while the lens is in among the
    /// balls of the one before it waits until the lens has backed out of where it would stand — see
    /// <see cref="StepPreviewRequest"/>.
    /// </para>
    /// </summary>
    internal sealed class BackdropScreen : Screen
    {
        private readonly BS3DGame Game;

        //Its own generator, in the manner of the host's own private RANDOM: the menu's scene pick and its
        //map pick have no reason to share a stream.
        private static readonly Random RANDOM = new();

        //The preview the front end hangs: pure data, rolled at random out of the level set. The offset is
        //the very one a session would derive for the same map, so the cluster sits where it will sit when
        //played — and the glass is a pose rather than a body, because nothing ever steps this ceiling down.
        private BallsMap _previewMap;

        //What the rolled map's balls are made of (#258). The front end and a session share one render set, so
        //this is what this screen states before it draws rather than what it hopes is still standing there.
        private BallStyle _previewStyle = BallStyle.Beach;

        private Vector3 _previewOffset = Vector3.Zero;
        private Matrix _menuCeilingWorld = Matrix.Identity;

        //The frame's on-top slot (#600), made once so handing it to the host each frame allocates nothing
        private readonly Action _drawWordmark;

        //The gun the front end stands when no session's does (#1040), rebuilt with every map that hangs
        private readonly MenuGun _menuGun;

        public BackdropScreen(BS3DGame game)
        {
            Game = game;
            _drawWordmark = DrawWordmark;
            _menuGun = new MenuGun(game);

            //Rolled here rather than on first draw: the level set is loaded and the sky is up by the time the
            //host builds this screen, so the very first frame the front end ever shows already carries the
            //promise.
            RollPreviewMap();
            OpenAcrossFromTheGun();
        }

        #region How the hanging map is framed

        /// <summary>
        /// The measurements of the map hanging over the island — how wide it reaches about the orbit's axis,
        /// how tall it is and where its middle is. The heights the fly-in cranes between are not among them
        /// since #599: they are stated as angles of look (<see cref="CRANE_LOW_PITCH"/>) and turned into
        /// heights at the pass's own stand-off, which is solved per frame.
        /// <para>
        /// <b>Measurements and not stand-offs</b>, deliberately: which frustum axis a map is framed by flips
        /// with the shape of the window (the vertical FOV is what <c>CreatePerspectiveFieldOfView</c> takes, so
        /// a wider display only adds width), and a radius solved at load would be framing the shape of a window
        /// that a fullscreen switch has since changed. The stand-offs come off these every frame instead — see
        /// <see cref="WideRadius"/> and <see cref="CloseRadius"/>, which is also where the arithmetic that
        /// turns an extent into a distance is written once.
        /// </para>
        /// <para>
        /// <b>Solved per map rather than stated</b> (#254), because the shipped set runs from a layout six levels
        /// deep (<c>Hopper</c>) to columns of thirty (<c>Bolt</c>, <c>Totem</c>), and a deep field is hung higher
        /// than a shallow one on top of that (<see cref="GameplayScreen.FitClusterWorldOffset"/> raises a field
        /// whose floor would otherwise start past the death line).
        /// One fixed radius and one fixed aim height cannot hold both ends of that: the figures they replaced
        /// framed neither, and looked most wrong on the smallest maps, which is where the complaint came from.
        /// </para>
        /// </summary>
        private readonly struct OrbitFraming
        {
            /// <summary>
            /// How far the field's footprint reaches from the orbit's own axis — its circumradius, which is
            /// exactly the widest it ever presents as the camera goes round it (an axis-aligned box of half
            /// extents a and b shows <c>a·|sin θ| + b·|cos θ|</c>, largest at the diagonal).
            /// </summary>
            public readonly float SpanXZ;

            /// <summary>Half the hanging cluster's own height, ball surface to ball surface.</summary>
            public readonly float HalfHeight;

            /// <summary>The middle of the hanging cluster in world Y: what both legs aim at.</summary>
            public readonly float CentreY;

            /// <summary>
            /// The bounding sphere about <see cref="CentreY"/>: what a clearance has to be measured off, since
            /// it is the one figure that bounds the cluster from every bearing and every height at once.
            /// </summary>
            public float Span => MathF.Sqrt(SpanXZ * SpanXZ + HalfHeight * HalfHeight);

            /// <summary>World Y of the glass's top face over the cluster: what the pass over the glass looks down at (#1214).</summary>
            public readonly float PlateTopY;

            /// <summary>
            /// Where the plate's (+, +) cable rises off the axis, in X and Z (<see cref="CeilingRigging.CableOffset"/>); the
            /// other three mirror it. What a lens over the glass keeps clear of (#1214).
            /// </summary>
            public readonly float CableX, CableZ;

            /// <summary>How far the four cables stand off the axis.</summary>
            public float CableReach => MathF.Sqrt(CableX * CableX + CableZ * CableZ);

            public OrbitFraming(float spanXZ, float halfHeight, float centreY, float plateTopY, float cableX, float cableZ)
            {
                SpanXZ = spanXZ;
                HalfHeight = halfHeight;
                CentreY = centreY;
                PlateTopY = plateTopY;
                CableX = cableX;
                CableZ = cableZ;
            }

            /// <summary>
            /// What the front end frames with no map hanging at all — the no-readable-level fallback. The
            /// drain's mouth stands in for the cluster, because with nothing hanging over the island the hole
            /// in the middle of it is what the flight is going round; the aim height is the one the fixed orbit
            /// used before any of this was solved. No plate hangs, so the pass over the glass is never flown
            /// over it: its plate figures are the aim height and the axis, finite so a drift to or from it stays so.
            /// </summary>
            public static readonly OrbitFraming Bare =
                new(ArenaIsland.FUNNEL_TOP_RADIUS, 0f, 5f, 5f, 0f, 0f);

            public static OrbitFraming Lerp(in OrbitFraming from, in OrbitFraming to, float amount) => new(
                MathHelper.Lerp(from.SpanXZ, to.SpanXZ, amount),
                MathHelper.Lerp(from.HalfHeight, to.HalfHeight, amount),
                MathHelper.Lerp(from.CentreY, to.CentreY, amount),
                MathHelper.Lerp(from.PlateTopY, to.PlateTopY, amount),
                MathHelper.Lerp(from.CableX, to.CableX, amount),
                MathHelper.Lerp(from.CableZ, to.CableZ, amount));
        }

        //What the camera is flying to today, and what it is drifting towards. Two of them rather than one
        //because the map under the camera CHANGES while the camera is up: every return to the front end rolls
        //a new preview (BS3DGame.ReturnToMainMenu), and a solved framing applied on the frame it lands would
        //be a cut in radius and aim height on a camera that is otherwise never cut. It drifts instead.
        private OrbitFraming _framing = OrbitFraming.Bare;
        private OrbitFraming _framingTarget = OrbitFraming.Bare;
        private bool _framingSet;

        //How quickly it drifts, as the time constant of an exponential approach — about 95 % of the way there
        //in three times this. Off elapsed seconds and not a frame count, like everything else here.
        private const float FRAMING_EASE_SECONDS = 1.2f;

        //And how quickly it drifts while a map is WAITING to hang because the lens stands where its balls
        //would be (#408, see StepPreviewRequest): brisk, so the player who stopped on a tile sees its level
        //within a second rather than watching the camera amble out of the way. Still an ease and not a cut.
        private const float CLEARING_EASE_SECONDS = 0.3f;

        //What the front end actually has hanging, as a framing — where the drift goes back to if a map that
        //was waiting to hang is dropped before it did (the picker's focus moved on, or a session took over).
        private OrbitFraming _hungFraming = OrbitFraming.Bare;

        //=== HOW MUCH OF THE FRAME EACH LEG FILLS ===

        //THE WIDE LEG'S JOB IS THE WHOLE SCENE, and the island is what measures it: a disc of radius R sits
        //wholly inside a frustum of half-angle t at any distance past R / sin(t), so this is that distance
        //with the share held off the frame's own edge. The HORIZONTAL half-angle is the one that binds on any
        //window wider than it is tall, which is why the aspect is read every frame rather than baked in — the
        //44 this replaces was one number for every window shape, and it left about 15 % of a widescreen
        //frame's width on the table. It comes out near 38 units at 16:9, 40 at 16:10, 45 at 4:3, 34 at 21:9.
        private const float ISLAND_FRAME_SHARE = 0.95f;

        //THE WIDE LEG'S OTHER JOB IS NOT TO CROP THE MAP, which is a guarantee rather than a framing rule: no
        //shipped level reaches it — the tallest column and the widest footprint both solve to about 23 units
        //against the 38 the island asks for — and it exists for the hand-built map deeper or broader than
        //anything in the set. Deliberately generous, because a wide leg pulled out to frame a monster map
        //tightly would be showing less of the scene it is there to establish.
        private const float WIDE_MAP_SHARE = 0.72f;

        //THE FLY-IN'S JOB IS THE MAP AT BALL-FILLING DETAIL, and the share states how much of the frame's
        //half-angle the map is asked to overfill — 1.6 of it, enough that the fit below is never what holds
        //a pass back on any plausible map and the clearance floor is the whole answer. The old 0.8 framed
        //the map as an object with its glass in shot; the owner's ruling on that pass was that the balls
        //never came into detailed view, and detail is what an over-full frame is.
        private const float CLOSE_MAP_SHARE = 1.6f;

        //And what the fly-in may not do, whatever the arithmetic above asks for: come nearer the cluster than
        //this. A unit and a half of air off the cluster's bounding SPHERE — a floor on the distance to any
        //ball at any bearing and any point of the crane, and margin for the near plane with it. It is measured
        //in the horizontal alone, and the lens's height only adds to its true distance. The sphere bounds the
        //FIELD's footprint too, so the same floor keeps the lens clear of the glass plate — which, since the
        //crane never climbs past the aim any more (#599), it does not come near anyway.
        //
        //This used to be 10, and for a reason that is gone. The 3D wordmark hung 7 units in front of the lens
        //with depth writes on (TitleWordmark.DISTANCE) and its far corners reached about 8.5 out, so a ball
        //nearer than that was a ball drawn THROUGH the game's own name — and the clearance, not the map fit,
        //was what held nearly every shipped level's pass at 21-24 units (#254). The title has stepped aside
        //for the pass ever since — shrunk to a small corner mark — and the floor fell to what only the lens
        //needs: the owner's ruling on the first version of that (#261) was that the title should not vanish
        //but stay small. Since #600 the title stands in front of the whole scene, so no ball passes in
        //front of it at any distance and the title sets no floor here at all.
        private const float CLOSE_CLEARANCE = 1.5f;

        //How far either way a cycle rolls its clearance (#261's "one pass skims closer among the balls than
        //the last", #408's home for it): a fraction of CLOSE_CLEARANCE, so the air runs 0.9 to 2.1 units.
        //It was a scale of 0.95–1.05 on the whole stand-off until #408, and that ate the floor rather than
        //jittering around it — at 0.95 of (span + 1.5) a wide map kept a third of a unit — which was also
        //what made the deferred hang below unreachable on such a map: it waits for half the floor.
        private const float CLOSE_CLEARANCE_JITTER = 0.4f;

        //How much air a map has to have off the lens before it is HUNG (#408) — half the pass's floor, and
        //the two are different questions. The floor is where the pass settles; this is only whether a ball
        //of the incoming map could stand at the lens on the frame it appears, while the drift is still
        //carrying the lens out to the full figure. Below the smallest clearance a cycle can roll, so a
        //waiting map always gets hung.
        private const float HANG_CLEARANCE = CLOSE_CLEARANCE * 0.5f;

        //=== THE HEIGHTS ===

        //How far under its target the lens sits on the wide leg. Small, so the frame stays a look ACROSS the
        //scene rather than down onto it — which is what shows most of a city, a sea or a mountain range at
        //once — and the same 2 units the fixed pose had, now measured off the map's own middle instead of off
        //a constant that only suited a map of one depth.
        private const float WIDE_LENS_DROP = 2f;

        //Where the fly-in's crane starts and ends, stated as how steeply the lens LOOKS UP at the middle of the
        //cluster (#599) — and both are upward, so there is no moment of the cluster's pass at which the camera
        //looks down on the map. (The pass over the glass, #1214, is the one leg that does: the owner asked for
        //it on 2026-11-20, a deliberate view from above of its own, which reverses this ruling for that leg
        //alone.) It starts low and steep, where the underside is the face in frame and the sky behind
        //it says the thing hangs, and it climbs to a shallow look that is still up: CRANE_HIGH_PITCH is about
        //the wide leg's own (WIDE_LENS_DROP over the wide stand-off comes to 3 degrees at 16:9), so the
        //retreat pulls straight back out onto the establishing turn without tipping. The steep end is a
        //little steeper than the play view's own look up at its cluster (about 14 degrees), which is the
        //view the owner named as the right one.
        //
        //Until #599 these were heights off the cluster's bottom and top ball — two units under it and one
        //and a half over it — and half the cycles ran the crane from the top down (#261's roll). The owner's
        //playtest ruling was that the pass started too high and looked down on the map: from over the top the
        //lens looked down at 22 degrees (measured on One, 385 balls) before it came down the map at all.
        //Angles rather than heights, too, because a height off the cluster meant a different look at every
        //stand-off: two units under a flat pancake at eleven units out is a different camera from two units
        //under a column at fifteen. An angle is the same look whatever the map and whatever the window, and
        //it turns into a height against the pass's stand-off where that is solved, every frame.
        private static readonly float CRANE_LOW_PITCH = MathHelper.ToRadians(18f);
        private static readonly float CRANE_HIGH_PITCH = MathHelper.ToRadians(4f);

        //The floor under all of it: the deepest fields hang their bottom level a hand's breadth over the death
        //line, and a crane that started low under THAT would put the lens through the island's stone. Held
        //this far over the arena's top face instead, which is a low, near-grazing look up at the cluster
        //rather than a shot from inside the rock. It only ever raises the lens, and every aim sits well over
        //it (the shallowest field's middle is several units higher), so it cannot turn the look downward.
        private static readonly float LENS_FLOOR_Y = ArenaIsland.TOP_Y + 4f;

        //=== THE SCENE'S OWN GROUND ===

        //How far inside the scene's open ground (BS3DGame.OpenGroundRadius, the city's clearing or the forest's ring of poles)
        //the lens is held (#1039).
        //The wide leg stands further out the narrower the window, since the island has to fit the frame's HORIZONTAL
        //half-angle: 46.5 units at aspect 1.25 (the owner's half-screen window), and the cities' first towers stand at
        //about 50, with the lens among their floors. A facade a few units off the lens sweeps the frame's edge as a wall,
        //so the margin is a street's worth of air, not the near plane's. Past it the lens stays put and the field of view
        //widens instead (OpenGroundFieldOfView): the framing is what the fit asked for, from a nearer lens.
        private const float OPEN_GROUND_MARGIN = 6f;

        //And the widest the field of view may open to hold that framing: past it the lens goes on out, which only a window
        //taller than it is wide asks for
        private static readonly float OPEN_GROUND_MAX_FOV = MathHelper.ToRadians(100f);

        /// <summary>
        /// Solves how the camera frames one hanging map, and hands the result to the flight as the framing to
        /// drift towards. Run once per map — as the front end rolls a preview, and as a session installs a
        /// level, since the fly-out at the end of a level (<see cref="ResultPage"/>) flies onto this same orbit
        /// and would otherwise be framing whatever map the MENU last rolled rather than the one the player has
        /// just finished.
        /// <para>
        /// <b>The cluster's own extent, not the field's.</b> The empty levels at the bottom of a field are
        /// growth room for shot balls and are what <see cref="GameCameraFit"/> must frame — a ball is going to
        /// land there. Nothing lands in a preview, so framing them would be framing several units of nothing
        /// and pushing the map that is actually there up into the top of the shot. The footprint IS the
        /// field's, off <see cref="CeilingPlate.FootprintFor"/> like every other reader of it: that is what
        /// the glass covers, and the glass is part of what a fly-in is looking at.
        /// </para>
        /// </summary>
        /// <param name="map">The map hanging over the island, centred.</param>
        /// <param name="topLevelY">
        /// World Y the field's topmost level of balls actually <b>hangs</b> at — which is
        /// <see cref="BallsConstraintsBuilder.CeilingRestY"/> of the plate's centre and not the lattice height
        /// <see cref="GameplayScreen.FitClusterWorldOffset"/> hands back, since a cluster held by the ceiling
        /// socket settles a diameter under that plate. Both callers pass the settled figure; passing the
        /// lattice one would frame the map a unit below where it is drawn.
        /// </param>
        internal void FrameOrbitFor(BallsMap map, float topLevelY)
        {
            //A session installing its level supersedes whatever the picker was still waiting to hang (#408):
            //the front end is about to go dormant, and the map it comes back to is rolled afresh anyway
            DropPending();

            if (map == null)
            {
                _hungFraming = OrbitFraming.Bare;
                SetFraming(OrbitFraming.Bare);
                return;
            }

            ApplyFraming(SolveFraming(map, topLevelY), map);
        }

        /// <summary>
        /// Takes a solved framing as the one the front end has hanging and the one the flight drifts towards,
        /// and writes the one <c>[orbit]</c> line — at the window's CURRENT shape, which is what makes it a
        /// reading of the fit rather than a restatement of it: the two stand-offs are solved per frame and
        /// move with a resize.
        /// </summary>
        private void ApplyFraming(in OrbitFraming framing, BallsMap map)
        {
            _hungFraming = framing;
            SetFraming(framing);

            Console.WriteLine($"[orbit] framed for {map.GetBallsCount()} balls:"
                + $" reach {framing.SpanXZ:F1} x {framing.HalfHeight:F1}"
                + $", aim y {framing.CentreY:F1}"
                + $", wide {WideRadius(framing):F1}"
                + $", close {CloseRadius(framing, CLOSE_CLEARANCE):F1}"
                + $", crane y {CraneHeight(framing, CloseRadius(framing, CLOSE_CLEARANCE), 0f):F1}"
                + $" to {CraneHeight(framing, CloseRadius(framing, CLOSE_CLEARANCE), 1f):F1}"
                + $" (up {MathHelper.ToDegrees(CRANE_LOW_PITCH):F0} to {MathHelper.ToDegrees(CRANE_HIGH_PITCH):F0} deg)"
                + OpenGroundNote(WideRadius(framing)));
        }

        /// <summary>
        /// The measurements of one hanging map (see <see cref="OrbitFraming"/>), solved and not yet applied —
        /// so a map that has to wait before it hangs (#408) can be measured for the wait.
        /// </summary>
        private static OrbitFraming SolveFraming(BallsMap map, float topLevelY)
        {
            XZLevel size = map.GetStaticBallsArraySize();
            byte topLevel = (byte)(size.Level - 1);

            //Ball surfaces rather than ball centres at both ends: the fit is a bounding volume, and half a
            //unit is a tenth of the smallest cluster's whole height.
            float topY = topLevelY + BallRenderSet.BALL_RADIUS;
            float bottomY = topLevelY
                - (topLevel - map.GetLowestOccupiedLevel()) / Constants.SQRT_TWO
                - BallRenderSet.BALL_RADIUS;

            float centreY = (topY + bottomY) * Constants.HALF;

            //The bounding SPHERE of what hangs, about the point both legs aim at. A sphere because the camera
            //orbits: any box would present a different width at every bearing, and a fit that breathed once a
            //turn is the one thing worse than a fit that is too far out.
            float halfX = CeilingPlate.FootprintFor(map.StageSizeX) * Constants.HALF;
            float halfZ = CeilingPlate.FootprintFor(map.StageSizeZ) * Constants.HALF;

            //The glass over it (#1214): the top level's crowns meet the plate's underside (BallsConstraintsBuilder.CeilingRestY),
            //so its top face is a plate's thickness over them; and its cables, off the same corners the rigging stands them on
            Vector2 cable = CeilingRigging.CableOffset(map.StageSizeX, map.StageSizeZ);

            return new OrbitFraming(
                MathF.Sqrt(halfX * halfX + halfZ * halfZ),
                (topY - bottomY) * Constants.HALF,
                centreY,
                topY + CeilingPlate.THICKNESS,
                cable.X,
                cable.Y);
        }

        /// <summary>
        /// The lens's height on the crane at <paramref name="rise"/> (0 its low start, 1 its high end), watched
        /// from <paramref name="radius"/> out: the height from which the look up at the cluster's middle is
        /// the crane's pitch at that point (#599). Always under the aim, since both ends of the crane look up;
        /// never under <see cref="LENS_FLOOR_Y"/>.
        /// </summary>
        private static float CraneHeight(in OrbitFraming framing, float radius, float rise) =>
            MathF.Max(LENS_FLOOR_Y,
                framing.CentreY - radius * MathF.Tan(MathHelper.Lerp(CRANE_LOW_PITCH, CRANE_HIGH_PITCH, rise)));

        /// <summary>
        /// Takes a solved framing as the one to drift towards — and as the one the camera is already at, if
        /// this is the first map to hang here at all. There is nothing to ease from on the frame the program
        /// starts on, and easing anyway would open the front end on a pose the arithmetic never asked for.
        /// </summary>
        private void SetFraming(OrbitFraming framing)
        {
            _framingTarget = framing;

            if (!_framingSet)
            {
                _framing = framing;
                _framingSet = true;
            }
        }

        /// <summary>
        /// The frame's two half-angles at the window's current shape. The vertical one is the lens's own —
        /// <c>CreatePerspectiveFieldOfView</c> takes the vertical FOV, so a wider display adds width and
        /// nothing else — and the horizontal one follows from it and the aspect. Which of the two binds a fit
        /// flips with the window, which is why every fit here asks for both.
        /// </summary>
        private void FrameHalfAngles(out float vertical, out float horizontal)
        {
            vertical = FOV * Constants.HALF;
            horizontal = MathF.Atan(MathF.Tan(vertical) * Game.Camera.AspectRatio);
        }

        /// <summary>
        /// How far out an object of half-extent <paramref name="reach"/> has to be watched from to fill
        /// <paramref name="share"/> of a frame half-angle: the tangent-line condition, written once because
        /// four fits here want it.
        /// </summary>
        private static float StandOffFor(float reach, float halfAngle, float share) =>
            reach / MathF.Sin(halfAngle * share);

        /// <summary>
        /// The wide leg's stand-off: the furthest of the three things it has to hold at once — the island
        /// whole across the frame, and the hanging map uncropped on either frustum axis.
        /// </summary>
        private float WideRadius(in OrbitFraming framing)
        {
            FrameHalfAngles(out float vertical, out float horizontal);

            return MathF.Max(
                StandOffFor(ArenaIsland.RADIUS, horizontal, ISLAND_FRAME_SHARE),
                MathF.Max(
                    StandOffFor(framing.HalfHeight, vertical, WIDE_MAP_SHARE),
                    StandOffFor(framing.SpanXZ, horizontal, WIDE_MAP_SHARE)));
        }

        /// <summary>
        /// The fly-in's stand-off: as near as the map can be framed on the axis that binds, held off by
        /// <paramref name="clearance"/> — the cycle's roll about <see cref="CLOSE_CLEARANCE"/>, which is what
        /// actually decides it on nearly every shipped level. The clearance is the parameter and not the
        /// figure, so that a cycle's roll can only ever move the pass INSIDE the floor's own range (#408).
        /// </summary>
        private float CloseRadius(in OrbitFraming framing, float clearance)
        {
            FrameHalfAngles(out float vertical, out float horizontal);

            return MathF.Max(
                framing.Span + clearance,
                MathF.Max(
                    StandOffFor(framing.HalfHeight, vertical, CLOSE_MAP_SHARE),
                    StandOffFor(framing.SpanXZ, horizontal, CLOSE_MAP_SHARE)));
        }

        /// <summary>
        /// Whether the lens, where the flight last put it, stands clear of a map framed as
        /// <paramref name="framing"/> by <see cref="HANG_CLEARANCE"/> — outside its bounding sphere by that
        /// much, which is the one test that holds from every bearing and every height of the crane at once.
        /// The pose is last frame's, since the request is stepped before the flight; a frame's movement is
        /// nothing against the margin.
        /// <para>
        /// <b>Or, on the pass over the glass, over the map's glass</b> (#1214): the sphere reaches well over the plate's top
        /// face, and a lens on that pass is inside it most of the time, though nothing of the map is near it. Over the plate
        /// and off its cables (<see cref="GlassPass.ClearAbove"/>) it is clear of everything the map hangs, so the map can
        /// hang under it; without this a map the level picker asked for would wait out the whole pass. The other legs keep
        /// the sphere alone, as they always have.
        /// </para>
        /// </summary>
        private bool LensClearOf(in OrbitFraming framing) =>
            Vector3.Distance(_lens, new Vector3(0f, framing.CentreY, 0f)) >= framing.Span + HANG_CLEARANCE
            || (_glassPass && GlassPass.ClearAbove(_lens, framing.PlateTopY, framing.CableX, framing.CableZ));

        #endregion

        #region The flight

        //The menu camera orbits the scene's origin in XZ. The angle is advanced by elapsed seconds, never by
        //a frame count, so the turn takes the same time on any machine.
        //It opens across the drain from the gun (OpenAcrossFromTheGun, #1398).
        private float _angle;

        //And how far into the current fly-in cycle it is, on that same clock and for that same reason.
        private float _flightClock;

        //The way off the lens the result page left wandering (#1300), 1 with nothing to come back from
        private const float RETURN_SECONDS = 2.5f;
        private float _return = 1f;
        private Vector3 _returnPosition, _returnTarget;
        private float _returnFov, _returnRoll;

        /// <summary>
        /// How far the wide leg's aim is dropped BELOW the cluster's middle, as a fraction of the frame's
        /// own half-height (#472). Dropping the aim raises the subject in the frame, so this is "put the
        /// cluster this much higher" stated in the only unit that means the same thing at every aspect and
        /// every stand-off. 0 is the main menu's framing and the default.
        /// <para>
        /// The level picker asks for it while its page is up and releases it on leaving: the page's own
        /// question is <i>what does this level look like</i>, and it was being answered behind the widgets
        /// asking it.
        /// </para>
        /// </summary>
        internal float FramingLift { get; set; }

        /// <summary>
        /// Hold the flight on its <b>wide leg</b> (#472): the fly-in among the balls exists to show them in
        /// detail on the main menu, and under the picker it puts the lens inside a cluster the player is
        /// trying to see whole. Held, every tile gets the same establishing view.
        /// <para>
        /// It does not freeze an excursion already under way — that would snap the lens — and it does not
        /// stop the orbit: the clock simply stops at the end of the wide leg, so the camera goes on turning
        /// and never leaves it. Clearing this resumes from exactly there.
        /// </para>
        /// </summary>
        internal bool HoldWideLeg { get; set; }

        //The scene's own establishing tour, replayed on demand from the scene menu (#406). It is the very
        //same ChapterIntro a chapter's opening level runs - not a second flight built to look like it - so
        //what the player reviews here is what they will be shown in play, and a change to one is a change
        //to both. The front end has no gun to aim and no level to play (its gun - the menu's own, #1040, or a kept session's,
        //#650 - only stands there, and nothing about the tour follows it), so what it hands over as the "gameplay pose" is
        //its own orbit: the tour's last key is where the menu camera already stands, which is what makes
        //the blend back onto the flight a nudge between near-identical poses rather than a cut.
        private readonly ChapterIntro _tour = new();
        private static readonly Random TOUR_RANDOM = new();

        /// <summary>Whether a replayed tour is on the camera right now (#406).</summary>
        internal bool TourEngaged => _tour.Engaged;

        /// <summary>The tour's own clock, for the skip hint the Scene page shows over it (#861): whether it is still flying
        /// (not easing home), how long it has flown and how long it has left.</summary>
        internal bool TourRunning => _tour.Running;
        internal float TourElapsed => _tour.Elapsed;
        internal float TourRemaining => _tour.Remaining;

        /// <summary>
        /// Plays the current scene's own observation tour against the menu's backdrop (#406), from where the
        /// camera stands. Ignored while one is already running, so leaning on the scene list does not stack
        /// flights.
        /// </summary>
        internal void PlayTour() => PlayTour(TOUR_RANDOM);

        /// <summary>The tour on <paramref name="random"/>'s rolls: a benchmark's (#988) seeds it, so two runs fly one path.</summary>
        internal void PlayTour(Random random)
        {
            if (_tour.Engaged) return;

            //The wide leg's own pose IS the pose the tour returns to, so it is what goes in as the
            //"gameplay" one. Taken from the live camera rather than re-solved: the flight may be anywhere
            //in its cycle when the player asks, and the tour has to land where the camera actually is.
            Vector3 centre = new(0f, _framing.CentreY, 0f);

            //Its aim with it, which is not the centre: a gun on the near rim lowers it (#1398), and a tour that landed on the
            //centre would tip the view after it had landed.
            _tour.Begin(centre, Vector3.Distance(_lens, centre), _lensFov, _lens, _lensAim,
                Game.SceneViewpointAt, random, Game.IntroPrologue(_lensFov, random, _lens, _lensAim));

            Console.WriteLine($"[tour] {SceneRenderer.SceneName(Game.Scene)}: {_tour.Describe()}");
        }

        /// <summary>Cuts a replayed tour short: a skip key pressed while the Scene page stands aside for it (#861).</summary>
        internal bool TrySkipTour() => _tour.TrySkip();

        //Where the flight last put the lens — what a map waiting to hang is measured against (#408). The
        //orbit's own pose and not the camera's: under the result page the camera is a blend of this and the
        //gun's, and the question is where the FLIGHT stands, since that is what the hang would land under.
        private Vector3 _lens = new(0f, 0f, 1e4f);

        //What it looks at there, and its field of view, which the scene's open ground can widen (#1039): what a tour flown from
        //the lens ends on
        private Vector3 _lensAim;
        private float _lensFov = FOV;

        //=== THE CYCLE, ROLLED FRESH AT THE TOP OF EVERY ONE ===
        //
        //The front end's camera is not a carousel: it holds the wide establishing turn for a stretch, then
        //leaves it, comes in over the island, cranes along the hanging map while it circles, and backs out
        //again (#254 — "the camera just flies around the scene and looks at it"). Then it does it again,
        //from wherever the bearing has reached by then — and since the owner's follow-up ruling on #261 no
        //two arrivals are shaped alike either: each leg's length is rolled within the range its constant
        //below names (the first figure is the floor, the second the jitter above it) and this pass's clearance
        //jitters either way, so the same map is never visited the same way twice. The crane's direction was
        //rolled too until #599 — over the top as often as from under the bottom — and is not any more: it
        //always climbs from its low, steep look to its shallow one, because the owner's ruling is that the
        //cluster's pass starts low and looks up the whole way, and a pass that started over the top began by
        //looking down on the map. (The pass over the glass, #1214, is the one excursion that looks down: the
        //owner's own ask, a leg of its own, below.)
        //
        //THE WIDE LEG'S ROLL HAS A FLOOR, and the reason is not variety: BS3DGame.TuneQualityToFrameRate is
        //driven off this screen's Update, and it reaches a verdict from a 1.5 s warm-up and 1.5 s windows —
        //so the whole probe settles inside the first ten seconds of a front end, and the wide roll STARTS at
        //twelve so that every verdict is a wide one (the jitter only ever lengthens the hold; #261 cut the
        //hold itself from 30, which stood three times longer than the ask it was serving). A cycle that flew
        //in sooner would be handing the probe a frame with the cluster filling it and letting THAT decide
        //the tier the whole game runs at. Three routes that reopen the probe from the front end put the
        //flight back at the top of the wide leg with it: a fresh program, a rolled preview (returning from a
        //level, which is what ReopenQualityProbe answers) and a release from the result screen all start the
        //clock at zero. Four reopen it wherever the flight has got to: the fullscreen toggle, a change of the
        //render resolution and Auto quality turned back on (all three while the flight goes on under Settings),
        //and a hot phone's re-measure (BS3DGame.WatchDeviceHeat). Over the cluster's pass and the gun's that is
        //left alone — measured, the cluster's pass is not the expensive half (see "The wide leg's length is the
        //probe's" in docs/game-shell/menu-camera.md), and the probe only ever steps down. The pass over the glass
        //(#1214) is not judged at all: Update tells the probe so for as long as it flies. Its pane fills the frame
        //and bends a copy of the scene taken at it every frame, over the cluster seen from just above, and measured
        //on the desktop at High the frame at the glass is 1.7 to 2.8 times the wide leg's, and over a bubble
        //map under the floor a 75 Hz display sets (the figures under "The pass over the glass" in the same
        //document); no phone's price for it is known.
        private const float WIDE_SECONDS = 12f, WIDE_JITTER_SECONDS = 8f;
        private const float APPROACH_SECONDS = 3.5f, APPROACH_JITTER_SECONDS = 1.5f;
        private const float CLOSE_SECONDS = 16f, CLOSE_JITTER_SECONDS = 8f;
        private const float RETREAT_SECONDS = 7f, RETREAT_JITTER_SECONDS = 3f;

        //This cycle's rolled legs and its roll of the clearance. The initial values are the floors, so the
        //very first frames of a program fly a sane cycle even before RollCycle has been near them — though
        //the constructor's RollPreviewMap resets the clock and rolls one anyway.
        private float _wideSeconds = WIDE_SECONDS;
        private float _approachSeconds = APPROACH_SECONDS;
        private float _closeSeconds = CLOSE_SECONDS;
        private float _retreatSeconds = RETREAT_SECONDS;

        //How much air this pass leaves off the balls — CLOSE_CLEARANCE rolled within CLOSE_CLEARANCE_JITTER
        //either way, so one pass skims closer among the balls than the last one did, and none of them closer
        //than the floor allows.
        private float _closeClearance = CLOSE_CLEARANCE;

        //=== THE PASS AT THE GUN (#1040) ===
        //
        //Now and then an excursion goes to the gun instead of the cluster: the lens leaves the wide turn, comes in over the island to
        //stand a few units behind and above the gun, turns round it (GunPass says how) so the loading window and the round in it are
        //seen from both flanks and from over the breech, and goes back out. One cycle in three, dealt with the others (ExcursionBag), and never
        //under the picker: the same clock, the same Closeness and the same hold (HoldWideLeg) as the cluster's pass, so the wide leg
        //the quality probe measures (above) is untouched and the held wide leg is held. It stays out of the cluster by the same sphere
        //the cluster's pass keeps off (#408) and inside a city's clearing (#1039).
        //Longer in the approach and the retreat than the cluster's, because the lens swings round the island to reach the gun's side
        //and a quarter of a turn in three seconds is a sweep and not a flight; the close leg is the time to turn round the gun.
        private const float GUN_APPROACH_SECONDS = 5f, GUN_APPROACH_JITTER_SECONDS = 2f;
        private const float GUN_CLOSE_SECONDS = 10f, GUN_CLOSE_JITTER_SECONDS = 6f;
        private const float GUN_RETREAT_SECONDS = 6f, GUN_RETREAT_JITTER_SECONDS = 3f;

        //How much of the frame's narrower half-angle the barrel's reach (CannonRig.BarrelReach, the trunnions to the cascabel) fills
        //at the stand-off, and the scale a pass rolls on it: 0.85 to 1.25 of the fit, so one pass is tighter on the gun than the last.
        //Photographed: at 0.85 the carriage's trail legs just leave the frame's foot and the window and the rounds in it fill the
        //middle; at 1.25 the gun stands in the island's foreground with the cluster overhead, whole.
        private const float GUN_FRAME_SHARE = 0.7f;
        private const float GUN_STAND_OFF_SCALE = 0.85f, GUN_STAND_OFF_JITTER = 0.4f;

        //How far over the trunnions the lens stands (rolled): high enough to look down into the slot on the barrel's top face
        //from the flanks, where it would be edge-on from level with the gun
        private const float GUN_LIFT = 3f, GUN_LIFT_JITTER = 2f;

        //How much air the lens keeps off the cluster's bounding sphere on this pass: more than the cluster's own close pass leaves
        //(CLOSE_CLEARANCE), because this pass is not about the cluster and a ball filling a corner of the frame is only noise there.
        //The sweep stays on the gun's outer side, so the sphere only binds on a map whose reach is long for its footprint.
        private const float GUN_CLUSTER_AIR = 3.5f;

        //This cycle's pass at the gun: whether it was rolled (the intent), whether the excursion has turned to it (the pass, decided as
        //the excursion begins and false through the wide leg), and what it rolled. The swing is the lens's bearing off the wide turn's,
        //unwrapped so it is continuous through the pass; the anchor is the gun's trunnions, kept so a gun that goes mid-pass leaves the
        //lens heading where it was.
        private bool _gunIntent, _gunPass;
        private float _gunApproachSeconds = GUN_APPROACH_SECONDS;
        private float _gunCloseSeconds = GUN_CLOSE_SECONDS;
        private float _gunRetreatSeconds = GUN_RETREAT_SECONDS;
        private float _gunStandOffScale = GUN_STAND_OFF_SCALE;
        private float _gunLift = GUN_LIFT;
        private float _gunDirection = 1f;
        private float _gunSwing;
        private bool _gunSwingSet;
        private Vector3 _gunAnchor;

        //=== THE PASS OVER THE GLASS (#1214) ===
        //
        //Now and then an excursion goes over the glass instead: the lens leaves the wide turn, climbs over the plate to look almost
        //straight down at the map from a height, comes down to a few units over the glass while it turns a quarter of the way round,
        //lingers there with the cut and what it bends filling the frame, and climbs back out (GlassPass says how). The one leg of
        //the flight that looks down: #599's "never looks down" holds for the cluster's pass, and this leg is the owner's own ask of
        //2026-11-20. Dealt from the excursions' bag with the gun's and the cluster's (ExcursionBag, #1324), so it comes every third
        //excursion and first on a fresh front end, not when a draw happens to fall its way; never under the picker, by the
        //same clock, Closeness and hold as the other two; and only where the tier bends what is behind the pane
        //(BS3DGame.RefractsCeiling): over a plain pane the pass would show a flat plate from above and nothing it was flown for.
        //And only where the middle of the close frame has the cluster under it (GlassPass.Cover, #1324): a map with too little
        //there would show the cut over the floor, and flies the cluster's pass instead.

        //The approach is long because the lens climbs from beside the island to high over the plate; the close leg is the
        //descent to the glass (GlassPass.DESCENT_SHARE of it) and the turn up and out into the slanted look (GlassPass.SLANT_FROM
        //to SLANT_TO, #1372, which made it five seconds longer), one movement; the retreat flies on out of the slant
        private const float GLASS_APPROACH_SECONDS = 5f, GLASS_APPROACH_JITTER_SECONDS = 2f;
        private const float GLASS_CLOSE_SECONDS = 19f, GLASS_CLOSE_JITTER_SECONDS = 6f;
        private const float GLASS_RETREAT_SECONDS = 6f, GLASS_RETREAT_JITTER_SECONDS = 3f;

        //How high over the plate's top face the descent ends (rolled): near enough that two or three of the cut's diamonds
        //(CeilingPlate.CUT_PERIOD) span the frame's height, so what shows through each facet is a ball or two bent apart
        private const float GLASS_NEAR_HEIGHT = 3.5f, GLASS_NEAR_JITTER = 2.5f;

        //Medium's floor under that roll (#1242): the plate whole in the frame with the island round it, where the Neon City
        //holds 13.2 ms at the glass on a GTX 1060 at 1080p (8 units: 16.7)
        private const float GLASS_NEAR_HEIGHT_MEDIUM = 12f;

        //Where there is no roof over the island (SceneRenderer.RoofAbove's infinity), a ceiling the far height never reaches,
        //finite so the ease towards it stays finite
        private const float NO_ROOF_Y = 1e4f;

        //This cycle's pass over the glass: whether it was rolled, whether the excursion has turned to it, and what it rolled. The
        //bearing is the side the lens arrives over (GlassPass.FirstBearing); the swing is the lens's bearing off the wide turn's,
        //unwrapped as the gun's is. The plate the lens looks down at, its cables and the roof over it are eased rather than read,
        //so a map the picker hangs under the lens, or a scene with a lower roof, moves the lens and never cuts it.
        private bool _glassIntent, _glassPass;
        private float _glassApproachSeconds = GLASS_APPROACH_SECONDS;
        private float _glassCloseSeconds = GLASS_CLOSE_SECONDS;
        private float _glassRetreatSeconds = GLASS_RETREAT_SECONDS;
        private float _glassNearHeight = GLASS_NEAR_HEIGHT;
        private float _glassBearing;
        private float _glassSwing;
        private bool _glassSwingSet;
        private float _glassPlateTop, _glassCableX, _glassCableZ, _glassCeilingY, _glassRoofY = NO_ROOF_Y;

        //How much of the middle of the close frame has the hung map's balls under it (GlassPass.Cover, #1324), solved once a map
        private float _glassCover;

        //Which excursion each cycle flies (#1324): one of each kind a round, the glass first on a fresh front end
        private readonly ExcursionBag _excursions = new();

        //The excursion's legs are the cluster's, or the gun's (#1040) or the glass's (#1214) once the cycle has turned to one: one
        //scalar, Closeness, answers for all three, so the wordmark and the camera read the same shape off whichever pass is flying
        private float ApproachSeconds => _gunPass ? _gunApproachSeconds : _glassPass ? _glassApproachSeconds : _approachSeconds;
        private float CloseSeconds => _gunPass ? _gunCloseSeconds : _glassPass ? _glassCloseSeconds : _closeSeconds;
        private float RetreatSeconds => _gunPass ? _gunRetreatSeconds : _glassPass ? _glassRetreatSeconds : _retreatSeconds;

        private float ExcursionSeconds => ApproachSeconds + CloseSeconds + RetreatSeconds;
        private float CycleSeconds => _wideSeconds + ExcursionSeconds;

        //How small the 3D title gets while the flight is in among the balls (its `presence` floor, #261):
        //not away to nothing — the owner's ruling on the first version was that it should stay, small, in
        //its corner — but to a third of its size, where it reads as a modest corner mark instead of the
        //frame-dominating name. It began as a depth answer - a ball nearer the lens than the block's 7-unit
        //hang drew through the full-size name (#254) - and since #600 nothing draws through it at all (it
        //stands on top of the scene, see DrawWordmark), so what it keeps is the framing: the close pass is
        //the balls' shot, and a full-size name over it would cover the very thing the pass flew in to show.
        private const float WORDMARK_ASIDE_SCALE = 0.35f;

        //About a full turn every 90 s out wide: slow enough to read as ambience rather than as a turntable.
        //The fly-in turns half again as fast — but at little more than half the radius, so it crosses the
        //frame SLOWER than the wide leg does while still visibly moving: a camera that has come in to look at
        //something and slowed down to do it. Holding the wide leg's angular rate through the pass instead
        //would have read as the flight stalling the moment it arrived.
        private const float WIDE_ROTATION_SPEED = MathHelper.TwoPi / 90f;
        private const float CLOSE_ROTATION_SPEED = MathHelper.TwoPi / 60f;

        private static readonly float FOV = MathF.PI / 3f;  //60°: wide, to take in the scene behind the panel

        /// <summary>
        /// Rolls the next cycle's shape: the four leg lengths within their ranges and this pass's clearance
        /// about <see cref="CLOSE_CLEARANCE"/>. Called
        /// at the top of every cycle, and wherever the flight is put back onto a wide leg with the clock at
        /// zero — a fresh program, a rolled preview, a release off the result screen.
        /// </summary>
        private void RollCycle()
        {
            //menuglass=pass flies every cycle on the floors of its rolls (#1214): the wide leg's and the glass pass's own, so a
            //shot= lands on the same moment of the pass in every run - what a pair with plainceiling, or a before and an after,
            //has to compare
            bool scheduled = Game.MenuGlassMode == MenuGlassMode.Pass;

            _wideSeconds = WIDE_SECONDS + (scheduled ? 0f : (float)RANDOM.NextDouble() * WIDE_JITTER_SECONDS);
            _approachSeconds = APPROACH_SECONDS + (float)RANDOM.NextDouble() * APPROACH_JITTER_SECONDS;
            _closeSeconds = CLOSE_SECONDS + (float)RANDOM.NextDouble() * CLOSE_JITTER_SECONDS;
            _retreatSeconds = RETREAT_SECONDS + (float)RANDOM.NextDouble() * RETREAT_JITTER_SECONDS;
            _closeClearance = CLOSE_CLEARANCE * (1f + (2f * (float)RANDOM.NextDouble() - 1f) * CLOSE_CLEARANCE_JITTER);

            //And whether this cycle's excursion goes over the glass (#1214), to the gun (#1040) or into the cluster: dealt from the
            //bag (#1324), one of each a round, so each keeps its third whatever the other's argument says and the glass is never
            //more than ExcursionBag.MAX_GLASS_GAP excursions away. Dealt here, decided when the excursion begins (the gun may not
            //stand yet - a fresh roll of the preview rolls the cycle first - and the tier may not bend the pane), so the wide leg
            //is the cluster's whichever it turns out to be. A forced pass wins over the other's deal, the glass's over the gun's.
            Excursion kind = _excursions.Draw(RANDOM);
            _glassIntent = Game.MenuGlassMode == MenuGlassMode.Pass
                || (Game.MenuGlassMode == MenuGlassMode.Normal && Game.MenuGunMode != MenuGunMode.Pass && kind == Excursion.Glass);
            _glassPass = false;
            float glassRoll = scheduled ? 0f : 1f;
            _glassApproachSeconds = GLASS_APPROACH_SECONDS + glassRoll * (float)RANDOM.NextDouble() * GLASS_APPROACH_JITTER_SECONDS;
            _glassCloseSeconds = GLASS_CLOSE_SECONDS + glassRoll * (float)RANDOM.NextDouble() * GLASS_CLOSE_JITTER_SECONDS;
            _glassRetreatSeconds = GLASS_RETREAT_SECONDS + glassRoll * (float)RANDOM.NextDouble() * GLASS_RETREAT_JITTER_SECONDS;
            _glassNearHeight = GLASS_NEAR_HEIGHT + glassRoll * (float)RANDOM.NextDouble() * GLASS_NEAR_JITTER;

            _gunIntent = !_glassIntent && (Game.MenuGunMode == MenuGunMode.Pass
                || (Game.MenuGunMode == MenuGunMode.Normal && kind == Excursion.Gun));
            _gunPass = false;
            _gunApproachSeconds = GUN_APPROACH_SECONDS + (float)RANDOM.NextDouble() * GUN_APPROACH_JITTER_SECONDS;
            _gunCloseSeconds = GUN_CLOSE_SECONDS + (float)RANDOM.NextDouble() * GUN_CLOSE_JITTER_SECONDS;
            _gunRetreatSeconds = GUN_RETREAT_SECONDS + (float)RANDOM.NextDouble() * GUN_RETREAT_JITTER_SECONDS;
            _gunStandOffScale = GUN_STAND_OFF_SCALE + (float)RANDOM.NextDouble() * GUN_STAND_OFF_JITTER;
            _gunLift = GUN_LIFT + (float)RANDOM.NextDouble() * GUN_LIFT_JITTER;
        }

        /// <summary>
        /// Where in the excursion the camera is, as one reversible scalar: 0 out on the wide turn, 1 in on
        /// the map. Smoothstepped at both ends, so the flight leaves the wide leg at rest and arrives at rest — the
        /// same shape precise aim, the drop cinematic and the result screen's own release are built on. Written once in
        /// <see cref="GlassPass.Closeness"/>, whose tests fly the pass over the glass on it.
        /// </summary>
        private float Closeness(float clock) =>
            GlassPass.Closeness(clock - _wideSeconds, ApproachSeconds, CloseSeconds, RetreatSeconds);

        /// <summary>
        /// How far up the crane is, 0 at its low, steep look up at the cluster and 1 at its shallow one (see
        /// <see cref="CRANE_LOW_PITCH"/>), run across the <b>whole</b> excursion rather than only its close
        /// leg. Over the whole of it because the rise is what stops the pass reading as a second orbit: the
        /// camera is climbing the map for the entire time it is anywhere near it, and it is moving fastest in
        /// the middle of the close leg, where the smoothstep is steepest. It only ever climbs since #599 — half
        /// the rolls used to run it down from over the top (#261), which is the pass that began by looking
        /// down on the map.
        /// <para>
        /// It jumps back to its starting end at the end of the cycle, and that is not a discontinuity anyone
        /// can see: <see cref="Closeness"/> is exactly 0 there, so the height it feeds is not being mixed in
        /// at all.
        /// </para>
        /// </summary>
        private float Rise(float clock)
        {
            return MathHelper.SmoothStep(0f, 1f,
                MathHelper.Clamp((clock - _wideSeconds) / ExcursionSeconds, 0f, 1f));
        }

        #endregion

        /// <summary>
        /// The front end's flight around the scene, on the game's own <see cref="RecoilCamera"/> with its shake
        /// at rest — nothing kicks it here. Runs whenever no <see cref="GameplayScreen"/> is on the stack (the
        /// menu pages pass updates down exactly then), which is also when the adaptive quality probe is a fair
        /// measurement: the menu draws the same city, clouds, glare and tonemap the game does — and, since
        /// #249, shades a real cluster, so the verdict the probe reaches already includes the balls.
        /// </summary>
        public override void Update(GameTime gameTime)
        {
            float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;

            //The front end's own gun drifts about its aim (#1040): stated off the wall clock, before the flight so the lens that
            //comes to it sees this frame's pose
            _menuGun.Update();

            //The level picker's request, once its focus has rested (#405) — before the flight, so a map hung this
            //frame is the one the framing starts drifting towards on the same frame.
            StepPreviewRequest(elapsed);

            //A replayed tour takes the camera off the flight for as long as it runs (#406), and the flight WAITS for it
            //where it was: the tour ends on the pose it was handed at its start (a city's swing home lands on it, #972),
            //and a flight that had gone on turning under a twenty-second reel was 76 to 114 degrees round by then, so the
            //blend back was a fast sweep round the arena and not a nudge between two poses (the review of #972).
            AdvanceOrbit(_tour.Running ? 0f : elapsed, out Vector3 position, out Vector3 target, out float fieldOfView, frontEnd: true);

            _tour.Update(elapsed);
            if (_tour.Engaged)
            {
                position = Vector3.Lerp(position, _tour.Position, _tour.Blend);
                target = Vector3.Lerp(target, _tour.Target, _tour.Blend);
                fieldOfView = MathHelper.Lerp(fieldOfView, _tour.FieldOfView, _tour.Blend);
            }

            RecoilCamera camera = Game.Camera;

            float roll = _tour.Engaged ? _tour.Roll * _tour.Blend : 0f;
            if (_return < 1f)
            {
                _return = MathF.Min(1f, _return + elapsed / RETURN_SECONDS);
                float eased = MathHelper.SmoothStep(0f, 1f, _return);
                position = Vector3.Lerp(_returnPosition, position, eased);
                target = Vector3.Lerp(_returnTarget, target, eased);
                fieldOfView = MathHelper.Lerp(_returnFov, fieldOfView, eased);
                roll = MathHelper.Lerp(_returnRoll, roll, eased);
            }

            camera.BasePosition = position;
            camera.BaseTarget = target;
            camera.FieldOfView = fieldOfView;

            //Every frame, as the pose is: a prologue shot's bank (#972) while a replayed tour flies, level otherwise. Written
            //only while a tour flew, it kept the bank a session left on the camera when Pause and Main Menu were taken in
            //the middle of the city's swing (the review of #972); the menu owns the whole camera while it updates
            camera.BaseRoll = roll;

            camera.Update(elapsed);

            //Not judged while the pass over the glass flies (#1214): see the wide leg's floor in the cycle's notes
            Game.TuneQualityToFrameRate(elapsed, "menu", judged: !_glassPass);
        }

        /// <summary>
        /// Advances the flight and hands back the pose it has reached, without touching the camera.
        /// <para>
        /// Shared with <see cref="ResultPage"/>, which flies the camera out onto this very flight when a level
        /// ends. <b>One flight and one angle</b>, deliberately: a second orbit of its own would leave the front
        /// end at some unrelated bearing, so pressing "Main Menu" off the result screen would cut to a
        /// different view of the same arena. Sharing it makes that a continuation — the angle the result
        /// screen leaves is the angle this screen picks up, and what that screen's lens wandered off the flight by
        /// (#1300) is eased out (<see cref="TakeLens"/>).
        /// </para>
        /// <para>
        /// That contract survived the fly-in (#254) because the fly-in lives in <i>here</i>, with the orbit,
        /// rather than beside it: whichever screen is asking, one clock advances and one pose comes back. What
        /// it needed on top was <see cref="AlignOrbitTo"/> putting a release at the start of the wide leg, so
        /// what a result screen eases onto is the establishing turn and never the middle of a pass at the map.
        /// </para>
        /// </summary>
        /// <param name="frontEnd">
        /// The front end's own update (<see cref="Update"/>), the one caller that draws the preview plate the pass over the
        /// glass looks down at (#1214). The result page's flight flies over a session's plate, which a session steps down
        /// under a framing solved at its start, so over it an excursion rolled for the glass flies the cluster.
        /// </param>
        internal void AdvanceOrbit(float elapsed, out Vector3 position, out Vector3 target, out float fieldOfView, bool frontEnd = false)
        {
            //Exponential approach, so the drift onto a newly rolled map's framing is frame-rate independent
            //and has no arrival to overshoot. It is a no-op on every frame the map has not changed. Brisker
            //while a map is waiting on the lens to get out of its way (#408), because that wait is the one
            //the player is watching.
            float ease = _pendingIndex >= 0 ? CLEARING_EASE_SECONDS : FRAMING_EASE_SECONDS;
            _framing = OrbitFraming.Lerp(_framing, _framingTarget, 1f - MathF.Exp(-elapsed / ease));

            //Held on the wide leg, the clock stops at its end rather than being frozen where it stands: an
            //excursion already running finishes, and the next wide leg is where it waits (#472).
            if (HoldWideLeg && Closeness(_flightClock) <= 0f && _flightClock < _wideSeconds)
                _flightClock = MathF.Min(_flightClock + elapsed, _wideSeconds);
            else if (HoldWideLeg && Closeness(_flightClock) <= 0f) { }
            else _flightClock += elapsed;

            if (_flightClock >= CycleSeconds)
            {
                _flightClock -= CycleSeconds;
                RollCycle();
            }

            //The excursion turns to the glass or the gun as it begins - strictly after the wide leg, so a held wide leg (its clock
            //stops AT the end of it) does not begin one - and only with a bending pane over the front end's own map (#1214) or a
            //gun to come to (#1040); a cycle rolled for either without it flies the cluster as before
            if (!_gunPass && !_glassPass && _flightClock > _wideSeconds)
            {
                if (_glassIntent) BeginGlassPass(frontEnd);
                else if (_gunIntent) BeginGunPass();
            }

            float closeness = Closeness(_flightClock);

            //The passes at the gun and over the glass are blends of their own, below; the cluster's pass has none of them
            float clusterCloseness = _gunPass || _glassPass ? 0f : closeness;

            //Both stand-offs solved here, from the map's measurements and the window's own shape, rather than
            //stored with the framing — see OrbitFraming for why they cannot be settled at load. The close one
            //carries this cycle's rolled clearance, so one pass skims nearer the balls than the last.
            float closeRadius = CloseRadius(_framing, _closeClearance);
            float wideRadius = WideRadius(_framing);
            float radius = MathHelper.Lerp(wideRadius, closeRadius, clusterCloseness);

            //The crane's height is taken at the pass's own stand-off, where its pitches are meant, and mixed
            //with the wide leg's the way the radius is. Both are under the aim, so every blend of them is too:
            //the lens looks up at the cluster through the whole of the wide turn and the cluster's pass and never down
            //on it (#599), and stays under the cluster's middle even where the aim is lowered for the near gun (below, #1398).
            //The pass over the glass (#1214) is the one leg that looks down, and it is blended in below.
            float height = MathF.Max(LENS_FLOOR_Y, MathHelper.Lerp(
                _framing.CentreY - WIDE_LENS_DROP,
                CraneHeight(_framing, closeRadius, Rise(_flightClock)),
                clusterCloseness));

            BS3D.Effects.VeilProbe.Jump(ref _angle);
            _angle += MathHelper.Lerp(WIDE_ROTATION_SPEED, CLOSE_ROTATION_SPEED, clusterCloseness) * elapsed;
            if (_angle >= MathHelper.TwoPi) _angle -= MathHelper.TwoPi;

            //Inside the scene's own ground (#1039): a stand-off past the city's clearing is taken from nearer, wider
            fieldOfView = OpenGroundFieldOfView(ref radius);

            position = new Vector3(MathF.Cos(_angle) * radius, height, MathF.Sin(_angle) * radius);

            //Both legs aim at the middle of what hangs, and the camera's own height is what changes around it.
            //Aiming the crane anywhere else would swing the map across the frame as the lens climbed.
            //The aim, dropped by FramingLift so the subject rides higher in the frame (#472). Stated as a
            //fraction of the half-frame and turned into world units HERE, where the stand-off and the field
            //of view are both known - a lift written in world units would mean a different share of the
            //picture at every aspect and every map size. The product of the two is the same whether or not the
            //open ground pulled the lens in, so the lift is too.
            //
            //With no lift asked for, the front end's wide turn lowers the aim by itself while the gun stands on the near rim, so
            //the gun is whole there too (#1398).
            float lift = FramingLift > 0f ? MathF.Tan(fieldOfView * 0.5f) * radius * FramingLift
                : frontEnd ? WideAimDrop(wideRadius) * (1f - clusterCloseness) : 0f;

            target = new Vector3(0f, _framing.CentreY - lift, 0f);

            //The excursion at the gun, blended off the wide pose just solved (#1040), or over the glass (#1214)
            if (_gunPass && closeness > 0f) BlendGunPass(closeness, ref position, ref target, ref fieldOfView);
            if (_glassPass) BlendGlassPass(closeness, elapsed, ref position, ref target, ref fieldOfView);

            _lens = position;
            _lensAim = target;
            _lensFov = fieldOfView;
        }

        /// <summary>
        /// How far the wide turn lowers its aim for the gun at this bearing (<see cref="GunPass.AimDrop"/>, #1398), off the wide
        /// turn's own pose at <paramref name="radius"/> whatever leg is flying: the cluster's pass goes in past the gun, where a
        /// frame that held it would look at the floor, so that pass blends the drop out with the pose it was solved for.
        /// </summary>
        private float WideAimDrop(float radius)
        {
            IStandingGun gun = GunToAttendTo;
            if (gun == null) return 0f;

            float fieldOfView = OpenGroundFieldOfView(ref radius);
            Vector3 lens = new(MathF.Cos(_angle) * radius, MathF.Max(LENS_FLOOR_Y, _framing.CentreY - WIDE_LENS_DROP), MathF.Sin(_angle) * radius);

            return GunPass.AimDrop(lens, _framing.CentreY, _framing.PlateTopY, _framing.SpanXZ * Constants.HALF, gun.Position, fieldOfView);
        }

        /// <summary>
        /// Puts the wide turn where the front end opens: across the drain from the gun, whole and between the entries and the title,
        /// with the map's face open to the lens (<see cref="GunPass.OpeningBearing"/>, #1398). Only where the lens is cut to the
        /// flight anyway, at the start of the program and on a return that has nothing to ease from.
        /// </summary>
        private void OpenAcrossFromTheGun() => _angle = GunPass.OpeningBearing(GunToAttendTo?.Position ?? Vector3.Zero);

        /// <summary>
        /// The gun the camera can come to: a session's, kept for Continue or live, else the front end's own - and none under
        /// <c>menugun=off</c> (#1040). The gun the frame draws (<see cref="MenuGunInFrame"/>) is the same object.
        /// </summary>
        private IStandingGun GunToAttendTo =>
            Game.MenuGunMode == MenuGunMode.Off ? null : Game.StandingGun ?? MenuGunInFrame;

        /// <summary>
        /// The front end's own gun for this frame, or null: it stands only with a map hung, never while the benchmark's swarm
        /// (#988) fills the frame - a measurement of the swarm is not one of a swarm and a gun - and never under
        /// <c>menugun=off</c>. The benchmark's tours fly over this island and draw it as the menu does (the owner, 2026-10-31),
        /// about 1.1 ms a frame on the Pi. A session's gun is drawn by its own registration.
        /// </summary>
        private IStandingGun MenuGunInFrame =>
            Game.MenuGunMode != MenuGunMode.Off && Game.BenchmarkSwarm == null ? _menuGun.Standing : null;

        /// <summary>
        /// The excursion turns to the gun (#1040): the legs become the gun's and the lens will come to stand behind it. Which way
        /// round it sweeps is decided from where the lens stands now, so the approach takes the shorter way round the island.
        /// </summary>
        private void BeginGunPass()
        {
            IStandingGun gun = GunToAttendTo;

            //Nothing standing to come to: this excursion is the cluster's, and it is not asked again
            if (gun == null)
            {
                _gunIntent = false;
                return;
            }

            _gunAnchor = gun.Position;
            _gunPass = true;
            _gunSwingSet = false;
            _gunDirection = GunPass.DirectionFrom(_gunAnchor, _lens);

            Console.WriteLine($"[orbit] gun pass: gun at {_gunAnchor.X:F1}, {_gunAnchor.Y:F1}, {_gunAnchor.Z:F1}"
                + $", sweep {MathHelper.ToDegrees(GunPass.SWEEP):F0} deg {(_gunDirection > 0f ? "+" : "-")}"
                + $", stand-off {GunStandOff():F1} (x{_gunStandOffScale:F2}), lift {_gunLift:F1}"
                + $", legs {_gunApproachSeconds:F1} / {_gunCloseSeconds:F1} / {_gunRetreatSeconds:F1} s");
        }

        /// <summary>
        /// How far from the trunnions the lens stands on this pass: the barrel's reach framed to <see cref="GUN_FRAME_SHARE"/> of the
        /// frame's narrower half-angle (the barrel reaches in one axis and the window's shape decides which binds), scaled by the
        /// pass's roll. Solved per frame like the cluster's stand-offs, so a window that changes shape mid-pass keeps the gun framed.
        /// </summary>
        private float GunStandOff()
        {
            FrameHalfAngles(out float vertical, out float horizontal);

            return StandOffFor(Game.CannonRig.BarrelReach, MathF.Min(vertical, horizontal), GUN_FRAME_SHARE) * _gunStandOffScale;
        }

        /// <summary>
        /// Blends the wide pose just solved towards the lens at the gun (#1040), by <paramref name="closeness"/>. The lens at the
        /// gun is <see cref="GunPass.Pose"/> at the excursion's own progress (<see cref="Rise"/>: the turn round the gun begins
        /// in the approach and ends in the retreat, so the lens is never parked), held out of the cluster's bounding sphere and
        /// inside the scene's open ground.
        /// <para>
        /// <b>The blend is polar about the island's axis</b>, radius and bearing and height each linearly: a straight line
        /// from a wide stand-off to the gun's far side would cross the cluster, where the polar path swings round the island
        /// at a radius that falls only as far as the lens at the gun stands. The bearing is carried through the pass
        /// unwrapped (<see cref="_gunSwing"/>), so it cannot jump the other way round when the gun passes behind the lens.
        /// </para>
        /// </summary>
        private void BlendGunPass(float closeness, ref Vector3 position, ref Vector3 target, ref float fieldOfView)
        {
            IStandingGun gun = GunToAttendTo;
            if (gun != null) _gunAnchor = gun.Position;

            float standOff = GunStandOff();

            GunPass.Pose(_gunAnchor, standOff, _gunLift, _gunDirection, Rise(_flightClock), out Vector3 lens, out Vector3 aim);

            Vector3 cluster = new(0f, _framing.CentreY, 0f);
            float air = _framing.Span + GUN_CLUSTER_AIR;
            float open = Game.OpenGroundRadius - OPEN_GROUND_MARGIN;

            lens = GunPass.KeepInside(GunPass.KeepClear(lens, cluster, air), open);

            //The bearing of the lens at the gun off the wide turn's, continuous: the nearest of its 2-pi-apart readings to last
            //frame's, and the shorter way round when the pass begins
            float raw = MathF.Atan2(lens.Z, lens.X) - _angle;
            _gunSwing = _gunSwingSet ? raw + MathHelper.TwoPi * MathF.Round((_gunSwing - raw) / MathHelper.TwoPi) : MathHelper.WrapAngle(raw);
            _gunSwingSet = true;

            float wideReach = MathF.Sqrt(position.X * position.X + position.Z * position.Z);
            float gunReach = MathF.Sqrt(lens.X * lens.X + lens.Z * lens.Z);
            float reach = MathHelper.Lerp(wideReach, gunReach, closeness);
            float bearing = _angle + closeness * _gunSwing;

            position = new Vector3(MathF.Cos(bearing) * reach, MathHelper.Lerp(position.Y, lens.Y, closeness), MathF.Sin(bearing) * reach);

            //Held clear of the sphere and inside the ground once more on the blended path: both are continuous in the lens
            position = GunPass.KeepInside(GunPass.KeepClear(position, cluster, air), open);

            target = Vector3.Lerp(target, aim, closeness);
            fieldOfView = MathHelper.Lerp(fieldOfView, FOV, closeness);
        }

        /// <summary>
        /// The excursion turns to the glass (#1214), if there is glass worth coming to: the front end's own plate over its own map
        /// (<paramref name="frontEnd"/>), bending what is behind it at this tier (<see cref="BS3DGame.RefractsCeiling"/>, which
        /// <c>menuglass=pass</c> overrides so a <c>plainceiling</c> pair can be photographed), and room under the scene's roof for
        /// the near height. Otherwise this excursion is the cluster's, and it is not asked again. The side the lens arrives over
        /// is the one nearest where the wide turn will have taken it by the end of the approach.
        /// </summary>
        private void BeginGlassPass(bool frontEnd)
        {
            _glassIntent = false;

            if (!frontEnd || _previewMap == null || Game.MenuCeilingRenderer == null)
            {
                Console.WriteLine("[orbit] glass pass: "
                    + (!frontEnd ? "not over the front end's own plate" : _previewMap == null ? "no map hangs" : "no glass hangs")
                    + ", the cluster's pass instead");
                return;
            }

            if (!Game.RefractsCeiling && Game.MenuGlassMode != MenuGlassMode.Pass)
            {
                Console.WriteLine("[orbit] glass pass: the pane does not bend at this tier, the cluster's pass instead");
                return;
            }

            _glassRoofY = RoofOverIsland();
            if (_glassRoofY - GlassPass.ROOF_AIR - _hungFraming.PlateTopY < GLASS_NEAR_HEIGHT + GLASS_NEAR_JITTER)
            {
                Console.WriteLine("[orbit] glass pass: no room under the roof, the cluster's pass instead");
                return;
            }

            //Too little under the glass for the cut to bend (#1324): the middle of the close frame would be the cut over the floor
            if (_glassCover < GlassPass.COVER_LEAST && Game.MenuGlassMode != MenuGlassMode.Pass)
            {
                Console.WriteLine($"[orbit] glass pass: {_glassCover:P0} of the middle over balls, the cluster's pass instead");
                return;
            }

            //Medium stops the descent higher (#1242): the frame at the glass is the bubbles' two walls over every layer of the
            //cluster the lens looks down through, and at the rolled heights it took a GTX 1060 to 23.8 ms over the Neon City
            if (Game.Quality is QualityLevel.Low or QualityLevel.Medium) _glassNearHeight = MathF.Max(_glassNearHeight, GLASS_NEAR_HEIGHT_MEDIUM);

            _glassPass = true;
            _glassSwingSet = false;
            _glassBearing = GlassPass.FirstBearing(_angle + WIDE_ROTATION_SPEED * _glassApproachSeconds);
            _glassPlateTop = _hungFraming.PlateTopY;
            _glassCableX = _hungFraming.CableX;
            _glassCableZ = _hungFraming.CableZ;
            _glassCeilingY = _glassRoofY - GlassPass.ROOF_AIR;

            Console.WriteLine($"[orbit] glass pass: plate top y {_glassPlateTop:F1}"
                + $", height {GlassFarHeight():F1} to {MathF.Min(_glassNearHeight, GlassFarHeight()):F1}"
                + $", over side {MathHelper.ToDegrees(MathHelper.WrapAngle(_glassBearing)):F0} deg turning {MathHelper.ToDegrees(GlassPass.TURN):F0}"
                + $", then {MathHelper.ToDegrees(GlassPass.SLANT):F0} deg off the normal from {GlassPass.SlantDistance(GlassFarHeight(), MathF.Min(_glassNearHeight, GlassFarHeight())):F1}"
                + $", {_glassCover:P0} of the middle over balls"
                + $", legs {_glassApproachSeconds:F1} / {_glassCloseSeconds:F1} / {_glassRetreatSeconds:F1} s"
                + (Game.RefractsCeiling ? "" : ", the pane not bending"));
        }

        //What the scene has over the island's axis (the cavern's vault, the Big Top's canvas), or NO_ROOF_Y under an open sky
        private float RoofOverIsland()
        {
            float roof = Game.RoofAbove(0f, 0f);
            return float.IsFinite(roof) ? MathF.Min(roof, NO_ROOF_Y) : NO_ROOF_Y;
        }

        /// <summary>
        /// The far height over the plate's top face (<see cref="GlassPass.FarHeight"/>), at the window's current shape and the
        /// framing's current footprint, under the scene's roof by <see cref="GlassPass.ROOF_AIR"/>, and never under the near height.
        /// </summary>
        private float GlassFarHeight()
        {
            FrameHalfAngles(out float vertical, out float horizontal);

            float far = MathF.Min(GlassPass.FarHeight(_framing.SpanXZ, MathF.Min(vertical, horizontal)), _glassCeilingY - _glassPlateTop);
            return MathF.Max(far, GLASS_NEAR_HEIGHT);
        }

        /// <summary>
        /// Blends the wide pose just solved towards the lens over the glass (#1214), by <paramref name="closeness"/>: the pose is
        /// <see cref="GlassPass.Fly"/>'s (the descent and the quarter turn, turning out into the slanted look as one movement, #1372), and the blend is
        /// <see cref="GlassPass.Blend"/>'s, polar about the axis like the gun's.
        /// <para>
        /// <b>The plate is eased, not read.</b> What the lens looks down at is the higher of the plate that hangs and the one the
        /// framing is drifting to, and the nearer of their cables: a map the level picker asks for while the lens is over the
        /// glass (#408) is hung as soon as the lens is clear above it (<see cref="LensClearOf"/>), and the pose then settles onto
        /// the new plate instead of jumping to it - up first if the new plate is higher, so it is never hung through the lens,
        /// and down only once the old one is gone. The roof is read every frame and eased the same way, for a picked level in
        /// another scene and for the cavern, whose vault is placed off the frame and is open sky until it is.
        /// </para>
        /// </summary>
        private void BlendGlassPass(float closeness, float elapsed, ref Vector3 position, ref Vector3 target, ref float fieldOfView)
        {
            //One point, the axis: the cavern keeps its last few answers, and the front end asks it over the plate's four corners
            //(the rigging) and this, so the march through its shell is not run per frame
            _glassRoofY = RoofOverIsland();

            float ease = 1f - MathF.Exp(-elapsed / CLEARING_EASE_SECONDS);
            _glassPlateTop = MathHelper.Lerp(_glassPlateTop, MathF.Max(_framing.PlateTopY, _hungFraming.PlateTopY), ease);
            _glassCableX = MathHelper.Lerp(_glassCableX, MathF.Min(_framing.CableX, _hungFraming.CableX), ease);
            _glassCableZ = MathHelper.Lerp(_glassCableZ, MathF.Min(_framing.CableZ, _hungFraming.CableZ), ease);
            _glassCeilingY = MathHelper.Lerp(_glassCeilingY, _glassRoofY - GlassPass.ROOF_AIR, ease);

            float far = GlassFarHeight();
            float since = _flightClock - _wideSeconds;
            GlassPass.Fly(since, _glassApproachSeconds, _glassCloseSeconds, _glassRetreatSeconds, far, MathF.Min(_glassNearHeight, far),
                _glassPlateTop, _glassCableX, _glassCableZ, _glassBearing, out Vector3 lens, out Vector3 aim, out float bearing);

            //The bearing of the lens over the glass off the wide turn's, continuous, and the shorter way round when the pass begins
            float raw = bearing - _angle;
            _glassSwing = _glassSwingSet ? GlassPass.Unwrap(_glassSwing, raw) : MathHelper.WrapAngle(raw);
            _glassSwingSet = true;

            GlassPass.Blend(closeness, _angle, _glassSwing, lens, aim, FOV, ref position, ref target, ref fieldOfView);
        }

        //The [orbit] line's note on the scene's open ground (#1039): nothing where the scene has none, and otherwise where
        //the wide leg stands and through what lens
        private string OpenGroundNote(float wide)
        {
            float open = Game.OpenGroundRadius;
            if (!float.IsFinite(open)) return "";

            float fov = OpenGroundFieldOfView(ref wide);
            return $", open ground {open:F1}: wide leg at {wide:F1} through {MathHelper.ToDegrees(fov):F1} deg";
        }

        /// <summary>
        /// The field of view for a lens at <paramref name="radius"/>, and the radius it may stand at (#1039): where the
        /// scene's open ground (<see cref="BS3DGame.OpenGroundRadius"/>, less <see cref="OPEN_GROUND_MARGIN"/>) ends nearer
        /// than <paramref name="radius"/>, the lens is brought in to it and the field of view widened by the same ratio of
        /// tangents, so what stood at the frame's edge from the asked-for stand-off stands there again, up to
        /// <see cref="OPEN_GROUND_MAX_FOV"/>. Exact for the plane through the aim, which is where the fits measure the
        /// island and the map. Otherwise <see cref="FOV"/> and the radius as asked.
        /// </summary>
        private float OpenGroundFieldOfView(ref float radius)
        {
            float open = Game.OpenGroundRadius - OPEN_GROUND_MARGIN;
            if (!(radius > open) || open <= 0f) return FOV;

            float tangent = MathF.Tan(FOV * 0.5f) * radius / open;
            float widest = MathF.Tan(OPEN_GROUND_MAX_FOV * 0.5f);

            //Past the widest lens the rest of the stand-off is the lens's again, at that lens
            if (tangent > widest)
            {
                radius = MathF.Tan(FOV * 0.5f) * radius / widest;
                return OPEN_GROUND_MAX_FOV;
            }

            radius = open;
            return 2f * MathF.Atan(tangent);
        }

        /// <summary>
        /// Puts the flight back on the top of its wide turn, where it stands, and holds it there until let go: the benchmark's
        /// swarm (#988) is watched from outside, and a pass at the map already under way would fly the lens through the storm.
        /// A cut, which the swarm's change of scene covers.
        /// </summary>
        internal void HoldOnWideTurn(bool hold)
        {
            HoldWideLeg = hold;
            if (!hold) return;

            _flightClock = 0f;
            RollCycle();
        }

        /// <summary>
        /// Releases the flight where <paramref name="lens"/> already stands: the bearing is put on the one it
        /// is at, so a camera flown onto the orbit moves straight <i>out</i> from the arena rather than
        /// swinging around it. Without this the ease would be a chord to wherever the front end was last left
        /// — which crosses the island on the way and reads as the camera being yanked sideways rather than
        /// being released.
        /// <para>
        /// It puts the two other things a release has to agree with in the same place, for the same reason.
        /// The <b>flight</b> goes back to the start of its wide leg, so what the result screen eases onto is
        /// the establishing turn — a page of numbers over a camera that dived at the arena a second after
        /// arriving is not the moment being asked for, and the result page holds it there
        /// (<see cref="HoldWideLeg"/>, #1300). And the <b>framing</b> snaps to the level's rather than drifting onto it: the camera is
        /// about to lerp in from behind the gun anyway, so there is nothing to be gained by easing the figures
        /// it is lerping towards, and a whole ease to be wasted aiming at the menu's last preview.
        /// </para>
        /// </summary>
        internal void AlignOrbitTo(Vector3 lens)
        {
            _angle = MathF.Atan2(lens.Z, lens.X);
            _flightClock = 0f;
            _framing = _framingTarget;

            //A release lands on the top of a wide leg, so the next cycle is a fresh roll — the pass that
            //eventually follows is not the one the menu was about to make when the level began
            RollCycle();
        }

        /// <summary>
        /// The front end is coming back (<see cref="BS3DGame.ReturnToMainMenu"/>): off the result page the lens is eased from where
        /// it wandered to (<see cref="WanderingLens"/>) onto the flight, whose angle it has kept; from anywhere else the flight has
        /// it at once, opening as at the start of the program (<see cref="OpenAcrossFromTheGun"/>, #1398): across from the kept
        /// session's gun, wherever the player walked it.
        /// </summary>
        internal void TakeLens(bool offTheResultPage)
        {
            _return = offTheResultPage ? 0f : 1f;
            if (!offTheResultPage) OpenAcrossFromTheGun();

            RecoilCamera camera = Game.Camera;
            _returnPosition = camera.BasePosition;
            _returnTarget = camera.BaseTarget;
            _returnFov = camera.FieldOfView;
            _returnRoll = camera.BaseRoll;
        }

        /// <summary>
        /// Draws a level at random and hangs it over the island: one of <b>the chapter of the scene on screen</b>, and of those
        /// only a level the player has <b>cleared, skipped or at least started</b> (#1371, the owner's ruling of 2026-12-13,
        /// <see cref="Prazsky.BS3D.Levels.CampaignRules.MenuPreviewPool"/>). A fresh profile, which has played nothing, hangs
        /// the level New Game opens. A scene whose chapter holds nothing played, picked in Extras > Scene, or a scene no
        /// chapter uses hangs <b>no map</b>: the island and the glass stand bare rather than carry another chapter's map. So
        /// coming back from a level hangs a map of the chapter just played, in the scene it left on screen, and never the
        /// next level, not yet seen. <see cref="BS3DGame.PinnedPreviewLevel"/> is exempt: a scripted `preview=` is asking for
        /// that entry specifically, not rolling one, so it is answered whatever the scene and the save. The scene and its dome
        /// stay as they are: the map is drawn to fit them, never the other way round. ⚠ That holds for this random roll only —
        /// a tile the level picker's focus rests on is hung in its own scene, sky, weather and material (#405, see
        /// <see cref="RequestPreview"/>).
        /// <para>
        /// It replaced two older rulings, named once so nobody restores them: "the scene and its dome are not the map's"
        /// (#249), under which a Meadow map hung in the neon city, and "any unlocked entry, played or not" (#266), under which
        /// the menu hung the next level, never seen.
        /// </para>
        /// <para>
        /// The map is data and nothing more — no physics is built for it, and the gun under it is a prop (<see cref="MenuGun"/>, #1040). It
        /// hangs by the very offset a session derives for the same map
        /// (<see cref="GameplayScreen.FitClusterWorldOffset"/>), under the menu's own glass
        /// (<see cref="BS3DGame.MenuCeilingRenderer"/>) fitted to its footprint, and the camera is framed for
        /// it (<see cref="FrameOrbitFor"/>).
        /// </para>
        /// </summary>
        /// <param name="avoid">
        /// The entry just played, on a return from a level (#249): another of the pool is preferred, so the menu does not hang
        /// the map just played back over the player as if it were the next one, and it hangs only when it is the pool's one.
        /// </param>
        internal void RollPreviewMap(int avoid = -1)
        {
            DropPending();

            _previewMap = null;
            _menuGun.Clear();
            _previewIndex = -1;
            _requestedPreview = -1;
            _previewStyle = BallStyle.Beach;
            _previewOffset = Vector3.Zero;
            _menuCeilingWorld = Matrix.Identity;
            _glassHangs = false;
            _glassCover = 0f;

            //A fresh map gets the establishing shot before anything flies at it — and this is also what keeps
            //the adaptive probe on wide frames after a level, since building one reopens it (#121) and a
            //return to the front end is where it is measured again. A fresh cycle with it, and the pass over the glass the
            //first excursion (#1324): whoever has just opened the menu sees it after the establishing shot.
            _flightClock = 0f;
            _excursions.LeadWithGlass();
            RollCycle();

            LevelSet set = Game.LevelSet;
            if (set == null || set.Count == 0)
            {
                SetFraming(OrbitFraming.Bare);
                return;
            }

            //A pin is a request for THAT entry, scene and save whatever they are — see the method's doc — and the only way a
            //scripted run can photograph the same preview twice (see BS3DGame.PinnedPreviewLevel). An unreadable pin falls
            //through to the bare setting, as an unreadable set always did.
            if (Game.PinnedPreviewLevel is int pin)
            {
                if (TryLoadPreview(set, pin, out BallsMap pinned, out string pinnedName, out BallStyle pinnedStyle, out _))
                {
                    HangPreview(pinned, pinnedName, pinnedStyle, pin);
                    return;
                }

                SetFraming(OrbitFraming.Bare);
                Console.WriteLine($"[menu] preview map: the pinned entry {pin + 1} cannot be read");
                return;
            }

            Game.MenuPreviewPool(_previewPool);

            //Said once per roll, so a run's log tells which chapter the map came from and why a scene stands bare
            Console.WriteLine($"[menu] preview pool for {SceneRenderer.SceneName(Game.Scene)}: " + (_previewPool.Count == 0
                ? "empty (no chapter of this scene has a level played)"
                : $"{_previewPool.Count} played level(s), entries {DescribePool(_previewPool)}"));

            //Every entry of the pool tried at most once, from a random start, the one just played last of all. One unreadable
            //file skips that map, not the feature; a pool all unreadable stands bare. The start is drawn among the entries
            //other than the one just played: drawn over all of them, a start on it fell through to the entry after it, which
            //came up twice as often as any other
            int count = _previewPool.Count, avoidAt = _previewPool.IndexOf(avoid);
            bool skipAvoided = avoidAt >= 0 && count > 1;
            int start = RANDOM.Next(Math.Max(1, skipAvoided ? count - 1 : count));
            if (skipAvoided && start >= avoidAt) start++;
            for (int pass = 0; pass < 2; pass++)
                for (int tried = 0; tried < _previewPool.Count; tried++)
                {
                    int index = _previewPool[(start + tried) % _previewPool.Count];
                    if ((index == avoid) != (pass == 1)) continue;

                    //Unreadable or unparseable — the next entry is the whole recovery.
                    if (!TryLoadPreview(set, index, out BallsMap map, out string name, out BallStyle style, out _))
                        continue;

                    HangPreview(map, name, style, index);
                    return;
                }

            if (_previewPool.Count > 0) Console.WriteLine("[menu] preview map: no readable level in the pool");
            HangBareGlass(set);
        }

        /// <summary>
        /// The front end with no map (#1371): a scene whose chapter holds nothing the player has played, or a scene no chapter
        /// uses, stands as the island and <b>the glass</b>, empty, as the owner chose. The pane is the one the scene's first
        /// chapter opens under (the level New Game opens for a scene no chapter uses), hung and framed as for that level with no
        /// ball and no gun under it: a field's size says nothing of the form that will hang in it. A field no file of which can
        /// be read leaves the bare setting with no glass at all, as an unreadable set always did.
        /// </summary>
        private void HangBareGlass(LevelSet set)
        {
            int field = CampaignRules.NEW_GAME_LEVEL;
            foreach ((int first, SceneKind scene) in Game.ChapterScenes)
                if (scene == Game.Scene) { field = first; break; }

            if (!TryLoadPreview(set, field, out BallsMap map, out _, out _, out _))
            {
                SetFraming(OrbitFraming.Bare);
                return;
            }

            map.Center();
            float topLevelY = SolveHang(map, out _, out float ceilingCentreY);
            HangGlass(map, ceilingCentreY);
            ApplyFraming(SolveFraming(map, topLevelY), map);

            Console.WriteLine($"[menu] preview map: none, the glass of {set.DisplayName(field)}'s field over the island, {Game.Scene}");
        }

        /// <summary>The menu's glass over <paramref name="map"/>'s field, and the sky palette the fresh renderer starts without.</summary>
        private void HangGlass(BallsMap map, float ceilingCentreY)
        {
            Game.RebuildMenuCeilingRenderer(map.StageSizeX, map.StageSizeZ);
            Game.ApplySkyLighting();
            _menuCeilingWorld = Matrix.CreateTranslation(0f, ceilingCentreY, 0f);
            _glassHangs = true;
        }

        //Whether the menu's glass hangs (#1371): RollPreviewMap resets its pose to the identity, and a pane left from the last map
        //would then draw at the island's foot. False until a map or a bare field has hung one.
        private bool _glassHangs;

        //The pool RollPreviewMap draws from, kept so a roll allocates no list
        private readonly List<int> _previewPool = new();

        /// <summary>The pool's entries for the log, counted from 1 as the picker counts them: a run of entries as one range.</summary>
        private static string DescribePool(List<int> pool)
        {
            var text = new System.Text.StringBuilder();

            for (int i = 0; i < pool.Count; i++)
            {
                int first = pool[i];
                while (i + 1 < pool.Count && pool[i + 1] == pool[i] + 1) i++;

                if (text.Length > 0) text.Append(", ");
                text.Append(first + 1);
                if (pool[i] != first) text.Append('-').Append(pool[i] + 1);
            }

            return text.ToString();
        }

        /// <summary>
        /// The scene picker's choice over the front end (#1371): the map follows the scene since then, so a pick rolls it again
        /// from the new scene's chapter (<see cref="RollPreviewMap"/>), and the lens is put on the establishing pose the roll
        /// restarts the flight on, framed for what now hangs at once: the scene has just cut, so there is nothing to drift from.
        /// A tour started next (<see cref="PlayTour()"/>) is handed that pose, which stands clear of the new map, rather than the
        /// close pass at the map that hung before (#408: never a map around the lens), and the flight it hands back to stands
        /// where it ends.
        /// </summary>
        internal void RollPreviewForScene()
        {
            RollPreviewMap();
            _framing = _framingTarget;
            AdvanceOrbit(0f, out _, out _, out _, frontEnd: true);
        }

        /// <summary>
        /// How long the level picker's focus has to rest on a tile before the backdrop turns to that level
        /// (#405). A player sweeping the pointer across a row passes over four tiles in a fraction of a second,
        /// and each one would otherwise be a scene change, a new sky and a new cluster — a strobe of the whole
        /// campaign behind the page. Short enough that a tile the player stops on answers at once.
        /// </summary>
        private const float PREVIEW_SETTLE_SECONDS = 0.35f;

        //The entry hanging now, -1 for none or for one this screen rolled before #405 kept count; and the one
        //the level picker last asked for, with how long its focus still has to rest before it is hung.
        private int _previewIndex = -1;
        private int _requestedPreview = -1;
        private float _requestSettle;

        //A settled request that is read, centred, solved and NOT yet hung, because the lens stood where its
        //balls would be (#408): everything the hang needs, held until the flight has carried the lens clear.
        //The framing target already points at it — that drift is what clears the lens.
        private int _pendingIndex = -1;
        private BallsMap _pendingMap;
        private string _pendingName;
        private BallStyle _pendingStyle;
        private Level _pendingLevel;
        private Vector3 _pendingOffset;
        private float _pendingCeilingCentreY, _pendingTopLevelY;
        private OrbitFraming _pendingFraming;

        /// <summary>
        /// Asks the backdrop to hang entry <paramref name="index"/> of the set <b>in its own scene, sky, weather
        /// and material</b> — what the level picker does with the tile its pointer or cursor stands on (#405).
        /// <para>
        /// <b>This is the one place the front end's scene follows a map</b>, and it reverses #249's rule for this
        /// page and this page only. #249 kept the scene the player's while the menu rolled a map at random,
        /// because a random map is decoration and the scene page is the player's own choice. A tile the player
        /// is looking at is neither: it is a question about that level, and the owner's report was that the
        /// answer came back in the wrong place and the wrong material. The random roll on a return to the front
        /// end still leaves the scene alone.
        /// </para>
        /// <para>
        /// A locked entry is not previewed — the picker only asks for unlocked ones, on #266's ruling that the
        /// menu must not show the shape of a level still ahead of the player. The request is <b>settled</b>
        /// (<see cref="PREVIEW_SETTLE_SECONDS"/>) and the flight is <b>not</b> restarted: the camera carries on
        /// round the island and drifts onto the new map's framing, so looking along a row reads as the arena
        /// changing under a camera that is still, not as a cut per tile.
        /// </para>
        /// </summary>
        internal void RequestPreview(int index)
        {
            if (index == _previewIndex)
            {
                //Back on the tile that hangs: nothing left to wait for, settling or pending
                _requestedPreview = -1;
                DropPending();
                return;
            }

            //Already read and waiting on the lens: a settling request for another tile is withdrawn, or it
            //would replace the very map the focus has come back to
            if (index == _pendingIndex)
            {
                _requestedPreview = -1;
                return;
            }

            if (index == _requestedPreview) return;

            _requestedPreview = index;
            _requestSettle = PREVIEW_SETTLE_SECONDS;
        }

        /// <summary>
        /// The settled half of <see cref="RequestPreview"/>, stepped from <see cref="Update"/> — in two steps
        /// since #408. A request whose focus has rested is <b>read and solved</b> (<see cref="TakePending"/>),
        /// which also points the flight's framing at it; it is <b>hung</b> only once the lens stands clear of
        /// where its balls would be (<see cref="LensClearOf"/>), which on the wide leg is at once and on the
        /// close pass is after the drift has backed the lens out — under a second, at
        /// <see cref="CLEARING_EASE_SECONDS"/>.
        /// <para>
        /// ⚠ <b>NEVER HANG A MAP AROUND THE LENS.</b> The pass keeps a floor of air off the bounding sphere of
        /// the map that hangs, but a map hung while the camera is in among the balls of a smaller one appears
        /// AROUND the camera — a twenty-level column materializing about a lens that was skimming a pancake —
        /// and the drift then backs the lens out through the balls it is now inside of. That was the owner's
        /// "the camera abruptly flies through the map" (#408): a cut in what hangs, under a camera placed for
        /// what hung before. The flight is still not restarted, which #405 asked for: the camera carries on
        /// round the island and drifts out, and the map arrives the moment there is room for it.
        /// </para>
        /// </summary>
        private void StepPreviewRequest(float elapsed)
        {
            if (_requestedPreview >= 0)
            {
                _requestSettle -= elapsed;

                if (_requestSettle <= 0f)
                {
                    int index = _requestedPreview;
                    _requestedPreview = -1;
                    TakePending(index);
                }
            }

            if (_pendingIndex < 0 || !LensClearOf(in _pendingFraming)) return;

            HangPending();
        }

        /// <summary>
        /// Reads entry <paramref name="index"/> and solves everything its hang needs — the offset, the glass,
        /// the framing — without hanging it, and turns the flight towards it so the lens starts making room.
        /// </summary>
        private void TakePending(int index)
        {
            LevelSet set = Game.LevelSet;
            if (set == null || index < 0 || index >= set.Count) return;

            //A file that will not read leaves whatever is hanging: the tile still describes and still starts the
            //level, and a preview is not worth an error the player has to see.
            if (!TryLoadPreview(set, index, out BallsMap map, out string name, out BallStyle style, out Level level))
                return;

            map.Center();

            _pendingIndex = index;
            _pendingMap = map;
            _pendingName = name;
            _pendingStyle = style;
            _pendingLevel = level;
            _pendingTopLevelY = SolveHang(map, out _pendingOffset, out _pendingCeilingCentreY);
            _pendingFraming = SolveFraming(map, _pendingTopLevelY);

            //The flight starts drifting onto the new map's framing NOW, whether or not it can hang yet: on the
            //wide leg that is the same drift #405 had, and on the close pass it is what carries the lens out
            SetFraming(_pendingFraming);

            if (!LensClearOf(in _pendingFraming))
                Console.WriteLine($"[menu] preview map {name} waits for the lens to clear the cluster");
        }

        /// <summary>Hangs the waiting map, its place first — the order a session builds a level in.</summary>
        private void HangPending()
        {
            //The place before the map, in the order a session builds a level (GameplayScreen.BuildLevel): the
            //scene states its own dome and weather, the level then says which dome and what it is like today, and
            //the map is hung last so the menu's glass takes the light rig those just derived.
            if (_pendingLevel != null)
            {
                if (_pendingLevel.Scene is SceneKind scene) Game.SetScene(scene);
                Game.SetSkyDome(Math.Clamp(_pendingLevel.SkyDome, (byte)1, BS3DGame.SKY_DOME_COUNT));
                Game.ApplySceneWeather(_pendingLevel.Weather);
            }

            HangPreview(_pendingMap, _pendingName, _pendingStyle, _pendingIndex,
                _pendingOffset, _pendingCeilingCentreY, _pendingTopLevelY);

            ClearPending();
        }

        /// <summary>
        /// Forgets a map waiting to hang, and turns the flight back to the map that does hang — the focus moved
        /// on, or a session took over; either way what the lens was making room for is not coming.
        /// </summary>
        private void DropPending()
        {
            if (_pendingIndex < 0) return;

            ClearPending();
            SetFraming(_hungFraming);
        }

        private void ClearPending()
        {
            _pendingIndex = -1;
            _pendingMap = null;
            _pendingName = null;
            _pendingLevel = null;
        }

        /// <summary>
        /// Reads entry <paramref name="index"/> of the set with the tolerance a session reads a level with: a
        /// level file carries its map and its look inside, anything else is tried as a plain map outright and
        /// stays vinyl. False on a file that will not read.
        /// </summary>
        private static bool TryLoadPreview(LevelSet set, int index, out BallsMap map, out string name,
            out BallStyle style, out Level level)
        {
            map = null;
            name = null;
            style = BallStyle.Beach;
            level = null;

            string path = set.ResolvePath(index);

            try
            {
                if (Level.IsLevelFile(path))
                {
                    level = Level.Load(path);

                    map = new BallsMap(level.Map);
                    name = set.DisplayName(index);

                    //Hung in whatever the level is authored in, so the front end promises the material as
                    //well as the shape (#258). A plain map file carries no look at all and stays vinyl.
                    style = level.Balls ?? BallStyle.Beach;
                }
                else
                {
                    map = new BallsMap(path);
                    name = Path.GetFileNameWithoutExtension(path);
                }
            }
            catch (Exception)
            {
                map = null;
                level = null;
            }

            return map != null;
        }

        /// <summary>
        /// Where a read map hangs: at the offset a session would hang it at, raised to where the ceiling socket
        /// settles it, with its glass over it. Solved apart from the hang itself since #408, so a map that has
        /// to wait for the lens can be measured for the wait. The map must be centred first.
        /// </summary>
        /// <returns>World Y the top level of balls hangs at — the figure the framing is solved off.</returns>
        private static float SolveHang(BallsMap map, out Vector3 offset, out float ceilingCentreY)
        {
            offset = GameplayScreen.FitClusterWorldOffset(map, out float fieldTopY);
            ceilingCentreY = CeilingPlate.CentreYAbove(fieldTopY);

            //AND THEN RAISED TO WHERE THE PHYSICS WOULD HAVE PUT IT, which is the other half of #254 and
            //the half that is not about the camera at all. A played cluster does not rest on its lattice:
            //the ceiling BallSocket ties a top ball's crown to a point one radius under the plate's CENTRE,
            //so the top level settles a whole diameter under it and its surface meets the plate's underside
            //exactly (BallsConstraintsBuilder.CeilingRestY, and CeilingPlate.CLEARANCE says the same thing
            //from the other end — "half the clearance this constant looks like it buys is spent that way").
            //A preview has no bodies and no solver, so it hung at the lattice height instead, one whole unit
            //of daylight short of the glass — a gap no level ever shows in play, on the one screen whose
            //job is to promise what play looks like.
            float topLevelY = BallsConstraintsBuilder.CeilingRestY(ceilingCentreY);
            offset.Y += topLevelY - fieldTopY;

            return topLevelY;
        }

        /// <summary>
        /// Hangs a read map over the island as the front end's preview: centred, at the offset a session would
        /// hang it at, raised to where the ceiling socket settles it, under the menu's own glass, with the
        /// camera's framing aimed at it. The random roll's form; the level picker's request (#405) hangs
        /// through the overload below with the figures it solved while it waited (#408).
        /// </summary>
        private void HangPreview(BallsMap map, string name, BallStyle style, int index)
        {
            map.Center();
            float topLevelY = SolveHang(map, out Vector3 offset, out float ceilingCentreY);
            HangPreview(map, name, style, index, offset, ceilingCentreY, topLevelY);
        }

        /// <summary>The hang itself, off figures <see cref="SolveHang"/> already solved for a centred map.</summary>
        private void HangPreview(BallsMap map, string name, BallStyle style, int index,
            Vector3 offset, float ceilingCentreY, float topLevelY)
        {
            _previewMap = map;
            _previewIndex = index;
            _previewStyle = Game.TestOptions.BallStyleOverride ?? style;
            _previewOffset = offset;

            //The gun under it (#1040): where a session would stand it for this map, loaded in this map's colours
            _menuGun.Place(map);

            //The menu's glass over what was just hung, and the sky palette the fresh renderer starts
            //without — the same re-run the session makes after its own refit.
            HangGlass(map, ceilingCentreY);

            //And the camera framed for it, off where the balls have just been hung rather than off the
            //lattice they would have hung on. Applied rather than solved again: a map that waited was
            //already measured, and what hangs and what the flight frames must be one reading.
            ApplyFraming(SolveFraming(map, topLevelY), map);

            //Whether the pass over the glass has the cluster's colour under the middle of its close frame (#1324)
            _glassCover = GlassPass.Cover(GlassPass.Columns(map, offset));

            Console.WriteLine($"[menu] preview map {name} — {map.GetBallsCount()} balls, {BallStyles.ToName(_previewStyle)}"
                + $", {Game.Scene}");
        }

        /// <summary>
        /// The setting with the preview in its gameplay slot: the host's pipeline sliced open, the map's
        /// cluster and the menu's glass drawn where the session draws its own. The collection happens
        /// <b>before</b> <see cref="BS3DGame.BeginSceneDraw"/> because the LOD ladder solves against the back
        /// buffer's height — the same slot <see cref="GameplayScreen.Draw"/> collects in — and the balls
        /// draw after it, in the states it binds. No trails, no warning grid: only the map hangs here,
        /// breathing on the wall clock — and, when a session is kept for Continue (#607), <b>its gun stands
        /// where it was left</b> (#650): <see cref="BS3DGame.StandingGun"/> is the one registration behind both
        /// the gun's shadow on the island and its drawing, so the front end cannot show the one without the other.
        /// With no session the front end's <b>own</b> gun stands in its place (#1040), through the same slots and a second
        /// registration (<see cref="BS3DGame.MenuGun"/>) held for the length of this frame.
        /// </summary>
        public override void Draw(GameTime gameTime)
        {
            //Stated, not inherited: the set is the whole program's and a session hangs its own level through it
            //in whatever that level is made of (#258).
            Game.Balls.Style = _previewStyle;

            //The glass clears as the lens comes over it on the pass over the glass (#1214), on the flight's own curve, and
            //goes back to the menu's as a replayed tour takes the camera off the flight (the flight's clock waits for it, so
            //the closeness would hold the clear pane over the tour's nearly level shots)
            Game.SetMenuCeilingClarity(_glassPass ? Closeness(_flightClock) * (1f - _tour.Blend) : 0f);

            BallDrawFrame ballFrame = Game.Balls.BeginFrame(Game.Camera);
            ballFrame.AddMap(_previewMap, _previewOffset);

            //The benchmark's swarm (#988), while its finale runs: into the same frame, so it is drawn, shadowed and paid for
            //as the game's own balls are
            Game.BenchmarkSwarm?.Collect(ballFrame, (float)gameTime.ElapsedGameTime.TotalSeconds);

            //The gun of a session kept for Continue (#650), or with none the front end's own (#1040): the rounds in its bore go
            //into the frame like any other ball, before BeginSceneDraw, whose shadow pass reads the buckets. The own gun is
            //registered for this frame only, so the shadow pass asks for it exactly when the frame draws it.
            IStandingGun gun = Game.StandingGun;
            Game.MenuGun = gun == null ? MenuGunInFrame : null;
            gun ??= Game.MenuGun;

            gun?.CollectBalls(ballFrame);

            //The preview plate's shadow, on the session's pattern (#553); none while no glass hangs (#1371)
            InstancedModelRenderer glass = _glassHangs ? Game.MenuCeilingRenderer : null;
            Game.CastCeilingShadow(glass, _menuCeilingWorld);

            SceneFrame sceneFrame = Game.BeginSceneDraw();

            //The preview plate's cables and winches from under it, with the setting (#896, the session's own order); nothing
            //before the backdrop has rolled a map and fitted them
            if (_glassHangs) Game.DrawCeilingRigging(Game.MenuCeilingRigging, _menuCeilingWorld, overGlass: false);

            //The savanna's fires with the setting, so the ceiling's glass bends them (#641, the session's own call)
            Game.DrawTranslucentsBehindGlass(sceneFrame);

            //The setting is what stands behind the preview plate from under it (#541) - see the session's own call
            Game.GrabCeilingBackground(glass, _menuCeilingWorld);

            //Where the session's gun stands, in the slot it draws in during play — after the grab, so the copy the
            //preview plate's glass bends holds the setting alone, as it does there
            gun?.Draw();

            Game.Balls.Draw(Game.WallClock);

            //The preview plate, hung from the pose RollPreviewMap wrote, at rest above the preview field's top level, and
            //drawn through the host, so this plate and the session's are one decision about how glass draws (#299). Null while
            //no glass hangs: before the first roll, and through the no-readable-level fallback. From under it before the drain's glass (CeilingPlate.SeenFromUnder):
            //a scene's flight replayed from the Scene page looks up through the funnel, and drawn after it the pane was not
            //there and the cluster hung from nothing (#1265)
            bool plateFirst = Game.CameraUnderCeiling(_menuCeilingWorld);

            if (plateFirst && glass != null)
                Game.DrawCeilingGlass(glass, _menuCeilingWorld);

            Game.DrawSettingGlass();

            if (!plateFirst && glass != null)
                Game.DrawCeilingGlass(glass, _menuCeilingWorld);

            //And its rigging from level with it or above, in front of the pane (#896)
            if (_glassHangs) Game.DrawCeilingRigging(Game.MenuCeilingRigging, _menuCeilingWorld, overGlass: true);

            //The gun's own glazing after the plate, as in play: the nearest translucent surface in the frame
            gun?.DrawGlass();

            //A page's own foreground (#856, Help's live balls), into the sharp layer the host composites over the UI at the
            //end of its Draw. After the balls, since it borrows the ball set's frame once more, and before the close
            Game.DrawPageForeground();

            //The game's name last of all, in front of everything the scene drew (#600) - see DrawWordmark
            Game.FinishSceneDraw(sceneFrame, drawOnTop: _drawWordmark);

            //The frame is closed and the shadow pass is behind it: the own gun's registration ends with it (#1040)
            Game.MenuGun = null;
        }

        /// <summary>
        /// The game's name in 3D (#248), over the main menu and Extras and under no other page (#1432) — handed to
        /// <see cref="BS3DGame.FinishSceneDraw"/> as the frame's on-top slot (#600) and cached in
        /// <see cref="_drawWordmark"/>, so the hand-over allocates nothing per frame.
        /// </summary>
        /// <remarks>
        /// <b>It stands in front of everything the scene drew, and that is the owner's ruling on seeing it
        /// clip (#600).</b> It hung 7 units in front of the lens with the scene's own depth, drawn between the
        /// balls and the glass — and the fly-in brings the lens to a unit and a half off the cluster, so balls
        /// and the ceiling's glass passed through the letters. The host now draws it last of the HDR pass over a
        /// depth buffer cleared for it: nothing in the scene can cut into it, the letters still occlude one
        /// another, and it keeps the frame's light rig, exposure, curve, grain and bloom — which the sharp
        /// presentation layer the cup uses would have kept too, but at the cost of a permanently allocated
        /// supersampled target on a screen the adaptive-quality probe measures, for a defocus the front end
        /// never runs. The glass's bent copy of the frame (#541) is taken before it, so the pane cannot bend the
        /// letters into itself; and the front end runs no velocity pass, so no motion blur is smeared over it.
        /// <para>
        /// <b>The gate is one question put to the active page rather than a call from the page</b>, and that is a
        /// correctness point, not a preference: Screen.Enter and Screen.Leave are raised on a PUSH and a POP only,
        /// and every other front-end page (Settings, Scene, About, the level picker, Extras) is pushed OVER the main
        /// menu without popping it — so a Present/Hide pair in MainMenuPage would leave the title standing behind
        /// all of them. Being covered is not signalled at all: CoveredChanged goes only to the screen that ends up
        /// on top (its doc, #585), and this screen is never that while a page stands. So
        /// <see cref="MenuPage.WordmarkPresence"/> is asked of whatever is active each frame: nothing by default, so a
        /// page added later shows no title, and whole on the two pages that wear the front end's composition (the
        /// main menu and Extras). Between those two nothing moves: the block is solved off the camera and the wall
        /// clock, never off the page, and the stack applies a push or a pop before the next draw, so there is no
        /// frame without a page on top. And the gate is in the
        /// front end's own screen rather than in the host, where the fireworks, the confetti and the cup are
        /// drawn: nothing the host draws is front-end-only (which is why <c>celebrate</c> and <c>confetti</c>
        /// work as front-end test levers at all), while this screen is not reached once a session is on the
        /// stack.
        /// </para>
        /// <para>
        /// <b>Under the splash only as the picture leaves, and only in its corner (#601, #621).</b> From #454 it
        /// was drawn there from the start, standing in the 2D logo's own layout while the picture cross-faded
        /// into it, then flying to the corner as the menu arrived; the owner ruled that out, and for a while the
        /// splash held its logo on black and cut to a menu this title already stood in. Since #621 the splash
        /// fades into the menu, and this title grows in about its corner over the leg the picture fades out on —
        /// the splash says how far (<see cref="SplashPage.WordmarkPresence"/>, the page's own answer), and it
        /// multiplies the flight's own presence below, which is one there. Held at zero before that leg, because the flat logo and the
        /// block at full strength together read as one garbled word.
        /// </para>
        /// <para>
        /// <b>And it steps aside for the fly-in (#261)</b>: across the approach the block shrinks to
        /// <see cref="WORDMARK_ASIDE_SCALE"/> of its size and back up across the retreat, on the flight's own
        /// curve — a small corner mark through the close pass, the owner's ruling that the title stays, small.
        /// </para>
        /// </remarks>
        private void DrawWordmark()
        {
            float arrival = (Manager?.Active as MenuPage)?.WordmarkPresence ?? 0f;

            //Zero is skipped inside Draw (MIN_PRESENCE), so the legs of the splash before the hand-over cost nothing
            //The logo build writes display-referred colour, which the resolve has to be told of (#929), with the veil it stands
            //on (#1376)
            if (arrival > 0f
                && Game.TitleWordmark != null
                && Game.TitleWordmark.Draw(Game.Camera, Game.WallClock,
                    presence: arrival, aside: MathHelper.Lerp(1f, WORDMARK_ASIDE_SCALE, Closeness(_flightClock))))
                Game.MarkDisplayReferredLayer(Game.TitleWordmark.Veil);
        }
    }
}
