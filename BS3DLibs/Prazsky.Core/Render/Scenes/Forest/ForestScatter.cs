using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The forest's scattered trees, rocks and stumps: where each one stands, planted on the terrain the
    /// <see cref="ForestSceneConfig"/> forest shader draws. A seeded generator (the same seed gives the same
    /// forest), the same clumped scatter the savanna's acacias use — most plants gather around a set of
    /// cluster centres so the forest reads as groves rather than a regular grid, with a few solitaries — and
    /// everything kept clear of the island the arena stands on.
    /// <para>
    /// The output is one instance array per object kind (two tree species, rocks, stumps, and since #462
    /// standing snags and fallen logs) <b>per mesh variant</b>, because each variant is its own instanced draw (its own mesh, and its own tint — a
    /// per-draw uniform, not per-instance). A kind with several variants is what stops the eye reading a
    /// grove as one tree stamped out fifty times: the caller builds the same species at a few sets of
    /// proportions and this hands back which instances belong to each. Every variant of a species is scattered
    /// in the one pass and only then split, so the variants mix inside each grove rather than forming groves
    /// of their own. A species' array is shared between its trunk and crown renders: both draws use the same
    /// world matrices, since the crown mesh is built sitting on the trunk's top.
    /// </para>
    /// </summary>
    public sealed class ForestScatter
    {
        /// <summary>Conifers by mesh variant. Drawn by that variant's trunk and crown renderers.</summary>
        public ModelInstance[][] Conifers { get; }

        /// <summary>Broadleaves by mesh variant. Drawn by that variant's trunk and crown renderers.</summary>
        public ModelInstance[][] Broadleaves { get; }

        /// <summary>Boulders by mesh variant.</summary>
        public ModelInstance[][] Rocks { get; }

        /// <summary>Cut stumps by mesh variant.</summary>
        public ModelInstance[][] Stumps { get; }

        /// <summary>Standing dead spruces by mesh variant (#462). Empty buckets where the config plants none.</summary>
        public ModelInstance[][] Snags { get; }

        /// <summary>Fallen logs by mesh variant (#462). Empty buckets where the config plants none.</summary>
        public ModelInstance[][] Logs { get; }

        /// <summary>
        /// The wood High and Ultra stand (#962), its snags and logs Medium too (<see cref="DeadWoodStands"/>), by mesh variant: each of the
        /// arrays above with the config's <c>FineCount</c> more of its kind after it (and the young spruces, <see cref="ForestTreeConfig.SaplingCount"/>), each variant's
        /// own instances first, so every instance a lower tier draws is drawn in the same place by this one. The very arrays
        /// above where a config plants no more (the aurora's). Planted after everything else, from the same stream, so the
        /// lower tiers' wood does not move.
        /// </summary>
        public ModelInstance[][] FineConifers { get; }
        public ModelInstance[][] FineBroadleaves { get; }
        public ModelInstance[][] FineRocks { get; }
        public ModelInstance[][] FineStumps { get; }
        public ModelInstance[][] FineSnags { get; }
        public ModelInstance[][] FineLogs { get; }

        /// <summary>A kind's instances as a tier draws them: the <c>Fine</c> arrays where <paramref name="fineMeshes"/>
        /// (<c>SceneRenderer.FineMeshes</c>), the arrays every tier draws where not. The snags and the logs go by
        /// <see cref="DeadWoodStands"/> instead.</summary>
        public ModelInstance[][] ConifersAt(bool fineMeshes) => fineMeshes ? FineConifers : Conifers;
        public ModelInstance[][] BroadleavesAt(bool fineMeshes) => fineMeshes ? FineBroadleaves : Broadleaves;
        public ModelInstance[][] RocksAt(bool fineMeshes) => fineMeshes ? FineRocks : Rocks;
        public ModelInstance[][] StumpsAt(bool fineMeshes) => fineMeshes ? FineStumps : Stumps;

        /// <summary>The snags and the logs as a tier draws them: every one of them where <paramref name="deadWood"/>
        /// (<see cref="DeadWoodStands"/>), and those planted for every tier where not.</summary>
        public ModelInstance[][] SnagsAt(bool deadWood) => deadWood ? FineSnags : Snags;
        public ModelInstance[][] LogsAt(bool deadWood) => deadWood ? FineLogs : Logs;

        /// <summary>
        /// Whether the snags and the logs a config plants past every tier's (<see cref="FineSnags"/>, <see cref="FineLogs"/>: the
        /// daytime forest's only ones) stand at a tier (#1439): from Medium, the full <c>SceneRenderer.SceneDetail</c>, where the
        /// rest of the <c>Fine</c> wood waits for High's <c>SceneRenderer.FineMeshes</c>. A snag is a thing and not a finer form of
        /// one, and things are drawn from Medium at the latest (the owner's rule, #1420, docs/game-shell/tier-inventory.md).
        /// The one place it is decided: what is drawn, what is cast into the sun's map and what a ball meets
        /// (<see cref="ForestSolids"/>) all ask it. A wood that plants no more of them (the aurora's) has the same arrays either way.
        /// </summary>
        public static bool DeadWoodStands(bool fineMeshes, float sceneDetail) => fineMeshes || sceneDetail > 0.5f;

        /// <summary>
        /// A far stand's spires as this wood's spruces, drawn on High and Ultra in place of the spires the lens comes near
        /// (#1163, <see cref="StandSpruces"/>): the aurora's, which its backdrop hands over once it has planted its stand round
        /// this planting, before any host builds a renderer of it. Null in every other wood.
        /// </summary>
        public StandSpruces Stand { get; internal set; }

        /// <summary>
        /// The young broadleaves and the hazels between this wood's trees on High and Ultra (#1221): the daytime forest's, which its
        /// backdrop plants round the wood once the lamps' poles stand in it. Null in every other wood.
        /// </summary>
        public ForestUnderstorey Understorey { get; set; }

        //No neighbouring-cell occlusion; the instanced shader still expects the vector (W=1 = fully open).
        private static readonly Vector4 NO_OCCLUSION = new(0f, 0f, 0f, 1f);

        //How far a tree may lean off vertical, in radians. Small: a leaning tree reads as a tree, a tilted
        //one reads as a felled one. Rocks take their own, much larger tumble below. The aurora's stand spruces lean
        //within it too (StandSpruces).
        internal const float TREE_LEAN = 0.075f;

        /// <summary>
        /// Where a planted tree stands: a mesh whose base sits at Y=0 at <paramref name="scale"/>, turned by
        /// <paramref name="yaw"/> about its axis (<see cref="Matrix.CreateRotationY(float)"/>'s sense), leaned over by
        /// <paramref name="lean"/> towards <paramref name="leanAzimuth"/>, its foot at (<paramref name="x"/>,
        /// <paramref name="z"/>) on <paramref name="ground"/>. The aurora's stand spruces stand by it too (<see cref="StandSpruces"/>).
        /// </summary>
        internal static Matrix PlantedWorld(float x, float ground, float z, float scale, float yaw, float lean, float leanAzimuth)
        {
            //Sunk a little below the sampled height: the floor is lumpy and the sample is one point, so
            //a base planted exactly on it floats off the downhill side of every lump. Sinking reads as
            //ground cover lapping the base; floating reads as a render bug. Leaning sinks a touch more,
            //since tipping a flat base about its centre lifts the edge it tips away from clear of the
            //ground.
            float y = ground - (0.15f + lean * 0.9f) * scale;

            //Scale, then yaw about the axis, then lean the axis over, then translate: the mesh's base
            //sits at Y=0, so translating by the terrain height plants it on the ground. The lean is a
            //rotation, so it leaves the normals correct — a non-uniform scale would not (the shader
            //transforms normals by the world matrix itself, with no inverse transpose), which is why the
            //variety in proportions comes from the caller's mesh variants rather than from stretching.
            return Matrix.CreateScale(scale)
                * Matrix.CreateRotationY(yaw)
                * Matrix.CreateFromAxisAngle(new Vector3(MathF.Cos(leanAzimuth), 0f, MathF.Sin(leanAzimuth)), lean)
                * Matrix.CreateTranslation(x, y, z);
        }

        //How far a boulder may lie tipped. A glacial erratic lies however it came to rest, and tumbling it
        //is what stops a scatter of one dome mesh reading as a field of identical mushrooms.
        private const float ROCK_TUMBLE = 0.35f;

        //A stump was cut where it grew, so it keeps a tree's modest lean.
        private const float STUMP_LEAN = 0.07f;

        //A snag leans far more than a living tree: dead roots let go, and a crooked grey trunk among straight
        //dark ones is half of what the references show a snag as. Past about 0.3 it reads as falling.
        private const float SNAG_LEAN = 0.28f;

        //A log lies on the floor. A lean this small is right on level ground alone: every log is laid along its hill after
        //it is planted (LayLogs)
        private const float LOG_LEAN = 0.05f;

        //How deep a laid log's middle is sunk at scale 1, as PlantedWorld sinks what stands upright
        private const float LOG_SUNK = 0.15f;

        //A snag's clearance is its bare trunk and stubs, far narrower than a crown; a log's is half its length,
        //which keeps two from lying through each other.
        private const float SNAG_FOOTPRINT = 1.2f;

        //The horizontal radius of a tree at scale 1, which is what two instances have to clear between them,
        //is the crown radius the meshes are built at — ForestTreeConfig.CrownRadius and ConiferCrownRadius,
        //read in the constructor. The crown is the widest part of a tree and the only part whose overlap the
        //eye catches. They were constants here (3.1 and 2.6, the daytime figures) until #462 planted a wood of
        //spires half that wide, which the constants would have spaced as though they were garden spruces.

        /// <summary>
        /// The horizontal radius of a boulder at scale 1, which is what two of them have to clear between
        /// them. A constant, as it always was: the widest of the three boulder variants is built at 1.25 of
        /// <c>Rocks.Radius</c>, and this clears it with room for the tumble.
        /// </summary>
        private const float ROCK_FOOTPRINT = 1.6f;

        /// <summary>The horizontal radius of a stump at scale 1 — the wider of its two variants, as for the boulders.</summary>
        private const float STUMP_FOOTPRINT = 1.1f;

        /// <param name="seed">Scatter seed; the same seed always gives the same forest.</param>
        /// <param name="config">The forest's scatter configuration (counts, sizes, cluster count, radii).</param>
        /// <param name="coniferVariants">How many conifer meshes the caller built; the conifers are split
        /// evenly and at random between them.</param>
        /// <param name="broadleafVariants">How many broadleaf meshes the caller built.</param>
        /// <param name="rockVariants">How many boulder meshes the caller built.</param>
        /// <param name="stumpVariants">How many stump meshes the caller built.</param>
        /// <param name="snagVariants">How many snag meshes the caller built.</param>
        /// <param name="logVariants">How many log meshes the caller built.</param>
        /// <param name="terrainHeight">The forest floor height at a world XZ point — mirrors Forest.fx's
        /// TerrainHeight (see <see cref="TerrainMirror.Forest"/>), so trees are planted on the
        /// ground the shader draws rather than floating or buried.</param>
        public ForestScatter(int seed, ForestSceneConfig config,
            int coniferVariants, int broadleafVariants, int rockVariants, int stumpVariants,
            int snagVariants, int logVariants, Func<float, float, float> terrainHeight)
        {
            ForestTreeConfig trees = config.Trees;
            ForestRockConfig rocks = config.Rocks;
            ForestStumpConfig stumps = config.Stumps;
            ForestDeadwoodConfig snags = config.Snags;
            ForestDeadwoodConfig logs = config.Logs;

            Random rng = new(seed);

            //The two species scatter separately, each around its own cluster centres, so the forest reads as
            //spruce groves and broadleaf groves rather than an even salt-and-pepper mix — which is also how a
            //real mixed wood grows.
            int coniferCount = (int)MathF.Round(trees.Count * MathHelper.Clamp(trees.ConiferFraction, 0f, 1f));

            //ONE list across both tree calls, which is the whole point of it being a parameter: the two
            //species are scattered separately (for the groves), so a per-call list would have let every
            //spruce stand inside a broadleaf and only stopped each species colliding with itself. The
            //trees are what the eye counts, so rocks and stumps are left out of it — a boulder or a stump
            //at the foot of a tree is what a wood looks like, and holding them off would push them into
            //the open, which is the worse picture.
            List<ScatterSpacing.Footprint> trunks = new(trees.Count);

            Conifers = Scatter(coniferCount, trees.MinRadius, trees.MaxRadius, trees.Clusters, trees.ClusterSpread,
                trees.MinScale, trees.MaxScale, TREE_LEAN, coniferVariants, terrainHeight, rng,
                trees.ConiferCrownRadius, trunks);
            Broadleaves = Scatter(trees.Count - coniferCount, trees.MinRadius, trees.MaxRadius, trees.Clusters, trees.ClusterSpread,
                trees.BroadleafMinScale, trees.BroadleafMaxScale, TREE_LEAN, broadleafVariants, terrainHeight, rng,
                trees.CrownRadius, trunks);

            //Their own lists: a pile of boulders in one spot reads as a pile, but a boulder inside another
            //boulder reads as a bug, and the same for stumps.
            Rocks = Scatter(rocks.Count, rocks.MinRadius, rocks.MaxRadius, rocks.Clusters, rocks.ClusterSpread,
                rocks.MinScale, rocks.MaxScale, ROCK_TUMBLE, rockVariants, terrainHeight, rng,
                ROCK_FOOTPRINT, new List<ScatterSpacing.Footprint>(rocks.Count));
            Stumps = Scatter(stumps.Count, stumps.MinRadius, stumps.MaxRadius, stumps.Clusters, stumps.ClusterSpread,
                stumps.MinScale, stumps.MaxScale, STUMP_LEAN, stumpVariants, terrainHeight, rng,
                STUMP_FOOTPRINT, new List<ScatterSpacing.Footprint>(stumps.Count));

            //The dead wood last (#462), and that order is load-bearing: the four kinds above draw from the one
            //rng stream, so anything scattered before them would re-plant the whole daytime forest. After them
            //it moves nothing that was there. The snags join the TREES' list — a dead spruce standing inside a
            //living one is the overlap the eye catches — and the logs keep their own, since a trunk lying at
            //the foot of a tree is exactly where one falls.
            Snags = Scatter(snags.Count, snags.MinRadius, snags.MaxRadius, snags.Clusters, snags.ClusterSpread,
                snags.MinScale, snags.MaxScale, SNAG_LEAN, snagVariants, terrainHeight, rng,
                SNAG_FOOTPRINT, trunks);
            var logSpace = new List<ScatterSpacing.Footprint>(logs.Count + logs.FineCount);
            Logs = Scatter(logs.Count, logs.MinRadius, logs.MaxRadius, logs.Clusters, logs.ClusterSpread,
                logs.MinScale, logs.MaxScale, LOG_LEAN, logVariants, terrainHeight, rng,
                logs.Length * 0.5f, logSpace);

            //High and Ultra's wood (#962), after every kind above and in this order, so nothing a lower tier draws moves. The
            //rocks and stumps above were spaced by lists of their own that are gone, so theirs are rebuilt from what they
            //planted. A config that plants no more of a kind hands that kind's arrays above back as they are.
            var rockSpace = Footprints(Rocks, ROCK_FOOTPRINT);
            var stumpSpace = Footprints(Stumps, STUMP_FOOTPRINT);

            float coniferShare = MathHelper.Clamp(trees.FineConiferFraction, 0f, 1f);
            int fineConifers = (int)MathF.Round(trees.FineCount * coniferShare);
            ModelInstance[][] moreConifers = Scatter(fineConifers, trees.FineMinRadius, trees.FineMaxRadius, trees.FineClusters,
                trees.ClusterSpread, trees.MinScale, trees.MaxScale, TREE_LEAN, coniferVariants, terrainHeight, rng,
                trees.ConiferCrownRadius, trunks);
            ModelInstance[][] moreBroadleaves = Scatter(trees.FineCount - fineConifers, trees.FineMinRadius, trees.FineMaxRadius,
                trees.FineClusters, trees.ClusterSpread, trees.BroadleafMinScale, trees.BroadleafMaxScale, TREE_LEAN, broadleafVariants, terrainHeight,
                rng, trees.CrownRadius, trunks);

            //The young spruces: the same meshes at a fraction of the size. Spaced by their own small crowns, among the old trees'
            //feet. The young broadleaves are not a shrunken mesh and are planted after the lamps (ForestUnderstorey, #1221)
            ModelInstance[][] saplingConifers = Scatter(trees.SaplingCount, trees.FineMinRadius, trees.FineMaxRadius, trees.FineClusters,
                trees.ClusterSpread, trees.SaplingMinScale, trees.SaplingMaxScale, TREE_LEAN, coniferVariants, terrainHeight, rng,
                trees.ConiferCrownRadius, trunks);

            FineConifers = Join(Conifers, moreConifers, saplingConifers);
            FineBroadleaves = Join(Broadleaves, moreBroadleaves);
            FineRocks = Join(Rocks, Scatter(rocks.FineCount, rocks.MinRadius, rocks.MaxRadius, rocks.Clusters, rocks.ClusterSpread,
                rocks.MinScale, rocks.MaxScale, ROCK_TUMBLE, rockVariants, terrainHeight, rng, ROCK_FOOTPRINT, rockSpace));
            FineStumps = Join(Stumps, Scatter(stumps.FineCount, stumps.MinRadius, stumps.MaxRadius, stumps.Clusters,
                stumps.ClusterSpread, stumps.MinScale, stumps.MaxScale, STUMP_LEAN, stumpVariants, terrainHeight, rng,
                STUMP_FOOTPRINT, stumpSpace));
            FineSnags = Join(Snags, Scatter(snags.FineCount, snags.MinRadius, snags.MaxRadius, snags.Clusters, snags.ClusterSpread,
                snags.MinScale, snags.MaxScale, SNAG_LEAN, snagVariants, terrainHeight, rng, SNAG_FOOTPRINT, trunks));
            FineLogs = Join(Logs, Scatter(logs.FineCount, logs.MinRadius, logs.MaxRadius, logs.Clusters, logs.ClusterSpread,
                logs.MinScale, logs.MaxScale, LOG_LEAN, logVariants, terrainHeight, rng, logs.Length * 0.5f, logSpace));
        }

        /// <summary>The kinds a planting holds, for <see cref="Fell"/>.</summary>
        internal enum Kind { Conifer, Broadleaf, Rock, Stump, Snag, Log }

        /// <summary>A kind's arrays: the ones every tier draws, and High and Ultra's (the same arrays where the config plants
        /// no more of it).</summary>
        internal (ModelInstance[][] Every, ModelInstance[][] Fine) Arrays(Kind kind) => kind switch
        {
            Kind.Conifer => (Conifers, FineConifers),
            Kind.Broadleaf => (Broadleaves, FineBroadleaves),
            Kind.Rock => (Rocks, FineRocks),
            Kind.Stump => (Stumps, FineStumps),
            Kind.Snag => (Snags, FineSnags),
            _ => (Logs, FineLogs),
        };

        /// <summary>
        /// Takes instances out of the planting, each named by its kind, its variant and its index in that variant's
        /// <c>Fine</c> array, from every tier's arrays at once (an index under a lower tier's array's length is the same
        /// instance there), so a tier change still moves nothing. The forest's lamp poles fell what stands where no spot in
        /// their reach is clear (#1166, <see cref="ForestLampLayout.Plan"/>). ⚠ Before anything else reads the planting: what
        /// was built from it before still holds the felled instances.
        /// </summary>
        internal void Fell(IEnumerable<(Kind Kind, int Variant, int Index)> felled)
        {
            var byBucket = new Dictionary<(Kind, int), HashSet<int>>();
            foreach ((Kind kind, int variant, int index) in felled)
            {
                if (!byBucket.TryGetValue((kind, variant), out HashSet<int> indices)) byBucket[(kind, variant)] = indices = new HashSet<int>();
                indices.Add(index);
            }

            foreach (((Kind kind, int variant), HashSet<int> gone) in byBucket)
            {
                (ModelInstance[][] every, ModelInstance[][] fine) = Arrays(kind);
                if (!ReferenceEquals(every, fine)) every[variant] = Without(every[variant], gone);
                fine[variant] = Without(fine[variant], gone);
            }
        }

        /// <summary>
        /// Lays every log, at whatever tier it is drawn, along the floor under it (#1439, #1445). A log is ten times as long as it is
        /// thick, and one planted by the height at its middle alone stuck out of a hill like a plank: half of the daytime forest's had
        /// an end in the air, the worst 2.65 over the floor, and 11 of the aurora's 18, the worst 2.57. Each keeps its spot, its
        /// size and its heading, and takes the slope along itself and across; then it is let down until no part of its underside is
        /// over the floor. No roll is drawn, so nothing else of the planting moves. ⚠ Before anything else reads the planting: what
        /// was built from it before (the snow heaped along a log) still lies where the log was planted.
        /// </summary>
        /// <param name="body">A variant's body at scale 1 (<see cref="DeadwoodMesh.Body"/>).</param>
        /// <param name="floor">The floor as it is drawn.</param>
        internal void LayLogs(Func<int, Slab[]> body, Func<float, float, float> floor)
        {
            for (int v = 0; v < FineLogs.Length; v++)
            {
                Slab[] log = body(v);
                for (int i = 0; i < FineLogs[v].Length; i++)
                {
                    FineLogs[v][i] = new ModelInstance(Laid(FineLogs[v][i].World, log, floor), FineLogs[v][i].Custom);

                    //A log every tier draws lies in both arrays at one index (Join): the same place in each, whichever is drawn
                    if (i < Logs[v].Length) Logs[v][i] = FineLogs[v][i];
                }
            }
        }

        private static Matrix Laid(Matrix planted, Slab[] body, Func<float, float, float> floor)
        {
            float scale = new Vector3(planted.M11, planted.M12, planted.M13).Length(), x = planted.M41, z = planted.M43;
            Vector2 along = Vector2.Normalize(new Vector2(planted.M11, planted.M13)), side = new(-along.Y, along.X);

            //The slope of the line that fits the floor under it best, and the floor's own slope across it at its middle
            const int STEPS = 8;
            float half = body[^1].OffsetX * scale, slope = 0f, weight = 0f;
            for (int i = 1; i <= STEPS; i++)
            {
                float d = half * i / STEPS;
                slope += d * (floor(x + along.X * d, z + along.Y * d) - floor(x - along.X * d, z - along.Y * d));
                weight += 2f * d * d;
            }
            slope /= weight;
            float across = (floor(x + side.X, z + side.Y) - floor(x - side.X, z - side.Y)) * 0.5f;

            Vector3 right = Vector3.Normalize(new Vector3(along.X, slope, along.Y));
            Vector3 back = Vector3.Normalize(Vector3.Cross(right, new Vector3(-slope * along.X - across * side.X, 1f, -slope * along.Y - across * side.Y)));

            Matrix world = Matrix.Identity;
            world.Right = right * scale;
            world.Up = Vector3.Cross(back, right) * scale;
            world.Backward = back * scale;
            world.Translation = new Vector3(x, floor(x, z), z);
            world.M42 -= MathF.Max(LOG_SUNK * scale, Highest(world, body, floor));
            return world;
        }

        /// <summary>How far over <paramref name="floor"/> the underside of a lying log is where it is highest; below nought, it is in
        /// the floor all along.</summary>
        internal static float Highest(Matrix log, Slab[] body, Func<float, float, float> floor)
        {
            float scale = new Vector3(log.M11, log.M12, log.M13).Length(), highest = float.NegativeInfinity;
            foreach (Slab slab in body)
            {
                Vector3 axis = Vector3.Transform(new Vector3(slab.OffsetX, (slab.Bottom + slab.Top) * 0.5f, slab.OffsetZ), log);
                highest = MathF.Max(highest, axis.Y - slab.Radius * scale - floor(axis.X, axis.Z));
            }
            return highest;
        }

        private static ModelInstance[] Without(ModelInstance[] bucket, HashSet<int> gone)
        {
            var kept = new List<ModelInstance>(bucket.Length);
            for (int i = 0; i < bucket.Length; i++)
                if (!gone.Contains(i)) kept.Add(bucket[i]);
            return kept.ToArray();
        }

        //Every instance of a planting as the footprint it was spaced by, so a later pass of the same kind keeps clear of it
        private static List<ScatterSpacing.Footprint> Footprints(ModelInstance[][] planted, float footprint)
        {
            var space = new List<ScatterSpacing.Footprint>();
            foreach (ModelInstance[] bucket in planted)
                foreach (ModelInstance instance in bucket)
                {
                    float scale = new Vector3(instance.World.M11, instance.World.M12, instance.World.M13).Length();
                    space.Add(new ScatterSpacing.Footprint(instance.World.M41, instance.World.M43, footprint * scale));
                }
            return space;
        }

        //Each variant's instances followed by the same variant's of every later planting: the arrays a lower tier draws come
        //first, so a tier change moves no instance. The first planting's own arrays where nothing was added.
        private static ModelInstance[][] Join(ModelInstance[][] first, params ModelInstance[][][] more)
        {
            bool any = false;
            foreach (ModelInstance[][] planting in more)
                foreach (ModelInstance[] bucket in planting) any |= bucket.Length > 0;
            if (!any) return first;

            var joined = new ModelInstance[first.Length][];
            for (int v = 0; v < first.Length; v++)
            {
                var all = new List<ModelInstance>(first[v]);
                foreach (ModelInstance[][] planting in more) all.AddRange(planting[v]);
                joined[v] = all.ToArray();
            }
            return joined;
        }

        //One clumped scatter of <count> instances between <minRadius> and <maxRadius> from the world origin,
        //kept clear of the island, split at random between <variants> buckets. Most instances clump around a
        //cluster centre (so the scatter reads as groves), a minority stand solo. Each is scaled within
        //<minScale>..<maxScale>, given a random yaw and a lean up to <maxLean> radians, then planted on the
        //terrain. Deterministic off the shared rng, so the order of the four Scatter calls is the only thing
        //that decides which instance lands where — splitting the trees into two species re-ordered that
        //stream, so the same seed no longer plants the rocks and stumps of the single-species forest.
        private static ModelInstance[][] Scatter(int count, float minRadius, float maxRadius,
            int clusters, float clusterSpread, float minScale, float maxScale, float maxLean,
            int variants, Func<float, float, float> terrainHeight, Random rng,
            float footprint, List<ScatterSpacing.Footprint> occupied)
        {
            if (variants < 1) throw new ArgumentOutOfRangeException(nameof(variants));

            //Cluster centres the scatter gathers around, scattered across the ring themselves.
            float[] clusterX = new float[clusters];
            float[] clusterZ = new float[clusters];
            for (int c = 0; c < clusters; c++)
            {
                float ca = (float)rng.NextDouble() * MathHelper.TwoPi;
                float cr = minRadius + (float)rng.NextDouble() * (maxRadius - minRadius);
                clusterX[c] = MathF.Cos(ca) * cr;
                clusterZ[c] = MathF.Sin(ca) * cr;
            }

            //Filled in one pass and only then cut into per-variant arrays: the buckets have to be exactly as
            //long as what they hold, since InstancedModelRenderer draws a contiguous prefix of the array it
            //is handed.
            var all = new ModelInstance[count];
            var variantOf = new int[count];
            var perVariant = new int[variants];

            for (int i = 0; i < count; i++)
            {
                float scale = minScale + (float)rng.NextDouble() * (maxScale - minScale);
                float wantRadius = footprint * scale;

                //Try a few positions and keep the roomiest. Nothing here rejects an instance outright: the
                //count is authored, and a forest that quietly plants 180 of the 240 trees it was asked for
                //would be a worse bug than the overlap this exists to stop (#108). Before this there was no
                //separation test at all — instances were placed independently, and since 82% of them clump
                //around a cluster centre with the density rising towards it, two landing on top of each
                //other was the expected case rather than bad luck.
                float x = 0f, z = 0f;
                float bestClearance = float.NegativeInfinity;

                for (int attempt = 0; attempt < ScatterSpacing.TRIES; attempt++)
                {
                    float cx, cz;
                    if (rng.NextDouble() < 0.82f) //most instances clump around a cluster centre
                    {
                        int c = rng.Next(clusters);
                        float off = (float)rng.NextDouble();
                        float d = off * off * clusterSpread; //denser towards the centre
                        float da = (float)rng.NextDouble() * MathHelper.TwoPi;
                        cx = clusterX[c] + MathF.Cos(da) * d;
                        cz = clusterZ[c] + MathF.Sin(da) * d;
                    }
                    else //the odd solitary instance, anywhere in the ring
                    {
                        float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                        float r = minRadius + (float)rng.NextDouble() * (maxRadius - minRadius);
                        cx = MathF.Cos(a) * r;
                        cz = MathF.Sin(a) * r;
                    }

                    //Keep clear of the island the arena stands on: push anything that fell inside the inner
                    //radius back out to it, rather than rejecting it (the count is what it is).
                    float dist = MathF.Sqrt(cx * cx + cz * cz);
                    if (dist < minRadius && dist > 0.01f)
                    {
                        cx *= minRadius / dist;
                        cz *= minRadius / dist;
                    }

                    float clearance = ScatterSpacing.Clearance(cx, cz, wantRadius, occupied);

                    if (clearance > bestClearance)
                    {
                        bestClearance = clearance;
                        x = cx;
                        z = cz;
                    }

                    if (clearance >= 0f) break; //room enough; no need to look further
                }

                occupied.Add(new ScatterSpacing.Footprint(x, z, wantRadius));

                float yaw = (float)rng.NextDouble() * MathHelper.TwoPi;

                //Sunk a little and leaned a little (PlantedWorld)
                float lean = maxLean * (float)rng.NextDouble();
                float leanAzimuth = (float)rng.NextDouble() * MathHelper.TwoPi;

                all[i] = new ModelInstance(PlantedWorld(x, terrainHeight(x, z), z, scale, yaw, lean, leanAzimuth), NO_OCCLUSION);
                variantOf[i] = rng.Next(variants);
                perVariant[variantOf[i]]++;
            }

            var buckets = new ModelInstance[variants][];
            for (int v = 0; v < variants; v++) buckets[v] = new ModelInstance[perVariant[v]];

            var filled = new int[variants];
            for (int i = 0; i < count; i++)
            {
                int v = variantOf[i];
                buckets[v][filled[v]++] = all[i];
            }

            return buckets;
        }
    }
}
