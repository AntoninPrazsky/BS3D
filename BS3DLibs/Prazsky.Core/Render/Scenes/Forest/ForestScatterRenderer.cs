using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The forest scatter's rendering hardware: everything the trees, boulders, stumps and dead wood are
    /// drawn <b>with</b>, as <see cref="ForestScatter"/> is everything about <b>where</b> they stand. The two
    /// procedural <see cref="SurfaceTexture"/>s, the twenty mesh variants (six spruces, four broadleaves,
    /// three boulders, two stumps, and since #462 three snags and two fallen logs), the seventy-two
    /// <see cref="InstancedModelRenderer"/>s that dress them as bark, foliage, snow, weathered stone and sawn wood
    /// (forty-two of them High and Ultra's spruce crowns, #733, and their stems, #960), the three matte
    /// <see cref="BasicEffectParams"/>,
    /// the per-variant tints and the instanced draws.
    /// <para>
    /// It lived in the Game alone until #75, which is exactly why the Testbed and the map editor drew the
    /// forest as a bare clearing — the terrain under it was always the shared <see cref="SceneRenderer"/>'s,
    /// so all three executables had the glade and only one of them had the wood standing in it. Nothing here
    /// is the Game's by nature; the split was an accident of where the scene was built.
    /// </para>
    /// <para>
    /// <b>Each kind is built at several sets of proportions AND its own structural seed</b>, and the scatter
    /// splits its instances between them. One mesh per kind is what makes a grove read as one tree stamped out
    /// fifty times — a uniform scale and a yaw do not change a silhouette, and the silhouette is what the eye
    /// counts. The variety is in the <b>mesh</b> rather than in a per-instance stretch, which would only give one
    /// silhouette squashed; the shader would shade one correctly (<c>NormalToWorld</c>, #569), and the one instance that
    /// is not scaled evenly is an aurora boulder grown taller (<see cref="GroundSettling.SeatStone"/>). The seed rolls what
    /// proportions cannot: the spruce's tier layout, the broadleaf's leaf lobes, every part's wobble phase
    /// (see <see cref="TreeMesh"/>) — proportions alone made three copies of one tree at three sizes, and the
    /// eye caught it. Six spruces, four broadleaves, three boulders and two stumps: some two dozen instanced
    /// draws over the whole scene, against a scatter that measured thirteen frames out of nine hundred.
    /// </para>
    /// <para>
    /// <b>The per-draw tints are encoded once and cached</b>, which is the one thing the hoist changes rather
    /// than moves. The Game rebuilt all twenty-five of them on every frame the forest was on screen — a
    /// <c>GetSceneConfig</c> plus a <c>ToVector3</c> per kind and a <see cref="ColorSpace.LinearToSrgb(Vector3)"/> per
    /// variant — for values nothing can change once the wood is built. So the config is read at construction
    /// and nowhere else: a scene's config is fixed in code, and the one thing that used to edit one at runtime
    /// (the map editor's live panel, which this component grew a <c>Replant</c> for) went in #522.
    /// </para>
    /// <para>
    /// <b>Sky-lit enrolment stays the caller's</b>, for the reasons <see cref="SkyLightRig"/> gives — each
    /// executable has its own list and its own reasons. What this contributes is <see cref="Renderers"/>, the
    /// one array the enrolment and the disposal both walk, so neither can fall out of step with the variant
    /// lists. Every variant of every kind takes part, or a spruce of the variant that was missed would stand
    /// under the light rig of whatever dome was up when it was made.
    /// </para>
    /// <para>
    /// <b>The frame sequence stays the caller's too.</b> <see cref="Draw"/> touches no GPU state at all and
    /// gates on no scene: the caller keeps the <c>if (scene == SceneKind.Forest)</c> test and places the draw
    /// after the forest terrain the scatter stands on and before the island (see <see cref="Draw"/> for the
    /// state it assumes on entry).
    /// </para>
    /// <para>
    /// <b>It owns no content.</b> The shared instancing effect (<c>Shaders/InstancedModel.fx</c>) is compiled
    /// by the caller's content pipeline, handed in, and never disposed here — the libraries have no content
    /// pipeline of their own (see CLAUDE.md). Nothing here looks an effect parameter up by name; every draw
    /// goes through <see cref="InstancedModelRenderer"/>, which caches its own handles at construction, and
    /// every never-changing per-renderer value is set once in its object initialiser.
    /// </para>
    /// </summary>
    public sealed class ForestScatterRenderer : IDisposable
    {
        /// <summary>
        /// The scatter seed the Game shipped, and the same seed always plants the same forest. A
        /// <c>const</c> so it can be a default argument; nothing has ever wanted another one.
        /// </summary>
        public const int DEFAULT_SEED = 77125;

        /// <summary>
        /// One of the spruce variants of <see cref="CONIFER_VARIANTS"/>: its width and height as factors of the config's
        /// conifer figures, the structural roll its <see cref="TreeMesh"/> is built with, and whether it stands on the
        /// long bare stem of a stand's crowded trees (<see cref="ForestTreeConfig.ConiferStandTrunk"/>).
        /// </summary>
        public readonly record struct SpruceVariant(float Width, float Height, int Seed, bool Stand);

        /// <summary>
        /// The six spruces every forest is planted with, in this order (the planting splits the conifers between them by
        /// index). The one copy of the table: the Potato path's stand (<c>PotatoBackdrop.SpruceProxies</c>) stands its
        /// cones in these proportions, so a change here moves both woods. Each variant is FOR a silhouette, not a size.
        /// </summary>
        public static readonly SpruceVariant[] CONIFER_VARIANTS =
        {
            new(1f, 1f, 11, false),          //the authored spruce
            new(0.78f, 1.24f, 23, true),     //a narrow, taller one — the crowded stems of a stand, bare low down
            new(1.3f, 0.76f, 37, false),     //a broad, squat one — an old tree with room around it
            new(0.9f, 1.1f, 41, false),      //an ordinary tree that is nobody's copy
            new(1.12f, 0.94f, 53, false),    //slightly stout
            new(0.7f, 1.38f, 67, true),      //a spire — the one that carries the skyline, on a long bare stem
        };

        /// <summary>How many broadleaf meshes every planting is split between (<see cref="Plant"/>).</summary>
        public const int BROADLEAF_VARIANTS = 4;

        /// <summary>One of the broadleaf variants of <see cref="BROADLEAF_SHAPES"/>: its width and height as factors of the
        /// config's broadleaf figures and the structural roll its tree is grown with.</summary>
        public readonly record struct BroadleafVariant(float Width, float Height, int Seed);

        /// <summary>
        /// The four broadleaves every forest is planted with, in this order (the planting splits them by index): the one copy, which
        /// this renderer grows Low and Medium's trees from and the forest's backdrop the same trees in leaf for High and Ultra (#962).
        /// </summary>
        public static readonly BroadleafVariant[] BROADLEAF_SHAPES =
        {
            new(1f, 1f, 79),          //the authored broadleaf
            new(0.82f, 1.3f, 83),     //narrower and taller, its crown carried higher
            new(1.22f, 0.85f, 97),    //broad and low — an old oak's spread
            new(0.95f, 1.12f, 101),   //an ordinary tree between them
        };

        /// <summary>
        /// The whorl plan and the trunk's radius of a spruce variant as <paramref name="cfg"/> grows it, with no device: what the stem
        /// its boughs are rooted in is built by where the backdrop draws it (#1224, <see cref="ForestWood.SpruceStem"/>).
        /// </summary>
        internal static (SpruceWhorlPlan Plan, float Trunk) PlanOf(ForestTreeConfig cfg, SpruceVariant variant) =>
            (TreeMesh.PlanConifer(cfg.TrunkBaseRadius * variant.Width, cfg.TrunkTopRadius * variant.Width,
                cfg.ConiferTrunkHeight * variant.Height * (variant.Stand ? cfg.ConiferStandTrunk : 1f),
                cfg.ConiferCrownRadius * variant.Width, cfg.ConiferCrownHeight * variant.Height, variant.Seed,
                cfg.ConiferTiers, cfg.ConiferTierSpread, cfg.ConiferRaggedness), cfg.TrunkBaseRadius * variant.Width);

        /// <summary>A broadleaf variant's figures (trunk radius, trunk height, crown radius, crown height) from the config's.</summary>
        public static (float TrunkRadius, float TrunkHeight, float CrownRadius, float CrownHeight) BroadleafFigures(
            ForestTreeConfig cfg, BroadleafVariant variant) =>
            (cfg.TrunkBaseRadius * variant.Width, cfg.TrunkHeight * variant.Height, cfg.CrownRadius * variant.Width,
                cfg.CrownHeight * variant.Height);

        /// <summary>
        /// The three boulders' proportions against <see cref="ForestRockConfig.Radius"/> and <c>Height</c> (X radius, Y
        /// height), one copy: the meshes are built from it, and the aurora's drifts round them are sized by it (#963).
        /// </summary>
        public static readonly Vector2[] ROCK_SHAPES = { new(1f, 1f), new(1.25f, 0.7f), new(0.8f, 1.5f) };

        /// <summary>Where each boulder starts in the lathe's wobble (<see cref="RockMesh"/>), indexed as <see cref="ROCK_SHAPES"/>.</summary>
        private static readonly float[] ROCK_PHASES = { 0f, 2.1f, 4.2f };

        /// <summary>Boulder <paramref name="variant"/>'s own points at scale 1 (<see cref="RockMesh.Surface"/>), as its mesh is built.</summary>
        internal static Vector3[] RockSurface(ForestRockConfig rocks, int variant) =>
            RockMesh.Surface(rocks.Radius * ROCK_SHAPES[variant].X, rocks.Height * ROCK_SHAPES[variant].Y, irregularityPhase: ROCK_PHASES[variant]);

        /// <summary>The two stumps' proportions against <see cref="ForestStumpConfig.Radius"/> and <c>Height</c> (X radius, Y height).</summary>
        public static readonly Vector2[] STUMP_SHAPES = { new(1f, 1f), new(1.3f, 0.55f) };

        /// <summary>Where each stump starts in the lathe's wobble (<see cref="StumpMesh"/>), indexed as <see cref="STUMP_SHAPES"/>.</summary>
        private static readonly float[] STUMP_PHASES = { 0f, 3.3f };

        /// <summary>What stump <paramref name="variant"/>'s mesh is built from, and what a test asks its rim of (<see cref="StumpMesh.Rim"/>).</summary>
        internal static StumpMesh.Shape StumpShape(ForestStumpConfig stumps, int variant) => new(stumps.Radius * STUMP_SHAPES[variant].X,
            stumps.Height * STUMP_SHAPES[variant].Y, STUMP_PHASES[variant], stumps.Foot);

        /// <summary>The three snags' proportions against <see cref="ForestDeadwoodConfig.Length"/> and <c>Radius</c> (X length, Y radius).</summary>
        public static readonly Vector2[] SNAG_SHAPES = { new(1f, 1f), new(1.3f, 1.1f), new(0.65f, 0.95f) };

        /// <summary>The two logs' proportions against <see cref="ForestDeadwoodConfig.Length"/> and <c>Radius</c> (X length, Y radius).</summary>
        public static readonly Vector2[] LOG_SHAPES = { new(1f, 1f), new(0.7f, 0.85f) };

        /// <summary>The three snags' structural rolls (<see cref="SnagMesh"/>'s seed), indexed as <see cref="SNAG_SHAPES"/>.</summary>
        public static readonly int[] SNAG_SEEDS = { 131, 137, 139 };

        /// <summary>The two logs' structural rolls (<see cref="DeadwoodMesh"/>'s seed), indexed as <see cref="LOG_SHAPES"/>.</summary>
        public static readonly int[] LOG_SEEDS = { 149, 151 };

        /// <summary>
        /// Where a wood of <paramref name="config"/> stands, planted on <paramref name="terrainHeight"/> with every kind
        /// split between as many variants as the renderer builds meshes for: the one planting call, so a planting made
        /// ahead of the renderer (the aurora's, which its snow is drifted round, #963) is the one the renderer draws. The logs
        /// are laid along the floor as its grid draws it (<see cref="ForestScatter.LayLogs"/>, #1439).
        /// </summary>
        /// <param name="drawnFloor">The floor as the scene's own grid draws it; null for the daytime forest's grid over
        /// <paramref name="terrainHeight"/>. The aurora's is its own (<see cref="AuroraBackdrop.Plant(int, AuroraSceneConfig)"/>, #1445).</param>
        public static ForestScatter Plant(int seed, ForestSceneConfig config, Func<float, float, float> terrainHeight,
            Func<float, float, float> drawnFloor = null)
        {
            drawnFloor ??= (x, z) => TerrainGridCache.DrawnHeight(terrainHeight, ForestBackdrop.FOREST_GRID_N, ForestBackdrop.FOREST_EXTENT, x, z);
            var planting = new ForestScatter(seed, config, CONIFER_VARIANTS.Length, BROADLEAF_VARIANTS, ROCK_SHAPES.Length, STUMP_SHAPES.Length,
                SNAG_SHAPES.Length, LOG_SHAPES.Length, terrainHeight);
            planting.LayLogs(v => DeadwoodMesh.Body(config.Logs.Length * LOG_SHAPES[v].X, config.Logs.Radius * LOG_SHAPES[v].Y, LOG_SEEDS[v]), drawnFloor);
            return planting;
        }

        //The material diffuse the scatter's meshes are built with, and it is 0.8 rather than white on
        //purpose: passing a diffuse tint makes the renderer reduce the material colour to its luminance and
        //multiply by 1.25, a boost calibrated for models whose brightest material is 0.8. On a white
        //material that lands the tint 1.25x brighter than it was authored — so the encoded colours below
        //would render half again as bright as the linear radiance the config documents. At 0.8 the
        //luminance and the boost cancel and the tint arrives exactly as passed.
        private static readonly Vector3 SCATTER_MATERIAL_DIFFUSE = Vector3.One * 0.8f;

        //Per-variant foliage tint multipliers, applied to the config's LINEAR colour before it is encoded
        //for the draw — a real stand is never one green, and two variants side by side should differ in
        //colour as well as in silhouette. Means sit near 1 so the config colour stays the authored average;
        //indexed by mesh variant, so they must be at least as long as the variant arrays — which is a
        //constructor-time check now (see Build), because a seventh spruce with no seventh tint used to throw
        //inside the draw and nothing said so.
        private static readonly Vector3[] CONIFER_TINTS =
        {
            new(1f, 1f, 1f),
            new(0.82f, 0.92f, 0.88f),   //darker, cooler — an older tree in shade
            new(1.14f, 1.06f, 0.92f),   //warmer — the sunlit edge of the stand
            new(0.9f, 1.02f, 1.08f),    //the blue-green a spruce reads as
            new(1.06f, 0.96f, 0.88f),
            new(0.78f, 0.9f, 0.95f)
        };

        /// <summary>How light a conifer variant's tint is (its luminance): what a far stand, which carries one figure a tree, tints
        /// a spruce of that variant by.</summary>
        internal static float ConiferTint(int variant) => Vector3.Dot(CONIFER_TINTS[variant], new Vector3(0.2126f, 0.7152f, 0.0722f));

        private static readonly Vector3[] BROADLEAF_TINTS =
        {
            new(1f, 1f, 1f),
            new(1.18f, 1.08f, 0.85f),   //yellow-green — a birch against the oaks
            new(0.84f, 0.94f, 0.9f),
            new(1.04f, 1.12f, 0.9f)
        };

        /// <summary>How light a broadleaf variant's tint is, as <see cref="ConiferTint"/> is a conifer's: the forest's far stand's (#1223).</summary>
        internal static float BroadleafLightness(int variant) => Vector3.Dot(BROADLEAF_TINTS[variant], new Vector3(0.2126f, 0.7152f, 0.0722f));

        /// <summary>A broadleaf variant's tint on the foliage's linear colour: what the forest's backdrop dresses that variant's
        /// leaves in on High and Ultra (#962), so they are its crown's shade on Low and Medium.</summary>
        internal static Vector3 BroadleafTint(int variant) => BROADLEAF_TINTS[variant];

        //World units one tile of each detail texture spans on the surface it dresses; DetailScale is the
        //reciprocal, as the island's STONE_SPAN and CONCRETE_SPAN are. A trunk gets the coarsest tiling of the
        //four, a canopy the finest — a leaf mass has more detail per unit than a bark flank does.
        private const float TRUNK_BARK_SPAN = 2.2f;
        private const float CROWN_FOLIAGE_SPAN = 1.6f;
        private const float ROCK_STONE_SPAN = 1.5f;
        private const float STUMP_BARK_SPAN = 1.8f;

        //The scatter's materials. A procedural mesh defaults to the white specular that suits vinyl and
        //glass, and on a dark crown that white highlight is what read as wet obsidian; foliage and bark are
        //matte and a weathered boulder nearly so. Zero cannot be passed for it — a zero specular in
        //BasicEffectParams means "no override" and falls back to the white default — so matte here is a dim
        //tinted specular at a modest power, never zero. The ambient keeps the scene's flat fill, which is why
        //it is the one thing the constructor is told about the scene.
        private static readonly Vector3 FOLIAGE_SPECULAR = new(0.05f, 0.06f, 0.05f);
        private const float FOLIAGE_SPECULAR_POWER = 10f;
        private static readonly Vector3 BARK_SPECULAR = new(0.07f, 0.06f, 0.05f);
        private const float BARK_SPECULAR_POWER = 12f;
        private static readonly Vector3 ROCK_SPECULAR = new(0.16f, 0.16f, 0.15f);
        private const float ROCK_SPECULAR_POWER = 24f;

        private readonly GraphicsDevice _device;
        private readonly Effect _instancingEffect;
        private readonly int _seed;

        //The bark and the foliage are always this component's own. The stone may be the caller's — see the
        //constructor's remarks and _ownsStoneTexture, which is the only thing Dispose consults.
        private readonly SurfaceTexture _barkTexture, _foliageTexture, _stoneTexture;
        private readonly bool _ownsStoneTexture;

        private readonly BasicEffectParams _foliageEffectParams, _barkEffectParams, _rockEffectParams;

        /// <summary>
        /// How far a pigment is carried towards the dome's hue by <see cref="ApplySkyTint"/>. A third: enough
        /// that a sunset warms the wood and a cold dome cools it unmistakably, and far enough short of 1 that
        /// a spruce is still recognisably a spruce rather than whatever colour the sky happens to be. It is
        /// the same figure and the same idea as <c>SkyLightRig.SKY_TINT_STRENGTH</c>, which lerps the key
        /// light half of the way to the horizon rather than all of it, and for the same reason.
        /// </summary>
        private const float SKY_TINT_STRENGTH = 0.34f;

        /// <summary>
        /// How dark the stem of High and Ultra's spruce crown (<see cref="TreeMesh.FineStem"/>, #960) is against the trunk's bark.
        /// The shader has no occlusion term a mesh could feed, so the stem inside the crown, shaded by every bough above it,
        /// takes it as pigment, as the interior round it does (<see cref="ForestTreeConfig.ConiferInteriorColor"/>); and neither
        /// takes snow, which the boughs over them catch.
        /// </summary>
        private const float SPRUCE_SHADE = 0.55f;

        /// <summary>
        /// How far from the arena's axis a spruce wears the finer of High and Ultra's two crowns (<see cref="TreeMesh.FineCrown"/>,
        /// #733); past it the lighter one (<see cref="TreeMesh.FineCrownFar"/>), unless it stands within <see cref="NEAR_LENS_RADIUS"/>
        /// of the lens (#1163, <see cref="NearCrownShare"/>). Every host keeps its play camera on or near the island, so there a
        /// tree out here is never large on the screen, and most of a wood of eight hundred stands out here. The broadleaves
        /// in leaf split by it alone (<see cref="ForestDressing"/>, a static planting).
        /// </summary>
        public const float FINE_NEAR_RADIUS = 110f;


        //Everything below is derived from the config, built by Build out of the constructor (so none of it can
        //be readonly) and released by DisposeBuilt. The mesh variants: a bark lathe under a lathed tiered cone
        //for a spruce or a lobed sphere for a broadleaf, plus a rock lathe and a stump lathe.
        private TreeMesh[] _coniferMeshes, _broadleafMeshes;
        private RockMesh[] _rockMeshes;
        private StumpMesh[] _stumpMeshes;

        //The dead wood (#462): standing snags and fallen logs, bark-dressed like the stumps. Built for every
        //planting: the daytime forest draws them here at Medium (#1439), its High and Ultra through ForestDressing in the same
        //shapes, and its Low none, whose buckets are empty (DrawScatter skips an empty one)
        private SnagMesh[] _snagMeshes;
        private DeadwoodMesh[] _logMeshes;

        //A trunk and a crown are two renderers because they are two materials — bark and foliage — and the
        //diffuse tint is a per-draw uniform, not per-instance. Every variant is its own instanced draw, which
        //is why these are arrays rather than single renderers.
        private InstancedModelRenderer[] _coniferTrunkRenderers, _coniferCrownRenderers;

        //High and Ultra's spruce crowns (#733): the boughs and the darker interior round them, drawn instead of the lathe
        //above off the same instances when the caller asks for the finer meshes (see Draw), and the bark stem they grow out
        //of, one for both details (#960)
        private InstancedModelRenderer[] _coniferFineCrownRenderers, _coniferFineShadeRenderers, _coniferFineSnowRenderers;
        private InstancedModelRenderer[] _coniferFineCrownFarRenderers, _coniferFineSnowFarRenderers, _coniferFineShadeFarRenderers;
        private InstancedModelRenderer[] _coniferFineStemRenderers;
        private InstancedModelRenderer[] _broadleafTrunkRenderers, _broadleafCrownRenderers;
        private InstancedModelRenderer[] _rockRenderers, _stumpRenderers;
        private InstancedModelRenderer[] _snagRenderers, _logRenderers;

        //The flat list of all seventy-two, in draw order. See Renderers.
        private InstancedModelRenderer[] _renderers;

        //One already-encoded sRGB tint per mesh variant per draw — the whole point of the cache. Eleven arrays
        //rather than a few colours and multiplier tables, so the draw is one uniform path with no branch and
        //no arithmetic in it (see EncodeTints, which holds the colour-space reasoning).
        private Vector3[] _coniferTrunkTints, _coniferCrownTints, _coniferShadeTints, _coniferShadeFarTints, _coniferSnowTints, _coniferStemTints;
        private Vector3[] _broadleafTrunkTints, _broadleafCrownTints;
        private Vector3[] _rockTints, _stumpTints;
        private Vector3[] _snagTints, _logTints;

        //The dome hue the tints above were last encoded against, so re-encoding is skipped on every frame the
        //dome has not moved — which is nearly all of them, since ApplySkyTint is called from the same
        //per-frame pass the overcast lerp drives. Starts white, which is "no shift" and matches a caller that
        //never calls it at all.
        private Vector3 _skyTint = Vector3.One;

        //The authored linear colours, kept because the encoded tints above can no longer be re-derived from
        //themselves: the sky shift is applied on the way in, so re-encoding needs the originals.
        private Vector3 _barkColorLinear, _coniferColorLinear, _foliageColorLinear, _rockColorLinear, _stumpColorLinear;
        private Vector3 _snagColorLinear, _logColorLinear;

        //Snow lying on the crowns (#647): its linear colour and how much of an up-facing skirt it covers, 0 none; and on
        //the tops of the boulders, the stumps and the dead wood (#963), in the same colour, 0 everywhere but the aurora
        private Vector3 _crownSnowLinear;
        private float _crownSnow;
        private float _rockSnow, _stumpSnow, _snagSnow, _logSnow;

        //The share of the crown snow High and Ultra's boughs take (ForestTreeConfig.BoughFrost)
        private float _boughFrost;

        //The inside of High and Ultra's two spruce crowns (ForestTreeConfig.ConiferInteriorColor)
        private Vector3 _interiorLinear, _interiorFarLinear;

        private ForestScatter _scatter;

        //Whether High and Ultra's wood is dressed by the backdrop: its broadleaves in leaf (#962), and everything bare (#1224)
        private readonly bool _woodDressed;

        /// <summary>
        /// Builds the whole wood here and now: both procedural textures, the twenty mesh variants, the seventy-two
        /// renderers with their per-material dressing, the encoded tints and the scatter itself. There is
        /// nothing runtime about any of it — the scatter is a fixed default forest, as the city is a fixed
        /// default city — so a caller with a static config builds it once at load and never touches it again.
        /// <para>
        /// <b>The caller must run its own sky lighting after this</b>: a fresh
        /// <see cref="InstancedModelRenderer"/> has never been told the dome's
        /// palette, so until the caller's pass reaches <see cref="Renderers"/> the whole wood is lit by a white
        /// sky through a rig that was never decoded into radiance.
        /// </para>
        /// </summary>
        /// <param name="device">Graphics device the meshes, textures and instance buffers live on.</param>
        /// <param name="instancingEffect">The shared instancing effect (<c>Shaders/InstancedModel.fx</c>),
        /// compiled by the caller's content pipeline and handed in. <b>Not disposed here</b> — see the class
        /// remarks on content. It is what makes the scatter take the dome's sky lighting, the clouds' shadows
        /// and the scene's point lights automatically, exactly as the island and the city do.</param>
        /// <param name="config">The forest scene's configuration — the proportions every mesh is built from,
        /// the counts and radii the scatter is planted by, and the linear colours the tints are encoded from.
        /// Read here only; the instance stays the caller's (it is the
        /// <see cref="SceneRenderer"/>'s in all three executables).</param>
        /// <param name="sceneAmbientIntensity">The caller's flat ambient fill for scene objects, and all the
        /// three matte <see cref="BasicEffectParams"/> need from the scene: their reason for existing is to
        /// carry a dim specular instead of the renderer's white default, and they must not otherwise light the
        /// wood differently from everything around it. All three executables pass 0.25.</param>
        /// <param name="stoneTexture">The caller's dressed-stone <see cref="SurfaceTexture"/>, which the
        /// boulders borrow — they are the island's cap dressing, only rougher. <b>A texture handed in here is
        /// never disposed by this component</b>; pass <c>null</c> (the normal case now that
        /// <see cref="ArenaIsland"/> keeps its own copy private) and one is built and owned internally.
        /// <see cref="SurfaceTexture.Stone"/> is deterministic at a fixed default seed, so an internal one is
        /// the very same 512² tile the island's is — one more copy in memory and not a pixel of
        /// difference.</param>
        /// <param name="seed">Scatter seed; the same seed always plants the same forest.</param>
        /// <param name="planting">A planting made ahead (<see cref="Plant"/>), drawn instead of one of this renderer's own:
        /// the aurora's (<c>SceneRenderer.AuroraPlanting</c>), which the backdrop drifts its snow round (#963), and the
        /// daytime forest's (<c>SceneRenderer.ForestPlanting</c>), which the backdrop dresses (#962). Null plants
        /// <paramref name="config"/> on <c>TerrainMirror.Forest</c> with <paramref name="seed"/>.</param>
        /// <param name="woodDressed">Whether High and Ultra's broadleaves and bare wood are someone else's to draw: the daytime
        /// forest's backdrop draws them through the plant material (<see cref="ForestDressing"/>: the broadleaves in leaf, #962, and the
        /// spruces' stems, the boulders, the stumps, the snags and the logs, seated in the floor, #1224), and this then draws and
        /// casts the spruces' crowns alone where <c>fineMeshes</c> is set. False draws everything here at every tier, as the aurora's
        /// wood is.</param>
        public ForestScatterRenderer(GraphicsDevice device, Effect instancingEffect, ForestSceneConfig config,
            float sceneAmbientIntensity, SurfaceTexture stoneTexture = null, int seed = DEFAULT_SEED, ForestScatter planting = null,
            bool woodDressed = false)
        {
            _device = device;
            _instancingEffect = instancingEffect;
            _seed = seed;
            _scatter = planting;
            _woodDressed = woodDressed;

            //The detail texture is what selects the triplanar technique — without one the renderer falls
            //through to plain and every relief and cavity setting below is silently dead, as the island's own
            //comment warns. All of these are generated rather than loaded, which is a fix rather than a
            //flourish: the marble photograph this world used to project covers only the left half of its
            //canvas and the rest is black, so a triplanar projection multiplied roughly half of any surface by
            //zero at any detail scale. These tile exactly.
            _barkTexture = SurfaceTexture.Bark(device);
            _foliageTexture = SurfaceTexture.Foliage(device);

            _ownsStoneTexture = stoneTexture == null;
            _stoneTexture = stoneTexture ?? SurfaceTexture.Stone(device);

            _foliageEffectParams = new BasicEffectParams(Vector3.One * sceneAmbientIntensity,
                FOLIAGE_SPECULAR, FOLIAGE_SPECULAR_POWER, Vector3.Zero);
            _barkEffectParams = new BasicEffectParams(Vector3.One * sceneAmbientIntensity,
                BARK_SPECULAR, BARK_SPECULAR_POWER, Vector3.Zero);
            _rockEffectParams = new BasicEffectParams(Vector3.One * sceneAmbientIntensity,
                ROCK_SPECULAR, ROCK_SPECULAR_POWER, Vector3.Zero);

            Build(config);
        }

        /// <summary>
        /// Every renderer the scatter draws through — each kind at each of its mesh variants, in draw order.
        /// One place, so the caller's sky-lighting enrolment and this component's own disposal cannot fall out
        /// of step with the variant lists. This is the only reason the renderers are exposed at all; nothing
        /// else needs them.
        /// <para>
        /// The array itself, not a read-only view, and that is measured rather than careless — the precedent
        /// is <c>BallRenderSet.Renderers</c>, whose doc records the same incident: the Testbed refills its
        /// enrolment list <i>every frame</i> (the overcast lerp re-applies the rig), and <c>foreach</c> over an
        /// array allocates no enumerator while <c>foreach</c> over an <c>IReadOnlyList</c> boxes one per call.
        /// BestPractices.md §3 is the rule.
        /// </para>
        /// </summary>
        public InstancedModelRenderer[] Renderers => _renderers;

        /// <summary>
        /// Where everything stands — the planting the renderers draw — for a host laying a camera path through
        /// the wood (the aurora's chapter intro threads its spruces, #531). Read-only by construction: the
        /// arrays are the instance buffers' own sources, and a caller that wrote into them would move a tree
        /// the buffer has already been filled from.
        /// </summary>
        public ForestScatter Scatter => _scatter;

        /// <summary>The conifer mesh variants, indexed as <see cref="ForestScatter.Conifers"/>' buckets are — how
        /// wide and tall each variant is, which the instance matrix alone does not say (#559).</summary>
        public IReadOnlyList<TreeMesh> ConiferMeshes => _coniferMeshes;

        /// <summary>The broadleaf mesh variants, indexed as <see cref="ForestScatter.Broadleaves"/>' buckets are.</summary>
        public IReadOnlyList<TreeMesh> BroadleafMeshes => _broadleafMeshes;

        /// <summary>
        /// The instanced draws, in order: conifer trunks, conifer crowns, broadleaf trunks, broadleaf
        /// crowns, boulders, stumps, snags, logs — one draw per kind per mesh variant, and per material within a tree. On
        /// High and Ultra a conifer's crown is seven draws instead of one (#733): the near and the far boughs, their snow, the
        /// two interiors, drawn after the boughs that hide most of them, and the bark stem they all grow out of (#960). Each is drawn
        /// once more, through the dithered programs, where a tree is between two details (#1282, <see cref="ForestPasses"/>). A
        /// species' trunk and crown read that variant's own scatter of world matrices (the crown mesh is built
        /// sitting on its trunk's top, so one position places both) and are two draws because their tints
        /// differ — bark and foliage — and the diffuse tint is a per-draw uniform.
        /// <para>
        /// <b>Touches no GPU state, on purpose</b>, and needs none of its own: every mesh here is a closed
        /// solid wound clockwise seen from outside (the convention in CLAUDE.md) — High and Ultra's boughs are open only
        /// at their roots, which stand inside the stem — so the scene's ordinary
        /// back-face culling is exactly right and drawing it that way is what would <i>show</i> a winding
        /// mistake rather than hide one. What it assumes on entry is the opaque scene state the callers already
        /// set before their backdrop: the HDR scene target bound, <see cref="BlendState.AlphaBlend"/>,
        /// <see cref="DepthStencilState.Default"/> (depth test <b>and</b> write — the trees are opaque solids
        /// and must occlude each other) and <see cref="RasterizerState.CullCounterClockwise"/>, with this
        /// frame's cloud uniforms, sun and scene point lights already on the shared effect. It leaves all of it
        /// exactly as it found it.
        /// </para>
        /// <para>
        /// <b>Where in the frame is the caller's</b>: after the forest terrain the scatter stands on — with
        /// depth, or the trees draw through it — and before the island. And so is the scene gate: this draws
        /// the wood whenever it is called, so the caller keeps its <c>if (scene == SceneKind.Forest)</c>.
        /// </para>
        /// <para>
        /// <b>Only what the lens can see is drawn</b> (#1099): every instance is tested against the camera's frustum by its
        /// variant's bounds and the rest are not sent, which no pixel can tell (the wood is planted all round the clearing and
        /// a host's lens looks across a part of it), and the spruces and broadleaves are drawn nearest the lens first
        /// (<see cref="ForestPasses.CameraPass"/>).
        /// </para>
        /// <para>
        /// <b>A spruce's detail follows its distance from the lens, frame by frame</b> (#1163): on High and Ultra the near crown
        /// within <see cref="NEAR_LENS_RADIUS"/> of it (and within <see cref="FINE_NEAR_RADIUS"/> of the arena), the far crown past
        /// <see cref="FAR_LENS_RADIUS"/>, both in complementary dithers between them (#1282, <see cref="NearCrownShare"/>), and
        /// where the planting carries a far stand (<see cref="ForestScatter.Stand"/>, the aurora's) its spires within
        /// <see cref="StandSpruces.SwapRadius"/> of the lens are drawn here as spruces, the backdrop leaving them out.
        /// </para>
        /// <para>
        /// Allocation-free: plain indexed loops into arrays made at build, and the tints were encoded at build time. An
        /// iterator or a zip over the renderer and instance arrays would allocate one enumerator per kind per frame.
        /// </para>
        /// </summary>
        /// <param name="camera">This frame's camera, for the view and projection each draw needs, the frustum the wood is
        /// culled by and the lens the near crowns and the far stand's spruces stand round (<see cref="ForestPasses.CameraPass"/>).</param>
        /// <param name="fineMeshes">Whether the spruces wear High and Ultra's crown (#733, <see cref="TreeMesh.FineCrown"/>
        /// over <see cref="TreeMesh.FineShade"/> round <see cref="TreeMesh.FineStem"/>, and <see cref="TreeMesh.FineSnow"/>
        /// where the config lays snow on the crowns) or Low and Medium's lathe: the caller's <c>SceneRenderer.FineMeshes</c>,
        /// read per draw, so a tier change rebuilds nothing.</param>
        /// <param name="deadWood">Whether the snags and the logs stand at this tier (#1439): the caller's
        /// <c>SceneRenderer.ForestDeadWood</c>.</param>
        public void Draw(ICamera camera, bool fineMeshes, bool deadWood)
        {
            _passes.CameraPass(camera.View * camera.Projection, camera.Position, fineMeshes, deadWood);

            bool dressed = fineMeshes && _woodDressed;
            if ((Layers & ForestLayer.Spruces) != 0)
            {
                if (!dressed) DrawCulled(camera, _coniferTrunkRenderers, _passes.Conifers, _barkEffectParams, _coniferTrunkTints);
                if (fineMeshes)
                {
                    //The boughs before the interior they hide, so the depth test turns most of its pixels away unshaded
                    DrawNeedleCrowns(camera);
                    DrawCulled(camera, _coniferFineCrownFarRenderers, _passes.FarConifers, _foliageEffectParams, _coniferCrownTints);
                    DrawCrossing(camera, _coniferFineCrownFarRenderers, _passes.FarFading, _foliageEffectParams, _coniferCrownTints);
                    if (_crownSnow > 0f)
                    {
                        DrawCulled(camera, _coniferFineSnowRenderers, _passes.NearConifers, _foliageEffectParams, _coniferSnowTints);
                        DrawCrossing(camera, _coniferFineSnowRenderers, _passes.NearFading, _foliageEffectParams, _coniferSnowTints);
                        DrawCulled(camera, _coniferFineSnowFarRenderers, _passes.FarConifers, _foliageEffectParams, _coniferSnowTints);
                        DrawCrossing(camera, _coniferFineSnowFarRenderers, _passes.FarFading, _foliageEffectParams, _coniferSnowTints);
                    }
                    DrawCulled(camera, _coniferFineShadeRenderers, _passes.NearConifers, _foliageEffectParams, _coniferShadeTints);
                    DrawCrossing(camera, _coniferFineShadeRenderers, _passes.NearFading, _foliageEffectParams, _coniferShadeTints);
                    DrawCulled(camera, _coniferFineShadeFarRenderers, _passes.FarConifers, _foliageEffectParams, _coniferShadeFarTints);
                    DrawCrossing(camera, _coniferFineShadeFarRenderers, _passes.FarFading, _foliageEffectParams, _coniferShadeFarTints);
                    if (!dressed) DrawCulled(camera, _coniferFineStemRenderers, _passes.Conifers, _barkEffectParams, _coniferStemTints);

                    //The wood of the stand's spruces arriving over their spires: a spruce between its two crowns has its whole one
                    DrawCrossing(camera, _coniferTrunkRenderers, _passes.FadingTrunks, _barkEffectParams, _coniferTrunkTints);
                    DrawCrossing(camera, _coniferFineStemRenderers, _passes.FadingTrunks, _barkEffectParams, _coniferStemTints);
                }
                else DrawCulled(camera, _coniferCrownRenderers, _passes.Conifers, _foliageEffectParams, _coniferCrownTints);
            }
            if (!dressed)
            {
                DrawCulled(camera, _broadleafTrunkRenderers, _passes.Broadleaves, _barkEffectParams, _broadleafTrunkTints);
                DrawCulled(camera, _broadleafCrownRenderers, _passes.Broadleaves, _foliageEffectParams, _broadleafCrownTints);
            }
            if (!dressed && (Layers & ForestLayer.Deadwood) != 0)
            {
                DrawCulled(camera, _rockRenderers, _passes.Rocks, _rockEffectParams, _rockTints);
                DrawCulled(camera, _stumpRenderers, _passes.Stumps, _barkEffectParams, _stumpTints);
                DrawCulled(camera, _snagRenderers, _passes.Snags, _barkEffectParams, _snagTints);
                DrawCulled(camera, _logRenderers, _passes.Logs, _barkEffectParams, _logTints);
            }
        }

        /// <summary>
        /// The layers drawn and cast (#1099, #1122): a measurement dial (<see cref="SceneRenderer.ForestLayers"/>, the Testbed's
        /// <c>forest=</c>, which hands this renderer the same value), <see cref="ForestLayer.All"/> for every other caller.
        /// <see cref="ForestLayer.Spruces"/> is the spruces whole, <see cref="ForestLayer.Needles"/> the needles on the near
        /// crowns (off draws those crowns through the far crowns' plain program), <see cref="ForestLayer.Deadwood"/> the
        /// boulders, stumps, snags and logs, and <see cref="ForestLayer.WoodShadow"/> everything this casts into the sun's map.
        /// Read per draw, so nothing carries across a switch.
        /// </summary>
        public ForestLayer Layers { get; set; } = ForestLayer.All;

        /// <summary>
        /// How near the lens (horizontally) a spruce wears the near crown whole on High and Ultra, wherever the lens is and
        /// frame by frame (#1163), as well as within <see cref="FINE_NEAR_RADIUS"/> of the arena: a chapter intro's lens flies
        /// 100 to 200 units out, where every tree past the arena's reach would wear the far crown beside the lens. From here to
        /// <see cref="FAR_LENS_RADIUS"/> it crosses to the far crown. The play camera stands within about 50 of the axis and
        /// looks in, so every tree it sees even that far off is inside the arena's reach already, and a gun walked round the
        /// island crosses no crown it can see.
        /// </summary>
        public const float NEAR_LENS_RADIUS = 90f;

        /// <summary>
        /// Where a spruce outside the arena's reach wears the far crown whole (#1282): between this and
        /// <see cref="NEAR_LENS_RADIUS"/> it is drawn in both, each cut by the complement of the other's dither. The aurora's
        /// intro flies some 20 units a second, so a tree ahead of the lens takes more than a second over it.
        /// </summary>
        public const float FAR_LENS_RADIUS = 115f;

        /// <summary>Whether a spruce standing at <paramref name="at"/> is within <see cref="FINE_NEAR_RADIUS"/> of the arena's
        /// axis, where it wears High and Ultra's near crown from every lens and in every pass.</summary>
        /// <remarks>Every spruce under <see cref="RenderDetail.Maximum"/> (the trailer, #1178), so every one wears the near
        /// crown in both passes and none changes as a lens flies past.</remarks>
        internal static bool InArenaReach(Vector3 at) =>
            RenderDetail.Maximum || at.X * at.X + at.Z * at.Z < FINE_NEAR_RADIUS * FINE_NEAR_RADIUS;

        /// <summary>
        /// How much of High and Ultra's near crown a spruce standing at <paramref name="at"/> wears from <paramref name="lens"/>,
        /// in every pass and seen or not: 1, whole, within <see cref="FINE_NEAR_RADIUS"/> of the arena's axis, where every host
        /// keeps its play camera, and within <see cref="NEAR_LENS_RADIUS"/> of the lens (#1163); 0, the far crown whole, past
        /// <see cref="FAR_LENS_RADIUS"/> of it; and between the two, the share of its pixels the dither gives the near crown
        /// (#1282). It moves with the lens and never jumps.
        /// </summary>
        internal static float NearCrownShare(Vector3 at, Vector3 lens)
        {
            if (InArenaReach(at)) return 1f;
            float dx = at.X - lens.X, dz = at.Z - lens.Z, distance2 = dx * dx + dz * dz;
            if (distance2 <= NEAR_LENS_RADIUS * NEAR_LENS_RADIUS) return 1f;
            if (distance2 >= FAR_LENS_RADIUS * FAR_LENS_RADIUS) return 0f;
            return (FAR_LENS_RADIUS - MathF.Sqrt(distance2)) / (FAR_LENS_RADIUS - NEAR_LENS_RADIUS);
        }

        /// <summary>
        /// The same eight kinds drawn again from the sun, into the shadow map <c>SceneRenderer.DrawShadowMaps</c>
        /// has bound (#471): depth only, no material and no light, through
        /// <see cref="InstancedModelRenderer.DrawDepth(Matrix, ModelInstance[], int)"/> and <c>InstancedModel.fx</c>'s <c>InstancedDepth</c>
        /// technique. The densest scatter in the project is the one whose shadow matters most — a wood where
        /// every trunk stands on evenly lit floor is what #469 was opened about, in another scene.
        /// <para>
        /// <b>Trunks and crowns are one draw each here, not two.</b> The drawn pass splits them because their
        /// TINTS differ (bark against foliage, a per-draw uniform); a depth pass has no tint, so the crown's
        /// and the trunk's meshes are simply two more sets of geometry over the same instances. It stays eight
        /// calls per variant rather than sixteen for that reason.
        /// </para>
        /// <para>
        /// <b>The caller states everything</b>: the map bound, cleared, opaque, depth-default and
        /// <see cref="RasterizerState.CullNone"/> — see <c>DrawShadowMaps</c>. Like <see cref="Draw"/> this
        /// touches no state of its own, allocates nothing, and leaves the renderers on their main technique
        /// (<c>DrawDepth</c> restores it). And like it, the scene gate is the caller's: this casts the wood
        /// whenever it is called.
        /// </para>
        /// </summary>
        /// <param name="shadowViewProjection">World → the map's clip space, from
        /// <c>SunShadowMap.ViewProjection</c>.</param>
        /// <param name="fineMeshes">Which spruce crown casts: the one <see cref="Draw"/> draws, or the lathe's skirts would
        /// shade the boughs inside them (#733).</param>
        /// <param name="camera">This frame's camera, which <see cref="Draw"/> is about to be called with: a tree casts the crown
        /// its distance from this lens gives it, as it is drawn (<see cref="ForestPasses.SunPass"/>).</param>
        /// <param name="deadWood">Whether the snags and the logs are cast: what <see cref="Draw"/> is told.</param>
        public void DrawShadow(Matrix shadowViewProjection, bool fineMeshes, bool deadWood, ICamera camera)
        {
            if ((Layers & ForestLayer.WoodShadow) == 0) return;

            //The map's own box is the frustum (#1099): a tree whose bounds miss it writes no texel, however near the lens. The
            //sun at the forest's 11 degrees throws a crown's shadow a hundred units, so the box is the test, never the lens's.
            //Unsorted, in the planting's order: the map is depth alone, with no shading for the nearest-first order to save. And
            //without the far stand's spruces (#1163), which cast nothing, as the spires they stand in for never did
            _passes.SunPass(shadowViewProjection, camera.Position, fineMeshes, deadWood);

            bool dressed = fineMeshes && _woodDressed;
            if ((Layers & ForestLayer.Spruces) != 0)
            {
                if (!dressed) CastCulled(shadowViewProjection, _coniferTrunkRenderers, _passes.Conifers);
                if (fineMeshes)
                {
                    CastNearCrowns(shadowViewProjection, _passes.NearConifers);
                    CastFarCrowns(shadowViewProjection, _passes.FarConifers);
                    if (!dressed) CastCulled(shadowViewProjection, _coniferFineStemRenderers, _passes.Conifers);

                    //The trees between their two crowns cast both, each thinned by the other's complement, as they are drawn:
                    //the caster cuts every instance by its Dissolve (InstancedModel/Depth.fxh)
                    CastNearCrowns(shadowViewProjection, _passes.NearFading);
                    CastFarCrowns(shadowViewProjection, _passes.FarFading);
                }
                else CastCulled(shadowViewProjection, _coniferCrownRenderers, _passes.Conifers);
            }
            if (!dressed)
            {
                CastCulled(shadowViewProjection, _broadleafTrunkRenderers, _passes.Broadleaves);
                CastCulled(shadowViewProjection, _broadleafCrownRenderers, _passes.Broadleaves);
            }
            if (!dressed && (Layers & ForestLayer.Deadwood) != 0)
            {
                CastCulled(shadowViewProjection, _rockRenderers, _passes.Rocks);
                CastCulled(shadowViewProjection, _stumpRenderers, _passes.Stumps);
                CastCulled(shadowViewProjection, _snagRenderers, _passes.Snags);
                CastCulled(shadowViewProjection, _logRenderers, _passes.Logs);
            }
        }

        /// <summary>
        /// Everything this component made: the twenty mesh variants, all seventy-two renderers (each holding a
        /// native instance buffer), the bark and foliage textures — and the stone texture only if it built
        /// that one itself. A stone texture handed to the constructor belongs to the caller and is left
        /// alone; the Game's used to be the island's own, disposed with the island's block, and disposing a
        /// borrowed texture from here would have pulled the platform's dressing out from under it.
        /// <para>
        /// The instancing effect is the caller's content manager's and is left alone as well.
        /// </para>
        /// </summary>
        public void Dispose()
        {
            DisposeBuilt();

            _barkTexture?.Dispose();
            _foliageTexture?.Dispose();

            if (_ownsStoneTexture) _stoneTexture?.Dispose();
        }

        //Everything the config decides, built in one place — the constructor's whole job beyond keeping what
        //it was handed.
        private void Build(ForestSceneConfig config)
        {
            ForestTreeConfig trees = config.Trees;

            //Each kind at several sets of proportions and its own structural roll — the reasoning is in the
            //class remarks, and it is the whole reason a grove does not read as one tree stamped out fifty
            //times. The spruces' table (CONIFER_VARIANTS) names what each variant is FOR: the silhouettes have to
            //differ, not merely the sizes, and a set of variants that all read as the same tree is a set that has drifted.
            _coniferMeshes = new TreeMesh[CONIFER_VARIANTS.Length];
            for (int v = 0; v < CONIFER_VARIANTS.Length; v++)
            {
                SpruceVariant variant = CONIFER_VARIANTS[v];
                _coniferMeshes[v] = NewConifer(trees, variant.Width, variant.Height, variant.Seed, variant.Stand ? trees.ConiferStandTrunk : 1f);
            }

            _broadleafMeshes = Array.ConvertAll(BROADLEAF_SHAPES, variant => NewBroadleaf(trees, variant));

            _rockMeshes = new RockMesh[ROCK_SHAPES.Length];
            for (int v = 0; v < _rockMeshes.Length; v++)
                _rockMeshes[v] = new RockMesh(_device, config.Rocks.Radius * ROCK_SHAPES[v].X, config.Rocks.Height * ROCK_SHAPES[v].Y,
                    irregularityPhase: ROCK_PHASES[v]);

            _stumpMeshes = new StumpMesh[STUMP_SHAPES.Length];
            for (int v = 0; v < _stumpMeshes.Length; v++) _stumpMeshes[v] = new StumpMesh(_device, StumpShape(config.Stumps, v));

            //Three snags and two logs: a snag is one bent trunk and its stubs, and it is the stubs' layout and
            //the lean the scatter gives it that tell one from another, so fewer variants than the spruces need.
            ForestDeadwoodConfig snags = config.Snags, logs = config.Logs;
            _snagMeshes = new[]
            {
                new SnagMesh(_device, snags.Length * SNAG_SHAPES[0].X, snags.Radius * SNAG_SHAPES[0].Y, SNAG_SEEDS[0]),
                new SnagMesh(_device, snags.Length * SNAG_SHAPES[1].X, snags.Radius * SNAG_SHAPES[1].Y, SNAG_SEEDS[1]),   //a tall one, broken high
                new SnagMesh(_device, snags.Length * SNAG_SHAPES[2].X, snags.Radius * SNAG_SHAPES[2].Y, SNAG_SEEDS[2])  //broken low - most of it gone
            };

            _logMeshes = new[]
            {
                new DeadwoodMesh(_device, logs.Length * LOG_SHAPES[0].X, logs.Radius * LOG_SHAPES[0].Y, seed: LOG_SEEDS[0]),
                new DeadwoodMesh(_device, logs.Length * LOG_SHAPES[1].X, logs.Radius * LOG_SHAPES[1].Y, seed: LOG_SEEDS[1])
            };

            //The tint tables are indexed by mesh variant, so a variant past the end of its table throws inside
            //the draw — where the forest is only ever on screen in one scene, so it would be a crash nobody met
            //until they picked the forest. It was an unchecked coupling between two lists in one file for as
            //long as the piece existed; a seventh spruce is exactly the change that would trip it, and this is
            //where that now fails at once and says what to add.
            if (CONIFER_TINTS.Length < _coniferMeshes.Length || BROADLEAF_TINTS.Length < _broadleafMeshes.Length)
            {
                throw new InvalidOperationException(
                    $"Forest scatter tint tables are shorter than their mesh-variant arrays: " +
                    $"{CONIFER_TINTS.Length} conifer tints for {_coniferMeshes.Length} conifer meshes, " +
                    $"{BROADLEAF_TINTS.Length} broadleaf tints for {_broadleafMeshes.Length} broadleaf meshes. " +
                    $"Every variant needs a tint multiplier of its own.");
            }

            _coniferTrunkRenderers = Array.ConvertAll(_coniferMeshes, m => NewTrunkRenderer(m.Trunk));
            _coniferCrownRenderers = Array.ConvertAll(_coniferMeshes, m => NewCrownRenderer(m.Crown));
            _coniferFineCrownRenderers = Array.ConvertAll(_coniferMeshes, m => NewBoughRenderer(m.FineCrown));
            _coniferFineShadeRenderers = Array.ConvertAll(_coniferMeshes, m => NewCrownRenderer(m.FineShade));
            _coniferFineSnowRenderers = Array.ConvertAll(_coniferMeshes, m => NewSnowRenderer(m.FineSnow));
            _coniferFineCrownFarRenderers = Array.ConvertAll(_coniferMeshes, m => NewBoughRenderer(m.FineCrownFar, needles: false));
            _coniferFineSnowFarRenderers = Array.ConvertAll(_coniferMeshes, m => NewSnowRenderer(m.FineSnowFar));
            _coniferFineShadeFarRenderers = Array.ConvertAll(_coniferMeshes, m => NewCrownRenderer(m.FineShadeFar));
            _coniferFineStemRenderers = Array.ConvertAll(_coniferMeshes, m => NewTrunkRenderer(m.FineStem));
            _broadleafTrunkRenderers = Array.ConvertAll(_broadleafMeshes, m => NewTrunkRenderer(m.Trunk));
            _broadleafCrownRenderers = Array.ConvertAll(_broadleafMeshes, m => NewCrownRenderer(m.Crown));
            _rockRenderers = Array.ConvertAll(_rockMeshes, m => NewRockRenderer(m));
            _stumpRenderers = Array.ConvertAll(_stumpMeshes, m => NewStumpRenderer(m));
            _snagRenderers = Array.ConvertAll(_snagMeshes, m => NewStumpRenderer(m));
            _logRenderers = Array.ConvertAll(_logMeshes, m => NewStumpRenderer(m));

            //The one flat list, in draw order (see Renderers). Built from the eight arrays rather than filled
            //alongside them, so a kind added later joins the sky lighting and the disposal by being added here
            //once instead of in three places.
            _renderers = new InstancedModelRenderer[
                _coniferTrunkRenderers.Length + _coniferCrownRenderers.Length +
                _coniferFineCrownRenderers.Length + _coniferFineShadeRenderers.Length + _coniferFineSnowRenderers.Length +
                _coniferFineCrownFarRenderers.Length + _coniferFineSnowFarRenderers.Length + _coniferFineShadeFarRenderers.Length +
                _coniferFineStemRenderers.Length +
                _broadleafTrunkRenderers.Length + _broadleafCrownRenderers.Length +
                _rockRenderers.Length + _stumpRenderers.Length + _snagRenderers.Length + _logRenderers.Length];

            int next = 0;
            next = CopyInto(_coniferTrunkRenderers, next);
            next = CopyInto(_coniferCrownRenderers, next);
            next = CopyInto(_coniferFineCrownRenderers, next);
            next = CopyInto(_coniferFineShadeRenderers, next);
            next = CopyInto(_coniferFineSnowRenderers, next);
            next = CopyInto(_coniferFineCrownFarRenderers, next);
            next = CopyInto(_coniferFineSnowFarRenderers, next);
            next = CopyInto(_coniferFineShadeFarRenderers, next);
            next = CopyInto(_coniferFineStemRenderers, next);
            next = CopyInto(_broadleafTrunkRenderers, next);
            next = CopyInto(_broadleafCrownRenderers, next);
            next = CopyInto(_rockRenderers, next);
            next = CopyInto(_stumpRenderers, next);
            next = CopyInto(_snagRenderers, next);
            CopyInto(_logRenderers, next);

            //The trunks of both species share the bark colour; the stumps have a lighter wood of their own,
            //being mostly the pale sawn face. Only the two canopies take per-variant multipliers.
            _barkColorLinear = trees.TrunkColor.ToVector3();
            _coniferColorLinear = trees.ConiferColor.ToVector3();
            _foliageColorLinear = trees.FoliageColor.ToVector3();
            _rockColorLinear = config.Rocks.Color.ToVector3();
            _stumpColorLinear = config.Stumps.Color.ToVector3();
            _snagColorLinear = snags.Color.ToVector3();
            _logColorLinear = logs.Color.ToVector3();
            _crownSnowLinear = trees.CrownSnowColor.ToVector3();
            _crownSnow = trees.CrownSnow;
            _boughFrost = trees.BoughFrost;
            _interiorLinear = trees.ConiferInteriorColor.ToVector3();
            _interiorFarLinear = trees.ConiferInteriorFarColor.ToVector3();
            _rockSnow = config.Rocks.TopSnow;
            _stumpSnow = config.Stumps.TopSnow;
            _snagSnow = snags.TopSnow;
            _logSnow = logs.TopSnow;

            EncodeAllTints();

            //Planted on the forest floor the terrain shader draws: TerrainMirror.Forest mirrors Forest.fx's
            //height field on the CPU, so a tree's base sits on the ground the player sees. The scatter is told
            //how many variants each kind has so it can hand back one instance array per variant — the renderer
            //draws a contiguous prefix of what it is given, so the split has to happen at plant time rather
            //than at the draw.
            _scatter ??= Plant(_seed, config, (x, z) => TerrainMirror.Forest(x, z, config));

            //Each pass draws only what meets its frustum (#1099), each kind culled by one sphere round every mesh a variant can
            //be drawn or cast with
            _passes = new ForestPasses(_scatter,
                BoundsOf(_coniferMeshes, m => new[]
                    { m.Trunk, m.Crown, m.FineCrown, m.FineCrownFar, m.FineShade, m.FineShadeFar, m.FineSnow, m.FineSnowFar, m.FineStem }),
                BoundsOf(_broadleafMeshes, m => new[] { m.Trunk, m.Crown }),
                BoundsOf(_rockMeshes, m => new IProceduralMesh[] { m }),
                BoundsOf(_stumpMeshes, m => new IProceduralMesh[] { m }),
                BoundsOf(_snagMeshes, m => new IProceduralMesh[] { m }),
                BoundsOf(_logMeshes, m => new IProceduralMesh[] { m }));
        }

        /// <summary>Each variant's instances into those standing within <paramref name="radius"/> of the arena's axis and the
        /// rest, in their order: the static split the broadleaves in leaf are drawn by (<see cref="ForestDressing"/>, near the
        /// arena the grown wood and the twigs). The spruces' crowns split per pass instead (<see cref="NearCrownShare"/>).</summary>
        internal static void SplitByDistance(ModelInstance[][] variants, float radius, out ModelInstance[][] near,
            out ModelInstance[][] far)
        {
            near = new ModelInstance[variants.Length][];
            far = new ModelInstance[variants.Length][];
            for (int v = 0; v < variants.Length; v++)
            {
                var inside = new List<ModelInstance>();
                var outside = new List<ModelInstance>();
                foreach (ModelInstance instance in variants[v])
                {
                    Vector3 at = instance.World.Translation;
                    (at.X * at.X + at.Z * at.Z < radius * radius ? inside : outside).Add(instance);
                }
                near[v] = inside.ToArray();
                far[v] = outside.ToArray();
            }
        }

        private int CopyInto(InstancedModelRenderer[] source, int at)
        {
            Array.Copy(source, 0, _renderers, at, source.Length);
            return at + source.Length;
        }

        /// <summary>
        /// One already-encoded sRGB tint per mesh variant, so the draw carries no arithmetic at all.
        /// <para>
        /// The config colours are linear radiance, like every scene config's — but they ride the same
        /// material-diffuse uniform the balls' sRGB tints do, which the shader decodes from sRGB at the tap.
        /// Handing the linear values over raw is what turned the first forest's crowns near-black: decoded as
        /// if they were display values, a 0.16 became a 0.02. So each is encoded once, here — and
        /// <b>after</b> the per-variant multiplier, which has to work on the linear value, because scaling an
        /// encoded sRGB number is not a scale of the light it stands for.
        /// </para>
        /// </summary>
        /// <param name="linearColor">The config's colour for this kind, in linear radiance.</param>
        /// <param name="variants">How many mesh variants the kind has.</param>
        /// <param name="variantTints">Per-variant multipliers on the linear colour, or null for a kind whose
        /// variants all take the config colour as it stands (the bark and the stone).</param>
        /// <param name="tints">The table, written in place once it exists: <see cref="ApplySkyTint"/> re-encodes it on
        /// every move of the sky's tint, so a fresh table each time was garbage on every move.</param>
        private void EncodeTints(Vector3 linearColor, int variants, Vector3[] variantTints, ref Vector3[] tints)
        {
            if (tints == null || tints.Length != variants) tints = new Vector3[variants];

            for (int variant = 0; variant < variants; variant++)
            {
                Vector3 linear = variantTints == null ? linearColor : linearColor * variantTints[variant];
                tints[variant] = ColorSpace.LinearToSrgb(ShiftTowardsSky(linear));
            }
        }

        /// <summary>
        /// Moves a pigment part of the way towards the dome's own hue, <b>at its own brightness</b>.
        /// <para>
        /// <b>Why a colour needs shifting at all when the lighting already carries the dome.</b> It does carry
        /// it — the rig tints the key light and the hemisphere ambient, and the wood is enrolled for both in
        /// all three executables. The trouble is the pigment: the authored foliage
        /// (<see cref="ForestTreeConfig.FoliageColor"/>) is a green whose blue channel is near zero and whose red
        /// is a fraction of its green, so a coloured light has little to multiply there and the crowns stay the
        /// same green under every sky while the ground around them turns with the dome (#108). Proved, when the
        /// foliage was a purer green still, by making the pigment neutral grey for one
        /// run: the very same trees then took a sunset dome fully, salmon-pink, with not a line of the
        /// lighting path changed. A saturated pigment not taking a coloured light is correct physics — it is
        /// simply not the picture this scene wants, so the pigment is what has to move.
        /// </para>
        /// <para>
        /// Brightness is preserved deliberately: the shift rescales the dome's tint to the pigment's own
        /// luminance before blending, so a dark dome cannot darken the wood and a bright one cannot light it.
        /// What changes is hue alone, which is what "takes the scene's mood" means and all it should mean.
        /// </para>
        /// </summary>
        private Vector3 ShiftTowardsSky(Vector3 linear)
        {
            float tintLuminance = ColorSpace.Luminance(_skyTint);
            if (tintLuminance <= 1e-4f) return linear;

            Vector3 domeHued = _skyTint * (ColorSpace.Luminance(linear) / tintLuminance);

            return Vector3.Lerp(linear, domeHued, SKY_TINT_STRENGTH);
        }

        //Re-encodes every tint table from the authored linear colours, in place: twelve small arrays, fifty-four entries
        //between them, run at build and whenever the sky's tint moves, so nothing here may allocate once the tables
        //exist.
        private void EncodeAllTints()
        {
            //The trunks of both species share the bark colour; the stumps have a lighter wood of their own,
            //being mostly the pale sawn face. Only the two canopies take per-variant multipliers.
            EncodeTints(_barkColorLinear, _coniferMeshes.Length, null, ref _coniferTrunkTints);
            EncodeTints(_coniferColorLinear, _coniferMeshes.Length, CONIFER_TINTS, ref _coniferCrownTints);
            EncodeTints(_interiorLinear, _coniferMeshes.Length, CONIFER_TINTS, ref _coniferShadeTints);
            EncodeTints(_interiorFarLinear, _coniferMeshes.Length, CONIFER_TINTS, ref _coniferShadeFarTints);
            //High and Ultra's stem (#960) is the bark under every bough above it, shaded as the interior round it is
            EncodeTints(_barkColorLinear * SPRUCE_SHADE, _coniferMeshes.Length, null, ref _coniferStemTints);
            //The boughs' lumps of snow are the snow's own colour, unshifted: what the lathe's dust term arrives at too
            _coniferSnowTints ??= new Vector3[_coniferMeshes.Length];
            Array.Fill(_coniferSnowTints, ColorSpace.LinearToSrgb(_crownSnowLinear));
            EncodeTints(_barkColorLinear, _broadleafMeshes.Length, null, ref _broadleafTrunkTints);
            EncodeTints(_foliageColorLinear, _broadleafMeshes.Length, BROADLEAF_TINTS, ref _broadleafCrownTints);
            EncodeTints(_rockColorLinear, _rockMeshes.Length, null, ref _rockTints);
            EncodeTints(_stumpColorLinear, _stumpMeshes.Length, null, ref _stumpTints);
            EncodeTints(_snagColorLinear, _snagMeshes.Length, null, ref _snagTints);
            EncodeTints(_logColorLinear, _logMeshes.Length, null, ref _logTints);

            LaySnow(_coniferCrownRenderers, _coniferCrownTints, _crownSnow);
            LaySnow(_coniferFineCrownRenderers, _coniferCrownTints, _crownSnow * _boughFrost);
            LaySnow(_coniferFineCrownFarRenderers, _coniferCrownTints, _crownSnow * _boughFrost);
            LaySnow(_broadleafCrownRenderers, _broadleafCrownTints, _crownSnow);
            LaySnow(_rockRenderers, _rockTints, _rockSnow);
            LaySnow(_stumpRenderers, _stumpTints, _stumpSnow);
            LaySnow(_snagRenderers, _snagTints, _snagSnow);
            LaySnow(_logRenderers, _logTints, _logSnow);
        }

        /// <summary>
        /// Snow lying on the crowns (#647), through the triplanar path's own settled-dust term (#535) rather than a new
        /// one: the dust is already a modulation of the albedo on the up-facing faces by the geometric normal, and the
        /// modulation that turns a crown's needles into the snow's colour is the ratio of the two — per variant, since
        /// each variant's pigment is its own, and re-worked whenever the pigments are (the sky's shift moves them). No
        /// shader change, so the island and every other triplanar surface keep their registers and their cost. On a
        /// spruce the up-facing faces are the whorls' drooping tops, so the snow lies along each skirt and the tucks
        /// under them stay dark — the references' snow-laden branches.
        /// <para>
        /// High and Ultra's boughs take only <see cref="ForestTreeConfig.BoughFrost"/> of it (#733): their tops are flat plates, and the
        /// term's <c>up²</c> falloff is too soft to leave anything of a flat plate's needles, so at the lathe's strength a
        /// whole wood of boughs came out snow-pale and lost the near-black spruces #462 put on the snow. Their snow lies in
        /// lumps of geometry instead (<see cref="TreeMesh.FineSnow"/>), over a frost.
        /// </para>
        /// <para>
        /// The boulders, the stumps and the dead wood take it too where the config lays any (<c>TopSnow</c>, #963): the
        /// aurora's logs lie under a cap of snow and its stones are snow-covered humps. 0 on every other wood.
        /// </para>
        /// </summary>
        private void LaySnow(InstancedModelRenderer[] renderers, Vector3[] srgbTints, float strength)
        {
            if (renderers == null) return;

            for (int variant = 0; variant < renderers.Length; variant++)
            {
                if (strength <= 0f)
                {
                    renderers[variant].TopDustStrength = 0f;
                    continue;
                }

                Vector3 pigment = ColorSpace.SrgbToLinear(srgbTints[variant]);
                renderers[variant].TopDustTint = _crownSnowLinear / Vector3.Max(pigment, new Vector3(1e-4f));
                renderers[variant].TopDustStrength = strength;
            }
        }

        /// <summary>
        /// Tells the wood which sky it is standing under, so its pigments can take that sky's hue — see
        /// <see cref="ShiftTowardsSky"/> for why the lighting alone cannot do it. Call it from the same place
        /// the sky light rig is applied; the executables all have one.
        /// </summary>
        /// <param name="domeTint">
        /// The dome's tint, in linear radiance — <c>SkyLightRig.KeyTint</c> is what every caller passes, so the
        /// wood shifts by the very tint the sun over it is taking. White means no shift.
        /// </param>
        /// <remarks>
        /// Guarded on the value, because this is called from a per-frame pass (the overcast lerp re-applies the
        /// rig every frame) and re-encoding forty-two tints every frame for a dome that has not moved is
        /// exactly the kind of per-frame arithmetic the tint cache exists to avoid.
        /// </remarks>
        public void ApplySkyTint(Vector3 domeTint)
        {
            if (domeTint == _skyTint) return;

            //Stored before the guard below rather than after it, so a tint that arrives while there is nothing
            //to encode is remembered rather than dropped — the next Build reads it and the wood comes up
            //already under the right sky. Nothing calls it that early today (Build runs in the constructor);
            //this is the ordering that stays correct if something ever does.
            _skyTint = domeTint;

            if (_coniferMeshes != null) EncodeAllTints();
        }

        //What each pass draws (#1099): of every kind the instances its frustum meets, the spruces split by their distance from
        //the lens (#1163) with the far stand's spruces the lens is within the swap of among them, in arrays made at build
        private ForestPasses _passes;

        /// <summary>Whether a mesh whose bounds at scale 1 are <paramref name="local"/>, placed by <paramref name="world"/> (a
        /// scale, a rotation and a translation), can put anything inside <paramref name="frustum"/>. The scale is one for every axis
        /// but on a boulder grown taller where it stands (<see cref="GroundSettling.SeatStone"/>), whose own Y is the longer: the
        /// sphere takes the larger of the two.</summary>
        internal static bool Meets(BoundingFrustum frustum, BoundingSphere local, in Matrix world)
        {
            float scale = MathF.Sqrt(MathF.Max(world.M11 * world.M11 + world.M12 * world.M12 + world.M13 * world.M13,
                world.M21 * world.M21 + world.M22 * world.M22 + world.M23 * world.M23));
            var sphere = new BoundingSphere(Vector3.Transform(local.Center, world), local.Radius * scale);
            return frustum.Contains(sphere) != ContainmentType.Disjoint;
        }

        //One sphere round every mesh a variant can be drawn or cast with
        private static BoundingSphere[] BoundsOf<T>(T[] variants, Func<T, IProceduralMesh[]> meshes)
        {
            var bounds = new BoundingSphere[variants.Length];
            for (int v = 0; v < variants.Length; v++)
            {
                BoundingSphere? all = null;
                foreach (IProceduralMesh mesh in meshes(variants[v]))
                    if (mesh != null) all = all is BoundingSphere so ? BoundingSphere.CreateMerged(so, mesh.BoundingSphere) : mesh.BoundingSphere;
                bounds[v] = all ?? new BoundingSphere(Vector3.Zero, 0f);
            }
            return bounds;
        }

        //One instanced draw per mesh variant of this pass's instances of a kind, each with that variant's own already-encoded
        //tint. A plain indexed loop rather than a zip over the arrays: it runs every frame the forest is on screen, and an
        //iterator would allocate one enumerator per kind per frame.
        private static void DrawCulled(ICamera camera, InstancedModelRenderer[] renderers, ForestPasses.Culled set, BasicEffectParams effectParams,
            Vector3[] srgbTints)
        {
            for (int variant = 0; variant < renderers.Length; variant++)
            {
                int count = set.Counts[variant];
                if (count == 0) continue;
                renderers[variant].Draw(camera, set.Items[variant], count, effectParams, srgbTints[variant]);
            }
        }

        //DrawCulled for the trees in a crossing (#1282): the same draws through the dithered program, each instance cut by its share
        private static void DrawCrossing(ICamera camera, InstancedModelRenderer[] renderers, ForestPasses.Culled set, BasicEffectParams effectParams,
            Vector3[] srgbTints)
        {
            foreach (InstancedModelRenderer renderer in renderers) renderer.CrossFade = true;
            DrawCulled(camera, renderers, set, effectParams, srgbTints);
            foreach (InstancedModelRenderer renderer in renderers) renderer.CrossFade = false;
        }

        //The near crowns in needle (#751): their depth first, the comb cut and no colour written, then shaded on exactly that depth
        //with an equal test, so the shading needs no clip and every visible pixel of plate over plate is shaded once (see
        //InstancedModel/Needles.fxh: the clip alone was 1.0 ms of the near crowns' 1.09 at the close camera). The states are put
        //back as they were found. The crowns arriving over the far ones (#1282) go through both passes with the rest: the depth
        //pass cuts them by their share as it cuts the comb. With the needles dialled off (Layers) the near crowns are drawn through
        //the plain program the far crowns are, in one pass.
        private void DrawNeedleCrowns(ICamera camera)
        {
            if ((Layers & ForestLayer.Needles) == 0)
            {
                foreach (InstancedModelRenderer renderer in _coniferFineCrownRenderers) renderer.NeedleSurface = false;
                DrawCulled(camera, _coniferFineCrownRenderers, _passes.NearConifers, _foliageEffectParams, _coniferCrownTints);
                DrawCrossing(camera, _coniferFineCrownRenderers, _passes.NearFading, _foliageEffectParams, _coniferCrownTints);
                foreach (InstancedModelRenderer renderer in _coniferFineCrownRenderers) renderer.NeedleSurface = true;
                return;
            }

            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;

            _device.BlendState = NO_COLOR;
            foreach (InstancedModelRenderer renderer in _coniferFineCrownRenderers) renderer.NeedleDepthOnly = true;
            DrawCulled(camera, _coniferFineCrownRenderers, _passes.NearConifers, _foliageEffectParams, _coniferCrownTints);
            DrawCulled(camera, _coniferFineCrownRenderers, _passes.NearFading, _foliageEffectParams, _coniferCrownTints);
            foreach (InstancedModelRenderer renderer in _coniferFineCrownRenderers) renderer.NeedleDepthOnly = false;

            _device.BlendState = blend;
            _device.DepthStencilState = DEPTH_EQUAL;
            DrawCulled(camera, _coniferFineCrownRenderers, _passes.NearConifers, _foliageEffectParams, _coniferCrownTints);
            DrawCulled(camera, _coniferFineCrownRenderers, _passes.NearFading, _foliageEffectParams, _coniferCrownTints);
            _device.DepthStencilState = depth;
        }

        private static readonly BlendState NO_COLOR = new() { ColorWriteChannels = ColorWriteChannels.None };
        private static readonly DepthStencilState DEPTH_EQUAL = new()
        {
            DepthBufferEnable = true,
            DepthBufferWriteEnable = false,
            DepthBufferFunction = CompareFunction.Equal,
        };

        //DrawCulled's depth twin (#471): the same per-variant loop with no material to push. A second small
        //method rather than a flag on DrawCulled, because the two share only the loop - the drawn one needs a
        //camera and a tint, this one needs neither and cannot be given them.
        private static void CastCulled(Matrix shadowViewProjection, InstancedModelRenderer[] renderers, ForestPasses.Culled set)
        {
            for (int variant = 0; variant < renderers.Length; variant++)
            {
                int count = set.Counts[variant];
                if (count == 0) continue;
                renderers[variant].DrawDepth(shadowViewProjection, set.Items[variant], count);
            }
        }

        //The near crowns of one set into the map: the interior, the boughs and, where the config lays any, the snow on them
        private void CastNearCrowns(Matrix shadowViewProjection, ForestPasses.Culled set)
        {
            CastCulled(shadowViewProjection, _coniferFineShadeRenderers, set);
            CastCulled(shadowViewProjection, _coniferFineCrownRenderers, set);
            if (_crownSnow > 0f) CastCulled(shadowViewProjection, _coniferFineSnowRenderers, set);
        }

        //And the far ones
        private void CastFarCrowns(Matrix shadowViewProjection, ForestPasses.Culled set)
        {
            CastCulled(shadowViewProjection, _coniferFineShadeFarRenderers, set);
            CastCulled(shadowViewProjection, _coniferFineCrownFarRenderers, set);
            if (_crownSnow > 0f) CastCulled(shadowViewProjection, _coniferFineSnowFarRenderers, set);
        }

        //A species at one set of proportions and one structural roll. The two factors scale the crown's width
        //and its height against the config's authored figures; the trunk follows the crown's height, so a
        //taller tree is not a taller crown on the same stump of a trunk. `trunk` lengthens the bare stem under the
        //crown on its own (#647): the stand's crowded stems have shed their lower branches, the edge's have not.
        //The same figures are the plan the backdrop builds a spruce's stem by (PlanOf)
        private TreeMesh NewConifer(ForestTreeConfig cfg, float width, float height, int seed, float trunk = 1f) =>
            new(_device, TreeSpecies.Conifer,
                trunkBaseRadius: cfg.TrunkBaseRadius * width, trunkTopRadius: cfg.TrunkTopRadius * width,
                trunkHeight: cfg.ConiferTrunkHeight * height * trunk,
                crownRadius: cfg.ConiferCrownRadius * width, crownHeight: cfg.ConiferCrownHeight * height,
                seed: seed, coniferTiers: cfg.ConiferTiers, coniferTierSpread: cfg.ConiferTierSpread,
                coniferRaggedness: cfg.ConiferRaggedness);

        //A broadleaf grown to its variant's figures (BroadleafFigures, the one copy the backdrop grows the same tree in leaf from)
        private TreeMesh NewBroadleaf(ForestTreeConfig cfg, BroadleafVariant variant)
        {
            (float trunkRadius, float trunkHeight, float crownRadius, float crownHeight) = BroadleafFigures(cfg, variant);
            return new(_device, TreeSpecies.Broadleaf,
                trunkBaseRadius: trunkRadius, trunkTopRadius: cfg.TrunkTopRadius * variant.Width,
                trunkHeight: trunkHeight, crownRadius: crownRadius, crownHeight: crownHeight, seed: variant.Seed);
        }

        //A trunk: bark projected triplanar (a trunk is a static vertical cylinder, so a world-fixed projection
        //stays put), with the grain the bark texture's vertical streaks carry, and a coarse relief so the bark
        //catches the light unevenly. The bark texture is the grain — which is why the sawn-timber surface style
        //this once declined to declare was no loss when #151 deleted it along with the rest of the castle's
        //construction patterns. One per species — the two trunks are different meshes under the same dressing.
        private InstancedModelRenderer NewTrunkRenderer(IProceduralMesh mesh) =>
            new(_device, mesh, SCATTER_MATERIAL_DIFFUSE, _instancingEffect)
            {
                DetailTexture = _barkTexture.Texture,
                DetailScale = 1f / TRUNK_BARK_SPAN,
                DetailBoost = 1f / _barkTexture.LinearMean,
                DetailStrength = 0.55f,
                SurfaceReliefFrequency = 9f,
                SurfaceReliefStrength = 0.01f,
                CavityStrength = 0.5f,
                SpecularAmbientStrength = 0.08f
            };

        //A canopy: foliage projected triplanar over the crown, lighter relief than the bark (a leaf mass is
        //softer than a trunk) and only a whisper of sky reflection — a canopy scatters what hits it, it does
        //not mirror the dome.
        private InstancedModelRenderer NewCrownRenderer(IProceduralMesh mesh) =>
            new(_device, mesh, SCATTER_MATERIAL_DIFFUSE, _instancingEffect)
            {
                DetailTexture = _foliageTexture.Texture,
                DetailScale = 1f / CROWN_FOLIAGE_SPAN,
                DetailBoost = 1f / _foliageTexture.LinearMean,
                DetailStrength = 0.5f,
                SurfaceReliefFrequency = 6f,
                SurfaceReliefStrength = 0.006f,
                CavityStrength = 0.4f,
                SpecularAmbientStrength = 0.06f
            };

        //High and Ultra's spruce boughs (#733): the canopy's dressing with a needle-scale grain. A bough is a few broad flat
        //faces, and at the canopy's relief (a swing a unit and a half long, a whisper deep) they read as smooth green leaves;
        //a relief a quarter of a unit long and deep enough to tilt the normal, with the cavity term darkening its pits, breaks
        //each face into the bristle of the references' needles. The relief is band-limited, so it fades out on a far tree
        //instead of shimmering. And over it, on the near crowns, the branchlets and their needles drawn on the plates (#751,
        //NeedleSurface). Not on the far crowns: past FINE_NEAR_RADIUS a branchlet band is two pixels or less at 3840 x 1600 and
        //the footprint fade has all but drawn the plate already, yet every pixel still paid for the technique (+0.76 ms at
        //the play camera with them, docs/scenes/aurora.md)
        private InstancedModelRenderer NewBoughRenderer(IProceduralMesh mesh, bool needles = true) =>
            new(_device, mesh, SCATTER_MATERIAL_DIFFUSE, _instancingEffect)
            {
                NeedleSurface = needles,
                DetailTexture = _foliageTexture.Texture,
                DetailScale = 1f / CROWN_FOLIAGE_SPAN,
                DetailBoost = 1f / _foliageTexture.LinearMean,
                DetailStrength = 0.5f,
                SurfaceReliefFrequency = 24f,
                SurfaceReliefStrength = 0.012f,
                CavityStrength = 0.6f,
                SpecularAmbientStrength = 0.06f
            };

        //The snow lying in lumps on High and Ultra's spruce boughs (#733): the canopy's dressing, smoothed — packed snow
        //keeps only a hint of the texture's mottle and almost none of its relief. The texture stays because it is what
        //selects the triplanar technique the rest of the wood is lit through.
        private InstancedModelRenderer NewSnowRenderer(IProceduralMesh mesh) =>
            new(_device, mesh, SCATTER_MATERIAL_DIFFUSE, _instancingEffect)
            {
                DetailTexture = _foliageTexture.Texture,
                DetailScale = 1f / CROWN_FOLIAGE_SPAN,
                DetailBoost = 1f / _foliageTexture.LinearMean,
                DetailStrength = 0.15f,
                SurfaceReliefFrequency = 6f,
                SurfaceReliefStrength = 0.002f,
                CavityStrength = 0.2f,
                SpecularAmbientStrength = 0.1f
            };

        //The rocks: the same dressed-stone setup the island's cap uses (the stone texture, the same relief and
        //cavity), only rougher — a forest boulder is weathered, not dressed.
        private InstancedModelRenderer NewRockRenderer(IProceduralMesh mesh) =>
            new(_device, mesh, SCATTER_MATERIAL_DIFFUSE, _instancingEffect)
            {
                DetailTexture = _stoneTexture.Texture,
                DetailScale = 1f / ROCK_STONE_SPAN,
                DetailBoost = 1f / _stoneTexture.LinearMean,
                DetailStrength = 0.6f,
                SurfaceReliefFrequency = 8f,
                SurfaceReliefStrength = 0.012f,
                CavityStrength = 0.7f,
                SpecularAmbientStrength = 0.12f
            };

        //The stumps: bark, like the trunks, but flatter — a cut surface has no relief to speak of beyond the
        //grain, and the heartwood inset the mesh carves reads off the cavity term.
        private InstancedModelRenderer NewStumpRenderer(IProceduralMesh mesh) =>
            new(_device, mesh, SCATTER_MATERIAL_DIFFUSE, _instancingEffect)
            {
                DetailTexture = _barkTexture.Texture,
                DetailScale = 1f / STUMP_BARK_SPAN,
                DetailBoost = 1f / _barkTexture.LinearMean,
                DetailStrength = 0.5f,
                SurfaceReliefFrequency = 7f,
                SurfaceReliefStrength = 0.008f,
                CavityStrength = 0.6f,
                SpecularAmbientStrength = 0.08f
            };

        //Everything Build made, and nothing else — what Dispose releases. The renderers go
        //through the one flat list the sky lighting walks, so a variant added later cannot be lit and then
        //leaked. Not the textures and not the effect-params: neither depends on the config.
        private void DisposeBuilt()
        {
            if (_renderers != null)
                foreach (InstancedModelRenderer renderer in _renderers) renderer?.Dispose();

            if (_coniferMeshes != null) foreach (TreeMesh mesh in _coniferMeshes) mesh?.Dispose();
            if (_broadleafMeshes != null) foreach (TreeMesh mesh in _broadleafMeshes) mesh?.Dispose();
            if (_rockMeshes != null) foreach (RockMesh mesh in _rockMeshes) mesh?.Dispose();
            if (_stumpMeshes != null) foreach (StumpMesh mesh in _stumpMeshes) mesh?.Dispose();
            if (_snagMeshes != null) foreach (SnagMesh mesh in _snagMeshes) mesh?.Dispose();
            if (_logMeshes != null) foreach (DeadwoodMesh mesh in _logMeshes) mesh?.Dispose();
        }
    }
}
