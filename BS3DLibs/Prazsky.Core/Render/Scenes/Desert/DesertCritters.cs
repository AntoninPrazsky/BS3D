using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// THE DESERT'S CREATURES (#966). The owner: "beetles and scorpions crawling out of and back into the sand ... Players must
    /// feel: 'wow, that is beautiful!'" References: <c>966-zimage</c>, <c>966-klein</c> (a scorpion half out of its burrow with
    /// its tail raised, a darkling beetle leaving a trail, a beetle digging back in).
    /// <para>
    /// <b>Every creature's life is a pure function of the clock and its seed</b> (as the birds' and the fish's are), so nothing
    /// is tracked between frames and a capture at a given second is the same picture every run. Its cycle: hidden under the
    /// sand, it comes up out of a burrow nose first (<see cref="EMERGE_SECONDS"/>, a puff of sand and the hole's dark mouth
    /// round it), walks a short curved way on the dune's own height (<see cref="TerrainMirror.Desert"/>) with its legs in a
    /// tripod gait (<see cref="CritterGait"/>), stopping now and then, and digs back in nose down where it stands (<see cref="BURROW_SECONDS"/>, another
    /// puff and the hole). Each cycle comes up somewhere else round its home. The terrain writes depth, so the part still under
    /// the sand is hidden by the sand itself.
    /// </para>
    /// <para>
    /// They are larger than life (<see cref="BEETLE_SIZE"/>, <see cref="SCORPION_SIZE"/>): a real beetle is under a pixel from
    /// anywhere a lens stands in this game, which is #487's firefly lesson. They live in the clearing round the island and on
    /// the first dunes past it (<see cref="RING_IN"/> to <see cref="RING_OUT"/>), where the menu's flight and the chapter tour's
    /// close shot see sand.
    /// </para>
    /// </summary>
    internal sealed class DesertCritters : IDisposable
    {
        private const int BEETLES = 14, SCORPIONS = 6, COUNT = BEETLES + SCORPIONS;
        internal const float RING_IN = 34f, RING_OUT = 105f;
        internal const float BEETLE_SIZE = 0.55f, SCORPION_SIZE = 0.95f;

        //The cycle: its length (rolled per creature between the two), and its parts
        private const float PERIOD_MIN = 16f, PERIOD_SPREAD = 10f;
        internal const float EMERGE_SECONDS = 1.4f, BURROW_SECONDS = 1.6f;
        private const float HIDDEN_SHARE = 0.3f;
        //How far round its home a creature comes up, its walking speeds in body lengths a second and how sharply it turns
        private const float HOME_SPREAD = 7f;
        private const float BEETLE_SPEED = 1.3f, SCORPION_SPEED = 0.9f;
        private const float TURN = 0.35f;

        private readonly GraphicsDevice _device;
        private readonly Effect _effect;
        private readonly EffectTechnique _critterTechnique, _discTechnique;
        private readonly EffectParameter _view, _projection, _cameraPosition, _sunDirection, _sunColor, _zenith, _horizon, _time;
        //The meshes: the beetle's and the scorpion's, then High and Ultra's finer two (CritterMesh.FineBeetle, FineScorpion,
        //#1110), drawn where SceneRenderer.FineMeshes is on, off the same instances
        private readonly VertexBuffer[] _meshes = new VertexBuffer[4];
        private readonly IndexBuffer[] _meshIndices = new IndexBuffer[4];
        private readonly int[] _meshTriangles = new int[4];
        private readonly DynamicVertexBuffer[] _instances = new DynamicVertexBuffer[2];
        private readonly ModelInstance[][] _instanceData = { new ModelInstance[BEETLES + 1], new ModelInstance[SCORPIONS + 1] };

        //THE FEATURED SCORPION AND BEETLE (#966, #1110): the chapter intro's close shots cue one of each to come up out of the
        //sand where their lens is framed (SceneRenderer.CueDesertCritter, DesertIntroShots, DesertLanding), so a shot need not
        //wait for one of the others' cycles to bring one there; re-cued on every frame of the shot, so the creature's life runs
        //on the intro's clock though the scene draws it on the wall clock (a pause or a hitch parts the two). Each comes up, walks a
        //few lengths straight on (FEATURE_SCORPION_WALK, FEATURE_BEETLE_WALK) and digs back in, and is gone after; an onset
        //in the past (the beetle's) has it walking already on the shot's first frame. Slot 0 the beetle, 1 the scorpion, as
        //the meshes; NaN onset: none cued.
        private readonly Vector2[] _featureAt = new Vector2[2];
        private readonly float[] _featureYaw = new float[2], _featureOnset = { float.NaN, float.NaN };
        internal const float FEATURE_SCORPION_WALK = 3.0f, FEATURE_BEETLE_WALK = 3.2f, FEATURE_STOP_SECONDS = 0.6f;
        private readonly int[] _counts = new int[2];

        //The soft discs: a shadow under each creature, the burrow's hole, the puffs; four vertices a disc. ⚠ THE SAND'S
        //RADIANCE IS LINEAR AND HDR: a disc that darkens it is premultiplied BLACK with an alpha, which takes that share of
        //whatever the sand is. The prints were once a premultiplied brown (0.18, 0.12, 0.06 at half), a dark brown read as
        //sRGB but nearly the sunlit sand's own radiance as linear: they changed the sand by 3 to 5 per cent, and no capture
        //ever showed the trail (#1110). The shadow's 0.42 left only its faint rim outside the body showing.
        private const int MAX_DISCS = (COUNT + 2) * 8 + (BEETLES + 1) * TRAIL_PRINTS;
        //The shadow: an ellipse this long and this wide either side of its middle, in body lengths, cast off the body by the
        //height of its middle, and this dark at its middle; no further than a sun this high casts it (its sine, 22 degrees):
        //the ellipse is moved, not stretched, so under a lower one, as the desert's is (#1434), it lies clear of the body, which
        //seems to float
        private const float SHADOW_LENGTH = 0.5f, SHADOW_WIDTH = 0.3f, SHADOW_HEIGHT = 0.2f, SHADOW_LOWEST_SUN = 0.37f;
        private const float SHADOW_ALPHA = 0.7f, PRINT_ALPHA = 0.55f;
        //How far over the sand a disc lies (a print: moved along the line to the lens until it stands this high, as far as
        //PRINT_LOWEST_LOOK lets it, PrintSeenFrom): the clearing is flat and the mirror is the sand's own height there
        private const float DISC_LIFT = 0.03f, PRINT_LOWEST_LOOK = 0.25f;

        //A beetle's trail (the references' double line of footprints): a print where each foot touched down over the last
        //this many steps (cycles of its gait), each this wide in its lengths, under half the 0.115 lengths between the
        //nearest two prints of a side on a straight walk, so each foot's print stands on its own (0.074 apart on the inside
        //of the sharpest curve, where two overlap)
        internal const int TRAIL_STEPS = 7, TRAIL_PRINTS = TRAIL_STEPS * CritterMesh.BEETLE_FEET;
        internal const float PRINT_RADIUS = 0.05f;
        private readonly VertexPositionColorTexture[] _discs = new VertexPositionColorTexture[MAX_DISCS * 4];
        private readonly DynamicVertexBuffer _discBuffer;
        private readonly IndexBuffer _discIndices;

        private readonly Func<float, float, float> _ground;
        //The sand's height under the prints, each sampled once, as it is laid
        private readonly SandHeights _printHeights;
        private readonly float _hazeDistance;

        public DesertCritters(GraphicsDevice device, ContentManager content, DesertSceneConfig config)
        {
            _device = device;
            _ground = (x, z) => TerrainMirror.Desert(x, z, config);
            _printHeights = new SandHeights(_ground);
            _hazeDistance = config.HorizonHazeDistance;

            _effect = content.Load<Effect>("Shaders/Critter");
            EffectParameterCollection p = _effect.Parameters;
            _view = p["View"];
            _projection = p["Projection"];
            _cameraPosition = p["CameraPosition"];
            _sunDirection = p["SunDirection"];
            _sunColor = p["SunColor"];
            _zenith = p["ZenithColor"];
            _horizon = p["HorizonColor"];
            _time = p["Time"];
            p["HazeDistance"].SetValue(_hazeDistance);
            //The gait's stride, a kind's own (the instance says which kind and how it turns, InstanceCustom)
            p["BeetleStride"].SetValue(CritterGait.Stride(scorpion: false));
            p["ScorpionStride"].SetValue(CritterGait.Stride(scorpion: true));
            _critterTechnique = _effect.Techniques["Critter"];
            _discTechnique = _effect.Techniques["Disc"];

            Upload(0, CritterMesh.Beetle());
            Upload(1, CritterMesh.Scorpion());
            Upload(2, CritterMesh.FineBeetle());
            Upload(3, CritterMesh.FineScorpion());
            _instances[0] = new DynamicVertexBuffer(device, ModelInstance.VertexDeclaration, BEETLES + 1, BufferUsage.WriteOnly);
            _instances[1] = new DynamicVertexBuffer(device, ModelInstance.VertexDeclaration, SCORPIONS + 1, BufferUsage.WriteOnly);

            _discBuffer = new DynamicVertexBuffer(device, VertexPositionColorTexture.VertexDeclaration, _discs.Length, BufferUsage.WriteOnly);
            var quad = new short[MAX_DISCS * 6];
            for (int d = 0; d < MAX_DISCS; d++)
            {
                int v = d * 4, i = d * 6;
                quad[i] = (short)v; quad[i + 1] = (short)(v + 1); quad[i + 2] = (short)(v + 2);
                quad[i + 3] = (short)v; quad[i + 4] = (short)(v + 2); quad[i + 5] = (short)(v + 3);
            }
            _discIndices = new IndexBuffer(device, IndexElementSize.SixteenBits, quad.Length, BufferUsage.WriteOnly);
            _discIndices.SetData(quad);
        }

        private void Upload(int kind, (VertexPositionNormalTexture[] Vertices, short[] Indices) mesh)
        {
            _meshes[kind] = new VertexBuffer(_device, VertexPositionNormalTexture.VertexDeclaration, mesh.Vertices.Length, BufferUsage.WriteOnly);
            _meshes[kind].SetData(mesh.Vertices);
            _meshIndices[kind] = new IndexBuffer(_device, IndexElementSize.SixteenBits, mesh.Indices.Length, BufferUsage.WriteOnly);
            _meshIndices[kind].SetData(mesh.Indices);
            _meshTriangles[kind] = mesh.Indices.Length / 3;
        }

        /// <summary>Where one creature is at a moment (see the class doc).</summary>
        internal readonly struct Pose
        {
            public readonly Vector3 Position;   //its foot, on the sand
            public readonly float Yaw, Pitch;   //its heading (radians round Y from +Z) and its nose's tilt (up positive)
            public readonly float Sunk;         //how far under the sand, in its own heights (0 standing on it)
            public readonly float Gait;         //the gait's phase
            public readonly Vector3 Burrow;     //the burrow this cycle came out of (or goes into)
            public readonly float Emerging, Burrowing; //0 to 1 while either is under way, else 0
            public readonly Vector2 Start;      //where this cycle's walk began, its heading and its turn, and how far it has walked
            public readonly float Heading, Turn, Walked;

            public Pose(Vector3 position, float yaw, float pitch, float sunk, float gait, Vector3 burrow, float emerging, float burrowing,
                Vector2 start, float heading, float turn, float walked)
            {
                Position = position; Yaw = yaw; Pitch = pitch; Sunk = sunk; Gait = gait; Burrow = burrow;
                Emerging = emerging; Burrowing = burrowing; Start = start; Heading = heading; Turn = turn; Walked = walked;
            }
        }

        internal static bool IsScorpion(int i) => i >= BEETLES;

        /// <summary>Cues the featured scorpion (or beetle) to come up at <paramref name="at"/> at <paramref name="onset"/>, walking
        /// along <paramref name="yaw"/>.</summary>
        internal void Feature(Vector2 at, float yaw, float onset, bool scorpion = true)
        {
            int slot = scorpion ? 1 : 0;
            _featureAt[slot] = at;
            _featureYaw[slot] = yaw;
            _featureOnset[slot] = onset;
        }

        /// <summary>
        /// How far a featured creature has walked <paramref name="walked"/> seconds into a walk of <paramref name="walk"/>: the
        /// others' stops and starts at <paramref name="speed"/>, setting off from rest over the first
        /// <see cref="FEATURE_STOP_SECONDS"/> and braking steadily to rest over the last (#1110). The close shots' looks follow
        /// it: setting off at the others' pace in one frame, it jerked the scorpion's look at 145 degrees a second squared, and
        /// stopping dead at 40.
        /// </summary>
        internal static float FeatureDistance(float walked, float walk, float speed)
        {
            float from = walk - FEATURE_STOP_SECONDS;
            if (walked <= from) return speed * Along(SetOff(walked));

            float g = SetOff(from);
            float pace = speed * (1f - 0.35f * MathF.Cos(g * 1.9f)) * MathF.Min(from / FEATURE_STOP_SECONDS, 1f), braking = walked - from;
            return speed * Along(g) + pace * (braking - braking * braking / (2f * FEATURE_STOP_SECONDS));

            //Its walk's own clock, eased in: its rate comes up from nought to one over the first FEATURE_STOP_SECONDS
            static float SetOff(float w) => w < FEATURE_STOP_SECONDS ? w * w / (2f * FEATURE_STOP_SECONDS) : w - 0.5f * FEATURE_STOP_SECONDS;
            //The others' stops and starts, a walk of g seconds on that clock
            static float Along(float g) => g - 0.35f * MathF.Sin(g * 1.9f) / 1.9f;
        }

        /// <summary>How long the featured scorpion's (or beetle's) walk lasts.</summary>
        internal static float FeatureWalkSeconds(bool scorpion) => scorpion ? FEATURE_SCORPION_WALK : FEATURE_BEETLE_WALK;

        /// <summary>Where a creature's body (<see cref="CritterMesh"/>, one body length long) is drawn in a pose: scaled to its
        /// kind's size, its nose tipped by the pitch, turned to its heading and sunk into the sand by its own heights (half its
        /// size).</summary>
        internal static Matrix World(in Pose pose, bool scorpion)
        {
            float size = scorpion ? SCORPION_SIZE : BEETLE_SIZE;
            return Matrix.CreateScale(size) * Matrix.CreateRotationX(-pose.Pitch) * Matrix.CreateRotationY(pose.Yaw)
                * Matrix.CreateTranslation(pose.Position - new Vector3(0f, pose.Sunk * size * 0.5f, 0f));
        }

        /// <summary>What a creature's instance carries to <c>Critter.fx</c> beside its <see cref="World"/>: its gait's phase,
        /// its seed (<paramref name="seed"/>, its index; the tail's sway), its kind (0 the beetle, 1 the scorpion), and how many
        /// radians it turns a body length it walks (its curve times its size), which the shader carries a planted foot round
        /// by (<see cref="CritterGait.Foot"/>; the stride is the kind's, set on the effect once).</summary>
        internal static Vector4 InstanceCustom(in Pose pose, int seed, bool scorpion) =>
            new(pose.Gait, seed * 0.137f, scorpion ? 1f : 0f, pose.Turn * (scorpion ? SCORPION_SIZE : BEETLE_SIZE));

        /// <summary>A featured creature's pose, on its own short timeline from its cue; false before and after it. It walks at
        /// its kind's pace with the others' stops and starts, straight on along <paramref name="yaw"/>.</summary>
        internal static bool TryFeaturePose(Vector2 at, float yaw, float onset, float time, Func<float, float, float> ground, out Pose pose,
            bool scorpion = true)
        {
            pose = default;
            float local = time - onset;
            float walk = FeatureWalkSeconds(scorpion);
            float total = EMERGE_SECONDS + walk + BURROW_SECONDS;
            if (float.IsNaN(onset) || local < 0f || local > total) return false;

            float size = scorpion ? SCORPION_SIZE : BEETLE_SIZE;
            float speed = scorpion ? SCORPION_SPEED * SCORPION_SIZE * 0.8f : BEETLE_SPEED * BEETLE_SIZE;
            float distance = FeatureDistance(Math.Clamp(local - EMERGE_SECONDS, 0f, walk), walk, speed);
            Vector2 p = Arc(at, yaw, 0f, distance, out float heading);
            float emerging = Math.Clamp(local / EMERGE_SECONDS, 0f, 1f);
            float burrowing = Math.Clamp((local - EMERGE_SECONDS - walk) / BURROW_SECONDS, 0f, 1f);
            float sunk = (1f - Smooth(emerging)) + Smooth(burrowing);
            float pitch = 0.6f * (1f - Smooth(emerging)) * (emerging < 1f ? 1f : 0f) - 0.55f * Smooth(burrowing);
            pose = new Pose(new Vector3(p.X, ground(p.X, p.Y), p.Y), heading, pitch, sunk, CritterGait.Phase(distance, size, scorpion),
                new Vector3(burrowing > 0f ? p.X : at.X, 0f, burrowing > 0f ? p.Y : at.Y), emerging < 1f ? emerging : 0f, burrowing,
                at, yaw, 0f, distance);
            return true;
        }
        internal static int Count => COUNT;

        /// <summary>The pose of creature <paramref name="i"/> at <paramref name="time"/>, false while it is hidden.</summary>
        internal bool TryPose(int i, float time, out Pose pose) => TryPose(i, time, _ground, out pose);

        internal static bool TryPose(int i, float time, Func<float, float, float> ground, out Pose pose)
        {
            pose = default;
            float period = PERIOD_MIN + PERIOD_SPREAD * Unit(i, 1);
            float clock = time + period * Unit(i, 2) * 7f;
            int cycle = (int)MathF.Floor(clock / period);
            float local = clock - cycle * period;
            float hidden = period * HIDDEN_SHARE;
            if (local < hidden) return false;

            bool scorpion = IsScorpion(i);
            float size = scorpion ? SCORPION_SIZE : BEETLE_SIZE;
            float speed = (scorpion ? SCORPION_SPEED : BEETLE_SPEED) * size;

            //Its home round the island, and this cycle's burrow round its home
            float homeAngle = MathHelper.TwoPi * Unit(i, 3);
            float homeRadius = MathHelper.Lerp(RING_IN, RING_OUT, MathF.Sqrt(Unit(i, 4)));
            var home = new Vector2(MathF.Cos(homeAngle), MathF.Sin(homeAngle)) * homeRadius;
            float burrowAngle = MathHelper.TwoPi * Unit(i, 100 + cycle);
            Vector2 start = home + new Vector2(MathF.Cos(burrowAngle), MathF.Sin(burrowAngle)) * (HOME_SPREAD * Unit(i, 200 + cycle));

            //The walk: on an arc from the burrow, the heading rolled each cycle, the speed stopping and starting
            float walk = local - hidden - EMERGE_SECONDS;
            float walkSeconds = period - hidden - EMERGE_SECONDS - BURROW_SECONDS;
            float walked = Math.Clamp(walk, 0f, walkSeconds);
            float distance = speed * (walked - 0.35f * MathF.Sin(walked * 1.9f + i) / 1.9f + 0.35f * MathF.Sin(i) / 1.9f);
            float heading = MathHelper.TwoPi * Unit(i, 300 + cycle);
            float turn = TURN / size * (Unit(i, 400 + cycle) - 0.5f) * 2f;
            Vector2 at = Arc(start, heading, turn, distance, out float yaw);

            //Up out of the sand nose first, down into it nose first where it stands
            float emerging = Math.Clamp((local - hidden) / EMERGE_SECONDS, 0f, 1f);
            float burrowing = Math.Clamp((local - (period - BURROW_SECONDS)) / BURROW_SECONDS, 0f, 1f);
            float sunk = (1f - Smooth(emerging)) + Smooth(burrowing);
            float pitch = 0.6f * (1f - Smooth(emerging)) * (emerging < 1f ? 1f : 0f) - 0.55f * Smooth(burrowing);
            float y = ground(at.X, at.Y);
            pose = new Pose(new Vector3(at.X, y, at.Y), yaw, pitch, sunk, CritterGait.Phase(distance, size, scorpion),
                new Vector3(burrowing > 0f ? at.X : start.X, 0f, burrowing > 0f ? at.Y : start.Y),
                emerging < 1f ? emerging : 0f, burrowing, start, heading, turn, distance);
            return true;
        }

        /// <summary>
        /// The print a beetle's foot <paramref name="foot"/> (<see cref="CritterMesh.BEETLE_FEET"/>' numbering) left
        /// <paramref name="step"/> steps back (0 its newest; false where it has none): where it lies on the sand (x, z) and how
        /// much of <see cref="PRINT_ALPHA"/> it still has.
        /// <para>
        /// ⚠ A PRINT IS WHERE A FOOT STEPPED (#1217): a foot touches down where its leg's phase in the gait reaches
        /// <see cref="CritterGait.TOUCHDOWN"/>, once a cycle, so at whole cycles of the ground walked off the leg's own phase;
        /// the print lies under it there, the body's pose on its path at that distance with the foot where the mesh and
        /// <c>Critter.fx</c> put it (its place at rest in <see cref="CritterMesh.BeetleFoot"/>, reaching forwards by
        /// <see cref="CritterGait.Stride"/>), and the gait holds the foot on it until it lifts. Laid by arithmetic on the
        /// body's path, the prints once ran in a zig-zag under the shell, two a step where the feet put six.
        /// </para>
        /// <para>
        /// ⚠ A PRINT IS LAID, NOT DRAGGED (#1186): each lies at a distance along this cycle's path, so it stays where the foot
        /// left it until it fades. Placed a fixed distance behind where the beetle was, the whole trail once slid along with
        /// it. Its fade is its age, how far the beetle has walked since: nothing at <see cref="TRAIL_STEPS"/> steps, the
        /// moment it is dropped.
        /// </para>
        /// </summary>
        internal static bool TrailPrint(in Pose pose, int foot, int step, out Vector2 at, out float fade) =>
            LaidPrint(pose, foot, step, out at, out fade, out _);

        //And which of the foot's touchdowns on this walk it is (the whole cycles of its gait walked to it)
        private static bool LaidPrint(in Pose pose, int foot, int step, out Vector2 at, out float fade, out int touchdown)
        {
            at = default;
            fade = 0f;
            touchdown = 0;
            if (step < 0 || step >= TRAIL_STEPS) return false;
            const float SIZE = BEETLE_SIZE, STEPS = CritterGait.BEETLE_STEPS_PER_LENGTH;
            int leg = foot >> 1, side = (foot & 1) == 0 ? -1 : 1;

            //Its touchdowns, in cycles of the gait walked: where the gait plus the leg's own phase reaches the touchdown
            float offset = (CritterGait.TOUCHDOWN - CritterMesh.LegPhase(leg, side)) / MathHelper.TwoPi;
            float whole = MathF.Floor(pose.Walked / SIZE * STEPS - offset) - step;
            float cycle = whole + offset;
            float along = cycle / STEPS * SIZE;
            if (along <= 0f) return false;
            touchdown = (int)whole;

            //The body where it stood then, and the foot off it as the body's matrix places it (DesertCritters.World)
            Vector2 on = Arc(pose.Start, pose.Heading, pose.Turn, along, out float yaw);
            Vector3 rest = CritterMesh.BeetleFoot(leg, side);
            float x = rest.X * SIZE, z = (rest.Z + CritterGait.Stride(scorpion: false) * CritterGait.Forward(CritterGait.TOUCHDOWN)) * SIZE;
            float cos = MathF.Cos(yaw), sin = MathF.Sin(yaw);
            at = new Vector2(on.X + cos * x + sin * z, on.Y - sin * x + cos * z);
            fade = 1f - (pose.Walked - along) / (TRAIL_STEPS / STEPS * SIZE);
            return true;
        }

        /// <summary>Where <see cref="Draw"/> puts the middle of the print <see cref="TrailPrint"/> gives, for a lens at
        /// <paramref name="lens"/>: on the sand (its height kept in <paramref name="heights"/> under the trail
        /// <paramref name="trail"/>, <see cref="SandHeights"/>) and seen from the lens (<see cref="PrintSeenFrom"/>); false
        /// where there is none.</summary>
        internal static bool PrintCentre(in Pose pose, int trail, int foot, int step, Vector3 lens, SandHeights heights,
            out Vector3 centre, out float fade)
        {
            centre = default;
            if (!LaidPrint(pose, foot, step, out Vector2 at, out fade, out int touchdown)) return false;
            centre = PrintSeenFrom(new Vector3(at.X, heights.At(trail, foot, touchdown, at), at.Y), lens);
            return true;
        }

        //Along an arc of curvature `turn` (radians a unit) from `start` heading `heading` (radians from +Z towards +X)
        private static Vector2 Arc(Vector2 start, float heading, float turn, float distance, out float yaw)
        {
            yaw = heading + turn * distance;
            if (MathF.Abs(turn) < 1e-3f) return start + new Vector2(MathF.Sin(heading), MathF.Cos(heading)) * distance;
            return start + new Vector2(MathF.Cos(heading) - MathF.Cos(yaw), MathF.Sin(yaw) - MathF.Sin(heading)) / turn;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        //A hash of a creature and a salt to 0..1
        private static float Unit(int i, int salt)
        {
            uint h = (uint)(i * 374761393 + salt * 668265263) ^ 0x9E3779B9u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }

        /// <summary>Draws the creatures that are above the sand, their shadows, their burrows and the sand they throw;
        /// <paramref name="fine"/> in High and Ultra's finer bodies (<see cref="SceneRenderer.FineMeshes"/>).</summary>
        public void Draw(in SceneFrame frame, bool fine)
        {
            int[] counts = _counts;
            counts[0] = counts[1] = 0;
            int discs = 0;
            Vector3 lens = frame.Camera.Position;
            Matrix view = frame.Camera.View;
            Vector3 right = new(view.M11, view.M21, view.M31);

            for (int i = 0; i < COUNT + 2; i++)
            {
                //The last two are the featured beetle and scorpion, each on its own timeline
                Pose pose;
                int slot = i - COUNT;
                if (slot >= 0
                    ? !TryFeaturePose(_featureAt[slot], _featureYaw[slot], _featureOnset[slot], frame.Time, _ground, out pose, scorpion: slot == 1)
                    : !TryPose(i, frame.Time, out pose))
                    continue;
                bool scorpion = slot >= 0 ? slot == 1 : IsScorpion(i);
                float size = scorpion ? SCORPION_SIZE : BEETLE_SIZE;
                int kind = scorpion ? 1 : 0;

                _instanceData[kind][counts[kind]++] = new ModelInstance(World(pose, scorpion), InstanceCustom(pose, i, scorpion));

                //A beetle's trail: a print where each of its feet stepped, fading with age, seen where it lies on the sand
                if (!scorpion)
                    for (int step = 0; step < TRAIL_STEPS; step++)
                        for (int foot = 0; foot < CritterMesh.BEETLE_FEET && discs < MAX_DISCS; foot++)
                            if (PrintCentre(pose, slot >= 0 ? BEETLES : i, foot, step, lens, _printHeights, out Vector3 centre, out float fade))
                                Quad(ref discs, centre, Vector3.UnitX * (size * PRINT_RADIUS), Vector3.UnitZ * (size * PRINT_RADIUS),
                                    new Color(0f, 0f, 0f, PRINT_ALPHA) * fade);

                //Its shadow while it stands on the sand: a soft ellipse along its body, cast off it away from the sun by the
                //height of its body's middle, so it lies beside the body rather than under it, where the body hid it
                float above = 1f - Math.Clamp(pose.Sunk, 0f, 1f);
                if (above > 0.05f && discs < MAX_DISCS)
                {
                    Vector3 sun = frame.SunDirection;
                    Vector3 shadow = pose.Position + new Vector3(-sun.X, 0f, -sun.Z) * (size * SHADOW_HEIGHT / MathF.Max(sun.Y, SHADOW_LOWEST_SUN));
                    shadow.Y = _ground(shadow.X, shadow.Z) + DISC_LIFT;
                    var along = new Vector3(MathF.Sin(pose.Yaw), 0f, MathF.Cos(pose.Yaw));
                    Quad(ref discs, shadow, new Vector3(along.Z, 0f, -along.X) * (size * SHADOW_WIDTH), along * (size * SHADOW_LENGTH),
                        new Color(0f, 0f, 0f, SHADOW_ALPHA * above));
                }

                //The hole while it comes up or goes down, and the sand thrown from it
                float digging = MathF.Max(pose.Emerging > 0f ? 1f - pose.Emerging * 0.6f : 0f, pose.Burrowing);
                if (digging > 0f && discs < MAX_DISCS)
                {
                    Vector3 hole = new(pose.Burrow.X, _ground(pose.Burrow.X, pose.Burrow.Z), pose.Burrow.Z);
                    FlatDisc(ref discs, hole, size * 0.42f, new Color(0.05f, 0.03f, 0.015f, 0.8f) * digging);
                    //Four puffs of sand, rising and spreading as they thin
                    float age = pose.Emerging > 0f ? pose.Emerging : pose.Burrowing;
                    for (int k = 0; k < 4 && discs < MAX_DISCS; k++)
                    {
                        float a = MathHelper.TwoPi * (k / 4f + Unit(i, 500 + k));
                        Vector3 at = hole + new Vector3(MathF.Cos(a), 0f, MathF.Sin(a)) * (size * (0.2f + 0.5f * age))
                            + Vector3.Up * (size * (0.15f + 0.45f * age));
                        //⚠ Larger and denser, the four ran into one soft blob that hid the creature coming out of it
                        float radius = size * (0.14f + 0.28f * age);
                        float alpha = 0.32f * MathF.Sin(MathF.PI * MathF.Min(age * 1.2f, 1f));
                        FacingDisc(ref discs, at, right, radius, new Color(0.62f, 0.47f, 0.3f) * alpha);
                    }
                }
            }

            _view.SetValue(view);
            _projection.SetValue(frame.Camera.Projection);
            _cameraPosition.SetValue(lens);
            _sunDirection.SetValue(frame.SunDirection);
            _sunColor.SetValue(frame.SunColor);
            _zenith.SetValue(frame.ZenithLinear);
            _horizon.SetValue(frame.HorizonLinear);
            _time.SetValue(frame.Time);

            //The bodies, opaque, the part under the sand hidden by the sand's own depth
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            _effect.CurrentTechnique = _critterTechnique;
            for (int kind = 0; kind < 2; kind++)
            {
                if (counts[kind] == 0) continue;
                _instances[kind].SetData(_instanceData[kind], 0, counts[kind], SetDataOptions.Discard);
                int mesh = fine ? kind + 2 : kind;
                InstanceBinding.Set(_device, _meshes[mesh], 0, _instances[kind], 0);
                _device.Indices = _meshIndices[mesh];
                _effect.CurrentTechnique.Passes[0].Apply();
                _device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, _meshTriangles[mesh], counts[kind]);
            }

            //The discs over the sand and in front of the bodies, premultiplied, reading the depth and writing none
            if (discs > 0)
            {
                _discBuffer.SetData(_discs, 0, discs * 4, SetDataOptions.Discard);
                _device.BlendState = BlendState.AlphaBlend;
                _device.DepthStencilState = DepthStencilState.DepthRead;
                _device.RasterizerState = RasterizerState.CullNone;
                _device.SetVertexBuffer(_discBuffer);
                _device.Indices = _discIndices;
                _effect.CurrentTechnique = _discTechnique;
                _effect.CurrentTechnique.Passes[0].Apply();
                _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, discs * 2);
            }

            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// Where a print lying on the sand at <paramref name="sand"/> is drawn for a lens at <paramref name="lens"/>: moved
        /// along the line to the lens until it stands <see cref="DISC_LIFT"/> over the sand, as high as the other discs, so it
        /// clears the sand's depth as they do (past the clearing too, where the grid stands off the mirror) and is seen
        /// exactly where it lies. From a lens lower than <see cref="PRINT_LOWEST_LOOK"/> (the sine of its height over the
        /// sand) it goes no further along the line than that height allows, so a lens skimming the sand does not pull it
        /// towards itself. ⚠ LIFTED STRAIGHT UP, AS THE OTHER DISCS ARE, A PRINT STOOD BEHIND THE FOOT ON IT (#1217): seen
        /// from 30 degrees over the sand (a 1600 x 900 frame through a 30-degree lens, 2.8 units off) a planted foot's tip came
        /// 15 pixels under the middle of its print, the print seen further off than the sand it lies on. ⚠ Moved only
        /// <see cref="DISC_LIFT"/> along the line, it stood that much times the sine of the lens's height over the sand: a
        /// third as high seen from 20 degrees, and sunk into the outer dunes' grid where that stands over the mirror.
        /// </summary>
        internal static Vector3 PrintSeenFrom(Vector3 sand, Vector3 lens)
        {
            Vector3 toLens = Vector3.Normalize(lens - sand);
            return sand + toLens * (DISC_LIFT / MathF.Max(toLens.Y, PRINT_LOWEST_LOOK));
        }

        /// <summary>
        /// The sand's height under the beetles' prints (#1217), looked up rather than sampled every frame: a print never
        /// moves once laid (<see cref="TrailPrint"/> gives it the same place to the bit until it fades), so its height is
        /// kept in a slot of its own, its trail's, its foot's and its touchdown's (the touchdown counted modulo
        /// <see cref="TRAIL_STEPS"/>, so the prints a trail holds at once never share one), and the sand is sampled again
        /// only when the slot holds another place: once a print, as it is laid. A cache of a pure function, so the picture is
        /// the same as sampling it every frame.
        /// </summary>
        internal sealed class SandHeights
        {
            private readonly Func<float, float, float> _ground;
            private readonly Vector2[] _at = new Vector2[TRAILS * TRAIL_PRINTS];
            private readonly float[] _y = new float[TRAILS * TRAIL_PRINTS];

            /// <summary>The trails a scene draws: every roaming beetle's (its index) and the featured one's, last.</summary>
            internal const int TRAILS = BEETLES + 1;

            internal SandHeights(Func<float, float, float> ground)
            {
                _ground = ground;
                //No place is NaN, so no empty slot answers
                Array.Fill(_at, new Vector2(float.NaN));
            }

            /// <summary>How many times the sand has been sampled (what the slots did not answer).</summary>
            internal int Samples { get; private set; }

            /// <summary>The sand's height at <paramref name="at"/>, where trail <paramref name="trail"/>'s foot
            /// <paramref name="foot"/> touched down for the <paramref name="touchdown"/>th time on this walk.</summary>
            internal float At(int trail, int foot, int touchdown, Vector2 at)
            {
                int slot = (trail * CritterMesh.BEETLE_FEET + foot) * TRAIL_STEPS + (touchdown % TRAIL_STEPS + TRAIL_STEPS) % TRAIL_STEPS;
                if (_at[slot] == at) return _y[slot];
                Samples++;
                _at[slot] = at;
                return _y[slot] = _ground(at.X, at.Y);
            }
        }

        //A disc lying on the sand a hair over it
        private void FlatDisc(ref int discs, Vector3 centre, float radius, Color color)
        {
            centre.Y += DISC_LIFT;
            Quad(ref discs, centre, Vector3.UnitX * radius, Vector3.UnitZ * radius, color);
        }

        //A disc turned to the lens about the vertical
        private void FacingDisc(ref int discs, Vector3 centre, Vector3 right, float radius, Color color) =>
            Quad(ref discs, centre, right * radius, Vector3.Up * radius, color);

        private void Quad(ref int discs, Vector3 centre, Vector3 u, Vector3 v, Color color)
        {
            int at = discs * 4;
            _discs[at] = new VertexPositionColorTexture(centre - u - v, color, new Vector2(-1f, -1f));
            _discs[at + 1] = new VertexPositionColorTexture(centre + u - v, color, new Vector2(1f, -1f));
            _discs[at + 2] = new VertexPositionColorTexture(centre + u + v, color, new Vector2(1f, 1f));
            _discs[at + 3] = new VertexPositionColorTexture(centre - u + v, color, new Vector2(-1f, 1f));
            discs++;
        }

        public void Dispose()
        {
            for (int k = 0; k < _meshes.Length; k++)
            {
                _meshes[k]?.Dispose();
                _meshIndices[k]?.Dispose();
            }
            for (int k = 0; k < _instances.Length; k++) _instances[k]?.Dispose();
            _discBuffer?.Dispose();
            _discIndices?.Dispose();
        }
    }
}
