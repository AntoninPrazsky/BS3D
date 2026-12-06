using System;

namespace Prazsky.BS3D.Scoring
{
    /// <summary>
    /// One level's score and its ball budget: the whole of the game's rules for what a shot is worth.
    /// <para>
    /// It knows nothing about MonoGame, Bepu, a map or a frame — it is fed three events (<see cref="Shot"/>,
    /// <see cref="Landed"/>, <see cref="Missed"/>) and answers what the HUD and the result screen need. That is
    /// deliberate: the rules are the part of this game most likely to be argued about and retuned, and they
    /// have no business being another few hundred lines inside a <c>Game</c> subclass where they cannot be
    /// reasoned about — or later tested — on their own.
    /// </para>
    /// <para>
    /// <b>The three events do not all arrive at the same time.</b> A ball is spent the instant it leaves the
    /// barrel, but what it did takes a physics step or more to resolve, and a shot that misses everything
    /// resolves later still. So the budget is driven by <see cref="Shot"/> and the score by
    /// <see cref="Landed"/>/<see cref="Missed"/>, and wiring any two of them to one event would be wrong.
    /// </para>
    /// </summary>
    public sealed class ScoreKeeper
    {
        /// <summary>
        /// What one ball of the group the shot completed is worth. The player aimed at these.
        /// </summary>
        public const int MatchedBallPoints = 10;

        /// <summary>
        /// What one ball that fell because it lost its last anchor is worth — <b>double</b> a matched one.
        /// Cutting a support and collapsing half the cluster is the shot worth learning, and this is the rule
        /// that says so.
        /// </summary>
        public const int OrphanedBallPoints = 20;

        /// <summary>
        /// What one ball a blast destroyed is worth (#326) — <b>the same as a matched one, and deliberately
        /// not the orphan's double</b>.
        /// <para>
        /// The player aimed at these exactly as they aim at a group, so the matched rate is the honest one:
        /// what a bomb pays is in the <i>count</i>, which is already several times a normal group, and paying
        /// it at the orphan rate as well would pay the player twice for one shot. The orphan rate is not a
        /// "big drop" rate — it exists to reward the one shot in this game that has to be read for rather than
        /// aimed at, cutting a support, and a blast is the opposite of that: it is the shot that needs no
        /// reading at all.
        /// </para>
        /// <para>
        /// <b>⚠ This is the number to suspect first if a bomb level's star rating ever reads wrong</b>, and
        /// #173 is why the warning is here rather than in a commit message: the star rating was once ordered
        /// backwards against skill on every shipped level by a rate that read perfectly reasonably, and no
        /// individual number looked wrong. <c>Tools/ScoreSim</c> is the instrument, and it can only answer
        /// once a level with bombs in it actually ships — until then this rate is reasoned, not measured, and
        /// the shipped set is unaffected because <see cref="Landed"/>'s third argument defaults to zero.
        /// </para>
        /// </summary>
        public const int DestroyedBallPoints = 10;

        /// <summary>
        /// What one ball of glass the shot coloured is worth when it leaves with the group the shot completed (#1302, the
        /// owner's decision of 2026-12-06): <b>the falling rate, the same as <see cref="OrphanedBallPoints"/></b>, where it
        /// was paid as matched until then.
        /// <para>
        /// <b>Why</b>: a landing beside glass colours the whole body and the group takes it, so a shot through the glass of a
        /// padlock's keyhole released eleven matched balls (110) where the shot beside it, on the body alone, released nine
        /// matched and let the two of glass fall (90 + 40 = 130). The shot the glass exists to make worth aiming paid less.
        /// At the falling rate the two pay the same, and a ball that suits nothing thrown into two of glass pays 50, not 30.
        /// Not more than the falling rate: which of the two landings a shot gets is the lattice's doing as much as the aim's,
        /// and glass already takes any colour and keeps the streak, so a premium would make it the best shot whatever is in
        /// the gun.
        /// </para>
        /// <para>
        /// ⚠ <b>The result page shows these in the detached row</b> (<see cref="FallingRateBalls"/>), whose figure is a count
        /// times <see cref="OrphanedBallPoints"/>: so the two rates are one constant, and a test holds them equal.
        /// </para>
        /// </summary>
        public const int GlassBallPoints = OrphanedBallPoints;

