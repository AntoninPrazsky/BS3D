using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The tropical beach (#244): a ring of sand round the island, a turquoise lagoon and the green far shore that closes
    /// the horizon, the palms, the waterline's mossy rocks and the beach's dressing standing on it, and the shared flock
    /// over the water. Moved out of <see cref="SceneRenderer"/> whole in #580 — the config, the land's effect and the
    /// lagoon's clone of <c>Sea.fx</c> each on its <see cref="TerrainPass"/>, the push, the planting, the draws, the
    /// viewpoint, the shadow map's fit, receivers and casters (the first backdrop with casters of its own), the terrain
    /// probe, and the figures the renderer's <c>TropicalPalms</c> and <c>TropicalRocks</c> forward to. See "The
    /// tropical beach" in docs/scenes.md.
    /// </summary>
    internal sealed class TropicalBackdrop : Backdrop
    {
        private TropicalSceneConfig _tropicalConfig = new();

        //The bank the island sits in (#646, #608's in this scene's own sand), through the shared plant material
        private readonly PlantPass _plants;
        private IslandBermPlanting _berm;
        internal const int BERM_SEED = 9500;

        //What every stone of the bank shows over the ground at the least: what all but one in twenty show standing level
        internal const float BERM_STONE_SHOWS = 0.07f;

        /// <summary>The bank round the island and its stones, the one planting the backdrop draws and a test reads.</summary>
        internal static IslandBermPlanting PlantBank(GraphicsDevice device, TropicalSceneConfig config, int seed) =>
            new IslandBermPlanting(device, (x, z) => TerrainMirror.Tropical(x, z, config), seed,
                earth: config.Terrain.SandColor.ToVector3() * 0.8f, earthDry: config.Terrain.SandColor.ToVector3(),
                cover: config.Terrain.SandColor.ToVector3() * 0.85f, coverDry: config.Terrain.SandColor.ToVector3(), coverDapple: 0.3f,
                stone: new Vector3(0.62f, 0.58f, 0.52f), stones: 24,
                stoneRadius: (ArenaIsland.RADIUS + 1f, ArenaIsland.RADIUS + 6f), stoneSize: (0.1f, 0.35f), stoneShows: BERM_STONE_SHOWS,
                drawn: DrawnGround(config));

        private readonly GraphicsDevice _graphicsDevice;

        private readonly Effect _tropicalEffect;

        //High and Ultra's jungle on the far shore (#1218)
        private TropicalFarStand _farStand;
        private ICamera _standCamera;
        private readonly Action _drawFarStand;

        //The land's camera grid and the pass that draws it (#580)
        private readonly TerrainPass _tropicalPass;

        //The lagoon's own clone of Sea.fx (#580) and its pass, over the sea's grid, which it asks the cache for
        //itself (SeaBackdrop.SEA_GRID_N over SEA_EXTENT) — the same pair of buffers, the cache's and read-only
        private readonly Effect _lagoonEffect;
        private readonly TerrainPass _lagoonPass;

        //The balls that fall into it (#1361)
        private readonly SeaSurface _surface;
        private readonly WaterSplashes _splashes = new();
        private readonly SplashRenderer _splashRenderer;
        private readonly EffectParameter _lagoonPoolRadius;

        //The beach and the far shore's hills are real geometry on the desert's grid density: the beach is
        //the gentlest ground of any terrain scene, the hills' gullies are some thirty units across (#1218), the
        //shading normal is per-pixel so no grid shows, and the silhouette is far away. 360 over 1000.
        internal const int TROPICAL_GRID_N = 360;
        internal const float TROPICAL_EXTENT = 1000f;

        /// <summary>The ground as the grid's triangles draw it, which on the far shore's spurs stands up to 1.5 units off the
        /// height field itself: a cell is 2.8 units across. It keeps the vertices it has worked out, for a planting asks for each a dozen times
        /// over; let it go with the planting.</summary>
        internal static Func<float, float, float> DrawnGround(TropicalSceneConfig config)
        {
            var known = new Dictionary<(float, float), float>();
            float Vertex(float x, float z)
            {
                if (!known.TryGetValue((x, z), out float y)) known[(x, z)] = y = TerrainMirror.Tropical(x, z, config);
                return y;
            }
            Func<float, float, float> vertex = Vertex;
            return (x, z) => TerrainMirror.OnGrid(vertex, TROPICAL_GRID_N, TROPICAL_EXTENT, x, z);
        }

        //How far inside the innermost waterline the lagoon's clip sits: Sea.fx flattens the swell over
        //a 4-unit calm band inside its clip radius, plus a unit tucked under the beach slope, so the
        //surf laps onto the sand rather than breaking against a circle (see DrawTropicalWater).
        private const float TROPICAL_WATERLINE_BIAS = 5f;

        //Look/tuning parameters (the beach profile, the water, the palms, the rocks) live in
        //TropicalSceneConfig; the backdrop reads them from _tropicalConfig. The lagoon's water is the
        //sea's own shader and grid under a clone of its own (_lagoonEffect, #580) — see DrawTropicalWater.

        private readonly Effect _palmEffect;

        //Cached effect parameters for the per-frame instanced draws (the by-name indexer is a linear
        //scan, and DrawPalms/DrawTropicalRocks run them once per draw).
        private EffectParameter _palmViewParam, _palmProjectionParam,
            _palmSunDirectionParam, _palmSunColorParam, _palmZenithParam, _palmHorizonParam,
            _palmDiffuseParam, _palmDappleParam, _palmTimeParam, _palmWindParam,
            _palmSwayStrengthParam, _palmSwaySpeedParam, _palmShadingParam, _palmCameraParam;

        //Real 3D palm geometry on the acacia's path (#202): a few variants at rolled proportions and
        //structural seeds — a bowed trunk under a crown of leafleted fronds (#557) with a skirt
        //of dead ones — each variant its own instanced draw so a grove is a mix, never one shape
        //stamped out. Scatter parameters live in TropicalSceneConfig.Palms.
        private PalmMesh[] _palmMeshes;
        private StaticInstances[] _palmInstances;         //per variant; fronds and wood share the matrices
        private float[] _palmDryness;                     //per variant: how far its crown is towards the dry green

        //Every palm's and waterline rock's figure, for a host keeping a camera out of the grove (#559).
        private PlantFigure[] _palmFigures = Array.Empty<PlantFigure>();
        private PlantFigure[] _tropicalRockFigures = Array.Empty<PlantFigure>();

        //What of the beach a ball meets (#1345), recorded as it is planted: the palms' trunks and the waterline's rocks that
        //stand out of the sand (SavannaScatter.TryRockSolid). The scrub, the grass, the driftwood and the root mats are not
        private readonly List<SolidCylinder> _solidCylinders = new();

        //The waterline's rocks: the stone (RockMesh) and its moss cap (a LatheMesh over the same
        //profile family, on its own irregularity phase so the moss edge reads ragged against the
        //stone's own wobble) are two meshes over one instance matrix each, drawn per variant.
        private RockMesh[] _tropicalRockMeshes;
        private LatheMesh[] _tropicalMossMeshes;
        private StaticInstances[] _tropicalRockInstances; //per variant; stone and cap share the matrices

        /// <summary>What every waterline rock shows at the least over the sand, or over the lagoon at rest where that stands over it, in
        /// world units (<see cref="GroundSettling.SeatStone"/>, #1449): what all but one in twenty show standing level.</summary>
        internal const float ROCK_SHOWS = 0.75f;

        /// <summary>The waterline's rocks in the order they were rolled: which of <see cref="RockMeshes"/> each is, the matrix it was planted
        /// by (upright but for its tumble, by the height at its middle) and the one it is drawn by, seated in the sand.</summary>
        internal IReadOnlyList<(int Mesh, Matrix Planted, Matrix World)> SeatedRocks { get; private set; }

        /// <summary>The three rolled shapes the waterline's rocks are.</summary>
        internal IReadOnlyList<RockMesh> RockMeshes => _tropicalRockMeshes;

        /// <summary>The matrices the rocks and their moss are drawn and cast by, as they were uploaded.</summary>
        internal IEnumerable<Matrix> DrawnRocks
        {
            get
            {
                foreach (StaticInstances set in _tropicalRockInstances)
                    foreach (ModelInstance rock in set.Placed) yield return rock.World;
            }
        }

        /// <summary>What a ball meets of the planting, the palms' trunks and the rocks.</summary>
        internal IReadOnlyList<SolidCylinder> Solids => _solidCylinders;

        //The beach's dressing (#445): the low green scrub and sea grass at the tree line, and the driftwood
        //lying at the waterline. Three kinds, each with its own variants and its own instance buckets, drawn
        //through the palm effect exactly as the rocks are, the driftwood before the lagoon (DrawAtTheWaterline).
        private FoliageMesh[] _tropicalScrubMeshes;
        private GrassTuftMesh[] _tropicalTuftMeshes;
        private DeadwoodMesh[] _tropicalDriftMeshes;
        private StaticInstances[] _tropicalScrubInstances;
        private StaticInstances[] _tropicalTuftInstances;
        private StaticInstances[] _tropicalDriftInstances;
        internal const int DRIFT_VARIANTS = 3, DRIFT_SEED = 6260;
        //The scrub at High and Ultra (#753): each dome a sea grape of red stems and round leaves, drawn through the plant pass
        //in the dome's place, off the domes' own instances
        private MeadowShrubMesh[] _seaGrapeMeshes;
        private List<ScatterBucket> _seaGrapeBuckets;
        //The root mats round the palms' feet (#754): a few variants, an instance a palm, not leaned with it
        private PalmFootMesh[] _palmFootMeshes;
        private StaticInstances[] _palmFootInstances;

        /// <summary>
        /// One variant's placed instances, uploaded once when the beach is planted (#589) — the savanna's
        /// <see cref="ScatterBucket"/> pattern (#451). Until #589 every tropical draw copied its static matrices
        /// into one shared dynamic buffer with a discard, about 1,070 instances over some twenty discards a frame,
        /// and the shadow pass copied the palms and rocks again. <see cref="Buffer"/> is null for an empty variant,
        /// which no draw reaches (they skip a zero <see cref="Count"/>).
        /// </summary>
        private sealed class StaticInstances : IDisposable
        {
            public VertexBuffer Buffer { get; private set; }
            public int Count { get; }

            /// <summary>What was uploaded, for whoever asks without a device (a test).</summary>
            public IReadOnlyList<ModelInstance> Placed { get; }

            /// <param name="device">Null keeps the instances and uploads nothing.</param>
            public StaticInstances(GraphicsDevice device, List<ModelInstance> placed)
            {
                Placed = placed;
                Count = placed.Count;
                if (Count == 0 || device == null) return;

                Buffer = new VertexBuffer(device, ModelInstance.VertexDeclaration, Count, BufferUsage.WriteOnly);
                Buffer.SetData(placed.ToArray());
            }

            public void Dispose()
            {
                Buffer?.Dispose();
                Buffer = null;
            }
        }

        //Colours, stored from the config so the per-draw DiffuseColor can be set as each part draws.
        private Vector3 _palmFrondColor, _palmFrondDry, _palmTrunkColor, _tropicalStoneColor, _tropicalMossColor;
        private Vector3 _tropicalScrubColor, _tropicalTuftColor, _tropicalDriftColor;

        //The roots' fibre (linear): darker and browner than the trunk's grey bark, the colour of the coir a husk is made of
        //where the references' root mats lie over the sand (#754)
        private static readonly Vector3 PALM_ROOT_COLOR = new(0.055f, 0.038f, 0.024f);
        private const int PALM_FOOT_VARIANTS = 3;

        //The sea grapes (#753): their own seed (the shrubs' build and each bush's shade), the stems' red-brown (the references'
        //sea grape stands on red stems), the leaves against the domes' green and their drier shade (a yellower, paler green:
        //a sea grape's old leaves turn yellow and red), and how far a bush leans to it and how much lighter or darker it is
        private const int SEA_GRAPE_SEED = 7530;
        private static readonly Vector3 SEA_GRAPE_STEM = new(0.150f, 0.062f, 0.040f);
        private const float SEA_GRAPE_LEAF = 1.35f;
        private static readonly Vector3 SEA_GRAPE_LEAF_DRY = new(1.45f, 1.25f, 0.8f);
        private const float SEA_GRAPE_DRY = 0.5f, SEA_GRAPE_SHADE = 0.2f;

        //A sea grape's leaf card against its clump, and its clumps' cover (the meadow's shrub is 0.55 and 2.4): a sea grape's
        //leaves are a hand across, several times a hawthorn's, so its cards are twice the side and a quarter as many, which is
        //also what two hundred and fifty of them on one beach can cost (#753: the meadow's cards drew 790 000 triangles of leaf)
        private const float SEA_GRAPE_CARD = 1.1f, SEA_GRAPE_COVER = 2.4f;

        private EffectTechnique _palmTechnique, _palmShadowTechnique;

        //The casters' map matrix on Palm.fx, cached like every other per-frame parameter (BestPractices §1)
        private EffectParameter _palmShadowViewProjection;

        /// <summary>
        /// Loads the land's effect, the lagoon's own clone of <c>Sea.fx</c> and the palms' effect, takes both grids through
        /// their <see cref="TerrainPass"/>es, pushes the config and plants the beach.
        /// </summary>
        public TropicalBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            _graphicsDevice = services.GraphicsDevice;

            //--- Tropical (#244): the fourteenth scene — a beach ring around the island, a turquoise lagoon
            //and the green far shore that closes the horizon. The land grid is the desert's density (the
            //gentlest slopes of any terrain scene); the lagoon's water is the sea's own shader and grid,
            //drawn over this terrain by DrawTropicalWater below through a clone of its own (#580).
            _tropicalEffect = content.Load<Effect>("Shaders/Tropical");
            _tropicalPass = new TerrainPass(Services, _tropicalEffect, TROPICAL_GRID_N, TROPICAL_EXTENT, "TropicalTime");

            ApplyTropicalParameters();

            //The lagoon: the sea's grid under its own clone of Sea.fx (#580), its water pushed once
            _lagoonEffect = content.Load<Effect>("Shaders/Sea").Clone();
            _lagoonPass = new TerrainPass(Services, _lagoonEffect, SeaBackdrop.SEA_GRID_N, SeaBackdrop.SEA_EXTENT, "SeaTime");
            _lagoonPoolRadius = _lagoonEffect.Parameters["FunnelPoolRadius"];
            ApplyLagoonParameters();

            //--- Palms and the waterline's mossy rocks: instanced procedural geometry on the acacia's path
            //(#202), shaded by Palm.fx — the acacia's sun-and-dome lighting with the palm's own sway.
            _surface = SeaSurface.Lagoon(_tropicalConfig);
            _splashRenderer = new SplashRenderer(_graphicsDevice, content, _tropicalConfig.Water.FoamColor.ToVector3(),
                _tropicalConfig.Water.HorizonHazeDistance);

            _palmEffect = content.Load<Effect>("Shaders/Palm");
            _palmViewParam = _palmEffect.Parameters["View"];
            _palmProjectionParam = _palmEffect.Parameters["Projection"];
            _palmSunDirectionParam = _palmEffect.Parameters["SunDirection"];
            _palmSunColorParam = _palmEffect.Parameters["SunColor"];
            _palmZenithParam = _palmEffect.Parameters["ZenithColor"];
            _palmHorizonParam = _palmEffect.Parameters["HorizonColor"];
            _palmDiffuseParam = _palmEffect.Parameters["DiffuseColor"];
            _palmDappleParam = _palmEffect.Parameters["DappleStrength"];
            _palmTimeParam = _palmEffect.Parameters["PalmTime"];
            _palmWindParam = _palmEffect.Parameters["WindDirection"];
            _palmSwayStrengthParam = _palmEffect.Parameters["SwayStrength"];
            _palmSwaySpeedParam = _palmEffect.Parameters["SwaySpeed"];
            _palmShadingParam = _palmEffect.Parameters["PalmShading"];
            _palmCameraParam = _palmEffect.Parameters["CameraPosition"];
            PushPalmMaterial();
            _palmTechnique = _palmEffect.Techniques["Palm"];
            _palmShadowTechnique = _palmEffect.Techniques["ShadowCaster"];
            _palmShadowViewProjection = _palmEffect.Parameters["ShadowViewProjection"];
            BuildTropicalBuffers();

            //The jungle on the far shore (#1218), on the triangles the land's grid draws
            _farStand = new TropicalFarStand(_graphicsDevice, _tropicalEffect, _tropicalConfig, DrawnGround(_tropicalConfig));
            _drawFarStand = () => _farStand?.Draw(_standCamera, Services.FarDetail);

            //Sand drifted against the drum, a few pale bits of coral and shell strewn past its foot
            _plants = new PlantPass(services, content);
            _berm = PlantBank(_graphicsDevice, _tropicalConfig, BERM_SEED + Services.SeedOffset);
        }

        /// <summary>The planting alone, on the services' seed offset and with no device: what a test asks of the beach the backdrop
        /// draws. Nothing of it can be drawn.</summary>
        internal TropicalBackdrop(BackdropServices services) : base(services) => BuildTropicalBuffers();

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Tropical;

        /// <inheritdoc/>
        public override SceneConfig Config => _tropicalConfig;

        /// <summary>The flock this scene draws; the renderer sizes the shared flock off its count.</summary>
        public BirdsConfig Birds => _tropicalConfig.Birds;

        /// <summary><see cref="SceneRenderer.TropicalPalms"/>.</summary>
        public IReadOnlyList<PlantFigure> Palms => _palmFigures;

        /// <summary><see cref="SceneRenderer.TropicalRocks"/>.</summary>
        public IReadOnlyList<PlantFigure> Rocks => _tropicalRockFigures;

        /// <summary>
        /// Pushes the tropical lagoon's water into its own clone of <c>Sea.fx</c>, once at load (#580) — the
        /// same set <see cref="SeaBackdrop.ApplySeaParameters"/> pushes into the sea's, off <see cref="TropicalWaterConfig"/>.
        /// </summary>
        private void ApplyLagoonParameters()
        {
            TropicalWaterConfig water = _tropicalConfig.Water;

            _lagoonEffect.Parameters["SeaLevelY"].SetValue(water.LevelY);
            _lagoonEffect.Parameters["WaterColorDeep"].SetValue(water.WaterDeep.ToVector3());
            _lagoonEffect.Parameters["WaterColorShallow"].SetValue(water.WaterShallow.ToVector3());
            _lagoonEffect.Parameters["ShallowBias"].SetValue(water.ShallowBias);
            _lagoonEffect.Parameters["WaveAmplitude"].SetValue(water.WaveAmplitude);
            _lagoonEffect.Parameters["WaveSteepness"].SetValue(water.WaveSteepness);
            _lagoonPass.SidewaysReach = SeaBackdrop.SwayReach(water.WaveSteepness, water.WaveAmplitude);
            _lagoonEffect.Parameters["WaveSpeed"].SetValue(water.WaveSpeed);
            _lagoonEffect.Parameters["WaveFadeStart"].SetValue(water.WaveFadeStart);
            _lagoonEffect.Parameters["WaveFadeEnd"].SetValue(water.WaveFadeEnd);
            _lagoonEffect.Parameters["ChopAmplitude"].SetValue(water.ChopAmplitude);
            _lagoonEffect.Parameters["ChopFrequency"].SetValue(water.ChopFrequency);
            _lagoonEffect.Parameters["ChopSpeed"].SetValue(water.ChopSpeed);
            _lagoonEffect.Parameters["WindDirection"].SetValue(water.Wind.ToVector2());
            _lagoonEffect.Parameters["SunGlintStrength"].SetValue(water.SunGlintStrength);
            _lagoonEffect.Parameters["SunGlintPower"].SetValue(water.SunGlintPower);
            _lagoonEffect.Parameters["FoamJacobianThreshold"].SetValue(water.FoamJacobianThreshold);
            _lagoonEffect.Parameters["FoamStrength"].SetValue(water.FoamStrength);
            _lagoonEffect.Parameters["FoamCrestStart"].SetValue(water.FoamCrestStart);
            _lagoonEffect.Parameters["FoamCrestStrength"].SetValue(water.FoamCrestStrength);
            _lagoonEffect.Parameters["FoamColor"].SetValue(water.FoamColor.ToVector3());
            _lagoonEffect.Parameters["SssStrength"].SetValue(water.SssStrength);
            _lagoonEffect.Parameters["SssColor"].SetValue(water.SssColor.ToVector3());
            //The lagoon's glint and crest glow keep the light under the deck, floored as the shadows are: only the sea's take
            //the sun's own beam (SeaSceneConfig.SunBeamGate, #1172)
            _lagoonEffect.Parameters["SunBeamGate"].SetValue(0f);
            _lagoonEffect.Parameters["HorizonHazeDistance"].SetValue(water.HorizonHazeDistance);

            //The shore (#968): the lagoon reads its depth off the land's own height, so the land's profile goes into it too
            _lagoonEffect.Parameters["ShoreClarity"].SetValue(MathF.Max(water.ShoreClarity, 0f));
            PushLand(_lagoonEffect);
        }

        /// <summary>
        /// The land's profile (<c>TropicalTerrain.fxh</c>): into <c>Tropical.fx</c>, which draws the land, and into the lagoon's
        /// <c>Sea.fx</c>, which reads the depth of the water over it (#968). One push, so the two cannot be handed different land.
        /// </summary>
        private void PushLand(Effect effect)
        {
            TropicalTerrainConfig terrain = _tropicalConfig.Terrain;

            effect.Parameters["TropicalLevelY"].SetValue(terrain.LevelY);
            effect.Parameters["ClearingRelief"].SetValue(terrain.ClearingRelief);
            effect.Parameters["ShoreRadius"].SetValue(terrain.ShoreRadius);
            effect.Parameters["CoastNoise"].SetValue(terrain.CoastNoise);
            effect.Parameters["BeachRise"].SetValue(MathF.Max(terrain.BeachRise, 0.5f));
            effect.Parameters["BeachRun"].SetValue(MathF.Max(terrain.BeachRun, 0.5f));
            effect.Parameters["SeabedY"].SetValue(terrain.SeabedY);
            effect.Parameters["RingRadius"].SetValue(terrain.RingRadius);
            effect.Parameters["RingNoise"].SetValue(terrain.RingNoise);
            effect.Parameters["RingWidth"].SetValue(MathF.Max(terrain.RingWidth, 1f));
            effect.Parameters["HillHeight"].SetValue(terrain.HillHeight);
            effect.Parameters["BackHeight"].SetValue(terrain.BackHeight);
            effect.Parameters["ChannelBearing"].SetValue(terrain.ChannelBearing);
            effect.Parameters["ChannelSharpness"].SetValue(MathF.Max(terrain.ChannelSharpness, 1f));

            //The terrain reads the water level so the wet sand band and the far shore's fringe sit on
            //the waterline the water itself draws (Sea.fx) — the two cannot drift apart.
            effect.Parameters["WaterLevelY"].SetValue(_tropicalConfig.Water.LevelY);
        }

        /// <summary>
        /// Pushes the tropical terrain's static tuning into <c>Tropical.fx</c> and stores the scatter's
        /// per-draw colours. The lagoon's water uniforms are <see cref="ApplyLagoonParameters"/>'s, pushed
        /// into the lagoon's own clone of <c>Sea.fx</c> (#580).
        /// </summary>
        private void ApplyTropicalParameters()
        {
            TropicalTerrainConfig terrain = _tropicalConfig.Terrain;
            PalmConfig palms = _tropicalConfig.Palms;
            TropicalRockConfig rocks = _tropicalConfig.Rocks;

            PushLand(_tropicalEffect);

            _tropicalEffect.Parameters["SandColor"].SetValue(terrain.SandColor.ToVector3());
            _tropicalEffect.Parameters["SandColorPale"].SetValue(terrain.SandColorPale.ToVector3());
            _tropicalEffect.Parameters["VegetationColor"].SetValue(terrain.VegetationColor.ToVector3());
            _tropicalEffect.Parameters["VegetationDry"].SetValue(terrain.VegetationDry.ToVector3());
            _tropicalEffect.Parameters["CanopyWindStrength"].SetValue(terrain.CanopyWindStrength);
            _tropicalEffect.Parameters["SandRelief"].SetValue(terrain.SandRelief);
            _tropicalEffect.Parameters["AmbientStrength"].SetValue(terrain.AmbientStrength);
            _tropicalEffect.Parameters["WindDirection"].SetValue(terrain.Wind.ToVector2());
            _tropicalEffect.Parameters["AirDistance"].SetValue(MathF.Max(terrain.AirDistance, 1f));
            //No program of Tropical.fx reads it since #1218: it is declared for FarField to read back, and the OpenGL ES
            //compile drops it, so the parameter is null on a phone (#1335; a plain SetValue there stopped the game at load).
            //The pass states the same distance as its latest fade start, so the land fades into the sky from it on both.
            _tropicalEffect.Parameters["HorizonHazeDistance"]?.SetValue(terrain.HorizonHazeDistance);
            _tropicalPass.FarFadeStartLatest = MathF.Min(terrain.HorizonHazeDistance, FarField.FAR_FADE_START_LATEST);

            //Stored rather than pushed: the palms' and rocks' colours are the per-draw DiffuseColor now,
            //set as each mesh part draws in DrawPalms and DrawTropicalRocks.
            _palmFrondColor = palms.FrondColor.ToVector3();
            _palmFrondDry = palms.FrondDry.ToVector3();
            _palmTrunkColor = palms.TrunkColor.ToVector3();

            PushPalmMaterial();
            _tropicalStoneColor = rocks.StoneColor.ToVector3();
            _tropicalMossColor = rocks.MossColor.ToVector3();

            TropicalDressingConfig dress = _tropicalConfig.Dressing;
            _tropicalScrubColor = dress.ScrubColor.ToVector3();
            _tropicalTuftColor = dress.TuftColor.ToVector3();
            _tropicalDriftColor = dress.DriftColor.ToVector3();
        }

        /// <summary>
        /// (Re)builds the tropical scatter: the palm variants and the waterline's rock variants, and each
        /// one's per-variant instance matrices. Palms are planted only on <b>dry</b> sand (a height test
        /// against the water level, which follows the wiggling waterline) and rocks only in the band
        /// straddling it, so a shore edit re-plants the whole scatter — the same contract
        /// <see cref="SavannaBackdrop.BuildSavannaScatter"/> holds. Clumped around cluster centres with a few solos, kept
        /// out of each other by <see cref="ScatterSpacing"/>'s rule; the palms share one occupancy list,
        /// the rocks keep their own (a boulder at a palm's foot is what a beach looks like — the forest's
        /// own split). Deterministic seed, so the same config always gives the same beach.
        /// </summary>
        private void BuildTropicalBuffers()
        {
            DisposeTropical();
            _solidCylinders.Clear();

            TropicalTerrainConfig terrain = _tropicalConfig.Terrain;
            PalmConfig palms = _tropicalConfig.Palms;
            TropicalRockConfig rocks = _tropicalConfig.Rocks;
            float waterY = _tropicalConfig.Water.LevelY;
            Random rng = new(244 + Services.SeedOffset);

            //--- The palm variants: rolled proportions and structural seeds, so a grove is a mix rather
            //than one palm stamped out. The variety is in the mesh and never in a per-instance stretch
            //(the shader transforms normals by the world matrix — a squashed palm would shade as the
            //shape it was authored at).
            const int PALM_VARIANTS = 4;
            _palmMeshes = new PalmMesh[PALM_VARIANTS];
            _palmDryness = new float[PALM_VARIANTS];
            for (int m = 0; m < PALM_VARIANTS; m++)
            {
                float h = 0.82f + 0.36f * (float)rng.NextDouble();
                _palmMeshes[m] = new PalmMesh(_graphicsDevice,
                    trunkRadius: palms.TrunkRadius * (0.85f + 0.3f * (float)rng.NextDouble()),
                    height: palms.Height * h,
                    frondLength: palms.FrondLength * (0.8f + 0.4f * (float)rng.NextDouble()),
                    seed: 6100 + m);
                _palmDryness[m] = (float)rng.NextDouble();
            }

            _palmFootMeshes = new PalmFootMesh[PALM_FOOT_VARIANTS];
            for (int m = 0; m < PALM_FOOT_VARIANTS; m++) _palmFootMeshes[m] = new PalmFootMesh(_graphicsDevice, 6300 + m);
            var footBuckets = new List<ModelInstance>[PALM_FOOT_VARIANTS];
            for (int m = 0; m < PALM_FOOT_VARIANTS; m++) footBuckets[m] = new List<ModelInstance>();

            //--- The rock variants: the stone (RockMesh, the forest's own boulder) and its moss cap —
            //a low lathe dome whose rim is buried in the stone's upper flank and whose own irregularity
            //phase runs against the stone's, so where the green meets the grey is a ragged line that
            //no two rocks share. The cap is a second mesh over the same instance, which is why its
            //offset is baked into its profile rather than into the instance matrix.
            //--- The beach's dressing (#445) ----------------------------------------------------------
            //Every reference of this beach has the same three things the scene had none of: a band of low
            //green scrub and sea grass at the tree line, and driftwood lying on the sand. None of them needs
            //a new mesh - the savanna's scrub foliage, its grass tuft and its fallen log are exactly these
            //things at a different size and colour, which is the whole point of keeping the mesh library
            //game-agnostic.
            TropicalDressingConfig dressing = _tropicalConfig.Dressing;

            const int SCRUB_VARIANTS = 3, TUFT_VARIANTS = 3;
            _tropicalScrubMeshes = new FoliageMesh[SCRUB_VARIANTS];
            _seaGrapeMeshes = new MeadowShrubMesh[SCRUB_VARIANTS];
            for (int m = 0; m < SCRUB_VARIANTS; m++)
            {
                //⚠ Taller than it is wide is wrong for a savanna bush and right for this one. At the
                //savanna's own proportions (a little over half its radius) a beach bush photographed from
                //above as a flat green puddle lying on the sand, because that is what a wide low dome IS
                //when the camera looks down on it - and the elevated three-quarter view is the one this
                //scene is framed in. Beach scrub grows in rounded clumps; near its own width in height is
                //what makes it read as a clump rather than as paint.
                float r = dressing.ScrubSize * (0.75f + 0.5f * (float)rng.NextDouble());
                float hh = r * (0.75f + 0.35f * (float)rng.NextDouble());
                _tropicalScrubMeshes[m] = new FoliageMesh(_graphicsDevice, r, hh,
                    centreY: hh * 0.8f, seed: 6200 + m, style: FoliageStyle.Scrub);

                //The sea grape High and Ultra draw in its place (#753), fitted to it: the meadow's shrub (#890), stems and
                //clumps of leaf cards, which is the build the references (753-klein) draw a sea grape with
                (float reach, float top) = MeadowScatter.FineShrubSize(r, hh, hh * 0.8f, 6200 + m);
                _seaGrapeMeshes[m] = new MeadowShrubMesh(_graphicsDevice, reach, top, SEA_GRAPE_SEED + m, SEA_GRAPE_CARD, SEA_GRAPE_COVER);
            }

            _tropicalTuftMeshes = new GrassTuftMesh[TUFT_VARIANTS];
            for (int m = 0; m < TUFT_VARIANTS; m++)
            {
                float r = dressing.TuftSize * (0.8f + 0.4f * (float)rng.NextDouble());
                _tropicalTuftMeshes[m] = new GrassTuftMesh(_graphicsDevice, r,
                    r * (1.3f + 0.6f * (float)rng.NextDouble()), 6230 + m);
            }

            _tropicalDriftMeshes = new DeadwoodMesh[DRIFT_VARIANTS];
            for (int m = 0; m < DRIFT_VARIANTS; m++)
            {
                (float length, float radius) = RollDriftwood(rng, dressing);
                _tropicalDriftMeshes[m] = new DeadwoodMesh(_graphicsDevice, length, radius, DRIFT_SEED + m);
            }

            const int ROCK_VARIANTS = 3;
            _tropicalRockMeshes = new RockMesh[ROCK_VARIANTS];
            _tropicalMossMeshes = new LatheMesh[ROCK_VARIANTS];
            for (int m = 0; m < ROCK_VARIANTS; m++)
            {
                float w = 0.75f + 0.5f * (float)rng.NextDouble();
                float hh = 0.7f + 0.6f * (float)rng.NextDouble();
                _tropicalRockMeshes[m] = new RockMesh(_graphicsDevice,
                    radius: rocks.Radius * w, height: rocks.Height * hh,
                    irregularityPhase: 0.31f * m);
                _tropicalMossMeshes[m] = BuildMossCap(rocks.Radius * w, rocks.Height * hh, 0.57f + 0.22f * m);
            }

            var palmBuckets = new List<ModelInstance>[PALM_VARIANTS];
            for (int m = 0; m < PALM_VARIANTS; m++) palmBuckets[m] = new List<ModelInstance>();
            var rockBuckets = new List<ModelInstance>[ROCK_VARIANTS];
            for (int m = 0; m < ROCK_VARIANTS; m++) rockBuckets[m] = new List<ModelInstance>();

            //Cluster centres the palms gather around, in the dry ring.
            float[] clusterX = new float[palms.Clusters];
            float[] clusterZ = new float[palms.Clusters];
            for (int c = 0; c < palms.Clusters; c++)
            {
                float ca = (float)rng.NextDouble() * MathHelper.TwoPi;
                float cr = palms.MinRadius + (float)rng.NextDouble() * (palms.MaxRadius - palms.MinRadius);
                clusterX[c] = MathF.Cos(ca) * cr;
                clusterZ[c] = MathF.Sin(ca) * cr;
            }

            List<ScatterSpacing.Footprint> standing = new(palms.Count);
            var palmFigures = new List<PlantFigure>(palms.Count);
            var rockFigures = new List<PlantFigure>(rocks.Count);

            for (int i = 0; i < palms.Count; i++)
            {
                float rand = (float)rng.NextDouble();
                //A per-plant uniform scale around 1, so one variant mesh reads as several palms.
                float sizeScale = 0.75f + 0.5f * rand;
                float halfWidth = palms.FrondLength * sizeScale;

                //Everything that shapes this palm is rolled BEFORE it is placed (#555), because where it may
                //stand depends on where its crown ends up: the variant (whose trunk bows its crown off the
                //axis), the yaw that turns that bow, and the lean. See the orbit test in the loop below.
                int variant = rng.Next(PALM_VARIANTS);
                PalmMesh mesh = _palmMeshes[variant];
                float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                float leanJitter = ((float)rng.NextDouble() - 0.5f) * 1.4f;
                float lean = 0.08f + 0.55f * (float)rng.NextDouble() * (float)rng.NextDouble();

                float x = 0f, z = 0f;
                float bestClearance = float.NegativeInfinity;
                Matrix world = Matrix.Identity;

                for (int attempt = 0; attempt < ScatterSpacing.TRIES; attempt++)
                {
                    float cx, cz;
                    if (rng.NextDouble() < 0.82) //most palms clump around a cluster centre
                    {
                        int c = rng.Next(palms.Clusters);
                        float off = (float)rng.NextDouble();
                        float d = off * off * palms.ClusterSpread; //denser towards the centre
                        float da = (float)rng.NextDouble() * MathHelper.TwoPi;
                        cx = clusterX[c] + MathF.Cos(da) * d;
                        cz = clusterZ[c] + MathF.Sin(da) * d;
                    }
                    else //the odd solitary palm, anywhere in the ring
                    {
                        float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                        float r = palms.MinRadius + (float)rng.NextDouble() * (palms.MaxRadius - palms.MinRadius);
                        cx = MathF.Cos(a) * r;
                        cz = MathF.Sin(a) * r;
                    }

                    //Keep clear of the island
                    float dist = MathF.Sqrt(cx * cx + cz * cz);
                    if (dist < palms.MinRadius && dist > 0.01f)
                    {
                        cx *= palms.MinRadius / dist;
                        cz *= palms.MinRadius / dist;
                    }

                    //Only on DRY sand: a palm planted where the surf reaches is standing in the sea. The
                    //margin keeps the crown's swaying tips clear of the waterline rather than only the
                    //trunk's root. A candidate that fails this is simply not a candidate.
                    if (TerrainMirror.Tropical(cx, cz, _tropicalConfig) < waterY + 1.1f) continue;

                    //Sunk a fraction into the sand, the forest scatter's own figure: a palm planted at the
                    //exact surface reads as standing on a pinhead from anywhere but head-on, and the flare
                    //at the root is what wants burying.
                    Vector3 basePos = new(cx, TerrainMirror.Tropical(cx, cz, _tropicalConfig) - 0.15f, cz);
                    Matrix candidate = PalmWorld(basePos, sizeScale, yaw, lean, leanJitter);

                    //⚠ THE CROWN, NOT THE ROOT, HAS TO CLEAR THE FRONT END'S ORBIT (#555). MinRadius alone was
                    //enough while a palm was 12 units tall; at the heights the owner asked for, the trunk's bow
                    //carries a crown several units off its root, and a root on the ring's inner edge could hang
                    //its crown into the orbit's wide leg. So the test is the crown's own world position less
                    //everything a frond can reach, against the widest orbit plus a unit of air.
                    Vector3 crown = Vector3.Transform(mesh.Crown, candidate);
                    float crownInner = MathF.Sqrt(crown.X * crown.X + crown.Z * crown.Z) - mesh.FrondReach * sizeScale;
                    if (crownInner < palms.OrbitClearance) continue;

                    float clearance = ScatterSpacing.Clearance(cx, cz, halfWidth, standing);

                    if (clearance > bestClearance)
                    {
                        bestClearance = clearance;
                        x = cx;
                        z = cz;
                        world = candidate;
                    }

                    if (clearance >= 0f) break;
                }

                //Never dropped for want of room (the forest's rule) — but if every candidate was in the
                //sea, or hung its crown into the orbit, this palm has nowhere to stand, and standing it in
                //the surf or in the lens's path is the worse bug.
                if (bestClearance == float.NegativeInfinity) continue;

                standing.Add(new ScatterSpacing.Footprint(x, z, halfWidth));
                palmBuckets[variant].Add(new ModelInstance(world, Vector4.Zero));
                mesh.AddTrunkSolids(world, _solidCylinders);
                AddPalmFoot(footBuckets, x, z, mesh.FootRadius * sizeScale);
                //The figure's stem is the chord from the root to the crown; the trunk bows off that chord by a
                //fraction of how far the crown stands off the root, so the stem is widened by that much.
                Vector3 crownAt = Vector3.Transform(mesh.Crown, world);
                float bow = 0.25f * new Vector2(crownAt.X - world.M41, crownAt.Z - world.M43).Length();
                palmFigures.Add(new PlantFigure(world.Translation, crownAt,
                    mesh.FrondReach * sizeScale, palms.TrunkRadius * 1.15f * sizeScale + bow));
            }

            //The rocks: strung along the waterline by the height band alone, which follows the coast's
            //wiggle exactly — a rock half in the water is what the band is for. Their own occupancy
            //list, and a tumble a boulder washed by surf has earned.
            //
            //Each is seated in the sand as it is drawn, or in the island's bank where that lies over it, and shows over the lagoon at rest
            //where the sand is under it (#1449): level at the height of its middle, three rocks in five had the rim of the flat underside in
            //the air on the side the beach falls away to. The seat draws no roll, so nothing behind it on the stream moves
            Func<float, float, float> sand = DrawnGround(_tropicalConfig);
            Func<float, float, float> bank = IslandBerm.Drawn((bx, bz) => TerrainMirror.Tropical(bx, bz, _tropicalConfig), BERM_SEED + Services.SeedOffset);
            float drawnUnder(float px, float pz) => MathF.Max(sand(px, pz), bank(px, pz));
            float drawnOver(float px, float pz) => MathF.Max(drawnUnder(px, pz), waterY);
            var seatedRocks = new List<(int, Matrix, Matrix)>(rocks.Count);
            List<ScatterSpacing.Footprint> rockStanding = new(rocks.Count);
            for (int i = 0; i < rocks.Count; i++)
            {
                float sizeScale = 0.7f + 0.6f * (float)rng.NextDouble();
                float halfWidth = rocks.Radius * sizeScale;

                float x = 0f, z = 0f;
                float bestClearance = float.NegativeInfinity;

                for (int attempt = 0; attempt < ScatterSpacing.TRIES; attempt++)
                {
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    float r = rocks.MinRadius + (float)rng.NextDouble() * (rocks.MaxRadius - rocks.MinRadius);
                    float cx = MathF.Cos(a) * r;
                    float cz = MathF.Sin(a) * r;

                    float h = TerrainMirror.Tropical(cx, cz, _tropicalConfig);
                    if (h < waterY - 0.5f || h > waterY + 2.6f) continue; //the waterline band, and only it

                    float clearance = ScatterSpacing.Clearance(cx, cz, halfWidth, rockStanding);

                    if (clearance > bestClearance)
                    {
                        bestClearance = clearance;
                        x = cx;
                        z = cz;
                    }

                    if (clearance >= 0f) break;
                }

                if (bestClearance == float.NegativeInfinity) continue;

                rockStanding.Add(new ScatterSpacing.Footprint(x, z, halfWidth));

                Vector3 basePos = new(x, TerrainMirror.Tropical(x, z, _tropicalConfig) - 0.2f, z);

                float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                float tumble = 0.3f * (float)rng.NextDouble();
                float tumbleDir = (float)rng.NextDouble() * MathHelper.TwoPi;
                Matrix planted = Matrix.CreateScale(sizeScale)
                    * Matrix.CreateFromAxisAngle(new Vector3(MathF.Cos(tumbleDir), 0f, MathF.Sin(tumbleDir)), tumble)
                    * Matrix.CreateRotationY(yaw)
                    * Matrix.CreateTranslation(basePos);

                int rockVariant = rng.Next(ROCK_VARIANTS);
                RockMesh rock = _tropicalRockMeshes[rockVariant];
                Matrix world = GroundSettling.SeatStone(planted, rock.SurfacePoints, ROCK_SHOWS, drawnUnder, drawnOver);
                seatedRocks.Add((rockVariant, planted, world));
                rockBuckets[rockVariant].Add(new ModelInstance(world, Vector4.Zero));
                rockFigures.Add(PlantFigure.Of(rock.BoundingSphere, world, 0f));
                if (SavannaScatter.TryRockSolid(rock, world, drawnUnder, out SolidCylinder rockSolid)) _solidCylinders.Add(rockSolid);
            }
            SeatedRocks = seatedRocks;

            //--- Planting the dressing (#445) ---------------------------------------------------------
            //All three are scattered AFTER the palms and the rocks, and that ordering is load-bearing for the
            //same reason the aurora's snags record: everything here draws from one rng stream, so anything
            //inserted earlier would re-roll the whole beach behind it.
            //
            //No spacing test and no clearance search: these are small, they are allowed to grow against a
            //trunk and into each other, and a tuft rejected for want of room is a tuft nobody would have
            //missed. What each one IS tested for is the ground it stands on - the scrub and the grass want
            //dry sand above the surf, the driftwood wants the wet band the sea actually throws it onto.
            var scrubBuckets = new List<ModelInstance>[SCRUB_VARIANTS];
            for (int m = 0; m < SCRUB_VARIANTS; m++) scrubBuckets[m] = new List<ModelInstance>();
            var tuftBuckets = new List<ModelInstance>[TUFT_VARIANTS];
            for (int m = 0; m < TUFT_VARIANTS; m++) tuftBuckets[m] = new List<ModelInstance>();

            float dressInner = DressingInner(dressing), dressOuter = DressingOuter(dressing);

            for (int i = 0; i < dressing.ScrubCount + dressing.TuftCount; i++)
            {
                bool isScrub = i < dressing.ScrubCount;

                //Clumped the way the palms are, because undergrowth grows in thickets rather than evenly -
                //and around the palms' OWN cluster centres, so the green gathers where the shade is.
                float cx, cz;
                if (rng.NextDouble() < 0.78)
                {
                    int c = rng.Next(palms.Clusters);
                    float off = (float)rng.NextDouble();
                    float d = off * off * palms.ClusterSpread * 1.25f;
                    float da = (float)rng.NextDouble() * MathHelper.TwoPi;
                    cx = clusterX[c] + MathF.Cos(da) * d;
                    cz = clusterZ[c] + MathF.Sin(da) * d;
                }
                else
                {
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    float r = dressInner + (float)rng.NextDouble() * (dressOuter - dressInner);
                    cx = MathF.Cos(a) * r;
                    cz = MathF.Sin(a) * r;
                }

                float dist = MathF.Sqrt(cx * cx + cz * cz);
                if (dist < dressInner || dist > dressOuter) continue;

                float gh = TerrainMirror.Tropical(cx, cz, _tropicalConfig);
                if (gh < waterY + 0.35f) continue;   //dry sand only: nothing green grows in the surf

                float size = 0.7f + 0.6f * (float)rng.NextDouble();
                Matrix world = Matrix.CreateScale(size)
                    * Matrix.CreateRotationY((float)rng.NextDouble() * MathHelper.TwoPi)
                    * Matrix.CreateTranslation(new Vector3(cx, gh - 0.08f, cz));

                if (isScrub) scrubBuckets[rng.Next(SCRUB_VARIANTS)].Add(new ModelInstance(world, Vector4.Zero));
                else tuftBuckets[rng.Next(TUFT_VARIANTS)].Add(new ModelInstance(world, Vector4.Zero));
            }

            List<ModelInstance>[] driftBuckets = PlantDriftwood(rng, _tropicalConfig, Array.ConvertAll(_tropicalDriftMeshes, mesh => mesh.Trunk), sand);

            _tropicalScrubInstances = new StaticInstances[SCRUB_VARIANTS];
            for (int m = 0; m < SCRUB_VARIANTS; m++) _tropicalScrubInstances[m] = new StaticInstances(_graphicsDevice, scrubBuckets[m]);

            //The sea grapes (#753), on the domes' own matrices: each bush its own shade, off dice of their own so not one roll of
            //the beach moves, stems and leaves drawn where FineMeshes is on and the domes where it is off
            _seaGrapeBuckets = new List<ScatterBucket>();
            Random grapeDice = new(SEA_GRAPE_SEED);
            for (int m = 0; m < SCRUB_VARIANTS; m++)
            {
                if (scrubBuckets[m].Count == 0) continue;
                var grapes = new List<ModelInstance>(scrubBuckets[m].Count);
                foreach (ModelInstance scrub in scrubBuckets[m])
                    grapes.Add(new ModelInstance(scrub.World, new Vector4((float)grapeDice.NextDouble() * SEA_GRAPE_DRY,
                        ((float)grapeDice.NextDouble() - 0.5f) * SEA_GRAPE_SHADE, 0f, 0f)));

                Vector3 leaf = _tropicalScrubColor * SEA_GRAPE_LEAF;
                _seaGrapeBuckets.Add(new ScatterBucket(_graphicsDevice, _seaGrapeMeshes[m].Wood, grapes, SEA_GRAPE_STEM, SEA_GRAPE_STEM * 1.15f,
                    dapple: 0f, bark: 0.35f, detailOnly: false, castsShadow: false, fineMeshes: true));
                _seaGrapeBuckets.Add(new ScatterBucket(_graphicsDevice, _seaGrapeMeshes[m].Leaves, grapes, leaf, leaf * SEA_GRAPE_LEAF_DRY,
                    dapple: 0f, bark: 0f, detailOnly: false, leaves: 3f, fineMeshes: true));
            }
            _tropicalTuftInstances = new StaticInstances[TUFT_VARIANTS];
            for (int m = 0; m < TUFT_VARIANTS; m++) _tropicalTuftInstances[m] = new StaticInstances(_graphicsDevice, tuftBuckets[m]);
            _tropicalDriftInstances = new StaticInstances[DRIFT_VARIANTS];
            for (int m = 0; m < DRIFT_VARIANTS; m++) _tropicalDriftInstances[m] = new StaticInstances(_graphicsDevice, driftBuckets[m]);

            _palmFigures = palmFigures.ToArray();
            _tropicalRockFigures = rockFigures.ToArray();

            _palmInstances = new StaticInstances[PALM_VARIANTS];
            for (int m = 0; m < PALM_VARIANTS; m++) _palmInstances[m] = new StaticInstances(_graphicsDevice, palmBuckets[m]);
            _palmFootInstances = new StaticInstances[PALM_FOOT_VARIANTS];
            for (int m = 0; m < PALM_FOOT_VARIANTS; m++) _palmFootInstances[m] = new StaticInstances(_graphicsDevice, footBuckets[m]);
            _tropicalRockInstances = new StaticInstances[ROCK_VARIANTS];
            for (int m = 0; m < ROCK_VARIANTS; m++) _tropicalRockInstances[m] = new StaticInstances(_graphicsDevice, rockBuckets[m]);
        }

        /// <summary>
        /// The moss cap over a waterline rock: a low lathe dome, its rim buried in the stone's upper
        /// flank and its crown a shade over the stone's own, traced top → outside → underside as
        /// <see cref="LatheMesh"/> documents. The cap is drawn at 0.84 of the stone's radius with its
        /// rim well under the stone's surface at that radius (the stone is a dome — its flank falls
        /// away outwards, so a cap as wide as the stone itself would float over its rim), and the
        /// irregularity amplitude is the stone's own share of the radius, so the cap's silhouette
        /// breaks as hard as the boulder's does under it. Where the green emerges over the grey is the
        /// two wobbles disagreeing, which no two rocks share.
        /// </summary>
        private LatheMesh BuildMossCap(float radius, float height, float irregularityPhase)
        {
            float capRadius = radius * 0.84f;
            float crownY = height * 1.04f;
            float rimY = height * 0.45f;

            var profile = new List<LathePoint>
            {
                new(0f, crownY, crease: true),                                  //the moss's crown
                new(capRadius * 0.34f, crownY, wobble: 1f),
                new(capRadius * 0.66f, rimY + (crownY - rimY) * 0.55f, wobble: 1f),
                new(capRadius, rimY, crease: true, wobble: 1f),                //where the green meets the grey
                new(capRadius * 0.74f, rimY - 0.18f, wobble: 1f),              //tucked under, sunk into the stone
                new(0f, rimY - 0.18f)
            };

            return new LatheMesh(_graphicsDevice, profile, 16, irregularityAmplitude: capRadius * 0.30f,
                irregularityPhase: irregularityPhase);
        }

        /// <summary>
        /// One palm's instance matrix: its uniform size, a free yaw about its own axis, then the lean, then
        /// the root's place on the sand.
        /// <para>
        /// ⚠ <b>THE YAW GOES BEFORE THE LEAN, and until #555 it went after it.</b> Row-vector matrices apply
        /// left to right, so <c>Scale · Lean · Yaw</c> leaned the palm seaward and then spun the leaning
        /// palm about the WORLD's Y axis by a random angle — which threw away the whole seaward bias #445
        /// built, and palms leaned in over the arena as often as out over the water (the elevated capture in
        /// #555's before set shows it plainly). Yawed first, the turn only spins the mesh's own bow and crown
        /// about the trunk, and the lean that follows is the lean stated below.
        /// </para>
        /// <para>
        /// The lean is SEAWARD and large (#445): the silhouette a palm is recognised by is its lean, every
        /// reference leans 20 to 45 degrees, and out over the water, where the light is. A leaning palm reads
        /// as wind-shaped and a tilted one as felled, which is what the bias is for — the axis is the
        /// outward bearing's, scattered by <paramref name="leanJitter"/> (±0.7 rad, about 40 degrees).
        /// Tilting +Y towards the outward unit (ux, uz) means rotating about (uz, 0, -ux): for a right-handed
        /// rotation about A the velocity of Y is A x Y, which for a horizontal A is (-Az, 0, Ax).
        /// </para>
        /// </summary>
        private static Matrix PalmWorld(Vector3 basePos, float sizeScale, float yaw, float lean, float leanJitter)
        {
            float r = MathF.Sqrt(basePos.X * basePos.X + basePos.Z * basePos.Z);
            float ux = r > 1e-3f ? basePos.X / r : 1f;
            float uz = r > 1e-3f ? basePos.Z / r : 0f;
            float leanDir = MathF.Atan2(-ux, uz) + leanJitter;
            return Matrix.CreateScale(sizeScale)
                * Matrix.CreateRotationY(yaw)
                * Matrix.CreateFromAxisAngle(new Vector3(MathF.Cos(leanDir), 0f, MathF.Sin(leanDir)), lean)
                * Matrix.CreateTranslation(basePos);
        }

        /// <summary>
        /// One palm's root mat (#754): at the sand under the palm's root, scaled by its foot's radius, stood on the dune's own
        /// slope rather than leaned with the palm, its variant and its turn taken off the place (not the planting's random
        /// stream, which would move every rock and bush planted after the palms).
        /// </summary>
        private void AddPalmFoot(List<ModelInstance>[] buckets, float x, float z, float footRadius)
        {
            float ground = TerrainMirror.Tropical(x, z, _tropicalConfig);
            const float e = 0.6f;
            float dx = TerrainMirror.Tropical(x + e, z, _tropicalConfig) - TerrainMirror.Tropical(x - e, z, _tropicalConfig);
            float dz = TerrainMirror.Tropical(x, z + e, _tropicalConfig) - TerrainMirror.Tropical(x, z - e, _tropicalConfig);
            Vector3 up = Vector3.Normalize(new Vector3(-dx / (2f * e), 1f, -dz / (2f * e)));

            float hash = MathF.Abs(MathF.Sin(x * 12.9898f + z * 78.233f) * 43758.547f);
            hash -= MathF.Floor(hash);
            int variant = Math.Min((int)(hash * PALM_FOOT_VARIANTS), PALM_FOOT_VARIANTS - 1);

            //Up onto the slope: the shortest turn that carries +Y to the ground's normal
            Vector3 axis = Vector3.Cross(Vector3.Up, up);
            float tilt = MathF.Asin(MathHelper.Clamp(axis.Length(), 0f, 1f));
            Matrix slope = axis.LengthSquared() > 1e-8f ? Matrix.CreateFromAxisAngle(Vector3.Normalize(axis), tilt) : Matrix.Identity;

            Matrix world = Matrix.CreateScale(footRadius) * Matrix.CreateRotationY(hash * 61.0f) * slope
                * Matrix.CreateTranslation(new Vector3(x, ground, z));
            buckets[variant].Add(new ModelInstance(world, Vector4.Zero));
        }

        /// <summary>One variant of driftwood's length and radius at scale 1: two rolls of the planting's stream.</summary>
        internal static (float Length, float Radius) RollDriftwood(Random rng, TropicalDressingConfig dressing)
        {
            float length = dressing.DriftLength * (0.7f + 0.6f * (float)rng.NextDouble());
            return (length, dressing.DriftRadius * (0.8f + 0.5f * (float)rng.NextDouble()));
        }

        /// <summary>
        /// The driftwood at the waterline (#445), by variant, each piece laid along the sand it is on (#1447,
        /// <see cref="GroundSettling.LayAlong"/>, the rule of the forest's and the aurora's logs). ⚠ The beach falls away to the
        /// water: planted level at the height of its middle, one piece in eight had an end more than 0.1 in the air over it (200
        /// plantings: the Game rolls one a launch), the worst 0.68, more than the piece was thick. No roll is drawn for the laying,
        /// so nothing else of the beach moves with it.
        /// </summary>
        /// <param name="rng">The planting's stream.</param>
        /// <param name="config">The beach.</param>
        /// <param name="bodies">A variant's body at scale 1 (<see cref="DeadwoodMesh.Body"/>).</param>
        /// <param name="ground">The sand as it is drawn (<see cref="DrawnGround"/>).</param>
        internal static List<ModelInstance>[] PlantDriftwood(Random rng, TropicalSceneConfig config, Slab[][] bodies, Func<float, float, float> ground)
        {
            TropicalDressingConfig dressing = config.Dressing;
            float waterY = config.Water.LevelY, inner = DressingInner(dressing), outer = DressingOuter(dressing);
            var buckets = new List<ModelInstance>[bodies.Length];
            for (int m = 0; m < buckets.Length; m++) buckets[m] = new List<ModelInstance>();

            for (int i = 0; i < dressing.DriftCount; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                float r = inner + (float)rng.NextDouble() * (outer - inner);
                float cx = MathF.Cos(a) * r;
                float cz = MathF.Sin(a) * r;

                //The band the sea throws a log onto and leaves it: from a little under the waterline to a
                //couple of units above, which is the rocks' own band and for the same reason.
                float gh = TerrainMirror.Tropical(cx, cz, config);
                if (gh < waterY - 0.3f || gh > waterY + 2.2f) continue;

                //A log lies where the last wave left it, so it lies ALONG the waterline more often than
                //across it - the yaw is the tangent, scattered by about 50 degrees either way.
                float tangent = MathF.Atan2(cx, -cz);
                float yaw = tangent + ((float)rng.NextDouble() - 0.5f) * 1.8f;
                float size = 0.8f + 0.5f * (float)rng.NextDouble();

                Matrix world = Matrix.CreateScale(size)
                    * Matrix.CreateRotationY(yaw)
                    * Matrix.CreateTranslation(new Vector3(cx, gh, cz));

                //No deeper than that: the mesh has its underside a little under its own origin already (DeadwoodMesh.Spine)
                int variant = rng.Next(bodies.Length);
                buckets[variant].Add(new ModelInstance(GroundSettling.LayAlong(world, bodies[variant], 0f, ground), Vector4.Zero));
            }

            return buckets;
        }

        //The ring the beach's dressing is scattered over
        private static float DressingInner(TropicalDressingConfig dressing) => MathF.Max(dressing.MinRadius, 1f);
        private static float DressingOuter(TropicalDressingConfig dressing) => MathF.Max(dressing.MaxRadius, DressingInner(dressing) + 1f);

        private static void DisposeInstances(StaticInstances[] sets)
        {
            if (sets != null) foreach (StaticInstances set in sets) set.Dispose();
        }

        /// <summary>
        /// Disposes the palm and rock meshes and their instance buffers — called on a rebuild (a
        /// shore or config edit re-plants the scatter) and on the backdrop's own <see cref="Dispose"/>.
        /// </summary>
        private void DisposeTropical()
        {
            if (_palmMeshes != null) foreach (PalmMesh mesh in _palmMeshes) mesh?.Dispose();
            if (_palmFootMeshes != null) foreach (PalmFootMesh mesh in _palmFootMeshes) mesh?.Dispose();
            if (_tropicalScrubMeshes != null) foreach (FoliageMesh mesh in _tropicalScrubMeshes) mesh?.Dispose();
            if (_seaGrapeBuckets != null) foreach (ScatterBucket bucket in _seaGrapeBuckets) bucket.Dispose();
            if (_seaGrapeMeshes != null) foreach (MeadowShrubMesh mesh in _seaGrapeMeshes) mesh?.Dispose();
            _seaGrapeBuckets = null;
            _seaGrapeMeshes = null;
            if (_tropicalTuftMeshes != null) foreach (GrassTuftMesh mesh in _tropicalTuftMeshes) mesh?.Dispose();
            if (_tropicalDriftMeshes != null) foreach (DeadwoodMesh mesh in _tropicalDriftMeshes) mesh?.Dispose();
            if (_tropicalRockMeshes != null) foreach (RockMesh mesh in _tropicalRockMeshes) mesh?.Dispose();
            if (_tropicalMossMeshes != null) foreach (LatheMesh mesh in _tropicalMossMeshes) mesh?.Dispose();
            DisposeInstances(_palmInstances);
            DisposeInstances(_palmFootInstances);
            DisposeInstances(_tropicalRockInstances);
            DisposeInstances(_tropicalScrubInstances);
            DisposeInstances(_tropicalTuftInstances);
            DisposeInstances(_tropicalDriftInstances);
            _palmMeshes = null;
            _palmFootMeshes = null;
            _tropicalScrubMeshes = null;
            _tropicalTuftMeshes = null;
            _tropicalDriftMeshes = null;
            _tropicalRockMeshes = null;
            _tropicalMossMeshes = null;
        }

        /// <summary>The land, the bank round the island, the driftwood and the waterline's rocks: what the lagoon is drawn over.</summary>
        public override void Draw(in SceneFrame frame)
        {
            //The land first (it writes depth); the lagoon reads the bed it owns from DrawBlended
            DrawTropicalTerrain(frame);
            if (_berm != null) _plants.Draw(frame, _berm.Buckets, _tropicalConfig.Terrain.HorizonHazeDistance, detail: true, Services.FineMeshes);
            DrawAtTheWaterline(frame);
        }

        /// <summary>
        /// The lagoon over the land, the driftwood and the rocks, then what stands on dry sand alone and the flock over the water: from
        /// the first draw that writes no depth to the end (#1098).
        /// </summary>
        public override void DrawBlended(in SceneFrame frame)
        {
            //The lagoon depth-read over the bed the land owns and the wood and the rocks on it, then the scatter no planting
            //ever stands in the water (the palms, their root mats, the scrub, the grass), then the flock over the water.
            DrawTropicalWater(frame);
            DrawPalms(frame);
            DrawTropicalDressing(frame);
            Services.Birds.Draw(frame, _tropicalConfig.Birds);
        }

        /// <summary>
        /// Draws the tropical beach (#244): the grid pinned to the camera (snapped to a cell so it does
        /// not swim), carrying the sand ring, the slope under the waterline, the lagoon bed and the far
        /// shore ridge, shaded per-pixel by the current dome and shadowed by the shared cloud field.
        /// The first of the two land draws — the lagoon's water reads the depth this writes. No point
        /// lights of its own, so like the desert and the outback it sets none.
        /// </summary>
        private void DrawTropicalTerrain(in SceneFrame frame)
        {
            //The jungle before the ground it stands on, so the ground is turned away under it: the hills are its dearest pixels
            _standCamera = frame.Camera;
            _tropicalPass.Draw(frame, Services.TerrainHoleRadius, Services.FineMeshes ? _drawFarStand : null);
        }

        /// <summary>
        /// Draws the lagoon: the sea's own shader and grid (<c>Sea.fx</c> unchanged), pushed the
        /// tropical config's water values — calmer swell, turquoise body colours — over the terrain
        /// <see cref="DrawTropicalTerrain"/> just wrote. States exactly as <see cref="SeaBackdrop.Draw"/> sets
        /// them, for its own reasons: opaque and <c>CullNone</c> (one open surface,
        /// read from above and through the crests), depth-READ so anything under the surface keeps its
        /// own pixels.
        /// <para>
        /// <b>The lagoon draws through its own clone of <c>Sea.fx</c></b> (<c>_lagoonEffect</c>, #580),
        /// its water set pushed once at load by <see cref="ApplyLagoonParameters"/>. Until then the sea
        /// and the lagoon shared one effect instance, and each re-pushed its whole water set every frame
        /// so that a NumPad2/V switch, which applies no config, could not leave one scene drawing the
        /// other's water.
        /// </para>
        /// <para>
        /// The clip radius is the innermost the wiggling waterline ever reaches, less the shoulder
        /// <c>Sea.fx</c> flattens the swell over: inside it the water is under dry sand and
        /// depth-rejected anyway, so the clip exists to give the calm band a coast to die against —
        /// the surf laps onto the beach instead of breaking against a circle. The pool radius is 0:
        /// the drain's standing pool is the sea scene's own arrangement, and there is no funnel
        /// crossing this water anywhere.
        /// </para>
        /// </summary>
        private void DrawTropicalWater(in SceneFrame frame)
        {
            float clip = WaterClipRadius(_tropicalConfig);

            //The camera, the sky, the clock, the clouds and the far fade are the pass's (#580), the clip its hole
            //radius; the drain's standing pool is the sea's alone, so here it is 0
            _lagoonPoolRadius.SetValue(0f);

            //The sea's own reasoning: depth-read, not depth-write — only the open water gives the
            //depth up, and the terrain (drawn before it, opaque) still writes and owns its own.
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;

            //Premultiplied over the sand (#968): Sea.fx's shore leaves the bed showing where the water is shallow. Everywhere
            //else its alpha is 1, which the blend draws exactly as the opaque surface it was
            _lagoonPass.Draw(frame, clip, blend: BlendState.AlphaBlend);

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;

            //The rings of the balls that went in (#1361), on the water: the depth of the rocks and the driftwood, in the frame
            //before it, hides what of a ring is behind them or inside them, and the palms are drawn over it
            _splashRenderer.DrawRings(frame, _splashes, _surface, new Vector2(clip, 0f));
        }

        /// <summary>The innermost the lagoon's waterline ever reaches, and nearer the axis than this no water is drawn
        /// (<see cref="DrawTropicalWater"/>): the hollow the drain stands in lies under the lagoon's level and is dry.</summary>
        internal static float WaterClipRadius(TropicalSceneConfig config) =>
            config.Terrain.ShoreRadius - config.Terrain.CoastNoise - TROPICAL_WATERLINE_BIAS;

        /// <summary>The crowns of the balls that went into the lagoon (#1361), before or after the arena by the side they stand on.</summary>
        public override void DrawGrounded(in SceneFrame frame, GroundedPart part) =>
            _splashRenderer.DrawCrowns(frame, _splashes, _surface, part);

        /// <inheritdoc/>
        public override bool TryGetWater(out SceneWater water)
        {
            water = SceneWater.Lagoon(_tropicalConfig, _surface);
            return true;
        }

        /// <inheritdoc/>
        public override void Splash(Vector3 at, float speed, float time)
        {
            Vector2 rest = _surface.RestUnder(at.X, at.Z, time);
            _splashes.Add(new Vector3(rest.X, _tropicalConfig.Water.LevelY, rest.Y), speed, time);
        }

        /// <inheritdoc/>
        public override bool TryGetSubmerge(out SubmergeFade fade)
        {
            fade = new SubmergeFade(_tropicalConfig.Water.LevelY, SUBMERGE_FADE, _tropicalConfig.Water.WaterDeep.ToVector3(),
                Radius: WaterClipRadius(_tropicalConfig));
            return true;
        }

        //Shorter than the sea's: this water has no swell to speak of, so a ball is out of sight while its splash still stands
        private const float SUBMERGE_FADE = 1.8f;

        /// <summary>
        /// Draws the scattered palms: real 3D geometry on the acacia's path (#202), one instanced draw per
        /// mesh variant per material — a palm's leaves (the live crown, per-variant drier or greener, and the
        /// dead skirt) and its solids (the trunk, the boot and the coconuts) share the variant's per-plant
        /// matrices, both through Palm.fx's palm material (#557).
        /// Shaded from the scene's own sun and dome by <c>Palm.fx</c>, which also sways the crown on the
        /// wind off the wall clock. Opaque and depth-writing; tropical scene only, after the terrain and
        /// the water.
        /// </summary>
        private void DrawPalms(in SceneFrame frame)
        {
            ApplyPalmFrame(frame);

            for (int m = 0; m < _palmMeshes.Length; m++)
            {
                StaticInstances instances = _palmInstances[m];
                if (instances.Count == 0) continue;

                Vector3 frond = Vector3.Lerp(_palmFrondColor, _palmFrondDry, _palmDryness[m] * 0.6f);

                //The palms are the one thing here that MEANS to sway: PalmMesh bakes the weight ramp the
                //shader reads, zero along the trunk and rising to the frond tips, so the wind moves the
                //crown and never the trunk.
                float sway = _tropicalConfig.Palms.SwayStrength;

                //The leaves are single-sided and drawn UNCULLED (#557): Palm.fx turns each pixel's normal to the
                //face the camera sees, so a frond's underside is its underside rather than a copy of its top.
                //The solids after them go back to the shared culling.
                _graphicsDevice.RasterizerState = RasterizerState.CullNone;
                DrawPalmPart(_palmMeshes[m].Fronds, instances, frond, dappleStrength: 0.4f, swayStrength: sway, palmShading: 1f);
                _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
                DrawPalmPart(_palmMeshes[m].Wood, instances, _palmTrunkColor, dappleStrength: 0f, swayStrength: sway, palmShading: 1f);
            }
        }

        /// <summary>
        /// The beach's dressing (#445): the low scrub and sea grass at the tree line, through the palm effect like
        /// everything else standing on this sand. The driftwood of the same dressing is drawn before the water
        /// (<see cref="DrawDriftwood"/>).
        /// <para>
        /// ⚠ <b>None of it sways</b>, and that is not laziness about grass. <c>Palm.fx</c> reads
        /// <c>TEXCOORD0.x</c> as its sway weight, which <see cref="PalmMesh"/> bakes as a deliberate ramp
        /// from the trunk to the frond tip; every other mesh in the library puts something else there, and
        /// at the palms' strength the rocks sheared open (see <see cref="DrawTropicalRocks"/>). A still tuft
        /// beside a swaying palm is a smaller fault than a tuft that tears itself apart.
        /// </para>
        /// </summary>
        private void DrawTropicalDressing(in SceneFrame frame)
        {
            if (_tropicalScrubMeshes == null) return;

            //The scrub: sea grapes at High and Ultra (#753), the domes below them
            if (Services.FineMeshes)
                _plants.Draw(frame, _seaGrapeBuckets, _tropicalConfig.Terrain.HorizonHazeDistance, detail: true, fineMeshes: true);

            ApplyPalmFrame(frame);

            for (int m = 0; m < _tropicalScrubMeshes.Length && !Services.FineMeshes; m++)
            {
                StaticInstances instances = _tropicalScrubInstances[m];
                if (instances.Count == 0) continue;
                DrawPalmPart(_tropicalScrubMeshes[m], instances, _tropicalScrubColor, dappleStrength: 0.35f, swayStrength: 0f);
            }

            for (int m = 0; m < _tropicalTuftMeshes.Length; m++)
            {
                StaticInstances instances = _tropicalTuftInstances[m];
                if (instances.Count == 0) continue;
                DrawPalmPart(_tropicalTuftMeshes[m], instances, _tropicalTuftColor, dappleStrength: 0.25f, swayStrength: 0f);
            }

            //The palms' root mats (#754): no sway (a root does not move), no mottle
            for (int m = 0; m < _palmFootMeshes.Length; m++)
            {
                StaticInstances instances = _palmFootInstances[m];
                if (instances.Count == 0) continue;
                DrawPalmPart(_palmFootMeshes[m], instances, PALM_ROOT_COLOR, dappleStrength: 0f, swayStrength: 0f);
            }
        }

        /// <summary>
        /// What the planting stands at the waterline, before the lagoon: the driftwood (#1447) and the rocks (#1448). A part of
        /// one may be under the surface, and only what already stands in the frame is taken under the water: it writes no depth,
        /// so drawn after it a sunken part was painted whole over it, and the thing read as hanging or sitting on the lagoon.
        /// Opaque and depth-writing, still, off one push of the frame; it leaves the scene's baseline states.
        /// </summary>
        private void DrawAtTheWaterline(in SceneFrame frame)
        {
            ApplyPalmFrame(frame);
            DrawDriftwood();
            DrawTropicalRocks();
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
        }

        /// <summary>The driftwood (#445), no sway and no mottle; <see cref="DrawAtTheWaterline"/>'s.</summary>
        private void DrawDriftwood()
        {
            for (int m = 0; m < _tropicalDriftMeshes.Length; m++)
            {
                StaticInstances instances = _tropicalDriftInstances[m];
                if (instances.Count == 0) continue;
                DrawPalmPart(_tropicalDriftMeshes[m], instances, _tropicalDriftColor, dappleStrength: 0f, swayStrength: 0f);
            }
        }

        /// <summary>
        /// Draws the waterline's rocks: the stone (grey-brown, plain) and its moss cap (green, a light
        /// mottle so the moss is foliage and not paint) over the same per-plant matrices, shaded by the
        /// same <c>Palm.fx</c>. Opaque and depth-writing; <see cref="DrawAtTheWaterline"/>'s, before the lagoon.
        /// </summary>
        private void DrawTropicalRocks()
        {
            for (int m = 0; m < _tropicalRockMeshes.Length; m++)
            {
                StaticInstances instances = _tropicalRockInstances[m];
                if (instances.Count == 0) continue;

                //NO SWAY: a boulder does not move in the wind, and both of these meshes are LatheMeshes
                //whose TEXCOORD0.x runs 0..1 around the circumference — which Palm.fx reads as its sway
                //weight (see DrawPalmPart). Left at the palms' strength the stones sheared open.
                DrawPalmPart(_tropicalRockMeshes[m], instances, _tropicalStoneColor, dappleStrength: 0f, swayStrength: 0f);
                DrawPalmPart(_tropicalMossMeshes[m], instances, _tropicalMossColor, dappleStrength: 0.30f, swayStrength: 0f);
            }
        }

        /// <summary>
        /// The palm material's colours that the per-draw DiffuseColor cannot carry (#557), pushed once per config
        /// since nothing else drawn through the effect reads them. Called from the tropical parameters AND after
        /// the effect loads, because the constructor applies the config before the palm effect exists.
        /// </summary>
        private void PushPalmMaterial()
        {
            if (_palmEffect == null) return;

            PalmConfig palms = _tropicalConfig.Palms;
            _palmEffect.Parameters["AgedFrondColor"].SetValue(palms.AgedFrondColor.ToVector3());
            _palmEffect.Parameters["DeadFrondColor"].SetValue(palms.DeadFrondColor.ToVector3());
            _palmEffect.Parameters["CoconutColor"].SetValue(palms.CoconutColor.ToVector3());
        }

        /// <summary>
        /// Pushes the frame's shared palm-effect parameters — what stands at the waterline, the palms and the dressing
        /// each open with it, so the pushing lives in one place between them. The states are the acacia's: opaque, depth-writing
        /// solids wound like every lathe. The palms' leaves are the one exception, drawn unculled by
        /// <see cref="DrawPalms"/> around their own draw (#557).
        /// </summary>
        private void ApplyPalmFrame(in SceneFrame frame)
        {
            _palmViewParam.SetValue(frame.Camera.View);
            _palmProjectionParam.SetValue(frame.Camera.Projection);
            _palmSunDirectionParam.SetValue(frame.SunDirection);
            _palmSunColorParam.SetValue(frame.SunColor);
            _palmZenithParam.SetValue(frame.ZenithLinear);
            _palmHorizonParam.SetValue(frame.HorizonLinear);
            _palmCameraParam.SetValue(frame.Camera.Position);

            //The wind off the wall clock, aligned with the one the waves and the canopy ride — a beach
            //whose palms swayed against their own surf would read as two weathers.
            //
            //The sway's STRENGTH is deliberately not here: it is a per-part argument of DrawPalmPart, whose
            //doc says why (a mesh with real texture UVs would otherwise inherit the palms' own sway).
            _palmTimeParam.SetValue(frame.Time);
            _palmWindParam.SetValue(_tropicalConfig.Terrain.Wind.ToVector2());
            _palmSwaySpeedParam.SetValue(_tropicalConfig.Palms.SwaySpeed);

            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// One instanced draw through <c>Palm.fx</c> of a mesh part with its per-draw material —
        /// <see cref="SavannaBackdrop.DrawAcaciaPart"/>'s construction on the palm effect: the mesh at stream 0 and the variant's
        /// static instances (<see cref="StaticInstances"/>, uploaded once when the beach is planted) at stream 1.
        /// <para>
        /// <b><paramref name="swayStrength"/> is a per-part argument and not a per-frame one, which is
        /// #268's rock fault in one line.</b> <c>Palm.fx</c> reads the mesh's <c>TEXCOORD0.x</c> — an
        /// ordinary texture coordinate — as its sway weight, on the understanding that
        /// <see cref="PalmMesh"/> bakes a deliberate 0-along-the-trunk-to-1-at-the-frond-tip ramp there.
        /// Every other mesh drawn through this effect carries <i>real</i> UVs, and <see cref="LatheMesh"/>
        /// (which is what both a <see cref="RockMesh"/> and its moss cap are) writes
        /// <c>s / segments</c> — 0 to 1 <b>around the circumference</b>. Set once for the whole frame, the
        /// palms' own strength therefore reached the waterline rocks and swung one side of every ring at
        /// full frond-tip weight while the other side stood still: the stones did not merely drift in the
        /// wind, they sheared. Passing it per part is what makes a mesh unable to inherit a sway nobody
        /// meant it to have.
        /// </para>
        /// <para>
        /// <paramref name="palmShading"/> is the same shape for the same reason (#557): 1 turns on
        /// <c>Palm.fx</c>'s palm material, which reads <c>TEXCOORD0.y</c> as <see cref="PalmMesh.Part"/>'s code.
        /// Only a <see cref="PalmMesh"/> bakes that code, so every other mesh takes the default 0 and the plain
        /// shading it always had.
        /// </para>
        /// </summary>
        private void DrawPalmPart(IProceduralMesh mesh, StaticInstances instances, Vector3 diffuse,
            float dappleStrength, float swayStrength, float palmShading = 0f)
        {
            _palmDiffuseParam.SetValue(diffuse);
            _palmDappleParam.SetValue(dappleStrength);
            _palmSwayStrengthParam.SetValue(swayStrength);
            _palmShadingParam.SetValue(palmShading);
            _palmEffect.CurrentTechnique.Passes[0].Apply();

            InstanceBinding.Set(_graphicsDevice, mesh.VertexBuffer, 0, instances.Buffer, 0);
            _graphicsDevice.Indices = mesh.IndexBuffer;
            _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount, instances.Count);
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //Out over the lagoon to the far shore's ring: the tropical scene is three bands — sand,
            //turquoise water, green shore — and a look across all three is what it is.
            //
            //⚠ OVER THE PALM TOPS, NOT AMONG THEM (#555). This stood at 8 degrees while the palms were
            //12 units tall, which put the lens a little above their crowns. At 22 units the crowns reach
            //some twenty over the sand, right where an 8-degree lens stands 2.1 stand-offs out — in the
            //middle of the palm ring — so the tour opened inside a grove. 20 degrees rides over the
            //tallest crown at that radius and keeps all three bands, with the palm tops in the foreground.
            viewpoint = new SceneViewpoint(
                SceneRenderer.AtBearing(bearing, _tropicalConfig.Terrain.RingRadius, _tropicalConfig.Water.LevelY + 6f),
                2.1f, 20f, 0f, "the lagoon");
            return true;
        }

        /// <inheritdoc/>
        public override IEnumerable<Effect> ShadowReceivers
        {
            get
            {
                //The sand and the palms standing on it
                yield return _tropicalEffect;
                yield return _palmEffect;
                yield return _plants.Effect; //the bank round the island (#646)
            }
        }

        //The height the sun's map holds over the sand
        private const float SHADOW_ABOVE = 28f;

        /// <inheritdoc/>
        public override bool TryShadowFit(out float groundY, out float below, out float above)
        {
            groundY = _tropicalConfig.Terrain.LevelY;
            //What casts is the palms and the beach's scatter, and the palms are the tallest of it; the hills stand past the map
            below = SHADOW_ABOVE * 0.5f;
            above = SHADOW_ABOVE;
            return true;
        }

        /// <summary>The palms and the waterline's rocks cast: a beach is palm shadows on sand.</summary>
        public override bool HasShadowCasters => true;

        /// <summary>
        /// The beach's own casters (#471): the palms and the waterline's rocks, through <c>Palm.fx</c>'s
        /// <c>ShadowCaster</c> — the same draws <see cref="DrawPalms"/> and <see cref="DrawTropicalRocks"/>
        /// make, with the technique swapped, so a frond's shadow is cut from the frond and not from a
        /// stand-in. Palm shadows on sand are what a beach looks like, which is why this scene has casters of
        /// its own at all while the desert and the outback make do with the island's.
        /// <para>
        /// ⚠ <b>The sway is one frame stale here.</b> The map is drawn before the scene, so the wind's clock
        /// on the effect (<c>PalmTime</c>, the wind and its speed) is still the previous frame's — only the
        /// per-draw sway strength is set below. At the beach's sway speed that is under a hundredth of a
        /// radian of phase, which moves a frond tip by a fraction of a millimetre; re-pushing this frame's
        /// clock would mean handing this method a <see cref="SceneFrame"/> it otherwise has no use for.
        /// </para>
        /// <para>
        /// The map's matrix is stated here, as the acacia's caster states it. Until just after #580 it was not: this never
        /// set <c>ShadowViewProjection</c> on <c>Palm.fx</c>, so the palms and rocks cast through whatever the receivers'
        /// push had left there — the previous frame's map — and on a moving camera the beach's shadows lagged the map by
        /// a frame's snap. Found when the draw moved into this class.
        /// </para>
        /// </summary>
        public override void DrawShadowCasters(Matrix shadowViewProjection)
        {
            //The bank round the island (#646), and the sea grapes' leaves at High and Ultra (#753; the domes never cast)
            if (_berm != null) _plants.DrawShadowCasters(shadowViewProjection, _berm.Buckets, Services.FineMeshes);
            if (_seaGrapeBuckets != null && Services.FineMeshes) _plants.DrawShadowCasters(shadowViewProjection, _seaGrapeBuckets, fineMeshes: true);

            if (_palmMeshes == null) return;

            _palmEffect.CurrentTechnique = _palmShadowTechnique;
            _palmShadowViewProjection.SetValue(shadowViewProjection);

            for (int m = 0; m < _palmMeshes.Length; m++)
            {
                StaticInstances instances = _palmInstances[m];
                if (instances.Count == 0) continue;

                float sway = _tropicalConfig.Palms.SwayStrength;
                DrawPalmPart(_palmMeshes[m].Fronds, instances, Vector3.Zero, dappleStrength: 0f, swayStrength: sway);
                DrawPalmPart(_palmMeshes[m].Wood, instances, Vector3.Zero, dappleStrength: 0f, swayStrength: sway);
            }

            if (_tropicalRockMeshes != null)
            {
                for (int m = 0; m < _tropicalRockMeshes.Length; m++)
                {
                    StaticInstances instances = _tropicalRockInstances[m];
                    if (instances.Count == 0) continue;

                    //No sway, for the reason DrawTropicalRocks gives: these are lathe meshes whose TEXCOORD0.x
                    //is a circumference, which this shader reads as its sway weight. At the palms' strength
                    //the stones shear open — and a sheared stone casts a sheared shadow.
                    DrawPalmPart(_tropicalRockMeshes[m], instances, Vector3.Zero, dappleStrength: 0f, swayStrength: 0f);
                }
            }

            _palmEffect.CurrentTechnique = _palmTechnique;
        }

        /// <inheritdoc/>
        public override bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = _tropicalEffect;
            mirror = (x, z) => TerrainMirror.Tropical(x, z, _tropicalConfig);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            //The sand as the grid draws it under the drift against the drum, the far shore round the lagoon, and the palms'
            //trunks and the waterline's rocks (#1345). The lagoon's bed is not in it: a ball that meets the water goes under and
            //is gone (#1361, TryGetWater)
            solids = SceneSolids.Tropical(_tropicalConfig, BERM_SEED + Services.SeedOffset).With(null, _solidCylinders, null);
            return true;
        }

        /// <summary>Frees the planting and the lagoon's clone; the grids are the cache's and the other effects the content manager's.</summary>
        public override void Dispose()
        {
            DisposeTropical();
            _lagoonEffect?.Dispose();
            _splashRenderer?.Dispose();
            _farStand?.Dispose();
            _farStand = null;
            _berm?.Dispose();
            _berm = null;
        }
    }
}
