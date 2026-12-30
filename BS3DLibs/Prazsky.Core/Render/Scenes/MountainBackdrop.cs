using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The mountains: a snow basin ringed by ridged peaks on a camera-centred grid under the dome, and the falling
    /// snow over it. Moved out of <see cref="SceneRenderer"/> whole in #580 — the config, the effect and its
    /// <see cref="TerrainPass"/>, the push, the reduced program, the draw, its own clone of <c>Snow.fx</c> and the
    /// snow overlay (the flake buffer is the shared <see cref="Snowfall"/>), the viewpoint, the shadow map's fit and
    /// receiver, and the terrain probe <c>mirrorcheck</c> reads. See "The mountains (Testbed)" in docs/scenes.md.
    /// </summary>
    internal sealed class MountainBackdrop : Backdrop
    {
        private MountainSceneConfig _mountainConfig = new();

        private readonly Effect _mountainEffect;

        //Its camera grid and the pass that draws it (#580)
        private readonly TerrainPass _mountainPass;

        //Finer than the first version (240) so the craggier peaks resolve; needs the 32-bit index buffer (360*360
        //vertices overflow a 16-bit one). Per-vertex base normal, per-pixel rock relief on top (see Mountain.fx)
        internal const int MOUNTAIN_GRID_N = 360;
        internal const float MOUNTAIN_EXTENT = 1200f;

        //High and Ultra's grid (#781, SceneRenderer.FineMeshes): twice as fine, 1.67 units a cell, for the field's sixth
        //octave - its ridges run about 4 units apart, the two and a bit cells a period the coarse grid gives the fifth.
        //Drawn with the "MountainFine" program, which the coarse grid could not carry. 518 400 vertices, a million
        //triangles; what it costs is in "High and Ultra's range" in docs/scenes/mountains.md. A pass of its own, taken
        //on the first draw that wants it and kept: a tier switched back and forth (or the Testbed's alt=finemeshes)
        //then never rebuilds a grid, where SetGrid on one pass would free it and build it again each time. Its quads run
        //NEAR FIRST (TerrainGridCache) and its program cuts the island's hole in the vertex shader rather than with
        //clip(), so the depth test rejects what a nearer ridge hides before it is shaded (see InHole in Mountain.fx).
        internal const int FINE_GRID_N = 720;
        private TerrainPass _finePass;

        //The three programs, resolved once (BestPractices §1), and which one the last draw used
        private readonly EffectTechnique _authoredTechnique, _reducedTechnique, _fineTechnique;
        private EffectTechnique _drawnTechnique;
        private float _sceneDetail = 1f;

        //Look/tuning parameters (heights, clearing, snow/rock colours, snowline, rock relief, ambient, haze)
        //now live in MountainSceneConfig; the backdrop reads them from _mountainConfig.

        //The mountain's own clone of Snow.fx (#580), its SnowConfig's look pushed once at load; the aurora's
        //is its backdrop's. The two used to share one effect and re-push eleven values every frame, so that
        //the slots held whichever scene was actually being drawn.
        private readonly Effect _mountainSnowEffect;
        private readonly Snowfall.Look _mountainSnowLook;

        //The bank the island sits in (#608): a drift of snow over scree against the drum, stones showing through it
        private readonly PlantPass _plants;
        private IslandBermPlanting _berm;
        internal const int BERM_STONES = 80;

        //The sun's shafts (#1442), null on a phone (GraphicsSupport.SunShafts)
        private readonly SunShafts _shafts;

        /// <summary>Loads the effect, takes its grid through its <see cref="TerrainPass"/>, pushes the config at it and clones the snow.</summary>
        public MountainBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            //--- Mountain: a ridged displaced grid
            _mountainEffect = content.Load<Effect>("Shaders/Mountain");
            _mountainPass = new TerrainPass(Services, _mountainEffect, MOUNTAIN_GRID_N, MOUNTAIN_EXTENT, null);
            _authoredTechnique = _mountainEffect.Techniques["Mountain"];
            _reducedTechnique = _mountainEffect.Techniques["MountainReduced"];
            _fineTechnique = _mountainEffect.Techniques["MountainFine"];

            ApplyMountainParameters();

            _mountainSnowEffect = content.Load<Effect>("Shaders/Snow").Clone();
            _mountainSnowLook = Snowfall.Prepare(_mountainSnowEffect, _mountainConfig.Snow);

            _plants = new PlantPass(services, content);
            _berm = PlantBank(services.GraphicsDevice, _mountainConfig, BERM_SEED + Services.SeedOffset);

            if (GraphicsSupport.SunShafts)
                _shafts = new SunShafts(services.GraphicsDevice, content.Load<Effect>("Shaders/SunShafts"), _mountainConfig.Shafts);
        }

        internal const int BERM_SEED = 9100;

        /// <summary>The bank round the island and its scree, the one planting the backdrop draws and a test reads. Two grids draw
        /// the snow the stones are seated in, Low and Medium's and High and Ultra's, whose sixth octave is nought in the clearing.</summary>
        internal static IslandBermPlanting PlantBank(GraphicsDevice device, MountainSceneConfig config, int seed)
        {
            float Snow(float x, float z) => TerrainMirror.Mountain(x, z, config);
            Func<float, float, float> coarse = TerrainMirror.KeptGrid(Snow, MOUNTAIN_GRID_N, MOUNTAIN_EXTENT),
                fine = TerrainMirror.KeptGrid(Snow, FINE_GRID_N, MOUNTAIN_EXTENT);
            return new IslandBermPlanting(device, Snow, seed,
                earth: config.RockColorLight.ToVector3(), earthDry: config.RockColor.ToVector3() * 1.6f,
                cover: config.SnowColor.ToVector3(), coverDry: config.SnowColor.ToVector3() * 0.92f, coverDapple: 0.15f,
                stone: config.RockColorLight.ToVector3(), stones: BERM_STONES,
                //Scree: many small dark stones spilling out over the snow from the foot, as the references drew it
                stoneRadius: (ArenaIsland.RADIUS + 0.6f, ArenaIsland.RADIUS + 7.5f), stoneSize: (0.12f, 0.5f), stoneShows: STONE_SHOWS,
                drawn: (x, z) => MathF.Min(coarse(x, z), fine(x, z)), drawnHighest: (x, z) => MathF.Max(coarse(x, z), fine(x, z)));
        }

        /// <summary>What every stone of the bank shows over the snow at the least: what all but one in twenty show standing level.</summary>
        internal const float STONE_SHOWS = 0.09f;

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Mountain;

        /// <inheritdoc/>
        public override SceneConfig Config => _mountainConfig;

        /// <summary>The snow this scene draws; the renderer sizes the shared flake buffer off its count.</summary>
        public SnowConfig Snow => _mountainConfig.Snow;

        private void ApplyMountainParameters()
        {
            _mountainEffect.Parameters["MountainLevelY"].SetValue(_mountainConfig.LevelY);
            _mountainEffect.Parameters["MountainHeight"].SetValue(_mountainConfig.Height);
            _mountainEffect.Parameters["ClearingRadius"].SetValue(_mountainConfig.ClearingRadius);
            _mountainEffect.Parameters["ClearingTransition"].SetValue(_mountainConfig.ClearingTransition);
            _mountainEffect.Parameters["ClearingRelief"].SetValue(_mountainConfig.ClearingRelief);
            _mountainEffect.Parameters["SnowColor"].SetValue(_mountainConfig.SnowColor.ToVector3());
            _mountainEffect.Parameters["RockColor"].SetValue(_mountainConfig.RockColor.ToVector3());
            _mountainEffect.Parameters["RockColorLight"].SetValue(_mountainConfig.RockColorLight.ToVector3());
            _mountainEffect.Parameters["RockSlope"].SetValue(_mountainConfig.RockSlope);
            _mountainEffect.Parameters["SnowSlope"].SetValue(_mountainConfig.SnowSlope);
            _mountainEffect.Parameters["LowlandSnowSlope"].SetValue(_mountainConfig.LowlandSnowSlope);
            _mountainEffect.Parameters["SnowlineLow"].SetValue(_mountainConfig.SnowlineLow);
            _mountainEffect.Parameters["SnowlineHigh"].SetValue(_mountainConfig.SnowlineHigh);
            _mountainEffect.Parameters["RockReliefStrength"].SetValue(_mountainConfig.RockReliefStrength);
            _mountainEffect.Parameters["RockReliefFrequency"].SetValue(_mountainConfig.RockReliefFrequency);
            _mountainEffect.Parameters["AmbientStrength"].SetValue(_mountainConfig.AmbientStrength);
            _mountainEffect.Parameters["HorizonHazeDistance"].SetValue(_mountainConfig.HorizonHazeDistance);
            _mountainEffect.Parameters["SnowVisibility"].SetValue(_mountainConfig.SnowVisibility);
            _mountainEffect.Parameters["FluteSnow"].SetValue(_mountainConfig.FluteSnow);
            _mountainEffect.Parameters["AlpenglowLow"].SetValue(_mountainConfig.AlpenglowLow);
            _mountainEffect.Parameters["AlpenglowHigh"].SetValue(MathF.Max(_mountainConfig.AlpenglowHigh, _mountainConfig.AlpenglowLow + 1f));
        }

        /// <inheritdoc/>
        public override void OnDetailChanged(float sceneDetail)
        {
            //The mountain, new to the reduced programs with the cavern (#298) and picked for the same reason from the
            //other end: it is the only scene the desktop still calls marginal (#296). Its pair is #208's own —
            //the snow's sastrugi drift relief and its sparkle — given up together because they arrived
            //together, and because the sparkle is a HIGHLIGHT, which is the class of thing the owner named
            //when he ruled that a tier drops effects and never resolution. Which program draws is decided at the draw
            //(SelectProgram), where the other switch, FineMeshes, is read.
            _sceneDetail = sceneDetail;
        }

        /// <summary>
        /// The program and the grid for this frame: <c>MountainReduced</c> on Low (<see cref="SceneRenderer.SceneDetail"/>),
        /// <c>MountainFine</c> on its finer grid on High and Ultra (<see cref="SceneRenderer.FineMeshes"/>, #781), the
        /// authored <c>Mountain</c> between them. Read per draw because <c>FineMeshes</c> is (it has no hook); the
        /// technique is only retaken when the answer changes.
        /// </summary>
        private TerrainPass SelectProgram()
        {
            EffectTechnique wanted = _sceneDetail <= 0.5f ? _reducedTechnique
                : Services.FineMeshes ? _fineTechnique : _authoredTechnique;
            if (wanted != _drawnTechnique)
            {
                _mountainEffect.CurrentTechnique = wanted;
                _drawnTechnique = wanted;
            }

            if (wanted != _fineTechnique) return _mountainPass;
            return _finePass ??= new TerrainPass(Services, _mountainEffect, FINE_GRID_N, MOUNTAIN_EXTENT, null, nearFirst: true);
        }

        /// <summary>
        /// Draws the snowy range: the grid pinned to the camera (snapped to a cell so it does not swim),
        /// lifted into a snow basin ringed by peaks and shaded by the current dome, shadowed by the shared
        /// cloud field.
        /// </summary>
        public override void Draw(in SceneFrame frame)
        {
            TerrainPass pass = SelectProgram();
            pass.DrawsGrid = (Layers & MountainLayer.Range) != 0;
            pass.DrawsFarRing = (Layers & MountainLayer.FarRing) != 0;
            if ((Layers & (MountainLayer.Range | MountainLayer.FarRing)) != 0) pass.Draw(frame, Services.TerrainHoleRadius);
            if (_berm != null && (Layers & MountainLayer.Berm) != 0)
                _plants.Draw(frame, _berm.Buckets, _mountainConfig.HorizonHazeDistance, detail: true, Services.FineMeshes);
        }

        /// <summary>
        /// The layers drawn (#1035): a measurement dial (<see cref="SceneRenderer.MountainLayers"/>, the Testbed's <c>mountain=</c>),
        /// <see cref="MountainLayer.All"/> for every other caller. Each layer is drawn or not on the next frame; nothing carries.
        /// </summary>
        public MountainLayer Layers { get; set; } = MountainLayer.All;

        /// <inheritdoc/>
        public override bool HasShadowCasters => _berm != null;

        /// <summary>The bank casts into the sun's map (#608).</summary>
        public override void DrawShadowCasters(Matrix shadowViewProjection)
        {
            if (_berm != null) _plants.DrawShadowCasters(shadowViewProjection, _berm.Buckets, Services.FineMeshes);
        }

        /// <summary>The falling snow, through the shared flake buffer and this scene's own clone of <c>Snow.fx</c>. The colour alone
        /// (#1442): a flake over the sky must not hide the sun from its shafts. Written with its alpha the falling snow left patches
        /// of a shaft with half their light at one moment and all of it at the next.</summary>
        public override void DrawOverlays(in SceneFrame frame)
        {
            if ((Layers & MountainLayer.Snow) != 0) Services.Snowfall.Draw(frame, _mountainSnowLook, _mountainConfig.Snow, SunShafts.ColourOnlyBlend);
        }

        /// <summary>The sun's shafts past whatever stands before it (#1442): a ridge, the cluster, the island, the gun. A desktop's
        /// High and Ultra; nothing here is drawn for them.</summary>
        public override SunShafts SunShaftsFor(in SceneFrame frame, float sunlight) =>
            DrawsShafts && _shafts.Aim(frame, sunlight) ? _shafts : null;

        private bool DrawsShafts => _shafts != null && Services.FineMeshes;

        /// <summary>The disc is the heaps' to hide here: what the lens sees of it past them and what the deck they stand on lets
        /// through disagree at more than a quarter of the moments, the deck saying clear more often than the lens sees the
        /// sun (<c>MountainSunTests</c>).</summary>
        public override bool ShaftsPassTheHeaps => true;

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //Up at the range, from the furthest stand in the table: the peaks are the only subject here
            //that is genuinely tall, and the one shot that is wrong for them is a close one.
            viewpoint = new SceneViewpoint(
                SceneRenderer.AtBearing(bearing, 430f, _mountainConfig.LevelY + _mountainConfig.Height * 0.75f),
                2.4f, 15f, 0f, "the peaks");
            return true;
        }

        /// <inheritdoc/>
        public override IEnumerable<Effect> ShadowReceivers
        {
            get
            {
                yield return _mountainEffect;
                yield return _plants.Effect; //the bank round the island (#608)
            }
        }

        /// <inheritdoc/>
        public override bool TryShadowFit(out float groundY, out float below, out float above)
        {
            //The peaks are the terrain's own silhouette and mostly stand outside the map's extent;
            //what has to be covered is the basin the island sits in, so half the range's height is
            //the box rather than all of it — a range fitted to an 82-unit peak coarsens the bias on
            //the snow at the gun's feet for a ridge no map reaches.
            groundY = _mountainConfig.LevelY;
            below = _mountainConfig.Height * 0.25f;
            above = _mountainConfig.Height * 0.5f;
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = _mountainEffect;
            mirror = (x, z) => TerrainMirror.Mountain(x, z, _mountainConfig);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            solids = SceneSolids.Mountain(_mountainConfig, BERM_SEED + Services.SeedOffset);
            return true;
        }

        /// <summary>Frees the snow clone and the bank; the effects themselves are the content manager's.</summary>
        public override void Dispose()
        {
            _mountainSnowEffect?.Dispose();
            _berm?.Dispose();
            _berm = null;
            _shafts?.Dispose();
        }
    }
}
