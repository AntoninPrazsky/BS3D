using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace BS3D.Tests
{
    /// <summary>
    /// The repository the test assembly was built in, for the tests that read its files: a level, a shader, a source no test
    /// can compile. One copy of what some sixty test files each wrote for themselves (#1251). What such a test is worth, and
    /// when to write one, is in <c>docs/formats-and-tools/logic-tests.md</c>.
    /// </summary>
    internal static class Repository
    {
        private static readonly Lazy<string> Found = new(() =>
        {
            for (DirectoryInfo directory = new(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
                if (File.Exists(Path.Combine(directory.FullName, "Game.sln"))) return directory.FullName;

            throw new DirectoryNotFoundException("No Game.sln was found above the test assembly.");
        });

        /// <summary>The folder <c>Game.sln</c> stands in.</summary>
        public static string Root => Found.Value;

        /// <summary>The full path of a file or a folder of the repository, named from its root. Throws where there is none.</summary>
        public static string Find(params string[] relative)
        {
            string path = Path.GetFullPath(Path.Combine(Root, Path.Combine(relative)));
            if (File.Exists(path) || Directory.Exists(path)) return path;

            throw new FileNotFoundException($"The repository has no {Path.Combine(relative)}.");
        }

        /// <summary>The text of a file of the repository.</summary>
        public static string Text(params string[] relative) => File.ReadAllText(Find(relative));

        /// <summary>The text of a source without its line comments, so a word in a note is not taken for code.</summary>
        public static string Code(params string[] relative) => WithoutComments(Text(relative));

        /// <summary><see cref="Code"/> of a shared effect's source, named from <c>Content/Shaders</c>.</summary>
        public static string Shader(params string[] relative) =>
            Code("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", Path.Combine(relative));

        public static string WithoutComments(string source) => Regex.Replace(source, @"//[^\r\n]*", string.Empty);

        /// <summary>The body of a function or a method: from the brace after its signature to the closing one at its depth.</summary>
        public static string Body(string code, string signature)
        {
            int start = code.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, $"The source has no {signature}");

            int open = code.IndexOf('{', start), depth = 0;
            for (int i = open; i >= 0 && i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}' && --depth == 0) return code.Substring(open, i - open + 1);
            }

            throw new InvalidDataException($"The body of {signature} never closes.");
        }

        /// <summary>The value of a shader's <c>static const float</c>, its expression worked out (some are written as fractions).</summary>
        public static double Constant(string code, string name)
        {
            Match match = Regex.Match(code, $@"static\s+const\s+float\s+{name}\s*=\s*([^;]+);");
            Assert.True(match.Success, $"The shader has no static const float {name}");

            return Convert.ToDouble(new DataTable().Compute(match.Groups[1].Value.Trim(), null), CultureInfo.InvariantCulture);
        }

        /// <summary>Every call of a function in a source, with its whole argument list (nested parentheses included).</summary>
        public static string[] Calls(string code, string function)
        {
            List<string> calls = new();
            foreach (Match match in Regex.Matches(code, $@"\b{function}\s*\("))
            {
                int depth = 0;
                for (int i = match.Index + match.Length - 1; i < code.Length; i++)
                {
                    if (code[i] == '(') depth++;
                    else if (code[i] == ')' && --depth == 0)
                    {
                        calls.Add(code.Substring(match.Index, i - match.Index + 1));
                        break;
                    }
                }
            }

            return calls.ToArray();
        }
    }
}
