namespace Prazsky.Core.Render
{
    /// <summary>
    /// The meadow's separately drawn layers, for <see cref="SceneRenderer.MeadowLayers"/> (#1028): the field (the camera grid
    /// and its far ring), the brook's and the pond's cut (the patch and the bed), the planting and the water, and the shade
    /// the planting lays on the grass on High and Ultra (#1340, <see cref="MeadowShadeMap"/>), and the grass and the flowers
    /// standing up near the lens on the same tiers (<see cref="MeadowBlades"/>, <see cref="MeadowFlowers"/>), the butterflies
    /// over them (<see cref="MeadowButterflies"/>), the dragonflies over the water (<see cref="MeadowDragonflies"/>), the
    /// pollen in the air (<see cref="MeadowSceneConfig.Pollen"/>, drawn after the cluster), the bees at the flowers
    /// (<see cref="MeadowBees"/>) and the sun's shafts (<see cref="SunShafts"/>, which the frame's resolve adds).
    /// </summary>
    [System.Flags]
    public enum MeadowLayer { None = 0, Field = 1, Cut = 2, Plants = 4, Water = 8, FarRing = 16, Shade = 32, Blades = 64,
        Flowers = 128, Butterflies = 256, Dragonflies = 512, Pollen = 1024, Bees = 2048, Shafts = 4096,
        All = Field | Cut | Plants | Water | FarRing | Shade | Blades | Flowers | Butterflies | Dragonflies | Pollen | Bees | Shafts }
}
