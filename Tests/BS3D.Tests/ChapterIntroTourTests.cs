using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The orbiting tour of a chapter with no flight home of its own (#409): wherever the gun stands, and whatever the scene
    /// asks the lens to open on, the tour turns round the arena, never through it, and its last frame is the gameplay pose. A
    /// tour that turned the wrong way to its second key and ended elsewhere passed the whole suite (#1251).
    /// </summary>
    public class ChapterIntroTourTests(ITestOutputHelper output)
    {
        private const int ROLLS = 400;
        private const float FRAME = 1f / 240f;
        private const float GAME_DISTANCE = 40f, GAME_FOV = 0.75f;

        //The most the lens goes round, and the most it turns about the arena in a second: a margin over the 320 degrees and the
        //73 a second the rolls below come to
        private const float MAX_TURN_DEGREES = 340f, MAX_TURN_RATE = 85f;

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheTourEndsOnTheGameplayPoseAndNeverPassesThroughTheArena(bool landmark)
        {
            float nearest = float.MaxValue, widest = 0f, fastest = 0f;

            for (int roll = 0; roll < ROLLS; roll++)
            {
                var random = new Random(roll);
                float gun = MathHelper.TwoPi * roll / ROLLS;
                Vector3 centre = new(0f, -4f, 0f);
                Vector3 pose = centre + GAME_DISTANCE * new Vector3(MathF.Cos(gun) * 0.96f, 0.28f, MathF.Sin(gun) * 0.96f);
                Vector3 look = centre + new Vector3(0f, 3f, 0f);

                //A landmark stands where the scene put it, whichever way the gun looks
                float bearing = random.NextSingle() * MathHelper.TwoPi;
                Func<float, SceneViewpoint?> viewpoint = !landmark ? null : _ => new SceneViewpoint(
                    centre + 300f * new Vector3(MathF.Cos(bearing), 0.1f, MathF.Sin(bearing)), distanceScale: 2f, elevationDegrees: 12f,
                    bearingOffsetDegrees: 180f, "a landmark");

                var intro = new ChapterIntro();
                intro.Begin(centre, GAME_DISTANCE, GAME_FOV, pose, look, viewpoint, random);

                float last = float.NaN, turned = 0f;
                while (intro.Remaining > FRAME)
                {
                    intro.Update(FRAME);
                    Vector3 from = intro.Position - centre;
                    nearest = MathF.Min(nearest, from.Length());

                    float azimuth = MathF.Atan2(from.Z, from.X);
                    if (!float.IsNaN(last))
                    {
                        float step = MathF.Abs(MathHelper.ToDegrees(MathHelper.WrapAngle(azimuth - last)));
                        turned += step;
                        fastest = MathF.Max(fastest, step / FRAME);
                    }

                    last = azimuth;
                }

                widest = MathF.Max(widest, turned);
                Assert.True(Vector3.Distance(intro.Position, pose) < 0.01f * GAME_DISTANCE,
                    $"roll {roll}: the tour ends {Vector3.Distance(intro.Position, pose):F2} from the gun's pose");
                Assert.True(Vector3.Distance(intro.Target, look) < 0.01f * GAME_DISTANCE,
                    $"roll {roll}: the tour ends looking {Vector3.Distance(intro.Target, look):F2} off the pose's look");
                Assert.Equal(GAME_FOV, intro.FieldOfView, 2);
            }

            output.WriteLine(FormattableString.Invariant($"nearest {nearest / GAME_DISTANCE:F3} of the stand-off, at most {widest:F0} degrees round, {fastest:F0} a second"));
            Assert.True(nearest > 0.99f * GAME_DISTANCE, $"the lens came {nearest:F1} near, inside the gun's own {GAME_DISTANCE:F0}");
            Assert.True(widest <= MAX_TURN_DEGREES, $"a tour turned {widest:F0} degrees");
            Assert.True(fastest <= MAX_TURN_RATE, $"a tour turned {fastest:F0} degrees a second");
        }
    }
}
