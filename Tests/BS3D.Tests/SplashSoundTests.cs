using BS3D.Audio;
using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// #1419: the recordings of a ball going into water, on the shipped files as the Game decodes them (<see cref="OggTrack"/>), and that the
    /// Game plays those or nothing: the owner refused the synthesised splash (#1361), so none stands behind a missing file.
    /// </summary>
    public class SplashSoundTests
    {
        private const int SAMPLE_RATE = 44100;

        private static readonly string[] Names =
            Enumerable.Range(1, SplashRule.TAKES).Select(take => "splash-one-" + take).Append("splash-many").ToArray();

        public static IEnumerable<object[]> Recordings() => Names.Select(name => new object[] { name });

        private readonly ITestOutputHelper _output;

        public SplashSoundTests(ITestOutputHelper output) => _output = output;

        /// <summary>
        /// Its identity is where the owner's monitor speakers play, 300 Hz to 4 kHz, with next to no hiss, and it ends in silence.
        /// </summary>
        [Theory]
        [MemberData(nameof(Recordings))]
        public void A_recording_is_carried_by_what_monitor_speakers_play_and_has_no_hiss(string name)
        {
            float[] signal = Load(name);
            float carried = BandShare(signal, 300f, 4000f), hiss = BandShare(signal, 5000f, SAMPLE_RATE / 2f);
            float seconds = signal.Length / (float)SAMPLE_RATE;
            _output.WriteLine($"{name}.ogg: {seconds:F2} s, 300-4000 Hz {carried:P1}, under 200 Hz {BandShare(signal, 0f, 200f):P1}, above 5 kHz {hiss:P2}");

            Assert.True(carried >= 0.80f, $"only {carried:P1} of {name}.ogg's energy is at 300-4000 Hz");
            Assert.True(hiss <= 0.02f, $"{hiss:P2} of {name}.ogg's energy is above 5 kHz");
            Assert.All(signal[^64..], sample => Assert.InRange(MathF.Abs(sample), 0f, 0.01f));
            if (name == "splash-many") Assert.InRange(seconds, 1.5f, 3f);
            else Assert.InRange(seconds, 0.3f, 0.8f);
        }

        /// <summary>
        /// The splash is there when the ball is: the first 10 ms within 6 dB of its loudest begins inside 30 ms. The renders open with quiet
        /// ticks of the tap up to 170 ms ahead of it, so a check that asked only for some sound at the start would pass them.
        /// </summary>
        [Theory]
        [MemberData(nameof(Recordings))]
        public void The_splash_itself_is_at_the_start_of_its_recording(string name)
        {
            float late = SplashAt(Load(name));
            _output.WriteLine($"{name}.ogg: the splash at {late * 1000f:F0} ms");
            Assert.True(late <= 0.03f, $"{name}.ogg's splash comes {late * 1000f:F0} ms after its start");
        }

        /// <summary>And refuses one that comes late behind a tick a sixth as loud.</summary>
        [Fact]
        public void The_start_check_refuses_a_tick_ahead_of_the_splash()
        {
            float[] splash = Load("splash-one-1"), late = new float[splash.Length + SAMPLE_RATE / 6];
            for (int i = 0; i < SAMPLE_RATE / 50; i++) late[i] = 0.15f * MathF.Sin(i * MathHelper.TwoPi * 3500f / SAMPLE_RATE);
            splash.CopyTo(late, SAMPLE_RATE / 6);
            Assert.InRange(SplashAt(late), 0.16f, 0.2f);
        }

        /// <summary>The band check refuses a sound no monitor speaker plays: the red step's recording.</summary>
        [Fact]
        public void The_band_check_refuses_a_bass() => Assert.True(BandShare(Load("ceiling-step"), 300f, 4000f) < 0.80f);

        /// <summary>Four takes are four sounds and not one: no two are the same to within a tenth of the first's energy.</summary>
        [Fact]
        public void The_takes_differ()
        {
            float[][] takes = Names.Take(SplashRule.TAKES).Select(Load).ToArray();
            for (int a = 0; a < takes.Length; a++)
                for (int b = a + 1; b < takes.Length; b++)
                {
                    double apart = 0, energy = 0;
                    for (int i = 0; i < Math.Min(takes[a].Length, takes[b].Length); i++)
                    {
                        apart += Math.Pow(takes[a][i] - takes[b][i], 2);
                        energy += Math.Pow(takes[a][i], 2);
                    }
                    Assert.True(apart > 0.1 * energy, $"{Names[a]} and {Names[b]} are one sound");
                }
        }

        private static readonly Regex Comment = new(@"//.*$", RegexOptions.Multiline | RegexOptions.Compiled);

        //A splash baked, rendered or synthesised, by any name, or a splash's recording asked for through the door that bakes
        private static readonly Regex ABakedSplash = new(@"Splash\w*Synth|(Bake|Render)\w*Splash|FromSfxOrBake\([^;]*splash",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        [Fact]
        public void No_synthesised_splash_stands_behind_a_missing_recording()
        {
            string audio = Path.GetDirectoryName(Repository.Find("Game", "Audio", "ProceduralAudio.cs"))!;
            string[] sources = Directory.GetFiles(audio, "*.cs");
            Assert.True(sources.Length > 10);
            foreach (string source in sources)
                Assert.DoesNotMatch(ABakedSplash, Comment.Replace(File.ReadAllText(source), string.Empty));

            string code = Comment.Replace(Repository.Text("Game", "Audio", "ProceduralAudio.cs"), string.Empty).Replace("\r\n", "\n");
            Assert.Equal(2, Regex.Matches(code, @"= FromSfxOrSilence\(SPLASH_").Count);
            int at = code.IndexOf("private static SoundEffect FromSfxOrSilence(", StringComparison.Ordinal);
            string loader = code[at..code.IndexOf("\n        }\n", at, StringComparison.Ordinal)];
            Assert.Contains("if (signal == null) return null;", loader);
            Assert.DoesNotContain("Bake", loader);
        }

        [Theory]
        [InlineData("_splash = ToSoundEffect(WaterSplashSynth.Render(SAMPLE_RATE));")]
        [InlineData("_splashMany = FromSfxOrBake(SPLASH_MANY_SFX, BakeRelease);")]
        [InlineData("private static SoundEffect BakeSplash()")]
        public void The_rule_refuses_a_synthesised_one(string line) => Assert.Matches(ABakedSplash, line);

        /// <summary>
        /// The one event that draws the ring feeds the rule, in every water and on the Potato path too: the session tells the host
        /// of each ball, and the host the audio, outside the path's own condition.
        /// </summary>
        [Fact]
        public void Every_ball_that_makes_a_ring_is_told_to_the_audio()
        {
            string session = Regex.Replace(Comment.Replace(Repository.Text("Game", "Screens", "GameplayScreen.Physics.cs"), string.Empty), @"\s+", " ");
            Assert.Matches(@"if \(!WaterEntry\.Splashes\([^;]*\)\) continue; SplashStart heard = Game\.SplashInWater\(at\.ToXna\(\), speed, _livedSeconds\);", session);

            //On the world's own clock, which a pause stops (SplashRuleTests says why) and each level's world begins again
            Assert.Contains("_livedSeconds += PHYSICS_TIMESTEP; _world.Step(PHYSICS_TIMESTEP", session);
            Assert.Contains("_livedSeconds = 0f; Game.Audio.ForgetSplashes();", session);

            string host = Regex.Replace(Comment.Replace(Repository.Text("Game", "BS3DGame.Scene.cs"), string.Empty), @"\s+", " ");
            Assert.Contains("if (!PotatoPath) _sceneRenderer?.Splash(_scene, at, speed, _wallClock); return Audio.PlaySplash(at, speed, lived);", host);
        }

        /// <summary>What the rule answers is what plays: the splash of many from its own voice and a plop from its take's, at the rule's level
        /// and pitch, and nothing where a file is missing.</summary>
        [Fact]
        public void The_audio_plays_what_the_rule_answers()
        {
            string code = Repository.Code("Game", "Audio", "ProceduralAudio.cs");
            string play = Regex.Replace(Repository.Body(code, "public SplashStart PlaySplash("), @"\s+", " ");
            Assert.Contains("SplashStart start = _splashRule.Enter(time, speed, world);", play);
            Assert.Contains("VoiceRing ring = many ? _splashManyRing : _splashOneRings[start.Take];", play);
            Assert.Matches(@"if \(ring != null\) Speak\(ring, start\.At, [^;]*\(many \? SPLASH_MANY_VOLUME : SPLASH_ONE_VOLUME\) \* start\.Level \* VolumeForDistance\(DistanceTo\(start\.At\)\) \* Level[^;]* start\.Pitch\);", play);

            string all = Regex.Replace(code, @"\s+", " ");
            Assert.Contains("if (_splashOne[take] != null) _splashOneRings[take] = new VoiceRing(_splashOne[take], ", all);
            Assert.Contains("if (_splashMany != null) _splashManyRing = new VoiceRing(_splashMany, ", all);
        }

        /// <summary>The recordings reach the three packages: the Windows game's folder, the Pi's and the APK take every .ogg of Game/Sfx.</summary>
        [Theory]
        [InlineData("Game", "Game.csproj", @"<Content Include=""Sfx\*.ogg"" CopyToOutputDirectory=""PreserveNewest"" />")]
        [InlineData("GamePi", "GamePi.csproj", @"<Content Include=""..\Game\Sfx\*.ogg"" Link=""Sfx\%(Filename)%(Extension)"" CopyToOutputDirectory=""PreserveNewest"" />")]
        [InlineData("GameAndroid", "GameAndroid.csproj", @"<AndroidAsset Include=""..\Game\Sfx\*.ogg"" Link=""Assets\Sfx\%(Filename)%(Extension)"" />")]
        public void Every_package_takes_the_whole_folder(string project, string file, string item)
        {
            foreach (string name in Names) Shipped.Sfx(name);
            Assert.Contains(item, Repository.Text(project, file));
        }

        private static float[] Load(string name)
        {
            byte[] pcm = OggTrack.Decode(Shipped.Sfx(name), SAMPLE_RATE);
            float[] signal = new float[pcm.Length / 4];
            for (int i = 0; i < signal.Length; i++)
                signal[i] = (short)(pcm[i * 4] | (pcm[i * 4 + 1] << 8)) / 32768f;
            return signal;
        }

        //Seconds to the first 10 ms, stepped by 5, that are within 6 dB of the loudest 10
        private static float SplashAt(float[] signal)
        {
            int step = SAMPLE_RATE / 200;
            float[] loud = new float[signal.Length / step - 1];
            for (int w = 0; w < loud.Length; w++)
                for (int i = w * step; i < (w + 2) * step; i++) loud[w] += signal[i] * signal[i];
            float top = loud.Max();
            return Array.FindIndex(loud, energy => energy >= top / 4f) * step / (float)SAMPLE_RATE;
        }

        //The share of the whole sound's energy between two frequencies, unwindowed (docs/game-feedback/sound-effects.md)
        private static float BandShare(float[] signal, float lowHz, float highHz)
        {
            int n = 1;
            while (n < signal.Length) n <<= 1;
            double[] re = new double[n], im = new double[n];
            for (int i = 0; i < signal.Length; i++) re[i] = signal[i];
            Spectrum.Fft(re, im);

            double band = 0, total = 0;
            for (int k = 1; k <= n / 2; k++)
            {
                double power = re[k] * re[k] + im[k] * im[k], hz = (double)k * SAMPLE_RATE / n;
                total += power;
                if (hz >= lowHz && hz < highHz) band += power;
            }
            return (float)(band / total);
        }
    }
}
