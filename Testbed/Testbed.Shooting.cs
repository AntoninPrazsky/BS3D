using BepuPhysics;
using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Testbed
{
    /// <summary>
    /// <b>A ball's whole life</b> — loaded in the magazine, fired, and removed again once it can no longer
    /// affect anything — plus the teardown of a whole structure when a map is swapped.
    /// </summary>
    /// <remarks>
    /// Split out of <c>Testbed.cs</c> in #73. What lands where is deliberately <i>not</i> here: a contact is
    /// <c>Physics/BallContactEventHandler</c>'s, and the cull rule is this executable's own — it retires a
    /// sleeping ball as well as one past the kill plane, where the Game culls on the plane alone (a ball
    /// winking out on the stone in front of a player reads as a bug whatever it saves). Removal order is the
    /// one thing here that cannot be reordered: constraints before bodies, and unregister before remove
    /// (<see cref="PhysicsWorld.RetireBall"/>), a listener being keyed on a collidable reference Bepu will hand
    /// to the next body added.
    /// </remarks>
    public partial class Testbed
    {

        private void InitializeShooting()
        {
            //No shot-ball template here: the body description every shot is stamped from is PhysicsWorld's, built
            //once with the simulation and copied per shot rather than held as a field and written over. Its SWEPT
            //collidable — a bounded speculative margin plus ContinuousDetection.Continuous — is what gives the
            //shot continuous collision detection, which at SHOOT_MULTIPLIER it cannot do without.
            _shotBalls = new List<PhysicsBall>();
            _fallingBalls = new List<PhysicsBall>();

            //The constructor deals a full queue, so the player has something to read from the first frame. The
            //next-colour policy is handed in and no hooks are: the Testbed has no per-slot state to carry through
            //an advance (the colour transmutation is the Game's).
            _magazine = new Magazine(RandomBallType);
        }

        /// <summary>
        /// One tick of the infection (#331), on every shot that resolves — a landing or a miss, which is the
        /// Game's own pair of moments (<c>GameplayScreen.TickInfection</c>).
        /// <para>
        /// What this executable does <b>not</b> have is the ordering problem that makes the rule hard in the
        /// Game: there is no colour census here, no magazine to re-colour, no clear test and no loss test, so
        /// nothing can be left a shot stale by it. What it has is the reason to tick at all — this is the
        /// program every look in this project is judged in, and an infection that never spread would be a
        /// still picture of a mechanic whose whole point is that it moves.
        /// </para>
        /// </summary>
        private void TickInfection()
        {
            if (_map == null || _physicsBalls == null) return;

            int hardened = BallsConstraintsBuilder.SpreadInfection(_physicsBalls, _map);
            if (hardened == 0) return;

            Console.WriteLine($"[infection] {hardened} hardened to stone");
            InvalidateOverlay();
        }

        private static BallType RandomBallType() =>
            (BallType)RANDOM.Next((int)BallType.Type1, (int)BallType.Type13 + 1);

        private void ShootBall(Vector3? targetOverride = null)
        {
            //In game mode the shot leaves from the ball the player watched sitting at the head of the queue,
            //not from the pivot in the middle of the barrel, so the drawn ball and the physics one that
            //replaces it are at the same place and the shot reads as that ball leaving the bore. Along the
            //Game's line, off the same hardware (#872, #1008): a barrel stretched past an elevation clamp fires
            //at the clamp, the stretch being only drawn
            var sourcePosition = _gameMode ? _cannon.FireMuzzle(_cannonRig.PivotToFrontBall) : _camera.Position;
            var shootTarget = targetOverride ?? (_gameMode ? sourcePosition + _cannon.FireDirection : _camera.Target);

            var direction = shootTarget - sourcePosition;
            direction.Normalize();
            Vector3 launchDirection = direction; //unit, before it is scaled to a velocity below
            direction *= SHOOT_MULTIPLIER;

            PhysicsBall ball = new()
            {
                //Added to the simulation and registered as a contact listener in one call, in that order — a
                //listener is keyed on a collidable reference, so the body has to exist first. This is the only
                //place anything is registered, which is what makes "every listener is a shot in the air" true;
                //RetireBall is the unregister the TODO that stood here asked for.
                //ToNumerics is the framework's own crossing into Bepu's vector type, which this file used to
                //write out by hand here and call by name two hundred lines below
                BallReference = _world.AddShotBall(sourcePosition.ToNumerics(), direction.ToNumerics(), _eventHandler),
                Type = _magazine.Peek() //The colour the player saw loaded at the muzzle - so aiming for it means something
            };

            //Advance the magazine: the fired ball's slot empties, the queue shifts up and a new one loads
            _magazine.Advance();

            //The gun's own answer (#115): the tube thrown back in its cradle, the carriage lurching a beat
            //behind it — both the shared Cannon's, drawing only. Only where the GUN fired: a free-mode shot
            //leaves the camera, and a rain of test balls must not rattle a gun that did nothing.
            if (_gameMode) _cannon.KickRecoil();

            _shotBalls.Add(ball);
            InvalidateOverlay();

            //Give the shot its launch smear: a colour streak at the muzzle, along the shot, fading over its own
            //short life (aged in Update, drawn in Draw). Only the ball's authored tint is handed over - decoding
            //it to linear, lifting its peak off the floor and boosting it to a glowing radiance is the smear's
            //own rule, and it was written out here and in the Game identically until #76.
            _smears.Add(sourcePosition, launchDirection, BasicEffectParamsProvider.GetDiffuseTintByType(ball.Type));
        }

        /// <summary>
        /// Y below which a ball is considered fallen out of the world. Set below the funnel's hole
        /// (<see cref="ArenaIsland.FUNNEL_BOTTOM_Y"/>) so a ball that drops through it falls a visible distance into the
        /// drop below the platform before it is removed.
        /// </summary>
        private static readonly float KILL_PLANE_Y = -42f;

        /// <summary>
        /// Removes balls that can no longer affect gameplay from the simulation and from the given list:
        /// balls that fell below <see cref="KILL_PLANE_Y"/> and balls that came to rest on the ground
        /// (their body fell asleep - flying or rolling bodies never sleep). A <c>collidercheck</c> run (#1343) keeps
        /// the ones at rest: where they lie is what it reports and photographs.
        /// </summary>
        /// <returns>Number of removed balls.</returns>
        private int RemoveFallenBalls(List<PhysicsBall> balls)
        {
            int removed = 0;

            for (int i = balls.Count - 1; i >= 0; i--)
            {
                BodyReference body = balls[i].BallReference;

                //The sleep cull is deliberately the Testbed's alone: the Game culls on the kill plane only,
                //because a ball that settles on the island's stone winking out in front of the player reads as a
                //bug whatever it saves (docs/game-session.md). What the two share to the line is the retire below.
                if (body.Pose.Position.Y >= KILL_PLANE_Y && (body.Awake || _colliderCheck != null)) continue;

                //Unregisters the ball's listener if it still has one, then removes the body — that order being
                //PhysicsWorld.RetireBall's whole point, a listener being keyed on a collidable reference Bepu is
                //free to hand to the next body added. Its answer (whether the shot was still unresolved) is what
                //the Game scores a miss on; nothing here keeps score.
                _world.RetireBall(body);
                balls.RemoveAt(i);
                removed++;

#if DEBUG
                Console.WriteLine("Removed a fallen ball from the simulation");
#endif
            }

            return removed;
        }

        //drop= (#1361): the entries let go so far
        private int _nextDrop;

        /// <summary>The balls of <c>drop=</c> whose second has come.</summary>
        private void LetGoDrops()
        {
            for (; _nextDrop < _options.Drops.Count && _options.Drops[_nextDrop].Time <= _pulseSeconds; _nextDrop++)
            {
                (_, Vector3 at, Vector3 velocity) = _options.Drops[_nextDrop];
                _fallingBalls.Add(new PhysicsBall
                {
                    BallReference = _world.AddLooseBall(at.ToNumerics(), velocity.ToNumerics()),
                    Type = (BallType)((int)BallType.Type1 + _nextDrop % (int)BallType.Type13),
                });
                InvalidateOverlay();
            }
        }

        //The scene's water (#1361), asked again when the scene changes
        private SceneWater _water;
        private SceneKind? _waterScene;

        /// <summary>
        /// The balls that went into the scene's water this frame, each splashing once where it went in: the Game's rule
        /// (<see cref="WaterEntry"/>) and its picture. The Testbed has no sound.
        /// </summary>
        private void SplashBalls(List<PhysicsBall> balls, float seconds)
        {
            if (balls.Count == 0) return;
            if (_waterScene != _scene)
            {
                _waterScene = _scene;
                if (!_sceneRenderer.TryGetWater(_scene, out _water)) _water = null;
            }
            if (_water == null) return;

            foreach (PhysicsBall ball in balls)
            {
                if (!WaterEntry.Splashes(ball, _water, SceneClock, seconds, out System.Numerics.Vector3 at, out float speed)) continue;

                _sceneRenderer.Splash(_scene, at.ToXna(), speed, SceneClock);
                if (_script != null || _options.Drops.Count > 0)
                    Console.WriteLine(FormattableString.Invariant(
                        $"[water] {ball.Type} in at {_pulseSeconds:F2} s: ({at.X:F1}, {at.Y:F1}, {at.Z:F1}), {speed:F1} u/s"));
            }
        }

        /// <summary>
        /// Debug action (End): releases the whole hanging structure at once. The balls move into
        /// <see cref="_fallingBalls"/>, so <see cref="RemoveFallenBalls"/> culls them once they come
        /// to rest — leaving them in <see cref="_physicsBalls"/> kept the pile on the ground alive
        /// (and generating contact constraints) forever.
        /// </summary>
        private void ReleaseAllBalls()
        {
            if (_physicsBalls == null || _map == null) return;

            if (BallsConstraintsBuilder.ReleaseAllBalls(_physicsBalls, _map, _world.Simulation, _fallingBalls) > 0)
                InvalidateOverlay();
        }

        private void RemoveAllConstraints()
        {
            if (_physicsBalls == null || _physicsBalls.Rank != 3) return;

            XZLevel size = XZLevel.FromArray(_physicsBalls);

            for (byte level = 0; level < size.Level; level++)
                for (byte x = 0; x < size.X; x++)
                    for (byte z = 0; z < size.Z; z++)
                        _physicsBalls[x, z, level]?.RemoveAllConstraints(_world.Simulation);
        }
    }
}
