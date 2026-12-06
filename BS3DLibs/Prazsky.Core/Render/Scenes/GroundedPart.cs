using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Which of a scene's grounded translucents a draw is for (<see cref="SceneRenderer.DrawGrounded"/>). They write no depth,
    /// so their place in the frame decides what covers them, and no single place is right for a ring of fires with the lens
    /// outside it: one the lens looks at past the arena has to be in the copy the ceiling's glass bends, which is taken before
    /// the gun and the cluster are drawn (#641), and one it looks at the arena across has to come after both, or they paint
    /// over it (#1266).
    /// </summary>
    public enum GroundedPart
    {
        /// <summary>All of them at once, after the scene: a host whose ceiling's pane bends nothing (the Testbed, the editor).</summary>
        All,

        /// <summary>Those nothing in the arena can be behind, with the setting, before the copy of the frame is taken.</summary>
        BehindArena,

        /// <summary>Those nothing in the arena can be in front of, after the last of the screen's own draws.</summary>
        BeforeArena
    }

    /// <summary>Which of the two parts a thing standing round the island belongs to.</summary>
    internal static class GroundedParts
    {
        /// <summary>
        /// Whether what stands at <paramref name="position"/> is something the <paramref name="lens"/> looks at the arena across:
        /// the lens is farther out on its bearing than anything in the arena. That upright plane at the island's edge parts the
        /// two: what is asked about is outside it whole and the arena inside, so from a lens beyond it nothing in the arena can
        /// cover it, and from one within it, it can cover nothing in the arena. The savanna's fires (#1266,
        /// <c>CampfireOrderTests</c> holds them to being outside) and the sea's breakers (#1267), which are asked about by the foot of
        /// the wall they strike: their mist drifts in over the rim, thin by then.
        /// </summary>
        public static bool StandsBeforeArena(Vector3 position, Vector3 lens) =>
            lens.X * position.X + lens.Z * position.Z > ArenaIsland.RADIUS * MathF.Sqrt(position.X * position.X + position.Z * position.Z);
    }
}
