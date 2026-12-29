using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What grows on the outback's plain</b> (#749). The owner: "the scene lacks detail, there is no vegetation at all";
    /// the plain had its spinifex painted in the pixel shader and nothing standing on it. The references
    /// (<c>C:\Users\panrd\AI\sd\out\749-zimage</c>, <c>749-klein</c>) all stand the same few things on red earth, and this
    /// plants them as <see cref="ScatterBucket"/>s for the outback's <see cref="PlantPass"/>, casting into the sun's map:
    /// <list type="bullet">
    /// <item><b>Spinifex hummocks</b>, the bulk: domes of stiff grey-green needles radiating from one root
    /// (<see cref="SpinifexMesh"/>), the painted spinifex's own plant standing up out of it.</item>
    /// <item><b>Saltbush</b>, silvery and low: the savanna's scrub dome at Low and Medium, at High and Ultra the meadow's
    /// shrub with round leaves (as the tropical beach's sea grape, #753).</item>
    /// <item><b>Dead timber</b>, bleached grey-white, lying about (<see cref="DeadwoodMesh"/>).</item>
    /// <item><b>Mulga and dead trees</b>, few and upright, most of them at a formation's foot, where the water runs off the
    /// rock (<see cref="AcaciaMesh"/>'s young and dead kinds in the outback's own colours): not the savanna's umbrella.</item>
    /// <item><b>The blocks that have come off the rock</b> (#1227), on the formations' skirts of scree and round their feet: the one
    /// thing here that stands on a footprint.</item>
    /// </list>
    /// Nothing that grows stands on a formation's footprint or on the island's bank. Deterministic off one seed; the formations are
    /// <see cref="TerrainMirror.OutbackFootprints"/>, the very ellipses the formations' meshes are laid over.
    /// </summary>
    public sealed class OutbackPlanting : IDisposable
    {
        private readonly List<IDisposable> _owned = new();

        /// <summary>Everything, in draw order.</summary>
        public ScatterBucket[] Buckets { get; }

        /// <summary>Which of the outback's layers each of <see cref="Buckets"/> is (<see cref="OutbackLayer.Spinifex"/>,
        /// <see cref="OutbackLayer.Saltbush"/>, <see cref="OutbackLayer.Timber"/>, <see cref="OutbackLayer.Trees"/>,
        /// <see cref="OutbackLayer.Gibber"/>), for the measurement dial (<see cref="SceneRenderer.OutbackLayers"/>, #1102).
        /// Filled with the buckets by the one call that adds both, so the two cannot fall out of step.</summary>
        public OutbackLayer[] Kinds { get; }

        /// <summary>
        /// What of the planting a ball meets (#1345, <see cref="SceneSolids"/>), recorded as it is planted: every tree's
        /// trunk to its fork (<see cref="AcaciaMesh.Volume"/>'s first slab), and every block off the rock that stands
        /// <see cref="SceneSolids.MIN_RISE"/> or more out of the ground, as a cylinder laid with it. Not solid: the spinifex
        /// and the saltbush (a ball runs into grass and leaves), the dead timber (under a ball's size and lying), the gibber
        /// (a fist across), the trees' boughs and crowns. The formations and the boulders on their feet are the land's own
        /// (<see cref="TerrainMirror.Outback"/>).
        /// </summary>
        public IReadOnlyCollection<SolidCylinder> SolidCylinders { get; }

        //How far under its origin a trunk's and a block's collider is carried, in its own units
        private const float TRUNK_FOOT = 0.5f, BLOCK_FOOT = 0.5f;

        //How far from the arena things grow, and how many of each
        private const float NEAREST = ArenaIsland.RADIUS + 8f, FARTHEST = 320f;
        private const int SALTBUSH_COUNT = 300, DEADWOOD_COUNT = 110, TREES = 40;

        //The hummocks are dense where the lens can tell one from the next and sparse past it, where the painted spinifex
        //carries the plain: so many out to SPINIFEX_NEAR_TO, so many more on to FARTHEST
        private const int SPINIFEX_NEAR = 1700, SPINIFEX_FAR = 700;
        private const float SPINIFEX_NEAR_TO = 140f;

        //The share of the trees planted at a formation's foot, and how far out from its outline (a share of its short axis)
        private const float TREES_AT_ROCK = 0.65f;

        //The gibber (#776): so many out to GIBBER_NEAR_TO and so many more on to GIBBER_FARTHEST, past which a stone is
        //under a pixel; and its colours, iron-stained and dusted with the plain's own red
        private const int GIBBER_NEAR = 3200, GIBBER_FAR = 1400;
        private const float GIBBER_NEAR_TO = 90f, GIBBER_FARTHEST = 180f;

        //The fallen blocks (#1227) of a formation, on a skirt of scree and round a foot without one. Every formation the
        //planting is told of has them (OutbackBackdrop.PLANTING_REACH)
        private const int BLOCKS_ON_SKIRT = 260, BLOCKS_AT_FOOT = 90;
        private static readonly Vector3 GIBBER = new(0.15f, 0.058f, 0.034f), GIBBER_DUSTED = new(0.32f, 0.12f, 0.055f);

        //The colours, linear: the hummocks' grey-green and their straw-dry tips, the saltbush's silver, the bleached
        //timber, the mulga's dark grey-green phyllodes and its near-black bark, and a dead tree's grey
        private static readonly Vector3 SPINIFEX_GREEN = new(0.18f, 0.19f, 0.10f), SPINIFEX_DRY = new(0.34f, 0.28f, 0.13f);
        private static readonly Vector3 SALTBUSH = new(0.13f, 0.16f, 0.13f), SALTBUSH_DRY = new(0.20f, 0.20f, 0.15f);
        //Weathered grey, not bone: at the first cut's 0.42 a log with its stubs read as a white toy aeroplane on the red earth
        private static readonly Vector3 TIMBER = new(0.22f, 0.20f, 0.18f), TIMBER_DRY = new(0.30f, 0.28f, 0.25f);
        //The fallen blocks: the rock's own red, and the paler inside of it where one broke
        private static readonly Vector3 BLOCK = new(0.135f, 0.030f, 0.012f), BLOCK_PALE = new(0.20f, 0.050f, 0.019f);
        private static readonly Vector3 MULGA = new(0.055f, 0.075f, 0.045f), MULGA_DRY = new(0.10f, 0.10f, 0.06f);
        private static readonly Vector3 MULGA_BARK = new(0.07f, 0.045f, 0.032f), DEAD_TREE = new(0.30f, 0.28f, 0.25f);

        /// <param name="height">The outback's ground (<see cref="TerrainMirror.Outback"/>).</param>
        /// <param name="footprints">The formations (<see cref="TerrainMirror.OutbackFootprints"/>): nothing stands on one, and
        /// the trees gather round their feet.</param>
        public OutbackPlanting(GraphicsDevice device, Func<float, float, float> height, IReadOnlyList<TerrainMirror.Footprint> footprints,
            int seed)
        {
            var buckets = new List<ScatterBucket>();
            var kinds = new List<OutbackLayer>();
            var solids = new List<SolidCylinder>();
            Random rng = new(seed);

            void Add(ScatterBucket bucket, OutbackLayer kind)
            {
                buckets.Add(Own(bucket));
                kinds.Add(kind);
            }

            bool OnRock(float x, float z, float margin)
            {
                var p = new Vector2(x, z);
                foreach (TerrainMirror.Footprint f in footprints)
                {
                    Vector2 d = p - f.Centre;
                    float u = Vector2.Dot(d, f.Axis) / (f.SemiLong + margin);
                    float v = (d.X * -f.Axis.Y + d.Y * f.Axis.X) / (f.SemiShort + margin);
                    if (u * u + v * v < 1f) return true;
                }
                return false;
            }

            //Seated on the lowest ground under its footprint, so no side hangs over the swell
            float Ground(float x, float z, float r) => MathF.Min(height(x, z), MathF.Min(MathF.Min(height(x + r, z), height(x - r, z)),
                MathF.Min(height(x, z + r), height(x, z - r))));

            (float X, float Z) Anywhere(float from = NEAREST, float to = FARTHEST)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                float d = MathF.Sqrt(MathHelper.Lerp(from * from, to * to, (float)rng.NextDouble()));
                return (MathF.Cos(a) * d, MathF.Sin(a) * d);
            }

            ModelInstance Planted(float x, float z, float size, float reach, float sink, float tilt, bool laid)
            {
                float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                float lean = ((float)rng.NextDouble() - 0.5f) * tilt;
                Vector4 tint = new((float)rng.NextDouble(), ((float)rng.NextDouble() - 0.5f) * 0.2f, 0f, 0f);
                if (laid) return new ModelInstance(Matrix.CreateScale(size) * Matrix.CreateRotationY(yaw) * LaidOnTheGround(height, x, z, reach * size, sink * size), tint);
                return new ModelInstance(Matrix.CreateScale(size) * Matrix.CreateRotationX(lean) * Matrix.CreateRotationY(yaw)
                    * Matrix.CreateTranslation(x, Ground(x, z, reach * size) - sink * size, z), tint);
            }

            void Scatter(List<ModelInstance>[] into, int count, float sizeMin, float sizeMax, float reach, float margin, float sink, float tilt,
                float from = NEAREST, float to = FARTHEST, bool laid = false)
            {
                for (int i = 0, tries = 0; i < count && tries < count * 10; tries++)
                {
                    (float x, float z) = Anywhere(from, to);
                    float size = MathHelper.Lerp(sizeMin, sizeMax, (float)rng.NextDouble());
                    int variant = rng.Next(into.Length);
                    if (OnRock(x, z, margin + reach * size)) continue;
                    into[variant].Add(Planted(x, z, size, reach, sink, tilt, laid));
                    i++;
                }
            }

            //--- The spinifex hummocks: the bulk, a metre or two across. ⚠ The pass draws every instance every frame, into the
            //scene and into the sun's map: at one mesh of 180 needles for all of them the first cut cost the plain 2.5 ms. So
            //the near band's hummocks have NEEDLES at High and Ultra, the far band's (a few pixels across) and Low and Medium's
            //FAR_NEEDLES, and every one casts as a CASTER_NEEDLES stand-in of the same dome, which the map's texels cannot tell
            //from the whole
            var spinifex = new IProceduralMesh[3];
            var spinifexFar = new IProceduralMesh[3];
            var spinifexCaster = new IProceduralMesh[3];
            var spinifexAt = Lists(spinifex.Length);
            var spinifexFarAt = Lists(spinifex.Length);
            for (int m = 0; m < spinifex.Length; m++)
            {
                float hummock = 0.55f + 0.1f * m;
                spinifex[m] = Own(SpinifexMesh(device, hummock, 7490 + m, NEEDLES));
                spinifexFar[m] = Own(SpinifexMesh(device, hummock, 7490 + m, FAR_NEEDLES));
                spinifexCaster[m] = Own(SpinifexMesh(device, hummock, 7490 + m, CASTER_NEEDLES));
            }
            Scatter(spinifexAt, SPINIFEX_NEAR, 0.7f, 1.6f, 1f, 1f, HUMMOCK_SINK, 0f, NEAREST, SPINIFEX_NEAR_TO, laid: true);
            Scatter(spinifexFarAt, SPINIFEX_FAR, 0.9f, 1.8f, 1f, 1f, HUMMOCK_SINK, 0f, SPINIFEX_NEAR_TO, FARTHEST, laid: true);
            for (int m = 0; m < spinifex.Length; m++)
            {
                //The near band at full needles where FineMeshes is on, and as the far band's hummock below it
                if (spinifexAt[m].Count > 0)
                {
                    Add(new ScatterBucket(device, spinifex[m], spinifexAt[m], SPINIFEX_GREEN, SPINIFEX_DRY, dapple: 0.25f,
                        bark: 0f, detailOnly: false, fineMeshes: true, casterMesh: spinifexCaster[m]), OutbackLayer.Spinifex);
                    Add(new ScatterBucket(device, spinifexFar[m], spinifexAt[m], SPINIFEX_GREEN, SPINIFEX_DRY, dapple: 0.25f,
                        bark: 0f, detailOnly: false, fineMeshes: false, casterMesh: spinifexCaster[m]), OutbackLayer.Spinifex);
                }
                if (spinifexFarAt[m].Count > 0)
                    Add(new ScatterBucket(device, spinifexFar[m], spinifexFarAt[m], SPINIFEX_GREEN, SPINIFEX_DRY, dapple: 0.25f,
                        bark: 0f, detailOnly: false, casterMesh: spinifexCaster[m]), OutbackLayer.Spinifex);
            }

            //--- The saltbush: the dome at Low and Medium, stems and round leaves at High and Ultra, off
            //the same instances (the sea grape's build, #753)
            const int SALT_VARIANTS = 2;
            var domes = new FoliageMesh[SALT_VARIANTS];
            var fine = new MeadowShrubMesh[SALT_VARIANTS];
            var saltAt = Lists(SALT_VARIANTS);
            for (int m = 0; m < SALT_VARIANTS; m++)
            {
                float r = 0.75f + 0.15f * m, hh = r * 0.62f;
                domes[m] = Own(new FoliageMesh(device, r, hh, hh * 0.7f, 7495 + m, FoliageStyle.Scrub));
                (float reach, float top) = MeadowScatter.FineShrubSize(r, hh, hh * 0.7f, 7495 + m);
                fine[m] = Own(new MeadowShrubMesh(device, reach, top, 7600 + m, SALT_CARD, MeadowShrubMesh.SHRUB_COVER));
            }
            Scatter(saltAt, SALTBUSH_COUNT, 0.8f, 1.5f, 0.9f, 2f, 0.1f, 0f);
            for (int m = 0; m < SALT_VARIANTS; m++)
            {
                if (saltAt[m].Count == 0) continue;
                Add(new ScatterBucket(device, domes[m], saltAt[m], SALTBUSH, SALTBUSH_DRY, dapple: 0.5f, bark: 0f,
                    detailOnly: false, fineMeshes: false), OutbackLayer.Saltbush);
                Add(new ScatterBucket(device, fine[m].Wood, saltAt[m], MULGA_BARK * 2f, MULGA_BARK * 2.3f, dapple: 0f,
                    bark: 0.35f, detailOnly: false, castsShadow: false, fineMeshes: true), OutbackLayer.Saltbush);
                Add(new ScatterBucket(device, fine[m].Leaves, saltAt[m], SALTBUSH, SALTBUSH_DRY, dapple: 0f, bark: 0f,
                    detailOnly: false, leaves: 3f, fineMeshes: true), OutbackLayer.Saltbush);
            }

            //--- The dead timber: logs and limbs lying where they fell, bleached. They wear the rocks' surface (#777) over their
            //bark: lying on the ground with their whole side to the lens (#1225) the smooth logs read as plastic pipe, and its pits,
            //cracks and red dust read as wood the sun has split
            var timber = new DeadwoodMesh[3];
            var timberAt = Lists(timber.Length);
            for (int m = 0; m < timber.Length; m++) timber[m] = Own(new DeadwoodMesh(device, 2.4f + 1.2f * m, 0.14f + 0.04f * m, 7500 + m));
            Scatter(timberAt, DEADWOOD_COUNT, 0.7f, 1.4f, 1.8f, 1f, TIMBER_SINK, 0f, laid: true);
            for (int m = 0; m < timber.Length; m++)
                if (timberAt[m].Count > 0)
                    Add(new ScatterBucket(device, timber[m], timberAt[m], TIMBER, TIMBER_DRY, dapple: 0f, bark: 0.5f,
                        detailOnly: false, earthed: true, stone: 0.7f, footDust: GIBBER_DUSTED), OutbackLayer.Timber);

            //--- The trees: mulga (upright, dark, feathery) and dead ones, most of them at a formation's foot
            var trees = new List<AcaciaMesh>();
            for (int m = 0; m < 3; m++)
                trees.Add(Own(new AcaciaMesh(device, AcaciaKind.Young, 0.16f, 5.5f + 1.2f * m, 2.6f + 0.4f * m, 7510 + m)));
            for (int m = 0; m < 2; m++)
                trees.Add(Own(new AcaciaMesh(device, AcaciaKind.Dead, 0.2f, 6f + 1.5f * m, 3f, 7520 + m)));
            var treeAt = Lists(trees.Count);
            var near = new List<TerrainMirror.Footprint>();
            foreach (TerrainMirror.Footprint f in footprints)
                if (f.Centre.Length() < FARTHEST) near.Add(f);
            for (int i = 0, tries = 0; i < TREES && tries < TREES * 20; tries++)
            {
                float x, z;
                if (near.Count > 0 && rng.NextDouble() < TREES_AT_ROCK)
                {
                    TerrainMirror.Footprint f = near[rng.Next(near.Count)];
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                    float outward = 1.08f + 0.3f * (float)rng.NextDouble();
                    Vector2 side = new(-f.Axis.Y, f.Axis.X);
                    Vector2 p = f.Centre + f.Axis * (MathF.Cos(a) * f.SemiLong * outward) + side * (MathF.Sin(a) * f.SemiShort * outward);
                    (x, z) = (p.X, p.Y);
                }
                else (x, z) = Anywhere();
                float r = new Vector2(x, z).Length();
                int variant = rng.Next(trees.Count);
                float size = 0.85f + 0.35f * (float)rng.NextDouble();
                if (r < NEAREST + 6f || r > FARTHEST || OnRock(x, z, 3f)) continue;
                treeAt[variant].Add(Planted(x, z, size, 0.3f, 0.05f, 0.08f, laid: false));
                i++;
            }
            for (int m = 0; m < trees.Count; m++)
            {
                if (treeAt[m].Count == 0) continue;
                AcaciaMesh tree = trees[m];
                Slab trunk = tree.Volume[0];
                foreach (ModelInstance planted in treeAt[m])
                    solids.Add(SolidCylinder.Standing(planted.World, -TRUNK_FOOT, trunk.Top, trunk.Radius));
                bool dead = tree.Kind == AcaciaKind.Dead;
                if (tree.Canopy != null)
                {
                    //The plate for the Low tier, the leaf sprays for every other (the savanna's acacias, #610)
                    Add(new ScatterBucket(device, tree.Canopy, treeAt[m], MULGA, MULGA_DRY, dapple: 0.6f, bark: 0f,
                        detailOnly: false, lowOnly: true), OutbackLayer.Trees);
                    Add(new ScatterBucket(device, tree.Leaves, treeAt[m], MULGA, MULGA_DRY, dapple: 0.35f, bark: 0f,
                        detailOnly: true, leaves: 1f), OutbackLayer.Trees);
                }
                Vector3 bark = dead ? DEAD_TREE : MULGA_BARK;
                Add(new ScatterBucket(device, tree.Wood, treeAt[m], bark, bark * 1.15f, dapple: 0f, bark: 0.6f,
                    detailOnly: false, earthed: true, fineMeshes: false), OutbackLayer.Trees);
                Add(new ScatterBucket(device, tree.FineWood, treeAt[m], bark, bark * 1.15f, dapple: 0f, bark: 0.6f,
                    detailOnly: false, earthed: true, fineMeshes: true), OutbackLayer.Trees);
            }

            //--- The gibber (#776), last so that it moves nothing above it: the small dark iron-stained stones of the plain, from Medium
            //(detailOnly, #1439: things are drawn from Medium at the latest, where the crust Outback.fx cracks under them, a fineness of
            //the ground, waits for High). Geometry, because painted in the ground a stone with no silhouette read as a hole in the
            //earth at any low angle: the volcano's broken block (twenty faces), a hand or a fist across, lit and shadowed by
            //the pass like everything else here
            var gibber = new IProceduralMesh[4];
            var gibberSolids = new VolcanoPlanting.BlockSolid[gibber.Length];
            var gibberAt = Lists(gibber.Length);
            for (int m = 0; m < gibber.Length; m++) gibber[m] = Own(VolcanoPlanting.BlockMesh(device, rng, out gibberSolids[m]));
            Scatter(gibberAt, GIBBER_NEAR, 0.12f, 0.38f, 0.5f, 0.5f, 0.05f, 0.6f, NEAREST, GIBBER_NEAR_TO);
            Scatter(gibberAt, GIBBER_FAR, 0.2f, 0.45f, 0.5f, 0.5f, 0.05f, 0.6f, GIBBER_NEAR_TO, GIBBER_FARTHEST);
            for (int m = 0; m < gibber.Length; m++)
                if (gibberAt[m].Count > 0)
                    Add(new ScatterBucket(device, gibber[m], gibberAt[m], GIBBER, GIBBER_DUSTED, dapple: 0.2f, bark: 0.3f,
                        detailOnly: true), OutbackLayer.Gibber);

            //--- The blocks that have come off the rock (#1227), at every tier: on a skirt of scree and round a foot, where the rock's own
            //program paints the small ones. The same broken block, from a chair's size to a hut's, small ones by far the most
            var blocksAt = Lists(gibber.Length);
            foreach (TerrainMirror.Footprint f in footprints)
            {
                if (f.Outcrop) continue;

                bool skirted = f.Kind is TerrainMirror.RockKind.Mesa or TerrainMirror.RockKind.Pillar;
                Vector2 side = new(-f.Axis.Y, f.Axis.X);
                for (int i = 0, tries = 0, count = skirted ? BLOCKS_ON_SKIRT : BLOCKS_AT_FOOT; i < count && tries < count * 12; tries++)
                {
                    float a = (float)rng.NextDouble() * MathHelper.TwoPi, u = MathHelper.Lerp(skirted ? 0.3f : 0.6f, 1.06f, MathF.Sqrt((float)rng.NextDouble()));
                    Vector2 p = f.Centre + f.Axis * (MathF.Cos(a) * f.SemiLong * u) + side * (MathF.Sin(a) * f.SemiShort * u);
                    float roll = (float)rng.NextDouble(), size = MathHelper.Lerp(0.5f, 3.4f, roll * roll * roll);

                    //Not on a cliff: where the ground climbs away faster than a block would lie still
                    float low = Ground(p.X, p.Y, size), here = height(p.X, p.Y);
                    if (here - low > size * 1.1f || p.Length() < NEAREST + 6f) continue;
                    int variant = rng.Next(gibber.Length);
                    ModelInstance block = Planted(p.X, p.Y, size, 0.5f, BLOCK_SINK, 0f, laid: true);
                    blocksAt[variant].Add(block);
                    VolcanoPlanting.BlockSolid shape = gibberSolids[variant];
                    if ((shape.Top - BLOCK_SINK) * size >= SceneSolids.MIN_RISE)
                        solids.Add(SolidCylinder.Standing(block.World, shape.Bottom - BLOCK_FOOT, shape.Top, shape.Radius));
                    i++;
                }
            }
            for (int m = 0; m < gibber.Length; m++)
                if (blocksAt[m].Count > 0)
                    Add(new ScatterBucket(device, gibber[m], blocksAt[m], BLOCK, BLOCK_PALE, dapple: 0.2f, bark: 0.3f,
                        detailOnly: false, stone: 0.7f, footDust: GIBBER_DUSTED), OutbackLayer.Stones);

            Buckets = buckets.ToArray();
            Kinds = kinds.ToArray();
            SolidCylinders = solids;
        }

        //A saltbush's leaf card against its clump (the meadow's shrub is 0.55): small round leaves, a little bigger than a
        //hawthorn's, on a bush a metre across
        private const float SALT_CARD = 1.1f;

        //The hummock's needles: how many, how wide at the root (a share of the radius), how far out of the root they start
        private const int NEEDLES = 130, FAR_NEEDLES = 50, CASTER_NEEDLES = 24;
        private const float NEEDLE_WIDTH = 0.022f, NEEDLE_ROOT = 0.12f;

        //How high over the hummock's foot a needle starts and how high the lowest one ends, and how deep the foot stands in the
        //ground, all in shares of the radius: the needles start out of the soil and not one of them ends in it (#1225)
        private const float NEEDLE_ROOT_Y = 0.02f, NEEDLE_TIP_Y = 0.03f, HUMMOCK_SINK = 0.015f;

        //A log's mesh lies an eighth of its own thickness in the ground by itself (DeadwoodMesh), and this much of the size deeper
        private const float TIMBER_SINK = 0.045f;

        //How deep a block off the rock is laid into the ground, as a share of its size
        private const float BLOCK_SINK = 0.06f;

        /// <summary>
        /// The stand of a hummock and of a log (#1225): on the ground under its middle and laid on that ground's slope, which is
        /// taken across its own width. Both lie along the ground, a hummock's lowest needles a few hundredths of its radius over
        /// it, so neither has the slack for the seat everything else here has (the lowest ground under the footprint, a share of
        /// the size deeper, leaning a few degrees any way). On that one every needle began under the ground and a sixth of them
        /// had a third of their length in it, and two logs in five had an end wholly buried.
        /// </summary>
        private static Matrix LaidOnTheGround(Func<float, float, float> height, float x, float z, float reach, float sink)
        {
            Vector3 up = Vector3.Normalize(new Vector3(height(x - reach, z) - height(x + reach, z), 2f * reach, height(x, z - reach) - height(x, z + reach)));
            Vector3 right = Vector3.Normalize(Vector3.Cross(up, Vector3.UnitZ)), back = Vector3.Cross(right, up);
            return new Matrix(new Vector4(right, 0f), new Vector4(up, 0f), new Vector4(back, 0f), new Vector4(x, height(x, z) - sink, z, 1f));
        }

        /// <summary>
        /// One spinifex hummock (#749): <paramref name="needles"/> stiff needles from one root out to a dome a unit
        /// across and <paramref name="height"/> high, low ones nearly flat over the ground, high ones standing up, every needle
        /// a thin triangle emitted once for each face (wound clockwise seen from that face, CLAUDE.md's rule). Its normal is
        /// half the face's and half the dome's, so the hummock shades as a mound and each needle still reads by its face.
        /// </summary>
        internal static HummockMesh SpinifexMesh(GraphicsDevice device, float height, int seed, int needles)
        {
            const float radius = 1f;
            Random rng = new(seed);
            var v = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            var made = new (Vector3 Root, Vector3 Tip)[needles];

            for (int n = 0; n < needles; n++)
            {
                float azimuth = (float)rng.NextDouble() * MathHelper.TwoPi;
                //Elevation from the ground to near upright, more of them low: a hummock is wider than it is high
                float elevation = MathHelper.PiOver2 * 0.92f * (float)rng.NextDouble();
                float reach = 0.8f + 0.25f * (float)rng.NextDouble();
                Vector3 tip = new(MathF.Cos(elevation) * MathF.Cos(azimuth) * radius * reach, MathF.Sin(elevation) * height * reach + NEEDLE_TIP_Y,
                    MathF.Cos(elevation) * MathF.Sin(azimuth) * radius * reach);
                Vector3 root = new Vector3(tip.X, 0f, tip.Z) * NEEDLE_ROOT * (float)rng.NextDouble() + new Vector3(0f, NEEDLE_ROOT_Y, 0f);

                made[n] = (root, tip);

                Vector3 along = Vector3.Normalize(tip - root);
                float turn = (float)rng.NextDouble() * MathHelper.Pi;
                Vector3 across = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Y) < 0.95f ? Vector3.Up : Vector3.UnitX));
                Vector3 up2 = Vector3.Cross(across, along);
                Vector3 side = across * MathF.Cos(turn) + up2 * MathF.Sin(turn);
                float w = NEEDLE_WIDTH * radius * (0.7f + 0.6f * (float)rng.NextDouble());

                Vector3 a = root - side * w, b = root + side * w, c = tip;
                Vector3 face = Vector3.Normalize(Vector3.Cross(b - a, c - a));
                Vector3 dome = Vector3.Normalize(new Vector3(tip.X / (radius * radius), tip.Y / (height * height), tip.Z / (radius * radius)));

                foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 normal = Vector3.Normalize(face * s + dome);
                    short i0 = (short)v.Count;
                    v.Add(new VertexPositionNormalTexture(a, normal, Vector2.Zero));
                    v.Add(new VertexPositionNormalTexture(b, normal, Vector2.UnitX));
                    v.Add(new VertexPositionNormalTexture(c, normal, Vector2.UnitY));
                    //Seen from the face's side `s`, (b - a) x (c - a) must point away (the renderer's front face): it is `face`,
                    //so the side facing +face takes a, c, b and the other a, b, c
                    if (s > 0f) { idx.Add(i0); idx.Add((short)(i0 + 2)); idx.Add((short)(i0 + 1)); }
                    else { idx.Add(i0); idx.Add((short)(i0 + 1)); idx.Add((short)(i0 + 2)); }
                }
            }

            return new HummockMesh(device, v, idx, new BoundingSphere(new Vector3(0f, height * 0.4f, 0f), radius * 1.1f), made);
        }

        /// <summary>A hummock and the needles it was made of, root and tip, which a test stands on the plain (#1225).</summary>
        internal sealed class HummockMesh : UploadedMesh
        {
            public IReadOnlyList<(Vector3 Root, Vector3 Tip)> Needles { get; }

            public HummockMesh(GraphicsDevice device, List<VertexPositionNormalTexture> v, List<short> idx, BoundingSphere bounds,
                (Vector3 Root, Vector3 Tip)[] needles) : base(device, v, idx, bounds) => Needles = needles;
        }

        private static List<ModelInstance>[] Lists(int count)
        {
            var lists = new List<ModelInstance>[count];
            for (int i = 0; i < count; i++) lists[i] = new List<ModelInstance>();
            return lists;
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
