using System;

namespace BS3D.Audio
{
    /// <summary>
    /// The two sounds of the big top's own celebration (#1401), which has none of the fireworks' whistles and reports: the
    /// <b>jets of cold sparks</b>, a dry sputter that comes up with them and dies with them, and the <b>puff</b> the crown lets its
    /// confetti go with, a round breath of air.
    /// <para>
    /// ⚠ <b>A grain with a pitch that rings is a bubble.</b> A bubble in water IS a damped sine, at 1.4 kHz with a decay of 7 ms, and hundreds of
    /// those over a steady bed of noise are what the owner heard as bubbling water (#1429). So a spark here is a <b>click with no pitch</b>
    /// (<see cref="Click"/>: one bump and its two shoulders, over within a millisecond), nothing sounds under the clicks, and they come
    /// in bursts with quiet between them: each jet <b>spits</b>, a snap and a shower of tiny clicks that thins out within some hundredths of a second.
    /// </para>
    /// <para>
    /// ⚠ <b>Dry must not become bright.</b> A real crackle lives at the top of the spectrum, where the owner's monitor speakers play little and his standing
    /// rule, no hiss, holds. The dryness is in the shape and the timing instead, and a click of this shape has its energy round the
    /// pitch it is given with next to none far over it, so no filter is needed. The tests hold both (<c>CircusShowSynthTests</c>).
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

        /// <summary>How many jets spit at once, each in its own time: as many as stand round the tub (<c>CircusShowParticles.JETS</c>, which the tests hold this to).</summary>
        public const int JETS = 8;

        private const float JETS_ATTACK_SECONDS = 0.16f;

        //A jet's spits: how far apart on average, and the least of it as a share, so that a jet neither stammers nor falls into a beat
        private const float SPIT_SECONDS = 0.15f, SPIT_LEAST = 0.25f;
        private const float SPIT_SOFTEST = 0.55f;

        //From where the jets begin to go out, and how many times farther apart a jet's spits are by the end: they die by growing rare as well as quiet
        private const float DYING_FROM = JET_SECONDS - 0.25f, SPITS_RARER = 3f;

        //The snap a spit begins with: a few clicks inside two milliseconds, which is one dry report and not a row of them
        private const int SNAP_CLICKS = 6;
        private const float SNAP_SECONDS = 0.0009f;
        private const float SNAP_LOW_HZ = 900f, SNAP_HIGH_HZ = 2300f;

        //And the shower it throws off: how many tiny clicks, how soon they thin out, and how loud beside the snap
        private const int SHOWER_FEWEST = 45, SHOWER_MOST = 140;
        private const float SHOWER_SECONDS = 0.022f;
        private const float SHOWER_LOW_HZ = 1950f, SHOWER_HIGH_HZ = 3200f;
        private const float SHOWER_LEVEL = 0.34f;

        //How far the tallest clicks are turned down, as a share of the tallest, and over how long: a spiky sound at the same peak is a
        //quieter one, and this gives it back the loudness the owner set (PEAK) in its loudest moments, though not on average: there is quiet between the spits
        private const float CEILING = 0.4f, CEILING_SECONDS = 0.004f;

        //The puff: a breath of air whose band falls as it spreads, over a round thump that is only its weight
        private const float PUFF_ATTACK_SECONDS = 0.012f;
        private const float PUFF_FROM_HZ = 1700f, PUFF_TO_HZ = 480f;
        private const float THUMP_FROM_HZ = 210f, THUMP_TO_HZ = 120f;
        private const float THUMP_LEVEL = 0.22f;

