using BepuPhysics;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Testbed.Diagnostics
{
    /// <summary>
    /// The <c>collidercheck</c> harness (#1343): builds the scene's colliders in the running world
    /// (<see cref="SceneColliders"/>), drops rings of balls round the island, and once they have had
    /// <see cref="SETTLE_SECONDS"/> prints how far each ring lies off the ground the scene says it has
    /// (<see cref="SceneSolids.Ground"/>) and one <c>[collidercheck]</c> verdict. It does <b>not</b> end the run: the
    /// balls stay where they lie, so <c>shot=</c> with a pinned camera photographs them on the ground that is drawn,
    /// which is the half no number gives: the figures compare the collider with the scene's CPU ground, and
    /// <c>mirrorcheck</c> compares that ground with the drawn one.
    /// <para>
    /// The logic tests hold the same comparison on the default configs and seeds. This one runs on the scene as this
    /// run built it: its live config, its seed offset and the rounding the GPU's noise hash was found to have.
    /// </para>
    /// <para>
    /// The exit code is 0 when every ball lies within <see cref="ALLOWANCE"/> of the ground, 1 when one does not or
    /// went through, 2 when the scene has no collider. A run that is ended from outside loses the code, and the
    /// verdict line says the same.
    /// </para>
    /// </summary>
    internal sealed class ColliderCheck
    {
        /// <summary>How long the balls are given to fall, roll off the bank and stop, in simulated seconds.</summary>
        public const float SETTLE_SECONDS = 6f;

        /// <summary>
        /// How far a ball's lowest point may stand from the ground under it, in world units: a ball on a slope (its
        /// centre stands off the ground along the slope's normal, not straight up) and the collider's flat facets
        /// under a curved field. The logic tests' own figure for the ground near the island.
        /// </summary>
        public const float ALLOWANCE = 0.3f;

        /// <summary>How far over the ground a ball is let go, in world units.</summary>
        public const float DROP_HEIGHT = 3f;

        private const int BEARINGS = 16;

        //From the drum's foot, over the bank the scenes raise against it, out to open ground
        private static readonly float[] RADII = { 27f, 28.5f, 31f, 36f, 45f, 60f };

        private readonly SceneColliders _colliders;
        private readonly SceneSolids _solids;
        private readonly string _scene;
        private readonly List<PhysicsBall> _shots, _loose;
        private readonly List<PhysicsBall> _dropped = new();
        private readonly int[] _ringOf;

        private float _clock;
        private bool _reported;

        private ColliderCheck(SceneColliders colliders, SceneSolids solids, string scene, List<PhysicsBall> shots,
            List<PhysicsBall> loose)
        {
            _colliders = colliders;
            _solids = solids;
            _scene = scene;
            _shots = shots;
            _loose = loose;
            _ringOf = new int[RADII.Length * BEARINGS];
        }

        /// <summary>
        /// Builds the colliders of <paramref name="scene"/> in <paramref name="world"/> and lets the balls go over them,
        /// into <paramref name="loose"/>, the host's released balls, so they are drawn and stepped as those are. Null,
        /// with the exit code set, for a scene that has no collider.
        /// </summary>
        public static ColliderCheck Begin(PhysicsWorld world, SceneRenderer renderer, SceneKind scene,
            List<PhysicsBall> shots, List<PhysicsBall> loose)
        {
            if (!renderer.TryGetSolids(scene, out SceneSolids solids))
            {
                Console.WriteLine($"[collidercheck] {scene}: this scene has no collider");
                Environment.ExitCode = 2;
                return null;
            }

            long started = Stopwatch.GetTimestamp();
            SceneColliders colliders = SceneColliders.Build(world.Simulation, world.BufferPool, solids);
            colliders.BuildRest();

            Console.WriteLine(FormattableString.Invariant(
                $"[collidercheck] {scene}: {colliders.Triangles} triangles in {colliders.Statics} statics, built in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms"));

            ColliderCheck check = new(colliders, solids, scene.ToString(), shots, loose);

            for (int ring = 0; ring < RADII.Length; ring++)
                for (int bearing = 0; bearing < BEARINGS; bearing++)
                {
                    //Each ring turned a little past the last, so no two balls roll down the same line
                    float angle = (bearing + ring * 0.37f) / BEARINGS * MathF.Tau;
                    float x = RADII[ring] * MathF.Cos(angle), z = RADII[ring] * MathF.Sin(angle);

                    PhysicsBall ball = new()
                    {
                        BallReference = world.AddLooseBall(new System.Numerics.Vector3(x, solids.Ground(x, z) + DROP_HEIGHT, z), default),
                        Type = (BallType)(1 + (ring * BEARINGS + bearing) % 7),
                        Kind = BallKind.Normal,
                        Untimed = true,
                    };

                    check._ringOf[check._dropped.Count] = ring;
                    check._dropped.Add(ball);
                    loose.Add(ball);
                }

            return check;
        }

        /// <summary>The ground's hold on every loose ball of the host, for one step: its <c>PerStepForces</c> calls this.</summary>
        public void Hold(float dt)
        {
            _colliders.Hold(_shots, dt);
            _colliders.Hold(_loose, dt);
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
            float[] lowest = new float[RADII.Length], highest = new float[RADII.Length];
            int[] lying = new int[RADII.Length];
            Array.Fill(lowest, float.MaxValue);
            Array.Fill(highest, float.MinValue);

            int off = 0, moving = 0;
            float worst = 0f;
            System.Numerics.Vector3 worstAt = default;

            for (int i = 0; i < _dropped.Count; i++)
            {
                BodyReference body = _dropped[i].BallReference;
                int ring = _ringOf[i];

                //Gone: the host retired it at its kill plane, which is a ball that went through the ground
                if (!body.Exists)
                {
                    off++;
                    worst = float.PositiveInfinity;
                    continue;
                }

                System.Numerics.Vector3 at = body.Pose.Position;
                float clearance = at.Y - radius - _solids.Ground(at.X, at.Z);

                lying[ring]++;
                lowest[ring] = MathF.Min(lowest[ring], clearance);
                highest[ring] = MathF.Max(highest[ring], clearance);
                if (body.Awake) moving++;

                if (MathF.Abs(clearance) <= ALLOWANCE) continue;

                off++;
                if (MathF.Abs(clearance) > MathF.Abs(worst))
                {
                    worst = clearance;
                    worstAt = at;
                }
            }

            for (int ring = 0; ring < RADII.Length; ring++)
                Console.WriteLine(lying[ring] == 0
                    ? FormattableString.Invariant($"[collidercheck]   dropped at {RADII[ring]:0.0}: none left")
                    : FormattableString.Invariant(
                        $"[collidercheck]   dropped at {RADII[ring]:0.0}: {lying[ring]} of {BEARINGS} there, {lowest[ring]:+0.00;-0.00;0.00} to {highest[ring]:+0.00;-0.00;0.00} off the ground"));

            string summary = FormattableString.Invariant(
                $"{_scene} n={_dropped.Count} off the ground {off} (allowance {ALLOWANCE:0.0#}), still moving {moving}");

            if (off == 0)
            {
                Console.WriteLine($"[collidercheck] {summary} PASS");
                Environment.ExitCode = 0;
                return;
            }

            Console.WriteLine(float.IsInfinity(worst)
                ? $"[collidercheck] {summary}, a ball went through to the kill plane FAIL"
                : FormattableString.Invariant(
                    $"[collidercheck] {summary}, the worst {worst:+0.00;-0.00;0.00} at ({worstAt.X:0.0}, {worstAt.Z:0.0}) FAIL"));
            Environment.ExitCode = 1;
        }
    }
}
