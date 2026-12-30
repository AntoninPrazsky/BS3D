using BepuPhysics;
using BepuPhysics.Collidables;
using BS3D.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.BS3D.Scoring;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using Prazsky.Core.Screens;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

//BepuUtilities is deliberately NOT imported: it carries its own Matrix and MathHelper, which would make every
//existing use of the XNA ones in this file ambiguous. Nothing here needs a type out of it any more — the
//worker pool that was the one such type is PhysicsWorld's since #76. Bepu's own vectors are System.Numerics
//and every crossing is a named call — MonoGame's own ToNumerics outbound, Prazsky.Core.Tools' matching ToXna
//inbound (see CLAUDE.md, "Conventions", and that extension's remarks on why not the implicit conversion).

namespace BS3D.Screens
{
    /// <summary>
    /// A level being played — the <b>session</b>, on the same stack the menus live on (#65). Everything that
    /// exists only between "Play" and the level's end is here: the Bepu simulation and its contact handling,
    /// the cluster, the gun and its magazine, the shot and its trails, the game camera and precise aim, the
    /// HUD and the scoring wiring, and the level install/clear/lose logic.
    /// <para>
    /// <see cref="BS3DGame"/> is the host it stands in: the device, the content, the shared setting (sky,
    /// scene, city, island, drain) and the post-processing pipeline all outlive a session and stay there.
    /// <see cref="Draw"/> runs the frame's sequence itself, asking the host for the pieces — which is what
    /// lets a pause be a screen pushed <i>over</i> this one: the manager goes on drawing this screen
    /// underneath it (<see cref="Screen.DrawsUnderlying"/>) while no longer updating it, and the frozen frame
    /// the player pauses on is simply this screen, still drawn. The result page, and the campaign finale pushed in its
    /// place, are the exceptions and deliberate ones — they let this screen go on updating so the arena stays alive
    /// behind the numbers (#241); see <see cref="UpdateUnderResult"/> for the half of the frame that runs there.
    /// </para>
    /// <para>
    /// One instance is held for the life of the game, like the menu pages; <see cref="BuildLevel"/> and
    /// <see cref="TearDown"/> are what a session's lifetime actually is. "Is there a game to continue" is
    /// <see cref="IsBuilt"/>, not whether this screen happens to be on the stack — the main menu keeps the
    /// session alive while this screen is off the stack entirely.
    /// </para>
    /// <para>
    /// <b>Partial across nine files</b> since #72. This one holds the state and the two overrides that order
    /// it: every field, the constructor, <see cref="CoveredChanged"/>, <see cref="Update"/> and
    /// <see cref="Draw"/>. <b>No state moved</b> — the fields stay here on purpose, because which partial
    /// "owns" a field is a claim the code cannot enforce and several are read by four of them.
    /// <c>.Session.cs</c> is a session's lifetime, <c>.Physics.cs</c> the Bepu world and its fixed step,
    /// <c>.Ceiling.cs</c> the descending plate's state machine, <c>.Rules.cs</c> the level's rules and its end,
    /// <c>.Input.cs</c> the player's doing, <c>.Camera.cs</c> the lens and the gun's stance, <c>.Draw.cs</c>
    /// the balls in the frame. (<c>.Ripple.cs</c>, the wave a landing sends through the cluster, has left as a
    /// real object: it is <see cref="ClusterRipple"/> in <c>Prazsky.BS3D.Physics</c> since #582.)
    /// <see cref="Update"/> stays here for the same reason <c>BS3DGame.LoadContent</c> does: it is an ordered
    /// script whose order <i>is</i> the behaviour — the step, then the landings it produced, then the
    /// cinematic gate, then the clear, then the loss, then the tear-down — and this is the one place that can
    /// be read end to end. The extractions the split stages are named on the partials that hold them.
    /// </para>
    /// </summary>
    internal sealed partial class GameplayScreen : Screen, IFrameBlurSource, IStandingGun
    {
        private readonly BS3DGame Game;

        /// <summary>
        /// The command line's testing levers for play (#582) — forced streak, wildcard cadence, power-ups, the
        /// laser net, a staged line loss, scheduled detonations, the tutorial mode, a ball-style override, a
        /// pinned level file and the session seed — handed over once, at construction, rather than read off the
        /// host one property at a time. Every member is at its "nobody said" value on a player's launch.
        /// </summary>
        private readonly SessionTestOptions _test;

        //How far through _test.DetonateSeconds the run has got. The screen outlives every level, as the host's
        //cursor did before #582, so a schedule runs once per launch and not once per level.
        private int _detonateNext;

        //Forwarders for what the frame borrows from the host every few lines, so the session's own code reads
        //undisturbed: the one camera (the menus orbit it, this screen poses it), the wall clock everything
        //alive runs off, and the device.
        private RecoilCamera Camera => Game.Camera;
        private float WallClock => Game.WallClock;

        /// <summary>
        /// The world's clock (#1330): the wall clock less every second a line loss's slowed beat took out of the world, so the
        /// net, which runs off a clock rather than being stepped, slows with the cluster it is cutting. The same as the wall
        /// clock's pace everywhere else, and an offset from it that only grows.
        /// </summary>
        private float WorldClock => WallClock - _slowedAway;
        private float _slowedAway;
        private GraphicsDevice GraphicsDevice => Game.GraphicsDevice;

        /// <summary>
        /// True once the physics world, the ceiling body and the cluster have been built. They are built on
        /// the first "Play" rather than at load — the simulation is the expensive part of starting up, and
        /// there is no point paying for it before the player has chosen to play. It is also what tells the
        /// main menu whether there is a session to go back to.
        /// </summary>
        internal bool IsBuilt { get; private set; }

        /// <summary>
        /// Whether coming back to this session from the main menu should bring its theme back: a level is standing and it
        /// is still being played (<see cref="LevelPhases.WantsTheme"/>). A Continue into the win's beat or into the line
        /// loss's would start a theme that the ending had already taken away.
        /// </summary>
        internal bool ThemeWanted => IsBuilt && LevelPhases.WantsTheme(_phase);

        /// <summary>Which entry of the level set the current session is playing.</summary>
        internal int LevelIndex => _run.Index;

        /// <summary>
        /// The attempt as the pause's level card on the phone tells it (#1184): the balls left to shoot (null on a level without
        /// a budget), the score so far, and the balls the level started with, which price its stars (<c>StarRating</c>).
        /// </summary>
        internal (int? BallsLeft, int Score, int LevelBalls) RunSoFar => (_run.Score.ShotsRemaining, _run.Score.Score, _run.InitialBallCount);

        /// <summary>The board of the attempt standing (#549), or null for the built-in fallback: what a skip is counted on (#709).</summary>
        internal LevelIdentity LevelIdentity => _run.Identity;

        /// <summary>Whether nothing of the attempt standing leaves this machine (<see cref="LevelRun.KeptOffline"/>), the skip offered over it included.</summary>
        internal bool KeptOffline => _run.KeptOffline;

        #region The game camera

        //Narrow, like the Testbed's game camera and for the same reason: from down behind the gun the
        //barrel and the cluster are close together in the frame, so it can close in on the cluster.
        internal static readonly float GAME_FOV = MathF.PI / 4.2f;

        //How far back the camera stands and how high it aims. Both are SOLVED per level and per display
        //(FitCannonAndGameCameraToLevel, over GameCameraFit.Solve) rather than tuned, because both of their
        //inputs move underneath a fixed number: the field is sized per level, and the frustum per display.
        //These defaults only cover the frames before the first level is installed, and nothing seeds itself
        //off them — the solve seeds round one off where the gun already stands.
        //
        //Every dial of the fit is GameCameraFit's, shared with the Testbed since #76: the lens's drop below
        //the trunnions, the fraction of the frustum it may fill, the gun's stand-off in front of the lens and
        //the three lower bounds that override it (the field's footprint, the drain's mouth and the steepest resting aim). Their
        //whys are on those constants.
        private float _gameCameraDistance = 34f;
        private float _gameCameraTargetY = 3.5f;

        #endregion

        #region Precise aim (ADS)

        //Precise aim, on the right mouse button, the gamepad's left trigger or the touch screen's button: the lens
        //leans in over the barrel and looks straight down the bore, so the shot goes where a screen-centre crosshair
        //points and a cell on the far side of the cluster can actually be picked out. The next press eases it back
        //(#1054), or letting go under Settings' Hold.
        //
        //It is the deliberate inverse of the overview's rule that the view does not ride the aim, and that is
        //what makes it worth having: how much of an angle onto the map the overview can give is fixed by
        //where the camera stands (a camera behind the gun is always further out than the gun, so it always
        //sees the cluster flatter than the barrel does), while a lens looking *along* the aim sees whatever
        //the barrel points at, head-on.
        //
        //The lean itself is PreciseAim's, shared with the Testbed since #76: every dial (the set-back behind
        //the muzzle, the lift over the bore, the narrower lens, the island floor under it, the convergence
        //clamp and the ease), the one reversible blend and the held-button read. It hands this frame's pose
        //back as a VALUE and touches no camera, which is what lets the drop cinematic go on lerping over the
        //top of it — see UpdateCamera.
        //
        //What stays here is the frame's hold and pull and their gates: the window's focus, a running cinematic
        //and a screen pushed over this one all clear them, and PreciseAim.Step is called on unheld frames too,
        //which is how the lean eases out rather than dropping. The toggle and the press that flips it are
        //LeanInput's, and those gates clear only the hold and its pull: a lean toggled in is kept through them.
        private readonly PreciseAim _preciseAim = new();
        private bool _adsHeld;

        /// <summary>
        /// Lets precise aim go: the hold, its pull and the toggle (#1076), at a level's decision and every frame after it. A
        /// covered screen, a lost focus and a camera takeover let go of the hold and its pull alone: a lean toggled in is kept
        /// through them and comes back as it was. The toggle is also let go at a level's start (<see cref="BuildLevel"/>) and once
        /// a switch of the mode in Settings is seen, at the resume (<see cref="CoveredChanged"/>) or by the frame's read
        /// (<see cref="LeanInput"/>, #1140).
        /// </summary>
        private void ReleaseLean()
        {
            _adsHeld = false;
            _adsPull = 0f;
            _lean.Release();
        }

        //How far the lean is asked for, 0 to 1 (#520): the left trigger's pull, or 1 for the right button. What the
        //lens follows; _adsHeld is the yes-or-no the lessons and the dozing gun ask of it. Cleared wherever it is.
        private float _adsPull;

        //THE SLEEPING GUN (#230): an easter egg, seen and heard and touching nothing a gate measures — see DozingGun.
        //What it is told each frame is whether the player touched anything, read off state this screen already
        //has (the aim, where the gun stands, the shots fired, a key, a button, the lean) rather than a second poll.
        private readonly BS3D.Effects.DozingGun _dozing = new();

        //And #230's secret shot code (see SecretShotCode), fed from OnShotSpent and OnBallLanded
        private readonly Prazsky.BS3D.Scoring.SecretShotCode _shotCode = new();

        //How far above the trunnions a snore's Z starts, in world units: clear of the barrel's own top
        private const float SNORE_LIFT = 1.4f;
        private Vector3 _dozeAim, _dozeStand;
        private int _dozeShots;

        //Whether the carriage was being driven this frame (A/D or W/S), kept for the length of one update so
        //the combination lesson can read it together with _adsHeld (#460). The two halves are read in
        //different parts of the update, and the gesture being taught is holding them AT ONCE.
        private bool _carriageMoving;

        //Peak defocus amount at a full lean (#214) — what the periphery reaches while the frame's centre is
        //held in focus by the shape (PostProcessPipeline.Resolve's defocusFocus; the falloff itself lives in
        //Tonemap.fx). Well under the result page's 1: at 1 the edges are a field of colour and glow, which is
        //a page over a finished level, not a lens being aimed — ADS is a lean-in, not a scope, and its blur
        //has to match that restraint. The blur's radius scales with this too, not only its mix.
        private const float ADS_DEFOCUS = 0.5f;

        //The session's IFrameBlurSource answer — the same question MenuPage.FrameBlur answers for a page,
        //asked by BS3DGame.FinishSceneDraw while this screen is the active one. The amount rides the ADS
        //blend directly: the lean and the focus are one gesture, they land and release together, and the
        //gates that clear the lean while this screen stays active (a cinematic, a lost window) take the
        //blur out with it on the blend's own ease. A screen pushed OVER this one is the exception — a
        //covered session stops updating, so its answer simply stops being asked and the incoming page's
        //ramp starts from sharp (see "The end of a level goes out of focus" in docs/game-feedback.md).
        //The shape is 1: precise aim's periphery-only lens, the aimed centre held in focus.
        float IFrameBlurSource.FrameBlur => _preciseAim.Blend * ADS_DEFOCUS;
        float IFrameBlurSource.FrameBlurFocus => 1f;

        /// <summary>
        /// How far the frame's <b>overlay</b> — the HUD and the crosshair, drawn in display space after the
        /// resolve — goes out of focus this frame (#438): the blur of the page standing over this screen, and
        /// only a page's. The session's own answer above is a lens leaning in, and the readouts are not seen
        /// through that lens: they are on the glass, and they stay sharp while the periphery softens behind
        /// them. A page's blur is the whole frame going soft because the menu is now the subject, and a HUD
        /// left pixel-sharp inside it read as a fault — the owner's report was the score's count-up hanging
        /// crisp over a paused, blurred arena. In practice this is the pause's ramp and the pages that inherit
        /// it (Settings and Scene over a pause, <c>MenuPage.FrameBlur</c>'s default): the result page blurs
        /// too, but the overlay is gone by then (see <see cref="Draw"/>). Zero while this screen is active,
        /// which is every frame of play, so the direct draw costs what it always did.
        /// </summary>
        private float OverlayBlur =>
            Manager?.Active is IFrameBlurSource page && !ReferenceEquals(page, this) ? page.FrameBlur : 0f;

        #endregion

        #region The in-play HUD (display space, after the resolve)

        /// <summary>
        /// Score, streak, balls left and the awards flying into the corner. Its own class — see
        /// <see cref="PlayHud"/> for why, and for the whole of how it looks and moves; this screen only feeds it
        /// the events it animates and gives it the frame to draw into.
        /// </summary>
        private readonly PlayHud _hud;

        /// <summary>
        /// The tutorial's lessons and their card (#189): what the first two chapters teach (#666) and how far it has got.
        /// Its own class for the HUD's reason — it is the feel of being taught, and the part most likely to be
        /// retuned — and it draws nothing: the HUD draws what it reads there. This screen feeds it the events
        /// (a shot, a landing, a hold, the glass stepping, the net lighting) and the frame.
        /// </summary>
        private readonly Tutorial _tutorial;

        /// <summary>
        /// The "fire" chip for a player who has stopped, in the first five levels (#925): the rules are its own class, this
        /// screen tells it when a shot leaves and when something else has the player's attention, and the HUD draws it.
        /// </summary>
        private readonly FireHint _fireHint = new();

        /// <summary>
        /// The warning at the last three shots (#1292): its rule and its clock, and the camera's glance at the barrel that goes with
        /// it. <see cref="StepLastShots"/> feeds them and fires the five parts.
        /// </summary>
        private readonly LastShotsWarning _lastShots = new();

        //The line's alarm at the frame's and the keyboard's edges (#1357), and whether this frame held it (HoldLineDanger)
        private readonly LineAlarm _lineAlarm = new();
        private bool _lineAlarmHeld;
        private readonly BarrelGlance _barrelGlance = new();

        /// <summary>
        /// When the precise-aim hint is due (#1012): told of every shot fired, from the lean or not, and of how every shot
        /// resolved; the card itself is the tutorial's (<see cref="Tutorial.Lesson.AimHint"/>). Its run of misses starts again
        /// with each level.
        /// </summary>
        private readonly PreciseAimHint _aimHint = new();

        //The crosshair: four bars around a clear centre, struck from a white texel it makes itself. Its own
        //component since #76 — the bars, their size on the screen, the premultiplied white they are drawn in
        //and the skip below a hundredth of an opacity are all Crosshair's, and the Testbed draws the same one
        //now instead of loading a bitmap. Session-owned, like the laser net: it is made with the device up
        //and released with the session's own resources, and the host's white texel that existed only to feed
        //it went with the hoist.
        //
        //What stays here is when it is shown at all — only as precise aim leans in, because only then does
        //the lens look along the shot; in the overview a screen-centre mark would point at nothing in
        //particular — which is the blend handed to Draw.
        private readonly Crosshair _crosshair;

        #endregion

        #region Physics

        //BepuPhysics 2. The cluster is real: bodies held to each other and to the ceiling by BallSocket
        //constraints, a shot is a body thrown at it, and the island's drain is a collision mesh balls run
        //down. All of it comes from Prazsky.BS3D.Physics, which the Testbed uses unchanged — the hardware
        //itself (the worker pool, the buffer pool, the simulation, the contact stream, the order they are
        //built and torn down in and the mandatory order inside one step) is PhysicsWorld's since #76. What
        //stays here is the stepping POLICY below, which is deliberately not the Testbed's.
        private PhysicsWorld _world;
        private BallContactEventHandler _eventHandler;

        //Each step's contact work, handed to PhysicsWorld.Step as the work that belongs INSIDE the step. Built
        //once and held rather than written at the call site: a lambda allocates a fresh delegate every time it
        //is evaluated, and this one is evaluated up to PHYSICS_MAX_STEPS_PER_FRAME times a frame. It reads
        //_eventHandler out of the field rather than binding the instance the field happens to hold, so it
        //survives the handler being rebuilt per level. Assigned in the constructor because an instance field
        //initializer may not reference another instance member (CS0236).
        private readonly Action _processContacts;

        /// <summary>
        /// This frame's gravity wells (#332) — refreshed once in <c>StepPhysics</c>, read by the steps that
        /// follow it and by the aim preview drawn after them. One snapshot for both, which is the whole
        /// contract; see <see cref="GravityWells"/>.
        /// </summary>
        private readonly GravityWells _gravityWells = new();

        /// <summary>
        /// The knots of this frame's previewed flight (#332) — the muzzle, the segments the solver walked, and
        /// the touch. One or two entries on every level without wells, which is the beam it always drew;
        /// several when a well bends the shot, and then the beam is drawn as a chain along them.
        /// <para>
        /// Held as a field and refilled rather than allocated per frame: this is the aim path, which runs every
        /// frame the gun is pointed, and <c>BestPractices.md</c> §3 is about exactly that.
        /// </para>
        /// </summary>
        private readonly List<Vector3> _previewPath = new(16);

        /// <summary>
        /// The physics step, held <b>fixed</b> — and this is the one place the game deliberately does not do
        /// what the Testbed does. The Testbed takes one step of <c>min(frameTime, 1/60)</c> per rendered frame,
        /// which means the simulation runs in slow motion below 60 FPS (at 30 FPS everything moves at half
        /// speed) and with a dt that varies with the display and the load above it. Bepu's own guidance is to
        /// keep the timestep constant, and this project's rule is that nothing about gameplay may depend on the
        /// frame rate — the game runs with <c>IsFixedTimeStep = false</c> and offers <c>nocap</c>, so it is
        /// exactly the configuration that breaks under. The frame time is accumulated instead and spent in
        /// whole steps of this length — <see cref="PhysicsWorld.FIXED_TIMESTEP"/>, the one copy the aim
        /// preview's curved solver integrates at too (#585).
        /// </summary>
        private const float PHYSICS_TIMESTEP = PhysicsWorld.FIXED_TIMESTEP;