        /// <summary>
        /// Each ball still unfired when a level is cleared, when the level's own size is not known. Efficiency
        /// has to be worth something — see <see cref="UnusedShotValue"/> for what replaced this flat figure
        /// wherever the size <i>is</i> known, and why it had to.
        /// </summary>
        public const int UnusedShotPoints = 50;

        /// <summary>
        /// How high the streak can climb. Capped so a long level cannot run away with a score that makes every
        /// earlier shot irrelevant.
        /// </summary>
        public const int MaxMultiplier = 5;

        /// <summary>
        /// How much the streak gains per landing. <b>Two, not one, and #173 is why.</b> The multiplier
        /// multiplies every point a shot scores, and a level's total base points barely change with how it is
        /// cleared — every ball drops either way — so the score is really <c>base × the average multiplier</c>,
        /// and the ×1 start is <i>amortised over the shot count</i>. A long grind spends almost all of its
        /// shots at the cap and averages near 5; a four-shot clear averaged 2.5. That made the rating rise
        /// with the number of shots taken on <b>all thirteen shipped levels</b> — ordered backwards against
        /// skill. Climbing by two shortens the ramp to two landings and most of that dilution with it.
        /// </summary>
        public const int MultiplierStep = 2;

        /// <summary>
        /// What one unused shot is worth, as a multiple of <b>the balls an average shot of this level would
        /// have cleared</b>. A flat figure could not do this job: 50 points is a fifth of an average shot on
        /// One and a fiftieth of one on Onion, so it meant something different on every level and far too
        /// little on all of them. Tied to the level's own size it is the same statement everywhere — "not
        /// needing a shot is worth a shot".
        /// <para>
        /// <b>One shot since #1045 (rules v2), four before.</b> At four it added about three floor multiples to every
        /// clear that did not run the budget down (the owner's median clear: 3.0 of its 7.9), and that alone carried
        /// almost every clear over the four-star line. Time now charges for extra shots (<see cref="TimeBonusAt"/>:
        /// every shot costs seconds), so the unused balls only have to say that a ball not needed is still worth one.
        /// </para>
        /// </summary>
        public const int UnusedShotWorthInShots = 1;

        /// <summary>
        /// The most the time bonus can pay (#1045), as a multiple of the level's floor (<see cref="MatchedBallPoints"/> ×
        /// its balls, <see cref="StarRating"/>'s yardstick): ten, which is 100 points a ball of the level. Ten floors
        /// against the four-star line's eleven (<see cref="StarRating.FOUR_STAR_FLOOR_MULTIPLE"/>) is the owner's option B
        /// of 2026-11-17: a clean clear in the shots a casual player takes earns four stars at about three quarters of par,
        /// and no clear earns them at twice par.
        /// </summary>
        public const int TimeBonusWorthInFloors = 10;

        /// <summary>
        /// How many pars the time bonus drains over (#1045): whole at the start, half gone at par, gone at twice par and
        /// never below zero. A level with no par (<c>LevelSetEntry.Par</c> absent) has no time bonus at all.
        /// </summary>
        public const int TimeBonusZeroAtPars = 2;

        /// <summary>
        /// Which version of these rules a score was made under (#549), sent with every online clear beside the
        /// level's <c>LevelIdentity</c>, and part of what an online board is keyed by (#542).
        /// <para>
        /// <b>⚠ Bump it in the same commit as any change to a rate or a rule in this class</b> — a point value, the
        /// multiplier's step or cap, what an unused shot is worth, which events score. A score made under one set
        /// of rules cannot be ranked against one made under another, so a bump starts every board afresh (the old
        /// ones are kept, never merged); forgetting it ranks the two against each other silently. #173 and #326
        /// would each have been one. <see cref="ScoreCeiling"/> is re-derived in the same commit, and
        /// <c>Tools/ScoreSim</c> prints this number in its header so a run's output says which rules it rated.
        /// A change to <see cref="StarRating"/>'s thresholds is <b>not</b> a bump: the boards rank scores, not
        /// stars.
        /// </para>
        /// <para>
        /// <b>2 since #1045</b>: the time bonus (<see cref="TimeBonusAt"/>) and <see cref="UnusedShotWorthInShots"/> four to
        /// one. <b>3 since #1302</b>: glass a shot colours is paid at the falling rate (<see cref="GlassBallPoints"/>). A
        /// save's best carries the version it was made under (<c>LevelBest.Rules</c>), so a best of an older version is never
        /// compared with a score of this one.
        /// </para>
        /// </summary>
        public const int RulesVersion = 3;

