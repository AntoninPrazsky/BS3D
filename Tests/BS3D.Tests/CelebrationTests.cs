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
        private static readonly CelebrationCue[] NO_CUES = Array.Empty<CelebrationCue>();

        [Fact]
        public void TheRoofedScenesCelebrateThemselvesAndTheRestKeepTheFireworks()
        {
            foreach (SceneKind scene in Enum.GetValues<SceneKind>())
            {
                bool own = scene is SceneKind.Circus or SceneKind.Cavern;
                Assert.Equal(own, SceneCatalog.CelebratesItself(scene));
                Assert.Equal(own, CelebrationChoice.ByTheScene(scene, backdropsBuilt: true, sceneryShown: true));

                //The Potato path, and the Scenery row off
                Assert.False(CelebrationChoice.ByTheScene(scene, backdropsBuilt: false, sceneryShown: false));
                Assert.False(CelebrationChoice.ByTheScene(scene, backdropsBuilt: false, sceneryShown: true));
                Assert.False(CelebrationChoice.ByTheScene(scene, backdropsBuilt: true, sceneryShown: false));
            }
        }

        /// <summary>The page looks over the stage in the big top, whose sparks burn on it (#1401), and over the lake in the cavern, for its beams
        /// and their image (#1402); everywhere else it glances up as it did.</summary>
        [Fact]
        public void TheTwoRoofedScenesAreEachLookedAtInAWayOfTheirOwn()
        {
            foreach (SceneKind scene in Enum.GetValues<SceneKind>())
                Assert.Equal(scene switch
                {
                    SceneKind.Circus => CelebrationLook.OverTheStage,
                    SceneKind.Cavern => CelebrationLook.OverTheLake,
                    _ => CelebrationLook.Up
                }, CelebrationChoice.Look(scene));
        }

        /// <summary>
        /// The campaign's result page comes after the finale: given the show again when it went by behind the lettering, and not
        /// when the finale was skipped early, with enough of the first left for the page's look up.
        /// </summary>
        [Fact]
        public void TheCampaignsPageIsGivenTheShowAgainOnlyWhenItMissedIt()
        {
            float length = new CircusCelebration(grand: true).Length;
            Assert.True(CelebrationChoice.AgainOverThePage(running: false, 0f, 0f));
            Assert.True(CelebrationChoice.AgainOverThePage(running: true, new CircusCelebration(grand: true).LightsEnd, length));
            Assert.False(CelebrationChoice.AgainOverThePage(running: true, 4.5f, length));
        }

        [Fact]
        public void TheClockRunsOnceStopsAtItsLengthAndSkipsNothingInAHitch()
        {
            var show = new SceneCelebration();
            show.Step(1f);
            Assert.False(show.Running);
            Assert.Equal(0f, show.Seconds);

            show.Begin(SceneKind.Circus, 1f, grand: false, NO_CUES);
            Assert.True(show.RunsIn(SceneKind.Circus));
            Assert.False(show.RunsIn(SceneKind.Cavern));

            //A level's first frame, or any hitch
            show.Step(5f);
            Assert.Equal(SceneCelebration.MAX_STEP, show.Seconds);

            //Begun again over itself: it goes on, and may only grow
            show.Begin(SceneKind.Circus, 0.5f, grand: true, NO_CUES);
            Assert.Equal(SceneCelebration.MAX_STEP, show.Seconds);
            Assert.Equal(1f, show.Length);
            Assert.True(show.Grand);

            for (int i = 0; i < 20; i++) show.Step(SceneCelebration.MAX_STEP);
            Assert.False(show.Running);
            Assert.Equal(0f, show.Seconds);
            Assert.False(show.Grand);

            //Next pressed in the middle
            show.Begin(SceneKind.Circus, 1f, grand: false, NO_CUES);
            show.Step(0.05f);
            show.Stop();
            Assert.False(show.RunsIn(SceneKind.Circus));
            Assert.Equal(0f, show.Seconds);
        }

        /// <summary>Each of the show's sounds once, in order, whatever the frames are; the grand show's only at its own seconds; none after a stop.</summary>
        [Fact]
        public void EachSoundIsCuedOnce()
        {
            CelebrationCue[] cues = { new(0.05f, CelebrationSound.ConfettiPuff), new(0.06f, CelebrationSound.SparkJets), new(0.3f, CelebrationSound.ConfettiPuff) };
            var show = new SceneCelebration();
            Assert.False(show.TakeCue(out _));

            show.Begin(SceneKind.Circus, 1f, grand: false, cues);
            Assert.False(show.TakeCue(out _));

            show.Step(0.1f);
            Assert.True(show.TakeCue(out CelebrationSound sound));
            Assert.Equal(CelebrationSound.ConfettiPuff, sound);
            Assert.True(show.TakeCue(out sound));
            Assert.Equal(CelebrationSound.SparkJets, sound);
            Assert.False(show.TakeCue(out _));

            //Next pressed: what was still to come does not sound over the new level, and a new show starts from its first
            show.Stop();
            Assert.False(show.TakeCue(out _));
            show.Begin(SceneKind.Circus, 1f, grand: false, cues);
            show.Step(0.1f);
            Assert.True(show.TakeCue(out _));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheTentIsAtRestAtBothEndsOfItsShow(bool grand)
        {
            var show = new CircusCelebration(grand);

            //And from the lights' end on: the last of the paper falls through a tent at rest
            for (float s = show.LightsEnd; s <= show.Length; s += FRAME) Assert.Equal(1f, show.House(s) * show.Rig(s) * show.Bulbs(s));

            foreach (float s in new[] { 0f, show.LightsEnd, show.Length })
            {
                Assert.Equal(1f, show.House(s));
                Assert.Equal(Vector3.One, show.HouseWash(Vector3.One, s));
                Assert.Equal(1f, show.Rig(s));
                Assert.Equal(1f, show.Bulbs(s));
                Assert.Equal(1f, show.Beams(s));
                Assert.Equal(1f, show.Footlights(s));
                Assert.Equal(0f, show.SpotWeight(s));
                Assert.Equal(0f, show.RingStrength(s));
                Assert.Equal(0f, show.Chase(s).Z + show.Chase(s).W);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void NoLightStepsBetweenTwoFrames(bool grand)
        {
            var show = new CircusCelebration(grand);
            //A light that eases over 0.2 s moves at most 1.5 / 12 of its range a frame; a step is what is far over that
            const float LIGHT = 0.13f;

            for (float s = 0f; s < show.Length; s += FRAME)
            {
                float next = MathF.Min(s + FRAME, show.Length);
                Assert.InRange(MathF.Abs(show.House(next) - show.House(s)), 0f, LIGHT);
                Assert.InRange((show.HouseWash(Vector3.One, next) - show.HouseWash(Vector3.One, s)).Length(), 0f, 2f * LIGHT);
                Assert.InRange(MathF.Abs(show.Rig(next) - show.Rig(s)), 0f, LIGHT);
                Assert.InRange(MathF.Abs(show.Bulbs(next) - show.Bulbs(s)), 0f, LIGHT);
                Assert.InRange(MathF.Abs(show.Footlights(next) - show.Footlights(s)), 0f, LIGHT);
                Assert.InRange(MathF.Abs(show.SpotWeight(next) - show.SpotWeight(s)), 0f, LIGHT);
                Assert.InRange(MathF.Abs(show.RingStrength(next) - show.RingStrength(s)), 0f, LIGHT);

                for (int i = 0; i < CircusBackdrop.SPOT_COUNT; i++)
                {
                    show.Spot(i, s, out float swing, out float radius, out Vector3 tint, out float share);
                    show.Spot(i, next, out float swing2, out float radius2, out Vector3 tint2, out float share2);
                    Assert.InRange(MathF.Abs(swing2 - swing), 0f, 0.06f);
                    Assert.InRange(MathF.Abs(radius2 - radius), 0f, 1.6f);
                    Assert.InRange((tint2 - tint).Length(), 0f, 0.09f);
                    Assert.InRange(MathF.Abs(share2 - share), 0f, LIGHT);
                }
            }
        }

        /// <summary>The wave as a bulb sees it, <c>ChaseAt</c> in <c>Circus.fx</c>: soft at its head, and dark where its two parts hand over.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheWaveStartsAndEndsEachRoundDark(bool grand)
        {
            var show = new CircusCelebration(grand);
            for (int round = 0; round <= show.Rounds; round++)
            {
                float at = CircusCelebration.IMPULSE_SECONDS + round * CircusCelebration.ROUND_SECONDS;
                foreach (float s in new[] { at - 1e-3f, at + 1e-3f })
                {
                    Vector4 chase = show.Chase(s);
                    Assert.InRange(chase.W, 0f, 1e-3f);

                    //Down the strings: either over, or its head still short of the crown
                    Assert.True(chase.Z < 1e-3f || chase.X < -0.1f, $"{chase} at {s}");
                }
            }

            //And it does run: down to the wall, then round
            Assert.Equal(1f, show.Chase(CircusCelebration.IMPULSE_SECONDS + 1.1f).X, 2);
            Assert.Equal(CircusCelebration.TURN_GAIN, show.Chase(CircusCelebration.IMPULSE_SECONDS + 1.9f).W, 3);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheImpulseIsDarkAndItsGatheredSpotsDoNotAddUp(bool grand)
        {
            var show = new CircusCelebration(grand);
            float held = CircusCelebration.IMPULSE_SECONDS - 0.05f;

            //The owner's twenty to thirty per cent
            Assert.InRange(show.House(held), 0.2f, 0.3f);
            Assert.InRange(show.Bulbs(held), 0.2f, 0.3f);
            Assert.InRange(show.Footlights(held), 0.2f, 0.3f);
            Assert.InRange(show.Rig(held), 0.2f, 0.3f);
            Assert.InRange(show.SpotWeight(held), 0.99f, 1f);

            float gathered = 0f;
            for (int i = 0; i < CircusBackdrop.SPOT_COUNT; i++)
            {
                show.Spot(i, held, out float swing, out float radius, out Vector3 tint, out float share);
                Assert.Equal(CircusCelebration.GATHER_TINT, tint);
                Assert.Equal(0f, swing);

                //On the stone, past the drain's mouth
                Assert.InRange(radius, ArenaIsland.FUNNEL_TOP_RADIUS + 1f, ArenaIsland.RADIUS - 1f);
                gathered += share;
            }

            //Less light than three spots at rest
            Assert.InRange(gathered, 0f, 3f);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheIslandsSpotsStayOnItsCapThroughTheShow(bool grand)
        {
            var show = new CircusCelebration(grand);
            for (float s = 0f; s <= show.Length; s += FRAME)
                for (int i = 0; i < CircusBackdrop.POOL_COUNT; i++)
                {
                    show.Spot(i, s, out _, out float radius, out _, out _);
                    Assert.InRange(radius, ArenaIsland.FUNNEL_TOP_RADIUS + 1f, ArenaIsland.RADIUS - 1f);
                }
        }

        /// <summary>
        /// The confetti: no more of it than the caps, every piece let go inside its show and gone by its end, none thrown out through the canvas,
        /// which writes no depth to hide it, and none below what it falls on.
        /// </summary>
        [Fact]
        public void TheConfettiStaysInTheTentAndInItsShow()
        {
            var config = new CircusSceneConfig();
            CircusTentConfig tent = config.Tent;
            CircusShowParticles.ConfettiVertex[] pieces = CircusShowParticles.BuildConfetti(config);
            Assert.Equal(CircusShowParticles.GRAND_PIECES * 4, pieces.Length);
            Assert.InRange(pieces.Length, 0, ushort.MaxValue);

            const float WANDER = 2.2f;   //CONFETTI_FLUTTER both ways at once
            int landed = 0;
            for (int i = 0; i < pieces.Length; i += 4)
            {
                CircusShowParticles.ConfettiVertex piece = pieces[i];
                bool grand = i / 4 >= CircusShowParticles.PIECES;
                float birth = piece.Start.W, life = piece.Velocity.W;
                Assert.InRange(birth, CircusCelebration.IMPULSE_SECONDS, CircusCelebration.ConfettiFrom(new CircusCelebration(grand).Rounds - 1) + CircusCelebration.CONFETTI_PUFF_SECONDS);
                Assert.InRange(birth + life, 0f, new CircusCelebration(grand).Length);
                Assert.InRange(life, 6f, CircusCelebration.CONFETTI_LIFE_SECONDS);
                if (life < CircusCelebration.CONFETTI_LIFE_SECONDS) landed++;

                for (float t = 0f; t <= life; t += 0.1f)
                {
                    Vector3 at = CircusShowParticles.ConfettiPosition(Xyz(piece.Start), Xyz(piece.Velocity), piece.Tint.W, t);
                    float r = MathF.Sqrt(at.X * at.X + at.Z * at.Z) + MathF.Min(WANDER * t, WANDER);
                    float roof = r <= tent.CrownRadius ? tent.CrownY : tent.CrownY - (r - tent.CrownRadius) * (tent.CrownY - tent.WallTopY) / (tent.WallRadius - tent.CrownRadius);
                    Assert.True(at.Y < roof, $"piece {i / 4} is through the canvas {t:F1} s after it left: {at}, the canvas at {roof:F1}");
                    Assert.True(at.Y >= config.Ring.FloorY, $"piece {i / 4} is under the sawdust: {at}");
                }
            }

            //Most of it is seen to come down rather than to go out in the air
            Assert.InRange(landed / (float)CircusShowParticles.GRAND_PIECES, 0.5f, 1f);
        }

        /// <summary>The cold sparks: no more than the cap, on the tub, and every one out before the clock says the jets are.</summary>
        [Fact]
        public void TheSparksStandOnTheTubAndBurnOutInTime()
        {
            CircusShowParticles.SparkVertex[] sparks = CircusShowParticles.BuildSparks();
            Assert.Equal(CircusShowParticles.MAX_SPARK_QUADS * 4, sparks.Length);
            Assert.InRange(sparks.Length, 0, ushort.MaxValue);
            Assert.Equal(sparks.Length, CircusShowParticles.SparkQuads(true) * 4);

            for (int i = 0; i < sparks.Length; i++)
            {
                bool grand = i >= CircusShowParticles.SparkQuads(false) * 4;
                float birth = sparks[i].Origin.W, death = birth + sparks[i].Velocity.W;
                Assert.True(CircusShowParticles.JetsBurn(birth + 1e-3f, grand) && CircusShowParticles.JetsBurn(death - 1e-3f, grand), $"a spark lives {birth} to {death}, outside its burst");
                Assert.InRange(death, 0f, new CircusCelebration(grand).Length);

                Vector3 nozzle = Xyz(sparks[i].Origin);
                Assert.Equal(ArenaIsland.TOP_Y, nozzle.Y);
                Assert.InRange(MathF.Sqrt(nozzle.X * nozzle.X + nozzle.Z * nozzle.Z), ArenaIsland.FUNNEL_TOP_RADIUS, ArenaIsland.RADIUS);
            }

            Assert.False(CircusShowParticles.JetsBurn(0f, grand: true));
            Assert.False(CircusShowParticles.JetsBurn(7.5f, grand: true));
            Assert.False(CircusShowParticles.JetsBurn(CircusCelebration.JetsFrom(2) + 0.5f, grand: false));

            //One burst is out before the next, whose hiss is a sound of its own; and an ordinary win has one under the page (#1401)
            for (int burst = 1; burst < CircusCelebration.GRAND_JET_BURSTS; burst++)
                Assert.True(CircusCelebration.JetsFrom(burst) >= CircusCelebration.JetsFrom(burst - 1) + CircusCelebration.JET_SECONDS + CircusCelebration.SPARK_LIFE_SECONDS);
            Assert.True(CircusCelebration.JetsFrom(new CircusCelebration(false).JetBursts - 1) > 3f);
        }

        /// <summary>A finished chapter gets more of the same show: a longer peak, more paper and the jets once more.</summary>
        [Fact]
        public void AFinishedChapterGetsMore()
        {
            CircusCelebration one = new(false), chapter = new(true);
            Assert.True(chapter.FadeFrom >= one.FadeFrom + CircusCelebration.ROUND_SECONDS);
            Assert.True(CircusShowParticles.GRAND_PIECES > 1.5f * CircusShowParticles.PIECES);
            Assert.True(chapter.JetBursts > one.JetBursts);
        }

        private static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);
    }
}
