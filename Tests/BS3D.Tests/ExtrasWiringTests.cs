using System;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// How the Game's sources carry the owner's ruling of 2026-12-19 (#1387) that the Extras' unfinished chapters never count
    /// towards the boards and nothing is sent after they are cleared. The screens and the session that do it cannot be built
    /// without a device, so what a test can hold is the source: the run is marked before the first thing that leaves the machine,
    /// every one of the events that would leave it asks the one mark (<c>KeptOffline</c>), the result page spends no offer of
    /// the boards on such a level, the online client is told which files are off the boards and every client the session starts
    /// is told, and the doors of the session refuse one all the same.
    /// <para>
    /// Each assertion is on a short fragment, whitespace squeezed to one space and comments left out, and on order where order
    /// is the point, so a reformat does not fail one and a line moved to the wrong side of another does. What the rules do when
    /// they run is held where they can be run: <c>CampaignExtrasRulesTests</c>, <c>OnlineOffBoardsTests</c>,
    /// <c>ExtrasCopyTests</c>.
    /// </para>
    /// </summary>
    public class ExtrasWiringTests
    {
        private static string Source(params string[] path) => Squeeze(Repository.Code(path));

        //Every run of white space is one space, so a line break or an indent is never the difference between two spellings
        private static string Squeeze(string code) => Regex.Replace(code, @"\s+", " ");

        private static string Statement(string code, string from, int searchFrom = 0)
        {
            int start = code.IndexOf(from, searchFrom, StringComparison.Ordinal);
            Assert.True(start >= 0, $"The source has no '{from}'");

            int end = code.IndexOf(';', start);
            Assert.True(end > start, $"The statement at '{from}' never ends");
            return code.Substring(start, end - start);
        }

        private static int Count(string code, string fragment)
        {
            int count = 0;
            for (int at = code.IndexOf(fragment, StringComparison.Ordinal); at >= 0; at = code.IndexOf(fragment, at + fragment.Length, StringComparison.Ordinal))
                count++;

            return count;
        }

        [Fact]
        public void The_run_is_marked_off_the_boards_from_the_set_before_the_start_is_counted()
        {
            string session = Source("Game", "Screens", "GameplayScreen.Session.cs");

            int fresh = session.IndexOf("_run = new LevelRun(index);", StringComparison.Ordinal);
            int mark = session.IndexOf("_run.OffTheBoards = Game.IsExtraLevel(index);", StringComparison.Ordinal);
            Assert.True(fresh >= 0, "BuildLevel no longer makes a fresh run");
            Assert.True(mark > fresh, "the run is marked before it is made (the mark would be lost with the old run) or never");

            //Before the install, which reads the run, and before the start is counted
            int install = session.IndexOf("InstallLevel(index);", mark, StringComparison.Ordinal);
            int started = session.IndexOf("Game.Stats?.Started(", StringComparison.Ordinal);
            Assert.True(install > mark, "the mark comes after the install");
            Assert.True(started > mark, "the start is counted before the run is marked");

            //And the start is counted in the file and handed to nothing online for such a level; it is the only one counted
            Assert.Equal(1, Count(session, "Game.Stats?.Started("));
            Assert.Contains("online: !_run.KeptOffline", Statement(session, "Game.Stats?.Started("));
            Assert.Contains("_run.Identity", Statement(session, "Game.Stats?.Started("));
        }

        [Fact]
        public void Every_event_that_would_leave_the_machine_asks_the_one_mark_the_off_the_boards_flag_is_part_of()
        {
            string run = Source("Game", "Screens", "LevelRun.cs");
            string kept = Statement(run, "bool KeptOffline =>");
            Assert.Contains("OffTheBoards", kept);
            Assert.Contains("DebugKindLoaded", kept);
            Assert.Contains("OpenedShort", kept);
            Assert.Contains("OtherPressure", kept);
            Assert.Contains("TestingWind", kept);
            Assert.Contains("SceneryOff", kept);

            //The ending's count, its submission, the abandon's count and the clear sent late
            string rules = Source("Game", "Screens", "GameplayScreen.Rules.cs");
            Assert.Contains("online: !_run.KeptOffline", Statement(rules, "Game.Stats?.Ended("));

            int submit = rules.IndexOf("Game.Online.SubmitEnding(_run.Identity", StringComparison.Ordinal);
            Assert.True(submit > 0, "RecordEnding no longer submits through Game.Online.SubmitEnding");
            Assert.EndsWith("!_run.KeptOffline && ", rules.Substring(0, submit));

            string late = Repository.Body(rules, "internal bool SubmitEndingLate()");
            int guard = late.IndexOf("_run.KeptOffline", StringComparison.Ordinal);
            Assert.True(guard >= 0 && guard < late.IndexOf("Game.Online.SubmitEnding(", StringComparison.Ordinal),
                "a clear sent late is not asked whether the level is on a board");

            string session = Source("Game", "Screens", "GameplayScreen.Session.cs");
            Assert.Contains("online: !_run.KeptOffline", Statement(session, "Game.Stats?.Abandoned("));

            //And the skip a lost attempt's page offers, which the host counts
            Assert.Contains("online: !_gameplayScreen.KeptOffline", Statement(Source("Game", "BS3DGame.Menu.cs"), "_playStats?.Skipped("));
        }

        [Fact]
        public void The_result_hands_the_page_its_level_off_the_boards_and_numbers_it_in_its_own_part()
        {
            string rules = Source("Game", "Screens", "GameplayScreen.Rules.cs");

            Assert.Contains("offTheBoards: _run.OffTheBoards", rules);
            Assert.Contains("levelNumber: Game.LevelNumber(_run.Index)", rules);
            Assert.Contains("blockCount: Game.LevelBlockCount(_run.Index)", rules);

            //No next level where the part ends: the campaign's last level offers none, whatever follows it in the set
            Assert.Contains("bool lastEntry = !Game.HasNextLevel(_run.Index);", rules);
        }

        [Fact]
        public void The_result_page_does_not_offer_the_boards_or_spend_the_sessions_offer_on_a_level_off_the_boards()
        {
            string page = Source("Game", "Screens", "ResultPage.cs");

            //The statement that spends the offer, back to the assignment it belongs to
            int call = page.IndexOf("Game.Online.TakeHint()", StringComparison.Ordinal);
            Assert.True(call >= 0, "the page no longer asks the session for the offer");
            int assign = page.LastIndexOf("_offerOnlineHint =", call, StringComparison.Ordinal);
            Assert.True(assign >= 0, "the offer is not assigned to the page's own flag");
            string offer = page.Substring(assign, call - assign + "Game.Online.TakeHint()".Length);
            Assert.DoesNotContain(";", offer);

            int level = offer.IndexOf("!_result.OffTheBoards", StringComparison.Ordinal);
            int spend = offer.IndexOf("Game.Online.TakeHint()", StringComparison.Ordinal);
            Assert.True(level >= 0 && spend >= 0, $"the offer reads: {offer}");

            //Before the call, since && stops there: TakeHint spends the session's one offer
            Assert.True(level < spend, "the offer is spent before the level is asked about");
            Assert.Equal(1, Count(page, "Game.Online.TakeHint()"));
        }

        [Fact]
        public void The_launch_never_opens_on_the_scene_of_an_unfinished_chapter()
        {
            //The launch scene is drawn from the chapters played (#1371), and an Extras chapter is left out of the draw before
            //it is asked whether it was played (#1387): those chapters are not part of the game, and the launch is its face
            string roll = Squeeze(Repository.Body(Source("Game", "BS3DGame.cs"), "private SceneKind RollMenuScene()"));

            Assert.Contains("if (!IsExtraLevel(first) && Campaign.ChapterHasPreview(first)", roll);
            Assert.Equal(1, Count(roll, "Campaign.ChapterHasPreview("));
        }

        [Fact]
        public void The_online_client_is_told_which_files_are_off_the_boards_once_the_level_set_is_read_and_every_client_it_starts_is()
        {
            string game = Source("Game", "BS3DGame.cs");

            int load = game.IndexOf("LoadLevelSet();", StringComparison.Ordinal);
            int told = game.IndexOf("_online.BoardsKnown(", StringComparison.Ordinal);
            Assert.True(load >= 0, "LoadContent no longer reads the level set");
            Assert.True(told > load, "the client is told before the level set is read, or never");
            Assert.Equal(1, Count(game, "_online.BoardsKnown("));

            //And what it is told: the entries behind the campaign's
            string files = Repository.Body(game, "private HashSet<string> OffBoardFiles()");
            Assert.Contains("_levelSet.CampaignCount", files);
            Assert.Contains("_levelSet.Count", files);

            //The session's clients: the first and every restart of one (a nickname changed, the switch turned) take the same answer
            string online = Source("Game", "Online", "OnlineSession.cs");
            Assert.Equal(2, Count(online, "OnlineScores.Start("));
            for (int at = online.IndexOf("OnlineScores.Start(", StringComparison.Ordinal); at >= 0;
                at = online.IndexOf("OnlineScores.Start(", at + 1, StringComparison.Ordinal))
                Assert.Contains("offBoards: _offBoards.Task", Statement(online, "OnlineScores.Start(", at));

            Assert.Contains("_offBoards.TrySetResult(", Statement(online, "internal void BoardsKnown("));
        }

        [Theory]
        [InlineData("internal int RequestLevelBoard(")]
        [InlineData("internal bool SubmitEnding(")]
        [InlineData("internal void SubmitStats(")]
        public void The_sessions_doors_to_the_service_refuse_a_file_off_the_boards(string signature)
        {
            string online = Source("Game", "Online", "OnlineSession.cs");
            string body = Repository.Body(online, signature);

            Assert.Contains("IsOffBoards(", body);

            //The refusal is the first thing the door does: the statement that asks leaves
            Assert.Contains("return", Statement(body, "IsOffBoards("));
            Assert.StartsWith("{ if (", body);
            Assert.True(body.IndexOf("IsOffBoards(", StringComparison.Ordinal) < body.IndexOf(';', StringComparison.Ordinal), "the door asks only after it has begun to work");
        }

        [Fact]
        public void The_clients_doors_refuse_a_file_off_the_boards_and_its_worker_waits_for_the_answer()
        {
            string scores = Source("Game", "Online", "OnlineScores.cs");

            foreach (string signature in new[] { "internal ScoreSubmission NewSubmission(", "internal void Submit(ScoreSubmission", "internal void SubmitStats(" })
                Assert.Contains("IsOffBoards(", Repository.Body(scores, signature));

            //The wait is before the outbox is read: the first thing the worker does that touches either
            int wait = scores.IndexOf("await _offBoards.WaitAsync(stop);", StringComparison.Ordinal);
            int read = scores.IndexOf("outbox = Enabled ? LoadOutbox()", StringComparison.Ordinal);
            Assert.True(wait > 0 && read > wait, "the worker reads the outbox before it has been told which files are off the boards");
        }

        [Fact]
        public void The_next_level_is_never_the_other_part_and_the_page_offers_the_unfinished_chapters_only_where_a_set_names_some()
        {
            string game = Source("Game", "BS3DGame.cs");
            string advance = Repository.Body(game, "internal void AdvanceLevel()");
            int guard = advance.IndexOf("if (!HasNextLevel(_gameplayScreen.LevelIndex)) return;", StringComparison.Ordinal);
            int build = advance.IndexOf("BuildLevel(_gameplayScreen.LevelIndex + 1)", StringComparison.Ordinal);
            Assert.True(guard >= 0 && build > guard, "AdvanceLevel builds the next entry without asking whether the part has one");

            string menu = Source("Game", "BS3DGame.Menu.cs");
            Assert.Contains("internal bool HasNextLevel(int index) => _levelSet != null && _levelSet.HasNextInPart(index);", menu);
            Assert.Contains("internal bool HasExtraLevels => SetLevelCount > CampaignLevelCount;", menu);

            //The Extras page: the entry is the one use of the copy, guarded by the question, and last before Back
            string page = Source("Game", "Screens", "ExtrasPage.cs");
            Assert.Equal(1, Count(page, "ExtrasCopy.ENTRY"));

            int entry = page.IndexOf("ExtrasCopy.ENTRY", StringComparison.Ordinal);
            int ask = page.LastIndexOf("if (Game.HasExtraLevels)", entry, StringComparison.Ordinal);
            Assert.True(ask >= 0, "the entry is not behind Game.HasExtraLevels");
            Assert.DoesNotContain(";", page.Substring(ask, entry - ask));

            int back = page.IndexOf("\"Back\"", entry, StringComparison.Ordinal);
            Assert.True(back > entry, "the entry stands after Back");

            //Between the entry and Back there is the entry's own statement and Back's, no other: last before Back
            Assert.Equal(1, Count(page.Substring(entry, back - entry), "Widgets.Add("));
        }

        [Fact]
        public void A_session_asks_the_campaign_which_tools_it_holds_and_the_benchmark_what_the_set_grants()
        {
            string powerups = Source("Game", "Screens", "GameplayScreen.Powerups.cs");

            Assert.Contains("_run.Benchmark ? Game.LevelSet?.PrismChargesAt(index) ?? 0 : Game.LevelPrismCharges(index)", powerups);
            Assert.Contains("_run.Benchmark ? Game.LevelSet?.CutChargesAt(index) ?? 0 : Game.LevelCutCharges(index)", powerups);

            string menu = Source("Game", "BS3DGame.Menu.cs");
            Assert.Contains("internal int LevelPrismCharges(int index) => Campaign.PrismChargesAt(index);", menu);
            Assert.Contains("internal int LevelCutCharges(int index) => Campaign.CutChargesAt(index);", menu);
        }
    }
}
