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
    /// </summary>
    internal enum PowerupKind : byte
    {
        /// <summary>Not a power-up — the charge array's own default, and what "nothing granted" reads as.</summary>
        None = 0,

        /// <summary>
        /// Exchanges the muzzle slot with the one behind it (#392's own proof of the activation contract,
        /// the shape with the fewest moving parts) — deferring the ball about to fire by one shot. The
        /// queue's only reorder; everything else this game does to a magazine changes a slot's colour, never
        /// its place.
        /// </summary>
        Swap = 1,

        /// <summary>
        /// The anchor cut (#213): turns the round in the bore into a
        /// <see cref="BallKind.Cutter"/>, which destroys the whole storey of the ball it strikes instead of sticking, so what
        /// hung on that storey falls (#692); aimed where it would take more than the lower half of the cluster it is refused like an aim past the
        /// elevation clamp (<c>_cutterRefused</c>). Refused while the round is already a cutter or a wildcard (a wildcard turned into a cutter
        /// would be a charge spent to lose a wildcard).
        /// <para>
        /// The values run without a gap: a run's charges are an array indexed by them (<c>LevelRun.PowerupCharges</c>).
        /// </para>
        /// </summary>
        Cut = 2,
    }

    /// <summary>What is true of a <see cref="PowerupKind"/> whatever session holds it.</summary>
    internal static class PowerupKinds
    {
        /// <summary>
        /// Whether a press of <paramref name="kind"/> takes one of the level's charges. <b>The Swap takes none</b> (#1269,
        /// the owner's ruling of 2026-11-28): it is a control, pressed as often as the player likes, and the one "charge"
        /// a level that offers it starts with is only what its chip stands on. The Cut is spent.
        /// </summary>
        internal static bool Spends(PowerupKind kind) => kind != PowerupKind.Swap;
    }
}
