using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D.Levels;
using Prazsky.Core;
using Prazsky.Core.Render;
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The mountains' sun (#1442): a height and a bearing of the scene's own, behind the cluster a level opens on and clear of the
    /// ridge under it, one sun for all ten levels, and its shafts dimmed by the clouds the player sees and by no snow. Each seen to
    /// fail on a mutation, named at the test.
    /// </summary>
    public class MountainSunTests
    {
        private const byte MOUNTAIN_DOME = 8;

        //The sun's disc in the sky, its radius in degrees (CloudField.SunDiscAngularRadius)
        internal const float DISC = 1.6f;

        private static readonly MountainSceneConfig Mountain = new();

        private readonly ITestOutputHelper _output;

        public MountainSunTests(ITestOutputHelper output) => _output = output;

        private static Vector3 Towards((float Elevation, float Azimuth) sun) => SceneRenderer.DirectionFromElevationAzimuth(sun.Elevation, sun.Azimuth);

        /// <summary>
        /// The mountains bring the dome their levels name and stand a sun of their own under it, bearing included; the dome keeps
        /// its own. Fails with the height or the bearing moved, and with the dome not brought.
        /// </summary>
        [Fact]
        public void TheMountainsStateTheirSun()
        {
            Assert.Equal(MOUNTAIN_DOME, SkyDome.SceneDefault(SceneKind.Mountain));
            Assert.Equal((17f, 180f), SkyDome.SunOver(SceneKind.Mountain, MOUNTAIN_DOME));
            Assert.Equal((14f, 155f), SkyDome.SunOf(MOUNTAIN_DOME));
        }

        /// <summary>
        /// From the lens a level opens on, however far off its cluster stands it, the sun is in the frame straight behind the axis
        /// the cluster hangs on, its whole disc over the range: on the crest it lit both sides of a peak or was hidden by it, and
        /// the shafts were the cluster's no more. The range is the CPU mirror's, at every bearing the disc spans. Fails with the
        /// sun at 13.5 degrees, and four degrees aside.
        /// </summary>
        [Theory]
        [InlineData(24f)]
        [InlineData(29.4f)]
        [InlineData(40f)]
        public void ItStandsBehindTheClusterAndOverTheRangeAsALevelOpens(float distance)
        {
            var lens = new Vector3(0f, DesertLandingTests.GamePosition.Y, distance);
            (float elevation, float azimuth) = SkyDome.SunOver(SceneKind.Mountain, MOUNTAIN_DOME);

            Vector3 seen = Vector3.TransformNormal(Towards((elevation, azimuth)), Matrix.CreateLookAt(lens, DesertLandingTests.GameTarget, Vector3.Up));
            Assert.True(seen.Z < 0f && MathF.Abs(seen.Y / seen.Z) < 0.8f * MathF.Tan(DesertLandingTests.FieldOfView * 0.5f), "the sun is out of the frame");
            Assert.True(MathF.Abs(MathHelper.ToDegrees(seen.X / seen.Z)) < 0.5f * DISC, "the sun stands beside the cluster's axis");

            float skyline = float.MinValue;
            for (float aside = -DISC; aside <= DISC; aside += 0.2f)
                skyline = MathF.Max(skyline, Skyline(lens, azimuth + aside));

            _output.WriteLine(FormattableString.Invariant($"{distance} out: the range {skyline:F1} up under a sun at {elevation:F1}"));
            Assert.True(elevation - DISC > skyline, $"the range stands {skyline:0.0} degrees up, into the disc");
        }

        //The highest the range stands along a bearing from a lens, degrees
        private static float Skyline(Vector3 lens, float azimuth)
        {
            Vector3 level = Towards((0f, azimuth));
            float highest = float.MinValue;
            for (float d = 60f; d < 1400f; d += 2f)
                highest = MathF.Max(highest, (TerrainMirror.Mountain(lens.X + level.X * d, lens.Z + level.Z * d, Mountain) - lens.Y) / d);

            return MathHelper.ToDegrees(MathF.Atan(highest));
        }

        /// <summary>
        /// All ten mountain levels stand under that dome and no other level does, so the chapter has one sun and nobody else's
        /// light hangs on it. Fails with a dome of 7 asked for.
        /// </summary>
        [Fact]
        public void EveryMountainLevelStandsUnderIt()
        {
            var levels = Shipped.LevelFiles().Select(path => (Name: Path.GetFileName(path), Level: Level.Load(path))).ToList();

            foreach ((string name, Level level) in levels)
                Assert.True((level.Scene == SceneKind.Mountain) == (level.SkyDome == MOUNTAIN_DOME),
                    $"{name} is in the scene '{level.Scene}' under dome {level.SkyDome}");

            Assert.Equal(10, levels.Count(l => l.Level.SkyDome == MOUNTAIN_DOME));
        }

        /// <summary>
        /// The rig, which every tier and the Potato path take their sun from, takes the scene's: the desert under the same dome
        /// has the dome's own. The dome is an instance with no device behind it, its palette empty. Fails with the mountains' line
        /// taken out of <c>StatedSun</c>.
        /// </summary>
        [Fact]
        public void TheRigTakesTheScenesSun()
        {
            var dome = (SkyDome)RuntimeHelpers.GetUninitializedObject(typeof(SkyDome));
            DomeNumber(dome) = MOUNTAIN_DOME;
            Ramp(dome) = new Vector3[256];

            var rig = new SkyLightRig();
            rig.SetSky(dome, SceneKind.Mountain);
            Assert.True(Vector3.Distance(Towards((17f, 180f)), rig.SunDirection) < 1e-4f, $"the sun stands towards {rig.SunDirection}");
            rig.SetSky(dome, SceneKind.Desert);
            Assert.True(Vector3.Distance(Towards((14f, 155f)), rig.SunDirection) < 1e-4f, $"the sun stands towards {rig.SunDirection}");
        }

        //The drift the sun's share is read over, and the step between its moments, seconds. A short stretch says little about
        //this sky: two hours of Mixed read anywhere from about 40 % to 60 %, one stretch of this length within a few points of
        //another
        private const float SHARE_SPAN = 72000f, SHARE_STEP = 24f;

        //The sun's place past the heaps from the lens a level opens on, over SHARE_SPAN of a sky's drift: the share of the
        //moments its disc is more than half seen
        private static float SeenShare(WeatherPreset weather, out float through, out float disagree)
        {
            var lens = new Vector3(0f, DesertLandingTests.GamePosition.Y, DesertLandingTests.GamePosition.Z);
            Vector3 sun = Towards(SkyDome.SunOver(SceneKind.Mountain, MOUNTAIN_DOME));
            float[] noise = ProxyVolumes.GradientNoiseTexels(CloudVolumes.NOISE_PERIOD, CloudVolumes.NOISE_TEXELS_PER_UNIT, CloudVolumes.NOISE_SEED);
            var heaps = new CloudVolumes.Heap[CloudVolumes.CAPACITY];
            var order = new float[CloudVolumes.CAPACITY];

            int moments = 0, seen = 0, deckThrough = 0, apart = 0;
            for (float time = 0f; time < SHARE_SPAN; time += SHARE_STEP)
            {
                var clouds = new CloudField();
                clouds.SetWeatherImmediately(weather);
                clouds.Time = time;
                float deck = clouds.SunlightThrough(lens, sun);

                //Below High no heaps are drawn, and the answer is the deck's
                Assert.Equal(deck, clouds.SunSeenFrom(lens, sun));

                int count = CloudVolumes.Place(lens, clouds, heaps, order);
                float past = CloudVolumes.SunPast(lens, sun, time, heaps, count, noise);
                clouds.SetSunHeaps(CloudVolumes.Strength(clouds), past);
                Assert.Equal(past, clouds.SunSeenFrom(lens, sun), 5);

                moments++;
                if (past > 0.5f) seen++;
                if (deck > 0.5f) deckThrough++;
                if (past > 0.5f != deck > 0.5f) apart++;
            }

            through = deckThrough / (float)moments;
            disagree = apart / (float)moments;
            return seen / (float)moments;
        }

        /// <summary>
        /// The owner's ruling that the sun and its shafts be seen more often (#1442): the mountains stand under
        /// <see cref="WeatherPreset.Mixed"/>, and from the lens a level opens on the sun is seen past the heaps about half of
        /// the moments of the drift, well over what <see cref="WeatherPreset.Broken"/> leaves. Fails with the config back on
        /// Broken, where the share is about a third.
        /// </summary>
        [Fact]
        public void TheSunIsOutAboutHalfTheTime()
        {
            float mixed = SeenShare(Mountain.Weather, out _, out _);
            float broken = SeenShare(WeatherPreset.Broken, out _, out _);
            _output.WriteLine(FormattableString.Invariant($"the sun seen in {mixed:P0} of the moments, {broken:P0} under Broken"));

            Assert.InRange(mixed, 0.44f, 0.58f);
            Assert.True(mixed > broken + 0.08f, $"{mixed:P0} of the moments, {broken:P0} under Broken");
            Assert.Equal(WeatherPreset.Mixed, Mountain.Weather);
        }

        /// <summary>
        /// The shafts are dimmed by the clouds the player sees before the disc. On High and Ultra those are the heaps, and they and
        /// the deck they stand on disagree at more than a quarter of the moments, the deck letting the sun through more often than
        /// the lens sees it past the heaps: asked of the deck, the shafts would blaze with a heap before the disc. The meadow and
        /// the desert ask the deck as they always have. Fails with <c>SunSeenFrom</c> answering the deck's figure under heaps, and
        /// with the mountains' switch left false.
        /// </summary>
        [Fact]
        public void TheShaftsTakeTheCloudsThePlayerSees()
        {
            float seen = SeenShare(Mountain.Weather, out float through, out float disagree);

            _output.WriteLine(FormattableString.Invariant($"the lens sees the sun in {seen:P0} of the moments, the deck lets it through in {through:P0}, they disagree in {disagree:P0}"));
            Assert.True(through > seen + 0.1f, $"the deck lets the sun through in {through:P0} of the moments, the lens sees it in {seen:P0}");
            Assert.True(disagree > 0.25f, $"the deck and the heaps disagree in {disagree:P0} of the moments alone");

            Assert.Contains("public override bool ShaftsPassTheHeaps => true;", Repository.Code(Repository.CoreSource("MountainBackdrop.cs")));
            Assert.DoesNotContain("ShaftsPassTheHeaps", Repository.Code(Repository.CoreSource("MeadowBackdrop.cs")));
            Assert.DoesNotContain("ShaftsPassTheHeaps", Repository.Code(Repository.CoreSource("DesertBackdrop.cs")));
            Assert.Contains("backdrop.ShaftsPassTheHeaps ? clouds.SunSeenFrom(", Repository.Code(Repository.CoreSource("SceneRenderer.cs")));
        }

        /// <summary>
        /// The falling snow writes no alpha, which is the shafts' mask: a flake over the sky is not something that hides the sun.
        /// The other two snowfalls keep the blend they had. Fails with the blend left out of the mountains' draw.
        /// </summary>
        [Fact]
        public void TheSnowHidesNoSun()
        {
            Assert.Contains("Services.Snowfall.Draw(frame, _mountainSnowLook, _mountainConfig.Snow, SunShafts.ColourOnlyBlend);",
                Repository.Code(Repository.CoreSource("MountainBackdrop.cs")));
            Assert.Contains("_graphicsDevice.BlendState = blend ?? BlendState.AlphaBlend;", Repository.Code(Repository.CoreSource("Snowfall.cs")));
            Assert.Equal(ColorWriteChannels.None, SunShafts.ColourOnlyBlend.ColorWriteChannels & ColorWriteChannels.Alpha);
        }

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_domeNumber")]
        private static extern ref int DomeNumber(SkyDome dome);

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_ramp")]
        private static extern ref Vector3[] Ramp(SkyDome dome);
    }
}
