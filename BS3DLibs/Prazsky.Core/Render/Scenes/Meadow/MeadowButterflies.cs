using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The butterflies (#1340): life over the meadow on Medium, High and Ultra, the simple model of them
    /// (<see cref="MeadowInsects"/> draws the nearest on High and Ultra). Each of the <see cref="BUTTERFLY_CELL"/> cells round
    /// the lens may keep one, more where the flowers stand thick, fluttering low over the grass round a home of its own and
    /// shrinking away towards <see cref="BUTTERFLY_FAR"/>. <c>Meadow/Butterflies.fxh</c> is what one butterfly is, its flight
    /// and its wings a function of the scene's clock; this lays the cells and draws them in one instanced draw.
    /// </summary>
    internal sealed class MeadowButterflies : IDisposable
    {
        /// <summary>World units a side of a cell that may keep one (<c>Meadow/Butterflies.fxh</c>'s own, the same).</summary>
        internal const float BUTTERFLY_CELL = 6f;

        /// <summary>Past this from the lens none is drawn (the shader's own, the same): far enough for the play camera, behind
        /// the gun, to see them over the field beyond the island.</summary>
        internal const float BUTTERFLY_FAR = 80f;

        //A part's vertex: a wing or the body, and where on it (MeadowButterfliesVS)
        private static readonly VertexDeclaration PART_VERTEX = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0));

        //The instance: its cell's offset, in cells (TEXCOORD1)
        private static readonly VertexDeclaration CELL_INSTANCE = new(new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1));

        private const int QUADS = 4;   //two wings and the body's two strips

        private readonly VertexBuffer _parts;
        private readonly IndexBuffer _indices;
        private readonly VertexBuffer _cells;
        private readonly VertexBuffer _gathered;   //the cells of the group a close shot gathers (MeadowPosy)
        private readonly int _count;
        private readonly EffectParameter _origin;
        private readonly EffectPass _pass;

        public MeadowButterflies(GraphicsDevice device, Effect effect, EffectTechnique technique)
        {
            _pass = technique.Passes[0];
            _origin = effect.Parameters["ButterflyOrigin"];

            //A wing reaches a little past its forewing's tip, so the outline the pixel shader cuts is never cut by the quad
            var vertices = new Vector4[]
            {
                new(-1f, -1f, 0f, 0f), new(-1f, 1f, 0f, 0f), new(-1f, -1f, 1.05f, 0f), new(-1f, 1f, 1.05f, 0f),
                new(1f, -1f, 0f, 0f), new(1f, 1f, 0f, 0f), new(1f, -1f, 1.05f, 0f), new(1f, 1f, 1.05f, 0f),
                new(0f, -1f, -1f, 0f), new(0f, 1f, -1f, 0f), new(0f, -1f, 1f, 0f), new(0f, 1f, 1f, 0f),
                new(0f, -1f, -1f, 1f), new(0f, 1f, -1f, 1f), new(0f, -1f, 1f, 1f), new(0f, 1f, 1f, 1f),
            };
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

            Vector2[] offsets = MeadowBlades.Offsets(BUTTERFLY_CELL, BUTTERFLY_FAR);
            _cells = new VertexBuffer(device, CELL_INSTANCE, offsets.Length, BufferUsage.WriteOnly);
            _cells.SetData(offsets);
            _count = offsets.Length;
            _gathered = new VertexBuffer(device, CELL_INSTANCE, MeadowPosy.BUTTERFLY_CELLS.Length, BufferUsage.WriteOnly);
            _gathered.SetData(MeadowPosy.BUTTERFLY_CELLS);
        }

        /// <summary>
        /// Draws them, wherever the lens is: from high over the field the cells are still laid and each is done in its vertex
        /// shader at the first roll or at its distance. The effect already holds this frame's camera, sky, clouds and field (the
        /// field's pass set them).
        /// </summary>
        public void Draw(GraphicsDevice device, Vector3 lens)
        {
            Draw(device, new Vector2(MathF.Floor(lens.X / BUTTERFLY_CELL), MathF.Floor(lens.Z / BUTTERFLY_CELL)), _cells, _count);
        }

        /// <summary>Draws the group a close shot gathers in their place (#1406, <see cref="MeadowPosy"/>): the effect's
        /// <c>InsectGather</c> says where.</summary>
        public void DrawGathered(GraphicsDevice device) => Draw(device, Vector2.Zero, _gathered, MeadowPosy.BUTTERFLY_CELLS.Length);

        private void Draw(GraphicsDevice device, Vector2 origin, VertexBuffer cells, int count)
        {
            _origin.SetValue(origin);
            device.Indices = _indices;
            _pass.Apply();
            InstanceBinding.Set(device, _parts, 0, cells, 0);
            device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, QUADS * 2, count);
        }

        public void Dispose()
        {
            _parts.Dispose();
            _indices.Dispose();
            _cells.Dispose();
            _gathered.Dispose();
        }
    }
}
