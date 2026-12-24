using BS3D.Audio;
using Prazsky.Core.Render;
using System;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// #1402: the cavern's two sounds hold to what this game asks of every effect (<see cref="CavernShowSynth"/>): their identity
    /// where the owner's monitor speakers play, no hiss, no click; and each to its own shape. How they sound is his ear's to say.
    /// </summary>
    public class CavernShowSynthTests
    {
        private const int SAMPLE_RATE = 44100;
        private const float BIN_HZ = 25f, TOP_HZ = 12000f;

        private readonly ITestOutputHelper _output;

        public CavernShowSynthTests(ITestOutputHelper output) => _output = output;

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void It_is_in_the_middle_of_the_spectrum_with_no_hiss_and_never_clicks(bool ring)
        {
            float[] signal = Render(ring);
            Assert.Equal(signal, Render(ring));

            float peak = 0f;
            foreach (float sample in signal)
            {
                Assert.True(float.IsFinite(sample));
                peak = MathF.Max(peak, MathF.Abs(sample));
            }

            //How loud it is, against the 0.9 an effect usually peaks at: the owner's "a little quieter" of 2026-12-24
            float quieter = 20f * MathF.Log10(peak / 0.9f);
            _output.WriteLine($"{(ring ? "ring" : "swarm")}: {quieter:F1} dB against an effect's usual peak");
            Assert.InRange(quieter, ring ? -7.2f : -5.2f, ring ? -6.8f : -4.8f);
            for (int i = 0; i < 4; i++)
            {
                Assert.InRange(MathF.Abs(signal[i]), 0f, 0.011f * peak);
                Assert.InRange(MathF.Abs(signal[signal.Length - 1 - i]), 0f, 0.011f * peak);
            }

            float carried = Share(signal, 300f, 4000f), hiss = Share(signal, 5000f, TOP_HZ);
            _output.WriteLine($"{(ring ? "ring" : "swarm")}: 300-4000 Hz {carried:P1}, above 5 kHz {hiss:P2}, RMS {Rms(signal, 0f, signal.Length / (float)SAMPLE_RATE):F3}");
            Assert.True(carried >= 0.90f, $"only {carried:P1} of the energy is at 300-4000 Hz");
            Assert.True(hiss <= 0.01f, $"{hiss:P2} of the energy is above 5 kHz");

            //The band check refuses the same sound at a fifth of its pitch: every sample held for five
            float[] low = signal.Take(signal.Length / 5).SelectMany(s => Enumerable.Repeat(s, 5)).ToArray();
            float lowCarried = Share(low, 300f, 4000f);
            _output.WriteLine($"  at a fifth of its pitch {lowCarried:P1}");
            Assert.True(lowCarried < 0.90f, "the band check would pass a bass-only sound");
        }

        /// <summary>The ring is struck while the crystals flare and the beams leave them, and rings on: each strike a rise of its own note.</summary>
        [Fact]
        public void The_crystals_are_struck_as_the_beams_leave_them_and_ring_out()
        {
            float[] signal = Render(ring: true);
            Assert.True(CavernShowSynth.STRIKES[0].At == 0f && CavernShowSynth.STRIKES[^1].At <= CavernCelebration.BEAMS_LAST);
            foreach ((float hz, float at, float _) in CavernShowSynth.STRIKES)
            {
                if (at == 0f) continue;
                float before = Tone(signal, hz, at - 0.06f, at), after = Tone(signal, hz, at + 0.005f, at + 0.065f);
                Assert.True(after > 2f * before, $"{hz} Hz is not struck at {at} s: {before} before, {after} after");
            }

            float struck = Rms(signal, 0f, 0.8f);
            Assert.InRange(Rms(signal, 1.6f, 2f) / struck, 0.05f, 0.7f);
            Assert.True(Rms(signal, CavernShowSynth.RING_DURATION - 0.1f, CavernShowSynth.RING_DURATION) < 0.05f * struck, "it is cut rather than ringing out");
        }

        /// <summary>The swarm is thickest as it leaves, then thins, and rises as it climbs.</summary>
        [Fact]
        public void The_swarm_thins_and_rises()
        {
            float[] signal = Render(ring: false);
            float third = CavernShowSynth.SWARM_DURATION / 3f;
            float first = Rms(signal, 0f, third), second = Rms(signal, third, 2f * third), last = Rms(signal, 2f * third, 3f * third);
            _output.WriteLine($"thirds {first:F3} {second:F3} {last:F3}");
            Assert.True(first > second && second > last && last > 0f);

            int cut = (int)(third * SAMPLE_RATE);
            float low = Centre(signal.Take(cut).ToArray()), high = Centre(signal.Skip(2 * cut).ToArray());
            _output.WriteLine($"centre {low:F0} Hz, then {high:F0} Hz");
            Assert.True(high > 1.2f * low, $"it does not rise: {low:F0} Hz to {high:F0} Hz");
        }

        private static float[] Render(bool ring) => ring ? CavernShowSynth.RenderRing(SAMPLE_RATE) : CavernShowSynth.RenderSwarm(SAMPLE_RATE);

        private static float Rms(float[] signal, float fromSeconds, float toSeconds)
        {
            int from = (int)(fromSeconds * SAMPLE_RATE), to = Math.Min((int)(toSeconds * SAMPLE_RATE), signal.Length);
            double sum = 0.0;
            for (int i = from; i < to; i++) sum += signal[i] * signal[i];
            return (float)Math.Sqrt(sum / (to - from));
        }

        private static float Tone(float[] signal, float hz, float fromSeconds, float toSeconds)
        {
            int from = (int)(MathF.Max(fromSeconds, 0f) * SAMPLE_RATE), to = (int)(toSeconds * SAMPLE_RATE);
            double re = 0.0, im = 0.0;
            for (int i = from; i < to; i++)
            {
                double window = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * (i - from) / (to - from - 1)), a = 2.0 * Math.PI * hz * i / SAMPLE_RATE;
                re += signal[i] * window * Math.Cos(a);
                im += signal[i] * window * Math.Sin(a);
            }
            return (float)(Math.Sqrt(re * re + im * im) / (to - from));
        }

        private static float Share(float[] signal, float lowHz, float highHz)
        {
            double all = 0.0, band = 0.0;
            for (float hz = BIN_HZ; hz <= TOP_HZ; hz += BIN_HZ)
            {
                double energy = Bin(signal, hz);
                all += energy;
                if (hz >= lowHz && hz <= highHz) band += energy;
            }
            return (float)(band / all);
        }

        private static float Centre(float[] signal)
        {
            double all = 0.0, weighted = 0.0;
            for (float hz = 200f; hz <= 4000f; hz += BIN_HZ)
            {
                double energy = Bin(signal, hz);
                all += energy;
                weighted += energy * hz;
            }
            return (float)(weighted / all);
        }

        //The energy at one frequency, a Goertzel over the whole signal: unwindowed, because a window drops the first and last
        //tenths, and the ring's strike is in its first
        private static double Bin(float[] signal, float hz)
        {
            double coefficient = 2.0 * Math.Cos(2.0 * Math.PI * hz / SAMPLE_RATE), s1 = 0.0, s2 = 0.0;
            for (int i = 0; i < signal.Length; i++)
            {
                double s0 = signal[i] + coefficient * s1 - s2;
                s2 = s1;
                s1 = s0;
            }
            return s1 * s1 + s2 * s2 - coefficient * s1 * s2;
        }
    }
}