        /// <summary>
        /// A bound <b>above</b> every score a clear of a level can reach (#549) — what the online service refuses a
        /// submission over, so a real score must never reach it. Not the best clean clear: a loose bound is safe,
        /// a tight one would refuse a player who found a better line than the simulator did.
        /// <para>
        /// <b>Every term of the rules at its maximum</b>, and the next rule change re-derives it from this list:
        /// <list type="bullet">
        /// <item>Balls that can score: the level's own and <b>every ball the budget can fire</b> — a shot ball
        /// sticks and can later fall with a group, and nothing else ever adds a ball to the field (the contact
        /// handler's attach is the one door, and the power-ups there are — the Prism (#1273), which turns a round the
        /// budget already counts into a rainbow ball, and the Cut (#213, a storey since #692), which turns a round into one
        /// that destroys a ball instead of adding one — add no ball and spend no shot beyond the one fired).</item>
        /// <item>Each at the richest rate there is (<see cref="OrphanedBallPoints"/> and <see cref="GlassBallPoints"/> today;
        /// the largest of the four, so a retuned rate cannot slip under it) and at <see cref="MaxMultiplier"/> throughout, ignoring
        /// the ramp from ×1.</item>
        /// <item>The completion bonus with the whole budget unused but the one shot a clear needs, at this level's
        /// <see cref="UnusedShotValue"/> — although those unused shots are the very ones the first term counted
        /// as fired.</item>
        /// <item>The whole time bonus (#1045), as at the first second of the level: <see cref="TimeBonusMax"/>, on a level
        /// with a par.</item>
        /// </list>
        /// Counting the budget twice is what makes it loose: <c>Tools/ScoreSim</c> prints each level's best simulated
        /// clear as a share of it, which is also the check that no term was overcounted by orders of magnitude.
        /// </para>
        /// <para>
        /// <b>At a claimed time it is tighter</b> (<see cref="ScoreCeilingAt"/>): the time bonus a clear of that many seconds
        /// can have, in place of the whole of it. That is what the service checks a clear against, since a time in the score
        /// makes a forged short duration worth points.
        /// </para>
        /// </summary>
        /// <param name="levelBalls">Balls the level starts with.</param>
        /// <param name="shotBudget">The entry's <c>shots</c>. An unlimited budget has no ceiling — any number of
        /// shots can stick and fall — so there is no overload for one.</param>
        /// <param name="parSeconds">The entry's <c>par</c>, or null for a level with no time bonus.</param>
        public static int ScoreCeiling(int levelBalls, int shotBudget, int? parSeconds = null) =>
            ScoreCeilingAt(levelBalls, shotBudget, parSeconds, 0f);

        /// <summary>
        /// <see cref="ScoreCeiling"/> for a clear of <paramref name="seconds"/> on the play clock (#1045): every term at its
        /// maximum but the time bonus, which is what a clear of that many seconds is paid (<see cref="TimeBonusAt"/>).
        /// </summary>
        public static int ScoreCeilingAt(int levelBalls, int shotBudget, int? parSeconds, float seconds)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(levelBalls);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(shotBudget);

            ScoreKeeper level = new(shotBudget, null, levelBalls, parSeconds);

            int richestBall = Math.Max(Math.Max(OrphanedBallPoints, GlassBallPoints), Math.Max(MatchedBallPoints, DestroyedBallPoints));
            long landings = (long)(levelBalls + shotBudget) * richestBall * MaxMultiplier;
            long bonus = (long)(shotBudget - 1) * level.UnusedShotValue;

            return (int)Math.Min(int.MaxValue, landings + bonus + level.TimeBonusAt(seconds));
        }

        private readonly int? _shotBudget;
        private readonly int? _ceilingStep;
        private readonly int _levelBalls;
        private readonly int? _parSeconds;

