using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// One kind's trees of a far stand, laid out by sector round the axis (#1099, <see cref="InstanceCells"/>) so a draw sends the
    /// sectors the lens looks across: from the play camera about a quarter of the ring, and a stand is thousands of trees all round
    /// it. The daytime forest's stand (<see cref="ForestFarStand"/>) and the lagoon's far shore (<see cref="TropicalFarStand"/>) hold
    /// one per draw; the material and the technique are theirs.
    /// </summary>
    internal sealed class StandInstances : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly VertexBuffer _buffer;
        private readonly InstanceCells _cells;

        /// <summary>How many trees it holds.</summary>
        public int Count { get; }

        /// <param name="device">The device the buffer lives on.</param>
        /// <param name="planted">The trees.</param>
        /// <param name="widest">How far their mesh reaches from its axis, and over its crown, in crown radii: what bounds them for the cull.</param>
        public StandInstances(GraphicsDevice device, List<StandTree> planted, float widest)
        {
            _device = device;

            //Each tree bounded as StandTree.fxh stands it: its trunk and crown over its foot, its crown as wide as its mesh reaches,
            //and as far aside as it leans
            var centres = new Vector3[planted.Count];
            var radii = new float[planted.Count];
            for (int i = 0; i < planted.Count; i++)
            {
                StandTree tree = planted[i];
                float arm = tree.Shape.Y * widest, half = (tree.Place.W + tree.Shape.X + arm) * 0.5f;
                centres[i] = new Vector3(tree.Place.X + tree.Stance.Z * half, tree.Place.Y + half, tree.Place.Z + tree.Stance.W * half);
                radii[i] = half + arm;
            }
            _cells = InstanceCells.Build(centres, radii, out int[] order);

            var laid = new StandTree[planted.Count];
            for (int k = 0; k < order.Length; k++) laid[k] = planted[order[k]];

            Count = laid.Length;
            _buffer = new VertexBuffer(device, StandTree.Declaration, Math.Max(laid.Length, 1), BufferUsage.WriteOnly);
            if (laid.Length > 0) _buffer.SetData(laid);
        }

        /// <summary>
        /// Draws them as <paramref name="mesh"/>, each run of sectors <paramref name="frustum"/> meets. The effect's pass, the mesh's
        /// material and the device's state are the caller's.
        /// </summary>
        public void Draw(IProceduralMesh mesh, BoundingFrustum frustum)
        {
            _device.Indices = mesh.IndexBuffer;

            //Each run bound from its first instance (not a base instance, which MonoGame's OpenGL ES backend refuses)
            int runs = _cells.Runs(frustum);
            for (int r = 0; r < runs; r++)
            {
                InstanceBinding.Set(_device, mesh.VertexBuffer, 0, _buffer, _cells.RunStart[r]);
                _device.DrawInstanced(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount, _cells.RunCount[r]);
            }
        }

        public void Dispose() => _buffer.Dispose();
    }
}
