using BS3D.Screens;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The main menu's and Extras' slabs are as wide as the page's longest entry needs, all of them one width (#1397, the
    /// owner: "the background's width should be set by the longest text"). The cut the pages run (<see cref="FrontColumn.Cut"/>)
    /// is run here over entries that are plain numbers; that both pages run it, over their whole column, is read off their
    /// source, since a page is a Myra tree no test can construct.
    /// </summary>
    public class FrontColumnTests
    {
        private const int PADDING = 23;

        private sealed class Entry
        {
            public int Words, Width;
        }

        //The words' widths in pixels at 1920x1080, the longest first, last and in the middle, and a column of one
        public static TheoryData<int[], int> Columns => new()
        {
            { new[] { 148, 172, 170, 89, 118, 63, 82, 56 }, 148 },
            { new[] { 271, 165, 163, 122, 87, 288, 164 }, 0 },
            { new[] { 271, 165, 163, 122, 87, 164 }, 0 },
            { new[] { 40, 60, 90 }, 0 },
            { new[] { 70 }, 0 },
            //An entry that may come to say more than anything standing now
            { new[] { 100, 110 }, 150 },
        };

        [Theory]
        [MemberData(nameof(Columns))]
        public void Every_slab_is_one_width_and_no_wider_than_the_longest_words_need(int[] words, int others)
        {
            List<Entry> entries = words.Select(w => new Entry { Words = w, Width = 480 }).ToList();
            int width = FrontColumn.Cut(entries, others, PADDING, e => e.Words, (e, w) => e.Width = w);

            Assert.All(entries, e => Assert.Equal(width, e.Width));
            Assert.All(entries, e => Assert.True(e.Width >= e.Words + 2 * PADDING, $"{e.Words} px of words are cut by a slab of {e.Width}"));
            Assert.Equal(Math.Max(words.Max(), others) + 2 * PADDING, width);
        }

        [Theory]
        [InlineData("MainMenuPage.cs", "Game.CutToLongestWords(column, NEW_GAME, CONTINUE);")]
        [InlineData("ExtrasPage.cs", "Game.CutToLongestWords(column);")]
        public void Both_pages_cut_their_column_once_its_last_entry_is_in(string file, string call)
        {
            string page = Repository.Code(Repository.Find("Game", "Screens", file));
            int cut = page.IndexOf(call, StringComparison.Ordinal);
            int last = page.LastIndexOf("FrontEndEntry(", StringComparison.Ordinal);

            Assert.True(last >= 0, $"{file} adds no front-end entry; update this test with the page.");
            Assert.True(cut >= 0, $"{file} does not cut its slabs to its longest words: no {call}");
            Assert.True(cut > last, $"{file} adds an entry after its column is cut, which keeps the menu's full width.");
        }

        /// <summary>
        /// The first entry's label is written by the page's Refresh while the tree stands, so the cut has to be told every word
        /// it may be given: a third one would change what the column needs without changing its width.
        /// </summary>
        [Fact]
        public void The_first_entry_says_nothing_the_cut_was_not_told()
        {
            string page = Repository.Code(Repository.Find("Game", "Screens", "MainMenuPage.cs"));
            MatchCollection writes = Regex.Matches(page, @"_firstLabel\.Text\s*=\s*([^;]+);");

            Assert.Single(writes);
            Assert.EndsWith("? CONTINUE : NEW_GAME", writes[0].Groups[1].Value);
        }
    }
}
