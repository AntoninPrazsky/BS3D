using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The main menu's and Extras' resting slab (#1397): black at 40 %, the owner's figure (2026-12-23), taken for the view of the
    /// scene behind the menu at the price of the type's contrast. Pinned, so nobody raises it for the contrast's sake or
    /// thins it further without asking him; and what it leaves the two inks over the brightest scene there can be is held to
    /// the figures <c>docs/game-shell/menu-look.md</c> states. The colours are read off <c>BS3DGame.Menu.cs</c> (the Game is
    /// net10.0-windows and not compiled here) and composited as Myra draws them, premultiplied.
    /// </summary>
    public class MenuFrontSlabTests
    {
        [Fact]
        public void The_front_slab_is_the_owners_black_at_40_percent()
        {
            Assert.Equal((0.0, 0.0, 0.0, 102.0), Slab("MENU_FRONT_BUTTON"));
            Assert.Equal(0.40, Slab("MENU_FRONT_BUTTON").A / 255.0, 3);
        }

        /// <summary>The least contrast there is, over pure white, as the document states it: a changed ink or slab changes it.</summary>
        [Theory]
        [InlineData("MENU_TEXT", 2.6)]
        [InlineData("MENU_TEXT_NOTE", 1.8)]
        public void Over_a_white_scene_the_front_slab_leaves_what_the_document_says(string ink, double stated)
        {
            Assert.Equal(stated, Contrast(Ink(ink), OverWhite(Slab("MENU_FRONT_BUTTON"))), 1);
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
