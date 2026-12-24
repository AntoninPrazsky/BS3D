using BS3D.Audio;
using System;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// #1361: the splash of a ball going into the water, measured on the samples the game plays (<see cref="WaterSplashSynth"/>) as
    /// <see cref="AimStopSynthTests"/> measures the aim's stop: it carries on the owner's monitor speakers, does not hiss, and is a
    /// plop after a slap with drops after both. Whether it sounds like water is an ear's to say.
    /// </summary>
    public class WaterSplashSynthTests
    {
        private const int SAMPLE_RATE = 44100;
        private const float BIN_HZ = 25f;
        private const float TOP_HZ = 12000f;

        private readonly ITestOutputHelper _output;

        public WaterSplashSynthTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void Render_is_the_same_every_time_and_finite_and_at_its_peak_and_never_clicks()
        {
            float[] signal = WaterSplashSynth.Render(SAMPLE_RATE);
            Assert.Equal((int)(SAMPLE_RATE * WaterSplashSynth.DURATION), signal.Length);
            Assert.Equal(signal, WaterSplashSynth.Render(SAMPLE_RATE));

            float peak = 0f;
            foreach (float sample in signal)
            {
                Assert.True(float.IsFinite(sample));
                peak = MathF.Max(peak, MathF.Abs(sample));
            }
            Assert.InRange(peak, WaterSplashSynth.PEAK - 0.001f, WaterSplashSynth.PEAK + 0.001f);

            for (int i = 0; i < 4; i++)
            {
                Assert.InRange(MathF.Abs(signal[i]), 0f, 0.02f);
                Assert.InRange(MathF.Abs(signal[signal.Length - 1 - i]), 0f, 0.01f);
            }
        }

        /// <summary>Seen to fail with the bubbles two octaves down (a thud no monitor speaker plays).</summary>
        [Fact]
        public void Its_identity_is_in_what_monitor_speakers_carry_and_it_has_no_hiss()
        {
            float[] signal = WaterSplashSynth.Render(SAMPLE_RATE);
            float total = BandEnergy(signal, 0, signal.Length, BIN_HZ, TOP_HZ);
            float carried = BandEnergy(signal, 0, signal.Length, 300f, 4000f) / total;
            float hiss = BandEnergy(signal, 0, signal.Length, 5000f, TOP_HZ) / total;

            _output.WriteLine($"300-4000 Hz {carried:P1}, above 5 kHz {hiss:P2}");
            Assert.True(carried >= 0.80f, $"only {carried:P1} of the energy is at 300-4000 Hz");
            Assert.True(hiss <= 0.02f, $"{hiss:P2} of the energy is above 5 kHz");
        }

        /// <summary>What says water: the plop's pitch climbs, as a bubble's does on its way up, and the last of the sound is the drops,
        /// higher than the plop and much quieter. Seen to fail with the bubble's glide turned over.</summary>
        [Fact]
        public void The_plop_climbs_and_the_drops_come_after_it()
        {
            float[] signal = WaterSplashSynth.Render(SAMPLE_RATE);
            int At(float seconds) => (int)(seconds * SAMPLE_RATE);
            float plop = WaterSplashSynth.PLOP_SECONDS;

            float early = Centre(signal, At(plop + 0.01f), At(plop + 0.07f), 300f, 900f);
            float late = Centre(signal, At(plop + 0.1f), At(plop + 0.16f), 300f, 900f);
            float drops = Centre(signal, At(0.38f), At(0.66f), 300f, 4000f);
            _output.WriteLine($"plop {early:F0} Hz then {late:F0} Hz, drops {drops:F0} Hz");
            Assert.True(late > early * 1.15f, $"the plop does not climb: {early:F0} Hz then {late:F0} Hz");
            Assert.True(drops > 1000f, $"the drops are at {drops:F0} Hz");

            float body = Rms(signal, 0, At(0.25f)), tail = Rms(signal, At(0.38f), At(0.66f));
            _output.WriteLine($"RMS {body:F3} then {tail:F3}");
            Assert.InRange(tail, 0.005f, body * 0.35f);
        }

        //Where the energy of a slice lies, between two frequencies
        private static float Centre(float[] signal, int from, int to, float lowHz, float highHz)
        {
            double sum = 0.0, weighted = 0.0;
            for (float hz = lowHz; hz <= highHz; hz += BIN_HZ)
            {
                double energy = BinEnergy(signal, from, to, hz);
                sum += energy;
                weighted += energy * hz;
            }
            return (float)(weighted / sum);
        }

        private static float Rms(float[] signal, int from, int to)
        {
            double sum = 0.0;
            for (int i = from; i < to; i++) sum += signal[i] * signal[i];
            return (float)Math.Sqrt(sum / (to - from));
        }

        //The energy between two frequencies, summed over bins BIN_HZ apart, each one a Goertzel's single-frequency DFT
        private static float BandEnergy(float[] signal, int from, int to, float lowHz, float highHz)
        {
            double energy = 0.0;
            for (float hz = MathF.Max(BIN_HZ, MathF.Ceiling(lowHz / BIN_HZ) * BIN_HZ); hz <= highHz; hz += BIN_HZ)
                energy += BinEnergy(signal, from, to, hz);
            return (float)energy;
        }

        private static double BinEnergy(float[] signal, int from, int to, float hz)
        {
            double w = 2.0 * Math.PI * hz / SAMPLE_RATE;
            double coefficient = 2.0 * Math.Cos(w);
            double s1 = 0.0, s2 = 0.0;

            for (int i = from; i < to; i++)
            {
                //A Hann window, so the slice's own edges do not leak into the neighbouring bins
                double window = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * (i - from) / (to - from - 1));
                double s0 = signal[i] * window + coefficient * s1 - s2;
                s2 = s1;
                s1 = s0;
            }

            return s1 * s1 + s2 * s2 - coefficient * s1 * s2;
        }
    }
}
