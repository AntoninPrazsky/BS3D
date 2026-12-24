using BS3D.Platform;
using BS3D.Screens;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The menus' links (#1399, <see cref="PageLinks"/>): what a player reads is what a press opens, every link stands on a
    /// page, and all of them leave the game through one door. A link that says one address and opens another would be seen
    /// by whoever pressed it and nobody else.
    /// </summary>
    public class PageLinksTests
    {
        private const string DOOR = "BS3DGame.Menu.cs", OPENER = "AddressOpener.cs";

        private static readonly FieldInfo[] Members =
            typeof(PageLinks).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(field => field.FieldType == typeof(PageLink)).ToArray();

        public static TheoryData<string> Names() => new(Members.Select(field => field.Name));

        private static PageLink Link(string name) => (PageLink)Members.Single(field => field.Name == name).GetValue(null);

        [Theory]
        [MemberData(nameof(Names))]
        public void A_link_says_the_address_it_opens(string name)
        {
            PageLink link = Link(name);

            Assert.True(Uri.TryCreate(link.Address, UriKind.Absolute, out Uri address), $"{name}: {link.Address} is no address");
            Assert.Equal(Uri.UriSchemeHttps, address.Scheme);

            //A name may stand before the address ("ACE Music: acemusic.ai"), and nothing after it. A leading "www." and a
            //closing slash are left out of the words, as a player leaves them out when typing it
            string shown = link.Address["https://".Length..].TrimEnd('/');
            if (shown.StartsWith("www.", StringComparison.Ordinal)) shown = shown["www.".Length..];
            Assert.True(link.Shown == shown || link.Shown.EndsWith(": " + shown, StringComparison.Ordinal),
                $"{name} shows \"{link.Shown}\" and opens {link.Address}");
        }

        [Fact]
        public void The_BepuPhysics_logo_opens_its_authors_site()
        {
            //The owner's choice over the library's repository (#1399, 2026-12-23)
            Assert.Equal("https://www.bepuentertainment.com/", PageLinks.BepuPhysics.Address);
            Assert.Equal("bepuentertainment.com", PageLinks.BepuPhysics.Shown);
        }

        [Fact]
        public void The_contact_opens_a_message_to_the_address_it_shows()
        {
            PageLink link = PageLink.Mail(AboutCopy.CONTACT_ADDRESS);

            Assert.Equal(AboutCopy.CONTACT_ADDRESS, link.Shown);
            Assert.Equal("mailto:" + AboutCopy.CONTACT_ADDRESS, link.Address);
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void Every_link_stands_on_a_page(string name)
        {
            string[] on = Directory.EnumerateFiles(Repository.Find("Game", "Screens"), "*Page.cs")
                .Where(path => Regex.IsMatch(Repository.WithoutComments(File.ReadAllText(path)), $@"\bPageLinks\.{name}\b"))
                .Select(Path.GetFileName).ToArray();

            Assert.True(on.Length > 0, $"PageLinks.{name} stands on no page");
        }

        [Fact]
        public void The_links_open_through_one_door()
        {
            //What starts the browser is called in one place, which can hold it back for a scripted run (links=log)
            Assert.Equal(new[] { DOOR }, FilesWith(@"\bAddressOpener\.TryOpen\("));
            Assert.Equal(new[] { OPENER }, FilesWith("UseShellExecute"));

            //Each platform the pages are built for has an opener: Windows' and the Pi's is one file, Android has its own
            Assert.True(File.Exists(Repository.Find("GameAndroid", "Platform", OPENER)));
            Assert.Contains(@"..\Game\Platform\" + OPENER, Repository.Text("GameAndroid", "GameAndroid.csproj"));
        }

        [Fact]
        public void An_address_the_system_refuses_is_an_answer_and_not_a_crash()
        {
            //Windows alone: a file that is not there is refused by its shell with no window, where a Linux desktop's xdg-open
            //is started before it knows, and would put its own message up
            if (!OperatingSystem.IsWindows()) return;

            string missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "nothing.here");

            Assert.False(AddressOpener.TryOpen(missing, out string problem));
            Assert.False(string.IsNullOrEmpty(problem));
        }

        /// <summary>
        /// The website's footer sends a visitor where the game does (the owner, 2026-12-24): BepuPhysics' own site. The README
        /// is the technical text and links its repository.
        /// </summary>
        [Fact]
        public void The_websites_footer_opens_the_BepuPhysics_site_and_the_README_its_repository()
        {
            string footer = Repository.Text("Web", "src", "_includes", "base.njk");
            string readme = Repository.Text("README.md");

            Assert.Contains($"<a href=\"{PageLinks.BepuPhysics.Address}\">BepuPhysics</a>", footer);
            Assert.DoesNotContain("github.com/bepu", footer);
            Assert.Contains("https://github.com/bepu/bepuphysics2", readme);
        }

        private static IEnumerable<string> FilesWith(string pattern) =>
            Directory.EnumerateFiles(Repository.Find("Game"), "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                .Where(path => Regex.IsMatch(Repository.WithoutComments(File.ReadAllText(path)), pattern))
                .Select(Path.GetFileName);
    }
}
