using Prazsky.Core.Render;
using System.Numerics;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// The moment a ball goes into a scene's water (#1361), the one rule both hosts ask and the tests run: a ball whose centre is
    /// under the surface (<see cref="SceneWater"/>) and was not is wet from then on (<see cref="PhysicsBall.Wet"/>), and splashes
    /// once, where it went through. Nothing else happens to it: it falls on, fades out just under the surface and is taken by the
    /// kill plane as every ball is, so a miss is counted and a drop is filmed as they always were.
    /// </summary>
    public static class WaterEntry
    {
        /// <summary>
        /// How far under the surface, over what it can have fallen this frame, a ball may be found and still have gone in just now, in
        /// world units: a wave's rise over a frame and what gravity adds. Deeper than that it was never seen above this water: the scene
        /// was changed over a ball already falling, and a splash for it would come out of nowhere.
        /// </summary>
        public const float SLACK = 0.6f;

        /// <summary>A ball sinking slower than this, in world units a second, makes no splash: a wave has risen over it.</summary>
        public const float MIN_FALL = 0.5f;

        /// <summary>
        /// Asked once a frame for every loose ball, after the world has stepped and before the cull.
        /// </summary>
        /// <param name="time">The scene's clock, on which its water is drawn.</param>
        /// <param name="seconds">What the world lived through this frame.</param>
        /// <param name="at">Where the ball went through the surface.</param>
        /// <param name="speed">How fast it was falling, world units a second.</param>
        /// <returns>True on the one frame the ball splashes.</returns>
        public static bool Splashes(PhysicsBall ball, SceneWater water, float time, float seconds, out Vector3 at, out float speed)
        {
            at = default;
            speed = 0f;
            if (ball.Wet) return false;

            Vector3 position = ball.BallReference.Pose.Position;

            //The height first: it turns nearly every ball away without asking the scene anything
            if (position.Y >= water.LevelY + water.Reach || !water.Covers(position.X, position.Z)) return false;

            float surface = water.SurfaceAt(position.X, position.Z, time);
            if (position.Y >= surface) return false;

            ball.Wet = true;

            Vector3 velocity = ball.BallReference.Velocity.Linear;
            float fall = -velocity.Y, depth = surface - position.Y;
            if (fall < MIN_FALL || depth > fall * seconds + SLACK) return false;

            //Back along its way to the surface: a frame's fall is up to half a unit, and the ring must stand where it went in
            at = position - velocity * (depth / fall);

            //One that came in over the shore was over dry land there, and no splash stands on a bank
            if (!water.Covers(at.X, at.Z)) at = position;
            at.Y = surface;
            speed = fall;
            return true;
        }
    }
}
