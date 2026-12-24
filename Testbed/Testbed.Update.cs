using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Globalization;

namespace Testbed
{
    /// <summary>
    /// <b>The frame's clock</b> — one simulation step, the ageing of everything that answers a shot, the input
    /// poll and the game-mode transition animation, in the order they have to happen in.
    /// </summary>
    /// <remarks>
    /// Split out of <c>Testbed.cs</c> in #73. Two orderings in here are load-bearing and neither is obvious from
    /// the code: <c>MouseMovementDenominator</c> is assigned <i>before</i> <c>CameraMovement</c> reads it (#80),
    /// and the wall-clock steps (<see cref="Prazsky.BS3D.Magazine.Step"/>, the recoil, the city's
    /// windows, the clouds) sit <i>outside</i> the <c>_simulate</c> gate because they are what the gun and the
    /// world are, not something the physics is doing. The three test harnesses are ticked from one line each and
    /// live in <c>Diagnostics/</c>.
    /// </remarks>
    public partial class Testbed
    {

        protected override void Update(GameTime gameTime)
        {
            float timeStep = Math.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 1 / 60f);
            if (timeStep == 0) timeStep = 1 / 60f;

            //Wall-clock time, not simulation time: the balls keep their pulse when the simulation is
            //paused or slowed (F5, F9), because it is what they are, not something they are doing. It reaches
            //the three ball renderers as BallRenderSet.Draw's argument, which is why it is not pushed here.
            _pulseSeconds += (float)gameTime.ElapsedGameTime.TotalSeconds;

            //Ease the magazine's post-shot slide towards its resting slots. Wall-clock too, so it glides even while
            //the simulation is paused (F5, F9): the balls sliding down a tube is the gun answering the shot, not
            //something the physics is doing.
            _magazine.Step((float)gameTime.ElapsedGameTime.TotalSeconds);

            //And the recoil slides home on the same clock, for the same reason — the stroke is the shared
            //Cannon's since #115, this is only its tick
            _cannon.StepRecoil((float)gameTime.ElapsedGameTime.TotalSeconds);

            //The city runs off the same scene clock, and for the same reason: its windows are lit by people
            //who do not care whether the simulation is running
            _cityRenderer.CityWindowTime = SceneClock;

            UpdateOvercast((float)gameTime.ElapsedGameTime.TotalSeconds);

            if (_simulate)
            {
                //ONE step per rendered frame, of whatever the frame took. That is this executable's own stepping
                //policy and deliberately not the Game's — the Game accumulates the frame time and spends it in
                //whole fixed steps of 1/120 s, because a step that varies with the display runs the simulation in
                //slow motion below 60 FPS and Bepu's guidance is to keep it constant ("Physics in the game" in
                //docs/game-session.md). PhysicsWorld.Step takes one step of exactly the length it is handed and
                //nothing else, so the divergence stays visible in each caller's own loop; F9's slow motion scales
                //the dt right here, where the policy lives. What the component owns is the order INSIDE a step —
                //Timestep, then flush, then the contact work — which is mandatory and per step, not per frame: a
                //handler may only record what the worker threads saw, the flush is what applies those per-worker
                //adds, and a contact queued during a step describes a world the next step has already left behind.
                //This frame's gravity wells (#332), read once and before the step that applies them — the Game
                //states the same order for the same reason (GravityWells' own contract). The Testbed draws no
                //landing ghost, so here the snapshot has only one reader; it is refreshed in the same place
                //all the same, because a second reader is exactly what an aim preview would be.
                _gravityWells.Refresh(_physicsBalls);

                _world.Step(_slowSimulation ? timeStep * Constants.HUNDREDTH : timeStep, _processContacts);

                if (Softness.HasValue) TraceSoftness(_slowSimulation ? timeStep * Constants.HUNDREDTH : timeStep);

                #region Fallen balls cleanup

                LetGoDrops();
                SplashBalls(_shotBalls, _slowSimulation ? timeStep * Constants.HUNDREDTH : timeStep);
                SplashBalls(_fallingBalls, _slowSimulation ? timeStep * Constants.HUNDREDTH : timeStep);

                int removedBalls = RemoveFallenBalls(_shotBalls) + RemoveFallenBalls(_fallingBalls);
                if (removedBalls > 0) InvalidateOverlay();

                #endregion

                #region Shot-trail launch smear

                //Age each muzzle smear and drop it once the launch burst has faded. Inside the simulation
                //gate on purpose: a paused Testbed (P) holds the smears where they are, along with the shot
                //that left them - the Game, whose smears age every frame it updates, does it differently.
                _smears.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

                #endregion

                #region Test harnesses (Diagnostics/, #73)

                //All three inside the simulation gate, which is where they always were: F5 holds the ball rain
                //and the aim sweep along with the physics they exist to exercise. Each is null unless its switch
                //was given (BuildTestHarnesses), so there is no flag to read here — and each was an inline block
                //of a dozen lines with its own cadence, index and done-flag fields until #73.
                if (_map != null)
                {
                    _autoShootDriver?.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

                    //The sweep's own gate is the caller's state, so it goes in as an argument: a shot fired in
                    //the overview leaves the camera rather than the gun, so it must wait out the entry animation.
                    _aimShootDriver?.Update((float)gameTime.ElapsedGameTime.TotalSeconds,
                        _gameMode && !_gameModeAnimStarted && !_freeModeAnimStarted);
                }

                //Not gated on a map: the whole point is to install one on top of whatever is running
                _switchMapDriver?.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

                //Nor is this: the scenery's colliders stand round the island whatever hangs over it. A city's towers are
                //this host's own to hand out (#1344: no backdrop holds a city), every other scene's outline its backdrop's
                if (_options.ColliderCheck && !_colliderCheckBegun)
                {
                    _colliderCheckBegun = true;

                    SceneSolids solids = null;
                    if (_scene is SceneKind.City or SceneKind.NeonCity)
                    {
                        if (_city != null) solids = SceneSolids.City(_city, KILL_PLANE_Y);
                    }
                    else if (!_sceneRenderer.TryGetSolids(_scene, out solids)) solids = null;

                    _colliderCheck = Diagnostics.ColliderCheck.Begin(_world, solids, _scene, _shotBalls, _fallingBalls, KILL_PLANE_Y);
                    InvalidateOverlay();
                }

                _colliderCheck?.Update(_slowSimulation ? timeStep * Constants.HUNDREDTH : timeStep);

                #endregion
            }

