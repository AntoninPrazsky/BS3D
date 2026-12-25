using BS3D.Audio;
using BS3D.Effects;
using BS3D.Loading;
using BS3D.Online;
using BS3D.Platform;
using BS3D.Screens;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Myra;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Scoring;
using Prazsky.Core;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using Prazsky.Core.Screens;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HorizontalAlignment = Myra.Graphics2D.UI.HorizontalAlignment;
using Label = Myra.Graphics2D.UI.Label;

namespace BS3D
{
    /// <summary>
    /// The <b>host</b> — what outlives a session (#65). It owns the window and the device, the content, the
    /// shared setting the menus and the game both stand in (the sky, the scene backdrops, the city, the
    /// island and its drain), the linear-radiance render pipeline, the screen stack and the Myra desktop the
    /// menu pages share. The game itself — the simulation, the cluster, the gun, the shot, the HUD — is
    /// <see cref="GameplayScreen"/>, a screen on that same stack; a pause is a page pushed over it.
    /// <para>
    /// The frame is not "draw the screens back to front" naively: the pipeline binds an HDR target, draws
    /// the world into it and resolves once, and gameplay draws in slots <i>inside</i> that sequence. So the
    /// screens own the frame and the host owns the pieces — <see cref="BeginSceneDraw"/>,
    /// <see cref="DrawSettingGlass"/> and <see cref="FinishSceneDraw"/> are the setting's slices, and each
    /// bottom screen (the backdrop, or the gameplay screen) runs the sequence with its own work in the gaps.
    /// </para>
    /// <para>
    /// <b>Partial across five files</b> since #71, along the seams the responsibilities already had. This one
    /// is the host as a host: the fields it does not share, the constructor, <see cref="Initialize"/>,
    /// <see cref="LoadContent"/>, <see cref="Update"/>, <see cref="Draw"/>, <see cref="UnloadContent"/>, the
    /// level set and the session's place on the stack. <c>.Scene.cs</c> has the setting and the frame's
    /// slices, <c>.Menu.cs</c> the Myra front end and everything a page may ask of the host,
    /// <c>.Quality.cs</c> the adaptive probe, <c>.Settings.cs</c> the verbs a settings row invokes.
    /// <see cref="LoadContent"/> stays whole and stays here: it is one ordered startup script whose order is
    /// load-bearing (the scene before the startup dome before the quality tier, the menu last), and this is
    /// the one place that order can be read. Partials hide coupling rather than removing it — the fan-out
    /// through <c>_settingsPage.Refresh()</c>, the three writers of <see cref="Game.IsMouseVisible"/>, the
    /// input snapshots the menu and the play loop share — so this is staging for extractions, not a
    /// substitute for them.
    /// </para>
    /// </summary>
    public partial class BS3DGame : Microsoft.Xna.Framework.Game
    {
        #region The frame

        //The windowed default is 16:9, the narrowest aspect the game targets, so what is framed in a window
        //is the tightest case and a wider display only adds width (CreatePerspectiveFieldOfView takes the
        //vertical FOV, so this is Hor+).
        private const int WINDOW_WIDTH = 1600;
        private const int WINDOW_HEIGHT = 900;

        //The camera's whole shake, scaled off CameraShake's defaults through this one dial. The gun throws
        //itself back visibly when it fires, so the camera does not have to carry the shot's force on its
        //own — and carrying all of it read as the lens being hit rather than as a gun going off.
        private const float CAMERA_SHAKE_SCALE = 0.45f;

        private readonly GraphicsDeviceManager _graphics;

        //Whether the frame rate is left UNLIMITED. Seeded by the "nocap" launch argument — which stays, as the
        //benchmark's way of starting with the cap off without a trip through the menus — and a Settings row
        //since #124 (ToggleFpsLimit), which is why it is not readonly.
        //
        //It no longer reaches the device at all. Until #270 "capped" meant vsync, and the flag was read by
        //SynchronizeWithVerticalRetrace and by the PresentationInterval through PreparingDeviceSettings, so
        //changing it reset the device. The game now presents immediately in every mode and holds the rate in
        //FrameLimiter instead, so this flag only picks the limiter's target — see FrameLimitHz, and see
        //FrameLimiter's own doc for the measurement that moved it.
        private bool _uncappedFps;

        //A phone's FPS limit row (#1074): the display asked for its 60 Hz mode in place of its fastest. The row's second
        //state there, where Unlimited means nothing (Android presents with vsync, so a frame never passes the display's rate)
        private bool _phoneSixtyHz;

        //fpscap=N: an explicit frame limit for a measurement, overriding both the display's refresh and
        //"nocap". The Testbed has had it since #250 and the Game had not, which left the one executable that
        //can load a LEVEL measurable only flat out or by vsync, which quantized every reading to the refresh
        //over an integer. #270 is what that cost: a level reading exactly 37.5 on a 75 Hz panel says only
        //"dearer than 13.3 ms", and the whole question was HOW MUCH dearer — the answer being "not dearer at
        //all". Zero (the default) leaves the limit to the display's refresh. See FrameLimitHz.
        private readonly int _fpsCap;

        //Holds the frame rate without vsync (#270). Disposed with the game: it raises the process timer
        //resolution while it is limiting anything, and that is paired.
        private readonly FrameLimiter _frameLimiter = new();

        //Puts the frame's recorded work on the GPU before the compositor wait (see PaceFrame)
        private readonly GpuFlush _gpuFlush = new();

        //The monitor's refresh, re-read wherever the quality probe's floor is (startup and every resize, so a
        //window moved to another panel corrects itself). Zero when the adapter reports nothing sensible —
        //headless, a remote session — and unlimited is then the honest answer rather than a 0 FPS cap.
        private int _displayRefreshHz;

        /// <summary>
        /// What the limiter is asked to hold, in frames a second, or 0 for unlimited. An explicit
        /// <c>fpscap=</c> wins outright, because it is the more specific instruction and a benchmark that
        /// named a number must get that number; otherwise the Settings row decides between the display's
        /// refresh (the default) and no limit at all.
        /// </summary>
        private int FrameLimitHz =>
            //A running benchmark measures what a frame costs, not the limiter (#988)
            _benchmarking ? 0
            : _fpsCap > 0 ? _fpsCap
            : _uncappedFps ? 0
            : FrameLimiter.TargetForRefresh(_displayRefreshHz);

        //Pinned from the command line for a reproducible measurement. The scene is otherwise a different one of
        //the fifteen every launch, which makes any A/B of the frame's cost meaningless — they are nothing like
        //each other in what they cost — and two of them bring a dome of their own, so the dome has to be
        //pinnable too. Null in both means "as the game normally does it".
        private readonly SceneKind? _startupScene;
        private readonly byte? _startupSkyDome;

        //Seeded from the command line and then owned by the settings screen: supersampling resizes the scene
        //target (EnsureSceneTarget compares dimensions, so changing the factor is what recreates it) and the
        //exposure is one uniform on the tonemap. Both are the dials a weak machine and a bright monitor reach
        //for first, which is exactly why they are in the menu rather than only in argv.
        private int _supersampleFactor;

        //An explicit ssaa= from the command line, and null when nobody said. The tier owns supersampling, so
        //ApplyQuality writes the factor — and used to write it over the override on the very next line of
        //startup, because the constructor honoured ssaa= and LoadContent then applied the tier on top. That
        //made the flag the benchmark and screenshot harnesses exist to use a no-op whenever a tier was named
        //with it, and worse than a no-op: two runs differing only in ssaa= rendered identical frames and read
        //as "supersampling is free here" (#122).
        private readonly int? _supersampleOverride;

        private float _exposure;
        private bool _fullscreen;

        //The client size the window last had while windowed — what SetGraphics restores instead of the
        //windowed default (#137). Seeded with that default, which is therefore what the constructor's own
        //pass applies, before there is a window whose size could be read.
        private Point _windowedSize = new(WINDOW_WIDTH, WINDOW_HEIGHT);

        //The height the 3D is drawn at (#801), 0 for the display's own; the menus, the HUD and the cup stay the back
        //buffer's whatever it is. A back buffer smaller than the display is not to be had in borderless fullscreen on
        //either platform (MonoGame sizes it to the display), so the 3D goes into a target of its own and is scaled up.
        //render= first, then the player's stored choice, then the build's default (native; the Pi's automatic step
        //lowers it in place, see TuneQualityToFrameRate).
        private int _renderHeight;

        //Whether that height is an answer (render=, or a click on the Resolution row now or in an earlier run) rather
        //than the build's default - which is what the Pi's automatic step may move, and nothing else
        private bool _renderHeightChosen;

        //render= is used as given, so a measurement can ask for any height; a stored one is snapped to the ladder
        private readonly bool _renderHeightFromLaunch;

        //"rims=" and "ballflat" (#804), as the command line gave them: the balls' rim width on the Potato path, null for the
        //build's own, and the unlit-ball measurement. Read where the ball set is built.
        private readonly float? _launchRims;
        private readonly bool _launchBallFlat;

        //"nodropcinematic": the Drop camera row held off for this run (LaunchOptions.NoDropCinematic, #1178)
        private readonly bool _launchNoDropCinematic;

        //"wearage=": the gun's metal pinned at this age (#1253), or null for the campaign's (UpdateWearAge)
        private readonly float? _launchWearAge;

        /// <summary>"linelosshold=": how long the line loss's slowed beat holds at its slowest in this run, 0 for its own
        /// (LaunchOptions.LineLossHold, #1178, #1330).</summary>
        internal float LineLossHold { get; }

        //"colourcue=" (#737): the colour cue's switch, ColourCues.DEFAULT (each style its own figure set) unless the command
        //line asked for none or for one set. Read where the ball set is built.
        private readonly int _launchColourCue;

        //"upscale=soft" (#804): the Potato path's scale-up through the cubic B-spline instead of one bilinear tap
        private readonly bool _launchSoftUpscale;

        //The display's ladder (RenderResolution), native first: the Resolution row's rungs. Rebuilt with the render size.
        private int[] _renderLadder = [];

        //The display the ladder was built from: the back buffer in fullscreen, the desktop's mode in a window
        private Point _renderDisplay;

        //The size the 3D is drawn at this frame: the back buffer's when native, else the height at its aspect.
        //Solved by ApplyRenderResolution whenever the back buffer may have changed.
        private Point _renderSize;

        private RecoilCamera _camera;

        //Everything the game hears and the pad it shakes (#583): the effects, the music, the About page's
        //player, the scene's bed and one-shots, the rumble mixer, and the policy between them (which music the
        //moment wants, the fanfare's ducking, the gains). Built once in LoadContent; outlives every session.
        private AudioDirector _audioDirector;

        //The victory display. The frame's, not the session's: it has to go on running once the result screen
        //covers the gameplay screen, which is exactly when the player is watching it.
        private Fireworks _fireworks;

        //Which of the two a won level gets, the fireworks or the scene's own show (#1401)
        private VictoryCelebration _celebration;

        //The campaign's closing confetti (#215), on the frame for the same reason and alongside the display
        //rather than instead of it: finishing the whole set is the one ending that gets both.
        private Confetti _confetti;

        //The cup the player just won (#183). On the frame because it is drawn inside the scene's own HDR pass,
        //which is the host's; the result page owns only the decision to show one.
        private TrophyPodium _trophy;
        private WinnersPodium _winners;

        //The game's name in 3D over the front end (#248). On the host because its meshes and renderers outlive
        //every screen and because it is enrolled in the scene's light rig like the rest of the setting; the
        //backdrop screen owns only the decision to draw it, which is what keeps it to the main menu.
        private TitleWordmark _titleWordmark;

        //The command line's one-shot actions (#583): play a level, fire the celebrations, open a page at boot,
        //stage a result page, and the order and gating they run in. Stepped once a frame from Update.
        private readonly StartupScript _startupScript;

        /// <summary>
        /// The testing levers the play session is handed once, at construction (#582) — see
        /// <see cref="SessionTestOptions"/>. Kept here as well because two of them are also read outside the
        /// session: the front end's preview honours its <c>BallStyleOverride</c>, and the startup script is told
        /// its <c>StartupLevelFile</c>. Every member is at its "nobody said" value on an ordinary launch.
        /// </summary>
        internal SessionTestOptions TestOptions { get; }

        //Testing only: the "preview=" argument — which entry the FRONT END should hang instead of rolling one
        //at random. Null means the roll, which is what a player always gets. It is the same reasoning as
        //scene= and sky=: the menu's camera is now framed for the map hanging under it (#254), so two shots of
        //the front end are only comparable if they are shots of the same map.
        private readonly string _startupPreview;

        //Wall clock. Everything alive in the scene runs off it — the balls' heartbeat, the city's windows —
        //so none of it is tied to a simulation that may later be paused.
        private float _wallClock;

        private bool _wasActive = true;

        /// <summary>The one camera. The front end's backdrop orbits it; the gameplay screen poses it while playing.</summary>
        internal RecoilCamera Camera => _camera;

        /// <summary>Procedurally generated SFX, shared by the gameplay screen and the menu (<see cref="AudioDirector.Sfx"/>).</summary>
        internal ProceduralAudio Audio => _audioDirector?.Sfx;

        /// <summary>The pad's two body motors (#378), fed a <c>Kick</c> from wherever a violent moment already is.</summary>
        internal GamepadRumble Rumble => _audioDirector?.Rumble;

        /// <summary>
        /// The celebration of a won level: the fireworks, or the scene's own show where it has one (#1401). On the host rather
        /// than on the session because a cleared level puts the result screen over the session, and what the session goes on
        /// running under that page is its world alone (#241) — see <see cref="VictoryCelebration"/>.
        /// </summary>
        internal VictoryCelebration Celebration => _celebration;

        /// <summary>
        /// Celebrates a win in the scene that is drawn: <see cref="VictoryCelebration.Celebrate"/>, whose times these are.
        /// </summary>
        internal void CelebrateWin(float seconds, float delay = 0f, float openingSeconds = 0f, bool grand = false) =>
            _celebration?.Celebrate(_scene, SceneryShown, seconds, delay, openingSeconds, grand);

        /// <summary>Whether the scene that is drawn would celebrate a win itself (#1401).</summary>
        internal bool SceneCelebratesItself => _celebration?.ByTheScene(_scene, SceneryShown) == true;

        /// <summary>
        /// The campaign's closing confetti (#215). On the host for the reason <see cref="Celebration"/> is, and
        /// separate from it because the campaign's ending is a different <i>kind</i> of celebration rather than
        /// a bigger one — see <see cref="Confetti"/>.
        /// </summary>
        internal Confetti Confetti => _confetti;

        /// <summary>
        /// The trophy cup shown on the result screen (#183). On the host because it is drawn in the scene's
        /// HDR pass; the result page decides which tier and when — see <see cref="TrophyPodium"/>.
        /// </summary>
        internal TrophyPodium Trophy => _trophy;

        /// <summary>
        /// Whether the cup is drawn this frame: presented, and its result page the page on top, or a note being written about
        /// what it shows. It is a layer composited over the desktop, so a page opened over the result page (its Online Settings,
        /// #1304) had the cup standing in front of its own rows. Held, not taken away: it is where it was when the page comes back.
        /// </summary>
        private bool TrophyShown => _trophy != null && _trophy.Active
            && _screens.Active is not Screens.MenuPage or Screens.ResultPage or Screens.NotePage;

        /// <summary>
        /// The Top Players page's winners' podium (#827): the stepped podium with the result screen's gold, silver and bronze
        /// cups on it, drawn into the sharp foreground layer by the page. On the host for the cup's reasons: built with the
        /// scene's effect and lit by the rig (<c>ApplySkyLighting</c>).
        /// </summary>
        internal WinnersPodium Winners => _winners;

        /// <summary>
        /// The game's name as 3D lettering (#248). On the host because it is drawn in the scene's HDR pass and
        /// is lit by the scene's own rig; the backdrop screen decides <i>when</i>, which is while the page on top
        /// asks for it (<c>MenuPage.WordmarkPresence</c>: the main menu, Extras, the splash as it leaves) — see
        /// <see cref="TitleWordmark"/>.
        /// </summary>
        internal TitleWordmark TitleWordmark => _titleWordmark;

        /// <summary>
        /// The game's 2D logo (#454), the picture the game opens on — premultiplied by the content pipeline,
        /// which is what the overlay batch's blend expects. Drawn by <see cref="Screens.SplashPage"/> alone;
        /// on the host because content is loaded in one place and handed out, like the fonts.
        /// </summary>
        internal Texture2D Logo => _logo;

        /// <summary>MonoGame's and BepuPhysics' logos (#951), for About's Built on page; premultiplied and mipmapped.</summary>
        internal Texture2D MonoGameLogo => _monoGameLogo;
        internal Texture2D BepuLogo => _bepuLogo;

        /// <summary>
        /// The one white texel the host stretches its full-frame quads from: the scrim under a page that dims
        /// a stopped game (#114), and the black the intro opens on (#454).
        /// </summary>
        internal Texture2D Texel => _scrimTexel;

        /// <summary>The music: generated loops for the levels and the menu (#443), and the procedural fanfares.</summary>
        internal GameMusic Music => _audioDirector?.Music;

        /// <summary>The About page's player of the original procedural score (#443).</summary>
        internal ProceduralJukebox Jukebox => _audioDirector?.Jukebox;

        /// <summary>The Jukebox page's player of the game's recordings (#704).</summary>
        internal RecordingPlayer Recordings => _audioDirector?.Recordings;

        /// <summary>The online score boards (#546): what the result, board, settings and About pages read and ask of them.</summary>
        internal OnlineSession Online => _online;

        /// <summary>The play counts (#709): what the gameplay screen tells when an attempt starts, ends, is left or skipped.</summary>
        internal PlayStatsSession Stats => _playStats;

        /// <summary>The wall clock everything alive runs off, paused or not.</summary>
        internal float WallClock => _wallClock;

        /// <summary>
        /// Whether edge-driven input (presses, clicks) may act this frame. False for one frame after focus
        /// returns: the very click that refocuses a windowed game would otherwise read as a fresh press
        /// against a stale "released" state and fire an unintended shot, since input is not sampled while
        /// inactive. Computed once per <see cref="Update"/> and read by whichever screen is running.
        /// </summary>
        internal bool EdgeInputAllowed { get; private set; }

        /// <summary>
        /// Whether losing the window's focus pauses a level in progress (#355). <b>True for a player</b>, whose
        /// level otherwise goes on being played by nobody: the cluster settles and sways, the step the last
        /// shot earned slides down, and the loss check counts its grace on the wall clock — so the level can be
        /// lost to a window nobody is looking at. See the branch in <c>GameplayScreen.Update</c> for which of
        /// those actually runs, which is not what the report assumed.
        /// <para>
        /// <b>False for a scripted run</b>, and there are two ways to say so. <c>nofocuspause</c> says it
        /// outright, and <c>shot=</c> implies it: a capture schedule exists to photograph a particular frame at
        /// a particular second, and a run that quietly put the pause page up would hand back a picture of the
        /// pause page instead — silently, and looking exactly like a finding. That harness is also the one
        /// documented to run on a <b>locked desktop</b> (#191), where what <c>IsActive</c> reports has never
        /// been measured. Implying it there rather than measuring it is deliberate: it costs nothing, and it
        /// makes the answer to that question irrelevant to the one thing it could break.
        /// </para>
        /// <para>
        /// It does not reach the front end, which is a decision rather than an omission: the orbiting camera,
        /// the music and the hanging preview cluster are the game <i>idling</i>, and there is nothing there to
        /// lose. Only <c>GameplayScreen</c> reads this.
        /// </para>
        /// </summary>
        internal bool PauseOnFocusLoss { get; }

        /// <summary>
        /// Testing only: the <c>splashshot=</c> argument's moments of the intro (#1105), seconds of
        /// <see cref="SplashPage"/>'s own clock at which it holds its age for one frame and saves it. Empty when absent.
        /// </summary>
        internal IReadOnlyList<float> SplashShotSeconds { get; }

        /// <summary>
        /// Testing only: the <c>loadingshot=</c> argument's moments of the startup's load (#1329), seconds into it at which
        /// <see cref="LoadingScreen"/> saves the frame it draws. Empty when absent.
        /// </summary>
        internal IReadOnlyList<float> LoadingShotSeconds { get; }

