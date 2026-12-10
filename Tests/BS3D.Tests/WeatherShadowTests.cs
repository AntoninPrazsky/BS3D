using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The cloud shadows of the scattered sky are patches with an edge (#1340, <see cref="WeatherLook.ShadowStart"/>), over the
    /// land the weather layer covers: six thousand units a side every fifty, at eight moments of the drift.
    /// </summary>
    public class WeatherShadowTests
    {
        //The scattered sky as it was before its shadow began late: from the first wisp, slowly, to 0.38
        private const float WISP_START = 0f, WISP_GAIN = 1.3f, WISP_FLOOR = 0.38f;

        private static readonly List<float> Covers = Sample();

        private static List<float> Sample()
        {
            var covers = new List<float>();
            var clouds = new CloudField();
            clouds.SetWeatherImmediately(WeatherPreset.Scattered);

            for (int moment = 0; moment < 8; moment++)
            {
                clouds.Time = moment * 400f;
                for (float x = -3000f; x < 3000f; x += 50f)
                    for (float z = -3000f; z < 3000f; z += 50f)
                        covers.Add(clouds.Cover(new Vector2(x, z)));
            }

            return covers;
        }

        private static (double mean, double full, double whole) Shares(float start, float gain, float floor)
        {
            double sum = 0.0;
            int full = 0, whole = 0;

            foreach (float cover in Covers)
            {
                float shadow = MathHelper.Clamp((cover - start) * gain, 0f, 1f);
                sum += MathHelper.Lerp(1f, floor, shadow);
                if (shadow <= 0f) full++;
                if (shadow >= 1f) whole++;
            }

            return (sum / Covers.Count, (double)full / Covers.Count, (double)whole / Covers.Count);
        }

        /// <summary>
        /// Three quarters of the land in full sun and about a tenth in whole shadow, and the sun on the land overall within a
        /// twentieth of what a shadow begun at the first wisp gives it: the same light, gathered into patches the eye can find.
        /// The shadow begun at the first wisp is the failing branch, read every run: under half the land in full sun.
        /// </summary>
        [Fact]
        public void ScatteredShadowsArePatchesWithAnEdge()
        {
            WeatherLook scattered = WeatherLooks.Of(WeatherPreset.Scattered);
            (double mean, double full, double whole) = Shares(scattered.ShadowStart, scattered.ShadowGain, scattered.ShadowFloor);
            (double wispMean, double wispFull, _) = Shares(WISP_START, WISP_GAIN, WISP_FLOOR);

            Assert.True(full >= 0.70, FormattableString.Invariant($"{full:P0} of the land is in full sun"));
            Assert.InRange(whole, 0.07, 0.15);
            Assert.True(Math.Abs(mean - wispMean) <= 0.05, FormattableString.Invariant($"the land has {mean:0.000} of the sun, against {wispMean:0.000}"));
            Assert.True(wispFull < 0.5, FormattableString.Invariant($"a shadow begun at the first wisp leaves {wispFull:P0} of the land in full sun: the check above sees nothing"));
        }

        /// <summary>
        /// The field's sunlight written in C# (<see cref="CloudField.SunlightAt"/>, which no frame reads) starts the shadow
        /// where the pixels do: a sun straight up reads the cover over the point itself, and the answer is the preset's
        /// numbers applied to it, the formula <c>Clouds.fxh</c> states.
        /// </summary>
        [Fact]
        public void TheCpuSunlightStartsTheShadowAsThePixelsDo()
        {
            var clouds = new CloudField();
            clouds.SetWeatherImmediately(WeatherPreset.Scattered);
            clouds.Time = 300f;
            WeatherLook scattered = WeatherLooks.Of(WeatherPreset.Scattered);

            int shaded = 0;
            for (float x = -1500f; x < 1500f; x += 73f)
            {
                var at = new Vector3(x, 0f, x * 0.37f);
                float expected = MathHelper.Lerp(1f, scattered.ShadowFloor,
                    MathHelper.Clamp((clouds.Cover(new Vector2(at.X, at.Z)) - scattered.ShadowStart) * scattered.ShadowGain, 0f, 1f));
                float sunlight = clouds.SunlightAt(at, Vector3.UnitY);
                Assert.Equal(expected, sunlight, 5);
                if (sunlight < 1f) shaded++;
            }

            Assert.True(shaded > 3, $"only {shaded} points lay in shadow: the comparison shows little");

            string clouds_fxh = System.IO.File.ReadAllText(System.IO.Path.Combine(Repository.Root,
                "BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Clouds.fxh"));
            Assert.Contains("lerp(1.0, CloudShadowFloor, saturate((cover - CloudShadowStart) * CloudShadowGain))", clouds_fxh);
        }

        /// <summary>
        /// Only the scattered sky (and the clear one, which is its numbers with no cloud) starts its shadow late: every other
        /// weather's shadows are what they were.
        /// </summary>
        [Fact]
        public void OnlyTheScatteredSkyStartsItsShadowLate()
        {
            foreach (WeatherPreset preset in Enum.GetValues<WeatherPreset>())
            {
                float start = WeatherLooks.Of(preset).ShadowStart;
                if (preset is WeatherPreset.Scattered or WeatherPreset.Clear) Assert.True(start > 0f, $"{preset} starts its shadow at {start}");
                else Assert.Equal(0f, start);
            }
        }
    }
}