            //The command line's timeline (#373), OUTSIDE both gates on purpose: outside the simulation gate,
            //so a script still runs against a paused world (F5 is one of the things it can press), and
            //outside the IsActive gate below, because a run nobody is sitting at is the whole case it exists
            //for. Off _pulseSeconds, the same wall clock the shot schedules use, so "at=" and "shot=" can be
            //written against each other.
            _script?.Update(_pulseSeconds);

            //Once a frame, after everything that can have moved the population and before the frame is drawn.
            //Costs nothing on the frames it is not dirty, and nothing at all while the overlay is hidden.
            RefreshOverlayText();

            //Before CameraMovement below, which is what reads it: assigned after, the fly camera turned with
            //the PREVIOUS frame's denominator — one frame stale after every frame-time change, and one whole
            //frame wrong after a resize (#80).
            _cih.MouseMovementDenominator = timeStep / Constants.THOUSANDTH;

            if (IsActive)
            {
                _cih.RegisterCurrentInputState();

                //Skip edge-driven input the frame focus returns: while the window was inactive the input state was
                //not registered, so the click (or key) that refocuses would otherwise read as a fresh press against
                //a stale "released". RegisterPreviousInputState below re-syncs it, so edges resume next frame.
                if (_wasActive)
                {
                    foreach (var action in _actions) if (_cih.PressedOnce(action.Key, action.Button)) action.Method();

                    //In game mode the left mouse button fires, completing the shooter idiom (hold RMB to aim, click
                    //to shoot); Space still fires too. The free-cam mouse look is gated off in game mode (last
                    //argument), so the right button means "precise aim" there instead of toggling rotate/pan.
                    if (_gameMode && _cih.PressedOnceMouse(leftButton: true, middleButton: false, rightButton: false)) ShootBall();
                }

                _cih.Update(gameTime);
                _cih.CameraMovement(gameTime, !_gameMode, !_gameMode);
                _cih.RegisterPreviousInputState();
                _wasActive = true;
            }
            else { IsMouseVisible = true; _wasActive = false; }

            UpdateCannon(gameTime);

            #region Game mode animation

