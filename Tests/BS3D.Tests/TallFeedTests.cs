using BS3D.Screens;
using Prazsky.BS3D.Levels;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// A tall level's feed (#1276, which reverses #843): <see cref="CeilingDescent.Feed"/> queues the descents that bring
    /// the column's underside <b>back to where the level hung it</b>: every whole step of the climb, none twice, none
    /// while the underside has not climbed, and never one that would take it lower than it opened. The steps a pour has
    /// already queued are counted in <see cref="CeilingDescent.QueuedTargetY"/>, which the deal measures the gun's reach
    /// from.
    /// </summary>
    public class TallFeedTests
    {
        private const float STEP = CeilingDescent.CEILING_DESCENT_PER_STEP;
        private const float LEVEL = 1f / 1.41421356f;

        private static CeilingDescent Hanging(byte floorLevel = 0)
        {
            CeilingDescent glass = new();
            glass.Reset(ClusterHang.DEATH_Y + 30f, floorLevel);
            return glass;
        }

        [Fact]
        public void AFeedBringsTheUndersideBackToWhereTheLevelHungIt()
        {
            CeilingDescent glass = Hanging();

            //Ten levels cleared (7.07 units) owe eleven whole steps: the owner's "much more" than the two that brought
            //the underside's own storey into reach under #843
            Assert.Equal(11, glass.Feed(lowest: 10, out float risen));
            Assert.Equal(10 * LEVEL, risen, 3);
            Assert.Equal(glass.RestY - 11 * STEP, glass.QueuedTargetY, 4);
        }

        [Theory]
        [InlineData(6, 6)]
        [InlineData(6, 5)]
        [InlineData(0, 0)]
        public void AnUndersideThatHasNotClimbedIsNotFed(byte hung, byte lowest)
        {
            CeilingDescent glass = Hanging(hung);

            Assert.Equal(0, glass.Feed(lowest, out float risen));
            Assert.Equal(0f, risen);
            Assert.Equal(glass.RestY, glass.QueuedTargetY);
        }

        [Fact]
        public void TheSameClimbIsFedOnce()
        {
            CeilingDescent glass = Hanging();

            Assert.Equal(11, glass.Feed(lowest: 10, out _));
            Assert.Equal(0, glass.Feed(lowest: 10, out float risen));

            //The climb is still told, for whoever asks how far the column has come
            Assert.Equal(10 * LEVEL, risen, 3);
        }

        [Fact]
        public void AClimbThatGoesOnIsFedTheRest()
        {
            CeilingDescent glass = Hanging();

            Assert.Equal(11, glass.Feed(lowest: 10, out _));

            //The next band goes: twenty levels up (14.1 units) owe 23 in all, 12 after the eleven already asked
            Assert.Equal(12, glass.Feed(lowest: 20, out _));
            Assert.Equal(glass.RestY - 23 * STEP, glass.QueuedTargetY, 4);
        }

        [Fact]
        public void AFeedNeverTakesTheUndersideBelowWhereTheLevelHungItNorLeavesItAStepAbove()
        {
            //Every climb a field can hold, from a level hung six over its floor: the underside ends at or above its
            //opening height and less than one step over it
            for (byte lowest = 7; lowest < 60; lowest++)
            {
                CeilingDescent glass = Hanging(floorLevel: 6);
                int steps = glass.Feed(lowest, out float risen);

                float above = risen - steps * STEP;
                Assert.True(above >= -1e-4f, $"lowest {lowest}: fed {steps} steps, {-above:F3} under where the level hung it");
                Assert.True(above < STEP, $"lowest {lowest}: fed {steps} steps and left the underside {above:F3} above");
            }
        }

        [Fact]
        public void TheStepsAlreadyQueuedAreWhereTheReachIsMeasuredFrom()
        {
            CeilingDescent glass = Hanging();

            Assert.Equal(3, glass.Feed(lowest: 3, out _));

            //Nothing has come down yet, and the hang the deal measures from already counts all three
            Assert.Equal(glass.RestY, glass.TargetY);
            Assert.Equal(glass.RestY - 3 * STEP, glass.QueuedTargetY, 4);

            //A release comes down, in the feed's colour: the queue and the target trade its steps, the queued hang stays
            Assert.True(glass.Update(1f, false, false, out bool feeding, out _) && feeding);
            Assert.Equal(glass.RestY - CeilingDescent.FEED_STEPS_A_RELEASE * STEP, glass.TargetY, 4);
            Assert.Equal(glass.RestY - 3 * STEP, glass.QueuedTargetY, 4);
        }

        /// <summary>
        /// A pour comes down faster than the pressure does (the owner, having played the Tower: "it could come down a
        /// little faster, at times I waited for the ceiling"): a release takes <see cref="CeilingDescent.FEED_STEPS_A_RELEASE"/>
        /// feed steps at once and slides them in the time one step takes, an odd one comes last by itself, the glass ends
        /// exactly where single steps would have left it, and a pressure step is still one step at its own speed.
        /// </summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(7)]
        [InlineData(14)]
        public void APourComesDownSeveralStepsARelease(int steps)
        {
            const float frame = 1f / 120f;

            CeilingDescent glass = new();
            glass.Reset(ClusterHang.DEATH_Y + 30f, feedFloorLevel: 0);

            //The storeys whose climb owes exactly that many steps
            byte lowest = 1;
            while ((int)(lowest * LEVEL / STEP) < steps) lowest++;
            Assert.Equal(steps, glass.Feed(lowest, out _));

            int releases = 0;
            float seconds = 0f, longestSlide = 0f, slide = 0f;
            float before = glass.Y;
            for (int i = 0; i < 100_000 && glass.Moving; i++)
            {
                if (glass.Update(frame, levelDecided: false, takeoverEngaged: false, out bool feeding, out _))
                {
                    Assert.True(feeding);
                    releases++;
                }

                bool moved = glass.Slide(frame);
                slide = moved ? slide + frame : 0f;
                longestSlide = MathF.Max(longestSlide, slide);
                seconds += frame;

                //Never faster than the feed's own speed
                Assert.True(before - glass.Y <= CeilingDescent.FEED_STEPS_A_RELEASE * 1.5f * frame + 1e-4f);
                before = glass.Y;
            }

            Assert.Equal((steps + CeilingDescent.FEED_STEPS_A_RELEASE - 1) / CeilingDescent.FEED_STEPS_A_RELEASE, releases);
            Assert.Equal(glass.RestY - steps * STEP, glass.Y, 3);

            //Half the releases of a pour taken a step at a time, a hold apart: under 0.6 of its time for a long one
            float single = steps * 0.45f + CeilingDescent.SLIDE_SECONDS;
            if (steps >= 7) Assert.True(seconds < single * 0.6f, $"{steps} steps took {seconds:F2} s, a step at a time {single:F2} s");
        }

        [Fact]
        public void APressureStepIsStillOneStepAtItsOwnSpeed()
        {
            const float frame = 1f / 120f;

            CeilingDescent glass = new();
            glass.Reset(ClusterHang.DEATH_Y + 30f, feedFloorLevel: 0);
            glass.QueuePressureStep();

            float seconds = 0f;
            bool began = false;
            for (int i = 0; i < 10_000 && glass.Moving; i++)
            {
                if (glass.Update(frame, false, false, out bool feeding, out _))
                {
                    Assert.False(feeding);
                    began = true;
                }

                if (glass.Slide(frame)) seconds += frame;
            }

            Assert.True(began);
            Assert.Equal(glass.RestY - STEP, glass.Y, 3);
            Assert.Equal(CeilingDescent.SLIDE_SECONDS, seconds, 1);
        }

        [Fact]
        public void TheQueuedHangNeverPassesTheDeathLine()
        {
            CeilingDescent glass = new();
            glass.Reset(ClusterHang.DEATH_Y + 1f, feedFloorLevel: 0);

            Assert.Equal(23, glass.Feed(lowest: 20, out _));
            Assert.Equal(ClusterHang.DEATH_Y, glass.QueuedTargetY);
        }
    }
}
