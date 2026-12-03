using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// How deep a ball is buried (<see cref="AirDepthField"/>), which is what the shading of a cluster's inside rests on (#303):
    /// the field's one wave over the grid is the distance to the nearest ball that touches air, asked here of every ball by
    /// itself, over clusters of every density and both parities. Nothing tested it until #1251.
    /// </summary>
    public class AirDepthTests
    {
        [Fact]
        public void EveryBallIsAsDeepAsItsNearestNeighbourThatTouchesAir()
        {
            var field = new AirDepthField();
            var random = new Random(303);
            int[] seen = new int[AirDepthField.MAX_DEPTH + 1];

            for (int round = 0; round < 60; round++)
            {
                //One field over grids of every size, as a level after a level: the bigger one's leftovers must not be read
                XZLevel size = new(random.Next(3, 13), random.Next(3, 13), random.Next(3, 13));
                object[,,] balls = new object[size.X, size.Z, size.Level];
                double filled = round % 4 == 0 ? 1.0 : 0.95 + 0.05 * random.NextDouble();
                foreach (XZLevel cell in Cells(size))
                    if (random.NextDouble() < filled) balls[cell.X, cell.Z, cell.Level] = balls;

                field.Compute(balls, size);

                foreach (XZLevel cell in Cells(size))
                {
                    if (balls[cell.X, cell.Z, cell.Level] == null) continue;

                    int depth = Depth(balls, cell, size);
                    seen[depth]++;
                    Assert.True(field.DepthAt(cell.X, cell.Z, cell.Level) == depth,
                        $"round {round}, {size.X}x{size.Z}x{size.Level}: the ball at {cell.X},{cell.Z},{cell.Level} is {depth} deep, the field says {field.DepthAt(cell.X, cell.Z, cell.Level)}");
                }
            }

            foreach (int balls in seen) Assert.True(balls > 100, $"the clusters held only {string.Join(", ", seen)} balls at the four depths");
        }

        //Shell by shell out from the one ball, until one of them misses a neighbour
        private static int Depth(object[,,] balls, XZLevel ball, XZLevel size)
        {
            var reached = new HashSet<(int, int, int)> { (ball.X, ball.Z, ball.Level) };
            List<XZLevel> shell = [ball];

            for (int depth = 0; depth < AirDepthField.MAX_DEPTH; depth++)
            {
                List<XZLevel> next = [];
                foreach (XZLevel cell in shell)
                {
                    int neighbours = 0;
                    foreach (XZLevel beside in BallsMap.GetNeighboringCells(cell, size))
                    {
                        if (balls[beside.X, beside.Z, beside.Level] == null) continue;

                        neighbours++;
                        if (reached.Add((beside.X, beside.Z, beside.Level))) next.Add(beside);
                    }

                    if (neighbours < 12) return depth;
                }

                shell = next;
            }

            return AirDepthField.MAX_DEPTH;
        }

        private static IEnumerable<XZLevel> Cells(XZLevel size)
        {
            for (int level = 0; level < size.Level; level++)
                for (int z = 0; z < size.Z; z++)
                    for (int x = 0; x < size.X; x++)
                        yield return new XZLevel(x, z, level);
        }
    }
}
