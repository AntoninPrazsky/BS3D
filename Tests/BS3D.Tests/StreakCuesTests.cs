using BS3D.Screens;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Scoring;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// #845: when the game tells the player about the streak (<see cref="StreakCues"/>, compiled in from the Game). A break
    /// is told above ×1 and never once the level is decided or its last shot spent (the issue: never over the result); it
    /// scales with what was lost; and the Prism chip points at the cure only where a rainbow ball is one: a dead round in
    /// the bore and another colour with somewhere to score (#1273).
    /// </summary>
    public class StreakCuesTests
    {
        [Theory]
        [InlineData(3, false, false, true)]
        [InlineData(5, false, false, true)]
        [InlineData(1, false, false, false)]      //no streak, nothing lost
        [InlineData(5, true, false, false)]       //the level is decided: never over the result
        [InlineData(5, false, true, false)]       //the last shot is spent: the loss is the level's ending, not the streak
        [InlineData(3, true, true, false)]
        public void A_break_is_told_only_while_the_level_goes_on(int lost, bool levelDecided, bool outOfShots, bool told)
        {
            Assert.Equal(told, StreakCues.BreakIsTold(lost, levelDecided, outOfShots));
        }

        [Fact]
        public void A_lost_cap_is_more_severe_than_a_lost_three_and_both_are_in_range()
        {
            Assert.Equal(1f, StreakCues.Severity(ScoreKeeper.MaxMultiplier));
            Assert.Equal(0f, StreakCues.Severity(1));
            Assert.True(StreakCues.Severity(5) > StreakCues.Severity(3));
            Assert.InRange(StreakCues.Severity(3), 0.01f, 0.99f);
            Assert.Equal(1f, StreakCues.Severity(99));
        }

        /// <summary>
        /// #875: the caption over the aim point stands a few hundred milliseconds - long enough to read three words, short
        /// enough never to stand over the next aim - and a bigger loss stands longer and larger, but never as large as the
        /// smallest award zooms: the news must not be louder than a reward.
        /// </summary>
        [Fact]
        public void The_lost_caption_is_a_few_hundred_milliseconds_and_grows_with_the_loss()
        {
            for (int lost = 2; lost <= ScoreKeeper.MaxMultiplier; lost++)
            {
                Assert.InRange(StreakCues.LostCaptionSeconds(lost), 0.4f, 1.0f);
                Assert.True(StreakCues.LostCaptionSize(lost) < AwardZoom.PEAK_SMALL, $"x{lost} is louder than a bare match's award");
            }

            Assert.True(StreakCues.LostCaptionSeconds(ScoreKeeper.MaxMultiplier) > StreakCues.LostCaptionSeconds(2));
            Assert.True(StreakCues.LostCaptionSize(ScoreKeeper.MaxMultiplier) > StreakCues.LostCaptionSize(2));

            //Its fade is part of that time, not on top of it, and shorter than the whole
            Assert.True(StreakCues.LOST_CAPTION_FADE_SECONDS < StreakCues.LostCaptionSeconds(2));
        }

        /// <summary>
        /// #875: the words arrive with the sound, not after it. The sound's first note starts <c>LEAD_SECONDS</c> after the
        /// call that starts both, so the caption is in full on its very first frame (a fade in would put it behind the sound
        /// it explains) and only fades over its last <c>LOST_CAPTION_FADE_SECONDS</c>, to nothing at its end.
        /// </summary>
        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(5)]
        public void The_lost_caption_is_in_full_from_its_first_frame_and_fades_only_at_its_end(int lost)
        {
            float length = StreakCues.LostCaptionSeconds(lost);

            Assert.Equal(1f, StreakCues.LostCaptionPresence(0f, length));
            Assert.Equal(1f, StreakCues.LostCaptionPresence(length - StreakCues.LOST_CAPTION_FADE_SECONDS, length));
            Assert.Equal(0f, StreakCues.LostCaptionPresence(length, length));

            //Never rising again once it has begun to fade
            float last = 1f;
            for (float age = 0f; age <= length; age += length / 200f)
            {
                float presence = StreakCues.LostCaptionPresence(age, length);
                Assert.InRange(presence, 0f, 1f);
                Assert.True(presence <= last + 1e-6f, $"the caption brightens again at {age:F3} s");
                last = presence;
            }

            //And a newer award cutting it short (PlayHud.AddAward: length = age + fade) leaves it exactly as bright as it was
            Assert.Equal(1f, StreakCues.LostCaptionPresence(0.3f, 0.3f + StreakCues.LOST_CAPTION_FADE_SECONDS));
        }

        /// <summary>
        /// #875: its bottom edge stands above where the crosshair reaches at its most swollen (full strain at the throb's peak),
        /// so the words are never over the aim point or its bars; the crosshair's own figure, so a retuned mark cannot walk into them.
        /// </summary>
        [Fact]
        public void The_lost_caption_stands_clear_of_the_crosshair_at_its_most_swollen()
        {
            float reach = Prazsky.Core.Render.Crosshair.FULL_STRAIN_REACH;

            Assert.True(StreakCues.LOST_CAPTION_CLEARANCE >= reach + StreakCues.LOST_CAPTION_GAP,
                $"{StreakCues.LOST_CAPTION_CLEARANCE} design units above the middle leaves under {StreakCues.LOST_CAPTION_GAP} units to the crosshair's {reach}");
        }

        /// <summary>
        /// #875, the cross-review of 2026-10-17: the clearance above held in <b>pixels</b>, which is what the eye sees, at the
        /// window heights the game runs at, against the crosshair's own scale (<c>Crosshair.PixelsPerUnit</c>, the viewport's height
        /// over 2160, which is what <c>Crosshair.Draw</c> multiplies its bars by). The design-unit test above says it of the units; this
        /// says it of the placement the HUD makes, and holds the gap to a visible one at each height.
        /// </summary>
        [Theory]
        [InlineData(900)]
        [InlineData(1080)]
        [InlineData(1600)]
        [InlineData(2160)]
        public void The_lost_caption_clears_the_crosshairs_full_strain_in_pixels_at_every_window_height(int height)
        {
            float perUnit = Prazsky.Core.Render.Crosshair.PixelsPerUnit(height);
            float reach = Prazsky.Core.Render.Crosshair.FULL_STRAIN_REACH * perUnit;
            float clearance = StreakCues.ClearancePixels(height);

            Assert.Equal(height / 2160f, perUnit, 1e-6f);
            Assert.True(clearance >= reach + StreakCues.LOST_CAPTION_GAP * perUnit - 1e-3f,
                $"at {height} px the caption's bottom edge is {clearance:F1} px above the middle, the crosshair reaches {reach:F1} px, gap wanted {StreakCues.LOST_CAPTION_GAP * perUnit:F1} px");
        }

        /// <summary>
        /// #875: every placement that must clear the crosshair - the lost streak's words, the completion bonus, (#925) the
        /// "fire" chip, which stands the same clearance below the middle, and (#1292) the warning at the last three shots - takes its clearance from <c>StreakCues.ClearancePixels</c>,
        /// the crosshair's own scale, and none from the HUD's <c>Scaled</c>. The two scales are the same in a window wider than about 1.2:1 and differ below it: the HUD's follows the layout height
        /// (<c>MenuLayoutHeight</c>, shrunk with the width of a narrow window), the crosshair's follows the viewport's height alone, so in a
        /// 1200x1600 window <c>Scaled(170)</c> is 78 px against the mark's 98 and the words stood over the crosshair. Read as source,
        /// because <c>PlayHud</c> needs a device (as <see cref="MusicDecodeHeadroomTests"/> reads the voices').
        /// </summary>
        [Fact]
        public void Every_placement_that_clears_the_crosshair_uses_its_scale_and_not_the_huds()
        {
            string code = Regex.Replace(File.ReadAllText(Path.Combine(
                Path.GetDirectoryName(Shipped.LevelsDirectory)!, "Screens", "PlayHud.cs")), @"//[^\r\n]*", string.Empty);

            Assert.DoesNotContain("Scaled(StreakCues.LOST_CAPTION_CLEARANCE)", code);
            Assert.Equal(4, Regex.Matches(code, Regex.Escape("StreakCues.ClearancePixels(viewport.Height)")).Count);
        }

        [Fact]
        public void The_lost_caption_says_the_streak_is_lost_in_words()
        {
            Assert.Equal("STREAK LOST", StreakCues.LostCaption);
        }

        [Fact]
        public void Only_an_ordinary_round_needs_a_match()
        {
            Assert.True(StreakCues.NeedsAMatch(BallKind.Normal));
            Assert.False(StreakCues.NeedsAMatch(BallKind.Wildcard));
            Assert.False(StreakCues.NeedsAMatch(BallKind.Cutter));
        }

        /// <summary>
        /// The whole truth table: one row flashes, every other is dark. A Prism to spend, a dead bore, and another colour
        /// with somewhere to score, which is what a rainbow ball would become (<see cref="StreakCues.PrismIsTheCure"/>).
        /// </summary>
        [Theory]
        [InlineData(true, false, true, true)]      //the rule: a Prism to spend, a dead bore, a live colour to become
        [InlineData(false, false, true, false)]    //no Prism that would act (spent, a special round loaded, mid-takeover, level decided)
        [InlineData(true, true, true, false)]      //the bore can score: fire it
        [InlineData(true, false, false, false)]    //no other colour has anywhere either: a rainbow ball is no cure
        [InlineData(true, true, false, false)]
        [InlineData(false, true, true, false)]
        public void The_prism_flashes_only_when_it_is_the_cure(bool prismCanAct, bool boreCanScore, bool anotherColourCanScore,
            bool flashes)
        {
            Assert.Equal(flashes, StreakCues.PrismIsTheCure(prismCanAct, boreCanScore, anotherColourCanScore));
        }

        /// <summary>The flashing chip names the streak only while one runs; with none it names the dead round.</summary>
        [Theory]
        [InlineData(0, false)]
        [InlineData(1, false)]
        [InlineData(2, true)]
        [InlineData(5, true)]
        public void The_hint_names_the_streak_only_while_one_runs(int streak, bool names)
        {
            Assert.Equal(names, StreakCues.PrismHintNamesTheStreak(streak));
        }
    }
}