        /// <summary>
        /// How many steps one frame may spend at most. Without a ceiling a frame that hitched — a shader
        /// compile, a window drag, a breakpoint — would try to catch up the whole gap at once, take even longer
        /// doing it and fall further behind: the simulation would spiral instead of recovering. Past this the
        /// remaining time is dropped on the floor and the world simply runs slow for that one frame, which is
        /// the right trade for a game.
        /// </summary>
        private const int PHYSICS_MAX_STEPS_PER_FRAME = 4;

        /// <summary>
        /// The ceiling of a capture run's frame (#946). A capture steps a fixed time a frame, so no frame hitches and none has a gap
        /// to catch up, and the cap above would only cut a slow capture rate short (30 FPS is four steps a frame, 24 is five: the world
        /// would run at four fifths of its speed). Sixteen holds every rate <see cref="BS3D.Capture.CapturePlan.MIN_FPS"/> and up.
        /// </summary>
        private const int CAPTURE_MAX_STEPS_PER_FRAME = 16;

        private float _physicsAccumulator;

        //The seconds this level's world has lived: it counts fixed steps from zero with each world (BuildPhysicsWorld), so it stops
        //with the world under a pause. The wind gusts on it (#95), a retry meeting the same gusts in the same order, and the balls
        //going into water are heard on it (#1419), a cut paused in mid-fall staying one splash.
        private float _livedSeconds;

        //The air wind= hangs this level in, None in every player's session (#1427); set in BuildPhysicsWorld
        private Prazsky.BS3D.Physics.WindField _wind;

        //Simulated seconds the last StepPhysics actually ran: whole steps, at most PHYSICS_MAX_STEPS_PER_FRAME of
        //them. Below 30 FPS that is less than the frame's elapsed, and the rules that judge the simulation read
        //this rather than the wall clock (#577).
        private float _simulatedThisFrame;

        /// <summary>
        /// Where the drawn frame sits between the last physics step and the next one due — the accumulator as
        /// a fraction of <see cref="PHYSICS_TIMESTEP"/>, written by <c>StepPhysics</c> and read by everything
        /// that draws a ball (#293). 1 draws live poses; see <c>PhysicsBall.InterpolatedPose</c>.
        /// </summary>
        private float _renderAlpha = 1f;

        /// <summary>
        /// Below this a ball has left the game: it has run down the drain and out of the bottom of the funnel,
        /// or fallen off the island's edge into the city. Well under <see cref="ArenaIsland.FUNNEL_BOTTOM_Y"/>, so
        /// a ball that goes down the hole falls a visible distance before it is culled rather than winking out
        /// in the mouth of the drain.
        /// </summary>
        /// <remarks>
        /// Internal rather than private since #192: the plane is this screen's own physics rule, but the fade
        /// that softens the cull is pushed once a frame by <see cref="BS3DGame.BeginSceneDraw"/> — which runs
        /// for the front end too, so it needs the value even on frames this screen never draws — rather than
        /// duplicated as a second literal there.
        /// </remarks>
        internal static readonly float KILL_PLANE_Y = -42f;

        #endregion

        #region The cluster

        //The fallback level, used only when no level file can be read (see BS3DGame.LoadLevelSet): a stepped
        //square pyramid hanging point-down. The top level is the full FALLBACK_X × FALLBACK_Z base and each
        //level under it is half a unit narrower on every side, so the side count steps 9, 8, 7 … 1 and the
        //flanks come out straight. Half a unit rather than a whole cell, because consecutive levels are offset
        //by +0.5 in X and Z: shrinking by a cell per level puts every second level half a unit off the axis
        //and the flank zig-zags. It is the shape the game shipped with before it read levels off disk, kept so
        //a missing or broken Levels directory still gives something to play rather than an empty field.
        private const byte FALLBACK_X = 9;
        private const byte FALLBACK_Z = 9;

        //One level per half-unit of the base's half-extent, plus the apex — exactly FALLBACK_X of them. The
        //base is square on purpose: a rectangular one would run out of width on its narrow axis first and
        //finish as a ridge rather than a point.
        private const byte FALLBACK_LEVELS = FALLBACK_X;

        //Empty field levels below the layout: the room the cluster grows into as shot balls attach under it,
        //which is how a map file's field is taller than the layout hanging at its top.
        private const byte FALLBACK_EXTRA_LEVELS = 7;
        private const byte FALLBACK_FIELD_LEVELS = FALLBACK_LEVELS + FALLBACK_EXTRA_LEVELS;

        //Fixed, so the fallback is the same pile every run
        private const int FALLBACK_SEED = 20260726;

        //What the magazine loads when a map carries no balls at all. A real level's colours are read off the
        //map itself — loading a colour that is nowhere in the cluster is a shot that cannot be spent, so the
        //queue can only be built from what is actually up there.
        internal static readonly BallType[] DEFAULT_BALL_TYPES =
            { BallType.Type1, BallType.Type2, BallType.Type3, BallType.Type4 };

        /// <summary>
        /// How many balls of each type are still hanging, indexed by <c>(int)BallType - 1</c>. Recounted off
        /// the map every time the cluster changes, which is the only thing that can change it: the magazine
        /// may only ever load a colour whose count is above zero.
        /// <para>
        /// Recounted rather than maintained incrementally, deliberately. The walk is the field's cell count —
        /// 1500 for <c>One.json</c> — and it runs when a shot lands, not per frame; carrying a running total
        /// through the release path, the attach path and the second-ring fallback would be three places to get
        /// wrong in exchange for microseconds nobody can measure.
        /// </para>
        /// </summary>
        private readonly int[] _ballsOfType = new int[BallRenderSet.TYPE_COUNT];

        /// <summary>
        /// The lowest level each colour's matchable balls hang at, by colour less one, taken in the same walk as
        /// <see cref="_ballsOfType"/> (<see cref="MagazineDeal.Census"/>). What says whether a colour hangs inside the band
        /// a tall level's gun is held to (<see cref="DealReachTop"/>, #1268).
        /// </summary>
        private readonly int[] _lowestLevelOfType = new int[BallRenderSet.TYPE_COUNT];

        /// <summary>
        /// <see cref="_ballsOfType"/> as the level was built, before any shot: <b>the level's palette</b>, which is what the
        /// magazine deals from once the field is empty (<see cref="MagazineDeal.Draw"/>, #1351). Every clear deals there,
        /// and the spare volley fires those rounds, so they are seen.
        /// </summary>
        private readonly int[] _startingBallsOfType = new int[BallRenderSet.TYPE_COUNT];

        /// <summary>
        /// Where the lattice frame meets the world, and the <b>only</b> place it does on the drawing side.
        /// <para>
        /// Y hangs the top of the field at <see cref="FIELD_TOP_Y"/> — or higher, when the field is deep
        /// enough that its bottom level would otherwise start past the death line (see
        /// <see cref="FIELD_FLOOR_MARGIN"/>): a cell's height is its level index over √2, so without an
        /// offset every map would hang at its own depth rather than in one frame.
        /// </para>
        /// <para>
        /// X and Z put the middle of the field's top level on the axis the gun orbits and the camera looks
        /// down, correcting the residual <see cref="BallsMap.Center"/> leaves behind (it centres on the top
        /// level's <i>balls</i>, not on the field). The residual is measured off the centred top level rather
        /// than assumed, because a level file is authored elsewhere and cannot be held to a rule about where
        /// its layout sits. <see cref="Prazsky.BS3D.Levels.ClusterHang.FitWorldOffset"/> computes both halves
        /// and carries the full account, including how large the residual was before #561. Both halves ride
        /// the one vector the physics builder and the contact handler already take, so no new frame crossing
        /// is introduced.
        /// </para>
        /// </summary>
        private Vector3 _clusterWorldOffset;

        /// <summary>
        /// The height the field's topmost level hangs at — <see cref="ClusterHang.FIELD_TOP_Y"/>, aliased here
        /// because this screen reads it in several places and because the reason it is <b>its own number</b>
        /// is a fact about this file: it used to be written as
        /// <c>(FALLBACK_FIELD_LEVELS - 1 - FALLBACK_EXTRA_LEVELS) / √2</c>, which arrives at the same 8 and made
        /// the height of <i>every</i> loaded level a function of the built-in fallback pyramid's size — widen
        /// that pyramid (its level count is <see cref="FALLBACK_X"/>) or change how many empty levels it carries
        /// and every real level's cluster would silently move, along with the camera, the gun's orbit and the
        /// ceiling fitted to it. The fallback is one map among many; this is the frame they are all hung in.
        /// </summary>
        private static readonly float FIELD_TOP_Y = ClusterHang.FIELD_TOP_Y;

        /// <summary>
        /// The tallest slice of field the camera will frame, in levels. A field this deep or shallower is
        /// framed <b>whole</b>, exactly as it always was; a deeper one is framed from its floor up to here
        /// and the rest of it — the cluster's upper reaches and the glass plate hanging over them — is simply
        /// above the frame.
        /// <para>
        /// It exists so a level can be <b>tall</b>. Without it <see cref="GameCameraFit"/> does the only
        /// honest thing with a taller field and stands further back to fit it, which shrinks the balls until
        /// a forty-level column is a smudge and the gun a speck: a level three times as deep is a level
        /// rendered a third the size, and the depth buys nothing. Capped, the depth buys exactly what it
        /// should — a column that reaches up out of shot and comes down as the glass descends, so the level's
        /// length is its height and not its footprint.
        /// </para>
        /// <para>
        /// <b>It was sixteen — the deepest field framed whole</b> (see <see cref="FIELD_FLOOR_MARGIN"/>: the two
        /// branches of the hang meet at a 16-level field), chosen so the cap changed nothing about any level
        /// that existed. <b>Eighteen since #135</b>, and the two extra levels are not a retune but the spending
        /// of frame that was being wasted: <see cref="GameCameraFit"/> used to reserve a whole barrel's length
        /// <i>below</i> the gun's trunnions, a pose the tube cannot strike, and reclaiming it freed 1.14 world
        /// units — 1.6 levels — at the bottom of the frame. Rounded to two, which is what makes Two (18 levels)
        /// framed whole rather than clipped by a hair.
        /// </para>
        /// <para>
        /// Levels no deeper than this are untouched by both changes <b>by construction</b>: <c>FramedTopY</c>
        /// is a <c>min</c> against the glass, so on a field the glass already sits under the window it is the
        /// glass that binds, and the window moving up cannot be seen. What the pair buys is levels 17 and 18 of
        /// every tall field — measured against a cluster reaching 11 levels above the old window on Onion, so
        /// it is a dent in that and not a cure; standing back to frame such a column whole is the thing this
        /// cap exists to refuse.
        /// </para>
        /// </summary>
        private const int FRAMED_LEVELS = 18;

        /// <summary>
        /// A little over the steepest shot a tall level's working band (the framed window as the level opened,
        /// <c>TallAimBandTop</c>) actually needs, in radians (~3°), so the player is not fighting the clamp on the very
        /// cell the limit was solved for. Small on purpose: every degree of it is a degree further up the unseen column.
        /// </summary>
        private const float TALL_AIM_MARGIN = 0.05f;

        /// <summary>Whether this level is deeper than the camera frames — a tall, descending one.</summary>
        private bool FieldIsTallerThanFrame => _map != null && _map.Levels > FRAMED_LEVELS;

        /// <summary>
        /// The least the field's <b>bottom</b> level clears the death line by, and what raises a deep field
        /// past <see cref="FIELD_TOP_Y"/> — <see cref="ClusterHang.FIELD_FLOOR_MARGIN"/>, aliased here because
        /// the incident that bought it is a fact about this screen: pinning the top unconditionally meant any
        /// field deep enough for its bottom to reach past the line <i>started</i> with cells below it, and a
        /// 30-level map was lost on the frame it was built, before a shot was fired (a ball at −6.36 against
        /// the −5.5 the line then stood at).
        /// <para>
        /// Measured across the move that lowered the line onto the island: <c>One.json</c> and every other
        /// 16-level field did not move at all, an 18-level one stopped being raised (top 7.02 → 5.66, floor
        /// −5.00 → −6.36, so it hangs 1.36 lower and starts 2 further above the line), and a raised field's
        /// clearance is unchanged by construction — its floor is pinned a radius over the line wherever the
        /// line is, so Comet still starts 7.57 above it and only its world Y moved (top 17.92 → 14.92).
        /// </para>
        /// </summary>
        private const float FIELD_FLOOR_MARGIN = ClusterHang.FIELD_FLOOR_MARGIN;

        //The middle of the field in world Y, which is what precise aim converges its crosshair on. The whole
        //field rather than the layout hanging at its top, because the cluster grows down into the empty
        //levels as balls attach, and the impact face sweeps that range over a game.
        private float _clusterCentreY;

        //The lattice is the truth about what is where and what is free for a shot to land in. The parallel
        //array of PhysicsBalls is that same structure as Bepu bodies — one per occupied cell, each held to its
        //neighbours and, on the top level, to the ceiling by BallSocket constraints. The bodies are what the
        //frame draws, so the player is looking at the simulation rather than at a copy of it: the cluster
        //sways, a shot shoves it, and a matched group falls.
        private BallsMap _map;
        private PhysicsBall[,,] _physicsBalls;

        //Reusable backing array for the HUD's cluster profile: one entry per ball the frame could draw, filled
        //from the live poses in Draw and handed to the HUD as a span. Sized to the field's cell count and kept
        //across frames — the cluster profile is per-frame, but the array it fills is not. No per-frame allocation.
        private PlayHud.BallMarker[] _profileBalls;

        //The same idiom for the magazine strip's colours (#236): fixed at Magazine.READOUT_SIZE, the rounds the strip
        //shows (#1385), refilled from the live queue in Draw and handed over as a span. The HUD is given the
        //COLOURS rather than the Magazine itself deliberately — the strip is a readout of what is loaded, and a
        //HUD that could reach the magazine could also step it.
        private readonly BallType[] _magazineQueue = new BallType[Magazine.READOUT_SIZE];

        //And what kind each loaded round is, for the strip's rays behind a special one (#820)
        private readonly BallKind[] _magazineKinds = new BallKind[Magazine.READOUT_SIZE];

        //And what each is dissolving out of and how far it has come (#705), so the strip's discs cross-fade with the balls
        private readonly BallType[] _magazineFrom = new BallType[Magazine.READOUT_SIZE];
        private readonly float[] _magazineFade = new float[Magazine.READOUT_SIZE];

        //The level's map by kind, for the tutorial's kind cards (#735): the colour of the first ball of each kind, or zero
        private readonly BallType[] _kindsOnMap = new BallType[Tutorial.KIND_COUNT];

        //How far in front of the lens a kind card's ball hangs, world units (#735): nearer than anything in the frame at
        //that spot - the glass, the cluster, the gun - from the overview and from precise aim alike, and far past the
        //near plane
        private const float TUTORIAL_BALL_DEPTH = 3f;

        //How fast it turns on the camera's up axis, radians a second: enough to show its look all round
        private const float TUTORIAL_BALL_SPIN = 0.8f;

        /// <summary>
        /// The kind card's ball (#735): the kind itself, live, where the card keeps a square for it - one more ball in the
        /// frame, hung <see cref="TUTORIAL_BALL_DEPTH"/> in front of the lens on the ray through the card's square and
        /// sized to fill it, so it is lit, glows and breathes as that kind does on the map. The HUD says where
        /// (<see cref="PlayHud.TryGetTutorialBall"/>), from the frame before, and it shrinks with the HUD's own opacity, since
        /// the HUD fades through a layer the ball is not drawn in.
        /// <para>
        /// ⚠ <b>It is IN the motion record, pinned</b> (the review of #735): a pixel the velocity pass leaves empty takes the
        /// camera's share of the motion at the cluster's depth (<c>MotionBlur.fx</c>'s background velocity), so a ball left
        /// out of the record smeared like the scenery under a walk or a kick while the card's text beside it stood sharp. Its
        /// shutter pose is the one that projects to the very pixel it stands on now, precise aim's pinned pose for the barrel
        /// (<see cref="AgainstCamera"/>). Leaned in, the frame's soft periphery (#214) still takes it with the scenery.
        /// </para>
        /// <para>
        /// The dead weight's card (#1023) draws an ordinary ball the way the map draws dead weight: in the colour of the ball
        /// that fired the card, with <see cref="BallRenderSet.DEAD_DISSOLVE"/> of it dithered out and still, so the ball on the
        /// card is the ball the player is looking at in the cluster.
        /// </para>
        /// </summary>
        private void CollectTutorialBall(BallDrawFrame frame, float hudOpacity)
        {
            if (_tutorial.CardKind is not BallKind kind || !_hud.TryGetTutorialBall(out Vector2 at, out float radius)) return;

            radius *= hudOpacity;
            if (radius <= 0f) return;

            Matrix projection = Camera.Projection;
            Matrix toWorld = Matrix.Invert(Camera.View);

            //The point on the ray through the card's square at the chosen depth, in view space and then in the world
            Vector3 inView = new(at.X * TUTORIAL_BALL_DEPTH / projection.M11, at.Y * TUTORIAL_BALL_DEPTH / projection.M22,
                -TUTORIAL_BALL_DEPTH);
            Vector3 position = Vector3.Transform(inView, toWorld);
            float worldRadius = radius * TUTORIAL_BALL_DEPTH / projection.M22;

            Matrix world = Matrix.CreateScale(worldRadius / Constants.HALF)
                * Matrix.CreateFromAxisAngle(toWorld.Up, WallClock * TUTORIAL_BALL_SPIN);
            world.M41 = position.X;
            world.M42 = position.Y;
            world.M43 = position.Z;

            bool dead = _tutorial.CardBallIsDead;
            frame.Add(_tutorial.CardColour, position, world, BallRenderSet.UNOCCLUDED,
                dissolve: dead ? BallRenderSet.DEAD_DISSOLVE : 0f, still: dead, kind: kind,
                shutterWorld: _motionThisFrame ? world * _motionPinnedBack : default);
        }

        /// <summary>
        /// Reads which kinds this level's map carries, and the colour of the first ball of each (#735) - the cards a level
        /// opens with, and the colour each card's ball is drawn in. Once a level, before the tutorial is told of it.
        /// </summary>
        private void ReadKindsOnMap()
        {
            Array.Clear(_kindsOnMap);

            StaticBall[,,] balls = _map?.GetStaticBallsArray();
            if (balls == null) return;

            for (int x = 0; x < balls.GetLength(0); x++)
                for (int z = 0; z < balls.GetLength(1); z++)
                    for (int level = 0; level < balls.GetLength(2); level++)
                    {
                        StaticBall ball = balls[x, z, level];
                        if (ball == null || ball.Kind == BallKind.Normal) continue;

                        int kind = (int)ball.Kind;
                        if (kind < _kindsOnMap.Length && _kindsOnMap[kind] == 0) _kindsOnMap[kind] = ball.Type;
                    }
        }

        //The cluster profile's horizontal axis is the GAMEPLAY camera's right vector — the lens the player aims
        //with, not whatever a drop cinematic has swung the lens to. A cinematic blends the camera away from the
        //overview pose (UpdateCamera Lerps towards _cinematic.Position/Target), and the profile drawn from that
        //swung lens would turn the cluster's outline as the shot played out, which reads as the HUD shaking
        //rather than as the cluster turning. So this holds the right vector of the pose BEFORE the cinematic blend,
        //updated every frame, and the profile reads it instead of the live camera. See BuildClusterProfile.
        private Vector3 _gameplayCameraRight = Vector3.Right;

        private KinematicBody _ceiling;

        /// <summary>
        /// The ceiling's descent — where the glass hangs and where it is sliding to, the steps queued and held,
        /// the tall level's feed and the flash (#582). The body above is moved to its <see cref="CeilingDescent.Y"/>
        /// by <see cref="SlideCeiling"/>; see <c>GameplayScreen.Ceiling.cs</c> for what a step does to the world.
        /// </summary>
        private readonly CeilingDescent _ceilingDescent = new();

