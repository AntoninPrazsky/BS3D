using BS3D.Audio;
using BepuPhysics;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.BS3D.Scoring;
using Prazsky.BS3D;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;


namespace BS3D.Screens
{
    /// <summary>
    /// <b>A session's lifetime</b> — what "Play" and a level's end actually are. Building one installs the
    /// level, derives everything the field's size and depth decide, and stands up the cluster; tearing one
    /// down returns the simulation to nothing. <see cref="IsBuilt"/> is the question the main menu asks.
    /// </summary>
    /// <remarks>
    /// The one instance is held for the life of the game, so build and tear-down have to be exactly inverse —
    /// a session left half-standing is a level that plays wrong rather than one that crashes, which is worse.
    /// Split out of <c>GameplayScreen.cs</c> in #72.
    /// </remarks>
    internal sealed partial class GameplayScreen
    {
        #region Building and tearing down a session

        /// <summary>
        /// Tears down whatever session is standing and builds the level at <paramref name="index"/> in its
        /// place — the path a first "Play", a "New Game", a retry and an advance all take.
        /// </summary>
        /// <param name="retry">A Retry or a Restart of the level just played (#715): the tutorial then remembers the cards
        /// this attempt's run already went through, where any other start shows the level's own cards again.</param>
        internal void BuildLevel(int index, bool retry = false)
        {
            if (IsBuilt) TearDown();

            //Whatever the last level's victory left in the air goes with it. The display lives on the host and
            //would otherwise still be bursting over the opening seconds of the next level — which reads as the
            //game celebrating a level the player has not played yet.
            Game.Celebration?.Stop();
            Game.Confetti?.Stop();
            Game.Trophy?.Hide();

            //The previous result's fanfare goes now, or a win's brass would still be ringing over the opening
            //of the next attempt. The theme itself comes up further down — after the install, which is what
            //picks the piece.
            Game.Music?.StopFanfare();

            //A fresh attempt (#582): the entry, its clocks, its counters, its charges and its biggest release all
            //start over by construction rather than by a list of assignments spread over this method, TearDown
            //and InstallLevel — see LevelRun. First, because InstallLevel fills in what the file decides.
            _run = new LevelRun(index);

            //An Extras level (#1387) is marked before anything reads the run too: the start below is the first thing that
            //would otherwise leave the machine
            _run.OffTheBoards = Game.IsExtraLevel(index);

            //Testing only (pressure=, #1389): the file levelfile= names is played under a budget and a glass's step of its own.
            //Marked here too, for the start below, which such a run hands to nothing online either
            _run.OtherPressure = _test.Pressure != null && !_benchmarkNext;

            //Testing only (wind=, #1427): the cluster sways where every player's hangs still, so this run's start, its ending and
            //its leaving are handed to nothing online either. The benchmark's play has no wind, whatever the word says
            _run.TestingWind = _test.WindScale > 0f && !_benchmarkNext;

            //The benchmark's play (#1018) is marked before anything reads the run, and asks its chapter's whole intro
            _run.Benchmark = _benchmarkNext;
            if (_run.Benchmark) _welcomeTourRequested = true;
            _demo.Stop();

            //The map first: the ceiling's height and footprint come off the field, and the ceiling body has
            //to exist before the cluster, whose top level is constrained to it.
            InstallLevel(index);

            //A counted attempt starts (#709), now that the install has said which board it is on (null for the built-in
            //fallback, which is counted nowhere). The one before it was closed by the TearDown above.
            //Not the benchmark's (#1018), which nobody plays
            //An Extras level's start (#1387), and one opened short, under a pressure of its own or in wind='s wind, is counted in the file here
            //and handed to nothing online
            if (!_run.Benchmark) Game.Stats?.Started(_run.Identity, online: !_run.KeptOffline);

            //And the save remembers the level as started (#1371): the front end's preview map draws only from levels the player
            //has seen. Not the benchmark's play, and not a run pinned to a file outside the set (levelfile=), whose entry is
            //not the file it plays
            if (!_run.Benchmark && _test.StartupLevelFile == null) Game.RecordLevelStarted(index);

            //And the theme comes up — from the top, since TearDown above has already faded the last one out — but only
            //now, because InstallLevel is where SetTheme says which recording this level plays. Started before it,
            //Play would build the chain from the OUTGOING level's choice: within a chapter the family is the same, so
            //SetTheme would leave that chain alone and this level would play the last one's recording; across chapters
            //it would fade it out again, a fragment of the old music at the start of the level.
            Game.Music?.Play();

            BuildPhysicsWorld();
            BuildCluster();

            //FitCeilingToMap made a new renderer, which starts without the sky palette
            Game.ApplySkyLighting();

            //The gun stands from now until TearDown takes it away again: it casts (#470) and it is drawn over the
            //front end while this session is kept for Continue (#650), both off this one registration. Installed
            //here and not in the constructor, because this screen outlives every session — the gun would cast over
            //the front end before the first Play, and stand nowhere after the first Retry, Next Level or Main Menu.
            Game.StandingGun = this;

            IsBuilt = true;

            //The level's flow starts over (#582): its beat, its ending and its milestones go with the phase's
            //entry work - see EnterPhase. From wherever the last level stood, a Retry out of a pause mid-beat
            //included.
            EnterPhase(LevelPhase.Playing);

            //The HUD carries state of its own across nothing: a new level starts at zero without counting down
            //to it, and a popup from the level just finished must not fly into the score of the one just built.
            //Seeded from the fresh scorer, so a new budget is not read as a ball just spent.
            _hud.Reset(_run.Score);

            //And what this level may teach (#189): the ladder nothing past the second chapter (#666), the kinds' and the
            //tools' cards wherever they are first met (#735, #705), nothing already taught, and the glass lesson only with
            //this level's own cadence to name
            bool tutorialLevel = Tutorial.TryPlace(Game.LevelSet, index, out int chapter, out int levelInChapter,
                out int chapterLength);
            ReadKindsOnMap();

            //The level starts from the hand the menus last saw (#799): the press that brought the player here - Play, a
            //pick, Continue, Retry, Next Level - is the latest input there is, so a pad player who pressed A is shown the
            //pad's buttons before their first push of a stick, as every page before showed them. The "pad" argument's pin
            //outranks it (Tutorial.PinDevice). And the rumble starts from the same hand (#817), so the motors and the glyphs
            //agree before the level's first input too. Here and not in the constructor (#852): this screen is built once,
            //before the mixer exists, so a line there was dead - the second level's cards kept the last input's hand, and
            //"pad" never reached the motors, so a scripted run felt no shot, landing or ceiling step. No null check on the
            //mixer: a level is only ever built from Update, after LoadContent made the AudioDirector, and a silent "if"
            //is what hid this for five days.
            //On a phone the screen is the hand the menus did not name (#1051): a level started without the pad opens with the
            //touch controls drawn and the cards' touch words, not a mouse nobody has
            _tutorial.NoteDevice(Game.PromptsForPad ? Tutorial.Device.Gamepad
                : Game.PromptsForTouch || OperatingSystem.IsAndroid() ? Tutorial.Device.Touch : Tutorial.Device.KeyboardMouse);
            Game.Rumble.HandOnPad = _tutorial.OnGamepad;

            //The benchmark's play (#1018) is taught nothing: no card is queued, so none is shown and no lesson is written.
            //The precise-aim hint (#1012) is armed on every other level once the lean's own card has been taught: it reminds
            //of that card, so it never comes before it. And past the ladder's two chapters whether or not it was: the card
            //is recorded only when the button is held, so a player who let it time out every time - the one the hint is for -
            //never had it armed once the ladder stopped offering the card. The dead weight's card (#1023) on every other level
            //until it is taught, and the feed's (#1390) likewise: a blue step can only come down on a tall level
            if (_run.Benchmark) _tutorial.BeginLevel(-1, 0, 0, null, retry: retry);
            else
                _tutorial.BeginLevel(tutorialLevel ? chapter : -1, levelInChapter, chapterLength, LevelCeilingStep(index),
                    prismOffered: _run.PrismOffered, retry: retry, kindsOnMap: _kindsOnMap,
                    cutOffered: _run.CutOffered, aimHintArmed: _tutorial.HasBeenTaught(Tutorial.Lesson.LeanIn) || !tutorialLevel,
                    deadWeightArmed: true, feedArmed: true);

            //And the aim hint's run of misses and its clock start again with this level (#1012, #1332)
            _aimHint.BeginLevel();

            //The first five levels carry the "fire" chip for a player who stops (#925), on the level's own count from zero
            _fireHint.BeginLevel(tutorialLevel && !_run.Benchmark && FireHint.CarriesHint(chapter, levelInChapter));

            //And the warning at the last three shots is every level's own, once (#1292), and the line's alarm starts dark (#1357)
            _lastShots.BeginLevel();
            _lineAlarm.Reset();

            //And no floor alarm either: whatever the last level's ending left lingering over the drain is
            //not this level's danger.
            _laserGrid.Reset();

            //The net's reveal starts over (#933): a level from the net's card on opens with the emitters at rest and turns them
            //to this field's aim as the gun becomes the player's, the rest keep the aim they were fitted at
            _netReveal.Reset(Tutorial.NetIsShownAt(chapter, levelInChapter, chapterLength));
            _emitters?.SetTurn(_netReveal.Swing);
            _netRevealStage = 0;
            _lineBlinkWas = false;
            Console.WriteLine($"[net] level {index + 1}: the net is {(_netReveal.Running ? "revealed at its start" : "not revealed")}");

            //Nor a blast from the last level still burning over the new field (#389).
            _blasts.Reset();

            //Nor a cut still charging, pinching or glowing (#767)
            _cutStaging.Reset();

            //Nor a rainbow ball still charging or pinching the lens (#1273)
            _prismStaging.Reset();

            //A lean toggled on (#1051, #1054) is the last level's: every level opens in the overview. And the cards say the
            //mode Settings has from the level's first frame
            _lean.Release();
            _tutorial.LeanToggles = Game.PreciseAimToggles;

            //And a gun that dozed off over the last level wakes for this one (#230)
            _dozing.Reset();
            _cannon.Droop = 0f;
            _shotCode.Reset();
            ResetWormhole();

            //The HUD's chips measured and their pictograms' textures made inside the build's own frame, not on the first frame of
            //play (#1095), from pictures read or baked ahead while the game loaded (#1146)
            _hud.PrepareChips();

            //And the whole HUD drawn once, unseen, on the level's first frame (#1240): see GameplayScreen.Draw
            _hudWarmed = false;

            //Last, now that the field, the cannon and the game camera are all fit to this level: the one
            //thing here that reads the fit rather than only resetting state (#267).
            TryBeginChapterIntro();

            //And the cluster let go - now, unless a chapter intro has just taken the lens, in which case the release
            //waits for its last leg (see ReleaseCluster; UpdatePlaying lets it go then)
            if (!IntroHoldsCluster) ReleaseCluster();
        }

