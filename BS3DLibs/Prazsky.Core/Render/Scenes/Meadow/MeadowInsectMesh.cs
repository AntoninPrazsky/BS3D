using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The bumblebee and the butterfly High and Ultra draw near the lens (#1421): the geometry of one of each, which
    /// <c>Meadow/InsectDetail.fxh</c> poses in the flights the simple models fly (<see cref="MeadowBees"/>,
    /// <see cref="MeadowButterflies"/>).
    /// <para>
    /// <b>The frame.</b> x is towards the head, y the insect's own up, z to its side. A bee's unit is half its body's length,
    /// the butterfly's a wing's reach. The texture coordinate is no picture's: x says which part a vertex is of
    /// (<see cref="ABDOMEN"/> and on), y how far out it lies in the fur (0 the skin, 1 the hairs' tips) or along a limb; on a
    /// wing x is how far out from the root (0 to 1, a hindwing's 2 more) and y how far round from the leading edge to the inner
    /// one, which is what its veins and its pattern are drawn by.
    /// </para>
    /// <para>
    /// <b>The fur is shells</b>: each furred part again and again a little further out and combed a little back, the shader
    /// keeping of each shell only where a hair passes through it. So the coat is soft at its outline and has depth, for a few
    /// hundred triangles a shell. The bodies are closed; the wings are single sheets, drawn from both sides.
    /// </para>
    /// </summary>
    internal static class MeadowInsectMesh
    {
        //The parts, as the shader reads them (InsectDetail.fxh)
        internal const int ABDOMEN = 0, THORAX = 1, HEAD = 2, EYE = 3, ANTENNA = 4, LEG = 5;   //the six legs are 5 to 10

        /// <summary>The fur's shells over a bee's abdomen and thorax, the skin under them not counted.</summary>
        internal const int BEE_SHELLS = 7;

        /// <summary>The fur's shells over a butterfly's thorax.</summary>
        internal const int BUTTERFLY_SHELLS = 4;

        /// <summary>What a hindwing's x is over a forewing's (InsectDetail.fxh's own, the same).</summary>
        internal const float HIND_WING = 2f;

        /// <summary>How far under its middle a bee's feet stand, in half lengths: BEE_GIRTH in <c>Meadow/Bees.fxh</c>, which
        /// holds its middle so far over the flower.</summary>
        internal const float BEE_FEET = -0.62f;

        /// <summary>A mesh's vertices and triangles, before a device has them.</summary>
        internal sealed class Geometry
        {
            public readonly List<VertexPositionNormalTexture> Vertices = new();
            public readonly List<short> Indices = new();

            public int Triangles => Indices.Count / 3;

            public UploadedMesh Upload(GraphicsDevice device)
            {
                float reach = 0f;
                foreach (VertexPositionNormalTexture vertex in Vertices) reach = MathF.Max(reach, vertex.Position.Length());
                return new UploadedMesh(device, Vertices, Indices, new BoundingSphere(Vector3.Zero, reach));
            }

            public int Add(Vector3 position, Vector3 normal, float part, float share)
            {
                Vertices.Add(new VertexPositionNormalTexture(position, normal, new Vector2(part, share)));
                return Vertices.Count - 1;
            }

            //A triangle clockwise seen from the side its vertices' normals point to, whichever way round it is handed in
            public void Triangle(int a, int b, int c)
            {
                Vector3 pa = Vertices[a].Position;
                Vector3 face = Vector3.Cross(Vertices[b].Position - pa, Vertices[c].Position - pa);
                if (Vector3.Dot(face, Vertices[a].Normal + Vertices[b].Normal + Vertices[c].Normal) > 0f) (b, c) = (c, b);
                Indices.Add((short)a);
                Indices.Add((short)b);
                Indices.Add((short)c);
            }
        }

        /// <summary>
        /// A bumblebee without its wings: a furred abdomen, thorax and head, two eyes, two elbowed antennae and six jointed legs
        /// that reach down to what it sits on (<see cref="BEE_FEET"/>).
        /// </summary>
        internal static Geometry BeeBody()
        {
            var mesh = new Geometry();
            Fur(mesh, new Vector3(-0.42f, 0.00f, 0f), new Vector3(0.58f, 0.44f, 0.48f), 9, 14, ABDOMEN, BEE_SHELLS, 0.115f);
            Fur(mesh, new Vector3(0.33f, 0.07f, 0f), new Vector3(0.36f, 0.37f, 0.40f), 8, 14, THORAX, BEE_SHELLS, 0.15f);
            Fur(mesh, new Vector3(0.79f, -0.06f, 0f), new Vector3(0.17f, 0.23f, 0.25f), 6, 10, HEAD, 3, 0.07f);

            for (int side = -1; side <= 1; side += 2)
            {
                Ellipsoid(mesh, new Vector3(0.83f, -0.02f, side * 0.215f), new Vector3(0.10f, 0.155f, 0.065f), 5, 8, EYE, 0f, 0f);
                //The antenna: the scape up and out, the longer flagellum on from its elbow
                Tube(mesh, ANTENNA, 4,
                    (new Vector3(0.90f, 0.08f, side * 0.08f), 0.024f), (new Vector3(1.06f, 0.24f, side * 0.17f), 0.021f),
                    (new Vector3(1.22f, 0.20f, side * 0.26f), 0.026f), (new Vector3(1.34f, 0.10f, side * 0.33f), 0.020f));

                //The legs, fore, middle and hind: out of the thorax, up to the knee, down to the foot and along the ground. The hind
                //ones are the stoutest, and carry the pollen (the shader's)
                Leg(mesh, LEG + (side < 0 ? 0 : 3), side, 0.52f, 0.70f, 0.86f, 0.98f, 0.030f);
                Leg(mesh, LEG + (side < 0 ? 1 : 4), side, 0.34f, 0.36f, 0.34f, 0.32f, 0.032f);
                Leg(mesh, LEG + (side < 0 ? 2 : 5), side, 0.16f, -0.08f, -0.28f, -0.42f, 0.042f);
            }
            return mesh;
        }

        private static void Leg(Geometry mesh, int part, int side, float hip, float knee, float ankle, float toe, float stout)
        {
            Tube(mesh, part, 4,
                (new Vector3(hip, -0.18f, side * 0.20f), stout), (new Vector3(knee, -0.16f, side * 0.56f), stout * 1.1f),
                (new Vector3(ankle, BEE_FEET + 0.07f, side * 0.70f), stout), (new Vector3(toe, BEE_FEET + 0.015f, side * 0.80f), stout * 0.45f));
        }

        /// <summary>
        /// A bumblebee's four wings, spread flat: the long forewing and the short hindwing of each side. The shader folds them back
        /// over the abdomen, or fans them out in the blur of their beat.
        /// </summary>
        internal static Geometry BeeWings()
        {
            var mesh = new Geometry();
            for (int side = -1; side <= 1; side += 2)
            {
                BeeWing(mesh, side, hind: false, length: 1.18f, chord: 0.42f, rows: 9, columns: 10);
                BeeWing(mesh, side, hind: true, length: 0.78f, chord: 0.32f, rows: 6, columns: 5);
            }
            return mesh;
        }

        private static void BeeWing(Geometry mesh, int side, bool hind, float length, float chord, int rows, int columns)
        {
            Sheet(mesh, side, hind, rows, columns, (out01, round) =>
            {
                //Narrow at the root, widest two thirds out, round at the tip; its leading edge nearly straight
                float t = 0.10f + 0.90f * out01;
                float wide = chord * MathF.Sqrt(MathF.Max(1f - (2f * t - 1f) * (2f * t - 1f), 0f)) * (0.35f + 0.65f * out01);
                float lead = 0.06f * MathF.Sin(MathF.PI * out01) - (hind ? 0.16f : 0f);
                return new Vector3(BEE_WING_ROOT.X + lead + wide * (0.25f - round), BEE_WING_ROOT.Y - (hind ? 0.012f : 0f),
                    BEE_WING_ROOT.Z + out01 * length);
            });
        }

        /// <summary>Where a bee's wing is rooted, on its right (InsectDetail.fxh's own, the same).</summary>
        internal static readonly Vector3 BEE_WING_ROOT = new(0.28f, 0.44f, 0.17f);

        /// <summary>
        /// A butterfly without its wings: a slim abdomen, a furred thorax, a head with two eyes, and two antennae with their clubs.
        /// </summary>
        internal static Geometry ButterflyBody()
        {
            var mesh = new Geometry();
            Ellipsoid(mesh, new Vector3(-0.20f, -0.012f, 0f), new Vector3(0.23f, 0.040f, 0.038f), 9, 8, ABDOMEN, 0f, 0f);
            Fur(mesh, new Vector3(0.07f, 0f, 0f), new Vector3(0.115f, 0.050f, 0.046f), 7, 10, THORAX, BUTTERFLY_SHELLS, 0.026f);
            Ellipsoid(mesh, new Vector3(0.200f, 0.002f, 0f), new Vector3(0.036f, 0.033f, 0.034f), 5, 8, HEAD, 0f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                Ellipsoid(mesh, new Vector3(0.210f, 0.004f, side * 0.026f), new Vector3(0.021f, 0.023f, 0.016f), 4, 6, EYE, 0f, 0f);
                Tube(mesh, ANTENNA, 4,
                    (new Vector3(0.225f, 0.022f, side * 0.010f), 0.0050f), (new Vector3(0.360f, 0.085f, side * 0.085f), 0.0042f),
                    (new Vector3(0.480f, 0.125f, side * 0.155f), 0.0042f), (new Vector3(0.505f, 0.128f, side * 0.170f), 0.0105f),
                    (new Vector3(0.545f, 0.128f, side * 0.190f), 0.0080f));
            }
            return mesh;
        }

        //A wing's outline from its leading edge round to its inner one, x along the body and y out from it, in the wing's reach.
        //Sampled evenly along the list by a Catmull-Rom curve through it, each sample the end of a ray from the root
        private static readonly Vector2 FORE_ROOT = new(0.08f, 0.03f), HIND_ROOT = new(-0.01f, 0.03f);
        private static readonly Vector2[] FORE_WING =
            { new(0.56f, 0.90f), new(0.50f, 0.99f), new(0.38f, 0.97f), new(0.26f, 0.90f), new(0.14f, 0.82f), new(0.03f, 0.73f), new(-0.06f, 0.62f) };
        private static readonly Vector2[] HIND_WING_OUTLINE =
            { new(0.06f, 0.62f), new(-0.08f, 0.73f), new(-0.24f, 0.75f), new(-0.40f, 0.69f), new(-0.53f, 0.57f), new(-0.60f, 0.41f), new(-0.58f, 0.23f), new(-0.45f, 0.07f) };

        /// <summary>
        /// A butterfly's four wings, spread flat, the hindwings a little under the forewings. The shader swings them and bends their
        /// tips.
        /// </summary>
        internal static Geometry ButterflyWings()
        {
            var mesh = new Geometry();
            for (int side = -1; side <= 1; side += 2)
            {
                ButterflyWing(mesh, side, hind: false, FORE_ROOT, FORE_WING, bow: 0.055f, scallop: 0.010f);
                ButterflyWing(mesh, side, hind: true, HIND_ROOT, HIND_WING_OUTLINE, bow: 0.03f, scallop: 0.030f);
            }
            return mesh;
        }

        private static void ButterflyWing(Geometry mesh, int side, bool hind, Vector2 root, Vector2[] outline, float bow, float scallop)
        {
            const int COLUMNS = 16;
            Sheet(mesh, side, hind, 6, COLUMNS, (out01, round) =>
            {
                Vector2 rim = Curve(outline, round);
                //The rim draws in between the veins' ends (every other column), and the leading edge bows forward
                float draw = (int)MathF.Round(round * COLUMNS) % 2 == 1 ? scallop : 0f;
                Vector2 at = Vector2.Lerp(root, rim, out01 * (1f - draw * out01));
                at.X += bow * 4f * out01 * (1f - out01) * (1f - round) * (1f - round);
                return new Vector3(at.X, hind ? 0.010f : 0.020f, at.Y);
            });
        }

        private static Vector2 Curve(Vector2[] points, float share)
        {
            float at = MathHelper.Clamp(share, 0f, 1f) * (points.Length - 1);
            int i = Math.Min((int)at, points.Length - 2);
            return Vector2.CatmullRom(points[Math.Max(i - 1, 0)], points[i], points[i + 1], points[Math.Min(i + 2, points.Length - 1)], at - i);
        }

        //One wing, facing up: rows out from the root and columns round from the leading edge, `place` on the right side
        private static void Sheet(Geometry mesh, int side, bool hind, int rows, int columns, Func<float, float, Vector3> place)
        {
            int first = mesh.Vertices.Count;
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= columns; j++)
                {
                    float out01 = i / (float)rows, round = j / (float)columns;
                    Vector3 at = place(out01, round);
                    at.Z *= side;
                    mesh.Add(at, Vector3.Up, out01 + (hind ? HIND_WING : 0f), round);
                }
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < columns; j++)
                {
                    int a = first + i * (columns + 1) + j, b = a + 1, c = a + columns + 1, d = c + 1;
                    if (mesh.Vertices[a].Position != mesh.Vertices[b].Position) mesh.Triangle(a, b, c);
                    if (mesh.Vertices[c].Position != mesh.Vertices[d].Position) mesh.Triangle(b, d, c);
                }
        }

        //A part and its fur: the skin, then `shells` more of it out to `length`
        private static void Fur(Geometry mesh, Vector3 centre, Vector3 radii, int rings, int around, int part, int shells, float length)
        {
            for (int shell = 0; shell <= shells; shell++)
                Ellipsoid(mesh, centre, radii, rings, around, part, shell / (float)shells, length);
        }

        //A closed ellipsoid with its poles on the body's axis, grown by the fur's share of its length along the normal and combed back
        private static void Ellipsoid(Geometry mesh, Vector3 centre, Vector3 radii, int rings, int around, int part, float shell, float fur)
        {
            int Point(float polar, float turn)
            {
                var on = new Vector3(MathF.Cos(polar), MathF.Sin(polar) * MathF.Cos(turn), MathF.Sin(polar) * MathF.Sin(turn));
                Vector3 normal = Vector3.Normalize(on / radii);
                Vector3 at = centre + on * radii + normal * (fur * shell) - Vector3.UnitX * (0.35f * fur * shell * shell);
                return mesh.Add(at, normal, part, shell);
            }

            int nose = Point(0f, 0f);
            int first = mesh.Vertices.Count;
            for (int i = 1; i < rings; i++)
                for (int j = 0; j < around; j++) Point(MathF.PI * i / rings, MathHelper.TwoPi * j / around);
            int tail = Point(MathF.PI, 0f);

            for (int j = 0; j < around; j++)
            {
                int k = (j + 1) % around;
                mesh.Triangle(nose, first + j, first + k);
                for (int i = 0; i < rings - 2; i++)
                {
                    int a = first + i * around + j, b = first + i * around + k;
                    mesh.Triangle(a, b, a + around);
                    mesh.Triangle(b, b + around, a + around);
                }
                int last = first + (rings - 2) * around;
                mesh.Triangle(tail, last + j, last + k);
            }
        }

        //A closed tube through points, each with its radius: a limb, y of its texture coordinate how far along it
        private static void Tube(Geometry mesh, int part, int sides, params (Vector3 At, float Radius)[] points)
        {
            int first = mesh.Vertices.Count;
            Vector3 across = Vector3.Zero;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 along = Vector3.Normalize(points[Math.Min(i + 1, points.Length - 1)].At - points[Math.Max(i - 1, 0)].At);
                across = Vector3.Normalize(Vector3.Cross(along, i == 0 ? Vector3.UnitY : Vector3.Cross(across, along)));
                if (i == 0) across = Vector3.Normalize(Vector3.Cross(along, across));
                Vector3 up = Vector3.Cross(along, across);
                for (int j = 0; j < sides; j++)
                {
                    float turn = MathHelper.TwoPi * j / sides;
                    Vector3 off = across * MathF.Cos(turn) + up * MathF.Sin(turn);
                    mesh.Add(points[i].At + off * points[i].Radius, off, part, i / (float)(points.Length - 1));
                }
            }
            for (int i = 0; i < points.Length - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = first + i * sides + j, b = first + i * sides + (j + 1) % sides;
                    mesh.Triangle(a, b, a + sides);
                    mesh.Triangle(b, b + sides, a + sides);
                }
            foreach (int end in new[] { 0, points.Length - 1 })
            {
                Vector3 facing = Vector3.Normalize(points[end].At - points[end == 0 ? 1 : end - 1].At);
                int cap = mesh.Add(points[end].At + facing * (0.5f * points[end].Radius), facing, part, end == 0 ? 0f : 1f);
                for (int j = 0; j < sides; j++) mesh.Triangle(cap, first + end * sides + j, first + end * sides + (j + 1) % sides);
            }
        }
    }
}
