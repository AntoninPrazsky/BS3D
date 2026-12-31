using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>What stands in the meadow</b> (#609). The owner, after playing its chapter: <i>"there are no objects on it,
    /// the scene is boring; maybe some shrubs, a little path, a fence, maybe even a brook"</i>. The references
    /// (<c>C:\Users\panrd\AI\sd\out\609-klein</c> and <c>609-zimage</c>) put the same few things in every ordinary
    /// meadow: a lone broad oak, hedgerows along the field edges, round hay bales, a weathered post-and-rail fence,
    /// mossy boulders, and grass that stands up in tufts. The third round (2026-09-29) added what the brook and the path
    /// arrive at — a pond with reeds and willows, an old oak on a knoll with a bench under it — and grew the trees
    /// again from references, old and tall (<see cref="MeadowTreeMesh"/>). This plants them on the field <c>Meadow.fx</c> draws —
    /// every height off <see cref="TerrainMirror.Meadow"/> — outside the arena's flat clearing, as static instance
    /// buckets the savanna's own path draws (<see cref="ScatterBucket"/>, <c>Acacia.fx</c>).
    /// <para>
    /// <b>Where + what live here; with stays the backdrop's</b>, the savanna's split (<see cref="SavannaScatter"/>):
    /// no GPU state, no camera, only the meshes and the instance buffers, which it disposes. One deterministic pass
    /// off one seed and one occupancy list, so a scene seed plants the same meadow every time.
    /// </para>
    /// </summary>
    public sealed class MeadowScatter : IDisposable
    {
        /// <summary>The planting's own seed, offset by the scene seed as the savanna's is.</summary>
        public const int DEFAULT_SEED = 60900;

        //=== How much of what, and where. Radii are from the arena's centre; the clearing is flat to 95 and the
        //hills rise over the next 140 (MeadowSceneConfig), so the play camera sees the rise and the tops.
        private const float INNER = 70f;             //nothing nearer than this (the island is 26 across the radius), but the
                                                     //island's own bank and what the brook and the path arrive at (#609)
        internal const float OUTER = 460f;           //and nothing further (MeadowShadeMap holds the shade out to here)
        private const int TREES = 12, SHRUBS = 55, BALES = 14, BOULDERS = 18, TUFTS = 700;
        private const int HEDGEROWS = 5, FENCES = 2;
        private const int BERM_STONES = 16, BERM_TUFTS = 120;

        //=== The colours, linear, and the drier shade each instance can lean towards (as the savanna's). Set against
        //the meadow's own grass (0.14/0.46/0.05) rather than the savanna's: at the savanna's canopy the first
        //hedges photographed as black lines on the hills.
        private static readonly Vector3 OAK_LEAF = new(0.100f, 0.210f, 0.045f);
        private static readonly Vector3 OAK_LEAF_DRY = new(0.160f, 0.240f, 0.060f);
        private static readonly Vector3 OAK_BARK = new(0.120f, 0.100f, 0.080f);
        //A willow's silver-green, paler and greyer than the oaks' (#609's third round)
        private static readonly Vector3 WILLOW_LEAF = new(0.140f, 0.210f, 0.090f);
        private static readonly Vector3 WILLOW_LEAF_DRY = new(0.180f, 0.230f, 0.110f);
        private static readonly Vector3 BENCH_WOOD = new(0.160f, 0.132f, 0.102f);
        //The bench's cast ends (#1022): iron painted a dark green-black, which the planks and the bright field both stand out from
        private static readonly Vector3 BENCH_IRON = new(0.028f, 0.034f, 0.030f);
        private static readonly Vector3 SHRUB = new(0.085f, 0.200f, 0.040f);
        private static readonly Vector3 SHRUB_DRY = new(0.140f, 0.220f, 0.055f);
        private static readonly Vector3 STRAW = new(0.55f, 0.43f, 0.19f);
        private static readonly Vector3 FENCE_WOOD = new(0.30f, 0.28f, 0.24f);
        private static readonly Vector3 STONE = new(0.30f, 0.30f, 0.27f);
        private static readonly Vector3 TUFT = new(0.12f, 0.36f, 0.05f);
        private static readonly Vector3 REED = new(0.11f, 0.24f, 0.05f);
        //The bank round the island (#608): earth against the drum; the turf over the rest is the field's own grass colour
        private static readonly Vector3 BERM_EARTH = new(0.17f, 0.13f, 0.07f);

        private readonly List<IDisposable> _owned = new();

        /// <summary>One instanced draw each, in <c>Acacia.fx</c>, as the savanna's.</summary>
        public ScatterBucket[] Buckets { get; }

        /// <summary>
        /// What a camera points at and keeps out of: the old trees (the one on the knoll first, #609's third round), the
        /// bench, the bales and every low thing between them (#893). Figures are taken at the instances as planted.
        /// </summary>
        public MeadowFigures Figures { get; }

        /// <param name="config">The meadow: its field (<see cref="TerrainMirror.Meadow"/>) and its footpath
        /// (<see cref="MeadowPath"/>) — nothing is planted on the path, and the first fence runs along it.</param>
        /// <param name="ground">What everything stands on: null for the ground the desktop draws, the brook's swale and the
        /// pond's crater cut into it (<see cref="TerrainMirror.Meadow"/>, #892), so a reed in the shallows stands on the
        /// pond's bed; the Potato path, whose grid has no cut, passes the field uncut (<see cref="TerrainMirror.MeadowGround"/>).
        /// Nothing is placed differently for it, only stood at another height (and a bale laid along another ground: where
        /// one may lie is asked of the field itself, <see cref="BaleCanLie"/>, so both paths plant the same sites).</param>
        /// <param name="drawn">The surface the ground is DRAWN as, between its vertices (<see cref="TerrainMirror.OnGrid"/>): a
        /// grid draws a plane through three of them where the field is curved, so a foot seated on the exact field can stand in
        /// the air over a hollow cell. Null for the desktop's camera grid; the Potato path passes its own, 15 units a cell.
        /// The bench's feet (#1022) and the bales (#1338) are seated on it.</param>
        public MeadowScatter(GraphicsDevice device, MeadowSceneConfig config, int seed, Func<float, float, float> ground = null,
            Func<float, float, float> drawn = null)
        {
            Func<float, float, float> drawnOn = drawn ?? OnCameraGrid(config);
            Func<float, float, float> standOn = ground ?? StandOn(config, null);
            float height(float x, float z) => standOn(x, z);
            float pathLateral(float x, float z) => MeadowPath.Lateral(x, z, config);

            Random rng = new(seed);
            var occupied = new List<(float X, float Z, float R)>();
            var buckets = new List<ScatterBucket>();
            var treeFigures = new List<PlantFigure>();
            var solidBoxes = new List<SolidBox>();
            var solidCylinders = new List<SolidCylinder>();

            //How steep the ground is at a point: the cut one, which is what decides where a thing may stand on both paths, and
            //the one this planting stands on, which decides how far a foot is sunk into it so its downhill side is not in the air
            static float SlopeOf(Func<float, float, float> h, float x, float z) =>
                new Vector2(h(x + SLOPE_STEP, z) - h(x - SLOPE_STEP, z), h(x, z + SLOPE_STEP) - h(x, z - SLOPE_STEP)).Length() / (2f * SLOPE_STEP);
            float cutSlope(float x, float z) => SlopeOf((px, pz) => TerrainMirror.Meadow(px, pz, config), x, z);
            float standSlope(float x, float z) => SlopeOf(height, x, z);

            float seat(float x, float z, float r) => Seat(config, cut: ground == null, x, z, r);
            bool Free(float x, float z, float r) => IsFree(config, occupied, x, z, r);

            (float X, float Z) Site(float inner, float outer, Random from = null) => PlantSite(from ?? rng, inner, outer);

            //Whatever is planted near the island stands ON its bank (#608), not inside it
            float stand(float x, float z) => Stand(height, seed, x, z);

            //What a thing that lies on the ground rests on (#1338): the ground as it is drawn, whose cut the Potato path has not
            float rest(float x, float z) => Rest(stand, drawnOn, cut: ground == null, x, z);

            ModelInstance At(float x, float z, float scale, float yaw, float sink, float dryness, float jitter, float pitch = 0f) =>
                Placed(x, stand(x, z) - sink, z, scale, yaw, dryness, jitter, pitch);

            float Jitter() => RollJitter(rng);

            //--- The old trees (#609's third round): two oaks, two limes and a willow, grown from references
            //(MeadowTreeMesh) - the second round's lumpy oaks of 14 units stood out on the rise past 130 and the owner
            //found no tree in the meadow at all
            var treeMeshes = new MeadowTreeMesh[OLD_TREES.Length];
            var shapes = new (float CrownReach, float BaseRadius)[OLD_TREES.Length];
            for (int m = 0; m < treeMeshes.Length; m++)
            {
                treeMeshes[m] = Own(new MeadowTreeMesh(device, OLD_TREES[m].Kind, OLD_TREES[m].Seed));
                shapes[m] = (treeMeshes[m].CrownReach, treeMeshes[m].BaseRadius);
            }

            //Where the old trees stand (#609's third round): the oak on the knoll where the footpath arrives, two willows by
            //the pond and the rest out on the rise. Planted first, so their draws of the dice come before everything's
            List<OldTree> oldTrees = PlantOldTrees(config, seed, rng, shapes, ground, occupied);
            var treeInstances = new List<ModelInstance>[treeMeshes.Length];
            //Each tree's roots laid along the ground it is planted on (#1416). The Potato path draws a tree's wood as a
            //column and no roots at all
            var roots = new List<(MeadowTreeRoots.Geometry Geometry, ModelInstance Planted)>();
            for (int m = 0; m < treeMeshes.Length; m++) treeInstances[m] = new List<ModelInstance>();

            foreach (OldTree planted in oldTrees)
            {
                MeadowTreeMesh tree = treeMeshes[planted.Mesh];
                Matrix world = planted.Planted.World;
                treeInstances[planted.Mesh].Add(planted.Planted);
                treeFigures.Add(PlantFigure.Of(tree.Crown.BoundingSphere, world, tree.BaseRadius));

                if (ground == null)
                    roots.Add((MeadowTreeRoots.Build(tree.RootRuns, tree.TrunkRadius, RootGround(config, drawnOn, world)), planted.Planted));

                //The bole, from under the ground to the fork: one column, a little over the bole's own radius (it is 1.08 of it
                //over most of its height and flares below). The limbs and the crown are leaves and air to a ball
                solidCylinders.Add(SolidCylinder.Between(Vector3.Transform(new Vector3(0f, -TRUNK_FOOT, 0f), world),
                    Vector3.Transform(tree.Fork, world), tree.TrunkRadius * TRUNK_SOLID * world.Right.Length()));
            }

            //A bench under the knoll's oak looking back over the clearing, the ground round its foot trodden bare
            //(Meadow.fx) - every reference of a path to a tree
            (float knollX, float knollZ) = MeadowPath.PathEnd(config);
            var benchInstances = new List<ModelInstance>();
            PlantFigure benchFigure;
            float[] benchFeet;
            {
                //The bench's seat runs along its X; it faces +Z, turned to face the arena. Its size is in the mesh
                //(BENCH_SCALE), so the instance's own scale stays 1 and BENCH_OUT is in world units.
                (float bx, float bz, float yaw) = BenchStand(knollX, knollZ);
                benchInstances.Add(At(bx, bz, 1f, yaw, BENCH_SINK, 0f, 0f));
                AddBox(solidBoxes, benchInstances[0].World, BENCH_SEAT_CENTRE, BENCH_SEAT_SIZE);
                AddBox(solidBoxes, benchInstances[0].World, BENCH_BACK_CENTRE, BENCH_BACK_SIZE);
                benchFigure = BenchFigure(knollX, knollZ, stand(bx, bz));
                benchFeet = BenchFeet(knollX, knollZ, stand, drawnOn);
            }

            //--- The shrubs: three rounded hawthorn-like masses, alone and in the hedgerows. Each is a lobed loaf on every tier and
            //in every hedgerow; a free-standing one is a shrub of stems and leaf clumps at High and Ultra (#890), fitted to the
            //loaf it stands in for and built off dice of its own, so not one roll of the planting moves
            var shrubMeshes = new FoliageMesh[3];
            var fineShrubs = new MeadowShrubMesh[3];
            var shrubInstances = new List<ModelInstance>[3];
            for (int m = 0; m < shrubMeshes.Length; m++)
            {
                float r = 1.6f + 0.5f * (float)rng.NextDouble();
                shrubMeshes[m] = Own(new FoliageMesh(device, r, r * 0.8f, r * 0.7f, LOAF_SEED + m, FoliageStyle.Scrub));
                (float fineReach, float fineTop) = FineShrubSize(r, LOAF_SEED + m);
                fineShrubs[m] = Own(new MeadowShrubMesh(device, fineReach, fineTop, FINE_SHRUB_SEED + m));
                shrubInstances[m] = new List<ModelInstance>();
            }
            for (int i = 0, tries = 0; i < SHRUBS && tries < 1000; tries++)
            {
                (float x, float z) = Site(INNER + 20f, OUTER);
                if (!Free(x, z, 2.5f)) continue;
                occupied.Add((x, z, 2.5f));
                shrubInstances[rng.Next(3)].Add(At(x, z, 0.8f + 0.6f * (float)rng.NextDouble(), (float)rng.NextDouble() * MathHelper.TwoPi,
                    SHRUB_SINK + seat(x, z, SHRUB_SEAT), (float)rng.NextDouble(), Jitter()));
                i++;
            }
            //The free-standing ones are the first of each list, the hedgerows' the rest (#890)
            var freeShrubs = new int[shrubMeshes.Length];
            for (int m = 0; m < shrubMeshes.Length; m++) freeShrubs[m] = shrubInstances[m].Count;

            //The hedgerows: a field edge is a line, not a scatter. Each a gently bent run of overlapping shrubs.
            for (int h = 0; h < HEDGEROWS; h++)
            {
                float bearing = (h + (float)rng.NextDouble() * 0.7f) * MathHelper.TwoPi / HEDGEROWS;
                float from = 150f + 80f * (float)rng.NextDouble();
                float length = 70f + 60f * (float)rng.NextDouble();
                //Tangential to the arena, so a hedge stands across the view rather than pointing at the lens
                Vector2 centre = new Vector2(MathF.Cos(bearing), MathF.Sin(bearing)) * from;
                Vector2 along = new(-MathF.Sin(bearing), MathF.Cos(bearing));
                Vector2 outward = new(MathF.Cos(bearing), MathF.Sin(bearing));
                float bend = (float)(rng.NextDouble() - 0.5) * 0.004f;
                for (float s = -length * 0.5f; s <= length * 0.5f; s += 2.1f)
                {
                    Vector2 p = centre + along * s + outward * (bend * s * s);
                    if (!Free(p.X, p.Y, 1.2f)) continue;
                    shrubInstances[rng.Next(3)].Add(At(p.X, p.Y, 1.1f + 0.45f * (float)rng.NextDouble(), (float)rng.NextDouble() * MathHelper.TwoPi,
                        0.4f + seat(p.X, p.Y, SHRUB_SEAT), 0.2f * (float)rng.NextDouble(), Jitter()));
                }
                occupied.Add((centre.X, centre.Y, 0f));
            }

            //--- The fences: weathered post-and-rail runs, each a line of segments out across the rise, every
            //segment pitched to the ground's own slope so the rails meet the next post. Each span planted is kept,
            //post to post, for the hay bales to keep clear of.
            IProceduralMesh fence = Own(FenceMesh(device));
            var fenceInstances = new List<ModelInstance>();
            var fenceSpans = new List<(Vector2 From, Vector2 To)>();
            //The first runs beside the footpath, the way a path through a meadow keeps to its fence: a point every
            //FENCE_SPAN along the centreline, set FENCE_BESIDE_PATH to its side, each span aimed at the next point
            {
                Vector2 PathSide(float d)
                {
                    float angle = config.PathBearing + (MeadowPath.Wander(d, config) + FENCE_BESIDE_PATH) / d;
                    return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * d;
                }

                Vector2 p = PathSide(config.ClearingRadius * MeadowPath.START + 8f);
                for (float d = config.ClearingRadius * MeadowPath.START + 8f; d < 420f; )
                {
                    //Step the distance so the chord to the next point is one span long
                    float next = d + FENCE_SPAN;
                    Vector2 q = PathSide(next);
                    for (int k = 0; k < 4; k++) { next += FENCE_SPAN - Vector2.Distance(p, q); q = PathSide(next); }

                    Vector2 heading = Vector2.Normalize(q - p);
                    float rise = height(q.X, q.Y) - height(p.X, p.Y);
                    fenceInstances.Add(At(p.X, p.Y, 1f, -MathF.Atan2(heading.Y, heading.X), 0.15f + seat(p.X, p.Y, POST_SEAT), (float)rng.NextDouble(), Jitter(),
                        MathF.Atan2(rise, FENCE_SPAN)));
                    fenceSpans.Add((p, q));
                    p = q;
                    d = next;
                }
            }

            for (int f = 0; f < FENCES; f++)
            {
                float bearing = (f + 0.35f + 0.3f * (float)rng.NextDouble()) * MathHelper.TwoPi / FENCES;
                Vector2 dir = new(MathF.Cos(bearing), MathF.Sin(bearing));
                Vector2 side = new(-dir.Y, dir.X);
                float wander = 0.25f * ((float)rng.NextDouble() - 0.5f);
                Vector2 p = dir * 105f;
                //A run is FENCE_RUN_LENGTH long whatever the span (#698 doubled the span; at sixty spans the runs went out
                //twice as far), and wanders by distance rather than by span
                for (int s = 0; s < (int)(FENCE_RUN_LENGTH / FENCE_SPAN); s++)
                {
                    Vector2 heading = Vector2.Normalize(dir + side * (wander * MathF.Sin(s * FENCE_SPAN * (0.13f / 3.2f))));
                    Vector2 q = p + heading * FENCE_SPAN;
                    if (Free(p.X, p.Y, 0.3f * FENCE_SCALE))
                    {
                        float rise = height(q.X, q.Y) - height(p.X, p.Y);
                        float yaw = -MathF.Atan2(heading.Y, heading.X);
                        fenceInstances.Add(At(p.X, p.Y, 1f, yaw, 0.15f + seat(p.X, p.Y, POST_SEAT), (float)rng.NextDouble(), Jitter(), MathF.Atan2(rise, FENCE_SPAN)));
                        fenceSpans.Add((p, q));
                    }
                    p = q;
                }
            }

            //--- The hay bales: round, lying on their side, in loose groups on the lower slopes, sized to the fence's
            //metre (BALE_SCALE, #864). Planted after the fences and clear of every span of them, and off a generator of
            //their own, so their clearances can be tuned without moving the boulders and the grass the shared one
            //plants after them. Each lies along the ground under it, and none on ground too steep to lie on (BaleWorld,
            //BALE_SLOPE, #1338).
            IProceduralMesh bale = Own(BaleMesh(device));
            var baleInstances = new List<ModelInstance>();
            Random baleRng = new(seed + BALE_SEED);

            bool BaleFree(float x, float z)
            {
                //The footpath, the brook, the pond and everything planted so far, the other bales among it
                if (!Free(x, z, BALE_REACH)) return false;
                var at = new Vector2(x, z);
                foreach ((Vector2 from, Vector2 to) in fenceSpans)
                    if (DistanceToSpan(at, from, to) < BALE_REACH + FENCE_POST_RADIUS + BALE_FENCE_GAP) return false;
                return BaleCanLie(config, x, z);
            }

            for (int i = 0, tries = 0; i < BALES && tries < 600; tries++)
            {
                (float x, float z) = Site(110f, 280f, baleRng);
                if (!BaleFree(x, z)) continue;
                int group = 1 + baleRng.Next(3);
                for (int g = 0; g < group && i < BALES; g++)
                {
                    float gx = x + g * BALE_GROUP_SPACING * MathF.Cos(i), gz = z + g * BALE_GROUP_SPACING * MathF.Sin(i);
                    if (!BaleFree(gx, gz)) continue;
                    occupied.Add((gx, gz, BALE_REACH));
                    baleInstances.Add(new ModelInstance(
                        BaleWorld(rest, gx, gz, 0.95f + 0.1f * (float)baleRng.NextDouble(), (float)baleRng.NextDouble() * MathHelper.TwoPi),
                        new Vector4((float)baleRng.NextDouble(), (float)(baleRng.NextDouble() - 0.5) * 0.2f, 0f, 0f)));
                    i++;
                }
            }

            //A bale is exactly its cylinder, lying along its own X a radius over its pivot
            foreach (ModelInstance planted in baleInstances)
                solidCylinders.Add(SolidCylinder.Between(
                    Vector3.Transform(new Vector3(-BALE_HALF_LENGTH, BALE_RADIUS, 0f), planted.World),
                    Vector3.Transform(new Vector3(BALE_HALF_LENGTH, BALE_RADIUS, 0f), planted.World),
                    BALE_RADIUS * new Vector3(planted.World.M11, planted.World.M12, planted.World.M13).Length()));

            //A fence span is a board to a ball: it passes neither between the rails nor under the lower one
            foreach (ModelInstance planted in fenceInstances) AddBox(solidBoxes, planted.World, FENCE_SOLID_CENTRE, FENCE_SOLID_SIZE);

            var baleFigures = new List<PlantFigure>(baleInstances.Count);
            foreach (ModelInstance planted in baleInstances) baleFigures.Add(PlantFigure.Of(BaleBounds, planted.World, 0f));

            //The ground the stones are seated in (#1454), the lowest it is drawn from any distance, and what a stone shows over: the
            //highest, the water too. The island's bank over either. The Potato path draws its own grid, with no cut and no water in one
            Func<float, float, float> bank = IslandBerm.Drawn(height, seed);
            (Func<float, float, float> lowest, Func<float, float, float> highest) = ground == null ? DrawnFromAnywhere(config, drawnOn) : (drawnOn, drawnOn);
            Func<float, float, float> close = ground == null ? (x, z) => MathF.Max(CloseBy(config, drawnOn, x, z), bank(x, z)) : null;
            float drawnUnder(float x, float z) => MathF.Max(lowest(x, z), bank(x, z));
            float drawnOver(float x, float z) => MathF.Max(highest(x, z), bank(x, z));

            //--- The boulders, mossy
            var rockMeshes = new RockMesh[3];
            var rockInstances = new List<ModelInstance>[3];
            for (int m = 0; m < rockMeshes.Length; m++)
            {
                rockMeshes[m] = Own(new RockMesh(device, 1f, 0.6f + 0.25f * (float)rng.NextDouble(), 14, m * 1.7f));
                rockInstances[m] = new List<ModelInstance>();
            }

            //Every stone there is, set down as it is rolled: tilted to the ground under it, its whole rim in it (#1454)
            var stones = new List<PlantedStone>();
            void AddStone(StoneKind kind, int variant, ModelInstance planted)
            {
                Matrix seated = GroundSettling.SeatStone(planted.World, rockMeshes[variant].SurfacePoints, StoneShows(kind), drawnUnder, drawnOver, close);
                rockInstances[variant].Add(new ModelInstance(seated, planted.Custom));
                stones.Add(new PlantedStone(kind, variant, planted.World, seated));
            }

            for (int i = 0, tries = 0; i < BOULDERS && tries < 600; tries++)
            {
                (float x, float z) = Site(INNER + 10f, OUTER);
                float size = 0.9f + 1.8f * (float)rng.NextDouble();
                if (!Free(x, z, size)) continue;
                occupied.Add((x, z, size));
                AddStone(StoneKind.Boulder, rng.Next(3), At(x, z, size, (float)rng.NextDouble() * MathHelper.TwoPi, size * 0.25f + seat(x, z, size * 0.6f), 0f, Jitter()));
                i++;
            }

            //--- The brook's banks (#609): stones at the water's edge and reeds standing in tufts along it, the
            //references' brook in every one of them. Placed off the centreline directly, not through Free, which
            //keeps everything else clear of the water. Since the swale (#892) a stone lies on the gravel margin, where the
            //water's width and the margin's put it, and a reed at the water's edge, from the shallows to the earth step,
            //its foot sunk by the ground's slope.
            var reedInstances = new List<ModelInstance>();
            for (float d = config.ClearingRadius * MeadowPath.BROOK_START + 4f; d < MeadowCarve.BROOK_CARVE_FADE; d += 1.6f + 1.8f * (float)rng.NextDouble())
            {
                float side = rng.Next(2) == 0 ? -1f : 1f;
                //Not in the pond, whose own shore is planted below
                (float cx, float cz) = MeadowPath.BrookPoint(d, 0f, config);
                if (MeadowPath.PondShore(cx, cz, config) < config.BrookWidth) continue;
                if (rng.NextDouble() < 0.45)
                {
                    float onMargin = STONE_PAST_WATER + MeadowCarve.BrookMargin(d, side) * (0.3f + 0.3f * MathF.Sin(d * 2.3f));
                    (float sx, float sz) = MeadowPath.BrookPoint(d, side * (MeadowCarve.BrookWaterHalf(d, config) + onMargin), config);
                    float size = 0.35f + 0.5f * (float)rng.NextDouble();
                    AddStone(StoneKind.Brook, rng.Next(3), At(sx, sz, size, (float)rng.NextDouble() * MathHelper.TwoPi, size * 0.3f, 0f, Jitter()));
                }
                (float rx, float rz) = MeadowPath.BrookPoint(d, side * (MeadowCarve.BrookWaterHalf(d, config) + REED_FROM_WATER
                    + (MeadowCarve.BrookShore(d, side) - REED_FROM_WATER) * (float)rng.NextDouble()), config);
                float reedSize = 1.0f + 0.8f * (float)rng.NextDouble();
                reedInstances.Add(At(rx, rz, reedSize, (float)rng.NextDouble() * MathHelper.TwoPi, 0.05f + REED_BASE * reedSize * standSlope(rx, rz),
                    0.3f * (float)rng.NextDouble(), Jitter()));
            }
            IProceduralMesh reeds = Own(new GrassTuftMesh(device, REED_RADIUS, REED_HEIGHT, REED_MESH_SEED));

            (float pondX, float pondZ) = MeadowPath.PondCentre(config);

            //The pond's shore (#609's third round), as the references draw it: reeds in clumps round part of it,
            //standing in the shallows as much as on the bank, flat stones between the clumps, and the grass to the
            //water's edge elsewhere
            for (float a = 0f; a < MathHelper.TwoPi; a += 0.09f + 0.08f * (float)rng.NextDouble())
            {
                float shore = config.PondRadius * MeadowPath.PondOutline(a);
                if (MeadowPath.PondReedClump(a) > MeadowPath.POND_REEDS_FROM)
                {
                    int reedsHere = 2 + rng.Next(3);
                    for (int k = 0; k < reedsHere; k++)
                    {
                        (float rx, float rz, float size, float yaw, float lean, float jitter) = RollPondReed(rng, config, a, shore,
                            FAR_CLUMP_WIDTH, FAR_REED_SIZE, FAR_REED_SIZE_SPREAD);
                        //Not across the brook's mouth, where it comes in
                        if (MeadowCarve.OnBrookBank(rx, rz, config)) continue;
                        reedInstances.Add(At(rx, rz, size, yaw, POND_REED_SINK, lean, jitter));
                    }
                }
                else if (rng.NextDouble() < 0.3)
                {
                    float r = shore + 0.2f + 0.5f * (float)rng.NextDouble();
                    float size = 0.35f + 0.55f * (float)rng.NextDouble();
                    float sx = pondX + MathF.Cos(a) * r, sz = pondZ + MathF.Sin(a) * r;
                    int variant = rng.Next(3);
                    float yaw = (float)rng.NextDouble() * MathHelper.TwoPi, jitter = Jitter();
                    //Nor in a clump of the near bank's reeds, whose blades would come out through it
                    if (!MeadowCarve.OnBrookBank(sx, sz, config) && !InNearReedClump(a))
                        AddStone(StoneKind.Pond, variant, At(sx, sz, size, yaw, size * 0.35f, 0f, jitter));
                }
            }

            //And the reeds on the bank nearer the island (#1405), off dice of their own: the same reed, the same bucket
            reedInstances.AddRange(PlantNearReeds(config, seed, stand));

            //--- The bank the island sits in (#608): turf over earth round the foot, a few stones set into it and
            //longer grass along its edge, so the stone meets the field as a place and not as a disc laid on it
            IProceduralMesh bermEarth = Own(IslandBerm.Build(device, height, seed, 0, IslandBerm.EARTH_TO));
            IProceduralMesh bermTurf = Own(IslandBerm.Build(device, height, seed, IslandBerm.EARTH_TO, IslandBerm.RINGS - 1));
            for (int i = 0; i < BERM_STONES; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                float d = MathHelper.Lerp(IslandBerm.STONE_RADIUS_MIN, IslandBerm.STONE_RADIUS_MAX, (float)rng.NextDouble());
                float size = 0.35f + 0.6f * (float)rng.NextDouble();
                AddStone(StoneKind.Bank, rng.Next(3), At(MathF.Cos(a) * d, MathF.Sin(a) * d, size, (float)rng.NextDouble() * MathHelper.TwoPi,
                    size * 0.15f, 0f, Jitter()));
            }
            Stones = stones;
            RockMeshes = rockMeshes;

            //--- The grass tufts: blades that stand up, the one thing the shader's grass cannot do. Nearest the
            //play camera where they read, thinning outward; the Low tier skips them.
            var tuftMeshes = new GrassTuftMesh[3];
            var tuftInstances = new List<ModelInstance>[3];
            for (int m = 0; m < tuftMeshes.Length; m++)
            {
                tuftMeshes[m] = Own(new GrassTuftMesh(device, 0.35f, 0.9f + 0.4f * m, 6120 + m));
                tuftInstances[m] = new List<ModelInstance>();
            }
            for (int i = 0; i < TUFTS; i++)
            {
                //A share of them on the bank - half growing against the stone, as the references drew it, half along
                //its outer edge - and the rest out on the field
                (float x, float z) = i < BERM_TUFTS / 2 ? Site(ArenaIsland.RADIUS + 0.2f, ArenaIsland.RADIUS + 1.2f)
                    : i < BERM_TUFTS ? Site(IslandBerm.STONE_RADIUS_MAX - 0.5f, IslandBerm.STONE_RADIUS_MAX + 2.5f)
                    : Site(ArenaIsland.RADIUS + 12f, 260f);
                //Never in the water, on the trodden path or on the bare ground under the old tree (#609's third round)
                //(the drawn shore wanders by the ragged edge and its smoothing either side of the arithmetic one, 0.6 all told)
                if (MeadowPath.PondShore(x, z, config) < 0.9f || MeadowCarve.OnBrookBank(x, z, config)
                    || MathF.Abs(pathLateral(x, z)) < config.PathWidth * 0.6f
                    || (x - knollX) * (x - knollX) + (z - knollZ) * (z - knollZ) < TREE_BARE * TREE_BARE)
                    continue;
                //On the brook's swale (#892) only where the bank is gentle enough for a tuft to stand, its foot sunk by the slope
                bool swale = MathF.Abs(MeadowPath.BrookLateral(x, z, config)) < MeadowCarve.BROOK_CARVE_HALF;
                if (swale && cutSlope(x, z) > TUFT_SLOPE) continue;
                int tuftKind = rng.Next(3);
                float tuftScale = 0.8f + 0.7f * (float)rng.NextDouble();
                //Rolled and then left out, so the tufts after it stand where they did (#1406)
                bool inTheShot = Vector2.Distance(new Vector2(x, z), MeadowPosy.CENTRE) < MeadowPosy.CLEARING;
                float tuftSink = 0.05f + (swale ? TUFT_BASE * tuftScale * standSlope(x, z) : 0f);
                ModelInstance tuft = At(x, z, tuftScale, (float)rng.NextDouble() * MathHelper.TwoPi,
                    tuftSink, (float)rng.NextDouble() * 0.6f, Jitter());
                if (!inTheShot) tuftInstances[tuftKind].Add(tuft);
            }

            //--- The buckets
            for (int m = 0; m < treeMeshes.Length; m++)
            {
                if (treeInstances[m].Count == 0) continue;
                MeadowTreeMesh tree = treeMeshes[m];
                Vector3 leaf = m == WILLOW ? WILLOW_LEAF : OAK_LEAF, leafDry = m == WILLOW ? WILLOW_LEAF_DRY : OAK_LEAF_DRY;
                //Two woods on the same instances (#889, the acacias' #758): Low, Medium and the Potato path the coarse one, High
                //and Ultra the fork grown out of the trunk - one of them on screen and into the sun's map, never both. The
                //roots are each tree's own (below)
                AddWood(device, buckets, tree.Wood, tree.FineWood, treeInstances[m]);
                //The solid lumps for the Low tier, which casts nothing (the sun's map exists only at scene detail); at every
                //other, twigs with leaves (#697, the acacias' #610 split)
                buckets.Add(new ScatterBucket(device, tree.Crown, treeInstances[m], leaf, leafDry, dapple: 0.7f, bark: 0f,
                    detailOnly: false, lowOnly: true));
                //The twigs every clump's leaves grow from (#697): bark, too thin to cast anything worth a second draw
                buckets.Add(new ScatterBucket(device, tree.Twigs, treeInstances[m], OAK_BARK, OAK_BARK * 1.2f, dapple: 0f, bark: 0.3f,
                    detailOnly: true, castsShadow: false));
                //Broad leaves, not the acacia's leaflets (LeafStrength 2, Acacia.fx's BroadLeafMask). They cast the crown's
                //shade, cut by their own leaves (ShadowCaster clips the card mask): until #697 a lump under them cast it,
                //and the cards inside its lobes lay in its shadow whatever the sun did
                buckets.Add(new ScatterBucket(device, tree.Leaves, treeInstances[m], leaf, leafDry, dapple: 0f, bark: 0f,
                    detailOnly: true, leaves: 2f));
            }
            buckets.Add(new ScatterBucket(device, Own(BenchMesh(device)), benchInstances, BENCH_WOOD, BENCH_WOOD * 1.2f, dapple: 0f, bark: 0.35f,
                detailOnly: false));
            AddShrubs(device, buckets, shrubMeshes, fineShrubs, shrubInstances, freeShrubs, tuftMeshes, stand, seed);
            //The bench's cast ends, the planks' own instance in another colour (#1022). Made after the shrubs so that nothing
            //owned before them moves in the list WindingCheck's openness table names its rows by.
            buckets.Add(new ScatterBucket(device, Own(BenchIronMesh(device, benchFeet)), benchInstances, BENCH_IRON, BENCH_IRON * 1.2f, dapple: 0f, bark: 0f,
                detailOnly: false));
            if (baleInstances.Count > 0)
                buckets.Add(new ScatterBucket(device, bale, baleInstances, STRAW, STRAW * new Vector3(0.9f, 0.85f, 0.7f), dapple: 0.15f, bark: 0f,
                    detailOnly: false, straw: 1f));
            if (fenceInstances.Count > 0)
                buckets.Add(new ScatterBucket(device, fence, fenceInstances, FENCE_WOOD, FENCE_WOOD * 1.25f, dapple: 0f, bark: 0.5f, detailOnly: false));
            for (int m = 0; m < rockMeshes.Length; m++)
                if (rockInstances[m].Count > 0)
                    buckets.Add(new ScatterBucket(device, rockMeshes[m], rockInstances[m], STONE, STONE * new Vector3(0.8f, 1.0f, 0.7f), dapple: 0.45f, bark: 0f, detailOnly: false));
            var bermAt = new List<ModelInstance> { new(Matrix.Identity, new Vector4(0.3f, 0f, 0f, 0f)) };
            buckets.Add(new ScatterBucket(device, bermEarth, bermAt, BERM_EARTH, BERM_EARTH * 1.2f, dapple: 0.6f, bark: 0f, detailOnly: false));
            buckets.Add(new ScatterBucket(device, bermTurf, bermAt, config.GrassColorDark.ToVector3(), config.GrassColor.ToVector3(),
                dapple: 0.6f, bark: 0f, detailOnly: false));
            if (reedInstances.Count > 0)
                buckets.Add(new ScatterBucket(device, reeds, reedInstances, REED, REED * new Vector3(1.5f, 1.3f, 0.8f), dapple: 0.4f, bark: 0f, detailOnly: false));
            for (int m = 0; m < tuftMeshes.Length; m++)
                buckets.Add(new ScatterBucket(device, tuftMeshes[m], tuftInstances[m], TUFT, TUFT * new Vector3(1.6f, 1.3f, 0.9f), dapple: 0.5f, bark: 0f, detailOnly: true));

            //Each tree's roots (#1416), on its own instance in the wood's colours. Made last, so that nothing owned before them
            //moves in the list WindingCheck's openness table names its rows by
            foreach ((MeadowTreeRoots.Geometry g, ModelInstance planted) in roots)
                AddWood(device, buckets, Own(new UploadedMesh(device, g.Vertices, g.Indices, g.Bounds)),
                    Own(new UploadedMesh(device, g.FineVertices, g.FineIndices, g.Bounds)), new List<ModelInstance> { planted });

            foreach (ScatterBucket b in buckets) _owned.Add(b);
            Buckets = buckets.ToArray();

            //--- What a lens near the ground keeps out of (#893): each low thing at its instance as the sphere round its mesh,
            //the fence's spans as capsules post to post at the rails' height (a lens at the posts' height could not pass the
            //rails between them), the bales and the bench among them
            var solids = new List<PlantFigure>();
            for (int m = 0; m < shrubMeshes.Length; m++)
                foreach (ModelInstance planted in shrubInstances[m])
                    solids.Add(PlantFigure.Of(shrubMeshes[m].BoundingSphere, planted.World, 0f));
            for (int m = 0; m < rockMeshes.Length; m++)
                foreach (ModelInstance planted in rockInstances[m])
                    solids.Add(PlantFigure.Of(rockMeshes[m].BoundingSphere, planted.World, 0f));
            foreach ((Vector2 from, Vector2 to) in fenceSpans)
                solids.Add(new PlantFigure(new Vector3(from.X, height(from.X, from.Y) + FENCE_SOLID_HEIGHT, from.Y),
                    new Vector3(to.X, height(to.X, to.Y) + FENCE_SOLID_HEIGHT, to.Y), 0f, FENCE_SOLID_RADIUS));
            solids.AddRange(baleFigures);
            solids.Add(benchFigure);

            Figures = new MeadowFigures(treeFigures, solids);

            //The stones, every one of them: a worn dome, flat on top, as the cylinder that stands inside it, tilted and grown as it is
            for (int m = 0; m < rockMeshes.Length; m++)
                foreach (ModelInstance planted in rockInstances[m])
                    solidCylinders.Add(SolidCylinder.Standing(planted.World, -ROCK_FOOT, rockMeshes[m].Height * ROCK_SOLID_HEIGHT,
                        rockMeshes[m].Radius * ROCK_SOLID_RADIUS));

            SolidBoxes = solidBoxes;
            SolidCylinders = solidCylinders;
        }

        //A trunk's, a limb's and a root's bark: the coarse mesh for Low and Medium, the finer one, with the bark's relief,
        //for High and Ultra, on the same instances
        private static void AddWood(GraphicsDevice device, List<ScatterBucket> buckets, IProceduralMesh coarse, IProceduralMesh fine,
            List<ModelInstance> instances)
        {
            buckets.Add(new ScatterBucket(device, coarse, instances, OAK_BARK, OAK_BARK * 1.2f, dapple: 0f, bark: 0.6f,
                detailOnly: false, fineMeshes: false));
            buckets.Add(new ScatterBucket(device, fine, instances, OAK_BARK, OAK_BARK * 1.2f, dapple: 0f, bark: 0.6f,
                detailOnly: false, fineMeshes: true, barkRelief: 1f));
        }

        /// <summary>The five old trees' meshes, the willow's last (<see cref="WILLOW"/>): the only ones planted at random on
        /// the rise are those before it.</summary>
        internal static readonly (MeadowTreeKind Kind, int Seed)[] OLD_TREES =
        {
            (MeadowTreeKind.Oak, 6090), (MeadowTreeKind.Oak, 6091), (MeadowTreeKind.Lime, 6092), (MeadowTreeKind.Lime, 6093),
            (MeadowTreeKind.Willow, 6094),
        };

        internal const int WILLOW = 4;

        /// <summary>An old tree as planted: which of <see cref="OLD_TREES"/> and its instance.</summary>
        internal readonly record struct OldTree(int Mesh, ModelInstance Planted);

        /// <summary>
        /// The old trees of one planting (#609's third round), with no device: two oaks, two limes and a willow, grown from
        /// references (<see cref="MeadowTreeMesh"/>). The oak on the knoll first, then the willows on the far side of the pond,
        /// then the rest out on the rise. Draws <paramref name="rng"/> in the planting's order and adds what each tree keeps
        /// clear to <paramref name="occupied"/>. The constructor plants them with it, and the tests of the roots do too.
        /// </summary>
        /// <param name="shapes">Each of <see cref="OLD_TREES"/>' crown reach and root flare radius.</param>
        /// <param name="ground">As the constructor's: null for the desktop's ground.</param>
        internal static List<OldTree> PlantOldTrees(MeadowSceneConfig config, int seed, Random rng,
            IReadOnlyList<(float CrownReach, float BaseRadius)> shapes, Func<float, float, float> ground,
            List<(float X, float Z, float R)> occupied)
        {
            Func<float, float, float> height = ground ?? StandOn(config, null);
            var trees = new List<OldTree>();

            void Plant(int m, float x, float z, float scale)
            {
                (float crownReach, float baseRadius) = shapes[m];
                float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                float dryness = 0.3f * (float)rng.NextDouble(), jitter = RollJitter(rng);
                float sink = 0.35f * scale + Seat(config, cut: ground == null, x, z, baseRadius * scale);
                trees.Add(new OldTree(m, Placed(x, Stand(height, seed, x, z) - sink, z, scale, yaw, dryness, jitter)));
                occupied.Add((x, z, crownReach * scale * 0.75f));
            }

            //Where the footpath arrives: the biggest oak on the knoll's top
            (float knollX, float knollZ) = MeadowPath.PathEnd(config);
            Plant(0, knollX, knollZ, KNOLL_OAK_SCALE);

            //The four flowers on the pond's bank a chapter intro's close shot is of (#1406): nothing stands among them or before the lens
            occupied.Add((MeadowPosy.CENTRE.X, MeadowPosy.CENTRE.Y, MeadowPosy.CLEARING));

            //By the pond: willows on its far side from the arena, where the brook comes in
            (float pondX, float pondZ) = MeadowPath.PondCentre(config);
            float awayFromArena = MathF.Atan2(pondZ, pondX);
            foreach (float turn in new[] { -0.75f, 0.95f })
            {
                float a = awayFromArena + turn;
                float reach = config.PondRadius * MeadowPath.PondOutline(a) + WILLOW_FROM_SHORE;
                Plant(WILLOW, pondX + MathF.Cos(a) * reach, pondZ + MathF.Sin(a) * reach, 0.9f + 0.2f * (float)rng.NextDouble());
            }

            //And out on the rise, oaks and limes - a few near enough to the clearing to stand tall over the play
            for (int i = 0, tries = 0; i < TREES && tries < 600; tries++)
            {
                (float x, float z) = PlantSite(rng, i < 4 ? 95f : 130f, i < 4 ? 150f : OUTER);
                int m = rng.Next(WILLOW);
                float scale = 0.9f + 0.25f * (float)rng.NextDouble();
                float room = shapes[m].CrownReach * scale * 0.75f;
                if (!IsFree(config, occupied, x, z, room)) continue;
                Plant(m, x, z, scale);
                i++;
            }

            return trees;
        }

        /// <summary>
        /// <b>The reeds on the pond's bank nearer the island</b> (#1405, the owner, of a planting at the two ends of that bank
        /// alone: "more, in the middle too"): clumps of the far bank's own reed along the whole of it, no two of one width,
        /// height and count, at fixed bearings round the pond whatever the seed, each reed's place, size and turn rolled off
        /// <paramref name="seed"/> on dice of their own, so that nothing else in the planting moves (a stone of the shore
        /// rolled among them is left out, <see cref="InNearReedClump"/>). <b>Fullest and tallest at the two ends, lower and
        /// lighter in the middle, water between the clumps</b>: from behind the gun the lens looks along the water at a few
        /// degrees, so a reed reads there only where it stands across the water, and hides as much of it as it shows. One in
        /// front as tall as the ends' would stand across all of the water behind it.
        /// <c>MeadowNearReedsTests</c> holds how much of the water is still seen (about half on the settled view, 87 % with no
        /// reeds there), how much of it stands behind reeds in the middle and at the ends, that a gap is left, and that the
        /// intro's shots by the pond and its flight home keep clear of them.
        /// </summary>
        /// <param name="stand">The ground a reed stands on, the planting's own.</param>
        internal static List<ModelInstance> PlantNearReeds(MeadowSceneConfig config, int seed, Func<float, float, float> stand)
        {
            Random rng = new(seed + NEAR_REED_SEED);
            var reeds = new List<ModelInstance>();
            (float pondX, float pondZ) = MeadowPath.PondCentre(config);
            foreach ((float degrees, float width, int count, float sizeFrom, float sizeSpread) in NEAR_REED_CLUMPS)
            {
                float a = MathHelper.ToRadians(degrees);
                float shore = config.PondRadius * MeadowPath.PondOutline(a);
                for (int k = 0; k < count; k++)
                {
                    (float x, float z, float size, float yaw, float dryness, float jitter) = RollPondReed(rng, config, a, shore,
                        MathHelper.ToRadians(width), sizeFrom, sizeSpread);
                    if (MeadowCarve.OnBrookBank(x, z, config)) continue;
                    reeds.Add(Placed(x, stand(x, z) - POND_REED_SINK, z, size, yaw, dryness, jitter));
                }
            }

            return reeds;
        }

        /// <summary>Whether a stone at bearing <paramref name="a"/> round the pond would stand among the reeds of one of
        /// <see cref="NEAR_REED_CLUMPS"/>: they stand up to half the clump's width either side of its bearing, and a stone is up
        /// to 0.9 of a unit out from its own middle, on a shore some ten units from the pond's.</summary>
        internal static bool InNearReedClump(float a)
        {
            foreach ((float degrees, float width, _, _, _) in NEAR_REED_CLUMPS)
                if (MathF.Abs(MathHelper.WrapAngle(a - MathHelper.ToRadians(degrees))) < MathHelper.ToRadians(width) * 0.5f + STONE_OFF_CLUMP) return true;
            return false;
        }

        //One reed of a clump at bearing a round the pond, from the shallows to the bank: its place, size, turn, dryness and
        //jitter, drawn in the order the far bank's have always been drawn
        private static (float X, float Z, float Size, float Yaw, float Dryness, float Jitter) RollPondReed(Random rng,
            MeadowSceneConfig config, float a, float shore, float width, float sizeFrom, float sizeSpread)
        {
            (float pondX, float pondZ) = MeadowPath.PondCentre(config);
            float r = shore + (float)(rng.NextDouble() * 2.4 - 0.9);
            float b = a + ((float)rng.NextDouble() - 0.5f) * width;
            float x = pondX + MathF.Cos(b) * r, z = pondZ + MathF.Sin(b) * r;
            float size = sizeFrom + sizeSpread * (float)rng.NextDouble(), yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
            float dryness = 0.3f * (float)rng.NextDouble();
            return (x, z, size, yaw, dryness, RollJitter(rng));
        }

        /// <summary>
        /// The clumps of <see cref="PlantNearReeds"/>: the bearing round the pond's centre and how far round it the clump
        /// reaches, both in degrees (the arena stands at about 61, and from behind the gun the water runs from about -10 at its
        /// right end to about 180 at its left, the shore past 126 edge-on to that lens, a tenth of the water's width in all), how
        /// many reeds, and their size from and by how much more. The far bank's are <see cref="FAR_REED_SIZE"/> and up to
        /// <see cref="FAR_REED_SIZE_SPREAD"/> more. The gap from 35 to 55 is where the intro's pond shot stands on the bank (at 45)
        /// and looks out over the water. Moved or grown, a clump may hide more water, stand before the insects or the pond's shot,
        /// or be met by the flight home: <c>MeadowNearReedsTests</c> says which.
        /// </summary>
        internal static readonly (float Degrees, float Width, int Reeds, float SizeFrom, float SizeSpread)[] NEAR_REED_CLUMPS =
        {
            (-4f, 5f, 12, 0.9f, 0.5f), (13f, 7f, 11, 0.85f, 0.4f), (30f, 9f, 16, 0.75f, 0.35f),     //the right end
            (60f, 9f, 14, 0.55f, 0.3f), (72f, 2f, 2, 0.4f, 0.1f), (84f, 6f, 12, 0.65f, 0.25f),      //the middle, lower
            (99f, 8f, 13, 0.75f, 0.35f), (111f, 6f, 12, 0.85f, 0.35f), (126f, 5f, 6, 0.7f, 0.3f),   //the left end
            (177f, 4.6f, 8, 0.9f, 0.4f),                                                            //and the water's tip, by the willow
        };

        /// <summary>The pond's reed (the brook's too): the tuft's reach and height, and its mesh's structural seed.</summary>
        internal const float REED_RADIUS = 0.3f, REED_HEIGHT = 2.2f;
        internal const int REED_MESH_SEED = 6130;

        //A far bank's clump reaches so far round the pond (radians), its reeds this size and up to this much more; how far a
        //pond's reed is sunk; and the near clumps' dice
        private const float FAR_CLUMP_WIDTH = 0.08f, FAR_REED_SIZE = 0.9f, FAR_REED_SIZE_SPREAD = 0.9f;
        private const float POND_REED_SINK = 0.1f;
        private const int NEAR_REED_SEED = 1405;

        //How far round the pond a stone keeps from the edge of a near clump, in radians
        private const float STONE_OFF_CLUMP = 0.11f;

        /// <summary>
        /// The ground under a tree's roots (#1416): the lower of the field and the surface drawn there, so a root is under
        /// what is seen. Where the brook's and the pond's patch is (<see cref="MeadowCarve.PatchWeight"/>) the patch draws the
        /// cut field, elsewhere the camera grid (<paramref name="drawn"/>, <see cref="TerrainMirror.OnGrid"/>) draws planes
        /// between its vertices, which run under the field over a bulge.
        /// </summary>
        internal static float Underfoot(MeadowSceneConfig config, Func<float, float, float> drawn, float x, float z)
        {
            float field = TerrainMirror.Meadow(x, z, config);
            float weight = MeadowCarve.PatchWeight(x, z, config);
            return weight >= 1f ? field : MathF.Min(field, MathHelper.Lerp(drawn(x, z), field, weight));
        }

        /// <summary>
        /// The ground at a point as it is drawn there (#1454): the camera grid's planes (<paramref name="drawn"/>) and, where the
        /// brook's and the pond's patch is laid (<see cref="MeadowCarve.PatchWeight"/>), the cut field it eases onto them, a hair
        /// under the grid where it is not wholly the cut (<see cref="PATCH_SINK"/>). The patch as it is close to the lens: from
        /// farther off its cells grow (<see cref="DrawnFromAnywhere"/>). The island's bank is not in it (<see cref="IslandBerm.Drawn"/>).
        /// </summary>
        /// <param name="range">How far off the lens is, which the hair goes by.</param>
        /// <param name="water">The level of the water over the point, or <see cref="float.MinValue"/> where there is none; it may
        /// lie under the ground.</param>
        internal static float AsDrawn(MeadowSceneConfig config, Func<float, float, float> drawn, float x, float z, float range, out float water)
        {
            water = float.MinValue;
            float weight = MeadowCarve.PatchWeight(x, z, config);
            if (weight <= 0f) return drawn(x, z);
            float cut = MeadowCarve.Height(x, z, config, out water);
            return weight >= 1f ? cut : MathHelper.Lerp(drawn(x, z), cut, weight) - (1f - weight) * (PATCH_SINK + PATCH_SINK_PER_UNIT * range);
        }

        //How far under the camera grid the patch is laid where it is all grid, near and per unit of distance: Meadow.fx's own
        private const float PATCH_SINK = 0.02f, PATCH_SINK_PER_UNIT = 0.0003f;

        /// <summary>
        /// The lowest and the highest the ground is drawn at a point from anywhere the pond and the brook are looked at (#1454):
        /// <see cref="AsDrawn"/> close by and at each of <see cref="PATCH_RANGES"/>, where the patch's cells have grown, cut a bank's
        /// corner and filled its hollow. The highest is the water's level where that stands over the ground. A stone's rim held under
        /// the close one alone comes out of the bank as it is seen from play, and a stone that shows enough over the close one alone
        /// is half gone from there.
        /// </summary>
        internal static (Func<float, float, float> Lowest, Func<float, float, float> Highest) DrawnFromAnywhere(MeadowSceneConfig config,
            Func<float, float, float> drawn)
        {
            var far = new Func<float, float, float>[PATCH_RANGES.Length];
            for (int k = 0; k < far.Length; k++)
            {
                float range = PATCH_RANGES[k];
                far[k] = MeadowPatchGeometry.Drawn(config, range, (x, z) => AsDrawn(config, drawn, x, z, range, out _));
            }

            float Furthest(float x, float z, bool up)
            {
                float at = up ? CloseBy(config, drawn, x, z) : AsDrawn(config, drawn, x, z, MeadowPatchGeometry.LOD_ROWS_FROM, out _);
                if (MeadowCarve.PatchWeight(x, z, config) > 0f)
                    foreach (Func<float, float, float> from in far) at = up ? MathF.Max(at, from(x, z)) : MathF.Min(at, from(x, z));
                return at;
            }
            return ((x, z) => Furthest(x, z, false), (x, z) => Furthest(x, z, true));
        }

        //The ground or the water over it as they are drawn close by: nowhere over the highest, and asked in well under half the time
        private static float CloseBy(MeadowSceneConfig config, Func<float, float, float> drawn, float x, float z) =>
            MathF.Max(AsDrawn(config, drawn, x, z, MeadowPatchGeometry.LOD_ROWS_FROM, out float water), water);

        /// <summary>The distances the pond's and the brook's banks are seen from, in world units: the first cells grown, the lens of
        /// play at the pond's near and far side, and the coarsest the patch is drawn at. Between two of them its cells slide from the
        /// one shape into the other.</summary>
        internal static readonly float[] PATCH_RANGES = { 20f, 28f, 40f, 52f, 66f, 84f, 112f, 176f };

        /// <summary>The camera grid's surface between its vertices, on the field uncut (<see cref="TerrainMirror.KeptGrid"/>).</summary>
        internal static Func<float, float, float> OnCameraGrid(MeadowSceneConfig config) =>
            TerrainMirror.KeptGrid((x, z) => TerrainMirror.MeadowGround(x, z, config), MeadowBackdrop.MEADOW_GRID_N, MeadowBackdrop.MEADOW_EXTENT);

        /// <summary>Which of the meadow's stones one is (#1454): a boulder out on the hills, a stone on the brook's gravel margin, one on
        /// the pond's shore, or one set into the island's bank.</summary>
        internal enum StoneKind { Boulder, Brook, Pond, Bank }

        /// <summary>A stone of the planting: which of <see cref="RockMeshes"/> it is, the matrix it was planted by (level, by the height
        /// at its middle) and the one it is drawn by, seated in the ground.</summary>
        internal readonly record struct PlantedStone(StoneKind Kind, int Mesh, Matrix Planted, Matrix World);

        /// <summary>Every stone, in the order they were rolled.</summary>
        internal IReadOnlyList<PlantedStone> Stones { get; }

        /// <summary>The three rolled shapes the stones are.</summary>
        internal IReadOnlyList<RockMesh> RockMeshes { get; }

        /// <summary>What a stone of a kind shows at the least over the ground, or over the water where that stands over it, in world
        /// units (<see cref="GroundSettling.SeatStone"/>). Each is what all but one in twenty of its kind show standing level at the
        /// height of their middle.</summary>
        internal static float StoneShows(StoneKind kind) => kind switch
        {
            StoneKind.Boulder => BOULDER_SHOWS,
            StoneKind.Brook => BROOK_STONE_SHOWS,
            StoneKind.Pond => POND_STONE_SHOWS,
            _ => BANK_STONE_SHOWS,
        };

        private const float BOULDER_SHOWS = 0.55f, BROOK_STONE_SHOWS = 0.2f, POND_STONE_SHOWS = 0.22f, BANK_STONE_SHOWS = 0.25f;

        /// <summary><see cref="Underfoot"/> as a tree planted at <paramref name="world"/> sees it: the height under a point of
        /// its own frame, in that frame's units (a tree is turned about Y, moved and scaled evenly).</summary>
        internal static Func<float, float, float> RootGround(MeadowSceneConfig config, Func<float, float, float> drawn, Matrix world)
        {
            float scale = world.Right.Length();
            return (x, z) =>
            {
                Vector3 at = Vector3.Transform(new Vector3(x, 0f, z), world);
                return (Underfoot(config, drawn, at.X, at.Z) - world.M42) / scale;
            };
        }

        //The field everything stands on where the caller passes none: the desktop's, the swale and the crater cut into it
        private static Func<float, float, float> StandOn(MeadowSceneConfig config, Func<float, float, float> ground) =>
            ground ?? ((x, z) => TerrainMirror.Meadow(x, z, config));

        private static float Stand(Func<float, float, float> height, int seed, float x, float z) =>
            MathF.Max(height(x, z), IslandBerm.SurfaceY(height, seed, x, z));

        private static ModelInstance Placed(float x, float y, float z, float scale, float yaw, float dryness, float jitter, float pitch = 0f) =>
            new(Matrix.CreateScale(scale) * Matrix.CreateRotationZ(pitch) * Matrix.CreateRotationY(yaw)
                * Matrix.CreateTranslation(x, y, z),
                new Vector4(dryness, jitter, 0f, 0f));

        private static float RollJitter(Random rng) => (float)(rng.NextDouble() - 0.5) * 0.2f;

        private static (float X, float Z) PlantSite(Random rng, float inner, float outer)
        {
            float a = (float)rng.NextDouble() * MathHelper.TwoPi;
            float d = MathF.Sqrt(MathHelper.Lerp(inner * inner, outer * outer, (float)rng.NextDouble()));
            return (MathF.Cos(a) * d, MathF.Sin(a) * d);
        }

        private static bool IsFree(MeadowSceneConfig config, List<(float X, float Z, float R)> occupied, float x, float z, float r)
        {
            if (!OffPathAndWater(config, x, z, r)) return false;
            foreach ((float ox, float oz, float or) in occupied)
                if ((ox - x) * (ox - x) + (oz - z) * (oz - z) < (or + r) * (or + r)) return false;
            return true;
        }

        //How much deeper the brook's swale (#892) is cut anywhere under a base r across than under its centre: a shrub, a
        //post or a stone at the swale's edge is sunk by that, or its downhill side hangs in the air over the bank. Sunk, not
        //moved, so the planting stands where it stood before the swale: one rejected site would draw every later one anew.
        //Nothing on the Potato path (cut false), which stands on the uncut field. The pond's crater is kept off by
        //POND_CLEARANCE
        private static float Seat(MeadowSceneConfig config, bool cut, float x, float z, float r)
        {
            if (!cut || MathF.Abs(MeadowPath.BrookLateral(x, z, config)) >= r + MeadowCarve.BROOK_CARVE_HALF) return 0f;
            (float pondCentreX, float pondCentreZ) = MeadowPath.PondCentre(config);
            float Cut(float px, float pz) => TerrainMirror.MeadowGround(px, pz, config) - TerrainMirror.Meadow(px, pz, config);
            float centre = Cut(x, z), deepest = centre;
            for (int k = 0; k < 8; k++)
            {
                float px = x + MathF.Cos(k * MathHelper.PiOver4) * r, pz = z + MathF.Sin(k * MathHelper.PiOver4) * r;
                if ((px - pondCentreX) * (px - pondCentreX) + (pz - pondCentreZ) * (pz - pondCentreZ)
                    < MeadowCarve.POND_CARVE_RADIUS * MeadowCarve.POND_CARVE_RADIUS) continue;
                deepest = MathF.Max(deepest, Cut(px, pz));
            }
            return deepest - centre;
        }

        /// <summary>
        /// What of the planting a ball meets (#1344, <see cref="SceneSolids"/>): the old trees' boles up to the fork, the
        /// hay bales, the boulders and the smaller stones, the bench and the fences' spans. Left out: the crowns and the limbs, the shrubs and the
        /// hedgerows (leaves), the grass and the reeds.
        /// </summary>
        public IReadOnlyCollection<SolidBox> SolidBoxes { get; }

        /// <inheritdoc cref="SolidBoxes"/>
        public IReadOnlyCollection<SolidCylinder> SolidCylinders { get; }

        //How far under its pivot a bole's and a stone's collider is carried (the bole's mesh starts 0.6 under its own, and a stone's
        //underside is seated in the ground), and how much of its bole's radius and of its own dome a collider takes
        private const float TRUNK_FOOT = 1f, TRUNK_SOLID = 1.1f;
        private const float ROCK_FOOT = 1f, ROCK_SOLID_RADIUS = 0.75f, ROCK_SOLID_HEIGHT = 0.85f;

        //The bench as two boards in its own frame (BenchWorld), in the mesh's own units times BENCH_SCALE
        //(MeadowBenchGeometry): the seat from its front edge's top (0.47) down to the ground, as deep as from the rear feet
        //to the front ones, and the back over it up to the uprights' tops (0.92), an upright board as thick as the back's
        //rake carries its slats (from z -0.22 at the seat to -0.36 at the top), on the side away from the arena (-Z)
        private static readonly Vector3 BENCH_SEAT_CENTRE = new(0f, 0.235f * BENCH_SCALE, 0f);
        private static readonly Vector3 BENCH_SEAT_SIZE = new(MeadowBenchGeometry.LENGTH * BENCH_SCALE, 0.47f * BENCH_SCALE, 0.6f * BENCH_SCALE);
        private static readonly Vector3 BENCH_BACK_CENTRE = new(0f, 0.695f * BENCH_SCALE, -0.29f * BENCH_SCALE);
        private static readonly Vector3 BENCH_BACK_SIZE = new(MeadowBenchGeometry.LENGTH * BENCH_SCALE, 0.45f * BENCH_SCALE, 0.14f * BENCH_SCALE);

        //A fence's span as a board: from its post to the next along its own X, from the ground to over the upper rail, the
        //rails' own offset to one side (FenceMesh)
        private static readonly Vector3 FENCE_SOLID_CENTRE = new(FENCE_SPAN * 0.5f, 0.575f * FENCE_SCALE, 0.06f * FENCE_SCALE);
        private static readonly Vector3 FENCE_SOLID_SIZE = new(FENCE_SPAN + 0.1f * FENCE_SCALE, 1.15f * FENCE_SCALE, 0.175f * FENCE_SCALE);

        //A box in an instance's own frame, carried into the world: the instances here are turned and moved, never scaled.
        //Internal for the logic tests, which cannot build the planting and hold this on a frame of the same making
        internal static void AddBox(List<SolidBox> boxes, in Matrix world, Vector3 centre, Vector3 size) =>
            boxes.Add(new SolidBox(Vector3.Transform(centre, world), size, Quaternion.CreateFromRotationMatrix(world)));

        //How far past the brook's water a bank stone lies at least (#892): on its margin, just over the water; and where a reed
        //stands from, past the water's edge (in the shallows), to the top of the earth step, and its base's radius at scale 1
        private const float STONE_PAST_WATER = 0.05f;
        private const float REED_FROM_WATER = -0.15f, REED_BASE = 0.3f;

        //How far apart the slope of the ground under a foot is taken (#892), and the steepest a grass tuft is stood on: the
        //swale's bank at its mean width is about 0.6 at its middle, its earth step steeper
        private const float SLOPE_STEP = 0.25f, TUFT_SLOPE = 0.65f, TUFT_BASE = 0.35f;

        //How far from its centre a shrub's and a fence post's foot reach (#892): what each is sunk by on the swale's edge
        private const float SHRUB_SEAT = 1.5f, POST_SEAT = 0.3f;

        //=== The shrubs (#890). How far a free-standing shrub's pivot is sunk under the ground (world units, as every shrub's
        //always was), the loaves' and the fine shrubs' structural seeds, and the fine shrubs' own dice for the grass at their foot
        internal const float SHRUB_SINK = 0.3f;
        internal const int LOAF_SEED = 6100, FINE_SHRUB_SEED = 8900;
        private const int FOOT_GRASS_STREAM = 0x890;

        //The fine shrub's wood: a little greyer and lighter than the old trees' bark (the references' hawthorn and hazel stems)
        private static readonly Vector3 SHRUB_WOOD = new(0.220f, 0.230f, 0.190f);

        //The grass round a fine shrub's foot: how many tufts (4 to 6), how far out from the axis (shares of the shrub's own reach
        //at its scale) and how big against the field's tufts, and by how much more at most
        private const int FOOT_TUFTS_MIN = 4, FOOT_TUFTS_EXTRA = 2;
        private const float FOOT_TUFT_FROM = 0.02f, FOOT_TUFT_TO = 0.2f, FOOT_TUFT_SCALE = 0.7f, FOOT_TUFT_SPREAD = 0.5f;

        /// <summary>What of a shrub a draw is (#890).</summary>
        internal enum ShrubPart { Loaf, Wood, Leaves, FootGrass }

        /// <summary>Which shrubs a draw is of (#890).</summary>
        internal enum ShrubSet { All, Hedgerows, FreeStanding }

        /// <summary>
        /// The shrubs' draws, in this order (#890). The loaf of every shrub is drawn where <see cref="SceneRenderer.FineMeshes"/> is
        /// off - Low, Medium and the Potato path, the one bucket and the one place in the list they always had, so not a pixel of
        /// theirs moves - and at High and Ultra the hedgerows keep a loaf of their own while each free-standing shrub is stems,
        /// leaf clumps and the grass at its foot (<see cref="MeadowShrubMesh"/>). <c>MeadowShrubTests</c> holds that every shrub
        /// is drawn once either way.
        /// </summary>
        internal static readonly (ShrubPart Part, ShrubSet Set, bool? FineMeshes)[] SHRUB_DRAWS =
        {
            (ShrubPart.Loaf, ShrubSet.All, false),
            (ShrubPart.Loaf, ShrubSet.Hedgerows, true),
            (ShrubPart.Wood, ShrubSet.FreeStanding, true),
            (ShrubPart.Leaves, ShrubSet.FreeStanding, true),
            (ShrubPart.FootGrass, ShrubSet.FreeStanding, true),
        };

        /// <summary>
        /// How far from its axis a loaf of <paramref name="radius"/> reaches and how high over its pivot it stands (#890), off its
        /// own vertices: what the fine shrub that stands in for it is fitted to, so it fills the volume the meadow was planted by
        /// and stays inside the loaf's sphere, which is what a camera keeps out of.
        /// </summary>
        internal static (float Reach, float Top) FineShrubSize(float radius, int loafSeed) =>
            FineShrubSize(radius, radius * 0.8f, radius * 0.7f, loafSeed);

        /// <summary>
        /// The same for any <see cref="FoliageStyle.Scrub"/> loaf, by the radius, half-height and centre height it is built with: the
        /// tropical beach's scrub is a loaf of its own proportions (#753). Another <paramref name="style"/> where one is given: the
        /// savanna's bushes are lobed crowns (#1435).
        /// </summary>
        internal static (float Reach, float Top) FineShrubSize(float radius, float halfHeight, float centreY, int loafSeed, FoliageStyle? style = null)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            FoliageMesh.Generate(vertices, new List<short>(), radius, halfHeight, new Vector3(0f, centreY, 0f), loafSeed, style ?? FoliageStyle.Scrub);
            float reach = 0f, top = 0f;
            foreach (VertexPositionNormalTexture v in vertices)
            {
                reach = MathF.Max(reach, MathF.Sqrt(v.Position.X * v.Position.X + v.Position.Z * v.Position.Z));
                top = MathF.Max(top, v.Position.Y);
            }
            return (reach * FINE_REACH, top * FINE_TOP);
        }

        //The fine shrub's reach and top against its loaf's
        private const float FINE_REACH = 0.97f, FINE_TOP = 1f;

        private void AddShrubs(GraphicsDevice device, List<ScatterBucket> buckets, FoliageMesh[] loaves, MeadowShrubMesh[] fine,
            List<ModelInstance>[] planted, int[] freeCount, GrassTuftMesh[] tufts, Func<float, float, float> stand, int seed)
        {
            var free = new List<ModelInstance>[loaves.Length];
            var hedges = new List<ModelInstance>[loaves.Length];
            for (int m = 0; m < loaves.Length; m++)
            {
                free[m] = planted[m].GetRange(0, freeCount[m]);
                hedges[m] = planted[m].GetRange(freeCount[m], planted[m].Count - freeCount[m]);
            }

            //The grass round each fine shrub's stems, a few of the field's tufts standing in its shade, so the stems go into grass
            //rather than into the painted field: off dice of their own, in the free-standing shrubs' order. They cast nothing: the
            //shrub's own leaves shade them, and a shadow of theirs under it would be a second draw no one sees
            var footGrass = new List<ModelInstance>[tufts.Length];
            for (int k = 0; k < tufts.Length; k++) footGrass[k] = new List<ModelInstance>();
            Random dice = new(seed * 890 + FOOT_GRASS_STREAM);
            for (int m = 0; m < loaves.Length; m++)
                foreach (ModelInstance shrub in free[m])
                {
                    Vector3 at = shrub.World.Translation;
                    float scale = shrub.World.Right.Length();
                    float reach = fine[m].Reach * scale;
                    int count = FOOT_TUFTS_MIN + dice.Next(FOOT_TUFTS_EXTRA + 1);
                    float phase = (float)dice.NextDouble() * MathHelper.TwoPi;
                    for (int t = 0; t < count; t++)
                    {
                        float a = phase + MathHelper.TwoPi * t / count + 0.8f * ((float)dice.NextDouble() - 0.5f);
                        float d = reach * MathHelper.Lerp(FOOT_TUFT_FROM, FOOT_TUFT_TO, (float)dice.NextDouble());
                        float x = at.X + MathF.Cos(a) * d, z = at.Z + MathF.Sin(a) * d;
                        float tuftScale = FOOT_TUFT_SCALE * (1f + FOOT_TUFT_SPREAD * (float)dice.NextDouble());
                        footGrass[dice.Next(tufts.Length)].Add(new ModelInstance(
                            Matrix.CreateScale(tuftScale) * Matrix.CreateRotationY((float)dice.NextDouble() * MathHelper.TwoPi)
                                * Matrix.CreateTranslation(x, stand(x, z) - 0.05f, z),
                            new Vector4((float)dice.NextDouble() * 0.6f, ((float)dice.NextDouble() - 0.5f) * 0.2f, 0f, 0f)));
                    }
                }

            foreach ((ShrubPart part, ShrubSet set, bool? fineMeshes) in SHRUB_DRAWS)
            {
                if (part == ShrubPart.FootGrass)
                {
                    for (int k = 0; k < tufts.Length; k++)
                        if (footGrass[k].Count > 0)
                            buckets.Add(new ScatterBucket(device, tufts[k], footGrass[k], TUFT, TUFT * new Vector3(1.6f, 1.3f, 0.9f), dapple: 0.5f,
                                bark: 0f, detailOnly: true, castsShadow: false, fineMeshes: fineMeshes));
                    continue;
                }
                for (int m = 0; m < loaves.Length; m++)
                {
                    List<ModelInstance> instances = set switch
                    {
                        ShrubSet.Hedgerows => hedges[m],
                        ShrubSet.FreeStanding => free[m],
                        _ => planted[m],
                    };
                    if (instances.Count == 0) continue;
                    buckets.Add(part switch
                    {
                        //Bark, ridged less than a trunk; too thin to cast anything the leaves over it do not
                        ShrubPart.Wood => new ScatterBucket(device, fine[m].Wood, instances, SHRUB_WOOD, SHRUB_WOOD * 1.15f, dapple: 0f, bark: 0.35f,
                            detailOnly: false, castsShadow: false, fineMeshes: fineMeshes),
                        //Broad leaves (LeafStrength 2, the old trees' BroadLeafMask) in the loaf's own greens; they cast the shrub's shade
                        ShrubPart.Leaves => new ScatterBucket(device, fine[m].Leaves, instances, SHRUB, SHRUB_DRY, dapple: 0f, bark: 0f,
                            detailOnly: false, leaves: 2f, fineMeshes: fineMeshes),
                        _ => new ScatterBucket(device, loaves[m], instances, SHRUB, SHRUB_DRY, dapple: 0.6f, bark: 0f, detailOnly: false,
                            fineMeshes: fineMeshes),
                    });
                }
            }
        }

        //How far everything keeps off the pond's shore, past its own reach, and how far out of the water the willows stand
        private const float POND_CLEARANCE = 4f;
        private const float WILLOW_FROM_SHORE = 3.5f;

        //The planted oak on the knoll, at the scale it is planted at: the bench's clearance is measured against its roots
        internal const float KNOLL_OAK_SCALE = 1.15f;

        //The bench under the old tree: how far its centre stands from the trunk's axis (BENCH_OUT, world units) and how far
        //round from the direction of the arena (BENCH_ROUND, radians). The bare ground round the foot is Meadow.fx's
        //TREE_BARE, which the grass tufts keep off; the trodden patch's edge is a smoothstep from TREE_BARE -
        //TREE_BARE_EDGE to TREE_BARE + TREE_BARE_EDGE. The bench's nearest point to the trunk is the top of its back's uprights,
        //1.5 nearer than its centre at this turn, and BENCH_OUT puts it past that edge and past the oak's longest root
        //(1.3 x 1.08 x 3.2 x KNOLL_OAK_SCALE, 5.15: the figure's widest trunk radius by its widest root spread,
        //MeadowTreeMesh). It was 6 when the bench was half this size (#891) and 6.6 before its back leaned (#1022).
        internal const float BENCH_OUT = 6.7f;
        private const float BENCH_ROUND = 0.55f;
        internal const float TREE_BARE = 4.8f;
        internal const float TREE_BARE_EDGE = 0.4f;

        /// <summary>
        /// Where the bench stands, and the yaw that lays its seat along the ground and turns its face to the arena, off the
        /// knoll's centre (the oak's axis): <see cref="BENCH_OUT"/> from it, <see cref="BENCH_ROUND"/> round from the
        /// direction of the arena. One answer for the planting and for the tests that measure the bench's clearances.
        /// </summary>
        internal static (float X, float Z, float Yaw) BenchStand(float knollX, float knollZ)
        {
            float toArena = MathF.Atan2(-knollZ, -knollX);
            float side = toArena + BENCH_ROUND;
            return (knollX + MathF.Cos(side) * BENCH_OUT, knollZ + MathF.Sin(side) * BENCH_OUT, MathF.PI * 0.5f - toArena);
        }

        //How far the bench's feet are sunk into the ground, so the downhill leg does not float on the knoll's slope
        private const float BENCH_SINK = 0.05f;

        /// <summary>
        /// Where the bench's mesh goes (#893): the oak's knoll at (<paramref name="knollX"/>, <paramref name="knollZ"/>) and
        /// a bench standing on ground at <paramref name="standY"/>. One answer for the planting's instance, its figure and
        /// the tests that put the mesh's own vertices where the bench is, which have no device to plant on.
        /// </summary>
        internal static Matrix BenchWorld(float knollX, float knollZ, float standY)
        {
            (float x, float z, float yaw) = BenchStand(knollX, knollZ);
            return Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(x, standY - BENCH_SINK, z);
        }

        /// <summary>The bench as a figure (#893): the sphere round its mesh at <see cref="BenchWorld"/>.</summary>
        internal static PlantFigure BenchFigure(float knollX, float knollZ, float standY) =>
            PlantFigure.Of(MeadowBenchGeometry.Bounds(BENCH_SCALE), BenchWorld(knollX, knollZ, standY), 0f);

        //How far a foot's bottom is buried under the ground it stands on (#1022), world units: the disc of a foot a few hundredths
        //across stands on a slope, so its uphill side is under the ground by more than its centre is
        internal const float FOOT_BURY = 0.08f;

        /// <summary>
        /// Where each of the bench's four feet ends, as its height over the mesh's origin (<see cref="BenchWorld"/>'s: the ground
        /// under the bench's middle, less <see cref="BENCH_SINK"/>), in <see cref="MeadowBenchGeometry.FootSites"/>'s order
        /// (#1022). The owner: "the bench has one leg in the air and does not come out of the ground ... a person sitting on it
        /// would tip over". The knoll falls away under the front legs and the legs were as long as for level ground, so each
        /// is now as long as the ground under it asks: its bottom <see cref="FOOT_BURY"/> under the LOWEST of what is under its
        /// disc, in the exact field the planting stands on (<paramref name="standOn"/>) and in the surface the grid draws between
        /// its vertices (<paramref name="drawn"/>, <see cref="TerrainMirror.OnGrid"/>: over a hollow cell the plane it draws is
        /// under the field). The seat stays level; only the legs differ.
        /// </summary>
        internal static float[] BenchFeet(float knollX, float knollZ, Func<float, float, float> standOn, Func<float, float, float> drawn)
        {
            (float bx, float bz, float yaw) = BenchStand(knollX, knollZ);
            float originY = standOn(bx, bz) - BENCH_SINK;
            Matrix turn = Matrix.CreateRotationY(yaw);
            float radius = MeadowBenchGeometry.FootRadius(BENCH_SCALE);

            (float X, float Z)[] sites = MeadowBenchGeometry.FootSites(BENCH_SCALE);
            var feet = new float[sites.Length];
            for (int i = 0; i < sites.Length; i++)
            {
                Vector3 at = Vector3.Transform(new Vector3(sites[i].X, 0f, sites[i].Z), turn);
                float x = bx + at.X, z = bz + at.Z;
                float lowest = MathF.Min(standOn(x, z), drawn(x, z));
                for (int k = 0; k < 8; k++)
                {
                    float px = x + MathF.Cos(k * MathHelper.PiOver4) * radius, pz = z + MathF.Sin(k * MathHelper.PiOver4) * radius;
                    lowest = MathF.Min(lowest, MathF.Min(standOn(px, pz), drawn(px, pz)));
                }

                feet[i] = lowest - originY - FOOT_BURY;
            }

            return feet;
        }

        //How much bigger the bench is than a real one at one unit to a metre (#891): the fence's own factor, as the bale's
        //(BALE_SCALE), so it is set at the metre #698 set the fence at. Its 1.9 long, 0.47 high seat and 0.92 high back
        //(MeadowBenchGeometry) are a real bench (about 1.8 m long, 0.45 and 0.9 high) at one unit to a metre, and the scene's metre is two: at 1 it was
        //shorter than the knoll oak's trunk is thick (2.75 to 3.2) and the owner could hardly find it. The mesh is scaled,
        //not the instance, so BENCH_OUT stays in world units.
        private const float BENCH_SCALE = FENCE_SCALE;

        /// <summary>
        /// A park bench (#609's third round, #1022): the planks of a seat of five slats and a back of three
        /// (<see cref="MeadowBenchGeometry.Wood"/>), at the scene's metre (<see cref="BENCH_SCALE"/>), facing +Z. The cast ends
        /// they are bolted to are a mesh of their own, <see cref="BenchIronMesh"/>, in another colour.
        /// </summary>
        private static UploadedMesh BenchMesh(GraphicsDevice device)
        {
            (List<VertexPositionNormalTexture> v, List<short> idx, BoundingSphere bounds) = BenchWoodGeometry();
            return new UploadedMesh(device, v, idx, bounds);
        }

        /// <summary>The bench's cast ends (<see cref="MeadowBenchGeometry.Iron"/>): the same frame and instance as <see cref="BenchMesh"/>.</summary>
        private static UploadedMesh BenchIronMesh(GraphicsDevice device, float[] feet)
        {
            (List<VertexPositionNormalTexture> v, List<short> idx, BoundingSphere bounds) = BenchIronGeometry(feet);
            return new UploadedMesh(device, v, idx, bounds);
        }

        /// <summary>The bench's planks, with no device: <see cref="BenchMesh"/> uploads them. The sphere is the whole bench's.</summary>
        internal static (List<VertexPositionNormalTexture> Vertices, List<short> Indices, BoundingSphere Bounds) BenchWoodGeometry()
        {
            (List<VertexPositionNormalTexture> v, List<short> idx) = MeadowBenchGeometry.Wood(BENCH_SCALE);
            return (v, idx, MeadowBenchGeometry.Bounds(BENCH_SCALE));
        }

        /// <summary>The bench's cast ends, with no device: <see cref="BenchIronMesh"/> uploads them. The sphere is the whole bench's.
        /// <paramref name="feet"/> is <see cref="BenchFeet"/>'s answer, or null for level ground.</summary>
        internal static (List<VertexPositionNormalTexture> Vertices, List<short> Indices, BoundingSphere Bounds) BenchIronGeometry(float[] feet = null)
        {
            (List<VertexPositionNormalTexture> v, List<short> idx) = MeadowBenchGeometry.Iron(BENCH_SCALE, feet);

            //The sphere the culling and the sun's map read holds the legs as made: a long one on the knoll's far side is past the
            //figure's sphere (which a camera keeps clear of, and which is the bench's, not the legs')
            BoundingSphere bounds = MeadowBenchGeometry.Bounds(BENCH_SCALE);
            float farthest = 0f;
            foreach (VertexPositionNormalTexture vertex in v) farthest = MathF.Max(farthest, Vector3.Distance(vertex.Position, bounds.Center));
            return (v, idx, new BoundingSphere(bounds.Center, MathF.Max(bounds.Radius, farthest + 0.01f)));
        }

        /// <summary>
        /// The whole bench as one list, planks then iron, with its bounding sphere: what the tests measure (its length, its
        /// sphere, its nearest corner to the trunk, whether it is shut) and what a figure is taken off (<see cref="BenchFigure"/>).
        /// The two are drawn as two meshes in two colours.
        /// </summary>
        internal static (List<VertexPositionNormalTexture> Vertices, List<short> Indices, BoundingSphere Bounds) BenchGeometry()
        {
            (List<VertexPositionNormalTexture> v, List<short> idx) = MeadowBenchGeometry.Both(BENCH_SCALE);
            return (v, idx, MeadowBenchGeometry.Bounds(BENCH_SCALE));
        }

        //How much bigger the fence is than a field fence would be at this world's metre (#698). The owner: the trees are the
        //right size and the fence is not - at 1.35 a post it read as a thin line lying in the grass, shorter than a hay
        //bale beside it (1.6 across), about an eighteenth of an oak, and it had stopped being the scene's scale cue.
        //Twice, the mesh and the span together (the span is baked into the rails and steps both runs' planting points,
        //so the instance's own scale stays 1 and a rail still meets the next post), the radii with them so a taller
        //fence does not turn into spindly sticks.
        private const float FENCE_SCALE = 2f;

        //A fence segment's length, post to post, in world units
        private const float FENCE_SPAN = 3.2f * FENCE_SCALE;

        //How far a free-standing run reaches from where it starts, in world units
        private const float FENCE_RUN_LENGTH = 192f;

        //How far everything planted keeps off the footpath's centreline, past its own reach
        private const float PATH_CLEARANCE = 2.2f;

        //How far the first fence runs to the side of the footpath's centreline
        private const float FENCE_BESIDE_PATH = 2.6f;

        //How much bigger a hay bale is than one of 1.6 across (#864): the fence's own factor, so the bale is set at the
        //metre #698 set the fence at. A round bale is about 1.5 m across against a post of 1.2 to 1.5 m, so it stands
        //about as tall as the doubled fence's post beside it (3.2 across against a post of 2.7); at 1 it stood little
        //over half a post's height, the small thing beside a right-sized fence. The mesh is scaled, not the instances:
        //the groups' spacing and the clearances below are world units, and they follow it through BALE_REACH.
        private const float BALE_SCALE = FENCE_SCALE;

        //A bale's radius and half its length, in world units: the mesh's own
        internal const float BALE_RADIUS = 0.8f * BALE_SCALE, BALE_HALF_LENGTH = 0.72f * BALE_SCALE;

        //The sphere round a bale's mesh, in its own frame: centred on its axis, which lies a radius over the ground
        internal static readonly BoundingSphere BaleBounds = new(new Vector3(0f, BALE_RADIUS, 0f), 1.2f * BALE_SCALE);

        //How far a bale reaches over the ground from where it stands, whichever way it is turned: the corner of its
        //footprint at the largest instance scale (1.05). What every bale keeps clear of the path, the fences and the others
        //by. A pitched bale's downhill end leans out past it, by 0.3 on the steepest ground a bale lies on (BALE_SLOPE):
        //inside the gap of a group (0.6) and a fence's (BALE_FENCE_GAP and the post).
        internal static readonly float BALE_REACH = 1.05f * MathF.Sqrt(BALE_RADIUS * BALE_RADIUS + BALE_HALF_LENGTH * BALE_HALF_LENGTH);

        //Centre to centre in a group: two reaches and a gap, so a loose group never touches whichever way its bales are
        //turned (and pitched: the gap is twice what one leans, above)
        internal static readonly float BALE_GROUP_SPACING = 2f * BALE_REACH + 0.6f;

        //How far a bale stays off a fence, past the post's own radius
        private const float BALE_FENCE_GAP = 0.4f;

        //How deep a bale settles into the ground it lies along: a roll of a few hundred kilos flattens where it rests, and
        //a hair of depth hides a hollow it bridges. (It was 0.12 of the scale while a bale stood level on its centre's
        //ground whatever the slope, which buried the uphill end and still left the downhill one in the air, #1338.)
        internal const float BALE_SINK = 0.05f * BALE_SCALE;

        /// <summary>The steepest ground a bale is planted on (#1338), as rise over run across its own width: past it a
        /// round bale does not read as something that would stay where it is.</summary>
        internal const float BALE_SLOPE = 0.25f;

        //From what slope a bale is turned to lie down the fall line, and from what slope wholly: across a slope a round
        //bale rolls, so one seen at rest on a hillside points up and down it
        internal const float BALE_TURN_FROM = 0.08f, BALE_TURN_WHOLE = 0.2f;

        /// <summary>Whether a thing <paramref name="r"/> across stands off the footpath, the brook and the pond: the part
        /// of the planting's own clearance that is the ground's, which a test can ask without a planting.</summary>
        internal static bool OffPathAndWater(MeadowSceneConfig config, float x, float z, float r) =>
            MathF.Abs(MeadowPath.Lateral(x, z, config)) >= r + PATH_CLEARANCE
            && MathF.Abs(MeadowPath.BrookLateral(x, z, config)) >= r + config.BrookWidth
            && MeadowPath.PondShore(x, z, config) >= r + POND_CLEARANCE;

        /// <summary>
        /// The surface a thing that lies on the ground rests on (#1338): <b>the ground as it is drawn</b>. The grid's
        /// surface between its vertices and, where the swale and the crater are <paramref name="cut"/> into the grid (the
        /// desktop, where a patch of their own draws them), the field too wherever it is lower. The Potato path's ground
        /// has no cut and is its grid alone: there the field stands up to 0.6 off the 15-unit cells' planes, and a bale
        /// laid on the lower of the two was sunk by as much.
        /// </summary>
        internal static float Rest(Func<float, float, float> stand, Func<float, float, float> drawn, bool cut, float x, float z) =>
            cut ? MathF.Min(stand(x, z), drawn(x, z)) : drawn(x, z);

        /// <summary>
        /// Whether the ground at a site is one a bale could lie on: no steeper than <see cref="BALE_SLOPE"/>, and not
        /// the flank of the pond's terrace (<see cref="MeadowTerrace.OnFlank"/>). <b>Asked of the
        /// field itself</b> (<see cref="TerrainMirror.Meadow"/>) and not of the surface a path draws: a site refused on one
        /// path's grid and taken on the other's moves every bale rolled after it, so the two paths would plant two meadows
        /// from one seed. (The balls' colliders and the intro's figures are the desktop planting's: the Potato path builds
        /// neither.)
        /// </summary>
        internal static bool BaleCanLie(MeadowSceneConfig config, float x, float z) =>
            BaleSlope((px, pz) => TerrainMirror.Meadow(px, pz, config), x, z).Length() <= BALE_SLOPE
            && !MeadowTerrace.OnFlank(x, z, config);

        /// <summary>How the ground under a bale slopes (#1338): its rise a unit along x and along z, taken across the
        /// bale's own width.</summary>
        /// <param name="rest">The surface a bale lies on.</param>
        internal static Vector2 BaleSlope(Func<float, float, float> rest, float x, float z) =>
            new Vector2(rest(x + BALE_RADIUS, z) - rest(x - BALE_RADIUS, z), rest(x, z + BALE_RADIUS) - rest(x, z - BALE_RADIUS)) / (2f * BALE_RADIUS);

        /// <summary>
        /// A bale as it lies (#1338): <b>along the ground under its length</b>. Its lowest line, end to end, is laid
        /// through the ground under its two ends and settled <see cref="BALE_SINK"/> into it, so neither end is in the
        /// air and neither is buried; across its length a round thing touches a slope wherever it stands. On a slope it
        /// is turned towards the fall line (<see cref="BALE_TURN_FROM"/>). A bale used to stand level at the height of
        /// the ground under its centre, and on a slope its downhill end hung in the air.
        /// </summary>
        /// <param name="rest">The surface it lies on: the ground as it is drawn.</param>
        /// <param name="yaw">The way it was rolled to lie, which level ground keeps.</param>
        internal static Matrix BaleWorld(Func<float, float, float> rest, float x, float z, float scale, float yaw)
        {
            Vector2 slope = BaleSlope(rest, x, z);
            float turn = MathHelper.SmoothStep(0f, 1f, (slope.Length() - BALE_TURN_FROM) / (BALE_TURN_WHOLE - BALE_TURN_FROM));
            if (turn > 0f)
            {
                //The nearer of the fall line's two ways: an axis has no head
                float off = MathHelper.WrapAngle(-MathF.Atan2(slope.Y, slope.X) - yaw);
                if (off > MathHelper.PiOver2) off -= MathHelper.Pi;
                else if (off < -MathHelper.PiOver2) off += MathHelper.Pi;
                yaw += off * turn;
            }

            //The mesh lies along its own X with its lowest line through its origin: pitched about Z, that line rises towards +X
            float half = BALE_HALF_LENGTH * scale;
            float alongX = MathF.Cos(yaw) * half, alongZ = -MathF.Sin(yaw) * half;
            float back = rest(x - alongX, z - alongZ), front = rest(x + alongX, z + alongZ);

            return Matrix.CreateScale(scale) * Matrix.CreateRotationZ(MathF.Atan2(front - back, 2f * half)) * Matrix.CreateRotationY(yaw)
                * Matrix.CreateTranslation(x, (back + front) * 0.5f - BALE_SINK, z);
        }

        //The bales' own generator's offset from the planting seed
        private const int BALE_SEED = 864;

        //A fence post's radius at its foot, in world units
        private const float FENCE_POST_RADIUS = 0.10f * FENCE_SCALE;

        //The capsule a fence span is to a camera (#893): its axis half a post's height up and thick enough to reach both the
        //ground and the post's top (1.35 high in the mesh's own units, as FenceMesh builds it)
        private const float FENCE_SOLID_HEIGHT = 0.675f * FENCE_SCALE, FENCE_SOLID_RADIUS = 0.7f * FENCE_SCALE;

        /// <summary>A round bale lying on its side: a straw cylinder along X with its two dished faces, resting on the ground
        /// (<see cref="BaleGeometry"/>: the faces are made of the tube's own rings, #943).</summary>
        private static UploadedMesh BaleMesh(GraphicsDevice device)
        {
            (List<VertexPositionNormalTexture> v, List<short> idx) = BaleLists();
            return new UploadedMesh(device, v, idx, BaleBounds);
        }

        /// <summary>The bale's vertices and indices, with no device: <see cref="BaleMesh"/> uploads them.</summary>
        internal static (List<VertexPositionNormalTexture> Vertices, List<short> Indices) BaleLists() =>
            BaleGeometry.Build(BALE_RADIUS, BALE_HALF_LENGTH);

        /// <summary>How far <paramref name="at"/> is from the fence span <paramref name="from"/> to <paramref name="to"/>, over the ground.</summary>
        private static float DistanceToSpan(Vector2 at, Vector2 from, Vector2 to)
        {
            Vector2 span = to - from;
            float along = MathHelper.Clamp(Vector2.Dot(at - from, span) / span.LengthSquared(), 0f, 1f);
            return Vector2.Distance(at, from + span * along);
        }

        /// <summary>
        /// One span of post-and-rail fence along +X: a post at the origin and two rails to the next post, which is the
        /// next span's own. Weathered by the bark field, as the references' grey timber is.
        /// </summary>
        private static UploadedMesh FenceMesh(GraphicsDevice device)
        {
            (List<VertexPositionNormalTexture> v, List<short> idx, BoundingSphere bounds) = FenceGeometry();
            return new UploadedMesh(device, v, idx, bounds);
        }

        /// <summary>
        /// The fence span's vertices, indices and bounding sphere, with no device: <see cref="FenceMesh"/> uploads them. The
        /// post's foot is the one open end, buried 0.3 of <see cref="FENCE_SCALE"/> below the ground it stands on; the post's top
        /// and both ends of each rail are closed (#943: a rail's end ring reaches past the post it ends at, and an open one
        /// there is a hole under back-face culling).
        /// </summary>
        internal static (List<VertexPositionNormalTexture> Vertices, List<short> Indices, BoundingSphere Bounds) FenceGeometry()
        {
            var v = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            const float k = FENCE_SCALE;
            TubeGeometry.AddTube(v, idx, 6, new Vector3(0f, -0.3f * k, 0f), FENCE_POST_RADIUS, new Vector3(0f, 1.35f * k, 0f), 0.085f * k);
            TubeGeometry.AddCap(v, idx, 6, new Vector3(0f, 1.35f * k, 0f), 0.085f * k, Vector3.Up);
            foreach (float y in new[] { 0.55f * k, 1.05f * k })
                TubeGeometry.AddSweep(v, idx, 5,
                    new[] { new Vector3(-0.05f * k, y, 0.06f * k), new Vector3(FENCE_SPAN + 0.05f * k, y, 0.06f * k) },
                    new[] { 0.055f * k, 0.055f * k }, capStart: true, capEnd: true);
            return (v, idx, new BoundingSphere(new Vector3(FENCE_SPAN * 0.5f, 0.6f * k, 0f), FENCE_SPAN * 0.6f));
        }

        private T Own<T>(T disposable) where T : IDisposable
        {
            _owned.Add(disposable);
            return disposable;
        }

        public void Dispose()
        {
            foreach (IDisposable d in _owned) d.Dispose();
            _owned.Clear();
        }
    }
}
