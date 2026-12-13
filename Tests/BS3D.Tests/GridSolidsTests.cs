using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using System.Linq;
using Xunit;
using Vec3 = System.Numerics.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// The Grid's landmark ring as a ball meets it (#1345, <see cref="GridLayout.RingBoxes"/>): turned boxes, one a facet. The
    /// Testbed's <c>collidercheck</c> lets balls go over the nearest sixteen boxes, the towers, and the ring stands past them.
    /// </summary>
    public class GridSolidsTests
    {
        private static readonly GridSceneConfig CONFIG = new();
        private static GridRing Ring => GridLayout.Landmark(CONFIG) ?? throw new InvalidOperationException("the landmark is off");

        /// <summary>
        /// Every corner of the ring as <c>GridBackdrop.BuildGridLandmark</c> draws it lies on a box, and every corner of a box
        /// lies in the ring's slab: the boxes are the facets that are drawn. Seen to fail with each box's turn built on the
        /// plane's normal (a mirror, which no quaternion is), at half its thickness, and without its pull in to the chords.
        /// </summary>
        [Fact]
        public void TheRingsBoxesAreTheFacetsThatAreDrawn()
        {
            GridRing ring = Ring;
            int segments = CONFIG.Landmark.Segments;
            SolidBox[] boxes = GridLayout.RingBoxes(ring, segments).ToArray();
            Assert.Equal(segments, boxes.Length);

            Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.Up, ring.PlaneNormal));
            for (int i = 0; i < segments; i++)
            {
                float a = MathHelper.TwoPi * i / segments;
                Vector3 d = side * MathF.Cos(a) + Vector3.Up * MathF.Sin(a);
                foreach (float radius in new[] { ring.InnerRadius, ring.OuterRadius })
                    foreach (float across in new[] { -ring.HalfWidth, ring.HalfWidth })
                    {
                        Vector3 corner = ring.Centre + d * radius + ring.PlaneNormal * across;
                        float off = boxes.Min(box => Off(box, corner));
                        Assert.True(off < 1e-3f, FormattableString.Invariant($"the drawn corner {corner} is {off:0.000} off every box"));
                    }
            }

            foreach (SolidBox box in boxes)
                foreach (Vector3 corner in Corners(box))
                    Assert.True(ring.Distance(corner) < 1e-3f,
                        FormattableString.Invariant($"a box's corner {corner} is {ring.Distance(corner):0.000} out of the ring"));
        }

        /// <summary>
        /// A ball dropped on the ring just off its top lands on the outer band and is still on it a second later, rolling down
        /// the facet's few degrees, never in a box. Seen to fail with the boxes a unit low.
        /// </summary>
        [Fact]
        public void ABallDroppedOnTheRingLiesOnItsBand()
        {
            GridRing ring = Ring;
            int segments = CONFIG.Landmark.Segments;
            SolidBox[] boxes = GridLayout.RingBoxes(ring, segments).ToArray();
            using var scenery = new SceneCollidersTests.Scenery(SceneSolids.Grid(CONFIG, 0));

            Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.Up, ring.PlaneNormal));
            Vector3 over = ring.Centre + Vector3.Up * (ring.OuterRadius + 1.5f) + side * 2f;
            PhysicsBall ball = scenery.Loose(over.ToNumerics());

            float deepest = 0f;
            scenery.Run(1.5f, () => deepest = MathF.Max(deepest, BallsConstraintsBuilder.BALL_RADIUS - boxes.Min(box => Off(box, Position(ball)))));

            Vector3 at = Position(ball) - ring.Centre;
            float along = Vector3.Dot(at, ring.PlaneNormal);
            float fromCentre = (at - along * ring.PlaneNormal).Length();
            float band = ring.OuterRadius * MathF.Cos(MathHelper.Pi / segments) + BallsConstraintsBuilder.BALL_RADIUS;
            Assert.True(deepest < 0.05f, FormattableString.Invariant($"the ball was {deepest:0.00} in a box"));
            Assert.True(MathF.Abs(along) < ring.HalfWidth, FormattableString.Invariant($"the ball is {along:0.00} off the ring's plane"));
            Assert.InRange(fromCentre, band - 0.1f, ring.OuterRadius + BallsConstraintsBuilder.BALL_RADIUS + 0.1f);
        }

        private static Vector3 Position(PhysicsBall ball)
        {
            Vec3 at = ball.BallReference.Pose.Position;
            return new Vector3(at.X, at.Y, at.Z);
        }

        //How far a point stands off a box, nothing inside it
        private static float Off(SolidBox box, Vector3 point)
        {
            Vector3 local = Vector3.Transform(point - box.Centre, Quaternion.Conjugate(box.Orientation));
            Vector3 half = box.Size * 0.5f;
            Vector3 past = new(MathF.Max(MathF.Abs(local.X) - half.X, 0f), MathF.Max(MathF.Abs(local.Y) - half.Y, 0f),
                MathF.Max(MathF.Abs(local.Z) - half.Z, 0f));
            return past.Length();
        }

        private static Vector3[] Corners(SolidBox box)
        {
            Vector3 half = box.Size * 0.5f;
            var corners = new Vector3[8];
            for (int k = 0; k < 8; k++)
            {
                Vector3 local = new((k & 1) == 0 ? -half.X : half.X, (k & 2) == 0 ? -half.Y : half.Y, (k & 4) == 0 ? -half.Z : half.Z);
                corners[k] = box.Centre + Vector3.Transform(local, box.Orientation);
            }
            return corners;
        }
    }
}
