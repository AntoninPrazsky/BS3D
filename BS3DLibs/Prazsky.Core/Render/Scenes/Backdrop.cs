using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// One scene's own share of <see cref="SceneRenderer"/> (#580): its config, its effects and buffers, how
    /// it pushes the one to the other, how it draws, and the questions about it that only it can answer. The
    /// renderer keeps one per <see cref="SceneKind"/> it draws in an array indexed by the kind and dispatches to
    /// it; the city and the neon city, which the hosts draw, have none and get the defaults below.
    /// <para>
    /// <b>The hooks are the ones the migrated scenes need and no more.</b> The issue's full list (the shadow
    /// receivers, fit and casters, the scene event, the ground glow) arrived with the first scene that had
    /// one to answer — the casters last, with the beach; an abstract hook nothing overrides is a promise nobody
    /// has tested.
    /// </para>
    /// <para>
    /// A backdrop is built eagerly by the renderer's constructor, in the constructor's own order, exactly as
    /// the code it came out of was — which is what keeps a migration pixel-identical. Every default here is
    /// the answer the renderer's old <c>default:</c> arm gave, so a hook a scene does not override behaves as
    /// that scene always did.
    /// </para>
    /// </summary>
    internal abstract class Backdrop : IDisposable
    {
        /// <summary>The device and the resources several scenes share, owned by the renderer.</summary>
        protected readonly BackdropServices Services;

        /// <summary>Takes the renderer's shared services; a derived constructor loads and pushes the rest.</summary>
        protected Backdrop(BackdropServices services)
        {
            Services = services;
        }

        /// <summary>Which scene this is.</summary>
        public abstract SceneKind Kind { get; }

        /// <summary>The scene's configuration — what <see cref="SceneRenderer.GetSceneConfig"/> answers.</summary>
        public abstract SceneConfig Config { get; }

        /// <summary>
        /// The scene's environment (<see cref="SceneRenderer.DrawEnvironmentOpaque"/>), up to the first thing it draws
        /// without writing depth. A scene that replaces the sky draws the whole of itself here, its sky included.
        /// </summary>
        public abstract void Draw(in SceneFrame frame);

        /// <summary>
        /// The rest of the environment (<see cref="SceneRenderer.DrawEnvironmentBlended"/>, #1098): from the first thing the
        /// scene draws without writing depth to its end, in the order it always had — the sea's water, the lagoon and what
        /// stands on its dry sand, the storm, the volcano's fountains, Mars's moons, the desert's creatures. It is drawn after
        /// <see cref="Draw"/> and after whatever it is blended over, the host's own wood and the sky included: the gap
        /// between the two halves is where a sky drawn after the opaque scene belongs, under all of this. ⚠ It starts from
        /// the states <see cref="Draw"/> leaves (the scene's baseline: alpha blend, depth test and write, back-face
        /// culling) and several of these draw under them unstated, so a host that draws something of its own in the gap
        /// puts that baseline back before this. It leaves the same. Nothing by default.
        /// </summary>
        public virtual void DrawBlended(in SceneFrame frame) { }

        /// <summary>
        /// Whether a host lays the island's <b>depth</b> into the frame before this environment and draws the island
        /// itself after it, where it always was (<see cref="SceneRenderer.EnvironmentFollowsIslandDepth"/>, #1098, which
        /// also refuses a multisampled target and a phone whatever this answers). True by default, and from any lens:
        /// every depth-tested pixel of the environment the island stands in front of is then turned away before its
        /// program runs, and the picture is the old one to the pixel, because the island's colour still goes over
        /// everything the environment drew — opaque or blended, nearer than the island or not (but the sea, <see cref="LapsIsland"/>), depth-tested or drawn with
        /// the test off (<c>ArenaIsland.DrawIslandDepth</c> has the whole argument). The island is opaque in every scene:
        /// its stone's program takes no fade, the sea's submerge included. A pass drawn with the depth test off (space) is
        /// not turned away, but space measured cheaper with the depth laid all the same. The big top shades its pass into
        /// a target of its own under supersampling (#1096), where the depth reaches nothing: there it was measured to
        /// neither pay nor cost, and it keeps the default.
        /// <para>
        /// <b>False</b> where the argument fails: where the environment blends something that also WRITES depth (the
        /// cavern's crystals: one standing in front of the island shows the hall behind it, the part behind the island
        /// included). ⚠ A backdrop that gains such a draw — blended, or faded by its alpha, and writing depth — where it
        /// can stand between a lens and the island says false too. And false where the depth was measured not to pay
        /// (the dream, whose one depth-off pass is the whole environment).
        /// </para>
        /// </summary>
        public virtual bool FollowsIslandDepth => true;

        /// <summary>
        /// Whether the island's colour belongs <b>between the two halves</b> of this environment
        /// (<see cref="SceneRenderer.EnvironmentLapsIsland"/>, #1267) instead of after both: where <see cref="DrawBlended"/>
        /// draws something that writes no depth and may stand in front of the stone. Drawn after it, the stone is painted over
        /// whatever it shows through. False by default; the sea's water says true.
        /// </summary>
        public virtual bool LapsIsland => false;

        /// <summary>
        /// The depth of a backdrop's solid things that can stand in front of the arena (#755), drawn into the caller's
        /// own target right after <see cref="Draw"/> - after the scale-up when the backdrop was shaded at display
        /// resolution, whose depth stays in that target (or which has none: the big top's, #1096). Nothing by default: a
        /// backdrop is a background.
        /// </summary>
        public virtual void DrawDepth(in SceneFrame frame) { }

        /// <summary>
        /// A pass that reads the frame drawn so far through <paramref name="pipeline"/>'s grab
        /// (<see cref="SceneRenderer.DrawHorizonRefraction"/>): the outback's heat shimmer at the skyline (#1135). A host
        /// calls it with the scene target bound, after both halves of the environment and the sky and before the island's
        /// colour, the gun and the cluster, so what it reads holds the far world and what stands in front of it is drawn over
        /// it afterwards. It must leave the device's states as it found them. Nothing by default.
        /// </summary>
        public virtual void DrawRefraction(in SceneFrame frame, PostProcessPipeline pipeline) { }

        /// <summary>The sun's shafts this frame has (<see cref="SceneRenderer.SunShaftsFor"/>), pointed for its lens, or null:
        /// the meadow's, the desert's, the mountains' and the savanna's on High and Ultra (#1340).
        /// <paramref name="sunlight"/> is how much of the sun's beam the clouds let through to the lens. None by default.</summary>
        public virtual SunShafts SunShaftsFor(in SceneFrame frame, float sunlight) => null;

        /// <summary>
        /// Which clouds dim the scene's shafts: the deck's own weather (<see cref="CloudField.SunlightThrough"/>), false and the
        /// default, or what the lens sees of the disc, past the heaps where they are drawn (<see cref="CloudField.SunSeenFrom"/>).
        /// </summary>
        public virtual bool ShaftsPassTheHeaps => false;

        /// <summary>The foreground weather drawn after the cluster, and space's saucer glass on High and Ultra
        /// (<see cref="SceneRenderer.DrawOverlays"/>); nothing by default.</summary>
        public virtual void DrawOverlays(in SceneFrame frame) { }

        /// <summary>The translucent things that stand on the ground rather than around the lens
        /// (<see cref="SceneRenderer.DrawGrounded"/>), those of <paramref name="part"/>: between the two halves everything is
        /// drawn once. Nothing by default.</summary>
        public virtual void DrawGrounded(in SceneFrame frame, GroundedPart part) { }

        /// <summary>
        /// Whether a supersampled frame shades this backdrop at the back buffer's size and scales it up
        /// (<see cref="SceneRenderer"/>'s <c>DrawBackdropAtDisplayResolution</c>): space (all but its stars, #1132), the dream, the cavern and the big top.
        /// False by default: a backdrop that answers true gives up its supersampling (one shade a display pixel, or the
        /// target's own samples) and must look right at that, sizing whatever it draws in pixels off the target it is
        /// shaded in (the bound viewport), and must draw what has to occlude the arena in <see cref="DrawDepth"/>. Each
        /// scene's override is the one line that turns its look back.
        /// </summary>
        public virtual bool DrawsAtDisplayResolution => false;

        /// <summary>
        /// The multisample count of the display-resolution target (<see cref="DrawsAtDisplayResolution"/>): 0 for a
        /// full-screen pass, which has no edges to smooth; a backdrop of meshes asks for samples so its silhouettes keep the
        /// edges supersampling would have given them (the cavern, #958).
        /// </summary>
        public virtual int DisplayResolutionMultiSampleCount => 0;

        /// <summary>Whether the display-resolution target needs a depth buffer (a backdrop of meshes); the renderer clears
        /// it when it binds the target.</summary>
        public virtual bool DisplayResolutionDepth => false;

        /// <summary>
        /// Brings the display-resolution picture (<see cref="DrawsAtDisplayResolution"/>) into the bound supersampled scene
        /// target itself, instead of the renderer's plain bilinear scale-up; returns false to take that scale-up. Space
        /// does (#1132): it shades all but its stars at the display's size and draws the stars over the scale-up at the
        /// supersampled one, because a star shaded once a display pixel loses its peak. Called with the scene target
        /// bound; the renderer restores the opaque scene's states after it.
        /// </summary>
        public virtual bool ComposeDisplayResolution(Texture2D shaded, in SceneFrame frame) => false;

        /// <summary>The scene's own light rig (<see cref="SceneRenderer.TryGetLightRig"/>); false takes the dome's.</summary>
        public virtual bool TryGetLightRig(float wallClock, out SceneLightRig rig)
        {
            rig = default;
            return false;
        }

        /// <summary>
        /// How long the scene's own celebration of a won level runs, in seconds (#1401), a longer one for a finished chapter
        /// (<paramref name="grand"/>) if the scene wants it; 0, the default, for a scene without one, whose wins the host's
        /// fireworks answer. A scene that answers more than 0 says so in <see cref="SceneCatalog"/> too, draws its show off
        /// <see cref="BackdropServices.Celebration"/>, and stands at rest at both ends of it.
        /// </summary>
        public virtual float CelebrationSeconds(bool grand) => 0f;

        /// <summary>
        /// The sounds of that celebration in the order of their seconds, which the host plays as the clock reaches them
        /// (<see cref="SceneCelebration.TakeCue"/>). Asked once, as a show begins. None by default: a silent show.
        /// </summary>
        public virtual CelebrationCue[] CelebrationCues(bool grand) => Array.Empty<CelebrationCue>();

        /// <summary>
        /// The sun the scene states for itself (<see cref="SceneRenderer.TryGetSunDirection"/>) over the dome's
        /// and the shared domeless one; false takes one of those. Only the Moon and the Big Top state one.
        /// </summary>
        public virtual bool TryGetSunDirection(out Vector3 direction)
        {
            direction = default;
            return false;
        }

        /// <summary>
        /// How high the scene's roof stands straight over (<paramref name="x"/>, <paramref name="z"/>), for what hangs from
        /// it (<see cref="SceneRenderer.RoofAbove"/>, #896): infinity under an open sky. The two scenes with a roof answer,
        /// and both draw it without the depth that would hide what passes through it: the cavern's vault and the Big Top's
        /// canvas.
        /// </summary>
        public virtual float RoofAbove(float x, float z) => float.PositiveInfinity;

        /// <summary>The scene's establishing viewpoint (<see cref="SceneRenderer.TryGetViewpoint"/>).</summary>
        public virtual bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            viewpoint = default;
            return false;
        }

        /// <summary>
        /// The event the scene stages on its own clock at <paramref name="time"/>
        /// (<see cref="SceneRenderer.TryGetSceneEvent"/>) — the storm's strike; false for a scene that stages
        /// nothing.
        /// </summary>
        public virtual bool TryGetSceneEvent(float time, out SceneEvent staged)
        {
            staged = default;
            return false;
        }

        /// <summary>
        /// A light on the ground that lights the underside of the cloud deck at <paramref name="time"/>
        /// (<see cref="SceneRenderer.TryGetGroundGlow"/>) — the volcano's crater; false, with a range of 1, for a
        /// scene with nothing burning under its sky.
        /// </summary>
        public virtual bool TryGetGroundGlow(float time, out Vector3 position, out Vector3 color, out float range)
        {
            position = default;
            color = default;
            range = 1f;
            return false;
        }

        /// <summary>
        /// The scene's effects that read the sun's shadow map (they include <c>Shadows.fxh</c>), gathered once at load
        /// into the renderer's one receiver list (its <c>RegisterShadowReceivers</c>) — none by default. A scene that
        /// states receivers states its <see cref="TryShadowFit"/> too: fitted but not receiving casts into a map
        /// nobody reads, receiving but not fitted is handed 0 every frame.
        /// </summary>
        public virtual IEnumerable<Effect> ShadowReceivers => Array.Empty<Effect>();

        /// <summary>
        /// Where the scene's ground sits and how far the sun shadow map's box has to reach below and above it (the
        /// renderer's <c>TryShadowFit</c>, which centres the box on the camera and adds the island's headroom and
        /// the margin); false for a scene that takes no map, which is the default.
        /// </summary>
        public virtual bool TryShadowFit(out float groundY, out float below, out float above)
        {
            groundY = below = above = 0f;
            return false;
        }

        /// <summary>
        /// Whether the map takes in every caster whose shadow falls in its window, those past the box towards the sun too
        /// (<see cref="SunShadowMap.Fit"/>), so a shadow at the far end of the map fades out with the window and is never cut
        /// across. Off by default: a scene that turns it on gets shadows it did not draw, and is looked at for them.
        /// </summary>
        public virtual bool WholeThrow => false;

        /// <summary>
        /// Whether the scene has casters of its own to draw into the sun's shadow map (<see cref="DrawShadowCasters"/>) —
        /// the beach's palms and rocks, the savanna's planting. False by default: in every other scene the casters are all
        /// the host's (the island, the gun, the forest's wood), and a caller that hands none in then gets no map rather
        /// than an empty one it pays to read every pixel. Every executable hands its casters in (the map editor its island,
        /// balls, wood and towers since #1210).
        /// </summary>
        public virtual bool HasShadowCasters => false;

        /// <summary>
        /// Draws the scene's own casters into the sun's shadow map, which the renderer's <c>DrawShadowMaps</c> has bound
        /// with its states set (opaque, depth-writing, <c>CullNone</c>); <paramref name="shadowViewProjection"/> is the
        /// map's world → clip matrix. Before the host's casters, as the renderer's own switch drew them. Nothing by
        /// default; a scene that draws something here says so in <see cref="HasShadowCasters"/>.
        /// </summary>
        public virtual void DrawShadowCasters(Matrix shadowViewProjection) { }

        /// <summary>
        /// The scene's terrain effect and its CPU mirror (<see cref="SceneRenderer.TryGetTerrainProbe"/>, the
        /// Testbed's <c>mirrorcheck</c>, #590); false for a scene with no mirror. Nothing in a frame asks it.
        /// </summary>
        public virtual bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = null;
            mirror = null;
            return false;
        }

        /// <summary>
        /// What of the scene a ball comes down on (<see cref="SceneRenderer.TryGetSolids"/>, #1343): its ground as drawn
        /// round the island, for the host's physics world. False by default, and a scene answers only once its collider
        /// has been checked against its picture (see <see cref="SceneSolids"/>). Asked once a level, never in a frame.
        /// </summary>
        public virtual bool TryGetSolids(out SceneSolids solids)
        {
            solids = null;
            return false;
        }

        /// <summary>
        /// The water of the scene a ball can fall into (<see cref="SceneRenderer.TryGetWater"/>, #1361). False by default: a
        /// scene answers once its water splashes and swallows a ball.
        /// </summary>
        public virtual bool TryGetWater(out SceneWater water)
        {
            water = null;
            return false;
        }

        /// <summary>A ball went into the water at <paramref name="at"/> at <paramref name="speed"/> (<see cref="SceneRenderer.Splash"/>).</summary>
        public virtual void Splash(Vector3 at, float speed, float time) { }

        /// <summary>What the scene's water does to a ball under it (<see cref="SceneRenderer.ApplySeaSubmerge"/>); false for no water.</summary>
        public virtual bool TryGetSubmerge(out SubmergeFade fade)
        {
            fade = default;
            return false;
        }

        /// <summary>
        /// The quality tier crossed <see cref="SceneRenderer.SceneDetail"/>'s line: pick the reduced or the
        /// authored program. Called only on a change, never from the constructor — which is the old
        /// <c>SelectDetailTechniques</c>' own timing, and the reason a scene draws with its effect's default
        /// technique until a host first sets the detail.
        /// </summary>
        public virtual void OnDetailChanged(float sceneDetail) { }

        /// <summary>
        /// The host has selected this scene (<see cref="SceneRenderer.Prepare"/>): a backdrop that builds itself off the
        /// frame starts then, so a launch that never shows it builds nothing, and the sea starts its vessels' passage again
        /// (#1125). Nothing by default.
        /// </summary>
        public virtual void Prepare() { }

        /// <summary>
        /// The first thing <see cref="SceneRenderer.DrawShadowMaps"/> does, every frame and before any of its gates, with the
        /// back buffer bound and nothing of the frame drawn yet: the one moment a backdrop may draw into a target of its own
        /// without costing the scene target a resolve. The outback bakes its formations' cast shadows here when the sun moves
        /// (#967). It must leave the back buffer bound and the device's states as it found them. Nothing by default.
        /// </summary>
        public virtual void BeforeShadowMaps(Vector3 sunDirection) { }

        /// <summary>
        /// <see cref="SceneRenderer.DrawShadowMaps"/> no longer serves this backdrop: the host has turned to another scene, or
        /// draws none of this one's scenery. A backdrop that holds a large target only while it is drawn gives it back here,
        /// and builds it again in <see cref="BeforeShadowMaps"/> when it is next wanted (Mars's bake, #1100). Nothing by default.
        /// </summary>
        public virtual void Leave() { }

        /// <summary>
        /// Frees what this backdrop built. An effect loaded from the content manager is the manager's and is not
        /// disposed; a clone of one (<c>Effect.Clone</c>, the aurora's snow) is the backdrop's own and is.
        /// </summary>
        public virtual void Dispose() { }
    }

    /// <summary>
    /// What <see cref="SceneRenderer"/> shares with every <see cref="Backdrop"/>: the device, the full-screen
    /// quad the sky-replacing passes draw over, and the caller's supersampling factor.
    /// </summary>
    internal sealed class BackdropServices
    {
        /// <summary>The device every scene draws on.</summary>
        public GraphicsDevice GraphicsDevice { get; }

        /// <summary>
        /// Four corners already in normalized device coordinates, drawn as a triangle strip — nothing
        /// transforms it. Space built it; the dream, the cavern, the Moon's and the aurora's skies, Mars's moons
        /// and the Grid's void all draw over the same one, because a corner quad has nothing scene-specific
        /// about it. Owned (and disposed) by the renderer.
        /// </summary>
        public VertexBuffer FullScreenQuad { get; }

        /// <summary>The caller's supersampling factor — <see cref="SceneRenderer.SupersampleFactor"/>, which forwards here.</summary>
        public int SupersampleFactor { get; set; } = 1;

        /// <summary>Whether the scenes draw their finer meshes — <see cref="SceneRenderer.FineMeshes"/>, which forwards here.
        /// Read per draw, so a tier change needs no hook.</summary>
        public bool FineMeshes { get; set; } = true;

        /// <summary>Whether a supersampled terrain lays its depth through its depth twin before it is shaded —
        /// <see cref="SceneRenderer.TerrainDepthFirst"/>, which forwards here.</summary>
        public bool TerrainDepthFirst { get; set; } = true;

        /// <summary>
        /// Whether this frame's terrains are drawn twice (#1097): the depth through the ground's depth twin, then the ground
        /// shaded on it with depth writes off. Where the frame supersamples, unless the Testbed pins it off.
        /// </summary>
        public bool LaysTerrainDepth => SupersampleFactor > 1 && TerrainDepthFirst;

        /// <summary>Whether a supersampled frame lays the planting's leaf cards' depth before they are shaded —
        /// <see cref="SceneRenderer.LeafDepthFirst"/>, which forwards here.</summary>
        public bool LeafDepthFirst { get; set; } = true;

        /// <summary>
        /// Whether this frame's leaf cards are drawn twice (#1299): their depth, cut and with no colour, then shaded on it once a pixel.
        /// Where the frame supersamples, unless the Testbed pins it off.
        /// </summary>
        public bool LaysLeafDepth => SupersampleFactor > 1 && LeafDepthFirst;

        /// <summary>Whether a distance rule reaches farther than High's — <see cref="SceneRenderer.FarDetail"/>, which forwards
        /// here. Read per draw, so a tier change needs no hook.</summary>
        public bool FarDetail { get; set; }

        /// <summary>
        /// The lens of the frame whose sun's map is being drawn: <see cref="SceneRenderer.DrawShadowMaps"/> states it before the
        /// backdrop's casters, which are handed only the map's matrix, so a rule by the distance from the lens casts what the
        /// camera's pass of the same frame draws (the savanna's scrub and treeline, #1195, <see cref="ScatterSwap"/>).
        /// </summary>
        public Vector3 ShadowLens { get; set; }

        /// <summary>
        /// True while the renderer has a backdrop drawing into its own display-resolution target (#155) rather than the
        /// caller's: whatever depth the backdrop writes then stays in that target and never reaches the scene's.
        /// </summary>
        public bool ShadingAtDisplayResolution { get; set; }

        /// <summary>
        /// The clock of the celebration of a won level (#1401), at rest unless the host began one. A backdrop asks
        /// <see cref="SceneCelebration.RunsIn"/> with its own kind and reads the seconds; it never writes it.
        /// </summary>
        public SceneCelebration Celebration { get; } = new();

        /// <summary>
        /// The renderer's seed offset (its constructor's <c>seedOffset</c>): what every seeded arrangement adds to its
        /// own constant, 0 being the arrangement that shipped.
        /// </summary>
        public int SeedOffset { get; }

        /// <summary>
        /// The falling snow the mountain and the aurora share (#205, a service since #580): its flake buffer and
        /// its draw. Set by the renderer where the snow stood in its constructor, before any backdrop that snows
        /// is built; the renderer disposes it.
        /// </summary>
        public Snowfall Snowfall { get; set; }

        /// <summary>
        /// The flock the savanna, the desert, the outback and the beach share (#235, a service since #580). Set by
        /// the renderer where the birds stood in its constructor, before any backdrop that draws it is built; the
        /// renderer disposes it.
        /// </summary>
        public BirdFlock Birds { get; set; }

        /// <summary>
        /// The radius cut out of every terrain around the arena — <see cref="SceneRenderer.TerrainHoleRadius"/>, which
        /// forwards here. Written by the host at any time, so a backdrop reads it at draw time.
        /// </summary>
        public float TerrainHoleRadius { get; set; }

        //Every terrain grid, one per distinct (vertices a side, extent); the renderer's, which disposes it.
        private readonly TerrainGridCache _gridCache;

        /// <summary>
        /// Where BuildQuadIndexBuffer refuses (#589): the largest quad count whose four vertices a quad stay
        /// addressable by a 16-bit index, one short of 65 536 / 4 so the last index is never 0xFFFF.
        /// </summary>
        public const int MAX_BILLBOARD_QUADS = 16383;

        /// <summary>
        /// The land past every open-ground scene's own grid and the fade into the sky (#551), a service since #580.
        /// Owned (and disposed) by the renderer.
        /// </summary>
        public FarField FarField { get; }

        /// <summary>
        /// The services over a device, the quad, the grid cache and the far field the renderer built on it, and its
        /// seed offset.
        /// </summary>
        public BackdropServices(GraphicsDevice graphicsDevice, VertexBuffer fullScreenQuad, int seedOffset, TerrainGridCache gridCache,
            FarField farField)
        {
            GraphicsDevice = graphicsDevice;
            FullScreenQuad = fullScreenQuad;
            SeedOffset = seedOffset;
            _gridCache = gridCache;
            FarField = farField;
        }

        /// <summary>
        /// The one builder of the 16-bit index buffers every billboard in the scenes is drawn through (#589) — the storm's
        /// cloud puffs and bolts, the snow, the spray, the volcano's fountains and ash, the campfire sparks and the
        /// flame: two triangles a quad over four vertices a quad, in the winding the billboard shaders here already
        /// expect. <paramref name="mirrored"/> is the flame's order, whose quads stand on their base (corner y 0..1)
        /// rather than about their middle, so both of its triangles are listed the other way round.
        /// <para>
        /// ⚠ <b>It refuses a count past <see cref="MAX_BILLBOARD_QUADS"/></b>, where a 16-bit index would wrap and
        /// the later quads would silently draw the first ones' vertices — the failure the terrain grids' own note
        /// (<see cref="TerrainGridCache"/>) records a long hunt for. Five copies of this loop stood here until #589
        /// and only the volcano's counts were clamped; the snow and the spray trusted their configs.
        /// </para>
        /// </summary>
        public IndexBuffer BuildQuadIndexBuffer(int quads, bool mirrored = false)
        {
            CheckBillboardQuads(quads);

            short[] indices = new short[quads * 6];
            for (int i = 0; i < quads; i++)
            {
                int v = i * 4;
                int o = i * 6;
                if (mirrored)
                {
                    indices[o] = (short)v; indices[o + 1] = (short)(v + 1); indices[o + 2] = (short)(v + 2);
                    indices[o + 3] = (short)(v + 2); indices[o + 4] = (short)(v + 1); indices[o + 5] = (short)(v + 3);
                }
                else
                {
                    indices[o] = (short)v; indices[o + 1] = (short)(v + 2); indices[o + 2] = (short)(v + 1);
                    indices[o + 3] = (short)(v + 1); indices[o + 4] = (short)(v + 2); indices[o + 5] = (short)(v + 3);
                }
            }

            IndexBuffer buffer = new(GraphicsDevice, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            buffer.SetData(indices);

            return buffer;
        }

        /// <summary>Throws when <paramref name="quads"/> would overflow a 16-bit index; see <see cref="BuildQuadIndexBuffer"/>.</summary>
        public static void CheckBillboardQuads(int quads)
        {
            if (quads > MAX_BILLBOARD_QUADS)
                throw new ArgumentOutOfRangeException(nameof(quads), quads,
                    $"A billboard buffer holds at most {MAX_BILLBOARD_QUADS} quads: its indices are 16-bit, and past that they wrap.");
        }

        /// <summary>
        /// The flat lattice grid of <paramref name="n"/> vertices a side over <paramref name="extent"/> that a
        /// terrain scene displaces, from <see cref="TerrainGridCache"/> (#589): scenes asking for the same pair
        /// share one pair of buffers, which the cache owns — a holder gives its grid back with
        /// <see cref="TerrainGridCache.Release(int, float, bool)"/> and never disposes it. The indices are 32-bit; the cache's
        /// builder carries the note on why a grid over 255 a side must never have 16-bit ones. <paramref name="nearFirst"/>
        /// asks for its quads in rings from the centre out, a separate grid (#781, <see cref="TerrainGridCache"/>).
        /// </summary>
        public void AcquireGridMesh(int n, float extent, out VertexBuffer vertexBuffer, out IndexBuffer indexBuffer, out int indexCount,
            bool nearFirst = false)
        {
            TerrainGridCache.Grid grid = _gridCache.Acquire(n, extent, nearFirst);
            vertexBuffer = grid.Vertices;
            indexBuffer = grid.Indices;
            indexCount = grid.IndexCount;
        }

        /// <summary>
        /// Gives back one reference to the grid <see cref="AcquireGridMesh"/> handed out for the pair
        /// (<see cref="TerrainGridCache.Release(int, float, bool)"/>): what a scene that retakes its grid at another density does with
        /// the old one, rather than disposing a pair of buffers another scene may be drawing.
        /// </summary>
        public void ReleaseGridMesh(int n, float extent, bool nearFirst = false) => _gridCache.Release(n, extent, nearFirst);

        /// <summary>
        /// The same grid with its quads in blocks and the blocks' table (#1035, <see cref="TerrainGridCache.Order.Blocks"/>), for a
        /// pass that draws only what its lens sees (<see cref="TerrainGridCache.DrawSeenBlocks"/>). Shared and owned as
        /// <see cref="AcquireGridMesh"/>'s are; given back with <see cref="ReleaseBlockedGrid"/>.
        /// </summary>
        public TerrainGridCache.Grid AcquireBlockedGrid(int n, float extent) => _gridCache.Acquire(n, extent, TerrainGridCache.Order.Blocks);

        /// <summary>Gives back one reference to the grid <see cref="AcquireBlockedGrid"/> handed out for the pair.</summary>
        public void ReleaseBlockedGrid(int n, float extent) => _gridCache.Release(n, extent, TerrainGridCache.Order.Blocks);

        /// <summary>
        /// A static buffer of <paramref name="count"/> camera-facing quads, each carrying a fixed random point
        /// in the unit cube and one more random — everything a shader needs to animate a particle entirely in
        /// its vertex shader. The volcano's fountains, its plume and its ash, the campfire sparks, the mountain's
        /// snow and the sea's spray are all built from this (the last two were copies of it until #589, and their
        /// seeds make the same sequences through it). Refuses a count past <see cref="MAX_BILLBOARD_QUADS"/>.
        /// </summary>
        public void BuildBillboardParticles(int count, int seed, ref VertexBuffer vertexBuffer, ref IndexBuffer indexBuffer)
        {
            CheckBillboardQuads(count);

            vertexBuffer?.Dispose();
            indexBuffer?.Dispose();
            vertexBuffer = null;
            indexBuffer = null;

            if (count <= 0) return;

            SceneRenderer.BillboardVertex[] vertices = new SceneRenderer.BillboardVertex[count * 4];
            Random rng = new(seed);
            for (int i = 0; i < count; i++)
            {
                Vector3 basePosition = new((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
                float rand = (float)rng.NextDouble();
                int v = i * 4;
                vertices[v] = new SceneRenderer.BillboardVertex(basePosition, new Vector3(-1f, 1f, rand));
                vertices[v + 1] = new SceneRenderer.BillboardVertex(basePosition, new Vector3(1f, 1f, rand));
                vertices[v + 2] = new SceneRenderer.BillboardVertex(basePosition, new Vector3(-1f, -1f, rand));
                vertices[v + 3] = new SceneRenderer.BillboardVertex(basePosition, new Vector3(1f, -1f, rand));
            }
            vertexBuffer = new VertexBuffer(GraphicsDevice, SceneRenderer.BillboardVertex.Declaration, vertices.Length, BufferUsage.WriteOnly);
            vertexBuffer.SetData(vertices);

            indexBuffer = BuildQuadIndexBuffer(count);
        }
    }
}
