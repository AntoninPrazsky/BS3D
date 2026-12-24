using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// #1361: a ball going into water makes no sound, by the owner's ruling of 2026-12-24 (the synthesised splash did not read as one, and
    /// a drained cluster set it off over and over). The Game's audio has no splash to play, and what answers a ball in the water asks
    /// the audio for nothing. A new sound is #1419's: whoever ships it, heard by the owner, takes these rules away with it.
    /// </summary>
    public class WaterSilenceTests
    {
        //A line's comment, and a splash by any name in what is left: a voice, a ring, a synth, a method
        private static readonly Regex Comment = new(@"//.*$", RegexOptions.Multiline | RegexOptions.Compiled);
        private static readonly Regex ASplash = new("splash", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex TheAudio = new(@"\bAudio\b|\bVoiceBudget\b|\bSpeak\(", RegexOptions.Compiled);

        private static string Game(params string[] path) =>
            Path.Combine(new[] { Path.GetDirectoryName(Shipped.LevelsDirectory)! }.Concat(path).ToArray());

        private static string Code(string path) => Comment.Replace(File.ReadAllText(path), string.Empty);

        //A method's body by its declaration, to the brace that closes it at the declaration's own indent
        private static string Body(string path, string declaration)
        {
            string code = Code(path).Replace("\r\n", "\n");
            int at = code.IndexOf(declaration, System.StringComparison.Ordinal);
            Assert.True(at >= 0, $"{Path.GetFileName(path)} has no '{declaration}'");
            return code[at..code.IndexOf("\n        }\n", at, System.StringComparison.Ordinal)];
        }

        [Fact]
        public void The_audio_has_no_splash()
        {
            string[] sources = Directory.GetFiles(Game("Audio"), "*.cs", SearchOption.AllDirectories);
            Assert.True(sources.Length > 10);
            foreach (string source in sources)
            {
                Match found = ASplash.Match(Code(source));
                Assert.False(found.Success, $"{Path.GetFileName(source)} has a splash in its code at {found.Index}");
            }

            Assert.False(Directory.Exists(Game("Sfx")) && Directory.GetFiles(Game("Sfx")).Any(file => ASplash.IsMatch(Path.GetFileName(file))));
        }

        [Fact]
        public void A_ball_in_the_water_asks_the_audio_for_nothing()
        {
            Assert.DoesNotMatch(TheAudio, Body(Game("BS3DGame.Scene.cs"), "internal void SplashInWater("));
            Assert.DoesNotMatch(TheAudio, Body(Game("Screens", "GameplayScreen.Physics.cs"), "private void SplashBalls("));
        }

        [Theory]
        [InlineData("            _splashRing = new VoiceRing(_splash, SPLASH_VOICES, VoiceClass.Play, \"splash\");")]
        [InlineData("        public void PlaySplash(Vector3 world, float strength)")]
        [InlineData("    internal static class WaterSplashSynth")]
        public void The_rule_refuses_the_sound_that_was_there(string line) => Assert.Matches(ASplash, Comment.Replace(line, string.Empty));

        [Fact]
        public void The_rule_refuses_the_call_that_was_there() =>
            Assert.Matches(TheAudio, "            Audio.PlaySplash(at, WaterSplashes.StrengthOf(speed));");
    }
}
