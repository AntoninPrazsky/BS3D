using Microsoft.Xna.Framework;
using Prazsky.BS3D.Levels;
using Prazsky.Core;
using Prazsky.Core.Render;
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The desert's sun (#1434): a height and a bearing of the scene's own, straight ahead of a level's opening view behind the
    /// cluster, where the owner chose it, and one sun for all ten levels. Each seen to fail on a mutation, named at the test.
    /// </summary>
    public class DesertSunTests
    {
        private const byte DESERT_DOME = 6;

        //The sun's disc in the sky, degrees (CloudField.SunDiscAngularRadius)
        private const float DISC = 1.6f;

        private static Vector3 Towards((float Elevation, float Azimuth) sun) => SceneRenderer.DirectionFromElevationAzimuth(sun.Elevation, sun.Azimuth);

        /// <summary>
        /// The desert brings the dome its levels name and stands a sun of its own under it, bearing included. Fails with the
        /// height or the bearing moved, and with the desert's dome not brought.
        /// </summary>
        [Fact]
        public void TheDesertStatesItsSun()
        {
            Assert.Equal(DESERT_DOME, SkyDome.SceneDefault(SceneKind.Desert));
            Assert.Equal((17f, 180f), SkyDome.SunOver(SceneKind.Desert, DESERT_DOME));
            Assert.Equal((22f, -115f), SkyDome.SunOf(DESERT_DOME));
        }

        /// <summary>
        /// From the lens a level opens on, however far off its cluster stands it, the sun is in the frame straight behind the axis
        /// the cluster hangs on, and clear of both great pyramids' tips by more than two of its discs: on a tip, with light down
        /// both its edges, the pyramid read as made of light (the owner). Fails with the sun on Khafre's tip, and four degrees
        /// aside.
        /// </summary>
        [Theory]
        [InlineData(24f)]
        [InlineData(29.4f)]
        [InlineData(40f)]
        public void ItStandsBehindTheClusterAndOnNoPyramidsTipAsALevelOpens(float distance)
        {
            var lens = new Vector3(0f, DesertLandingTests.GamePosition.Y, distance);
            Vector3 sun = Towards(SkyDome.SunOver(SceneKind.Desert, DESERT_DOME));

            Vector3 seen = Vector3.TransformNormal(sun, Matrix.CreateLookAt(lens, DesertLandingTests.GameTarget, Vector3.Up));
            Assert.True(seen.Z < 0f && MathF.Abs(seen.Y / seen.Z) < 0.8f * MathF.Tan(DesertLandingTests.FieldOfView * 0.5f), "the sun is out of the frame");
            Assert.True(MathF.Abs(MathHelper.ToDegrees(seen.X / seen.Z)) < 0.5f * DISC, "the sun stands beside the cluster's axis");

            foreach ((Vector3 foot, _, float height) in TerrainMirror.DesertPyramids(new DesertSceneConfig()).Take(2))
            {
                Vector3 tip = Vector3.Normalize(foot + Vector3.Up * height - lens);
                float apart = MathHelper.ToDegrees(MathF.Acos(MathHelper.Clamp(Vector3.Dot(sun, tip), -1f, 1f)));
                Assert.True(apart > 4f * DISC, $"the sun stands {apart:0.0} degrees off a pyramid's tip");
            }
        }

        /// <summary>
        /// All ten desert levels stand under that dome and no other level does, so the chapter has one sun and nobody else's
        /// light hangs on it. Fails with a dome of 5 asked for.
        /// </summary>
        [Fact]
        public void EveryDesertLevelStandsUnderIt()
        {
            var levels = Shipped.LevelFiles().Select(path => (Name: Path.GetFileName(path), Level: Level.Load(path))).ToList();

            foreach ((string name, Level level) in levels)
                Assert.True((level.Scene == SceneKind.Desert) == (level.SkyDome == DESERT_DOME),
                    $"{name} is in the scene '{level.Scene}' under dome {level.SkyDome}");

            Assert.Equal(10, levels.Count(l => l.Level.SkyDome == DESERT_DOME));
        }

        /// <summary>
        /// The rig takes the scene's bearing with its height, and an instrument's pin of either over it (the Testbed's
        /// <c>sunheight=</c> and <c>sunbearing=</c>). The dome is an instance with no device behind it. Fails with the rig
        /// handing the dome no bearing's pin.
        /// </summary>
        [Fact]
        public void TheRigTakesItsBearingAndThePins()
        {
            var dome = (SkyDome)RuntimeHelpers.GetUninitializedObject(typeof(SkyDome));
            DomeNumber(dome) = DESERT_DOME;
            Ramp(dome) = new Vector3[256];

            var rig = new SkyLightRig();
            rig.SetSky(dome, SceneKind.Desert);
            Close(Towards((17f, 180f)), rig.SunDirection);
            rig.SetSky(dome, SceneKind.Mountain);
            Close(Towards((22f, -115f)), rig.SunDirection);

            rig.SunAzimuthPin = 90f;
            rig.SetSky(dome, SceneKind.Desert);
            Close(Towards((17f, 90f)), rig.SunDirection);
            rig.SunElevationPin = 30f;
            rig.SetSky(dome, SceneKind.Desert);
            Close(Towards((30f, 90f)), rig.SunDirection);
        }

        private static void Close(Vector3 expected, Vector3 actual) =>
            Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"the sun stands towards {actual}, not {expected}");

        private static float Elevation(Vector3 direction) => MathHelper.ToDegrees(MathF.Asin(direction.Y));

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_domeNumber")]
        private static extern ref int DomeNumber(SkyDome dome);

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_ramp")]
        private static extern ref Vector3[] Ramp(SkyDome dome);
    }
}
