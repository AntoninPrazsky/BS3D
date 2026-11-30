using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The count a level's length is read from (#1274, <see cref="BallsMap.CountSameTypeGroups"/>): the map's same-colour
    /// groups, by the rule a match itself walks (<see cref="BallsMap.GetConnectedSameTypeCells"/>).
    /// </summary>
    public class ColourGroupTests
    {
        private const BallType RED = BallType.Type1, GREEN = BallType.Type2;

        //A 2x2 column, levels 4 to 9, coloured by the function given
        private static BallsMap Column(System.Func<int, int, int, BallType> colour)
        {
            BallsMap map = new(4, 4, 10);

            for (byte level = 4; level < 10; level++)
                for (byte x = 1; x < 3; x++)
                    for (byte z = 1; z < 3; z++)
                        map.PutBallAt(x, z, level, colour(x, z, level));

            return map;
        }

        [Fact]
        public void AnEmptyMapHasNoGroupAndOneColourIsOne()
        {
            Assert.Equal(0, new BallsMap(4, 4, 10).CountSameTypeGroups());
            Assert.Equal(1, Column((x, z, level) => RED).CountSameTypeGroups());
        }

        [Fact]
        public void BandsOfTwoLevelsAreAGroupEach()
        {
            //red, green, red: the two reds do not touch, so they are two groups
            Assert.Equal(3, Column((x, z, level) => (level - 4) / 2 % 2 == 0 ? RED : GREEN).CountSameTypeGroups());
        }

        /// <summary>The same balls in the same cells: the colouring alone decides the count, which is the lever of #1274.</summary>
        [Fact]
        public void TheSameShapeRecolouredHasMoreGroups()
        {
            int oneBand = Column((x, z, level) => level < 7 ? RED : GREEN).CountSameTypeGroups();
            int everyLevel = Column((x, z, level) => level % 2 == 0 ? RED : GREEN).CountSameTypeGroups();

            Assert.Equal(2, oneBand);
            Assert.Equal(6, everyLevel);
        }

        /// <summary>A rock wears a colour and is no part of a group (#323): it joins none, and none is joined through it.</summary>
        [Fact]
        public void ABallThatCannotBeMatchedIsNoGroupAndJoinsNone()
        {
            BallsMap map = new(6, 3, 6);

            //A row of five on one level: red, red, a red rock, red, red
            for (byte x = 0; x < 5; x++) map.PutBallAt(x, 1, 5, RED, x == 2 ? BallKind.Rock : BallKind.Normal);

            Assert.Equal(2, map.CountSameTypeGroups());
        }

        /// <summary>The count is the number of distinct answers the match's own walk gives, on every shipped level.</summary>
        [Fact]
        public void TheCountAgreesWithTheMatchRuleOnEveryShippedLevel()
        {
            List<string> faults = new();

            foreach (string path in Shipped.LevelFiles())
            {
                BallsMap map = new(Level.Load(path).Map);
                StaticBall[,,] balls = map.GetStaticBallsArray();
                bool[,,] seen = new bool[map.StageSizeX, map.StageSizeZ, map.Levels];
                int walked = 0;

                for (int x = 0; x < map.StageSizeX; x++)
                    for (int z = 0; z < map.StageSizeZ; z++)
                        for (int level = 0; level < map.Levels; level++)
                        {
                            if (balls[x, z, level] == null || seen[x, z, level]) continue;

                            List<XZLevel> group = map.GetConnectedSameTypeCells(new XZLevel(x, z, level));
                            if (group.Count == 0) continue;          //a ball that cannot be matched

                            walked++;
                            foreach (XZLevel cell in group) seen[cell.X, cell.Z, cell.Level] = true;
                        }

                int counted = map.CountSameTypeGroups();
                if (counted != walked) faults.Add($"{System.IO.Path.GetFileName(path)}: counted {counted}, the match rule walks {walked}");
            }

            Assert.True(faults.Count == 0, string.Join(System.Environment.NewLine, faults));
        }
    }
}
