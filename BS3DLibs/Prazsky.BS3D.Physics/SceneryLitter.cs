using System;
using System.Collections.Generic;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// The balls lying on the scenery, and how many may (#1343). With <see cref="SceneColliders"/> under it a ball that
    /// leaves the island no longer reaches the kill plane: it comes down on the scene's ground and stays there, a miss the
    /// player can still see. Nothing else would ever take it, so this does once there are too many: past
    /// <see cref="CAP"/> the ball that has been down the longest dissolves in the dither a released ball goes out in
    /// (<see cref="PhysicsBall.Vanish"/>, over <see cref="LooseBallTimeout.VANISH_SECONDS"/>) and is retired.
    /// <para>
    /// <b>A count and not a clock.</b> A ball at rest costs nothing (its body sleeps and it is one more instance), and a
    /// field the player has shot bare with a meadow of misses round it is the picture the colliders are there for; what
    /// has to be bounded is how many bodies a long level can leave out there. So nothing goes for having lain long, only
    /// for being one too many.
    /// </para>
    /// <para>
    /// <b>Once a frame, between two calls</b>: <see cref="Begin"/>, then <see cref="LooseBallTimeout.Cull"/> for every
    /// loose ball the host holds (which asks <see cref="Visit"/>), then <see cref="End"/>, which is where the count is
    /// known and the balls over it are told to go. A host builds one only for a world it built the scene's colliders
    /// in: without ground under them, two balls touching past the island's edge are in the air and on their way to the
    /// kill plane.
    /// </para>
    /// <para>
    /// <b>Its going counts nothing</b>, as a released ball's does not: a shot that is down has touched the ground, which
    /// spent it (<see cref="BallContactEventHandler"/>), or was decided a miss as it left the island.
    /// </para>
    /// </summary>
    public sealed class SceneryLitter
    {
        /// <summary>
        /// How many balls may lie on the scenery at once: what bounds the bodies a long level, or a drop that goes over
        /// the edge instead of down the drain, can leave out there. A look as much as a budget (sixty sleeping bodies
        /// cost the step nothing): the figure is where the ground round the island starts to read as littered.
        /// </summary>
        public const int CAP = 60;

        //A dissolve that has begun and not yet advanced: any value over zero is "begun" to every reader of Vanish
        private const float BEGUN = 1e-6f;

        private static readonly Comparison<PhysicsBall> LongestDownFirst = (a, b) => b.GroundSeconds.CompareTo(a.GroundSeconds);

        //The balls down and not yet going, as of this frame's visits
        private readonly List<PhysicsBall> _down = new(CAP * 2);

        /// <summary>How many balls were down on the scenery and not going at the last <see cref="End"/>.</summary>
        public int Lying { get; private set; }

        /// <summary>Opens a frame's visits.</summary>
        public void Begin() => _down.Clear();

        /// <summary>
        /// One loose ball, once a frame: whether it is down on the scenery, and so this class's to decide rather than the
        /// field timeout's, and through <paramref name="gone"/> whether it has dissolved the whole way and must be
        /// retired now. A ball that has come down stays this class's whatever it does next.
        /// </summary>
        /// <param name="ball">A shot or a released ball the host holds.</param>
        /// <param name="seconds">What the world lived through this frame, zero under a pause.</param>
        /// <param name="gone">Whether the ball's dissolve has run and the host must retire it.</param>
        public bool Visit(PhysicsBall ball, float seconds, out bool gone)
        {
            gone = false;
            if (ball.GroundSeconds <= 0f && !SceneColliders.IsDown(ball.BallReference)) return false;

            ball.GroundSeconds += seconds;

            //A dissolve already running is carried on here, wherever it began: a released ball that was going in the
            //field when it rolled off the island goes on going at the same pace
            if (ball.Vanish > 0f)
            {
                ball.Vanish = MathF.Min(1f, ball.Vanish + seconds / LooseBallTimeout.VANISH_SECONDS);
                gone = ball.Vanish >= 1f;
                return true;
            }

            _down.Add(ball);
            return true;
        }

        /// <summary>
        /// Closes a frame's visits: with more balls down than <see cref="CAP"/>, the ones that have been down the longest
        /// begin to go, all of them at once (a drop that puts eighty over the edge sheds twenty together, at any frame
        /// rate). The sort runs only on such a frame.
        /// </summary>
        public void End()
        {
            int over = _down.Count - CAP;
            Lying = Math.Min(_down.Count, CAP);
            if (over <= 0) return;

            _down.Sort(LongestDownFirst);
            for (int i = 0; i < over; i++) _down[i].Vanish = BEGUN;
        }
    }
}
