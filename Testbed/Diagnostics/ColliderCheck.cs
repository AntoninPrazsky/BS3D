using BepuPhysics;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Testbed.Diagnostics
{
    /// <summary>
    /// The <c>collidercheck</c> harness (#1343, #1344): builds the scene's colliders in the running world
    /// (<see cref="SceneColliders"/>) and lets three lots of balls go at them. <b>Rings round the island</b>, where the
    /// scene has a ground: how far each lies off the ground the scene says it has (<see cref="SceneSolids.Ground"/>).
    /// <b>One over each of the nearest boxes and cylinders</b> (a roof, a boulder, a bale, a stump): whether it lies
    /// against its own (its centre a ball's radius off that box or cylinder), on the ground clear of it, somewhere else
    /// (on another prop, as a ball let go over a bench's back comes to lie on its seat), sunk in its own, or is gone.
    /// <b>Shots from the island's rim</b>, all round and at four elevations, at the gun's speed: whether each has
    /// stopped out on the scenery, is still on its way, came back to the island, or is gone, and how far from the
    /// island's middle each was ever seen. <see cref="SETTLE_SECONDS"/> in it prints the
    /// three and one <c>[collidercheck]</c> verdict.
    /// <para>
    /// It does <b>not</b> end the run: the balls stay where they lie, so <c>shot=</c> with a pinned camera photographs
    /// them on what is drawn, which is the half no number gives, and the run says where the nearest props' tops are and
    /// where the nearest stopped shots lie, for <c>campos=</c>/<c>camtarget=</c> to be pinned on them. The rings' figures compare the collider with the
    /// scene's CPU ground, and <c>mirrorcheck</c> compares that ground with the drawn one; a box or a cylinder is
    /// compared with nothing here but the picture, and <b>the meadow's planting is checked nowhere else</b> (it is
    /// built with its meshes, on a device, so the logic tests cannot build it).
    /// </para>
    /// <para>
    /// The logic tests hold the same on the default configs and seeds. This one runs on the scene as this run built
    /// it: its live config, its seed offset and the rounding the GPU's noise hash was found to have.
    /// </para>
    /// <para>
    /// The exit code is 0 when every ring's ball lies within <see cref="ALLOWANCE"/> of the ground, or over it against a box
    /// or a cylinder (a ball come down on a rock lies there, and is counted; #1449), and nothing went
    /// where it cannot go, 1 when one did, 2 when the scene has no collider. What cannot be: a ball of a ring gone
    /// through the ground; <b>a ball let go over a prop gone</b> (through a roof to the kill plane, with or without a
    /// ground under it: it was let go over the prop's middle) <b>or sunk in its own prop</b> (its centre inside the box
    /// or cylinder it was let go over, which is where it lies when that prop has no collider and a ground under it);
    /// and, in a scene that closes over the island (the big top, the cavern), <b>a shot seen further from the island's
    /// middle than anything solid stands</b>, or gone where a ground lies under the whole of it (the big top). A shot
    /// that comes down in the cavern's lake is the kill plane's, and is only counted; so is any ball that went under a
    /// water with no bed (<see cref="SceneWater"/>), a ring's that rolled into the meadow's pond (#1412). Each of the three was seen to
    /// fail with the colliders of the props and the surfaces left unbuilt: both cities and the meadow on their props,
    /// the big top and the cavern on their shots. A run that is ended from outside loses the code, and the verdict
    /// line says the same.
    /// </para>
    /// </summary>
    internal sealed class ColliderCheck
    {
        /// <summary>
        /// How long the balls are given to fall, roll and stop, in simulated seconds. The steepest shots are still in the
        /// air then (a shot fired at 75° is up for some forty seconds), and are counted as on their way.
        /// </summary>
        public const float SETTLE_SECONDS = 6f;

        /// <summary>The speed under which a ball out on the scenery counts as stopped, in units a second.</summary>
        public const float STOPPED_SPEED = 0.5f;

        /// <summary>
        /// How far a ball's lowest point may stand from the ground under it, in world units: a ball on a slope (its
        /// centre stands off the ground along the slope's normal, not straight up) and the collider's flat facets
        /// under a curved field. The logic tests' own figure for the ground near the island.
        /// </summary>
        public const float ALLOWANCE = 0.3f;

        /// <summary>How far over the ground, or over a prop's top, a ball is let go, in world units.</summary>
        public const float DROP_HEIGHT = 3f;

        /// <summary>How many of the scene's boxes, and how many of its cylinders, a ball is let go over: the nearest.</summary>
        public const int PROPS = 16;

        /// <summary>The speed the shots leave the rim at: the gun's (the Game's and the Testbed's <c>SHOOT_SPEED</c>).</summary>
        public const float SHOT_SPEED = 200f;

        private const int BEARINGS = 16;

        //From the drum's foot, over the bank the scenes raise against it, out to open ground
        private static readonly float[] RADII = { 27f, 28.5f, 31f, 36f, 45f, 60f };

        //The shots' elevations in degrees: along the ground, into what stands on it, and up at a roof
        private static readonly float[] ELEVATIONS = { 3f, 20f, 45f, 75f };

        private enum Lot { Ring, Box, Cylinder, Shot }

        //One ball of the check: which lot it is of, and its ring, its prop's index or its elevation's
        private readonly record struct Let(PhysicsBall Ball, Lot Lot, int Index);

        private readonly SceneColliders _colliders;
        private readonly SceneSolids _solids;
        private readonly string _scene;
        private readonly List<PhysicsBall> _shots, _loose;
        private readonly List<Let> _let = new();
        private readonly float _killPlaneY;

        //Whether the scene closes over the island, so nothing fired in it can leave; how far from the island's middle its
        //furthest solid point stands; and the furthest each ball of the check was seen from there, squared, as _let has them
        private readonly bool _closed;
        private readonly float _reach;
        private readonly List<float> _furthest = new();

        private float _clock;
        private bool _reported;

        private ColliderCheck(SceneColliders colliders, SceneSolids solids, SceneKind scene, List<PhysicsBall> shots,
            List<PhysicsBall> loose, float killPlaneY)
        {
            _colliders = colliders;
            _solids = solids;
            _scene = scene.ToString();
            _shots = shots;
            _loose = loose;
            _killPlaneY = killPlaneY;

            //The two scenes with a roof and a wall all round
            _closed = scene is SceneKind.Circus or SceneKind.Cavern;

            float reach = 0f;
            foreach (Vector3 point in solids.Triangles) reach = MathF.Max(reach, point.Length());
            foreach (SolidBox box in solids.Boxes) reach = MathF.Max(reach, box.Centre.Length() + box.Size.Length() * 0.5f);
            foreach (SolidCylinder cylinder in solids.Cylinders)
                reach = MathF.Max(reach, cylinder.Centre.Length() + cylinder.Length * 0.5f + cylinder.Radius);
            _reach = reach;
        }

        /// <summary>
        /// Builds the colliders of <paramref name="solids"/> in <paramref name="world"/> and lets the balls go at them,
        /// into <paramref name="loose"/>, the host's released balls, so they are drawn and stepped as those are. Null,
        /// with the exit code set, when <paramref name="solids"/> is null: the scene has no collider.
        /// </summary>
        /// <param name="solids">The scene's outline: its backdrop's, or the host's own for a scene it draws itself
        /// (a city's towers, <see cref="SceneSolids.City"/>).</param>
        /// <param name="killPlaneY">The height the host retires a ball at.</param>
        public static ColliderCheck Begin(PhysicsWorld world, SceneSolids solids, SceneKind scene, List<PhysicsBall> shots,
            List<PhysicsBall> loose, float killPlaneY)
        {
            if (solids == null)
            {
                Console.WriteLine($"[collidercheck] {scene}: this scene has no collider");
                Environment.ExitCode = 2;
                return null;
            }

            long started = Stopwatch.GetTimestamp();
            SceneColliders colliders = SceneColliders.Build(world.Simulation, world.BufferPool, solids);
            double near = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            colliders.BuildRest();

            Console.WriteLine(FormattableString.Invariant(
                $"[collidercheck] {scene}: {colliders.Triangles} triangles in {colliders.Statics} statics ({solids.Boxes.Length} boxes, {solids.Cylinders.Length} cylinders, {solids.Triangles.Length / 3} triangles of surface), what is near built in {near:0.0} ms and all of it in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms")
                + (colliders.Refused == 0 ? "" : $", {colliders.Refused} REFUSED"));

            ColliderCheck check = new(colliders, solids, scene, shots, loose, killPlaneY);

            if (solids.Ground != null)
                for (int ring = 0; ring < RADII.Length; ring++)
                {
                    if (RADII[ring] >= solids.GroundReach) continue;

                    for (int bearing = 0; bearing < BEARINGS; bearing++)
                    {
                        //Each ring turned a little past the last, so no two balls roll down the same line
                        float angle = (bearing + ring * 0.37f) / BEARINGS * MathF.Tau;
                        float x = RADII[ring] * MathF.Cos(angle), z = RADII[ring] * MathF.Sin(angle);
                        check.LetGo(world, new Vector3(x, solids.Ground(x, z) + DROP_HEIGHT, z), default, Lot.Ring, ring);
                    }
                }

            check.LetGoOverProps(world);

            //The shots: from just outside the coping, a little over the island's top, outward
            for (int bearing = 0; bearing < BEARINGS; bearing++)
                for (int e = 0; e < ELEVATIONS.Length; e++)
                {
                    float angle = (bearing + e * 0.29f) / BEARINGS * MathF.Tau, elevation = MathHelper.ToRadians(ELEVATIONS[e]);
                    Vector3 outward = new(MathF.Cos(angle), 0f, MathF.Sin(angle));
                    Vector3 muzzle = outward * (ArenaIsland.RADIUS + 1.5f) + Vector3.UnitY * (ArenaIsland.TOP_Y + 2f);
                    Vector3 velocity = (outward * MathF.Cos(elevation) + Vector3.UnitY * MathF.Sin(elevation)) * SHOT_SPEED;
                    check.LetGo(world, muzzle, velocity, Lot.Shot, e);
                }

            return check;
        }

        private void LetGo(PhysicsWorld world, Vector3 at, Vector3 velocity, Lot lot, int index)
        {
            PhysicsBall ball = new()
            {
                BallReference = world.AddLooseBall(at.ToNumerics(), velocity.ToNumerics()),
                Type = (BallType)(1 + _let.Count % 7),
                Kind = BallKind.Normal,
                Untimed = true,
            };

            _let.Add(new Let(ball, lot, index));
            _furthest.Add(at.LengthSquared());
            _loose.Add(ball);
        }

        //A ball over the top of each of the nearest boxes and cylinders, unless something else of the scene stands there
        //(a setback tower is boxes stood on boxes)
        private void LetGoOverProps(PhysicsWorld world)
        {
            SolidBox[] boxes = _solids.Boxes.ToArray();
            SolidCylinder[] cylinders = _solids.Cylinders.ToArray();

            var tops = new List<(float Distance, Lot Lot, int Index, Vector3 Top)>();
            for (int b = 0; b < boxes.Length; b++)
            {
                //The box's highest point over its middle, however it is turned
                Vector3 half = boxes[b].Size * 0.5f;
                Matrix turn = Matrix.CreateFromQuaternion(boxes[b].Orientation);
                float rise = MathF.Abs(turn.M12) * half.X + MathF.Abs(turn.M22) * half.Y + MathF.Abs(turn.M32) * half.Z;
                Vector3 top = boxes[b].Centre + Vector3.UnitY * rise;
                if (top.Y > _killPlaneY) tops.Add((Flat(top), Lot.Box, b, top));
            }

            for (int c = 0; c < cylinders.Length; c++)
            {
                float upright = MathF.Abs(cylinders[c].Axis.Y);
                float rise = upright * cylinders[c].Length * 0.5f + MathF.Sqrt(MathF.Max(0f, 1f - upright * upright)) * cylinders[c].Radius;
                Vector3 top = cylinders[c].Centre + Vector3.UnitY * rise;
                if (top.Y > _killPlaneY) tops.Add((Flat(top), Lot.Cylinder, c, top));
            }

            tops.Sort((a, b) => a.Distance.CompareTo(b.Distance));

            int overBoxes = 0, overCylinders = 0;
            var where = new System.Text.StringBuilder[] { new(), new() };
            foreach ((_, Lot lot, int index, Vector3 top) in tops)
            {
                if (lot == Lot.Box ? overBoxes >= PROPS : overCylinders >= PROPS) continue;

                Vector3 from = top + Vector3.UnitY * DROP_HEIGHT;
                if (Covered(boxes, cylinders, lot, index, top + Vector3.UnitY * 0.6f) || Covered(boxes, cylinders, lot, index, from)) continue;

                LetGo(world, from, default, lot, index);

                //Where the nearest few are, so a camera can be pinned on them
                if ((lot == Lot.Box ? overBoxes : overCylinders) < NAMED)
                    where[lot == Lot.Box ? 0 : 1].Append(FormattableString.Invariant($" ({top.X:0.0},{top.Y:0.0},{top.Z:0.0})"));

                if (lot == Lot.Box) overBoxes++;
                else overCylinders++;
            }

            if (overBoxes > 0) Console.WriteLine($"[collidercheck]   the nearest boxes' tops:{where[0]}");
            if (overCylinders > 0) Console.WriteLine($"[collidercheck]   the nearest cylinders' tops:{where[1]}");
        }

        //How many of the props a ball is let go over, and how many of the stopped shots, are named with where they are
        private const int NAMED = 6;

        private static float Flat(Vector3 at) => MathF.Sqrt(at.X * at.X + at.Z * at.Z);

        //Whether a ball at a point would touch any box or cylinder of the scene other than its own
        private static bool Covered(SolidBox[] boxes, SolidCylinder[] cylinders, Lot own, int ownIndex, Vector3 point)
        {
            for (int b = 0; b < boxes.Length; b++)
                if (!(own == Lot.Box && b == ownIndex) && Off(boxes[b], point) < BallsConstraintsBuilder.BALL_RADIUS) return true;

            for (int c = 0; c < cylinders.Length; c++)
                if (!(own == Lot.Cylinder && c == ownIndex) && Off(cylinders[c], point) < BallsConstraintsBuilder.BALL_RADIUS) return true;

            return false;
        }

        //Whether a ball at a point lies against any box or cylinder of the scene, as one let go over a prop lies against its own
        private static bool AgainstAProp(SolidBox[] boxes, SolidCylinder[] cylinders, Vector3 point)
        {
            float radius = BallsConstraintsBuilder.BALL_RADIUS;

            foreach (SolidBox box in boxes)
                if (MathF.Abs(Off(box, point) - radius) <= ALLOWANCE) return true;

            foreach (SolidCylinder cylinder in cylinders)
                if (MathF.Abs(Off(cylinder, point) - radius) <= ALLOWANCE) return true;

            return false;
        }

        /// <summary>
        /// A slope a ball should not stop on, in degrees: the ground lets a ball that has stopped go on any slope over
        /// about 4.8° (<see cref="SceneColliders.ROLLING_RESISTANCE"/>), so one at rest on ground steeper than this is held
        /// by something else, a prop or another ball, or by the hold itself if it has gone wrong (#1347).
        /// </summary>
        private const float STEEP_DEGREES = 6f;

        //How steep the scene's ground is under a point, in degrees, from its heights a quarter of a unit either side
        private float Steepness(float x, float z)
        {
            const float h = 0.25f;
            float dx = (_solids.Ground(x + h, z) - _solids.Ground(x - h, z)) / (2f * h);
            float dz = (_solids.Ground(x, z + h) - _solids.Ground(x, z - h)) / (2f * h);
            return MathHelper.ToDegrees(MathF.Atan(MathF.Sqrt(dx * dx + dz * dz)));
        }

        //How far a point stands off a box: nothing inside it
        private static float Off(in SolidBox box, Vector3 point)
        {
            Vector3 local = Vector3.Transform(point - box.Centre, Quaternion.Conjugate(box.Orientation));
            Vector3 half = box.Size * 0.5f;
            Vector3 past = new(MathF.Max(MathF.Abs(local.X) - half.X, 0f), MathF.Max(MathF.Abs(local.Y) - half.Y, 0f),
                MathF.Max(MathF.Abs(local.Z) - half.Z, 0f));
            return past.Length();
        }

        //And off a cylinder
        private static float Off(in SolidCylinder cylinder, Vector3 point)
        {
            Vector3 from = point - cylinder.Centre;
            float along = Vector3.Dot(from, cylinder.Axis);
            float past = MathF.Max(MathF.Abs(along) - cylinder.Length * 0.5f, 0f);
            float out_ = MathF.Max((from - cylinder.Axis * along).Length() - cylinder.Radius, 0f);
            return MathF.Sqrt(past * past + out_ * out_);
        }

        /// <summary>The scenery's hold on every loose ball of the host, for one step: its <c>PerStepForces</c> calls this.</summary>
        public void Hold(float dt)
        {
            _colliders.Hold(_shots, dt);
            _colliders.Hold(_loose, dt);

            //How far out each shot of a closed scene has been: a shot that left through the wall is gone by the report,
            //as one that came down in the lake is, and only where it was tells the two apart
            if (!_closed || _reported) return;

            for (int i = 0; i < _let.Count; i++)
            {
                if (_let[i].Lot != Lot.Shot) continue;

                BodyReference body = _let[i].Ball.BallReference;
                if (body.Exists) _furthest[i] = MathF.Max(_furthest[i], body.Pose.Position.LengthSquared());
            }
        }

        /// <summary>Counts the simulated time and reports once, <see cref="SETTLE_SECONDS"/> in.</summary>
        public void Update(float simulatedSeconds)
        {
            if (_reported) return;

            _clock += simulatedSeconds;
            if (_clock < SETTLE_SECONDS) return;

            _reported = true;
            Report();
        }

        private void Report()
        {
            float radius = BallsConstraintsBuilder.BALL_RADIUS;
            bool ground = _solids.Ground != null;

            //The rings
            float[] lowest = new float[RADII.Length], highest = new float[RADII.Length];
            int[] lying = new int[RADII.Length], dropped = new int[RADII.Length];
            Array.Fill(lowest, float.MaxValue);
            Array.Fill(highest, float.MinValue);

            int rings = 0, off = 0, through = 0, moving = 0, under = 0, propped = 0;
            float worst = 0f;
            System.Numerics.Vector3 worstAt = default;

            //The ring balls at rest, how many on ground steeper than STEEP_DEGREES, and the steepest (#1347)
            int resting = 0, restingSteep = 0;
            float steepest = 0f;
            System.Numerics.Vector3 steepestAt = default;

            //The props, boxes then cylinders: against its own, on the ground, somewhere else, gone, sunk in its own
            int[,] props = new int[2, 5];
            SolidBox[] boxes = _solids.Boxes.ToArray();
            SolidCylinder[] cylinders = _solids.Cylinders.ToArray();

            //The shots: stopped out on the scenery, still on their way, back on the island, gone; and the furthest stopped
            int fired = 0, stopped = 0, onTheWay = 0, back = 0, gone = 0, shotsOut = 0;
            float furthest = 0f;
            var stoppedAt = new List<System.Numerics.Vector3>();

            //Past what is solid by more than a ball and the margin a stopped one is held at
            float outside = (_reach + 1f) * (_reach + 1f);

            for (int i = 0; i < _let.Count; i++)
            {
                Let let = _let[i];
                BodyReference body = let.Ball.BallReference;
                bool there = body.Exists;
                System.Numerics.Vector3 at = there ? body.Pose.Position : default;
                float clearance = there && ground ? at.Y - radius - _solids.Ground(at.X, at.Z) : float.NaN;
                if (there && body.Awake) moving++;

                //Under the water: the host found it going through the surface, and it has gone or there is no bed to lie on
                bool sank = let.Ball.Wet && (!there || (ground && _solids.Ground(at.X, at.Z) <= SceneSolids.NO_BED_Y));

                switch (let.Lot)
                {
                    case Lot.Ring:
                        rings++;
                        dropped[let.Index]++;
                        if (sank)
                        {
                            under++;
                            break;
                        }

                        //Gone: the host retired it at its kill plane, which is a ball that went through the ground
                        if (!there)
                        {
                            off++;
                            through++;
                            break;
                        }

                        lying[let.Index]++;
                        lowest[let.Index] = MathF.Min(lowest[let.Index], clearance);
                        highest[let.Index] = MathF.Max(highest[let.Index], clearance);

                        if (ground && !body.Awake)
                        {
                            resting++;
                            float steep = Steepness(at.X, at.Z);
                            if (steep > STEEP_DEGREES) restingSteep++;
                            if (steep > steepest)
                            {
                                steepest = steep;
                                steepestAt = at;
                            }
                        }
                        if (MathF.Abs(clearance) <= ALLOWANCE) break;

                        //Come to lie on a prop, which holds it over the ground: under the ground nothing excuses it
                        if (clearance > 0f && AgainstAProp(boxes, cylinders, at.ToXna()))
                        {
                            propped++;
                            break;
                        }

                        off++;
                        if (MathF.Abs(clearance) > MathF.Abs(worst))
                        {
                            worst = clearance;
                            worstAt = at;
                        }
                        break;

                    case Lot.Box:
                    case Lot.Cylinder:
                        int kind = let.Lot == Lot.Box ? 0 : 1;
                        float own = !there ? 0f
                            : let.Lot == Lot.Box ? Off(boxes[let.Index], at.ToXna()) : Off(cylinders[let.Index], at.ToXna());

                        if (sank) under++;
                        else if (!there) props[kind, 3]++;
                        else if (own < radius - ALLOWANCE) props[kind, 4]++;
                        else if (MathF.Abs(own - radius) <= ALLOWANCE) props[kind, 0]++;
                        else if (ground && MathF.Abs(clearance) <= ALLOWANCE) props[kind, 1]++;
                        else props[kind, 2]++;
                        break;

                    default:
                        fired++;

                        //Out of a scene nothing can leave: seen past everything solid, or gone where a ground lies under
                        //the whole of the scene
                        if (_closed && (_furthest[i] > outside || (ground && !there))) shotsOut++;

                        if (!there) gone++;
                        else if (at.X * at.X + at.Z * at.Z < ArenaIsland.RADIUS * ArenaIsland.RADIUS) back++;
                        else if (body.Awake && body.Velocity.Linear.Length() > STOPPED_SPEED) onTheWay++;
                        else
                        {
                            stopped++;
                            stoppedAt.Add(at);
                            furthest = MathF.Max(furthest, MathF.Sqrt(at.X * at.X + at.Z * at.Z));
                        }
                        break;
                }
            }

            for (int ring = 0; ring < RADII.Length; ring++)
            {
                if (dropped[ring] == 0) continue;

                Console.WriteLine(lying[ring] == 0
                    ? FormattableString.Invariant($"[collidercheck]   dropped at {RADII[ring]:0.0}: none left")
                    : FormattableString.Invariant(
                        $"[collidercheck]   dropped at {RADII[ring]:0.0}: {lying[ring]} of {dropped[ring]} there, {lowest[ring]:+0.00;-0.00;0.00} to {highest[ring]:+0.00;-0.00;0.00} off the ground"));
            }

            if (resting > 0)
                Console.WriteLine(FormattableString.Invariant(
                    $"[collidercheck]   at rest: {resting} of the rings' balls, {restingSteep} on ground steeper than {STEEP_DEGREES:0}°, the steepest {steepest:0.0}° at ({steepestAt.X:0.0}, {steepestAt.Z:0.0})"));

            if (propped > 0) Console.WriteLine($"[collidercheck]   on a prop: {propped} of the rings' balls");

            string[] names = { "boxes", "cylinders" };
            int lost = 0, sunk = 0;
            for (int kind = 0; kind < 2; kind++)
            {
                int over = props[kind, 0] + props[kind, 1] + props[kind, 2] + props[kind, 3] + props[kind, 4];
                if (over == 0) continue;

                lost += props[kind, 3];
                sunk += props[kind, 4];
                Console.WriteLine($"[collidercheck]   let go over {over} {names[kind]}: {props[kind, 0]} lie against theirs, {props[kind, 1]} on the ground clear of it, {props[kind, 2]} elsewhere, {props[kind, 4]} sunk in theirs, {props[kind, 3]} gone");
            }

            Console.WriteLine(FormattableString.Invariant(
                $"[collidercheck]   fired {fired} from the rim at {SHOT_SPEED:0}: {stopped} stopped on the scenery (the furthest {furthest:0} out), {onTheWay} still on their way, {back} came back to the island, {gone} gone")
                + (_closed ? FormattableString.Invariant($", {shotsOut} out of the scene (nothing solid past {_reach:0})") : ""));

            //Where the nearest of the stopped ones lie, so a camera can be pinned on them
            if (stoppedAt.Count > 0)
            {
                stoppedAt.Sort((a, b) => (a.X * a.X + a.Z * a.Z).CompareTo(b.X * b.X + b.Z * b.Z));

                var where = new System.Text.StringBuilder();
                for (int i = 0; i < Math.Min(NAMED, stoppedAt.Count); i++)
                    where.Append(FormattableString.Invariant($" ({stoppedAt[i].X:0.0},{stoppedAt[i].Y:0.0},{stoppedAt[i].Z:0.0})"));
                Console.WriteLine($"[collidercheck]   the nearest stopped shots:{where}");
            }

            if (under > 0) Console.WriteLine($"[collidercheck]   went under the water: {under} of the rings' balls and the props'");

            string summary = FormattableString.Invariant(
                $"{_scene} n={_let.Count} rings {rings} off the ground {off} (allowance {ALLOWANCE:0.0#}), lost over a prop {lost}, sunk in a prop {sunk}, out of a closed scene {shotsOut}, still moving {moving}");

            if (off == 0 && lost == 0 && sunk == 0 && shotsOut == 0)
            {
                Console.WriteLine($"[collidercheck] {summary} PASS");
                Environment.ExitCode = 0;
                return;
            }

            Console.WriteLine(through > 0
                ? $"[collidercheck] {summary}, a ball went through to the kill plane FAIL"
                : off > 0
                    ? FormattableString.Invariant($"[collidercheck] {summary}, the worst {worst:+0.00;-0.00;0.00} at ({worstAt.X:0.0}, {worstAt.Z:0.0}) FAIL")
                    : $"[collidercheck] {summary} FAIL");
            Environment.ExitCode = 1;
        }
    }
}
