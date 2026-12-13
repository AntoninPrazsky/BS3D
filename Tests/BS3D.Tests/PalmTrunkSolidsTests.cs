using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// A palm's trunk as a ball meets it (#1345, <see cref="PalmMesh.AddTrunkSolids"/>), held against the trunk the palm
    /// draws (<see cref="PalmMesh.WoodGeometry"/>), with no device.
    /// </summary>
    public class PalmTrunkSolidsTests
    {
        /// <summary>
        /// Every point of the drawn trunk stands within its spans' reach, a little in or out of the nearest span's surface
        /// (the trunk is ten-sided and tapers along a span): a ball stops where the bark is drawn, up the whole bow. Over the
        /// beach's figures (<c>PalmConfig</c>'s trunk radius and height, rolled 0.85 to 1.15 and 0.82 to 1.18 of their own).
        /// Seen to fail with the bow left out (the spans straight up, the crown's end of the trunk metres off them) and with
        /// the spans half as wide.
        /// </summary>
        [Theory]
        [InlineData(0.32f, 18f, 6100)]
        [InlineData(0.44f, 26f, 6101)]
        [InlineData(0.38f, 22f, 6102)]
        [InlineData(0.35f, 20f, 6103)]
        public void TheSpansFollowTheDrawnTrunk(float trunkRadius, float height, int seed)
        {
            List<SolidCylinder> spans = PalmMesh.TrunkSolids(trunkRadius, height, seed);
            (List<VertexPositionNormalTexture> vertices, _) = PalmMesh.WoodGeometry(trunkRadius, height, seed);

            //The trunk's bark: UV.y from −1 at the root to −2 at the crown (PalmMesh.Part.Trunk), less the disc that shuts its
            //sunk foot (facing down, its middle on the axis)
            VertexPositionNormalTexture[] trunk = vertices.Where(v => v.TextureCoordinate.Y <= -1f && v.TextureCoordinate.Y >= -2f
                && v.Normal.Y > -0.9f).ToArray();
            Assert.NotEmpty(trunk);

            foreach (VertexPositionNormalTexture v in trunk)
            {
                (float off, float radius) = spans.Select(c => (Off(c, v.Position), c.Radius)).MinBy(p => p.Item1 - p.Radius);
                Assert.True(off / radius >= 0.75f && off / radius <= 1.3f, FormattableString.Invariant($"a point of the trunk at ({v.Position.X:0.00}, {v.Position.Y:0.00}, {v.Position.Z:0.00}), uv {v.TextureCoordinate.Y:0.00}, stands {off:0.000} off a span {radius:0.000} wide"));
            }
        }

        //How far a point stands from a cylinder's axis segment
        private static float Off(SolidCylinder c, Vector3 point)
        {
            Vector3 from = point - c.Centre;
            float along = Math.Clamp(Vector3.Dot(from, c.Axis), -c.Length * 0.5f, c.Length * 0.5f);
            return (from - along * c.Axis).Length();
        }
    }
}
