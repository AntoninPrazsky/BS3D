using Microsoft.Xna.Framework;
using Prazsky.BS3D.Levels;
using Prazsky.Core;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The meadow's pond is blue seen from behind the gun (#1405, the owner, asked whether it should be bluer there: "bluer"), and
    /// with the sky's own blue: <c>WaterReflection</c> in <c>Meadow/Surface.fxh</c> mirrors the dome as it is drawn over the skyline
    /// where the look is low, and not the light rig's horizon colour, which is brown under this dome. The shader's constants are
    /// read from its text; its three lines are worked out again here, and held to be there.
    /// </summary>
    public class MeadowPondColourTests
    {
        private const int MEADOW_DOME = 1;

        private static readonly string Water = Repository.WithoutComments(Repository.ShaderText("Meadow", "Surface.fxh"));

        private readonly ITestOutputHelper _output;

        public MeadowPondColourTests(ITestOutputHelper output) => _output = output;

        private static float Constant(string name) => (float)Repository.Constant(Water, name);

        //The shader's `low` on the pond's own water: how much of a low look a look of this sine is, under a deck of this bias
        private static float Low(float sine, float bias) =>
            (1f - ShaderMath.SmoothStep(Constant("POND_LOW_WHOLE"), Constant("POND_LOW_GONE"), sine))
            * (1f - ShaderMath.SmoothStep(Constant("POND_LID_FROM"), Constant("POND_LID_WHOLE"), bias));

        //The sky the rig's two colours make along a ray, linear, which the water mirrors everywhere else
        private static Vector3 RigSky(float up)
        {
            (Vector3 zenith, Vector3 horizon) = SkyDome.RigColoursOf(MEADOW_DOME);
            return Vector3.Lerp(ColorSpace.SrgbToLinear(horizon), ColorSpace.SrgbToLinear(zenith), MathHelper.Clamp(up * 2f + 0.45f, 0f, 1f));
        }

        private static Vector3 Mirrored(float sine, float bias) =>
            Vector3.Lerp(RigSky(sine), SkyDome.DrawnLinearOf(MEADOW_DOME, sine), Low(sine, bias));

        /// <summary>Every sight line from the play view to the pond, on every Meadow level, is a low look, whole.</summary>
        [Fact]
        public void TheGunSeesThePondAtALowLook()
        {
            float whole = Constant("POND_LOW_WHOLE"), least = 1f, most = 0f;
            List<Vector3> water = MeadowPondViewTests.Water();
            List<string> levels = LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName)).Levels
                .Select(entry => Path.Combine(Shipped.LevelsDirectory, entry.File))
                .Where(file => Level.Load(file).Scene == SceneKind.Meadow).ToList();
            Assert.True(levels.Count >= 10, $"only {levels.Count} Meadow levels");

            foreach (string file in levels)
                foreach ((string pose, Vector3 lens, Vector3 _, float _) in PlayViewOpenings.Open(file, 16f / 9f).Poses)
                    foreach (Vector3 point in water)
                    {
                        float sine = (lens.Y - point.Y) / Vector3.Distance(lens, point);
                        least = MathF.Min(least, sine);
                        most = MathF.Max(most, sine);
                        Assert.True(sine <= whole, FormattableString.Invariant($"{Path.GetFileName(file)}, {pose}: a sine of {sine:0.000}"));
                    }
            _output.WriteLine(FormattableString.Invariant($"sines {least:0.000} to {most:0.000}"));
        }

        /// <summary>
        /// At those looks (sines of 0.016 to 0.057, one to three degrees) the mirrored sky is blue under every weather with holes in
        /// it, where the rig's two colours make a grey one, some of the clouds stay in it, and under a closed deck and from the bank
        /// up it is what it was. Seen to fail with the rig's sky left in.
        /// </summary>
        [Fact]
        public void ALowLookMirrorsTheDrawnSky()
        {
            foreach (float sine in new[] { 0.016f, 0.03f, 0.057f })
            {
                Vector3 rig = RigSky(sine);
                Assert.True(rig.Z < 1.6f * rig.X, FormattableString.Invariant($"the rig's sky at {sine:0.00} is blue already: {rig}"));

                foreach (WeatherPreset open in new[] { WeatherPreset.Clear, WeatherPreset.Scattered, WeatherPreset.Mixed, WeatherPreset.Broken })
                {
                    Vector3 sky = Mirrored(sine, WeatherLooks.Of(open).CoverageBias);
                    Assert.True(sky.Z > 4f * sky.X && sky.Z > 1.3f * sky.Y, FormattableString.Invariant($"{open} at {sine:0.00}: {sky}"));
                }

                foreach (WeatherPreset lid in new[] { WeatherPreset.Overcast, WeatherPreset.Storm })
                    Assert.Equal(rig, Mirrored(sine, WeatherLooks.Of(lid).CoverageBias));
            }

            float bias = WeatherLooks.Of(WeatherPreset.Scattered).CoverageBias;
            Assert.Equal(RigSky(0.25f), Mirrored(0.25f, bias));
            Assert.InRange(Constant("POND_LOW_CLOUD_OUT"), 0.2f, 0.6f);

            Assert.Contains("sky = lerp(sky, FarSkyAt(reflected.y), low);", Water);
            Assert.Contains("float low = still * (1.0 - smoothstep(POND_LOW_WHOLE, POND_LOW_GONE, toCamera.y))", Water);
            Assert.Contains("* (1.0 - POND_LOW_CLOUD_OUT * low));", Water);
        }
    }
}