        /// <param name="shotBudget">
        /// Balls the level grants, or <c>null</c> for unlimited — which is what an entry that authors no
        /// <c>shots</c> rule means. Unlimited leaves <see cref="ShotsRemaining"/> null and
        /// <see cref="OutOfShots"/> false for ever.
        /// </param>
        /// <param name="ceilingStep">
        /// Shots between two descents of the glass ceiling, or <c>null</c> for a ceiling that holds still —
        /// which is what an entry that authors no <c>ceilingStep</c> rule means. The descent is driven off
        /// <see cref="ShotsFired"/> by <see cref="StepCeilingThisShot"/>, so the rule is read here exactly as the
        /// budget is.
        /// </param>
        /// <param name="levelBalls">
        /// How many balls the level started with, which is what sizes <see cref="UnusedShotValue"/>. Zero or
        /// unknown falls back to the flat <see cref="UnusedShotPoints"/>, so a caller that cannot say — the
        /// built-in fallback cluster, a test — still scores rather than dividing by nothing.
        /// </param>
        /// <param name="parSeconds">
        /// The level's par time in seconds (#1045, the entry's <c>par</c>), or <c>null</c> for a level with none, which has
        /// no time bonus (<see cref="TimeBonusAt"/> is zero). Zero or less is no par either.
        /// </param>
        public ScoreKeeper(int? shotBudget = null, int? ceilingStep = null, int levelBalls = 0, int? parSeconds = null)
        {
            _shotBudget = shotBudget;
            _ceilingStep = ceilingStep;
            _levelBalls = levelBalls;
            _parSeconds = parSeconds is > 0 ? parSeconds : null;
        }

        /// <summary>The level's par time in seconds (#1045), or null for a level with none and so no time bonus.</summary>
        public int? ParSeconds => _parSeconds;

        /// <summary>
        /// The time bonus at the level's first second (#1045): <see cref="TimeBonusWorthInFloors"/> floors, which is what
        /// <see cref="TimeBonusAt"/> drains from. Zero on a level with no par or no balls.
        /// </summary>
        public int TimeBonusMax => _parSeconds.HasValue && _levelBalls > 0 ? TimeBonusWorthInFloors * MatchedBallPoints * _levelBalls : 0;

        /// <summary>
        /// What a clear after <paramref name="seconds"/> on the play clock is paid for its time (#1045, the owner's rule of
        /// 2026-11-02, option B of 2026-11-17): <see cref="TimeBonusMax"/> × (1 − t / (<see cref="TimeBonusZeroAtPars"/> × par)),
        /// never below zero, in whole points. The faster the clear, the bigger the bonus: half of it at par, none at twice par.
        /// <para>
        /// <b>t is counted in whole seconds begun</b>, so the bonus steps down once a second and the figure the HUD shows
        /// during the second is exactly what a clear in it is paid (the readout is rebuilt once a second, never a frame). It
        /// is the play clock's seconds, which stand still under every camera takeover (<c>PlayClock</c>), so the camera
        /// following falling balls costs nothing. Rounding up never pays more than the exact time would, so a service that
        /// checks a clear against the ceiling at the exact claimed time (<see cref="ScoreCeilingAt"/>) never refuses one.
        /// </para>
        /// </summary>
        public int TimeBonusAt(float seconds)
        {
            int max = TimeBonusMax;
            if (max == 0) return 0;

            long zeroAt = (long)TimeBonusZeroAtPars * _parSeconds.Value;
            double begun = Math.Ceiling(Math.Max(0.0, seconds));
            if (double.IsNaN(begun) || begun >= zeroAt) return 0;

            return (int)(max * (zeroAt - (long)begun) / zeroAt);
        }

        /// <summary>The time bonus that was awarded at the clear (#1045), recorded as <see cref="CompletionBonusAwarded"/> is.</summary>
        public int TimeBonusAwarded { get; private set; }

        /// <summary>The play clock's seconds the time bonus was awarded for (#1045).</summary>
        public float TimeBonusSeconds { get; private set; }

        /// <summary>
        /// Adds <see cref="TimeBonusAt"/> <paramref name="seconds"/> to the score (#1045). Called when a level is actually
        /// cleared, beside <see cref="AwardCompletionBonus"/>, and by nothing else: a failed level gets no bonus. Into the base
        /// score as well, like the completion bonus, so <see cref="StreakBonus"/> stays what the streak earned.
        /// </summary>
        /// <returns>What was added.</returns>
        public int AwardTimeBonus(float seconds)
        {
            TimeBonusSeconds = seconds;
            TimeBonusAwarded = TimeBonusAt(seconds);

            BaseScore += TimeBonusAwarded;
            Score += TimeBonusAwarded;

            return TimeBonusAwarded;
        }

