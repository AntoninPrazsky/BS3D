using Microsoft.Xna.Framework;
using Prazsky.Core;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The forest's twilight grade (#1121). The far spires went azure against the sky because the haze carried them to the
    /// light rig's HorizonColor, the average of the bottom fifth of the dome's capture, then a teal (a warm grey since #1285) and
    /// either way a colour that no part of the drawn sky has; and the broadleaf crowns read lighter than anything else in the wood. What can be
    /// held without a frame: the haze's last stage is the sky drawn behind the point, the overcast lid closed over the dome as
    /// the sky shader closes it (Forest.fx), the murk before it is worked out of that drawn sky at the horizon and never of the
    /// rig's horizon, and the broadleaves are authored the same step lighter than the conifers near and on the far hills. How it
    /// looks is the owner's eye.
    /// </summary>
    public class ForestGradeTests
    {
        //The forest's dome as SkyDome draws it at direction.y 0, its zenith, and the rig's horizon for that dome, in linear
        //radiance: the pale blue-grey the ridges stand against (#1165) and the light's own colour, drawn nowhere above the skyline
        private static readonly int Dome = SkyDome.SceneDefault(SceneKind.Forest);
        private static readonly Vector3 DrawnHorizon = SkyDome.DrawnLinearOf(Dome, 0f);
        private static readonly Vector3 Zenith = ColorSpace.SrgbToLinear(SkyDome.RigColoursOf(Dome).Zenith);
        private static readonly Vector3 RigHorizon = ColorSpace.SrgbToLinear(SkyDome.RigColoursOf(Dome).Horizon);

        //A FarSky table whose every slot is another colour, the slot level with the horizon holding the one given, so a murk
        //read off any other slot comes out another colour
        private static SceneFrame Frame(Vector3 drawnHorizon, Vector3 rigHorizon)
        {
            var farSky = new Vector3[SkyLightRig.FAR_SKY_STEPS];
            for (int i = 0; i < farSky.Length; i++) farSky[i] = new Vector3(0.05f * (i + 1), 0.30f - 0.03f * i, 0.10f + 0.04f * i);
            farSky[HorizonSlot()] = drawnHorizon;
            return new SceneFrame(null, Vector3.UnitY, Zenith, rigHorizon, Vector3.One, 0f, null, farSky);
        }

        //The slot whose direction is level with the horizon, found off the table's own spacing and not off the constant the
        //code reads
        private static int HorizonSlot()
        {
            for (int i = 0; i < SkyLightRig.FAR_SKY_STEPS; i++)
                if (MathF.Abs(SkyLightRig.FarSkyDirectionY(i)) < 1e-4f) return i;

            throw new InvalidDataException("No FarSky slot is level with the horizon.");
        }

        [Fact]
        public void TheMurkIsMadeOfTheSkyDrawnAndNotOfTheRigsHorizon()
        {
            var config = new ForestSceneConfig();

            //The rig's horizon is no part of it: whatever it says, the murk is the same
            Vector3 murk = ForestBackdrop.Murk(Frame(DrawnHorizon, RigHorizon), config);
            Assert.Equal(murk, ForestBackdrop.Murk(Frame(DrawnHorizon, new Vector3(0.9f, 0.1f, 0.1f)), config));

            //And the drawn sky is: a different sky is a different murk
            Assert.NotEqual(murk, ForestBackdrop.Murk(Frame(new Vector3(0.40f, 0.30f, 0.20f), RigHorizon), config));
        }

        [Fact]
        public void TheMurkIsMadeOfTheSkyDrawnLevelWithTheHorizon()
        {
            //Every slot of the table another colour: the murk is the one made of the slot at direction.y 0, and the shared
            //constant the forest and the volcano read that slot by is that slot
            var config = new ForestSceneConfig();
            Assert.Equal(ForestBackdrop.Murk(DrawnHorizon, config), ForestBackdrop.Murk(Frame(DrawnHorizon, RigHorizon), config));
            Assert.Equal(SkyLightRig.FAR_SKY_HORIZON, HorizonSlot());
        }

        [Fact]
        public void TheMurkIsADarkerCoolerShadeOfTheSky()
        {
            Vector3 murk = ForestBackdrop.Murk(Frame(DrawnHorizon, RigHorizon), new ForestSceneConfig());

            //Darker than the sky it is made of, so a ridge reads as a ridge until the sky takes it
            Assert.True(ColorSpace.Luminance(murk) < 0.5f * ColorSpace.Luminance(DrawnHorizon),
                $"the murk {murk} is not much darker than the sky {DrawnHorizon}");

            //A slate blue, blue over green over red, and cooler than the sky at the horizon: the air on a short path to a hill
            //scatters blue, and the far ridges of every reference are slate (a neutral shade would leave it warmer than the sky)
            Assert.True(murk.Z > murk.Y && murk.Y > murk.X, $"the murk {murk} is not a slate blue");
            Assert.True(murk.Z / murk.X > DrawnHorizon.Z / DrawnHorizon.X, $"the murk {murk} is not cooler than the sky {DrawnHorizon}");
        }

        [Fact]
        public void ABroadleafIsTheSameStepLighterThanAConiferNearAndFar()
        {
            var config = new ForestSceneConfig();
            float near = ColorSpace.Luminance(config.Trees.FoliageColor.ToVector3()) / ColorSpace.Luminance(config.Trees.ConiferColor.ToVector3());
            float far = ColorSpace.Luminance(config.FarStand.BroadleafColor.ToVector3()) / ColorSpace.Luminance(config.FarStand.SpruceColor.ToVector3());

            Assert.InRange(near, ForestTreeConfig.BROADLEAF_LIGHTER - 0.03f, ForestTreeConfig.BROADLEAF_LIGHTER + 0.03f);
            Assert.InRange(far, ForestTreeConfig.BROADLEAF_LIGHTER - 0.03f, ForestTreeConfig.BROADLEAF_LIGHTER + 0.03f);
        }

        [Fact]
        public void TheInsideOfASpruceIsItsTrunkInTheDarkNotNeedles()
        {
            //#1222: between the boughs the owner saw a trunk in the needles' colour. Seen to fire with the needles' colour at 0.55,
            //what it was, put back
            ForestTreeConfig trees = new ForestSceneConfig().Trees;
            Vector3 bark = trees.TrunkColor.ToVector3(), inside = trees.ConiferInteriorColor.ToVector3(), far = trees.ConiferInteriorFarColor.ToVector3();
            Vector3 needles = trees.ConiferColor.ToVector3();

            Assert.InRange(inside.Y / inside.X, 0.9f * bark.Y / bark.X, 1.1f * bark.Y / bark.X);
            Assert.True(far.Y / far.X < 0.7f * needles.Y / needles.X, $"the far crown's inside {far} is as green as the needles {needles}");
            Assert.True(ColorSpace.Luminance(inside) < 0.5f * ColorSpace.Luminance(bark), $"the inside {inside} is no darker than a trunk in the light {bark}");
            Assert.True(ColorSpace.Luminance(far) < 0.5f * ColorSpace.Luminance(needles), $"the far crown's inside {far} is no darker than its needles {needles}");
        }

        [Fact]
        public void ABroadleafIsOliveNotLeafGreen()
        {
            //Every dusk reference draws a beech's or a birch's crown yellower than a spruce's, and a pure leaf green (red a
            //third of the green) read as lit by a sun the rest of the wood did not have
            var config = new ForestSceneConfig();
            foreach (Vector3 leaf in new[] { config.Trees.FoliageColor.ToVector3(), config.FarStand.BroadleafColor.ToVector3() })
                Assert.True(leaf.X > 0.45f * leaf.Y, $"the broadleaf colour {leaf} is a leaf green, not an olive");
        }

        [Fact]
        public void TheHazeEndsAtTheSkyDrawnBehindThePoint()
        {
            string code = Code(Source);
            string haze = Repository.Body(code, "float3 ForestHaze(");
            string behind = Repository.Body(code, "float3 ForestSkyBehind(");

            //Its last stage is the sky as drawn behind the point, and its murk the one worked out of the drawn sky
            //(ForestBackdrop.Murk). The rig's colours are no part of it: its horizon is the stand-in for a host that hands no
            //drawn dome over, and hazing to it is what turned the far spires azure (#1121)
            Assert.Contains("ForestSkyBehind(", haze);
            Assert.Contains("ForestMurk", haze);
            Assert.DoesNotMatch(@"HorizonColor|ZenithColor", haze);
            Assert.Matches(@"FarSkyAt\([^;]*:\s*HorizonColor", behind);
        }

        [Fact]
        public void TheSkyBehindAFarTreeHasTheDeckClosedOverIt()
        {
            //FarSky is the dome without the cloud deck, and over the ridges the play camera sees the overcast lid is most of
            //the sky drawn: hazed to FarSky alone, the farthest spires stood lighter than the sky round them. The sky behind
            //a point closes the deck over the dome as Sky.fx does, from nothing at the skyline to full cover at the same
            //height, and in the deck's own shadowed colour
            string behind = Repository.Body(Code(Source), "float3 ForestSkyBehind(");
            Assert.Matches(@"CloudShadowColor[^;]*smoothstep\(\s*0\.0\s*,\s*CloudHorizonFade\s*,\s*directionY\s*\)", behind);

            //The same closing as the sky shader's, over the same height, stated from the one constant
            Assert.Matches(@"coverage\s*=[^;]*smoothstep\(\s*0\.0\s*,\s*CloudHorizonFade\s*,\s*direction\.y\s*\)", Code(SkySource));
            Assert.Contains("Parameters[\"CloudHorizonFade\"].SetValue(CloudField.HORIZON_FADE)", Code(BackdropSource));
        }

        private static readonly string Source = Repository.Find("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Forest.fx");
        private static readonly string SkySource = Repository.Find("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Sky.fx");
        private static readonly string BackdropSource = Repository.Find("BS3DLibs", "Prazsky.Core", "Render", "Scenes", "ForestBackdrop.cs");

        //The text of a source without its line comments, so a word in a note is not taken for code
        private static string Code(string path) => Repository.Code(path);
    }
}
