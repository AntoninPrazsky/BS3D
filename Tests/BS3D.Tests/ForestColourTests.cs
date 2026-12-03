using Microsoft.Xna.Framework;
using Prazsky.Core;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The forest's colours against a real wood's (#1285). The scene was lit by a teal: the light rig's horizon, the average of
    /// the dome's bottom fifth, tints the sun and the light off the ground, and under the forest's dome it was a teal left over
    /// from an older palette. It turned a white wind turbine azure, the stone olive and the leaves a bright green, where the
    /// references of a real wood under an overcast evening sky draw grey stone, a white tower and near-neutral needles. What
    /// can be held without a frame is the light's colour and the authored ones; how it looks is the owner's eye.
    /// </summary>
    public class ForestColourTests
    {
        private static readonly int Dome = SkyDome.SceneDefault(SceneKind.Forest);

        [Fact]
        public void TheSunAndTheGroundsLightAreAWarmGrey()
        {
            //Seen to fire with the teal back: (66, 145, 152), saturation 0.57
            Vector3 horizon = SkyDome.RigColoursOf(Dome).Horizon;
            float max = MathF.Max(horizon.X, MathF.Max(horizon.Y, horizon.Z)), min = MathF.Min(horizon.X, MathF.Min(horizon.Y, horizon.Z));
            Assert.True((max - min) / max < 0.15f, $"the forest's sun is tinted by {horizon * 255f}, a colour and not a grey");
            Assert.True(horizon.X >= horizon.Y && horizon.Y >= horizon.Z, $"the forest's sun is tinted by {horizon * 255f}, which is not warm");
        }

        [Fact]
        public void TheLightIsAsStrongAsItWas()
        {
            //The teal's linear luminance (0.236) and the older zenith's (0.044): the wood, the island and the balls are lit as
            //bright as before, in another colour
            (Vector3 zenith, Vector3 horizon) = SkyDome.RigColoursOf(Dome);
            Assert.InRange(ColorSpace.Luminance(ColorSpace.SrgbToLinear(horizon)), 0.225f, 0.250f);
            Assert.InRange(ColorSpace.Luminance(ColorSpace.SrgbToLinear(zenith)), 0.040f, 0.045f);
        }

        [Fact]
        public void ASpruceIsNearNeutralNotLeafGreen()
        {
            //The references' spruces are shown at a chroma of 0.015 (OKLab), a third of a broadleaf's. The old needles were
            //(0.028, 0.075, 0.026), 2.7 times as green as red. Seen to fire with them
            var config = new ForestSceneConfig();
            foreach (Vector3 needles in new[] { config.Trees.ConiferColor.ToVector3(), config.FarStand.SpruceColor.ToVector3() })
                Assert.True(needles.Y < 2f * needles.X && needles.Y < 2f * needles.Z, $"the spruces' {needles} is a saturated green");
        }

        [Fact]
        public void TheIslandsStoneIsGrey()
        {
            //It was authored mossy, green over red and blue, and under the lamps most of the play view was olive. The moss is
            //the drum's height band, not the top's. Seen to fire with the old stone (0.45, 0.49, 0.40)
            foreach (Vector3 stone in ArenaIsland.StoneOf(SceneKind.Forest))
            {
                float max = MathF.Max(stone.X, MathF.Max(stone.Y, stone.Z)), min = MathF.Min(stone.X, MathF.Min(stone.Y, stone.Z));
                Assert.True((max - min) / max < 0.06f, $"the forest island's {stone} is a colour and not a grey");
            }
        }
    }
}
