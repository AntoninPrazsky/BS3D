using Prazsky.Core.Render;
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The butterflies over the meadow (#1340, <see cref="MeadowButterflies"/> and <c>Meadow/Butterflies.fxh</c>), with no
    /// device: that the cells hold every one that could show, that none flies over the island, that a wing never folds through
    /// the body and the beat meets the glide without a jump, and which tiers draw them. How they look and fly is the captures'
    /// and the owner's.
    /// </summary>
    public class MeadowButterfliesTests
    {
        private static readonly string Butterflies = Repository.WithoutComments(Repository.ShaderText("Meadow", "Butterflies.fxh"));

        private static double Constant(string name) => Repository.Constant(Butterflies, name);

        private static float Saturate(float x) => Math.Clamp(x, 0f, 1f);

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Saturate((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// The cells hold every butterfly that could show: one is drawn only while its home, somewhere in its own cell, is
        /// nearer the lens than <see cref="MeadowButterflies.BUTTERFLY_FAR"/> (its size is gone there), so its cell lies within
        /// that of the lens, and the cells laid are every one within it (<c>MeadowBladesTests</c> hold the laying for any lens).
        /// Seen to fail with the shrink ending past the cells laid.
        /// </summary>
        [Fact]
        public void TheCellsHoldEveryButterflyThatCouldShow()
        {
            Assert.Contains("float2 cell = ButterflyOrigin + input.Cell;", Butterflies);
            Assert.Contains("float2 home = (cell + float2(HashBits(seed, 10u, 8u), HashBits(seed, 18u, 8u))) * BUTTERFLY_CELL;", Butterflies);
            Assert.Contains("float range = distance(CameraPosition, float3(home.x, CoarseGridHeight(home), home.y));", Butterflies);
            Match fade = Regex.Match(Butterflies, @"float size = \(1\.0 - smoothstep\(([\d.]+) \* BUTTERFLY_FAR, ([\d.]+ \* )?BUTTERFLY_FAR, range\)\)");
            Assert.True(fade.Success, "the butterflies' shrink is not the shape this test reads");
            double gone = fade.Groups[2].Success ? double.Parse(fade.Groups[2].Value.TrimEnd(' ', '*'), CultureInfo.InvariantCulture) : 1.0;
            Assert.True(gone <= 1.0, FormattableString.Invariant($"a butterfly is gone only at {gone} of the reach the cells are laid to"));

            string host = Repository.Code(Repository.CoreSource("MeadowButterflies.cs"));
            Assert.Contains("MeadowBlades.Offsets(BUTTERFLY_CELL, BUTTERFLY_FAR)", host);
            Assert.Contains("new Vector2(MathF.Floor(lens.X / BUTTERFLY_CELL), MathF.Floor(lens.Z / BUTTERFLY_CELL))", host);
        }

        /// <summary>
        /// None flies over the island: its home is kept off it by its two loops and a unit more, and it flies only those two
        /// loops round its home. Seen to fail with the tight loop left out of the margin.
        /// </summary>
        [Fact]
        public void NoButterflyFliesOverTheIsland()
        {
            Assert.Contains("float2 at = home + BUTTERFLY_LOOP * float2(cos(a1), sin(a1)) + BUTTERFLY_TWIRL * float2(cos(a2), sin(a2));", Butterflies);
            Match keep = Regex.Match(Butterflies, @"if \(length\(home\) < IslandHoleRadius \+ ([^)]+)\) return output;");
            Assert.True(keep.Success, "the butterflies' homes are kept off the island in no way this test reads");
            string margin = keep.Groups[1].Value;
            Assert.Contains("BUTTERFLY_LOOP", margin);
            Assert.Contains("BUTTERFLY_TWIRL", margin);
        }

        /// <summary>
        /// A wing never folds through the body: it beats between <c>BUTTERFLY_DOWN</c> and <c>BUTTERFLY_UP</c> over the level and
        /// glides at <c>BUTTERFLY_GLIDE</c> between them, all short of straight up, where the two wings meet over the back, and
        /// of straight down. Seen to fail with the top of the beat past straight up.
        /// </summary>
        [Fact]
        public void AWingNeverFoldsThroughTheBody()
        {
            Assert.Contains("float angle = lerp(BUTTERFLY_GLIDE, lerp(BUTTERFLY_DOWN, BUTTERFLY_UP, stroke), flapping);", Butterflies);
            Assert.Contains("float stroke = 0.5 + 0.5 * sin(beat);", Butterflies);
            double up = Constant("BUTTERFLY_UP"), down = Constant("BUTTERFLY_DOWN"), glide = Constant("BUTTERFLY_GLIDE");
            Assert.True(up < Math.PI / 2 && down > -Math.PI / 2, FormattableString.Invariant($"the beat runs {down} to {up} radians"));
            Assert.True(glide > down && glide < up, FormattableString.Invariant($"the glide at {glide} is outside the beat"));
        }

        /// <summary>
        /// The beat and the glide meet without a jump: the bursts' envelope, a function of a slow cycle that wraps, is nothing
        /// on either side of the wrap, so a wing held in the glide is where the envelope leaves it. Seen to fail with the
        /// envelope's fall ending after the wrap.
        /// </summary>
        [Fact]
        public void TheBeatAndTheGlideMeetWithoutAJump()
        {
            Match envelope = Regex.Match(Butterflies,
                @"float flapping = smoothstep\(([\d.]+), ([\d.]+), cycle\) \* \(1\.0 - smoothstep\(([\d.]+), ([\d.]+), cycle\)\);");
            Assert.True(envelope.Success, "the bursts' envelope is not the shape this test reads");
            float[] edges = new float[4];
            for (int i = 0; i < 4; i++) edges[i] = float.Parse(envelope.Groups[i + 1].Value, CultureInfo.InvariantCulture);
            Assert.Contains("float cycle = frac(", Butterflies);

            float Flapping(float cycle) => SmoothStep(edges[0], edges[1], cycle) * (1f - SmoothStep(edges[2], edges[3], cycle));
            Assert.True(Flapping(0f) < 1e-4f, FormattableString.Invariant($"the envelope is {Flapping(0f)} as the cycle starts"));
            Assert.True(Flapping(0.99999f) < 1e-4f, FormattableString.Invariant($"the envelope is {Flapping(0.99999f)} as the cycle wraps"));
        }

        /// <summary>
        /// The roll is asked against the most any cell keeps before the drift's noise is read, and that most is what the drift
        /// can give, so the early answer never drops one the drift would keep. Seen to fail with the early bound under it.
        /// </summary>
        [Fact]
        public void TheEarlyRollDropsNoneTheDriftWouldKeep()
        {
            Match early = Regex.Match(Butterflies, @"if \(roll > ([\d.]+) \* BUTTERFLY_SHARE\) return output;");
            Match kept = Regex.Match(Butterflies, @"if \(roll > BUTTERFLY_SHARE \* \(([\d.]+) \+ ([\d.]+) \* MeadowFlowerDrift\(");
            Assert.True(early.Success && kept.Success, "the butterflies' rolls are not the shape this test reads");
            double bound = double.Parse(early.Groups[1].Value, CultureInfo.InvariantCulture);
            double most = double.Parse(kept.Groups[1].Value, CultureInfo.InvariantCulture) + double.Parse(kept.Groups[2].Value, CultureInfo.InvariantCulture);
            Assert.True(bound >= most, FormattableString.Invariant($"the early roll drops past {bound} of the share, the drift keeps to {most}"));
        }

        /// <summary>
        /// The butterflies are High and Ultra's, as the blades are: drawn only with the finer meshes and the field's full program,
        /// compiled out of the effect on OpenGL ES (<c>MeadowBladesTests</c> hold the include). Seen to fail with the finer meshes'
        /// gate taken out.
        /// </summary>
        [Fact]
        public void OnlyTheFinerTiersDrawTheButterflies()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Match gate = Regex.Match(backdrop, @"private bool DrawsButterflies =>([^;]+);");
            Assert.True(gate.Success, "MeadowBackdrop has no DrawsButterflies");
            foreach (string term in new[] { "_butterflies != null", "Services.FineMeshes", "_sceneDetail > 0.5f", "MeadowLayer.Butterflies" })
                Assert.Contains(term, gate.Groups[1].Value);
        }
    }
}
