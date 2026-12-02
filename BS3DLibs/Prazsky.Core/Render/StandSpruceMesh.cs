using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The aurora's far stand's spruce (#1282): the planted wood's own tree at 180 triangles (92 in the far ring), drawn by the
    /// thousand on the hills past the wood. <b>It is what a spruce of High and Ultra's far crown
    /// (<see cref="SpruceDetail.Far"/>) is seen as from two hundred units</b>: separate arms that leave a dark interior, hang
    /// and spread, snow on some of them, on a bare trunk where its variant has one. Until then the stand was drawn as stacks
    /// of skirts (<see cref="SpireStandMesh"/>, the daytime forest's still): funnels half again as wide as the spruce that
    /// takes their place near the lens, three to four times as light where most of a tree is (a frost over the whole skirt,
    /// where a spruce is dark with snow in lumps), and the owner saw each one turn into its spruce as a graphics bug.
    /// <para>
    /// <b>One mesh in units of its own, every variant's proportions from the instance</b> (<c>Aurora.fx</c>'s <c>StandVS</c>):
    /// a vertex stands at a share of the crown's height (0 its foot, 1 its tip; below 0, a share of the trunk under it, -1 the
    /// ground) and at a place in units of the crown's <b>radius</b> about that height, up and down included. So a tall narrow
    /// variant's arms are the arms of a short broad one, further apart, as the real crowns' are, and no arm is stretched into
    /// a blade by the crown's height.
    /// </para>
    /// <para>
    /// An arm is a closed four-sided solid: a ridge from the root to the tip and the two edges of its plate hanging below it.
    /// Every part is shut and wound clockwise seen from outside (<c>Tools/WindingCheck</c> judges both).
    /// </para>
    /// </summary>
    public sealed class StandSpruceMesh : IProceduralMesh, IDisposable
    {
        /// <inheritdoc/>
        public VertexBuffer VertexBuffer { get; private set; }

        /// <inheritdoc/>
        public IndexBuffer IndexBuffer { get; private set; }

        /// <inheritdoc/>
        public int PrimitiveCount { get; }

        /// <summary>Of the mesh in its own units, which an instance scales by three figures: a host culls by its instances' boxes, not by this.</summary>
        public BoundingSphere BoundingSphere { get; }

        /// <summary>
        /// A vertex: where it stands on a tree of the wood's authored proportions, in crown radii (the shader reads x and z of it;
        /// y is there for whatever reads a mesh by its positions, <c>Tools/WindingCheck</c>), its normal, and its material: x what
        /// it is made of (<see cref="BARK"/>, or from 0, needles, to 1, snow), y how much light gets to it through the crown, z the
        /// share of the crown's height it belongs to (below 0, of the trunk's), w how far above that it stands, in crown radii.
        /// </summary>
        private readonly struct StandVertex : IVertexType
        {
            public readonly Vector3 Position;
            public readonly Vector3 Normal;
            public readonly Vector4 Material;

            public StandVertex(Vector3 position, Vector3 normal, Vector4 material)
            {
                Position = position;
                Normal = normal;
                Material = material;
            }

            public static readonly VertexDeclaration Declaration = new(
                new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
                new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
                new VertexElement(24, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));

            VertexDeclaration IVertexType.VertexDeclaration => Declaration;
        }

        /// <summary>The material of the trunk, below every share of snow.</summary>
        private const float BARK = -1f;

        //The trunk's radius in crown radii: the wood's own (ForestTreeConfig.TrunkBaseRadius and TrunkTopRadius over
        //ConiferCrownRadius, which every variant scales together), and how far up into the crown it runs, inside the interior
        private const float TRUNK_FOOT = 0.18f, TRUNK_TOP = 0.11f, TRUNK_INTO_CROWN = 0.1f;

        //The interior, and how much light the interior and an arm's root get against an arm's outer half: what a gap between
        //the arms shows is needles in the shade of every arm above them
        private const float SHADE_LIGHT = 0.5f, ROOT_LIGHT = 0.7f;

        /// <summary>The near ring's: ten whorls of four arms on a trunk.</summary>
        public static StandSpruceMesh Near(GraphicsDevice device) => new(device, whorls: 10, arms: 4, width: 0.36f, core: 0.3f, coreSides: 4, trunkSides: 3);

        /// <summary>The far ring's, from six hundred units out.</summary>
        public static StandSpruceMesh Far(GraphicsDevice device) => new(device, whorls: 6, arms: 3, width: 0.45f, core: 0.38f, coreSides: 4, trunkSides: 3);

        /// <param name="device">The device the mesh lives on.</param>
        /// <param name="whorls">How many whorls stand up the crown.</param>
        /// <param name="arms">Arms a whorl.</param>
        /// <param name="width">An arm's half-width as a share of its run: wider the fewer there are.</param>
        /// <param name="core">The interior's radius as a share of the outline.</param>
        /// <param name="coreSides">The interior's facets.</param>
        /// <param name="trunkSides">The trunk's.</param>
        public StandSpruceMesh(GraphicsDevice device, int whorls, int arms, float width, float core, int coreSides, int trunkSides)
        {
            var vertices = new List<StandVertex>();
            var indices = new List<int>();

            //A triangle facing outward: wound so its (b - a) x (c - a) points into the mesh (CLAUDE.md's winding). Corners are in
            //crown radii about a height of their own (heights, shares); the face is judged in crown radii at a crown as tall as the
            //wood's authored one, which the widest and the narrowest variant only stretch
            void Triangle(Corner a, Corner b, Corner c, Vector3 outward)
            {
                Vector3 pa = a.Flat, pb = b.Flat, pc = c.Flat;
                if (Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), outward) > 0f) (b, c) = (c, b);
                int at = vertices.Count;
                foreach (Corner corner in new[] { a, b, c })
                    vertices.Add(new StandVertex(corner.Flat, corner.Normal, new Vector4(corner.Snow, corner.Light, corner.Height, corner.Rise)));
                indices.Add(at);
                indices.Add(at + 1);
                indices.Add(at + 2);
            }

            var rng = new Random(SEED);

            //The trunk, from the ground into the crown, shut at both ends
            for (int i = 0; i < trunkSides; i++)
            {
                float a0 = i * MathHelper.TwoPi / trunkSides, a1 = (i + 1) * MathHelper.TwoPi / trunkSides;
                Vector3 n0 = new(MathF.Cos(a0), 0f, MathF.Sin(a0)), n1 = new(MathF.Cos(a1), 0f, MathF.Sin(a1));
                Corner b0 = new(n0 * TRUNK_FOOT, -1f, n0, BARK, 1f), b1 = new(n1 * TRUNK_FOOT, -1f, n1, BARK, 1f);
                Corner t0 = new(n0 * TRUNK_TOP, TRUNK_INTO_CROWN, n0, BARK, 1f), t1 = new(n1 * TRUNK_TOP, TRUNK_INTO_CROWN, n1, BARK, 1f);
                Triangle(b0, b1, t1, n0 + n1);
                Triangle(b0, t1, t0, n0 + n1);
                Triangle(b0.Facing(-Vector3.UnitY), b1.Facing(-Vector3.UnitY), new Corner(Vector3.Zero, -1f, -Vector3.UnitY, BARK, 1f), -Vector3.UnitY);
                Triangle(t0.Facing(Vector3.UnitY), t1.Facing(Vector3.UnitY), new Corner(Vector3.Zero, TRUNK_INTO_CROWN, Vector3.UnitY, BARK, 1f), Vector3.UnitY);
            }

            //The interior, a dark narrow cone from the crown's foot to its tip, which is the leader
            for (int i = 0; i < coreSides; i++)
            {
                float a0 = i * MathHelper.TwoPi / coreSides, a1 = (i + 1) * MathHelper.TwoPi / coreSides;
                Vector3 n0 = new(MathF.Cos(a0), 0f, MathF.Sin(a0)), n1 = new(MathF.Cos(a1), 0f, MathF.Sin(a1));
                Corner b0 = new(n0 * core, 0f, n0, 0f, SHADE_LIGHT), b1 = new(n1 * core, 0f, n1, 0f, SHADE_LIGHT);
                Corner tip = new(Vector3.Zero, 1f, Vector3.Normalize(n0 + n1), 0f, 1f);
                Triangle(b0, b1, tip, n0 + n1);
                Triangle(b0.Facing(-Vector3.UnitY), b1.Facing(-Vector3.UnitY), new Corner(Vector3.Zero, 0f, -Vector3.UnitY, 0f, SHADE_LIGHT), -Vector3.UnitY);
            }

            //The arms, whorl by whorl down the crown, each whorl turned on from the last by the golden angle. The figures are
            //SpruceCrownGeometry.AddArm's: how an arm climbs high in the crown and hangs low down, how deep it hangs, how ragged
            //the reach is and the odd arm broken short
            float turn = 0f;
            for (int w = 0; w < whorls; w++)
            {
                float f = (w + 0.75f) / whorls;
                for (int a = 0; a < arms; a++)
                {
                    float bearing = turn + MathHelper.TwoPi * (a + 0.35f * ((float)rng.NextDouble() - 0.5f)) / arms;
                    float height = 1f - MathHelper.Clamp(f + 0.6f * ((float)rng.NextDouble() - 0.5f) / whorls, 0.02f, 0.99f);

                    float slope = MathHelper.Lerp(0.55f, -0.5f, MathF.Pow(f, 0.8f)) + 0.24f * ((float)rng.NextDouble() - 0.5f);
                    float tipRise = slope - 0.25f + MathHelper.Lerp(0.1f, 0.34f, f);
                    float run = MathF.Pow(f, OUTLINE) * REACH * (0.8f + 0.4f * (float)rng.NextDouble());
                    if (rng.NextDouble() < 0.06) run *= 0.55f;
                    float half = run * width * (0.85f + 0.3f * (float)rng.NextDouble());
                    float hang = run * MathHelper.Lerp(0.22f, 0.45f, f);
                    float snow = rng.NextDouble() < SNOW_ON_ARMS ? 1f : 0f;
                    bool snowLeft = rng.Next(2) == 0;

                    Vector3 outward = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing)), side = new(-outward.Z, 0f, outward.X);
                    Vector3 root = Vector3.Zero, tip = outward * run + Vector3.Up * (run * tipRise);
                    Vector3 middle = outward * (run * 0.55f) + Vector3.Up * (run * 0.55f * slope - hang);
                    Vector3 left = middle - side * half, right = middle + side * half;

                    void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 towards, float lumpP, float lumpQ, float lumpR)
                    {
                        Vector3 normal = Vector3.Normalize(Vector3.Cross(q - p, r - p));
                        if (Vector3.Dot(normal, towards) < 0f) normal = -normal;
                        Triangle(At(p, lumpP), At(q, lumpQ), At(r, lumpR), normal);
                        Corner At(Vector3 at, float lump) => new(at, height, normal, lump, at == root ? ROOT_LIGHT : 1f);
                    }

                    //The plate's two sides, the snow lying out from the root on one of them, and the underside
                    Face(root, tip, left, Vector3.Up, 0f, snowLeft ? 0.85f * snow : 0f, snowLeft ? snow : 0f);
                    Face(root, tip, right, Vector3.Up, 0f, snowLeft ? 0f : 0.85f * snow, snowLeft ? 0f : snow);
                    Face(root, left, right, Vector3.Down, 0f, 0f, 0f);
                    Face(tip, left, right, outward + Vector3.Down, 0f, 0f, 0f);
                }
                turn += 2.39996f;
            }

            VertexBuffer = new VertexBuffer(device, StandVertex.Declaration, vertices.Count, BufferUsage.WriteOnly);
            VertexBuffer.SetData(vertices.ToArray());
            IndexBuffer = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, indices.Count, BufferUsage.WriteOnly);
            IndexBuffer.SetData(indices.ToArray());
            PrimitiveCount = indices.Count / 3;
            BoundingSphere = new BoundingSphere(Vector3.Zero, AUTHORED_HEIGHT + 1f);
        }

        private const int SEED = 1282;

        //The outline: the radius at a share of the way down the crown, as a power (the spruces' taper, 0.78 to 1.08), and how far
        //past it the arms reach (SpruceCrownGeometry's)
        private const float OUTLINE = 0.93f, REACH = 1.08f;

        /// <summary>The furthest an arm reaches from the axis, in crown radii, for a host's culling box.</summary>
        public const float WIDEST = REACH * 1.2f;

        //The share of the arms that carry snow
        private const float SNOW_ON_ARMS = 0.62f;

        //How tall the crown is in its own radii where a face's facing is judged: the wood's authored spruce (21 over 2.2)
        private const float AUTHORED_HEIGHT = 9.5f;

        /// <summary>A vertex in the making: its place in crown radii about its height on the crown, a share of it.</summary>
        private readonly struct Corner
        {
            public readonly float X, Z, Rise, Height, Snow, Light;
            public readonly Vector3 Normal;

            public Corner(Vector3 at, float height, Vector3 normal, float snow, float light)
            {
                X = at.X;
                Rise = at.Y;
                Z = at.Z;
                Height = height;
                Normal = normal;
                Snow = snow;
                Light = light;
            }

            public Corner Facing(Vector3 normal) => new(new Vector3(X, Rise, Z), Height, normal, Snow, Light);

            public Vector3 Flat => new(X, Height * AUTHORED_HEIGHT + Rise, Z);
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
