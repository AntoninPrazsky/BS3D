using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Scoring;
using Prazsky.Core.Tools;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace BS3D.Online
{
    /// <summary>
    /// The game's side of the online score boards (#546, the decisions and the contract in #542): every cleared
    /// level of the campaign (never of the Extras' unfinished chapters, #1387) goes to the score service, <b>off the
    /// frame</b>, and <b>survives the service being away</b> — and
    /// since #548 the player's two requests of it besides, a new nickname and the removal of everything they sent.
    /// <para>
    /// <b>Every submission is written to <c>Outbox.json</c> before it is sent</b>, and leaves it only when the
    /// service has answered for it. So there is one path, not two: a clear is appended and the outbox is
    /// drained from its head, in order, stopping at the first submission that gets no answer. A game that
    /// crashes or is closed mid-send has lost nothing — the entry is on disk and goes again at the next start,
    /// and the service's idempotence on the submission id makes that resend harmless. The drain runs at start
    /// and after each clear, which is what #546 asks for and all it asks for: there is no retry timer, so a Pi
    /// that is off costs one failed request per clear, not a request a second. The one exception to the order is a clear
    /// held for a board the service does not know yet (#1045, <see cref="DrainAsync"/>): it goes after every clear never
    /// held, and once a start of the game.
    /// </para>
    /// <para>
    /// <b>What an answer means is decided by its status, and the one judgment in it is which refusals are
    /// final.</b> A 2xx carrying the service's JSON is delivered. A 408, a 429, a 5xx, a timeout and no network
    /// at all are not the submission's fault, so it stays. Any other 4xx <b>carrying the service's JSON reason</b>
    /// is the service saying no for good — an unknown level, a score over the ceiling, a wrong token — and
    /// resending it for ever would only block every clear queued behind it, so it is dropped and <b>logged</b>: a
    /// 422 here means the game and the service disagree about a level, which is a thing somebody has to go and
    /// look at. An answer that is not the service's is no answer, whatever its status: a 2xx without its JSON (a
    /// captive portal answering everything with its login page), because a hotel's Wi-Fi must not eat a clear,
    /// and a 4xx without its reason (#691), because the first evening on the public hostname a stale DNS record
    /// sent seven clears to a web host that answered each one 404, and every one was dropped.
    /// </para>
    /// <para>
    /// <b>Nothing of this runs on the frame.</b> One worker task owns the outbox, the file and the
    /// <see cref="HttpClient"/>; the frame hands it a submission through a queue and takes answers back through
    /// another, drained once a frame by <see cref="TryTakeAnswer"/> and <see cref="TryTakeNotice"/> — no
    /// <c>Wait()</c>, no <c>Result</c>, and no allocation when there is nothing to take, which is every frame but a
    /// handful. Even the outbox's file is written by the worker.
    /// </para>
    /// <para>
    /// <b>Two answers are decided once, at start</b> (<see cref="Start"/>), and they are not the same question.
    /// <see cref="CanReachServer"/>: this install holds an identity and a server resolves — the one
    /// <c>Settings.json</c> names, or, for a build that came out of a release and only for one, the built-in
    /// <see cref="DefaultServer"/>. <see cref="Enabled"/>: that, and the player has turned online scores on. Only an
    /// enabled client submits or drains the outbox; a client that merely reaches the server still carries a
    /// rename and a removal, because a player who switched the boards off must still be able to take their name
    /// off them (#548). A local build with no server named reaches nothing, so a developer's runs never land on
    /// the public boards by accident. Whatever it decides, it says so in one <c>[online]</c> line.
    /// </para>
    /// <para>
    /// <b>A client is replaced, never reconfigured</b>: a settings change (#548) stops this one and starts another
    /// with <see cref="Start"/>, handing it this one's worker to wait for, so two workers are never on the outbox
    /// at once.
    /// </para>
    /// <para>
    /// <b>The play counts go through the same outbox and worker (#709), on a schedule of their own</b>: each change the
    /// game counts is merged into one open batch in <c>Outbox.json</c>, which is frozen under a fresh batch id and sent to
    /// <c>POST /v1/stats</c> <b>never in the same step as a request that names the player</b> — by the worker's own timer,
    /// at least <see cref="StatsSchedule.Interval"/> after the last batch and a random few minutes
    /// (<see cref="StatsSchedule.QuietMin"/> to <see cref="StatsSchedule.QuietMax"/>) after the worker's start and after every
    /// clear, rename, removal or board request — and <b>without the token, the id, the nickname or the version</b>, on a
    /// client and a connection of their own (<c>User-Agent: BS3D</c>, <c>Connection: close</c>). So a batch neither
    /// arrives beside the clear it came with nor shares its connection. One frozen batch at a time: it is sent again,
    /// unchanged, until the service answers for it, while new counts gather in the open one. A service without the
    /// endpoint answers a bare 404, which is no answer (#691): the batch stays, and costs one request an interval. A
    /// client started with online scores off drops whatever counts are queued (<see cref="DropQueuedStats"/>): consent
    /// withdrawn means nothing queued goes out later.
    /// </para>
    /// </summary>
    internal sealed class OnlineScores : IDisposable
    {
        /// <summary>
        /// The score service a <b>release</b> build submits to when <c>Settings.json</c> names none: the Raspberry
        /// Pi's service behind its Cloudflare Tunnel (BS3D-API#2), on the owner's domain since 2026-10-01. HTTPS ends
        /// at Cloudflare's edge; the Pi itself listens on loopback only. A local build still submits only to a server
        /// its settings name, so a developer's runs never land here by accident.
        /// </summary>
        internal const string DefaultServer = "https://scores.winphonew.eu/";

        internal const string OutboxFileName = "Outbox.json";
        internal const string OutboxBackupSuffix = ".bak";

        /// <summary>
        /// Submissions the outbox holds at most; past it the oldest go, held ones first (#1045). Two hundred clears is weeks of
        /// play with the service away, and a file that could grow without bound is a file that eventually does.
        /// </summary>
        internal const int OutboxCapacity = 200;

        /// <summary>
        /// How many starts of the game a clear held for a board the service does not know (#1045, <see cref="IsHeldForBoard"/>) is
        /// tried before it is dropped. A release's ceiling table is loaded on the service the day it is published, so a clear
        /// still unknown after this many starts is on a board the service will never know (a build whose levels no release
        /// carries), and every start it was tried cost a request of the player's per-minute allowance.
        /// </summary>
        internal const int MaxHolds = 5;

        /// <summary>How long one request may take, connecting included, before it counts as no answer.</summary>
        internal static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// The most of a response the client reads (#572). Every answer of contract v1 is a few hundred bytes and a
        /// board page of ten rows about a kilobyte; anything past this is not the service, and a larger body is
        /// a failed request rather than memory spent on it.
        /// </summary>
        internal const int MaxResponseBytes = 64 * 1024;

        /// <summary>
        /// How long <see cref="Dispose"/> gives the worker to finish (#572) — enough for it to write a clear handed
        /// to it in the game's last second into the outbox, never long enough to hold the window open on a request.
        /// </summary>
        internal static readonly TimeSpan DisposeWait = TimeSpan.FromMilliseconds(500);

        /// <summary>The most boards one batch carries, as the service takes them (<c>Scores:StatsMaxLevels</c>); the rest wait for the next.</summary>
        internal const int StatsMaxLevels = 200;

        private static readonly JsonSerializerOptions RequestJson = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        private static readonly JsonSerializerOptions OutboxJson = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>
        /// Whether clears go anywhere this run: the player turned it on and <see cref="CanReachServer"/>. Decided
        /// once, in <see cref="Start"/>.
        /// </summary>
        internal bool Enabled { get; }

        /// <summary>
        /// Whether a request can be sent at all — an identity and a server — which is what a rename and a removal
        /// need, whether or not the player has the boards switched on (#548).
        /// </summary>
        internal bool CanReachServer { get; }

        /// <summary>The server this client talks to, or null when none resolves.</summary>
        internal Uri Server { get; }

        private readonly OnlineIdentity _identity;
        private readonly string _outboxPath;
        private readonly HttpClient _http;

        /// <summary>The play counts' own client (#709): its own connection pool, no version in its User-Agent, no token.</summary>
        private readonly HttpClient _statsHttp;

        /// <summary>The player's switch as this client was started with it: off drops the queued counts (#709).</summary>
        private readonly bool _consent;

        private readonly StatsSchedule _schedule;
        private readonly Task _previous;
        private readonly Task _worker;

        /// <summary>
        /// The files that are on <b>no board</b> (#1387): the levels of the Extras' unfinished chapters, which are no part of
        /// the game. The owner's ruling of 2026-12-19: they never count towards the boards and nothing is sent for them. A
        /// task because the game learns it after this client has started (it reads the level set in LoadContent, the
        /// client starts in the constructor): <b>the worker waits for it before it reads the outbox</b>, so a clear or a
        /// row of play counts an older build queued for a level since moved to the Extras is dropped there and never sent.
        /// <para>
        /// The session marks its own run and hands nothing over for such a level (<c>LevelRun.OffTheBoards</c>); the doors
        /// here refuse one all the same (<see cref="IsOffBoards"/>), so that a caller added later is not the one place the
        /// rule does not hold.
        /// </para>
        /// </summary>
        private readonly Task<IReadOnlySet<string>> _offBoards;

        private static readonly IReadOnlySet<string> EveryFileOnABoard = new HashSet<string>();

        /// <summary>
        /// Whether <paramref name="file"/> is a level on no board (<see cref="_offBoards"/>). False until the game has said
        /// which are, which is before any level can be played.
        /// </summary>
        internal bool IsOffBoards(string file) =>
            file != null && _offBoards.IsCompletedSuccessfully && _offBoards.Result.Contains(file);

        private readonly ConcurrentQueue<ScoreSubmission> _incoming = new();
        private readonly ConcurrentQueue<LevelPlayCounts> _incomingStats = new();
        private readonly ConcurrentQueue<OnlineAnswer> _answers = new();
        private readonly ConcurrentQueue<OnlineNotice> _notices = new();
        private readonly ConcurrentQueue<BoardRequest> _boardRequests = new();
        private readonly ConcurrentQueue<BoardReply> _boardReplies = new();
        private readonly ConcurrentQueue<SummaryRequest> _summaryRequests = new();
        private readonly ConcurrentQueue<SummaryReply> _summaryReplies = new();
        private readonly ConcurrentQueue<RankingRequest> _rankingRequests = new();
        private readonly ConcurrentQueue<RankingReply> _rankingReplies = new();
        private readonly SemaphoreSlim _wake = new(0);
        private readonly CancellationTokenSource _stop = new();

        private volatile bool _removalRequested;
        private string _pendingRename;
        private volatile bool _faulted;

        /// <summary>
        /// The nickname as it stands now — the worker's own copy, so it never reads the <see cref="OnlineIdentity"/>
        /// the frame writes (#572). Set at start, by <see cref="RequestRename"/> and by the service's own form of it;
        /// read and swapped only through <see cref="Volatile"/> and <see cref="Interlocked"/>.
        /// </summary>
        private string _name;

        //The play counts' two batches (#709), the worker's alone: the one frozen and on its way, sent unchanged until the
        //service answers for it, and the open one new counts are merged into. Both are in Outbox.json.
        private StatsBatchBody _statsSending;
        private StatsBatchBody _statsOpen;

        //The clears held for a board the service does not know (#1045), the worker's alone: how many starts each has been held
        //(in Outbox.json, OutboxFile.Held), and the ones held since this start, which are not tried again before the next
        private Dictionary<Guid, int> _holds = new();
        private readonly HashSet<Guid> _heldThisStart = new();

        //The play counts' schedule (#709), the worker's alone, on Stopwatch timestamps: when a batch was last sent (none
        //yet: _statsTried false), and the earliest the next may go, a random quiet after the last request that names the player
        private bool _statsTried;
        private long _statsTriedAt;
        private long _statsNotBefore;

        private OnlineScores(bool on, Uri server, OnlineIdentity identity, string outboxPath, Task previous, StatsSchedule schedule,
            Task<IReadOnlySet<string>> offBoards)
        {
            Server = server;
            _identity = identity;
            _outboxPath = outboxPath;
            _previous = previous ?? Task.CompletedTask;
            _offBoards = offBoards ?? Task.FromResult(EveryFileOnABoard);
            _consent = on;
            _schedule = schedule ?? StatsSchedule.Default;

            _name = identity?.Name;

            CanReachServer = server != null && identity != null;
            Enabled = on && CanReachServer;

            //No worker, but the chain still holds: whoever replaces this one waits for the worker before it. With the
            //switch off, the one thing to do is drop the counts queued while it was on (#709), after that worker
            if (!CanReachServer)
            {
                _worker = on ? _previous : Task.Run(DropQueuedStatsAfterPreviousAsync);
                return;
            }

            _http = NewClient($"BS3D/{BuildVersion.Name}");

            //Its own pool, so a batch never rides the connection a clear just went over, and no version: nothing in it says
            //which build sent it (#709)
            _statsHttp = NewClient("BS3D");

            //Its own task for the whole run: it waits on the semaphore between requests, so it costs nothing idle
            _worker = Task.Run(RunAsync);
        }

        private static HttpClient NewClient(string userAgent)
        {
            HttpClient client = new(new SocketsHttpHandler
            {
                ConnectTimeout = RequestTimeout,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            })
            {
                //Each request carries its own deadline (SendAsync), so the client's own never fires
                Timeout = Timeout.InfiniteTimeSpan,
                MaxResponseContentBufferSize = MaxResponseBytes,
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            return client;
        }

        /// <summary>
        /// Decides whether this run submits, and whether it can reach a server at all, and says so. No I/O: the
        /// identity is the caller's, read once at start (and changed only by the settings page, #548).
        /// </summary>
        /// <param name="previous">The worker of the client this one replaces, which is waited for before this
        /// one touches the outbox — see <see cref="Stop"/>.</param>
        /// <param name="schedule">When the play counts may go (#709); the game's own unless a test names one.</param>
        /// <param name="offBoards">The files on no board (#1387), once the game knows them: the worker waits for it. None
        /// when not given.</param>
        internal static OnlineScores Start(GameSettings settings, OnlineIdentity identity, string outboxPath, Task previous = null,
            StatsSchedule schedule = null, Task<IReadOnlySet<string>> offBoards = null)
        {
            bool usable = identity != null && identity.IsUsable;
            bool resolved = TryResolveServer(settings, out Uri server, out string serverProblem, out bool named);

            bool on = settings.Online == true;

            if (!on)
                Console.WriteLine("[online] Off: online scores are "
                    + (settings.Online == null ? "not decided yet (the first-launch nickname question has not been answered)"
                        : "turned off in the settings")
                    + (usable && resolved ? $" (a rename or a removal still reaches {server})" : ""));
            else if (!usable)
                Console.WriteLine("[online] Off: turned on, but Online.json holds no usable identity (id, token and nickname)");
            else if (!resolved)
                Console.WriteLine($"[online] Off: {serverProblem}");
            else
                Console.WriteLine($"[online] On: submitting to {server} as '{identity.Name}' (player {identity.PlayerId.ToString()[..8]}),"
                    + $" game {BuildVersion.Name}, rules v{ScoreKeeper.RulesVersion}"
                    + (named ? ", server named by the settings" : ", the built-in server"));

            return new OnlineScores(on, resolved ? server : null, usable ? identity : null, outboxPath, previous, schedule, offBoards);
        }

        /// <summary>
        /// A cleared level, ready to hand to <see cref="Submit"/>: stamped with this install's identity, a fresh
        /// submission id and this build's version. Null when this run submits nowhere. The name it carries is only
        /// the name at the clear: it is stamped again with the name as it stands when it is sent (#572), see
        /// <see cref="DrainAsync"/>.
        /// </summary>
        internal ScoreSubmission NewSubmission(LevelIdentity level, int score, int stars, int shotsUsed, float seconds)
        {
            if (!Enabled || level == null || IsOffBoards(level.File)) return null;

            return new ScoreSubmission
            {
                SubmissionId = Guid.NewGuid(),
                PlayerId = _identity.PlayerId,
                Name = _identity.Name,
                Level = new SubmittedLevel { File = level.File, Hash = level.Hash },
                RulesVersion = ScoreKeeper.RulesVersion,
                Score = score,
                Stars = stars,
                ShotsUsed = shotsUsed,
                DurationSeconds = MathF.Round(seconds, 2),
                GameVersion = BuildVersion.Name,
            };
        }

        /// <summary>
        /// Hands a clear to the worker, which writes it to the outbox and drains. Returns at once: a queue and a
        /// semaphore, and nothing on this thread touches the disk or the network.
        /// </summary>
        internal void Submit(ScoreSubmission submission)
        {
            if (!Enabled || submission == null || IsOffBoards(submission.Level?.File)) return;

            _incoming.Enqueue(submission);
            _wake.Release();
        }

        /// <summary>
        /// Hands one change of the play counts to the worker (#709), which merges it into the open batch on disk and sends
        /// nothing for it then: the batch goes on its own timer. Returns at once. Only for an enabled client: with online
        /// scores off, nothing of the counts leaves the machine. <see cref="LevelPlayCounts.StartsToFirstClear"/> stays on
        /// the machine too: it counts starts made before the player turned online scores on.
        /// </summary>
        internal void SubmitStats(LevelPlayCounts change)
        {
            if (!Enabled || change == null || IsOffBoards(change.File)) return;

            LevelPlayCounts sent = change.Copy();
            sent.StartsToFirstClear = 0;
            _incomingStats.Enqueue(sent);
            _wake.Release();
        }

        /// <summary>
        /// Asks the service to forget this player (#548) — <c>DELETE /v1/players/{id}</c>, and on success the outbox
        /// with it, so nothing queued can put the name back. The answer comes back as a notice: removed, or failed
        /// with the reason, and then nothing was removed anywhere.
        /// </summary>
        internal void RequestRemoval()
        {
            if (!CanReachServer) return;

            _removalRequested = true;
            _wake.Release();
        }

        /// <summary>
        /// Tells the service the player's new nickname (#548) — <c>PUT /v1/players/{id}</c>. Best effort: a rename
        /// that gets no answer is not queued, because every submission carries the name as it stands when it is
        /// sent, clears queued under the old name included (#572).
        /// </summary>
        internal void RequestRename(string name)
        {
            if (!CanReachServer || string.IsNullOrEmpty(name)) return;

            Volatile.Write(ref _name, name);
            Interlocked.Exchange(ref _pendingRename, name);
            _wake.Release();
        }

        /// <summary>
        /// Asks for one page of a board (#547) — <c>GET /v1/boards/{file}</c>, no token: the boards are public. Only
        /// for an enabled client, because the boards are the opted-in player's to see. The page comes back through
        /// <see cref="TryTakeBoard"/> under the request's ticket.
        /// </summary>
        internal void RequestBoard(BoardRequest request)
        {
            if (!Enabled) return;

            _boardRequests.Enqueue(request);
            _wake.Release();
        }

        /// <summary>The next board page the worker fetched, if any. Allocates nothing when there is none.</summary>
        internal bool TryTakeBoard(out BoardReply reply) => _boardReplies.TryDequeue(out reply);

        /// <summary>
        /// Asks for the summary of every board (#685) — <c>GET /v1/boards</c>, no token, like a board. Only for an enabled
        /// client. The answer comes back through <see cref="TryTakeSummary"/> under the request's ticket.
        /// </summary>
        internal void RequestSummary(SummaryRequest request)
        {
            if (!Enabled) return;

            _summaryRequests.Enqueue(request);
            _wake.Release();
        }

        /// <summary>The next summary the worker fetched, if any. Allocates nothing when there is none.</summary>
        internal bool TryTakeSummary(out SummaryReply reply) => _summaryReplies.TryDequeue(out reply);

        /// <summary>
        /// Asks for a page of the players' ranking (#827) - <c>GET /v1/ranking</c>, no token, like a board. Only for an enabled
        /// client. The answer comes back through <see cref="TryTakeRanking"/> under the request's ticket.
        /// </summary>
        internal void RequestRanking(RankingRequest request)
        {
            if (!Enabled) return;

            _rankingRequests.Enqueue(request);
            _wake.Release();
        }

        /// <summary>The next ranking page the worker fetched, if any. Allocates nothing when there is none.</summary>
        internal bool TryTakeRanking(out RankingReply reply) => _rankingReplies.TryDequeue(out reply);

        /// <summary>The next answer the worker has for the frame, if any. Allocates nothing when there is none.</summary>
        internal bool TryTakeAnswer(out OnlineAnswer answer) => _answers.TryDequeue(out answer);

        /// <summary>The next notice about the player's own requests (#548), if any. Allocates nothing when there is none.</summary>
        internal bool TryTakeNotice(out OnlineNotice notice) => _notices.TryDequeue(out notice);

        /// <summary>
        /// Whether the worker ended on something it did not expect (#572) — outside any one request or step, since
        /// each of those catches its own. Whatever it had been handed is in the outbox; the frame replaces the client
        /// once a session (<c>OnlineSession.Update</c>), because a worker that is gone reads no queue.
        /// </summary>
        internal bool Faulted => _faulted;

        /// <summary>
        /// Stops the worker without waiting for it, and returns it — to be handed to the client that replaces this
        /// one, which waits for it before it reads the outbox. Whatever was in flight is still in the outbox and
        /// goes again.
        /// </summary>
        internal Task Stop()
        {
            _stop.Cancel();
            return _worker;
        }

        /// <summary>
        /// Stops the worker and gives it <see cref="DisposeWait"/> to finish (#572): a clear handed over in the last
        /// second is then in the outbox rather than in memory. A request in flight is cancelled, not waited for — it
        /// is in the outbox already and goes again at the next start.
        /// </summary>
        public void Dispose()
        {
            Task worker = Stop();

            try
            {
                worker?.Wait(DisposeWait);
            }
            catch (AggregateException)
            {
                //RunAsync catches its own; a predecessor's failure was its own to log
            }
        }

        /// <summary>
        /// What online scores send and what the service keeps (#548), as a short labelled list (#868): what is sent, where,
        /// what the server adds, how to delete it, and the play counts — on the settings page and on the About page, from
        /// here, so the two cannot drift apart. Each line is a label and what it says, which the pages set as two columns
        /// (<c>MenuPage.FactList</c>, #1034), the label drawn as it is written here, a capital and then lower case (#1154).
        /// <b>It must stay exactly true of <see cref="ScoreSubmission"/> and of the
        /// service's audit row (#544)</b>: change one, change this in the same commit, the way the documents are held to
        /// the code. It says everything the sentence it replaced said, the unfinished attempt (#716) and the play counts
        /// (#709, <see cref="StatsBatchBody"/>, the service's <c>play_stats</c>) included: only what the code guarantees of
        /// those, that they are sent and stored without the player's id or name, which is also why a removal cannot find
        /// them. And the benchmark's result (#988, <see cref="OnlineBenchmarks"/>), which a run started with online scores on
        /// sends, they being its consent (#1041). <b>The public privacy page says the same in its own
        /// words</b> (<c>PRIVACY.md</c>, the website's <c>/privacy/</c>, #1392), and <c>PrivacyPageTests</c> fails until a
        /// line reworded or added here is matched there.
        /// </summary>
        /// <param name="settings">The settings, for the server's name.</param>
        /// <param name="phone">Whether the page calls the machine a phone (<c>MenuPage.PhoneWords</c>): the benchmark's line names
        /// the specification of the machine it runs on.</param>
        internal static (string Label, string Text)[] PrivacyList(GameSettings settings, bool phone)
        {
            string host = TryResolveServer(settings, out Uri server, out _, out _) ? server.Authority : "the score server";

            return new[]
            {
                ("Sent", "With online scores on, for each campaign level you clear, and your best attempt at one you have not cleared "
                    + "yet: your nickname, a random player id, the level, its score, stars, shots, time and the game’s version."),
                ("Where", $"{host}."),
                ("Added there", "When it arrived and a hashed network address."),
                ("Delete", "Remove scores deletes all of it."),
                ("Play counts", "Each campaign level’s starts, retries, clears, losses, quits, skips, shots and time go there too, sent and "
                    + "stored without your id or name, so Remove scores cannot find them."),
                ("Benchmark", "The benchmark (Extras) runs only with online scores on, and a finished one sends its figures and "
                    + (phone ? "your phone’s" : "your computer’s") + " specification there too, without your id or name."),
            };
        }

        /// <summary>
        /// Where the list above is said in full (#1392): the website's privacy page, which is the repository's
        /// <c>PRIVACY.md</c> rendered, as an address a player can read off the screen and type. The Settings page sets it as
        /// one more line under the list, a link (<see cref="Screens.PageLinks.Privacy"/>, #1399) with
        /// <see cref="PrivacyPageLabel"/> beside it; About's aside stays the six lines.
        /// <c>PrivacyPageTests</c> holds it to the site's own address and to the page's permalink.
        /// </summary>
        internal const string PrivacyPage = "bs3d.winphonew.eu/privacy";

        /// <summary>The label <see cref="PrivacyPage"/> stands beside, written as the list's labels are.</summary>
        internal const string PrivacyPageLabel = "In full";

        #region The worker

        private async Task RunAsync()
        {
            CancellationToken stop = _stop.Token;

            //The client this one replaced must be off the outbox before this one reads it
            try
            {
                await _previous;
            }
            catch (Exception)
            {
                //Its own failure was its own to log
            }

            List<ScoreSubmission> outbox = null;
            bool removed = false;

            try
            {
                //Nothing is read or sent before the game has said which files are on no board (#1387): the outbox may hold
                //what an older build queued for a level that has since moved to the Extras
                await _offBoards.WaitAsync(stop);

                //Consent withdrawn (#709): the counts queued while it was on never go
                if (!_consent) DropQueuedStats();

                outbox = Enabled ? LoadOutbox() : new List<ScoreSubmission>();

                if (outbox.Count > 0)
                    Console.WriteLine($"[online] {outbox.Count} clear(s) waiting in the outbox from an earlier run; sending");

                //The play counts wait a random quiet from the start, as from every request that names the player (#709)
                QuietStats();

                if (Enabled) await DrainAsync(outbox, stop);

                while (!stop.IsCancellationRequested)
                {
                    //The play counts' timer (#709): the wait runs out only when a batch is due, and then the step sends that
                    //batch and nothing else
                    if (!await _wake.WaitAsync(StatsWait(), stop))
                    {
                        try
                        {
                            await StatsStepAsync(outbox, stop);
                        }
                        catch (Exception e) when (!stop.IsCancellationRequested)
                        {
                            Console.WriteLine($"[online] A step of the play counts failed: {e.GetType().Name}: {e.Message}; kept in the outbox");
                        }

                        continue;
                    }

                    //A wake for the play counts alone (#709) puts them on disk and makes no request: a level's start does
                    //not retry a clear stuck behind a server that is away, nor send the counts. A wake for anything else
                    //that comes meanwhile has its own count on the semaphore, so it is not lost by this.
                    if (Enabled && !_incomingStats.IsEmpty && _incoming.IsEmpty && _boardRequests.IsEmpty && _summaryRequests.IsEmpty
                        && !_removalRequested && Volatile.Read(ref _pendingRename) == null)
                    {
                        try
                        {
                            TakeIncoming(outbox);
                        }
                        catch (Exception e) when (!stop.IsCancellationRequested)
                        {
                            Console.WriteLine($"[online] A step of the play counts failed: {e.GetType().Name}: {e.Message}; kept in memory");
                        }

                        continue;
                    }

                    //⚠ One step at a time, each caught (#572): the requests catch their own failures, and anything
                    //else nobody foresaw costs this one step, never the worker. A worker that ended here used to leave
                    //Submit queueing clears nothing read or wrote, every one of them lost at exit.
                    try
                    {
                        //Before anything queued is sent: a removal must not be overtaken by a clear that puts the name back
                        if (_removalRequested)
                        {
                            if (await RemoveAsync(outbox, stop))
                            {
                                removed = true;
                                return;
                            }

                            _removalRequested = false;
                            continue;
                        }

                        string rename = Interlocked.Exchange(ref _pendingRename, null);
                        if (rename != null) await RenameAsync(rename, stop);

                        if (!Enabled) continue;

                        //On disk before the boards are fetched, which can be several requests (#572)
                        TakeIncoming(outbox);

                        //Before the outbox: a board the player is looking at is worth more than a clear that can wait
                        while (_boardRequests.TryDequeue(out BoardRequest board))
                            _boardReplies.Enqueue(await FetchBoardAsync(board, stop));

                        while (_summaryRequests.TryDequeue(out SummaryRequest summary))
                            _summaryReplies.Enqueue(await FetchSummaryAsync(summary, stop));

                        while (_rankingRequests.TryDequeue(out RankingRequest ranking))
                            _rankingReplies.Enqueue(await FetchRankingAsync(ranking, stop));

                        await DrainAsync(outbox, stop);
                    }
                    catch (Exception e) when (!stop.IsCancellationRequested)
                    {
                        if (_removalRequested)
                        {
                            _removalRequested = false;
                            _notices.Enqueue(new OnlineNotice(OnlineNoticeKind.RemoveFailed, "interrupted"));
                        }

                        Console.WriteLine($"[online] A step of the submitter failed: {e.GetType().Name}: {e.Message};"
                            + $" {outbox.Count} clear(s) kept in the outbox");

                        //Nobody waits on a page for an answer that will now not come
                        foreach (ScoreSubmission waiting in outbox)
                            _answers.Enqueue(new OnlineAnswer(waiting.SubmissionId, OnlineOutcome.Offline));
                    }
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                //Replaced or closing; the outbox is on disk as it stands
            }
            catch (Exception e)
            {
                //The one thing this must never do is take the game down with it. The frame restarts it once (#572).
                _faulted = true;
                Console.WriteLine($"[online] The submitter stopped: {e.GetType().Name}: {e.Message}");
            }
            finally
            {
                //Whatever ended the worker, a clear handed to it and not yet on disk goes there now (#572) — the
                //outbox is what a game closed or replaced mid-send is promised to have kept. Not after a removal:
                //that player's clears are exactly what the removal was for.
                if (Enabled && !removed)
                {
                    try
                    {
                        outbox ??= LoadOutbox();
                        TakeIncoming(outbox);
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"[online] Could not keep the last clear(s) in the outbox: {e.GetType().Name}: {e.Message}");
                    }
                }

                _http?.Dispose();
                _statsHttp?.Dispose();
            }
        }

        /// <summary>
        /// Moves every clear the frame has handed over into the outbox, and every change of the play counts into the open
        /// batch (#709), and the outbox onto disk if anything came — <b>before</b> the first byte of any of them goes out;
        /// see the class doc. Past <see cref="OutboxCapacity"/> the oldest clears go.
        /// </summary>
        private void TakeIncoming(List<ScoreSubmission> outbox)
        {
            bool counted = false;
            while (_incomingStats.TryDequeue(out LevelPlayCounts change))
            {
                _statsOpen ??= new StatsBatchBody();
                LevelPlayCounts row = _statsOpen.Levels.Find(level => level.SameBoard(change));
                if (row != null) row.Add(change);
                else _statsOpen.Levels.Add(change);
                counted = true;
            }

            bool added = false;
            while (_incoming.TryDequeue(out ScoreSubmission submission))
            {
                //A queued unfinished attempt is superseded by anything newer on its board (#716): a better attempt -
                //the only kind the frame hands over - or a clear, which hides it on the service anyway. Safe here,
                //because only this worker touches the outbox and never while a send of its head is in flight.
                for (int i = outbox.Count - 1; i >= 0; i--)
                {
                    if (outbox[i].Stars != 0 || !SameBoard(outbox[i], submission)) continue;

                    Console.WriteLine($"[online] {Describe(outbox[i])}: superseded in the outbox by a newer one; dropped");
                    _holds.Remove(outbox[i].SubmissionId);
                    outbox.RemoveAt(i);
                }

                outbox.Add(submission);
                added = true;
            }

            if (!added && !counted) return;

            if (outbox.Count > OutboxCapacity)
            {
                //The held ones first, oldest first (#1045): a clear on a board the service does not know is the one least likely
                //ever to land, so a full outbox never drops a clear that would go for one that may not
                int dropped = outbox.Count - OutboxCapacity, heldDropped = 0;
                for (int i = 0; i < outbox.Count && heldDropped < dropped;)
                {
                    if (_holds.Remove(outbox[i].SubmissionId))
                    {
                        outbox.RemoveAt(i);
                        heldDropped++;
                    }
                    else i++;
                }

                outbox.RemoveRange(0, dropped - heldDropped);
                Console.WriteLine($"[online] The outbox is full ({OutboxCapacity}); dropped the {dropped} oldest clear(s)"
                    + (heldDropped > 0 ? $", {heldDropped} of them held for a board the service does not know" : string.Empty));
            }

            SaveOutbox(outbox);
        }

        /// <summary>The service's reason for a board no ceiling table of its own names (BS3D-API's <c>Reasons.UnknownBoard</c>).</summary>
        internal const string UnknownBoardReason = "unknown-board";

        /// <summary>
        /// Whether a refusal is the service not knowing the board <b>yet</b> (#1045): an <see cref="UnknownBoardReason"/> for a clear
        /// made under this build's own scoring rules (<see cref="ScoreKeeper.RulesVersion"/>). A release that bumps the rules sends
        /// every clear on boards the service learns only when its new ceiling table is loaded, and until then every one of them
        /// was refused as unknown, dropped and lost. Held, they go at the first start after it is loaded (<see cref="DrainAsync"/>,
        /// at most <see cref="MaxHolds"/> starts). A clear of older rules on a board the
        /// service does not know is refused for good, as before: the tables of every release stay loaded, so that board will
        /// never be known.
        /// </summary>
        internal static bool IsHeldForBoard(ScoreSubmission submission, ScoreAnswerBody refusal) =>
            submission != null && submission.RulesVersion == ScoreKeeper.RulesVersion
            && string.Equals(refusal?.Reason, UnknownBoardReason, StringComparison.Ordinal);

        /// <summary>Two submissions by one player to one board (#716).</summary>
        private static bool SameBoard(ScoreSubmission a, ScoreSubmission b) =>
            a.PlayerId == b.PlayerId && a.RulesVersion == b.RulesVersion
            && a.Level?.File == b.Level?.File && a.Level?.Hash == b.Level?.Hash;

        /// <summary>
        /// Sends from the head of the outbox until it is empty or a submission gets no answer. A delivered or a
        /// finally refused one leaves the file there and then; the first unanswered one stops the drain with it
        /// and everything behind it still queued, in order, and every one of those is reported offline. Each step
        /// first takes whatever clears were handed over meanwhile onto disk (#572), so a clear made during a slow
        /// drain is kept at once rather than when the drain is done.
        /// <para>
        /// <b>A submission goes under the name as it stands when it is sent</b>, not the name at the clear (#572):
        /// the nickname is the player's, not the clear's, and a clear queued offline under an old name must neither
        /// put that name back on the service nor, through the answer's normalized form, into <c>Online.json</c>.
        /// </para>
        /// <para>
        /// <b>A clear of this build's rules on a board the service does not know yet is held, not dropped</b> (#1045,
        /// <see cref="IsHeldForBoard"/>), and <b>tried once a start of the game</b>, after every clear that was never held: the
        /// service counts each one against the player's allowance of submissions a minute, so a held clear tried again at every
        /// drain (a drain follows every clear, and every board the High Scores page asks for) would use the allowance up and
        /// make a fresh clear behind it wait as if the service were away. A clear held <see cref="MaxHolds"/> starts is
        /// dropped: the service has had its release's table that long, so its board is one the service will never know. That
        /// is what a release with new scoring rules meets until the service loads its ceiling table.
        /// </para>
        /// </summary>
        private async Task DrainAsync(List<ScoreSubmission> outbox, CancellationToken stop)
        {
            while (true)
            {
                TakeIncoming(outbox);
                if (outbox.Count == 0) return;

                ScoreSubmission submission = NextToSend(outbox);
                if (submission == null)
                {
                    Console.WriteLine($"[online] {outbox.Count} clear(s) held for boards the service does not know yet,"
                        + " waiting for the next start");
                    return;
                }

                //Queued under an identity this install no longer holds: its token is gone with it, so the service
                //would refuse it anyway. "Remove scores" wipes the outbox with the identity (#548); this is the
                //hand-edited or half-removed case.
                if (submission.PlayerId != _identity.PlayerId)
                {
                    Console.WriteLine($"[online] {Describe(submission)}: queued for another player id; dropped");
                    Forget(outbox, submission);
                    continue;
                }

                string sent = Volatile.Read(ref _name);
                submission.Name = sent;

                Delivery delivery = await SendAsync(HttpMethod.Post, "v1/scores",
                    JsonSerializer.Serialize(submission, RequestJson), stop);

                switch (delivery.Kind)
                {
                    case DeliveryKind.Delivered:
                        Forget(outbox, submission);
                        _answers.Enqueue(new OnlineAnswer(submission.SubmissionId, OnlineOutcome.Accepted, delivery.Body));
                        NoticeNormalizedName(delivery.Body, sent);
                        Console.WriteLine($"[online] {Describe(submission)}: {delivery.Status} {RankText(delivery.Body)}");
                        break;

                    case DeliveryKind.Refused when IsHeldForBoard(submission, delivery.Body):
                        //A board the service has not loaded yet (#1045): kept for the next start, or dropped after MaxHolds of them
                        int holds = _holds.GetValueOrDefault(submission.SubmissionId) + 1;
                        _heldThisStart.Add(submission.SubmissionId);

                        if (holds >= MaxHolds)
                        {
                            Forget(outbox, submission);
                            _answers.Enqueue(new OnlineAnswer(submission.SubmissionId, OnlineOutcome.Refused, delivery.Body));
                            Console.WriteLine($"[online] {Describe(submission)}: {delivery.Status} ({delivery.Body.Reason}) — dropped;"
                                + $" the service has not known rules v{submission.RulesVersion} of this board for {holds} starts");
                            break;
                        }

                        _holds[submission.SubmissionId] = holds;
                        SaveOutbox(outbox);
                        _answers.Enqueue(new OnlineAnswer(submission.SubmissionId, OnlineOutcome.Held, delivery.Body));
                        Console.WriteLine($"[online] {Describe(submission)}: {delivery.Status} ({delivery.Body.Reason}) — held"
                            + $" ({holds} of {MaxHolds} starts); the service does not know rules v{submission.RulesVersion} of this board yet");
                        break;

                    case DeliveryKind.Refused:
                        Forget(outbox, submission);
                        _answers.Enqueue(new OnlineAnswer(submission.SubmissionId, OnlineOutcome.Refused, delivery.Body));
                        NoticeRefusedName(delivery.Body);
                        Console.WriteLine($"[online] {Describe(submission)}: REFUSED {delivery.Status}"
                            + (string.IsNullOrEmpty(delivery.Body?.Reason) ? "" : $" ({delivery.Body.Reason})")
                            + " — dropped; the game and the service disagree about this submission");
                        break;

                    default:
                        Console.WriteLine($"[online] {Describe(submission)}: no answer ({delivery.Problem}) — kept,"
                            + $" {outbox.Count} clear(s) waiting for the next start or the next clear");

                        //Not the ones held this start: their answer was given, and they are not tried again before the next
                        foreach (ScoreSubmission waiting in outbox)
                            if (!_heldThisStart.Contains(waiting.SubmissionId))
                                _answers.Enqueue(new OnlineAnswer(waiting.SubmissionId, OnlineOutcome.Offline));
                        return;
                }
            }
        }

        /// <summary>
        /// The clear a drain sends next (#1045): the oldest one the service has never held, else the oldest held one not tried
        /// since this start, else none - every clear still queued is held until the next start. Fresh clears first, so a held
        /// one never spends the allowance a clear the service knows would need.
        /// </summary>
        private ScoreSubmission NextToSend(List<ScoreSubmission> outbox)
        {
            ScoreSubmission held = null;
            foreach (ScoreSubmission waiting in outbox)
            {
                if (!_holds.ContainsKey(waiting.SubmissionId)) return waiting;
                if (held == null && !_heldThisStart.Contains(waiting.SubmissionId)) held = waiting;
            }

            return held;
        }

        /// <summary>A clear out of the outbox for good, its hold count with it, and the outbox on disk.</summary>
        private void Forget(List<ScoreSubmission> outbox, ScoreSubmission submission)
        {
            outbox.Remove(submission);
            _holds.Remove(submission.SubmissionId);
            SaveOutbox(outbox);
        }

        /// <summary>
        /// Pushes the play counts' earliest moment to a random <see cref="StatsSchedule.QuietMin"/> to
        /// <see cref="StatsSchedule.QuietMax"/> from now (#709): called at the worker's start, before every request that
        /// names the player, and after the ones <see cref="SendAsync"/> makes (a clear, a rename, a removal), so a batch never
        /// goes beside one, nor at a moment that points at one, however long a clear was in flight.
        /// </summary>
        private void QuietStats()
        {
            TimeSpan quiet = _schedule.QuietMin + (_schedule.QuietMax - _schedule.QuietMin) * Random.Shared.NextDouble();
            long until = Stopwatch.GetTimestamp() + (long)(quiet.TotalSeconds * Stopwatch.Frequency);
            if (until > _statsNotBefore) _statsNotBefore = until;
        }

        /// <summary>
        /// How long until a batch of play counts is due (#709): never while there is none to send, else the later of the
        /// quiet after the last request that names the player and <see cref="StatsSchedule.Interval"/> after the last batch.
        /// </summary>
        private TimeSpan StatsWait()
        {
            if (!Enabled || (_statsSending == null && (_statsOpen == null || _statsOpen.Levels.Count == 0))) return Timeout.InfiniteTimeSpan;

            long now = Stopwatch.GetTimestamp();
            TimeSpan quiet = _statsNotBefore > now ? Stopwatch.GetElapsedTime(now, _statsNotBefore) : TimeSpan.Zero;
            TimeSpan interval = _statsTried ? _schedule.Interval - Stopwatch.GetElapsedTime(_statsTriedAt, now) : TimeSpan.Zero;

            TimeSpan wait = quiet > interval ? quiet : interval;
            if (wait <= TimeSpan.Zero) return TimeSpan.Zero;
            return wait.TotalMilliseconds >= int.MaxValue ? TimeSpan.FromMilliseconds(int.MaxValue - 1) : wait;
        }

        /// <summary>The timer's step (#709): the counts on disk, and a batch sent when one is due and nothing else.</summary>
        private async Task StatsStepAsync(List<ScoreSubmission> outbox, CancellationToken stop)
        {
            TakeIncoming(outbox);
            if (StatsWait() != TimeSpan.Zero) return;

            _statsTried = true;
            _statsTriedAt = Stopwatch.GetTimestamp();
            await SendStatsAsync(outbox, stop);
        }

        /// <summary>
        /// One batch of play counts to <c>POST /v1/stats</c> (#709) on the counts' own client and a connection of its own,
        /// <b>without the token</b>: the request names no player and no build.
        /// With no batch on its way, the open one is frozen first under a fresh id (its first <see cref="StatsMaxLevels"/>
        /// boards; the rest stay open), and written to the outbox before the first byte goes, so a resend is the same batch
        /// and the service's idempotence on the id counts it once. Delivered or refused for good, it leaves the outbox; no
        /// answer keeps it, unchanged, for the next time the counts are due.
        /// </summary>
        private async Task SendStatsAsync(List<ScoreSubmission> outbox, CancellationToken stop)
        {
            if (_statsSending == null)
            {
                if (_statsOpen == null || _statsOpen.Levels.Count == 0) return;

                int taken = Math.Min(StatsMaxLevels, _statsOpen.Levels.Count);
                _statsSending = new StatsBatchBody { BatchId = Guid.NewGuid(), Levels = _statsOpen.Levels.GetRange(0, taken) };
                _statsOpen.Levels.RemoveRange(0, taken);
                if (_statsOpen.Levels.Count == 0) _statsOpen = null;

                SaveOutbox(outbox);
            }

            StatsBatchBody batch = _statsSending;
            Delivery delivery = await SendAsync(HttpMethod.Post, "v1/stats", JsonSerializer.Serialize(batch, RequestJson), stop,
                anonymous: true);

            string what = $"Play counts {batch.BatchId?.ToString()[..8]} ({batch.Levels.Count} level(s))";
            switch (delivery.Kind)
            {
                case DeliveryKind.Delivered:
                    _statsSending = null;
                    SaveOutbox(outbox);
                    Console.WriteLine($"[online] {what}: {delivery.Status} delivered");
                    break;

                case DeliveryKind.Refused:
                    _statsSending = null;
                    SaveOutbox(outbox);
                    Console.WriteLine($"[online] {what}: REFUSED {delivery.Status} ({delivery.Body?.Reason}) — dropped");
                    break;

                default:
                    Console.WriteLine($"[online] {what}: no answer ({delivery.Problem}) — kept for the next time they are due");
                    break;
            }
        }

        /// <summary>
        /// The player's "Remove scores" (#548). A 2xx is removed; so is the service's own 404, a player it has never
        /// heard of — nothing of theirs is there to remove. Only then does the outbox go, file and all; on anything
        /// else nothing is touched, so the player can try again and still holds the token that proves the scores are
        /// theirs. <b>A 404 from anything but the service is not that answer</b> (#691): a web host behind a stale DNS
        /// record answers 404 to everything, and taking it for "removed" would delete the identity, the one proof the
        /// scores on the service are this player's, while every one of them is still there.
        /// </summary>
        /// <returns>Whether the removal happened, which ends this worker: the identity it sends under is gone.</returns>
        private async Task<bool> RemoveAsync(List<ScoreSubmission> outbox, CancellationToken stop)
        {
            Delivery delivery = await SendAsync(HttpMethod.Delete, $"v1/players/{_identity.PlayerId}", null, stop,
                acceptWithoutBody: true);

            bool removed = delivery.Kind == DeliveryKind.Delivered
                || (delivery.Kind == DeliveryKind.Refused && delivery.Status == (int)HttpStatusCode.NotFound);

            if (!removed)
            {
                string problem = delivery.Kind == DeliveryKind.Refused ? $"the server refused ({delivery.Status})" : delivery.Problem;
                Console.WriteLine($"[online] Removal of player {_identity.PlayerId.ToString()[..8]}: NOT done ({problem}); nothing was removed");
                _notices.Enqueue(new OnlineNotice(OnlineNoticeKind.RemoveFailed, problem));
                return false;
            }

            outbox.Clear();
            _holds.Clear();
            _statsSending = _statsOpen = null;
            DeleteQuietly(_outboxPath);
            DeleteQuietly(_outboxPath + OutboxBackupSuffix);

            Console.WriteLine($"[online] Removal of player {_identity.PlayerId.ToString()[..8]}: {delivery.Status}, removed from {Server.Authority};"
                + " the outbox is gone with it");
            _notices.Enqueue(new OnlineNotice(OnlineNoticeKind.Removed, Server.Authority));
            return true;
        }

        /// <summary>
        /// The player's new nickname (#548). The service's own form of it comes back and is written back; a 422 is
        /// the service refusing the name, which the settings page shows rather than swallows. Anything else is
        /// logged and left: the next clear carries the name regardless.
        /// </summary>
        private async Task RenameAsync(string name, CancellationToken stop)
        {
            Delivery delivery = await SendAsync(HttpMethod.Put, $"v1/players/{_identity.PlayerId}",
                JsonSerializer.Serialize(new PlayerNameBody { Name = name }, RequestJson), stop, acceptWithoutBody: true);

            switch (delivery.Kind)
            {
                case DeliveryKind.Delivered:
                    Console.WriteLine($"[online] Renamed to '{delivery.Body?.Name ?? name}': {delivery.Status}");
                    NoticeNormalizedName(delivery.Body, name);
                    break;

                case DeliveryKind.Refused when delivery.Status == (int)HttpStatusCode.NotFound:
                    Console.WriteLine($"[online] Rename to '{name}': not on the server yet; the name goes with the next clear");
                    break;

                case DeliveryKind.Refused:
                    Console.WriteLine($"[online] Rename to '{name}': REFUSED {delivery.Status} ({delivery.Body?.Reason ?? "no reason given"})");
                    _notices.Enqueue(new OnlineNotice(OnlineNoticeKind.NameRefused, delivery.Body?.Reason ?? $"refused ({delivery.Status})"));
                    break;

                default:
                    Console.WriteLine($"[online] Rename to '{name}': no answer ({delivery.Problem}); the name goes with the next clear");
                    break;
            }
        }

        /// <summary>
        /// One board page. A failure is a reply with its reason, never an exception: a board is a nicety — and any
        /// failure, not only the network's (#572). A page that does come is sanitized here, off the frame, before
        /// the frame draws it (<see cref="SanitizeBoard"/>).
        /// </summary>
        private async Task<BoardReply> FetchBoardAsync(BoardRequest r, CancellationToken stop)
        {
            using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
            deadline.CancelAfter(RequestTimeout);
            QuietStats();

            try
            {
                //Whole numbers and a Guid only, which no culture writes differently
                string query = $"v1/boards/{Uri.EscapeDataString(r.File)}?hash={Uri.EscapeDataString(r.Hash)}&rules={r.Rules}"
                    + $"&period={(r.AllTime ? "all" : "month")}&limit={r.Limit}&offset={r.Offset}"
                    + (r.Player is Guid p ? $"&player={p}" : "");

                using HttpResponseMessage response = await _http.GetAsync(new Uri(Server, query), deadline.Token);
                string text = await response.Content.ReadAsStringAsync(deadline.Token);

                if (!response.IsSuccessStatusCode)
                    return new BoardReply(r.Ticket, null, $"{(int)response.StatusCode} {response.ReasonPhrase}");

                BoardPageBody page = response.Content.Headers.ContentType?.MediaType == "application/json"
                    ? JsonSerializer.Deserialize<BoardPageBody>(text, RequestJson)
                    : null;

                return page != null
                    ? new BoardReply(r.Ticket, SanitizeBoard(page, r.Limit), null)
                    : new BoardReply(r.Ticket, null, "not the service's answer");
            }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested)
            {
                return new BoardReply(r.Ticket, null, $"nothing within {RequestTimeout.TotalSeconds:0} s");
            }
            catch (Exception e) when (!stop.IsCancellationRequested)
            {
                //Not only the network's and the JSON's: an invalid charset in a Content-Type (a captive portal, a
                //proxy) throws InvalidOperationException out of ReadAsStringAsync, and that ended the worker (#572)
                return new BoardReply(r.Ticket, null, $"{e.GetType().Name}: {e.Message}");
            }
        }

        /// <summary>
        /// The summary of every board (#685), failing as a board does — a reply with its reason, never an exception. A 404
        /// or 405 is a service without the summary (older than BS3D-API#7), which the page tells apart from no answer.
        /// </summary>
        private async Task<SummaryReply> FetchSummaryAsync(SummaryRequest r, CancellationToken stop)
        {
            using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
            deadline.CancelAfter(RequestTimeout);

            QuietStats();

            try
            {
                string query = $"v1/boards?period={(r.AllTime ? "all" : "month")}" + (r.Player is Guid p ? $"&player={p}" : "");

                using HttpResponseMessage response = await _http.GetAsync(new Uri(Server, query), deadline.Token);
                string text = await response.Content.ReadAsStringAsync(deadline.Token);
                int status = (int)response.StatusCode;

                if (status == (int)HttpStatusCode.NotFound || status == (int)HttpStatusCode.MethodNotAllowed)
                    return new SummaryReply(r.Ticket, null, $"{status} {response.ReasonPhrase}", NotOffered: true);

                if (!response.IsSuccessStatusCode)
                    return new SummaryReply(r.Ticket, null, $"{status} {response.ReasonPhrase}", NotOffered: false);

                BoardsSummaryBody summary = response.Content.Headers.ContentType?.MediaType == "application/json"
                    ? JsonSerializer.Deserialize<BoardsSummaryBody>(text, RequestJson)
                    : null;

                return summary != null
                    ? new SummaryReply(r.Ticket, SanitizeSummary(summary), null, NotOffered: false)
                    : new SummaryReply(r.Ticket, null, "not the service's answer", NotOffered: false);
            }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested)
            {
                return new SummaryReply(r.Ticket, null, $"nothing within {RequestTimeout.TotalSeconds:0} s", NotOffered: false);
            }
            catch (Exception e) when (!stop.IsCancellationRequested)
            {
                return new SummaryReply(r.Ticket, null, $"{e.GetType().Name}: {e.Message}", NotOffered: false);
            }
        }

        /// <summary>
        /// A summary made safe for the frame (#685), on <see cref="SanitizeBoard"/>'s terms: no null board, no board without
        /// its key, no negative count or rank, stars in range, names and keys cut and cleaned, and no more boards than
        /// <see cref="MaxSummaryBoards"/> - a service that answered with a million would otherwise be a million rows.
        /// </summary>
        internal static BoardsSummaryBody SanitizeSummary(BoardsSummaryBody summary)
        {
            summary.Boards ??= new List<BoardSummaryBody>();
            summary.Boards.RemoveAll(b => b == null || string.IsNullOrEmpty(b.File) || string.IsNullOrEmpty(b.Hash) || b.Top == null);
            if (summary.Boards.Count > MaxSummaryBoards) summary.Boards.RemoveRange(MaxSummaryBoards, summary.Boards.Count - MaxSummaryBoards);

            foreach (BoardSummaryBody board in summary.Boards)
            {
                board.File = CleanText(board.File, 64);
                board.Hash = CleanText(board.Hash, 64);
                board.Total = Math.Max(0, board.Total);
                board.Top.Rank = 1;
                board.Top.Score = Math.Max(0, board.Top.Score);
                board.Top.Stars = Math.Clamp(board.Top.Stars, 0, StarRating.MAX);
                board.Top.Name = CleanText(board.Top.Name, Nickname.MaxLength);

                if (board.Me != null)
                {
                    board.Me.Rank = Math.Max(0, board.Me.Rank);
                    board.Me.Score = Math.Max(0, board.Me.Score);
                    board.Me.Stars = Math.Clamp(board.Me.Stars, 0, StarRating.MAX);
                }
            }

            summary.Period = CleanText(summary.Period, 16);
            summary.Month = CleanText(summary.Month, 16);
            return summary;
        }

        /// <summary>The most boards a summary may carry into the frame: several times the campaign, every version of it.</summary>
        internal const int MaxSummaryBoards = 2000;

        /// <summary>
        /// A page of the players' ranking (#827), failing as a board does: a reply with its reason, never an exception. A 404
        /// or 405 is a service without the ranking (older than BS3D-API v0.1.35), which the page tells apart from no answer.
        /// </summary>
        private async Task<RankingReply> FetchRankingAsync(RankingRequest r, CancellationToken stop)
        {
            using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
            deadline.CancelAfter(RequestTimeout);

            QuietStats();

            try
            {
                string query = FormattableString.Invariant(
                    $"v1/ranking?period={(r.AllTime ? "all" : "month")}&rules={r.Rules}&limit={r.Limit}&offset={r.Offset}")
                    + (r.Player is Guid p ? $"&player={p}" : "");

                using HttpResponseMessage response = await _http.GetAsync(new Uri(Server, query), deadline.Token);
                string text = await response.Content.ReadAsStringAsync(deadline.Token);
                int status = (int)response.StatusCode;

                if (status == (int)HttpStatusCode.NotFound || status == (int)HttpStatusCode.MethodNotAllowed)
                    return new RankingReply(r.Ticket, null, $"{status} {response.ReasonPhrase}", NotOffered: true);

                if (!response.IsSuccessStatusCode)
                    return new RankingReply(r.Ticket, null, $"{status} {response.ReasonPhrase}", NotOffered: false);

                RankingPageBody page = response.Content.Headers.ContentType?.MediaType == "application/json"
                    ? JsonSerializer.Deserialize<RankingPageBody>(text, RequestJson)
                    : null;

                return page != null
                    ? new RankingReply(r.Ticket, SanitizeRanking(page, r.Limit), null, NotOffered: false)
                    : new RankingReply(r.Ticket, null, "not the service's answer", NotOffered: false);
            }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested)
            {
                return new RankingReply(r.Ticket, null, $"nothing within {RequestTimeout.TotalSeconds:0} s", NotOffered: false);
            }
            catch (Exception e) when (!stop.IsCancellationRequested)
            {
                return new RankingReply(r.Ticket, null, $"{e.GetType().Name}: {e.Message}", NotOffered: false);
            }
        }

        /// <summary>
        /// A ranking page made safe for the frame (#827), on <see cref="SanitizeBoard"/>'s terms: no null entry, no more entries
        /// than were asked for, no negative rank, count or figure, names cleaned and cut.
        /// </summary>
        internal static RankingPageBody SanitizeRanking(RankingPageBody page, int limit)
        {
            page.Entries ??= new List<RankingEntryBody>();
            page.Entries.RemoveAll(entry => entry == null);
            if (limit > 0 && page.Entries.Count > limit) page.Entries.RemoveRange(limit, page.Entries.Count - limit);

            foreach (RankingEntryBody entry in page.Entries)
            {
                entry.Rank = Math.Max(0, entry.Rank);
                entry.Levels = Math.Max(0, entry.Levels);
                entry.Stars = Math.Max(0, entry.Stars);
                entry.Score = Math.Max(0, entry.Score);
                entry.Name = CleanText(entry.Name, Nickname.MaxLength);
            }

            page.Total = Math.Max(0, page.Total);
            page.Period = CleanText(page.Period, 16);
            page.Month = CleanText(page.Month, 16);

            if (page.Me != null)
            {
                page.Me.Rank = Math.Max(0, page.Me.Rank);
                page.Me.Levels = Math.Max(0, page.Me.Levels);
                page.Me.Stars = Math.Max(0, page.Me.Stars);
                page.Me.Score = Math.Max(0, page.Me.Score);
            }

            return page;
        }

        /// <summary>
        /// The service's form of the name it was sent, <paramref name="sent"/>, written back only when it is a
        /// different name and still the one this install goes by (#572): a clear queued under an old name, or an
        /// answer to a send a rename has since overtaken, must not put the old name back. The check and the swap are
        /// one step, so a rename landing meanwhile wins; the notice carries <paramref name="sent"/> too, so the frame
        /// makes the same check against a rename it made after the worker's.
        /// </summary>
        private void NoticeNormalizedName(ScoreAnswerBody body, string sent)
        {
            string normalized = body?.Name;
            if (normalized == null || sent == null || normalized == sent) return;

            if (Interlocked.CompareExchange(ref _name, normalized, sent) == sent)
                _notices.Enqueue(new OnlineNotice(OnlineNoticeKind.NameNormalized, normalized, sent));
        }

        private void NoticeRefusedName(ScoreAnswerBody body)
        {
            if (body?.Reason != null && body.Reason.Contains("name", StringComparison.OrdinalIgnoreCase))
                _notices.Enqueue(new OnlineNotice(OnlineNoticeKind.NameRefused, body.Reason));
        }

        /// <param name="acceptWithoutBody">For a DELETE or a PUT: a 2xx is a delivery even with no JSON (a 204).
        /// A POST's 2xx must carry the service's answer — see the class doc on captive portals.</param>
        /// <param name="anonymous">The play counts (#709): sent on their own client without the token, closing its connection
        /// after it. Every other request names the player and pushes the counts' quiet (<see cref="QuietStats"/>).</param>
        private async Task<Delivery> SendAsync(HttpMethod method, string path, string json, CancellationToken stop,
            bool acceptWithoutBody = false, bool anonymous = false)
        {
            using HttpRequestMessage request = new(method, new Uri(Server, path));
            if (anonymous) request.Headers.ConnectionClose = true;
            else
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _identity.Token);
                QuietStats();
            }
            if (json != null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
            deadline.CancelAfter(RequestTimeout);

            try
            {
                using HttpResponseMessage response = await (anonymous ? _statsHttp : _http).SendAsync(request, deadline.Token);
                int status = (int)response.StatusCode;
                string text = await response.Content.ReadAsStringAsync(deadline.Token);
                ScoreAnswerBody body = SanitizeAnswer(TryParseAnswer(response, text));

                if (status >= 200 && status < 300)
                {
                    bool answered = body?.Accepted != null || (acceptWithoutBody && (body != null || text.Length == 0));
                    return answered
                        ? new Delivery(DeliveryKind.Delivered, status, body)
                        : new Delivery(DeliveryKind.NoAnswer, status, problem: $"{status} without the service's answer (a captive portal?)");
                }

                if (status == (int)HttpStatusCode.RequestTimeout || status == (int)HttpStatusCode.TooManyRequests || status >= 500)
                    return new Delivery(DeliveryKind.NoAnswer, status, problem: $"{status} {response.ReasonPhrase}");

                //#691: a refusal is final only when it is the SERVICE refusing, and every refusal it makes carries its
                //JSON reason. A 4xx without one came from something else on the way - a stale DNS record still naming
                //another host (the first evening on the public hostname lost seven clears to a web host's 404), a
                //captive portal, a proxy, a parked domain - and must not eat a clear any more than a portal's 200 may
                if (string.IsNullOrEmpty(body?.Reason))
                    return new Delivery(DeliveryKind.NoAnswer, status,
                        problem: $"{status} from {ServerName(response)} without the service's answer (not the score service?)");

                return new Delivery(DeliveryKind.Refused, status, body);
            }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested)
            {
                return new Delivery(DeliveryKind.NoAnswer, 0, problem: $"nothing within {RequestTimeout.TotalSeconds:0} s");
            }
            catch (HttpRequestException e)
            {
                return new Delivery(DeliveryKind.NoAnswer, 0, problem: e.Message);
            }
            catch (Exception e) when (!stop.IsCancellationRequested)
            {
                //Anything else a request can throw — an invalid charset in a Content-Type is InvalidOperationException
                //out of ReadAsStringAsync — is no answer too, and the submission stays (#572)
                return new Delivery(DeliveryKind.NoAnswer, 0, problem: $"{e.GetType().Name}: {e.Message}");
            }
            finally
            {
                //And again once the request is over, so the quiet runs from the END of a request that names the player as
                //well as from its start: a slow one (a first connection, a far server) would otherwise spend the quiet in
                //flight, and the counts could leave a moment after the service took the clear. Seen on a CI runner, where
                //the test's 250 ms quiet was spent before the score arrived and the batch followed it by 44 ms
                if (!anonymous) QuietStats();
            }
        }

        /// <summary>
        /// A board page made safe to draw (#572): the frame reads it without a check, so nothing the service sends
        /// may reach it unshaped. <c>"entries": null</c> overwrote the list's initializer and was a
        /// <c>NullReferenceException</c> on the frame; the page is cut to the rows asked for; ranks, totals and
        /// scores are not negative, stars stay in the rating's range, and a name is cut to what a nickname may be
        /// with its control and formatting characters (a right-to-left override among them) gone. <b>Other players'
        /// names are not held to <see cref="Nickname"/>'s letters</b>: the service takes any letter, and the boards
        /// draw names in Inter, which carries Cyrillic and Greek (#547).
        /// </summary>
        internal static BoardPageBody SanitizeBoard(BoardPageBody page, int limit)
        {
            page.Entries ??= new List<BoardEntryBody>();
            page.Entries.RemoveAll(entry => entry == null);
            if (limit > 0 && page.Entries.Count > limit) page.Entries.RemoveRange(limit, page.Entries.Count - limit);

            foreach (BoardEntryBody entry in page.Entries)
            {
                entry.Rank = Math.Max(0, entry.Rank);
                entry.Score = Math.Max(0, entry.Score);
                entry.Stars = Math.Clamp(entry.Stars, 0, StarRating.MAX);
                entry.Name = CleanText(entry.Name, Nickname.MaxLength);
            }

            page.Total = Math.Max(0, page.Total);
            page.Period = CleanText(page.Period, 16);
            page.Month = CleanText(page.Month, 16);

            if (page.Me != null)
            {
                page.Me.Rank = Math.Max(0, page.Me.Rank);
                page.Me.Score = Math.Max(0, page.Me.Score);
                page.Me.Stars = Math.Clamp(page.Me.Stars, 0, StarRating.MAX);
            }

            return page;
        }

        /// <summary>
        /// An answer made safe for the frame (#572). Ranks and totals are not negative, the refusal's reason — shown
        /// on the settings page when it is about the name — is cut and cleaned, and the normalized name is kept
        /// <b>only when <see cref="Nickname.TryNormalize"/> accepts it as it stands</b>: it is written into
        /// <c>Online.json</c> and set in Anton, which draws no Cyrillic, so a name the service normalized outside
        /// the drawable letters would be the blank button <see cref="Nickname"/> exists to prevent. Refused, the
        /// player's own name stays.
        /// </summary>
        internal static ScoreAnswerBody SanitizeAnswer(ScoreAnswerBody body)
        {
            if (body == null) return null;

            ClampRank(body.Month);
            ClampRank(body.AllTime);
            body.Reason = CleanText(body.Reason, MaxReasonLength);

            if (body.Name != null && (!Nickname.TryNormalize(body.Name, out string name, out _) || name != body.Name))
            {
                Console.WriteLine($"[online] The service's form of the nickname, '{CleanText(body.Name, MaxReasonLength)}',"
                    + " is not one this game can show; keeping the player's own");
                body.Name = null;
            }

            return body;
        }

        /// <summary>The longest refusal reason passed on to the settings page (#572); the service's are a few words.</summary>
        private const int MaxReasonLength = 120;

        private static void ClampRank(BoardRank rank)
        {
            if (rank == null) return;

            rank.Rank = Math.Max(0, rank.Rank);
            rank.Total = Math.Max(0, rank.Total);
        }

        /// <summary>
        /// <paramref name="text"/> without control or formatting characters, trimmed and cut to at most
        /// <paramref name="max"/> characters — never through the middle of a surrogate pair. Null stays null.
        /// </summary>
        internal static string CleanText(string text, int max)
        {
            if (text == null) return null;

            StringBuilder kept = new(text.Length);
            foreach (char c in text)
            {
                UnicodeCategory category = char.GetUnicodeCategory(c);
                if (category is UnicodeCategory.Control or UnicodeCategory.Format) continue;
                kept.Append(c);
            }

            string clean = kept.ToString().Trim();
            if (clean.Length <= max) return clean;

            int cut = char.IsHighSurrogate(clean[max - 1]) ? max - 1 : max;
            return clean[..cut].TrimEnd();
        }

        /// <summary>
        /// Who answered, for the line that says an answer was not the service's (#691): the response's <c>Server</c>
        /// header, cleaned and cut, which names the web host or the proxy that stood in the service's place.
        /// </summary>
        private static string ServerName(HttpResponseMessage response)
        {
            string name = CleanText(response.Headers.Server.ToString(), MaxReasonLength);
            return string.IsNullOrEmpty(name) ? "an unnamed server" : name;
        }

        private static ScoreAnswerBody TryParseAnswer(HttpResponseMessage response, string text)
        {
            if (response.Content.Headers.ContentType?.MediaType is not "application/json") return null;

            try
            {
                return JsonSerializer.Deserialize<ScoreAnswerBody>(text, RequestJson);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private List<ScoreSubmission> LoadOutbox()
        {
            OutboxFile file = TryReadOutbox(_outboxPath);

            //Clears waiting to be sent that this build cannot read are kept aside before the next save writes
            //over them (#571)
            if (file == null)
            {
                string kept = AtomicFile.KeepUnreadable(_outboxPath);
                file = TryReadOutbox(_outboxPath + OutboxBackupSuffix);
                kept ??= file == null ? AtomicFile.KeepUnreadable(_outboxPath + OutboxBackupSuffix) : null;

                if (kept != null)
                    Console.WriteLine($"[online] The outbox '{_outboxPath}' would not read; kept as '{kept}'");
            }

            //The play counts (#709), each row checked as the service would check it: a hand-edited or damaged row is not
            //worth a refusal that drops the whole batch with it
            _statsSending = CleanBatch(file?.StatsSending);
            if (_statsSending != null && _statsSending.BatchId == null) _statsSending.BatchId = Guid.NewGuid();
            _statsOpen = CleanBatch(file?.StatsOpen);

            if (_statsSending != null || _statsOpen != null)
                Console.WriteLine($"[online] Play counts of {(_statsSending?.Levels.Count ?? 0) + (_statsOpen?.Levels.Count ?? 0)}"
                    + " level row(s) waiting in the outbox from an earlier run");

            List<ScoreSubmission> submissions = file?.Submissions ?? new List<ScoreSubmission>();

            //How often each held clear has been held (#1045), for the ones still queued: a hold whose clear is gone counts nothing
            _holds = new Dictionary<Guid, int>();
            if (file?.Held != null)
                foreach (ScoreSubmission waiting in submissions)
                    if (file.Held.TryGetValue(waiting.SubmissionId, out int holds) && holds > 0) _holds[waiting.SubmissionId] = holds;

            DropOffBoards(submissions);

            return submissions;
        }

        /// <summary>
        /// Takes out of the outbox just read whatever waits for a level on no board (#1387): the clears, and the rows of both
        /// batches of play counts. A build from before the Extras queued them when those levels were the campaign's; the
        /// owner's ruling is that nothing is sent for them. Written back at once, so they are gone from the file too.
        /// </summary>
        private void DropOffBoards(List<ScoreSubmission> submissions)
        {
            int clears = submissions.RemoveAll(waiting => IsOffBoards(waiting?.Level?.File));

            int rows = 0;
            if (_statsSending != null)
            {
                rows += _statsSending.Levels.RemoveAll(level => IsOffBoards(level.File));
                if (_statsSending.Levels.Count == 0) _statsSending = null;
            }

            if (_statsOpen != null)
            {
                rows += _statsOpen.Levels.RemoveAll(level => IsOffBoards(level.File));
                if (_statsOpen.Levels.Count == 0) _statsOpen = null;
            }

            if (clears == 0 && rows == 0) return;

            //A hold whose clear is gone counts nothing, as at the load above
            List<Guid> gone = null;
            foreach (Guid held in _holds.Keys)
                if (!submissions.Exists(waiting => waiting.SubmissionId == held)) (gone ??= new List<Guid>()).Add(held);
            if (gone != null)
                foreach (Guid held in gone) _holds.Remove(held);

            Console.WriteLine($"[online] Dropped from the outbox: {clears} clear(s) and {rows} row(s) of play counts for levels of the"
                + " Extras' unfinished chapters, which are on no board");

            SaveOutbox(submissions);
        }

        /// <summary>
        /// Online scores are off (#709): the play counts queued in the outbox while they were on are dropped, its backup's
        /// with them, and the clears are kept (they go only if the player turns the boards on again, as before). Consent
        /// withdrawn means nothing queued goes out later. Run by a client started off, after the worker it replaces.
        /// </summary>
        private void DropQueuedStats()
        {
            int dropped = 0;
            foreach (string path in new[] { _outboxPath + OutboxBackupSuffix, _outboxPath })
            {
                OutboxFile file = TryReadOutbox(path);
                if (file == null || (file.StatsSending == null && file.StatsOpen == null)) continue;

                dropped = Math.Max(dropped, (file.StatsSending?.Levels?.Count ?? 0) + (file.StatsOpen?.Levels?.Count ?? 0));
                file.StatsSending = null;
                file.StatsOpen = null;

                //Written in place, not through the swap: the swap would demote the counts' copy to the backup
                try
                {
                    AtomicFile.WriteText(path, JsonSerializer.Serialize(file, OutboxJson), null);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Console.WriteLine($"[online] Could not drop the play counts from '{path}': {e.Message}");
                }
            }

            if (dropped > 0)
                Console.WriteLine($"[online] Online scores are off: the play counts of {dropped} level row(s) queued in the outbox are dropped");
        }

        /// <summary>A client with no worker that was started off: drops the queued counts once the worker it replaces is done.</summary>
        private async Task DropQueuedStatsAfterPreviousAsync()
        {
            try
            {
                await _previous;
            }
            catch (Exception)
            {
                //Its own failure was its own to log
            }

            DropQueuedStats();
        }

        /// <summary>A batch read back from the outbox without its unusable rows (no board, a negative count), or null when none is left.</summary>
        private static StatsBatchBody CleanBatch(StatsBatchBody batch)
        {
            if (batch?.Levels == null) return null;

            batch.Levels.RemoveAll(level => level == null || string.IsNullOrEmpty(level.File) || string.IsNullOrEmpty(level.Hash)
                || level.Starts < 0 || level.Retries < 0 || level.Clears < 0 || level.LostOutOfBalls < 0 || level.LostLine < 0
                || level.Abandons < 0 || level.Skips < 0 || level.FirstClears < 0 || level.StartsToFirstClear < 0 || level.Shots < 0
                || !double.IsFinite(level.Seconds) || level.Seconds < 0);

            return batch.Levels.Count > 0 ? batch : null;
        }

        private static OutboxFile TryReadOutbox(string path)
        {
            try
            {
                using FileStream stream = File.OpenRead(path);
                OutboxFile file = JsonSerializer.Deserialize<OutboxFile>(stream, OutboxJson);
                if (file?.Format == OutboxFile.FormatMarker && file.Version <= OutboxFile.CurrentVersion) return file;
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException
                or ArgumentException or NotSupportedException)
            {
            }

            return null;
        }

        private void SaveOutbox(List<ScoreSubmission> outbox)
        {
            try
            {
                AtomicFile.WriteText(_outboxPath, JsonSerializer.Serialize(new OutboxFile
                {
                    Submissions = outbox,
                    StatsSending = _statsSending,
                    StatsOpen = _statsOpen,
                    Held = _holds.Count > 0 ? _holds : null,
                }, OutboxJson), OutboxBackupSuffix);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                //The submission is still in memory and still goes; only its survival of a crash is lost
                Console.WriteLine($"[online] Could not write the outbox '{_outboxPath}': {e.Message}");
            }
        }

        /// <summary>A file removed, or already absent; a failure is said and costs only the file.</summary>
        internal static void DeleteQuietly(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"[online] Could not delete '{path}': {e.Message}");
            }
        }

        //Invariant: the first run of this printed "10,0 s" on a Czech machine
        private static string Describe(ScoreSubmission submission) => string.Create(CultureInfo.InvariantCulture,
            $"{submission.Level.File}#{submission.Level.Hash} score {submission.Score} ({submission.Stars}*,"
            + $" {submission.ShotsUsed} shots, {submission.DurationSeconds:0.0} s)");

        private static string RankText(ScoreAnswerBody body) =>
            $"accepted — this month #{body.Month?.Rank ?? 0} of {body.Month?.Total ?? 0},"
            + $" all time #{body.AllTime?.Rank ?? 0} of {body.AllTime?.Total ?? 0}"
            + (body.PersonalBest ? ", a personal best" : "");

        private enum DeliveryKind : byte { Delivered, Refused, NoAnswer }

        private readonly struct Delivery
        {
            public readonly DeliveryKind Kind;
            public readonly int Status;
            public readonly ScoreAnswerBody Body;
            public readonly string Problem;

            public Delivery(DeliveryKind kind, int status, ScoreAnswerBody body = null, string problem = null)
            {
                Kind = kind;
                Status = status;
                Body = body;
                Problem = problem;
            }
        }

        #endregion

        #region The server and the build

        /// <summary>
        /// The server this build may talk to: the one <c>Settings.json</c> names, or for a release build the
        /// built-in <see cref="DefaultServer"/>. False with the reason, worded for the <c>[online]</c> line, when
        /// there is none or the one named is refused.
        /// </summary>
        internal static bool TryResolveServer(GameSettings settings, out Uri server, out string problem, out bool named)
        {
            server = null;
            string address = string.IsNullOrWhiteSpace(settings.Server) ? null : settings.Server.Trim();
            named = address != null;
            address ??= BuildVersion.Release != null ? DefaultServer : null;

            if (address == null)
            {
                problem = BuildVersion.Release != null
                    ? "this release has no built-in score server yet, and the settings name none"
                    : $"a local build ({BuildVersion.Name}) submits only to a server Settings.json names";
                return false;
            }

            if (!TryParseServer(address, out server, out string refused))
            {
                problem = $"refusing the score server '{address}' — {refused}";
                return false;
            }

            problem = null;
            return true;
        }

        /// <summary>
        /// A server the client will talk to: absolute, <c>https://</c> anywhere, or <c>http://</c> to this machine
        /// only — a local run of the API answers on <c>http://localhost:5000</c>, and anything else in plain HTTP
        /// would send the player's token across the network in the clear. Normalized to end in a slash, so the
        /// contract's relative paths land under any base path the server is mounted at.
        /// </summary>
        internal static bool TryParseServer(string address, out Uri server, out string problem)
        {
            server = null;
            problem = null;

            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri uri))
            {
                problem = "not an absolute address";
                return false;
            }

            bool secure = uri.Scheme == Uri.UriSchemeHttps;
            bool local = uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;

            if (!secure && !local)
            {
                problem = "only https://, or http:// to this machine, would keep the token off the network in the clear";
                return false;
            }

            server = uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
            return true;
        }

        #endregion
    }
}
