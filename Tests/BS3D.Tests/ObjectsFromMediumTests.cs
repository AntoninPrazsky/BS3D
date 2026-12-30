using BS3D;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The owner's rule that things are drawn from Medium at the latest (#1420), in the three scenes that broke it: the
    /// daytime forest's standing snags and fallen logs and the outback's small red stones (#1439) and the volcano's broadleaves
    /// (#1446) stand at Medium, High and Ultra, and not at Low or Potato. Asked of the presets themselves, through the choice
    /// each draw makes, with no device. What they look like is the captures'.
    /// </summary>
    public class ObjectsFromMediumTests
    {
        public static TheoryData<QualityLevel> Tiers => new() { QualityLevel.Potato, QualityLevel.Low, QualityLevel.Medium, QualityLevel.High, QualityLevel.Ultra };

        //What BS3DGame.ApplyQuality hands the scene renderer
        private static bool Fine(QualityLevel tier) => QualityPreset.Presets[(int)tier].FineMeshes;
        private static float Detail(QualityLevel tier) => QualityLevels.DropsSceneDetail(tier) ? 0f : 1f;

        //The owner's line (QualityLevel's own order does not say it: Potato is its last)
        private static bool FromMedium(QualityLevel tier) => tier is QualityLevel.Medium or QualityLevel.High or QualityLevel.Ultra;

        private static int Drawn(ForestPasses.Culled set) => set.Counts.Sum();

        /// <summary>
        /// Every snag and every log the config plants, in the camera's pass and in the sun's alike, from Medium; none below it; and
        /// the boulders, the stumps and the trees still thicken with High alone. A lens over the wood that sees all of it, so
        /// nothing is culled. Seen to fail at Medium with the two kinds selected by <c>fineMeshes</c>, as they were.
        /// </summary>
        [Theory]
        [MemberData(nameof(Tiers))]
        public void TheForestsDeadWoodStandsFromMedium(QualityLevel tier)
        {
            var config = new ForestSceneConfig();
            ForestPasses passes = ForestCullingTests.Passes(out ForestScatter wood);
            var lens = new Vector3(0f, 600f, 0f);
            Matrix all = Matrix.CreateLookAt(lens, Vector3.Zero, Vector3.UnitZ) * Matrix.CreateOrthographic(2000f, 2000f, 1f, 1200f);

            bool fine = Fine(tier), stands = FromMedium(tier);
            bool deadWood = ForestScatter.DeadWoodStands(fine, Detail(tier));
            foreach (bool sun in new[] { true, false })
            {
                if (sun) passes.SunPass(all, lens, fine, deadWood);
                else passes.CameraPass(all, lens, fine, deadWood);

                Assert.Equal(stands ? config.Snags.FineCount : 0, Drawn(passes.Snags));
                Assert.Equal(stands ? config.Logs.FineCount : 0, Drawn(passes.Logs));
                Assert.Equal(wood.RocksAt(fine).Sum(v => v.Length), Drawn(passes.Rocks));
                Assert.Equal(wood.StumpsAt(fine).Sum(v => v.Length), Drawn(passes.Stumps));
                Assert.Equal(wood.BroadleavesAt(fine).Sum(v => v.Length), Drawn(passes.Broadleaves));
                Assert.Equal(wood.ConifersAt(fine).Sum(v => v.Length), Drawn(passes.Conifers));
            }
        }

        /// <summary>
        /// The aurora, whose wood the same passes draw, has its snags and its logs at every tier as it had: the answer changes
        /// nothing where the config plants no more of them.
        /// </summary>
        [Fact]
        public void TheAurorasDeadWoodIsEveryTiers()
        {
            ForestSceneConfig config = new AuroraSceneConfig().Terrain;
            ForestScatter wood = ForestScatterRenderer.Plant(ForestScatterRenderer.DEFAULT_SEED, config, (_, _) => 0f);

            Assert.True(wood.Snags.Sum(v => v.Length) > 0 && wood.Logs.Sum(v => v.Length) > 0, "the aurora plants dead wood");
            Assert.Same(wood.SnagsAt(false), wood.SnagsAt(true));
            Assert.Same(wood.LogsAt(false), wood.LogsAt(true));
        }

        /// <summary>
        /// Every host tells both of its passes the same answer: a snag drawn and not cast stands on lit floor, and one cast and not
        /// drawn leaves a shadow of nothing. Seen to fail with one host's sun pass handed <c>FineMeshes</c> twice.
        /// </summary>
        [Theory]
        [InlineData("Game", "BS3DGame.Scene.cs")]
        [InlineData("Testbed", "Testbed.Draw.cs")]
        [InlineData("MapEditor", "MapEditor.cs")]
        public void EveryHostDrawsAndCastsTheSameDeadWood(string folder, string file)
        {
            string source = Repository.Code(folder, file);
            foreach (string scatter in new[] { "_forestScatter", "_auroraScatter" })
            {
                Assert.Matches(scatter + @"\??\.Draw\(\w+, _sceneRenderer\.FineMeshes, _sceneRenderer\.ForestDeadWood\);", source);
                Assert.Matches(scatter + @"\??\.DrawShadow\(shadowViewProjection, _sceneRenderer\.FineMeshes, _sceneRenderer\.ForestDeadWood, \w+\);", source);
            }
        }

        /// <summary>
        /// What a ball meets goes by the same answer as what is drawn: the forest's backdrop asks it for its solids, and the Game hands
        /// the level's world whether that answer changed. With High's <c>FineMeshes</c> in either place, Medium would draw snags a ball
        /// passes through.
        /// </summary>
        [Fact]
        public void TheSnagsAreSolidWhereTheyAreDrawn()
        {
            Assert.Matches(@"ForestSolids\.OfDaytime\(_planting, _forestConfig, _lamps, Services\.FineMeshes,\s*ForestScatter\.DeadWoodStands\(Services\.FineMeshes, _sceneDetail\)\);",
                Repository.Code(Repository.CoreSource("ForestBackdrop.cs")));
            Assert.Contains("public bool ForestDeadWood => ForestScatter.DeadWoodStands(FineMeshes, SceneDetail);",
                Repository.Code(Repository.CoreSource("SceneRenderer.cs")));
            Assert.Contains("internal bool SceneDeadWood => _scene == SceneKind.Forest && _sceneRenderer?.ForestDeadWood == true;",
                Repository.Code("Game", "BS3DGame.Scene.cs"));
        }

        /// <summary>
        /// A log lies along the floor it is on (<see cref="ForestScatter.LayLogs"/>): from end to end its underside is in the floor as it is drawn
        /// and its top out of it, on the forest's hills as on its clearing. Seen to fail with the logs left as they were planted, by
        /// the height at their middles and level: 13 of the 26 had a part more than 0.3 over the floor, the worst 2.65.
        /// </summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void AFallenLogLiesOnTheFloor(int roll)
        {
            var config = new ForestSceneConfig();
            ForestScatter wood = ForestScatterRenderer.Plant(ForestScatterRenderer.DEFAULT_SEED + roll, config, (x, z) => TerrainMirror.Forest(x, z, config));
            (int logs, float steepest) = AssertLogsLie(wood.FineLogs, config.Logs, (x, z) => ForestBackdrop.DrawnFloor(config, x, z));

            Assert.Equal(config.Logs.FineCount, logs);
            Assert.True(steepest > 0.3f, $"the steepest log climbs {steepest:0.00} of its length: no hill was asked about");
        }

        /// <summary><see cref="AssertLogsLie(ModelInstance[][], Slab[][], Func{float, float, float})"/> for a wood's logs, the forest's
        /// or the aurora's (<see cref="AuroraSnowfieldTests"/>).</summary>
        internal static (int Logs, float Steepest) AssertLogsLie(ModelInstance[][] wood, ForestDeadwoodConfig config, Func<float, float, float> floor)
        {
            var bodies = new Slab[wood.Length][];
            for (int v = 0; v < wood.Length; v++)
            {
                Vector2 shape = ForestScatterRenderer.LOG_SHAPES[v];
                bodies[v] = DeadwoodMesh.Body(config.Length * shape.X, config.Radius * shape.Y, ForestScatterRenderer.LOG_SEEDS[v]);
            }

            return AssertLogsLie(wood, bodies, floor);
        }

        /// <summary>Every log of <paramref name="wood"/>, by variant as <paramref name="bodies"/> are, lies in <paramref name="floor"/>
        /// from end to end: the one measure of every scene whose logs are laid by <see cref="GroundSettling.LayAlong"/>. How many there
        /// are, and the most one climbs over its length.</summary>
        internal static (int Logs, float Steepest) AssertLogsLie(ModelInstance[][] wood, Slab[][] bodies, Func<float, float, float> floor)
        {
            int logs = 0;
            float steepest = 0f;
            for (int v = 0; v < wood.Length; v++)
            {
                Slab[] body = bodies[v];
                foreach (ModelInstance log in wood[v])
                {
                    Vector3 along = new(log.World.M11, log.World.M12, log.World.M13);
                    float scale = along.Length(), over = GroundSettling.Highest(log.World, body, floor);
                    Assert.True(over < 0.01f, FormattableString.Invariant($"a log at {log.World.Translation} hangs {over:0.00} over the floor"));

                    int buried = 0;
                    foreach (Slab slab in body)
                    {
                        Vector3 axis = Vector3.Transform(new Vector3(slab.OffsetX, (slab.Bottom + slab.Top) * 0.5f, slab.OffsetZ), log.World);
                        if (axis.Y + slab.Radius * scale < floor(axis.X, axis.Z)) buried++;
                    }
                    Assert.True(buried <= body.Length / 5, $"a log at {log.World.Translation} is under the floor for {buried} of its {body.Length} parts");

                    //Its axes are still a rotation at one scale: the shader turns normals by them
                    Vector3 up = new(log.World.M21, log.World.M22, log.World.M23), back = new(log.World.M31, log.World.M32, log.World.M33);
                    Assert.True(MathF.Abs(Vector3.Dot(along, up)) < 1e-3f && Vector3.Distance(Vector3.Cross(along, up) / scale, back) < 1e-3f,
                        $"a log at {log.World.Translation} is sheared or mirrored");

                    steepest = MathF.Max(steepest, MathF.Abs(along.Y) / scale);
                    logs++;
                }
            }

            return (logs, steepest);
        }

        /// <summary>
        /// The outback's small red stones, all 4,600 of them, are drawn from Medium and cast there, and not at Low; and every
        /// other kind of thing on its plain is there at every tier, in whichever of its meshes. Seen to fail at Medium with the stones'
        /// buckets marked High's (<c>fineMeshes: true</c>), as they were.
        /// </summary>
        [Theory]
        [MemberData(nameof(Tiers))]
        public void TheOutbacksRedStonesLieFromMedium(QualityLevel tier)
        {
            var config = new OutbackSceneConfig();
            List<TerrainMirror.Footprint> footprints = TerrainMirror.OutbackFootprints(config, OutbackBackdrop.PLANTING_REACH);
            var planting = new OutbackPlanting(null, (x, z) => TerrainMirror.Outback(x, z, config), footprints, OutbackBackdrop.PLANTING_SEED);

            int stones = 0;
            var others = new HashSet<OutbackLayer>();
            for (int i = 0; i < planting.Buckets.Length; i++)
            {
                ScatterBucket bucket = planting.Buckets[i];
                bool drawn = PlantPass.Drawn(bucket, Detail(tier) > 0.5f, Fine(tier));
                if (planting.Kinds[i] == OutbackLayer.Gibber)
                {
                    Assert.True(bucket.CastsShadow, "a red stone casts");
                    if (drawn) stones += bucket.Count;
                }
                else if (drawn) others.Add(planting.Kinds[i]);
            }

            foreach (OutbackLayer kind in planting.Kinds.Where(k => k != OutbackLayer.Gibber))
                Assert.True(others.Contains(kind), $"nothing of {kind} is drawn at {tier}");

            Assert.Equal(FromMedium(tier) ? 4600 : 0, stones);
        }

        /// <summary>
        /// The volcano's broadleaves by the village and the river (#1446), all of them and each on its own stem, are drawn from
        /// Medium and not at Low; and so is every other bucket of the land past the field: what Medium draws of it is what Ultra
        /// does, so nothing there waits for High. Seen to fail at Medium with the broadleaves' buckets marked High's
        /// (<c>fineMeshes: true</c>), as they were.
        /// </summary>
        [Theory]
        [MemberData(nameof(Tiers))]
        public void TheVolcanosBroadleavesStandFromMedium(QualityLevel tier)
        {
            var config = new VolcanoSceneConfig();
            VolcanoCountry country = VolcanoCountry.Of(config);
            using var planting = new VolcanoCountryPlanting(null, config, country, (x, z) => TerrainMirror.Volcano(x, z, config, country), 7480);
            ScatterBucket[] land = planting.Quarters.SelectMany(q => q.Buckets).ToArray();
            ScatterBucket[] drawn = land.Where(b => PlantPass.Drawn(b, Detail(tier) > 0.5f, Fine(tier))).ToArray();

            static HashSet<Vector3> Feet(IEnumerable<ScatterBucket> buckets) => buckets.SelectMany(b => b.Placed).Select(p => p.World.Translation).ToHashSet();
            HashSet<Vector3> crowns = Feet(drawn.Where(b => b.Diffuse == VolcanoCountryPlanting.LEAF));
            Assert.Equal(FromMedium(tier) ? VolcanoCountryPlanting.BROADLEAVES : 0, crowns.Count);
            Assert.True(crowns.IsSubsetOf(Feet(drawn.Where(b => b.Diffuse != VolcanoCountryPlanting.LEAF))), "a crown without its stem");

            Assert.Equal(FromMedium(tier) ? land.Length : 0, drawn.Length);
        }

        /// <summary>
        /// One answer decides the land past the volcano's field, its trees included, for the picture, the sun's map and the colliders:
        /// the picture asks <c>CountryDrawn</c>, which reads the full detail alone, and hands the pass every bucket of the
        /// quarters in view; the map and the colliders are told of no part of the land at any tier, so no tier draws a tree whose shadow or
        /// whose collider another tier has. Seen to fail with <c>CountryDrawn</c> asking High's <c>FineMeshes</c>, and with a bucket left to cast.
        /// </summary>
        [Fact]
        public void TheVolcanosLandIsDecidedInOnePlace()
        {
            string source = Repository.Code(Repository.CoreSource("VolcanoBackdrop.cs"));
            Assert.Contains("public bool CountryDrawn => _country != null && _sceneDetail > 0.5f && (Layers & VolcanoLayer.Country) != 0;", source);
            Assert.Contains("if (CountryDrawn) DrawCountry(frame);", source);
            Assert.Contains("_countryVisible.AddRange(quarter.Buckets);", source);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, @"\bDrawCountry\(frame\)"));
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, @"_plants\.DrawShadowCasters\("));
            Assert.Contains("_plants.DrawShadowCasters(shadowViewProjection, _planting.Buckets, Services.FineMeshes);", source);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, @"solids\.With\("));
            Assert.Contains("solids.With(null, _planting.SolidCylinders, _planting.SolidTriangles);", source);

            var config = new VolcanoSceneConfig();
            using var planting = new VolcanoCountryPlanting(null, config, VolcanoCountry.Of(config), (_, _) => 0f, 7480);
            Assert.All(planting.Quarters.SelectMany(q => q.Buckets), b => Assert.False(b.CastsShadow, "the land casts nothing"));
        }
    }
}
