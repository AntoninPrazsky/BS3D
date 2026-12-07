using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Tools;
using System;
using Xunit;
using NVector3 = System.Numerics.Vector3;
using XVector3 = Microsoft.Xna.Framework.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// A shot's arrival (#1007, <see cref="BallArrival"/>): the landed ball squashes into the cluster, rebounds and settles,
    /// and the balls round its cell give. What is held: the curves start where they say (squashed at the strike, the give
    /// from rest), swing once the other way, have no step a frame could catch and are exactly nothing from
    /// <see cref="BallArrival.SECONDS"/> on; the drawn ball keeps its volume; a give struck again carries on from where it
    /// was drawn; and a real landing arms the shot squashing into the balls it joined and every one of them giving away from
    /// its cell, while a handler with no arrival arms nothing.
    /// </summary>
    public class BallArrivalTests
    {
        private const float STEP = 1e-3f;

        [Fact]
        public void The_squash_starts_deepest_rebounds_once_and_ends_at_nothing()
        {
            Assert.Equal(-BallArrival.SQUASH_DEPTH, BallArrival.Squash(0f, 1f), 5);
            Assert.Equal(-1.5f * BallArrival.SQUASH_DEPTH, BallArrival.Squash(0f, 1.5f), 5);

            float rebound = 0f, previous = BallArrival.Squash(0f, 1f);
            for (float age = STEP; age < BallArrival.SECONDS + 0.1f; age += STEP)
            {
                float squash = BallArrival.Squash(age, 1f);
                Assert.True(squash >= -BallArrival.SQUASH_DEPTH - 1e-5f, $"deeper than the strike at {age:F3} s");
                Assert.True(MathF.Abs(squash - previous) < 0.01f, $"the squash steps by {squash - previous:F4} at {age:F3} s");
                rebound = MathF.Max(rebound, squash);
                previous = squash;
            }

            //The rebound is there, longer than round, and less than the strike
            Assert.InRange(rebound, 0.25f * BallArrival.SQUASH_DEPTH, BallArrival.SQUASH_DEPTH);

            Assert.Equal(0f, BallArrival.Squash(BallArrival.SECONDS, 1f));
            Assert.Equal(0f, BallArrival.Recoil(BallArrival.SECONDS, 1f));
            Assert.Equal(0f, BallArrival.Give(BallArrival.SECONDS));
            Assert.True(MathF.Abs(BallArrival.Squash(BallArrival.SECONDS - STEP, 1f)) < 1e-4f, "the squash is cut off at its end");
        }

        [Fact]
        public void The_give_and_the_recoil_start_from_rest_and_reach_their_figures()
        {
            Assert.Equal(0f, BallArrival.Give(0f));
            Assert.Equal(0f, BallArrival.Recoil(0f, 1f));

            float give = 0f, recoil = 0f, previousGive = 0f;
            for (float age = STEP; age < BallArrival.SECONDS; age += STEP)
            {
                float g = BallArrival.Give(age);
                Assert.True(MathF.Abs(g - previousGive) < 0.05f, $"the give steps by {g - previousGive:F4} at {age:F3} s");
                previousGive = g;
                give = MathF.Max(give, g);
                recoil = MathF.Max(recoil, BallArrival.Recoil(age, 1f));
            }

            //The give's shape peaks at 1, so GIVE is the most a neighbour moves; the recoil stays under its figure
            Assert.Equal(1f, give, 2);
            Assert.InRange(recoil, 0.3f * BallArrival.RECOIL, BallArrival.RECOIL);
        }

        [Fact]
        public void A_squashed_ball_keeps_its_volume()
        {
            foreach (float along in new[] { 0.55f, 0.7f, 1f, 1.1f, 1.3f })
            {
                float across = BallDrawFrame.AcrossFor(along);
                Assert.Equal(1f, along * across * across, 4);
            }
        }

        [Fact]
        public void A_give_struck_again_carries_on_from_where_it_was_drawn()
        {
            PhysicsBall ball = new();
            ball.StartGive(new NVector3(0.1f, 0f, 0f));
            ball.GiveAge = 0.05f;
            NVector3 before = ball.DrawnGive();
            Assert.True(before.X > 0.05f, "the first give is not under way");

            ball.StartGive(new NVector3(0f, 0.1f, 0f));
            Assert.Equal(before, ball.DrawnGive());

            //And the carried part dies away under the new give rather than standing
            ball.GiveAge = BallArrival.SECONDS * 0.9f;
            Assert.True(ball.DrawnGive().X < 0.01f * before.X + 1e-4f, $"the carry is still {ball.DrawnGive().X:F4} near the end");
        }

        [Theory]
        [InlineData(1f)]
        [InlineData(0f)]
        public void A_landing_arms_the_squash_into_the_cluster_and_the_give_round_its_cell(float scale)
        {
            using ShotRig rig = new("One.json", workerThreads: 1);
            rig.Handler.ArrivalScale = scale;

            //The lowest ball of the cluster, shot from below and in front as the player shoots, in a colour no level uses so
            //the landing completes nothing and the ball stays
            PhysicsBall lowest = null;
            foreach (PhysicsBall ball in rig.Hung.Balls)
                if (ball != null && (lowest == null || ball.ArrayPosition.Level < lowest.ArrayPosition.Level)) lowest = ball;
            Assert.NotNull(lowest);

            XVector3 centre = lowest.BallReference.Pose.Position.ToXna();
            rig.Fire(new XVector3(centre.X, centre.Y - 12f, centre.Z + 14f), centre, 0f);

            Assert.True(rig.LastLanding is BallLanding, "the shot at the cluster's foot did not land");
            XZLevel cell = rig.LastLanding.Value.Cell;
            PhysicsBall shot = rig.Hung.Balls[cell.X, cell.Z, cell.Level];
            Assert.NotNull(shot);
            NVector3 rest = shot.BallReference.Pose.Position;

            Span<XZLevel> neighbours = stackalloc XZLevel[BallsMap.MAX_NEIGHBORS];
            int count = BallsMap.FillNeighboringCells(cell, XZLevel.FromArray(rig.Hung.Balls), neighbours);
            int giving = 0, still = 0;
            NVector3 towards = NVector3.Zero;

            for (int i = 0; i < count; i++)
            {
                PhysicsBall ball = rig.Hung.Balls[neighbours[i].X, neighbours[i].Z, neighbours[i].Level];
                if (ball == null) continue;

                NVector3 away = NVector3.Normalize(ball.BallReference.Pose.Position - rest);
                towards += away;

                if (ball.GiveAge == 0f)
                {
                    giving++;
                    //Away from the cell, and never more than the head-on figure
                    Assert.True(NVector3.Dot(NVector3.Normalize(ball.GiveOffset), away) > 0.99f, "a neighbour gives the wrong way");
                    Assert.True(ball.GiveOffset.Length() <= BallArrival.GIVE * scale + 1e-5f);
                    Assert.True(ball.GiveOffset.Length() >= BallArrival.GIVE * BallArrival.GIVE_BESIDE * scale - 1e-5f);
                }
                else still++;
            }

            Assert.True(giving + still > 0, "the shot joined no ball");

            if (scale > 0f)
            {
                Assert.Equal(0, still);
                Assert.Equal(0f, shot.ArrivalAge);
                Assert.Equal(1f, shot.ArrivalAxis.Length(), 4);

                //Into the balls it joined: up their way, not along a flight that came at them from the front
                Assert.True(NVector3.Dot(shot.ArrivalAxis, NVector3.Normalize(towards)) > 0.8f,
                    $"the squash points {shot.ArrivalAxis}, the balls it joined lie {NVector3.Normalize(towards)}");
            }
            else
            {
                //The check seen to fire: with no arrival nothing is armed, so the counts above are the arrival's own doing
                Assert.Equal(0, giving);
                Assert.True(shot.ArrivalAge < 0f);
            }
        }
    }
}
