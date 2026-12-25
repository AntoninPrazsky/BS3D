using BepuPhysics;
using BepuPhysics.Collidables;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Diagnostics;

namespace BS3D.Screens
{
    /// <summary>
    /// The benchmark's physics segment (#988): the CPU's cost of the game's own simulation, measured apart from the GPU. The
    /// tours' only cluster is the front end's preview, drawn without the game's simulation, so this hangs a shipped level's
    /// cluster in a <see cref="PhysicsWorld"/> the way <c>GameplayScreen</c> builds one - the kinematic glass sized off
    /// <see cref="CeilingPlate"/>, the island's funnel
    /// floor, the scene's colliders where its scene has them (<see cref="SceneColliders"/>, #1343),
    /// <see cref="BallsConstraintsBuilder.BuildBallsStructure"/> at <see cref="ClusterHang.FitWorldOffset"/>, the
    /// spring from the glass (<see cref="PhysicsWorld.BeginStartSwing"/>), and no wind, as no player's session has any (#1427) -
    /// and times every <see cref="PhysicsWorld.FIXED_TIMESTEP"/> step on the stopwatch. Nothing is drawn: the world exists only here.
    /// <para>
    /// <b>The cluster is awake for every step of it, by its own swing</b>: a cluster asleep costs next to nothing, and a
    /// segment that measured one would say nothing of the machine. <see cref="LEVEL"/>'s is far too big to settle in the time
    /// (it had not in fifty seconds of steps), and <c>PhysicsBenchTests</c> holds that it is still stepped at the end, so a
    /// level redrawn or swapped for one that settles sooner says so there.
    /// </para>
    /// <para>
    /// It is the game's steady load, not its worst: no shot is fired, nothing attaches or falls. A level's cost is mostly
    /// its sockets' solve, which this is, and a shot adds one body and a handful of sockets to it.
    /// </para>
    /// <para>
    /// The first <see cref="WARMUP_STEPS"/> are the code's first use (the JIT, the pool's first buffers) and are reported
    /// apart, as a tour's first seconds are.
    /// </para>
    /// </summary>
    internal sealed class PhysicsBench : IDisposable
    {
        /// <summary>The level hung: the largest cluster that ships (1204 balls, 32 levels deep), so a machine that holds it holds every level.</summary>
        internal const string LEVEL = "Girandole";

        /// <summary>A second of the game's steps, left out of the figures.</summary>
        internal const int WARMUP_STEPS = 120;

        /// <summary>Ten seconds of the game's steps.</summary>
        internal const int STEPS = 1200;

        private static readonly Action NO_CONTACT_WORK = () => { };

        private readonly PhysicsWorld _world;
        private readonly WindField _wind;
        private readonly int _steps;
        private readonly FrameStats _measured, _warmup = new(WARMUP_STEPS);
        private float _clock;
        private int _taken;
        private BodyHandle _anyBall;

        /// <summary>How many balls the cluster holds.</summary>
        internal int Balls { get; }

        /// <param name="map">The cluster's map; centred here, as the game centres it.</param>
        /// <param name="wind">The air it hangs in, which also keeps it awake: <see cref="WindField.None"/> for the benchmark, which
        /// measures the game that is played, and a breeze for <see cref="PhysicsWarmup"/>, whose small cluster would settle and sleep.</param>
        /// <param name="steps">How many steps are measured after the warm-up; <see cref="STEPS"/> but for a test.</param>
        /// <param name="workerThreads">The world's worker threads, 0 for one a processor as the game's world has.</param>
        /// <param name="solids">The scene's ground, for the colliders a level's world has round the island (#1343), or null
        /// for a scene with none. They cost the cluster's step nothing (no static's bounds reach the field), which is what
        /// building them here lets a run show.</param>
        internal PhysicsBench(BallsMap map, WindField wind, int steps = STEPS, int workerThreads = 0, SceneSolids solids = null)
        {
            _wind = wind;
            _steps = steps;
            _measured = new FrameStats(steps);

            map.Center();
            Microsoft.Xna.Framework.Vector3 offset = ClusterHang.FitWorldOffset(map, out float fieldTopY);

            _world = new PhysicsWorld(workerThreads: workerThreads);
            try
            {
                Balls = Hang(map, offset, fieldTopY, solids);
            }
            catch
            {
                //A world half built is still a buffer pool and a dispatcher's threads
                _world.Dispose();
                throw;
            }
        }

