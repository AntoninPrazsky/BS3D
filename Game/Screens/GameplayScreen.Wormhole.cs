using BepuPhysics;
using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.Input;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>The impossible shot</b> (#230): the session's half of <see cref="Wormhole"/> — which shots count, and what
    /// happens to them. Three shots in a row from the same pose that all fly clean out of the island's area
    /// (<see cref="RepeatedMiss"/>, <see cref="IslandArea"/>) open a hole in front of the last one, and every shot still in
    /// the air out there is swallowed. Where it opens is <see cref="WormholePlace"/>'s: just ahead of a shot that left past the
    /// island, and out over the island's edge, clear of the cluster, for one that left over the glass. Nothing about play
    /// changes: a swallowed shot is a miss retired through the door every other miss goes through.
    /// <para>
    /// <b>And an escape is where every miss is decided</b> (#1325): a ball that has once left the island's area never
    /// attaches (the owner, #1441), whether it went out past the island or up over the glass, so
    /// <see cref="WatchForEscapes"/> scores it as the miss it is there and then (<see cref="PhysicsWorld.DecideMiss"/>), and
    /// it flies on, to come down on the scenery where the scene has a collider (#1343) and out of sight to the kill plane
    /// where it has none. Until then a miss was decided only at the kill plane, 14 to 40 seconds after it was fired at the
    /// gun's 200 units a second: the streak broke then, after the player had fired and scored again since, and "STREAK LOST"
    /// came at a moment they had done nothing (the owner, 2026-12-06).
    /// </para>
    /// </summary>
    internal sealed partial class GameplayScreen
    {
        /// <summary>
        /// How far from the hole a shot of the run may be and still be pulled back into it, in world units. A shot
        /// covers 200 units a second, so this is the earlier shots of a quick run, still on their way out of the scene.
        /// </summary>
        private const float SWALLOW_REACH = 250f;

        /// <summary>Where each shot still being watched was fired from and along, keyed by its body's handle.</summary>
        private readonly Dictionary<int, (Vector3 Muzzle, Vector3 Direction)> _firedPoses = new(16);

        private readonly RepeatedMiss _repeatMiss = new();

        /// <summary>
        /// Watches the shots in the air for one leaving the island's area undecided (<see cref="IslandArea.HasLeft"/>, out past
        /// the island or up over the glass where it hangs now) — an escape, reported with the pose it was fired from and decided
        /// as a miss on the spot (#1325) — and for one resolving any other way, which breaks the run. Called after every step of
        /// the world (<see cref="StepPhysics"/>), so what it sees does not depend on the frame: with the scenery solid (#1344) a
        /// shot is spent on a tower a few steps after it has escaped, and a watch by the frame counted it as the one or the other
        /// by how long the frame was. A landing leaves <see cref="_shotBalls"/> before this sees it, so
        /// <see cref="OnBallLanded"/> breaks the run itself.
        /// </summary>
        private void WatchForEscapes()
        {
            if (LevelOver) return;

            for (int i = _shotBalls.Count - 1; i >= 0; i--)
            {
                BodyReference body = _shotBalls[i].BallReference;
                int key = body.Handle.Value;
                if (!_firedPoses.TryGetValue(key, out var fired)) continue;

                //It struck the stone, or the scenery before it was out of the island's area (a rock that leans in): spent, and
                //not an escape - the run is over. A shot up under a roof left over the glass before it could reach it
                if (!_world.Events.IsListener(body.CollidableReference))
                {
                    _firedPoses.Remove(key);
                    _repeatMiss.Break();
                    continue;
                }

                System.Numerics.Vector3 at = body.Pose.Position;
                System.Numerics.Vector3 velocity = body.Velocity.Linear;
                if (!IslandArea.HasLeft(at, velocity, _ceilingDescent.Y)) continue;

                _firedPoses.Remove(key);

                //The third of a run opens the hole, which swallows it and scores it as a miss itself
                if (_repeatMiss.Escaped(fired.Muzzle, fired.Direction) && !_wormhole.Active)
                {
                    OpenWormhole(at.ToXna(), velocity.ToXna());
                    return;
                }

                //Any other escape is a miss now and not at the kill plane (#1325): the streak breaks while the player can
                //still tell which shot broke it. The ball flies on, no longer listening: it is culled at the kill plane as
                //before, or lies on the scenery where the scene has a collider (#1343)
                if (_world.DecideMiss(body)) OnShotSpent();
                if (LevelOver) return;
            }
        }

        /// <summary>
        /// Opens the hole ahead of the shot that completed the run (<see cref="WormholePlace.Ahead"/>) and swallows every
        /// shot out of the island's area within <see cref="SWALLOW_REACH"/> of it: retired here and now, each through
        /// <see cref="OnShotSpent"/> if it was still undecided — exactly the kill plane's door — and handed to the
        /// effect as a drawing.
        /// </summary>
        private void OpenWormhole(Vector3 at, Vector3 velocity)
        {
            Matrix view = Camera.View;
            Vector3 centre = KeepInView(at + Vector3.Normalize(velocity) * WormholePlace.Ahead(at, velocity), view, Camera.Projection);
            _wormhole.Open(centre, new Vector3(view.M11, view.M21, view.M31), new Vector3(view.M12, view.M22, view.M32),
                Game.Audio);

            Console.WriteLine($"[wormhole] opened at ({centre.X:0.0}, {centre.Y:0.0}, {centre.Z:0.0}), "
                + $"{-Vector3.Transform(centre, view).Z:0.0} deep in the frame, for a shot that left at ({at.X:0.0}, {at.Y:0.0}, {at.Z:0.0})");

            for (int i = _shotBalls.Count - 1; i >= 0; i--)
            {
                PhysicsBall ball = _shotBalls[i];
                BodyReference body = ball.BallReference;

                Vector3 position = body.Pose.Position.ToXna();
                Vector3 moving = body.Velocity.Linear.ToXna();
                if (Vector3.DistanceSquared(position, centre) > SWALLOW_REACH * SWALLOW_REACH) continue;

                //Leaving, by the very question an escape is asked. The shot that completed the run is one of these and nothing
                //else decides it any more, so a hole that asked another question could leave it undecided; and a gun standing past
                //the area's radius - a big field's orbit at a narrow window leaves the island - fires shots that start out here
                //flying IN, which swallowed would be misses that may yet have landed (#230's review)
                if (!IslandArea.HasLeft(body.Pose.Position, body.Velocity.Linear, _ceilingDescent.Y)) continue;

                _wormhole.Swallow(position, moving, ball.Type, ball.Kind);

                _firedPoses.Remove(body.Handle.Value);
                bool wasUndecided = _world.RetireBall(body);
                _shotBalls.RemoveAt(i);

                //After the list is right again: OnShotSpent can end the level, and everything it reads should see the
                //ball gone. Never once the level is over, OnShotSpent's own rule.
                if (wasUndecided && !LevelOver) OnShotSpent();
            }
        }

        //How much of the frame the hole's disc is kept inside, as a fraction of the half-width and half-height: inside
        //the HUD's side columns (the cluster profile on the left, the chips and the score on the right), all of the height
        private const float VIEW_REACH_X = 0.72f;
        private const float VIEW_REACH_Y = 0.9f;

        /// <summary>
        /// Moves a hole that would open outside the frame back into it, at the same distance from the lens. The play
        /// camera does not turn with the barrel, so a miss at the edge of the traverse leaves the frame long before it
        /// leaves the island — at 16:9, a shot at 45° escapes some 35° off the axis, with the frame's edge at 36° —
        /// and a hole opened where it escaped was a sliver at the screen's edge. Brought in, the hole stands at the
        /// frame's side and the shot is visibly hauled back into it, which is the better joke anyway. Its whole disc is
        /// kept inside the HUD's side columns as well (<see cref="VIEW_REACH_X"/>): the first capture that brought it in
        /// to the very edge opened it under the cluster profile's panel. A hole already that far in is not moved at all.
        /// </summary>
        private static Vector3 KeepInView(Vector3 centre, Matrix view, Matrix projection)
        {
            Vector3 local = Vector3.Transform(centre, view);
            float depth = -local.Z;

            //Behind the lens, which no shot that left the barrel forwards can be - left where it is rather than guessed at
            if (depth <= Wormhole.RADIUS) return centre;

            //How far off the axis the frame reaches at this depth, x and y, less the hole's own radius and a margin
            float reachX = depth * VIEW_REACH_X / projection.M11 - Wormhole.RADIUS * 1.15f;
            float reachY = depth * VIEW_REACH_Y / projection.M22 - Wormhole.RADIUS * 1.15f;
            if (reachX <= 0f || reachY <= 0f) return centre;

            if (MathF.Abs(local.X) <= reachX && MathF.Abs(local.Y) <= reachY) return centre;

            local.X = Math.Clamp(local.X, -reachX, reachX);
            local.Y = Math.Clamp(local.Y, -reachY, reachY);
            return Vector3.Transform(local, Matrix.Invert(view));
        }

        //Testing only (#257, logshots): the cell each shot's ghost promised when it was fired, in firing order, so its
        //resolution can be printed beside it. Shots resolve in about the order they leave; a run proving a promise fires
        //one at a time anyway.
        private readonly Queue<(string Cell, float FiredAt)> _promises = new();

        private void NotePromise()
        {
            if (!_test.LogShots) return;
            _promises.Enqueue((_previewHasCell ? $"({_previewCell.X},{_previewCell.Z},{_previewCell.Level})" : "none", WallClock));
        }

        private void LogResolution(string what)
        {
            if (!_test.LogShots) return;
            if (_promises.Count == 0)
            {
                Console.WriteLine($"[shotlog] {what}, the ghost promised ?");
                return;
            }

            //And how long it was in the air, wall time, for the shot's speed (#1007)
            (string promised, float firedAt) = _promises.Dequeue();
            Console.WriteLine(FormattableString.Invariant($"[shotlog] {what} after {WallClock - firedAt:F3} s, the ghost promised {promised}"));
        }

        /// <summary>A fresh level: nothing watched, no run under way, no hole open.</summary>
        private void ResetWormhole()
        {
            _promises.Clear();
            _firedPoses.Clear();
            _repeatMiss.Reset();
            _wormhole.Reset();
        }
    }
}
