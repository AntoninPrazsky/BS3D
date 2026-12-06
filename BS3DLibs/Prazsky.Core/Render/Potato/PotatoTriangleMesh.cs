using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// A list of triangles as they are given, each with its own normals, for a piece the Potato backdrop builds of flat faces
    /// (#1044: the desert's pyramids). Wound as given: the caller orders each triangle's corners.
    /// </summary>
    public sealed class PotatoTriangleMesh : IProceduralMesh, IDisposable
    {
        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        public PotatoTriangleMesh(GraphicsDevice graphicsDevice, VertexPositionNormalTexture[] vertices)
        {
            PrimitiveCount = vertices.Length / 3;
            VertexBuffer = new VertexBuffer(graphicsDevice, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
            VertexBuffer.SetData(vertices);
            var indices = new int[vertices.Length];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            IndexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
            IndexBuffer.SetData(indices);

            Vector3 centre = Vector3.Zero;
            foreach (VertexPositionNormalTexture v in vertices) centre += v.Position;
            centre /= Math.Max(vertices.Length, 1);
            float radius = 0f;
            foreach (VertexPositionNormalTexture v in vertices) radius = MathF.Max(radius, Vector3.Distance(centre, v.Position));
            BoundingSphere = new BoundingSphere(centre, radius);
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
