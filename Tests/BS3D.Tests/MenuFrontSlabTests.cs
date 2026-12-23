using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The main menu's and Extras' resting slab holds its type over the brightest scene there can be (#1397). Those pages
    /// have no plate and no scrim, so the slab alone stands between the entry and a sunlit cloud; at the 7 % it once was,
    /// the teal entry measured under 1:1 there. The colours are read off <c>BS3DGame.Menu.cs</c> (the Game is
    /// net10.0-windows and not compiled here) and composited as Myra draws them, premultiplied.
    /// </summary>
    public class MenuFrontSlabTests
    {
        private const double LEAST_CONTRAST = 4.0;

        //The grey ramp's own neighbours stand about 20 apart (menu-look.md); an entry over a moving scene needs more
        private const double LEAST_HOVER_STEP = 30.0;

        [Theory]
        [InlineData("MENU_TEXT")]
        [InlineData("MENU_TEXT_NOTE")]
        public void An_entry_reads_on_the_front_slab_over_a_white_scene(string ink)
        {
            double contrast = Contrast(Ink(ink), OverWhite(Slab("MENU_FRONT_BUTTON")));
            Assert.True(contrast >= LEAST_CONTRAST, $"{ink} on MENU_FRONT_BUTTON over white: {contrast:0.00}:1");
        }

        /// <summary>
        /// Hover adds light and the rest only blocks it, so the step between them is smallest over a white scene.
        /// </summary>
        [Fact]
        public void The_hover_is_a_clear_step_above_the_front_slab_over_a_white_scene()
        {
            double step = OverWhite(Slab("MENU_BUTTON_OVER")).R - OverWhite(Slab("MENU_FRONT_BUTTON")).R;
            Assert.True(step >= LEAST_HOVER_STEP, $"MENU_BUTTON_OVER stands {step:0.0} grey levels over MENU_FRONT_BUTTON");
        }

        /// <summary>What this test exists to refuse, seen to be refused: the 7 % slab for both inks, and the shared grey for the teal.</summary>
        [Fact]
        public void The_slabs_the_type_was_lost_on_fail()
        {
            var hint = (0.0, 0.0, 0.0, 18.0);
            Assert.True(Contrast(Ink("MENU_TEXT"), OverWhite(hint)) < LEAST_CONTRAST);
            Assert.True(Contrast(Ink("MENU_TEXT_NOTE"), OverWhite(hint)) < LEAST_CONTRAST);
            Assert.True(Contrast(Ink("MENU_TEXT_NOTE"), OverWhite(Slab("MENU_BUTTON"))) < LEAST_CONTRAST);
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
