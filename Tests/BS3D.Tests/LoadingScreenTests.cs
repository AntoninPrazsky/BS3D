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
    /// this project, so what is held is the source: every line the load prints is a constant, and the table names it.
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

        [Fact]
        public void Every_line_the_load_prints_is_in_the_reference_timeline()
        {
            HashSet<string> table = ReferenceLines(out _);
            string[] missing = PrintedLines().Where(line => !table.Contains(line)).ToArray();
            Assert.True(missing.Length == 0, "Not in LoadingScreen.ReferenceTimeline: " + string.Join(", ", missing.Select(l => $"'{l}'")));
        }

        [Fact]
        public void The_reference_timeline_names_no_line_the_load_no_longer_prints()
        {
            HashSet<string> printed = PrintedLines().ToHashSet();
            string[] stale = ReferenceLines(out _).Where(line => !printed.Contains(line)).ToArray();
            Assert.True(stale.Length == 0, "In LoadingScreen.ReferenceTimeline but printed nowhere: " + string.Join(", ", stale.Select(l => $"'{l}'")));
        }

        [Fact]
        public void The_reference_timeline_runs_forward_and_ends_at_its_total()
        {
            ReferenceLines(out List<float> seconds);
            Assert.NotEmpty(seconds);
            for (int i = 1; i < seconds.Count; i++)
                Assert.True(seconds[i] >= seconds[i - 1], $"row {i} ({seconds[i]}) is earlier than the row before it ({seconds[i - 1]})");

            string source = File.ReadAllText(LoadingScreenSource());
            Match total = Regex.Match(source, @"\(TOTAL_KEY,\s*(?<seconds>[0-9.]+)f\)");
            Assert.True(total.Success, "the table has no TOTAL_KEY row");
            Assert.True(float.Parse(total.Groups["seconds"].Value, System.Globalization.CultureInfo.InvariantCulture) >= seconds[^1],
                "the total is shorter than the last line");
        }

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

        /// <summary>The rule's failing branches, seen to fire (BestPractices section 10): a line missing from the table and a non-literal.</summary>
        [Fact]
        public void The_checks_fire_on_a_line_the_table_lacks_and_on_a_non_literal()
        {
            Assert.Matches(Printed, @"LoadingDone(""Inflating the bubbles"");");
            Assert.Matches(Printed, @"loaded?.Invoke(""Cueing the music"");");
            Assert.DoesNotContain("Juggling the penguins", ReferenceLines(out _));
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

        private static HashSet<string> ReferenceLines(out List<float> seconds)
        {
            string[] source = File.ReadAllLines(LoadingScreenSource());
            int start = Array.FindIndex(source, line => line.Contains("ReferenceTimeline =", StringComparison.Ordinal));
            Assert.True(start >= 0, "LoadingScreen.cs has no ReferenceTimeline");

            HashSet<string> lines = new();
            seconds = new List<float>();
            for (int i = start + 1; i < source.Length && !source[i].Trim().StartsWith("};", StringComparison.Ordinal); i++)
            {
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
