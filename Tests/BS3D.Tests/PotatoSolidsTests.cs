using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using Xunit;
using GroundGrid = Prazsky.Core.Render.PotatoBackdrop.GroundGrid;

namespace BS3D.Tests
{
    /// <summary>
    /// What of the Potato path's backdrop a ball meets (#1345, <see cref="PotatoBackdrop.SolidsOf"/>): the ground its grids
    /// draw, not the desktop's.
    /// </summary>
    public class PotatoSolidsTests
    {
        //GameplayScreen.KILL_PLANE_Y, which the tests cannot reference (SceneCollidersTests' copy)
        private const float KILL_PLANE_Y = -42f;
        private const float HOLE = ArenaIsland.TERRAIN_HOLE_RADIUS;

        //Every how many of a grid's triangles is asked, and how far the ground may stand off the drawn mesh: a float's
        //rounding over heights of a few hundred units
        private const int STRIDE = 3;
        private const float TOLERANCE = 2e-3f, INSIDE = 1e-3f;

        public static TheoryData<string> Terrains => new() { "savanna", "meadow", "mountain", "moon", "volcano", "desert", "aurora" };

        private static (SceneKind Scene, GroundGrid[] Grids) Of(string scene)
        {
            switch (scene)
            {
                case "savanna": return (SceneKind.Savanna, new[] { PotatoBackdrop.SavannaGround(PotatoBackdrop.PotatoSavannaConfig(), HOLE) });
                case "meadow": return (SceneKind.Meadow, new[] { PotatoBackdrop.MeadowGround(new MeadowSceneConfig(), HOLE) });
                case "mountain": return (SceneKind.Mountain, new[] { PotatoBackdrop.MountainGround(new MountainSceneConfig(), HOLE) });
                case "moon": return (SceneKind.Moon, new[] { PotatoBackdrop.MoonGround(new MoonSceneConfig().Terrain, HOLE) });
                case "volcano": return (SceneKind.Volcano, new[] { PotatoBackdrop.VolcanoGround(new VolcanoSceneConfig(), HOLE) });
                case "desert":
                {
                    (GroundGrid near, GroundGrid far) = PotatoBackdrop.DesertGround(new DesertSceneConfig(), HOLE);
                    return (SceneKind.Desert, new[] { near, far });
                }
                case "aurora":
                {
                    (GroundGrid near, GroundGrid far) = PotatoBackdrop.AuroraGround(new AuroraSceneConfig(), HOLE);
                    return (SceneKind.Aurora, new[] { near, far });
                }
                default: throw new ArgumentOutOfRangeException(nameof(scene));
            }
        }

        /// <summary>
        /// A ball's ground on the Potato path is the mesh <see cref="PotatoTerrainMesh"/> builds, read off the mesh itself: at
        /// the corners, the middles of the edges and the centroids of its triangles (a hair inside each), out to the ground's
        /// reach. Where a ring of far ground overlaps the near grid, the ground is never under either and is wherever it
        /// stands off one of them the other, drawn there: the higher of the two is the one seen from above (the desert's coarse
        /// dunes stand through the near grid at about one point in fifteen of the overlap). Seen to fail with the cells split along the other diagonal, with the grid
        /// half a cell off, with the field itself in place of the grid, and with the ring's hole ignored (the desert and the
        /// aurora).
        /// </summary>
        [Theory]
        [MemberData(nameof(Terrains))]
        public void TheGroundIsTheGridThatIsDrawn(string scene)
        {
            (SceneKind kind, GroundGrid[] grids) = Of(scene);
            SceneSolids solids = PotatoBackdrop.SolidsOf(kind, 0, null, HOLE, KILL_PLANE_Y);
            GroundGrid near = grids[0];

            int asked = 0, overlap = 0;
            float worst = 0f;
            for (int g = 0; g < grids.Length; g++)
            {
                GroundGrid grid = grids[g];
                (var vertices, int[] indices) = PotatoTerrainMesh.Build(grid.Cells, grid.Extent, grid.Hole, grid.Height);
                for (int t = 0; t + 2 < indices.Length; t += 3 * STRIDE)
                {
                    Vector3 a = vertices[indices[t]].Position, b = vertices[indices[t + 1]].Position, c = vertices[indices[t + 2]].Position;
                    Vector3 centroid = (a + b + c) / 3f;
                    foreach (Vector3 corner in new[] { a, b, c, (a + b) * 0.5f, (b + c) * 0.5f, centroid })
                    {
                        //A hair inside the triangle: on an edge the drawn surface is either neighbour's, and a ring's neighbour
                        //may be one its hole leaves out
                        Vector3 p = Vector3.Lerp(corner, centroid, INSIDE);
                        float radius = MathF.Sqrt(p.X * p.X + p.Z * p.Z);
                        if (radius < SceneColliders.CLEAR_RADIUS || radius > MathF.Min(solids.GroundReach, SceneColliders.FAR_RADIUS)) continue;

                        //Under the pond there is no bed (#1412, WaterTests)
                        if (kind == SceneKind.Meadow && MeadowPath.PondShore(p.X, p.Z, new MeadowSceneConfig()) < 0f) continue;

                        float off = solids.Ground(p.X, p.Z) - p.Y;
                        bool overNear = MathF.Abs(p.X) <= near.Extent && MathF.Abs(p.Z) <= near.Extent;
                        asked++;

                        if (grids.Length == 1 || (g > 0 && !overNear))
                        {
                            //One grid there: the ground is it
                            worst = MathF.Max(worst, MathF.Abs(off));
                            continue;
                        }

                        //Two grids there: the ground is never under either, and where it stands over this one, the other is drawn
                        //there and stands at it
                        overlap++;
                        Assert.True(off > -TOLERANCE, FormattableString.Invariant($"{scene}: the ground is {-off:0.000} under grid {g} at ({p.X:0.0}, {p.Z:0.0})"));
                        if (off < TOLERANCE) continue;
                        float? other = grids[1 - g].At(p.X, p.Z, honourHole: g == 0);
                        Assert.True(other is float y && MathF.Abs(y - (p.Y + off)) < TOLERANCE, FormattableString.Invariant(
                            $"{scene}: the ground stands {off:0.000} over grid {g} at ({p.X:0.0}, {p.Z:0.0}) and the other is not there"));
                    }
                }
            }

            Assert.True(asked > 1000, $"{scene}: only {asked} points asked");
            Assert.True(worst < TOLERANCE, FormattableString.Invariant($"{scene}: the ground stands {worst:0.000} off the grid that is drawn"));
            if (grids.Length > 1) Assert.True(overlap > 100, $"{scene}: only {overlap} points where the two grids overlap");
        }

