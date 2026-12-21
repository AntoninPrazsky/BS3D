using BS3D.Screens;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.BS3D.Scoring;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The figures and the facts Help and the tutorial's cards say in <b>words</b>, held to what the game plays by (#1390).
    /// A figure written through a constant cannot go stale (the Scoring tab's headings are <c>ScoreKeeper</c>'s own), but
    /// "three seconds", "twice par" and "the campaign brings the first two" are words beside a constant or beside the level
    /// files, and nothing said so when the rule moved: the audit of 2026-12-21 found four lines of Help and one card
    /// stating a rule the game no longer followed. Each test names the constant and the line, so the one that fails says
    /// which words to rewrite.
    /// </summary>
    public class HelpFiguresTests
    {
        private static readonly string Help = Repository.Text("Game", "Screens", "HelpPage.cs");
        private static readonly string Cards = Repository.Text("Game", "Screens", "Tutorial.cs");

        /// <summary>The glass tab's and the line rule card's three seconds are <see cref="ClusterHang.BELOW_LINE_GRACE"/>.</summary>
        [Fact]
        public void TheThreeSecondsUnderTheLineAreTheGames()
        {
            Assert.Equal(3f, ClusterHang.BELOW_LINE_GRACE);
            Assert.Contains("Strong(\"three seconds\")", Help);
            Assert.Contains("\"Three seconds under it loses the level\"", Cards);
        }

        /// <summary>"Three or more" and "Match three of a colour" are <see cref="BallsConstraintsBuilder.MINIMUM_CLUSTER_SIZE"/>.</summary>
        [Fact]
        public void ThreeOfAColourIsTheMatchRule()
        {
            Assert.Equal(3, BallsConstraintsBuilder.MINIMUM_CLUSTER_SIZE);
            Assert.Contains("three or more of the same colour", Help);
            Assert.Contains("\"Match three of a colour\"", Cards);
        }

        /// <summary>The time bonus is said to be all gone at twice par: <see cref="ScoreKeeper.TimeBonusZeroAtPars"/>.</summary>
        [Fact]
        public void TheTimeBonusIsGoneAtTwicePar()
        {
            Assert.Equal(2, ScoreKeeper.TimeBonusZeroAtPars);
            Assert.Contains("all of it at twice par", Help);
        }

        /// <summary>A detached ball is said to pay twice a matched one, and glass as much as a detached ball.</summary>
        [Fact]
        public void TheDetachedBallAndTheGlassPayWhatTheWordsSay()
        {
            Assert.Equal(2 * ScoreKeeper.MatchedBallPoints, ScoreKeeper.OrphanedBallPoints);
            Assert.Contains("Twice a matched one", Help);

            Assert.Equal(ScoreKeeper.OrphanedBallPoints, ScoreKeeper.GlassBallPoints);
            Assert.Contains("as much as a detached ball", Help);
        }

        /// <summary>
        /// The goal is "bring every ball down", and stone's entry says the level is done without it: stone is the one kind
        /// the end of a level does not wait for (<see cref="BallKinds.Removable"/>). Buckshot, which no colour matches, is
        /// waited for, which is what "every ball that can be matched" got wrong.
        /// </summary>
        [Fact]
        public void TheGoalIsEveryBallButStone()
        {
            foreach (OddBallCopy.Entry entry in OddBallCopy.Entries)
                Assert.Equal(entry.Kind != BallKind.Rock, BallKinds.Removable(entry.Kind));

            Assert.False(BallKinds.Matchable(BallKind.Buckshot));
            Assert.Contains("Bring every ball down and the level is done.", Help);
            Assert.Contains("the level is done without it", OddBallCopy.Entries.Single(e => e.Kind == BallKind.Rock).Text);
        }

        /// <summary>
        /// What the ODD BALLS tab says of the campaign (#1387, #1390), against the shipped level files: its seventy levels
        /// place the table's first two kinds and no other, the Extras' unfinished chapters place more, no campaign level
        /// deals a rainbow ball and a few Extras levels do.
        /// </summary>
        [Fact]
        public void TheCampaignBringsTheFirstTwoOddBallsAndDealsNoRainbow()
        {
            LevelSet set = LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));
            HashSet<BallKind> campaign = new(), extras = new();
            int campaignDeals = 0, extrasDeals = 0;

            for (int index = 0; index < set.Count; index++)
            {
                bool extra = set.IsExtra(index);

                if (set.Levels[index].WildcardEvery is int)
                {
                    if (extra) extrasDeals++;
                    else campaignDeals++;
                }

                foreach (BallPositionType ball in Level.Load(set.ResolvePath(index)).Map.Balls)
                    if (ball != null && ball.Kind != BallKind.Normal) (extra ? extras : campaign).Add(ball.Kind);
            }

            BallKind[] firstTwo = OddBallCopy.Entries.Take(2).Select(entry => entry.Kind).ToArray();

            Assert.True(campaign.SetEquals(firstTwo),
                $"The campaign's levels place {string.Join(", ", campaign.OrderBy(kind => kind))}, and Help's ODD BALLS says "
                + $"\"The campaign brings the first two\" over a table that opens with {string.Join(", ", firstTwo)}: "
                + "reorder OddBallCopy.Entries or rewrite HelpPage.BALLS_LEAD.");
            Assert.Contains("The campaign brings the first two", Help);

            //"the rest wait in the unfinished chapters and in levels still to come"
            Assert.NotEmpty(extras.Except(firstTwo));

            //The rainbow ball's "a few levels of the unfinished chapters hand them out"
            Assert.Equal(0, campaignDeals);
            Assert.True(extrasDeals >= 2, $"{extrasDeals} Extras level(s) deal a rainbow ball; the rainbow ball's entry says \"a few\".");
            Assert.Contains("a few levels of the unfinished chapters hand them out",
                OddBallCopy.Entries.Single(entry => entry.Kind == BallKind.Wildcard).Text);
        }

        /// <summary>
        /// "The campaign brings the first two; the rest wait…" is said of the balls <b>in a cluster</b>, and the tab's two
        /// last squares are not among "the rest": the rainbow ball and the Cutter arrive in the gun, and the campaign
        /// hands out both (#1390). So the lead has to name the cluster, the gun's two have to stand under their own lead,
        /// and the Prism and the Cut have to start inside the campaign's seventy.
        /// </summary>
        [Fact]
        public void TheLeadSpeaksOfTheClusterAndTheCampaignHandsOutBothOfTheGunsBalls()
        {
            LevelSet set = LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));

            Assert.Contains("Most balls in a cluster are ordinary.", Help);
            Assert.Contains("rather than in the cluster", OddBallCopy.GunLead);
            Assert.Equal(new[] { BallKind.Wildcard, BallKind.Cutter },
                OddBallCopy.Entries.Where(entry => entry.InGun).Select(entry => entry.Kind));

            Assert.True(set.PrismFromIndex >= 0 && !set.IsExtra(set.PrismFromIndex),
                "The Prism starts on no campaign level, and Help's rainbow ball says the Prism turns the next ball into one.");
            Assert.True(set.CutLessonIndex >= 0 && !set.IsExtra(set.CutLessonIndex),
                "The Cut is taught on no campaign level, and Help's Cutter is what the Cut turns the next ball into.");
            Assert.True(set.PrismChargesAt(set.PrismFromIndex) > 0);
            Assert.True(set.CutChargesAt(set.CutLessonIndex) > 0);
        }
    }
}
