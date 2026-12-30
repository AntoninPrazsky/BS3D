using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;

namespace Prazsky.BS3D
{
    /// <summary>What a ball going into water sets off (<see cref="SplashRule"/>).</summary>
    public enum SplashSound
    {
        /// <summary>Nothing: what is sounding already says it.</summary>
        None,

        /// <summary>One ball's plop.</summary>
        One,

        /// <summary>The one splash of many balls going in together.</summary>
        Many,
    }

    /// <summary>One start <see cref="SplashRule.Enter"/> answers with.</summary>
    /// <param name="Sound">Which sound, or none.</param>
    /// <param name="Take">Which of the <see cref="SplashRule.TAKES"/> recordings of a plop; 0 for the other two.</param>
    /// <param name="Level">Its level, 0 to 1, before the sound's own, the distance's and the player's.</param>
    /// <param name="Pitch">Its pitch, octaves off the recording's.</param>
    /// <param name="At">Where it is heard from: the ball's own place, or the middle of the balls that made the many.</param>
    public readonly record struct SplashStart(SplashSound Sound, int Take, float Level, float Pitch, Vector3 At);

    /// <summary>
    /// <b>What is heard when balls go into water</b> (#1419): told of each ball that goes in, it answers with one plop, the one splash
    /// of many, or nothing. It is here for its reason: the owner refused the first splash because a drained cluster set it off
    /// "again and again", and a cut on the cavern's Lamp puts 177 balls into the lake over 11.4 s, 25 of them in the busiest
    /// second. So the rule is about the whole fall and not about the ball:
    /// <list type="bullet">
    /// <item><description><b>One body, one splash.</b> Balls that follow each other with no gap over <see cref="BODY_GAP"/> are one
    /// body. When <see cref="BURST"/> of them have gone in within <see cref="BURST_WINDOW"/> the splash of many starts, once
    /// for that body.</description></item>
    /// <item><description><b>The plops thin out and fall away.</b> Each one in a body makes the next wait longer
    /// (<see cref="GAP_GROWTH"/>, up to <see cref="LONGEST_GAP"/>) and sound quieter (<see cref="LEVEL_FALL"/>, down to
    /// <see cref="QUIETEST"/>), so a long drain is one swell and then single plops, fainter and about a second apart with silence
    /// between them, down to its last ball.</description></item>
    /// <item><description><b>No two alike.</b> The takes go round, so one comes back only after all the others, and the pitch follows the ball's
    /// speed (harder is deeper) and a small roll.</description></item>
    /// </list>
    /// <para>
    /// No audio, no clock and no random of its own: the same entries give the same starts, so the tests run it over falls logged
    /// from the Game. It stands here with the other rules of the game that need no physics (<see cref="DropTrigger"/>); nothing is
    /// allocated after the constructor.
    /// </para>
    /// </summary>
    public sealed class SplashRule
    {
        /// <summary>How many recordings of one ball's plop there are.</summary>
        public const int TAKES = 4;

        /// <summary>
        /// Seconds with no ball going in that end a body. Over the longest gap inside one cut's fall (0.50 s, in five falls of 88
        /// to 297 balls) and under the lulls of play over the lake (up to 1.3 s), so only a pause begins another.
        /// </summary>
        public const float BODY_GAP = 0.7f;

        /// <summary>How many balls within how many seconds are many. A cut's fall runs at 8 to 10 balls a half-second and gets there
        /// within its first two seconds; a body that never does is a few plops.</summary>
        public const int BURST = 5;

        /// <inheritdoc cref="BURST"/>
        public const float BURST_WINDOW = 0.5f;

        /// <summary>The least time between two plops, seconds, and from the splash of many to a plop (<see cref="SWELL"/> is longer). A plop's
        /// loudest part lasts about a tenth; the refused sound's gap was 0.09, and it rattled. The splash of many alone does not wait
        /// for it: it is another recording, and it swells out of the plop that began the body.</summary>
        public const float LEAST_GAP = 0.16f;

        /// <summary>How much longer each plop of a body makes the wait for the next.</summary>
        public const float GAP_GROWTH = 1.35f;

        /// <summary>The longest that wait gets, seconds, before its roll: how long the end of a fall can be silent under balls still going in.</summary>
        public const float LONGEST_GAP = 0.95f;

        /// <summary>How far the roll moves the wait either way, as a share of it: an even beat is a machine's.</summary>
        public const float GAP_ROLL = 0.3f;

        /// <summary>How long the splash of many is left alone from its start, seconds: its swell and the thick of its wash. A plop on top of
        /// that is only louder.</summary>
        public const float SWELL = 1.1f;

