using Microsoft.Xna.Framework;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>The camera once the level is over and its picture has gone soft (#1300)</b>: the owner's "like a cameraman who is
    /// bored". Where the lens looks, how wide, how near, how high it stands, its bank and how fast the orbit goes round each drift
    /// at random, slowly, with no stop, no repeat and no jump. Laid by <see cref="ResultPage"/> over the front end's own orbit.
    /// <para>
    /// <b>Each axis is a uniform cubic B-spline through random points</b> (<see cref="Drift"/>), on a rhythm of its own. Such a
    /// curve has no corner even in its acceleration, stays between the lowest and the highest of its points, and passes none of
    /// them at rest; a row of eased moves, which is what the periodic glance was, stops at the end of each, and that stopping and
    /// starting is what reads as a machine. It begins on three points at rest, so it needs no blend in.
    /// </para>
    /// <para>
    /// <b>Angles, not heights of the aim</b>: the glance lifted the aim by world units, which is 38 degrees of pitch from the wide
    /// orbit and was 72 from beside the gun.
    /// </para>
    /// </summary>
    internal sealed class WanderingLens
    {
        /// <summary>The steepest the lens ever looks up, in degrees: what the owner approved for the glance (#722).</summary>
        public const float TOP_PITCH = 38f;

        //The ranges, in degrees, and the rhythms: seconds from one random point to the next. A move from side to side takes about
        //two of them. The rhythms are apart from one another so the axes never turn round together. With the orbit under them the
        //view turns by about 2 degrees a second, and nine tenths of the time by under 4, which is the menu's own orbit
        private const float BEARING = 40f, BEARING_SECONDS = 14f;
        private const float PITCH_SECONDS = 10f;
        private const float BANK = 3f, BANK_SECONDS = 13.2f;

        //Up where the shells burst while any fly; with the sky empty it stays about the horizon, a lens turned up at nothing
        //reads as a fault (#430)
        private const float LIT_LOW = 2f, LIT_HIGH = 32f, DARK_LOW = -7f, DARK_HIGH = 12f;

        //Only ever wider than the orbit's own lens: the cup is a size in the world held before the lens, and a narrower one would
        //push it out of the frame. Coming nearer is the lens's own move instead, as a share of its distance from the axis
        private const float WIDER = 9f, WIDER_SECONDS = 12.4f;
        private const float NEAREST = 0.74f, NEAR_SECONDS = 15f;

        //How far it rises over the orbit's height, in world units, and the share of the orbit's own speed it goes round at
        private const float RISE = 8f, RISE_SECONDS = 16f;
        private const float SLOWEST = 0.1f, FASTEST = 0.7f, PACE_SECONDS = 9.3f;

        private readonly Drift _bearing, _pitch, _bank, _wider, _near, _rise, _pace;

        /// <param name="random">Where this ending's wandering comes from: every ending has its own.</param>
        public WanderingLens(Random random)
        {
            _bearing = new Drift(random, BEARING_SECONDS, 0f, -BEARING, BEARING);
            _pitch = new Drift(random, PITCH_SECONDS, 0f, DARK_LOW, DARK_HIGH);
            _bank = new Drift(random, BANK_SECONDS, 0f, -BANK, BANK);
            _wider = new Drift(random, WIDER_SECONDS, 0f, 0f, WIDER);
            _near = new Drift(random, NEAR_SECONDS, 1f, NEAREST, 1f);
            _rise = new Drift(random, RISE_SECONDS, 0f, 0f, RISE);
            _pace = new Drift(random, PACE_SECONDS, 1f, SLOWEST, FASTEST);
        }

        /// <summary>The share of its own speed the orbit goes round at now: 1 until the lens has begun to wander.</summary>
        public float Pace => _pace.Value;

        /// <summary>Drifts on by <paramref name="elapsed"/> seconds; <paramref name="skyLit"/> while the win is celebrated overhead: fireworks, or the scene's own show (#1401).</summary>
        public void Update(float elapsed, bool skyLit)
        {
            _pitch.Range(skyLit ? LIT_LOW : DARK_LOW, skyLit ? LIT_HIGH : DARK_HIGH);

            _bearing.Update(elapsed);
            _pitch.Update(elapsed);
            _bank.Update(elapsed);
            _wider.Update(elapsed);
            _near.Update(elapsed);
            _rise.Update(elapsed);
            _pace.Update(elapsed);
        }

        /// <summary>Lays the wandering over the orbit's own pose.</summary>
        public void Apply(ref Vector3 position, ref Vector3 target, ref float fieldOfView, out float roll)
        {
            position.X *= _near.Value;
            position.Z *= _near.Value;
            position.Y += _rise.Value;

            Vector3 to = target - position;
            float distance = to.Length();
            float bearing = MathF.Atan2(to.Z, to.X) + MathHelper.ToRadians(_bearing.Value);
            float pitch = MathF.Atan2(to.Y, MathF.Sqrt(to.X * to.X + to.Z * to.Z));

            //An orbit that looks up already leaves the wandering that much less room, so the two together never pass the top
            float top = MathHelper.ToRadians(TOP_PITCH);
            pitch += MathHelper.ToRadians(_pitch.Value) * MathHelper.Clamp((top - pitch) / top, 0f, 1f);

            float flat = MathF.Cos(pitch) * distance;
            target = position + new Vector3(MathF.Cos(bearing) * flat, MathF.Sin(pitch) * distance, MathF.Sin(bearing) * flat);

            fieldOfView += MathHelper.ToRadians(_wider.Value);
            roll = MathHelper.ToRadians(_bank.Value);
        }

        /// <summary>One axis: a uniform cubic B-spline whose next point is rolled as the last one is reached.</summary>
        private sealed class Drift
        {
            //How often the next point is the last one again: the lens has found something and stays about it for a while
            private const double LINGER = 0.25;

            //How far off the next one is otherwise, as a share of the range: without it a whole ending could pass about one spot
            private const float APART = 0.4f;

            //How far an ending's own rhythm is from the axis's, either way
            private const float RHYTHM_JITTER = 0.15f;

            //Its own dice, so what it rolls does not hang on which frame another axis rolled in
            private readonly Random _random;
            private readonly float _seconds;
            private float _low, _high;
            private float _a, _b, _c, _d;    //the four points about now
            private float _along = 1f;       //from 0 to 1 between _b's knot and _c's: at 1 the first step rolls the first point

            public Drift(Random random, float seconds, float rest, float low, float high)
            {
                _random = new Random(random.Next());
                _seconds = seconds * (1f + RHYTHM_JITTER * (2f * (float)_random.NextDouble() - 1f));
                _low = low;
                _high = high;
                _a = _b = _c = _d = rest;
                Value = rest;
            }

            public float Value { get; private set; }

            /// <summary>The points rolled from now on lie between these two; the ones already rolled stay.</summary>
            public void Range(float low, float high)
            {
                _low = low;
                _high = high;
            }

            public void Update(float elapsed)
            {
                _along += elapsed / _seconds;
                while (_along >= 1f)
                {
                    _along -= 1f;
                    (_a, _b, _c) = (_b, _c, _d);
                    _d = Next(MathHelper.Clamp(_d, _low, _high));
                }

                float u = _along, v = 1f - u;
                Value = (v * v * v * _a + (3f * u * u * u - 6f * u * u + 4f) * _b
                    + (3f * v * v * v - 6f * v * v + 4f) * _c + u * u * u * _d) / 6f;
            }

            private float Next(float last)
            {
                if (_random.NextDouble() < LINGER) return last;

                //Evenly over what the range has left with the neighbourhood of the last one cut out of it
                float off = APART * (_high - _low);
                float from = MathF.Max(_low, last - off), cut = MathF.Min(_high, last + off) - from;
                float at = MathHelper.Lerp(_low, _high - cut, (float)_random.NextDouble());
                return at < from ? at : at + cut;
            }
        }
    }
}
