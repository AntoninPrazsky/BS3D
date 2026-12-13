using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What stands on the volcano's lava field</b> (#679's second step). The #671 audit found the field between the
    /// island and the cone an even black plain; the references of an active field (<c>C:\Users\panrd\AI\sd\out\679-klein</c>
    /// and <c>679-zimage</c>: a fumarole field, a vent, an aa block field, spatter cones) all stand the same three things on
    /// it, and this plants them as <see cref="ScatterBucket"/>s for a <see cref="PlantPass"/>, casting into the sun's map:
    /// <list type="bullet">
    /// <item><b>Blocks</b> — jagged dark basalt of every size, most of it small, a few as big as a car, the aa flow's rubble.</item>
    /// <item><b>Bombs</b> — rounder, smaller lumps thrown out of the crater and lying where they fell.</item>
    /// <item><b>Spatter cones</b> — the strongest fumaroles stand on a small lathed cone with a crater in its top, and the
    /// steam rises out of that; a vent in bare ground is a crack, a vent that has spat for a while builds a chimney.</item>
    /// </list>
    /// None stands on the island, in a river's line or on a vent's own mouth. Deterministic off one seed.
    /// </summary>
    public sealed class VolcanoPlanting : IDisposable
    {
        private readonly List<IDisposable> _owned = new();

        /// <summary>The blocks, the bombs and the cones, in draw order.</summary>
        public ScatterBucket[] Buckets { get; }

        /// <summary>
        /// What of the field a ball meets (#1345, <see cref="SceneSolids"/>), recorded as it is planted: every block that stands
        /// <see cref="SceneSolids.MIN_RISE"/> out of the ground as a cylinder tilted with it (<see cref="BlockSolid"/>, the
        /// Moon's rule) and every bomb by the boulders' (<see cref="SavannaScatter.TryRockSolid"/>). High and Ultra's fractured
        /// rocks stand on the same instances, so the outline is the same on every tier.
        /// </summary>
        public IReadOnlyCollection<SolidCylinder> SolidCylinders { get; }

        /// <summary>The spatter cones' surfaces as <see cref="SceneSolids.Triangles"/>: each cone's flank and its crater, the
        /// lathe's profile without its wobble (<see cref="AddConeSurface"/>).</summary>
        public IReadOnlyCollection<Vector3> SolidTriangles { get; }

        //How far under its origin a block's collider is carried, in its own units
        private const float BLOCK_FOOT = 0.5f;

        //The spatter cone's profile (radius, height) at a unit's base and height, from its foot to the middle of its crater's
        //floor: the lathe below draws it, with a wobble of a tenth on top
        private static readonly (float Radius, float Y)[] CONE_PROFILE = { (1f, 0.02f), (0.62f, 0.45f), (0.30f, 1f), (0.22f, 0.86f), (0f, 0.72f) };

        //Where the profile turns from the flank (air outside and above) to the crater (air inside and above)
        private const int CONE_RIM = 2;

        //Fresh basalt, nearly black, and the grey-brown it weathers and dusts to; the cones are the same rock, scoriated.
        //Dark: at 0.03-0.055 under the night dome's ambient the first cut read paler than the crust it lay on
        private static readonly Vector3 BASALT = new(0.028f, 0.026f, 0.025f);
        private static readonly Vector3 BASALT_DUSTED = new(0.060f, 0.052f, 0.045f);

        //How many of each, how far from the arena, and how big (a rock mesh is a unit across)
        private const int BLOCKS = 1400, BOMBS = 600;
        private const float NEAREST = ArenaIsland.RADIUS + 8f, FARTHEST = 300f;

        /// <param name="height">The volcano's ground (<see cref="TerrainMirror.Volcano(float, float, VolcanoSceneConfig)"/>).</param>
        /// <param name="keepOut">True where nothing may stand: a river's line, the cone's crater.</param>
        /// <param name="cones">The spatter cones: where each stands (on the ground), its base radius and its height.</param>
        public VolcanoPlanting(GraphicsDevice device, Func<float, float, float> height, Func<float, float, bool> keepOut,
            IReadOnlyList<(Vector3 Foot, float Radius, float Height)> cones, int seed)
        {
            var buckets = new List<ScatterBucket>();
            Random rng = new(seed);

            //--- The blocks: six jagged, flat-faced shapes (BlockMesh). ⚠ The first cut used the boulders' RockMesh, a
            //lathe, and every block came out a smooth dome - a field of mushroom caps, where aa rubble is all edges
            var blockMeshes = new UploadedMesh[6];
            var blockSolids = new BlockSolid[blockMeshes.Length];
            var blockInstances = new List<ModelInstance>[6];
            var solids = new List<SolidCylinder>();
            for (int m = 0; m < blockMeshes.Length; m++)
            {
                blockMeshes[m] = Own(BlockMesh(device, rng, out blockSolids[m]));
                blockInstances[m] = new List<ModelInstance>();
            }

            //--- The bombs: rounder and smoother, on more facets
            var bombMeshes = new RockMesh[2];
            var bombInstances = new List<ModelInstance>[2];
            for (int m = 0; m < bombMeshes.Length; m++)
            {
                bombMeshes[m] = Own(new RockMesh(device, 1f, 0.75f + 0.15f * m, 14, 11.3f + m * 1.9f));
                bombInstances[m] = new List<ModelInstance>();
            }

            //High and Ultra's rocks (#777, MoonPlanting's): every instance again by variant and density, the ground over its
            //pivot in Custom.z for the stone's dust
            var fineBlocks = new List<ModelInstance>[blockMeshes.Length, FracturedRockSet.DENSITIES];
            var fineBombs = new List<ModelInstance>[bombMeshes.Length, FracturedRockSet.DENSITIES];
            for (int m = 0; m < blockMeshes.Length; m++)
                for (int k = 0; k < FracturedRockSet.DENSITIES; k++) fineBlocks[m, k] = new List<ModelInstance>();
            for (int m = 0; m < bombMeshes.Length; m++)
                for (int k = 0; k < FracturedRockSet.DENSITIES; k++) fineBombs[m, k] = new List<ModelInstance>();

            bool Clear(float x, float z, float r)
            {
                if (keepOut(x, z)) return false;
                foreach ((Vector3 foot, float radius, float _) in cones)
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(foot.X, foot.Z)) < radius + r) return false;
                return true;
            }

            void Place(List<ModelInstance>[] into, int count, float sizeMin, float sizeMax, float sizePower, float sink)
            {
                for (int i = 0, tries = 0; i < count && tries < count * 20; tries++)
                {
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    float d = MathF.Sqrt(MathHelper.Lerp(NEAREST * NEAREST, FARTHEST * FARTHEST, (float)rng.NextDouble()));
                    float x = MathF.Cos(a) * d, z = MathF.Sin(a) * d;
                    //Most small, a few big: the roll raised to a power
                    float size = MathHelper.Lerp(sizeMin, sizeMax, MathF.Pow((float)rng.NextDouble(), sizePower));
                    float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                    float tilt = ((float)rng.NextDouble() - 0.5f) * 0.5f;
                    float dust = (float)rng.NextDouble();
                    float jitter = ((float)rng.NextDouble() - 0.5f) * 0.3f;
                    int variant = rng.Next(into.Length);
                    if (!Clear(x, z, size)) continue;

                    //Sunk to the lowest of the ground under its footprint, so no side hangs over a slope (#658)
                    float ground = MathF.Min(height(x, z), MathF.Min(MathF.Min(height(x + size, z), height(x - size, z)),
                        MathF.Min(height(x, z + size), height(x, z - size))));
                    Matrix world = Matrix.CreateScale(size) * Matrix.CreateRotationX(tilt) * Matrix.CreateRotationY(yaw)
                        * Matrix.CreateTranslation(x, ground - size * sink, z);
                    into[variant].Add(new ModelInstance(world, new Vector4(dust, jitter, 0f, 0f)));

                    bool block = into == blockInstances;
                    if (block)
                    {
                        BlockSolid shape = blockSolids[variant];
                        if ((shape.Top - sink) * size >= SceneSolids.MIN_RISE)
                            solids.Add(SolidCylinder.Standing(world, shape.Bottom - BLOCK_FOOT, shape.Top, shape.Radius));
                    }
                    else if (SavannaScatter.TryRockSolid(bombMeshes[variant], world, height, out SolidCylinder bomb)) solids.Add(bomb);

                    int density = FracturedRockSet.Density(size * (block ? FracturedRockSet.BLOCK_REACH : FracturedRockSet.BOULDER_REACH));
                    (block ? fineBlocks : fineBombs)[variant, density].Add(new ModelInstance(world, new Vector4(dust, jitter, size * sink, 0f)));
                    i++;
                }
            }

            Place(blockInstances, BLOCKS, 0.5f, 5f, 3f, 0.25f);
            Place(bombInstances, BOMBS, 0.35f, 1.3f, 2f, 0.3f);

            for (int m = 0; m < blockMeshes.Length; m++)
                if (blockInstances[m].Count > 0)
                    buckets.Add(Own(new ScatterBucket(device, blockMeshes[m], blockInstances[m], BASALT, BASALT_DUSTED,
                        dapple: 0.3f, bark: 0.35f, detailOnly: false, fineMeshes: false)));
            for (int m = 0; m < bombMeshes.Length; m++)
                if (bombInstances[m].Count > 0)
                    buckets.Add(Own(new ScatterBucket(device, bombMeshes[m], bombInstances[m], BASALT, BASALT_DUSTED,
                        dapple: 0.2f, bark: 0.15f, detailOnly: false, fineMeshes: false)));

            //The blocks and the bombs of High and Ultra, dusted with the field's own weathered grey at the foot
            buckets.AddRange(Own(new FracturedRockSet(device, fineBlocks, fineBombs, boulderHeight: m => 0.75f + 0.15f * m,
                seed: seed * 31 + 777, BASALT, BASALT_DUSTED, BASALT_DUSTED)).Buckets);

            //--- The spatter cones: one lathe, scaled per cone to its radius and height
            if (cones.Count > 0)
            {
                var profile = new List<LathePoint>
                {
                    new(0f, 0.72f),                            //the crater's floor, down inside the top
                    new(0.22f, 0.86f, wobble: 0.6f),
                    new(0.30f, 1f, crease: true, wobble: 1f),  //the rim
                    new(0.62f, 0.45f, wobble: 1f),             //the steep flank of stacked spatter
                    new(1f, 0.02f, crease: true, wobble: 1f),  //its foot, spread onto the field
                    new(0.9f, -0.35f),
                    new(0f, -0.35f),
                };
                IProceduralMesh coneMesh = Own(new LatheMesh(device, profile, 16, irregularityAmplitude: 0.12f, irregularityPhase: 2.7f));
                var coneInstances = new List<ModelInstance>();
                foreach ((Vector3 foot, float radius, float coneHeight) in cones)
                    coneInstances.Add(new ModelInstance(
                        Matrix.CreateScale(radius, coneHeight, radius) * Matrix.CreateRotationY((float)rng.NextDouble() * MathHelper.TwoPi)
                            * Matrix.CreateTranslation(foot),
                        new Vector4(0.2f, 0f, 0f, 0f)));
                buckets.Add(Own(new ScatterBucket(device, coneMesh, coneInstances, BASALT * 1.2f, BASALT_DUSTED,
                    dapple: 0.35f, bark: 0.5f, detailOnly: false)));
            }

            var surface = new SolidSurface();
            foreach ((Vector3 Foot, float Radius, float Height) cone in cones) AddConeSurface(cone, surface);

            Buckets = buckets.ToArray();
            SolidCylinders = solids;
            SolidTriangles = surface.Points;
        }

        /// <summary>
        /// A spatter cone's surface as a ball meets it (#1345): its flank solid from outside and above, its crater from inside
        /// and above, so a ball that falls into the crater lies on its floor. Sixteen facets round, as the lathe has.
        /// </summary>
        internal static void AddConeSurface((Vector3 Foot, float Radius, float Height) cone, SolidSurface into)
        {
            const int SEGMENTS = 16;
            Vector3 At(float radius, float y, float angle) =>
                cone.Foot + new Vector3(radius * cone.Radius * MathF.Cos(angle), y * cone.Height, radius * cone.Radius * MathF.Sin(angle));

            for (int ring = 0; ring + 1 < CONE_PROFILE.Length; ring++)
            {
                (float r0, float y0) = CONE_PROFILE[ring];
                (float r1, float y1) = CONE_PROFILE[ring + 1];
                float outward = ring < CONE_RIM ? 1f : -1f;
                for (int i = 0; i < SEGMENTS; i++)
                {
                    float a0 = MathHelper.TwoPi * i / SEGMENTS, a1 = MathHelper.TwoPi * (i + 1) / SEGMENTS, mid = (a0 + a1) * 0.5f;
                    //The air: off the band's middle, out of the flank or into the crater, and up
                    float rMid = (r0 + r1) * 0.5f, yMid = (y0 + y1) * 0.5f;
                    Vector3 air = At(MathF.Max(rMid + outward * 0.2f, 0f), yMid + 0.3f, mid);
                    if (r1 > 0f) into.Facing(At(r0, y0, a0), At(r1, y1, a0), At(r1, y1, a1), air);
                    into.Facing(At(r0, y0, a0), At(r1, y1, a1), At(r0, y0, a1), air);
                }
            }
        }

        /// <summary>
        /// One broken block of basalt: an icosahedron with every vertex pushed in or out at random and the whole squashed
        /// a little, shaded flat so every face is its own facet - the angular rubble of an aa flow. Each face wound
        /// clockwise seen from outside (CLAUDE.md, "Triangle winding"), which is checked per face against its centroid.
        /// Internal for <see cref="MoonPlanting"/>, whose blocks are the same broken rock in the regolith's grey. Low and Medium's:
        /// High and Ultra draw <see cref="FracturedRockMesh"/> off the same instances (#777), since twenty flat facets of one size
        /// read as a cut crystal under a low sun.
        /// </summary>
        internal static UploadedMesh BlockMesh(GraphicsDevice device, Random rng) => BlockMesh(device, rng, out _);

        /// <summary>
        /// What of a broken block a ball meets (#1345), in the mesh's own units: a cylinder about its axis as wide as its
        /// corners stand off it on average, from its lowest corner to the middle of its top edge (an icosahedron stands on
        /// an edge, two corners highest). The flat top is under the peak, so a ball dropped on a block rests on it and not
        /// in the air over its slopes.
        /// </summary>
        internal readonly record struct BlockSolid(float Radius, float Bottom, float Top);

        /// <inheritdoc cref="BlockMesh(GraphicsDevice, Random)"/>
        /// <param name="device">The device the buffers are created on.</param>
        /// <param name="rng">The roll its shape is taken from.</param>
        /// <param name="solid">What of it a ball meets.</param>
        internal static UploadedMesh BlockMesh(GraphicsDevice device, Random rng, out BlockSolid solid)
        {
            float t = (1f + MathF.Sqrt(5f)) * 0.5f;
            Vector3[] corners =
            {
                new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
                new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
                new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            float squash = 0.55f + 0.3f * (float)rng.NextDouble();
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 c = Vector3.Normalize(corners[i]) * (0.62f + 0.55f * (float)rng.NextDouble()) * 0.5f;
                corners[i] = new Vector3(c.X, c.Y * squash + 0.18f, c.Z);
            }

            float reach = 0f, highest = float.MinValue, next = float.MinValue, lowest = float.MaxValue;
            foreach (Vector3 corner in corners)
            {
                reach += MathF.Sqrt(corner.X * corner.X + corner.Z * corner.Z);
                lowest = MathF.Min(lowest, corner.Y);
                if (corner.Y > highest) { next = highest; highest = corner.Y; }
                else if (corner.Y > next) next = corner.Y;
            }
            solid = new BlockSolid(reach / corners.Length, lowest, (highest + next) * 0.5f);

            var v = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            for (int f = 0; f < faces.Length; f += 3)
            {
                Vector3 a = corners[faces[f]], b = corners[faces[f + 1]], c = corners[faces[f + 2]];
                Vector3 outward = Vector3.Normalize(Vector3.Cross(b - a, c - a));
                if (Vector3.Dot(outward, (a + b + c) / 3f - new Vector3(0f, 0.18f, 0f)) < 0f) outward = -outward;
                else (b, c) = (c, b);   //(b - a) x (c - a) points inward: this renderer's front face
                short n = (short)v.Count;
                v.Add(new VertexPositionNormalTexture(a, outward, Vector2.Zero));
                v.Add(new VertexPositionNormalTexture(b, outward, Vector2.UnitX));
                v.Add(new VertexPositionNormalTexture(c, outward, Vector2.UnitY));
                idx.Add(n); idx.Add((short)(n + 1)); idx.Add((short)(n + 2));
            }
            return new UploadedMesh(device, v, idx, new BoundingSphere(new Vector3(0f, 0.18f, 0f), 0.7f));
        }

        private T Own<T>(T item) where T : IDisposable
        {
            _owned.Add(item);
            return item;
        }

        public void Dispose()
        {
            foreach (IDisposable d in _owned) d.Dispose();
            _owned.Clear();
        }
    }
}
