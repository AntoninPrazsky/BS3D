using Prazsky.Core.Render;
using System.Numerics;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// <b>The island's area, and the rule that a ball which has once left it never attaches to the cluster: it is a miss</b> (the
    /// owner, 2026-12-25, #1441). This says where the area ends and nothing else; the host asks it after every step of every shot
    /// still in the air and decides the miss (<see cref="PhysicsWorld.DecideMiss"/>), after which the shot listens to nothing and
    /// cannot land, whatever it meets on its way back.
    /// <para>
    /// The rule has <b>three sides</b>, and a shot leaves by the first it meets:
    /// </para>
    /// <list type="bullet">
    /// <item><b>What it touches</b>: the island's stone, the drain and every solid of the scene spend it, a roof over the island
    /// included. That is the contact handler's (<see cref="BallContactEventHandler.ShotSpent"/>) and
    /// <see cref="SceneColliders.DecideStruck"/>'s, not this class's. The hanging glass is the exception (#432): a shot bounces
    /// off it and may still land on a ball.</item>
    /// <item><b>Out past the island</b>: over <see cref="RADIUS"/> from the axis and flying outward (#1325).</item>
    /// <item><b>Over the top of the field</b>: over the glass by <see cref="OVER_GLASS"/> and rising.</item>
    /// </list>
    /// <para>
    /// <b>⚠ Each bound asks which way the ball flies, not only where it is.</b> A gun of a big field stands past
    /// <see cref="RADIUS"/> and fires shots that start out there flying in; and one that stands near a glass come far down can fire
    /// from over the bound. Asked for the place alone, either would be a miss before it could land. There is no side downward: under
    /// the field is the island's stone, which spends a shot, and a shot through the drain's hole falls to the kill plane.
    /// </para>
    /// </summary>
    public static class IslandArea
    {
        /// <summary>
        /// How far from the island's axis the area reaches: past the island's own radius with a margin, so the island's floor, the
        /// one thing a ball could still meet, is behind a ball out here.
        /// </summary>
        public const float RADIUS = ArenaIsland.RADIUS + 3f;

        /// <summary>How far over the glass's upper face the area reaches, by a ball's centre.</summary>
        public const float OVER_GLASS = 3f;

        /// <summary>
        /// Whether a ball at <paramref name="at"/> with <paramref name="velocity"/> is leaving the area or is outside it and flying
        /// on: past the radius and outward, or over the glass and rising.
        /// </summary>
        /// <param name="at">The ball's centre, in world space.</param>
        /// <param name="velocity">Its velocity.</param>
        /// <param name="glassCentreY">World Y of the glass's centre <b>as it stands now</b>: it comes down over a level.</param>
        public static bool HasLeft(Vector3 at, Vector3 velocity, float glassCentreY) =>
            (at.X * at.X + at.Z * at.Z >= RADIUS * RADIUS && at.X * velocity.X + at.Z * velocity.Z > 0f)
            || (velocity.Y > 0f && at.Y >= CeilingPlate.TopFaceY(glassCentreY) + OVER_GLASS);
    }
}
