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
}
