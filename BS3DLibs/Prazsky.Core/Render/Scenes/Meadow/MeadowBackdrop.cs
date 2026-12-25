using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The meadow: rolling green hills scattered with flowers on a camera-centred grid under the dome, wind combing the grass.
    /// Moved out of <see cref="SceneRenderer"/> whole in #580 — the config, the effect and its <see cref="TerrainPass"/>,
    /// the push, the reduced program, the draw, the viewpoint, the shadow map's fit and receiver, and the terrain probe
    /// <c>mirrorcheck</c> reads. See "The meadow (Testbed)" in docs/scenes.md.
    /// </summary>
    internal sealed class MeadowBackdrop : Backdrop
    {
        private MeadowSceneConfig _meadowConfig = new();

        //The tier the effect's program was last picked for: the constructor's, then every OnDetailChanged
        private float _sceneDetail;

        private readonly Effect _meadowEffect;

        //What stands in the meadow (#609), on the savanna's instanced path: the planting, and the one plant
        //material every scene that plants shares (Acacia.fx, loaded once by the content manager for both)
        private readonly GraphicsDevice _graphicsDevice;
        private readonly PlantPass _plants;
        private MeadowScatter _scatter;

        //Its camera grid and the pass that draws it (#580)
        private readonly TerrainPass _meadowPass;

        //The brook's groove and the pond's crater (#892): the patch that draws the cut, which the camera grid is far too
        //coarse to carry, and the water in it; drawn through the meadow's own effect by the programs resolved here once
        //(BestPractices §1). See MeadowCarve for the cut and MeadowPatchGeometry for the meshes.
        private MeadowPatch _patch;

        //The lens' frustum for the patch's chunks (#924): a class, so held and re-pointed rather than built per frame
        private readonly BoundingFrustum _patchFrustum = new(Matrix.Identity);
        private readonly EffectTechnique _carvedTechnique, _carvedReducedTechnique, _carvedDepthTechnique, _bedTechnique, _waterTechnique;

        //The grass standing up (#1340): null where the effect has no blades (OpenGL ES, whose tiers never draw them); and the
        //sward the field darkens under them, told to the field's programs when whether they are drawn changes
        private MeadowBlades _blades;
        private readonly EffectParameter _bladeSwardParam;
        private bool? _swardBound;

        //The flowers standing up (#1340), null as the blades are; and whether the field is told they are drawn, so it paints no
        //flower under one standing over it (FlowerStand)
        private MeadowFlowers _flowers;
        private readonly EffectParameter _flowerStandParam;
        private bool? _standBound;

        //The butterflies over them, the dragonflies over the water and the bees at the flowers (#1340), null as the blades are
        private MeadowButterflies _butterflies;
        private MeadowDragonflies _dragonflies;
        private MeadowBees _bees;

        //The detailed butterflies and bees near the lens on High and Ultra (#1421), null where the effect has no programs for any
        //insect (OpenGL ES), and the model the effect was last told of (InsectDetail)
        private MeadowInsects _insects;
        private MeadowInsectModel _insectsBound;
        private readonly EffectParameter _insectDetailParam;

        //The butterflies and the bees a close shot gathers by the pond (#1406, MeadowPosy): how far into it the shot is, seconds,
        //or none cued; and whether the effect holds a group from the frame before
        private float? _insectCue;
        private bool _gatherBound;
        private readonly EffectParameter _insectGatherParam;

        //The pollen in the air (#1340): the snow's specks through the meadow's own clone of Snow.fx, its look pushed once;
        //null on a phone, whose Snow.fx is the snow's alone (Snowfall.Look.Scatters), as the blades are
        private readonly Effect _pollenEffect;
        private readonly Snowfall.Look _pollenLook;

        //The sun's shafts (#1340), null on a phone (GraphicsSupport.SunShafts)
        private readonly SunShafts _shafts;

        //The balls that fall into the pond (#1412)
        private readonly WaterSplashes _splashes = new();
        private readonly SplashRenderer _splashRenderer;

        //The camera grid's vertices a side and its extent: internal because the planting seats a bench's feet on the ground it draws
        internal const int MEADOW_GRID_N = 220;
        internal const float MEADOW_EXTENT = 1200f;

        //Look/tuning parameters (hills, clearing, grass colours, ambient, haze, wind, relief) and the
        //wildflowers now live in MeadowSceneConfig (Flowers = FlowersConfig); read from _meadowConfig.

        /// <summary>
        /// Loads the effect, takes its grid through its <see cref="TerrainPass"/> and pushes the config at it, picking
        /// the program for <paramref name="sceneDetail"/> (the renderer's tier at load) as it does.
        /// </summary>
        public MeadowBackdrop(BackdropServices services, ContentManager content, float sceneDetail) : base(services)
        {
            _sceneDetail = sceneDetail;

            //--- Meadow: a smooth rolling displaced grid scattered with flowers
            _meadowEffect = content.Load<Effect>("Shaders/Meadow");
            _meadowPass = new TerrainPass(Services, _meadowEffect, MEADOW_GRID_N, MEADOW_EXTENT, "MeadowTime");
            _carvedTechnique = _meadowEffect.Techniques["MeadowCarved"];
            _carvedReducedTechnique = _meadowEffect.Techniques["MeadowCarvedReduced"];
            _carvedDepthTechnique = _meadowEffect.Techniques["MeadowCarvedDepth"];
            _bedTechnique = _meadowEffect.Techniques["MeadowBed"];
            _waterTechnique = _meadowEffect.Techniques["MeadowWater"];

            ApplyMeadowParameters();

            _graphicsDevice = services.GraphicsDevice;
            _patch = new MeadowPatch(_graphicsDevice, _meadowConfig);
            _plants = new PlantPass(services, content);

            _scatter = new MeadowScatter(_graphicsDevice, _meadowConfig, MeadowScatter.DEFAULT_SEED + Services.SeedOffset);

            EffectTechnique bladesTechnique = _meadowEffect.Techniques["MeadowBlades"];
            if (bladesTechnique != null) _blades = new MeadowBlades(_graphicsDevice, _meadowEffect, bladesTechnique);
            EffectTechnique flowersTechnique = _meadowEffect.Techniques["MeadowFlowers"];
            if (flowersTechnique != null)
                _flowers = new MeadowFlowers(_graphicsDevice, _meadowEffect, flowersTechnique, _meadowConfig.Flowers.Spacing);
            EffectTechnique butterfliesTechnique = _meadowEffect.Techniques["MeadowButterflies"];
            if (butterfliesTechnique != null) _butterflies = new MeadowButterflies(_graphicsDevice, _meadowEffect, butterfliesTechnique);
            EffectTechnique dragonfliesTechnique = _meadowEffect.Techniques["MeadowDragonflies"];
            if (dragonfliesTechnique != null) _dragonflies = new MeadowDragonflies(_graphicsDevice, dragonfliesTechnique);
            _insectGatherParam = _meadowEffect.Parameters["InsectGather"];
            EffectTechnique beesTechnique = _meadowEffect.Techniques["MeadowBees"];
            if (beesTechnique != null) _bees = new MeadowBees(_graphicsDevice, _meadowEffect, beesTechnique, _meadowConfig.Flowers.Spacing);
            _insectDetailParam = _meadowEffect.Parameters["InsectDetail"];
            if (MeadowInsects.Has(_meadowEffect)) _insects = new MeadowInsects(_graphicsDevice, _meadowEffect, _meadowConfig);
            _pollenEffect = content.Load<Effect>("Shaders/Snow").Clone();
            _pollenLook = Snowfall.Prepare(_pollenEffect, _meadowConfig.Pollen);
            if (!_pollenLook.Scatters)
            {
                _pollenEffect.Dispose();
                _pollenEffect = null;
                _pollenLook = null;
            }

            if (GraphicsSupport.SunShafts)
                _shafts = new SunShafts(_graphicsDevice, content.Load<Effect>("Shaders/SunShafts"), _meadowConfig.Shafts);

            _splashRenderer = new SplashRenderer(_graphicsDevice, content, SPLASH_WHITE, _meadowConfig.HorizonHazeDistance, SPLASH_CROWN);

            _bladeSwardParam = _meadowEffect.Parameters["BladeSward"];
            _flowerStandParam = _meadowEffect.Parameters["FlowerStand"];
            _shadeMapParam = _meadowEffect.Parameters["ShadeMap"];
            _shadeFrameParam = _meadowEffect.Parameters["ShadeFrame"];
            _noShade = new Texture2D(_graphicsDevice, 1, 1, false, SurfaceFormat.Color);
            _noShade.SetData(new[] { Color.White });
            _shadeMapParam.SetValue(_noShade);
            _shadeFrameParam.SetValue(Vector4.Zero);
        }

        //The shade map (#1340, MeadowShadeMap): baked the first time High or Ultra draws the field and again when the
        //dome's sun has moved (a level's own sky, the editor's B), never per frame; below High the field's programs are
        //told there is none (ShadeFrame zero) and a one-texel white stands in the sampler.
        private readonly EffectParameter _shadeMapParam, _shadeFrameParam;
        private readonly Texture2D _noShade;
        private Texture2D _shadeTexture;
        private Vector3 _shadeSun;
        private bool _shadeBound;

        //A sun that has turned less than this (about half a degree) keeps its map
        private const float SHADE_SUN_MOVED = 1e-4f;

        private void BindShade(Vector3 sunDirection)
        {
            bool shaded = Services.FineMeshes && (Layers & MeadowLayer.Shade) != 0 && _scatter?.Figures != null;
            if (shaded && (_shadeTexture == null || Vector3.DistanceSquared(sunDirection, _shadeSun) > SHADE_SUN_MOVED))
            {
                MeadowShadeMap map = MeadowShadeMap.Bake(_scatter.Figures, sunDirection, (x, z) => TerrainMirror.MeadowGround(x, z, _meadowConfig));
                _shadeTexture ??= new Texture2D(_graphicsDevice, MeadowShadeMap.SIZE, MeadowShadeMap.SIZE, true, SurfaceFormat.Color);
                for (int level = 0; level < map.LevelCount; level++)
                {
                    Color[] texels = map.Level(level);
                    _shadeTexture.SetData(level, null, texels, 0, texels.Length);
                }

                _shadeSun = sunDirection;
                _shadeBound = false;
            }

            if (shaded == _shadeBound) return;

            _shadeBound = shaded;
            _shadeMapParam.SetValue(shaded ? _shadeTexture : _noShade);
            _shadeFrameParam.SetValue(shaded
                ? new Vector4(MeadowShadeMap.ORIGIN, 1f / (MeadowShadeMap.SIZE * MeadowShadeMap.TEXEL), MeadowShadeMap.TEXEL)
                : Vector4.Zero);
        }

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Meadow;

        /// <inheritdoc/>
        public override SceneConfig Config => _meadowConfig;

        /// <summary>
        /// The meadow's full field or its reduced one (#281): the grass material's clumps and blade
        /// strokes are the two near-field terms that cost, and the reduced program drops both. By technique for
        /// the reason <c>SceneRenderer.SelectDetailTechniques</c> gives.
        /// </summary>
        private void SelectMeadowTechnique() =>
            _meadowEffect.CurrentTechnique = _meadowEffect.Techniques[_sceneDetail > 0.5f ? "Meadow" : "MeadowReduced"];

        private void ApplyMeadowParameters()
        {
            SelectMeadowTechnique();

            _meadowEffect.Parameters["MeadowLevelY"].SetValue(_meadowConfig.LevelY);
            _meadowEffect.Parameters["HillHeight"].SetValue(_meadowConfig.HillHeight);
            _meadowEffect.Parameters["ClearingRadius"].SetValue(_meadowConfig.ClearingRadius);
            _meadowEffect.Parameters["ClearingTransition"].SetValue(_meadowConfig.ClearingTransition);
            _meadowEffect.Parameters["ClearingRelief"].SetValue(_meadowConfig.ClearingRelief);
            _meadowEffect.Parameters["GrassColor"].SetValue(_meadowConfig.GrassColor.ToVector3());
            _meadowEffect.Parameters["GrassColorDark"].SetValue(_meadowConfig.GrassColorDark.ToVector3());
            _meadowEffect.Parameters["AmbientStrength"].SetValue(_meadowConfig.AmbientStrength);
            _meadowEffect.Parameters["HorizonHazeDistance"].SetValue(_meadowConfig.HorizonHazeDistance);
            _meadowEffect.Parameters["WindDirection"].SetValue(_meadowConfig.Wind.ToVector2());
            _meadowEffect.Parameters["WindRippleSpeed"].SetValue(_meadowConfig.WindRippleSpeed);
            _meadowEffect.Parameters["WindRippleFrequency"].SetValue(_meadowConfig.WindRippleFrequency);
            _meadowEffect.Parameters["WindRippleStrength"].SetValue(_meadowConfig.WindRippleStrength);
            _meadowEffect.Parameters["GrassReliefStrength"].SetValue(_meadowConfig.GrassReliefStrength);
            _meadowEffect.Parameters["GrassReliefFrequency"].SetValue(_meadowConfig.GrassReliefFrequency);
            _meadowEffect.Parameters["GrassTipColor"].SetValue(_meadowConfig.GrassTipColor.ToVector3());
            _meadowEffect.Parameters["GrassTipStrength"].SetValue(_meadowConfig.GrassTipStrength);
            _meadowEffect.Parameters["GrassClumpSize"].SetValue(_meadowConfig.GrassClumpSize);
            _meadowEffect.Parameters["GrassClumpStrength"].SetValue(_meadowConfig.GrassClumpStrength);
            _meadowEffect.Parameters["GrassDryPatchStrength"].SetValue(_meadowConfig.GrassDryPatchStrength);
            _meadowEffect.Parameters["GrassSheenStrength"].SetValue(_meadowConfig.GrassSheenStrength);
            _meadowEffect.Parameters["GrassTranslucency"].SetValue(_meadowConfig.GrassTranslucency);
            _meadowEffect.Parameters["FlowerDensity"].SetValue(_meadowConfig.Flowers.Density);
            _meadowEffect.Parameters["FlowerSpacing"].SetValue(_meadowConfig.Flowers.Spacing);
            _meadowEffect.Parameters["FlowerSize"].SetValue(_meadowConfig.Flowers.Size);
            _meadowEffect.Parameters["PathBearing"].SetValue(_meadowConfig.PathBearing);
            _meadowEffect.Parameters["PathWidth"].SetValue(_meadowConfig.PathWidth);
            _meadowEffect.Parameters["PathMeander"].SetValue(_meadowConfig.PathMeander);
            _meadowEffect.Parameters["BrookBearing"].SetValue(_meadowConfig.BrookBearing);
            _meadowEffect.Parameters["BrookWidth"].SetValue(_meadowConfig.BrookWidth);
            _meadowEffect.Parameters["BrookMeander"].SetValue(_meadowConfig.BrookMeander);
            //The pond the brook runs into and the knoll the path climbs to its tree (#609's third round)
            (float pondX, float pondZ) = MeadowPath.PondCentre(_meadowConfig);
            _meadowEffect.Parameters["PondCentre"].SetValue(new Vector2(pondX, pondZ));
            _meadowEffect.Parameters["PondRadius"].SetValue(_meadowConfig.PondRadius);
            _meadowEffect.Parameters["PondLevel"].SetValue(MeadowCarve.PondLevel(_meadowConfig));
            (float axisX, float axisZ) = MeadowTerrace.Axis(_meadowConfig);
            _meadowEffect.Parameters["TerraceAxis"].SetValue(new Vector2(axisX, axisZ));
            //Where the brook's centreline crosses the pond's shore, round which the two waters are blended into one (#970)
            _meadowEffect.Parameters["BrookMouth"].SetValue(MeadowCarve.BrookMouth(_meadowConfig));
            (float knollX, float knollZ) = MeadowPath.PathEnd(_meadowConfig);
            _meadowEffect.Parameters["KnollCentre"].SetValue(new Vector2(knollX, knollZ));
            _meadowEffect.Parameters["KnollRadius"].SetValue(_meadowConfig.KnollRadius);
            _meadowEffect.Parameters["KnollHeight"].SetValue(_meadowConfig.KnollHeight);

            //Where the camera grid's vertices fall, in cells (#892): it is snapped to whole cells round the camera, so its
            //vertices are always at (k + this) cells, and the patch eases onto exactly the triangles it draws
            _meadowEffect.Parameters["CoarseGridPhase"].SetValue(ShaderMath.Frac((MEADOW_GRID_N - 1) * 0.5f));
        }

        /// <inheritdoc/>
        public override void OnDetailChanged(float sceneDetail)
        {
            _sceneDetail = sceneDetail;
            SelectMeadowTechnique();
        }

        /// <summary>
        /// Draws the meadow: the grid pinned to the camera (snapped so it does not swim), rolling green hills
        /// scattered with flowers, wind combing the grass, shadowed by the shared cloud field.
        /// </summary>
        public override void Draw(in SceneFrame frame)
        {
            BindShade(frame.SunDirection);
            bool blades = DrawsBlades;
            if (blades != _swardBound)
            {
                _swardBound = blades;
                _bladeSwardParam?.SetValue(new Vector4(blades ? MeadowBlades.SWARD : 0f, MeadowBlades.FAR, MeadowBlades.KeepAll(0), 0f));
            }
            bool flowers = DrawsFlowers;
            if (flowers != _standBound)
            {
                _standBound = flowers;
                _flowerStandParam?.SetValue(new Vector4(flowers ? 1f : 0f, MeadowFlowers.FULL, MeadowFlowers.DOWN, MeadowFlowers.FAR));
            }
            _meadowPass.DrawsGrid = (Layers & MeadowLayer.Field) != 0;
            _meadowPass.DrawsFarRing = (Layers & MeadowLayer.FarRing) != 0;
            if ((Layers & (MeadowLayer.Field | MeadowLayer.FarRing)) != 0) _meadowPass.Draw(frame, Services.TerrainHoleRadius);
            if ((Layers & MeadowLayer.Cut) != 0) DrawCut(frame.Camera);
            bool butterflies = DrawsButterflies, dragonflies = DrawsDragonflies;
            bool bees = DrawsBees;
            if (blades || flowers || butterflies || dragonflies || bees) DrawStanding(frame.Camera, blades, flowers, butterflies, dragonflies, bees);
            if ((Layers & MeadowLayer.Plants) != 0) DrawPlanting(frame);
        }

        /// <summary>
        /// The layers drawn (#1028): a measurement dial (<see cref="SceneRenderer.MeadowLayers"/>, the Testbed's <c>meadow=</c>),
        /// <see cref="MeadowLayer.All"/> for every other caller. Each layer is drawn or not on the next frame; nothing carries.
        /// </summary>
        public MeadowLayer Layers { get; set; } = MeadowLayer.All;

        /// <summary>
        /// The brook's groove and the pond's crater (#892), into the hole the camera grid left for them: the pass has set
        /// the camera, the sky, the clouds and the far fade on the effect, and left the far ring's clip off. Opaque and
        /// uncull'd as the grid is, and after it, its chunks nearest the lens first: its program never discards, so the
        /// early depth test throws away what the grid or a nearer bank already hides. A chunk outside the lens' frustum is not
        /// drawn at all, and on the tiers that supersample the depth of the chunks near the lens is laid first so that every pixel
        /// of them is shaded once (#924, <see cref="MeadowPatch.DrawGround"/>). On every tier the meadow draws (the Potato path has its own ground); its
        /// cost is in "The brook's groove and the pond's crater" in docs/scenes/meadow.md.
        /// </summary>
        private void DrawCut(Prazsky.Core.Camera.ICamera camera)
        {
            if (_patch == null) return;

            _patchFrustum.Matrix = camera.View * camera.Projection;

            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _patch.DrawGround(_graphicsDevice, _carvedDepthTechnique.Passes[0], (_sceneDetail > 0.5f ? _carvedTechnique : _carvedReducedTechnique).Passes[0],
                _bedTechnique.Passes[0], camera.Position, _patchFrustum, Services.LaysTerrainDepth);
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        //Which model of the insects this tier draws: none on Low and on a phone, the simple ones on Medium, the detailed ones near
        //the lens on High and Ultra (#1421)
        private MeadowInsectModel InsectModel => MeadowInsects.ModelFor(_sceneDetail, Services.FineMeshes, _insects != null);

        //Whether the blades, the flowers, the butterflies, the dragonflies and the bees are drawn this frame: the blades with High
        //and Ultra's finer meshes and the field's full program, the insects and the flowers the bees sit on wherever insects are, and
        //each its layer
        private bool DrawsBlades =>
            _blades != null && Services.FineMeshes && _sceneDetail > 0.5f && (Layers & MeadowLayer.Blades) != 0;
        private bool DrawsFlowers =>
            _flowers != null && InsectModel != MeadowInsectModel.None && (Layers & MeadowLayer.Flowers) != 0;
        private bool DrawsButterflies =>
            _butterflies != null && InsectModel != MeadowInsectModel.None && (Layers & MeadowLayer.Butterflies) != 0;
        private bool DrawsDragonflies =>
            _dragonflies != null && InsectModel != MeadowInsectModel.None && (Layers & MeadowLayer.Dragonflies) != 0;
        private bool DrawsBees =>
            _bees != null && InsectModel != MeadowInsectModel.None && (Layers & MeadowLayer.Bees) != 0;
        private bool DrawsPollen =>
            _pollenLook != null && Services.Snowfall != null && Services.FineMeshes && _sceneDetail > 0.5f && (Layers & MeadowLayer.Pollen) != 0;
        private bool DrawsShafts =>
            _shafts != null && Services.FineMeshes && _sceneDetail > 0.5f && (Layers & MeadowLayer.Shafts) != 0;

        /// <summary>The sun's shafts between the crowns' leaves, the blades at the lens and whatever else hides it (#1340), on a
        /// desktop's High and Ultra. The planting casts them by standing before the sky; nothing here is drawn for them.</summary>
        public override SunShafts SunShaftsFor(in SceneFrame frame, float sunlight) =>
            DrawsShafts && _shafts.Aim(frame, sunlight) ? _shafts : null;

        /// <summary>The detailed bees' wings, which are blended over what is behind them (#1421), and
        /// the pollen in the air on a desktop's High and Ultra (#1340), after the cluster as the snow is: the shared
        /// flake buffer through the meadow's own clone of <c>Snow.fx</c>, held in the world and lit up against the sun where the
        /// cloud deck lets it through. None on a phone, as none of the meadow's life is.</summary>
        public override void DrawOverlays(in SceneFrame frame)
        {
            if (DrawsBees && InsectModel == MeadowInsectModel.Detailed) _insects.DrawFilms(_graphicsDevice);
            if (DrawsPollen) Services.Snowfall.Draw(frame, _pollenLook, _meadowConfig.Pollen);
        }

        /// <summary>
        /// Gathers the butterflies and the bees at <see cref="MeadowPosy"/> for a shot from beside it, <paramref name="seconds"/>
        /// into it: called for every frame the shot moves on, and held through those it does not (a pause) until the lens has left
        /// the place.
        /// </summary>
        public void CueInsects(float seconds) => _insectCue = seconds;

        /// <summary>Whether this tier draws the detailed butterflies and bees and the flowers they fly to, so that a shot of them from
        /// beside has a subject: the simple models are made for a distance and come apart in it.</summary>
        public bool DrawsInsects => InsectModel == MeadowInsectModel.Detailed && DrawsButterflies && DrawsBees && DrawsFlowers;

        //Hands the effect the group this frame draws, or none; and forgets the cue once the lens is gone from it
        private bool GatherInsects(Vector3 lens)
        {
            if (_insectCue is float seconds)
            {
                if (Vector2.Distance(new Vector2(lens.X, lens.Z), MeadowPosy.CENTRE) <= MeadowPosy.LENS_WITHIN)
                {
                    _insectGatherParam?.SetValue(new Vector4(MeadowPosy.CENTRE, MeadowPosy.REACH, MeadowPosy.CLOCK + seconds));
                    return _gatherBound = true;
                }

                _insectCue = null;
            }

            if (_gatherBound) _insectGatherParam?.SetValue(Vector4.Zero);
            return _gatherBound = false;
        }

        /// <summary>
        /// The grass and the flowers standing up, the butterflies over them, the dragonflies over the water and the bees at the
        /// flowers (#1340, <see cref="MeadowBlades"/>, <see cref="MeadowFlowers"/>, <see cref="MeadowButterflies"/>,
        /// <see cref="MeadowDragonflies"/>, <see cref="MeadowBees"/>, <see cref="MeadowInsects"/>), after the ground and the cut so the early
        /// depth test throws away what a rise hides, and before the planting. Opaque and not culled: a blade, a petal and a wing
        /// have two faces. The effect holds the camera and the field the field's pass set this frame.
        /// </summary>
        private void DrawStanding(Prazsky.Core.Camera.ICamera camera, bool blades, bool flowers, bool butterflies, bool dragonflies, bool bees)
        {
            Vector3 lens = camera.Position;
            float ground = TerrainMirror.MeadowGround(lens.X, lens.Z, _meadowConfig);
            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            if (blades) _blades.Draw(_graphicsDevice, lens, camera.Projection, ground);
            if (flowers) _flowers.Draw(_graphicsDevice, lens, camera.Projection, ground);
            bool gathered = GatherInsects(lens);
            MeadowInsectModel model = InsectModel;
            if (model != _insectsBound)
            {
                _insectsBound = model;
                _insectDetailParam?.SetValue(MeadowInsects.Reach(model));
            }
            if (butterflies && gathered) _butterflies.DrawGathered(_graphicsDevice);
            else if (butterflies) _butterflies.Draw(_graphicsDevice, lens);
            if (dragonflies) _dragonflies.Draw(_graphicsDevice);
            if (bees) _bees.Draw(_graphicsDevice, lens, ground);
            if (model == MeadowInsectModel.Detailed && (bees || butterflies)) _insects.Draw(_graphicsDevice, lens, ground, bees, butterflies, gathered);
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// The water in the cut (#892): a surface of its own at the water's level, after the planting so a reed's foot is
        /// under it, blended over the cut's bed and reading the depth without writing it, so the banks hide its edge. The
        /// effect still holds this frame's camera, sky and clouds from <see cref="Draw"/>. It lies below everything in the arena
        /// and the lens is over it, so it is never in front of the gun or the cluster: all of it goes with the setting. The rings of
        /// the balls that went in (#1412) are laid on it, the banks hiding their edge as they hide the water's; the crowns stand over
        /// it, before or after the arena by the side they stand on.
        /// </summary>
        public override void DrawGrounded(in SceneFrame frame, GroundedPart part)
        {
            if (_patch == null || (Layers & MeadowLayer.Water) == 0) return;
            if (part != GroundedPart.BeforeArena) DrawWater(frame);
            _splashRenderer.DrawCrowns(frame, _splashes, surface: null, part);
        }

        private void DrawWater(in SceneFrame frame)
        {
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _waterTechnique.Passes[0].Apply();
            _patch.DrawWater(_graphicsDevice);
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            _splashRenderer.DrawRings(frame, _splashes, surface: null, Vector2.Zero);
        }

        /// <inheritdoc/>
        public override bool TryGetWater(out SceneWater water)
        {
            water = SceneWater.Pond(_meadowConfig);
            return true;
        }

        /// <inheritdoc/>
        public override void Splash(Vector3 at, float speed, float time) => _splashes.Add(at, speed, time);

        /// <summary>The pond's: its level stands over the whole meadow's floor, so only inside its own round. The brook holds a ball in
        /// sight and fades nothing (<see cref="SceneWater.Pond"/>).</summary>
        public override bool TryGetSubmerge(out SubmergeFade fade)
        {
            (float x, float z) = MeadowPath.PondCentre(_meadowConfig);
            fade = new SubmergeFade(MeadowCarve.PondWaterLevel(_meadowConfig), SUBMERGE_FADE, POND_BODY,
                new Vector2(x, z), _meadowConfig.PondRadius * MeadowPath.POND_OUTLINE_MAX, Within: true);
            return true;
        }

        //About as deep as the pond's murk lets a thing be seen (POND_MURK in Meadow.fx)
        private const float SUBMERGE_FADE = 1f;

        /// <summary>The pond water's own dark body, <c>POND_BODY</c> in <c>Meadow.fx</c>.</summary>
        private static readonly Vector3 POND_BODY = new(0.035f, 0.05f, 0.045f);

        /// <summary>Thrown water's own colour here: the brook's foam (<c>FOAM</c> in <c>Meadow.fx</c>).</summary>
        private static readonly Vector3 SPLASH_WHITE = new(0.75f, 0.78f, 0.76f);

        /// <summary>The crown a ball throws in the pond, in the sizes it has in every other water (#1422, the owner: "make the crown
        /// about twice as large"): the pond is seen from behind the gun, over 80 units away and almost edge on, where the crown is
        /// all there is of a splash. The ring keeps its size: at 1.6 times it was a faint thread more from there, and ran out to
        /// the banks.</summary>
        internal const float SPLASH_CROWN = 2f;

        /// <summary>
        /// Everything planted (#609), opaque and depth-writing after the grass, one instanced draw per bucket — the
        /// savanna's own draw, lit from the same sun and dome as the field. The haze distance is stated per frame:
        /// the plant material is one effect the savanna shares, and it hazes to its own distance.
        /// </summary>
        private void DrawPlanting(in SceneFrame frame)
        {
            if (_scatter == null) return;
            _plants.Draw(frame, _scatter.Buckets, _meadowConfig.HorizonHazeDistance, _sceneDetail > 0.5f, Services.FineMeshes);
        }

        /// <inheritdoc/>
        public override bool HasShadowCasters => _scatter != null;

        /// <summary>The planting casts into the sun's map (#609, #469's own path): the oaks, the hedges, the bales.</summary>
        public override void DrawShadowCasters(Matrix shadowViewProjection)
        {
            if (_scatter == null) return;
            _plants.DrawShadowCasters(shadowViewProjection, _scatter.Buckets, Services.FineMeshes);
        }

        /// <summary>The old trees, the bench and the low solids, for a camera to point at and keep out of (#609, #893).</summary>
        public MeadowFigures Figures => _scatter?.Figures;

        /// <inheritdoc/>
        public override void Dispose()
        {
            _scatter?.Dispose();
            _scatter = null;
            _patch?.Dispose();
            _patch = null;
            _blades?.Dispose();
            _blades = null;
            _flowers?.Dispose();
            _flowers = null;
            _butterflies?.Dispose();
            _butterflies = null;
            _dragonflies?.Dispose();
            _dragonflies = null;
            _bees?.Dispose();
            _bees = null;
            _insects?.Dispose();
            _insects = null;
            _pollenEffect?.Dispose();
            _shafts?.Dispose();
            _splashRenderer?.Dispose();
            _shadeTexture?.Dispose();
            _shadeTexture = null;
            _noShade?.Dispose();
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //THE HILLS, FROM DOWN IN THE GRASS. ⚠ This shot used to name the FLOWERS and stand 70 units
            //out at one unit over the grass, on the argument that a meadow's subject is small and that
            //any of the other scenes' distances would show nothing but green. The owner played it and
            //it is the opposite that happened: 70 units is twenty-five INSIDE the flat clearing, so the
            //lens looked down at level ground with the hills starting behind the look-at, and the first
            //establishing shot of the game was a green carpet with no horizon in it at all.
            //
            //The flowers were never showable anyway — spacing 2.2 and size 0.22 — and "so the grass can
            //be seen" is about the grass's own shading: the tips, the tufts, the wind bands and the
            //translucency, all of which read at a low raking angle and none of which reads from above.
            //So the look-at goes out ONTO the rise (past ClearingRadius, a third of the way up the
            //hills) and the elevation goes NEGATIVE, which is what actually puts the lens near the
            //ground: elevation is measured from the tour's centre, and that centre is the level's own
            //camera target up at the hanging cluster — six degrees off THAT still rides high over a
            //meadow whose ground is fourteen units below the arena plane.
            viewpoint = new SceneViewpoint(
                SceneRenderer.AtBearing(bearing,
                    _meadowConfig.ClearingRadius + _meadowConfig.ClearingTransition * 0.55f,
                    _meadowConfig.LevelY + _meadowConfig.HillHeight * 0.30f),
                1.8f, -7f, 0f, "the hills");
            return true;
        }

        /// <inheritdoc/>
        public override IEnumerable<Effect> ShadowReceivers
        {
            get
            {
                yield return _meadowEffect; //#471, and the first chapter plays here
                yield return _plants.Effect;  //and what stands on it (#609)
            }
        }

        /// <inheritdoc/>
        public override bool TryShadowFit(out float groundY, out float below, out float above)
        {
            groundY = _meadowConfig.LevelY;
            below = _meadowConfig.HillHeight * 0.5f;
            above = _meadowConfig.HillHeight;
            return true;
        }

        /// <summary>On (#1340): under the meadow's low sun an old tree on the hills towards it lost half its shadow along a
        /// straight line.</summary>
        public override bool WholeThrow => true;

        /// <inheritdoc/>
        public override bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = _meadowEffect;
            mirror = (x, z) => TerrainMirror.Meadow(x, z, _meadowConfig);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            solids = SceneSolids.Meadow(_meadowConfig, MeadowScatter.DEFAULT_SEED + Services.SeedOffset);

            //And what is planted on it (#1344), once it is planted: the boles, the bales, the boulders, the bench, the fences
            if (_scatter != null) solids = solids.With(_scatter.SolidBoxes, _scatter.SolidCylinders, null);
            return true;
        }
    }
}
