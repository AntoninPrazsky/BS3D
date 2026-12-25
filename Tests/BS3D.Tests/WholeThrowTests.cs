using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core;
using Prazsky.Core.Render;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Which scenes' sun maps take in the whole throw (<see cref="Backdrop.WholeThrow"/>, #1408), and that where they do no
    /// shadow a lens of the game sees is cut by the map's near plane. The arithmetic over any ground is the meadow's
    /// (<see cref="MeadowSunTests"/>); here it is asked of what stands in each scene. Each seen to fail on a mutation, named at
    /// the test.
    /// </summary>
    public class WholeThrowTests
    {
        //The part of the map's window whose shadows are asked after: short of the 6 % Shadows.fxh fades them out over
        private const float WINDOW = 0.94f;

        /// <summary>
        /// The five that were photographed with it and are right with it, and no other: a scene that turns it on gets shadows
        /// it did not draw, and is looked at for them first (docs/rendering/sun-shadows.md says what was found in each). Fails
        /// with any one of the five off, and with the mountains' on.
        /// </summary>
        [Fact]
        public void TheScenesThatTakeInTheWholeThrowAreTheOnesLookedAt()
        {
            Backdrop[] backdrops = typeof(Backdrop).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Backdrop)) && !t.IsAbstract)
                .Select(t => (Backdrop)RuntimeHelpers.GetUninitializedObject(t)).ToArray();

            //Every scene but the two cities, which are the host's
            Assert.Equal(Enum.GetValues<SceneKind>().Length - 2, backdrops.Length);
            Assert.Equal(new[] { SceneKind.Savanna, SceneKind.Desert, SceneKind.Meadow, SceneKind.Forest, SceneKind.Aurora }.Order(),
                backdrops.Where(b => b.WholeThrow).Select(b => b.Kind).Order());
        }

        /// <summary>
        /// Both woods stand on hills under a low light, and their shadows lie across the clearing: from anywhere on the play
        /// orbit, no piece of ground in the picture loses the shadow of a tree to the map's near plane. The box alone loses
        /// some in both. Fails with either wood's <c>WholeThrow</c> off.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void NoTreesShadowIsCutFromThePlayOrbit(bool aurora)
        {
            var night = new AuroraSceneConfig();
            ForestSceneConfig wood = aurora ? night.Terrain : new ForestSceneConfig();
            Func<float, float, float> ground = aurora ? (x, z) => TerrainMirror.AuroraBase(x, z, night) : (x, z) => TerrainMirror.Forest(x, z, wood);
            float extent = aurora ? night.Shadows.Extent : wood.Shadows.Extent;
            Vector3 sun = aurora ? Towards((night.Sky.MoonElevationDegrees, night.Sky.MoonAzimuthDegrees))
                : Towards(SkyDome.SunOver(SceneKind.Forest, SkyDome.SceneDefault(SceneKind.Forest)));
            bool wholeThrow = aurora ? Of<AuroraBackdrop>().WholeThrow : Of<ForestBackdrop>().WholeThrow;

            //A tree as a cone: 27 over its foot at the planting's own scale, 2.6 across at the foot of the crown
            const float HEIGHT = 27f, RADIUS = 2.6f;
            ForestScatter scatter = ForestScatterRenderer.Plant(ForestScatterRenderer.DEFAULT_SEED, wood, ground);
            (Vector3 Foot, float Scale)[] trees = scatter.Conifers.Concat(scatter.Broadleaves).SelectMany(v => v)
                .Select(m => (m.World.Translation, m.World.Up.Length())).ToArray();

            var level = new Vector2(sun.X, sun.Z);
            float run = level.Length(), rise = sun.Y / run;
            level /= run;

            int shaded = 0, cut = 0, cutByTheBox = 0;
            for (int bearing = 0; bearing < 360; bearing += 30)
            {
                float around = MathHelper.ToRadians(bearing);
                Vector3 lens = new(MathF.Sin(around) * 30f, -4f, MathF.Cos(around) * 30f), target = new(0f, 2f, 0f);
                (Matrix map, Matrix box) = Maps(lens, target, sun, extent, wood.LevelY, wood.HillHeight * 0.5f, wood.HillHeight, wholeThrow);
                Matrix camera = ForestCullingTests.ViewProjectionFrom(lens, target);

                for (float x = -350f; x <= 350f; x += 6f)
                    for (float z = -350f; z <= 350f; z += 6f)
                    {
                        var at = new Vector3(x, ground(x, z), z);
                        if (!InPicture(at, camera) || !InWindow(at, map)) continue;

                        //Its shade is lost to a map when every tree on its ray to the sun is clipped out of that map
                        bool inShade = false, held = false, heldByTheBox = false;
                        foreach ((Vector3 foot, float scale) in trees)
                        {
                            Vector2 off = new(foot.X - x, foot.Z - z);
                            float along = Vector2.Dot(off, level);
                            float up = at.Y + along * rise - foot.Y, share = up / (HEIGHT * scale);
                            if (along < 1f || share < 0.04f || share > 1f) continue;
                            if (MathF.Abs(off.X * level.Y - off.Y * level.X) > RADIUS * scale * (1f - share)) continue;

                            Vector3 caster = at + sun * (along / run);
                            inShade = true;
                            held |= Vector3.Transform(caster, map).Z >= 0f;
                            heldByTheBox |= Vector3.Transform(caster, box).Z >= 0f;
                        }
                        if (!inShade) continue;
                        shaded++;
                        if (!held) cut++;
                        if (!heldByTheBox) cutByTheBox++;
                    }
            }

            Assert.True(cut == 0, $"{cut} of the {shaded} shaded points in the picture lose their tree to the map's near plane");
            Assert.True(cutByTheBox > shaded / 100, $"the box alone loses {cutByTheBox} of {shaded}: the check sees nothing");
        }

        /// <summary>
        /// The desert's map holds the island, the cluster and the gun alone, and the one lens of the game that stands far enough
        /// off them is the chapter intro's first shot, 250 out: looking towards the sun, it had the island's near side past the
        /// map's. Over the shot's rolls nothing of the island is in front of the near plane. Fails with the desert's
        /// <c>WholeThrow</c> off.
        /// </summary>
        [Fact]
        public void TheDesertsFirstIntroShotHasTheWholeIslandInTheMap()
        {
            var desert = new DesertSceneConfig();
            Vector3 sun = Towards(SkyDome.SunOver(SceneKind.Desert, SkyDome.SceneDefault(SceneKind.Desert)));
            bool wholeThrow = Of<DesertBackdrop>().WholeThrow;
            int cut = 0, cutByTheBox = 0;

            for (int seed = 1; seed <= 48; seed++)
            {
                IntroShot erg = DesertIntroShots.Build(desert, null, DesertLandingTests.GamePosition, DesertLandingTests.GameTarget,
                    DesertLandingTests.FieldOfView, DesertLandingTests.Sun, new Random(seed))[0];
                for (int k = 0; k <= 20; k++)
                {
                    erg.Pose(k / 20f, out Vector3 lens, out Vector3 look);
                    (Matrix map, Matrix box) = Maps(lens, look, sun, desert.Shadows.Extent, desert.LevelY, desert.DuneAmplitude,
                        desert.DuneAmplitude, wholeThrow);
                    Vector3 rim = new Vector3(0f, ArenaIsland.TOP_Y, 0f) + Vector3.Normalize(new Vector3(sun.X, 0f, sun.Z)) * ArenaIsland.RADIUS;
                    if (!InWindow(rim, map)) continue;
                    if (Vector3.Transform(rim, map).Z < 0f) cut++;
                    if (Vector3.Transform(rim, box).Z < 0f) cutByTheBox++;
                }
            }

            Assert.True(cut == 0, $"the island's edge towards the sun is out of the map on {cut} frames");
            Assert.True(cutByTheBox > 0, "the box alone holds it on every roll: the check sees nothing");
        }

        private static (Matrix Map, Matrix Box) Maps(Vector3 lens, Vector3 target, Vector3 sun, float extent, float groundY, float below,
            float above, bool wholeThrow)
        {
            (Vector3 centre, float yMin, float yMax) = SceneRenderer.ShadowBox(lens, target, extent, groundY, below, above);
            return (SunShadowMap.FitWindow(4096, centre, sun, extent, yMin, yMax, wholeThrow).ViewProjection,
                SunShadowMap.FitWindow(4096, centre, sun, extent, yMin, yMax).ViewProjection);
        }

        private static bool InWindow(Vector3 at, Matrix map)
        {
            Vector3 place = Vector3.Transform(at, map);
            return MathF.Abs(place.X) <= WINDOW && MathF.Abs(place.Y) <= WINDOW;
        }

        private static bool InPicture(Vector3 at, Matrix camera)
        {
            Vector4 place = Vector4.Transform(at, camera);
            return place.W > 0.1f && MathF.Abs(place.X) <= place.W && MathF.Abs(place.Y) <= place.W;
        }

        private static Vector3 Towards((float Elevation, float Azimuth) sun) => SceneRenderer.DirectionFromElevationAzimuth(sun.Elevation, sun.Azimuth);

        private static T Of<T>() where T : Backdrop => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    }
}
