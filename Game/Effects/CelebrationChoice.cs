using Prazsky.Core.Render;

namespace BS3D.Effects
{
    /// <summary>What the result page's opening look at a celebration is (<c>OpeningLook</c>).</summary>
    internal enum CelebrationLook
    {
        /// <summary>A glance up from the orbit: at the fireworks, and at a sky with none.</summary>
        Up,

        /// <summary>From further out and low, over the big top's stage and then up.</summary>
        OverTheStage,

        /// <summary>From as far out as the cavern's open air reaches, over its lake and then up at its vault.</summary>
        OverTheLake
    }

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
        /// How the result page looks at the show of <paramref name="scene"/> (<c>OpeningLook</c>): two shows have something the page must
        /// keep in the frame before it looks up, the big top's sparks round the tub's rim (#1401) and the cavern's beams along
        /// its shore, with their image in the lake (#1402). The fireworks are overhead.
        /// </summary>
        internal static CelebrationLook Look(SceneKind scene) => scene switch
        {
            SceneKind.Circus => CelebrationLook.OverTheStage,
            SceneKind.Cavern => CelebrationLook.OverTheLake,
            _ => CelebrationLook.Up
        };

        /// <summary>
        /// Whether the campaign's result page, which the finale held back (<c>CampaignFinalePage</c>), is owed the scene's show a
        /// second time: the first went by behind the lettering's scrim, and the page's look up would rise to a roof at rest.
        /// Not when the finale was skipped and the page came in the show's first half: what is left of it covers the look.
        /// </summary>
        internal static bool AgainOverThePage(bool running, float seconds, float length) => !running || seconds > 0.5f * length;
    }
}
