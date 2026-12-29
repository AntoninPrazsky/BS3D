using BS3D.Effects;
using BepuPhysics;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.BS3D.Scoring;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;


namespace BS3D.Screens
{
    /// <summary>
    /// <b>The level's rules and its end</b> — what a landing does, when a level is cleared or lost, the ball
    /// census the magazine is loaded from, and the result the player is shown.
    /// </summary>
    /// <remarks>
    /// The order these are asked in is the whole of their correctness, and every piece of it was earned:
    /// <see cref="CheckLevelCleared"/> is tested only on a landing; the drop cinematic is triggered before it;
    /// <see cref="CheckLevelLost"/>'s budget test waits until no shot is undecided, or the last ball of a
    /// budget loses the level it was about to win; and <see cref="FinishLevel"/> runs last in
    /// <c>Update</c> because it may tear the session down under everything else. Split out of
    /// <c>GameplayScreen.cs</c> in #72.
    /// </remarks>
    internal sealed partial class GameplayScreen
    {
        #region The level's rules and its end

        /// <summary>
        /// The secret shot code found (#230): a short fall of confetti and the popper's crack. Visual and audible
        /// only, and never explained.
        /// </summary>
        private void CelebrateShotCode()
        {
            Game.Confetti?.Celebrate(SHOT_CODE_CONFETTI_SECONDS);
            Game.Audio.PlayPartyPopper();
        }

        /// <summary>How long the secret code's confetti falls: a burst, not the campaign's minute-long ending.</summary>
        private const float SHOT_CODE_CONFETTI_SECONDS = 5f;

        /// <summary>
        /// A shot has landed in the lattice, having cut <paramref name="landing"/>'s balls loose. Zero of all three means
        /// it stuck without doing anything, which the scorer treats as a spent shot.
        /// </summary>
        private void OnBallLanded(BallLanding landing)
        {
            //Not once the page is up. The simulation goes on running under it (#241), so a shot that was
            //still in the air when the level ended reaches this method for real — and everything below it is
            //the level talking to a player who has stopped playing: a thunk under the fanfare, an award flown
            //into a HUD that is no longer drawn, a keeper moved after LevelResult was taken off it, and on a
            //cleared field a CheckLevelCleared that would start the whole celebration a second time (its gate
            //asks LevelDecided and stops it; EnterPhase would refuse Over -> ClearedBeat behind that as well).
            //The line loss's hold counts as over too: the level is lost there, only its page is not up yet.
            //The ball still sticks — the handler attached it before saying so, and a ball vanishing in front
            //of the player is the fault RemoveFallenBalls exists to avoid — it simply sticks in silence.
            if (LevelOver) return;

            //The ball the handler just attached carries the ordinary sleep threshold, not the never-sleep one the rest of the
            //cluster has under a testing wind (wind=, #95): give it the same, or an island of such balls alone could fall asleep
            //and stop swaying
            if (_wind.Strength > 0f) _world.KeepClusterAwake(_physicsBalls);

            if (_shotCode.Record(true)) CelebrateShotCode();

            //A landing breaks the impossible shot's run (#230); the shot has already left _shotBalls, so the watch cannot see it
            _repeatMiss.Break();

            if (_test.LogShots) LogResolution(FormattableString.Invariant(
                $"landed at ({landing.Cell.X},{landing.Cell.Z},{landing.Cell.Level}), pushing {landing.Push.Balls} ball(s) with {landing.Push.Impulse:0.#} of momentum and {landing.Push.Released} released one(s) with {landing.Push.ReleasedImpulse:0.#}, handing on {landing.Push.ThroughSocketsImpulse:0.#} through the sockets to {landing.Push.ThroughSockets} and {landing.Push.ThroughGlassImpulse:0.#} through the glass to {landing.Push.ThroughGlass}")
                + (landing.GlassGap is float gap ? FormattableString.Invariant($", its glass socket made {gap:0.000} open (#1352)") : ""));

            //A cutter does not land: it severs (#767). Its strike has a sound and a knock of its own in place of the
            //landing's note and tap below; the slash and the faces' glow are staged once the cinematic
            //has had its say (StageCutStrike, at the foot of this method)
            bool cut = landing.Kind == BallKind.Cutter;

            //And a rainbow ball lands in a burst of its own (#1273), whether the Prism made it or the level dealt it: the
            //burst is staged with the cut's below (StagePrismImpact), and its sound is the Cut's strike for now, by the
            //owner's word (2026-11-30), in place of the note of the colour it took
            bool rainbow = landing.Kind == BallKind.Wildcard;

            //The landing's own sound, before anything is scored: it depends only on the colour that hit, what it
            //is MADE of (#314) and where — not on what came loose. Spoken from the cell it stuck to — the same
            //solved position the award is born on below — so a hit on the left of the field is heard on the
            //left. The camera is no longer passed: the listener is the host's, posed once a frame from the one
            //camera there is. The style is this session's rather than the landing's, the material being a
            //property of the level and not of the ball that just arrived. A cutter's is the slice (#767): its
            //dealt colour is never seen, and a colour's note would say a ball had stuck.
            if (cut) Game.Audio.PlayCutSlice(landing.World, CutBeats.Size(landing.Released.Total));
            else if (rainbow) Game.Audio.PlayCutSlice(landing.World, PrismBeats.Size(landing.Released.Total));
            else Game.Audio.PlayLanded(landing.Type, _run.BallStyle, landing.World);

            //What came loose answers separately (#46): the lattice's snap and the freed group popping away,
            //scaled by how much of it there is. A plain attach stays just the thunk above. It sounds from the
            //cell that broke and stays there rather than following the group down — see PlayRelease.
            //
            //A landing that set bombs off counts only its GROUP here (#389). #326 made this the total so that a
            //blast's victims would be heard at all; a blast has its own report now, spoken from where it went
            //off, and folding its victims in as well would put a release the size of half the cluster under a
            //chain of reports. The blast's orphans share one count with the match's (BallsReleased), so they go
            //with the louder of the two voices.
            int released = landing.Detonations.Count > 0 ? landing.Released.Matched : landing.Released.Total;
            if (released > 0) Game.Audio.PlayRelease(landing.World, released);

            //And felt (#378, #810), the tap and the release under ONE ceiling: a light tap on every landing whether or not
            //it completed anything — the pad's own version of the thunk above — and, when a group let go, a longer pulse
            //that grows with its count along a logarithm and stops well below the motors' full, however much of the shot
            //or the last release is still ringing. The owner's rule: the more balls the stronger, but even a big one must
            //not shake the player's joints. See LandingRumble.
            //A cut's strike is its own knock instead (#767, CutRumble): the tap raised to a hard knock under both triggers,
            //and the fall along the same release curve under the same ceiling, of everything the cut freed
            if (cut) Game.Rumble.CutStrike(landing.Released.Total);
            else Game.Rumble.Landing(released);

            //And the blasts themselves (#389): each flash, report and jolt at the place it happened, and each link
            //of a chain a beat behind the bomb that set it off. Handed over now, inside the landing, because the
            //list is the contact handler's and the next landing refills it — Blasts copies what it needs.
            if (landing.Detonations.Count > 0) _blasts.SetOff(landing.Detonations);

            //And the ice this landing broke (#329), over the release it always arrives with — the thaw only
            //ever happens because a group left, so these two sound together by construction and never alone.
            //It was the first BallKind with a sound of its own, and the reason is that it is the one whose
            //effect the player cannot see happen: a zap empties a colour off the field and an acid drills a
            //visible shaft — a thaw changes what one ball IS, three cells away from where the eye was. See
            //BakeIceBreak for how it is heard through the release. (The bomb has one too since #389, for the
            //opposite reason: its effect is the loudest thing a level can do, and it sounded like a release.)
            if (landing.Thawed > 0) Game.Audio.PlayIceBreak(landing.World, landing.Thawed);

            //The streak as the readout shows it, before the keeper is told: a landing that scores nothing breaks it (#845)
            int streakBefore = _hud.StreakShown(_run.Score);

            //The glass the shot coloured and the group took is paid at the falling rate (#1302)
            ScoreAward award = _run.Score.Landed(landing.Released.Matched, landing.Released.Orphaned,
                landing.Released.Destroyed, landing.ColouredReleased);

            //What the shot was worth, born on the cell it landed in and flown into the corner from there. The
            //type is the colour of the group it completed — a match is by definition three of one colour
            //touching — and is what the number is tinted with on the way; see PlayHud. A cutter completes no group
            //and its type is the colour dealt into its slot, never shown: its number is the Cutter's accent (#766).
            if (award.Scored)
            {
                _hud.AddAward(landing.World, award, landing.Type, landing.Kind == BallKind.Cutter, rainbow);

                //The tutorial's match lesson done in earnest, and — the keeper having just raised the multiplier
                //for the next shot, which is the frame the HUD's badge lights — its streak lesson's cue (#189)
                _tutorial.Report(Tutorial.Lesson.Match);
                if (_run.Score.Multiplier > 1) _tutorial.Trigger(Tutorial.Lesson.Streak);
            }

            //The light runs out through the cluster from where the ball hit. Started AFTER the release above,
            //so the wave walks the cluster that is left rather than the one that was: it goes around the hole
            //a matched group has just left, which is most of what makes it read as travelling through the
            //balls rather than as a sphere expanding through space.
            _ripple.StartAt(_physicsBalls, landing.Cell);

            //AND THE INFECTION TICKS HERE (#331) — after the release above and before the census below, which
            //is the one position in this sequence that is right and the whole reason the kind is hard. See
            //TickInfection.
            TickInfection();

            //The cluster just changed — a ball joined it, and a group may have left. Recount before anything
            //asks what may be loaded, and re-colour whatever is already in the barrel and has just gone dead.
            //
            //Not once the level is decided (#176). The census is only ever read to answer what may be loaded
            //next, and nothing loads any more, so all that would still run is the transmute's deliberately
            //visible dissolve — the queue re-colouring itself in front of a player who has already won. A
            //landing can still arrive here that late even with the gun shut (#177): a shot fired before the
            //field emptied may still be in the air when it does, and an empty field's own ceiling will take it.
            if (!LevelDecided)
            {
                RecountBallTypes();

                //And nothing to transmute TO is the winning landing itself, which LevelDecided cannot see: the
                //release has already emptied the map, but CheckLevelCleared only arms the countdown at the foot
                //of this method. Measured on a one-colour test level, every clear re-coloured three to five of
                //the five loaded slots to a default the instant the field went — the case #176 is reached
                //through on EVERY clear, not only on the late landing its report describes. Not a special case for
                //the ending either: a queue cannot be re-coloured towards a live colour when none is left, and
                //RandomBallType's own empty-cluster branch is the one that would answer here.
                //
                //A tall level's transmute waits for the feed below (TransmuteAfterFeed, #1268): which colours are in
                //the gun's reach is not known until the feed has been asked.
                if (AnyBallTypeAlive() && !FieldIsTallerThanFrame) Transmute();
            }

            //Before the clear test, because a shot that empties the field is the one most worth watching and
            //CheckLevelCleared starts the countdown that ends the level
            TryBeginDropCinematic(landing.Released);

            //The cut as a moment (#767), after the cinematic has decided whether to take the lens; and a rainbow ball's burst
            if (cut) StageCutStrike(landing);
            else if (rainbow) StagePrismImpact(landing);

            //And the cluster has just changed, which is the only thing that can put a tall level's underside
            //out of reach
            FeedTallColumn();
            TransmuteAfterFeed();

            CheckLevelCleared();

            //Last, once the clear test has had its say, so a break is never told over a level just decided (#845). The aim
            //hint counts every landing, since one that scores ends the run of misses it waits for
            if (!award.Scored) AnswerLostStreak(streakBefore);
            OfferAimHint(award.Scored);
        }

        /// <summary>
        /// The severing and the fall of a cut (#767), on the strike's own landing: the preview's glow handed on to the
        /// cut's faces, the slash, the flash and the sparks through the strike point (<see cref="Blasts.Cut"/>) and the camera's
        /// heave (<see cref="CutStaging.Strike"/>). No hit-stop and no slow motion: the world always runs in real time (#1046).
        /// The sound and the knock were given where the landing's would have been.
        /// </summary>
        private void StageCutStrike(BallLanding landing)
        {
            //The preview held through the flight goes out here; the faces' heat takes over the same balls on this frame
            ClearCutPreview();

            int freed = landing.Released.Total;
            _cutStaging.Strike(landing.Cell, landing.World, landing.ShotDirection, _cannon.AimDirection, _fallingBalls, freed,
                _physicsBalls, out CutSlash slash, out float size);

            _blasts.Cut(landing.World, slash, size);
            Camera.Shake.Rumble(CUT_RUMBLE + CUT_RUMBLE_GROWTH * size);

            //Testing only (cutshot=): the frames after this strike, counted from here
            _cutShotSeconds = 0f;
            _cutShotNext = 0;

            //What the strike asked of the hand, the slash's reach and the fall's pace, one line a cut (it is once a level)
            (float fallLeft, float fallRight, float fallSeconds) = LandingRumble.Release(freed);
            Console.WriteLine(FormattableString.Invariant(
                $"[cut] strike: destroyed {landing.Released.Destroyed}, orphaned {landing.Released.Orphaned}, size {size:F2},")
                + FormattableString.Invariant(
                $" slash half-length {slash.HalfLength:F1} off the strike by {slash.Offset:F1} along ({slash.Axis.X:F2},{slash.Axis.Y:F2},{slash.Axis.Z:F2}),")
                + FormattableString.Invariant(
                $" shot ({landing.ShotDirection.X:F2},{landing.ShotDirection.Y:F2},{landing.ShotDirection.Z:F2}), knock L {CutRumble.KNOCK_LEFT:F2} R {CutRumble.KNOCK_RIGHT:F2} triggers {CutRumble.KNOCK_TRIGGER:F2},")
                + FormattableString.Invariant(
                $" fall L {fallLeft:F2} R {fallRight:F2} over {fallSeconds:F2} s")
                + (_cinematic.Engaged ? ", the drop cinematic has the lens" : ""));
        }

