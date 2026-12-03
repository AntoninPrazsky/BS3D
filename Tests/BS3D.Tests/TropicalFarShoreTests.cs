using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The lagoon's far shore (#1218): two ranges of hills, one seen over the other (<c>TropicalTerrain.fxh</c>'s
    /// <c>TropicalHills</c>, <see cref="TerrainMirror.Tropical"/>), and the jungle and the palms that stand on the front one on High
    /// and Ultra (<see cref="TropicalFarStand"/>).
    /// </summary>
    public class TropicalFarShoreTests
    {
        private readonly ITestOutputHelper _output;

        public TropicalFarShoreTests(ITestOutputHelper output) => _output = output;

        private static readonly TropicalSceneConfig CONFIG = new();
        private static readonly Lazy<List<StandTree>[]> PLANTED = new(() => TropicalFarStand.Plant(CONFIG, TropicalBackdrop.DrawnGround(CONFIG)));

        //The land's triangle under a tree, on the grid the pass is given
        private static float Ground(StandTree tree) => TerrainMirror.OnGrid((x, z) => TerrainMirror.Tropical(x, z, CONFIG),
            TropicalBackdrop.TROPICAL_GRID_N, TropicalBackdrop.TROPICAL_EXTENT, tree.Place.X, tree.Place.Z);

        [Fact]
        public void EveryTreeStandsInTheGroundTheGridDraws()
        {
            //A foot over the triangle it stands on floats, and one deep under it is a crown lying on the hill
            float off = 0f;
            foreach (StandTree tree in PLANTED.Value.SelectMany(draw => draw))
            {
                float ground = Ground(tree);
                Assert.InRange(ground - tree.Place.Y, 0.2f, 0.7f);
                off = MathF.Max(off, MathF.Abs(ground - TerrainMirror.Tropical(tree.Place.X, tree.Place.Z, CONFIG)));
            }
            _output.WriteLine(FormattableString.Invariant($"the grid leaves the height field by up to {off:F2} under a tree"));
        }

        [Fact]
        public void PalmsStandOnTheBeachAndTheJungleOverIt()
        {
            List<StandTree>[] planted = PLANTED.Value;
            TropicalFarStandConfig stand = CONFIG.FarStand;
            int palms = 0, jungle = 0, scrub = 0;
            for (int k = 0; k < planted.Length; k++)
                foreach (StandTree tree in planted[k])
                {
                    float over = Ground(tree) - CONFIG.Water.LevelY;
                    Assert.True(over >= stand.PalmFoot, $"a tree stands {over:F2} over the water");
                    Assert.True(new Vector2(tree.Place.X, tree.Place.Z).Length() > CONFIG.Terrain.ShoreRadius + 100f, "a tree of the far shore stands on the arena's own");

                    if (k >= TropicalFarStand.PALMS) { Assert.True(over < stand.JungleFoot, $"a palm {over:F2} over the water, among the jungle"); palms++; }
                    else if (over < stand.JungleFoot) { Assert.True(tree.Place.W + tree.Shape.X < 4f, "a jungle tree on the beach"); scrub++; }
                    else jungle++;
                }

            _output.WriteLine($"{jungle} trees, {scrub} scrub, {palms} palms");
            Assert.InRange(jungle, 4000, 14000);
            Assert.InRange(palms, 200, 2000);
        }

        [Theory]
        [InlineData(-7f)]     //the play lens
        [InlineData(30f)]     //and as high as the tour and the menu ride
        public void NoHillsideALensSeesIsBare(float eye)
        {
            //Every place of the front range the lens has a line to carries a tree within a cell and a half: the far side of a crest is left
            //bare, and what is left out must be what is hidden
            TropicalFarStandConfig stand = CONFIG.FarStand;
            float reach = 1.5f * stand.Spacing;
            static (int, int) Cell(float x, float z, float size) => ((int)MathF.Floor(x / size), (int)MathF.Floor(z / size));
            var standing = PLANTED.Value.SelectMany(draw => draw).ToLookup(tree => Cell(tree.Place.X, tree.Place.Z, reach));

            int seen = 0;
            for (float degrees = 0f; degrees < 360f; degrees += 1.5f)
            {
                (float sine, float cosine) = MathF.SinCos(MathHelper.ToRadians(degrees));
                float skyline = float.MinValue;
                for (float r = CONFIG.Terrain.RingRadius - CONFIG.Terrain.RingNoise; r < stand.OuterRadius - reach; r += 2f)
                {
                    float x = cosine * r, z = sine * r, y = TerrainMirror.Tropical(x, z, CONFIG), rise = (y - eye) / r;
                    if (rise < skyline) continue;
                    skyline = rise;
                    if (y - CONFIG.Water.LevelY < stand.JungleFoot + 1f) continue;

                    seen++;
                    (int cx, int cz) = Cell(x, z, reach);
                    bool near = false;
                    for (int i = -1; i <= 1 && !near; i++)
                        for (int j = -1; j <= 1 && !near; j++)
                            near = standing[(cx + i, cz + j)].Any(tree => Vector2.Distance(new Vector2(tree.Place.X, tree.Place.Z), new Vector2(x, z)) < reach);
                    Assert.True(near, FormattableString.Invariant($"bare ground at ({x:F0}, {z:F0}), {r:F0} out, seen from {eye}"));
                }
            }
            Assert.True(seen > 3000, $"only {seen} places looked at");
        }

        [Fact]
        public void TheSameShoreIsPlantedEveryTime()
        {
            List<StandTree>[] again = TropicalFarStand.Plant(CONFIG, TropicalBackdrop.DrawnGround(CONFIG));
            for (int k = 0; k < again.Length; k++)
                Assert.Equal(PLANTED.Value[k].Select(tree => (tree.Place, tree.Shape, tree.Stance)), again[k].Select(tree => (tree.Place, tree.Shape, tree.Stance)));
        }

        //What the play lens sees of the hills, by a bearing: how high the front range's crest stands over the eye, and the back one's
        private static (float Front, float Back) Skyline(float bearing)
        {
            TropicalTerrainConfig terrain = CONFIG.Terrain;
            const float EYE = -7f;
            float front = float.MinValue, back = float.MinValue;
            for (float r = terrain.RingRadius - terrain.RingNoise; r < 620f; r += 3f)
            {
                float rise = (TerrainMirror.Tropical(MathF.Cos(bearing) * r, MathF.Sin(bearing) * r, CONFIG) - EYE) / r;
                if (r < terrain.RingRadius + terrain.RingNoise + terrain.RingWidth) front = MathF.Max(front, rise);
                else back = MathF.Max(back, rise);
            }
            return (front, back);
        }

        [Fact]
        public void ASecondRangeShowsOverTheFirst()
        {
            int seen = 0, tall = 0, bearings = 0;
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int i = 0; i < 360; i++)
            {
                float bearing = MathHelper.ToRadians(i);
                //Out of the channel, where the sea is to reach the horizon
                if (MathF.Cos(bearing - CONFIG.Terrain.ChannelBearing) > 0.8f) continue;

                (float front, float back) = Skyline(bearing);
                bearings++;
                if (back > front) seen++;
                if (front > 0.5f * back) tall++;
                lowest = MathF.Min(lowest, MathF.Max(front, back));
                highest = MathF.Max(highest, MathF.Max(front, back));
            }

            _output.WriteLine(string.Format(CultureInfo.InvariantCulture, "the second range over the first at {0} of {1} bearings, the first at least half as tall at {2}; the skyline {3:F3} to {4:F3} over the eye",
                seen, bearings, tall, lowest, highest));

            //Both are in the picture nearly all the way round: neither hides the other, nor stands as its foot
            Assert.True(seen > 0.75f * bearings);
            Assert.True(tall > 0.75f * bearings);

            //And the skyline has peaks and saddles, where it was one smooth swell
            Assert.True(highest > 1.8f * lowest);
        }

        [Fact]
        public void TheSeaReachesTheHorizonThroughTheChannel()
        {
            (float front, float back) = Skyline(CONFIG.Terrain.ChannelBearing);
            Assert.True(MathF.Max(front, back) < 0f, "the hills close the channel");
        }

        [Fact]
        public void TheMirrorsConstantsAreTheShaders()
        {
            string source = Repository.Text("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "TropicalTerrain.fxh");
            float Shader(string name)
            {
                Match match = Regex.Match(source, @"static const float " + name + @" = ([0-9.]+);");
                Assert.True(match.Success, $"TropicalTerrain.fxh states no {name}");
                return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            }

            Assert.Equal(TerrainMirror.HILL_VALLEY, Shader("HILL_VALLEY"));
            Assert.Equal(TerrainMirror.HILL_VALLEY_DEPTH, Shader("HILL_VALLEY_DEPTH"));
            Assert.Equal(TerrainMirror.HILL_SPURS, Shader("HILL_SPURS"));
            Assert.Equal(TerrainMirror.BACK_SPURS, Shader("BACK_SPURS"));
            Assert.Equal(TerrainMirror.BACK_BEGINS, Shader("BACK_BEGINS"));
            Assert.Equal(TerrainMirror.BACK_RISES, Shader("BACK_RISES"));
        }
    }
}
