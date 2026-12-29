using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;
using XMatrix = Microsoft.Xna.Framework.Matrix;
using XVec3 = Microsoft.Xna.Framework.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// The daytime forest's outline (#1345, <see cref="ForestSolids.OfDaytime"/>): the wood of the tier that draws it, every
    /// broadleaf's bole as wide as it is drawn, the lamps' poles and the turbine's tower. The ground is
    /// <c>SceneCollidersTests</c>' (its "forest" rows); how a ball lies against the wood is the Testbed's <c>collidercheck</c>.
    /// </summary>
    public class ForestDaytimeSolidsTests
    {
        private static readonly ForestSceneConfig Config = new();

        //The planting and the lamps planned off it, in the order the backdrop takes them: the plan fells what stands in a
        //pole's way, so the planting is only the drawn one once the lamps are planned
        private static readonly Lazy<(ForestScatter Planting, ForestLampLayout Lamps)> Forest = new(() =>
        {
            ForestScatter planting = ForestScatterRenderer.Plant(ForestScatterRenderer.DEFAULT_SEED, Config,
                (x, z) => TerrainMirror.Forest(x, z, Config));
            return (planting, ForestLampLayout.Plan(Config, planting));
        });

        private static int Count(ModelInstance[][] kinds)
        {
            int count = 0;
            foreach (ModelInstance[] kind in kinds) count += kind.Length;
            return count;
        }

        /// <summary>
        /// High and Ultra plant 400 trees more than Low and Medium, and the outline is the one the tier draws: a
        /// cylinder for every stand's stem, snag, boulder, stump and broadleaf of that tier's lists, one a lamp and two
        /// for the turbine, and a crown for every spruce. Seen to fail with the wood taken from Low's lists on High, and at
        /// Medium with the snags taken by High's flag (#1439).
        /// </summary>
        /// <param name="fine">High and Ultra's <c>SceneRenderer.FineMeshes</c>.</param>
        /// <param name="detail">The tier's <c>SceneRenderer.SceneDetail</c>: 0 at Low.</param>
        [Theory]
        [InlineData(false, 0f)]
        [InlineData(false, 1f)]
        [InlineData(true, 1f)]
        public void TheOutlineIsTheWoodTheTierDraws(bool fine, float detail)
        {
            (ForestScatter planting, ForestLampLayout lamps) = Forest.Value;
            (List<SolidCylinder> cylinders, SolidSurface crowns) = ForestSolids.OfDaytime(planting, Config, lamps, fine,
                ForestScatter.DeadWoodStands(fine, detail));

            int stems = 0, spruces = 0;
            ModelInstance[][] conifers = planting.ConifersAt(fine);
            for (int v = 0; v < conifers.Length; v++)
            {
                spruces += conifers[v].Length;
                if (ForestScatterRenderer.CONIFER_VARIANTS[v].Stand) stems += conifers[v].Length;
            }

            //Low stands no snag, and every tier from Medium the config's
            int snags = detail > 0f ? Config.Snags.FineCount : 0;
            int expected = stems + snags + Count(planting.RocksAt(fine)) + Count(planting.StumpsAt(fine))
                + Count(planting.BroadleavesAt(fine)) + lamps.Lamps.Count + 2;

            Assert.Equal(expected, cylinders.Count);
            Assert.True(lamps.Lamps.Count > 0, "the forest stands lamps round the island");

            //A crown is a cone of six sides at the least, three triangles a vertex: a spruce left out leaves its triangles out
            Assert.True(crowns.Points.Count >= spruces * ForestSolids.CROWN_SIDES * 3,
                $"{crowns.Points.Count / 3} triangles for {spruces} spruces");

            //And the two tiers do differ, or the test above could not tell them apart
            Assert.True(Count(planting.FineBroadleaves) > Count(planting.Broadleaves) && Count(planting.FineConifers) > Count(planting.Conifers),
                "High plants more trees than Low");
        }

        /// <summary>
        /// A broadleaf is solid from under the ground at its foot to its fork, and as wide as its bole is drawn: the mean
        /// of how far the drawn wood's vertices stand off the line from the foot to the fork, between a quarter and three
        /// quarters of the way up, in the very geometry every tier uploads (<c>MeadowTreeMesh.ForestGeometry</c>; the bole
        /// leans to its fork, so off the upright axis its far side reads up to a fifth wider). Seen to fail with the bole's
        /// collider at half its radius, and ended at half the fork's height.
        /// </summary>
        [Fact]
        public void ABroadleafIsSolidFromItsFootToItsForkAsWideAsDrawn()
        {
            (ForestScatter planting, ForestLampLayout lamps) = Forest.Value;
            (List<SolidCylinder> cylinders, _) = ForestSolids.OfDaytime(planting, Config, lamps, fine: false, deadWood: false);

            int checkedTrees = 0;
            for (int v = 0; v < planting.Broadleaves.Length; v++)
            {
                ForestScatterRenderer.BroadleafVariant variant = ForestScatterRenderer.BROADLEAF_SHAPES[v];
                (float trunkRadius, float trunkHeight, float crownRadius, float crownHeight) =
                    ForestScatterRenderer.BroadleafFigures(Config.Trees, variant);
                MeadowTreeGeometry tree = MeadowTreeMesh.ForestGeometry(trunkRadius, trunkHeight, crownRadius, crownHeight,
                    variant.Seed, inLeaf: false);

                //The drawn bole's radius: the mean of how far its wood stands off its own axis along its middle half
                float sum = 0f;
                int rings = 0;
                foreach (var vertex in tree.WoodVertices)
                {
                    XVec3 p = vertex.Position;
                    if (p.Y < tree.Fork.Y * 0.25f || p.Y > tree.Fork.Y * 0.75f) continue;
                    float share = p.Y / tree.Fork.Y;
                    float dx = p.X - tree.Fork.X * share, dz = p.Z - tree.Fork.Z * share;
                    float off = MathF.Sqrt(dx * dx + dz * dz);
                    if (off > trunkRadius * 3f) continue;
                    sum += off;
                    rings++;
                }
                Assert.True(rings > 0, $"variant {v}: no bole drawn under the fork");
                float drawn = sum / rings;

                foreach (ModelInstance broadleaf in planting.Broadleaves[v])
                {
                    XMatrix world = broadleaf.World;
                    float scale = new XVec3(world.M11, world.M12, world.M13).Length();
                    XVec3 fork = XVec3.Transform(tree.Fork, world);

                    SolidCylinder bole = Nearest(cylinders, (world.Translation + fork) * 0.5f);
                    XVec3 low = bole.Centre - bole.Axis * bole.Length * 0.5f, high = bole.Centre + bole.Axis * bole.Length * 0.5f;

                    Assert.True(low.Y < TerrainMirror.Forest(low.X, low.Z, Config), $"variant {v}: the bole's foot stands over the ground");
                    Assert.True(XVec3.Distance(high, fork) < 0.05f, $"variant {v}: the bole ends {XVec3.Distance(high, fork):0.00} off the fork");
                    Assert.InRange(bole.Radius / (drawn * scale), 0.95f, 1.5f);
                    checkedTrees++;
                }
            }

            Assert.True(checkedTrees > 50, $"{checkedTrees} broadleaves checked");
        }

        /// <summary>
        /// Each lamp's pole is solid from its foot to its top, as wide as the lathe it is drawn with between its foot's
        /// radius and its top's, and the turbine's tower from its foot to its top in two pieces that stand within its
        /// drawn taper. Seen to fail with the poles left out.
        /// </summary>
        [Fact]
        public void ThePolesAndTheTowerStandWhereTheyAreDrawn()
        {
            (ForestScatter planting, ForestLampLayout lamps) = Forest.Value;
            (List<SolidCylinder> cylinders, _) = ForestSolids.OfDaytime(planting, Config, lamps, fine: false, deadWood: false);

            foreach (ForestLampLayout.Lamp lamp in lamps.Lamps)
            {
                XVec3 foot = XVec3.Transform(XVec3.Zero, lamp.World), top = XVec3.Transform(new XVec3(0f, ForestLampLayout.POLE_LENGTH, 0f), lamp.World);
                SolidCylinder pole = Nearest(cylinders, (foot + top) * 0.5f);

                Assert.True(XVec3.Distance(pole.Centre, (foot + top) * 0.5f) < 0.01f, "a lamp's pole has no cylinder");
                Assert.InRange(pole.Length, ForestLampLayout.POLE_LENGTH - 0.01f, ForestLampLayout.POLE_LENGTH + 0.01f);
                Assert.InRange(pole.Radius, ForestLampLayout.POLE_TOP_RADIUS, ForestLampLayout.POLE_RADIUS);
            }

            XMatrix turbine = ForestTurbineLayout.World(Config);
            XVec3 tower = turbine.Translation;
            float reached = 0f;
            foreach (SolidCylinder piece in cylinders)
            {
                XVec3 c = piece.Centre;
                if (MathF.Abs(c.X - tower.X) > 0.01f || MathF.Abs(c.Z - tower.Z) > 0.01f) continue;
                Assert.InRange(piece.Radius, ForestTurbineLayout.TOWER_TOP_RADIUS, ForestTurbineLayout.TOWER_RADIUS);
                reached = MathF.Max(reached, c.Y + piece.Length * 0.5f - tower.Y);
            }

            Assert.InRange(reached, ForestTurbineLayout.TOWER_HEIGHT - 0.01f, ForestTurbineLayout.TOWER_HEIGHT + 0.01f);
        }

        /// <summary>
        /// Past the bank a ball is told the floor as its grid draws it (<see cref="ForestBackdrop.DrawnFloor"/>), which parts from
        /// the field itself on the hills. Seen to fail with the field in its place.
        /// </summary>
        [Fact]
        public void TheFloorABallMeetsIsTheGridThatIsDrawn()
        {
            SceneSolids solids = SceneSolids.Forest(Config, ForestScatterRenderer.DEFAULT_SEED);
            Random rng = new(1224);
            float parted = 0f;
            for (int i = 0; i < 20_000; i++)
            {
                float r = 50f + (float)rng.NextDouble() * 550f, a = (float)rng.NextDouble() * MathF.Tau;
                float x = r * MathF.Cos(a), z = r * MathF.Sin(a);
                float drawn = ForestBackdrop.DrawnFloor(Config, x, z);
                Assert.True(MathF.Abs(solids.Ground(x, z) - drawn) < 1e-4f,
                    FormattableString.Invariant($"the floor stands {solids.Ground(x, z) - drawn:0.0000} off the drawn one at ({x:0.0}, {z:0.0})"));
                parted = MathF.Max(parted, MathF.Abs(drawn - TerrainMirror.Forest(x, z, Config)));
            }
            Assert.True(parted > 0.05f, FormattableString.Invariant($"the drawn floor parts from the field by {parted:0.000} at most: the test shows nothing"));
        }

        private static SolidCylinder Nearest(List<SolidCylinder> cylinders, XVec3 to)
        {
            SolidCylinder nearest = cylinders[0];
            float best = float.MaxValue;
            foreach (SolidCylinder cylinder in cylinders)
            {
                float d = XVec3.DistanceSquared(cylinder.Centre, to);
                if (d < best) { best = d; nearest = cylinder; }
            }

            return nearest;
        }
    }
}
