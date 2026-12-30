using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// Every stone of the meadow, of the banks <see cref="IslandBermPlanting"/> plants, of the tropical waterline (#1449) and of the daytime forest (#1456) is seated in the
    /// ground as it is drawn (#1454, <see cref="GroundSettling.SeatStone"/>): its whole rim is in the ground, it shows at least what its kind shows, and
    /// it leans as the ground under it does, in the plantings the backdrops draw, built with no device. The forest's stumps, which stand upright, reach
    /// the ground with their foot. And the two surfaces a stone
    /// is seated in are the ones drawn: the bank's own triangles and the brook's and the pond's patch at every distance.
    /// </summary>
    public class SeatedStonesTests
    {
        private static readonly MeadowSceneConfig Meadow = new();

        //sceneseed 0 on, each planting as good as any other the game rolls at a launch
        private const int PLANTINGS = 40;

        //What the ground's own edges between the points the seat asks of may stand off it, and the search's own step
        private const float EDGE = 0.02f, STEP = 0.005f;

        //How far a stone's axis may stand off the upright of the plane fitted to the ground at its rim, the lean it was planted with carried
        //over, in degrees: the seat fits its own over a wider ring
        private const float LEAN_OFF = 10f;

        //The same on the tropical beach, which is nowhere steep and bends slowly: no rock of it is off by more than 1.2, and one
        //seated on the sand where the island's bank lies over it is by 2.8
        private const float BEACH_LEAN_OFF = 2f;

        //Of a kind's stones as planted, one in this many has to stand off the ground's upright by that much, or the check of it sees
        //nothing; and on the beach, where 24 in a hundred do
        private const int LEANING_SHARE = 3, BEACH_LEANING_SHARE = 6;

        //Distances half way between those the meadow's stones are seated for (MeadowScatter.PATCH_RANGES), and what a
        //rim may stand over the patch as drawn from there, and a stone show under its least: a pixel at sixty units on 1600 lines
        private static readonly float[] BETWEEN = { 17f, 24f, 33f, 46f, 59f, 75f, 97f, 140f };
        private const float FAR_EDGE = 0.03f;

        private readonly ITestOutputHelper _output;

        public SeatedStonesTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void EveryStoneOfTheMeadowStandsInTheGroundWithItsWholeRim()
        {
            Func<float, float, float> grid = MeadowScatter.OnCameraGrid(Meadow);
            (Func<float, float, float> lowest, Func<float, float, float> highest) = MeadowScatter.DrawnFromAnywhere(Meadow, grid);
            Func<float, float, float>[] between = Array.ConvertAll(BETWEEN, range =>
                MeadowPatchGeometry.Drawn(Meadow, range, (x, z) => MeadowScatter.AsDrawn(Meadow, grid, x, z, range, out _)));
            float far = float.NegativeInfinity, lacking = float.NegativeInfinity;
            var tallies = new Dictionary<MeadowScatter.StoneKind, Tally>();

            for (int roll = 0; roll < PLANTINGS; roll++)
            {
                int seed = MeadowScatter.DEFAULT_SEED + roll;
                using var scatter = new MeadowScatter(null, Meadow, seed);
                Func<float, float, float> bank = IslandBerm.Drawn((x, z) => TerrainMirror.Meadow(x, z, Meadow), seed);
                float Lowest(float x, float z) => MathF.Max(lowest(x, z), bank(x, z));
                //The water and the patch close by asked for themselves, so that leaving either out of what a stone shows over is seen
                float Highest(float x, float z)
                {
                    float ground = MeadowScatter.AsDrawn(Meadow, grid, x, z, 0f, out float water);
                    return MathF.Max(MathF.Max(MathF.Max(ground, water), highest(x, z)), bank(x, z));
                }

                foreach (MeadowScatter.PlantedStone stone in scatter.Stones)
                {
                    if (!tallies.TryGetValue(stone.Kind, out Tally tally)) tallies[stone.Kind] = tally = new Tally();
                    tally.Hold($"the meadow's {stone.Kind}, planting {roll}", scatter.RockMeshes[stone.Mesh].SurfacePoints, stone.Planted, stone.World,
                        MeadowScatter.StoneShows(stone.Kind), Lowest, Highest);

                    //And from the distances between those it is seated for, where the patch's cells have slid half way
                    if (MeadowCarve.PatchWeight(stone.World.M41, stone.World.M43, Meadow) <= 0f) continue;
                    IReadOnlyList<Vector3> points = scatter.RockMeshes[stone.Mesh].SurfacePoints;
                    Vector3[] rim = points.Where(point => point.Y == 0f).ToArray();
                    foreach (Func<float, float, float> patch in between)
                    {
                        float From(float x, float z) => MathF.Max(bank(x, z), MeadowCarve.PatchWeight(x, z, Meadow) > 0f ? patch(x, z) : grid(x, z));
                        float over = RimOver(stone.World, rim, From);
                        far = MathF.Max(far, over);
                        Assert.True(over <= FAR_EDGE, FormattableString.Invariant($"planting {roll}: the {stone.Kind} stone at {stone.World.Translation} has its rim {over:0.000} over the patch as drawn from afar"));

                        //What it shows there: over the patch, whose grown cells fill a hollow, and over the water, which no distance moves
                        float missing = MeadowScatter.StoneShows(stone.Kind) - GroundSettling.Shows(stone.World, points, (x, z) =>
                        {
                            MeadowScatter.AsDrawn(Meadow, grid, x, z, 0f, out float water);
                            return MathF.Max(From(x, z), water);
                        });
                        lacking = MathF.Max(lacking, missing);
                        Assert.True(missing <= FAR_EDGE, FormattableString.Invariant($"planting {roll}: the {stone.Kind} stone at {stone.World.Translation} shows {missing:0.000} less than its least over the patch as drawn from afar"));
                    }
                }

                //They are the stones that are drawn, all of them
                Assert.Equal(Drawn(scatter.Buckets), scatter.Stones.Select(stone => stone.World).ToHashSet());
            }

            _output.WriteLine(FormattableString.Invariant($"the highest rim over the patch from between the distances seated for: {far:0.000}, the most a stone shows under its least there: {lacking:0.000}"));
            Assert.Equal(4, tallies.Count);
            foreach ((MeadowScatter.StoneKind kind, Tally tally) in tallies) tally.Close(_output, $"the meadow's {kind}");
        }

        [Theory]
        [InlineData("Mountains")]
        [InlineData("Forest")]
        [InlineData("Mars")]
        [InlineData("Outback")]
        [InlineData("Tropical")]
        public void EveryStoneOfABankStandsInTheGroundWithItsWholeRim(string scene)
        {
            (Func<int, IslandBermPlanting> plant, int from, float shows, Func<float, float, float> ground, Func<float, float, float>[] grids) = Bank(scene);
            var tally = new Tally();

            for (int roll = 0; roll < PLANTINGS; roll++)
            {
                using IslandBermPlanting planting = plant(from + roll);
                Func<float, float, float> bank = IslandBerm.Drawn(ground, from + roll);
                Assert.Equal(Drawn(planting.Buckets), planting.Stones.Select(stone => stone.World).ToHashSet());

                //On each grid by itself, so that a scene two of them draw is held on both
                foreach (Func<float, float, float> grid in grids)
                {
                    float Surface(float x, float z) => MathF.Max(grid(x, z), bank(x, z));
                    foreach ((int mesh, Matrix planted, Matrix world) in planting.Stones)
                        tally.Hold($"{scene}, planting {roll}", planting.RockMeshes[mesh].SurfacePoints, planted, world, shows, Surface, Surface);
                }
            }
            tally.Close(_output, scene);
        }

        /// <summary>The tropical waterline's rocks (#1449), over the lagoon where that stands over the sand, and the collider of each.</summary>
        [Fact]
        public void EveryRockOfTheTropicalWaterlineStandsInTheSandWithItsWholeRim()
        {
            const int BEACHES = 100;
            var tropical = new TropicalSceneConfig();
            float level = tropical.Water.LevelY;
            Func<float, float, float> sand = TropicalBackdrop.DrawnGround(tropical);
            var tally = new Tally(BEACH_LEAN_OFF, BEACH_LEANING_SHARE);
            int wet = 0;

            for (int roll = 0; roll < BEACHES; roll++)
            {
                using var beach = new TropicalBackdrop(new BackdropServices(null, null, roll, null, null));
                Func<float, float, float> bank = IslandBerm.Drawn((x, z) => TerrainMirror.Tropical(x, z, tropical), TropicalBackdrop.BERM_SEED + roll);
                float Under(float x, float z) => MathF.Max(sand(x, z), bank(x, z));
                float Over(float x, float z) => MathF.Max(Under(x, z), level);
                Assert.Equal(beach.DrawnRocks.ToHashSet(), beach.SeatedRocks.Select(rock => rock.World).ToHashSet());

                foreach ((int mesh, Matrix planted, Matrix world) in beach.SeatedRocks)
                {
                    RockMesh rock = beach.RockMeshes[mesh];
                    tally.Hold($"the waterline, planting {roll}", rock.SurfacePoints, planted, world, TropicalBackdrop.ROCK_SHOWS, Under, Over);
                    if (sand(world.M41, world.M43) < level) wet++;
                    AssertSolid(beach.Solids, world, rock.Height, rock.Radius);
                }
            }
            tally.Close(_output, "the waterline");
            Assert.True(wet > BEACHES, $"only {wet} rocks stand over sand the lagoon covers");
        }

        //The daytime wood a planting draws, the floor it is drawn on (the grid's, and the island's bank over it), and the same wood as its rolls
        //left it, its boulders standing level
        private static (ForestScatter Wood, ForestScatter Rolled, ForestLampLayout Lamps, Func<float, float, float> Floor) Wood(ForestSceneConfig forest, int roll)
        {
            int seed = ForestScatterRenderer.DEFAULT_SEED + roll;
            float Ground(float x, float z) => TerrainMirror.Forest(x, z, forest);
            ForestScatter wood = ForestBackdrop.Plant(seed, forest, out ForestLampLayout lamps), rolled = ForestScatterRenderer.Plant(seed, forest, Ground);
            ForestLampLayout before = ForestLampLayout.Plan(forest, rolled);
            Assert.Equal(before.Lamps, lamps.Lamps);
            Func<float, float, float> grid = TerrainMirror.KeptGrid(Ground, ForestBackdrop.FOREST_GRID_N, ForestBackdrop.FOREST_EXTENT), bank = IslandBerm.Drawn(Ground, seed);
            return (wood, rolled, lamps, (x, z) => MathF.Max(grid(x, z), bank(x, z)));
        }

        /// <summary>The boulders of the daytime forest as Low and Medium draw them (#1456), and each one's collider. Nothing else of the wood moves, the
        /// broken stones High and Ultra draw least of all.</summary>
        [Fact]
        public void EveryBoulderOfTheForestStandsInTheFloorWithItsWholeRim()
        {
            var forest = new ForestSceneConfig();
            Vector3[][] stones = Enumerable.Range(0, ForestScatterRenderer.ROCK_SHAPES.Length).Select(v => ForestScatterRenderer.RockSurface(forest.Rocks, v)).ToArray();
            var tally = new Tally();

            for (int roll = 0; roll < PLANTINGS; roll++)
            {
                (ForestScatter wood, ForestScatter rolled, ForestLampLayout lamps, Func<float, float, float> floor) = Wood(forest, roll);
                foreach (Func<ForestScatter, ModelInstance[][]> kind in new Func<ForestScatter, ModelInstance[][]>[]
                    { w => w.FineConifers, w => w.FineBroadleaves, w => w.FineRocks, w => w.FineStumps, w => w.Stumps, w => w.FineSnags, w => w.FineLogs })
                    Assert.Equal(kind(rolled), kind(wood));

                List<SolidCylinder> solids = ForestSolids.OfDaytime(wood, forest, lamps, fine: false, deadWood: true).Cylinders;
                for (int v = 0; v < stones.Length; v++)
                {
                    float height = stones[v].Max(point => point.Y), radius = forest.Rocks.Radius * ForestScatterRenderer.ROCK_SHAPES[v].X;
                    Assert.Equal(rolled.Rocks[v].Length, wood.Rocks[v].Length);
                    for (int i = 0; i < wood.Rocks[v].Length; i++)
                    {
                        Matrix world = wood.Rocks[v][i].World;
                        tally.Hold($"the forest, planting {roll}", stones[v], rolled.Rocks[v][i].World, world, ForestBackdrop.ROCK_SHOWS, floor, floor);
                        AssertSolid(solids, world, height, radius);
                    }
                }
            }
            tally.Close(_output, "the forest");
        }

        /// <summary>A forest that plants High and Ultra no more boulders than Low shares one array between the tiers
        /// (<see cref="ForestScatter.FineRocks"/>); the seat of Low's still leaves High's as they were planted.</summary>
        [Fact]
        public void TheSeatLeavesHighsBrokenStonesAloneInAForestThatPlantsNoMoreOfThem()
        {
            var forest = new ForestSceneConfig();
            forest.Rocks.FineCount = 0;
            (ForestScatter wood, ForestScatter rolled, _, _) = Wood(forest, 0);
            Assert.Same(rolled.Rocks, rolled.FineRocks);
            Assert.Equal(rolled.FineRocks, wood.FineRocks);
            Assert.NotEqual(rolled.Rocks, wood.Rocks);
        }

        /// <summary>Low's and Medium's stumps (#1456), which stand upright on whatever slope: the edge of the mesh's own underside is
        /// under the floor all round, by the foot its bark goes down on.</summary>
        [Fact]
        public void EveryStumpOfTheForestReachesTheFloorAllRound()
        {
            var forest = new ForestSceneConfig();
            int seen = 0, footless = 0;
            float most = float.NegativeInfinity;

            for (int roll = 0; roll < PLANTINGS; roll++)
            {
                (ForestScatter wood, _, _, Func<float, float, float> floor) = Wood(forest, roll);
                for (int v = 0; v < wood.FineStumps.Length; v++)
                {
                    StumpMesh.Shape shape = ForestScatterRenderer.StumpShape(forest.Stumps, v);
                    Vector3[] foot = StumpMesh.Rim(shape), flat = StumpMesh.Rim(shape with { Foot = 0f });
                    foreach (ModelInstance stump in wood.FineStumps[v])
                    {
                        float over = RimOver(stump.World, foot, floor);
                        Assert.True(over < 0f, FormattableString.Invariant($"the forest, planting {roll}: the foot of the stump at {stump.World.Translation} stands {over:0.00} over the floor"));
                        most = MathF.Max(most, over);
                        if (RimOver(stump.World, flat, floor) > 0.05f) footless++;
                        seen++;
                    }
                }
            }
            _output.WriteLine(FormattableString.Invariant($"the forest's stumps: {seen} asked, the highest foot {most:0.00}; without one {footless} hang"));
            Assert.True(footless > seen / 3, $"without a foot {footless} of {seen} stumps hang: the check sees nothing");
        }

        //A ball meets a stone as it stands: a cylinder up its own axis, tilted and grown as it is, that ends inside its crown
        private static void AssertSolid(IEnumerable<SolidCylinder> solids, Matrix world, float height, float radius)
        {
            Vector3 axis = Vector3.Normalize(world.Up), crown = Vector3.Transform(new Vector3(0f, height, 0f), world);
            Assert.Contains(solids, solid =>
            {
                float under = Vector3.Dot(crown - (solid.Centre + solid.Axis * solid.Length * 0.5f), axis);
                return Vector3.Dot(solid.Axis, axis) > 0.9999f && Vector3.Cross(solid.Centre - world.Translation, axis).Length() < 0.01f
                    && under > 0f && under < 0.2f * height * world.Up.Length() && solid.Radius < radius * world.Right.Length();
            });
        }

        private static (Func<int, IslandBermPlanting>, int, float, Func<float, float, float>, Func<float, float, float>[]) Bank(string scene)
        {
            switch (scene)
            {
                case "Mountains":
                    var mountain = new MountainSceneConfig();
                    float Snow(float x, float z) => TerrainMirror.Mountain(x, z, mountain);
                    return (seed => MountainBackdrop.PlantBank(null, mountain, seed), MountainBackdrop.BERM_SEED, MountainBackdrop.STONE_SHOWS, Snow,
                        new[] { TerrainMirror.KeptGrid(Snow, MountainBackdrop.MOUNTAIN_GRID_N, MountainBackdrop.MOUNTAIN_EXTENT),
                            TerrainMirror.KeptGrid(Snow, MountainBackdrop.FINE_GRID_N, MountainBackdrop.MOUNTAIN_EXTENT) });
                case "Forest":
                    var forest = new ForestSceneConfig();
                    float Floor(float x, float z) => TerrainMirror.Forest(x, z, forest);
                    return (seed => ForestBackdrop.PlantBank(null, forest, seed), ForestScatterRenderer.DEFAULT_SEED, ForestBackdrop.BERM_STONE_SHOWS, Floor,
                        new[] { TerrainMirror.KeptGrid(Floor, ForestBackdrop.FOREST_GRID_N, ForestBackdrop.FOREST_EXTENT) });
                case "Mars":
                    var mars = new MarsSceneConfig();
                    return (seed => MarsBackdrop.PlantBank(null, mars, seed), MarsBackdrop.BERM_SEED, MarsBackdrop.BERM_STONE_SHOWS,
                        (_, _) => mars.Terrain.LevelY, new[] { MarsBackdrop.DrawnGround(mars.Terrain) });
                case "Outback":
                    var outback = new OutbackSceneConfig();
                    float Plain(float x, float z) => TerrainMirror.Outback(x, z, outback);
                    return (seed => OutbackBackdrop.PlantBank(null, outback, seed), OutbackBackdrop.BERM_SEED, OutbackBackdrop.BERM_STONE_SHOWS, Plain,
                        new[] { TerrainMirror.KeptGrid(Plain, OutbackBackdrop.OUTBACK_GRID_N, OutbackBackdrop.OUTBACK_EXTENT) });
                default:
                    var tropical = new TropicalSceneConfig();
                    return (seed => TropicalBackdrop.PlantBank(null, tropical, seed), TropicalBackdrop.BERM_SEED, TropicalBackdrop.BERM_STONE_SHOWS,
                        (x, z) => TerrainMirror.Tropical(x, z, tropical), new[] { TropicalBackdrop.DrawnGround(tropical) });
            }
        }

        private static HashSet<Matrix> Drawn(IEnumerable<ScatterBucket> buckets) =>
            buckets.Where(bucket => bucket.Mesh is RockMesh).SelectMany(bucket => bucket.Placed.Select(instance => instance.World)).ToHashSet();

        //One kind's stones as they are asked, and what the same questions answer for the stones as they were planted, standing level
        private sealed class Tally(float leanOff = LEAN_OFF, int leaningShare = LEANING_SHARE)
        {
            private int _seen, _hung, _hidden, _upright;
            private float _over = float.NegativeInfinity, _shown = float.PositiveInfinity, _off;

            public void Hold(string what, IReadOnlyList<Vector3> surface, Matrix planted, Matrix world, float least, Func<float, float, float> lowest, Func<float, float, float> highest)
            {
                Vector3[] stone = surface.ToArray(), rim = Array.FindAll(stone, point => point.Y == 0f);
                float own = stone.Max(point => point.Y) * planted.Right.Length();
                string where = FormattableString.Invariant($"{what}: the stone at {world.Translation}");

                float over = RimOver(world, rim, lowest);
                Assert.True(over <= EDGE, FormattableString.Invariant($"{where} has its rim {over:0.000} over the ground"));

                float shows = GroundSettling.Shows(world, stone, highest);
                Assert.True(shows > least - STEP, FormattableString.Invariant($"{where} shows {shows:0.000} of {least}"));

                float showed = MathF.Min(own, GroundSettling.Shows(planted, stone, highest));
                Assert.True(shows > showed - EDGE, FormattableString.Invariant($"{where} shows {shows:0.000} and showed {showed:0.000}"));

                Vector3 up = Upright(world, rim, lowest);
                float off = Off(planted, world, up);
                Assert.True(off < leanOff, FormattableString.Invariant($"{where} stands {off:0.0} degrees off the ground's upright"));

                //Its spot, its width and its turn: the axis taken back to the vertical, the X row points where it was rolled to, but for the
                //turn a stone planted leaning takes by being taken back two ways (the triangle between the vertical and its two axes)
                Assert.Equal((planted.M41, planted.M43), (world.M41, world.M43));
                Assert.Equal(planted.Right.Length(), world.Right.Length(), 1e-4f);
                Assert.Equal(planted.Right.Length(), world.Backward.Length(), 1e-4f);
                Vector3 rolled = Upended(planted), back = Upended(world);
                float two = 0.6f * MathHelper.ToRadians(Angle(planted.Up, Vector3.Up)) * MathHelper.ToRadians(Angle(world.Up, Vector3.Up)) * planted.Right.Length();
                Assert.True((back - rolled).Length() < 1e-3f + two, FormattableString.Invariant($"{where} is turned from {rolled} to {back}"));

                _seen++;
                _over = MathF.Max(_over, over);
                _shown = MathF.Min(_shown, shows);
                _off = MathF.Max(_off, off);
                if (RimOver(planted, rim, lowest) > 0.05f) _hung++;
                if (GroundSettling.Shows(planted, stone, highest) < least) _hidden++;
                if (Off(planted, planted, up) >= leanOff) _upright++;
            }

            //Each check would have caught the stones standing level at the height of their middles: at the least a sixth of a
            //kind hang and over one in leaningShare stand off the ground's upright, and a few show too little
            public void Close(ITestOutputHelper output, string what)
            {
                output.WriteLine(FormattableString.Invariant(
                    $"{what}: {_seen} asked, the highest rim {_over:0.000}, the least shown {_shown:0.000}, the most off the upright {_off:0.0} degrees; as planted {_hung} hang, {_hidden} show too little, {_upright} are off the upright"));
                Assert.True(_hung > _seen / 6 && _hidden > 0 && _upright > _seen / leaningShare, $"{what}: as planted {_hung} of {_seen} hang, {_hidden} show too little and {_upright} are off the upright: the checks see nothing");
            }

            //How far a stone's axis stands off the one it was planted by carried over onto the slope, all of that lean kept or as little of
            //it as the seat may leave (half)
            private static float Off(Matrix planted, Matrix world, Vector3 up)
            {
                Vector3 axis = Vector3.Normalize(planted.Up), about = Vector3.Cross(Vector3.Up, up);
                float sine = about.Length(), off = float.PositiveInfinity;
                Matrix tilt = sine < 1e-6f ? Matrix.Identity : Matrix.CreateFromAxisAngle(about / sine, MathF.Asin(MathF.Min(sine, 1f)));
                for (int part = 0; part <= 4; part++)
                    off = MathF.Min(off, Angle(world.Up, Vector3.TransformNormal(Vector3.Lerp(Vector3.Up, axis, 0.5f + part * 0.125f), tilt)));
                return off;
            }

            //A stone's X row with its axis taken back to the vertical by the shortest turn
            private static Vector3 Upended(Matrix world)
            {
                Vector3 axis = Vector3.Normalize(world.Up), about = Vector3.Cross(axis, Vector3.Up);
                return world.Right * axis.Y + Vector3.Cross(about, world.Right) + about * (Vector3.Dot(about, world.Right) / (1f + axis.Y));
            }

            private static float Angle(Vector3 a, Vector3 b) =>
                MathHelper.ToDegrees(MathF.Acos(MathHelper.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1f, 1f)));

            //The upright of the plane through the ground under a stone's rim that fits it best
            private static Vector3 Upright(Matrix world, Vector3[] rim, Func<float, float, float> ground)
            {
                float xx = 0f, xz = 0f, zz = 0f, xy = 0f, zy = 0f, y = 0f, mx = 0f, mz = 0f;
                var at = new Vector3[rim.Length];
                for (int k = 0; k < rim.Length; k++)
                {
                    Vector3 point = Vector3.Transform(rim[k], world) - world.Translation;
                    at[k] = new Vector3(point.X, ground(world.M41 + point.X, world.M43 + point.Z), point.Z);
                    mx += point.X / rim.Length; mz += point.Z / rim.Length; y += at[k].Y / rim.Length;
                }
                foreach (Vector3 point in at)
                {
                    float dx = point.X - mx, dz = point.Z - mz, dy = point.Y - y;
                    xx += dx * dx; xz += dx * dz; zz += dz * dz; xy += dx * dy; zy += dz * dy;
                }
                float whole = xx * zz - xz * xz;
                return Vector3.Normalize(new Vector3(-(xy * zz - zy * xz) / whole, 1f, -(zy * xx - xy * xz) / whole));
            }
        }

        //How far the highest part of a rim stands over the ground, asked at five places along each of its sides
        private static float RimOver(Matrix world, Vector3[] rim, Func<float, float, float> ground)
        {
            float over = float.NegativeInfinity;
            for (int k = 0; k < rim.Length; k++)
                for (int part = 0; part < 5; part++)
                {
                    Vector3 at = Vector3.Transform(Vector3.Lerp(rim[k], rim[(k + 1) % rim.Length], part / 5f), world);
                    over = MathF.Max(over, at.Y - ground(at.X, at.Z));
                }
            return over;
        }

        //A point inside a triangle, off its middle, so that neither of its neighbours has it
        private static Vector3 Inside(Vector3 a, Vector3 b, Vector3 c) => a * 0.3f + b * 0.45f + c * 0.25f;

        [Fact]
        public void TheBankIsAskedAsItsTrianglesAreDrawn()
        {
            float Ground(float x, float z) => TerrainMirror.Meadow(x, z, Meadow);
            float curved = 0f;
            foreach (int seed in new[] { 1, 60900, 60941 })
            {
                Func<float, float, float> drawn = IslandBerm.Drawn(Ground, seed);
                (List<VertexPositionNormalTexture> v, List<short> idx) = IslandBerm.Geometry(Ground, seed, 0, IslandBerm.RINGS - 1);
                for (int i = 0; i < idx.Count; i += 3)
                {
                    Vector3 at = Inside(v[idx[i]].Position, v[idx[i + 1]].Position, v[idx[i + 2]].Position);
                    Assert.Equal(at.Y, drawn(at.X, at.Z), 0.002f);
                    curved = MathF.Max(curved, MathF.Abs(at.Y - IslandBerm.SurfaceY(Ground, seed, at.X, at.Z)));
                }
                Assert.Equal(float.NegativeInfinity, drawn(ArenaIsland.RADIUS + 9f, 0f));
            }

            //And the curve the triangles are cut from is not the same surface, or the check sees nothing
            Assert.True(curved > 0.01f, $"the curve is nowhere more than {curved} off its triangles");
        }

        [Fact]
        public void TheBrooksPatchIsAskedAsItsTrianglesAreDrawnFromAnyDistance()
        {
            Func<float, float, float> grid = MeadowScatter.OnCameraGrid(Meadow);
            MeadowPatchGeometry.GroundMesh mesh = MeadowPatchGeometry.Ground(Meadow);
            float grown = 0f;

            foreach (float range in new[] { 10f, 28f, 88f, 176f })
            {
                float Height(float x, float z) => MeadowScatter.AsDrawn(Meadow, grid, x, z, range, out _);
                Func<float, float, float> drawn = MeadowPatchGeometry.Drawn(Meadow, range, Height);

                //Meadow.fx's PatchLevel, and MeadowCarvedVS's two levels
                static float Level(Vector4 places, float level)
                {
                    float at = MathHelper.Lerp(places.X, places.Y, MathHelper.Clamp(level, 0f, 1f));
                    at = MathHelper.Lerp(at, places.Z, MathHelper.Clamp(level - 1f, 0f, 1f));
                    return MathHelper.Lerp(at, places.W, MathHelper.Clamp(level - 2f, 0f, 1f));
                }
                float rows = MathHelper.Clamp(MathF.Log2(range / MeadowPatchGeometry.LOD_ROWS_FROM), 0f, 3f);
                float sides = MathHelper.Clamp(MathF.Log2(range / MeadowPatchGeometry.LOD_COLUMNS_FROM), 0f, 3f);
                Vector3 Corner(int index)
                {
                    (float x, float z) = MeadowPath.BrookPoint(Level(mesh.Rows[index], rows), Level(mesh.Sides[index], sides), Meadow);
                    return new Vector3(x, Height(x, z), z);
                }

                int asked = 0;
                for (int i = 0; i < mesh.Indices.Length; i += 3 * 7)
                {
                    Vector3 a = Corner(mesh.Indices[i]), b = Corner(mesh.Indices[i + 1]), c = Corner(mesh.Indices[i + 2]);
                    //A cell slid shut has no surface
                    if (MathF.Abs(Vector3.Cross(b - a, c - a).Y) < 1e-3f) continue;
                    Vector3 at = Inside(a, b, c);
                    Assert.Equal(at.Y, drawn(at.X, at.Z), 0.005f);
                    grown = MathF.Max(grown, MathF.Abs(at.Y - Height(at.X, at.Z)));
                    asked++;
                }
                Assert.True(asked > 150, $"only {asked} triangles asked at {range}");
            }

            //And grown cells do cut the bank, or the check sees nothing
            Assert.True(grown > 0.1f, $"the patch is nowhere more than {grown} off its field");
        }
    }
}
