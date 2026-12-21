using BS3D.Online;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Scoring;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// A level on no board (#1387, the owner's ruling of 2026-12-19: the Extras' unfinished chapters never count towards the
    /// boards and nothing is sent after they are cleared), against the loopback stand-in, the real <see cref="OnlineScores"/>
    /// told which files are off the boards (<c>offBoards</c>, a task, since the game learns it after the client has started).
    /// <list type="bullet">
    /// <item>Nothing about such a file reaches the service or the outbox: the clear's door, a clear handed over all the same and
    /// the play counts' door refuse it, while a file on a board, in the same client, does arrive.</item>
    /// <item>What an older build queued for a level since moved to the Extras (a clear and rows of both batches of play counts)
    /// is dropped when the outbox is read, and the file written back without it, whether or not the service answers.</item>
    /// <item>The worker waits for the answer before it reads the outbox, so nothing queued is sent before the game has said
    /// which files are off the boards.</item>
    /// </list>
    /// Alone, with the other online tests (<see cref="OnlineStatsCollection"/>).
    /// </summary>
    [Collection(OnlineStatsCollection.Name)]
    public sealed class OnlineOffBoardsTests : IDisposable
    {
        private const string HASH = "0123456789abcdef";
        private const string ON_BOARD = "One.json";
        private const string OFF_BOARD = "Extra.json";

        //Fast, as OnlineStatsTests': a batch at least 300 ms after the last, and 250 to 350 ms after a request that names the player
        private static readonly StatsSchedule Fast = new(TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(350));

        private readonly TempDirectory _temp = new();
        private readonly StandIn _server = new();
        private readonly OnlineIdentity _identity = OnlineIdentity.Create("Tester");
        private string Outbox => _temp.File(OnlineScores.OutboxFileName);

        public void Dispose()
        {
            _server.Dispose();
            _temp.Dispose();
        }

        private static Task<IReadOnlySet<string>> Known(params string[] files) =>
            Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(files));

        private OnlineScores Client(Task<IReadOnlySet<string>> offBoards) =>
            OnlineScores.Start(new GameSettings { Online = true, Server = _server.Url }, _identity, Outbox, schedule: Fast, offBoards: offBoards);

        //A clear built by hand, as a caller that did not go through NewSubmission would
        private ScoreSubmission Clear(string file) => new()
        {
            SubmissionId = Guid.NewGuid(),
            PlayerId = _identity.PlayerId,
            Name = _identity.Name,
            Level = new SubmittedLevel { File = file, Hash = HASH },
            RulesVersion = ScoreKeeper.RulesVersion,
            Score = 300,
            Stars = 3,
            ShotsUsed = 4,
            DurationSeconds = 12.5f,
            GameVersion = "test",
        };

        private static LevelPlayCounts Counts(string file, int starts = 1) => new()
        {
            File = file, Hash = HASH, Rules = ScoreKeeper.RulesVersion, Starts = starts, Shots = 4, Seconds = 12.5,
        };

        /// <summary>The outbox an older build left: a clear and a row of play counts in both batches for each of the two files.</summary>
        private void WriteOlderBuildsOutbox()
        {
            OutboxFile file = new()
            {
                Submissions = [Clear(ON_BOARD), Clear(OFF_BOARD)],
                StatsSending = new StatsBatchBody { BatchId = Guid.NewGuid(), Levels = [Counts(ON_BOARD, 2), Counts(OFF_BOARD, 3)] },
                StatsOpen = new StatsBatchBody { Levels = [Counts(ON_BOARD, 5), Counts(OFF_BOARD, 7)] },
            };

            File.WriteAllText(Outbox, JsonSerializer.Serialize(file, new JsonSerializerOptions
            {
                WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            }));

            //The fixture is a file the client reads: both clears and all four rows, in the shape it writes
            OutboxFile read = ReadOutbox();
            Assert.Equal([ON_BOARD, OFF_BOARD], read.Submissions.Select(s => s.Level.File).ToArray());
            Assert.Equal([ON_BOARD, OFF_BOARD], read.StatsSending.Levels.Select(l => l.File).ToArray());
            Assert.Equal([ON_BOARD, OFF_BOARD], read.StatsOpen.Levels.Select(l => l.File).ToArray());
        }

        private OutboxFile ReadOutbox()
        {
            try
            {
                if (!File.Exists(Outbox)) return null;

                using FileStream stream = new(Outbox, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return JsonSerializer.Deserialize<OutboxFile>(stream);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }

        //The file as text, or null when there is none (or one caught mid-swap): what "names nothing" is asked of
        private string OutboxText()
        {
            try
            {
                if (!File.Exists(Outbox)) return null;

                using FileStream stream = new(Outbox, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using StreamReader reader = new(stream);
                return reader.ReadToEnd();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        private List<StandIn.Request> Scores => _server.Requests.Where(r => r.Path == "/v1/scores").ToList();

        private List<StandIn.Request> Stats => _server.Requests.Where(r => r.Path == "/v1/stats").ToList();

        private static string FileOfClear(StandIn.Request request)
        {
            using JsonDocument body = JsonDocument.Parse(request.Body);
            return body.RootElement.GetProperty("level").GetProperty("file").GetString();
        }

        private static List<(string File, int Starts)> RowsOf(StandIn.Request request)
        {
            using JsonDocument body = JsonDocument.Parse(request.Body);
            return body.RootElement.GetProperty("levels").EnumerateArray()
                .Select(row => (row.GetProperty("file").GetString(), row.GetProperty("starts").GetInt32())).ToList();
        }

        private static bool Finished(Task worker)
        {
            try { worker.Wait(TimeSpan.FromSeconds(20)); } catch (AggregateException) { }
            return worker.IsCompleted;
        }

        private static void Stop(OnlineScores client) => Assert.True(Finished(client.Stop()), "the worker stopped");

        private static bool Within(Func<bool> condition, double seconds = 20)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                if (condition()) return true;
                Thread.Sleep(20);
            }
            return condition();
        }

        [Fact]
        public void A_level_on_no_board_leads_to_no_request_and_nothing_in_the_outbox_while_a_level_on_a_board_does()
        {
            OnlineScores client = Client(Known(OFF_BOARD));

            //The clear's door: nothing is made for it, where a file on a board gets its submission
            Assert.Null(client.NewSubmission(new LevelIdentity(OFF_BOARD, HASH), 300, 3, 4, 12.5f));
            Assert.NotNull(client.NewSubmission(new LevelIdentity(ON_BOARD, HASH), 300, 3, 4, 12.5f));

            //A clear for it built by hand and handed over all the same, and its play counts
            client.Submit(Clear(OFF_BOARD));
            client.SubmitStats(Counts(OFF_BOARD));

            //The same, in the same client, for the file that is on a board: a client that sent nothing at all would pass the rest
            client.Submit(client.NewSubmission(new LevelIdentity(ON_BOARD, HASH), 300, 3, 4, 12.5f));
            client.SubmitStats(Counts(ON_BOARD));

            Assert.True(Within(() => Scores.Count == 1 && Stats.Count == 1), "the level on a board was sent: its clear and its counts");

            //Longer than the stats' quiet and interval, so a row or a clear held back for the other would have gone by now
            Thread.Sleep(1000);
            Stop(client);

            Assert.Equal([ON_BOARD], Scores.Select(FileOfClear).ToArray());
            Assert.Equal(new[] { (ON_BOARD, 1) }, Stats.SelectMany(RowsOf).ToArray());

            string outbox = OutboxText();
            Assert.True(outbox == null || !outbox.Contains(OFF_BOARD), "the outbox names a level that is on no board");
        }

        [Fact]
        public void Leftovers_of_an_older_build_for_a_level_on_no_board_are_dropped_and_only_the_other_levels_are_sent()
        {
            WriteOlderBuildsOutbox();
            OnlineScores client = Client(Known(OFF_BOARD));

            //The sending batch, then the open one an interval later: two requests of counts, one clear
            Assert.True(Within(() => Scores.Count == 1 && Stats.Count == 2), "the level on a board was sent: its clear and both batches");
            Thread.Sleep(1000);
            Stop(client);

            Assert.Equal([ON_BOARD], Scores.Select(FileOfClear).ToArray());
            Assert.Equal(new[] { (ON_BOARD, 2), (ON_BOARD, 5) }, Stats.SelectMany(RowsOf).ToArray());
            Assert.DoesNotContain(_server.Requests, request => request.Body.Contains(OFF_BOARD));

            string outbox = OutboxText();
            Assert.True(outbox == null || !outbox.Contains(OFF_BOARD), "the file still names a level that is on no board");
        }

        [Fact]
        public void The_leftovers_are_gone_from_the_file_at_once_with_the_service_away_and_the_rest_is_kept()
        {
            //The service answers nobody: what stays in the outbox is what was not dropped
            for (int i = 0; i < 50; i++)
            {
                _server.ScoreAnswers.Enqueue((503, null));
                _server.StatsAnswers.Enqueue((503, null));
            }

            WriteOlderBuildsOutbox();
            OnlineScores client = Client(Known(OFF_BOARD));

            Assert.True(Within(() => ReadOutbox() is { Submissions.Count: 1 } && OutboxText() is { } text && !text.Contains(OFF_BOARD)),
                "the file was written back without the level that is on no board");
            Thread.Sleep(800);
            Stop(client);

            OutboxFile kept = ReadOutbox();
            Assert.Equal([ON_BOARD], kept.Submissions.Select(s => s.Level.File).ToArray());
            Assert.Equal([ON_BOARD], kept.StatsSending.Levels.Select(l => l.File).ToArray());
            Assert.Equal([ON_BOARD], kept.StatsOpen.Levels.Select(l => l.File).ToArray());
            Assert.DoesNotContain(OFF_BOARD, OutboxText());

            //Whatever the service was asked, it was asked nothing about the file that is on no board
            Assert.DoesNotContain(_server.Requests, request => request.Body.Contains(OFF_BOARD));
        }

        [Fact]
        public void The_worker_waits_for_the_game_to_say_which_files_are_on_no_board_before_it_reads_the_outbox()
        {
            WriteOlderBuildsOutbox();
            TaskCompletionSource<IReadOnlySet<string>> said = new();
            OnlineScores client = Client(said.Task);

            //Not said yet: the clears wait where they are, for the better part of a second
            Thread.Sleep(700);
            Assert.Empty(_server.Requests);

            //Said: the one on a board goes, the other never does
            said.TrySetResult(new HashSet<string> { OFF_BOARD });
            Assert.True(Within(() => Scores.Count == 1), "the clear for a level on a board went once the game had said");
            Thread.Sleep(700);
            Stop(client);

            Assert.Equal([ON_BOARD], Scores.Select(FileOfClear).ToArray());
            Assert.DoesNotContain(_server.Requests, request => request.Body.Contains(OFF_BOARD));
        }

        [Fact]
        public void A_client_stopped_before_the_game_has_said_ends_and_leaves_the_outbox_as_it_found_it()
        {
            WriteOlderBuildsOutbox();
            string before = File.ReadAllText(Outbox);

            OnlineScores client = Client(new TaskCompletionSource<IReadOnlySet<string>>().Task);
            Thread.Sleep(300);
            Stop(client);

            Assert.Empty(_server.Requests);
            Assert.Equal(before, File.ReadAllText(Outbox));
        }
    }
}