        /// <summary>
        /// Whether Myra may be fed mouse input this frame. Cleared whenever the top screen changes and set again
        /// once the left button is seen released, so a page cannot be clicked by a button that was already down
        /// when it arrived — the menu's counterpart to <see cref="EdgeInputAllowed"/>, and needed for the same
        /// reason by a different route: Myra holds its own previous-state and only sees input while a page is up,
        /// so its idea of "released" can be arbitrarily old. Keyboard and pad navigation are deliberately not
        /// gated on it, so a page under a held button is still operable, just not clickable.
        /// </summary>
        private bool _menuClickArmed = true;

        //What the flag above is watching for a change of. Held rather than compared against a screen count, so a
        //pop straight into a different page of the same depth is still a change.
        private Screen _lastActiveScreen;

        //Whether the last frame drew the active page standing aside (#861), so the frame it comes back on can disarm the click
        private bool _menuWasAside;

        #endregion

        #region The overlay (display space, after the resolve)

        //FPS. A DrawableGameComponent, so the component list draws it in base.Draw — last of everything, in
        //display space, with its own SpriteBatch. F10 hides it (it was F12, which the screenshot took in #191;
        //the Testbed's own text overlay is still on F12).
        private InfoRenderer _info;

        //A run that said "nofps": the overlay starts hidden whatever the settings file says, and the file is
        //not touched (#452). This is the run's instruction only — F10 and the settings row still own it from
        //here, so a capture run that later wants the readout can still ask for it.
        private bool _noFpsOverlay;

        //A run that said "nosplash" (#621): the stack is built with the main menu where the intro would stand,
        //whatever the settings file's "Intro logo" row says, and the file is not touched. Read once, by BuildMenu.
        private readonly bool _noSplash;

        //The first-launch nickname question (#763): the two levers a run can give it (nickprompt asks in a scripted run
        //too, nointernet makes the connection check answer no), and whether the question has been decided this run -
        //once, the first time the front end stands on its own. See AskForNicknameOnce.
        private readonly bool _nickPrompt, _noInternet;
        private bool _nicknameDecided;

        //The first-launch note (#1083, every build since #1255): the welcome lever that puts it up on any run, and whether it
        //has been decided this run - once, the first time the front end stands on its own, before the nickname question.
        //See ShowWelcomeOnce.
        private readonly bool _welcomeForced;
        private bool _welcomeDecided;

        //One SpriteBatch for everything drawn over the resolve: the gameplay screen's HUD and its crosshair
        //both go into this one. The white texel that used to sit beside it went with the crosshair in #76 —
        //Prazsky.Core.Render.Crosshair makes its own, and it was the texel's only consumer, so the host no
        //longer holds a texture for a mark it does not draw.
        private SpriteBatch _spriteBatch;

        internal SpriteBatch OverlayBatch => _spriteBatch;

        #endregion

        #region Post-processing (linear radiance in, sRGB out — the shared pipeline, #74)

        //The HDR scene target, the bloom pyramid, the tonemap resolve and every cached parameter live in
        //Prazsky.Core.Render.PostProcessPipeline now — one copy for all three executables. What stays here
        //is what is this executable's to decide: the look figures below and the Settings toggles that write
        //them. The underwater amount used to be here too, as this file's own arithmetic; it is
        //SceneRenderer.LensSubmergedAmount since #159, because the ball shader's submerge fade is released by
        //the same figure and two effects that hand over cannot read two copies of one expression.
        private PostProcessPipeline _pipeline;

        private EffectParameter _skyCameraPositionParam;

        private static readonly float GLARE_THRESHOLD = 0.55f;

        //Peak red/blue channel displacement at the frame CORNERS, as a fraction of the frame (the shader
        //grows it quadratically from zero at the centre, so the cluster and the gun stay registered and
        //only the periphery fringes). Off in Settings sets the uniform to 0, which also skips the shader's
        //whole branch.
        //
        //THIS NUMBER HAS BEEN ROUND THE HOUSES. It shipped at 0.0016 - under two corner pixels - and was
        //raised to 0.004 because nobody ever noticed it, which defeats a taste effect with its own Settings
        //row. At 0.004 it was noticed for the wrong reason: a ~5 px corner shift, with the red-to-blue split
        //twice that, tears any line thinner than a pixel into three separate coloured copies, and the island
        //cap's slab joints are a whole regular FIELD of such lines. That is what #126 was filed about.
        //
        //So it is back near the figure that was once called invisible - but the effect it drives is not the
        //same one. Tonemap.fx samples the spectrum across the shift now instead of taking one point per
        //channel, so green is averaged over the whole span and the red and blue lobes land at two thirds of
        //it: a soft colour wash at the periphery rather than three thin copies. Measured by eye on the
        //island's joints from a fixed camera: clean at 0.0015, fringing again at 0.002, and at 0.004 the
        //spectral version is still much too strong. What was NOT measured is the other half of the old
        //argument - whether this now reads at a glance the way 0.0016 failed to - so if it wants to be
        //louder, this constant is the dial and the joints are what to check it against.
        private static readonly float CHROMATIC_ABERRATION = 0.0015f;

        //Peak film-grain modulation at 50% grey, as a fraction of the display value. The shader weights
        //the grain by 4*luma*(1-luma), so it peaks in the mid-tones — about ±12/255 at its strongest
        //here (raised from 0.05, which was invisible at arm's length) — and vanishes into both black
        //and white: texture on the print, never sensor noise. One monochrome grain per OUTPUT pixel,
        //re-rolled every frame, applied after the tonemap curve. Off in Settings sets the uniform to 0,
        //which skips the shader's branch.
        private static readonly float FILM_GRAIN = 0.10f;

        //The aberration, the grain, the motion blur (#402), the drop cinematic (#290) and the tutorial (#189)
        //are the player's taste toggles and are read straight off _effective since #583 — see EffectiveSettings.
        //The drop cinematic is the one among them about PLAY rather than the picture: off changes nothing about
        //the drop itself, it only leaves the lens where it was. The tutorial flag is a preference; what has been
        //TAUGHT is the save's record (PlayerProgress.Lessons), never this flag.

        //The debug unlock (#349): off at every launch and never written anywhere. It is deliberately NOT
        //persisted — a development convenience that survived a restart would eventually be left on, and the
        //one thing this must never do is make a player's own progress look further along than it is. It
        //overrides the star gate and touches PlayerProgress not at all, so turning it back off restores the
        //real state exactly. Never true in a release build (#854): the row is not drawn there and ToggleUnlockAll
        //refuses, so a shipped campaign cannot be opened through it.
        private bool _unlockAll;

        //Far lower than the streak star's 0.9: the pyramid ACCUMULATES on the way up, so the head carries
        //its own halo plus every wider level's, and the same subjective glow needs a fraction of the gain.
        //0.5 until #565, which found the pyramid had never accumulated at all; 0.1 keeps the glow's energy.
        private static readonly float GLARE_INTENSITY = 0.1f;

        #endregion

        #region Balls (the render set; the balls themselves are the session's)

        //Everything it takes to draw a ball is BallRenderSet's since #76: the three procedural sphere LODs and
        //the distances they are picked by, the three renderers built on them, every figure of the look (the
        //albedo, the five-gore beach pattern, the emission and translucency, the heartbeat's rate, depth,
        //direction and wavelength, the ripple's strength) and the (type × LOD) instance buckets each of which
        //becomes one instanced draw call. It stood here, in the Testbed's LoadContent and in the map editor,
        //with the bucket bookkeeping written a fourth time inside the session's own collect walk. Every one of
        //those figures kept its value and its reasoning; the pulse depth is now picked BY the ripple flag,
        //which is what keeps the breath from being left loud enough to drown the wave out.
        private BallRenderSet _balls;

        /// <summary>
        /// The ball meshes, renderers and instance buckets — content, like the barrel, so it is built once with
        /// the device up and outlives every session. The session opens one frame of collection on it per draw
        /// (<see cref="BallRenderSet.BeginFrame"/>) and hands it every ball there is.
        /// </summary>
        internal BallRenderSet Balls => _balls;

        #endregion

        #region The gun's hardware (the barrel; the gun's pose and magazine are the session's)

        //The procedural barrel and the renderer that draws it, with every figure the tube is cut to — all of it
        //CannonRig's since #76, shared with the Testbed. It outlives a session because it is content: the mesh
        //and the instance buffer are built once with the device up and disposed on the way out.
        private CannonRig _cannonRig;

        /// <summary>The barrel, for the session to draw with its own pose and to size the queue's place in the
        /// bore off (<see cref="CannonRig.PivotToFrontBall"/>).</summary>
        internal CannonRig CannonRig => _cannonRig;

        /// <summary>
        /// Whether today is the game's birthday (#230's calendar surprise): the anniversary of the repository's first
        /// commit, 30 December 2019. Decided once at startup, so a run that crosses midnight keeps the day it
        /// started with. Nothing about play reads it — only the party hat, the front end's dancing title and the About page's
        /// rainbow spectrum (#764).
        /// </summary>
        internal bool Birthday { get; }

        private static bool IsBirthday(DateTime now) => now.Month == 12 && now.Day == 30;

        //The gun's hat: on the birthday, and — since #230's code-word egg — for a player whose nickname is one of Nickname's
        //secret words; null otherwise. Built on the first frame it is wanted rather than at start-up, because a nickname is
        //typed while the game runs, and taken off the gun again when the name is changed to something else (the mesh is
        //kept, so putting it back costs nothing).
        private PartyHat _partyHat;
        private string _nicknameChecked;
        private bool _secretHat;

        internal PartyHat PartyHat
        {
            get
            {
                //One string comparison per CHANGE of nickname, not per frame: the reference is what changes
                string nickname = Online.Nickname;
                if (!ReferenceEquals(nickname, _nicknameChecked))
                {
                    _nicknameChecked = nickname;
                    _secretHat = Nickname.IsSecretWord(nickname);
                }

                if (!Birthday && !_secretHat) return null;

                if (_partyHat != null) return _partyHat;

                //Built on a frame the scene's ApplySkyLighting has long since run on, so nothing would hand it the
                //dome's rig until the next scene or dome change and it would draw under the library's default one
                //(white sky and ground, no linear rig) beside a gun lit by the dome. Hand it the current rig now; it
                //is enrolled in SkyLitRenderers, so every later re-application reaches it.
                _partyHat = new PartyHat(GraphicsDevice, _instancingEffect, _cannonRig);
                foreach (InstancedModelRenderer renderer in _partyHat.Renderers) _rig.ApplyTo(renderer);

                return _partyHat;
            }
        }

        #endregion

        #region Levels

        /// <summary>
        /// The levels and the order they are played in, read from <c>Levels/Levels.json</c> beside the exe.
        /// Null when no set could be read at all, which is the one case the procedural fallback covers.
        /// </summary>
        private LevelSet _levelSet;

        /// <summary>
        /// The player's bests over the set — the stars and scores unlocks are gated on (#92, #111). Loaded
        /// beside the set and null exactly when the set is: progress measures a campaign, and the fallback
        /// pyramid is not one.
        /// </summary>
        private PlayerProgress _progress;

        /// <summary>
        /// The player's own answers (#354), read in the constructor and written back by the settings verbs
        /// alone. <b>It is not a mirror of the game's state and must not become one</b>: the run fields a
        /// command-line pin can change (the exposure, the tier, fullscreen, the cap) are what this run is doing,
        /// and this is what the player clicked — which is why a benchmark run's <c>quality=</c> cannot leak into
        /// the file by clicking some other row. Never null; a missing or unreadable file is the defaults.
        /// </summary>
        private readonly GameSettings _settings;

        /// <summary>
        /// The eleven rows that are only the player's answer, read through to <see cref="_settings"/> with the run's
        /// <c>mute</c> laid over the master (#583) — the one copy of each, where there used to be a field beside
        /// the file's value. See <see cref="EffectiveSettings"/>.
        /// </summary>
        private readonly EffectiveSettings _effective;

        /// <summary>The online score boards (#546, #548) — the client, the identity and what the pages read of them (#583).</summary>
        private readonly OnlineSession _online;

        /// <summary>The play counts (#709): <c>Stats.json</c>, and the anonymous batches the online client sends while it is on.</summary>
        private readonly PlayStatsSession _playStats;

        internal const string LEVELS_DIRECTORY = "Levels";

        /// <summary>The set the session installs its levels from. Null when none could be read.</summary>
        internal LevelSet LevelSet => _levelSet;

        #endregion

        #region The in-play HUD's fonts

        //The HUD is the GameplayScreen's, but its type is the frame's — the same display face the menu's own
        //loud type is set in, resolved per viewport height exactly as the menu's sizes are. Separate from EnsureMenuLayout,
        //which only runs while a menu is up, and quantized the same way so a window being dragged does not
        //ask the font system for a new atlas every frame.
        //Authored large on purpose. A HUD in a game is not a data readout — the score and the ball count are
        //two of the three things the player is actually tracking, and they have to land at a glance while the
        //eye is in the middle of the frame on the cluster; the corners are empty in both poses, so size costs
        //nothing here. HUD_FONT_SCORE leaves headroom for the pulse: the score is pivoted on its vertical
        //centre at HUD_MARGIN + height/2, so at PlayHud's clamped pulse ceiling it must still clear the frame.
        internal const int HUD_FONT_SCORE = 140;
        internal const int HUD_FONT_LABEL = 76;

        //THE AWARDS' TYPE IS A LADDER, not a size (#846). An award zooms from near nothing to as much as AwardZoom.LARGEST
        //times the score and lands at half of it, so no one rasterised size can draw it: a glyph stretched past its
        //raster goes soft, and one shrunk more than about twice its size by the linear sampler (the atlas has no mips)
        //shimmers. PlayHud.AwardFace draws each frame's size from the smallest of these faces at least as big: the
        //label (76), this (112), the tutorial card's line (200), HUD_FONT_POPUP_LARGE and the peak, all one display face,
        //no two rungs further apart than 1.8 times. 112 is the old popup's own figure, and still the snoring gun's.
        internal const int HUD_FONT_POPUP = 112;

        //The rung between the card's line and the peak, about half way by ratio: a bare match's whole read (1.5 scores,
        //210 units) is drawn from here, where the peak's face would shrink it two and a half times
        internal const int HUD_FONT_POPUP_LARGE = 320;

        //The top of the zoom's overshoot (AwardZoom.LARGEST), so the biggest award is drawn at its raster and never past it
        internal const int HUD_FONT_POPUP_PEAK = (int)(AwardZoom.LARGEST * HUD_FONT_SCORE) + 1;

        //The tutorial's card (#189): its line, the smaller line under it, and the prompt font's keycaps beside
        //them. **The loudest standing type in the game, over the score itself (#461)** (only an award's zoom, #846, is
        //bigger, and only for its read), and the ladder here has now been climbed twice: 88 photographed as an
        //overlay label at a 900p client (37 px of type over a cluster the eye is on), 112 was chosen to sit
        //BETWEEN the score (140) and the label (76) — "louder than a caption and quieter than the number" —
        //and the owner played that and reported it still far too small.
        //
        //The reasoning that produced 112 was the HUD's, and it was the wrong brief: it sized the card like a
        //READOUT, ranking it against the score and the label. It is not one. The score is a number a player
        //glances at, and it is on screen for the whole level; the card is the one piece of text a new player
        //MUST read, it is up for a few seconds, and it appears on the levels where the eye is least able to
        //leave the cluster. So it outranks the number rather than sitting under it: 200 against the score's
        //140, which is 83 px of caption at a 900p client and 148 at the owner's 3840×1600 panel.
        //
        //The detail line is 120 — bigger than the whole card's old CAPTION — and keeps its own rank under the
        //line it explains. The keycap is its own figure rather than the caption's, because PromptFont draws a
        //key as a rounded square filling its em while a line of Anton stands well short of its em; 228 holds
        //the 128:112 relation the first cut was looked at and settled on, so the key and the words still read
        //as one line.
        //
        //What this size costs is width, and PlayHud.DrawTutorial is where that is paid: the widest card
        //measures 2552 design units at these sizes (the pad's "Hold the left trigger to look down the barrel")
        //against a strip of about 3020 between the two top corners at 16:9, so nothing wraps — and the card is
        //scaled to the strip if a narrower window or a longer string would ever reach the score.
        internal const int HUD_FONT_TUTORIAL = 200;
        private const int HUD_FONT_TUTORIAL_DETAIL = 120;
        private const int HUD_FONT_PROMPT = 228;

        //THE POWER-UP CHIPS' OWN PAIR (#703), a fifth smaller than the card's. The permanent chips (Prism, Cut, #213 and
        //#694) borrowed the cards' two figures above, which were sized on purpose for a line that MUST read for a few seconds
        //(#461), and a hint that stays up the whole level at that size was "far too huge" by the owner's account: a keycap
        //114 px tall at 1080p. His ruling is about 20 % smaller, "the words in step", so each is the card's figure times 0.8
        //and the key-to-caption relation the card settled on (228 : 120, the keycap filling its em where the display face
        //stands short of one) is kept: 182 : 96 is 1.90 against 1.90. The cards keep theirs.
        private const int HUD_FONT_CHIP_DETAIL = 96;
        private const int HUD_FONT_CHIP_PROMPT = 182;

        //The balls-left alarm's first step, which used to be a heavier weight and cannot be: the display face
        //has ONE weight, so a bold slot would resolve to the very same glyphs and the step would vanish in
        //silence — a documented escalation quietly reduced from three steps to two. It is a size step instead.
        //Kept modest: it has to read as the number leaning in, not as a second number, and the count is
        //pivoted on its bottom-left corner (see PlayHud.DrawBallsLeft), so growing it cannot push it off frame
        //the way the centre-pivoted score would be.
        private const float HUD_LOW_EMPHASIS = 1.14f;

        private SpriteFontBase _hudFontScore, _hudFontLabel, _hudFontPopup, _hudFontPopupLarge, _hudFontPopupPeak;
        private SpriteFontBase _hudFontScoreLoud, _hudFontLabelLoud;
        private SpriteFontBase _hudFontTutorial, _hudFontTutorialDetail, _hudFontPrompt;
        private SpriteFontBase _hudFontChipDetail, _hudFontChipPrompt;
        private int _hudFontsForHeight = -1;

        //The HUD's own scale (#1052): the layout height's, never a menu page's fit, so a page shrinking itself to the
        //screen cannot move what play draws under it
        private float _hudScale = 1f;

        /// <summary>A 2160p design figure at the HUD's size: the viewport's, times the interface scale. Never below one pixel.</summary>
        internal int HudScaled(int designUnits) => Math.Max(1, (int)MathF.Round(designUnits * _hudScale));

        internal SpriteFontBase HudFontScore => _hudFontScore;
        internal SpriteFontBase HudFontLabel => _hudFontLabel;
        internal SpriteFontBase HudFontPopup => _hudFontPopup;

        /// <summary>The awards' upper rungs (#846): a zoomed award, and one at the top of its zoom. See <see cref="HUD_FONT_POPUP"/>.</summary>
        internal SpriteFontBase HudFontPopupLarge => _hudFontPopupLarge;
        internal SpriteFontBase HudFontPopupPeak => _hudFontPopupPeak;

        /// <summary>The balls-left readout once the budget is low — the same face a step larger. See <see cref="HUD_LOW_EMPHASIS"/>.</summary>
        internal SpriteFontBase HudFontScoreLoud => _hudFontScoreLoud;

        /// <summary>The caption under a low balls-left readout, grown to match <see cref="HudFontScoreLoud"/>.</summary>
        internal SpriteFontBase HudFontLabelLoud => _hudFontLabelLoud;

        /// <summary>The tutorial card's line, its smaller second line, and the prompt font for its keycaps (#189).</summary>
        internal SpriteFontBase HudFontTutorial => _hudFontTutorial;
        internal SpriteFontBase HudFontTutorialDetail => _hudFontTutorialDetail;
        internal SpriteFontBase HudFontPrompt => _hudFontPrompt;

