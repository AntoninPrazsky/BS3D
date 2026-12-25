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

        //The shader's own lines, read so that they cannot change apart from the arithmetic below
        private static void AssertTheShaderSizesItsBladesSo()
        {
            Assert.Contains("float ease = saturate((range - 0.8 * BladeRing.y) / max(0.2 * BladeRing.y, 1e-3))", Blades);
            Assert.Contains("* (1.0 - saturate((range - 0.8 * BladeRing.z) / (0.2 * BladeRing.z)));", Blades);
            Assert.Contains("float keep = saturate(BladeRing.w / max(range, 1e-3));", Blades);
            Assert.Contains("float presence = saturate((keep - HashBits(seed, 20u, 8u)) * BLADE_FADE / max(keep, 1e-3)) * ease;", Blades);
            Assert.Contains("new Vector4(cell, Begins(ring), Reach(ring), KeepAll(ring))",
                Repository.Body(Repository.Code(Repository.CoreSource("MeadowBlades.cs")), "public void Draw("));
        }

        private static readonly float Fade = (float)Repository.Constant(Blades, "BLADE_FADE");

        private static float Saturate(float x) => Math.Clamp(x, 0f, 1f);

        //A blade's presence, its size against a whole one (Blades.fxh), at a distance from the lens, by its ring and its roll
        private static float Presence(int ring, float range, float roll)
        {
            float begins = MeadowBlades.Begins(ring), ends = MeadowBlades.Reach(ring);
            float ease = Saturate((range - 0.8f * begins) / MathF.Max(0.2f * begins, 1e-3f)) * (1f - Saturate((range - 0.8f * ends) / (0.2f * ends)));
            float keep = Saturate(MeadowBlades.KeepAll(ring) / MathF.Max(range, 1e-3f));
            return Saturate((keep - roll) * Fade / MathF.Max(keep, 1e-3f)) * ease;
        }

        //The presence roll's values: eight bits of the seed
        private static IEnumerable<float> Rolls() => Enumerable.Range(0, 256).Select(k => k / 256f);

        /// <summary>
        /// The rings hand over at one density: the grass the blades make to a unit of ground (every ring's blades' sizes summed,
        /// over every value their roll can take) falls as one over the distance past the finest ring's
        /// <see cref="MeadowBlades.KeepAll"/> and is all of it inside, within the 5 % the two rings' shared easing dips by, all
        /// the way to where the last ring eases out. Seen to fail with each ring keeping its blades to twice the last's
        /// distance, not four times (a step of 2 at every hand-over), and with a blade's shrinking a fixed band of the roll,
        /// not a fraction of what is kept (half as much grass again across a hand-over).
        /// </summary>
        [Fact]
        public void TheRingsHandOverAtOneDensity()
        {
            AssertTheShaderSizesItsBladesSo();
            float[] rolls = Rolls().ToArray();
            float near = MeadowBlades.BLADES / (MeadowBlades.CELL * MeadowBlades.CELL);
            float whole = rolls.Average(u => Presence(0, 0.5f, u));
            float last = MeadowBlades.Reach(MeadowBlades.RINGS - 1);

            for (float d = 0.05f; d < 0.8f * last; d += 0.01f)
            {
                float grass = 0f;
                for (int ring = 0; ring < MeadowBlades.RINGS; ring++)
                {
                    float cell = MeadowBlades.Cell(ring);
                    grass += MeadowBlades.BLADES / (cell * cell) * rolls.Average(u => Presence(ring, d, u));
                }

                float wanted = near * whole * MathF.Min(1f, MeadowBlades.KeepAll(0) / d);
                Assert.True(grass <= wanted * 1.01f && grass >= wanted * 0.95f, FormattableString.Invariant(
                    $"{d:0.00} units from the lens the blades make {grass:0.0} of grass to the unit, not {wanted:0.0}"));
            }
        }

        /// <summary>
        /// No blade appears or vanishes whole: whatever its roll, in every ring, its size changes by no more than a twentieth over
        /// a centimetre of the lens' distance, so a lens moving at any pace sees blades grow and shrink, never pop. The first
        /// version folded the rings' ease into what is kept, and at the ease's end a blade's band of shrinking narrowed to
        /// millimetres: one blade in 256 stood whole until 7.9999 units and was gone by 8. Seen to fail with that again.
        /// </summary>
        [Fact]
        public void NoBladeAppearsOrVanishesWhole()
        {
            AssertTheShaderSizesItsBladesSo();
            for (int ring = 0; ring < MeadowBlades.RINGS; ring++)
                foreach (float roll in Rolls())
                {
                    float before = Presence(ring, 0.01f, roll);
                    for (float d = 0.02f; d <= MeadowBlades.Reach(ring) + 0.01f; d += 0.01f)
                    {
                        float now = Presence(ring, d, roll);
                        if (MathF.Abs(now - before) > 0.05f)
                            Assert.Fail(FormattableString.Invariant(
                                $"ring {ring}: a blade of roll {roll:0.000} goes from {before:0.00} to {now:0.00} of its size at {d:0.00} units"));
                        before = now;
                    }
                }
        }

        /// <summary>
        /// The cull keeps every blade that could show: a point within <c>BLADE_REACH</c> of the one the shader projects, inside
        /// the frustum of any lens (a field of view from 20 to 100 degrees, an aspect up to 3.5:1, looking anywhere), never has
        /// its root thrown away. Seen to fail with the margin the projection's scale alone, which an ultrawide lens with a wide
        /// field of view has under one, and with a fixed margin of two clip units, which let the blades by a low lens vanish
        /// off the frame's bottom.
        /// </summary>
        [Fact]
        public void TheCullKeepsEveryBladeThatCouldShow()
        {
            Assert.Contains("if (rough.w < -BLADE_REACH || abs(rough.x) > rough.w + (Projection[0][0] + 1.0) * BLADE_REACH", Blades);
            Assert.Contains("|| abs(rough.y) > rough.w + (Projection[1][1] + 1.0) * BLADE_REACH)", Blades);
            float reach = (float)Repository.Constant(Blades, "BLADE_REACH");

            Random random = new(1340);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            int shown = 0;
            for (int lens = 0; lens < 400; lens++)
            {
                Vector3 eye = new(Next(-50f, 50f), Next(0.3f, 20f), Next(-50f, 50f));
                Vector3 look = Vector3.Normalize(new Vector3(Next(-1f, 1f), Next(-0.9f, 0.5f), Next(-1f, 1f)));
                Matrix view = Matrix.CreateLookAt(eye, eye + look, Vector3.Up);
                Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(Next(20f, 100f)), Next(1f, 3.5f), 0.1f, 2000f);
                Matrix both = view * projection;

                for (int k = 0; k < 400; k++)
                {
                    Vector3 root = eye + new Vector3(Next(-12f, 12f), Next(-12f, 2f), Next(-12f, 12f));
                    Vector3 offset = new(Next(-1f, 1f), Next(-1f, 1f), Next(-1f, 1f));
                    if (offset.LengthSquared() > 1f) continue;
                    Vector4 tip = Vector4.Transform(new Vector4(root + offset * reach, 1f), both);
                    if (tip.W <= 0.1f || MathF.Abs(tip.X) > tip.W || MathF.Abs(tip.Y) > tip.W) continue;

                    shown++;
                    Vector4 rough = Vector4.Transform(new Vector4(root, 1f), both);
                    bool culled = rough.W < -reach || MathF.Abs(rough.X) > rough.W + (projection.M11 + 1f) * reach
                        || MathF.Abs(rough.Y) > rough.W + (projection.M22 + 1f) * reach;
                    Assert.False(culled, FormattableString.Invariant(
                        $"a blade reaching {offset.Length() * reach:0.00} into the frame of a lens of scale {projection.M11:0.00} is culled"));
                }
            }

            Assert.True(shown > 10000, $"only {shown} points fell in a frame");
        }

        /// <summary>
        /// A ring is skipped only where none of its blades can be within its reach: the ground within a ring's reach of any point
        /// of the meadow (sampled every 8 units over +-600, out to the reach in sixths, every 11.25 degrees) rises less over the
        /// ground there than <see cref="MeadowBlades.Rise"/>, with the drawn grid's 0.22 over the field and a margin. Skipped on
        /// the ground under the lens alone, a ring's blades on a rise within reach went at once as the lens climbed past the
        /// reach. Seen to fail with the rises halved.
        /// </summary>
        [Fact]
        public void ARingIsSkippedOnlyOutOfReachOfEveryBlade()
        {
            Assert.Contains("if (lens.Y - ground > Reach(ring) + Rise(ring)) continue;",
                Repository.Body(Repository.Code(Repository.CoreSource("MeadowBlades.cs")), "public void Draw("));
            MeadowSceneConfig config = new();

            for (int ring = 0; ring < MeadowBlades.RINGS; ring++)
            {
                float reach = MeadowBlades.Reach(ring), worst = 0f;
                for (float x = -600f; x <= 600f; x += 8f)
                    for (float z = -600f; z <= 600f; z += 8f)
                    {
                        float under = TerrainMirror.MeadowGround(x, z, config);
                        for (int k = 1; k <= 6; k++)
                            for (int a = 0; a < 32; a++)
                            {
                                float r = reach * k / 6f, t = a * MathF.Tau / 32f;
                                worst = MathF.Max(worst, TerrainMirror.MeadowGround(x + r * MathF.Cos(t), z + r * MathF.Sin(t), config) - under);
                            }
                    }

                Assert.True(worst + 0.22f + 0.25f <= MeadowBlades.Rise(ring), FormattableString.Invariant(
                    $"ring {ring}: the ground rises {worst:0.00} within its reach of {reach}, over its Rise of {MeadowBlades.Rise(ring)}"));
            }
        }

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
            Assert.Matches(@"#if\s+!OPENGL\s*\n\s*#include\s+""Meadow/Blades\.fxh""\s*\n\s*#include\s+""Meadow/Flowers\.fxh""\s*\n\s*#include\s+""Meadow/Butterflies\.fxh""\s*\n\s*#include\s+""Meadow/Dragonflies\.fxh""\s*\n\s*#include\s+""Meadow/Bees\.fxh""\s*\n\s*#include\s+""Meadow/InsectDetail\.fxh""\s*\n\s*#endif",
                Repository.Text("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Meadow.fx").Replace("\r", ""));
        }
    }
}