        /// <summary>The plops under the splash of many begin as far along their thinning as if this many had gone before.</summary>
        public const int UNDER_MANY = 4;

        /// <summary>The least time between two splashes of many, seconds. Not less than the recording lasts, so one never sounds over
        /// another; a body that comes sooner has its plops alone.</summary>
        public const float MANY_REST = 3f;

        /// <summary>What each plop of a body does to the level of the next, and the least that comes to.</summary>
        public const float LEVEL_FALL = 0.9f, QUIETEST = 0.25f;

        /// <summary>
        /// The most voices this has sounding at once: a plop's four takes, each back only after the other three, which the growing
        /// wait makes longer than a plop lasts, and the one splash of many.
        /// </summary>
        public const int MOST_VOICES = TAKES + 1;

        //The softest strike's level against the hardest's, and the pitch at either end of the strike with its roll, octaves
        private const float SOFT_LEVEL = 0.7f;
        private const float SOFT_PITCH = 0.12f, HARD_PITCH = -0.12f, PITCH_ROLL = 0.08f;

        //A burst that took the whole window against one that came all at once
        private const float THIN_MANY = 0.75f;

        //The last BURST balls, a ring: when and where
        private readonly float[] _times = new float[BURST];
        private readonly Vector3[] _places = new Vector3[BURST];
        private int _next;

        private float _lastEntry, _lastStart, _lastMany, _wait;
        private int _plops, _take;
        private bool _poured;
        private uint _rolls;

        public SplashRule() => Reset();

        /// <summary>Forgets every ball: a new level's world, whose clock starts again.</summary>
        public void Reset()
        {
            Array.Fill(_times, float.NegativeInfinity);
            _next = 0;
            _lastEntry = _lastStart = _lastMany = float.NegativeInfinity;
            _wait = 0f;
            _plops = _take = 0;
            _poured = false;
            _rolls = 0;
        }

        /// <summary>
        /// A ball has gone into the water. To be told of every one, in order, whatever it answers.
        /// </summary>
        /// <param name="time">When, seconds on a clock that runs with the balls and stands while they do: on one that ran on through a pause,
        /// the pause would end the body and one cut would splash twice. One that is set back forgets every ball.</param>
        /// <param name="speed">How fast it was falling, world units a second.</param>
        /// <param name="at">Where it went in.</param>
        /// <returns>What to start now.</returns>
        public SplashStart Enter(float time, float speed, Vector3 at)
        {
            if (time < _lastEntry) Reset();

            if (time - _lastEntry > BODY_GAP)
            {
                _plops = 0;
                _poured = false;
                _wait = LEAST_GAP;
            }
            _lastEntry = time;

            //The slot about to be written holds the oldest of the last BURST; written, it is the next that does
            _times[_next] = time;
            _places[_next] = at;
            _next = (_next + 1) % BURST;

            //Asked before the wait: the tighter the clump, the more it is one body, and its first ball's plop has just begun
            float took = time - _times[_next];
            if (!_poured && took <= BURST_WINDOW && time - _lastMany >= MANY_REST)
            {
                _poured = true;
                _lastMany = _lastStart = time;
                _wait = SWELL;
                _plops = Math.Max(_plops, UNDER_MANY);

                Vector3 middle = Vector3.Zero;
                for (int i = 0; i < BURST; i++) middle += _places[i];

                return new SplashStart(SplashSound.Many, 0, MathHelper.Lerp(1f, THIN_MANY, took / BURST_WINDOW), PITCH_ROLL * Roll(),
                    middle / BURST);
            }

            if (time - _lastStart < _wait) return default;
            _lastStart = time;

            float strength = WaterSplashes.StrengthOf(speed);
            float level = MathHelper.Lerp(SOFT_LEVEL, 1f, strength) * MathF.Max(QUIETEST, MathF.Pow(LEVEL_FALL, _plops));
            float pitch = MathHelper.Lerp(SOFT_PITCH, HARD_PITCH, strength) + PITCH_ROLL * Roll();

            _plops++;
            _take = (_take + 1) % TAKES;
            _wait = MathF.Max(LEAST_GAP, MathF.Min(LONGEST_GAP, LEAST_GAP * MathF.Pow(GAP_GROWTH, _plops)) * (1f + GAP_ROLL * Roll()));

            return new SplashStart(SplashSound.One, _take, level, pitch, at);
        }

        //-1 to 1, a golden-ratio walk: neighbours are as far apart as rolls can be, and the same every time
        private float Roll()
        {
            float roll = ++_rolls * 0.61803399f;
            return 2f * (roll - MathF.Floor(roll)) - 1f;
        }
    }
}
