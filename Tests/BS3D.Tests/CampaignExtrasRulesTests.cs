using Prazsky.BS3D.Levels;
using System.IO;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What the Extras' unfinished chapters are to the campaign's rules (#1387, the owner's ruling of 2026-12-19): their stars
    /// open nothing, every one of their levels is open and none can be skipped, they finish no chapter and no campaign, the
    /// campaign ends on its own last level, a save from before them still reads right, and a session on one of them holds only
    /// the tools the player has reached in the campaign. On a small set built in memory for each rule, and on the shipped set
    /// where the claim is about its own levels (an old save, the tools by their levels' names).
    /// </summary>
    public class CampaignExtrasRulesTests
    {
        //Indices 0 to 5 are the campaign: chapter A (0, 1, 2) and chapter B (3, 4, 5). 6 to 9 are the Extras: X (6, 7) and Y (8, 9).
        //The Prism arrives on B's first level (3) and the Cut on its second (4). Prices only where a test asks for them
        private const int CAMPAIGN = 6, EXTRAS_FIRST = 6, EXTRAS_LAST = 9;

        private static LevelSet TwoParts(params (int Index, int Stars)[] gates) => new()
        {
            Extras = ["X", "Y"],
            PrismFrom = "B",
            Levels = Enumerable.Range(0, 10).Select(i => new LevelSetEntry
            {
                File = FileOf(i),
                Name = $"Level {i}",
                Block = i switch { < 3 => "A", < 6 => "B", < 8 => "X", _ => "Y" },
                MinStars = gates.Where(gate => gate.Index == i).Select(gate => (int?)gate.Stars).FirstOrDefault(),
                Teaches = i == 4 ? LevelSet.TEACHES_CUT : null,
            }).ToList(),
        };

        private static string FileOf(int index) => $"{index}.json";

        private static PlayerProgress Cleared(int stars, params int[] levels)
        {
            var progress = new PlayerProgress();
            foreach (int level in levels) progress.Record(FileOf(level), score: 1000, stars: stars);
            return progress;
        }

        [Fact]
        public void Stars_earned_on_an_extras_level_are_not_in_the_total_and_are_still_the_levels_own()
        {
            LevelSet set = TwoParts();
            PlayerProgress progress = new();
            progress.Record(FileOf(0), 1000, 2);
            progress.Record(FileOf(1), 1000, 2);
            progress.Record(FileOf(6), 1000, 3);
            progress.Record(FileOf(8), 1000, 3);

            var rules = new CampaignRules(set, progress);

            //The save holds ten, the campaign four
            Assert.Equal(10, progress.TotalStars);
            Assert.Equal(4, rules.TotalStars);

            //The Extras level's own tile still has its best
            Assert.Equal(3, rules.LevelStars(6));
            Assert.Equal(3, rules.LevelStars(8));
            Assert.True(rules.LevelFinished(6));
        }

        [Fact]
        public void Extras_stars_do_not_open_a_gate_the_campaign_has_not_paid()
        {
            //Level 1 asks three stars. The campaign holds one, the Extras six: with the old sum the gate would be paid
            LevelSet set = TwoParts((1, 3));
            PlayerProgress progress = Cleared(1, 0);
            progress.Record(FileOf(6), 1000, 3);
            progress.Record(FileOf(7), 1000, 3);

            var rules = new CampaignRules(set, progress);

            Assert.Equal(1, rules.TotalStars);
            Assert.Equal(7, progress.TotalStars);
            Assert.False(rules.IsLevelUnlocked(1));
            Assert.False(rules.IsLevelBeyondReach(1), "short of stars, not out of reach: the price is what is missing");
            Assert.Equal(-1, rules.ContinueLevel);

            //A campaign star does open it
            progress.Record(FileOf(0), 2000, 3);
            Assert.True(rules.IsLevelUnlocked(1));
            Assert.Equal(1, rules.ContinueLevel);
        }

        [Fact]
        public void An_extras_level_is_open_on_an_empty_save_never_beyond_reach_never_skippable_and_completes_nothing()
        {
            LevelSet set = TwoParts();
            var rules = new CampaignRules(set, new PlayerProgress());

            for (int index = EXTRAS_FIRST; index <= EXTRAS_LAST; index++)
            {
                Assert.True(rules.IsLevelUnlocked(index), $"{index} is shut");
                Assert.False(rules.IsLevelBeyondReach(index), $"{index} is out of reach");
                Assert.False(rules.CanSkipLevel(index), $"{index} may be skipped");
                Assert.False(rules.WouldCompleteBlock(index), $"{index} finishes a chapter");
                Assert.False(rules.WouldCompleteCampaign(index), $"{index} finishes the campaign");
                Assert.False(rules.InCampaign(index));
            }

            //Which is no rule of an empty save: the campaign's second level is shut and beyond the frontier, and its first may be
            //skipped where an Extras level may not
            Assert.False(rules.IsLevelUnlocked(1));
            Assert.False(rules.IsLevelUnlocked(2));
            Assert.True(rules.IsLevelBeyondReach(2));
            Assert.True(rules.CanSkipLevel(0));
            for (int index = 0; index < CAMPAIGN; index++) Assert.True(rules.InCampaign(index));
            Assert.False(rules.InCampaign(-1));
            Assert.False(rules.InCampaign(10));
            Assert.False(new CampaignRules(null, null).InCampaign(0));
        }

        [Fact]
        public void An_extras_level_finishes_no_chapter_where_a_campaign_level_does()
        {
            LevelSet set = TwoParts();

            //Chapter A has three levels, two cleared: the third finishes it. Chapter X has two, one cleared: the second would
            //finish it, and does not, since the chapter is not part of the game
            Assert.True(new CampaignRules(set, Cleared(1, 0, 1)).WouldCompleteBlock(2));
            Assert.False(new CampaignRules(set, Cleared(1, 6)).WouldCompleteBlock(7));
            Assert.False(new CampaignRules(set, Cleared(1, 8)).WouldCompleteBlock(9));
        }

        [Fact]
        public void The_campaign_is_completed_by_the_clear_of_its_last_unfinished_level_whatever_the_extras_hold()
        {
            LevelSet set = TwoParts();

            //Every other campaign level cleared, the Extras untouched
            Assert.True(new CampaignRules(set, Cleared(1, 0, 1, 2, 3, 4)).WouldCompleteCampaign(5));
            Assert.True(new CampaignRules(set, Cleared(1, 0, 1, 2, 4, 5)).WouldCompleteCampaign(3), "the last unfinished level need not be the last level");

            //And with the Extras played, in part or whole: nothing about them changes the answer
            Assert.True(new CampaignRules(set, Cleared(1, 0, 1, 2, 3, 4, 6)).WouldCompleteCampaign(5));
            Assert.True(new CampaignRules(set, Cleared(1, 0, 1, 2, 3, 4, 6, 7, 8, 9)).WouldCompleteCampaign(5));

            //A level of the campaign still unfinished besides it: not yet
            Assert.False(new CampaignRules(set, Cleared(1, 0, 1, 3, 4)).WouldCompleteCampaign(5));

            //A skip is finished
            PlayerProgress skipped = Cleared(1, 0, 1, 2, 3, 5);
            skipped.Skip(FileOf(4));
            Assert.False(new CampaignRules(set, skipped).WouldCompleteCampaign(4), "already finished by the skip");
            skipped = Cleared(1, 0, 1, 2, 3);
            skipped.Skip(FileOf(4));
            Assert.True(new CampaignRules(set, skipped).WouldCompleteCampaign(5));
        }

        [Fact]
        public void The_clear_of_an_extras_level_completes_no_campaign_even_with_everything_else_in_the_set_finished()
        {
            LevelSet set = TwoParts();

            //Every level of the set but the last Extras one is cleared: that clear is the last one of the whole set
            PlayerProgress allButOne = Cleared(1, Enumerable.Range(0, 9).ToArray());
            Assert.False(new CampaignRules(set, allButOne).WouldCompleteCampaign(9));

            //Nor with the campaign one short, whichever way the other levels stand
            Assert.False(new CampaignRules(set, Cleared(1, 0, 1, 2, 3, 4)).WouldCompleteCampaign(6));
            Assert.False(new CampaignRules(set, Cleared(1, 0, 1, 2, 3, 4, 7, 8, 9)).WouldCompleteCampaign(6));

            //And a replay of the campaign's finale is an ordinary clear, with the Extras unfinished or not
            Assert.False(new CampaignRules(set, Cleared(1, 0, 1, 2, 3, 4, 5)).WouldCompleteCampaign(5));
            Assert.False(new CampaignRules(set, Cleared(1, Enumerable.Range(0, 10).ToArray())).WouldCompleteCampaign(5));
        }

        [Fact]
        public void The_campaigns_last_level_cannot_be_skipped_with_an_extras_level_standing_behind_it()
        {
            LevelSet set = TwoParts();
            var rules = new CampaignRules(set, Cleared(1, 0, 1, 2, 3));

            //The one before it may be (the chapter's skip is unspent and there is somewhere to go), and the last may not, though
            //its skip is unspent too: the set goes on after it, and the campaign does not
            Assert.True(rules.CanSkipLevel(4));
            Assert.Equal(1, rules.SkipsLeftIn(5));
            Assert.False(rules.CanSkipLevel(5));
            Assert.True(set.HasNextInPart(4));
            Assert.False(set.HasNextInPart(5));
            Assert.True(set.Count > 6);
        }

        [Fact]
        public void Continue_and_progress_and_the_frontier_are_the_campaigns_alone()
        {
            LevelSet set = TwoParts();

            //A save that has played the Extras only is a new game
            PlayerProgress extrasOnly = Cleared(3, 6, 7, 8);
            var rules = new CampaignRules(set, extrasOnly);
            Assert.False(rules.HasProgress);
            Assert.Equal(0, rules.FirstUnfinishedLevel);
            Assert.Equal(0, rules.ContinueLevel);

            //A save that has finished the campaign has nothing to continue, and its frontier is the campaign's end, whatever the
            //Extras hold: the first Extras levels cleared do not push it on to the first Extras level left
            PlayerProgress done = Cleared(1, 0, 1, 2, 3, 4, 5, 6, 7);
            rules = new CampaignRules(set, done);
            Assert.True(rules.HasProgress);
            Assert.Equal(CAMPAIGN, rules.FirstUnfinishedLevel);
            Assert.Equal(-1, rules.ContinueLevel);

            //Where it stands on level 2, Continue says 2 whatever is cleared among the Extras
            PlayerProgress part = Cleared(1, 0, 1, 6, 7, 8, 9);
            rules = new CampaignRules(set, part);
            Assert.Equal(2, rules.FirstUnfinishedLevel);
            Assert.Equal(2, rules.ContinueLevel);
        }

        #region The tools

        [Fact]
        public void On_a_campaign_level_a_session_holds_what_the_set_grants_whatever_the_save_has_reached()
        {
            LevelSet set = TwoParts();
            var rules = new CampaignRules(set, new PlayerProgress());

            Assert.Equal(new[] { 0, 0, 0, LevelSet.PRISM_CHARGES, LevelSet.PRISM_CHARGES, LevelSet.PRISM_CHARGES },
                Enumerable.Range(0, CAMPAIGN).Select(rules.PrismChargesAt).ToArray());
            Assert.Equal(new[] { 0, 0, 0, 0, 1, 1 }, Enumerable.Range(0, CAMPAIGN).Select(rules.CutChargesAt).ToArray());

            for (int index = 0; index < CAMPAIGN; index++)
            {
                Assert.Equal(set.PrismChargesAt(index), rules.PrismChargesAt(index));
                Assert.Equal(set.CutChargesAt(index), rules.CutChargesAt(index));
            }
        }

        [Fact]
        public void On_an_extras_level_a_player_who_has_reached_nothing_holds_no_tool()
        {
            LevelSet set = TwoParts();

            for (int index = EXTRAS_FIRST; index <= EXTRAS_LAST; index++)
            {
                //The set grants both here, which is what makes the rule below necessary
                Assert.Equal(LevelSet.PRISM_CHARGES, set.PrismChargesAt(index));
                Assert.Equal(1, set.CutChargesAt(index));

                var rules = new CampaignRules(set, new PlayerProgress());
                Assert.Equal(0, rules.PrismChargesAt(index));
                Assert.Equal(0, rules.CutChargesAt(index));
            }

            //A save that has not reached a tool's level by a level before it, or by one of the Extras, has not reached it
            foreach (int played in new[] { 0, 1, 2, 6, 9 })
            {
                var started = new PlayerProgress();
                started.RecordStart(FileOf(played));
                var rules = new CampaignRules(set, started);
                Assert.Equal(0, rules.PrismChargesAt(7));
                Assert.Equal(0, rules.CutChargesAt(7));

                var finished = Cleared(1, played);
                rules = new CampaignRules(set, finished);
                Assert.Equal(0, rules.PrismChargesAt(7));
                Assert.Equal(0, rules.CutChargesAt(7));
            }
        }

        [Fact]
        public void Each_tool_is_held_on_an_extras_level_from_the_start_of_the_level_it_arrives_on()
        {
            LevelSet set = TwoParts();

            //Started the Prism's level: the Prism, and not yet the Cut, whose level comes one later
            var prism = new PlayerProgress();
            prism.RecordStart(FileOf(3));
            var rules = new CampaignRules(set, prism);
            for (int index = EXTRAS_FIRST; index <= EXTRAS_LAST; index++)
            {
                Assert.Equal(LevelSet.PRISM_CHARGES, rules.PrismChargesAt(index));
                Assert.Equal(0, rules.CutChargesAt(index));
            }

            //Started the Cut's lesson level: both
            var cut = new PlayerProgress();
            cut.RecordStart(FileOf(4));
            rules = new CampaignRules(set, cut);
            for (int index = EXTRAS_FIRST; index <= EXTRAS_LAST; index++)
            {
                Assert.Equal(LevelSet.PRISM_CHARGES, rules.PrismChargesAt(index));
                Assert.Equal(1, rules.CutChargesAt(index));
            }
        }

        [Fact]
        public void A_later_campaign_level_finished_has_reached_both_tools_though_it_was_never_recorded_started()
        {
            LevelSet set = TwoParts();

            //A save from before starts were recorded: the last campaign level cleared, no level ever started
            var rules = new CampaignRules(set, Cleared(1, 5));
            Assert.Equal(LevelSet.PRISM_CHARGES, rules.PrismChargesAt(8));
            Assert.Equal(1, rules.CutChargesAt(8));

            //A skip finishes the level it leaves: the Prism's level skipped has reached the Prism, and not the Cut's
            var skipped = new PlayerProgress();
            skipped.Skip(FileOf(3));
            rules = new CampaignRules(set, skipped);
            Assert.Equal(LevelSet.PRISM_CHARGES, rules.PrismChargesAt(8));
            Assert.Equal(0, rules.CutChargesAt(8));

            //The Prism's level cleared, the Cut's not reached
            rules = new CampaignRules(set, Cleared(1, 3));
            Assert.Equal(LevelSet.PRISM_CHARGES, rules.PrismChargesAt(8));
            Assert.Equal(0, rules.CutChargesAt(8));
        }

        [Fact]
        public void The_debug_unlock_has_reached_every_tool_on_an_empty_save()
        {
            LevelSet set = TwoParts();
            var rules = new CampaignRules(set, new PlayerProgress(), unlockAll: true);

            for (int index = EXTRAS_FIRST; index <= EXTRAS_LAST; index++)
            {
                Assert.Equal(LevelSet.PRISM_CHARGES, rules.PrismChargesAt(index));
                Assert.Equal(1, rules.CutChargesAt(index));
            }
        }

        [Fact]
        public void A_set_with_no_tools_grants_none_on_an_extras_level_and_none_is_asked_of_no_set()
        {
            LevelSet set = TwoParts();
            set.PrismFrom = null;
            set.Levels[4].Teaches = null;

            var rules = new CampaignRules(set, Cleared(1, 0, 1, 2, 3, 4, 5), unlockAll: true);
            for (int index = 0; index < set.Count; index++)
            {
                Assert.Equal(0, rules.PrismChargesAt(index));
                Assert.Equal(0, rules.CutChargesAt(index));
            }

            Assert.Equal(0, new CampaignRules(null, null).PrismChargesAt(0));
            Assert.Equal(0, new CampaignRules(null, null).CutChargesAt(0));
        }

        #endregion

        #region A save from before the Extras

        private static LevelSet ShippedSet() => LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));

        private static int First(LevelSet set, string block) => Enumerable.Range(0, set.Count).First(i => set.BlockName(i) == block);

        /// <summary>
        /// The save of a v0.7.0 player who stood in the old third chapter: the ten Meadow levels and the ten of the Gallery
        /// (then the second chapter) cleared. <paramref name="meadowStars"/> and <paramref name="galleryStars"/> give each
        /// level its stars by its place. Written to a file and read back, as the game reads one.
        /// </summary>
        private static PlayerProgress OldSave(TempDirectory temp, LevelSet set, System.Func<int, int> meadowStars, System.Func<int, int> galleryStars)
        {
            string path = temp.File("Progress.json");
            PlayerProgress progress = PlayerProgress.Load(path);
            int meadow = First(set, "The Meadow"), gallery = First(set, "The Gallery");

            for (int i = 0; i < 10; i++)
            {
                progress.Record(set.Levels[meadow + i].File, score: 1000 + i, stars: meadowStars(i));
                progress.Record(set.Levels[gallery + i].File, score: 5000 + i, stars: galleryStars(i));
            }

            progress.Save();
            return PlayerProgress.Load(path);
        }

        [Fact]
        public void An_old_save_keeps_every_best_and_continues_on_the_first_unfinished_campaign_level()
        {
            using TempDirectory temp = new();
            LevelSet set = ShippedSet();
            int gallery = First(set, "The Gallery");
            PlayerProgress progress = OldSave(temp, set, i => 1 + i % 3, i => 3 - i % 3);
            var rules = new CampaignRules(set, progress);

            //Its bests are intact: the Gallery's are on its levels' own tiles (the Extras' picker), the Meadow's on the campaign's
            for (int i = 0; i < 10; i++)
            {
                Assert.Equal(3 - i % 3, rules.LevelStars(gallery + i));
                Assert.Equal(1000 + i, progress.ScoreFor(set.Levels[i].File));
                Assert.Equal(5000 + i, progress.ScoreFor(set.Levels[gallery + i].File));
                Assert.Equal(1 + i % 3, rules.LevelStars(i));
            }

            //It has progress, and Continue is the campaign's frontier: The Coil's first level, Rope. The Meadow is finished and the
            //Gallery's clears, which stood in the second chapter, are finished levels of no part of the campaign: they advance
            //nothing, so nothing of what was cleared there puts the player past the Coil
            Assert.True(rules.HasProgress);
            Assert.Equal(10, rules.FirstUnfinishedLevel);
            Assert.Equal(10, rules.ContinueLevel);
            Assert.Equal("Rope", set.DisplayName(rules.ContinueLevel));
            Assert.True(rules.InCampaign(rules.ContinueLevel));
            Assert.True(rules.IsLevelUnlocked(rules.ContinueLevel));
            Assert.False(rules.IsLevelUnlocked(11), "one level ahead of what is cleared opens, and no more");

            //Of the stars it holds, the Meadow's count (19) and the Gallery's (21) do not
            Assert.Equal(19, rules.TotalStars);
            Assert.Equal(40, progress.TotalStars);
        }

        [Fact]
        public void An_old_save_whose_gate_was_paid_with_Gallery_stars_is_stopped_at_the_price_and_told_so()
        {
            using TempDirectory temp = new();
            LevelSet set = ShippedSet();

            //One star a Meadow level and three a Gallery level: forty stars before, ten in the campaign now. Rope asks 13
            PlayerProgress progress = OldSave(temp, set, _ => 1, _ => 3);
            var rules = new CampaignRules(set, progress);

            Assert.Equal(10, rules.TotalStars);
            Assert.Equal(40, progress.TotalStars);
            Assert.Equal(13, rules.LevelMinStars(10));
            Assert.False(rules.IsLevelUnlocked(10));
            Assert.False(rules.IsLevelBeyondReach(10), "it is the price that shuts it, not the frontier");
            Assert.Equal(10, rules.FirstUnfinishedLevel);
            Assert.Equal(-1, rules.ContinueLevel);
            Assert.True(rules.HasProgress);

            //A better rating in the Meadow opens it again: the campaign's own stars are what count
            progress.Record(set.Levels[0].File, score: 9000, stars: 4);
            Assert.True(rules.IsLevelUnlocked(10));
            Assert.Equal(10, rules.ContinueLevel);
        }

        [Fact]
        public void A_finished_campaign_level_stays_open_when_the_campaigns_total_has_fallen_below_its_price()
        {
            LevelSet set = ShippedSet();

            //Rope, the Coil's first level, asks 13 stars. It was cleared (in a build that counted the Gallery's stars towards
            //it), the campaign now holds the Meadow's ten stars and Rope's own one: eleven
            var progress = new PlayerProgress();
            for (int i = 0; i < 10; i++) progress.Record(set.Levels[i].File, 1000, stars: 1);
            progress.Record(set.Levels[10].File, 1000, stars: 1);
            for (int i = 0; i < 10; i++) progress.Record(set.Levels[70 + i].File, 1000, stars: 3);

            var rules = new CampaignRules(set, progress);
            Assert.Equal(11, rules.TotalStars);
            Assert.Equal(13, rules.LevelMinStars(10));
            Assert.True(rules.TotalStars < rules.LevelMinStars(10));

            //Rope stays open: it is finished, and the price is asked of the level the player stands on
            Assert.True(rules.LevelFinished(10));
            Assert.True(rules.IsLevelUnlocked(10));
            Assert.False(rules.IsLevelBeyondReach(10));

            //The frontier, Minaret, asks 15 and is shut by its price
            Assert.Equal(11, rules.FirstUnfinishedLevel);
            Assert.False(rules.IsLevelUnlocked(11));
        }

        [Fact]
        public void The_shipped_tools_arrive_on_the_Towers_Column_and_Pagoda_for_a_session_that_has_reached_them()
        {
            LevelSet set = ShippedSet();
            int column = set.PrismFromIndex, pagoda = set.CutLessonIndex, heart = set.CampaignCount;
            Assert.Equal(("Column", "Pagoda", "Heart"), (set.DisplayName(column), set.DisplayName(pagoda), set.DisplayName(heart)));

            //A newcomer who looks into the unfinished chapters is shown no tool
            var fresh = new CampaignRules(set, new PlayerProgress());
            for (int index = set.CampaignCount; index < set.Count; index++)
            {
                Assert.Equal(0, fresh.PrismChargesAt(index));
                Assert.Equal(0, fresh.CutChargesAt(index));
            }

            //The campaign's own levels are the set's: Column holds the Prism, Pagoda the Cut, and nothing before holds either
            Assert.Equal(LevelSet.PRISM_CHARGES, fresh.PrismChargesAt(column));
            Assert.Equal(0, fresh.PrismChargesAt(column - 1));
            Assert.Equal(0, fresh.CutChargesAt(pagoda - 1));
            Assert.Equal(1, fresh.CutChargesAt(pagoda));

            //Started Column: the Prism opens in the Extras, the Cut does not; started Pagoda: both
            var progress = new PlayerProgress();
            progress.RecordStart(set.Levels[column].File);
            var rules = new CampaignRules(set, progress);
            Assert.Equal((LevelSet.PRISM_CHARGES, 0), (rules.PrismChargesAt(heart), rules.CutChargesAt(heart)));

            progress.RecordStart(set.Levels[pagoda].File);
            Assert.Equal((LevelSet.PRISM_CHARGES, 1), (rules.PrismChargesAt(heart), rules.CutChargesAt(heart)));
        }

        #endregion
    }
}
