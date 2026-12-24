using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;
using Vec3 = System.Numerics.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// #1361: a ball that meets water goes under, splashes once and is gone, in the sea, the tropical lagoon and the cavern's lake alike,
    /// and a ball on the beach or the cave's floor does not splash. The rule is run as the hosts run it (<see cref="WaterEntry"/>
    /// once a frame after the steps) over real balls falling on the scenes' own colliders.
    /// </summary>
    public class WaterTests
    {
        //The hosts' (GameplayScreen, Testbed.Shooting.cs)
        private const float KILL_PLANE_Y = -42f;
        private const float FRAME = 1f / 60f;

        private readonly ITestOutputHelper _output;

        public WaterTests(ITestOutputHelper output) => _output = output;

        private static readonly Lazy<CavernChamber> Hall = new(() => new CavernChamber(new CavernSceneConfig(), 0));
        private static readonly Lazy<SceneSolids> HallSolids = new(() => CavernSolids.Build(Hall.Value));

        private static SceneWater Water(string scene) => scene switch
        {
            "sea" => SceneWater.Sea(new SeaSceneConfig(), SeaSurface.Sea(new SeaSceneConfig())),
            "tropical" => SceneWater.Lagoon(new TropicalSceneConfig(), SeaSurface.Lagoon(new TropicalSceneConfig())),
            _ => SceneWater.Lake(Hall.Value),
        };

        //The sea has no ground at all; a flat one far under the kill plane stands in for that
        private static SceneSolids Ground(string scene) => scene switch
        {
            "sea" => new SceneSolids((x, z) => SceneSolids.NO_BED_Y),
            "tropical" => SceneSolids.Tropical(new TropicalSceneConfig(), TropicalBackdrop.BERM_SEED),
            _ => HallSolids.Value,
        };

        //The surface as the scenes' configs have it, not as the water under test says
        private static float Level(string scene) => scene switch
        {
            "sea" => new SeaSceneConfig().LevelY,
            "tropical" => new TropicalSceneConfig().Water.LevelY,
            _ => new CavernSceneConfig().Water.LevelY,
        };

        //What of the drawn land a ball stands on: the sand, or the hall's floor
        private static float Drawn(string scene, float x, float z) => scene switch
        {
            "sea" => SceneSolids.NO_BED_Y,
            "tropical" => TropicalBackdrop.DrawnGround(new TropicalSceneConfig())(x, z),
            _ => Hall.Value.FloorHeight(x, z),
        };

        private sealed record Fall(PhysicsBall Ball, float FromX, float FromZ)
        {
            public int Splashes;
            public Vec3 At, End;
            public float Lowest = float.MaxValue;
        }

        //Drops balls and runs the rule over them a frame at a time, as a host does
        private static List<Fall> Drop(string scene, IEnumerable<(float X, float Z, float Y)> places, float seconds)
        {
            using SceneCollidersTests.Scenery scenery = new(Ground(scene));
            SceneWater water = Water(scene);
            var falls = new List<Fall>();
            foreach ((float x, float z, float y) in places) falls.Add(new Fall(scenery.Loose(new Vec3(x, y, z)), x, z));

            for (float time = 0f; time < seconds; time += FRAME)
            {
                scenery.Run(FRAME);
                foreach (Fall fall in falls)
                {
                    if (WaterEntry.Splashes(fall.Ball, water, 40f + time, FRAME, out Vec3 at, out float speed))
                    {
                        fall.Splashes++;
                        fall.At = at;
                        Assert.True(speed > 0f);
                        Assert.Equal(water.SurfaceAt(fall.Ball.BallReference.Pose.Position.X, fall.Ball.BallReference.Pose.Position.Z, 40f + time), at.Y, 3);
                    }
                    fall.End = fall.Ball.BallReference.Pose.Position;
                    fall.Lowest = MathF.Min(fall.Lowest, fall.End.Y);
                }
            }
            return falls;
        }

        private static IEnumerable<(float X, float Z)> Ring(float from, float to, float step, int around)
        {
            for (float radius = from; radius <= to; radius += step)
                for (int a = 0; a < around; a++)
                {
                    float angle = (a + 0.31f * radius) / around * MathF.Tau;
                    yield return (radius * MathF.Cos(angle), radius * MathF.Sin(angle));
                }
        }

        /// <summary>
        /// Over water every ball splashes exactly once, on the surface, and then falls past the kill plane: nothing under the water
        /// stops it. Seen to fail with the wet mark left off (a ball splashes every frame it is still falling through), and in the
        /// lagoon with its bed left in the collider (it lies on the sand at -19.5).
        /// </summary>
        [Theory]
        [InlineData("sea", 27f, 90f)]
        [InlineData("tropical", 88f, 150f)]
        [InlineData("cavern", 0f, 60f)]
        public void ABallOverWaterSplashesOnceAndIsGone(string scene, float from, float to)
        {
            float level = Level(scene);
            var places = new List<(float, float, float)>();
            foreach ((float x, float z) in Ring(from, to, 6.1f, 9))
                if (Drawn(scene, x, z) < level - 2.5f) places.Add((x, z, level + 6f));
            Assert.True(places.Count >= 30, $"only {places.Count} places over water");

            foreach (Fall fall in Drop(scene, places, 4f))
            {
                Assert.True(fall.Splashes == 1, FormattableString.Invariant($"{scene}: a ball let go over water at ({fall.FromX:0.0}, {fall.FromZ:0.0}) splashed {fall.Splashes} times"));
                Assert.True(fall.Lowest < KILL_PLANE_Y, FormattableString.Invariant($"{scene}: a ball let go over water at ({fall.FromX:0.0}, {fall.FromZ:0.0}) stopped at {fall.Lowest:0.0}"));
            }
        }

        /// <summary>
        /// Over dry land no ball splashes and none is lost, right up to the water's edge: on the beach, in the hollow round the drum that
        /// lies under the lagoon's level, and on the cave's floor. A ball that rolls down into the water is the water's, so only one that
        /// is still over dry land is held to it. Seen to fail with the water standing two units higher, and with the lagoon
        /// bed's fall begun over the waterline (<see cref="SceneSolids.WADE_DEPTH"/>), where a ball sinks through dry sand.
        /// </summary>
        [Theory]
        [InlineData("tropical", 27f, 108f, 0.05f)]
        [InlineData("cavern", 30f, 170f, 0.6f)]
        public void ABallOverTheBeachOrTheCavesFloorDoesNotSplash(string scene, float from, float to, float over)
        {
            float level = Level(scene);
            var places = new List<(float, float, float)>();
            foreach ((float x, float z) in scene == "tropical" ? Ring(from, to, 2.9f, 13) : Ring(from, to, 1.1f, 61))
            {
                float land = Drawn(scene, x, z);
                bool dry = scene == "tropical"
                    ? land > level + over || x * x + z * z < 80f * 80f
                    : land > level + over && Hall.Value.WallAtWater(x, z) > MathF.Sqrt(x * x + z * z) + 2f;
                if (dry) places.Add((x, z, land + 1.5f));
            }
            Assert.True(places.Count >= 20, $"only {places.Count} places on dry land");

            int rolled = 0, held = 0;
            foreach (Fall fall in Drop(scene, places, 3f))
            {
                Vec3 at = fall.End;
                if (fall.Splashes > 0)
                {
                    //Down the slope and in: then it was over water where it splashed, and it had gone a way to get there
                    Assert.True(Drawn(scene, fall.At.X, fall.At.Z) < level, $"{scene}: a splash on dry land");
                    Assert.True(new Vector2(fall.At.X - fall.FromX, fall.At.Z - fall.FromZ).Length() > 0.5f, FormattableString.Invariant(
                        $"{scene}: a ball let go over dry land at ({fall.FromX:0.0}, {fall.FromZ:0.0}), {Drawn(scene, fall.FromX, fall.FromZ) - level:0.00} over the water, splashed there"));
                    rolled++;
                    continue;
                }

                Assert.True(at.Y > level - 1f || Drawn(scene, at.X, at.Z) < level && at.Y > KILL_PLANE_Y, FormattableString.Invariant(
                    $"{scene}: a ball let go over dry land at ({fall.FromX:0.0}, {fall.FromZ:0.0}) fell through it to {at.Y:0.0}"));
                held++;
            }
            _output.WriteLine($"{scene}: {held} held, {rolled} rolled into the water");
            Assert.True(held >= 20, $"{scene}: only {held} balls stayed on dry land");
        }

        /// <summary>The water ends where the picture's does: at the island's drum with the drain's pool inside it, at the beach, at the
        /// lake's banks. Seen to fail with the lake standing half a unit higher than it is drawn.</summary>
        [Fact]
        public void TheWaterLiesWhereItIsDrawn()
        {
            SceneWater sea = Water("sea"), lagoon = Water("tropical"), lake = Water("cavern");

            Assert.True(sea.Covers(40f, 0f));
            Assert.True(sea.Covers(3f, 0f));      //the pool in the drain
            Assert.False(sea.Covers(18f, 0f));    //the island's stone
            Assert.True(lagoon.Covers(0f, 125f));
            Assert.False(lagoon.Covers(0f, 0f));  //the drain stands in sand, under the lagoon's level
            Assert.False(lagoon.Covers(50f, 0f));
            Assert.True(lake.Covers(0f, 0f));     //under the drain

            //The lake's banks, all round and out past the walls: water where the floor lies under the config's level and nowhere else
            float level = Level("cavern");
            int wet = 0, dry = 0;
            foreach ((float x, float z) in Ring(4f, 220f, 5.3f, 24))
            {
                bool under = Hall.Value.FloorHeight(x, z) < level;
                Assert.True(lake.Covers(x, z) == under, FormattableString.Invariant($"the lake at ({x:0.0}, {z:0.0}): floor {Hall.Value.FloorHeight(x, z) - level:0.00} over the water"));
                if (under) wet++; else dry++;
            }
            Assert.True(wet >= 50 && dry >= 50, $"{wet} places in the lake and {dry} on its banks");
        }

        /// <summary>
        /// A ball that is found deep under the water without having come through it (the scene changed over a ball already falling), or
        /// that a wave has risen over, is wet and makes no splash. Seen to fail without the depth's test.
        /// </summary>
        [Fact]
        public void ABallThatDidNotComeThroughTheSurfaceDoesNotSplash()
        {
            using PhysicsWorld world = new(workerThreads: 1);
            var water = new SceneWater(-13f, (x, z) => true);

            PhysicsBall Ball(float y, float fall) => new() { BallReference = world.AddLooseBall(new Vec3(40f, y, 0f), new Vec3(0f, -fall, 0f)) };

            PhysicsBall deep = Ball(-20f, 15f), risen = Ball(-13.1f, 0f), above = Ball(-12.9f, 15f), through = Ball(-13.2f, 15f);
            Assert.False(WaterEntry.Splashes(deep, water, 0f, FRAME, out _, out _));
            Assert.True(deep.Wet);
            Assert.False(WaterEntry.Splashes(risen, water, 0f, FRAME, out _, out _));
            Assert.True(risen.Wet);
            Assert.False(WaterEntry.Splashes(above, water, 0f, FRAME, out _, out _));
            Assert.False(above.Wet);
            Assert.True(WaterEntry.Splashes(through, water, 0f, FRAME, out Vec3 at, out float speed));
            Assert.Equal(-13f, at.Y);
            Assert.Equal(15f, speed);
            Assert.False(WaterEntry.Splashes(through, water, 0f, FRAME, out _, out _));
        }

        /// <summary>
        /// However many balls go in, no more than <see cref="WaterSplashes.CAPACITY"/> splashes are shown, and a splash still in full
        /// view is never cut off for a new one. Seen to fail with the oldest place taken whatever its age.
        /// </summary>
        [Fact]
        public void TheCapHoldsAndNoSplashInFullViewIsCutOff()
        {
            var splashes = new WaterSplashes();
            var shown = new List<(Vector3 At, float Time)>();

            for (int i = 0; i < 600; i++)
            {
                float time = 10f + i * 0.03f;
                var at = new Vector3(i * 2f, -34f, 0f);
                if (splashes.Add(at, 20f, time)) shown.Add((at, time));

                int live = 0;
                for (int s = 0; s < WaterSplashes.CAPACITY; s++) if (splashes.IsLive(s, time)) live++;
                Assert.InRange(live, 1, WaterSplashes.CAPACITY);

                foreach ((Vector3 there, float began) in shown)
                {
                    if (time - began >= WaterSplashes.LIFE * WaterSplashes.SPENT) continue;
                    bool standing = false;
                    for (int s = 0; s < WaterSplashes.CAPACITY; s++) standing |= splashes[s].At == there && splashes[s].Time == began;
                    Assert.True(standing, $"the splash of {began:0.00} was gone at {time:0.00}");
                }
            }

            Assert.InRange(shown.Count, 100, 599);
            Assert.False(splashes.Any(10f + 600 * 0.03f + WaterSplashes.LIFE));
        }

        /// <summary>Balls that go in together at one place are one splash, and one a little later or a little way off is its own.</summary>
        [Fact]
        public void BallsGoingInTogetherAreOneSplash()
        {
            var splashes = new WaterSplashes();
            Assert.False(splashes.Any(0f));
            Assert.True(splashes.Add(new Vector3(0f, -34f, 0f), 20f, 1f));
            Assert.False(splashes.Add(new Vector3(0.4f, -34f, 0f), 20f, 1.05f));
            Assert.True(splashes.Add(new Vector3(2f, -34f, 0f), 20f, 1.05f));
            Assert.True(splashes.Add(new Vector3(0f, -34f, 0f), 20f, 1.3f));
            Assert.Equal(0f, WaterSplashes.StrengthOf(1f));
            Assert.Equal(1f, WaterSplashes.StrengthOf(40f));
        }

        /// <summary>
        /// The surface a ring lies on is one surface: the water found under a world point is the water that has swayed there, its height is
        /// within the reach the rule turns balls away by, and the patch fitted round it follows it within a hand's breadth over the ring's
        /// size. The waves' tables are held to the shader's by <c>SeaBreakerTests</c> and the rest by
        /// <see cref="ShaderConstantAgreementTests"/>. Seen to fail with the sway left out of the search.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TheSurfaceUnderABallIsTheWaterDrawnThere(bool sea)
        {
            SeaSurface surface = sea ? SeaSurface.Sea(new SeaSceneConfig()) : SeaSurface.Lagoon(new TropicalSceneConfig());
            float level = sea ? new SeaSceneConfig().LevelY : new TropicalSceneConfig().Water.LevelY;
            float furthest = 0f, sways = 0f, off = 0f;

            foreach ((float x, float z) in Ring(sea ? 28f : 112f, 190f, 7.3f, 8))
                for (float time = 3f; time < 60f; time += 9.7f)
                {
                    Vector2 rest = surface.RestUnder(x, z, time);
                    Vector3 at = surface.At(rest, time);
                    Assert.True(new Vector2(at.X - x, at.Z - z).Length() < 0.05f, FormattableString.Invariant($"({x:0.0}, {z:0.0}) at {time:0.0}: found the water of ({at.X:0.00}, {at.Z:0.00})"));
                    sways = MathF.Max(sways, (rest - new Vector2(x, z)).Length());
                    furthest = MathF.Max(furthest, MathF.Abs(at.Y - level));

                    surface.Patch(rest, time, 2f, out Vector3 centre, out Vector4 lie);
                    float fitted = centre.Y + lie.X * 1.4f + lie.Y * 1.4f + (lie.Z + lie.W) * 1.96f;
                    off = MathF.Max(off, MathF.Abs(fitted - surface.At(rest + new Vector2(1.4f), time).Y));
                }

            _output.WriteLine(FormattableString.Invariant($"sway {sways:0.00}, height {furthest:0.00} of {surface.Reach:0.00}, patch off by {off:0.000}"));
            Assert.True(furthest <= surface.Reach);
            Assert.True(furthest > 0.3f && sways > 0.3f, "the surface does not move, so nothing was tested");
            Assert.True(off < 0.15f, $"the patch is {off:0.00} off the water");
        }
    }
}
