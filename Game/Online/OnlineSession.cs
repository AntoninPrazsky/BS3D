using Prazsky.BS3D.Levels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace BS3D.Online
{
    /// <summary>
    /// The online score boards' seam in the game (#546, #548): where the client is started and replaced, where a
    /// clear is handed to it, where its answers come back to the frame, and the settings page's verbs — the switch,
    /// the nickname and the removal. The client itself — the outbox, the network, the worker — is
    /// <see cref="OnlineScores"/>; the result page's reading of the answer is #547's.
    /// <para>
    /// An owned object of the host since #583 (it was the <c>BS3DGame.Online.cs</c> partial): the host constructs it
    /// right after the settings are loaded, calls <see cref="Update"/> once a frame and <see cref="Dispose"/> at
    /// unload, and the pages reach it as <c>Game.Online</c>. What it needs of the host is three things only — the
    /// wall clock the board cache ages by, the one writer of the settings file, and a word to the settings page
    /// that what it shows has changed — handed in once as delegates, so nothing here allocates per frame.
    /// </para>
    /// </summary>
    internal sealed class OnlineSession : IDisposable
    {
        private readonly GameSettings _settings;
        private readonly Func<float> _wallClock;
        private readonly Action _saveSettings;
        private readonly Action _changed;

        private OnlineScores _client;

        /// <summary>
        /// Who this install is to the boards, read from <c>Online.json</c> once at start and changed only by the
        /// settings verbs below — null for a player who has never opted in, or who removed their scores.
        /// </summary>
        private OnlineIdentity _identity;

        /// <summary>The submission of the level most recently cleared, which is the only one a page is waiting on.</summary>
        private Guid _submissionId;

        /// <summary>That clear's board key, which the result page's boards are fetched for once it is accepted (#547).</summary>
        private LevelIdentity _submittedLevel;

        //The result page's two boards (#547): requested when the clear is accepted, under these tickets
        private int _boardTicket;
        private int _resultMonthTicket = -1, _resultAllTimeTicket = -1;

        /// <summary>How many of each board the result page shows (#547): the top five, and the player's own row under them.</summary>
        internal const int RESULT_BOARD_ROWS = 5;

        /// <summary>
        /// This month's board of the level just cleared, fetched once the clear was accepted (#547) — the top of it and
        /// the player's own row. Null until it arrives, and from the moment a new clear is submitted.
        /// </summary>
        internal BoardPageBody ResultMonthBoard { get; private set; }

        /// <summary>The all-time board of the level just cleared; see <see cref="ResultMonthBoard"/>.</summary>
        internal BoardPageBody ResultAllTimeBoard { get; private set; }

        /// <summary>
        /// Moves whenever anything the result page shows of the online boards changes — an answer, a board, a new
        /// clear — so the page rewrites its labels only then, rather than every frame (#547).
        /// </summary>
        internal int ResultGeneration { get; private set; }

        //Board pages asked for by a page other than the result's (the picker's board page, #547): their replies by
        //ticket, and a short cache so paging back and forth does not ask the Pi again for what it just answered
        private readonly Dictionary<int, BoardReply> _boardReplies = new();
        private readonly Dictionary<int, (string, string, int, bool, int, int)> _pendingBoardKeys = new();
        private readonly Dictionary<(string, string, int, bool, int, int), (BoardReply Reply, float At)> _boardCache = new();
        private const float BOARD_CACHE_SECONDS = 60f;

        //The result page's line for a player who has not opted in shows once a session and no more (#547): an offer
        //made on every clear is a nag
        private bool _hintOffered;

        //A faulted worker is replaced once a session (#572); a second fault leaves the boards off until the next start
        private bool _restartedAfterFault;

        /// <summary>
        /// Started once, from the host's constructor, right after the settings it reads are loaded. Its worker is off the
        /// frame's thread from then on, and drains an outbox left by an earlier run as soon as the host has said which
        /// files are on no board (<see cref="BoardsKnown"/>, #1387): <b>a host that never says so has a client that
        /// never reads its outbox and never sends</b>.
        /// </summary>
        /// <param name="settings">The player's settings, shared with the host: the switch and the server are read
        /// from it, and the switch is written to it.</param>
        /// <param name="wallClock">The host's wall clock, which the board cache ages by.</param>
        /// <param name="saveSettings">The host's one writer of the settings file.</param>
        /// <param name="changed">Called when anything the settings page shows of the boards has changed.</param>
        internal OnlineSession(GameSettings settings, Func<float> wallClock, Action saveSettings, Action changed)
        {
            _settings = settings;
            _wallClock = wallClock;
            _saveSettings = saveSettings;
            _changed = changed;

            _identity = OnlineIdentity.Load(IdentityPath);
            _client = OnlineScores.Start(_settings, _identity, OutboxPath, offBoards: _offBoards.Task);
        }

        //The files on no board (#1387, OnlineScores._offBoards), answered once by BoardsKnown and handed to every client
        //this session starts: the first one's worker waits for it, a later one finds it answered
        private readonly TaskCompletionSource<IReadOnlySet<string>> _offBoards = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// Says which level files are on <b>no board</b> (#1387): the levels of the Extras' unfinished chapters, for which
        /// nothing is sent and no board is asked. Called once, when the host has read the level set, with a set nobody
        /// changes afterwards (the worker reads it off the frame's thread). Until then the worker has sent nothing.
        /// </summary>
        internal void BoardsKnown(IReadOnlySet<string> offBoards) =>
            _offBoards.TrySetResult(offBoards ?? new HashSet<string>());

        /// <summary>
        /// Whether the level's file is on no board: an Extras level. <b>False until the host has said which are</b>
        /// (<see cref="BoardsKnown"/>), which it does before any level can be played.
        /// </summary>
        private bool IsOffBoards(string file) => _client != null && _client.IsOffBoards(file);

        /// <summary>
        /// Whether the result page may offer the boards to a player who has not opted in (#547) — true once a session,
        /// on the first ending that asks. Asked when a page is presented, so the decision stands while it is up.
        /// </summary>
        internal bool TakeHint()
        {
            if (Enabled || _hintOffered) return false;

            _hintOffered = true;
            return true;
        }

        /// <summary>This install's player id while online scores are on, for a board page to ask for its own row.</summary>
        internal Guid? PlayerId => Enabled && _identity?.IsUsable == true ? _identity.PlayerId : null;

        /// <summary>
        /// Asks for one page of a level's board (#547) and returns the ticket its reply will carry, or -1 when this run
        /// cannot see the boards. A page asked for in the last minute comes straight from the cache, under a new
        /// ticket, without asking the service again.
        /// </summary>
        internal int RequestLevelBoard(LevelIdentity level, bool allTime, int offset, int limit)
        {
            //Nor for a level on no board (#1387): the service is not asked about an Extras level
            if (!Enabled || level == null || IsOffBoards(level.File)) return -1;

            int ticket = ++_boardTicket;
            int rules = Prazsky.BS3D.Scoring.ScoreKeeper.RulesVersion;
            var key = (level.File, level.Hash, rules, allTime, offset, limit);

            if (_boardCache.TryGetValue(key, out var cached) && _wallClock() - cached.At < BOARD_CACHE_SECONDS)
            {
                _boardReplies[ticket] = cached.Reply with { Ticket = ticket };
                return ticket;
            }

            _pendingBoardKeys[ticket] = key;
            _client.RequestBoard(new BoardRequest(ticket, level.File, level.Hash, rules, allTime, PlayerId, limit, offset));
            return ticket;
        }

        /// <summary>The reply to a <see cref="RequestLevelBoard"/> ticket, once it has come; taken once.</summary>
        internal bool TryTakeLevelBoard(int ticket, out BoardReply reply) => _boardReplies.Remove(ticket, out reply);

        /// <summary>
        /// Asks for every board's #1 and the player's place (#685), for the High Scores page, and returns the ticket its reply
        /// will carry, or -1 when this run cannot see the boards. Cached as a board page is, so turning a chapter or coming
        /// back to the page within the minute asks the service nothing.
        /// </summary>
        internal int RequestBoardsSummary(bool allTime)
        {
            if (!Enabled) return -1;

            //One request a period on its way at a time: a page left and opened again before the answer came takes the
            //ticket already out rather than queuing a second request behind it on the one worker (#685's review)
            if (_pendingSummaryByPeriod.TryGetValue(allTime, out int pending)) return pending;

            int ticket = ++_boardTicket;

            if (_summaryCache.TryGetValue(allTime, out var cached) && _wallClock() - cached.At < BOARD_CACHE_SECONDS)
            {
                _summaryReplies[ticket] = cached.Reply with { Ticket = ticket };
                return ticket;
            }

            _pendingSummaryKeys[ticket] = allTime;
            _pendingSummaryByPeriod[allTime] = ticket;
            _client.RequestSummary(new SummaryRequest(ticket, allTime, PlayerId));
            return ticket;
        }

        /// <summary>
        /// Forgets the cached summaries and ranking pages (#827): a clear changed the boards, a rename changed a name on them,
        /// or the identity asking is no longer the one they were asked for (#685's review). The next request asks the service
        /// again.
        /// </summary>
        private void ForgetSummaries()
        {
            _summaryCache.Clear();
            _rankingCache.Clear();
        }

        /// <summary>The reply to a <see cref="RequestBoardsSummary"/> ticket, once it has come; taken once.</summary>
        internal bool TryTakeBoardsSummary(int ticket, out SummaryReply reply) => _summaryReplies.Remove(ticket, out reply);

        private readonly Dictionary<int, SummaryReply> _summaryReplies = new();
        private readonly Dictionary<int, bool> _pendingSummaryKeys = new();
        private readonly Dictionary<bool, int> _pendingSummaryByPeriod = new();
        private readonly Dictionary<bool, (SummaryReply Reply, float At)> _summaryCache = new();

        /// <summary>
        /// Asks for one page of the players' ranking (#827) and returns the ticket its reply will carry, or -1 when this run
        /// cannot see the boards. Cached for a minute by period and slice, as a board page is, so paging back and forth or
        /// coming back to the page asks the service nothing; a clear or a rename forgets the cache.
        /// </summary>
        internal int RequestRanking(bool allTime, int offset, int limit)
        {
            if (!Enabled) return -1;

            int ticket = ++_boardTicket;
            var key = (allTime, offset, limit);
            if (_rankingCache.TryGetValue(key, out var cached) && _wallClock() - cached.At < BOARD_CACHE_SECONDS)
            {
                _rankingReplies[ticket] = cached.Reply with { Ticket = ticket };
                return ticket;
            }

            _pendingRankingKeys[ticket] = key;
            _client.RequestRanking(new RankingRequest(ticket, allTime, Prazsky.BS3D.Scoring.ScoreKeeper.RulesVersion, PlayerId,
                limit, offset));
            return ticket;
        }

        /// <summary>The reply to a <see cref="RequestRanking"/> ticket, once it has come; taken once.</summary>
        internal bool TryTakeRanking(int ticket, out RankingReply reply) => _rankingReplies.Remove(ticket, out reply);

        private readonly Dictionary<int, RankingReply> _rankingReplies = new();
        private readonly Dictionary<int, (bool, int, int)> _pendingRankingKeys = new();
        private readonly Dictionary<(bool, int, int), (RankingReply Reply, float At)> _rankingCache = new();

        private static string IdentityPath => UserData.PathTo(OnlineIdentity.DefaultFileName);

        /// <summary>The install's identity, or null: what signs a note (#813) when it is sent.</summary>
        internal OnlineIdentity Identity => _identity;
        private static string OutboxPath => UserData.PathTo(OnlineScores.OutboxFileName);

        /// <summary>
        /// Whether this run submits clears at all — the player turned it on, holds an identity and there is a
        /// server (<see cref="OnlineScores.Start"/>). What a result page asks before it offers to show ranks at
        /// all, or instead a hint that the boards exist (#547).
        /// </summary>
        internal bool Enabled => _client?.Enabled == true;

        /// <summary>The player's own switch (#548) — what the settings row shows, whether or not anything can be sent. Off until decided (#763).</summary>
        internal bool IsOn => _settings.Online == true;

        /// <summary>The nickname this install sends under, or null when there is no identity.</summary>
        internal string Nickname => _identity?.IsUsable == true ? _identity.Name : null;

        /// <summary>
        /// What is sent and what is kept, as a short labelled list (#868) — the settings page's and the About page's, from
        /// the one place (<see cref="OnlineScores.PrivacyList"/>), so the two read the same: each line a label and what it
        /// says.
        /// </summary>
        /// <param name="phone">Whether the page calls the machine a phone (<c>MenuPage.PhoneWords</c>).</param>
        internal (string Label, string Text)[] PrivacyList(bool phone) => OnlineScores.PrivacyList(_settings, phone);

        /// <summary>
        /// What became of the level just cleared, once the worker knows: accepted with its ranks, refused, or
        /// offline. <b>Null while it is on its way</b> — and from the moment a new clear is submitted, so a page
        /// can never show the previous level's ranks against this one. Read it every frame; it is set on the frame
        /// the answer arrives and not before. The page must never wait for it (#546, #547).
        /// </summary>
        internal OnlineAnswer? Result { get; private set; }

        /// <summary>Where the player's "Remove scores" stands (#548), for the settings page to say.</summary>
        internal OnlineRemovalState Removal { get; private set; }

        /// <summary>Why the last removal did not happen, worded by the client; null otherwise.</summary>
        internal string RemovalProblem { get; private set; }

        /// <summary>
        /// The service's refusal of the nickname (#548), when it gave one — shown on the settings page rather than
        /// swallowed, and cleared by the next name the player sets.
        /// </summary>
        internal string NameProblem { get; private set; }

        /// <summary>
        /// The client again, after the switch, the identity or the server changed (#548), or once after its worker
        /// faulted (#572). The old one is stopped and its worker handed to the new one to wait for, so two are never
        /// on the outbox at once; nothing is waited for here. The old worker writes whatever clears it still held
        /// into the outbox as it ends, so none is lost with it.
        /// <para>
        /// What the old client was asked and will now never answer is answered here (#572): a removal cut off
        /// mid-request reports failed rather than leaving the page on "Removing" — which also refused every retry —
        /// and a board page on its way comes back empty, so a page stops waiting for it.
        /// </para>
        /// </summary>
        private void Restart()
        {
            Task previous = _client?.Stop();
            _client = OnlineScores.Start(_settings, _identity, OutboxPath, previous, offBoards: _offBoards.Task);

            if (Removal == OnlineRemovalState.Removing)
            {
                Removal = OnlineRemovalState.Failed;
                RemovalProblem = "interrupted";
            }

            foreach (int ticket in _pendingBoardKeys.Keys)
                _boardReplies[ticket] = new BoardReply(ticket, null, "interrupted");
            _pendingBoardKeys.Clear();

            //And a summary on its way, the same (#685's review): the High Scores page would otherwise wait for it for good
            foreach (int ticket in _pendingSummaryKeys.Keys)
                _summaryReplies[ticket] = new SummaryReply(ticket, null, "interrupted", NotOffered: false);
            _pendingSummaryKeys.Clear();
            _pendingSummaryByPeriod.Clear();

            //And a ranking page on its way (#827), for the same reason
            foreach (int ticket in _pendingRankingKeys.Keys)
                _rankingReplies[ticket] = new RankingReply(ticket, null, "interrupted", NotOffered: false);
            _pendingRankingKeys.Clear();
            ForgetSummaries();
        }

        /// <summary>
        /// A level ended: hand it to the score service (#546, #716), and say whether anything went. <b>Every clear,
        /// not only a new best</b> — the month's board ranks what was done in that month. <b>A loss goes as an
        /// unfinished attempt</b>, its zero stars the mark (a clear always earns at least one), and only when it can
        /// change what a board shows (the owner's rules on #716): never when <paramref name="savedClear"/> - the
        /// service shows a player's unfinished rows only while they have no clear on the board, so it would keep the
        /// attempt and show it nowhere - and only when its score beats the best attempt this identity already sent
        /// for the board (<see cref="OnlineIdentity.Attempts"/>; an equal one is not sent again). That best is
        /// counted when the attempt is handed over, not when it is delivered, so a player offline queues no rising
        /// series of them. A level on no board (the built-in fallback map, whose identity is null, and since #1387 a level of the Extras' unfinished chapters) and a run that
        /// submits nowhere send nothing. Called from the one funnel both endings come through, beside the save's own
        /// record, so the score and the stars sent are the ones the save kept.
        /// </summary>
        /// <param name="savedClear">The save holds a clear of this level. It is keyed by the level's file and not
        /// its hash, so it can also hold back a loss on a regenerated level's new board: an optimisation, not a rule,
        /// as #716 calls it - the service is the authority on what it shows.</param>
        /// <returns>Whether the ending was handed to the client: what the result page's plate stands on (#707).</returns>
        internal bool SubmitEnding(LevelIdentity level, int score, int stars, int shotsUsed, float seconds, bool savedClear)
        {
            //An Extras level is on no board (#1387): the session does not ask, and this is the door behind it
            if (!Enabled || level == null || IsOffBoards(level.File)) return false;

            string board = null;
            if (stars == 0)
            {
                if (savedClear) return false;

                board = OnlineIdentity.BoardKey(level.File, level.Hash, Prazsky.BS3D.Scoring.ScoreKeeper.RulesVersion);
                if (_identity.Attempts != null && _identity.Attempts.TryGetValue(board, out int best) && score <= best)
                {
                    Console.WriteLine($"[online] An unfinished attempt at {score} is not sent: {best} was already sent for this board");
                    return false;
                }
            }

            ScoreSubmission submission = _client?.NewSubmission(level, score, stars, shotsUsed, seconds);
            if (submission == null) return false;

            if (board != null)
            {
                (_identity.Attempts ??= new Dictionary<string, int>())[board] = score;
                SaveIdentity();
            }

            _submissionId = submission.SubmissionId;
            _submittedLevel = level;
            Result = null;
            ResultMonthBoard = null;
            ResultAllTimeBoard = null;
            _resultMonthTicket = _resultAllTimeTicket = -1;
            ResultGeneration++;
            ForgetSummaries();
            ForgetBoards(level);

            _client.Submit(submission);
            return true;
        }

        /// <summary>
        /// Forgets every cached page of one level's boards, and stops caching the replies already on their way for it: the
        /// clear about to go out moves them. Without it the result page's own request after the clear - the top five,
        /// which since #684 the level picker asks for too - could be answered from the minute-old cache, the rows from
        /// before the clear under the rank from after it, and someone else's row painted in the player's colour as "you" (#684's review).
        /// A reply already asked for still reaches whoever holds its ticket; it is only not kept.
        /// </summary>
        private void ForgetBoards(LevelIdentity level)
        {
            _forgetKeys.Clear();
            foreach (var key in _boardCache.Keys)
                if (key.Item1 == level.File && key.Item2 == level.Hash) _forgetKeys.Add(key);
            foreach (var key in _forgetKeys) _boardCache.Remove(key);

            _forgetTickets.Clear();
            foreach (var (ticket, key) in _pendingBoardKeys)
                if (key.Item1 == level.File && key.Item2 == level.Hash) _forgetTickets.Add(ticket);
            foreach (int ticket in _forgetTickets) _pendingBoardKeys.Remove(ticket);
        }

        /// <summary>
        /// One change of the play counts (#709), handed to the client when online scores are on and to nothing otherwise:
        /// with them off, the counts stay on this machine. The client batches it and sends it naming no player.
        /// </summary>
        internal void SubmitStats(LevelPlayCounts change)
        {
            if (!Enabled || change == null || IsOffBoards(change.File)) return;

            _client?.SubmitStats(change);
        }

        private readonly List<(string, string, int, bool, int, int)> _forgetKeys = new();
        private readonly List<int> _forgetTickets = new();

        /// <summary>
        /// The settings row's switch (#548). On needs a nickname, which the page asks for first; off keeps the
        /// identity, so turning it on again later is the same player on the same boards. Written back to the
        /// settings, because it is a click.
        /// </summary>
        internal void SetOn(bool on)
        {
            if (_settings.Online == on) return;

            //Any decision ends the question, so the count of Esc presses that led up to it is not kept (#763)
            _settings.NicknameDismissed = 0;
            _settings.Online = on;
            _saveSettings();
            Restart();

            _changed();
        }

        #region The first-launch nickname question (#763)

        /// <summary>
        /// Whether the game should put the nickname question up now, and if not why not (<see cref="NicknamePrompt.Decide"/>).
        /// Asked once, when the front end first stands on its own after the title card, and said in the run's log either
        /// way, so a capture or a scripted run can tell why the plate did or did not come.
        /// </summary>
        /// <param name="scripted">Whether a script is driving this run (<c>userdata=</c>, or any argument that opens a page
        /// or plays a level) and not <c>nickprompt</c>, which asks for the question whatever drives the run.</param>
        /// <param name="noInternet">Testing only: <c>nointernet</c>, the connection check answers no.</param>
        internal NicknameAsk DecideNicknameQuestion(bool scripted, bool noInternet)
        {
            string how = null;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();

            bool internet() => !noInternet && InternetCheck.IsConnected(out how);
            bool serverResolves = OnlineScores.TryResolveServer(_settings, out _, out _, out _);

            NicknameAsk verdict = NicknamePrompt.Decide(_settings.Online, serverResolves, scripted, internet);

            //Once a launch and on the frame the front end first stands, so what it costs is said (the connection check is a
            //call into Windows)
            double milliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;

            Console.WriteLine(verdict switch
            {
                NicknameAsk.Ask => $"[online] Asking for a nickname: nothing decided yet, a server to send to, and the internet is up ({how}); dismissed {_settings.NicknameDismissed} time(s) before",
                NicknameAsk.Decided => $"[online] Not asking for a nickname: the player has already decided ({(_settings.Online == true ? "on" : "off")})",
                NicknameAsk.Scripted => "[online] Not asking for a nickname: a script is driving this run (nickprompt asks anyway)",
                NicknameAsk.NoServer => "[online] Not asking for a nickname: no score server resolves for this build",
                _ => noInternet ? "[online] Not asking for a nickname: nointernet says the machine is offline"
                    : $"[online] Not asking for a nickname: the machine is not connected to the internet ({how})",
            } + $" [{milliseconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} ms]");

            return verdict;
        }

        /// <summary>
        /// The question's answer: a nickname. Turns the boards on, the same two steps the Settings row takes
        /// (<see cref="SetNickname"/> makes this install's identity, <see cref="SetOn"/> opens the switch), so a clear
        /// from here on is sent. Nothing is created or sent before this.
        /// </summary>
        internal void AnswerNickname(string name)
        {
            SetNickname(name);
            SetOn(true);
        }

        /// <summary>The question's other answer, Skip: an explicit Off, which is never asked about again.</summary>
        internal void SkipNickname() => SetOn(false);

        /// <summary>
        /// Esc on the question: the first leaves the setting undecided, so the next launch asks again, and the second is
        /// taken as Skip (<see cref="NicknamePrompt.Dismiss"/>). Returns whether this one was taken as Skip.
        /// </summary>
        internal bool DismissNickname()
        {
            bool skip = NicknamePrompt.Dismiss(_settings.NicknameDismissed, out int dismissed);

            //A Skip is a decision like any other: SetOn drops the count, and the file says false and nothing more
            if (skip) SetOn(false);
            else
            {
                _settings.NicknameDismissed = dismissed;
                _saveSettings();
            }

            return skip;
        }

        #endregion

        /// <summary>
        /// The player's nickname, already normalized by <see cref="BS3D.Online.Nickname.TryNormalize"/>. The first one
        /// creates this install's identity — a fresh id and token, never one reused — and every later one renames it,
        /// here and on the service if it can be reached (the next clear carries the name regardless).
        /// </summary>
        internal void SetNickname(string name)
        {
            NameProblem = null;

            if (_identity?.IsUsable == true)
            {
                if (_identity.Name == name) return;

                _identity.Name = name;
                SaveIdentity();
                _client?.RequestRename(name);
                ForgetSummaries();
            }
            else
            {
                _identity = OnlineIdentity.Create(name);
                SaveIdentity();
                Restart();
            }

            _changed();
        }

        /// <summary>
        /// "Remove scores" (#548), after the page's own confirmation. With a server in reach the service is asked to
        /// forget the player first, and only its yes removes anything here — so a removal made offline removes
        /// nothing and the player still holds the token that proves the scores are theirs. With no server at all
        /// nothing could have been sent from this build, so this machine's copy goes at once.
        /// </summary>
        internal void RemoveScores()
        {
            if (_identity == null || Removal == OnlineRemovalState.Removing) return;

            RemovalProblem = null;

            if (_client?.CanReachServer == true)
            {
                Removal = OnlineRemovalState.Removing;
                _client.RequestRemoval();
            }
            else
            {
                WipeHere();
                Removal = OnlineRemovalState.RemovedHere;
            }

            _changed();
        }

        /// <summary>The page was opened again: an old removal's outcome is not news any more.</summary>
        internal void ForgetRemovalOutcome()
        {
            if (Removal != OnlineRemovalState.Removing) Removal = OnlineRemovalState.None;
            RemovalProblem = null;
        }

        /// <summary>
        /// This machine's side of a removal: the identity, its backup and the outbox gone, the switch off. A later
        /// opt-in creates a new identity, so the removed id can never come back.
        /// </summary>
        private void WipeHere()
        {
            OnlineScores.DeleteQuietly(IdentityPath);
            OnlineScores.DeleteQuietly(IdentityPath + OnlineIdentity.BackupSuffix);
            OnlineScores.DeleteQuietly(OutboxPath);
            OnlineScores.DeleteQuietly(OutboxPath + OnlineScores.OutboxBackupSuffix);

            _identity = null;
            NameProblem = null;
            _settings.Online = false;
            _saveSettings();
            Restart();

            Console.WriteLine("[online] This machine's identity and outbox are removed; online scores are off");
        }

        private void SaveIdentity()
        {
            try
            {
                _identity.Save(IdentityPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"[online] Could not save '{IdentityPath}': {e.Message}");
            }
        }

        /// <summary>
        /// Once a frame: take whatever the worker has answered. Answers for older submissions — clears drained out
        /// of the outbox at start, the ones queued behind a failure — are taken and dropped; only the latest clear's
        /// answer is anybody's business on screen, and each of those has already said its piece in the log. Notices
        /// about the player's own requests are acted on here, on the frame's thread, because they change the
        /// identity and the settings the frame owns.
        /// </summary>
        internal void Update()
        {
            if (_client == null) return;

            while (_client.TryTakeAnswer(out OnlineAnswer answer))
            {
                if (answer.SubmissionId != _submissionId) continue;

                Result = answer;
                ResultGeneration++;

                //Accepted: now the boards it was ranked on, top five of each and the player's own row (#547)
                if (answer.Outcome == OnlineOutcome.Accepted && _submittedLevel != null)
                {
                    _resultMonthTicket = RequestLevelBoard(_submittedLevel, allTime: false, offset: 0, limit: RESULT_BOARD_ROWS);
                    _resultAllTimeTicket = RequestLevelBoard(_submittedLevel, allTime: true, offset: 0, limit: RESULT_BOARD_ROWS);
                }
            }

            while (_client.TryTakeSummary(out SummaryReply summary))
            {
                if (_pendingSummaryKeys.Remove(summary.Ticket, out bool summaryAllTime))
                {
                    _pendingSummaryByPeriod.Remove(summaryAllTime);
                    if (summary.Summary != null) _summaryCache[summaryAllTime] = (summary, _wallClock());
                }
                _summaryReplies[summary.Ticket] = summary;
            }

            while (_client.TryTakeRanking(out RankingReply ranking))
            {
                if (_pendingRankingKeys.Remove(ranking.Ticket, out var key) && ranking.Page != null) _rankingCache[key] = (ranking, _wallClock());
                _rankingReplies[ranking.Ticket] = ranking;
            }

            while (_client.TryTakeBoard(out BoardReply board))
            {
                if (_pendingBoardKeys.Remove(board.Ticket, out var key) && board.Page != null) _boardCache[key] = (board, _wallClock());
                _boardReplies[board.Ticket] = board;
            }

            if (TryTakeLevelBoard(_resultMonthTicket, out BoardReply month))
            {
                ResultMonthBoard = month.Page;
                _resultMonthTicket = -1;
                ResultGeneration++;
            }

            if (TryTakeLevelBoard(_resultAllTimeTicket, out BoardReply allTime))
            {
                ResultAllTimeBoard = allTime.Page;
                _resultAllTimeTicket = -1;
                ResultGeneration++;
            }

            bool changed = false;

            while (_client.TryTakeNotice(out OnlineNotice notice))
            {
                changed = true;

                switch (notice.Kind)
                {
                    case OnlineNoticeKind.Removed:
                        //Before the wipe, whose restart would otherwise read the removal as cut off
                        Removal = OnlineRemovalState.Removed;
                        WipeHere();
                        break;

                    case OnlineNoticeKind.RemoveFailed:
                        Removal = OnlineRemovalState.Failed;
                        RemovalProblem = notice.Text;
                        break;

                    //Only over the name that was sent (#572): a rename made since the send is the player's word
                    case OnlineNoticeKind.NameNormalized when _identity != null && _identity.Name == notice.Was:
                        _identity.Name = notice.Text;
                        SaveIdentity();
                        break;

                    case OnlineNoticeKind.NameRefused:
                        NameProblem = notice.Text;
                        break;
                }

                //WipeHere replaced the client, whose queues are empty; the loop reads the new one and stops
            }

            //A worker that ended on something unforeseen reads no queue any more (#572): replaced once, after its
            //last notices were taken above; the clears it held are in the outbox and the new one drains them
            if (_client.Faulted && !_restartedAfterFault)
            {
                _restartedAfterFault = true;
                Console.WriteLine("[online] The submitter faulted; starting it again (once a session)");
                Restart();
                changed = true;
            }

            if (changed) _changed();
        }

        /// <summary>Stops the client; see <see cref="OnlineScores.Dispose"/>.</summary>
        public void Dispose() => _client?.Dispose();
    }

    /// <summary>Where the player's "Remove scores" stands (#548).</summary>
    internal enum OnlineRemovalState : byte
    {
        None,

        /// <summary>Asked of the service; nothing removed yet.</summary>
        Removing,

        /// <summary>The service forgot the player, and this machine's copy is gone.</summary>
        Removed,

        /// <summary>No server could be reached from this build, so only this machine's copy was removed.</summary>
        RemovedHere,

        /// <summary>The service did not answer or refused; nothing was removed anywhere.</summary>
        Failed,
    }
}
