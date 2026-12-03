using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using Prazsky.BS3D.Physics;
using Xunit;
using NVector3 = System.Numerics.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// A shot whose landing was refused is marked bounced (#696): it is turned by every contact again and no longer swept,
    /// and the mark must not outlive the shot, because Bepu recycles a body handle and the next shot must not inherit it. Beside
    /// it, what a shot does not touch at all, and where a ball is drawn between two steps.
    /// </summary>
    public class BouncedShotTests
    {
        private sealed class Silent : IContactEventHandler
        {
        }

        [Fact]
        public void TheMarkIsReadableAndGoesWhenTheShotStopsListening()
        {
            using PhysicsWorld world = new();

            BodyReference shot = world.AddShotBall(NVector3.Zero, NVector3.Zero, new Silent());
            CollidableReference reference = shot.CollidableReference;

            Assert.False(world.Events.IsBounced(reference));

            world.Events.MarkBounced(shot.Handle);
            Assert.True(world.Events.IsBounced(reference));

            world.Events.Unregister(reference);
            Assert.False(world.Events.IsBounced(reference));
        }

        [Fact]
        public void ARetiredShotLeavesNoMarkForTheBodyThatGetsItsHandle()
        {
            using PhysicsWorld world = new();

            BodyReference first = world.AddShotBall(NVector3.Zero, NVector3.Zero, new Silent());
            BodyHandle handle = first.Handle;
            world.Events.MarkBounced(handle);
            world.RetireBall(first);

            //Bepu hands the freed handle to the next body added
            BodyReference second = world.AddShotBall(new NVector3(5f, 0f, 0f), NVector3.Zero, new Silent());
            Assert.Equal(handle, second.Handle);
            Assert.False(world.Events.IsBounced(second.CollidableReference));
        }

        /// <summary>
        /// The leak the review of #696 found: a shot that touched the stone has stopped listening but stays in the handler's
        /// list for the rest of the step, and a refusal of a structure contact queued behind the stone's marked it bounced. The
        /// mark must go with the body all the same (<c>RetireBall</c> clears it), or the next shot to be handed the handle is
        /// born bounced and never swept.
        /// </summary>
        [Fact]
        public void AMarkOnAShotThatHadAlreadyStoppedListeningIsClearedWithItsBody()
        {
            using PhysicsWorld world = new();

            BodyReference first = world.AddShotBall(NVector3.Zero, NVector3.Zero, new Silent());
            BodyHandle handle = first.Handle;

            world.Events.Unregister(first.CollidableReference);
            world.Events.MarkBounced(handle);
            world.RetireBall(first);

            BodyReference second = world.AddShotBall(new NVector3(5f, 0f, 0f), NVector3.Zero, new Silent());
            Assert.Equal(handle, second.Handle);
            Assert.False(world.Events.IsBounced(second.CollidableReference));
        }

        /// <summary>
        /// A shot passes through a ball that a match let go and that is still falling through the line of fire (#410): the
        /// ghost does not see it, and a shot that met it bounced off after a landing had been shown. The same ball not let go
        /// stops it, so what is measured is the rule and not a miss.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void AShotFliesThroughABallThatWasLetGo(bool letGo)
        {
            using PhysicsWorld world = new();
            NVector3 speed = new(60f, 0f, 0f);

            BodyReference inTheWay = world.AddShotBall(new NVector3(4f, 0f, 0f), NVector3.Zero, new Silent());
            world.Events.Unregister(inTheWay.CollidableReference);
            if (letGo) world.Events.MarkLoose(inTheWay.Handle);

            BodyReference shot = world.AddShotBall(NVector3.Zero, speed, new Silent());
            for (int i = 0; i < 24; i++) world.Step(HungLevel.TIMESTEP, () => { });

            if (letGo)
            {
                Assert.Equal(speed.X, shot.Velocity.Linear.X, 2);
                Assert.Equal(0f, inTheWay.Velocity.Linear.X, 2);
            }
            else
                Assert.True(inTheWay.Velocity.Linear.X > 1f, "the shot never met the ball, so flying through it says nothing");
        }

        /// <summary>
        /// A ball is drawn between its last two steps (#293) and, once it is placed rather than moved, on its body alone: drawn
        /// from where it stood before, a landed shot was seen dragged into its cell (#265).
        /// </summary>
        [Fact]
        public void ABallIsDrawnBetweenItsStepsUntilItIsPlaced()
        {
            using PhysicsWorld world = new();
            PhysicsBall ball = new() { BallReference = world.AddShotBall(NVector3.Zero, NVector3.Zero, new Silent()) };

            ball.BallReference.Pose.Position = new NVector3(1f, 0f, 0f);
            Assert.Equal(1f, DrawnX(ball, 0.5f));

            ball.SnapshotPose();
            ball.BallReference.Pose.Position = new NVector3(3f, 0f, 0f);
            Assert.Equal(1f, DrawnX(ball, 0f), 4);
            Assert.Equal(1.5f, DrawnX(ball, 0.25f), 4);
            Assert.Equal(3f, DrawnX(ball, 1f));

            ball.ResetPoseHistory();
            Assert.Equal(3f, DrawnX(ball, 0.25f));
        }

        private static float DrawnX(PhysicsBall ball, float alpha)
        {
            ball.InterpolatedPose(alpha, out NVector3 position, out _);
            return position.X;
        }
    }
}
