using BS3D.Screens;
using System;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What the About page says (#807): its copy set by the typesetting rules (#806), and every credit the page carried
    /// before it was split still on it — a shorter page was the point, and a library, a licence or a tool quietly dropped
    /// on the way would be the one thing a reader of the old page could not see was gone. Read off
    /// <c>AboutCopy.Pages</c>, which is what <c>AboutPage</c> draws block by block (and throws on a block it cannot set),
    /// so a credit list, the privacy list or the player taken off a page is taken out of what these tests read.
    /// </summary>
    public class AboutCopyTests
    {
        //The game's title as the page inserts it (BS3DGame.GAME_TITLE, which this project does not compile)
        private const string TITLE = "Bubble Shooter 3D";

        /// <summary>
        /// Every credit the two-column page of #463 named, as it named them — the libraries with their versions, the
        /// typefaces and their licence, the model that wrote the code and the tools that generated the rest.
        /// </summary>
        public static TheoryData<string> Credits => new()
        {
            ".NET 10", "MonoGame 3.8.6.1", "DirectX 11", "BepuPhysics 2.5", "Myra", "FontStashSharp", "NVorbis",
            "Anton", "Inter", "PromptFont", "SIL OFL 1.1",
            "Claude", "Anthropic", "Claude Code", "ACE Music V1 Flash", "ACE-Step 1.5", "Stable Audio 3", "Z-Image-Turbo", "RealESRGAN", "Gemma",
            "nomic-embed",
        };

        //The three builds by name: a public test method cannot take the internal enum
        public static TheoryData<string> Builds => new(Enum.GetNames<AboutCopy.Build>());

        private static AboutCopy.Build Parse(string build) => Enum.Parse<AboutCopy.Build>(build);

        [Theory]
        [MemberData(nameof(Builds))]
        public void Every_string_is_set_by_the_rules(string build)
        {
            int checkedStrings = 0;

            foreach (string text in AboutCopy.Copy(TITLE, Parse(build)))
            {
                Assert.Null(CopyRules.Fault(text) is { } fault ? $"'{text}': {fault}" : null);
                checkedStrings++;
            }

            //Five names, five blocks of prose, the address and two credit lists: an accessor that came back short would pass the loop
            Assert.True(checkedStrings >= 11 + 2 * (AboutCopy.Libraries(Parse(build)).Length + AboutCopy.GENERATED.Length),
                $"only {checkedStrings} strings came back from AboutCopy.Copy");
        }

        [Theory]
        [MemberData(nameof(Credits))]
        public void No_credit_is_dropped(string credit)
        {
            //Every build keeps every credit, but DirectX 11 is the Windows build's alone (#1081): the Pi's and the phone's
            //name the API they draw through, which Each_build_names_its_own_graphics_API holds
            foreach (AboutCopy.Build build in Enum.GetValues<AboutCopy.Build>())
            {
                if (credit == "DirectX 11" && build != AboutCopy.Build.Windows) continue;

                //A tie is drawn as a space, so the page says "MonoGame 3.8.6.1" whichever of the two holds it together
                string page = string.Join("\n", AboutCopy.Copy(TITLE, build)).Replace(SpaceWrap.TIE, ' ');

                Assert.True(page.Contains(credit, StringComparison.Ordinal), $"the {build} build's About has no '{credit}'");
            }
        }

        [Theory]
        [InlineData("Windows", "MonoGame 3.8.6.1 (DirectX 11)", "OpenGL|SDL|OpenAL")]
        [InlineData("Linux", "MonoGame 3.8.6.1 (OpenGL)|SDL 2|OpenAL Soft", "DirectX|OpenGL ES")]
        [InlineData("Android", "MonoGame 3.8.6.1 (OpenGL ES)|OpenAL Soft", "DirectX|SDL")]
        public void Each_build_names_its_own_graphics_API(string build, string named, string absent)
        {
            //#1081: About said DirectX 11 on the Pi and the phone, which draw through OpenGL and OpenGL ES, and named
            //neither of the native libraries those two packages carry (SDL on the Pi, OpenAL Soft on both)
            string page = string.Join("\n", AboutCopy.Copy(TITLE, Parse(build))).Replace(SpaceWrap.TIE, ' ');

            foreach (string name in named.Split('|')) Assert.True(page.Contains(name, StringComparison.Ordinal), $"the {build} build's About has no '{name}'");
            foreach (string name in absent.Split('|')) Assert.False(page.Contains(name, StringComparison.Ordinal), $"the {build} build's About names '{name}'");
        }

        [Theory]
        [MemberData(nameof(Builds))]
        public void A_version_is_tied_to_its_name(string build)
        {
            //"Typesetting" in docs/game-shell/menu-look.md: a name keeps its version on its line. A credit list's name never
            //breaks today, but a role does, and the licence sits in one
            string api = AboutCopy.GraphicsApi(Parse(build));
            string[] tied =
            {
                "MonoGame\u00A03.8.6.1", api, "BepuPhysics\u00A02.5", "SIL\u00A0OFL\u00A01.1", "ACE\u00A0Music\u00A0V1\u00A0Flash", "ACE-Step\u00A01.5",
                "Stable\u00A0Audio\u00A03", ".NET\u00A010",
            };
            string page = string.Join("\n", AboutCopy.Copy(TITLE, Parse(build)));

            foreach (string name in tied) Assert.Contains(name, page);
        }

        [Fact]
        public void Every_page_has_a_name()
        {
            AboutCopy.Page[] pages = AboutCopy.Pages(TITLE);

            Assert.Equal(5, pages.Length);
            Assert.All(pages, page => Assert.False(string.IsNullOrWhiteSpace(page.Title)));
            Assert.Equal(pages.Length, pages.Select(page => page.Title).Distinct().Count());
        }

        [Fact]
        public void The_player_is_the_last_page()
        {
            //The owner, 2026-10-12: the player is a small easter egg, so it waits at the end for whoever turns that far, and
            //About opens on what the game is
            AboutCopy.Page[] pages = AboutCopy.Pages(TITLE);

            Assert.Contains(pages[^1].Blocks, block => block.Kind == AboutCopy.BlockKind.Player);
            Assert.Single(Blocks(AboutCopy.BlockKind.Player));
            Assert.Contains(pages[0].Blocks, block => block.Text == AboutCopy.Game(TITLE));
        }

        [Fact]
        public void The_privacy_list_is_the_page_after_what_the_game_is()
        {
            //Not copy of the page's (OnlineScores.PrivacyList, the Settings page's own), so the copy cannot hold it: a page
            //holds a block that draws it, once, and it is the page after the one that says what the game is. It stood under
            //that paragraph until #1034's two columns made the two together too tall for a 1600x900 window
            AboutCopy.Page[] pages = AboutCopy.Pages(TITLE);

            int privacy = System.Array.FindIndex(pages, page => page.Blocks.Any(block => block.Kind == AboutCopy.BlockKind.Privacy));
            int game = System.Array.FindIndex(pages, page => page.Blocks.Any(block => block.Text == AboutCopy.Game(TITLE)));

            Assert.True(game >= 0 && privacy == game + 1, "the privacy list must be the page after what the game is");
            Assert.Single(Blocks(AboutCopy.BlockKind.Privacy));
        }

        [Fact]
        public void The_repository_and_the_author_are_reached()
        {
            //Write to the Author has no main-menu entry (#704, #813): About is where a player looks for who made the game
            Assert.Single(Blocks(AboutCopy.BlockKind.Links));
        }

        [Fact]
        public void Every_block_carries_what_its_kind_sets()
        {
            foreach (AboutCopy.Block block in AboutCopy.Pages(TITLE).SelectMany(page => page.Blocks))
            {
                bool text = block.Kind is AboutCopy.BlockKind.Line or AboutCopy.BlockKind.Paragraph or AboutCopy.BlockKind.Contact;
                bool credits = block.Kind == AboutCopy.BlockKind.Credits;

                Assert.Equal(text, !string.IsNullOrWhiteSpace(block.Text));
                Assert.Equal(credits, block.Credits is { Length: > 0 });
            }
        }

        private static AboutCopy.Block[] Blocks(AboutCopy.BlockKind kind) =>
            AboutCopy.Pages(TITLE).SelectMany(page => page.Blocks).Where(block => block.Kind == kind).ToArray();
    }
}
