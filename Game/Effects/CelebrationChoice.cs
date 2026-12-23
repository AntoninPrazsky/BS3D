using Prazsky.Core.Render;

namespace BS3D.Effects
{
    /// <summary>
    /// Which celebration a won level gets (#1401), apart from <see cref="VictoryCelebration"/> so the tests hold it with no
    /// device: the scene's own show where <see cref="SceneCatalog.CelebratesItself"/> says so and the backdrop that draws it is
    /// drawn, and the fireworks everywhere else.
    /// </summary>
    internal static class CelebrationChoice
    {
        /// <param name="scene">The scene that is drawn, not the chapter's: Settings can change it.</param>
        /// <param name="backdropsBuilt">False on the Potato path, whose own low-poly settings have no show.</param>
        /// <param name="sceneryShown">Whether the Scenery row is on: with it off nothing of a scene's show would be seen.</param>
        internal static bool ByTheScene(SceneKind scene, bool backdropsBuilt, bool sceneryShown) =>
            backdropsBuilt && sceneryShown && SceneCatalog.CelebratesItself(scene);
    }
}
