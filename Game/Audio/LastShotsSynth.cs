using BS3D.Screens;
using System;

namespace BS3D.Audio
{
    /// <summary>
    /// The sound of the last three shots (#1292): one struck note, <b>the same note three times</b>, a strike for each ball that is
    /// left and each on the instant the keyboard flashes (<see cref="LastShotsWarning.STRIKE_SECONDS"/>).
    /// <para>
    /// <b>Why it neither rises nor falls.</b> In this game a rising figure is a reward (the stars, a new best) and a falling one is
    /// a "no" or a loss (the refused shot, the broken streak). A warning is neither: nothing has been won or lost yet. One pitch
    /// repeated is the plain word for "attention", and nothing else in the game says it.
    /// </para>
    /// <para>
    /// <b>The owner's rules for the game's sounds, kept by construction</b> (<c>docs/game-feedback/sound-effects.md</c>): pleasant
    /// over credible, so a rounded struck tone and not a buzzer, no noise in it, no drive, peak-normalised; its identity in 300 Hz
    /// to 4 kHz, where his monitor's own speakers play. A quiet minor third over the note (<see cref="THIRD"/>) is what makes it
    /// a warning and not a doorbell.
    /// </para>
    /// Pure arithmetic in a file of its own, as <see cref="StreakBreakSynth"/> is, so the tests compile the lines the game plays.
    /// </summary>
    internal static class LastShotsSynth
    {
        /// <summary>The note, D5: over the gun's own thump and the landing's thud, under the chimes of the rewards.</summary>
        public const float NOTE_HZ = 587.33f;

        /// <summary>How long the last strike is left to ring, in seconds.</summary>
        public const float TAIL_SECONDS = 0.55f;

        /// <summary>The peak the sound is normalised to, the other effects' headroom.</summary>
        public const float PEAK = 0.9f;

        /// <summary>The minor third over the note, as a ratio, and its level against the note's 1.</summary>
        public const float THIRD = 1.18921f, THIRD_LEVEL = 0.38f;

        //How a strike comes on and dies: slow enough not to click, gone enough by the next that the three are told apart
        private const float ATTACK_SECONDS = 0.004f;
        private const float DECAY_PER_SECOND = 8f;
        private const float RELEASE_SECONDS = 0.04f;

        //The note's octave and its third partial, and how much faster that one dies: the edge of the mallet
        private const float OCTAVE = 0.3f;
        private const float PARTIAL = 3f, PARTIAL_LEVEL = 0.16f, PARTIAL_DECAY = 2.5f;

        /// <summary>Where the partials are rolled off, twice, as the aim stop's and the streak's are.</summary>
        public const float ROUNDING_CUTOFF_HZ = 3000f;

        /// <summary>How long the whole sound lasts, in seconds.</summary>
        public static float Duration => (LastShotsWarning.STRIKES - 1) * LastShotsWarning.STRIKE_SECONDS + TAIL_SECONDS;

        /// <summary>The sound, mono at <paramref name="sampleRate"/>: the same every time.</summary>
        public static float[] Render(int sampleRate) => Render(sampleRate, 1f);

        /// <summary>
        /// <see cref="Render(int)"/> with every pitch scaled by <paramref name="pitchScale"/>. Only the tests ask for another
        /// scale than 1: the note down in the bass is the planted fault the band check has to refuse.
        /// </summary>
        internal static float[] Render(int sampleRate, float pitchScale)
        {
            float[] signal = new float[(int)(sampleRate * Duration)];
            for (int n = 0; n < LastShotsWarning.STRIKES; n++)
                AddStrike(signal, sampleRate, n * LastShotsWarning.STRIKE_SECONDS, NOTE_HZ * pitchScale);

            signal = LowPass(LowPass(signal, ROUNDING_CUTOFF_HZ, sampleRate), ROUNDING_CUTOFF_HZ, sampleRate);

            //The end faded to silence, so the last strike's ring never stops on a click
            int release = (int)(RELEASE_SECONDS * sampleRate);
            for (int i = 0; i < release && i < signal.Length; i++)
                signal[signal.Length - 1 - i] *= SmoothStep((float)i / release);

            Normalize(signal, PEAK);
            return signal;
        }

        /// <summary>One strike from <paramref name="start"/> to the end of the buffer.</summary>
        private static void AddStrike(float[] signal, int sampleRate, float start, float hz)
        {
            for (int i = (int)(start * sampleRate), n = 0; i < signal.Length; i++, n++)
            {
                float t = (float)n / sampleRate;
                float phase = 2f * MathF.PI * hz * t;
                float body = MathF.Min(1f, t / ATTACK_SECONDS) * MathF.Exp(-t * DECAY_PER_SECOND);

                signal[i] += body * (MathF.Sin(phase) + OCTAVE * MathF.Sin(2f * phase) + THIRD_LEVEL * MathF.Sin(THIRD * phase)
                    + PARTIAL_LEVEL * MathF.Exp(-t * DECAY_PER_SECOND * PARTIAL_DECAY) * MathF.Sin(PARTIAL * phase));
            }
        }

        /// <summary>A one-pole low-pass over a whole array; the same arithmetic as <c>ProceduralAudio.LowPassArray</c>.</summary>
        private static float[] LowPass(float[] input, float cutoff, int sampleRate)
        {
            float dt = 1f / sampleRate;
            float rc = 1f / (2f * MathF.PI * cutoff);
            float alpha = dt / (rc + dt);

            float[] output = new float[input.Length];
            float previous = 0f;
            for (int i = 0; i < input.Length; i++)
            {
                previous += alpha * (input[i] - previous);
                output[i] = previous;
            }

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
