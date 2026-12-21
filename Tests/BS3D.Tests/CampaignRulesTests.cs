using Prazsky.BS3D.Levels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What a player may play, what a skip buys and what ends a chapter or the campaign (<see cref="CampaignRules"/>): the rules
    /// the picker, the result page, Continue and the celebrations all ask. No test reached them while they stood in the
    /// Game's window class, and a fault put into them passed the whole suite (#1251).
    /// </summary>
    public class CampaignRulesTests
    {
        //Two chapters of three levels, and a campaign of its own for what each test asks of the gates
        private static LevelSet Set(int levels = 6, int perBlock = 3, params (int Index, int Stars)[] gates) => new()
        {
            Levels = Enumerable.Range(0, levels).Select(i => new LevelSetEntry
            {
                File = FileOf(i),
                Name = $"Level {i}",
                Block = perBlock > 0 ? $"Chapter {i / perBlock}" : null,
                MinStars = gates.Where(gate => gate.Index == i).Select(gate => (int?)gate.Stars).FirstOrDefault(),
            }).ToList(),
        };

        private static string FileOf(int index) => $"{index}.json";

        private static PlayerProgress Cleared(params int[] levels)
        {
            var progress = new PlayerProgress();
            foreach (int level in levels) progress.Record(FileOf(level), score: 1000, stars: 1);
            return progress;
        }

        private static int[] Open(LevelSet set, PlayerProgress progress, bool unlockAll = false) =>
            Enumerable.Range(0, set.Count).Where(i => new CampaignRules(set, progress, unlockAll).IsLevelUnlocked(i)).ToArray();

        [Fact]
        public void ANewPlayerMayPlayTheFirstLevelAndNothingElse()
        {
            LevelSet set = Set();
            var rules = new CampaignRules(set, new PlayerProgress());

            Assert.Equal([0], Open(set, new PlayerProgress()));
            Assert.False(rules.HasProgress);
            Assert.Equal(0, rules.ContinueLevel);
            Assert.True(rules.IsLevelBeyondReach(1));
            Assert.False(rules.IsLevelBeyondReach(0));
        }

        [Fact]
        public void AClearOpensTheNextLevelAndOnlyThat()
        {
            LevelSet set = Set();

            for (int cleared = 1; cleared < set.Count; cleared++)
            {
                PlayerProgress progress = Cleared(Enumerable.Range(0, cleared).ToArray());
                var rules = new CampaignRules(set, progress);

                Assert.Equal(Enumerable.Range(0, cleared + 1), Open(set, progress));
                Assert.Equal(cleared, rules.FirstUnfinishedLevel);
                Assert.Equal(cleared, rules.ContinueLevel);
                Assert.True(rules.HasProgress);
            }
        }

        [Fact]
        public void AFinishedCampaignStaysOpenAndHasNothingToContinue()
        {
            LevelSet set = Set();
            PlayerProgress progress = Cleared(0, 1, 2, 3, 4, 5);

            Assert.Equal(6, Open(set, progress).Length);
            Assert.Equal(set.Count, new CampaignRules(set, progress).FirstUnfinishedLevel);
            Assert.Equal(-1, new CampaignRules(set, progress).ContinueLevel);
        }

        /// <summary>
        /// Short of the stars the next level asks for, it is locked by its price and not for being out of reach, which are two
        /// sentences in the picker; a better rating of a level already cleared opens it.
        /// </summary>
        [Fact]
        public void TheStarGateHoldsUntilALevelBehindIsRatedBetter()
        {
            LevelSet set = Set(gates: (2, 4));
            PlayerProgress progress = Cleared(0, 1);

            var rules = new CampaignRules(set, progress);
            Assert.False(rules.IsLevelUnlocked(2));
            Assert.False(rules.IsLevelBeyondReach(2));
            Assert.Equal(-1, rules.ContinueLevel);

            progress.Record(FileOf(0), score: 2000, stars: 2);
            Assert.False(rules.IsLevelUnlocked(2));

            progress.Record(FileOf(1), score: 2000, stars: 2);
            Assert.True(rules.IsLevelUnlocked(2));
            Assert.Equal(2, rules.ContinueLevel);
            Assert.False(rules.IsLevelUnlocked(3));
        }

        /// <summary>A save from before the sequence rule (#347) holds clears past its frontier, and none of them may shut.</summary>
        [Fact]
        public void ALevelOnceClearedStaysOpenPastTheFrontier()
        {
            LevelSet set = Set();
            PlayerProgress progress = Cleared(0, 3, 4);
            var rules = new CampaignRules(set, progress);

            Assert.Equal([0, 1, 3, 4], Open(set, progress));
            Assert.Equal(1, rules.ContinueLevel);
            Assert.False(rules.IsLevelBeyondReach(3));
            Assert.True(rules.IsLevelBeyondReach(2));
            Assert.True(rules.IsLevelBeyondReach(5));
        }

        [Fact]
        public void TheDebugUnlockOpensEverythingAndClearsNothing()
        {
            LevelSet set = Set(gates: (5, 20));
            PlayerProgress progress = Cleared(0);
            var rules = new CampaignRules(set, progress, unlockAll: true);

            Assert.Equal(6, Open(set, progress, unlockAll: true).Length);
            Assert.False(rules.IsLevelBeyondReach(5));
            Assert.Equal(1, rules.FirstUnfinishedLevel);
            Assert.False(rules.LevelFinished(5));
            Assert.Equal([0, 1], Open(set, progress));
        }

        [Fact]
        public void ASkipOpensTheNextLevelEarnsNoStarsAndIsOneToAChapter()
        {
            LevelSet set = Set();
            PlayerProgress progress = Cleared(0);
            var rules = new CampaignRules(set, progress);

            Assert.True(rules.CanSkipLevel(1));
            Assert.Equal(1, rules.SkipsLeftIn(1));

            progress.Skip(FileOf(1));

            Assert.True(rules.LevelSkipped(1));
            Assert.False(rules.LevelSkipped(0));
            Assert.False(rules.LevelSkipped(2));
            Assert.Equal(0, rules.LevelStars(1));
            Assert.Equal(1, rules.TotalStars);
            Assert.Equal([0, 1, 2], Open(set, progress));

            //Spent in this chapter, whole in the next
            Assert.False(rules.CanSkipLevel(2));
            Assert.Equal(0, rules.SkipsLeftIn(2));
            progress.Record(FileOf(2), score: 1000, stars: 1);
            Assert.Equal(1, rules.SkipsLeftIn(3));
            Assert.True(rules.CanSkipLevel(3));
        }

        [Fact]
        public void ThereIsNoSkipWhereItWouldBuyNothing()
        {
            LevelSet set = Set(gates: (2, 4));
            PlayerProgress progress = Cleared(0);
            var rules = new CampaignRules(set, progress);

            Assert.False(rules.CanSkipLevel(0), "a level already cleared");
            Assert.False(rules.CanSkipLevel(1), "the next level's star gate is not met, so the skip would land on a locked one");
            Assert.False(rules.CanSkipLevel(5), "the last level leads nowhere");
            Assert.False(rules.CanSkipLevel(-1));
            Assert.False(rules.CanSkipLevel(6));
        }

        /// <summary>A set that names no chapters has every entry in a run of one, where one skip a chapter would be one a level.</summary>
        [Fact]
        public void ASetWithNoChaptersHasOneSkipForTheWholeOfIt()
        {
            LevelSet set = Set(perBlock: 0);
            PlayerProgress progress = new();
            var rules = new CampaignRules(set, progress);

            Assert.True(rules.CanSkipLevel(0));
            progress.Skip(FileOf(0));
            Assert.False(rules.CanSkipLevel(1));
            Assert.Equal(0, rules.SkipsLeftIn(4));
        }

        /// <summary>The chapter's milestone: the clear that fills its last hole, once, and never a replay or a skip.</summary>
        [Fact]
        public void AChapterIsCompletedByTheClearThatFillsItsLastHole()
        {
            LevelSet set = Set();

            Assert.True(new CampaignRules(set, Cleared(0, 1)).WouldCompleteBlock(2));
            Assert.True(new CampaignRules(set, Cleared(0, 2, 3)).WouldCompleteBlock(1));
            Assert.False(new CampaignRules(set, Cleared(0)).WouldCompleteBlock(1));
            Assert.False(new CampaignRules(set, Cleared(0, 1, 2)).WouldCompleteBlock(1), "a replay");
            Assert.False(new CampaignRules(set, Cleared(0, 1, 2)).WouldCompleteBlock(3), "the next chapter's first level");

            PlayerProgress skipped = Cleared(0);
            skipped.Skip(FileOf(1));
            Assert.False(new CampaignRules(set, skipped).WouldCompleteBlock(2), "a skipped level is a hole in the chapter");
            skipped.Record(FileOf(2), score: 1000, stars: 1);
            Assert.True(new CampaignRules(set, skipped).WouldCompleteBlock(1), "and clearing it afterwards fills it");

            Assert.False(new CampaignRules(Set(perBlock: 0), Cleared(0)).WouldCompleteBlock(1), "a set with no chapters has none to complete");
        }

        /// <summary>CAMPAIGN COMPLETE: every other level finished, a skip counted, and the level itself not finished before.</summary>
        [Fact]
        public void TheCampaignIsCompletedByTheClearOfItsLastUnfinishedLevel()
        {
            LevelSet set = Set();

            Assert.True(new CampaignRules(set, Cleared(0, 1, 2, 3, 4)).WouldCompleteCampaign(5));
            Assert.False(new CampaignRules(set, Cleared(0, 1, 3, 4)).WouldCompleteCampaign(5), "a level in the middle was never played");
            Assert.False(new CampaignRules(set, Cleared(0, 1, 2, 3, 4, 5)).WouldCompleteCampaign(5), "a replay of the finale");

            PlayerProgress skipped = Cleared(0, 2, 3, 4);
            skipped.Skip(FileOf(1));
            Assert.True(new CampaignRules(set, skipped).WouldCompleteCampaign(5));
            skipped.Record(FileOf(5), score: 1000, stars: 1);
            Assert.False(new CampaignRules(set, skipped).WouldCompleteCampaign(1), "the campaign ended before the skipped level was cleared");

            Assert.False(new CampaignRules(Set(levels: 1), new PlayerProgress()).WouldCompleteCampaign(0), "one level is not a campaign");
        }

        /// <summary>The built-in level plays with no set, and a page asks about an index before it knows there is one.</summary>
        [Fact]
        public void WithNoSetNothingIsGatedAndNothingIsClaimed()
        {
            var none = new CampaignRules(null, null);

            Assert.True(none.IsLevelUnlocked(0));
            Assert.False(none.IsLevelBeyondReach(0));
            Assert.False(none.HasProgress);
            Assert.Equal(-1, none.ContinueLevel);
            Assert.False(none.CanSkipLevel(0));
            Assert.Equal(0, none.SkipsLeftIn(0));
            Assert.Equal(0, none.LevelMinStars(0));
            Assert.False(none.WouldCompleteBlock(0));
            Assert.False(none.WouldCompleteCampaign(0));

            var rules = new CampaignRules(Set(), Cleared(0));
            foreach (int outside in new[] { -1, 6 })
            {
                Assert.Equal(0, rules.LevelStars(outside));
                Assert.Equal(0, rules.LevelMinStars(outside));
                Assert.False(rules.LevelSkipped(outside));
                Assert.False(rules.WouldCompleteBlock(outside));
            }
        }

        /// <summary>
        /// The shipped campaign, walked by a player who clears at two stars (a newcomer's clear earns 2.2 on average,
        /// <c>docs/game-session/scoring-and-stars.md</c>) and spends every skip they are offered: no star gate ever stops them,
        /// and the last clear ends the campaign. The campaign is seventy levels in seven chapters (#1387) and the set carries
        /// seventy more behind it, the Extras' unfinished chapters, which the walk never reaches: the campaign ends on the
        /// seventieth level, Weave, with all of them untouched.
        /// </summary>
        [Fact]
        public void TheShippedCampaignIsWalkedToItsEndAtTwoStarsWithEverySkipSpent()
        {
            LevelSet set = LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));
            Assert.Equal(70, set.CampaignCount);
            Assert.Equal(7, set.CampaignBlockCount);
            Assert.Equal(140, set.Count);

            var progress = new PlayerProgress();
            var rules = new CampaignRules(set, progress);
            int skips = 0, chapters = 0;

            for (int level = 0; level < set.CampaignCount; level++)
            {
                Assert.True(rules.ContinueLevel == level,
                    $"level {level + 1}, '{set.DisplayName(level)}', asks for {rules.LevelMinStars(level)} stars and the player has {rules.TotalStars}");

                if (rules.CanSkipLevel(level))
                {
                    progress.Skip(set.Levels[level].File);
                    skips++;
                    continue;
                }

                Assert.Equal(level == set.CampaignCount - 1, rules.WouldCompleteCampaign(level));
                if (rules.WouldCompleteBlock(level)) chapters++;
                progress.Record(set.Levels[level].File, score: 1000, stars: 2);
            }

            Assert.True(skips > 0, "no skip was ever offered");
            Assert.Equal(0, chapters);

            //Done: the campaign's frontier is past its end, there is nothing to continue, and the Extras stand untouched
            Assert.Equal(set.CampaignCount, rules.FirstUnfinishedLevel);
            Assert.Equal(-1, rules.ContinueLevel);
            Assert.False(rules.WouldCompleteCampaign(set.CampaignCount - 1), "a replay of the finale is an ordinary clear");
            for (int extra = set.CampaignCount; extra < set.Count; extra++) Assert.False(rules.LevelFinished(extra));
        }

        /// <summary>
        /// The same walk by a player who skips nothing and clears at three stars: each of the seven chapters is finished by
        /// its tenth level (and by no other), and the campaign by the seventieth, Weave.
        /// </summary>
        [Fact]
        public void TheShippedCampaignWalkedWithNoSkipFinishesSevenChaptersAndThenTheCampaign()
        {
            LevelSet set = LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));
            var progress = new PlayerProgress();
            var rules = new CampaignRules(set, progress);
            List<int> finishers = new();

            for (int level = 0; level < set.CampaignCount; level++)
            {
                Assert.Equal(level, rules.ContinueLevel);
                Assert.Equal(level == set.CampaignCount - 1, rules.WouldCompleteCampaign(level));
                if (rules.WouldCompleteBlock(level)) finishers.Add(level);
                progress.Record(set.Levels[level].File, score: 1000, stars: 3);
            }

            Assert.Equal(new[] { 9, 19, 29, 39, 49, 59, 69 }, finishers);
            Assert.Equal("Weave", set.DisplayName(set.CampaignCount - 1));
            Assert.Equal(-1, rules.ContinueLevel);
        }
    }
}
