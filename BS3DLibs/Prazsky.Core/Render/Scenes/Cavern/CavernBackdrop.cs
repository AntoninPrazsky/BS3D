using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using System;
using System.Threading.Tasks;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The cavern (#958): an irregular limestone hall over a still black lake, every surface of it real geometry
    /// (<see cref="CavernChamber"/>, <see cref="CavernGeometry"/>) shaded by <c>Cavern.fx</c>. The hall is built on a
    /// worker thread when a host first selects the scene (<see cref="Prepare"/>), and each detail's arrays when that detail
    /// is first wanted; the buffers are made from them on the frame thread and the arrays let go. Under supersampling it is shaded at the display's resolution into a multisampled
    /// target of its own and scaled up, the formations' depth then written into the scene's own target where one can stand
    /// in front of the arena. See "The cavern" in docs/scenes.md.
    /// </summary>
    internal sealed class CavernBackdrop : Backdrop
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CavernSceneConfig _config = new();
        private readonly int _seed;
        private Task<CavernChamber> _chamberBuild;

        //The hall's outline for a host's physics (#1344, CavernSolids), built off the frame behind the hall itself
        private Task<SceneSolids> _solidsBuild;
        private CavernChamber _chamber;
        private Task<CavernMeshes.Arrays> _fineBuild, _coarseBuild;
        private CavernMeshes _fine, _coarse;

        //The beams a won level sends from crystal to crystal and the fireflies it sets off (#1402, CavernBeams, CavernSwarm): the
        //same at every detail, an ordinary show's at the front of each buffer
        private Task<(CavernBeamVertex[] Vertices, int[] Indices, int Ordinary)> _beamsBuild;
        private Task<(CavernFlyVertex[] Vertices, int[] Indices, int Ordinary)> _swarmBuild;
        private CavernMeshes.Mesh _beams, _swarm;
        private int _ordinaryBeams, _ordinaryFlies;

        private readonly Effect _effect;
        private readonly EffectTechnique _rock, _rockReduced, _rockMirrored, _formation, _formationReduced, _formationMirrored,
            _dripstone, _dripstoneMirrored,
            _crystal, _crystalMirrored, _glowworm, _shaft, _beam, _fly, _depth;
        private readonly EffectParameter _viewProjection, _cameraPosition, _time, _viewportSize, _lightPosition, _lightColor,
            _lightCount, _reflection, _reflectionAvailable, _glowwormPixels, _glowwormLevel, _glowwormTurn, _crystalFlare, _showSeconds, _beamLevel;

        private const int MAX_LIGHTS = 12;
        private readonly Vector4[] _lightPositions = new Vector4[MAX_LIGHTS];
        private readonly Vector4[] _lightColors = new Vector4[MAX_LIGHTS];

        /// <summary>A cluster's light reaches this far, scaled by its size; the inverse square has done most of its work by then.</summary>
        private const float LIGHT_RANGE = 150f;

        /// <summary>A cluster's light, at the shader's own falloff scale, over its colour: the pool on the rock round it.</summary>
        private const float LIGHT_INTENSITY = 3.4f;

        /// <summary>A glowworm's radius on the screen, in pixels at 1080 lines (#507: a point stays about a pixel and a half wide).</summary>
        internal const float GLOWWORM_PIXELS = 1.6f;

        //The mirrored hall the lake reflects, half the bound target's size each way: a reflection on a rippled lake is
        //never sharper than that, and it is a quarter of the pixels
        private RenderTarget2D _reflectionTarget;
        private readonly RenderTargetBinding[] _bound = new RenderTargetBinding[8];

        //The balls that fall into the lake (#1361): the crowns by Breakers.fx, the rings by this effect, which has the mirror
        private readonly WaterSplashes _splashes = new();
        private readonly SplashRenderer _splashRenderer;
        private readonly EffectTechnique _ring;
        private readonly EffectParameter _splashRegisters;
        private readonly Vector4[] _splashesDrawn = new Vector4[WaterSplashes.CAPACITY * SplashRenderer.SPLASH_REGISTERS];

        private bool _fullDetail = true;
        private bool _wroteSceneDepth;
        private CavernMeshes _drawn;

        //The formations' depth (#755): the box round the arena the pass is scissored to
        private const float ARENA_BOUND_RADIUS = ArenaIsland.RADIUS + 4f;
        private const float ARENA_BOUND_BOTTOM = ArenaIsland.FUNNEL_BOTTOM_Y - 1f;
        private const float ARENA_BOUND_TOP = 40f;
        private static readonly RasterizerState SCISSORED = new() { CullMode = CullMode.None, ScissorTestEnable = true };
        private static readonly BlendState DEPTH_ONLY = new() { ColorWriteChannels = ColorWriteChannels.None };

        //A crystal keeps what is behind it by its transmittance and adds its own light: One, SourceAlpha. The alpha the
        //scene target carries is left as it was
        private static readonly BlendState CRYSTAL_BLEND = new()
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.SourceAlpha,
            AlphaSourceBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.One,
        };

        private static readonly BlendState ADDITIVE = new()
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            AlphaSourceBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.One,
        };

        /// <summary>Loads the effect, caches its parameters and pushes the config at it. The hall is not built yet.</summary>
        public CavernBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            _graphicsDevice = services.GraphicsDevice;
            _effect = content.Load<Effect>("Shaders/Cavern");

            _rock = _effect.Techniques["Rock"];
            _rockReduced = _effect.Techniques["RockReduced"];
            _rockMirrored = _effect.Techniques["RockMirrored"];
            _formation = _effect.Techniques["Formation"];
            _formationReduced = _effect.Techniques["FormationReduced"];
            _formationMirrored = _effect.Techniques["FormationMirrored"];
            _dripstone = _effect.Techniques["Dripstone"];
            _dripstoneMirrored = _effect.Techniques["DripstoneMirrored"];
            _crystal = _effect.Techniques["Crystal"];
            _crystalMirrored = _effect.Techniques["CrystalMirrored"];
            _glowworm = _effect.Techniques["Glowworm"];
            _shaft = _effect.Techniques["Shaft"];
            _beam = _effect.Techniques["Beam"];
            _fly = _effect.Techniques["Firefly"];
            _depth = _effect.Techniques["Depth"];

            _viewProjection = _effect.Parameters["ViewProjection"];
            _cameraPosition = _effect.Parameters["CameraPosition"];
            _time = _effect.Parameters["CavernTime"];
            _viewportSize = _effect.Parameters["ViewportSize"];
            _lightPosition = _effect.Parameters["LightPosition"];
            _lightColor = _effect.Parameters["LightColor"];
            _lightCount = _effect.Parameters["LightCount"];
            _reflection = _effect.Parameters["Reflection"];
            _reflectionAvailable = _effect.Parameters["ReflectionAvailable"];
            _glowwormPixels = _effect.Parameters["GlowwormPixels"];
            _glowwormLevel = _effect.Parameters["GlowwormLevel"];
            _glowwormTurn = _effect.Parameters["GlowwormTurn"];
            _crystalFlare = _effect.Parameters["CrystalFlare"];
            _showSeconds = _effect.Parameters["ShowSeconds"];
            _beamLevel = _effect.Parameters["BeamLevel"];

            ApplyParameters();

            _ring = _effect.Techniques["Ring"];
            _splashRegisters = _effect.Parameters["Splashes"];
            _splashRenderer = new SplashRenderer(_graphicsDevice, content, SPLASH_WHITE, SPLASH_HAZE_DISTANCE);

            _seed = services.SeedOffset;
        }

        /// <summary>
        /// Starts building the hall on a worker thread, and the arrays of the detail the renderer draws now, if they are not
        /// built or building: a host calls it when it selects the scene (<see cref="SceneRenderer.Prepare"/>), and every
        /// query that needs the hall calls it too. Nothing is built for a launch that never shows the cavern.
        /// </summary>
        public override void Prepare()
        {
            if (_chamberBuild == null)
            {
                CavernSceneConfig config = _config;
                int seed = _seed;
                _chamberBuild = Task.Run(() =>
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var chamber = new CavernChamber(config, seed);
                    Console.WriteLine($"[cavern] hall placed off the frame in {clock.ElapsedMilliseconds} ms: {chamber.Stalactites.Count} stalactites, " +
                        $"{chamber.Stalagmites.Count} stalagmites, {chamber.Columns.Count} columns, {chamber.Clusters.Count} crystal clusters, " +
                        $"{chamber.Glowworms.Count} glowworms");
                    return chamber;
                });

                _solidsBuild = _chamberBuild.ContinueWith(placed =>
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    SceneSolids solids = CavernSolids.Build(placed.Result);
                    Console.WriteLine($"[cavern] outline built off the frame in {clock.ElapsedMilliseconds} ms: {solids.Triangles.Length / 3} triangles");
                    return solids;
                }, TaskScheduler.Default);

                _beamsBuild = _chamberBuild.ContinueWith(placed =>
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var beams = CavernBeams.Join(placed.Result);
                    int ordinary = CavernBeams.OrdinaryCount(beams);
                    Console.WriteLine($"[cavern] {ordinary} beams joined off the frame in {clock.ElapsedMilliseconds} ms, {beams.Count} for a finished chapter");
                    (CavernBeamVertex[] vertices, int[] indices) = CavernBeams.Build(beams);
                    return (vertices, indices, ordinary);
                }, TaskScheduler.Default);

                _swarmBuild = _chamberBuild.ContinueWith(placed =>
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var flies = CavernSwarm.Release(placed.Result);
                    int ordinary = CavernSwarm.OrdinaryCount(flies);
                    Console.WriteLine($"[cavern] {ordinary} fireflies' flights laid off the frame in {clock.ElapsedMilliseconds} ms, {flies.Count} for a finished chapter");
                    (CavernFlyVertex[] vertices, int[] indices) = CavernSwarm.Build(flies);
                    return (vertices, indices, ordinary);
                }, TaskScheduler.Default);
            }

            StartDetail(Services.FineMeshes);
        }

        /// <summary>
        /// The hall's rock as a ball meets it (#1344, <see cref="CavernSolids"/>): built off the frame with the hall, so a
        /// level that starts once the scene has been on screen a moment finds it made. <b>One that starts before then
        /// waits for it here</b> (a scripted launch straight into a level; about half a second on the desktop), as
        /// <see cref="Chamber"/> does.
        /// </summary>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            Prepare();
            solids = _solidsBuild.GetAwaiter().GetResult();
            return true;
        }

        //The arrays of one detail, built off the frame once the hall is placed; null once their buffers are made. Asked every
        //frame (Meshes), so the lambda lives in BuildDetail: a lambda here captured the parameter, and C# makes a captured
        //parameter's closure on entry to the method, before the return - 48 B a frame for a build long since started
        private void StartDetail(bool fine)
        {
            if (fine ? (_fine != null || _fineBuild != null) : (_coarse != null || _coarseBuild != null)) return;

            Task<CavernMeshes.Arrays> build = BuildDetail(_chamberBuild, fine);
            if (fine) _fineBuild = build;
            else _coarseBuild = build;
        }

        private static Task<CavernMeshes.Arrays> BuildDetail(Task<CavernChamber> chamberBuild, bool fine)
        {
            CavernGeometry.Detail detail = fine ? CavernGeometry.Detail.Fine : CavernGeometry.Detail.Coarse;
            return chamberBuild.ContinueWith(placed =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                CavernMeshes.Arrays arrays = CavernMeshes.Arrays.Build(placed.Result, detail);
                int formations = (detail.Dripstone ? arrays.Dripstone.Indices : arrays.Formations.Indices).Length / 3;
                Console.WriteLine($"[cavern] {(fine ? "fine" : "coarse")} meshes built off the frame in {clock.ElapsedMilliseconds} ms: " +
                    $"rock {arrays.Rock.Vertices.Length} vertices, formations {formations} triangles");
                return arrays;
            }, TaskScheduler.Default);
        }

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Cavern;

        /// <inheritdoc/>
        public override SceneConfig Config => _config;

        /// <summary>True: under supersampling the hall is shaded at the display's resolution, into a multisampled target
        /// with a depth buffer, and scaled up — see <see cref="SceneRenderer"/>'s <c>DrawBackdropAtDisplayResolution</c>.</summary>
        public override bool DrawsAtDisplayResolution => true;

        /// <summary>Four samples: the formations' silhouettes keep the edges supersampling would have given them.</summary>
        public override int DisplayResolutionMultiSampleCount => 4;

        /// <inheritdoc/>
        public override bool DisplayResolutionDepth => true;

        /// <summary>The hall, waiting for its placement if it has not finished (and starting it if no host has).</summary>
        public CavernChamber Chamber
        {
            get
            {
                if (_chamber == null)
                {
                    Prepare();
                    _chamber = _chamberBuild.GetAwaiter().GetResult();
                }
                return _chamber;
            }
        }

        /// <inheritdoc/>
        public override void OnDetailChanged(float sceneDetail) => _fullDetail = sceneDetail > 0.5f;

        /// <summary>
        /// The layers drawn (#1029): a measurement dial (<see cref="SceneRenderer.CavernLayers"/>, the Testbed's <c>cavern=</c>),
        /// <see cref="CavernLayer.All"/> for every other caller. Each layer is drawn or not on the next frame; nothing carries.
        /// </summary>
        public CavernLayer Layers { get; set; } = CavernLayer.All;

        //The vault over the points asked about (#896): each host asks over the four corners of each plate it hangs, every
        //frame, and the answer is a march through the shell, so the last few are kept (x, the vault's height, z)
        private readonly Vector3[] _roofs = new Vector3[8];
        private int _roofCount, _roofNext;

        /// <summary>
        /// The vault straight over (<paramref name="x"/>, <paramref name="z"/>) (#896, <see cref="CavernChamber.VaultHeight"/>):
        /// infinity until the hall has been placed, which happens off the frame, so nothing here waits for it.
        /// </summary>
        public override float RoofAbove(float x, float z)
        {
            if (_chamber == null)
            {
                if (_chamberBuild == null || !_chamberBuild.IsCompletedSuccessfully) return float.PositiveInfinity;
                _chamber = _chamberBuild.Result;
            }

            for (int i = 0; i < _roofCount; i++)
                if (_roofs[i].X == x && _roofs[i].Z == z) return _roofs[i].Y;

            float y = _chamber.VaultHeight(x, z);
            _roofs[_roofNext] = new Vector3(x, y, z);
            _roofNext = (_roofNext + 1) % _roofs.Length;
            _roofCount = Math.Min(_roofCount + 1, _roofs.Length);
            return y;
        }

        private void ApplyParameters()
        {
            CavernRockConfig rock = _config.Rock;
            _effect.Parameters["RockColor"].SetValue(rock.RockColor.ToVector3());
            _effect.Parameters["CalciteColor"].SetValue(rock.CalciteColor.ToVector3());
            _effect.Parameters["FogColor"].SetValue(rock.FogColor.ToVector3());
            _effect.Parameters["FogDensity"].SetValue(rock.FogDensity);
            _effect.Parameters["AmbientTop"].SetValue(_config.Lighting.SkyAmbient.ToVector3() * 2.2f);

            CavernWaterConfig water = _config.Water;
            _effect.Parameters["WaterLevelY"].SetValue(water.LevelY);
            _effect.Parameters["WaterDeepColor"].SetValue(water.DeepColor.ToVector3());
            _effect.Parameters["WaterAbsorption"].SetValue(water.Absorption);
            _effect.Parameters["WaterGlowColor"].SetValue(water.GlowColor.ToVector3());
            _effect.Parameters["RippleStrength"].SetValue(water.RippleStrength);
            _effect.Parameters["RippleScale"].SetValue(water.RippleScale);
            _effect.Parameters["RippleSpeed"].SetValue(water.RippleSpeed);
            _effect.Parameters["MistColor"].SetValue(water.MistColor.ToVector3());
            _effect.Parameters["MistDensity"].SetValue(water.MistDensity);
            _effect.Parameters["MistHeight"].SetValue(water.MistHeight);

            CavernAirConfig air = _config.Air;
            _effect.Parameters["GlowwormColor"].SetValue(air.GlowwormColor.ToVector3());
            _effect.Parameters["ShaftColor"].SetValue(air.ShaftColor.ToVector3());
            _effect.Parameters["ShaftStrength"].SetValue(air.ShaftStrength);

            CavernCrystalConfig crystals = _config.Crystals;
            _effect.Parameters["CrystalColorA"].SetValue(crystals.ColorA.ToVector3());
            _effect.Parameters["CrystalColorB"].SetValue(crystals.ColorB.ToVector3());
            _effect.Parameters["CrystalEmission"].SetValue(crystals.Emission);
            _effect.Parameters["CrystalPulseSpeed"].SetValue(crystals.PulseSpeed);
        }

        //The shafts come out of the hall's build, so they are pushed once it is in
        private bool _chamberPushed;

        private void PushChamber(CavernChamber chamber)
        {
            var source = new Vector4[2];
            var direction = new Vector4[2];
            for (int s = 0; s < 2; s++)
            {
                if (s < chamber.Shafts.Count)
                {
                    CavernShaft shaft = chamber.Shafts[s];
                    source[s] = new Vector4(shaft.Source, shaft.Radius);
                    direction[s] = new Vector4(shaft.Direction, shaft.Length);
                }
                else
                {
                    source[s] = new Vector4(0f, -1000f, 0f, 1f);
                    direction[s] = new Vector4(0f, -1f, 0f, 1f);
                }
            }
            _effect.Parameters["ShaftSource"].SetValue(source);
            _effect.Parameters["ShaftDirection"].SetValue(direction);
            _chamberPushed = true;
        }

        /// <summary>
        /// The glow of a cluster that flares in the celebration of a won level (#1402), whatever its breath was, against a
        /// breath's top of 1. <c>Cavern.fx</c>'s too.
        /// </summary>
        internal const float CRYSTAL_FLARE = 3.2f;

        /// <summary>The celebration's second, 0 with none on.</summary>
        private float Show => Services.Celebration.RunsIn(SceneKind.Cavern) ? Services.Celebration.Seconds : 0f;

        //The choreography of the show that is on, or of an ordinary win's with none, which is at rest at 0
        private CavernCelebration Lit => new(Services.Celebration.Grand);

        /// <inheritdoc/>
        public override float CelebrationSeconds(bool grand) => new CavernCelebration(grand).Length;

        /// <inheritdoc/>
        public override CelebrationCue[] CelebrationCues(bool grand) => grand ? GRAND_CUES : CUES;

        //When the show sounds: the crystals ring as they flare and the swarm is heard as it leaves, and both once more with a
        //finished chapter's second wave
        private static readonly CelebrationCue[] CUES =
        {
            new(0f, CelebrationSound.CrystalRing),
            new(SWARM_CUE_SECONDS, CelebrationSound.SwarmRise),
        };

        private static readonly CelebrationCue[] GRAND_CUES =
        {
            CUES[0], CUES[1],
            new(CavernCelebration.WAVE_SECONDS, CelebrationSound.CrystalRing),
            new(CavernCelebration.WAVE_SECONDS + SWARM_CUE_SECONDS, CelebrationSound.SwarmRise),
        };

        //How long after the ring the swarm is heard: near half of it is in the air by then, and the strike of the ring is over
        private const float SWARM_CUE_SECONDS = 0.5f;

        /// <summary>
        /// The breath of cluster <paramref name="index"/> at <paramref name="time"/>, and its flare: <c>Cavern.fx</c>'s
        /// <c>CrystalPulse</c> with the same phase the cluster's prisms carry (<see cref="CavernGeometry.BuildCrystals"/>), so
        /// the light a cluster throws swells with the glow in its prisms.
        /// </summary>
        private float Pulse(CavernCluster cluster, int index, float time) =>
            ClusterPulse(_config.Crystals, cluster, index, time, Lit.Flare(Show));

        /// <summary>The breath of cluster <paramref name="index"/> at <paramref name="time"/> on <paramref name="crystals"/>' speed
        /// (<see cref="Pulse"/>): the Potato path's lamps take it too, and never a flare.</summary>
        internal static float ClusterPulse(CavernCrystalConfig crystals, CavernCluster cluster, int index, float time, float flare = 0f) =>
            CrystalPulse(time * crystals.PulseSpeed + cluster.Phase + index * 0.37f, flare);

        //CrystalPulse in Cavern.fx, term for term: raised in one of the two alone, the crystals would flare and the cave not
        private static float CrystalPulse(float turn, float flare)
        {
            float beat = 0.5f + 0.5f * MathF.Sin(turn);
            return MathHelper.Lerp(0.65f + 0.35f * beat * beat, CRYSTAL_FLARE, flare);
        }

        /// <summary>A cluster's colour (linear), on the cyan-magenta axis at its hue.</summary>
        public Vector3 ClusterColor(CavernCluster cluster) => ClusterColorOf(_config.Crystals, cluster);

        /// <summary>A cluster's colour (linear) on <paramref name="crystals"/>' axis, with no backdrop.</summary>
        internal static Vector3 ClusterColorOf(CavernCrystalConfig crystals, CavernCluster cluster) =>
            Vector3.Lerp(crystals.ColorA.ToVector3(), crystals.ColorB.ToVector3(), cluster.Hue);

        //The light a cluster throws is its colour paler than its glow: a crystal's light on wet stone reads as a tint, and at
        //its own saturation it painted the columns magenta and teal
        private Vector3 LightTint(CavernCluster cluster, float flare) => Paled(ClusterColor(cluster), MathHelper.Lerp(LIGHT_PALE, FLARE_PALE, flare));

        private static Vector3 Paled(Vector3 colour, float pale) =>
            Vector3.Lerp(colour, new Vector3(Vector3.Dot(colour, new Vector3(0.2126f, 0.7152f, 0.0722f))), pale);

        /// <summary>How far a cluster's light is paled towards white, and how far where it flares (#1402): brighter light
        /// brings the magenta and the teal back on the columns, so it is paler by as much.</summary>
        private const float LIGHT_PALE = 0.5f, FLARE_PALE = 0.78f;

        private void PushLights(CavernChamber chamber, float time)
        {
            float flare = Lit.Flare(Show);
            int count = Math.Min(chamber.Clusters.Count, MAX_LIGHTS);
            for (int k = 0; k < count; k++)
            {
                CavernCluster cluster = chamber.Clusters[k];
                float range = LIGHT_RANGE * cluster.Size;
                _lightPositions[k] = new Vector4(cluster.LightPosition, 1f / (range * range));
                Vector3 colour = LightTint(cluster, flare) * (LIGHT_INTENSITY * cluster.Size * cluster.Size * Pulse(cluster, k, time) * _config.Crystals.WallLight);
                _lightColors[k] = new Vector4(colour, 0f);
            }
            _lightPosition.SetValue(_lightPositions);
            _lightColor.SetValue(_lightColors);
            _lightCount.SetValue(count);
        }

        //The buffers for the detail the renderer draws now. Its arrays are waited for if they are the only ones there are; if
        //the other detail is already up (a tier changed mid-session), that one is drawn until these are ready, so a change of
        //tier is never a hitch. Arrays are let go once they are buffers.
        private CavernMeshes Meshes()
        {
            CavernChamber chamber = Chamber;
            if (!_chamberPushed) PushChamber(chamber);

            bool fine = Services.FineMeshes;
            StartDetail(fine);
            CavernMeshes wanted = fine ? _fine : _coarse;
            if (wanted != null) return wanted;

            Task<CavernMeshes.Arrays> build = fine ? _fineBuild : _coarseBuild;
            CavernMeshes other = fine ? _coarse : _fine;
            if (other != null && !build.IsCompleted) return other;

            var meshes = new CavernMeshes(_graphicsDevice, build.GetAwaiter().GetResult());
            if (fine) { _fine = meshes; _fineBuild = null; }
            else { _coarse = meshes; _coarseBuild = null; }
            return meshes;
        }

        /// <summary>
        /// Draws the hall: first the mirrored hall into the lake's reflection, then the formations and the rock (opaque,
        /// writing depth), the crystals over them (translucent), the glowworms, the shafts and a celebration's beams and
        /// fireflies (added). Everything animated runs off the frame's wall-clock time, so the cave keeps living while the
        /// simulation is paused, and the celebration off its own clock.
        /// </summary>
        public override void Draw(in SceneFrame frame)
        {
            CavernMeshes meshes = Meshes();
            CavernChamber chamber = _chamber;
            ICamera camera = frame.Camera;
            Viewport viewport = _graphicsDevice.Viewport;

            _time.SetValue(frame.Time);
            PushLights(chamber, frame.Time);
            float show = Show;
            CavernCelebration lit = Lit;
            _crystalFlare.SetValue(lit.Flare(show));
            _showSeconds.SetValue(show);
            _beamLevel.SetValue(lit.Beams(show));
            _glowwormLevel.SetValue(lit.Worms(show));
            _glowwormTurn.SetValue(lit.WormsTurn(show));

            //Low gives the mirror up (its reduced program, SceneDetail): the lake reads a dark ramp and the clusters' glints
            int splashes = GatherSplashes(chamber, camera.Position, frame.Time);
            bool mirrored = _fullDetail && (Layers & CavernLayer.Reflection) != 0 && DrawReflection(meshes, chamber, camera, viewport, splashes);
            _reflectionAvailable.SetValue(mirrored ? 1f : 0f);
            if (mirrored) _reflection.SetValue(_reflectionTarget);

            //The display-resolution target comes back from the reflection pass discarded: its depth is cleared again here.
            //The scene target in the direct path was cleared by its host and keeps what it holds across the switch
            //(PreserveContents), so nothing is cleared there
            if (mirrored && Services.ShadingAtDisplayResolution)
                _graphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Black, 1f, 0);

            _viewProjection.SetValue(camera.View * camera.Projection);
            _cameraPosition.SetValue(camera.Position);
            _viewportSize.SetValue(new Vector2(viewport.Width, viewport.Height));
            _glowwormPixels.SetValue(GLOWWORM_PIXELS * viewport.Height / 1080f);

            //The sculpted formations have their own program (#1460). Asked of the mesh, not of the tier: the other detail's mesh
            //is drawn until a changed tier's own is ready
            EffectTechnique formation = meshes.Dripstone ? _dripstone : _fullDetail ? _formation : _formationReduced;
            DrawHall(meshes, _fullDetail ? _rock : _rockReduced, formation, _crystal,
                RasterizerState.CullCounterClockwise);

            if (splashes > 0)
            {
                DrawRings(splashes);
                _splashRenderer.DrawCrowns(camera.View, camera.Projection, camera.Position, _splashesDrawn, splashes, _config.Rock.FogColor.ToVector3());
            }

            _wroteSceneDepth = !Services.ShadingAtDisplayResolution;
            _drawn = meshes;

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// False, the one scene where the argument fails: the hall is always drawn before the island (#1098). Drawn directly into
        /// the frame, its crystals blend and write depth, so what stands behind one has to be in the frame before it -
        /// the hall behind the island included. (Under supersampling the hall is shaded into its own target and laid over
        /// the frame with the depth test off, where the island's depth would change no pixel; the answer is the scene's,
        /// and holds for both.)
        /// </summary>
        public override bool FollowsIslandDepth => false;

        private void DrawHall(CavernMeshes meshes, EffectTechnique rock, EffectTechnique formation, EffectTechnique crystal, RasterizerState cull)
        {
            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = cull;

            //The formations first: they stand in front of the shell, so the shell's pixels behind them are rejected by the
            //depth test before they are shaded
            if (meshes.Formations != null && (Layers & CavernLayer.Formations) != 0)
            {
                _effect.CurrentTechnique = formation;
                _effect.CurrentTechnique.Passes[0].Apply();
                meshes.Formations.Draw(_graphicsDevice);
            }

            if ((Layers & CavernLayer.Rock) != 0)
            {
                _effect.CurrentTechnique = rock;
                _effect.CurrentTechnique.Passes[0].Apply();
                meshes.Rock.Draw(_graphicsDevice);
            }

            if (meshes.Crystals != null && (Layers & CavernLayer.Crystals) != 0)
            {
                //Writing depth, though they blend: the arena draws after the hall, and over a cluster it would otherwise be
                //drawn through it (a nearer prism of the same cluster drawn later still blends over a farther one)
                _graphicsDevice.BlendState = CRYSTAL_BLEND;
                _graphicsDevice.DepthStencilState = DepthStencilState.Default;
                _effect.CurrentTechnique = crystal;
                _effect.CurrentTechnique.Passes[0].Apply();
                meshes.Crystals.Draw(_graphicsDevice);
            }

            _graphicsDevice.BlendState = ADDITIVE;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            if (meshes.Glowworms != null && (Layers & CavernLayer.Glowworms) != 0)
            {
                _effect.CurrentTechnique = _glowworm;
                _effect.CurrentTechnique.Passes[0].Apply();
                meshes.Glowworms.Draw(_graphicsDevice);
            }

            if (meshes.Shafts != null && _config.Air.ShaftStrength > 0f && (Layers & CavernLayer.Shafts) != 0)
            {
                _effect.CurrentTechnique = _shaft;
                _effect.CurrentTechnique.Passes[0].Apply();
                meshes.Shafts.Draw(_graphicsDevice);
            }

            //The beams of a won level and its fireflies (#1402), here and in the mirror's pass alike, which is what puts them in the
            //lake. Drawn with the hall they are behind the arena, and are only ever there: CavernBeams.KEEP_OFF, CavernSwarm.OutOfTheWay
            float show = Show;
            if (show <= 0f) return;

            bool grand = Services.Celebration.Grand;
            if (show < Lit.LightsEnd && (Layers & CavernLayer.Crystals) != 0 && Beams() is CavernMeshes.Mesh beams)
            {
                _effect.CurrentTechnique = _beam;
                _effect.CurrentTechnique.Passes[0].Apply();
                beams.Draw(_graphicsDevice, grand ? beams.PrimitiveCount : _ordinaryBeams * CavernBeams.TRIANGLES_PER_BEAM);
            }

            if ((Layers & CavernLayer.Glowworms) != 0 && Swarm() is CavernMeshes.Mesh swarm)
            {
                _effect.CurrentTechnique = _fly;
                _effect.CurrentTechnique.Passes[0].Apply();
                swarm.Draw(_graphicsDevice, grand ? swarm.PrimitiveCount : _ordinaryFlies * CavernSwarm.TRIANGLES_PER_FLY);
            }
        }

        //The beams' buffer, made the first time a show wants it; null for a hall whose clusters cannot see each other
        private CavernMeshes.Mesh Beams()
        {
            if (_beamsBuild != null)
            {
                (CavernBeamVertex[] vertices, int[] indices, _ordinaryBeams) = _beamsBuild.GetAwaiter().GetResult();
                _beams = CavernMeshes.Mesh.Of(_graphicsDevice, CavernBeamVertex.Declaration, vertices, indices);
                _beamsBuild = null;
            }
            return _beams;
        }

        //And the swarm's, the same way; null for a hall with no way up to its vault
        private CavernMeshes.Mesh Swarm()
        {
            if (_swarmBuild != null)
            {
                (CavernFlyVertex[] vertices, int[] indices, _ordinaryFlies) = _swarmBuild.GetAwaiter().GetResult();
                _swarm = CavernMeshes.Mesh.Of(_graphicsDevice, CavernFlyVertex.Declaration, vertices, indices);
                _swarmBuild = null;
            }
            return _swarm;
        }

        /// <inheritdoc/>
        public override bool TryGetWater(out SceneWater water)
        {
            water = SceneWater.Lake(Chamber);
            return true;
        }

        /// <inheritdoc/>
        public override void Splash(Vector3 at, float speed, float time) =>
            _splashes.Add(new Vector3(at.X, _config.Water.LevelY, at.Z), speed, time);

        /// <inheritdoc/>
        public override bool TryGetSubmerge(out SubmergeFade fade)
        {
            fade = new SubmergeFade(_config.Water.LevelY, SUBMERGE_FADE, _config.Water.DeepColor.ToVector3());
            return true;
        }

        //Short: the lake is black a hand's depth down, and a ball seen through it any longer lit the black up from inside
        private const float SUBMERGE_FADE = 1.2f;

        /// <summary>Thrown water's own colour here, and the distance over which the cave's air takes it (about where <c>FogDensity</c>
        /// has taken as much).</summary>
        private static readonly Vector3 SPLASH_WHITE = new(0.62f, 0.70f, 0.72f);
        private const float SPLASH_HAZE_DISTANCE = 420f;

        //The live splashes, each in the light the crystals throw on it, written as both effects read them
        private int GatherSplashes(CavernChamber chamber, Vector3 lens, float time)
        {
            int count = 0;
            for (int i = 0; i < WaterSplashes.CAPACITY; i++)
            {
                if (!_splashes.IsLive(i, time)) continue;
                ref readonly WaterSplash splash = ref _splashes[i];
                if (SplashRenderer.Write(_splashesDrawn, count, splash, time - splash.Time, splash.At, Vector4.Zero, SplashLight(chamber, splash.At), lens))
                    count++;
            }
            return count;
        }

        //The light on thrown water at a point of the lake: Cavern.fx's LightStone on a white thing the light reaches from all sides, over
        //FOAM_AMBIENT_GAIN, which Breakers.fx puts back. After PushLights, whose figures it reads
        private Vector3 SplashLight(CavernChamber chamber, Vector3 at)
        {
            Vector3 light = _config.Lighting.SkyAmbient.ToVector3() * 2.2f + _config.Water.GlowColor.ToVector3() * 2f;
            for (int k = 0; k < Math.Min(chamber.Clusters.Count, MAX_LIGHTS); k++)
            {
                Vector4 lamp = _lightPositions[k], colour = _lightColors[k];
                float d2 = Vector3.DistanceSquared(new Vector3(lamp.X, lamp.Y, lamp.Z), at);
                float range = Math.Clamp(1f - d2 * lamp.W, 0f, 1f);
                light += new Vector3(colour.X, colour.Y, colour.Z) * (0.6f * range * range / (1f + d2 / (LIGHT_NEAR * LIGHT_NEAR)));
            }
            return light / FOAM_AMBIENT_GAIN;
        }

        //Cavern.fx's and Breakers.fx's own, under their names (ShaderConstantAgreementTests)
        private const float LIGHT_NEAR = 15f;
        private const float FOAM_AMBIENT_GAIN = 1.9f;

        //The rings on the lake, the mirror read again where they bend it: over the finished hall, whose depth hides them behind a rock
        private void DrawRings(int count)
        {
            _splashRegisters.SetValue(_splashesDrawn);
            _effect.CurrentTechnique = _ring;
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _splashRenderer.DrawRings(_ring, count);
        }

        /// <summary>
        /// The hall seen in the lake: the camera mirrored in the water's plane, the hall drawn through it into a target of
        /// its own (everything under the waterline clipped away), so the lake can read it at its own pixel. The winding
        /// flips in a mirror, so the culling does. False when the lens is under the water, where there is no mirror to see.
        /// </summary>
        private bool DrawReflection(CavernMeshes meshes, CavernChamber chamber, ICamera camera, Viewport viewport, int splashes)
        {
            if (camera.Position.Y <= chamber.WaterY + 0.05f) return false;

            int width = Math.Max(viewport.Width / 2, 1), height = Math.Max(viewport.Height / 2, 1);
            if (_reflectionTarget == null || _reflectionTarget.Width != width || _reflectionTarget.Height != height)
            {
                _reflectionTarget?.Dispose();
                _reflectionTarget = new RenderTarget2D(_graphicsDevice, width, height, false, SurfaceFormat.HdrBlendable,
                    DepthFormat.Depth24, 0, RenderTargetUsage.DiscardContents);
            }

            int bound = _graphicsDevice.RenderTargetCount;
            _graphicsDevice.GetRenderTargets(_bound);
            _graphicsDevice.SetRenderTarget(_reflectionTarget);
            _graphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Black, 1f, 0);

            Matrix mirror = Matrix.CreateReflection(new Plane(Vector3.Up, -chamber.WaterY));
            Vector3 eye = camera.Position;
            _viewProjection.SetValue(mirror * camera.View * camera.Projection);
            _cameraPosition.SetValue(new Vector3(eye.X, 2f * chamber.WaterY - eye.Y, eye.Z));
            _viewportSize.SetValue(new Vector2(width, height));
            _glowwormPixels.SetValue(GLOWWORM_PIXELS * height / 1080f);

            DrawHall(meshes, _rockMirrored, meshes.Dripstone ? _dripstoneMirrored : _formationMirrored, _crystalMirrored, RasterizerState.CullClockwise);

            //The crowns stand in the mirror as the hall does; a ring lies in its plane and has no reflection
            if (splashes > 0)
                _splashRenderer.DrawCrowns(mirror * camera.View, camera.Projection, new Vector3(eye.X, 2f * chamber.WaterY - eye.Y, eye.Z),
                    _splashesDrawn, splashes, _config.Rock.FogColor.ToVector3());

            //Back to what was bound. One target is every caller this has (the display-resolution target or the scene's),
            //and the one-target call allocates nothing
            if (bound == 0) _graphicsDevice.SetRenderTarget(null);
            else if (bound == 1) _graphicsDevice.SetRenderTarget(_bound[0].RenderTarget as RenderTarget2D);
            else _graphicsDevice.SetRenderTargets(_bound[..bound]);
            Array.Clear(_bound);
            return true;
        }

        /// <summary>
        /// The hall's depth (#755) in the scene's own target, when the hall was shaded into the display-resolution one and its
        /// depth stayed there: the island, the funnel, the gun and the cluster are hidden where a column, a stalactite, a
        /// stalagmite, a crystal, a rock island or the shore stands in front of them. Only for a lens out where one can (the play camera never
        /// pays), scissored to the arena's box on the screen. Drawn depth-only, colour writes off.
        /// </summary>
        public override void DrawDepth(in SceneFrame frame)
        {
            if (_wroteSceneDepth || _drawn == null) return;
            Vector3 lens = frame.Camera.Position;
            if (lens.X * lens.X + lens.Z * lens.Z < CavernChamber.ARENA_AIR_RADIUS * CavernChamber.ARENA_AIR_RADIUS) return;

            Matrix viewProjection = frame.Camera.View * frame.Camera.Projection;
            if (!TryScissorArena(viewProjection, out Rectangle scissor)) return;

            CavernMeshes meshes = _drawn;

            _viewProjection.SetValue(viewProjection);
            _graphicsDevice.BlendState = DEPTH_ONLY;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = SCISSORED;
            _graphicsDevice.ScissorRectangle = scissor;

            _effect.CurrentTechnique = _depth;
            _effect.CurrentTechnique.Passes[0].Apply();
            meshes.Formations?.Draw(_graphicsDevice);
            //The rock too: a rock island or the bed's shore stands between a lens out on the lake and the funnel (the cone
            //drew through an island from the intro's glide until it did). And the crystals: translucent in the hall, but the
            //arena draws after the hall, so without their depth an island behind a cluster was drawn over it
            meshes.Rock.Draw(_graphicsDevice);
            meshes.Crystals?.Draw(_graphicsDevice);

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// The bound target's pixels the arena's box covers, for the formations' depth pass. False when it covers none - the
        /// arena is off screen and the depth would serve nothing; the whole target when a corner stands behind the lens,
        /// where a projection says nothing useful.
        /// </summary>
        private bool TryScissorArena(Matrix viewProjection, out Rectangle scissor)
        {
            Viewport viewport = _graphicsDevice.Viewport;
            scissor = new Rectangle(0, 0, viewport.Width, viewport.Height);

            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector4 world = new(
                    (corner & 1) == 0 ? -ARENA_BOUND_RADIUS : ARENA_BOUND_RADIUS,
                    (corner & 2) == 0 ? ARENA_BOUND_BOTTOM : ARENA_BOUND_TOP,
                    (corner & 4) == 0 ? -ARENA_BOUND_RADIUS : ARENA_BOUND_RADIUS,
                    1f);
                Vector4 clip = Vector4.Transform(world, viewProjection);
                if (clip.W <= 1e-3f) return true;

                float x = clip.X / clip.W, y = clip.Y / clip.W;
                minX = MathF.Min(minX, x);
                maxX = MathF.Max(maxX, x);
                minY = MathF.Min(minY, y);
                maxY = MathF.Max(maxY, y);
            }

            minX = MathF.Max(minX, -1f);
            maxX = MathF.Min(maxX, 1f);
            minY = MathF.Max(minY, -1f);
            maxY = MathF.Min(maxY, 1f);
            if (minX >= maxX || minY >= maxY) return false;

            int left = (int)MathF.Floor((minX * 0.5f + 0.5f) * viewport.Width);
            int right = (int)MathF.Ceiling((maxX * 0.5f + 0.5f) * viewport.Width);
            int top = (int)MathF.Floor((0.5f - maxY * 0.5f) * viewport.Height);
            int bottom = (int)MathF.Ceiling((0.5f - minY * 0.5f) * viewport.Height);
            scissor = new Rectangle(left, top, right - left, bottom - top);
            return scissor.Width > 0 && scissor.Height > 0;
        }

        /// <inheritdoc/>
        public override bool TryGetLightRig(float wallClock, out SceneLightRig rig)
        {
            //Dim and cool - a cave lit by its own bioluminescence, the ground bounce carrying the lake's teal up onto the
            //island's underside
            CavernLightingConfig cavern = _config.Lighting;
            rig = new SceneLightRig(
                cavern.SkyAmbient.ToVector3(),
                cavern.GroundAmbient.ToVector3(),
                cavern.KeyTint.ToVector3(),
                cavern.BackTint.ToVector3());
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //Low over the lake, the island a silhouette against the hall's lights: everything this scene shows glows from
            //the shores and the water, and the vault reads over it
            viewpoint = new SceneViewpoint(SceneRenderer.AtBearing(bearing, 120f, _config.Water.LevelY + 6f),
                1.8f, 16f, 168f, "the lake");
            return true;
        }

        /// <summary>A cluster further from the axis than this does not light the arena.</summary>
        internal const float ARENA_LIGHT_REACH = 130f;

        /// <summary>The scene light's colour over the cluster's: the instanced effect's falloff is quadratic over its range.</summary>
        internal const float ARENA_LIGHT_STRENGTH = 1.1f;

        /// <summary>How far that light is paled towards white where its cluster flares (#1402). The arena takes a cluster's own
        /// colour at rest, and at the flare's strength the island's drum stood in one flat magenta.</summary>
        private const float ARENA_FLARE_PALE = 0.9f;

        /// <summary>
        /// The clusters whose light reaches the arena, for the scene lights on the instanced effect: those within
        /// <see cref="ARENA_LIGHT_REACH"/> of the axis, their colour on this frame's breath. Answers how many it wrote; none
        /// until the hall is built (the light is a nicety; a frame does not wait for it).
        /// </summary>
        public int ArenaLights(float time, Vector3[] position, Vector3[] colour, float[] range, int max)
        {
            float strength = _config.Crystals.ArenaLight;
            if (strength <= 0f) return 0;
            if (_chamber == null)
            {
                Prepare();
                if (!_chamberBuild.IsCompleted) return 0;
            }

            CavernChamber chamber = Chamber;
            float flare = Lit.Flare(Show);
            int count = 0;
            for (int k = 0; k < chamber.Clusters.Count && count < max; k++)
            {
                CavernCluster cluster = chamber.Clusters[k];
                Vector3 at = cluster.LightPosition;
                float distance = MathF.Sqrt(at.X * at.X + at.Z * at.Z);
                if (distance > ARENA_LIGHT_REACH) continue;
                position[count] = at;
                colour[count] = Paled(ClusterColor(cluster), ARENA_FLARE_PALE * flare) * (strength * ARENA_LIGHT_STRENGTH * Pulse(cluster, k, time));
                range[count] = distance * 1.6f + 20f;
                count++;
            }
            return count;
        }

        /// <summary>Frees the buffers and the reflection target; the effect is the content manager's.</summary>
        public override void Dispose()
        {
            _fine?.Dispose();
            _coarse?.Dispose();
            _beams?.Dispose();
            _swarm?.Dispose();
            _reflectionTarget?.Dispose();
            _splashRenderer?.Dispose();
        }
    }
}
