using Microsoft.Xna.Framework;
using Prazsky.BS3D.Levels;
using Prazsky.Core;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The savanna's sun (#1435): a height and a bearing of the scene's own, on the edge of the wall of balls every one of its
    /// levels opens on, one sun for all ten, and its shafts dimmed by the clouds the player sees. Each seen to fail on a mutation,
    /// named at the test.
    /// </summary>
    public class SavannaSunTests
    {
        private const byte SAVANNA_DOME = 14;

        private static readonly SavannaSceneConfig Savanna = new();

        private readonly ITestOutputHelper _output;

        public SavannaSunTests(ITestOutputHelper output) => _output = output;

        private static Vector3 Towards((float Elevation, float Azimuth) sun) => SceneRenderer.DirectionFromElevationAzimuth(sun.Elevation, sun.Azimuth);

        /// <summary>
        /// The savanna brings the dome its levels name and stands a sun of its own under it, bearing included; the dome keeps its
        /// own. Fails with the height or the bearing moved, and with the dome not brought.
        /// </summary>
        [Fact]
        public void TheSavannaStatesItsSun()
        {
            Assert.Equal(SAVANNA_DOME, SkyDome.SceneDefault(SceneKind.Savanna));
            Assert.Equal((17f, 194.5f), SkyDome.SunOver(SceneKind.Savanna, SAVANNA_DOME));
            Assert.Equal((30f, 95f), SkyDome.SunOf(SAVANNA_DOME));
        }

        //The savanna's levels as a player has them: the balls where they hang, and the lenses the overview holds, the one a level
        //opens on and, a few seconds later and for as long as it is played, the closer one it focuses to (PlayViewOpenings)
        private static IEnumerable<PlayViewOpenings.Opening> Openings(float aspect = 16f / 9f) =>
            Shipped.LevelFiles().Where(path => Level.Load(path).Scene == SceneKind.Savanna).Select(path => PlayViewOpenings.Open(path, aspect));

        //How much of the disc the balls hide from a lens, 0 to 1
        private static float Hidden(List<Vector3> balls, Vector3 lens, (float Elevation, float Azimuth) sun)
        {
            const float STEP = MountainSunTests.DISC / 6f, BALL = 0.5f;
            int hidden = 0, asked = 0;
            for (float aside = -MountainSunTests.DISC; aside <= MountainSunTests.DISC; aside += STEP)
                for (float up = -MountainSunTests.DISC; up <= MountainSunTests.DISC; up += STEP)
                {
                    if (aside * aside + up * up > MountainSunTests.DISC * MountainSunTests.DISC) continue;
                    Vector3 way = Towards((sun.Elevation + up, sun.Azimuth + aside / MathF.Cos(MathHelper.ToRadians(sun.Elevation))));
                    asked++;
                    foreach (Vector3 ball in balls)
                    {
                        Vector3 to = ball - lens;
                        if ((to - way * Vector3.Dot(to, way)).LengthSquared() < BALL * BALL) { hidden++; break; }
                    }
                }

            return hidden / (float)asked;
        }

        /// <summary>
        /// In each of the ten levels, from the lens it is played from, the edge of the cluster crosses the sun's disc: part of it
        /// hidden, and enough of it out to be seen, so light comes past the balls; and from the lens the level opens on, farther
        /// off, some of it is out too. Straight ahead, where the desert's and the mountains' stand, every one of these walls hides
        /// it whole. Fails with the sun one degree farther out (the disc clear of the narrow walls) and one farther in (whole
        /// behind the wide ones).
        /// </summary>
        [Fact]
        public void TheClustersEdgeCutsItsDiscAsEveryLevelIsPlayed()
        {
            var openings = Openings().ToList();
            (float Elevation, float Azimuth) sun = SkyDome.SunOver(SceneKind.Savanna, SAVANNA_DOME);

            Assert.Equal(10, openings.Count);
            foreach (PlayViewOpenings.Opening opening in openings)
                foreach ((string pose, Vector3 lens, _, _) in opening.Poses)
                {
                    float hidden = Hidden(opening.Balls, lens, sun), ahead = Hidden(opening.Balls, lens, (sun.Elevation, 180f));
                    _output.WriteLine(FormattableString.Invariant($"{opening.Level}, {pose}: {hidden:P0} of the disc hidden, straight ahead {ahead:P0}"));

                    bool played = pose.StartsWith("focused", StringComparison.Ordinal);
                    Assert.True(hidden < 0.85f && (!played || hidden > 0.1f), $"{opening.Level}, {pose}: the balls hide {hidden:P0} of the disc");
                    Assert.True(ahead > 0.95f, $"{opening.Level}, {pose}: no wall straight ahead, {ahead:P0} of the disc hidden there");
                }
        }

        /// <summary>
        /// The whole disc is in the frame, on the left of it, from the lens a level opens on and from the one it is played from,
        /// at 16:9 and on an ultrawide panel alike. Fails on the dome's own bearing.
        /// </summary>
        [Theory]
        [InlineData(16f / 9f)]
        [InlineData(2.4f)]
        public void ItIsInTheFrameOfThePlayView(float aspect)
        {
            (float elevation, float azimuth) = SkyDome.SunOver(SceneKind.Savanna, SAVANNA_DOME);

            foreach (PlayViewOpenings.Opening opening in Openings(aspect))
                foreach ((string pose, Vector3 lens, Vector3 target, float fov) in opening.Poses)
                    foreach ((float aside, float up) in new[] { (-1f, 0f), (1f, 0f), (0f, -1f), (0f, 1f) })
                    {
                        Vector3 way = Towards((elevation + up * MountainSunTests.DISC, azimuth + aside * MountainSunTests.DISC));
                        Vector4 at = Vector4.Transform(new Vector4(way, 0f), Matrix.CreateLookAt(lens, target, Vector3.Up)
                            * Matrix.CreatePerspectiveFieldOfView(fov, aspect, 0.1f, 2000f));
                        Assert.True(at.W > 0f && MathF.Abs(at.Y / at.W) < 0.9f && at.X / at.W is > -0.9f and < 0f,
                            FormattableString.Invariant($"{opening.Level}, {pose}: the sun's rim stands at ({at.X / at.W:F2}, {at.Y / at.W:F2}) of the frame"));
                    }
        }

        /// <summary>
        /// All ten savanna levels stand under that dome and no other level does, so the scene has one sun and nobody else's light
        /// hangs on it. Fails with a dome of 13 asked for.
        /// </summary>
        [Fact]
        public void EverySavannaLevelStandsUnderIt()
        {
            var levels = Shipped.LevelFiles().Select(path => (Name: Path.GetFileName(path), Level: Level.Load(path))).ToList();

            foreach ((string name, Level level) in levels)
                Assert.True((level.Scene == SceneKind.Savanna) == (level.SkyDome == SAVANNA_DOME),
                    $"{name} is in the scene '{level.Scene}' under dome {level.SkyDome}");

            Assert.Equal(10, levels.Count(l => l.Level.SkyDome == SAVANNA_DOME));
        }

        /// <summary>
        /// The rig, which every tier and the Potato path take their sun from, takes the scene's: the desert under the same dome
        /// has the dome's own. The dome is an instance with no device behind it, its palette empty. Fails with the savanna's line
        /// taken out of <c>StatedSun</c>.
        /// </summary>
        [Fact]
        public void TheRigTakesTheScenesSun()
        {
            var dome = (SkyDome)RuntimeHelpers.GetUninitializedObject(typeof(SkyDome));
            DomeNumber(dome) = SAVANNA_DOME;
            Ramp(dome) = new Vector3[256];

            var rig = new SkyLightRig();
            rig.SetSky(dome, SceneKind.Savanna);
            Assert.True(Vector3.Distance(Towards((17f, 194.5f)), rig.SunDirection) < 1e-4f, $"the sun stands towards {rig.SunDirection}");
            rig.SetSky(dome, SceneKind.Desert);
            Assert.True(Vector3.Distance(Towards((30f, 95f)), rig.SunDirection) < 1e-4f, $"the sun stands towards {rig.SunDirection}");
        }

        //The drift the sun's share is read over, and the step between its moments, seconds: the mountains' (MountainSunTests)
        private const float SHARE_SPAN = 72000f, SHARE_STEP = 24f;

        /// <summary>
        /// The shafts are dimmed by the clouds the player sees before the disc. From the lens a level opens on the sun is seen past
        /// the heaps at some three moments in five of the scattered sky's drift, where the deck they stand on lets it through far
        /// more often, and the two disagree at more than a quarter of them: asked of the deck, the shafts would blaze with a heap
        /// before the disc. Fails with the savanna's switch left false, and with the config on
        /// <see cref="WeatherPreset.Broken"/>.
        /// </summary>
        [Fact]
        public void TheShaftsTakeTheCloudsThePlayerSees()
        {
            Vector3 lens = SavannaLandingTests.GamePosition;
            Vector3 sun = Towards(SkyDome.SunOver(SceneKind.Savanna, SAVANNA_DOME));
            float[] noise = ProxyVolumes.GradientNoiseTexels(CloudVolumes.NOISE_PERIOD, CloudVolumes.NOISE_TEXELS_PER_UNIT, CloudVolumes.NOISE_SEED);
            var heaps = new CloudVolumes.Heap[CloudVolumes.CAPACITY];
            var order = new float[CloudVolumes.CAPACITY];

            int moments = 0, seen = 0, through = 0, apart = 0;
            for (float time = 0f; time < SHARE_SPAN; time += SHARE_STEP)
            {
                var clouds = new CloudField();
                clouds.SetWeatherImmediately(Savanna.Weather);
                clouds.Time = time;
                bool deck = clouds.SunlightThrough(lens, sun) > 0.5f;
                int count = CloudVolumes.Place(lens, clouds, heaps, order);
                bool past = CloudVolumes.SunPast(lens, sun, time, heaps, count, noise) > 0.5f;

                moments++;
                if (past) seen++;
                if (deck) through++;
                if (past != deck) apart++;
            }

            float share = seen / (float)moments, let = through / (float)moments, disagree = apart / (float)moments;
            _output.WriteLine(FormattableString.Invariant($"the lens sees the sun in {share:P0} of the moments, the deck lets it through in {let:P0}, they disagree in {disagree:P0}"));

            Assert.InRange(share, 0.52f, 0.7f);
            Assert.True(let > share + 0.1f, $"the deck lets the sun through in {let:P0} of the moments, the lens sees it in {share:P0}");
            Assert.True(disagree > 0.25f, $"the deck and the heaps disagree in {disagree:P0} of the moments alone");
            Assert.Contains("public override bool ShaftsPassTheHeaps => true;", Repository.Code(Repository.CoreSource("SavannaBackdrop.cs")));
        }

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_domeNumber")]
        private static extern ref int DomeNumber(SkyDome dome);

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_ramp")]
        private static extern ref Vector3[] Ramp(SkyDome dome);
    }
}