        //The death line and the pair that keeps a mere SWING from crossing it are ClusterHang's since
        //#301/#302 - the level generator hangs a level in a real simulation to find out whether the remainder
        //sags after a group is shot off, and a gate that hangs a cluster somewhere else or forgives a dip
        //differently answers a question about a different game. The reasons behind all three figures are
        //written there; only the ONE below is this file's, because it is about what the game DRAWS: the laser
        //net hovers half a unit lower than the line (see LaserGrid.Fit, which puts it where a lost ball
        //SURFACE would be), so at anything under a unit of clearance the net is drawn inside the island cap it
        //is meant to hover over.
        private const float CEILING_DEATH_Y = ClusterHang.DEATH_Y;   //a ball below this has lost the level
        private const float CLUSTER_SWING_ALLOWANCE = ClusterHang.SWING_ALLOWANCE;
        private const float CLUSTER_BELOW_LINE_GRACE = ClusterHang.BELOW_LINE_GRACE;

        //How long a rescue window that has run out waits for a shot already in the air before the line is asked without it
        //(#1334). A shot crosses the island in a fraction of this at the gun's 200 units a second, and one flying out past it
        //is decided a miss there (#1325), so this only bounds a shot that neither lands nor escapes.
        private const float LINE_SHOT_WAIT_SECONDS = 1f;

        //How far above the line the cluster's lowest ball has to be before the next touch is heard (#669): a tenth
        //of the deepest a swing is forgiven, so a real swing re-arms it and a ball merely trembling on the line
        //does not sizzle every frame.
        private const float LINE_TOUCH_REARM = CLUSTER_SWING_ALLOWANCE * 0.1f;

        //The pad's answer to a step (#378) — longer than a shot or a landing, the way the plate's
        //own slide is a slower event than either: a buzz over that slide (below); halved on a feed step
        //(CEILING_RUMBLE_FEED_SCALE) for the same reason the flash goes blue and the sound turns to the rising chime on
        //one (#726): a feed is the game rewarding the player, not warning them.
        //Brought down twice on the owner's feel with a pad (2026-10-05): "maybe a little too pronounced" at 0.6/0.25 over
        //0.5 s, then "still too pronounced" at 0.45/0.18 over 0.4 s. Then about a shot's weight (0.28/0.1 over 0.25 s),
        //and still "too strong" (2026-10-07): "it should be a weaker buzz, a little stronger than the gun moving". So it is
        //a buzz now and not a shove: the light motor, a touch of the heavy one under it, over the plate's own slide
        //(CeilingDescent.SLIDE_SECONDS). The gun's rattle is bumps of the light motor at 0.03-0.07
        //(CARRIAGE_RATTLE_LOW/HIGH); this is a little above it and lasts the slide instead of a bump.
        private const float CEILING_RUMBLE_LEFT = 0.03f;
        private const float CEILING_RUMBLE_RIGHT = 0.12f;
        private const float CEILING_RUMBLE_SECONDS = CeilingDescent.SLIDE_SECONDS;
        private const float CEILING_RUMBLE_FEED_SCALE = 0.5f;

        //The pad's answer to the loss at the line (#378, asked for on the owner's first feel): the one ending the player
        //is cut out of, so the heaviest pulse the game sends — the heavy motor long, under the net's sear, and the buzz
        //short over it, the way PlayLineLoss is a burst on a long tail. Two kicks, because one Kick decays both motors
        //over one length.
        private const float LINE_LOSS_RUMBLE_LEFT = 0.9f;
        private const float LINE_LOSS_RUMBLE_LEFT_SECONDS = 1.1f;
        private const float LINE_LOSS_RUMBLE_RIGHT = 0.7f;
        private const float LINE_LOSS_RUMBLE_RIGHT_SECONDS = 0.45f;

        //How far the loss's slowed beat drags the sound down at its slowest, in octaves (#1330): the cut a little further than
        //the theme, which the owner chose to hear slow "like a tape" and die away under it (2026-12-07). Pitched down three
        //quarters of an octave, the cut keeps its energy between 300 Hz and 4 kHz within 0.3 dB (its sizzle moves down
        //inside the band the owner's monitor speakers play), so it needs no voicing of its own.
        private const float LINE_LOSS_CUT_DROP = 0.75f;
        private const float LINE_LOSS_THEME_DROP = 0.5f;

        //And to the barrel arriving at its stop (#378, the other ask): a short knock, buzz-led so it is not mistaken for
        //a shot's thump, once per push into the clamp — Cannon.ElevationStrain going full is the arrival, and it re-arms
        //only once the strain has let go (the push stopped for ELEVATION_STRAIN_HOLD), so a hand holding the stick
        //against the stop gets one knock, not a train of them. The same edge carries its sound (#811, AimStopSynth).
        private const float AIM_STOP_RUMBLE_LEFT = 0.2f;
        private const float AIM_STOP_RUMBLE_RIGHT = 0.45f;
        private const float AIM_STOP_RUMBLE_SECONDS = 0.09f;

        //And the steady buzz after it while the hand keeps pushing where the gun will not fire (#835): the owner felt
        //nothing from the knock alone (2026-10-09) and asked for a constant vibration until the push stops. The light
        //motor with a touch of the heavy one, above the carriage's rattle (0.03-0.07) and the ceiling step's buzz (0.12),
        //and well under the knock, since this one lasts as long as the hand insists.
        private const float AIM_REFUSED_HOLD_LEFT = 0.06f;
        private const float AIM_REFUSED_HOLD_RIGHT = 0.22f;

        /// <summary>The flat colour the cluster's ripple carries, as opposed to the plate's own emissive.</summary>
        private static readonly Vector3 RIPPLE_ALARM_COLOR = new(1f, 0.07f, 0.05f);

        /// <inheritdoc cref="CeilingDescent.CEILING_FEED_COLOR"/>
        private static readonly Vector3 RIPPLE_FEED_COLOR = new(0.02f, 0.1f, 1f);

        //The floor alarm — the descending ceiling's warning at the other end of the field. The net itself
        //(geometry, pulse, fades, the linger after the level ends) lives in LaserGrid; this screen owns the
        //trigger: within LASER_WARN_STEPS more descents of the death line, measured on the same live poses
        //the loss itself is decided on (see UpdateLaserWarning). The hysteresis keeps a swaying cluster
        //from flickering it at the threshold — a shot shoves the structure, and a lowest ball bobbing a few
        //tenths of a unit across the exact line would arm and stand down the net with every swing.
        //Three descents, up from two (#110): playtesting said the net came on too close to the loss to be
        //tracked before it mattered — at the set's cadences a descent is 4–16 shots (most levels 6–9), so the
        //extra step buys roughly that many shots of watching it approach.
        private const float LASER_WARN_STEPS = 3f;
        private const float LASER_WARN_HYSTERESIS = 0.3f;

        private readonly LaserGrid _laserGrid;

        //The four emitters inside the funnel the net is projected from (#874), made with the first level and kept for the
        //session's life; null before it
        private LaserEmitters _emitters;

        //The net shown to a player who is not in danger from it (#933): the level's opening reveal, from the level the line's
        //card is first taught on, and the blink while that card is up. Game time, stepped in UpdatePlaying; the grid and the
        //emitters are told what it asks for each frame (UpdateNetReveal)
        private readonly NetReveal _netReveal = new();

        /// <summary>
        /// Every bomb going off (#389) — its flash, its report and the light it throws. Session content like the
        /// net above, but stepped on the world's clock rather than stamped on the wall's: see <see cref="Blasts"/>.
        /// </summary>
        private readonly Blasts _blasts;

        /// <summary>The impossible shot's wormhole (#230), on the world's clock like the blasts: see GameplayScreen.Wormhole.cs.</summary>
        private readonly Wormhole _wormhole;

        /// <summary>
        /// The Cut's four beats (#767): the press, the flight, the severing and the fall, and what each does to the gun, the
        /// lens, the world's clock and the hand. See <see cref="CutStaging"/>; the strike's flash, slash and sparks are
        /// <see cref="_blasts"/>' second style.
        /// </summary>
        private readonly CutStaging _cutStaging = new();

        /// <summary>
        /// The Prism's beats on the wall clock (#1273): the press's charge and the flight's pinch of a rainbow ball. See
        /// <see cref="PrismStaging"/>; the impact's burst of rainbow plasma is <see cref="_blasts"/>' third style.
        /// </summary>
        private readonly PrismStaging _prismStaging = new();

        /// <summary>
        /// How hard a cut heaves the camera as it severs a storey (#767), as a <c>CameraShake.Rumble</c> strength: a cut that
        /// freed nothing at the first figure, the biggest at the sum - under a full-size blast's, since the strike is a blade
        /// going through and not a bomb.
        /// </summary>
        private const float CUT_RUMBLE = 0.32f;
        private const float CUT_RUMBLE_GROWTH = 0.2f;

        /// <summary>
        /// How hard a rainbow ball's burst heaves the camera as it lands (#1273), as a <c>CameraShake.Rumble</c> strength: a
        /// landing that completed nothing at the first figure, the biggest at the sum - well under a cut's, since the ball
        /// lands where a blade goes through.
        /// </summary>
        private const float PRISM_RUMBLE = 0.14f;
        private const float PRISM_RUMBLE_GROWTH = 0.16f;

        /// <summary>How much the collar and the special round's rays flare at the top of a power-up round's charge (#767,
        /// #1273: the Cut's and the Prism's alike), as a multiple of their light, and how much further the rays reach.</summary>
        private const float CUT_CHARGE_COLLAR_FLARE = 1.2f;
        private const float CUT_CHARGE_RAYS_FLARE = 1.5f;
        private const float CUT_CHARGE_RAYS_REACH = 0.4f;

        //The special round's rays round the muzzle (#820); null on the Potato path, which has no effect for them
        private readonly MuzzleRays _muzzleRays;

        /// <summary>
        /// The level's crates (#257): the boxes a shot banks off, filled by <c>InstallLevel</c> from the level file and
        /// stood in each level's world by <c>BuildPhysicsWorld</c>. Empty on every level that has none, which is every
        /// level shipped today; the bounce and the preview then cost nothing.
        /// </summary>
        private readonly Crates _crates = new();

        /// <summary>How they are drawn; null without any.</summary>
        private CrateField _crateField;

        /// <summary>Shots a crate spent inside a step for being too slow to bounce, resolved after it (see Crates.BounceShots).</summary>
        private readonly List<PhysicsBall> _crateSpent = new();

        /// <summary>
        /// How hard a full-size blast heaves the camera, as a <c>CameraShake.Rumble</c> strength. Under 1 so that a
        /// chain still reads as bigger than one bomb before the rumble saturates — each link adds its own as it
        /// goes off.
        /// </summary>
        private const float BLAST_RUMBLE = 0.55f;

        /// <summary>
        /// The pad's answer to a blast (#836), per unit of its size (0.35-1), on the frame its report and its jolt arrive: a
        /// heavy-led thud with the buzz under it, the explosion felt rather than heard as a rattle. Each link of a chain
        /// kicks again as it goes off, so a chain reads as bigger than one bomb; capped well below full on purpose, the
        /// owner's rule from the group release (#810), "it must not shake the player's joints".
        /// </summary>
        private const float BLAST_PAD_LEFT = 0.32f;
        private const float BLAST_PAD_RIGHT = 0.16f;
        private const float BLAST_PAD_SECONDS = 0.35f;

        #endregion

        #region Levels

        /// <summary>
        /// The attempt at the level being played (#582): its entry and board, its scorer, its clocks and counters,
        /// its wildcard cadence, its power-up charges, its balls' material and the line's grace — everything that
        /// belongs to one attempt and to nothing longer. <see cref="BuildLevel"/> replaces it whole, so nothing
        /// per-level is reset by hand any more; see <see cref="LevelRun"/> for what is in it and what was left
        /// here, and why. Before the first level it is a blank run, the values these fields used to start at.
        /// </summary>
        private LevelRun _run = new();

        /// <summary>
        /// Where this level stands in its flow (#582) — <see cref="LevelPhase"/> for the phases and the one rule
        /// over which may follow which. Written <b>only</b> by <see cref="EnterPhase"/>, which also does each
        /// phase's entry work; everything that used to infer the phase from a countdown, two flags and an outcome
        /// field reads it through <see cref="LevelDecided"/> and <see cref="LevelOver"/>.
        /// </summary>
        private LevelPhase _phase = LevelPhase.Playing;

        /// <summary>
        /// Seconds left of <see cref="LevelPhase.ClearedBeat"/>, the pause between the field emptying and the
        /// level actually ending. Data of that phase and nothing else: armed on entering it, counted down while it
        /// lasts and not while a camera takeover is playing out (<see cref="ClearedBeatCountdown.Waits"/>), and read by
        /// nobody as a flag — the phase says whether the level is still being played.
        /// <para>
        /// The pause is the point. Balls leave the map at <b>release</b> time, while their bodies are still
        /// falling: ending the level the instant the last group is cut would take the collapse the player just
        /// earned off the screen before they saw it.
        /// </para>
        /// </summary>
        private float _clearedCountdown;

        /// <summary>
        /// Seconds since <see cref="LevelPhase.ClearedBeat"/> began, counted through a drop cinematic as well (which
        /// holds the countdown above): the clock the readouts of playing fade out on (#862). Armed on entering the beat
        /// and read only while it lasts.
        /// </summary>
        private float _clearedElapsed;

        /// <summary>How long the readouts of playing take to fade once the field has emptied (#862): long enough to
        /// be seen going rather than to blink off, short against the beat (<see cref="LEVEL_CLEARED_BEAT"/>).</summary>
        private const float CLEARED_HUD_FADE_SECONDS = 0.5f;

        /// <summary>
        /// How much of the readouts of playing a won level's cleared beat still shows (#862): 1 at its first frame, 0
        /// <see cref="CLEARED_HUD_FADE_SECONDS"/> later. "Lost, we keep it; won, it goes" (#639) reached back to the
        /// moment the field empties: the owner's note was that once the level is done the chips, the queue and the
        /// rest no longer mean anything and the celebration should have the frame.
        /// </summary>
        private float PlayReadoutsOpacity => MathHelper.Clamp(1f - _clearedElapsed / CLEARED_HUD_FADE_SECONDS, 0f, 1f);

        /// <summary>
        /// Whether the clear that just happened is the one that finishes its <b>block</b> (#184) — decided in
        /// <see cref="CheckLevelCleared"/>, where the celebration starts, and read again by
        /// <see cref="ShowResultScreen"/> a beat later so the page, the fireworks and the fanfare cannot
        /// disagree about what the player just did. Never set on a loss, and cleared by <see cref="BuildLevel"/>
        /// with the rest of a level's state.
        /// </summary>
        private bool _blockCompleted;

        /// <summary>
        /// Whether the clear that just happened is the one that finishes the whole <b>campaign</b> (#215) —
        /// decided in <see cref="CheckLevelCleared"/> beside <see cref="_blockCompleted"/> and for the identical
        /// reason: the confetti starts there, so a decision taken on the result page would reach it a beat too
        /// late. <see cref="ShowResultScreen"/> then reads this rather than asking again, which is what stops
        /// the page and the celebration answering two subtly different questions.
        /// </summary>
        private bool _campaignCompleted;

        /// <summary>How long that pause is — long enough for a big collapse to reach the drain and go down it. Stated in
        /// <see cref="LevelPhases.ClearedBeatSeconds"/>, where the logic tests can hold the HUD's timings to it.</summary>
        private const float LEVEL_CLEARED_BEAT = LevelPhases.ClearedBeatSeconds;

        /// <summary>
        /// The level's outcome is settled: anything past <see cref="LevelPhase.Playing"/> — the field has emptied
        /// and its beat is running, the line loss is holding the camera, or the page is up. Nothing belonging to
        /// <i>playing</i> the level may happen past this — no shot leaves the barrel, no preview promises one,
        /// nothing in the magazine changes colour (#176, #177), no ceiling step comes down (#563).
        /// <para>
        /// It has to be asked at the input and at the landing themselves rather than left to the stack: a
        /// clear pushes no screen at all for <see cref="LEVEL_CLEARED_BEAT"/> seconds — longer while a drop
        /// cinematic holds the countdown — and this screen goes on updating normally for the whole of that
        /// beat, and under the page afterwards (#241).
        /// </para>
        /// </summary>
        private bool LevelDecided => LevelPhases.IsDecided(_phase);

        /// <summary>
        /// The level's arithmetic is <b>read-only</b>: the result page is up (its figures snapshotted into
        /// <see cref="LevelResult"/>, its record written) — <b>or</b> the line loss is holding it back
        /// (<see cref="LevelPhase.LossHold"/>), the slowed beat (3.2 s of wall time, #1330) between the crossing and the page, in which the
        /// level is already lost and the page does not exist yet. Not true during the cleared beat, which
        /// <see cref="LevelDecided"/> covers: there a shot still in the air may land and score, because the page
        /// has not taken the figures yet.
        /// <para>
        /// It matters at all because the simulation goes on running under the page (#241), so a shot still in
        /// the air can land, stick and fall past the kill plane with the level already over and reported.
        /// </para>
        /// </summary>
        private bool LevelOver => LevelPhases.IsFinal(_phase);

        //How long the victory display goes on launching, and how long it waits before it starts.
        //
        //A full minute, because the display is meant to still be going while the player reads their score and
        //the released camera swings around the arena — nine seconds ran out while the result screen was still
        //being read, and a celebration that stops before its audience does reads as the game losing interest.
        //Fireworks eases its own rhythm off after the opening so a minute is not a minute of barrage.
        private const float CELEBRATION_SECONDS = 60f;

        //And it hangs back, so the fanfare gets its opening statement to itself: the level ends, brass
        //announces it, and only then does the sky start going off. Everything at once is nothing heard.
        private const float CELEBRATION_DELAY = 2.2f;

        //How long the fireworks' fastest phase runs when a whole BLOCK of levels has just been finished
        //(#184), against the 2.2 s an ordinary clear takes. Nearly three times the barrage, and it is the
        //opening rather than the total for the reason Fireworks.Celebrate states: the opening is the part the
        //player is looking at. Eight seconds is about a hundred and fifteen shells at INTERVAL_OPENING, which
        //is more than the 32 concurrent ones the shader carries - so the sky stays saturated for the whole of
        //it rather than filling and emptying.
        private const float BLOCK_CELEBRATION_OPENING = 8f;

        //How long before the result page a scene's OWN celebration begins (#1401). Not at the clear, as the fireworks do: a
        //scene's show is seconds long and not a minute, and through the drop cinematic the lens looks down the drain and through the
        //volley of the unused balls the shots fill the frame. Held on the beat's countdown, which waits for both, so it is
        //AFTER_VOLLEY_BEAT: the show begins as the last spare ball leaves, or nine tenths of a second after a clear with
        //neither, is watched from beside the gun until the page comes up, and is still on when the page looks up at the roof
        //(CircusCelebration times its rounds and its two particles to those two views, CavernCelebration its beams to the first and its swarm to the second).
        private const float SCENE_SHOW_LEAD = AFTER_VOLLEY_BEAT;

        //Whether the scene's own celebration is still to begin (StepSceneShow)
        private bool _sceneShowPending;

        //How long the campaign's closing confetti keeps falling (#215). LONGER than the fireworks' minute, and
        //that is the point rather than an accident: the display eases its density off after sixteen seconds
        //because a minute of barrage is exhausting, so by the time the player is reading the last score of the
        //campaign the sky has gone quiet — and the ending that deserves the most is the one that was thinning
        //out. Paper is the opposite kind of subject: it costs nothing to keep falling, it never shouts, and a
        //player who sits on the final screen should still be in it. Confetti fades itself out at the end.
        private const float CONFETTI_SECONDS = 105f;

