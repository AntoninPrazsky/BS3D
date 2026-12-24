using System;

namespace Prazsky.Core.Render
{
    /// <summary>What a scene's water does to a ball that has gone under it: fades it into the water's colour over a depth.</summary>
    /// <param name="LevelY">The surface's mean height.</param>
    /// <param name="Depth">How far under it the ball is gone, world units.</param>
    /// <param name="Tint">The colour it goes into, linear.</param>
    /// <param name="DryRadius">Nearer the axis than this there is no water, whatever the height: the drain of the tropical island
    /// reaches down past the lagoon's level and stands in sand. 0 for water that is everywhere under its level.</param>
    public readonly record struct SubmergeFade(float LevelY, float Depth, Microsoft.Xna.Framework.Vector3 Tint, float DryRadius = 0f);

    /// <summary>
    /// <b>The water of a scene a ball can fall into</b> (#1361): the sea round the island and in its drain, the tropical
    /// lagoon inside its shore, the cavern's lake inside its banks. It says where the surface is and nothing else, as
    /// <see cref="SceneSolids"/> says where the ground is; <c>Prazsky.BS3D.Physics</c>' <c>WaterEntry</c> asks it whether a
    /// ball has gone through.
    /// <para>
    /// <b>One rule for all three: a ball that meets water does not float.</b> It goes through the surface, splashes there
    /// once, fades out just under it (<see cref="SceneRenderer.ApplySeaSubmerge"/>) and falls on to the hosts' kill plane,
    /// which takes it as it takes every ball. So no water has a bed a ball can reach: the sea and the lake never had one,
    /// and the lagoon's is left out of its collider (<see cref="SceneSolids.NO_BED_Y"/>).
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
            }, surface.Reach, surface.HeightAt);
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
    }
}
