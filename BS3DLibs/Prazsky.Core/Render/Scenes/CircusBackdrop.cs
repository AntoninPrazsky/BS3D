using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The big top (#690), the twenty-first scene: <c>Circus.fx</c> over the renderer's shared full-screen quad — the
    /// canvas, the side wall, the seats, the ring, the king poles, the spotlights and the bulbs, all analytic — and then
    /// the DEPTH of what can stand in front of the arena, drawn with colour writes off: the floor, an annulus round the
    /// island, so a ball that falls past the rim vanishes into the sawdust, and the king poles, so a lens that passes
    /// outside one sees it in front of the island rather than behind it. See "The big top" in docs/scenes.md.
    /// </summary>
    internal sealed class CircusBackdrop : Backdrop
    {
        /// <summary>The spots, matched by <c>SPOT_COUNT</c> in <c>Circus.fx</c>.</summary>
        public const int SPOT_COUNT = 5;

        /// <summary>
        /// The footlights round the ring, matched by <c>FOOTLIGHT_COUNT</c> in <c>Circus.fx</c>: real lights
        /// (<see cref="SceneLights"/>) as well as lamps the pass draws, because the island's drum is a vertical wall and the
        /// key from the rig overhead grazes it - under the key alone it stood black against the ring. A ring of lamps
        /// lights it from every side the camera can orbit to.
        /// </summary>
        public const int FOOTLIGHT_COUNT = 4;

        /// <summary>
        /// The pools the three spots holding on the island throw on its cap (the review of #690): the pass draws a spot's
        /// beam and its pool on the floor and the seats, but the island and the cluster are not the pass's to light, so
        /// those three beams ended in nothing. Each is a real light a few units over the spot's own wandering aim, moving
        /// with it, in the spot's colour - which is what the shared effect can give: a point light, not a cone. Four
        /// footlights and three pools are seven of <see cref="SceneLights.MaxLights"/>, the eighth left for a blast's
        /// flash.
        /// </summary>
        public const int POOL_COUNT = 3;

        //How far over the island's cap a pool's light hangs, how far it reaches and how strong it is against its spot
        private const float POOL_LIFT = 3f;
        private const float POOL_RANGE = 14f;
        private const float POOL_SHARE = 0.8f;

        //How far a lamp's apex (where its beam starts, at the lens) is from the pivot its rod hangs it by, on the ring:
        //matched by FIXTURE_BACK * 0.5 in Circus.fx, which is where the shader stands the rod. The lamp turns about the
        //middle of its can, as a lamp in a yoke does, so the rod meets the ring at every angle - it stood at the can's
        //middle with the apex on the ring until the review of #690, and slid off the ring as the lamp turned.
        internal const float PIVOT_TO_APEX = 0.95f;

        /// <summary>How far a footlight reaches (the shared effect's (1 - d / range) squared): the drum strongly, and the
        /// cluster and the gun above it as a warm light from below, the way footlights light a stage.</summary>
        public const float FOOTLIGHT_RANGE = 60f;

        /// <summary>How many real lights the scene hands <see cref="SceneLights"/>: the footlights, then the pools.</summary>
        public int LightCount => FOOTLIGHT_COUNT + POOL_COUNT;

        //Where they stand: just inside the curb, a little over the sawdust, and their warm colour. The Game's chapter intro
        //keeps its lens off them with copies of these two and FOOTLIGHT_COUNT (CircusLanding: this class is internal, so
        //its public constant is out of the Game's reach too), which its tests hold equal to these.
        internal const float FOOTLIGHT_INSET = 1.2f;
        internal const float FOOTLIGHT_HEIGHT = 2.2f;
        private static readonly Vector3 FOOTLIGHT_COLOR = new(0.95f, 0.66f, 0.38f);

        //The floor's annulus: segments round, and how far past the wall it reaches so no edge of it is ever in view
        private const int FLOOR_SEGMENTS = 96;
        private const float FLOOR_REACH = 1.2f;

        //The king poles' depth: sides round each, and how much thinner than the drawn pole the depth one is, so the
        //depth never covers a pixel the pass shaded as something behind the pole
        private const int POLE_SIDES = 16;
        private const float POLE_DEPTH_SHARE = 0.96f;

        //The seats' and the curb's depth (#752's verdict): facets round the rake and the curb, and how far each depth face is
        //pushed into its own solid, so the depth never covers a pixel the pass shaded as something in front of it
        private const int SEAT_SEGMENTS = 128;
        private const int CURB_SEGMENTS = 96;
        private const float SOLID_DEPTH_INSET = 0.05f;

        private readonly GraphicsDevice _graphicsDevice;
        private readonly CircusSceneConfig _config = new();

        private readonly Effect _effect;
        private readonly EffectTechnique _floorDepthTechnique;
        private EffectTechnique _sceneTechnique;
        private readonly EffectTechnique _fullTechnique, _reducedTechnique;
        private readonly EffectParameter _viewRayBasis, _cameraPosition, _time, _pixelAngle, _worldViewProjection;
        private readonly EffectParameter _spotPosition, _spotDirection, _spotColor;

        //What the celebration of a won level moves (#1401) and nothing else does, and whether the last frame drawn was in one:
        //the frame after it puts the resting values back once
        private readonly EffectParameter _houseLight, _hazeColor, _beamStrength, _bulbColor, _footlightLevel, _bulbChase, _ringPulse;
        private bool _celebrationDrawn;

        //Its confetti and cold sparks (DrawGrounded)
        private readonly CircusShowParticles _particles;

        //Written in place every frame: the two roving spots move, and a fresh array a frame would be an allocation on the
        //gameplay path (BestPractices.md)
        private readonly Vector3[] _spotPositions = new Vector3[SPOT_COUNT];
        private readonly Vector3[] _spotDirections = new Vector3[SPOT_COUNT];
        private readonly Vector3[] _spotColors = new Vector3[SPOT_COUNT];

        private readonly VertexBuffer _floorVertices;
        private readonly IndexBuffer _floorIndices;
        private float _floorInnerRadius = -1f;

        private readonly VertexBuffer _solidVertices;
        private readonly IndexBuffer _solidIndices;
        private readonly int _solidPrimitives;

        private readonly VertexBuffer _poleVertices;
        private readonly IndexBuffer _poleIndices;
        private readonly int _polePrimitives;

        //The canvas's wear (#976), baked once into a map the roof reads (Circus.fx's CircusCanvasWearBake: why it is baked
        //is that technique's header): the canvas unrolled, the bearing across and the slant down, mipmapped
        private const int WEAR_MAP_WIDTH = 4096, WEAR_MAP_HEIGHT = 1024;
        private RenderTarget2D _wearMap;
        private readonly EffectTechnique _wearBakeTechnique;
        private readonly EffectParameter _canvasWearMap;

        //Colour writes off: the floor pass writes depth and nothing anyone can see. Built once, never per frame.
        private static readonly BlendState DEPTH_ONLY = new() { ColorWriteChannels = ColorWriteChannels.None };

        /// <summary>Loads the effect, caches its per-frame parameters, pushes the config and builds the floor's annulus.</summary>
        public CircusBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            _graphicsDevice = services.GraphicsDevice;
            _effect = content.Load<Effect>("Shaders/Circus");

            _fullTechnique = _effect.Techniques["Circus"];
            _reducedTechnique = _effect.Techniques["CircusReduced"];
            _floorDepthTechnique = _effect.Techniques["CircusFloorDepth"];
            _wearBakeTechnique = _effect.Techniques["CircusCanvasWearBake"];
            _canvasWearMap = _effect.Parameters["CanvasWearMap"];
            _effect.Parameters["CanvasWearTexel"].SetValue(new Vector2(1f / WEAR_MAP_WIDTH, 1f / WEAR_MAP_HEIGHT));
            _sceneTechnique = _fullTechnique;

            _viewRayBasis = _effect.Parameters["ViewRayBasis"];
            _cameraPosition = _effect.Parameters["CameraPosition"];
            _time = _effect.Parameters["CircusTime"];
            _pixelAngle = _effect.Parameters["PixelAngle"];
            _worldViewProjection = _effect.Parameters["WorldViewProjection"];
            _spotPosition = _effect.Parameters["SpotPosition"];
            _spotDirection = _effect.Parameters["SpotDirection"];
            _spotColor = _effect.Parameters["SpotColor"];

            _houseLight = _effect.Parameters["HouseLight"];
            _hazeColor = _effect.Parameters["HazeColor"];
            _beamStrength = _effect.Parameters["BeamStrength"];
            _bulbColor = _effect.Parameters["BulbColor"];
            _footlightLevel = _effect.Parameters["FootlightLevel"];
            _bulbChase = _effect.Parameters["BulbChase"];
            _ringPulse = _effect.Parameters["RingPulse"];

            ApplyParameters();

            _floorVertices = new VertexBuffer(_graphicsDevice, typeof(VertexPosition), (FLOOR_SEGMENTS + 1) * 2, BufferUsage.WriteOnly);
            _floorIndices = BuildFloorIndices();
            BuildPoles(out _poleVertices, out _poleIndices, out _polePrimitives);
            BuildSolids(out _solidVertices, out _solidIndices, out _solidPrimitives);

            SpotCone(_config.Lights, out float cosOuter, out float cosInner);
            _particles = new CircusShowParticles(_graphicsDevice, content.Load<Effect>("Shaders/CircusShow"), _config, cosOuter, cosInner, SPOT_REACH);
        }

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Circus;

        /// <inheritdoc/>
        public override SceneConfig Config => _config;

        //The crown's band over CrownY: Circus.fx's CROWN_BAND, the height the disc that caps the ring is drawn at
        private const float CROWN_BAND = 3.5f;

        /// <summary>
        /// The canvas over (<paramref name="x"/>, <paramref name="z"/>) (#896): the cone from the wall's top to the crown
        /// (r = a + b y, as the shader traces it) and, inside the crown's ring, the disc that caps it.
        /// </summary>
        public override float RoofAbove(float x, float z)
        {
            CircusTentConfig tent = _config.Tent;
            float r = MathF.Sqrt(x * x + z * z);
            if (r <= tent.CrownRadius) return tent.CrownY + CROWN_BAND;
            if (r >= tent.WallRadius) return tent.WallTopY;

            float roofB = (tent.CrownRadius - tent.WallRadius) / (tent.CrownY - tent.WallTopY);
            float roofA = tent.WallRadius - roofB * tent.WallTopY;
            return (r - roofA) / roofB;
        }

        /// <summary>The tent as a ball meets it (#1344): the pass's own solids off the same config (<see cref="SceneSolids.Circus"/>).</summary>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            solids = SceneSolids.Circus(_config);
            return true;
        }

        /// <inheritdoc/>
        public override void OnDetailChanged(float sceneDetail)
        {
            //The reduced program drops the beams, the one part of the pass that integrates five cones per pixel
            _sceneTechnique = sceneDetail > 0.5f ? _fullTechnique : _reducedTechnique;
        }

        private void ApplyParameters()
        {
            CircusTentConfig tent = _config.Tent;
            _effect.Parameters["WallRadius"].SetValue(tent.WallRadius);
            _effect.Parameters["WallTopY"].SetValue(tent.WallTopY);
            _effect.Parameters["CrownRadius"].SetValue(tent.CrownRadius);
            _effect.Parameters["CrownY"].SetValue(tent.CrownY);
            _effect.Parameters["PanelCount"].SetValue((float)tent.PanelCount);
            _effect.Parameters["PanelSag"].SetValue(tent.PanelSag);
            _effect.Parameters["CanvasRed"].SetValue(tent.Red.ToVector3());
            _effect.Parameters["CanvasCream"].SetValue(tent.Cream.ToVector3());
            _effect.Parameters["CurtainColor"].SetValue(tent.Curtain.ToVector3());
            _effect.Parameters["KingPoleCount"].SetValue((float)Math.Clamp(tent.KingPoleCount, 0, 6));
            _effect.Parameters["KingPoleRadius"].SetValue(tent.KingPoleRadius);
            _effect.Parameters["KingPoleThickness"].SetValue(tent.KingPoleThickness);
            _effect.Parameters["PoleColor"].SetValue(tent.PoleColor.ToVector3());

            CircusRingConfig ring = _config.Ring;
            _effect.Parameters["FloorY"].SetValue(ring.FloorY);
            _effect.Parameters["CurbRadius"].SetValue(ring.CurbRadius);
            _effect.Parameters["CurbHeight"].SetValue(ring.CurbHeight);
            _effect.Parameters["CurbThickness"].SetValue(ring.CurbThickness);
            _effect.Parameters["CurbRed"].SetValue(ring.CurbRed.ToVector3());
            _effect.Parameters["CurbGold"].SetValue(ring.CurbGold.ToVector3());
            _effect.Parameters["SawdustColor"].SetValue(ring.Sawdust.ToVector3());
            _effect.Parameters["FloorColor"].SetValue(ring.Floor.ToVector3());

            CircusSeatingConfig seats = _config.Seating;
            _effect.Parameters["SeatInner"].SetValue(seats.InnerRadius);
            _effect.Parameters["SeatOuter"].SetValue(seats.OuterRadius);
            _effect.Parameters["RowDepth"].SetValue(seats.RowDepth);
            _effect.Parameters["RowRise"].SetValue(seats.RowRise);
            _effect.Parameters["SeatRed"].SetValue(seats.SeatRed.ToVector3());
            _effect.Parameters["SeatWood"].SetValue(seats.Wood.ToVector3());
            _effect.Parameters["AisleCount"].SetValue((float)seats.AisleCount);
            _effect.Parameters["AisleWidth"].SetValue(seats.AisleWidth);
            _effect.Parameters["EntranceBearing"].SetValue(MathHelper.ToRadians(seats.EntranceBearingDegrees));
            _effect.Parameters["EntranceWidth"].SetValue(seats.EntranceWidth);

            CircusLightsConfig lights = _config.Lights;
            SpotCone(lights, out float cosOuter, out float cosInner);
            _effect.Parameters["SpotCosOuter"].SetValue(cosOuter);
            _effect.Parameters["SpotCosInner"].SetValue(cosInner);
            _effect.Parameters["SpotReach"].SetValue(SPOT_REACH);
            _effect.Parameters["BulbStrings"].SetValue((float)Math.Clamp(lights.BulbStrings, 0, 24));
            _effect.Parameters["BulbSpacing"].SetValue(lights.BulbSpacing);
            _effect.Parameters["BulbSag"].SetValue(lights.BulbSag);
            _effect.Parameters["HazeDensity"].SetValue(lights.HazeDensity);
            _effect.Parameters["FootlightInset"].SetValue(FOOTLIGHT_INSET);
            _effect.Parameters["FootlightHeight"].SetValue(FOOTLIGHT_HEIGHT);
            _effect.Parameters["FootlightColor"].SetValue(FOOTLIGHT_COLOR);
            ApplyLevels(0f);
        }

        //A beam's soft edge, for the pass and for the paper that falls through it
        private static void SpotCone(CircusLightsConfig lights, out float cosOuter, out float cosInner)
        {
            float half = MathHelper.ToRadians(lights.SpotHalfAngleDegrees);
            cosOuter = MathF.Cos(half * 1.15f);
            cosInner = MathF.Cos(half * 0.85f);
        }

        /// <summary>
        /// Pushes the lights the celebration moves, at <paramref name="show"/> seconds of it (#1401): the house light and the
        /// haze it lights, the beams in the dust, the bulbs and the wave in them, the footlights and the pulse round the ring. At 0 it is the scene
        /// at rest, to the bit: every level is 1 and both the wave and the pulse are off, behind their branches in the shader.
        /// </summary>
        private void ApplyLevels(float show)
        {
            CircusLightsConfig lights = _config.Lights;
            CircusCelebration lit = Lit;
            float bulbs = lit.Bulbs(show);

            _houseLight.SetValue(House(lights.HouseLight.ToVector3(), show));
            _hazeColor.SetValue(House(lights.HazeColor.ToVector3(), show));
            _beamStrength.SetValue(lights.BeamStrength * lit.Beams(show));
            _bulbColor.SetValue(lights.BulbColor.ToVector3() * bulbs);
            _footlightLevel.SetValue(new Vector4(FootlightLevel(0, show), FootlightLevel(1, show),
                FootlightLevel(2, show), FootlightLevel(3, show)));

            //The wave's strengths are of a bulb's resting light, and the shader multiplies the dimmed one
            Vector4 chase = lit.Chase(show);
            _bulbChase.SetValue(new Vector4(chase.X, chase.Y, chase.Z / bulbs, chase.W / bulbs));
            _ringPulse.SetValue(new Vector2(CircusCelebration.RingPhase(show), lit.RingStrength(show)));
        }

        private Vector3 House(Vector3 resting, float show) => _sceneTechnique == _reducedTechnique
            ? Lit.HouseWash(resting, show) : resting * Lit.House(show);

        /// <summary>The celebration's second this frame, 0 with none on: the scene at rest.</summary>
        private float Show => Services.Celebration.RunsIn(SceneKind.Circus) ? Services.Celebration.Seconds : 0f;

        //The choreography of the show that is on, or of an ordinary win's with none, which is at rest at 0
        private CircusCelebration Lit => new(Services.Celebration.Grand);

        /// <inheritdoc/>
        public override float CelebrationSeconds(bool grand) => new CircusCelebration(grand).Length;

        /// <inheritdoc/>
        public override CelebrationCue[] CelebrationCues(bool grand) => grand ? GRAND_CUES : CUES;

        //When the show sounds: every puff of confetti and every burst of the jets, in order
        private static readonly CelebrationCue[] CUES = CuesOf(false), GRAND_CUES = CuesOf(true);

        private static CelebrationCue[] CuesOf(bool grand)
        {
            CircusCelebration show = new(grand);
            List<CelebrationCue> cues = new();
            for (int round = 0; round < show.Rounds; round++)
                cues.Add(new CelebrationCue(CircusCelebration.ConfettiFrom(round), CelebrationSound.ConfettiPuff));
            for (int burst = 0; burst < show.JetBursts; burst++)
                cues.Add(new CelebrationCue(CircusCelebration.JetsFrom(burst), CelebrationSound.SparkJets));

            cues.Sort((a, b) => a.Seconds.CompareTo(b.Seconds));
            return cues.ToArray();
        }

        /// <summary>
        /// The celebration's confetti and cold sparks (#1401), which the full-screen pass cannot draw: with the setting, before the copy
        /// the ceiling's glass bends, what is past the middle of the tub, and after everything the screen draws what is on this
        /// side of it, so the paper falls in front of the gun as well as behind it. Nothing with no show on.
        /// </summary>
        public override void DrawGrounded(in SceneFrame frame, GroundedPart part)
        {
            float show = Show;
            if (show <= 0f) return;

            _particles.Draw(frame, part, show, Services.Celebration.Grand,
                PaperLight(show), _spotPositions, _spotDirections, _spotColors);
        }

        //The house light on the paper: as strong as the canvas's, and never its colour. Where the wash carries the show (Low) gold paper under the
        //green of it came out lime, and gold, red and white is what the paper is.
        private Vector3 PaperLight(float show)
        {
            Vector3 resting = _config.Lights.HouseLight.ToVector3();
            Vector3 house = House(resting, show);
            return resting * ((house.X + house.Y + house.Z) / MathF.Max(resting.X + resting.Y + resting.Z, 1e-4f));
        }

        //How much of its light the ring's pulse adds to a footlight as it passes over it
        private const float FOOTLIGHT_PULSE = 1.1f;

        /// <summary>Footlight <paramref name="index"/>'s level at <paramref name="show"/> seconds of the celebration, 1 at rest.</summary>
        private float FootlightLevel(int index, float show) => Lit.Footlights(show)
            + FOOTLIGHT_PULSE * Lit.RingPulse(FootlightBearing(index), show);

        //How bright the two roving spots are against the three on the island
        internal const float ROVING_SHARE = 0.55f;

        //The distance a spot's pool has its stated intensity at: about the rig's height over the floor, so a spot aimed
        //straight down lands at the intensity the config states
        private const float SPOT_REACH = 62f;

        //The five spots: where on the rig each hangs (bearing, degrees), its colour, and what it aims at. The first three
        //hold on the island, from three sides, so it stands in a pool of crossed light; the last two rove the ring.
        private static readonly float[] SPOT_BEARINGS = { 20f, 140f, 260f, 80f, 320f };
        internal static readonly Vector3[] SPOT_TINTS =
        {
            new(1.00f, 0.90f, 0.74f),
            new(1.00f, 0.62f, 0.30f),
            new(1.00f, 0.42f, 0.62f),
            new(0.50f, 0.76f, 1.00f),
            new(1.00f, 0.86f, 0.62f),
        };

        /// <summary>Where the spots hang and what they aim at this instant, off the wall clock.</summary>
        private void UpdateSpots(float time)
        {
            CircusLightsConfig lights = _config.Lights;

            for (int i = 0; i < SPOT_COUNT; i++)
            {
                SpotAim(i, time, out Vector3 pivot, out Vector3 target, out Vector3 color);
                Vector3 direction = Vector3.Normalize(target - pivot);

                _spotPositions[i] = pivot + direction * PIVOT_TO_APEX;
                _spotDirections[i] = direction;
                _spotColors[i] = color;
            }
        }

        /// <summary>
        /// Spot <paramref name="i"/>'s pivot on the ring, the point it aims at at <paramref name="time"/> and its colour times its
        /// intensity: its own wandering, and through a celebration (#1401) the show's aim and colour over it by
        /// <see cref="CircusCelebration.SpotWeight"/>. The one place the two are blended: the beams, the pools on the floor
        /// (<see cref="UpdateSpots"/>) and the real lights on the island (<see cref="LightPosition"/>) all ask it, so a pool
        /// cannot part from its beam.
        /// </summary>
        private void SpotAim(int i, float time, out Vector3 pivot, out Vector3 target, out Vector3 color)
        {
            float intensity = _config.Lights.SpotIntensity;
            SpotAimOf(_config, i, time, out pivot, out target);

            //The roving pair lands on pale sawdust and would burn it white at the island spots' strength
            color = SPOT_TINTS[i] * intensity * (i < POOL_COUNT ? 1f : ROVING_SHARE);

            float show = Show;
            CircusCelebration lit = Lit;
            float weight = lit.SpotWeight(show);
            if (weight <= 0f) return;

            lit.Spot(i, show, out float swing, out float radius, out Vector3 tint, out float share);

            //Its bearing measured from straight across the tub, so the beams cross over the island. The height is the cap's
            //while they are gathered and that of the seats as the roving pair opens out to them, on the radius itself: read
            //off what is under it, the aim would have dropped five units as it passed the island's rim
            float bearing = MathHelper.ToRadians(SPOT_BEARINGS[i]) + MathHelper.Pi + swing;
            float open = i < POOL_COUNT ? 0f : (radius - CircusCelebration.GATHER_RADIUS)
                / (CircusCelebration.OPEN_ROVING - CircusCelebration.GATHER_RADIUS);
            Vector3 aim = new(MathF.Cos(bearing) * radius,
                MathHelper.Lerp(ArenaIsland.TOP_Y, FloorOrSeatsY(_config, CircusCelebration.OPEN_ROVING), open),
                MathF.Sin(bearing) * radius);

            target = Vector3.Lerp(target, aim, weight);
            color = Vector3.Lerp(color, tint * intensity * share, weight);
        }

        /// <summary>Where a spot at rest aims, on <paramref name="config"/>, with no backdrop: the Potato path's beams turn with these (#1044).</summary>
        internal static void SpotAimOf(CircusSceneConfig config, int i, float time, out Vector3 pivot, out Vector3 target)
        {
            CircusLightsConfig lights = config.Lights;
            float bearing = MathHelper.ToRadians(SPOT_BEARINGS[i]);
            pivot = new Vector3(MathF.Cos(bearing) * lights.SpotRigRadius, lights.SpotRigY, MathF.Sin(bearing) * lights.SpotRigRadius);

            //EVERY LAMP TURNS (#690, the owner's ask): slowly, smoothly, never quite repeating, so the pools of light
            //drift across the scene and the beams with them - a show warming up, not a disco. Each aim is a point
            //moving on two incommensurate slow cycles of its own.
            float speed = lights.SweepSpeed;
            if (i < 3)
            {
                //Three hold on the island: their pools wander round its cap, one way round or the other, now nearer the
                //drain and now nearer the rim - on the stone between the two (the drain's mouth is fourteen across,
                //the cap twenty-six), where a pool can be seen; nearer the middle it lit the glass of the funnel
                float wander = bearing + time * speed * (i == 1 ? -0.55f : 0.45f);
                float reach = 19f + 4.5f * MathF.Sin(time * speed * 0.37f + i * 2.4f);
                target = new Vector3(MathF.Cos(wander) * reach, ArenaIsland.TOP_Y, MathF.Sin(wander) * reach);
            }
            else
            {
                //Two rove the ring and climb into the seats, round and out and back on their own phases
                float sweep = bearing + time * speed * (i == 3 ? 0.6f : -0.5f);
                float radius = 52f + 20f * MathF.Sin(time * speed * 0.29f + i * 1.7f);
                target = new Vector3(MathF.Cos(sweep) * radius, FloorOrSeatsY(config, radius), MathF.Sin(sweep) * radius);
            }
        }

        /// <summary>The height of what a roving spot lands on at <paramref name="radius"/>: the floor, or the rake of the seats.</summary>
        private static float FloorOrSeatsY(CircusSceneConfig config, float radius)
        {
            CircusSeatingConfig seats = config.Seating;
            if (radius < seats.InnerRadius) return config.Ring.FloorY;
            return config.Ring.FloorY + seats.RowRise + (radius - seats.InnerRadius) * seats.RowRise / seats.RowDepth;
        }

        /// <summary>
        /// Bakes the canvas's wear (#976) the first time the scene is drawn: one pass of <c>CircusCanvasWearBake</c> into
        /// <see cref="WEAR_MAP_WIDTH"/> by <see cref="WEAR_MAP_HEIGHT"/>, mipmapped, here where nothing of the frame is bound
        /// yet. The figures it reads are the config's, pushed at load and never changed, so it is never baked again.
        /// </summary>
        public override void BeforeShadowMaps(Vector3 sunDirection)
        {
            if (_wearMap != null) return;

            _wearMap = new RenderTarget2D(_graphicsDevice, WEAR_MAP_WIDTH, WEAR_MAP_HEIGHT, true, SurfaceFormat.Color, DepthFormat.None);

            BlendState blend = _graphicsDevice.BlendState;
            DepthStencilState depth = _graphicsDevice.DepthStencilState;
            RasterizerState rasterizer = _graphicsDevice.RasterizerState;

            _graphicsDevice.SetRenderTarget(_wearMap);
            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.None;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _graphicsDevice.SetVertexBuffer(Services.FullScreenQuad);
            _effect.CurrentTechnique = _wearBakeTechnique;
            _wearBakeTechnique.Passes[0].Apply();
            _graphicsDevice.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
            _graphicsDevice.SetRenderTarget(null);

            _graphicsDevice.BlendState = blend;
            _graphicsDevice.DepthStencilState = depth;
            _graphicsDevice.RasterizerState = rasterizer;

            _canvasWearMap.SetValue(_wearMap);
        }

        /// <summary>
        /// True (#1096): under supersampling the tent is shaded at the display's resolution, one shade a display pixel, and
        /// scaled up (<see cref="SceneRenderer"/>'s <c>DrawBackdropAtDisplayResolution</c>); the island, the gun and the
        /// cluster drawn over it keep their samples. A full-screen pass with the depth test off, so its target wants
        /// neither depth nor samples: everything it draws is sized off <c>PixelAngle</c>, which is the bound target's,
        /// and the depth of what stands in front of the arena goes into the scene's own target in <see cref="DrawDepth"/>.
        /// </summary>
        public override bool DrawsAtDisplayResolution => true;

        /// <summary>
        /// Draws the big top's analytic pass over the shared quad with the depth state off, into whichever target is bound
        /// (the display-resolution one under supersampling). Everything animated — the roving spots, the bulbs' faint
        /// flicker — runs off the frame's wall-clock time, so the tent keeps living while the simulation is paused. The
        /// depth of the floor, the poles, the seats and the curb follows in <see cref="DrawDepth"/>.
        /// </summary>
        public override void Draw(in SceneFrame frame)
        {
            UpdateSpots(frame.Time);

            float show = Show;
            if (show > 0f || _celebrationDrawn) ApplyLevels(show);
            _celebrationDrawn = show > 0f;

            _viewRayBasis.SetValue(SkyRay.Basis(frame.Camera));
            _cameraPosition.SetValue(frame.Camera.Position);
            _time.SetValue(frame.Time);
            //One pixel's angle in the BOUND target, which is what every footprint in the pass (the bulbs' cores, the lamps'
            //glows, the stripes' blend) is sized against: a display pixel when the pass is shaded at display resolution
            _pixelAngle.SetValue(2f / MathF.Max(frame.Camera.Projection.M22 * _graphicsDevice.Viewport.Height, 1f));
            _spotPosition.SetValue(_spotPositions);
            _spotDirection.SetValue(_spotDirections);
            _spotColor.SetValue(_spotColors);

            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.None;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            _graphicsDevice.SetVertexBuffer(Services.FullScreenQuad);
            _effect.CurrentTechnique = _sceneTechnique;
            _effect.CurrentTechnique.Passes[0].Apply();
            _graphicsDevice.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);

            //Space's rule (SpaceBackdrop.Draw): the rest of the frame expects these
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// The depth of what can stand in front of the arena, colour writes off, into the caller's own target: the floor's
        /// annulus round the island, so a ball that falls past the rim vanishes into the sawdust, the king poles, the seats
        /// and the curb. Right after <see cref="Draw"/> when the pass was drawn into that target, and after the scale-up when
        /// it was shaded at display resolution (#1096), whose target holds no depth; the same draws in the same order
        /// either way, so a frame that does not supersample is the frame it always was.
        /// </summary>
        public override void DrawDepth(in SceneFrame frame)
        {
            //The floor's depth, round the island's own hole: rebuilt only when the hole changes, which is a level change
            if (_floorInnerRadius != Services.TerrainHoleRadius) FillFloor(Services.TerrainHoleRadius);

            //Culling off as the pass drew: the floor, the poles and the solids are wound for no side in particular
            _graphicsDevice.BlendState = DEPTH_ONLY;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _worldViewProjection.SetValue(frame.Camera.View * frame.Camera.Projection);
            _graphicsDevice.SetVertexBuffer(_floorVertices);
            _graphicsDevice.Indices = _floorIndices;
            _effect.CurrentTechnique = _floorDepthTechnique;
            _effect.CurrentTechnique.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, FLOOR_SEGMENTS * 2);

            //And the king poles'. The pass is behind everything, so without this a pole the lens stood outside of - the
            //front end's wide orbit passes the poles' radius, and a chapter intro may - was drawn BEHIND the island it
            //stood in front of (#690's review). With its depth the island fails the test where the pole is, and the
            //pole the pass already shaded there stays.
            if (_polePrimitives > 0)
            {
                _graphicsDevice.SetVertexBuffer(_poleVertices);
                _graphicsDevice.Indices = _poleIndices;
                _effect.CurrentTechnique.Passes[0].Apply();
                _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _polePrimitives);
            }

            //And the seats' and the curb's (#752's verdict): the island stands inside both, and without their depth it was drawn
            //in FRONT of the grandstands wherever they stand between it and the lens - the chapter intro's gate shot looks
            //across the rake at it, and a low lens outside the ring across the curb at its foot
            _graphicsDevice.SetVertexBuffer(_solidVertices);
            _graphicsDevice.Indices = _solidIndices;
            _floorDepthTechnique.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _solidPrimitives);

            //Space's rule (SpaceBackdrop.Draw): the rest of the frame expects these
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        private void FillFloor(float innerRadius)
        {
            float outer = _config.Tent.WallRadius * FLOOR_REACH;
            float y = _config.Ring.FloorY;
            VertexPosition[] vertices = new VertexPosition[(FLOOR_SEGMENTS + 1) * 2];

            for (int i = 0; i <= FLOOR_SEGMENTS; i++)
            {
                float angle = i * MathHelper.TwoPi / FLOOR_SEGMENTS;
                float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
                vertices[i * 2] = new VertexPosition(new Vector3(cos * innerRadius, y, sin * innerRadius));
                vertices[i * 2 + 1] = new VertexPosition(new Vector3(cos * outer, y, sin * outer));
            }

            _floorVertices.SetData(vertices);
            _floorInnerRadius = innerRadius;
        }

        /// <summary>
        /// The king poles as closed-sided cylinders for the depth pass, from the floor to where each meets the canvas -
        /// the pass's own figures (<c>KingPoleRadius</c>, <c>KingPoleThickness</c>, the roof cone), built once.
        /// </summary>
        private void BuildPoles(out VertexBuffer vertices, out IndexBuffer indices, out int primitives)
        {
            CircusTentConfig tent = _config.Tent;
            int count = Math.Clamp(tent.KingPoleCount, 0, 6);
            primitives = count * POLE_SIDES * 2;
            vertices = null;
            indices = null;
            if (count == 0) return;

            //Where the canvas is at the poles' radius: r = a + b y over the roof, so y = (r - a) / b
            float roofB = (tent.CrownRadius - tent.WallRadius) / (tent.CrownY - tent.WallTopY);
            float roofA = tent.WallRadius - roofB * tent.WallTopY;
            float top = (tent.KingPoleRadius - roofA) / roofB;
            float bottom = _config.Ring.FloorY;
            float radius = tent.KingPoleThickness * POLE_DEPTH_SHARE;

            VertexPosition[] v = new VertexPosition[count * (POLE_SIDES + 1) * 2];
            short[] index = new short[primitives * 3];
            int vi = 0, ii = 0;

            for (int pole = 0; pole < count; pole++)
            {
                //The pass's own placement: (i + 0.5) of a turn over the count
                float angle = (pole + 0.5f) * MathHelper.TwoPi / count;
                Vector2 centre = new(MathF.Cos(angle) * tent.KingPoleRadius, MathF.Sin(angle) * tent.KingPoleRadius);
                int first = vi;

                for (int side = 0; side <= POLE_SIDES; side++)
                {
                    float a = side * MathHelper.TwoPi / POLE_SIDES;
                    float x = centre.X + MathF.Cos(a) * radius, z = centre.Y + MathF.Sin(a) * radius;
                    v[vi++] = new VertexPosition(new Vector3(x, bottom, z));
                    v[vi++] = new VertexPosition(new Vector3(x, top, z));
                }

                for (int side = 0; side < POLE_SIDES; side++)
                {
                    short b0 = (short)(first + side * 2), t0 = (short)(b0 + 1), b1 = (short)(b0 + 2), t1 = (short)(b0 + 3);
                    index[ii++] = b0; index[ii++] = t0; index[ii++] = b1;
                    index[ii++] = b1; index[ii++] = t0; index[ii++] = t1;
                }
            }

            vertices = new VertexBuffer(_graphicsDevice, typeof(VertexPosition), v.Length, BufferUsage.WriteOnly);
            vertices.SetData(v);
            indices = new IndexBuffer(_graphicsDevice, IndexElementSize.SixteenBits, index.Length, BufferUsage.WriteOnly);
            indices.SetData(index);
        }

        /// <summary>
        /// The seats and the curb as the solids the pass traces them as, for the depth pass (#752's verdict): the rake's cone
        /// and the riser under its front row, both cut away across the performers' entrance exactly where <c>InEntrance</c>
        /// cuts them, the entrance's two side walls, and the curb's inner face, top and outer face - each face pushed
        /// <see cref="SOLID_DEPTH_INSET"/> into its own solid, as the poles are drawn thinner, so from wherever the lens
        /// stands the depth lies a hair behind the surface the pass shaded. Built once off the config.
        /// </summary>
        private void BuildSolids(out VertexBuffer vertices, out IndexBuffer indices, out int primitives)
        {
            CircusSeatingConfig seats = _config.Seating;
            CircusRingConfig ring = _config.Ring;
            float floorY = ring.FloorY;
            float frontY = floorY + seats.RowRise;
            float topY = frontY + (seats.OuterRadius - seats.InnerRadius) * seats.RowRise / seats.RowDepth;
            float entrance = MathHelper.ToRadians(seats.EntranceBearingDegrees);
            float halfGap = seats.EntranceWidth * 0.5f / seats.InnerRadius;
            float inset = SOLID_DEPTH_INSET;

            var v = new List<VertexPosition>();
            var index = new List<short>();

            //A band of quads between two rings, round an arc of a turn: the ring points are (radius, y) at each end
            void Band(float fromAngle, float span, int segments, Vector2 a, Vector2 b)
            {
                int first = v.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = fromAngle + span * i / segments;
                    float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
                    v.Add(new VertexPosition(new Vector3(cos * a.X, a.Y, sin * a.X)));
                    v.Add(new VertexPosition(new Vector3(cos * b.X, b.Y, sin * b.X)));
                }
                for (int i = 0; i < segments; i++)
                {
                    short a0 = (short)(first + i * 2), b0 = (short)(a0 + 1), a1 = (short)(a0 + 2), b1 = (short)(a0 + 3);
                    index.Add(a0); index.Add(b0); index.Add(a1);
                    index.Add(a1); index.Add(b0); index.Add(b1);
                }
            }

            //The rake and the riser, from one edge of the entrance round to the other, so no facet crosses the gap. Pushed
            //outward, which on the rising cone is also down: into the seats from in front and from above alike.
            float from = entrance + halfGap, span = MathHelper.TwoPi - 2f * halfGap;
            Band(from, span, SEAT_SEGMENTS, new Vector2(seats.InnerRadius + inset, frontY - inset), new Vector2(seats.OuterRadius + inset, topY - inset));
            Band(from, span, SEAT_SEGMENTS, new Vector2(seats.InnerRadius + inset, floorY), new Vector2(seats.InnerRadius + inset, frontY - inset));

            //The entrance's side walls: radial planes from the front row back, up to the rake's line, each turned a hair into
            //the seats on its own side
            for (int side = -1; side <= 1; side += 2)
            {
                float bearing = entrance + side * (halfGap + inset / seats.InnerRadius);
                float cos = MathF.Cos(bearing), sin = MathF.Sin(bearing);
                short first = (short)v.Count;
                v.Add(new VertexPosition(new Vector3(cos * seats.InnerRadius, floorY, sin * seats.InnerRadius)));
                v.Add(new VertexPosition(new Vector3(cos * seats.OuterRadius, floorY, sin * seats.OuterRadius)));
                v.Add(new VertexPosition(new Vector3(cos * seats.OuterRadius, topY - inset, sin * seats.OuterRadius)));
                v.Add(new VertexPosition(new Vector3(cos * seats.InnerRadius, frontY - inset, sin * seats.InnerRadius)));
                index.Add(first); index.Add((short)(first + 1)); index.Add((short)(first + 2));
                index.Add(first); index.Add((short)(first + 2)); index.Add((short)(first + 3));
            }

            //The curb: its inner face out, its outer face in and its top down, all into the curb
            float curbTop = floorY + ring.CurbHeight - inset;
            float curbIn = ring.CurbRadius + inset, curbOut = ring.CurbRadius + ring.CurbThickness - inset;
            Band(0f, MathHelper.TwoPi, CURB_SEGMENTS, new Vector2(curbIn, floorY), new Vector2(curbIn, curbTop));
            Band(0f, MathHelper.TwoPi, CURB_SEGMENTS, new Vector2(curbIn, curbTop), new Vector2(curbOut, curbTop));
            Band(0f, MathHelper.TwoPi, CURB_SEGMENTS, new Vector2(curbOut, curbTop), new Vector2(curbOut, floorY));

            primitives = index.Count / 3;
            vertices = new VertexBuffer(_graphicsDevice, typeof(VertexPosition), v.Count, BufferUsage.WriteOnly);
            vertices.SetData(v.ToArray());
            indices = new IndexBuffer(_graphicsDevice, IndexElementSize.SixteenBits, index.Count, BufferUsage.WriteOnly);
            indices.SetData(index.ToArray());
        }

        private IndexBuffer BuildFloorIndices()
        {
            //Culling is off for the pass, so the winding is the convention's only for its own sake
            short[] indices = new short[FLOOR_SEGMENTS * 6];
            for (int i = 0; i < FLOOR_SEGMENTS; i++)
            {
                short a = (short)(i * 2), b = (short)(i * 2 + 1), c = (short)(i * 2 + 2), d = (short)(i * 2 + 3);
                indices[i * 6 + 0] = a;
                indices[i * 6 + 1] = c;
                indices[i * 6 + 2] = b;
                indices[i * 6 + 3] = b;
                indices[i * 6 + 4] = c;
                indices[i * 6 + 5] = d;
            }

            IndexBuffer buffer = new(_graphicsDevice, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            buffer.SetData(indices);
            return buffer;
        }

        /// <summary>Where footlight <paramref name="index"/> stands - the same place the pass draws its lamp.</summary>
        public Vector3 FootlightPosition(int index)
        {
            float bearing = FootlightBearing(index);
            float radius = _config.Ring.CurbRadius - FOOTLIGHT_INSET;
            return new Vector3(MathF.Cos(bearing) * radius, _config.Ring.FloorY + FOOTLIGHT_HEIGHT, MathF.Sin(bearing) * radius);
        }

        private static float FootlightBearing(int index) => (index + 0.5f) * MathHelper.TwoPi / FOOTLIGHT_COUNT;

        /// <summary>Footlight <paramref name="index"/>'s colour at <paramref name="time"/>: steady, as stage lamps are, but for
        /// a breath so slight it is only life - and through a celebration the ring's pulse over it (#1401).</summary>
        public Vector3 FootlightColor(int index, float time) =>
            FOOTLIGHT_COLOR * (0.96f + 0.04f * MathF.Sin(time * 0.7f + index * 2.3f)) * FootlightLevel(index, Show);

        /// <summary>Real light <paramref name="index"/> of <see cref="LightCount"/> at <paramref name="time"/>: a footlight,
        /// then the pool of island spot <c>index - FOOTLIGHT_COUNT</c>, over its aim.</summary>
        public Vector3 LightPosition(int index, float time)
        {
            if (index < FOOTLIGHT_COUNT) return FootlightPosition(index);
            SpotAim(index - FOOTLIGHT_COUNT, time, out _, out Vector3 target, out _);
            return target + new Vector3(0f, POOL_LIFT, 0f);
        }

        /// <summary>See <see cref="LightPosition"/>.</summary>
        public Vector3 LightColor(int index, float time)
        {
            if (index < FOOTLIGHT_COUNT) return FootlightColor(index, time);
            SpotAim(index - FOOTLIGHT_COUNT, time, out _, out _, out Vector3 color);
            return color * POOL_SHARE;
        }

        /// <summary>See <see cref="LightPosition"/>.</summary>
        public float LightRange(int index) => index < FOOTLIGHT_COUNT ? FOOTLIGHT_RANGE : POOL_RANGE;

        //How many steps the rig's level has between dark and rest: one is under two hundredths of the light, which no eye finds
        private const float RIG_STEPS = 64f;

        /// <inheritdoc/>
        public override bool TryGetLightRig(float wallClock, out SceneLightRig rig)
        {
            CircusLightingConfig lighting = _config.Lighting;

            //Through a celebration (#1401) the island, the gun and the balls go down and come back with the house, in steps: a
            //host re-lights its renderers on a change (SkyLightRig.StepSceneLight), a walk that allocates
            float level = MathF.Round(Lit.Rig(Show) * RIG_STEPS) / RIG_STEPS;
            rig = new SceneLightRig(lighting.SkyAmbient.ToVector3() * level, lighting.GroundAmbient.ToVector3() * level,
                lighting.KeyTint.ToVector3() * level, lighting.BackTint.ToVector3() * level);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetSunDirection(out Vector3 direction)
        {
            //The key comes from the spot rig overhead, not from a sun nobody can see through the canvas
            CircusLightingConfig lighting = _config.Lighting;
            direction = SceneRenderer.DirectionFromElevationAzimuth(
                Math.Clamp(lighting.KeyElevationDegrees, 1f, 89f), lighting.KeyAzimuthDegrees);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //The performers' entrance across the ring, with the island and its cluster in front of it and the seats and
            //the bulbs round it. Kept inside the king poles' ring: this pass is drawn behind everything, so a lens that
            //stood behind a pole would see the pole drawn behind the island it ought to hide.
            float entrance = MathHelper.ToRadians(_config.Seating.EntranceBearingDegrees);
            Vector3 gate = new(MathF.Cos(entrance) * _config.Tent.WallRadius, _config.Ring.FloorY + 8f,
                MathF.Sin(entrance) * _config.Tent.WallRadius);
            viewpoint = new SceneViewpoint(gate, 1.1f, 10f, 180f, "the ring");
            return true;
        }

        /// <inheritdoc/>
        public override void Dispose()
        {
            _floorVertices.Dispose();
            _floorIndices.Dispose();
            _poleVertices?.Dispose();
            _poleIndices?.Dispose();
            _solidVertices?.Dispose();
            _solidIndices?.Dispose();
            _wearMap?.Dispose();
            _wearMap = null;
            _particles.Dispose();
        }
    }
}
