using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>The island sits IN the ground</b> (#608): a bank of earth and turf round the island's foot, geometry and not a
    /// texture (the owner's standing ruling on the island). His report, from the meadow's intro: <i>"an oval is visible
    /// under the island — it does not sink into the ground, a proper seam is missing"</i>. The drum stopped on the grass
    /// with a hard line and a dark band under it, and nothing joined the two.
    /// <para>
    /// <b>Built in world space, off the scene's own ground</b>: the bank's inner edge rides up the drum a little above the
    /// foot, and its outer edge dips just under the terrain the ground mirror reports at that point, so it meets whatever
    /// relief the scene has round the island (the meadow's basin runs a unit and a half either way) without a gap or a
    /// lip. Nothing about the island moves: its radius, top, floor and the terrain hole are what they were; the bank is
    /// drawn over the seam and its inner ring is inside the drum's face where the drum hides it.
    /// </para>
    /// </summary>
    internal static class IslandBerm
    {
        /// <summary>
        /// A bank's mesh, a type of its own so <c>Tools/WindingCheck --openness</c> names it (#974): a bank is open at both rims on
        /// purpose, the inner one inside the drum and the outer one under the ground it was built off, so neither is a hole.
        /// </summary>
        internal sealed class BermMesh : UploadedMesh
        {
            public BermMesh(GraphicsDevice device, List<VertexPositionNormalTexture> v, List<short> idx, BoundingSphere bounds)
                : base(device, v, idx, bounds)
            {
            }
        }

        //The bank's section, from the drum out: radius, and height over the ground (or, for the first ring, over the
        //island's foot). The inner ring sits inside the drum's face at the foot, the outer ones slope down onto the field.
        private static readonly (float Radius, float Above)[] SECTION =
        {
            (ArenaIsland.RADIUS - 0.35f, 1.35f),
            (ArenaIsland.RADIUS + 0.5f, 1.05f),
            (ArenaIsland.RADIUS + 1.2f, 0.75f),
            (ArenaIsland.RADIUS + 2.6f, 0.30f),
            (ArenaIsland.RADIUS + 4.4f, -0.25f),
        };

        /// <summary>
        /// Where the earth ends and the turf begins, as a ring of <see cref="SECTION"/>: the bank is two meshes, the
        /// earthen band against the drum and the turf over the rest, because the plant material takes one colour a
        /// draw — and one colour for the whole bank, darker than the field, read as a mat laid round the island.
        /// </summary>
        public const int EARTH_TO = 2;

        /// <summary>The rings of <see cref="SECTION"/>: the cover spans <see cref="EARTH_TO"/> to <c>RINGS - 1</c>.</summary>
        public static int RINGS => SECTION.Length;

        private const int SEGMENTS = 128;

        /// <summary>The island's foot, where the drum meets the ground it was built to stand on.</summary>
        private const float FOOT_Y = ArenaIsland.TOP_Y - ArenaIsland.EDGE_HEIGHT;

        /// <param name="height">The scene's ground at a world point (its <see cref="TerrainMirror"/>).</param>
        /// <param name="seed">Rolls the bank's wander, so no two scenes wear the same one.</param>
        /// <param name="fromRing">The first ring of <see cref="SECTION"/> this mesh spans (0 for the earthen band,
        /// <see cref="EARTH_TO"/> for the turf).</param>
        /// <param name="toRing">The last ring it spans.</param>
        public static BermMesh Build(GraphicsDevice device, Func<float, float, float> height, int seed, int fromRing, int toRing)
        {
            (List<VertexPositionNormalTexture> v, List<short> idx) = Geometry(height, seed, fromRing, toRing);
            return new BermMesh(device, v, idx, new BoundingSphere(new Vector3(0f, FOOT_Y, 0f), ArenaIsland.RADIUS + 9f));
        }

        /// <summary>The vertices and indices <see cref="Build"/> uploads, with no device.</summary>
        internal static (List<VertexPositionNormalTexture> Vertices, List<short> Indices) Geometry(
            Func<float, float, float> height, int seed, int fromRing, int toRing)
        {
            int rings = SECTION.Length;
            Vector3[,] positions = Positions(height, seed);

            //Normals off the surface itself: the cross of the two grid directions, averaged into each vertex
            var normals = new Vector3[rings, SEGMENTS + 1];
            for (int r = 0; r < rings; r++)
                for (int s = 0; s <= SEGMENTS; s++)
                {
                    Vector3 around = positions[r, Math.Min(s + 1, SEGMENTS)] - positions[r, Math.Max(s - 1, 0)];
                    Vector3 outward = positions[Math.Min(r + 1, rings - 1), s] - positions[Math.Max(r - 1, 0), s];
                    Vector3 n = Vector3.Cross(around, outward);
                    if (n.Y < 0f) n = -n;
                    normals[r, s] = Vector3.Normalize(n);
                }

            var v = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            for (int r = 0; r < rings; r++)
                for (int s = 0; s <= SEGMENTS; s++)
                    v.Add(new VertexPositionNormalTexture(positions[r, s], normals[r, s], new Vector2(0f, 0f)));

            //Wound clockwise seen from above (the project's convention: (b - a) x (c - a) points away from the viewer)
            void Tri(int a, int b, int c)
            {
                Vector3 pa = v[a].Position, pb = v[b].Position, pc = v[c].Position;
                if (Vector3.Cross(pb - pa, pc - pa).Y > 0f) (b, c) = (c, b);
                idx.Add((short)a); idx.Add((short)b); idx.Add((short)c);
            }

            for (int r = fromRing; r < toRing; r++)
                for (int s = 0; s < SEGMENTS; s++)
                {
                    int i00 = r * (SEGMENTS + 1) + s, i01 = i00 + 1;
                    int i10 = i00 + SEGMENTS + 1, i11 = i10 + 1;
                    Tri(i00, i10, i11);
                    Tri(i00, i11, i01);
                }

            return (v, idx);
        }

        //Every vertex of the bank, ring by ring from the drum out, the last of each ring its first again
        private static Vector3[,] Positions(Func<float, float, float> height, int seed)
        {
            var positions = new Vector3[RINGS, SEGMENTS + 1];
            for (int s = 0; s <= SEGMENTS; s++)
                for (int r = 0; r < RINGS; r++)
                    positions[r, s] = RingPoint(height, seed, MathHelper.TwoPi * s / SEGMENTS, r);
            return positions;
        }

        /// <summary>
        /// The bank as its meshes draw it (#1454): the height of the triangle over a world point, or negative infinity past the
        /// bank's outer edge. <see cref="SurfaceY"/> follows the curve the triangles are cut from, and a stone's rim is held to
        /// hundredths. Nearer the axis than the inner ring, which is inside the drum, it goes on level: the drum hides what is there.
        /// A caller takes the larger of this and its ground as drawn.
        /// </summary>
        public static Func<float, float, float> Drawn(Func<float, float, float> height, int seed)
        {
            Vector3[,] at = Positions(height, seed);

            //Which side of the line from a to b a point lies on: the axis is on the positive side of every ring's
            static float Side(Vector3 a, Vector3 b, float x, float z) => (b.X - a.X) * (z - a.Z) - (b.Z - a.Z) * (x - a.X);

            static float On(Vector3 a, Vector3 b, Vector3 c, float x, float z)
            {
                float whole = Side(a, b, c.X, c.Z);
                return a.Y + ((b.Y - a.Y) * Side(c, a, x, z) + (c.Y - a.Y) * Side(a, b, x, z)) / whole;
            }

            return (x, z) =>
            {
                float turn = MathF.Atan2(z, x) / MathHelper.TwoPi;
                float around = (turn < 0f ? turn + 1f : turn) * SEGMENTS;
                int s = Math.Min((int)around, SEGMENTS - 1);
                if (Side(at[0, s], at[0, s + 1], x, z) >= 0f) return MathHelper.Lerp(at[0, s].Y, at[0, s + 1].Y, around - s);

                for (int r = 1; r < RINGS; r++)
                    if (Side(at[r, s], at[r, s + 1], x, z) >= 0f)
                        //The two triangles of a quad meet on the line from its inner first corner to its outer second (Geometry)
                        return Side(at[r - 1, s], at[r, s + 1], x, z) * Side(at[r - 1, s], at[r, s + 1], at[r, s].X, at[r, s].Z) >= 0f
                            ? On(at[r - 1, s], at[r, s], at[r, s + 1], x, z)
                            : On(at[r - 1, s], at[r, s + 1], at[r - 1, s + 1], x, z);
                return float.NegativeInfinity;
            };
        }

        /// <summary>
        /// Ring <paramref name="ring"/> of <see cref="SECTION"/> at angle <paramref name="a"/> round the island. The
        /// bank wanders: wider and higher in places, a slump here and there, off a few sines round the ring.
        /// </summary>
        private static Vector3 RingPoint(Func<float, float, float> height, int seed, float a, int ring)
        {
            float phase = Phase(seed);
            (float sin, float cos) = MathF.SinCos(a);
            float spread = Spread(phase, a);
            float lift = 1f + 0.25f * MathF.Sin(a * 5f + phase * 1.7f) + 0.15f * MathF.Sin(a * 11f + phase * 0.9f);

            (float radius, float above) = SECTION[ring];
            float rad = ring == 0 ? radius : ArenaIsland.RADIUS + (radius - ArenaIsland.RADIUS) * spread;
            float x = cos * rad, z = sin * rad;
            float ground = height(x, z);
            float y = ring == 0
                ? MathF.Max(ground, FOOT_Y) + above * lift
                : ground + (above > 0f ? above * lift : above);
            return new Vector3(x, y, z);
        }

        /// <summary>
        /// The bank's surface over a world point, or negative infinity off it — for whatever is planted near the
        /// island to stand ON the bank rather than inside it (#608's reference pass: tufts against the wall, stones
        /// at its foot). A caller takes the larger of this and its ground. Linear across each ring, like the mesh.
        /// </summary>
        public static float SurfaceY(Func<float, float, float> height, int seed, float x, float z)
        {
            float d = MathF.Sqrt(x * x + z * z);
            if (d > ArenaIsland.RADIUS + (SECTION[^1].Radius - ArenaIsland.RADIUS) * 1.6f) return float.NegativeInfinity;

            float a = MathF.Atan2(z, x);
            Vector3 inner = RingPoint(height, seed, a, 0);
            float innerR = MathF.Sqrt(inner.X * inner.X + inner.Z * inner.Z);
            if (d < innerR) return float.NegativeInfinity;

            for (int r = 1; r < SECTION.Length; r++)
            {
                Vector3 outer = RingPoint(height, seed, a, r);
                float outerR = MathF.Sqrt(outer.X * outer.X + outer.Z * outer.Z);
                if (d <= outerR) return MathHelper.Lerp(inner.Y, outer.Y, (d - innerR) / MathF.Max(outerR - innerR, 1e-4f));
                inner = outer;
                innerR = outerR;
            }
            return float.NegativeInfinity;
        }

        /// <summary>The phase the bank's wander takes from its seed: what a shader drawing beside the bank is handed
        /// (<c>BankCover.fxh</c>'s <c>BankCoverPhase</c>, #983).</summary>
        public static float Phase(int seed) => seed * 0.6180339f;

        //How far the bank reaches out at angle a, as a multiple of each ring's offset from the drum (BankCover.fxh repeats it)
        private static float Spread(float phase, float a) =>
            1f + 0.35f * MathF.Sin(a * 3f + phase) + 0.2f * MathF.Sin(a * 7f + phase * 2.3f);

        /// <summary>
        /// How far from the island's centre, at <paramref name="angle"/> round it, the bank of <paramref name="seed"/> surely
        /// stands over the ground it was built off (#983): <see cref="COVER_REACH"/> times its wander, inside its fourth ring.
        /// A scene that draws the bank as its own ground turns its terrain away inside this line (<c>BankCover.fxh</c>'s
        /// <c>UnderBank</c>, the shader's twin of this), so the ground there is shaded once and not twice.
        /// </summary>
        public static float CoverRadius(int seed, float angle) => ArenaIsland.RADIUS + COVER_REACH * Spread(Phase(seed), angle);

        /// <summary>The cover's reach as a multiple of the wander (<c>BankCover.fxh</c>'s <c>BANK_COVER_REACH</c>): the fourth
        /// ring is 2.6 out and still 0.3 times its lift over the ground, and the margin is for the mesh's straight segments.</summary>
        public const float COVER_REACH = 2.4f;

        /// <summary>A point on the bank's middle, for a stone or a tuft set into it: its radius from the arena's centre.</summary>
        public const float STONE_RADIUS_MIN = ArenaIsland.RADIUS + 1.2f, STONE_RADIUS_MAX = ArenaIsland.RADIUS + 3.2f;
    }
}
