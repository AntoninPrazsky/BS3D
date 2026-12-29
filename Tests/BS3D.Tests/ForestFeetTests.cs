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
    /// How what stands in the forest's floor stands in it on High and Ultra (#1224): the roots under a trunk (<see cref="RootFoot"/>), the
    /// bare wood over them (<see cref="ForestWood"/>), the litter heaped against everything (<see cref="ForestSeats"/>) and the ground all
    /// of it is stood on (<see cref="TerrainGridCache.DrawnHeight"/>). Device-free.
    /// </summary>
    public class ForestFeetTests(ITestOutputHelper output)
    {
        private static readonly ForestSceneConfig Forest = new();

        private static float Ground(float x, float z) => TerrainMirror.Forest(x, z, Forest);

        private static float Drawn(float x, float z) => ForestBackdrop.DrawnFloor(Forest, x, z);

        /// <summary>A trunk a foot goes round, and the form it takes there, as <see cref="ForestDressing"/> hands them over.</summary>
        private sealed record Trunk(string Name, Func<float, float> At, float Radius, RootFoot.Form Form, float Top);

        private static readonly Trunk[] Trunks = AllTrunks().ToArray();

        private static IEnumerable<Trunk> AllTrunks()
        {
            foreach (ForestScatterRenderer.SpruceVariant v in ForestScatterRenderer.CONIFER_VARIANTS)
            {
                (SpruceWhorlPlan plan, float trunk) = ForestScatterRenderer.PlanOf(Forest.Trees, v);
                yield return new Trunk("spruce", y => ForestWood.SpruceRadius(plan, trunk, y), trunk, RootFoot.SPRUCE, plan.BaseY);
            }
            foreach (var v in ForestScatterRenderer.BROADLEAF_SHAPES)
            {
                float trunk = ForestScatterRenderer.BroadleafFigures(Forest.Trees, v).TrunkRadius;
                yield return new Trunk("broadleaf", y => MeadowTreeMesh.BoleRadius(trunk, y), trunk, RootFoot.BROADLEAF, float.MaxValue);
            }
            foreach (Vector2 shape in ForestScatterRenderer.STUMP_SHAPES)
            {
                float radius = Forest.Stumps.Radius * shape.X, height = Forest.Stumps.Height * shape.Y;
                yield return new Trunk("stump", y => ForestWood.StumpRadius(radius, height, y), radius, ForestWood.StumpForm(radius, height), height);
            }
            foreach (Vector2 shape in ForestScatterRenderer.SNAG_SHAPES)
            {
                float radius = Forest.Snags.Radius * shape.Y;
                yield return new Trunk("snag", y => SnagMesh.FootRadius(radius, y), radius, RootFoot.SPRUCE, float.MaxValue);
            }
        }

        private const int ROLLS = 60;

        private static IEnumerable<(Trunk Trunk, List<VertexPositionNormalTexture> V, List<short> I)> Feet()
        {
            foreach (Trunk trunk in Trunks)
                for (int seed = 1200; seed < 1200 + ROLLS; seed++)
                    foreach (RootFoot.Detail detail in new[] { RootFoot.NEAR, RootFoot.FAR })
                    {
                        (List<VertexPositionNormalTexture> v, List<short> i, _) = RootFoot.Build(trunk.At, trunk.Radius, trunk.Form, seed, detail);
                        yield return (trunk, v, i);
                    }
        }

        /// <summary>Triangles wound against their own normals by more than a crease explains (Tools/WindingCheck's judgement).</summary>
        private static int Folded(IReadOnlyList<VertexPositionNormalTexture> v, IReadOnlyList<int> idx)
        {
            int folded = 0;
            for (int t = 0; t < idx.Count; t += 3)
            {
                VertexPositionNormalTexture a = v[idx[t]], b = v[idx[t + 1]], c = v[idx[t + 2]];
                Vector3 face = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                if (face.Length() < 1e-9f) continue;
                if (Vector3.Dot(Vector3.Normalize(face), Vector3.Normalize(a.Normal + b.Normal + c.Normal)) > 0.2f) folded++;
            }
            return folded;
        }

        [Fact]
        public void ARootIsShutAndNeverFoldsOverItself()
        {
            int feet = 0, folded = 0, triangles = 0;
            foreach ((Trunk trunk, List<VertexPositionNormalTexture> v, List<short> i) in Feet())
            {
                Assert.Empty(MeshOpenness.OpenEdges(v, i));
                folded += Folded(v, i.ConvertAll(x => (int)x));
                triangles += i.Count / 3;
                feet++;
            }
            output.WriteLine($"{feet} feet, {triangles / feet} triangles each, {folded} folded");
            Assert.Equal(0, folded);
        }

        /// <summary>The skin has no edge of its own on the trunk: its top ring is inside the wood, and what is next to it outside.</summary>
        [Fact]
        public void ASkinStartsInsideItsTrunk()
        {
            foreach ((Trunk trunk, List<VertexPositionNormalTexture> v, _) in Feet())
            {
                float rise = trunk.Form.Rise * trunk.Radius;
                Assert.True(rise < trunk.Top, $"a {trunk.Name}'s buttresses end at {rise:F2}, over its {trunk.Top:F2}");
                List<VertexPositionNormalTexture> top = v.Where(p => p.TextureCoordinate.X <= 1f && MathF.Abs(p.Position.Y - rise) < 1e-3f).ToList();
                Assert.True(top.Count > trunk.Form.Buttresses);
                foreach (VertexPositionNormalTexture p in top)
                    Assert.True(new Vector2(p.Position.X, p.Position.Z).Length() < 0.95f * trunk.At(rise), $"a {trunk.Name}'s skin stands off its trunk at the top");
            }
        }

        /// <summary>Every root ends under the ground it runs over, and none of it rises off it past where the buttress left it.</summary>
        [Fact]
        public void ARootLiesOnTheGroundAndEndsUnderIt()
        {
            float highest = 0f;
            foreach ((Trunk trunk, List<VertexPositionNormalTexture> v, _) in Feet())
            {
                float leaves = trunk.At(0f) + trunk.Radius * trunk.Form.Swell;
                foreach (VertexPositionNormalTexture p in v.Where(p => p.TextureCoordinate.X >= 2f))
                {
                    float away = new Vector2(p.Position.X, p.Position.Z).Length();
                    if (p.TextureCoordinate.Y >= 1f) Assert.True(p.Position.Y < 0f, $"a {trunk.Name}'s root ends {p.Position.Y:F3} over the ground");
                    if (away > 1.3f * leaves) highest = MathF.Max(highest, p.Position.Y / trunk.Radius);
                }
            }
            output.WriteLine($"a root stands {highest:F2} of its trunk's radius over the ground at most");
            Assert.True(highest < 0.6f);
        }

        /// <summary>On a slope a foot's roots lie along it, its trunk where the tree's is, however that leans.</summary>
        [Theory]
        [InlineData(0f, 0f)]
        [InlineData(0.6f, -0.3f)]
        [InlineData(-0.9f, 0.4f)]
        public void AFootFollowsItsSlopeAndItsTrunk(float slopeX, float slopeZ)
        {
            float Plane(float x, float z) => 3f + slopeX * x + slopeZ * z;
            foreach (float yaw in new[] { 0f, 1.1f, 4f })
                foreach (float lean in new[] { 0f, 0.07f })
                {
                    const float X = 12f, Z = -7f, SCALE = 1.3f;
                    Matrix tree = ForestScatter.PlantedWorld(X, Plane(X, Z), Z, SCALE, yaw, lean, 0.8f);
                    Matrix foot = RootFoot.Stand(tree, Plane, 2f);

                    //What lies on the mesh's own ground lies on the world's, the same way round the trunk as the tree's
                    foreach (Vector3 on in new[] { Vector3.UnitX, Vector3.UnitZ, new Vector3(-2f, 0f, 1.5f) })
                    {
                        Vector3 p = Vector3.Transform(on, foot);
                        Assert.Equal(Plane(p.X, p.Z), p.Y, 3);
                        Vector3 turned = Vector3.TransformNormal(on, Matrix.CreateRotationY(yaw));
                        Assert.True(Vector2.Dot(Vector2.Normalize(new Vector2(p.X - foot.M41, p.Z - foot.M43)), Vector2.Normalize(new Vector2(turned.X, turned.Z))) > 0.99f);
                    }

                    //And its trunk's axis is the tree's: a point up it is on the tree's own axis
                    Vector3 up = Vector3.Transform(new Vector3(0f, 3f, 0f), foot) - tree.Translation, axis = Vector3.Normalize(new Vector3(tree.M21, tree.M22, tree.M23));
                    Assert.True((up - axis * Vector3.Dot(up, axis)).Length() < 0.01f, "the foot stands beside its trunk");
                    Assert.True(foot.Determinant() > 0f, "a mirrored foot is wound backwards");
                }
        }

        /// <summary>The ground a foot is stood on is the grid's triangles', and not the height field they are hung on.</summary>
        [Fact]
        public void TheDrawnGroundIsTheGrids()
        {
            //The forest's grid as TerrainGridCache builds it, over a lens somewhere: TerrainPass centres it in whole cells
            const int N = ForestBackdrop.FOREST_GRID_N;
            const float EXTENT = ForestBackdrop.FOREST_EXTENT, STEP = EXTENT / (N - 1);
            var lens = new Vector2(MathF.Round(37f / STEP) * STEP, MathF.Round(-91f / STEP) * STEP);
            int[] indices = TerrainGridCache.BlockIndices(N, TerrainGridCache.BLOCK_QUADS, out _, out _, out _);
            Vector3 Vertex(int i)
            {
                float x = -EXTENT / 2f + i % N * STEP + lens.X, z = -EXTENT / 2f + i / N * STEP + lens.Y;
                return new Vector3(x, Ground(x, z), z);
            }

            var rng = new Random(1224);
            float most = 0f, off = 0f;
            for (int k = 0; k < 4000; k++)
            {
                int t = rng.Next(indices.Length / 3) * 3;
                Vector3 a = Vertex(indices[t]), b = Vertex(indices[t + 1]), c = Vertex(indices[t + 2]);
                float u = (float)rng.NextDouble(), w = (float)rng.NextDouble();
                if (u + w > 1f) (u, w) = (1f - u, 1f - w);
                Vector3 p = a + (b - a) * u + (c - a) * w;
                most = MathF.Max(most, MathF.Abs(Drawn(p.X, p.Z) - p.Y));
                off = MathF.Max(off, MathF.Abs(Ground(p.X, p.Z) - p.Y));
            }
            output.WriteLine($"the drawn ground is the grid's to {most:F4}; the height field is {off:F2} off it");
            Assert.True(most < 0.01f);
            Assert.True(off > 0.2f, "the height field is the grid's: the test measures nothing");
        }

        private sealed record Wood(ForestScatter Planting, ForestLampLayout Lamps, List<ForestSeats.Seat> Seats);

        private static readonly Lazy<Wood[]> Woods = new(() => Enumerable.Range(0, 6).Select(roll =>
        {
            int seed = ForestScatterRenderer.DEFAULT_SEED + roll;
            ForestScatter planting = ForestScatterRenderer.Plant(seed, Forest, Ground);
            ForestLampLayout lamps = ForestLampLayout.Plan(Forest, planting);
            planting.Understorey = ForestUnderstorey.Plant(Forest, planting, lamps, seed);
            return new Wood(planting, lamps, ForestSeats.Of(Forest, planting, lamps, Drawn));
        }).ToArray());

        /// <summary>Nothing stands on a bare floor: whatever is planted in reach has a seat at its foot.</summary>
        [Fact]
        public void EveryFootHasASeat()
        {
            foreach (Wood wood in Woods.Value)
            {
                void Seated(string what, IEnumerable<Vector3> feet, int least)
                {
                    int count = 0;
                    foreach (Vector3 foot in feet)
                    {
                        if (new Vector2(foot.X, foot.Z).Length() > ForestSeats.REACH) continue;
                        Assert.True(wood.Seats.Any(s => s.Half == 0f && Vector2.Distance(s.Centre, new Vector2(foot.X, foot.Z)) < 1e-3f), $"a {what} at {foot} stands on the bare floor");
                        count++;
                    }
                    Assert.True(count >= least, $"{count} of {what}: the test looks at nothing");
                }
                static IEnumerable<Vector3> At(ModelInstance[][] buckets) => buckets.SelectMany(b => b).Select(i => i.World.Translation);
                Seated("spruce", At(wood.Planting.FineConifers), 200);
                Seated("broadleaf", At(wood.Planting.FineBroadleaves), 30);
                Seated("rock", At(wood.Planting.FineRocks), 20);
                Seated("stump", At(wood.Planting.FineStumps), 5);
                Seated("snag", At(wood.Planting.FineSnags), 5);
                Seated("young tree", At(wood.Planting.Understorey.Trees), 20);
                Seated("hazel", At(wood.Planting.Understorey.Bushes), 10);
                Seated("lamp", wood.Lamps.Lamps.Select(l => l.Foot), 3);

                //A log is seated along what shows of it, and lies over the floor somewhere or it would not have been planted
                int logs = At(wood.Planting.FineLogs).Count(p => new Vector2(p.X, p.Z).Length() < ForestSeats.REACH);
                int along = wood.Seats.Count(s => s.Half > 0f);
                Assert.InRange(along, logs, 2 * logs);
            }
        }

        /// <summary>
        /// A seat has no edge on the floor: up to <see cref="ForestSeats.OVER"/> it lies over the ground as it is drawn and past it under,
        /// and where it goes under there is nothing on it but the floor: no shade, no dug earth's share, and the ground's own normal.
        /// </summary>
        [Fact]
        public void ASeatMeetsTheFloorAsTheFloor()
        {
            Wood wood = Woods.Value[0];
            (List<VertexPositionNormalTexture> v, List<int> idx, _) = ForestSeats.Build(wood.Seats, Drawn, Ground);
            Assert.Equal(wood.Seats.Count * ForestSeats.TrianglesPerSeat * 3, idx.Count);
            int perSeat = v.Count / wood.Seats.Count, rings = (perSeat - 1) / ForestSeats.SIDES;

            //Wound as the ground's own up is, but for the rim's band, which goes steeply under it round the smallest seats
            //and but for the lid inside the wood, which nobody sees: a long log's is one fan over the ground's own bends, steep against
            //the litter's normals on a few of any planting's logs, so of it only the winding is asked
            var shown = new List<int>();
            for (int t = 0; t < idx.Count; t += 3)
            {
                if (idx[t] % perSeat == perSeat - 1)
                {
                    Vector3 a = v[idx[t]].Position, b = v[idx[t + 1]].Position, c = v[idx[t + 2]].Position;
                    Assert.True(Vector3.Cross(b - a, c - a).Y < 0f, $"a seat's lid at {a} faces down");
                }
                else if (Enumerable.Range(t, 3).All(i => idx[i] % perSeat / ForestSeats.SIDES != rings - 1)) shown.AddRange(idx.GetRange(t, 3));
            }
            Assert.True(shown.Count > idx.Count / 2);
            Assert.Equal(0, Folded(v, shown));

            float tilt = 0f;
            for (int first = 0; first < v.Count; first += perSeat)
                for (int i = 0; i < perSeat - 1; i++)
                {
                    VertexPositionNormalTexture p = v[first + i];
                    float over = p.Position.Y - Drawn(p.Position.X, p.Position.Z);
                    bool rim = i / ForestSeats.SIDES == rings - 1, goes = i / ForestSeats.SIDES == rings - 2;
                    if (rim) Assert.True(over < -0.5f * ForestSeats.SINK, $"a seat's rim lies {over:F3} over the ground");
                    else Assert.True(over > 0.5f * ForestSeats.LIFT, $"a seat lies {-over:F3} under the ground");
                    if (!rim && !goes) continue;

                    Assert.Equal(0f, p.TextureCoordinate.X, 2);
                    const float E = 1.2f;
                    float h = Ground(p.Position.X, p.Position.Z);
                    Vector3 ground = Vector3.Normalize(new Vector3(-(Ground(p.Position.X + E, p.Position.Z) - h) / E, 1f, -(Ground(p.Position.X, p.Position.Z + E) - h) / E));
                    tilt = MathF.Max(tilt, MathF.Acos(Math.Clamp(Vector3.Dot(ground, p.Normal), -1f, 1f)));
                }
            output.WriteLine($"{wood.Seats.Count} seats, {idx.Count / 3} triangles; tilted {MathHelper.ToDegrees(tilt):F2} degrees off the ground where they go under it");
            Assert.True(tilt < MathHelper.ToRadians(0.2f));
        }

        /// <summary>The boughs grow out of wood: their roots are rooted in <see cref="SpruceCrownGeometry.StemRadius"/>, and the stem is that there.</summary>
        [Fact]
        public void ASprucesStemIsTheOneItsBoughsGrowOutOf()
        {
            foreach (ForestScatterRenderer.SpruceVariant variant in ForestScatterRenderer.CONIFER_VARIANTS)
            {
                (SpruceWhorlPlan plan, float trunk) = ForestScatterRenderer.PlanOf(Forest.Trees, variant);
                (List<VertexPositionNormalTexture> v, List<short> i, _) = ForestWood.SpruceStem(plan, trunk);
                Assert.Empty(MeshOpenness.OpenEdges(v, i));
                Assert.Equal(0, Folded(v, i.ConvertAll(x => (int)x)));
                Assert.True(v.Max(p => p.Position.Y) > SpruceCrownGeometry.LeaderFoot(plan), "the stem ends under the leader");
                foreach (VertexPositionNormalTexture p in v.Where(p => p.Position.Y >= plan.BaseY && p.Position.Y <= SpruceCrownGeometry.LeaderFoot(plan) && p.Position.X * p.Position.X + p.Position.Z * p.Position.Z > 1e-6f))
                    Assert.Equal(SpruceCrownGeometry.StemRadius(plan, p.Position.Y), new Vector2(p.Position.X, p.Position.Z).Length(), 3);

                //What is left out of it is inside the crown's dark core, at either detail: the core's faces at its wobbliest are further out
                (float from, float to) = ForestWood.Hidden(plan);
                Assert.True(to - from > 0.4f * (plan.Top - plan.BaseY), $"{to - from:F1} of a stem left out: the test looks at nothing");
                foreach (SpruceDetail detail in new[] { SpruceDetail.Near, SpruceDetail.Far })
                {
                    List<LathePoint> core = SpruceCrownGeometry.ShadeProfileFor(plan, detail);
                    for (float y = from; y <= to; y += 0.05f)
                    {
                        int k = core.FindIndex(p => p.Y <= y);
                        float radius = MathHelper.Lerp(core[k].Radius, core[k - 1].Radius, (y - core[k].Y) / (core[k - 1].Y - core[k].Y));
                        Assert.True(radius - plan.WobbleAmplitude * detail.Shade > ForestWood.SpruceRadius(plan, trunk, y), $"the stem shows through the crown's core at {y:F2}");
                    }
                }

                //One skin from the ground up: no step between the trunk and the crown's stem
                Assert.Equal(ForestWood.SpruceRadius(plan, trunk, plan.BaseY - 1e-4f), ForestWood.SpruceRadius(plan, trunk, plan.BaseY + 1e-4f), 2);
            }
        }

        [Fact]
        public void AStumpAndItsFaceAreShutAndWoundOutwards()
        {
            foreach (Vector2 shape in ForestScatterRenderer.STUMP_SHAPES)
                for (int seed = 0; seed < 20; seed++)
                {
                    var stump = ForestWood.Stump(Forest.Stumps.Radius * shape.X, Forest.Stumps.Height * shape.Y, seed);
                    Assert.Empty(MeshOpenness.OpenEdges(stump.Bark, stump.BarkIndices));
                    Assert.Empty(MeshOpenness.OpenEdges(stump.Face, stump.FaceIndices));
                    Assert.Equal(0, Folded(stump.Bark, stump.BarkIndices.ConvertAll(x => (int)x)));
                    Assert.Equal(0, Folded(stump.Face, stump.FaceIndices.ConvertAll(x => (int)x)));
                }
        }
    }
}
