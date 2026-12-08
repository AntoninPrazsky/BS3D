using System;
using System.Diagnostics;

namespace BS3D
{
    /// <summary>
    /// What the quality ladder is on a phone (#1060), from what #1061 measured on the vivo X300 Ultra through the desktop
    /// path ("The phone" in <c>docs/game-shell/quality-measurements.md</c>). Everywhere else each answer is the desktop's.
    /// <list type="bullet">
    /// <item>Only <see cref="QualityLevel.Low"/> at 1080 rows held 60 FPS in the city and the meadow; at native even Low
    /// was 47-48. So the 3D is drawn at 1080 rows until the player picks another step on the Resolution row.</item>
    /// <item>High's supersampling (four times the pixels) read 10-17 FPS, so a phone never supersamples, and Ultra,
    /// which only adds a doubled shadow map to that, is not on the row.</item>
    /// <item>A first run starts at Medium and Auto quality measures it, as the desktop's starts at High: the X300 Ultra's
    /// 47-52 FPS there is under its floor, so it steps to Low; a stronger phone keeps Medium, and a weaker one goes on
    /// from Low to Potato, from the next start. A weak phone is never left on High, which only the row reaches.</item>
    /// <item>Auto quality holds <see cref="TARGET_FPS"/> whatever the display refreshes at (#1070): a 120 Hz display
    /// raises the frame rate where a frame has the time, and never costs a tier or rows.</item>
    /// <item>Auto quality judges nothing inside the phone's launch boost (<see cref="LAUNCH_BOOST_SECONDS"/>, #1336): a
    /// window closed there held 60 at Medium and settled the probe, and the level then ran at 50.</item>
    /// </list>
    /// </summary>
    internal static class PhoneTiers
    {
        /// <summary>Whether this is a phone: the Android build.</summary>
        internal static bool Phone => OperatingSystem.IsAndroid();

        /// <summary>The tier a run with nothing chosen starts at, and Auto quality's ceiling.</summary>
        internal static QualityLevel StartingTier => Phone ? QualityLevel.Medium : QualityLevel.High;

        /// <summary>The 3D's height when nothing chose one, 0 for the display's own.</summary>
        internal const int PHONE_RENDER_HEIGHT = 1080;

        internal static int DefaultRenderHeight => Phone ? PHONE_RENDER_HEIGHT : 0;

        /// <summary>The largest supersample factor a tier or <c>ssaa=</c> may set.</summary>
        internal static int MaxSupersample => Phone ? 1 : 4;

        /// <summary>Whether the Quality row offers Ultra.</summary>
        internal static bool OffersUltra => !Phone;

        /// <summary>
        /// The frame rate a phone's Auto quality holds (the owner's target for a phone's look, #1056). Off the display's
        /// 120 Hz the floors would be 108 and 114 FPS, which no tier of the desktop's renderer holds on the X300 Ultra:
        /// the probe would step a phone that draws Medium at 60 down to Low and ask for Potato.
        /// </summary>
        internal const int TARGET_FPS = 60;

        /// <summary>The refresh Auto quality's floors come off: the display's, and on a phone at most <see cref="TARGET_FPS"/>.</summary>
        internal static float FloorRefresh(float refreshHz) => FloorRefresh(refreshHz, Phone);

        /// <inheritdoc cref="FloorRefresh(float)"/>
        internal static float FloorRefresh(float refreshHz, bool phone) => phone ? Math.Min(refreshHz, TARGET_FPS) : refreshHz;

        /// <summary>
        /// How long after the run starts a phone's frame is not yet the frame it will keep (#1336): Android holds the clocks
        /// up for the first seconds of a new process. On the X300 Ultra the step came 10-11 s after the run's first log line
        /// in four runs of three scenes, cool and hot alike (Belfry at Medium: 60 FPS, then 50; hot, 60 then 34), so Auto
        /// quality judges nothing before this, a margin past it. Counted from <see cref="MarkLaunch"/>.
        /// </summary>
        internal const float LAUNCH_BOOST_SECONDS = 13f;

        //When the run started, on the Stopwatch's clock; 0 until MarkLaunch, which reads as long ago
        private static long s_launchTimestamp;

        /// <summary>Marks the run's start for <see cref="InLaunchBoost()"/>: the first thing <c>Program.Start</c> does.</summary>
        internal static void MarkLaunch() => s_launchTimestamp = Stopwatch.GetTimestamp();

        /// <summary>Whether this build's frame is still inside a phone's launch boost (<see cref="LAUNCH_BOOST_SECONDS"/>).</summary>
        internal static bool InLaunchBoost() => InLaunchBoost(Stopwatch.GetElapsedTime(s_launchTimestamp).TotalSeconds, Phone);

        /// <inheritdoc cref="InLaunchBoost()"/>
        internal static bool InLaunchBoost(double secondsSinceLaunch, bool phone) => phone && secondsSinceLaunch < LAUNCH_BOOST_SECONDS;

        /// <summary>The slowest refresh that counts as a high one: a display offering it and running at 60 is being held.</summary>
        internal const int HIGH_REFRESH_HZ = 90;

        /// <summary>
        /// What the FPS limit row reads (#124, #1070). A monitor's cap is "Monitor", never a number, which would go stale
        /// the moment the window lands on another one. A phone has one display and names its rate, because the rate is
        /// what its player can change: a phone holds an app at 60 Hz until the player allows it a high refresh rate in the
        /// phone's own settings (measured on the vivo X300 Ultra: nothing the app declares or asks for lifts it), and the
        /// row is the one place in the game that says where the 60 comes from.
        /// </summary>
        /// <param name="uncapped">The player's own choice of no limit; nothing on a phone, which presents with vsync.</param>
        /// <param name="phone">Whether this is a phone (<see cref="Phone"/>).</param>
        /// <param name="refreshHz">The display's refresh now, 0 when it does not say.</param>
        /// <param name="fastestHz">The fastest refresh among the display's modes, 0 when it does not say.</param>
        /// <param name="sixtyHz">A phone's own choice of its 60 Hz mode (#1074): the row's second state there, read as the
        /// choice even in the second before the display follows it, and never as the phone's hold.</param>
        internal static string FpsLimitLabel(bool uncapped, bool phone, int refreshHz, int fastestHz, bool sixtyHz = false)
        {
            if (phone && sixtyHz) return $"{TARGET_FPS} Hz";
            if (uncapped && !phone) return "Unlimited";
            if (!phone || refreshHz <= 0) return "Monitor";

            return HeldByPhone(phone, refreshHz, fastestHz) ? $"{refreshHz} Hz (phone setting)" : $"{refreshHz} Hz";
        }

        /// <summary>
        /// Whether the phone itself holds the game under what its display offers (#1070): a refresh at or under
        /// <see cref="TARGET_FPS"/> on a display with a mode of <see cref="HIGH_REFRESH_HZ"/> or more.
        /// </summary>
        internal static bool HeldByPhone(bool phone, int refreshHz, int fastestHz) =>
            phone && refreshHz > 0 && refreshHz <= TARGET_FPS && fastestHz >= HIGH_REFRESH_HZ;
    }
}
