using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What of the polar camp a ball meets (#1345, <see cref="PolarPlanting.Solids"/>), held against the camp's landmarks,
    /// which <see cref="PolarCampTests"/> holds against what is drawn.
    /// </summary>
    public class PolarCampSolidsTests
    {
        private static readonly PolarSceneConfig Polar = new();

        private static float Exact(float x, float z) => TerrainMirror.Polar(x, z, Polar);

        /// <summary>
        /// Every landmark of the camp but the flag's cloth is solid at its foot and just under its top: each module from its
        /// floor to its roof and the station's two ends, the mast, the vehicle from its tracks to its cab's roof and the
        /// turbine's tower. Seen to fail with the cab left out and with the modules standing a deck too low.
        /// </summary>
        [Fact]
        public void TheCampsLandmarksAreSolid()
        {
            (SolidBox[] boxes, SolidCylinder[] cylinders) = PolarPlanting.Solids(Polar.CampCentre, Polar.CampTurn, Exact);

            foreach (PolarPlanting.Landmark mark in PolarPlanting.Landmarks(Polar.CampCentre, Polar.CampTurn, Exact))
            {
                if (mark.Name == "flag") continue;
                foreach (Vector3 point in new[] { mark.Foot, mark.Top - new Vector3(0f, UNDER_TOP, 0f) })
                    Assert.True(boxes.Any(b => Inside(b, point)) || cylinders.Any(c => Inside(c, point)),
                        FormattableString.Invariant($"the camp's {mark.Name} is not solid at ({point.X:0.0}, {point.Y:0.0}, {point.Z:0.0})"));
            }
        }

        /// <summary>
        /// Every solid of the camp reaches into the ice, or sits on one that does (a module on its stilts' tops, the cab on the
        /// hull, a crate on the sled), or stands over it by less than a ball's width: none floats over ice a ball could roll
        /// under. Seen to fail with the stilts left out (every module over a gap three units high).
        /// </summary>
        [Fact]
        public void NothingOfTheCampFloats()
        {
            (SolidBox[] boxes, SolidCylinder[] cylinders) = PolarPlanting.Solids(Polar.CampCentre, Polar.CampTurn, Exact);

            foreach (SolidCylinder c in cylinders)
            {
                //An upright one into the ice; one lying (the toppled drum) on it
                bool lying = c.Axis.Y < 0.5f;
                Vector3 low = lying ? c.Centre - new Vector3(0f, c.Radius, 0f) : c.Centre - c.Axis * c.Length * 0.5f;
                Assert.True(low.Y < Exact(low.X, low.Z) + (lying ? MAX_GAP : 0f),
                    FormattableString.Invariant($"a cylinder at ({low.X:0.0}, {low.Z:0.0}) stands {low.Y - Exact(low.X, low.Z):0.00} over the ice"));
            }

            foreach (SolidBox b in boxes)
            {
                Vector3 under = b.Centre - Vector3.Transform(new Vector3(0f, b.Size.Y * 0.5f + 0.05f, 0f), b.Orientation);
                bool grounded = under.Y < Exact(under.X, under.Z) + MAX_GAP;
                bool seated = boxes.Any(o => !o.Equals(b) && Inside(o, under)) || cylinders.Any(c => Inside(c, under));
                bool raised = cylinders.Count(c => c.Axis.Y > 0.9f && Within(b, c.Centre + c.Axis * c.Length * 0.5f, 0.02f)) >= 2;
                Assert.True(grounded || seated || raised,
                    FormattableString.Invariant($"a box at ({b.Centre.X:0.0}, {b.Centre.Y:0.0}, {b.Centre.Z:0.0}) floats {under.Y - Exact(under.X, under.Z):0.00} over the ice, {b.Size.X:0.00} by {b.Size.Y:0.00} by {b.Size.Z:0.00}"));
            }
        }

        //How far under a landmark's top a point is held solid: the turbine's top is its hub's, a few tenths over its tower
        private const float UNDER_TOP = 0.4f;

        //How far a solid's underside may stand over the ice: under a ball's width (1), which none rolls beneath. The vehicle's
        //blade is drawn raised, 0.69 over the ice at the default camp
        private const float MAX_GAP = 0.9f;

        private static bool Inside(SolidBox b, Vector3 point) => Within(b, point, 0f);

        private static bool Within(SolidBox b, Vector3 point, float margin)
        {
            Vector3 local = Vector3.Transform(point - b.Centre, Quaternion.Inverse(b.Orientation));
            Vector3 half = b.Size * 0.5f + new Vector3(margin);
            return MathF.Abs(local.X) <= half.X && MathF.Abs(local.Y) <= half.Y && MathF.Abs(local.Z) <= half.Z;
        }

        private static bool Inside(SolidCylinder c, Vector3 point)
        {
            Vector3 off = point - c.Centre;
            float along = Vector3.Dot(off, c.Axis);
            return MathF.Abs(along) <= c.Length * 0.5f + 0.01f && (off - along * c.Axis).Length() <= c.Radius + 0.01f;
        }
    }
}
