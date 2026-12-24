using System;

namespace BS3D.Audio
{
    /// <summary>
    /// The two sounds of the big top's own celebration (#1401), which has none of the fireworks' whistles and reports: the
    /// <b>jets of cold sparks</b>, a soft sizzle that comes up with them and burns down with them, and the <b>puff</b> the crown lets its
    /// confetti go with, a round breath of air.
    /// <para>
    /// ⚠ <b>A sizzle is noise, and the owner's standing rule for this game's effects is no hiss.</b> So it is noise kept to the middle of what his
    /// monitor speakers carry, a band about 1.2 kHz with the top taken off three times over, and what says "sparks" is not a bright
    /// top but the grain: hundreds of tiny separate crackles over a quiet bed. The tests hold both to it
    /// (<c>CircusShowSynthTests</c>): energy at 300 Hz-4 kHz, next to nothing over 5 kHz.
    /// </para>
    /// Pure arithmetic with no device in it, as <see cref="AimStopSynth"/> is, so the tests measure the lines the game plays.
    /// </summary>
    internal static class CircusShowSynth
    {
        /// <summary>How long the jets burn: the show's own figure (<c>CircusCelebration.JET_SECONDS</c>, which the tests hold this to).</summary>
        public const float JET_SECONDS = 1.8f;

        /// <summary>The whole of the jets' sound: the burn, and the last sparks dying.</summary>
        public const float JETS_DURATION = JET_SECONDS + 0.6f;

        /// <summary>The whole of the puff's.</summary>
        public const float PUFF_DURATION = 0.9f;

        /// <summary>The peak each is normalised to, which is its level: 5 dB under the effects' usual 0.9, at which the owner, who heard the
        /// show without its fanfare, wanted them a little quieter (#1401).</summary>
        public const float PEAK = 0.506f;

        //The jets: how they come up, and the band their bed and their crackles sit in
        private const float JETS_ATTACK_SECONDS = 0.16f;
        private const float BED_LOW_HZ = 420f, BED_HIGH_HZ = 1900f;
        private const float BED_LEVEL = 0.9f;
        private const float TOP_HZ = 2600f;

        //The crackles: how many a second, how long one rings and between which pitches
        private const float CRACKLES_PER_SECOND = 230f;
        private const float CRACKLE_SECONDS = 0.007f;
        private const float CRACKLE_LOW_HZ = 700f, CRACKLE_HIGH_HZ = 2600f;
        private const float CRACKLE_LEVEL = 0.55f;

        //The puff: a breath of air whose band falls as it spreads, over a round thump that is only its weight
        private const float PUFF_ATTACK_SECONDS = 0.012f;
        private const float PUFF_FROM_HZ = 1700f, PUFF_TO_HZ = 480f;
        private const float THUMP_FROM_HZ = 210f, THUMP_TO_HZ = 120f;
        private const float THUMP_LEVEL = 0.22f;

        /// <summary>The jets' samples, mono, at <paramref name="sampleRate"/>: the same ones every time.</summary>
        public static float[] RenderJets(int sampleRate)
        {
            float[] signal = new float[(int)(sampleRate * JETS_DURATION)];
            Random random = new(1401);

            //The bed: white noise in a band, breathing a little, so eight jets are heard and not one steady tap
            float[] bed = new float[signal.Length];
            for (int i = 0; i < bed.Length; i++) bed[i] = (float)random.NextDouble() * 2f - 1f;
            bed = HighPass(LowPass(LowPass(bed, BED_HIGH_HZ, sampleRate), BED_HIGH_HZ, sampleRate), BED_LOW_HZ, sampleRate);
            Normalize(bed, BED_LEVEL);
            for (int i = 0; i < bed.Length; i++)
            {
                float t = (float)i / sampleRate;
                signal[i] = bed[i] * (0.82f + 0.12f * MathF.Sin(t * 23f) + 0.06f * MathF.Sin(t * 61f + 1f));
            }

            //And the crackles over it, each a short ring of its own pitch and size
            int crackles = (int)(CRACKLES_PER_SECOND * JETS_DURATION);
            for (int k = 0; k < crackles; k++)
            {
                int first = (int)(random.NextDouble() * signal.Length);
                float hz = CRACKLE_LOW_HZ * MathF.Pow(CRACKLE_HIGH_HZ / CRACKLE_LOW_HZ, (float)random.NextDouble());
                float level = (float)random.NextDouble();
                level *= CRACKLE_LEVEL * level;
                int count = Math.Min((int)(CRACKLE_SECONDS * 5f * sampleRate), signal.Length - first);
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / sampleRate;
                    signal[first + i] += level * MathF.Sin(2f * MathF.PI * hz * t) * MathF.Exp(-t / CRACKLE_SECONDS);
                }
            }

