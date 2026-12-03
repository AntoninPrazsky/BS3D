using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// What grows between the forest's grown trees on High and Ultra (#1221): the young broadleaves and the hazels, where they stand
    /// (<see cref="ForestUnderstorey"/>) and how they are built (<see cref="ForestYoungTreeMesh"/>), and that no grown broadleaf is a
    /// toy beside its spruces. Over twenty rolls of the wood, the Game rolling its own each run. Device-free.
    /// </summary>
    public class ForestUnderstoreyTests(ITestOutputHelper output)
    {
        private const int ROLLS = 20;

        private static readonly ForestSceneConfig Forest = new();

        private sealed record Wood(int Roll, ForestScatter Planting, ForestLampLayout Lamps, ForestUnderstorey Understorey);

        private static readonly Lazy<Wood[]> Woods = new(() => Enumerable.Range(0, ROLLS).Select(roll =>
        {
            int seed = ForestScatterRenderer.DEFAULT_SEED + roll;
            ForestScatter planting = ForestScatterRenderer.Plant(seed, Forest, Ground);
            ForestLampLayout lamps = ForestLampLayout.Plan(Forest, planting);
            return new Wood(roll, planting, lamps, ForestUnderstorey.Plant(Forest, planting, lamps, seed));
        }).ToArray());

        private static float Ground(float x, float z) => TerrainMirror.Forest(x, z, Forest);

        private static float Scale(Matrix world) => new Vector3(world.M11, world.M12, world.M13).Length();

        private static float Plan(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

        private static float SpruceHeight(int variant)
        {
            ForestScatterRenderer.SpruceVariant v = ForestScatterRenderer.CONIFER_VARIANTS[variant];
            return (Forest.Trees.ConiferTrunkHeight * (v.Stand ? Forest.Trees.ConiferStandTrunk : 1f) + Forest.Trees.ConiferCrownHeight) * v.Height;
        }

        private static readonly float[] BroadleafHeights = Array.ConvertAll(ForestScatterRenderer.BROADLEAF_SHAPES, v =>
        {
            (float trunkRadius, float trunkHeight, float crownRadius, float crownHeight) = ForestScatterRenderer.BroadleafFigures(Forest.Trees, v);
            return MeadowTreeMesh.ForestGeometry(trunkRadius, trunkHeight, crownRadius, crownHeight, v.Seed, inLeaf: false).Height;
        });

        [Fact]
        public void NothingStandsInACrownInATrunkOrAtALampsPole()
        {
            float nearest = float.MaxValue, trunkNearest = float.MaxValue, poleNearest = float.MaxValue;
            foreach (Wood wood in Woods.Value)
            {
                var grown = new List<(Vector3 Foot, float Trunk, float Crown, float CrownFrom)>();
                for (int v = 0; v < wood.Planting.FineConifers.Length; v++)
                    foreach (ModelInstance tree in wood.Planting.FineConifers[v])
                        grown.Add((tree.World.Translation, Forest.Trees.TrunkBaseRadius * Scale(tree.World),
                            Forest.Trees.ConiferCrownRadius * ForestScatterRenderer.CONIFER_VARIANTS[v].Width * Scale(tree.World),
                            //where its lowest boughs droop to
                            0.6f * Scale(tree.World) * (SpruceHeight(v) - Forest.Trees.ConiferCrownHeight * ForestScatterRenderer.CONIFER_VARIANTS[v].Height)));
                for (int v = 0; v < wood.Planting.FineBroadleaves.Length; v++)
                    foreach (ModelInstance tree in wood.Planting.FineBroadleaves[v])
                    {
                        (float trunk, float bole, float crown, _) = ForestScatterRenderer.BroadleafFigures(Forest.Trees, ForestScatterRenderer.BROADLEAF_SHAPES[v]);
                        grown.Add((tree.World.Translation, trunk * Scale(tree.World), crown * Scale(tree.World), 0.8f * bole * Scale(tree.World)));
                    }

                foreach (ForestUnderstorey.Standing plant in wood.Understorey.All)
                {
                    foreach ((Vector3 foot, float trunk, float crown, float crownFrom) in grown)
                    {
                        float apart = Plan(foot, plant.Foot);
                        trunkNearest = MathF.Min(trunkNearest, apart - trunk);
                        if (plant.Height >= crownFrom) nearest = MathF.Min(nearest, apart / (crown + plant.Reach));
                    }
                    foreach (ForestLampLayout.Lamp lamp in wood.Lamps.Lamps) poleNearest = MathF.Min(poleNearest, Plan(lamp.Foot, plant.Foot) - plant.Reach);
                }
            }

            output.WriteLine($"a plant's axis at least {nearest:F2} of two crowns' radii from a tree's, {trunkNearest:F2} off a trunk, its edge {poleNearest:F2} off a pole");
            Assert.True(nearest >= ForestUnderstorey.CROWNS_APART - 0.001f, $"a plant stands at {nearest:F2} of its own and a crown's radius from that crown's axis");
            Assert.True(trunkNearest >= ForestUnderstorey.FROM_TRUNK - 0.001f, $"a plant stands {trunkNearest:F2} from a trunk's bark");
            Assert.True(poleNearest >= 1f, $"a plant's edge comes to {poleNearest:F2} of a lamp's pole");
        }

        [Fact]
        public void NearlyEveryPlantFindsRoom()
        {
            int trees = Woods.Value.Min(w => w.Understorey.Trees.Sum(t => t.Length)), bushes = Woods.Value.Min(w => w.Understorey.Bushes.Sum(b => b.Length));
            output.WriteLine($"at least {trees} trees and {bushes} hazels of {Forest.Understorey.TreeCount} and {Forest.Understorey.BushCount}");
            Assert.True(trees >= 0.9f * Forest.Understorey.TreeCount, $"{trees} young trees planted");
            Assert.True(bushes >= 0.9f * Forest.Understorey.BushCount, $"{bushes} hazels planted");
        }

        /// <summary>
        /// The owner's complaint, measured: at the spruces' own least scale (0.7) 17 to 19 of a hundred grown broadleaves stood under half the
        /// height of the spruces round them, and 32 of High's were a grown tree's mesh 2 to 8 units tall.
        /// </summary>
        [Fact]
        public void NoGrownBroadleafIsAToyBesideItsSpruces()
        {
            foreach (bool fine in new[] { false, true })
            {
                var ratios = new List<float>();
                float lowest = float.MaxValue;
                foreach (Wood wood in Woods.Value)
                {
                    //The spruces that are no saplings
                    (Vector3 At, float Height)[] spruces = wood.Planting.ConifersAt(fine).SelectMany((bucket, v) => bucket
                        .Select(t => (t.World.Translation, Height: SpruceHeight(v) * Scale(t.World)))).Where(t => t.Height > 9f).ToArray();
                    for (int v = 0; v < wood.Planting.BroadleavesAt(fine).Length; v++)
                        foreach (ModelInstance tree in wood.Planting.BroadleavesAt(fine)[v])
                        {
                            float height = BroadleafHeights[v] * Scale(tree.World);
                            lowest = MathF.Min(lowest, height);
                            float[] beside = spruces.Where(s => Plan(s.At, tree.World.Translation) < 25f).OrderBy(s => Plan(s.At, tree.World.Translation)).Take(4)
                                .Select(s => s.Height).Order().ToArray();
                            if (beside.Length > 1) ratios.Add(height / beside[beside.Length / 2]);
                        }
                }
                float small = ratios.Count(r => r < 0.5f) / (float)ratios.Count;
                output.WriteLine($"{(fine ? "High and Ultra" : "Low and Medium")}: {small:P1} under half the spruces beside them, the lowest {lowest:F1}");
                Assert.True(small <= 0.1f, $"{small:P1} of the broadleaves stand under half the height of the spruces beside them");
                Assert.True(lowest >= 11f, $"a grown broadleaf {lowest:F1} tall");
            }
        }

        [Fact]
        public void EveryFootIsUnderTheGround()
        {
            float worst = float.MaxValue;
            foreach (Wood wood in Woods.Value)
            {
                void Check(ModelInstance[] planted, MeadowShrubGeometry mesh, float foot)
                {
                    foreach (ModelInstance plant in planted)
                        foreach (Vector3[] stem in mesh.Stems)
                        {
                            Vector3 at = Vector3.Transform(stem[0], plant.World);
                            float radius = foot * Scale(plant.World);
                            for (int k = 0; k < 8; k++)
                            {
                                (float sin, float cos) = MathF.SinCos(k * MathHelper.TwoPi / 8f);
                                worst = MathF.Min(worst, Ground(at.X + cos * radius, at.Z + sin * radius) - at.Y);
                            }
                        }
                }
                //A young tree's foot flares to 1.7 of its stem
                for (int v = 0; v < ForestUnderstorey.TREES.Length; v++) Check(wood.Understorey.Trees[v], Tree(v), Tree(v).FootRadius * 1.7f);
                for (int v = 0; v < ForestUnderstorey.BUSHES.Length; v++) Check(wood.Understorey.Bushes[v], Bush(v), Bush(v).FootRadius);
            }
            output.WriteLine($"the shallowest foot's rim is {worst:F3} under the ground");
            Assert.True(worst > 0.03f, $"a stem's foot {worst:F3} under the ground");
        }

        private static readonly Dictionary<int, MeadowShrubGeometry> Built = new();

        private static MeadowShrubGeometry Tree(int v) => Once(v, () =>
            ForestYoungTreeMesh.Build(ForestUnderstorey.TREES[v].Height, ForestUnderstorey.TREES[v].Reach, ForestUnderstorey.TREES[v].Seed));

        private static MeadowShrubGeometry Bush(int v) => Once(100 + v, () => MeadowShrubMesh.Build(ForestUnderstorey.BUSHES[v].Reach, ForestUnderstorey.BUSHES[v].Height,
            ForestUnderstorey.BUSHES[v].Seed, ForestUnderstorey.BUSH_CARD, ForestUnderstorey.BUSH_COVER, ForestUnderstorey.BUSH_FORM));

        private static MeadowShrubGeometry Once(int key, Func<MeadowShrubGeometry> build)
        {
            lock (Built) return Built.TryGetValue(key, out MeadowShrubGeometry g) ? g : Built[key] = build();
        }

        private static IEnumerable<(string Name, MeadowShrubGeometry Mesh, float Height, float Reach)> Meshes()
        {
            for (int v = 0; v < ForestUnderstorey.TREES.Length; v++) yield return ($"young tree {v}", Tree(v), ForestUnderstorey.TREES[v].Height, ForestUnderstorey.TREES[v].Reach);
            for (int v = 0; v < ForestUnderstorey.BUSHES.Length; v++) yield return ($"hazel {v}", Bush(v), ForestUnderstorey.BUSHES[v].Height, ForestUnderstorey.BUSHES[v].Reach);
        }

        /// <summary>The meadow's rule for its shrub: the wood's only open edges are the twigs' base rings, inside a branch's end.</summary>
        [Fact]
        public void TheWoodIsShutButWhereItsTwigsLeave()
        {
            foreach ((string name, MeadowShrubGeometry mesh, _, _) in Meshes())
            {
                List<(Vector3 A, Vector3 B)> open = MeshOpenness.OpenEdges(mesh.WoodVertices, mesh.WoodIndices);
                Assert.NotEmpty(open);
                float near = mesh.TwigRadius * 3.05f;
                foreach ((Vector3 a, Vector3 b) in open)
                    Assert.True(mesh.SprayBases.Any(s => Vector3.Distance(s, a) <= near && Vector3.Distance(s, b) <= near),
                        $"{name}: an open edge of the wood at {a} is not a twig's base ring");
                Assert.True(mesh.WoodVertices.Count <= short.MaxValue && mesh.LeafVertices.Count <= short.MaxValue, $"{name}: too many vertices for its indices");
            }
        }

        /// <summary>What the planting and the intro's lens keep off is the plant's stated size, so the mesh may not outgrow it, and the culling's sphere holds all of it.</summary>
        [Fact]
        public void EachIsTheSizeItIsPlantedAs()
        {
            foreach ((string name, MeadowShrubGeometry mesh, float height, float reach) in Meshes())
            {
                float top = mesh.LeafVertices.Max(v => v.Position.Y);
                Assert.True(top >= 0.8f * height && top <= 1.12f * height, $"{name}: {top:F2} tall for {height:F2}");
                Assert.True(mesh.Reach >= 0.8f * reach && mesh.Reach <= 1.25f * reach, $"{name}: reaches {mesh.Reach:F2} for {reach:F2}");
                foreach (VertexPositionNormalTexture v in mesh.WoodVertices.Concat(mesh.LeafVertices))
                    Assert.True(Vector3.Distance(v.Position, mesh.Bounds.Center) <= mesh.Bounds.Radius * 1.001f, $"{name}: {v.Position} is out of its bounds");
            }
        }

        [Fact]
        public void EveryBranchLeavesItsStemFromInsideIt()
        {
            for (int v = 0; v < ForestUnderstorey.TREES.Length; v++)
            {
                MeadowShrubGeometry tree = Tree(v);
                Vector3[] stem = tree.Stems[0];
                Assert.True(tree.Branches.Count >= 15);
                foreach ((Vector3 from, float radius) in tree.Branches)
                {
                    float off = Enumerable.Range(0, stem.Length - 1).Min(k =>
                    {
                        Vector3 along = stem[k + 1] - stem[k];
                        float s = MathHelper.Clamp(Vector3.Dot(from - stem[k], along) / along.LengthSquared(), 0f, 1f);
                        return Vector3.Distance(from, stem[k] + along * s);
                    });
                    Assert.True(off < 0.5f * radius, $"young tree {v}: a branch starts {off:F3} from the middle of a stem {radius:F3} thick");
                }
            }
        }

        /// <summary>A birch's scars lie on its bark: over it all round, by the lift and no more, and facing out.</summary>
        [Fact]
        public void TheBirchsScarsLieOnItsBark()
        {
            int birch = Array.FindIndex(ForestUnderstorey.TREES, t => t.Birch);
            ForestUnderstorey.TreeShape shape = ForestUnderstorey.TREES[birch];
            MeadowShrubGeometry tree = Tree(birch);
            (List<VertexPositionNormalTexture> vertices, List<short> indices) = ForestYoungTreeMesh.Marks(shape.Height, shape.Reach, shape.Seed);
            Assert.True(indices.Count > 300);

            float least = float.MaxValue, most = 0f;
            for (int t = 0; t < indices.Count; t += 3)
            {
                Vector3 a = vertices[indices[t]].Position, b = vertices[indices[t + 1]].Position, c = vertices[indices[t + 2]].Position;
                Vector3 outward = Vector3.Normalize(vertices[indices[t]].Normal + vertices[indices[t + 1]].Normal + vertices[indices[t + 2]].Normal);
                Assert.True(Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f, $"a scar's triangle at {a} faces the stem");

                //From just outside the scar in to the bark
                Vector3 middle = (a + b + c) / 3f;
                var ray = new Ray(middle + outward * 0.1f, -outward);
                float hit = float.MaxValue;
                //The stem's own sides, the first thing swept: a branch may leave it through a scar
                for (int w = 0; w < ForestYoungTreeMesh.STEM_PIECES * ForestYoungTreeMesh.STEM_SIDES * 6; w += 3)
                {
                    Vector3 p = tree.WoodVertices[tree.WoodIndices[w]].Position, q = tree.WoodVertices[tree.WoodIndices[w + 1]].Position, r = tree.WoodVertices[tree.WoodIndices[w + 2]].Position;
                    if (Hit(ray, p, q, r) is float at) hit = MathF.Min(hit, at);
                }
                Assert.True(hit < 1f, $"no bark under the scar at {middle}");
                least = MathF.Min(least, hit - 0.1f);
                most = MathF.Max(most, hit - 0.1f);
            }
            output.WriteLine($"the scars stand {least:F4} to {most:F4} off the bark");
            Assert.True(least > 0.004f, $"a scar {least:F4} off the bark");
            Assert.True(most < 0.03f, $"a scar {most:F4} off the bark");
        }

        private static float? Hit(Ray ray, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(ray.Direction, e2);
            float det = Vector3.Dot(e1, p);
            if (MathF.Abs(det) < 1e-9f) return null;
            Vector3 s = ray.Position - a, q = Vector3.Cross(s, e1);
            float u = Vector3.Dot(s, p) / det, v = Vector3.Dot(ray.Direction, q) / det, t = Vector3.Dot(e2, q) / det;
            return u < 0f || v < 0f || u + v > 1f || t < 0f ? null : t;
        }
    }
}
