using System;

namespace BS3D.Audio
{
    /// <summary>
    /// The two sounds of the cavern's own celebration (#1402), which has none of the fireworks' whistles and reports: the
    /// <b>ring of the crystals</b> as they flare, one struck glass after another as the beams leave them, and the <b>swarm</b>
    /// climbing, a scatter of small soft purrs that is thickest as it leaves, rises with it and thins to nothing.
    /// <para>
    /// Both are in A major, the victory recording's key and the star chimes', so neither can clash with what plays over them.
    /// <b>The ring's voice is glass</b>: the partials of a struck goblet (1, 2.32, 4.25), each a pair a hair apart, which is the slow
    /// beating that says crystal, where the game's bells and mallets have a bar's or a bell's partials and no beat. <b>The
    /// swarm's is a wing's</b>: a tone with a flutter in it. ⚠ No noise in either: the owner's standing rule is no hiss, and
    /// what glitters in the ear is what hisses first, so nothing is written over 4 kHz.
    /// </para>
    /// Pure arithmetic with no device in it, as <see cref="AimStopSynth"/> is, so the tests measure the lines the game plays
    /// (<c>CavernShowSynthTests</c>).
    /// </summary>
    internal static class CavernShowSynth
    {
        /// <summary>The whole of the ring: the strikes, and the glass ringing out.</summary>
        public const float RING_DURATION = 3.2f;

        /// <summary>The whole of the swarm's.</summary>
        public const float SWARM_DURATION = 4.6f;

        /// <summary>
        /// The peak each is normalised to, which is its level: played as they are (<c>CRYSTAL_RING_VOLUME</c>, <c>SWARM_RISE_VOLUME</c>)
        /// they stand well under the page's star chimes. At the effects' usual 0.9 the owner, who heard the show without its fanfare,
        /// wanted them a little quieter (#1402): the swarm is 5 dB under that, and the ring 7, because its loudest moment stood 4 dB over
        /// the swarm's and as loud as the fanfare in the band his speakers play.
        /// </summary>
        public const float RING_PEAK = 0.402f, SWARM_PEAK = 0.506f;

        /// <summary>The ring's strikes: the pitch, the second and how hard. From the middle up, over the seconds in which the
        /// crystals flare and the beams leave them (<c>CavernCelebration.BEAMS_LAST</c>).</summary>
        internal static readonly (float Hz, float At, float Level)[] STRIKES =
        {
            (440.00f, 0.00f, 1.00f),    //A4
            (659.26f, 0.07f, 0.80f),    //E5
            (554.37f, 0.16f, 0.72f),    //C#5
            (880.00f, 0.27f, 0.70f),    //A5
            (1108.73f, 0.40f, 0.52f),   //C#6
            (987.77f, 0.55f, 0.42f),    //B5
            (1318.51f, 0.72f, 0.44f),   //E6
        };

        //A struck goblet's partials over its note, how loud each is and how much sooner the higher ones die
        private static readonly (float Ratio, float Level, float Decay)[] GLASS = { (1f, 1f, 1f), (2.32f, 0.30f, 1.9f), (4.25f, 0.09f, 3.4f) };
        private const float GLASS_DECAY = 1.7f;         //a second, for the note itself at 440 Hz; higher ones die sooner
        private const float GLASS_BEAT_HZ = 1.7f;       //how far apart the pair of each partial is
        private const float STRIKE_SECONDS = 0.006f;
        private const float RING_TOP_HZ = 3400f;

        //The swarm: how many purrs, the notes they are taken from, low to high, and the flutter of a wing
        private const int PURRS = 90;
        private static readonly float[] NOTES = { 554.37f, 659.26f, 739.99f, 880f, 987.77f, 1108.73f, 1318.51f, 1479.98f, 1760f, 1975.53f };
        private const float FLUTTER_LOW_HZ = 24f, FLUTTER_HIGH_HZ = 38f, FLUTTER_DEPTH = 0.55f;
        private const float PURR_SHORTEST = 0.10f, PURR_LONGEST = 0.34f;
        private const float SWARM_TOP_HZ = 3200f;

