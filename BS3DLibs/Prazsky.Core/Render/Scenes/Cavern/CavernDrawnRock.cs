using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The cavern's rock <b>as one tier draws it</b>, asked at a point (#1451): the shell and the lake's bed of
    /// <see cref="CavernGeometry.BuildRock"/> at a <see cref="CavernGeometry.Detail"/>, without building the mesh. The
    /// drawn rock is the chords of the functions it samples, and a chord cuts off what stands between two vertices. The
    /// shell is off its function by 0.3 or less at nineteen places in twenty on the fine mesh and by 4 on Potato's, whose
    /// cells are seventeen units wide at the wall; at the worst, a pocket's edge, by 2 and by 69 (20 halls). So whatever
    /// must not be seen to end in the air is seated against this and not against
    /// <see cref="CavernChamber.ShellRadius(Vector3)"/> or <see cref="CavernChamber.FloorHeight"/>.
    /// <para>
    /// The vertices are asked of the chamber only where a question falls, and kept: a hall's formations stand on a small
    /// part of the mesh. Two threads may ask at once (a vertex asked twice comes out the same).
    /// </para>
    /// </summary>
    internal sealed class CavernDrawnRock
    {
        private readonly CavernChamber _chamber;
        private readonly int _shellCells, _bedCells, _cuts;
        private readonly float _extent, _cell;
        private readonly float[][] _shell;
        private readonly float[] _bed;

        public CavernDrawnRock(CavernChamber chamber, CavernGeometry.Detail detail)
        {
            _chamber = chamber;
            _shellCells = detail.ShellCells;
            _bedCells = detail.FloorCells;
            _cuts = Math.Max(detail.IslandSubdivision, 1);
            _extent = CavernGeometry.BedExtent(chamber);
            _cell = 2f * _extent / _bedCells;

            _shell = new float[CavernGeometry.FACES.Length][];
            for (int f = 0; f < _shell.Length; f++)
            {
                _shell[f] = new float[(_shellCells + 1) * (_shellCells + 1)];
                Array.Fill(_shell[f], float.NaN);
            }
            _bed = new float[(_bedCells + 1) * (_bedCells + 1)];
            Array.Fill(_bed, float.NaN);
        }

        /// <summary>How far into the rock <paramref name="p"/> is through the drawn shell, along the ray from the hall's
        /// centre: negative in the hall's air, and where the ray meets no drawn shell (straight down, under the bed).</summary>
        public float DepthInShell(Vector3 p)
        {
            Vector3 d = p - _chamber.Centre;
            float length = d.Length();
            return length < 1e-3f ? float.NegativeInfinity : length - ShellReach(d / length);
        }

        /// <summary>How far from the hall's centre the drawn shell stands along the unit direction <paramref name="u"/>.</summary>
        public float ShellReach(Vector3 u)
        {
            //The face the direction leaves the cube by, and where on it. The bottom one is not drawn
            int face = -1;
            float most = -u.Y;
            for (int f = 0; f < CavernGeometry.FACES.Length; f++)
            {
                float along = Vector3.Dot(u, CavernGeometry.FACES[f].Out);
                if (along > most) { most = along; face = f; }
            }
            if (face < 0) return float.PositiveInfinity;

            float a = Vector3.Dot(u, CavernGeometry.FACES[face].Right) / most, b = Vector3.Dot(u, CavernGeometry.FACES[face].Up) / most;
            int i = Cell(a), j = Cell(b);
            Vector3 v00 = ShellVertex(face, i, j), v11 = ShellVertex(face, i + 1, j + 1);

            //A cell is two triangles over the diagonal from (i, j), as AddShell cuts it. Seen from the centre the grid's lines
            //and the diagonal are straight on the face's plane, so which side the direction is on is asked there
            float a0 = CavernGeometry.ShellCoordinate(i, _shellCells), a1 = CavernGeometry.ShellCoordinate(i + 1, _shellCells);
            float b0 = CavernGeometry.ShellCoordinate(j, _shellCells), b1 = CavernGeometry.ShellCoordinate(j + 1, _shellCells);
            Vector3 third = (a - a0) * (b1 - b0) >= (b - b0) * (a1 - a0) ? ShellVertex(face, i + 1, j) : ShellVertex(face, i, j + 1);

            Vector3 normal = Vector3.Cross(third - v00, v11 - v00);
            return Vector3.Dot(normal, v00) / Vector3.Dot(normal, u);
        }

        private int Cell(float coordinate) =>
            Math.Clamp((int)((MathF.Atan(coordinate) / MathHelper.PiOver4 + 1f) * 0.5f * _shellCells), 0, _shellCells - 1);

        //A vertex of the drawn shell, from the centre
        private Vector3 ShellVertex(int face, int i, int j)
        {
            Vector3 u = CavernGeometry.ShellDirection(face, i, j, _shellCells);
            ref float radius = ref _shell[face][j * (_shellCells + 1) + i];
            float r = radius;
            if (float.IsNaN(r)) radius = r = _chamber.ShellRadius(u);
            return u * r;
        }

        /// <summary>The drawn bed's height at (<paramref name="x"/>, <paramref name="z"/>), or
        /// <see cref="float.NegativeInfinity"/> where no bed is drawn (<see cref="CavernGeometry.BedKept"/>).</summary>
        public float BedHeight(float x, float z)
        {
            float gx = (x + _extent) / _cell, gz = (z + _extent) / _cell;
            int i = (int)MathF.Floor(gx), j = (int)MathF.Floor(gz);
            if (i < 0 || j < 0 || i >= _bedCells || j >= _bedCells) return float.NegativeInfinity;
            if (!Kept(i, j) && !Kept(i + 1, j) && !Kept(i, j + 1) && !Kept(i + 1, j + 1)) return float.NegativeInfinity;

            float fx = gx - i, fz = gz - j;
            float h00 = Corner(i, j), h10 = Corner(i + 1, j), h01 = Corner(i, j + 1), h11 = Corner(i + 1, j + 1);
            if (_cuts == 1 || !Island(i, j)) return OnCell(h00, h10, h01, h11, fx, fz);

            int a = Math.Clamp((int)(fx * _cuts), 0, _cuts - 1), b = Math.Clamp((int)(fz * _cuts), 0, _cuts - 1);
            return OnCell(CutPoint(i, j, a, b), CutPoint(i, j, a + 1, b), CutPoint(i, j, a, b + 1), CutPoint(i, j, a + 1, b + 1),
                fx * _cuts - a, fz * _cuts - b);
        }

        //Two triangles over the diagonal from (0, 0), as AddFloor cuts a cell
        private static float OnCell(float h00, float h10, float h01, float h11, float fx, float fz) =>
            fx >= fz ? h00 + (h10 - h00) * fx + (h11 - h10) * fz : h00 + (h01 - h00) * fz + (h11 - h01) * fx;

        private float Corner(int i, int j)
        {
            ref float height = ref _bed[j * (_bedCells + 1) + i];
            float h = height;
            if (float.IsNaN(h)) height = h = _chamber.FloorHeight(-_extent + i * _cell, -_extent + j * _cell);
            return h;
        }

        private bool Kept(int i, int j) => CavernGeometry.BedKept(_chamber, -_extent + i * _cell, -_extent + j * _cell);

        private bool Island(int i, int j) =>
            i >= 0 && j >= 0 && i < _bedCells && j < _bedCells && CavernGeometry.IslandCell(_chamber, _extent, _cell, i, j);

        //A point of an island's subdivided cell: on the line of an edge it shares with a plain cell, off the bed itself elsewhere
        private float CutPoint(int i, int j, int a, int b)
        {
            int k = _cuts;
            float ta = a / (float)k, tb = b / (float)k;
            if ((a == 0 || a == k) && (b == 0 || b == k)) return Corner(a == 0 ? i : i + 1, b == 0 ? j : j + 1);
            if (b == 0 && !Island(i, j - 1)) return MathHelper.Lerp(Corner(i, j), Corner(i + 1, j), ta);
            if (b == k && !Island(i, j + 1)) return MathHelper.Lerp(Corner(i, j + 1), Corner(i + 1, j + 1), ta);
            if (a == 0 && !Island(i - 1, j)) return MathHelper.Lerp(Corner(i, j), Corner(i, j + 1), tb);
            if (a == k && !Island(i + 1, j)) return MathHelper.Lerp(Corner(i + 1, j), Corner(i + 1, j + 1), tb);
            float step = _cell / k;
            return _chamber.FloorHeight(-_extent + (i * k + a) * step, -_extent + (j * k + b) * step);
        }
    }
}
