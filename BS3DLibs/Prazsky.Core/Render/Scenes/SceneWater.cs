using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>What a scene's water does to a ball that has gone under it: fades it into the water's colour over a depth.</summary>
    /// <param name="LevelY">The surface's mean height.</param>
    /// <param name="Depth">How far under it the ball is gone, world units.</param>
    /// <param name="Tint">The colour it goes into, linear.</param>
    /// <param name="Middle">The middle (x, z) of the circle the water ends at: what lies under the level past it is dry.</param>
    /// <param name="Radius">That circle's radius: the lagoon's shore, since the tropical island's drain reaches down past its level and
    /// stands in sand. 0 for water that is everywhere under its level.</param>
    /// <param name="Within">Whether the water is inside the circle and not outside it: the meadow's pond, whose level stands over the
    /// whole meadow's floor.</param>
    public readonly record struct SubmergeFade(float LevelY, float Depth, Vector3 Tint, Vector2 Middle = default, float Radius = 0f,
        bool Within = false);

    /// <summary>
    /// <b>The water of a scene a ball can fall into</b> (#1361): the sea round the island and in its drain, the tropical
    /// lagoon inside its shore, the cavern's lake inside its banks, the meadow's pond inside its shore (#1412). It says where the surface is and nothing else, as
    /// <see cref="SceneSolids"/> says where the ground is; <c>Prazsky.BS3D.Physics</c>' <c>WaterEntry</c> asks it whether a
    /// ball has gone through.
    /// <para>
    /// <b>One rule for all of them: a ball that meets water does not float.</b> It goes through the surface, splashes there
    /// once, fades out just under it (<see cref="SceneRenderer.ApplySeaSubmerge"/>) and falls on to the hosts' kill plane,
    /// which takes it as it takes every ball. So no water has a bed a ball can reach: the sea and the lake never had one,
    /// and the lagoon's and the pond's are left out of their colliders (<see cref="SceneSolids.NO_BED_Y"/>). What is
    /// shallower than a ball can go under in holds it: the lagoon's waterline, and the whole of the meadow's brook.
    /// </para>
    /// </summary>
    public sealed class SceneWater
    {
        private readonly Func<float, float, bool> _covers;
        private readonly Func<float, float, float, float> _surface;

        /// <summary>The surface's mean height, world Y.</summary>
        public float LevelY { get; }

        /// <summary>How far the surface can stand off <see cref="LevelY"/>, world units; 0 for still water.</summary>
        public float Reach { get; }

        /// <summary>
        /// Whether the scene is drawn for a lens that has gone under this water: the sea's murk, its fish and the light in it. Any
        /// other water is a surface seen from above and is not there from below, so a ball's splash hangs in the air
        /// (<see cref="OnlySeenFromAbove"/>).
        /// </summary>
        public bool DrawnFromBelow { get; private init; }

        /// <summary>Whether a camera that follows balls down the drain has to stay over this water: it stands under the drain, and
        /// it is not drawn from below (the cavern's lake). The lagoon and the pond are off to the side of the island.</summary>
        public bool OnlySeenFromAbove => !DrawnFromBelow && Covers(0f, 0f);

        /// <param name="levelY">The surface's mean height.</param>
        /// <param name="covers">Whether there is water over a world point (x, z).</param>
        /// <param name="reach">How far the surface can stand off its mean height.</param>
        /// <param name="surface">The surface's height at (x, z, time), or null for water that lies flat.</param>
        public SceneWater(float levelY, Func<float, float, bool> covers, float reach = 0f, Func<float, float, float, float> surface = null)
        {
            LevelY = levelY;
            _covers = covers ?? throw new ArgumentNullException(nameof(covers));
            Reach = reach;
            _surface = surface;
        }

        /// <summary>Whether there is water over the world point (<paramref name="x"/>, <paramref name="z"/>): false on the
        /// beach, on the cave's floor and inside the island.</summary>
        public bool Covers(float x, float z) => _covers(x, z);

        /// <summary>The surface's height there at <paramref name="time"/>, on the clock the scene is drawn on (<see cref="SceneFrame.Time"/>).</summary>
        public float SurfaceAt(float x, float z, float time) => _surface?.Invoke(x, z, time) ?? LevelY;

        /// <summary>The sea: all round the island, and the pool standing in its drain.</summary>
        internal static SceneWater Sea(SeaSceneConfig config, SeaSurface surface)
        {
            float pool = SeaBackdrop.PoolRadius(config.LevelY), hole = ArenaIsland.TERRAIN_HOLE_RADIUS;
            return new SceneWater(config.LevelY, (x, z) =>
            {
                float fromAxis = MathF.Sqrt(x * x + z * z);
                return fromAxis < pool || fromAxis > hole;
            }, surface.Reach, surface.HeightAt) { DrawnFromBelow = true };
        }

        /// <summary>The lagoon: where the sand lies under its level, past the shore. The hollow the drain stands in is under
        /// the level too and is dry, so nothing nearer than the water is drawn counts.</summary>
        internal static SceneWater Lagoon(TropicalSceneConfig config, SeaSurface surface)
        {
            float level = config.Water.LevelY, shore = TropicalBackdrop.WaterClipRadius(config);
            return new SceneWater(level, (x, z) => x * x + z * z > shore * shore && TerrainMirror.Tropical(x, z, config) < level,
                surface.Reach, surface.HeightAt);
        }

        /// <summary>The cavern's lake: where the hall's floor lies under it, the middle under the drain included.</summary>
        internal static SceneWater Lake(CavernChamber chamber) =>
            new(chamber.WaterY, (x, z) => chamber.FloorHeight(x, z) < chamber.WaterY);

        /// <summary>
        /// The meadow's pond (#1412): inside its shore (<see cref="MeadowPath.PondShore"/>), where the crater cut for it lies under its
        /// level (<see cref="MeadowCarve.Height(float, float, MeadowSceneConfig)"/>). Not wherever the ground lies under that level: the
        /// meadow round the island lies four units under it, and dry.
        /// <para>
        /// <b>The brook that runs into it is ground.</b> It is <see cref="MeadowCarve.BROOK_BED"/> deep in the middle, a ball is a unit
        /// across, so every one comes to rest in it half out of the water and in sight. Counted as water, a third of those that
        /// came down in it from 6 units and more would splash, by where they met the bed, and then lie there: a splash says the
        /// ball is gone.
        /// </para>
        /// </summary>
        internal static SceneWater Pond(MeadowSceneConfig config)
        {
            float level = MeadowCarve.PondWaterLevel(config);
            (float cx, float cz) = MeadowPath.PondCentre(config);
            float widest = config.PondRadius * MeadowPath.POND_OUTLINE_MAX;
            return new SceneWater(level, (x, z) =>
            {
                //Every ball going down the drain is under the level and asks this, so the pond's own circle turns it away first
                float dx = x - cx, dz = z - cz;
                return dx * dx + dz * dz < widest * widest
                    && MeadowPath.PondShore(x, z, config) < 0f && MeadowCarve.Height(x, z, config) < level;
            });
        }
    }
}