        /// <summary>
        /// Which of the two limits ended the level. An enum rather than a message carried through from where
        /// the loss was detected: the wording is a <b>display</b> concern and belongs on the screen that shows
        /// it, and a string built at the point of detection ends up carrying the numbers that were convenient
        /// there — which is how a player came to be shown "a ball at -5,58 &lt;= -5,50". Those figures are
        /// diagnostics; they belong in the log, and they still go there.
        /// </summary>
        private enum LevelFailure { None, OutOfBalls, ClusterReachedLine }

        /// <summary>
        /// Which limit lost the level — data of a loss, set by <see cref="LoseLevel"/> as it leaves
        /// <see cref="LevelPhase.Playing"/> and <c>None</c> otherwise, so a level that reaches
        /// <see cref="LevelPhase.Over"/> with it still <c>None</c> is a cleared one. Reset by entering
        /// <see cref="LevelPhase.Playing"/>.
        /// </summary>
        private LevelFailure _pendingFailure;

        #endregion

        #region The gun and the shot

        private readonly Cannon _cannon;

        //The queue of loaded colours, its post-shot glide and where each loaded ball sits in the bore are all
        //Magazine's, shared with the Testbed since #76 — as are the two figures the barrel was cut to
        //(Magazine.SIZE and Magazine.SPACING, which CannonRig derives the tube's length and
        //CannonRig.PivotToFrontBall from). What stays here is this screen's own two rules: which colours may be
        //loaded at all (RandomBallType, injected below), how often one is a wildcard (NextLoadedKind, injected
        //beside it, #330), and which loaded colours have died (Transmute, which calls Magazine.Recolour). What
        //each slot carries — colour, kind, and the cross-fade a re-coloured ball dissolves through — is one
        //MagazineSlot the magazine moves whole since #582, where it used to be three parallel arrays here kept in
        //step by three hooks. Built in the constructor because its policies are instance methods.
        private readonly Magazine _magazine;

        /// <summary>
        /// What every wildcard on screen is showing this instant (#330). One per session and not one per ball —
        /// see <see cref="WildcardCycle"/> for why that is the whole point of it.
        /// </summary>
        private readonly WildcardCycle _wildcard = new();

        //Several ball diameters a frame: the shot is a streak, not something the eye can follow. That is
        //the intended feel, and it is why the launch smear below exists at all.
        private const float SHOOT_SPEED = 200f;

        /// <summary>
        /// The speed this session's shots leave at and its previews are solved for: <see cref="SHOOT_SPEED"/>, or the
        /// <c>shotspeed=</c> trial's (#1007). One figure for both, or the ghost would promise a flight the gun does not fly.
        /// The benchmark's play keeps the shipped speed, so its figures stay comparable.
        /// </summary>
        private float ShotSpeed => _run.Benchmark ? SHOOT_SPEED : _test.ShotSpeed ?? SHOOT_SPEED;

        //How hard a shot hits the camera. Still a full kick: it is the *ceiling* that was lowered
        //(BS3DGame.CAMERA_SHAKE_SCALE), not the strength of one shot. Kicking at a fraction instead would let
        //two shots in quick succession accumulate straight back up to the response that was too strong.
        private const float RECOIL_KICK = 1f;

        //How hard a shot answers in the player's hands (#378) — the recoil's own two channels: a heavier
        //thump on the left motor than the buzz on the right, same as the physical difference the two motors
        //are built on, decaying quickly so a burst of shots reads as a burst and not a held buzz.
        private const float SHOT_RUMBLE_LEFT = 0.55f;
        private const float SHOT_RUMBLE_RIGHT = 0.25f;
        private const float SHOT_RUMBLE_SECONDS = 0.12f;

        //The warning at the last three shots (#1292): one long buzz of the light motor with a little of the heavy one under it, so
        //it is neither a shot's thump (heavy-led, an eighth of a second) nor the ceiling's hum (a quarter of its strength). It
        //falls away over two of the sound's three strikes
        private const float LAST_SHOTS_RUMBLE_LEFT = 0.2f;
        private const float LAST_SHOTS_RUMBLE_RIGHT = 0.6f;
        private const float LAST_SHOTS_RUMBLE_SECONDS = 2f * LastShotsWarning.STRIKE_SECONDS;

        //The trigger motors (#188): RT is the gun's own trigger, so it answers the shot under the finger that fired it — a
        //full, short break, shorter than the body's thump so the two read as the trigger and then the recoil. A refused
        //shot (a cutter aimed where the Cut may not strike) is a dry click instead: weak and short, beside PlayShotRefused's
        //own dry "no", so a pull that fires nothing still says it was heard.
        private const float SHOT_TRIGGER_RUMBLE = 1f;
        private const float SHOT_TRIGGER_RUMBLE_SECONDS = 0.09f;
        private const float REFUSED_TRIGGER_RUMBLE = 0.35f;
        private const float REFUSED_TRIGGER_RUMBLE_SECONDS = 0.05f;

        //And LT, the aim's (#188): while the pad's own trigger has the lens leaned in, the hand's aim is a ratchet felt
        //under the finger that holds the lean — one tick per AIM_TICK_STEP of elevation and traverse together, read off the
        //input (Cannon.ElevationAim, Traverse) and not the barrel's pose — so a fine adjustment can be counted. Out of the lean there are none: aiming there is coarse and quick, and the finger is not on LT. A sweep
        //faster than one tick per AIM_TICK_MIN_SECONDS is held to that rate (the steps it crosses in between are dropped,
        //not queued), which keeps a fast swing a quick ratchet and never a buzz.
        //Twice cut on the owner's hand (#800): 0.45 over 0.05 s at up to 20 ticks a second was "far too strong", 0.15 over
        //0.035 s at the same rate still "buzzes terribly" — at 20 Hz any tick is a buzz, so the rate came down with the
        //strength: a coarser step, at most eight a second, and a tick barely there
        private static readonly float AIM_TICK_STEP = MathHelper.ToRadians(1.5f);
        private const float AIM_TICK_MIN_SECONDS = 0.12f;
        private const float AIM_TICK_MIN_BLEND = 0.5f;
        private const float AIM_TICK_RUMBLE = 0.05f;
        private const float AIM_TICK_RUMBLE_SECONDS = 0.025f;

        //The carriage's rattle while it rolls (#800, the owner: "a light judder, so the player feels the gun moving"):
        //one small bump of the body per CARRIAGE_RATTLE_STEP of ground the wheels cover (Cannon.RollTravel and
        //SlideTravel — the walk, never a placed stance), so its rate follows the gun's own speed through the ease in and
        //out and stops when the gun does. Each bump's strength wanders between the two figures, the way stone under an
        //iron tyre is never two cobbles alike; a spare hash and not the session's generator, which deals the balls and
        //must not be drawn from by a rumble. Only for a player on the pad, whose hands it is in.
        //The first cut put it on the heavy motor at 0.08-0.16 up to sixteen bumps a second, and the owner found it
        //"extremely strong — it should be much, much less" (#800): it is the light motor alone now, a fifth of that at
        //most, and no more than ten a second — a texture of the ground, not the gun being shaken.
        private const float CARRIAGE_RATTLE_STEP = 1f;
        private const float CARRIAGE_RATTLE_MIN_SECONDS = 0.1f;
        private const float CARRIAGE_RATTLE_LOW = 0.03f, CARRIAGE_RATTLE_HIGH = 0.07f;
        private const float CARRIAGE_RATTLE_SECONDS = 0.035f;

        //And a detent where the left trigger's travel reaches a full lean (PreciseAim.TRIGGER_FULL): the analog pull has
        //no stop of its own to feel there, so the lens being all the way in is said once under the finger
        private const float LEAN_DETENT_RUMBLE = 0.6f;
        private const float LEAN_DETENT_RUMBLE_SECONDS = 0.06f;

        //The gun's own recoil — the tube thrown back along its bore, and since #115 the undercarriage's
        //smaller, later shove under it — is the shared Cannon's now (Cannon.RECOIL_BACK/RECOIL_DECAY/
        //CARRIAGE_RECOIL_BACK): two responses off one clock only stay one clock if the gun owns it. This
        //executable keeps the clock's ticks — KickRecoil in Shoot, StepRecoil in StepGunHardware — and the whole of
        //it stays drawing only: a shot leaves along the true aim on the frame it is fired, before any of it.

        private const float CANNON_ORBIT_RATE = 1.0f;

        //The walk's full rate, the same protocol as the orbit's — a key asks all of it, the left stick as much as it is
        //pushed (#802); the speed itself is the shared Cannon.ADVANCE_SPEED, so the walk feels the same in the Testbed
        private const float CANNON_ADVANCE_RATE = 1.0f;

        //Balls in flight, and balls that have been let go and are falling. Both are real Bepu bodies with no
        //constraints; the difference is only that a shot ball still listens for its contacts, because it can
        //still attach to the structure, while a released one is finished with and merely falls.
        //
        //Both list INSTANCES are shared with the contact handler, which mutates them — so they are cleared,
        //never reassigned.
        private readonly List<PhysicsBall> _shotBalls = new();
        private readonly List<PhysicsBall> _fallingBalls = new();

        //The scene's own outline in this level's world, and the count of the balls lying on it (#1343): both null on a level
        //whose scene has no collider, where a ball that leaves the island falls to the kill plane. Built with the world
        //(BuildSceneColliders) and gone with it.
        private SceneColliders _scenery;
        private SceneryLitter _litter;

        //The reward shot for a big collapse: the camera lets go of the gun and follows the wreckage down the
        //drain, at ordinary game time (#877). It owns the pose and the blend; this screen owns the trigger, the subject and
        //the fact that the gun does not answer while it is engaged.
        private readonly DropCinematic _cinematic = new();

        //The loss-side counterpart (#434): the camera flown at the point the cluster crossed the line, and
        //the beat the ending is held back for while it happens.
        //Whether its ending has gone up yet is the phase's question (LevelPhase.LossHold), not a flag of its own.
        private readonly LineLossCinematic _lineLoss = new();

        //Which released balls this cinematic is following, by body handle — see TryBeginDropCinematic for why
        //handles and not list indices, and why recycling cannot bite here.
        private readonly HashSet<int> _cinematicSubject = new();

        //Where in that subject the cinematic looks (#616): the balls in the drain first, strays past the rim
        //only when nothing is in it — see DropFocus.
        private readonly DropFocus _dropFocus = new(KILL_PLANE_Y);

        //The new chapter's own establishing shot (#267): a block's first level tours the arena before handing
        //the gun over. Owns the pose and the blend exactly as the drop cinematic does; this screen owns the
        //trigger and the fact that the gun does not answer while it plays — see TryBeginChapterIntro and
        //CameraTakeoverEngaged.
        private readonly ChapterIntro _chapterIntro = new();

        //The level's cluster is built and still hangs stiff, waiting for ReleaseCluster (#690): set by BuildCluster,
        //cleared when the release runs - at once, or as a chapter intro comes to its last leg (#1283)
        private bool _releasePending;

        /// <summary>
        /// Whether a chapter's tour still holds the cluster as it was built (<see cref="ChapterIntro.HoldsCluster"/>). A
        /// benchmark's play holds it to the hand-over: its intro and its action are measured apart, so the world is first
        /// stepped under the action, as it was in every run before #1283. A capture's clips show the game as it plays.
        /// </summary>
        private bool IntroHoldsCluster => _run.Benchmark && !Game.Capturing ? _chapterIntro.Running : _chapterIntro.HoldsCluster;

        //Whether this level's HUD has been drawn once (#1240): false from the build until its first frame
        private bool _hudWarmed;

        //Which blocks have already shown their intro this run of the program, keyed by the block's FIRST
        //level index rather than its name — a name is authored prose and not guaranteed unique across blocks,
        //where the first index always is. Deliberately not PlayerProgress and never cleared: a fresh launch
        //sees every chapter's opening again, which is the point (see TryBeginChapterIntro), and a retry of the
        //block's own opening level must not replay it a second time in the same sitting.
        private readonly HashSet<int> _chapterIntroShown = new();

        //A Continue from the main menu asked for the scene's intro whatever the level (#870): consumed by the next build
        private bool _welcomeTourRequested;

        /// <summary>
        /// True while any camera takeover holds the frame — the drop cinematic, the chapter's establishing shot, the line's
        /// loss, the unused balls' volley (#881) or the glance at the barrel (#1292) — which is everywhere the gun must not answer
        /// and a skip button means "let go of it". At most one is ever engaged at once, but for the glance, which lets go for a
        /// drop that begins under it and for a level decided under it, and is still on its way back as the other arrives: the intro blocks the very shot the drop cinematic needs to begin,
        /// <see cref="BuildLevel"/> resets every one before a new level's own intro could start, the loss and the volley belong
        /// to two different endings, and the volley begins only once the drop cinematic has let go. Asking them all costs
        /// nothing and needs no further flag to say which one is live. The volley holds the lens beside the gun past its count
        /// (#1198), so this stays true through the rest of a clear's beat: the gun does not answer under that lens either, and
        /// a skip finds nothing left to skip.
        /// </summary>
        private bool CameraTakeoverEngaged => _cinematic.Engaged || _chapterIntro.Engaged || _lineLoss.Engaged || _spareVolley.Engaged
            || _barrelGlance.Engaged;

        /// <summary>
        /// Whether the level's world stands still this frame (#1358): while the glance at the barrel has the lens, its way back
        /// included, the step, the cut's glows and shots, the blasts, the wormhole, the smears, the sparks and the net's clock
        /// all hold, and go on from the same state when the lens is back. Only the camera moves. The owner: the glance stops
        /// the gun and the clock, and a world that ran on under it could lose a rescue at the net to the interruption.
        /// <para>
        /// <b>The level's world, not the scene's</b>: the sky, the water, the birds and the music go on, as they do under a
        /// pause's page. And not under a drop that takes the lens from the glance, nor over a decided level: a drop is the
        /// world moving, and an ending owns the world it shows. Neither can begin under a held world (nothing lands), so
        /// both are only the safe side of a frame that saw them together.
        /// </para>
        /// </summary>
        private bool WorldHeldByGlance => _barrelGlance.Engaged && !_cinematic.Engaged && !LevelDecided;

        /// <summary>
        /// The cluster's balls the floor's net goes through this frame, their centres (#1354): every ball within a radius of
        /// the net's plane, which is the ball its beams cut, found by the frame's one walk (<see cref="WalkCluster"/>) and at
        /// most <see cref="LineSparkField.MAX_CROSSINGS"/>, an even sample over them all when there are more
        /// (<see cref="EvenSample"/>), never the first the walk met. Where the sparks are thrown from and the net burns hot. Only
        /// the cluster's: released balls are not in it. The sum and the count of them all, sampled or not, are where the loss's
        /// lens keeps the net (<see cref="NetCrossingPoint"/>).
        /// </summary>
        private readonly Vector3[] _netCrossings = new Vector3[LineSparkField.MAX_CROSSINGS];
        private int _netCrossingCount, _netCrossingsSeen;
        private Vector3 _netCrossingSum;

        //Where the net turns blue and hot (#1355), worked out once a frame from the crossings above and the falling balls
        private readonly LaserNetSpots _netSpots = new();

        //Whether the world was held last frame (#1358): the hold's two ends are said, with where the cluster stood at each
        private bool _worldWasHeld;

        /// <summary>
        /// One line as the glance's hold begins and one as it lets go (#1358), each with the cluster's centre and lowest ball,
        /// so a run's log shows the world did not move under it. On the two frames it changes, never in between.
        /// </summary>
        private void NoteWorldHeld(bool held)
        {
            _worldWasHeld = held;

            int count = 0;
            System.Numerics.Vector3 sum = default;
            float lowest = float.MaxValue;
            foreach (PhysicsBall ball in _physicsBalls)
            {
                if (ball == null) continue;
                System.Numerics.Vector3 at = ball.BallReference.Pose.Position;
                sum += at;
                lowest = MathF.Min(lowest, at.Y);
                count++;
            }

            System.Numerics.Vector3 centre = count > 0 ? sum / count : default;
            Console.WriteLine(FormattableString.Invariant(
                $"[glance] the world {(held ? "held" : "let go")} at {WallClock:F2} s: {count} ball(s) centred at ({centre.X:F4}, {centre.Y:F4}, {centre.Z:F4}), the lowest at y {(count > 0 ? lowest : 0f):F4}, {_shotBalls.Count} shot(s) in the air"));
        }

        /// <summary>Skips whichever takeover is currently running — see <see cref="CameraTakeoverEngaged"/>
        /// for why asking them all is safe. The line loss lets itself be skipped only after its first second.</summary>
        private void SkipCameraTakeover()
        {
            //The page at once, and the world back to 1 (#1330): StepLineLoss puts it up on this frame
            if (_lineLoss.TrySkip()) Console.WriteLine(FormattableString.Invariant($"[skip] line loss at {_lineLoss.Age:F2} s"));
            //Said in the run log, one line a skip, so a report that a button did not skip can be checked against what did
            if (_cinematic.TrySkip()) Console.WriteLine("[skip] drop cinematic");
            //Every opening, asked of the intro alone (#1106, the owner: always): a new chapter's, a Continue's and the player's
            //very first on a save with nothing cleared. Its own SKIP_LOCKOUT is the one wait
            if (_chapterIntro.TrySkip()) Console.WriteLine("[skip] chapter intro");
            if (_spareVolley.TrySkip())
            {
                Console.WriteLine("[skip] spare volley");
                FinishSpareVolley(skipped: true);
            }
            if (_barrelGlance.TrySkip()) Console.WriteLine("[skip] barrel glance");
        }

        //The template a shot is stamped from — the sphere, its inertia, its bare shape index and its sleep
        //threshold — is PhysicsWorld's, which stamps a fresh copy per shot rather than holding one and writing
        //this shot's pose and velocity over the last one's, as this and the Testbed both used to.

        //The launch smears: the streak a shot leaves at the muzzle, anchored there and living its own short
        //life while it fades. LaunchSmears' since #76 — the billboard, the six dials, the colour rule and the
        //additive depth-read draw stood here and in the Testbed, value for value. What stays here is when one
        //is added (Shoot), that they age every frame this screen updates, and where the draw sits in the
        //frame, which the call site in Draw states.
        private readonly LaunchSmears _smears;

        //The line loss's spark shower (#434), which shares the smears' effect instance and their draw slot
        private readonly LineSparks _lineSparks;

        /// <summary>
        /// The session's one generator: the magazine's deal (<see cref="RandomBallType"/>), the transmute's
        /// replacements, and the drop cinematic's and the chapter intro's rolls. Rebuilt for every level from
        /// <see cref="_seed"/> (<see cref="SeedSession"/>), so a level's deal is a function of its seed and the
        /// shots played. It was an unseeded static until #582, which is why no playtest report could be replayed
        /// and why a one-off like the seventeen glass bounces on #582 could not be told from noise.
        /// </summary>
        private Random _random = new();

        //The seed _random was last built from, printed as "[session] seed N"
        private int _seed;

        private MouseState _previousMouse;
        private bool _padTriggerReleased = true;

        //Whether the barrel's next arrival at its stop is felt (#378) — spent by the knock, back once the strain lets go
        private bool _aimStopArmed = true;

        //The aim's ratchet in LT (#188): the hand's aim it was last measured from, the travel since the last tick and the time
        private float _tickElevation, _tickTraverse, _aimTickTravel, _sinceAimTick;

