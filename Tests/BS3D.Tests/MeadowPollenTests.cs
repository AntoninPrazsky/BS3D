using Prazsky.Core.Render;
using System;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The meadow's pollen (#1340): the snow's specks (<c>Snow.fx</c>, <c>Snowfall</c>) held in the world and lit up against
    /// the sun, with no device. That the snow draws as it did (both additions are off in its config and behind its own
    /// uniforms), that a held speck stays where it is while the lens moves, that the glow cannot turn a speck at the lens
    /// into not-a-number, and which tiers draw it. How it looks is the captures' and the owner's.
    /// </summary>
    public class MeadowPollenTests
    {
        private static readonly string Snow = Repository.WithoutComments(Repository.ShaderText("Snow.fx"));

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

            Assert.Contains("float3 anchor = SnowAnchor * CameraPosition / box;", Snow);
            Assert.Contains("output.Glow = float3(0.0, 0.0, 0.0);", Snow);
            Assert.Matches(@"\[branch\]\s*if \(SnowScatter > 0\.0\)\s*\{", Snow);
            Assert.Contains("return float4((SnowColor + input.Glow) * alpha, alpha);", Snow);

            string snowfall = Repository.Code(Repository.CoreSource("Snowfall.cs"));
            Assert.Contains("effect.Parameters[\"SnowAnchor\"].SetValue(config.Anchored ? 1f : 0f);", snowfall);
            Assert.Contains("effect.Parameters[\"SnowScatter\"].SetValue(config.Scatter);", snowfall);
            Assert.Contains("look.Sun.SetValue(frame.SunDirection);", snowfall);
            Assert.Contains("look.SunColor.SetValue(frame.SunColor);", snowfall);
        }

        /// <summary>
        /// A held speck stays where it is while the lens moves: the shader takes the lens's own place in boxes off the
        /// speck's place in its box, so a lens that moves a little leaves every speck it does not wrap where it was, and a
        /// snowflake (anchor 0) moves with it. The wrap is the shader's, in C#. Seen to fail with the lens's place added
        /// instead of taken off.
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

            MeadowSceneConfig meadow = new();
            Assert.True(meadow.Pollen.Anchored, "the pollen moves with the lens");
            Assert.True(meadow.Pollen.Scatter > 0f, "the pollen does not light up against the sun");
        }

        /// <summary>
        /// The glow is finite everywhere: the direction to a speck is divided by a distance kept off zero, and the lobe's
        /// power takes a base kept off zero, so a speck at the lens is not a number nowhere (the bloom would spread it).
        /// Seen to fail with the plain normalize.
        /// </summary>
        [Fact]
        public void TheGlowIsFiniteAtTheLens()
        {
            Assert.Contains("float toward = saturate(dot(boxPosition / max(distance, 1e-3), SnowSun));", Snow);
            Assert.Matches(@"pow\(max\(toward, 1e-4\), [\d.]+\)", Snow);
            Assert.DoesNotContain("normalize(boxPosition)", Snow);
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
            foreach (string term in new[] { "Services.Snowfall != null", "Services.FineMeshes", "_sceneDetail > 0.5f", "MeadowLayer.Pollen" })
                Assert.Contains(term, gate.Groups[1].Value);
            Assert.Contains("if (DrawsPollen) Services.Snowfall.Draw(frame, _pollenLook, _meadowConfig.Pollen);", backdrop);
            Assert.Contains("_pollenEffect?.Dispose();", backdrop);

            MeadowSceneConfig meadow = new();
            Assert.True(meadow.Pollen.FlakeCount <= new MountainSceneConfig().Snow.FlakeCount,
                "the pollen asks for more specks than the shared buffer holds (it is built at the mountain's count)");
            Assert.True(meadow.Pollen.FarLayerScale <= 1f, "the pollen draws a far layer");
        }
    }
}
