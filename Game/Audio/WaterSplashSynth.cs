using System;

namespace BS3D.Audio
{
    /// <summary>
    /// A ball going into the water (#1361): the sea's, the tropical lagoon's, the cavern's lake's, the meadow's pond's. A sound of its own and
    /// nothing like the drain's or the release's: water struck by something round and light.
    /// <list type="bullet">
    /// <item><description><b>The slap</b>: the surface broken, a few hundredths of a second of noise between 500 Hz and
    /// 2.2 kHz, over as soon as it has begun.</description></item>
    /// <item><description><b>The plop</b>, which is what says water: the air the ball drew down with it closing off into
    /// bubbles, each ringing as a bubble does, a sine whose pitch climbs as it nears the surface. A large one at 430 Hz and two
    /// smaller after it.</description></item>
    /// <item><description><b>The drops</b> of the crown falling back, a scatter of short high drips that thins out.</description></item>
    /// </list>
    /// <para>
    /// Pure arithmetic in a file of its own, as <see cref="AimStopSynth"/> is, so the tests measure the very samples the game plays:
    /// its energy in the 300 Hz - 4 kHz the owner's monitor speakers carry, and no hiss.
    /// </para>
    /// </summary>
    internal static class WaterSplashSynth
    {
        /// <summary>The length of the whole sound, in seconds.</summary>
        public const float DURATION = 0.72f;

        /// <summary>The peak the sound is normalised to, which leaves the headroom the other effects leave.</summary>
        public const float PEAK = 0.9f;

        /// <summary>When the plop begins, in seconds: after the slap, when the hole the ball made closes.</summary>
        public const float PLOP_SECONDS = 0.055f;

        private const float SLAP_SECONDS = 0.075f;
        private const float SLAP_LOW_HZ = 500f, SLAP_HIGH_HZ = 2200f;
        private const float SLAP_LEVEL = 2.6f;

        private const int DRIPS = 17;
        private const float DRIPS_FROM = 0.17f, DRIPS_TO = 0.62f;

        /// <summary>The sound's samples, mono, at <paramref name="sampleRate"/>: the same ones every time.</summary>
        public static float[] Render(int sampleRate)
        {
            float[] signal = new float[(int)(sampleRate * DURATION)];

            AddSlap(signal, sampleRate);
            AddBubble(signal, sampleRate, PLOP_SECONDS, 0.17f, 430f, 820f, 1f);
            AddBubble(signal, sampleRate, 0.135f, 0.12f, 640f, 1180f, 0.5f);
            AddBubble(signal, sampleRate, 0.215f, 0.09f, 890f, 1500f, 0.26f);

            //The drips, thinning out and quietening; the walk of a small generator, so every run bakes the same ones
            uint roll = 1361;
            for (int i = 0; i < DRIPS; i++)
            {
                float along = (i + Next(ref roll)) / DRIPS;
                float start = DRIPS_FROM + (DRIPS_TO - DRIPS_FROM) * along * along;
                float hz = 1050f + 1500f * Next(ref roll);
                AddBubble(signal, sampleRate, start, 0.022f + 0.02f * Next(ref roll), hz, hz * 1.22f,
                    (0.09f + 0.12f * Next(ref roll)) * (1f - 0.7f * along));
            }

            //To nothing at the end
            int release = (int)(0.03f * sampleRate);
            for (int i = 0; i < release; i++) signal[signal.Length - 1 - i] *= (float)i / release;

            Normalize(signal, PEAK);
            return signal;
        }

        /// <summary>Noise between two cutoffs, there at once and gone at once.</summary>
        private static void AddSlap(float[] signal, int sampleRate)
        {
            uint roll = 77;
            float high = Alpha(SLAP_HIGH_HZ, sampleRate), low = Alpha(SLAP_LOW_HZ, sampleRate);
            float first = 0f, second = 0f, third = 0f, under = 0f;
            int count = (int)(SLAP_SECONDS * sampleRate);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;

                //Three poles off the top (one leaves a hiss), one off the bottom
                first += high * (Next(ref roll) * 2f - 1f - first);
                second += high * (first - second);
                third += high * (second - third);
                under += low * (third - under);

                float envelope = MathF.Min(1f, t / 0.003f) * MathF.Exp(-t * 42f) * Fall(t, SLAP_SECONDS, 0.02f);
                signal[i] += (third - under) * envelope * SLAP_LEVEL;
            }
        }

        /// <summary>A bubble ringing: a sine climbing from <paramref name="fromHz"/> to <paramref name="toHz"/> as it dies.</summary>
        private static void AddBubble(float[] signal, int sampleRate, float start, float length, float fromHz, float toHz, float level)
        {
            int first = (int)(start * sampleRate);
            int count = Math.Min((int)(length * sampleRate), signal.Length - first);
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate, along = t / length;
                phase += 2f * MathF.PI * (fromHz + (toHz - fromHz) * along * along) / sampleRate;

                float envelope = MathF.Min(1f, t / 0.004f) * MathF.Exp(-3.2f * along) * Fall(t, length, length * 0.3f);
                signal[first + i] += (MathF.Sin(phase) + 0.12f * MathF.Sin(2f * phase)) * envelope * level;
            }
        }

        private static float Fall(float t, float length, float release)
        {
            float left = Math.Clamp((length - t) / release, 0f, 1f);
            return left * left * (3f - 2f * left);
        }

        private static float Alpha(float cutoff, int sampleRate)
        {
            float dt = 1f / sampleRate, rc = 1f / (2f * MathF.PI * cutoff);
            return dt / (rc + dt);
        }

        //A xorshift, 0 to 1
        private static float Next(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state / (float)uint.MaxValue;
        }

        private static void Normalize(float[] signal, float target)
        {
            float peak = 0f;
            for (int i = 0; i < signal.Length; i++) peak = MathF.Max(peak, MathF.Abs(signal[i]));
            if (peak < 1e-6f) return;

            float scale = target / peak;
            for (int i = 0; i < signal.Length; i++) signal[i] *= scale;
        }
    }
}