        /// <summary>
        /// Every terrain scene's builder draws its ground through its <see cref="PotatoBackdrop.GroundGrid"/>, so the ground a ball
        /// is told is the one drawn: <see cref="TheGroundIsTheGridThatIsDrawn"/> reads a grid's mesh off the grid itself, and
        /// cannot see a builder that drew another. Seen to fail with one builder's mesh built by hand.
        /// </summary>
        [Theory]
        [InlineData("PotatoBackdrop.Savanna.cs")]
        [InlineData("PotatoBackdrop.Meadow.cs")]
        [InlineData("PotatoBackdrop.Mountain.cs")]
        [InlineData("PotatoBackdrop.Moon.cs")]
        [InlineData("PotatoBackdrop.Volcano.cs")]
        [InlineData("PotatoBackdrop.Desert.cs")]
        [InlineData("PotatoBackdrop.Aurora.cs")]
        public void EveryTerrainBuilderDrawsItsGroundThroughItsGrid(string file)
        {
            string code = Repository.Code(Repository.CoreSource(file));
            Assert.DoesNotContain("new PotatoTerrainMesh(", code);
            Assert.Contains(".Mesh(", code);
        }

        /// <summary>
        /// The scenes the Potato path draws nothing solid of answer nothing, and the ones it draws in the desktop's own shapes
        /// answer them: the sea, space and the dream none; the Grid, the big top and a city theirs.
        /// </summary>
        [Fact]
        public void WhatThePathDrawsIsWhatItAnswers()
        {
            foreach (SceneKind none in new[] { SceneKind.Sea, SceneKind.Space, SceneKind.Dream, SceneKind.Forest, SceneKind.Mars })
                Assert.Null(PotatoBackdrop.SolidsOf(none, 0, new CitySceneConfig(), HOLE, KILL_PLANE_Y));

            SceneSolids grid = PotatoBackdrop.SolidsOf(SceneKind.Grid, 0, null, HOLE, KILL_PLANE_Y);
            Assert.Equal(new GridSceneConfig().Terrain.HorizonHazeDistance, grid.GroundReach);
            Assert.True(grid.Boxes.Length > 0);

            Assert.NotNull(PotatoBackdrop.SolidsOf(SceneKind.Circus, 0, null, HOLE, KILL_PLANE_Y));
            Assert.Null(PotatoBackdrop.SolidsOf(SceneKind.City, 0, null, HOLE, KILL_PLANE_Y));

            //A city's blocks within the reach it draws, each over the kill plane
            SceneSolids city = PotatoBackdrop.SolidsOf(SceneKind.NeonCity, 0, new CitySceneConfig(), HOLE, KILL_PLANE_Y);
            Assert.True(city.Boxes.Length > 0);
            foreach (SolidBox box in city.Boxes)
            {
                Assert.True(MathF.Sqrt(box.Centre.X * box.Centre.X + box.Centre.Z * box.Centre.Z) <= PotatoBackdrop.CITY_REACH);
                Assert.True(box.Centre.Y + box.Size.Y * 0.5f > KILL_PLANE_Y);
            }
        }
    }
}
