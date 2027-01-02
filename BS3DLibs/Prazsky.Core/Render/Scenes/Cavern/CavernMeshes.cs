using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The cavern's geometry as vertex arrays (#958), built off a <see cref="CavernChamber"/> with no device: the rock (the
    /// shell's cube sphere and the lake's bed in one mesh), the formations (stalactites, stalagmites and columns), the
    /// crystals, the glowworms and the light shafts. The desktop's backdrop wraps them in buffers (<see cref="CavernMeshes"/>),
    /// the Potato path draws the rock and the crystals at its own detail. Winding: every triangle is wound so its front
    /// faces the side its normal shows, by the rule <see cref="MeshBuilder"/> states (the front face's
    /// <c>(b - a) × (c - a)</c> points away from the eye), judged per triangle against the normal it is meant to show.
    /// </summary>
    public static class CavernGeometry
    {
        /// <summary>The detail one tier asks for: the shell's cells along a cube face's edge, the bed's cells across, and
        /// the facets round a formation.</summary>
        public readonly struct Detail
        {
            public readonly int ShellCells, FloorCells, Around, MaxHanging, ColumnRings, IslandSubdivision;
            public readonly float ShortestHanging;

            /// <summary>Whether the formations are sculpted (<see cref="CavernDripstone"/>, #1460) or the plain lathes of
            /// <see cref="BuildFormations"/>. <see cref="Around"/> is the ring their ends are seated by either way.</summary>
            public readonly bool Dripstone;

            public Detail(int shellCells, int floorCells, int around, float shortestHanging, int maxHanging, int columnRings, int islandSubdivision, bool dripstone = false)
            {
                ShellCells = shellCells;
                FloorCells = floorCells;
                Around = around;
                ShortestHanging = shortestHanging;
                MaxHanging = maxHanging;
                ColumnRings = columnRings;
                IslandSubdivision = islandSubdivision;
                Dripstone = dripstone;
            }

            /// <summary>High and Ultra's (<see cref="SceneRenderer.FineMeshes"/>).</summary>
            public static Detail Fine => new(176, 300, 14, 0f, int.MaxValue, 140, 5, dripstone: true);

            /// <summary>Low and Medium's: the same hall on fewer vertices, and the smallest stalactites and stalagmites left out.</summary>
            public static Detail Coarse => new(104, 180, 9, 8f, int.MaxValue, 80, 3);

            /// <summary>The Raspberry Pi's: the hall's shape, its columns and its longest stalactites.</summary>
            public static Detail Potato => new(18, 40, 6, 22f, 50, 14, 1);
        }

        private static void AddTriangle(List<int> indices, IList<Vector3> positions, int a, int b, int c, Vector3 shown)
        {
            Vector3 cross = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            if (Vector3.Dot(cross, shown) > 0f) (b, c) = (c, b);
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        #region The rock

        /// <summary>
        /// The shell and the lake's bed as one mesh. Texture coordinate X is the vertex's occlusion (1 open, towards 0 in a
        /// recess), Y is 0 on the shell and 1 on the bed.
        /// </summary>
        public static (VertexPositionNormalTexture[] Vertices, int[] Indices) BuildRock(CavernChamber chamber, Detail detail)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            var indices = new List<int>();
            AddShell(chamber, detail.ShellCells, vertices, indices);
            AddFloor(chamber, detail, vertices, indices);
            return (vertices.ToArray(), indices.ToArray());
        }

        //The cube's faces as (out, right, up), the bottom left out: straight down from the centre the shell stands sixty units
        //under the bed, which covers it from every lens inside the hall
        internal static readonly (Vector3 Out, Vector3 Right, Vector3 Up)[] FACES =
        {
            (Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY),
            (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY),
            (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
            (-Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY),
            (Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ),
        };

        /// <summary>Where grid line <paramref name="i"/> of <paramref name="n"/> cells runs on a cube face's plane, -1 to 1: the
        /// equi-angular cube map, cells of nearly equal angle across the face, where a plain cube's corners crowd.</summary>
        internal static float ShellCoordinate(int i, int n) => MathF.Tan((i / (float)n * 2f - 1f) * MathHelper.PiOver4);

        /// <summary>The unit direction from the hall's centre to vertex (<paramref name="i"/>, <paramref name="j"/>) of one
        /// face of the drawn shell.</summary>
        internal static Vector3 ShellDirection(int face, int i, int j, int n)
        {
            (Vector3 axisOut, Vector3 right, Vector3 up) = FACES[face];
            return Vector3.Normalize(axisOut + right * ShellCoordinate(i, n) + up * ShellCoordinate(j, n));
        }

        private static void AddShell(CavernChamber chamber, int n, List<VertexPositionNormalTexture> vertices, List<int> indices)
        {
            int side = n + 1;
            float deepest = chamber.WaterY - 46f;
            for (int f = 0; f < FACES.Length; f++)
            {
                int cubeFace = f;
                var face = new VertexPositionNormalTexture[side * side];
                Parallel.For(0, side, j =>
                {
                    for (int i = 0; i < side; i++)
                    {
                        Vector3 u = ShellDirection(cubeFace, i, j, n);
                        float radius = chamber.ShellRadius(u, out float medium);
                        Vector3 position = chamber.Centre + u * radius;
                        Vector3 normal = chamber.ShellNormal(u);
                        //A recess is darker: the relief's own lumps below the medium surface, and the passages' mouths
                        float recess = MathF.Max(0f, (radius - medium) / medium);
                        float occlusion = Math.Clamp(1f - 14f * recess, 0.35f, 1f);
                        face[j * side + i] = new VertexPositionNormalTexture(position, normal, new Vector2(occlusion, 0f));
                    }
                });

                int first = vertices.Count;
                vertices.AddRange(face);
                var positions = new Vector3[face.Length];
                for (int k = 0; k < face.Length; k++) positions[k] = face[k].Position;
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        int v00 = j * side + i, v10 = v00 + 1, v01 = v00 + side, v11 = v01 + 1;
                        if (positions[v00].Y < deepest && positions[v10].Y < deepest && positions[v01].Y < deepest && positions[v11].Y < deepest) continue;
                        //Shown towards the centre, where every lens is
                        Vector3 shown = chamber.Centre - positions[v00];
                        AddTriangleOffset(indices, positions, first, v00, v10, v11, shown);
                        AddTriangleOffset(indices, positions, first, v00, v11, v01, shown);
                    }
            }
        }

        private static void AddTriangleOffset(List<int> indices, Vector3[] positions, int first, int a, int b, int c, Vector3 shown)
        {
            Vector3 cross = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            if (Vector3.Dot(cross, shown) > 0f) (b, c) = (c, b);
            indices.Add(first + a);
            indices.Add(first + b);
            indices.Add(first + c);
        }

        //One vertex of the bed at (x, z): its height, its normal by central differences over `e`, and its occlusion (a hollow
        //of the bed is darker, and so is the foot of the wall)
        private static VertexPositionNormalTexture FloorVertex(CavernChamber chamber, float x, float z, float e, float hollowReach)
        {
            float h = chamber.FloorHeight(x, z);
            float hx = chamber.FloorHeight(x + e, z) - chamber.FloorHeight(x - e, z);
            float hz = chamber.FloorHeight(x, z + e) - chamber.FloorHeight(x, z - e);
            Vector3 normal = Vector3.Normalize(new Vector3(-hx, 2f * e, -hz));
            float around = 0.25f * (chamber.FloorHeight(x + hollowReach, z) + chamber.FloorHeight(x - hollowReach, z)
                + chamber.FloorHeight(x, z + hollowReach) + chamber.FloorHeight(x, z - hollowReach));
            float hollow = Math.Clamp((around - h) * 0.25f, 0f, 0.5f);
            float wall = chamber.WallAtWater(x, z);
            float foot = ShaderMath.SmoothStep(wall - 14f, wall + 2f, MathF.Sqrt(x * x + z * z));
            float occlusion = Math.Clamp(1f - hollow - 0.45f * foot, 0.3f, 1f);
            return new VertexPositionNormalTexture(new Vector3(x, h, z), normal, new Vector2(occlusion, 1f));
        }

        private static VertexPositionNormalTexture Lerp(VertexPositionNormalTexture a, VertexPositionNormalTexture b, float t) =>
            new(Vector3.Lerp(a.Position, b.Position, t), Vector3.Normalize(Vector3.Lerp(a.Normal, b.Normal, t)),
                Vector2.Lerp(a.TextureCoordinate, b.TextureCoordinate, t));

        /// <summary>
        /// Half the side of the square the bed's grid covers: the hall's widest wall at the waterline and thirty units past
        /// it. The one copy: the collider's bed is gridded over the same square (<see cref="CavernSolids"/>), so its points
        /// fall on the drawn grid's.
        /// </summary>
        internal static float BedExtent(CavernChamber chamber)
        {
            float extent = 0f;
            for (int b = 0; b < 360; b++)
            {
                float bearing = b * MathHelper.TwoPi / 360f;
                extent = MathF.Max(extent, chamber.WallAtWater(MathF.Cos(bearing), MathF.Sin(bearing)));
            }
            return MathF.Min(extent + BED_PAST_WALL, 700f);
        }

        //How far past the wall at the waterline the bed is drawn: hidden behind the wall by then, but down a passage, whose
        //floor ends there
        private const float BED_PAST_WALL = 30f;

        /// <summary>Whether a vertex of the bed's grid at (<paramref name="x"/>, <paramref name="z"/>) is near enough to the
        /// hall to be drawn: a cell none of whose corners is, is left out.</summary>
        internal static bool BedKept(CavernChamber chamber, float x, float z)
        {
            float wall = chamber.WallAtWater(x, z);
            return x * x + z * z < (wall + BED_PAST_WALL) * (wall + BED_PAST_WALL);
        }

        /// <summary>Whether cell (<paramref name="i"/>, <paramref name="j"/>) of the bed's grid stands round a rock island, and
        /// so is subdivided on a detail that subdivides.</summary>
        internal static bool IslandCell(CavernChamber chamber, float extent, float cell, int i, int j)
        {
            Vector2 centre = new(-extent + (i + 0.5f) * cell, -extent + (j + 0.5f) * cell);
            foreach (CavernOutcrop o in chamber.Outcrops)
                if (Vector2.Distance(centre, o.Centre) < o.Radius * 1.9f + cell) return true;
            return false;
        }

        /// <summary>
        /// The lake's bed as a grid, and round every rock island its cells subdivided <see cref="Detail.IslandSubdivision"/>
        /// times each way: an island eight to seventeen units across on a grid three units a cell came out a faceted pyramid.
        /// Where a subdivided cell meets a plain one, its points along the shared edge lie on that edge's straight line, so the
        /// two meet without a crack; two subdivided cells compute their shared points from the same integer coordinates.
        /// </summary>
        private static void AddFloor(CavernChamber chamber, Detail detail, List<VertexPositionNormalTexture> vertices, List<int> indices)
        {
            int n = detail.FloorCells;
            float extent = BedExtent(chamber);

            int side = n + 1;
            float cell = 2f * extent / n;
            var grid = new VertexPositionNormalTexture[side * side];
            var keep = new bool[side * side];
            Parallel.For(0, side, j =>
            {
                float z = -extent + j * cell;
                for (int i = 0; i < side; i++)
                {
                    float x = -extent + i * cell;
                    keep[j * side + i] = BedKept(chamber, x, z);
                    grid[j * side + i] = FloorVertex(chamber, x, z, cell * 0.5f, 3f * cell);
                }
            });

            //Which cells round an island are subdivided
            int k = Math.Max(detail.IslandSubdivision, 1);
            var fine = new bool[n * n];
            if (k > 1)
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                        fine[j * n + i] = IslandCell(chamber, extent, cell, i, j);

            int first = vertices.Count;
            vertices.AddRange(grid);
            var positions = new Vector3[grid.Length];
            for (int v = 0; v < grid.Length; v++) positions[v] = grid[v].Position;
            var fineCells = new List<(int I, int J)>();
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int v00 = j * side + i, v10 = v00 + 1, v01 = v00 + side, v11 = v01 + 1;
                    if (!keep[v00] && !keep[v10] && !keep[v01] && !keep[v11]) continue;
                    if (fine[j * n + i]) { fineCells.Add((i, j)); continue; }
                    AddTriangleOffset(indices, positions, first, v00, v10, v11, Vector3.Up);
                    AddTriangleOffset(indices, positions, first, v00, v11, v01, Vector3.Up);
                }

            if (fineCells.Count == 0) return;

            //The subdivided cells, each (k + 1) x (k + 1) points: corners from the grid, an edge shared with a plain cell on
            //that edge's line, everything else off the bed itself
            int per = (k + 1) * (k + 1);
            var patch = new VertexPositionNormalTexture[fineCells.Count * per];
            float step = cell / k;
            Parallel.For(0, fineCells.Count, c =>
            {
                (int i, int j) = fineCells[c];
                bool Fine(int ci, int cj) => ci >= 0 && cj >= 0 && ci < n && cj < n && fine[cj * n + ci];
                VertexPositionNormalTexture c00 = grid[j * side + i], c10 = grid[j * side + i + 1];
                VertexPositionNormalTexture c01 = grid[(j + 1) * side + i], c11 = grid[(j + 1) * side + i + 1];
                for (int b = 0; b <= k; b++)
                    for (int a = 0; a <= k; a++)
                    {
                        float ta = a / (float)k, tb = b / (float)k;
                        VertexPositionNormalTexture v;
                        if ((a == 0 || a == k) && (b == 0 || b == k)) v = a == 0 ? (b == 0 ? c00 : c01) : (b == 0 ? c10 : c11);
                        else if (b == 0 && !Fine(i, j - 1)) v = Lerp(c00, c10, ta);
                        else if (b == k && !Fine(i, j + 1)) v = Lerp(c01, c11, ta);
                        else if (a == 0 && !Fine(i - 1, j)) v = Lerp(c00, c01, tb);
                        else if (a == k && !Fine(i + 1, j)) v = Lerp(c10, c11, tb);
                        else v = FloorVertex(chamber, -extent + (i * k + a) * step, -extent + (j * k + b) * step, step * 0.5f, 3f * cell);
                        patch[c * per + b * (k + 1) + a] = v;
                    }
            });

            int patchFirst = vertices.Count;
            vertices.AddRange(patch);
            var patchPositions = new Vector3[patch.Length];
            for (int v = 0; v < patch.Length; v++) patchPositions[v] = patch[v].Position;
            for (int c = 0; c < fineCells.Count; c++)
                for (int b = 0; b < k; b++)
                    for (int a = 0; a < k; a++)
                    {
                        int v00 = c * per + b * (k + 1) + a, v10 = v00 + 1, v01 = v00 + k + 1, v11 = v01 + 1;
                        AddTriangleOffset(indices, patchPositions, patchFirst, v00, v10, v11, Vector3.Up);
                        AddTriangleOffset(indices, patchPositions, patchFirst, v00, v11, v01, Vector3.Up);
                    }
        }

        #endregion

        #region The formations

        /// <summary>
        /// Every stalactite, stalagmite and column as one mesh, each displaced by world-space noise so no two are alike.
        /// Texture coordinate X is how far along the formation the vertex is (0 at the root, 1 at the tip; a column's
        /// waist is 0.5), Y is a per-formation roll; the normal is the surface's, outward. What carries an end on into the rock
        /// (<see cref="CavernHanging.Carry"/>, <see cref="CavernColumn.Carry"/>) is rings more past that end, at its X.
        /// </summary>
        public static (VertexPositionNormalTexture[] Vertices, int[] Indices) BuildFormations(CavernChamber chamber, Detail detail)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            var indices = new List<int>();
            int hanging = 0;
            foreach (CavernHanging s in chamber.Stalactites)
                if (Draws(detail, s, false, ref hanging)) AddCone(s, detail.Around, false, detail.ColumnRings, vertices, indices);
            foreach (CavernHanging s in chamber.Stalagmites)
                if (Draws(detail, s, true, ref hanging)) AddCone(s, detail.Around, true, detail.ColumnRings, vertices, indices);
            foreach (CavernColumn c in chamber.Columns) AddColumn(c, ColumnAround(detail), detail.ColumnRings, vertices, indices);
            return (vertices.ToArray(), indices.ToArray());
        }

        /// <summary>
        /// Whether a detail draws this stalactite or stalagmite, asked of all of them in their order, the stalactites first:
        /// <paramref name="taken"/> counts those long enough so far. By the length as rolled, never by how far its end is
        /// carried into the rock.
        /// </summary>
        internal static bool Draws(Detail detail, CavernHanging s, bool standing, ref int taken) =>
            s.Length >= (standing ? detail.ShortestHanging * 0.6f : detail.ShortestHanging) && taken++ < detail.MaxHanging;

        /// <summary>Facets round a column: a column is some three times a stalactite's girth and more.</summary>
        internal static int ColumnAround(Detail detail) => detail.Around * 3;

        /// <summary>
        /// One ring of a stalactite's or a stalagmite's body, <paramref name="t"/> of the way from its root (0) to its tip (1),
        /// into <paramref name="points"/>, one a facet. For the part carried on into the rock <paramref name="t"/> is 0 and
        /// <paramref name="carried"/> is how far on along <see cref="CavernHanging.CarryAt"/>'s way the ring stands, its plane
        /// across that way: the root's own girth, the drip rings and the lumps running on. What the mesh is built of and what
        /// <see cref="CavernChamber"/> seats the end by, in one copy.
        /// </summary>
        internal static void ConeRing(CavernHanging s, bool standing, float t, float carried, Span<Vector3> points)
        {
            Vector3 axis = s.Direction;
            Vector3 helper = MathF.Abs(axis.Y) < 0.9f ? Vector3.Up : Vector3.Right;
            Vector3 side = Vector3.Normalize(Vector3.Cross(axis, helper));
            Vector3 other = Vector3.Cross(axis, side);
            float straw = s.Shape == 2 ? 0.20f : 0.08f;
            float power = s.Shape == 1 ? 0.65f : standing ? 0.55f : 0.95f;

            float radius = s.Girth * MathF.Pow(1f - t, power);
            if (!standing && t > 1f - straw) radius = MathF.Max(radius, MathF.Min(0.22f, s.Girth * 0.3f));
            //A stalagmite's crown is rounded, a stack of plates, never a point
            if (standing) radius = MathF.Max(radius, s.Girth * MathF.Max(0.35f * MathF.Sqrt(MathF.Max(0f, 1f - t)), 0.12f));
            Vector3 centre = s.Root + axis * (t * s.Length);
            float along = t * s.Length - carried;
            if (carried > 0f)
            {
                centre = s.CarryAt(carried, out Vector3 way);
                //The ring's own two directions, by the turn that takes the way behind the root to the way here
                Vector3 bend = way - axis;
                side -= bend * (Vector3.Dot(side, way) / Vector3.Dot(bend, way));
                other -= bend * (Vector3.Dot(other, way) / Vector3.Dot(bend, way));
            }
            float ring = 1f + 0.10f * MathF.Sin(along * 0.85f + s.Seed) + 0.05f * MathF.Sin(along * 2.3f + s.Seed * 1.7f);
            for (int a = 0; a < points.Length; a++)
            {
                float angle = a * MathHelper.TwoPi / points.Length;
                Vector3 radial = side * MathF.Cos(angle) + other * MathF.Sin(angle);
                Vector3 p = centre + radial * (radius * ring);
                float lump = CavernNoise.Fbm(p * 0.45f + new Vector3(s.Seed, 0f, 0f), 2);
                p += radial * (radius * 0.28f * lump);
                points[a] = p;
            }
        }

        //A stalactite (hanging) or a stalagmite (standing) as a lathe round its own axis: a thick root, a taper, drip rings and
        //lumps, and for a stalactite the soda straw at its tip. Shapes: 0 a slender ringed cone, 1 a fat carrot, 2 a straw-tipped
        //needle. Displaced by world noise, so the same shape twice is two formations. An end carried on into the rock is rings
        //more before the first, spaced as the body's are or closer round a turn, and leaves every ring of the body where it was
        internal static void AddCone(CavernHanging s, int around, bool standing, int maxRings, List<VertexPositionNormalTexture> vertices, List<int> indices)
        {
            Vector3 axis = s.Direction;
            int bodyRings = Math.Clamp((int)(s.Length / 1.3f), Math.Min(5, maxRings), Math.Min(40, maxRings));
            float spacing = s.Length / bodyRings;
            //Three rings at the least round a turn, or it is a mitre
            if (s.TurnLength > 0f) spacing = MathF.Min(spacing, s.TurnLength / 3f);
            int carried = CarriedRings(s.Carry, spacing);
            int rings = carried + bodyRings;

            int first = vertices.Count;
            var positions = new List<Vector3>();
            Span<Vector3> points = stackalloc Vector3[around];
            for (int r = 0; r <= rings; r++)
            {
                ConeRing(s, standing, Math.Max(r - carried, 0) / (float)bodyRings, On(r), points);
                foreach (Vector3 p in points) positions.Add(p);
            }
            Vector3 tip = s.Root + axis * (s.Length + (standing ? s.Girth * 0.15f : 0.05f));
            positions.Add(tip);

            //How far on into the rock a ring of the carried part stands, and which way out of the body its point is
            float On(int r) => r < carried ? s.Carry * (carried - r) / carried : 0f;
            Vector3 Outward(Vector3 p, int r)
            {
                Vector3 centre = s.Root, along = axis;
                if (r < carried) centre = s.CarryAt(On(r), out along);
                Vector3 off = p - centre;
                return off - along * Vector3.Dot(off, along);
            }

            //Normals off the displaced rings: across the ring and along the axis
            for (int r = 0; r <= rings; r++)
                for (int a = 0; a < around; a++)
                {
                    Vector3 p = positions[r * around + a];
                    Vector3 next = positions[r * around + (a + 1) % around] - positions[r * around + (a + around - 1) % around];
                    Vector3 down = positions[Math.Min(r + 1, rings) * around + a] - positions[Math.Max(r - 1, 0) * around + a];
                    Vector3 normal = Vector3.Cross(next, down);
                    Vector3 outward = Outward(p, r);
                    if (Vector3.Dot(normal, outward) < 0f) normal = -normal;
                    if (normal.LengthSquared() < 1e-10f) normal = outward;
                    if (normal.LengthSquared() < 1e-10f) normal = axis;
                    vertices.Add(new VertexPositionNormalTexture(p, Vector3.Normalize(normal), new Vector2(Math.Max(r - carried, 0) / (float)bodyRings, s.Seed % 1f)));
                }
            vertices.Add(new VertexPositionNormalTexture(tip, axis, new Vector2(1f, s.Seed % 1f)));

            int tipIndex = positions.Count - 1;
            for (int r = 0; r < rings; r++)
                for (int a = 0; a < around; a++)
                {
                    int v00 = r * around + a, v10 = r * around + (a + 1) % around;
                    int v01 = v00 + around, v11 = v10 + around;
                    Vector3 shown = Outward(positions[v00], r);
                    AddTriangleList(indices, positions, first, v00, v10, v11, shown);
                    AddTriangleList(indices, positions, first, v00, v11, v01, shown);
                }
            for (int a = 0; a < around; a++)
                AddTriangleList(indices, positions, first, rings * around + a, rings * around + (a + 1) % around, tipIndex, axis);

            //The root is shut too, though it lies buried in the rock: a mesh is closed (WindingCheck --openness)
            Vector3 end = -axis;
            if (carried > 0) s.CarryAt(s.Carry, out end);
            AddRingCap(positions, vertices, indices, first, 0, around, end, new Vector2(0f, s.Seed % 1f));
        }

        private static void AddTriangleList(List<int> indices, List<Vector3> positions, int first, int a, int b, int c, Vector3 shown)
        {
            Vector3 cross = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            if (Vector3.Dot(cross, shown) > 0f) (b, c) = (c, b);
            indices.Add(first + a);
            indices.Add(first + b);
            indices.Add(first + c);
        }

        /// <summary>
        /// One ring of a column's body, <paramref name="t"/> of the way from its foot (0) to its head (1), into
        /// <paramref name="points"/>, one a facet; for a head carried on into the rock, <paramref name="t"/> is 1 and
        /// <paramref name="above"/> is how far over it the ring stands: the head's girth, its folds' depth and its place, and
        /// the plates, the ribs and the lumps running on with the height. What the mesh is built of and what
        /// <see cref="CavernChamber"/> seats the head by, in one copy.
        /// </summary>
        internal static void ColumnRing(CavernColumn c, float t, float above, Span<Vector3> points)
        {
            float height = c.Top - c.Bottom;
            float y = c.Bottom + t * height + above;
            //The stalagmite's plates: lobes of rolled spacing that die out up the lower third
            //Plates all the way up, broad and deep at the foot and shallower over the shaft, so the silhouette is a stack
            //of rounded lips rather than a trunk's smooth taper
            float plateCoord = y * 0.30f + 2.4f * CavernNoise.Fbm(new Vector3(y * 0.05f, c.Seed, 1f), 2);
            float plates = MathF.Pow(MathF.Abs(MathF.Sin(plateCoord)), 0.5f);
            float foot = MathF.Exp(-t * 6f) * 0.9f;
            //The stalactite's drapery: wider into the vault, but folded rather than fanned
            float head = MathF.Exp(-(1f - t) * 12f) * 0.6f;
            float radius = c.Girth * (0.74f + foot + head + plates * (0.05f + 0.42f * MathF.Exp(-t * 3.5f)));
            float fold = 0.36f + 0.22f * MathF.Exp(-(1f - t) * 5f);
            //The axis wanders a little, as a column grown from two drip points does
            Vector2 wander = new Vector2(CavernNoise.Fbm(new Vector3(t * 2.2f, c.Seed, 0f), 2), CavernNoise.Fbm(new Vector3(c.Seed, t * 2.2f, 5f), 2)) * c.Girth * 0.7f;
            var seed = new Vector3(c.Seed, 11f, 3f);
            for (int a = 0; a < points.Length; a++)
            {
                float angle = a * MathHelper.TwoPi / points.Length;
                Vector3 radial = new(MathF.Cos(angle), 0f, MathF.Sin(angle));
                Vector3 p0 = new(c.Axis.X + wander.X + radial.X * radius, y, c.Axis.Y + wander.Y + radial.Z * radius);
                //Folds: ribs running down the column, their depth and spacing off noise stretched along it (no regular
                //cos(n theta), which reads as a turned post; no single ring frequency, which read as a corkscrew)
                float rib = CavernNoise.Ridged(new Vector3(radial.X * 3.0f, y * 0.010f, radial.Z * 3.0f) + seed, 3);
                float lumps = CavernNoise.Fbm(p0 * 0.11f + seed, 2);
                float r1 = radius * (1f + fold * (rib - 0.35f) + 0.10f * lumps);
                points[a] = new Vector3(c.Axis.X + wander.X + radial.X * r1, y, c.Axis.Y + wander.Y + radial.Z * r1);
            }
        }

        //How many rings carry an end `carry` on into the rock at about the body's own spacing: none where it is not carried
        private static int CarriedRings(float carry, float spacing) => carry > 0f ? Math.Max(1, (int)MathF.Round(carry / spacing)) : 0;

        //A column: a stalagmite and a stalactite grown into one. The stalagmite's half is a stack of rounded plates broad at the
        //foot, the stalactite's half drapes down out of the vault in deep folds, and the two meet in a shaft of organ-pipe
        //flowstone. Never a smooth trunk with a fanned head - that read as a crooked tree (#958) - and never a turned post:
        //the folds are ridged noise round it and the plates' spacing is rolled, so no two rings repeat. A head carried on into
        //the rock is rings more over the last, and leaves every ring under them where it was
        internal static void AddColumn(CavernColumn c, int around, int maxRings, List<VertexPositionNormalTexture> vertices, List<int> indices)
        {
            float height = c.Top - c.Bottom;
            int bodyRings = Math.Clamp((int)(height / 1.4f), Math.Min(24, maxRings), maxRings);
            int carried = CarriedRings(c.Carry, height / bodyRings);
            int rings = bodyRings + carried;
            int first = vertices.Count;
            var positions = new List<Vector3>();
            Span<Vector3> points = stackalloc Vector3[around];
            for (int r = 0; r <= rings; r++)
            {
                ColumnRing(c, Math.Min(r, bodyRings) / (float)bodyRings, r > bodyRings ? c.Carry * (r - bodyRings) / carried : 0f, points);
                foreach (Vector3 p in points) positions.Add(p);
            }

            for (int r = 0; r <= rings; r++)
                for (int a = 0; a < around; a++)
                {
                    Vector3 p = positions[r * around + a];
                    Vector3 next = positions[r * around + (a + 1) % around] - positions[r * around + (a + around - 1) % around];
                    Vector3 up = positions[Math.Min(r + 1, rings) * around + a] - positions[Math.Max(r - 1, 0) * around + a];
                    Vector3 centre = 0.5f * (positions[r * around] + positions[r * around + around / 2]);
                    Vector3 outward = new(p.X - centre.X, 0f, p.Z - centre.Z);
                    Vector3 normal = Vector3.Cross(next, up);
                    if (Vector3.Dot(normal, outward) < 0f) normal = -normal;
                    float t = Math.Min(r, bodyRings) / (float)bodyRings;
                    vertices.Add(new VertexPositionNormalTexture(p, Vector3.Normalize(normal), new Vector2(t, 2f + c.Seed % 1f)));
                }

            for (int r = 0; r < rings; r++)
                for (int a = 0; a < around; a++)
                {
                    int v00 = r * around + a, v10 = r * around + (a + 1) % around;
                    int v01 = v00 + around, v11 = v10 + around;
                    Vector3 p = positions[v00];
                    Vector3 shown = new(p.X - c.Axis.X, 0f, p.Z - c.Axis.Y);
                    AddTriangleList(indices, positions, first, v00, v10, v11, shown);
                    AddTriangleList(indices, positions, first, v00, v11, v01, shown);
                }

            //Both ends shut, though one is buried in the bed and the other in the vault
            AddRingCap(positions, vertices, indices, first, 0, around, -Vector3.UnitY, new Vector2(0f, 2f));
            AddRingCap(positions, vertices, indices, first, rings * around, around, Vector3.UnitY, new Vector2(1f, 2f));
        }

        //A fan over one ring of a lathe, from the ring's own centre, facing `shown`: the ring's points again with the cap's own
        //normal, a crease, so no cap triangle takes a side's normal leaning the other way (a column's head flares down into
        //the vault, and its top ring's normals face down)
        private static void AddRingCap(List<Vector3> positions, List<VertexPositionNormalTexture> vertices, List<int> indices, int first,
            int ringStart, int around, Vector3 shown, Vector2 data)
        {
            Vector3 centre = Vector3.Zero;
            for (int a = 0; a < around; a++) centre += positions[ringStart + a];
            centre /= around;
            int capStart = positions.Count;
            for (int a = 0; a < around; a++)
            {
                positions.Add(positions[ringStart + a]);
                vertices.Add(new VertexPositionNormalTexture(positions[ringStart + a], shown, data));
            }
            positions.Add(centre);
            vertices.Add(new VertexPositionNormalTexture(centre, shown, data));
            int centreIndex = positions.Count - 1;
            for (int a = 0; a < around; a++)
                AddTriangleList(indices, positions, first, capStart + a, capStart + (a + 1) % around, centreIndex, shown);
        }

        #endregion

        #region The crystals

        /// <summary>
        /// Every prism of every cluster: six flat faces and a six-sided pyramid, each face its own vertices so the facets
        /// stay flat. Each vertex carries its prism's frame, which the shader traces the view ray through for the thickness
        /// the light crosses.
        /// </summary>
        public static (CavernCrystalVertex[] Vertices, int[] Indices) BuildCrystals(CavernChamber chamber)
        {
            var vertices = new List<CavernCrystalVertex>();
            var indices = new List<int>();
            for (int k = 0; k < chamber.Clusters.Count; k++)
            {
                CavernCluster cluster = chamber.Clusters[k];
                foreach (CavernPrism prism in cluster.Prisms) AddPrism(prism, cluster, k, vertices, indices);
            }
            return (vertices.ToArray(), indices.ToArray());
        }

        /// <summary>One cluster's prisms with nothing but a position, a facet normal and a texture coordinate: the Potato
        /// path's crystals, drawn by the instanced renderer in the cluster's colour.</summary>
        public static (VertexPositionNormalTexture[] Vertices, int[] Indices) BuildClusterPlain(CavernCluster cluster, int clusterIndex)
        {
            var vertices = new List<CavernCrystalVertex>();
            var indices = new List<int>();
            foreach (CavernPrism prism in cluster.Prisms) AddPrism(prism, cluster, clusterIndex, vertices, indices);
            var plain = new VertexPositionNormalTexture[vertices.Count];
            for (int i = 0; i < plain.Length; i++) plain[i] = new VertexPositionNormalTexture(vertices[i].Position, vertices[i].Normal, Vector2.Zero);
            return (plain, indices.ToArray());
        }

        /// <summary>A prism's frame: the side and other axes round <paramref name="axis"/>, turned by <paramref name="turn"/>.
        /// The shader rebuilds the same frame from the same three numbers.</summary>
        public static void PrismFrame(Vector3 axis, float turn, out Vector3 side, out Vector3 other)
        {
            Vector3 helper = MathF.Abs(axis.Y) < 0.9f ? Vector3.Up : Vector3.Right;
            Vector3 s0 = Vector3.Normalize(Vector3.Cross(axis, helper));
            Vector3 o0 = Vector3.Cross(axis, s0);
            side = s0 * MathF.Cos(turn) + o0 * MathF.Sin(turn);
            other = Vector3.Cross(axis, side);
        }

        private static void AddPrism(CavernPrism prism, CavernCluster cluster, int clusterIndex, List<CavernCrystalVertex> vertices, List<int> indices)
        {
            PrismFrame(prism.Axis, prism.Turn, out Vector3 side, out Vector3 other);
            var corner = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float angle = i * MathHelper.Pi / 3f;
                corner[i] = side * MathF.Cos(angle) + other * MathF.Sin(angle);
            }

            Vector3 shoulder = prism.Base + prism.Axis * prism.Length;
            Vector3 apex = shoulder + prism.Axis * prism.Tip;
            var frame0 = new Vector4(prism.Base, prism.Radius);
            var frame1 = new Vector4(prism.Axis, prism.Length);
            var frame2 = new Vector4(prism.Tip, prism.Turn, cluster.Hue, cluster.Phase + clusterIndex * 0.37f);

            for (int i = 0; i < 6; i++)
            {
                Vector3 a = corner[i], b = corner[(i + 1) % 6];
                Vector3 faceNormal = Vector3.Normalize(a + b);
                //The side face: a quad from the base to the shoulder
                Vector3 p0 = prism.Base + a * prism.Radius, p1 = prism.Base + b * prism.Radius;
                Vector3 p2 = shoulder + b * prism.Radius, p3 = shoulder + a * prism.Radius;
                int first = vertices.Count;
                vertices.Add(new CavernCrystalVertex(p0, faceNormal, frame0, frame1, frame2));
                vertices.Add(new CavernCrystalVertex(p1, faceNormal, frame0, frame1, frame2));
                vertices.Add(new CavernCrystalVertex(p2, faceNormal, frame0, frame1, frame2));
                vertices.Add(new CavernCrystalVertex(p3, faceNormal, frame0, frame1, frame2));
                AddQuad(indices, first, p0, p1, p2, p3, faceNormal);

                //The pyramid's face: the shoulder's edge to the apex
                Vector3 slope = Vector3.Normalize(Vector3.Cross(p2 - apex, p3 - apex));
                if (Vector3.Dot(slope, faceNormal) < 0f) slope = -slope;
                int tipFirst = vertices.Count;
                vertices.Add(new CavernCrystalVertex(p3, slope, frame0, frame1, frame2));
                vertices.Add(new CavernCrystalVertex(p2, slope, frame0, frame1, frame2));
                vertices.Add(new CavernCrystalVertex(apex, slope, frame0, frame1, frame2));
                AddTri(indices, tipFirst, p3, p2, apex, slope, 0, 1, 2);
            }

            //The foot, shut though it stands in the rock
            int footFirst = vertices.Count;
            for (int i = 0; i < 6; i++) vertices.Add(new CavernCrystalVertex(prism.Base + corner[i] * prism.Radius, -prism.Axis, frame0, frame1, frame2));
            for (int i = 1; i < 5; i++)
                AddTri(indices, footFirst, vertices[footFirst].Position, vertices[footFirst + i].Position, vertices[footFirst + i + 1].Position, -prism.Axis, 0, i, i + 1);
        }

        private static void AddQuad(List<int> indices, int first, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 shown)
        {
            AddTri(indices, first, p0, p1, p2, shown, 0, 1, 2);
            AddTri(indices, first, p0, p2, p3, shown, 0, 2, 3);
        }

        private static void AddTri(List<int> indices, int first, Vector3 pa, Vector3 pb, Vector3 pc, Vector3 shown, int a, int b, int c)
        {
            Vector3 cross = Vector3.Cross(pb - pa, pc - pa);
            if (Vector3.Dot(cross, shown) > 0f) (b, c) = (c, b);
            indices.Add(first + a);
            indices.Add(first + b);
            indices.Add(first + c);
        }

        #endregion

        #region The glowworms and the shafts

        /// <summary>Each glowworm as a quad of four corners at its point; the vertex shader spreads them by a pixel size.</summary>
        public static (CavernGlowwormVertex[] Vertices, int[] Indices) BuildGlowworms(CavernChamber chamber)
        {
            var vertices = new CavernGlowwormVertex[chamber.Glowworms.Count * 4];
            var indices = new int[chamber.Glowworms.Count * 6];
            for (int k = 0; k < chamber.Glowworms.Count; k++)
            {
                CavernGlowworm worm = chamber.Glowworms[k];
                int v = k * 4;
                vertices[v] = new CavernGlowwormVertex(worm.Position, new Vector4(-1f, -1f, worm.Phase, worm.Size));
                vertices[v + 1] = new CavernGlowwormVertex(worm.Position, new Vector4(1f, -1f, worm.Phase, worm.Size));
                vertices[v + 2] = new CavernGlowwormVertex(worm.Position, new Vector4(-1f, 1f, worm.Phase, worm.Size));
                vertices[v + 3] = new CavernGlowwormVertex(worm.Position, new Vector4(1f, 1f, worm.Phase, worm.Size));
                int i = k * 6;
                indices[i] = v; indices[i + 1] = v + 1; indices[i + 2] = v + 2;
                indices[i + 3] = v + 2; indices[i + 4] = v + 1; indices[i + 5] = v + 3;
            }
            return (vertices, indices);
        }

        /// <summary>
        /// Each shaft as a closed cone round its beam, wide enough to hold the beam's glow (2.4 times its radius, flaring towards
        /// the lake), its top reaching back into the rock over the crack so its rim is hidden in the vault. Texture coordinate X
        /// is which shaft. The shader keeps the side towards the lens and gathers the beam along the whole ray from there.
        /// </summary>
        public static (VertexPositionNormalTexture[] Vertices, int[] Indices) BuildShafts(CavernChamber chamber)
        {
            const int AROUND = 24, ALONG = 12;
            var vertices = new List<VertexPositionNormalTexture>();
            var indices = new List<int>();
            for (int s = 0; s < chamber.Shafts.Count; s++)
            {
                CavernShaft shaft = chamber.Shafts[s];
                Vector3 helper = MathF.Abs(shaft.Direction.Y) < 0.9f ? Vector3.Up : Vector3.Right;
                Vector3 side = Vector3.Normalize(Vector3.Cross(shaft.Direction, helper));
                Vector3 other = Vector3.Cross(shaft.Direction, side);
                float back = shaft.Radius * 3f;
                Vector3 top = shaft.Source - shaft.Direction * back;
                float length = shaft.Length + back;
                int first = vertices.Count;
                var positions = new List<Vector3>();
                for (int r = 0; r <= ALONG; r++)
                {
                    float t = r / (float)ALONG;
                    Vector3 centre = top + shaft.Direction * (length * t);
                    float along = MathF.Max(0f, length * t - back) / shaft.Length;
                    float radius = shaft.Radius * (1f + 0.5f * along) * 2.4f;
                    for (int a = 0; a < AROUND; a++)
                    {
                        float angle = a * MathHelper.TwoPi / AROUND;
                        Vector3 radial = side * MathF.Cos(angle) + other * MathF.Sin(angle);
                        positions.Add(centre + radial * radius);
                        vertices.Add(new VertexPositionNormalTexture(centre + radial * radius, radial, new Vector2(s, t)));
                    }
                }
                for (int r = 0; r < ALONG; r++)
                    for (int a = 0; a < AROUND; a++)
                    {
                        int v00 = r * AROUND + a, v10 = r * AROUND + (a + 1) % AROUND;
                        int v01 = v00 + AROUND, v11 = v10 + AROUND;
                        Vector3 outward = vertices[first + v00].Normal;
                        AddTriangleList(indices, positions, first, v00, v10, v11, outward);
                        AddTriangleList(indices, positions, first, v00, v11, v01, outward);
                    }
                AddRingCap(positions, vertices, indices, first, 0, AROUND, -shaft.Direction, new Vector2(s, 0f));
                AddRingCap(positions, vertices, indices, first, ALONG * AROUND, AROUND, shaft.Direction, new Vector2(s, 1f));
            }
            return (vertices.ToArray(), indices.ToArray());
        }

        #endregion
    }

    /// <summary>A crystal's vertex: its point and facet normal, and its prism's frame (base and corner radius; axis and
    /// length to the shoulder; tip length, turn, the cluster's hue and the phase of its breath).</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct CavernCrystalVertex : IVertexType
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector4 Frame0;
        public Vector4 Frame1;
        public Vector4 Frame2;

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(24, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(40, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
            new VertexElement(56, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));

        public CavernCrystalVertex(Vector3 position, Vector3 normal, Vector4 frame0, Vector4 frame1, Vector4 frame2)
        {
            Position = position;
            Normal = normal;
            Frame0 = frame0;
            Frame1 = frame1;
            Frame2 = frame2;
        }

        readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }

    /// <summary>A glowworm's corner: its point, and the corner (-1..1 each way), the phase of its breath and its size.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct CavernGlowwormVertex : IVertexType
    {
        public Vector3 Position;
        public Vector4 Corner;

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));

        public CavernGlowwormVertex(Vector3 position, Vector4 corner)
        {
            Position = position;
            Corner = corner;
        }

        readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }

    /// <summary>A vertex array and its indices as an <see cref="IProceduralMesh"/>: how the Potato path draws the cavern's
    /// rock, formations and crystals through its own instanced renderer.</summary>
    public sealed class CavernProceduralMesh : IProceduralMesh, IDisposable
    {
        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        public CavernProceduralMesh(GraphicsDevice device, VertexPositionNormalTexture[] vertices, int[] indices)
        {
            VertexBuffer = new VertexBuffer(device, VertexPositionNormalTexture.VertexDeclaration, Math.Max(vertices.Length, 1), BufferUsage.WriteOnly);
            if (vertices.Length > 0) VertexBuffer.SetData(vertices);
            IndexBuffer = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, Math.Max(indices.Length, 3), BufferUsage.WriteOnly);
            if (indices.Length > 0) IndexBuffer.SetData(indices);
            PrimitiveCount = indices.Length / 3;

            var points = new Vector3[vertices.Length];
            for (int i = 0; i < points.Length; i++) points[i] = vertices[i].Position;
            BoundingSphere = points.Length > 0 ? BoundingSphere.CreateFromPoints(points) : new BoundingSphere(Vector3.Zero, 1f);
        }

        public void Dispose()
        {
            VertexBuffer?.Dispose();
            VertexBuffer = null;
            IndexBuffer?.Dispose();
            IndexBuffer = null;
        }
    }

    /// <summary>
    /// The cavern's geometry in buffers on one device (#958): one mesh per draw, built from <see cref="CavernGeometry"/>'s
    /// arrays at one detail. The backdrop keeps one of these per detail it has drawn.
    /// </summary>
    public sealed class CavernMeshes : IDisposable
    {
        public sealed class Mesh : IDisposable
        {
            public VertexBuffer Vertices;
            public IndexBuffer Indices;
            public int PrimitiveCount;

            public static Mesh Of<T>(GraphicsDevice device, VertexDeclaration declaration, T[] vertices, int[] indices) where T : struct
            {
                if (vertices.Length == 0 || indices.Length == 0) return null;
                var mesh = new Mesh
                {
                    Vertices = new VertexBuffer(device, declaration, vertices.Length, BufferUsage.WriteOnly),
                    Indices = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly),
                    PrimitiveCount = indices.Length / 3,
                };
                mesh.Vertices.SetData(vertices);
                mesh.Indices.SetData(indices);
                return mesh;
            }

            public void Draw(GraphicsDevice device) => Draw(device, PrimitiveCount);

            /// <summary>Draws the first <paramref name="primitives"/> triangles alone.</summary>
            public void Draw(GraphicsDevice device, int primitives)
            {
                if (primitives <= 0) return;
                device.SetVertexBuffer(Vertices);
                device.Indices = Indices;
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, primitives);
            }

            public void Dispose()
            {
                Vertices?.Dispose();
                Indices?.Dispose();
            }
        }

        public Mesh Rock { get; }
        public Mesh Formations { get; }

        /// <summary>Whether <see cref="Formations"/> is the sculpted mesh (#1460), which the dripstone programs alone can shade.</summary>
        public bool Dripstone { get; }
        public Mesh Crystals { get; }
        public Mesh Glowworms { get; }
        public Mesh Shafts { get; }

        /// <summary>Arrays built (off the frame thread, as the backdrop does it) and handed in here to become buffers.</summary>
        public sealed class Arrays
        {
            public (VertexPositionNormalTexture[] Vertices, int[] Indices) Rock, Formations, Shafts;

            /// <summary>The sculpted formations, in place of <see cref="Formations"/> on a detail that draws them (#1460).</summary>
            public (CavernDripstoneVertex[] Vertices, int[] Indices) Dripstone;
            public (CavernCrystalVertex[] Vertices, int[] Indices) Crystals;
            public (CavernGlowwormVertex[] Vertices, int[] Indices) Glowworms;

            public static Arrays Build(CavernChamber chamber, CavernGeometry.Detail detail) => new()
            {
                Rock = CavernGeometry.BuildRock(chamber, detail),
                Formations = detail.Dripstone ? default : CavernGeometry.BuildFormations(chamber, detail),
                Dripstone = detail.Dripstone ? CavernDripstone.Build(chamber, detail) : default,
                Crystals = CavernGeometry.BuildCrystals(chamber),
                Glowworms = CavernGeometry.BuildGlowworms(chamber),
                Shafts = CavernGeometry.BuildShafts(chamber),
            };
        }

        public CavernMeshes(GraphicsDevice device, Arrays arrays)
        {
            Rock = Mesh.Of(device, VertexPositionNormalTexture.VertexDeclaration, arrays.Rock.Vertices, arrays.Rock.Indices);
            Dripstone = arrays.Dripstone.Vertices != null;
            Formations = Dripstone
                ? Mesh.Of(device, CavernDripstoneVertex.Declaration, arrays.Dripstone.Vertices, arrays.Dripstone.Indices)
                : Mesh.Of(device, VertexPositionNormalTexture.VertexDeclaration, arrays.Formations.Vertices, arrays.Formations.Indices);
            Crystals = Mesh.Of(device, CavernCrystalVertex.Declaration, arrays.Crystals.Vertices, arrays.Crystals.Indices);
            Glowworms = Mesh.Of(device, CavernGlowwormVertex.Declaration, arrays.Glowworms.Vertices, arrays.Glowworms.Indices);
            Shafts = Mesh.Of(device, VertexPositionNormalTexture.VertexDeclaration, arrays.Shafts.Vertices, arrays.Shafts.Indices);
        }

        public void Dispose()
        {
            Rock?.Dispose();
            Formations?.Dispose();
            Crystals?.Dispose();
            Glowworms?.Dispose();
            Shafts?.Dispose();
        }
    }
}
