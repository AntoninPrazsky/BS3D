using Prazsky.BS3D.Levels;
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Which levels come with the Prism (#1273), and how many: <see cref="LevelSet.PRISM_CHARGES"/> from the first level of
    /// the chapter the set names (<see cref="LevelSet.PrismFrom"/>, #1387: the Tower in the shipped set, the first chapter
    /// whose levels are tall, the owner's ruling of 2026-11-30), none before it. A rule of the campaign's shape
    /// (<see cref="LevelSet.PrismChargesAt"/>) rather than a field of each level file, so what is checked here is the shape:
    /// the shipped set's own boundary, and that a set with no chapters, no <c>prismFrom</c>, or an index outside the set,
    /// grants nothing. And that every press of a power-up takes a charge: the tool that stood on E before the Prism took
    /// none.
    /// </summary>
    public class PrismGrantTests
    {
        private static LevelSet ShippedSet() =>
            LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));

        /// <summary>
        /// The Prism arrives on the first level of the chapter the set names, The Tower: the third chapter of the seven, entry
        /// 21 (index 20), Column. The Meadow and the Coil, twenty levels, have none; every entry from Column on holds three,
        /// the unfinished chapters behind the campaign too (what a SESSION on one of them is granted is
        /// <c>CampaignRules</c>' answer, <c>CampaignRulesTests</c>). Said by the chapter's name and by the entry's own, so a
        /// set whose chapters were reordered would fail here rather than hand the Prism out a chapter late.
        /// </summary>
        [Fact]
        public void TheShippedPrismArrivesOnTheTowersFirstLevelAndNothingBeforeIt()
        {
            LevelSet set = ShippedSet();

            Assert.Equal("The Tower", set.PrismFrom);
            Assert.Equal(3, LevelSet.PRISM_CHARGES);

            int from = set.PrismFromIndex;
            Assert.Equal(20, from);
            Assert.Equal("The Tower", set.BlockName(from));
            Assert.Equal("Column", set.DisplayName(from));
            Assert.Equal(3, set.BlockNumber(from));
            Assert.Equal("The Coil", set.BlockName(from - 1));

            for (int index = 0; index < from; index++) Assert.Equal(0, set.PrismChargesAt(index));
            for (int index = from; index < set.Count; index++)
                Assert.Equal(LevelSet.PRISM_CHARGES, set.PrismChargesAt(index));
        }

        /// <summary>
        /// The Cut arrives in the Prism's chapter (#1269, #1273), the chapter of tall levels, and after that chapter's first
        /// level (#692): the Prism's card comes up there, and one level brings one new tool. It is Pagoda, entry 24
        /// (index 23), three levels into The Tower.
        /// </summary>
        [Fact]
        public void TheCutArrivesInThePrismsChapterAfterItsFirstLevel()
        {
            LevelSet set = ShippedSet();
            int lesson = set.CutLessonIndex;

            Assert.Equal(23, lesson);
            Assert.Equal("Pagoda", set.DisplayName(lesson));
            Assert.Equal(set.PrismFrom, set.BlockName(lesson));
            Assert.Equal(set.BlockNumber(set.PrismFromIndex), set.BlockNumber(lesson));
            Assert.True(lesson > set.PrismFromIndex, "the Cut arrives on the level the Prism does: two cards for two tools on one level");

            for (int index = 0; index < set.Count; index++)
            {
                Assert.Equal(index >= lesson ? 1 : 0, set.CutChargesAt(index));
                if (set.CutChargesAt(index) > 0) Assert.True(set.PrismChargesAt(index) > 0);
            }
        }

        /// <summary>
        /// The set hands both tools to every level of the Extras' chapters (they stand behind the whole campaign), which is
        /// what makes <c>CampaignRules</c>, and not the set, the one that decides what a session holds.
        /// </summary>
        [Fact]
        public void EveryUnfinishedChapterLevelHoldsBothToolsBySetPosition()
        {
            LevelSet set = ShippedSet();

            for (int index = set.CampaignCount; index < set.Count; index++)
            {
                Assert.True(set.IsExtra(index));
                Assert.Equal(LevelSet.PRISM_CHARGES, set.PrismChargesAt(index));
                Assert.Equal(1, set.CutChargesAt(index));
            }
        }

        /// <summary>
        /// A press takes a charge, whichever the power-up: the session's <c>Activate</c> spends before it acts, with no
        /// kind left out. Read as source, since the session cannot be built without a device.
        /// </summary>
        [Fact]
        public void EveryPressTakesACharge()
        {
            string source = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Shipped.LevelsDirectory)!, "Screens",
                "GameplayScreen.Powerups.cs"));

            int activate = source.IndexOf("internal void Activate(PowerupKind kind)");
            Assert.True(activate >= 0, "Activate was not found in GameplayScreen.Powerups.cs");

            int spend = source.IndexOf("_run.PowerupCharges[(int)kind]--;", activate);
            int firstCase = source.IndexOf("case PowerupKind.", activate);
            Assert.True(spend > activate && spend < firstCase, "Activate does not spend a charge before it acts");

            //And unconditionally: the statement stands on a line of its own, behind no "if" (the tool before the Prism was
            //spared by one)
            int lineStart = source.LastIndexOf('\n', spend) + 1;
            Assert.Equal("", source.Substring(lineStart, spend - lineStart).Trim());
        }

        [Fact]
        public void AnIndexOutsideTheSetGrantsNothing()
        {
            LevelSet set = ShippedSet();

            Assert.Equal(0, set.PrismChargesAt(-1));
            Assert.Equal(0, set.PrismChargesAt(set.Count));
            Assert.Equal(0, new LevelSet().PrismChargesAt(0));
        }

        [Fact]
        public void ASetWithNoChaptersGrantsNothing()
        {
            //A chapter's name means nothing where no entry names a block, so a set of loose levels is played as it
            //always was, even when it names a chapter nobody carries
            LevelSet set = new() { PrismFrom = "The Tower" };
            for (int i = 0; i < 45; i++) set.Levels.Add(new LevelSetEntry { File = $"l{i}.json", Name = $"L{i}" });

            Assert.Equal(-1, set.PrismFromIndex);
            for (int index = 0; index < set.Count; index++) Assert.Equal(0, set.PrismChargesAt(index));
        }

        private static LevelSet FourBlocksOfTwo(string prismFrom)
        {
            LevelSet set = new() { PrismFrom = prismFrom };
            foreach (string block in new[] { "A", "B", "C", "D" })
                for (int i = 0; i < 2; i++)
                    set.Levels.Add(new LevelSetEntry { File = $"{block}{i}.json", Name = $"{block}{i}", Block = block });

            return set;
        }

        private static int[] Prisms(LevelSet set)
        {
            var charges = new int[set.Count];
            for (int i = 0; i < charges.Length; i++) charges[i] = set.PrismChargesAt(i);
            return charges;
        }

        [Fact]
        public void AChapteredSetGrantsFromTheChapterItNames()
        {
            int three = LevelSet.PRISM_CHARGES;

            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, three, three }, Prisms(FourBlocksOfTwo("D")));
            //Named, not counted: the same blocks with another name grant from there
            Assert.Equal(new[] { 0, 0, three, three, three, three, three, three }, Prisms(FourBlocksOfTwo("B")));
            Assert.Equal(new[] { three, three, three, three, three, three, three, three }, Prisms(FourBlocksOfTwo("A")));
        }

        [Fact]
        public void AChapteredSetThatNamesNoPrismChapterGrantsNothing()
        {
            //The set's own rule is the name: a set that names none hands out no Prism, however many chapters it has
            LevelSet set = FourBlocksOfTwo(null);

            Assert.Equal(-1, set.PrismFromIndex);
            Assert.Equal(new int[8], Prisms(set));
        }

        [Fact]
        public void AChapterNoLevelCarriesGrantsNothingAndIsNoCountedNumber()
        {
            //A name that matches no block is not read as a number or a default: it grants nothing (Load refuses such a file,
            //LevelSetExtrasTests, so this is the in-memory set's answer)
            LevelSet set = FourBlocksOfTwo("4");

            Assert.Equal(-1, set.PrismFromIndex);
            Assert.Equal(new int[8], Prisms(set));
        }
    }
}
