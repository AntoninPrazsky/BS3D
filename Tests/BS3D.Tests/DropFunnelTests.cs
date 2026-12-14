using Prazsky.Core.Render;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// #1367: the drop camera shook now and then while it followed the balls into the funnel, worst where the funnel shows
    /// from below. Flown against real drops (<see cref="DropFunnelFlight"/>: a shipped level's balls over the real funnel, the
    /// real <c>DropFocus</c> and <c>DropCinematic</c> fed as the game feeds them), the view's worst jerk came on that leg, under
    /// the island, as the balls neared the kill plane: the funnel's share of the subject drops there in a few tenths of a second
    /// and, fed raw into the look-at, tore the look off the drain's axis in one frame (35 rad/s^2 in the Neon City). The share
    /// the look-at reads is eased since (<c>DropCinematic.LOOK_SHARE_TAU</c>), and the leg is held to a bound here. Seen to fire
    /// on the cinematic as it stood: these flights' worst was 35.5 there, 8.1 after.
    /// </summary>
    public class DropFunnelTests
    {
        private const float DT = 1f / 75f;

        /// <summary>The most the view may accelerate on the leg under the funnel's foot, in radians a second squared.</summary>
        private const float MAX_VIEW_ACCELERATION_BELOW = 15f;

        /// <summary>Under the drain's foot (ArenaIsland.FUNNEL_BOTTOM_Y, -27.5) and a ball's width more: the balls out of the
        /// hole, falling to the kill plane, seen from under the island.</summary>
        private const float BELOW_FUNNEL_Y = -29f;

        /// <summary>The flights flown: three levels, two group sizes, six seeds.</summary>
        private const int FLIGHTS = 3 * 2 * 6;

        [Fact]
        public void The_view_does_not_jerk_while_the_balls_fall_out_of_the_funnel()
        {
            float worst = 0f;
            string where = "";
            int flightsMeasured = 0;
            string unmeasured = "";

            foreach (string level in new[] { "Pennant", "Helix", "Ziggurat" })
                foreach (int group in new[] { 3, 8 })
                    for (int seed = 1; seed <= 6; seed++)
                    {
                        List<DropFunnelFlight.Frame> frames = DropFunnelFlight.Fly(level, SceneKind.NeonCity, seed, group, DT);
                        int measured = 0;

                        for (int i = 1; i + 1 < frames.Count; i++)
                        {
                            if (frames[i].Subject.Y > BELOW_FUNNEL_Y) continue;
                            measured++;

                            float acceleration = (DropFunnelFlight.Direction(frames[i + 1]) - 2f * DropFunnelFlight.Direction(frames[i])
                                + DropFunnelFlight.Direction(frames[i - 1])).Length() / (DT * DT);

                            if (acceleration > worst)
                            {
                                worst = acceleration;
                                where = $"{level} {group} balls seed {seed} t={frames[i].Time:F2}";
                            }
                        }

                        if (measured > 0) flightsMeasured++;
                        else unmeasured += $" {level}/{group}/{seed}";
                    }

            //Not every flight's subject comes under the funnel's foot (27 of the 36 did when this was written), and one that
            //does not measures nothing, so the bound above is only evidence while most of them still do
            Assert.True(flightsMeasured >= FLIGHTS * 2 / 3,
                $"only {flightsMeasured} of {FLIGHTS} flights came under y {BELOW_FUNNEL_Y}, so the bound measured too little; not:{unmeasured}");

            Assert.True(worst < MAX_VIEW_ACCELERATION_BELOW,
                $"the view accelerates {worst:F1} rad/s^2 under the funnel ({where}), over {MAX_VIEW_ACCELERATION_BELOW}");
        }
    }
}