        /// <summary>The power-up chips' words and keycaps (#703): the card's pair a fifth smaller, see <see cref="HUD_FONT_CHIP_DETAIL"/>.</summary>
        internal SpriteFontBase HudFontChipDetail => _hudFontChipDetail;
        internal SpriteFontBase HudFontChipPrompt => _hudFontChipPrompt;

        /// <summary>The chips' pictograms, baked once a size and kept (#1146): read ahead whenever the HUD's fonts are resolved.</summary>
        internal PictogramCache ChipPictograms => _chipPictograms;

        private readonly PictogramCache _chipPictograms;

        /// <summary>
        /// Resolves the HUD's fonts for the viewport they are about to be drawn into. Called by the gameplay
        /// screen at the top of its HUD pass, and ahead of play by the load and the menu (#1146), so that each new size
        /// starts the chips' pictograms for it on a worker (<see cref="PictogramCache.Prefetch"/>) before a level needs them.
        /// </summary>
        internal void EnsureHudFonts()
        {
            int height = MenuLayoutHeight;
            int quantized = height / MENU_REBUILD_QUANTUM;
            if (quantized == _hudFontsForHeight) return;

            _hudFontsForHeight = quantized;
            _hudScale = height / (float)MENU_DESIGN_HEIGHT;

            _hudFontScore = _menuFontSystemDisplay.GetFont(HudScaled(HUD_FONT_SCORE));
            _hudFontLabel = _menuFontSystemDisplay.GetFont(HudScaled(HUD_FONT_LABEL));
            _hudFontPopup = _menuFontSystemDisplay.GetFont(HudScaled(HUD_FONT_POPUP));
            _hudFontPopupLarge = _menuFontSystemDisplay.GetFont(HudScaled(HUD_FONT_POPUP_LARGE));
            _hudFontPopupPeak = _menuFontSystemDisplay.GetFont(HudScaled(HUD_FONT_POPUP_PEAK));
            _hudFontScoreLoud = _menuFontSystemDisplay.GetFont(HudScaled((int)(HUD_FONT_SCORE * HUD_LOW_EMPHASIS)));
            _hudFontLabelLoud = _menuFontSystemDisplay.GetFont(HudScaled((int)(HUD_FONT_LABEL * HUD_LOW_EMPHASIS)));
            _hudFontTutorial = _menuFontSystemDisplay.GetFont(HudScaled(HUD_FONT_TUTORIAL));
            _hudFontTutorialDetail = _menuFontSystemDisplay.GetFont(HudScaled(HUD_FONT_TUTORIAL_DETAIL));
            _hudFontPrompt = _menuFontSystemPrompt.GetFont(HudScaled(HUD_FONT_PROMPT));
            _hudFontChipDetail = _menuFontSystemDisplay.GetFont(HudScaled(HUD_FONT_CHIP_DETAIL));
            _hudFontChipPrompt = _menuFontSystemPrompt.GetFont(HudScaled(HUD_FONT_CHIP_PROMPT));

            _chipPictograms.Prefetch(Screens.PlayHud.ChipPictogramKey(this));
        }

        #endregion

        #region Shared input state (menu ⇄ play handover)

        //One set of previous-frame snapshots for BOTH the menu chrome and the gameplay screen, and that is
        //load-bearing: the Escape that paused the game is still down on the first menu frame and must not be
        //seen as a second press by the menu, and the Escape that resumed it must likewise not be seen again
        //by the play loop. Two separate snapshots would each see the other's press as fresh — pause and
        //instant resume, forever.
        //The one white texel the host's scrim is stretched from (#114). The host used to keep one for the
        //crosshair and retired it when the shared Crosshair brought its own; this is its return, for the one
        //quad Myra may not draw — see the scrim block in Draw.
        private Texture2D _scrimTexel;

        //The 2D logo (#454), content-managed like the effects: it is unloaded with the rest of the content
        private Texture2D _logo, _monoGameLogo, _bepuLogo;

        private KeyboardState _previousKeyboard;
        private GamePadState _previousPad;

        //The wheel's own running total (#517): MouseState.ScrollWheelValue is cumulative, not a delta, so the
        //edge is this minus the reading a frame ago - the same shape IsKeyEdge reads off _previousKeyboard.
        private int _previousScrollWheelValue;

        internal KeyboardState PreviousKeyboard
        {
            get => _previousKeyboard;
            set => _previousKeyboard = value;
        }

        //Whether the last frame was play as the rumble counts it — see the silence in Update (#800)
        private bool _rumbleWasInPlay;

        internal GamePadState PreviousPad
        {
            get => _previousPad;
            set => _previousPad = value;
        }

        /// <summary>A key pressed this frame that was not pressed last frame.</summary>
        internal bool IsKeyEdge(KeyboardState keyboard, Keys key) =>
            keyboard.IsKeyDown(key) && !_previousKeyboard.IsKeyDown(key);

        #endregion

        /// <param name="launch">
        /// What the command line said to this run (#583). Every argument outranks the settings file at the row it
        /// names. The implications between arguments are decided here (<c>shot=</c> means <c>nofocuspause</c>)
        /// and, for the one-shot actions, in <see cref="StartupScript"/>'s constructor (<c>level=</c> means
        /// <c>play</c>, <c>lost</c> means <c>result</c>) - never by the parser.
        /// </param>
        //Whether "finsless=" names a part of the fins (#804): a measurement's switch, see LaunchOptions
        private static bool FinsLess(LaunchOptions launch, string part) =>
            launch.FinsLess != null && Array.IndexOf(launch.FinsLess.Split(','), part) >= 0;

        //"motionview=": what the motion blur's passes saw, drawn in place of the blurred frame (#1063)
        private readonly int _motionView;

        //"inches=": the screen's physical height named on the command line, 0 to ask the display (#1073, UiScale)
        private readonly float _screenInches;

        internal BS3DGame(LaunchOptions launch)
        {
            //The scene's procedural roll (see _sceneSeedOffset): rolled once per launch unless the command
            //line pins it, and printed either way - a frame of a city nobody can generate twice is a frame
            //nobody can compare against.
            _finaleMessage = launch.FinaleMessage;
            _launchWearAge = launch.WearAge;
            _motionView = launch.MotionView;
            _screenInches = launch.ScreenInches;

            _sceneSeedOffset = launch.SceneSeed ?? Random.Shared.Next();
            Console.WriteLine($"[sceneseed] {_sceneSeedOffset}"
                + (launch.SceneSeed.HasValue ? " (pinned)" : " (rolled; pin it with sceneseed=)"));

            //See PauseOnFocusLoss: a capture schedule implies the opt-out, because a shot of the pause page is
            //not the shot that was asked for.
            PauseOnFocusLoss = !launch.NoFocusPause && launch.ShotSeconds == null;
            SplashShotSeconds = launch.SplashShotSeconds ?? Array.Empty<float>();
            LoadingShotSeconds = launch.LoadingShotSeconds ?? Array.Empty<float>();

            //An UNFOCUSED window keeps its full frame rate, on the owner's ruling (2026-09-23, on #518). MonoGame
            //sleeps InactiveSleepTime before every tick while IsActive is false, and its default of 20 ms held
            //an alt-tabbed game near 50 FPS — 37.5 measured, the whole frame drawn each tick. #518 first raised
            //that to 100 ms for a player (10 FPS, a quarter of the GPU time) to spare a laptop's fan; the owner
            //wants the opposite — "we may want the full frame rate even when the window is not in the
            //foreground" — so the sleep is zero for everyone, which was already the scripted run's rule (the
            //capture harness launches the game without activating it, and shot='s seconds and logfps's readings
            //assume the level's own rate). The FrameLimiter still holds the rate at the refresh either way, so
            //an unfocused window costs exactly what a focused one does, no more.
            InactiveSleepTime = TimeSpan.Zero;

            //No longer implies uncappedFps the way the Testbed's does: since #270 the game presents
            //immediately in EVERY mode, so there is no vsync wait left for a cap to have to escape.
            _fpsCap = Math.Max(launch.FpsCap, 0);

            //The player's own answers, read before anything the command line said (#354). An argument is a
            //RUN's instruction and outranks the file at every row that has one; the file is what a row nobody
            //pinned falls back to. GameSettings carries the rule that decides what is ever written back — and
            //the reason this object is kept beside the run fields an argument can pin rather than replacing them.
            _settings = GameSettings.Load(UserData.PathTo(GameSettings.DefaultFileName));

            //The online score boards (#546), as soon as the answer to "is it on" has been read. Its worker starts
            //draining an outbox left by an earlier run straight away, off this thread.
            _online = new OnlineSession(_settings, () => _wallClock, SaveSettings, () => _settingsPage?.Refresh());

            //The play counts (#709), beside the save in the same folder, counted whether or not the boards are on; the changes
            //reach the online client, which sends them only while they are
            _playStats = new PlayStatsSession(UserData.PathTo(PlayStats.DefaultFileName), change => _online?.SubmitStats(change));

            //The notes (#813), whether or not the boards are on: sending one is its own consent. Its worker sends what an
            //earlier run left in the outbox, off this thread
            StartNotes();

            //The benchmark's results (#988), the same way: starting one is the consent, and what an earlier run left goes now
            _benchmarkResults = OnlineBenchmarks.Start(_settings, UserData.PathTo(OnlineBenchmarks.FolderName));

            //The chips' pictograms, baked once a size and kept beside the player's files (#1146); asked for in LoadContent
            _chipPictograms = new PictogramCache(UserData.PathTo(PictogramCache.FOLDER_NAME));

            //The eleven rows that are only the player's answer are read through the file from here on (#583), with
            //"mute" held over the master and "nograin" over the grain as flags and never stored — see EffectiveSettings
            _effective = new EffectiveSettings(_settings, launch.Mute, launch.NoGrain);

            //"maxdetail" (#1178): before any scene is built, since a wood's dressing is split by distance when it is
            if (launch.MaxDetail)
            {
                RenderDetail.EngageMaximum();
                Console.WriteLine("[detail] maxdetail: every distance rule draws its finest (spruces, crowns, roofs, balls)");
            }

            //Seeded BEFORE SetScene rather than applied after it, which is the opposite of what sky= does and
            //deliberately so: the scenes that state a dome of their own must still replace it, and every
            //other scene keeps it. An out-of-range dome from a hand-edited file is simply not applied.
            if (_settings.SkyDome >= 1 && _settings.SkyDome <= SKY_DOME_COUNT) _skyDome = _settings.SkyDome;

            //The session's testing levers, read once (#582); the front end's preview and the startup script
            //read two of them too
            TestOptions = SessionTestOptions.From(launch);

            _fullscreen = launch.Fullscreen ?? _settings.Fullscreen;

            //⚠ The windowed back buffer, pinned from the command line - the Testbed has had width=/height=
            //since it was the only executable anything was photographed in, and the Game silently IGNORED
            //them: a run asking for 3840x1600 came back at the default 1600x900, and the frame looks
            //perfectly plausible at the wrong size. Several issues ask for captures at the owner's own
            //panel (a HUD's type, a menu's layout) and could not have them.
            //
            //It moves the WINDOWED size only. Fullscreen is the display's - the back buffer always is, borderless
            //(#157), and only the player's Resolution row draws the 3D smaller inside it (#801, render=) - and a
            //capture argument does not get to break it.
            if (launch.WindowWidth > 0 && launch.WindowHeight > 0)
                _windowedSize = new Point(launch.WindowWidth, launch.WindowHeight);

            //A phone's desktop path draws at 1080 rows until someone chooses (#1060, PhoneTiers); the Potato path and
            //everything else at the display's own
            _renderHeight = launch.RenderHeight ?? _settings.RenderHeight ?? (PotatoPath ? 0 : PhoneTiers.DefaultRenderHeight);
            _renderHeightChosen = launch.RenderHeight.HasValue || _settings.RenderHeight.HasValue;
            _renderHeightFromLaunch = launch.RenderHeight.HasValue;
            _launchRims = launch.Rims;
            _launchNoDropCinematic = launch.NoDropCinematic;
            LineLossHold = launch.LineLossHold;
            _launchBallFlat = launch.BallFlat;
            _launchColourCue = launch.ColourCue;
            _launchSoftUpscale = string.Equals(launch.Upscale, "soft", StringComparison.OrdinalIgnoreCase);

            //The fins (#804) are built with the meshes, so the switch is thrown here, before any mesh exists: the Potato
            //path's alone, and only when asked for (the build's own width is 0: see POTATO_FIN_PIXELS)
            float fins = PotatoPath ? launch.Fins ?? POTATO_FIN_PIXELS : 0f;
            EdgeFins.Enabled = fins > 0f;
            EdgeFins.SelectOnCpu = !launch.FinsAll;
            EdgeFins.ConcaveCreases = !FinsLess(launch, "concave");
            EdgeFins.Wheels = !FinsLess(launch, "wheels");
            InstancedModelRenderer.FinDepthBias = !FinsLess(launch, "offset");
            InstancedModelRenderer.FinRampPixels = fins;
            _startupPreview = launch.Preview;
            MenuGunMode = launch.MenuGun;
            MenuGlassMode = launch.MenuGlass;

            //What one argument implies about another (level= means play, lost means result) is the script's
            _startupScript = new StartupScript(launch, TestOptions.StartupLevelFile);
            _plainCeiling = launch.PlainCeiling;
            _shotSchedule = launch.ShotSeconds;
            _noFpsOverlay = launch.NoFpsOverlay;
            _noSplash = launch.NoSplash;
            //"pad" pins the menus' prompts to the pad for the run as it pins the session's (#799); "touch" pins them to a
            //finger's, and stands in for the touch screen the monitor has not (TouchScreenPresent). A phone starts on a finger's
            //unpinned (#1181): the keyboard's Esc on Cancel before the first touch was a key it has not got
            _promptsForPad = launch.PadPrompts;
            _touchPinned = launch.TouchPrompts && !launch.PadPrompts;
            _promptsForTouch = Screens.MenuHand.StartsOnTouch(OnPhone, launch.TouchPrompts, launch.PadPrompts);
            _promptsPinned = launch.PadPrompts || launch.TouchPrompts;
            _nickPrompt = launch.NickPrompt;
            _noInternet = launch.NoInternet;
            _linksLoggedOnly = launch.LinksLoggedOnly;
            _welcomeForced = launch.Welcome;
            Birthday = launch.Birthday || IsBirthday(DateTime.Now);

            //A capture run (#946) films itself; every other run holds null here and asks it nothing
            BeginCapture(launch);

            //A tier the player chose in Settings is honoured exactly as quality= is — it is the same kind of
            //statement, made in a different place — and an argument outranks it, being this run's instruction.
            //The probe's own verdict is NOT stored (see GameSettings.Quality): it can only step a tier down,
            //so a remembered one would be a ratchet that a single unlucky measurement closed for good.
            //A build that holds one tier outranks both (#788): GamePi is Potato whatever the file or the line says, and
            //so is a Windows run started with "potato" (#808).
            QualityLevel? chosenQuality = QualityLock.Tier ?? launch.Quality ?? _settings.Quality;
            if (QualityLock.Tier is QualityLevel locked)
                Console.WriteLine($"[quality] {locked}: {QualityLock.Why}{(QualityLock.ChosenInSettings ? "" : ", locked")}");

            //The tier owns supersampling, so the tier's factor is taken first and an explicit ssaa= then
            //overrides that one entry of it — the expert override the benchmark and the screenshot harness use.
            //The rest of the tier is applied in LoadContent, once the city it also sizes exists.
            if (chosenQuality.HasValue) _quality = chosenQuality.Value;

            //No Ultra on a phone (#1060): a stored or named one is High there
            if (_quality == QualityLevel.Ultra && !PhoneTiers.OffersUltra) _quality = QualityLevel.High;
            _supersampleFactor = Math.Min(QualityPreset.Presets[(int)_quality].SupersampleFactor, PhoneTiers.MaxSupersample);

            //Kept as well as applied: the tier is applied again in LoadContent (and again on every adaptive
            //step), and each of those would otherwise put the tier's factor back over this one.
            //Not on a locked build (#788): the factor is the tier's there, and the tier is not the line's to move.
            if (launch.SupersampleFactor.HasValue && !QualityLock.Tier.HasValue)
            {
                _supersampleOverride = Math.Clamp(launch.SupersampleFactor.Value, 1, PhoneTiers.MaxSupersample);
                _supersampleFactor = _supersampleOverride.Value;
            }

            _startupScene = launch.Scene;
            _startupSkyDome = launch.SkyDome;
            _logFrameRate = launch.LogFrameRate;
            _logLens = launch.LogLens;

            //Any of these is the player's decision and settles the question for good: a named tier, a named
            //factor, or Auto quality turned off in Settings (#390) — which has to win even when no tier was ever
            //chosen, and then plays High. With none of them the adaptive path is free to measure this machine and
            //step the tier down. The distinction matters on a fullscreen switch: a player-pinned tier stays put, a
            //probe-reached one is only this machine's answer for this back-buffer size and gets re-measured (see
            //ToggleFullscreen).
            _qualityPinnedByPlayer = launch.SupersampleFactor.HasValue || chosenQuality.HasValue || !_settings.AdaptiveQuality;
            _qualitySettled = _qualityPinnedByPlayer;

            //exposure= first (a raw multiplier, which the capture contract depends on, and it may sit off the ladder), then
            //what the player set - snapped onto the brightness ladder (#711), because the file holds a multiplier an older
            //ladder wrote (0.7 0.9 1.1 1.3 1.5) or a hand edit - then the authored look
            _exposure = launch.Exposure > 0f ? launch.Exposure
                : _settings.Exposure > 0f ? BrightnessLadder.NearestExposure(_settings.Exposure)
                : PostProcessPipeline.DEFAULT_EXPOSURE;

            //No argument competes for this one, so it is only the file — but it is snapped ONTO the ladder
            //rather than taken as read (#384). A file is a text file: a hand-edited 0 would leave the mouse
            //unable to aim at all with nothing on screen to say why, and the settings row could not walk back
            //to a rung from a value that is not on one.
            _mouseSensitivity = NearestSensitivityRung(_settings.Sensitivity);
            _aimSensitivity = NearestSensitivityRung(_settings.AimSensitivity);
            _touchSensitivity = NearestSensitivityRung(_settings.TouchSensitivity);

            //A phone has no Unlimited (#1074): its row's second state is the display's 60 Hz mode, asked for here when the
            //settings say so, as MainActivity asked for the fastest before the game existed
            _uncappedFps = launch.UncappedFps ?? (_settings.UncappedFps && !PhoneTiers.Phone);
            _phoneSixtyHz = PhoneTiers.Phone && _settings.PhoneSixtyHz;
            if (_phoneSixtyHz) DisplayRefresh.AskRefresh(PhoneTiers.TARGET_FPS);

            //The 10-bit back buffer (#859): the settings' answer, or the run's ("tenbit"/"tenbit=off"), which also
            //overrides what the panel reports so the 10-bit path can be driven on an 8-bit laptop
            _tenBitWanted = launch.TenBit ?? _settings.TenBitColour;
            _tenBitForced = launch.TenBit == true;
            _ramp = launch.Ramp;
            _keyTest = launch.KeyTest;

            //The strict-driver check (#1252): which device is made is decided before it is
            AskForStrictDevice(launch.Warp, launch.D3DDebug);
            if (launch.NanCheck != null && NonFiniteCheck.TryParse(launch.NanCheck, out int nanEvery, out bool nanPlant))
                _nonFiniteCheck = new NonFiniteCheck(nanEvery, nanPlant);

            _graphics = new GraphicsDeviceManager(this);
            _graphics.PreparingDeviceSettings += Graphics_PreparingDeviceSettings;

            //A Potato run takes an effect from Content/Potato where there is one of its name (#808: PotatoContent)
            if (PotatoPath) Content = new PotatoContent(Services, Content.RootDirectory);
            Content.RootDirectory = "Content";

            Window.AllowUserResizing = true;
            Window.Title = GAME_TITLE;
            Window.ClientSizeChanged += (_, _) => OnClientSizeChanged();

            //Typed characters, for the one page that takes them (#548): the window's own text input rather than key
            //states, because it carries what the keyboard layout and a dead key composed — "ř" is one character here
            //and three keys there. Raised on this thread, from the message pump. MonoGame's Android window has no such
            //event: a phone types through the system's soft keyboard, which is #1052's to open (GameAndroid, #1048).
#if !ANDROID
            Window.TextInput += (_, e) =>
            {
                if (_screens?.Active is Screens.MenuPage { CapturesKeyboard: true } page) page.OnTextInput(e.Character);
            };
#endif

            //Before the device is made: a capture whose frames are larger than the display would otherwise take the whole screen (#1177)
            HoldCaptureWindow();

            SetGraphics();

            //What the display is and how its scale reaches the game (#825), once: whether the 3D below is the panel's own
            //pixels or a size Windows divided by the scale is on this line, not something anyone has to infer
            Console.WriteLine(DisplayLine());

            //The Raspberry Pi's tier is locked, which settles the probe at once above - unless its resolution is still the
            //build's to lower (#801), which only the device's size could say, so it is answered here
            if (CanLowerResolution) _qualitySettled = false;
            Console.WriteLine($"[resolution] {(IsResolutionAutomatic ? "Auto" : _renderHeightChosen ? "Chosen" : "Native")}: "
                + $"the 3D at {_renderSize.X}x{_renderSize.Y}{(CanLowerResolution ? $", one step to {AutoRenderHeight} rows if the refresh is not held" : "")}");
        }

