using BS3D.Audio;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Which recording of a family a level plays on every way a player comes back to it (#1200, #1407). The game asks
    /// <see cref="RecordingChoice"/> and builds a chain head from the answer: a level states its place when it is built,
    /// and Continue builds a head without building the level. These walk those sequences, with no audio device.
    /// </summary>
    public class RecordingChoiceTests
    {
        private const int FAMILY = 10;

        /// <summary>A chain head built as <c>GameMusic.Advance</c> builds one, returning the recording it played.</summary>
        private static int Build(RecordingChoice choice)
        {
            int variant = choice.Head;
            choice.Played(variant);
            return variant;
        }

        /// <summary>A level built and its theme started: Play, the picker, Retry, Restart, Next and a relaunch all do this.</summary>
        private static int OpenLevel(RecordingChoice choice, int place)
        {
            choice.State(place);
            return Build(choice);
        }

        [Fact]
        public void ALevelLeftForTheMainMenuAndContinuedPlaysTheRecordingItOpenedOn()
        {
            for (int place = 0; place < FAMILY; place++)
            {
                RecordingChoice choice = new(FAMILY);

                Assert.Equal(place, OpenLevel(choice, place));

                //Main Menu retires the chain and Continue builds another with nothing stated in between, twice over
                Assert.Equal(place, Build(choice));
                Assert.Equal(place, Build(choice));
            }
        }

        [Fact]
        public void ALevelContinuedBeforeItsRecordingHadLoadedStillPlaysItsOwn()
        {
            RecordingChoice choice = new(FAMILY);

            //The first level of a session: stated, and left for the menu while the file was still decoding
            choice.State(3);

            Assert.Equal(3, Build(choice));
        }

        [Fact]
        public void ALevelBuiltAgainPlaysItsOwnWhateverWasPlayedMeanwhile()
        {
            RecordingChoice choice = new(FAMILY);

            Assert.Equal(2, OpenLevel(choice, 2));
            Assert.Equal(2, OpenLevel(choice, 2));   //Retry, Restart
            Assert.Equal(3, OpenLevel(choice, 3));   //Next
            Assert.Equal(3, Build(choice));          //Main Menu, Continue on the next level
            Assert.Equal(2, OpenLevel(choice, 2));   //Main Menu, the picker, the earlier level
            Assert.Equal(2, Build(choice));
        }

        [Fact]
        public void APlaceBeyondTheFamilyWrapsRound()
        {
            RecordingChoice choice = new(FAMILY);

            Assert.Equal(2, OpenLevel(choice, 12));
            Assert.Equal(2, Build(choice));
        }

        [Fact]
        public void ALevelOutsideAnySetKeepsItsRecordingOnContinueAndMovesOnWhenBuiltAgain()
        {
            RecordingChoice choice = new(FAMILY);

            Assert.Equal(0, OpenLevel(choice, -1));
            Assert.Equal(0, Build(choice));          //Continue
            Assert.Equal(1, OpenLevel(choice, -1));  //Built again: the rotation
            Assert.Equal(1, Build(choice));
        }

        [Fact]
        public void AnUnreadableRecordingGivesItsPlaceToTheNextOneAndContinueKeepsThat()
        {
            RecordingChoice choice = new(FAMILY);
            choice.State(9);

            Assert.Equal(9, choice.Head);
            choice.Skip(9);

            Assert.Equal(0, Build(choice));
            Assert.Equal(0, Build(choice));
        }
    }
}
