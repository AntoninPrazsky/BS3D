using BS3D.Effects;
using Microsoft.Xna.Framework;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The sparks the net throws off the cluster it cuts (#1354, the owner: "they should come out of the places where the
    /// individual balls of the cluster pass through the red line, and show whenever that cutting happens"). Held without a
    /// frame: nothing without a ball in the net, a steady rate from each ball in it that the frame rate does not change, a cap
    /// a wide sheet of cluster cannot pass, every spark born at its ball's cut and thrown away from the ball, and a world held
    /// still holds them.
    /// </summary>
    public class LineSparkFieldTests
    {
        private const float NET_Y = -8f;

        private static Vector3[] Sheet(int count)
        {
            Vector3[] balls = new Vector3[count];
            for (int i = 0; i < count; i++) balls[i] = new Vector3(i % 7 - 3f, NET_Y + 0.2f * MathF.Sin(i), i / 7 - 3f);
            return balls;
        }

        //The sparks burning after the given world seconds of frames at the given rate
        private static int LiveAfter(float seconds, float hertz, Vector3[] crossings)
        {
            LineSparkField field = new();
            for (float t = 0f; t < seconds; t += 1f / hertz) field.Update(1f / hertz, crossings, NET_Y);
            return field.Live;
        }

        [Fact]
        public void Nothing_in_the_net_throws_nothing()
        {
            Assert.Equal(0, LiveAfter(2f, 60f, Array.Empty<Vector3>()));
        }

        [Fact]
        public void Each_ball_in_the_net_spits_at_the_rate_whatever_the_frame_rate()
        {
            //Steady state: as many burning as the rate times the life
            float expected = LineSparkField.RATE * LineSparkField.LIFETIME;
            foreach (float hertz in new[] { 30f, 60f, 144f, 240f })
                Assert.InRange(LiveAfter(2f, hertz, Sheet(1)), expected * 0.8f, expected * 1.2f);

            //And two balls, twice
            Assert.InRange(LiveAfter(2f, 60f, Sheet(2)), 2f * expected * 0.8f, 2f * expected * 1.2f);
        }

        [Fact]
        public void A_wide_sheet_in_the_net_is_held_at_the_cap()
        {
            float capped = LineSparkField.MAX_RATE * LineSparkField.LIFETIME;
            int live = LiveAfter(2f, 60f, Sheet(LineSparkField.MAX_CROSSINGS));

            Assert.InRange(live, capped * 0.8f, capped * 1.2f);
            Assert.True(capped < LineSparkField.POOL, "the pool is smaller than the cap burns");

            //The range above can tell a capped field from one that is not: uncapped, the sheet would burn more than the pool holds,
            //and a full pool is past the range's top (the cap taken out was seen to fail it when this was written, #1354)
            Assert.True(LineSparkField.MAX_CROSSINGS * LineSparkField.RATE * LineSparkField.LIFETIME > LineSparkField.POOL);
            Assert.True(LineSparkField.POOL > capped * 1.2f, "a full pool is inside the range the cap is held to");
        }

        [Fact]
        public void Every_spark_is_born_at_its_balls_cut_and_flies_away_from_the_ball()
        {
            Vector3 ball = new(2f, NET_Y + 0.3f, 1f);
            float cut = MathF.Sqrt(0.5f * 0.5f - 0.3f * 0.3f);
            LineSparkField field = new();
            int seen = 0;

            for (int frame = 0; frame < 120; frame++)
            {
                //A sixtieth of the world: a spark goes at most SPEED_MAX of it from where it was born
                field.Update(1f / 60f, new[] { ball }, NET_Y);
                foreach (LineSparkField.Spark spark in field.Sparks)
                {
                    if (spark.Age >= LineSparkField.LIFETIME || spark.Age > 1f / 60f) continue;
                    seen++;

                    Vector2 fromBall = new(spark.Position.X - ball.X, spark.Position.Z - ball.Z);
                    Assert.True(fromBall.Length() >= cut - 0.01f, $"a spark {fromBall.Length():F3} from the ball's axis, inside its cut of {cut:F3}");
                    Assert.True(MathF.Abs(spark.Position.Y - NET_Y) < 0.5f, $"a spark born at y {spark.Position.Y:F2}, off the net");
                    Assert.True(Vector2.Dot(fromBall, new Vector2(spark.Velocity.X, spark.Velocity.Z)) > 0f, "a spark thrown back through its ball");
                }
            }

            Assert.True(seen > 20, $"only {seen} newborn sparks were looked at");
        }

        [Fact]
        public void A_ball_out_of_the_net_lets_its_sparks_burn_out_and_a_held_world_holds_them()
        {
            LineSparkField field = new();
            for (int i = 0; i < 60; i++) field.Update(1f / 60f, Sheet(3), NET_Y);
            int live = field.Live;
            Assert.True(live > 0);

            //Held still (#1358): the session does not call it, and a frame of no world seconds changes nothing
            Vector3 first = FirstLive(field);
            field.Update(0f, Sheet(3), NET_Y);
            Assert.Equal(live, field.Live);
            Assert.Equal(first, FirstLive(field));

            //Cut free: nothing more is thrown, and what flies burns out inside a life
            for (float t = 0f; t <= LineSparkField.LIFETIME + 0.05f; t += 1f / 60f) field.Update(1f / 60f, ReadOnlySpan<Vector3>.Empty, NET_Y);
            Assert.Equal(0, field.Live);
            Assert.False(field.Active);
        }

        private static Vector3 FirstLive(LineSparkField field)
        {
            foreach (LineSparkField.Spark spark in field.Sparks)
                if (spark.Age < LineSparkField.LIFETIME) return spark.Position;
            return Vector3.Zero;
        }
    }
}
