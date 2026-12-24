using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The loss boundary has one name in everything a player reads, "the net" (#1356, docs/glossary.md): the owner's ruling of
    /// 2026-12-23, after the red line stopped being only red (#1355) and "the line" alone had been too general. This reads every
    /// string literal of the game's sources and the website's pages and refuses the old names coming back. A literal in a log
    /// line (a statement that writes to the console, or one opening on a "[tag]") is not the player's to read, and a comment is
    /// not a literal.
    /// </summary>
    public class PlayerTextNamesTests
    {
        private static readonly Regex OLD_NAMES = new(@"\bred[\s-]+line\b|\b(the|this|that)\s+line\b|\b(loss|losing|death)\s+line\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly string[] SOURCE_ROOTS = { "Game", "GamePi", "GameAndroid" };

        [Fact]
        public void NoTextOfTheGamesNamesTheNetByAnOldName()
        {
            List<string> read = new();
            List<string> faults = new();

            foreach (string root in SOURCE_ROOTS)
                foreach (string file in Directory.GetFiles(Path.Combine(Repository.Root, root), "*.cs", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(Repository.Root, file).Replace('\\', '/');
                    if (relative.Split('/').Any(part => part is "bin" or "obj")) continue;

                    foreach (string literal in PlayerLiterals(File.ReadAllText(file)))
                    {
                        read.Add(literal);
                        if (OLD_NAMES.IsMatch(literal)) faults.Add($"{relative}: \"{literal}\"");
                    }
                }

            //A scan that read nothing would pass: it has to have met the card that states the rule and the Help page's heading
            Assert.Contains("Keep the cluster above the net", read);
            Assert.Contains("The net", read);
            Assert.True(faults.Count == 0, "the loss boundary is \"the net\" to a player:\n" + string.Join("\n", faults));
        }

        [Fact]
        public void NoPageOfTheWebsiteNamesTheNetByAnOldName()
        {
            //The blog's posts are a record of their day and keep their own words; the pages are what the game is said to be today
            string web = Path.Combine(Repository.Root, "Web", "src");
            List<string> pages = Directory.GetFiles(web, "*.njk").Concat(Directory.GetFiles(Path.Combine(web, "_includes"), "*.njk"))
                .Append(Path.Combine(Repository.Root, "README.md")).ToList();

            Assert.Contains(pages, p => p.EndsWith("index.njk", StringComparison.Ordinal));
            foreach (string page in pages)
            {
                string text = Regex.Replace(File.ReadAllText(page), @"\{#.*?#\}|<!--.*?-->", " ", RegexOptions.Singleline);
                Match old = OLD_NAMES.Match(Regex.Replace(text, @"\s+", " "));
                Assert.False(old.Success, $"{Path.GetFileName(page)} still says \"{old.Value}\"");
            }
        }

        [Fact]
        public void TheReaderTakesAPlayersTextAndLeavesALogAndAComment()
        {
            const string source = """
                // the red line, in a comment
                /* and the line, in another */
                Console.WriteLine($"[x] under the line at {t}");
                Log("[line] back above the line" + $" by {n}");
                char quote = '"';
                var caption = $"Keep {(a ? "the red line" : "clear")} of it";
                var other = "Under the line";
                var split = "Broken over the " + "line's end";
                """;

            List<string> literals = PlayerLiterals(source).ToList();

            Assert.Equal(new[] { "Keep  of it", "the red line", "clear", "Keep  of itthe red lineclear", "Under the line",
                "Broken over the ", "line's end", "Broken over the line's end" }, literals);
            Assert.Contains("Broken over the line's end", literals.Where(l => OLD_NAMES.IsMatch(l)));
        }

        /// <summary>
        /// The string literals of a C# source that a player could read: every literal outside comments, but for those of a
        /// statement that writes to the console or whose first literal opens a log's "[tag]". An interpolated string is one
        /// literal of its own text, and the strings in its holes are literals beside it. A statement of several literals is also
        /// returned joined: a long text is a sum of literals broken wherever the line ran out, so a name can stand across two.
        /// </summary>
        private static IEnumerable<string> PlayerLiterals(string source)
        {
            List<string> result = new();
            List<string> statement = new();
            StringBuilder code = new();

            void EndStatement()
            {
                if (!code.ToString().Contains("Console.", StringComparison.Ordinal) && !(statement.Count > 0 && statement[0].StartsWith('[')))
                {
                    result.AddRange(statement);
                    if (statement.Count > 1) result.Add(string.Concat(statement));
                }
                statement.Clear();
                code.Clear();
            }

            int i = 0;
            while (i < source.Length)
            {
                char c = source[i];
                if (c == ';' || c == '{' || c == '}')
                {
                    EndStatement();
                    i++;
                }
                else if (!Skipped(source, ref i, statement))
                {
                    code.Append(c);
                    i++;
                }
            }

            EndStatement();
            return result;
        }

        //Steps over a comment, a character literal or a string at i, taking the string's literals; false where none begins there
        private static bool Skipped(string source, ref int i, List<string> literals)
        {
            char c = source[i];
            char next = i + 1 < source.Length ? source[i + 1] : '\0';

            if (c == '/' && next == '/')
            {
                int end = source.IndexOf('\n', i);
                i = end < 0 ? source.Length : end;
                return true;
            }
            if (c == '/' && next == '*')
            {
                int end = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? source.Length : end + 2;
                return true;
            }
            if (c == '\'')
            {
                int end = source.IndexOf('\'', i + (next == '\\' ? 3 : 2));
                i = end < 0 ? source.Length : end + 1;
                return true;
            }

            int quote = i;
            bool interpolated = false, verbatim = false;
            while (quote < source.Length && (source[quote] == '$' || source[quote] == '@'))
            {
                interpolated |= source[quote] == '$';
                verbatim |= source[quote] == '@';
                quote++;
            }
            if (quote >= source.Length || source[quote] != '"') return false;

            //A raw string (three quotes or more) ends at the same run of quotes
            int quotes = 0;
            while (quote + quotes < source.Length && source[quote + quotes] == '"') quotes++;
            if (quotes >= 3)
            {
                string fence = new('"', quotes);
                int end = source.IndexOf(fence, quote + quotes, StringComparison.Ordinal);
                literals.Add(source[(quote + quotes)..end]);
                i = end + quotes;
                return true;
            }

            //The string stands before the ones in its holes, so a statement's literals joined read in the order they are written
            int place = literals.Count;
            StringBuilder text = new();
            int at = quote + 1;
            while (at < source.Length)
            {
                char ch = source[at];
                char following = at + 1 < source.Length ? source[at + 1] : '\0';

                if (verbatim && ch == '"' && following == '"') { text.Append('"'); at += 2; continue; }
                if (ch == '"') break;
                if (!verbatim && ch == '\\') { text.Append(following); at += 2; continue; }
                if (interpolated && ((ch == '{' && following == '{') || (ch == '}' && following == '}'))) { text.Append(ch); at += 2; continue; }

                if (interpolated && ch == '{')
                {
                    //A hole: code, whose own strings are literals too, up to the brace that closes it
                    int depth = 1;
                    at++;
                    while (at < source.Length && depth > 0)
                    {
                        if (Skipped(source, ref at, literals)) continue;
                        if (source[at] == '{') depth++;
                        else if (source[at] == '}') depth--;
                        at++;
                    }
                    continue;
                }

                text.Append(ch);
                at++;
            }

            literals.Insert(place, text.ToString());
            i = at + 1;
            return true;
        }
    }
}
