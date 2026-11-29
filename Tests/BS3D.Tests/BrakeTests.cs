using BS3D.Screens;
using Prazsky.BS3D.Levels;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The ceiling's brake (#213): which levels come with one, and what it does to the glass. The grant is a rule of the
    /// campaign's shape (<see cref="LevelSet.BrakeChargesAt"/>); the lift is <see cref="CeilingDescent"/>'s, a state
    /// machine over floats that needs no device, so it is driven here the way the session drives it — a step queued and
    /// let go through <c>Update</c>, the glass slid by physics steps — and what is held is that a brake gives back exactly
    /// a step, never more than the level hung, is refused (and so not spent) with the glass at rest, and leaves the
    /// rest of the descent's bookkeeping alone.
    /// </summary>
    public class BrakeTests
    {
        private const float STEP = CeilingDescent.CEILING_DESCENT_PER_STEP;
        private const float PHYSICS_STEP = 1f / 120f;

        private static LevelSet ShippedSet() =>
            LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));

        private static CeilingDescent Hanging()
        {
            CeilingDescent glass = new();
            glass.Reset(ClusterHang.DEATH_Y + 8f, feedFloorLevel: 0);
            return glass;
        }

        /// <summary>Queues one pressure step and lets it go, the way a shot that owed one would.</summary>
        private static void TakeAStep(CeilingDescent glass)
        {
            glass.QueuePressureStep();
            Assert.True(glass.Update(1f, levelDecided: false, takeoverEngaged: false, out _, out _));
        }

        /// <summary>Slides the glass to wherever it is going, as the physics steps do.</summary>
        private static void SlideToArrival(CeilingDescent glass)
        {
            int steps = 0;
            while (glass.Slide(PHYSICS_STEP)) if (++steps > 10_000) Assert.Fail("the glass never arrived");
        }

        private static IEnumerable<int> Grants(LevelSet set)
        {
            for (int index = 0; index < set.Count; index++) yield return set.BrakeChargesAt(index);
        }

        /// <summary>
        /// The Brake is granted nowhere since #1269 (the owner's ruling of 2026-11-28: the Brake goes): not by the shipped
        /// set, whose fourth chapter on granted one wherever the glass steps from #705, and not by any set, whatever its
        /// chapters and ceilings. The tool below is still built, and <c>powerups=brake:1</c> is how a run reaches it.
        /// </summary>
        [Fact]
        public void NoLevelIsGrantedABrake()
        {
            LevelSet shipped = ShippedSet();

            //The shipped set does have what the old rule granted on: a fourth chapter, and levels in it whose glass steps
            Assert.True(shipped.BlockCount >= 4);
            int stepping = 0;
            for (int index = 0; index < shipped.Count; index++)
                if (shipped.BlockNumber(index) >= 4 && shipped.Levels[index].CeilingStep.HasValue) stepping++;
            Assert.True(stepping > 0, "no level from the fourth chapter on steps its glass");

            Assert.DoesNotContain(Grants(shipped), granted => granted != 0);

            LevelSet set = new();
            foreach (string block in new[] { "A", "B", "C", "D", "E" })
                for (int i = 0; i < 3; i++)
                    set.Levels.Add(new LevelSetEntry { File = $"{block}{i}.json", Name = $"{block}{i}", Block = block, CeilingStep = 8 });

            Assert.DoesNotContain(Grants(set), granted => granted != 0);

            Assert.Equal(0, set.BrakeChargesAt(-1));
            Assert.Equal(0, set.BrakeChargesAt(set.Count));
            Assert.Equal(0, new LevelSet().BrakeChargesAt(0));
        }

        [Fact]
        public void ABrakeWithTheGlassAtRestIsRefusedAndMovesNothing()
        {
            CeilingDescent glass = Hanging();

            Assert.False(glass.CanBrake);
            Assert.False(glass.Brake());
            Assert.Equal(glass.RestY, glass.TargetY);
            Assert.Equal(glass.RestY, glass.Y);
            Assert.False(glass.Slide(PHYSICS_STEP));
            Assert.Equal(0f, glass.Flash);
        }

        [Fact]
        public void ABrakeGivesBackExactlyOneStepAndTheGlassSlidesUpToIt()
        {
            CeilingDescent glass = Hanging();
            float rest = glass.RestY;

            TakeAStep(glass);
            TakeAStep(glass);
            SlideToArrival(glass);
            Assert.Equal(rest - 2 * STEP, glass.Y, 4);

            Assert.True(glass.CanBrake);
            Assert.True(glass.Brake());

            //Up, and by a physics step's worth at a time: the first slide moves it less than the whole step
            float before = glass.Y;
            Assert.True(glass.Slide(PHYSICS_STEP));
            Assert.InRange(glass.Y - before, 1e-5f, STEP / 2f);

            SlideToArrival(glass);
            Assert.Equal(rest - STEP, glass.Y, 4);
            Assert.Equal(glass.TargetY, glass.Y);
        }

        [Fact]
        public void TheBrakeNeverLiftsTheGlassPastWhereTheLevelHungIt()
        {
            CeilingDescent glass = Hanging();
            TakeAStep(glass);
            SlideToArrival(glass);

            Assert.True(glass.Brake());
            SlideToArrival(glass);

            //Back at rest: a second brake has nothing to give, and the level's own rest height is the ceiling of it
            Assert.False(glass.CanBrake);
            Assert.False(glass.Brake());
            Assert.Equal(glass.RestY, glass.Y, 4);
        }

        [Fact]
        public void TheClampAtRestIsReachedWhenTheDeathLineLeftTheGlassAPartStepBelowIt()
        {
            //A glass hung 1.0 above the death line: the second step is clamped to 1.0 below rest rather than 1.2, so the
            //lifts land on 0.4 below rest and then have less than a step to give, which is where Math.Min bites
            CeilingDescent glass = new();
            glass.Reset(ClusterHang.DEATH_Y + 1f, feedFloorLevel: 0);
            float rest = glass.RestY;

            TakeAStep(glass);
            TakeAStep(glass);
            SlideToArrival(glass);
            Assert.Equal(ClusterHang.DEATH_Y, glass.Y, 4);

            Assert.True(glass.Brake());
            SlideToArrival(glass);
            Assert.Equal(ClusterHang.DEATH_Y + STEP, glass.Y, 4);

            Assert.True(glass.Brake());
            SlideToArrival(glass);
            Assert.Equal(rest, glass.Y, 4);
            Assert.True(glass.Y <= rest);
        }

        [Fact]
        public void TheBrakeGivesBackPressureStepsAndNeverAFeedStep()
        {
            CeilingDescent glass = Hanging();

            //A tall level's feed lowers the glass to bring the column back into reach; five levels of the underside
            //cleared (3.5 units) owe at most five whole steps, here all of them, and they come down one at a time
            Assert.Equal(5, glass.Feed(lowest: 5, intoReach: int.MaxValue, out _, out _));
            for (int i = 0; i < 5; i++) Assert.True(glass.Update(1f, false, false, out bool feeding, out _) && feeding);
            SlideToArrival(glass);
            Assert.True(glass.TargetY < glass.RestY);

            //The glass is well below rest and the brake still has nothing to give: those were not the pressure's
            Assert.False(glass.CanBrake);
            Assert.False(glass.Brake());

            //One pressure step on top of them is one the brake can return, and only that one
            TakeAStep(glass);
            SlideToArrival(glass);
            float low = glass.Y;
            Assert.True(glass.Brake());
            SlideToArrival(glass);
            Assert.Equal(low + STEP, glass.Y, 4);
            Assert.False(glass.CanBrake);
        }

        [Fact]
        public void ABrakePressedMidDescentWaitsForTheGlassToStop()
        {
            CeilingDescent glass = Hanging();
            float rest = glass.RestY;

            //Two steps begun and the glass only partway down when the brake is pressed: refused, the charge kept (#844,
            //"only when the ceiling is not moving") — there is a step to give back, the glass is simply not still
            TakeAStep(glass);
            TakeAStep(glass);
            for (int i = 0; i < 30; i++) glass.Slide(PHYSICS_STEP);

            Assert.True(glass.Moving);
            Assert.True(glass.HasStepToGiveBack);
            Assert.False(glass.CanBrake);
            Assert.False(glass.Brake());

            //Once it has stopped, the same press lifts it a step from where it came to rest
            SlideToArrival(glass);
            Assert.False(glass.Moving);
            Assert.True(glass.Brake());
            SlideToArrival(glass);
            Assert.Equal(rest - STEP, glass.Y, 4);
        }

        [Fact]
        public void AStepBegunWhileTheGlassIsRisingTurnsItRound()
        {
            CeilingDescent glass = Hanging();
            float rest = glass.RestY;

            TakeAStep(glass);
            TakeAStep(glass);
            SlideToArrival(glass);
            Assert.True(glass.Brake());
            for (int i = 0; i < 10; i++) glass.Slide(PHYSICS_STEP);

            //The ceiling's next step arrives mid-lift: the glass now heads to a target one step lower than the one it
            //was rising to, and goes there
            TakeAStep(glass);
            SlideToArrival(glass);
            Assert.Equal(rest - 2 * STEP, glass.Y, 4);
        }

        [Fact]
        public void TheBrakeAnnouncesInTheFeedsBlueAndNotThePressuresRed()
        {
            CeilingDescent glass = Hanging();
            TakeAStep(glass);
            Assert.False(glass.FlashIsFeed);
            Assert.Equal(CeilingDescent.CEILING_FLASH_COLOR, glass.FlashColor);

            SlideToArrival(glass);
            Assert.True(glass.Brake());

            Assert.True(glass.FlashIsFeed);
            Assert.Equal(CeilingDescent.CEILING_FEED_COLOR, glass.FlashColor);
            Assert.Equal(1f, glass.Flash);
        }

        [Fact]
        public void ABrakeWaitsOutAStepTheLastShotOwes()
        {
            CeilingDescent glass = Hanging();
            TakeAStep(glass);
            SlideToArrival(glass);

            //A step the last shot owes, still waiting out its hold: the glass is about to move, so the brake waits (#844)
            glass.QueuePressureStep();
            Assert.True(glass.Moving);
            Assert.False(glass.Brake());

            //It comes down; once it has, the brake gives one of the two back
            Assert.True(glass.Update(1f, levelDecided: false, takeoverEngaged: false, out bool feeding, out _));
            Assert.False(feeding);
            SlideToArrival(glass);
            Assert.Equal(glass.RestY - 2 * STEP, glass.Y, 4);

            Assert.True(glass.Brake());
            SlideToArrival(glass);
            Assert.Equal(glass.RestY - STEP, glass.Y, 4);
        }
    }
}
