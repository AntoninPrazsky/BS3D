using Prazsky.BS3D.Scoring;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// Everything the end-of-level screen needs, taken as a snapshot the moment the level ends.
    /// <para>
    /// <b>A snapshot rather than a reference to the session, and the reason is not tidiness.</b> The level does
    /// not stop the instant it is cleared — the collapse is held on screen for a beat, and a player who keeps
    /// firing into the empty field meanwhile moves the balls remaining. A screen that read the score keeper
    /// when it was drawn printed a row that did not add up to the total above it, which is exactly what
    /// happened. Freezing the figures at the end of the level is what makes the arithmetic on the screen true.
    /// </para>
    /// <para>
    /// It also decouples the screen from where the session lives, which is about to move (#65).
    /// </para>
    /// </summary>
    internal readonly struct LevelResult
    {
        /// <summary>The field was emptied — which is the whole of passing a level since #111 retired the score gate.</summary>
        public readonly bool Cleared;

        /// <summary>
        /// Which level this was (#313): what the set calls it, and its 1-based place in that set. The page had
        /// neither, so a player who had just spent several minutes on a level was told only "CLEARED" — the one
        /// screen in the game guaranteed to be read at a level's end never said which level it was about.
        /// <para>
        /// Both come from <c>LevelSet.DisplayName</c> and the entry's own index, which is where the picker and
        /// the window title already take them from, so the three cannot disagree about what a level is called.
        /// The number is 0 and the name the built-in level's when no set was read at all.
        /// </para>
        /// </summary>
        public readonly string LevelName;
        public readonly int LevelNumber;

        /// <summary>
        /// And which level is next (#313), so the button offering it can say so. Empty when there is no next
        /// entry — which is also when the button is absent, so the two cannot contradict each other.
        /// <para>
        /// Filled whenever there IS a next entry, including one still behind its star gate: the player who is
        /// told the road is shut is exactly the player with a reason to want its name. Whether it is <i>shown</i>
        /// is <see cref="NextLevelUnlocked"/>'s business and the page's.
        /// </para>
        /// <para>
        /// The name alone and no number beside it, unlike <see cref="LevelName"/>: this one goes on a BUTTON,
        /// where "Next: Elephant" is a thing to press and "Next: Level 14 · Elephant" is a sentence. Where the
        /// player is in the set is already stated by the identity line above it.
        /// </para>
        /// </summary>
        public readonly string NextLevelName;

        /// <summary>Which limit ran out, already worded for a player — empty when the level was cleared.</summary>
        public readonly string FailureText;

        /// <summary>The words of a level lost on the budget, and of one lost at the net (#1356: the loss boundary's one name).</summary>
        public const string LOST_OUT_OF_BALLS = "You ran out of balls.";

        /// <inheritdoc cref="LOST_OUT_OF_BALLS"/>
        public const string LOST_AT_THE_NET = "The cluster reached the net.";

        /// <summary>
        /// The clear's star rating, 1–<see cref="Prazsky.BS3D.Scoring.StarRating.MAX"/> — the headline the
        /// player reads, where the score is the arithmetic under it. Zero on a failed level, which shows no
        /// stars at all rather than an empty row of them: four hollow stars reads as "rated terrible", and a
        /// loss is not a rating.
        /// </summary>
        public readonly int Stars;

        /// <summary>Whether this clear raised the level's recorded best — its score, its stars, or both.</summary>
        public readonly bool NewBest;

        /// <summary>
        /// How many balls the level started with (#385) — what <see cref="StarRating.Rate"/> sized this clear's
        /// floor against, and what <see cref="NextStarScore"/> needs to project the next one. Unread on a
        /// failed level, which earns no rating to sit above.
        /// </summary>
        public readonly int LevelBalls;

        /// <summary>There is another entry in the set to go to.</summary>
        public readonly bool HasNextLevel;

        /// <summary>
        /// Whether the campaign opens the next entry — this clear's own stars already counted, and the sequence
        /// rule (#347) asked as well. Decides whether "Next Level" is offered, and its false is what
        /// <see cref="UnlockNote"/> explains.
        /// </summary>
        public readonly bool NextLevelUnlocked;

        /// <summary>The next entry's gate, for the note under the total; 0 when there is no gate or no next level.</summary>
        public readonly int NextLevelMinStars;

        /// <summary>
        /// Whether what shuts the next entry is the <b>sequence</b> rather than the price (#397) — it lies past
        /// the campaign's frontier (<c>CampaignRules.IsLevelBeyondReach</c>), however many stars the player holds.
        /// <para>
        /// A clear moves the frontier past the level it cleared <i>only when that level was the frontier</i>.
        /// Replaying a level cleared out of order — the author's own save holds twenty-eight past its frontier,
        /// and the debug unlock leaves more behind it — clears a level the frontier is nowhere near, so the next
        /// entry stays shut by the sequence. The note used to quote the star gate regardless, and printed
        /// "unlocks at 150 ★ — you have 306": a reason its own two numbers refuted.
        /// </para>
        /// </summary>
        public readonly bool NextLevelBeyondReach;

        /// <summary>
        /// The campaign's frontier (#397) — the level that has to be finished first when
        /// <see cref="NextLevelBeyondReach"/> is true: its 1-based place and what the set calls it. Unread
        /// otherwise, where there is no level standing in the way to name.
        /// </summary>
        public readonly int FrontierLevelNumber;
        public readonly string FrontierLevelName;

        /// <summary>
        /// Whether this level may be skipped past — the campaign's relief valve (#347), one to a chapter. Only
        /// ever true on a level the player has <i>not</i> finished, so it is offered where it is meant: on a
        /// failure, beside Retry.
        /// </summary>
        public readonly bool CanSkip;

        /// <summary>The campaign's star total as of this result, this clear included.</summary>
        public readonly int TotalStars;

        /// <summary>
        /// The campaign's last level, cleared, of a set of more than one: the Extras' unfinished chapters stand behind it in
        /// the set and are no part of the ending (#1387). A single-level set is just a level cleared, and
        /// calling that a campaign's end overstates it.
        /// </summary>
        public readonly bool CampaignComplete;

        /// <summary>
        /// This clear was the one that finished its <b>block</b> (#184) — every level of the chapter cleared, and
        /// it was not already so before this one. The transition and not the state, so replaying the last level
        /// of a block already finished is an ordinary clear, which is what it is.
        /// <para>
        /// False on a set that names no blocks, on an Extras level (#1387: no milestone there), and false when
        /// <see cref="CampaignComplete"/> is true: the last
        /// block completing is also the campaign completing, and two milestones at once is one too many. The
        /// bigger of the two wins and the screen says so.
        /// </para>
        /// </summary>
        public readonly bool BlockComplete;

        /// <summary>What the finished block is called, and where it sits — only meaningful with <see cref="BlockComplete"/>.</summary>
        public readonly string BlockName;
        public readonly int BlockNumber, BlockCount;

        public readonly int Score, MatchedBalls, OrphanedBalls, StreakBonus;

        /// <summary>False on a level that granted unlimited shots, where there is no efficiency to reward.</summary>
        public readonly bool HadBudget;

        /// <summary>What was <b>awarded</b>, not what recomputing it now would give — see the type's summary.</summary>
        public readonly int UnusedShotsAwarded, CompletionBonusAwarded;

        /// <summary>
        /// What one unused ball was worth on this level (<c>ScoreKeeper.UnusedShotValue</c>), the factor the bonus is
        /// <see cref="UnusedShotsAwarded"/> times. A fact of the run rather than a rule (it is sized by the level's balls
        /// and budget, so the flat <see cref="ScoreKeeper.UnusedShotPoints"/> is only its fallback), which is why it is
        /// taken here and not worked back from the bonus: with no ball spare the bonus is 0 and says nothing of it.
        /// </summary>
        public readonly int UnusedShotValue;

        /// <summary>
        /// This ending was handed to the score service (#716): a clear, or a loss sent as an unfinished attempt. The
        /// result page's online plate is this ending's only when it is true - <c>OnlineSession.Result</c> otherwise
        /// still holds the answer to an earlier ending, which is how a loss came to stand under a previous clear's
        /// "Sending your score…" (#707).
        /// </summary>
        public readonly bool Submitted;

        /// <summary>The level's par in seconds (#1045), or null on a level with none, which has no time bonus.</summary>
        public readonly int? ParSeconds;

        /// <summary>
        /// The play clock's seconds the time bonus was paid for (#1045), in whole seconds begun as
        /// <see cref="ScoreKeeper.TimeBonusAt"/> counts them, so the row's "34 s" is the figure the bonus beside it was worked out
        /// from.
        /// </summary>
        public readonly int SecondsCounted;

        /// <summary>What the time bonus <b>awarded</b> at the clear (#1045, <c>ScoreKeeper.TimeBonusAwarded</c>).</summary>
        public readonly int TimeBonusAwarded;

        public LevelResult(bool cleared, string failureText, int stars, bool newBest, int levelBalls,
            string levelName, int levelNumber,
            bool hasNextLevel, bool nextLevelUnlocked, int nextLevelMinStars, int totalStars,
            bool nextLevelBeyondReach, int frontierLevelNumber, string frontierLevelName,
            bool canSkip,
            string nextLevelName,
            bool campaignComplete,
            bool blockComplete, string blockName, int blockNumber, int blockCount,
            int score, int matchedBalls, int orphanedBalls, int streakBonus,
            bool hadBudget, int unusedShotsAwarded, int completionBonusAwarded, int unusedShotValue,
            bool submitted = false, int? parSeconds = null, float seconds = 0f, int timeBonusAwarded = 0,
            bool offTheBoards = false)
        {
            OffTheBoards = offTheBoards;
            ParSeconds = parSeconds is > 0 ? parSeconds : null;
            SecondsCounted = (int)MathF.Ceiling(MathF.Max(0f, seconds));
            TimeBonusAwarded = timeBonusAwarded;

            Cleared = cleared;
            FailureText = failureText ?? string.Empty;
            LevelName = levelName ?? string.Empty;
            LevelNumber = levelNumber;
            NextLevelName = nextLevelName ?? string.Empty;
            Stars = stars;
            NewBest = newBest;
            LevelBalls = levelBalls;
            HasNextLevel = hasNextLevel;
            NextLevelUnlocked = nextLevelUnlocked;
            NextLevelMinStars = nextLevelMinStars;
            NextLevelBeyondReach = nextLevelBeyondReach;
            FrontierLevelNumber = frontierLevelNumber;
            FrontierLevelName = frontierLevelName ?? string.Empty;
            CanSkip = canSkip;
            TotalStars = totalStars;
            CampaignComplete = campaignComplete;

            //Never both. The last block finishing IS the campaign finishing, and the screen has one heading.
            BlockComplete = blockComplete && !campaignComplete;
            BlockName = blockName;
            BlockNumber = blockNumber;
            BlockCount = blockCount;

            Score = score;
            MatchedBalls = matchedBalls;
            OrphanedBalls = orphanedBalls;
            StreakBonus = streakBonus;
            HadBudget = hadBudget;
            UnusedShotsAwarded = unusedShotsAwarded;
            CompletionBonusAwarded = completionBonusAwarded;
            UnusedShotValue = unusedShotValue;
            Submitted = submitted;
        }

        public bool Failed => !Cleared;

        /// <summary>
        /// Whether the score breakdown is shown at all: whenever the field was cleared. A loss shows none of
        /// it — no completion bonus was awarded, and partial rows would explain a total nobody is being offered.
        /// </summary>
        public bool ShowsBreakdown => Cleared;

        /// <summary>
        /// A loss with nothing to account for. The total still has to be said, or the player is told they lost
        /// and nothing about how they did.
        /// </summary>
        public bool ShowsBareScore => Failed;

        /// <summary>
        /// The level's identity as one line (#313): its place and its name, or the name alone off a set, where
        /// a bare "0." would state a fact about nothing. Empty when there is no name to say, which is the only
        /// case the page hides the line for — <b>a failed level names itself exactly as a cleared one does</b>,
        /// the question "which one was that" being asked at least as often after a loss.
        /// </summary>
        public string LevelLine =>
            string.IsNullOrWhiteSpace(LevelName) ? string.Empty
            : LevelNumber > 0 ? $"{(OffTheBoards ? ExtrasCopy.LevelCaption(LevelNumber) : $"Level {LevelNumber}")} · {LevelName}"
            : LevelName;

        /// <summary>
        /// Whether the level is one of the Extras' unfinished chapters (#1387): on no board, so the page offers no boards and
        /// no way to turn them on for this clear, and <see cref="LevelLine"/> names it for what it is.
        /// </summary>
        public readonly bool OffTheBoards;

        //The page's other words that change with the ending, here beside the level line and the notes rather than inside
        //the page's tree (#806), so a test holds them to the typesetting rules (CopyRules, ResultCopyTests). The fixed ones
        //(Retry, Main Menu, the breakdown's captions, the online status lines) are still literals in ResultPage

        /// <summary>
        /// The verdict over the page: CLEARED or FAILED, CAMPAIGN COMPLETE, or on a finished block the chapter's own name
        /// (#184) — upper-cased here rather than authored in caps, so a set can name its blocks in prose.
        /// </summary>
        public string Heading =>
            CampaignComplete ? CampaignFinaleCopy.TITLE
            : BlockComplete && !string.IsNullOrWhiteSpace(BlockName) ? BlockName.ToUpperInvariant()
            : Cleared ? "CLEARED" : "FAILED";

        /// <summary>
        /// Which of how many chapters a finished one was (#184), or empty on any other ending. The player reads "chapter"
        /// everywhere (the picker, the skip, the Help page); "block" is the set's and the code's word (#1356, docs/glossary.md).
        /// </summary>
        public string MilestoneLine => BlockComplete ? $"Chapter {BlockNumber} of {BlockCount} complete" : string.Empty;

        /// <summary>The word under a run that beat every run before it (#926: in capitals, as the heading above it, because it is struck onto the page as a title).</summary>
        public const string NEW_BEST = "NEW BEST";

        /// <summary>The score reached, said on a loss (<see cref="ShowsBareScore"/>), or empty.</summary>
        public string BareScoreLine => ShowsBareScore ? $"Score {ScoreText.Of(Score)}" : string.Empty;

        /// <summary>What the skip on a failure costs (#347), said before it is pressed.</summary>
        public const string SKIP_NOTE = "Skipping spends this chapter’s one skip";

        /// <summary>
        /// What the next star of this level would cost (#385), or empty when there is none above this one — and since #1045, when
        /// the time bonus alone could pay it, how much faster the same clear would have had to be (<see cref="NextStarSecondsFaster"/>):
        /// "Next star at 12 300 (+800), or 3 s faster". Time is the lever four stars turn on, and this is where a player who has
        /// just missed one is told so in a number.
        /// <para>
        /// <b>It breaks at its comma or not at all</b> (#1148): every other space is a tie (<see cref="SpaceWrap.TIE"/>), the
        /// figures' group separators too, so where the plate is too narrow for the note on one line (the phone's split page) it
        /// is set as the score over the time, "Next star at 26 180 (+1 781)," over "or 3 s faster", and never parts a figure.
        /// </para>
        /// </summary>
        public string NextStarNote =>
            NextStarScore < 0 ? string.Empty
            : Tied($"Next star at {ScoreText.Of(NextStarScore)} (+{ScoreText.Of(NextStarGap)})")
              + (NextStarSecondsFaster > 0 ? ", " + Tied($"or {NextStarSecondsFaster} s faster") : string.Empty);

        /// <summary><paramref name="text"/> with every space a tie: a clause no line may part.</summary>
        private static string Tied(string text) => text.Replace(' ', SpaceWrap.TIE);

        /// <summary>
        /// The fewest whole seconds faster that would have earned the next star with everything else about the clear the same
        /// (#1045): the time bonus <see cref="ScoreKeeper.TimeBonusAt"/> pays at fewer seconds, against what it paid. −1 when there
        /// is no next star, no par, or not even a clear in no time at all would have reached it.
        /// </summary>
        public int NextStarSecondsFaster
        {
            get
            {
                if (!Cleared || ParSeconds == null || NextStarScore < 0) return -1;

                ScoreKeeper level = new(null, null, LevelBalls, ParSeconds);
                for (int faster = 1; faster <= SecondsCounted; faster++)
                    if (level.TimeBonusAt(SecondsCounted - faster) - TimeBonusAwarded >= NextStarGap) return faster;

                return -1;
            }
        }

        /// <summary>The breakdown's detail for the time bonus (#1045): the seconds it was paid for against the par, or a dash for a level with none.</summary>
        public string TimeDetail =>
            ParSeconds is int par ? $"{SecondsCounted} s · par {par} s" : "—";

        /// <summary>The breakdown's "count × worth" for the matched balls.</summary>
        public string MatchedDetail => $"{MatchedBalls} × {ScoreKeeper.MatchedBallPoints}";

        /// <summary>The breakdown's "count × worth" for the orphaned balls.</summary>
        public string OrphanedDetail => $"{OrphanedBalls} × {ScoreKeeper.OrphanedBallPoints}";

        /// <summary>
        /// The breakdown's "count × worth" for the balls left, or a dash for a level without a budget. The worth is the
        /// level's own price of a ball (<see cref="UnusedShotValue"/>), so the product is the figure beside it.
        /// </summary>
        public string UnusedDetail => HadBudget ? $"{UnusedShotsAwarded} × {UnusedShotValue}" : "—";

        /// <summary>
        /// The score the <b>next</b> star needs (#385), or -1 when there is nothing above the top to project
        /// towards — a four-star clear, or a level with no floor to measure at all
        /// (<see cref="StarRating.Rate"/>'s own <c>levelBalls &lt;= 0</c> case). <see cref="StarRating.Rate"/>'s
        /// arithmetic run in reverse, off the one threshold this clear's own <see cref="Stars"/> sits just
        /// under — so the projection can only ever agree with the rating that produced it.
        /// </summary>
        public int NextStarScore
        {
            get
            {
                if (LevelBalls <= 0) return -1;

                float nextMultiple = Stars switch
                {
                    1 => StarRating.TWO_STAR_FLOOR_MULTIPLE,
                    2 => StarRating.THREE_STAR_FLOOR_MULTIPLE,
                    3 => StarRating.FOUR_STAR_FLOOR_MULTIPLE,
                    _ => -1f,
                };

                return nextMultiple < 0
                    ? -1
                    : (int)MathF.Ceiling(ScoreKeeper.MatchedBallPoints * LevelBalls * nextMultiple);
            }
        }

        /// <summary>How many more points <see cref="NextStarScore"/> needs, or -1 alongside it when there is none.</summary>
        public int NextStarGap => NextStarScore < 0 ? -1 : NextStarScore - Score;

        /// <summary>
        /// How far the score stands from its own star's floor towards the next star's (#1308), 0 to 1: what the bar under the
        /// score card's total shows. 1 on a four-star clear, the bar full with nothing above it. -1 where there is no bar: a
        /// failure, or a level with no floor to measure (<see cref="StarRating.Rate"/>'s <c>levelBalls &lt;= 0</c> case). The
        /// floor is <see cref="StarRating.LeastScoreFor"/>, the rating's own boundary, and 0 under the second star.
        /// </summary>
        public float NextStarProgress
        {
            get
            {
                if (!Cleared || LevelBalls <= 0) return -1f;
                if (Stars >= StarRating.MAX) return 1f;

                int next = NextStarScore;
                if (next < 0) return -1f;

                int floor = Stars >= 2 ? StarRating.LeastScoreFor(Stars, LevelBalls) : 0;
                return next <= floor ? 1f : Math.Clamp((Score - floor) / (float)(next - floor), 0f, 1f);
            }
        }

        /// <summary>
        /// What the button offering the next level says (#313). It named no level at all — the player committed
        /// to starting one with nothing to want about it — and the name is the whole of the fix: "Next: Ghost"
        /// is a reason to press, where "Next Level" is a direction.
        /// <para>
        /// Falls back to the bare wording rather than to an empty button if the name is somehow missing, which
        /// keeps the label's correctness independent of the caller's filling this in.
        /// </para>
        /// </summary>
        public string NextLevelLabel =>
            string.IsNullOrWhiteSpace(NextLevelName) ? "Next Level" : $"Next: {NextLevelName}";

        /// <summary>
        /// Why the next level is not on offer, in a sentence — or empty when it is, or when there is none
        /// (the only two cases the Next Level button is not simply absent for a reason worth saying).
        /// <para>
        /// <b>It names the lock that actually holds</b> (#397) — the same one the level picker names for that
        /// entry, so the two surfaces cannot give one entry two different reasons: past the frontier it is the
        /// sequence and the level standing in the way, short of the price it is the price against what the
        /// player holds. The sequence is asked first for the picker's own reason — quoting a star price the
        /// player already holds reads as a bug rather than as a rule.
        /// </para>
        /// <para>
        /// <b>Two lines on purpose, the rule over the figures.</b> The plate it sits on is cut to the menu
        /// column, and a single sentence left to wrap broke wherever the width happened to fall — photographed
        /// as "Level 3 ·" over "Toadstool is next". The explicit break puts the level's name on a line of its own.
        /// And ties (#806, <see cref="SpaceWrap.TIE"/>): it is prose the page sets through <c>SpaceWrap</c>, so on a plate
        /// too narrow for a line a break never parts a price from its star or "Level" from its number.
        /// </para>
        /// </summary>
        public string UnlockNote =>
            !HasNextLevel || NextLevelUnlocked ? string.Empty
            : NextLevelBeyondReach
                ? string.IsNullOrWhiteSpace(FrontierLevelName)
                    ? "Levels open one at a time"
                    : $"Levels open one at a time\nLevel{SpaceWrap.TIE}{FrontierLevelNumber} · {FrontierLevelName} is next"
            : $"Next level unlocks at {NextLevelMinStars}{SpaceWrap.TIE}★\nYou have {TotalStars}";


        /// <summary>
        /// The skip button's caption. It names what the player is <b>going to</b> for the reason
        /// <see cref="NextLevelLabel"/> does — a destination is a decision, a direction is not — and the word
        /// "Skip" is kept in front of the name so it can never be mistaken for the Next Level button on the
        /// screen where both wordings would otherwise read alike.
        /// </summary>
        public string SkipLabel =>
            string.IsNullOrWhiteSpace(NextLevelName) ? "Skip Level" : $"Skip to: {NextLevelName}";
    }
}
