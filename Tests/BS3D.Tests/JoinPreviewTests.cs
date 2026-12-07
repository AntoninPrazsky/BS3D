using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The aim's join preview (#1014): <see cref="BallsMap.CollectJoinedIfPlaced"/> names the balls a landing in a cell would
    /// be matched with. What is held is that it is the landing's own answer: on random maps with glass and every kind that
    /// hangs, the landing is played on a copy (the ball written, the glass coloured, the group walked, in the handler's
    /// order) and the two sets of cells must be the same, cell for cell, while the map asked is left as it was.
    /// </summary>
    public class JoinPreviewTests
    {
        private static readonly BallKind[] HANGING_KINDS =
        {
            BallKind.Rock, BallKind.Transparent, BallKind.Bomb, BallKind.Zap, BallKind.Acid, BallKind.Frozen,
            BallKind.Infectious, BallKind.Gravity, BallKind.Heavy
        };

        private const int COLOURS = 4;

        private static BallsMap RandomMap(Random random, double fill, double special, double glass)
        {
            BallsMap map = new(6, 6, 8);
            for (byte x = 0; x < 6; x++)
                for (byte z = 0; z < 6; z++)
                    for (byte level = 0; level < 8; level++)
                    {
                        if (random.NextDouble() >= fill) continue;

                        BallType type = (BallType)(1 + random.Next(COLOURS));
                        double roll = random.NextDouble();
                        BallKind kind = roll < glass ? BallKind.Transparent
                            : roll < glass + special ? HANGING_KINDS[random.Next(HANGING_KINDS.Length)]
                            : BallKind.Normal;
                        map.PutBallAt(x, z, level, type, kind);
                    }

            return map;
        }

        private static BallsMap Copy(BallsMap map)
        {
            StaticBall[,,] balls = map.GetStaticBallsArray();
            BallsMap copy = new(map.StageSizeX, map.StageSizeZ, map.Levels);
            for (byte x = 0; x < map.StageSizeX; x++)
                for (byte z = 0; z < map.StageSizeZ; z++)
                    for (byte level = 0; level < map.Levels; level++)
                        if (balls[x, z, level] is StaticBall ball) copy.PutBallAt(x, z, level, ball.Type, ball.Kind);

            return copy;
        }

        /// <summary>The landing as the handler plays it (<c>BallContactEventHandler.Land</c>): written, glass coloured, walked.</summary>
        private static HashSet<XZLevel> Landed(BallsMap map, XZLevel cell, BallType type, bool colourGlass = true)
        {
            BallsMap copy = Copy(map);
            copy.PutBallAt((byte)cell.X, (byte)cell.Z, (byte)cell.Level, type);
            if (colourGlass) copy.ColourTransparentGroup(cell, type, new List<XZLevel>());

            HashSet<XZLevel> group = new(copy.GetConnectedSameTypeCells(cell));
            Assert.True(group.Remove(cell), "the landed ball is not in its own group");
            return group;
        }

        private static IEnumerable<XZLevel> EmptyCellsTouchingABall(BallsMap map)
        {
            StaticBall[,,] balls = map.GetStaticBallsArray();
            XZLevel size = new(map.StageSizeX, map.StageSizeZ, map.Levels);
            for (int x = 0; x < map.StageSizeX; x++)
                for (int z = 0; z < map.StageSizeZ; z++)
                    for (int level = 0; level < map.Levels; level++)
                    {
                        if (balls[x, z, level] != null) continue;

                        XZLevel cell = new(x, z, level);
                        foreach (XZLevel neighbour in BallsMap.GetNeighboringCells(cell, size))
                            if (balls[neighbour.X, neighbour.Z, neighbour.Level] != null) { yield return cell; break; }
                    }
        }

        [Fact]
        public void The_preview_names_the_group_the_landing_matches()
        {
            Random random = new(1014);
            List<XZLevel> joined = new();
            int asked = 0, matches = 0, throughGlass = 0;

            for (int trial = 0; trial < 60; trial++)
            {
                BallsMap map = RandomMap(random, fill: 0.35 + 0.4 * random.NextDouble(), special: 0.1, glass: trial % 3 == 0 ? 0.3 : 0.08);
                int revision = map.Revision;

                foreach (XZLevel cell in EmptyCellsTouchingABall(map))
                    for (int c = 1; c <= COLOURS; c++)
                    {
                        BallType type = (BallType)c;
                        int count = map.CollectJoinedIfPlaced(cell, type, joined);
                        HashSet<XZLevel> landed = Landed(map, cell, type);

                        Assert.Equal(count, joined.Count);
                        Assert.True(landed.SetEquals(joined),
                            $"trial {trial}, a {type} at ({cell.X},{cell.Z},{cell.Level}): the preview names {joined.Count}, the landing matches {landed.Count}");
                        Assert.Equal(joined.Count, joined.Distinct().Count());

                        asked++;
                        if (count + 1 >= BallsConstraintsBuilder.MINIMUM_CLUSTER_SIZE) matches++;

                        //The check seen to fire: a landing that forgot to colour the glass answers otherwise here
                        if (!Landed(map, cell, type, colourGlass: false).SetEquals(joined)) throughGlass++;
                    }

                Assert.Equal(revision, map.Revision);
            }

            //Enough of every answer for the agreement to mean something: thousands of cells asked, matches among them, and
            //hundreds where the glass changes the group, which a walk that forgot the glass would get wrong
            Assert.True(asked > 5000, $"only {asked} cells asked");
            Assert.True(matches > 500, $"only {matches} matches");
            Assert.True(throughGlass > 100, $"the glass changed only {throughGlass} groups");
        }

        [Fact]
        public void Glass_met_only_through_a_ball_of_the_colour_stays_out()
        {
            //A row on one level: the cell, a red, a pane, a red. The landing colours no glass (none touches the cell), so the
            //group is the first red alone and the pane breaks the row
            BallsMap map = new(6, 3, 4);
            map.PutBallAt(1, 1, 2, BallType.Type1);
            map.PutBallAt(2, 1, 2, BallType.Type2, BallKind.Transparent);
            map.PutBallAt(3, 1, 2, BallType.Type1);
            XZLevel cell = new(0, 1, 2);

            List<XZLevel> joined = new();
            Assert.Equal(1, map.CollectJoinedIfPlaced(cell, BallType.Type1, joined));
            Assert.Equal(new XZLevel(1, 1, 2), joined[0]);
            Assert.True(Landed(map, cell, BallType.Type1).SetEquals(joined));

            //And the pane touching the cell is coloured and carries the walk on to the red beyond it
            map.RemoveBallAt(1, 1, 2);
            map.PutBallAt(1, 1, 2, BallType.Type3, BallKind.Transparent);
            Assert.Equal(3, map.CollectJoinedIfPlaced(cell, BallType.Type1, joined));
            Assert.True(Landed(map, cell, BallType.Type1).SetEquals(joined));
        }

        [Fact]
        public void Asking_again_allocates_nothing()
        {
            BallsMap map = RandomMap(new Random(7), fill: 0.6, special: 0.1, glass: 0.2);
            List<XZLevel> joined = new(256);
            XZLevel cell = EmptyCellsTouchingABall(map).First();

            //Every colour once first, so the stamp, the queue and the list have grown to what any of these walks needs
            for (int c = 1; c <= COLOURS; c++) map.CollectJoinedIfPlaced(cell, (BallType)c, joined);

            //Then this thread's allocation buffer emptied by a gen0 collection. ⚠ A background GC set off by the tests running
            //beside this one retires a thread's partly used buffer, and GetAllocatedBytesForCurrentThread counts its unused
            //remainder as allocated (#1136, GridRideTests): 7,048 bytes here on the windows runner, with nothing allocated
            GC.Collect(0, GCCollectionMode.Forced, blocking: true);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) map.CollectJoinedIfPlaced(cell, (BallType)(1 + i % COLOURS), joined);
            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        }
    }
}
