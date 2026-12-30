using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The outback (#112): a spinifex plain with red monoliths on a camera-centred grid under the dome, the shared
    /// flock circling over it. Moved out of <see cref="SceneRenderer"/> whole in #580 — the config, the effect and its <see cref="TerrainPass"/>,
    /// the push, the draw, the viewpoint, the shadow map's fit and receiver, and the terrain probe <c>mirrorcheck</c>
    /// reads. See "The outback" in docs/scenes.md.
    /// </summary>
    internal sealed class OutbackBackdrop : Backdrop
    {
        private OutbackSceneConfig _outbackConfig = new();

        //The bank the island sits in (#646, #608's in this scene's own material), through the shared plant material
        private readonly PlantPass _plants;
        private IslandBermPlanting _berm;

        //What grows on the plain (#749), through the same pass; the trees' low plates and fine wood follow the tier
        private OutbackPlanting _planting;
        private float _sceneDetail;

        private readonly Effect _outbackEffect;

        //Its camera grid and the pass that draws it (#580): the skeleton this scene shared with two others
        private readonly TerrainPass _outbackPass;

        //The formations as geometry of their own (#967), drawn through the pass before its grid, which runs on under them;
        //the delegate is made once, never per frame. Their program and its depth alone, which High and Ultra lay for the
        //monoliths first (#1137, OutbackRockDiscs), null where the effect compiled none (OpenGL ES)
        private OutbackRockDiscs _rockDiscs;
        private readonly EffectPass _rockPass, _rockDepthPass;
        private readonly Action _drawRock, _drawHeights, _drawSunBake, _drawShapeBake;

        //The formations' cast shadows over the land (#967), baked through the effect's OutbackSunBake when the sun moves.
        //A square of SUN_BAKE_EXTENT round the arena: the far ring's reach. 2048 a side is 1.5 units a texel; Low and
        //Medium bake 1024 (at the scene's first frame and on a change of dome). The land's heights the rays walk are laid down
        //first, 2048 a side at every tier, in a target of the bake's own moment.
        private const float SUN_BAKE_EXTENT = 3072f;
        private const int SUN_BAKE_SIZE = 2048, SUN_BAKE_SIZE_COARSE = 1024;
        private const float SUN_BAKE_STRENGTH = 0.9f;
        private RenderTarget2D _sunBake;
        private Vector3 _bakedSun;

        //The formations' shapes (#1227, OutbackRockDiscs.BakeShapes), baked once at the tier's size: what their pixels read in
        //place of the height field
        private RenderTarget2D _rockShapes;
        private readonly EffectPass _shapeBakePass, _shapeSlopePass;
        private readonly EffectParameter _rockShapesMap, _rockShapesTexel, _bakeAxis;

        //Outback.fx's SHAPE_SPAN, and the atlas' channels, one draw each: OutbackShapeSlope's two and OutbackShapeBake's
        private const float SHAPE_SPAN = 0.6f;
        private static readonly BlendState WRITE_RED = Writing(ColorWriteChannels.Red), WRITE_GREEN = Writing(ColorWriteChannels.Green),
            WRITE_BLUE_ALPHA = Writing(ColorWriteChannels.Blue | ColorWriteChannels.Alpha);

        private static BlendState Writing(ColorWriteChannels channels) => new()
        {
            ColorSourceBlend = Blend.One, AlphaSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero, AlphaDestinationBlend = Blend.Zero,
            ColorWriteChannels = channels
        };

        //What the land and the plants on it are handed while the bake is read (TerrainShadowArea), zero while there is none: kept
        //so the measurement dial can take the formations' shadows off them and give them back without a bake (Layers)
        private Vector4 _bakedArea;
        private readonly EffectTechnique _bakeTechnique;
        private readonly EffectPass _heightsPass;
        private readonly EffectParameter _landHeights;
        private readonly EffectParameter _bakeArea, _bakeSun, _terrainShadowMap, _terrainShadowArea;

        //The crust (#776): on at High and Ultra, stated every frame off the tier
        private readonly EffectParameter _groundDetail;

        //The heat shimmer at the skyline (#1135): the frame read again in a strip at the far horizon, drawn by the host after
        //the sky (DrawRefraction), never in this scene's own draw
        private HorizonShimmer _shimmer;

        //The plain's grid. It carried the monoliths until #967, which set its density (a flank falling over some
        //eight 2.5-unit cells); the formations have their own discs now (OutbackRockDiscs) and the grid only the
        //swell, but it keeps the density its shading was tuned at. Above
        //255 a side, so the grid cache's 32-bit index buffer is load-bearing here (the mountain's lesson — a 16-bit
        //one wraps silently).
        internal const int OUTBACK_GRID_N = 400;
        internal const float OUTBACK_EXTENT = 1000f;

        //Look/tuning parameters (plain, monoliths, rock and ground materials, the air) live in
        //OutbackSceneConfig; the backdrop reads them from _outbackConfig.

        /// <summary>
        /// Loads the effect, takes its grid through its <see cref="TerrainPass"/> and pushes the config at it;
        /// <paramref name="sceneDetail"/> is the renderer's tier at load, which the planting's trees are drawn by.
        /// </summary>
        public OutbackBackdrop(BackdropServices services, ContentManager content, float sceneDetail) : base(services)
        {
            _sceneDetail = sceneDetail;

            //--- Outback (#112): the desert's machinery with rock on it — the same flat lattice, displaced into
            //a near-flat spinifex plain with red monoliths standing on a jittered single-cell lattice
            _outbackEffect = content.Load<Effect>("Shaders/Outback");
            //No clock: nothing on the plain moves but the cloud shadows (their own) and the birds (#1123)
            _outbackPass = new TerrainPass(Services, _outbackEffect, OUTBACK_GRID_N, OUTBACK_EXTENT, null) { RingAtEveryTier = true, RingOverlap = 40f };

            ApplyOutbackParameters();

            EffectTechnique rock = _outbackEffect.Techniques["OutbackRock"];
            _rockPass = rock.Passes[0];
            _rockDepthPass = TerrainGridCache.DepthTwin(_outbackEffect, rock);
            _bakeTechnique = _outbackEffect.Techniques["OutbackSunBake"];
            _shapeBakePass = _outbackEffect.Techniques["OutbackShapeBake"].Passes[0];
            _shapeSlopePass = _outbackEffect.Techniques["OutbackShapeSlope"].Passes[0];
            _bakeAxis = _outbackEffect.Parameters["BakeAxis"];
            _heightsPass = _outbackEffect.Techniques["OutbackHeights"].Passes[0];
            _landHeights = _outbackEffect.Parameters["LandHeights"];
            _rockShapesMap = _outbackEffect.Parameters["RockShapes"];
            _rockShapesTexel = _outbackEffect.Parameters["RockShapesTexel"];
            _bakeArea = _outbackEffect.Parameters["BakeArea"];
            _bakeSun = _outbackEffect.Parameters["BakeSun"];
            _terrainShadowMap = _outbackEffect.Parameters["TerrainShadowMap"];
            _terrainShadowArea = _outbackEffect.Parameters["TerrainShadowArea"];
            _terrainShadowArea.SetValue(Vector4.Zero);
            _groundDetail = _outbackEffect.Parameters["GroundDetail"];
            _rockDiscs = new OutbackRockDiscs(services.GraphicsDevice, _outbackConfig);
            _bankTechnique = _outbackEffect.Techniques["OutbackBank"];
            _drawRock = () =>
            {
                DrawBank();
                if ((_layers & OutbackLayer.Formations) != 0) _rockDiscs?.Draw(_rockPass, RockDepthFirst ? _rockDepthPass : null);
            };

            _drawHeights = () => DrawOver(_heightsPass);
            _drawSunBake = () => DrawOver(_bakeTechnique.Passes[0]);
            _drawShapeBake = () =>
            {
                services.GraphicsDevice.BlendState = WRITE_RED;
                _bakeAxis.SetValue(new Vector2(SHAPE_SPAN, 0f));
                _rockDiscs.BakeShapes(_shapeSlopePass);
                services.GraphicsDevice.BlendState = WRITE_GREEN;
                _bakeAxis.SetValue(new Vector2(0f, SHAPE_SPAN));
                _rockDiscs.BakeShapes(_shapeSlopePass);
                services.GraphicsDevice.BlendState = WRITE_BLUE_ALPHA;
                _rockDiscs.BakeShapes(_shapeBakePass);
            };

            _plants = new PlantPass(services, content);
            _berm = PlantBank(services.GraphicsDevice, _outbackConfig, BERM_SEED + Services.SeedOffset);
            _bermStones = _berm.Buckets[IslandBermPlanting.BANK_BUCKETS..];

            //The bank itself as the plain (#983), the very mesh the planting's two halves are cut from
            _bank = IslandBerm.Build(services.GraphicsDevice, (x, z) => TerrainMirror.Outback(x, z, _outbackConfig),
                BERM_SEED + Services.SeedOffset, 0, IslandBerm.RINGS - 1);
            _outbackEffect.Parameters["BankCoverPhase"].SetValue(IslandBerm.Phase(BERM_SEED + Services.SeedOffset));
            _outbackEffect.Parameters["BankCoverOn"].SetValue(1f);

            //The plain's spinifex, saltbush, timber and trees (#749), kept off the formations' footprints
            _planting = new OutbackPlanting(services.GraphicsDevice, (x, z) => TerrainMirror.Outback(x, z, _outbackConfig),
                TerrainMirror.OutbackFootprints(_outbackConfig, PLANTING_REACH), PLANTING_SEED + Services.SeedOffset);
            _plantingDrawn = _planting.Buckets;

            _shimmer = new HorizonShimmer(services.GraphicsDevice, content);
        }

        /// <summary>
        /// The heat shimmer (#1135): the skyline, the plain where its last fade begins
        /// (<see cref="OutbackAirConfig.HorizonHazeDistance"/>), refracted in a strip a ring round the lens marks out
        /// <see cref="HorizonShimmer.RING_SHARE"/> of the way to it (<see cref="HorizonShimmer.RingRadius"/>), so the plain
        /// nearer than the ring, every formation nearer and everything the host draws after it stand clear of it. See
        /// <see cref="HorizonShimmer"/>.
        /// </summary>
        public override void DrawRefraction(in SceneFrame frame, PostProcessPipeline pipeline)
        {
            if ((_layers & OutbackLayer.Shimmer) != 0)
                _shimmer?.Draw(frame, pipeline, _outbackConfig.Terrain.LevelY, _outbackConfig.Air.HorizonHazeDistance);
        }

        /// <inheritdoc/>
        public override void OnDetailChanged(float sceneDetail) => _sceneDetail = sceneDetail;

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Outback;

        /// <inheritdoc/>
        public override SceneConfig Config => _outbackConfig;

        /// <summary>The flock this scene draws; the renderer sizes the shared flock off its count.</summary>
        public BirdsConfig Birds => _outbackConfig.Birds;

        private void ApplyOutbackParameters()
        {
            OutbackTerrainConfig terrain = _outbackConfig.Terrain;
            OutbackSurfaceConfig surface = _outbackConfig.Surface;
            OutbackAirConfig air = _outbackConfig.Air;

            _outbackEffect.Parameters["OutbackLevelY"].SetValue(terrain.LevelY);
            _outbackEffect.Parameters["PlainRelief"].SetValue(terrain.PlainRelief);
            _outbackEffect.Parameters["ClearingRadius"].SetValue(terrain.ClearingRadius);

            //The spacings divide a world position in the shader, so a zero would take the whole terrain with it
            //(a NaN height field is a mesh that vanishes, and the property grid is one keystroke from a zero).
            _outbackEffect.Parameters["RockSpacing"].SetValue(MathF.Max(terrain.RockSpacing, 1f));
            _outbackEffect.Parameters["RockChance"].SetValue(terrain.RockChance);
            _outbackEffect.Parameters["RockHeight"].SetValue(terrain.RockHeight);
            _outbackEffect.Parameters["OutcropSpacing"].SetValue(MathF.Max(terrain.OutcropSpacing, 1f));
            _outbackEffect.Parameters["OutcropChance"].SetValue(terrain.OutcropChance);
            _outbackEffect.Parameters["OutcropHeight"].SetValue(terrain.OutcropHeight);
            _outbackEffect.Parameters["ClusterHeight"].SetValue(terrain.ClusterHeight);

            _outbackEffect.Parameters["RockColorDeep"].SetValue(surface.RockColorDeep.ToVector3());
            _outbackEffect.Parameters["RockColorBright"].SetValue(surface.RockColorBright.ToVector3());
            _outbackEffect.Parameters["VarnishColor"].SetValue(surface.VarnishColor.ToVector3());
            _outbackEffect.Parameters["BedColorPale"].SetValue(surface.BedColorPale.ToVector3());
            _outbackEffect.Parameters["VarnishStrength"].SetValue(surface.VarnishStrength);
            _outbackEffect.Parameters["VarnishGloss"].SetValue(surface.VarnishGloss);
            _outbackEffect.Parameters["FlakeColor"].SetValue(surface.FlakeColor.ToVector3());
            _outbackEffect.Parameters["FlakeStrength"].SetValue(surface.FlakeStrength);
            _outbackEffect.Parameters["CaveShade"].SetValue(surface.CaveShade);
            _outbackEffect.Parameters["RibCount"].SetValue(surface.RibCount);
            _outbackEffect.Parameters["RibDepth"].SetValue(surface.RibDepth);
            _outbackEffect.Parameters["RockRelief"].SetValue(surface.RockRelief);
            _outbackEffect.Parameters["SoilColor"].SetValue(surface.SoilColor.ToVector3());
            _outbackEffect.Parameters["SoilColorPale"].SetValue(surface.SoilColorPale.ToVector3());
            _outbackEffect.Parameters["SpinifexColor"].SetValue(surface.SpinifexColor.ToVector3());
            _outbackEffect.Parameters["SpinifexSpacing"].SetValue(MathF.Max(surface.SpinifexSpacing, 0.05f));
            _outbackEffect.Parameters["SpinifexCover"].SetValue(surface.SpinifexCover);
            _outbackEffect.Parameters["SpinifexRelief"].SetValue(surface.SpinifexRelief);
            _outbackEffect.Parameters["AmbientStrength"].SetValue(surface.AmbientStrength);
            _outbackEffect.Parameters["SoilBounce"].SetValue(surface.SoilBounce);

            _outbackEffect.Parameters["HazeTint"].SetValue(air.HazeTint.ToVector3());
            _outbackEffect.Parameters["DustStrength"].SetValue(air.DustStrength);
            _outbackEffect.Parameters["HazeDistance"].SetValue(MathF.Max(air.HazeDistance, 1f));
            //?. because Outback.fx declares it and reads it nowhere: the OpenGL ES build drops such a uniform (#1059)
            _outbackEffect.Parameters["HorizonHazeDistance"]?.SetValue(air.HorizonHazeDistance);

            //The plain is still mostly its own colour where its last fade begins, so the fade may begin as late as the config
            //says and the skyline's pixels show the plain's own edge (#1123): at the far field's usual 600 it laid a pale band
            //along every raised lens's skyline
            _outbackPass.FarFadeStartLatest = air.HorizonHazeDistance;
        }

        /// <summary>
        /// Draws the outback (#112): the formations' discs (#967), then the grid pinned to the camera (snapped to a cell
        /// so the land does not swim) carrying the near-flat spinifex plain, and the far
        /// ring past it, all shaded per pixel by the current dome, the formations' baked shadows and the shared cloud
        /// field. Like the desert it has no point lights, so it sets none.
        /// </summary>
        public override void Draw(in SceneFrame frame)
        {
            _rockDiscs?.Cull(frame.Camera.View * frame.Camera.Projection, Services.FineMeshes);
            _groundDetail.SetValue(Services.FineMeshes && (_layers & OutbackLayer.Crust) != 0 ? 1f : 0f);
            _outbackPass.DrawsGrid = (_layers & OutbackLayer.Plain) != 0;
            _outbackPass.DrawsFarRing = (_layers & OutbackLayer.FarRing) != 0;
            if ((_layers & (OutbackLayer.Plain | OutbackLayer.FarRing | OutbackLayer.Bank | OutbackLayer.Formations)) != 0)
                _outbackPass.Draw(frame, Services.TerrainHoleRadius, _drawRock);
            if (_berm != null && (_layers & OutbackLayer.Stones) != 0)
                _plants.Draw(frame, _bermStones, _outbackConfig.Air.HorizonHazeDistance, detail: true, Services.FineMeshes);
            if (_planting != null)
                _plants.Draw(frame, _plantingDrawn, _outbackConfig.Air.HorizonHazeDistance, _sceneDetail > 0.5f, Services.FineMeshes);
            if ((_layers & OutbackLayer.Birds) != 0) Services.Birds.Draw(frame, _outbackConfig.Birds);
        }

        /// <summary>
        /// The layers drawn (#1102): a measurement dial (<see cref="SceneRenderer.OutbackLayers"/>, the Testbed's <c>outback=</c>),
        /// <see cref="OutbackLayer.All"/> for every other caller. Each layer is drawn or not on the next frame; nothing carries:
        /// the planting's buckets of the kinds named are picked here, and <see cref="OutbackLayer.SunBake"/> off hands the land
        /// and what is planted on it no baked shadow while the bake itself is kept, so turning it back on bakes nothing.
        /// </summary>
        public OutbackLayer Layers
        {
            get => _layers;
            set
            {
                _layers = value;
                _plantingDrawn = _planting == null ? Array.Empty<ScatterBucket>() : Of(_planting, value);
                StateBakedShadow();
            }
        }

        //The formations' baked shadow to everything that stands in it: the land's two meshes, and the plants and stones on it (#1226)
        private void StateBakedShadow()
        {
            Vector4 area = (_layers & OutbackLayer.SunBake) != 0 ? _bakedArea : Vector4.Zero;
            _terrainShadowArea.SetValue(area);
            _plants?.SetTerrainShadow(_sunBake, area);
        }

        private OutbackLayer _layers = OutbackLayer.All;

        //The planting's buckets the layers draw, all of them unless the dial says otherwise
        private ScatterBucket[] _plantingDrawn;

        //The buckets of the planting whose kind is among the layers
        private static ScatterBucket[] Of(OutbackPlanting planting, OutbackLayer layers)
        {
            var kept = new List<ScatterBucket>();
            for (int i = 0; i < planting.Buckets.Length; i++)
                if ((planting.Kinds[i] & layers) != 0) kept.Add(planting.Buckets[i]);
            return kept.ToArray();
        }

        /// <inheritdoc/>
        public override bool HasShadowCasters => _berm != null || _planting != null;

        /// <summary>The bank round the island (#646) and what grows on the plain (#749) cast into the sun's map.</summary>
        public override void DrawShadowCasters(Matrix shadowViewProjection)
        {
            if ((_layers & OutbackLayer.Casters) == 0) return;
            if (_berm != null) _plants.DrawShadowCasters(shadowViewProjection, _berm.Buckets, Services.FineMeshes);
            if (_planting != null) _plants.DrawShadowCasters(shadowViewProjection, _planting.Buckets, Services.FineMeshes);
        }

        internal const int BERM_SEED = 9300;

        //What every stone of the bank shows over the ground at the least: what all but one in twenty show standing level
        internal const float BERM_STONE_SHOWS = 0.1f;

        /// <summary>The bank round the island and its stones, the one planting the backdrop draws and a test reads.</summary>
        internal static IslandBermPlanting PlantBank(GraphicsDevice device, OutbackSceneConfig config, int seed) =>
            new IslandBermPlanting(device, (x, z) => TerrainMirror.Outback(x, z, config), seed,
                earth: config.Surface.SoilColor.ToVector3() * 0.7f, earthDry: config.Surface.RockColorDeep.ToVector3(),
                cover: config.Surface.SoilColor.ToVector3(), coverDry: config.Surface.SoilColorPale.ToVector3(), coverDapple: 0.5f,
                stone: config.Surface.RockColorBright.ToVector3(), stones: 28,
                stoneRadius: (ArenaIsland.RADIUS + 1f, ArenaIsland.RADIUS + 6.5f), stoneSize: (0.15f, 0.6f), stoneShows: BERM_STONE_SHOWS,
                drawn: TerrainMirror.KeptGrid((x, z) => TerrainMirror.Outback(x, z, config), OUTBACK_GRID_N, OUTBACK_EXTENT));

        //The planting's seed, and how far out the formations are listed that it keeps off (past its own reach) and lays fallen
        //blocks under
        internal const int PLANTING_SEED = 7490;
        internal const float PLANTING_REACH = 420f;

        //The bank (#983): drawn as the plain inside the terrain pass, its stones as plants; the planting's buckets still cast
        private ScatterBucket[] _bermStones;
        private IslandBerm.BermMesh _bank;
        private readonly EffectTechnique _bankTechnique;

        //Whether the monoliths' depth is laid before they are shaded (#1137): where the scene supersamples, as for every
        //terrain grid (TerrainPass), on the scene block's own depth state, unless the measurement dial takes it out
        private bool RockDepthFirst => Services.SupersampleFactor > 1 && (_layers & OutbackLayer.RockDepth) != 0
            && Services.GraphicsDevice.DepthStencilState == DepthStencilState.Default;

        private void DrawBank()
        {
            if (_bank == null || (_layers & OutbackLayer.Bank) == 0) return;

            EffectTechnique grid = _outbackEffect.CurrentTechnique;
            _outbackEffect.CurrentTechnique = _bankTechnique;
            _outbackEffect.CurrentTechnique.Passes[0].Apply();

            Services.GraphicsDevice.SetVertexBuffer(_bank.VertexBuffer);
            Services.GraphicsDevice.Indices = _bank.IndexBuffer;
            Services.GraphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _bank.PrimitiveCount);

            _outbackEffect.CurrentTechnique = grid;
        }

        /// <summary>
        /// Bakes the formations' shapes (<see cref="BakeShapes"/>), and their cast shadows over the land (#967) when the sun has
        /// moved since the last bake: <c>Outback.fx</c>'s <c>OutbackHeights</c> lays the land's heights over a square of
        /// <see cref="SUN_BAKE_EXTENT"/> round the arena into a target that lives for the bake alone, and each texel of
        /// <c>OutbackSunBake</c> walks a ray to the sun through them. A sun under the shadow map's own floor bakes nothing
        /// and the land takes no shadow from it, as the map's receivers do.
        /// </summary>
        public override void BeforeShadowMaps(Vector3 sunDirection)
        {
            BakeShapes();

            if (sunDirection.Y <= SceneRenderer.SHADOW_MIN_SUN_HEIGHT)
            {
                _bakedArea = Vector4.Zero;
                StateBakedShadow();
                _bakedSun = Vector3.Zero;
                return;
            }

            int size = Services.FineMeshes ? SUN_BAKE_SIZE : SUN_BAKE_SIZE_COARSE;
            if (_sunBake != null && _sunBake.Width == size && Vector3.DistanceSquared(sunDirection, _bakedSun) < 1e-8f) return;

            GraphicsDevice device = Services.GraphicsDevice;
            if (_sunBake == null || _sunBake.Width != size)
            {
                _sunBake?.Dispose();
                _sunBake = new RenderTarget2D(device, size, size, false, SurfaceFormat.HalfSingle, DepthFormat.None);
            }

            float corner = -SUN_BAKE_EXTENT * Constants.HALF;
            _terrainShadowMap.SetValue((Texture2D)null);

            using (var heights = new RenderTarget2D(device, SUN_BAKE_SIZE, SUN_BAKE_SIZE, false, SurfaceFormat.HalfSingle, DepthFormat.None))
            {
                _bakeArea.SetValue(new Vector4(corner, corner, SUN_BAKE_EXTENT, 1f / SUN_BAKE_SIZE));
                Bake(heights, _drawHeights);

                _bakeArea.SetValue(new Vector4(corner, corner, SUN_BAKE_EXTENT, 1f / size));
                _bakeSun.SetValue(Vector3.Normalize(sunDirection));
                _landHeights.SetValue(heights);
                Bake(_sunBake, _drawSunBake);
                _landHeights.SetValue((Texture2D)null);
            }

            _terrainShadowMap.SetValue(_sunBake);
            _bakedArea = new Vector4(corner, corner, 1f / SUN_BAKE_EXTENT, SUN_BAKE_STRENGTH);
            StateBakedShadow();
            _bakedSun = sunDirection;
        }

        /// <summary>The formations' shapes, if the tier's size of them is not there yet (#1227).</summary>
        private void BakeShapes()
        {
            int size = Services.FineMeshes ? OutbackRockDiscs.ATLAS : OutbackRockDiscs.ATLAS / 2;
            if (_rockDiscs == null || _rockShapes != null && _rockShapes.Width == size) return;

            _rockShapes?.Dispose();
            _rockShapes = new RenderTarget2D(Services.GraphicsDevice, size, size, false, SurfaceFormat.HalfVector4, DepthFormat.None);
            _rockShapesMap.SetValue((Texture2D)null);
            _rockShapesTexel.SetValue(1f / size);

            Bake(_rockShapes, _drawShapeBake);

            _rockShapesMap.SetValue(_rockShapes);
        }

        /// <summary>The host has turned to another scene: the shapes' 34 MB are given back, and baked again in one frame when the
        /// outback is next drawn.</summary>
        public override void Leave()
        {
            _rockShapesMap.SetValue((Texture2D)null);
            _rockShapes?.Dispose();
            _rockShapes = null;
        }

        //The whole of the bound target, through one pass
        private void DrawOver(EffectPass pass)
        {
            Services.GraphicsDevice.SetVertexBuffer(Services.FullScreenQuad);
            pass.Apply();
            Services.GraphicsDevice.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        }

        //Draws a bake into its target and puts back every state it found
        private void Bake(RenderTarget2D target, Action draw)
        {
            GraphicsDevice device = Services.GraphicsDevice;
            BlendState blend = device.BlendState;
            DepthStencilState depth = device.DepthStencilState;
            RasterizerState rasterizer = device.RasterizerState;

            device.SetRenderTarget(target);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            draw();
            device.SetRenderTarget(null);

            device.BlendState = blend;
            device.DepthStencilState = depth;
            device.RasterizerState = rasterizer;
        }

        /// <inheritdoc/>
        public override void Dispose()
        {
            _berm?.Dispose();
            _planting?.Dispose();
            _planting = null;
            _bank?.Dispose();
            _bank = null;
            _berm = null;
            _rockDiscs?.Dispose();
            _rockDiscs = null;
            _sunBake?.Dispose();
            _sunBake = null;
            _rockShapes?.Dispose();
            _rockShapes = null;
            _shimmer?.Dispose();
            _shimmer = null;
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //The monoliths. They stand alone on a flat plain with nothing between them, which is exactly
            //the arrangement a low three-quarter look reads and an overhead one destroys.
            viewpoint = new SceneViewpoint(SceneRenderer.AtBearing(bearing, 330f, _outbackConfig.Terrain.LevelY + 30f),
                2.3f, 12f, 20f, "the monoliths");
            return true;
        }

        /// <inheritdoc/>
        public override IEnumerable<Effect> ShadowReceivers
        {
            get
            {
                yield return _outbackEffect;
                yield return _plants.Effect; //the bank round the island (#646)
            }
        }

        /// <inheritdoc/>
        public override bool TryShadowFit(out float groundY, out float below, out float above)
        {
            //The monoliths are terrain, not props, and they are what a map here has to clear.
            groundY = _outbackConfig.Terrain.LevelY;
            below = _outbackConfig.Terrain.OutcropHeight;
            above = _outbackConfig.Terrain.RockHeight * MathF.Max(_outbackConfig.Terrain.ClusterHeight, 1f);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = _outbackEffect;
            mirror = (x, z) => TerrainMirror.Outback(x, z, _outbackConfig);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            //The land under its bank, the formations in it, and the trunks and the fallen blocks on it (#1345)
            solids = SceneSolids.Outback(_outbackConfig, BERM_SEED + Services.SeedOffset);
            if (_planting != null) solids = solids.With(null, _planting.SolidCylinders, null);
            return true;
        }
    }
}