        /// <summary>
        /// Tears the session down so a new one can be built. The world is disposed outright rather than emptied
        /// ball by ball: the constraints, the bodies, the statics and the per-worker contact queues all go with
        /// it, and rebuilding is a few milliseconds. The <i>order</i> those four go in is
        /// <see cref="PhysicsWorld.Dispose"/>'s, which is where the reason for it is written down as well.
        /// </summary>
        internal void TearDown()
        {
            //A level cleared and torn down before its page came (a quit from the pause page while the drop or the volley runs): the
            //clear is recorded as its page would record it, so it is kept and sent, and the abandon below then counts nothing
            if (_phase == LevelPhase.ClearedBeat) RecordEnding();

            //An attempt torn down before its result page was left (#709): a Restart, another level started over a session
            //kept for Continue, a New Game, the game closing. After an ending nothing is open, and this counts nothing.
            AbandonAttempt();
            _demo.Stop();

            //There is no level any more, so there is no level theme, and no celebration either. BuildLevel
            //starts the music again; a return to the main menu leaves both stopped. The display outlasts the
            //result screen by design, so without this a win followed by "Main Menu" would go on bursting over
            //the front end for the best part of a minute. Faded rather than cut (#211): the endings have
            //already stopped a finished level's theme dead where the silence is the point, so what reaches
            //this with music still sounding is a SWITCH — a retry from the pause menu — and the next level
            //opens over the old pass's last second instead of over its stump.
            Game.Music?.FadeOut();
            ClearCutPreview();
            Game.Celebration?.Stop();
            Game.Confetti?.Stop();
            Game.Trophy?.Hide();

            //The gun goes with the session that owned its pose (#470, #650): no session's shadow and no session's gun in the front end's
            //frame; the island goes on casting, being the host's. A registration that outlived the session would
            //draw a gun's shadow onto the stone with no gun standing on it, or a gun nobody can Continue.
            Game.StandingGun = null;

            //The emitters stand with the session as the gun does (#874): out of the host's sky-lit walk until the next level
            Game.SessionEmitters = null;

            //The level's crates go with it (#257)
            InstallCrates(null);

            //Idempotent, which is what this needs: DisposeResources runs it again on the way out of the program
            _world?.Dispose();

            _world = null;
            _scenery = null;
            _litter = null;
            _eventHandler = null;
            _ceiling = null;
            _releasePending = false;
            _map = null;
            _physicsBalls = null;

            //Cleared, never reassigned: the contact handler holds these very instances
            _shotBalls.Clear();
            _fallingBalls.Clear();
            _smears.Clear();
            _lineSparks.Clear();
            ForgetNetCrossings();

            _physicsAccumulator = 0f;

            //Live poses until the first step of the new session has given the interpolation two ends (#293)
            _renderAlpha = 1f;
            _magazine.Settle();
            _preciseAim.Reset();

            //A cinematic caught mid-shot by a level ending under it would otherwise hold the camera and the
            //controls into the next level, and its subject handles belong to a simulation that is now gone
            _cinematic.Reset();
            _lineLoss.Reset();
            _spareVolley.Reset();
            _barrelGlance.Reset();
            _volleyPending = _volleyCounting = false;
            _cinematicSubject.Clear();

            //And a chapter intro caught mid-tour by the same — quitting to the main menu during one, say —
            //for the identical reason: it must not hold the camera and the controls into whatever comes next.
            _chapterIntro.Reset();

            //And the emitters a reveal left half turned stand at their aim again for the front end, whose lenses are drawn from the
            //session kept for Continue (#933); no light of it goes on
            _netReveal.Reset(false);
            _emitters?.SetTurn(1f);

            //And a tutorial card caught up, which belongs to the level that is going (#189)
            _tutorial.Reset();
            _fireHint.BeginLevel(false);
            _lastShots.BeginLevel();
            _lineAlarm.Reset();

            //The magazine is not refilled here: its colours belong to a level, and InstallLevel loads the
            //next one's before the queue means anything again

            //The gun goes back to its resting orbit angle and aim, so a new game starts pointed where the
            //first one did rather than wherever the last shot left the barrel
            _cannon.Restart();

            IsBuilt = false;
        }

