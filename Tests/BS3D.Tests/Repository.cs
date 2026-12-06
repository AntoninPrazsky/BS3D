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

        /// <summary>
        /// The full path of a source of <c>Prazsky.Core</c> named by its file name alone, wherever in the library it stands (#1312):
        /// <c>Render/</c> is sorted into folders by what each file is, and a test that spelled the folder out broke at every move.
        /// Throws where no source or more than one has the name, so a second file of the same name is told, not guessed between.
        /// </summary>
        public static string CoreSource(string fileName)
        {
            if (!CoreSources.Value.TryGetValue(fileName, out List<string> paths))
                throw new FileNotFoundException($"Prazsky.Core has no source named {fileName}.");
            if (paths.Count > 1)
                throw new InvalidOperationException($"Prazsky.Core has {paths.Count} sources named {fileName}: {string.Join(", ", paths)}.");
            return paths[0];
        }

        //Every source of Prazsky.Core by its file name, the build's output left out (obj holds generated sources)
        private static readonly Lazy<Dictionary<string, List<string>>> CoreSources = new(() =>
        {
            string core = Find("BS3DLibs", "Prazsky.Core");
            Dictionary<string, List<string>> byName = new(StringComparer.Ordinal);

            foreach (string path in Directory.EnumerateFiles(core, "*.cs", SearchOption.AllDirectories))
            {
                string first = Path.GetRelativePath(core, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
                if (first is "bin" or "obj") continue;

                string name = Path.GetFileName(path);
                if (!byName.TryGetValue(name, out List<string> paths)) byName[name] = paths = new List<string>();
                paths.Add(path);
            }

            return byName;
        });

        /// <summary><see cref="Code"/> of a shared effect's source, named from <c>Content/Shaders</c>, with its own parts written in
        /// (<see cref="ShaderText"/>).</summary>
        public static string Shader(params string[] relative) => WithoutComments(ShaderText(relative));

        /// <summary>
        /// The text of a shared effect's source, named from <c>Content/Shaders</c>, with the parts it keeps in a folder of its own
        /// written in where their includes stand (<c>#include "Mars/Field.fxh"</c>, #1317), so a test reads the effect whole
        /// whichever file now holds the line it checks. A header shared between effects (<c>"Noise.fxh"</c>, a part's
        /// <c>"../Rocks.fxh"</c>) stays an include line, as it always was.
        /// </summary>
        public static string ShaderText(params string[] relative)
        {
            string[] path = new string[relative.Length + 4];
            new[] { "BS3DLibs", "Prazsky.Shaders", "Content", "Shaders" }.CopyTo(path, 0);
            relative.CopyTo(path, 4);
            return WithOwnParts(Text(path));
        }

        //An include that names a folder of Content/Shaders is a part of the effect, not a header other effects share. The part
        //ends with the line break its include line already has, so the text is the one the effect held before it was cut.
        private static readonly Regex OwnPart = new(@"^[ \t]*#include\s+""(?<part>[A-Za-z_]\w*/[^""]+)""[^\r\n]*", RegexOptions.Multiline);

        private static string WithOwnParts(string source) => OwnPart.Replace(source, include =>
        {
            string part = ShaderText(include.Groups["part"].Value.Split('/'));
            return part.EndsWith('\n') ? part[..^1] : part;
        });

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
