using BS3D.Screens;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The game's contact address (#1400) is written in three places that cannot read one another: the game
    /// (<c>AboutCopy.CONTACT_ADDRESS</c>), the website's data (<c>site.json</c>, <c>contact</c>) and <c>PRIVACY.md</c>. A letter
    /// off in one of them is mail that goes nowhere, and nobody would hear of it, so they are held to the game's.
    /// </summary>
    public class ContactAddressTests
    {
        //The name part, the @ and a domain with a dot in it, whoever's address it is
        private static readonly Regex Address = new(@"[\w.+-]+@[\w-]+(?:\.[\w-]+)+");

        [Fact]
        public void The_websites_address_is_the_games()
        {
            using JsonDocument site = JsonDocument.Parse(Repository.Text("Web", "src", "_data", "site.json"));

            Assert.True(site.RootElement.TryGetProperty("contact", out JsonElement contact), "site.json has no contact");
            Assert.Equal(AboutCopy.CONTACT_ADDRESS, contact.GetString());
        }

        [Fact]
        public void The_privacy_page_gives_no_other_address()
        {
            string[] written = Address.Matches(Repository.Text("PRIVACY.md")).Select(match => match.Value).ToArray();

            Assert.NotEmpty(written);
            Assert.All(written, address => Assert.Equal(AboutCopy.CONTACT_ADDRESS, address));
        }

        [Fact]
        public void Every_page_of_the_website_links_the_address_from_its_data()
        {
            Assert.Contains("<a href=\"mailto:{{ site.contact }}\">{{ site.contact }}</a>", Repository.Text("Web", "src", "_includes", "base.njk"));

            //And none has it typed by hand, where a changed address would be missed
            foreach (string path in Directory.EnumerateFiles(Repository.Find("Web", "src"), "*.*", SearchOption.AllDirectories)
                .Where(path => Path.GetExtension(path) is ".njk" or ".md" or ".js"))
                Assert.False(File.ReadAllText(path).Contains(AboutCopy.CONTACT_ADDRESS, System.StringComparison.OrdinalIgnoreCase),
                    $"{path} has the contact address typed by hand: print {{{{ site.contact }}}}, or leave it to the footer");
        }

        [Fact]
        public void The_game_shows_it_once_and_types_it_once()
        {
            AboutCopy.Block contact = Assert.Single(AboutCopy.Pages("Bubble Shooter 3D").SelectMany(page => page.Blocks),
                block => block.Kind == AboutCopy.BlockKind.Contact);
            Assert.Equal(AboutCopy.CONTACT_ADDRESS, contact.Text);

            string[] typed = Directory.EnumerateFiles(Repository.Find("Game"), "*.cs", SearchOption.AllDirectories)
                .Where(path => Repository.WithoutComments(File.ReadAllText(path)).Contains(AboutCopy.CONTACT_ADDRESS, System.StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFileName).ToArray();
            Assert.Equal(new[] { "AboutCopy.cs" }, typed);
        }

        [Fact]
        public void The_paragraph_over_it_names_the_note_first_and_the_email_second()
        {
            //BS3DGame is not compiled here, so the entry's words are read off its source
            string entry = Regex.Match(Repository.Text("Game", "BS3DGame.Note.cs"), "NOTE_ENTRY = \"([^\"]+)\"").Groups[1].Value;

            Assert.NotEqual("", entry);
            int note = AboutCopy.CONTACT.IndexOf(entry, System.StringComparison.Ordinal);
            int mail = AboutCopy.CONTACT.IndexOf("e-mail", System.StringComparison.OrdinalIgnoreCase);
            Assert.True(note >= 0 && mail > note, $"\"{AboutCopy.CONTACT}\" has to name \"{entry}\" first and the e-mail second");
        }

        //A promise of an answer, in any of its words
        private static readonly Regex Answering = new(
            @"\b(answer\w*|repl(y|ies|ied|ying)|respon(d|ds|ded|ding|se|ses)|writes? back|gets? back to|hears? back|heard back)\b",
            RegexOptions.IgnoreCase);

        //What names a way to write to the author: the address, the game's note or an e-mail
        private static readonly Regex WayToWrite = new(
            $@"Write to the Author|\ba note\b|reach(es)? the author|\be-?mails?\b|site\.contact|{Regex.Escape(AboutCopy.CONTACT_ADDRESS)}",
            RegexOptions.IgnoreCase);

        /// <summary>
        /// The author does not promise an answer (the owner, 2026-12-23), so a public text says that the two ways to write
        /// exist and no more. Read here: the game's texts about writing (About, the first launch's note, the note's page),
        /// the website's sources, <c>PRIVACY.md</c>, which the site renders, and the README.
        /// </summary>
        [Fact]
        public void No_public_text_speaks_of_an_answer_where_it_says_how_to_write()
        {
            var passages = new List<(string Where, string Text)>();

            foreach (AboutCopy.Build build in System.Enum.GetValues<AboutCopy.Build>())
            {
                passages.AddRange(AboutCopy.Copy("Bubble Shooter 3D", build).Select(text => ("About", text)));
                passages.AddRange(WelcomeNote.Paragraphs("Bubble Shooter 3D", build).Select(text => ("the welcome note", text)));
            }

            IEnumerable<string> web = Directory.EnumerateFiles(Repository.Find("Web", "src"), "*.*", SearchOption.AllDirectories)
                .Where(path => Path.GetExtension(path) is ".njk" or ".md" or ".json");

            //A paragraph is what stands between blank lines, or one <p> of a template
            foreach (string path in web.Append(Repository.Find("PRIVACY.md")).Append(Repository.Find("README.md")))
                passages.AddRange(Regex.Split(File.ReadAllText(path), @"\r?\n[ \t]*\r?\n|</p>")
                    .Select(text => (Path.GetRelativePath(Repository.Root, path).Replace('\\', '/'), text)));

            (string Where, string Text)[] ways = passages.Where(passage => WayToWrite.IsMatch(passage.Text)).ToArray();

            //The three places that say how to write are read, or the check below holds nothing
            foreach (string place in new[] { "About", "Web/src/_includes/base.njk", "PRIVACY.md" })
                Assert.Contains(ways, passage => passage.Where == place);

            //The note's own page is beside the note whatever it says, so every string of it is read
            foreach (string source in new[] { "NotePage.cs", "NoteHint.cs" })
                ways = ways.Concat(Regex.Matches(Repository.Code("Game", "Screens", source), "\"(?:[^\"\\\\\\r\\n]|\\\\.)*\"")
                    .Select(match => (source, match.Value))).ToArray();

            Assert.All(ways, passage => Assert.False(Answering.IsMatch(passage.Text),
                $"{passage.Where} speaks of an answer where it says how to write, and none is promised: \"{passage.Text.Trim()}\""));
        }

        [Fact]
        public void About_and_the_websites_footer_say_nothing_of_a_player_without_the_game()
        {
            //The owner's words (2026-12-23). PRIVACY.md keeps its own such sentence, where it is the way to a removal
            foreach (string text in AboutCopy.Copy("Bubble Shooter 3D", AboutCopy.ThisBuild).Append(Repository.Text("Web", "src", "_includes", "base.njk")))
                Assert.DoesNotContain("no longer have the game", text);
        }
    }
}
