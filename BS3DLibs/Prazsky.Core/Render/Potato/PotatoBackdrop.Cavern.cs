using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    //The cavern on the Potato path (#1315): the factory For calls (Cavern) and what only it uses.
    //The class, its draw and what two scenes share are in PotatoBackdrop.cs.
    public sealed partial class PotatoBackdrop
    {
        /// <summary>
        /// The cavern (#829, rebuilt with the desktop's in #958): the same hall, from the same <see cref="CavernChamber"/> on
        /// the launch's seed, at <see cref="CavernGeometry.Detail.Potato"/>: the shell and the lake's bed as one coarse mesh in
        /// the rock's colour, the lake as a plane with a little of its glow, the columns and the longest stalactites in the
        /// calcite's, every crystal cluster's prisms as faceted solids lit face by face and glowing the cluster's colour, and
        /// the glowworms as specks. No mirror and no shafts: those are the desktop's pixels.
        /// </summary>
        private static PotatoBackdrop Cavern(GraphicsDevice graphicsDevice, Effect potatoEffect, int seedOffset)
        {
            var config = new CavernSceneConfig();
            var chamber = new CavernChamber(config, seedOffset);
            CavernGeometry.Detail detail = CavernGeometry.Detail.Potato;

            var backdrop = new PotatoBackdrop(graphicsDevice) { _builtChamber = chamber };
            var one = new[] { new ModelInstance(Matrix.Identity, OPEN) };

            //The rock in its tones (#1044): Cavern.fx's RockAlbedo at the vertex as a share along one ramp, from wet stone by
            //the lake, dark and carrying its teal (the desktop lights the walls from the water; this path's rig cannot),
            //through the dry rock, to the flowstone's pale sheets down the steep walls, crossed at the vertex
            (VertexPositionNormalTexture[] rockVertices, int[] rockIndices) = CavernGeometry.BuildRock(chamber, detail);
            Vector3 rock = config.Rock.RockColor.ToVector3(), glow = config.Water.GlowColor.ToVector3();
            Vector3 wetRock = Vector3.Lerp(rock * CAVERN_WET_DARK, glow * 2f, CAVERN_WET_TEAL);
            Vector3 flowstone = config.Rock.CalciteColor.ToVector3() * CAVERN_FLOWSTONE;
            for (int k = 0; k < rockVertices.Length; k++)
                rockVertices[k].TextureCoordinate = new Vector2(CavernRockShare(rockVertices[k], chamber.WaterY), 0f);
            backdrop.AddBlended(graphicsDevice, potatoEffect, backdrop.Own(new CavernProceduralMesh(graphicsDevice, rockVertices, rockIndices)),
                wetRock, flowstone, new Vector2(0f, 1f), "hall", atVertex: true);

            float reach = 0f;
            for (int k = 0; k < 72; k++)
            {
                float bearing = k * MathHelper.TwoPi / 72f;
                reach = MathF.Max(reach, chamber.WallAtWater(MathF.Cos(bearing), MathF.Sin(bearing)));
            }
            float water = chamber.WaterY;
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new PotatoTerrainMesh(graphicsDevice, 2, reach + 30f, 0f, (x, z) => water)),
                one, config.Water.DeepColor.ToVector3(), config.Water.GlowColor.ToVector3() * 0.5f, "lake");

            (VertexPositionNormalTexture[] formationVertices, int[] formationIndices) = CavernGeometry.BuildFormations(chamber, detail);
            backdrop.AddPiece(graphicsDevice, potatoEffect, backdrop.Own(new CavernProceduralMesh(graphicsDevice, formationVertices, formationIndices)),
                one, config.Rock.CalciteColor.ToVector3() * 0.3f, null, "formations");

            //A cluster's prisms as one mesh, a crystal its own light (#1044, the owner: "vypadají jenom jako placaté obrysy,
            //jako by neměly žádný tvar"). The light differs face by face: each facet's share (CrystalFacetShare) runs from the
            //cluster's colour deep and dark on a face turned from the light to its colour paled towards white on one turned to
            //it and on the tips, and the glow is scaled by it, so the prisms read as faceted solids. One colour and one glow over
            //every face, as before, made each cluster a flat cut-out
            for (int k = 0; k < chamber.Clusters.Count; k++)
            {
                CavernCluster cluster = chamber.Clusters[k];
                Vector3 colour = Vector3.Lerp(config.Crystals.ColorA.ToVector3(), config.Crystals.ColorB.ToVector3(), cluster.Hue);
                (VertexPositionNormalTexture[] v, int[] i) = CavernGeometry.BuildClusterPlain(cluster, k);
                for (int n = 0; n < v.Length; n++) v[n].TextureCoordinate = new Vector2(CrystalFacetShare(v[n], cluster), 0f);
                backdrop.AddBlended(graphicsDevice, potatoEffect, backdrop.Own(new CavernProceduralMesh(graphicsDevice, v, i)),
                    colour * CRYSTAL_DARK, Vector3.Clamp(Vector3.Lerp(colour, Vector3.One, CRYSTAL_PALE) * CRYSTAL_BRIGHT, Vector3.Zero, Vector3.One),
                    new Vector2(0f, 1f), $"crystals {k}", atVertex: true, glow: new Vector3(CRYSTAL_GLOW));
            }

            //The glowworms (#1044): the desktop's constellation on the vault, its own quads (#507), a pixel and a half wide
            (CavernGlowwormVertex[] worms, int[] wormIndices) = CavernGeometry.BuildGlowworms(chamber);
            backdrop._specks = PotatoSpecks.Create(graphicsDevice, potatoEffect, worms, wormIndices,
                config.Air.GlowwormColor.ToVector3(), CavernBackdrop.GLOWWORM_PIXELS, config.Rock.FogDensity);
            if (backdrop._specks != null)
            {
                backdrop._owned.Add(backdrop._specks);
                backdrop.VertexCount += worms.Length;
                backdrop._census.Add($"glowworms {chamber.Glowworms.Count}");
            }

            //The clusters' light (#1044): the desktop lights its rock with all twelve per pixel and the arena with the four
            //nearest through the scene lights; here those four, at the vertex, on the hall, the island and the balls alike
            int[] nearest = CavernLampOrder(chamber);
            backdrop.Lamps = (time, position, colour, range, max) => CavernLamps(config, chamber, nearest, time, position, colour, range, max);

            return backdrop;
        }

        //The cavern's rock ramp: how dark the wet stone is against the dry and how far towards the lake's teal, and the
        //flowstone's share of the calcite (Cavern.fx's 0.30 + 0.30 streak, at its middle); where on the ramp the dry rock
        //stands, and how much of it the mottle and a recess move
        private const float CAVERN_WET_DARK = 0.5f, CAVERN_WET_TEAL = 0.3f, CAVERN_FLOWSTONE = 0.45f;
        private const float CAVERN_DRY_SHARE = 0.35f, CAVERN_MOTTLE_SHARE = 0.15f;

        /// <summary>
        /// Where a vertex of the cavern's rock stands on the ramp from wet stone (0) through the dry rock
        /// (<see cref="CAVERN_DRY_SHARE"/>) to the flowstone (1): <c>Cavern.fx</c>'s <c>RockAlbedo</c> - the paler sheets
        /// down the steep walls in patches, the mottle, the bed a little paler - with the recess the mesh carries in its
        /// texture's x darkening it and the wet band within 7 units of the water. The share is handed to the pixel through
        /// the inverse of its smoothstep, so the ramp is linear in it.
        /// </summary>
        private static float CavernRockShare(VertexPositionNormalTexture vertex, float waterY)
        {
            Vector3 p = vertex.Position;
            float occlusion = vertex.TextureCoordinate.X, floor = vertex.TextureCoordinate.Y;
            float steep = 1f - MathF.Abs(vertex.Normal.Y);
            float sheet = ShaderMath.SmoothStep(0.05f, 0.35f, CavernNoise.Fbm(p * new Vector3(0.022f, 0.006f, 0.022f) + new Vector3(3f), 2))
                * ShaderMath.SmoothStep(0.35f, 0.8f, steep) * (1f - floor);
            float mottle = MathHelper.Clamp(CavernNoise.Fbm(p * 0.035f + new Vector3(17f), 2) + 0.5f, 0f, 1f) - 0.5f;

            float share = CAVERN_DRY_SHARE + (1f - CAVERN_DRY_SHARE) * sheet + CAVERN_MOTTLE_SHARE * mottle + 0.15f * floor;
            share *= MathHelper.Lerp(0.5f, 1f, occlusion);
            float wet = 1f - ShaderMath.SmoothStep(0f, 7f, p.Y - waterY);
            share *= 1f - wet;

            //smoothstep(0, 1, s) = share, solved for s
            share = MathHelper.Clamp(share, 0f, 1f);
            return 0.5f - MathF.Sin(MathF.Asin(1f - 2f * share) / 3f);
        }

        //A crystal's facets: its colour on a face turned from the light (a share of 0), its colour paled towards white on one
        //turned to it (1), the glow they both carry, and the light's direction (from over the cluster and a little behind the
        //play view, so the faces the lens sees most are split between lit and dark); a facet's share at the foot of a cluster
        //against its tips
        private const float CRYSTAL_DARK = 0.16f, CRYSTAL_PALE = 0.1f, CRYSTAL_BRIGHT = 0.85f, CRYSTAL_GLOW = 0.7f;
        private static readonly Vector3 CRYSTAL_LIGHT = Vector3.Normalize(new Vector3(-0.35f, 0.8f, 0.45f));
        private const float CRYSTAL_FOOT = 0.55f, CRYSTAL_TIP = 1.15f;

        /// <summary>
        /// How much of a crystal facet's light a vertex of the Potato cavern's prisms carries (#1044): its face's normal against
        /// <see cref="CRYSTAL_LIGHT"/>, wrapped so no face goes black, times its height up the cluster (dimmer at the foot,
        /// brighter at the tips, a crystal lit from within its points), through the inverse of the ramp's smoothstep.
        /// </summary>
        private static float CrystalFacetShare(VertexPositionNormalTexture vertex, CavernCluster cluster)
        {
            float facing = 0.1f + 0.9f * MathHelper.Clamp(0.5f + 0.5f * Vector3.Dot(vertex.Normal, CRYSTAL_LIGHT), 0f, 1f);
            float up = MathHelper.Clamp(Vector3.Dot(vertex.Position - cluster.Base, cluster.Up) / MathF.Max(6f * cluster.Size, 0.1f), 0f, 1f);
            float share = MathHelper.Clamp(facing * MathHelper.Lerp(CRYSTAL_FOOT, CRYSTAL_TIP, up), 0f, 1f);
            return 0.5f - MathF.Sin(MathF.Asin(1f - 2f * share) / 3f);
        }

        //The clusters by their distance from the arena's axis, nearest first: the order the lamps take their slots in
        private static int[] CavernLampOrder(CavernChamber chamber)
        {
            var order = new int[chamber.Clusters.Count];
            var distance = new float[order.Length];
            for (int k = 0; k < order.Length; k++)
            {
                Vector3 at = chamber.Clusters[k].LightPosition;
                order[k] = k;
                distance[k] = MathF.Sqrt(at.X * at.X + at.Z * at.Z);
            }
            Array.Sort(distance, order);
            return order;
        }

        /// <summary>
        /// The cavern's lamps at <paramref name="time"/> (#1044, <see cref="Lamps"/>): the desktop's arena lights to the figure
        /// (<c>CavernBackdrop.ArenaLights</c>), the clusters within <see cref="CavernBackdrop.ARENA_LIGHT_REACH"/> of the axis,
        /// four at most, in their own colour on their prisms' breath, reaching the island. Here they light the hall round
        /// them as well, at the vertex. ⚠ A lamp is about 0.15 ms at native on Grotto (level 46 until #1278), every vertex of every draw (the
        /// cluster's balls the most): the three nearest of the other clusters as the desktop's wall lights cost 0.45 more.
        /// </summary>
        private static int CavernLamps(CavernSceneConfig config, CavernChamber chamber, int[] nearest, float time,
            Vector3[] position, Vector3[] colour, float[] range, int max)
        {
            CavernCrystalConfig crystals = config.Crystals;
            if (crystals.ArenaLight <= 0f) return 0;
            max = Math.Min(max, CAVERN_ARENA_LAMPS);
            int count = 0;
            for (int n = 0; n < nearest.Length && count < max; n++)
            {
                int k = nearest[n];
                CavernCluster cluster = chamber.Clusters[k];
                Vector3 at = cluster.LightPosition;
                float distance = MathF.Sqrt(at.X * at.X + at.Z * at.Z);
                if (distance > CavernBackdrop.ARENA_LIGHT_REACH) break;
                position[count] = at;
                colour[count] = CavernBackdrop.ClusterColorOf(crystals, cluster)
                    * (crystals.ArenaLight * CavernBackdrop.ARENA_LIGHT_STRENGTH * CavernBackdrop.ClusterPulse(crystals, cluster, k, time));
                range[count] = distance * 1.6f + 20f;
                count++;
            }
            return count;
        }

        //The desktop's arena lights, four at most (CavernBackdrop.ArenaLights' own cap)
        private const int CAVERN_ARENA_LAMPS = 4;
    }
}
