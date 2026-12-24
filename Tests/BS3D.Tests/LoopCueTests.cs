using BS3D.Audio;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The front end's loops - the main menu's and the pause's - and the fanfare of a level just ended (#1415). The game
    /// asks <see cref="LoopCue"/> whether a loop may start; these walk it frame by frame with no audio device, and hold
    /// that <c>GameMusic</c> starts neither loop any other way.
    /// </summary>
    public class LoopCueTests
    {
        [Fact]
        public void ALoopWantedWhileAFanfareSoundsStartsOnceWhenItEnds()
        {
            LoopCue cue = new();
            cue.Ask();

            for (int frame = 0; frame < 600; frame++) Assert.False(cue.TakeStart(announcing: true));

            Assert.True(cue.TakeStart(announcing: false));
            Assert.False(cue.TakeStart(announcing: false));
        }

        [Fact]
        public void ALoopWantedWithNoFanfareStartsAtOnce()
        {
            //A pause in mid-play, and the main menu reached from one
            LoopCue cue = new();
            cue.Ask();

            Assert.True(cue.TakeStart(announcing: false));
        }

        [Fact]
        public void ALoopWithdrawnWhileItWaitedNeverStarts()
        {
            //Resume, Continue or a level started before the fanfare has ended
            LoopCue cue = new();
            cue.Ask();
            Assert.False(cue.TakeStart(announcing: true));

            cue.Withdraw();

            Assert.False(cue.TakeStart(announcing: false));
        }

        [Fact]
        public void ALoopNobodyAskedForNeverStarts()
        {
            Assert.False(new LoopCue().TakeStart(announcing: false));
        }

        /// <summary>
        /// A second place that plays either loop would start it past its cue, over a fanfare again. Read as source, since
        /// <c>GameMusic</c> holds voices and cannot run without a device.
        /// </summary>
        [Theory]
        [InlineData("menu-music", "_menuCue.TakeStart(announcing)")]
        [InlineData("pause-music", "_pauseCue.TakeStart(announcing)")]
        public void GameMusicStartsALoopInOnePlaceAndOnlyOnItsCue(string voice, string cue)
        {
            string source = Repository.Code("Game", "Audio", "GameMusic.cs");

            Assert.Single(Regex.Matches(source, Regex.Escape($"\"{voice}\"")));
            Assert.Matches(Regex.Escape(cue) + @"[^}]*\{[^}]*" + Regex.Escape($"\"{voice}\""), source);
        }

        /// <summary>
        /// What the cues are told: the fanfare from the call that asks for it, not only while it sounds, or a loop wanted on
        /// the frame of the win would start before the piece is made. Read as source for the same reason.
        /// </summary>
        [Fact]
        public void TheCuesAreToldOfAFanfareFromTheCallThatAsksForIt()
        {
            Assert.Contains("bool announcing = _fanfares.IsAnnouncing;", Repository.Code("Game", "Audio", "GameMusic.cs"));
            Assert.Contains("IsAnnouncing => _fanfareBake != null || IsFanfarePlaying;",
                Repository.Code("Game", "Audio", "ProceduralMusic.cs"));
        }
    }
}
