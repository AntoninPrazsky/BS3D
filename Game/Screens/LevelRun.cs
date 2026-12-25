using BS3D.Effects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Scoring;
using System;
using System.Linq;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>One attempt at one level</b> — the state <see cref="GameplayScreen"/> used to reset by hand, field by
    /// field, across <c>BuildLevel</c>, <c>InstallLevel</c> and <c>TearDown</c> (#582). A level is started by
    /// <c>_run = new LevelRun(index)</c>, so everything here begins at its "nothing has happened yet" value by
    /// construction and a new counter added to it cannot be forgotten by a reset list, because there is no list
    /// any more. The gun-shadow lifetime slip (#562) was that list's kind of failure.
    /// <para>
    /// <b>What is here and what is not.</b> Here: what belongs to the attempt and to nothing longer — which entry
    /// it is and which board, its scorer, its clocks, the shots and seconds at its clear, its biggest release,
    /// its wildcard cadence and count, its power-up charges, its balls' material, the line's grace and the net's
    /// touch latch. Not here:
    /// everything the screen keeps across levels to avoid allocating (the renderers, the reused lists and the
    /// profile array), the simulation (<c>TearDown</c> disposes it outright), the level's flow
    /// (<see cref="LevelPhase"/>, whose one door <c>EnterPhase</c> does each phase's entry work and resets the
    /// ending's data on entering <see cref="LevelPhase.Playing"/> — a phase written here by construction would
    /// skip that door), the ceiling's descent (<c>CeilingDescent.Reset</c>, one call already), the generator
    /// (<c>SeedSession</c> reseeds it per level in one place) and the cinematics, whose own <c>Reset</c> calls
    /// stay with <c>TearDown</c>.
    /// </para>
    /// <para>
    /// Some of it is known only part-way through the install — the board once the file has been read, the ball
    /// count once the map stands, the scorer once that count exists — so those are set by <c>InstallLevel</c>
    /// as it derives them, exactly where the screen's fields were set before. Everything else is never assigned
    /// at the start of a level at all.
    /// </para>
    /// </summary>
    internal sealed class LevelRun
    {
        /// <summary>The run held before any level has been built: entry 0, an unlimited scorer, nothing
        /// counted — the values the screen's own fields started at.</summary>
        internal LevelRun() : this(0) { }

        /// <summary>Starts an attempt at entry <paramref name="index"/> of the host's level set.</summary>
        internal LevelRun(int index) => Index = index;

        /// <summary>Which entry of the host's level set this attempt is playing.</summary>
        internal int Index { get; }

        /// <summary>
        /// Which online board a clear of this level belongs to (#549): the set entry's file and the hash over the
        /// file actually loaded and the entry's rules — computed by the same <see cref="LevelIdentity.Of(LevelSetEntry, byte[])"/>
        /// <c>Tools/ScoreSim</c>'s ceiling table is keyed by. Taken at install, from the bytes of the file that was
        /// played; null for the built-in fallback, which is on no board. A clear is submitted under it
        /// (<c>OnlineSession.SubmitClear</c>, #546), and it is the <c>[levels] Loaded</c> line's last word, which is how
        /// it is compared with the table.
        /// </summary>
        internal LevelIdentity Identity { get; set; }

        /// <summary>
        /// The level's score and ball budget. Built fresh for each level from that entry's rules (at the end of
        /// <c>InstallLevel</c>, once the ball count it rates against exists), so it never carries anything
        /// across; it holds the rules themselves and the screen only feeds it the three events a shot goes
        /// through. An unlimited, empty keeper until then — what the screen's field started at.
        /// </summary>
        internal ScoreKeeper Score { get; set; } = new();

        /// <summary>
        /// How many balls the level <b>started</b> with — the floor the star rating measures the score
        /// against (<see cref="StarRating.Rate"/>). Captured at install, because by the time a rating is
        /// wanted the map is empty: that is what clearing means, and the count is unrecoverable then.
        /// </summary>
        internal int InitialBallCount { get; set; }

        /// <summary>
        /// What this level's balls are made of (#258) — off the level file, and the vinyl beach ball for every
        /// file that says nothing. Kept because the render set is the whole <i>program's</i> and the front end
        /// hangs its own preview through it: what a session draws has to be stated by the session, not left
        /// standing from whatever the menu was showing when Play was pressed.
        /// </summary>
        internal BallStyle BallStyle { get; set; } = BallStyle.Beach;

        /// <summary>
        /// The spring between this level's balls (#690) — off the level file's <see cref="Level.Softness"/>, and null,
        /// the builder's own stiff spring, for every file that says nothing. Applied when the cluster is let go and to
        /// every ball that lands after (see <c>ReleaseCluster</c>).
        /// </summary>
        internal BepuPhysics.Constraints.SpringSettings? LatticeSpring { get; set; }

        /// <summary>
        /// Seconds of play on this level (#546): counted where the frame steps the world, which a pause, an
        /// unfocused window and the page over a finished level never reach, and not while a camera takeover has the lens
        /// (<see cref="PlayClock"/>, #1045) — so it is time the player spent playing, not time the window was open.
        /// Real seconds: the world always runs at them (#1046).
        /// </summary>
        internal float Seconds { get; set; }

        /// <summary>
        /// The shots at the moment the level was decided (#546, #716) - the field emptied, or the loss - for the score
        /// service; <see cref="EndSeconds"/> is the time. Taken then and not when the result page goes up, for
        /// <see cref="LevelResult"/>'s own reason: the level does not stop at the clear, and a player who keeps firing
        /// into the empty field would otherwise send shots that cleared nothing; nor at the line's loss, whose staged
        /// flight runs on between the crossing and the page.
        /// </summary>
        internal int EndShots { get; set; }

        /// <summary>The seconds of play at the moment the level was decided — see <see cref="EndShots"/>.</summary>
        internal float EndSeconds { get; set; }

        /// <summary>
        /// The biggest single release of <b>this</b> level so far, which is the bar the drop cinematic has to
        /// clear (see <see cref="Prazsky.BS3D.DropTrigger.MustBeatBestBy"/>). Per level by construction: carried across, a
        /// small level played after Crown would never show one, and "big" has to mean big <i>here</i> rather
        /// than big in the campaign.
        /// </summary>
        internal int BiggestDrop { get; set; }

        /// <summary>
        /// One in how many loaded balls is a wildcard, or 0 for a level that hands out none — which is every
        /// shipped level today, exactly as no shipped level carried a bomb or a zap the day those were built
        /// (#368 is the issue that put them in the campaign, and this one deliberately leaves that decision
        /// alone). Set at install from the level entry's <c>wildcardEvery</c>, or from the Game's
        /// <c>wildcard=</c> testing argument, <b>before</b> the magazine's refill deals a full queue through it.
        /// <para>
        /// <b>Counted, not diced.</b> The queue shows three balls ahead precisely so the player can plan, and a
        /// wildcard that arrives at a rate they can count is a tool; one that arrives at random is a lottery —
        /// the same argument the zap's colour was decided on (#327).
        /// </para>
        /// </summary>
        internal int WildcardEvery { get; set; }

        /// <summary>
        /// How many balls this level has dealt, which is what <see cref="WildcardEvery"/> counts. Not the shot
        /// count: the queue is dealt <c>Magazine.SIZE</c>-deep before the first shot, so counting shots would put
        /// the first wildcard a whole magazine later than the rule says.
        /// </summary>
        internal int BallsDealt { get; set; }

        /// <summary>
        /// This level's power-up charges (#392), one count per kind, sized off the enum itself so a future kind
        /// added to it needs no second number kept in step by hand. Granted at install
        /// (<c>GrantPowerupCharges</c>) and never persisted to <c>PlayerProgress</c> — every other piece of a
        /// level's state resets exactly this way on a retry, and an inventory that survived one would be the one
        /// exception with no stated reason. One small array a level, never one a frame.
        /// </summary>
        internal readonly int[] PowerupCharges = new int[Enum.GetValues<PowerupKind>().Length];

        /// <summary>
        /// Whether this level was granted a Prism at all, spent or not (#1273) - what the HUD's chip and the "no" of a
        /// refused press ask, to tell a level whose charges are used from one that never had any. Set at install beside the
        /// charges, and a level's own by construction like them.
        /// </summary>
        internal bool PrismOffered { get; set; }

        /// <summary>
        /// The tool whose press made the round in the bore what it is (#1277), <see cref="PowerupKind.None"/> for a round
        /// as it was dealt: what a second press of the same key takes back, until the round is fired.
        /// </summary>
        internal PowerupKind ArmedTool { get; set; }

        /// <summary>Whether this level was granted an anchor cut at all, spent or not (#213) - <see cref="PrismOffered"/>'s twin for the Cut.</summary>
        internal bool CutOffered { get; set; }

        /// <summary>
        /// Whether the dev build's pause row loaded a round into the gun during this attempt (#876). It marks the run: the
        /// ending's one funnel (<c>ShowResultScreen</c>) sends nothing to the online boards for it, because a dev build is not
        /// kept off them by being a dev build - one whose <c>Settings.json</c> names a server submits - and a score reached
        /// with a round no deal gave must never stand beside a played one. Nor does its ending, or its leaving before one,
        /// reach the online play counts (<c>PlayStatsSession</c>'s <c>online: false</c>); the local <c>Stats.json</c> still
        /// counts it. A level's own by construction: a retry builds a new run, with the magazine dealt afresh, and starts
        /// unmarked.
        /// </summary>
        internal bool DebugKindLoaded { get; set; }

        /// <summary>
        /// Whether <c>shotsleft=</c> opened this attempt near the end of its budget (#1292): balls are counted as fired that nobody
        /// fired, so its shots, its ending and its score are no play of the level either.
        /// </summary>
        internal bool OpenedShort { get; set; }

        /// <summary>
        /// Whether this attempt is played under a budget and a glass's step the command line gave (<c>pressure=</c>, #1389), a
        /// prototype's own: they are not the entry's, so nothing it ends with is a play of that level.
        /// </summary>
        internal bool OtherPressure { get; set; }

        /// <summary>
        /// Whether the command line hung this attempt in a wind (<c>wind=</c> over 0, #1427): the cluster sways, where every
        /// player's hangs still, so nothing it ends with is a play of the level the boards rank.
        /// </summary>
        internal bool TestingWind { get; set; }

        /// <summary>
        /// Whether a dev build's Scenery row had the scenery off while this attempt was played, at its start or at any step since
        /// (#1441, <see cref="SceneryRow"/>): no scene collider stands then, the roof over the island in the Big Top and the Cavern
        /// among them, which is what <c>nocolliders</c> is marked for. Never in a release, which draws the scenery whatever is stored.
        /// </summary>
        internal bool SceneryOff { get; set; }

        /// <summary>
        /// The launch words this attempt is played under that change what is played and have no mark of their own here, as the
        /// run log names them (<see cref="PlayChangingWords"/>, #1440), or null for none.
        /// </summary>
        internal string ChangedByWords { get; set; }

        /// <summary>
        /// Whether the level is one of the Extras chapters' (#1387): an unfinished level that is no part of the game. Said
        /// once, as the level is built (<c>GameplayScreen.BuildLevel</c>), and everything a session asks about it reads this:
        /// nothing of it leaves the machine, not its start, its ending, its leaving nor a clear sent late
        /// (<see cref="KeptOffline"/>), and its clear completes no chapter and no campaign. Its stars and best are still
        /// written to the save, where the level's own tile shows them and nothing counts them.
        /// </summary>
        internal bool OffTheBoards { get; set; }

        /// <summary>
        /// Whether nothing of this attempt goes to the online boards or the online play counts: it was not the game as dealt,
        /// or the level is on no board (<see cref="OffTheBoards"/>).
        /// </summary>
        internal bool KeptOffline =>
            DebugKindLoaded || OpenedShort || OtherPressure || TestingWind || SceneryOff || ChangedByWords != null || OffTheBoards;

        /// <summary>What of the attempt's own kept it from being the game as dealt, as the run log says it; empty for nothing.</summary>
        internal string NotAsDealt => string.Join(", ", new[]
        {
            DebugKindLoaded ? "the debug row" : null,
            OpenedShort ? "shotsleft=" : null,
            OtherPressure ? "pressure=" : null,
            TestingWind ? "wind=" : null,
            SceneryOff ? "the scenery turned off" : null,
            ChangedByWords,
        }.Where(mark => mark != null));

        /// <summary>
        /// Marks what the command line makes of this attempt, before anything reads it: its start is the first thing that would
        /// otherwise leave the machine. The benchmark's play is not marked (<see cref="Benchmark"/> is set first), whatever of
        /// these words reaches it: it writes no save, no play count and no board. <c>shotsleft=</c> marks where it takes the balls (<see cref="OpenShort"/>).
        /// </summary>
        internal void MarkFromLaunch(SessionTestOptions test)
        {
            if (Benchmark) return;

            OtherPressure = test.Pressure != null;
            TestingWind = test.WindScale > 0f;
            ChangedByWords = test.PlayChangedBy;
        }

        /// <summary>
        /// <c>shotsleft=</c> (#1292): counts balls as fired that nobody fired, until <paramref name="shotsLeft"/> are left of
        /// the budget, and marks the attempt if it took any. Once <see cref="Score"/> is the level's.
        /// </summary>
        internal void OpenShort(int? shotsLeft)
        {
            if (Benchmark || shotsLeft is not int left) return;

            while (Score.ShotsRemaining > left)
            {
                Score.Shot();
                OpenedShort = true;
            }
        }

        /// <summary>
        /// Whether this attempt is the benchmark's play (#1018, <c>GameplayScreen.BuildBenchmarkLevel</c>): a level played by
        /// nobody, which writes nothing a player's attempt writes - no play count, no record in the save, nothing to the
        /// online boards, no lesson, no chapter's opening seen. A level's own by construction, as <see cref="DebugKindLoaded"/>.
        /// </summary>
        internal bool Benchmark { get; set; }

        /// <summary>
        /// The line's rescue window (#1334) — <see cref="ClusterLineWatch"/>'s since #301/#302, so the level generator's sag gate
        /// decides a simulated run by running <i>this</i> rule rather than a second copy of it that could drift
        /// lenient. A field and not a property because it is a mutable struct the screen updates in place. It
        /// needed no reset even as the screen's field — every level begins with its cluster far above the line,
        /// so the first frame zeroes it — and now it has none to need.
        /// </summary>
        internal ClusterLineWatch LineWatch;

        /// <summary>Whether the run log has said the rescue window opened, so it says it once a crossing and says the end (#1334).</summary>
        internal bool LineWindowTold { get; set; }

        /// <summary>Whether the run log has said the spent window is waiting for a shot in the air, once a crossing (#1334).</summary>
        internal bool LineWaitTold { get; set; }

        /// <summary>Seconds this level has been running, for the staged loss the <c>lineloss=</c> argument asks
        /// for — advanced by <c>StepLineLoss</c>, on its own rather than read off <see cref="Seconds"/>, as it
        /// was before either moved here.</summary>
        internal float LineLossClock { get; set; }

        /// <summary>
        /// Whether the next ball to reach the line is heard touching the net (#669): false from that touch until the
        /// cluster's lowest ball is back up clear of the line, so a ball resting on it sounds once and not every frame.
        /// </summary>
        internal bool LineTouchArmed { get; set; } = true;
    }
}
