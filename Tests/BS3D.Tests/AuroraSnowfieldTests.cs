using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The aurora's snow and the wood standing in it (#963), without a device.
    /// <list type="bullet">
    /// <item>Every trunk stands in a collar of snow that rises against the bark itself (measured at the bark's edge, where
    /// the eye sees the join, not at the trunk's centre) and melts into the ground within its reach. The first cut drew the
    /// drift into the ground's mound map at a unit a texel under a grid of 0.75: it came out at four fifths of its height
    /// smeared over two units, and every foot read as a cylinder stuck into a plane. Seen to fail with the collars at no
    /// height (<see cref="AuroraSnowfieldConfig.TrunkDrift"/> 0).</item>
    /// <item>No log is buried whole (a fifth of its thickness at least shows over the snow) or lies on top of it. Seen to fail with
    /// <see cref="AuroraSnowfieldConfig.LogDrift"/> at 1.2 (buried).</item>
    /// <item>Every log lies along the snow it is on, hills and all, in six plantings (#1445). Seen to fail with the logs left as they were
    /// planted, by the height at their middles and level: 11 of the 18 had a part more than 0.3 over the snow, the worst 2.57.</item>
    /// <item>Nor does one hang over the coarse grid, which draws the snow past the fine one's edge, from any bearing of a ring round the
    /// island, in 24 plantings. Seen to fail with the logs laid on the fine grid alone.</item>
    /// <item>Every boulder and every stump of 24 plantings has the whole rim of its underside in the snow, on either grid, and every boulder
    /// shows <see cref="AuroraBackdrop.ROCK_SHOWS"/> over it and what it showed as it was planted, up to its own height, and stands where, and as wide as,
    /// it was planted (#1453). The planting before its
    /// boulders are seated, and a stump without its foot, are asked the same in the same test and have to fail it.</item>
    /// <item>Nor does a boulder go under the snow heaped at its foot, in 12 plantings. Seen to fail with
    /// <see cref="AuroraCollars.ROCK_HEAPED"/> at 9 (the heap by the stone's own height alone).</item>
    /// <item>The CPU mirror reads the mound map with the shader's bilinear arithmetic: at its texels to the bit, and
    /// anywhere against an independent bilinear in double precision.</item>
    /// </list>
    /// </summary>
    public class AuroraSnowfieldTests
    {
        private static readonly AuroraSceneConfig Config = new();
        private static readonly ForestScatter Planting = AuroraBackdrop.Plant(ForestScatterRenderer.DEFAULT_SEED, Config);
        private static readonly AuroraMoundMap Mounds = AuroraMoundMap.Bake(Planting, Config);
        private static float Ground(float x, float z) => TerrainMirror.Aurora(x, z, Config, Mounds);
        private static readonly AuroraCollars.Collar[] Collars = AuroraCollars.Build(Planting, Config, Ground);

        private static float Scale(Matrix world) => new Vector3(world.M11, world.M12, world.M13).Length();

        [Fact]
        public void EveryTrunkStandsInADriftAgainstItsBark()
        {
            Vector2 wind = TerrainMirror.SnowWind(Config.Snowfield);
            int index = 0, trees = 0;

            foreach (ModelInstance[] bucket in Planting.Conifers)
            {
                foreach (ModelInstance tree in bucket)
                {
                    AuroraCollars.Collar collar = Collars[index++];
                    float scale = Scale(tree.World);
                    Vector2 at = new(tree.World.M41, tree.World.M43);
                    Assert.Equal(at, new Vector2(collar.Place.X, collar.Place.Y));

                    for (int k = 0; k < 8; k++)
                    {
                        float angle = k * MathHelper.TwoPi / 8f;
                        Vector2 outward = new(MathF.Cos(angle), MathF.Sin(angle));
                        float downwind = Vector2.Dot(outward, wind);

                        //Up the bark: the snow stands well over the ground the grid draws, right where it meets the wood
                        float atBark = AuroraCollars.HeightAt(collar, collar.Place.W, downwind, Config.Snowfield.CollarLee);
                        Assert.True(atBark > 0.6f * Config.Snowfield.TrunkDrift * scale,
                            $"The snow against the trunk at ({at.X:F1}, {at.Y:F1}) stands {atBark:F3} up the bark, scale {scale:F2}");

                        //And it is over the foot: the foot is buried in the collar
                        Vector2 bark = at + outward * collar.Place.W;
                        Assert.True(Ground(bark.X, bark.Y) + atBark > tree.World.M42,
                            $"The trunk's foot at ({at.X:F1}, {at.Y:F1}) stands proud of its drift");

                        //And it melts into the ground by the end of its reach
                        float reach = collar.Place.W * AuroraCollars.INNER + collar.Shape.Y * AuroraCollars.LeeStretch(downwind, Config.Snowfield.CollarLee);
                        Assert.True(AuroraCollars.HeightAt(collar, reach, downwind, Config.Snowfield.CollarLee) <= 0f,
                            $"The drift round ({at.X:F1}, {at.Y:F1}) ends above the snow");
                    }

                    trees++;
                }
            }

            Assert.True(trees > 800, $"Only {trees} spruces were checked");
        }

        [Fact]
        public void NoLogIsBuriedWholeOrLiesOnTheSnow()
        {
            int first = Collars.Length - Planting.Logs[0].Length - Planting.Logs[1].Length, logs = 0;
            for (int v = 0; v < Planting.Logs.Length; v++)
            {
                float radius = Config.Terrain.Logs.Radius * ForestScatterRenderer.LOG_SHAPES[v].Y;
                float length = Config.Terrain.Logs.Length * ForestScatterRenderer.LOG_SHAPES[v].X;
                float bend = DeadwoodMesh.Bend(length, ForestScatterRenderer.LOG_SEEDS[v]);
                foreach (ModelInstance log in Planting.Logs[v])
                {
                    AuroraCollars.Collar collar = Collars[first + logs];
                    float r = radius * Scale(log.World);

                    //The middle of the log as DeadwoodMesh lays it, its axis 0.7 of the root's radius over the planted foot
                    Vector3 middle = Vector3.Transform(new Vector3(0f, radius * 0.7f, bend), log.World);
                    Vector2 core = new(collar.Place.X, collar.Place.Y);
                    float fromCore = Vector2.Distance(new Vector2(middle.X, middle.Z), core);
                    float snow = Ground(middle.X, middle.Z) + AuroraCollars.HeightAt(collar, fromCore, 0f, Config.Snowfield.CollarLee);

                    Assert.True(snow < middle.Y + 0.8f * r, $"The log at ({middle.X:F1}, {middle.Z:F1}) is buried: snow {snow:F2}, axis {middle.Y:F2}, radius {r:F2}");
                    Assert.True(snow > middle.Y - 0.6f * r, $"The log at ({middle.X:F1}, {middle.Z:F1}) lies on the snow: snow {snow:F2}, axis {middle.Y:F2}, radius {r:F2}");
                    logs++;
                }
            }

            Assert.Equal(Config.Terrain.Logs.Count, logs);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void NoFallenLogHangsOverTheSnow(int roll)
        {
            ForestScatter wood = AuroraBackdrop.Plant(ForestScatterRenderer.DEFAULT_SEED + roll, Config);
            AuroraMoundMap mounds = AuroraMoundMap.Bake(wood, Config);
            Func<float, float, float> snow = (x, z) => TerrainMirror.Aurora(x, z, Config, mounds);

            //The snow as it is drawn, the tails behind the trunks with it, and the logs as any tier picks them
            foreach (bool fine in new[] { false, true })
            {
                (int logs, float steepest) = ObjectsFromMediumTests.AssertLogsLie(wood.LogsAt(fine), Config.Terrain.Logs,
                    (x, z) => AuroraBackdrop.LowestDrawn(snow, x, z));
                Assert.Equal(Config.Terrain.Logs.Count, logs);

                //A log planted level leans 0.05 at most (ForestScatter's LOG_LEAN); the gentlest of the six plantings has one climbing 0.29
                Assert.True(steepest > 0.2f, $"the steepest log climbs {steepest:0.00} of its length: no hill was asked about");
            }
        }

        [Fact]
        public void NoFallenLogHangsOverTheGridItsLensSees()
        {
            const int PLANTINGS = 24, EYES = 16;
            const float HALF = AuroraBackdrop.FINE_EXTENT * 0.5f;
            ForestDeadwoodConfig logs = Config.Terrain.Logs;
            int onCoarse = 0;

            for (int roll = 0; roll < PLANTINGS; roll++)
            {
                ForestScatter wood = AuroraBackdrop.Plant(ForestScatterRenderer.DEFAULT_SEED + roll, Config);
                AuroraMoundMap mounds = AuroraMoundMap.Bake(wood, Config);
                float Snow(float x, float z) => TerrainMirror.Aurora(x, z, Config, mounds);

                for (int v = 0; v < wood.Logs.Length; v++)
                {
                    Vector2 shape = ForestScatterRenderer.LOG_SHAPES[v];
                    Slab[] body = DeadwoodMesh.Body(logs.Length * shape.X, logs.Radius * shape.Y, ForestScatterRenderer.LOG_SEEDS[v]);
                    foreach (ModelInstance log in wood.Logs[v])
                    {
                        for (int k = 0; k < EYES; k++)
                        {
                            //A ring farther out than the play camera's: the fine grid where the lens's square of it reaches, the coarse past it
                            (float sin, float cos) = MathF.SinCos(k * MathHelper.TwoPi / EYES);
                            Vector2 eye = new Vector2(cos, sin) * 40f;
                            float Drawn(float x, float z) => MathF.Max(MathF.Abs(x - eye.X), MathF.Abs(z - eye.Y)) < HALF
                                ? AuroraBackdrop.OnFineGrid(Snow, x, z) : AuroraBackdrop.OnCoarseGrid(Snow, x, z);

                            float over = GroundSettling.Highest(log.World, body, Drawn);
                            Assert.True(over < 0.01f, FormattableString.Invariant(
                                $"planting {roll}: from {eye} the log at {log.World.Translation} hangs {over:0.00} over the snow drawn there"));
                            if (MathF.Max(MathF.Abs(log.World.M41 - eye.X), MathF.Abs(log.World.M43 - eye.Y)) > HALF) onCoarse++;
                        }
                    }
                }
            }

            //About a third of them stand past the fine grid
            Assert.True(onCoarse > PLANTINGS * EYES * logs.Count / 5, $"only {onCoarse} were asked about on the coarse grid");
        }

        [Fact]
        public void EveryBoulderAndStumpStandsInTheSnowWithItsWholeRim()
        {
            const int PLANTINGS = 24;
            ForestRockConfig rocks = Config.Terrain.Rocks;
            ForestStumpConfig stumps = Config.Terrain.Stumps;
            int hung = 0, footless = 0, hidden = 0, seen = 0, cut = 0;

            for (int roll = 0; roll < PLANTINGS; roll++)
            {
                int seed = ForestScatterRenderer.DEFAULT_SEED + roll;
                ForestScatter wood = AuroraBackdrop.Plant(seed, Config, out AuroraMoundMap mounds);
                float Base(float x, float z) => TerrainMirror.AuroraBase(x, z, Config);
                ForestScatter planted = ForestScatterRenderer.Plant(seed, Config.Terrain, Base, (x, z) => AuroraBackdrop.LowestDrawn(Base, x, z));

                var known = new Dictionary<(float, float), float>();
                float Snow(float x, float z) => known.TryGetValue((x, z), out float y) ? y : known[(x, z)] = TerrainMirror.Aurora(x, z, Config, mounds);
                float Lowest(float x, float z) => AuroraBackdrop.LowestDrawn(Snow, x, z);
                float Highest(float x, float z) => AuroraBackdrop.HighestDrawn(Snow, x, z);

                for (int v = 0; v < wood.Rocks.Length; v++)
                {
                    Vector3[] stone = ForestScatterRenderer.RockSurface(rocks, v);
                    Vector3[] rim = Array.FindAll(stone, point => point.Y == 0f);
                    float own = stone.Max(point => point.Y);
                    for (int i = 0; i < wood.Rocks[v].Length; i++)
                    {
                        Matrix world = wood.Rocks[v][i].World, before = planted.Rocks[v][i].World;
                        float over = RimOver(world, rim, Lowest), shows = GroundSettling.Shows(world, stone, Highest);
                        Assert.True(over <= 0f, FormattableString.Invariant($"planting {roll}: the rim of the boulder at {world.Translation} stands {over:0.00} over the snow"));
                        Assert.True(shows > AuroraBackdrop.ROCK_SHOWS - 0.005f, FormattableString.Invariant($"planting {roll}: the boulder at {world.Translation} shows {shows:0.00}"));
                        float showed = MathF.Min(own * Scale(before), GroundSettling.Shows(before, stone, Highest));
                        Assert.True(shows > showed - 0.005f, FormattableString.Invariant($"planting {roll}: the boulder at {world.Translation} shows {shows:0.00} and showed {showed:0.00}"));

                        Assert.Equal((before.M41, before.M43), (world.M41, world.M43));
                        Assert.Equal(Scale(before), Scale(world), 4);
                        Assert.Equal(world, wood.FineRocks[v][i].World);

                        if (RimOver(before, rim, Lowest) > 0.05f) hung++;
                        if (GroundSettling.Shows(before, stone, Highest) < AuroraBackdrop.ROCK_SHOWS) hidden++;
                        seen++;
                    }
                }

                for (int v = 0; v < wood.Stumps.Length; v++)
                {
                    //The edge of the mesh's own underside, and of the same stump without its foot
                    StumpMesh.Shape shape = ForestScatterRenderer.StumpShape(stumps, v);
                    Vector3[] foot = StumpMesh.Rim(shape), flat = StumpMesh.Rim(shape with { Foot = 0f });
                    foreach (ModelInstance stump in wood.Stumps[v])
                    {
                        float over = RimOver(stump.World, foot, Lowest);
                        Assert.True(over < 0f, FormattableString.Invariant($"planting {roll}: the foot of the stump at {stump.World.Translation} stands {over:0.00} over the snow"));
                        if (RimOver(stump.World, flat, Lowest) > 0.05f) footless++;
                        cut++;
                    }
                }
            }

            Assert.Equal(PLANTINGS * rocks.Count, seen);
            Assert.Equal(PLANTINGS * stumps.Count, cut);

            //What the check answers for the wood without the seat and without the foot: over half of the boulders and a third of the stumps
            Assert.True(hung > seen / 2 && hidden > 0, $"as planted {hung} of {seen} boulders hang and {hidden} show too little: the check sees nothing");
            Assert.True(footless > cut / 3, $"without a foot {footless} of {cut} stumps hang: the check sees nothing");
        }

        [Fact]
        public void NoBoulderGoesUnderTheSnowHeapedAtIt()
        {
            const int PLANTINGS = 12;
            int seen = 0;
            for (int roll = 0; roll < PLANTINGS; roll++)
            {
                ForestScatter wood = AuroraBackdrop.Plant(ForestScatterRenderer.DEFAULT_SEED + roll, Config, out AuroraMoundMap mounds);
                float Snow(float x, float z) => TerrainMirror.Aurora(x, z, Config, mounds);
                AuroraCollars.Collar[] collars = AuroraCollars.Build(wood, Config, Snow);

                //The boulders' collars come after the trees' and the snags'
                int index = 0;
                foreach (ModelInstance[] bucket in wood.Conifers) index += bucket.Length;
                foreach (ModelInstance[] bucket in wood.Snags) index += bucket.Length;
                for (int v = 0; v < wood.Rocks.Length; v++)
                {
                    Vector3[] stone = ForestScatterRenderer.RockSurface(Config.Terrain.Rocks, v);
                    foreach (ModelInstance rock in wood.Rocks[v])
                    {
                        AuroraCollars.Collar collar = collars[index++];
                        Assert.Equal((rock.World.M41, rock.World.M43), (collar.Place.X, collar.Place.Y));
                        float shows = GroundSettling.Shows(rock.World, stone, Snow);
                        //At its full rise, which is inside the stone, where the crown stands
                        float heaped = AuroraCollars.HeightAt(collar, 0f, 0f, Config.Snowfield.CollarLee);
                        Assert.True(heaped < 0.7f * shows, FormattableString.Invariant(
                            $"planting {roll}: the boulder at {rock.World.Translation} shows {shows:0.00} and the snow against it stands {heaped:0.00}"));
                        seen++;
                    }
                }
            }
            Assert.Equal(PLANTINGS * Config.Terrain.Rocks.Count, seen);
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

        [Fact]
        public void TheMirrorReadsTheMapAsTheShaderDoes()
        {
            var random = new Random(963);

            //At a texel's centre the bilinear weights are 0 and the height is that texel's own, to the bit
            for (int i = 0; i < 2000; i++)
            {
                int tx = random.Next(AuroraMoundMap.SIZE - 1), tz = random.Next(AuroraMoundMap.SIZE - 1);
                float x = AuroraMoundMap.ORIGIN.X + (tx + 0.5f) * AuroraMoundMap.TEXEL;
                float z = AuroraMoundMap.ORIGIN.Y + (tz + 0.5f) * AuroraMoundMap.TEXEL;
                Assert.Equal(Mounds.Texel(tx, tz).X, Mounds.Height(x, z));
            }

            //Anywhere on the map, against an independent bilinear over the four texels round the point, in double precision;
            //half of the points beside trees, where the map is not flat
            int besideTrees = 0;
            for (int i = 0; i < 4000; i++)
            {
                double x, z;
                if (i % 2 == 0)
                {
                    ModelInstance[] bucket = Planting.Conifers[random.Next(Planting.Conifers.Length)];
                    ModelInstance tree = bucket[random.Next(bucket.Length)];
                    x = tree.World.M41 + (random.NextDouble() - 0.5) * 8.0;
                    z = tree.World.M43 + (random.NextDouble() - 0.5) * 8.0;
                    besideTrees++;
                }
                else
                {
                    x = (random.NextDouble() - 0.5) * (AuroraMoundMap.SIZE - 4) * AuroraMoundMap.TEXEL;
                    z = (random.NextDouble() - 0.5) * (AuroraMoundMap.SIZE - 4) * AuroraMoundMap.TEXEL;
                }

                double tx = (x - AuroraMoundMap.ORIGIN.X) / AuroraMoundMap.TEXEL - 0.5, tz = (z - AuroraMoundMap.ORIGIN.Y) / AuroraMoundMap.TEXEL - 0.5;
                int cx = (int)Math.Floor(tx), cz = (int)Math.Floor(tz);
                double fx = tx - cx, fz = tz - cz;
                double expected = (1 - fz) * ((1 - fx) * Mounds.Texel(cx, cz).X + fx * Mounds.Texel(cx + 1, cz).X)
                    + fz * ((1 - fx) * Mounds.Texel(cx, cz + 1).X + fx * Mounds.Texel(cx + 1, cz + 1).X);

                Assert.InRange(Mounds.Height((float)x, (float)z), expected - 1e-4, expected + 1e-4);
            }

            Assert.Equal(2000, besideTrees);

            //And off the map there is none
            Assert.Equal(0f, Mounds.Height(-AuroraMoundMap.ORIGIN.X + 5f, 0f));
        }
    }
}
