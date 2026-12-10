using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The grass standing up on the meadow (#1340, <see cref="MeadowBlades"/> and <c>Meadow/Blades.fxh</c>), with no device: the
    /// cells each ring lays, the rings' hand-over at one density, each blade's rolls on bits of their own, and which tiers draw
    /// them. How the blades look is the captures' and the owner's.
    /// </summary>
    public class MeadowBladesTests
    {
        private static readonly string Blades = Repository.WithoutComments(Repository.ShaderText("Meadow", "Blades.fxh"));

        /// <summary>
        /// A ring lays every cell a blade within its reach of the lens can stand in, wherever in its cell the lens stands: the
        /// shader rolls a blade anywhere in its cell, and a cell left out of the disc is a hole in the grass by the lens' side
        /// that opens and shuts as it moves. Seen to fail with the disc's margin cut from one and a half cells to a half.
        /// </summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void ARingLaysEveryCellABladeWithinItsReachCanStandIn(int ring)
        {
            float cell = MeadowBlades.Cell(ring), reach = MeadowBlades.Reach(ring);
            HashSet<(int, int)> laid = new(MeadowBlades.Offsets(cell, reach).Select(o => ((int)o.X, (int)o.Y)));
            int r = (int)MathF.Ceiling(reach / cell) + 3;
            Random random = new(1340 + ring);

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
                                $"ring {ring}: the cell ({i}, {j}) off the lens' at ({lens.X:0.00}, {lens.Y:0.00}) is within {reach} and not laid"));
                    }
            }
        }

        /// <summary>
        /// The rings hand over at one density: the blades standing to a unit of ground, every ring's summed, fall as one over the
        /// distance past the finest ring's <see cref="MeadowBlades.KeepAll"/> and are all of it inside, within the 5 % the two
        /// rings' shared easing dips by, all the way to where the last ring eases out. The keep and the ease are the shader's,
        /// and its lines are read so that they cannot change apart from this. Seen to fail with each ring keeping its blades to
        /// twice the last's distance, not four times (a step of 2 at every hand-over), and with the ease's band a third.
        /// </summary>
        [Fact]
        public void TheRingsHandOverAtOneDensity()
        {
            Assert.Contains("float ease = saturate((range - 0.8 * BladeRing.y) / max(0.2 * BladeRing.y, 1e-3))", Blades);
            Assert.Contains("* (1.0 - saturate((range - 0.8 * BladeRing.z) / (0.2 * BladeRing.z)));", Blades);
            Assert.Contains("float keep = saturate(BladeRing.w / max(range, 1e-3)) * ease;", Blades);
            Assert.Contains("new Vector4(cell, Begins(ring), Reach(ring), KeepAll(ring))",
                Repository.Body(Repository.Code(Repository.CoreSource("MeadowBlades.cs")), "public void Draw("));

            static float Saturate(float x) => Math.Clamp(x, 0f, 1f);
            float near = MeadowBlades.BLADES / (MeadowBlades.CELL * MeadowBlades.CELL);
            float last = MeadowBlades.Reach(MeadowBlades.RINGS - 1);

            for (float d = 0.05f; d < 0.8f * last; d += 0.01f)
            {
                float standing = 0f;
                for (int ring = 0; ring < MeadowBlades.RINGS; ring++)
                {
                    float begins = MeadowBlades.Begins(ring), ends = MeadowBlades.Reach(ring), cell = MeadowBlades.Cell(ring);
                    float ease = Saturate((d - 0.8f * begins) / MathF.Max(0.2f * begins, 1e-3f)) * (1f - Saturate((d - 0.8f * ends) / (0.2f * ends)));
                    float keep = Saturate(MeadowBlades.KeepAll(ring) / MathF.Max(d, 1e-3f)) * ease;
                    standing += MeadowBlades.BLADES / (cell * cell) * keep;
                }

                float wanted = near * MathF.Min(1f, MeadowBlades.KeepAll(0) / d);
                Assert.True(standing <= wanted * 1.001f && standing >= wanted * 0.95f, FormattableString.Invariant(
                    $"{d:0.00} units from the lens {standing:0.0} blades stand to the unit, not {wanted:0.0}"));
            }
        }

        /// <summary>
        /// A blade's shrinking is a fraction of what is kept, so the grass the kept blades make, their sizes summed, is in
        /// proportion to their count and as continuous as it is at the rings' hand-over. With a band of fixed width a ring's
        /// thinned tail was mostly shrinking blades and the next ring's first mostly whole ones: half as much grass again
        /// across the hand-over.
        /// </summary>
        [Fact]
        public void ABladeShrinksAwayOverAFractionOfItsDistance() =>
            Assert.Contains("float presence = saturate((keep - HashBits(seed, 20u, 8u)) * BLADE_FADE / max(keep, 1e-3));", Blades);

        /// <summary>
        /// Each roll of a blade is its own: no two of its <c>HashBits</c> reads of one seed share a bit, or two of its traits
        /// (where it stands, whether it is kept, how tall, which way it faces, what kind it is) move together, a bias no capture
        /// shows. The first draft read the keep's roll and the lean's from the same four bits. Seen to fail with the lean read
        /// from bits 24 to 27 of the first seed again.
        /// </summary>
        [Fact]
        public void EachRollOfABladeIsItsOwnBits()
        {
            Dictionary<string, ulong> used = new();
            int reads = 0;
            foreach (Match call in Regex.Matches(Blades, @"HashBits\(\s*(\w+)\s*,\s*(\d+)u\s*,\s*(\d+)u\s*\)"))
            {
                string seed = call.Groups[1].Value;
                int first = int.Parse(call.Groups[2].Value), count = int.Parse(call.Groups[3].Value);
                Assert.True(first + count <= 32, $"{call.Value} reads past the seed's 32 bits");

                ulong bits = ((1UL << count) - 1UL) << first;
                used.TryGetValue(seed, out ulong taken);
                Assert.True((taken & bits) == 0, $"{call.Value} shares bits with another roll of {seed}");
                used[seed] = taken | bits;
                reads++;
            }

            Assert.True(reads >= 12, $"only {reads} rolls read: the pattern no longer matches the shader's calls");
        }

        /// <summary>
        /// The blades are High and Ultra's (#1340): drawn only with the finer meshes and the field's full program, compiled out
        /// of the effect on OpenGL ES (whose tiers never draw them, and whose constant budget they would spend), and the sward
        /// the field darkens under them is darkened only while they are drawn. Seen to fail with the finer meshes' gate taken
        /// out, and with the include moved out of its <c>#if</c>.
        /// </summary>
        [Fact]
        public void OnlyTheFinerTiersDrawTheBlades()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Match gate = Regex.Match(backdrop, @"private bool DrawsBlades =>([^;]+);");
            Assert.True(gate.Success, "MeadowBackdrop has no DrawsBlades");
            foreach (string term in new[] { "_blades != null", "Services.FineMeshes", "_sceneDetail > 0.5f", "MeadowLayer.Blades" })
                Assert.Contains(term, gate.Groups[1].Value);

            Assert.Contains("blades ? MeadowBlades.SWARD : 0f", backdrop);
            Assert.Matches(@"#if\s+!OPENGL\s*\n\s*#include\s+""Meadow/Blades\.fxh""\s*\n\s*#endif",
                Repository.Text("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Meadow.fx").Replace("\r", ""));
        }
    }
}
