using BepuPhysics;
using BepuPhysics.Constraints;
using Prazsky.BS3D.Physics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The spring a level starts with (<see cref="ClusterStartSwing"/>, #617) borrows the sockets to the glass for two seconds:
    /// they go soft, they come back exactly the builder's own, and no other socket is ever touched - not even one that has
    /// taken the handle of a socket the player cut meanwhile (#690's review).
    /// </summary>
    public class ClusterStartSwingTests
    {
        private static readonly Action NO_CONTACT_WORK = () => { };

        private static HungLevel Hang()
        {
            HungLevel hung = HungLevel.FromLevelFile(Shipped.Level("Kiln.json"), workerThreads: 1);
            hung.World.BeginStartSwing(hung.Balls);
            return hung;
        }

        private static List<(PhysicsBall Ball, ConstraintHandle Socket)> GlassSockets(HungLevel hung)
        {
            int top = hung.Balls.GetLength(2) - 1;
            List<ConstraintHandle> stored = new();
            List<(PhysicsBall, ConstraintHandle)> sockets = new();
            foreach (PhysicsBall ball in hung.Balls)
            {
                if (ball == null || ball.ArrayPosition.Level != top) continue;
                stored.Clear();
                ball.HandlesTop.CollectStored(stored);
                sockets.AddRange(stored.Select(socket => (ball, socket)));
            }

            Assert.NotEmpty(sockets);
            return sockets;
        }

        private static SpringSettings SpringOf(Simulation simulation, ConstraintHandle socket)
        {
            simulation.Solver.GetDescription(socket, out BallSocket description);
            return description.SpringSettings;
        }

        private static void AssertSpring(SpringSettings expected, SpringSettings actual, string what)
        {
            Assert.True(MathF.Abs(expected.Frequency - actual.Frequency) < 1e-3f && MathF.Abs(expected.DampingRatio - actual.DampingRatio) < 1e-3f,
                $"{what}: {actual.Frequency:F3} Hz at {actual.DampingRatio:F3}, not {expected.Frequency:F3} Hz at {expected.DampingRatio:F3}");
        }

        [Fact]
        public void The_glass_holds_soft_and_then_as_it_was_built()
        {
            using HungLevel hung = Hang();
            List<(PhysicsBall Ball, ConstraintHandle Socket)> glass = GlassSockets(hung);
            ClusterStartSwing swing = hung.World.StartSwing;
            Assert.Equal(glass.Count, swing.SocketCount);

            //Soft enough to be seen: well under the builder's spring, and ringing instead of stopping dead
            SpringSettings soft = new(swing.SoftFrequency, ClusterStartSwing.DAMPING_RATIO);
            Assert.True(soft.Frequency < BallsConstraintsBuilder.SPRING_SETTINGS.Frequency * 0.5f, $"{soft.Frequency:F1} Hz is no swing");
            hung.Run(ClusterStartSwing.HOLD_SECONDS * 0.5f);
            foreach ((_, ConstraintHandle socket) in glass) AssertSpring(soft, SpringOf(hung.World.Simulation, socket), "while it holds soft");

            hung.Run(ClusterStartSwing.HOLD_SECONDS * 0.5f + ClusterStartSwing.EASE_SECONDS + 2f * HungLevel.TIMESTEP);
            Assert.Null(hung.World.StartSwing);
            foreach ((_, ConstraintHandle socket) in glass)
                AssertSpring(BallsConstraintsBuilder.SPRING_SETTINGS, SpringOf(hung.World.Simulation, socket), "handed back");
        }

        /// <summary>
        /// Bepu gives a freed handle to the next constraint made. So a ball cut from the glass in the first two seconds leaves
        /// its socket's handle to the next landing's joint, whose spring is its own - whether the ball that was cut still falls
        /// or has been taken out of the world.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_joint_that_took_a_cut_sockets_handle_keeps_its_own_spring(bool cutBallIsGone)
        {
            using HungLevel hung = Hang();
            Simulation simulation = hung.World.Simulation;
            hung.World.Step(HungLevel.TIMESTEP, NO_CONTACT_WORK);

            (PhysicsBall cut, ConstraintHandle freed) = GlassSockets(hung)[0];
            PhysicsBall[] others = hung.Balls.Cast<PhysicsBall>().Where(ball => ball != null && ball != cut).Take(2).ToArray();

            if (cutBallIsGone) simulation.Bodies.Remove(cut.BallReference.Handle);
            else simulation.Solver.Remove(freed);

            //A joint where the two balls stand, so it pulls at nothing; as many as it takes for one to be given the handle
            SpringSettings own = new(9f, 0.7f);
            Vector3 apart = others[1].BallReference.Pose.Position - others[0].BallReference.Pose.Position;
            List<ConstraintHandle> joints = new();
            while (joints.Count < 64 && !joints.Contains(freed))
                joints.Add(simulation.Solver.Add(others[0].BallReference.Handle, others[1].BallReference.Handle, new BallSocket
                {
                    LocalOffsetA = Vector3.Transform(apart, Quaternion.Conjugate(others[0].BallReference.Pose.Orientation)),
                    LocalOffsetB = Vector3.Zero,
                    SpringSettings = own,
                }));
            Assert.Contains(freed, joints);

            for (float t = 0f; t < ClusterStartSwing.HOLD_SECONDS + ClusterStartSwing.EASE_SECONDS + 0.1f; t += HungLevel.TIMESTEP)
            {
                hung.World.Step(HungLevel.TIMESTEP, NO_CONTACT_WORK);
                foreach (ConstraintHandle joint in joints) AssertSpring(own, SpringOf(simulation, joint), $"joint {joint.Value} of the {joints.Count}");
            }

            Assert.Null(hung.World.StartSwing);
        }
    }
}
