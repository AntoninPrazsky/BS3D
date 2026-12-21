using BS3D.Screens;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What the game says about the Extras' unfinished chapters (#1387), strings only: every line <see cref="ExtrasCopy"/> writes
    /// is held to the typesetting rules (<see cref="CopyRules"/>), the explanation over the picker's tiles is the two lines the
    /// owner's ruling asks for, and the result's level line names such a level for what it is, in the one word the entry, the
    /// chapter's readout and the caption all use.
    /// </summary>
    public class ExtrasCopyTests
    {
        private static LevelResult Result(bool offTheBoards, int levelNumber = 5, string levelName = "Heart") =>
            new(cleared: true, failureText: null, stars: 2, newBest: true, levelBalls: 120, levelName: levelName, levelNumber: levelNumber,
                hasNextLevel: true, nextLevelUnlocked: true, nextLevelMinStars: 0, totalStars: 40,
                nextLevelBeyondReach: false, frontierLevelNumber: 5, frontierLevelName: "Heart",
                canSkip: false, nextLevelName: "Smiley", campaignComplete: false,
                blockComplete: false, blockName: "The Gallery", blockNumber: 1, blockCount: 7,
                score: 2430, matchedBalls: 96, orphanedBalls: 24, streakBonus: 640,
                hadBudget: true, unusedShotsAwarded: 7, completionBonusAwarded: 840, unusedShotValue: 120,
                parSeconds: 40, seconds: 34f, timeBonusAwarded: 6900, offTheBoards: offTheBoards);

        [Fact]
        public void Every_line_is_set_by_the_rules()
        {
            string[] lines =
            [
                ExtrasCopy.ENTRY,
                ExtrasCopy.LEAD_WHAT,
                ExtrasCopy.LEAD_COUNTS,
                ExtrasCopy.LEAD,
                ExtrasCopy.ChapterLine(2, 7, 3, 10),
                ExtrasCopy.ChapterLine(1, 7, 0, 10),
                ExtrasCopy.ChapterLine(7, 7, 10, 10),
                ExtrasCopy.LevelCaption(5),
                ExtrasCopy.LevelCaption(70),
                ExtrasCopy.TITLE_BAR_TAG + "5. Heart",
            ];

            foreach (string text in lines)
                foreach (string line in text.Split('\n'))
                    Assert.Null(CopyRules.Fault(line) is { } fault ? $"'{line}': {fault}" : null);

            //The ones the brief names, by name: a line that read as null because the string came back empty would pass the loop
            Assert.All(lines, line => Assert.False(string.IsNullOrWhiteSpace(line)));
        }

        [Fact]
        public void The_explanation_over_the_tiles_is_two_lines_one_for_what_they_are_and_one_for_what_follows()
        {
            string[] lines = ExtrasCopy.LEAD.Split('\n');

            Assert.Equal(2, lines.Length);
            Assert.Equal(ExtrasCopy.LEAD_WHAT, lines[0]);
            Assert.Equal(ExtrasCopy.LEAD_COUNTS, lines[1]);

            //What they are: work in progress and not part of the game; what follows: nothing counts, no boards, nothing sent
            Assert.Contains("Work in progress", lines[0]);
            Assert.Contains("not part of the game", lines[0]);
            Assert.Contains("Nothing here counts", lines[1]);
            Assert.Contains("no leaderboards", lines[1]);
            Assert.Contains("nothing sent", lines[1]);
        }

        [Fact]
        public void Each_line_of_the_explanation_is_short_enough_for_the_pickers_narrowest_grid()
        {
            //A line wider than the grid wraps and leaves its last word on a line of its own: the first pair, 60 and 58
            //characters, did on a 3840x1600 monitor, where the grid is 1296 design units and the lines measured 1350 and
            //1331. The grid is 1227 at its narrowest; a count of characters is what a test without a font can hold, and 52
            //of this face's average letter are under 1200
            Assert.All(ExtrasCopy.LEAD.Split('\n'), line => Assert.True(line.Length <= ExtrasCopy.LEAD_LINE_MOST,
                $"\"{line}\" is {line.Length} characters, more than {ExtrasCopy.LEAD_LINE_MOST}"));

            //And the page writes it as prose, broken at spaces by its own measure (#855)
            string page = Repository.Code("Game", "Screens", "LevelSelectPage.cs");
            Assert.Contains("SetProse(_totalStars, ExtrasCopy.LEAD)", page);
            Assert.DoesNotContain(".Text = ExtrasCopy.LEAD", page);
            Assert.DoesNotContain("? ExtrasCopy.LEAD", page);
        }

        [Fact]
        public void The_chapters_readout_names_which_unfinished_chapter_and_how_much_is_cleared_and_no_stars()
        {
            Assert.Equal("Unfinished chapter 2 of 7 · 3 of 10 cleared", ExtrasCopy.ChapterLine(2, 7, 3, 10));
            Assert.DoesNotContain("★", ExtrasCopy.ChapterLine(2, 7, 3, 10));
            Assert.Equal("Unfinished level 5", ExtrasCopy.LevelCaption(5));
            Assert.Equal("Unfinished Chapters", ExtrasCopy.ENTRY);
        }

        [Fact]
        public void Every_place_says_unfinished_in_the_one_word()
        {
            foreach (string text in new[] { ExtrasCopy.ENTRY, ExtrasCopy.ChapterLine(2, 7, 3, 10), ExtrasCopy.LevelCaption(5), ExtrasCopy.TITLE_BAR_TAG, Result(true).LevelLine })
                Assert.Contains("nfinished", text);
        }

        [Fact]
        public void The_title_bar_tag_stands_before_the_levels_number_as_one_word_and_a_space()
        {
            //The tag is a prefix: the title bar reads it before the number, "Unfinished 5. Heart"
            Assert.Equal("Unfinished ", ExtrasCopy.TITLE_BAR_TAG);
            Assert.Equal("Unfinished 5. Heart", ExtrasCopy.TITLE_BAR_TAG + "5. Heart");
        }

        [Fact]
        public void A_result_on_no_board_names_its_level_as_unfinished_and_one_on_a_board_does_not()
        {
            Assert.Equal("Unfinished level 5 · Heart", Result(offTheBoards: true).LevelLine);
            Assert.Equal("Level 5 · Heart", Result(offTheBoards: false).LevelLine);

            Assert.True(Result(offTheBoards: true).OffTheBoards);
            Assert.False(Result(offTheBoards: false).OffTheBoards);
            Assert.DoesNotContain("nfinished", Result(offTheBoards: false).LevelLine);

            //Off a set there is no number to give, and the name stands alone either way
            Assert.Equal("Heart", Result(offTheBoards: true, levelNumber: 0).LevelLine);
            Assert.Equal("Heart", Result(offTheBoards: false, levelNumber: 0).LevelLine);
            Assert.Equal("", Result(offTheBoards: true, levelName: "").LevelLine);
        }
    }
}
