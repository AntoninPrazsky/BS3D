using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The meadow's pollen (#1340): the snow's specks (<c>Snow.fx</c>, <c>Snowfall</c>) held in the world and lit up against
    /// the sun, with no device. That the snow draws as it did (both additions are off in its config and behind its own
    /// uniforms), that the phone's program is the snow's alone, that a held speck stays where it is while the lens moves and
    /// is gone before it wraps, that the glow follows the clouds and cannot turn a speck at the lens into not-a-number, and
    /// which tiers draw it. How it looks is the captures' and the owner's.
    /// </summary>
    public class MeadowPollenTests
    {
        private static readonly string Snow = Repository.WithoutComments(Repository.ShaderText("Snow.fx"));

        //An effect as one platform's compiler reads it: the lines under #if OPENGL / #if !OPENGL / #else / #endif kept or dropped
        //for that platform (the file nests no other condition round them)
        internal static string ForPlatform(string text, bool opengl)
        {
            StringBuilder kept = new();
            Stack<bool> shown = new();
            foreach (string line in text.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed == "#if OPENGL") shown.Push(opengl);
                else if (trimmed == "#if !OPENGL") shown.Push(!opengl);
                else if (trimmed == "#else") shown.Push(!shown.Pop());
                else if (trimmed == "#endif") shown.Pop();
                else if (shown.All(on => on)) kept.Append(line).Append('\n');
            }
            Assert.Empty(shown);
            return kept.ToString();
        }

        /// <summary>
        /// The snow draws as it did: a <c>SnowConfig</c> holds nothing in the world and scatters nothing unless it says so,
        /// the mountain's and the aurora's do not, and the shader multiplies the anchor by its uniform and adds a glow only
        /// behind a branch on its own. Seen to fail with the anchor left on for the snow.
        /// </summary>
        [Fact]
        public void TheSnowDrawsAsItDid()
        {
            foreach (SnowConfig snow in new[] { new SnowConfig(), new MountainSceneConfig().Snow, new AuroraSceneConfig().Snow })
            {
                Assert.False(snow.Anchored, "a snowfall is held in the world");
                Assert.Equal(0f, snow.Scatter);
            }

            string desktop = ForPlatform(Snow, opengl: false);
            Assert.Contains("float3 anchor = SnowAnchor * CameraPosition / box;", desktop);
            Assert.Contains("output.Glow = float3(0.0, 0.0, 0.0);", desktop);
            Assert.Matches(@"\[branch\]\s*if \(SnowScatter > 0\.0\)\s*\{", desktop);
            Assert.Contains("return float4((SnowColor + input.Glow) * alpha, alpha);", desktop);

            string snowfall = Repository.Code(Repository.CoreSource("Snowfall.cs"));
            Assert.Contains("effect.Parameters[\"SnowAnchor\"]?.SetValue(config.Anchored ? 1f : 0f);", snowfall);
            Assert.Contains("effect.Parameters[\"SnowScatter\"]?.SetValue(config.Scatter);", snowfall);
        }

        /// <summary>
        /// The phone draws the snow's own program and no pollen, as it draws none of the meadow's life: read as the GL
        /// compiler reads it, <c>Snow.fx</c> has none of the pollen's uniforms, its anchor, its glow or the clouds, and moves
        /// its specks as it did before the pollen; read as DirectX reads it, it has them all. A clone without the pollen's
        /// uniforms says it cannot scatter, and the meadow then keeps no pollen. Seen to fail with <c>SnowScatter</c>
        /// declared outside the condition.
        /// </summary>
        [Fact]
        public void ThePhoneKeepsTheSnowsOwnProgram()
        {
            string phone = ForPlatform(Snow, opengl: true), desktop = ForPlatform(Snow, opengl: false);
            foreach (string pollen in new[] { "SnowAnchor", "SnowScatter", "SnowSun", "Glow", "CloudSunlight", "Clouds.fxh" })
            {
                Assert.DoesNotContain(pollen, phone);
                Assert.Contains(pollen, desktop);
            }
            Assert.Contains("o.x = frac(b.x + drift.x);", phone);
            Assert.Contains("o.y = frac(b.y - fall);", phone);
            Assert.Contains("o.z = frac(b.z + drift.y);", phone);
            Assert.Contains("return float4(SnowColor * alpha, alpha);", phone);

            string snowfall = Repository.Code(Repository.CoreSource("Snowfall.cs"));
            Assert.Contains("internal bool Scatters => Sun != null;", snowfall);
            Assert.Contains("Sun = effect.Parameters[\"SnowSun\"];", snowfall);
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Assert.Matches(@"if \(!_pollenLook\.Scatters\)\s*\{\s*_pollenEffect\.Dispose\(\);\s*_pollenEffect = null;\s*_pollenLook = null;\s*\}", backdrop);
        }

        /// <summary>
        /// The glow follows the cloud deck: the sun a speck scatters is the clouds' sunlight at the speck, and the deck, the
        /// sun and its colour are pushed only to a look that scatters (the snow reads none of them). Seen to fail with the
        /// clouds' factor taken out of the glow.
        /// </summary>
        [Fact]
        public void TheGlowFollowsTheClouds()
        {
            string desktop = ForPlatform(Snow, opengl: false);
            Assert.Contains("output.Glow = SnowScatter * pow(max(toward, 1e-4), 6.0) * CloudSunlight(center, SnowSun) * SnowSunColor * hue;", desktop);
            Assert.Contains("#include \"Clouds.fxh\"", desktop);

            string draw = Repository.Body(Repository.Code(Repository.CoreSource("Snowfall.cs")), "public void Draw(in SceneFrame frame, Look look, SnowConfig config, BlendState blend = null)");
            Assert.Matches(@"if \(config\.Scatter > 0f && look\.Scatters\)\s*\{\s*look\.Sun\.SetValue\(frame\.SunDirection\);\s*look\.SunColor\.SetValue\(frame\.SunColor\);\s*frame\.ApplyClouds\?\.Invoke\(look\.Effect\);\s*\}", draw);
            Assert.Single(Regex.Matches(draw, @"ApplyClouds"));
            Assert.Single(Regex.Matches(draw, @"look\.Sun\.SetValue"));
        }

        /// <summary>
        /// A held speck stays where it is while the lens moves: the shader takes the lens's own place in boxes off the
        /// speck's place in its box, so a lens that moves a little leaves every speck it does not wrap where it was, and a
        /// snowflake (anchor 0) moves with it. The wrap is the shader's, in C#. And a speck the lens does wrap, a box away
        /// to the other face, is gone at the face it leaves and the face it enters (the face fade, read from the shader), so
        /// it never jumps in sight. Seen to fail with the lens's place added instead of taken off, and with the face fade
        /// ending past the face.
        /// </summary>
        [Fact]
        public void AHeldSpeckStaysWhereItIs()
        {
            Assert.Contains("o.x = frac(b.x + drift.x - anchor.x);", Snow);
            Assert.Contains("o.y = frac(b.y - fall - anchor.y);", Snow);
            Assert.Contains("o.z = frac(b.z + drift.y - anchor.z);", Snow);
            Assert.Contains("float3 boxPosition = (o - 0.5) * box;", Snow);
            Assert.Contains("float3 center = CameraPosition + boxPosition;", Snow);

            const double box = 36.0, b = 0.37;
            static double Frac(double v) => v - Math.Floor(v);
            static double Speck(double lens, double anchorOn) => lens + (Frac(b - anchorOn * lens / box) - 0.5) * box;

            Assert.Equal(Speck(100.0, 1.0), Speck(103.0, 1.0), 9);
            Assert.NotEqual(Speck(100.0, 0.0), Speck(103.0, 0.0), 3);

            //The wrap: the lens moving across the point where the speck's place in its box comes round from 0 to 1
            Assert.Contains("float3 face = abs(o - 0.5) * 2.0;", Snow);
            Match fade = Regex.Match(Snow, @"alpha \*= 1\.0 - smoothstep\(([\d.]+), ([\d.]+), max\(face\.x, max\(face\.y, face\.z\)\)\);");
            Assert.True(fade.Success, "the face fade is not the shape this test reads");
            double from = double.Parse(fade.Groups[1].Value, CultureInfo.InvariantCulture);
            double to = double.Parse(fade.Groups[2].Value, CultureInfo.InvariantCulture);
            double Fade(double o)
            {
                double f = Math.Abs(o - 0.5) * 2.0, t = Math.Clamp((f - from) / (to - from), 0.0, 1.0);
                return 1.0 - t * t * (3.0 - 2.0 * t);
            }
            double wrapsAt = b * box;
            double before = Frac(b - (wrapsAt - 1e-9) / box), after = Frac(b - (wrapsAt + 1e-9) / box);
            Assert.True(after < 0.01 || after > 0.99, "the lens chosen does not cross the speck's wrap");
            Assert.True(Math.Abs(Speck(wrapsAt + 1e-9, 1.0) - Speck(wrapsAt - 1e-9, 1.0)) > 0.99 * box, "the speck does not wrap there");
            Assert.True(Fade(before) < 1e-6 && Fade(after) < 1e-6,
                FormattableString.Invariant($"a wrapping speck is drawn at {Fade(before):0.000} and {Fade(after):0.000} of itself either side of its jump"));

            MeadowSceneConfig meadow = new();
            Assert.True(meadow.Pollen.Anchored, "the pollen moves with the lens");
            Assert.True(meadow.Pollen.Scatter > 0f, "the pollen does not light up against the sun");
        }

        /// <summary>
        /// The glow is finite everywhere: the direction to a speck is divided by a distance kept off zero, and the lobe's
        /// power takes a base kept off zero, so a speck at the lens is not a number nowhere (the bloom would spread it). The
        /// guards are read from the shader and the glow worked through them at the lens, in single precision. Seen to fail
        /// with the plain normalize, and with the distance's guard at zero.
        /// </summary>
        [Fact]
        public void TheGlowIsFiniteAtTheLens()
        {
            Match toward = Regex.Match(Snow, @"float toward = saturate\(dot\(boxPosition / max\(distance, ([\deE.+-]+)\), SnowSun\)\);");
            Assert.True(toward.Success, "the glow's direction is not the shape this test reads");
            Match lobe = Regex.Match(Snow, @"pow\(max\(toward, ([\deE.+-]+)\), ([\d.]+)\)");
            Assert.True(lobe.Success, "the glow's lobe is not the shape this test reads");
            Assert.DoesNotContain("normalize(boxPosition)", Snow);

            float distanceGuard = float.Parse(toward.Groups[1].Value, CultureInfo.InvariantCulture);
            float baseGuard = float.Parse(lobe.Groups[1].Value, CultureInfo.InvariantCulture);
            float power = float.Parse(lobe.Groups[2].Value, CultureInfo.InvariantCulture);
            Assert.True(distanceGuard > 0f && baseGuard > 0f, "a guard of the glow is not off zero");

            //At the lens: the speck's place in the box is nothing, and so is its distance
            float along = 0f / MathF.Max(0f, distanceGuard);
            float cosine = Math.Clamp(along * 0.6f, 0f, 1f);
            float glow = MathF.Pow(MathF.Max(cosine, baseGuard), power);
            Assert.True(float.IsFinite(along) && float.IsFinite(glow), "a speck at the lens glows not-a-number");
        }

        /// <summary>
        /// The pollen is High and Ultra's, as the grass and the flowers are: drawn only with the finer meshes and the field's
        /// full program, after the cluster as the snow is, from no more specks than the shared buffer holds, in the near box
        /// alone, and its clone of the effect disposed with the backdrop. Seen to fail with the finer meshes' gate taken out.
        /// </summary>
        [Fact]
        public void OnlyTheFinerTiersDrawThePollen()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Match gate = Regex.Match(backdrop, @"private bool DrawsPollen =>([^;]+);");
            Assert.True(gate.Success, "MeadowBackdrop has no DrawsPollen");
            string[] terms = Regex.Split(gate.Groups[1].Value.Trim(), @"\s*&&\s*");
            Assert.Equal(new[] { "_pollenLook != null", "Services.Snowfall != null", "Services.FineMeshes", "_sceneDetail > 0.5f",
                "(Layers & MeadowLayer.Pollen) != 0" }, terms);
            Assert.Contains("if (DrawsPollen) Services.Snowfall.Draw(frame, _pollenLook, _meadowConfig.Pollen);", backdrop);
            Assert.Contains("_pollenEffect?.Dispose();", backdrop);

            MeadowSceneConfig meadow = new();
            Assert.True(meadow.Pollen.FlakeCount <= new MountainSceneConfig().Snow.FlakeCount,
                "the pollen asks for more specks than the shared buffer holds (it is built at the mountain's count)");
            Assert.True(meadow.Pollen.FarLayerScale <= 1f, "the pollen draws a far layer");
        }
    }
}
