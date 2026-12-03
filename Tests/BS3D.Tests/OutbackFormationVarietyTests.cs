using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// How much the outback's monoliths repeat (#1227, the owner: "each one should be different, they should not repeat"). Every
    /// formation within <see cref="REACH"/> is measured off <see cref="TerrainMirror"/>, the ground the shader draws, as a player
    /// tells one from another: how big it is, how its sides fall, how lopsided it is and how its wall is cut. The distance of two
    /// is the length of the difference in <see cref="Shape.Figures"/>, each figure in steps a player tells at a glance, so about 1
    /// is one plain difference and 0 is the same rock twice.
    /// </summary>
    public class OutbackFormationVarietyTests(ITestOutputHelper output)
    {
        //As far out as a formation still keeps most of its own colour, and how far apart in bearing two can be in one frame: the
        //play camera's lens is some 70 degrees across
        private const float REACH = 900f, FRAME_DEGREES = 70f;

        private const int BEARINGS = 72, RINGS = 48;

        private static readonly OutbackSceneConfig Config = new();

        private sealed record Shape(Vector2 Centre, float Height, float Width, float Aspect, float[] Fall, float Lean, float Cut, float Cuts)
        {
            /// <summary>The shape as a point: each figure over the step of it that reads as a difference.</summary>
            public float[] Figures =>
                new[] { Height / 10f, Width / 20f, Aspect / 0.5f, Lean / 0.12f, Cut / 0.04f, Cuts / 5f }.Concat(Fall.Select(f => f / 0.15f)).ToArray();

            public float To(Shape other) => MathF.Sqrt(Figures.Zip(other.Figures, (a, b) => (a - b) * (a - b)).Sum());
        }

        private static Shape Measure(TerrainMirror.Footprint f)
        {
            float Rise(Vector2 p) => TerrainMirror.OutbackRise(p.X, p.Y, Config);
            Vector2 across = new(-f.Axis.Y, f.Axis.X);
            Vector2 At(float bearing, float u) => f.Centre + f.Axis * (MathF.Cos(bearing) * u * f.SemiLong) + across * (MathF.Sin(bearing) * u * f.SemiShort);

            float top = 0f;
            for (int b = 0; b < BEARINGS; b++)
                for (int r = 0; r < RINGS; r++) top = MathF.Max(top, Rise(At(b * MathHelper.TwoPi / BEARINGS, (r + 0.5f) / RINGS)));

            //The share of the foot's area that stands over each height: a table is all shares alike, a cone falls evenly
            float[] levels = { 0.12f, 0.3f, 0.5f, 0.7f, 0.88f };
            var area = new float[levels.Length];
            Vector2 middle = Vector2.Zero, weighed = Vector2.Zero;
            float weight = 0f;
            for (int b = 0; b < BEARINGS; b++)
                for (int r = 0; r < RINGS; r++)
                {
                    float u = (r + 0.5f) / RINGS;
                    Vector2 p = At(b * MathHelper.TwoPi / BEARINGS, u);
                    float h = Rise(p);
                    for (int k = 0; k < levels.Length; k++) if (h > levels[k] * top) area[k] += u;
                    if (h > levels[0] * top) middle += p * u;
                    weighed += p * (u * h);
                    weight += u * h;
                }
            float cell = MathHelper.TwoPi / BEARINGS / RINGS * f.SemiLong * f.SemiShort;
            float width = 2f * MathF.Sqrt(area[0] * cell / MathF.PI);

            //The wall's outline half way up, round the axis: what is left of it when its broad shape is taken off is the gullies
            var outline = new float[BEARINGS];
            for (int b = 0; b < BEARINGS; b++)
                for (int r = RINGS * 3; r > 0; r--)
                    if (Rise(At(b * MathHelper.TwoPi / BEARINGS, r / (RINGS * 3f))) > 0.5f * top) { outline[b] = r / (RINGS * 3f); break; }
            float mean = MathF.Max(outline.Average(), 1e-3f);
            var fine = new float[BEARINGS];
            const int BROAD = 6;
            for (int b = 0; b < BEARINGS; b++)
                fine[b] = outline[b] / mean - Enumerable.Range(-BROAD, 2 * BROAD + 1).Average(k => outline[(b + k + BEARINGS) % BEARINGS]) / mean;
            float cut = MathF.Sqrt(fine.Average(v => v * v));
            int cuts = Enumerable.Range(0, BEARINGS).Count(b => fine[b] < -0.02f && fine[b] <= fine[(b + 1) % BEARINGS] && fine[b] < fine[(b + BEARINGS - 1) % BEARINGS]);

            float across0 = 0f, along0 = 0f;
            for (int b = 0; b < BEARINGS; b++)
            {
                float angle = b * MathHelper.TwoPi / BEARINGS;
                along0 = MathF.Max(along0, MathF.Abs(MathF.Cos(angle)) * outline[b] * f.SemiLong);
                across0 = MathF.Max(across0, MathF.Abs(MathF.Sin(angle)) * outline[b] * f.SemiShort);
            }

            return new Shape(f.Centre, top, width, MathF.Max(along0, across0) / MathF.Max(MathF.Min(along0, across0), 1f),
                area.Skip(1).Select(a => a / area[0]).ToArray(), ((weighed / weight - middle / area[0]).Length()) / (0.5f * width), cut, cuts);
        }

        private static float Between(Vector2 a, Vector2 b) =>
            MathHelper.ToDegrees(MathF.Acos(MathHelper.Clamp(Vector2.Dot(Vector2.Normalize(a), Vector2.Normalize(b)), -1f, 1f)));

        [Fact]
        public void No_two_monoliths_in_one_frame_are_alike()
        {
            Dictionary<Shape, TerrainMirror.RockKind> kinds = TerrainMirror.OutbackFootprints(Config, REACH).Where(f => !f.Outcrop).ToDictionary(Measure, f => f.Kind);
            List<Shape> shapes = kinds.Keys.OrderBy(s => s.Centre.Length()).ToList();

            var nearest = new List<float>();
            foreach (Shape s in shapes)
            {
                Shape like = shapes.Where(o => o != s && Between(o.Centre, s.Centre) < FRAME_DEGREES).MinBy(s.To);
                nearest.Add(s.To(like));
                output.WriteLine($"{kinds[s],-9} ({s.Centre.X,5:F0},{s.Centre.Y,5:F0}) tall {s.Height,4:F0} wide {s.Width,4:F0} aspect {s.Aspect:F2} fall {string.Join(" ", s.Fall.Select(f => f.ToString("F2")))} lean {s.Lean:F2} cut {s.Cut:F3} x{s.Cuts,2} | like ({like.Centre.X,5:F0},{like.Centre.Y,5:F0}) {s.To(like):F2}");
            }

            nearest.Sort();
            output.WriteLine($"{shapes.Count} monoliths; the nearest other in a frame: least {nearest[0]:F2}, a tenth under {nearest[nearest.Count / 10]:F2}, half under {nearest[nearest.Count / 2]:F2}, most {nearest[^1]:F2}");
            Assert.True(shapes.Count >= 15, $"{shapes.Count} monoliths: too few to say how much they repeat");
            Assert.True(nearest[0] >= LEAST_ALIKE, $"two monoliths in one frame are {nearest[0]:F2} apart");
            Assert.True(nearest[nearest.Count / 2] >= HALF_ALIKE, $"half the monoliths have another in the frame within {nearest[nearest.Count / 2]:F2}");
        }

        //What the ground keeps. Before #1227 the least was 0.58 and half of them were under 0.87: two kinds, each one shape at a few sizes
        private const float LEAST_ALIKE = 1f, HALF_ALIKE = 1.8f;

        /// <summary>The kinds are laid by a colouring of the lattice, so a rock never stands beside its own kind, and all of them are met.</summary>
        [Fact]
        public void No_rock_stands_beside_its_own_kind()
        {
            var met = new HashSet<TerrainMirror.RockKind>();
            for (int z = -9; z <= 9; z++)
                for (int x = -9; x <= 9; x++)
                {
                    TerrainMirror.RockKind kind = TerrainMirror.KindAt(new Vector2(x, z));
                    met.Add(kind);
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                            if ((dx, dz) != (0, 0))
                                Assert.True(TerrainMirror.KindAt(new Vector2(x + dx, z + dz)) != kind, $"a {kind} at ({x}, {z}) and beside it at ({x + dx}, {z + dz})");
                }

            Assert.Equal(Enum.GetValues<TerrainMirror.RockKind>().Length, met.Count);
        }

        /// <summary>
        /// A formation stands whole or not at all: none of it inside the clearing round the arena, whose edge used to scale it down to
        /// a stump, and none of it past its own footprint, where its mesh ends and the plain begins. Asked of a wider clearing too:
        /// of the shipped one's size no rolled rock happens to reach into it, rule or no rule.
        /// </summary>
        [Theory]
        [InlineData(0f)]
        [InlineData(95f)]
        public void A_formation_stands_whole_inside_its_footprint_and_outside_the_clearing(float wider)
        {
            var config = new OutbackSceneConfig();
            config.Terrain.ClearingRadius += wider;
            List<TerrainMirror.Footprint> rocks = TerrainMirror.OutbackFootprints(config, REACH);
            float tallest = 0f;
            foreach (TerrainMirror.Footprint f in rocks)
            {
                Vector2 across = new(-f.Axis.Y, f.Axis.X);
                for (int b = 0; b < BEARINGS; b++)
                {
                    float a = b * MathHelper.TwoPi / BEARINGS;
                    Vector2 edge = f.Centre + f.Axis * (MathF.Cos(a) * f.SemiLong) + across * (MathF.Sin(a) * f.SemiShort);
                    Assert.True(edge.Length() > config.Terrain.ClearingRadius - 1f, $"the {f.Kind} at {f.Centre} reaches to {edge.Length():F1} of the arena's axis");
                    if (f.Outcrop) continue;

                    float rise = TerrainMirror.OutbackRise(edge.X, edge.Y, config);
                    Assert.True(rise < 0.02f, $"the {f.Kind} at {f.Centre} still stands {rise:F2} high at its footprint's edge");
                    tallest = MathF.Max(tallest, TerrainMirror.OutbackRise(f.Centre.X, f.Centre.Y, config));
                }
            }

            Assert.True(tallest > 0.5f * config.Terrain.RockHeight, $"the tallest middle is {tallest:F1}: the formations were not found where they are listed");
        }
    }
}
