using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// One helper name, one function, across the shared effects (#1318). Every effect compiles on its own, so two of them
    /// may each define a function under the same name and nothing complains. That is how a copy drifts unseen (#579: the
    /// aurora's floor had wandered from the forest's) and how two different functions come to share a name a reader takes
    /// for one: Space.fx's value-noise <c>Fbm3</c> stood beside <c>Noise.fxh</c>'s gradient one, and HLSL would have
    /// overloaded the two had Space.fx ever included the header. So a function defined in two files of
    /// <c>Content/Shaders</c> is refused, with two exceptions. A pass's entry point is each effect's own by design (every
    /// post pass has its <c>MainVS</c>). The terrain's own names are kept alike on purpose: every terrain effect describes its
    /// ground as <see cref="TerrainNames"/>. A helper that is the same in both files belongs in a header (#581). One that
    /// differs is named for whose it is, as <c>MarsCraterLayer</c> beside the Moon's <c>CraterLayer</c>. The rule and
    /// its reasons are in "One name, one function" in <c>docs/rendering/noise-and-shared-headers.md</c>.
    /// </summary>
    public class ShaderHelperNamesTests
    {
        /// <summary>The names every terrain effect gives its own ground, so its mirror, its probe and its shadow read alike.</summary>
        private static readonly HashSet<string> TerrainNames = new(StringComparer.Ordinal) { "TerrainHeight", "TerrainHeightAt", "PlainHeight" };

        //A function's signature at the start of a line: modifiers, a return type, a name and the opening parenthesis. The
        //parameters may run over several lines, so the rest is found by matching parentheses, not by the pattern.
        private static readonly Regex Signature = new(@"^[ \t]*(?:(?:static|inline|precise)\s+)*(?<type>[A-Za-z_]\w*)\s+(?<name>[A-Za-z_]\w*)\s*\(",
            RegexOptions.Multiline);

        //What the pattern above takes for a return type or a name in lines that are not definitions
        private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
            { "return", "if", "else", "for", "while", "do", "switch", "case", "technique", "pass", "struct", "sampler", "texture", "cbuffer" };

        private static readonly Regex EntryPoint = new(@"\bcompile\s+\w+\s+(?<name>[A-Za-z_]\w*)\s*\(");

        private record Definition(string File, string Name, int Line);

        [Fact]
        public void EveryHelperNameBelongsToOneEffect()
        {
            string[] offences = Offences(SharedEffects());

            Assert.True(offences.Length == 0,
                "A helper of the same name is defined in more than one effect. If it is the same function, move it into a header "
                + "and include that; if it is not, name it for whose it is (docs/rendering/noise-and-shared-headers.md):\n"
                + string.Join("\n", offences));
        }

        /// <summary>
        /// The sweep sees what it judges, so a pass above is not a sweep that found nothing: the shared header's <c>Fbm3</c>, a
        /// signature whose parameters run over two lines, the entry points the rule lets repeat and the terrain names it
        /// lets repeat, each where it stands today.
        /// </summary>
        [Fact]
        public void TheSweepSeesTheDefinitionsItJudges()
        {
            (string File, string Text)[] effects = SharedEffects();
            Definition[] definitions = effects.SelectMany(e => Definitions(e.File, e.Text)).ToArray();
            HashSet<string> entries = EntryPoints(effects);

            Assert.True(definitions.Length > 800, $"The sweep found only {definitions.Length} functions in the shared effects");
            Assert.Contains(definitions, d => d.Name == "Fbm3" && d.File == "Noise.fxh");
            //In Mars.fx's own part since #1317: the sweep reads the folders an effect keeps its parts in
            Assert.Contains(definitions, d => d.Name == "MarsCraterLayer" && d.File.StartsWith("Mars", StringComparison.Ordinal));
            Assert.Contains(definitions, d => d.Name == "CraterLayer" && d.File == "Moon.fx");
            //Moon.fx's CraterLayer declares its parameters over two lines
            Assert.Contains("float2 sunDir, float shadowSlope, float pixelCells,\n", Repository.Text("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Moon.fx").Replace("\r\n", "\n"));

            Assert.Contains("MainPS", entries);
            Assert.True(definitions.Where(d => d.Name == "StandPS").Select(d => d.File).Distinct().Count() > 1, "No two effects define StandPS");
            foreach (string name in TerrainNames)
                Assert.True(definitions.Where(d => d.Name == name).Select(d => d.File).Distinct().Count() > 1,
                    $"{name} is defined in fewer than two effects, so its exemption covers nothing");
        }

        /// <summary>The rule on two effects made up for it: a helper the two share by name is told, an entry point is not.</summary>
        [Fact]
        public void ASecondHelperOfTheSameNameIsTold()
        {
            const string first = "float Hash(float2 p)\n{\n    return frac(p.x * p.y);\n}\nfloat4 MainPS(float2 uv : TEXCOORD0) : COLOR\n{\n    return Hash(uv);\n}\n"
                + "technique T { pass P { PixelShader = compile ps_4_0 MainPS(); } }\n";
            const string second = "float Hash(float n,\n    float salt)\n{\n    return frac(sin(n) * salt);\n}\nfloat4 MainPS(float2 uv : TEXCOORD0) : COLOR\n{\n    return Hash(uv.x, 7.0);\n}\n"
                + "technique T { pass P { PixelShader = compile ps_4_0 MainPS(); } }\n";

            string[] offences = Offences(new[] { ("A.fx", first), ("B.fx", second) });

            Assert.Equal(new[] { "Hash: A.fx:1, B.fx:1" }, offences);
        }

        private static string[] Offences((string File, string Text)[] effects)
        {
            HashSet<string> entries = EntryPoints(effects);

            return effects.SelectMany(e => Definitions(e.File, e.Text))
                .GroupBy(d => d.Name, StringComparer.Ordinal)
                .Where(g => g.Select(d => d.File).Distinct(StringComparer.Ordinal).Count() > 1)
                .Where(g => !entries.Contains(g.Key) && !TerrainNames.Contains(g.Key))
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => $"{g.Key}: {string.Join(", ", g.OrderBy(d => d.File, StringComparer.Ordinal).Select(d => $"{d.File}:{d.Line}"))}")
                .ToArray();
        }

        private static HashSet<string> EntryPoints((string File, string Text)[] effects) =>
            effects.SelectMany(e => EntryPoint.Matches(e.Text).Select(m => m.Groups["name"].Value)).ToHashSet(StringComparer.Ordinal);

        /// <summary>Every function the text defines (a signature followed by a body, not a declaration or a call).</summary>
        private static IEnumerable<Definition> Definitions(string file, string text)
        {
            int line = 1, counted = 0;
            foreach (Match match in Signature.Matches(text))
            {
                for (; counted < match.Index; counted++)
                    if (text[counted] == '\n') line++;

                if (Keywords.Contains(match.Groups["type"].Value) || Keywords.Contains(match.Groups["name"].Value)) continue;

                int i = match.Index + match.Length - 1, depth = 0;
                for (; i < text.Length; i++)
                {
                    if (text[i] == '(') depth++;
                    else if (text[i] == ')' && --depth == 0) break;
                }

                int k = i + 1;
                while (k < text.Length && char.IsWhiteSpace(text[k])) k++;
                if (k < text.Length && text[k] == ':')
                    while (k < text.Length && text[k] != '{' && text[k] != ';') k++;

                if (k < text.Length && text[k] == '{')
                    yield return new Definition(file, match.Groups["name"].Value, line);
            }
        }

        /// <summary>Every effect and header of <c>Prazsky.Shaders</c>, its path from <c>Content/Shaders</c>, its comments blanked
        /// (a block comment keeps its line breaks, so a line number stays the file's).</summary>
        private static (string File, string Text)[] SharedEffects()
        {
            string root = Repository.Find("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders");

            return Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(p => p.EndsWith(".fx", StringComparison.Ordinal) || p.EndsWith(".fxh", StringComparison.Ordinal))
                .Select(p => (Path.GetRelativePath(root, p).Replace('\\', '/'), Uncommented(File.ReadAllText(p).Replace("\r\n", "\n"))))
                .OrderBy(e => e.Item1, StringComparer.Ordinal)
                .ToArray();
        }

        private static string Uncommented(string text) =>
            Repository.WithoutComments(Regex.Replace(text, @"/\*.*?\*/", m => new string('\n', m.Value.Count(c => c == '\n')), RegexOptions.Singleline));
    }
}
