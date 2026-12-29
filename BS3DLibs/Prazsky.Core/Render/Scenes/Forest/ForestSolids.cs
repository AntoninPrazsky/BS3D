using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What of a planted wood is solid</b> (#1344, <see cref="SceneSolids"/>): every spruce, standing snag, boulder and
    /// stump of a <see cref="ForestScatter"/> as the game draws them on every tier, from the planting's own instances and
    /// the config's figures, with no device.
    /// <para>
    /// <b>A spruce is its crown's outline</b>, turned in <see cref="CROWN_SIDES"/> flat sides: from the tip down through
    /// the widest of its upper skirts to the lowest skirt's edge (<see cref="SpruceWhorlPlan"/>), which is what a ball
    /// flying at the tree meets whether the tier draws boughs or a lathe. A clothed spruce's outline is carried straight
    /// down from that edge into the ground, so a ball comes to rest at the skirt's rim, beside the tree and not under it;
    /// a stand's spruce (the long bare stem) keeps its crown in the air and has its stem as a cylinder, thinner than a
    /// ball.
    /// </para>
    /// <para>
    /// Triangles and not cones, since Bepu has no cone and a cylinder's flat top is a shelf a ball would stop on in
    /// mid-tree. Left out: the fallen logs (under a ball's size and half buried), the snags' stubs, the snow collars
    /// (a ball against a trunk lies a few tenths deep in the collar's snow), and a far stand's spires, from its
    /// <see cref="ForestFarStandConfig.InnerRadius"/> out (270 by default).
    /// </para>
    /// <para>
    /// <b>The wood of the tier that draws it</b> (#1345): High and Ultra plant more of everything than Low and Medium
    /// (<see cref="ForestScatter.FineConifers"/> and its siblings, the daytime forest's 400 trees more), so a collider
    /// from the one list stood trees where the other tier draws none or left the drawn ones open to a ball. The snags
    /// stand from Medium (#1439, <see cref="ForestScatter.DeadWoodStands"/>), so they are asked for apart.
    /// </para>
    /// </summary>
    internal static class ForestSolids
    {
        /// <summary>Flat sides a spruce's outline is turned in: at the lowest skirt of the broadest spruce a side bows
        /// under 0.9 off the round.</summary>
        public const int CROWN_SIDES = 6;

        //How far under its own origin a standing thing's collider is carried: every planting sinks its feet a few tenths
        private const float FOOT = 1.5f;

        //A boulder is a worn dome, flat on top out to half its radius and down to a third of its height at the rim: as a
        //cylinder it is this much of the radius wide and this much of the height tall
        private const float ROCK_RADIUS_SHARE = 0.75f, ROCK_HEIGHT_SHARE = 0.85f;

        //A snag tapers to about a third of its foot's radius at the break, and a stump to 0.78 at the cut
        private const float SNAG_RADIUS_SHARE = 0.7f, STUMP_RADIUS_SHARE = 0.9f;

        /// <summary>The wood's cylinders and its spruces' outlines.</summary>
        /// <param name="planting">The wood as planted.</param>
        /// <param name="config">The figures it was planted with.</param>
        /// <param name="fine">Whether the tier draws High and Ultra's wood (<see cref="ForestScatter.ConifersAt"/>).</param>
        /// <param name="deadWood">Whether it draws the snags (<see cref="ForestScatter.DeadWoodStands"/>).</param>
        public static (List<SolidCylinder> Cylinders, SolidSurface Crowns) Of(ForestScatter planting, ForestSceneConfig config, bool fine, bool deadWood)
        {
            List<SolidCylinder> cylinders = new();
            SolidSurface crowns = new();

            ForestScatterRenderer.SpruceVariant[] variants = ForestScatterRenderer.CONIFER_VARIANTS;
            ModelInstance[][] conifers = planting.ConifersAt(fine);
            for (int v = 0; v < conifers.Length && v < variants.Length; v++)
            {
                (SpruceWhorlPlan plan, float trunk) = ForestScatterRenderer.PlanOf(config.Trees, variants[v]);
                (float Radius, float Y)[] outline = Outline(plan);

                foreach (ModelInstance spruce in conifers[v])
                {
                    AddCrown(crowns, spruce.World, outline, plan.Top, clothed: !variants[v].Stand);
                    if (variants[v].Stand) cylinders.Add(SolidCylinder.Standing(spruce.World, -FOOT, outline[0].Y, trunk));
                }
            }

            ForestDeadwoodConfig snags = config.Snags;
            ModelInstance[][] standing = planting.SnagsAt(deadWood);
            for (int v = 0; v < standing.Length && v < ForestScatterRenderer.SNAG_SHAPES.Length; v++)
            {
                Vector2 shape = ForestScatterRenderer.SNAG_SHAPES[v];
                foreach (ModelInstance snag in standing[v])
                    cylinders.Add(SolidCylinder.Standing(snag.World, -FOOT, snags.Length * shape.X, snags.Radius * shape.Y * SNAG_RADIUS_SHARE));
            }

            ModelInstance[][] rocks = planting.RocksAt(fine);
            for (int v = 0; v < rocks.Length && v < ForestScatterRenderer.ROCK_SHAPES.Length; v++)
            {
                Vector2 shape = ForestScatterRenderer.ROCK_SHAPES[v];
                foreach (ModelInstance rock in rocks[v])
                    cylinders.Add(SolidCylinder.Standing(rock.World, -FOOT, config.Rocks.Height * shape.Y * ROCK_HEIGHT_SHARE,
                        config.Rocks.Radius * shape.X * ROCK_RADIUS_SHARE));
            }

            ModelInstance[][] stumps = planting.StumpsAt(fine);
            for (int v = 0; v < stumps.Length && v < ForestScatterRenderer.STUMP_SHAPES.Length; v++)
            {
                Vector2 shape = ForestScatterRenderer.STUMP_SHAPES[v];
                foreach (ModelInstance stump in stumps[v])
                    cylinders.Add(SolidCylinder.Standing(stump.World, -FOOT, config.Stumps.Height * shape.Y,
                        config.Stumps.Radius * shape.X * STUMP_RADIUS_SHARE));
            }

            return (cylinders, crowns);
        }

        //How much of its bole's radius a broadleaf's collider takes, as the meadow's old trees' do (MeadowScatter's
        //TRUNK_SOLID): the bole is a little over its own radius for most of its height and flares below
        private const float BOLE_SOLID = 1.1f;

        //Where the turbine's tower is waisted, as a share of its height, and its radius there (ForestLampMeshes.TurbineBody)
        private const float TOWER_WAIST = 0.45f;
        private const float TOWER_WAIST_RADIUS = (ForestTurbineLayout.TOWER_TOP_RADIUS + ForestTurbineLayout.TOWER_RADIUS) * 0.5f;

        /// <summary>
        /// <b>The daytime forest's</b> (#1345): the wood of <see cref="Of"/>, every broadleaf's bole from under the ground to
        /// its fork (the limbs and the crown are leaves and air to a ball, as the meadow's old trees' are), the lamps' poles
        /// round the island (their arms and shades left out, 18 units over the ground) and the wind turbine's tower, 446
        /// units out, as two cylinders either side of its waist. The litter heaped round the feet (<see cref="ForestSeats"/>)
        /// is left out: a ball against a trunk lies a few tenths deep in it.
        /// </summary>
        /// <param name="planting">The wood as planted.</param>
        /// <param name="config">The figures it was planted with.</param>
        /// <param name="lamps">Where the lamps stand; null for none.</param>
        /// <param name="fine">Whether the tier draws High and Ultra's wood.</param>
        /// <param name="deadWood">Whether it draws the snags (<see cref="ForestScatter.DeadWoodStands"/>).</param>
        public static (List<SolidCylinder> Cylinders, SolidSurface Crowns) OfDaytime(ForestScatter planting, ForestSceneConfig config,
            ForestLampLayout lamps, bool fine, bool deadWood)
        {
            (List<SolidCylinder> cylinders, SolidSurface crowns) = Of(planting, config, fine, deadWood);

            ModelInstance[][] broadleaves = planting.BroadleavesAt(fine);
            for (int v = 0; v < broadleaves.Length && v < ForestScatterRenderer.BROADLEAF_SHAPES.Length; v++)
            {
                ForestScatterRenderer.BroadleafVariant variant = ForestScatterRenderer.BROADLEAF_SHAPES[v];
                (float trunkRadius, float trunkHeight, float crownRadius, float crownHeight) =
                    ForestScatterRenderer.BroadleafFigures(config.Trees, variant);

                //The tree every tier draws (MeadowTreeMesh.ForForest, and ForestInLeaf over the same wood), as lists
                MeadowTreeGeometry tree = MeadowTreeMesh.ForestGeometry(trunkRadius, trunkHeight, crownRadius, crownHeight,
                    variant.Seed, inLeaf: false);

                foreach (ModelInstance broadleaf in broadleaves[v])
                {
                    Matrix world = broadleaf.World;
                    float scale = new Vector3(world.M11, world.M12, world.M13).Length();
                    cylinders.Add(SolidCylinder.Between(Vector3.Transform(new Vector3(0f, -FOOT, 0f), world),
                        Vector3.Transform(tree.Fork, world), tree.Trunk * BOLE_SOLID * scale));
                }
            }

            if (lamps != null)
                foreach (ForestLampLayout.Lamp lamp in lamps.Lamps)
                    cylinders.Add(SolidCylinder.Standing(lamp.World, 0f, ForestLampLayout.POLE_LENGTH,
                        (ForestLampLayout.POLE_RADIUS + ForestLampLayout.POLE_TOP_RADIUS) * 0.5f));

            Matrix turbine = ForestTurbineLayout.World(config);
            const float waist = ForestTurbineLayout.TOWER_HEIGHT * TOWER_WAIST;
            cylinders.Add(SolidCylinder.Standing(turbine, 0f, waist, (ForestTurbineLayout.TOWER_RADIUS + TOWER_WAIST_RADIUS) * 0.5f));
            cylinders.Add(SolidCylinder.Standing(turbine, waist, ForestTurbineLayout.TOWER_HEIGHT,
                (TOWER_WAIST_RADIUS + ForestTurbineLayout.TOWER_TOP_RADIUS) * 0.5f));

            return (cylinders, crowns);
        }

        /// <summary>
        /// A spruce's outline from its lowest skirt's edge up, in the mesh's own units: that edge, then the one upper skirt
        /// that stands furthest outside the straight line from it to the tip, if any does by more than a ball's radius.
        /// Two rings at most: the crown is a cone to a ball, and every ring more is six triangles a tree on 850 trees.
        /// </summary>
        internal static (float Radius, float Y)[] Outline(SpruceWhorlPlan plan)
        {
            int lowest = plan.SkirtRadii.Count - 1;
            float radius = plan.SkirtRadii[lowest], y = plan.SkirtHeights[lowest], top = plan.Top;

            int widest = -1;
            float furthest = 0.5f;
            for (int tier = 0; tier < lowest; tier++)
            {
                float onLine = radius * (top - plan.SkirtHeights[tier]) / MathF.Max(top - y, 1e-3f);
                float outside = plan.SkirtRadii[tier] - onLine;
                if (outside > furthest) { furthest = outside; widest = tier; }
            }

            return widest < 0
                ? new[] { (radius, y) }
                : new[] { (radius, y), (plan.SkirtRadii[widest], plan.SkirtHeights[widest]) };
        }

        private static void AddCrown(SolidSurface surface, Matrix world, (float Radius, float Y)[] outline, float top, bool clothed)
        {
            Vector3 tip = Vector3.Transform(new Vector3(0f, top, 0f), world);
            Vector3 within = Vector3.Transform(new Vector3(0f, (outline[0].Y + top) * 0.5f, 0f), world);

            for (int side = 0; side < CROWN_SIDES; side++)
            {
                float angle0 = side * MathHelper.TwoPi / CROWN_SIDES, angle1 = (side + 1) * MathHelper.TwoPi / CROWN_SIDES;
                Vector3 Ring(float radius, float y, float angle) =>
                    Vector3.Transform(new Vector3(MathF.Cos(angle) * radius, y, MathF.Sin(angle) * radius), world);

                Vector3 low0 = Ring(outline[0].Radius, outline[0].Y, angle0), low1 = Ring(outline[0].Radius, outline[0].Y, angle1);

                if (clothed)
                {
                    Vector3 foot0 = Ring(outline[0].Radius, -FOOT, angle0), foot1 = Ring(outline[0].Radius, -FOOT, angle1);
                    surface.Skin(foot0, low0, low1, within);
                    surface.Skin(foot0, low1, foot1, within);
                }

                if (outline.Length > 1)
                {
                    Vector3 mid0 = Ring(outline[1].Radius, outline[1].Y, angle0), mid1 = Ring(outline[1].Radius, outline[1].Y, angle1);
                    surface.Skin(low0, mid0, mid1, within);
                    surface.Skin(low0, mid1, low1, within);
                    low0 = mid0;
                    low1 = mid1;
                }

                surface.Skin(low0, tip, low1, within);
            }
        }
    }
}
