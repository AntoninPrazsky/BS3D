using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// A ribbon on the Potato path (#829): a strip of quads between two rails of points, its normals up, wound clockwise
    /// seen from above like the grid. The volcano's lava rivers, which the desktop paints into its terrain's pixels.
    /// </summary>
    public sealed class PotatoStripMesh : IProceduralMesh, IDisposable
    {
        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        /// <param name="along">A share for each step, carried in both rails' texture x (a ramp's, <c>PotatoVertexLitRamp</c>);
        /// null for the rails' own 0 and 1 across.</param>
        /// <param name="normal">The surface's normal at a point (x, z), for a strip lying on a ground and lit as it is; null
        /// for straight up.</param>
        public PotatoStripMesh(GraphicsDevice graphicsDevice, Vector3[] left, Vector3[] right, float[] along = null,
            Func<float, float, Vector3> normal = null)
        {
            (VertexPositionNormalTexture[] vertices, int[] indices) = Build(left, right, along, normal);

            PrimitiveCount = indices.Length / 3;

            VertexBuffer = new VertexBuffer(graphicsDevice, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
            VertexBuffer.SetData(vertices);

            IndexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
            IndexBuffer.SetData(indices);

            Vector3 centre = Vector3.Zero;
            foreach (VertexPositionNormalTexture v in vertices) centre += v.Position;
            centre /= vertices.Length;
            float radius = 0f;
            foreach (VertexPositionNormalTexture v in vertices) radius = MathF.Max(radius, Vector3.Distance(centre, v.Position));
            BoundingSphere = new BoundingSphere(centre, radius);
        }

        /// <summary>The strip's geometry, with no device: two rails of the same length, a quad between each pair of steps.</summary>
        public static (VertexPositionNormalTexture[] Vertices, int[] Indices) Build(Vector3[] left, Vector3[] right, float[] along = null,
            Func<float, float, Vector3> normal = null)
        {
            if (left.Length != right.Length || left.Length < 2) throw new ArgumentException("two rails of the same length, two steps at least");

            int steps = left.Length;
            var vertices = new VertexPositionNormalTexture[steps * 2];
            for (int i = 0; i < steps; i++)
            {
                float t = (float)i / (steps - 1);
                Vector3 upLeft = normal?.Invoke(left[i].X, left[i].Z) ?? Vector3.Up, upRight = normal?.Invoke(right[i].X, right[i].Z) ?? Vector3.Up;
                vertices[i * 2] = new VertexPositionNormalTexture(left[i], upLeft, new Vector2(along?[i] ?? 0f, t));
                vertices[i * 2 + 1] = new VertexPositionNormalTexture(right[i], upRight, new Vector2(along?[i] ?? 1f, t));
            }

            var indices = new List<int>((steps - 1) * 6);
            for (int i = 0; i < steps - 1; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                AddWound(vertices, indices, a, c, b);
                AddWound(vertices, indices, b, c, d);
            }

            return (vertices, indices.ToArray());
        }

        private static void AddWound(VertexPositionNormalTexture[] vertices, List<int> indices, int a, int b, int c)
        {
            Vector3 cross = Vector3.Cross(vertices[b].Position - vertices[a].Position, vertices[c].Position - vertices[a].Position);
            if (cross.Y > 0f) (b, c) = (c, b);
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
