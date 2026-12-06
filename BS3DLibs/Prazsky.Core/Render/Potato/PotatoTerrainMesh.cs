using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// A scene's ground on the Potato path (#829): the terrain the desktop draws through its own Shader Model 5.0
    /// program, as a low-poly grid built once on the CPU from the terrain's mirror (<see cref="TerrainMirror"/>, the
    /// same heights the scatters and lamps are placed by) and lit at the vertex through <c>PotatoVertexLit</c>. A square
    /// grid of <c>cells</c> a side over ±<c>extent</c>, with the quads inside the arena's hole left out (the desktop
    /// cuts the same hole, <c>TerrainHoleRadius</c>, so the pit's shaft is not seen through), normals from the
    /// height's own differences, wound clockwise seen from above as every procedural mesh here is.
    /// </summary>
    public sealed class PotatoTerrainMesh : IProceduralMesh, IDisposable
    {
        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        /// <param name="keep">Which triangles to keep, by their three corners, or null for all of them.</param>
        /// <param name="blend">A share of a second material at each vertex, by its position and normal, carried in the
        /// texture coordinate's x for <c>PotatoVertexLitBlend</c> (#1044: the mountains' snow over their rock); null keeps the
        /// grid's own coordinates.</param>
        public PotatoTerrainMesh(GraphicsDevice graphicsDevice, int cells, float extent, float holeRadius, Func<float, float, float> height,
            Func<Vector3, Vector3, Vector3, bool> keep = null, Func<Vector3, Vector3, float> blend = null)
        {
            (VertexPositionNormalTexture[] vertices, int[] indices) = Build(cells, extent, holeRadius, height, keep, blend);

            PrimitiveCount = indices.Length / 3;

            VertexBuffer = new VertexBuffer(graphicsDevice, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
            VertexBuffer.SetData(vertices);

            IndexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
            IndexBuffer.SetData(indices);

            BoundingSphere = new BoundingSphere(Vector3.Zero, extent * 1.5f);
        }

        /// <summary>The grid's geometry, with no device: <c>PotatoBackdropTests</c> hold the hole and the winding.</summary>
        public static (VertexPositionNormalTexture[] Vertices, int[] Indices) Build(int cells, float extent, float holeRadius, Func<float, float, float> height,
            Func<Vector3, Vector3, Vector3, bool> keep = null, Func<Vector3, Vector3, float> blend = null)
        {
            if (cells < 2) throw new ArgumentOutOfRangeException(nameof(cells));

            int side = cells + 1;
            float step = 2f * extent / cells;
            var vertices = new VertexPositionNormalTexture[side * side];

            for (int row = 0; row < side; row++)
                for (int column = 0; column < side; column++)
                {
                    float x = -extent + column * step, z = -extent + row * step;
                    float y = height(x, z);

                    //The slope from the height's own differences, a cell apart: the mesh is as smooth as its grid
                    float dx = (height(x + step, z) - height(x - step, z)) / (2f * step);
                    float dz = (height(x, z + step) - height(x, z - step)) / (2f * step);
                    Vector3 normal = Vector3.Normalize(new Vector3(-dx, 1f, -dz));

                    var position = new Vector3(x, y, z);
                    vertices[row * side + column] = new VertexPositionNormalTexture(position, normal,
                        blend != null ? new Vector2(blend(position, normal), 0f) : new Vector2((float)column / cells, (float)row / cells));
                }

            var indices = new List<int>(cells * cells * 6);
            float hole2 = holeRadius * holeRadius;

            for (int row = 0; row < cells; row++)
                for (int column = 0; column < cells; column++)
                {
                    int a = row * side + column, b = a + 1, c = a + side, d = c + 1;

                    //Clockwise seen from above (+Y is outward): (b - a) x (c - a) must point down. A triangle whose
                    //three corners are all inside the hole is left out
                    Add(vertices, indices, a, c, b, hole2, keep);
                    Add(vertices, indices, b, c, d, hole2, keep);
                }

            return (vertices, indices.ToArray());
        }

        private static void Add(VertexPositionNormalTexture[] vertices, List<int> indices, int a, int b, int c, float hole2,
            Func<Vector3, Vector3, Vector3, bool> keep)
        {
            bool inside = true;
            foreach (int corner in new[] { a, b, c })
            {
                Vector3 p = vertices[corner].Position;
                if (p.X * p.X + p.Z * p.Z > hole2) { inside = false; break; }
            }
            if (inside) return;
            if (keep != null && !keep(vertices[a].Position, vertices[b].Position, vertices[c].Position)) return;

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
