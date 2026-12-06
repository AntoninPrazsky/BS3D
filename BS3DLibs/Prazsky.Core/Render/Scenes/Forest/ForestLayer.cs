namespace Prazsky.Core.Render
{
    /// <summary>
    /// The forest's separately drawn layers, for <see cref="SceneRenderer.ForestLayers"/> (#1099, #1122, #1102): the floor (the
    /// camera grid), its far ring and the bank the island sits in (#1102 split them out of the floor), the far stand, High and
    /// Ultra's dressing (the grown broadleaves' wood, their twigs, their leaf cards, the ferns, and the understorey whole, #1221), the bank's stones; and the host's wood
    /// (<see cref="ForestScatterRenderer.Layers"/>, which the host sets from the same value): the spruces, the needles on the near
    /// crowns (off draws those crowns' plain program), the rocks, stumps and dead wood, and what the host's wood and the dressing
    /// cast into the sun's map; and the lamps round the island (#1166: the host's <see cref="ForestLamps"/>, their lights on
    /// everything) and the wind turbine on the hills; and what seats every foot in the floor, the litter and the roots (#1224).
    /// Where the dressing has the bare wood (High and Ultra), <c>Spruces</c> and <c>Deadwood</c> are its stems, stones and dead wood too.
    /// </summary>
    [System.Flags]
    public enum ForestLayer
    {
        None = 0, Floor = 1, FarStand = 2, Broadleaves = 4, Twigs = 8, Leaves = 16, Ferns = 32, Stones = 64,
        Spruces = 128, Needles = 256, Deadwood = 512, WoodShadow = 1024, LeafShadow = 2048, FarRing = 4096, Bank = 8192,
        Lamps = 16384, Turbine = 32768, Understorey = 65536, Seats = 131072,
        All = Floor | FarStand | Broadleaves | Twigs | Leaves | Ferns | Stones | Spruces | Needles | Deadwood | WoodShadow | LeafShadow
            | FarRing | Bank | Lamps | Turbine | Understorey | Seats
    }
}
