using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The grass standing up (#1340): blades near the lens on High and Ultra, over the field's own grass and fading into it with
    /// distance, so a low lens looks through grass and not across a painted carpet. <c>Meadow/Blades.fxh</c> is what one blade is;
    /// this lays the cells they stand in and draws them, one instanced draw a ring.
    /// <para>
    /// <b>The cells are fixed to the world.</b> Each ring is a disc of cells round the cell under the lens, and the shader rolls a
    /// cell's blades off its integer coordinates: as the lens moves the disc moves by whole cells and every blade stays where it
    /// grew. Nothing is laid per frame but two uniforms a ring.
    /// </para>
    /// <para>
    /// <b>The rings hand over at one density.</b> Ring <c>k</c>'s cells are <see cref="Cell"/>, twice the last's, so it can hold a
    /// quarter of the last's blades to the unit of ground; past <see cref="KeepAll"/> its blades survive for <c>KeepAll /
    /// distance</c>, which falls to a quarter at <see cref="Reach"/>, where the next ring, whose <see cref="KeepAll"/> that is,
    /// begins with every blade. So the blades to the unit of ground fall as one over the distance all the way out, which over
    /// level ground keeps about as many blades on every pixel of it, and no ring's edge is a step in them; the two rings are
    /// eased across the last fifth before it so that no circle of blades swaps at once. A blade let go shrinks away by its own
    /// roll as the lens recedes, never pops.
    /// </para>
    /// </summary>
    internal sealed class MeadowBlades : IDisposable
    {
        /// <summary>A cell's blades: the mesh holds this many, each rolled its own place in the cell.</summary>
        internal const int BLADES = 8;

        /// <summary>A blade's segments under its tip: two vertices a segment's foot and one at the tip.</summary>
        internal const int SEGMENTS = 3;

        /// <summary>The finest ring's cell, world units: <see cref="BLADES"/> to it is 128 blades to the unit near the lens.</summary>
        internal const float CELL = 0.25f;

        /// <summary>How far from the lens the finest ring keeps all its blades, world units.</summary>
        internal const float FULL = 2f;

        /// <summary>The rings: the last ends at <see cref="FAR"/>, past which the field's grass alone.</summary>
        internal const int RINGS = 3;

        /// <summary>How far from the lens the last ring ends, world units, short of where the next would keep all its blades: the
        /// last fifth before it eases the blades out, and past it they would be a few pixels tall.</summary>
        internal const float FAR = 48f;

        /// <summary>
        /// How much darker the field's ground is between the blades by the lens (<c>BladeSward</c> in <c>Meadow.fx</c>), easing to
        /// none by <see cref="FAR"/>: what is seen between blades is their own shaded lower halves, and on open grass with its
        /// velvet the blades read as black stubble in a shadow.
        /// </summary>
        internal const float SWARD = 0.3f;

        /// <summary>Ring <paramref name="ring"/>'s cell, world units: twice the one before.</summary>
        internal static float Cell(int ring) => CELL * (1 << ring);

        /// <summary>How far from the lens ring <paramref name="ring"/> keeps all its blades: four times the one before.</summary>
        internal static float KeepAll(int ring) => FULL * (1 << (2 * ring));

        /// <summary>Where ring <paramref name="ring"/> ends: where the next keeps all its blades, and the last at <see cref="FAR"/>.</summary>
        internal static float Reach(int ring) => ring == RINGS - 1 ? FAR : KeepAll(ring + 1);

        /// <summary>Where ring <paramref name="ring"/> begins: where the one before ends, and the lens for the first.</summary>
        internal static float Begins(int ring) => ring == 0 ? 0f : Reach(ring - 1);

        /// <summary>
        /// The cells of a ring's disc, in cells from the one under the lens: every cell that could hold a blade within
        /// <paramref name="reach"/> of the lens wherever in its cell the lens stands. A cell's centre is at most half a diagonal
        /// off the lens' cell's offset and a blade at most half a diagonal off its cell's centre, so a margin of one and a half
        /// cells (more than the diagonal's 1.42) takes every one.
        /// </summary>
        internal static Vector2[] Offsets(float cell, float reach)
        {
            float radius = reach / cell + 1.5f;
            int r = (int)MathF.Ceiling(radius);
            var offsets = new List<Vector2>();
            for (int j = -r; j <= r; j++)
                for (int i = -r; i <= r; i++)
                    if (i * i + j * j <= radius * radius) offsets.Add(new Vector2(i, j));
            return offsets.ToArray();
        }

        //The blade's vertex: which blade of its cell, how far up it, which edge (MeadowBladesVS)
        private static readonly VertexDeclaration BLADE_VERTEX = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0));

        //The instance: its cell's offset, in cells (TEXCOORD1)
        private static readonly VertexDeclaration CELL_INSTANCE = new(new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1));

        private readonly VertexBuffer _blades;
        private readonly IndexBuffer _indices;
        private readonly VertexBuffer[] _cells = new VertexBuffer[RINGS];
        private readonly int[] _counts = new int[RINGS];
        private readonly EffectParameter _ring, _origin, _pixel, _salt;
        private readonly EffectPass _pass;

        //The triangles of one cell's blades: two a segment and one at the tip, each
        private const int TRIANGLES = BLADES * (2 * SEGMENTS - 1);

        public MeadowBlades(GraphicsDevice device, Effect effect, EffectTechnique technique)
        {
            _pass = technique.Passes[0];
            _ring = effect.Parameters["BladeRing"];
            _origin = effect.Parameters["BladeOrigin"];
            _pixel = effect.Parameters["BladePixel"];
            _salt = effect.Parameters["BladeSalt"];

            int perBlade = 2 * SEGMENTS + 1;
            var vertices = new Vector4[BLADES * perBlade];
            var indices = new short[TRIANGLES * 3];
            int v = 0, n = 0;
            for (int b = 0; b < BLADES; b++)
            {
                int first = v;
                for (int s = 0; s < SEGMENTS; s++)
                {
                    float t = s / (float)SEGMENTS;
                    vertices[v++] = new Vector4(b, t, -1f, 0f);
                    vertices[v++] = new Vector4(b, t, 1f, 0f);
                }
                vertices[v++] = new Vector4(b, 1f, 0f, 0f);

                for (int s = 0; s < SEGMENTS - 1; s++)
                {
                    int a = first + 2 * s;
                    indices[n++] = (short)a; indices[n++] = (short)(a + 1); indices[n++] = (short)(a + 2);
                    indices[n++] = (short)(a + 1); indices[n++] = (short)(a + 3); indices[n++] = (short)(a + 2);
                }
                int top = first + 2 * (SEGMENTS - 1);
                indices[n++] = (short)top; indices[n++] = (short)(top + 1); indices[n++] = (short)(top + 2);
            }

            _blades = new VertexBuffer(device, BLADE_VERTEX, vertices.Length, BufferUsage.WriteOnly);
            _blades.SetData(vertices);
            _indices = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            _indices.SetData(indices);

            for (int ring = 0; ring < RINGS; ring++)
            {
                Vector2[] offsets = Offsets(Cell(ring), Reach(ring));
                _cells[ring] = new VertexBuffer(device, CELL_INSTANCE, offsets.Length, BufferUsage.WriteOnly);
                _cells[ring].SetData(offsets);
                _counts[ring] = offsets.Length;
            }
        }

        /// <summary>
        /// Draws every ring the lens is near enough to: the effect already holds this frame's camera, sky, clouds and field (the
        /// field's pass set them), and a ring whose nearest blade could not be within its reach, the lens standing higher over
        /// the ground under it than that, is skipped whole. <paramref name="ground"/> is the field's height under the lens.
        /// </summary>
        public void Draw(GraphicsDevice device, Vector3 lens, Matrix projection, float ground)
        {
            _pixel.SetValue(2f / (MathF.Max(projection.M22, 1e-4f) * MathF.Max(device.Viewport.Height, 1)));
            device.Indices = _indices;
            for (int ring = 0; ring < RINGS; ring++)
            {
                if (lens.Y - ground > Reach(ring)) continue;

                float cell = Cell(ring);
                _ring.SetValue(new Vector4(cell, Begins(ring), Reach(ring), KeepAll(ring)));
                _origin.SetValue(new Vector2(MathF.Floor(lens.X / cell), MathF.Floor(lens.Z / cell)));
                _salt.SetValue(ring * 977f);
                _pass.Apply();
                InstanceBinding.Set(device, _blades, 0, _cells[ring], 0);
                device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, TRIANGLES, _counts[ring]);
            }
        }

        public void Dispose()
        {
            _blades.Dispose();
            _indices.Dispose();
            foreach (VertexBuffer cells in _cells) cells?.Dispose();
        }
    }
}
