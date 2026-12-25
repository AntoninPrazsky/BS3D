using Prazsky.BS3D.GameStructure;
using System;
using System.Collections.Generic;

namespace BS3D.Screens
{
    /// <summary>
    /// The testing levers the command line hands the play session (#582), as one immutable value built once from
    /// <see cref="LaunchOptions"/> and given to <see cref="GameplayScreen"/> at construction.
    /// <para>
    /// Until #582 each was a property of its own on <see cref="BS3DGame"/> — <c>ForcedStreak</c>,
    /// <c>ForcedWildcardEvery</c>, <c>ForcedPowerups</c>, <c>ForceLaserWarning</c>, <c>StagedLineLossSeconds</c>,
    /// <c>TryTakeForcedDetonation</c>, <c>TutorialMode</c>, <c>BallStyleOverride</c>, <c>StartupLevelFile</c> —
    /// which the session read off the host wherever it happened to need one, so "what can a test change about
    /// play" was a question answered by grepping for <c>Game.</c>. Now it is this type's member list. Every one
    /// is a <b>standing</b> state of the run rather than an action — the actions are <see cref="StartupScript"/>'s
    /// — and none is ever set by a player: an ordinary launch gets <see cref="From"/> of an empty command line,
    /// every member at its "nobody said" value.
    /// </para>
    /// <para>
    /// The host keeps the one instance too, because two of the levers are also read outside the session: the
    /// front end's preview honours <see cref="BallStyleOverride"/>, and the startup script is told
    /// <see cref="StartupLevelFile"/>. One value read by all three is what stops them disagreeing.
    /// </para>
    /// </summary>
    /// <param name="ForcedStreak">The <c>streak=</c> argument (#180): the multiplier the HUD's streak readout
    /// shows, or null for the keeper's own. The capped state takes five consecutive scoring shots to reach, and
    /// this changes the display only, never the scoring, so the lever cannot alter the thing it is there to look
    /// at. It holds until the first shot that resolves without scoring, which breaks it as it would break a real streak
    /// (#845).</param>
    /// <param name="ForcedWildcardEvery">The <c>wildcard=</c> argument (#330): one in how many loaded balls is a
    /// wildcard, overriding every level entry's own <c>wildcardEvery</c>; 0 leaves each level's rule alone. The
    /// kind is built and no shipped level hands one out, and a wildcard cannot be authored into a map — it is a
    /// ball the gun loads — so this is the only door to it. Unlike <c>streak=</c> it <i>does</i> change play,
    /// which is the point.</param>
    /// <param name="ForcedPowerups">The <c>powerups=</c> argument (#392): each level's starting power-up charges
    /// as <c>"kind:count"</c> pairs separated by commas (<c>powerups=prism:1</c>), or null for the campaign's own
    /// grant. Kept as the raw string: only the session knows the <c>PowerupKind</c> enum it
    /// names, and parses it leniently per level.</param>
    /// <param name="ForceLaserWarning">The <c>lasers</c> argument: pins the floor alarm's laser net on. Reaching it
    /// honestly means playing a level to within three ceiling steps of losing it, which can no more be scripted
    /// than clearing one can.</param>
    /// <param name="StagedLineLossSeconds">The <c>lineloss=</c> argument (#434): seconds into a level at which the
    /// line's loss is staged, or 0 for never. A real one takes a descending ceiling and a couple of dozen shots,
    /// and the Game takes no synthetic input, so without this the moment is unphotographable.</param>
    /// <param name="WindScale">The <c>wind=</c> argument (#95, #1427): hangs every level in the air of <c>SceneWind</c>'s table
    /// times this, on any tier, or null for the game as it is played, which has no wind on the cluster. 0 is still air too. It
    /// changes play, so such an attempt sends nothing online (<see cref="LevelRun.TestingWind"/>).</param>
    /// <param name="NoSceneColliders">The <c>nocolliders</c> argument (#1343): the level's world gets no collider for its
    /// scene, and a ball that leaves the island falls through the scenery as it did before there were any.</param>
    /// <param name="DetonateSeconds">The <c>detonate=</c> argument (#389): wall-clock seconds — <c>shot=</c>'s
    /// clock, so the two can be written against each other — at which the session sets off one of the level's
    /// bombs, in order; empty for none. A blast needs a shot landed beside a bomb, which no script can aim. It
    /// changes play, because the bomb really goes. How far through the schedule a run has got is the session's
    /// own state, not this value's.</param>
    /// <param name="TutorialMode">The <c>tutorial</c> argument (#189): offer every tutorial card as if none had
    /// been taught and record none — with the real detection, or as a reel on a clock (<c>tutorial=demo</c>).
    /// The cards are gated on the save, and a run that taught them for real would write to the owner's
    /// save.</param>
    /// <param name="BallStyleOverride">The <c>balls=</c> argument (#258): what every ball is drawn as whatever its
    /// level says, or null for each map in its own material. A testing lever and not a setting: the style is a
    /// property of the map, and a player who could override it globally would be overriding its author.</param>
    /// <param name="StartupLevelFile">The <c>levelfile=</c> argument (#332): a level file to play <b>instead of
    /// the set's</b>, pinned for the whole run, or null. The set is the campaign, and a level built to try a
    /// mechanic out is not part of it. It replaces the path for <b>every</b> entry, so a run cannot wander off
    /// the file it was pinned to by finishing one — which is why the session asks it per level. A relative path is
    /// read against the folder the game was started from and then against the game's own (<see cref="LevelFilePath"/>).</param>
    /// <param name="Seed">The <c>seed=</c> argument (#582): the seed every level's session generator is built
    /// from — the magazine's deal, the transmute's replacements, the drop cinematic's and the chapter intro's
    /// rolls — or null to roll a fresh one per level, which is what a player gets. Either way the session prints
    /// it as <c>[session] seed N</c>, so a playtest report names the seed that replays its deal.</param>
    /// <param name="LogShots">The <c>logshots</c> argument (#257): print every shot's landing cell (or its miss) beside
    /// the cell the landing ghost promised when it was fired. One line a shot, so only on request.</param>
    /// <param name="PadPrompts">The <c>pad</c> argument: the session draws the pad's prompts for the whole run, whatever
    /// is touched (<see cref="Tutorial.PinDevice"/>).</param>
    /// <param name="TouchPrompts">The <c>touch</c> argument: the session draws a finger's prompts and the touch controls for
    /// the whole run, as on a phone, whatever is touched (<see cref="Tutorial.PinDevice"/>); <c>pad</c> outranks it.</param>
    /// <param name="LogTilt">The <c>logtilt</c> argument (#720): print the overview's tilt with the aim, the camera's
    /// pitch and where the muzzle and the beam's end sit in the frame, once a frame. Only on request.</param>
    /// <param name="CutShotSeconds">The <c>cutshot=</c> argument (#767): seconds after a cutter strikes, or a rainbow ball
    /// lands (#1273), at which the frame is
    /// saved, in order; empty or null for none. A strike cannot be photographed on <c>shot=</c>'s clock: its flight is
    /// a few frames long and every capture's own hitch moves the next frame.</param>
    /// <param name="RevealShotSeconds">The <c>revealshot=</c> argument (#933): seconds of the floor net's opening reveal at which the
    /// frame is saved, in order, the reveal's clock held at each for a frame (<c>NetReveal.Pin</c>); empty or null for none. The
    /// reveal is two seconds and every capture's own hitch moves the next frame, so the wall clock's <c>shot=</c> cannot frame it.</param>
    /// <param name="IntroShotSeconds">The <c>introshot=</c> argument (#1109): seconds of a chapter intro's own clock at which the
    /// frame is saved, in order, the clock held at each for a frame (<c>ChapterIntro.Pin</c>); empty or null for none. A level's
    /// load and every capture's own hitch move the wall clock's <c>shot=</c> off the flight.</param>
    /// <param name="ShotSpeed">The <c>shotspeed=</c> argument (#1007): the speed every shot leaves at and every preview is solved
    /// for, or null for the shipped <c>SHOOT_SPEED</c>.</param>
    /// <param name="ShotPush">The <c>shotpush=</c> argument (#1192): what multiplies the push a shot gives the balls it strikes
    /// (<c>BallContactEventHandler.PushScale</c>), 0 for none, or null for the shipped push.</param>
    /// <param name="Arrival">The <c>arrival=</c> argument (#1007): what multiplies a shot's drawn arrival, its squash and the
    /// give round its cell (<c>BallContactEventHandler.ArrivalScale</c>), 0 for the glide alone, or null for the shipped one.</param>
    /// <param name="PushFeel">The <c>pushfeel=</c> argument (#1248): which <c>ShotPush.Feel</c> a hit reads with, 1 to 3, or null
    /// for the shipped one.</param>
    /// <param name="ShotsLeft">The <c>shotsleft=</c> argument (#1292): how many balls a level with a bigger budget is started with,
    /// the rest counted as fired, or null for the whole budget. The budget itself stays, so what an unused ball is worth does too.</param>
    /// <param name="Pressure">The <c>pressure=</c> argument (#1389): the budget and the glass's step the <c>levelfile=</c> level is
    /// played under (a step of 0 for a glass at rest), or null for those of the set entry it stands in for.</param>
    /// <param name="NoBarrelGlance">The <c>barrelglance=off</c> argument (#1292): the warning at the last three shots leaves the
    /// camera with the player.</param>
    /// <param name="PlayChangedBy">The launch words that change what is played and have no mark of their own, as the run log
    /// names them (<see cref="PlayChangingWords"/>, #1440), or null for none: such a run is kept off the online boards.</param>
    internal sealed record SessionTestOptions(
        int? ForcedStreak,
        int ForcedWildcardEvery,
        string ForcedPowerups,
        bool ForceLaserWarning,
        float StagedLineLossSeconds,
        IReadOnlyList<float> DetonateSeconds,
        float? WindScale,
        Tutorial.Mode TutorialMode,
        BallStyle? BallStyleOverride,
        string StartupLevelFile,
        int? Seed,
        bool LogShots = false,
        bool PadPrompts = false,
        bool TouchPrompts = false,
        bool LogTilt = false,
        IReadOnlyList<float> CutShotSeconds = null,
        IReadOnlyList<float> RevealShotSeconds = null,
        IReadOnlyList<float> IntroShotSeconds = null,
        float? ShotSpeed = null,
        float? ShotPush = null,
        float? Arrival = null,
        int? PushFeel = null,
        int? ShotsLeft = null,
        (int Shots, int CeilingStep)? Pressure = null,
        bool NoBarrelGlance = false,
        bool NoSceneColliders = false,
        string PlayChangedBy = null)
    {
        /// <summary>
        /// Reads the levers out of what the command line said. The one place their interpretation lives: any
        /// spelling of <c>tutorial=</c> but <c>demo</c> is the plain force (a mistyped reel still shows the cards,
        /// and says so by waiting for the player rather than running on), and a blank <c>levelfile=</c> is none.
        /// </summary>
        internal static SessionTestOptions From(LaunchOptions launch) => new(
            ForcedStreak: launch.Streak,
            ForcedWildcardEvery: launch.WildcardEvery,
            ForcedPowerups: launch.Powerups,
            ForceLaserWarning: launch.Lasers,
            StagedLineLossSeconds: launch.LineLoss,
            DetonateSeconds: launch.DetonateSeconds ?? Array.Empty<float>(),
            WindScale: launch.WindScale,
            TutorialMode: launch.Tutorial == null ? Tutorial.Mode.Normal
                : string.Equals(launch.Tutorial, "demo", StringComparison.OrdinalIgnoreCase) ? Tutorial.Mode.Demo
                : Tutorial.Mode.Force,
            BallStyleOverride: launch.BallStyle,
            StartupLevelFile: string.IsNullOrWhiteSpace(launch.LevelFile) ? null : LevelFilePath.Resolve(launch.LevelFile),
            Seed: launch.Seed,
            LogShots: launch.LogShots,
            PadPrompts: launch.PadPrompts,
            TouchPrompts: launch.TouchPrompts,
            LogTilt: launch.LogTilt,
            CutShotSeconds: launch.CutShotSeconds ?? Array.Empty<float>(),
            RevealShotSeconds: launch.RevealShotSeconds ?? Array.Empty<float>(),
            IntroShotSeconds: launch.IntroShotSeconds ?? Array.Empty<float>(),
            ShotSpeed: launch.ShotSpeed,
            ShotPush: launch.ShotPush,
            Arrival: launch.Arrival,
            PushFeel: launch.PushFeel,
            ShotsLeft: launch.ShotsLeft,
            Pressure: launch.Pressure,
            NoBarrelGlance: launch.NoBarrelGlance,
            NoSceneColliders: launch.NoColliders,
            PlayChangedBy: PlayChangingWords.SaidBy(launch));
    }
}
