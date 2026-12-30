using BepuPhysics;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>The simulation</b> — standing the Bepu world up, and the fixed-step frame it is advanced by.
    /// </summary>
    /// <remarks>
    /// Two orders here are load-bearing and neither may be "tidied": within one step it is
    /// <c>Timestep</c> → <c>_events.Flush()</c> → <c>ProcessQueuedContacts()</c>, per <b>step</b> and not per
    /// frame; and the accumulator is a fixed 1/120 s with a cap of four, which is a deliberate divergence from
    /// the Testbed's variable step and must not be unified with it. Split out of <c>GameplayScreen.cs</c>
    /// in #72.
    /// </remarks>
    internal sealed partial class GameplayScreen
    {
        /// <summary>
        /// Stands up the simulation and everything in it that does not move: the kinematic glass ceiling the
        /// cluster hangs from, and the island's floor — which is the drain's own surface, that being the only
        /// thing here a ball can rest on or run down.
        /// </summary>
        private void BuildPhysicsWorld()
        {
            //One world per level, torn down with the session (see TearDown for why the whole simulation goes
            //rather than being emptied). Everything this used to spell out is PhysicsWorld's: the dispatcher
            //before the contact stream that sizes its per-worker queues off it, the single ContactEvents
            //initialisation the simulation's own construction performs (#73 — initialising it a second time
            //hooks the freshness pass onto the timestepper twice), the solver description tuned together with
            //the contact material and the BallSocket spring, and the shot template whose SWEPT collidable is
            //what gives a ball leaving at SHOOT_SPEED continuous collision detection.
            //One worker thread in a capture run (#946): the multithreaded solver is not repeatable run to run, and a clip has to be
            _world = new PhysicsWorld(workerThreads: Game.Capturing ? 1 : 0);

            //And the FORCES each step applies before it integrates (#332) — the gravity wells pulling on the
            //shots in flight. Built once and not written at the call site for the reason PhysicsWorld's own
            //Step doc gives about its work delegate: a lambda expression allocates a fresh delegate every time
            //it is evaluated, and this is evaluated several times a frame. It costs nothing on a level with no
            //wells, since GravityWells.ApplyTo returns on an empty snapshot.
            //
            //⚠ HERE and not in the screen's constructor beside _processContacts, which is where it was first
            //put and where `_world` is still null — the world is built in this method. It took the whole
            //program down on the first launch, and it had already done exactly that in the Testbed an hour
            //earlier: the two executables build their worlds at different moments and neither builds it in a
            //constructor. Anything hung on `_world` belongs next to `_world`.
            //And the crates (#257) after the wells, in the order the landing preview takes them: the step's forces, then
            //the step's flight bounced off any crate in it
            //And the scenery's hold on what has left the island (#1343), last: a shot it catches is one the wells and the
            //crates have finished with, and is named after the step (StepPhysics, DecideStruck). Nothing on a level whose
            //scene has no collider.
            _world.PerStepForces = dt =>
            {
                _gravityWells.ApplyTo(_shotBalls, dt);
                _crates.BounceShots(_shotBalls, _world.Events, dt, Prazsky.Core.Tools.Constants.EARTH_GRAVITY,
                    _physicsBalls, _crateSpent);

                if (_scenery == null) return;
                _scenery.Hold(_shotBalls, dt);
                _scenery.Hold(_fallingBalls, dt);
            };
            _crates.AddStatics(_world.Simulation, _world.Events);

            //No air moves the cluster in any player's session, whatever the tier (#1427): this is None unless wind= hung the run
            //in the testing table (#95). The level has applied its scene by now (InstallLevel), so such a run gets the scene it
            //sees, and the world's clock, read once a step below, starts at zero with the level so a retry meets the same gusts in
            //the same order; what was heard going into water is forgotten with it (#1419). Never the benchmark's play, which
            //measures the game that is played.
            _wind = _run.Benchmark ? Prazsky.BS3D.Physics.WindField.None : Game.SessionWind(_test.WindScale);
            _livedSeconds = 0f;
            Game.Audio.ForgetSplashes();
            if (_wind.Strength > 0f)
                Console.WriteLine(FormattableString.Invariant(
                    $"[session] a wind of up to {_wind.Strength:0.###} u/s2 sways the cluster, wind='s and no player's (#1427)"));

            BuildCeilingBody();

            //The island's whole floor, and it is the drain's own surface: the sloped cone plus the dished
            //stone ring from its rim out to the edge of the platform's walkable top. A ball that lands on the
            //ring rolls down its dish into the glass, runs down the cone and drops through the hole; past the
            //ring it falls off the island's edge into the scene, and either way the kill plane takes it.
            //FunnelPhysics' since #75 (the Testbed had the same eight triangles a segment), and it is handed
            //the very figures ArenaIsland draws from — the dish's depth included — so the collided surface and
            //the drawn one cannot drift apart. The ring stops short of the island's own radius —
            //ArenaIsland.FLOOR_RADIUS is IslandMesh.FloorRadius of it — because the coping falls away over the
            //last stretch, and a floor carried to the widest point would hold a ball up on air over the wash.
            FunnelPhysics.Build(_world.Simulation, _world.BufferPool, ArenaIsland.TOP_Y, ArenaIsland.FUNNEL_BOTTOM_Y,
                ArenaIsland.FUNNEL_TOP_RADIUS, ArenaIsland.FUNNEL_HOLE_RADIUS, ArenaIsland.FLOOR_RADIUS,
                ArenaIsland.DISH_DEPTH, ArenaIsland.FUNNEL_SEGMENTS);

            BuildSceneColliders();
        }

        /// <summary>
        /// The scene's own outline in this level's world (#1343, #1344): its ground round the island and the island's
        /// outside, and what stands on that ground or closes it in (towers, a tent, a hall's rock, trunks), so a ball
        /// that leaves the island comes down on what is drawn or stops against it, and the count of how many may lie
        /// there. Neither on a scene with no collider, with the scenery off (<c>BS3DGame.TryGetSceneSolids</c>) or under
        /// <c>nocolliders</c>: the level then plays as every level did, the kill plane taking what leaves.
        /// <para>
        /// Here what stands within <see cref="SceneColliders.BAND_RADIUS"/>; what is further out follows over the next
        /// frames (<see cref="BuildMoreScenery"/>), and the second <c>[colliders]</c> line says when it is whole.
        /// </para>
        /// </summary>
        private void BuildSceneColliders()
        {
            _scenery = null;
            _litter = null;
            _sceneryScene = Game.Scene;
            _sceneryShown = Game.SceneryShown;
            _sceneryFine = Game.SceneFineMeshes;
            _sceneryDeadWood = Game.SceneDeadWood;
            _sceneryPlanting = Game.ScenePlanting;

            //What a ball can fall into (#1361) goes with the scene as its ground does
            if (!Game.TryGetSceneWater(out _water)) _water = null;

            if (_test.NoSceneColliders) return;

            //A scene that builds its outline off the frame (the cavern's hall and rock) is waited for here when the level
            //starts before it is done: a level entered within half a second of its scene being chosen, which a script does
            //and a player all but cannot (the picker has had the scene up since the pointer came to rest on the tile, and
            //a chapter's intro has waited for the hall already). The line below says when it happened
            long asked = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!Game.TryGetSceneSolids(out SceneSolids solids)) return;
            double waited = System.Diagnostics.Stopwatch.GetElapsedTime(asked).TotalMilliseconds;

            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            _scenery = SceneColliders.Build(_world.Simulation, _world.BufferPool, solids);
            _litter = new SceneryLitter();
            _sceneryFarMilliseconds = 0.0;
            _sceneryFarLongest = 0.0;
            _sceneryFarFrames = 0;

            //Scene data a collider could not be made of is left out and the level starts; the line says how much
            string refused = _scenery.Refused == 0 ? "" : $", {_scenery.Refused} boxes, cylinders or triangles of the scene refused";
            Console.WriteLine(FormattableString.Invariant(
                $"[colliders] near the island: {_scenery.Statics} statics built in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms, ")
                + (_scenery.Pending ? "what is far to follow" : FormattableString.Invariant($"and nothing is far: {_scenery.Triangles} triangles")) + refused
                + (waited < 1.0 ? "" : FormattableString.Invariant($", after {waited:0} ms waiting for the scene's outline")));
        }

        //The scene, the Scenery row and the tier's planting the scenery's colliders were built for (FollowSceneChange)
        private SceneKind _sceneryScene;
        private bool _sceneryShown, _sceneryFine, _sceneryDeadWood;

        //And the tier's planting by name, for the line that says what changed
        private string _sceneryPlanting;

        //The scene's water (#1361), null where there is none
        private SceneWater _water;

        /// <summary>
        /// The colliders follow the scene that is drawn (#1344; the owner: "when I pause, change the scene with Scene and
        /// shoot into it, the collision shape does not seem to change"). The pause's Scene row and the Settings' Scenery row
        /// change what is drawn under a running level, and the outline read when the level was built stayed the old
        /// scene's: a ball stopped against a tower that was no longer there and fell through the hill that was. Asked on
        /// the first frame that steps the world after the change, so a pause that walks through several scenes builds
        /// only the one it leaves on. What lay on the old scenery falls (<see cref="SceneColliders.Remove"/>). A Quality step
        /// over the line between Medium and High is followed too (#1345): the forest's and the aurora's wood is the tier's.
        /// So is one over the line between Low and Medium in the forest, whose snags stand from Medium (#1439).
        /// </summary>
        private void FollowSceneChange()
        {
            if (Game.Scene == _sceneryScene && Game.SceneryShown == _sceneryShown && Game.SceneFineMeshes == _sceneryFine
                && Game.SceneDeadWood == _sceneryDeadWood) return;

            Console.WriteLine($"[colliders] the scene is {Game.Scene} now{(Game.SceneryShown ? "" : ", the scenery off")}"
                + $"{(Game.ScenePlanting == _sceneryPlanting ? "" : $", {Game.ScenePlanting}'s planting")}: "
                + $"{_scenery?.Statics ?? 0} statics of {_sceneryScene}'s outline taken out");

            _scenery?.Remove();
            BuildSceneColliders();

            //Played from here on without the scene's roof, which is not the level as dealt (#1441). Never taken back: a roof
            //turned on again does not undo the shots fired without it. Once the level is over nothing more is played
            if (Game.SceneryTurnedOff && !LevelOver) _run.SceneryOff = true;
        }

        /// <summary>
        /// What a frame gives the scenery's far work beyond the one piece it always builds, in milliseconds
        /// (<see cref="BuildMoreScenery"/>): a far piece is a few tenths of one once the builders are warm, so the
        /// cavern's fifty-odd and the aurora's ninety are whole in a quarter of a second and not in one and a half,
        /// and a frame on a slow machine, where one piece is already over this, builds that one and no more.
        /// </summary>
        private const double SCENERY_BUILD_MILLISECONDS = 1.0;

        //What the far work took to build, in all and the longest piece of it, and over how many frames, for the line
        //that closes the build
        private double _sceneryFarMilliseconds, _sceneryFarLongest;
        private int _sceneryFarFrames;

        //More of what is far (#1343, #1344), on a frame that still owes some: one piece, and further pieces while the
        //frame has spent under SCENERY_BUILD_MILLISECONDS on them
        private void BuildMoreScenery()
        {
            double spent = 0.0;
            _sceneryFarFrames++;

            do
            {
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                _scenery.BuildMore();

                double took = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                spent += took;
                _sceneryFarLongest = Math.Max(_sceneryFarLongest, took);
            }
            while (_scenery.Pending && spent < SCENERY_BUILD_MILLISECONDS);

            _sceneryFarMilliseconds += spent;

            if (!_scenery.Pending)
                Console.WriteLine(FormattableString.Invariant(
                    $"[colliders] whole: {_scenery.Triangles} triangles in {_scenery.Statics} statics, what is far built over {_sceneryFarFrames} frames in {_sceneryFarMilliseconds:0.0} ms, the longest piece {_sceneryFarLongest:0.0} ms"));
        }

        #region The simulation's frame

        /// <summary>
        /// Advances the simulation, spending whatever the frame took out of an accumulator in whole steps of
        /// <see cref="PHYSICS_TIMESTEP"/>. Each step's contacts are flushed and handled before the next one is
        /// taken: a contact queued during a step describes a world the following step has already moved on from.
        /// </summary>
        private void StepPhysics(float elapsed)
        {
            //THE WELLS ARE READ ONCE A FRAME AND HERE, WHICH IS BEFORE BOTH THINGS THAT USE THEM (#332): the
            //steps below apply the field to the shots in flight, and this frame's aim preview integrates the
            //same snapshot. Refreshing per STEP would be twice the work for an answer that cannot have moved
            //by more than the cluster's sway inside one frame; refreshing in two places would let the ghost
            //and the attach read the wells at different instants, which is the one thing ShotPlacement is
            //written to prevent. See GravityWells.
            _gravityWells.Refresh(_physicsBalls);

            //The scene's own outline if the scene has changed since (#1344), and what of it is far, a little a frame until it
            //is whole (#1343): before the steps, since both add statics
            if (_world != null) FollowSceneChange();
            if (_scenery is { Pending: true }) BuildMoreScenery();

            _physicsAccumulator += elapsed;

            int steps = 0;
            int stepCap = Game.Capturing ? CAPTURE_MAX_STEPS_PER_FRAME : PHYSICS_MAX_STEPS_PER_FRAME;

            while (_physicsAccumulator >= PHYSICS_TIMESTEP && steps < stepCap)
            {
                //The glass slides by the STEP, not by the frame (#577): it used to move by the frame's whole
                //elapsed, so at 30 FPS it jumped four steps' worth at once and at 240 FPS half a step, and on a
                //frame that hit the step cap the plate advanced by the whole frame while the world dropped the
                //rest - plate and cluster drifting apart on every hitch. Before the step, so the solver works
                //against the moved body.
                SlideCeiling(PHYSICS_TIMESTEP);

                //Every ball's pose as it stands going INTO the step, so the frame can be drawn between two
                //step boundaries (#293). Per step and not per frame: when several steps run in one frame,
                //the interpolation spans the last of them.
                SnapshotBallPoses();

                //Whole fixed steps out of the accumulator, which is this game's own policy and deliberately
                //not the Testbed's one variable step per rendered frame — see PHYSICS_TIMESTEP. The mandatory
                //Timestep → Flush → contacts order INSIDE each step is PhysicsWorld.Step's, which is why the
                //work that belongs there is handed over rather than written after the call.
                //The gust at this step, zero without wind= (#95, #1427): set before the step so the integrator broadcasts it with
                //gravity, and advanced by the step so it stops with the world under a pause
                _world.Wind = _wind.Acceleration(_livedSeconds);
                _livedSeconds += PHYSICS_TIMESTEP;

                _world.Step(PHYSICS_TIMESTEP, _processContacts);

                //The shots the scenery stopped in that step (#1344), each the miss a shot on the stone is: a ball brought exactly
                //into touch, under a roof above all, may never make the contact the handler waits for (measured, three shots in
                //five fired up at the big top's canvas). A shot up at either roof there is now left the island's area over the
                //glass first and was decided there (#1441); this holds what stands lower inside the area. After the step, so a
                //shot that landed on the cluster in it is the cluster's; OnShotSpent's own rule holds it once the level is over
                if (_scenery != null)
                    for (int struck = _scenery.DecideStruck(_world); struck > 0; struck--) OnShotSpent();

                //And the shots that left the island's area in it (#230, #1325, #1441). By the step and not by the frame (#1344):
                //a tower stands fifteen units past where an escape is decided, a long frame's flight, and which of the two a frame
                //saw first (the shot out past the island, or already spent on the tower) must not be what counts it
                WatchForEscapes();

                //A shot seen above the death line has crossed it for real when it comes back under (#822): what the
                //side cut's cull asks, rather than which way the ball is moving. Per step, like the poses above
                for (int i = 0; i < _shotBalls.Count; i++)
                    if (_shotBalls[i].BallReference.Pose.Position.Y > CEILING_DEATH_Y) _shotBalls[i].RoseAboveDeathLine = true;

                _physicsAccumulator -= PHYSICS_TIMESTEP;
                steps++;
            }

            //A frame that hitched must not try to catch the whole gap up — it would take even longer doing so
            //and fall further behind on the next frame, and the one after that. Drop what is left and let the
            //world run slow for that single frame instead.
            if (steps == stepCap) _physicsAccumulator = 0f;

            //What the world actually lived through this frame, for the rules that have to agree with it (#577)
            _simulatedThisFrame = steps * PHYSICS_TIMESTEP;

            //Where this frame sits between the last step taken and the next one due — the factor every drawn
            //ball is interpolated by (#293). It is what turns the fixed step's staircase into motion on every
            //frame: under a slow motion (the drop cinematic's, until #877) a 1/120 s step lands only every few
            //rendered frames, and measured before this existed, HALF of all slow-motion frames drew the falling
            //cluster exactly where the previous frame had it and then jumped it double. Above 120 Hz a step does
            //not land every frame at full speed either. The price is that
            //the drawn world runs up to one step (8.3 ms) behind the simulation, which nothing reads: the
            //rules, the aim and the landing preview all ask the simulation itself.
            _renderAlpha = _physicsAccumulator / PHYSICS_TIMESTEP;

            //Misses stop being scored once the level is over, for the reason OnShotSpent gives: this step runs
            //under the result page too (#241), and the figures on it were taken off the keeper when the level
            //ended. The culling itself carries on — that is exactly what empties the drain behind the numbers.
            //Between the litter's two calls (#1343): the cull is what tells it which balls lie on the scenery, and its end is
            //where one too many of them begins to go
            SplashBalls(_shotBalls);
            SplashBalls(_fallingBalls);
            _litter?.Begin();
            RemoveFallenBalls(_shotBalls, scoreMisses: !LevelOver);
            RemoveFallenBalls(_fallingBalls, scoreMisses: false, released: true);
            _litter?.End();

            //A shot a crate spent for being too slow to bounce (#257's review): already unregistered inside the step,
            //resolved here as the miss it is, through the one door every miss goes through
            for (int i = 0; i < _crateSpent.Count; i++)
                if (!LevelOver) OnShotSpent();
            _crateSpent.Clear();
        }

        /// <summary>
        /// The balls that went into the scene's water this frame (#1361, <see cref="WaterEntry"/>): each splashes once, where it went
        /// in. What becomes of it after is the kill plane's, as of every ball that leaves the island.
        /// </summary>
        private void SplashBalls(List<PhysicsBall> balls)
        {
            if (_water == null) return;

            for (int i = 0; i < balls.Count; i++)
            {
                if (!WaterEntry.Splashes(balls[i], _water, WallClock, _simulatedThisFrame, out System.Numerics.Vector3 at, out float speed)) continue;

                SplashStart heard = Game.SplashInWater(at.ToXna(), speed, _livedSeconds);
                if (_test.LogShots)
                    Console.WriteLine(FormattableString.Invariant(
                        $"[water] {balls[i].Type} in at {WallClock:F2} s: ({at.X:F1}, {at.Y:F1}, {at.Z:F1}), {speed:F1} u/s, heard: ")
                        + (heard.Sound == SplashSound.None ? "-" : FormattableString.Invariant(
                            $"{heard.Sound} take {heard.Take} level {heard.Level:F2} pitch {heard.Pitch:F2}")));
            }
        }

        /// <summary>
        /// Records every ball's pose as the trailing end of the render interpolation — the cluster, the shots
        /// in flight and the released balls, i.e. exactly the population <c>ClusterCollector.Collect</c> walks.
        /// A ball placed rather than solver-moved mid-step (the landing handler's #265 placement) resets its
        /// own history there, so no interpolation ever straddles a teleport.
        /// </summary>
        private void SnapshotBallPoses()
        {
            if (_physicsBalls != null)
            {
                //The same hoist as the collector's walk: the array's dimensions do not change
                XZLevel size = XZLevel.FromArray(_physicsBalls);

                for (int level = 0; level < size.Level; level++)
                    for (int x = 0; x < size.X; x++)
                        for (int z = 0; z < size.Z; z++)
                            _physicsBalls[x, z, level]?.SnapshotPose();
            }

            //Indexed rather than foreach: List<T> on a per-frame path
            for (int i = 0; i < _shotBalls.Count; i++) _shotBalls[i].SnapshotPose();
            for (int i = 0; i < _fallingBalls.Count; i++) _fallingBalls[i].SnapshotPose();
        }

        /// <summary>
        /// Drops the balls that have left the game: those below <see cref="KILL_PLANE_Y"/>, having gone down
        /// the drain or over the island's edge, and the released ones that have outstayed their time.
        /// <para>
        /// <b>No ball is culled for coming to rest</b> — deliberately, and this is where the game parts company with the
        /// Testbed. The Testbed culls any ball whose body has gone to sleep, i.e. come to rest anywhere, which is cheap
        /// and keeps the scene tidy but means a ball that settles on the island's stone winks out in front of the
        /// player. A ball vanishing while it is plainly in shot reads as a bug, whatever it saves. So a ball that does
        /// come to rest stays there and stays visible — a rare case now rather than the routine one: the stone ring is a
        /// dish (<see cref="ArenaIsland.DISH_DEPTH"/>), so a ball that lands on it rolls into the drain and leaves
        /// through the hole instead of accumulating over the session, and anything inside the funnel's rim runs down
        /// its ~55° wall the way it always did. What can still rest is a pile propping itself up near the mouth; those
        /// fall asleep, and a sleeping body leaves Bepu's active set, so they are drawn but barely simulated.
        /// </para>
        /// <para>
        /// <b>And on a scene with a collider (#1343) a ball that leaves the island lies on the scenery</b> instead of
        /// reaching the kill plane: the same rule, a ball at rest stays in sight, with the one bound a long level needs.
        /// Past <see cref="SceneryLitter.CAP"/> of them the one down the longest dissolves as a released ball does, never
        /// in one frame.
        /// </para>
        /// <para>
        /// <b>A released ball that outstays its time in the field is dissolved, then retired (#1191)</b>: one still above
        /// the field's floor where the glass has taken it (<see cref="FieldFloorY"/>, the one the dead weight is marked
        /// above) <see cref="LooseBallTimeout.FIELD_SECONDS"/> after
        /// its release and not falling out of it (<see cref="LooseBallTimeout.FALLING_SPEED"/>), wedged up among the balls,
        /// where a shot passes through it and nothing can attach to it, which confused players. It goes over
        /// <see cref="LooseBallTimeout.VANISH_SECONDS"/> in the dead weight's dither carried the whole way, which is what
        /// answers the objection above: it is seen going, it does not wink out. Below the floor nothing is timed, the pile
        /// at the mouth included: a big drop drains through the hole for up to 13 s, and a timeout there took balls in
        /// mid-fall (see <see cref="LooseBallTimeout"/>). The spare volley's balls are left alone
        /// (<see cref="PhysicsBall.Untimed"/>).
        /// </para>
        /// <para>
        /// <b>And a spent cutter (#823)</b> is retired on the step it struck: it has done its work there, and
        /// dropped among the falling balls it waited for a fall that only exists when the cut orphaned something. A cut that
        /// orphaned nothing left it pressed into balls still hung by their sockets, a black ball wedged in the cluster that
        /// the owner photographed on Gyroid.
        /// </para>
        /// <para>
        /// Only ever handed <see cref="_shotBalls"/> and <see cref="_fallingBalls"/>. Handing it the structure
        /// array would delete the cluster.
        /// </para>
        /// </summary>
        /// <param name="scoreMisses">
        /// True for shot balls, which may still be undecided when they go over the edge. A released ball was
        /// unregistered when it attached, so it can never be still listening and has no miss to score.
        /// </param>
        /// <param name="released">True for the falling balls alone: a cutter there has struck and is spent (#823), and
        /// every other ball there is on the loose timeout (#1191), whose clock this advances once a frame. A cutter among
        /// the shot balls is still flying, and a shot is no released ball.</param>
        private void RemoveFallenBalls(List<PhysicsBall> balls, bool scoreMisses, bool released = false)
        {
            float floorY = FieldFloorY;

            for (int i = balls.Count - 1; i >= 0; i--)
            {
                BodyReference body = balls[i].BallReference;

                //No sleep cull here, deliberately; but a spent cutter goes at once (#823), and a released ball that has
                //dissolved the whole way (#1191) - see the remarks above. The decision is the library's, so the tests run
                //this very one: the timeout is asked last, so every ball that stays is aged exactly once a frame and one
                //that is leaving anyway is not
                bool wasDown = balls[i].GroundSeconds > 0f;
                BallExit exit = LooseBallTimeout.Cull(balls[i], released, KILL_PLANE_Y, _simulatedThisFrame, floorY, _litter);

                if (_test.LogShots && !wasDown && balls[i].GroundSeconds > 0f) LogBallDown(balls[i], released);
                if (exit == BallExit.Stays) continue;

                if ((released || exit == BallExit.Swept) && _test.LogShots) LogLooseBallGone(balls[i], exit, floorY);

                //Unregisters the listener if there still is one and then removes the body, in that one order
                //that is safe (PhysicsWorld.RetireBall owns it), and answers whether the ball was STILL
                //LISTENING — which is exactly "this shot resolved as nothing": it missed the island as well as
                //the cluster and fell straight past everything into the city. The far rarer of the two misses —
                //a shot that strikes the stone is spent the moment it does (see the handler) — but it is what
                //makes "every shot resolves exactly once" true rather than nearly true. Not folded into the
                //condition below: && would short-circuit the retire away for a falling ball.
                bool wasUndecided = _world.RetireBall(body);

                //Through OnShotSpent rather than straight to the keeper since #331: a miss is a shot
                //RESOLVING, and more than the score now hangs off that moment — the infection ticks on it.
                //Two kinds of miss reached the keeper by two different roads (this one, a ball that fell past
                //everything; the handler's, a ball that struck the stone), and a rule added to one of them
                //silently would not fire for the other. `scoreMisses` is `!LevelOver`, which is OnShotSpent's
                //own first line, so this is the same behaviour through one door.
                if (wasUndecided && scoreMisses) OnShotSpent();

                balls.RemoveAt(i);
            }
        }

        /// <summary>
        /// Testing only (<c>logshots</c>, #1191): one line for a released ball leaving, with how long it was loose, what
        /// took it and where it stood against the field's floor - the record a timeout's figures are read off (how long a
        /// natural fall takes to the kill plane, how many balls are still loose when the timeout comes). Opt-in, as every
        /// diagnostic on the gameplay path is (BestPractices.md §4): a big drop is a hundred lines.
        /// </summary>
        //"logshots": a ball's first frame down on the scenery (#1343), where and how fast, so a scripted run says where its
        //misses came down without a frame of it
        private void LogBallDown(PhysicsBall ball, bool released)
        {
            System.Numerics.Vector3 at = ball.BallReference.Pose.Position;

            Console.WriteLine(FormattableString.Invariant(
                $"[ground] {ball.Type} {ball.Kind} ({(released ? "released" : "a shot")}) down on the scenery at {WallClock:F2} s: ")
                + FormattableString.Invariant($"({at.X:F1}, {at.Y:F1}, {at.Z:F1}), {MathF.Sqrt(at.X * at.X + at.Z * at.Z):F1} from the axis, ")
                + FormattableString.Invariant($"{ball.BallReference.Velocity.Linear.Length():F1} u/s, {_litter.Lying} lying before it"));
        }

        private void LogLooseBallGone(PhysicsBall ball, BallExit exit, float floorY)
        {
            float y = ball.BallReference.Pose.Position.Y;
            float speed = ball.BallReference.Velocity.Linear.Length();
            string cause = exit switch
            {
                BallExit.KillPlane => "the kill plane",
                BallExit.SpentCutter => "spent cutter",
                BallExit.Swept => "swept off the scenery",
                _ => "dissolved",
            };

            Console.WriteLine(FormattableString.Invariant(
                $"[loose] {ball.Type} {ball.Kind} gone at {WallClock:F2} s after {ball.LooseSeconds:F2} s loose: {cause}")
                + FormattableString.Invariant($", at y {y:F1} ({(y > floorY ? "in" : "below")} the field), {speed:F2} u/s")
                + (ball.Untimed ? ", untimed" : "") + $", {_fallingBalls.Count - 1} still loose");
        }

        #endregion
    }
}