        /// <summary>
        /// A rainbow ball's impact (#1273), on its own landing: a burst of rainbow plasma where it landed
        /// (<see cref="Blasts.Prism"/>, the blasts' third style, with its light on the balls round it) and a heave of the
        /// camera, both growing with what the landing let go. A rainbow ball that completed nothing still bursts, small:
        /// the landing is the event. Its sound was given where the landing's note would have been; nothing here is a rule.
        /// </summary>
        private void StagePrismImpact(BallLanding landing)
        {
            float size = PrismBeats.Size(landing.Released.Total);

            _blasts.Prism(landing.World, size);
            Camera.Shake.Rumble(PRISM_RUMBLE + PRISM_RUMBLE_GROWTH * size);

            //Testing only (cutshot=): the frames after this impact, counted from here as a cut's are
            _cutShotSeconds = 0f;
            _cutShotNext = 0;

            Console.WriteLine(FormattableString.Invariant(
                $"[prism] impact: landed as {landing.Type}, released {landing.Released.Total}, size {size:F2}")
                + (_cinematic.Engaged ? ", the drop cinematic has the lens" : ""));
        }

        //Testing only (cutshot=, #767): how far the clock has run since the last cutter struck or the last rainbow ball
        //landed (negative before any has) and how far down the schedule the frames have got
        private float _cutShotSeconds = -1f;
        private int _cutShotNext;

        /// <summary>
        /// Testing only (the <c>cutshot=</c> argument, #767): saves the frame whose time since the strike (a cutter's, or a
        /// rainbow ball's impact, #1273) has reached the next entry, one a frame.
        /// </summary>
        private void StepCutShots(float elapsed)
        {
            if (_cutShotSeconds < 0f || _test.CutShotSeconds == null) return;

            _cutShotSeconds += elapsed;

            if (_cutShotNext >= _test.CutShotSeconds.Count || _cutShotSeconds < _test.CutShotSeconds[_cutShotNext]) return;

            _cutShotNext++;
            Game.RequestScreenshot();
            Console.WriteLine(FormattableString.Invariant($"[cutshot] +{_cutShotSeconds:F3} s after the strike"));
        }

        /// <summary>
        /// Testing only (the <c>detonate=</c> argument, #389): whether a scheduled detonation has come due on the
        /// wall clock — <c>shot=</c>'s clock, so the two can be written against each other — and consumes it if it
        /// has. One per call, so two falling due on one frame go off on two frames. The host's until #582; the
        /// schedule is <see cref="SessionTestOptions.DetonateSeconds"/> now and the cursor through it this screen's.
        /// </summary>
        private bool TryTakeForcedDetonation()
        {
            if (_detonateNext >= _test.DetonateSeconds.Count) return false;
            if (WallClock < _test.DetonateSeconds[_detonateNext]) return false;

            _detonateNext++;
            return true;
        }

        /// <summary>
        /// Testing only (the <c>detonate=</c> argument, #389): sets off one bomb of the level as if a shot had just
        /// landed beside it, and answers it the way <see cref="OnBallLanded"/> answers a real blast — the flash, the
        /// report and the rumble, the ripple, the census, the cinematic and the ends of the level — with no shot
        /// in it, so no landing thunk, no award and no streak.
        /// <para>
        /// <b>Which bomb:</b> the lowest one a shot could reach — standing, with an empty neighbour — walking up
        /// from the field's bottom level. The play camera looks up at a cluster's underside, and a blast on top of
        /// the cluster is one the lens cannot see.
        /// </para>
        /// </summary>
        internal void DetonateForTesting()
        {
            if (LevelDecided) return;

            StaticBall[,,] cells = _map.GetStaticBallsArray();
            XZLevel size = _map.GetStaticBallsArraySize();

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        if (cells[x, z, level] == null || cells[x, z, level].Kind != BallKind.Bomb) continue;

                        XZLevel bomb = new(x, z, level);
                        if (!HasEmptyNeighbour(cells, bomb, size)) continue;

                        _testArmed.Clear();
                        _testArmed.Add(bomb);

                        //Emptied here because DetonateBombs appends and never clears (#396: a landing's four
                        //removals share one list and the contact handler empties it once per landing).
                        _testDetonations.Clear();

                        BallsReleased released = BallsConstraintsBuilder.DetonateBombs(_testArmed, _physicsBalls, _map,
                            _world.Simulation, _fallingBalls, _testDetonations);

                        Console.WriteLine($"[detonate] bomb at ({x}, {z}, {level}): {_testDetonations.Count} went off,"
                            + $" {released}");

                        _blasts.SetOff(_testDetonations);
                        _ripple.StartAt(_physicsBalls, bomb);

                        RecountBallTypes();
                        if (AnyBallTypeAlive() && !FieldIsTallerThanFrame) Transmute();

                        TryBeginDropCinematic(released);
                        FeedTallColumn();
                        TransmuteAfterFeed();
                        CheckLevelCleared();
                        return;
                    }

            Console.WriteLine("[detonate] no bomb a shot could reach is left standing");
        }

        private static bool HasEmptyNeighbour(StaticBall[,,] cells, XZLevel cell, XZLevel size)
        {
            foreach (XZLevel neighbour in BallsMap.GetNeighboringCells(cell, size))
                if (cells[neighbour.X, neighbour.Z, neighbour.Level] == null) return true;

            return false;
        }

        /// <inheritdoc cref="DetonateForTesting"/>
        private readonly List<XZLevel> _testArmed = new(1);

        /// <inheritdoc cref="DetonateForTesting"/>
        private readonly List<Detonation> _testDetonations = new(Blasts.MAX_BLASTS);

        /// <summary>
        /// Hands the camera to <see cref="DropCinematic"/> if this shot cut enough loose to be worth
        /// watching. The subject is the balls that were just released: <c>ReleaseSameTypeCluster</c> appends
        /// them to <see cref="_fallingBalls"/> and so does the blast that may follow it, so they are that list's last
        /// <c>Total</c> entries at this instant and nothing else has run in between.
        /// <para>
        /// They are held by <b>body handle</b> rather than by index, because the kill plane removes them from
        /// the list one by one as they go. Bepu recycles a handle once its body is gone, which would let a
        /// later ball inherit a dead subject's identity — harmless here and only here, because nothing new is
        /// added to the simulation while a cinematic runs: the gun's controls are locked, so there is no shot
        /// to land and therefore no further release.
        /// </para>
        /// </summary>
        private void TryBeginDropCinematic(BallsReleased released)
        {
            //Total since #326: a blast's victims fall like everything else and the cinematic is about what the
            //player just watched come off the cluster, not about which rule took it.
            int total = released.Total;

            //THE SHOT THAT CLEARS THE LEVEL IS ALWAYS WORTH WATCHING, however little it drops (#424). Both bars
            //below are about a drop in the MIDDLE of a level — whether it is a spectacle, and whether it beats
            //what the player has already seen here — and neither describes the last shot, which is the one the
            //level was for: three balls are the whole ending when they are the last three. Asked here, before
            //CheckLevelCleared, on the very count that method reads, so the two cannot disagree about which shot
            //it was; and only when something fell, since a subject of nothing has no centre to frame.
            bool clearsLevel = total > 0 && _map.GetRemovableBallsCount() == 0;

            //Otherwise: big enough to be a spectacle at all - for this level's size, not only in balls (#615) - and bigger
            //than anything this level has already shown the player. The rule, its dials and why the second half cannot be
            //a fixed count are DropTrigger's (#719).
            bool worthWatching = DropTrigger.IsWorthWatching(total, clearsLevel, _run.InitialBallCount, _run.BiggestDrop);

            //Raised by every release, including the ones refused below: a collapse the player watched happen
            //has moved what "big" means here, whether or not the camera went with it.
            int previousBest = _run.BiggestDrop;
            if (total > _run.BiggestDrop) _run.BiggestDrop = total;

            if (!worthWatching) return;

            //Never over a camera takeover already running, and never over the end of a level: the result
            //screen is about to cover this one, and a camera move under it is a move nobody sees.
            //The glance at the barrel (#1292) is the one takeover that yields: it is let go below, once the drop is sure of the lens.
            if (_cinematic.Engaged || _chapterIntro.Engaged || _lineLoss.Engaged || _spareVolley.Engaged || LevelDecided) return;

            //And never if the player has turned it off (#290). Read HERE, where the takeover is decided, and
            //nowhere else: one already running is left to finish rather than cut off mid-swing. Everything
            //above it still runs — _run.BiggestDrop moves with the release either way, so a player who switches
            //the row back on mid-level is not handed a flourish for a collapse they have already beaten.
            if (!Game.IsDropCinematicEnabled) return;

            int first = _fallingBalls.Count - total;
            if (first < 0) return;

            _cinematicSubject.Clear();
            _dropFocus.Reset();

            for (int i = first; i < _fallingBalls.Count; i++)
            {
                BodyReference body = _fallingBalls[i].BallReference;

                _cinematicSubject.Add(body.Handle.Value);
                _dropFocus.Add(body.Handle.Value, body.Pose.Position.ToXna());
            }

            //The same focus every later frame reads (#616), so the shot opens on the point it will go on
            //following: a group released partly past the rim starts framed on its inner part, not on the mean
            //the first frame would then pull away from.
            if (!_dropFocus.TryResolve(out Vector3 centre)) return;

            _barrelGlance.Release();
            //The shot stands under the glass from its first frame (#1327), and over the lake it looks at (#1361)
            _cinematic.Begin(Game.Scene, centre, Camera.Position, total, _random, Game.SeaLevelY, GlassUnderside(), _water);

            //One line per cinematic, in the manner of the [level] and [score] lines: it is a rare event, not a
            //per-frame one, and the shot is rolled — so when one frames badly this is the only record of what
            //it actually chose. It carries the bar it beat as well, because "why did that one fire and not the
            //last one" is now a question about the level's history rather than about a constant.
            Console.WriteLine($"[cinematic] {total} balls ({released})"
                + (clearsLevel ? " cleared the level" : $" beat a best of {previousBest}")
                + $", from y={centre.Y:F1}, {_cinematic.Describe()}");
        }

        /// <summary>
        /// Hands the camera to <see cref="ChapterIntro"/> when the level just built is the first index of a
        /// <b>new</b> block this run of the program has not already toured (#267). Called from
        /// <see cref="BuildLevel"/>, after the field, the cannon and the game camera are all fit to it — the
        /// intro orbits the very point the ordinary camera is about to look at, so it needs that solve to
        /// have already run.
        /// <para>
        /// A set with no blocks at all (<see cref="LevelSet.HasBlocks"/> false) never reaches here:
        /// <see cref="LevelSet.BlockRange"/>'s "an entry naming no block is its own run of one" fallback would
        /// otherwise call every single level the first index of its own block and open an intro on every one
        /// of them — the same trap the block-complete milestone (#184) is gated against for the same reason.
        /// </para>
        /// </summary>
        private void TryBeginChapterIntro()
        {
            //Asked once, and spent here whether or not this level can tour, so a retry, the next level or the picker after a
            //Continue plays none (RequestWelcomeTour)
            bool welcome = _welcomeTourRequested;
            _welcomeTourRequested = false;

            LevelSet set = Game.LevelSet;
            if (set == null || !set.HasBlocks) return;

            set.BlockRange(_run.Index, out int first, out _);

            //A Continue tours whatever the level's place in its chapter and whether or not the chapter has been seen, and
            //counts as the chapter's opening seen
            if (welcome)
            {
                //The benchmark's play (#1018) marks nothing seen: the player's own first visit still opens on it
                if (!_run.Benchmark) _chapterIntroShown.Add(first);
            }
            else
            {
                if (first != _run.Index) return;

                //Add answers false when the key is already in the set — one call is both the test and the record,
                //so there is no window between asking and marking where a re-entrant BuildLevel could see stale
                //state. Never removed: a fresh launch of the program is the only thing that shows a chapter's
                //opening twice, and that is the point (see the field's own remarks).
                if (!_chapterIntroShown.Add(first)) return;
            }

            Vector3 centre = new(_cannon.OrbitCenter.X, _gameCameraTargetY, _cannon.OrbitCenter.Z);

            //The ordinary gameplay pose, verbatim: the tour's last key is it, so the flight lands where the
            //player is handed the camera and the blend-out is a nudge between identical poses.
            Vector3 gamePosition = GameCameraPositionAt(_gameCameraDistance);
            _chapterIntro.Begin(centre, _gameCameraDistance, GAME_FOV,
                gamePosition, centre, Game.SceneViewpointAt, _random,
                Game.IntroPrologue(GAME_FOV, _random, gamePosition, centre));

            //One line per intro, in the manner of [cinematic]: a rare event — once a chapter, seven times over
            //the whole campaign — and the shot is rolled, so this is the only record of what it actually chose.
            Console.WriteLine($"[intro] {(set.IsExtra(_run.Index) ? "Extras block" : "block")} '{set.BlockName(_run.Index)}'"
                + $" ({set.BlockNumberInPart(_run.Index)}/{set.BlockCountInPart(_run.Index)}), "
                + (_run.Benchmark ? "for the benchmark, " : welcome ? "on Continue, " : "") + _chapterIntro.Describe());
        }

        /// <summary>
        /// Asks the next <see cref="BuildLevel"/> for the scene's whole intro whatever the level (#870), as the main menu's
        /// Continue does. The owner: a player continuing from the menu has probably not played for a while and needs a moment
        /// to settle, so the same prologue a new chapter opens with, skippable, even mid-chapter and even when the chapter's
        /// opening was shown this launch. Never on a resume from the pause page, which keeps its standing session exactly as
        /// it was, nor the picker, the next level or a retry.
        /// </summary>
        internal void RequestWelcomeTour() => _welcomeTourRequested = true;

        /// <summary>
        /// Where the cinematic should look now: <see cref="DropFocus"/> over the released balls the kill plane
        /// has not taken yet — the ones in the drain first, strays past the rim only when nothing is in it
        /// (#616). False once there is nothing left to film, which is what ends the cinematic.
        /// </summary>
        private bool TryGetDropCentre(out Vector3 centre)
        {
            centre = Vector3.Zero;

            if (_cinematicSubject.Count == 0) return false;

            _dropFocus.BeginFrame();

            for (int i = 0; i < _fallingBalls.Count; i++)
            {
                PhysicsBall ball = _fallingBalls[i];
                int handle = ball.BallReference.Handle.Value;
                if (!_cinematicSubject.Contains(handle)) continue;

                //The pose the frame DRAWS, not the raw body: the bodies advance in whole fixed steps, not every
                //frame, and a camera fed the raw staircase inherits it — the balls' half of #293 fixed,
                //the lens would still judder off this very read.
                ball.InterpolatedPose(_renderAlpha, out System.Numerics.Vector3 position, out _);

                _dropFocus.Add(handle, position.ToXna());
            }

            return _dropFocus.TryResolve(out centre);
        }

