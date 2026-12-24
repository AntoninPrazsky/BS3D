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

        /// <summary>
        /// Whether a scene's own show has something on the stage that the result page must keep in the frame before it looks up
        /// (<c>OpeningLook</c>): the big top's sparks round the tub's rim. The cavern's is on its shore and in its vault, and the
        /// fireworks are overhead.
        /// </summary>
        internal static bool OverTheStage(SceneKind scene) => scene == SceneKind.Circus;

        /// <summary>
        /// Whether the campaign's result page, which the finale held back (<c>CampaignFinalePage</c>), is owed the scene's show a
        /// second time: the first went by behind the lettering's scrim, and the page's look up would rise to a roof at rest.
        /// Not when the finale was skipped and the page came in the show's first half: what is left of it covers the look.
        /// </summary>
        internal static bool AgainOverThePage(bool running, float seconds, float length) => !running || seconds > 0.5f * length;
    }
}