            if (_gameModeAnimStarted && _gameMode)
            {
                _camera.Position = Vector3.SmoothStep(_beforeAnimationPosition, GetCanonOffsettedPos(), _gameModeAnimStep);
                _camera.Target = Vector3.SmoothStep(_beforeAnimationTarget, GetCannonOffsettedTarget(), _gameModeAnimStep * 2f);
                _camera.FieldOfView = Microsoft.Xna.Framework.MathHelper.SmoothStep(_freeFov, GAME_FOV, _gameModeAnimStep);

                _gameModeAnimStep += ANIMATION_SPEED * (float)gameTime.ElapsedGameTime.TotalMilliseconds;

                if (_gameModeAnimStep > Constants.ONE)
                {
                    _gameModeAnimStep = 0;
                    _gameModeAnimStarted = false;
                }
            }

            if (_freeModeAnimStarted && !_gameMode)
            {
                if (_freeExitFromAds)
                {
                    //Leaving straight from precise aim: ease the whole leaned pose out to the overview pose over the
                    //same animation that widens the FOV, so the camera does not teleport the ~30 units between them.
                    _camera.FieldOfView = Microsoft.Xna.Framework.MathHelper.SmoothStep(_beforeAnimationFov, _freeFov, _gameModeAnimStep);
                    _camera.Position = Vector3.SmoothStep(_beforeAnimationPosition, GetCanonOffsettedPos(), _gameModeAnimStep);
                    _camera.Target = Vector3.SmoothStep(_beforeAnimationTarget, GetCannonOffsettedTarget(), _gameModeAnimStep);
                }
                else
                {
                    //Plain overview -> free exit: the camera is already at the overview pose, so only the FOV widens.
                    _camera.FieldOfView = Microsoft.Xna.Framework.MathHelper.SmoothStep(GAME_FOV, _freeFov, _gameModeAnimStep);
                }

                _gameModeAnimStep += ANIMATION_SPEED * (float)gameTime.ElapsedGameTime.TotalMilliseconds;

                if (_gameModeAnimStep > 1f)
                {
                    _gameModeAnimStep = 0;
                    _freeModeAnimStarted = false;
                    _freeExitFromAds = false;
                }
            }

            #endregion

            base.Update(gameTime);
        }

        #region The softness trace (#690, a prototype)

        //How long the softened lattice has hung, the next trace line's time, and the lowest ball's Y as it was built
        private float _softnessTraceClock, _softnessTraceNext, _softnessRestLowest;

        //The loaded level's own spring (Level.Softness), null for a plain map or a level that states none
        private (float Frequency, float Damping)? _levelSoftness;

        /// <summary>The lattice's spring for this structure: <c>softness=</c>'s when the run pinned one, else the level's own.</summary>
        private (float Frequency, float Damping)? Softness => _options.Softness ?? _levelSoftness;

        //Every half second for the first twelve: long enough to see the drop, the swing and the settle of the softest
        //spring tried, short enough that a capture run's log stays readable
        private const float SOFTNESS_TRACE_INTERVAL = 0.5f;
        private const float SOFTNESS_TRACE_SECONDS = 12f;

        /// <summary>
        /// One <c>[softness]</c> line every <see cref="SOFTNESS_TRACE_INTERVAL"/> for the first <see cref="SOFTNESS_TRACE_SECONDS"/>
        /// of a softened lattice (#690): how far the lowest ball has dropped below where it was built, and the fastest ball's
        /// speed - the sag, and whether it is still swinging or has settled (or come apart, which a speed running away says).
        /// </summary>
        private void TraceSoftness(float step)
        {
            if (_physicsBalls == null || _softnessTraceClock > SOFTNESS_TRACE_SECONDS) return;

            _softnessTraceClock += step;
            if (_softnessTraceClock < _softnessTraceNext) return;
            _softnessTraceNext += SOFTNESS_TRACE_INTERVAL;

            float fastest = 0f;
            foreach (PhysicsBall ball in _physicsBalls)
                if (ball != null) fastest = MathF.Max(fastest, ball.BallReference.Velocity.Linear.Length());

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"[softness] t={_softnessTraceClock:0.0}s sag {_softnessRestLowest - LowestBallY():0.00}, fastest ball {fastest:0.00} u/s"));
        }

        /// <summary>The lowest hanging ball's world Y, or 0 with none.</summary>
        private float LowestBallY()
        {
            float lowest = float.MaxValue;
            foreach (PhysicsBall ball in _physicsBalls)
                if (ball != null) lowest = MathF.Min(lowest, ball.BallReference.Pose.Position.Y);

            return lowest == float.MaxValue ? 0f : lowest;
        }

        #endregion
    }
}