        /// <summary>
        /// Counts the attempt open now as left mid-level (#709), with the shots and seconds it had: what
        /// <see cref="TearDown"/> does first, and what the host does on its way out before the online client stops, so the
        /// change still reaches its outbox. Counts nothing when no attempt is open. A run that used the dev build's debug row
        /// (#876), <c>shotsleft=</c> or <c>pressure=</c> is counted in <c>Stats.json</c> but not handed to the online play counts, as its
        /// ending is not.
        /// </summary>
        internal void AbandonAttempt()
        {
            //The benchmark's play (#1018) is no attempt of the player's
            if (_run is { Benchmark: true }) return;
            Game.Stats?.Abandoned(_run.Score.ShotsFired, _run.Seconds, online: !_run.KeptOffline);
        }

        /// <summary>The session's own graphics resources, on the way out of the program.</summary>
        internal void DisposeResources()
        {
            TearDown();

            //The smears' and the beam's billboard quads and the crosshair's one texel — not the trail effect,
            //which the content manager owns and which those two share
            _smears.Dispose();
            _lineSparks.Dispose();
            _aimBeam.Dispose();
            _crosshair.Dispose();
            _laserGrid.Dispose();
            _emitters?.Dispose();
            _blasts.Dispose();
            _wormhole.Dispose();
        }