        /// <summary>
        /// A shot is over without having landed. The streak breaks — unless the level is already over, in
        /// which case there is no streak to break: the figures the result page shows were taken off the
        /// keeper when the level ended, and the simulation running under that page (#241) can still spend a
        /// shot against the stone or drop one past the kill plane. See <see cref="LevelOver"/>.
        /// </summary>
        private void OnShotSpent()
        {
            if (LevelOver) return;

            int streakBefore = _hud.StreakShown(_run.Score);
            _run.Score.Missed();
            if (_shotCode.Record(false)) CelebrateShotCode();
            LogResolution("missed");

            //A MISS TICKS THE INFECTION TOO (#331), and the issue asks for that ruling to be stated rather
            //than fallen into. Two arguments and they agree. The first is the game's own precedent: the
            //ceiling descends on `ShotsFired % ceilingStep`, i.e. on shots FIRED, so the level's other
            //per-shot pressure has always counted misses and a player has never been able to buy a free turn
            //by missing. The second is #331's own: if a miss were free, a player who is stuck can stall for
            //ever, and an infection that can be waited out is not a threat.
            //
            //⚠ What is deliberately NOT done is ticking it when the shot is FIRED, which is where the ceiling
            //counts and which would be the tidier-looking place. A shot is in the air for about a tenth of a
            //second; a tick at the muzzle could turn the ball the player was aiming at into stone while their
            //shot was crossing the arena, so the shot they committed to becomes the wrong shot after they
            //committed. That is exactly the kind of intermittent unfairness that gets blamed on the physics.
            //So the tick is on the shot RESOLVING, and a miss resolves here.
            //
            //And a tick that hardened anything changed the field exactly as a landing does, so it is answered
            //the way the landing answers its own tick (#564): the census, the barrel's dead colours and the
            //clear test. Without them a miss that turned the last matchable ball to stone left a level that
            //never ended on an unlimited budget, and on a budgeted one went on loading a colour that was gone.
            if (TickInfection())
            {
                RecountBallTypes();
                if (AnyBallTypeAlive()) Transmute();
                CheckLevelCleared();
            }

            //Last, after anything that can decide the level, as the landing's own break is (#845)
            AnswerLostStreak(streakBefore);
            OfferAimHint(scored: false);
        }

        /// <summary>
        /// A shot has just resolved (#1012), <paramref name="scored"/> or not: once <see cref="PreciseAimHint.MISSES_IN_A_ROW"/>
        /// shots in a row fired outside precise aim have dropped nothing, the hint's card is put up - on any level the
        /// tutorial arms it, as often as it is due, never with the Tutorial row off or the level decided. Called by both
        /// doors a shot resolves through, after the streak's break.
        /// </summary>
        private void OfferAimHint(bool scored)
        {
            int misses = _aimHint.MissesInARow + 1;

            if (!_aimHint.NoteShotResolved(scored) || LevelDecided || !Game.IsTutorialEnabled
                || !_tutorial.Trigger(Tutorial.Lesson.AimHint)) return;

            _aimHint.NoteShown();

            //A rare event, a handful a level at most
            Console.WriteLine(FormattableString.Invariant(
                $"[aimhint] shown at {WallClock:F2} s: {misses} shots in a row outside precise aim dropped nothing"));
        }

        /// <summary>
        /// One frame of the precise-aim hint's clock (#1332, <see cref="PreciseAimHint.NoteFrame"/>): once the player has spent more
        /// than <see cref="PreciseAimHint.OUTSIDE_SECONDS"/> of play outside the lean, from the level's first shot, the hint's card is put
        /// up, as the misses' door puts it up. The clock counts only while the card could come and the lean could be taken: the
        /// Tutorial row on, the hint armed on this level (so never before the lean's own card, and never in the benchmark's play), no
        /// card up or queued, the "fire" chip down (#925: one nudge at a time, and firing is the more basic one), no camera takeover
        /// or tour holding the release, the level undecided. A pause and the result page cover this screen, so it is not updated
        /// under them. On the frame's own seconds, real time (#1046).
        /// </summary>
        private void StepAimHintClock(float elapsed)
        {
            bool leaned = _preciseAim.Blend >= PreciseAimHint.LEANED_BLEND;
            bool counting = Game.IsTutorialEnabled && _tutorial.IsArmed(Tutorial.Lesson.AimHint) && !_tutorial.CardStands
                && !_fireHint.Showing && !CameraTakeoverEngaged && !_releasePending && !LevelDecided;

            if (!_aimHint.NoteFrame(elapsed, leaned, counting) || !_tutorial.Trigger(Tutorial.Lesson.AimHint)) return;

            float outside = _aimHint.SecondsOutside;
            _aimHint.NoteShown();

            //A rare event, one in ten seconds at the very most
            Console.WriteLine(FormattableString.Invariant(
                $"[aimhint] shown at {WallClock:F2} s: {outside:F1} s of play outside precise aim"));
        }

        /// <summary>
        /// Fires the dead weight's card (#1023) on the first released ball that wears the mark in full: an ordinary ball whose
        /// <c>DeadWeight</c> has eased up to 1, so it has stood still above the field's floor for the mark's hold and its
        /// fade (<c>ClusterCollector</c>, on the draw clock), and the map shows it as the card will. Only an ordinary ball:
        /// a special kind keeps its own look when it comes to rest (<c>BallRenderSet.Route</c> dithers the ordinary ones), so
        /// it is not the ball the card explains. Nor one that has begun its last dissolve (#1191, <c>PhysicsBall.Vanish</c>):
        /// the map no longer shows it as the card does, and it is gone within a second, so the card waits for a ball the
        /// player can still find. The card's ball is drawn in its colour. Asked every frame, and the walk over
        /// the released balls is paid only while the card is armed, which is until a player has been taught it; never with
        /// the Tutorial row off (it stays armed) or on a decided level.
        /// </summary>
        private void OfferDeadWeightCard()
        {
            if (LevelDecided || !Game.IsTutorialEnabled || !_tutorial.IsArmed(Tutorial.Lesson.DeadWeight)) return;

            for (int i = 0; i < _fallingBalls.Count; i++)
            {
                PhysicsBall ball = _fallingBalls[i];
                if (ball.Kind != BallKind.Normal || ball.DeadWeight < 1f || ball.Vanish > 0f) continue;

                _tutorial.NoteDeadWeight(ball.Type);

                //Once a player: a card cut short before it was read out comes back on a later level, and the tutorial argument fires it once a run
                Console.WriteLine(FormattableString.Invariant($"[deadweight] card fired at {WallClock:F2} s by a {ball.Type} ball"));
                return;
            }
        }