        /// <summary>
        /// The run log's <c>[display]</c> line (#825): the display mode, its refresh and, where the platform has one, the
        /// scale the window is on and whether the game sees it. A DPI-unaware run is told 96 DPI on every display, so its
        /// line says what that costs instead of printing a scale that is not the panel's.
        /// </summary>
        private string DisplayLine()
        {
            DisplayMode display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            //MonoGame's Android backend reports no display mode (0x0): the window's own size is the display's there
            int width = display.Width, height = display.Height;
            if ((width <= 0 || height <= 0) && Window != null) (width, height) = (Window.ClientBounds.Width, Window.ClientBounds.Height);
            string line = $"[display] {width}x{height}{(_displayRefreshHz > 0 ? $" at {_displayRefreshHz} Hz" : "")}";
            if (!DisplayRefresh.TryGetScale(Window.Handle, out float scale, out bool aware)) return line;

            return aware
                ? line + string.Create(CultureInfo.InvariantCulture, $", scale {scale * 100f:0} % ({scale * 96f:0} DPI), DPI-aware per monitor")
                : line + ", DPI-UNAWARE: on a display scaled above 100 % Windows hands this run a smaller size and stretches its frame";
        }

        //THE 10-BIT BACK BUFFER (#859). Inside, the frame is wide (the HDR targets, RGBA16F) and Tonemap.fx resolves it
        //once into [0, 1]; the last step quantises to the back buffer's depth, 8 bits a channel until this, where a smooth
        //gradient - sky, fog, bloom - can band. Where the window's monitor reports 10 bits per colour the back buffer is
        //R10G10B10A2 and nothing else about the picture changes: the tonemap's output is the same, only the target it
        //writes to is wider. The Settings row (DISPLAY, 10-bit colour) is the way back to 8.
        //
        //What the player set, whether the run forced it past the panel (the "tenbit" argument), what the panel last
        //reported (0 for no answer), and whether the driver refused the swap chain this run (then 8 bits until the next
        //start, the row saying "driver")
        private bool _tenBitWanted;
        private bool _tenBitForced;
        private int _panelBitsPerColor;
        private bool _tenBitRefused;

        /// <summary>The DISPLAY row's state: what the settings say (#859).</summary>
        internal bool IsTenBitColourEnabled => _tenBitWanted;

        /// <summary>
        /// Why the 10-bit back buffer is not on even though the row is, or null for nothing in the way: "Potato" (the
        /// path draws 8-bit sources straight into the back buffer), "driver" (the swap chain was refused this run),
        /// "8-bit panel" (the window's monitor reports fewer than 10 bits), "panel" (it reports nothing DXGI can read).
        /// </summary>
        internal string TenBitHeldBy =>
            PotatoPath ? "Potato"
            : _tenBitRefused ? "driver"
            : _tenBitForced ? null
            : _panelBitsPerColor == 0 ? "panel"
            : _panelBitsPerColor < 10 ? $"{_panelBitsPerColor}-bit panel"
            : null;

        /// <summary>Whether the back buffer the device holds is the 10-bit one.</summary>
        private bool TenBitBackBuffer => _graphics.PreferredBackBufferFormat == SurfaceFormat.Rgba1010102;

        /// <summary>
        /// The back buffer's format for the window's monitor as it is now (#859): the panel asked again (a window dragged
        /// onto another monitor is on another panel), then the row's answer unless something holds it.
        /// </summary>
        private SurfaceFormat DecideBackBufferFormat()
        {
            _panelBitsPerColor = DisplayRefresh.TryGetBitsPerColor(Window.Handle, out int bits) ? bits : 0;

            return _tenBitWanted && TenBitHeldBy == null ? SurfaceFormat.Rgba1010102 : SurfaceFormat.Color;
        }

        /// <summary>
        /// Puts the back buffer on the format the window's monitor now calls for, when that differs from what the device
        /// holds (#859): after the device exists (Initialize), on a resize (the cheap hook for a monitor change, as the
        /// refresh's is) and on a scale change. A reset only when the answer changed, so a resize on one monitor costs a
        /// DXGI question and nothing more.
        /// </summary>
        private void RefreshBackBufferFormat()
        {
            if (GraphicsDevice == null || _graphics == null) return;

            int before = _panelBitsPerColor;
            if (DecideBackBufferFormat() != _graphics.PreferredBackBufferFormat) SetGraphics();
            //SetGraphics says its line itself; a panel first read, or read differently, with nothing to reset says it here
            else if (_panelBitsPerColor != before) Console.WriteLine(BackBufferLine());
        }

        /// <summary>The run log's <c>[display]</c> line for the back buffer's depth (#859): the panel's bits, the buffer's, and what held it when the row is on and the buffer is not.</summary>
        private string BackBufferLine()
        {
            string panel = _panelBitsPerColor > 0 ? $"panel {_panelBitsPerColor} bpc" : "panel bits unknown";
            string buffer = TenBitBackBuffer ? "10-bit back buffer (R10G10B10A2)" : "8-bit back buffer";
            string held = _tenBitWanted && !TenBitBackBuffer ? $", 10-bit colour on but held by the {TenBitHeldBy}" : _tenBitWanted ? "" : ", 10-bit colour off";

            return $"[display] {panel}, {buffer}{held}{(_tenBitForced ? " (forced by tenbit)" : "")}";
        }

        //THE RAMP (#859, the "ramp" argument): whether a 10-bit back buffer reaches the glass is a question for the eye on a
        //10-bit panel - DWM may re-quantise a windowed or borderless swap chain to 8 bits, and a screenshot cannot tell
        //(a PNG is 8-bit, and the writer decodes the words to it). So a grey ramp, 0 to 1 across the whole width, is drawn
        //over the lower third of every frame straight into the back buffer from a 16-bit texture through SpriteBatch's
        //own shader: 256 steps on an 8-bit buffer, 1024 on a 10-bit one that is shown as such. Compared with the row on
        //and off (or tenbit against tenbit=off), the steps either halve in width or they do not.
        private bool _ramp;

        //The count of the scene's pixels that are not a number (nancheck, #1252); null in every ordinary run
        private readonly NonFiniteCheck _nonFiniteCheck;

        private Texture2D _rampTexture;
        private const int RAMP_STEPS = 4096;
        private const float RAMP_SHARE = 1f / 3f;

        private void DrawRamp()
        {
            if (_rampTexture == null)
            {
                //Sixteen bits a channel, so the texture holds more steps than any back buffer and the quantisation seen is the buffer's
                _rampTexture = new Texture2D(GraphicsDevice, RAMP_STEPS, 1, false, SurfaceFormat.Rgba64);
                var ramp = new Microsoft.Xna.Framework.Graphics.PackedVector.Rgba64[RAMP_STEPS];
                for (int i = 0; i < RAMP_STEPS; i++)
                {
                    float v = i / (float)(RAMP_STEPS - 1);
                    ramp[i] = new Microsoft.Xna.Framework.Graphics.PackedVector.Rgba64(v, v, v, 1f);
                }
                _rampTexture.SetData(ramp);
                Console.WriteLine($"[ramp] a grey ramp over the lower third of the frame, 0 to 1 across the width, straight into the "
                    + $"{(TenBitBackBuffer ? "10-bit" : "8-bit")} back buffer: {(TenBitBackBuffer ? 1024 : 256)} steps if the panel and DWM show them");
            }

            int width = GraphicsDevice.PresentationParameters.BackBufferWidth;
            int height = GraphicsDevice.PresentationParameters.BackBufferHeight;
            int band = (int)(height * RAMP_SHARE);

            _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
            _spriteBatch.Draw(_rampTexture, new Rectangle(0, height - band, width, band), Color.White);
            _spriteBatch.End();
        }

