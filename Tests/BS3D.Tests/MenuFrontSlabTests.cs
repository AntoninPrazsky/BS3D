using BS3D.Screens;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The main menu's and Extras' resting slab and the shadow that carries their type (#1423): black at 15 %, the owner's figure
    /// (2026-12-24), taken for the view of the scene behind the menu once a soft dark shadow lies under the words. The slab
    /// is pinned, so nobody raises it for the contrast's sake or thins it further without asking him; the shadow is
    /// held to what it is there for, the type no harder to read over the brightest scene there can be than on the 40 % slab
    /// the two replaced, and to its look: even on every side, gone before its bitmap ends. The colours are read off
    /// <c>BS3DGame.Menu.cs</c> (the Game is net10.0-windows and not compiled here) and composited as Myra draws them,
    /// premultiplied; the shadow is the menu's own (<see cref="SoftShadow"/>).
    /// </summary>
    public class MenuFrontSlabTests
    {
        [Fact]
        public void The_front_slab_is_the_owners_black_at_15_percent()
        {
            Assert.Equal((0.0, 0.0, 0.0, 38.0), Slab("MENU_FRONT_BUTTON"));
            Assert.Equal(0.15, Slab("MENU_FRONT_BUTTON").A / 255.0, 2);
        }

        //The shadow's reach in pixels at 720, 1080, 1440 and 2160 lines
        public static TheoryData<int> Reaches => new() { 7, 11, 15, 22 };

        /// <summary>
        /// Over pure white, what a stem of the type stands on 2 to 5 pixels off it at 1080 lines (the shadow's reach being 11) is
        /// no brighter than the 40 % slab left it, and gives the contrast the document states.
        /// </summary>
        [Theory]
        [InlineData("MENU_TEXT", 11, 3.6)]
        [InlineData("MENU_TEXT", 22, 3.6)]
        [InlineData("MENU_TEXT_NOTE", 11, 2.5)]
        public void Over_a_white_scene_the_shadow_leaves_what_the_document_says(string ink, int reach, double stated)
        {
            (byte[] shadow, int width, int height, int left, int stem) = StemShadow(reach);
            (double R, double G, double B) slab = OverWhite(Slab("MENU_FRONT_BUTTON"));
            var off = new List<double>();
            for (int d = (int)Math.Round(2 * reach / 11.0); d <= (int)Math.Round(5 * reach / 11.0); d++)
                off.Add(slab.R * (1 - shadow[height / 2 * width + left + stem - 1 + d] / 255.0));

            double seen = off.OrderBy(v => v).ElementAt(off.Count / 2);
            Assert.True(seen < 255 * 0.60, $"over white the letters stand on {seen:0} of 255, brighter than the 153 a 40 % slab left them");
            Assert.InRange(Contrast(Ink(ink), (seen, seen, seen)), stated - 0.25, stated + 0.25);
        }

        /// <summary>No box: the shadow meets every edge of the bitmap it is drawn in with next to nothing, and is the same on the left as
        /// on the right and over the letter as under it.</summary>
        [Theory]
        [MemberData(nameof(Reaches))]
        public void The_shadow_is_even_and_gone_before_its_bitmap_ends(int reach)
        {
            (byte[] shadow, int width, int height, _, _) = StemShadow(reach);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int here = shadow[y * width + x];
                    if (x == 0 || y == 0) Assert.True(here <= 3, $"{here} of 255 at the bitmap's edge ({x}, {y}): a line a player sees");
                    Assert.InRange(here - shadow[y * width + width - 1 - x], -1, 1);
                    Assert.InRange(here - shadow[(height - 1 - y) * width + x], -1, 1);
                }
        }

        /// <summary>The shadow fits the slab on every side, so no slab cuts it and the column needs no wider padding for it.</summary>
        [Fact]
        public void The_shadow_stays_inside_the_slabs_padding() =>
            Assert.InRange(FrontColumn.SHADOW_REACH, 1, Math.Min(FrontColumn.PADDING_X, FrontColumn.PADDING_Y));

        /// <summary>
        /// Every entry of both pages stands on the shadow: the host has one way to make a front-end entry's words, and the pages
        /// add no entry made another way. Read off the source, as <see cref="FrontColumnTests"/> reads the cut.
        /// </summary>
        [Fact]
        public void Every_entry_of_both_pages_has_the_shadow_under_its_words()
        {
            string host = Repository.Code("Game", "BS3DGame.Menu.cs");
            Assert.Matches(@"Label FrontEndWords\(string text\) => EntryWords\(new Screens\.ShadowedLabel\(FrontEndShadow\(\), _menuFontFrontShadow\), text\);", host);
            Assert.Matches(@"FrontEndShadow\(\) => new\(FontSystemEffect\.Blurry,\s*Scaled\(Screens\.FrontColumn\.SHADOW_REACH\), Point\.Zero, Color\.Black\);", host);
            Assert.Matches(@"SoftShadow\.Soften\(coverage, size\.X, size\.Y, options\.EffectAmount\)", host);

            //Both of the shadow's faces blur by SoftShadow and not by the library, whose blur draws an upright line beside every word
            Assert.Equal(2, Regex.Matches(host, @"_menuFontSystem(Prompt)?Shadow = LoadEmbeddedFont\([^;]*GlyphRenderer = ShadowGlyph").Count);

            //And the shadow lies centred on its letters: the library hangs a blurred glyph its reach right of them and under them
            //(one rule for every effect that grows a glyph's bitmap, the blur's among them; ResultOutlineTests holds the stroke's side of it)
            Assert.Matches(@"_style\.Effect != FontSystemEffect\.None\) at -= new Vector2\(_style\.Amount\);", Repository.Code("Game", "Screens", "TextBacking.cs"));

            //Both forms of an entry, and the key of the one that has a key
            Assert.Equal(2, Regex.Matches(host, @"return AsFrontEndEntry\(").Count);
            Assert.Equal(2, Regex.Matches(host, @"[Ll]abel = FrontEndWords\(text\);").Count);
            Assert.Single(Regex.Matches(host, @"prompt\.Backing = new Screens\.TextBacking\(FrontEndShadow\(\), _menuFontPromptShadow\);"));

            foreach ((string file, int entries) in new[] { ("MainMenuPage.cs", 8), ("ExtrasPage.cs", 7) })
            {
                MatchCollection added = Regex.Matches(Repository.Code("Game", "Screens", file), @"column\.Widgets\.Add\((?!_qualityNotice)(.*)");
                Assert.Equal(entries, added.Count);
                Assert.All(added, a => Assert.Matches(@"^(Game\.)?FrontEndEntry\(|^Game\.NoteEntry\(""extras"", frontEnd: true\)", a.Groups[1].Value));
            }

            Assert.Matches(@"frontEnd\s*\? FrontEndEntry\(NOTE_ENTRY,", Repository.Code("Game", "BS3DGame.Note.cs"));
        }

        //The shadow of an upright stem of the type (Anton's are about 9 by 36 pixels at 1080 lines, where the reach is 11), as the
        //font system hands SoftShadow a letter: its coverage with the reach clear round it
        private static (byte[] Shadow, int Width, int Height, int Left, int Stem) StemShadow(int reach)
        {
            int stem = (int)Math.Round(9 * reach / 11.0), tall = (int)Math.Round(36 * reach / 11.0);
            int width = stem + 2 * reach, height = tall + 2 * reach;
            var coverage = new byte[width * height];
            for (int y = reach; y < reach + tall; y++)
                for (int x = reach; x < reach + stem; x++) coverage[y * width + x] = 255;

            SoftShadow.Soften(coverage, width, height, reach);
            return (coverage, width, height, reach, stem);
        }

        private static (double R, double G, double B) OverWhite((double R, double G, double B, double A) slab)
        {
            double through = 255.0 - slab.A;
            return (slab.R + through, slab.G + through, slab.B + through);
        }

        //WCAG 2's contrast ratio of two display-space colours
        private static double Contrast((double R, double G, double B) one, (double R, double G, double B) other)
        {
            double a = Luminance(one), b = Luminance(other);
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        private static double Luminance((double R, double G, double B) c) =>
            0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

        private static double Linear(double channel)
        {
            double c = channel / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private static (double R, double G, double B) Ink(string name)
        {
            double[] c = HostColour(name, 3);
            return (c[0], c[1], c[2]);
        }

        private static (double R, double G, double B, double A) Slab(string name)
        {
            double[] c = HostColour(name, 4);
            return (c[0], c[1], c[2], c[3]);
        }

        private static double[] HostColour(string name, int channels)
        {
            string source = File.ReadAllText(Path.Combine(Repository.Find("Game", "Screens"), "..", "BS3DGame.Menu.cs"));
            Match match = Regex.Match(source, $@"\bColor\s+{name}\s*=\s*new\(([0-9,\s]+)\)\s*;");
            Assert.True(match.Success, $"BS3DGame.Menu.cs declares no Color {name} = new(...); update this test with the host.");
            string[] parts = match.Groups[1].Value.Split(',');
            Assert.Equal(channels, parts.Length);
            return Array.ConvertAll(parts, p => double.Parse(p, CultureInfo.InvariantCulture));
        }
    }
}