        //The carriage's rattle (#800): the wheels' travel it was last measured from, the ground since the last bump, the
        //time, and the hash's state
        private float _rattleRoll, _rattleSlide, _rattleGround, _sinceRattle;
        private uint _rattleHash = 0x9E3779B9u;

        //Whether the cursor is the aim's or the desktop's (#99, #154). Taken on arrival at play when the
        //pointer is already in the picture — pressing the menu entry that put this screen on top is the
        //opt-in — and given back on every focus loss, after which it is only re-taken by a click inside the
        //game's own picture: until then the window can be dragged by its title bar, resized, or left alone
        //for another application.
        private bool _cursorCaptured;

        //Aiming the gun from the captured cursor and the pad's right stick, both dials and all the arithmetic
        //shared with the Testbed since #76. It holds the "a captured frame has been seen" flag that gates both
        //the aim delta and the shot edge.
        private readonly MouseAim _mouseAim = new();

        /// <summary>
        /// Where a shot fired right now would land, answered every frame by the very function that will place it
        /// (<see cref="ShotPlacement"/>) — see "The landing preview" in <c>docs/game-session.md</c>.
        /// <para>
        /// It exists because the field is a <b>box</b>, and a shot at a full pocket in its wall sticks nowhere: the
        /// ball bounces off, falls through the drain and costs the player a ball from the budget <i>and</i> their
        /// streak, for a refusal they had no way to see coming (#70). Growing the field instead was considered and
        /// rejected — there is always an edge somewhere, so the answer is to make the edge legible rather than to
        /// move it.
        /// </para>
        /// </summary>
        private XZLevel _previewCell;

        /// <summary>Whether <see cref="_previewCell"/> holds a cell — a shot fired now sticks, and there is a ghost to draw.</summary>
        private bool _previewHasCell;

        /// <summary>
        /// The structure ball <see cref="_previewCell"/> was solved against: what a shot carries beside the cell as its
        /// promise (#1192, <see cref="PhysicsBall.PromisedAgainst"/>). Null whenever there is no cell.
        /// </summary>
        private PhysicsBall _previewAgainst;

        /// <summary>
        /// How far the cluster hangs off its lattice where <see cref="_previewCell"/> is — measured on the very ball
        /// the aim reaches, and handed back by the same call that answers the cell.
        /// <para>
        /// It is what makes the ghost obey the <b>ceiling</b>. A cell is an index into a lattice this session hung
        /// once (<see cref="_clusterWorldOffset"/>); the balls are wherever the descending glass has since dragged
        /// them, <see cref="CeilingDescent.CEILING_DESCENT_PER_STEP"/> per step, plus the stretch the structure hangs with and
        /// whatever the last shot set swaying. None of that is in the lattice, and a ghost placed from the lattice
        /// alone drifted out of the cluster as a level went on. It also covers the sway and the resting stretch,
        /// because all three are the same quantity — see <see cref="ShotPlacement.CellWorldPosition"/>.
        /// </para>
        /// </summary>
        private Vector3 _previewDrift;

        /// <summary>
        /// Whether the aim reaches the cluster at all. Only when it does <b>and</b> <see cref="_previewHasCell"/> is
        /// false is a refusal <i>certain</i>, which is what the reddened crosshair says.
        /// <para>
        /// <b>The ghost is the signal; the crosshair only confirms it.</b> The ghost is drawn exactly when a shot
        /// sticks, so its absence covers every way one does not — a full pocket, open sky, or the glass by a path
        /// this preview deliberately does not walk — with no case where it says the wrong thing. The crosshair is
        /// the explicit version and is only drawn while precise aim is leaning in, because that is the only mode
        /// where the screen's centre is where the gun points: in the overview the lens looks <i>at</i> the cluster
        /// rather than along the bore, so a mark in the middle of the screen there would name a spot the barrel is
        /// not aimed at. Hence the overview gets the ghost alone, which is in the right place by construction.
        /// </para>
        /// </summary>
        private bool _previewReachesCluster;

        //A cutter aimed into the storeys the Cut may not strike (#692, BallsConstraintsBuilder.IsCutProtected): the aim
        //is refused the way one past the elevation clamp is - the marks blink, the trigger answers with the dry "no"
        private bool _cutterRefused;

        /// <summary>
        /// The dashed line of light out of the muzzle, drawn along the flight a shot fired now would take. It exists for the
        /// <b>overview</b>, where there is no crosshair and the barrel's foreshortened angle was the only clue to
        /// where the gun pointed — and it is what carries the refusal to that mode, since a red beam ending on the
        /// ball it cannot stick to says what the reddened crosshair says in precise aim.
        /// </summary>
        private readonly AimBeam _aimBeam;

        //The muzzle round's coloured mark — what says "this one, right now" since #236, in place of the white
        //ripple #175 used to breathe on the ball itself — was a halo round the round until #425 and is the
        //muzzle collar now, which keeps no state here: see MuzzleGlowStrength and DrawMuzzleCollar.

        /// <summary>Where the beam starts. Stored rather than recomputed in <c>Draw</c>, so the line, the ghost and the shot cannot disagree about where the bore is.</summary>
        private Vector3 _previewMuzzle;

        /// <summary>
        /// Slot 0's world position as the magazine was collected this frame — the centre the halo was drawn
        /// concentric with (#236). Stored for the same reason <see cref="_previewMuzzle"/> is: the ring and the
        /// ball it rang must not be able to disagree, and they would if each asked <c>Magazine.Pose</c> itself.
        /// <b>Written every frame and read by nothing since #425</b>, which replaced the halo with the muzzle
        /// collar drawn in the barrel's own pose.
        /// </summary>
        private Vector3 _muzzleBallPosition;

        /// <summary>Where it ends: the point a shot would touch, or a reach out along the aim when it would touch nothing.</summary>
        private Vector3 _previewBeamEnd;

        /// <summary>
        /// The centre of the ball the shot would touch, this frame, while <see cref="_previewReachesCluster"/>: the beam's
        /// far dashes fade out, and a cutter's line stops, where the lens sees the beam reach it (#1196,
        /// <c>AimBeam.VisibleEnd</c>).
        /// </summary>
        private Vector3 _previewBallTouched;

        /// <summary>Whether there is a beam at all — false only before a session is standing and while a cinematic has the gun.</summary>
        private bool _previewBeamVisible;

        #endregion

        #region Ball instances

        //The one walk that turns a simulated cluster into ball instances, shared with the Testbed since #76:
        //every hanging ball, every shot in flight and every released ball on its way down, each read off its
        //own body's pose, shaded by what is packed around it and offset by whatever is left of its arrival
        //glide. Both eases (the occlusion's one-second time constant, the glide's 0.08 s) and the neighbour
        //occlusion's own figures are its own, and so is the rule the whole thing exists for: every ball is
        //visited exactly once a frame, because all three of those pieces of state live on the ball itself.
        //
        //The ripple hook is what this game adds to it and the Testbed does not — handed over ONCE here rather
        //than per frame, since a method group written at a per-frame call site builds a fresh delegate every
        //time it is evaluated.
        private readonly ClusterCollector _clusterCollector = new(RippleOrCutPreview);

        //The wave a landing (and a ceiling step, and an infection's spread) sends through the cluster — its
        //walk and its figures are ClusterRipple's since #582; the screen only says where it starts and, for
        //the ceiling's wave, what colour the renderer flares it in (Ceiling.cs). Held for the life of the
        //screen because its scratch grid is reused from landing to landing; the cluster is handed in per call,
        //since BuildCluster replaces _physicsBalls wholesale every level.
        private readonly ClusterRipple _ripple = new();

        #endregion

        /// <summary>
        /// A gun as a session stands one, before the fit places it (<see cref="FitCannonAndGameCameraToLevel"/>), and the front
        /// end's own gun too (<see cref="MenuGun"/>, #1040): one home for the orbit centre, so the menu's gun stands where a
        /// session would stand it. The orbit centre is the field the cluster hangs over. No trunnion height goes in: the gun
        /// stands on the island's dished stone, so its height is the carriage's own figure of its radius
        /// (<see cref="CannonRig.TrunnionHeightAt"/>) and the pose re-seats it on every move — the wheels stay on the
        /// stone wherever the walk stands.
        /// </summary>
        internal static Cannon NewCannon() => new(new Vector3(0f, 5f, 0f), 20f);

        /// <summary>The play session's screen, built once for the life of the program and reused by every level.</summary>
        /// <param name="game">The host: the camera, the scene, the audio and the level set.</param>
        /// <param name="test">The testing levers for play, from the command line; see <see cref="_test"/>.</param>
        public GameplayScreen(BS3DGame game, SessionTestOptions test)
        {
            Game = game;
            _test = test ?? throw new ArgumentNullException(nameof(test));
            _drawMotionVelocity = DrawMotionVelocity;
            _hud = new PlayHud(game)
            {
                //Testing only (the "streak=" argument): pins what the multiplier readout SHOWS, so the capped
                //state added in #180 can be looked at. It cannot be reached by a script — it takes five
                //consecutive scoring shots — and it changes no scoring, only the display, until the first shot
                //that breaks a streak breaks this one (#845). See PlayHud.
                ForcedMultiplier = test.ForcedStreak
            };

            //Taught once, ever, and the save remembers (PlayerProgress.Lessons) — through the host's own two
            //verbs, so the write goes the one way every save write goes. The testing argument offers every card
            //and writes nothing.
            _tutorial = new Tutorial(game.WasLessonTaught, game.RecordLessonTaught, test.TutorialMode);

            //The "pad" argument pins the tutorial's hand for the whole run, and "touch" pins it to the screen (the phone's play
            //on a monitor, #1073). Which hand a LEVEL starts from - the menus' for the glyphs (#799), the same for the rumble
            //(#817) - is said in BuildLevel, per level: this screen is built once, before the mixer exists, so a line here
            //reached neither the second level nor the motors at all (#852).
            if (test.PadPrompts) _tutorial.PinDevice(Tutorial.Device.Gamepad);
            else if (test.TouchPrompts) _tutorial.PinDevice(Tutorial.Device.Touch);

            _cannon = NewCannon();

            //The queue's colours are the level's business (RandomBallType draws only among what is still
            //hanging), so what to load next is injected; the constructor deals a full queue with it, which is
            //what gives the player something to read from the first frame. What kind each dealt ball is, is this
            //screen's rule too — the deal is the one moment it is decided, and the count behind it is the
            //level's (#330). Both handed over once, here, since a delegate built per shot would allocate one per
            //round fired; the kind and the transmute state ride inside the magazine's own slots (#582).
            _magazine = new Magazine(RandomBallType, NextLoadedKind);

            //The work each physics step carries inside it, wired once here for the reason the field states
            _processContacts = () => _eventHandler.ProcessQueuedContacts();

            //The smears' billboard quad and every parameter handle their draw needs, in one construction. The
            //effect is the content manager's and is never disposed there.
            _smears = new LaunchSmears(GraphicsDevice, Game.Content.Load<Effect>("Shaders/ShotTrail"));

            //And the line loss's sparks borrow that same effect instance a third time (#434), which is why
            //all three push the trail widths per draw rather than once here - see LineSparks' own class doc.
            _lineSparks = new LineSparks(GraphicsDevice, Game.Content.Load<Effect>("Shaders/ShotTrail"));

            //The aim beam borrows the SAME effect instance — it is the same billboard between two world points,
            //and a short segment of it comes out as a dash for free. Sharing it is why both components now push
            //the trail's two widths per draw instead of once; see AimBeam's remarks
            _aimBeam = new AimBeam(GraphicsDevice, Game.Content.Load<Effect>("Shaders/ShotTrail"));

            //Its OWN effect and not the trail's, unlike the two above: this billboard is placed from a centre
            //and the view basis rather than from two world points, so there is no quad to share and no widths
            //to fight over — which is the mess sharing ShotTrail cost those two.

            //And the crosshair's own white texel, which the host used to hold for it
            _crosshair = new Crosshair(GraphicsDevice);

            //The floor alarm's net, loaded like the smears: session content, made here with the device up.
            //It is handed the ceiling flash's own red — the two are one warning at two heights, and passing
            //the constant is what keeps them from drifting apart.
            _laserGrid = new LaserGrid(GraphicsDevice, Game.Content.Load<Effect>("Shaders/LaserGrid"), CeilingDescent.CEILING_FLASH_COLOR);

            //And the blasts (#389), loaded the same way. NOT handed the host's audio, unlike Fireworks: this
            //screen is built before the host has synthesized its sounds (BS3DGame.LoadContent), so the audio is
            //passed to each Update instead of being captured here as a null.
            _blasts = new Blasts(GraphicsDevice, Game.Content.Load<Effect>("Shaders/Blast"));
            _wormhole = new Wormhole(GraphicsDevice, Game.Content.Load<Effect>("Shaders/Wormhole"));

            //The special round's rays (#820). Not on the Potato path: GamePi has no MuzzleRays effect to load
            if (!BS3DGame.PotatoPath)
                _muzzleRays = new MuzzleRays(GraphicsDevice, Game.Content.Load<Effect>("Shaders/MuzzleRays"));
        }

        //A level is played with nothing above this screen. A pause is pushed OVER it and freezes it with its
        //UpdatesUnderlying while the manager goes on drawing it underneath; the result screen is pushed the
        //same way but leaves that flag true, so the world under it keeps running (#241). Nothing draws or
        //runs beneath this screen itself: the backdrop under it on the stack is dormant either way.

        /// <summary>
        /// The one door into play, from a fresh start and from a resume alike — the manager raises this on
        /// whichever screen ends up on top, so a push, a retry's re-push and the pop of a pause or result all
        /// arrive here. What it exists for is the input state: the cursor is captured and recentred every
        /// frame while playing and left alone in the menu, so the first frame back would otherwise read the
        /// distance from wherever the player clicked to the viewport centre as an aim delta and yank the
        /// barrel across the field — and the very click that pressed the button would arrive against a stale
        /// "released" and fire a shot nobody asked for. <see cref="MouseAim.Invalidate"/> skips that
        /// first frame's aim <i>and</i> its shot test, since both live behind it.
        /// </summary>
        public override void CoveredChanged()
        {
            _mouseAim.Invalidate();
            _adsHeld = false;
            _adsPull = 0f;

            //The finger that pressed Resume or Retry is still on the glass, or lifting: adopted, not read (#1051)
            _touchLive = false;

            //And a button or trigger still held from the menu is not a fresh press of the lean's toggle (#1054). The toggle itself
            //is kept: a lean toggled in comes back as it was, unless Settings switched the mode meanwhile, which is seen here and
            //not left to the next frame's read, since a takeover resumed into reads none (LeanInput, #1140)
            _lean.SpendPress(Game.PreciseAimToggles);

            //A gamepad reports to an unfocused window and to a paused one; both triggers must be released
            //before they mean anything again. One poll on a state change, which is not a per-frame path.
            _padTriggerReleased = false;
            Game.PreviousPad = GamePad.GetState(PlayerIndex.One);

            //Arriving here IS the player's opt-in (#154): every way onto the top of the stack — Play, a level
            //tile, Resume, Retry, Next Level — is a menu entry the player just pressed, so the aim takes the
            //cursor at once instead of demanding one more click in the picture, which #99's arrive-free rule
            //cost every level start. Only a pointer already IN the picture, though: the entry may just as
            //well have been pressed by the pad or the arrow keys with the mouse parked on another monitor,
            //and warping in a pointer nobody offered is exactly the hostage-taking #99 exists to prevent —
            //the pad neither needs nor notices the capture, and a free pointer is re-taken by a click in the
            //picture as ever. The bounds test is the capture click's own, for its reason: a MouseState reads
            //coordinates over the title bar or another window quite happily. #99's two hazards are both still
            //answered: the pressing click cannot fire a shot, because the shot edge sits behind Invalidate's
            //dropped baseline and is measured against the mouse snapshot below, which already knows the
            //button is down (same hazard, and the same fix, as the menu's own _menuClickArmed); and the aim
            //cannot yank, because ApplyCursor applies nothing until the first Recentre has re-based the
            //delta. A mid-play focus loss is not this path — Update's inactive branch frees the cursor, and
            //THAT recovery still takes the click. An arrival with the window unfocused stays free too: there
            //is no press to read intent from.
            MouseState mouse = Mouse.GetState();

            _cursorCaptured = Game.IsActive
                && mouse.X >= 0 && mouse.X < GraphicsDevice.Viewport.Width
                && mouse.Y >= 0 && mouse.Y < GraphicsDevice.Viewport.Height;
            _previousMouse = mouse;

            Game.IsMouseVisible = !_cursorCaptured;
        }

