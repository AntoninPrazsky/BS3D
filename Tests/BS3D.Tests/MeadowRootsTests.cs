using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The meadow trees' roots over sloping ground (#1416): no root ends in the air and no part of a trunk's foot does. Seen
    /// first on the willows by the pond, whose front roots stuck out over the falling bank like fingers. The trees are the
    /// planting's own (<see cref="MeadowScatter.PlantOldTrees"/>, the constructor's) on several scene seeds, their roots
    /// <see cref="MeadowTreeRoots"/>'s, and the ground what a lens sees there (<see cref="MeadowScatter.Underfoot"/>: the
    /// cut field where the pond's and brook's patch draws it, the camera grid's planes elsewhere).
    /// </summary>
    public class MeadowRootsTests(ITestOutputHelper output)
    {
        private const int SEEDS = 24;

        //What of a root may show over the ground before it reads as in the air, world units: a hand's breadth, under the
        //field's own grass
        private const float TOLERANCE = 0.05f;


        private static readonly MeadowSceneConfig Config = new();

        private static float Drawn(float x, float z) => TerrainMirror.OnGrid((px, pz) => TerrainMirror.MeadowGround(px, pz, Config),
            MeadowBackdrop.MEADOW_GRID_N, MeadowBackdrop.MEADOW_EXTENT, x, z);

        private static readonly MeadowTreeGeometry[] Meshes = Array.ConvertAll(MeadowScatter.OLD_TREES, t => MeadowTreeMesh.Build(t.Kind, t.Seed));

        private static IEnumerable<(int Seed, int Index, MeadowTreeGeometry Tree, Matrix World)> Trees()
        {
            var shapes = Array.ConvertAll(Meshes, m => (m.CrownReach, m.BaseRadius));
            for (int offset = 0; offset < SEEDS; offset++)
            {
                int seed = MeadowScatter.DEFAULT_SEED + offset;
                List<MeadowScatter.OldTree> trees = MeadowScatter.PlantOldTrees(Config, seed, new Random(seed), shapes, null,
                    new List<(float, float, float)>());
                for (int i = 0; i < trees.Count; i++) yield return (seed, i, Meshes[trees[i].Mesh], trees[i].Planted.World);
            }
        }

        /// <summary>How far in the air (world units, positive) the worst root of a tree stands, when its roots are laid over
        /// <paramref name="laid"/>: the ring its tip ends in, and its underside from half its way out to the tip. Nearer the
        /// trunk a root is still coming down out of the bark.</summary>
        private static (float Tip, float Underside) Air(MeadowTreeGeometry tree, Matrix world, Func<float, float, float> laid, bool fine)
        {
            Func<float, float, float> under = MeadowScatter.RootGround(Config, Drawn, world);
            float scale = world.Right.Length();
            MeadowTreeRoots.Geometry roots = MeadowTreeRoots.Build(tree.RootRuns, tree.Trunk, laid);
            float tip = float.MinValue, underside = float.MinValue;

            var lines = fine ? roots.Fine : roots.Coarse;
            for (int i = 0; i < lines.Count; i++)
            {
                (Vector3[] points, float[] radii) = lines[i];
                Vector3 half = Vector3.Lerp(tree.RootRuns[i].From, tree.RootRuns[i].To, 0.5f);
                float halfOut = new Vector2(half.X, half.Z).Length();
                Vector3 end = points[^1];
                float radius = radii[^1];

                //The end ring's own vertices: every one of them over the ground it is over is what shows
                foreach (VertexPositionNormalTexture v in fine ? roots.FineVertices : roots.Vertices)
                    if (Vector3.Distance(v.Position, end) <= radius * 1.001f)
                        tip = MathF.Max(tip, (v.Position.Y - under(v.Position.X, v.Position.Z)) * scale);

                for (int k = 0; k + 1 < points.Length; k++)
                    for (int s = 0; s <= 8; s++)
                    {
                        float t = s / 8f;
                        Vector3 p = Vector3.Lerp(points[k], points[k + 1], t);
                        if (new Vector2(p.X, p.Z).Length() < halfOut - 1e-3f) continue;
                        float r = MathHelper.Lerp(radii[k], radii[k + 1], t);
                        underside = MathF.Max(underside, (p.Y - r - under(p.X, p.Z)) * scale);
                    }
            }
            return (tip, underside);
        }

        [Fact]
        public void NoRootEndsInTheAir()
        {
            float worstTip = float.MinValue, worstUnder = float.MinValue, worstOldTip = float.MinValue;
            int trees = 0, oldInTheAir = 0;
            var failures = new List<string>();

            foreach ((int seed, int index, MeadowTreeGeometry tree, Matrix world) in Trees())
            {
                trees++;
                Func<float, float, float> under = MeadowScatter.RootGround(Config, Drawn, world);
                bool old = false;
                foreach (bool fine in new[] { false, true })
                {
                    (float tip, float underside) = Air(tree, world, under, fine);
                    worstTip = MathF.Max(worstTip, tip);
                    worstUnder = MathF.Max(worstUnder, underside);
                    if (tip > TOLERANCE || underside > TOLERANCE)
                        failures.Add($"seed {seed} tree {index} {(fine ? "fine" : "coarse")}: tip {tip:F2}, underside {underside:F2}");

                    //The same trees with the roots as rolled, over no ground: the old rule, which the check must see failing
                    (float oldTip, float oldUnder) = Air(tree, world, null, fine);
                    worstOldTip = MathF.Max(worstOldTip, oldTip);
                    old |= oldTip > TOLERANCE || oldUnder > TOLERANCE;
                }
                if (old) oldInTheAir++;
            }

            output.WriteLine($"{trees} trees over {SEEDS} seeds: laid, the worst tip {worstTip:F3} and underside {worstUnder:F3} over the ground; "
                + $"as rolled, {oldInTheAir} trees with a root in the air, the worst tip {worstOldTip:F2} over it");
            Assert.True(failures.Count == 0, $"{failures.Count} roots in the air, the first: {(failures.Count > 0 ? failures[0] : "")}");
            Assert.True(oldInTheAir > trees / 2 && worstOldTip > 0.4f,
                $"the check found only {oldInTheAir} of {trees} trees with a root in the air on the old straight roots ({worstOldTip:F2} at most) - it is not seeing them");
        }

        /// <summary>
        /// The trunk's foot, the flat end the stem starts with and the skirt that carries it down where the ground falls under it,
        /// is wholly under the ground.
        /// </summary>
        [Fact]
        public void NoTrunkFootStandsInTheAir()
        {
            float worst = float.MinValue;
            int carried = 0;
            foreach ((int seed, int index, MeadowTreeGeometry tree, Matrix world) in Trees())
            {
                Func<float, float, float> under = MeadowScatter.RootGround(Config, Drawn, world);
                float scale = world.Right.Length();
                MeadowTreeRoots.Geometry roots = MeadowTreeRoots.Build(tree.RootRuns, tree.Trunk, under);
                float foot = MeadowTreeMesh.STEM_FOOT_Y, girth = tree.Trunk * MeadowTreeMesh.STEM_FOOT_GIRTH;
                if (roots.FootDepth > 0f) carried++;

                //The lowest ring there is: the stem's own, or the skirt's under it
                float bottom = foot - roots.FootDepth;
                for (int s = 0; s < 72; s++)
                {
                    float a = MathHelper.TwoPi * s / 72f;
                    float air = (bottom - under(MathF.Cos(a) * girth, MathF.Sin(a) * girth)) * scale;
                    worst = MathF.Max(worst, air);
                    Assert.True(air <= TOLERANCE, $"seed {seed} tree {index}: the trunk's foot stands {air:F2} over the ground");
                }

                if (roots.FootDepth <= 0f) continue;
                float deepest = float.MaxValue;
                foreach (VertexPositionNormalTexture v in roots.Vertices) deepest = MathF.Min(deepest, v.Position.Y);
                Assert.True(deepest <= bottom + 1e-4f, $"seed {seed} tree {index}: the foot's skirt stops at {deepest:F2}, over {bottom:F2}");
            }

            output.WriteLine($"the worst foot {worst:F3} over the ground; {carried} trunks' feet carried down");
            Assert.True(carried > 0, "no trunk on any seed needed its foot carried down - the check saw nothing");
        }

        /// <summary>The roots as built are shut: every ring closed by a disc from its own vertices (a mesh of their own, so
        /// nothing hides an open end but the trunk and the ground).</summary>
        [Fact]
        public void TheRootsAreClosed()
        {
            foreach ((int seed, int index, MeadowTreeGeometry tree, Matrix world) in Trees())
            {
                if (seed != MeadowScatter.DEFAULT_SEED) break;
                MeadowTreeRoots.Geometry roots = MeadowTreeRoots.Build(tree.RootRuns, tree.Trunk, MeadowScatter.RootGround(Config, Drawn, world));
                Assert.Empty(MeshOpenness.OpenEdges(roots.Vertices, roots.Indices));
                Assert.Empty(MeshOpenness.OpenEdges(roots.FineVertices, roots.FineIndices));
                Assert.NotEmpty(roots.Indices);
            }
        }
    }
}
