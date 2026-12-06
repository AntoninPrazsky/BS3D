using BS3D.Screens;
using Microsoft.Xna.Framework;
using System;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The result page's new best, held as numbers the tests can read: it strikes with a bounce that overshoots well past its size and
    /// comes to rest at it (#926); it is a gold badge, light at the top and deep at the foot, with a sheen that crosses it now and then; its
    /// sparkles burst off its rim and then glint on it, rising and falling smoothly, for as long as the page is up (#1307). Whether it is a
    /// good celebration is the owner's eye; what a test can refuse is a bounce that does not bounce, a badge that is not gold, a sheen that
    /// never rests and a glint that blinks.
    /// </summary>
    public class NewBestCelebrationTests
    {
        private readonly ITestOutputHelper _output;

        public NewBestCelebrationTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void It_is_not_there_before_it_strikes_and_starts_small()
        {
            Assert.Equal(0f, NewBestCelebration.Scale(-0.1f));
            Assert.Equal(0f, NewBestCelebration.Alpha(-0.1f));
            Assert.Equal(0f, NewBestCelebration.Alpha(0f));
            Assert.Equal(NewBestCelebration.BIRTH_FROM, NewBestCelebration.Scale(0f), 3);
            Assert.Equal(1f, NewBestCelebration.Alpha(NewBestCelebration.FADE_IN));
        }

        /// <summary>
        /// The bounce: it grows past its size by well over a fifth, comes back under it, and rests at it - and the first peak is quick, so
        /// the badge is struck and not eased in.
        /// </summary>
        [Fact]
        public void It_overshoots_and_rings_and_comes_to_rest_at_its_size()
        {
            float peak = 0f, peakAt = 0f, trough = float.MaxValue;
            bool pastPeak = false;

            for (float age = 0f; age <= 3f; age += 1f / 240f)
            {
                float scale = NewBestCelebration.Scale(age);
                Assert.True(float.IsFinite(scale) && scale > 0f, $"scale {scale} at {age:F3} s");

                if (scale > peak)
                {
                    peak = scale;
                    peakAt = age;
                }
                else if (!pastPeak && scale < peak - 0.05f) pastPeak = true;

                if (pastPeak) trough = MathF.Min(trough, scale);
            }

            _output.WriteLine($"first peak {peak:F2}x at {peakAt:F2} s, then down to {trough:F2}x");

            Assert.InRange(peak, 1.25f, 1.6f);
            Assert.InRange(peakAt, 0.1f, 0.35f);
            Assert.True(trough < 1f, "it never comes back under its size, so it does not bounce");
            Assert.InRange(NewBestCelebration.Scale(1.5f), 0.99f, 1.01f);
            Assert.InRange(NewBestCelebration.Scale(30f), 0.999f, 1.001f);
        }

        [Fact]
        public void The_bounce_has_no_jump_in_it()
        {
            float previous = NewBestCelebration.Scale(0f);

            //A 240 Hz step: nothing moves further than a tenth of the badge's size between two frames
            for (float age = 1f / 240f; age <= 2f; age += 1f / 240f)
            {
                float scale = NewBestCelebration.Scale(age);
                Assert.True(MathF.Abs(scale - previous) < 0.1f, $"jumps {previous:F2} to {scale:F2} at {age:F3} s");
                previous = scale;
            }
        }

        /// <summary>It strikes after the last earned star has begun to seat, and before that star is fully done with its own travel plus a beat.</summary>
        [Fact]
        public void It_strikes_just_after_the_last_star_seats()
        {
            float arrival = NewBestCelebration.Arrival(1.65f, 0.34f);

            Assert.True(arrival > 1.65f + 0.34f * 0.5f, $"strikes at {arrival:F2} s, before the star has seated");
            Assert.True(arrival < 1.65f + 0.34f + 0.25f, $"strikes at {arrival:F2} s, a long wait after the star");
        }

        //A colour's hue in turns (0 red, a sixth yellow) and its lightness as the eye weighs it
        private static float Hue(Vector3 c)
        {
            float max = MathF.Max(c.X, MathF.Max(c.Y, c.Z)), min = MathF.Min(c.X, MathF.Min(c.Y, c.Z));
            if (max - min < 1e-4f) return 0f;
            float h = max == c.X ? (c.Y - c.Z) / (max - min) : max == c.Y ? 2f + (c.Z - c.X) / (max - min) : 4f + (c.X - c.Y) / (max - min);
            return (h / 6f + 1f) % 1f;
        }

        private static float Luma(Vector3 c) => 0.2126f * c.X + 0.7152f * c.Y + 0.0722f * c.Z;

        /// <summary>
        /// #1307: the badge is gold, all the way down it: every row a warm yellow-orange between 30 and 50 degrees of hue, from a light top
        /// to a deep foot, so it reads as polished metal and not as a flat sticker.
        /// </summary>
        [Fact]
        public void The_badge_is_gold_from_a_light_top_to_a_deep_foot()
        {
            for (float down = 0f; down <= 1f; down += 0.01f)
            {
                Vector3 gold = NewBestCelebration.Gold(down);
                Assert.InRange(gold.X, 0f, 1f);
                Assert.InRange(gold.Y, 0f, 1f);
                Assert.InRange(gold.Z, 0f, 1f);
                Assert.InRange(Hue(gold) * 360f, 30f, 50f);
            }

            float top = Luma(NewBestCelebration.Gold(0f)), middle = Luma(NewBestCelebration.Gold(0.5f)), foot = Luma(NewBestCelebration.Gold(1f));
            _output.WriteLine($"lightness top {top:F2}, middle {middle:F2}, foot {foot:F2}");
            Assert.True(top > middle && middle > foot + 0.15f, "the gold does not darken down the badge");
        }

        /// <summary>The bright line on the metal is where the top edge turns, not in the middle of the word.</summary>
        [Fact]
        public void The_rim_light_is_where_the_top_edge_turns()
        {
            float brightestAt = 0f, brightest = 0f;
            for (float down = 0f; down <= 1f; down += 0.005f)
            {
                float luma = Luma(NewBestCelebration.Gold(down));
                if (luma > brightest) (brightest, brightestAt) = (luma, down);
            }

            Assert.InRange(brightestAt, 0.08f, 0.22f);
        }

        /// <summary>
        /// The sheen crosses the whole badge, entering off its left end and leaving off its right, and then leaves it alone until its period
        /// comes round: a calm "now and then", not a constant shimmer.
        /// </summary>
        [Fact]
        public void The_sheen_crosses_the_badge_and_then_rests()
        {
            for (float across = 0f; across <= 1f; across += 0.05f)
            {
                float most = 0f;
                for (float t = 0f; t <= NewBestCelebration.SHEEN_SWEEP; t += 0.005f)
                    most = MathF.Max(most, NewBestCelebration.Sheen(across, t));
                Assert.True(most > NewBestCelebration.SHEEN_STRENGTH * 0.95f, $"the sheen never reaches {across:F2} of the badge");
            }

            //It enters and leaves off the ends, so it does not pop on or off over the metal
            Assert.True(NewBestCelebration.Sheen(0f, 0f) < 0.05f * NewBestCelebration.SHEEN_STRENGTH);
            Assert.True(NewBestCelebration.Sheen(1f, NewBestCelebration.SHEEN_SWEEP) < 0.05f * NewBestCelebration.SHEEN_STRENGTH);

            for (float t = NewBestCelebration.SHEEN_SWEEP + 0.01f; t < NewBestCelebration.SHEEN_PERIOD; t += 0.1f)
                for (float across = 0f; across <= 1f; across += 0.1f)
                    Assert.Equal(0f, NewBestCelebration.Sheen(across, t));

            Assert.InRange(NewBestCelebration.SHEEN_PERIOD, 3f, 8f);
        }

        /// <summary>
        /// #1307: the old glints blinked, on and off in 0.6 s with a hard rise. A glint now rises and falls without a jump: between two frames at
        /// 60 Hz its brightness and its size move by a few hundredths at most, and it stays where it lit up for its whole life.
        /// </summary>
        [Fact]
        public void A_glint_rises_and_falls_without_a_jump()
        {
            const float FRAME = 1f / 60f;
            float steepest = 0f;

            for (int i = 0; i < NewBestCelebration.GLINT_COUNT; i++)
            {
                NewBestCelebration.Sparkle previous = NewBestCelebration.Glint(i, NewBestCelebration.GLINT_FROM, ASPECT);
                for (float age = NewBestCelebration.GLINT_FROM + FRAME; age < 40f; age += FRAME)
                {
                    NewBestCelebration.Sparkle glint = NewBestCelebration.Glint(i, age, ASPECT);
                    float step = MathF.Abs(glint.Strength - previous.Strength);
                    steepest = MathF.Max(steepest, step);
                    Assert.True(step < 0.05f, $"glint {i} jumps by {step:F3} at {age:F2} s");

                    if (glint.Strength > 0.01f && previous.Strength > 0.01f)
                    {
                        Assert.Equal(previous.X, glint.X, 4);
                        Assert.Equal(previous.Y, glint.Y, 4);
                        Assert.True(MathF.Abs(glint.Size - previous.Size) < 0.05f);
                    }

                    previous = glint;
                }
            }

            _output.WriteLine($"the steepest step between two frames is {steepest:F3}");
            Assert.True(NewBestCelebration.GLINT_LIFE >= 1.2f, "a glint shorter than this reads as a blink");
        }

        /// <summary>#1307: a glint catches the light on the badge's upper rim, its outline, not anywhere over the word, and it is large.</summary>
        [Fact]
        public void A_glint_is_on_the_upper_rim_and_large()
        {
            float straight = ASPECT - 1f;
            for (float age = 1.5f; age <= 40f; age += 0.05f)
                for (int i = 0; i < NewBestCelebration.GLINT_COUNT; i++)
                {
                    NewBestCelebration.Sparkle glint = NewBestCelebration.Glint(i, age, ASPECT);
                    if (glint.Strength <= 0.01f) continue;

                    //On the outline: half a height from the straight middle line, and on its upper half
                    float dx = glint.X - Math.Clamp(glint.X, -straight * 0.5f, straight * 0.5f);
                    Assert.Equal(0.5f, MathF.Sqrt(dx * dx + glint.Y * glint.Y), 3);
                    Assert.True(glint.Y <= 1e-3f, $"a glint at {glint.Y:F2} is on the lower rim");
                    Assert.True(glint.Size >= 0.8f, $"a glint of {glint.Size:F2} heights is a speck");
                }
        }

        private const float ASPECT = 3.6f;

        [Fact]
        public void The_burst_is_there_after_it_strikes_and_gone_before_the_glints_need_the_room()
        {
            int mostAlive = 0;
            for (float age = 0f; age <= NewBestCelebration.BURST_END + 0.5f; age += 0.02f)
            {
                int alive = 0;
                for (int i = 0; i < NewBestCelebration.BURST_COUNT; i++)
                {
                    NewBestCelebration.Sparkle sparkle = NewBestCelebration.Burst(i, age, ASPECT);

                    Assert.True(float.IsFinite(sparkle.X) && float.IsFinite(sparkle.Y) && float.IsFinite(sparkle.Spin));
                    Assert.InRange(sparkle.Strength, 0f, 1f);
                    Assert.InRange(sparkle.Size, 0f, 1.6f);

                    if (sparkle.Strength > 0.01f) alive++;
                    if (age >= NewBestCelebration.BURST_END) Assert.Equal(0f, sparkle.Strength);
                }

                mostAlive = Math.Max(mostAlive, alive);
            }

            _output.WriteLine($"{mostAlive} of {NewBestCelebration.BURST_COUNT} burst sparkles at once, at the most");
            Assert.True(mostAlive >= NewBestCelebration.BURST_COUNT / 2, $"only {mostAlive} sparkles are ever there at once");
        }

        /// <summary>It is a burst: the sparkles leave the badge's rim outward, so a sparkle ends further from its middle than it began.</summary>
        [Fact]
        public void The_burst_flies_outward()
        {
            int outward = 0, seen = 0;

            for (int i = 0; i < NewBestCelebration.BURST_COUNT; i++)
            {
                NewBestCelebration.Sparkle first = default, last = default;
                bool any = false;

                for (float age = 0f; age <= NewBestCelebration.BURST_END; age += 0.01f)
                {
                    NewBestCelebration.Sparkle sparkle = NewBestCelebration.Burst(i, age, ASPECT);
                    if (sparkle.Strength <= 0.01f) continue;

                    if (!any) first = sparkle;
                    last = sparkle;
                    any = true;
                }

                if (!any) continue;

                seen++;
                if (Math.Abs(last.X) > Math.Abs(first.X) || Math.Abs(last.Y) > Math.Abs(first.Y)) outward++;
            }

            _output.WriteLine($"{outward} of {seen} sparkles end further out");
            Assert.Equal(NewBestCelebration.BURST_COUNT, seen);
            Assert.True(outward >= seen * 0.9f, $"only {outward} of {seen} sparkles fly outward");
        }

        /// <summary>The burst is a function of its index and the clock: the same call gives the same sparkle, and different ones differ.</summary>
        [Fact]
        public void A_sparkle_is_a_function_of_its_index_and_the_clock()
        {
            Assert.Equal(NewBestCelebration.Burst(3, 0.5f, ASPECT), NewBestCelebration.Burst(3, 0.5f, ASPECT));
            Assert.Equal(NewBestCelebration.Glint(2, 4.2f, ASPECT), NewBestCelebration.Glint(2, 4.2f, ASPECT));
            Assert.NotEqual(NewBestCelebration.Burst(3, 0.5f, ASPECT), NewBestCelebration.Burst(4, 0.5f, ASPECT));
        }

        /// <summary>After the burst the badge keeps glinting for as long as the page is up: some glint is on at nearly every moment, and a couple at once on average.</summary>
        [Fact]
        public void Glints_keep_catching_the_light_after_the_burst()
        {
            Assert.Equal(0f, NewBestCelebration.Glint(0, NewBestCelebration.GLINT_FROM - 0.1f, ASPECT).Strength);

            int moments = 0, empty = 0, total = 0;
            for (float age = 1.5f; age <= 60f; age += 0.05f)
            {
                int alive = 0;
                for (int i = 0; i < NewBestCelebration.GLINT_COUNT; i++)
                {
                    NewBestCelebration.Sparkle glint = NewBestCelebration.Glint(i, age, ASPECT);
                    Assert.InRange(glint.Strength, 0f, 1f);
                    if (glint.Strength > 0.01f)
                    {
                        alive++;
                        Assert.InRange(MathF.Abs(glint.X), 0f, ASPECT * 0.5f);
                        Assert.InRange(MathF.Abs(glint.Y), 0f, 0.5f);
                    }
                }

                moments++;
                total += alive;
                if (alive == 0) empty++;
            }

            float average = total / (float)moments;
            _output.WriteLine($"{average:F1} glints at a time on average, none at {empty} of {moments} moments");
            Assert.True(average >= 1.5f, $"only {average:F1} glints at a time");
            Assert.True(empty < moments * 0.1f, $"the badge is bare at {empty} of {moments} moments");
        }

        [Fact]
        public void The_hash_is_in_the_unit_interval_and_spread()
        {
            float sum = 0f;
            for (uint seed = 0; seed < 4000; seed++)
            {
                float unit = NewBestCelebration.Unit(seed);
                Assert.InRange(unit, 0f, 0.99999994f);
                sum += unit;
            }

            Assert.InRange(sum / 4000f, 0.45f, 0.55f);
        }
    }
}
