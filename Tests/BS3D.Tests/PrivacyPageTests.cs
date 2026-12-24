using BS3D.Online;
using BS3D.Screens;
using Prazsky.BS3D.Levels;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The public privacy page (#1392), <c>PRIVACY.md</c> at the repository's root, which the README links and the website
    /// renders at <c>/privacy/</c>. It is written for a reader, in its own words, and it must not say less than the game
    /// sends. So it is held to the game's own code, not to another text: every address of the score service the game
    /// calls has a section on the page, and every field of what goes there has its word in that section. A new kind of
    /// submission, or a new field in one, fails here until the tables below, and the page with them, say what it is. The
    /// game's own short list (<c>OnlineScores.PrivacyList</c>, on Settings and About) is held to the page the same way,
    /// by the words both must use and by having no word the page lacks.
    /// </summary>
    public class PrivacyPageTests
    {
        private const string Runs = "Who runs it", Scores = "Scores", Public = "What everyone can see", Counts = "Play counts",
            Benchmark = "The benchmark", Notes = "Notes to the author", Removal = "How to remove it";

        private static readonly string Page = Repository.Text("PRIVACY.md");

        //The list as a release shows it: a release sends to its built-in server, and a local build, which a test run is,
        //names none ("the score server"), so the settings name it here
        private static readonly (string Label, string Text)[] List =
            OnlineScores.PrivacyList(new GameSettings { Server = OnlineScores.DefaultServer }, phone: false);

        #region What the game sends, and the word the page has for it

        //A word that stands in its section a second time, in another sentence, guards nothing: the field can go from the page
        //and its word is still found. Such a word takes its neighbour along ("shots and time")

        /// <summary>The first part of each of the service's addresses the game calls, and the section that says what goes there.</summary>
        private static readonly Dictionary<string, string> Addresses = new()
        {
            ["scores"] = Scores,
            ["stats"] = Counts,
            ["benchmarks"] = Benchmark,
            ["notes"] = Notes,
            ["players"] = Removal,
            ["boards"] = Public,
            ["ranking"] = Public,
        };

        /// <summary>
        /// Fields the page names nowhere, because they say nothing of the player: the random number each message carries so
        /// that one sent twice counts once, the scoring rules' version, and the wrapper round a batch's rows.
        /// <c>startsToFirstClear</c> is the local file's and never sent (<c>OnlineScores</c> zeroes it, and a zero is not
        /// written).
        /// </summary>
        private static readonly string[] Unsaid =
            { "submissionId", "batchId", "benchmarkId", "noteId", "rulesVersion", "rules", "levels", "startsToFirstClear" };

        private static readonly Dictionary<string, string> ScoreWords = new()
        {
            ["playerId"] = "random player id",
            ["name"] = "nickname",
            ["level"] = "the level",
            ["file"] = "its file",
            ["hash"] = "fingerprint of its content",
            ["score"] = "the level, the score",
            ["stars"] = "stars",
            ["shotsUsed"] = "shots",
            ["durationSeconds"] = "time",
            ["gameVersion"] = "the game's version",
        };

        private static readonly Dictionary<string, string> CountWords = new()
        {
            ["file"] = "level",
            ["hash"] = "level",
            ["starts"] = "starts",
            ["retries"] = "retries",
            ["clears"] = "retries, clears",
            ["firstClears"] = "first clears",
            ["lostOutOfBalls"] = "losses",
            ["lostLine"] = "losses",
            ["abandons"] = "quits",
            ["skips"] = "skips",
            ["shots"] = "shots",
            ["seconds"] = "shots and time",
        };

        private static readonly Dictionary<string, string> NoteWords = new()
        {
            ["text"] = "what you typed",
            ["screenshot"] = "a picture of the game",
            ["context"] = "where in the game you were",
            ["playerId"] = "your player id and nickname",
            ["name"] = "your player id and nickname",
            ["gameVersion"] = "the game's version",
            ["build"] = "the game's version",
            ["platform"] = "the operating system",
            ["os"] = "the operating system",
            ["gpu"] = "the graphics card",
            ["resolution"] = "the window's size",
            ["fullscreen"] = "the window's size",
            ["scale"] = "the display's scale",
            ["dpiAware"] = "the display's scale",
            ["quality"] = "the quality setting",
            ["online"] = "whether online scores are switched on",
            ["scene"] = "the scene",
            ["level"] = "the level",
            ["levelName"] = "the level",
            ["levelNumber"] = "the level",
            ["levelHash"] = "the level",
            ["chapter"] = "the level",
            ["phase"] = "where in the game you were",
            ["shots"] = "shots",
            ["score"] = "score",
            ["seconds"] = "time so far",
            ["where"] = "where in the game you were",
            ["picture"] = "a picture of the game",
        };

        private static readonly Dictionary<string, string> BenchmarkWords = new()
        {
            ["result"] = "its figures",
            ["when"] = "when it ran",
            ["budgetMs"] = "frame times",
            ["recommended"] = "the quality setting",
            ["segments"] = "frame times",
            ["physics"] = "physics times",
            ["swarm"] = "how many balls the machine could draw",
            ["system"] = "the machine it ran on",
            ["gameVersion"] = "the game's version",
            ["build"] = "the game's version",
            ["platform"] = "the operating system",
            ["os"] = "the operating system",
            ["osArchitecture"] = "the operating system",
            ["processArchitecture"] = "the processor",
            ["cpu"] = "the processor",
            ["cpuThreads"] = "the processor",
            ["memoryGb"] = "the memory",
            ["gpu"] = "the graphics card",
            ["gpuMemoryGb"] = "the graphics card",
            ["driver"] = "its driver",
            ["driverDate"] = "its driver",
            ["machine"] = "the model",
            ["backBuffer"] = "the resolution",
            ["renderSize"] = "the resolution",
            ["fullscreen"] = "the resolution",
            ["scale"] = "the display's scale",
            ["dpiAware"] = "the display's scale",
            ["refreshHz"] = "refresh rate",
            ["quality"] = "the quality setting",
            ["supersample"] = "the quality setting",
            ["potato"] = "the quality setting",
        };

        /// <summary>
        /// Each line of the game's list: the section that says it on the page, and the words the line and the section must
        /// both have. A line the list gains has no row here, and a line reworded out of its words fails its own.
        /// </summary>
        private static readonly Dictionary<string, (string Section, string[] Words)> ListWords = new()
        {
            ["Sent"] = (Scores, new[] { "With online scores on", "each campaign level you clear", "your best attempt at one you have not cleared yet",
                "nickname", "random player id", "level", "score", "stars", "shots", "time", "version" }),
            ["Where"] = (Runs, new[] { new Uri(OnlineScores.DefaultServer).Authority }),
            ["Added there"] = (Scores, new[] { "arrived", "a hashed network address" }),
            ["Delete"] = (Removal, new[] { "Remove scores", "deletes" }),
            ["Play counts"] = (Counts, new[] { "campaign level", "starts", "retries", "clears", "losses", "quits", "skips", "shots", "time",
                "sent and stored without your id or" }),
            ["Benchmark"] = (Benchmark, new[] { "The benchmark", "runs only with online scores on", "its figures", "without your id or" }),
        };

        /// <summary>The list's words that say nothing of what is sent, so the page need not have them.</summary>
        private static readonly string[] Filler = { "all", "find", "specification" };

        #endregion

        [Fact]
        public void Every_address_the_game_sends_to_has_a_section()
        {
            //"v1/ and what follows, wherever in the game it is written: a request cannot be made without it
            string[] called = Directory.EnumerateFiles(Repository.Find("Game"), "*.cs", SearchOption.AllDirectories)
                .SelectMany(path => Regex.Matches(Repository.WithoutComments(File.ReadAllText(path)), "\"v1/([A-Za-z]+)"))
                .Select(match => match.Groups[1].Value).Distinct().Order(StringComparer.Ordinal).ToArray();

            Assert.Equal(Addresses.Keys.Order(StringComparer.Ordinal), called);
            foreach (string section in Addresses.Values) Section(Page, section);
        }

        [Fact]
        public void Every_field_of_a_score_is_said() =>
            Said(Scores, ScoreWords, Fields(typeof(ScoreSubmission)).Concat(Fields(typeof(SubmittedLevel))));

        [Fact]
        public void Every_field_of_the_play_counts_is_said() =>
            Said(Counts, CountWords, Fields(typeof(StatsBatchBody)).Concat(Fields(typeof(LevelPlayCounts))));

        [Fact]
        public void Every_field_of_a_note_is_said() =>
            Said(Notes, NoteWords,
                Keys("SendAsync(FileInfo file", "Game", "Online", "OnlineNotes.cs")
                    .Concat(Keys("JsonObject NoteContext()", "Game", "BS3DGame.Note.cs"))
                    .Concat(Keys("void DescribeForNote(", "Game", "Screens", "GameplayScreen.Note.cs"))
                    .Concat(Keys("void Send()", "Game", "Screens", "NotePage.cs")));

        /// <summary>
        /// A note does not say which music is playing (#1403, the owner's ruling): the level says it. The note is built by a
        /// running game, which no test has, so this reads the four sources a note goes through, whole: none may reach for the
        /// music under any name of a field, and the page may not name it either.
        /// </summary>
        [Fact]
        public void A_note_says_nothing_of_the_music()
        {
            string[][] sources =
            {
                new[] { "Game", "BS3DGame.Note.cs" }, new[] { "Game", "Screens", "GameplayScreen.Note.cs" },
                new[] { "Game", "Screens", "NotePage.cs" }, new[] { "Game", "Online", "OnlineNotes.cs" },
            };
            foreach (string[] source in sources)
                Assert.True(!Regex.IsMatch(Repository.Code(source), "music|recording", RegexOptions.IgnoreCase),
                    $"{string.Join('/', source)} speaks of the music: a note does not carry it, the level says which it is (#1403)");

            Assert.DoesNotContain("music", Section(Page, Notes), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Every_field_of_a_benchmark_result_is_said()
        {
            //The result's own fields, without what is measured inside its segments, which is all figures. The card's vendor
            //and device ids, whose names are put together at run time, are the graphics card's, as "gpu" is
            string page = Repository.Code("Game", "Screens", "BenchmarkPage.cs");
            string result = Repository.Body(page[page.IndexOf("JsonObject result = new()", StringComparison.Ordinal)..], "JsonObject result = new()");

            Said(Benchmark, BenchmarkWords,
                Keys("SendAsync(FileInfo file", "Game", "Online", "OnlineBenchmarks.cs")
                    .Concat(KeysIn(result))
                    .Concat(Keys("JsonObject BenchmarkSystem()", "Game", "BS3DGame.Benchmark.cs"))
                    .Concat(Keys("void AddDriver(", "Game", "BS3DGame.Benchmark.cs")));
        }

        [Fact]
        public void The_games_list_and_the_page_say_the_same()
        {
            Assert.Equal(List.Select(line => line.Label), ListWords.Keys);

            foreach ((string label, string text) in List)
            {
                (string section, string[] words) = ListWords[label];
                string[] unlisted = Missing(text, words), unsaid = Missing(Section(Page, section), words);

                Assert.True(unlisted.Length == 0,
                    $"The list's line \"{label}\" (OnlineScores.PrivacyList) no longer says: {string.Join("; ", unlisted)}. "
                    + $"Bring the words here, and \"{section}\" in PRIVACY.md, up to date with it");
                Assert.True(unsaid.Length == 0,
                    $"\"{section}\" in PRIVACY.md does not say what the list's line \"{label}\" says: {string.Join("; ", unsaid)}");
            }
        }

        [Fact]
        public void The_games_list_says_nothing_the_page_does_not()
        {
            //The rows above find a word gone, not one added: "your country" put into the line on what the server adds, which
            //no field of the game's knows of, would pass them. A word the whole page lacks is a thing the page does not say
            HashSet<string> said = Words(Page).ToHashSet();

            foreach ((string label, string text) in List)
            {
                string[] unsaid = Words(text).Where(word => word.Length > 2 && !said.Contains(word)).Except(Filler).ToArray();
                Assert.True(unsaid.Length == 0,
                    $"The list's line \"{label}\" (OnlineScores.PrivacyList) says what PRIVACY.md does not: {string.Join(", ", unsaid)}");
            }
        }

        [Fact]
        public void The_notes_limit_is_the_games()
        {
            Assert.Contains($"at most {OnlineNotes.MaxTextLength.ToString("N0", CultureInfo.InvariantCulture)} characters", Page);
        }

        [Fact]
        public void A_player_without_the_game_has_the_authors_address()
        {
            //Remove scores needs the game and the save; whoever has neither has only this address (#1392, #1400)
            Assert.Contains($"To reach the author, use **Write to the Author** in the game, or send an e-mail to <{AboutCopy.CONTACT_ADDRESS}>.",
                Section(Page, Runs));
            Assert.Contains($"If you no longer have the game, or the save that holds your id, write to <{AboutCopy.CONTACT_ADDRESS}> ",
                Section(Page, Removal));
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
            //The line under Settings' list is an address a player presses, or reads off the screen and types: the site's own
            //name, from the site's data, and the path the page is built at, which the press opens with its closing slash
            string site = Regex.Match(Repository.Text("Web", "src", "_data", "site.json"), "\"url\":\\s*\"https://([^\"/]+)\"").Groups[1].Value;
            string path = Regex.Match(Repository.Text("Web", "src", "privacy.njk"), "permalink: /([a-z]+)/").Groups[1].Value;

            Assert.NotEqual("", site);
            Assert.Equal(OnlineScores.PrivacyPage, $"{site}/{path}");
            Assert.Equal(OnlineScores.PrivacyPage, PageLinks.Privacy.Shown);
            Assert.Equal($"https://{site}/{path}/", PageLinks.Privacy.Address);
            Assert.Contains("(OnlineScores.PrivacyPageLabel, PageLinks.Privacy)", Repository.Text("Game", "Screens", "SettingsPage.cs"));
        }

        [Fact]
        public void The_page_is_plain_LF_text()
        {
            Assert.DoesNotContain('\r', Page);
        }

        /// <summary>Every field has a word in the table and every word stands in the section; a word of a field no longer sent goes.</summary>
        private static void Said(string section, Dictionary<string, string> words, IEnumerable<string> fields)
        {
            string[] sent = fields.Distinct().Except(Unsaid).ToArray();

            string[] unknown = sent.Where(field => !words.ContainsKey(field)).ToArray();
            Assert.True(unknown.Length == 0,
                $"The game sends what this test has no word for: {string.Join(", ", unknown)}. Say it under \"{section}\" in PRIVACY.md, and name the words here");

            string[] stale = words.Keys.Except(sent).ToArray();
            Assert.True(stale.Length == 0, $"No longer sent, or no longer found in the source: {string.Join(", ", stale)}");

            string[] missing = Missing(Section(Page, section), words.Values);
            Assert.True(missing.Length == 0, $"\"{section}\" in PRIVACY.md does not say: {string.Join("; ", missing)}");
        }

        //Whole words, so that "time" is not found in "times"
        private static string[] Missing(string text, IEnumerable<string> words) =>
            words.Distinct().Where(word => !Regex.IsMatch(text, $@"(?<!\w){Regex.Escape(word)}(?!\w)")).ToArray();

        private static IEnumerable<string> Words(string text) =>
            Regex.Matches(text.ToLowerInvariant(), @"\w+").Select(match => match.Value);

        /// <summary>What stands under a heading of the page, up to the next one.</summary>
        private static string Section(string page, string heading)
        {
            Match match = Regex.Match(page, $@"^## {Regex.Escape(heading)}\n(.*?)(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline);
            Assert.True(match.Success, $"PRIVACY.md has no section \"{heading}\"");
            return match.Groups[1].Value;
        }

        /// <summary>A body's fields as they are written on the wire.</summary>
        private static IEnumerable<string> Fields(Type body) =>
            body.GetProperties().Select(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name).Where(name => name != null);

        /// <summary>The keys a method of the game writes into the JSON it builds.</summary>
        private static IEnumerable<string> Keys(string method, params string[] file)
        {
            string code = Repository.Code(file);
            return KeysIn(Repository.Body(code, method));
        }

        //A key written, ["key"] = value, in an initializer or on an object; a stored file's own flag is not sent
        private static IEnumerable<string> KeysIn(string body) =>
            Regex.Matches(body, @"(?<!stored)\[""(\w+)""\]\s*=(?!=)").Select(match => match.Groups[1].Value);
    }
}
