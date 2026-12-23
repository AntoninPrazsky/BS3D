using BS3D.Screens;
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
        public void The_paragraph_over_it_calls_the_note_by_its_entrys_name()
        {
            //BS3DGame is not compiled here, so the entry's words are read off its source
            string entry = Regex.Match(Repository.Text("Game", "BS3DGame.Note.cs"), "NOTE_ENTRY = \"([^\"]+)\"").Groups[1].Value;

            Assert.NotEqual("", entry);
            Assert.Contains(entry, AboutCopy.CONTACT);
        }
    }
}
