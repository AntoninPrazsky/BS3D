using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;

namespace Prazsky.BS3D
{
    //The buckshot (a clump of pellets) in the renderer (#1313): its figures, its draw and its store. It draws with the
    //metal style's shader (Shaders/InstancedModel/BallMetal.fxh); its bucket region, the draw walk and the special kinds'
    //shared draw are in BallRenderSet.cs, and its routing in BallDrawFrame.Route.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// Where each pellet of a clump sits, in the ball's own frame, and how big it is (#257). <b>Since the owner's verdict
        /// of 2026-10-07</b> - "I didn't quite understand what buckshot is; it looks like some rubbery bubbly tangle" - it is
        /// a handful of small lead shot packed tight, not twenty pearly beads: thirty-two pellets on the outside (the twelve
        /// corners of an icosahedron and the twenty of a dodecahedron, which together cover a sphere evenly) touching their
        /// neighbours, and six inside to fill what the gaps show, each a size and a place of its own within a few percent
        /// (#640: a perfect pile reads as a mould, not as shot). The outline stays inside the ball's (0.5), so it never draws
        /// past the cell the simulation gives it - the rock's rule.
        /// </summary>
        public const int BUCKSHOT_PELLETS = 38;
        private const float BUCKSHOT_PELLET_SCALE = 0.25f;      //of a ball: a pellet of radius 0.125
        private const float BUCKSHOT_PELLET_REACH = 0.355f;     //an outer pellet's centre from the ball's
        private const float BUCKSHOT_INNER_REACH = 0.15f;       //an inner one's
        private const float BUCKSHOT_SIZE_JITTER = 0.12f;       //how far a pellet's size strays from the rest, either way
        private const float BUCKSHOT_PLACE_JITTER = 0.018f;     //and its place, in ball units

        //The pellets' colour: lead, a blue-grey, and no colour a player could take for one of the thirteen. The metal shading
        //mirrors what is round it, so the tint is set lighter than lead looks: at 0.46 (and 0.08 emission) the shot came out
        //black as caviar under the big top's dark canvas (photographed). It was a pearly 0.82 grey on porcelain until the
        //owner's verdict: pearly beads are what read as bubbles
        private static readonly Vector3 BUCKSHOT_TINT = new(0.74f, 0.76f, 0.8f);

        //Lead is polished by handling, not brushed: the metal shading with no brush lines, and a reflection a little under the
        //metal balls' so the shot stays duller than a ball bearing
        private const float BUCKSHOT_METAL_REFLECTANCE = 1.4f;
        private const float BUCKSHOT_EMISSION = 0.22f;

        //How far a falling clump's pellets stand out from its centre, against a hanging one's: loosened into a spray
        private const float BUCKSHOT_LOOSE_SPREAD = 1.9f;
        private static readonly Vector3[] BUCKSHOT_OFFSETS = PelletPlaces(out BUCKSHOT_SIZES);
        private static readonly float[] BUCKSHOT_SIZES;

        private static Vector3[] PelletPlaces(out float[] sizes)
        {
            float phi = (1f + MathF.Sqrt(5f)) * 0.5f, inv = 1f / phi;
            List<Vector3> outer = new();

            //The dodecahedron's twenty corners
            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                    for (int c = -1; c <= 1; c += 2)
                        outer.Add(new Vector3(a, b, c));

            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                {
                    outer.Add(new Vector3(0f, a * inv, b * phi));
                    outer.Add(new Vector3(a * inv, b * phi, 0f));
                    outer.Add(new Vector3(a * phi, 0f, b * inv));
                }

            //And the icosahedron's twelve, which sit over the dodecahedron's faces
            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                {
                    outer.Add(new Vector3(0f, a, b * phi));
                    outer.Add(new Vector3(a, b * phi, 0f));
                    outer.Add(new Vector3(a * phi, 0f, b));
                }

            List<Vector3> places = new();
            foreach (Vector3 corner in outer) places.Add(Vector3.Normalize(corner) * BUCKSHOT_PELLET_REACH);

            //Six inside, on the axes
            places.Add(new Vector3(BUCKSHOT_INNER_REACH, 0f, 0f));
            places.Add(new Vector3(-BUCKSHOT_INNER_REACH, 0f, 0f));
            places.Add(new Vector3(0f, BUCKSHOT_INNER_REACH, 0f));
            places.Add(new Vector3(0f, -BUCKSHOT_INNER_REACH, 0f));
            places.Add(new Vector3(0f, 0f, BUCKSHOT_INNER_REACH));
            places.Add(new Vector3(0f, 0f, -BUCKSHOT_INNER_REACH));

            //Each pellet its own size and a little off its place, from a hash of its index: the same every run
            sizes = new float[places.Count];
            for (int i = 0; i < places.Count; i++)
            {
                sizes[i] = 1f + BUCKSHOT_SIZE_JITTER * Hash(i, 1);
                Vector3 nudge = new(Hash(i, 2), Hash(i, 3), Hash(i, 4));
                places[i] += nudge * BUCKSHOT_PLACE_JITTER;

                //Never past the ball's outline, however the two strays add up
                float reach = places[i].Length() + BUCKSHOT_PELLET_SCALE * 0.5f * sizes[i];
                if (reach > 0.49f) places[i] *= (places[i].Length() - (reach - 0.49f)) / places[i].Length();
            }

            return places.ToArray();

            static float Hash(int i, int salt)
            {
                uint h = (uint)(i * 2654435761u) ^ (uint)(salt * 374761393u);
                h ^= h >> 13;
                h *= 0x85EBCA6Bu;
                h ^= h >> 16;
                return h / (float)uint.MaxValue * 2f - 1f;
            }
        }

