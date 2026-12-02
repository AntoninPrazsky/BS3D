using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// <b>The cluster is let go under the chapter's tour, as its last leg begins</b> (#1283): until then it is held as it was
    /// built, a ball's diameter under the glass, and the owner saw it float there for the whole flight and jump up as play
    /// began. The intro says how long it holds (<see cref="ChapterIntro.HoldsCluster"/>), asked here at every frame rate with
    /// a tour, a prologue and a landing. That the gameplay screen lets go by it is held on its source, which needs the graphics
    /// device and cannot be compiled into this project; the source rule is also run over the lines this change replaced, so its
    /// failing branch is seen to fire (BestPractices section 10).
    /// </summary>
    public class ChapterIntroReleaseTests
    {
        private enum Opening { Tour, Prologue, Landing }

        private static ChapterIntro Begin(Opening opening)
        {
            IntroShot Shot(string name, float seconds, bool lands) => new(name,
                new[] { new Vector3(0f, 50f, 100f), new Vector3(10f, 50f, 100f) }, seconds, 1f, lookAt: Vector3.Zero, lands: lands);

            ChapterIntro intro = new();
            intro.Begin(Vector3.Zero, 40f, 0.75f, new Vector3(0f, 10f, 40f), Vector3.Zero, null, new Random(1), opening switch
            {
                Opening.Prologue => new[] { Shot("the place", 3f, false), Shot("its other side", 4f, false) },
                Opening.Landing => new[] { Shot("the place", 3f, false), Shot("the flight home", 9f, true) },
                _ => null
            });
            return intro;
        }

        [Theory]
        [InlineData(30)]
        [InlineData(60)]
        [InlineData(75)]
        [InlineData(144)]
        public void The_cluster_is_held_until_the_last_leg_and_let_go_once(int hertz)
        {
            foreach (Opening opening in Enum.GetValues<Opening>())
            {
                ChapterIntro intro = Begin(opening);
                Assert.True(intro.HoldsCluster, $"{opening}: let go before the tour had begun");

                float frame = 1f / hertz, leftAtRelease = -1f;
                while (intro.Running)
                {
                    bool held = intro.HoldsCluster;
                    intro.Update(frame);
                    if (held && !intro.HoldsCluster) leftAtRelease = intro.Remaining;
                    else Assert.True(held == intro.HoldsCluster, $"{opening}: held again {intro.Remaining:F2} s before the end");
                }

                //Within a frame of the lead: after a prologue, the frame of the cut into the last leg or the one beside it
                Assert.InRange(leftAtRelease, ChapterIntro.RELEASE_LEAD_SECONDS - 2f * frame, ChapterIntro.RELEASE_LEAD_SECONDS);
            }
        }

        [Fact]
        public void A_skip_lets_it_go_at_once()
        {
            foreach (Opening opening in Enum.GetValues<Opening>())
            {
                ChapterIntro intro = Begin(opening);
                while (intro.Elapsed < 1f) intro.Update(1f / 60f);

                Assert.True(intro.HoldsCluster);
                Assert.True(intro.TrySkip());
                Assert.False(intro.HoldsCluster, $"{opening}: a skipped tour still holds the cluster");
            }
        }

        /// <summary>The glass's sockets are the builder's own again before the player has the gun.</summary>
        [Fact]
        public void The_spring_is_over_before_the_gun_is_handed_over() =>
            Assert.True(ChapterIntro.RELEASE_LEAD_SECONDS >= ClusterStartSwing.HOLD_SECONDS + ClusterStartSwing.EASE_SECONDS);

        //A line of the screen that lets the cluster go, and what it asks first
        private static readonly Regex Release =
            new(@"^\s*if \((?:_releasePending && )?!(?<gate>[\w.]+)\) ReleaseCluster\(\);", RegexOptions.Compiled);

        private static bool LetsGoByTheTour(string line) =>
            Release.Match(line) is { Success: true } match && match.Groups["gate"].Value == "IntroHoldsCluster";

        [Fact]
        public void The_screen_lets_the_cluster_go_by_what_the_tour_holds()
        {
            string[] calls = ChapterIntroSkipTests.ScreenSources().SelectMany(File.ReadAllLines)
                .Where(line => line.Contains(" ReleaseCluster();")).ToArray();

            Assert.Equal(2, calls.Length);   //as the level is built, and as its tour comes to the map
            Assert.All(calls, line => Assert.True(LetsGoByTheTour(line), line.Trim()));

            //The lines this replaced, which held it to the hand-over
            Assert.False(LetsGoByTheTour("            if (!_chapterIntro.Running) ReleaseCluster();"));
            Assert.False(LetsGoByTheTour("            if (_releasePending && !_chapterIntro.Running) ReleaseCluster();"));
        }
    }
}
