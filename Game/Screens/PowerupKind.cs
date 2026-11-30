using Prazsky.BS3D.GameStructure;

namespace BS3D.Screens
{
    /// <summary>
    /// A player-side, session-scoped resource the player activates by choice — orthogonal to both
    /// <see cref="Prazsky.BS3D.GameStructure.BallType"/> and <see cref="Prazsky.BS3D.GameStructure.BallKind"/>
    /// (#392). Activating one does not create a new kind of ball; it reaches into the existing gun/magazine
    /// machinery instead (a future direct-state kind, touching some other subsystem with no shot involved at
    /// all, is explicitly out of #392's own scope). A small byte enum, the same closed-set idiom every other
    /// axis in this codebase already is.
    /// <para>
    /// The values run without a gap: a run's charges are an array indexed by them (<c>LevelRun.PowerupCharges</c>).
    /// </para>
    /// </summary>
    internal enum PowerupKind : byte
    {
        /// <summary>Not a power-up — the charge array's own default, and what "nothing granted" reads as.</summary>
        None = 0,

        /// <summary>
        /// The Prism (#1273): turns the round in the bore into a <see cref="BallKind.Wildcard"/>, the rainbow ball, which
        /// takes the colour that completes a group where it lands. Named for what it does to plain light, and not "the
        /// Rainbow": a power-up and a special ball never share a word (#765). Refused while the round is already a rainbow
        /// ball or a cutter (a charge spent to lose the other tool's round) or no shot is left to fire it with.
        /// </summary>
        Prism = 1,

        /// <summary>
        /// The anchor cut (#213): turns the round in the bore into a
        /// <see cref="BallKind.Cutter"/>, which destroys the whole storey of the ball it strikes instead of sticking, so what
        /// hung on that storey falls (#692); aimed where it would take more than the lower half of the cluster it is refused like an aim past the
        /// elevation clamp (<c>_cutterRefused</c>). Refused while the round is already a cutter or a wildcard (a wildcard turned into a cutter
        /// would be a charge spent to lose a wildcard).
        /// </summary>
        Cut = 2,
    }
}
