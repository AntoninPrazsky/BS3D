using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The dragonflies (#1340): over the pond and the brook on Medium, High and Ultra, <see cref="DRAGONFLY_COUNT"/> of them, each
    /// hunting its own stretch of water, hovering and darting. <c>Meadow/Dragonflies.fxh</c> is what one dragonfly is and
    /// where it flies, a function of the scene's clock; this draws them in one instanced draw.
    /// </summary>
    internal sealed class MeadowDragonflies : IDisposable
    {
        /// <summary>How many (<c>Meadow/Dragonflies.fxh</c>'s own, the same).</summary>
        internal const float DRAGONFLY_COUNT = 22f;

        //A part's vertex: the body or a wing, and where on it (MeadowDragonfliesVS)
        private static readonly VertexDeclaration PART_VERTEX = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0));

        //The instance: which one it is (TEXCOORD1)
        private static readonly VertexDeclaration INDEX_INSTANCE = new(new VertexElement(0, VertexElementFormat.Single, VertexElementUsage.TextureCoordinate, 1));

        private const int QUADS = 6;   //the body's two strips and four wings

        private readonly VertexBuffer _parts;
        private readonly IndexBuffer _indices;
        private readonly VertexBuffer _instances;
        private readonly int _count;
        private readonly EffectPass _pass;

        public MeadowDragonflies(GraphicsDevice device, EffectTechnique technique)
        {
            _pass = technique.Passes[0];

            //The body's strips run its length; a wing reaches a little past its tip, so the outline the pixel shader cuts is
            //never cut by the quad
            var vertices = new Vector4[QUADS * 4];
            int v = 0;
            for (int strip = 0; strip < 2; strip++)
            {
                vertices[v++] = new(0f, -1f, -1f, strip); vertices[v++] = new(0f, 1f, -1f, strip);
                vertices[v++] = new(0f, -1f, 1f, strip); vertices[v++] = new(0f, 1f, 1f, strip);
            }
            for (int pair = 2; pair < 4; pair++)
                for (int side = -1; side <= 1; side += 2)
                {
                    vertices[v++] = new(side, -1f, 0f, pair); vertices[v++] = new(side, 1f, 0f, pair);
                    vertices[v++] = new(side, -1f, 1.05f, pair); vertices[v++] = new(side, 1f, 1.05f, pair);
                }
            var indices = new short[QUADS * 6];
            for (int q = 0; q < QUADS; q++)
            {
                int a = 4 * q, n = 6 * q;
                indices[n] = (short)a; indices[n + 1] = (short)(a + 1); indices[n + 2] = (short)(a + 2);
                indices[n + 3] = (short)(a + 1); indices[n + 4] = (short)(a + 3); indices[n + 5] = (short)(a + 2);
            }

            _parts = new VertexBuffer(device, PART_VERTEX, vertices.Length, BufferUsage.WriteOnly);
            _parts.SetData(vertices);
            _indices = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            _indices.SetData(indices);

            _count = (int)DRAGONFLY_COUNT;
            var index = new float[_count];
            for (int i = 0; i < _count; i++) index[i] = i;
            _instances = new VertexBuffer(device, INDEX_INSTANCE, _count, BufferUsage.WriteOnly);
            _instances.SetData(index);
        }

        /// <summary>
        /// Draws them, wherever the lens is: each one too far from it is done in its vertex shader. The effect already holds
        /// this frame's camera, sky, clouds and field (the field's pass set them).
        /// </summary>
        public void Draw(GraphicsDevice device)
        {
            device.Indices = _indices;
            _pass.Apply();
            InstanceBinding.Set(device, _parts, 0, _instances, 0);
            device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, QUADS * 2, _count);
        }

        public void Dispose()
        {
            _parts.Dispose();
            _indices.Dispose();
            _instances.Dispose();
        }
    }
}
