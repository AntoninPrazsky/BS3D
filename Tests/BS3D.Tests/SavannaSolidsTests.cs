using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What of the savanna's plain a ball meets (#1345, <see cref="SavannaScatter.SolidCylinders"/>), held against the plain
    /// the game plants, without a device (<see cref="SavannaStoneTests.Plant"/>).
    /// </summary>
    public class SavannaSolidsTests
    {
        /// <summary>
        /// Every tree on the plain (every acacia, baobab and doum palm, the far ones too) has a solid trunk through its root,
        /// from under the ground up its stem: a ball that rolls into a tree stops at its trunk. Seen to fail with the acacias
        /// left out (every acacia's root is bare).
        /// </summary>
        [Fact]
        public void EveryTreeStandsOnASolidTrunk()
        {
            SavannaScatter planting = SavannaStoneTests.Plant(0, out _);
            SolidCylinder[] solids = planting.SolidCylinders.ToArray();
            Assert.NotEmpty(planting.TreeOutlines);

            foreach (PlantOutline tree in planting.TreeOutlines)
            {
                Vector3 root = Matrix.Invert(tree.ToMesh).Translation;
                Assert.True(solids.Any(c => Through(c, root)),
                    FormattableString.Invariant($"the tree at ({root.X:0.0}, {root.Z:0.0}) has no trunk a ball meets"));
            }
        }

        /// <summary>
        /// Every solid stands <see cref="SceneSolids.MIN_RISE"/> or more out of the ground, so no ball hops over a stone it is
        /// drawn rolling across, and reaches into it or into the solid it stands on (a baobab's and a mound's slabs, one on
        /// the next, and a kopje's rocks perched on the one at its middle), so none rolls under one on a slope. Seen to fail
        /// with the rocks' rule left out (a rock buried to its crown, in the island's bank at its foot), with no foot under a
        /// trunk and with a kopje's perched rocks left standing on their base's narrower collider.
        /// </summary>
        [Fact]
        public void EverySolidStandsOutOfTheGroundAndIntoIt()
        {
            SavannaScatter planting = SavannaStoneTests.Plant(0, out Func<float, float, float> ground);
            Assert.NotEmpty(planting.SolidCylinders);

            SolidCylinder[] solids = planting.SolidCylinders.ToArray();
            foreach (SolidCylinder solid in solids)
            {
                Vector3 bottom = solid.Centre - solid.Axis * solid.Length * 0.5f;
                Vector3 top = solid.Centre + solid.Axis * solid.Length * 0.5f;
                Assert.True(top.Y - ground(top.X, top.Z) >= SceneSolids.MIN_RISE - 0.01f,
                    FormattableString.Invariant($"the solid at ({top.X:0.0}, {top.Z:0.0}) stands {top.Y - ground(top.X, top.Z):0.00} out of the ground"));
                Assert.True(bottom.Y < ground(bottom.X, bottom.Z) - 0.05f || solids.Any(c => !c.Equals(solid) && Inside(c, bottom)),
                    FormattableString.Invariant($"the solid at ({bottom.X:0.0}, {bottom.Z:0.0}) does not reach into the ground: its foot {bottom.Y:0.00} over ground {ground(bottom.X, bottom.Z):0.00}, {solid.Length:0.00} long, {solid.Radius:0.00} across, axis {solid.Axis.Y:0.00} up"));
            }
        }

        //Whether a point lies on a cylinder's axis, between its ends
        private static bool Through(SolidCylinder c, Vector3 point) => Within(c, point, 0.01f);

        //Whether a point lies in a cylinder, its surface included
        private static bool Inside(SolidCylinder c, Vector3 point) => Within(c, point, c.Radius + 0.01f);

        private static bool Within(SolidCylinder c, Vector3 point, float off)
        {
            Vector3 from = point - c.Centre;
            float along = Vector3.Dot(from, c.Axis);
            return MathF.Abs(along) <= c.Length * 0.5f + 0.01f && (from - along * c.Axis).Length() <= off;
        }
    }
}
