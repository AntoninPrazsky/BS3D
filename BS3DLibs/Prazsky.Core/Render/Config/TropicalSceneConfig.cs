using System.Text.Json.Serialization;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Configuration of the tropical island beach (#244): a ring of white-gold sand around the arena palm
    /// trees stand on, mossy rocks strung along the waterline, and beyond it a calm turquoise lagoon that
    /// the green, palm-lined shore of the island itself closes — the arena stands in the middle of a
    /// tropical island's lagoon rather than on an open sea.
    /// <para>
    /// Every colour is <b>linear radiance</b>, like every other scene config's, and the dials are grouped
    /// as named nested objects — see <see cref="OutbackSceneConfig"/> for where that shape came from and
    /// why it stays.
    /// </para>
    /// </summary>
    public sealed class TropicalSceneConfig : SceneConfig
    {
        [JsonIgnore]
        public override SceneKind Kind => SceneKind.Tropical;

        /// <summary>
        /// The beach is a postcard by design (#244 chose its dome for the brightest blue in the set), and a postcard's sky is a few cumulus over turquoise water - closing it over would take away the thing the scene was built for.
        /// </summary>
        public TropicalSceneConfig()
        {
            Weather = WeatherPreset.Scattered;

            //The sun's cast shadows (#471), at the savanna's own figures — 0.9 is a shadow that is dark without
            //reading as a hole, and 260 units at 2048 is 0.13 units a texel. The one scene besides the savanna
            //whose own planting casts: palm shadows on sand are the beach, and 110 palms standing in flat light
            //were what the scene was missing.
            Shadows = new ShadowConfig(strength: 0.9f);
        }

        /// <summary>The land: the beach's profile from the island's foot, down through the waterline, out
        /// to the lagoon bed and up into the green shore ridge that closes the horizon.</summary>
        public TropicalTerrainConfig Terrain { get; set; } = new();

        /// <summary>
        /// The lagoon. Drawn by the very machinery the open sea is (<c>Sea.fx</c> unchanged) but pushed
        /// these values instead of the sea's — calmer swell, turquoise water — so the two scenes cannot
        /// drift apart in how water is drawn, only in what it is.
        /// </summary>
        public TropicalWaterConfig Water { get; set; } = new();

        /// <summary>The palms scattered over the dry sand, swaying on the wind.</summary>
        public PalmConfig Palms { get; set; } = new();

        /// <summary>The rocks strung along the waterline, green-capped with moss.</summary>
        public TropicalRockConfig Rocks { get; set; } = new();

        /// <summary>The jungle on the far shore (#1218), High and Ultra.</summary>
        public TropicalFarStandConfig FarStand { get; set; } = new();

        /// <summary>What lies and grows on the sand besides the palms and the rocks (#445).</summary>
        public TropicalDressingConfig Dressing { get; set; } = new();

        /// <summary>
        /// The shared flock of birds circling over the lagoon — the same buffer the savanna, the desert
        /// and the outback draw from, so this count only ever raises the size the four of them share.
        /// </summary>
        public BirdsConfig Birds { get; set; } = new();
    }

    /// <summary>
    /// The land, as one radial profile keyed on the distance to the waterline rather than the distance to
    /// the island: flat dry sand at the island's foot, a slope down through the waterline (which is where
    /// the profile crosses <see cref="TropicalWaterConfig.LevelY"/> by construction), the lagoon bed
    /// hidden under opaque water, and the far shore's hills rising out of the water all around — with one
    /// channel through it where the open sea reaches the horizon, so the lagoon is an island's lagoon
    /// and not a crater lake's.
    /// <para>
    /// The waterline itself is a mean radius wobbled by a few sine octaves of <i>bearing</i>, so the
    /// coast breaks into bays and headlands instead of reading as a circle. The whole height field is
    /// built from sines and hermite ramps only (no gradient noise), because
    /// <c>TerrainMirror.Tropical</c> mirrors it on the CPU to plant the palms and the rocks
    /// on the ground the shader draws — the same contract <c>TerrainMirror.Savanna</c> holds.
    /// </para>
    /// </summary>
    public sealed class TropicalTerrainConfig
    {
        /// <summary>Mean level of the flat dry sand at the island's foot — the same level the savanna's
        /// grass, the desert's sand and the outback's plain sit at.</summary>
        public float LevelY { get; set; } = -13.5f;

        /// <summary>A soft undulation of the dry sand, so the beach is not a snooker table. Kept small
        /// enough that no dip reaches the water level inland — a dry hollow below the waterline with no
        /// water standing in it reads as a mistake the moment the eye finds it.</summary>
        public float ClearingRelief { get; set; } = 0.9f;

        /// <summary>
        /// Mean radius of the waterline around the origin. The sand is flat and dry inside roughly this
        /// radius less <see cref="BeachRise"/>, and slopes under the water at it.
        /// <para>
        /// <b>Moving this is NOT how the lagoon gets into the play frame, and #268 established that the
        /// expensive way — by trying it.</b> The island's stone cap stands 5 units over the beach, and the
        /// play camera looks out across that cap: its far rim cuts the sight line, and everything at the
        /// sand's own level behind it is hidden out to a very large radius. Proved rather than modelled —
        /// the identical play-camera frame drawn with <c>arena=none</c> shows the lagoon plainly, and with
        /// the island drawn shows none of it. Then tested: brought in to 66 (with the palm ring following
        /// it), the water was <i>still</i> not in frame, because a nearer waterline is a nearer thing to
        /// hide. Tested again on a small map, in case the stand-off was the variable: also no water.
        /// </para>
        /// <para>
        /// What follows from that is worth more than the number: <b>from the play camera the only things
        /// visible past the island are things that STAND UP</b> — the palms, the far ridge, the sky. A flat
        /// beach and a flat lagoon are equally invisible whatever their radii, so the lagoon is a feature of
        /// the raised vantages (the front end's orbit, the drop cinematic, the editor) and the far ridge is
        /// what the play camera actually gets. That is where #268's effort went instead, and #1218's: hills of jungle
        /// with a shape of their own (<see cref="HillHeight"/>, <see cref="TropicalFarStandConfig"/>).
        /// </para>
        /// </summary>
        public float ShoreRadius { get; set; } = 100f;

        /// <summary>How far the waterline wiggles around its mean, as sine octaves of bearing. What
        /// turns the circular cut into bays and headlands; 0 is a perfectly circular beach.</summary>
        public float CoastNoise { get; set; } = 9f;

        /// <summary>How far inland of the waterline the sand is still flat before it begins to slope —
        /// the top of the beach. The visible dry band is this wide plus the wiggle.</summary>
        public float BeachRise { get; set; } = 14f;

        /// <summary>How far past the waterline the sand keeps sloping down to the lagoon bed. Hidden
        /// under the opaque water past the first unit or two; what it really sets is how gently the
        /// waves' foam can lap onto the shore.</summary>
        public float BeachRun { get; set; } = 22f;

        /// <summary>The lagoon bed's level, well under the water and invisible — the water is drawn
        /// opaque. Only its rise into the far shore is ever seen.</summary>
        public float SeabedY { get; set; } = -19.5f;

        /// <summary>Mean radius at which the far shore begins to rise out of the water all around.</summary>
        public float RingRadius { get; set; } = 300f;

        /// <summary>How far the far shore's own coastline wiggles around its mean.</summary>
        public float RingNoise { get; set; } = 36f;

        /// <summary>Over how far the far shore rises from the bed to its front range's crest.</summary>
        public float RingWidth { get; set; } = 95f;

        /// <summary>How high the front range's highest summits stand above the bed (#1218; 28 until then, one swell three degrees
        /// high at the play lens). What decides whether the scene has a skyline at all from that low lens, the Moon's
        /// highland-belt lesson. Its saddles are half as high, and a gully takes half of either.</summary>
        public float HillHeight { get; set; } = 62f;

        /// <summary>How high the range behind it stands above the bed, seen over the front one's saddles.</summary>
        public float BackHeight { get; set; } = 92f;

        /// <summary>The bearing (radians) of the one channel cut through the far ridge, where the open
        /// sea reaches the horizon. Without it the ring closes and the lagoon reads as a crater lake.</summary>
        public float ChannelBearing { get; set; } = 2.4f;

        /// <summary>How wide the channel is, as the cosine exponent that carves it. Higher is narrower.</summary>
        public float ChannelSharpness { get; set; } = 10f;

        /// <summary>Dry sun-bleached sand (linear), the beach's dominant colour.</summary>
        public Rgb SandColor { get; set; } = new(0.42f, 0.37f, 0.29f);

        /// <summary>Paler sand in patches — shell and coral debris the surf leaves in bands.</summary>
        public Rgb SandColorPale { get; set; } = new(0.52f, 0.48f, 0.40f);

        /// <summary>The far ridge's jungle green (linear).</summary>
        public Rgb VegetationColor { get; set; } = new(0.042f, 0.092f, 0.026f);

        /// <summary>A drier, yellower green the ridge's canopy mottles towards.</summary>
        public Rgb VegetationDry { get; set; } = new(0.098f, 0.122f, 0.034f);

        /// <summary>How much the wind combs the ridge's canopy in travelling bands — the savanna's grass
        /// trick, at a distance only the far shore can be seen from.</summary>
        public float CanopyWindStrength { get; set; } = 0.10f;

        /// <summary>A fine ripple relief on the near sand (world units) — what the surf leaves behind.</summary>
        public float SandRelief { get; set; } = 0.045f;

        /// <summary>How much of the sky's hemisphere light fills the flats.</summary>
        public float AmbientStrength { get; set; } = 0.68f;

        /// <summary>The wind, a direction in the XZ plane. It combs the canopy and rides the waves; the
        /// palms' sway is aligned with it in <see cref="PalmConfig"/>.</summary>
        public Vec2 Wind { get; set; } = new(0.9f, 0.44f);

        /// <summary>World distance over which the land melts into the skyline. Kept inside the
        /// terrain grid's half-extent (500), which was what hid the mesh's edge until #551. The land past the grid is the far
        /// ring now, and this is also where its last fade to the drawn sky begins (FarField.fxh).</summary>
        public float HorizonHazeDistance { get; set; } = 480f;

        /// <summary>The air's length: the distance over which a surface gives up 1 - 1/e of its own light to the air in front of
        /// it (#1218). Long, for a clear day at sea: the front range keeps five sixths of its green and the one behind it three
        /// quarters.</summary>
        public float AirDistance { get; set; } = 2200f;
    }

    /// <summary>
    /// The jungle on the lagoon's far shore on High and Ultra (#1218, <see cref="TropicalFarStand"/>): broadleaves over the front
    /// range's near flank, palms on its beach.
    /// </summary>
    public sealed class TropicalFarStandConfig
    {
        /// <summary>Where it ends, from the arena's axis: past the front range's crest and inside the land's grid
        /// (500 from the lens), whose triangles the trees stand on.</summary>
        public float OuterRadius { get; set; } = 430f;

        /// <summary>The grid a tree is jittered in, world units: a crown is wider, so they close over one another.</summary>
        public float Spacing { get; set; } = 5.6f;

        /// <summary>How high over the water the palms begin, and the jungle's edge, where they end.</summary>
        public float PalmFoot { get; set; } = 0.7f;
        public float JungleFoot { get; set; } = 3.4f;

        /// <summary>The share of the beach's cells a palm stands in; the rest are low scrub from <see cref="ScrubFoot"/> up.</summary>
        public float PalmShare { get; set; } = 0.6f;
        public float ScrubFoot { get; set; } = 1.5f;

        /// <summary>How tall the trees are that stand over the rest, and their share.</summary>
        public float Emergent { get; set; } = 11f;
        public float EmergentShare { get; set; } = 0.05f;

        /// <summary>The broadleaves' leaves (linear), half of them each: a deep green and an olive, the two the ridge's own crowns
        /// run between (<see cref="TropicalTerrainConfig.VegetationColor"/>, <see cref="TropicalTerrainConfig.VegetationDry"/>).</summary>
        public Rgb JungleColor { get; set; } = new(0.044f, 0.088f, 0.024f);
        public Rgb JungleOlive { get; set; } = new(0.084f, 0.110f, 0.028f);

        /// <summary>The palms' fronds, yellower and lighter than the jungle behind them.</summary>
        public Rgb PalmColor { get; set; } = new(0.130f, 0.165f, 0.040f);

        /// <summary>Their trunks.</summary>
        public Rgb BarkColor { get; set; } = new(0.17f, 0.14f, 0.11f);

        /// <summary>How much lighter than the rest the young growth on some clumps is.</summary>
        public float TipLight { get; set; } = 0.5f;

        /// <summary>The planting's seed.</summary>
        public int Seed { get; set; } = 121;
    }

    /// <summary>
    /// The lagoon's water. These mirror <see cref="SeaSceneConfig"/>'s water dials one for one (minus
    /// the spray, which a calm lagoon does not carry) because <c>DrawTropicalWater</c> pushes them into
    /// the very same <c>Sea.fx</c> the open sea draws with — the whole set every frame, so switching
    /// between the two scenes on a keypress (which applies no config) can never leave one scene drawing
    /// the other's water.
    /// </summary>
    public sealed class TropicalWaterConfig
    {
        /// <summary>Mean water level (world Y). Sits under the flat sand's level and over the bed's, so
        /// the beach profile crosses it on the slope by construction.</summary>
        public float LevelY { get; set; } = -15.5f;

        /// <summary>Deep-lagoon water colour (linear reflectance, multiplied by skylight in the shader).</summary>
        public Rgb WaterDeep { get; set; } = new(0.030f, 0.140f, 0.160f);

        /// <summary>The turquoise the lagoon takes — its signature colour.</summary>
        public Rgb WaterShallow { get; set; } = new(0.160f, 0.520f, 0.500f);

        /// <summary>
        /// How much of the body is <see cref="WaterShallow"/> regardless of which way the surface faces.
        /// <para>
        /// <b>This is why the lagoon was grey (#268), and the number above was never the fault.</b>
        /// <c>Sea.fx</c>'s own rule gives the pale colour only to the up-facing faces of the swell and caps
        /// it at half, then biases a calm patch darker still — which is right for water with nothing under
        /// it and wrong for a lagoon, so the basin was drawn mostly in <see cref="WaterDeep"/>, a dark navy.
        /// Measured across the water band: (140, 146, 133), blue below red, against a turquoise that was
        /// sitting in the config the whole time. A lagoon's bed is a few units down across the whole basin,
        /// so it is the shallow colour wherever you look at it. The open sea keeps this at 0 and its water
        /// is bit-for-bit unchanged.
        /// </para>
        /// </summary>
        public float ShallowBias { get; set; } = 0.78f;

        /// <summary>
        /// How fast the lagoon's water hides the sand under it, per world unit of depth (#968): at the waterline the water is
        /// clear and the wet sand shows, a unit down about a third of it still does, and past three units the lagoon is its
        /// own colour. The depth is the beach's own height under the surface, so the shore follows the coastline exactly.
        /// 0 would draw the opaque surface the lagoon had before, with the hard line where it met the sand.
        /// </summary>
        public float ShoreClarity { get; set; } = 1.6f;

        /// <summary>Dominant swell height. Well under the sea's: a lagoon inside a reef is sheltered
        /// water, and the waves also fade to flat approaching the shore (Sea.fx's calm band).</summary>
        public float WaveAmplitude { get; set; } = 0.35f;

        /// <summary>Crest sharpness (0..1 Gerstner steepness).</summary>
        public float WaveSteepness { get; set; } = 0.85f;

        /// <summary>Multiplier on the dispersion-derived wave speed.</summary>
        public float WaveSpeed { get; set; } = 1.0f;

        /// <summary>Camera distance at which the waves begin fading towards flat.</summary>
        public float WaveFadeStart { get; set; } = 340f;

        /// <summary>Camera distance at which the waves are fully flat (clean hazed horizon).</summary>
        public float WaveFadeEnd { get; set; } = 780f;

        /// <summary>Fine per-pixel wind-chop peak height in world units.</summary>
        public float ChopAmplitude { get; set; } = 0.12f;

        /// <summary>Wind-chop ripples per world unit.</summary>
        public float ChopFrequency { get; set; } = 1.1f;

        /// <summary>Wind-chop scroll speed.</summary>
        public float ChopSpeed { get; set; } = 1.4f;

        /// <summary>Wind direction the swell and chop travel along (roughly a unit vector in XZ).</summary>
        public Vec2 Wind { get; set; } = new(0.9f, 0.44f);

        /// <summary>Strength of the sharp sun glint on the water.</summary>
        public float SunGlintStrength { get; set; } = 9f;

        /// <summary>Sun-glint specular power (higher = tighter spark).</summary>
        public float SunGlintPower { get; set; } = 500f;

        /// <summary>How far the wave Jacobian must fold before foam shows (nearer 1 = more foam).</summary>
        public float FoamJacobianThreshold { get; set; } = 0.55f;

        /// <summary>Strength of the fold-driven foam. Lower than the sea's — a sheltered lagoon whitecaps
        /// rarely; what foam it has rides the shore where the swell dies.</summary>
        public float FoamStrength { get; set; } = 0.6f;

        /// <summary>Where on a crest the height-driven foam begins (0..1).</summary>
        public float FoamCrestStart { get; set; } = 0.65f;

        /// <summary>Strength of the crest-height foam.</summary>
        public float FoamCrestStrength { get; set; } = 0.35f;

        /// <summary>Foam colour (linear).</summary>
        public Rgb FoamColor { get; set; } = new(0.85f, 0.92f, 0.95f);

        /// <summary>Strength of the subsurface glow when the sun is behind a wave. High for turquoise
        /// water — light through a thin crest is the most tropical thing this scene can do.</summary>
        public float SssStrength { get; set; } = 0.9f;

        /// <summary>The colour light takes coming through the water (linear).</summary>
        public Rgb SssColor { get; set; } = new(0.10f, 0.42f, 0.38f);

        /// <summary>Distance over which the finite water fades into the skyline. Only the channel and
        /// the lagoon's middle distance are ever seen at anything like this range.</summary>
        public float HorizonHazeDistance { get; set; } = 680f;
    }

    /// <summary>Scattered coconut palms over the dry sand, swaying on the wind (#244).</summary>
    public sealed class PalmConfig
    {
        /// <summary>Number of palms. The scatter is instanced and clumped into groves, so this is a look
        /// decision rather than a budget one — the savanna's 120 acacias make the same point.</summary>
        public int Count { get; set; } = 110;

        /// <summary>
        /// Base height of a palm to the crown (the trunk's own curve and the instance scale vary around it,
        /// 0.82–1.18 per variant and 0.75–1.25 per plant). <b>22 since #555; it was 12</b>, and the owner's
        /// word on 12 was "too small and too low": the island is 26 units in radius and stands 5 over the
        /// sand, so a 12-unit palm topped out around the island's own rim from the play camera and read as
        /// shrubbery on the horizon. A real coconut palm is 15–25 m against an island tens of metres
        /// across; 22 puts the typical crown some 16 units over the island's cap, well into the sky behind
        /// the cluster, and the tallest roll near 32.
        /// </summary>
        public float Height { get; set; } = 22f;

        /// <summary>Base trunk radius (the root's bole is a multiple of it, the crown end a little under it).
        /// Raised with the height (0.34 at 12) but much slower than it, deliberately: a coconut palm is a
        /// slender pole, a few percent of its height across in the #445 references, and at the old ratio a
        /// 22-unit trunk read as a column — 0.46 was tried first and photographed as one.</summary>
        public float TrunkRadius { get; set; } = 0.38f;

        /// <summary>Base frond length — how wide the crown reads. Raised with the height (5.2 at 12) but
        /// slower than it, for the references' proportion: a tall coconut palm's crown is a head about half
        /// the height across, not a parasol as wide as the palm is tall, which is what 5.2 on 12 was.</summary>
        public float FrondLength { get; set; } = 7.2f;

        /// <summary>
        /// Inner radius of the scatter ring for a palm's ROOT — clear of the island's coping and of the
        /// dressing's own inner edge. Since #408 it was also what kept the palms clear of the <b>front end's
        /// orbit</b> (the widest orbit plus a frond's length plus a unit of air); since #555 that is
        /// <see cref="OrbitClearance"/>'s job, tested on each palm's actual crown, because at the heights
        /// the palms stand at now the trunk's bow and lean carry a crown well off its root.
        /// </summary>
        public float MinRadius { get; set; } = 52f;

        /// <summary>
        /// How far from the axis every part of a palm's CROWN must stay (#555): the crown's own position,
        /// off the trunk's bow and the instance's lean, less the furthest a frond reaches. The menu camera's
        /// wide leg stands 34 to 45 units out depending on the window's shape (see "The menu camera" in
        /// docs/game-shell.md), roughly level with the hanging cluster — which is exactly the height a
        /// 22-unit palm's crown stands at — so this is the widest orbit plus a unit of air. A candidate
        /// spot whose crown would reach inside it is not a candidate; the trunk's own clearance is
        /// <see cref="MinRadius"/>.
        /// </summary>
        public float OrbitClearance { get; set; } = 46f;

        /// <summary>Outer bound of the scatter. Palms are additionally planted only on dry sand (a height
        /// test against the water level, which follows the wiggling waterline), so a few of the outermost
        /// candidates land in the sea and are re-rolled rather than planted in the surf.</summary>
        public float MaxRadius { get; set; } = 88f;

        /// <summary>Number of cluster centres the palms gather around, so the beach reads as groves
        /// rather than an evenly spaced plantation.</summary>
        public int Clusters { get; set; } = 22;

        /// <summary>Spread of palms around each cluster centre.</summary>
        public float ClusterSpread { get; set; } = 22f;

        /// <summary>The crown's green (linear).</summary>
        public Rgb FrondColor { get; set; } = new(0.06f, 0.165f, 0.03f);

        /// <summary>A drier, sun-bleached green a variant's crown takes in part.</summary>
        public Rgb FrondDry { get; set; } = new(0.17f, 0.175f, 0.06f);

        /// <summary>The trunk's bark (linear). The boot of old frond bases at its top is a darker, browner
        /// shade of it (<c>Palm.fx</c>).</summary>
        public Rgb TrunkColor { get; set; } = new(0.25f, 0.215f, 0.17f);

        /// <summary>The ochre an old frond yellows towards, and the bleached tips of every frond (linear, #557).</summary>
        public Rgb AgedFrondColor { get; set; } = new(0.25f, 0.20f, 0.06f);

        /// <summary>The dead skirt's dry grey-brown (linear, #557). It shared the trunk's colour until the skirt
        /// moved into the leaf draw.</summary>
        public Rgb DeadFrondColor { get; set; } = new(0.16f, 0.12f, 0.075f);

        /// <summary>A green coconut (linear, #557); each nut's own roll ripens it part-way towards brown.</summary>
        public Rgb CoconutColor { get; set; } = new(0.09f, 0.12f, 0.03f);

        /// <summary>How far the crown's fronds sway on the wind, at the frond tips, in world units (the
        /// shader adds it unscaled). Keyed up from zero along each frond, so the trunk stands still and the
        /// crown moves — a palm whose whole body waves reads as a kelp. Raised with the fronds in #555
        /// (0.45 on 5.2-unit fronds), so a tip still moves the same share of its frond.</summary>
        public float SwayStrength { get; set; } = 0.62f;

        /// <summary>How fast the sway oscillates.</summary>
        public float SwaySpeed { get; set; } = 1.3f;
    }

    /// <summary>
    /// The waterline's rocks: boulders strung where the surf reaches, each capped with a green moss
    /// crown — the issue's own words, "rocks with green tops", and the cap is a second mesh over the
    /// stone rather than a shader trick, so the moss can carry its own colour and its own ragged edge.
    /// </summary>
    public sealed class TropicalRockConfig
    {
        /// <summary>Number of rocks.</summary>
        public int Count { get; set; } = 30;

        /// <summary>Base half-width of a boulder.</summary>
        public float Radius { get; set; } = 1.7f;

        /// <summary>Base height of a boulder above the ground it sits on.</summary>
        public float Height { get; set; } = 1.4f;

        /// <summary>Inner bound of the scatter (clear of the island).</summary>
        public float MinRadius { get; set; } = 32f;

        /// <summary>Outer bound of the scatter. Rocks are planted only in the band around the waterline
        /// (a height test straddling the water level), which follows the wiggling coast — this only keeps
        /// the very rare re-roll from landing on the far shore.</summary>
        public float MaxRadius { get; set; } = 118f;

        /// <summary>The stone's weathered grey-brown (linear).</summary>
        public Rgb StoneColor { get; set; } = new(0.115f, 0.10f, 0.085f);

        /// <summary>The moss cap's green (linear).</summary>
        public Rgb MossColor { get; set; } = new(0.045f, 0.10f, 0.03f);
    }

    /// <summary>
    /// What lies and grows on the sand besides the palms and the rocks (#445): the band of low green scrub
    /// and sea grass at the tree line, and the driftwood the sea leaves at the waterline. Every reference
    /// rendered for this beach has all three and the scene had none of them — it was a sand ring with one
    /// tree species on it, and the issue's own words were "nothing else grows, nothing lies on the sand".
    /// <para>
    /// None of it needs a mesh of its own: the savanna's scrub foliage, its grass tuft and its fallen log
    /// are these things at another size and colour, which is what the shared mesh library is for. They are
    /// drawn through the palm effect beside the rocks and, like the rocks, they do not sway — see
    /// <c>SceneRenderer.DrawTropicalDressing</c> for why that is a decision rather than an omission.
    /// </para>
    /// </summary>
    public sealed class TropicalDressingConfig
    {
        /// <summary>How many scrub bushes. They clump around the palms' own cluster centres, so the green
        /// gathers where the shade is rather than dusting the beach evenly.</summary>
        public int ScrubCount { get; set; } = 250;

        /// <summary>
        /// A bush's half-width in world units. Low — a beach's undergrowth is knee-high scrub, and anything
        /// taller competes with the palms it is supposed to sit under. ⚠ It was 1.7 for one round and that
        /// reads as <i>green boulders</i>: a `FoliageMesh` is a smooth lobed dome, and at a couple of world
        /// units across it has no detail inside its own silhouette, so a few big ones photograph as beanbags
        /// dropped on the sand. Many small ones read as a thicket, which is what the references show;
        /// the count carries the coverage and the size carries the reading.
        /// </summary>
        public float ScrubSize { get; set; } = 1.05f;

        /// <summary>How many sea-grass tufts. The most numerous kind, because in the references the grass is
        /// what actually covers the ground between the bushes.</summary>
        public int TuftCount { get; set; } = 520;

        /// <summary>A tuft's half-width in world units.</summary>
        public float TuftSize { get; set; } = 0.70f;

        /// <summary>How many pieces of driftwood lie at the waterline.</summary>
        public int DriftCount { get; set; } = 26;

        /// <summary>A driftwood log's length in world units.</summary>
        public float DriftLength { get; set; } = 3.4f;

        /// <summary>A driftwood log's radius in world units.</summary>
        public float DriftRadius { get; set; } = 0.30f;

        /// <summary>Inner radius of the dressing's ring. Inside the palms' own <c>MinRadius</c>, because the
        /// grass runs closer to the arena than a tree can — but still clear of the coping.</summary>
        public float MinRadius { get; set; } = 40f;

        /// <summary>Outer bound. Past the palms' ring, so the grass carries on down to the water while the
        /// trees stop short of it.</summary>
        public float MaxRadius { get; set; } = 104f;

        /// <summary>The scrub's green (linear). Duller and greyer than the palms' crowns: beach scrub is
        /// salt-burnt, and a bush as green as a frond reads as a lawn.</summary>
        public Rgb ScrubColor { get; set; } = new(0.055f, 0.105f, 0.035f);

        /// <summary>The sea grass's green (linear) — paler and yellower than the scrub, which is what dune
        /// grass is.</summary>
        public Rgb TuftColor { get; set; } = new(0.115f, 0.135f, 0.048f);

        /// <summary>Driftwood's bleached grey (linear). Sun and salt take the brown out of it, so it is far
        /// paler than the palms' trunks and reads against the sand by being cooler, not darker.</summary>
        public Rgb DriftColor { get; set; } = new(0.155f, 0.145f, 0.125f);
    }
}
