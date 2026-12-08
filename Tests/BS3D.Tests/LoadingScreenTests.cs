using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The startup's loading screen (#1329) measures this start's pace by the lines it prints against the times the same
    /// lines took before: the last start's, or on the first start of all, <c>LoadingScreen.ReferenceTimeline</c>. A line
    /// the table does not name moves nothing, so a line renamed or added in the code and not in the table quietly leaves
    /// a first start's bar to the clock alone. The screen needs the graphics device and the Game cannot be compiled into
    /// this project, so what is held is the source: every line the load prints is a constant, and the table names it. The
    /// Potato path's table (<c>PotatoReferenceTimeline</c>) is a subset, since that load skips the scenes, so it is held only
    /// to name nothing the load no longer prints; and every scene the renderer builds has a line of its own.
    /// </summary>
    public class LoadingScreenTests
    {
        //The three ways a line reaches the screen: the host's LoadingDone, the audio's own callback, and the scenes' table
        private static readonly Regex Printed = new(
            @"LoadingDone\(""(?<line>[^""]+)""\)|loaded\?\.Invoke\(""(?<line>[^""]+)""\)", RegexOptions.Compiled);

        private static readonly Regex SceneLine = new(@"=>\s*""(?<line>[^""]+)""", RegexOptions.Compiled);

        //A LoadingDone or a loaded callback handed anything but a literal (a variable, a format) could not be checked
        private static readonly Regex NotALiteral = new(@"LoadingDone\((?!""|LoadingLines\.Scene\(kind\)\)|line\))|loaded\?\.Invoke\((?!"")",
            RegexOptions.Compiled);

        private static readonly Regex TableRow = new(@"^\s*\(""(?<line>[^""]+)"",\s*(?<seconds>[0-9.]+)f\),\s*$", RegexOptions.Compiled);

        private static readonly Regex TotalRow = new(@"^\s*\(TOTAL_KEY,\s*(?<seconds>[0-9.]+)f\),\s*$", RegexOptions.Compiled);

        private const string DESKTOP = "ReferenceTimeline", POTATO = "PotatoReferenceTimeline";

        [Fact]
        public void Every_line_the_load_prints_is_in_the_reference_timeline()
        {
            HashSet<string> table = ReferenceLines(DESKTOP, out _, out _);
            string[] missing = PrintedLines().Where(line => !table.Contains(line)).ToArray();
            Assert.True(missing.Length == 0, "Not in LoadingScreen.ReferenceTimeline: " + string.Join(", ", missing.Select(l => $"'{l}'")));
        }

        [Theory]
        [InlineData(DESKTOP)]
        [InlineData(POTATO)]
        public void A_reference_timeline_names_no_line_the_load_no_longer_prints(string table)
        {
            HashSet<string> printed = PrintedLines().ToHashSet();
            string[] stale = ReferenceLines(table, out _, out _).Where(line => !printed.Contains(line)).ToArray();
            Assert.True(stale.Length == 0, $"In LoadingScreen.{table} but printed nowhere: " + string.Join(", ", stale.Select(l => $"'{l}'")));
        }

        [Theory]
        [InlineData(DESKTOP)]
        [InlineData(POTATO)]
        public void A_reference_timeline_runs_forward_and_ends_at_its_total(string table)
        {
            ReferenceLines(table, out List<float> seconds, out float total);
            Assert.NotEmpty(seconds);
            for (int i = 1; i < seconds.Count; i++)
                Assert.True(seconds[i] >= seconds[i - 1], $"{table} row {i} ({seconds[i]}) is earlier than the row before it ({seconds[i - 1]})");

            Assert.False(float.IsNaN(total), $"{table} has no TOTAL_KEY row");
            Assert.True(total >= seconds[^1], $"{table}'s total is shorter than its last line");
        }

        /// <summary>
        /// A backdrop the scenes' table does not name falls to the cities' line and prints it twice (the review of #1329): every
        /// scene <c>SceneRenderer</c> reports built has a case of its own in <c>LoadingLines.Scene</c>.
        /// </summary>
        [Fact]
        public void Every_backdrop_the_renderer_builds_has_a_line_of_its_own()
        {
            string renderer = File.ReadAllText(Path.Combine(Repository.Find("BS3DLibs"), "Prazsky.Core", "Render", "Scenes", "SceneRenderer.cs"));
            string[] built = Regex.Matches(renderer, @"backdropBuilt\?\.Invoke\(SceneKind\.(?<kind>\w+)\)").Select(m => m.Groups["kind"].Value).ToArray();
            Assert.True(built.Length >= 19, $"only {built.Length} backdrops are reported built");

            HashSet<string> named = SceneCases();
            string[] unnamed = built.Where(kind => !named.Contains(kind)).ToArray();
            Assert.True(unnamed.Length == 0, "Built with no line of its own in LoadingLines.Scene: " + string.Join(", ", unnamed));

            //Seen to fire: a scene the table does not name is caught
            Assert.DoesNotContain("City", named);
        }

        private static HashSet<string> SceneCases() =>
            Regex.Matches(File.ReadAllText(Path.Combine(Repository.Find("Game"), "Loading", "LoadingLines.cs")), @"SceneKind\.(?<kind>\w+)\s*=>")
                .Select(m => m.Groups["kind"].Value).ToHashSet();

        [Fact]
        public void Every_printed_line_is_a_literal()
        {
            foreach (string path in GameSources())
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = lines[i].Trim();
                    if (code.StartsWith("//", StringComparison.Ordinal) || code.StartsWith("///", StringComparison.Ordinal)) continue;
                    if (code.Contains("void LoadingDone(", StringComparison.Ordinal)) continue;
                    Match match = NotALiteral.Match(code);
                    Assert.False(match.Success, $"{Path.GetFileName(path)}:{i + 1} prints a line that is not a literal: '{code}'");
                }
            }
        }

        /// <summary>
        /// Every frame reaches a phone's display (#1341): MonoGame's Android <c>GraphicsDevice.Present</c> swaps nothing and the
        /// load runs before the first <c>Draw</c>, so <c>Render</c> calls the <c>Swap</c> hook right after <c>Present</c>, and the
        /// Android activity hands it the game view's <c>SwapBuffers</c> before the game runs. Without either the phone was
        /// black for the whole load. Read off the source: no test can start a phone.
        /// </summary>
        [Fact]
        public void A_phone_swaps_every_frame_the_screen_presents()
        {
            string render = Repository.Body(Repository.Code("Game", "Loading", "LoadingScreen.cs"), "private void Render(");
            Assert.Matches(@"_device\.Present\(\);\s*Swap\?\.Invoke\(\);\s*\}$", render);

            string activity = Repository.Body(Repository.Code("GameAndroid", "MainActivity.cs"), "protected override void OnCreate(");
            int hook = activity.IndexOf("Loading.LoadingScreen.Swap = view.SwapBuffers;", StringComparison.Ordinal);
            Assert.True(hook >= 0, "MainActivity never hands the loading screen the view's SwapBuffers");
            Assert.True(hook < activity.IndexOf("_game.Run();", StringComparison.Ordinal), "the hook is set after the game runs, and the load is in its first frame");
        }

        /// <summary>The rule's failing branches, seen to fire (BestPractices section 10): a line missing from the table and a non-literal.</summary>
        [Fact]
        public void The_checks_fire_on_a_line_the_table_lacks_and_on_a_non_literal()
        {
            Assert.Matches(Printed, @"LoadingDone(""Inflating the bubbles"");");
            Assert.Matches(Printed, @"loaded?.Invoke(""Cueing the music"");");
            Assert.DoesNotContain("Juggling the penguins", ReferenceLines(DESKTOP, out _, out _));
            Assert.Matches(NotALiteral, @"LoadingDone(name);");
            Assert.Matches(NotALiteral, @"LoadingDone($""Picking {scene}"");");
            Assert.Matches(NotALiteral, @"loaded?.Invoke(text);");
            Assert.DoesNotMatch(NotALiteral, @"kind => LoadingDone(LoadingLines.Scene(kind)))");
        }

        private static IEnumerable<string> PrintedLines()
        {
            foreach (string path in GameSources())
                foreach (Match match in Printed.Matches(File.ReadAllText(path)))
                    yield return match.Groups["line"].Value;

            foreach (Match match in SceneLine.Matches(File.ReadAllText(Path.Combine(Repository.Find("Game"), "Loading", "LoadingLines.cs"))))
                yield return match.Groups["line"].Value;
        }

        private static HashSet<string> ReferenceLines(string table, out List<float> seconds, out float total)
        {
            string[] source = File.ReadAllLines(LoadingScreenSource());
            int start = Array.FindIndex(source, line => line.Contains($" {table} =", StringComparison.Ordinal));
            Assert.True(start >= 0, $"LoadingScreen.cs has no {table}");

            HashSet<string> lines = new();
            seconds = new List<float>();
            total = float.NaN;
            for (int i = start + 1; i < source.Length && !source[i].Trim().StartsWith("};", StringComparison.Ordinal); i++)
            {
                Match totalRow = TotalRow.Match(source[i]);
                if (totalRow.Success) total = float.Parse(totalRow.Groups["seconds"].Value, System.Globalization.CultureInfo.InvariantCulture);
                Match row = TableRow.Match(source[i]);
                if (!row.Success) continue;
                Assert.True(lines.Add(row.Groups["line"].Value), $"'{row.Groups["line"].Value}' is in the table twice");
                seconds.Add(float.Parse(row.Groups["seconds"].Value, System.Globalization.CultureInfo.InvariantCulture));
            }
            return lines;
        }

        private static string LoadingScreenSource() => Path.Combine(Repository.Find("Game"), "Loading", "LoadingScreen.cs");

        private static string[] GameSources()
        {
            string game = Repository.Find("Game");
            return Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                    && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                .ToArray();
        }
    }
}
