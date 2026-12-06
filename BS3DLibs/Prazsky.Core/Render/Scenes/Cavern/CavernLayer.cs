namespace Prazsky.Core.Render
{
    /// <summary>
    /// The cavern's separately drawn layers, for <see cref="SceneRenderer.CavernLayers"/> (#1029): the rock shell, the
    /// formations, the crystals, the glowworms, the shafts of light and the lake's mirror (High and Ultra's alone).
    /// </summary>
    [System.Flags]
    public enum CavernLayer
    {
        None = 0, Rock = 1, Formations = 2, Crystals = 4, Glowworms = 8, Shafts = 16, Reflection = 32,
        All = Rock | Formations | Crystals | Glowworms | Shafts | Reflection
    }
}
