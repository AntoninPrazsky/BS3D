using BS3D.Screens;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Where a <c>levelfile=</c> argument points (#1278, <see cref="LevelFilePath"/>): a relative path is found beside the
    /// game when the folder the game was started from has no such file, so a launcher in another folder plays the level
    /// it names and not the session's fallback pyramid. The disk is a set of paths here.
    /// </summary>
    public class LevelFilePathTests
    {
        private static readonly string Started = Path.Combine(Path.GetTempPath(), "started-here");
        private static readonly string Game = Path.Combine(Path.GetTempPath(), "the-game");

        private const string ARGUMENT = @"Levels\Prototypes\CatLanterns.json";

        private static string Resolve(string argument, params string[] files)
        {
            HashSet<string> disk = new(files, StringComparer.OrdinalIgnoreCase);
            return LevelFilePath.Resolve(argument, Started, Game, disk.Contains);
        }

        [Fact]
        public void A_relative_path_started_elsewhere_is_found_beside_the_game()
        {
            string beside = Path.Combine(Game, ARGUMENT);
            Assert.Equal(beside, Resolve(ARGUMENT, beside));
        }

        [Fact]
        public void A_file_in_the_folder_the_game_was_started_from_comes_first()
        {
            //As any program reads a relative path: the file here wins over a namesake beside the game
            Assert.Equal(ARGUMENT, Resolve(ARGUMENT, Path.Combine(Started, ARGUMENT), Path.Combine(Game, ARGUMENT)));
        }

        [Fact]
        public void A_full_path_is_itself_whatever_stands_where()
        {
            string full = Path.Combine(Path.GetTempPath(), "elsewhere", "Level.json");
            Assert.Equal(full, Resolve(full));
            Assert.Equal(full, Resolve(full, Path.Combine(Game, "Level.json")));
        }

        [Fact]
        public void A_file_found_nowhere_keeps_the_name_it_was_asked_by()
        {
            //So the session's "Failed to load" line names what was typed
            Assert.Equal(ARGUMENT, Resolve(ARGUMENT));
        }
    }
}
