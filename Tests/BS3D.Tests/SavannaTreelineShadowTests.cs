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
    /// What the savanna's treeline masses cast into the sun's map (#1435). Under the scene's sun, 17 degrees up and nearly straight ahead of
    /// a level's opening lens, the shadow of a mass's smooth dome runs down the hillside at the lens as a flat slab with nothing by it to
    /// read it off. So a mass casts the clumps of its shrub (<see cref="ClumpCasterMesh"/>), on every tier and at every distance. Held here,
    /// with no device: which buckets reach the map on either set of meshes, that a mass is in it once and as its clumps alone, and that the
    /// clumps let the low sun through where the dome does not.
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

        [Fact]
        public void AMassCastsItsClumpsOnceOnEveryTier()
        {
            foreach (int layout in LAYOUTS)
            {
                SavannaScatter scatter = SavannaStoneTests.Plant(layout, out _);
                Vector3[] masses = scatter.Swaps.Where(s => !s.CastsAsDrawn).SelectMany(s => s.Placed).Select(i => i.World.Translation)
                    .OrderBy(p => p.X).ThenBy(p => p.Z).ToArray();
                Assert.Equal(new SavannaSceneConfig().Dressing.TreelineCount, masses.Length);

                foreach (bool fine in new[] { false, true })
                {
                    ScatterBucket[] casters = scatter.CastersFor(fine);

                    //Every mass once, at its own frame, as its clumps, and by no mesh it is drawn as
                    Vector3[] cast = casters.Where(b => b.Mesh is ClumpCasterMesh).SelectMany(b => b.Placed).Select(i => i.World.Translation)
                        .OrderBy(p => p.X).ThenBy(p => p.Z).ToArray();
                    Assert.Equal(masses, cast);
                    Assert.DoesNotContain(casters, b => b.Swap is { CastsAsDrawn: false });
                    Assert.DoesNotContain(casters, b => scatter.Bodies.TryGetValue(b.Mesh, out var body) && body.Kind == "treeline");

                    //The clumps have no near and far side: a mass whose dome becomes its shrub throws the shadow it threw
                    Assert.All(casters.Where(b => b.Mesh is ClumpCasterMesh), b => { Assert.Null(b.Swap); Assert.Null(b.FineMeshes); });

                    //And everything else on the plain that casts is there, in the tier's one mesh of it
                    ScatterBucket[] others = casters.Where(b => b.Mesh is not ClumpCasterMesh).ToArray();
                    Assert.Equal(scatter.Buckets.Where(b => b.CastsShadow && (b.FineMeshes ?? fine) == fine), others);
                    foreach (string kind in new[] { "scrub", "mound", "log", "tuft" })
                        Assert.Contains(others, b => scatter.Bodies.TryGetValue(b.Mesh, out var body) && body.Kind == kind);
                    Assert.Equal(!fine, others.Any(b => scatter.Bodies.TryGetValue(b.Mesh, out var body) && body.Kind == "bush"));
                    Assert.Contains(others, b => b.Mesh is RockMesh);
                }

                //The camera never draws the clumps, nor does the Potato path, which takes the same list
                Assert.DoesNotContain(scatter.Buckets, b => b.Mesh is ClumpCasterMesh);
            }
        }

        [Fact]
        public void TheSunsPassDrawsTheCastersAndTheCamerasPassTheBuckets()
        {
            //What the two tests beside this one hold of the lists is worth nothing if the sun's pass takes the camera's: text, since the
            //pass needs a device
            string source = Repository.Code(Repository.CoreSource("SavannaBackdrop.cs"));
            string casters = Repository.Body(source, "public override void DrawShadowCasters(");
            Assert.Contains("ScatterBucket[] casters = _savannaScatter.CastersFor(fine);", casters);
            Assert.Contains("bool fine = Services.FineMeshes;", casters);
            Assert.DoesNotContain(".Buckets", casters);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, @"\.CastersFor\("));
        }

        [Fact]
        public void TheLowSunComesThroughAMassAndNotThroughItsDome()
        {
            float elevation = MathHelper.ToRadians(SkyDome.SunOver(SceneKind.Savanna, SkyDome.SceneDefault(SceneKind.Savanna)).Elevation);
            float ground = SavannaScatter.TREELINE_SINK * new SavannaSceneConfig().Dressing.TreelineSize;
            float least = 1f, most = 0f, leastDome = 1f, mostDome = 0f, leastWide = float.MaxValue, leastTall = float.MaxValue, mostSphere = 0f;
            int fewest = int.MaxValue, dearest = 0;
            foreach (int layout in LAYOUTS)
            {
                SavannaScatter scatter = SavannaStoneTests.Plant(layout, out _);
                SavannaScatter.ShapedPlant[] masses = scatter.Shaped.Where(p => p.Kind == "treeline").ToArray();
                Assert.Equal(2 * SavannaScatter.TREELINE_SHAPES, masses.Length);
                for (int m = 0; m < masses.Length; m++)
                {
                    SavannaScatter.ShapedPlant plant = masses[m];
                    string at = $"sceneseed={layout}, mass shape {m}";
                    var (vertices, indices, bounds) = ClumpCasterMesh.Build(plant.Shrub.Clumps, SavannaScatter.TREELINE_CASTER_SEED + m);
                    Assert.True(vertices.Count <= short.MaxValue, $"{at}: {vertices.Count} vertices");
                    Assert.InRange(indices.Count / 3, 1000, 4000);
                    (fewest, dearest) = (Math.Min(fewest, indices.Count / 3), Math.Max(dearest, indices.Count / 3));
                    AssertWoundOutwards(vertices, indices);

                    //The very mesh the planting casts
                    ScatterBucket[] casts = scatter.CastersFor(false).Where(b => b.Mesh is ClumpCasterMesh && b.Mesh.BoundingSphere == bounds).ToArray();
                    Assert.Equal(indices.Count / 3, Assert.Single(casts).Mesh.PrimitiveCount);

                    //As wide and as high as the shrub's leaf, so the shadow is as long as the shrub's, and inside the dome's sphere
                    MeadowShrubGeometry shrub = MeadowShrubMesh.Build(plant.Reach, plant.Top, plant.Seed, plant.Card, plant.Cover, plant.Form);
                    Assert.Equal(shrub.Clumps, plant.Shrub.Clumps);
                    leastWide = MathF.Min(leastWide, Reach(vertices) / Reach(shrub.LeafVertices));
                    leastTall = MathF.Min(leastTall, (Top(vertices) - ground) / (Top(shrub.LeafVertices) - ground));
                    mostSphere = MathF.Max(mostSphere, vertices.Max(v => Vector3.Distance(v.Position, plant.Dome.BoundingSphere.Center)) / plant.Dome.BoundingSphere.Radius);

                    for (int b = 0; b < BEARINGS; b++)
                    {
                        float lit = LitUnderTheTop(vertices, indices, MathHelper.TwoPi * b / BEARINGS, elevation, ground);
                        least = MathF.Min(least, lit);
                        most = MathF.Max(most, lit);
                    }
                }

                //The dome, the caster that was: the same question must come back with a slab
                for (int m = 0; m < 2; m++)
                    for (int b = 0; b < BEARINGS; b++)
                    {
                        var dome = new List<VertexPositionNormalTexture>();
                        var domeIndices = new List<short>();
                        float r = new SavannaSceneConfig().Dressing.TreelineSize, half = r * 0.425f;
                        FoliageMesh.Generate(dome, domeIndices, r, half, new Vector3(0f, half * 0.6f, 0f), 4600 + m, FoliageStyle.Scrub);
                        float lit = LitUnderTheTop(dome, domeIndices, MathHelper.TwoPi * b / BEARINGS, elevation, ground);
                        leastDome = MathF.Min(leastDome, lit);
                        mostDome = MathF.Max(mostDome, lit);
                    }
            }
            _output.WriteLine($"light under a mass's top: {least:0.000} to {most:0.000} of its shadow; under its dome's {leastDome:0.000} to {mostDome:0.000}; "
                + $"at least {leastWide:0.00} of the leaf's reach and {leastTall:0.00} of its height, at most {mostSphere:0.00} of the dome's sphere; {fewest} to {dearest} triangles");
            Assert.True(mostDome < 0.05f, $"the measure finds {mostDome:0.000} of light under a dome, which lets none through but at its undercut rim");
            Assert.True(least > 0.15f, $"a mass casts a slab: {least:0.000} of its shadow is light");
            Assert.True(most < 0.6f, $"a mass casts a lace: {most:0.000} of its shadow is light");
            Assert.True(leastWide > 0.85f && leastTall > 0.7f, $"a mass's clumps reach {leastWide:0.00} of its leaf's width and {leastTall:0.00} of its height");
            Assert.True(mostSphere < 1f, $"a mass's clumps reach {mostSphere:0.00} of its dome's sphere");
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