        /// <summary>
        /// A shot has just resolved without scoring, and the streak the readout showed was <paramref name="lost"/> (#845).
        /// Above ×1 that is a break, and the player is told (the badge cracks and shatters, "×5 lost", the falling run)
        /// unless the level is decided or its last shot is spent: there the break would play over the result, so the badge
        /// simply goes (<see cref="StreakCues.BreakIsTold"/>). Called by both doors a shot resolves through without scoring,
        /// <see cref="OnShotSpent"/> and <see cref="OnBallLanded"/>, each at its very end.
        /// </summary>
        private void AnswerLostStreak(int lost)
        {
            if (lost <= 1) return;

            bool told = StreakCues.BreakIsTold(lost, LevelDecided, _run.Score.OutOfShots);

            //A rare-event line for a run that logs its shots: when a break was told, on shot='s clock, which is what a
            //capture of it is scheduled against
            if (_test.LogShots)
                Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"[streak] x{lost} lost at {WallClock:F2} s, ") + (told ? "told" : "not told: the level is decided or out of shots"));

            if (!told)
            {
                _hud.EndStreakQuietly();
                return;
            }

            _hud.BreakStreak(lost);
            Game.Audio.PlayStreakBreak(lost);
        }

        /// <summary>
        /// One tick of the infection (#331): every sick ball infects a healthy neighbour and hardens into a
        /// rock. Called from exactly two places, which between them are every way a shot can resolve — a
        /// landing (<see cref="OnBallLanded"/>) and a miss (<see cref="OnShotSpent"/>).
        /// <para>
        /// <b>⚠ ITS POSITION IN THE LANDING'S SEQUENCE IS LOAD-BEARING AND IS THE HARD PART OF THIS KIND.</b>
        /// It runs <b>after the release and before the census</b>. After the release, because the group the
        /// player just completed is theirs — a tick that hardened one of its balls first would take a shot the
        /// player had already earned, and it would do so invisibly. Before the census, because everything
        /// derived from the census reads it in the same frame: which colours may be loaded, whether the level
        /// is cleared, whether it is lost. Tick after the census and all three are <i>one shot stale</i> — a
        /// colour goes on being loaded after the last ball of it turned to stone, and the clear test misses
        /// the frame the field actually emptied. That bug is intermittent, it looks like a physics glitch, and
        /// #331 names it in advance.
        /// </para>
        /// <para>
        /// <b>Not once the level is decided</b>, on <c>RecountBallTypes</c>'s own gate and for its reason: a
        /// shot fired before the field emptied can still resolve after it (#177/#241), and a field that has
        /// already been won or lost must not go on rotting behind the result page.
        /// </para>
        /// <para>
        /// A tick that hardens the last removable ball <b>clears the level</b>, and that is #324's already
        /// shipped rule rather than a new one: a field of nothing but stone is a field with nothing left a shot
        /// can reach, so <see cref="CheckLevelCleared"/> cuts it loose and drops it for no score. #331 offers a
        /// second loss cause as an alternative and it is refused deliberately — the cost of ignoring an
        /// infection is already carried, and carried better, by the <i>score</i>: every ball turned to stone is
        /// a ball that pays nothing, so a player who lets it run finishes with a clear and one star. A second
        /// loss condition would say the same thing louder and would put a second door on the end of a level,
        /// which is the one place in this game where two doors have already cost the most (see
        /// <see cref="CheckLevelCleared"/> on the count both end tests read).
        /// </para>
        /// </summary>
        /// <returns>Whether any ball hardened — i.e. whether the field changed.</returns>
        private bool TickInfection()
        {
            if (LevelDecided) return false;

            int hardened = BallsConstraintsBuilder.SpreadInfection(_physicsBalls, _map, _infectedCells, _hardenedCells);
            if (hardened == 0) return false;

            //A rare-event line: a level with an infection in it says what it cost per shot, which is the one
            //number the balance of this kind lives or dies on and the one a screenshot cannot show.
            Console.WriteLine($"[infection] {_infectedCells.Count} spread, {hardened} hardened to stone");

            //The infection is the only thing in this game that can make the field WORSE while the player is
            //doing everything right, so it says so with the cluster's own voice rather than silently. The
            //ripple already means "something is travelling through the balls" and it is started from the cell
            //that changed — see ClusterRipple.StartAt.
            if (_infectedCells.Count > 0) _ripple.StartAt(_physicsBalls, _infectedCells[0]);

            return true;
        }

        /// <inheritdoc cref="TickInfection"/>
        private readonly List<XZLevel> _infectedCells = new(16);

        /// <inheritdoc cref="TickInfection"/>
        private readonly List<XZLevel> _hardenedCells = new(16);

        /// <summary>
        /// Has the field just been emptied of everything a shot can reach? That is the goal of a level.
        /// <para>
        /// <b>It asks for the matchable count and not for the ball count</b> (#323), and the difference is the
        /// whole of what a ball that no colour removes costs. Against <c>GetBallsCount</c> a level holding one
        /// rock is never cleared: the player runs out of things to shoot at, the field still has a ball in it,
        /// and the level simply does not end. The out-of-shots test in <see cref="CheckLevelLost"/> reads the
        /// same count for the same reason and would then declare that level lost instead — two conditions,
        /// one wrong number, opposite failures.
        /// </para>
        /// <para>
        /// What is left standing when the count reaches zero is dropped rather than left hanging over the
        /// celebration. <see cref="BallsConstraintsBuilder.ReleaseAllBalls"/> is exactly the right call and not
        /// a blunt one: by construction nothing matchable remains, so "everything" IS the rocks.
        /// </para>
        /// <para>
        /// Tested only here, on a landing, which is the one thing that can empty the field — and testing it
        /// anywhere else would be worse than redundant. Polling it per frame would declare a level authored
        /// with no balls won before the player had fired a shot, and would keep declaring it.
        /// </para>
        /// <para>
        /// The completion bonus is awarded <b>now</b> rather than when the level actually ends, so nothing
        /// happening during the pause below can eat the balls the player finished with. Since #177 no shot can
        /// be fired into that pause at all — <see cref="Shoot"/> refuses the moment the level is decided — so
        /// the two agree rather than this one carrying the whole weight. A shot still in flight at this moment
        /// is harmless to the count either way: it was spent when it left the barrel.
        /// </para>
        /// </summary>
        private void CheckLevelCleared()
        {
            if (LevelDecided || _map.GetRemovableBallsCount() > 0) return;

            //Cut the rocks loose so the field actually empties. They fall, drain and are culled through the
            //path every released ball already takes, and they score nothing: the player did not clear them,
            //they merely stopped having anything to hang from. Costs nothing on a level with no rocks in it —
            //the walk finds an empty map and releases zero.
            if (_map.GetBallsCount() > 0)
                BallsConstraintsBuilder.ReleaseAllBalls(_physicsBalls, _map, _world.Simulation, _fallingBalls);

            int bonus = _run.Score.AwardCompletionBonus();

            //And the time (#1045): what the play clock's seconds are worth now, the figure the HUD has been draining under the
            //score. The clock stood still under every drop camera (PlayClock), so the clearing shot's own drop costs nothing
            int timeBonus = _run.Score.AwardTimeBonus(_run.Seconds);

            //The beat, the frozen figures, the milestone and the whole celebration - see BeginClearedBeat
            EnterPhase(LevelPhase.ClearedBeat);

            //A cut's award still waiting out its severing is born now unless a drop cinematic has the lens (#767): its wait,
            //read and flight would not fit in the cleared beat
            _hud.BirthWaitingAwards(_cinematic.Engaged);

            //The time bonus thrown over the aim point first (#1045), as the unused balls' bonus is thrown, so the two big numbers
            //of a clear come one after the other: TIME BONUS at the clear, then the unused balls counted up once the lens is free.
            //Nothing past twice par, where the time was worth nothing
            if (timeBonus > 0) _hud.AddTimeBonus(timeBonus);

            //What the unused balls were worth (#846), said in words and now shown being earned (#881): once the drop cinematic has
            //let the lens go, the gun fires them off from a camera beside it and "12 UNUSED BALLS" counts up over the figure a ball
            //at a time, then flies into the score, which takes it on arrival (StepSpareVolley). The balls are the ones the keeper
            //recorded paying for, not ShotsRemaining, which a player firing into the emptied field moves. Nothing on a level with
            //no budget: no bonus. A bonus with no balls behind it (none recorded) is thrown as it always was
            int unused = _run.Score.UnusedShotsAwarded;
            if (bonus > 0 && unused > 0)
            {
                _volleyPending = true;
                _volleyBalls = unused;
                _volleyBonus = bonus;
                _hud.HoldBonusCount(bonus, unused);
            }
            else if (bonus > 0) _hud.AddBonus(bonus, unused);

            Console.WriteLine($"[level] Cleared '{LevelName(_run.Index)}' with {_run.Score.Score}"
                + $" (+{bonus} for {_run.Score.ShotsRemaining?.ToString() ?? "unlimited"} unused"
                + (_run.Score.ParSeconds is int par
                    ? FormattableString.Invariant($", +{timeBonus} time bonus for {_run.Seconds:0.0} s against a par of {par} s)")
                    : ", no par)")
                + $", {StarRating.Rate(_run.Score.Score, _run.InitialBallCount)} star(s)"
                //The milestone, on the line that already reports the clear. It is the only way a play-through
                //says whether the block fired, since the decision is invisible until the page arrives — and it
                //names the block either way, so a milestone that did NOT fire says which chapter is still open.
                + (Game.CampaignHasBlocks
                    ? $" [{(_run.OffTheBoards ? "Extras block" : "block")} {Game.LevelBlockNumber(_run.Index)}/{Game.LevelBlockCount(_run.Index)}"
                      + $" '{Game.LevelBlockName(_run.Index)}'{(_blockCompleted ? " COMPLETE" : string.Empty)}]"
                    : string.Empty));
        }

        /// <summary>
        /// <see cref="LevelPhase.ClearedBeat"/>'s entry work, run by <see cref="EnterPhase"/> the moment the field
        /// is found empty: the beat's countdown armed, the figures the score service is told frozen, whether this
        /// clear finishes a block or the campaign decided once, and the celebration started.
        /// </summary>
        private void BeginClearedBeat()
        {
            _clearedCountdown = LEVEL_CLEARED_BEAT;
            _clearedElapsed = 0f;

            //What the score service is told this clear took (#546), frozen now for LevelResult's reason: shots
            //fired into the emptied field during the beat cleared nothing
            _run.EndShots = _run.Score.ShotsFired;
            _run.EndSeconds = _run.Seconds;

            //WHETHER THIS CLEAR FINISHES A BLOCK, decided ONCE and here (#184). Here because the celebration
            //starts here and the result page arrives LEVEL_CLEARED_BEAT later, so a decision taken on the page
            //would reach the fireworks and the fanfare too late to change either. Once because all three have to
            //agree: a page that says a chapter is finished over an ordinary barrage and an ordinary fanfare is
            //three components disagreeing about what just happened.
            //
            //Asked before the record is written (that happens in ShowResultScreen), so it is "would this clear
            //complete it" rather than "is it complete" — and it is false on a replay of a block already finished,
            //which is an ordinary clear because that is what it is.
            _blockCompleted = Game.WouldCompleteBlock(_run.Index);

            //AND WHETHER IT FINISHES THE CAMPAIGN (#215), here for the identical reason and expressed once so
            //that the page cannot answer a different question from the confetti. "Complete" only when there
            //actually was a campaign — a set of more than one level cleared to its end — because a single-level
            //set is just a level cleared, and calling that the end of a campaign overstates it.
            //
            //⚠ IT ASKS EVERY LEVEL, exactly as the block above does (#347). This line read "the level just
            //cleared is the last entry of the set", which is cheap and knowable early and answers a different
            //question: unlocks are gated on a star TOTAL, so a player could bank their way to entry 105 with
            //earlier levels never played, clear it, and be told the campaign was complete. The reasoning that
            //defended the shortcut — "unlike the block, which has to look at every level of a run, this is the
            //last entry" — was the fault itself written down as an economy.
            _campaignCompleted = Game.WouldCompleteCampaign(_run.Index);

            //The party. Started here rather than when the result screen appears, so the first shells are
            //already climbing while the last of the cluster is still falling — the celebration overlaps the
            //moment it is celebrating instead of following it. It runs on the host, so it carries on over the
            //result screen and the released camera swings through it (see Fireworks).
            //
            //A scene that celebrates a win itself (SceneCatalog.CelebratesItself) waits for the lens instead: see StepSceneShow.
            //
            //A finished block takes a LONGER OPENING BARRAGE rather than a longer display: the density is already
            //at its maximum in the opening, and that is the part the player is watching — by the time it eases
            //off they are reading their score. See Fireworks.Celebrate's own remarks.
            _sceneShowPending = Game.SceneCelebratesItself;
            if (!_sceneShowPending) Celebrate(CELEBRATION_DELAY);

            //And the confetti, but only for the campaign's own ending (#215). This is the one beat that is not
            //a dial on the display: #184 had already established that a celebration is made to read as BIGGER
            //by lengthening its opening, and by the time a block completes that dial is at eight seconds of an
            //already-maximum density — there is nothing above it. So the last ending gets a different KIND of
            //thing rather than more of the same, and it runs alongside the fireworks rather than instead of
            //them. No delay of its own: the fanfare's opening statement is already protected by the display's,
            //and paper starting to fall is not a sound.
            if (_campaignCompleted) Game.Confetti?.Celebrate(CONFETTI_SECONDS);

            //And the theme goes, in a third of a second rather than at a cut (#1431, the owner: "it should be smooth"), so
            //the reports still land in silence: a bang competing with a four-to-the-floor kick is a bang nobody hears, and
            //the first of them waits CELEBRATION_DELAY, several times the fade.
            Game.Music?.EndTheme();

            //Over the end of it, at once, the fanfare — scaled by the score, so how big a win it was is audible before
            //the result screen has said a word. It is a separate instance from the theme, so the fade
            //above does not touch it. A finished block takes it at full intensity whatever the last level
            //scored, because the milestone is the chapter and not that level.
            Game.Music?.PlayVictory(_run.Score.Score, grand: _blockCompleted);
        }

        private void Celebrate(float delay) => Game.CelebrateWin(CELEBRATION_SECONDS, delay,
            _blockCompleted ? BLOCK_CELEBRATION_OPENING : 0f, grand: _blockCompleted);

        /// <summary>
        /// Begins the scene's own celebration (#1401) once the cleared beat's countdown is down to
        /// <see cref="SCENE_SHOW_LEAD"/>. Asked again of the scene that is drawn by then, so one changed from the pause menu
        /// meanwhile gets what it would have had.
        /// </summary>
        private void StepSceneShow()
        {
            if (!_sceneShowPending || _volleyPending || _clearedCountdown > SCENE_SHOW_LEAD) return;

            _sceneShowPending = false;
            Celebrate(0f);
        }

        /// <summary>
        /// Has the level been lost? The two pressures that lose it — a spent budget with the field uncleared, and
        /// the ceiling reaching the death line — are decided here, after the physics step, once every shot in
        /// flight has resolved. Either one alone loses; both are checked because either can be the one a last shot
        /// earned.
        /// </summary>
        /// <remarks>
        /// The spent budget is tested last — after a possible clear this same frame has run. The last ball of a
        /// budget may be the one that empties the field, and a loss called before <see cref="OnBallLanded"/> had
        /// its say would steal that win. So the budget only loses when nothing is in flight and the field is still
        /// standing. The ceiling, by contrast, does not wait on a landing at all — a descent can push a ball past
        /// the line between landings — but it is no longer decided on a single frame's pose either: every crossing has
        /// <c>CLUSTER_BELOW_LINE_GRACE</c> to be cut free in (#239, #1334), which is what stops a cluster that merely
        /// swings from ending a level it is nowhere near losing.
        /// </remarks>
        /// <param name="elapsed">
        /// REAL seconds this frame, the same figure the quality probe is fed — not the simulation's scaled step.
        /// A swing takes the time it takes whatever the world is doing, so the grace it is measured against has
        /// to be wall time.
        /// </param>
        /// <param name="mayLose">
        /// False while a drop cinematic runs: the walk and the floor alarm still evaluate on this frame's
        /// poses — the warning is the cluster's own geometry, not part of the spectacle the cinematic holds —
        /// but neither ending may be declared until the collapse the player earned has been seen.
        /// </param>
        private void CheckLevelLost(float elapsed, bool mayLose, bool heldStill)
        {
            //The walk first, even over a decided level: the net goes on cutting through a lost cluster for the loss's
            //beat, and the sparks are thrown where it does (#1354)
            WalkCluster(out float lowestBallY, out Vector3 lowestBallAt);

            //Already ending — a cleared countdown or a loss in flight. Testing further would re-trigger a loss
            //on top of a clear or a teardown already underway.
            if (LevelDecided) return;

            //Before the loss test, so the frame that loses also lights the net the loss was promised on —
            //the result screen then schedules its linger-and-fade.
            UpdateLaserWarning(lowestBallY);

            //And the net is heard where a ball swings into it (#669) — geometry, like the warning, so also under a
            //cinematic.
            UpdateLineTouch(lowestBallY, lowestBallAt);

            //A cinematic defers the endings, never the warning above: the walk already ran on this frame's
            //poses, and both losses will be re-asked the moment the cinematic lets go.
            if (!mayLose)
            {
                //Under a world held still (the glance at the barrel, #1358) the window stands where it was, and so does its
                //sound: silence there would read as the cluster cut free. Not under a takeover the world runs on through,
                //where the window is not asked and a cut-free cluster would keep its sound
                if (heldStill && _run.LineWatch.Cutting)
                    HoldLineDanger(_run.LineWatch.BelowLineSeconds / CLUSTER_BELOW_LINE_GRACE);

                return;
            }

            //The line's verdict (#239, #710, #1334): every crossing, deep or shallow, has the rescue window to be cut free
            //in, and the messages are built only on the frames a window opens, closes or loses - the walk above runs every
            //frame and formatting there would allocate on the gameplay path.
            if (_run.LineWatch.Update(lowestBallY, elapsed) == ClusterLineVerdict.HeldTooLong)
            {
                //The window is out and the gun is locked (Shoot asks WindowSpent), but a shot that left inside it is still
                //the player's: the verdict waits for it to land, as the spent budget's does, and the level goes on if it cut
                //the low part away. So no shot ever lands after the loss, which is what the owner met on Basket (#1334): a
                //shot in the air at the verdict landed under the loss's slowed beat and dropped what had lost. Waited for
                //LINE_SHOT_WAIT_SECONDS at most: a shot at the gun's speed lands or escapes the island (where it is decided
                //a miss, #1325) well inside it.
                if (AnyShotUndecided() && _run.LineWatch.BelowLineSeconds < CLUSTER_BELOW_LINE_GRACE + LINE_SHOT_WAIT_SECONDS)
                {
                    //Still heard cutting, at the window's end: the dead man's switch let go here would drop the net to silence
                    //for the wait and bring the loss's cut in after it
                    HoldLineDanger(1f);

                    if (!_run.LineWaitTold)
                    {
                        _run.LineWaitTold = true;
                        Console.WriteLine(FormattableString.Invariant($"[line] the window is out at {WallClock:F2} s with a shot in the air: the gun is locked and the verdict waits for it"));
                    }

                    return;
                }

                BeginLineLoss(lowestBallAt);
                LoseLevel(LevelFailure.ClusterReachedLine,
                    $"a ball at {lowestBallY:F2} <= {CEILING_DEATH_Y:F2} held for"
                    + $" {_run.LineWatch.BelowLineSeconds:F2} s (window {CLUSTER_BELOW_LINE_GRACE:F2} s)");
                return;
            }

            //The window running: the net is heard cutting into the cluster, higher as the window runs out, and stops the
            //moment it is cut free (ProceduralAudio.HoldLineCutting, a dead man's switch asked every frame)
            if (_run.LineWatch.Cutting)
            {
                HoldLineDanger(_run.LineWatch.BelowLineSeconds / CLUSTER_BELOW_LINE_GRACE);

                if (!_run.LineWindowTold)
                {
                    _run.LineWindowTold = true;
                    Console.WriteLine(FormattableString.Invariant(
                        $"[line] under the line at {WallClock:F2} s, at ({lowestBallAt.X:F1}, {lowestBallY:F2}, {lowestBallAt.Z:F1}): {CLUSTER_BELOW_LINE_GRACE:F1} s to cut it free"));
                }
            }
            else if (_run.LineWindowTold)
            {
                _run.LineWindowTold = false;
                _run.LineWaitTold = false;
                Console.WriteLine(FormattableString.Invariant($"[line] cut free at {WallClock:F2} s: the cluster is back above the line"));
            }

            //The budget spent with the field uncleared — but only once every shot has RESOLVED, so the last ball
            //fired has had its chance to clear. A ball still in flight could be that chance, and a loss called
            //beneath it would steal the win. "Resolved" is the load-bearing word: see AnyShotUndecided.
            //
            //"Uncleared" is the REMOVABLE count, the same one CheckLevelCleared reads and for the same reason
            //(#323): rocks left hanging are not a level unfinished, they are a level with rocks in it. A
            //transparent ball is on the other side of that line and counts (#325) — one shot beside it makes
            //it an ordinary ball, so a field of glass is a field with everything still to play for.
            if (_run.Score.OutOfShots && !AnyShotUndecided() && _map.GetRemovableBallsCount() > 0)
                LoseLevel(LevelFailure.OutOfBalls,
                    $"budget {LevelShotBudget(_run.Index)?.ToString() ?? "unlimited"}, fired {_run.Score.ShotsFired}"
                    + $", {_shotBalls.Count} spent ball(s) not yet culled");
        }

        /// <summary>
        /// Arms or stands down the floor alarm from the cluster's lowest live ball: on when
        /// <see cref="LASER_WARN_STEPS"/> more ceiling steps would push it past the death line — the very
        /// comparison <see cref="CheckLevelLost"/> loses on, three descents early — and off with a little
        /// hysteresis on the way back up. An empty field's <c>MaxValue</c> stands it down for free. The
        /// <c>lasers</c> command-line flag pins it on, so the net can be screenshotted without playing a
        /// level to the brink — the <c>celebrate</c> reasoning, for a session-owned effect.
        /// <para>
        /// Evaluated on every frame of a built session, drop cinematic included — the cinematic holds the
        /// level's <i>endings</i>, not this: the release that engages one is exactly the release that
        /// rescues a low cluster, and a warning frozen lit would outstay the danger by the whole shot.
        /// </para>
        /// </summary>
        private void UpdateLaserWarning(float lowestBallY)
        {
            float threshold = CEILING_DEATH_Y + LASER_WARN_STEPS * CeilingDescent.CEILING_DESCENT_PER_STEP;
            if (_laserGrid.Visible) threshold += LASER_WARN_HYSTERESIS;

            bool warn = _test.ForceLaserWarning || lowestBallY <= threshold;

            //The net coming ON is the tutorial's cue for its line lesson (#189) — the one moment there is
            //something to say it about — and never the pinned-on net of a `lasers` run, which is nobody playing
            if (warn && !_laserGrid.Visible && !_test.ForceLaserWarning) _tutorial.Trigger(Tutorial.Lesson.Line);

            //And the throw-away lesson's (#936): the net is on and the round in the bore has nowhere to score, so firing it
            //into empty space is the move - while there is a shot left to throw: the magazine keeps a round in the bore after
            //the budget is spent, and a card advising a ball nobody has would be a lie (the Prism's hint asks the same,
            //PrismIsTheCure). Asked only while the lesson is armed (Amphora, once its opening card has been read), and a
            //`lasers` run's pinned net counts - the other half of the condition is the field's, and that is how the moment
            //is photographed
            if (warn && _map != null && !_run.Score.OutOfShots && _tutorial.IsArmed(Tutorial.Lesson.ThrowAway)
                && Tutorial.ThrowAwayIsDue(netOn: true, boreCanScore: RoundCanScore(0)))
            {
                if (_test.LogShots) Console.WriteLine($"[tutorial] throw-away due: the net is on and {_magazine.Slot(0).Type} has nowhere to score");
                _tutorial.Trigger(Tutorial.Lesson.ThrowAway);
            }

            _laserGrid.SetVisible(warn, WorldClock);
        }

        //Where the net's opening reveal stands, for the one line a level's run log says of it: 0 not begun, 1 under way, 2 done
        private int _netRevealStage;
        private bool _lineBlinkWas;

        private const float POTATO_NET_CAP = 0.6f;

        //Testing only (revealshot=, #933): how far down the schedule the reveal's frames have got
        private int _revealShotNext;

        //Testing only (introshot=, #1109): how far down the schedule the chapter intro's frames have got
        private int _introShotNext;

        /// <summary>
        /// Shows the net to a player who is not in danger from it (#933), two ways, neither of them the alarm: the level's
        /// opening reveal (the emitters turn from rest to this field's aim and the net is lit for a moment, from the level the
        /// net's card is first taught on) and the blink while that card is up. Stepped on the frame's seconds, so a pause
        /// holds both; the reveal waits out the chapter's tour and any camera takeover and ends at the first shot
        /// (<see cref="NetReveal"/>). Tells the emitters where to stand and the grid what to burn at; the grid's own state, the
        /// trigger above and the contextual <c>line</c> card never see it.
        /// </summary>
        private void UpdateNetReveal(float elapsed)
        {
            if (LevelDecided) _netReveal.Skip();

            bool blinking = _tutorial.ShowsTheLine && !CameraTakeoverEngaged;
            bool held = _releasePending || CameraTakeoverEngaged;

            //Testing only (revealshot=): the clock is held at the next stated moment for the one frame that is saved there
            bool revealShot = false;
            if (_revealShotNext < _test.RevealShotSeconds.Count && !held && _netReveal.Running
                && _netReveal.Elapsed + elapsed >= _test.RevealShotSeconds[_revealShotNext])
            {
                _netReveal.Pin(_test.RevealShotSeconds[_revealShotNext++]);
                Game.RequestScreenshot();
                elapsed = 0f;
                revealShot = true;
            }

            _netReveal.Advance(elapsed, held, blinking);

            _emitters?.SetTurn(_netReveal.Swing);

            //What the saved frame shows, in numbers: the clock, the turn, the first housing's axis over the horizontal (90 at rest, the
            //aim's own at the end) and the light asked of the net and of the lenses
            if (revealShot)
            {
                float aimed = LaserEmitterRing.AxisTurned(0, _laserGrid.CornerX, _laserGrid.CornerZ, _laserGrid.PlaneY, _netReveal.Swing).Y;
                Console.WriteLine(FormattableString.Invariant(
                    $"[revealshot] +{_netReveal.Elapsed:F3} s of {NetReveal.TOTAL_SECONDS:F2}: turn {_netReveal.Swing:F3}, housing 0 at {MathHelper.ToDegrees(MathF.Asin(aimed)):F1} deg, net {_netReveal.Net:F2}, lens charge {_netReveal.Lamp:F2}"));
            }

            //The Potato path has no glare to carry a light over the alarm's own, and the beams stacked edge-on whiten there as it
            //nears 1: it is drawn at the level the alarm's pulse spends most of its time at, which is still red
            float net = _netReveal.Net;
            if (BS3DGame.PotatoPath) net = MathF.Min(net, POTATO_NET_CAP);
            _laserGrid.SetPreview(net, WorldClock);

            //The run log's lines: when the reveal began and ended, and when the card's blink did, on the clock shot= counts
            if (_netRevealStage == 0 && _netReveal.Running && _netReveal.Elapsed > 0f)
            {
                _netRevealStage = 1;
                Console.WriteLine(FormattableString.Invariant(
                    $"[net] reveal begins at {WallClock:F2} s: the housings turn over {NetReveal.SWING_SECONDS:F1} s, the net is lit until {NetReveal.TOTAL_SECONDS:F2} s"));
            }
            else if (_netRevealStage == 1 && !_netReveal.Running)
            {
                _netRevealStage = 2;
                Console.WriteLine(FormattableString.Invariant($"[net] reveal ends at {WallClock:F2} s"));
            }

            if (blinking != _lineBlinkWas)
            {
                _lineBlinkWas = blinking;
                Console.WriteLine(FormattableString.Invariant($"[net] blink {(blinking ? "up" : "down")} at {WallClock:F2} s with the net's card"));
            }
        }

        /// <summary>
        /// What the four lenses glow with: the net's own brightness, or the reveal's charge while the housings are still turning
        /// to it, whichever is more (#933) - so the glass and the light leaving it are one light, and the glass is lit before
        /// the light is.
        /// </summary>
        private float LensLight() => MathF.Max(_laserGrid.IntensityAt(WorldClock), _netReveal.Lamp);

        /// <summary>
        /// Sounds the net's touch (#669) on the frame the cluster's lowest ball reaches the line — the net hovers where
        /// a ball's surface meets it at exactly that centre height, so this is the frame the lasers start cutting into
        /// the ball — and re-arms it once the cluster's lowest ball is back above the line by <see cref="LINE_TOUCH_REARM"/>. The line forgives such
        /// a swing (#239), and until this it was silent: the only sound the lasers had was the loss's cut, so the owner
        /// heard them cut into the balls the first time — the loss — and never on the swings the line let go. A crossing
        /// that stays is then heard cutting for its whole rescue window (#1334, <c>ProceduralAudio.HoldLineCutting</c>).
        /// </summary>
        private void UpdateLineTouch(float lowestBallY, Vector3 lowestBallAt)
        {
            if (lowestBallY > CEILING_DEATH_Y + LINE_TOUCH_REARM)
            {
                _run.LineTouchArmed = true;
                return;
            }

            if (!_run.LineTouchArmed || lowestBallY > CEILING_DEATH_Y) return;

            _run.LineTouchArmed = false;
            Game.Audio.PlayLineTouch(lowestBallAt);
        }

        /// <summary>
        /// Whether any shot is still <b>undecided</b> — in flight, and so still able to reach the cluster and
        /// clear the field.
        /// <para>
        /// Deliberately not <c>_shotBalls.Count == 0</c>, which was the bug behind #66. That list holds shot
        /// <i>bodies</i>, and a ball is taken out of it only when it attaches or is culled — so a ball that
        /// comes to rest on the island's stone ring stays in it for the rest of the session, since the game does
        /// not sleep-cull (see <see cref="RemoveFallenBalls"/> for why not). One such ball parked there made the
        /// out-of-balls loss unreachable for ever: the HUD read 0 balls left and no result screen ever came up.
        /// It bit on the authored 30-shot level and not on a 3-shot test set, because the smaller the budget the
        /// less chance there is of a shot having settled on the stone by the time it runs out.
        /// </para>
        /// <para>
        /// The quantity wanted is already maintained. A ball stops being a contact listener at exactly the
        /// moment its shot resolves — on attaching, on touching anything static or kinematic, or on being culled
        /// — and <see cref="Shoot"/> is the only place anything is ever registered, so every listener is a shot
        /// still in the air. A counter of its own would be a fourth place to keep in step with those three.
        /// </para>
        /// </summary>
        private bool AnyShotUndecided()
        {
            //An indexed walk over at most a handful of balls, like the handler's own FindShotBall, and IsListener
            //is a set lookup — this runs per frame, so neither LINQ nor an allocation belongs here.
            for (int i = 0; i < _shotBalls.Count; i++)
            {
                BodyReference body = _shotBalls[i].BallReference;

                //Awake as well as listening, which closes the one case the listener flag alone does not: a ball
                //that comes to rest supported by another LOOSE shot ball has touched nothing static or kinematic
                //and never attached, so nothing ever unregistered it (the handler returns without unregistering
                //when the other body is neither structure nor ceiling) — yet a sleeping ball is plainly not
                //going to reach the cluster. A ball in flight is always awake, so this can never hide a live shot.
                if (_world.Events.IsListener(body.CollidableReference) && body.Awake) return true;
            }

            return false;
        }

        /// <summary>
        /// What else has the player's attention, or would make the "fire" chip untrue (#925): while any of it holds the chip is
        /// taken down and its count of idle seconds stays at zero. A pause or the result page never get here: this screen is
        /// covered and not updated. The Tutorial row off is an off switch for the hint too.
        /// </summary>
        private FireHint.Distractions FireHintDistractions() => new()
        {
            TutorialOff = !Game.IsTutorialEnabled,
            LevelDecided = LevelDecided,
            CameraTakeover = CameraTakeoverEngaged,
            ReleaseWaiting = _releasePending,
            CardStands = _tutorial.CardStands,
            CeilingAlarm = _ceilingDescent.Moving || _ceilingDescent.Flash > 0.01f,
            FloorAlarm = _laserGrid.Visible,
            ShotInAir = AnyShotUndecided()
        };

        /// <summary>
        /// One frame of the warning at the last three shots (#1292): what it waits for is read here, and on the frame it is given
        /// its five parts go together: the toast, the strikes the keyboard flashes by (<see cref="FillKeyLights"/>), the sound, the
        /// pad's buzz and the camera's glance at the barrel. The glance is the Drop camera row's too: a player who has turned that
        /// off has said the lens is theirs.
        /// </summary>
        private void StepLastShots(float elapsed)
        {
            bool speaking = AnyShotUndecided() || _ceilingDescent.Moving || _hud.StreakLostStands;

            if (_lastShots.Update(elapsed, _run.Score.ShotsRemaining, CameraTakeoverEngaged || _releasePending, speaking, LevelDecided))
            {
                bool glance = Game.IsDropCinematicEnabled && !_test.NoBarrelGlance;
                if (glance)
                {
                    //The middle of the balls that are left in the tube: the front one sits at the muzzle's end of it
                    Vector3 aim = _cannon.AimDirection;
                    Vector3 front = _cannon.MuzzlePosition(Game.CannonRig.PivotToFrontBall);
                    _barrelGlance.Begin(front - aim * ((MagazineBallsShown - 1) * Constants.HALF * Magazine.SPACING), aim);
                }

                Game.Audio.PlayLastShots();
                Game.Rumble.Kick(LAST_SHOTS_RUMBLE_LEFT, LAST_SHOTS_RUMBLE_RIGHT, LAST_SHOTS_RUMBLE_SECONDS);

                //One line a level, with its parts: a report that "nothing warned me" can be checked against it
                Console.WriteLine(FormattableString.Invariant(
                    $"[lastshots] {_lastShots.Caption} at {WallClock:F2} s: the toast, the sound, the keyboard's flashes, the pad's buzz")
                    + (glance ? " and the glance at the barrel" : ", no glance"));
            }

            _hud.SetLastShots(_lastShots.Presence, _lastShots.Age, _lastShots.Caption);
        }

        /// <summary>
        /// The ceiling plate's underside, where a step already sliding will leave it (no step begins under a takeover): what the
        /// drop cinematic and the line loss keep their lens under (#1327).
        /// </summary>
        private float GlassUnderside() => MathF.Min(_ceilingDescent.Y, _ceilingDescent.TargetY) - CeilingPlate.THICKNESS * Constants.HALF;

        /// <summary>
        /// The cluster's one walk a frame. Live poses are in <c>_physicsBalls</c> (the lattice in <c>_map</c> holds cells, not
        /// bodies); the loop mirrors the draw's own walk over the structure (ClusterCollector), including the null check for
        /// cells a release has emptied. It tracks the minimum rather than stopping at the first offender, because the floor
        /// alarm wants the cluster's true lowest point on every frame, not only the losing one, and <b>where</b> it is
        /// (#434). And it notes every ball the floor's net goes through (<see cref="_netCrossings"/>, #1354): same walk, no
        /// second scan.
        /// </summary>
        private void WalkCluster(out float lowestBallY, out Vector3 lowestBallAt)
        {
            XZLevel size = XZLevel.FromArray(_physicsBalls);
            lowestBallY = float.MaxValue;
            lowestBallAt = Vector3.Zero;
            ForgetNetCrossings();

            //A ball the net goes through: its centre within a radius of the plane, which is the ball the beams cut
            float netY = _laserGrid.PlaneY, reach = BallsConstraintsBuilder.BALL_RADIUS;

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        PhysicsBall ball = _physicsBalls[x, z, level];
                        if (ball == null) continue;

                        System.Numerics.Vector3 at = ball.BallReference.Pose.Position;
                        if (at.Y < lowestBallY)
                        {
                            lowestBallY = at.Y;
                            lowestBallAt = at.ToXna();
                        }

                        if (MathF.Abs(at.Y - netY) < reach)
                        {
                            //An even sample over a sheet wider than the list, not its first rows (review pass 25, #400)
                            Vector3 cut = at.ToXna();
                            _netCrossingSum += cut;
                            int slot = EvenSample.Slot(++_netCrossingsSeen, _netCrossings.Length);
                            if (slot >= 0) _netCrossings[slot] = cut;
                        }
                    }

            _netCrossingCount = Math.Min(_netCrossingsSeen, _netCrossings.Length);
        }

        /// <summary>No ball in the net: the list, its count and the sum of them all, emptied together.</summary>
        private void ForgetNetCrossings()
        {
            _netCrossingCount = _netCrossingsSeen = 0;
            _netCrossingSum = Vector3.Zero;
        }

        /// <summary>
        /// Where the cluster goes through the net, on the net's plane (#1354): under the middle of the balls it is cutting, or
        /// under <paramref name="lowest"/> when it cuts none (a loss staged over a cluster that hangs above the line). What the
        /// loss's lens keeps in its frame and its sound is placed at.
        /// </summary>
        private Vector3 NetCrossingPoint(Vector3 lowest)
        {
            //The middle of them all, not of the sample: the sum is taken over every ball the walk found in the net
            Vector3 under = _netCrossingsSeen > 0 ? _netCrossingSum / _netCrossingsSeen : lowest;
            return new Vector3(under.X, _laserGrid.PlaneY, under.Z);
        }

        /// <summary>
        /// The rescue window is running this frame (#1334), <paramref name="spent"/> of it gone: the net is heard cutting
        /// (<c>ProceduralAudio.HoldLineCutting</c>) and the frame's and the keyboard's edges swell red (<see cref="LineAlarm"/>,
        /// #1357). Both are dead man's switches asked every frame, so the two stand on exactly the same frames and go together the
        /// moment the cluster is cut free.
        /// </summary>
        private void HoldLineDanger(float spent)
        {
            Game.Audio.HoldLineCutting(spent);
            _lineAlarmHeld = true;
        }

        /// <summary>
        /// The net's other colours this frame (#1355): blue round every released ball falling through it (and the whole net,
        /// when the red does not light it), hotter round every ball of the cluster it cuts (<see cref="_netCrossings"/>, the
        /// frame's walk). Worked out by <see cref="LaserNetSpots"/> and handed to the net, which draws them; nothing in the
        /// rules reads them.
        /// </summary>
        private void UpdateNetSpots()
        {
            _netSpots.Begin(_laserGrid.PlaneY, _laserGrid.CornerX, _laserGrid.CornerZ);
            for (int i = 0; i < _fallingBalls.Count; i++) _netSpots.AddFalling(_fallingBalls[i].BallReference.Pose.Position.ToXna());
            _netSpots.End(_netCrossings.AsSpan(0, _netCrossingCount), _laserGrid.IntensityAt(WorldClock));

            _laserGrid.SetSpots(_netSpots);
        }

        /// <summary>The cluster's lowest live ball, for <see cref="StepLineLoss"/>'s staged loss. False on an empty field.</summary>
        private bool TryGetLowestBall(out Vector3 lowest)
        {
            lowest = Vector3.Zero;
            if (_physicsBalls == null) return false;

            XZLevel size = XZLevel.FromArray(_physicsBalls);
            float lowestY = float.MaxValue;

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        PhysicsBall ball = _physicsBalls[x, z, level];
                        if (ball == null) continue;

                        System.Numerics.Vector3 at = ball.BallReference.Pose.Position;
                        if (at.Y >= lowestY) continue;

                        lowestY = at.Y;
                        lowest = at.ToXna();
                    }

            return lowestY < float.MaxValue;
        }

        /// <summary>
        /// Hands the camera to the line's own cinematic and lights the net (#434) — called on the frame the
        /// cluster crosses, BEFORE <see cref="LoseLevel"/>, because that method asks whether this is running
        /// to decide whether the ending may go up yet.
        /// </summary>
        private void BeginLineLoss(Vector3 lowest)
        {
            //LoseLevel's own gate, so the flight and the loss it holds back cannot come apart
            if (LevelDecided) return;

            //A filming run's own hold at the crossing (linelosshold=, #1178): the result page then waits that long
            if (Game.LineLossHold > 0f) _lineLoss.HoldSeconds = Game.LineLossHold;

            //The net where the cluster goes through it, and the lowest ball, however deep it hangs: both in the frame (#1354)
            Vector3 crossing = NetCrossingPoint(lowest);
            _lineLoss.Begin(crossing, lowest, Camera.Position,
                new Vector3(_cannon.OrbitCenter.X, crossing.Y, _cannon.OrbitCenter.Z), GAME_FOV, GlassUnderside());

            //The net stops warning and starts cutting. Its own clock is the world's (WorldClock), like everything else
            //it does, so the flare slows with the beat (#1330).
            _laserGrid.Flare(WorldClock);

            //Its sparks are already flying from every ball it is cutting, and go on through the beat (#1354, LineSparks)

            //And is heard cutting, from the crossing point the lens is flying to (#434)
            Game.Audio.PlayLineLoss(crossing);

            //And felt (#378): the heavy motor's long fall under the buzz's short one
            Game.Rumble.Kick(LINE_LOSS_RUMBLE_LEFT, 0f, LINE_LOSS_RUMBLE_LEFT_SECONDS);
            Game.Rumble.Kick(0f, LINE_LOSS_RUMBLE_RIGHT, LINE_LOSS_RUMBLE_RIGHT_SECONDS);

            Console.WriteLine($"[lineloss] {_lineLoss.Describe()}");
        }

        /// <summary>
        /// Steps the line's cinematic and puts the ending up when its beat is over. Called every frame from
        /// the session's update: the cinematic is the only thing running between the crossing and the result
        /// page, so nothing else can be trusted to end it.
        /// </summary>
        private void StepLineLoss(float elapsed)
        {
            _run.LineLossClock += elapsed;

            //The staged one (#434's testing lever): the same two calls the real crossing makes, on a clock,
            //because a real line loss cannot be reached from a script. It aims at the cluster's own lowest
            //ball, so what is photographed is a real crossing point and not an invented one.
            if (_test.StagedLineLossSeconds > 0f && !LevelDecided
                && _run.LineLossClock >= _test.StagedLineLossSeconds && TryGetLowestBall(out Vector3 staged))
            {
                BeginLineLoss(staged);
                LoseLevel(LevelFailure.ClusterReachedLine, "staged by the lineloss argument");
            }

            if (!_lineLoss.Engaged) return;

            _lineLoss.Update(elapsed);

            //The sound dragged down with the world (#1330): the cut under its own pitch and the dying theme under its tape's,
            //exactly as deep as the world is slowed, and back to 0 as the beat ends or is skipped. A skipped beat leaves the
            //theme at the pitch it was dragged to: what is left of it goes in GameMusic.EndTheme's short fade, and the depth
            //falling to 0 at once would jerk it back up in the middle of that (#1431)
            float depth = _lineLoss.Depth;
            Game.Audio.SlowLineLoss(-LINE_LOSS_CUT_DROP * depth);
            if (!_lineLoss.HoldExpired) Game.Music?.SetTapeDrop(-LINE_LOSS_THEME_DROP * depth);

            //Once: the phase leaves LossHold here, and the flight's release is that exit's work (EnterPhase)
            if (!_lineLoss.HoldExpired || _phase != LevelPhase.LossHold) return;

            Console.WriteLine(FormattableString.Invariant(
                $"[lineloss] the page after {_lineLoss.Age:F2} s, the world having lived {_lineLoss.WorldAt(_lineLoss.Age):F2} s of it"));
            EnterPhase(LevelPhase.Over);
        }

        /// <summary>
        /// Ends the level as a loss for the stated reason. It does <b>not</b> tear the session down here — a loss
        /// can be reached from the middle of <see cref="Update"/> (a shot that spends the budget, a frame that
        /// slides the ceiling past the line), and rebuilding mid-frame would leave the rest of the frame running
        /// against a simulation that no longer exists. Instead it sets the outcome and hands the player the result
        /// screen, whose Retry button does the real reload — the same screen a cleared level lands on.
        /// </summary>
        /// <param name="diagnostic">
        /// The figures behind the loss. <b>Logged and never shown</b>: what a player needs is which limit ran
        /// out, and a world-space Y against a death line tells them nothing they can act on.
        /// </param>
        private void LoseLevel(LevelFailure failure, string diagnostic)
        {
            //Once only: a descent and a budget can reach their lines on the same frame, and a loss in flight
            //must not stack a second screen onto the first. And never on top of a clear: every caller already
            //asks LevelDecided, and EnterPhase would refuse the transition anyway.
            if (LevelDecided) return;

            Console.WriteLine($"[level] Lost '{LevelName(_run.Index)}': {failure} ({diagnostic}), score {_run.Score.Score}");

            _pendingFailure = failure;

            //What the score service is told this attempt took (#716), frozen at the loss as a clear's are at the clear:
            //the line's loss holds its page back for a staged flight, and the world runs on under it
            _run.EndShots = _run.Score.ShotsFired;
            _run.EndSeconds = _run.Seconds;

            //⚠ THE LINE'S LOSS HOLDS THE ENDING BACK (#434). Every other ending goes up now; this one waits
            //while the camera flies at the point the cluster crossed and the net flares behind it. Until this
            //the loss went straight from the crossing frame to a page of numbers, and the owner's report was
            //that there was no way to see what had happened or why. StepLineLoss shows it when the beat ends.
            EnterPhase(_lineLoss.Engaged ? LevelPhase.LossHold : LevelPhase.Over);
        }

        /// <summary>
        /// The one door between the level's phases (#582): refuses a transition <see cref="LevelPhases.CanEnter"/>
        /// does not allow, then does the work of leaving the old phase and entering the new one. Every phase change
        /// in the level goes through here and nothing else writes <see cref="_phase"/>, so the gates the rest of the
        /// session asks (<see cref="LevelDecided"/>, <see cref="LevelOver"/>) cannot disagree with what was done.
        /// <para>
        /// <b>An illegal transition is logged and refused, not thrown.</b> Every caller already asks its own gate,
        /// so one arriving here is a door that forgot — #563 was one — and in a shipped game the right answer to
        /// that is to keep the level standing and say so in the log the player can send, not to crash the run.
        /// </para>
        /// </summary>
        private void EnterPhase(LevelPhase next)
        {
            LevelPhase previous = _phase;

            if (!LevelPhases.CanEnter(previous, next))
            {
                Console.WriteLine($"[phase] REFUSED {previous} -> {next} on '{LevelName(_run.Index)}'");
                return;
            }

            _phase = next;

            //A decided level lets the lean go (#1076, the owner: the lens coming back into precise aim once the level is over
            //looks wrong): released here, at the decision, and held released by UpdateInput for as long as the level stays
            //decided, so the lens eases out under the drop camera or the volley's wait and the volley pulls out from the
            //overview - whatever the button or the toggle still says. Shoot refuses from the same moment (#177)
            if (next != LevelPhase.Playing) ReleaseLean();

            //Rare by construction — a handful of lines a level — so it goes to the log the way [level] does
            Console.WriteLine($"[phase] {previous} -> {next}");

            switch (next)
            {
                case LevelPhase.Playing:
                    //A level built over whatever the last one left: its beat, its loss and its milestones go.
                    //The ending has to be cleared here now that it is read for something other than building the
                    //result screen — the phase gates the HUD, so a level entered with the last one's ending still
                    //standing would play with no readout at all — and the milestones with it, or a Retry after a
                    //block milestone would celebrate the chapter a second time.
                    _clearedCountdown = 0f;
                    _sceneShowPending = false;
                    _pendingFailure = LevelFailure.None;
                    _blockCompleted = false;
                    _campaignCompleted = false;
                    _endingRecord = null;
                    break;

                case LevelPhase.ClearedBeat:
                    BeginClearedBeat();
                    break;

                case LevelPhase.LossHold:
                    //The line's loss (#1330, the owner's choice 2026-12-07): the theme is not cut but dies away over the slowed
                    //beat, its tape dragged down with the world (StepLineLoss), and the defeat piece waits for the page
                    Game.Music?.WindDown(_lineLoss.BeatSeconds);
                    break;

                case LevelPhase.Over when previous == LevelPhase.Playing:
                case LevelPhase.Over when previous == LevelPhase.LossHold:
                    //Leaving play for a loss, or the line's slowed beat for its page. The music goes with the level, win or lose:
                    //a dance track carrying on cheerfully over a result screen that says the player ran out of balls is
                    //the wrong feeling entirely. It goes in the same short fade as at a clear, under the piece that begins
                    //at once (#1431); after the line's beat it has died away already, and only a skipped beat leaves any.
                    //And the fanfare's scaling from the other end: a good score that
                    //still lost gets a fuller, more dignified piece and a poor one gets three thin notes that do
                    //not resolve. Losing narrowly and losing badly should not sound the same.
                    Game.Music?.EndTheme();
                    Game.Music?.PlayDefeat(_run.Score.Score);
                    break;
            }

            if (next != LevelPhase.Over) return;

            //Leaving the line's hold for its page: the flight is released, so it blends back whenever the session's own
            //frame steps it again. Not under the page: this frame's camera still composes it at its full blend and
            //UpdateUnderResult steps no flight, so the page takes the camera from the view held at the crossing and eases
            //out from there (LineLossCinematic: nothing is spent flying back out). (A Retry out of the hold, from the
            //pause page, needs nothing: TearDown has already reset the flight.)
            if (previous == LevelPhase.LossHold) _lineLoss.Release();

            ShowResultScreen();
        }

        /// <summary>
        /// What the player is told about a loss. The two limits carry no figures at all — a world-space Y
        /// or a budget they already watched run down tells them nothing they can act on.
        /// </summary>
        private static string FailureText(LevelFailure failure) => failure switch
        {
            LevelFailure.OutOfBalls => LevelResult.LOST_OUT_OF_BALLS,
            LevelFailure.ClusterReachedLine => LevelResult.LOST_AT_THE_NET,
            _ => string.Empty,
        };

        /// <summary>
        /// The level is over and the collapse has played out. It does <b>not</b> act on the outcome — it decides
        /// which one it was and hands the player the result screen to choose what to do about it. The build,
        /// the teardown and the advance live behind the result screen's buttons
        /// (<see cref="BS3DGame.RetryLevel"/>, <see cref="BS3DGame.AdvanceLevel"/>), which is what a player
        /// actually presses.
        /// <para>
        /// A cleared field is the only thing that reaches here today — when <see cref="LevelPhase.ClearedBeat"/>'s
        /// countdown runs out; a lost one reaches the same screen through <see cref="LoseLevel"/>. Both enter
        /// <see cref="LevelPhase.Over"/>, whose entry work is <see cref="ShowResultScreen"/>.
        /// </para>
        /// </summary>
        private void FinishLevel()
        {
            //Clearing the field IS passing the level, without a further test: the per-level score gate this
            //used to weigh (ShortOfGate) is retired with #111 — a clear always rates at least one star, and
            //whether the NEXT level opens is the star total's question, answered on the result screen rather
            //than by failing a level the player just watched themselves win.
            _pendingFailure = LevelFailure.None;

            EnterPhase(LevelPhase.Over);
        }

        //What an ending recorded (#881's review): the rating, the save's record, the play counts and the boards' submission, done
        //once a level. The result page's funnel takes it; and a session torn down during a clear's beat (a quit from the pause page
        //while the drop or the volley runs, which the volley made seconds longer) takes it too, so a level won is never lost to its
        //own celebration. Null until the level ends
        private EndingRecord? _endingRecord;

        //The score, shots and seconds are the ones the save kept and the boards were sent, kept so a clear sent after the player opts
        //in on the result page (#1304) is the very one the page shows
        private readonly record struct EndingRecord(bool Cleared, int Stars, bool NewBest, bool Submitted, int Score = 0, int Shots = 0,
            float Seconds = 0f);

        private EndingRecord RecordEnding()
        {
            if (_endingRecord is EndingRecord done) return done;

            bool cleared = _pendingFailure == LevelFailure.None;

            //The benchmark's play (#1018) ends recording nothing: no save, no play count, no board
            if (_run.Benchmark)
            {
                _endingRecord = new EndingRecord(cleared, 0, false, false);
                return _endingRecord.Value;
            }

            //The rating and the record, at the one funnel both endings come through. Recorded BEFORE the
            //unlock below is read, so the stars this clear just earned already count towards the next
            //level's gate — a clear that pushes the total over it unlocks Next Level on this very screen.
            int stars = cleared ? StarRating.Rate(_run.Score.Score, _run.InitialBallCount) : 0;

            //Asked before the record below writes this clear into the save: the play counts' first clear (#709)
            bool firstClear = cleared && Game.LevelStars(_run.Index) == 0;

            bool newBest = cleared && Game.RecordLevelResult(_run.Index, _run.Score.Score, stars);

            //The attempt's ending, counted (#709) at the funnel the save's record and the boards' submission share, with the
            //shots and seconds the boards are sent. A run that was not the game as dealt (LevelRun.KeptOffline) is counted in
            //Stats.json like the save's record, but not handed to the online play counts.
            Game.Stats?.Ended(cleared ? PlayEnding.Cleared
                    : _pendingFailure == LevelFailure.OutOfBalls ? PlayEnding.OutOfBalls : PlayEnding.ClusterReachedLine,
                _run.EndShots, _run.EndSeconds, firstClear, online: !_run.KeptOffline);

            //And to the online boards (#546), beside the save's record and with the very figures it kept — every
            //clear rather than only a new best, because the month's board ranks what was done this month — and since
            //#716 a loss too, as an unfinished attempt with zero stars, when it beats the best attempt already sent for
            //the board and the save holds no clear of the level (OnlineSession.SubmitEnding says why). Returns at once:
            //the send is the client's worker's, and the page never waits for its answer. Whether anything went is the
            //page's to know, so that it shows this ending's plate or none - never the last one's (#707).
            //
            //Nothing goes for a level of the Extras' unfinished chapters (#1387, LevelRun.OffTheBoards), which is on no board, nor
            //for a run that used the dev build's debug row (#876) or a launch word that changes what is played (shotsleft=, #1292;
            //pressure=, #1389; wind=, #1427; PlayChangingWords, #1440): the words work in the released build, and a dev build is
            //kept off the boards only by having no built-in server, and one whose Settings.json names a server submits, so the
            //run carries its own mark. The save's record above is the player's own file and is left as the game always keeps it.
            if (_run.KeptOffline)
                Console.WriteLine(_run.OffTheBoards
                    ? "[online] An Extras level is on no board (#1387): the ending is not sent to the boards or the play counts"
                    : $"[online] This run was not the level as dealt ({_run.NotAsDealt}): the ending is not sent to the boards or the play counts");
            bool submitted = !_run.KeptOffline && Game.Online.SubmitEnding(_run.Identity, _run.Score.Score, stars, _run.EndShots, _run.EndSeconds,
                savedClear: Game.LevelStars(_run.Index) > 0);

            _endingRecord = new EndingRecord(cleared, stars, newBest, submitted, _run.Score.Score, _run.EndShots, _run.EndSeconds);
            return _endingRecord.Value;
        }

        /// <summary>
        /// Sends a clear that ended with online scores off, once the player has turned them on from its result page (#1304): the
        /// page offered the boards "to see where this clear ranks", and turning them on is the consent (#763). Only a clear, only
        /// once, only one that went nowhere, and never a run the boards refuse anyway (<see cref="LevelRun.KeptOffline"/>),
        /// with the figures <see cref="RecordEnding"/> kept. The play counts are not sent again: those went to this machine alone.
        /// </summary>
        /// <returns>Whether the clear was handed to the client: what the result page's boards stand on from then.</returns>
        internal bool SubmitEndingLate()
        {
            if (_endingRecord is not EndingRecord record || !record.Cleared || record.Submitted || record.Stars <= 0
                || _run.KeptOffline || _run.Benchmark)
                return false;

            bool submitted = Game.Online.SubmitEnding(_run.Identity, record.Score, record.Stars, record.Shots, record.Seconds,
                savedClear: true);
            if (!submitted) return false;

            _endingRecord = record with { Submitted = true };
            Console.WriteLine($"[online] The clear of {LevelName(_run.Index)} is sent after the player turned online scores on (#1304)");
            return true;
        }

        /// <summary>
        /// Puts the result screen over the level that has just ended. The screen is a push over this one,
        /// exactly as a pause is — but where a pause stops what is underneath, this page leaves its
        /// <c>UpdatesUnderlying</c> true and the arena goes on living behind the numbers (#241, and
        /// <see cref="UpdateUnderResult"/> for what "living" is allowed to mean). <see cref="LevelPhase.Over"/>'s
        /// entry work, and called from nowhere but <see cref="EnterPhase"/> — see <see cref="FinishLevel"/> and
        /// <see cref="LoseLevel"/> for the two ways in.
        /// </summary>
        private void ShowResultScreen()
        {
            //The benchmark's play (#1018) has no result page: the benchmark ends the session at the decision
            if (_run.Benchmark) return;

            //The floor alarm has said its piece: from the moment the ending is actually put in front of the
            //player, a standing net keeps pulsing under the page for a moment and then goes out — unless it is the
            //net that ended the level, which stays for as long as the page is up (#614, see NoticeLevelEnded). Stamped here,
            //the one funnel both endings come through, and not back where the level logically ended — a clear's
            //page arrives LEVEL_CLEARED_BEAT after the field empties, plus a whole cinematic when one is
            //running (the countdown freezes for it), and a linger stamped at the clear was spent before anyone
            //saw it. Wall-clock stamped, because nothing steps the net once the page is up: the frame that
            //runs under it is the world's, and the alarm is a rule of the level (see LaserGrid).
            _laserGrid.NoticeLevelEnded(WorldClock);

            //Smears age in Update and draw in Draw, and the frame under the page ages neither — so one still
            //mid-fade would hang at a fixed alpha for as long as the result page is up, while the page's own
            //camera turns around it. Dropped rather than converted to wall clock: a level that has ended has
            //no shot worth still showing.
            _smears.Clear();

            //But not the sparks of the net that lost the level: it goes on cutting the cluster under the page (#1354). Under any other
            //page the crossings go with them, or the rest of this frame's update threw a last burst from them that burned on under
            //the page (review pass 25, #400)
            if (!_laserGrid.HoldsTheLoss)
            {
                _lineSparks.Clear();
                ForgetNetCrossings();
            }

            //The figures are handed over as a SNAPSHOT taken now, not read by the screen when it draws. The
            //level does not stop the instant it is cleared — the collapse is held for a beat and a player who
            //keeps firing moves the balls remaining — so a screen that re-read the keeper printed a row that
            //did not add up to the total above it. See LevelResult.
            //The last of its own part (#1387): the campaign ends on its seventieth level, with the Extras chapters' entries
            //standing behind it in the set, and "next" never leads from one into the other
            bool lastEntry = !Game.HasNextLevel(_run.Index);
            EndingRecord ending = RecordEnding();
            bool cleared = ending.Cleared, newBest = ending.NewBest, submitted = ending.Submitted;
            int stars = ending.Stars;

            Game.PresentResult(new LevelResult(
                cleared: cleared,
                failureText: cleared ? null : FailureText(_pendingFailure),
                stars: stars,
                newBest: newBest,

                //What StarRating.Rate just sized the floor against, carried along so the result screen can
                //project the NEXT one the same way (#385) rather than re-deriving it from a copy of the rule.
                levelBalls: _run.InitialBallCount,

                //Which level this was (#313). LevelName is the same helper the [level] line below prints
                //through, so the screen and the log cannot disagree; the number is the entry's own 1-based
                //place, which is what the picker's tiles and the window title both show. Zero off a set,
                //where there is no entry to number and LevelResult prints the name alone.
                levelName: LevelName(_run.Index),
                levelNumber: Game.LevelNumber(_run.Index),
                offTheBoards: _run.OffTheBoards,

                hasNextLevel: !lastEntry,
                nextLevelUnlocked: !lastEntry && Game.IsLevelUnlocked(_run.Index + 1),
                nextLevelMinStars: lastEntry ? 0 : Game.LevelMinStars(_run.Index + 1),
                totalStars: Game.TotalStars,

                //And WHICH lock holds it shut (#397), so the note can name the right one. A clear only moves the
                //frontier past a level that was the frontier; replaying one cleared out of order leaves the next
                //entry shut by the sequence, whatever the stars say. Read after the record, like the rest.
                nextLevelBeyondReach: !lastEntry && Game.IsLevelBeyondReach(_run.Index + 1),
                frontierLevelNumber: Game.FirstUnfinishedLevel + 1,
                frontierLevelName: LevelName(Game.FirstUnfinishedLevel),

                //And whether there is a bounded way past this level at all (#347). Read AFTER the record above,
                //like the unlock beside it, so it cannot describe a campaign one level out of date. A clear
                //never offers it — the level is behind the player by then, which is what CanSkipLevel itself
                //says; the `!cleared` here is the same fact stated where the page is built, so a reader of
                //this call does not have to go and check.
                canSkip: !cleared && Game.CanSkipLevel(_run.Index),

                //And which one is next, for the button that offers it. Filled whenever there IS a next entry,
                //gate or no gate — see LevelResult: a locked next level still has a name worth wanting.
                nextLevelName: lastEntry ? null : LevelName(_run.Index + 1),

                //"Campaign complete", read off the decision CheckLevelCleared already took rather than derived
                //again (#215) — the confetti has been falling on it for a beat by now, and the rule that only a
                //set of more than one level cleared to its end counts as a campaign lives there, once. Still
                //gated on `cleared` here because that decision is only ever taken on a clear: a LOSS on the last
                //level reaches this line with the flag from no clear at all, and it must not say the campaign is
                //over. (Which is also why it is cleared with the rest of a level's state in BuildLevel.)
                campaignComplete: cleared && _campaignCompleted,

                //The block milestone (#184), read off the decision CheckLevelCleared already took rather than
                //asked again: the record above has been written by now, so re-asking would answer a different
                //question — and the fireworks and the fanfare have been running on that decision for a beat
                //already. LevelResult itself suppresses it when the campaign completes.
                blockComplete: _blockCompleted,
                blockName: Game.LevelBlockName(_run.Index),
                blockNumber: Game.LevelBlockNumber(_run.Index),
                blockCount: Game.LevelBlockCount(_run.Index),

                score: _run.Score.Score,
                matchedBalls: _run.Score.MatchedBalls,
                //The detached row counts every ball paid at the falling rate, the glass the shots coloured among them (#1302)
                orphanedBalls: _run.Score.FallingRateBalls,
                streakBonus: _run.Score.StreakBonus,
                hadBudget: _run.Score.ShotsRemaining.HasValue,
                unusedShotsAwarded: _run.Score.UnusedShotsAwarded,
                completionBonusAwarded: _run.Score.CompletionBonusAwarded,
                unusedShotValue: _run.Score.UnusedShotValue,
                submitted: submitted,

                //The time bonus's row (#1045): the seconds it was paid for, against the par
                parSeconds: _run.Score.ParSeconds,
                seconds: _run.Score.TimeBonusSeconds,
                timeBonusAwarded: _run.Score.TimeBonusAwarded));

            Console.WriteLine($"[level] Result for '{LevelName(_run.Index)}': " + (cleared ? "Cleared" : $"Failed ({_pendingFailure})")
                + $", score {_run.Score.Score}"
                + (cleared ? $", {stars} star(s){(newBest ? ", new best" : "")}, {Game.TotalStars} total" : ""));
        }

        /// <summary>What to call the level at <paramref name="index"/>, set or no set (<see cref="BS3DGame.BUILT_IN_LEVEL_NAME"/>).</summary>
        private string LevelName(int index) => Game.LevelDisplayName(index);

        /// <summary>
        /// The ball budget the entry at <paramref name="index"/> grants, or null for unlimited — which is what
        /// an absent <c>shots</c> rule, an index outside the set and a missing set all mean. This is the read
        /// site the nullable rule is documented against: the set records only that a rule is absent, and this
        /// is where the game says what absent means. A level file played under a pressure of its own (<c>pressure=</c>, #1389)
        /// answers with that one's.
        /// </summary>
        private int? LevelShotBudget(int index) =>
            _run.OtherPressure ? _test.Pressure?.Shots :
            Game.LevelSet != null && index >= 0 && index < Game.LevelSet.Count ? Game.LevelSet.Levels[index].Shots : null;

        /// <summary>
        /// Shots between two descents of the glass ceiling, or null for a ceiling that holds still — which is what
        /// an absent <c>ceilingStep</c> rule, an index outside the set and a missing set all mean. Mirrors
        /// <see cref="LevelShotBudget"/>: the nullable rule is read at one site, and this is where absent is given
        /// its meaning. The step of 0 a <c>pressure=</c> may state is that still ceiling too.
        /// </summary>
        private int? LevelCeilingStep(int index) =>
            _run.OtherPressure ? (_test.Pressure is { CeilingStep: > 0 } pressure ? pressure.CeilingStep : null) :
            Game.LevelSet != null && index >= 0 && index < Game.LevelSet.Count ? Game.LevelSet.Levels[index].CeilingStep : null;

        /// <summary>
        /// The level's par time in seconds (#1045), or null for no par and so no time bonus — which an absent <c>par</c>, an
        /// index outside the set and a missing set all mean. Read at one site on <see cref="LevelShotBudget"/>'s pattern.
        /// </summary>
        private int? LevelPar(int index) =>
            Game.LevelSet != null && index >= 0 && index < Game.LevelSet.Count ? Game.LevelSet.Levels[index].Par : null;

        /// <summary>
        /// One in how many loaded balls this level makes a wildcard (#330), or 0 for a level that hands out
        /// none — which an absent <c>wildcardEvery</c> rule, an index outside the set and a missing set all
        /// mean, the third rule read on this pattern. The Game's <c>wildcard=</c> testing argument overrides it
        /// on every level, which is what makes the kind reachable at all while no shipped level asks for one.
        /// </summary>
        private int LevelWildcardEvery(int index)
        {
            if (_test.ForcedWildcardEvery > 0) return _test.ForcedWildcardEvery;

            return Game.LevelSet != null && index >= 0 && index < Game.LevelSet.Count
                ? Game.LevelSet.Levels[index].WildcardEvery ?? 0
                : 0;
        }

        /// <summary>
        /// What kind the next ball dealt into the magazine is (#330): a wildcard every
        /// <see cref="LevelRun.WildcardEvery"/>-th ball, an ordinary one otherwise. Counting the balls <b>dealt</b>
        /// rather than the shots fired is what makes the very first queue carry one — the level deals a full
        /// magazine before a shot is fired, and the player should be able to see the rule from the first frame.
        /// </summary>
        private BallKind NextLoadedKind()
        {
            _run.BallsDealt++;

            return _run.WildcardEvery > 0 && _run.BallsDealt % _run.WildcardEvery == 0 ? BallKind.Wildcard : BallKind.Normal;
        }

        /// <summary>
        /// Recounts how many balls of each colour are still hanging. The magazine may only load a colour whose
        /// count is above zero: a ball of a colour that exists nowhere in the cluster can never match anything,
        /// so it can only be parked somewhere — which grows the very cluster the player is shrinking, wastes a
        /// budgeted shot, and in the limit makes a level unwinnable.
        /// <para>
        /// A colour with fewer than <see cref="BallsConstraintsBuilder.MINIMUM_CLUSTER_SIZE"/> left is arguably
        /// already dead weight and could be dropped from the queue early. It is deliberately <b>not</b>: that
        /// changes which levels are solvable at all, which makes it a difficulty decision rather than this fix.
        /// </para>
        /// <para>
        /// <b>A ball only counts here if its kind lets it be matched</b> (#323). A rock wears a colour because
        /// every cell does, and counting it would keep that colour alive in the queue with nothing in the
        /// cluster able to complete it — the exact waste this whole census exists to prevent, arriving through
        /// the one ball that cannot be shot down.
        /// </para>
        /// <para>
        /// A <b>transparent</b> ball is out of the census on the same rule and joins it the instant a shot
        /// colours it (#325) — which needs no code here, because the colouring turns it into an ordinary ball
        /// before this runs. The order is what makes that true and it is not an accident: the handler colours
        /// during the landing, and <see cref="OnBallLanded"/> recounts after it. Counting the colour a
        /// transparent ball is <i>carrying</i> would keep a colour alive that the player cannot see, aim at or
        /// match — the rock's waste again, with the ball invisible instead of unmatchable.
        /// </para>
        /// </summary>
        private void RecountBallTypes()
        {
            //The walk and its kind rule are the library's (#1268): the play probe takes the same census, and with it the
            //level each colour hangs lowest at, which is what the deal asks on a tall level
            MagazineDeal.Census(_map, _ballsOfType, _lowestLevelOfType);

            //A wildcard cycles among exactly the colours that are still hanging (#330), and it is fed from here
            //so that it cannot go stale: this is the one method that knows what is left. It matters beyond the
            //look, because a wildcard landing beside nothing matchable KEEPS the colour it is showing — a cycle
            //still offering a colour the cluster no longer has would park an unmatchable ball on the field,
            //which is the very cost Transmute exists to prevent.
            Span<BallType> live = stackalloc BallType[_ballsOfType.Length];
            int liveCount = 0;

            for (int i = 0; i < _ballsOfType.Length; i++)
                if (_ballsOfType[i] > 0) live[liveCount++] = (BallType)(i + 1);

            _wildcard.SetColours(live[..liveCount]);
        }

        /// <summary>
        /// Turns every wildcard on screen over together (#330): one clock stepped, and the balls in the air
        /// given the colour it now shows.
        /// <para>
        /// <b>A wildcard in flight carries its shown colour in its own <see cref="BallType"/></b>, rather than
        /// the landing asking the cycle what was showing at that instant. Two reasons, and the second is the
        /// one that matters: the ball is drawn from that field like every other ball in the simulation, so the
        /// two cannot disagree; and the contact handler runs inside the physics step, where "what is the cycle
        /// showing right now" is a question about a clock the step does not own. The ball arrives already
        /// carrying the answer.
        /// </para>
        /// </summary>
        private void StepWildcards(float elapsedSeconds)
        {
            _wildcard.Step(elapsedSeconds);

            for (int i = 0; i < _shotBalls.Count; i++)
                if (_shotBalls[i].Kind == BallKind.Wildcard) _shotBalls[i].Type = _wildcard.Showing;
        }

        /// <summary>
        /// What colour one loaded slot reads as: the queue's own, or — for a wildcard — whatever the cycle is
        /// showing this instant (#330). Every tint taken off the magazine goes through here (the muzzle collar,
        /// the aim beam and the smear by way of <see cref="LoadedTint"/>, the landing ghost), which is what stops
        /// them disagreeing about the round that is about to fire — #175's failure, with the colours moving.
        /// </summary>
        private BallType LoadedColour(int slot) =>
            _magazine.Slot(slot).Kind == BallKind.Wildcard ? _wildcard.Showing : _magazine.Peek(slot);

        /// <summary>
        /// The light that speaks for one loaded slot, authored sRGB: its colour's tint through <see cref="LoadedColour"/>,
        /// or for a cutter the Cutter's accent (#766) - a cutter matches nothing and its dealt colour is never seen, and the
        /// gun round it used to glow in that hidden colour while the ball showed none. The aim beam, the muzzle collar and the
        /// launch smear take it here, the rays and the strip from the same constant.
        /// </summary>
        private Vector3 LoadedTint(int slot) => _magazine.Slot(slot).Kind == BallKind.Cutter
            ? BasicEffectParamsProvider.CutterAccent
            : BasicEffectParamsProvider.GetDiffuseTintByType(LoadedColour(slot));

        /// <summary>
        /// Re-colours every loaded ball whose colour has just been eliminated from the cluster, and starts the
        /// dissolve that shows it happening.
        /// <para>
        /// The alternative — letting a stale queue play out — costs the player up to <see cref="Magazine.SIZE"/>
        /// shots on colours that cannot match anything, through no fault of their own. This is a game and not a
        /// simulation, so a ball that is already loaded may simply be re-coloured; the player will notice, and
        /// noticing is the point, because what they see is the game helping rather than the game cheating them.
        /// </para>
        /// <para>
        /// The colour changes <b>immediately</b> and the dissolve is cosmetic: firing mid-transition must give
        /// the new colour, never the dead one it is still fading out of. The replacement is drawn at random
        /// from what survives — picking whichever colour would help most would quietly make the game easier,
        /// and that is a difficulty decision, not a fix.
        /// </para>
        /// <para>
        /// <see cref="Magazine.Recolour"/> starts the cross-fade itself (#582): it keeps the colour on screen as
        /// the one the slot fades out of — for a slot caught mid-transmute, the colour it was already fading out
        /// of — and runs the dissolve over <see cref="Magazine.TRANSMUTE_SECONDS"/>.
        /// </para>
        /// <para>
        /// <b>On a tall level a colour that has left the gun's reach is re-coloured too</b> (#1268,
        /// <see cref="MagazineDeal.MayLoad"/>). The deal alone would not keep the barrel honest there: a round is dealt
        /// <see cref="Magazine.SIZE"/> shots before it fires, and a band is eaten in fewer, so the queue would hold up to
        /// four rounds of the band that has just gone while their colours still hang overhead, out of reach. It is the
        /// stale queue above, with "nowhere in the cluster" read as "nowhere the gun can go".
        /// </para>
        /// </summary>
        private void Transmute()
        {
            int reachTop = DealReachTop();

            for (int slot = 0; slot < Magazine.SIZE; slot++)
            {
                BallType loaded = _magazine.Peek(slot);
                if (MagazineDeal.MayLoad(_ballsOfType, _lowestLevelOfType, reachTop, loaded)) continue;

                BallType replacement = RandomBallType();
                if (replacement == loaded) continue; //nothing survives to swap to; leave it alone

                //The ball it is fading OUT of is whatever is on screen now — Recolour keeps that, see its remarks
                _magazine.Recolour(slot, replacement);

                //The colour the round was LOADED with, which is the one this is about. The slot's FadingFrom is what is
                //on screen, and for a slot caught mid-dissolve that is an older colour still
                int index = (int)loaded - 1;
                bool hangs = index >= 0 && index < _ballsOfType.Length && _ballsOfType[index] > 0;

                Console.WriteLine($"[transmute] slot {slot}: {loaded} "
                    + (hangs ? $"hangs out of the gun's reach (above level {reachTop})" : "is gone from the cluster")
                    + $" -> {replacement}");
            }
        }

        /// <summary>
        /// A tall level's transmute, which waits until <see cref="FeedTallColumn"/> has been asked (#1268); a level
        /// framed whole has had its own where the landing took the census, and this does nothing there.
        /// <para>
        /// The order is the point. Which colours hang in the gun's reach depends on where the glass will hang, and a
        /// landing that eats the last of a band is the one that moves it: before the feed the band holds nothing, which
        /// restricts nothing, and a transmute run there re-colours a dead round to any colour of the column, most of
        /// them overhead; the feed then queues the descents that bring the next of the column down, and the same round
        /// would be re-coloured a second time. Asked once, after the feed, every round is re-coloured to what the gun
        /// will reach when the pour has come down. On the landing's own gate: not once the level is decided, and not
        /// with nothing left to re-colour to (#176).
        /// </para>
        /// </summary>
        private void TransmuteAfterFeed()
        {
            if (LevelDecided || !FieldIsTallerThanFrame || !AnyBallTypeAlive()) return;

            Transmute();
        }

        /// <summary>
        /// Whether anything at all is still hanging, off the census <see cref="RecountBallTypes"/> has just
        /// taken — so it costs a walk over the type counters rather than a second walk over the field.
        /// </summary>
        private bool AnyBallTypeAlive()
        {
            for (int i = 0; i < _ballsOfType.Length; i++) if (_ballsOfType[i] > 0) return true;

            return false;
        }

        /// <summary>
        /// What the magazine loads next: one of the colours <b>still hanging</b> (see
        /// <see cref="RecountBallTypes"/>), drawn evenly among them off the session's seeded generator (#582).
        /// Not a static method by accident — the live set changes with every shot that lands, so it cannot
        /// be static the way it was when the cluster was a fixed pyramid.
        /// <para>
        /// <b>And on a tall level, while its gun is held to the working band, one of the colours hanging in the gun's
        /// reach</b> (<see cref="DealReachTop"/>, #1268). The rule is <see cref="MagazineDeal"/>'s, which says why and
        /// what a band holding nothing does; the draw is as even as it was and takes one number off the generator, so
        /// a level framed whole deals from its seed exactly what it dealt before.
        /// </para>
        /// <para>
        /// <b>On an emptied field, one of the colours the level started with</b> (<see cref="_startingBallsOfType"/>,
        /// #1351): every clear deals here, and the spare volley fires what it deals, so the default four were seen as
        /// colours the level never had. Only a level authored with no matchable ball loads the default four.
        /// </para>
        /// </summary>
        private BallType RandomBallType() =>
            MagazineDeal.Draw(_ballsOfType, _lowestLevelOfType, DealReachTop(), _startingBallsOfType, DEFAULT_BALL_TYPES, _random);

        #endregion
    }
}
