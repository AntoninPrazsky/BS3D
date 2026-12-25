using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// <b>Which pages show the game's 3D logo</b> (#1432): the main menu and Extras, which wear the front end's composition,
    /// and the splash, under which it grows in as the picture leaves. Every other page shows none. A page says so itself
    /// (<c>MenuPage.WordmarkPresence</c>) and the front end's screen asks whichever page is on top, so this holds that
    /// question in the one place it is answered.
    /// <para>
    /// Held by reading the sources, as <see cref="JukeboxPageSourceTests"/> holds the Jukebox: the pages are Myra trees on the
    /// game's device and no test can construct one. <b>Every page is listed here by name</b>, so a page added to the Game fails
    /// this until someone says whether it shows the logo. That the logo stands still while the main menu and Extras swap is
    /// seen in a Game run (the issue's captures); no test can hold a frame.
    /// </para>
    /// </summary>
    public class TitleLogoPagesTests
    {
        private enum Logo { None, Whole, AsTheSplashLeaves }

        private static readonly Dictionary<string, Logo> Pages = new(StringComparer.Ordinal)
        {
            ["MainMenuPage"] = Logo.Whole,
            ["ExtrasPage"] = Logo.Whole,
            ["SplashPage"] = Logo.AsTheSplashLeaves,

            ["AboutPage"] = Logo.None,
            ["BenchmarkPage"] = Logo.None,
            ["CampaignFinalePage"] = Logo.None,
            ["HelpPage"] = Logo.None,
            ["HighScoresPage"] = Logo.None,
            ["JukeboxPage"] = Logo.None,
            ["LevelBoardPage"] = Logo.None,
            ["LevelSelectPage"] = Logo.None,   //the campaign's picker and Extras > Unfinished Chapters
            ["NicknamePage"] = Logo.None,
            ["NotePage"] = Logo.None,
            ["PausePage"] = Logo.None,
            ["QuitConfirmPage"] = Logo.None,
            ["ResultPage"] = Logo.None,
            ["ScenePage"] = Logo.None,
            ["SettingsPage"] = Logo.None,
            ["TopPlayersPage"] = Logo.None,
            ["WelcomePage"] = Logo.None,
        };

        //A class and what it derives from, by the first name after the colon
        private static readonly Regex Declaration = new(@"\bclass\s+(?<name>\w+)\s*:\s*(?<base>\w+)", RegexOptions.Compiled);

        //A page's own answer, expression-bodied, as every one is written
        private static readonly Regex Answer = new(@"\boverride\s+float\s+WordmarkPresence\s*=>\s*(?<value>[^;]+);", RegexOptions.Compiled);

        [Fact]
        public void Every_page_of_the_game_is_listed_here()
        {
            string[] found = FoundPages().Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();

            Assert.Equal(Pages.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray(), found);
        }

        [Fact]
        public void The_logo_stands_on_the_main_menu_and_Extras_and_under_the_splash_and_nowhere_else()
        {
            Dictionary<string, string> found = FoundPages();
            List<string> faults = new();

            foreach ((string name, Logo expected) in Pages)
            {
                Assert.True(found.ContainsKey(name), $"{name} was not found in the Game's sources");

                Match answer = Answer.Match(found[name]);
                string said = answer.Success ? answer.Groups["value"].Value.Trim() : null;

                bool right = expected switch
                {
                    Logo.Whole => said == "1f",
                    Logo.AsTheSplashLeaves => said == "SplashTimeline.WordmarkPresence(_age)",
                    _ => said == null,
                };

                if (!right) faults.Add($"{name} should be {expected} and answers {said ?? "nothing of its own (none)"}");
            }

            Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
        }

        /// <summary>
        /// The answers above count for nothing unless the front end asks: a page is shown the logo by what it says, the base
        /// says none, and the screen that draws it names no page type.
        /// </summary>
        [Fact]
        public void The_front_end_asks_the_page_on_top_and_names_none()
        {
            string page = Repository.Code("Game", "Screens", "MenuPage.cs");
            Assert.Contains("internal virtual float WordmarkPresence => 0f;", page);

            string draw = Repository.Body(Repository.Code("Game", "Screens", "BackdropScreen.cs"), "private void DrawWordmark()");

            Assert.Contains("(Manager?.Active as MenuPage)?.WordmarkPresence ?? 0f", draw);
            Assert.DoesNotMatch(@"\b(?!MenuPage\b)\w+Page\b", draw);
        }

        //Every page class of the Game by name, with its body: a class deriving MenuPage, or one that derives such a class
        private static Dictionary<string, string> FoundPages()
        {
            List<(string Name, string Base, string Code)> classes = new();

            foreach (string path in Directory.EnumerateFiles(Repository.Find("Game"), "*.cs", SearchOption.AllDirectories))
            {
                string first = Path.GetRelativePath(Repository.Find("Game"), path).Split(Path.DirectorySeparatorChar)[0];
                if (first is "bin" or "obj") continue;

                string code = Repository.WithoutComments(File.ReadAllText(path));
                classes.AddRange(Declaration.Matches(code).Select(m => (m.Groups["name"].Value, m.Groups["base"].Value, code)));
            }

            Dictionary<string, string> pages = new(StringComparer.Ordinal);
            bool grew;

            do
            {
                grew = false;

                foreach ((string name, string parent, string code) in classes)
                    if (!pages.ContainsKey(name) && (parent == "MenuPage" || pages.ContainsKey(parent)))
                    {
                        pages[name] = Repository.Body(code, $"class {name} : {parent}");
                        grew = true;
                    }
            }
            while (grew);

            return pages;
        }
    }
}
