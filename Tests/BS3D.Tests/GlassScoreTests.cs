using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using Prazsky.BS3D.Scoring;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;
using XVector3 = Microsoft.Xna.Framework.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// #1302, the owner's decision of 2026-12-06: glass a shot colours, when it leaves with the group the shot completed, is
    /// paid at the falling rate (<see cref="ScoreKeeper.GlassBallPoints"/>), so a shot through glass never pays less than the
    /// shot beside it. The rule in the keeper, and the count the contact handler gives it, fired through the real simulation
    /// at the glass of a shipped level.
    /// </summary>
    public class GlassScoreTests(ITestOutputHelper output)
    {
        /// <summary>
        /// The case that raised it: a padlock's body of eight with a keyhole of two glass. Through the keyhole the group is
        /// eleven with two of glass; beside it the group is nine and the two of glass fall. They pay the same now, where the
        /// shot through the glass paid 110 against 130.
        /// </summary>
        [Fact]
        public void AShotThroughGlassPaysAsMuchAsTheShotBesideIt()
        {
            ScoreKeeper through = new();
            ScoreKeeper beside = new();

            ScoreAward throughGlass = through.Landed(matched: 11, orphaned: 0, destroyed: 0, glass: 2);
            ScoreAward besideIt = beside.Landed(matched: 9, orphaned: 2);

            Assert.Equal(9 * ScoreKeeper.MatchedBallPoints + 2 * ScoreKeeper.GlassBallPoints, throughGlass.Points);
            Assert.Equal(besideIt.Points, throughGlass.Points);

            //The tallies: the glass is not counted as matched, and it is among the balls paid at the falling rate
            Assert.Equal((9, 2, 0), (through.MatchedBalls, through.GlassBalls, through.OrphanedBalls));
            Assert.Equal(2, through.FallingRateBalls);
        }

        /// <summary>A ball that suits nothing thrown into two of glass is a group of three, and pays 50 where it paid 30.</summary>
        [Fact]
        public void ABallThrownIntoGlassPaysTheGlassAtTheFallingRate()
        {
            ScoreKeeper keeper = new();
            ScoreAward award = keeper.Landed(matched: 3, orphaned: 0, destroyed: 0, glass: 2);

            Assert.Equal(ScoreKeeper.MatchedBallPoints + 2 * ScoreKeeper.GlassBallPoints, award.Points);
            Assert.Equal(50, award.Points);
        }

        /// <summary>
        /// The owner's ruling of 2026-09-01 stands: a colouring that completes no group scores nothing and ends the streak,
        /// since glass is counted only among a group that left. And glass can never be more than the group it left with.
        /// </summary>
        [Fact]
        public void GlassThatCompletesNothingIsASpentShotAndNeverOutnumbersItsGroup()
        {
            ScoreKeeper keeper = new();
            keeper.Landed(3, 0);
            Assert.True(keeper.Multiplier > 1);

            ScoreAward stuck = keeper.Landed(matched: 0, orphaned: 0, destroyed: 0, glass: 2);
            Assert.False(stuck.Scored);
            Assert.Equal(1, keeper.Multiplier);
            Assert.Equal(0, keeper.GlassBalls);

            ScoreKeeper clamped = new();
            ScoreAward award = clamped.Landed(matched: 2, orphaned: 0, destroyed: 0, glass: 5);
            Assert.Equal(2 * ScoreKeeper.GlassBallPoints, award.Points);
            Assert.Equal((0, 2), (clamped.MatchedBalls, clamped.GlassBalls));
        }

        /// <summary>
        /// The result page shows the glass in its detached row, whose figure is the count times
        /// <see cref="ScoreKeeper.OrphanedBallPoints"/>: the row adds up only while the two rates are one. Retune one alone
        /// and the page needs a row of its own for the glass.
        /// </summary>
        [Fact]
        public void TheDetachedRowCanCountTheGlassBecauseItsRateIsTheSame() =>
            Assert.Equal(ScoreKeeper.OrphanedBallPoints, ScoreKeeper.GlassBallPoints);

        /// <summary>
        /// The count the keeper is handed, from the Game's own contact handler: shots fired at the glass of the Key's
        /// padlocks (two of glass in each body), in the bodies' orange and in a colour the level does not wear. Every landing
        /// that coloured glass and completed a group took all of that glass with it (the coloured body is the shot's colour
        /// and touches the shot), and the count says so; one that completed nothing says none.
        /// </summary>
        [Theory]
        [InlineData(BallType.Type9)]
        [InlineData(BallType.Type13)]
        public void ALandingCountsTheGlassItsGroupTookWithIt(BallType colour)
        {
            using ShotRig rig = new("Key.json");

            int coloured = 0, released = 0;
            List<PhysicsBall> targets = new();
            foreach (PhysicsBall ball in rig.Hung.Balls)
                if (ball != null && ball.Kind == BallKind.Transparent) targets.Add(ball);

            Assert.True(targets.Count > 0, "Key.json carries no glass: the test reads its padlocks' keyholes");

            foreach (PhysicsBall glass in targets)
            {
                //Still glass: an earlier shot may have taken it, or coloured it
                XZLevel at = glass.ArrayPosition;
                if (!ReferenceEquals(rig.Hung.Balls[at.X, at.Z, at.Level], glass) || glass.Kind != BallKind.Transparent) continue;

                //From below and from the side of the field the glass hangs on, so the key's plane is not in the way
                XVector3 centre = glass.BallReference.Pose.Position.ToXna();
                XVector3 muzzle = new(centre.X, centre.Y - 12f, centre.Z + MathF.CopySign(14f, centre.Z));
                rig.Fire(muzzle, centre, 0f, type: colour);

                if (rig.LastLanding is not BallLanding landing || landing.Coloured == 0) continue;
                coloured++;

                output.WriteLine($"{colour} at glass ({at.X},{at.Z},{at.Level}): coloured {landing.Coloured}, released "
                    + $"{landing.Released.Matched} matched with {landing.ColouredReleased} of them glass");

                if (landing.Released.Matched > 0)
                {
                    Assert.Equal(landing.Coloured, landing.ColouredReleased);
                    Assert.True(landing.ColouredReleased <= landing.Released.Matched);
                    released++;
                }
                else
                {
                    Assert.Equal(0, landing.ColouredReleased);
                }
            }

            output.WriteLine($"{coloured} landing(s) coloured glass, {released} of them took it with a group");
            Assert.True(released > 0, $"no shot of {colour} at the Key's glass took any glass with a group");
        }
    }
}
