using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What of the cavern is solid</b> (#1344, <see cref="SceneSolids"/>): the hall's shell, the lake's bed where it
    /// stands out of the water, the columns with the longest stalactites and stalagmites, and the crystals, all as
    /// triangles, built off the frame from the hall as it was placed (<see cref="CavernChamber"/>).
    /// <para>
    /// <b>The shell is the picture's own surface on fewer points</b>: the equi-angular cube map
    /// <see cref="CavernGeometry"/> draws, at <see cref="SHELL_CELLS"/> a face, which is every other vertex of the fine
    /// mesh, so each of the collider's points is a point High and Ultra draw. Between them the fine mesh carries crags
    /// the collider does not (two to three units deep at most); a ball meets the wall 160 units and more away and slides
    /// down it, so the difference is under what a ball there shows. Cells wholly under <see cref="SHELL_UNDER_WATER"/>
    /// are left out.
    /// </para>
    /// <para>
    /// <b>The bed is solid only where it is dry</b>: beaches, the shore's rubble and the islands' crowns. The lake is
    /// not geometry on the desktop path but a look painted on the bed's own pixels, so a ball lying on the bed under it
    /// would be drawn dry in front of the water; under the surface there is no collider, and a ball that goes into the
    /// lake splashes and sinks to the kill plane (<see cref="SceneWater"/>). Its points are the fine drawn bed's: asked first at
    /// <see cref="BED_CELLS"/> a side, where nine cells in ten are lake and are left at that, and a cell that may stand
    /// out of the water cut to the fine mesh's own points (<see cref="SHORE_CUTS"/>); the cells round an island are
    /// cut finer still (<see cref="ISLAND_CUTS"/>), since the drawn ones are.
    /// </para>
    /// <para>
    /// <b>The formations are the Potato path's own mesh</b> (<see cref="CavernGeometry.Detail.Potato"/>): every column,
    /// and the fifty longest stalactites and stalagmites, on few facets but on the surfaces every tier draws. The rest
    /// (some seven hundred thin stalactites) are left out; the vault is within a few units behind them. The crystals are
    /// their own prisms exactly.
    /// </para>
    /// </summary>
    internal static class CavernSolids
    {
        /// <summary>Cells along a face of the shell's cube map: half the fine mesh's 176, so the points coincide.</summary>
        public const int SHELL_CELLS = 88;

        /// <summary>Cells along a side of the grid the bed is first asked on: half the fine mesh's 300. Most of them are
        /// lake and are asked no further.</summary>
        public const int BED_CELLS = 150;

        /// <summary>How many times each way a cell that may stand out of the water is cut: to the fine mesh's own points,
        /// since a beach's rubble stands up to 1.5 over a facet laid across every other one of them.</summary>
        public const int SHORE_CUTS = 2;

        /// <summary>How many times each way a bed cell round an island is cut: to a unit, half the fine mesh's cell and
        /// on its points. The drawn mesh cuts its own finer still (0.4), for the light on an island's lumps; at three
        /// cuts the collider lay 1.1 under the fine mesh's points on an island's flank.</summary>
        public const int ISLAND_CUTS = 4;

        /// <summary>
        /// How far under the water a cell's highest corner may be and the cell still be asked finer, in world units: what
        /// the bed can rise between two corners four units apart on its steepest shore, so no dry ground is missed for
        /// lying between them.
        /// </summary>
        public const float SHORE_MARGIN = 8f;

        /// <summary>
        /// How far under the lake's surface the shell's collider ends, in world units: where the hosts' kill plane takes a
        /// ball (the surface is at -34, the plane at -42), so a ball slides down the wall until it is gone.
        /// </summary>
        public const float SHELL_UNDER_WATER = 8f;

        /// <summary>How far under the lake's surface a point of the bed may be and still belong to a dry cell's collider:
        /// a ball's radius and a little, so the water's edge holds a ball that is half in it and nothing deeper.</summary>
        public const float BED_UNDER_WATER = 0.6f;

        /// <summary>How far past the wall at the waterline the bed's collider runs, in world units: under the shell's foot
        /// and no further, since the shell stops everything short of what lies behind it (the drawn bed runs on thirty).</summary>
        public const float BED_PAST_WALL = 8f;

        /// <summary>The hall's outline. Costly (tens of thousands of shell and bed samples): call it off the frame.</summary>
        public static SceneSolids Build(CavernChamber chamber) => Build(chamber, SHELL_CELLS, BED_CELLS, out _);

        //The parts' triangle counts are for the probe that chose the two grids
        internal static SceneSolids Build(CavernChamber chamber, int shellCells, int bedCells,
            out (int Shell, int Bed, int Formations, int Crystals) parts)
        {
            SolidSurface surface = new();
            AddShell(chamber, surface, shellCells);
            int shell = surface.Count;
            AddBed(chamber, surface, bedCells);
            int bed = surface.Count - shell;
            AddDrawn(surface, CavernGeometry.BuildFormations(chamber, CavernGeometry.Detail.Potato));
            int formations = surface.Count - shell - bed;
            for (int c = 0; c < chamber.Clusters.Count; c++)
                AddDrawn(surface, CavernGeometry.BuildClusterPlain(chamber.Clusters[c], c));

            parts = (shell, bed, formations, surface.Count - shell - bed - formations);
            return new SceneSolids(null, float.PositiveInfinity, null, null, surface.Points);
        }

        //A drawn mesh's triangles in its own index order: the procedural meshes are wound clockwise seen from outside,
        //which is the side a collider's triangle is solid on
        private static void AddDrawn(SolidSurface surface, (VertexPositionNormalTexture[] Vertices, int[] Indices) mesh)
        {
            for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
                surface.AsDrawn(mesh.Vertices[mesh.Indices[i]].Position, mesh.Vertices[mesh.Indices[i + 1]].Position,
                    mesh.Vertices[mesh.Indices[i + 2]].Position);
        }

        private static void AddShell(CavernChamber chamber, SolidSurface surface, int n)
        {
            int side = n + 1;
            float deepest = chamber.WaterY - SHELL_UNDER_WATER;
            Vector3[] face = new Vector3[side * side];

            foreach ((Vector3 axisOut, Vector3 right, Vector3 up) in CavernGeometry.FACES)
            {
                //CavernGeometry.AddShell's own map, so a point here is a point there
                Parallel.For(0, side, j =>
                {
                    float b = MathF.Tan((j / (float)n * 2f - 1f) * MathHelper.PiOver4);
                    for (int i = 0; i < side; i++)
                    {
                        float a = MathF.Tan((i / (float)n * 2f - 1f) * MathHelper.PiOver4);
                        face[j * side + i] = chamber.ShellPoint(Vector3.Normalize(axisOut + right * a + up * b));
                    }
                });

                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p00 = face[j * side + i], p10 = face[j * side + i + 1];
                        Vector3 p01 = face[(j + 1) * side + i], p11 = face[(j + 1) * side + i + 1];
                        if (p00.Y < deepest && p10.Y < deepest && p01.Y < deepest && p11.Y < deepest) continue;

                        //Met from within the hall, which is star-shaped round its centre
                        surface.Facing(p00, p10, p11, chamber.Centre);
                        surface.Facing(p00, p11, p01, chamber.Centre);
                    }
            }
        }

        private static void AddBed(CavernChamber chamber, SolidSurface surface, int n)
        {
            float extent = CavernGeometry.BedExtent(chamber);
            int side = n + 1;
            float cell = 2f * extent / n;
            float dry = chamber.WaterY - BED_UNDER_WATER;

            //A point of the bed under the water or out past the shell's foot is no part of a collider: sunk to where
            //`dry` refuses it
            float[] heights = new float[side * side];
            Parallel.For(0, side, j =>
            {
                for (int i = 0; i < side; i++) heights[j * side + i] = BedHeight(chamber, -extent + i * cell, -extent + j * cell);
            });

            //The cells that may reach out of the water, and how finely each is to be asked: an island's by the island,
            //a shore's by how near the water its corners come. The rest is lake
            List<(int I, int J, int Cuts)> cut = new();
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int v = j * side + i;
                    bool island = false;
                    Vector2 centre = new(-extent + (i + 0.5f) * cell, -extent + (j + 0.5f) * cell);
                    foreach (CavernOutcrop o in chamber.Outcrops)
                        if (Vector2.Distance(centre, o.Centre) < o.Radius * 1.9f + cell) { island = true; break; }

                    float highest = MathF.Max(MathF.Max(heights[v], heights[v + 1]), MathF.Max(heights[v + side], heights[v + side + 1]));
                    if (island) cut.Add((i, j, ISLAND_CUTS));
                    else if (highest >= dry - SHORE_MARGIN) cut.Add((i, j, SHORE_CUTS));
                }

            if (cut.Count == 0) return;

            //Each cut cell off the bed itself. Where an island's cell meets a shore's the two surfaces differ along the
            //shared edge by what the bed does between their points: a step a ball's radius hides, where the drawn mesh
            //has to shut the crack
            Vector3[][] patches = new Vector3[cut.Count][];
            Parallel.For(0, cut.Count, c =>
            {
                (int i, int j, int k) = cut[c];
                float step = cell / k;
                Vector3[] patch = new Vector3[(k + 1) * (k + 1)];
                for (int b = 0; b <= k; b++)
                    for (int a = 0; a <= k; a++)
                    {
                        float x = -extent + (i * k + a) * step, z = -extent + (j * k + b) * step;
                        patch[b * (k + 1) + a] = new Vector3(x, BedHeight(chamber, x, z), z);
                    }
                patches[c] = patch;
            });

            for (int c = 0; c < patches.Length; c++)
            {
                Vector3[] patch = patches[c];
                int k = cut[c].Cuts;

                for (int b = 0; b < k; b++)
                    for (int a = 0; a < k; a++)
                    {
                        int v = b * (k + 1) + a;
                        Quad(surface, patch[v], patch[v + 1], patch[v + k + 1], patch[v + k + 2], dry);
                    }
            }
        }

        //The bed's height inside the hall, and far under everything past the shell's foot
        private static float BedHeight(CavernChamber chamber, float x, float z)
        {
            float wall = chamber.WallAtWater(x, z) + BED_PAST_WALL;
            return x * x + z * z < wall * wall ? chamber.FloorHeight(x, z) : float.MinValue;
        }

        //One cell of the bed as two triangles met from above, unless all of it is under the water
        private static void Quad(SolidSurface surface, Vector3 p00, Vector3 p10, Vector3 p01, Vector3 p11, float dry)
        {
            if (p00.Y < dry && p10.Y < dry && p01.Y < dry && p11.Y < dry) return;

            //A cell that straddles the shell's foot would hang a wall of its own down from the last point inside
            if (p00.Y == float.MinValue || p10.Y == float.MinValue || p01.Y == float.MinValue || p11.Y == float.MinValue) return;

            Vector3 above = p00 + Vector3.UnitY * 100f;
            surface.Facing(p00, p10, p11, above);
            surface.Facing(p00, p11, p01, above);
        }
    }
}
