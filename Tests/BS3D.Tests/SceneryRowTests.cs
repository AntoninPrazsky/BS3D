using BS3D.Screens;
using System;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The Settings page's Scenery row (#808) is a dev build's (#1441; the owner, 2026-12-25: a player should never turn the scenery
    /// off, he lowers Quality): a release has no row and draws the scenery whatever the file says, and a level played with the
    /// scenery off in a dev build is kept off the boards. The rules are <see cref="SceneryRow"/>'s and <see cref="LevelRun"/>'s; that
    /// the page and the host ask them is read off their sources, since no test builds a page or a game.
    /// </summary>
    public class SceneryRowTests
    {
        //A tag build's word and a suffixed one's: what BuildVersion.Release holds out of a release (#546)
        private static readonly string[] RELEASES = ["v0.8.0", "v0.9.0-rc1"];

        [Fact]
        public void OnlyADevBuildHasTheRow()
        {
            Assert.True(SceneryRow.Available(null));
            foreach (string release in RELEASES) Assert.False(SceneryRow.Available(release));
        }

        /// <summary>A player who turned the scenery off in a release that had the row gets it back: he has no row to do it with.</summary>
        [Fact]
        public void AReleaseDrawsTheSceneryWhateverIsStored()
        {
            foreach (string release in RELEASES)
                foreach (bool? stored in new bool?[] { null, true, false })
                    Assert.True(SceneryRow.Shown(release, stored), $"{release} with \"scenery\": {stored} stored");
        }

        [Fact]
        public void ADevBuildObeysWhatIsStored()
        {
            Assert.True(SceneryRow.Shown(null, null));
            Assert.True(SceneryRow.Shown(null, true));
            Assert.False(SceneryRow.Shown(null, false));
        }

        /// <summary>
        /// The page draws the row, fills it and answers its scripted verb by the build's own word, and the host's switch refuses in a
        /// release by itself, so a caller that goes round the page changes nothing. What the row is about, <c>SceneryShown</c>, asks
        /// the rule too, and the Quality row's "Custom" asks <c>SceneryShown</c>: a release never says it.
        /// </summary>
        [Fact]
        public void ThePageAndTheHostAskTheBuildsWord()
        {
            string page = Repository.Code("Game", "Screens", "SettingsPage.cs");
            Assert.Matches(@"if \(SceneryRow\.Available\(BuildVersion\.Release\)\)\s*AddCheckRow\(grid, row\+\+, ""Scenery"", Game\.ToggleScenery, out _sceneryCheck\);", page);
            Assert.Single(Regex.Matches(page, @"""Scenery"""));
            Assert.Contains("_sceneryCheck?.Show(Game.SceneryLabel);", page);
            Assert.DoesNotContain("_sceneryCheck.", page);
            Assert.Contains("case \"scenery\" when SceneryRow.Available(BuildVersion.Release):", page);

            string settings = Repository.Code("Game", "BS3DGame.Settings.cs");
            Assert.Matches(@"internal bool SceneryShown =>\s*!PotatoPath && \(Screens\.SceneryRow\.Shown\(BuildVersion\.Release, _settings\.Scenery\) \|\| _benchmarking\);", settings);
            Assert.Matches(@"^\{\s*if \(PotatoPath \|\| !Screens\.SceneryRow\.Available\(BuildVersion\.Release\)\) return;",
                Repository.Body(settings, "internal void ToggleScenery()"));

            Assert.Contains("SceneryShown ? _quality.ToString() : \"Custom\"", Repository.Code("Game", "BS3DGame.Quality.cs"));
        }

        [Fact]
        public void ALevelPlayedWithTheSceneryOffIsKeptOffTheBoards()
        {
            Assert.False(new LevelRun(0).KeptOffline);

            LevelRun run = new(0) { SceneryOff = true };
            Assert.True(run.KeptOffline);
            Assert.Equal("the scenery turned off", run.NotAsDealt);
        }

        /// <summary>
        /// The attempt is marked before its start is counted, which is the first thing that would leave the machine, and again where
        /// the running level's world follows the row. Only for a scenery the row turned off: the Potato path draws none of the
        /// desktop's and keeps its own roofs, and its runs are any other player's.
        /// </summary>
        [Fact]
        public void TheSceneryTurnedOffMarksTheAttemptAtItsStartAndWhileItIsPlayed()
        {
            string session = Repository.Code("Game", "Screens", "GameplayScreen.Session.cs");
            int marked = session.IndexOf("_run.SceneryOff = Game.SceneryTurnedOff;", StringComparison.Ordinal);
            Assert.True(marked >= 0 && marked < session.IndexOf("Game.Stats?.Started(", StringComparison.Ordinal),
                "BuildLevel marks an attempt with the scenery off before it counts its start");

            Assert.Contains("if (Game.SceneryTurnedOff && !LevelOver) _run.SceneryOff = true;",
                Repository.Body(Repository.Code("Game", "Screens", "GameplayScreen.Physics.cs"), "private void FollowSceneChange()"));

            Assert.Contains("internal bool SceneryTurnedOff => !PotatoPath && !SceneryShown;", Repository.Code("Game", "BS3DGame.Settings.cs"));
        }
    }
}
