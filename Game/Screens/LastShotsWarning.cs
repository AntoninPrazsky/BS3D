using System;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>The warning at the last three shots</b> (#1292): once a level, when the budget first falls to <see cref="SHOTS"/>, the
    /// player is told in five ways at once: a toast over the aim point, a glance of the camera at the barrel's glass
    /// (<see cref="Effects.BarrelGlance"/>), the keyboard flashing red (<see cref="Lighting.KeyLightModel"/>), a buzz of the pad and
    /// a sound (<see cref="Audio.LastShotsSynth"/>). This is the rule and the one clock all five are read off: pure, so the tests
    /// hold it without a session.
    /// <para>
    /// The owner's ask of 2026-12-02: the player runs out without having noticed. The count in the corner grows at five and takes
    /// the accent at two, and nobody who is aiming looks at the corner.
    /// </para>
    /// <para>
    /// <b>It waits for the shot that leaves three to be over</b> (<see cref="Update"/>). Told on the trigger, the glance would take
    /// the eye off the very ball the player has just fired, the buzz would be lost under the shot's own, and a shot that clears
    /// the level would be warned about. So it waits until nothing else has been speaking (the ball in the air, a lost streak's
    /// words, the glass stepping down) for <see cref="SETTLE_SECONDS"/>, but for at most <see cref="QUIET_SECONDS"/>, because a
    /// player who fires without pausing is exactly the one it is for. And it waits for as long as a camera takeover has the lens. It is never given on a decided
    /// level, nor once the last ball is spent.
    /// </para>
    /// <para>
    /// <b>What it says is the count as it stands</b> (<see cref="Caption"/>): a player who fired again while it waited is told
    /// two, not three.
    /// </para>
    /// </summary>
    internal sealed class LastShotsWarning
    {
        /// <summary>
        /// The balls left that it is given at. A level whose budget is no bigger never falls to it, so it is never warned; the
        /// shortest budget in the shipped set is twenty.
        /// </summary>
        internal const int SHOTS = 3;

        /// <summary>How many times the sound strikes and the keyboard flashes (once for each ball that is left) and how far apart, in seconds.</summary>
        internal const int STRIKES = SHOTS;
        internal const float STRIKE_SECONDS = 0.4f;

        /// <summary>
        /// How long nothing else may have been speaking before it does, in seconds: a ball lands within a tenth of a second of being
        /// fired, and what it did there, the award and the balls it freed, is read in the moment after.
        /// </summary>
        internal const float SETTLE_SECONDS = 0.8f;

        /// <summary>The longest it waits for that, in seconds with the lens free.</summary>
        internal const float QUIET_SECONDS = 2f;

        /// <summary>How long the toast stands if the player does not fire, its arrival and its leaving counted in.</summary>
        internal const float STAND_SECONDS = 2.4f;

        internal const float ARRIVE_SECONDS = 0.2f;
        internal const float LEAVE_SECONDS = 0.25f;

        /// <summary>The toast's second line: what running out means.</summary>
        internal const string DETAIL = "Run out and the level is lost";

        private bool _told;
        private bool _due;
        private float _waited, _quiet;
        private bool _running;
        private bool _standing;
        private float _age;
        private float _presence;

        /// <summary>Whether it has been given: from then on the level has no other.</summary>
        internal bool Told => _told;

        /// <summary>Whether it is due and waiting for its moment.</summary>
        internal bool Waiting => _due;

        /// <summary>Whether the strikes are still going, which is what the keyboard flashes by.</summary>
        internal bool Striking => _running && _age < STRIKES * STRIKE_SECONDS;

        /// <summary>Seconds since it was given.</summary>
        internal float Age => _age;

        /// <summary>How present the toast is, 0 gone to 1 fully up.</summary>
        internal float Presence => _presence;

        /// <summary>The toast's first line.</summary>
        internal string Caption { get; private set; } = CaptionFor(SHOTS);

        /// <summary>The line for <paramref name="left"/> balls, in the corner readout's own words.</summary>
        internal static string CaptionFor(int left) => left == 1 ? "LAST BALL" : $"{left} BALLS LEFT";

        /// <summary>
        /// One strike's light at <paramref name="age"/>, 0 to 1: full from each strike's instant for nearly half of it, then out
        /// before the next, so the flashes are told apart. 0 before the first and after the last.
        /// </summary>
        internal static float Strike(float age)
        {
            if (age < 0f || age >= STRIKES * STRIKE_SECONDS) return 0f;

            float phase = age / STRIKE_SECONDS;
            phase -= MathF.Floor(phase);

            return Math.Clamp((0.7f - phase) / 0.25f, 0f, 1f);
        }

        /// <summary>A level is starting: the last one's is forgotten, whatever it was doing.</summary>
        internal void BeginLevel()
        {
            _told = _due = _running = _standing = false;
            _waited = _quiet = _age = _presence = 0f;
        }

        /// <summary>
        /// A shot has left the gun and <paramref name="left"/> balls remain, null on a level with no budget. The one that leaves
        /// <see cref="SHOTS"/> makes the warning due; any shot sends a standing toast away, the player having read it and acted.
        /// </summary>
        internal void NoteShot(int? left)
        {
            _standing = false;

            if (!_told && left == SHOTS)
            {
                _due = true;
                _waited = _quiet = 0f;
            }
        }

        /// <summary>
        /// One frame. True on the one it is given on, which is when the session sounds it, buzzes it and begins the glance.
        /// </summary>
        /// <param name="elapsed">The frame's seconds.</param>
        /// <param name="left">The balls left now, null on a level with no budget.</param>
        /// <param name="lensTaken">A camera takeover has the lens, or the level has not been let go yet: waited out whatever it takes.</param>
        /// <param name="speaking">Something else has the player's attention: waited out, and <see cref="SETTLE_SECONDS"/> after it, for <see cref="QUIET_SECONDS"/> at most.</param>
        /// <param name="decided">The level is cleared or lost: what was due is dropped and what stands goes.</param>
        internal bool Update(float elapsed, int? left, bool lensTaken, bool speaking, bool decided)
        {
            if (decided || left is not > 0) _due = _standing = false;
            if (decided) _running = false;

            bool given = false;

            if (_running) _age += elapsed;
            else if (_due && !lensTaken)
            {
                _waited += elapsed;
                _quiet = speaking ? 0f : _quiet + elapsed;

                if (_quiet >= SETTLE_SECONDS || _waited >= QUIET_SECONDS)
                {
                    given = true;
                    _due = false;
                    _told = _running = _standing = true;
                    _age = 0f;
                    Caption = CaptionFor(left.Value);
                }
            }

            if (_age >= STAND_SECONDS - LEAVE_SECONDS) _standing = false;

            _presence = _standing
                ? MathF.Min(1f, _presence + elapsed / ARRIVE_SECONDS)
                : MathF.Max(0f, _presence - elapsed / LEAVE_SECONDS);

            if (_running && !_standing && _presence <= 0f && !Striking) _running = false;

            return given;
        }
    }
}
