using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The dragonflies over the pond and the brook (#1340, <c>MeadowDragonflies</c> and <c>Meadow/Dragonflies.fxh</c>), with no
    /// device: that every hover point lies over the water, that a dart ends where the next one starts, that a wing never
    /// folds through the body, and which tiers draw them. How they look and hunt is the captures' and the owner's.
    /// </summary>
    public class MeadowDragonfliesTests
    {
        private static readonly string Dragonflies = Repository.WithoutComments(Repository.ShaderText("Meadow", "Dragonflies.fxh"));

        private static double Constant(string name) => Repository.Constant(Dragonflies, name);

        private static double Number(Match match, int group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

        /// <summary>
        /// A pond dragonfly's hover points stay within the pond's shore at their own bearing, and a brook dragonfly's within
        /// the brook's water at their own distance, past the pond's mouth and short of where the brook starts to fade, so none
        /// hovers over grass. Seen to fail with the pond's points let out to the shore's whole radius.
        /// </summary>
        [Fact]
        public void EveryHoverPointIsOverTheWater()
        {
            Match pond = Regex.Match(Dragonflies,
                @"r = clamp\(r \+ v \* [\d.]+ \* DRAGONFLY_PATROL, ([\d.]+) \* PondRadius, ([\d.]+) \* PondRadius \* PondOutline\(a\)\);");
            Assert.True(pond.Success, "the pond's hover points are kept within its shore in no way this test reads");
            Assert.True(Number(pond, 2) < 1.0, FormattableString.Invariant($"a pond dragonfly hovers out to {Number(pond, 2)} of the shore"));
            Assert.True(Number(pond, 1) > 0.0 && Number(pond, 1) < Number(pond, 2), "the pond's hover points have no room between their bounds");

            Match across = Regex.Match(Dragonflies, @"float2 brook = BrookPointAt\(d, v \* ([\d.]+) \* BrookWaterHalf\(d\)\);");
            Assert.True(across.Success, "the brook's hover points are kept within its water in no way this test reads");
            Assert.True(Number(across, 1) < 1.0, FormattableString.Invariant($"a brook dragonfly hovers out to {Number(across, 1)} of the water's half-width"));
            Assert.Contains("float v = HashBits(roll, 10u, 10u) * 2.0 - 1.0;", Dragonflies);
            Assert.Contains("float u = HashBits(roll, 0u, 10u) * 2.0 - 1.0;", Dragonflies);

            //Along the brook: the posts from past the pond's mouth to the fade, each point within DRAGONFLY_PATROL of its post
            Match start = Regex.Match(Dragonflies, @"float start = ClearingRadius \* BROOK_START \+ ([\d.]+) \* PondRadius \+ DRAGONFLY_PATROL;");
            Assert.True(start.Success, "the brook's first post is not the shape this test reads");
            Assert.True(Number(start, 1) > 1.3, FormattableString.Invariant($"the brook's first point can lie {Number(start, 1)} pond radii out, inside the pond's widest shore (1.3)"));
            Assert.Contains("float d = lerp(start, BROOK_CARVE_FADE - DRAGONFLY_PATROL,", Dragonflies);
            Assert.Contains("d += u * DRAGONFLY_PATROL;", Dragonflies);
        }

        /// <summary>
        /// A dart ends where the next starts: a step's dart goes from its point to the next, is over within the step (the
        /// shortest step is longer than a dart), and the next step starts from the point this one ended at, so a dragonfly
        /// never jumps. Seen to fail with a dart longer than the shortest step.
        /// </summary>
        [Fact]
        public void ADartEndsWhereTheNextStarts()
        {
            Assert.Contains("float clock = t / stride + HashBits(seed, 24u, 8u);", Dragonflies);
            Assert.Contains("float k = floor(clock);", Dragonflies);
            Assert.Contains("float into = frac(clock) * stride;", Dragonflies);
            Assert.Contains("float3 from = DragonflyPoint(input.Index, seed, k);", Dragonflies);
            Assert.Contains("float3 to = DragonflyPoint(input.Index, seed, k + 1.0);", Dragonflies);
            Assert.Contains("float dart = smoothstep(0.0, DRAGONFLY_DART, into);", Dragonflies);
            Assert.Contains("float stride = DRAGONFLY_STEP + ", Dragonflies);
            Assert.True(Constant("DRAGONFLY_DART") < Constant("DRAGONFLY_STEP"),
                FormattableString.Invariant($"a dart takes {Constant("DRAGONFLY_DART")} s, the shortest step {Constant("DRAGONFLY_STEP")} s"));
        }

        /// <summary>
        /// A wing never folds through the body: it beats DRAGONFLY_SWING either side of DRAGONFLY_REST, short of straight up
        /// and straight down. Seen to fail with the swing past a right angle.
        /// </summary>
        [Fact]
        public void AWingNeverFoldsThroughTheBody()
        {
            Assert.Contains("float angle = DRAGONFLY_REST + DRAGONFLY_SWING * sin(beat);", Dragonflies);
            double rest = Constant("DRAGONFLY_REST"), swing = Constant("DRAGONFLY_SWING");
            Assert.True(rest + swing < Math.PI / 2 && rest - swing > -Math.PI / 2,
                FormattableString.Invariant($"the wings beat from {rest - swing} to {rest + swing} radians"));
        }

        /// <summary>
        /// The dragonflies are High and Ultra's, as the blades are: drawn only with the finer meshes and the field's full
        /// program, compiled out of the effect on OpenGL ES (<c>MeadowBladesTests</c> hold the include). Seen to fail with the
        /// finer meshes' gate taken out.
        /// </summary>
        [Fact]
        public void OnlyTheFinerTiersDrawTheDragonflies()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Match gate = Regex.Match(backdrop, @"private bool DrawsDragonflies =>([^;]+);");
            Assert.True(gate.Success, "MeadowBackdrop has no DrawsDragonflies");
            foreach (string term in new[] { "_dragonflies != null", "Services.FineMeshes", "_sceneDetail > 0.5f", "MeadowLayer.Dragonflies" })
                Assert.Contains(term, gate.Groups[1].Value);
        }
    }
}