        /// <summary>
        /// Installs the map for one entry of the level set, and everything the field's size and depth decide:
        /// where the lattice meets the world, how high the glass hangs, how big it is, and which colours the
        /// magazine may load. Nothing here touches the simulation — it runs before
        /// <see cref="BuildPhysicsWorld"/>, which needs the ceiling's height and footprint to place its body.
        /// <para>
        /// The file is parsed <b>before</b> anything is installed, so a broken level leaves the previous state
        /// alone and simply falls back to the built-in one, exactly as the Testbed's loader does.
        /// </para>
        /// </summary>
        private void InstallLevel(int index)
        {
            LevelSet levelSet = Game.LevelSet;
            BallsMap map = null;

            //Which piece this level plays (#120). Set before anything else is installed and left alone if the
            //file names none, so the set's own rotation decides — and set even when the load fails below, since
            //the fallback map is still level `index` and should sound like it.
            string namedTheme = null;

            //The crates this level stands in its play space (#257), placed below once the field is fitted
            Prazsky.BS3D.Levels.CrateSpec[] crateSpecs = null;

            //What this level's balls are made of (#258). Beach unless the file says otherwise — including when
            //the load fails below, so the fallback map is drawn in something rather than in whatever the front
            //end's last preview happened to leave standing on the shared render set.
            BallStyle ballStyle = BallStyle.Beach;

            if (levelSet != null && index >= 0 && index < levelSet.Count)
            {
                //The set's own file, unless this run was pinned to one outside it (#332) — see
                //SessionTestOptions.StartupLevelFile for why that door exists at all. It replaces the path for every
                //entry, so the run stays on the file it was given however the session moves through the set.
                string path = _test.StartupLevelFile ?? levelSet.ResolvePath(index);

                try
                {
                    //Both a full level file (marked "bs3d-level", carrying a scene and a sky as well) and a
                    //plain map file are .json, so the loader probes exactly as the Testbed's does. A level's
                    //scene is honoured; the player's own pick from the menu stands when the level has none.
                    if (Level.IsLevelFile(path))
                    {
                        Level level = Level.Load(path);
                        map = new BallsMap(level.Map);

                        if (level.Scene is SceneKind sceneKind) Game.SetScene(sceneKind);
                        Game.SetSkyDome(Math.Clamp(level.SkyDome, (byte)1, BS3DGame.SKY_DOME_COUNT));

                        //After SetScene, which has already stated the scene's own weather: the scene says
                        //what the place is usually like and this says what it is like today (#221). A level
                        //naming none — which is every level shipped before the field existed — leaves the
                        //scene's, because TryParse answers null and the scene's config is the fallback.
                        Game.ApplySceneWeather(level.Weather);

                        namedTheme = level.Music;
                        ballStyle = level.Balls ?? BallStyle.Beach;
                        crateSpecs = level.Crates;

                        //Level.Load has refused a spring that is no spring, so whatever arrives here is one
                        if (level.Softness is SoftnessSpec softness)
                            _run.LatticeSpring = new BepuPhysics.Constraints.SpringSettings(softness.Frequency, softness.Damping);
                    }
                    else map = new BallsMap(path);

                    //From the bytes of the file actually played, so a run pinned to another file (#332) hashes as
                    //the different level it is and would land on no shipped board
                    _run.Identity = LevelIdentity.Of(levelSet.Levels[index], Prazsky.Core.Tools.ShippedFiles.ReadAllBytes(path));

                    Console.WriteLine($"[levels] Loaded {index + 1}/{levelSet.Count} '{levelSet.DisplayName(index)}' "
                        + $"({levelSet.DescribeRules(index)}) from '{path}', "
                        + (_run.OffTheBoards ? $"an Extras level on no board (its file's key {_run.Identity})" : $"board {_run.Identity}"));
                }
                catch (Exception e)
                {
                    Console.WriteLine($"[levels] Failed to load '{path}': {e.Message}");
                    map = null;
                }
            }

            //The recording within the family is the level's place in its chapter (#1200), not how many levels were started
            Game.Music?.SetTheme(namedTheme, index,
                levelSet != null && index >= 0 && index < levelSet.Count ? levelSet.PlaceInChapter(index) : -1);

            //The render set is the whole program's, and the front end hangs its own preview through it — so
            //this is stated on the way in rather than assumed, and stated again every frame this screen draws
            //(see Draw). Setting it to what it already is costs a comparison.
            _run.BallStyle = _test.BallStyleOverride ?? ballStyle;
            Game.Balls.Style = _run.BallStyle;

            //And what it sounds like, which is the same question (#314): a glass bubble, a ball of wool and a
            //cooling lump of lava landed with one identical clack per colour until this line. Stated here rather
            //than at the landing because the thirteen buffers for a material are baked on first use, and the
            //frame that answers a shot is the one frame in the game that must not stall for it.
            Game.Audio?.PrepareLanded(_run.BallStyle);

            _map = map ?? BuildFallbackMap();
            _map.Center();

            //The star rating's yardstick, taken while the level is still whole — clearing it is emptying the
            //map, so this is the last moment the count exists to be read
            _run.InitialBallCount = _map.GetBallsCount();

            FitFieldToMap();
            FitCeilingToMap();
            InstallCrates(crateSpecs);

            //The gun and the lens both move with the field's size, and each is placed off the other
            FitCannonAndGameCameraToLevel();

            RecountBallTypes();

            //The level's palette, taken before any shot can change the census: what the magazine deals from once the
            //field is empty, which every clear reaches and the spare volley fires (#1351)
            _ballsOfType.CopyTo(_startingBallsOfType, 0);

            //How often this level hands out a wildcard — BEFORE the refill below, which deals a full queue through
            //NextLoadedKind and so is already asking (#330). The count it is measured against is the new run's,
            //at zero by construction (#582).
            _run.WildcardEvery = LevelWildcardEvery(index);

            //This level's power-up charges (#392) — granted fresh here, exactly as the wildcard cadence
            //above is, so a retry is granted what the level grants and not what a previous attempt spent.
            GrantPowerupCharges(index);

            //This level's generator, from the seed= argument or a fresh roll, BEFORE the refill below deals from
            //it (#582) - so what a level deals is a function of its printed seed and the shots played into it
            SeedSession();

            //A whole fresh queue for the new level: its colours belong to a level, and the level the standing
            //queue was drawn from is gone. Refill deals every slot whole (#582), which is what
            //clears any half-finished dissolve the last session left in one.
            _magazine.Refill();

            //A fresh scorer per level, holding that entry's rules. Built even when the level fell back to the
            //built-in map, which then has no rules at all and so an unlimited budget, a still ceiling and no par —
            //the same thing an entry that authors no "shots", "ceilingStep" or "par" means.
            _run.Score = new ScoreKeeper(LevelShotBudget(index), LevelCeilingStep(index), _run.InitialBallCount, LevelPar(index));
            if (_run.OtherPressure)
                Console.WriteLine($"[session] {LevelShotBudget(index)} shots and "
                    + (LevelCeilingStep(index) is int step ? $"the glass every {step}" : "the glass at rest") + ", pressure='s and not the entry's");

            //Testing only (shotsleft=, #1292): the level opened near the end of its budget
            if (_test.ShotsLeft is int shotsLeft && !_run.Benchmark)
                while (_run.Score.ShotsRemaining > shotsLeft)
                {
                    _run.Score.Shot();
                    _run.OpenedShort = true;
                }
        }

