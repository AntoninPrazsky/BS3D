using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The coconut palm of a far shore (#1218, <see cref="TropicalFarStand"/>): a thin trunk and a burst of arching fronds, at about a
    /// hundred triangles, in a far stand's units (<see cref="StandTreeVertex"/>, <c>StandTree.fxh</c>). Three hundred units out a whole
    /// palm is some fifty pixels tall at 1080 rows, so what it has to carry is its outline: the fronds apart from one another, each
    /// rising from the trunk's top and falling to its tip, the lower ones hanging.
    /// <para>
    /// A frond is a shut solid, a spindle of three sides bent at its middle, and every part is shut and wound clockwise seen from
    /// outside (<c>Tools/WindingCheck</c>).
    /// </para>
    /// </summary>
    public sealed class StandPalmMesh : IProceduralMesh, IDisposable
    {
        /// <inheritdoc/>
        public VertexBuffer VertexBuffer { get; private set; }

        /// <inheritdoc/>
        public IndexBuffer IndexBuffer { get; private set; }

        /// <inheritdoc/>
        public int PrimitiveCount { get; }

        /// <summary>Of the mesh in its own units, which an instance scales by three figures: a host culls by its instances' bounds, not by this.</summary>
        public BoundingSphere BoundingSphere { get; }

        /// <summary>The furthest a frond reaches from the trunk's top, in crown radii, for a host's culling bounds.</summary>
        public const float WIDEST = 1.15f;

        /// <summary>The rolls of fronds a stand draws, half its palms each.</summary>
        public static readonly int[] ROLLS = { 121801, 121802 };

        private const int FRONDS = 13, TRUNK_SIDES = 4;

        //The trunk's radius in crown radii, at its foot and under the crown
        private const float TRUNK_FOOT = 0.075f, TRUNK_TOP = 0.045f;

        //How tall the trunk is in crown radii where a face's facing is judged
        private const float AUTHORED_TRUNK = 2.4f;

        /// <param name="device">The device the mesh lives on.</param>
        /// <param name="seed">Rolls the fronds.</param>
        public StandPalmMesh(GraphicsDevice device, int seed)
        {
            var vertices = new List<StandTreeVertex>();
            var indices = new List<int>();
            var rng = new Random(seed);

            //A triangle facing away from `inside`: wound so its (b - a) x (c - a) points into the mesh (CLAUDE.md's winding). Corners
            //are in crown radii from the trunk's top; a share of -1 is a corner on the ground, 0 one that hangs from the crown
            void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, float sa, float sb, float sc, Func<Vector3, Vector3, (Vector3 Normal, float Material, float Light)> look)
            {
                Vector3 face = Vector3.Normalize(Vector3.Cross(b - a, c - a));
                if (Vector3.Dot(face, (a + b + c) / 3f - inside) > 0f) (b, c, sb, sc) = (c, b, sc, sb);
                else face = -face;
                foreach ((Vector3 at, float share) in new[] { (a, sa), (b, sb), (c, sc) })
                {
                    (Vector3 normal, float material, float light) = look(at, face);
                    indices.Add(vertices.Count);
                    vertices.Add(new StandTreeVertex(at, normal, new Vector4(material, light, share, share < 0f ? 0f : at.Y)));
                }
            }

            //--- The trunk, from the ground to the crown, shut at both ends
            static (Vector3, float, float) Bark(Vector3 at, Vector3 face) => (face, StandTreeVertex.BARK, at.Y < 0f ? 1f : 0.6f);
            Vector3 foot = Vector3.Down * AUTHORED_TRUNK;
            for (int i = 0; i < TRUNK_SIDES; i++)
            {
                float a0 = i * MathHelper.TwoPi / TRUNK_SIDES, a1 = (i + 1) * MathHelper.TwoPi / TRUNK_SIDES;
                Vector3 n0 = new(MathF.Cos(a0), 0f, MathF.Sin(a0)), n1 = new(MathF.Cos(a1), 0f, MathF.Sin(a1));
                Vector3 b0 = n0 * TRUNK_FOOT + foot, b1 = n1 * TRUNK_FOOT + foot, t0 = n0 * TRUNK_TOP, t1 = n1 * TRUNK_TOP, middle = foot * 0.5f;
                Triangle(b0, b1, t1, middle, -1f, -1f, 0f, Bark);
                Triangle(b0, t1, t0, middle, -1f, 0f, 0f, Bark);
                Triangle(b0, b1, foot, middle, -1f, -1f, -1f, Bark);
                Triangle(t0, t1, Vector3.Zero, middle, 0f, 0f, 0f, Bark);
            }

            //--- The fronds, by the golden angle so there is no gap and no seam: the young ones standing, the old ones hanging
            for (int f = 0; f < FRONDS; f++)
            {
                float age = (f + 0.5f) / FRONDS;
                float bearing = f * 2.39996f + 0.5f * ((float)rng.NextDouble() - 0.5f), reach = MathHelper.Lerp(0.78f, 1.05f, (float)rng.NextDouble());
                Vector3 outward = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing)), side = new(-outward.Z, 0f, outward.X);

                Vector3 root = outward * 0.02f + Vector3.Up * 0.02f;
                Vector3 bend = outward * (0.5f * reach) + Vector3.Up * MathHelper.Lerp(0.46f, -0.02f, age);
                Vector3 tip = outward * (reach * MathHelper.Lerp(0.95f, 0.85f, age)) + Vector3.Up * MathHelper.Lerp(0.22f, -0.62f, age);

                //Its middle: a wide flat roof, the leaves falling either side of the midrib
                Vector3 left = bend + side * 0.15f - Vector3.Up * 0.07f, right = bend - side * 0.15f - Vector3.Up * 0.07f, rib = bend + Vector3.Up * 0.03f;

                //Lit as leaves are, from over the crown more than by the facet; dark at the root and under the frond
                (Vector3, float, float) Leaf(Vector3 at, Vector3 face) =>
                    (Vector3.Normalize(face + Vector3.Up * 0.8f + outward * 0.3f), face.Y > 0f ? 1f - age : 0f,
                     MathHelper.Lerp(0.5f, 1f, MathHelper.Clamp(at.Length() * 1.4f, 0f, 1f)) * MathHelper.Lerp(1f, 0.7f, age) * (face.Y > 0f ? 1f : 0.6f));

                foreach (Vector3 end in new[] { root, tip })
                {
                    Vector3 inside = (left + right + rib + end) * 0.25f;
                    Triangle(end, left, rib, inside, 0f, 0f, 0f, Leaf);
                    Triangle(end, rib, right, inside, 0f, 0f, 0f, Leaf);
                    Triangle(end, right, left, inside, 0f, 0f, 0f, Leaf);
                }
            }

            VertexBuffer = new VertexBuffer(device, StandTreeVertex.Declaration, vertices.Count, BufferUsage.WriteOnly);
            VertexBuffer.SetData(vertices.ToArray());
            IndexBuffer = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, indices.Count, BufferUsage.WriteOnly);
            IndexBuffer.SetData(indices.ToArray());
            PrimitiveCount = indices.Count / 3;
            BoundingSphere = new BoundingSphere(Vector3.Zero, AUTHORED_TRUNK + 0.5f);
        }

        /// <summary>Frees the buffers.</summary>
        public void Dispose()
        {
            VertexBuffer?.Dispose();
            VertexBuffer = null;
            IndexBuffer?.Dispose();
            IndexBuffer = null;
        }
    }
}
