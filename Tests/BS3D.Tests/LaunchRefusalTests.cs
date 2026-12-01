using Prazsky.BS3D.Levels;
using System;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// A launch whose arguments are not exact starts nothing and says what is wrong (#1280, the owner's decision): what a
    /// person is told (<see cref="LaunchRefusal.Message"/>), which launches are runs nobody is at and get no message box
    /// (<see cref="LaunchRefusal.IsUnattended"/>), and which level a <c>level=</c> names, or none
    /// (<see cref="StartupLevel.Find"/>, asked of the shipped set). The parse itself and the refusal are seen in the Game:
    /// its parser is the Game's own and needs the Game.
    /// </summary>
    public class LaunchRefusalTests
    {
        [Fact]
        public void The_message_names_each_argument_as_written_with_its_reason()
        {
            string message = LaunchRefusal.Message(new[]
            {
                new LaunchFault("levle=3", "no such argument"),
                new LaunchFault(@"levelfile=Levels\No Such.json", "no such file"),
            });

            Assert.StartsWith("2 launch arguments are not exact.", message);

            //Each argument on a line of its own, its reason on the next: a box breaks long lines where it likes
            string[] lines = message.Split('\n');
            int first = Array.IndexOf(lines, "levle=3");
            int second = Array.IndexOf(lines, @"levelfile=Levels\No Such.json");
            Assert.True(first > 0 && second > first, message);
            Assert.Equal("no such argument", lines[first + 1].Trim());
            Assert.Equal("no such file", lines[second + 1].Trim());

            Assert.Contains("Nothing was started", message);
            Assert.EndsWith("correct them and start the game again.", message);
        }

        [Fact]
        public void One_fault_is_told_in_the_singular()
        {
            string message = LaunchRefusal.Message(new[] { new LaunchFault("width=abc", "'abc' is not a value width= takes") });

            Assert.StartsWith("A launch argument is not exact.", message);
            Assert.EndsWith("correct it and start the game again.", message);
        }

        [Theory]
        [InlineData("level=3 shot=12")]
        [InlineData("SHOT=12")]
        [InlineData("capture=C:/tmp/clip level=7")]
        [InlineData("levle=3 nofocuspause")]
        [InlineData("logfps nocap")]
        [InlineData("checkargs level=3")]
        public void A_line_that_photographs_films_measures_or_checks_itself_is_a_run_nobody_is_at(string line)
        {
            Assert.True(LaunchRefusal.IsUnattended(line.Split(' '), variable: null));
        }

        [Theory]
        [InlineData("level=Crown levelfile=Levels/Prototypes/CatLanterns.json userdata=C:/x nosplash")]
        [InlineData("levle=3")]
        [InlineData("")]
        //A mark is a whole name: these only begin or end like one
        [InlineData("shots=12 nofocuspauses logfpsx cutshot=1.5")]
        public void A_line_a_person_starts_is_not(string line)
        {
            string[] args = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            Assert.False(LaunchRefusal.IsUnattended(args, variable: null));
            Assert.False(LaunchRefusal.IsUnattended(args, variable: string.Empty));

            //And the variable says so of any line
            Assert.True(LaunchRefusal.IsUnattended(args, variable: "1"));
        }

        [Fact]
        public void A_level_is_named_by_its_place_its_name_or_its_file_and_by_nothing_else()
        {
            LevelSet set = LevelSet.Load(System.IO.Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName));

            Assert.Equal(0, StartupLevel.Find(set, "1"));
            Assert.Equal(set.Count - 1, StartupLevel.Find(set, set.Count.ToString()));

            //Column is the file Ten.json: either names it, in any case
            int column = Enumerable.Range(0, set.Count).Single(i => set.DisplayName(i) == "Column");
            Assert.Equal(column, StartupLevel.Find(set, "Column"));
            Assert.Equal(column, StartupLevel.Find(set, "column"));
            Assert.Equal(column, StartupLevel.Find(set, "Ten"));

            //What used to start the first level instead
            Assert.Equal(-1, StartupLevel.Find(set, "0"));
            Assert.Equal(-1, StartupLevel.Find(set, (set.Count + 1).ToString()));
            Assert.Equal(-1, StartupLevel.Find(set, "Colum"));
            Assert.Equal(-1, StartupLevel.Find(set, "Ten.json"));
            Assert.Equal(-1, StartupLevel.Find(set, ""));
            Assert.Equal(-1, StartupLevel.Find(null, "1"));
        }
    }
}
