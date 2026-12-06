using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// #1310: the scene's light on the result page's polished cup, held as colours. Whether the cup looks at home in its scene is
    /// the owner's eye; what a test can refuse is a dark-scene floor that is not at the floor's luminance, a lift that is grey where
    /// the scene has a hue, a near-black rig's stray tint scaled up, and a rim accent that is not the back light's hue made vivid.
    /// </summary>
    public class PresentedMetalLightTests
    {
        private const float FLOOR = 0.35f;

        private static float Chroma(Vector3 c) => MathF.Max(c.X, MathF.Max(c.Y, c.Z)) - MathF.Min(c.X, MathF.Min(c.Y, c.Z));

        [Theory]
        [InlineData(0.025f, 0.048f, 0.068f)]   //the aurora's stated sky
        [InlineData(0.2f, 0.13f, 0.09f)]       //the big top's
        [InlineData(0.001f, 0.001f, 0.002f)]   //the Moon's, near black
        [InlineData(0f, 0f, 0f)]
        public void A_lift_lands_on_the_floor_exactly(float r, float g, float b)
        {
            Vector3 lifted = SkyLightRig.LiftInHue(new Vector3(r, g, b), FLOOR, 1f);

            Assert.Equal(FLOOR, ColorSpace.Luminance(lifted), 4);
        }

        [Fact]
        public void A_scene_with_a_hue_is_lifted_in_that_hue()
        {
            //The aurora's sky: at full share every channel is scaled by the same factor, so the ratios hold
            var sky = new Vector3(0.025f, 0.048f, 0.068f);
            Vector3 lifted = SkyLightRig.LiftInHue(sky, FLOOR, 1f);

            Assert.Equal(sky.Y / sky.X, lifted.Y / lifted.X, 3);
            Assert.Equal(sky.Z / sky.X, lifted.Z / lifted.X, 3);

            //and the grey lift the cup had before #1310 is the zero share, its chroma no larger than the scene's own
            Vector3 grey = SkyLightRig.LiftInHue(sky, FLOOR, 0f);

            Assert.Equal(Chroma(sky), Chroma(grey), 4);
            Assert.True(Chroma(lifted) > 3f * Chroma(sky));
        }

        [Fact]
        public void A_near_black_rig_is_not_scaled_into_a_tint()
        {
            //The Moon's sky, 2:1 blue: scaled to the floor it would be a vivid blue; below the trusted luminance it is lifted grey
            Vector3 lifted = SkyLightRig.LiftInHue(new Vector3(0.001f, 0.001f, 0.002f), FLOOR, 1f);

            Assert.True(Chroma(lifted) < 0.02f, $"chroma {Chroma(lifted)}");
        }

        [Fact]
        public void A_colour_over_the_floor_is_left_alone()
        {
            var day = new Vector3(0.5f, 0.6f, 0.9f);

            Assert.Equal(day, SkyLightRig.LiftInHue(day, FLOOR, 1f));
        }

        private static float Hue(Vector3 c)
        {
            float max = MathF.Max(c.X, MathF.Max(c.Y, c.Z)), min = MathF.Min(c.X, MathF.Min(c.Y, c.Z)), d = max - min;
            float h = max == c.X ? (c.Y - c.Z) / d : max == c.Y ? 2f + (c.Z - c.X) / d : 4f + (c.X - c.Y) / d;
            return (h * 60f + 360f) % 360f;
        }

        private static float Saturation(Vector3 c) =>
            1f - MathF.Min(c.X, MathF.Min(c.Y, c.Z)) / MathF.Max(c.X, MathF.Max(c.Y, c.Z));

        [Fact]
        public void A_domes_back_light_gives_its_hue_twice_as_vivid()
        {
            //A dome's back light is white half-way to its zenith (here the violet one the staged desert page lit with)
            Vector3 back = Vector3.Lerp(Vector3.One, new Vector3(0.115f, 0.077f, 0.462f), SkyLightRig.SKY_TINT_STRENGTH);
            Vector3 accent = SkyLightRig.PresentedAccent(back);

            Assert.Equal(1f, MathF.Max(accent.X, MathF.Max(accent.Y, accent.Z)), 4);
            Assert.Equal(Hue(back), Hue(accent), 1);
            Assert.Equal(2f * Saturation(back), Saturation(accent), 3);
        }

        [Fact]
        public void A_vivid_back_light_is_capped_at_a_pure_hue()
        {
            //The aurora's green: twice its saturation would go below zero, so it stops at a pure hue
            Vector3 accent = SkyLightRig.PresentedAccent(new Vector3(0.29375f, 0.705f, 0.47f));

            Assert.Equal(0f, MathF.Min(accent.X, MathF.Min(accent.Y, accent.Z)), 4);
            Assert.Equal(1f, accent.Y, 4);
            Assert.True(accent.Z > accent.X, "the green keeps its lean towards blue");
        }

        [Fact]
        public void A_white_back_light_gives_a_white_rim_and_black_none()
        {
            Assert.Equal(Vector3.One, SkyLightRig.PresentedAccent(new Vector3(0.8f)));
            Assert.Equal(Vector3.Zero, SkyLightRig.PresentedAccent(Vector3.Zero));
        }
    }
}
