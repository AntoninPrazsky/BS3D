using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The desert: Sahara dunes on a camera-centred grid under the dome, the shared flock circling over them.
    /// Moved out of <see cref="SceneRenderer"/> whole in #580 — the config, the effect and its <see cref="TerrainPass"/>,
    /// the push, the draw, the viewpoint, the shadow map's fit and receiver, and the terrain probe <c>mirrorcheck</c>
    /// reads. See "The desert (Testbed)" in docs/scenes.md.
    /// </summary>
    internal sealed class DesertBackdrop : Backdrop
    {
        private DesertSceneConfig _desertConfig = new();

        private readonly Effect _desertEffect;

        //Its camera grid and the pass that draws it (#580): the skeleton this scene shared with two others
        private readonly TerrainPass _desertPass;

        //The Giza group far out over the dunes (#965)
        private readonly Pyramids _pyramids;

        //The beetles and scorpions coming up out of the sand and digging back in (#966)
        private readonly DesertCritters _critters;

        //The sun's shafts (#1434), null on a phone (GraphicsSupport.SunShafts)
        private readonly SunShafts _shafts;

        //The dunes are real geometry: a camera-centred grid of this many vertices per side over this world
        //extent, displaced in the shader and snapped to a cell so they do not swim. Finer than the old dune
        //grid (200) so the crest silhouettes read smooth; the shading normal is per-pixel, so no grid shows.
        internal const int DESERT_GRID_N = 360;
        internal const float DESERT_EXTENT = 1000f;

        /// <summary>
        /// The dunes run out to the horizon at Low too (<see cref="TerrainPass.RingAtEveryTier"/>, #1424): the pyramids stand
        /// past the camera grid at every tier. With the sand and their feet both gone into the sky by the grid's edge they
        /// floated over a white band; with the pyramids alone kept, the last dunes, faded to the sky's colour, stood as white
        /// shapes in front of them. One statement for the dunes' pass and the pyramids' far fade, which must agree.
        /// </summary>
        internal const bool RING_AT_EVERY_TIER = true;

        //Look/tuning parameters (dune height, clearing, ripples, dust, sand colour, wind, haze) now live in
        //DesertSceneConfig; the backdrop reads them from _desertConfig.

        /// <summary>Loads the effect, takes its grid through its <see cref="TerrainPass"/> and pushes the config at it.</summary>
        public DesertBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            //--- Desert: a flat lattice the shader displaces into Sahara dunes (per-pixel normal, no grid)
            _desertEffect = content.Load<Effect>("Shaders/Desert");
            _desertPass = new TerrainPass(Services, _desertEffect, DESERT_GRID_N, DESERT_EXTENT, "DesertTime") { RingAtEveryTier = RING_AT_EVERY_TIER };

            ApplyDesertParameters();

            _pyramids = new Pyramids(services.GraphicsDevice, content, _desertConfig, services.FarField, DESERT_EXTENT, RING_AT_EVERY_TIER);
            _critters = new DesertCritters(services.GraphicsDevice, content, _desertConfig);

            if (GraphicsSupport.SunShafts)
            {
                if (Environment.GetEnvironmentVariable("SHAFTLOOK") is { } t) { var v = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(t.Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture))); _desertConfig.Shafts = new SunShaftConfig { Strength = v[0], Tint = new(v[1], v[2], v[3]), Focus = v[4], SkyShare = v[5] }; } //TEMP
                _shafts = new SunShafts(services.GraphicsDevice, content.Load<Effect>("Shaders/SunShafts"), _desertConfig.Shafts);
            }
        }

        /// <summary>The creatures (#966), for the chapter tour's shot of one coming up out of the sand.</summary>
        internal DesertCritters Critters => _critters;

        /// <inheritdoc/>
        public override void Dispose()
        {
            _pyramids?.Dispose();
            _critters?.Dispose();
            _shafts?.Dispose();
        }

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Desert;

        /// <inheritdoc/>
        public override SceneConfig Config => _desertConfig;

        /// <summary>The flock this scene draws; the renderer sizes the shared flock off its count.</summary>
        public BirdsConfig Birds => _desertConfig.Birds;

        private void ApplyDesertParameters()
        {
            _desertEffect.Parameters["DesertLevelY"].SetValue(_desertConfig.LevelY);
            _desertEffect.Parameters["DuneAmplitude"].SetValue(_desertConfig.DuneAmplitude);
            _desertEffect.Parameters["ClearingRadius"].SetValue(_desertConfig.ClearingRadius);
            _desertEffect.Parameters["ClearingTransition"].SetValue(_desertConfig.ClearingTransition);
            _desertEffect.Parameters["RippleAmplitude"].SetValue(_desertConfig.RippleAmplitude);
            _desertEffect.Parameters["RippleFrequency"].SetValue(_desertConfig.RippleFrequency);
            _desertEffect.Parameters["DustStrength"].SetValue(_desertConfig.DustStrength);
            _desertEffect.Parameters["DustSpeed"].SetValue(_desertConfig.DustSpeed);
            _desertEffect.Parameters["DustStart"].SetValue(_desertConfig.DustStart);
            _desertEffect.Parameters["SandColor"].SetValue(_desertConfig.SandColor.ToVector3());
            _desertEffect.Parameters["SandColorPale"].SetValue(_desertConfig.SandColorPale.ToVector3());
            _desertEffect.Parameters["SheenStrength"].SetValue(_desertConfig.SheenStrength);
            _desertEffect.Parameters["AmbientStrength"].SetValue(_desertConfig.AmbientStrength);
            _desertEffect.Parameters["SandBounce"].SetValue(_desertConfig.SandBounce);
            _desertEffect.Parameters["HazeWarmth"].SetValue(_desertConfig.HazeWarmth);
            _desertEffect.Parameters["WindDirection"].SetValue(_desertConfig.Wind.ToVector2());
            _desertEffect.Parameters["HorizonHazeDistance"].SetValue(_desertConfig.HorizonHazeDistance);
        }

        /// <summary>
        /// Draws the Sahara dune field: the grid pinned to the camera (snapped to a cell so the dunes do not
        /// swim), lifted into dunes with distance and shaded per-pixel (no grid) by the current dome, ripples
        /// and blown dust crawling on the wind, shadowed by the shared cloud field. The desert has no point
        /// lights, so unlike the savanna it sets none.
        /// </summary>
        public override void Draw(in SceneFrame frame)
        {
            _desertPass.Draw(frame, Services.TerrainHoleRadius);
            _pyramids.Draw(frame);
        }

        /// <summary>
        /// The creatures and the flock: the creatures' shadows, prints, burrows and puffs of sand are blended over the sand
        /// and write no depth (<see cref="DesertCritters.Draw"/>), so everything from them on is the blended half (#1098).
        /// </summary>
        public override void DrawBlended(in SceneFrame frame)
        {
            _critters.Draw(frame, Services.FineMeshes);
            Services.Birds.Draw(frame, _desertConfig.Birds);
        }

        /// <summary>The sun's shafts past whatever stands before it (#1434): a pyramid, a dune's crest, the island, the cluster, the
        /// gun. A desktop's High and Ultra; nothing here is drawn for them.</summary>
        public override SunShafts SunShaftsFor(in SceneFrame frame, float sunlight) =>
            DrawsShafts && _shafts.Aim(frame, sunlight) ? _shafts : null;

        private bool DrawsShafts => _shafts != null && Services.FineMeshes;

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //The dune skyline, from low down: dunes read as dunes on the horizon, where one crest stands
            //against the next. From above they are a texture.
            viewpoint = new SceneViewpoint(SceneRenderer.AtBearing(bearing, 360f, _desertConfig.LevelY + 10f), 2.2f, 8f, 0f, "the dunes");
            return true;
        }

        /// <inheritdoc/>
        public override IEnumerable<Effect> ShadowReceivers
        {
            get { yield return _desertEffect; }
        }

        /// <inheritdoc/>
        public override bool TryShadowFit(out float groundY, out float below, out float above)
        {
            groundY = _desertConfig.LevelY;
            below = _desertConfig.DuneAmplitude;
            above = _desertConfig.DuneAmplitude;
            return true;
        }

        /// <summary>On (#1408), for the chapter intro's first shot: the island, the cluster and the gun are the map's only casters
        /// here, and from that shot's far lens, looking towards the sun, they stand partly past the box's near side. From the
        /// play camera the frame is the same with it off.</summary>
        public override bool WholeThrow => true;

        /// <inheritdoc/>
        public override bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = _desertEffect;
            mirror = (x, z) => TerrainMirror.Desert(x, z, _desertConfig);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            solids = SceneSolids.Desert(_desertConfig);
            return true;
        }
    }
}