        /// <summary>
        /// Rebuilds the session's generator for the level being installed (#582): from <c>seed=</c> when the run
        /// pinned one, or from a fresh roll — which is what a player gets, every level different — and prints the
        /// seed either way, so the log of any run names the one that replays its deal.
        /// <para>
        /// <b>What a seed pins and what it does not.</b> It pins every draw this screen makes: the colours the
        /// magazine is dealt and re-coloured to, and the drop cinematic's and the chapter intro's rolls. Given the
        /// same shots landing in the same cells, a level deals the same queue. It does <i>not</i> pin where a shot
        /// lands: the aim is the player's, and the simulation is stepped against the frame's real time, so two runs
        /// whose landings differ go on to deal from different censuses. The scene's own arrangement is
        /// <c>sceneseed=</c>'s, and the host's other effects (the fireworks, the sparks) keep generators of their
        /// own.
        /// </para>
        /// </summary>
        private void SeedSession()
        {
            //The benchmark's play (#1018) is dealt off its own seed, so two runs of one machine play it the same way
            _seed = _run.Benchmark ? BENCHMARK_SEED : _test.Seed ?? Random.Shared.Next();
            _random = new Random(_seed);

            Console.WriteLine($"[session] seed {_seed}" + (_run.Benchmark ? " (the benchmark's)" : _test.Seed.HasValue ? " (pinned)" : " (rolled; replay it with seed=)"));
            if (ShotSpeed != SHOOT_SPEED)
                Console.WriteLine(FormattableString.Invariant($"[session] shots leave at {ShotSpeed:0.#} units/s (shotspeed=; the shipped speed is {SHOOT_SPEED:0})"));
            if (!_run.Benchmark && _test.ShotPush is float push && push != 1f)
                Console.WriteLine(FormattableString.Invariant($"[session] a shot pushes what it hits at {push:0.##} times the shipped push (shotpush=)"));
            if (!_run.Benchmark && _test.PushFeel is int number && ShotPush.Feel.ByNumber(number) != ShotPush.Feel.Default)
            {
                ShotPush.Feel feel = ShotPush.Feel.ByNumber(number);
                Console.WriteLine(FormattableString.Invariant(
                    $"[session] a hit reads {feel.Name} (pushfeel={number}): {feel.Share:0.##} of the momentum, a kick of {feel.MaxKick:0.#}, {feel.SettleHold:0.#} s free, settled at {feel.SettleRate:0.#}/s"));
            }
        }