        /// <summary>
        /// What one unused shot is worth on <i>this</i> level: <see cref="UnusedShotWorthInShots"/> times the
        /// balls an average shot of it would have cleared. Falls back to the flat <see cref="UnusedShotPoints"/>
        /// when the level's size or budget is unknown.
        /// </summary>
        public int UnusedShotValue =>
            _levelBalls > 0 && _shotBudget is > 0
                ? UnusedShotWorthInShots * MatchedBallPoints * _levelBalls / _shotBudget.Value
                : UnusedShotPoints;

        /// <summary>Points awarded so far, streak included.</summary>
        public int Score { get; private set; }

        /// <summary>
        /// What <see cref="Score"/> would have been with the multiplier never leaving ×1. Its difference from
        /// the score is exactly what the streak earned, which is the line a result screen wants to show.
        /// </summary>
        public int BaseScore { get; private set; }

        /// <summary>What the streak has been worth: <see cref="Score"/> less <see cref="BaseScore"/>.</summary>
        public int StreakBonus => Score - BaseScore;

        /// <summary>
        /// What the <b>next</b> scoring shot will be multiplied by. A shot is awarded at the multiplier
        /// standing when it lands and raises it afterwards, so this reads forward — which is the useful thing
        /// for a player to see, and why the applied multiplier is returned from <see cref="Landed"/> rather
        /// than read off here after the fact.
        /// </summary>
        public int Multiplier { get; private set; } = 1;

        public int ShotsFired { get; private set; }

        /// <summary>Balls left in the budget, or <c>null</c> when the level grants unlimited ones.</summary>
        public int? ShotsRemaining => _shotBudget.HasValue ? Math.Max(0, _shotBudget.Value - ShotsFired) : null;

        /// <summary>
        /// Whether the budget is spent. Note this does <b>not</b> stop anything firing — refusing the shot and
        /// ending the level is the lose condition's business, not the scorer's.
        /// </summary>
        public bool OutOfShots => ShotsRemaining is <= 0;

        /// <summary>Balls of the group the player completed, over the whole level, less the glass among them
        /// (<see cref="GlassBalls"/>).</summary>
        public int MatchedBalls { get; private set; }

        /// <summary>Balls of glass the player's shots coloured that left with the group they completed, over the whole
        /// level (#1302): paid at <see cref="GlassBallPoints"/>.</summary>
        public int GlassBalls { get; private set; }

        /// <summary>
        /// The balls paid at the falling rate, over the whole level: those that fell when their support was cut and the glass
        /// the shots coloured (#1302). What the result page's detached row counts, at <see cref="OrphanedBallPoints"/> a ball.
        /// </summary>
        public int FallingRateBalls => OrphanedBalls + GlassBalls;

        /// <summary>Balls that fell because their support was cut, over the whole level.</summary>
        public int OrphanedBalls { get; private set; }

        /// <summary>Balls a blast took out by geometry, over the whole level (#326).</summary>
        public int DestroyedBalls { get; private set; }

        /// <summary>A ball has left the barrel. Counts against the budget and nothing else.</summary>
        public void Shot() => ShotsFired++;

        /// <summary>
        /// Whether the shot just fired (after <see cref="Shot"/>) is one that steps the ceiling down. True on
        /// every <c>ceilingStep</c>-th shot; false when the rule is absent (a ceiling that holds still) or the
        /// shot count has not reached the next step. Read here rather than in the game so the rule and the budget
        /// it couples to live in one place — see <see cref="ScoreKeeper"/>'s class doc.
        /// </summary>
        public bool StepCeilingThisShot() => _ceilingStep.HasValue && _ceilingStep.Value > 0 && ShotsFired % _ceilingStep.Value == 0;

        /// <summary>
        /// Shots until the ceiling's next descent, or <c>null</c> when the ceiling holds still. Reads forward,
        /// like <see cref="Multiplier"/>: it is the number a player is holding against, not the count already gone.
        /// </summary>
        public int? ShotsToNextCeiling =>
            _ceilingStep.HasValue && _ceilingStep.Value > 0
                ? _ceilingStep.Value - (ShotsFired % _ceilingStep.Value)
                : null;

