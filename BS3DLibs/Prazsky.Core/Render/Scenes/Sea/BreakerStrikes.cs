using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>One wave having struck the island's wall: where, when, how fast the water goes up and how wide.</summary>
    internal struct BreakerStrike
    {
        /// <summary>The bearing of the struck piece of wall, radians from +X towards +Z.</summary>
        public float Bearing;

        /// <summary>When the water struck, seconds on the scene's clock.</summary>
        public float Time;

        /// <summary>How fast the fastest of the water leaves the surface, world units a second.</summary>
        public float Speed;

        /// <summary>Half of how much of the wall throws water, world units along it.</summary>
        public float HalfWidth;

        /// <summary>How hard it struck, 0 (the weakest that throws anything) to 1.</summary>
        public float Strength;

        /// <summary>0..1, the strike's own roll.</summary>
        public float Seed;

        /// <summary>
        /// How long any of its water is in the air, seconds: the drops leave at up to a fifth over <see cref="Speed"/>, and the
        /// last of the water leaves a third of a second after the strike (<c>Breakers.fx</c>, kept in step by hand).
        /// </summary>
        public readonly float Life => 2f * 1.2f * Speed / SeaSwell.GRAVITY + 0.34f;
    }

    /// <summary>
    /// <b>Where and when the swell strikes the island</b> (#1267): the waves of <see cref="SeaSwell"/> run against a round
    /// wall, and each time the water's speed into a piece of it comes to a peak, that piece throws water up.
    /// <para>
    /// The speed is the swell's own at the wall: a wave of amplitude <c>a</c> and frequency <c>ω</c> carries its water at
    /// <c>aω</c> under its crest, along its heading. A piece of wall facing a wave takes all of it, and the lee takes
    /// <see cref="LEE"/>: the island is half a swell's length across, and a swell that long runs round it rather than
    /// leaving still water behind. So every side of the island is struck, the weather side half as hard again as the lee.
    /// </para>
    /// <para>
    /// <b>A function of the clock alone.</b> The peaks are looked for on ticks counted from the clock's zero, so the strikes at
    /// a given second are the same whatever the frame rate was and however often it was asked, and a clock that jumps (a level
    /// loaded, a capture's own clock) is answered by looking back over one strike's life.
    /// </para>
    /// </summary>
    internal sealed class BreakerStrikes
    {
        /// <summary>How many pieces the wall is looked at in: one every four units, half of what a strike spreads over.</summary>
        public const int BEARINGS = 40;

        /// <summary>The ticks a second the peaks are looked for on. The shortest wave has a period of two seconds, so a tick is
        /// a sixtieth of it or finer.</summary>
        public const int TICKS = 30;

        /// <summary>The share of the swell's speed the lee side takes.</summary>
        public const float LEE = 0.6f;

        /// <summary>The weakest speed that throws water at all and the one past which it throws no higher, world units a second.</summary>
        public const float WEAKEST = 0.6f, HARDEST = 2.1f;

        /// <summary>How high the water of the weakest and of the hardest strike goes over the sea's mean level. The island's top
        /// stands 4.5 over it: four strikes in five on the weather side and three in five in the lee come up over the rim, and the
        /// rest slap the wall.</summary>
        public const float LOWEST = 3.6f, HIGHEST = 14.5f;

        /// <summary>How long a strike is kept, seconds: the hardest one's whole <see cref="BreakerStrike.Life"/>, 4.47.</summary>
        public const float LIFE = 4.5f;

        /// <summary>The most strikes kept. The swell makes 7.3 a second, and over an hour of it there were never more than 53 at
        /// once. Past it the oldest goes.</summary>
        public const int CAPACITY = 64;

        private const float PEAK_SPREAD = 1.3f;

        private readonly float[] _sine = new float[BEARINGS * SeaSwell.WAVES];
        private readonly float[] _cosine = new float[BEARINGS * SeaSwell.WAVES];
        private readonly float[] _frequency = new float[SeaSwell.WAVES];
        private readonly float[] _last = new float[BEARINGS], _before = new float[BEARINGS];
        private readonly BreakerStrike[] _strikes = new BreakerStrike[CAPACITY];
        private int _newest = -1, _kept;
        private long _tick = long.MinValue;

        /// <param name="wallRadius">How far out the wall stands, world units.</param>
        /// <param name="amplitude">The scene's wave amplitude.</param>
        /// <param name="waveSpeed">The scene's multiplier on the waves' speed.</param>
        /// <param name="gridCell">The water grid's cell, world units (<see cref="SeaSwell.Carried"/>).</param>
        public BreakerStrikes(float wallRadius, float amplitude, float waveSpeed, float gridCell)
        {
            for (int i = 0; i < SeaSwell.WAVES; i++)
            {
                _frequency[i] = SeaSwell.Frequency(i, waveSpeed);
                Vector2 heading = SeaSwell.Heading(i);
                float speed = amplitude * SeaSwell.Amplitudes[i] * SeaSwell.Carried(i, gridCell) * _frequency[i];

                for (int j = 0; j < BEARINGS; j++)
                {
                    Vector2 outward = Outward(BearingOf(j));
                    float into = speed * Taken(-Vector2.Dot(outward, heading));
                    float phase = SeaSwell.Wavenumber(i) * wallRadius * Vector2.Dot(outward, heading) + SeaSwell.Phases[i];

                    _sine[j * SeaSwell.WAVES + i] = into * MathF.Sin(phase);
                    _cosine[j * SeaSwell.WAVES + i] = into * MathF.Cos(phase);
                }
            }
        }

        /// <summary>The middle of the wall's piece <paramref name="j"/>.</summary>
        public static float BearingOf(int j) => j * MathHelper.TwoPi / BEARINGS;

        /// <summary>The wall's outward direction at <paramref name="bearing"/>, XZ.</summary>
        public static Vector2 Outward(float bearing) => new(MathF.Cos(bearing), MathF.Sin(bearing));

        /// <summary>The share of a wave's speed a wall takes that faces it by <paramref name="facing"/>: 1 square on (1) down to
        /// <see cref="LEE"/> turned away (-1).</summary>
        public static float Taken(float facing) => LEE + (1f - LEE) * MathF.Pow(Math.Clamp(0.5f + 0.5f * facing, 0f, 1f), 1.5f);

        /// <summary>How many strikes are kept.</summary>
        public int Count => _kept;

        /// <summary>The strike <paramref name="age"/> places back from the newest.</summary>
        public ref readonly BreakerStrike this[int age] => ref _strikes[(_newest - age + CAPACITY) % CAPACITY];

        /// <summary>The speed of the water into the wall's piece <paramref name="j"/> at <paramref name="time"/>.</summary>
        public float SpeedInto(int j, float time)
        {
            Span<float> sine = stackalloc float[SeaSwell.WAVES], cosine = stackalloc float[SeaSwell.WAVES];
            Turn(time, sine, cosine);
            return SpeedInto(j, sine, cosine);
        }

        /// <summary>
        /// Brings the strikes to <paramref name="time"/>: those of the ticks since the last call, or of a whole
        /// <see cref="LIFE"/> back when the clock has jumped by more than that or gone backwards.
        /// </summary>
        public void Advance(float time)
        {
            long tick = (long)MathF.Floor(time * TICKS);
            long life = (long)(LIFE * TICKS) + 1;
            if (tick == _tick) return;

            if (_tick == long.MinValue || tick < _tick || tick - _tick > life)
            {
                _kept = 0;
                _newest = -1;
                _tick = tick - life - 2;
                Read(_tick - 1, _before);
                Read(_tick, _last);
            }

            while (_tick < tick) Step();

            while (_kept > 0 && time - this[_kept - 1].Time > LIFE) _kept--;
        }

        //One tick on: the speeds at it, and a strike wherever the last tick was a peak
        private void Step()
        {
            Span<float> sine = stackalloc float[SeaSwell.WAVES], cosine = stackalloc float[SeaSwell.WAVES];
            _tick++;
            Turn(_tick / (float)TICKS, sine, cosine);

            for (int j = 0; j < BEARINGS; j++)
            {
                float now = SpeedInto(j, sine, cosine), peak = _last[j], before = _before[j];
                _before[j] = peak;
                _last[j] = now;

                if (peak < WEAKEST || peak <= before || peak < now) continue;
                Add(j, _tick - 1, peak);
            }
        }

        private void Add(int j, long tick, float peak)
        {
            //The strike's rolls off its own place and tick, so they are the same whoever asks for it
            uint roll = Mix((uint)tick * 40503u + (uint)j * 2654435761u);
            float seed = (roll & 0xFFFF) / 65536f, width = (roll >> 16) / 65536f;
            uint more = Mix(roll);
            float aside = (more & 0xFFFF) / 65536f, high = (more >> 16) / 65536f;

            float strength = Math.Clamp((peak - WEAKEST) / (HARDEST - WEAKEST), 0f, 1f);
            float height = (LOWEST + (HIGHEST - LOWEST) * strength) * (0.72f + 0.28f * high);

            _newest = (_newest + 1) % CAPACITY;
            _kept = Math.Min(_kept + 1, CAPACITY);
            _strikes[_newest] = new BreakerStrike
            {
                Bearing = BearingOf(j) + (aside - 0.5f) * MathHelper.TwoPi / BEARINGS * PEAK_SPREAD,
                Time = tick / (float)TICKS,
                Speed = MathF.Sqrt(2f * SeaSwell.GRAVITY * height),
                HalfWidth = 2.2f + 1.6f * strength + 1.2f * width,
                Strength = strength,
                Seed = seed
            };
        }

        private void Read(long tick, float[] speeds)
        {
            Span<float> sine = stackalloc float[SeaSwell.WAVES], cosine = stackalloc float[SeaSwell.WAVES];
            Turn(tick / (float)TICKS, sine, cosine);
            for (int j = 0; j < BEARINGS; j++) speeds[j] = SpeedInto(j, sine, cosine);
        }

        private void Turn(float time, Span<float> sine, Span<float> cosine)
        {
            for (int i = 0; i < SeaSwell.WAVES; i++) (sine[i], cosine[i]) = MathF.SinCos(_frequency[i] * time);
        }

        //The sum of speed * sin(phase - frequency * time) over the waves, its products taken apart once at load
        private float SpeedInto(int j, ReadOnlySpan<float> sine, ReadOnlySpan<float> cosine)
        {
            float sum = 0f;
            for (int i = 0, at = j * SeaSwell.WAVES; i < SeaSwell.WAVES; i++, at++) sum += _sine[at] * cosine[i] - _cosine[at] * sine[i];
            return sum;
        }

        private static uint Mix(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16;
            return x;
        }
    }
}