        /// <summary>
        /// The procedural pyramid the game shipped with, used only when no level file could be read: a
        /// <see cref="BallsMap"/> carved to a stepped square pyramid, apex down, hanging at the top of a
        /// taller field so the empty levels underneath are room for shot balls to attach into — the same
        /// arrangement a map file carries.
        /// </summary>
        private static BallsMap BuildFallbackMap()
        {
            BallsMap map = new(FALLBACK_X, FALLBACK_Z, FALLBACK_FIELD_LEVELS);

            //Its own generator off a fixed seed, so the pile is reproducible whatever the session's own
            //generator has drawn by the time this runs
            Random layout = new(FALLBACK_SEED);

            //The pyramid is built about the centre of the field's topmost level, because that is the level
            //BallsMap.Center() puts on the origin. Odd levels are shifted by +0.5 in X and Z, so which
            //centre that is depends on its parity.
            float topShift = LevelShift(FALLBACK_FIELD_LEVELS - 1);
            float axisX = (FALLBACK_X - 1) * Constants.HALF + topShift;
            float axisZ = (FALLBACK_Z - 1) * Constants.HALF + topShift;

            for (byte level = 0; level < FALLBACK_LEVELS; level++)
            {
                byte fieldLevel = (byte)(level + FALLBACK_EXTRA_LEVELS);

                //Half the pyramid's width here: nothing but the apex cell at the bottom, growing half a unit
                //per level up to the full base at the top. Both this and the cell positions are whole
                //multiples of a half, hence exact in binary — which is why the test below needs no tolerance.
                float half = level * Constants.HALF;
                float shift = LevelShift(fieldLevel);

                for (byte x = 0; x < FALLBACK_X; x++)
                    for (byte z = 0; z < FALLBACK_Z; z++)
                    {
                        //Measured against where the cell actually sits, not its raw index, so a level's
                        //own half-unit offset cannot throw the flank out of line
                        if (MathF.Abs(x + shift - axisX) > half) continue;
                        if (MathF.Abs(z + shift - axisZ) > half) continue;

                        map.PutBallAt(x, z, fieldLevel, layout.Next(DEFAULT_BALL_TYPES.Length) switch
                        {
                            0 => DEFAULT_BALL_TYPES[0],
                            1 => DEFAULT_BALL_TYPES[1],
                            2 => DEFAULT_BALL_TYPES[2],
                            _ => DEFAULT_BALL_TYPES[3],
                        });
                    }
            }

            return map;
        }

        /// <summary>
        /// The half-unit offset a level's cells carry in X and Z: odd levels of the lattice are shifted, which
        /// is what nests each layer into the pockets of the one below. Mirrors
        /// <see cref="BallsMap.GetRealPosition"/>, which is where the shift actually happens.
        /// </summary>
        private static float LevelShift(byte level) => (level % 2) > 0 ? Constants.HALF : 0f;

        //There is no MapToWorld/WorldToMap pair here. The lattice-to-world offset used to be applied wherever
        //a grid position was drawn; now the bodies ARE the drawn positions, so the offset is applied exactly
        //twice — once to place them (BuildBallsStructure's worldOffset) and once inside
        //BallContactEventHandler, which takes a world contact down into the grid frame to ask the map about it.
        //Keeping a general-purpose converter around invited a third, uncounted crossing.

        /// <summary>
        /// The lattice-to-world offset a field is hung by — the pure arithmetic of <see cref="FitFieldToMap"/>,
        /// standing on its own so the menu's backdrop can hang a preview map exactly where that map will hang
        /// when it is played, and <see cref="ClusterHang.FitWorldOffset"/>'s since #301/#302 so the level
        /// generator's sag gate hangs it there too. See <see cref="_clusterWorldOffset"/> for why the offset
        /// has an X and a Z as well as a Y. The Y the top level ends up at (death-line raise included) comes
        /// back too: the glass starts above it, session, menu and gate alike.
        /// </summary>
        internal static Vector3 FitClusterWorldOffset(BallsMap map, out float fieldTopY) =>
            ClusterHang.FitWorldOffset(map, out fieldTopY);

        /// <summary>
        /// Stands this level's crates (#257) — the physics' boxes and their drawing — or takes the last level's away with
        /// null. Each crate's centre is measured from the field's floor on its axis (<see cref="Prazsky.BS3D.Levels.CrateSpec"/>),
        /// so it needs the field fitted first.
        /// </summary>
        private void InstallCrates(Prazsky.BS3D.Levels.CrateSpec[] specs)
        {
            _crates.Clear();
            Game.SessionCrates = null;
            _crateField?.Dispose();
            _crateField = null;

            if (specs == null || specs.Length == 0) return;

            //Through the one installation LevelGen's probes stand them through, so a gate judges the crates the player meets
            if (_crates.AddSpecs(specs, _clusterWorldOffset.Y) == 0) return;

            _crateField = new BS3D.Effects.CrateField(GraphicsDevice, Game.InstancingEffect, _crates);
            Game.SessionCrates = _crateField;
            Console.WriteLine($"[crates] {_crates.Count} in this level");
        }

