using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Which of the arena's five members <see cref="ArenaIsland"/> puts out — a <b>measurement</b> surface, not
    /// a look setting, and the only thing on this type that is not a fixed figure.
    /// <para>
    /// It exists because #151 could not otherwise be answered. The arena measured at roughly 27 ms of a 42 ms
    /// frame on the weakest machine, in every scene, and every candidate for <i>which</i> member carries that
    /// — the stone's seven-octave relief, the triplanar taps, the translucent drain over an opaque pit both
    /// drawn <see cref="RasterizerState.CullNone"/>, the metallic beads — was a suspect with no way to take it
    /// out of the frame and look. #155 is the standing reminder of why guessing is not enough: removing
    /// Cavern's entire second <c>ShadeWall</c> call moved its frame time by 0.03 ms.
    /// </para>
    /// <para>
    /// The Testbed's <c>arena=</c> argument drives it (<c>arena=all,-glass</c> and so on). Nothing else sets
    /// it, so every shipped frame draws <see cref="All"/>.
    /// </para>
    /// </summary>
    [Flags]
    public enum ArenaMembers
    {
        /// <summary>Nothing at all — the arena's whole contribution to the frame, in one subtraction.</summary>
        None = 0,

        /// <summary>The dressed stone top and the coping that finishes it (<see cref="IslandMesh.Cap"/>).</summary>
        Cap = 1,

        /// <summary>The cast-concrete drum under the stone (<see cref="IslandMesh.Body"/>).</summary>
        Drum = 2,

        /// <summary>The dark pit shaft behind the glass — drawn in the solid-terrain scenes only either way.</summary>
        Pit = 4,

        /// <summary>The two polished-gold beads ringing the drain's circles.</summary>
        Rims = 8,

        /// <summary>The translucent glass drain funnel.</summary>
        Glass = 16,

        /// <summary>Every member, which is what the game always draws.</summary>
        All = Cap | Drum | Pit | Rims | Glass
    }
}
