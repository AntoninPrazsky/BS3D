using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The bees (#1340): bumblebees at the flowers near the lens on Medium, High and Ultra, the simple
    /// model of them (<see cref="MeadowInsects"/> draws the nearest on High and Ultra). A share of the big flowers that stand keeps
    /// one, which flies from flower to flower round its own, lands on each and crawls about its middle; each shrinks away towards
    /// <see cref="BEE_FAR"/>. <c>Meadow/Bees.fxh</c> is what one bee is, its round a function of the scene's clock; this lays the
    /// flowers' cells round the lens and draws them in one instanced draw.
    /// </summary>
    internal sealed class MeadowBees : IDisposable
    {
        /// <summary>Past this from the lens none is drawn (the shader's own, the same): the flowers' own reach
        /// (<see cref="MeadowFlowers.FAR"/>), past which a flower is only the field's paint.</summary>
        internal const float BEE_FAR = 20f;

        //A part's vertex: the body or a wing, and where on it (MeadowBeesVS)
        private static readonly VertexDeclaration PART_VERTEX = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0));

        //The instance: its cell's offset, in cells (TEXCOORD1)
        private static readonly VertexDeclaration CELL_INSTANCE = new(new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1));

        private const int QUADS = 3;   //the body and two wings

        private readonly VertexBuffer _parts;
        private readonly IndexBuffer _indices;
        private readonly VertexBuffer _cells;
        private readonly int _count;
        private readonly float _spacing;
        private readonly EffectParameter _origin;
        private readonly EffectPass _pass;

        /// <summary>Lays the big flowers' cells (<paramref name="spacing"/>, <see cref="FlowersConfig.Spacing"/>) within
        /// <see cref="BEE_FAR"/> of the lens: each may keep one, whose own flower is its cell's.</summary>
        public MeadowBees(GraphicsDevice device, Effect effect, EffectTechnique technique, float spacing)
        {
            _pass = technique.Passes[0];
            _origin = effect.Parameters["BeeOrigin"];
            _spacing = spacing;

            //The body's quad across it both ways; a wing's along the body and out from its root
            var vertices = new Vector4[]
            {
                new(0f, -1f, -1f, 0f), new(0f, 1f, -1f, 0f), new(0f, -1f, 1f, 0f), new(0f, 1f, 1f, 0f),
                new(-1f, -1f, 0f, 0f), new(-1f, 1f, 0f, 0f), new(-1f, -1f, 1f, 0f), new(-1f, 1f, 1f, 0f),
                new(1f, -1f, 0f, 0f), new(1f, 1f, 0f, 0f), new(1f, -1f, 1f, 0f), new(1f, 1f, 1f, 0f),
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

            Vector2[] offsets = MeadowBlades.Offsets(spacing, BEE_FAR);
            _cells = new VertexBuffer(device, CELL_INSTANCE, offsets.Length, BufferUsage.WriteOnly);
            _cells.SetData(offsets);
            _count = offsets.Length;
        }

        /// <summary>
        /// Draws them, unless the lens stands higher over the ground under it than <see cref="BEE_FAR"/> and the most the ground
        /// rises within it, as the flowers are skipped (a bee is drawn by its own flower's distance, the flowers' reach): each
        /// cell's is done in its vertex shader at the first roll, at its flower or at its distance. The effect already holds
        /// this frame's camera, sky, clouds, field and the flowers' stand (the field's pass and the backdrop set them).
        /// </summary>
        public void Draw(GraphicsDevice device, Vector3 lens, float ground)
        {
            if (lens.Y - ground > BEE_FAR + MeadowBlades.Rise(1)) return;

            _origin.SetValue(new Vector2(MathF.Floor(lens.X / _spacing), MathF.Floor(lens.Z / _spacing)));
            device.Indices = _indices;
            _pass.Apply();
            InstanceBinding.Set(device, _parts, 0, _cells, 0);
            device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, QUADS * 2, _count);
        }

        public void Dispose()
        {
            _parts.Dispose();
            _indices.Dispose();
            _cells.Dispose();
        }
    }
}
