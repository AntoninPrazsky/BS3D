using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace BS3D.Tests
{
    /// <summary>
    /// One drop cinematic flown against a REAL drop (#1367): a group of a shipped level's balls, cut loose in the game's own
    /// simulation over the island's own funnel (<see cref="FunnelPhysics"/>), its live balls handed every frame to the game's
    /// own <see cref="DropFocus"/>, and the focus to the real <see cref="DropCinematic"/>, as <c>GameplayScreen</c> does it.
    /// <see cref="DropCinematicFlight"/> flies a smooth synthetic subject; this one's subject bounces off the glass, rattles in
    /// the throat and thins to the last ball or two, which is what the owner saw shake.
    /// </summary>
    internal static class DropFunnelFlight
    {
        /// <summary>The game's kill plane (<c>GameplayScreen.KILL_PLANE_Y</c>, which the tests' stand-in screen does not carry).</summary>
        public const float KILL_PLANE_Y = -42f;

        /// <summary>Where the player watches from before the shot, in front of the field as the play camera stands.</summary>
        private static readonly Vector3 PLAYER_EYE = new(0f, 6f, 38f);

        /// <summary>One frame: the lens and what it looks at, the focus it followed and how much of it was the funnel's.</summary>
        internal readonly record struct Frame(float Time, Vector3 Lens, Vector3 Target, Vector3 Subject, float FunnelShare, int Live);

        /// <summary>
        /// Flies one shot to its end: <paramref name="groupSize"/> balls of <paramref name="level"/>, the connected run that
        /// <paramref name="seed"/> picks, released together from where the level hangs them (moved up to
        /// <paramref name="lateralReach"/> off the drain's axis) with up to <paramref name="swirl"/> units a second round the axis,
        /// as a group cut loose by a shot's push lands on the dish off the axis and runs round the cone, the cinematic rolled by
        /// the same seed. The frames come as the game's do: the world stepped in whole 1/120 s steps on an accumulator, every ball
        /// read where the frame draws it (<see cref="PhysicsBall.InterpolatedPose"/>), and the cinematic fed, as
        /// <c>GameplayScreen.Update</c> feeds it, what the last frame drew before this frame's step.
        /// </summary>
        public static List<Frame> Fly(string level, SceneKind scene, int seed, int groupSize, float frameSeconds = 1f / 75f,
            float seconds = 8f, float lateralReach = 6f, float swirl = 5f)
        {
            BallsMap map = new(Level.Load(Shipped.Level(level + ".json")).Map);
            Random random = new(seed);
            KeepOnlyAGroup(map, groupSize, random);

            float bearing = (float)(random.NextDouble() * MathF.Tau);
            float reach = lateralReach * (float)random.NextDouble();
            Vector3 lateral = new(MathF.Cos(bearing) * reach, 0f, MathF.Sin(bearing) * reach);

            using HungLevel hung = new(map, lateral, workerThreads: 1);

            FunnelPhysics.Build(hung.World.Simulation, hung.World.BufferPool, ArenaIsland.TOP_Y, ArenaIsland.FUNNEL_BOTTOM_Y,
                ArenaIsland.FUNNEL_TOP_RADIUS, ArenaIsland.FUNNEL_HOLE_RADIUS, ArenaIsland.FLOOR_RADIUS,
                ArenaIsland.DISH_DEPTH, ArenaIsland.FUNNEL_SEGMENTS);

            List<PhysicsBall> falling = new();
            BallsConstraintsBuilder.ReleaseAllBalls(hung.Balls, hung.Map, hung.World.Simulation, falling);

            //Round the axis, one way or the other, at a speed the seed picks
            float spin = swirl * (float)random.NextDouble() * (random.Next(2) == 0 ? 1f : -1f);
            foreach (PhysicsBall ball in falling)
            {
                System.Numerics.Vector3 at = ball.BallReference.Pose.Position;
                System.Numerics.Vector3 round = new(-at.Z, 0f, at.X);
                if (round.LengthSquared() > 1e-6f) round = System.Numerics.Vector3.Normalize(round);
                ball.BallReference.Velocity.Linear = round * spin;
                ball.SnapshotPose();
            }

            DropFocus focus = new(KILL_PLANE_Y);
            focus.Reset();
            Feed(focus, falling, 1f);
            focus.TryResolve(out Vector3 start);

            DropCinematic cinematic = new();
            float underside = hung.Ceiling.Pose.Position.Y - CeilingPlate.THICKNESS * 0.5f;
            cinematic.Begin(scene, start, PLAYER_EYE, falling.Count, random, DropCinematicFlight.SEA_LEVEL_Y, underside,
                DropCinematicFlight.WaterOf(scene));

            List<Frame> frames = new();
            float accumulator = 0f, alpha = 1f;

            for (float t = 0f; t <= seconds; t += frameSeconds)
            {
                //What the last frame drew, as the game's cinematic reads it before the frame's own step
                Feed(focus, falling, alpha);
                bool alive = focus.TryResolve(out Vector3 subject);

                cinematic.Update(frameSeconds, alive, subject, focus.FunnelShare);
                if (!cinematic.Running) break;

                frames.Add(new Frame(t, cinematic.Position, cinematic.Target, subject, focus.FunnelShare, Live(falling)));

                accumulator += frameSeconds;
                while (accumulator >= HungLevel.TIMESTEP)
                {
                    foreach (PhysicsBall ball in falling) ball.SnapshotPose();
                    hung.Run(HungLevel.TIMESTEP);
                    accumulator -= HungLevel.TIMESTEP;
                }

                alpha = accumulator / HungLevel.TIMESTEP;
            }

            return frames;
        }

        /// <summary>
        /// The worst angular acceleration of the view's direction over a flight, in radians a second squared, and when: the
        /// second difference of the unit vector from the lens to its target, which is what reads as shake on screen. The
        /// blend-in's first frames are left out (<paramref name="skipSeconds"/>): the camera's own Lerp from the play pose
        /// carries them.
        /// </summary>
        public static (float acceleration, float time) WorstViewAcceleration(List<Frame> frames, float dt, float skipSeconds = 0.25f)
        {
            float worst = 0f, when = 0f;
            for (int i = 1; i + 1 < frames.Count; i++)
            {
                if (frames[i].Time < skipSeconds) continue;

                Vector3 a = Direction(frames[i - 1]), b = Direction(frames[i]), c = Direction(frames[i + 1]);
                float acceleration = (c - 2f * b + a).Length() / (dt * dt);

                if (acceleration > worst) { worst = acceleration; when = frames[i].Time; }
            }

            return (worst, when);
        }

        /// <summary>The same for the lens's position, in units a second squared (<c>DropCinematicPathTests</c>' measure).</summary>
        public static (float acceleration, float time) WorstLensAcceleration(List<Frame> frames, float dt, float skipSeconds = 0.25f)
        {
            float worst = 0f, when = 0f;
            for (int i = 1; i + 1 < frames.Count; i++)
            {
                if (frames[i].Time < skipSeconds) continue;

                float acceleration = (frames[i + 1].Lens - 2f * frames[i].Lens + frames[i - 1].Lens).Length() / (dt * dt);
                if (acceleration > worst) { worst = acceleration; when = frames[i].Time; }
            }

            return (worst, when);
        }

        public static Vector3 Direction(Frame frame) => Vector3.Normalize(frame.Target - frame.Lens);

        //The live balls, as the game hands them: every one above the kill plane (it culls those under it)
        private static int Feed(DropFocus focus, List<PhysicsBall> falling, float alpha)
        {
            focus.BeginFrame();
            int live = 0;

            foreach (PhysicsBall ball in falling)
            {
                ball.InterpolatedPose(alpha, out System.Numerics.Vector3 drawn, out _);
                Vector3 position = drawn.ToXna();
                if (position.Y < KILL_PLANE_Y) continue;

                focus.Add(ball.BallReference.Handle.Value, position);
                live++;
            }

            return live;
        }

        private static int Live(List<PhysicsBall> falling)
        {
            int live = 0;
            foreach (PhysicsBall ball in falling)
                if (ball.BallReference.Pose.Position.Y >= KILL_PLANE_Y) live++;

            return live;
        }

        //Leaves only a connected run of the level's balls, walked from a cell the seed picks, the way one release takes a group
        private static void KeepOnlyAGroup(BallsMap map, int groupSize, Random random)
        {
            StaticBall[,,] cells = map.GetStaticBallsArray();
            XZLevel size = map.GetStaticBallsArraySize();

            List<XZLevel> occupied = new();
            for (int x = 0; x < size.X; x++)
                for (int z = 0; z < size.Z; z++)
                    for (int l = 0; l < size.Level; l++)
                        if (cells[x, z, l] != null) occupied.Add(new XZLevel(x, z, l));

            HashSet<XZLevel> keep = new();
            Queue<XZLevel> queue = new();
            XZLevel first = occupied[random.Next(occupied.Count)];
            queue.Enqueue(first);
            keep.Add(first);

            while (queue.Count > 0 && keep.Count < groupSize)
            {
                foreach (XZLevel next in BallsMap.GetNeighboringCells(queue.Dequeue(), size))
                {
                    if (keep.Count >= groupSize) break;
                    if (cells[next.X, next.Z, next.Level] == null || !keep.Add(next)) continue;
                    queue.Enqueue(next);
                }
            }

            foreach (XZLevel cell in occupied)
                if (!keep.Contains(cell)) map.RemoveBallAt((byte)cell.X, (byte)cell.Z, (byte)cell.Level);
        }
    }
}
