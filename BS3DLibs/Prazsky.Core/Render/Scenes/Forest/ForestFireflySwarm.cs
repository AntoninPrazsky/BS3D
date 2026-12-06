using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Where the forest's fireflies are and how bright each one is at a moment (#1284): the device-free half of
    /// <see cref="ForestFireflies"/>, which draws them. Each is rolled its own hover, period, phase and wander from the seed,
    /// so no two beat in unison; nothing is kept between frames.
    /// </summary>
    public sealed class ForestFireflySwarm
    {
        private readonly struct Firefly
        {
            public readonly Vector3 Home;
            public readonly float Period;
            public readonly float Phase;
            public readonly float Bob;
            public readonly Vector3 WanderPhase;
            public readonly Vector3 WanderRate;

            public Firefly(Vector3 home, float period, float phase, float bob, Vector3 wanderPhase, Vector3 wanderRate)
            {
                Home = home;
                Period = period;
                Phase = phase;
                Bob = bob;
                WanderPhase = wanderPhase;
                WanderRate = wanderRate;
            }
        }

        /// <summary>The slowest and fastest rate (radians per second) a firefly's wander turns at, per axis: one
        /// circuit takes between about 16 and 42 seconds, so a glow of a second or two moves a little and a
        /// firefly seen twice has moved on.</summary>
        private const float WANDER_RATE_MIN = 0.15f;
        private const float WANDER_RATE_MAX = 0.4f;

        /// <summary>The swell below which a firefly is taken for dark: a glow under this is a dot nobody could see against the
        /// floor, and not drawing it is what keeps a pulse's two ends from popping.</summary>
        private const float MIN_SWELL = 0.002f;

        private readonly Firefly[] _fireflies;
        private readonly float _onFraction;
        private readonly float _wanderRadius;

        /// <param name="config">The forest's configuration, read here only.</param>
        /// <param name="seed">The same seed always plants the same fireflies in the same places.</param>
        public ForestFireflySwarm(ForestSceneConfig config, int seed)
        {
            ForestFireflyConfig fireflies = config.Fireflies;
            _onFraction = MathHelper.Clamp(fireflies.OnFraction, 0.01f, 1f);
            _wanderRadius = MathF.Max(0f, fireflies.WanderRadius);
            _fireflies = new Firefly[Math.Max(0, fireflies.Count)];

            var random = new Random(seed);
            for (int i = 0; i < _fireflies.Length; i++)
            {
                float angle = Roll(random, 0f, MathHelper.TwoPi);
                //Evenly over the radius and not over the ground, so they thin out with the distance
                float radius = Roll(random, fireflies.MinRadius, fireflies.MaxRadius);
                float x = MathF.Cos(angle) * radius;
                float z = MathF.Sin(angle) * radius;
                //Squared, so most of them keep low over the floor and a few rise among the trunks
                float rise = Roll(random, 0f, 1f);
                float hover = MathHelper.Lerp(fireflies.MinHover, fireflies.MaxHover, rise * rise);

                float period = Roll(random, fireflies.MinPeriod, fireflies.MaxPeriod);
                _fireflies[i] = new Firefly(new Vector3(x, HighestGround(x, z, _wanderRadius, config) + hover, z), period, Roll(random, 0f, period),
                    MathHelper.Clamp(fireflies.WanderBob, 0f, hover),
                    new Vector3(Roll(random, 0f, MathHelper.TwoPi), Roll(random, 0f, MathHelper.TwoPi), Roll(random, 0f, MathHelper.TwoPi)),
                    new Vector3(Roll(random, WANDER_RATE_MIN, WANDER_RATE_MAX), Roll(random, WANDER_RATE_MIN, WANDER_RATE_MAX),
                        Roll(random, WANDER_RATE_MIN, WANDER_RATE_MAX)));
            }
        }

        /// <summary>The highest ground a firefly passes over on its circuit: hung off the ground at its middle, one over a slope
        /// drifts down to the grass.</summary>
        private static float HighestGround(float x, float z, float reach, ForestSceneConfig config)
        {
            float highest = float.MinValue;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    highest = MathF.Max(highest, TerrainMirror.Forest(x + i * reach, z + j * reach, config));
            return highest;
        }

        private static float Roll(Random random, float from, float to) => MathHelper.Lerp(from, to, (float)random.NextDouble());

        /// <summary>How many fireflies there are, the dark ones with them.</summary>
        public int Count => _fireflies.Length;

        /// <summary>
        /// Where firefly <paramref name="index"/> is at <paramref name="clock"/> and how much of its light it gives (0 to 1).
        /// False while it is dark.
        /// </summary>
        public bool Glows(int index, float clock, out Vector3 position, out float swell)
        {
            ref readonly Firefly firefly = ref _fireflies[index];
            position = default;
            swell = 0f;

            float phase = (clock + firefly.Phase) / firefly.Period;
            phase -= MathF.Floor(phase);
            if (phase >= _onFraction) return false;

            //The sine squared: it leaves zero with no slope, so a glow comes up out of the dark and goes back
            //into it, where the plain sine's straight start read as a switch
            swell = MathF.Sin(phase / _onFraction * MathHelper.Pi);
            swell *= swell;
            if (swell < MIN_SWELL) return false;

            //Its own slow circuit round where it hovers: sideways a little, up and down less
            position = firefly.Home + new Vector3(
                MathF.Sin(clock * firefly.WanderRate.X + firefly.WanderPhase.X) * _wanderRadius,
                MathF.Sin(clock * firefly.WanderRate.Y + firefly.WanderPhase.Y) * firefly.Bob,
                MathF.Cos(clock * firefly.WanderRate.Z + firefly.WanderPhase.Z) * _wanderRadius);
            return true;
        }

        /// <summary>
        /// The radius a light of <paramref name="radius"/> is drawn at and the share of its radiance left to it, where a unit
        /// covers <paramref name="pixelsPerUnit"/> pixels of the target: a light smaller than <paramref name="minPixels"/> is
        /// drawn that large and dimmer by how much it was widened. Left at its own size it would fall between the samples, and a far
        /// firefly would twinkle as it drifts and vanish on a smaller screen. Dimmer by the width and not by the area, which would
        /// keep the light it sends the lens: the far ones are most of the swarm the player sees over the island, and by the area they
        /// are lost among the trunks.
        /// </summary>
        public static (float Radius, float Share) OnScreen(float radius, float pixelsPerUnit, float minPixels)
        {
            float pixels = radius * pixelsPerUnit;
            if (pixels >= minPixels) return (radius, 1f);

            return (minPixels / pixelsPerUnit, pixels / minPixels);
        }
    }
}
