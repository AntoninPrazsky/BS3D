using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The Moon (the twelfth scene, #125): a displaced crater grid under a sky-replacing star-and-Earth pass,
    /// two techniques of <c>Moon.fx</c>, the terrain first and the sky depth-read over it. Moved out of
    /// <see cref="SceneRenderer"/> whole in #580 — the config, the effect, its grid, the push, the draw, the
    /// light rig, the viewpoint, the low sun it states for itself and the earthshine. The renderer's public
    /// <c>TryGetMoonEarthshine</c> forwards here, and its <c>TryGetSunDirection</c> asks the backdrop. See
    /// "The Moon" in docs/scenes.md.
    /// </summary>
    internal sealed class MoonBackdrop : Backdrop
    {
        private readonly GraphicsDevice _graphicsDevice;

        private MoonSceneConfig _moonConfig = new();

        //The twelfth scene (#125), and the first in BOTH families at once: a solid-terrain grid like the
        //desert's AND a sky-replacing pass like space's, in one effect with two techniques. Draw runs
        //the displaced crater grid first (depth-writing) and the sky quad after it, depth-READ on the
        //shared Services.FullScreenQuad — the opposite interleave is a measured 8× frame blow-up; see
        //Draw's doc.
        private readonly Effect _moonEffect;
        //In blocks, drawn only where the lens looks (#1035's review): the grid the mountains and the volcano take, one copy.
        //MoonTerrain's depth twin (#1097, TerrainGridCache): its depth alone, laid first where the scene supersamples
        private readonly TerrainGridCache.Grid _moonGrid;
        private readonly BoundingFrustum _moonFrustum = new(Matrix.Identity);
        private readonly EffectPass _moonTerrainDepth;

        //Two techniques over one effect, resolved once — CurrentTechnique is assigned twice per frame here,
        //which is why the by-name lookup must not be paid per draw.
        private readonly EffectTechnique _moonSkyTechnique, _moonTerrainTechnique;

        //Per-frame parameters, resolved once (BestPractices §1). The sky pass wants the inverse
        //view-projection and the terrain pass the plain pair, so both are cached; everything else is pushed
        //by ApplyMoonParameters when a config lands. No time parameter: nothing on the Moon moves.
        private readonly EffectParameter _moonViewRayBasis, _moonView, _moonProjection,
            _moonSunDirection, _moonSupersample, _moonOriginXZ, _moonHoleRadius;

        //The extent is set by where the horizon stands, not by haze reach like the atmospheric siblings: the
        //highland belt crests ~310 units out and the curvature (8e-5) closes everything behind it by
        //occlusion, so ground past ±600 can never be seen. What the crest and the curvature guarantee together
        //is that the grid's own EDGE (600 out, the corners ~848) lands beyond the occluding skyline, where it is
        //already hidden; a curvature loose enough to leave it visible puts a dead-level, camera-locked line
        //through the belt's saddles. Until #551 that line would have been the 500-unit far plane's cut, which
        //came first; the far plane is 2000 now and the Moon takes no far ring (it has no air to fade into -
        //see FarField.fxh), so the edge is the constraint and occlusion is still what answers it.
        internal const int MOON_GRID_N = 360;
        internal const float MOON_EXTENT = 1200f;

        //The rocks on the plain: the shared plant material, and what it draws (MoonPlanting, on TerrainMirror.Moon)
        private readonly PlantPass _plants;
        private MoonPlanting _planting;
        private const int PLANTING_SEED = 8125;

        //The earthshine the terrain adds as a directional fill, as it falls on ground facing straight up - what the rocks'
        //upper faces take as their sky light (set with the config); and a haze distance no rock is ever as far as
        private Vector3 _earthshineOverhead;
        private const float NO_HAZE = 1e7f;

        /// <summary>Loads the effect, takes its grid, caches its parameters and pushes the config at it.</summary>
        public MoonBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            _graphicsDevice = services.GraphicsDevice;

            //--- Moon: the twelfth scene (#125), the first in both families at once — a displaced crater
            //grid like the desert's under a sky-replacing star-and-Earth pass on space's quad, two
            //techniques in one effect. Nothing on it moves, so there is no time parameter to cache.
            _moonEffect = content.Load<Effect>("Shaders/Moon");
            _moonGrid = Services.AcquireBlockedGrid(MOON_GRID_N, MOON_EXTENT);

            _moonSkyTechnique = _moonEffect.Techniques["MoonSky"];
            _moonTerrainTechnique = _moonEffect.Techniques["MoonTerrain"];
            _moonTerrainDepth = TerrainGridCache.DepthTwin(_moonEffect, _moonTerrainTechnique);

            _moonViewRayBasis = _moonEffect.Parameters["ViewRayBasis"];
            _moonView = _moonEffect.Parameters["View"];
            _moonProjection = _moonEffect.Parameters["Projection"];
            _moonSunDirection = _moonEffect.Parameters["SunDirection"];
            _moonSupersample = _moonEffect.Parameters["SupersampleFactor"];
            _moonOriginXZ = _moonEffect.Parameters["OriginXZ"];
            _moonHoleRadius = _moonEffect.Parameters["IslandHoleRadius"];

            ApplyMoonParameters();

            //The rover's tracks (#746): pressed into the plain the shader draws, along the traverse MoonPlanting keeps its rocks off
            RoverTracks.Push(_moonEffect, MoonPlanting.TRAVERSE_PATH);

            _plants = new PlantPass(services, content);
            //On the ground as the grid draws it, not the exact field (see MoonPlanting's height)
            MoonTerrainConfig terrain = _moonConfig.Terrain;
            //The ground as the grid draws it, and the dust drifted against the drum (#983) built off it, so its outer edge goes
            //under the triangles that are drawn and not under the exact field between them. The rocks stand on whichever is
            //higher: the nearest are planted where the drift still lies half a unit deep in its widest sectors
            Func<float, float, float> ground = DrawnGround(terrain);
            int bankSeed = BANK_SEED + Services.SeedOffset;
            _planting = new MoonPlanting(_graphicsDevice,
                (x, z) => MathF.Max(ground(x, z), IslandBerm.SurfaceY(ground, bankSeed, x, z)),
                terrain, PLANTING_SEED + Services.SeedOffset);

            _bank = IslandBerm.Build(_graphicsDevice, ground, bankSeed, 0, IslandBerm.RINGS - 1);
            _moonEffect.Parameters["BankCoverPhase"].SetValue(IslandBerm.Phase(bankSeed));
            _moonEffect.Parameters["BankCoverOn"].SetValue(1f);
            _moonBankTechnique = _moonEffect.Techniques["MoonBank"];
        }

        //The drift against the drum (#983): IslandBerm's bank, worn in the regolith (Moon.fx's MoonBank) so the drum rises out
        //of the plain's own dust. Before it the only bank was the pad's spoil ring (IslandMesh), under a unit wide, and past
        //it the drum stood on the plain with a hard line; the drift covers the spoil ring's lower half
        private IslandBerm.BermMesh _bank;
        private readonly EffectTechnique _moonBankTechnique;
        internal const int BANK_SEED = 9831;

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Moon;

        /// <inheritdoc/>
        public override SceneConfig Config => _moonConfig;

        private void ApplyMoonParameters()
        {
            MoonSceneConfig moon = _moonConfig;

            _moonEffect.Parameters["VoidColor"].SetValue(moon.VoidColor.ToVector3());

            MoonTerrainConfig terrain = moon.Terrain;
            _moonEffect.Parameters["MoonLevelY"].SetValue(terrain.LevelY);
            _moonEffect.Parameters["ClearingRadius"].SetValue(terrain.ClearingRadius);
            _moonEffect.Parameters["ClearingTransition"].SetValue(terrain.ClearingTransition);
            _moonEffect.Parameters["CraterAmplitude"].SetValue(terrain.CraterAmplitude);
            _moonEffect.Parameters["HighlandHeight"].SetValue(terrain.HighlandHeight);
            _moonEffect.Parameters["HighlandInnerRadius"].SetValue(terrain.HighlandInnerRadius);
            _moonEffect.Parameters["HighlandCrestRadius"].SetValue(terrain.HighlandCrestRadius);
            _moonEffect.Parameters["HighlandSaddleFloor"].SetValue(terrain.HighlandSaddleFloor);
            _moonEffect.Parameters["Curvature"].SetValue(terrain.Curvature);
            _moonEffect.Parameters["RegolithColor"].SetValue(terrain.RegolithColor.ToVector3());
            _moonEffect.Parameters["RegolithColorPale"].SetValue(terrain.RegolithColorPale.ToVector3());
            _moonEffect.Parameters["EjectaBrightness"].SetValue(terrain.EjectaBrightness);
            _moonEffect.Parameters["MicroReliefStrength"].SetValue(terrain.MicroReliefStrength);
            _moonEffect.Parameters["GrainStrength"].SetValue(terrain.GrainStrength);

            //The terrain's sun and fill are the config's own, never the frame's dome-derived ones: this
            //scene draws no dome, and a dome-derived sun on a domeless ground would be the lie
            //TryGetLightRig's doc warns about, painted onto the terrain instead of the island.
            _moonEffect.Parameters["SunColor"].SetValue(terrain.SunColor.ToVector3());
            _moonEffect.Parameters["AmbientColor"].SetValue(terrain.AmbientColor.ToVector3());

            //The earthshine the terrain shader adds as a directional fill is derived from the same figures
            //the scene-light slot uses (TryGetMoonEarthshine), so the ground and the island cannot disagree
            //about how bright the Earth is.
            MoonLightingConfig lighting = moon.Lighting;
            MoonEarthConfig earth = moon.Earth;

            Vector3 earthAlbedo = earth.CloudColor.ToVector3() * 0.6f + earth.OceanColor.ToVector3() * 0.4f;
            float earthPeak = MathF.Max(MathF.Max(earthAlbedo.X, earthAlbedo.Y), MathF.Max(earthAlbedo.Z, 1e-4f));
            bool shines = lighting.EarthshineStrength > 0f && earth.AngularRadiusDegrees > 0f;

            Vector3 earthshine = shines ? earthAlbedo / earthPeak * lighting.EarthshineStrength : Vector3.Zero;
            Vector3 earthDirection = SceneRenderer.SafeNormal(earth.Direction.ToVector3(), Vector3.Forward);
            _moonEffect.Parameters["EarthshineColor"].SetValue(earthshine);
            _earthshineOverhead = earthshine * MathF.Max(earthDirection.Y, 0f);

            _moonEffect.Parameters["EarthDirection"].SetValue(earthDirection);
            _moonEffect.Parameters["EarthAngularRadius"].SetValue(MathHelper.ToRadians(earth.AngularRadiusDegrees));
            _moonEffect.Parameters["EarthAxis"].SetValue(SceneRenderer.SafeNormal(earth.Axis.ToVector3(), Vector3.Up));
            _moonEffect.Parameters["OceanColor"].SetValue(earth.OceanColor.ToVector3());
            _moonEffect.Parameters["LandColor"].SetValue(earth.LandColor.ToVector3());
            _moonEffect.Parameters["LandColorArid"].SetValue(earth.LandColorArid.ToVector3());
            _moonEffect.Parameters["CloudColor"].SetValue(earth.CloudColor.ToVector3());
            _moonEffect.Parameters["CloudAmount"].SetValue(earth.CloudAmount);
            _moonEffect.Parameters["RimColor"].SetValue(earth.RimColor.ToVector3());
            _moonEffect.Parameters["RimStrength"].SetValue(earth.RimStrength);
            _moonEffect.Parameters["NightAmbient"].SetValue(earth.NightAmbient);

            SpaceStarsConfig stars = moon.Stars;
            _moonEffect.Parameters["StarCellScale"].SetValue(new[] { stars.BrightCellScale, stars.MediumCellScale, stars.FaintCellScale });
            _moonEffect.Parameters["StarChance"].SetValue(new[] { stars.BrightChance, stars.MediumChance, stars.FaintChance });
            _moonEffect.Parameters["StarPeak"].SetValue(new[] { stars.BrightPeak, stars.MediumPeak, stars.FaintPeak });
            _moonEffect.Parameters["StarSpread"].SetValue(stars.Spread);
            _moonEffect.Parameters["StarFalloff"].SetValue(stars.Falloff);
            _moonEffect.Parameters["StarSpikeThreshold"].SetValue(stars.SpikeThreshold);
            _moonEffect.Parameters["StarSpikeLength"].SetValue(stars.SpikeLength);
        }

        /// <summary>
        /// Draws the Moon: two passes of one effect, because the scene is in both families at once (#125).
        /// First the terrain — the desert's displaced camera-centred grid (snapped to a cell so the craters
        /// do not swim), an ordinary depth-writing opaque draw — then the sky: space's full-screen machinery
        /// on the shared quad, <b>depth-read</b> against what the terrain just wrote, so the star shader
        /// only runs where sky is actually visible. No cloud hook and no time uniform: there is no air and
        /// nothing on the Moon moves.
        /// <para>
        /// <b>The order is measured, not stylistic.</b> The first build drew the sky first with
        /// <see cref="DepthStencilState.None"/> (the other sky-replacing scenes' state) and the terrain over
        /// it, and in the Game's frame that interleave measured <b>244 ms</b> at High on the reference APU
        /// against <b>17 ms</b> for this order — an 8× blow-up that neither pass shows alone (sky alone 8 ms,
        /// terrain alone 18) and that the Testbed's frame never reproduced. The mechanism was not chased past
        /// the fix, because depth-read-after-terrain is the right order regardless: it also stops paying for
        /// starfield pixels the ground was always going to cover.
        /// </para>
        /// </summary>
        public override void Draw(in SceneFrame frame)
        {
            //The sky's view ray off the lens's own axes, not an inverse view × projection - that shook the Earth and
            //the stars (see SkyRay). The sky needs no camera position: everything in it hangs at infinity.
            _moonViewRayBasis.SetValue(SkyRay.Basis(frame.Camera));
            _moonView.SetValue(frame.Camera.View);
            _moonProjection.SetValue(frame.Camera.Projection);
            _moonSunDirection.SetValue(frame.SunDirection);
            _moonSupersample.SetValue((float)Services.SupersampleFactor);

            float cell = MOON_EXTENT / (MOON_GRID_N - 1);
            float originX = MathF.Round(frame.Camera.Position.X / cell) * cell;
            float originZ = MathF.Round(frame.Camera.Position.Z / cell) * cell;

            _moonOriginXZ.SetValue(new Vector2(originX, originZ));
            _moonHoleRadius.SetValue(Services.TerrainHoleRadius);

            //The ground first, an ordinary depth-writing opaque draw. Unlike the other three sky-replacing
            //scenes the backdrop pass is NOT unconditional here — half the frame is ground — so the terrain
            //goes in first and the sky pass reads the depth it wrote. Every state is stated, not inherited
            //(the repo rule): this is the frame's first scene draw in two of the three hosts.
            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            //The drift first, so the plain drawn after it is turned away wherever the drift stands over it
            if (_bank != null)
            {
                _graphicsDevice.SetVertexBuffer(_bank.VertexBuffer);
                _graphicsDevice.Indices = _bank.IndexBuffer;
                _moonEffect.CurrentTechnique = _moonBankTechnique;
                _moonEffect.CurrentTechnique.Passes[0].Apply();
                _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _bank.PrimitiveCount);
            }

            _graphicsDevice.SetVertexBuffer(_moonGrid.Vertices);
            _graphicsDevice.Indices = _moonGrid.Indices;
            _moonEffect.CurrentTechnique = _moonTerrainTechnique;
            _moonFrustum.Matrix = frame.Camera.View * frame.Camera.Projection;

            //The depth first where the scene supersamples, the ground then shaded on it (#1097, TerrainGridCache); below
            //that the one pass it always was
            TerrainGridCache.DrawSeenBlocks(_graphicsDevice, _moonGrid, _moonFrustum, originX, originZ, MOON_EXTENT,
                TerrainPass.BLOCK_LOW_Y, TerrainPass.BLOCK_HIGH_Y, 0f, _moonTerrainTechnique.Passes[0],
                Services.LaysTerrainDepth ? _moonTerrainDepth : null);

            //The rocks, before the sky so the sky's depth test rejects what they cover too. Lit as the terrain is lit, not
            //from a dome (there is none): the config's sun, the tiny floor and the earthshine overhead, and the sunlit
            //regolith's bounce from below - the one diffuse source an airless plain has, and what fills an Apollo rock's
            //shaded side. No haze: there is no air to fade into.
            if (_planting != null)
            {
                MoonTerrainConfig terrain = _moonConfig.Terrain;
                _plants.Draw(frame, _planting.Buckets, NO_HAZE, detail: true, Services.FineMeshes, terrain.SunColor.ToVector3(),
                    terrain.AmbientColor.ToVector3() + _earthshineOverhead, _moonConfig.Lighting.GroundAmbient.ToVector3());
            }

            //Then the sky, depth-READ at the far plane (the quad sits at z = w): every pixel the terrain
            //already owns is rejected before the star shader runs, so the sky pass only pays for the sky
            //that is visible. DepthRead, not None — the test is what buys that, and writing is what the
            //backdrop must never do.
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;

            _graphicsDevice.SetVertexBuffer(Services.FullScreenQuad);
            _moonEffect.CurrentTechnique = _moonSkyTechnique;
            _moonEffect.CurrentTechnique.Passes[0].Apply();
            _graphicsDevice.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;

            //Put back what the rest of the opaque scene wants
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <inheritdoc/>
        public override IEnumerable<Effect> ShadowReceivers
        {
            get
            {
                yield return _moonEffect;
                yield return _plants.Effect;   //the rocks on the plain
            }
        }

        /// <inheritdoc/>
        public override bool HasShadowCasters => _planting != null;

        /// <summary>The rocks cast into the sun's map, as every planted scene's do; the island and the gun are the host's.</summary>
        public override void DrawShadowCasters(Matrix shadowViewProjection)
        {
            if (_planting != null) _plants.DrawShadowCasters(shadowViewProjection, _planting.Buckets, Services.FineMeshes);
        }

        /// <inheritdoc/>
        public override bool TryShadowFit(out float groundY, out float below, out float above)
        {
            groundY = _moonConfig.Terrain.LevelY;
            (below, above) = ShadowRelief(_moonConfig.Terrain);
            return true;
        }

        /// <summary>
        /// What of the plain round the camera the map's box reaches: a crater's bowl below it, a rim and the tallest rock on it
        /// above. Device-free, so a test lays the box <see cref="TryShadowFit"/> does.
        /// </summary>
        internal static (float Below, float Above) ShadowRelief(MoonTerrainConfig terrain) =>
            (terrain.CraterAmplitude, terrain.CraterAmplitude * 0.62f + 4f);

        /// <summary>On (#1410): under a sun 16 degrees up the box alone ends some two hundred units out towards it, at the foot of
        /// the highland belt, and the rocks strewn there stood without the shadows every nearer one has.</summary>
        public override bool WholeThrow => true;

        /// <inheritdoc/>
        public override bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = _moonEffect;
            mirror = (x, z) => TerrainMirror.Moon(x, z, _moonConfig.Terrain);
            return true;
        }

        /// <summary>The plain as the grid draws it, between its vertices: what the rocks, the drift and a ball stand on.</summary>
        /// <param name="terrain">The plain's figures.</param>
        internal static Func<float, float, float> DrawnGround(MoonTerrainConfig terrain) =>
            (x, z) => TerrainMirror.OnGrid((px, pz) => TerrainMirror.Moon(px, pz, terrain), MOON_GRID_N, MOON_EXTENT, x, z);

        /// <inheritdoc/>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            //The plain under its drift, and the rocks and the flag's pole on it (#1345)
            solids = SceneSolids.Moon(_moonConfig.Terrain, BANK_SEED + Services.SeedOffset);
            if (_planting != null) solids = solids.With(null, _planting.SolidCylinders, null);
            return true;
        }

        /// <summary>Frees the rocks; the grid is the cache's and the effects the content manager's.</summary>
        public override void Dispose()
        {
            _planting?.Dispose();
            _planting = null;
            _bank?.Dispose();
            _bank = null;
        }

        /// <inheritdoc/>
        public override bool TryGetSunDirection(out Vector3 direction)
        {
            MoonLightingConfig lighting = _moonConfig.Lighting;
            direction = SceneRenderer.DirectionFromElevationAzimuth(
                Math.Clamp(lighting.SunElevationDegrees, 1f, 89f), lighting.SunAzimuthDegrees);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetLightRig(float wallClock, out SceneLightRig rig)
        {
            //The Moon's is the one rig whose GROUND half outshines its sky half: the sky is black and
            //the sunlit regolith below is the only diffuse source there is — Apollo photographs fill
            //their shadows from the ground, not the sky (see MoonLightingConfig).
            MoonLightingConfig moon = _moonConfig.Lighting;
            rig = new SceneLightRig(
                moon.SkyAmbient.ToVector3(),
                moon.GroundAmbient.ToVector3(),
                moon.KeyTint.ToVector3(),
                moon.BackTint.ToVector3());
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //The highland belt, at the crest radius its own config states — the Moon's skyline is a
            //stated distance rather than a haze, so this is one of the few points in the table that can
            //be exactly right.
            viewpoint = new SceneViewpoint(
                SceneRenderer.AtBearing(bearing, _moonConfig.Terrain.HighlandCrestRadius,
                    _moonConfig.Terrain.LevelY + _moonConfig.Terrain.HighlandHeight * 0.6f),
                2.3f, 11f, 0f, "the highlands");
            return true;
        }

        /// <summary>The earthshine as a scene point light; see <see cref="SceneRenderer.TryGetMoonEarthshine"/>.</summary>
        public bool TryGetEarthshine(out Vector3 position, out Vector3 color, out float range)
        {
            position = Vector3.Zero;
            color = Vector3.Zero;
            range = 0f;

            MoonEarthConfig earth = _moonConfig.Earth;
            MoonLightingConfig lighting = _moonConfig.Lighting;

            if (lighting.EarthshineStrength <= 0f || earth.AngularRadiusDegrees <= 0f) return false;

            Vector3 direction = SceneRenderer.SafeNormal(earth.Direction.ToVector3(), Vector3.Forward);

            position = direction * lighting.EarthshineDistance;

            //Earthshine is sunlight bounced off a mostly-ocean, mostly-cloud disc, so its hue is the
            //marble's own: the cloud white pulled towards the ocean blue. Normalized like the planetshine,
            //so the strength alone says how bright the fill is and the colours only say its hue.
            Vector3 albedo = earth.CloudColor.ToVector3() * 0.6f + earth.OceanColor.ToVector3() * 0.4f;
            float peak = MathF.Max(MathF.Max(albedo.X, albedo.Y), MathF.Max(albedo.Z, 1e-4f));

            color = albedo / peak * lighting.EarthshineStrength;

            range = lighting.EarthshineDistance * 3f;

            return true;
        }
    }
}
