using Prazsky.BS3D.Levels;
using System;
using System.Globalization;
using System.IO;

namespace BS3D
{
    /// <summary>
    /// Which entry of a set a <c>level=</c> or <c>preview=</c> argument names: a <b>1-based place in the whole set</b>
    /// (the campaign's levels as the title bar numbers them and the picker lists them; an Extras level by its place
    /// behind them, where the game shows it numbered within the Extras, #1387), or a <b>name</b>, the entry's own or
    /// its file's, matched case-insensitively.
    /// One reading for the launch's check, which refuses a launch that names no level (#1280), and for the game, which
    /// starts the level named.
    /// </summary>
    internal static class StartupLevel
    {
        /// <summary>The entry's index, or −1 when <paramref name="level"/> names none.</summary>
        internal static int Find(LevelSet set, string level)
        {
            if (set == null || string.IsNullOrWhiteSpace(level)) return -1;

            int count = set.Count;

            //A number is a place and nothing else: "7" is the seventh level, never a level named 7
            if (int.TryParse(level, NumberStyles.Integer, CultureInfo.InvariantCulture, out int place))
                return place >= 1 && place <= count ? place - 1 : -1;

            for (int i = 0; i < count; i++)
                if (string.Equals(set.DisplayName(i), level, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetFileNameWithoutExtension(set.Levels[i].File), level, StringComparison.OrdinalIgnoreCase))
                    return i;

            return -1;
        }
    }
}
