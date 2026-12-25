using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;
using Vec3 = System.Numerics.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// #1361: a ball that meets water goes under, splashes once and is gone, in the sea, the tropical lagoon, the cavern's lake and the
    /// meadow's pond (#1412) alike, and a ball on the beach, the cave's floor or the pond's bank does not splash. The rule is run as the hosts run it (<see cref="WaterEntry"/>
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

        private static readonly MeadowSceneConfig Meadow = new();

        private static SceneWater Water(string scene) => scene switch
        {
            "sea" => SceneWater.Sea(new SeaSceneConfig(), SeaSurface.Sea(new SeaSceneConfig())),
            "tropical" => SceneWater.Lagoon(new TropicalSceneConfig(), SeaSurface.Lagoon(new TropicalSceneConfig())),
            "meadow" => SceneWater.Pond(Meadow),
            "potato-meadow" => PotatoBackdrop.MeadowPond(ArenaIsland.TERRAIN_HOLE_RADIUS),
            _ => SceneWater.Lake(Hall.Value),
        };

        //The sea has no ground at all; a flat one far under the kill plane stands in for that
        private static SceneSolids Ground(string scene) => scene switch
        {
            "sea" => new SceneSolids((x, z) => SceneSolids.NO_BED_Y),
            "tropical" => SceneSolids.Tropical(new TropicalSceneConfig(), TropicalBackdrop.BERM_SEED),
            "meadow" => SceneSolids.Meadow(Meadow, MeadowScatter.DEFAULT_SEED),
            "potato-meadow" => PotatoBackdrop.SolidsOf(SceneKind.Meadow, 0, null, ArenaIsland.TERRAIN_HOLE_RADIUS, KILL_PLANE_Y),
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

        //A grid of places round the pond's middle, a few at a time so no two balls meet
        private static IEnumerable<List<(float X, float Z)>> RoundThePond()
        {
            (float px, float pz) = MeadowPath.PondCentre(Meadow);
            for (int run = 0; run < 9; run++)
            {
                var places = new List<(float, float)>();
                for (float x = -20.3f; x <= 20.3f; x += 2.9f)
                    for (float z = -20.3f; z <= 20.3f; z += 2.9f) places.Add((px + x + run % 3 * 0.97f, pz + z + run / 3 * 0.97f));
                yield return places;
            }
        }

        /// <summary>
        /// #1412: every ball that comes down in the meadow's pond is gone under it, from the shallows at the shore to the middle, and
        /// splashes there once: nobody finds one lying on the shelf the picture shows under the water. A few that come down at the shore
        /// itself roll in too slowly to splash. The Potato path's pond is held to the same on its own ground and level, from a unit in:
        /// it lies over an uncut field that falls away past its shore, and a ball let go at the edge may roll off. Seen to
        /// fail with the pond's bed left in the collider (they lie on the shelf, half out of the water).
        /// </summary>
        [Theory]
        [InlineData("meadow", 0.2f)]
        [InlineData("potato-meadow", 1f)]
        public void ABallThatComesDownInThePondSplashesOnceAndIsGone(string scene, float from)
        {
            float level = Water(scene).LevelY;
            int dropped = 0, splashed = 0;
            foreach (List<(float X, float Z)> run in RoundThePond())
            {
                var places = new List<(float, float, float)>();
                foreach ((float x, float z) in run)
                    if (MeadowPath.PondShore(x, z, Meadow) < -from) places.Add((x, z, level + 6f));

                foreach (Fall fall in Drop(scene, places, 8f))
                {
                    float inside = -MeadowPath.PondShore(fall.FromX, fall.FromZ, Meadow);
                    string ball = FormattableString.Invariant($"{scene}: a ball let go over the pond at ({fall.FromX:0.0}, {fall.FromZ:0.0}), {inside:0.0} in from its shore,");
                    Assert.True(fall.Lowest < KILL_PLANE_Y, FormattableString.Invariant($"{ball} stopped at {fall.End.Y - level:0.00} over the water"));
                    Assert.True(fall.Splashes == 1 || inside < 2f && fall.Splashes == 0, $"{ball} splashed {fall.Splashes} times");
                    dropped++;
                    splashed += fall.Splashes;
                }
            }
            _output.WriteLine($"{scene}: {splashed} splashes of {dropped} balls");
            Assert.True(dropped >= 300 && splashed >= dropped * 0.97f, $"{scene}: {splashed} splashes of {dropped} balls");
        }

        /// <summary>
        /// #1412: a ball that comes down round the pond, on its bank or the terrace, lies on what is drawn there, or rolls down into
        /// the pond and is the pond's: none sinks through dry grass, and none splashes on it. Seen to fail with the pond's
        /// bed gone from its shore in (<see cref="SceneSolids.POND_NO_BED"/> 0), where a facet of the collider takes the bank down, and
        /// with the splash left where the ball's way back meets the surface (<see cref="WaterEntry"/>): one that rolls in fast made it
        /// on the bank.
        /// </summary>
        [Fact]
        public void ABallOnThePondsBankOrTheTerraceRests()
        {
            float level = Water("meadow").LevelY;
            int held = 0, rolled = 0;
            float furthest = float.MinValue;
            foreach (List<(float X, float Z)> run in RoundThePond())
            {
                var places = new List<(float, float, float)>();
                foreach ((float x, float z) in run)
                    if (MeadowPath.PondShore(x, z, Meadow) > 0.2f) places.Add((x, z, TerrainMirror.Meadow(x, z, Meadow) + 1.5f));

                foreach (Fall fall in Drop("meadow", places, 8f))
                {
                    string from = FormattableString.Invariant($"a ball let go over dry land at ({fall.FromX:0.0}, {fall.FromZ:0.0}), {MeadowPath.PondShore(fall.FromX, fall.FromZ, Meadow):0.0} off the shore,");
                    if (fall.Splashes > 0)
                    {
                        float outside = MeadowPath.PondShore(fall.At.X, fall.At.Z, Meadow);
                        furthest = MathF.Max(furthest, outside);
                        Assert.True(outside < 0f, FormattableString.Invariant($"{from} splashed on dry land at ({fall.At.X:0.0}, {fall.At.Z:0.0}), {outside:0.00} off the shore"));
                    }

                    if (MeadowPath.PondShore(fall.End.X, fall.End.Z, Meadow) < 0f)
                    {
                        rolled++;
                        continue;
                    }

                    float off = fall.End.Y - BallsConstraintsBuilder.BALL_RADIUS - TerrainMirror.Meadow(fall.End.X, fall.End.Z, Meadow);
                    Assert.True(off > -0.5f, FormattableString.Invariant($"{from} sank {-off:0.00} into it at ({fall.End.X:0.0}, {fall.End.Z:0.0})"));
                    held++;
                }
            }
            _output.WriteLine(FormattableString.Invariant($"{held} held, {rolled} rolled into the pond, the furthest splash {furthest:0.00} off its shore"));
            Assert.True(held >= 400 && rolled > 0, $"{held} balls stayed on dry land, {rolled} rolled into the pond");
        }

        /// <summary>
        /// #1412: the brook is ground. A ball that comes down in it lies on its bed with its middle over the water, so it is seen, and
        /// makes no splash; and so it does past its spring, where the course is dry. Seen to fail with the brook counted as water.
        /// </summary>
        [Fact]
        public void ABallInTheBrookLiesInSight()
        {
            foreach (float height in new[] { 1.5f, 20f })
            {
                var places = new List<(float, float, float)>();
                for (float d = MeadowCarve.BrookMouth(Meadow) + 6f; d < MeadowCarve.BROOK_CARVE_END + 20f; d += 2.3f)
                {
                    (float x, float z) = MeadowPath.BrookPoint(d, 0f, Meadow);
                    places.Add((x, z, TerrainMirror.Meadow(x, z, Meadow) + height));
                }

                int lying = 0;
                foreach (Fall fall in Drop("meadow", places, 6f))
                {
                    if (MeadowPath.PondShore(fall.End.X, fall.End.Z, Meadow) < 1f) continue;   //down the brook and into the pond

                    Assert.True(fall.Splashes == 0, FormattableString.Invariant($"a ball let go over the brook at ({fall.FromX:0.0}, {fall.FromZ:0.0}) splashed"));
                    float ground = MeadowCarve.Height(fall.End.X, fall.End.Z, Meadow, out float water);
                    if (ground < water)
                    {
                        lying++;
                        Assert.True(fall.End.Y > water - 0.1f, FormattableString.Invariant($"a ball let go over the brook at ({fall.FromX:0.0}, {fall.FromZ:0.0}) lies {water - fall.End.Y:0.00} under it"));
                    }
                }
                Assert.True(lying >= 20, $"only {lying} balls lie in the brook");
            }
        }

        /// <summary>
        /// #1412: the pond covers what is drawn as pond: its crater, and neither its bank, nor the brook and its dry course past the
        /// spring, nor the meadow round the island, which lies four units under the pond's level. Seen to fail with the shore's
        /// test left out (the whole lower meadow is water) and with the pond drawn a unit wider than it is.
        /// </summary>
        [Fact]
        public void ThePondCoversItsWaterAndNothingElse()
        {
            SceneWater pond = Water("meadow");
            Assert.Equal(MeadowCarve.PondWaterLevel(Meadow), pond.LevelY);

            (float centreX, float centreZ) = MeadowPath.PondCentre(Meadow);
            float widest = Meadow.PondRadius * MeadowPath.POND_OUTLINE_MAX;
            int wet = 0, bank = 0, low = 0;
            foreach (List<(float X, float Z)> run in RoundThePond())
                foreach ((float x, float z) in run)
                {
                    //The mirror's own answer, of the picture's carve: the ground there, and the water it stands under
                    float shore = MeadowPath.PondShore(x, z, Meadow), ground = MeadowCarve.Height(x, z, Meadow, out float water);
                    bool under = shore < 0f && ground < water;
                    Assert.True(pond.Covers(x, z) == under, FormattableString.Invariant($"the pond at ({x:0.0}, {z:0.0}), {shore:0.00} off its shore: ground {ground - pond.LevelY:0.00} over its level"));
                    if (under) wet++;
                    else if (ground > pond.LevelY) bank++;

                    //The circle a sinking ball fades in (MeadowBackdrop.TryGetSubmerge) takes in the pond and no dry
                    //ground lower than it: only the brook's bed at its mouth, under the brook's own water
                    float fromCentre = new Vector2(x - centreX, z - centreZ).Length();
                    if (under) Assert.True(fromCentre < widest);
                    else if (fromCentre < widest) Assert.True(ground > pond.LevelY || ground < water, FormattableString.Invariant($"the bank at ({x:0.0}, {z:0.0}) lies {pond.LevelY - ground:0.00} under the pond"));
                }

            for (float d = MeadowCarve.BrookMouth(Meadow) + 0.5f; d < 260f; d += 1.7f)
            {
                (float x, float z) = MeadowPath.BrookPoint(d, 0f, Meadow);
                Assert.False(pond.Covers(x, z), FormattableString.Invariant($"the brook {d:0.0} out counts as the pond"));
            }

            foreach ((float x, float z) in Ring(0f, 300f, 4.7f, 24))
            {
                if (MeadowPath.PondShore(x, z, Meadow) < 0f) continue;
                Assert.False(pond.Covers(x, z), FormattableString.Invariant($"the meadow at ({x:0.0}, {z:0.0}) counts as the pond"));
                if (TerrainMirror.Meadow(x, z, Meadow) < pond.LevelY) low++;
            }
            Assert.True(wet >= 300 && bank >= 300 && low >= 300, $"{wet} places in the pond, {bank} on its bank, {low} on the meadow under its level");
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
        /// The meadow's pond throws its crown about twice as large as the other three waters (#1422, the owner: "make the crown about
        /// twice as large"), those keep a ball's own size, and the hardest crown is down before its splash is taken off. Seen to fail
        /// with the pond's scale at 1 and at 3, with the sea given one by a bare figure, with a shader that does not read it or lays the
        /// height down without it, and with a jet whose last drops outlive the splash.
        /// </summary>
        [Fact]
        public void ThePondAloneThrowsATwiceLargerCrown()
        {
            Assert.InRange(MeadowBackdrop.SPLASH_CROWN, 1.8f, 2.2f);
            foreach ((string source, bool larger) in new[] { ("MeadowBackdrop.cs", true), ("SeaBackdrop.cs", false), ("TropicalBackdrop.cs", false), ("CavernBackdrop.cs", false) })
            {
                string made = Regex.Match(Repository.WithoutComments(File.ReadAllText(Repository.CoreSource(source))), @"new SplashRenderer\([^;]+;").Value;
                Assert.NotEmpty(made);
                Assert.Equal(larger, made.Contains("SPLASH_CROWN"));

                //The size is the fifth argument, and the last: the other three waters give four, so none by a bare figure either
                Assert.Equal(larger ? 5 : 4, made.Split(',').Length);
            }

            var registers = new Vector4[SplashRenderer.SPLASH_REGISTERS];
            var splash = new WaterSplash { Strength = 1f, Seed = 0.5f };
            Assert.True(SplashRenderer.Write(registers, 0, splash, 0f, Vector3.Zero, Vector4.Zero, Vector3.One, Vector3.UnitY * 50f));
            Assert.Equal(1f, registers[1].W);
            Assert.True(SplashRenderer.Write(registers, 0, splash, 0f, Vector3.Zero, Vector4.Zero, Vector3.One, Vector3.UnitY * 50f, MeadowBackdrop.SPLASH_CROWN));
            Assert.Equal(MeadowBackdrop.SPLASH_CROWN, registers[1].W);

            //And SplashVS throws it that much wider and higher, on a clock slower by the root
            string crown = Repository.Body(Repository.Shader("Breakers.fx"), "BreakerVertexOutput SplashVS(");
            Assert.Contains("float scale = throwing.w, slower = sqrt(scale);", crown);
            Assert.Contains("float age = place.w / slower ", crown);
            Assert.Contains("+ spread * max(age, 0.0)) * scale);", crown);
            Assert.Contains("(0.04 + risen) * scale,", crown);

            //The jet's fastest drop, thrown last: SplashVS's launch, share, and the two it starts late by
            float launch = Figure(crown, @"launch = lerp\([\d.]+, ([\d.]+), throwing\.x\)"), share = Figure(crown, @"isJet \* lerp\([\d.]+, ([\d.]+), roll\.y\)");
            float late = Figure(crown, @"- ([\d.]+) \* isJet") + Figure(crown, @"- ([\d.]+) \* roll\.w;");
            float down = (2f * launch * share / 9.81f + late) * MathF.Sqrt(MeadowBackdrop.SPLASH_CROWN);
            Assert.InRange(down, 1f, WaterSplashes.LIFE);
        }

        private static float Figure(string code, string pattern)
        {
            Match match = Regex.Match(code, pattern);
            Assert.True(match.Success, pattern);
            return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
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