        public override void Update(GameTime gameTime)
        {
            if (!IsBuilt) return;

            //Covered, but by one of the two pages that let this screen keep running (#241) — a pause stops it dead
            //and does not reach Update at all. What goes on there is the WORLD and not the GAME; see
            //UpdateUnderResult for which is which.
            if (!IsActive)
            {
                _touchLive = false;
                UpdateUnderResult(gameTime);
                return;
            }

            float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;

            //Read before the input below: a click that skips the shot ends it there (TrySkip), so reading it after
            //would never see a shot that "skipped" and its [cinematic] ended line could not print
            bool cinematicWasRunning = _cinematic.Running;

            //The benchmark's play (#1018): no hand on the gun, a lost focus pauses nothing, and its own input ends it
            if (_run.Benchmark)
            {
                if (StepBenchmarkInput()) return;
            }
            //A capture run (#946) is never the focused branch: nobody is at it, and a hand that is must not move a frame - its
            //scripted hands are the only hands there are, and the unfocused branch below runs them
            else if (Game.IsActive && !Game.Capturing)
            {
                //Hidden only once the aim actually holds the cursor (#99). While it does not, this is the
                //pointer the player manages the window with, and it has to be visible to be usable.
                Game.IsMouseVisible = !_cursorCaptured;

                //One XInput poll for the whole frame: UpdateInput and UpdateAim used to each poll the pad,
                //two OS queries of the same slot microseconds apart. Circular rather than the default
                //IndependentAxes (#352, #515): the default clamps each stick axis on its own, which is a
                //SQUARE dead zone - a small diagonal push moves the stick while the same push along a single
                //axis does not, and near the edge the reported direction pulls towards the axes. Both sticks
                //read from this one state - the right (aim, MouseAim.Update) and the left (advance,
                //GameplayScreen.Input.cs) - and a circular zone is the more correct shape for either.
                GamePadState pad = GamePad.GetState(PlayerIndex.One, GamePadDeadZone.Circular);

                //Testing only: a scripted pull of the right trigger, written into the state itself so every reader of the
                //frame's pad sees it (ScriptedPlay's padrt=)
                if (ScriptedPlay.Current is ScriptedPlay padScript)
                {
                    if (padScript.PadRightTrigger(WallClock))
                        pad = new GamePadState(pad.ThumbSticks, new GamePadTriggers(pad.Triggers.Left, 1f), pad.Buttons, pad.DPad);

                    //And its button presses (padpress=, #818)
                    pad = padScript.WithPadPresses(WallClock, pad);
                }

                //The fingers (#1051), once for the frame, before the keys and the aim read what they asked
                ReadTouch(elapsed);

                //A pause takes effect at the top of the NEXT frame, because that is where ScreenManager applies
                //stack changes — so without stopping here the rest of THIS frame would go on running against a
                //session the player has just stopped (#79): the aim would take its delta and recentre the
                //cursor, a left-button edge landing on the same frame would fire a shot, the ceiling would
                //slide, the simulation would step, and a loss detected here would stack a result screen on top
                //of the pause page. Everything below tolerates the one-frame stall by construction — it is the
                //same stall every covered frame already gives it.
                //
                //Only the pause path reports true. UpdateInput's other early exits must NOT stop the frame:
                //they write PreviousKeyboard alone and rely on UpdateAim to write PreviousPad, whereas the
                //pause path writes both itself. That is what keeps the Escape edge that un-pauses from being
                //read a second time against a stale snapshot.
                if (UpdateInput(gameTime, Game.EdgeInputAllowed, pad)) return;

                UpdateAim(gameTime, Game.EdgeInputAllowed, pad);
            }
            else
            {
                //The cursor belongs to the desktop again as soon as the window is not the one being played:
                //hidden over an unfocused window it simply disappears wherever the player moves it. Since #99
                //the capture is dropped with it, so coming back does not re-take the pointer on its own — the
                //click that brings the window forward is the one gesture the old behaviour ate.
                Game.IsMouseVisible = true;
                _cursorCaptured = false;
                _mouseAim.Invalidate();
                _touchLive = false;

                //A trigger held while the window was away must be re-released before it fires
                _padTriggerReleased = false;

                //And a held precise-aim button must not keep an alt-tabbed window leaned in — the gamepad's
                //triggers report through XInput whether the window has focus or not. A lean toggled in is kept, as
                //through a pause, and comes back with the focus (LeanInput)
                _adsHeld = false;
                _adsPull = 0f;

                //AND THE LEVEL STOPS (#355). Everything above this branch is about the CURSOR, which is what
                //losing focus was written as; it is a problem of TIME. Below this branch the world goes on
                //being played by nobody, and a player who alt-tabs to answer a message can come back to a
                //level they lost with no shot fired.
                //
                //⚠ WHAT ACTUALLY RUNS IS NOT WHAT #355 SAYS RUNS, and the difference is worth having written
                //down. Its report reads "the ceiling keeps sliding down, on wall clock" — it does not.
                //SlideCeiling only ANIMATES a step that a shot has already earned
                //(CeilingDescent's queued steps and its Update), so a field nobody is shooting at gets no new
                //steps. Three things do run, and together they are enough:
                //
                //  - StepPhysics. The cluster is a hanging lattice that never stops settling and swaying, and
                //    what the loss is read off is the LIVE lowest pose.
                //  - The last shot's OWED step. It waits CeilingDescent.CEILING_STEP_HOLD and then slides, so the descent the
                //    player fired for arrives while they are away and lands on nobody watching.
                //  - ClusterLineWatch's below-line grace, which counts in `elapsed` — wall clock. A cluster
                //    already under the line therefore loses on time alone.
                //
                //⚠ IT RETURNS, and that is the same requirement #79 met one layer in: the manager applies a
                //push at the top of the NEXT frame, so pausing without stopping here would let this frame run
                //the descent, the step and the loss check against a session that is already over. Once the
                //page is up this screen is covered and Update is not reached again, so nothing stacks a second
                //one.
                //
                //The pause page rather than a second frozen state, because it is honestly where the player is
                //and it reuses the whole existing stop rather than inventing a state to reason about; coming
                //back therefore takes a deliberate keypress, which is right, since the aim demands a click to
                //re-capture (#154) either way. The lean-out blend below does not run, so the frozen frame keeps
                //whatever lean it had — the ease-out happens on the way back instead, _adsHeld being false.
                if (Game.PauseOnFocusLoss)
                {
                    Game.PauseGame();
                    return;
                }

                //A capture run's scripted hands (#946): fire=, aim=, sweep=, rmb=, prism= and cut= on the capture's clock, as
                //the focused frame's aim update runs them, and held off by a takeover as that is
                if (Game.Capturing && !CameraTakeoverEngaged) StepScriptedHands();
            }

            //Testing only: skiptakeover= presses the skip on the wall clock (#1106), the call every skip button makes, outside the
            //focus gate for walk='s reason below
            if (ScriptedPlay.Current is ScriptedPlay skipScript && skipScript.TryTakeSkip(WallClock)) SkipCameraTakeover();

            //Testing only: walk= and turn= hold W/S and A/D for a run nobody is sitting at (see ScriptedPlay), at the
            //rates the keys use. Outside the focus gate above on purpose — such a run is launched without focus — and
            //held off by a camera takeover exactly as the keys are.
            if (ScriptedPlay.Current is ScriptedPlay script && !CameraTakeoverEngaged)
            {
                float walk = script.Walk(WallClock), turn = script.Turn(WallClock);
                if (walk != 0f) _cannon.Advance(walk * CANNON_ADVANCE_RATE);
                if (turn != 0f) _cannon.Orbit(turn * CANNON_ORBIT_RATE);

                //And the holds the keys report to the tutorial (#925): a scripted turn completes the orbit card and a scripted walk
                //the walk card, as a player's A/D and W/S do, so a run can reproduce a player who has done what the card asked
                //and then stopped. UpdateInput reports them itself while the window is the active one (and would reset a hold
                //reported twice), so this is the unfocused run's
                if (!Game.IsActive)
                {
                    _tutorial.NoteHold(Tutorial.Lesson.Traverse, turn != 0f, elapsed);
                    _tutorial.NoteHold(Tutorial.Lesson.Walk, walk != 0f, elapsed);
                }
            }

            //The benchmark's gun aims and fires by itself (#1018), before its frame below takes the pose - and in a capture run that
            //asked for the benchmark's action (capturedemo, #946), on the capture's own clock like the rest of the frame
            if (_run.Benchmark || Game.CaptureDemo) StepBenchmarkDemo(elapsed);

            //The gun's own frame — its orbit and walk, the queue's glide, the wildcards and the recoil stroke —
            //in one copy with the result page's frame below (#582)
            StepGunHardware(gameTime, elapsed);

            //Testing only: where a scripted walk or turn has put the gun, and the lens (last frame's), for a run to show it
            //is continuous; silent without walk= or turn=
            ScriptedPlay.Current?.TraceGun(WallClock, _cannon.Position, _cannon.OrbitRadius, Camera.Position);

            //The Cut's beats on the wall clock (#767): the press's charge and its hold in the hand, and the flight's pinch.
            //The hold is asked every frame it lasts (a hold is gone the first frame it is not), the click once, as the
            //charge tops out.
            _cutStaging.StepWall(elapsed);

            (float holdLeft, float holdRight, float holdLeftTrigger, float holdRightTrigger) = _cutStaging.PadHold;
            if (holdLeft > 0f || holdLeftTrigger > 0f)
            {
                Game.Rumble.Hold(holdLeft, holdRight);
                Game.Rumble.HoldTriggers(holdLeftTrigger, holdRightTrigger);
            }

            if (_cutStaging.ToppedOut)
                Game.Rumble.KickTriggers(CutRumble.CHARGED_TRIGGER, CutRumble.CHARGED_TRIGGER, CutRumble.CHARGED_TRIGGER_SECONDS);

            //And the Prism's (#1273), the same beats in the hand: the rising hold under the charge and the click at its top
            _prismStaging.StepWall(elapsed);

            (float prismLeft, float prismRight, float prismLeftTrigger, float prismRightTrigger) = _prismStaging.PadHold;
            if (prismLeft > 0f || prismLeftTrigger > 0f)
            {
                Game.Rumble.Hold(prismLeft, prismRight);
                Game.Rumble.HoldTriggers(prismLeftTrigger, prismRightTrigger);
            }

            if (_prismStaging.ToppedOut)
                Game.Rumble.KickTriggers(CutRumble.CHARGED_TRIGGER, CutRumble.CHARGED_TRIGGER, CutRumble.CHARGED_TRIGGER_SECONDS);

            StepDozing(elapsed);

            //The cinematic reads the balls where the last step left them and answers with this frame's pose.
            _cinematic.Update(elapsed, TryGetDropCentre(out Vector3 dropCentre), dropCentre, _dropFocus.FunnelShare);

            //One line when the shot ends, beside the one that opened it: how long it held the lens and why it let go
            if (cinematicWasRunning && !_cinematic.Running)
                Console.WriteLine(FormattableString.Invariant(
                    $"[cinematic] ended after {_cinematic.Elapsed:F2} s ({_cinematic.EndedBy})"));

            //And the line's own (#434), which also decides when the ending it is holding back goes up.
            StepLineLoss(elapsed);

            //The world's seconds this frame (#1330): the frame's own, except through a line loss's beat, whose clock slows
            //everything the loss shows - the step, the cut's glows, the blasts, the wormhole, the smears and the sparks, and
            //the net through WorldClock. The gun, the HUD and the play clock stay on the frame's seconds.
            float worldElapsed = _lineLoss.Slowed(elapsed);
            _slowedAway += elapsed - worldElapsed;

            if (!_cinematic.Engaged) _cinematicSubject.Clear();

            //The glance at the barrel (#1292), which nothing keeps from a level decided under it
            if (LevelDecided) _barrelGlance.Release();
            _barrelGlance.Update(elapsed);

            //And while it has the lens the level's world stands still (#1358): only the camera moves. Gated below call by
            //call as the held release is, never by a time scale; the net's clock is the world's, so it stands too
            bool worldHeld = WorldHeldByGlance;
            if (worldHeld) _slowedAway += worldElapsed;
            if (worldHeld != _worldWasHeld) NoteWorldHeld(worldHeld);

            //The chapter intro has no subject to read and no time scale to feed the step below — see the
            //class remarks on why. Just its own pose and blend, exactly like the line above.
            //Testing only (introshot=, #1109): its clock is held at the next stated moment for the one frame that is saved there
            bool introShot = _introShotNext < _test.IntroShotSeconds.Count && _chapterIntro.Running
                && _chapterIntro.Elapsed + elapsed >= _test.IntroShotSeconds[_introShotNext];
            if (introShot)
            {
                _chapterIntro.Pin(_test.IntroShotSeconds[_introShotNext++]);
                Game.RequestScreenshot();
            }

            _chapterIntro.Update(introShot ? 0f : elapsed);

            //What the saved frame shows, in numbers: the moment and the lens, so two builds' frames can be laid side by side
            if (introShot)
            {
                Vector3 lens = _chapterIntro.Position, look = _chapterIntro.Target;
                Console.WriteLine(FormattableString.Invariant(
                    $"[introshot] +{_chapterIntro.Elapsed:F3} s: lens ({lens.X:F2}, {lens.Y:F2}, {lens.Z:F2}) looking at ({look.X:F2}, {look.Y:F2}, {look.Z:F2})"));
            }

            //And the cluster it held still is let go as it comes to its last leg (#690, #1283) - see ReleaseCluster
            if (_releasePending && !IntroHoldsCluster) ReleaseCluster();

            //A step that came due while the shot was in the air waits here for its moment — see
            //CeilingDescent.Update. Before the physics step, so a released step slides on the same frame. The
            //glass's glow fades on the wall clock in the same call; the glass itself slides inside StepPhysics,
            //one physics step at a time (#577), so the solver always works against the moved body. A blue step's pour
            //(#726) counts on the same seconds, so a pause holds it where it was.
            _feedPour.Advance(elapsed);
            if (_ceilingDescent.Update(elapsed, LevelDecided, CameraTakeoverEngaged, out bool ceilingFeeding, out float ceilingWaited))
                AnnounceCeilingStep(ceilingFeeding, ceilingWaited);

            //Testing only (detonate=, #389): a bomb set off on the wall clock's schedule. Before the step, so its
            //debris moves on this frame the way a real landing's does.
            if (TryTakeForcedDetonation()) DetonateForTesting();

            //The level's own play clock (#546), on the frame's real seconds: here, beside the step, is exactly
            //the time the level is being played - and not while a chapter intro holds the release (#690's review) or flies on
            //after it (#1283), or a chapter opener's first attempt would submit a clear nine seconds longer than its retry, nor
            //while any other camera takeover has the lens (#1045: the drop cinematic's seconds are not the player's)
            _run.Seconds += PlayClock.Counts(elapsed, _releasePending, CameraTakeoverEngaged);

            //NOT STEPPED WHILE THE RELEASE WAITS (#690's review): stepped through a chapter intro at the builder's stiff
            //springs, the cluster snapped up into its seat unseen, and the swing let go after the tour was only a dip from
            //rest. Held exactly as built, it is let go by ReleaseCluster from the pose every other start begins at.
            //
            //AT REAL TIME (#1046, the owner's ruling: "the game always runs in real time; the slowing makes no sense and
            //players do not like it") EXCEPT THROUGH A LINE LOSS (#1330, his later ruling: the loss is a moment of sadness and
            //a breath, slowed like a crash seen through adrenaline). Nothing else scales the time fed to the world: the drop
            //cinematic has not since #877, the Cut's hit-stop and slow fall are gone, and RealTimeSourceTests holds both.
            //
            //AND NOT WHILE THE GLANCE AT THE BARREL HAS THE LENS (#1358, the owner's note of 2026-12-12, which replaces #1292's
            //"a camera move at the game's own pace, not a freeze"): the glance stops the gun and the clock, so a world that ran
            //on under it could swing a cluster through the net while the player could not answer. Nothing a step would move
            //moves: the cluster, the shots in the air, the falling balls and the glass's slide, which is stepped inside it.
            if (!_releasePending && !worldHeld)
            {
                StepPhysics(worldElapsed);
                NoteSimulated();
            }

            //The rest of the level's world, held with the step under the glance (#1358)
            if (!worldHeld)
            {
                //And a cut's glowing faces, on the world's time like the debris they belong to (#767)
                _cutStaging.StepWorld(worldElapsed);
                StepCutShots(worldElapsed);

                //The blasts a landing inside that step set off (#389), on the world's time like the debris they threw. The
                //rumble goes to the camera as each blast goes off.
                float blastJolt = _blasts.Update(worldElapsed, Game.Audio);
                if (blastJolt > 0f)
                {
                    Camera.Shake.Rumble(BLAST_RUMBLE * blastJolt);

                    //And the hand (#836): the owner asked whether a bomb is felt, and it was not
                    Game.Rumble.Kick(BLAST_PAD_LEFT * blastJolt, BLAST_PAD_RIGHT * blastJolt, BLAST_PAD_SECONDS);
                }

                //The impossible shot (#230): a hole that is open, stepped on the same time as the blasts, being a thing in the
                //world like them. The shots in the air are watched for an escape after each step (StepPhysics)
                _wormhole.Update(worldElapsed, Game.Audio);
            }

            //And the frame this level actually costs, judged where it is paid. The probe used to run under the
            //front end alone, so the tier was settled against a scene with no cluster in it and kept for one
            //with up to 959 balls — Onion cleared the menu at High and then played at exactly half refresh
            //(#121). The level's own build re-opened the latch; this is what closes it again, on evidence.
            //
            //Not while a camera takeover runs — the drop cinematic is the heaviest and least typical moment of a level,
            //and the chapter intro is judged on a frame with no cluster shot yet either; a verdict taken on
            //either would spend image quality for the rest of the session on a few seconds that are not play.
            if (Game.IsActive && !CameraTakeoverEngaged) Game.TuneQualityToFrameRate(elapsed, "level");

            //After the step: poses have advanced, so a ball dragged down by the descent is at its new Y now, and a
            //shot that spent the budget has had its landing. The two losses are checked here rather than only on a
            //landing, because a descent can push a ball across the death line between landings, and a spent budget
            //loses only once nothing remains in flight.
            //
            //Only the ENDINGS are held while a camera takeover runs — both put the result screen over this
            //one, and a level that ends mid-collapse (or before its own intro has even finished) takes the
            //moment the player earned off the screen before they have seen it, which is the same reason the
            //cleared countdown below waits. The floor alarm inside is NOT held: the release that engages a
            //drop cinematic is exactly the one that rescues a low cluster, and a warning frozen lit would
            //blaze across the player's reward for the whole dive down the drain.
            //On the SIMULATED seconds (#577): the line's grace judges how long the cluster stayed under it, and
            //below 30 FPS the world lives through less than the frame's wall time. Fed the wall clock, a swing
            //the world spent 0.8 s under took 1.2 s at 20 FPS and lost a level a fast machine survives - and the
            //level generator's sag gate, which runs this very rule, already counted simulated seconds.
            _lineAlarmHeld = false;
            CheckLevelLost(_simulatedThisFrame, mayLose: !CameraTakeoverEngaged, heldStill: worldHeld);

            //The line's alarm on the frame's own seconds, as the sound's fade is: it is the player's warning, not the world's
            _lineAlarm.Update(elapsed, _lineAlarmHeld);
            _hud.SetLineAlarm(_lineAlarm.Glow, _lineAlarm.Swell);

            //Where a shot fired now would land. After the step, so the ghost sits against the poses the player is
            //looking at rather than the ones from before this frame's physics.
            UpdateShotPreview();

            //The smears and the sparks stand with the world under the glance (#1358)
            if (!worldHeld)
            {
                _smears.Update(worldElapsed);

                //The world's seconds, exactly as the smears above take them: the shower answers a moment rather than running
                //inside the simulation, but it is the moment the world slows for (#1330)
                _lineSparks.Update(worldElapsed, _netCrossings.AsSpan(0, _netCrossingCount), _laserGrid.PlaneY);
            }

            //And the net's colours round them, and round every released ball falling through it (#1355)
            UpdateNetSpots();

            //The Prism's hint (#845, #1273) is asked here, once a frame, and costs a field walk only when the field or a
            //round's colour has changed since it was last asked (ColourCanScore)
            //and the play clock, which the time bonus under the score is read off (#1045): frozen at the clear through a won
            //level's cleared beat, so the readout fades with the other playing readouts and the streak keeps its place under it,
            //and none once a level is lost (TimeBonusReadout.Clock)
            //The readout says the clock is paused (#1197) under the drop camera and the glance at the barrel on a level still being played: not under a
            //chapter intro's held release (the clock has not started), nor once the level is decided, where the readout stands
            //at the clear's figure and fades, or is gone (the spare volley, the line loss, the clearing shot's own drop)
            _hud.Update(elapsed, _run.Score, PrismIsTheCure(), TimeBonusReadout.Clock(_phase, _run.Seconds, _run.EndSeconds),
                clockHeld: (_cinematic.Engaged || _barrelGlance.Engaged) && !_releasePending && !LevelDecided);
            //The skip hint over whichever takeover a click can skip (#699): the drop or the chapter's tour. Not over the drop
            //of the shot that cleared the level (the owner, 2026-10-04): the player has finished and there is nothing left
            //to skip to, so it says nothing, though a click still skips it. A drop running over a decided level is over a
            //cleared one: a loss waits for the drop to end (mayLose), and a drop never begins over a decided level
            //(TryBeginDropCinematic). It is usually the clearing shot's own drop, but not only: a second shot already in
            //the air can land during another shot's drop and empty the field (CheckLevelCleared is not gated by the
            //takeover), and then the hint goes part way through that drop - the level is over there too, which is the rule.
            //Never in a capture run (#1178): nobody is there to skip a film, and the hint must not even rise unseen. The lone
            //draw under a tour is held off below, but a hint risen behind it was drawn fading out with the HUD as the tour handed
            //the gun over (the owner, of the trailer's first shot: it shows for a moment and vanishes), and a drop's with the HUD up.
            //The gate stands round the calls, not in them: the opening's hint is handed the intro running and nothing else
            //(ChapterIntroSkipTests, #1021)
            if (!Game.Capturing)
            {
                if (_cinematic.Running)
                    _hud.UpdateSkipHint(elapsed, !LevelDecided, chapterIntro: false, _cinematic.Elapsed, float.MaxValue);
                else
                    _hud.UpdateSkipHint(elapsed, _chapterIntro.Running, chapterIntro: true, _chapterIntro.Elapsed, _chapterIntro.Remaining);
            }

            //The tutorial's card (#189): the settings row read here every frame, a camera takeover hiding it, and
            //a decided level ending it. A lesson just done is answered the way a point scored is — the HUD's own
            //kick, and the rating's chime at its root — because the card is a small dare and doing it wins it.
            //The wildcard's card (#735) is the first one at the muzzle's: armed until taught, so this fires it once
            if (_magazine.Slot(0).Kind == BallKind.Wildcard) _tutorial.Trigger(Tutorial.Lesson.KindWildcard);

            //And the dead weight's (#1023), the first ball to come to rest wearing the mark
            OfferDeadWeightCard();

            _tutorial.SetToolReadiness(ToolCanBeArmed(PowerupKind.Prism), ToolCanBeArmed(PowerupKind.Cut));
            _tutorial.Update(elapsed, Game.IsTutorialEnabled, CameraTakeoverEngaged, LevelDecided);

            //Testing only (#1337): the card that is up, said once as it comes up, so a "logshots" run's log places a card
            //among the level's events (the glass's after the "[ceiling] Step" line that fires it)
            if (_test.LogShots && _tutorial.Caption != _loggedCard)
            {
                _loggedCard = _tutorial.Caption;
                if (_loggedCard != null) Console.WriteLine($"[tutorial] card '{_loggedCard}'");
            }

            UpdateNetReveal(elapsed);

            if (_tutorial.TakePraiseCue())
            {
                _hud.KickTutorial();
                Game.Audio.PlayStarEarned(0, 1, 0f);
            }

            //The "fire" chip for a player who has stopped (#925), after the card above so it reads the card's state of this
            //frame. Anything that already has the player's attention, or that would make the word false, takes it down and
            //restarts its count: a card up or queued, a camera takeover or the chapter's tour still holding the release, the
            //glass stepping or its alarm, the floor's net, a shot still in the air, a decided level, the Tutorial row off
            bool fireHintWas = _fireHint.Showing;
            FireHint.Distractions distractions = FireHintDistractions();
            _fireHint.Update(elapsed, in distractions);
            _hud.SetFireHint(_fireHint.Presence, _fireHint.Age);

            //One line when the chip comes and one when it goes, on the clock shot= counts, so a run says when it was up
            if (_fireHint.Showing != fireHintWas)
                Console.WriteLine(FormattableString.Invariant(
                    $"[firehint] {(_fireHint.Showing ? "up" : "down")} at {WallClock:F2} s ({_run.Seconds:F2} s of play, next pause {_fireHint.Threshold:F0} s)"));

            //The precise-aim hint's clock (#1332), after the card above so it reads the card's state of this frame
            StepAimHintClock(elapsed);

            //The warning at the last three shots (#1292), after everything it waits for has had its frame
            StepLastShots(elapsed);

            //The unused balls fired off and counted (#881), once the drop cinematic has let the lens go: before the camera, whose pose
            //it is part of
            StepSpareVolley(elapsed);

            UpdateCamera(elapsed);

            //Last, because FinishLevel hands the player the result screen — pushed over this one, so the rest
            //of this frame still ran against a consistent session and nothing above it has torn anything down.
            //
            //A loss needs no entry here: LoseLevel shows the result screen straight away (the same one a clear
            //lands on), or StepLineLoss does when the line's hold ends.
            //The readouts of playing fade from the beat's first frame (#862), a drop cinematic's or not
            if (_phase == LevelPhase.ClearedBeat) _clearedElapsed += elapsed;

            //Frozen under a drop cinematic and the volley's count, not under the volley's held lens (#1198): the rest of the beat
            //runs beside the gun, and the result page eases out from there. ⚠ Not CameraTakeoverEngaged, which the held lens
            //keeps true: the countdown would never end (ClearedBeatCountdown, held by SpareVolleyTests)
            if (_phase == LevelPhase.ClearedBeat
                && !ClearedBeatCountdown.Waits(_cinematic.Engaged, _chapterIntro.Engaged, _lineLoss.Engaged, _spareVolley))
            {
                _clearedCountdown -= elapsed;
                StepSceneShow();
                if (_clearedCountdown <= 0f) FinishLevel();
            }
        }

