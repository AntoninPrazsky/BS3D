using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The sea: a camera-centred grid displaced into Gerstner swell with foam, subsurface light and a Fresnel
    /// reflection of the dome, the calm pool standing in the drain, and the blown spray over it. Moved out of
    /// <see cref="SceneRenderer"/> whole in #580 — the config, the effect's clone and its <see cref="TerrainPass"/>,
    /// the push, the draw, the spray, the viewpoint, and the submerge figures the renderer's <c>SeaLevelY</c>,
    /// <c>ApplySeaSubmerge</c> and <c>LensSubmergedAmount</c> read. It states no shadow receiver or fit: a
    /// shadow inside the water's Fresnel, foam and subsurface terms is a look decision nobody has asked for
    /// (<c>RegisterShadowReceivers</c>). See "The sea (Testbed)" in docs/scenes.md.
    /// </summary>
    internal sealed class SeaBackdrop : Backdrop
    {
        private SeaSceneConfig _seaConfig = new();

        private readonly GraphicsDevice _graphicsDevice;

        private readonly Effect _seaEffect;

        //Its camera grid and the pass that draws it (#580). The grid is the cache's and the tropical lagoon draws
        //over the same one (it asks the cache for SEA_GRID_N over SEA_EXTENT), so neither scene owns it.
        private readonly TerrainPass _seaPass;

        //The pool's radius is the one per-frame value the sea sets past the pass's ten (resolved once, BestPractices §1)
        private readonly EffectParameter _funnelPoolRadius;

        //The sea is real geometry now, like the dunes: a camera-centred grid this many vertices per side over
        //this world extent, displaced by Gerstner waves in the shader and snapped to a cell on the CPU each
        //frame so it does not swim. Dense enough for the dominant swell to read as smooth geometry; the fine
        //chop is added per pixel. (Grid density is the natural Low/Med/High/Ultra dial once graphics settings land.)
        internal const int SEA_GRID_N = 380;
        internal const float SEA_EXTENT = 1600f;

        //How far the pool's edge is buried INTO the drain's glass cone (world units): the water's rim ends
        //inside the wall rather than a chord-width short of it, so the drawn funnel's faceting
        //(FUNNEL_DRAWN_SEGMENTS) can never open a sliver of sky between the water and the glass — the same
        //buried-edge reasoning as the gold bands' EDGE_SINK (#109). See the pool derivation in Draw (#132).
        private const float POOL_WALL_BIAS = 0.15f;

        //Look/tuning parameters (water level & colours, waves, chop, wind, sun glint, foam, subsurface, haze)
        //now live in SeaSceneConfig; the backdrop reads them from _seaConfig (spray via _seaConfig.Spray).

        private readonly Effect _sprayEffect;

        //The school of fish under the island and the sun's light coming down round it (#760), drawn only with the lens
        //under the water
        private readonly FishSchool _fish;
        private readonly SeaLightShafts _shafts;

        //The oil platforms far out where the swell is flat (#969), and the lighthouse, the container ship and the yacht nearer in,
        //where the surface stands still (#1125, #1170)
        private readonly OilRigs _rigs;
        private readonly SeaTraffic _traffic;

        //The water thrown up where the swell strikes the island (#1267)
        private readonly SeaBreakers _breakers;

        //The balls that fall into it (#1361)
        private readonly SeaSurface _surface;
        private readonly WaterSplashes _splashes = new();
        private readonly SplashRenderer _splashRenderer;

        //The six values the spray takes every frame, resolved once at load (BestPractices §1: the by-name indexer
        //looks the name up on every call). The look it takes once is pushed by ApplySprayParameters and needs no reference kept.
        private readonly EffectParameter _sprayView, _sprayProjection, _sprayCameraPosition, _sprayCameraRight,
            _sprayCameraUp, _sprayTime;
        private VertexBuffer _sprayVertexBuffer;
        private IndexBuffer _sprayIndexBuffer;

        //Spray parameters (particle count/size/colour/opacity, box, level, wind, rise, turbulence) now live in
        //SeaSceneConfig.Spray (SprayConfig); the backdrop reads them from _seaConfig.Spray. The glare-safe
        //spray colour still matters: its luminance must stay under GLARE_THRESHOLD or it blooms - see CLAUDE.md.

        /// <summary>
        /// Loads the water's own clone of <c>Sea.fx</c> and the spray, takes the grid through its <see cref="TerrainPass"/>,
        /// pushes the config at both and builds the spray's particles.
        /// </summary>
        public SeaBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            _graphicsDevice = services.GraphicsDevice;

            //--- Sea: a camera-centred grid displaced into Gerstner waves; its pass snaps it to a cell and sets
            //the mean level. Drawn CullNone (one open surface, read from above and through the crests).
            //Its own clone of Sea.fx (#580): the tropical lagoon draws through another, so neither can leave
            //its water in the other's slots.
            _seaEffect = content.Load<Effect>("Shaders/Sea").Clone();
            _seaPass = new TerrainPass(Services, _seaEffect, SEA_GRID_N, SEA_EXTENT, "SeaTime");
            _funnelPoolRadius = _seaEffect.Parameters["FunnelPoolRadius"];

            ApplySeaParameters();

            //--- Spray: a static billboard buffer for the sea's blown spray and spindrift, animated entirely
            //in the shader like the snow. Same position+data billboard vertex.
            _sprayEffect = content.Load<Effect>("Shaders/Spray");
            _sprayView = _sprayEffect.Parameters["View"];
            _sprayProjection = _sprayEffect.Parameters["Projection"];
            _sprayCameraPosition = _sprayEffect.Parameters["CameraPosition"];
            _sprayCameraRight = _sprayEffect.Parameters["CameraRight"];
            _sprayCameraUp = _sprayEffect.Parameters["CameraUp"];
            _sprayTime = _sprayEffect.Parameters["SprayTime"];
            ApplySprayParameters();

            BuildSprayBuffers();

            _fish = new FishSchool(_graphicsDevice, content);
            _shafts = new SeaLightShafts(_graphicsDevice, content, services);
            _rigs = new OilRigs(_graphicsDevice, content, _seaConfig);
            _traffic = new SeaTraffic(_graphicsDevice, content, _seaConfig);
            _breakers = new SeaBreakers(_graphicsDevice, content, _seaConfig);
            _surface = SeaSurface.Sea(_seaConfig);
            _splashRenderer = new SplashRenderer(_graphicsDevice, content, _seaConfig.FoamColor.ToVector3(), _seaConfig.HorizonHazeDistance);
        }

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Sea;

        /// <inheritdoc/>
        public override SceneConfig Config => _seaConfig;

        /// <summary>
        /// The host has selected the sea: the ship and the yacht start their passage across the opening view again
        /// (<see cref="SeaTrafficClock"/>, #1125), unless the sea is on the screen already.
        /// </summary>
        public override void Prepare() => _traffic.Select();

        /// <summary><see cref="SceneRenderer.SeaLevelY"/>.</summary>
        public float LevelY => _seaConfig.LevelY;

        /// <inheritdoc/>
        public override bool TryGetSubmerge(out SubmergeFade fade)
        {
            fade = new SubmergeFade(_seaConfig.LevelY, SEA_SUBMERGE_FADE, _seaConfig.WaterDeep.ToVector3());
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetWater(out SceneWater water)
        {
            water = SceneWater.Sea(_seaConfig, _surface);
            return true;
        }

        /// <inheritdoc/>
        public override void Splash(Vector3 at, float speed, float time)
        {
            Vector2 rest = _surface.RestUnder(at.X, at.Z, time);
            _splashes.Add(new Vector3(rest.X, _seaConfig.LevelY, rest.Y), speed, time);
        }

        /// <summary>The radius of the pool standing in the drain (#132) of water at <paramref name="levelY"/>: see
        /// <see cref="DrawBlended"/>.</summary>
        internal static float PoolRadius(float levelY)
        {
            float drainRimY = ArenaIsland.TOP_Y - ArenaIsland.DISH_DEPTH;
            float poolT = Math.Clamp((drainRimY - levelY) / (drainRimY - ArenaIsland.FUNNEL_BOTTOM_Y), 0f, 1f);
            return MathHelper.Lerp(ArenaIsland.FUNNEL_TOP_RADIUS, ArenaIsland.FUNNEL_DRAWN_HOLE_RADIUS, poolT) + POOL_WALL_BIAS;
        }

        /// <summary><see cref="SceneRenderer.LensSubmergedAmount"/>.</summary>
        public float LensSubmergedAmount(SceneKind scene, Vector3 cameraPosition) =>
            scene == SceneKind.Sea
                ? MathHelper.Clamp((_seaConfig.LevelY + 0.5f - cameraPosition.Y) / UNDERWATER_FADE_DEPTH, 0f, 1f)
                : 0f;

        /// <summary>
        /// How far under the surface the lens has to be for the water to read as fully closed over it — the
        /// murk's own ramp, and since #159 the fade's release as well.
        /// </summary>
        private const float UNDERWATER_FADE_DEPTH = 7f;

        /// <summary>World units below the sea surface over which a missed ball fades from solid to gone — short,
        /// so it reads as being swallowed by the water rather than lingering under it.
        /// <para>
        /// It used to say the kill plane is far enough below this that a ball is off the screen long before the
        /// simulation drops it. That holds only while the lens is <b>above</b> the water: since #159 the fade is
        /// released as the camera goes under, so a ball watched from down there stays drawn all the way to the
        /// kill plane and is culled in one frame when it arrives. That pop is real, it is not this constant's to
        /// fix, and six other <c>OpenBelow</c> scenes have always shown it — see the issue filed for it.
        /// </para></summary>
        private const float SEA_SUBMERGE_FADE = 3f;

        private void ApplySeaParameters()
        {
            _seaEffect.Parameters["SeaLevelY"].SetValue(_seaConfig.LevelY);
            _seaEffect.Parameters["WaterColorDeep"].SetValue(_seaConfig.WaterDeep.ToVector3());
            _seaEffect.Parameters["WaterColorShallow"].SetValue(_seaConfig.WaterShallow.ToVector3());
            _seaEffect.Parameters["ShallowBias"].SetValue(_seaConfig.ShallowBias);
            _seaEffect.Parameters["WaveAmplitude"].SetValue(_seaConfig.WaveAmplitude);
            _seaEffect.Parameters["WaveSteepness"].SetValue(_seaConfig.WaveSteepness);
            _seaPass.SidewaysReach = SwayReach(_seaConfig.WaveSteepness, _seaConfig.WaveAmplitude);
            _seaEffect.Parameters["WaveSpeed"].SetValue(_seaConfig.WaveSpeed);
            _seaEffect.Parameters["WallRunUp"].SetValue(_seaConfig.WallRunUp);
            _seaEffect.Parameters["WallFoam"].SetValue(_seaConfig.WallFoam);
            _seaEffect.Parameters["WaveFadeStart"].SetValue(_seaConfig.WaveFadeStart);
            _seaEffect.Parameters["WaveFadeEnd"].SetValue(_seaConfig.WaveFadeEnd);
            _seaEffect.Parameters["CalmFrom"].SetValue(_seaConfig.CalmFrom);
            _seaEffect.Parameters["StillFrom"].SetValue(_seaConfig.StillFrom);
            _seaEffect.Parameters["StillAt"].SetValue(_seaConfig.StillAt);
            _seaEffect.Parameters["ChopAmplitude"].SetValue(_seaConfig.ChopAmplitude);
            _seaEffect.Parameters["ChopFrequency"].SetValue(_seaConfig.ChopFrequency);
            _seaEffect.Parameters["ChopSpeed"].SetValue(_seaConfig.ChopSpeed);
            _seaEffect.Parameters["WindDirection"].SetValue(_seaConfig.Wind.ToVector2());
            _seaEffect.Parameters["SunGlintStrength"].SetValue(_seaConfig.SunGlintStrength);
            _seaEffect.Parameters["SunGlintPower"].SetValue(_seaConfig.SunGlintPower);
            _seaEffect.Parameters["FoamJacobianThreshold"].SetValue(_seaConfig.FoamJacobianThreshold);
            _seaEffect.Parameters["FoamStrength"].SetValue(_seaConfig.FoamStrength);
            _seaEffect.Parameters["FoamCrestStart"].SetValue(_seaConfig.FoamCrestStart);
            _seaEffect.Parameters["FoamCrestStrength"].SetValue(_seaConfig.FoamCrestStrength);
            _seaEffect.Parameters["FoamColor"].SetValue(_seaConfig.FoamColor.ToVector3());
            _seaEffect.Parameters["SssStrength"].SetValue(_seaConfig.SssStrength);
            _seaEffect.Parameters["SssColor"].SetValue(_seaConfig.SssColor.ToVector3());
            _seaEffect.Parameters["SunBeamGate"].SetValue(_seaConfig.SunBeamGate);
            _seaEffect.Parameters["HorizonHazeDistance"].SetValue(_seaConfig.HorizonHazeDistance);
        }

        private void ApplySprayParameters()
        {
            _sprayEffect.Parameters["SprayBoxSize"].SetValue(_seaConfig.Spray.BoxSize.ToVector3());
            _sprayEffect.Parameters["SprayLevelY"].SetValue(_seaConfig.LevelY + _seaConfig.Spray.LevelYAboveSea);
            _sprayEffect.Parameters["SprayWind"].SetValue(_seaConfig.Spray.Wind.ToVector2());
            _sprayEffect.Parameters["SprayRise"].SetValue(_seaConfig.Spray.Rise);
            _sprayEffect.Parameters["SprayTurb"].SetValue(_seaConfig.Spray.Turbulence);
            _sprayEffect.Parameters["DropletSize"].SetValue(_seaConfig.Spray.DropletSize);
            _sprayEffect.Parameters["SprayColor"].SetValue(_seaConfig.Spray.Color.ToVector3());
            _sprayEffect.Parameters["SprayOpacity"].SetValue(_seaConfig.Spray.Opacity);
        }

        /// <summary>(Re)builds the spray's particle buffer at the config's particle count. Deterministic seed.</summary>
        private void BuildSprayBuffers() =>
            Services.BuildBillboardParticles(_seaConfig.Spray.ParticleCount, 5023, ref _sprayVertexBuffer, ref _sprayIndexBuffer);

        /// <summary>The water stands against the island's stone, and over it where a crest is the nearer (#1267).</summary>
        public override bool LapsIsland => Services.TerrainHoleRadius > 0f;

        /// <summary>The rock under the platform (#1267), and nothing else: the water and what stands in it are the blended half
        /// (<see cref="DrawBlended"/>), and it is seen where the water's troughs fall below the platform's foot.</summary>
        public override void Draw(in SceneFrame frame)
        {
            if (Services.TerrainHoleRadius > 0f) _breakers.DrawStack(frame);
        }

        /// <summary>
        /// Draws the sea: a camera-centred grid (snapped to a cell so the waves do not swim) displaced into
        /// Gerstner swell with foam, subsurface scattering and a Fresnel reflection of the current dome,
        /// shadowed by the same cloud field as the rest of the scene.
        /// <para>
        /// <b>All of it is the blended half</b> (#1098): the water writes no depth, so it comes after whatever it lies over, the
        /// rock under the platform (<see cref="Draw"/>) included. It follows the island's depth
        /// like any other scene (<see cref="Backdrop.FollowsIslandDepth"/>): the island's stone is opaque here too (its
        /// triplanar program takes no submerge fade, which only the drain's parts and the balls do), so the water it
        /// stands in front of was always painted over, and the platforms, the lighthouse, the vessels and the school are
        /// opaque.
        /// </para>
        /// </summary>
        public override void DrawBlended(in SceneFrame frame)
        {
            //The pool standing in the drain (#132): the cut around the island keeps a calm disc of water
            //where the funnel's glass cone crosses the mean level, and discards only the annulus hidden
            //inside the island's stone. The radius is the cone's own at LevelY — the same straight span
            //FunnelMesh is built from, so the water and the glass cannot drift — buried POOL_WALL_BIAS into
            //the glass so no sliver of the wall shows under the water's edge (the buried-edge lesson of
            //#109). Clamping the span keeps a config that floods the rim or sits below the hole sane. With
            //TerrainHoleRadius 0 (no island drawn: the map editor with I off) the shader cuts nothing and ignores this figure.
            float poolRadius = PoolRadius(_seaConfig.LevelY);

            //The camera, the sky, the clock, the clouds and the far fade are the pass's (#580); the pool is the sea's own
            _funnelPoolRadius.SetValue(poolRadius);

            //The config-static water values are the sea's own since #580 and were pushed once, at load
            //(ApplySeaParameters): the tropical lagoon draws through its own clone of Sea.fx now, so it
            //can no longer leave its water in this effect's slots — which is why they were re-pushed here
            //every frame until then.

            //Depth-read, not depth-write: a missed ball falls through the surface and the sea has to stop
            //claiming the depth under the waterline so the ball's own pixels run (and fade) instead of being
            //depth-killed by the surface plane. The island is drawn before this (#1267) or after it and is opaque, so it
            //owns its own depth either way; only the open water gives the depth up (#131).
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;

            //Opaque and CullNone (one open surface, read from above and through the crests), and it puts back
            //alpha-blend and the culling; the depth state is the sea's to restore
            _seaPass.Draw(frame, Services.TerrainHoleRadius);

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;

            //The rings of the balls that went in (#1361), on the water and under everything that stands in front of it
            _splashRenderer.DrawRings(frame, _splashes, _surface, new Vector2(Services.TerrainHoleRadius, poolRadius));

            //The oil platforms, after the water (which writes no depth) and cut by their own shader at its line (#969), each in its
            //finer mesh where the tier draws finer meshes and the lens is near it (#1169), and the lighthouse and the two vessels
            //through the same shader, the vessels where their clock has them (#1125)
            _rigs.Draw(frame, _seaConfig.LevelY, Services.FineMeshes);
            _traffic.Draw(frame, _seaConfig.LevelY);

            //The school (#760), with the lens under the water and only then: from above, the surface hides it, and in
            //play the lens never goes under. After the surface, which writes no depth, so a fish between the lens and
            //the surface is drawn over it, as it is.
            if (LensUnderEveryTrough(frame.Camera.Position)) _fish.Draw(frame, _seaConfig.WaterShallow.ToVector3());
        }

        /// <summary>
        /// The water the swell throws up where it strikes the island (#1267), before or after the arena by the side it stands on
        /// (<see cref="SeaBreakers"/>), and the crowns of the balls that went in (#1361). No breakers with no island drawn (the map editor with I off), as nothing is struck.
        /// </summary>
        public override void DrawGrounded(in SceneFrame frame, GroundedPart part)
        {
            if (Services.TerrainHoleRadius > 0f) _breakers.Draw(frame, part, Services.FineMeshes);
            _splashRenderer.DrawCrowns(frame, _splashes, _surface, part);
        }

        /// <summary>The blown spray and spindrift over the water, and with the lens under it the sun's light coming down.</summary>
        public override void DrawOverlays(in SceneFrame frame)
        {
            DrawSpray(frame);

            //The light (#760) here and not with the school: additive and writing no depth, it has to come after the
            //island, the gun and the balls, which both hosts draw after the environment and before the overlays.
            //Drawn with the school, the opaque stone painted over every shaft between the lens and it (the review of
            //the merge); here the stone's depth occludes the shafts behind it and the ones in front of it stay.
            if (LensUnderEveryTrough(frame.Camera.Position)) _shafts.Draw(frame, _seaConfig.LevelY);
        }

        //Whether the lens is under the water wherever the swell stands: deeper than its lowest trough. The surface
        //writes no depth, so anything under it drawn while the lens is still above it shows through the water as
        //through glass - the fault #761 fixed for the fireworks - and LensSubmergedAmount opens half a unit ABOVE the
        //mean level (the review of #760). The swell's reach is the crest bound SeaIntroShots.CREST_REACH states (4.2
        //of the wave amplitude, plus the chop), which bounds a trough too: a Gerstner trough is shallower than its crest.
        private bool LensUnderEveryTrough(Vector3 lens) =>
            lens.Y < _seaConfig.LevelY - (_seaConfig.WaveAmplitude * SWELL_REACH + _seaConfig.ChopAmplitude);

        //The swell's reach in its own amplitude (SeaIntroShots.CREST_REACH, kept in step by hand)
        private const float SWELL_REACH = 4.2f;

        /// <summary>
        /// The farthest <c>Sea.fx</c>'s waves move a vertex sideways, world units: each wave's pinch is
        /// <c>WaveSteepness × WAVE_STEEP_WEIGHT × WaveAmplitude × WAVE_AMP[i]</c>, so their sum bounds it (the sea 1.99, the
        /// lagoon 1.04). The grid's blocks are culled to the lens with their boxes grown by it (<see cref="TerrainPass.SidewaysReach"/>).
        /// </summary>
        internal static float SwayReach(float steepness, float amplitude) => steepness * WAVE_STEEP_WEIGHT * amplitude * WAVE_AMP_SUM;

        //Sea.fx's WAVE_STEEP_WEIGHT and the sum of its WAVE_AMP table, kept in step by hand
        private const float WAVE_STEEP_WEIGHT = 0.70f, WAVE_AMP_SUM = 4.9978f;

        /// <summary>
        /// Draws the sea's blown spray and spindrift: the static billboard buffer animated in the shader, in a
        /// thin slab that follows the camera in XZ but clings to the water surface in Y. Alpha-blended and
        /// depth-read (the waves and the platform occlude the particles behind them) but writing no depth. Sea
        /// scene only.
        /// </summary>
        private void DrawSpray(in SceneFrame frame)
        {
            Matrix inverseView = Matrix.Invert(frame.Camera.View);

            _sprayView.SetValue(frame.Camera.View);
            _sprayProjection.SetValue(frame.Camera.Projection);
            _sprayCameraPosition.SetValue(frame.Camera.Position);
            _sprayCameraRight.SetValue(inverseView.Right);
            _sprayCameraUp.SetValue(inverseView.Up);
            _sprayTime.SetValue(frame.Time);

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            _graphicsDevice.SetVertexBuffer(_sprayVertexBuffer);
            _graphicsDevice.Indices = _sprayIndexBuffer;
            _sprayEffect.CurrentTechnique.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _seaConfig.Spray.ParticleCount * 2);

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //Low and level, out to the water: what a sea IS from a few metres up is the glint and the
            //horizon, and any height at all trades that for a plan view of chop.
            viewpoint = new SceneViewpoint(SceneRenderer.AtBearing(bearing, 520f, _seaConfig.LevelY), 2.1f, 6f, 0f, "the open water");
            return true;
        }

        /// <summary>Frees the water's clone and the spray's buffers; the grid is the cache's and the spray's effect the content manager's.</summary>
        public override void Dispose()
        {
            _rigs?.Dispose();
            _traffic?.Dispose();
            _breakers?.Dispose();
            _splashRenderer?.Dispose();
            _seaEffect?.Dispose();
            _sprayVertexBuffer?.Dispose();
            _sprayIndexBuffer?.Dispose();
            _fish?.Dispose();
            _shafts?.Dispose();
        }
    }
}
