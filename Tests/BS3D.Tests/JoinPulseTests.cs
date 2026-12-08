using BS3D.Screens;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The join preview's pulse (#1014, the owner's note of 2026-12-08): the balls the round would join pulse from their
    /// own colour up to the lit one and back, and are never lit at once. Held: 0 at the moment a ball is lit whenever that
    /// is, never above the crest, back at the ball's own colour once a pulse, the crest on the ghost's hold at a whole
    /// ball, and no step between two frames bigger than the curve's own slope allows.
    /// </summary>
    public class JoinPulseTests
    {
        private const float PEAK = 0.14f;
        private const float PERIOD = 1f / JoinPulse.HZ;

        //From a clock at zero and from ten minutes into a session, where a float's seconds are coarser
        private static readonly float[] Starts = { 0f, 600f };

        [Fact]
        public void ABallIsDarkAtTheMomentItIsLit()
        {
            //Lit at every point of a pulse, the crest included: the moment it joins, it is its own colour
            foreach (float start in Starts)
                for (float t = start; t < start + PERIOD; t += 0.01f)
                    Assert.Equal(0f, JoinPulse.Glow(PEAK, t, t));
        }

        [Fact]
        public void PulsesFromItsOwnColourToTheCrestAndBack()
        {
            foreach (float start in Starts)
            {
                //Lit well before, so only the pulse is left: its lowest is the ball's own colour, its highest the crest
                float litAt = start - 2f * JoinPulse.ONSET_SECONDS;
                float lowest = float.MaxValue, highest = float.MinValue;
                for (float t = start; t < start + 3f * PERIOD; t += 1e-3f)
                {
                    float glow = JoinPulse.Glow(PEAK, t, litAt);
                    Assert.InRange(glow, 0f, PEAK);
                    lowest = MathF.Min(lowest, glow);
                    highest = MathF.Max(highest, glow);
                }

                Assert.True(lowest < PEAK * 0.001f, $"from {start} s it only came down to {lowest}");
                Assert.True(highest > PEAK * 0.999f, $"from {start} s it only rose to {highest}");
            }
        }

        [Fact]
        public void TheCrestFallsOnTheGhostsHold()
        {
            //Every crest, forty of them, lands while the ghost is a whole ball
            for (int k = 0; k < 40; k++)
            {
                float crest = JoinPulse.CREST_SECONDS + k * PERIOD;
                Assert.True(JoinPulse.Pulse(crest) > 0.999f, $"crest {k} at {crest} s is {JoinPulse.Pulse(crest)}");
                Assert.True(GhostBeat.Scale(crest) > 0.999f, $"crest {k} at {crest} s: the ghost is {GhostBeat.Scale(crest)}");
            }
        }

        [Fact]
        public void NeverStepsFasterThanTheCurveAllows()
        {
            //The steepest the pulse can climb (pi·HZ a second) plus the steepest the onset can (a smoothstep's 1.5 over its
            //length): a ball lit at the crest rises no faster than that, so even at 24 frames a second it comes in over frames
            //rather than in one
            float slope = PEAK * (MathF.PI * JoinPulse.HZ + 1.5f / JoinPulse.ONSET_SECONDS);
            const float FRAME = 1f / 24f;

            foreach (float start in Starts)
                for (float litAt = start; litAt < start + PERIOD; litAt += 0.05f)
                {
                    float previous = JoinPulse.Glow(PEAK, litAt, litAt);
                    for (float t = litAt + FRAME; t < litAt + 2f * PERIOD; t += FRAME)
                    {
                        float glow = JoinPulse.Glow(PEAK, t, litAt);
                        Assert.True(MathF.Abs(glow - previous) <= slope * FRAME * 1.01f,
                            $"lit at {litAt} s, at {t} s it stepped by {glow - previous}");
                        previous = glow;
                    }
                }
        }

        [Fact]
        public void ABallLitAtTheCrestNeverFlashesToIt()
        {
            //The case the owner saw: the ghost lands on a group while the pulse is at its crest. A frame later at 24 a second
            //the group is under a fifth of the crest, where without the onset it would have been at the crest itself
            for (int k = 0; k < 10; k++)
            {
                float crest = JoinPulse.CREST_SECONDS + k * PERIOD;
                Assert.True(JoinPulse.Glow(PEAK, crest + 1f / 24f, crest) < PEAK * 0.2f);
            }
        }
    }
}
