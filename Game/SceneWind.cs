using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;

namespace BS3D
{
    /// <summary>
    /// <b>How hard the air would push on the hanging cluster in each scene</b> (#95), <b>and that it pushes on nobody's</b>:
    /// no player's session has a wind, on any tier or render path (<see cref="ForSession"/>), because a force in the
    /// simulation that some players had and others did not made one level two (#1427). Whether the air moves the cluster
    /// again, in a form that is the same for everybody, is #1430. Until then the table is a testing lever's:
    /// <c>wind=&lt;scale&gt;</c> on the command line hangs a level in it for a look or a measurement. The wind the shaders draw
    /// (grass, snow, swell) is a drawing, and none of this.
    /// <para>
    /// A scene's grass, snow and spray are combed along its own <c>Wind</c> heading; this gives the balls the same heading
    /// and a strength, so that the cluster sways the way the world around it says the air is moving.
    /// </para>
    /// <para>
    /// <b>The strengths are one column of numbers and a master scale, and they are judgements, not measurements.</b> They
    /// are accelerations at the top of a gust (see <see cref="WindField"/>) in units per second squared, gravity being
    /// 9.8, and they are <b>small on purpose</b>: how far a cluster sways depends far more on the level than on the wind —
    /// at the mountains' 0.16 the most compliant level shipped (Helix) sways its lowest balls about a unit, a tall stiff
    /// one (Pagoda) half of that, the 975-ball Spyglass a tenth, and a flat picture (Pennant, Heart) not at all —
    /// and at three times that the compliant ones swung five units and resonated with the gust. The mountains and the
    /// storm are the windy ones (the mountains' snow is combed at four times the speed of the meadow's grass); the
    /// desert, the sea and the ice have steady air; the ground scenes and the beach a light one; and the scenes with no
    /// air at all (space, the Moon, Mars's thin dust, the cavern, the dream, the Grid, the Big Top's hall) none.
    /// <see cref="MASTER_SCALE"/> moves every scene at once, one row moves one, and <c>wind=</c>'s scale multiplies the lot.
    /// </para>
    /// </summary>
    internal static class SceneWind
    {
        /// <summary>
        /// Multiplies every scene's strength: the one dial for "the sway is too much" or "too little" before a scene's
        /// own row is touched. 1 is the table as written.
        /// </summary>
        internal const float MASTER_SCALE = 1f;

        /// <summary>
        /// The ground heading used where a scene's config carries none (the aurora's forest, the cities, the volcano's
        /// fountains' own air): the mean of the headings the scenes that do have one share, all within twenty degrees of
        /// each other — mostly across the screen, so the sway reads from the play camera as a lean to one side and back.
        /// </summary>
        private static readonly Vector2 SHARED_HEADING = new(0.87f, 0.5f);

        /// <summary>The acceleration at the top of a gust in <paramref name="scene"/>, before <see cref="MASTER_SCALE"/>.</summary>
        internal static float Strength(SceneKind scene) => scene switch
        {
            SceneKind.Mountain => 0.16f,
            SceneKind.Storm => 0.18f,
            SceneKind.Polar => 0.11f,
            SceneKind.Sea => 0.10f,
            SceneKind.Volcano => 0.09f,
            SceneKind.Desert => 0.08f,
            SceneKind.Outback => 0.08f,
            SceneKind.Tropical => 0.07f,
            SceneKind.Savanna => 0.06f,
            SceneKind.Meadow => 0.06f,
            SceneKind.City => 0.05f,
            SceneKind.NeonCity => 0.05f,
            SceneKind.Forest => 0.04f,
            SceneKind.Aurora => 0.035f,
            _ => 0f, //space, the Moon, Mars, the cavern, the dream, the Grid and the Big Top: no air to move
        };

        /// <summary>
        /// The wind a session hangs its level in: <b>none</b>, in every scene, unless the command line's testing word asks for
        /// the table. <b>The one place this is decided, and it takes neither the quality tier nor the render path</b>, so
        /// that neither can decide it: what is played is the same for every player (<see cref="QualityPreset"/>, #1427).
        /// </summary>
        /// <param name="scene">The scene the level plays in.</param>
        /// <param name="renderer">The live renderer, for the scene's own heading; null (the Potato path has none) falls back to the shared one.</param>
        /// <param name="testingScale">What <c>wind=</c> said, or null when the word is absent, which is every player's run. 0 is no wind either.</param>
        internal static WindField ForSession(SceneKind scene, SceneRenderer renderer, float? testingScale) =>
            testingScale is float scale ? For(scene, renderer, scale) : WindField.None;

        /// <summary>
        /// The table's wind for <paramref name="scene"/> with the renderer's own heading for it, or <see cref="WindField.None"/>
        /// for a scene without air. Built once when a level is installed and read once a physics step.
        /// </summary>
        /// <param name="scene">The scene the level plays in.</param>
        /// <param name="renderer">The live renderer, for the scene's own heading; null falls back to the shared one.</param>
        /// <param name="scale">The <c>wind=</c> testing argument's multiplier, 1 for the table as written.</param>
        private static WindField For(SceneKind scene, SceneRenderer renderer, float scale)
        {
            float strength = Strength(scene) * MASTER_SCALE * scale;
            if (strength <= 0f) return WindField.None;

            Vector2 heading = Heading(scene, renderer) ?? SHARED_HEADING;
            return new WindField(new System.Numerics.Vector2(heading.X, heading.Y), strength);
        }

        /// <summary>The heading the scene's own config combs its grass, snow or swell along, or null when it has none.</summary>
        private static Vector2? Heading(SceneKind scene, SceneRenderer renderer)
        {
            Vec2? wind = renderer?.GetSceneConfig(scene) switch
            {
                DesertSceneConfig c => c.Wind,
                ForestSceneConfig c => c.Wind,
                MeadowSceneConfig c => c.Wind,
                SavannaSceneConfig c => c.Wind,
                SeaSceneConfig c => c.Wind,
                PolarSceneConfig c => c.Wind,
                MountainSceneConfig c => c.Snow.Wind,
                OutbackSceneConfig c => c.Air.Wind,
                StormSceneConfig c => c.Air.Wind,
                TropicalSceneConfig c => c.Terrain.Wind,
                VolcanoSceneConfig c => c.Wind,
                _ => null,
            };

            return wind?.ToVector2();
        }
    }
}
