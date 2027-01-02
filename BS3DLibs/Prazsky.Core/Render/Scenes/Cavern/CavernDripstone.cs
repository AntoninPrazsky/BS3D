using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The cavern's formations as High and Ultra draw them (#1460): the bodies <see cref="CavernGeometry.ConeRing"/> and
    /// <see cref="CavernGeometry.ColumnRing"/> give on every tier, on a finer lathe, with what water builds on them carved
    /// in: ribs that run down the flow and merge, growth ledges that swell downwards and cut back under their lip, fringes
    /// hanging off a stalagmite's and a column's ledges, a rounded tip, and a skirt of flowstone where the body comes out of
    /// the rock.
    /// <para>
    /// <b>Where a formation stands and how it ends are not this class's.</b> The ring each is shut with lies on the very
    /// polygon <see cref="CavernChamber"/> seats the end by (<see cref="SEAT_BLEND"/>), so what is seated for
    /// <see cref="CavernGeometry.Detail.Fine"/> is seated here; the relief is a share of the body either way from it, so
    /// the outline a ball meets (<see cref="CavernSolids"/>) stays the body's.
    /// </para>
    /// <para>
    /// A point pushed down along the flow makes a lip that overhangs, which a lathe's rings cannot be told from by their
    /// radius: the triangles are wound by the grid's own order, never by asking which side of a triangle faces outward.
    /// </para>
    /// </summary>
    internal static class CavernDripstone
    {
        //Over how much of the way from the end in the rock a ring turns from the seat's polygon into the sculpted body
        private const float SEAT_BLEND = 1.2f;

        //A facet's width and a ring's height that are aimed at, world units: about eight pixels at the far wall on a 1600-row
        //display, which is what keeps a rib's silhouette round
        private const float FACET = 0.42f, RING = 0.55f, COLUMN_RING = 0.62f;
        private const int MOST_SEATS = 3, MOST_RINGS = 90, COLUMN_SEATS = 3, MOST_COLUMN_RINGS = 320;

        //How far over the rock the shader is told of it, and the widest body it is told apart from a thinner one
        internal const float CONTACT_REACH = 6f, THICKEST = 4f;

        /// <summary>Every formation <paramref name="detail"/> draws, sculpted, as one mesh.</summary>
        public static (CavernDripstoneVertex[] Vertices, int[] Indices) Build(CavernChamber chamber, CavernGeometry.Detail detail)
        {
            var rock = new CavernDrawnRock(chamber, detail);
            var builds = new List<Action<Part>>();
            int hanging = 0;
            foreach (CavernHanging s in chamber.Stalactites)
                if (CavernGeometry.Draws(detail, s, false, ref hanging)) builds.Add(part => AddCone(s, false, detail.Around, rock, part));
            foreach (CavernHanging s in chamber.Stalagmites)
                if (CavernGeometry.Draws(detail, s, true, ref hanging)) builds.Add(part => AddCone(s, true, detail.Around, rock, part));
            foreach (CavernColumn c in chamber.Columns)
                builds.Add(part => AddColumn(c, CavernGeometry.ColumnAround(detail), rock, part));

            var parts = new Part[builds.Count];
            Parallel.For(0, parts.Length, k => builds[k](parts[k] = new Part()));

            int vertexCount = 0, indexCount = 0;
            foreach (Part part in parts) { vertexCount += part.Vertices.Count; indexCount += part.Indices.Count; }
            var vertices = new CavernDripstoneVertex[vertexCount];
            var indices = new int[indexCount];
            int v = 0, i = 0;
            foreach (Part part in parts)
            {
                part.Vertices.CopyTo(vertices, v);
                foreach (int index in part.Indices) indices[i++] = v + index;
                v += part.Vertices.Count;
            }
            return (vertices, indices);
        }

        /// <summary>One formation's own vertices and indices, the indices from its first vertex.</summary>
        internal sealed class Part
        {
            public readonly List<CavernDripstoneVertex> Vertices = new();
            public readonly List<int> Indices = new();
        }

        #region The relief

        //The ribs of flowstone at a point round the body and down it: round crests with a crease between two, where the noise
        //they are made of crosses nought. -0.5 in a crease, up to about 1 on a crest
        private static float Ribs(float cos, float sin, float girth, float along, float perUnit, float drift, float seed)
        {
            var p = new Vector3(cos * girth * perUnit, along * drift, sin * girth * perUnit) + new Vector3(seed, seed * 0.37f, 7f);
            float broad = MathF.Abs(CavernNoise.Gradient(p));
            float narrow = MathF.Abs(CavernNoise.Gradient(p * 1.9f + new Vector3(19f, 3f, 5f)));
            return 2.6f * (0.7f * broad + 0.3f * narrow) - 0.5f;
        }

        //The growth ledges: nought just under a lip, swelling the way the water runs to 1 on the next one's edge. `flow` grows
        //that way. The lips tilt and break round the body, since the phase wanders with the point
        private static float Ledge(Vector3 at, float flow, float period, float seed)
        {
            float phase = flow / period + 1.5f * CavernNoise.Fbm(new Vector3(at.X, at.Y * 0.35f, at.Z) * (0.9f / period) + new Vector3(seed, 0f, 3f), 2);
            float f = phase - MathF.Floor(phase);
            const float LIP = 0.80f;
            return f < LIP ? f / LIP * (f / LIP) : 1f - ShaderMath.SmoothStep(LIP, 1f, f);
        }

        //How far the body spreads where it leaves the rock: most at the surface, less over it by `reach`, and gone a little way
        //in, where rings that wide would cross each other at the bend of what carries the end
        private static float Skirt(float over, float reach) =>
            over > 0f ? MathF.Exp(-over / reach) : ShaderMath.SmoothStep(-1.6f, 0f, over);

        private static float Patch(Vector3 at, float scale, float seed) =>
            ShaderMath.SmoothStep(-0.15f, 0.25f, CavernNoise.Gradient(at * scale + new Vector3(seed, 41f, 2f)));

        #endregion

        //A stalactite (hanging) or a stalagmite (standing), down its axis from the end in the rock to the tip
        internal static void AddCone(CavernHanging s, bool standing, int seat, CavernDrawnRock rock, Part part)
        {
            int seats = Math.Clamp((int)MathF.Round(MathHelper.TwoPi * s.Girth / (FACET * seat)), 1, MOST_SEATS);
            int around = seat * seats;
            int bodyRings = Math.Clamp((int)(s.Length / RING), 8, MOST_RINGS);
            float spacing = s.Length / bodyRings;
            if (s.TurnLength > 0f) spacing = MathF.Min(spacing, s.TurnLength / 4f);
            int carried = s.Carry > 0f ? Math.Max(1, (int)MathF.Round(s.Carry / spacing)) : 0;

            //The last of the body rounds off: rings crowding towards the tip, each a slice of a cap as long as the tip is wide
            const int TIP_RINGS = 4;
            float cap = MathF.Min(standing ? s.Girth * 0.30f : 0.26f, s.Length * 0.2f);
            int rings = carried + bodyRings + TIP_RINGS;

            float perUnit = MathF.Min(0.95f, around / (MathHelper.TwoPi * s.Girth * 3.6f));
            Vector3 flowWay = standing ? -Vector3.UnitY : s.Direction;
            float ledgePeriod = standing ? 1.5f + 0.35f * s.Girth : 2.2f + 1.3f * (s.Seed % 1f);
            var grid = new Grid(around, rings + 1);
            Span<Vector3> points = stackalloc Vector3[around];
            Span<Vector3> polygon = stackalloc Vector3[seat];

            for (int r = 0; r <= rings; r++)
            {
                float back = r < carried ? s.Carry * (carried - r) / carried : 0f;
                float away = 0f, round = 1f;
                if (r >= carried)
                {
                    int b = r - carried;
                    if (b <= bodyRings) away = (s.Length - cap) * b / bodyRings;
                    else
                    {
                        float turn = (b - bodyRings) / (TIP_RINGS + 0.35f) * MathHelper.PiOver2;
                        away = s.Length - cap + cap * MathF.Sin(turn);
                        round = MathF.Cos(turn);
                    }
                }
                float t = away / s.Length;
                CavernGeometry.ConeRing(s, standing, t, back, points);
                Vector3 centre = s.Root + s.Direction * away;
                if (back > 0f) centre = s.CarryAt(back, out _);
                float along = away - back;

                //At the end the ring is the seat's, point for point and straight between them
                float fromEnd = s.Carry + along;
                float seated = 1f - ShaderMath.SmoothStep(0f, SEAT_BLEND, fromEnd);
                if (seated > 0f) CavernGeometry.ConeRing(s, standing, t, back, polygon);

                for (int a = 0; a < around; a++)
                {
                    Vector3 off = points[a] - centre;
                    float radius = MathF.Max(off.Length(), 1e-4f);
                    Vector3 radial = off / radius;
                    (float sin, float cos) = MathF.SinCos(a * MathHelper.TwoPi / around);

                    //Nothing is carved in a straw: the relief goes as the body thins
                    float room = ShaderMath.SmoothStep(0.18f, 0.55f, radius);
                    float ribs = Ribs(cos, sin, s.Girth, along, perUnit, standing ? 0.22f : 0.09f, s.Seed) * room;
                    float ledge = Ledge(points[a], standing ? -along : along, ledgePeriod, s.Seed);
                    float terraced = standing ? 0.55f + 0.45f * Patch(points[a], 0.3f, s.Seed) : Patch(points[a], 0.16f, s.Seed);
                    float relief = (standing ? 0.13f : 0.16f) * ribs + (standing ? 0.34f : 0.14f) * terraced * (ledge - 0.35f) * room;
                    Vector3 p = centre + radial * (radius * (1f + relief) * round);

                    //What drips off a ledge's edge hangs under it, where a rib reaches it
                    if (standing) p += flowWay * (0.42f * spacing * terraced * ledge * ledge * MathF.Max(0f, ribs + 0.3f) * round);

                    //The skirt: where it leaves the rock the body spreads over it
                    float over = Over(rock, p, standing);
                    float reach = 0.35f + 0.45f * s.Girth;
                    p += radial * (s.Girth * (standing ? 0.75f : 0.60f) * Skirt(over, reach) * (0.75f + 0.5f * MathF.Max(0f, ribs)) * (1f - seated));

                    if (seated > 0f) p = Vector3.Lerp(p, OnPolygon(polygon, a, seats), seated);
                    float cavity = Math.Clamp(0.5f + 0.42f * ribs + (standing ? 0.45f : 0.22f) * terraced * (ledge - 0.45f), 0f, 1f);
                    grid.Put(r, a, p, new Vector2(MathF.Max(t, 0f), s.Seed % 1f), cavity, Over(rock, p, standing), radius * round);
                }
            }

            Vector3 tip = s.Root + s.Direction * s.Length;
            Vector3 end = -s.Direction;
            if (carried > 0) s.CarryAt(s.Carry, out end);
            grid.Write(part, true, end, tip, s.Direction);
        }

        //A column, from its foot up to the head's end in the vault
        internal static void AddColumn(CavernColumn c, int seat, CavernDrawnRock rock, Part part)
        {
            int around = seat * COLUMN_SEATS;
            float height = c.Top - c.Bottom;
            int bodyRings = Math.Clamp((int)(height / COLUMN_RING), 24, MOST_COLUMN_RINGS);
            int carried = c.Carry > 0f ? Math.Max(1, (int)MathF.Round(c.Carry * bodyRings / height)) : 0;
            int rings = bodyRings + carried;

            float perUnit = around / (MathHelper.TwoPi * c.Girth * 4.2f);
            var grid = new Grid(around, rings + 1);
            Span<Vector3> points = stackalloc Vector3[around];
            Span<Vector3> polygon = stackalloc Vector3[seat];
            for (int r = 0; r <= rings; r++)
            {
                float t = Math.Min(r, bodyRings) / (float)bodyRings;
                float above = r > bodyRings ? c.Carry * (r - bodyRings) / carried : 0f;
                CavernGeometry.ColumnRing(c, t, above, points);
                float y = points[0].Y;
                Vector3 centre = Vector3.Zero;
                foreach (Vector3 p in points) centre += p;
                centre /= around;

                float fromEnd = (c.Top + c.Carry) - y;
                float seated = 1f - ShaderMath.SmoothStep(0f, SEAT_BLEND, fromEnd);
                if (seated > 0f) CavernGeometry.ColumnRing(c, t, above, polygon);

                for (int a = 0; a < around; a++)
                {
                    Vector3 off = points[a] - centre;
                    float radius = MathF.Max(off.Length(), 1e-4f);
                    Vector3 radial = off / radius;
                    (float sin, float cos) = MathF.SinCos(a * MathHelper.TwoPi / around);

                    //Organ pipes, and two sizes of ledge: tiers a dozen units high whose lip is a fringe, and the small terraces
                    //between them, most at the foot
                    float ribs = Ribs(cos, sin, c.Girth, y, perUnit, 0.05f, c.Seed);
                    float tier = Ledge(points[a], -y, 13f, c.Seed);
                    float tiered = Patch(points[a], 0.045f, c.Seed + 7f);
                    float ledge = Ledge(points[a], -y, 2.9f, c.Seed + 31f);
                    float terraced = MathF.Max(Patch(points[a], 0.07f, c.Seed), MathF.Exp(-t * 7f));
                    Vector3 p = centre + radial * (radius + 0.62f * ribs + (0.4f + 1.1f * tiered) * (tier - 0.35f) + 0.55f * terraced * (ledge - 0.35f));
                    float crest = MathF.Max(0f, ribs + 0.35f);
                    p.Y -= ((0.4f + 0.8f * tiered) * tier * tier * tier + 0.35f * terraced * ledge * ledge) * crest * (1f - seated);

                    float over = Over(rock, p, false);
                    p += radial * (1.8f * Skirt(over, 3f) * (0.6f + 0.6f * crest) * (1f - seated));

                    if (seated > 0f) p = Vector3.Lerp(p, OnPolygon(polygon, a, COLUMN_SEATS), seated);
                    float cavity = Math.Clamp(0.45f + 0.38f * ribs + 0.30f * (tier - 0.35f) + 0.35f * terraced * (ledge - 0.4f), 0f, 1f);
                    grid.Put(r, a, p, new Vector2(t, 2f + c.Seed % 1f), cavity, Over(rock, p, false), THICKEST);
                }
            }
            grid.Write(part, false, -Vector3.UnitY, null, Vector3.UnitY);
        }

        //The point of a seat's polygon at facet `a` of a ring that has `per` facets to each of the seat's: on its edges, straight
        private static Vector3 OnPolygon(ReadOnlySpan<Vector3> polygon, int a, int per)
        {
            int corner = a / per;
            return Vector3.Lerp(polygon[corner], polygon[(corner + 1) % polygon.Length], (a - corner * per) / (float)per);
        }

        //How far over the drawn rock a point stands: over the bed for what stands on it, inside the shell for what hangs
        private static float Over(CavernDrawnRock rock, Vector3 p, bool standing) =>
            standing ? p.Y - rock.BedHeight(p.X, p.Z) : -rock.DepthInShell(p);

        //One lathe's rings of points and what the shader is told of each
        private readonly struct Grid
        {
            private readonly int _around, _rings;
            private readonly Vector3[] _positions;
            private readonly Vector2[] _places;
            private readonly Color[] _told;

            public Grid(int around, int rings)
            {
                _around = around;
                _rings = rings;
                _positions = new Vector3[around * rings];
                _places = new Vector2[around * rings];
                _told = new Color[around * rings];
            }

            public void Put(int ring, int a, Vector3 p, Vector2 place, float cavity, float over, float radius)
            {
                int k = ring * _around + a;
                _positions[k] = p;
                _places[k] = place;
                _told[k] = new Color(cavity, Math.Clamp(over / CONTACT_REACH, 0f, 1f), Math.Clamp(radius / THICKEST, 0f, 1f), 1f);
            }

            //The rings as a shut mesh: the first ring's cap facing `first`, and at the other end a fan to `tip`, or a cap facing
            //`last`. `down` says which way round the rings' order and the facets' order make an outward normal (a cone's rings
            //are laid down its axis, a column's up)
            public void Write(Part part, bool down, Vector3 first, Vector3? tip, Vector3 last)
            {
                //A vertex's normal is its triangles' by their area: where a fringe folds over, the two neighbours across it say
                //nothing of the face between them
                var normals = new Vector3[_positions.Length];
                for (int r = 0; r < _rings - 1; r++)
                    for (int a = 0; a < _around; a++)
                    {
                        int v00 = r * _around + a, v10 = r * _around + (a + 1) % _around;
                        int v01 = v00 + _around, v11 = v10 + _around;
                        if (down) { Face(part, normals, v00, v01, v10); Face(part, normals, v10, v01, v11); }
                        else { Face(part, normals, v00, v10, v01); Face(part, normals, v10, v11, v01); }
                    }
                for (int k = 0; k < _positions.Length; k++)
                {
                    Vector3 normal = normals[k].LengthSquared() > 1e-12f ? Vector3.Normalize(normals[k]) : last;
                    part.Vertices.Add(new CavernDripstoneVertex(_positions[k], normal, _places[k], _told[k]));
                }

                Cap(part, 0, first, null);
                Cap(part, _rings - 1, last, tip);
            }

            //A triangle of the side, clockwise seen from outside, and its say in its corners' normals
            private void Face(Part part, Vector3[] normals, int a, int b, int c)
            {
                Add(part, a, b, c);
                Vector3 outward = Vector3.Cross(_positions[c] - _positions[a], _positions[b] - _positions[a]);
                normals[a] += outward;
                normals[b] += outward;
                normals[c] += outward;
            }

            private static void Add(Part part, int a, int b, int c)
            {
                part.Indices.Add(a);
                part.Indices.Add(b);
                part.Indices.Add(c);
            }

            //A fan over one ring, facing `shown`, to its own middle or to a tip
            private void Cap(Part part, int ring, Vector3 shown, Vector3? tip)
            {
                int start = part.Vertices.Count;
                Vector3 centre = Vector3.Zero;
                for (int a = 0; a < _around; a++)
                {
                    int k = ring * _around + a;
                    centre += _positions[k];
                    part.Vertices.Add(new CavernDripstoneVertex(_positions[k], tip == null ? shown : part.Vertices[k].Normal, _places[k], _told[k]));
                }
                centre = tip ?? centre / _around;
                int last = ring * _around;
                part.Vertices.Add(new CavernDripstoneVertex(centre, shown, _places[last], _told[last]));

                Vector3 turn = Vector3.Cross(_positions[last + 1] - centre, _positions[last + 2] - centre);
                bool flip = Vector3.Dot(turn, shown) > 0f;
                for (int a = 0; a < _around; a++)
                {
                    int p = start + a, q = start + (a + 1) % _around;
                    Add(part, start + _around, flip ? q : p, flip ? p : q);
                }
            }
        }
    }

    /// <summary>A sculpted formation's vertex (#1460): its point and normal, how far along the body it is and the body's roll
    /// (<see cref="CavernGeometry.BuildFormations"/>' own two), and in a colour what the shader lights it by: how far out of
    /// the relief it stands (0 in a crease, 1 on a crest), how far over the rock (over
    /// <see cref="CavernDripstone.CONTACT_REACH"/>) and how thick the body is there (over
    /// <see cref="CavernDripstone.THICKEST"/>).</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct CavernDripstoneVertex : IVertexType
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector2 Place;
        public Color Told;

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(32, VertexElementFormat.Color, VertexElementUsage.Color, 0));

        public CavernDripstoneVertex(Vector3 position, Vector3 normal, Vector2 place, Color told)
        {
            Position = position;
            Normal = normal;
            Place = place;
            Told = told;
        }

        readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }
}
