using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The formations of the cavern end in the rock (#1451, #1452): the root of a stalactite and the head of a column inside
    /// the vault, the foot of a stalagmite under the bed. (A column's foot is not seated, and nothing here asks it.) An end is a level ring placed by the rock at its middle, so under a
    /// sloping vault its low side stood in the air with the flat cut showing, up to twenty units of it on a column by a wall. The
    /// hall is rolled at every launch, so many halls are asked, and the ring and the rock are both the ones the draw builds,
    /// on each of the three meshes, the ring along its edges too: a crease of the rock can stand over an edge between two
    /// vertices that are in.
    /// </summary>
    public class CavernFormationSeatTests
    {
        //The shipped hall and the ones after it, and halls picked for what they hold: the ends that go on into the rock the
        //furthest (16, 20, 21, 104), a crease over an edge between two vertices that are in (33) and the most stalagmites past
        //the edge of the bed (131, 156, 189)
        private static readonly int[] Seeds = Enumerable.Range(0, 16).Concat(new[] { 16, 20, 21, 33, 104, 131, 156, 189, 199 }).ToArray();

        private static readonly (string Name, CavernGeometry.Detail Detail)[] Meshes =
        {
            ("High and Ultra", CavernGeometry.Detail.Fine),
            ("Low and Medium", CavernGeometry.Detail.Coarse),
            ("Potato", CavernGeometry.Detail.Potato),
        };

        private delegate IEnumerable<string> Look(string where, CavernChamber chamber, CavernGeometry.Detail detail, DrawnTriangles rock);

        //Asks every hall on every mesh, and says how many answers were wrong with the first few of them
        private static void InEveryHall(Look look)
        {
            var wrong = new ConcurrentBag<string>();
            Parallel.ForEach(Seeds, seed =>
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                foreach ((string name, CavernGeometry.Detail detail) in Meshes)
                    foreach (string l in look($"{name}, sceneseed {seed}", chamber, detail, new DrawnTriangles(chamber, detail))) wrong.Add(l);
            });
            Assert.True(wrong.IsEmpty, $"{wrong.Count} ends: {string.Join("; ", wrong.OrderBy(l => l).Take(5))}");
        }

        //The ring a drawn formation is shut with, the vertices of its last cap but for the cap's middle, and eight points along
        //each of its edges
        private static IEnumerable<Vector3> End(List<VertexPositionNormalTexture> mesh, int around)
        {
            int first = mesh.Count - around - 1;
            for (int a = 0; a < around; a++)
                for (int i = 0; i < 8; i++)
                    yield return Vector3.Lerp(mesh[first + a].Position, mesh[first + (a + 1) % around].Position, i / 8f);
        }

        //The ends are seated by points half a unit apart along an edge, and between two of them the rock may come this far over
        //it: nothing a frame shows
        private const float HAIR = 0.05f;

        //How much of what carries a stalactite's root may stand in the hall's own air. Straight up from under a lip of the wall
        //it was up to 36 units, a pole where a stub had been
        private const float POLE = 8f;

        //The fewest stalagmites any of the halls asked may be left with: the barest of them has 23
        private const int FEWEST = 20;

        private static List<VertexPositionNormalTexture> Mesh(CavernHanging s, bool standing, CavernGeometry.Detail detail)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            CavernGeometry.AddCone(s, detail.Around, standing, detail.ColumnRings, vertices, new List<int>());
            return vertices;
        }

        private static List<VertexPositionNormalTexture> Mesh(CavernColumn c, CavernGeometry.Detail detail)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            CavernGeometry.AddColumn(c, CavernGeometry.ColumnAround(detail), detail.ColumnRings, vertices, new List<int>());
            return vertices;
        }

        [Fact]
        public void Every_root_and_every_columns_head_is_inside_the_vault_the_draw_builds()
        {
            InEveryHall(Roots);

            static IEnumerable<string> Roots(string where, CavernChamber chamber, CavernGeometry.Detail detail, DrawnTriangles rock)
            {
                int hanging = 0;
                for (int k = 0; k < chamber.Stalactites.Count; k++)
                {
                    CavernHanging s = chamber.Stalactites[k];
                    if (!CavernGeometry.Draws(detail, s, false, ref hanging)) continue;
                    float air = End(Mesh(s, false, detail), detail.Around).Max(rock.InsideShell);
                    if (air > HAIR) yield return $"{where}: the root of stalactite {k} at {s.Root} is {air:0.00} out of the vault";
                }
                for (int k = 0; k < chamber.Columns.Count; k++)
                {
                    CavernColumn c = chamber.Columns[k];
                    float air = End(Mesh(c, detail), CavernGeometry.ColumnAround(detail)).Max(rock.InsideShell);
                    if (air > HAIR) yield return $"{where}: the head of column {k} at {c.Axis} is {air:0.00} out of the vault";
                }
            }
        }

        [Fact]
        public void Every_stalagmites_foot_is_under_the_bed_the_draw_builds()
        {
            InEveryHall(Feet);

            static IEnumerable<string> Feet(string where, CavernChamber chamber, CavernGeometry.Detail detail, DrawnTriangles rock)
            {
                //After the stalactites, as the draw takes them: Potato has its fifty by then
                int hanging = 0;
                foreach (CavernHanging s in chamber.Stalactites) CavernGeometry.Draws(detail, s, false, ref hanging);
                //One that stands where no bed is drawn is taken away, and only such a one: with none left the rest asks nothing
                if (chamber.Stalagmites.Count < FEWEST) yield return $"{where}: {chamber.Stalagmites.Count} stalagmites are left";
                for (int k = 0; k < chamber.Stalagmites.Count; k++)
                {
                    CavernHanging s = chamber.Stalagmites[k];
                    if (!CavernGeometry.Draws(detail, s, true, ref hanging)) continue;
                    float air = End(Mesh(s, true, detail), detail.Around).Max(p => p.Y - rock.BedAt(p.X, p.Z));
                    if (float.IsPositiveInfinity(air)) yield return $"{where}: stalagmite {k} at {s.Root} stands where no bed is drawn";
                    else if (air > HAIR) yield return $"{where}: the foot of stalagmite {k} at {s.Root} is {air:0.00} over the bed";
                }
            }
        }

        [Fact]
        public void No_root_is_carried_through_the_halls_air_as_a_pole()
        {
            InEveryHall(Poles);

            static IEnumerable<string> Poles(string where, CavernChamber chamber, CavernGeometry.Detail detail, DrawnTriangles rock)
            {
                if (detail.ShellCells != CavernGeometry.Detail.Fine.ShellCells) yield break;
                for (int k = 0; k < chamber.Stalactites.Count; k++)
                {
                    CavernHanging s = chamber.Stalactites[k];
                    float air = 0f, step = 0.25f;
                    for (float d = 0f; d < s.Carry; d += step)
                        if (rock.InsideShell(s.CarryAt(d, out _)) > 0f) air += step;
                    if (air > POLE) yield return $"{where}: {air:0.0} of what carries stalactite {k} at {s.Root} is in the open air";
                }
            }
        }

        [Fact]
        public void An_end_carried_into_the_rock_leaves_the_body_where_it_was()
        {
            foreach (int seed in Seeds)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                foreach ((string name, CavernGeometry.Detail detail) in Meshes)
                {
                    int carried = 0;
                    foreach ((CavernHanging s, bool standing) in chamber.Stalactites.Select(s => (s, false)).Concat(chamber.Stalagmites.Select(s => (s, true))))
                    {
                        if (s.Carry == 0f) continue;
                        carried++;
                        //The body without its root's cap, and the same one after the rings that carry it
                        int cap = detail.Around + 1;
                        Vector3[] placed = Mesh(s.Carried(0f), standing, detail).SkipLast(cap).Select(v => v.Position).ToArray();
                        Vector3[] drawn = Mesh(s, standing, detail).SkipLast(cap).Select(v => v.Position).ToArray();
                        Assert.True(drawn.Length > placed.Length, $"{name}, sceneseed {seed}: nothing carries the end at {s.Root}");
                        Assert.Equal(placed, drawn[^placed.Length..]);
                    }
                    foreach (CavernColumn c in chamber.Columns)
                    {
                        if (c.Carry == 0f) continue;
                        carried++;
                        int caps = 2 * (CavernGeometry.ColumnAround(detail) + 1);
                        Vector3[] placed = Mesh(c.Carried(0f), detail).SkipLast(caps).Select(v => v.Position).ToArray();
                        Vector3[] drawn = Mesh(c, detail).SkipLast(caps).Select(v => v.Position).ToArray();
                        Assert.True(drawn.Length > placed.Length, $"{name}, sceneseed {seed}: nothing carries the head at {c.Axis}");
                        Assert.Equal(placed, drawn[..placed.Length]);
                    }
                    Assert.True(carried > 0, $"sceneseed {seed}: no end is carried, so this asked nothing");
                }
            }
        }

        /// <summary>
        /// The rock's own triangles (<see cref="CavernGeometry.BuildRock"/>), sorted so that thousands of points can be asked: the
        /// bed by its cell of the ground plan, the shell by the direction from the hall's centre. It knows nothing of
        /// <see cref="CavernDrawnRock"/>, which the ends are seated by.
        /// </summary>
        private sealed class DrawnTriangles
        {
            private const float BED_BIN = 4f;
            private const int SHELL_BINS = 48;

            private readonly Vector3 _centre;
            private readonly Vector3[] _corners;
            private readonly Dictionary<(int, int), List<int>> _bed = new();
            private readonly Dictionary<(int, int, int), List<int>> _shell = new();

            public DrawnTriangles(CavernChamber chamber, CavernGeometry.Detail detail)
            {
                _centre = chamber.Centre;
                (VertexPositionNormalTexture[] vertices, int[] indices) = CavernGeometry.BuildRock(chamber, detail);
                _corners = indices.Select(i => vertices[i].Position).ToArray();
                for (int t = 0; t < _corners.Length; t += 3)
                {
                    Vector3 a = _corners[t], b = _corners[t + 1], c = _corners[t + 2];
                    //Texture coordinate Y is 0 on the shell and 1 on the bed (BuildRock)
                    if (vertices[indices[t]].TextureCoordinate.Y > 0.5f)
                    {
                        for (int z = Bin(MathF.Min(a.Z, MathF.Min(b.Z, c.Z))); z <= Bin(MathF.Max(a.Z, MathF.Max(b.Z, c.Z))); z++)
                            for (int x = Bin(MathF.Min(a.X, MathF.Min(b.X, c.X))); x <= Bin(MathF.Max(a.X, MathF.Max(b.X, c.X))); x++)
                                Into(_bed, (x, z), t);
                        continue;
                    }

                    //A triangle's directions stay within the box of its corners' on whichever cube faces it is seen on
                    Vector3 da = a - _centre, db = b - _centre, dc = c - _centre;
                    for (int face = 0; face < 6; face++)
                    {
                        if (!On(face, da, out Vector2 pa) || !On(face, db, out Vector2 pb) || !On(face, dc, out Vector2 pc)) continue;
                        (int x0, int y0) = ShellBin(Vector2.Min(pa, Vector2.Min(pb, pc)));
                        (int x1, int y1) = ShellBin(Vector2.Max(pa, Vector2.Max(pb, pc)));
                        for (int y = y0; y <= y1; y++)
                            for (int x = x0; x <= x1; x++) Into(_shell, (face, x, y), t);
                    }
                }
            }

            private static int Bin(float v) => (int)MathF.Floor(v / BED_BIN);

            private static (int, int) ShellBin(Vector2 p) =>
                (Math.Clamp((int)((p.X + 1f) * 0.5f * SHELL_BINS), 0, SHELL_BINS - 1), Math.Clamp((int)((p.Y + 1f) * 0.5f * SHELL_BINS), 0, SHELL_BINS - 1));

            private static void Into<T>(Dictionary<T, List<int>> bins, T key, int t)
            {
                if (!bins.TryGetValue(key, out List<int> list)) bins[key] = list = new List<int>();
                list.Add(t);
            }

            //Where a direction crosses one face's plane of the cube round the centre, if it goes that way at all
            private static bool On(int face, Vector3 d, out Vector2 p)
            {
                (float along, float u, float v) = (face / 2) switch { 0 => (d.X, d.Y, d.Z), 1 => (d.Y, d.X, d.Z), _ => (d.Z, d.X, d.Y) };
                if (face % 2 == 1) along = -along;
                p = along > 1e-3f ? new Vector2(u, v) / along : default;
                return along > 1e-3f;
            }

            /// <summary>The bed's height at a spot, or minus infinity where no triangle of it lies there.</summary>
            public float BedAt(float x, float z)
            {
                float height = float.NegativeInfinity;
                if (!_bed.TryGetValue((Bin(x), Bin(z)), out List<int> near)) return height;
                foreach (int t in near)
                {
                    Vector3 a = _corners[t], b = _corners[t + 1], c = _corners[t + 2];
                    float det = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
                    if (MathF.Abs(det) < 1e-9f) continue;
                    float l1 = ((b.Z - c.Z) * (x - c.X) + (c.X - b.X) * (z - c.Z)) / det;
                    float l2 = ((c.Z - a.Z) * (x - c.X) + (a.X - c.X) * (z - c.Z)) / det;
                    float l3 = 1f - l1 - l2;
                    if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                    height = MathF.Max(height, l1 * a.Y + l2 * b.Y + l3 * c.Y);
                }
                return height;
            }

            /// <summary>How far a point is inside the hall's air, along the ray from its centre to the shell: under nought in the rock.</summary>
            public float InsideShell(Vector3 p)
            {
                Vector3 d = p - _centre;
                float length = d.Length();
                d /= length;
                for (int face = 0; face < 6; face++)
                {
                    if (!On(face, d, out Vector2 at) || MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Y)) > 1.0001f) continue;
                    (int x, int y) = ShellBin(at);
                    if (!_shell.TryGetValue((face, x, y), out List<int> near)) continue;
                    foreach (int t in near)
                    {
                        Vector3 a = _corners[t] - _centre, b = _corners[t + 1] - _centre, c = _corners[t + 2] - _centre;
                        Vector3 normal = Vector3.Cross(b - a, c - a);
                        float side = Vector3.Dot(normal, a);
                        if (MathF.Abs(side) < 1e-6f) continue;
                        //The ray is inside the triangle's cone when it is on its inner side of all three planes through the centre
                        float s0 = Vector3.Dot(Vector3.Cross(a, b), d), s1 = Vector3.Dot(Vector3.Cross(b, c), d), s2 = Vector3.Dot(Vector3.Cross(c, a), d);
                        float sign = MathF.Sign(side), e = -1e-3f;
                        if (s0 * sign < e || s1 * sign < e || s2 * sign < e) continue;
                        return side / Vector3.Dot(normal, d) - length;
                    }
                }
                return float.PositiveInfinity;
            }
        }
    }
}