        /// <summary>
        /// Derives everything the loaded field's size and depth decide, hanging the field by
        /// <see cref="FitClusterWorldOffset"/>.
        /// </summary>
        private void FitFieldToMap()
        {
            _clusterWorldOffset = FitClusterWorldOffset(_map, out float fieldTopY);

            //Still needed by what follows: the centred-levels pick reads the field's own depth.
            byte topLevel = (byte)(_map.GetStaticBallsArraySize().Level - 1);

            //The ceiling's descent starts over, in one call (#582): the glass at rest above this field's top, no
            //step queued or glowing from the last level, and the tall-level feed measured from where this map
            //hangs its underside — see CeilingDescent.Reset.
            _ceilingDescent.Reset(CeilingPlate.CentreYAbove(fieldTopY), _map.GetLowestOccupiedLevel());
            _feedPour.Reset();

            //Where precise aim converges its crosshair: the middle of the play space in world Y. On a field
            //taller than the camera frames that is the middle of the FRAMED window and not of the field —
            //the lens converging halfway up a forty-level column would be aiming at balls the player cannot
            //see, let alone reach.
            int centredLevels = Math.Min((int)topLevel, FRAMED_LEVELS - 1);
            _clusterCentreY = centredLevels * Constants.HALF / Constants.SQRT_TWO + _clusterWorldOffset.Y;

            //The floor alarm's net, rebuilt at this field's footprint — asked of CeilingPlate.FootprintFor, so
            //it is the very margin the glass over the field covers the balls with rather than a second +1
            //written out here. It hovers where a ball's SURFACE would touch at the moment of loss: the death
            //line is compared against ball centres, which sit a radius higher.
            _laserGrid.Fit(
                CeilingPlate.FootprintFor(_map.StageSizeX) * Constants.HALF,
                CeilingPlate.FootprintFor(_map.StageSizeZ) * Constants.HALF,
                CEILING_DEATH_Y - Constants.HALF);

            //The four emitters the net is projected from (#874), inside the funnel at its corners' bearings and aimed at its
            //corners. Nothing of the gun's reaches in there (LaserEmitterRing), so the walk and the orbit are left alone
            _emitters ??= new BS3D.Effects.LaserEmitters(GraphicsDevice, Game.InstancingEffect, CeilingDescent.CEILING_FLASH_COLOR);
            _emitters.Fit(_laserGrid.CornerX, _laserGrid.CornerZ, _laserGrid.PlaneY);
            Game.SessionEmitters = _emitters;

            //And the front end's own camera framed for THIS field (#254). It is not up while a level is
            //played — but the result screen flies the lens out onto it the moment the level ends, and a
            //framing left at whatever the menu last rolled would frame that ending for another map entirely:
            //the set runs from a four-level pancake to a column hung eleven units higher. Framed off where the
            //ceiling socket SETTLES the top level rather than off the lattice height, since that is where the
            //bodies the player is looking at actually hang.
            Game.Backdrop?.FrameOrbitFor(_map, BallsConstraintsBuilder.CeilingRestY(_ceilingDescent.Y));

            //One line per level load, in the manner of [camera]: where the field ended up against the death
            //line, and how much air the layout's lowest ball starts with — the figure an author sizing a
            //deep map actually wants, and the record of whether the raise above fired.
            float lowestBallY = _map.GetLowestOccupiedLevel() / Constants.SQRT_TWO + _clusterWorldOffset.Y;
            Console.WriteLine($"[field] {_map.StageSizeX}x{_map.StageSizeZ}x{_map.Levels}: top Y {fieldTopY:F2}"
                + (fieldTopY > FIELD_TOP_Y ? " (raised off the line)" : "") + $", floor Y {_clusterWorldOffset.Y:F2}"
                + $", lowest ball Y {lowestBallY:F2} ({lowestBallY - CEILING_DEATH_Y:F2} above the line)");
        }

        /// <summary>
        /// Rebuilds the drawn glass plate at the loaded field's footprint. The mesh and renderer are the
        /// host's — the glass is lit with the rest of the scene — so the host recreates them, and
        /// <see cref="BS3DGame.ApplySkyLighting"/> has to run after this, exactly as it does after the
        /// Testbed's <c>FitCeilingToMap</c>.
        /// </summary>
        private void FitCeilingToMap() => Game.RebuildCeilingRenderer(_map.StageSizeX, _map.StageSizeZ);

        /// <summary>
        /// Mirrors the loaded lattice into Bepu bodies, which is what the frame actually draws, and wires up
        /// the contact handler that catches a shot landing on it.
        /// </summary>
        private void BuildCluster()
        {
            //The lattice mirrored into bodies, one per occupied cell, constrained to its neighbours and — on
            //the top level — to the ceiling. The offset is what creates them where the cluster is drawn: a
            //BallsMap reckons in its own grid frame, whose level 0 sits at y = 0 however deep the field is,
            //and this game hangs that frame where FitFieldToMap decided (and, for an odd field, half a cell
            //across — see _clusterWorldOffset). The bodies have to be in world coordinates because everything
            //else the simulation
            //touches is — the floor, the ceiling, the muzzle a shot leaves from, the kill plane. It is
            //applied to the body positions and to nothing else: the constraint anchors are differences of two
            //grid positions, so the offset cancels out of them.
            _physicsBalls = BallsConstraintsBuilder.BuildBallsStructure(
                _map.GetStaticBallsArray(), _world.Simulation, _ceiling.BodyReference,
                _clusterWorldOffset.ToNumerics());

            //Hung stiff and still, at the builder's own springs: the release - the swing from the glass and a soft
            //level's own spring - is ReleaseCluster's, and it waits for the lens to come to the map when a chapter intro
            //has it (#690, #1283)
            _releasePending = true;

            //Under a testing wind (wind=, #95) the cluster never falls asleep - a sleeping island is not integrated, so the wind
            //would stop at the first lull. Decided here, once, with the wind BuildPhysicsWorld took: none in any player's
            //session (#1427), whose cluster settles and sleeps. See PhysicsWorld.KeepClusterAwake for what staying awake costs.
            if (_wind.Strength > 0f) _world.KeepClusterAwake(_physicsBalls);

            //The profile's backing array: one slot per cell, so the worst case (every cell occupied) is covered
            //without a resize. Grown only if the field grew, so a level of the same size reuses the same array.
            //
            //Plus headroom for the balls in the AIR, which are not in the field's cells: a released group has
            //left the cluster array by the time it is falling, so it is only the shots that can push past the
            //cell count, and the kill plane culls those a beat after they miss. The headroom is far past what
            //the fire rate can hold in flight at once, and BuildClusterProfile guards the write regardless —
            //this is what keeps the guard from ever firing, not what makes overrunning safe.
            int cellCount = _map.StageSizeX * _map.StageSizeZ * _map.Levels + PROFILE_FLIGHT_HEADROOM;
            if (_profileBalls == null || _profileBalls.Length < cellCount) _profileBalls = new PlayHud.BallMarker[cellCount];

            //What happens on a hit lives in the handler: the snap into the lattice, the constraints, and the
            //match rule. It gets the very list instances the frame draws from, and the same offset, so it can
            //take a world contact down into the grid frame to ask the map about it and bring the answer back up.
            _eventHandler = new BallContactEventHandler(_world.Simulation, _world.Events, _ceiling, _map,
                _physicsBalls, _shotBalls, _fallingBalls, _clusterWorldOffset)
            {
                //The push a shot gives what it strikes (#1192): the shipped one, unless shotpush= asks to try another. NONE IN
                //THE BENCHMARK'S MEASURED RUN: a pushed cluster turns each run of the action into a different one (the balls
                //that fell loose read 35 to 224 over three identical runs, against 186 to 206 without it), and two machines
                //are compared only on the same work. A capture keeps it: its clips show the game as it plays
                PushScale = _run.Benchmark ? (Game.Capturing ? 1f : 0f) : _test.ShotPush ?? 1f,
                //And how hard a hit reads (#1248): the shipped feel unless pushfeel= chooses another to compare
                PushFeel = _test.PushFeel is int feel ? ShotPush.Feel.ByNumber(feel) : ShotPush.Feel.Default,
                //And how a shot arrives in its cell (#1007): the shipped squash and give unless arrival= asks to try another
                ArrivalScale = _test.Arrival ?? 1f,
            };

            //The handler reports what a shot did; what it is worth is the scorer's business. Subscribed on the
            //handler the level just built, and the handler is rebuilt with it, so there is nothing to unhook.
            //Both go through a method that reads _run.Score rather than binding the instance the field happens to
            //hold now: the scorer is replaced per level, and a handler holding a stale one would score into a
            //keeper nothing reads.
            _eventHandler.BallLanded += OnBallLanded;
            _eventHandler.ShotSpent += OnShotSpent;

            Console.WriteLine($"[game] {_map.GetBallsCount()} balls in the cluster, "
                + $"{_world.Simulation.Solver.CountConstraints()} constraints");

            //The contacts between the hung balls made now, inside the build's frame, and not by the world's first step
            //(#1240): on a level a chapter's tour opens, that step falls in the tour's last leg. Nothing moves
            _world.PrimeContacts(PHYSICS_TIMESTEP);

            //The frame has just become as expensive as it gets, so whatever the probe settled on against the
            //front end is a verdict about a different picture — see BS3DGame.ReopenQualityProbe. Per level and
            //not per session: the set runs from 76 balls to 1,204 (2026-12-19), so the cheap ones may hold a tier the heavy
            //ones cannot, and the answer is only ever "this level, this machine, this back buffer".
            Game.ReopenQualityProbe();
        }

