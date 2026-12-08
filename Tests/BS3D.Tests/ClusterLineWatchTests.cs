using Prazsky.BS3D.Levels;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The death line as a rule over time (#239, #710, #1334): a crossing has to be HELD for the rescue window before the
    /// level is lost, however deep, and a frame back above the line starts the count again. These are the promises the
    /// player's last-chance window rests on, stated without a window - and in seconds, so the same crossing is the same
    /// window at 30 Hz and at 240.
    /// </summary>
    public class ClusterLineWatchTests
    {
        //Under the line but inside the swing allowance, and further under than any swing goes
        private const float SHALLOW = ClusterHang.DEATH_Y - 0.5f * ClusterHang.SWING_ALLOWANCE;
        private const float DEEP = ClusterHang.DEATH_Y - 2f * ClusterHang.SWING_ALLOWANCE;

        private static float HeldFor(float seconds, float framesPerSecond, out ClusterLineVerdict verdict, float at = SHALLOW)
        {
            ClusterLineWatch watch = default;
            float dt = 1f / framesPerSecond;
            verdict = ClusterLineVerdict.Alive;
            float t = 0f;

            while (t < seconds - 1e-4f && verdict == ClusterLineVerdict.Alive)
            {
                verdict = watch.Update(at, dt);
                t += dt;
            }

            return t;
        }

        [Fact]
        public void AboveTheLineIsAlwaysAliveAndCountsNothing()
        {
            ClusterLineWatch watch = default;

            Assert.Equal(ClusterLineVerdict.Alive, watch.Update(ClusterHang.DEATH_Y + 1f, 5f));
            Assert.Equal(0f, watch.BelowLineSeconds);
        }

        [Theory]
        [InlineData(30f)]
        [InlineData(60f)]
        [InlineData(240f)]
        public void ACrossingHeldShorterThanTheWindowIsForgiven(float framesPerSecond)
        {
            //Two and three quarter seconds, shallow and deep: the owner's three seconds to rescue it (#1334)
            HeldFor(2.75f, framesPerSecond, out ClusterLineVerdict shallow);
            HeldFor(2.75f, framesPerSecond, out ClusterLineVerdict deep, DEEP);

            Assert.Equal(ClusterLineVerdict.Alive, shallow);
            Assert.Equal(ClusterLineVerdict.Alive, deep);
        }

        [Theory]
        [InlineData(30f)]
        [InlineData(60f)]
        [InlineData(240f)]
        public void ACrossingHeldForTheWholeWindowIsLostWithinAFrame(float framesPerSecond)
        {
            foreach (float at in new[] { SHALLOW, DEEP })
            {
                float held = HeldFor(ClusterHang.BELOW_LINE_GRACE + 1f, framesPerSecond, out ClusterLineVerdict verdict, at);

                Assert.Equal(ClusterLineVerdict.HeldTooLong, verdict);
                Assert.InRange(held, ClusterHang.BELOW_LINE_GRACE - 1e-3f, ClusterHang.BELOW_LINE_GRACE + 2f / framesPerSecond);
            }
        }

        [Fact]
        public void AFrameBackAboveTheLineStartsTheCountAgain()
        {
            ClusterLineWatch watch = default;

            //Nearly the whole grace under the line, one frame back up, then the grace again from nothing
            Assert.Equal(ClusterLineVerdict.Alive, watch.Update(SHALLOW, ClusterHang.BELOW_LINE_GRACE - 0.05f));
            Assert.Equal(ClusterLineVerdict.Alive, watch.Update(ClusterHang.DEATH_Y + 0.1f, 1f / 60f));
            Assert.Equal(0f, watch.BelowLineSeconds);
            Assert.Equal(ClusterLineVerdict.Alive, watch.Update(SHALLOW, ClusterHang.BELOW_LINE_GRACE - 0.05f));
        }

        [Fact]
        public void TheCutIsHeardWhileTheWindowRunsAndTheGunLocksWhenItIsSpent()
        {
            ClusterLineWatch watch = default;

            watch.Update(DEEP, 1f / 60f);
            Assert.True(watch.Cutting);
            Assert.False(watch.WindowSpent);

            watch.Update(DEEP, ClusterHang.BELOW_LINE_GRACE);
            Assert.True(watch.WindowSpent);

            //Saved: back above the line, nothing cuts and nothing is locked
            watch.Update(ClusterHang.DEATH_Y + 0.1f, 1f / 60f);
            Assert.False(watch.Cutting);
            Assert.False(watch.WindowSpent);
        }

        [Fact]
        public void TheWindowIsTheOwnersThreeSecondsAndLongerThanAnySwing()
        {
            //Chest, #239: 35 swings, the longest 0.76 s; the owner's three seconds to rescue it, #1334
            Assert.True(ClusterHang.BELOW_LINE_GRACE > 0.76f);
            Assert.Equal(3f, ClusterHang.BELOW_LINE_GRACE);
        }
    }
}
