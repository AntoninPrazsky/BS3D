using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// A shell seen from inside (#829): a frustum's wall between two heights and two radii - a cylinder, a cone, a
    /// rake - and the disc that closes its top, normals inward (and up or down as the wall leans), wound for an eye
    /// inside it. The big top's canvas, wall and seats, which the desktop hits in closed form; built with
    /// <c>inside: false</c> the same frustum is seen from outside: the planet's belts and the trees' stems, crowns and
    /// columns.
    /// </summary>
    public sealed class PotatoShellMesh : IProceduralMesh, IDisposable
    {
        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        /// <param name="keepSegment">Which of the wall's segments to build, by index, or null for all: the big top's
        /// canvas is two shells over one cone, the red panels and the cream.</param>
        /// <param name="closeTop">Whether the top is closed by a disc.</param>
        /// <param name="inside">Whether the eye is inside (the tent) or outside (a tree's trunk as a column).</param>
        public PotatoShellMesh(GraphicsDevice graphicsDevice, float radiusBottom, float radiusTop, float bottom, float top, int segments,
            Func<int, bool> keepSegment = null, bool closeTop = true, bool inside = true)
        {
            (VertexPositionNormalTexture[] vertices, int[] indices) = Build(radiusBottom, radiusTop, bottom, top, segments, keepSegment, closeTop, inside);

            PrimitiveCount = indices.Length / 3;

            VertexBuffer = new VertexBuffer(graphicsDevice, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
            VertexBuffer.SetData(vertices);

            IndexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
            IndexBuffer.SetData(indices);

            float radius = MathF.Max(radiusBottom, radiusTop);
            BoundingSphere = new BoundingSphere(new Vector3(0f, (bottom + top) * 0.5f, 0f), MathF.Sqrt(radius * radius + (top - bottom) * (top - bottom) * 0.25f));
        }

        /// <summary>
        /// The shell's geometry, with no device: a ring of <paramref name="segments"/> quads for the wall and a fan for the
        /// ceiling. The wall's normal is the slant's perpendicular turned inward - straight in on a cylinder, in and down
        /// under a cone that narrows upward, in and up on a rake that widens. A triangle is front-facing when its cross
        /// product points away from the eye, as the grid's does (seen from above its cross points down); here the eye is
        /// inside, on the side the normal points to.
        /// </summary>
        public static (VertexPositionNormalTexture[] Vertices, int[] Indices) Build(float radiusBottom, float radiusTop, float bottom, float top, int segments,
            Func<int, bool> keepSegment = null, bool closeTop = true, bool inside = true)
        {
            if (segments < 3) throw new ArgumentOutOfRangeException(nameof(segments));

            //The normals face the eye: inward and the top's down for an eye inside, outward and up for one outside; the
            //winding follows the normal in AddFacing either way
            float facing = inside ? 1f : -1f;
            Vector2 slant = Vector2.Normalize(new Vector2(-(top - bottom), radiusTop - radiusBottom)) * facing; //(radial, y)
            Vector3 topNormal = inside ? Vector3.Down : Vector3.Up;
            var vertices = new VertexPositionNormalTexture[segments * 3 + 1];
            for (int i = 0; i < segments; i++)
            {
                float angle = MathHelper.TwoPi * i / segments;
                float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
                Vector3 normal = Vector3.Normalize(new Vector3(slant.X * cos, slant.Y, slant.X * sin));
                float u = (float)i / segments;
                vertices[i] = new VertexPositionNormalTexture(new Vector3(radiusBottom * cos, bottom, radiusBottom * sin), normal, new Vector2(u, 1f));
                vertices[segments + i] = new VertexPositionNormalTexture(new Vector3(radiusTop * cos, top, radiusTop * sin), normal, new Vector2(u, 0f));
                vertices[2 * segments + i] = new VertexPositionNormalTexture(new Vector3(radiusTop * cos, top, radiusTop * sin), topNormal, new Vector2(u, 0f));
            }
            vertices[3 * segments] = new VertexPositionNormalTexture(new Vector3(0f, top, 0f), topNormal, new Vector2(0.5f, 0.5f));

            var indices = new List<int>(segments * 9);
            for (int i = 0; i < segments; i++)
            {
                if (keepSegment != null && !keepSegment(i)) continue;
                int next = (i + 1) % segments;
                int a = i, b = next, c = segments + i, d = segments + next;
                AddFacing(vertices, indices, a, c, b);
                AddFacing(vertices, indices, b, c, d);
                if (closeTop) AddFacing(vertices, indices, 3 * segments, 2 * segments + i, 2 * segments + next);
            }

            return (vertices, indices.ToArray());
        }

        private static void AddFacing(VertexPositionNormalTexture[] vertices, List<int> indices, int a, int b, int c)
        {
            Vector3 cross = Vector3.Cross(vertices[b].Position - vertices[a].Position, vertices[c].Position - vertices[a].Position);
            if (Vector3.Dot(cross, vertices[a].Normal) > 0f) (b, c) = (c, b);
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        public void Dispose()
        {
            VertexBuffer?.Dispose();
            VertexBuffer = null;
            IndexBuffer?.Dispose();
            IndexBuffer = null;
        }
    }
}