        //The glass, the floor and the cluster, as GameplayScreen builds them; how many balls it hung
        private int Hang(BallsMap map, Microsoft.Xna.Framework.Vector3 offset, float fieldTopY, SceneSolids solids)
        {
            float ceilingY = CeilingPlate.CentreYAbove(fieldTopY);
            Box glass = new(CeilingPlate.FootprintFor(map.StageSizeX), CeilingPlate.THICKNESS, CeilingPlate.FootprintFor(map.StageSizeZ));
            BodyHandle ceilingHandle = _world.Simulation.Bodies.Add(BodyDescription.CreateKinematic(
                new System.Numerics.Vector3(0f, ceilingY, 0f),
                new CollidableDescription(_world.Simulation.Shapes.Add(glass), 0.1f),
                new BodyActivityDescription(PhysicsWorld.SLEEP_THRESHOLD)));
            BodyReference ceiling = new(ceilingHandle, _world.Simulation.Bodies);

            FunnelPhysics.Build(_world.Simulation, _world.BufferPool, ArenaIsland.TOP_Y, ArenaIsland.FUNNEL_BOTTOM_Y,
                ArenaIsland.FUNNEL_TOP_RADIUS, ArenaIsland.FUNNEL_HOLE_RADIUS, ArenaIsland.FLOOR_RADIUS,
                ArenaIsland.DISH_DEPTH, ArenaIsland.FUNNEL_SEGMENTS);

            //All of them at once: a level's far ground follows over its first frames, and a measurement wants it there
            if (solids != null) SceneColliders.Build(_world.Simulation, _world.BufferPool, solids).BuildRest();

            PhysicsBall[,,] balls = BallsConstraintsBuilder.BuildBallsStructure(map.GetStaticBallsArray(), _world.Simulation, ceiling,
                offset.ToNumerics());
            int count = 0;
            foreach (PhysicsBall ball in balls)
                if (ball != null && count++ == 0) _anyBall = ball.BallReference.Handle;

            _world.BeginStartSwing(balls);
            if (_wind.Strength > 0f) _world.KeepClusterAwake(balls);
            return count;
        }

        /// <summary>
        /// Puts the cluster to sleep and wakes it again (<see cref="PhysicsWorld.SleepAndWake"/>): what
        /// <see cref="PhysicsWarmup"/> runs between its slices of steps so that a level's first settle is not where Bepu's
        /// sleep and wake are compiled (#1241). The cluster carries on as it was, its sleep threshold included.
        /// </summary>
        internal void SleepAndWake()
        {
            _world.SleepAndWake(_anyBall);
            SleepCycles++;
        }

        /// <summary>How many times <see cref="SleepAndWake"/> has run.</summary>
        internal int SleepCycles { get; private set; }

        /// <summary>How many steps have been taken, the warm-up's included.</summary>
        internal int Taken => _taken;

        /// <summary>How many bodies the solver still steps: a body asleep is skipped (#1086's warm-up must not sleep).</summary>
        internal int AwakeBodies => _world.Simulation.Bodies.ActiveSet.Count;

        /// <summary>Whether every step has been taken.</summary>
        internal bool Done => _taken >= WARMUP_STEPS + _steps;

        /// <summary>How far through the steps it is, 0 to 1.</summary>
        internal float Progress => (float)_taken / (WARMUP_STEPS + _steps);

        /// <summary>The mean step of the last <see cref="Run"/>, in milliseconds: what the benchmark's live graph shows (0 before any).</summary>
        internal float SliceMean { get; private set; }

        /// <summary>
        /// Takes steps until <paramref name="milliseconds"/> of wall time have gone or every step is taken, each timed on its
        /// own: a frame's share, so the window keeps answering while a slow machine steps.
        /// </summary>
        internal void Run(double milliseconds)
        {
            long start = Stopwatch.GetTimestamp();
            double tick = 1000.0 / Stopwatch.Frequency;
            float sum = 0f;
            int count = 0;
            while (!Done && (Stopwatch.GetTimestamp() - start) * tick < milliseconds)
            {
                long before = Stopwatch.GetTimestamp();
                _world.Wind = _wind.Acceleration(_clock);
                _clock += PhysicsWorld.FIXED_TIMESTEP;
                _world.Step(PhysicsWorld.FIXED_TIMESTEP, NO_CONTACT_WORK);
                float took = (float)((Stopwatch.GetTimestamp() - before) * tick);
                (_taken++ < WARMUP_STEPS ? _warmup : _measured).Add(took);
                sum += took;
                count++;
            }
            if (count > 0) SliceMean = sum / count;
        }

        /// <summary>
        /// A step's budget: the time it simulates. A step that takes longer than that cannot keep up with the clock, whatever
        /// the display: the game takes 120 steps a second at any refresh, so the physics' share of the frame is the share of
        /// every second it takes, a step's time over this.
        /// </summary>
        internal const float STEP_BUDGET_MILLISECONDS = 1000f * PhysicsWorld.FIXED_TIMESTEP;

        /// <summary>The measured steps' figures, over <see cref="STEP_BUDGET_MILLISECONDS"/>.</summary>
        internal FrameStats.Summary Summarize() => _measured.Summarize(STEP_BUDGET_MILLISECONDS);

        /// <summary>The warm-up steps' figures.</summary>
        internal FrameStats.Summary SummarizeWarmup() => _warmup.Summarize(STEP_BUDGET_MILLISECONDS);

        /// <summary>The share of every second, and so of every frame, that steps of <paramref name="stepMilliseconds"/> take.</summary>
        internal static float TimeShare(float stepMilliseconds) => stepMilliseconds / STEP_BUDGET_MILLISECONDS;

        public void Dispose() => _world.Dispose();
    }
}
