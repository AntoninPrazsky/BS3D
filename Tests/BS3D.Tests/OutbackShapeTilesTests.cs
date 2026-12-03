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
    /// The atlas the outback's formations are dressed from (#1227, <c>OutbackRockDiscs.LayTiles</c>): a tile a footprint. Two tiles that
    /// met would put one rock's gullies and light on another, and a tile over the edge would be a rock lit flat: neither fails anything.
    /// </summary>
    public class OutbackShapeTilesTests(ITestOutputHelper output)
    {
        [Fact]
        public void Every_formation_has_a_tile_of_its_own_inside_the_atlas()
        {
            var config = new OutbackSceneConfig();
            List<TerrainMirror.Footprint> rocks = TerrainMirror.OutbackFootprints(config, OutbackRockDiscs.SEARCH_RADIUS);
            Vector3[][] tiles = OutbackRockDiscs.LayTiles(rocks);
            Assert.Equal(rocks.Count, tiles.Sum(group => group.Length));

            //Painted cell by cell in the atlas' own texels, at the size Low and Medium bake: every figure is whole there too
            const int side = OutbackRockDiscs.ATLAS / 2;
            var taken = new bool[side, side];
            int covered = 0;
            foreach (Vector3 tile in tiles.SelectMany(group => group))
            {
                float x0 = (tile.X - tile.Z) * side, y0 = (tile.Y - tile.Z) * side, width = 2f * tile.Z * side;
                Assert.True(x0 == MathF.Round(x0) && y0 == MathF.Round(y0) && width == MathF.Round(width), $"a tile lies at {x0}, {y0}, {width} wide: not on whole texels");
                for (int x = (int)x0; x < x0 + width; x++)
                    for (int y = (int)y0; y < y0 + width; y++)
                    {
                        Assert.True(x >= 0 && y >= 0 && x < side && y < side, $"a tile reaches {x}, {y}, outside the atlas");
                        Assert.False(taken[x, y], $"two tiles meet at {x}, {y}");
                        taken[x, y] = true;
                        covered++;
                    }
            }

            string[] names = { "near monoliths", "near boulders", "far monoliths", "far boulders" };
            for (int k = 0; k < tiles.Length; k++)
                output.WriteLine($"{names[k]}: {tiles[k].Length} tiles of {2f * tiles[k][0].Z * OutbackRockDiscs.ATLAS} texels");
            output.WriteLine($"{100.0 * covered / (side * side):F0} % of the atlas; the longest formation is {rocks.Max(f => f.SemiLong) * 2f:F0} units across, the longest boulder "
                + $"{rocks.Where(f => f.Outcrop).Max(f => f.SemiLong) * 2f:F0}");
        }
    }
}
