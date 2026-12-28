using BS3D.Audio;
using Prazsky.Core.Render;
using System;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// #1401: the big top's two sounds hold to what this game asks of every effect (<see cref="CircusShowSynth"/>): their identity
    /// where the owner's monitor speakers play, and no hiss, which sparks are the easiest thing to break it with. And #1429: the jets are
    /// dry, by measures seen to refuse a bubbling (<see cref="Bubbling"/>). How they sound is his ear's to
    /// say; that they are neither inaudible to him, nor a hiss, nor built as water is, is said here.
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
            Assert.Equal(CircusShowParticles.JETS, CircusShowSynth.JETS);

            float[] signal = Render(jets: true);
            float burning = Rms(signal, 0.3f, 1.4f);

            //Every twentieth of a second of the burn, a hundredth apart, so that no hole falls between two looks: eight jets in their own time pause
            //together in most arrangements of them
            float least = float.MaxValue, most = 0f;
            for (float t = 0.3f; t < CircusShowSynth.JET_SECONDS - 0.15f; t += 0.01f)
            {
                float level = Rms(signal, t, t + 0.05f) / burning;
                least = MathF.Min(least, level);
                most = MathF.Max(most, level);
            }

            _output.WriteLine($"jets, 50 ms at a time: {least:F2} to {most:F2} of the burn's level");
            Assert.True(least >= 0.4f, $"it goes quiet while the jets burn: {least:F2} of its level");
            Assert.True(most <= 1.8f, $"it bursts out while the jets burn: {most:F2} of its level");

            Assert.True(Rms(signal, 0f, 0.03f) < 0.3f * burning, "it starts at once");
            Assert.InRange(Rms(signal, CircusShowSynth.JET_SECONDS, CircusShowSynth.JET_SECONDS + 0.15f) / burning, 0.15f, 0.9f);
            Assert.True(Rms(signal, CircusShowSynth.JETS_DURATION - 0.1f, CircusShowSynth.JETS_DURATION) < 0.1f * burning, "it is cut rather than dying");
        }

        /// <summary>
        /// What makes the sputter sparks and not bubbling water (#1429), measured off the signal while the jets burn: silence between the
        /// sparks, sparks that stand far over it, each over at once and without a note, little under 1 kHz, bursts and not a murmur, and
        /// nothing steady at the top.
        /// <para>
        /// ⚠ <b>Two of the seven know a bubble, Ring and Note.</b> Low knows water that lies deep; Quiet, Spikes, Bursts and TopFloor know the steady rush
        /// under the bubbles, and separate bubbles can pass them (<see cref="Bubbles_with_no_rush_under_them_are_refused_by_their_ring"/>).
        /// So neither Ring nor Note may be dropped on the strength of the others.
        /// </para>
        /// </summary>
        [Fact]
        public void The_jets_are_dry()
        {
            Dryness jets = new(Render(jets: true));
            _output.WriteLine($"jets: {jets}");

            Assert.True(jets.Quiet >= QUIET, $"only {jets.Quiet:P1} of the time is quiet: something sounds under the sparks");
            Assert.True(jets.Spikes >= SPIKES, $"the sparks do not stand out: kurtosis {jets.Spikes:F1}");
            Assert.True(jets.Ring <= RING, $"a spark rings on: {jets.Ring:F2} of its energy's shape is still there 2 ms later");
            Assert.True(jets.Note <= NOTE, $"the sparks have a pitch: {jets.Note:F2}");
            Assert.True(jets.Low <= LOW, $"{jets.Low:P1} of the energy is under 1 kHz");
            Assert.True(jets.Bursts >= BURSTS, $"it murmurs evenly: {jets.Bursts:F2}");
            Assert.True(jets.TopFloor <= TOP_FLOOR, $"the top is steady, a hiss: its floor is {jets.TopFloor:F1} dB under its level");
        }

        /// <summary>The measures above can say no: a bubbling, built as a bubbling is, fails every one of them.</summary>
        [Fact]
        public void A_bubbling_is_refused_by_every_measure()
        {
            Dryness wet = new(Bubbling());
            _output.WriteLine($"bubbling: {wet}");

            Assert.True(wet.Quiet < QUIET);
            Assert.True(wet.Spikes < SPIKES);
            Assert.True(wet.Ring > RING);
            Assert.True(wet.Note > NOTE);
            Assert.True(wet.Low > LOW);
            Assert.True(wet.Bursts < BURSTS);
            Assert.True(wet.TopFloor > TOP_FLOOR);
        }

        /// <summary>
        /// Bubbles alone, with quiet between them, are still water, and it is their ring that gives them away: the measures of a steady rush let them by.
        /// </summary>
        [Fact]
        public void Bubbles_with_no_rush_under_them_are_refused_by_their_ring()
        {
            Dryness bare = new(Bubbling(rush: false));
            _output.WriteLine($"bubbles alone: {bare}");

            Assert.True(bare.Ring > RING);
            Assert.True(bare.Note > NOTE);

            //Not a wish but a warning: these are no evidence against a bubble
            Assert.True(bare.Quiet >= QUIET && bare.Bursts >= BURSTS && bare.TopFloor <= TOP_FLOOR);
        }

        //⚠ RING is the one bound that lies inside the scatter of the design itself. It hangs on the few loudest spits, so over 300 seeds of the same jets it
        //runs from 0.00 to 0.15 (0.06 in the middle), and 12 of them are refused by it alone with no spark ringing. After a new seed, a Ring that fails while
        //Note stays well under its bound is the arrangement: take another seed
        private const float QUIET = 0.10f, SPIKES = 8f, RING = 0.11f, NOTE = 0.30f, LOW = 0.30f, BURSTS = 0.65f, TOP_FLOOR = -8f;

        /// <summary>The measures, over the second and a half in which the jets burn steadily.</summary>
        private readonly struct Dryness
        {
            /// <summary>The share of the time in which the sound is 10 dB or more under its own level, over 2 ms.</summary>
            public readonly float Quiet;

            /// <summary>The kurtosis of the samples: 3 for noise, more the farther its peaks stand out.</summary>
            public readonly float Spikes;

            /// <summary>How much of a loud instant's energy is still there 2 ms later: the autocovariance of the energy, 1 at once.</summary>
            public readonly float Ring;

            /// <summary>How much the loud moments repeat themselves two to four milliseconds on, as a ringing note does: a normalised autocorrelation.</summary>
            public readonly float Note;

            /// <summary>The share of the energy under 1 kHz.</summary>
            public readonly float Low;

            /// <summary>How unevenly the energy comes, from one hundredth of a second to the next: its deviation over its mean.</summary>
            public readonly float Bursts;

            /// <summary>How far the top (over 4 kHz) falls between the sparks: the tenth percentile of its level over 2 ms against its level, in dB.</summary>
            public readonly float TopFloor;

            public Dryness(float[] whole)
            {
                float[] signal = whole[(int)(0.3f * SAMPLE_RATE)..(int)(1.7f * SAMPLE_RATE)];
                float level = LevelOf(signal);

                float[] short2 = Levels(signal, 0.002f);
                Quiet = Array.FindAll(short2, l => l < level * 0.316f).Length / (float)short2.Length;

                double fourth = 0.0;
                foreach (float sample in signal) fourth += Math.Pow(sample / level, 4.0);
                Spikes = (float)(fourth / signal.Length);

                //The energy smoothed over half a millisecond, or the wave's own cycles would be read as a decay
                float[] energy = Array.ConvertAll(Levels(signal, 0.0005f, step: 1), l => l * l / (level * level) - 1f);
                int lag = (int)(0.002f * SAMPLE_RATE);
                double now = 0.0, later = 0.0;
                for (int i = 0; i + lag < energy.Length; i++)
                {
                    now += energy[i] * energy[i];
                    later += energy[i] * energy[i + lag];
                }

                Ring = (float)(later / now);
                Note = NoteOf(signal);
                Low = BandEnergy(signal, BIN_HZ, 1000f) / BandEnergy(signal, BIN_HZ, TOP_HZ);

                float[] hundredths = Array.ConvertAll(Levels(signal, 0.01f), l => l * l);
                double mean = 0.0, spread = 0.0;
                foreach (float e in hundredths) mean += e / hundredths.Length;
                foreach (float e in hundredths) spread += (e - mean) * (e - mean) / hundredths.Length;
                Bursts = (float)(Math.Sqrt(spread) / mean);

                //Two high-passes at 4 kHz, which leave a tenth of what is an octave under it
                float[] top = HighPass(HighPass(HighPass(signal, 4000f), 4000f), 4000f);
                float[] floor = Levels(top, 0.002f);
                Array.Sort(floor);
                TopFloor = 20f * MathF.Log10(floor[floor.Length / 10] / LevelOf(top));
            }

            public override string ToString() => $"quiet {Quiet:P1}, spikes {Spikes:F1}, ring {Ring:F3}, note {Note:F3}, under 1 kHz {Low:P1}, bursts {Bursts:F2}, top's floor {TopFloor:F1} dB";

            //The loudest attacks' own best match with themselves 2 to 4 ms later: each 6 ms from the attack on
            private static float NoteOf(float[] signal)
            {
                int length = (int)(0.006f * SAMPLE_RATE), shortest = (int)(0.002f * SAMPLE_RATE), longest = (int)(0.004f * SAMPLE_RATE);
                double sum = 0.0, weight = 0.0;
                for (int from = 0; from + length + longest < signal.Length; from += length / 2)
                {
                    double here = 0.0, best = 0.0;
                    for (int i = 0; i < length; i++) here += signal[from + i] * signal[from + i];
                    for (int lag = shortest; lag <= longest; lag++)
                    {
                        double match = 0.0;
                        for (int i = 0; i < length; i++) match += signal[from + i] * signal[from + i + lag];
                        best = Math.Max(best, match);
                    }

                    sum += best;
                    weight += here;
                }

                return (float)(sum / weight);
            }

            private static float LevelOf(float[] signal) => Levels(signal, (float)signal.Length / SAMPLE_RATE)[0];

            private static float[] Levels(float[] signal, float seconds, int step = 0)
            {
                int length = Math.Min(signal.Length, (int)MathF.Round(seconds * SAMPLE_RATE));
                if (step == 0) step = length;
                float[] levels = new float[(signal.Length - length) / step + 1];
                for (int f = 0; f < levels.Length; f++)
                {
                    double sum = 0.0;
                    for (int i = 0; i < length; i++) sum += signal[f * step + i] * signal[f * step + i];
                    levels[f] = (float)Math.Sqrt(sum / length);
                }

                return levels;
            }

            private static float[] HighPass(float[] input, float cutoff)
            {
                float alpha = 1f - MathF.Exp(-2f * MathF.PI * cutoff / SAMPLE_RATE), low = 0f;
                float[] output = new float[input.Length];
                for (int i = 0; i < input.Length; i++) output[i] = input[i] - (low += alpha * (input[i] - low));
                return output;
            }
        }

        /// <summary>
        /// Bubbling water from first principles: 230 bubbles a second, each a damped sine of its own pitch as a bubble in water is
        /// (at 1.4 kHz one dies in about 7 ms), over the steady <paramref name="rush"/> of the water they rise in, noise round 1 kHz.
        /// </summary>
        private static float[] Bubbling(bool rush = true)
        {
            float[] signal = new float[(int)(SAMPLE_RATE * CircusShowSynth.JETS_DURATION)];
            Random random = new(7);

            float once = 0f, twice = 0f, under = 0f;
            for (int i = 0; i < signal.Length; i++)
            {
                once += 0.24f * ((float)random.NextDouble() * 2f - 1f - once);
                twice += 0.24f * (once - twice);
                under += 0.06f * (twice - under);
                if (rush) signal[i] = twice - under;
            }

            for (int k = 0; k < 230f * CircusShowSynth.JETS_DURATION; k++)
            {
                int first = random.Next(signal.Length);
                float hz = 700f * MathF.Pow(2600f / 700f, (float)random.NextDouble()), level = (float)random.NextDouble() * 0.5f;
                for (int i = 0; i < 0.035f * SAMPLE_RATE && first + i < signal.Length; i++)
                {
                    float t = (float)i / SAMPLE_RATE;
                    signal[first + i] += level * MathF.Sin(2f * MathF.PI * hz * t) * MathF.Exp(-t / 0.007f);
                }
            }

            return signal;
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
