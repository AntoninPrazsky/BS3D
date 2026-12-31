using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What a savanna plant drawn as a foliage dome casts into the sun's map</b> (#1435): the clumps of a shrub as big as the dome
    /// (<see cref="MeadowShrubMesh.Clumps"/>), each broken into <see cref="BLOBS"/> small octahedra, and never drawn on the screen
    /// (<see cref="SavannaScatter.CastersFor"/>). The one caster of a treeline mass on every tier that has a map and at every distance,
    /// whether the lens sees its dome or its shrub, so nothing on the ground changes the frame a mass crosses its swap's radius; and the
    /// scrub's and the bushes' on Medium, which draws them as domes.
    /// <para>
    /// <b>Why neither of the two meshes a mass is drawn as.</b> The <b>dome</b> is one smooth solid: under the savanna's sun, 17 degrees up,
    /// its shadow is over three times as long as it is high and lies on a hillside as a flat slab with straight sides and rounded
    /// corners, nothing of a plant in it. The <b>leaf cards</b> of a mass's shrub throw the right
    /// shadow, clumps with the light between them, and are the dearest thing in the map: a thousand cards a mass, each texel of each cut
    /// by the leaf's mask, over an 8192 map with no depth test. These octahedra throw the cards' shadow as far as a texel of the map can
    /// tell, through the solid caster's program, which cuts nothing.
    /// </para>
    /// <para>
    /// ⚠ <b>Every octahedron stands inside the dome</b> (<see cref="FoliageMass"/>): one that sticks out of it on the sun's side shades
    /// the dome's own lit face, dark claw marks on a smooth bush, seen wherever the lens looks away from the sun.
    /// </para>
    /// </summary>
    internal sealed class ClumpCasterMesh : UploadedMesh
    {
        /// <summary>
        /// How many octahedra stand for a clump. Fewer and bigger, their flat sides show at the shadow's far end, where a clump lies
        /// alone on the grass (at 4 a clump the ends photographed as torn paper); more cost triangles nothing on the ground shows.
        /// </summary>
        internal const int BLOBS = 10;

        //An octahedron's middle radius against its clump's, the share of it the roll moves it by either way, and how far from the clump's
        //centre they stand. Together the light a mass lets through: SavannaTreelineShadowTests holds it between a lace and a slab
        private const float BLOB_SIZE = 0.28f, BLOB_ROLL = 0.25f, BLOB_REACH = 0.75f;

        //A clump is a spray flattened to this of its width (MeadowTreeMesh.AddSpray's half-height, as MeadowShrubMesh asks for it)
        private const float CLUMP_FLATTEN = 0.8f;

        //How far out towards the dome's surface an octahedron's corner may stand, a share of the way from the dome's middle: short of it by
        //more than the map's texel and the lookup's spread, on the smallest bush
        internal const float INSIDE = 0.94f;

        /// <summary>A dome of leaf by what <see cref="FoliageMesh"/> is built from, on the vertical axis: the one a caster stands in for.</summary>
        internal readonly record struct FoliageMass(float Radius, float HalfHeight, float CentreY, int Seed, FoliageStyle Style)
        {
            public Vector3 Centre => new(0f, CentreY, 0f);

            public List<VertexPositionNormalTexture> Vertices()
            {
                var vertices = new List<VertexPositionNormalTexture>();
                FoliageMesh.Generate(vertices, new List<short>(), Radius, HalfHeight, Centre, Seed, Style);
                return vertices;
            }
        }

        public ClumpCasterMesh(GraphicsDevice device, IReadOnlyList<(Vector3 Centre, float Radius)> clumps, int seed, in FoliageMass dome)
            : this(device, Build(clumps, seed, dome))
        {
        }

        private ClumpCasterMesh(GraphicsDevice device, (List<VertexPositionNormalTexture> Vertices, List<short> Indices, BoundingSphere Bounds) built)
            : base(device, built.Vertices, built.Indices, built.Bounds)
        {
        }

        /// <summary>The caster as lists, with no device: what the constructor uploads and what a test reads. The octahedra of a clump are
        /// laid over a sphere of <see cref="BLOB_REACH"/> of its radius, evenly from its top to its foot at rolled bearings, each at a rolled
        /// size and turn, and one that would stick out of <paramref name="dome"/> is drawn in towards the dome's middle, smaller by as much,
        /// until it does not (<see cref="INSIDE"/>). Wound clockwise seen from outside, as every procedural mesh is, though the caster's pass culls nothing.</summary>
        internal static (List<VertexPositionNormalTexture> Vertices, List<short> Indices, BoundingSphere Bounds) Build(
            IReadOnlyList<(Vector3 Centre, float Radius)> clumps, int seed, in FoliageMass dome)
        {
            List<VertexPositionNormalTexture> shell = dome.Vertices();
            Vector3 middle = dome.Centre;
            var vertices = new List<VertexPositionNormalTexture>(clumps.Count * BLOBS * 6);
            var indices = new List<short>(clumps.Count * BLOBS * 24);
            var rng = new Random(seed);
            Span<Vector3> corners = stackalloc Vector3[6];

            foreach ((Vector3 centre, float radius) in clumps)
                for (int b = 0; b < BLOBS; b++)
                {
                    float y = 1f - 2f * (b + 0.5f) / BLOBS, ring = MathF.Sqrt(1f - y * y), a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    Vector3 at = centre + new Vector3(MathF.Cos(a) * ring, y * CLUMP_FLATTEN, MathF.Sin(a) * ring) * (radius * BLOB_REACH);
                    float size = radius * BLOB_SIZE * (1f - BLOB_ROLL + 2f * BLOB_ROLL * (float)rng.NextDouble());
                    Matrix turn = Matrix.CreateFromYawPitchRoll((float)rng.NextDouble() * MathHelper.TwoPi, (float)rng.NextDouble() * MathHelper.TwoPi,
                        (float)rng.NextDouble() * MathHelper.TwoPi);

                    //Three axes, each corner opposite the next: a face takes one corner of each axis
                    corners[0] = turn.Right; corners[1] = turn.Left;
                    corners[2] = turn.Up; corners[3] = turn.Down;
                    corners[4] = turn.Backward; corners[5] = turn.Forward;
                    //Scaled about the dome's middle, so each corner keeps its bearing and one measure of the shell answers for it
                    float over = 1f;
                    foreach (Vector3 corner in corners)
                    {
                        Vector3 from = at + corner * size - middle;
                        float length = from.Length();
                        if (length > 1e-4f) over = MathF.Max(over, length / (INSIDE * FoliageMesh.SurfaceAlong(shell, middle, from / length)));
                    }
                    at = middle + (at - middle) / over;
                    size /= over;

                    int first = vertices.Count;
                    foreach (Vector3 corner in corners) vertices.Add(new VertexPositionNormalTexture(at + corner * size, corner, Vector2.Zero));
                    for (int face = 0; face < 8; face++)
                    {
                        int x = face & 1, up = 2 + (face >> 1 & 1), z = 4 + (face >> 2 & 1);
                        //An odd number of the corners on their axes' far ends mirrors the face, so its order turns about
                        bool mirrored = ((face & 1) + (face >> 1 & 1) + (face >> 2 & 1)) % 2 == 1;
                        indices.Add((short)(first + x));
                        indices.Add((short)(first + (mirrored ? up : z)));
                        indices.Add((short)(first + (mirrored ? z : up)));
                    }
                }

            BoundingSphere bounds = vertices.Count == 0 ? default : Bounds(vertices);
            return (vertices, indices, bounds);
        }

        private static BoundingSphere Bounds(List<VertexPositionNormalTexture> vertices)
        {
            Vector3 low = vertices[0].Position, high = low;
            foreach (VertexPositionNormalTexture v in vertices)
            {
                low = Vector3.Min(low, v.Position);
                high = Vector3.Max(high, v.Position);
            }
            Vector3 middle = (low + high) * 0.5f;
            float radius = 0f;
            foreach (VertexPositionNormalTexture v in vertices) radius = MathF.Max(radius, Vector3.Distance(v.Position, middle));
            return new BoundingSphere(middle, radius);
        }
    }
}
