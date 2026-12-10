using Prazsky.Core.Render;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The flowers standing up on the meadow (#1340, <see cref="MeadowFlowers"/> and <c>Meadow/Flowers.fxh</c>), with no device:
    /// that each is the field's own flower, that it hands over to the paint where the two are one, that its fan holds every
    /// petal, that the cull keeps it while it shows, and which tiers draw it. How they look is the captures' and the owner's.
    /// </summary>
    public class MeadowFlowersTests
    {
        private static readonly string Flowers = Repository.WithoutComments(Repository.ShaderText("Meadow", "Flowers.fxh"));
        private static readonly string Surface = Repository.WithoutComments(Repository.ShaderText("Meadow", "Surface.fxh"));

        private static string[] MeadowShaders() =>
            Directory.GetFiles(Path.Combine(Repository.Root, "BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Meadow"), "*.fxh")
                .Append(Path.Combine(Repository.Root, "BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Meadow.fx"))
                .Select(path => Repository.WithoutComments(File.ReadAllText(path)))
                .ToArray();

        /// <summary>
        /// A standing flower is the field's own: both roll it with <c>MeadowFlowerIn</c> off its cell, stand it at one point of
        /// it (its middle, where the field also stops painting it), outline it with <c>MeadowFlowerEdge</c> and colour it with
        /// <c>MeadowFlowerColor</c>, and the roll is written once in the meadow's shaders, read at the cell's middle and not
        /// at a pixel. Seen to fail with a copy of the presence roll in the flowers' file, under another seed's name too, and with
        /// the drift read at the pixel.
        /// </summary>
        [Fact]
        public void AStandingFlowerIsTheFieldsOwn()
        {
            Assert.Contains("MeadowFlower flower = MeadowFlowerIn(cell);", Surface);
            Assert.Contains("float petalEdge = MeadowFlowerEdge(flower, delta, lobes);", Surface);
            Assert.Contains("float3 flowerColor = MeadowFlowerColor(flower, within, petalProfile, eyeDome, centreMask);", Surface);
            Assert.Contains("float2 flowerRoot = (cell + flower.centre) * FlowerSpacing;", Surface);

            Assert.Contains("MeadowFlower flower = MeadowFlowerIn(cell);", Flowers);
            Assert.Contains("MeadowFlower flower = MeadowFlowerIn(input.Cell);", Flowers);
            Assert.Contains("float2 root = (cell + flower.centre) * FlowerSpacing;", Flowers);
            Assert.Contains("float petalEdge = MeadowFlowerEdge(flower, delta, lobes);", Flowers);
            Assert.Contains("albedo = MeadowFlowerColor(flower, flower.centre + delta,", Flowers);

            string roll = Repository.Body(Surface, "MeadowFlower MeadowFlowerIn(float2 cell)");
            Assert.Contains("float drift = MeadowFlowerDrift(middle);", roll);
            Assert.Contains("HashCell(floor(middle / FLOWER_PATCH))", roll);
            Assert.DoesNotContain("worldPosition", roll);
            int rolls = MeadowShaders().Sum(text => Regex.Matches(text, @"step\(1\.0 - density, HashBits\(").Count);
            Assert.Equal(1, rolls);
            Assert.Contains("flower.present = step(1.0 - density, HashBits(flower.seed, 0u, 12u));", roll);
        }

        private static float Saturate(float x) => Math.Clamp(x, 0f, 1f);

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Saturate((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// A flower hands over to its paint where the two are one: it stands whole within <see cref="MeadowFlowers.FULL"/>, has
        /// come down flat on its paint by <see cref="MeadowFlowers.DOWN"/>, whole still, where the field starts painting it, and
        /// dithers away over the paint to <see cref="MeadowFlowers.FAR"/>. So at no distance is a flower both painted and
        /// standing over its paint, nor neither. The lines are the shader's and the backdrop's. Seen to fail with the paint
        /// coming back where the flower stands whole, and with the flower kept whole only to where it starts to come down.
        /// </summary>
        [Fact]
        public void AFlowerHandsOverToItsPaintWhereTheTwoAreOne()
        {
            Assert.Contains("float kept = 1.0 - saturate((range - FlowerStand.z) / max(FlowerStand.w - FlowerStand.z, 1e-3));", Flowers);
            Assert.Contains("float stand = 1.0 - smoothstep(FlowerStand.y, FlowerStand.z, range);", Flowers);
            Assert.Contains("worldPosition = lerp(lying, standing, stand);", Flowers);
            Assert.Contains("float3 lying = float3(root.x + offset.x, ground + dot(slope, offset) + FLOWER_LIFT, root.y + offset.y);", Flowers);
            Assert.Contains("output.Local = float4(offset / FlowerSpacing, 1.0, 1.0);", Flowers);
            Assert.Contains("float range = distance(CameraPosition, float3(root.x, ground, root.y));", Flowers);
            Assert.Contains("present *= step(FlowerStand.z, distance(CameraPosition, float3(flowerRoot.x, worldPosition.y, flowerRoot.y)));", Surface);
            Assert.Contains("new Vector4(flowers ? 1f : 0f, MeadowFlowers.FULL, MeadowFlowers.DOWN, MeadowFlowers.FAR)",
                Repository.Code(Repository.CoreSource("MeadowBackdrop.cs")));

            Assert.True(MeadowFlowers.FULL < MeadowFlowers.DOWN && MeadowFlowers.DOWN < MeadowFlowers.FAR);
            for (float range = 0f; range < MeadowFlowers.FAR + 5f; range += 0.01f)
            {
                float stand = 1f - SmoothStep(MeadowFlowers.FULL, MeadowFlowers.DOWN, range);
                float kept = 1f - Saturate((range - MeadowFlowers.DOWN) / (MeadowFlowers.FAR - MeadowFlowers.DOWN));
                bool painted = range >= MeadowFlowers.DOWN;
                bool standsOver = kept > 0f && stand > 1e-3f;
                Assert.False(painted && standsOver, FormattableString.Invariant($"at {range:0.00} a flower is painted and stands {stand:0.000} over its paint"));
                Assert.False(!painted && kept < 1f, FormattableString.Invariant($"at {range:0.00} a flower is not painted and only {kept:0.00} of it kept"));
            }
        }

        /// <summary>
        /// One test says where a flower stands, for the flowers and the field: the flower stands up only where
        /// <c>MeadowFlowerStands</c> says so and the field takes its paint away near the lens only then, so a flower refused
        /// keeps its paint. Seen to fail with the field taking every flower's paint away near the lens, as it did, and with a
        /// test of the flowers' own beside it.
        /// </summary>
        [Fact]
        public void ARefusedFlowerKeepsItsPaint()
        {
            Assert.Contains("if (!MeadowFlowerStands(root, reach, ground)) return output;", Flowers);
            Assert.DoesNotContain("PathLateral", Flowers);
            Assert.DoesNotContain("StandingGround", Flowers);
            Match field = Regex.Match(Surface,
                @"if \(MeadowFlowerStands\(flowerRoot, flower\.size \* FlowerSpacing, unread\)\)\s*present \*= step\(FlowerStand\.z,");
            Assert.True(field.Success, "the field takes a flower's paint away near the lens other than only where it stands");
            Assert.Equal(1, Regex.Matches(Surface, @"present \*= step\(FlowerStand\.z").Count);
        }

        /// <summary>
        /// A clover's stem meets its head: the head's outline is cut at 0.8 of the fan's radius, where its dome, drawn between
        /// the fan's middle ring and its rim, has come down to a share of its reach over the head's middle; the stem runs on
        /// into the head past that and under the middle ring's rise, so it ends inside the dome. Seen to fail with the stem
        /// ending under the cut rim.
        /// </summary>
        [Fact]
        public void ACloversStemRunsIntoItsHead()
        {
            Assert.Contains("return flower.size * (flower.petalShape > 0.0 ? 0.34 + 0.66 * lobes : 0.8);", Surface);
            Assert.Contains("return 0.6 * reach * sqrt(max(1.0 - rho * rho, 0.0));", Flowers);
            Assert.Contains("float run = height + CLOVER_INTO * reach * stand * step(3.5, flower.species);", Flowers);
            Assert.Contains("worldPosition = base + float3(0.0, run * t, 0.0)", Flowers);

            double mid = MeadowFlowers.MID_RING;
            double cut = 0.8 * Math.Cos(Math.PI / MeadowFlowers.FLOWER_SEGMENTS);
            double midRise = 0.6 * Math.Sqrt(1.0 - mid * mid);
            double rimRise = midRise * (1.0 - cut) / (1.0 - mid);
            double into = Repository.Constant(Flowers, "CLOVER_INTO");
            Assert.True(cut > mid, "the clover's outline is cut inside the fan's middle ring");
            Assert.True(into > rimRise && into < midRise,
                FormattableString.Invariant($"a clover's stem runs {into} of its reach into a head whose cut rim is {rimRise:0.000} over its middle and whose middle ring is {midRise:0.000}"));
        }

        /// <summary>
        /// The head's fan holds every petal: the shader lays its rim's points its reach over the cosine of half its own
        /// segment out, and the mesh has that many segments, so the fan's narrowest, between two points, is the whole reach,
        /// and no outline <c>MeadowFlowerEdge</c> rolls reaches further (<c>0.34 + 0.66</c> of its size at a lobe's tip,
        /// <c>0.8</c> of it for a clover). Seen to fail with the rim laid at the reach itself, and with the mesh cut to fewer
        /// segments than the shader's.
        /// </summary>
        [Fact]
        public void TheHeadsFanHoldsEveryPetal()
        {
            Assert.Contains("return flower.size * (flower.petalShape > 0.0 ? 0.34 + 0.66 * lobes : 0.8);", Surface);
            Match rim = Regex.Match(Flowers, @"float2 offset = float2\(cos\(turn\), sin\(turn\)\) \* rho \* reach(?: \* \(1\.0 / cos\(3\.14159265 / (FLOWER_SEGMENTS)\)\))?;");
            Assert.True(rim.Success, "the head's rim is not laid the way this test reads");
            double shaderSegments = Repository.Constant(Flowers, "FLOWER_SEGMENTS");
            double rimFactor = rim.Groups[1].Success ? 1.0 / Math.Cos(Math.PI / shaderSegments) : 1.0;

            double narrowest = rimFactor * Math.Cos(Math.PI / MeadowFlowers.FLOWER_SEGMENTS);
            Assert.True(narrowest >= Math.Max(0.34 + 0.66, 0.8) - 1e-9,
                FormattableString.Invariant($"the fan is {narrowest:0.0000} of the reach at its narrowest, and a petal reaches 1"));
        }

        /// <summary>
        /// The cull keeps a flower while any of it shows: it measures from the point half up the stem, with the blades' margin
        /// (the projection's scale and one, times what is measured, which <c>MeadowBladesTests</c> hold for any lens), and
        /// what it measures holds the whole flower: the head's middle half the stem up and its bend aside (the bend's terms
        /// summed, read from the shader), the fan's rim and the deepest cup or the clover's dome over it. Seen to fail with the
        /// head's reach left out of it, and with the buttercup's cup deepened past what the margin holds.
        /// </summary>
        [Fact]
        public void TheCullKeepsAFlowerWhileItShows()
        {
            Assert.Contains("float4 rough = mul(mul(float4(root.x, ground + 0.5 * stem, root.y, 1.0), View), Projection);", Flowers);
            Assert.Contains("if (rough.w < -extent || abs(rough.x) > rough.w + (Projection[0][0] + 1.0) * extent", Flowers);
            Match extent = Regex.Match(Flowers, @"float extent = stem \+ ([\d.]+) \* reach;");
            Assert.True(extent.Success, "the flowers' cull measures no extent from the stem and the reach");
            double reaches = double.Parse(extent.Groups[1].Value, CultureInfo.InvariantCulture);

            Match bend = Regex.Match(Flowers,
                @"float3 bend = stem \* \(lean \* \(([\d.]+) \* HashBits[^)]*\)\) \+ downwind \* \(([\d.]+) \+ ([\d.]+) \* \(gust \* 0\.5 \+ 0\.5\) \+ ([\d.]+) \* nod\)\);");
            Assert.True(bend.Success, "the stem's bend is not the shape this test reads");
            double aside = Enumerable.Range(1, 4).Sum(g => double.Parse(bend.Groups[g].Value, CultureInfo.InvariantCulture));
            Assert.Contains("return 0.6 * reach * sqrt(max(1.0 - rho * rho, 0.0));", Flowers);
            Assert.Contains("return cup * reach * rho * sqrt(rho);", Flowers);
            double deepest = Regex.Matches(Repository.Body(Flowers, "float FlowerCup(float species)"), @"[?:] ([\d.]+)")
                .Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Append(0.6).Max();

            double middle = Math.Sqrt(0.5 * 0.5 + aside * aside);
            double head = 1.0 / Math.Cos(Math.PI / MeadowFlowers.FLOWER_SEGMENTS) + deepest;
            Assert.True(middle <= 1.0, FormattableString.Invariant($"the head's middle is {middle:0.000} of the stem from where the cull measures"));
            Assert.True(head <= reaches, FormattableString.Invariant($"the head reaches {head:0.000} of its reach past its middle, the cull {reaches}"));
        }

        /// <summary>
        /// The draw is skipped only with every flower out of reach: the lens higher over the ground under it than
        /// <see cref="MeadowFlowers.FAR"/> and the most the ground rises within the reach of the blades' ring whose rise it
        /// adds, so that ring must reach as far as the flowers do (a root nearer is never more than that rise over the ground
        /// under the lens, and a root further is further than <see cref="MeadowFlowers.FAR"/> anyway). Seen to fail with the
        /// rise of the nearest ring, whose reach is shorter.
        /// </summary>
        [Fact]
        public void TheFlowersAreSkippedOnlyOutOfReachOfEveryOne()
        {
            Match skip = Regex.Match(Repository.Code(Repository.CoreSource("MeadowFlowers.cs")),
                @"if \(lens\.Y - ground > FAR \+ MeadowBlades\.Rise\((\d)\)\) return;");
            Assert.True(skip.Success, "MeadowFlowers.Draw skips on no rise this test reads");
            int ring = int.Parse(skip.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.True(MeadowBlades.Reach(ring) >= MeadowFlowers.FAR,
                FormattableString.Invariant($"the rise added is ring {ring}'s, which reaches {MeadowBlades.Reach(ring)}, short of the flowers' {MeadowFlowers.FAR}"));
        }

        /// <summary>
        /// The flowers are High and Ultra's, as the blades are: drawn only with the finer meshes and the field's full program,
        /// compiled out of the effect on OpenGL ES (<c>MeadowBladesTests</c> hold the include), and the field told to stop
        /// painting under them only while they are drawn. Seen to fail with the finer meshes' gate taken out.
        /// </summary>
        [Fact]
        public void OnlyTheFinerTiersDrawTheFlowers()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Match gate = Regex.Match(backdrop, @"private bool DrawsFlowers =>([^;]+);");
            Assert.True(gate.Success, "MeadowBackdrop has no DrawsFlowers");
            foreach (string term in new[] { "_flowers != null", "Services.FineMeshes", "_sceneDetail > 0.5f", "MeadowLayer.Flowers" })
                Assert.Contains(term, gate.Groups[1].Value);
            Assert.Contains("if (FlowerStand.x > 0.0 && present > 0.0 && radius < 1.45 * size + aa", Surface);
            Assert.Contains("float contact = present * resolvable * (1.0 - smoothstep(petalEdge, petalEdge * 1.45, radius));", Surface);
        }
    }
}
