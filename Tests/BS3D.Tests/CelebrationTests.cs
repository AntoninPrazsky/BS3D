using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The celebration of a won level (#1401): which scenes have their own, the clock it runs on, and the big top's lights -
    /// at rest at both ends, with no step anywhere between, down to a readable dark and never past what the tent can take.
    /// </summary>
    public class CelebrationTests
    {
        private const float FRAME = 1f / 60f;

        [Fact]
        public void OnlyTheBigTopCelebratesItselfAndTheRestKeepTheFireworks()
        {
            foreach (SceneKind scene in Enum.GetValues<SceneKind>())
            {
                bool own = scene == SceneKind.Circus;
                Assert.Equal(own, SceneCatalog.CelebratesItself(scene));
                Assert.Equal(own, CelebrationChoice.ByTheScene(scene, backdropsBuilt: true, sceneryShown: true));

                //The Potato path, and the Scenery row off
                Assert.False(CelebrationChoice.ByTheScene(scene, backdropsBuilt: false, sceneryShown: false));
                Assert.False(CelebrationChoice.ByTheScene(scene, backdropsBuilt: false, sceneryShown: true));
                Assert.False(CelebrationChoice.ByTheScene(scene, backdropsBuilt: true, sceneryShown: false));
            }
        }

        [Fact]
        public void TheClockRunsOnceStopsAtItsLengthAndSkipsNothingInAHitch()
        {
            var show = new SceneCelebration();
            show.Step(1f);
            Assert.False(show.Running);
            Assert.Equal(0f, show.Seconds);

            show.Begin(SceneKind.Circus, 1f, grand: false);
            Assert.True(show.RunsIn(SceneKind.Circus));
            Assert.False(show.RunsIn(SceneKind.Cavern));

            //A level's first frame, or any hitch
            show.Step(5f);
            Assert.Equal(SceneCelebration.MAX_STEP, show.Seconds);

            //Begun again over itself: it goes on, and may only grow
            show.Begin(SceneKind.Circus, 0.5f, grand: true);
            Assert.Equal(SceneCelebration.MAX_STEP, show.Seconds);
            Assert.Equal(1f, show.Length);
            Assert.True(show.Grand);

            for (int i = 0; i < 20; i++) show.Step(SceneCelebration.MAX_STEP);
            Assert.False(show.Running);
            Assert.Equal(0f, show.Seconds);
            Assert.False(show.Grand);

            //Next pressed in the middle
            show.Begin(SceneKind.Circus, 1f, grand: false);
            show.Step(0.05f);
            show.Stop();
            Assert.False(show.RunsIn(SceneKind.Circus));
            Assert.Equal(0f, show.Seconds);
        }

        [Fact]
        public void TheTentIsAtRestAtBothEndsOfItsShow()
        {
            foreach (float s in new[] { 0f, CircusCelebration.Length })
            {
                Assert.Equal(1f, CircusCelebration.House(s));
                Assert.Equal(Vector3.One, CircusCelebration.HouseWash(Vector3.One, s));
                Assert.Equal(1f, CircusCelebration.Rig(s));
                Assert.Equal(1f, CircusCelebration.Bulbs(s));
                Assert.Equal(1f, CircusCelebration.Beams(s));
                Assert.Equal(1f, CircusCelebration.Footlights(s));
                Assert.Equal(0f, CircusCelebration.SpotWeight(s));
                Assert.Equal(0f, CircusCelebration.RingStrength(s));
                Assert.Equal(0f, CircusCelebration.Chase(s).Z + CircusCelebration.Chase(s).W);
            }
        }

        [Fact]
        public void NoLightStepsBetweenTwoFrames()
        {
            //A light that eases over 0.2 s moves at most 1.5 / 12 of its range a frame; a step is what is far over that
            const float LIGHT = 0.13f;

            for (float s = 0f; s < CircusCelebration.Length; s += FRAME)
            {
                float next = MathF.Min(s + FRAME, CircusCelebration.Length);
                Assert.InRange(MathF.Abs(CircusCelebration.House(next) - CircusCelebration.House(s)), 0f, LIGHT);
                Assert.InRange((CircusCelebration.HouseWash(Vector3.One, next) - CircusCelebration.HouseWash(Vector3.One, s)).Length(), 0f, 2f * LIGHT);
                Assert.InRange(MathF.Abs(CircusCelebration.Rig(next) - CircusCelebration.Rig(s)), 0f, LIGHT);
                Assert.InRange(MathF.Abs(CircusCelebration.Bulbs(next) - CircusCelebration.Bulbs(s)), 0f, LIGHT);
                Assert.InRange(MathF.Abs(CircusCelebration.Footlights(next) - CircusCelebration.Footlights(s)), 0f, LIGHT);
                Assert.InRange(MathF.Abs(CircusCelebration.SpotWeight(next) - CircusCelebration.SpotWeight(s)), 0f, LIGHT);
                Assert.InRange(MathF.Abs(CircusCelebration.RingStrength(next) - CircusCelebration.RingStrength(s)), 0f, LIGHT);

                for (int i = 0; i < CircusBackdrop.SPOT_COUNT; i++)
                {
                    CircusCelebration.Spot(i, s, out float swing, out float radius, out Vector3 tint, out float share);
                    CircusCelebration.Spot(i, next, out float swing2, out float radius2, out Vector3 tint2, out float share2);
                    Assert.InRange(MathF.Abs(swing2 - swing), 0f, 0.06f);
                    Assert.InRange(MathF.Abs(radius2 - radius), 0f, 1.6f);
                    Assert.InRange((tint2 - tint).Length(), 0f, 0.09f);
                    Assert.InRange(MathF.Abs(share2 - share), 0f, LIGHT);
                }
            }
        }

        /// <summary>The wave as a bulb sees it, <c>ChaseAt</c> in <c>Circus.fx</c>: soft at its head, and dark where its two parts hand over.</summary>
        [Fact]
        public void TheWaveStartsAndEndsEachRoundDark()
        {
            for (int round = 0; round <= CircusCelebration.ROUNDS; round++)
            {
                float at = CircusCelebration.IMPULSE_SECONDS + round * CircusCelebration.ROUND_SECONDS;
                foreach (float s in new[] { at - 1e-3f, at + 1e-3f })
                {
                    Vector4 chase = CircusCelebration.Chase(s);
                    Assert.InRange(chase.W, 0f, 1e-3f);

                    //Down the strings: either over, or its head still short of the crown
                    Assert.True(chase.Z < 1e-3f || chase.X < -0.1f, $"{chase} at {s}");
                }
            }

            //And it does run: down to the wall, then round
            Assert.Equal(1f, CircusCelebration.Chase(CircusCelebration.IMPULSE_SECONDS + 1.1f).X, 2);
            Assert.Equal(CircusCelebration.TURN_GAIN, CircusCelebration.Chase(CircusCelebration.IMPULSE_SECONDS + 1.9f).W, 3);
        }

        [Fact]
        public void TheImpulseIsDarkAndItsGatheredSpotsDoNotAddUp()
        {
            float held = CircusCelebration.IMPULSE_SECONDS - 0.05f;

            //The owner's twenty to thirty per cent
            Assert.InRange(CircusCelebration.House(held), 0.2f, 0.3f);
            Assert.InRange(CircusCelebration.Bulbs(held), 0.2f, 0.3f);
            Assert.InRange(CircusCelebration.Footlights(held), 0.2f, 0.3f);
            Assert.InRange(CircusCelebration.Rig(held), 0.2f, 0.3f);
            Assert.InRange(CircusCelebration.SpotWeight(held), 0.99f, 1f);

            float gathered = 0f;
            for (int i = 0; i < CircusBackdrop.SPOT_COUNT; i++)
            {
                CircusCelebration.Spot(i, held, out float swing, out float radius, out Vector3 tint, out float share);
                Assert.Equal(CircusCelebration.GATHER_TINT, tint);
                Assert.Equal(0f, swing);

                //On the stone, past the drain's mouth
                Assert.InRange(radius, ArenaIsland.FUNNEL_TOP_RADIUS + 1f, ArenaIsland.RADIUS - 1f);
                gathered += share;
            }

            //Less light than three spots at rest
            Assert.InRange(gathered, 0f, 3f);
        }

        [Fact]
        public void TheIslandsSpotsStayOnItsCapThroughTheShow()
        {
            for (float s = 0f; s <= CircusCelebration.Length; s += FRAME)
                for (int i = 0; i < CircusBackdrop.POOL_COUNT; i++)
                {
                    CircusCelebration.Spot(i, s, out _, out float radius, out _, out _);
                    Assert.InRange(radius, ArenaIsland.FUNNEL_TOP_RADIUS + 1f, ArenaIsland.RADIUS - 1f);
                }
        }
    }
}
