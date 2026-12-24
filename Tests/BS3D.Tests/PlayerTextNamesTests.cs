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
    /// Each element of the game has one name in everything a player reads (#1356, docs/glossary.md), chosen by the owner: the
    /// net, the glass ceiling, the cannon, special balls and the funnel. This reads every string literal of the game's sources
    /// and the website's pages and refuses the old names coming back (<see cref="OLD_NAMES"/>). A literal in a log line (a
    /// statement that writes to the console, or one opening on a "[tag]") is not the player's to read, nor is the name of a
    /// chapter intro's shot, which only its log line says, and a comment is not a literal.
    /// </summary>
    public class PlayerTextNamesTests
    {
        //The one name, and what it is not called any more. "The glass" alone is refused but where it names the ball, which Help
        //and the cards call Glass; "the ceiling" alone because a cave and a tent have one too. Each with an article: a list's
        //"glass, stone" is the balls, and "ceiling" by itself is a key. No word boundary after "glass ceiling": the literals of a
        //statement are also read joined, where the next one may begin at once
        private static readonly (string Name, Regex Old)[] OLD_NAMES =
        {
            ("the net", Old(@"\bred[\s-]+line\b|\b(the|this|that)\s+line\b|\b(loss|losing|death)\s+line\b")),
            ("the glass ceiling", Old(@"\b(the|this|that)\s+glass\b(?!\s+(ceiling|ball))|\b(the|this|that)\s+ceiling\b|\bsheet\s+of\s+glass\b")),
            ("the cannon", Old(@"\bguns?\b")),
            ("special balls", Old(@"\bodd[\s-]+balls?\b")),
            ("the funnel", Old(@"\b(the|this|that)\s+drain\b")),
        };

        private static Regex Old(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>What a text calls by an old name, worded as what to write instead, or null for nothing.</summary>
        private static string Fault(string text)
        {
            foreach ((string name, Regex old) in OLD_NAMES)
                if (old.Match(text) is { Success: true } match)
                    return $"\"{match.Value}\" is {name} to a player";

            return null;
        }

        private static readonly string[] SOURCE_ROOTS = { "Game", "GamePi", "GameAndroid" };

        [Fact]
        public void NoTextOfTheGamesNamesAnElementByAnOldName()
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
                        if (Fault(literal) is { } fault) faults.Add($"{relative}: {fault}: \"{literal}\"");
                    }
                }

            Assert.True(faults.Count == 0, "docs/glossary.md has one name for each element:\n" + string.Join("\n", faults));

            //A scan that read nothing would pass: it has to have met a card, a Help heading or a tab for each name a player reads
            Assert.Contains("Keep the cluster above the net", read);
            Assert.Contains("The net", read);
            Assert.Contains("The glass ceiling steps down", read);
            Assert.Contains("Walk the cannon round the field", read);
            Assert.Contains("SPECIAL BALLS", read);
        }

        [Fact]
        public void NoPageOfTheWebsiteNamesAnElementByAnOldName()
        {
            //The blog's posts are a record of their day and keep their own words; the pages are what the game is said to be today
            string web = Path.Combine(Repository.Root, "Web", "src");
            List<string> pages = Directory.GetFiles(web, "*.njk").Concat(Directory.GetFiles(Path.Combine(web, "_includes"), "*.njk"))
                .Append(Path.Combine(web, "_data", "site.json")).Append(Path.Combine(Repository.Root, "README.md")).ToList();

            Assert.Contains(pages, p => p.EndsWith("index.njk", StringComparison.Ordinal));
            foreach (string page in pages)
            {
                string text = Regex.Replace(File.ReadAllText(page), @"\{#.*?#\}|<!--.*?-->", " ", RegexOptions.Singleline);
                string fault = Fault(Regex.Replace(text, @"\s+", " "));
                Assert.True(fault == null, $"{Path.GetFileName(page)}: {fault}");
            }
        }

        /// <summary>The texts the names replaced, one a place, each refused under the name it should carry.</summary>
        [Theory]
        [InlineData("THE GLASS", "the glass ceiling")]
        [InlineData("The glass steps down every {0} shots", "the glass ceiling")]
        [InlineData("A cluster of coloured balls hangs from a sheet of glass above a stone island.", "the glass ceiling")]
        [InlineData("Somebody in the ceiling throws a party for the pattern.", "the glass ceiling")]
        [InlineData("a swap, a brake for the ceiling, a cut", "the glass ceiling")]
        [InlineData("is the budget and the glass's step of a levelfile=", "the glass ceiling")]
        [InlineData("Walk the gun round the field", "the cannon")]
        [InlineData("ODD BALLS", "special balls")]
        [InlineData("Odd balls and power-ups.", "special balls")]
        [InlineData("down the drain", "the funnel")]
        [InlineData("the red line", "the net")]
        public void TheRuleNamesEachTextItReplaced(string text, string name)
        {
            Assert.EndsWith($"is {name} to a player", Fault(text));
        }

        /// <summary>And it lets the names themselves through, and the words that only look like an old one.</summary>
        [Theory]
        [InlineData("GLASS CEILING")]
        [InlineData("The glass ceiling follows what you clear")]
        [InlineData("Glass takes the first colour that touches it")]
        [InlineData("Glass your shot colours, when it falls with the group")]
        [InlineData("the glass ball beside it")]
        [InlineData("Bombs, glass, stone, buckshot and more")]
        [InlineData("The time bonus drains every second")]
        [InlineData("SPECIAL BALLS")]
        public void TheRuleLetsTheNamesThrough(string text)
        {
            Assert.Null(Fault(text));
        }

        [Fact]
        public void TheReaderTakesAPlayersTextAndLeavesALogAndAComment()
        {
            const string source = """
                // the red line, in a comment
                /* and the line, in another */
                Console.WriteLine($"[x] under the line at {t}");
                Log("[line] back above the line" + $" by {n}");
                return new IntroShot("the line", path, 5f);
                char quote = '"';
                var caption = $"Keep {(a ? "the red line" : "clear")} of it";
                var other = "Under the line";
                var split = "Broken over the " + "line's end";
                """;

            List<string> literals = PlayerLiterals(source).ToList();

            Assert.Equal(new[] { "Keep  of it", "the red line", "clear", "Keep  of itthe red lineclear", "Under the line",
                "Broken over the ", "line's end", "Broken over the line's end" }, literals);
            Assert.Contains("Broken over the line's end", literals.Where(l => Fault(l) != null));
        }

        /// <summary>
        /// The string literals of a C# source that a player could read: every literal outside comments, but for those of a
        /// statement that writes to the console or the shots' log, whose first literal opens a log's "[tag]", or that names a
        /// chapter intro's shot (its name is the log's alone). An interpolated string is one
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
                string written = code.ToString();
                if (!written.Contains("Console.", StringComparison.Ordinal) && !written.Contains("new IntroShot(", StringComparison.Ordinal)
                    && !written.Contains("LogResolution(", StringComparison.Ordinal)
                    && !(statement.Count > 0 && statement[0].StartsWith('[')))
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