        /// <summary>
        /// <b>Lets the hung cluster go</b> (#617, #690): the sockets to the glass go soft for the first two seconds of
        /// simulated time and ease back, so the cluster rebounds into its seat instead of snapping to it, and on a level
        /// hung like rope or cloth every socket between two balls takes the level's own spring - the glass's anchors
        /// keep the builder's, which the swing eases them back to. The contact handler is told the same spring, so a
        /// shot that lands joins the lattice at the lattice's stiffness and not as a rigid knot.
        /// <para>
        /// <b>It waits for the lens to come to the map.</b> It ran as the cluster was built until #690, and on a chapter's
        /// first level the establishing tour has the camera for its first several seconds - so the swing #617 was built to
        /// show was over before the lens arrived, and on a soft level the drop, the bounce and the settle, which are the
        /// whole of what its chapter shows, happened where nobody could see them. Until the release the world is not
        /// stepped at all, so the cluster stays exactly as it was built - the still picture the preview showed - and is let
        /// go from the pose every other start begins at (it was stepped stiff at first, and snapped into its seat unseen,
        /// which left the swing after the tour a dip from rest; the chapter's review found it). The wake is for safety:
        /// nothing sleeps that was never stepped.
        /// </para>
        /// <para>
        /// <b>And not until the tour is over</b> (#1283). #690 waited for the hand-over, and the pose it is built in is a
        /// ball's diameter under the glass: the owner saw the map float there, touching nothing, for the whole flight round
        /// the island and jump to the glass as play began. It is let go as the tour comes to its last leg
        /// (<see cref="Effects.ChapterIntro.RELEASE_LEAD_SECONDS"/>), so the spring is seen from the flight and the gun is handed
        /// over with the map hanging where it belongs. A skip lets it go at once.
        /// </para>
        /// </summary>
        private void ReleaseCluster()
        {
            if (!_releasePending || _physicsBalls == null) return;
            _releasePending = false;

            //The warm-up's world gives the cores back to this one (#1086)
            PhysicsWarmup.Stop();

            _world.WakeCluster(_physicsBalls);
            _world.BeginStartSwing(_physicsBalls);
            Console.WriteLine(_world.StartSwing == null ? "[swing] none"
                : $"[swing] {_world.StartSwing.SocketCount} glass sockets at {_world.StartSwing.SoftFrequency:F2} Hz"
                    + (_world.StartSwing.HeldPieces == 0 ? ""
                        : $", {_world.StartSwing.HeldPieces} piece(s) that would tip held at up to {_world.StartSwing.StiffestFrequency:F2} Hz"));

            if (_run.LatticeSpring is BepuPhysics.Constraints.SpringSettings lattice)
            {
                int sockets = LatticeSoftness.Apply(_physicsBalls, _world.Simulation, lattice);
                _eventHandler.LatticeSpring = lattice;
                Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"[softness] {sockets} lattice socket(s) at {lattice.Frequency:0.##} Hz, damping {lattice.DampingRatio:0.##}"));
            }
        }

        #endregion
    }
}
