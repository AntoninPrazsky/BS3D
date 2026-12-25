using System;
using System.Collections.Generic;
using System.Text;

namespace BS3D
{
    /// <summary>
    /// The launch words that change what is played (#1440): the deal, the gun, the physics, the rules, the clock or the
    /// level's content. A run under one is kept off the online boards and the online play counts
    /// (<see cref="Screens.LevelRun.KeptOffline"/>), by the owner's rule that two players on one board have played the
    /// same level (#1427).
    /// <para>
    /// <b>Every other launch word leaves the level as dealt</b>: it says what is drawn, logged or filmed, where files go or
    /// which page opens, or does only what a player's own setting or button does. The scripted inputs (<c>fire=</c>,
    /// <c>aim=</c> and the rest of <see cref="ScriptedPlay"/>) are another hand on the same gun and are not listed.
    /// </para>
    /// <para>
    /// A new word is put in one of the two groups in <c>PlayChangingWordsTests</c>, which fails for a word that is in
    /// neither, and one that changes play is added here or given a mark of its own in <c>LevelRun.MarkFromLaunch</c>.
    /// Three have marks of their own and are not listed here: <c>wind=</c>, <c>pressure=</c> and <c>shotsleft=</c>.
    /// </para>
    /// </summary>
    internal static class PlayChangingWords
    {
        /// <summary>
        /// Under this many frames a second a frame can take all of the physics' steps a frame
        /// (<c>PHYSICS_MAX_STEPS_PER_FRAME</c>) and have the rest of its time dropped, so the world runs slower than the
        /// play clock: what <c>fpscap=</c> below it asks for.
        /// </summary>
        internal const int WORLD_KEEPS_TIME_FPS = 40;

        //Each word with what makes this launch's saying of it one that changes play. A word whose value can be "as
        //shipped" by its own meaning (wildcard=0, an fpscap= that loses no time) is asked for that; any other value
        //word is a trial whatever it is given
        private static readonly (string Word, Func<LaunchOptions, bool> Changes)[] WORDS =
        [
            //The deal and the tools
            ("wildcard=", o => o.WildcardEvery > 0),
            ("powerups=", o => o.Powerups != null),
            //A capture pins a seed of its own, and is named by its own word below
            ("seed=", o => o.Seed != null && o.CaptureDirectory == null),
            //The shot
            ("shotspeed=", o => o.ShotSpeed != null),
            ("shotpush=", o => o.ShotPush != null),
            ("pushfeel=", o => o.PushFeel != null),
            //What happens to the cluster
            ("detonate=", o => o.DetonateSeconds is { Length: > 0 }),
            ("lineloss=", o => o.LineLoss > 0f),
            //The level's content: a file of the command line's under a set entry's name
            ("levelfile=", o => !string.IsNullOrWhiteSpace(o.LevelFile)),
            //A roof over the island (the big top's canvas, the cavern's vault) stops a shot; without it the shot flies on
            ("nocolliders", o => o.NoColliders),
            //The world's pace against the play clock. A capture steps game time whatever its frames take, with one solver
            //thread and its own cap of steps
            ("fpscap=", o => o.FpsCap > 0 && o.FpsCap < WORLD_KEEPS_TIME_FPS),
            ("capture=", o => o.CaptureDirectory != null),
        ];

        /// <summary>The words of <paramref name="launch"/> that change what is played, as the run log names them; null for none.</summary>
        internal static string SaidBy(LaunchOptions launch)
        {
            StringBuilder said = null;

            foreach ((string word, Func<LaunchOptions, bool> changes) in WORDS)
            {
                if (!changes(launch)) continue;

                if (said == null) said = new StringBuilder(word);
                else said.Append(", ").Append(word);
            }

            return said?.ToString();
        }
    }
}
