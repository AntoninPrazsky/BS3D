using System.Globalization;

namespace BS3D.Screens
{
    /// <summary>
    /// What the game says about the Extras' <b>unfinished chapters</b> (#1387), strings only and held to the copy rules as
    /// the picker's are (<see cref="PickerCopy"/>, <c>ExtrasCopyTests</c>).
    /// <para>
    /// The owner's ruling of 2026-12-19: the chapters of the scenes v1.0 does not use move to Extras, with an explanation
    /// that they are working versions in development, that their quality may be lower and that they are not part of the
    /// game; they never count towards the boards and nothing is sent after they are cleared. <see cref="LEAD"/> is that
    /// sentence, and it stands on the page the levels are chosen from, not on a Help page: a player who has read nothing
    /// must know what these are before one is started (the project's rule for a player-facing feature).
    /// </para>
    /// <para>
    /// <b>One word for them everywhere: unfinished.</b> The entry, the chapter's readout, a level's caption, the result's
    /// line and the title bar all say it, so a level met in any of those places is known for what it is.
    /// </para>
    /// </summary>
    internal static class ExtrasCopy
    {
        /// <summary>The entry on the Extras page.</summary>
        internal const string ENTRY = "Unfinished Chapters";

        /// <summary>
        /// What they are: the first line of the explanation. <b>Each of the two lines must fit the picker's grid at its
        /// narrowest</b>, 1227 design units on a monitor of 2.54:1 or wider (<c>LevelSelectPage.GridWidth</c> at the fit's
        /// floor; 1296 on a 3840x1600 one): a line wider than the grid wraps and leaves its last word alone on a line of its
        /// own, and the two lines become four. In the picker's face (Inter at <c>MENU_FONT_SMALL</c>) these two measure 1098
        /// and 1181 units, and the pair first written (60 and 58 characters) measured 1350 and 1331.
        /// <c>ExtrasCopyTests</c> holds each to <see cref="LEAD_LINE_MOST"/> characters.
        /// </summary>
        internal const string LEAD_WHAT = "Work in progress: rougher, not part of the game.";

        /// <summary>What follows from it for the player: the second line.</summary>
        internal const string LEAD_COUNTS = "Nothing here counts: no leaderboards, nothing sent.";

        /// <summary>The most characters a line of the explanation may have and still fit the narrowest grid (<see cref="LEAD_WHAT"/>).</summary>
        internal const int LEAD_LINE_MOST = 52;

        /// <summary>The explanation over the tiles, in its two lines.</summary>
        internal const string LEAD = LEAD_WHAT + "\n" + LEAD_COUNTS;

        /// <summary>
        /// The chapter's readout under its name, where the campaign's says "Chapter 2 of 7" and its stars: which unfinished
        /// chapter it is and how much of it is cleared. No stars: a star earned here is shown on its level and counted nowhere.
        /// </summary>
        internal static string ChapterLine(int chapter, int chapters, int cleared, int length) =>
            $"Unfinished chapter {N(chapter)} of {N(chapters)}" + PickerCopy.SEPARATOR + $"{N(cleared)} of {N(length)} cleared";

        /// <summary>Which level it is, where a campaign level says "Level 12": the side panel's caption, the pause's card and the result's line.</summary>
        internal static string LevelCaption(int number) => $"Unfinished level {N(number)}";

        /// <summary>What stands before the level's number in the window's title bar.</summary>
        internal const string TITLE_BAR_TAG = "Unfinished ";

        private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
    }
}