        /// <summary>The ring's samples, mono, at <paramref name="sampleRate"/>: the same ones every time.</summary>
        public static float[] RenderRing(int sampleRate)
        {
            float[] signal = new float[(int)(sampleRate * RING_DURATION)];
            foreach ((float hz, float at, float level) in STRIKES)
            {
                int first = (int)(at * sampleRate);
                float decay = GLASS_DECAY * MathF.Sqrt(hz / 440f);
                foreach ((float ratio, float loud, float sooner) in GLASS)
                {
                    float partial = hz * ratio;
                    if (partial > 4000f) continue;
                    for (int i = first; i < signal.Length; i++)
                    {
                        float t = (float)(i - first) / sampleRate;
                        float pair = MathF.Sin(2f * MathF.PI * (partial - 0.5f * GLASS_BEAT_HZ) * t) + 0.6f * MathF.Sin(2f * MathF.PI * (partial + 0.5f * GLASS_BEAT_HZ) * t);
                        signal[i] += level * loud * pair * MathF.Exp(-t * decay * sooner) * SmoothStep(MathF.Min(1f, t / STRIKE_SECONDS));
                    }
                }
            }

            signal = LowPass(signal, RING_TOP_HZ, sampleRate);
            Close(signal, 0.4f, sampleRate);
            Normalize(signal, RING_PEAK);
            return signal;
        }

        /// <summary>The swarm's samples, mono, at <paramref name="sampleRate"/>: the same ones every time.</summary>
        public static float[] RenderSwarm(int sampleRate)
        {
            float[] signal = new float[(int)(sampleRate * SWARM_DURATION)];
            Random random = new(1402);
            for (int k = 0; k < PURRS; k++)
            {
                //Most of them early, as the most of the swarm is, and the last ones alone; the later, the higher and the softer
                float early = MathF.Pow((k + (float)random.NextDouble()) / PURRS, 1.7f);
                float length = Lerp(PURR_SHORTEST, PURR_LONGEST, (float)random.NextDouble());
                float at = early * (SWARM_DURATION - PURR_LONGEST - 0.05f);
                float hz = NOTES[Math.Clamp((int)(early * 5f + (float)random.NextDouble() * 5f), 0, NOTES.Length - 1)];
                float flutter = Lerp(FLUTTER_LOW_HZ, FLUTTER_HIGH_HZ, (float)random.NextDouble());
                float level = (0.35f + 0.65f * (float)random.NextDouble()) * (1f - 0.65f * early);
                float phase = 2f * MathF.PI * (float)random.NextDouble();

                int first = (int)(at * sampleRate), count = Math.Min((int)(length * sampleRate), signal.Length - first);
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / sampleRate, u = t / length;
                    float swell = MathF.Sin(MathF.PI * u);
                    float wing = 1f - FLUTTER_DEPTH * (0.5f + 0.5f * MathF.Sin(2f * MathF.PI * flutter * t + phase));

                    //It climbs a little as it goes, as a firefly does; a quiet octave is all the edge it has
                    float turn = 2f * MathF.PI * hz * (t + 0.012f * t * u);
                    signal[first + i] += level * swell * swell * wing * (MathF.Sin(turn) + 0.16f * MathF.Sin(2f * turn));
                }
            }

            signal = LowPass(LowPass(signal, SWARM_TOP_HZ, sampleRate), SWARM_TOP_HZ, sampleRate);
            Close(signal, 0.3f, sampleRate);
            Normalize(signal, SWARM_PEAK);
            return signal;
        }

        //The last of the sound eased to nothing, so it ends rather than being cut
        private static void Close(float[] signal, float seconds, int sampleRate)
        {
            int count = Math.Min((int)(seconds * sampleRate), signal.Length);
            for (int i = 0; i < count; i++) signal[signal.Length - 1 - i] *= SmoothStep((float)i / count);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        //A one-pole filter over a whole array (AimStopSynth's)
        private static float[] LowPass(float[] input, float cutoff, int sampleRate)
        {
            float dt = 1f / sampleRate, alpha = dt / (1f / (2f * MathF.PI * cutoff) + dt);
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
