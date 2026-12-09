using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What of a scene is solid</b> (#1343): the outline a ball that leaves the island comes down on, as data with no
    /// physics in it. <c>Prazsky.BS3D.Physics</c>' <c>SceneColliders</c> turns it into statics; this library references no
    /// Bepu and says only where the ground is.
    /// <para>
    /// <b>The ground is the ground as drawn round the island</b>, not the terrain's field alone: the scene's
    /// <see cref="TerrainMirror"/> with whatever is banked over it at the island's foot (the bank of
    /// <see cref="IslandBerm"/>, the desert's drift), since that is where a ball that goes over the rim lands. A collider
    /// on the bare field would stand a ball up to a unit and a half inside the bank, and one in the desert 2.6 inside
    /// the drift, which is out of sight.
    /// </para>
    /// <para>
    /// <b>A scene opts in</b> (<see cref="Backdrop.TryGetSolids"/>, false by default): a collider that disagrees with the
    /// picture, a ball lying in the air or sunk in the ground, reads worse than a ball that passes through, so a scene
    /// gets one only once it has been checked against its picture. The factories here are what the backdrops call with
    /// their live configs and seeds, and what the logic tests call with the defaults, so the tests stand a ball on the
    /// very ground the game builds.
    /// </para>
    /// <para>
    /// ⚠ What the mirrors leave out, the collider leaves out: the meadow's water (the mirror is the brook's and the
    /// pond's bed, so a ball sinks under the surface), the aurora's snow collars round the trunks, and the straight
    /// facets a coarse camera grid draws between its vertices where the field is curved (the meadow's cells are 5.5 units).
    /// </para>
    /// </summary>
    public sealed class SceneSolids
    {
        /// <summary>The world Y of the ground as drawn, banks included, over a world point.</summary>
        public Func<float, float, float> Ground { get; }

        /// <param name="ground">The world Y of the ground as drawn over a world point.</param>
        public SceneSolids(Func<float, float, float> ground)
        {
            Ground = ground ?? throw new ArgumentNullException(nameof(ground));
        }

        /// <summary>The meadow: its carved field under the bank its scatter builds (<see cref="MeadowScatter"/>).</summary>
        /// <param name="scatterSeed">The seed the scatter was built with, which rolls the bank's wander.</param>
        internal static SceneSolids Meadow(MeadowSceneConfig config, int scatterSeed) =>
            UnderBank((x, z) => TerrainMirror.Meadow(x, z, config), scatterSeed);

        /// <summary>The mountains: the range under the bank of scree and snow (<see cref="IslandBermPlanting"/>).</summary>
        /// <param name="bermSeed">The seed the bank was built with.</param>
        internal static SceneSolids Mountain(MountainSceneConfig config, int bermSeed) =>
            UnderBank((x, z) => TerrainMirror.Mountain(x, z, config), bermSeed);

        /// <summary>The desert: the dunes under the drift the wind banks against the drum (<see cref="SandDriftMesh"/>).</summary>
        internal static SceneSolids Desert(DesertSceneConfig config)
        {
            Vector2 wind = new(config.Wind.X, config.Wind.Y);
            return new SceneSolids((x, z) =>
                MathF.Max(TerrainMirror.Desert(x, z, config), ArenaIsland.SandDriftSurfaceY(wind, x, z)));
        }

        /// <summary>The aurora: its snowfield as drawn, whose bank against the drum is in the field itself.</summary>
        /// <param name="ground">The snow's height, mounds and all (<c>AuroraBackdrop.GroundHeight</c>).</param>
        internal static SceneSolids Aurora(Func<float, float, float> ground) => new(ground);

        //The field with the island's bank over it, as everything planted on the bank stands (IslandBerm.SurfaceY)
        private static SceneSolids UnderBank(Func<float, float, float> field, int bankSeed) =>
            new((x, z) => MathF.Max(field(x, z), IslandBerm.SurfaceY(field, bankSeed, x, z)));
    }
}
