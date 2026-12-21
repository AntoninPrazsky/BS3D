using Prazsky.BS3D.Levels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The level set's two parts (#1387, the owner's ruling of 2026-12-19): a campaign, and behind it the Extras' unfinished
    /// chapters, named by <see cref="LevelSet.Extras"/>, with the Prism's chapter named by <see cref="LevelSet.PrismFrom"/>.
    /// What the queries over the parts answer on a small set built in memory and passed through <see cref="LevelSet.Save"/>
    /// and <see cref="LevelSet.Load"/> (the file's own words are what the game reads), every file <see cref="LevelSet.Load"/>
    /// refuses and what each refusal says, and the shipped set's own shape: seventy and seventy, seven chapters and seven.
    /// </summary>
    public sealed class LevelSetExtrasTests : IDisposable
    {
        private readonly TempDirectory _temp = new();

        public void Dispose() => _temp.Dispose();

        private static LevelSetEntry Entry(string block, int number, int? minStars = null, string teaches = null) => new()
        {
            File = $"{block}{number}.json",
            Name = $"{block}{number}",
            Block = block,
            MinStars = minStars,
            Teaches = teaches,
        };

        /// <summary>
        /// A set whose parts have unequal sizes, so that no count can be right by being the same as another: a campaign of A
        /// (3 levels) and B (2), five entries; the Extras X (2), Y (3) and Z (1), six; eleven in all, the Prism from B's first
        /// level (index 3) and the Cut taught on B's second (index 4).
        /// </summary>
        private static LevelSet Valid() => new()
        {
            Name = "Test",
            Extras = ["X", "Y", "Z"],
            PrismFrom = "B",
            Levels =
            [
                Entry("A", 0), Entry("A", 1, minStars: 1), Entry("A", 2, minStars: 2),
                Entry("B", 0, minStars: 3), Entry("B", 1, minStars: 4, teaches: LevelSet.TEACHES_CUT),
                Entry("X", 0), Entry("X", 1),
                Entry("Y", 0), Entry("Y", 1), Entry("Y", 2),
                Entry("Z", 0),
            ],
        };

        private string PathFor() => _temp.File(Guid.NewGuid().ToString("N") + ".json");

        private LevelSet RoundTrip(LevelSet set)
        {
            string path = PathFor();
            set.Save(path);
            return LevelSet.Load(path);
        }

        private string RefusalOf(Action<LevelSet> spoil)
        {
            LevelSet set = Valid();
            spoil(set);

            string path = PathFor();
            set.Save(path);

            InvalidDataException refused = Assert.Throws<InvalidDataException>(() => LevelSet.Load(path));
            return refused.Message;
        }

        [Fact]
        public void The_two_parts_are_counted_as_the_file_says_after_a_save_and_a_load()
        {
            LevelSet set = RoundTrip(Valid());

            Assert.Equal(11, set.Count);
            Assert.Equal(5, set.CampaignCount);
            Assert.Equal(5, set.BlockCount);
            Assert.Equal(2, set.CampaignBlockCount);
            Assert.Equal(new[] { "X", "Y", "Z" }, set.Extras);
            Assert.Equal("B", set.PrismFrom);
            Assert.Equal(3, set.PrismFromIndex);
        }

        [Fact]
        public void IsExtra_is_the_entrys_own_block_and_false_outside_the_set()
        {
            LevelSet set = RoundTrip(Valid());

            Assert.Equal(Enumerable.Repeat(false, 5).Concat(Enumerable.Repeat(true, 6)).ToArray(), Enumerable.Range(0, 11).Select(set.IsExtra).ToArray());
            Assert.False(set.IsExtra(-1));
            Assert.False(set.IsExtra(11));
            Assert.False(new LevelSet().IsExtra(0));
        }

        [Fact]
        public void A_level_is_numbered_and_followed_inside_its_own_part()
        {
            LevelSet set = RoundTrip(Valid());

            int[] firsts = new int[11], counts = new int[11];
            for (int i = 0; i < 11; i++) set.PartRange(i, out firsts[i], out counts[i]);

            Assert.Equal(new[] { 0, 0, 0, 0, 0, 5, 5, 5, 5, 5, 5 }, firsts);
            Assert.Equal(new[] { 5, 5, 5, 5, 5, 6, 6, 6, 6, 6, 6 }, counts);
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 0, 1, 2, 3, 4, 5 }, Enumerable.Range(0, 11).Select(set.PlaceInPart).ToArray());

            //The campaign's last level and the set's last have no next, and every other has: the campaign's last is followed in the
            //set by an Extras level, and that is no next level
            Assert.Equal(new[] { true, true, true, true, false, true, true, true, true, true, false }, Enumerable.Range(0, 11).Select(set.HasNextInPart).ToArray());
            Assert.False(set.HasNextInPart(-1));
            Assert.False(set.HasNextInPart(11));

            Assert.Equal(new[] { 1, 1, 1, 2, 2, 1, 1, 2, 2, 2, 3 }, Enumerable.Range(0, 11).Select(set.BlockNumberInPart).ToArray());
            Assert.Equal(new[] { 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3 }, Enumerable.Range(0, 11).Select(set.BlockCountInPart).ToArray());
        }

        [Fact]
        public void Each_part_hands_the_tools_by_the_sets_own_position()
        {
            LevelSet set = RoundTrip(Valid());

            //What the SET grants: from B's first level for the Prism and from B's second for the Cut, and the Extras behind
            //them have both (CampaignRules decides what a session holds)
            Assert.Equal(new[] { 0, 0, 0, 3, 3, 3, 3, 3, 3, 3, 3 }, Enumerable.Range(0, 11).Select(set.PrismChargesAt).ToArray());
            Assert.Equal(4, set.CutLessonIndex);
            Assert.Equal(new[] { 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1 }, Enumerable.Range(0, 11).Select(set.CutChargesAt).ToArray());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_set_that_names_no_extras_is_all_campaign(bool emptyList)
        {
            LevelSet set = Valid();
            set.Extras = emptyList ? [] : null;
            string path = PathFor();
            set.Save(path);
            LevelSet loaded = LevelSet.Load(path);

            Assert.Equal(11, loaded.CampaignCount);
            Assert.Equal(loaded.BlockCount, loaded.CampaignBlockCount);
            Assert.DoesNotContain(Enumerable.Range(0, 11), loaded.IsExtra);

            for (int i = 0; i < 11; i++)
            {
                loaded.PartRange(i, out int first, out int count);
                Assert.Equal((0, 11), (first, count));
                Assert.Equal(i, loaded.PlaceInPart(i));
                Assert.Equal(i < 10, loaded.HasNextInPart(i));
                Assert.Equal(loaded.BlockNumber(i), loaded.BlockNumberInPart(i));
                Assert.Equal(loaded.BlockCount, loaded.BlockCountInPart(i));
            }
        }

        [Fact]
        public void The_file_names_extras_and_prismFrom_only_where_the_set_does()
        {
            string with = PathFor(), without = PathFor();
            LevelSet plain = Valid();
            plain.Extras = null;
            plain.PrismFrom = null;

            Valid().Save(with);
            plain.Save(without);

            string full = File.ReadAllText(with), bare = File.ReadAllText(without);
            Assert.Contains("\"extras\"", full);
            Assert.Contains("\"prismFrom\": \"B\"", full);
            Assert.DoesNotContain("extras", bare);
            Assert.DoesNotContain("prismFrom", bare);

            //And a file of the old shape, with neither, is the whole campaign and hands out no Prism
            LevelSet old = LevelSet.Load(without);
            Assert.Null(old.Extras);
            Assert.Null(old.PrismFrom);
            Assert.Equal(11, old.CampaignCount);
            Assert.Equal(-1, old.PrismFromIndex);
            Assert.Equal(0, old.PrismChargesAt(10));
        }

        [Fact]
        public void The_valid_set_the_refusals_below_spoil_one_way_each_loads()
        {
            Assert.Equal(11, LevelSet.Load(WrittenValid()).Count);

            //An Extras entry with a price of zero is an entry with no price, which is what it is told to carry
            LevelSet zero = Valid();
            zero.Levels[6].MinStars = 0;
            Assert.Equal(11, RoundTrip(zero).Count);
        }

        private string WrittenValid()
        {
            string path = PathFor();
            Valid().Save(path);
            return path;
        }

        [Fact]
        public void An_extras_name_no_level_carries_is_refused_and_named()
        {
            string message = RefusalOf(set => set.Extras.Add("Nowhere"));

            Assert.Contains("\"extras\"", message);
            Assert.Contains("'Nowhere'", message);
            Assert.Contains("no level is in", message);
        }

        [Fact]
        public void An_extras_name_given_twice_is_refused_and_named()
        {
            string message = RefusalOf(set => set.Extras.Add("Y"));

            Assert.Contains("\"extras\"", message);
            Assert.Contains("'Y' twice", message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void An_empty_extras_name_is_refused(string name)
        {
            string message = RefusalOf(set => set.Extras.Add(name));

            Assert.Contains("\"extras\"", message);
            Assert.Contains("empty block", message);
        }

        [Fact]
        public void A_set_whose_every_block_is_extras_has_no_campaign_and_is_refused()
        {
            string message = RefusalOf(set => set.Extras = ["A", "B", "X", "Y", "Z"]);

            Assert.Contains("every block is in \"extras\"", message);
            Assert.Contains("no campaign", message);
        }

        [Fact]
        public void A_campaign_level_behind_an_extras_one_is_refused_and_named()
        {
            //Only X is Extras, so Y and Z stand in the campaign after it: the campaign is a prefix
            string message = RefusalOf(set => set.Extras = ["X"]);

            Assert.Contains("level 8", message);
            Assert.Contains("'Y0.json'", message);
            Assert.Contains("is in the campaign but follows the Extras block 'X'", message);
        }

        [Fact]
        public void An_extras_level_with_a_price_is_refused_and_named()
        {
            string message = RefusalOf(set => set.Levels[6].MinStars = 3);

            Assert.Contains("level 7", message);
            Assert.Contains("'X1.json'", message);
            Assert.Contains("is in an Extras block and unlocks at 3 stars", message);
            Assert.Contains("always open", message);
        }

        [Fact]
        public void An_extras_level_that_teaches_is_refused_and_named()
        {
            //The lesson level is the campaign's: moved to an unfinished chapter it would take the Cut out of the campaign
            string message = RefusalOf(set =>
            {
                set.Levels[4].Teaches = null;
                set.Levels[6].Teaches = LevelSet.TEACHES_CUT;
            });

            Assert.Contains("level 7", message);
            Assert.Contains("'X1.json'", message);
            Assert.Contains("is in an Extras block and teaches 'cut'", message);
            Assert.Contains("lesson level is in the campaign", message);
        }

        [Fact]
        public void A_prismFrom_no_level_carries_is_refused_and_named()
        {
            string message = RefusalOf(set => set.PrismFrom = "Nowhere");

            Assert.Contains("\"prismFrom\"", message);
            Assert.Contains("'Nowhere'", message);
            Assert.Contains("no level is in", message);
        }

        [Fact]
        public void A_prismFrom_that_names_an_extras_block_is_refused_and_named()
        {
            string message = RefusalOf(set => set.PrismFrom = "Y");

            Assert.Contains("\"prismFrom\"", message);
            Assert.Contains("the Extras block 'Y'", message);
            Assert.Contains("the Prism arrives in the campaign", message);
        }

        #region The shipped set

        private static LevelSet ShippedSet() => LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));

        private static readonly string[] CAMPAIGN_BLOCKS =
            ["The Meadow", "The Coil", "The Tower", "The Silhouettes", "The Reveal", "The Big Top", "The Arcade"];

        private static readonly string[] EXTRAS_BLOCKS =
            ["The Gallery", "The Quarry", "The Grid", "The Nebula", "The Eruption", "The Spectrum", "The Mirage"];

        private static List<string> BlocksOf(LevelSet set, int from, int count)
        {
            var names = new List<string>();
            for (int i = from; i < from + count; i++)
                if (names.Count == 0 || names[^1] != set.BlockName(i)) names.Add(set.BlockName(i));

            return names;
        }

        [Fact]
        public void The_shipped_set_is_seventy_levels_in_seven_chapters_and_seventy_more_in_seven()
        {
            LevelSet set = ShippedSet();

            Assert.Equal(140, set.Count);
            Assert.Equal(70, set.CampaignCount);
            Assert.Equal(70, set.Count - set.CampaignCount);
            Assert.Equal(14, set.BlockCount);
            Assert.Equal(7, set.CampaignBlockCount);

            Assert.Equal(CAMPAIGN_BLOCKS, BlocksOf(set, 0, set.CampaignCount));
            Assert.Equal(EXTRAS_BLOCKS, BlocksOf(set, set.CampaignCount, set.Count - set.CampaignCount));
            Assert.Equal(EXTRAS_BLOCKS, set.Extras);
            Assert.Equal("The Tower", set.PrismFrom);
        }

        [Fact]
        public void Every_shipped_chapter_of_either_part_is_ten_levels()
        {
            LevelSet set = ShippedSet();

            for (int index = 0; index < set.Count; index += 10)
            {
                set.BlockRange(index, out int first, out int last);
                Assert.True(first == index && last == index + 9, $"'{set.BlockName(index)}' runs {first} to {last}, not {index} to {index + 9}");
            }

            for (int index = 0; index < set.CampaignCount; index += 10)
                Assert.False(set.IsExtra(index), $"'{set.BlockName(index)}' is in the campaign");
        }

        [Fact]
        public void The_shipped_campaign_ends_on_Weave_and_the_Extras_begin_on_Heart_and_end_on_Cairn()
        {
            LevelSet set = ShippedSet();

            Assert.Equal("Weave", set.DisplayName(set.CampaignCount - 1));
            Assert.Equal("The Arcade", set.BlockName(set.CampaignCount - 1));
            Assert.False(set.HasNextInPart(set.CampaignCount - 1));
            Assert.False(set.IsExtra(set.CampaignCount - 1));

            Assert.Equal("Heart", set.DisplayName(set.CampaignCount));
            Assert.Equal("Smiley", set.DisplayName(set.CampaignCount + 1));
            Assert.True(set.IsExtra(set.CampaignCount));
            Assert.Equal("Cairn", set.DisplayName(set.Count - 1));
            Assert.False(set.HasNextInPart(set.Count - 1));

            //A level is numbered 1 to 70 in each part, and the Extras are chapters 1 to 7 of their own
            Assert.Equal(0, set.PlaceInPart(set.CampaignCount));
            Assert.Equal(69, set.PlaceInPart(set.Count - 1));
            Assert.Equal((1, 7), (set.BlockNumberInPart(set.CampaignCount), set.BlockCountInPart(set.CampaignCount)));
            Assert.Equal((7, 7), (set.BlockNumberInPart(set.Count - 1), set.BlockCountInPart(set.Count - 1)));
            Assert.Equal((7, 7), (set.BlockNumberInPart(set.CampaignCount - 1), set.BlockCountInPart(set.CampaignCount - 1)));
        }

        [Fact]
        public void No_shipped_Extras_level_carries_a_price_or_a_lesson_and_the_Cut_is_taught_in_the_campaign()
        {
            LevelSet set = ShippedSet();

            for (int index = set.CampaignCount; index < set.Count; index++)
            {
                LevelSetEntry entry = set.Levels[index];
                Assert.True(entry.MinStars is null or 0, $"'{entry.Name}' unlocks at {entry.MinStars} stars");
                Assert.Null(entry.Teaches);
            }

            Assert.InRange(set.CutLessonIndex, 0, set.CampaignCount - 1);
            Assert.Equal("Pagoda", set.DisplayName(set.CutLessonIndex));
        }

        #endregion
    }
}
