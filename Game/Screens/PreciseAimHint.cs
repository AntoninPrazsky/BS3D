namespace BS3D.Screens
{
    /// <summary>
    /// <b>When the precise-aim hint is due</b>, by either of two doors.
    /// <list type="bullet">
    /// <item><description><b>The misses</b> (#1012, the owner's rule of 2026-10-28): <b>when a shot makes no match more than twice,
    /// show the hint to aim with the right button.</b> So the hint is due on the <see cref="MISSES_IN_A_ROW"/>th shot in a row that
    /// drops nothing, fired outside precise aim. A shot that scores, or one fired from the lean (<see cref="LEANED_BLEND"/>),
    /// starts the count again: the player is matching, or already doing what the hint says.</description></item>
    /// <item><description><b>The clock</b> (#1332, the owner's rule of 2026-12-07): the game is faster and more fun from the lean,
    /// so the hint is also due once the player has spent more than <see cref="OUTSIDE_SECONDS"/> of play outside it
    /// (<see cref="NoteFrame"/>). The overview stays the player's to take, to see the island, the cluster and the gun; the card
    /// only says, every <see cref="OUTSIDE_SECONDS"/>, that the lean is there. This replaces #1012's "counted in shots, never in
    /// seconds".
    /// <para>
    /// <b>The clock starts with the level's first shot.</b> Before it the player is reading the level, the one look from afar the
    /// owner's note names as valid, and a scripted run that fires nothing (every <c>shot=</c> capture an agent takes past ten
    /// seconds) would otherwise carry the card across the top of its frame.
    /// </para></description></item>
    /// </list>
    /// Showing the hint starts both counts again, so the next showing needs a fresh run of misses or a fresh
    /// <see cref="OUTSIDE_SECONDS"/> outside the lean. Pure, a handful of fields, no allocation.
    /// </summary>
    internal sealed class PreciseAimHint
    {
        /// <summary>The unscored shots in a row, fired outside the lean, that show the hint: "more than twice".</summary>
        public const int MISSES_IN_A_ROW = 3;

        /// <summary>
        /// How far precise aim's blend must be in for the player to count as in the lean: a shot leaving at it or past it is fired
        /// from the lean, and a frame at it or past it is not a frame outside it.
        /// </summary>
        public const float LEANED_BLEND = 0.5f;

        /// <summary>The seconds of play outside the lean that show the hint (#1332): the owner's "more than 10 seconds".</summary>
        public const float OUTSIDE_SECONDS = 10f;

        private int _misses;
        private float _outside;
        private bool _fired;

        //Whether each shot still in the air left from the lean, oldest first: shots resolve in the order they were fired,
        //so two in the air at once are each judged by their own lean. A ring of a fixed size, so nothing is allocated; a
        //shot fired past it (more in the air than any hand fires) is judged as not leaned
        private const int IN_FLIGHT = 16;
        private readonly bool[] _leaned = new bool[IN_FLIGHT];
        private int _oldest, _inFlight;

        /// <summary>The unscored shots in a row fired outside the lean, for the log line.</summary>
        public int MissesInARow => _misses;

        /// <summary>A shot has left the barrel; <paramref name="leaned"/> says it was fired from precise aim.</summary>
        public void NoteShotFired(bool leaned)
        {
            _fired = true;
            if (_inFlight == IN_FLIGHT) return;

            _leaned[(_oldest + _inFlight) % IN_FLIGHT] = leaned;
            _inFlight++;
        }

        /// <summary>
        /// The shot last fired has resolved, <paramref name="scored"/> or dropping nothing. Returns whether the hint is due:
        /// this is the <see cref="MISSES_IN_A_ROW"/>th shot in a row that dropped nothing outside the lean.
        /// </summary>
        public bool NoteShotResolved(bool scored)
        {
            bool leaned = false;
            if (_inFlight > 0)
            {
                leaned = _leaned[_oldest];
                _oldest = (_oldest + 1) % IN_FLIGHT;
                _inFlight--;
            }

            if (scored || leaned)
            {
                _misses = 0;
                return false;
            }

            return ++_misses >= MISSES_IN_A_ROW;
        }

        /// <summary>The seconds of play spent outside the lean since the player was last in it, or the hint last shown.</summary>
        public float SecondsOutside => _outside;

        /// <summary>
        /// One frame of the clock (#1332), <paramref name="elapsed"/> seconds long. Returns whether the hint is due: more than
        /// <see cref="OUTSIDE_SECONDS"/> of play outside the lean.
        /// <para>
        /// <paramref name="leaned"/> (precise aim's blend at <see cref="LEANED_BLEND"/> or past it) starts the clock again: the player
        /// is doing what the hint says. Unless <paramref name="counting"/>, the clock holds where it is: something else has the
        /// player's attention or the lean cannot be taken (a card, a camera takeover, a decided level), and none of that is time
        /// the player chose the overview. Held, not started again, so a card arriving at the ninth second does not buy ten more.
        /// Before the level's first shot (<see cref="NoteShotFired"/>) it does not run at all (the class remarks).
        /// </para>
        /// </summary>
        public bool NoteFrame(float elapsed, bool leaned, bool counting)
        {
            if (leaned)
            {
                _outside = 0f;
                return false;
            }

            if (!counting || !_fired) return false;

            _outside += elapsed;
            return _outside > OUTSIDE_SECONDS;
        }

        /// <summary>The hint has been put on screen: the next one needs a fresh run of misses or a fresh spell outside the lean.</summary>
        public void NoteShown()
        {
            _misses = 0;
            _outside = 0f;
        }

        /// <summary>A level is starting: a run of misses or a spell outside the lean on the last level is not this level's.</summary>
        public void BeginLevel()
        {
            _misses = 0;
            _outside = 0f;
            _fired = false;
            _oldest = _inFlight = 0;
        }
    }
}
