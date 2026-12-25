using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BS3D
{
    /// <summary>
    /// Everything the command line said to this run (#583), parsed once in <c>Program.Main</c> and handed to
    /// <see cref="BS3DGame"/> as one object.
    /// <para>
    /// Until #583 the list existed three times: <c>Program</c> declared a local per argument and filled it from a
    /// long <c>else if</c> chain, passed forty-four of them to the game's constructor by name, and the
    /// constructor copied them into its <c>_startup*</c> fields, so a new lever cost an edit in four places. Now
    /// an argument is one property here and one row of <see cref="Rows"/>, and the row carries the argument's
    /// spelling, its kind and the note on why it exists.
    /// </para>
    /// <para>
    /// The values are what was <i>said</i>, nothing more. What an argument implies about another (<c>level=</c>
    /// implies <c>play</c>, <c>lost</c> implies <c>result</c>, <c>shot=</c> implies <c>nofocuspause</c>) and how an
    /// argument ranks against the settings file are the game's decisions: the one-shot actions' implications in
    /// <see cref="StartupScript"/>'s constructor, the rest in <see cref="BS3DGame"/>'s.
    /// </para>
    /// </summary>
    internal sealed class LaunchOptions
    {
        //AN ARGUMENT NOTHING TOOK REFUSES THE LAUNCH (#1280, the owner's ruling of 2026-12-01: the arguments are ours
        //alone and are entered exactly). Most rows test their value as well as their name, so a typo ("quality=ultr",
        //"fpscap=abc", "levle=3") matches none of them. Until #574 the run went on as though it had never been asked
        //(the width/height case of #137), and from #574 to #1280 it said so on an [args] Ignored line and went on all
        //the same, which nobody at the screen ever saw. Each is kept here with what is wrong with it, and
        //Program.Start refuses the launch over them (LaunchRefusal).
        private readonly List<LaunchFault> _faults = new();

        /// <summary>The arguments of this launch that nothing took, each with what is wrong with it (#1280).</summary>
        internal IReadOnlyList<LaunchFault> Faults => _faults;

        /// <summary><c>checkargs</c>: the arguments are read and checked and nothing is started (#1280).</summary>
        internal bool CheckArguments { get; private set; }

        #region The values

        //Null means "nobody said", which is what lets the settings file answer instead (#354). A plain
        //false could not say the difference between "the player asked for a window" and "no argument was
        //given", so a stored fullscreen would have been silently ignored on every launch.
        //
        //Both sides are wired since #455: the stored default became fullscreen, so a run on a machine with
        //no settings file — a fresh checkout, a downloaded release, a scripted capture on either — had no
        //way left to ask for a window at all. "windowed" is that way, and it is the false this has always
        //been able to carry.
        internal bool? Fullscreen { get; private set; }
        internal bool? UncappedFps { get; private set; }

        //"tenbit" / "tenbit=off" (#859): the 10-bit back buffer asked for or refused for this run, whatever the panel
        //reports and whatever the settings say. A run's instruction like "windowed", never written back: "tenbit"
        //on an 8-bit panel is how the writer's decode of the 10-bit back buffer is checked where no such panel is.
        internal bool? TenBit { get; private set; }

        //Testing only: "ramp" (#859) draws a grey ramp, 0 to 1 across the width, over the lower third of every frame, straight
        //into the back buffer - 256 steps on an 8-bit one, 1024 on a 10-bit one where the panel and DWM show them. The one
        //way to see with the eye whether a 10-bit back buffer reaches the glass; a screenshot cannot show it (PNG is 8-bit).
        internal bool Ramp { get; private set; }

        //Testing only (#1333): the keyboard's calibration board, every ball colour in turn as play shows it, named on the screen
        internal bool KeyTest { get; private set; }

        //Testing only: "fpscap=N" is "nocap" with a ceiling — it presents immediately, so nothing
        //quantizes the reading, and idles out the rest of each frame's period, so a cheap frame does not
        //leave the card flat out. The Testbed has had it since #250; the Game needed it for #270, where a
        //vsync-capped level could only ever say "dearer than one refresh". Zero means no cap.
        internal int FpsCap { get; private set; }
        internal int? SceneSeed { get; private set; }

        //Testing only: the seed every level's session generator is built from (#582) - the magazine's deal and the
        //cinematics' rolls. Null means the argument was absent: each level rolls its own and prints it. See
        //SessionTestOptions.Seed.
        internal int? Seed { get; private set; }
        internal bool Tour { get; private set; }
        internal int WindowWidth { get; private set; }
        internal int WindowHeight { get; private set; }
        internal float LineLoss { get; private set; }

        //"linelosshold=<seconds>" (#1178): how long the line loss's slowed beat holds at its slowest before it eases back and the
        //result page comes up, in place of its own 2.3 s (#1330) - for a filming run that wants the net's cut a little longer than
        //the page allows. 0: its own
        internal float LineLossHold { get; private set; }

        //Testing only (#95, #1427): the wind on the hanging cluster, which no player's run has, at this multiple of
        //SceneWind's table. Null, the word absent, is the game as it is played: no wind. 0 says the same aloud, for a script
        //that wants still air whatever a later build does.
        internal float? WindScale { get; private set; }

        //Testing only (#1343): the scene gets no collider, so a ball that leaves the island falls through the scenery to
        //the kill plane as every ball did. The other half of a capture or a measurement of what the colliders changed.
        internal bool NoColliders { get; private set; }

        //Zero when "exposure=" is absent: the game then takes the settings file's, and then its own default
        internal float Exposure { get; private set; }

        //"inches=<f>": the screen's physical height the interface is sized for, 0 to ask the display (#1073)
        internal float ScreenInches { get; private set; }
        internal int MotionView { get; private set; }

        //Left null when absent, so the game keeps doing what it normally does: a random one of the fifteen
        //scenes, and whatever dome that scene wants. Pinning both is what makes a frame-cost measurement
        //repeatable (see BS3DGame.LogFrameRate) — without it every run measures a different backdrop.
        internal SceneKind? Scene { get; private set; }
        internal byte? SkyDome { get; private set; }

        //Write one frame-rate line a second to stdout
        internal bool LogFrameRate { get; private set; }

        //Null means "nobody said", so the adaptive path is free to measure this machine and step the tier
        //down (BS3DGame.TuneQualityToFrameRate), starting at High — the look the game is authored at. Naming one
        //settles it, exactly as naming ssaa= does.
        internal QualityLevel? Quality { get; private set; }

        //"potato" (#808): this run is the Raspberry Pi's renderer - the Potato path, held as GamePi is held - in the
        //Windows build, so the Pi's picture can be looked at on a desktop. A different renderer and not a tier of the
        //cycle, which is why it is not "quality=potato" (that is the tier's preset row on the desktop path, and stays).
        internal bool Potato { get; private set; }

        //"warp" (#1252): the device made on WARP, Microsoft's software rasteriser, instead of the graphics card - a second
        //Direct3D 11 implementation to run the game on without another vendor's GPU on the desk. A frame takes the CPU's
        //time, so a run is slow. Direct3D's alone: the OpenGL builds ignore it.
        internal bool Warp { get; private set; }

        //"d3ddebug" (#1252): the device made with the D3D11 debug layer, which validates every call the game makes and
        //reports what it finds through OutputDebugString (Tools/d3d-debug-capture.ps1 collects it). Needs Windows' optional
        //Graphics Tools; without them the run says so and makes a plain device. Direct3D's alone.
        internal bool D3DDebug { get; private set; }

        //"nancheck", "nancheck=<frames>" or "nancheck=plant" (#1252): the HDR scene read back every few frames and its pixels that
        //are not a number counted (NonFiniteCheck), so a division by zero in a shader is a line in the log and not a black speck.
        //Null without it. The Potato path has no HDR scene and ignores it
        internal string NanCheck { get; private set; }

        //"desktop" (#1059): this run draws through the desktop's renderer even where a Potato chosen on the Quality row is
        //stored (#808). What the Windows and Android builds draw anyway since #1060; the Pi stays held.
        internal bool Desktop { get; private set; }

        //"gpumissing=<what>[,<what>]" (#1064, testing only): the Android build's GPU probe takes these extensions, or a
        //GLES version (which then reads as 3.0), as missing, so the fall to Potato on a phone without float render targets
        //can be seen firing on one that has them: gpumissing=3.2,EXT_color_buffer_float on a GLES 3.2 phone.
        internal string GpuMissing { get; private set; }

        //Left null when "ssaa=" is absent, which is how the game tells "the player wants two" from "nobody
        //said" — only the latter may be lowered for a machine that cannot afford the default. An explicit
        //ssaa= is never overridden.
        internal int? SupersampleFactor { get; private set; }

        //"render=<height>" (#801): the height the 3D is drawn at, the menus and the HUD staying the display's - 0 is
        //native. Null when absent, so the player's stored choice (and the build's default) answer instead.
        internal int? RenderHeight { get; private set; }

        //"rims=<pixels>" (#804, the Potato path): every ball's outline finished with a blended ring of that width, its
        //anti-aliasing - 1 is the exact coverage of a pixel by an edge, more is softer, 0 is none. Null when absent,
        //which leaves the build's default. See PotatoModel.fx's PotatoBallRim.
        internal float? Rims { get; private set; }

        //"fins=<pixels>" (#804, the Potato path): the outline of everything that is not a ball - the island, the drain, the
        //ceiling, the gun - finished with fins that wide, the companion of the balls' rims. Null when absent.
        internal float? Fins { get; private set; }

        //Testing only, "finsall" (#804): every fin of a mesh handed to the GPU for its vertex shader to collapse, as the
        //first cut did, instead of the few the CPU chose for this eye - so the Pi can measure the one against the other.
        internal bool FinsAll { get; private set; }

        //Testing only, "finsless=<concave,wheels,offset>" (#804): the fins without one or more of their later parts - the
        //concave creases, the wheels', the depth bias - so the Pi can price each apart. Null when absent.
        internal string FinsLess { get; private set; }

        //"upscale=<bilinear|soft>" (#804, the Potato path below native): how the 3D is scaled up onto the back buffer - one
        //bilinear tap, or the cubic B-spline in four, which shows nothing of the source's pixel grid. Null when absent.
        internal string Upscale { get; private set; }

        //Testing only, "ballflat" (#804): the Potato balls as their flat colour, unlit - the floor under any cheaper ball
        //shader, for the Pi to measure before one is written.
        internal bool BallFlat { get; private set; }

        //Testing only: start the victory display on the front end, which is otherwise reachable only by
        //clearing a level — and clearing one cannot be scripted, so this is how the fireworks get
        //screenshotted and measured at all.
        internal bool Celebrate { get; private set; }

        //Testing only: pin the floor alarm's laser net on (SessionTestOptions.ForceLaserWarning). Reaching it honestly
        //means playing a level to within three ceiling steps of losing it, which can no more be scripted than
        //clearing one can.
        internal bool Lasers { get; private set; }

        //Testing only (#257): log every shot's resolution beside the cell its ghost promised when it was fired
        internal bool LogShots { get; private set; }

        //Testing only (#720): log the overview's tilt with the aim, the camera's pitch and where the muzzle and the beam's
        //end sit in the frame, once a frame
        internal bool LogTilt { get; private set; }

        //Testing only (#1198): log the camera's pose once a frame, whichever screen wrote it: the play lens, a takeover, or the
        //result page's release onto the menu's orbit
        internal bool LogLens { get; private set; }

        //Trying a slower shot (#1007): the speed a shot leaves the barrel at, in units a second, for the gun and the aim's
        //preview alike, or null for the shipped one (GameplayScreen.SHOOT_SPEED)
        internal float? ShotSpeed { get; private set; }

        //Pinning how old the gun's metal looks (#1253): 0 almost new to 1 heavily worn, or null for the campaign's own age
        //(BS3DGame.UpdateWearAge). For captures of the easter egg; it changes nothing else
        internal float? WearAge { get; private set; }

        //Trying the push a shot gives the cluster (#1192): what multiplies it, 0 for none, or null for the shipped one
        //(ShotPush.MOMENTUM_SHARE of the shot's momentum)
        internal float? ShotPush { get; private set; }

        //Trying how hard a hit reads (#1248): 1 the shipped push, 2 stronger, 3 strongest (ShotPush.Feel.ByNumber), or null
        //for the shipped one
        internal int? PushFeel { get; private set; }

        //Trying a shot's arrival (#1007): what multiplies its squash, rebound and the give of the balls round its cell, 0 for
        //the glide alone, or null for the shipped one (BallArrival)
        internal float? Arrival { get; private set; }

        //Testing only (#1292): how many balls every level is started with, the rest of its budget counted as fired, or null for
        //the whole budget
        internal int? ShotsLeft { get; private set; }

        //Testing only (#1389): the ball budget and the glass's step a levelfile= is played under, a step of 0 for a glass at
        //rest, or null for those of the set entry it stands in for
        internal (int Shots, int CeilingStep)? Pressure { get; private set; }

        //Trying the warning at the last three shots without its glance of the camera at the barrel (#1292)
        internal bool NoBarrelGlance { get; private set; }

        //Testing only: offer every tutorial card as if none had been taught, and record none (#189). The
        //cards are gated on the save — a lesson done is never shown again — so on a save that finished the
        //chapter months ago they are otherwise unreachable, and a run that taught them for real would write
        //to the owner's save, which no scripted run may do. "tutorial" keeps the real detection (play the
        //level and the cards answer); "tutorial=demo" is a reel that runs every card on a clock, for a run
        //nothing can press a key in. Null means the argument was absent. See SessionTestOptions.TutorialMode.
        internal string Tutorial { get; private set; }

        //Testing only: every prompt on the pad's glyphs for the whole run - the tutorial's cards, the skip hint and the
        //power-up chips, and since #799 the menus' (B on Back, LB and RB on the page turns, A on the focused entry). They
        //follow the last device the player used, and a run nobody plays reads as a mouse (Tutorial.PinDevice), so without
        //this the pad's half of every prompt is unphotographable.
        internal bool PadPrompts { get; private set; }

        //Testing only: the phone's hand on a monitor - every prompt a finger's for the whole run (the cards' touch words,
        //the tap glyphs, the touch controls over the HUD, no key beside a menu entry) and the rows and the Help paragraph
        //a touch screen alone gets. With inches= it lays the phone's play out on the desktop, where a HUD or a card that
        //overflows there can be seen and fixed without the phone (#1073). "pad" outranks it where both are given.
        internal bool TouchPrompts { get; private set; }

        //Testing only: start with the master volume at zero. A scripted screenshot or benchmark run has
        //no business making noise. There IS a settings file since #354, and this deliberately does not
        //touch it — mute is a run's instruction, so it silences this run and is never written back. The
        //settings rows can still raise it.
        internal bool Mute { get; private set; }

        //Testing only: start with the FPS overlay hidden, whatever the settings file says. Exactly "mute"'s
        //argument in the other sense (#452): a picture meant for somebody else — the README's screenshot,
        //a capture filed with an issue — has no business carrying a debug readout, and until this existed
        //the only way to take one was F10, which WRITES the player's settings file on both presses. A run's
        //instruction, never written back; F10 still toggles it from here, and the settings row still owns
        //what a player sees.
        internal bool NoFpsOverlay { get; private set; }

        //"nograin" (#1177): the film grain off for this run, whatever the settings file says, and never written back - "mute"'s
        //kind of instruction. A noise re-rolled in every pixel of every frame is what a video's bits go to, and the trailer's
        //footage is filmed without it. The Film grain row still answers a click (EffectiveSettings)
        internal bool NoGrain { get; private set; }

        //"maxdetail" (#1178): every distance rule drawn at its finest from every lens (Prazsky.Core's RenderDetail): the
        //aurora's spruces, the woods' near crowns and dressing, the roofs' clutter, the balls' finest sphere. For filming,
        //where the owner saw trees pop as a tour flew in and the frame time is nobody's concern; it costs any shown run
        //frames. Engaged before the first scene is built, and never written anywhere
        internal bool MaxDetail { get; private set; }

        //Testing only: open straight on the main menu, with no 2D logo first (#621) — the Settings row "Intro
        //logo" for one run. A scripted run that wants the menu has no business waiting out the intro, and one
        //that times its shot= against the menu would otherwise be timing it against the splash's figures too.
        //A run's instruction like "mute" and "nofps": applied, never written back, so the player's row stays
        //whatever they set it to.
        internal bool NoSplash { get; private set; }

        //Testing only: today is the game's birthday (#230) — the party hat on the gun, the title dancing on the
        //front end. The day itself comes round once a year, which is no way to photograph it.
        internal bool Birthday { get; private set; }

        //Testing only: keep a level running when the window loses focus (#355). Same population as "mute"
        //— a run nobody is sitting at — and for the mirror-image reason: a level that pauses itself while
        //unattended stops producing the frames the run was started to collect.
        internal bool NoFocusPause { get; private set; }

        //Testing only: draw the ceiling as the plain translucent pane it was before #541, with no bend. The other
        //half of a paired cost measurement of the refraction, since the Game cannot sweep variants in one
        //process the way the Testbed's alt= does.
        internal bool PlainCeiling { get; private set; }

        //Testing only: drop straight into the first level, skipping the title card and the menu. The
        //session's placement and physics write their figures to stdout only once a level is built, and
        //building one honestly takes a mouse on a Myra button — which a scripted run does not have. The stack
        //ends up exactly as a player's Play click leaves it, so nothing downstream can tell the difference.
        internal bool Play { get; private set; }

        //Testing only: which level "play" should open, as a 1-based place in the set or as a name. Null
        //means the argument was absent, and then "play" opens the first level as it always has.
        internal string Level { get; private set; }
        //Testing only: a level file outside the set (#332). See the argument's own row below.
        internal string LevelFile { get; private set; }

        //Testing only: which level the FRONT END should hang over the island instead of rolling one at
        //random (#254). Null means the argument was absent, and then the backdrop rolls as a player's does.
        //Named the way Level is: a 1-based place in the set, or a name.
        internal string Preview { get; private set; }

        //Testing only: the front end's own gun (#1040). Normal is the player's: a gun stands and the camera attends to it now and
        //then. "off" takes both away (the menu as it was, for a before/after pair); "pass" makes every cycle's excursion the pass
        //at the gun, the one way to photograph it on a schedule.
        internal Screens.MenuGunMode MenuGun { get; private set; }

        //Testing only: the front end's pass over the glass (#1214). Normal is the player's: now and then, where the tier bends the
        //pane. "off" takes it away (the menu as it was, for a before/after pair); "pass" makes every cycle's excursion that pass,
        //whatever the tier, the one way to photograph it on a schedule.
        internal Screens.MenuGlassMode MenuGlass { get; private set; }

        //Testing only: open the level picker at boot, on a named chapter or on the one it chooses itself
        //(#273). Null means the argument was absent. Empty string means "pick" without a chapter, which is
        //why this is a string and not an int? — the two are different requests.
        internal string Pick { get; private set; }

        //Testing only: rest the picker's pointer on a level at a wall-clock second (#684), "<level>@<seconds>", the level
        //1-based. Null means absent.
        internal string PickFocus { get; private set; }

        //Testing only: a finger's taps on the picker's tiles (#1152), "<level>@<seconds>[,<level>@<seconds>...]", the levels
        //1-based. Null means absent.
        internal string PickTap { get; private set; }

        //Testing only: open the About page at boot, with "about=play" start its player (#443) on the player's page (the
        //last), with "about=<n>" on its nth page (#807), "about=2:play" both. Null means the argument was absent; empty
        //means the first page alone.
        internal string About { get; private set; }

        //Testing only: Extras at boot ("extras"), or the Jukebox ("jukebox", "jukebox=<chapter>", "jukebox=<chapter>:play"), #704.
        //Null means the argument was absent.
        internal bool Extras { get; private set; }
        internal string Jukebox { get; private set; }

        //Testing only: the unfinished chapters' picker at boot, over Extras (#1387), "unfinished" or "unfinished=<chapter>"
        //as "pick" takes its chapter. Null means the argument was absent.
        internal string Unfinished { get; private set; }

        //"benchmark" opens Extras > Benchmark at boot and starts it (#988): one command to run it on a machine nobody is
        //sitting at, or on one we do not own; the result is the [bench] lines and Benchmark.json
        internal bool Benchmark { get; private set; }

        //"benchmark=page" opens the page and leaves it standing, Start unpressed (#1184, testing only): the page a player sees
        //before a run is otherwise a click away, and with online scores off "benchmark" shows its refusal instead
        internal bool BenchmarkPageOnly { get; private set; }

        //"benchmarkplay" starts the benchmark at its play (#1018), the city's opening and the gun firing, without the tours:
        //testing only, so the play is seen in half a minute; such a run is shown, never saved or sent
        internal bool BenchmarkPlayOnly { get; private set; }

        //"continue" presses the main menu's first entry at boot (#870): New Game on an empty save, the saved campaign
        //continued, with its scene's intro, on one with progress; the one path into a level a script could not take
        internal bool ContinueGame { get; private set; }

        //Testing only: open the Settings page at boot (#189), on "about"'s and "pick"'s reasoning — three
        //presses reach it on a machine somebody is sitting at, and none reach it from a script.
        internal bool Settings { get; private set; }
        internal string SettingsRows { get; private set; }
        //Testing only: open one level's online boards at boot (#547), 1-based as the picker numbers it. Null means absent.
        internal int? Board { get; private set; }
        internal int BoardPage { get; private set; } = 1;

        //Testing only: open High Scores at boot (#685), on a chapter and a period ("highscores=3", "highscores=3:all").
        //Null means the argument was absent; empty means the page as it chooses.
        internal string HighScores { get; private set; }

        //Testing only: open Top Players at boot (#827), this month's ("topplayers") or all time's ("topplayers=all"). Null
        //means the argument was absent.
        internal string TopPlayers { get; private set; }

        //Testing only: open the Help screen at boot, and "help=<n>" on its nth page (#427). Null means
        //the argument was absent; the number is 1-based because that is what the page prints about itself.
        internal int? Help { get; private set; }

        //Testing only: open the Scene screen at boot (#773), the way about and help open theirs.
        internal bool ScenePicker { get; private set; }

        //Testing only: draw every ball in one style whatever the level files say (#258). Null means the
        //argument was absent, and then each map is drawn in what it is authored in, as a player sees it.
        //It exists because the two styles can otherwise only be compared across two DIFFERENT levels —
        //and a look is judged by putting the same cluster, at the same stand-off, under the same dome,
        //in one material and then the other.
        internal BallStyle? BallStyle { get; private set; }

        //The colour cue (#737): the figure every colour carries painted beside its hue. Each style its own figure set
        //(ColourCues.BY_STYLE, what a player gets) unless the command line says otherwise: "colourcue=none" draws no
        //figure, "colourcue=motif:N" puts set N on every style for a comparison.
        internal int ColourCue { get; private set; } = ColourCues.DEFAULT;

        //Testing only: put a cleared level's result screen up at startup. A level's ending — the released
        //camera, the stars landing, the arena going out of focus — is otherwise only reachable by winning
        //or losing one, which cannot be scripted any more than clearing one can.
        internal bool Result { get; private set; }

        //Testing only: make that result page a BLOCK milestone rather than an ordinary clear (#184). A block
        //is finished only when every level of a ten-level chapter is cleared, so where a single clear merely
        //cannot be scripted, this cannot be reached at all without playing the campaign.
        internal bool BlockDone { get; private set; }
        internal bool Lost { get; private set; }

        //Testing only: make that result page the CAMPAIGN's ending (#880), so the finale before it can be looked at; and
        //which of its messages is shown, 1-based (null is a random one). The campaign's last clear is out of a script's reach.
        internal bool CampaignDone { get; private set; }
        internal int? FinaleMessage { get; private set; }

        //Testing only: start the campaign's closing confetti (#215). Reaching it honestly means clearing the
        //last level of the campaign, which is further out of a script's reach than a block milestone is.
        internal bool Confetti { get; private set; }

        //Testing only: the rating the "result" page reports, and so which of the four trophy cups it
        //presents (#183). Null leaves the authored three — the only one a test could otherwise reach.
        internal int? ResultStars { get; private set; }

        //Testing only: shut the "result" page's next level, by "stars" or by "sequence" (#397). Null leaves
        //it open, which is what the page has always been photographed as.
        internal string NextLocked { get; private set; }

        //Testing only: what the HUD's multiplier readout shows (#180). The capped state takes five
        //consecutive scoring shots to reach honestly, so it is otherwise unphotographable.
        internal int? Streak { get; private set; }
        internal int WildcardEvery { get; private set; }

        //Testing only: this level's power-up charges (#392), "kind:count" pairs separated by commas
        //("powerups=prism:1"). Null grants only what the campaign's own rule does (LevelSet.PrismChargesAt and CutChargesAt);
        //no level file authors a charge.
        internal string Powerups { get; private set; }

        //Testing only: wall-clock seconds at which the game saves a PNG of its own frame. Null means the
        //argument was absent, which is every run but a scripted one. F12 does the same thing by hand — but
        //only this trigger survives a LOCKED desktop, which takes no keystrokes at all (#191). It is also the
        //one that makes a shot repeatable; see BS3DGame.Screenshot.cs.
        internal float[] ShotSeconds { get; private set; }

        //Testing only: wall-clock seconds at which the level sets off one of its bombs (#389), on the clock
        //ShotSeconds counts. A blast takes a shot landed beside a bomb, which a script cannot aim. See
        //SessionTestOptions.DetonateSeconds.
        internal float[] DetonateSeconds { get; private set; }

        //Testing only: seconds after a cutter strikes at which the frame is saved (#767). See
        //SessionTestOptions.CutShotSeconds.
        internal float[] CutShotSeconds { get; private set; }

        //Testing only: seconds of the floor net's opening reveal at which the frame is saved (#933). See SessionTestOptions.RevealShotSeconds.
        internal float[] RevealShotSeconds { get; private set; }

        //Testing only: seconds of a chapter intro's own clock at which the frame is saved (#1109). See SessionTestOptions.IntroShotSeconds.
        internal float[] IntroShotSeconds { get; private set; }

        //Testing only: seconds of the intro's own clock at which the frame is saved (#1105). See BS3DGame.SplashShotSeconds.
        internal float[] SplashShotSeconds { get; private set; }

        //Testing only: seconds into the startup's load at which the loading screen is saved (#1329). See BS3DGame.LoadingShotSeconds.
        internal float[] LoadingShotSeconds { get; private set; }

        //Testing only: the wall-clock second, on ShotSeconds's clock, at which the run goes to the main menu with
        //its session KEPT (#650) — what the pause page's Main Menu does. Null when absent. See StartupScript.
        internal float? ToMenuAt { get; private set; }

        //Testing only: "actions=<seconds>:<verb>[,<seconds>:<verb>...]" (#709) - at each wall-clock second, the call a level's
        //button makes: retry (the result page's Retry and the pause page's Restart, one call), skip (Skip Level), next (Next
        //Level), menu (Main Menu: the result page's with a result up, else the pause page's, which keeps the session) and
        //level<n> (the picker's tile n) - and pause, settings (the pause page's), tab:<name> (the settings page's) and back
        //(#1281). What a run nobody is sitting at needs to walk the play counts' events, and the pause's music. Null when absent.
        internal string Actions { get; private set; }

        //Testing only: a folder to keep every one of this player's files in for this run, instead of
        //%LOCALAPPDATA%\BS3D (#546). Null means the argument was absent. See UserData.UseForTesting, which
        //Program calls with it before anything resolves UserData.Directory.
        internal string UserDataDirectory { get; private set; }

        //Testing only: ask the first-launch nickname question (#763) even in a run that would not - one a script drives,
        //which includes every run with userdata=. The question is otherwise never asked of a script, which has nobody
        //to answer it, so this is what a run that wants to look at the plate itself says. It still asks only an
        //undecided setting and only for a build with a score server: it replaces the "no one is here" gate and no other.
        internal bool NickPrompt { get; private set; }

        //Testing only: "nickprompt=<steps>" (#763) - what to do on the question once it is up, in order and through the very
        //handlers the keys and the button run: type:<text>, enter, esc, skip. Naming steps asks the question too. Null for none.
        internal string NickPromptSteps { get; private set; }

        //Testing only: "welcome" (#1083) - put the author's note the game shows on its first launch up on this run, even
        //when it has been shown before and in a scripted run, so it can be photographed and judged.
        internal bool Welcome { get; private set; }

        //Testing only: "note=<seconds>:<steps>" (#813) - at that wall-clock second, with a level being played, pause it and
        //open the note page as its button does; once the page is past its picture, run the steps through the very handlers
        //the keys and the buttons run: type:<text>, newline, untick, send, back. Null when absent.
        internal float? NoteAt { get; private set; }
        internal string NoteSteps { get; private set; }

        //Testing only: "quitconfirm[=<seconds>[:<steps>]]" (#826) - the Quit confirm page, over the main menu once the title
        //card has gone, or at that wall-clock second over whatever is up (a level being played is paused first, as Escape
        //would); then the steps, through the very handlers the page's entries and Escape run: back, cancel, quit. QuitAt is
        //null when absent, and 0 for the bare flag.
        internal float? QuitAt { get; private set; }
        internal string QuitSteps { get; private set; }

        //Testing only: "menucursor=<seconds>[:<steps>[:<presses>]]" (#799) - at that wall-clock second the pad's and the arrow
        //keys' cursor comes up on the page that is up and walks that many entries down, as presses would; then the sideways
        //presses, StartupScript.PRESS_GAP apart (#807: left, right, lb, rb - the arrow keys and the shoulders; #1399: enter); null when absent
        internal float? MenuCursorAt { get; private set; }
        internal int MenuCursorSteps { get; private set; }
        internal string MenuCursorPresses { get; private set; }

        //Testing only: the connection check the question makes answers "not connected" (#763), so the no-internet branch
        //can be walked without taking the machine's network down
        internal bool NoInternet { get; private set; }

        //Testing only: "links=log" (#1399) - a link pressed says in the log what it would open and opens nothing, so a run
        //nobody is sitting at can press every link without putting a browser over the owner's work
        internal bool LinksLoggedOnly { get; private set; }

        //Testing and the website's pictures (#946): "capture=<folder>" turns the run into a capture - the frames of a window of
        //game time written there as numbered PNGs, on a clock that steps a fixed amount a frame, with no HUD and, if stated, a
        //lens of its own. Null when absent. See BS3D.Capture.CaptureRun for what a capture run is and ImplyCapture for what
        //it implies of the other arguments.
        internal string CaptureDirectory { get; private set; }

        //"capturefps=<n>": frames of game time a second, whatever a frame takes to draw (CapturePlan.MIN_FPS to MAX_FPS)
        internal int CaptureFps { get; private set; } = Capture.CapturePlan.DEFAULT_FPS;

        //"capturefrom=<s>" and "captureseconds=<s>": the window of game time that is written; 0 seconds is a single frame
        internal float CaptureFrom { get; private set; }
        internal float CaptureSeconds { get; private set; } = Capture.CapturePlan.DEFAULT_SECONDS;

        //"campos=x,y,z", "camtarget=x,y,z" and "fov=<degrees>" (the Testbed's spellings): a lens stated in world coordinates,
        //held for the whole capture; "campath=<file>" a path of them flown over the window. Null when absent.
        internal Microsoft.Xna.Framework.Vector3? CamPos { get; private set; }
        internal Microsoft.Xna.Framework.Vector3? CamTarget { get; private set; }
        internal float? CamFov { get; private set; }
        internal string CamPath { get; private set; }

        //"captureshake": a stated lens keeps the shake the gun's kick gives the play camera; otherwise it is held still
        internal bool CaptureShake { get; private set; }

        //"captureaim": the capture shows the aim preview - the beam along the bore and the ghost ball in the cell the shot would
        //take - which it hides otherwise, as the benchmark does: nobody holds the aim of a clip
        internal bool CaptureAim { get; private set; }

        //"capturedemo": the benchmark's action in the capture - the gun fires by itself (GameplayScreen.StepBenchmarkDemo) and the
        //benchmark's lens circles it, unless a lens of the capture's own is stated
        internal bool CaptureDemo { get; private set; }

        //"capturedemonocuts" (#1178): capturedemo, and its action without the two cuts - for a run that looks for shots a scripted
        //hand will replay from a gun walked round the island (walk=, turn=), where a refused cutter stalls the action
        internal bool CaptureDemoNoCuts { get; private set; }

        //"capturehudawards" (#1178): capturehud, and of the HUD only the awards flying off a match and the crosshair of a lean -
        //no score, time bonus, streak, balls left, chips, side cut or queue. The owner asked for the trailer's gameplay shots
        //as clean as its shots without a HUD; the awards stay because they are what says a match was one
        internal bool CaptureHudAwardsOnly { get; private set; }

        //"nodropcinematic" (#1178): the Drop camera row off for this run, whatever the settings file says, and never written
        //back - "nograin"'s kind of instruction. A takeover holds the gun still and silent while it runs, so a filmed game
        //whose gun must go on turning and firing through a big drop (the trailer's last shot, under a lens of its own) asks
        //for none
        internal bool NoDropCinematic { get; private set; }

        //"capturesize=<w>x<h>" (#1177): the frames' size, whatever the window's - the back buffer is made that size and the window
        //shows it scaled down (Capture.CaptureSize), so a 16:9 4K film comes out of a 21:9 panel or a laptop. Null: the window's.
        //Kept as written and read by CaptureRun.Create, which REFUSES a size it cannot take: a row that did not parse would only be
        //an Ignored line, and the clip would be filmed at the window's size for its whole length
        internal string CaptureSize { get; private set; }

        //"capturehud" (#1177): the capture draws the HUD of play - the score, the chips, the strip, the crosshair, the awards - which
        //it leaves out otherwise. The trailer's footage is the game as a player sees it
        internal bool CaptureHud { get; private set; }

        //"capturesplash" (#1179): the capture films the game's 2D logo (the splash) before anything else, which it otherwise
        //skips: the trailer opens on it
        internal bool CaptureSplash { get; private set; }

        //"captureaudio" (#1179): the capture records the game's own sound on its clock and mixes it into audio.wav beside the
        //frames (Capture.CaptureSounds); the hardware is silenced instead of the master, so what is recorded is what plays
        internal bool CaptureAudio { get; private set; }

        #endregion

        /// <summary>
        /// Reads <paramref name="args"/> in order, a later argument overwriting an earlier one of the same name,
        /// and keeps each one no row (and not <see cref="ScriptedPlay"/>) took in <see cref="Faults"/>, with what is
        /// wrong with it: the launch is refused over them (#1280).
        /// </summary>
        internal static LaunchOptions Parse(string[] args)
        {
            LaunchOptions options = new();
            foreach (string arg in args)
                if (!options.TryApply(arg)) options._faults.Add(Describe(arg));
            if (options.CaptureDirectory != null) options.ImplyCapture();
            return options;
        }

        /// <summary>
        /// What a capture (#946) implies of the arguments it was not given: it is a run nobody is at and that has to come out the
        /// same every time, so it is silent, has no FPS line or splash, never pauses for lost focus, is windowed (a fullscreen
        /// capture is the display's size, not the one asked for), draws at High unless a tier is named (the adaptive probe would
        /// step it on a clock that no longer measures the machine), on an 8-bit back buffer (a PNG is 8-bit and the 10-bit one
        /// is read back through an allocation a frame), pins both seeds (the magazine's deal and the scene's arrangement, which
        /// each launch otherwise rolls) and plays the first level when none is named. And it keeps its files out of the player's
        /// profile: a level that is cleared on camera must not write a save or reach the online boards.
        /// <para>
        /// <b>It pins the front end too</b> (<c>scene=</c> and <c>preview=</c>): the front end is on screen for the run's first frame, before
        /// the level replaces it, and its scene and its preview map are rolled at random each launch. What it was is not gone with it:
        /// measured on the same level twice, the meadow, the city and the savanna differed from the eleventh frame of the window (up to 33 of
        /// 255, in the sky and the far scenery) with two different front ends and were bit-identical with one (the cavern is the exception,
        /// <c>docs/website.md</c>).
        /// </para>
        /// </summary>
        private void ImplyCapture()
        {
            //A capture recording its sound (#1179) is silenced at the hardware instead (SoundEffect.MasterVolume, BS3DGame.BeginCapture):
            //the master at zero would hand the recorder every volume at zero
            Mute = !CaptureAudio;
            NoFpsOverlay = true;
            NoSplash = !CaptureSplash;
            NoFocusPause = true;
            Fullscreen ??= false;
            TenBit ??= false;
            Quality ??= QualityLevel.High;
            SceneSeed ??= 0;
            Seed ??= CAPTURE_SEED;
            Scene ??= SceneKind.Space;
            Preview ??= "1";
            if (Level == null && LevelFile == null) Play = true;
            if (string.IsNullOrWhiteSpace(UserDataDirectory)) UserDataDirectory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bs3d-capture-userdata");
        }

        /// <summary>The session seed a capture plays on when none is given (a capture's magazine is dealt the same every time).</summary>
        internal const int CAPTURE_SEED = 946;

        /// <summary>
        /// What is wrong with an argument nothing took, in the argument's own spelling: a name no argument has, a value
        /// its argument does not take, a flag given a value or a valued argument given none.
        /// </summary>
        private static LaunchFault Describe(string arg)
        {
            int equals = arg.IndexOf('=');
            string name = equals < 0 ? arg : arg.Substring(0, equals);
            string value = equals < 0 ? string.Empty : arg.Substring(equals + 1);

            //A scripted input has no row: it is ScriptedPlay's, asked last, and was refused there for its value
            if (ScriptedPlay.IsInput(name))
                return new LaunchFault(arg, equals < 0 || value.Length == 0
                    ? $"needs a value, {name}=<value>"
                    : $"'{value}' is not a value {name}= takes");

            bool flag = false, valued = false;
            foreach (Row row in Rows)
                if (row.IsNamed(name))
                {
                    flag |= row.IsFlag;
                    valued |= !row.IsFlag;
                }

            if (!flag && !valued) return new LaunchFault(arg, "no such argument");
            if (equals < 0) return new LaunchFault(arg, $"needs a value, {name}=<value>");
            if (!valued) return new LaunchFault(arg, $"{name} takes no value");

            return new LaunchFault(arg, value.Length == 0 ? $"needs a value, {name}=<value>" : $"'{value}' is not a value {name}= takes");
        }

        //The rows in order, the first that takes the argument wins. A row whose name matches but whose value
        //does not parse (or is refused) does NOT take it, and the walk goes on - which, since no two rows share a
        //spelling, ends in Faults. Scripted play is asked last; see its own row note.
        private bool TryApply(string arg)
        {
            foreach (Row row in Rows)
                if (row.TryApply(this, arg)) return true;

            //"sweep=", "rmb=" and "fire=" are the hands of a run nobody is sitting at (#402): the barrel swung,
            //precise aim held, a shot fired, on the wall clock "shot=" counts. See ScriptedPlay, which keeps its
            //own parse because it is a static the session reads, not a value the game is handed.
            return ScriptedPlay.TryParse(arg);
        }

        #region The table

        /// <summary>Every word a launch can say: the rows' and <see cref="ScriptedPlay"/>'s inputs.</summary>
        internal static IEnumerable<string> Words => Rows.Select(row => row.Name).Concat(ScriptedPlay.Inputs).Distinct();

        //One row per argument. A flag is the bare word; every other kind is "name=value", its value parsed as
        //the kind says and then offered to the row's accept test, if it has one. Spellings are case-insensitive.
        //
        //A new word is also said to change what is played or not (#1440): PlayChangingWordsTests fails for one in neither
        //group, and one that does is added to PlayChangingWords, or its run is sent to the online boards like any other.
        private static readonly Row[] Rows =
        [
            //"checkargs" reads the launch's arguments and starts nothing (#1280): exit code 0 when every one is exact, the
            //refusal's 2 when one is not. How a launcher or a script's argument line is proved before it is handed on.
            Row.Flag("checkargs", o => o.CheckArguments = true),
            Row.Flag("fullscreen", o => o.Fullscreen = true),
            //Its pair (#455). Neither is written back to the settings file — both are a run's instruction,
            //like "mute" — so a windowed capture run leaves a player's stored fullscreen exactly as it was.
            Row.Flag("windowed", o => o.Fullscreen = false),
            //"nocap" lifts the frame limiter's ceiling so real rendering headroom can be measured. It meant
            //"disables vsync" until #270 — the game presents immediately in EVERY mode now, so all this
            //picks is FrameLimiter's target.
            Row.Flag("nocap", o => o.UncappedFps = true),
            //"tenbit" asks for the 10-bit back buffer whatever the panel reports, "tenbit=off" refuses it (#859)
            Row.Flag("tenbit", o => o.TenBit = true),
            Row.Text("tenbit", (o, v) => o.TenBit = !string.Equals(v, "off", StringComparison.OrdinalIgnoreCase)),
            //"ramp" draws the grey ramp that shows a back buffer's depth to the eye (#859)
            Row.Flag("ramp", o => o.Ramp = true),
            //"keytest" turns the backlit keyboard into its calibration board (#1333): each ball colour in turn, laid out as play lays
            //out a loaded round of it, with its number and name on the screen, so the palette is judged on the keys themselves
            Row.Flag("keytest", o => o.KeyTest = true),
            //"fpscap=N" is that same ceiling set by hand, and it wins over "nocap" outright rather than
            //being reconciled with it (BS3DGame.FrameLimitHz), so the two cannot be given inconsistently.
            Row.Int("fpscap", (o, v) => o.FpsCap = v, v => v > 0),

            //"sceneseed=N" pins every scene's procedural arrangement, which each launch otherwise rolls.
            //It is what makes a capture pair or a measured A/B comparable at all once the roll is the
            //default, and 0 is the arrangement everything before the feature was photographed against.
            Row.Int("sceneseed", (o, v) => o.SceneSeed = v),
            //"seed=N" pins the play session's own generator the same way (#582): the magazine's deal, the
            //transmute's replacements and the drop cinematic's and chapter intro's rolls. Every level prints the
            //seed it played on as "[session] seed N", so a playtest report can be replayed from its log.
            Row.Int("seed", (o, v) => o.Seed = v),

            //"tour" opens the scene menu with the current scene's establishing flight already running
            //(#406) - the only way a replayed tour can be photographed, since a synthetic click never
            //reaches this window.
            Row.Flag("tour", o => o.Tour = true),

            //"lineloss=SECONDS" stages the line's loss that far into a level (#434). A real one needs a
            //descending ceiling and a couple of dozen shots, and the Game takes no synthetic input, so
            //without this the one moment the feature exists for cannot be photographed.
            Row.Float("lineloss", (o, v) => o.LineLoss = v, v => v > 0f),
            //"linelosshold=<seconds>" holds the line loss's slowed beat at its slowest that long (#1178, #1330) - see the property's own note
            Row.Float("linelosshold", (o, v) => o.LineLossHold = v, v => v > 0f),

            //"wind=<scale>" hangs every level in SceneWind's table times that (#95, #1427), on whatever tier the run has: 1 is the
            //table as written, 2 twice as hard, 0 still air, which is what a run without the word has. A lever for looking at
            //the sway and for measuring what it costs, not a setting; such an attempt sends nothing online (LevelRun.TestingWind).
            Row.Float("wind", (o, v) => o.WindScale = v, v => v >= 0f),

            //"nocolliders" builds no collider for the scene (#1343): the balls pass through the scenery again, for the
            //before half of a capture or a step timing. Not a setting.
            Row.Flag("nocolliders", o => o.NoColliders = true),

            //"width=N"/"height=N" pin the WINDOWED back buffer, as the Testbed's own pair does. Until they
            //were added here the Game ignored them silently, so a capture asked for at the owner's panel
            //came back at the default window and looked entirely plausible.
            Row.Int("width", (o, v) => o.WindowWidth = v, v => v > 0),
            Row.Int("height", (o, v) => o.WindowHeight = v, v => v > 0),
            //"render=<height>" draws the 3D at that height and the display's own aspect, scaled up to the back buffer
            //(#801); 0 is native. Independent of width=/height=, which still size the window.
            Row.Int("render", (o, v) => o.RenderHeight = v, v => v >= 0),
            //"rims=<pixels>" finishes every Potato ball's outline with a blended ring that wide (#804): 0 none, 1 exact
            Row.Float("rims", (o, v) => o.Rims = v, v => v >= 0f && v <= 4f),
            //"fins=<pixels>" does the same for every other mesh's outline (#804): 0 none, 1 exact
            Row.Float("fins", (o, v) => o.Fins = v, v => v >= 0f && v <= 4f),
            //"finsall" hands the GPU every fin instead of the ones the CPU chose: a measurement (#804)
            Row.Flag("finsall", o => o.FinsAll = true),
            //"finsless=<concave,wheels,offset>" leaves those parts of the fins out: a measurement (#804)
            Row.Text("finsless", (o, v) => o.FinsLess = v),
            //"upscale=soft" scales the Potato path's 3D up through a cubic B-spline rather than bilinearly (#804)
            Row.Text("upscale", (o, v) => o.Upscale = v, v => v is "bilinear" or "soft"),
            //"ballflat" draws the Potato balls unlit, in their flat colour: a measurement, not a look (#804)
            Row.Flag("ballflat", o => o.BallFlat = true),
            //"ssaa=<n>" trades sharpness against fill rate; "exposure=<f>" is the renderer's shutter speed
            Row.Int("ssaa", (o, v) => o.SupersampleFactor = v),
            Row.Float("exposure", (o, v) => o.Exposure = v),
            //"inches=<f>" is the screen's physical height, which sizes the interface for a screen held close (#1052,
            //BS3DGame.UiScale): a phone's 2.8 on a monitor lays the menus and the HUD out as the phone does, so a page
            //that overflows there can be seen and fixed without the phone (#1073). Testing only
            Row.Float("inches", (o, v) => o.ScreenInches = v, v => v > 0.5f),
            //"motionview=<1..5>" draws what the motion blur's passes saw in place of the blurred frame: the velocity target, the
            //neighbour max, each pixel's own velocity (MotionBlur.DebugView, #1063). A diagnosis, not a look
            Row.Int("motionview", (o, v) => o.MotionView = v, v => v >= 0 && v <= 5),
            //"logfps" writes one frame-rate line a second to stdout — and beside it, since #634, a [pace] line
            //with the spread of the frame's elapsed over that second (mean, standard deviation, min-max), which
            //says whether the world was stepped evenly where the rate alone cannot; "scene="/"sky=" pick the backdrop the
            //FRONT END hangs. They do NOT survive a level: a Level file names its own scene, dome and
            //weather and GameplayScreen applies all three over these, so "play level=X scene=meadow" draws
            //whatever X names. #270 read five runs as a scene comparison that were one scene measured
            //twice because of it. The [fps] line prints the LIVE scene for exactly this reason - it is the
            //authority, not this argument. The scene names are the Testbed's, so one benchmark script
            //drives either executable: the spellings are SceneRenderer.TryParseScene's since #75 — the
            //Testbed grew an if/else chain, this a switch, and the two had to be kept in step by hand. That
            //is exactly the agreement one shared parse cannot break.
            Row.Flag("logfps", o => o.LogFrameRate = true),
            Row.Value<SceneKind>("scene", SceneRenderer.TryParseScene, (o, v) => o.Scene = v),
            Row.Value<byte>("sky", TryParseSkyDome, (o, v) => o.SkyDome = v),
            //"quality=" pins the whole detail tier; "ssaa=" then overrides just its supersample entry. By
            //name (low/medium/high/ultra/potato); IsDefined because TryParse also takes any number, and a tier past
            //the last one would index off the end of QualityPreset.Presets.
            Row.Value<QualityLevel>("quality", TryParseQuality, (o, v) => o.Quality = v),
            //"potato" runs the Windows build through the Pi's renderer (#808); in GamePi it asks for what already is
            Row.Flag("potato", o => o.Potato = true),
            Row.Flag("desktop", o => o.Desktop = true),
            //"warp" and "d3ddebug" (#1252): the device of the strict-driver check, decided before it is made
            Row.Flag("warp", o => o.Warp = true),
            Row.Flag("d3ddebug", o => o.D3DDebug = true),
            Row.Flag("nancheck", o => o.NanCheck = ""),
            Row.Text("nancheck", (o, v) => o.NanCheck = v, v => NonFiniteCheck.TryParse(v, out _, out _)),
            Row.Text("gpumissing", (o, v) => o.GpuMissing = v),
            //"celebrate" fires the victory display at startup. Clearing a level is the only thing that
            //normally starts it, and clearing one cannot be scripted, so without this the fireworks can be
            //neither screenshotted nor measured — the same reason autoshoot and aimshoot exist. In a scene that
            //celebrates a win itself (SceneCatalog.CelebratesItself: the big top and the cavern) it begins that show instead, with "blockdone" the longer one of
            //a finished chapter.
            Row.Flag("celebrate", o => o.Celebrate = true),
            //"confetti" starts the campaign's closing fall (#215) — one step further along that reasoning
            //than "blockdone": a block milestone needs ten levels played, this needs the whole campaign.
            Row.Flag("confetti", o => o.Confetti = true),
            //"stars=<0..4>" rates that result page, which is the only way to see the other three trophy
            //cups (#183): reaching a four-star clear honestly means being good at the game, not scripting it.
            Row.Int("stars", (o, v) => o.ResultStars = v),
            //"nextlocked=<stars|sequence>" shuts that page's next level by one lock or the other (#397), so the
            //note explaining the missing Next Level can be looked at. Neither was reachable from a test: the
            //page hardcoded the next level open, and the one time the note was seen it was stating a reason
            //its own numbers refuted, and running off the edge of its plate. An unknown lock is ignored.
            Row.Text("nextlocked", (o, v) => o.NextLocked = v, StartupScript.IsNextLock),
            //"streak=<n>" pins what the HUD's multiplier shows (#180) — the display only, never the
            //scoring, so the lever cannot alter the thing it is there to look at — until the first shot that
            //breaks a streak breaks this one, as it would a real one (#845).
            Row.Int("streak", (o, v) => o.Streak = v),
            //"wildcard=<n>" makes every Nth loaded ball a wildcard (#330) on whatever level is played. It
            //DOES change play, unlike the levers above it — it has to, because no shipped level hands one
            //out and a wildcard cannot be authored into a map: it is the gun's ball, not the cluster's.
            Row.Int("wildcard", (o, v) => o.WildcardEvery = v),
            //"powerups=<kind:count,...>" grants power-up charges (#392) on whatever level is played, in
            //wildcard='s own shape, for the same reason: no level file authors a charge (the campaign grants them by rule, #213).
            //Passed through as a raw string — GameplayScreen does its own parsing, since only it knows
            //the PowerupKind enum this names.
            Row.Text("powerups", (o, v) => o.Powerups = v),
            //"lasers" pins the floor alarm's laser net on while a level is played, for the same reason.
            Row.Flag("lasers", o => o.Lasers = true),
            //"logshots" prints where every shot landed beside the cell the landing ghost promised when it was fired
            //(#257): the ghost's promise checked by a run nobody plays, a bank shot off a crate above all.
            Row.Flag("logshots", o => o.LogShots = true),
            //"logtilt" prints the overview lens's tilt with the aim every frame (#720): a press or a release of precise aim
            //is shown not to move the pose by consecutive lines, which no screenshot schedule can give.
            Row.Flag("logtilt", o => o.LogTilt = true),
            //"loglens" prints the camera's pose once a frame after the stack has updated (#1198): a lens path that crosses from
            //one screen to another (a clear's volley into the result page's release) is read off consecutive lines
            Row.Flag("loglens", o => o.LogLens = true),
            //"shotspeed=<units/s>" fires every shot, and solves every preview, at that speed (#1007): the owner's question
            //of what a slower shot would do, asked in play. 30 to 400; the shipped speed is 200, and the benchmark keeps it.
            Row.Float("shotspeed", (o, v) => o.ShotSpeed = v, v => v >= 30f && v <= 400f),
            //"wearage=<0..1>" pins how old the gun's and the emitters' metal looks on High and Ultra (#1253): 0 almost new, 1
            //heavily scratched and rusty, 0.5 the figures of #1244. Without it the metal ages through the campaign
            Row.Float("wearage", (o, v) => o.WearAge = v, v => v >= 0f && v <= 1f),
            //"shotpush=<scale>" multiplies the push every shot gives the balls it strikes (#1192): 0 is none, 1 the shipped one
            //(the shot's whole momentum), up to 4. For the owner's hands to compare; the benchmark's measured run has none and
            //a capture the shipped one, whatever this says (GameplayScreen.Session's PushScale).
            Row.Float("shotpush", (o, v) => o.ShotPush = v, v => v >= 0f && v <= 4f),
            //"pushfeel=<1|2|3>" chooses how hard a hit reads (#1248, ShotPush.Feel): 1 the original push of #1192, 2 stronger (1.75
            //of the momentum, a kick of 12, half a second longer free; the owner's pick and the default since 2026-11-26), 3
            //strongest (2.5, 12, a faster settle). The benchmark's measured run has no push whatever this says.
            Row.Int("pushfeel", (o, v) => o.PushFeel = v, v => v >= 1 && v <= 3),
            //"arrival=<scale>" multiplies a shot's drawn arrival (#1007, BallArrival): the squash, rebound and settle of the
            //ball that lands and the give of the balls round its cell. 0 is none, the glide alone as before, 1 the shipped one,
            //up to 1.5 (BallArrival.MAX_SCALE). A look only; for before-and-after captures and the owner's eye.
            Row.Float("arrival", (o, v) => o.Arrival = v, v => v >= 0f && v <= 1.5f),
            //"shotsleft=<n>" starts every level with that many balls, the rest of its budget counted as fired (#1292): the warning at
            //the last three is one shot away at 4, where a level gives it after sixteen at the soonest. It changes play, and a
            //level with no budget, or with no more than that, is left alone.
            Row.Int("shotsleft", (o, v) => o.ShotsLeft = v, v => v >= 1),
            //"barrelglance=off" gives that warning without the camera's glance at the barrel's glass, for the owner to compare
            Row.Text("barrelglance", (o, v) => o.NoBarrelGlance = true, v => v == "off"),
            //"tutorial" offers every tutorial card and records nothing, "tutorial=demo" reels them (#189) —
            //see the property's own note.
            Row.Flag("tutorial", o => o.Tutorial = "force"),
            Row.Text("tutorial", (o, v) => o.Tutorial = v),
            //"pad" draws the prompts for a pad from the first frame - see the property's own note
            Row.Flag("pad", o => o.PadPrompts = true),
            //"touch" draws them for a finger, and the touch screen's own rows and controls - see the property's own note
            Row.Flag("touch", o => o.TouchPrompts = true),
            //"mute" starts silent, for the harnesses; the settings rows can still raise it.
            Row.Flag("mute", o => o.Mute = true),
            //"nofps" hides the FPS overlay for this run, for a picture somebody else will look at (#452).
            Row.Flag("nofps", o => o.NoFpsOverlay = true),
            Row.Flag("nograin", o => o.NoGrain = true),
            //"nodropcinematic" plays the run with the Drop camera row off (#1178) - see the property's own note
            Row.Flag("nodropcinematic", o => o.NoDropCinematic = true),
            //"maxdetail" draws every distance rule at its finest, for filming (#1178) - see the property's own note
            Row.Flag("maxdetail", o => o.MaxDetail = true),
            //"nosplash" opens on the main menu with no intro logo (#621) — the Settings row for this run only.
            Row.Flag("nosplash", o => o.NoSplash = true),
            //"birthday" makes today the game's birthday (#230), for the camera.
            Row.Flag("birthday", o => o.Birthday = true),
            //"play" skips the front end into the first level, so a session's figures can be measured at all.
            Row.Flag("play", o => o.Play = true),
            //"level=<n|name>" does the same for any entry of the set — its 1-based place in the whole set (the
            //number the title bar shows for a campaign level; an Extras level is shown numbered within the Extras
            //and stands 70 further on, #1387), or its name. "play" reaches the first level only, which is the lightest one there
            //is, so a frame with a real cluster in it could not be measured at all: #167 asked for a level
            //"near the shipped set's 959-ball end" and there was no way to ask for one.
            Row.Text("level", (o, v) => o.Level = v),
            //"levelfile=<path>" plays a level file that is NOT IN THE SET, which is the one thing "level="
            //cannot do (#332). The set is what the campaign is, and a level built to try a mechanic out is
            //not part of it — the six special ball kinds built so far all ship in no level at all, so the
            //only way to hold one in the hands was to author a level and edit the campaign around it.
            //It pins the whole run to that file, which is what a testing argument should do and is the
            //same shape "preview=" takes for the front end. Implies "play" for "level="'s own reason.
            Row.Text("levelfile", (o, v) => o.LevelFile = v),
            //"pressure=<shots>,<step>" plays that file under a budget and a glass's step of its own (#1389), a step of 0 for a
            //glass at rest: a prototype is measured under one pair (LevelGen's --pressure=, the same spelling), and the set has
            //an entry with that very pair only by luck. With levelfile= alone; without it the launch is refused.
            Row.Value<(int Shots, int CeilingStep)>("pressure", TryParsePressure, (o, v) => o.Pressure = v),
            //"result" puts a cleared level's result screen up; with "celebrate" that is the whole
            //end-of-level moment, fireworks and all, over an arena that goes out of focus behind it.
            Row.Flag("result", o => o.Result = true),
            //"blockdone" makes that page a BLOCK milestone rather than an ordinary clear (#184). One step
            //further along the same reasoning: finishing a block needs every level of a ten-level chapter
            //cleared, so unlike a single clear it cannot be reached in a scripted run at all.
            Row.Flag("blockdone", o => o.BlockDone = true),
            //"campaigndone" makes that page the CAMPAIGN's ending (#880): CAMPAIGN COMPLETE across the frame and one message
            //before the page, as the last level's clear gives them. Reaching that honestly means every level of the campaign
            //cleared, further out of a script's reach than "blockdone" is. "finalemessage=<n>" pins which message (1-based).
            Row.Flag("campaigndone", o => o.CampaignDone = true),
            Row.Int("finalemessage", (o, v) => o.FinaleMessage = v - 1, v => v > 0),
            //"lost" makes that page a FAILED level rather than a clear (#238). Without it the fail state was
            //unreachable from a test at all: "result" hardcoded a clear, so "stars=0" gave a starless CLEARED
            //page and nobody had ever looked at the reason line the player is told they lost by.
            Row.Flag("lost", o => o.Lost = true),
            //"shot=<t1,t2,…>" saves a PNG of the frame at those wall-clock seconds. Parsed leniently on
            //purpose — a malformed entry is dropped and the rest stand, the way an unknown scene name
            //falls back rather than throwing: this is a diagnostic, and it must never be the reason a
            //scripted run fails to start.
            //The parse is ScreenshotWriter's since #371, for the reason scene= is SceneRenderer's: the
            //Testbed takes shot= too now, and a list one executable reads and the other does not would be
            //exactly the drift one shared parse cannot have.
            Row.List("shot", (o, v) => o.ShotSeconds = v),
            //"detonate=<t1,t2,…>" sets off one of the level's bombs at those wall-clock seconds (#389), on the
            //clock "shot=" counts so the two can be written against each other. A blast needs a shot landed
            //beside a bomb, which no script can aim, and the effect it answers with is the Game's alone. It
            //DOES change play, like "wildcard=": the bomb really goes. Parsed by the same lenient list.
            Row.List("detonate", (o, v) => o.DetonateSeconds = v),
            //"cutshot=<s1,s2,…>" saves the frame at those seconds after a cutter strikes (#767) or a rainbow ball lands
            //(#1273), counted from the strike, so a capture names the moment of the effect it shows. A strike's frame
            //cannot be aimed with shot=: the flight is a few frames long and each capture costs a tenth of a second.
            Row.List("cutshot", (o, v) => o.CutShotSeconds = v),
            //"revealshot=<s1,s2,…>" saves the frame at those seconds of the floor net's opening reveal (#933), 0 to its length: the
            //reveal's clock is held at each in turn for one frame, so a capture shows the housings and the light at the stated
            //moment of a two-second show however long the capture before it took (shot= is the wall clock and cannot frame it).
            Row.List("revealshot", (o, v) => o.RevealShotSeconds = v),
            //"introshot=<s1,s2,…>" saves the frame at those seconds of a chapter intro's own clock (#1109), from its first shot:
            //the clock is held at each in turn for one frame, so a capture shows the stated moment of the flight however long
            //the level took to load and the capture before it took (shot= is the wall clock, and a capture's stall holds the
            //intro's clock to a twentieth of a second a frame, so the two drift apart). With seed= the rolls are the same, so two
            //builds photograph the same moments of the same flight.
            Row.List("introshot", (o, v) => o.IntroShotSeconds = v),
            //"splashshot=<s1,s2,…>" saves the frame at those seconds of the intro's own clock (#1105), 0 to its length: the age is
            //held at each in turn for one frame, so a capture shows the stated moment of the dissolve however long the capture
            //before it took. shot= cannot frame it: a capture's stall moves the wall clock on by a tenth of a second or more,
            //past the next moment of a dissolve that is itself under a second long.
            Row.List("splashshot", (o, v) => o.SplashShotSeconds = v),
            //"loadingshot=<s1,s2,…>" saves the startup's loading screen at the first frame it draws at or after each of those
            //seconds into the load (#1329), and a moment past the load's end at its last frame, the full bar. shot= cannot reach
            //it: the wall clock it counts is the game's, which starts after the load.
            Row.List("loadingshot", (o, v) => o.LoadingShotSeconds = v),
            //"tomenu=<s>" leaves the level being played for the main menu at that wall-clock second, the session
            //kept for Continue (#650): the front end with a live session behind it is the one state a script could
            //not reach (the pause page needs a focused window and three presses), and it is where the gun's shadow
            //was cast over a menu that drew no gun. On "shot="'s clock, so the two are written against each other.
            Row.Float("tomenu", (o, v) => o.ToMenuAt = v, v => v >= 0f),
            //"actions=<seconds>:<verb>,..." presses a level's buttons on the clock (#709): retry, restart, skip, next, menu, level<n>,
            //and the pause's (#1281): pause, settings, tab:<name>, back
            Row.Text("actions", (o, v) => o.Actions = v),
            //"pick" puts the LEVEL PICKER up at boot, and "pick=<n>" puts it up on that chapter (#273). The
            //page itself is two keypresses away for anyone sitting at the machine and unreachable on a
            //locked desktop, which takes no keystrokes — and since #273 it is a pager, so its other eight
            //chapters are several presses in and "a shot of the picker" means nothing without saying which.
            Row.Flag("pick", o => o.Pick = string.Empty),
            Row.Text("pick", (o, v) => o.Pick = v),
            //"pickfocus=<level>@<s>" rests the picker's pointer on that level's tile at that wall-clock second (#684), the
            //tile's own MouseEntered: the plate of online boards beside the band follows the pointer, and a script can
            //neither move the Game's pointer nor press a key in it. On "shot="'s clock.
            Row.Text("pickfocus", (o, v) => o.PickFocus = v),
            //"picktap=<level>@<s>[,...]" taps the picker's tiles with a finger at those wall-clock seconds (#1152): on the
            //phone's layout a first tap selects and a second starts, which no script could otherwise show without a phone
            Row.Text("picktap", (o, v) => o.PickTap = v),
            //"about" puts the About page up at boot and "about=play" starts its player of the original score
            //(#443), on the player's page — pick's reasoning, plus the press a visualizer needs before there is anything
            //to see. "about=<n>" opens it on that page (#807), help=<n>'s reasoning: the page turns behind an arrow no
            //script can press.
            Row.Flag("about", o => o.About = string.Empty),
            Row.Text("about", (o, v) => o.About = v),
            //"extras" and "jukebox[=<chapter>[:play]]" open those pages at boot (#704) - about's wall, and the Jukebox's
            //bars are only worth a shot while a recording plays, which takes presses nobody is there to make
            Row.Flag("extras", o => o.Extras = true),
            //"unfinished[=<chapter>]" opens Extras > Unfinished Chapters at boot (#1387), on that chapter of the seven: pick's
            //reasoning, for the page two presses deeper. pickfocus= and picktap= reach its tiles as they reach the picker's,
            //by the level's place in the whole set (71 is the first of them)
            Row.Flag("unfinished", o => o.Unfinished = string.Empty),
            Row.Text("unfinished", (o, v) => o.Unfinished = v),
            Row.Flag("benchmark", o => o.Benchmark = true),
            Row.Text("benchmark", (o, v) => o.Benchmark = o.BenchmarkPageOnly = true, v => v == "page"),
            Row.Flag("benchmarkplay", o => o.Benchmark = o.BenchmarkPlayOnly = true),
            Row.Flag("continue", o => o.ContinueGame = true),
            Row.Flag("jukebox", o => o.Jukebox = string.Empty),
            Row.Text("jukebox", (o, v) => o.Jukebox = v),
            //"settings" puts the Settings page up at boot (#189), for photographing a row.
            Row.Flag("settings", o => o.Settings = true),
            //"settings=<row,...>" also activates those rows once the page is up (#548) — online, nickname, remove, intro (#621), brightness (#711),
            //resolution, quality, auto (Auto quality), scenery (#808) and fps (the FPS limit, #1074) —
            //through the page's own click handlers, since a run nobody is sitting at cannot click one. "remove" is
            //refused outside a userdata= folder: it would take the player's own scores off the server.
            Row.Text("settings", (o, v) => o.SettingsRows = v),
            //"board=<n>" opens level n's online boards at boot (#547): the picker's button needs a level the pointer or
            //the cursor rested on, and a run nobody is sitting at has neither
            //"board=<n>:<page>" opens it on that page, so the paging can be photographed too. Taken whatever its
            //value: a half that does not parse is left as it was, and the argument is not reported.
            Row.Text("board", ApplyBoard),
            //"highscores" opens High Scores at boot (#685), "highscores=<chapter>[:all]" on that chapter and period - the
            //page is a pager, so "a shot of it" means nothing without saying which chapter
            Row.Flag("highscores", o => o.HighScores = string.Empty),
            Row.Text("highscores", (o, v) => o.HighScores = v),
            //"topplayers" opens Top Players at boot (#827), "topplayers=all" on the all-time ranking
            Row.Flag("topplayers", o => o.TopPlayers = string.Empty),
            Row.Text("topplayers", (o, v) => o.TopPlayers = v),
            //"help" opens the Help screen and "help=<n>" opens it on that tab (#427; the tabs' order since #857,
            //1 = Controls) - the same reasoning one turn further: the tabs are not in the pad's walk, so a scripted
            //walk cannot reach one at all, and menucursor='s rb/lb presses are the click path through them.
            Row.Flag("help", o => o.Help = 1),
            Row.Int("help", (o, v) => o.Help = v),
            //"scenes" opens the Scene screen at boot (#773): it is two presses from the main menu, and none on a
            //desktop nobody is sitting at, the wall pick= and about exist for
            Row.Flag("scenes", o => o.ScenePicker = true),
            //"preview=<n|name>" pins which map the FRONT END hangs, the way "level=" pins which one is
            //played. The menu's camera is framed for that map since #254, so without this two shots of
            //the front end are two shots of different maps at different stand-offs.
            Row.Text("preview", (o, v) => o.Preview = v),
            //"menugun=<off|pass>" (#1040): "off" is the front end without its gun and without the camera's pass at it, "pass" makes
            //every cycle's excursion that pass. Anything else leaves what a player gets.
            Row.Text("menugun", (o, v) => o.MenuGun = v == "off" ? Screens.MenuGunMode.Off : Screens.MenuGunMode.Pass,
                v => v is "off" or "pass"),
            //"menuglass=<off|pass>" (#1214): "off" is the front end without the camera's pass over the glass, "pass" makes every
            //cycle's excursion that pass, and over a pane that does not bend too (a plainceiling pair). Anything else leaves what a
            //player gets.
            Row.Text("menuglass", (o, v) => o.MenuGlass = v == "off" ? Screens.MenuGlassMode.Off : Screens.MenuGlassMode.Pass,
                v => v is "off" or "pass"),
            //"balls=<style>" overrides what every level says it is made of (#258), the way "scene="
            //overrides the backdrop each one names. Parsed through BallStyles, so the spellings are the
            //ones a level file takes; an unknown one leaves the levels' own answers standing.
            Row.Value<BallStyle>("balls", BallStyles.TryParse, (o, v) => o.BallStyle = v),
            //"colourcue=<none|motif|motif:N>" (#737), spelled through ColourCues like the Testbed's own argument; an
            //unknown spelling leaves the default, each style its own set
            Row.Value<int>("colourcue", ColourCues.TryParse, (o, v) => o.ColourCue = v),
            //"nofocuspause" stops a level pausing itself when the window loses focus (#355). For any run
            //nobody is sitting at: a benchmark measuring 70 seconds of frames, a capture rig on a locked
            //desktop. "shot=" implies it on its own — see BS3DGame.PauseOnFocusLoss.
            Row.Flag("nofocuspause", o => o.NoFocusPause = true),
            //"plainceiling" draws the ceiling's glass unbent (#541), for the pair a cost measurement needs.
            Row.Flag("plainceiling", o => o.PlainCeiling = true),
            //"userdata=<dir>" keeps the save, the settings, the online identity and the outbox in <dir> for
            //this run (#546), so a scripted run that clears a level or needs a setting never touches the
            //player's own files. Applied by Program, before the game exists, because every one of them
            //resolves through UserData on first use.
            Row.Text("userdata", (o, v) => o.UserDataDirectory = v),
            //"nickprompt" asks the first-launch nickname question in a scripted run too (#763), and "nointernet" makes
            //its connection check answer no - the two levers that let the question be looked at and its gates walked.
            Row.Flag("nickprompt", o => o.NickPrompt = true),
            Row.Text("nickprompt", (o, v) => { o.NickPrompt = true; o.NickPromptSteps = v; }),
            Row.Flag("nointernet", o => o.NoInternet = true),
            //"links=log" (#1399): pressed links are logged, not opened
            Row.Text("links", (o, v) => o.LinksLoggedOnly = true, v => v == "log"),
            //"welcome" puts the first-launch note up on any run (#1083)
            Row.Flag("welcome", o => o.Welcome = true),
            //"note=<seconds>:<steps>" (#813): the seconds before the first colon, the steps after it
            Row.Text("note", (o, v) =>
            {
                int colon = v.IndexOf(':');
                if (colon > 0 && float.TryParse(v[..colon], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at) && at >= 0f)
                {
                    o.NoteAt = at;
                    o.NoteSteps = v[(colon + 1)..];
                }
                else Console.WriteLine($"[note] Testing: 'note={v}' dropped, expected <seconds>:<steps>");
            }),
            //"quitconfirm" (#826): the confirm page is a press away from two pages, and none on a desktop nobody is sitting
            //at; its steps are how "Escape cancels and only Quit quits" is seen without a key reaching the window
            Row.Flag("quitconfirm", o => o.QuitAt = 0f),
            Row.Text("quitconfirm", (o, v) =>
            {
                int colon = v.IndexOf(':');
                string seconds = colon >= 0 ? v[..colon] : v;
                if (float.TryParse(seconds, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at) && at >= 0f)
                {
                    o.QuitAt = at;
                    o.QuitSteps = colon >= 0 ? v[(colon + 1)..] : null;
                }
                else Console.WriteLine($"[quit] Testing: 'quitconfirm={v}' dropped, expected <seconds>[:<steps>]");
            }),
            //"menucursor" (#799): the focus prompt is drawn only while the cursor is up, and the cursor comes up only on a
            //press the window must be focused to read. The sideways presses after it (#807) for the same reason: a page that
            //turns, or a row the arrows walk, cannot be seen to do either on a desktop nobody is sitting at
            Row.Text("menucursor", (o, v) =>
            {
                string[] parts = v.Split(':', 3);
                int steps = 0;
                if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at) && at >= 0f
                    && (parts.Length < 2 || int.TryParse(parts[1], out steps)) && steps >= 0)
                {
                    o.MenuCursorAt = at;
                    o.MenuCursorSteps = steps;
                    o.MenuCursorPresses = parts.Length > 2 ? parts[2] : null;
                }
                else Console.WriteLine($"[cursor] Testing: 'menucursor={v}' dropped, expected <seconds>[:<steps>[:<presses>]]");
            }),
            //"capture=<folder>" films the run (#946): the frames of a window of game time as numbered PNGs, on a clock that steps a
            //fixed amount a frame, with no HUD. "capturefps=", "capturefrom=" and "captureseconds=" say how fast, from when and for
            //how long; "campos=", "camtarget=" and "fov=" or "campath=" state the lens; "capturedemo" lets the benchmark's gun play
            Row.Text("capture", (o, v) => o.CaptureDirectory = v, v => !string.IsNullOrWhiteSpace(v)),
            Row.Int("capturefps", (o, v) => o.CaptureFps = v, v => v >= Capture.CapturePlan.MIN_FPS && v <= Capture.CapturePlan.MAX_FPS),
            Row.Float("capturefrom", (o, v) => o.CaptureFrom = v, v => v >= 0f && v <= Capture.CapturePlan.MAX_SECONDS),
            Row.Float("captureseconds", (o, v) => o.CaptureSeconds = v, v => v >= 0f && v <= Capture.CapturePlan.MAX_SECONDS),
            Row.Value<Microsoft.Xna.Framework.Vector3>("campos", Capture.CaptureCamera.TryParseVector, (o, v) => o.CamPos = v),
            Row.Value<Microsoft.Xna.Framework.Vector3>("camtarget", Capture.CaptureCamera.TryParseVector, (o, v) => o.CamTarget = v),
            Row.Float("fov", (o, v) => o.CamFov = v, v => v > 1f && v < 170f),
            Row.Text("campath", (o, v) => o.CamPath = v, v => !string.IsNullOrWhiteSpace(v)),
            Row.Flag("captureshake", o => o.CaptureShake = true),
            Row.Flag("captureaim", o => o.CaptureAim = true),
            Row.Flag("capturedemo", o => o.CaptureDemo = true),
            Row.Flag("capturedemonocuts", o => { o.CaptureDemo = true; o.CaptureDemoNoCuts = true; }),
            //"capturesize=3840x2160" films at that size whatever the window is (#1177); "capturehud" keeps the HUD of play in the picture
            Row.Text("capturesize", (o, v) => o.CaptureSize = v),
            Row.Flag("capturehud", o => o.CaptureHud = true),
            //"capturehudawards" is capturehud with the awards and the crosshair alone (#1178) - see the property's own note
            Row.Flag("capturehudawards", o => { o.CaptureHud = true; o.CaptureHudAwardsOnly = true; }),
            //"capturesplash" films the 2D logo first; "captureaudio" writes the game's own sound beside the frames (#1179)
            Row.Flag("capturesplash", o => o.CaptureSplash = true),
            Row.Flag("captureaudio", o => o.CaptureAudio = true),
        ];

        private static bool TryParseSkyDome(string text, out byte dome) =>
            byte.TryParse(text, out dome) && dome >= 1 && dome <= BS3DGame.SKY_DOME_COUNT;

        private static bool TryParsePressure(string text, out (int Shots, int CeilingStep) pressure)
        {
            pressure = default;
            string[] parts = text.Split(',');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int shots) || !int.TryParse(parts[1], out int step) || shots < 1 || step < 0) return false;
            pressure = (shots, step);
            return true;
        }

        private static bool TryParseQuality(string text, out QualityLevel quality) =>
            Enum.TryParse(text, ignoreCase: true, out quality) && Enum.IsDefined(quality);

        private static void ApplyBoard(LaunchOptions options, string value)
        {
            string[] parts = value.Split(':');
            if (int.TryParse(parts[0], out int board)) options.Board = board;
            if (parts.Length > 1 && int.TryParse(parts[1], out int page) && page > 0) options.BoardPage = page;
        }

        /// <summary>A parse the way the framework's own <c>TryParse</c> methods are shaped.</summary>
        private delegate bool ValueParser<T>(string text, out T value);

        /// <summary>What an argument's value is read as. <c>Flag</c> is the one kind that takes no value.</summary>
        private enum Kind
        {
            /// <summary>The bare word, compared whole.</summary>
            Flag,
            /// <summary><c>int.TryParse</c> in the current culture, as every integer argument always was.</summary>
            Int,
            /// <summary><c>float.TryParse</c> in the invariant culture, so a decimal point is always a point.</summary>
            Float,
            /// <summary>The value as written, empty included.</summary>
            Text,
            /// <summary>A lenient list of seconds, <see cref="ScreenshotWriter.ParseSeconds"/>'s.</summary>
            List,
            /// <summary>A named value parsed by the type that owns the spellings (a scene, a dome, a tier, a style).</summary>
            Value,
        }

        /// <summary>
        /// One argument: its name, its kind, and what taking it does. <see cref="TryApply"/> answers whether the
        /// argument was this row's AND its value was accepted; only then has anything been set.
        /// </summary>
        private sealed class Row
        {
            private readonly string _name;
            private readonly string _prefix;
            private readonly Kind _kind;
            private readonly Func<LaunchOptions, string, bool> _apply;

            private Row(string name, Kind kind, Func<LaunchOptions, string, bool> apply)
            {
                _name = name;
                _prefix = name + "=";
                _kind = kind;
                _apply = apply;
            }

            /// <summary>Whether this row is a bare word, taking no value.</summary>
            internal bool IsFlag => _kind == Kind.Flag;

            /// <summary>Whether <paramref name="name"/> is this row's spelling, whatever followed it.</summary>
            internal bool IsNamed(string name) => string.Equals(name, _name, StringComparison.OrdinalIgnoreCase);

            internal bool TryApply(LaunchOptions options, string arg)
            {
                if (_kind == Kind.Flag)
                    return string.Equals(arg, _name, StringComparison.OrdinalIgnoreCase) && _apply(options, null);

                return arg.StartsWith(_prefix, StringComparison.OrdinalIgnoreCase)
                    && _apply(options, arg.Substring(_prefix.Length));
            }

            internal string Name => _name;

            internal static Row Flag(string name, Action<LaunchOptions> set) =>
                new(name, Kind.Flag, (o, _) => { set(o); return true; });

            internal static Row Int(string name, Action<LaunchOptions, int> set, Func<int, bool> accept = null) =>
                new(name, Kind.Int, (o, text) =>
                {
                    if (!int.TryParse(text, out int value) || (accept != null && !accept(value))) return false;
                    set(o, value);
                    return true;
                });

            internal static Row Float(string name, Action<LaunchOptions, float> set, Func<float, bool> accept = null) =>
                new(name, Kind.Float, (o, text) =>
                {
                    if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                        || (accept != null && !accept(value))) return false;
                    set(o, value);
                    return true;
                });

            internal static Row Text(string name, Action<LaunchOptions, string> set, Func<string, bool> accept = null) =>
                new(name, Kind.Text, (o, text) =>
                {
                    if (accept != null && !accept(text)) return false;
                    set(o, text);
                    return true;
                });

            internal static Row List(string name, Action<LaunchOptions, float[]> set) =>
                new(name, Kind.List, (o, text) => { set(o, ScreenshotWriter.ParseSeconds(text)); return true; });

            internal static Row Value<T>(string name, ValueParser<T> parse, Action<LaunchOptions, T> set) =>
                new(name, Kind.Value, (o, text) =>
                {
                    if (!parse(text, out T value)) return false;
                    set(o, value);
                    return true;
                });
        }

        #endregion
    }
}
