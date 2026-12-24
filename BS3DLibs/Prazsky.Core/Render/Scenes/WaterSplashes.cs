using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>One ball's splash (#1361).</summary>
    public struct WaterSplash
    {
        /// <summary>Where the ball went through the surface, world space; on the sea this is the water's place at rest
        /// (<see cref="SeaSurface.RestUnder"/>), so the ring goes with the wave it was made on.</summary>
        public Vector3 At;

        /// <summary>When, on the scene's clock (<see cref="SceneFrame.Time"/>).</summary>
        public float Time;

        /// <summary>How hard the ball struck, 0 to 1 (<see cref="WaterSplashes.StrengthOf"/>).</summary>
        public float Strength;

        /// <summary>Its roll, 0 to 1: no two splashes throw the same drops.</summary>
        public float Seed;
    }

    /// <summary>
    /// The splashes a water is showing (#1361): a fixed <see cref="CAPACITY"/> of them, filled by the hosts through
    /// <see cref="SceneRenderer.Splash"/> and drawn by <see cref="SplashRenderer"/>. A drained cluster puts a hundred balls
    /// into the cavern's lake in a few seconds, so both rules here are about that: a ball that goes in where another
    /// just did adds nothing (<see cref="SAME_PLACE"/>), and past the capacity a new splash takes the place of one that has
    /// all but gone or is not shown at all, so no ring in full view is ever cut off.
    /// </summary>
    public sealed class WaterSplashes
    {
        /// <summary>The most splashes shown at once, <c>MAX_SPLASHES</c> in <c>Breakers.fx</c> and <c>Cavern.fx</c>.</summary>
        public const int CAPACITY = 16;

        /// <summary>How long a splash lasts, seconds: its ring has run out and faded by then (<c>SPLASH_LIFE</c> in the shaders).</summary>
        public const float LIFE = 2.6f;

        /// <summary>From what share of its life a splash may give its place to a new one: its ring is under a fifth of what it was.</summary>
        public const float SPENT = 0.6f;

        /// <summary>A ball that goes in this near a splash (world units) within this long of it (seconds) is part of it.</summary>
        public const float SAME_PLACE = 0.8f, SAME_TIME = 0.12f;

        /// <summary>The speeds, world units a second, of a ball that hardly breaks the surface and of one that splashes as high as
        /// any: a ball rolled off the island meets the sea at about 10 and the cavern's lake at 22.</summary>
        public const float SOFTEST = 2f, HARDEST = 26f;

        private readonly WaterSplash[] _splashes = new WaterSplash[CAPACITY];
        private uint _rolls;

        public WaterSplashes()
        {
            for (int i = 0; i < CAPACITY; i++) _splashes[i].Time = float.NegativeInfinity;
        }

        /// <summary>The splash in a place, live or not (<see cref="IsLive"/>).</summary>
        public ref readonly WaterSplash this[int index] => ref _splashes[index];

        /// <summary>How hard a ball at <paramref name="speed"/> strikes the water, 0 to 1.</summary>
        public static float StrengthOf(float speed) => Math.Clamp((speed - SOFTEST) / (HARDEST - SOFTEST), 0f, 1f);

        /// <summary>Whether the splash in a place is still to be seen at <paramref name="time"/>.</summary>
        public bool IsLive(int index, float time)
        {
            float age = time - _splashes[index].Time;
            return age >= 0f && age < LIFE;
        }

        /// <summary>Whether any splash is: with none, a scene draws nothing of this and pays nothing for it.</summary>
        public bool Any(float time)
        {
            for (int i = 0; i < CAPACITY; i++) if (IsLive(i, time)) return true;
            return false;
        }

        /// <summary>
        /// Shows a splash at <paramref name="at"/>, thrown by a ball at <paramref name="speed"/>.
        /// </summary>
        /// <returns>Whether it is shown: not when another has just gone up there, and not when every place is taken by a splash
        /// still in full view.</returns>
        public bool Add(Vector3 at, float speed, float time)
        {
            int oldest = -1;
            float oldestAge = LIFE * SPENT;

            for (int i = 0; i < CAPACITY; i++)
            {
                float age = time - _splashes[i].Time;

                //Not live, or left over from before the clock was set back: as free as a place gets
                if (age < 0f || age >= LIFE)
                {
                    oldest = i;
                    oldestAge = float.PositiveInfinity;
                    continue;
                }

                Vector3 apart = at - _splashes[i].At;
                if (age < SAME_TIME && apart.X * apart.X + apart.Z * apart.Z < SAME_PLACE * SAME_PLACE) return false;

                if (age <= oldestAge) continue;
                oldest = i;
                oldestAge = age;
            }

            if (oldest < 0) return false;

            //A golden-ratio walk: neighbours in time are as far apart as rolls can be
            float seed = ++_rolls * 0.61803399f;
            _splashes[oldest] = new WaterSplash { At = at, Time = time, Strength = StrengthOf(speed), Seed = seed - MathF.Floor(seed) };
            return true;
        }
    }
}
