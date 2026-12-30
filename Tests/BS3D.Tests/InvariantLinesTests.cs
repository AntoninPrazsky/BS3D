using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// A line the Game prints for a script to read is formatted whole in the invariant culture. <c>FormattableString.Invariant</c> covers the
    /// holes of its own string and not a second interpolated string inside one of them, which is a finished string by the time it gets
    /// there: on a Czech machine the <c>[water]</c> line held decimal points and decimal commas together (#1419).
    /// </summary>
    public class InvariantLinesTests
    {
        private const string CALL = "FormattableString.Invariant(";

        [Fact]
        public void No_interpolated_string_is_finished_inside_an_invariant_one()
        {
            string game = Path.GetDirectoryName(Repository.Find("Game", "Game.csproj"))!;
            string[] sources = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")).ToArray();
            Assert.True(sources.Length > 100);

            int calls = 0;
            var faults = new List<string>();
            foreach (string source in sources)
            {
                string code = File.ReadAllText(source);
                for (int at = code.IndexOf(CALL, StringComparison.Ordinal); at >= 0; at = code.IndexOf(CALL, at + 1, StringComparison.Ordinal))
                {
                    calls++;
                    if (HoldsAnother(code, at + CALL.Length)) faults.Add($"{Path.GetFileName(source)}:{code.Take(at).Count(c => c == '\n') + 1}");
                }
            }
            Assert.True(calls > 50);
            Assert.Empty(faults);
        }

        [Theory]
        [InlineData("$\"{a:F1}, heard: {(b ? \"-\" : $\"level {c:F2}\")}\")", true)]
        [InlineData("$\"{a:F1}, {(b ? \"-\" : \"+\")} {{as it is}}\") + $\"{c}\"", false)]
        public void The_scan_tells_the_two_apart(string argument, bool holds) => Assert.Equal(holds, HoldsAnother(argument, 0));

        //Whether the interpolated string that begins at 'at' has another inside one of its holes
        private static bool HoldsAnother(string code, int at)
        {
            while (char.IsWhiteSpace(code[at])) at++;
            if (code[at] != '$' || code[at + 1] != '"') return false;

            int depth = 0;
            for (int i = at + 2; i < code.Length; i++)
            {
                char c = code[i];
                if (depth == 0)
                {
                    if (c == '\\') i++;
                    else if (c == '{' && code[i + 1] == '{') i++;
                    else if (c == '{') depth = 1;
                    else if (c == '"') return false;
                }
                else if (c == '{') depth++;
                else if (c == '}') depth--;
                else if (c == '"')
                {
                    if (code[i - 1] == '$') return true;
                    for (i++; code[i] != '"'; i++) if (code[i] == '\\') i++;
                }
            }
            return false;
        }
    }
}
