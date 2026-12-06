using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The forest's far stand's broadleaf (#1223), drawn by the thousand on the hills past the planted wood: ragged clumps of leaves
    /// round a dark inside, on a trunk whose limbs go up into them. It is <see cref="StandSpruceMesh"/>'s tree of the other kind, in
    /// the same units (<see cref="StandTreeVertex"/>), placed in the planted broadleaves' proportions by the same include
    /// (<c>StandTree.fxh</c>). Until then it was one smooth lobed dome on a stem the colour of its leaves, and the owner saw the hills
    /// full of "green blobs that are probably meant to be trees".
    /// <para>
    /// A clump is a closed eight-sided solid with every corner rolled in and out, so no two are one shape and the crown's edge is as
    /// ragged as leaves against the sky. Every part is shut and wound clockwise seen from outside (<c>Tools/WindingCheck</c>).
    /// </para>
    /// </summary>
    public sealed class StandBroadleafMesh : IProceduralMesh, IDisposable
    {
        /// <inheritdoc/>
        public VertexBuffer VertexBuffer { get; private set; }

        /// <inheritdoc/>
        public IndexBuffer IndexBuffer { get; private set; }

        /// <inheritdoc/>
        public int PrimitiveCount { get; }

        /// <summary>Of the mesh in its own units, which an instance scales by three figures: a host culls by its instances' bounds, not by this.</summary>
        public BoundingSphere BoundingSphere { get; }

        /// <summary>The furthest a clump reaches from the axis, and over the crown's top, in crown radii, for a host's culling bounds.</summary>
        public const float WIDEST = 1.3f;

        //How tall the crown is in its own radii where a face's facing is judged: the planted wood's authored broadleaf (9 over 4.6)
        private const float AUTHORED_HEIGHT = 9f / 4.6f;

        //The trunk's radius in crown radii (the planted wood's own, TrunkBaseRadius and TrunkTopRadius over CrownRadius), and how far
        //up into the crown it runs
        private const float TRUNK_FOOT = 0.135f, TRUNK_TOP = 0.07f, TRUNK_INTO_CROWN = 0.5f;

        //The least light a leaf gets, deep inside the crown and under it, against one on its sunny edge
        private const float INSIDE_LIGHT = 0.35f, UNDER_LIGHT = 0.6f;

        /// <summary>The rolls of clumps the stand draws, half its broadleaves each.</summary>
        public static readonly int[] ROLLS = { 96202, 96203 };

        /// <summary>The near ring's, and on Ultra the far ring's too.</summary>
        public static StandBroadleafMesh Near(GraphicsDevice device, int seed) => new(device, clumps: 26, size: 0.31f, limbs: 3, trunkSides: 4, seed);

        /// <summary>The far ring's on High, from four hundred units out.</summary>
        public static StandBroadleafMesh Far(GraphicsDevice device, int seed) => new(device, clumps: 11, size: 0.44f, limbs: 0, trunkSides: 3, seed);

        /// <param name="device">The device the mesh lives on.</param>
        /// <param name="clumps">How many clumps of leaves the crown is.</param>
        /// <param name="size">A clump's radius, in crown radii: bigger the fewer there are.</param>
        /// <param name="limbs">The limbs seen going up into the crown.</param>
        /// <param name="trunkSides">The trunk's facets.</param>
        /// <param name="seed">Rolls the clumps.</param>
        public StandBroadleafMesh(GraphicsDevice device, int clumps, float size, int limbs, int trunkSides, int seed)
        {
            var vertices = new List<StandTreeVertex>();
            var indices = new List<int>();
            var rng = new Random(seed);

            static Vector3 Flat(Vector3 at, float height) => new(at.X, height * AUTHORED_HEIGHT + at.Y, at.Z);

            //A triangle facing outward: wound so its (b - a) x (c - a) points into the mesh (CLAUDE.md's winding). Corners are in crown
            //radii about a share of the crown's height, one share for a whole clump, so a clump keeps its shape on every variant
            void Triangle(Vector3 a, Vector3 b, Vector3 c, float ha, float hb, float hc, Vector3 outward, Func<Vector3, Vector3, (Vector3 Normal, float Material, float Light)> look)
            {
                Vector3 fa = Flat(a, ha), fb = Flat(b, hb), fc = Flat(c, hc);
                Vector3 face = Vector3.Normalize(Vector3.Cross(fb - fa, fc - fa));
                if (Vector3.Dot(face, outward) > 0f) (b, c, hb, hc, fb, fc) = (c, b, hc, hb, fc, fb);
                else face = -face;
                foreach ((Vector3 at, float height, Vector3 flat) in new[] { (a, ha, fa), (b, hb, fb), (c, hc, fc) })
                {
                    (Vector3 normal, float material, float light) = look(flat, face);
                    indices.Add(vertices.Count);
                    vertices.Add(new StandTreeVertex(flat, normal, new Vector4(material, light, height, at.Y)));
                }
            }

            //--- The trunk, from the ground into the crown, shut at both ends, and the limbs out of it, each a three-sided spike
            (Vector3, float, float) Bark(Vector3 flat, Vector3 face) => (face, StandTreeVertex.BARK, flat.Y > 0f ? UNDER_LIGHT : 1f);
            for (int i = 0; i < trunkSides; i++)
            {
                float a0 = i * MathHelper.TwoPi / trunkSides, a1 = (i + 1) * MathHelper.TwoPi / trunkSides;
                Vector3 n0 = new(MathF.Cos(a0), 0f, MathF.Sin(a0)), n1 = new(MathF.Cos(a1), 0f, MathF.Sin(a1));
                Vector3 b0 = n0 * TRUNK_FOOT, b1 = n1 * TRUNK_FOOT, t0 = n0 * TRUNK_TOP, t1 = n1 * TRUNK_TOP;
                Triangle(b0, b1, t1, -1f, -1f, TRUNK_INTO_CROWN, n0 + n1, Bark);
                Triangle(b0, t1, t0, -1f, TRUNK_INTO_CROWN, TRUNK_INTO_CROWN, n0 + n1, Bark);
                Triangle(b0, b1, Vector3.Zero, -1f, -1f, -1f, -Vector3.UnitY, Bark);
                Triangle(t0, t1, Vector3.Zero, TRUNK_INTO_CROWN, TRUNK_INTO_CROWN, TRUNK_INTO_CROWN, Vector3.UnitY, Bark);
            }
            float limbTurn = (float)rng.NextDouble() * MathHelper.TwoPi;
            for (int l = 0; l < limbs; l++)
            {
                float bearing = limbTurn + MathHelper.TwoPi * (l + 0.5f * ((float)rng.NextDouble() - 0.5f)) / limbs;
                Vector3 outward = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing)), side = new(-outward.Z, 0f, outward.X);
                const float r = TRUNK_TOP * 0.9f;
                Vector3 tip = outward * 0.62f + Vector3.Up * (0.75f + 0.2f * (float)rng.NextDouble());
                Vector3 p = side * r, q = -side * r, s = outward * r * 1.4f - Vector3.Up * r * 1.6f, middle = (p + q + s + tip) * 0.25f;
                float from = -0.18f;    //a share of the trunk's height under the crown
                void Face(Vector3 a, Vector3 b, Vector3 c, float ha, float hb, float hc) => Triangle(a, b, c, ha, hb, hc, (a + b + c) / 3f - middle, Bark);
                //The tip hangs on the trunk's height with its root: the whole limb is the trunk's, and the crown closes over it
                Face(p, q, tip, from, from, from);
                Face(q, s, tip, from, from, from);
                Face(s, p, tip, from, from, from);
                Face(p, q, s, from, from, from);
            }

            //--- The clumps: spread evenly over the crown's dome (a golden-angle spiral, so there is no gap and no seam), flat under it,
            //and one inside them all, in the dark the gaps between them show
            Vector3 centre = Flat(Vector3.Zero, 0.46f);
            float tall = 0.5f * AUTHORED_HEIGHT;

            void Clump(Vector3 at, float height, float radius, float young, float dark)
            {
                //A turned octahedron, every corner rolled in and out
                Matrix turned = Matrix.CreateFromYawPitchRoll((float)rng.NextDouble() * MathHelper.TwoPi, (float)rng.NextDouble() * MathHelper.TwoPi, (float)rng.NextDouble() * MathHelper.TwoPi);
                var corner = new Vector3[6];
                Vector3 middle = Flat(at, height);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 axis = k / 2 == 0 ? Vector3.UnitX : k / 2 == 1 ? Vector3.UnitY : Vector3.UnitZ;
                    corner[k] = at + Vector3.TransformNormal(k % 2 == 0 ? axis : -axis, turned) * radius * (k % 2 == 0 ? 1.15f + 0.5f * (float)rng.NextDouble() : 0.6f + 0.5f * (float)rng.NextDouble()) * new Vector3(1f, 0.85f, 1f);
                }

                (Vector3, float, float) Leaves(Vector3 flat, Vector3 face)
                {
                    //How far out of the crown a corner is, and how far up: the inside and the underside are dark
                    Vector3 from = flat - centre;
                    Vector3 of = new(from.X, from.Y / tall, from.Z);
                    float outness = MathHelper.Clamp((of.Length() - 0.45f) / 0.5f, 0f, 1f);
                    float light = MathHelper.Lerp(INSIDE_LIGHT, 1f, outness) * MathHelper.Lerp(UNDER_LIGHT, 1f, MathHelper.Clamp(0.55f + of.Y, 0f, 1f));
                    //Lit as a mass of leaves and not as a cut stone: by which way the corner faces out of its clump and out of the crown,
                    //and only a little by its own face
                    Vector3 normal = Vector3.Normalize(Vector3.Normalize(flat - middle) + (from == Vector3.Zero ? Vector3.Up : Vector3.Normalize(from)) * 0.7f + face * 0.35f);
                    return (normal, young * MathHelper.Clamp(face.Y * 1.5f, 0f, 1f), light * dark);
                }

                for (int f = 0; f < 8; f++)
                {
                    Vector3 a = corner[f & 1], b = corner[2 + ((f >> 1) & 1)], c = corner[4 + ((f >> 2) & 1)];
                    Triangle(a, b, c, height, height, height, (a + b + c) / 3f - at, Leaves);
                }
            }

            for (int i = 0; i < clumps; i++)
            {
                float up = 1f - 1.62f * (i + 0.5f) / clumps;    //1 the top, -0.62 the underside
                float out_ = MathF.Sqrt(MathF.Max(1f - up * up, 0f)), bearing = i * 2.39996f + 0.5f * ((float)rng.NextDouble() - 0.5f);
                float reach = 0.7f * (0.85f + 0.3f * (float)rng.NextDouble());
                Clump(new Vector3(MathF.Cos(bearing) * out_ * reach, 0f, MathF.Sin(bearing) * out_ * reach), 0.46f + 0.4f * up,
                    size * (0.8f + 0.4f * (float)rng.NextDouble()), (float)rng.NextDouble(), 0.85f + 0.3f * (float)rng.NextDouble());
            }
            Clump(Vector3.Zero, 0.46f, 0.6f, 0f, 0.8f);

            VertexBuffer = new VertexBuffer(device, StandTreeVertex.Declaration, vertices.Count, BufferUsage.WriteOnly);
            VertexBuffer.SetData(vertices.ToArray());
            IndexBuffer = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, indices.Count, BufferUsage.WriteOnly);
            IndexBuffer.SetData(indices.ToArray());
            PrimitiveCount = indices.Count / 3;
            BoundingSphere = new BoundingSphere(Vector3.Zero, AUTHORED_HEIGHT + 1.5f);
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
