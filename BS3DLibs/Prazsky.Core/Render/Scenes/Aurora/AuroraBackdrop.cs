using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The aurora (#205, rebuilt from the ground up in #963): a moonlit snowfield in a boreal clearing under a great folded
    /// aurora. Owns <c>Aurora.fx</c> and everything it draws with: the two terrain grids, the planting the hosts' wood is
    /// drawn from (<see cref="Planting"/>), the snow drifted round it (<see cref="AuroraMoundMap"/>), the far stand on the
    /// hills, the arcs of the aurora and the light they throw, the Moon and its shadow, the mist, and the falling snow.
    /// See docs/scenes/aurora.md.
    /// </summary>
    internal sealed class AuroraBackdrop : Backdrop
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly AuroraSceneConfig _config = new();

        private readonly Effect _effect;
        private readonly EffectTechnique _snowFine, _snowCoarse, _snowFineReduced, _snowCoarseReduced, _stand, _sky;

        //Per-frame parameters, resolved once (BestPractices §1)
        private readonly EffectParameter _view, _projection, _viewRayBasis, _cameraPosition, _time, _originXZ, _gridCell,
            _holeRadius, _fineOriginXZ, _fineHalfExtent, _coarseOriginXZ, _auroraLightDirection, _auroraLight, _arcPlace,
            _supersample, _fogDrift;

        //The fine grid round the camera carries the snow's drifts and the mounds round the trunks as geometry; the coarse
        //one runs out to the hills and sinks under the fine one wherever it draws (see Aurora.fx's SnowVS). Neither clips.
        private const int FINE_GRID_N = 481;
        internal const float FINE_EXTENT = 360f;
        //The coarse grid reaches 900 units: the hills' last ridges, in the haze, stand on it with the far stand's tips
        //(at 600 the farthest ridge behind the cluster was the grid's own edge fading into the mist, smooth and bare)
        private const int COARSE_GRID_N = 260;
        private const float COARSE_EXTENT = 1800f;
        //How far from the middle a lens is counted on to stand with the logs lying under it (LowestDrawn): the play camera, about 31
        //out in the chapter's levels, the walk of its gun, and half a log's length to spare
        internal const float LENS_REACH = 50f;
        private readonly VertexBuffer _fineVertices, _coarseVertices;
        private readonly IndexBuffer _fineIndices, _coarseIndices;
        private readonly int _fineIndexCount, _coarseIndexCount;

        //The planting and the snow drifted round it
        private readonly ForestScatter _planting;
        private readonly AuroraMoundMap _mounds;
        private readonly Texture2D _moundTexture;

        //The far stand: two meshes of one spruce (the near ring's and the farther one's, at less detail), AuroraFarStandConfig.Count and FarCount instances of them
        private readonly StandSpruceMesh _standMesh, _standFarMesh;
        private readonly VertexBuffer _standInstances, _standFarInstances;
        private readonly StandSectors _standSectors, _standFarSectors;

        //The near ring's spires as the wood's spruces (#1163), and how near the lens StandVS puts a near-ring spire to a point
        //for its spruce to stand in its place: StandSpruces.SwapRadiusFor the tier, 0 (none) for the far ring
        private readonly StandSpruces _standSpruces;
        private readonly EffectParameter _standSwapRadius;

        //The near ring's instances again, for the frame's pick of those crossing to their spruces (#1282): copied with the share
        //their spruce has arrived by into the buffer they are drawn from, which holds as many as a lens can be within the swap of
        private readonly StandTree[] _standSpires, _standCrossing;
        private readonly DynamicVertexBuffer _standCrossingInstances;
        private readonly EffectTechnique _standCrossFade;

        //Each ring's instances lie sorted by sector of bearing round the arena's axis, and only the sectors the lens can see
        //are drawn (#1027): the rings close round the clearing, about 3 million triangles, and a lens sees a fifth of them.
        //On the reference APU at Low the two rings cost 5 ms drawn whole
        private const int STAND_SECTORS = 32;
        private readonly BoundingFrustum _standFrustum = new(Matrix.Identity);

        //The collars: the snow drifted against the foot of everything the planting stands (AuroraCollars)
        private readonly VertexBuffer _collarMesh, _collarInstances;
        private readonly IndexBuffer _collarIndices;
        private readonly int _collarPrimitives, _collarCount;
        private readonly EffectTechnique _collar, _collarReduced;
        private const int COLLAR_RINGS = 8, COLLAR_SIDES = 20;

        //The arcs, as the shader takes them: their places (brightness written per frame) and their shapes, fixed
        private const int ARCS = 3;
        private readonly Vector4[] _arcPlaces, _arcShapes, _arcBends;
        private readonly Vector3[] _arcCentres;
        private readonly int _arcCount;
        private readonly float _arcPeak;
        private readonly Vector3 _moonDirection;

        //The snow's own clone of Snow.fx (#580), its look pushed once; the flake buffer is the shared Services.Snowfall
        private readonly Effect _snowEffect;
        private readonly Snowfall.Look _snowLook;

        private float _sceneDetail = 1f;

        /// <summary>Loads the effect, takes its grids, plants the wood, bakes the drifts round it, plants the far stand and pushes the config.</summary>
        public AuroraBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            _graphicsDevice = services.GraphicsDevice;
            _effect = content.Load<Effect>("Shaders/Aurora");

            _snowFine = _effect.Techniques["AuroraSnowFine"];
            _snowCoarse = _effect.Techniques["AuroraSnowCoarse"];
            _snowFineReduced = _effect.Techniques["AuroraSnowFineReduced"];
            _snowCoarseReduced = _effect.Techniques["AuroraSnowCoarseReduced"];
            _stand = _effect.Techniques["AuroraStand"];
            _sky = _effect.Techniques["AuroraSky"];

            _view = _effect.Parameters["View"];
            _projection = _effect.Parameters["Projection"];
            _viewRayBasis = _effect.Parameters["ViewRayBasis"];
            _cameraPosition = _effect.Parameters["CameraPosition"];
            _time = _effect.Parameters["AuroraTime"];
            _originXZ = _effect.Parameters["OriginXZ"];
            _gridCell = _effect.Parameters["GridCell"];
            _holeRadius = _effect.Parameters["IslandHoleRadius"];
            _fineOriginXZ = _effect.Parameters["FineOriginXZ"];
            _fineHalfExtent = _effect.Parameters["FineHalfExtent"];
            _coarseOriginXZ = _effect.Parameters["CoarseOriginXZ"];
            _effect.Parameters["CoarseReach"].SetValue(COARSE_EXTENT * 0.5f);
            _auroraLightDirection = _effect.Parameters["AuroraLightDirection"];
            _auroraLight = _effect.Parameters["AuroraLight"];
            _arcPlace = _effect.Parameters["ArcPlace"];
            _supersample = _effect.Parameters["SupersampleFactor"];
            _fogDrift = _effect.Parameters["SceneFogDrift"];

            Services.AcquireGridMesh(FINE_GRID_N, FINE_EXTENT, out _fineVertices, out _fineIndices, out _fineIndexCount, nearFirst: true);
            Services.AcquireGridMesh(COARSE_GRID_N, COARSE_EXTENT, out _coarseVertices, out _coarseIndices, out _coarseIndexCount);

            //The wood stands on the snow before its own drifts (AuroraBase); the drifts are then baked round where it stands, and
            //its boulders seated in the snow with them
            AuroraSceneConfig config = _config;
            _planting = Plant(ForestScatterRenderer.DEFAULT_SEED + Services.SeedOffset, config, out _mounds);
            _moundTexture = new Texture2D(_graphicsDevice, AuroraMoundMap.SIZE, AuroraMoundMap.SIZE, false, SurfaceFormat.HalfVector4);
            _moundTexture.SetData(_mounds.Texels);

            _moonDirection = SceneRenderer.DirectionFromElevationAzimuth(
                Math.Clamp(config.Sky.MoonElevationDegrees, 1f, 89f), config.Sky.MoonAzimuthDegrees);

            _arcCount = Math.Min(config.Curtains.Arcs.Length, ARCS);
            _arcPlaces = new Vector4[ARCS];
            _arcShapes = new Vector4[ARCS];
            _arcBends = new Vector4[ARCS];
            _arcCentres = new Vector3[ARCS];
            float bearing = MathHelper.ToRadians(config.Curtains.BearingDegrees);
            for (int k = 0; k < _arcCount; k++)
            {
                AuroraArcConfig arc = config.Curtains.Arcs[k];
                float turn = bearing + MathHelper.ToRadians(arc.AngleDegrees);

                //Aurora.fx reads a ray's place across an arc as dir.z cos(a) - dir.x sin(a), which runs along the arc's own
                //bearing (sin turn, cos turn) when a = -turn
                _arcPlaces[k] = new Vector4(arc.Offset, -turn, arc.FoldDepth, 0f);
                _arcShapes[k] = new Vector4(arc.LowerEdge, arc.Height, arc.FoldFrequency, arc.Seed);
                _arcBends[k] = new Vector4(arc.BendDepth, arc.BendFrequency, arc.LitFrequency, 0f);
                _arcPeak += config.Curtains.Intensity * arc.Brightness;

                //Where its light comes from: the middle of the curtain, a quarter of the way up it
                Vector2 under = new Vector2(MathF.Sin(turn), MathF.Cos(turn)) * arc.Offset;
                _arcCentres[k] = Vector3.Normalize(new Vector3(under.X, arc.LowerEdge + arc.Height * 0.25f, under.Y));
            }

            _standMesh = StandSpruceMesh.Near(_graphicsDevice);
            _standFarMesh = StandSpruceMesh.Far(_graphicsDevice);
            HashSet<(int, int)> taken = TakenCells(_planting);
            (_standInstances, _standSectors) = PlantStand(_graphicsDevice, config, config.FarStand.InnerRadius, config.FarStand.NearRadius, config.FarStand.Count, 0, taken,
                out StandInstance[] nearRing, out _standSpires);
            (_standFarInstances, _standFarSectors) = PlantStand(_graphicsDevice, config, config.FarStand.NearRadius, config.FarStand.OuterRadius, config.FarStand.FarCount, 1, taken,
                out _, out _);

            //The near ring's spires as the wood's spruces, for the hosts' renderer to draw where the lens comes near (#1163):
            //handed over with the planting, which every host builds its renderer of after this
            _standSpruces = StandSprucesOf(nearRing, config, () => Services.FarDetail);
            _planting.Stand = _standSpruces;
            _standSwapRadius = _effect.Parameters["StandSwapRadius"];
            _standCrossFade = _effect.Techniques["AuroraStandCrossFade"];
            int crossing = 0;
            foreach (int most in _standSpruces.MostTaken) crossing += most;
            _standCrossing = new StandTree[crossing];
            _standCrossingInstances = new DynamicVertexBuffer(_graphicsDevice, StandTree.Declaration, Math.Max(crossing, 1), BufferUsage.WriteOnly);

            _collar = _effect.Techniques["AuroraCollar"];
            _collarReduced = _effect.Techniques["AuroraCollarReduced"];
            (_collarMesh, _collarIndices, _collarPrimitives) = BuildCollarMesh(_graphicsDevice);
            AuroraCollars.Collar[] collars = AuroraCollars.Build(_planting, config, GroundHeight);
            _collarCount = collars.Length;
            _collarInstances = new VertexBuffer(_graphicsDevice, CollarInstance.Declaration, Math.Max(_collarCount, 1), BufferUsage.WriteOnly);
            if (_collarCount > 0)
            {
                var data = new CollarInstance[_collarCount];
                for (int i = 0; i < _collarCount; i++) data[i] = new CollarInstance(collars[i].Place, collars[i].Shape);
                _collarInstances.SetData(data);
            }

            ApplyParameters();

            _snowEffect = content.Load<Effect>("Shaders/Snow").Clone();
            _snowLook = Snowfall.Prepare(_snowEffect, config.Snow);
        }

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Aurora;

        /// <inheritdoc/>
        public override SceneConfig Config => _config;

        /// <summary>Where the wood stands: the hosts' <see cref="ForestScatterRenderer"/> draws this planting, so the snow is drifted round the trees that are drawn.</summary>
        public ForestScatter Planting => _planting;

        /// <summary>
        /// The aurora's wood (#1445), the one planting its backdrop draws and a test reads: planted on the snow before its own drifts
        /// (<c>TerrainMirror.AuroraBase</c>), its logs laid along that snow as it is drawn (<see cref="LowestDrawn"/>). The mounds baked
        /// round the planting afterwards only raise the snow, so a log one of them reaches lies in it and none hangs over it.
        /// The boulders are seated last (#1453, <see cref="ForestScatter.SeatRocks"/>), in the snow with the mounds: a tail can stand higher than a
        /// boulder, which has to show over it. The mounds are of the spruces and the snags alone, so seating a boulder moves none of them.
        /// </summary>
        /// <param name="mounds">The drifts round it, baked here since the boulders are seated in them.</param>
        internal static ForestScatter Plant(int seed, AuroraSceneConfig config, out AuroraMoundMap mounds)
        {
            float Snow(float x, float z) => TerrainMirror.AuroraBase(x, z, config);
            ForestScatter planting = ForestScatterRenderer.Plant(seed, config.Terrain, Snow, (x, z) => LowestDrawn(Snow, x, z));
            AuroraMoundMap drifts = mounds = AuroraMoundMap.Bake(planting, config);

            //A boulder is held against the few vertices of the grids under it over and over: each is worked out once
            var known = new Dictionary<(float, float), float>();
            float Drifted(float x, float z)
            {
                if (!known.TryGetValue((x, z), out float y)) known[(x, z)] = y = TerrainMirror.Aurora(x, z, config, drifts);
                return y;
            }
            planting.SeatRocks(v => ForestScatterRenderer.RockSurface(config.Terrain.Rocks, v), ROCK_SHOWS,
                (x, z) => LowestDrawn(Drifted, x, z), (x, z) => HighestDrawn(Drifted, x, z), fine: true);
            return planting;
        }

        /// <inheritdoc cref="Plant(int, AuroraSceneConfig, out AuroraMoundMap)"/>
        internal static ForestScatter Plant(int seed, AuroraSceneConfig config) => Plant(seed, config, out _);

        /// <summary>
        /// What every boulder shows over the snow at the least (#1453), before the snow heaped at its foot: what all but one boulder in twenty
        /// showed as they were planted, by the height at their middles.
        /// </summary>
        internal const float ROCK_SHOWS = 0.25f;

        /// <summary>
        /// The lowest the snow of <paramref name="height"/> is drawn at a point for a lens within <see cref="LENS_REACH"/> of the middle:
        /// the fine grid's where that is the one it sees there, and the lower of the two grids' where the point can be past the fine
        /// one's edge. ⚠ The logs stand out to 300 and the fine grid ends 180 from the lens: laid on it alone, one log in thirteen of
        /// 200 plantings hung by more than 0.05 over the coarse grid's long triangles, up to 0.52. Where the coarse one is the higher,
        /// a log lies deeper in it; it never hangs over either.
        /// </summary>
        internal static float LowestDrawn(Func<float, float, float> height, float x, float z)
        {
            float fine = OnFineGrid(height, x, z);
            return AlwaysFine(x, z) ? fine : MathF.Min(fine, OnCoarseGrid(height, x, z));
        }

        /// <summary>The highest it is drawn there for the same lenses: what a boulder has to show over (<see cref="ROCK_SHOWS"/>).</summary>
        internal static float HighestDrawn(Func<float, float, float> height, float x, float z)
        {
            float fine = OnFineGrid(height, x, z);
            return AlwaysFine(x, z) ? fine : MathF.Max(fine, OnCoarseGrid(height, x, z));
        }

        //Whether every lens within LENS_REACH of the middle sees the fine grid at a point
        private static bool AlwaysFine(float x, float z) => MathF.Max(MathF.Abs(x), MathF.Abs(z)) < FINE_EXTENT * 0.5f - LENS_REACH;

        /// <summary>The snow of <paramref name="height"/> at a point as the fine grid's triangles draw it: what a lens within half
        /// the grid's extent of the point, in X and in Z, sees.</summary>
        internal static float OnFineGrid(Func<float, float, float> height, float x, float z) =>
            TerrainGridCache.DrawnHeight(height, FINE_GRID_N, FINE_EXTENT, x, z);

        /// <summary>The same as the coarse grid's triangles draw it: what a lens farther off sees.</summary>
        internal static float OnCoarseGrid(Func<float, float, float> height, float x, float z) =>
            TerrainGridCache.DrawnHeight(height, COARSE_GRID_N, COARSE_EXTENT, x, z);

        /// <summary>The ground as drawn, mounds and all (<c>Aurora.fx</c>'s <c>SnowHeight</c>): what a lens laid over the snow keeps off.</summary>
        public float GroundHeight(float x, float z) => TerrainMirror.Aurora(x, z, _config, _mounds);

        /// <summary>Everything fixed for as long as the config is: the field, the snow's look, the sky, the stars, the stand, the mist.</summary>
        private void ApplyParameters()
        {
            ForestSceneConfig terrain = _config.Terrain;
            Set("ForestLevelY", terrain.LevelY);
            Set("HillHeight", terrain.HillHeight);
            Set("ClearingRadius", terrain.ClearingRadius);
            Set("ClearingTransition", terrain.ClearingTransition);
            Set("ClearingRelief", terrain.ClearingRelief);
            Set("FloorLumpStrength", terrain.FloorLumpStrength);
            Set("FloorLumpFrequency", terrain.FloorLumpFrequency);

            AuroraSnowfieldConfig snow = _config.Snowfield;
            _effect.Parameters["DriftWind"].SetValue(TerrainMirror.SnowWind(snow));
            Set("DriftHeight", snow.DriftHeight);
            Set("DriftAlong", snow.DriftAlong);
            Set("DriftAcross", snow.DriftAcross);
            Set("BankRadius", snow.BankRadius);
            Set("BankHeight", snow.BankHeight);
            Set("BankReach", snow.BankReach);
            Set("BankLee", snow.BankLee);
            _effect.Parameters["MoundMap"].SetValue(_moundTexture);
            _effect.Parameters["MoundOrigin"].SetValue(AuroraMoundMap.ORIGIN);
            Set("MoundTexel", AuroraMoundMap.TEXEL);
            Set("MoundSize", AuroraMoundMap.SIZE);
            Set("SnowAlbedo", snow.Albedo);
            Set("SnowDeepTint", snow.DeepTint);
            Set("SastrugiStrength", snow.SastrugiStrength);
            Set("SastrugiScale", snow.SastrugiScale);
            Set("SparkleDensity", snow.SparkleDensity);
            Set("SparkleStrength", snow.SparkleStrength);

            AuroraNightSkyConfig sky = _config.Sky;
            _effect.Parameters["MoonDirection"].SetValue(_moonDirection);
            Set("MoonLight", sky.MoonLight);
            Set("SkyLightZenith", sky.SkyLightZenith);
            Set("SkyLightHorizon", sky.SkyLightHorizon);
            Set("SkyZenith", sky.Zenith);
            Set("SkyHorizon", sky.Horizon);
            Set("SkyGradientPower", sky.GradientPower);
            Set("HorizonGlow", sky.HorizonGlow);
            Set("HorizonGlowWidth", sky.HorizonGlowWidth);
            Set("MoonDisc", sky.MoonDisc);
            Set("MoonRadius", MathHelper.ToRadians(sky.MoonRadiusDegrees));
            Set("MoonHalo", sky.MoonHalo);
            Set("MoonHaloWidth", sky.MoonHaloWidth);

            AuroraCurtainsConfig curtains = _config.Curtains;
            float bearing = MathHelper.ToRadians(curtains.BearingDegrees);
            _effect.Parameters["AuroraBearing"].SetValue(new Vector2(MathF.Sin(bearing), MathF.Cos(bearing)));
            _effect.Parameters["ArcShape"].SetValue(_arcShapes);
            Set("CollarLee", _config.Snowfield.CollarLee);
            _effect.Parameters["ArcBend"].SetValue(_arcBends);
            Set("AuroraGreen", curtains.Green);
            Set("AuroraRed", curtains.Red);
            Set("AuroraFringe", curtains.Fringe);
            Set("AuroraRayScale", curtains.RayScale);
            Set("AuroraRayStrength", curtains.RayStrength);
            Set("AuroraRaySpeed", curtains.RaySpeed);
            Set("AuroraFoldSpeed", curtains.FoldSpeed);
            Set("AuroraEdge", curtains.EdgeSoftness);
            Set("AuroraLength", curtains.Length);

            SpaceStarsConfig stars = _config.Stars;
            _effect.Parameters["StarCellScale"].SetValue(new[] { stars.BrightCellScale, stars.MediumCellScale, stars.FaintCellScale });
            _effect.Parameters["StarChance"].SetValue(new[] { stars.BrightChance, stars.MediumChance, stars.FaintChance });
            _effect.Parameters["StarPeak"].SetValue(new[] { stars.BrightPeak, stars.MediumPeak, stars.FaintPeak });
            Set("StarSpread", stars.Spread);
            Set("StarFalloff", stars.Falloff);
            Set("StarSpikeThreshold", stars.SpikeThreshold);
            Set("StarSpikeLength", stars.SpikeLength);

            Set("StandNeedles", _config.FarStand.Needles);
            Set("StandSnow", _config.FarStand.Snow);
            Set("StandFrost", _config.FarStand.Frost);
            Set("StandBark", _config.Terrain.Trees.TrunkColor);

            PushFog(_effect, Vector2.Zero);
        }

        private void Set(string name, float value) => _effect.Parameters[name].SetValue(value);
        private void Set(string name, Rgb value) => _effect.Parameters[name].SetValue(value.ToVector3());

        /// <summary>
        /// The mist into an effect that includes <c>SceneFog.fxh</c> — the aurora's own, and the shared instanced one the
        /// renderer hands it every frame (<see cref="SceneRenderer"/>'s <c>DrawShadowMaps</c>), so the wood and the snow
        /// it stands in are veiled alike. <paramref name="drift"/> is how far the banks have blown.
        /// </summary>
        public void PushFog(Effect effect, Vector2 drift)
        {
            AuroraMistConfig mist = _config.Mist;
            EffectParameterCollection parameters = effect.Parameters;
            parameters["SceneFogColor"]?.SetValue(mist.Color.ToVector3());
            parameters["SceneFogDensity"]?.SetValue(mist.Density);
            parameters["SceneFogBaseY"]?.SetValue(mist.BaseY);
            parameters["SceneFogScaleHeight"]?.SetValue(mist.ScaleHeight);
            parameters["SceneFogStart"]?.SetValue(mist.Start);
            parameters["SceneFogHaze"]?.SetValue(mist.Haze);
            parameters["SceneFogPatchiness"]?.SetValue(mist.Patchiness);
            parameters["SceneFogDrift"]?.SetValue(drift);
        }

        /// <summary>The clock of the last frame drawn: what the renderer blows the shared effect's mist on by, a frame behind.</summary>
        public float LastTime { get; private set; }

        /// <summary>How far the mist's banks have blown by <paramref name="wallClock"/>: downwind, slowly.</summary>
        public Vector2 FogDrift(float wallClock) => -TerrainMirror.SnowWind(_config.Snowfield) * (_config.Mist.DriftSpeed * wallClock);

        /// <summary>
        /// How bright arc <paramref name="k"/> is at <paramref name="wallClock"/>: its own breath, slow, on its own phase,
        /// so the light wanders from curtain to curtain. The one clock the sky, the snow's light and the rig all read.
        /// </summary>
        private float ArcBrightness(int k, float wallClock)
        {
            AuroraCurtainsConfig curtains = _config.Curtains;
            AuroraArcConfig arc = curtains.Arcs[k];
            float phase = wallClock * curtains.PulseSpeed + arc.PulsePhase;
            float breath = 0.5f + 0.5f * MathF.Sin(phase) * (0.75f + 0.25f * MathF.Sin(phase * 0.37f + 1.3f));
            return curtains.Intensity * arc.Brightness * (1f - curtains.PulseDepth * breath);
        }

        /// <summary>
        /// The curtains' light at <paramref name="wallClock"/>: from where the arcs hang, weighted by how bright each is
        /// now, in their green. What the snow takes per frame, and what the rig's back light follows in steps.
        /// </summary>
        private void AuroraLightAt(float wallClock, out Vector3 direction, out Vector3 light, out float total)
        {
            Vector3 sum = Vector3.Zero;
            total = 0f;
            for (int k = 0; k < _arcCount; k++)
            {
                float brightness = ArcBrightness(k, wallClock);
                sum += _arcCentres[k] * brightness;
                total += brightness;
            }

            direction = sum.LengthSquared() > 1e-8f ? Vector3.Normalize(sum) : Vector3.Up;
            light = _config.Curtains.Green.ToVector3() * (total * _config.Curtains.GroundLight);
        }

        /// <summary>
        /// The tint the wood's pigments shift towards (<see cref="SceneRenderer.AuroraGlowColor"/>, the hosts'
        /// <c>ApplySkyTint</c>): mostly the Moon's white, a little of the curtains' green. Constant, so the hosts encode
        /// the wood's tints once.
        /// </summary>
        public Vector3 GlowColor(float wallClock) => Vector3.Lerp(Vector3.One, GreenAtWhite(), 0.2f);

        //The curtains' green at the brightness of white, the hue a light is carried towards
        private Vector3 GreenAtWhite()
        {
            Vector3 green = _config.Curtains.Green.ToVector3();
            return green / Math.Max(ColorSpace.Luminance(green), 1e-4f);
        }

        /// <summary>
        /// Draws the snowfield (the fine grid round the camera, then the coarse one), the far stand, and the sky depth-read
        /// behind them. The wood is the host's, drawn after this.
        /// </summary>
        public override void Draw(in SceneFrame frame)
        {
            float time = frame.Time;
            LastTime = time;
            Vector3 eye = frame.Camera.Position;

            for (int k = 0; k < _arcCount; k++) _arcPlaces[k].W = ArcBrightness(k, time);
            AuroraLightAt(time, out Vector3 lightDirection, out Vector3 light, out _);

            _view.SetValue(frame.Camera.View);
            _projection.SetValue(frame.Camera.Projection);
            _cameraPosition.SetValue(eye);
            _time.SetValue(time);
            _holeRadius.SetValue(Services.TerrainHoleRadius);
            _auroraLightDirection.SetValue(lightDirection);
            _auroraLight.SetValue(light);
            _arcPlace.SetValue(_arcPlaces);
            _fogDrift.SetValue(FogDrift(time));

            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            bool detail = _sceneDetail > 0.5f;

            //The fine grid first, near first: everything the coarse grid would draw under it is then rejected by depth
            float fineCell = FINE_EXTENT / (FINE_GRID_N - 1);
            Vector2 fineOrigin = new(MathF.Round(eye.X / fineCell) * fineCell, MathF.Round(eye.Z / fineCell) * fineCell);
            _originXZ.SetValue(fineOrigin);
            _gridCell.SetValue(fineCell);
            _fineOriginXZ.SetValue(fineOrigin);
            _fineHalfExtent.SetValue(FINE_EXTENT * 0.5f);
            if ((Layers & AuroraLayer.FineGrid) != 0) DrawGrid(detail ? _snowFine : _snowFineReduced, _fineVertices, _fineIndices, _fineIndexCount);

            float coarseCell = COARSE_EXTENT / (COARSE_GRID_N - 1);
            Vector2 coarseOrigin = new(MathF.Round(eye.X / coarseCell) * coarseCell, MathF.Round(eye.Z / coarseCell) * coarseCell);
            _originXZ.SetValue(coarseOrigin);
            _coarseOriginXZ.SetValue(coarseOrigin);
            _gridCell.SetValue(coarseCell);
            if ((Layers & AuroraLayer.CoarseGrid) != 0) DrawGrid(detail ? _snowCoarse : _snowCoarseReduced, _coarseVertices, _coarseIndices, _coarseIndexCount);

            //The collars on the snow, shaded as the snow is (they read the coarse grid's origin for nothing; the ground's
            //uniforms they take are the field's)
            if (_collarCount > 0 && (Layers & AuroraLayer.Collars) != 0)
            {
                InstanceBinding.Set(_graphicsDevice, _collarMesh, 0, _collarInstances, 0);
                _graphicsDevice.Indices = _collarIndices;
                _effect.CurrentTechnique = detail ? _collar : _collarReduced;
                _effect.CurrentTechnique.Passes[0].Apply();
                _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, _collarPrimitives, _collarCount);
            }

            //The far stand, its spires wound clockwise from outside like every procedural mesh: the near ring's, then the fewer
            //triangles of the ring past it. On High and Ultra a near-ring spire the lens is within the swap of is put to a
            //point, and the hosts' wood draws its spruce there (#1163, StandSpruces); those the lens is crossing the swap with are
            //drawn again after the ring, each cut as far as its spruce has arrived (#1282). The far ring is never within it
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
            _standFrustum.Matrix = frame.Camera.View * frame.Camera.Projection;
            float swap = _standSpruces.SwapRadiusFor(Services.FineMeshes);
            _standSwapRadius.SetValue(swap);
            if ((Layers & AuroraLayer.NearStand) != 0) DrawStand(_standMesh, _standInstances, _standSectors);
            _standSwapRadius.SetValue(0f);
            if ((Layers & AuroraLayer.NearStand) != 0 && swap > 0f) DrawStandCrossing(frame.Camera.Position, swap);
            if ((Layers & AuroraLayer.FarStand) != 0) DrawStand(_standFarMesh, _standFarInstances, _standFarSectors);

            //Then the sky, depth-READ at the far plane: every pixel the ground or the stand owns is rejected before it runs
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            if ((Layers & AuroraLayer.Sky) != 0)
            {
                _viewRayBasis.SetValue(SkyRay.Basis(frame.Camera));
                _supersample.SetValue((float)Services.SupersampleFactor);
                _graphicsDevice.SetVertexBuffer(Services.FullScreenQuad);
                _effect.CurrentTechnique = _sky;
                _effect.CurrentTechnique.Passes[0].Apply();
                _graphicsDevice.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
            }

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        //One draw per run of neighbouring sectors the lens sees, off the one buffer bound from the run's first instance
        //(not a base instance, which MonoGame's OpenGL ES backend refuses: InstancedDraws)
        private void DrawStand(StandSpruceMesh mesh, VertexBuffer instances, StandSectors sectors)
        {
            if (sectors.Total <= 0) return;

            _graphicsDevice.Indices = mesh.IndexBuffer;
            _effect.CurrentTechnique = _stand;
            _effect.CurrentTechnique.Passes[0].Apply();

            int s = 0;
            while (s < STAND_SECTORS)
            {
                if (!SectorSeen(sectors, s, _standFrustum)) { s++; continue; }
                int first = s;
                while (s < STAND_SECTORS && SectorSeen(sectors, s, _standFrustum)) s++;
                int start = sectors.Start[first], count = sectors.Start[s - 1] + sectors.Count[s - 1] - start;
                if (count <= 0) continue;
                InstanceBinding.Set(_graphicsDevice, mesh.VertexBuffer, 0, instances, start);
                _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount, count);
            }
        }

        //The near ring's spires that are giving way to their spruces (#1282), each cut by the complement of the dither the hosts'
        //wood draws that spruce in
        private void DrawStandCrossing(Vector3 lens, float swap)
        {
            int crossing = _standSpruces.Reaches(lens) ? PickCrossing(_standSpires, _standSectors, _standFrustum, lens, swap, _standCrossing) : 0;
            if (crossing == 0) return;

            _standCrossingInstances.SetData(_standCrossing, 0, crossing, SetDataOptions.Discard);
            _graphicsDevice.Indices = _standMesh.IndexBuffer;
            _effect.CurrentTechnique = _standCrossFade;
            _effect.CurrentTechnique.Passes[0].Apply();
            InstanceBinding.Set(_graphicsDevice, _standMesh.VertexBuffer, 0, _standCrossingInstances, 0);
            _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, _standMesh.PrimitiveCount, crossing);
        }

        /// <summary>
        /// The spires of the sectors <paramref name="frustum"/> meets whose spruce has arrived in part, into
        /// <paramref name="crossing"/> with that share; how many. Picked every frame, as the wood picks its side, from the same feet
        /// by the same rule (<see cref="StandSpruces.SpruceShare"/>), so no tree is drawn twice over or not at all.
        /// </summary>
        internal static int PickCrossing(StandTree[] spires, StandSectors sectors, BoundingFrustum frustum, Vector3 lens, float swap, StandTree[] crossing)
        {
            int picked = 0;
            for (int s = 0; s < STAND_SECTORS; s++)
            {
                if (!SectorSeen(sectors, s, frustum)) continue;
                int end = sectors.Start[s] + sectors.Count[s];
                for (int i = sectors.Start[s]; i < end; i++)
                {
                    float share = StandSpruces.SpruceShare(spires[i].Place.X, spires[i].Place.Z, lens, swap);
                    if (share > 0f && share < 1f) crossing[picked++] = spires[i].Going(share);
                }
            }
            return picked;
        }

        private static bool SectorSeen(StandSectors sectors, int s, BoundingFrustum frustum) =>
            sectors.Count[s] > 0 && frustum.Contains(sectors.Bounds[s]) != ContainmentType.Disjoint;

        private void DrawGrid(EffectTechnique technique, VertexBuffer vertices, IndexBuffer indices, int indexCount)
        {
            _graphicsDevice.SetVertexBuffer(vertices);
            _graphicsDevice.Indices = indices;
            _effect.CurrentTechnique = technique;
            _effect.CurrentTechnique.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, indexCount / 3);
        }

        /// <summary>The falling snow, through the shared flake buffer and the aurora's own clone of <c>Snow.fx</c>.</summary>
        public override void DrawOverlays(in SceneFrame frame)
        {
            if ((Layers & AuroraLayer.Snow) != 0) Services.Snowfall.Draw(frame, _snowLook, _config.Snow);
        }

        /// <summary>
        /// The layers drawn (#1027): a measurement dial (<see cref="SceneRenderer.AuroraLayers"/>, the Testbed's <c>aurora=</c>),
        /// <see cref="AuroraLayer.All"/> for every other caller. Each layer is drawn or not on the next frame; nothing carries.
        /// <see cref="AuroraLayer.StandSpruces"/> is handed to the planting's <see cref="StandSpruces.Enabled"/>, which the hosts'
        /// wood reads, so a spire and its spruce switch together.
        /// </summary>
        public AuroraLayer Layers
        {
            get => _layers;
            set
            {
                _layers = value;
                _standSpruces.Enabled = (value & AuroraLayer.StandSpruces) != 0;
            }
        }

        private AuroraLayer _layers = AuroraLayer.All;

        /// <inheritdoc/>
        public override void OnDetailChanged(float sceneDetail) => _sceneDetail = sceneDetail;

        /// <summary>The Moon: the key light of everything the rig lights, and the sun of the shadow map.</summary>
        public override bool TryGetSunDirection(out Vector3 direction)
        {
            direction = _moonDirection;
            return true;
        }

        /// <summary>How finely the rig's back light follows the curtains' breath: their total brightness in this many steps of its range.</summary>
        private const float RIG_STEPS = 24f;

        /// <inheritdoc/>
        public override bool TryGetLightRig(float wallClock, out SceneLightRig rig)
        {
            //The Moon is the key, steady; the snow's bounce from below; the curtains' green from behind and above, its
            //brightness following theirs in steps (a host re-lights only on a step, SkyLightRig.StepSceneLight, and its
            //walk over the renderers allocates), between 0.7 and 1.3 of the authored back light so nothing strobes
            AuroraLightingConfig lighting = _config.Lighting;
            AuroraLightAt(wallClock, out _, out _, out float total);
            float share = _arcPeak > 1e-4f ? MathF.Round(Math.Clamp(total / _arcPeak, 0f, 1f) * RIG_STEPS) / RIG_STEPS : 1f;

            rig = new SceneLightRig(
                TowardsHue(lighting.SkyAmbient.ToVector3(), GreenAtWhite(), lighting.GlowTint),
                lighting.GroundAmbient.ToVector3(),
                lighting.KeyTint.ToVector3(),
                lighting.BackTint.ToVector3() * (0.7f + 0.6f * share));
            return true;
        }

        //Carries a light part of the way to a hue at its own brightness: its colour, not more or less light
        private static Vector3 TowardsHue(Vector3 light, Vector3 hue, float strength)
        {
            float hueLuminance = ColorSpace.Luminance(hue);
            if (hueLuminance <= 1e-4f) return light;

            return Vector3.Lerp(light, hue * (ColorSpace.Luminance(light) / hueLuminance), strength);
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //Over the treeline, out past the clearing, so a lens without a prologue looks along the spruce tips with the
            //curtains over them (#531). The Game opens the aurora on its own prologue (AuroraIntroShots).
            viewpoint = new SceneViewpoint(
                SceneRenderer.AtBearing(bearing, _config.Terrain.ClearingRadius + 60f,
                    _config.Terrain.LevelY + _config.Terrain.HillHeight + 30f),
                1.9f, 10f, 0f, "the aurora");
            return true;
        }

        /// <inheritdoc/>
        public override IEnumerable<Effect> ShadowReceivers
        {
            get { yield return _effect; } //the snow and the stand; the wood receives through the shared effect
        }

        /// <inheritdoc/>
        public override bool TryShadowFit(out float groundY, out float below, out float above)
        {
            groundY = _config.Terrain.LevelY;
            below = _config.Terrain.HillHeight * 0.5f;
            above = _config.Terrain.HillHeight;
            return true;
        }

        /// <summary>On (#1408): under a Moon 17 degrees up a spruce on the hills towards it throws its shadow far across the snow,
        /// and the box alone cuts those shadows at the hills' foot.</summary>
        public override bool WholeThrow => true;

        /// <inheritdoc/>
        public override bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = _effect;
            mirror = GroundHeight;
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            //The snow, and the wood that stands on it (#1344): spruces, snags, boulders and stumps
            (List<SolidCylinder> cylinders, SolidSurface crowns) = ForestSolids.Of(_planting, _config.Terrain, Services.FineMeshes,
                ForestScatter.DeadWoodStands(Services.FineMeshes, _sceneDetail));
            solids = SceneSolids.Aurora(GroundHeight).With(null, cylinders, crowns.Points);
            return true;
        }

        /// <summary>Frees the snow's clone, the mound map and the far stand. The grids are the cache's and the effect the content manager's.</summary>
        public override void Dispose()
        {
            _snowEffect?.Dispose();
            _moundTexture?.Dispose();
            _standMesh?.Dispose();
            _standInstances?.Dispose();
            _standFarMesh?.Dispose();
            _standFarInstances?.Dispose();
            _standCrossingInstances?.Dispose();
            _collarMesh?.Dispose();
            _collarIndices?.Dispose();
            _collarInstances?.Dispose();
        }

        #region The far stand

        /// <summary>A far spruce as the planting rolls it: its foot and scale, then its yaw's sine and cosine, its height's stretch and
        /// a roll about 1 (0.8 to 1.2). What it is drawn as comes of it through <see cref="StandSpruces.Standing"/>.</summary>
        internal readonly struct StandInstance
        {
            public readonly Vector4 Place;
            public readonly Vector4 Look;

            public StandInstance(Vector4 place, Vector4 look)
            {
                Place = place;
                Look = look;
            }
        }

        //A ring of the far stand's planting: spread over the ring by area, left open where a glade field says so, planted
        //on the snow (AuroraBase) a little sunk, nearest the arena first so the depth test rejects what the near ones hide
        private const float STAND_CELL = 7f;

        //The cells a planted spruce or snag stands in: the far stand fills the hills round the planted wood's groves and
        //never stands a spire inside one
        internal static HashSet<(int, int)> TakenCells(ForestScatter planting)
        {
            var taken = new HashSet<(int, int)>();
            void Take(ModelInstance[][] buckets)
            {
                foreach (ModelInstance[] bucket in buckets)
                    foreach (ModelInstance tree in bucket)
                    {
                        int cx = (int)MathF.Floor(tree.World.M41 / STAND_CELL), cz = (int)MathF.Floor(tree.World.M43 / STAND_CELL);
                        for (int dz = -1; dz <= 1; dz++)
                            for (int dx = -1; dx <= 1; dx++) taken.Add((cx + dx, cz + dz));
                    }
            }
            Take(planting.Conifers);
            Take(planting.Snags);
            return taken;
        }

        private static (VertexBuffer, StandSectors) PlantStand(GraphicsDevice device, AuroraSceneConfig config, float innerRadius, float outerRadius, int count, int ring,
            HashSet<(int, int)> taken, out StandInstance[] planted, out StandTree[] spires)
        {
            (planted, StandSectors sectors) = PlantStandInstances(config, innerRadius, outerRadius, count, ring, taken);
            spires = Spires(planted, config);
            var buffer = new VertexBuffer(device, StandTree.Declaration, Math.Max(spires.Length, 1), BufferUsage.WriteOnly);
            if (spires.Length > 0) buffer.SetData(spires);
            return (buffer, sectors);
        }

        /// <summary>A ring's trees as they are drawn, in the planting's order, each standing as its spruce does.</summary>
        internal static StandTree[] Spires(StandInstance[] planted, AuroraSceneConfig config)
        {
            var spires = new StandTree[planted.Length];
            for (int i = 0; i < planted.Length; i++)
            {
                (int variant, Matrix world) = StandSpruces.Standing(i, planted[i].Place, planted[i].Look, config.FarStand.Height, STAND_SINK, config.Terrain.Trees);
                spires[i] = StandTree.Spruce(variant, world, config.Terrain.Trees);
            }
            return spires;
        }

        /// <summary>A ring of the far stand as <see cref="PlantStand"/> plants it, device-free: its spires sorted by sector and
        /// the sectors' runs and boxes.</summary>
        internal static (StandInstance[], StandSectors) PlantStandInstances(AuroraSceneConfig config, float innerRadius, float outerRadius,
            int count, int ring, HashSet<(int, int)> taken)
        {
            AuroraFarStandConfig stand = config.FarStand;
            var rng = new Random(stand.Seed + ring);
            var planted = new List<StandInstance>(count);

            float inner2 = innerRadius * innerRadius, outer2 = outerRadius * outerRadius;
            for (int attempt = 0; attempt < count * 4 && planted.Count < count; attempt++)
            {
                //The near ring is a ring; the far one fills the square the coarse grid draws round the play camera out to its
                //edge (a circle left the grid's corners bare, and they are the ridges behind the cluster)
                float x, z;
                if (ring == 0)
                {
                    float r = MathF.Sqrt(MathHelper.Lerp(inner2, outer2, (float)rng.NextDouble()));
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    x = MathF.Cos(a) * r;
                    z = MathF.Sin(a) * r;
                }
                else
                {
                    x = ((float)rng.NextDouble() * 2f - 1f) * outerRadius;
                    z = ((float)rng.NextDouble() * 2f - 1f) * outerRadius;
                    if (x * x + z * z < inner2) continue;
                }

                //Glades: open ground where a broad field is low; and none inside the planted wood's groves
                float glade = 0.5f + 0.8f * ShaderMath.Noise(new Vector2(x * 0.011f + 31.7f, z * 0.011f + 5.3f));
                if (glade < stand.Glades) continue;
                if (taken.Contains(((int)MathF.Floor(x / STAND_CELL), (int)MathF.Floor(z / STAND_CELL)))) continue;

                float scale = MathHelper.Lerp(stand.MinScale, stand.MaxScale, (float)rng.NextDouble());
                float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                float stretch = 0.85f + 0.35f * (float)rng.NextDouble();
                float tint = 0.8f + 0.4f * (float)rng.NextDouble();
                float y = TerrainMirror.AuroraBase(x, z, config) - STAND_SINK * scale;

                planted.Add(new StandInstance(new Vector4(x, y, z, scale), new Vector4(MathF.Sin(yaw), MathF.Cos(yaw), stretch, tint)));
            }

            //By sector of bearing (the runs DrawStand culls), and inside a sector nearest the axis first, so a near spire's depth
            //rejects the far ones' pixels behind it
            planted.Sort((p, q) =>
            {
                int bySector = StandSector(p.Place).CompareTo(StandSector(q.Place));
                return bySector != 0 ? bySector
                    : (p.Place.X * p.Place.X + p.Place.Z * p.Place.Z).CompareTo(q.Place.X * q.Place.X + q.Place.Z * q.Place.Z);
            });

            //Each sector's box holds its trees whole: as tall as each is rolled and an arm's rise past that, out by the furthest arm of
            //the widest variant at the largest scale the planting rolls and the lean at the tip, down by the sunk foot
            float widest = 0f;
            foreach (ForestScatterRenderer.SpruceVariant variant in ForestScatterRenderer.CONIFER_VARIANTS) widest = MathF.Max(widest, variant.Width);
            ForestTreeConfig trees = config.Terrain.Trees;
            float arm = trees.ConiferCrownRadius * widest * trees.MaxScale * StandSpruceMesh.WIDEST, down = stand.MaxScale;
            var sectors = new StandSectors(planted.Count);
            for (int i = 0; i < planted.Count; i++)
            {
                Vector4 place = planted[i].Place;
                float tall = stand.Height * place.W * planted[i].Look.Z;
                float up = tall + arm, side = arm + tall * ForestScatter.TREE_LEAN * 1.01f;
                int s = StandSector(place);
                if (sectors.Count[s] == 0) sectors.Start[s] = i;
                sectors.Count[s]++;
                var low = new Vector3(place.X - side, place.Y - down, place.Z - side);
                var high = new Vector3(place.X + side, place.Y + up, place.Z + side);
                sectors.Bounds[s] = sectors.Count[s] == 1 ? new BoundingBox(low, high)
                    : new BoundingBox(Vector3.Min(sectors.Bounds[s].Min, low), Vector3.Max(sectors.Bounds[s].Max, high));
            }

            return (planted.ToArray(), sectors);
        }

        /// <summary>
        /// The near ring's spires as the planted wood's spruces (#1163): what the hosts' wood draws in place of a spire the lens
        /// comes within <see cref="StandSpruces.SWAP_RADIUS"/> of on High and Ultra. The far ring needs none: it starts at
        /// <see cref="AuroraFarStandConfig.NearRadius"/>, further from every lens a host lays than the swap reaches, and is
        /// drawn with no swap (<see cref="Draw"/>).
        /// </summary>
        internal static StandSpruces StandSprucesOf(StandInstance[] nearRing, AuroraSceneConfig config, Func<bool> farDetail = null)
        {
            var places = new Vector4[nearRing.Length];
            var looks = new Vector4[nearRing.Length];
            for (int i = 0; i < nearRing.Length; i++)
            {
                places[i] = nearRing[i].Place;
                looks[i] = nearRing[i].Look;
            }
            return new StandSpruces(places, looks, nearRing.Length, config.FarStand.Height, STAND_SINK, config.Terrain.Trees, farDetail);
        }

        //How far a spire's foot is sunk under the snow, as a share of its scale: the stem's foot stays under the drifts
        private const float STAND_SINK = 0.4f;

        private static int StandSector(Vector4 place) =>
            Math.Clamp((int)((MathF.Atan2(place.Z, place.X) + MathF.PI) / MathHelper.TwoPi * STAND_SECTORS), 0, STAND_SECTORS - 1);

        /// <summary>A ring's instances by sector of bearing: where each sector's run starts in the buffer, how long it is, and a
        /// box round its spires (#1027).</summary>
        internal sealed class StandSectors
        {
            public readonly int[] Start = new int[STAND_SECTORS];
            public readonly int[] Count = new int[STAND_SECTORS];
            public readonly BoundingBox[] Bounds = new BoundingBox[STAND_SECTORS];
            public readonly int Total;

            public StandSectors(int total) => Total = total;
        }

        #endregion

        #region The collars

        /// <summary>A collar's instance: <see cref="AuroraCollars.Collar"/> as the shader takes it.</summary>
        private readonly struct CollarInstance : IVertexType
        {
            public readonly Vector4 Place;
            public readonly Vector4 Shape;

            public CollarInstance(Vector4 place, Vector4 shape)
            {
                Place = place;
                Shape = shape;
            }

            public static readonly VertexDeclaration Declaration = new(
                new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
                new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));

            VertexDeclaration IVertexType.VertexDeclaration => Declaration;
        }

        //The collar's one mesh: a polar grid of (ring, angle), the rings crowded towards the wood where the drift is steep.
        //The angles stand half a step off the quarter turns, so a log's stadium never puts a vertex on the line between its
        //two ends. Drawn CullNone (it is a skirt seen from above), so its winding is not a front face's.
        private static (VertexBuffer, IndexBuffer, int) BuildCollarMesh(GraphicsDevice device)
        {
            var vertices = new Vector2[COLLAR_RINGS * COLLAR_SIDES];
            for (int ring = 0; ring < COLLAR_RINGS; ring++)
            {
                float u = MathF.Pow(ring / (float)(COLLAR_RINGS - 1), 1.35f);
                for (int side = 0; side < COLLAR_SIDES; side++)
                    vertices[ring * COLLAR_SIDES + side] = new Vector2(u, (side + 0.5f) * MathHelper.TwoPi / COLLAR_SIDES);
            }

            var indices = new List<short>((COLLAR_RINGS - 1) * COLLAR_SIDES * 6);
            for (int ring = 0; ring < COLLAR_RINGS - 1; ring++)
            {
                for (int side = 0; side < COLLAR_SIDES; side++)
                {
                    int next = (side + 1) % COLLAR_SIDES;
                    short a = (short)(ring * COLLAR_SIDES + side), b = (short)(ring * COLLAR_SIDES + next);
                    short c = (short)((ring + 1) * COLLAR_SIDES + side), d = (short)((ring + 1) * COLLAR_SIDES + next);
                    indices.Add(a); indices.Add(c); indices.Add(b);
                    indices.Add(b); indices.Add(c); indices.Add(d);
                }
            }

            var vertexBuffer = new VertexBuffer(device, new VertexDeclaration(
                new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0)), vertices.Length, BufferUsage.WriteOnly);
            vertexBuffer.SetData(vertices);
            var indexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.WriteOnly);
            indexBuffer.SetData(indices.ToArray());
            return (vertexBuffer, indexBuffer, indices.Count / 3);
        }

        #endregion
    }
}
