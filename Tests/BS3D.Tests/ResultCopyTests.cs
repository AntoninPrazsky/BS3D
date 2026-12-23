using BS3D.Screens;
using Prazsky.BS3D.Scoring;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What the result page says (#806): every string <c>LevelResult</c> hands it, on every ending, is held to the
    /// typesetting rules (<c>CopyRules</c>), and the unlock note — prose set through <c>SpaceWrap</c> in a plate cut to the
    /// menu column — never parts a price from its star or "Level" from its number. Before #806 the note had plain spaces
    /// there, and set at a narrow measure it broke "unlocks at 196" from "★" (seen in the tie test below).
    /// </summary>
    public class ResultCopyTests
    {
        private static LevelResult Result(bool cleared = true, int stars = 2, bool campaign = false, bool block = false,
            bool hasNext = true, bool nextUnlocked = true, bool beyondReach = false, bool canSkip = false, bool budget = true,
            string frontier = "Pinwheel", int unusedBalls = 7, int ballPrice = 120, int? par = 40, float seconds = 34f,
            int timeBonus = 6900, int score = 2430, bool offTheBoards = false) =>
            new(cleared: cleared, failureText: cleared ? null : LevelResult.LOST_AT_THE_NET, stars: cleared ? stars : 0,
                newBest: cleared, levelBalls: 120, levelName: "Star", levelNumber: 13,
                hasNextLevel: hasNext, nextLevelUnlocked: nextUnlocked, nextLevelMinStars: 196, totalStars: 194,
                nextLevelBeyondReach: beyondReach, frontierLevelNumber: 5, frontierLevelName: frontier,
                canSkip: canSkip, nextLevelName: "Elephant", campaignComplete: campaign,
                blockComplete: block, blockName: "The Coil", blockNumber: 2, blockCount: 7,
                score: score, matchedBalls: 96, orphanedBalls: 24, streakBonus: 640,
                hadBudget: budget, unusedShotsAwarded: unusedBalls, completionBonusAwarded: unusedBalls * ballPrice,
                unusedShotValue: ballPrice, parSeconds: par, seconds: seconds, timeBonusAwarded: timeBonus, offTheBoards: offTheBoards);

        private static IEnumerable<LevelResult> Endings()
        {
            foreach (int stars in new[] { 1, 2, 3, 4 })
                yield return Result(stars: stars);

            yield return Result(cleared: false, canSkip: true);
            yield return Result(cleared: false, canSkip: false);
            yield return Result(campaign: true);
            yield return Result(block: true);
            yield return Result(nextUnlocked: false);
            yield return Result(nextUnlocked: false, beyondReach: true);
            yield return Result(nextUnlocked: false, beyondReach: true, frontier: null);
            yield return Result(hasNext: false);
            yield return Result(budget: false);
            yield return Result(par: null, timeBonus: 0);
            yield return Result(stars: 3, score: 9260);

            //A level of the Extras' unfinished chapters (#1387), on no board: its level line says so
            yield return Result(offTheBoards: true);
            yield return Result(offTheBoards: true, hasNext: false);
            yield return Result(offTheBoards: true, cleared: false);
        }

        private static IEnumerable<string> Strings(LevelResult r)
        {
            yield return r.Heading;
            yield return r.MilestoneLine;
            yield return r.LevelLine;
            yield return r.FailureText;
            yield return r.BareScoreLine;
            yield return r.NextStarNote;
            yield return r.MatchedDetail;
            yield return r.OrphanedDetail;
            yield return r.UnusedDetail;
            yield return r.TimeDetail;
            yield return r.NextLevelLabel;
            yield return r.SkipLabel;
            yield return r.UnlockNote;
            yield return LevelResult.NEW_BEST;
            yield return LevelResult.SKIP_NOTE;
        }

        [Fact]
        public void Every_string_the_page_shows_is_set_by_the_rules()
        {
            int checkedStrings = 0;

            foreach (LevelResult ending in Endings())
                foreach (string text in Strings(ending))
                {
                    //The note's own line break is a break, not a character
                    foreach (string line in text.Split('\n'))
                        Assert.Null(CopyRules.Fault(line) is { } fault ? $"'{line}': {fault}" : null);
                    checkedStrings++;
                }

            Assert.True(checkedStrings > 100, $"only {checkedStrings} strings were checked");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_unlock_note_keeps_a_price_with_its_star_and_a_level_with_its_number(bool beyondReach)
        {
            string note = Result(nextUnlocked: false, beyondReach: beyondReach).UnlockNote;

            //Every measure from the narrowest the words allow to one wider than the note: no line ends on "at 196" or on
            //"Level", and none starts with the star or the number
            for (int width = 6; width <= 40; width++)
                foreach (string line in SpaceWrap.Wrap(note, width, l => l.Length).Split('\n'))
                {
                    Assert.False(line.StartsWith('★'), $"'{line}' starts with the star at a measure of {width}");
                    Assert.False(line.EndsWith("Level"), $"'{line}' ends on 'Level' at a measure of {width}");
                    Assert.False(line.StartsWith("5 "), $"'{line}' starts with the level's number at a measure of {width}");
                }
        }

        /// <summary>The player reads "chapter" (#1356, docs/glossary.md); "block" is the set's and the code's word.</summary>
        [Fact]
        public void A_finished_chapter_is_called_a_chapter() =>
            Assert.Equal("Chapter 2 of 7 complete", Result(block: true).MilestoneLine);

        [Fact]
        public void The_breakdown_details_are_count_times_worth() =>
            Assert.Equal(new[] { "96 × 10", "24 × 20", "7 × 120", "—" },
                new[] { Result().MatchedDetail, Result().OrphanedDetail, Result().UnusedDetail, Result(budget: false).UnusedDetail });

        /// <summary>
        /// The unused row's detail multiplies out to the figure beside it. It once read the flat
        /// <c>ScoreKeeper.UnusedShotPoints</c> (50) while the bonus was paid at the level's own price of a ball, so a
        /// 30-shot level cleared with 29 spare showed "29 × 50" over 1 624.
        /// </summary>
        [Theory]
        [InlineData(30, 40, 29)]
        [InlineData(10, 400, 7)]
        [InlineData(12, 24, 0)]
        public void The_unused_detail_multiplies_out_to_the_bonus_paid(int budget, int levelBalls, int spare)
        {
            ScoreKeeper keeper = new(shotBudget: budget, ceilingStep: null, levelBalls: levelBalls);
            for (int i = 0; i < budget - spare; i++) keeper.Shot();
            keeper.AwardCompletionBonus();

            LevelResult result = Result(unusedBalls: keeper.UnusedShotsAwarded, ballPrice: keeper.UnusedShotValue);

            Assert.Equal(spare, keeper.UnusedShotsAwarded);
            Assert.Equal($"{spare} × {keeper.UnusedShotValue}", result.UnusedDetail);
            Assert.Equal(keeper.CompletionBonusAwarded, result.UnusedShotsAwarded * result.UnusedShotValue);
            Assert.Equal(keeper.CompletionBonusAwarded, result.CompletionBonusAwarded);
            Assert.NotEqual(ScoreKeeper.UnusedShotPoints, keeper.UnusedShotValue);
        }

        /// <summary>The time bonus's row (#1045): the whole seconds begun it was paid for against the par, or a dash on a level
        /// with no par.</summary>
        [Fact]
        public void The_time_detail_is_seconds_against_par()
        {
            Assert.Equal("34 s · par 40 s", Result(seconds: 33.2f).TimeDetail);
            Assert.Equal("—", Result(par: null, timeBonus: 0).TimeDetail);
        }

        /// <summary>
        /// The next star in seconds (#1045): the staged page's clear (120 balls, par 40, 34 s paid 6 900, scoring 9 260 for three
        /// stars) needs 13 200 for four, and the time bonus pays 150 points a second, so 27 s faster would have done it; the
        /// note says so. A clear the time bonus could not lift, or a level with no par, gets the points alone.
        /// </summary>
        [Fact]
        public void The_next_star_note_says_how_much_faster_would_have_earned_it()
        {
            LevelResult staged = Result(stars: 3, score: 9260);

            Assert.Equal(13200, staged.NextStarScore);
            Assert.Equal(27, staged.NextStarSecondsFaster);
            //Drawn with every tie a space; the one plain space is the note's one break (#1148, BreakdownLayoutTests)
            Assert.Equal("Next star at 13 200 (+3 940), or 27 s faster", staged.NextStarNote.Replace(SpaceWrap.TIE, ' '));
            Assert.Equal(1, staged.NextStarNote.Count(c => c == ' '));

            ScoreKeeper level = new(null, null, 120, 40);
            Assert.True(level.TimeBonusAt(34 - 27) - 6900 >= 3940 && level.TimeBonusAt(34 - 26) - 6900 < 3940);

            Assert.Equal(-1, Result(stars: 3, score: 9260, par: null, timeBonus: 0).NextStarSecondsFaster);
            Assert.Equal(-1, Result(stars: 1, score: 1300, seconds: 2f, timeBonus: 11700).NextStarSecondsFaster);
            Assert.Equal(-1, Result(stars: 4, score: 14000).NextStarSecondsFaster);
        }

        /// <summary>
        /// The bar under the total (#1308) measures the way from this clear's own star to the next, on the rating's own
        /// boundaries: the staged three-star clear (120 balls: three stars from 7 800, four from 13 200) stands 1 460 of 5 400
        /// along it. Under the second star the way starts at 0. Four stars fill it; a failure has none.
        /// </summary>
        [Fact]
        public void The_star_bar_runs_from_this_star_to_the_next()
        {
            int three = StarRating.LeastScoreFor(3, 120), four = StarRating.LeastScoreFor(4, 120);
            Assert.Equal(7800, three);
            Assert.Equal(four, Result(stars: 3, score: 9260).NextStarScore);

            Assert.Equal(1460f / 5400f, Result(stars: 3, score: 9260).NextStarProgress, 5);
            Assert.Equal(0f, Result(stars: 3, score: three).NextStarProgress);
            Assert.True(Result(stars: 3, score: four - 1).NextStarProgress < 1f);
            Assert.Equal(0.5f, Result(stars: 1, score: StarRating.LeastScoreFor(2, 120) / 2).NextStarProgress, 2);

            Assert.Equal(1f, Result(stars: 4, score: 14000).NextStarProgress);
            Assert.Equal(-1f, Result(cleared: false).NextStarProgress);
        }
    }
}