        //The card a "logshots" run last named (#1337)
        private string _loggedCard;

        /// <summary>
        /// The sleeping gun's frame (#230): whether anything was touched since the last one, and the gun's sag,
        /// breath and snore off the answer. Played frames only — a pause does not reach here, so time on the pause
        /// page does not count towards a nap, and nothing here runs under the result page.
        /// </summary>
        private void StepDozing(float elapsed)
        {
            Vector3 aim = _cannon.AimDirection;
            Vector3 stand = _cannon.Position;
            int shots = _run.Score.ShotsFired;

            bool stirred = Vector3.DistanceSquared(aim, _dozeAim) > 1e-10f
                || Vector3.DistanceSquared(stand, _dozeStand) > 1e-8f
                || shots != _dozeShots
                || _adsHeld
                || Game.PreviousKeyboard.GetPressedKeyCount() > 0
                || _previousMouse.LeftButton == ButtonState.Pressed
                || _previousMouse.RightButton == ButtonState.Pressed
                || _previousMouse.MiddleButton == ButtonState.Pressed
                || PadTouched(Game.PreviousPad);

            _dozeAim = aim;
            _dozeStand = stand;
            _dozeShots = shots;

            //The letters leave from over the gun's trunnions rather than from its muzzle: from the stand behind it
            //the muzzle is the far end, down among the cluster's lowest balls, and a Z has to be seen to come
            //out of the GUN
            Vector3 over = _cannon.Position + Vector3.Up * SNORE_LIFT;
            if (_dozing.Update(elapsed, stirred, over)) Game.Audio.PlaySnore();

            _cannon.Droop = _dozing.Droop;
        }

        /// <summary>
        /// The pad's "any key" for the sleeping gun (#818): a button or the D-pad down, a trigger pulled past
        /// <see cref="PAD_TOUCH_TRIGGER"/> or a stick off its rest. Without it a pad player's buttons never woke the gun -
        /// only the aim moving did, and a stick pressed against an aim stop moves nothing.
        /// <para>
        /// ⚠ The triggers come raw, with no dead zone on either platform (MonoGame 3.8.5 and 3.8.6.1: the reading over 255 on DirectX,
        /// the SDL axis over 32767 on DesktopGL, where the trigger BUTTON bits are also set for any reading above zero),
        /// and a worn or third-party trigger rests at a few counts: read above zero, it would keep the gun awake for
        /// ever. So the buttons are named one by one, the trigger bits left out, and the triggers held to a threshold.
        /// The sticks are read through the play loop's circular dead zone, so off zero is a hand.
        /// </para>
        /// </summary>
        private static bool PadTouched(GamePadState pad)
        {
            if (!pad.IsConnected) return false;

            GamePadButtons b = pad.Buttons;

            return b.A == ButtonState.Pressed || b.B == ButtonState.Pressed || b.X == ButtonState.Pressed
                || b.Y == ButtonState.Pressed || b.LeftShoulder == ButtonState.Pressed || b.RightShoulder == ButtonState.Pressed
                || b.Back == ButtonState.Pressed || b.Start == ButtonState.Pressed || b.BigButton == ButtonState.Pressed
                || b.LeftStick == ButtonState.Pressed || b.RightStick == ButtonState.Pressed
                || pad.DPad != default
                || pad.Triggers.Left > PAD_TOUCH_TRIGGER || pad.Triggers.Right > PAD_TOUCH_TRIGGER
                || pad.ThumbSticks.Left != Vector2.Zero || pad.ThumbSticks.Right != Vector2.Zero;
        }

        /// <summary>How far a trigger has to be pulled to count as a touch: XInput's own threshold, 30 of 255.</summary>
        private const float PAD_TOUCH_TRIGGER = 30f / 255f;

        /// <summary>
        /// The gun's own frame: the carriage's orbit and walk (<see cref="Cannon.Update"/>), the loaded queue
        /// gliding into the slot the fired ball left, every
        /// wildcard turning over together (#330) and the recoil stroke sliding home. <b>Wall clock</b>, all four,
        /// never the simulation's step: this is the gun answering the shot, not the world.
        /// <para>
        /// One copy for both frames that run it — <see cref="Update"/> and <see cref="UpdateUnderResult"/> — which
        /// each carried their own until #582, in two different orders. That never mattered and still does not:
        /// the four touch disjoint state (the carriage's pose and aim, the magazine's slots, the
        /// wildcard clock with the shots' colours, the recoil phase) and none reads another's, so the result page's
        /// frame kept its behaviour when it took this order. A piece of the gun added to one frame and not the other
        /// is what this method exists to make impossible.
        /// </para>
        /// </summary>
        private void StepGunHardware(GameTime gameTime, float elapsed)
        {
            _cannon.Update(gameTime);

            //The queue glides forward into the slot the fired ball left rather than snapping, and the same call
            //runs a re-coloured ball's dissolve out of its old colour (#582 moved that countdown into the magazine)
            _magazine.Step(elapsed);

            //A wildcard cycling in the bore is the gun saying what is loaded, so it turns over on the same clock
            StepWildcards(elapsed);

            //The gun slides home — the tube in its cradle and the carriage under it, both off the one stroke the
            //shared Cannon owns since #115
            _cannon.StepRecoil(elapsed);
        }

        /// <summary>
        /// The frame this screen gets while the result page stands over it (#241). It used to get none: the
        /// page froze the session the way a pause does, and the arena the player had just won stopped dead
        /// behind the numbers — the cluster hanging perfectly still, the last of a collapse halted half way
        /// down the drain. A pause is a game put down mid-move and is right to freeze; an ending is the arena
        /// carrying on without a player.
        /// <para>
        /// <b>So what runs here is the world, not the game.</b> The simulation, and the gun's own answer to
        /// the last shot. Nothing belonging to <i>playing</i> does: no input or aim, no landing preview, no
        /// ceiling descent, no ending, no quality verdict — and above all no camera, because the page is
        /// itself easing the lens off the gun and out onto the front end's orbit, and two writers of one pose
        /// is one of them losing. The HUD is not stepped either, for the plainest of reasons: it is not drawn
        /// once the level is over (see <see cref="Draw"/>).
        /// </para>
        /// <para>
        /// <b>Leaving the rules out of this method is not what holds them.</b> Contacts are processed from
        /// <i>inside</i> the step, so a shot still in the air lands straight back into
        /// <see cref="OnBallLanded"/> whatever this method chose to call — and on a cleared field that would
        /// have re-fired the whole celebration while the countdown stood in for the phase (it had already run
        /// itself down to zero). <see cref="LevelOver"/> is what holds them, at each of those doors.
        /// </para>
        /// </summary>
        private void UpdateUnderResult(GameTime gameTime)
        {
            float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;

            //The gun settling. A loss lands on whatever frame the descent reached the line, so the tube can
            //still be mid-stroke and the queue mid-glide when the page arrives — and a gun frozen in front of
            //a cluster that is plainly still swinging is this very issue, one object further out. Wall clock,
            //as in the frame above: the recoil and the glide are the hardware answering the shot.
            StepGunHardware(gameTime, elapsed);

            //At real time, as the frame above (#1046). A drop cinematic is over before this page can exist: neither
            //ending is declared while one is engaged (the countdown freezes for it, the loss waits on mayLose).
            StepPhysics(elapsed);
            NoteSimulated();

            //The net that ended the level is still cutting into the cluster under the page, and is heard doing so (#702).
            //Asked for every frame, so every way off the page - Retry, Next Level, Main Menu with the session kept or
            //torn down - silences it by not asking any more
            if (_laserGrid.HoldsTheLoss) Game.Audio.HoldLineHum();

            //And a blast still going off when the page arrived (#389) carries on with the world it belongs to —
            //a flash frozen half-bright behind the numbers is this very issue, one effect further out. Its jolt is
            //dropped: the page is easing the lens out onto the front end's orbit, and the camera is not ours.
            _blasts.Update(elapsed, Game.Audio);

            //And a cut's faces cool with the world they belong to (#767)
            _cutStaging.StepWorld(elapsed);

            //And a wormhole still swallowing when the page arrived (#230) shuts in its own time, for the same reason
            _wormhole.Update(elapsed, Game.Audio);

            //And the net that lost the level goes on throwing sparks from every ball it is still cutting (#1354), for as long
            //as it stands; under any other page there is no net to cut with
            if (_laserGrid.HoldsTheLoss && _physicsBalls != null) WalkCluster(out _, out _);
            else ForgetNetCrossings();
            _lineSparks.Update(elapsed, _netCrossings.AsSpan(0, _netCrossingCount), _laserGrid.PlaneY);

            //And the net's colours: a cleared level's last released balls still fall through it under the page (#1355)
            UpdateNetSpots();
        }