        /// <summary>
        /// The window's scale changed while the game runs (#825, <c>WM_DPICHANGED</c>), and WinForms has already answered
        /// it: the window icon is published again at the new scale's sizes, and the run log says the scale the rest of
        /// the run is played at. Nothing else needs to follow: the window keeps its size in pixels (measured: windowed it
        /// gains or loses only the thinner or thicker frame, so the back buffer follows through the ordinary resize, and
        /// borderless fullscreen stays the panel's size), and the pointer and the menus are sized off the panel, not the
        /// scale.
        /// </summary>
        private void OnWindowScaleChanged()
        {
            WindowIcon.Apply(Window.Handle);

            //A scale change is a monitor change more often than not, and the other monitor may have other bits (#859)
            RefreshBackBufferFormat();

            //And another refresh, which the probes' floors and the limiter come off (#81). A phone also switches its own
            //rate under a running game - a vivo takes 120 Hz to 60 about a second in, until its player allows the app a
            //high refresh rate (#1070) - and the Android build raises this for it (#1048): a floor left at 120's said the 60
            //the display presents was too slow, and the 3D was lowered to 720 rows for nothing
            int refreshBefore = _displayRefreshHz;
            SetQualityMinFpsFromRefresh();
            if (_displayRefreshHz != refreshBefore)
            {
                //Said with the reason where the phone is the one holding it (#1070), which no other line of a run names
                int fastest = DisplayRefresh.FastestHz;
                Console.WriteLine($"[display] the refresh changed: {refreshBefore} Hz to {_displayRefreshHz} Hz"
                    + (_phoneSixtyHz && _displayRefreshHz <= PhoneTiers.TARGET_FPS
                        ? " (the FPS limit row asked for 60 Hz)"
                        : PhoneTiers.HeldByPhone(PhoneTiers.Phone, _displayRefreshHz, fastest)
                        ? $" (the display offers {fastest} Hz: the phone holds this app there until its player allows it a high refresh rate)"
                        : ""));

                //The FPS limit row names a phone's rate (#1070), and may be on screen as it changes
                _settingsPage?.Refresh();
            }

            //Its own line rather than DisplayLine again: that one's mode is the primary display's, and a window dragged
            //onto a second monitor is not on it
            if (DisplayRefresh.TryGetScale(Window.Handle, out float scale, out _))
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"[display] the window's scale changed: now {scale * 100f:0} % ({scale * 96f:0} DPI)"));
        }

        /// <summary>
        /// The strict-driver check's device (#1252), set on MonoGame's statics before the device is made: <c>warp</c>
        /// makes it on WARP, Microsoft's software rasteriser (<c>GraphicsAdapter.DriverType.FastSoftware</c>), and
        /// <c>d3ddebug</c> asks for the D3D11 debug layer, whose findings go to OutputDebugString for
        /// <c>Tools/d3d-debug-capture.ps1</c>. Both are Direct3D's, so the OpenGL builds say so and ignore them.
        /// <para>
        /// ⚠ <b>The debug layer is Windows' optional Graphics Tools</b>, and without it Direct3D refuses a debug device
        /// outright, so the run would end before its first frame: its library is looked for first. And
        /// <c>GraphicsAdapter.UseDebugLayers</c> exists in WindowsDX alone, while GamePi and GameAndroid compile this file
        /// against packages without it, so the property is found by name.
        /// </para>
        /// </summary>
        private static void AskForStrictDevice(bool warp, bool debugLayer)
        {
            if (!warp && !debugLayer) return;

            if (!OperatingSystem.IsWindows())
            {
                Console.WriteLine("[gpu] warp and d3ddebug are Direct3D's: ignored on this build");
                return;
            }

            if (warp)
            {
                GraphicsAdapter.UseDriverType = GraphicsAdapter.DriverType.FastSoftware;
                Console.WriteLine("[gpu] WARP: the device is Microsoft's software rasteriser, not the graphics card (warp)");
            }

            if (!debugLayer) return;

            //Graphics Tools on Windows 11 installs d3d11_3SDKLayers.dll; older ones carried d3d11_1 and plain d3d11
            bool installed = Directory.GetFiles(Environment.SystemDirectory, "d3d11*sdklayers.dll").Length > 0;
            PropertyInfo layers = typeof(GraphicsAdapter).GetProperty("UseDebugLayers", BindingFlags.Public | BindingFlags.Static);

            if (!installed)
                Console.WriteLine("[gpu] d3ddebug refused: the D3D11 debug layer is not installed (Windows' optional Graphics Tools)");
            else if (layers == null)
                Console.WriteLine("[gpu] d3ddebug refused: this MonoGame has no GraphicsAdapter.UseDebugLayers");
            else
            {
                layers.SetValue(null, true);
                Console.WriteLine("[gpu] D3D11 debug layer on (d3ddebug): its findings go to OutputDebugString");
            }
        }

        private void Graphics_PreparingDeviceSettings(object sender, PreparingDeviceSettingsEventArgs e)
        {
            //Immediate unconditionally since #270 — it used to read _uncappedFps and hand back PresentInterval.One
            //for a capped session, which is the half-refresh path FrameLimiter's doc measures. The rate is held
            //on the CPU now, so this no longer depends on any setting and a cap toggle no longer resets the device.
            e.GraphicsDeviceInformation.PresentationParameters.PresentationInterval = PresentInterval.Immediate;
            e.GraphicsDeviceInformation.GraphicsProfile = GraphicsProfile.HiDef;

            //Nothing but one already-resolved full-screen quad ever reaches the back buffer, so multisampling
            //it would cost memory and antialias nothing.
            e.GraphicsDeviceInformation.PresentationParameters.MultiSampleCount = 0;

            //A capture's frames of their own size (#1177): the back buffer is made that size whatever the window asks for, on every
            //make and reset of the device, so a 16:9 4K film comes out of any display. The window is held at a preview of it
            //(HoldCaptureWindow) and the swap chain's picture is stretched into it
            if (CaptureBackBufferSize is Point frames)
            {
                e.GraphicsDeviceInformation.PresentationParameters.BackBufferWidth = frames.X;
                e.GraphicsDeviceInformation.PresentationParameters.BackBufferHeight = frames.Y;
            }
        }

        private void SetGraphics()
        {
            //The adapter's mode, not the device's: this is called from the constructor as well, before the
            //GraphicsDeviceManager has made a device at all — so reading GraphicsDevice there fell through to
            //the windowed default and `BS3D.exe fullscreen` mode-switched the display down to 1600×900
            //instead of filling it. GraphicsAdapter is valid with no device.
            DisplayMode display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;

            //The probe's frame-rate floor follows the refresh of the monitor the window is on, so a 75 Hz panel
            //asks for ~75 and a 60 Hz one ~60 rather than the same fixed floor for both. Re-derived on every
            //fullscreen switch, and the constructor call resolves properly too — MonoGame has built the window
            //by the time this runs, measured (see TryGetWindowDisplayRefresh).
            SetQualityMinFpsFromRefresh();

            //Windowed, the size is the PLAYER'S: they can drag the window's edge or maximize it from the title
            //bar, and neither of those is _fullscreen — that flag is F11's own switch and nothing else. Stating
            //the windowed default here on every pass instead meant any caller of this method (found on the
            //FPS-limit toggle, #137) shrank the swap chain back to 1600×900 underneath a window the OS does not
            //shrink with it: the maximized window stayed, the resolution inside it dropped, and moving the
            //window — which resyncs the swap chain to the client area — was what appeared to "fix" it.
            _graphics.PreferredBackBufferWidth = _fullscreen ? display.Width : _windowedSize.X;
            _graphics.PreferredBackBufferHeight = _fullscreen ? display.Height : _windowedSize.Y;

            //Borderless fullscreen, not a DXGI mode switch (#157): minimizing exclusive fullscreen tears
            //down the swap chain's fullscreen state, and with no Activated/Deactivated handling anywhere
            //the window never came back. The back buffer is the display's size above either way, so
            //borderless shows the identical picture — there is just no display mode to lose.
            _graphics.HardwareModeSwitch = false;
            _graphics.IsFullScreen = _fullscreen;

            //ALWAYS immediate, in every mode, since #270 — the frame rate is held by FrameLimiter instead.
            //Vsync was measured presenting a level at exactly half refresh while the frame itself cost under
            //5 ms, and a limiter at the same rate held it at full refresh; the full measurement is in
            //FrameLimiter's class doc. Nothing tears for it: the game is only ever windowed or BORDERLESS
            //fullscreen (HardwareModeSwitch above, #157), so DWM owns the flip in every mode there is.
            _graphics.SynchronizeWithVerticalRetrace = false;

            //The back buffer's depth (#859): 8 bits until the device exists, then what the panel, the path and the
            //settings allow. The first device is always made with 8 bits, because a swap chain the driver refuses is an
            //exception out of device creation, where nothing can answer it; made 8-bit and reset to 10 a moment later
            //(Initialize's RefreshBackBufferFormat, then every SetGraphics), the refusal is ApplyChanges's to throw and
            //this method's to catch, and the run goes on at 8 bits with the row saying so.
            //⚠ ApplyChanges CREATES the device when there is none (MonoGame's GraphicsDeviceManager), so the constructor's
            //call leaves this method with a device: the decision is taken before, on whether one existed going in
            bool decided = GraphicsDevice != null;
            SurfaceFormat format = decided ? DecideBackBufferFormat() : SurfaceFormat.Color;
            _graphics.PreferredBackBufferFormat = format;

            try
            {
                _graphics.ApplyChanges();
            }
            catch (Exception exception) when (format == SurfaceFormat.Rgba1010102)
            {
                //The owner's GTX 1060 answered E_INVALIDARG from CreateSwapChain (#859); an AMD laptop takes the format
                //in every mode. Whichever it is, the run keeps going, 8-bit, and the log says what the driver said
                Console.WriteLine($"[display] 10-bit back buffer refused by the driver: {exception.Message}; 8-bit for this run");
                _tenBitRefused = true;
                _graphics.PreferredBackBufferFormat = SurfaceFormat.Color;
                _graphics.ApplyChanges();
            }

            if (decided) Console.WriteLine(BackBufferLine());

            ApplyRenderResolution();

            //Null-conditional for the constructor's call, which runs before LoadContent has built the
            //pipeline (the old in-class EnsureSceneTarget guarded on GraphicsDevice == null the same way)
            _pipeline?.EnsureTarget();

            //A fullscreen switch resizes the back buffer without necessarily going through the window's own
            //resize event, and both the overlay's scale and the camera's framing are derived from the viewport
            _info?.RecomputeScale();
            UpdateCameraAspect();

            //The cursor is captured for aiming only while a game is actually being played; everywhere else it
            //is the pointer the player clicks with. This runs from the constructor too, before any screen
            //exists, where an empty stack correctly reads as "not playing".
            IsMouseVisible = _screens.Active is not GameplayScreen;
            IsFixedTimeStep = false;
        }

        private void OnClientSizeChanged()
        {
            //Where the size SetGraphics restores comes from (#137): whatever the player last left the window
            //at, maximized or dragged to any size at all. Only while windowed — the pass that goes fullscreen
            //raises this event at the display's size, and recording that would bring the game back OUT of
            //fullscreen into a window the size of the screen. The zero guard is the minimize, which raises it
            //too and would otherwise leave a zero-sized back buffer waiting for the next settings toggle.
            if (!_fullscreen && Window.ClientBounds.Width > 0 && Window.ClientBounds.Height > 0)
                _windowedSize = new Point(Window.ClientBounds.Width, Window.ClientBounds.Height);

            UpdateCameraAspect();

            //And the panel's bits (#859), on the same cheap hook as the refresh below
            RefreshBackBufferFormat();

            //A window that changed size may also have changed monitor, and the probe's floor is derived from the
            //refresh of the one it is on (#81). This is the cheap hook rather than the complete one: a window
            //DRAGGED between two monitors of the same size raises no resize, so its floor stays on the old
            //panel's rate until the next resize or fullscreen switch. Tracking the move itself would want a
            //WM_DISPLAYCHANGE/position hook into the WinForms host, which is a lot of surface for a case that
            //corrects itself the moment anything else about the window changes.
            SetQualityMinFpsFromRefresh();

            //The overlay is authored for 2160p and scaled to the viewport, so a resize has to re-derive it.
            //The menu is authored the same way, and refits itself in Draw (EnsureMenuLayout).
            _info?.RecomputeScale();

            ApplyRenderResolution();
            _pipeline?.EnsureTarget();

            //The Resolution row reads the size the 3D is drawn at, which has just changed. A page is refreshed when it is
            //shown and when its tree is rebuilt, and a resize is neither while the menu's height stays inside one rebuild
            //step: a width-only drag, or the few pixels of frame a change of scale moves (#825, 1600x900 became 1602x908),
            //left the row on the old size until the page was opened again
            if (_screens.Active is SettingsPage settings) settings.Refresh();
        }

        /// <summary>
        /// Solves the size the 3D is drawn at (#801) from the back buffer and <see cref="_renderHeight"/>: the back
        /// buffer's own when native or when the height asked for is not below it, otherwise that height at the back
        /// buffer's aspect with both sides even. The balls budget their outlines in those pixels. Run whenever the back
        /// buffer may have changed size; the targets that follow it rebuild on their next use.
        /// </summary>
        private void ApplyRenderResolution()
        {
            if (GraphicsDevice == null) return;

            PresentationParameters buffer = GraphicsDevice.PresentationParameters;
            int width = buffer.BackBufferWidth, height = buffer.BackBufferHeight;

            //The ladder is the DISPLAY'S, which in a window is not the back buffer: the rule is the panel's aspect
            DisplayMode display = GraphicsDevice.Adapter.CurrentDisplayMode;
            _renderDisplay = _fullscreen ? new Point(width, height) : new Point(display.Width, display.Height);
            _renderLadder = RenderResolution.Heights(_renderDisplay.X, _renderDisplay.Y);

            int wanted = EffectiveRenderHeight;
            if (wanted > 0 && wanted < height)
            {
                width = RenderResolution.WidthAt(width, height, wanted);
                height = wanted;
            }

            _renderSize = new Point(width, height);
            bool below = height < buffer.BackBufferHeight;
            if (_balls != null) _balls.LodReferenceHeight = below ? height : 0;

            //The desktop's scene target follows it; Potato's own target is sized off _renderSize each frame
            if (_pipeline != null) _pipeline.RenderSize = below ? _renderSize : Point.Zero;
        }

        /// <summary>
        /// The height this run draws the 3D at, 0 for native (#801): <c>render=</c> as given (made even), a stored choice
        /// snapped to the display's ladder, or the build's default - which on the Pi the automatic step may have lowered.
        /// The benchmark's swarm draws at its own over all of them (#1133, <see cref="HoldSwarmConditions"/>).
        /// </summary>
        private int EffectiveRenderHeight =>
            _swarmRenderHeight > 0 ? _swarmRenderHeight
            : _renderHeight <= 0 ? 0
            : _renderHeightFromLaunch ? _renderHeight & ~1
            : !_renderHeightChosen ? TallestRungAtMost(_renderHeight)
            : RenderResolution.Nearest(_renderLadder, _renderHeight);

        /// <summary>
        /// The build's own default height on the display's ladder (#1060, a phone's <see cref="PhoneTiers.PHONE_RENDER_HEIGHT"/>):
        /// the tallest rung that is not taller, so the default never costs more than it was measured at, and the
        /// Resolution row shows one of its own steps (a 3168x1440 display has 1200 and 960, not 1080). The lowest rung when
        /// none is that short.
        /// </summary>
        private int TallestRungAtMost(int height)
        {
            if (_renderLadder == null || _renderLadder.Length == 0) return height & ~1;

            int best = 0, lowest = int.MaxValue;
            foreach (int rung in _renderLadder)
            {
                if (rung <= height && rung > best) best = rung;
                if (rung < lowest) lowest = rung;
            }

            return best > 0 ? best : lowest;
        }

        /// <summary>
        /// Whether the resolution is still the build's to set rather than the player's (#801): on the Raspberry Pi only,
        /// until <c>render=</c> or the Resolution row says otherwise. The automatic step to 1280x720 lives under it. Not
        /// for a Windows player who chose Potato on the Quality row (#808): there the owner's rule holds, the display's own
        /// size and never less, and only the <c>potato</c> argument, which shows the Pi's picture as the Pi makes it, steps.
        /// </summary>
        internal bool IsResolutionAutomatic => ResolutionHasAuto && !_renderHeightChosen;

        /// <summary>
        /// Whether this run's Resolution row has an Auto at all (#801, #808): the Raspberry Pi and the <c>potato</c>
        /// argument, and not a Windows player's chosen Potato, which keeps the display's own size.
        /// </summary>
        internal bool ResolutionHasAuto => PotatoPath && (!QualityLock.ChosenInSettings || PhoneTiers.Phone);

        /// <summary>What the Resolution row shows (#801): the size the 3D is drawn at now, and whether that is native or automatic.</summary>
        internal string RenderResolutionLabel
        {
            get
            {
                //An "x", not the multiplication sign: the menu's face has no glyph for it and drew a dot
                string size = $"{_renderSize.X} x {_renderSize.Y}";
                if (IsResolutionAutomatic) return $"Auto ({size})";

                return _renderSize.Y >= GraphicsDevice.PresentationParameters.BackBufferHeight ? $"{size} (native)" : size;
            }
        }

        /// <summary>
        /// Re-derives the camera's aspect and hands the change to the session, which owns the framing: the
        /// fit is checked on <b>both</b> frustum axes, and only the vertical one is aspect-independent — a
        /// narrow window or a tall one flips which binds — so a resize has to re-solve the stand-off and not
        /// just the projection. The session also drops its mouse-aim baseline there, since the viewport's
        /// centre just moved (see <see cref="GameplayScreen.OnViewportChanged"/>).
        /// </summary>
        private void UpdateCameraAspect()
        {
            if (_camera == null) return;

            _camera.AspectRatio = GraphicsDevice.Viewport.AspectRatio;

            _gameplayScreen?.OnViewportChanged();
        }

        protected override void Initialize()
        {
            _camera = new RecoilCamera
            {
                AspectRatio = GraphicsDevice.Viewport.AspectRatio,
                FieldOfView = GameplayScreen.GAME_FOV
            };

            //Every dial of the kick scaled by the one factor: the shape of the response is kept — the
            //directional throw, the rattle, the roll that is what reads as "the camera was hit" — and only
            //its ceiling comes down, now that the gun itself takes most of the shot's force.
            CameraShake shake = _camera.Shake;
            shake.MaxPitch *= CAMERA_SHAKE_SCALE;
            shake.MaxYaw *= CAMERA_SHAKE_SCALE;
            shake.MaxRoll *= CAMERA_SHAKE_SCALE;
            shake.MaxOffset *= CAMERA_SHAKE_SCALE;
            shake.MaxRecoilBack *= CAMERA_SHAKE_SCALE;
            shake.MaxRecoilPitch *= CAMERA_SHAKE_SCALE;
            shake.MaxFovPunch *= CAMERA_SHAKE_SCALE;

            //Added before base.Initialize, which is what initializes the component and loads its font. The
            //overlay's own visibility is the player's (#354) and there is no argument for it, so unlike every
            //other row this one is simply what the file says.
            _info = new InfoRenderer(this, "Content/Fonts/segoeui")
            {
                DrawOrder = int.MaxValue,
                Visible = _settings.FpsOverlay && !_noFpsOverlay,
            };

            Components.Add(_info);

            base.Initialize();

            //After base.Initialize, so the window's handle exists and MonoGame's own icon assignment has
            //already been published — this has to win that race, not lose it.
            WindowIcon.Apply(Window.Handle);

            //And again whenever the scale of the window's monitor changes under it or it is dragged onto a monitor of
            //another scale (#825), which WinForms answers by stretching the large icon back into the title bar
            DisplayRefresh.WatchScale(Window.Handle, OnWindowScaleChanged);

            //The back buffer to 10 bits where the panel takes it (#859), now that the device exists to be reset: the first
            //device is always made 8-bit, because a refused swap chain is catchable only on a reset (SetGraphics)
            RefreshBackBufferFormat();

            //And the pointer the front end is clicked with, in place of the stock arrow (#350). Set exactly
            //once, here: it is a GDI cursor handle, so a per-frame call would build and abandon one per frame.
            //It stays set for the life of the window — IsMouseVisible below only ever HIDES it, and the play
            //loop that hides it draws the procedural Crosshair in its place.
            PointerCursor.Apply(GraphicsDevice);
        }

        protected override void LoadContent()
        {
            //The loading screen first (#637, #1329): the rest of this method is four and a half seconds on the desktop and
            //nearly five on the reference APU. LoadingDone prints a line as each part below is finished, and the screen's
            //bar runs on the clock against the last start's length; see LoadingScreen.
            //The writer first, which needs nothing but the device, so loadingshot= can photograph the screen from its first frame
            CreateScreenshotWriter();
            _loading = new LoadingScreen(GraphicsDevice, UserData.PathTo(LoadingScreen.TimelineFile(PotatoPath)), PotatoPath,
                BuildVersion.DisplayName, LoadingShotSeconds, _shots.SaveNow);
            ShowLoading();

            //The sound engine beside the scenes' builds (#1329): waking the output device is a second on the reference APU,
            //and it held the screen still when the first sound made it. Joined before the AudioDirector below; see
            //AudioBackend.StartEngine
            _soundEngine = AudioBackend.StartEngine();

            //The menu's faces here rather than in BuildMenu, which keeps what is already there, and the HUD's fonts for this
            //window, so the chips' pictograms for this size are read from the cache or baked on a worker while the rest of the
            //load runs (#1146): a launch straight into play builds its level on its first frame, and the build takes them from there.
            _menuFontSystem = LoadEmbeddedFont("BS3D.Content.Fonts.Inter-Regular.ttf");
            _menuFontSystemDisplay = LoadEmbeddedFont("BS3D.Content.Fonts.Anton-Regular.ttf");
            _menuFontSystemPrompt = LoadEmbeddedFont("BS3D.Content.Fonts.PromptFont.ttf");
            EnsureHudFonts();

            //GamePi's own on the Potato path (#789), which every InstancedModelRenderer recognises: see BS3DGame.Potato.cs
            _instancingEffect = Content.Load<Effect>(PotatoPath ? "Shaders/PotatoModel" : "Shaders/InstancedModel");

            //The pipeline caches its parameters and sets each look value exactly once through the required
            //initializer — the aberration/grain toggles and the exposure ladder write the same properties
            //later, and everything else about the resolve lives in the class (see #74)
            //None on the Potato path (#789): it draws straight into the back buffer, and every member below is null there
            if (!PotatoPath)
            {
                _pipeline = new PostProcessPipeline(GraphicsDevice,
                    Content.Load<Effect>("Shaders/Tonemap"), Content.Load<Effect>("Shaders/Glare"))
                {
                    GlareThreshold = GLARE_THRESHOLD,
                    GlareIntensity = GLARE_INTENSITY,
                    Exposure = _exposure,
                    ChromaticAberration = _effective.Aberration ? CHROMATIC_ABERRATION : 0f,
                    FilmGrain = _effective.Grain ? FILM_GRAIN : 0f,
                    SupersampleFactor = _supersampleFactor,
                    NonFiniteCheck = _nonFiniteCheck,
                };

                //The motion blur (#402), the Game's alone: its shader is built only by this content project, and it costs
                //nothing on a frame whose session opens no velocity pass — the menus, a paused level, a tier without it.
                _pipeline.EnableMotionBlur(Content.Load<Effect>("Shaders/MotionBlur")).DebugView = _motionView;
            }
            LoadingDone("Waking up the pixels");

            //Off the shared instanced effect, because one push of the scene's lights has to reach the balls, the
            //island, the gun and the city alike. It caches its four parameter references here, for the same
            //per-frame reason it always did: the campfire flickers, so this is not a set-once.
            _sceneLights = new SceneLights(_instancingEffect);

            //The Potato path builds no scene backdrop (its PotatoBackdrop has no lamps), so it solves the volcano's flows
            //itself (#795), on the desktop's config and this run's seed: the lamps on them are what lights the cluster under the volcano's dusk dome
            if (PotatoPath) _sceneLights.Volcano = new VolcanoLava(new VolcanoSceneConfig(), _sceneSeedOffset);

            //Nothing is built here — the plate's footprint is the loaded field's, so the first Fit is a level's
            _ceilingPlate = new CeilingPlate(GraphicsDevice, _instancingEffect);

            //The menu's own glass over the backdrop's preview map (#249) — a second plate, so the front end
            //never refits the session's: a kept session continues drawing the one its level fitted.
            _menuCeilingPlate = new CeilingPlate(GraphicsDevice, _instancingEffect);

            //And what each hangs from (#896), fitted with its plate
            _ceilingRigging = new CeilingRigging(GraphicsDevice, _instancingEffect);
            _menuCeilingRigging = new CeilingRigging(GraphicsDevice, _instancingEffect);
            LoadingDone("Hanging the glass ceiling");

            //The overlay's own batch, shared by the HUD and the crosshair the session draws into it
            _spriteBatch = new SpriteBatch(GraphicsDevice);

            //And the texel the host's full-frame quads are stretched from — the scrim (#114, see the scrim
            //block in Draw) and the intro's black (#454, SplashPage.Draw)
            _scrimTexel = new Texture2D(GraphicsDevice, 1, 1);
            _scrimTexel.SetData(new[] { Color.White });

            //The 2D logo the game opens on (#454): the game's first and only bitmap asset, built out of
            //Images/logo by the content project — through the pipeline and not Texture2D.FromStream, because
            //the pipeline premultiplies (PremultiplyAlpha=True) and FromStream does not, and a straight-alpha
            //picture through AlphaBlend fringes at every edge. Uncompressed Color, 10.4 MB on disk: the file is
            //1267 rows high, which block compression cannot take without padding, and its large smooth
            //gradients are the case where BC3 bands — the reasoning is on the entry in Content.mgcb.
            _logo = Content.Load<Texture2D>("Images/Logo");

            //The two engines' logos on About's Built on page (#951), the owner's files, mipmapped (Content.mgcb)
            _monoGameLogo = Content.Load<Texture2D>("Images/MonoGameLogo");
            _bepuLogo = Content.Load<Texture2D>("Images/BepuLogo");
            LoadingDone("Unrolling the logo");

            #region Balls

            //Off the same shared instanced effect as everything else in the scene, which is why it is handed in
            //rather than loaded: the effect stays the content manager's. ripples: true is this executable alone
            //— the Testbed and the map editor run no wave through their cluster — and it both switches the
            //shader's ripple term on and picks the shallower resting breath that keeps the wave visible over
            //it. The ground the balls' bellies darken against is the island's own top, which is the set's
            //default and the one thing every ball in this game hangs over.
            _balls = new BallRenderSet(GraphicsDevice, _instancingEffect, ripples: true)
            {
                //Coarser meshes on the Potato path (#789), where a ball's vertices were a sixth of a heavy level's frame
                //and the finest sphere for every ball under maxdetail (#1178), whatever its distance
                LodBias = PotatoPath ? POTATO_BALL_LOD_BIAS : RenderDetail.Maximum ? MAX_DETAIL_BALL_LOD_BIAS : 1f,

                //The balls' rims (#804), the Potato path's anti-aliasing: a width asked for on the command line, or the
                //build's own. Nothing on the desktop path, whose target is multisampled or supersampled.
                Rims = PotatoPath && (_launchRims ?? POTATO_RIM_PIXELS) > 0f,

                //The colour cue (#737): each style its own figure set, unless "colourcue=" asked for none or for one set.
                //The Potato effect paints it with programs of its own (PotatoBallCueBands, Spots, Checks and Emblems, #828),
                //and the HUD's queue asks BallRenderSet.DrawsColourCue and paints the same figure
                ColourCue = _launchColourCue
            };

            //What the default scene does to the balls (#1353, #1374), so they are never drawn without it. The scene renderer
            //is built further down, so the figures a scene's config holds are not stated here: SetScene, at the end of
            //LoadContent, states every scene's from then on
            _balls.ApplyScene(_scene, _cityConfig.NeonLook, _sceneRenderer);

            if (PotatoPath)
            {
                InstancedModelRenderer.RimRampPixels = _launchRims is float rims && rims > 0f ? rims : Math.Max(POTATO_RIM_PIXELS, 1f);
                InstancedModelRenderer.PotatoFlatBalls = _launchBallFlat;
            }
            ApplyRenderResolution();
            LoadingDone("Inflating the bubbles");

            #endregion

            #region The gun

            //The bore is cut to the loaded queue: the rig derives the tube's length, its two lips and the
            //pivot-to-front-ball distance from the queue's size and spacing, which are Magazine's own figures,
            //so the barrel that is built and the muzzle a shot leaves from cannot disagree. The instancing
            //effect is handed in and stays the content manager's — the rig disposes its mesh and renderer only.
            _cannonRig = new CannonRig(GraphicsDevice, _instancingEffect, Magazine.SIZE, Magazine.SPACING);

            //Its metal worn on High and Ultra off a phone (#1199, MetalWorn); ApplyQuality keeps it from here on
            _cannonRig.Worn = MetalWorn;
            LoadingDone("Polishing the cannon");

            #endregion

            //The self-lit backdrops, shared with the Testbed and the map editor — one copy of every
            //scene shader, compiled once in Prazsky.Shaders (#618). The hole radius is fixed (the island
            //never moves or resizes here), so it is set once rather than per frame. Its constructor builds the nineteen
            //backdrops, two and a half seconds on the desktop, so it prints a line on the loading screen after each (#1329).
            //None on the Potato path (#789): every backdrop is an SM 5.0 effect, and the rig, the wind and the audio
            //take a null renderer as "no scene of its own to consult"
            if (!PotatoPath) _sceneRenderer = new SceneRenderer(GraphicsDevice, Content, _sceneSeedOffset,
                kind => LoadingDone(LoadingLines.Scene(kind)))
            {
                TerrainHoleRadius = ArenaIsland.TERRAIN_HOLE_RADIUS,
                SupersampleFactor = _supersampleFactor,

                //Seeded here as well as written by ApplyQuality, for the same reason the factor beside it is:
                //the tier is applied once in LoadContent BEFORE this exists (a command-line quality= reaches it
                //long before there is a renderer to write onto), so a startup at Low would otherwise draw the
                //full-price floor until the next tier change — which on a pinned tier never comes. Low ALONE,
                //ApplyQuality's own rule since #298 (and Potato below it, #788: QualityLevels.DropsSceneDetail);
                //this seed said "anything but High" until #484 added a rung above High, where it would have
                //started Ultra on the reduced programs.
                SceneDetail = _quality.DropsSceneDetail() ? 0f : 1f,

                //The shadow map's cap and Ultra's factor (#484), seeded for exactly the reason above: a Medium
                //start would otherwise build a High map until the next tier change, and an Ultra one a High map
                ShadowMapSizeCap = QualityPreset.Presets[(int)_quality].ShadowMapCap,
                ShadowMapSizeScale = QualityPreset.Presets[(int)_quality].ShadowMapScale,

                //The finer meshes (#758, #733), seeded for the same reason: a Medium start would draw High's acacias and spruces
                FineMeshes = QualityPreset.Presets[(int)_quality].FineMeshes,

                //And Ultra's farther reach (#1208), seeded so an Ultra start swaps at Ultra's radius from the first frame
                FarDetail = QualityPreset.Presets[(int)_quality].FarDetail,

                //And the outback's heat shimmer (#1135): the renderer draws it until told otherwise, which a Medium start must
                HorizonShimmer = QualityPreset.Presets[(int)_quality].HorizonShimmer
            };

            //The startup pick was made before the renderer existed: a scene that builds off the frame (the cavern, #958)
            //starts now, while the rest loads
            _sceneRenderer?.Prepare(_scene);

            //After the scene renderer, which the rig consults for the scenes that state their own lighting. The
            //cloud hook is captured ONCE here rather than per frame: a method group written at the call site
            //builds a fresh delegate every time it is evaluated, and this one used to be evaluated in Draw.
            //The Potato path has no scene renderer to ask for a scene's own rig and sun, so the scenes that replace the
            //sky answer from their configs (#829): the Moon, the cavern and the Grid stood in the dome's lilac before
            _rig = new SkyLightRig(_sceneRenderer)
            {
                CloudHook = _clouds.ApplyTo,
                SceneRig = PotatoPath ? PotatoSceneRig.TryGetLightRig : null,
                SceneSun = PotatoPath ? PotatoSceneRig.TryGetSunDirection : null
            };

            BuildScene();

            //Note the simulation, the ceiling body and the cluster are NOT built here: they are the expensive
            //part of starting up and belong to a play session, so the GameplayScreen builds them on the first
            //"Play" and rebuilds them per level. Everything above is the scene, which the menu also stands in.

            //The Potato path (#789) has no Sky.fx: the dome is drawn through GamePi's PotatoSky, its gradient curved with the
            //player's exposure like everything else there, and its cloud deck takes the camera itself (PotatoCloudDeck)
            if (PotatoPath) _skyEffect = Content.Load<Effect>("Shaders/PotatoSky");
            else
            {
                _skyEffect = Content.Load<Effect>("Shaders/Sky");
                _skyCameraPositionParam = _skyEffect.Parameters["CameraPosition"];
            }

            _sky = new SkyDome(GraphicsDevice, _skyDome, linearVertexColors: true)
            {
                Effect = _skyEffect
            };
            if (!PotatoPath) _skyPass = new SkyPass(GraphicsDevice, _sky);
            LoadingDone("Painting the sky");

            //Everything about the clouds that does not change frame to frame, pushed once. The per-frame half —
            //the clock and the camera — goes out in BeginSceneDraw, before the scene target is bound; the colours and the
            //sun's own direction follow the dome and are ApplySkyLighting's business. PotatoSky's deck (#1044)
            //declares the same names, and takes the ones it uses.
            _clouds.ApplyStaticParameters(_skyEffect);

            //The game's name as 3D lettering over the front end (#248). Its meshes are built here, once: the
            //rainbow's tubes for a title that is not the logo, and the logo's balloon skins (TitleWordmark.BuildLogoGlyphs).
            //
            //BEFORE THE SetScene BELOW, AND THAT IS NOT TIDINESS: SetScene ends in ApplySkyLighting, which is
            //what first hands the dome's light rig to every enrolled renderer, and the wordmark's are enrolled
            //(SkyLitRenderers). Built after it, the letters would stand under the library's default rig until
            //the next scene or dome change — the very fault the ceiling glass had, and the island's own comment
            //records the same ordering for the same reason. The inset is the front end's own figure converted
            //to a fraction of the frame's height; MainMenuPage.FRONT_INSET is the one copy of it.
            //The PNG logo in 3D (#929), on every tier since #981: through an effect of its own, which the Potato path does not
            //have, so there the logo's composition goes through the instanced effect
            _titleWordmark = new TitleWordmark(GraphicsDevice, _instancingEffect, GAME_TITLE,
                SCENE_AMBIENT_INTENSITY, Screens.MainMenuPage.FRONT_INSET / (float)MENU_DESIGN_HEIGHT,
                PotatoPath ? null : Content.Load<Effect>("Shaders/Wordmark"));
            LoadingDone("Lettering the title");

            //The trophy cups (#183), for the identical reason and at the identical point: since #232's second
            //half they reflect the dome the way the cannon does (TrophyPodium.Renderers, enrolled below), so
            //they have to exist before the SetScene two lines down or stand under the library's default rig
            //until the next scene or dome change. Both meshes are built once here — a few thousand triangles
            //apiece — so a cleared level costs one draw call and nothing else; it borrows the scene's own
            //instancing effect and the flat ambient constant every renderer shares.
            _trophy = new TrophyPodium(GraphicsDevice, _instancingEffect, SCENE_AMBIENT_INTENSITY);

            //And the winners' podium (#827), which stands the cups above on its steps: before the SetScene for the same reason
            _winners = new WinnersPodium(GraphicsDevice, _instancingEffect, SCENE_AMBIENT_INTENSITY, _trophy);
            LoadingDone("Polishing the trophies");

            //The order the levels are played in, read once here: a broken set is reported at startup rather
            //than at the moment the player presses Play, and the maps themselves are only parsed per level.
            //BEFORE THE SetScene BELOW: it loads the player's progress too, and the launch roll draws only from the
            //scenes of the chapters that progress has unlocked (#1202).
            LoadLevelSet();

            //And the online client is told which files are on no board (#1387): the levels of the Extras chapters. Its
            //worker has waited for this before reading the outbox an earlier run left, so a clear an older build queued
            //for a level since moved to the Extras is dropped rather than sent. Told with or without a set: a run on the
            //built-in level names none. So a run whose Levels.json would not load knows no file as off the boards, and an
            //older build's queue is sent as that build would have sent it: chosen over leaving the worker waiting, since a
            //rename and the removal of the player's scores wait on the same answer
            _online.BoardsKnown(OffBoardFiles());
            LoadingDone("Lining up the levels");

            //A different scene every launch, so the front end is not the same picture twice — unless the command
            //line pinned one. It also sets the dome and the city's lighting, and ends in ApplySkyLighting, which is
            //why nothing derives the light rig before this point.
            SetScene(_startupScene ?? RollMenuScene());

            //After SetScene and never before: the sea and the savanna each replace the dome with one of their
            //own, so an explicit sky= would be silently overridden the other way round. The Testbed's rule.
            if (_startupSkyDome.HasValue) SetSkyDome(_startupSkyDome.Value);
            LoadingDone("Picking a scene");

            //The rest of the tier, now that the city it also sizes exists. The constructor could only take the
            //supersample factor, since the target and the city are both built here. At the default High this
            //writes the config's own defaults back over themselves and rebuilds nothing.
            ApplyQuality(_quality);

            _pipeline?.EnsureTarget();
            LoadingDone("Tuning the picture");

            //The building count only belongs on this line for the scenes that actually draw the city; for the
            //other nine it is just how many sit in memory, and printing it beside an unrelated scene name reads
            //as though that scene has buildings in it (the draw call gates on the same check: BS3DGame.Scene.cs).
            //None on the Potato path, whose city is its backdrop's and says itself on the [potato] line (#897).
            string city = (_scene == SceneKind.City || _scene == SceneKind.NeonCity) && _city != null
                ? $"{_city.TowerCount} buildings, {_city.Buildings.Length - _city.TowerCount} cornices, "
                : string.Empty;
            Console.WriteLine($"[game] {city}scene {_scene}, dome {_skyDome}");

            //The two non-page screens. The gameplay screen loads its own content (the shot-trail effect), so
            //it is made here with the device up; the backdrop is the scene-only frame the menus stand over.
            _backdrop = new BackdropScreen(this);
            _gameplayScreen = new GameplayScreen(this, TestOptions);
            LoadingDone("Setting the stage");

            //The sound engine's thread first: MonoGame makes the engine unguarded, so no sound is made here while that thread
            //may still be making it. It has finished by now on every machine measured; a slower one keeps the screen drawing
            if (_soundEngine != null)
            {
                while (!_soundEngine.Join(SOUND_ENGINE_WAIT_SLICE_MS)) ShowLoading();
                _soundEngine = null;
            }

            //The audio (#583): the SFX synthesized from raw PCM, the pad's mixer, the music starting to read its
            //tracks off disk while the splash is up, the About page's player, and the scene beds handed the
            //scene that was picked before any of it existed (SetScene runs early in LoadContent, and its hook
            //is null-conditional for exactly that). The player's gains are applied as it is built, so a muted
            //start reaches the fresh parts. See AudioDirector.
            _audioDirector = new AudioDirector(_scene, _effective, LoadingDone, ShowLoading);

            //The victory display. Its one static buffer is built here too, so a cleared level costs nothing
            //but a handful of uniforms.
            _fireworks = new Fireworks(GraphicsDevice, Content.Load<Effect>("Shaders/Fireworks"), _audioDirector.Sfx);
            _celebration = new VictoryCelebration(_fireworks, _sceneRenderer, _audioDirector.Sfx);

            //And the campaign's confetti, whose one static buffer is built here for the same reason (#215).
            _confetti = new Confetti(GraphicsDevice, Content.Load<Effect>("Shaders/Confetti"));

            //The player's brightness onto every Potato effect, which the desktop's pipeline initializer above does there
            if (PotatoPath)
            {
                ApplyPotatoExposure();
                LoadPotatoUpscale();
                _potatoCloudDeck = PotatoCloudDeck.Create(GraphicsDevice, _skyEffect);
            }

            //Both display levers ("celebrate" and "confetti") are FIRED FROM Update, not from here — see
            //StartupScript.StartCelebrations, which also says why. The two displays are only built here.
            LoadingDone("Packing the fireworks");

            BuildMenu();
            LoadingDone("Printing the menus");

            //The full bar and the last line, then the splash's black (#1329)
            _loading.Finish();
            _loading.Dispose();
            _loading = null;

            //The physics solver compiled on a throwaway world while the menus are up, not at the first level's release (#1086)
            PhysicsWarmup.Start();
        }

        //The startup's loading screen (#637, #1329), alive only while LoadContent runs
        private LoadingScreen _loading;

        //The thread making the sound engine during the load (#1329, AudioBackend.StartEngine), null once joined and on the
        //builds that make it at the first sound
        private System.Threading.Thread _soundEngine;

        //How long LoadContent waits on that thread between two frames of the loading screen, should it still be running
        private const int SOUND_ENGINE_WAIT_SLICE_MS = 15;

        /// <summary>Redraws the startup's loading screen between two steps of the load; a no-op once the game is up.</summary>
        private void ShowLoading() => _loading?.Show();

        /// <summary>
        /// Prints <paramref name="line"/> on the loading screen as a part of the game finished, and redraws it; a no-op once
        /// the game is up. Every line is held to <see cref="LoadingScreen.ReferenceTimeline"/> by LoadingScreenTests.
        /// </summary>
        private void LoadingDone(string line) => _loading?.Done(line);

        private static readonly Random RANDOM = new();

        /// <summary>
        /// Replays the current entry by tearing the session down and building the same level again, so the
        /// score, the multiplier, the budget and the cluster all start over. <see cref="GameplayScreen.BuildLevel"/>
        /// is the real reload — the result screen's Retry and the pause's Restart (#383) both call this and
        /// nothing else, so a mid-run restart and a post-result retry mean exactly the same thing. Neither ever
        /// touches the player's recorded progress: <see cref="RecordLevelResult"/> only runs from inside
        /// <c>GameplayScreen.ShowResultScreen</c>, which a torn-down attempt by construction never reaches —
        /// an abandoned run simply vanishes, not scored as anything.
        /// </summary>
        internal void RetryLevel()
        {
            _gameplayScreen.BuildLevel(_gameplayScreen.LevelIndex, retry: true);
            EnterPlaying();
        }

        /// <summary>
        /// Builds the next entry of the set and drops straight into it. Only ever called from the "Next Level"
        /// button, which is itself only shown when a next entry exists — see <see cref="ResultPage"/>.
        /// <para>
        /// <b>Guarded here as well</b> (#1387): the entry after the campaign's last is the first of the Extras chapters, a
        /// real entry that would build and play, so "there is no next" is no longer something an index out of range says
        /// for itself. <see cref="HasNextLevel"/> is the one answer, here and where the button is offered.
        /// </para>
        /// </summary>
        internal void AdvanceLevel()
        {
            if (!HasNextLevel(_gameplayScreen.LevelIndex)) return;

            _gameplayScreen.BuildLevel(_gameplayScreen.LevelIndex + 1);
            EnterPlaying();
        }

        /// <summary>
        /// Puts the result screen over the level that has just ended, in the same state a pause uses <b>but
        /// two</b>: the session goes on being drawn underneath (the page draws what is under it) and Myra owns
        /// the input, but the frame behind is <i>not</i> dimmed and the session is <i>not</i> stopped — an
        /// ending is worth watching where a pause is not, so the arena stays lit
        /// (see <see cref="ResultPage.DimsFrame"/>) and stays alive (#241, and
        /// <see cref="ResultPage.UpdatesUnderlying"/>). Called by the session when a level ends, and by the
        /// <c>result</c> test argument.
        /// </summary>
        internal void PresentResult(LevelResult result)
        {
            //The figures arrive as a SNAPSHOT taken at the level's end, not read by the screen when it draws —
            //see LevelResult for why that arithmetic has to be frozen.
            //The campaign's last clear has a beat of its own first (#880): CAMPAIGN COMPLETE across the frame, then one
            //message to the player. The beat pushes this very page when it is done (ShowResultAfterFinale), so what the
            //result page does on arrival - the camera's release, the star reveal, the defocus - starts when it is seen
            if (result.CampaignComplete)
            {
                _finalePage.Take(result, _finaleMessage);
                _screens.Push(_finalePage);
                return;
            }

            _resultPage.Take(result);

            _screens.Push(_resultPage);
        }

        /// <summary>
        /// The end of the campaign's finale (#880): the result page takes the finale's place on the stack, with the figures
        /// the finale held back. A Replace of the finale itself (#576), so a stack that has already moved on drops it. A
        /// scene's own celebration (#1401), over behind the lettering, is given again for the page.
        /// </summary>
        internal void ShowResultAfterFinale(CampaignFinalePage finale)
        {
            _resultPage.Take(finale.Result);
            _celebration?.AgainOverThePage(_scene, SceneryShown);

            _screens.Replace(finale, _resultPage);
        }

        #region Levels

        /// <summary>
        /// Reads the level set — the file that says which level is first and which is second — from the
        /// <c>Levels</c> directory beside the executable. Run once at load, so a broken set is reported before
        /// the player ever presses Play rather than at the moment they do.
        /// <para>
        /// A missing or broken set is <b>not</b> fatal: <see cref="_levelSet"/> stays null and the session
        /// falls back to the procedural pyramid the game shipped with, so the thing still plays. That is
        /// deliberate — the levels are loose data files beside the binary precisely so they can be edited, and
        /// a typo in one of them should cost a level, not the game.
        /// </para>
        /// </summary>
        private void LoadLevelSet()
        {
            //AppContext.BaseDirectory, not the working directory: the game is launched from a shortcut, from
            //a shell somewhere else and from the debugger, and only the first of those has them agree
            string path = Path.Combine(AppContext.BaseDirectory, LEVELS_DIRECTORY, LevelSet.DefaultFileName);

            try
            {
                _levelSet = LevelSet.Load(path);

                int campaignCount = _levelSet.CampaignCount;

                Console.WriteLine($"[levels] '{_levelSet.Name ?? LevelSet.DefaultFileName}': {campaignCount} level(s) in the campaign"
                    + (campaignCount < _levelSet.Count ? $", {_levelSet.Count - campaignCount} more in the Extras' unfinished chapters" : ""));

                //The player's bests. Still in this try rather than one of its own — with no set there is no
                //campaign to have progressed through — but no longer from beside the set: since #353 the save
                //lives under the player's own profile, because the set's directory is the build output and a
                //save must outlive it. Lenient (a first run has no save, and a corrupt one must cost stars,
                //never the game), which is why the loader is then asked what it actually found.
                string progressPath = UserData.PathTo(PlayerProgress.DefaultFileName);

                //Not into a testing folder (userdata=, #546): that folder is meant to hold what the test put
                //there and nothing else, and a stale save copied in from the build output is neither
                if (!UserData.IsTestingDirectory) AdoptProgressFromBuildOutput(progressPath);

                _progress = PlayerProgress.Load(progressPath);

                ReportProgressLoad(progressPath);

                //The campaign's stars beside the save's (#1387): they differ by what was earned in the Extras chapters, which
                //opens nothing, and that difference is the first thing to look at when a save says a level is shut
                Console.WriteLine($"[progress] {TotalStars} star(s) in the campaign ({_progress.TotalStars} in the save), best total"
                    + $" {_progress.TotalScore} over {_progress.Levels.Count} cleared level(s) at '{progressPath}'");

                //Every entry's rules, at load rather than as each level comes up: an inconsistently authored
                //set is then obvious in one place before a single level is played. Numbered by the entry's place in the
                //whole set, which is what level= takes.
                for (int i = 0; i < _levelSet.Count; i++)
                    Console.WriteLine($"[levels]   {i + 1}. '{_levelSet.DisplayName(i)}' — {_levelSet.DescribeRules(i)}"
                        + (LevelMinStars(i) > 0 ? $", unlocks at {LevelMinStars(i)} star(s)" : "")
                        + (_levelSet.IsExtra(i) ? ", Extras (unfinished, on no board)" : ""));
            }
            catch (Exception e)
            {
                //Anything at all: no file, no directory, malformed JSON, a set that lists nothing. The game
                //has a level of its own to fall back on, so this is a log line and not a crash.
                Console.WriteLine($"[levels] No level set at '{path}' ({e.Message}); using the built-in level");
                _levelSet = null;
            }
        }

        /// <summary>
        /// The files of the Extras chapters' levels (#1387): on no board, so nothing about them is sent. A set of its own,
        /// built once and never changed, because the online worker asks it off this thread.
        /// </summary>
        private HashSet<string> OffBoardFiles()
        {
            HashSet<string> files = new(StringComparer.Ordinal);

            if (_levelSet != null)
                for (int i = _levelSet.CampaignCount; i < _levelSet.Count; i++) files.Add(_levelSet.Levels[i].File);

            return files;
        }

        /// <summary>
        /// The front end's launch scene when the command line pinned none (#1202, #1371): one of the scenes of the campaign's
        /// chapters the player has <b>played</b>, at random: a chapter with a level cleared, skipped or at least started
        /// (<see cref="CampaignRules.ChapterHasPreview"/>), the same test the preview map is drawn with, so the launch never
        /// opens on a scene whose map would stand bare. A first launch has played nothing, and the level New Game opens counts,
        /// so it is always the Meadow; each chapter started adds its scene to the draw; Extras > Scene still offers every
        /// scene. "Unlock all" opens every chapter's scene. The scenes no chapter is played in are never drawn. Every scene,
        /// as before, only when the set gives no chapter at all (no set, or one without blocks).
        /// <para>
        /// <b>Never the scene of an Extras chapter</b> (#1387), played or not: those chapters are not part of the game, and
        /// the launch is the game's face. A played Extras level still hangs over its scene when that scene is on screen (the
        /// player came back from it, or chose it on Extras > Scene): <see cref="CampaignRules.MenuPreviewPool"/>.
        /// </para>
        /// <para>
        /// It drew from the <i>unlocked</i> chapters until #1371, and a chapter just opened and not yet started then put a
        /// launch in a scene whose map the owner's ruling now leaves bare.
        /// </para>
        /// </summary>
        private SceneKind RollMenuScene()
        {
            var played = new List<SceneKind>();

            foreach ((int first, SceneKind scene) in ChapterScenes)
                if (!IsExtraLevel(first) && Campaign.ChapterHasPreview(first) && !played.Contains(scene)) played.Add(scene);

            Console.WriteLine(played.Count > 0
                ? $"[menu] launch scene drawn from {played.Count} played chapter scene(s): {string.Join(", ", played)}"
                : "[menu] launch scene drawn from every scene: the level set names no chapter");

            return played.Count > 0 ? played[RANDOM.Next(played.Count)] : (SceneKind)RANDOM.Next(SceneRenderer.SceneCount);
        }

        /// <summary>
        /// The level set's chapters and their scenes (<see cref="LevelSet.ChapterScenes"/>), read once per set: it opens one
        /// level file per chapter, and the front end asks on every return to the menu (#1371). Empty with no set.
        /// </summary>
        internal IReadOnlyList<(int First, SceneKind Scene)> ChapterScenes
        {
            get
            {
                if (!ReferenceEquals(_chapterScenesOf, _levelSet))
                {
                    _chapterScenesOf = _levelSet;
                    _chapterScenes = _levelSet?.ChapterScenes() ?? new List<(int First, SceneKind Scene)>();
                }

                return _chapterScenes;
            }
        }

        private LevelSet _chapterScenesOf;
        private IReadOnlyList<(int First, SceneKind Scene)> _chapterScenes = new List<(int First, SceneKind Scene)>();

        /// <summary>The entries the front end's random roll may hang over the scene on screen (#1371): see <see cref="CampaignRules.MenuPreviewPool"/>.</summary>
        internal void MenuPreviewPool(List<int> pool) => Campaign.MenuPreviewPool(ChapterScenes, Scene, pool);

        /// <summary>
        /// Adopts a save left behind by a build that kept it in the output directory, once (#353). It acts
        /// only when the new home holds nothing at all and the old file reads as progress, so every launch
        /// after the first finds a save where it belongs and does nothing.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The old path is rebuilt from <see cref="AppContext.BaseDirectory"/> rather than taken from
        /// <c>_levelSet.Directory</c>, which resolves to the same place: the set's own path is built from
        /// those two constants a few lines above, and asking the set would make the migration depend on the
        /// set having loaded — a broken set would then quietly strand the save it was written to rescue.
        /// </para>
        /// <para>
        /// <b>A copy, and the old file is left standing.</b> It is five kilobytes, and until this change it
        /// was the only copy of the campaign in existence; losing it to the migration written to protect it
        /// would be a poor joke. It goes when the build output next goes, which is the very thing this is
        /// about. It reads it first rather than copying blind, so a garbage file does not get carried into
        /// the new home and reported there as a save that had to be thrown away.
        /// </para>
        /// </remarks>
        private static void AdoptProgressFromBuildOutput(string progressPath)
        {
            try
            {
                //Both, because a save whose only surviving copy is its backup is still a save, and a migration
                //over the top of one would be the loss this whole change exists to prevent
                if (File.Exists(progressPath) || File.Exists(progressPath + PlayerProgress.BackupSuffix)) return;

                string old = Path.Combine(AppContext.BaseDirectory, LEVELS_DIRECTORY, PlayerProgress.DefaultFileName);

                if (!File.Exists(old) || PlayerProgress.Load(old).Outcome != ProgressLoad.Loaded) return;

                Directory.CreateDirectory(UserData.Directory);

                //Byte for byte rather than re-serialized: a key some later build added is not this build's to
                //drop on the way past
                File.Copy(old, progressPath);

                Console.WriteLine($"[progress] Adopted the save from '{old}' — it now lives at '{progressPath}'"
                    + " and no longer dies with the build output");
            }
            catch (Exception e)
            {
                //A migration that fails must cost the migration and nothing else: the game goes on to load
                //whatever is at the new path, which on this branch is nothing, and the old file is untouched
                Console.WriteLine($"[progress] Could not adopt the old save ({e.Message}); starting fresh here");
            }
        }

        /// <summary>
        /// Says what <see cref="PlayerProgress.Load"/> actually found (#353). The loader is lenient by design,
        /// so a wiped campaign and a first run hand back the same empty object — before this, the game could
        /// not tell the two apart and neither could the player.
        /// </summary>
        private void ReportProgressLoad(string progressPath)
        {
            switch (_progress.Outcome)
            {
                case ProgressLoad.Fresh:
                    Console.WriteLine("[progress] No save here yet — a first run");
                    break;

                case ProgressLoad.RecoveredFromBackup:
                    Console.WriteLine($"[progress] The save would not read; RECOVERED the backup"
                        + $" '{progressPath + PlayerProgress.BackupSuffix}'. At most the last clear is lost");
                    break;

                case ProgressLoad.Discarded:
                    Console.WriteLine($"[progress] A save was at '{progressPath}' and NOTHING in it could be"
                        + " read, its backup included. Starting empty");
                    break;
            }

            if (_progress.KeptUnreadable != null)
                Console.WriteLine($"[progress] The save that would not read is kept as '{_progress.KeptUnreadable}'"
                    + " (#571) - a newer build's, or damaged; the next saves cannot destroy it");
        }

        /// <summary>
        /// Records a cleared level's score and stars into the player's progress and writes it to disk, there
        /// and then — the game has no other save point, and progress lost to a crash later would be progress
        /// the player watched themselves earn. Each best only ever rises (<see cref="PlayerProgress.Record"/>), and a score is
        /// compared only with a best made under this build's scoring rules (#1045): the first clear under new rules is a best.
        /// </summary>
        /// <returns>Whether anything improved — what the result screen's "new best" line reads.</returns>
        internal bool RecordLevelResult(int index, int score, int stars)
        {
            if (_progress == null || _levelSet == null || index < 0 || index >= _levelSet.Count) return false;

            bool improved = _progress.Record(_levelSet.Levels[index].File, score, stars, ScoreKeeper.RulesVersion);

            if (improved) SaveProgress();

            return improved;
        }

        /// <summary>Whether the save records this tutorial lesson as done (#189). False with no campaign loaded.</summary>
        internal bool WasLessonTaught(string lesson) => _progress != null && _progress.WasTaught(lesson);

        /// <summary>
        /// Records a completed tutorial lesson and writes the save there and then, for the reason
        /// <see cref="RecordLevelResult"/> does: a lesson taught and then lost to a crash is a lesson taught twice.
        /// </summary>
        internal void RecordLessonTaught(string lesson)
        {
            if (_progress == null) return;

            if (_progress.Teach(lesson)) SaveProgress();
        }

        /// <summary>
        /// Records the entry a session has just built for play as <b>started</b> and writes the save there and then (#1371): the
        /// front end's preview map draws only from levels the player has cleared, skipped or started
        /// (<see cref="CampaignRules.IsLevelPreviewable"/>). Written once per level ever; nothing on a set-less run.
        /// </summary>
        internal void RecordLevelStarted(int index)
        {
            if (_progress == null || _levelSet == null || index < 0 || index >= _levelSet.Count) return;

            if (_progress.RecordStart(_levelSet.Levels[index].File)) SaveProgress();
        }

        /// <summary>
        /// Back to zero stars and no bests — the settings row's action (#92: useful for testing as much as
        /// for a player who wants a fresh start). The locks in the picker follow the totals, so levels close
        /// again with it; the session being played is left alone.
        /// </summary>
        internal void ResetProgress()
        {
            if (_progress == null) return;

            _progress.Reset();
            SaveProgress();

            Console.WriteLine("[progress] Reset to zero");
        }

        /// <summary>
        /// One writer for the save, so the failure handling is in one place: an unwritable file costs the
        /// write and is said in the log, never the session — the progress object stands and the next record
        /// tries again.
        /// </summary>
        private void SaveProgress()
        {
            try
            {
                _progress.Save();
            }
            catch (Exception e)
            {
                Console.WriteLine($"[progress] Could not save '{_progress.Path}': {e.Message}");
            }
        }

        /// <summary>
        /// One writer for the settings file (#354), for the same reason the save has one: a settings file
        /// that cannot be written costs the write and a log line, never the session — the player's click has
        /// already taken effect, and the next click tries again.
        /// </summary>
        internal void SaveSettings()
        {
            try
            {
                _settings.Save();
            }
            catch (Exception e)
            {
                Console.WriteLine($"[settings] Could not save '{_settings.Path}': {e.Message}");
            }
        }

        #endregion

        #region The session on the stack (menu ⇄ play)

        /// <summary>
        /// Starts playing. The world — the level's map, the simulation, the ceiling body, the drain's
        /// collision mesh and the cluster — is built by the session screen rather than at load, so the menu
        /// comes up without paying for it and a machine that never presses Play never pays at all.
        /// </summary>
        /// <param name="newGame">
        /// True to throw away a session in progress and deal the first level again; false to carry on with
        /// whatever is already standing (and to build it, if this is the first time).
        /// </param>
        internal void StartGame(bool newGame)
        {
            if (newGame || !_gameplayScreen.IsBuilt) _gameplayScreen.BuildLevel(0);

            EnterPlaying();
        }

        /// <summary>
        /// Starts the level the player picked. Always a fresh build, even if that entry is the one already
        /// standing: choosing a level off the picker means starting it, not resuming a half-played attempt at
        /// it — resuming is what Continue is for.
        /// </summary>
        internal void StartGameAt(int index)
        {
            _gameplayScreen.BuildLevel(index);
            EnterPlaying();
        }

        /// <summary>
        /// Which entry the front end's backdrop should hang, or <c>null</c> for the roll a player gets — the
        /// <c>preview=</c> argument, resolved the way <see cref="ResolveStartupLevel"/> resolves
        /// <c>level=</c>. Asked on every roll rather than resolved once, which costs a walk of the set on an
        /// event that happens when a player returns to the menu and is what keeps this a one-liner. While the benchmark runs
        /// it is the largest cluster that ships (<see cref="PhysicsBench.LEVEL"/>, #988), so every run tours past the same one.
        /// </summary>
        internal int? PinnedPreviewLevel =>
            _benchmarking ? ResolveStartupLevel(PhysicsBench.LEVEL)
            : _startupPreview == null ? null : ResolveStartupLevel(_startupPreview);

        /// <summary>
        /// Which entry the <c>level=</c> argument names (<see cref="StartupLevel.Find"/>: a 1-based place or a name).
        /// A launch that names no level is refused before the game exists (#1280, <c>Program.Start</c>), so the first
        /// level here answers only a set that could not be checked then, and says so.
        /// </summary>
        internal int ResolveStartupLevel(string level)
        {
            int index = StartupLevel.Find(_levelSet, level);
            if (index >= 0) return index;

            Console.WriteLine($"[levels] No level '{level}' in the set of {SetLevelCount}; starting the first instead");
            return 0;
        }

        /// <summary>
        /// Puts the session on the stack, over the standing backdrop and with nothing above it — whatever the
        /// player navigated through to get here is popped on the way. The input hygiene a (re)entry needs —
        /// the cleared mouse-aim baseline, the re-polled pad — lives on the screen itself
        /// (<see cref="GameplayScreen.CoveredChanged"/>), which the manager raises on whichever screen ends up
        /// on top, so a fresh push and the pop of a pause arrive through the one path.
        /// </summary>
        private void EnterPlaying()
        {
            _screens.PopTo<BackdropScreen>();
            _screens.Push(_gameplayScreen);

            //And the title bar names the level. Here rather than in BuildLevel because this — not the build —
            //is what "a level is being played" means: every entry into play comes through it (a first Play, a
            //pick off the list, Continue, Retry, Next Level), and only ReturnToMainMenu undoes it.
            ShowLevelInTitle(_gameplayScreen.LevelIndex);
        }

        /// <summary>
        /// Puts the pause menu over the frame the player was looking at; the stack freezes the game under it. The menus'
        /// prompts start from the hand the session last saw (#799), so a pause the window's focus loss opened, with no
        /// press of its own, still shows the pad's buttons to a pad player.
        /// </summary>
        internal void PauseGame()
        {
            if (!_promptsPinned && Rumble != null) _promptsForPad = Rumble.HandOnPad;

            _screens.Push(_pausePage);
        }

        /// <summary>
        /// Whether the pause's own music is wanted (#668): the pause is on the stack, itself or any page opened from it -
        /// but not while the settings page shows its AUDIO tab, whose Music and Ambience rows are set against the level's
        /// theme and the scene's bed, so both come back for as long as that tab is up. They came back under the whole
        /// settings page until #1281, where the owner heard one pause change its music three times.
        /// </summary>
        private bool PauseMusicWanted => _screens.Contains<PausePage>() && _screens.Active is not SettingsPage { ShowsAudio: true };

        /// <summary>
        /// Back into the game: the pause pops off and the gameplay screen is the top again — its
        /// <see cref="GameplayScreen.CoveredChanged"/> re-captures the cursor and re-baselines the input.
        /// </summary>
        internal void ResumeGame() => _screens.Pop();

        /// <summary>
        /// Back to the front end. The session is <b>kept</b>, not discarded — the gameplay screen leaves the
        /// stack but stands, so the main menu offers to resume it and to start a new game, which is the
        /// difference between a mis-click costing a click and costing a game. The camera is the backdrop's
        /// again from here: its orbit takes over the moment it updates.
        /// </summary>
        internal void ReturnToMainMenu()
        {
            //Down to the backdrop rather than a pop: the player may be anywhere — the pause, a settings panel
            //over it, the result screen — and the front end sits directly over the backdrop, not on top of
            //wherever they wandered.
            _backdrop.TakeLens(offTheResultPage: _screens.Contains<ResultPage>());
            _screens.PopTo<BackdropScreen>();
            _screens.Push(_mainMenuPage);

            //A fresh promise on every return, from the chapter of the scene the level left on screen (#1371): another of its
            //maps when the chapter has one the player has seen, so the front end does not hang the map just played back
            //over the player as if it were the next one (#249), and that one when it is the only one.
            _backdrop.RollPreviewMap(avoid: HasSession ? SessionLevel : -1);

            //The title bar stops naming a level, even though the session is kept: it names what the window is
            //SHOWING, and this window is showing the front end. The kept session is offered as Continue, which
            //comes back through EnterPlaying and puts the name back up.
            ShowLevelInTitle(-1);
        }

        #endregion

        protected override void Update(GameTime gameTime)
        {
            //A capture run's clock is a fixed step a frame, whatever the frame cost (#946): set on the very object every screen
            //reads and the Draw after this reads too, before anything below takes its elapsed. Null in every other run
            _capture?.FixStep(gameTime);

            //The frame is paced by the compositor at the END of Draw (PaceFrame, #634) — it used to be paced here,
            //at the top, which put every frame's GPU work after the wait (#448). Nothing waits before the work now,
            //so MonoGame's clock, read just before this, is read just after the last frame's wait ended.
            float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;
            _wallClock += elapsed;

            //A change of sky is a sky CHANGING rather than one frame's cut (#221), so it is walked here on
            //the wall clock beside everything else that eases: up above the stack, so a sky closing over
            //goes on closing while a menu is up. One compare on the frames nothing is changing.
            _clouds.Step(elapsed);

            //The ears, before anything can make a noise this frame. Up here and unconditional for the same
            //reason the fireworks are: sound is made with no session standing, so the listener cannot belong to
            //the session either — see AudioDirector.UpdateListener, and why it is posed from the last DRAWN pose.
            _audioDirector?.UpdateListener(_camera);

            //Advanced here, with the wall clock and above the stack, because the celebration outlives the
            //screen that started it: clearing a level pushes the result page over the gameplay screen, whose
            //own covered frame runs the world and nothing else (#241), and Main Menu tears the session down
            //while the display is still going. Driven off the frame's own elapsed time rather than a play
            //clock, so it does not stop when the game does.
            _celebration?.Update(elapsed, SceneryShown);
            _confetti?.Update(elapsed);
            _trophy?.Update(elapsed);

            //The game's birthday on the front end (#230). Here with the celebrations rather than in the menu's
            //chrome, which runs only while the window has focus — and a birthday does not wait for one.
            if (Birthday) StepBirthday(elapsed);

            //The music, the About page's player and the music stepping aside for it, the scene's bed and its
            //one-shots, which music the moment wants (the stack question, #46: the front end's loop plays exactly
            //while no session screen is on it) and the fireworks giving way to the fanfare — in that order, after
            //the celebrations have advanced and before the stack. See AudioDirector.Update for each step's why.
            //With the scenery off too (#808): the storm's flashes and the eruption's surge still light the island, so the
            //thunder and the rumble that answer them stay. (The Potato path has no renderer and stages none.)
            _audioDirector?.Update(elapsed, _scene, _sceneRenderer, _wallClock,
                !_screens.Contains<GameplayScreen>(), _gameplayScreen != null && _gameplayScreen.ThemeWanted, PauseMusicWanted,
                _screens.Contains<JukeboxPage>());

            //The very click that refocuses a windowed game would otherwise read as a fresh press against a
            //stale "released" state and fire an unintended shot, since input is not sampled while inactive.
            EdgeInputAllowed = IsActive && _wasActive;

            //What the score service has answered since the last frame (#546), before the stack updates, so a page
            //reading Online.Result sees an answer on the frame it arrives. A queue check when nothing has.
            _online.Update();

            //The whole frame is the stack's now: pending pushes and pops are applied, then the update walks
            //top-down until a screen freezes what is under it — which is how a pause stops the game and how
            //the front end keeps the backdrop turning under itself. Myra runs its click handlers in Draw, so
            //a page opened by a click lands here on the following frame, which is the deferred design.
            //The benchmark's play (#1018) is measured from here, above the stack: the page is not on it while the level plays
            if (_benchmarking) _benchmarkPage?.TickPlay();

            _screens.Update(gameTime);

            //How old the gun looks (#1253), after the stack: a level the stack just built is drawn at its own age this frame
            UpdateWearAge();

            //The camera's pose as the stack left it, when asked (#1198): after every screen that may write it this frame
            if (_logLens) LogLens();

            //The pad's own decay, and the one write to its motors a frame (#378, #188). Play's rumble belongs to play:
            //the frame a pause goes up or the level is left, whatever play started is silenced on the spot rather than
            //left to decay under a menu. The result page counts as play on purpose: it covers the gameplay screen without
            //leaving the stack (#241) and the star reveal it hosts is one of what this feature answers. Since #800 the
            //pad is otherwise allowed whenever the window is the active one, because the menus answer it too.
            bool inPlay = IsActive && _screens.Contains<GameplayScreen>() && !_screens.Contains<PausePage>();
            if (_rumbleWasInPlay && !inPlay) _audioDirector.Rumble.Silence();
            _rumbleWasInPlay = inPlay;

            //And the pad greeted when it arrives (#800) — at the start or plugged in later — off the snapshot the menus and
            //the play loop already take, or Windows.Gaming.Input's own list (which knows the pad during the logo, before
            //either polls). Only while active: a greeting played into a window that cannot vibrate is a greeting lost.
            if (IsActive) _audioDirector.Rumble.NotePad(_previousPad.IsConnected || PadMotors.HasPad);

            _audioDirector.UpdateRumble(elapsed, IsActive);

            //The backlit keyboard (#987), off the stack as it stands after this frame's update, beside the pad's motors
            UpdateKeyboardLights();

            //The command line's one-shot actions (#583), each once at its moment: the startup level, then the
            //celebrations, then the pages held back past the title card. See StartupScript.
            _startupScript.Step(this);

            //The first-launch note (#1083, #1255), then the first launch's one question, once the front end is the page the
            //player is on (#763). Not both on one frame: a push is applied on the next one, so on the frame the note is
            //opened the main menu is still Active and the question would go up over it (it did, on a build with a server)
            if (!ShowWelcomeOnce()) AskForNicknameOnce();

            //A page that has just arrived must not be handed a mouse button that was already held down when it
            //did. Myra keeps its own previous-state and is only fed input while a menu page is on top, so the
            //first frame a page is drawn it compares a held button against whatever the state was the last time
            //a menu had input — frames or minutes ago — and reads a press that never happened here. Pausing with
            //the fire button held does it: Escape pushes the pause page and the still-held click lands on
            //whichever entry is under the cursor. So the button has to be seen RELEASED once before Myra is fed
            //anything, which is the same rule _padTriggerReleased applies to a held trigger.
            //
            //Polled only while a menu is up and only until the button has been seen released, so a frame or so
            //per page. It is not the frame's only read of the mouse, whatever this said until #400's third pass:
            //the menu chrome takes one snapshot of its own (UpdateMenuChrome) and Myra polls the device itself
            //when the desktop renders. Nothing compares an edge across two of those reads, which is the hazard
            //BestPractices.md #5 is about; this one answers only "is the button up now". A page coming back from
            //standing aside for a takeover (#861) is disarmed the same way, by Draw on the frame it is first drawn again.
            if (_screens.Active != _lastActiveScreen)
            {
                _lastActiveScreen = _screens.Active;
                _menuClickArmed = false;
            }

            if (!_menuClickArmed && _screens.Active is MenuPage && Mouse.GetState().LeftButton == ButtonState.Released)
                _menuClickArmed = true;

            _wasActive = IsActive;

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            //Bottom-up down the stack to the lowest uncovered screen: the backdrop (or the gameplay screen)
            //runs the whole pipeline — the HDR target, the setting, its own 3D, the resolve — and the pages
            //above it draw nothing themselves, because their picture is the Myra desktop below.
            _screens.Draw(gameTime);

            //The FPS overlay: a component, in display space, after the resolve
            base.Draw(gameTime);

            //The Myra GUI renders last, on top of everything, straight to the back buffer (base.Draw and the
            //resolve leave it bound) — and only while a menu page is the active screen: Render also processes
            //Myra's own mouse and keyboard input, which may only happen where the game's own input has stood
            //down. There is one desktop and it holds the top page's tree, so nothing stale can be drawn.
            //
            //While the window is not focused it is laid out and drawn but NOT fed input: Mouse.GetState
            //reports the button and a window-relative position whether the window has focus or not, so a
            //click meant for another application that happens to land over where a menu entry is would
            //otherwise press it — and "Quit" would close a game nobody was looking at.
            //A page standing aside for a takeover (#861) draws only what it asks to: none of its tree, no scrim and no
            //focus prompt over the flight
            if (_desktop != null && _screens.Active is MenuPage { StandsAside: true } aside)
            {
                aside.DrawAside();
                _menuWasAside = true;
            }
            else if (_desktop != null && _screens.Active is MenuPage page)
            {
                //Back from standing aside (#861), the page is one that has just arrived as far as a held button goes: the
                //click that skipped the tour, or one landing on this very frame, must not press the entry under the
                //pointer. Disarmed here rather than in Update because the takeover ends inside the screens' update, after
                //the arming there has run, so this frame would otherwise feed Myra a press the page never saw arrive.
                if (_menuWasAside)
                {
                    _menuWasAside = false;
                    _menuClickArmed = false;
                }

                //The scrim under a page that dims a stopped game, drawn by the HOST's own batch rather than
                //as the Myra root's background (#114). Myra's paint stops short of the viewport's bottom edge
                //— its root lays out at the full height (measured: root 1600×900) and yet an identical plain
                //SpriteBatch quad reaches row 899 where the Myra-drawn background stops at 897, two rows at a
                //900 client and one at 700 — which left a thin strip of undimmed arena across the bottom of
                //every dimmed page. Drawing the scrim here keeps everything else as it was: the stack still
                //decides (DimsFrame), the desktop still puts the page's widgets over it, and the FPS overlay
                //(base.Draw, above) stays under it exactly as before.
                if (page.DimsFrame)
                {
                    OverlayBatch.Begin();
                    OverlayBatch.Draw(_scrimTexel,
                        new Rectangle(0, 0, GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height),
                        PAUSE_SCRIM);
                    OverlayBatch.End();
                }

                //Refitted here rather than off the resize event, so the one place it can be out of date is
                //the frame that is about to draw it — a fullscreen switch and a window drag both land here
                EnsureMenuLayout();

                //_menuClickArmed is the second reason to draw a page without feeding it input, and the reason it
                //reuses this branch rather than adding one: a page that has just arrived under a held button is
                //in exactly the position an unfocused window is in — it must be visible and it must not be
                //clickable yet. See where the flag is set for what it is guarding against.
                if (IsActive && _menuClickArmed) _desktop.Render();
                else
                {
                    _desktop.UpdateLayout();
                    _desktop.RenderVisual();
                }

                //What the page puts over its own tree (#926): the result page's NEW BEST, in its own colours and its own bounce
                page.DrawOverUi();

                //On a phone, the page's targets in millimetres once its tree is laid out (#1181): a line per tree, not per frame
                ReportTouchTargets(page);

                //A or Enter on the entry the cursor stands on (#799), over the page that has just laid it out
                DrawFocusPrompt();
            }
            //The benchmark's panel and skip hint over its play (#1018), as over a tour
            else if (_benchmarking && _screens.Active is GameplayScreen) _benchmarkPage?.DrawAside();

            //THE SHARP FOREGROUND LAYER GOES OVER EVERYTHING, the UI included (#242). It used to be composited
            //the moment the resolve finished, deliberately, so the HUD and the page's panels sat over the cup —
            //the owner ruled the other way on both halves of that: the sparkles should fall over the UI, and it
            //is fine for the cup to cover a panel. So the last picture the frame draws is this one, after the
            //Myra desktop above and before the screenshot writer below, which reads the back buffer and would
            //otherwise save a frame without the thing the page is about. A no-op on every frame that presented
            //nothing, which is nearly all of them.
            CompositeForegroundLast();

            //What a page writes over its own foreground (#827): the Top Players' names on the podium's steps, which the
            //composite above would otherwise cover
            if (_screens.Active is Screens.MenuPage { PresentsForeground: true } presenting) presenting.DrawOverForeground();

            //The grey ramp that shows the back buffer's depth to the eye (#859, the "ramp" argument), over everything
            //and before the screenshot writer - though a shot cannot show it, a PNG being 8-bit
            if (_ramp) DrawRamp();

            //The keyboard's calibration board names the colour it is showing (#1333, the "keytest" argument), over everything
            if (_keyTest) DrawKeyTest();

            //Last, so it counts a frame that has actually been drawn end to end
            if (_logFrameRate) LogFrameRate((float)gameTime.ElapsedGameTime.TotalSeconds);

            //A note's picture (#813): the frame the note page drew without itself, read back like a screenshot and for
            //its reason, before the screenshot so a shot asked for on this frame is not the one read first
            ServiceNoteShot();
            ServiceBenchmarkProbe();

            //And after even that, so a saved frame is the finished one — the scene, the overlay and whatever
            //page is over them (#191). It reads the back buffer, so it has to be the last thing in the frame
            //that touches the device.
            ServiceScreenshots();

            //A capture run (#946) writes its frame here, after everything else has touched the back buffer, and is not paced: its
            //game time does not follow the wall clock, so a frame is as fast as it can be drawn and read back, and the wait for the
            //compositor and the idle of the limiter would be time spent for nothing
            if (_capture != null)
            {
                ServiceCapture();
                return;
            }

            //Dead last, after the frame has been counted: the idle must not be inside anything the log
            //measures, or the instrument reads itself instead of the frame.
            PaceFrame();
        }

        /// <summary>
        /// Holds the frame to the display, between the last draw and the Present that MonoGame's <c>EndDraw</c>
        /// makes straight after <see cref="Draw"/> returns.
        /// <para>
        /// <b>Paced BY the compositor</b> (#448), and the wait belongs HERE, with the frame finished and its work
        /// already on the GPU — not at the top of the frame, where it stood until #634. The game presents through
        /// MonoGame's blt-model swap chain (PresentMon: <i>Composed: Copy with GPU GDI</i>), so DWM takes the newest
        /// finished frame at each composition and throws away any older one that finished in the same interval.
        /// Waiting at the top put the frame's whole GPU work after the wait, a few milliseconds into the interval,
        /// and a card that clocks itself down at 75 FPS took 7 to 17 ms over it: on the Moon's front end at
        /// 3840×1600 and 75 Hz, <b>195 of 596 frames were never shown</b> at Ultra and 196 of 594 at High
        /// (re-measured 2026-09-29; 204 of 745 and 164 of 597 on 2026-09-26), the rest shown in a 1-2-1-2 cadence.
        /// Low, whose GPU work stays under 11 ms, dropped none. Flushed here and waited on, the GPU runs through the
        /// wait and the Present lands just past a composition with the frame done. Without the flush D3D11 holds the
        /// commands until Present and the Moon still dropped 174 (2026-09-26).
        /// </para>
        /// <para>
        /// The wait is what steps the world evenly, too: MonoGame reads its clock at the top of the tick, so with
        /// the wait here that read comes just after the last wait ended and the elapsed is the compositor's own
        /// interval. With the wait at the top it was the refresh plus the difference in the last two frames' costs —
        /// 13.33 ± 1.0 ms, from 10.2 to 16.4, on the same front end (#634's first finding), which stepped the menu's
        /// orbit unevenly under an even display. The <c>[pace]</c> line of <c>logfps</c> is what says so.
        /// </para>
        /// <para>
        /// A NUMBER named — a benchmark's <c>fpscap=</c>, the player's Settings row, <c>nocap</c> — means that number
        /// and not the compositor's rate, so those runs idle on <see cref="FrameLimiter.EndFrame"/>'s clock alone,
        /// as does a compositor that refuses.
        /// </para>
        /// </summary>
        private void PaceFrame()
        {
            _frameLimiter.TargetHz = FrameLimitHz;

            //A running benchmark (#988) waits for nothing: the compositor's wait would hold it at the refresh as surely as the limit
            if (_fpsCap <= 0 && !_uncappedFps && !_benchmarking && _displayRefreshHz > 0)
            {
                _gpuFlush.Flush(GraphicsDevice);
                if (_frameLimiter.WaitForCompositor()) return;
            }

            _frameLimiter.EndFrame();
        }

        #region The frame-rate log (benchmarking)

        //Deliberately NOT TuneQualityToFrameRate's window, which is a latching probe: it measures the menu
        //until the frame rate settles and then stops watching on purpose (#62), which is exactly what a
        //benchmark must not do. This counts presented frames for as long as the process lives, in the menu and
        //in a level alike.
        //
        //It exists because nothing could measure this game from a script at all: the frame rate the player sees
        //is drawn and never logged, and InfoRenderer freezes its counter while the overlay is hidden. #64 asks
        //which part of the fixed per-frame cost is the expensive one, and that question cannot be answered
        //without a number a script can read.
        private readonly bool _logFrameRate;

        //"loglens" (#1198): the camera's pose once a frame, LogLens
        private readonly bool _logLens;

        private float _fpsWindow;
        private int _fpsFrames;

        //The spread of the frame's elapsed over the same window (#634): what the world was STEPPED by, frame to
        //frame, which the rate alone cannot say — 75.0 FPS reads the same whether every step was a refresh or the
        //steps ran from 10 to 16 ms round it. Double, because the variance is the small difference of two large sums.
        private double _paceSumSquares;
        private float _paceMin = float.MaxValue, _paceMax;

        /// <summary>
        /// The <c>loglens</c> line (#1198), once a frame and only on request: the wall clock, the screen on top of the stack, and
        /// the camera's base pose (no shake in it) and field of view as the stack's update left them. The session's lens and the
        /// result page's release write the same camera in turn, so a hand-over between the two is read off consecutive lines.
        /// </summary>
        private void LogLens()
        {
            Vector3 position = _camera.BasePosition, target = _camera.BaseTarget;

            Console.WriteLine(FormattableString.Invariant(
                $"[lens] t {_wallClock:F3} {ActiveScreenName} pos {position.X:F3},{position.Y:F3},{position.Z:F3}")
                + FormattableString.Invariant(
                $" target {target.X:F3},{target.Y:F3},{target.Z:F3} fov {MathHelper.ToDegrees(_camera.FieldOfView):F2}"));
        }

        /// <summary>
        /// Writes one line a second: the frame rate and every setting that changes what it means, so two runs —
        /// or two machines — can be compared without having to remember what each was launched with. A
        /// <c>[pace]</c> line and an <c>[alloc]</c> line follow it.
        /// </summary>
        private void LogFrameRate(float elapsed)
        {
            _fpsWindow += elapsed;
            _fpsFrames++;
            _paceSumSquares += (double)elapsed * elapsed;
            if (elapsed < _paceMin) _paceMin = elapsed;
            if (elapsed > _paceMax) _paceMax = elapsed;

            if (_fpsWindow < 1f) return;

            //What the frame thread allocated over the window (BestPractices.md §3), read before this method builds its
            //own lines and re-based after them, so the logging's strings are not counted
            long allocated = GC.GetAllocatedBytesForCurrentThread() - _allocBase;
            int collections = GC.CollectionCount(0) - _gen0Base;

            //Divided by the window actually measured rather than assumed to be a second. At the frame rates this
            //exists to measure a single frame overshoots by more than a tenth of it, and calling that "frames
            //this second" would be wrong by the same tenth.
            //The city's drawn/total is on the line for the same reason everything else here is: it changes what
            //the number means, and it is the one figure that says whether the frustum cull is doing anything
            //from where the camera happens to be standing (see City.PrepareVisible).
            string city = (_scene == SceneKind.City || _scene == SceneKind.NeonCity) && _city != null
                ? $", city {_cityVisible}/{_city.Buildings.Length}, roofs {_rooftops?.LastDrawn ?? 0}/{_rooftops?.Total ?? 0}"
                : string.Empty;

            int limit = FrameLimitHz;

            //The frame time beside the rate (#374), and on this line as well as the Testbed's because the two
            //are deliberately the same shape: every figure this project writes down is in milliseconds, and a
            //hand conversion of the rate is an arithmetic step between the instrument and the record.
            float milliseconds = _fpsWindow / _fpsFrames * 1000f;

            Console.WriteLine($"[fps] {_fpsFrames / _fpsWindow:F1} ({milliseconds:F2} ms) — {_scene}, dome {_skyDome}, ssaa {_supersampleFactor}x"
                //The tier itself, and the two of its entries that are invisible in a still: the samples the
                //scene target actually carries (#298 — the count the target was BUILT with, not the one asked
                //for, a driver being free to clamp it), and whether the scene extras are the authored ones.
                //On the line for the same reason everything else on it is: a run that varies the tier can
                //only be believed if it says which rung it was on, and neither of these two shows up in a
                //screenshot at all.
                + $", {_quality.ToString().ToLowerInvariant()}"
                + $", msaa {_pipeline?.SceneTarget?.MultiSampleCount ?? 0}x"
                + $", detail {(_sceneRenderer?.SceneDetail > 0.5f ? "full" : "reduced")}"
                //The sun shadow map as built (#484): Ultra's one entry is its size, and nothing else says it
                + $", shadow {(_sceneRenderer?.ActiveShadowMapSize is int map && map > 0 ? map.ToString() : "off")}"
                + $", {GraphicsDevice.PresentationParameters.BackBufferWidth}x{GraphicsDevice.PresentationParameters.BackBufferHeight}"
                //The size the 3D is drawn at (#801), after the back buffer's so the benchmark scripts' match on it holds
                + $", render {_renderSize.X}x{_renderSize.Y}"
                //"vsync" left the line with #270 — the game does not vsync any more, and a line that still
                //said so would misreport the one setting that decides what the number even means. What it
                //carries instead is the limiter's actual target, and where that target came from, so a run
                //held at the refresh cannot be mistaken later for a free one or for a benchmark's own cap.
                + $", limit {(limit > 0 ? $"{limit}{(_fpsCap > 0 ? " (fpscap)" : " (refresh)")}" : "off")}{city}");

            //Its own line rather than a field on the one above, whose shape the benchmark scripts parse. Invariant,
            //so the figures read the same in every locale a script runs under.
            double mean = _fpsWindow / (double)_fpsFrames;
            double deviation = Math.Sqrt(Math.Max(0.0, _paceSumSquares / _fpsFrames - mean * mean));
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[pace] elapsed {0:F2} ms, sd {1:F2}, {2:F1}-{3:F1}",
                mean * 1000.0, deviation * 1000.0, _paceMin * 1000f, _paceMax * 1000f));

            //The frame thread's managed allocation (BestPractices.md §3): a steady figure here is a per-frame
            //allocation, and a gen0 count that climbs is the hitch it becomes. The first window counts everything
            //since the process started, the load included, so it is skipped.
            if (_allocBase > 0)
                Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[alloc] frame thread {0} B a frame ({1} B over {2} frames), gen0 collections +{3}",
                    allocated / _fpsFrames, allocated, _fpsFrames, collections));

            _fpsWindow = 0f;
            _fpsFrames = 0;
            _paceSumSquares = 0.0;
            _paceMin = float.MaxValue;
            _paceMax = 0f;
            _allocBase = GC.GetAllocatedBytesForCurrentThread();
            _gen0Base = GC.CollectionCount(0);
        }

        //Where the [alloc] line's window starts: the frame thread's allocated bytes and the gen0 count, read after the
        //previous window's lines were written
        private long _allocBase;
        private int _gen0Base;

        #endregion

        protected override void UnloadContent()
        {
            //First, and unconditionally: vibration is a device state, not a frame state, and the pad does not
            //know the process is about to leave (#378). Direct rather than through the rumble mixer — there is no more
            //frame for a mixer to decay over, only one last word to the device. Not where PadMotors replaces it: on Android
            //MonoGame's call shakes the pad at full for half a second whatever it is asked, a zero included (#1048).
            if (!PadMotors.ReplacesSetVibration) GamePad.SetVibration(PlayerIndex.One, 0f, 0f);

            //And the trigger motors, which only Windows.Gaming.Input reaches (#188)
            PadMotors.TrySet(0f, 0f, 0f, 0f);

            //Not a GPU resource, but it holds the process's timer resolution at 1 ms while it is limiting
            //anything, and timeBeginPeriod has to be paired with timeEndPeriod (#270)
            _frameLimiter.Dispose();

            //An attempt still open when the game closes was left mid-level (#709): counted now, while the online client
            //can still take the change into its outbox, which it does as it stops below
            _gameplayScreen?.AbandonAttempt();

            //The score submitter stops without waiting: a clear in flight is still in the outbox and goes again at
            //the next start (#546)
            _online?.Dispose();

            //And the play counts' last write of Stats.json, waited for a moment (#709)
            _playStats?.Dispose();

            //And the note sender, the same way: a note in flight is in its outbox (#813), and the benchmark's (#988)
            _notes?.Dispose();
            _benchmarkResults?.Dispose();

            _pipeline?.Dispose();
            _spriteBatch?.Dispose();
            _scrimTexel?.Dispose();

            //The three sphere meshes and the three renderers' instance buffers, in one call — but not the
            //shared instancing effect they draw through, which the content manager owns
            _balls?.Dispose();

            //The barrel's mesh and its instance buffer, in one call — but not the shared instancing effect,
            //which the content manager owns and the balls, the city, the island and the ceiling all use
            _cannonRig?.Dispose();
            _partyHat?.Dispose();

            //The dome's two buffers and its owned BasicEffect — not the sky effect, which the content
            //manager owns — and the sky's display-resolution target
            _sky?.Dispose();
            _skyPass?.Dispose();
            _unitBox?.Dispose();
            _cityRenderer?.Dispose();
            _rooftops?.Dispose();
            _streets?.Dispose();

            //The island's three meshes, both of its procedural textures and all five of its renderers, in one
            //call — everything the component made
            _island?.Dispose();

            //Every mesh, renderer and procedural texture of the forest scatter, likewise in one call
            _forestScatter?.Dispose();
            _auroraScatter?.Dispose();
            _forestFireflies?.Dispose();
            _forestLamps?.Dispose();
            _cloudVolumes?.Dispose();
            _ceilingPlate?.Dispose();
            _ceilingRigging?.Dispose();
            _menuCeilingRigging?.Dispose();

            //The self-lit backdrops own their own meshes, particle buffers and effects
            _sceneRenderer?.Dispose();

            //The menu: the Desktop holds the widget tree, and each FontSystem holds the glyph atlases it
            //rasterized for the sizes that were asked of it
            _desktop?.Dispose();
            _menuFontSystem?.Dispose();
            _menuFontSystemBold?.Dispose();
            _menuFontSystemDisplay?.Dispose();
            _menuFontSystemPrompt?.Dispose();
            _menuFontSystemShadow?.Dispose();
            _menuFontSystemPromptShadow?.Dispose();

            //The session: the simulation, the contact events, the dispatcher, the pool and the shot-trail
            //buffers all live on the gameplay screen now, which disposes them in the order they need
            _gameplayScreen?.DisposeResources();

            //The synthesized SFX buffers, the beds, the About page's player and the music were built in
            //LoadContent and outlive every session (#583: one owner, AudioDirector).
            _audioDirector?.Dispose();
            _fireworks?.Dispose();
            _confetti?.Dispose();
            _trophy?.Dispose();
            _winners?.Dispose();
            _titleWordmark?.Dispose();

            base.UnloadContent();
        }
    }
}