            signal = LowPass(LowPass(LowPass(signal, TOP_HZ, sampleRate), TOP_HZ, sampleRate), TOP_HZ, sampleRate);

            //Up with the jets, steady while they burn, and down as the last sparks do
            for (int i = 0; i < signal.Length; i++)
            {
                float t = (float)i / sampleRate;
                float down = Math.Clamp((JETS_DURATION - t) / (JETS_DURATION - JET_SECONDS + 0.25f), 0f, 1f);
                signal[i] *= SmoothStep(MathF.Min(1f, t / JETS_ATTACK_SECONDS)) * SmoothStep(down);
            }

            Normalize(signal, PEAK);
            return signal;
        }

        /// <summary>The puff's samples, mono, at <paramref name="sampleRate"/>: the same ones every time.</summary>
        public static float[] RenderPuff(int sampleRate)
        {
            float[] signal = new float[(int)(sampleRate * PUFF_DURATION)];
            Random random = new(14010);

            //Air: noise through a low-pass that closes as the breath spreads, twice over so its top never hisses
            float once = 0f, twice = 0f;
            for (int i = 0; i < signal.Length; i++)
            {
                float t = (float)i / sampleRate, u = t / PUFF_DURATION;
                float alpha = Alpha(PUFF_FROM_HZ * MathF.Pow(PUFF_TO_HZ / PUFF_FROM_HZ, MathF.Min(1f, u * 1.6f)), sampleRate);
                once += alpha * ((float)random.NextDouble() * 2f - 1f - once);
                twice += alpha * (once - twice);
                signal[i] = twice;
            }

            signal = HighPass(HighPass(signal, 300f, sampleRate), 300f, sampleRate);
            Normalize(signal, 1f);

            float phase = 0f;
            for (int i = 0; i < signal.Length; i++)
            {
                float t = (float)i / sampleRate, u = t / PUFF_DURATION;
                phase += 2f * MathF.PI * Lerp(THUMP_FROM_HZ, THUMP_TO_HZ, MathF.Min(1f, u * 4f)) / sampleRate;

                float attack = SmoothStep(MathF.Min(1f, t / PUFF_ATTACK_SECONDS));
                float end = SmoothStep(Math.Clamp((PUFF_DURATION - t) / 0.2f, 0f, 1f));
                signal[i] = attack * end * (signal[i] * MathF.Exp(-t * 6f) + THUMP_LEVEL * MathF.Sin(phase) * MathF.Exp(-t * 16f));
            }

            Normalize(signal, PEAK);
            return signal;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Alpha(float cutoff, int sampleRate)
        {
            float dt = 1f / sampleRate;
            return dt / (1f / (2f * MathF.PI * cutoff) + dt);
        }

        //One-pole filters over a whole array (AimStopSynth's), and the high-pass as what the low-pass leaves
        private static float[] LowPass(float[] input, float cutoff, int sampleRate)
        {
            float alpha = Alpha(cutoff, sampleRate);
            float[] output = new float[input.Length];
            float previous = 0f;
            for (int i = 0; i < input.Length; i++)
            {
                previous += alpha * (input[i] - previous);
                output[i] = previous;
            }

            return output;
        }

        private static float[] HighPass(float[] input, float cutoff, int sampleRate)
        {
            float[] output = LowPass(input, cutoff, sampleRate);
            for (int i = 0; i < input.Length; i++) output[i] = input[i] - output[i];
            return output;
        }

        private static void Normalize(float[] signal, float target)
        {
            float peak = 0f;
            for (int i = 0; i < signal.Length; i++) peak = MathF.Max(peak, MathF.Abs(signal[i]));
            if (peak < 1e-6f) return;

            float scale = target / peak;
            for (int i = 0; i < signal.Length; i++) signal[i] *= scale;
        }

        private static float SmoothStep(float x) => x * x * (3f - 2f * x);
    }
}
