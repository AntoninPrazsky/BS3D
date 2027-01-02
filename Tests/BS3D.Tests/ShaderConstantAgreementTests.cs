using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The constants a shader and the C# beside it each state for themselves, held equal (#1318). A CPU mirror plants trees on
    /// the ground a shader draws, a host sizes the array a shader indexes, a Potato twin replays a shader's figure, and each
    /// copies the shader's constants by hand. #1134 is what a silent drift costs (a mirror stood up to 16 units off the
    /// drawn mountains), and a picture of the scene does not show it. Here every constant in <see cref="Mirrors"/> that both
    /// files define under one name, and every pair in <see cref="Renamed"/>, is read from both texts, worked out, and
    /// compared. A function C# copies term for term (<see cref="Transcriptions"/>) is held by its figures, the way #809
    /// retuned the cloud deck's second octave: no test can run the shader's half. A new copy goes into one of the lists in
    /// the same change. The list of every agreement and what guards each is "Agreements between a shader and C#" in
    /// <c>docs/rendering/noise-and-shared-headers.md</c>.
    /// </summary>
    public class ShaderConstantAgreementTests
    {
        /// <summary>A shader and a C# source that copies its constants under the same names. A shader under
        /// <c>GamePi/</c> is named from the repository's root, any other from <c>Content/Shaders</c>; a source under
        /// <c>Game/</c> from the root, any other by its file name in the libraries.</summary>
        private static readonly (string Shader, string Source)[] Mirrors =
        {
            ("Desert.fx", "TerrainMirror.cs"),
            ("Mountain.fx", "TerrainMirror.cs"),
            ("Outback.fx", "TerrainMirror.cs"),
            ("Mars.fx", "TerrainMirror.cs"),
            ("TropicalTerrain.fxh", "TerrainMirror.cs"),
            ("Mars.fx", "OffworldGround.cs"),
            ("Moon.fx", "OffworldGround.cs"),
            ("Mars.fx", "MarsBackdrop.cs"),
            ("Meadow.fx", "MeadowCarve.cs"),
            ("Meadow.fx", "MeadowPath.cs"),
            ("Meadow.fx", "MeadowTerrace.cs"),
            ("Meadow.fx", "MeadowPatch.cs"),
            ("Meadow.fx", "MeadowScatter.cs"),
            ("Meadow.fx", "MeadowFlowers.cs"),
            ("Meadow.fx", "MeadowButterflies.cs"),
            ("Meadow.fx", "MeadowDragonflies.cs"),
            ("Meadow.fx", "MeadowBees.cs"),
            ("Meadow.fx", "MeadowInsects.cs"),
            ("Meadow.fx", "MeadowInsectMesh.cs"),
            ("Volcano.fx", "VolcanoCountry.cs"),
            ("Volcano.fx", "VolcanoLava.cs"),
            ("LavaFountain.fx", "VolcanoLava.cs"),
            ("LavaFountain.fx", "VolcanoBackdrop.cs"),
            ("Outback.fx", "OutbackBackdrop.cs"),
            ("Savanna.fx", "SavannaBackdrop.cs"),
            ("Acacia.fx", "SavannaBackdrop.cs"),
            ("Flame.fx", "SavannaBackdrop.cs"),
            ("Cavern.fx", "CavernBackdrop.cs"),
            ("Cavern.fx", "CavernCelebration.cs"),
            ("Cavern.fx", "CavernDripstone.cs"),
            ("Circus.fx", "CircusBackdrop.cs"),
            ("Circus.fx", "CircusCelebration.cs"),
            ("CircusShow.fx", "CircusShowParticles.cs"),
            ("CircusShow.fx", "CircusBackdrop.cs"),
            ("Circus.fx", "Game/Effects/CircusLanding.cs"),
            ("Sea.fx", "SeaBackdrop.cs"),
            ("Sea.fx", "SeaSwell.cs"),
            ("Sea.fx", "SeaSurface.cs"),
            ("Splash.fxh", "SplashRenderer.cs"),
            ("Breakers.fx", "CavernBackdrop.cs"),
            ("CloudVolume.fx", "CloudVolumes.cs"),
            ("FarField.fxh", "SkyLightRig.cs"),
            ("SunShafts.fx", "SunShafts.cs"),
            ("LightCycle.fx", "PotatoLightCycles.cs"),
            ("Blast.fx", "Game/Effects/BlastSlots.cs"),
            ("GamePi/Shaders/Blast.fx", "Game/Effects/BlastSlots.cs"),
            ("Fireworks.fx", "Game/Effects/Fireworks.cs"),
            ("GamePi/Shaders/Fireworks.fx", "Game/Effects/Fireworks.cs"),
            ("Wormhole.fx", "Game/Effects/Wormhole.cs"),
            ("GamePi/Shaders/Wormhole.fx", "Game/Effects/Wormhole.cs"),
            ("LaserGrid.fx", "Game/Effects/LaserNetSpots.cs"),
            ("GamePi/Shaders/LaserGrid.fx", "Game/Effects/LaserNetSpots.cs"),
        };

        /// <summary>One constant under a name of its own on each side.</summary>
        private static readonly (string Shader, string ShaderName, string Source, string SourceName)[] Renamed =
        {
            ("Grid.fx", "GRID_LIFE_SIZE", "GridLife.cs", "SIZE"),
            ("Splash.fxh", "MAX_SPLASHES", "WaterSplashes.cs", "CAPACITY"),
            ("Splash.fxh", "SPLASH_LIFE", "WaterSplashes.cs", "LIFE"),
            ("StormClouds.fx", "BOLT_SEGMENTS", "StormBackdrop.cs", "STORM_BOLT_SEGMENTS"),
            ("InstancedModel/Lighting.fxh", "MAX_SCENE_LIGHTS", "SceneLights.cs", "MaxLights"),
            ("Forest.fx", "MAX_SCENE_LIGHTS", "SceneLights.cs", "MaxLights"),
            ("Savanna.fx", "MAX_SCENE_LIGHTS", "SceneLights.cs", "MaxLights"),
            ("Acacia.fx", "MAX_SCENE_LIGHTS", "SceneLights.cs", "MaxLights"),
            ("Mars.fx", "CRATER_CHANCE_0", "OffworldGround.cs", "MARS_CRATER_CHANCE_0"),
            ("Mars.fx", "CRATER_CHANCE_1", "OffworldGround.cs", "MARS_CRATER_CHANCE_1"),
            ("Mars.fx", "CRATER_CHANCE_2", "OffworldGround.cs", "MARS_CRATER_CHANCE_2"),
            ("Mars.fx", "CRATER_MIN_RADIUS", "OffworldGround.cs", "MARS_CRATER_MIN_RADIUS"),
            ("Mars.fx", "CRATER_MAX_RADIUS", "OffworldGround.cs", "MARS_CRATER_MAX_RADIUS"),
            ("Mars.fx", "TALUS_REACH", "OffworldGround.cs", "MARS_TALUS_REACH"),
        };

        //191 when the lists were written (#1318). Well under it means the reading has stopped finding what it compares,
        //which no single pair would show; a pair that loses all of its constants fails on its own.
        private const int MIN_COMPARED = 150;

        private const string HASH22 = "internal static Vector2 Hash22(float px, float py, HashRounding rounding)";

        /// <summary>A shader's function and the C# method that copies it term for term, each named by the start of its signature.</summary>
        private static readonly (string Shader, string ShaderSignature, string Source, string SourceSignature)[] Transcriptions =
        {
            ("Clouds.fxh", "float CloudWeather(", "CloudField.cs", "public float Weather("),
            ("Clouds.fxh", "float CloudNoise(", "ShaderMath.cs", "public static float Noise("),
            ("Clouds.fxh", "float2 CloudHash22(", "ShaderMath.cs", HASH22),
            ("Noise.fxh", "float2 NoiseHash22(", "ShaderMath.cs", HASH22),
            ("StormClouds.fx", "float2 StormCellOffset(", "StormBackdrop.cs", "private Vector2 StormCellPosition("),
            ("Cavern.fx", "float CrystalPulse(", "CavernBackdrop.cs", "private static float CrystalPulse("),
            ("Cavern.fx", "float3 FlyAt(", "CavernSwarm.cs", "public static Vector3 At("),
            ("Circus.fx", "float RingLight(", "CircusCelebration.cs", "public float RingPulse("),
        };

        //A figure written in code: 33.33, 0.1031f, 2f, 1e-10
        private static readonly Regex Figure = new(@"(?<![\w.])(?<value>\d+\.?\d*(?:[eE][-+]?\d+)?)[fFdD]?(?![\w.])");

        private static readonly Regex ShaderDefine =new(@"^[ \t]*#define[ \t]+(?<name>[A-Za-z_]\w*)[ \t]+(?<value>[^\n]+?)[ \t]*$", RegexOptions.Multiline);
        private static readonly Regex ShaderConstant = new(@"\bstatic\s+const\s+(?:int|uint|float)\s+(?<declarators>[^;]+);");
        private static readonly Regex SourceConstant = new(@"\bconst\s+(?:int|uint|long|float|double)\s+(?<declarators>[^;]+);");

        [Fact]
        public void EveryMirroredConstantHasTheShadersValue()
        {
            List<string> disagreements = new();
            int compared = 0;

            foreach ((string shader, string source) in Mirrors)
            {
                Constants shaderSide = ShaderConstants(shader), sourceSide = SourceConstants(source);
                string[] shared = shaderSide.Names.Intersect(sourceSide.Names, StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToArray();
                Assert.True(shared.Length > 0, $"{shader} and {source} share no constant, so the pair holds nothing: take it out or name what it mirrors");

                foreach (string name in shared)
                    Compare(shader, name, shaderSide, source, name, sourceSide, disagreements);
                compared += shared.Length;
            }

            foreach ((string shader, string shaderName, string source, string sourceName) in Renamed)
                Compare(shader, shaderName, ShaderConstants(shader), source, sourceName, SourceConstants(source), disagreements);
            compared += Renamed.Length;

            Assert.True(disagreements.Count == 0, "A shader and the C# that copies it disagree:\n" + string.Join("\n", disagreements));
            Assert.True(compared >= MIN_COMPARED, $"Only {compared} constants were compared");
        }

        /// <summary>
        /// A copied function carries the shader's figures: the distinct numbers written in each body, 0 and 1 left out (the
        /// structure's, written differently by a vectorised shader and its unrolled copy), are the same. A retuned weight or
        /// period on one side is told; a reshaped formula with the same figures is not, which is what <c>mirrorcheck</c> is for
        /// where the copy is a height.
        /// </summary>
        [Fact]
        public void EveryTranscribedFunctionHasTheShadersFigures()
        {
            List<string> disagreements = new();

            foreach ((string shader, string shaderSignature, string source, string sourceSignature) in Transcriptions)
            {
                string path = SourcePath(source);
                Assert.True(path != null, $"No single source is named {source}");

                float[] drawn = Figures(Repository.Body(UncommentedText(ShaderText(shader)), shaderSignature));
                float[] copied = Figures(Repository.Body(Uncommented(path), sourceSignature));
                Assert.True(drawn.Length > 0, $"{shader}'s {shaderSignature}) has no figure to hold its copy to");

                if (!drawn.SequenceEqual(copied))
                    disagreements.Add($"{shader} {shaderSignature}) has {Listed(drawn)}; {source} {sourceSignature}) has {Listed(copied)}");
            }

            Assert.True(disagreements.Count == 0, "A function C# copies from a shader has other figures than the shader's:\n" + string.Join("\n", disagreements));
        }

        private static float[] Figures(string body) =>
            Figure.Matches(body).Select(m => float.Parse(m.Groups["value"].Value, CultureInfo.InvariantCulture))
                .Where(v => v != 0f && v != 1f).Distinct().OrderBy(v => v).ToArray();

        private static string Listed(float[] figures) => string.Join(" ", figures.Select(v => v.ToString(CultureInfo.InvariantCulture)));

        /// <summary>
        /// The reading the comparison stands on: a <c>#define</c>, a <c>static const</c> written as a sum, a C# constant
        /// declared beside another on one line and one that names a constant of another type each come out as the value the
        /// compiler gives them.
        /// </summary>
        [Fact]
        public void TheValuesAreReadAsTheCompilersReadThem()
        {
            Assert.Equal(26.0, ShaderConstants("StormClouds.fx").Value("BOLT_SEGMENTS"));
            Assert.Equal(8.0, ShaderConstants("Blast.fx").Value("MAX_BLASTS"));

            Constants carve = SourceConstants("MeadowCarve.cs");
            Assert.Equal(carve.Value("BROOK_CARVE_END").Value + 2.0, carve.Value("BROOK_HOLE_END").Value, 5);
            Assert.Equal(carve.Value("BROOK_DROP"), carve.Value("POND_DROP"));
            Assert.Equal(TypeConstants("MeadowPatchGeometry").Value("WATER_HALF"), carve.Value("MOUTH_CURRENT_HALF"));

            Constants country = SourceConstants("VolcanoCountry.cs");
            Assert.Equal(0.0055, country.Value("EDGE_F2").Value, 6);
            Assert.Equal(7.7, country.Value("EDGE_O2").Value, 6);
            Assert.Equal(0.55, country.Value("EDGE_W2").Value, 6);
        }

        /// <summary>The comparison on two copies made up for it: the same figure written two ways agrees, a changed one is told.</summary>
        [Fact]
        public void ADriftedCopyIsTold()
        {
            Constants shader = Read("static const float SPAN = 3.2 / 2.0;\n#define COUNT 4\n", ShaderDefine, ShaderConstant, _ => null);
            Constants agreeing = Read("private const float SPAN = 1.6f; public const int COUNT = 2 * 2;", null, SourceConstant, _ => null);
            Constants drifted = Read("private const float SPAN = 1.7f, OTHER = 1f; public const int COUNT = 4;", null, SourceConstant, _ => null);

            List<string> told = new();
            foreach (string name in new[] { "SPAN", "COUNT" })
                Compare("A.fx", name, shader, "A.cs", name, agreeing, told);
            Assert.Empty(told);

            foreach (string name in new[] { "SPAN", "COUNT" })
                Compare("A.fx", name, shader, "B.cs", name, drifted, told);
            Assert.Equal(new[] { "A.fx SPAN = 1.6, B.cs SPAN = 1.7" }, told);
        }

        private static void Compare(string shader, string shaderName, Constants shaderSide, string source, string sourceName, Constants sourceSide, List<string> disagreements)
        {
            double? a = shaderSide.Value(shaderName), b = sourceSide.Value(sourceName);
            if (a == null || b == null)
            {
                disagreements.Add($"{shader} {shaderName} or {source} {sourceName} is not a figure this test can work out (or is not there)");
                return;
            }

            if (Math.Abs(a.Value - b.Value) > 1e-6 * Math.Max(1.0, Math.Abs(a.Value)))
                disagreements.Add($"{shader} {shaderName} = {a.Value.ToString(CultureInfo.InvariantCulture)}, {source} {sourceName} = {b.Value.ToString(CultureInfo.InvariantCulture)}");
        }

        private static Constants ShaderConstants(string shader) => Read(UncommentedText(ShaderText(shader)), ShaderDefine, ShaderConstant, _ => null);

        //A shared effect with its own parts written in (Mars.fx's in Shaders/Mars, #1317), Potato's from GamePi as it stands
        private static string ShaderText(string shader) => shader.StartsWith("GamePi/", StringComparison.Ordinal)
            ? Repository.Text(shader.Split('/'))
            : Repository.ShaderText(shader.Split('/'));

        private static Constants SourceConstants(string source)
        {
            string path = SourcePath(source);
            Assert.True(path != null, $"No single source is named {source}");
            return SourceConstantsAt(path);
        }

        //A constant that names one of another type (BlastSlots.MAX_BLASTS) reads it from the sources that declare the type; a
        //member of anything else (MathF.Sqrt) is no constant, and leaves the figure unworked rather than failing the read
        private static Constants SourceConstantsAt(string path) => Read(Uncommented(path), null, SourceConstant, TypeConstants);

        private static Constants TypeConstants(string type)
        {
            if (!TypeSources.Value.TryGetValue(type, out List<string> paths)) return null;
            return Read(string.Join("\n", paths.Select(Uncommented)), null, SourceConstant, TypeConstants);
        }

        //Every type the libraries and the Game declare, by the sources it is declared in (a partial class has several)
        private static readonly Lazy<Dictionary<string, List<string>>> TypeSources = new(() =>
        {
            Dictionary<string, List<string>> byType = new(StringComparer.Ordinal);
            foreach (string path in CodeSources())
                foreach (Match match in Regex.Matches(File.ReadAllText(path), @"\b(?:class|struct|record|enum)\s+(?<type>[A-Za-z_]\w*)"))
                {
                    string type = match.Groups["type"].Value;
                    if (!byType.TryGetValue(type, out List<string> paths)) byType[type] = paths = new List<string>();
                    if (!paths.Contains(path)) paths.Add(path);
                }

            return byType;
        });

        private static IEnumerable<string> CodeSources() =>
            new[] { Repository.Find("BS3DLibs", "Prazsky.Core"), Repository.Find("BS3DLibs", "Prazsky.BS3D"), Repository.Find("BS3DLibs", "Prazsky.BS3D.Physics"), Repository.Find("Game") }
                .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
                .Where(p => !p.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj"));

        private static string SourcePath(string source)
        {
            if (source.StartsWith("Game/", StringComparison.Ordinal)) return Repository.Find(source.Split('/'));

            string[] found = CodeSources().Where(p => Path.GetFileName(p) == source).ToArray();
            return found.Length == 1 ? found[0] : null;
        }

        private static string Uncommented(string path) => UncommentedText(File.ReadAllText(path));

        private static string UncommentedText(string text) =>
            Repository.WithoutComments(Regex.Replace(text.Replace("\r\n", "\n"), @"/\*.*?\*/", string.Empty, RegexOptions.Singleline));

        /// <summary>Every constant a text declares, each worked out on demand (a constant may name another in the text, or one
        /// of another type, which <paramref name="ofType"/> reads).</summary>
        private static Constants Read(string text, Regex defines, Regex constants, Func<string, Constants> ofType)
        {
            Dictionary<string, string> expressions = new(StringComparer.Ordinal);
            if (defines != null)
                foreach (Match match in defines.Matches(text))
                    expressions.TryAdd(match.Groups["name"].Value, match.Groups["value"].Value);

            foreach (Match match in constants.Matches(text))
                foreach (string declarator in TopLevel(match.Groups["declarators"].Value))
                {
                    int equals = declarator.IndexOf('=');
                    if (equals > 0) expressions.TryAdd(declarator[..equals].Trim(), declarator[(equals + 1)..].Trim());
                }

            return new Constants(expressions, ofType);
        }

        //A declarator list split at its own commas, not at those inside a call or a constructor
        private static IEnumerable<string> TopLevel(string declarators)
        {
            int depth = 0, start = 0;
            for (int i = 0; i < declarators.Length; i++)
            {
                if (declarators[i] is '(' or '[' or '{') depth++;
                else if (declarators[i] is ')' or ']' or '}') depth--;
                else if (declarators[i] == ',' && depth == 0)
                {
                    yield return declarators[start..i];
                    start = i + 1;
                }
            }

            yield return declarators[start..];
        }

        private sealed class Constants
        {
            private readonly Dictionary<string, string> _expressions;
            private readonly Func<string, Constants> _ofType;
            private readonly Dictionary<string, double?> _values = new(StringComparer.Ordinal);

            public Constants(Dictionary<string, string> expressions, Func<string, Constants> ofType)
            {
                _expressions = expressions;
                _ofType = ofType;
            }

            public IEnumerable<string> Names => _expressions.Keys;

            public double? Value(string name)
            {
                if (_values.TryGetValue(name, out double? known)) return known;
                if (!_expressions.TryGetValue(name, out string expression)) return null;

                _values[name] = null;   //a constant that names itself comes out as nothing rather than as a stack overflow
                return _values[name] = Evaluate(expression);
            }

            private double? Evaluate(string expression)
            {
                string e = Regex.Replace(expression, @"\(\s*(?:float|int|uint|double)\s*\)", string.Empty);
                e = Regex.Replace(e, @"(?<=[0-9.])[fFdDuUlLmM]\b", string.Empty);
                e = Regex.Replace(e, @"\bMathF?\.PI\b", Math.PI.ToString("0.###############", CultureInfo.InvariantCulture));

                bool unknown = false;
                e = Regex.Replace(e, @"(?<![\w.])(?:(?<type>[A-Za-z_]\w*)\.)?(?<name>[A-Za-z_]\w*)\b", match =>
                {
                    double? value = match.Groups["type"].Success
                        ? _ofType?.Invoke(match.Groups["type"].Value)?.Value(match.Groups["name"].Value)
                        : Value(match.Groups["name"].Value);
                    if (value == null) unknown = true;
                    return "(" + (value ?? 0.0).ToString("0.############################", CultureInfo.InvariantCulture) + ")";
                });
                if (unknown) return null;

                try
                {
                    return Convert.ToDouble(new DataTable().Compute(e, null), CultureInfo.InvariantCulture);
                }
                catch (Exception ex) when (ex is EvaluateException or SyntaxErrorException or InvalidCastException or FormatException)
                {
                    return null;
                }
            }
        }
    }
}
