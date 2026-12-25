using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The butterflies over the meadow (#1340, <see cref="MeadowButterflies"/> and <c>Meadow/Butterflies.fxh</c>), with no
    /// device: that the cells hold every one that could show, that none flies over the island, that its nose never turns about
    /// in a frame, that a wing never folds through the body and the beat meets the glide without a jump, and which tiers draw
    /// them. How they look and fly is the captures' and the owner's.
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
        /// that of the lens, and the cells laid are every one within it, for any lens. Seen to fail with the shrink ending past
        /// the cells laid and with the cells laid to three quarters of the reach.
        /// </summary>
        [Fact]
        public void TheCellsHoldEveryButterflyThatCouldShow()
        {
            Assert.Contains("float2 cell = ButterflyOrigin + offset;", Butterflies);
            Assert.Contains("float2 home = (cell + float2(HashBits(seed, 10u, 8u), HashBits(seed, 18u, 8u))) * BUTTERFLY_CELL;", Butterflies);
            Assert.Contains("float range = distance(CameraPosition, float3(home.x, CoarseGridHeight(home), home.y));", Butterflies);
            Match fade = Regex.Match(Butterflies, @"float size = \(1\.0 - smoothstep\(([\d.]+) \* BUTTERFLY_FAR, ([\d.]+ \* )?BUTTERFLY_FAR, range\)\)");
            Assert.True(fade.Success, "the butterflies' shrink is not the shape this test reads");
            double gone = fade.Groups[2].Success ? double.Parse(fade.Groups[2].Value.TrimEnd(' ', '*'), CultureInfo.InvariantCulture) : 1.0;
            Assert.True(gone <= 1.0, FormattableString.Invariant($"a butterfly is gone only at {gone} of the reach the cells are laid to"));

            string host = Repository.Code(Repository.CoreSource("MeadowButterflies.cs"));
            Assert.Contains("MeadowBlades.Offsets(BUTTERFLY_CELL, BUTTERFLY_FAR)", host);
            Assert.Contains("new Vector2(MathF.Floor(lens.X / BUTTERFLY_CELL), MathF.Floor(lens.Z / BUTTERFLY_CELL))", host);

            //Every cell with a point within the reach of a lens anywhere is laid (a home's distance counts its height too, so
            //its ground distance is never more)
            float cell = MeadowButterflies.BUTTERFLY_CELL, reach = MeadowButterflies.BUTTERFLY_FAR;
            HashSet<(int, int)> laid = new(MeadowBlades.Offsets(cell, reach).Select(o => ((int)o.X, (int)o.Y)));
            int r = (int)MathF.Ceiling(reach / cell) + 3;
            Random random = new(1340);
            for (int k = 0; k < 24; k++)
            {
                Vector2 lens = new((float)random.NextDouble() * 200f - 100f, (float)random.NextDouble() * 200f - 100f);
                int ox = (int)MathF.Floor(lens.X / cell), oz = (int)MathF.Floor(lens.Y / cell);
                for (int j = -r; j <= r; j++)
                    for (int i = -r; i <= r; i++)
                    {
                        float x0 = (ox + i) * cell, z0 = (oz + j) * cell;
                        Vector2 nearest = new(Math.Clamp(lens.X, x0, x0 + cell), Math.Clamp(lens.Y, z0, z0 + cell));
                        if (Vector2.Distance(lens, nearest) <= reach && !laid.Contains((i, j)))
                            Assert.Fail(FormattableString.Invariant(
                                $"the cell ({i}, {j}) off the lens' at ({lens.X:0.00}, {lens.Y:0.00}) is within {reach} and not laid"));
                    }
            }
        }

        /// <summary>
        /// None flies over the island: its home is kept off it by its two loops and a unit more, and it flies only those two
        /// loops round its home. Seen to fail with the tight loop left out of the margin and with it taken off it.
        /// </summary>
        [Fact]
        public void NoButterflyFliesOverTheIsland()
        {
            Assert.Contains("float2 at = home + BUTTERFLY_LOOP * float2(cos(a1), sin(a1)) + BUTTERFLY_TWIRL * float2(cos(a2), sin(a2));", Butterflies);
            Match keep = Regex.Match(Butterflies, @"if \(length\(home\) < IslandHoleRadius \+ BUTTERFLY_LOOP \+ BUTTERFLY_TWIRL \+ ([\d.]+)\) return output;");
            Assert.True(keep.Success, "the butterflies' homes are kept off the island by their two loops in no way this test reads");
            Assert.True(double.Parse(keep.Groups[1].Value, CultureInfo.InvariantCulture) >= 0.5, "a butterfly's wings reach past its course");
        }

        /// <summary>
        /// Its nose never turns about in a frame: the nose follows the course's velocity, the sum of the wide loop's and the
        /// tight one's, and the wide loop is always faster than the tight one by 0.3 units a second or more, so the
        /// course never stops at a cusp, where the nose turned half round in a frame. Seen to fail with the tight loop as fast.
        /// </summary>
        [Fact]
        public void TheNoseNeverTurnsAboutInAFrame()
        {
            Assert.Contains("float2 heading = BUTTERFLY_LOOP * w1 * float2(-sin(a1), cos(a1)) + BUTTERFLY_TWIRL * w2 * float2(-sin(a2), cos(a2));", Butterflies);
            Match w1 = Regex.Match(Butterflies, @"float w1 = ([\d.]+) \+ ([\d.]+) \* HashBits\(");
            Match w2 = Regex.Match(Butterflies, @"float w2 = -\(([\d.]+) \+ ([\d.]+) \* HashBits\(");
            Assert.True(w1.Success && w2.Success, "the loops' speeds are not the shape this test reads");
            double Value(Match m, int g) => double.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
            double wide = Constant("BUTTERFLY_LOOP") * Value(w1, 1);
            double tight = Constant("BUTTERFLY_TWIRL") * (Value(w2, 1) + Value(w2, 2));
            Assert.True(wide - tight >= 0.3 - 1e-9, FormattableString.Invariant($"the wide loop runs at {wide} at its slowest, the tight one at {tight} at its fastest"));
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
            //The body's lift on the downstroke goes with the beat, so it is held still in the glide as the wings are
            Assert.Contains("+ over - 0.25 * span * cos(beat) * flapping", Butterflies);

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
            Match early = Regex.Match(Butterflies, @"if \(!gathered && roll > ([\d.]+) \* BUTTERFLY_SHARE\) return output;");
            Match kept = Regex.Match(Butterflies, @"if \(!gathered && roll > BUTTERFLY_SHARE \* \(([\d.]+) \+ ([\d.]+) \* MeadowFlowerDrift\(");
            Assert.True(early.Success && kept.Success, "the butterflies' rolls are not the shape this test reads");
            double bound = double.Parse(early.Groups[1].Value, CultureInfo.InvariantCulture);
            double most = double.Parse(kept.Groups[1].Value, CultureInfo.InvariantCulture) + double.Parse(kept.Groups[2].Value, CultureInfo.InvariantCulture);
            Assert.True(bound >= most, FormattableString.Invariant($"the early roll drops past {bound} of the share, the drift keeps to {most}"));
        }

        /// <summary>
        /// The butterflies are drawn on the tiers that have insects (#1421, <see cref="MeadowInsects.ModelFor"/>, which
        /// <c>MeadowInsectsTests</c> hold), compiled out of the effect on OpenGL ES
        /// (<c>MeadowBladesTests</c> hold the include). Seen to
        /// fail with that gate taken out.
        /// </summary>
        [Fact]
        public void OnlyTheTiersWithInsectsDrawTheButterflies()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Match gate = Regex.Match(backdrop, @"private bool DrawsButterflies =>([^;]+);");
            Assert.True(gate.Success, "MeadowBackdrop has no DrawsButterflies");
            foreach (string term in new[] { "_butterflies != null", "InsectModel != MeadowInsectModel.None", "MeadowLayer.Butterflies" })
                Assert.Contains(term, gate.Groups[1].Value);
        }
    }
}
