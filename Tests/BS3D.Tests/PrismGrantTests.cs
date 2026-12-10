using Prazsky.BS3D.Levels;
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Which levels come with the Prism (#1273), and how many: <see cref="LevelSet.PRISM_CHARGES"/> from the fourth chapter
    /// on, the Tower, the first whose levels are tall (the owner's ruling of 2026-11-30), none before it. A rule of the
    /// campaign's shape (<see cref="LevelSet.PrismChargesAt"/>) rather than a field of each level file, so what is checked
    /// here is the shape: the shipped set's own boundary, and that a set with no chapters, or an index outside the set,
    /// grants nothing. And that every press of a power-up takes a charge: the tool that stood on E before the Prism took
    /// none.
    /// </summary>
    public class PrismGrantTests
    {
        private static LevelSet ShippedSet() =>
            LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));

        [Fact]
        public void TheShippedFirstThreeChaptersHaveNoPrismAndEveryLevelAfterThemHasThree()
        {
            LevelSet set = ShippedSet();

            //The Meadow, the Gallery and the Coil are ten levels each; the Tower opens the fourth chapter
            set.BlockRange(20, out _, out int lastOfThird);
            Assert.Equal(29, lastOfThird);
            Assert.Equal(3, LevelSet.PRISM_CHARGES);

            for (int index = 0; index <= lastOfThird; index++) Assert.Equal(0, set.PrismChargesAt(index));
            for (int index = lastOfThird + 1; index < set.Count; index++)
                Assert.Equal(LevelSet.PRISM_CHARGES, set.PrismChargesAt(index));
        }

        /// <summary>
        /// The Cut arrives in the Prism's chapter (#1269, #1273), the chapter of tall levels, and after that chapter's first
        /// level (#692): the Prism's card comes up there, and one level brings one new tool.
        /// </summary>
        [Fact]
        public void TheCutArrivesInThePrismsChapterAfterItsFirstLevel()
        {
            LevelSet set = ShippedSet();
            int lesson = set.CutLessonIndex;

            Assert.Equal(LevelSet.PRISM_FROM_BLOCK, set.BlockNumber(lesson));
            set.BlockRange(lesson, out int first, out _);
            Assert.True(lesson > first, "the Cut arrives on the level the Prism does: two cards for two tools on one level");

            for (int index = 0; index < set.Count; index++)
                if (set.CutChargesAt(index) > 0) Assert.True(set.PrismChargesAt(index) > 0);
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
            //"The fourth chapter" means nothing where no entry names a block, so a set of loose levels is played as it
            //always was
            LevelSet set = new();
            for (int i = 0; i < 45; i++) set.Levels.Add(new LevelSetEntry { File = $"l{i}.json", Name = $"L{i}" });

            for (int index = 0; index < set.Count; index++) Assert.Equal(0, set.PrismChargesAt(index));
        }

        [Fact]
        public void AChapteredSetOfFourBlocksGrantsFromTheFourth()
        {
            LevelSet set = new();
            foreach (string block in new[] { "A", "B", "C", "D" })
                for (int i = 0; i < 2; i++)
                    set.Levels.Add(new LevelSetEntry { File = $"{block}{i}.json", Name = $"{block}{i}", Block = block });

            int three = LevelSet.PRISM_CHARGES;
            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, three, three }, new[]
            {
                set.PrismChargesAt(0), set.PrismChargesAt(1), set.PrismChargesAt(2), set.PrismChargesAt(3),
                set.PrismChargesAt(4), set.PrismChargesAt(5), set.PrismChargesAt(6), set.PrismChargesAt(7),
            });
        }
    }
}
