using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// What the savanna's plants drawn as foliage domes cast into the sun's map (#1435). Under the scene's sun, 17 degrees up and nearly
    /// straight ahead of a level's opening lens, the shadow of a smooth dome lies on the hillside as a flat slab with straight sides. So
    /// a treeline mass casts the clumps of its shrub (<see cref="ClumpCasterMesh"/>) on every tier and at every distance, and the scrub
    /// and the bushes theirs where they are drawn as domes. Held here, with no device: which buckets reach the map on either set of
    /// meshes, that a plant is in it once, as the clumps of the shrub it wears and never as its dome, that a plant outside the map costs
    /// it nothing, and that the clumps let the low sun through where the dome does not.
    /// </summary>
    public class SavannaTreelineShadowTests
    {
        private readonly ITestOutputHelper _output;

        public SavannaTreelineShadowTests(ITestOutputHelper output) => _output = output;

        private static readonly int[] LAYOUTS = { 0, 1, 2, 3, 4 };

        //The bearings a mass is looked through from (each is planted at a rolled turn), and the raster's cell in world units: a texel of the
        //coarsest map that is drawn (260 units over 2048)
        private const int BEARINGS = 8;
        private const float CELL = 0.127f;

        //The kinds that cast clumps on either set of meshes: a treeline mass always, the scrub and the bushes where they are domes
        private static readonly string[] CLUMPS_FINE = { "treeline" }, CLUMPS_COARSE = { "treeline", "scrub", "bush" };

        [Fact]
        public void EveryPlantCastsOnceOnEveryTierAndNeverAsItsDome()
        {
            foreach (int layout in LAYOUTS)
            {
                SavannaScatter scatter = SavannaStoneTests.Plant(layout, out _);
                Vector3[] Feet(IEnumerable<ScatterBucket> buckets) => buckets.SelectMany(b => b.Placed).Select(i => i.World.Translation)
                    .OrderBy(p => p.X).ThenBy(p => p.Z).ToArray();
                string KindOf(ScatterBucket b) => scatter.Bodies.TryGetValue(b.Mesh, out var body) ? body.Kind : null;
                ScatterBucket[] Domes(string kind) => scatter.Buckets.Where(b => KindOf(b) == kind).ToArray();
                Assert.Equal(new SavannaSceneConfig().Dressing.TreelineCount, Feet(Domes("treeline")).Length);

                foreach (bool fine in new[] { false, true })
                {
                    ScatterBucket[] casters = scatter.CastersFor(fine);

                    //Every plant once, at its own frame, as its clumps
                    foreach (string kind in CLUMPS_COARSE)
                    {
                        ScatterBucket[] clumps = scatter.ClumpCasts.Where(c => c.Kind == kind).Select(c => c.Bucket).ToArray();
                        if ((fine ? CLUMPS_FINE : CLUMPS_COARSE).Contains(kind))
                        {
                            Assert.All(clumps, c => Assert.Single(casters, b => ReferenceEquals(b, c)));
                            Assert.Equal(Feet(Domes(kind)), Feet(clumps));
                        }
                        else Assert.All(clumps, c => Assert.DoesNotContain(c, casters));
                    }

                    //No dome in the map, and no mass by the leaf it is drawn as near the lens
                    Assert.DoesNotContain(casters, b => b.Mesh is FoliageMesh);
                    ScatterSwap[] masses = Domes("treeline").Select(b => b.Swap).ToArray();
                    Assert.All(casters.Where(b => masses.Contains(b.Swap)), b => Assert.IsType<ClumpCasterMesh>(b.Mesh));

                    //And everything else on the plain that casts is there, in the tier's one mesh of it
                    ScatterBucket[] others = casters.Where(b => b.Mesh is not ClumpCasterMesh).ToArray();
                    Assert.Equal(scatter.Buckets.Where(b => b.CastsShadow && (b.FineMeshes ?? fine) == fine), others);
                    foreach (string kind in new[] { "mound", "log", "tuft" }) Assert.Contains(others, b => KindOf(b) == kind);
                    Assert.Contains(others, b => b.Mesh is RockMesh);

                    //On the fine meshes the scrub and the bushes throw their own leaf, every plant of them
                    if (fine)
                    {
                        Assert.Equal(Feet(Domes("scrub")), Feet(others.Where(b => b.Swap != null)));
                        Vector3[] bushes = Feet(Domes("bush"));
                        Assert.Equal(bushes, Feet(others.Where(b => b.Leaves > 0f && b.Swap == null && b.Placed.All(i => bushes.Contains(i.World.Translation)))));
                    }

                    //What carries a swap is drawn off it, so every one of those swaps is among the sun's pass's
                    Assert.Equal(casters.Where(b => b.Swap != null).Select(b => b.Swap).ToHashSet(), scatter.CasterSwapsFor(fine).ToHashSet());
                }

                //The camera never draws the clumps, nor does the Potato path, which takes the same list
                Assert.DoesNotContain(scatter.Buckets, b => b.Mesh is ClumpCasterMesh);
            }
        }

        [Fact]
        public void APlantCastsTheClumpsOfTheShrubItWears()
        {
            foreach (int layout in LAYOUTS)
            {
                SavannaScatter scatter = SavannaStoneTests.Plant(layout, out _);
                foreach (SavannaScatter.ShapedPlant plant in scatter.Shaped)
                {
                    ScatterBucket leaf = Assert.Single(scatter.Buckets, b => ReferenceEquals(b.Mesh, plant.Shrub.Leaves));
                    SavannaScatter.ClumpCast cast = Assert.Single(scatter.ClumpCasts, c => ReferenceEquals(c.Clumps, plant.Shrub.Clumps));
                    Assert.Same(plant.Dome, cast.Dome);
                    Assert.Same(leaf.Swap, cast.Bucket.Swap);
                    Assert.Equal(leaf.SwapShape, cast.Bucket.SwapShape);
                    Assert.Equal(leaf.Placed, cast.Bucket.Placed);
                }

                //Every caster is the mesh its clumps build, so what the last test measures is what is cast
                Assert.All(scatter.ClumpCasts, c =>
                {
                    var (_, indices, bounds) = ClumpCasterMesh.Build(c.Clumps, c.Seed, c.Mass);
                    Assert.Equal((indices.Count / 3, bounds), (c.Bucket.Mesh.PrimitiveCount, c.Bucket.Mesh.BoundingSphere));
                    Assert.True(c.Bucket.FineMeshes == true, "the swap hands a caster its shape's plants, which is the shrubs' side of it");
                });
            }
        }

        //The most triangles the clumps may put into one map on the coarse meshes, whose tiers are the weak machine's and the phone's:
        //a third of the whole plain's
        private const int MOST_CLUMP_TRIANGLES = 200_000;

        [Fact]
        public void APlantOutsideTheMapCostsItNothing()
        {
            //The opening lens turned round the arena, with the map laid as the renderer lays it for the scene (TryShadowFit's figures)
            var config = new SavannaSceneConfig();
            (float elevation, float azimuth) = SkyDome.SunOver(SceneKind.Savanna, SkyDome.SceneDefault(SceneKind.Savanna));
            Vector3 sun = SceneRenderer.DirectionFromElevationAzimuth(elevation, azimuth);
            int most = 0, whole = 0, fewestMasses = int.MaxValue, mostMasses = 0;
            foreach (int layout in LAYOUTS)
            {
                SavannaScatter scatter = SavannaStoneTests.Plant(layout, out _);
                whole = Math.Max(whole, scatter.ClumpCasts.Sum(c => c.Bucket.Placed.Count * c.Bucket.Mesh.PrimitiveCount));
                for (int turn = 0; turn < 8; turn++)
                {
                    Matrix round = Matrix.CreateRotationY(MathHelper.TwoPi * turn / 8);
                    (Vector3 centre, float low, float high) = SceneRenderer.ShadowBox(Vector3.Transform(new Vector3(0f, -7.3f, 30f), round),
                        Vector3.Transform(new Vector3(0f, -1.6f, 0f), round), config.Shadows.Extent, config.LevelY, config.HillHeight * 0.5f,
                        config.HillHeight + config.Dressing.BaobabHeight * 1.5f);
                    var map = new BoundingFrustum(SunShadowMap.FitWindow(2048, centre, sun, config.Shadows.Extent, low, high, wholeThrow: true).ViewProjection);
                    foreach (bool fine in new[] { false, true })
                    {
                        foreach (ScatterSwap swap in scatter.CasterSwapsFor(fine)) swap.SelectCasters(map);
                        foreach (ScatterBucket b in scatter.CastersFor(fine).Where(b => b.Swap != null))
                        {
                            //The caster's own sphere, and not the swap's: a plant any part of whose caster is in the map is drawn
                            ModelInstance[] drawn = b.Swap.Near[b.SwapShape].Take(b.Swap.For(b).Count).ToArray();
                            Assert.Equal(b.Swap.NearCount[b.SwapShape], drawn.Length);
                            foreach (ModelInstance plant in b.Placed.Where(p => map.Contains(Sphere(b.Mesh.BoundingSphere, p.World)) != ContainmentType.Disjoint))
                                Assert.Contains(plant, drawn);
                            Assert.All(drawn, p => Assert.Contains(p, b.Placed));
                            Assert.Equal(0, b.Swap.FarCount);
                        }
                        if (fine) continue;
                        most = Math.Max(most, scatter.ClumpCasts.Sum(c => c.Bucket.Swap.For(c.Bucket).Count * c.Bucket.Mesh.PrimitiveCount));
                        int masses = scatter.ClumpCasts.Where(c => c.Kind == "treeline").Sum(c => c.Bucket.Swap.For(c.Bucket).Count);
                        (fewestMasses, mostMasses) = (Math.Min(fewestMasses, masses), Math.Max(mostMasses, masses));
                    }
                }
            }
            _output.WriteLine($"{fewestMasses} to {mostMasses} masses in the map; at most {most} triangles of clumps on the coarse meshes, of {whole} on the plain");
            Assert.InRange(most, 1, MOST_CLUMP_TRIANGLES);
        }

        [Fact]
        public void NoClumpSticksOutOfTheDomeItCastsFor()
        {
            //One that does shades the dome's own lit face with claw marks. Asked of the very dome drawn, triangle by triangle, and not of
            //FoliageMesh.SurfaceAlong, which the caster is built by
            float farthest = 0f;
            foreach (int layout in LAYOUTS)
                foreach (SavannaScatter.ClumpCast cast in SavannaStoneTests.Plant(layout, out _).ClumpCasts)
                {
                    var dome = new List<VertexPositionNormalTexture>();
                    var faces = new List<short>();
                    float reach = FoliageMesh.Generate(dome, faces, cast.Mass.Radius, cast.Mass.HalfHeight, cast.Mass.Centre, cast.Mass.Seed, cast.Mass.Style);
                    Assert.Equal(new BoundingSphere(cast.Mass.Centre, reach), cast.Dome.BoundingSphere);
                    foreach (VertexPositionNormalTexture corner in ClumpCasterMesh.Build(cast.Clumps, cast.Seed, cast.Mass).Vertices)
                    {
                        Vector3 from = corner.Position - cast.Mass.Centre;
                        var ray = new Ray(cast.Mass.Centre, Vector3.Normalize(from));
                        float surface = float.MaxValue;
                        for (int f = 0; f < faces.Count; f += 3)
                            surface = MathF.Min(surface, Hit(ray, dome[faces[f]].Position, dome[faces[f + 1]].Position, dome[faces[f + 2]].Position));
                        Assert.True(surface < float.MaxValue, "the dome is shut round its middle");
                        farthest = MathF.Max(farthest, from.Length() / surface);
                    }
                }
            _output.WriteLine($"a clump's corner stands at most {farthest:0.000} of the way to its dome's surface");
            Assert.InRange(farthest, 0.9f, ClumpCasterMesh.INSIDE + 0.002f);
        }

        //Where a ray meets a triangle (Moller and Trumbore's test), let out by a rounding at its edges
        private static float Hit(Ray ray, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, p = Vector3.Cross(ray.Direction, ac);
            float det = Vector3.Dot(ab, p);
            if (MathF.Abs(det) < 1e-9f) return float.MaxValue;
            Vector3 s = ray.Position - a, q = Vector3.Cross(s, ab);
            float u = Vector3.Dot(s, p) / det, v = Vector3.Dot(ray.Direction, q) / det, t = Vector3.Dot(ac, q) / det;
            return u >= -1e-4f && v >= -1e-4f && u + v <= 1.0001f && t > 0f ? t : float.MaxValue;
        }

        private static BoundingSphere Sphere(BoundingSphere local, Matrix world) => new(Vector3.Transform(local.Center, world),
            local.Radius * MathF.Sqrt(world.M11 * world.M11 + world.M12 * world.M12 + world.M13 * world.M13));

        [Fact]
        public void TheSunsPassDrawsTheCastersAndTheCamerasPassTheBuckets()
        {
            //What the tests beside this one hold of the lists and the swaps is worth nothing if a pass takes the other's: text, since the
            //passes need a device
            string source = Repository.Code(Repository.CoreSource("SavannaBackdrop.cs"));
            string casters = Repository.Body(source, "public override void DrawShadowCasters(");
            Assert.Contains("ScatterBucket[] casters = _savannaScatter.CastersFor(fine);", casters);
            Assert.Contains("ScatterSwap[] swaps = _savannaScatter.CasterSwapsFor(fine);", casters);
            Assert.Contains("bool fine = Services.FineMeshes;", casters);
            Assert.Contains("_swapFrustum.Matrix = shadowViewProjection;", casters);
            Assert.Contains("for (int s = 0; s < swaps.Length; s++) swaps[s].SelectCasters(_swapFrustum);", casters);
            Assert.Contains("bucket.Swap != null ? bucket.Swap.For(bucket) : (bucket.Instances, bucket.Count)", casters);
            Assert.DoesNotContain(".Buckets", casters);
            Assert.DoesNotContain("SelectSwaps", casters);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, @"\.CastersFor\("));

            //And the camera's splits every swap of the plain by its own lens, the treeline's too, or the masses leave the screen
            Assert.Contains("if (fine) SelectSwaps(frame.Camera.View * frame.Camera.Projection, frame.Camera.Position);", source);
            string split = Repository.Body(source, "private void SelectSwaps(");
            Assert.Contains("ScatterSwap[] swaps = _savannaScatter.Swaps;", split);
            Assert.Contains("for (int s = 0; s < swaps.Length; s++) swaps[s].Select(_swapFrustum, lens, swaps[s].RadiusFor(Services.FarDetail));", split);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, @"\.SelectCasters\("));
        }

        [Fact]
        public void TheLowSunComesThroughTheClumpsAndNotThroughADome()
        {
            float elevation = MathHelper.ToRadians(SkyDome.SunOver(SceneKind.Savanna, SkyDome.SceneDefault(SceneKind.Savanna)).Elevation);
            foreach (string kind in CLUMPS_COARSE)
            {
                //Only a mass is sunk: the ground stands this high over its pivot
                float ground = kind == "treeline" ? SavannaScatter.TREELINE_SINK * new SavannaSceneConfig().Dressing.TreelineSize : 0f;
                float least = 1f, most = 0f, leastWide = float.MaxValue, leastTall = float.MaxValue, mostSphere = 0f;
                int fewest = int.MaxValue, dearest = 0;
                foreach (int layout in LAYOUTS)
                {
                    SavannaScatter scatter = SavannaStoneTests.Plant(layout, out _);
                    SavannaScatter.ClumpCast[] casts = scatter.ClumpCasts.Where(c => c.Kind == kind).ToArray();
                    Assert.Equal(6, casts.Length);      //three shapes to each of the kind's two domes
                    foreach (SavannaScatter.ClumpCast cast in casts)
                    {
                        string at = $"sceneseed={layout}, a {kind} (seed {cast.Seed})";
                        var (vertices, indices, _) = ClumpCasterMesh.Build(cast.Clumps, cast.Seed, cast.Mass);
                        Assert.True(vertices.Count <= short.MaxValue, $"{at}: {vertices.Count} vertices");
                        (fewest, dearest) = (Math.Min(fewest, indices.Count / 3), Math.Max(dearest, indices.Count / 3));
                        AssertWoundOutwards(vertices, indices);

                        //Nearly as wide and as high as the dome it casts for, so the shadow is that plant's, and inside the dome's sphere, by
                        //which the swap finds what is in the map
                        BoundingSphere dome = cast.Dome.BoundingSphere;
                        mostSphere = MathF.Max(mostSphere, vertices.Max(v => Vector3.Distance(v.Position, dome.Center)) / dome.Radius);
                        if (scatter.Shaped.FirstOrDefault(p => ReferenceEquals(p.Shrub?.Clumps, cast.Clumps)) is { Shrub: not null } plant)
                        {
                            MeadowShrubGeometry shrub = MeadowShrubMesh.Build(plant.Reach, plant.Top, plant.Seed, plant.Card, plant.Cover, plant.Form);
                            Assert.Equal(shrub.Clumps, plant.Shrub.Clumps);
                            leastWide = MathF.Min(leastWide, Reach(vertices) / Reach(shrub.LeafVertices));
                            leastTall = MathF.Min(leastTall, (Top(vertices) - ground) / (Top(shrub.LeafVertices) - ground));
                        }
                        else leastWide = leastTall = MathF.Min(leastWide, Reach(vertices) / dome.Radius);

                        for (int b = 0; b < BEARINGS; b++)
                        {
                            float lit = LitUnderTheTop(vertices, indices, MathHelper.TwoPi * b / BEARINGS, elevation, ground);
                            least = MathF.Min(least, lit);
                            most = MathF.Max(most, lit);
                        }
                    }
                }
                _output.WriteLine($"{kind}: light under the clumps' top {least:0.000} to {most:0.000} of the shadow; at least {leastWide:0.00} of the reach and "
                    + $"{leastTall:0.00} of the height, at most {mostSphere:0.00} of the dome's sphere; {fewest} to {dearest} triangles");
                Assert.InRange(fewest, 500, 4000);
                Assert.InRange(dearest, 500, 4000);
                //A scrub or a bush is a few big clumps close over each other, denser from some sides than a mass of many small ones
                Assert.True(least > (kind == "treeline" ? 0.15f : 0.08f), $"a {kind} casts a slab: {least:0.000} of its shadow is light");
                Assert.True(most < 0.6f, $"a {kind} casts a lace: {most:0.000} of its shadow is light");
                Assert.True(leastWide > (kind == "treeline" ? 0.8f : 0.6f) && leastTall > 0.7f, $"a {kind}'s clumps reach {leastWide:0.00} of its width and {leastTall:0.00} of its height");
                Assert.True(mostSphere < 1f, $"a {kind}'s clumps reach {mostSphere:0.00} of its dome's sphere");
            }

            //The masses' domes, the casters that were: the same question must come back with a slab
            float leastDome = 1f, mostDome = 0f;
            float r = new SavannaSceneConfig().Dressing.TreelineSize, half = r * 0.425f;
            for (int m = 0; m < 2; m++)
                for (int b = 0; b < BEARINGS; b++)
                {
                    var dome = new List<VertexPositionNormalTexture>();
                    var domeIndices = new List<short>();
                    FoliageMesh.Generate(dome, domeIndices, r, half, new Vector3(0f, half * 0.6f, 0f), 4600 + m, FoliageStyle.Scrub);
                    float lit = LitUnderTheTop(dome, domeIndices, MathHelper.TwoPi * b / BEARINGS, elevation, SavannaScatter.TREELINE_SINK * r);
                    leastDome = MathF.Min(leastDome, lit);
                    mostDome = MathF.Max(mostDome, lit);
                }
            _output.WriteLine($"under a dome's top {leastDome:0.000} to {mostDome:0.000}");
            Assert.True(mostDome < 0.05f, $"the measure finds {mostDome:0.000} of light under a dome, which lets none through but at its undercut rim");
        }

        private static float Reach(List<VertexPositionNormalTexture> list) =>
            list.Max(v => MathF.Sqrt(v.Position.X * v.Position.X + v.Position.Z * v.Position.Z));

        private static float Top(List<VertexPositionNormalTexture> list) => list.Max(v => v.Position.Y);

        /// <summary>
        /// The share of a mesh's shadow that is light: the mesh drawn along the sun's ray onto the upright plane through its axis, and of
        /// the cells between the ground and the highest dark one of their column, how many no triangle covers. 0 is a slab.
        /// </summary>
        private static float LitUnderTheTop(List<VertexPositionNormalTexture> vertices, List<short> indices, float bearing, float elevation, float ground)
        {
            float cos = MathF.Cos(bearing), sin = MathF.Sin(bearing), rise = MathF.Tan(elevation);
            Vector2[] plane = vertices.Select(v => new Vector2(v.Position.X * cos + v.Position.Z * sin,
                v.Position.Y - ground + (v.Position.X * -sin + v.Position.Z * cos) * rise) / CELL).ToArray();
            int left = (int)MathF.Floor(plane.Min(p => p.X)), width = (int)MathF.Ceiling(plane.Max(p => p.X)) - left + 1, height = (int)MathF.Ceiling(plane.Max(p => p.Y)) + 1;
            var dark = new bool[width, height];
            for (int t = 0; t < indices.Count; t += 3)
            {
                Vector2 a = plane[indices[t]], b = plane[indices[t + 1]], c = plane[indices[t + 2]];
                float area = Cross(b - a, c - a);
                if (area == 0f) continue;
                int x0 = (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X))), x1 = (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X)));
                int y0 = Math.Max(0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)))), y1 = (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)));
                for (int x = x0; x < x1; x++)
                    for (int y = y0; y < y1; y++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float u = Cross(b - a, p - a) / area, v = Cross(c - b, p - b) / area, w = Cross(a - c, p - c) / area;
                        if (u >= 0f && v >= 0f && w >= 0f) dark[x - left, y] = true;
                    }
            }
            int under = 0, lit = 0;
            for (int x = 0; x < width; x++)
            {
                int top = height - 1;
                while (top >= 0 && !dark[x, top]) top--;
                under += top + 1;
                for (int y = 0; y < top; y++) if (!dark[x, y]) lit++;
            }
            return lit / (float)under;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        /// <summary>Every triangle clockwise seen from outside its octahedron: its two edges' cross product points back at the middle.</summary>
        private static void AssertWoundOutwards(List<VertexPositionNormalTexture> vertices, List<short> indices)
        {
            for (int t = 0; t < indices.Count; t += 3)
            {
                int first = indices[t] / 6 * 6;
                Vector3 middle = Vector3.Zero;
                for (int k = 0; k < 6; k++) middle += vertices[first + k].Position / 6f;
                Vector3 a = vertices[indices[t]].Position, b = vertices[indices[t + 1]].Position, c = vertices[indices[t + 2]].Position;
                Assert.True(Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - middle) < 0f, $"triangle {t / 3} is wound the other way");
            }
        }
    }
}