        /// <summary>
        /// The session's frame, run by the screen itself (#65's second half): the host is asked for the
        /// setting's slices, and the gun, the cluster, the shots and the glass go into the gaps between them.
        /// The ordering is the pipeline's and is load-bearing throughout — the balls over the opaque scene,
        /// the trails additively over them, the drain's glass compositing over both, the ceiling last of the
        /// session's objects because it is translucent, and the HUD and crosshair in display space after the
        /// one exit from linear light.
        /// </summary>
        public override void Draw(GameTime gameTime)
        {
            //The setting alone, not nothing at all: this screen does not draw what is under it (it draws the
            //setting itself), so the backdrop below is never reached and a bare return would leave the frame
            //with no target bound, no clear and no resolve — the back buffer as the last Present left it, with
            //the FPS line and a menu page composited onto it. It happens for exactly one frame whenever the
            //session is torn down from inside Update, which the result screen's "Main Menu" does when it is
            //pressed with the keyboard or the pad: TearDown is immediate while the stack's pop is deferred to
            //the next frame.
            if (!IsBuilt)
            {
                Game.DrawSetting();
                return;
            }

            //THE OVERLAY — the HUD and the crosshair — is display space, drawn after the resolve at the foot of
            //this method. Under a page's blur it is drawn into a LAYER instead (#438), so it softens with the
            //arena rather than staying pixel-sharp over a frame that has gone out of focus; and the layer is
            //the FIRST thing the frame draws, before the scene target is ever bound, for the rule the sharp
            //foreground layer learned the expensive way: a target is bound once a frame and the back buffer
            //last of all, because binding a discarded target clears it (see BS3DGame.BeginSceneDraw). The
            //blurred layer is composited back over the resolved frame exactly where the direct draw would
            //have gone, so nothing above or below it in the frame moves. Free on every unblurred frame, which
            //is all of play: the direct path is what it always was.
            //⚠ A LOST level keeps two readouts where a won one keeps none (#639): the side cut and the magazine
            //stay up through the loss's hold and under the result page, so the player can read the field that
            //beat them — the owner's rule, "lost, we keep it; won, it goes". A clear has nothing left hanging
            //to show. Drawn sharp and never into the blurred layer: they stand there to be READ while the page
            //is up, which is exactly what a softened copy would not allow (the running account #438 blurs is
            //the rest of the overlay, and that is gone on either ending).
            //⚠ AND NOT OVER A CHAPTER'S OPENING TOUR (#693): the score, the balls left, the side cut, the magazine
            //strip and the chips were readouts of a game nobody could touch yet, pinned over a flight across the
            //scene. Hidden for the whole tour and faded back in as the camera eases home, whole by the frame the gun
            //answers (ChapterIntro.HudOpacity). Only the intro: the drop cinematic and the line-loss takeover keep
            //their HUD on purpose (#639), so this does not ask CameraTakeoverEngaged. The fade goes through the
            //overlay layer, the one place the whole readout can be made translucent at once; under a page's blur
            //the blur's own composite takes the layer and the fade is dropped for those frames - a pause taken
            //in the second the HUD is coming back.
            //⚠ AND NOT THROUGH A WON LEVEL'S CELEBRATION (#862): the moment the field is empty the readouts of playing -
            //the chips, the queue, the side cut, balls left, the streak - fade out through the layer over
            //CLEARED_HUD_FADE_SECONDS, while the score and the awards flying into it (the clear's bonus among them) and a
            //drop's skip hint stay sharp over it, drawn straight onto the frame, until the result page takes the frame.
            //Under a page's blur the beat's layer carries the account alone; the Potato path, which has no layer, drops
            //the rest at once.
            //The benchmark's play (#1018) shows no HUD: nobody is playing it
            //Nor for a capture run's (#946), which is made of nothing but the picture - unless it asks for the HUD of play
            //(capturehud, #1177: the trailer's footage is the game as a player sees it)
            float hudOpacity = _run is { Benchmark: true } || Game.CaptureHidesHud ? 0f : _chapterIntro.HudOpacity;
            bool overlayUp = !LevelOver && hudOpacity > 0f;
            bool lossPreviews = LevelOver && _pendingFailure != LevelFailure.None && !Game.CaptureHidesHud;
            float overlayBlur = overlayUp ? OverlayBlur : 0f;
            bool clearedBeat = overlayUp && _phase == LevelPhase.ClearedBeat;
            float layerOpacity = hudOpacity * (clearedBeat ? PlayReadoutsOpacity : 1f);
            HudParts layerParts = !clearedBeat ? HudParts.All : overlayBlur > 0f ? HudParts.Account : HudParts.Field | HudParts.Play;
            bool overlayFading = overlayUp && overlayBlur <= 0f && (clearedBeat ? layerOpacity > 0f : hudOpacity < 1f);
            bool overlayLayered = (overlayBlur > 0f || overlayFading) && Game.BeginOverlayLayer();

            if (overlayLayered)
            {
                DrawOverlay(layerParts);
                if (overlayBlur > 0f) Game.EndOverlayLayer(overlayBlur);
            }
            //A chapter's tour hides the HUD, so its first draw waited for the frame the tour hands the gun over, and that
            //draw is dear the first time (the text, the queue's discs, the chips' backings): 24 ms on a GTX 1060 with a
            //Ryzen 5 3600 (#1240). So on the level's first frame, the HUD hidden for the tour, it is drawn once into the
            //overlay layer and never composited. The layer is the frame's first target as on a faded frame, so no target is
            //bound twice; the Potato path has no layer and keeps the cost
            else if (!_hudWarmed && !overlayUp && !LevelOver && _chapterIntro.Running && _run is not { Benchmark: true }
                && !Game.CaptureHidesHud && Game.BeginOverlayLayer())
                DrawOverlay();
            _hudWarmed = true;

            //This frame's ball collection, opened here and closed by the one Draw below. It is a ref struct and
            //lives as a LOCAL, deliberately: BeginFrame is the only thing that can open one, it empties the
            //buckets on the way and it throws if a second is opened before the first is drawn — which is what
            //makes "every ball is visited exactly once" structural rather than a rule to remember. The
            //occlusion ease, the attach glide and the ripple all advance state on the ball itself, so a second
            //visit would run all three at double speed while the buckets still looked perfectly correct.
            //Stated, not inherited: the set is shared with the front end's preview, which hangs whatever map it
            //rolled in whatever that map is made of (#258).
            Game.Balls.Style = _run.BallStyle;

            //And what a wildcard is crossing between this frame, stated on the same terms and for the same
            //reason (#330): the set is the whole program's, the crossing belongs to this session, and every
            //wildcard the frame draws — in the bore, at the muzzle, in the air — reads it from here, so no two
            //of them can show different colours at one instant.
            Game.Balls.SetWildcardCrossing(_wildcard.From, _wildcard.To, _wildcard.Progress, _wildcard.Returning);

            //THE MOTION BLUR (#402): this frame's gun poses, taken once here — the rounds in the bore about to be
            //collected are carried back by the barrel's motion, and the gun's own draw below uses the same two
            //matrices, so the tube and what it holds cannot disagree about where they were. Recorded only on a frame
            //that is blurred: the rest of the time nothing here runs and the collection is what it always was.
            Matrix barrelWorld = _cannon.BarrelWorld();
            Matrix carriageWorld = _cannon.CarriageWorld();

            _motionThisFrame = false;
            bool motion = Game.MotionBlurActive;
            Game.Balls.RecordMotion = motion;
            if (motion) PrepareMotion(barrelWorld, carriageWorld);

            BallDrawFrame ballFrame = Game.Balls.BeginFrame(Camera);

            //The cluster, the shots in flight and the released balls falling, each off its own body's pose — so
            //what the player is looking at IS the simulation. On the DRAW clock, since the ease, the glide and
            //the ripple are all purely about what is on screen.
            //
            //The last argument is the height above which a released ball that has STOPPED counts as dead
            //weight (#342): the field's own floor where the glass has taken it, so a group stuck up among the balls
            //is marked and one lying on the island's stone on its way into the drain is not. The loose timeout's
            //floor too (#1191), so the mark and the going agree on which balls are stuck
            _clusterCollector.Collect(ballFrame, (float)gameTime.ElapsedGameTime.TotalSeconds,
                _physicsBalls, _shotBalls, _fallingBalls, _renderAlpha, FieldFloorY,
                motion ? BallShutterSeconds : 0f);

            //And the loaded queue into the very same frame — this screen's own loop, because the barrel's bore
            //and the transmute cross-fade are its own business
            CollectMagazineBalls(ballFrame);

            //And the shots a wormhole is swallowing (#230), each where its spiral has it and as small as it has got
            _wormhole.CollectBalls(ballFrame);

            //A blast's light on everything the shared instanced effect draws — the balls, the island, the gun —
            //stated for this frame only and before the scene lights are applied, which BeginSceneDraw does (#389).
            if (_blasts.TryGetLight(out Vector3 flashAt, out Vector3 flashColor, out float flashRange))
                Game.SetSceneFlash(flashAt, flashColor, flashRange);

            //The glass's own shadow on the island and the cluster under it (#553), consumed by the shadow pass
            Game.CastCeilingShadow(Game.CeilingRenderer, _ceiling.World);

            SceneFrame sceneFrame = Game.BeginSceneDraw();

            //What the plate hangs from (#896), from under the plate: with the setting, behind the glass, before the fires
            //(the host holds the why)
            Game.DrawCeilingRigging(Game.CeilingRigging, _ceiling.World, overGlass: false);

            //The savanna's fires with the setting they stand in (#641), so the copy the ceiling's glass bends holds them
            Game.DrawTranslucentsBehindGlass(sceneFrame);

            //Everything so far is the setting, which from under the plate is all that stands behind the ceiling's
            //glass: the copy it bends is taken here, before the gun and the cluster hang in front of it (#541).
            Game.GrabCeilingBackground(Game.CeilingRenderer, _ceiling.World);

            //The barrel, its collar, the carriage and the hat — one method, because the front end draws the very same
            //gun over a session it kept (#650). The poses are the locals taken above (with the carriage's, for the
            //motion blur): the window's glazing is drawn with the barrel's own further down, so the one pose serves
            //both rather than being built a second time from a second read of the stroke.
            DrawGun(barrelWorld, carriageWorld);

            //The level's crates (#257), opaque, with the gun
            _crateField?.Draw(Camera, Game.SceneEffectParams);

            //The ghost of where the loaded ball would land (#894), into the same frame AFTER the shadow pass BeginSceneDraw
            //ran, so it casts nothing: the shadow pass applies the dissolve channel's dither (#920) but not the ghost's size,
            //which is a vertex-side scale its depth vertex shader does not do, so a ghost collected before it threw the
            //shadow of a whole ball on neighbours while the ghost itself beat between a third of one and a whole one. It
            //is still a ball in the cluster's own frame, so it is bucketed and LOD-picked with the rest and drawn by the
            //same instanced draw, and it still receives the sun and the shadows of the others
            //Not in a capture run (#946) unless it asks for the aim (captureaim): a ghost is a pointer, and nobody holds the aim
            if (!Game.HidesAimPreview) CollectShotPreview(ballFrame);

            //A kind card's ball (#735), into the same frame AFTER the shadow pass BeginSceneDraw ran, so it casts nothing
            CollectTutorialBall(ballFrame, layerOpacity);

            //Everything collected above, as one instanced draw per ball type and LOD level — and the frame's
            //collection is closed by it. The heartbeat runs on the WALL clock: the balls go on breathing while
            //a pause has the session frozen, because it is what they are and not something they are doing.
            //A loaded cutter's charge (#767) rides along: its saw's spin-up and its light's surge, put back after the draw
            //so nothing else drawing through the shared set inherits them.
            Game.Balls.CutterGlow = _cutStaging.Glow;
            Game.Balls.CutterSpinOffset = _cutStaging.SpinOffset;
            Game.Balls.Draw(WallClock);
            Game.Balls.CutterGlow = 1f;
            Game.Balls.CutterSpinOffset = 0f;

            //From under the plate the ceiling's pane goes here, after the last thing that writes depth and BEFORE the
            //additive layers below (#1013). Those layers stand between the lens and the glass and hold no depth, so the
            //pane, which writes its pixel whole from a copy taken before any of them (GrabCeilingBackground), painted over
            //every one it stood behind on screen: the aim beam vanished against the plate, as did a shot's smear fired up
            //past the cluster. From level with the plate or above, what hangs under the glass is seen through it, so there
            //the pane keeps its slot at the end.
            bool paneBeforeLayers = Game.CameraUnderCeiling(_ceiling.World);
            if (paneBeforeLayers) DrawCeilingPane();

            //The aim beam opens the layers over the opaque scene, depth-read, so the cluster and the gun occlude it.
            //Its dashes are light added to the frame, as the smears, the sparks and the blasts after it are, so the
            //order among them changes nothing: a shot's flare adds over the guide that aimed it wherever the two
            //cross. It puts back the states it found.
            if (!Game.HidesAimPreview) DrawShotPreviewBeam();

            //Over the opaque scene (which the depth buffer now holds, so the cluster and the gun occlude
            //them) and additive, so they glow through the glare. It puts back exactly the states it found,
            //so the frame's translucent baseline still stands for the glass below.
            _smears.Draw(Camera);

            //In the smears' own slot and states, for the same reasons: additive over the opaque scene, so the
            //cluster and the gun occlude the shower and it blooms through the glare with them (#434).
            _lineSparks.Draw(Camera);

            //A special round's rays (#820), in the smears' slot for their reasons: added light, depth-read, so the
            //cluster in front of the muzzle covers them and they bloom through the glare
            DrawMuzzleRays(barrelWorld);

            //The blasts (#389), in the same slot and the same states: additive and depth-read, so what stands
            //nearer the lens than a blast hides it, and before the drain's glass so the funnel composites over a
            //blast seen down its throat exactly as it does over a smear.
            _blasts.Draw(Camera);

            //The impossible shot's wormhole (#230), in the blasts' slot for their reasons; premultiplied rather than
            //additive, because its throat is black, and it puts back the states it found
            _wormhole.Draw(Camera);

            Game.DrawSettingGlass();

            //The floor alarm, in the trails' states but AFTER the drain's glass and, seen from above the plate, BEFORE
            //the ceiling's, because the net lies between the two in Y and neither translucent draw can depth-test against
            //it (the net writes no depth): the funnel is entirely below the net, so a cinematic looking
            //down the throat has the net in front of the glass — drawn earlier, the cone would wrongly dim
            //it — while the descending plate is above, so an overhead shot seeing the net through the glass
            //still gets the plate composited over it (from under the plate the net is nearer than the pane, which
            //is already drawn: paneBeforeLayers above). Wall-clock driven, so its pulse and its linger-and-
            //fade keep running while a result screen covers this screen and only draws still arrive.
            //The four emitters' lenses first (#874), glass writing no depth, so the cones that start at their crests are
            //drawn over the glass and not behind it - and glowing with the very brightness the beams are drawn at
            _emitters?.DrawLens(GraphicsDevice, Camera, Game.SceneEffectParams, LensLight(), _laserGrid.CoolLight);

            _laserGrid.Draw(Camera, WorldClock);

            //The glass the cluster hangs from, last of the session's objects when the camera is level with the plate or
            //above it (from under it, it went in before the additive layers: paneBeforeLayers)
            if (!paneBeforeLayers) DrawCeilingPane();

            //The plate's rigging from level with it or above (#896): in front of the pane, so after it
            Game.DrawCeilingRigging(Game.CeilingRigging, _ceiling.World, overGlass: true);

            //And the gun's own glass after all of them, because it is far and away the nearest translucent
            //surface in the frame: the loaded queue it covers is in the depth buffer by now, and so are the
            //drain's cone and the descending plate the barrel is seen against — composited first, this pane
            //would let both of those bleed through it. Drawn with the barrel's own pose, recoil and all.
            Game.CannonRig.DrawGlass(Camera, barrelWorld, Game.SceneEffectParams);

            //A page's own foreground over this frame (#856: Help's live balls, opened from the pause), into the sharp
            //layer the host composites over the UI at the end of its Draw - after the balls and the glass, as the backdrop
            //does, and before the velocity pass, whose record the aside keeps (BallRenderSet.DrawAside)
            Game.DrawPageForeground();

            //The velocity pass rides the frame's close: after the last of the scene and before the resolve, which is
            //the one moment it can bind a target of its own without costing the scene target a second resolve
            Game.FinishSceneDraw(sceneFrame, _drawMotionVelocity);

            //Display space from here down: the resolve is the frame's one and only exit from linear light,
            //and the overlay and the FPS overlay (a component, drawn in base.Draw after this) are sRGB.
            //Not once the level is over. The result screen states the score itself, so the in-play readout
            //behind it is the same figure said twice — and worse, the corners are the only thing on the frame
            //that would still be pinned to the screen while the camera is released and swings out around the
            //arena. An award caught mid-flight is the visible half of that: it ages on the play clock, which
            //is not stepped under the page (#241 runs the world there, not the readouts), so it would hang
            //frozen and be reprojected against a moving camera, sliding across the frame on its way to a
            //score nobody is playing for any more.
            //
            //Blurred under a page, the overlay was drawn into its layer at the top of this method, and what
            //goes here is the layer softened (#438); sharp, it is drawn straight onto the frame as ever.
            if (overlayLayered && overlayBlur > 0f) Game.CompositeOverlayLayer(overlayBlur);
            else if (overlayLayered)
            {
                Game.FadeOverlayLayer(layerOpacity);
                if (clearedBeat) DrawOverlay(HudParts.Account);
            }
            else if (clearedBeat) DrawOverlay(HudParts.Account);
            else if (overlayUp) DrawOverlay();
            else if (lossPreviews) DrawOverlay(HudParts.Field);
            //The tour hides the HUD, all but the line that says it can be skipped (#699) - and that line only while
            //this screen is on top (#814). It is drawn straight onto the frame, past the blur a page puts over the rest,
            //and its fade is stepped by an Update a covered screen does not get, so under the pause it stood sharp at
            //full strength telling the player a click would skip what the page had stopped
            else if (!LevelOver && IsActive && _hud.SkipHintShowing && _run is not { Benchmark: true } && !Game.Capturing) _hud.DrawSkipHintAlone(_tutorial);
        }

        /// <summary>
        /// The gun's opaque parts in the order they draw. The barrel goes with its recoil stroke: the pose is
        /// Cannon's and the hardware CannonRig's, so the tube that was built and the bore a shot leaves from
        /// cannot disagree. The carriage under it takes the stroke's own smaller, later share since #115 — the tube
        /// slides in the cradle and the undercarriage lurches a beat behind it — and its wheels roll with everything
        /// that moves them, the advance walk and that shove both (<see cref="Cannon.WheelTravel"/>). One method for
        /// the session's frame and the front end's over a kept session (#650), so the gun in the menu is the gun in
        /// play and not a second drawing of it.
        /// </summary>
        private void DrawGun(in Matrix barrelWorld, in Matrix carriageWorld)
        {
            Game.CannonRig.Draw(Camera, barrelWorld, Game.SceneEffectParams);

            //The next round's colour, stated by the collar around the muzzle (#425). Opaque geometry drawn with
            //the barrel it rings, not with the additive marks after it: it is part of the gun, so the cluster and
            //the carriage occlude it exactly as they occlude the tube, and nothing about what the player sees
            //depends on which way the gun happens to be turned.
            DrawMuzzleCollar(barrelWorld);
            Game.CannonRig.DrawCarriage(Camera, carriageWorld, _cannon.WheelTravel, _cannon.SlideTravel, Game.SceneEffectParams);

            //The laser emitters' metal inside the funnel (#874), with the gun in both frames: the front end's over a kept
            //session shows them standing there too, and a pod that appeared only in play would pop in with the level
            _emitters?.DrawBody(Camera, Game.SceneEffectParams, Game.Island, Game.Scene);

            //On the game's birthday the gun wears a hat (#230), on the barrel's own pose so it recoils, walks and
            //nods off with it. Null on every other day.
            Game.PartyHat?.Draw(Camera, barrelWorld, Game.SceneEffectParams, _preciseAim.Blend);
        }

        #region The gun as the host sees it (#650)

        //What the host asks of a session that stands: BuildLevel registers this screen as the host's IStandingGun and
        //TearDown takes it away, so the shadow pass and the front end's frame share the one answer to "is there a gun".
        //The front end reaches these while this screen is OFF the stack (the pause page's Main Menu keeps the session
        //for Continue, #607), which is why each reads the gun's pose afresh rather than off anything Draw left.

        void IStandingGun.CastShadow(Matrix shadowViewProjection) =>
            Game.CannonRig.DrawShadow(shadowViewProjection, _cannon.BarrelWorld(), _cannon.CarriageWorld(),
                _cannon.WheelTravel, _cannon.SlideTravel);

        void IStandingGun.CollectBalls(in BallDrawFrame frame)
        {
            //Nothing moves under the front end and it runs no velocity pass, so the last frame's motion record is
            //not this frame's: RoundShutterWorld would otherwise carry a stale barrel-back matrix into these rounds.
            _motionThisFrame = false;

            //A wildcard in the bore is crossing between the session's two colours, and the set is the whole
            //program's — the same statement the session makes before it collects its own frame
            Game.Balls.SetWildcardCrossing(_wildcard.From, _wildcard.To, _wildcard.Progress, _wildcard.Returning);

            CollectMagazineBalls(frame);
        }

        void IStandingGun.Draw() => DrawGun(_cannon.BarrelWorld(), _cannon.CarriageWorld());

        Vector3 IStandingGun.Position => _cannon.Position;

        void IStandingGun.DrawGlass()
        {
            //The emitters' lenses under the front end as well (#874), as the metal they are set in is. Without the net's blue
            //(#1355): it answers a ball falling through the net, and the front end draws neither, nor steps the session that
            //would let the blue go, so it stood frozen in the glass (review pass 25, #400)
            _emitters?.DrawLens(GraphicsDevice, Camera, Game.SceneEffectParams, LensLight());

            Game.CannonRig.DrawGlass(Camera, _cannon.BarrelWorld(), Game.SceneEffectParams);
        }

        #endregion

        /// <summary>
        /// The session's display-space overlay: the HUD and the crosshair, into the host's batch — onto the
        /// back buffer after the resolve on a sharp frame, into the pipeline's overlay layer under a page's
        /// blur (#438). One method for both, so the two cannot drift apart in what they draw; where it lands
        /// is the caller's business, and what is bound when it is called.
        /// </summary>
        /// <param name="parts">Which readouts: all of them in play; the field alone over a lost level's ending (#639); the
        /// playing readouts and the account in two calls through a won level's cleared beat (#862) — see
        /// <see cref="PlayHud.Draw"/> and the gate in <see cref="Draw"/>. The crosshair goes with the playing ones.</param>
        private void DrawOverlay(HudParts parts = HudParts.All)
        {
            //A capture that asked for the awards alone (capturehudawards, #1178): whatever part of the HUD the frame would draw,
            //the awards are what it draws, and the crosshair of a lean below, which is the aim and not a readout
            bool awardsOnly = Game.CaptureHudAwardsOnly;
            if (awardsOnly) parts = HudParts.Awards;

            PlayHud.ClusterProfile profile = BuildClusterProfile(out int ballCount);

            //Through LoadedColour, so a wildcard's disc cycles with the ball it stands for (#330). The strip
            //is the only place the queue can be read while the eye is on the cluster, so it is exactly where
            //the two must not disagree — a disc showing the dealt colour under a wildcard would be a wrong
            //answer in the one readout built to be trusted at a glance (#236).
            for (int i = 0; i < _magazineQueue.Length; i++)
            {
                MagazineSlot slot = _magazine.Slot(i);
                _magazineQueue[i] = LoadedColour(i);
                _magazineKinds[i] = slot.Kind;

                //A plain round mid-dissolve (a re-colour's) fades its disc too (#705); everything else is settled
                bool fading = slot.Kind == BallKind.Normal && slot.Transmute > 0f;
                _magazineFrom[i] = fading ? slot.FadingFrom : _magazineQueue[i];
                _magazineFade[i] = fading ? slot.TransmuteProgress : 1f;
            }

            _hud.Draw(_run.Score, Camera, in profile,
                new ReadOnlySpan<PlayHud.BallMarker>(_profileBalls, 0, ballCount),
                _magazineQueue, _tutorial, parts, _dozing.Letters,
                prismCharges: _run.PrismOffered ? _run.PowerupCharges[(int)PowerupKind.Prism] : -1,
                cutCharges: _run.CutOffered ? _run.PowerupCharges[(int)PowerupKind.Cut] : -1,
                roundBlocked: !PlainRoundLoaded, kinds: _magazineKinds, queueFrom: _magazineFrom,
                queueFade: _magazineFade, armed: ArmedTool);

            if ((parts & HudParts.Play) == 0 && !awardsOnly) return;

            //The crosshair, into the host's overlay batch (the one the HUD above just used): shown only while
            //precise aim is leaning in, that being the only pose whose lens looks along the shot, and faded up
            //with the lean rather than snapped on. The gate below a hundredth is the component's own.
            //Reddened only when the refusal is CERTAIN — the aim reaches a ball and neither ring around it has a
            //free cell. Aiming at open sky leaves it neutral, because a miss the player can already see does not
            //need a warning, and a warning that cries wolf is one nobody reads. Note the opacity is the ADS blend,
            //so this mark exists only while the lens looks along the bore; the overview's signal is the ghost.
            //
            //And not once the level is over — the same gate the HUD above is behind (the caller's overlayUp), and
            //for a reason of its own besides: the blend this fades on is frozen under the result page, because
            //UpdateUnderResult runs the world and not the game (#241) and nothing there steps the lean out, so a
            //loss taken mid-hold left the reticle parked at full opacity over the numbers for as long as the page
            //stood (#259). A cut rather than a fade, like the aim blur's at the same moment — the page owns the
            //frame from there on, and a lens nobody is aiming is not a thing to keep. A PAUSE taken mid-hold
            //freezes the blend the same way, and there the reticle stays — softened with the rest of the overlay
            //under the page's blur (#438), which is what a lens the player let go of should look like.
            //
            //And it blinks red while the player pushes the aim into the elevation clamp (#431), which the beam
            //says in the overview the same way — see AimStrain.
            _crosshair.Draw(Game.OverlayBatch, _preciseAim.Blend,
                _previewReachesCluster && !_previewHasCell && !CutterLoaded ? PREVIEW_REFUSED : null,
                AimStrain, WallClock);

            //And the touch controls over everything, while the hand is on the screen (#1051)
            if (!awardsOnly) DrawTouchControls();
        }

    }
}
