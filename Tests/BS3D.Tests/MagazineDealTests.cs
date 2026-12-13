using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Which colours the magazine may load (#1268, <see cref="MagazineDeal"/>): the colours hanging, and on a field whose
    /// gun is held to a band the ones hanging inside it, with a band that holds nothing restricting nothing. And the
    /// reach the Game asks it with (<see cref="AimReachability.HighestReachableLevel"/>), which has to agree with the
    /// check the tall level's feed stops on.
    /// </summary>
    public class MagazineDealTests
    {
        private const BallType RED = BallType.Type1, GREEN = BallType.Type2, BLUE = BallType.Type3;

        //A column of three bands: red at the bottom (levels 4 and 5), green over it (6 and 7), blue on top (8 and 9)
        private static BallsMap Column()
        {
            BallsMap map = new(4, 4, 10);

            for (byte level = 4; level < 10; level++)
                for (byte x = 1; x < 3; x++)
                    for (byte z = 1; z < 3; z++)
                        map.PutBallAt(x, z, level, level < 6 ? RED : level < 8 ? GREEN : BLUE);

            return map;
        }

        private static void Census(BallsMap map, out int[] counts, out int[] lowest)
        {
            counts = new int[BallTypes.Count];
            lowest = new int[BallTypes.Count];
            MagazineDeal.Census(map, counts, lowest);
        }

        [Fact]
        public void TheCensusCountsEachColourAndNotesWhereItHangsLowest()
        {
            Census(Column(), out int[] counts, out int[] lowest);

            Assert.Equal(8, counts[(int)RED - 1]);
            Assert.Equal(8, counts[(int)GREEN - 1]);
            Assert.Equal(8, counts[(int)BLUE - 1]);
            Assert.Equal(4, lowest[(int)RED - 1]);
            Assert.Equal(6, lowest[(int)GREEN - 1]);
            Assert.Equal(8, lowest[(int)BLUE - 1]);

            //A colour that hangs nowhere: no count, and a level no reach contains
            Assert.Equal(0, counts[(int)BallType.Type4 - 1]);
            Assert.False(MagazineDeal.MayLoad(counts, lowest, MagazineDeal.WHOLE_FIELD, BallType.Type4));
        }

        /// <summary>A rock wears a colour and cannot be matched (#323): it keeps no colour in the queue, in reach or out.</summary>
        [Fact]
        public void ABallThatCannotBeMatchedIsNotCounted()
        {
            BallsMap map = Column();
            map.PutBallAt(0, 0, 3, BallType.Type5, BallKind.Rock);

            Census(map, out int[] counts, out int[] lowest);

            Assert.Equal(0, counts[(int)BallType.Type5 - 1]);
            Assert.False(MagazineDeal.MayLoad(counts, lowest, reachTop: 5, BallType.Type5));
        }

        [Fact]
        public void AFieldInReachWholeMayLoadEveryHangingColour()
        {
            Census(Column(), out int[] counts, out int[] lowest);

            Assert.True(MagazineDeal.MayLoad(counts, lowest, MagazineDeal.WHOLE_FIELD, RED));
            Assert.True(MagazineDeal.MayLoad(counts, lowest, MagazineDeal.WHOLE_FIELD, GREEN));
            Assert.True(MagazineDeal.MayLoad(counts, lowest, MagazineDeal.WHOLE_FIELD, BLUE));
        }

        [Fact]
        public void ABandMayLoadOnlyTheColoursHangingInIt()
        {
            Census(Column(), out int[] counts, out int[] lowest);

            //The band reaches the green's lower level: red and green hang in it, blue hangs overhead
            Assert.True(MagazineDeal.MayLoad(counts, lowest, reachTop: 6, RED));
            Assert.True(MagazineDeal.MayLoad(counts, lowest, reachTop: 6, GREEN));
            Assert.False(MagazineDeal.MayLoad(counts, lowest, reachTop: 6, BLUE));

            Random random = new(1);

            for (int i = 0; i < 200; i++)
            {
                Assert.True(MagazineDeal.TryDraw(counts, lowest, reachTop: 6, random, out BallType type));
                Assert.NotEqual(BLUE, type);
            }
        }

        /// <summary>
        /// The landing that eats the last of a band, before the feed has brought the next: nothing hangs in reach, so
        /// the rule restricts nothing and the gun is never left with nothing to deal.
        /// </summary>
        [Fact]
        public void ABandThatHoldsNothingRestrictsNothing()
        {
            Census(Column(), out int[] counts, out int[] lowest);

            Assert.False(MagazineDeal.AnyInReach(counts, lowest, reachTop: 3));
            Assert.True(MagazineDeal.MayLoad(counts, lowest, reachTop: 3, BLUE));

            bool blue = false;
            Random random = new(1);

            for (int i = 0; i < 200; i++)
            {
                Assert.True(MagazineDeal.TryDraw(counts, lowest, reachTop: 3, random, out BallType type));
                blue |= type == BLUE;
            }

            Assert.True(blue);
        }

        /// <summary>
        /// The draw is even among what may be loaded and takes one number off the generator: a level framed whole deals
        /// from its seed what the Game's own loop dealt before the rule (one <c>Next</c> over the hanging colours, in
        /// colour order).
        /// </summary>
        [Fact]
        public void TheDrawTakesOneNumberAndPicksInColourOrder()
        {
            Census(Column(), out int[] counts, out int[] lowest);

            Random drawn = new(7), expected = new(7);

            for (int i = 0; i < 50; i++)
            {
                Assert.True(MagazineDeal.TryDraw(counts, lowest, MagazineDeal.WHOLE_FIELD, drawn, out BallType type));
                Assert.Equal((BallType)(expected.Next(3) + 1), type);
            }

            //And in a band of two colours, one number over the two
            for (int i = 0; i < 50; i++)
            {
                Assert.True(MagazineDeal.TryDraw(counts, lowest, reachTop: 7, drawn, out BallType type));
                Assert.Equal((BallType)(expected.Next(2) + 1), type);
            }
        }

        [Fact]
        public void AnEmptyFieldDrawsNothingAndTakesNoNumber()
        {
            Census(new BallsMap(4, 4, 10), out int[] counts, out int[] lowest);

            Random drawn = new(7), untouched = new(7);

            Assert.False(MagazineDeal.TryDraw(counts, lowest, MagazineDeal.WHOLE_FIELD, drawn, out _));
            Assert.Equal(untouched.Next(), drawn.Next());
        }

        //The Game's empty-field fallback, the default four: red, green, blue and white
        private static readonly BallType[] DEFAULT_FOUR = { BallType.Type1, BallType.Type2, BallType.Type3, BallType.Type4 };

        //A level whose palette holds none of the default four: cyan, orange and navy
        private static readonly BallType[] PALETTE = { BallType.Type5, BallType.Type9, BallType.Type12 };

        private static int[] StartingCensus(params BallType[] palette)
        {
            BallsMap map = new(4, 4, 6);
            for (byte i = 0; i < palette.Length; i++) map.PutBallAt(i, 0, 5, palette[i]);

            Census(map, out int[] counts, out _);
            return counts;
        }

        /// <summary>
        /// The spare volley fires what the magazine deals after the clear (#1351): on an emptied field every colour dealt
        /// is one the level started with, all of them come up, and none of the default four does.
        /// </summary>
        [Fact]
        public void AnEmptiedFieldDealsOnlyTheLevelsStartingColours()
        {
            int[] starting = StartingCensus(PALETTE);
            Census(new BallsMap(4, 4, 6), out int[] counts, out int[] lowest);

            Random random = new(1351);
            int[] seen = new int[BallTypes.Count];

            for (int i = 0; i < 600; i++)
            {
                BallType type = MagazineDeal.Draw(counts, lowest, MagazineDeal.WHOLE_FIELD, starting, DEFAULT_FOUR, random);
                Assert.Contains(type, PALETTE);
                seen[(int)type - 1]++;
            }

            //Evenly among the three: each near 200 of 600
            foreach (BallType type in PALETTE) Assert.InRange(seen[(int)type - 1], 150, 250);
        }

        /// <summary>While anything hangs the deal is <see cref="MagazineDeal.TryDraw"/>'s, number for number (#582).</summary>
        [Fact]
        public void WhileAnythingHangsTheDealIsTheHangingDrawNumberForNumber()
        {
            int[] starting = StartingCensus(PALETTE);
            Census(Column(), out int[] counts, out int[] lowest);

            Random drawn = new(7), expected = new(7);

            for (int i = 0; i < 100; i++)
            {
                int reachTop = i < 50 ? MagazineDeal.WHOLE_FIELD : 7;
                Assert.True(MagazineDeal.TryDraw(counts, lowest, reachTop, expected, out BallType hanging));
                Assert.Equal(hanging, MagazineDeal.Draw(counts, lowest, reachTop, starting, DEFAULT_FOUR, drawn));
            }

            Assert.Equal(expected.Next(), drawn.Next());
        }

        /// <summary>
        /// On an emptied field each deal takes one number, picking in colour order among the starting colours; a level that
        /// started with no matchable ball takes one number over the fallback.
        /// </summary>
        [Fact]
        public void AnEmptiedFieldsDealTakesOneNumber()
        {
            Census(new BallsMap(4, 4, 6), out int[] counts, out int[] lowest);
            int[] starting = StartingCensus(PALETTE);
            int[] nothing = new int[BallTypes.Count];

            Random drawn = new(11), expected = new(11);

            for (int i = 0; i < 50; i++)
            {
                Assert.Equal(PALETTE[expected.Next(PALETTE.Length)],
                    MagazineDeal.Draw(counts, lowest, MagazineDeal.WHOLE_FIELD, starting, DEFAULT_FOUR, drawn));
                Assert.Equal(DEFAULT_FOUR[expected.Next(DEFAULT_FOUR.Length)],
                    MagazineDeal.Draw(counts, lowest, MagazineDeal.WHOLE_FIELD, nothing, DEFAULT_FOUR, drawn));
            }
        }

        /// <summary>
        /// The Game deals through <see cref="MagazineDeal.Draw"/> with the census it took when it built the level, and
        /// takes that census after the level's balls are all in the map and before the first deal.
        /// </summary>
        [Fact]
        public void TheGameDealsFromTheCensusTakenWhenTheLevelWasBuilt()
        {
            string rules = Repository.Code("Game", "Screens", "GameplayScreen.Rules.cs");
            Assert.Matches(@"private BallType RandomBallType\(\) =>\s*MagazineDeal\.Draw\(_ballsOfType, _lowestLevelOfType, DealReachTop\(\), _startingBallsOfType, DEFAULT_BALL_TYPES, _random\);", rules);

            string session = Repository.Code("Game", "Screens", "GameplayScreen.Session.cs");
            int crates = session.IndexOf("InstallCrates(crateSpecs);", StringComparison.Ordinal);
            int census = session.IndexOf("RecountBallTypes();", crates, StringComparison.Ordinal);
            int kept = session.IndexOf("_ballsOfType.CopyTo(_startingBallsOfType, 0);", StringComparison.Ordinal);
            int refill = session.IndexOf("_magazine.Refill(", StringComparison.Ordinal);

            Assert.True(crates >= 0 && census > crates, "the census is taken once the crates are in the map");
            Assert.True(kept > census, "the palette is kept from that census");
            Assert.True(refill > kept, "and before the level's first deal");
        }

        /// <summary>
        /// The reach the deal is asked with is the feed's own check asked upwards: <see cref="AimReachability.Check"/>
        /// passes with the level it returns as its top and fails with one more, at every hang a descent can leave.
        /// </summary>
        [Fact]
        public void TheHighestReachableLevelIsWhereTheCheckStopsPassing()
        {
            BallsMap map = new(9, 9, 34);
            map.Center();

            const float ORBIT = 14f, TRUNNIONS = 1.2f, CLAMP = 0.6f, HORIZONTAL = 4f;
            bool banded = false;

            for (float hang = 12f; hang > -6f; hang -= 0.6f)
            {
                Vector3 offset = new(0f, hang, 0f);
                int top = AimReachability.HighestReachableLevel(map, ORBIT, TRUNNIONS, CLAMP, offset, HORIZONTAL);

                if (top >= 0)
                    Assert.True(AimReachability.Check(map, ORBIT, TRUNNIONS, CLAMP, top, offset, HORIZONTAL).Pass);

                if (top < map.Levels - 1)
                    Assert.False(AimReachability.Check(map, ORBIT, TRUNNIONS, CLAMP, top + 1, offset, HORIZONTAL).Pass);

                banded |= top >= 0 && top < map.Levels - 1;
            }

            //Seen to cut the field somewhere in its middle: a sweep that only ever answered "all" or "none" proves nothing
            Assert.True(banded);
        }

        /// <summary>Every step the glass comes down brings the reach no lower: the band only ever takes in more of the column.</summary>
        [Fact]
        public void ADescentNeverTakesReachAway()
        {
            BallsMap map = new(9, 9, 34);
            map.Center();

            int last = -1;

            for (float hang = 12f; hang > -6f; hang -= 0.6f)
            {
                int top = AimReachability.HighestReachableLevel(map, 14f, 1.2f, 0.6f, new Vector3(0f, hang, 0f), 4f);

                Assert.True(top >= last);
                last = top;
            }
        }
    }
}
