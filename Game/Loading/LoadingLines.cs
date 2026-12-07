using Prazsky.Core.Render;

namespace BS3D.Loading
{
    /// <summary>
    /// What the loading screen prints as each scene's backdrop is built (#1329). The game's words, not the engine's: the
    /// player is not technical and does not want to be, so a line says what the scene is getting ready to be, never what
    /// the code is doing.
    /// </summary>
    internal static class LoadingLines
    {
        /// <summary>The line for <paramref name="kind"/>'s backdrop. The two cities are the host's and say their own.</summary>
        public static string Scene(SceneKind kind) => kind switch
        {
            SceneKind.Sea => "Filling the sea",
            SceneKind.Desert => "Raking the dunes",
            SceneKind.Polar => "Freezing the polar sea",
            SceneKind.Outback => "Baking the outback",
            SceneKind.Tropical => "Planting the palms",
            SceneKind.Volcano => "Stoking the volcano",
            SceneKind.Mars => "Dusting off Mars",
            SceneKind.Storm => "Brewing the storm",
            SceneKind.Savanna => "Waking the savanna",
            SceneKind.Mountain => "Piling up the mountains",
            SceneKind.Meadow => "Mowing the meadow",
            SceneKind.Forest => "Growing the forest",
            SceneKind.Space => "Hanging up the stars",
            SceneKind.Dream => "Daydreaming",
            SceneKind.Cavern => "Digging the cavern",
            SceneKind.Moon => "Rolling out the moon",
            SceneKind.Aurora => "Lighting the aurora",
            SceneKind.Grid => "Drawing the grid",
            SceneKind.Circus => "Raising the big top",
            _ => "Switching on the city",
        };
    }
}
