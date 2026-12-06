namespace Prazsky.Core.Render
{
    /// <summary>
    /// The mountain's separately drawn layers, for <see cref="SceneRenderer.MountainLayers"/> (#1035): the range (the camera
    /// grid), its far ring, the bank's planting and the falling snow.
    /// </summary>
    [System.Flags]
    public enum MountainLayer { None = 0, Range = 1, FarRing = 2, Berm = 4, Snow = 8, All = Range | FarRing | Berm | Snow }
}
