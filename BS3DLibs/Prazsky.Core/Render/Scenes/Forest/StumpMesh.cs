using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// A cut tree stump: a short, slightly tapering log with a flat sawn top — the hard arris where the bark
    /// meets the cut is the detail that makes it read as a stump rather than a post. Built as a
    /// <see cref="LatheMesh"/> with a modest irregularity (the bark is rough, but a stump is still roughly
    /// cylindrical), and a small inner ring at the top to suggest the heartwood without modelling rings.
    /// </summary>
    public sealed class StumpMesh : IProceduralMesh, IDisposable
    {
        private readonly LatheMesh _lathe;

        public VertexBuffer VertexBuffer => _lathe.VertexBuffer;
        public IndexBuffer IndexBuffer => _lathe.IndexBuffer;
        public int PrimitiveCount => _lathe.PrimitiveCount;
        public BoundingSphere BoundingSphere => _lathe.BoundingSphere;

        //Facets around the axis
        private const int SEGMENTS = 10;

        /// <summary>What a stump is built from: the one description its mesh and its <see cref="Rim"/> are both made of.</summary>
        /// <param name="Radius">Radius at the base (the top is narrower — a stump flares at the roots).</param>
        /// <param name="Height">Height of the cut stump.</param>
        /// <param name="IrregularityPhase">Offsets the wobble pattern, so two stumps of different
        /// proportions do not undulate identically — see <see cref="LatheMesh"/>.</param>
        /// <param name="Foot">How far the bark goes on down under y = 0 before it is closed with a floor: 0 for a stump on level
        /// ground. A stump stands upright on a slope, so without a foot its downhill rim is a black edge over the ground.</param>
        internal readonly record struct Shape(float Radius, float Height, float IrregularityPhase, float Foot);

        /// <param name="graphicsDevice">The device the buffers are created on.</param>
        /// <param name="shape">The stump to build.</param>
        internal StumpMesh(GraphicsDevice graphicsDevice, Shape shape) =>
            _lathe = new LatheMesh(graphicsDevice, Profile(shape), SEGMENTS, irregularityAmplitude: Wobble(shape),
                irregularityPhase: shape.IrregularityPhase);

        /// <summary>The lowest ring of the stump <paramref name="shape"/> builds, in order round it, with no mesh and no device: the
        /// edge of its flat underside, which has to be in the ground.</summary>
        internal static Vector3[] Rim(Shape shape)
        {
            List<LathePoint> profile = Profile(shape);
            Vector3[,] rings = LatheMesh.RingPositions(profile, SEGMENTS, Wobble(shape), shape.IrregularityPhase);
            var rim = new Vector3[SEGMENTS];
            for (int s = 0; s < SEGMENTS; s++) rim[s] = rings[profile.Count - 2, s];
            return rim;
        }

        //Less irregular than a rock: bark is rough, but the trunk is still a trunk.
        private static float Wobble(Shape shape) => shape.Radius * 0.10f;

        private static List<LathePoint> Profile(Shape shape)
        {
            (float radius, float height, _, float foot) = shape;
            float topRadius = radius * 0.78f;
            float heartwoodY = height * 0.94f;

            //Traced from the heartwood centre out across the sawn cut (facing up), up the shallow inner wall
            //to the bark rim, then down the irregular bark flank to the ground and in along the buried
            //underside — the top → outside → underside direction LatheMesh documents. The heartwood sits a
            //little below the bark rim, so the cut is not a knife-edge disc.
            return new List<LathePoint>
            {
                new(0f,                    heartwoodY, crease: true),
                new(topRadius * 0.86f,     heartwoodY),                     //the sawn cut, facing the sky
                new(topRadius,             height,  crease: true),          //bark rim, hard edge
                new(radius,                height * 0.4f, wobble: 1f),
                new(radius,                -foot,   crease: true, wobble: foot > 0f ? 1f : 0f),   //hard arris at the ground, or the bark's own line on under it
                new(0f,                    -foot)
            };
        }

        public void Dispose() => _lathe.Dispose();
    }
}
