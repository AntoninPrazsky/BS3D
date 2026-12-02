using BS3D.Audio;
using BS3D.Screens;
using System;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// #1292: the sound of the last three shots keeps the owner's rules for this game's effects and is what it says it is: one note,
    /// struck three times, neither rising (a reward here) nor falling (a "no"). The tests measure the arithmetic the game plays
    /// (<see cref="LastShotsSynth"/>); whether it is pleasant and heard as a warning is the owner's ear.
    /// <para>
    /// The band check is seen to refuse a planted fault (BestPractices.md §10): the same note down in the bass, which a monitor's
    /// speakers do not play (#726).
    /// </para>
    /// </summary>
    public class LastShotsSynthTests
    {
        private const int SAMPLE_RATE = 44100;
        private const float BIN_HZ = 25f;
        private const float TOP_HZ = 12000f;

        //What the owner's speakers carry, and the share of the energy that has to sit there (AimStopSynthTests' own figures)
        private const float BAND_LOW_HZ = 300f;
        private const float BAND_HIGH_HZ = 4000f;
        private const float BAND_SHARE = 0.80f;

        private readonly ITestOutputHelper _output;

        public LastShotsSynthTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void Render_is_the_same_every_time_at_its_peak_and_silent_at_both_ends()
        {
            float[] signal = LastShotsSynth.Render(SAMPLE_RATE);
            Assert.Equal((int)(SAMPLE_RATE * LastShotsSynth.Duration), signal.Length);
            Assert.Equal(signal, LastShotsSynth.Render(SAMPLE_RATE));

            float peak = 0f;
            foreach (float sample in signal)
            {
                Assert.True(float.IsFinite(sample));
                peak = MathF.Max(peak, MathF.Abs(sample));
            }
            Assert.InRange(peak, LastShotsSynth.PEAK - 0.001f, LastShotsSynth.PEAK + 0.001f);

            for (int i = 0; i < 4; i++)
            {
                Assert.InRange(MathF.Abs(signal[i]), 0f, 0.01f);
                Assert.InRange(MathF.Abs(signal[^(i + 1)]), 0f, 0.01f);
            }
        }

        [Fact]
        public void Its_identity_is_in_what_monitor_speakers_carry_and_it_has_no_hiss()
        {
            float[] signal = LastShotsSynth.Render(SAMPLE_RATE);
            float carried = BandShare(signal, BAND_LOW_HZ, BAND_HIGH_HZ);
            float hiss = BandShare(signal, 5000f, TOP_HZ);
            _output.WriteLine($"300-4000 Hz {carried:P1}, above 5 kHz {hiss:P2}");

            Assert.True(carried >= BAND_SHARE, $"only {carried:P1} of the energy is at 300-4000 Hz");
            Assert.True(hiss <= 0.02f, $"{hiss:P2} of the energy is above 5 kHz");
        }

        [Fact]
        public void The_note_in_the_bass_fails_the_band_check()
        {
            float carried = BandShare(LastShotsSynth.Render(SAMPLE_RATE, pitchScale: 0.2f), BAND_LOW_HZ, BAND_HIGH_HZ);
            _output.WriteLine($"the note at a fifth of its pitch: 300-4000 Hz {carried:P1}");

            Assert.True(carried < BAND_SHARE, $"the band check passed a bass note ({carried:P1} at 300-4000 Hz)");
        }

        /// <summary>
        /// Three strikes on the clock the keyboard flashes by, each as loud as the others, and one pitch: the note's own frequency
        /// holds more of every strike than its neighbours a semitone either side do.
        /// </summary>
        [Fact]
        public void One_note_is_struck_three_times_on_the_flashes()
        {
            float[] signal = LastShotsSynth.Render(SAMPLE_RATE);
            float first = 0f;

            for (int strike = 0; strike < LastShotsWarning.STRIKES; strike++)
            {
                float onset = strike * LastShotsWarning.STRIKE_SECONDS;
                float struck = Rms(signal, onset + 0.005f, onset + 0.06f);
                if (strike == 0) first = struck;
                else
                {
                    //Loud again after it had died away, and as loud as the first
                    float before = Rms(signal, onset - 0.05f, onset - 0.005f);
                    _output.WriteLine($"strike {strike + 1}: {struck:F3}, {before:F3} just before it");
                    Assert.True(struck > 4f * before, $"strike {strike + 1} runs into the one before it ({struck:F3} after {before:F3})");
                    Assert.InRange(struck, 0.85f * first, 1.2f * first);
                }

                float[] slice = signal[(int)(onset * SAMPLE_RATE)..(int)((onset + 0.35f) * SAMPLE_RATE)];
                double note = BinEnergy(slice, LastShotsSynth.NOTE_HZ);
                Assert.True(note > 3.0 * BinEnergy(slice, LastShotsSynth.NOTE_HZ * 1.0595f), $"strike {strike + 1} is sharp");
                Assert.True(note > 3.0 * BinEnergy(slice, LastShotsSynth.NOTE_HZ / 1.0595f), $"strike {strike + 1} is flat");
            }
        }

        private static float Rms(float[] signal, float from, float to)
        {
            double sum = 0.0;
            int first = (int)(from * SAMPLE_RATE), last = (int)(to * SAMPLE_RATE);
            for (int i = first; i < last; i++) sum += signal[i] * signal[i];
            return (float)Math.Sqrt(sum / (last - first));
        }

        private static float BandShare(float[] signal, float lowHz, float highHz) =>
            BandEnergy(signal, lowHz, highHz) / BandEnergy(signal, BIN_HZ, TOP_HZ);

        private static float BandEnergy(float[] signal, float lowHz, float highHz)
        {
            double energy = 0.0;
            for (float hz = MathF.Max(BIN_HZ, MathF.Ceiling(lowHz / BIN_HZ) * BIN_HZ); hz <= highHz; hz += BIN_HZ)
                energy += BinEnergy(signal, hz);
            return (float)energy;
        }

        //A Goertzel's single-frequency DFT under a Hann window
        private static double BinEnergy(float[] signal, float hz)
        {
            double w = 2.0 * Math.PI * hz / SAMPLE_RATE;
            double coefficient = 2.0 * Math.Cos(w);
            double s1 = 0.0, s2 = 0.0;

            for (int i = 0; i < signal.Length; i++)
            {
                double window = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / (signal.Length - 1));
                double s0 = signal[i] * window + coefficient * s1 - s2;
                s2 = s1;
                s1 = s0;
            }

            return s1 * s1 + s2 * s2 - coefficient * s1 * s2;
        }
    }
}
