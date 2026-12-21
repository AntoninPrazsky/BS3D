using BS3D.Online;
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The public privacy page (#1392), <c>PRIVACY.md</c> at the repository's root, which the README links and the website
    /// renders at <c>/privacy/</c>. It says in sentences what the game's own list says in six lines
    /// (<c>OnlineScores.PrivacyList</c>, on Settings and About), and two texts about the same thing drift: a new kind of
    /// submission added to the list and not to the page is a page that tells a reader less than the game sends. So the
    /// page quotes the list word for word, each line behind a marker a reader does not see, and this holds the quotes to
    /// the list.
    /// </summary>
    public class PrivacyPageTests
    {
        private static readonly string Page = Repository.Text("PRIVACY.md");

        //The list as a release shows it: a release sends to its built-in server, and a local build, which a test run is,
        //names none ("the score server"), so the settings name it here
        private static readonly (string Label, string Text)[] List =
            OnlineScores.PrivacyList(new GameSettings { Server = OnlineScores.DefaultServer }, phone: false);

        public static TheoryData<string> Labels() => new(List.Select(line => line.Label).ToArray());

        [Theory]
        [MemberData(nameof(Labels))]
        public void Every_line_of_the_games_list_is_quoted_on_the_page_word_for_word(string label)
        {
            string text = List.Single(line => line.Label == label).Text;
            string quote = $"- **{label}.** {text} <!-- settings: {label} -->\n";

            Assert.True(Page.Contains(quote, StringComparison.Ordinal),
                $"PRIVACY.md does not quote the list's line \"{label}\" as the game says it now:\n{quote}"
                + "Bring the quote up to date, and the page's own sentences about it with it");
        }

        [Fact]
        public void The_page_quotes_no_line_the_list_does_not_have()
        {
            string[] quoted = Regex.Matches(Page, "<!-- settings: (.+?) -->").Select(match => match.Groups[1].Value).ToArray();

            Assert.Equal(List.Select(line => line.Label), quoted);
        }

        [Fact]
        public void The_notes_limit_is_the_games()
        {
            Assert.Contains($"at most {OnlineNotes.MaxTextLength.ToString("N0", CultureInfo.InvariantCulture)} characters", Page);
        }

        [Fact]
        public void The_server_the_page_names_is_the_one_the_game_sends_to()
        {
            Assert.Contains($"`{new Uri(OnlineScores.DefaultServer).Authority}`", Page);
        }

        [Theory]
        [InlineData("](PRIVACY.md)", "README.md")]
        [InlineData("href=\"/privacy/\"", "Web", "src", "_includes", "base.njk")]
        [InlineData("renderFile \"../PRIVACY.md\"", "Web", "src", "privacy.njk")]
        public void The_page_is_linked_where_a_reader_looks(string link, params string[] file)
        {
            Assert.True(Repository.Text(file).Contains(link, StringComparison.Ordinal),
                $"{string.Join('/', file)} no longer carries {link}: the privacy page has to be reachable from it (#1392)");
        }

        [Fact]
        public void The_address_Settings_shows_is_the_websites_page()
        {
            //The line under Settings' list is an address a player reads off the screen and types: the site's own name, from
            //the site's data, and the path the page is built at
            string site = Regex.Match(Repository.Text("Web", "src", "_data", "site.json"), "\"url\":\\s*\"https://([^\"/]+)\"").Groups[1].Value;
            string path = Regex.Match(Repository.Text("Web", "src", "privacy.njk"), "permalink: /([a-z]+)/").Groups[1].Value;

            Assert.NotEqual("", site);
            Assert.Equal(OnlineScores.PrivacyPage, $"{site}/{path}");
            Assert.Contains("(OnlineScores.PrivacyPageLabel, OnlineScores.PrivacyPage)", Repository.Text("Game", "Screens", "SettingsPage.cs"));
        }

        [Fact]
        public void The_page_is_plain_LF_text()
        {
            Assert.DoesNotContain('\r', Page);
        }
    }
}
