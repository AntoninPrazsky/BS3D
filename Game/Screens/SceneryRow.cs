namespace BS3D.Screens
{
    /// <summary>
    /// <b>The Settings page's Scenery row</b> (#808), a dev build's (#1441): which builds have it, and what a stored answer means in
    /// each. Held apart from the page and the host so that a test can stand in a release, as <see cref="DebugKindRow"/> is.
    /// <para>
    /// <b>No player turns the scenery off</b> (the owner, 2026-12-25): the row began as a debugging aid, and a player whose machine
    /// is too slow lowers Quality, which changes what is drawn and never what is played. The scenery off changes play: no roof
    /// stands over the island in the Big Top and the Cavern, so a ball shot up there never comes back down into the arena.
    /// </para>
    /// <para>
    /// <b>The build's own word decides</b>, a release tag or none (<c>BuildVersion.Release</c>), exactly as for the Unlock all row
    /// (#854) and the debug row (#876), and not the Debug/Release configuration: the owner plays Release-configuration builds of
    /// main, and those keep the row.
    /// </para>
    /// </summary>
    internal static class SceneryRow
    {
        /// <summary>Whether a build has the row at all: only one that carries no release tag.</summary>
        internal static bool Available(string release) => release is null;

        /// <summary>
        /// Whether the scenery is drawn, by the stored answer (<c>GameSettings.Scenery</c>, false for off). <b>A release draws it
        /// whatever is stored</b>: releases up to v0.7.0 offered the row, and a player who turned the scenery off in one has no row
        /// left to turn it on with.
        /// </summary>
        internal static bool Shown(string release, bool? stored) => !Available(release) || stored != false;
    }
}
