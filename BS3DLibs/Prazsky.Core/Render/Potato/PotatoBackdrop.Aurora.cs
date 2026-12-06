using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    //The aurora on the Potato path (#1315): the factory For calls (Aurora) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        //The aurora's stand (#829, the owner's "the trees are missing"): the desktop's is a second planting of
        //ForestScatter, pure spruce, on the host (ForestScatterRenderer over AuroraSceneConfig.Terrain, DEFAULT_SEED plus
        //the launch's roll). Here the same planting on the same seed, every spruce a cone on a stem in its variant's own
        //proportions (ForestScatterRenderer.CONIFER_VARIANTS, the one copy): a TreeMesh of nine whorls is thousands of
        //vertices, and from the gun the stand, 52 to 430 units out, is its silhouette - a wall of spires on bare stems
        //over the snow Forest.fx lays there. The grid runs past the stand's last tree and the desktop's haze
        private const int AURORA_EXTENT_MARGIN = 60, SPRUCE_SEGMENTS = 8;

        private const float SPRUCE_TIP = 0.04f, SPRUCE_SNOW_SHARE = 0.08f, SNOW_DARK_SHARE = 0.25f;

        //The aurora's far stand (#1044): the ring of far ground, its overlap with the near grid and how far it sinks there;
        //how many spires (the desktop's 25,000 are tiers of a mesh each; a cone each is a silhouette at this range), their
        //sides, and the share of snow on them
        private const int AURORA_RING_CELLS = 48, AURORA_FAR_SPIRES = 2400, FAR_SPIRE_SEGMENTS = 4;
        private const float AURORA_RING_OVERLAP = 20f, AURORA_RING_SINK = 1.5f, FAR_SPIRE_SNOW = 0.18f;

        private static PotatoBackdrop Aurora(GraphicsDevice graphicsDevice, Effect potatoEffect, float holeRadius, int seedOffset)
        {
            var auroraConfig = new AuroraSceneConfig();
            ForestSceneConfig terrain = auroraConfig.Terrain;
            ForestTreeConfig trees = terrain.Trees;
            float Height(float x, float z) => TerrainMirror.Forest(x, z, terrain);

            var backdrop = new PotatoBackdrop(graphicsDevice);

            //The floor: the config's ForestColor is the cool white of #462, pulled a little towards its dark for the
            //hollows a grid lit at the vertex cannot shade
            float extent = MathF.Max(trees.MaxRadius, terrain.HorizonHazeDistance) + AURORA_EXTENT_MARGIN;
            Vector3 snow = Vector3.Lerp(terrain.ForestColor.ToVector3(), terrain.ForestColorDark.ToVector3(), SNOW_DARK_SHARE);
            backdrop.AddGround(graphicsDevice, potatoEffect, new PotatoTerrainMesh(graphicsDevice, RELIEF_CELLS, extent, holeRadius, Height), snow);

            //Planted where the desktop plants it: the same seed and the same count of spruce variants (the conifers are
            //the planting's first draw on its rng, so the kinds after them, one variant each here, cannot move a spruce),
            //on the ground as THIS grid draws it, so a foot sits on the drawn snow (the Moon's lesson)
            var scatter = new ForestScatter(ForestScatterRenderer.DEFAULT_SEED + seedOffset, terrain,
                ForestScatterRenderer.CONIFER_VARIANTS.Length, 1, 1, 1, 1, 1,
                (x, z) => TerrainMirror.OnGrid(Height, RELIEF_CELLS + 1, extent * 2f, x, z));

            PotatoShellMesh stem = backdrop.Own(new PotatoShellMesh(graphicsDevice, 0.5f, 0.4f, 0f, 1f, SPRUCE_SEGMENTS, closeTop: false, inside: false));
            PotatoShellMesh crown = backdrop.Own(new PotatoShellMesh(graphicsDevice, 1f, SPRUCE_TIP, 0f, 1f, SPRUCE_SEGMENTS, closeTop: true, inside: false));

            int count = 0;
            foreach (ModelInstance[] variant in scatter.Conifers) count += variant.Length;
            var stems = new ModelInstance[count];
            var crowns = new ModelInstance[count];
            int at = 0;
            for (int v = 0; v < scatter.Conifers.Length; v++)
            {
                foreach (ModelInstance planted in scatter.Conifers[v])
                {
                    (Matrix stemWorld, Matrix crownWorld) = SpruceProxies(trees, ForestScatterRenderer.CONIFER_VARIANTS[v], planted.World);
                    stems[at] = new ModelInstance(stemWorld, OPEN);
                    crowns[at++] = new ModelInstance(crownWorld, OPEN);
                }
            }

            //The crown's colour is the needles' with a share of the snow the desktop lays along the whorls' tops
            Vector3 needles = Vector3.Lerp(trees.ConiferColor.ToVector3(), trees.CrownSnowColor.ToVector3(), trees.CrownSnow * SPRUCE_SNOW_SHARE);
            backdrop.AddPiece(graphicsDevice, potatoEffect, stem, stems, trees.TrunkColor.ToVector3(), null, "stems");
            backdrop.AddPiece(graphicsDevice, potatoEffect, crown, crowns, needles, null, "spruces");

            //The far stand (#1044, #963's AuroraFarStandConfig): spires on the hills from the planted wood's edge out to the
            //stand's outer reach, over a coarse ring of the same snow past the near grid. On the desktop thousands of
            //spruces in tiers; here a cone each, the needles' dark with a little snow, a silhouette against the curtains
            AuroraFarStandConfig far = auroraConfig.FarStand;
            backdrop.AddGround(graphicsDevice, potatoEffect,
                new PotatoTerrainMesh(graphicsDevice, AURORA_RING_CELLS, far.OuterRadius + AURORA_EXTENT_MARGIN, extent - AURORA_RING_OVERLAP,
                    (x, z) => Height(x, z) - AURORA_RING_SINK), snow);
            var spires = new List<ModelInstance>(AURORA_FAR_SPIRES);
            var spireRng = new Random(9631 + seedOffset);
            float inner = MathF.Max(far.InnerRadius, trees.MaxRadius * 0.85f);
            for (int i = 0; i < AURORA_FAR_SPIRES; i++)
            {
                //Evenly over the ring's area, so the far hills are as thick as the near
                float r = MathF.Sqrt(MathHelper.Lerp(inner * inner, far.OuterRadius * far.OuterRadius, (float)spireRng.NextDouble()));
                float a = (float)spireRng.NextDouble() * MathHelper.TwoPi;
                float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
                float scale = MathHelper.Lerp(far.MinScale, far.MaxScale, (float)spireRng.NextDouble());
                float y = r < extent ? TerrainMirror.OnGrid(Height, RELIEF_CELLS + 1, extent * 2f, x, z) : Height(x, z) - AURORA_RING_SINK;
                spires.Add(new ModelInstance(Matrix.CreateScale(far.Radius * scale, far.Height * scale, far.Radius * scale) * Matrix.CreateTranslation(x, y - 0.5f, z), OPEN));
            }
            Vector3 farNeedles = Vector3.Lerp(far.Needles.ToVector3(), far.Snow.ToVector3(), FAR_SPIRE_SNOW);
            PotatoShellMesh spire = backdrop.Own(new PotatoShellMesh(graphicsDevice, 1f, SPRUCE_TIP, 0f, 1f, FAR_SPIRE_SEGMENTS, closeTop: true, inside: false));
            backdrop.AddPiece(graphicsDevice, potatoEffect, spire, spires.ToArray(), farNeedles, null, "far stand");

            return backdrop;
        }

        /// <summary>
        /// A spruce of the Potato stand (#829) as its two proxies in world space: the stem, a unit column (radius 0.5 at
        /// the foot, 1 tall) scaled to the variant's trunk, and the crown, a unit cone (radius 1 at the skirt, the tip at
        /// y 1) scaled to the variant's crown and stood on the stem's top - the proportions <see cref="ForestScatterRenderer"/>
        /// builds the variant's <see cref="TreeMesh"/> with, so a stand of cones is the desktop's stand in silhouette.
        /// </summary>
        /// <param name="world">The planted instance's world, the planting's scale and lean included.</param>
        public static (Matrix Stem, Matrix Crown) SpruceProxies(ForestTreeConfig trees, ForestScatterRenderer.SpruceVariant variant, Matrix world)
        {
            float trunkHeight = trees.ConiferTrunkHeight * variant.Height * (variant.Stand ? trees.ConiferStandTrunk : 1f);
            float trunkRadius = trees.TrunkBaseRadius * variant.Width;
            float crownRadius = trees.ConiferCrownRadius * variant.Width;
            float crownHeight = trees.ConiferCrownHeight * variant.Height;
            Matrix stem = Matrix.CreateScale(trunkRadius * 2f, trunkHeight, trunkRadius * 2f) * world;
            Matrix crown = Matrix.CreateScale(crownRadius, crownHeight, crownRadius) * Matrix.CreateTranslation(0f, trunkHeight, 0f) * world;
            return (stem, crown);
        }
    }
}
