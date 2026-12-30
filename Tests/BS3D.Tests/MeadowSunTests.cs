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
    /// The meadow's sun (#1340): lower than its dome's own, so its shadows lie across the lawn, over the meadow alone, and
    /// one sun for the light and the disc. Each seen to fail on a mutation, named at the test.
    /// </summary>
    public class MeadowSunTests
    {
        private const byte MEADOW_DOME = 1;
        private const int DOMES = 18;

        private static float Elevation(Vector3 direction) => MathHelper.ToDegrees(MathF.Asin(direction.Y));

        /// <summary>32 up on the dome's own bearing. Fails with the height at 48, and with the bearing turned.</summary>
        [Fact]
        public void TheMeadowsSunStands32DegreesUpOnItsDomesBearing()
        {
            Assert.Equal(MEADOW_DOME, SkyDome.SceneDefault(SceneKind.Meadow));
            Assert.Equal((32f, SkyDome.SunOf(MEADOW_DOME).Azimuth), SkyDome.SunOver(SceneKind.Meadow, MEADOW_DOME));
        }

        /// <summary>
        /// The dome keeps its own 48, and every other scene under it that sun, the tropical beach first, which brings the same
        /// dome; and the meadow under any other dome has that dome's. The meadow, the desert (<see cref="DesertSunTests"/>),
        /// the mountains (<see cref="MountainSunTests"/>) and the savanna (<see cref="SavannaSunTests"/>) are the four scenes that
        /// state a sun of their own, each under the dome it brings alone. Fails with <c>SunOver</c> asking the
        /// dome or the scene alone.
        /// </summary>
        [Fact]
        public void NoOtherSceneAndNoOtherDomeIsLitByIt()
        {
            Assert.Equal(48f, SkyDome.SunOf(MEADOW_DOME).Elevation);
            Assert.Equal(MEADOW_DOME, SkyDome.SceneDefault(SceneKind.Tropical));

            foreach (SceneKind scene in Enum.GetValues<SceneKind>())
                for (int dome = 1; dome <= DOMES; dome++)
                    if (scene is not (SceneKind.Meadow or SceneKind.Desert or SceneKind.Mountain or SceneKind.Savanna) || dome != SkyDome.SceneDefault(scene))
                        Assert.Equal(SkyDome.SunOf(dome), SkyDome.SunOver(scene, dome));
        }

        /// <summary>
        /// Every shipped level under the meadow's dome is the meadow's and every meadow level is under it: the chapter has one
        /// sun, and no other level's light hangs on that dome. Fails with a dome of 2 asked for.
        /// </summary>
        [Fact]
        public void TheMeadowsLevelsAndNoOthersStandUnderItsDome()
        {
            var levels = Shipped.LevelFiles().Select(path => (Name: Path.GetFileName(path), Level: Level.Load(path))).ToList();

            foreach ((string name, Level level) in levels)
                Assert.True((level.Scene == SceneKind.Meadow) == (level.SkyDome == MEADOW_DOME),
                    $"{name} is in the scene '{level.Scene}' under dome {level.SkyDome}");

            Assert.Equal(10, levels.Count(l => l.Level.SkyDome == MEADOW_DOME));
        }

        /// <summary>
        /// The rig, which the light, the sun's map, the clouds and the disc all take their sun from in every executable and on
        /// the Potato path, takes the scene's: 32 over the meadow, 48 over the beach under the same dome, and an instrument's
        /// pin over either. The dome is an instance with no device behind it, its palette empty. Fails with the rig handing
        /// <c>SetSky</c> any one scene, or no pin.
        /// </summary>
        [Fact]
        public void TheRigTakesTheScenesSun()
        {
            var dome = (SkyDome)RuntimeHelpers.GetUninitializedObject(typeof(SkyDome));
            DomeNumber(dome) = MEADOW_DOME;
            Ramp(dome) = new Vector3[256];

            Assert.Equal(32f, Elevation(dome.SunDirectionOver(SceneKind.Meadow)), 3);
            Assert.Equal(48f, Elevation(dome.SunDirectionOver(SceneKind.Tropical)), 3);
            Assert.Equal(20f, Elevation(dome.SunDirectionOver(SceneKind.Meadow, 20f)), 3);

            var rig = new SkyLightRig();
            rig.SetSky(dome, SceneKind.Meadow);
            Assert.Equal(32f, Elevation(rig.SunDirection), 3);
            rig.SetSky(dome, SceneKind.Tropical);
            Assert.Equal(48f, Elevation(rig.SunDirection), 3);
            rig.SunElevationPin = 20f;
            rig.SetSky(dome, SceneKind.Meadow);
            Assert.Equal(20f, Elevation(rig.SunDirection), 3);
        }

        /// <summary>
        /// Nothing that throws a shadow into the sun's map is clipped out of it: from every point of the ground the window
        /// holds, the ray to the meadow's sun stays in front of the map's near plane up to the top of the box, for a lens
        /// anywhere on the play orbit. The box alone, without <see cref="Backdrop.WholeThrow"/>, cuts the shadows of what
        /// stands on the hills towards the sun, well inside where the window fades. Fails with the meadow's
        /// <c>WholeThrow</c> off, and with the near plane laid a tenth of the box's height too far.
        /// </summary>
        [Fact]
        public void NoShadowInTheSunsMapIsCutByItsNearPlane()
        {
            var config = new MeadowSceneConfig();
            var meadow = (MeadowBackdrop)RuntimeHelpers.GetUninitializedObject(typeof(MeadowBackdrop));
            Vector3 sun = MeadowIntroShotsTests.MeadowSun();
            float nearest = 1f, boxAlone = 1f;

            for (int bearing = 0; bearing < 360; bearing += 15)
            {
                Vector2 round = Heading(bearing) * 30f;
                (Vector3 centre, float yMin, float yMax) = SceneRenderer.ShadowBox(new Vector3(round.X, -4f, round.Y), new Vector3(0f, 2f, 0f),
                    config.Shadows.Extent, config.LevelY, config.HillHeight * 0.5f, config.HillHeight);
                Matrix map = SunShadowMap.FitWindow(4096, centre, sun, config.Shadows.Extent, yMin, yMax, meadow.WholeThrow).ViewProjection;
                Matrix box = SunShadowMap.FitWindow(4096, centre, sun, config.Shadows.Extent, yMin, yMax).ViewProjection;

                for (float x = -400f; x <= 400f; x += 10f)
                    for (float z = -400f; z <= 400f; z += 10f)
                        for (float y = yMin; y < yMax; y += 10f)
                        {
                            Vector3 ground = new(centre.X + x, y, centre.Z + z), highest = ground + sun * ((yMax - y) / sun.Y);
                            Vector3 at = Vector3.Transform(ground, map);
                            if (MathF.Abs(at.X) > 1f || MathF.Abs(at.Y) > 1f) continue;

                            nearest = MathF.Min(nearest, Vector3.Transform(highest, map).Z);
                            boxAlone = MathF.Min(boxAlone, Vector3.Transform(highest, box).Z);
                        }
            }

            Assert.True(nearest >= -1e-3f, FormattableString.Invariant($"a caster stands {-nearest:0.000} of the map's depth in front of its near plane"));
            Assert.True(nearest < 0.05f, FormattableString.Invariant($"the nearest caster is {nearest:0.000} deep: the map starts farther out than anything stands"));
            Assert.True(boxAlone < -0.1f, FormattableString.Invariant($"the box alone holds them all ({boxAlone:0.000}): the check sees nothing"));
        }

        private static Vector2 Heading(float degrees) => new(MathF.Sin(MathHelper.ToRadians(degrees)), MathF.Cos(MathHelper.ToRadians(degrees)));

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_domeNumber")]
        private static extern ref int DomeNumber(SkyDome dome);

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_ramp")]
        private static extern ref Vector3[] Ramp(SkyDome dome);
    }
}