        /// <summary>
        /// A shot has landed in the lattice. <paramref name="matched"/> is the group it completed,
        /// <paramref name="orphaned"/> everything that fell with it, and <paramref name="destroyed"/> what a
        /// blast took out by geometry (#326); all three zero means it stuck without doing anything, which is a
        /// spent shot and breaks the streak exactly as a miss does. <paramref name="glass"/> is how many of the
        /// <paramref name="matched"/> were glass this landing coloured (#1302), paid at <see cref="GlassBallPoints"/>; a
        /// colouring that completes no group is still a spent shot, since it is not in <paramref name="matched"/>.
        /// <para>
        /// <b>⚠ The spent-shot door reads matched OR destroyed, and getting that wrong would have been silent.</b>
        /// A shot that sets off a bomb and completes no group at all is a shot that did exactly what the player
        /// aimed it at — the door read <c>matched &lt;= 0</c> alone until #326, which would have called every
        /// such shot a miss, broken the streak on it and awarded nothing for a third of the cluster.
        /// </para>
        /// </summary>
        /// <returns>What was awarded, and the multiplier it was awarded at — which is what a floating score
        /// popup needs, and is not the same as <see cref="Multiplier"/> once this returns.</returns>
        public ScoreAward Landed(int matched, int orphaned, int destroyed = 0, int glass = 0)
        {
            if (matched <= 0 && destroyed <= 0)
            {
                Missed();
                return default;
            }

            //Glass is counted among the group it left with, so it can never be more than the group
            glass = Math.Clamp(glass, 0, Math.Max(0, matched));

            MatchedBalls += matched - glass;
            GlassBalls += glass;
            OrphanedBalls += orphaned;
            DestroyedBalls += destroyed;

            int applied = Multiplier;
            int basePoints = (matched - glass) * MatchedBallPoints + glass * GlassBallPoints
                             + orphaned * OrphanedBallPoints + destroyed * DestroyedBallPoints;

            BaseScore += basePoints;
            Score += basePoints * applied;

            //Awarded first, raised after: the shot that starts a streak scores at ×1 and it is *continuing*
            //that pays. Raising first would make a single lucky shot worth double and there would be no streak
            //to speak of.
            if (Multiplier < MaxMultiplier) Multiplier = Math.Min(MaxMultiplier, Multiplier + MultiplierStep);

            return new ScoreAward(basePoints * applied, applied);
        }

        /// <summary>
        /// A shot resolved without dropping anything — it missed the cluster, hit the island or the glass, or
        /// stuck without completing a group. The streak is over.
        /// <para>
        /// Every shot must reach this or <see cref="Landed"/> exactly once, or a streak survives on shots the
        /// player never landed. Whoever owns the balls in flight owns that guarantee.
        /// </para>
        /// </summary>
        public void Missed() => Multiplier = 1;

        /// <summary>
        /// What clearing the level right now would add for the balls left unfired. Zero on an unlimited
        /// budget — there is no efficiency to reward when nothing was scarce.
        /// </summary>
        public int CompletionBonus() => ShotsRemaining.GetValueOrDefault() * UnusedShotValue;

        /// <summary>
        /// The bonus that was actually awarded, and the balls it was awarded for. Recorded rather than
        /// recomputed, because <b>the level does not stop the instant it is cleared</b>: the collapse is held
        /// on screen for a beat, and a player who keeps firing into the empty field meanwhile moves
        /// <see cref="ShotsRemaining"/>. A result screen that calls <see cref="CompletionBonus"/> again when it
        /// is drawn then prints a row that does not add up to the total above it — which is exactly what it did.
        /// </summary>
        public int CompletionBonusAwarded { get; private set; }

        /// <inheritdoc cref="CompletionBonusAwarded"/>
        public int UnusedShotsAwarded { get; private set; }

        /// <summary>
        /// Adds <see cref="CompletionBonus"/> to the score. Called when a level is actually cleared, and by
        /// nothing else — a failed level gets no bonus, which is most of what makes the bonus mean anything.
        /// </summary>
        /// <returns>What was added.</returns>
        public int AwardCompletionBonus()
        {
            UnusedShotsAwarded = ShotsRemaining.GetValueOrDefault();
            CompletionBonusAwarded = CompletionBonus();

            BaseScore += CompletionBonusAwarded;
            Score += CompletionBonusAwarded;

            return CompletionBonusAwarded;
        }
    }

    /// <summary>What one landing was worth, and the multiplier it was worth it at.</summary>
    public readonly struct ScoreAward
    {
        public readonly int Points;

        /// <summary>The multiplier actually applied — the one a popup should print beside the points.</summary>
        public readonly int Multiplier;

        public ScoreAward(int points, int multiplier)
        {
            Points = points;
            Multiplier = multiplier;
        }

        public bool Scored => Points > 0;

        public override string ToString() => $"+{Points} ×{Multiplier}";
    }
}
