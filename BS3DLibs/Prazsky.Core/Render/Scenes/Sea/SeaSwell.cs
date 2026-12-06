using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The swell of <c>Sea.fx</c> on the CPU: its twenty waves, for what has to happen where the water is and when
    /// (the breakers round the island, #1267). The tables are the shader's own, written out again, and
    /// <c>SeaBreakerTests</c> reads the shader's source and holds the two together.
    /// <para>
    /// ⚠ <b>A wave runs along its direction</b>: the phase is <c>k·(d·p) − ωt + φ</c>, so the swell goes with the wind the
    /// whole scene states (<c>SeaSceneConfig.Wind</c>). Until #1267 the sign was the other way and the sea ran against the
    /// wind its own spray and the yacht's sails go by, which nothing showed until there was a wall for it to strike.
    /// </para>
    /// </summary>
    internal static class SeaSwell
    {
        /// <summary>How many waves the swell is.</summary>
        public const int WAVES = 20;

        /// <summary>The acceleration the waves' speed is worked out from, <c>Sea.fx</c>'s <c>GRAVITY</c>.</summary>
        public const float GRAVITY = 9.81f;

        /// <summary><c>Sea.fx</c>'s <c>WAVE_DIR</c>, not normalized, as it is written there.</summary>
        public static readonly Vector2[] Directions =
        {
            new(1.0000f, 0.3500f), new(0.9727f, 0.2320f), new(0.9427f, 0.3335f), new(0.9787f, 0.2055f), new(0.5790f, 0.8153f),
            new(0.6477f, 0.7619f), new(0.5634f, -0.8262f), new(0.7371f, -0.6758f), new(0.9738f, 0.2273f), new(0.9978f, 0.0664f),
            new(0.8855f, 0.4647f), new(0.8834f, 0.4685f), new(-0.0748f, 0.9972f), new(0.8691f, -0.4946f), new(0.9992f, 0.0404f),
            new(-0.0748f, 0.9972f), new(0.6296f, 0.7769f), new(0.5976f, 0.8018f), new(0.9909f, -0.1345f), new(0.5634f, -0.8262f)
        };

        /// <summary><c>Sea.fx</c>'s <c>WAVE_LEN</c>, world units.</summary>
        public static readonly float[] Lengths =
        {
            52.00f, 44.18f, 42.19f, 36.35f, 35.77f, 31.25f, 29.04f, 27.65f, 24.60f, 22.91f,
            20.21f, 19.76f, 17.88f, 16.18f, 15.47f, 13.69f, 12.76f, 11.45f, 10.78f, 9.76f
        };

        /// <summary><c>Sea.fx</c>'s <c>WAVE_AMP</c>: weights on the scene's wave amplitude.</summary>
        public static readonly float[] Amplitudes =
        {
            1.0000f, 0.3573f, 0.3443f, 0.3056f, 0.3017f, 0.2708f, 0.2554f, 0.2456f, 0.2236f, 0.2113f,
            0.1911f, 0.1877f, 0.1732f, 0.1600f, 0.1543f, 0.1399f, 0.1323f, 0.1213f, 0.1156f, 0.1068f
        };

        /// <summary><c>Sea.fx</c>'s <c>WAVE_PHASE</c>, radians.</summary>
        public static readonly float[] Phases =
        {
            0.000f, 0.392f, 4.030f, 5.357f, 3.726f, 1.634f, 5.277f, 3.201f, 3.210f, 4.731f,
            0.929f, 5.150f, 4.293f, 4.945f, 1.204f, 5.041f, 1.202f, 0.512f, 5.374f, 5.412f
        };

        /// <summary>The direction wave <paramref name="i"/> runs in, a unit vector in XZ.</summary>
        public static Vector2 Heading(int i) => Vector2.Normalize(Directions[i]);

        /// <summary>Radians of phase a world unit for wave <paramref name="i"/>.</summary>
        public static float Wavenumber(int i) => MathHelper.TwoPi / Lengths[i];

        /// <summary>Radians of phase a second for wave <paramref name="i"/> on deep water, times the scene's own speed.</summary>
        public static float Frequency(int i, float waveSpeed) => MathF.Sqrt(GRAVITY * Wavenumber(i)) * waveSpeed;

        /// <summary>How much of wave <paramref name="i"/> a grid of <paramref name="cell"/> units carries, <c>Sea.fx</c>'s
        /// <c>GridCarries</c>: what the drawn surface does not heave with, nothing may be timed by.</summary>
        public static float Carried(int i, float cell) => cell > 0f ? Math.Clamp((Lengths[i] / cell - 2f) * 0.5f, 0f, 1f) : 1f;
    }
}