        /// <summary>
        /// The buckshot's pellets (#257): lead shot, in the metal shading with no brush lines, whatever the level's balls are
        /// made of. Glazed porcelain in a pearly grey until the owner's verdict of 2026-10-07, which read the clump as "a
        /// rubbery bubbly tangle". The metal style's own figures are stated here first - a level of vinyl or bubble balls has
        /// never set them, which is how the porcelain's first cut drew every pellet near-black - and the level's style is
        /// put back after, as every special draw does.
        /// </summary>
        private void DrawBuckshot(ICamera camera)
        {
            bool any = false;
            for (int lod = 0; lod < LodCount && !any; lod++) any = _counts[BUCKSHOT_REGION_START + lod] > 0;
            if (!any) return;

            foreach (InstancedModelRenderer renderer in _renderers)
            {
                renderer.MetalBrushFrequency = METAL_BRUSH_FREQUENCY;
                renderer.MetalBrushDepth = 0f;
                renderer.MetalReflectance = BUCKSHOT_METAL_REFLECTANCE;
            }

            DrawTintlessRegion(camera, BUCKSHOT_REGION_START, BallShading.Metal, BUCKSHOT_EMISSION, 0f, 0f,
                BasicEffectParamsProvider.Buckshot, BUCKSHOT_TINT, BUCKSHOT_PELLETS);
        }

        /// <summary>
        /// One clump of buckshot (#257) as <see cref="BUCKSHOT_PELLETS"/> pellets, each placed in the ball's own frame so
        /// the clump turns and swings with the body the simulation gives it. A pellet is a quarter of a ball across, so it is
        /// drawn a level of detail coarser than the ball's own - the projected-size rule the LODs are chosen by.
        /// </summary>
        internal void StoreBuckshot(int lod, in ModelInstance instance, bool loose = false)
        {
            //Loosened when the clump has been cut down and is falling, so it reads as pouring out rather than as a ball
            //dropping whole - drawn only: the body is still the one sphere the simulation drops
            float spread = loose ? BUCKSHOT_LOOSE_SPREAD : 1f;

            int pelletLod = Math.Min(lod + 1, LodCount - 1);
            Matrix ball = instance.World;

            for (int i = 0; i < BUCKSHOT_OFFSETS.Length; i++)
            {
                Vector3 offset = BUCKSHOT_OFFSETS[i] * spread;
                Matrix pellet = ball;
                float scale = BUCKSHOT_PELLET_SCALE * BUCKSHOT_SIZES[i];

                //Scaled in the ball's frame, and moved to the pellet's place in it: the rotation's rows times the scale,
                //the translation the offset carried through the ball's own matrix
                pellet.M11 *= scale; pellet.M12 *= scale; pellet.M13 *= scale;
                pellet.M21 *= scale; pellet.M22 *= scale; pellet.M23 *= scale;
                pellet.M31 *= scale; pellet.M32 *= scale; pellet.M33 *= scale;

                Vector3 at = Vector3.Transform(offset, ball);
                pellet.M41 = at.X;
                pellet.M42 = at.Y;
                pellet.M43 = at.Z;

                ModelInstance placed = instance;
                placed.World = pellet;
                StoreAt(BUCKSHOT_REGION_START + pelletLod, placed);
            }
        }
    }
}
