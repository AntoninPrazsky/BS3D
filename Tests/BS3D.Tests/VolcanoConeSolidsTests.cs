using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using Xunit;
using Vec3 = System.Numerics.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// A spatter cone as a ball meets it (#1345, <see cref="VolcanoPlanting.AddConeSurface"/>): one-sided triangles, so the
    /// side each is met from is the whole of the rule, and the Testbed's <c>collidercheck</c> drops nothing on a surface.
    /// </summary>
    public class VolcanoConeSolidsTests
    {
        //A cone of the field's middling size (VolcanoBackdrop's CONE_RADIUS and CONE_HEIGHT) on flat ground
        private const float GROUND = -13f, RADIUS = 6f, HEIGHT = 4f;
        private static readonly Vector3 FOOT = new(60f, GROUND, 0f);

        /// <summary>
        /// A ball dropped over the crater comes to rest on its floor, inside its rim; one dropped on the upper flank rolls
        /// down it and off onto the ground past the cone's foot. Seen to fail with the crater met from below (the ball
        /// falls through its floor into the cone) and with the flank met from inside (the ball falls through it).
        /// </summary>
        [Fact]
        public void ABallInTheCraterLiesOnItsFloorAndOneOnTheFlankRollsOff()
        {
            var surface = new SolidSurface();
            VolcanoPlanting.AddConeSurface((FOOT, RADIUS, HEIGHT), surface);
            using var scenery = new SceneCollidersTests.Scenery(new SceneSolids((x, z) => GROUND, float.PositiveInfinity, null, null, surface.Points));

            PhysicsBall crater = scenery.Loose(new Vec3(FOOT.X + 0.2f, GROUND + HEIGHT * 1.5f, FOOT.Z));
            PhysicsBall flank = scenery.Loose(new Vec3(FOOT.X + RADIUS * 0.5f, GROUND + HEIGHT * 1.3f, FOOT.Z + 0.3f));
            scenery.Run(8f);

            Vec3 inCrater = crater.BallReference.Pose.Position;
            float fromAxis = MathF.Sqrt((inCrater.X - FOOT.X) * (inCrater.X - FOOT.X) + (inCrater.Z - FOOT.Z) * (inCrater.Z - FOOT.Z));
            Assert.True(fromAxis < RADIUS * 0.3f, FormattableString.Invariant($"the crater's ball lies {fromAxis:0.00} off the axis, past the rim"));
            Assert.InRange(inCrater.Y, GROUND + HEIGHT * 0.72f, GROUND + HEIGHT);

            Vec3 offFlank = flank.BallReference.Pose.Position;
            float out_ = MathF.Sqrt((offFlank.X - FOOT.X) * (offFlank.X - FOOT.X) + (offFlank.Z - FOOT.Z) * (offFlank.Z - FOOT.Z));
            Assert.True(out_ > RADIUS * 0.95f, FormattableString.Invariant($"the flank's ball lies {out_:0.00} from the axis, on or in the cone"));
            Assert.InRange(scenery.Clearance(flank), -0.05f, 0.05f);
        }
    }
}
