using BS3D.Audio;
using Prazsky.Core.Render;
using System;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// #1401: the big top's two sounds hold to what this game asks of every effect (<see cref="CircusShowSynth"/>): their identity
    /// where the owner's monitor speakers play, and no hiss, which a sizzle made of noise is the easiest thing to break. How they
    /// sound is his ear's to say; that they are neither inaudible to him nor a hiss is said here.
    /// </summary>
    public class CircusShowSynthTests
    {
        private const int SAMPLE_RATE = 44100;
        private const float BIN_HZ = 25f, TOP_HZ = 12000f;

        private readonly ITestOutputHelper _output;

        public CircusShowSynthTests(ITestOutputHelper output) => _output = output;

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void It_is_in_the_middle_of_the_spectrum_with_no_hiss_and_never_clicks(bool jets)
        {
            float[] signal = Render(jets);
            Assert.Equal(signal, Render(jets));

            float peak = 0f;
            double power = 0.0;
            foreach (float sample in signal)
            {
                Assert.True(float.IsFinite(sample));
                peak = MathF.Max(peak, MathF.Abs(sample));
                power += sample * sample;
            }

            //How loud it is, against the 0.9 an effect usually peaks at: the owner's "a little quieter" of 2026-12-24
            float quieter = 20f * MathF.Log10(peak / 0.9f);
            _output.WriteLine($"{(jets ? "jets" : "puff")}: {quieter:F1} dB against an effect's usual peak");
            Assert.InRange(quieter, -5.2f, -4.8f);
            for (int i = 0; i < 4; i++)
            {
                Assert.InRange(MathF.Abs(signal[i]), 0f, 0.011f * peak);
                Assert.InRange(MathF.Abs(signal[signal.Length - 1 - i]), 0f, 0.011f * peak);
            }

            float total = BandEnergy(signal, BIN_HZ, TOP_HZ);
            float carried = BandEnergy(signal, 300f, 4000f) / total;
            float hiss = BandEnergy(signal, 5000f, TOP_HZ) / total;
            _output.WriteLine($"{(jets ? "jets" : "puff")}: 300-4000 Hz {carried:P1}, above 5 kHz {hiss:P2}, RMS {Math.Sqrt(power / signal.Length):F3}");

            Assert.True(carried >= 0.80f, $"only {carried:P1} of the energy is at 300-4000 Hz");
            Assert.True(hiss <= 0.02f, $"{hiss:P2} of the energy is above 5 kHz");
        }

        /// <summary>The jets are heard for as long as they are seen: up at once, steady while they burn, and down after them rather than cut.</summary>
        [Fact]
        public void The_jets_sound_for_as_long_as_they_burn()
        {
            Assert.Equal(CircusCelebration.JET_SECONDS, CircusShowSynth.JET_SECONDS);

            float[] signal = Render(jets: true);
            float burning = Rms(signal, 0.3f, 1.4f);
            for (float t = 0.3f; t < 1.3f; t += 0.1f) Assert.InRange(Rms(signal, t, t + 0.1f) / burning, 0.7f, 1.4f);

            Assert.True(Rms(signal, 0f, 0.03f) < 0.3f * burning, "it starts at once");
            Assert.InRange(Rms(signal, CircusShowSynth.JET_SECONDS, CircusShowSynth.JET_SECONDS + 0.15f) / burning, 0.15f, 0.9f);
            Assert.True(Rms(signal, CircusShowSynth.JETS_DURATION - 0.1f, CircusShowSynth.JETS_DURATION) < 0.1f * burning, "it is cut rather than dying");
        }

        private static float[] Render(bool jets) => jets ? CircusShowSynth.RenderJets(SAMPLE_RATE) : CircusShowSynth.RenderPuff(SAMPLE_RATE);

        private static float Rms(float[] signal, float fromSeconds, float toSeconds)
        {
            int from = (int)(fromSeconds * SAMPLE_RATE), to = Math.Min((int)(toSeconds * SAMPLE_RATE), signal.Length);
            double sum = 0.0;
            for (int i = from; i < to; i++) sum += signal[i] * signal[i];
            return (float)Math.Sqrt(sum / (to - from));
        }

        //The energy between two frequencies: a Goertzel every BIN_HZ over a Hann window (AimStopSynthTests)
        private static float BandEnergy(float[] signal, float lowHz, float highHz)
        {
            double energy = 0.0;
            for (float hz = MathF.Max(BIN_HZ, MathF.Ceiling(lowHz / BIN_HZ) * BIN_HZ); hz <= highHz; hz += BIN_HZ)
            {
                double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * hz / SAMPLE_RATE), s1 = 0.0, s2 = 0.0;
                for (int i = 0; i < signal.Length; i++)
                {
                    double window = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / (signal.Length - 1));
                    double s0 = signal[i] * window + coefficient * s1 - s2;
                    s2 = s1;
                    s1 = s0;
                }

                energy += s1 * s1 + s2 * s2 - coefficient * s1 * s2;
            }

            return (float)energy;
        }
    }
}
