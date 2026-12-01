using System;
using System.IO;

namespace BS3D.Screens
{
    /// <summary>
    /// Where a <c>levelfile=</c> argument points (#332, #1278). A full path is itself. A relative one is read against the
    /// folder the game was started from, as any program reads one, <b>and, when nothing is there, against the game's own
    /// folder</b>, where its levels are: <c>levelfile=Levels\Prototypes\CatLanterns.json</c> names the same file from a
    /// shortcut, a script in another folder and a terminal standing beside the exe.
    /// <para>
    /// ⚠ The trap this closes: a level file that is not found does not stop the run. The session logs
    /// <c>[levels] Failed to load</c> and plays its fallback map, a small pyramid in whatever scene was up, under the set
    /// entry's name and budget. The owner was handed a launcher with a relative path, started it from its own folder and
    /// met "some random pyramid level on the Meadow" where a prototype should have been.
    /// </para>
    /// Pure, the folders and the file test handed in, so the tests hold it without a disk.
    /// </summary>
    internal static class LevelFilePath
    {
        /// <summary>The path to load for <paramref name="argument"/>; the argument itself when no file is found for it, so the failure names what was asked.</summary>
        /// <param name="argument">The <c>levelfile=</c> value, not blank.</param>
        /// <param name="workingDirectory">The folder the game was started from.</param>
        /// <param name="gameDirectory">The game's own folder (<c>AppContext.BaseDirectory</c>).</param>
        /// <param name="exists">Whether a file stands at a path.</param>
        public static string Resolve(string argument, string workingDirectory, string gameDirectory, Func<string, bool> exists)
        {
            if (Path.IsPathRooted(argument)) return argument;
            if (exists(Path.Combine(workingDirectory, argument))) return argument;

            string besideTheGame = Path.Combine(gameDirectory, argument);
            return exists(besideTheGame) ? besideTheGame : argument;
        }

        /// <summary><see cref="Resolve(string, string, string, Func{string, bool})"/> on this process's folders and disk.</summary>
        public static string Resolve(string argument) =>
            Resolve(argument, Directory.GetCurrentDirectory(), AppContext.BaseDirectory, File.Exists);
    }
}
