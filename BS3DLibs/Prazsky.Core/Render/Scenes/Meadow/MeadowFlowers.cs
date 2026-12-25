using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The flowers standing up (#1340): near the lens on Medium, High and Ultra each of the field's big flowers stands on a stem over the
    /// rosette the field paints for it, so a low lens sees the meadow's colour above the blades (<see cref="MeadowBlades"/>)
    /// and not buried under them. <c>Meadow/Flowers.fxh</c> is what one flower is, rolled by the field's own
    /// <c>MeadowFlowerIn</c> off the cell's integer seed; this lays the cells and draws them in one instanced draw.
    /// <para>
    /// <b>The hand-over is to the paint, where the two are one.</b> Within <see cref="FULL"/> a flower stands whole; by
    /// <see cref="DOWN"/> its stem has sunk and its head lies flat on the ground over its paint, its outline the paint's; from
    /// there to <see cref="FAR"/> it dithers away. The field draws a big flower's paint only from <see cref="DOWN"/> out while
    /// these are drawn (<c>FlowerStand</c>), so no flower is painted under one standing over it.
    /// </para>
    /// </summary>
    internal sealed class MeadowFlowers : IDisposable
    {
        /// <summary>How far from the lens a flower stands whole, world units.</summary>
        internal const float FULL = 11f;

        /// <summary>Where its head has come down to lie on its paint, world units.</summary>
        internal const float DOWN = 16f;

        /// <summary>Where it is gone, dithered away over its paint, world units.</summary>
        internal const float FAR = 20f;

        /// <summary>The head's fan: this many segments round its eye, its middle ring and its rim, whose points circumscribe
        /// the petals' reach (<c>Meadow/Flowers.fxh</c>'s own, the same).</summary>
        internal const int FLOWER_SEGMENTS = 16;

        /// <summary>The fan's middle ring, a share of its radius, where a cup bends.</summary>
        internal const float MID_RING = 0.55f;

        /// <summary>The stem's segments: two vertices a segment's foot and two at its top.</summary>
        internal const int STEM_SEGMENTS = 3;

        //A part's vertex: stem or head, and where on it (MeadowFlowersVS)
        private static readonly VertexDeclaration PART_VERTEX = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0));

        //The instance: its cell's offset, in cells (TEXCOORD1)
        private static readonly VertexDeclaration CELL_INSTANCE = new(new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1));

        private readonly VertexBuffer _parts;
        private readonly IndexBuffer _indices;
        private readonly VertexBuffer _cells;
        private readonly int _count, _triangles;
        private readonly EffectParameter _origin, _pixel;
        private readonly EffectPass _pass;
        private readonly float _spacing;

        public MeadowFlowers(GraphicsDevice device, Effect effect, EffectTechnique technique, float spacing)
        {
            _pass = technique.Passes[0];
            _origin = effect.Parameters["FlowerOrigin"];
            _pixel = effect.Parameters["BladePixel"];
            _spacing = spacing;

            int stemVertices = 2 * (STEM_SEGMENTS + 1);
            var vertices = new Vector4[stemVertices + 1 + 2 * FLOWER_SEGMENTS];
            int v = 0;
            for (int s = 0; s <= STEM_SEGMENTS; s++)
            {
                float t = s / (float)STEM_SEGMENTS;
                vertices[v++] = new Vector4(0f, t, -1f, 0f);
                vertices[v++] = new Vector4(0f, t, 1f, 0f);
            }
            int eye = v;
            vertices[v++] = new Vector4(1f, 0f, 0f, 0f);
            for (int k = 0; k < FLOWER_SEGMENTS; k++) vertices[v++] = new Vector4(1f, k / (float)FLOWER_SEGMENTS, MID_RING, 0f);
            for (int k = 0; k < FLOWER_SEGMENTS; k++) vertices[v++] = new Vector4(1f, k / (float)FLOWER_SEGMENTS, 1f, 0f);

            _triangles = 2 * STEM_SEGMENTS + 3 * FLOWER_SEGMENTS;
            var indices = new short[_triangles * 3];
            int n = 0;
            for (int s = 0; s < STEM_SEGMENTS; s++)
            {
                int a = 2 * s;
                indices[n++] = (short)a; indices[n++] = (short)(a + 1); indices[n++] = (short)(a + 2);
                indices[n++] = (short)(a + 1); indices[n++] = (short)(a + 3); indices[n++] = (short)(a + 2);
            }
            int mid = eye + 1, rim = eye + 1 + FLOWER_SEGMENTS;
            for (int k = 0; k < FLOWER_SEGMENTS; k++)
            {
                int k1 = (k + 1) % FLOWER_SEGMENTS;
                indices[n++] = (short)eye; indices[n++] = (short)(mid + k); indices[n++] = (short)(mid + k1);
                indices[n++] = (short)(mid + k); indices[n++] = (short)(rim + k); indices[n++] = (short)(rim + k1);
                indices[n++] = (short)(mid + k); indices[n++] = (short)(rim + k1); indices[n++] = (short)(mid + k1);
            }

            _parts = new VertexBuffer(device, PART_VERTEX, vertices.Length, BufferUsage.WriteOnly);
            _parts.SetData(vertices);
            _indices = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            _indices.SetData(indices);

            Vector2[] offsets = MeadowBlades.Offsets(spacing, FAR);
            _cells = new VertexBuffer(device, CELL_INSTANCE, offsets.Length, BufferUsage.WriteOnly);
            _cells.SetData(offsets);
            _count = offsets.Length;
        }

        /// <summary>
        /// Draws them, unless the lens stands higher over the ground under it than <see cref="FAR"/> and the most the ground
        /// rises within it (<see cref="MeadowBlades.Rise"/> of the blades' middle ring, whose reach is longer): the effect
        /// already holds this frame's camera, sky, clouds and field (the field's pass set them).
        /// </summary>
        public void Draw(GraphicsDevice device, Vector3 lens, Matrix projection, float ground)
        {
            if (lens.Y - ground > FAR + MeadowBlades.Rise(1)) return;

            _pixel.SetValue(2f / (MathF.Max(projection.M22, 1e-4f) * MathF.Max(device.Viewport.Height, 1)));
            _origin.SetValue(new Vector2(MathF.Floor(lens.X / _spacing), MathF.Floor(lens.Z / _spacing)));
            device.Indices = _indices;
            _pass.Apply();
            InstanceBinding.Set(device, _parts, 0, _cells, 0);
            device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, _triangles, _count);
        }

        public void Dispose()
        {
            _parts.Dispose();
            _indices.Dispose();
            _cells.Dispose();
        }
    }
}