        /// <summary>The jets' samples, mono, at <paramref name="sampleRate"/>: the same ones every time.</summary>
        public static float[] RenderJets(int sampleRate)
        {
            float[] signal = new float[(int)(sampleRate * JETS_DURATION)];

            //⚠ Another seed is another sound, and five in six of them have a hole in it: the eight jets catch their breath together, and for some
            //hundredths of a second nothing sounds under sparks still seen burning. This one is even; CircusShowSynthTests refuses a hole.
            Random random = new(106);

            for (int jet = 0; jet < JETS; jet++)
            {
                //Staggered, so that the eight do not all begin with a spit on the same instant
                float at = SPIT_SECONDS * (jet + Next(random)) / JETS;
                while (at < JETS_DURATION)
                {
                    float level = Lerp(SPIT_SOFTEST, 1f, Next(random));

                    float into = 0f;
                    for (int k = 0; k < SNAP_CLICKS; k++)
                    {
                        Click(signal, sampleRate, at + into, Between(random, SNAP_LOW_HZ, SNAP_HIGH_HZ),
                            EitherWay(random) * level * MathF.Exp(-into / SNAP_SECONDS) * Lerp(0.4f, 1f, Next(random)));
                        into += 2f * SNAP_SECONDS / SNAP_CLICKS * Next(random);
                    }

                    int shower = random.Next(SHOWER_FEWEST, SHOWER_MOST + 1);
                    for (int k = 0; k < shower; k++)
                    {
                        float after = Waiting(random, SHOWER_SECONDS);
                        Click(signal, sampleRate, at + after, Between(random, SHOWER_LOW_HZ, SHOWER_HIGH_HZ),
                            EitherWay(random) * SHOWER_LEVEL * level * Lerp(0.3f, 1f, Next(random)) * MathF.Exp(-after / (2f * SHOWER_SECONDS)));
                    }

                    float dying = Math.Clamp((at - DYING_FROM) / (JETS_DURATION - DYING_FROM), 0f, 1f);
                    at += SPIT_SECONDS * (SPIT_LEAST + Waiting(random, 1f - SPIT_LEAST)) * Lerp(1f, SPITS_RARER, dying);
                }
            }

            //Up with the jets, steady while they burn, and down as the last sparks do
            for (int i = 0; i < signal.Length; i++)
            {
                float t = (float)i / sampleRate;
                float down = Math.Clamp((JETS_DURATION - t) / (JETS_DURATION - DYING_FROM), 0f, 1f);
                signal[i] *= SmoothStep(MathF.Min(1f, t / JETS_ATTACK_SECONDS)) * SmoothStep(down);
            }

            Normalize(signal, 1f);
            Limit(signal, CEILING, (int)(CEILING_SECONDS * sampleRate));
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

        /// <summary>
        /// One spark: a Ricker pulse centred on <paramref name="at"/>, whose energy lies round <paramref name="hz"/> with none under 300 Hz to speak of
        /// and none far over it, and which is over before it could be heard as a note.
        /// </summary>
        private static void Click(float[] signal, int sampleRate, float at, float hz, float level)
        {
            float reach = 1.1f / hz;
            int from = Math.Max(0, (int)((at - reach) * sampleRate)), to = Math.Min(signal.Length, (int)((at + reach) * sampleRate) + 2);
            for (int i = from; i < to; i++)
            {
                float x = MathF.PI * hz * ((float)i / sampleRate - at);
                x *= x;
                signal[i] += level * (1f - 2f * x) * MathF.Exp(-x);
            }
        }

        private static float Next(Random random) => (float)random.NextDouble();

        //As often up as down, or the clicks' bumps would add into a push of the cone and their shoulders into a note
        private static float EitherWay(Random random) => random.Next(2) == 0 ? -1f : 1f;

        //A pitch between two, even by ear; and a wait whose lengths are those of things that happen independently
        private static float Between(Random random, float low, float high) => low * MathF.Pow(high / low, Next(random));
        private static float Waiting(Random random, float average) => -average * MathF.Log(1f - 0.999f * Next(random));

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

        /// <summary>
        /// Turns down whatever stands over <paramref name="ceiling"/>, a click with its surroundings: the gain a sample needs is taken over the
        /// <paramref name="window"/> round it and then averaged over the same, so it is down before the click and the wave is never bent.
        /// </summary>
        private static void Limit(float[] signal, float ceiling, int window)
        {
            int half = window / 2;
            float[] gain = new float[signal.Length];
            Array.Fill(gain, 1f);
            for (int i = 0; i < signal.Length; i++)
            {
                float size = MathF.Abs(signal[i]);
                if (size <= ceiling) continue;
                for (int k = Math.Max(0, i - half); k <= Math.Min(gain.Length - 1, i + half); k++) gain[k] = MathF.Min(gain[k], ceiling / size);
            }

            //The average as a running sum, or it would be the dearest part of the whole render
            double sum = 0.0;
            for (int k = 0; k < Math.Min(half, gain.Length); k++) sum += gain[k];
            for (int i = 0; i < signal.Length; i++)
            {
                if (i + half < gain.Length) sum += gain[i + half];
                if (i - half - 1 >= 0) sum -= gain[i - half - 1];
                signal[i] *= (float)(sum / (Math.Min(gain.Length - 1, i + half) - Math.Max(0, i - half) + 1));
            }
        }

        private static float SmoothStep(float x) => x * x * (3f - 2f * x);
    }
}
