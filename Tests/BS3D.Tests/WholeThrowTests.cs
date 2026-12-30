using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        /// The six that were photographed with it and are right with it, and no other: a scene that turns it on gets shadows
        /// it did not draw, and is looked at for them first (docs/rendering/sun-shadows.md says what was found in each). Fails
        /// with any one of the six off, and with the mountains' on. The cities are the host's and have a test of their own
        /// (<see cref="TheDayCityTakesInTheWholeThrowUnderAHighSunAndTheNeonCityUnderNone"/>).
        /// </summary>
        [Fact]
        public void TheScenesThatTakeInTheWholeThrowAreTheOnesLookedAt()
        {
            Backdrop[] backdrops = typeof(Backdrop).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Backdrop)) && !t.IsAbstract)
                .Select(t => (Backdrop)RuntimeHelpers.GetUninitializedObject(t)).ToArray();

            //Every scene but the two cities, which are the host's
            Assert.Equal(Enum.GetValues<SceneKind>().Length - 2, backdrops.Length);
            Assert.Equal(new[] { SceneKind.Savanna, SceneKind.Desert, SceneKind.Meadow, SceneKind.Forest, SceneKind.Aurora, SceneKind.Moon }.Order(),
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

        /// <summary>
        /// The Moon's rocks lie anywhere on the plain and up the highland belt (<c>MoonPlanting</c>), so it is asked of any
        /// place one may stand: from anywhere on the play orbit, no piece of ground in the picture loses the shadow of a rock
        /// four units high, half the largest landmark, to the map's near plane. The box alone loses some. Fails with the Moon's
        /// <c>WholeThrow</c> off.
        /// </summary>
        [Fact]
        public void NoRocksShadowIsCutFromTheMoonsPlayOrbit()
        {
            const float ROCK = 4f, STEP = 2f;
            var moon = new MoonSceneConfig();
            MoonTerrainConfig terrain = moon.Terrain;
            Vector3 sun = Towards((moon.Lighting.SunElevationDegrees, moon.Lighting.SunAzimuthDegrees));
            bool wholeThrow = Of<MoonBackdrop>().WholeThrow;

            (float below, float above) = MoonBackdrop.ShadowRelief(terrain);

            int shaded = 0, cut = 0, cutByTheBox = 0;
            for (int bearing = 0; bearing < 360; bearing += 30)
            {
                float around = MathHelper.ToRadians(bearing);
                Vector3 lens = new(MathF.Sin(around) * 38f, -7.4f, MathF.Cos(around) * 38f), target = new(0f, 2.6f, 0f);
                (Matrix map, Matrix box) = Maps(lens, target, sun, moon.Shadows.Extent, terrain.LevelY, below, above, wholeThrow);
                Matrix camera = ForestCullingTests.ViewProjectionFrom(lens, target);

                for (float x = -320f; x <= 320f; x += 8f)
                    for (float z = -320f; z <= 320f; z += 8f)
                    {
                        var at = new Vector3(x, TerrainMirror.Moon(x, z, terrain), z);
                        if (!InPicture(at, camera) || !InWindow(at, map)) continue;

                        //The farthest place towards the sun a rock of that height still shades this ground from
                        Vector3? caster = null;
                        for (float along = STEP; along <= ROCK / sun.Y * 3f; along += STEP)
                        {
                            Vector3 on = at + sun * along;
                            float over = on.Y - TerrainMirror.Moon(on.X, on.Z, terrain);
                            if (over > 0f && over < ROCK) caster = on;
                        }
                        if (caster is not { } rock) continue;

                        shaded++;
                        if (Vector3.Transform(rock, map).Z < 0f) cut++;
                        if (Vector3.Transform(rock, box).Z < 0f) cutByTheBox++;
                    }
            }

            Assert.True(cut == 0, $"{cut} of the {shaded} pieces of ground in the picture lose a rock's shadow to the map's near plane");
            Assert.True(cutByTheBox > shaded / 100, $"the box alone loses {cutByTheBox} of {shaded}: the check sees nothing");
        }

        /// <summary>
        /// The registration every executable's cities go through (<see cref="SceneRenderer.SetHostCityShadows"/>): the day city's
        /// map takes in the whole throw under dome 11, which every city level states, and is the box alone under dome 13, which
        /// the menu comes up with; the neon city's is the box alone under both. Fails with
        /// <see cref="CitySceneConfig.SHADOW_WHOLE_THROW_MIN_SUN_HEIGHT"/> under dome 13's sun or over dome 11's, and with the
        /// neon city given it too.
        /// </summary>
        [Fact]
        public void TheDayCityTakesInTheWholeThrowUnderAHighSunAndTheNeonCityUnderNone()
        {
            SceneRenderer renderer = CitiesRegistered();

            Assert.True(TakesWholeThrow(renderer, SceneKind.City, 11));
            Assert.False(TakesWholeThrow(renderer, SceneKind.City, 13));
            Assert.False(TakesWholeThrow(renderer, SceneKind.NeonCity, 11));
            Assert.False(TakesWholeThrow(renderer, SceneKind.NeonCity, 13));
        }

        /// <summary>
        /// The gate's answer reaches the map: the renderer fits it in one place, with <c>TakesWholeThrow</c> asked of the scene
        /// and the sun the map is fitted to. That call needs a device, so it is read out of the source; every other test here
        /// asks the gate itself, and would pass with the call reading the backdrop alone and the day city never let through.
        /// Fails with the call given the backdrop's own <c>WholeThrow</c>, and with it given <c>false</c>.
        /// </summary>
        [Fact]
        public void TheMapIsFittedWithTheGatesAnswer()
        {
            string code = Repository.Code(Repository.CoreSource("SceneRenderer.cs"));

            string fit = Assert.Single(Repository.Calls(code, "_sunShadowMap.Fit"));
            Assert.StartsWith("_sunShadowMap.Fit(centre, sunDirection,", fit);
            Assert.EndsWith(", TakesWholeThrow(scene, sunDirection))", fit);
        }

        /// <summary>
        /// Exactly which domes give the day city the whole throw: the ones under whose suns it was timed and costs next to nothing
        /// (docs/rendering/sun-shadows.md has the figures). Fails with the constant moved across a dome's sun, or a dome's sun
        /// across the constant, and names that dome: it is timed before this list is changed.
        /// </summary>
        [Fact]
        public void TheCityTakesInTheWholeThrowUnderTheseDomesAlone()
        {
            SceneRenderer renderer = CitiesRegistered();
            int[] cheap = { 11, 19, 20 };

            string[] moved = Enumerable.Range(1, SkyDome.Count)
                .Where(dome => TakesWholeThrow(renderer, SceneKind.City, dome) != cheap.Contains(dome))
                .Select(dome => $"dome {dome}, its sun {SkyDome.SunOver(SceneKind.City, dome).Elevation} degrees up, "
                    + (cheap.Contains(dome) ? "lost the whole throw" : "gives the whole throw")).ToArray();

            Assert.True(moved.Length == 0, string.Join("; ", moved));
        }

        /// <summary>
        /// From anywhere on the play orbit under the dome every city level states, and under the lowest sun that gives the day
        /// city the whole throw, no top of a tower's wall in the picture loses the tower that shades it to the map's near plane.
        /// The box alone loses some under both. The fit is asked with the gate's own answer, so it fails with
        /// <see cref="CitySceneConfig.SHADOW_WHOLE_THROW_MIN_SUN_HEIGHT"/> over either sun.
        /// </summary>
        [Theory]
        [InlineData(11)]
        [InlineData(20)]
        public void NoTowersShadowIsCutFromTheCitysPlayOrbit(int dome)
        {
            var config = new CitySceneConfig();
            Vector3 sun = Towards(SkyDome.SunOver(SceneKind.City, dome));
            bool wholeThrow = CitiesRegistered().TakesWholeThrow(SceneKind.City, sun);
            (Vector3 Min, Vector3 Max)[] boxes = new City(config, neon: false, ArenaIsland.RADIUS).Buildings
                .Select(b => (Box: b.World, Half: new Vector3(b.World.M11, b.World.M22, b.World.M33) * 0.5f))
                .Select(b => (b.Box.Translation - b.Half, b.Box.Translation + b.Half)).ToArray();

            //The two walls of each box that face the sun, a little under their top edge and off the wall; and where the ray from
            //there to the sun first enters each other box, which is the surface of it that lies nearest in the map
            var shadedWalls = new List<(Vector3 At, Vector3[] Casters)>();
            foreach ((Vector3 min, Vector3 max) in boxes)
            {
                Vector3 middle = (min + max) * 0.5f;
                if (MathF.Abs(middle.X) > 300f || MathF.Abs(middle.Z) > 300f) continue;
                foreach (Vector3 at in new[]
                {
                    new Vector3(sun.X > 0f ? max.X + 0.05f : min.X - 0.05f, max.Y - 1f, middle.Z),
                    new Vector3(middle.X, max.Y - 1f, sun.Z > 0f ? max.Z + 0.05f : min.Z - 0.05f),
                })
                {
                    Vector3[] casters = boxes.Select(b => new Ray(at, sun).Intersects(new BoundingBox(b.Min, b.Max)))
                        .Where(d => d > 0f).Select(d => at + sun * d.Value).ToArray();
                    if (casters.Length > 0) shadedWalls.Add((at, casters));
                }
            }

            int shaded = 0, cut = 0, cutByTheBox = 0;
            for (int bearing = 0; bearing < 360; bearing += 30)
            {
                float around = MathHelper.ToRadians(bearing);
                Vector3 lens = new(MathF.Sin(around) * 53f, -7.4f, MathF.Cos(around) * 53f), target = new(0f, 7.4f, 0f);
                (Matrix map, Matrix box) = Maps(lens, target, sun, config.Shadows.Extent, config.BaseY, CitySceneConfig.SHADOW_BELOW,
                    CitySceneConfig.SHADOW_ABOVE, wholeThrow);
                Matrix camera = ForestCullingTests.ViewProjectionFrom(lens, target);

                foreach ((Vector3 at, Vector3[] casters) in shadedWalls)
                {
                    if (!InPicture(at, camera) || !InWindow(at, map)) continue;
                    shaded++;
                    if (casters.All(c => Vector3.Transform(c, map).Z < 0f)) cut++;
                    if (casters.All(c => Vector3.Transform(c, box).Z < 0f)) cutByTheBox++;
                }
            }

            Assert.True(cut == 0, $"{cut} of the {shaded} shaded walls in the picture lose their tower to the map's near plane");
            Assert.True(cutByTheBox > shaded / 100, $"the box alone loses {cutByTheBox} of {shaded}: the check sees nothing");
        }

        //Without a device: the renderer's table of host scenes alone, which its constructor would have made, filled the way every
        //executable fills it
        private static SceneRenderer CitiesRegistered()
        {
            var renderer = (SceneRenderer)RuntimeHelpers.GetUninitializedObject(typeof(SceneRenderer));
            FieldInfo table = typeof(SceneRenderer).GetField("_hostShadowScenes", BindingFlags.Instance | BindingFlags.NonPublic);
            table.SetValue(renderer, Activator.CreateInstance(table.FieldType));

            renderer.SetHostCityShadows(new CitySceneConfig());
            return renderer;
        }

        private static bool TakesWholeThrow(SceneRenderer renderer, SceneKind scene, int dome) =>
            renderer.TakesWholeThrow(scene, Towards(SkyDome.SunOver(scene, dome)));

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
