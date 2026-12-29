using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// What one pass of <see cref="ForestScatterRenderer"/> draws (#1099, #1120, #1163), device-free so a test reaches the whole
    /// rule: of every kind the tier draws, the instances whose bounds meet the pass's frustum
    /// (<see cref="ForestScatterRenderer.Meets"/>), and on High and Ultra the spruces among them split by the crown they wear,
    /// which their distance from this frame's lens says (<see cref="ForestScatterRenderer.NearCrownShare"/>). The camera's pass
    /// takes the spruces of a far stand's spires the lens is within the swap of among them (<see cref="ForestScatter.Stand"/>,
    /// <see cref="StandSpruces.SpruceShare"/>). Nothing carries from one frame to the next. The stand's spruces cast nothing, as
    /// the spires they stand in for never did: a shadow thrown from two hundred units off would sweep in across the snow each
    /// time the swap reached its tree.
    /// <para>
    /// <b>No swap is a cut</b> (#1282). The owner, of the aurora's chapter intro on Ultra: the trees' detail switching as the
    /// camera flies reads as a graphics bug. So over a band of distance a tree is drawn as both things it can be, each cut by
    /// the complement of the other's dither (<see cref="ModelInstance.Dissolve"/>): the near crown and the far one
    /// (<see cref="NearFading"/>, <see cref="FarFading"/>), and a stand's spruce and the spire it replaces, which the backdrop
    /// draws (<see cref="FadingTrunks"/> has its wood). Outside the band it is one of them whole, and drawn as it always was.
    /// </para>
    /// <para>
    /// <b>The sun's pass splits them by the same distance, seen or not</b>, so a shadow crosses with its tree and the dither
    /// thins in the map as it does on screen. ⚠ A tree the camera did not see cast the far crown until #1282, so that no shadow
    /// thrown from off the screen changed as the lens moved: the trees beside the flight changed their shadows the frame they
    /// left the picture, and the bands of shade across the snow in front of the lens jumped. Those jumps were the largest of
    /// the flight, several times what any crown's was.
    /// </para>
    /// <para>
    /// Allocation-free: the arrays a pass fills are made here once, each as long as that variant's largest planting (its
    /// <c>Fine</c> one, which starts with the one every tier draws) and the most of the stand's spruces of that variant one
    /// lens can take (<see cref="StandSpruces.MostTaken"/>), and a pass fills them and draws them before the next one fills
    /// them again (each draw uploads what it is handed there and then, into an instance buffer as long as the array).
    /// </para>
    /// </summary>
    internal sealed class ForestPasses
    {
        private readonly ForestScatter _scatter;

        //Each variant's whole tree at scale 1 (trunk and every crown it can wear), the sphere a pass culls an instance by
        private readonly BoundingSphere[] _coniferBounds, _broadleafBounds, _rockBounds, _stumpBounds, _snagBounds, _logBounds;

        //The frustum a pass culls by: the camera's, or the sun's map's box. One instance, its matrix set per pass
        private readonly BoundingFrustum _frustum = new(Matrix.Identity);

        /// <summary>This pass's spruces seen (their trunks and stems, and on Low and Medium their lathe crowns), less
        /// <see cref="FadingTrunks"/>.</summary>
        public readonly Culled Conifers;

        /// <summary>On High and Ultra, the spruces seen that wear one crown whole: the near one, and the far one.</summary>
        public readonly Culled NearConifers, FarConifers;

        /// <summary>
        /// On High and Ultra, the spruces seen that are between the two (#1282): the near crown arriving (a negative
        /// <see cref="ModelInstance.Dissolve"/>) and the far one going (a positive one). In <see cref="FarFading"/> there is
        /// also the far crown of a stand's spruce arriving over its spire. Drawn through the dithered programs.
        /// </summary>
        public readonly Culled NearFading, FarFading;

        /// <summary>The trunks and stems of the stand's spruces arriving over their spires (#1282): a spruce between its two
        /// crowns has one trunk, whole, in <see cref="Conifers"/>.</summary>
        public readonly Culled FadingTrunks;

        /// <summary>Every other kind seen.</summary>
        public readonly Culled Broadleaves, Rocks, Stumps, Snags, Logs;

        public ForestPasses(ForestScatter scatter, BoundingSphere[] coniferBounds, BoundingSphere[] broadleafBounds,
            BoundingSphere[] rockBounds, BoundingSphere[] stumpBounds, BoundingSphere[] snagBounds, BoundingSphere[] logBounds)
        {
            _scatter = scatter;
            _coniferBounds = coniferBounds;
            _broadleafBounds = broadleafBounds;
            _rockBounds = rockBounds;
            _stumpBounds = stumpBounds;
            _snagBounds = snagBounds;
            _logBounds = logBounds;
            //Room for the stand's spruces after the planting's: the most of each variant's one lens can take
            int[] stand = scatter.Stand?.MostTaken;
            Conifers = new Culled(scatter.FineConifers, stand);
            NearConifers = new Culled(scatter.FineConifers, stand);
            FarConifers = new Culled(scatter.FineConifers, stand);
            NearFading = new Culled(scatter.FineConifers, stand);
            FarFading = new Culled(scatter.FineConifers, stand);
            FadingTrunks = new Culled(scatter.FineConifers, stand);
            Broadleaves = new Culled(scatter.FineBroadleaves);
            Rocks = new Culled(scatter.FineRocks);
            Stumps = new Culled(scatter.FineStumps);
            Snags = new Culled(scatter.FineSnags);
            Logs = new Culled(scatter.FineLogs);
        }

        /// <summary>
        /// The camera's pass: takes of every kind the tier draws (<paramref name="fineMeshes"/>, and for the snags and the logs
        /// <paramref name="deadWood"/>) those whose bounds meet
        /// <paramref name="viewProjection"/>'s frustum, on High and Ultra with the stand's spruces <paramref name="lens"/> is
        /// within the swap of (<see cref="StandSpruces.SwapRadiusFor"/>), splits the spruces among them by the crown their
        /// distance from <paramref name="lens"/> gives them, and sorts each variant's spruces and broadleaves nearest the lens
        /// first (<see cref="Culled.SortFrom"/>). A tree outside the frustum puts nothing on the screen, so the cull is exact.
        /// </summary>
        /// <param name="viewProjection">The camera's view times its projection.</param>
        /// <param name="lens">This frame's camera position.</param>
        /// <param name="fineMeshes">The caller's <c>SceneRenderer.FineMeshes</c>: which planting and which spruce crowns.</param>
        /// <param name="deadWood">Whether the snags and the logs stand at this tier (<see cref="ForestScatter.DeadWoodStands"/>).</param>
        public void CameraPass(in Matrix viewProjection, Vector3 lens, bool fineMeshes, bool deadWood)
        {
            _frustum.Matrix = viewProjection;
            Select(fineMeshes, deadWood, lens, camera: true);

            Conifers.SortFrom(lens);
            NearConifers.SortFrom(lens);
            FarConifers.SortFrom(lens);
            NearFading.SortFrom(lens);
            FarFading.SortFrom(lens);
            FadingTrunks.SortFrom(lens);
            Broadleaves.SortFrom(lens);
        }

        /// <summary>
        /// The sun's pass, run before the camera's of the same frame: takes of every kind the tier draws those whose bounds
        /// meet <paramref name="sunViewProjection"/>'s box (a tree outside it writes no texel, so the cull is exact), in the
        /// planting's order and without the stand's spruces, and on High and Ultra splits the spruces among them as the
        /// camera's pass will, so each casts the crown it is drawn in, and both where it is between them.
        /// </summary>
        /// <param name="sunViewProjection">The sun's map's view times its projection: its box is the frustum.</param>
        /// <param name="lens">This frame's camera position.</param>
        /// <param name="fineMeshes">The caller's <c>SceneRenderer.FineMeshes</c>: which planting and which spruce crowns.</param>
        /// <param name="deadWood">Whether the snags and the logs stand at this tier, as <see cref="CameraPass"/> is told, or one is
        /// drawn without its shadow.</param>
        public void SunPass(in Matrix sunViewProjection, Vector3 lens, bool fineMeshes, bool deadWood)
        {
            _frustum.Matrix = sunViewProjection;
            Select(fineMeshes, deadWood, lens, camera: false);
        }

        private void Select(bool fineMeshes, bool deadWood, Vector3 lens, bool camera)
        {
            ModelInstance[][] conifers = _scatter.ConifersAt(fineMeshes);
            StandSpruces stand = _scatter.Stand;
            bool swaps = camera && stand != null && stand.SwapRadiusFor(fineMeshes) > 0f && stand.Reaches(lens);
            for (int v = 0; v < conifers.Length; v++)
            {
                ModelInstance[] seen = Conifers.Items[v], near = NearConifers.Items[v], far = FarConifers.Items[v];
                ModelInstance[] arriving = NearFading.Items[v], going = FarFading.Items[v], trunks = FadingTrunks.Items[v];
                int n = 0, nn = 0, nf = 0, na = 0, ng = 0, nt = 0;
                BoundingSphere bounds = _coniferBounds[v];

                ModelInstance[] bucket = conifers[v];
                for (int i = 0; i < bucket.Length; i++)
                {
                    if (!ForestScatterRenderer.Meets(_frustum, bounds, bucket[i].World)) continue;
                    seen[n++] = bucket[i];
                    if (!fineMeshes) continue;

                    float share = ForestScatterRenderer.NearCrownShare(bucket[i].World.Translation, lens);
                    if (share >= 1f) near[nn++] = bucket[i];
                    else if (share <= 0f) far[nf++] = bucket[i];
                    else
                    {
                        arriving[na++] = Dithered(bucket[i], -share);
                        going[ng++] = Dithered(bucket[i], share);
                    }
                }

                //The far stand's spires the lens is within the swap of, as spruces (#1163): the backdrop draws none of them, and
                //those it is crossing the swap with it draws going as these arrive (#1282). Where they arrive they are further
                //off than any near crown (StandSpruces.FADE_WIDTH), so there they wear the far one
                if (swaps)
                {
                    ModelInstance[] spruces = stand.Spruces[v];
                    Vector2[] feet = stand.Feet[v];
                    float radius = stand.SwapRadius;
                    for (int i = 0; i < spruces.Length; i++)
                    {
                        float stands = StandSpruces.SpruceShare(feet[i].X, feet[i].Y, lens, radius);
                        if (stands <= 0f) continue;
                        if (!ForestScatterRenderer.Meets(_frustum, bounds, spruces[i].World)) continue;
                        if (stands < 1f)
                        {
                            trunks[nt++] = going[ng++] = Dithered(spruces[i], -stands);
                            continue;
                        }

                        seen[n++] = spruces[i];
                        float share = ForestScatterRenderer.NearCrownShare(spruces[i].World.Translation, lens);
                        if (share >= 1f) near[nn++] = spruces[i];
                        else if (share <= 0f) far[nf++] = spruces[i];
                        else
                        {
                            arriving[na++] = Dithered(spruces[i], -share);
                            going[ng++] = Dithered(spruces[i], share);
                        }
                    }
                }

                Conifers.Counts[v] = n;
                NearConifers.Counts[v] = nn;
                FarConifers.Counts[v] = nf;
                NearFading.Counts[v] = na;
                FarFading.Counts[v] = ng;
                FadingTrunks.Counts[v] = nt;
            }

            SelectKind(_scatter.BroadleavesAt(fineMeshes), _broadleafBounds, Broadleaves);
            SelectKind(_scatter.RocksAt(fineMeshes), _rockBounds, Rocks);
            SelectKind(_scatter.StumpsAt(fineMeshes), _stumpBounds, Stumps);
            SelectKind(_scatter.SnagsAt(deadWood), _snagBounds, Snags);
            SelectKind(_scatter.LogsAt(deadWood), _logBounds, Logs);
        }

        private static ModelInstance Dithered(ModelInstance instance, float dissolve)
        {
            instance.Dissolve = dissolve;
            return instance;
        }

        private void SelectKind(ModelInstance[][] planted, BoundingSphere[] bounds, Culled into)
        {
            for (int v = 0; v < planted.Length; v++)
            {
                ModelInstance[] bucket = planted[v], seen = into.Items[v];
                int n = 0;
                for (int i = 0; i < bucket.Length; i++)
                    if (ForestScatterRenderer.Meets(_frustum, bounds[v], bucket[i].World)) seen[n++] = bucket[i];
                into.Counts[v] = n;
            }
        }

        /// <summary>
        /// The instances of one kind a pass draws, per mesh variant: the first <see cref="Counts"/> of each of
        /// <see cref="Items"/>, written by <see cref="CameraPass"/> and <see cref="SunPass"/> and drawn by the renderer's
        /// <c>DrawCulled</c> and <c>CastCulled</c>.
        /// </summary>
        internal sealed class Culled
        {
            public readonly ModelInstance[][] Items;
            public readonly int[] Counts;

            //Each instance's distance from the lens, squared, the sort's keys
            private readonly float[] _keys;

            /// <summary>Room for each variant's <paramref name="largest"/> planting and, where given, <paramref name="more"/> of it.</summary>
            public Culled(ModelInstance[][] largest, int[] more = null)
            {
                Items = new ModelInstance[largest.Length][];
                Counts = new int[largest.Length];
                int longest = 0;
                for (int v = 0; v < largest.Length; v++)
                {
                    int length = largest[v].Length + (more != null ? more[v] : 0);
                    Items[v] = new ModelInstance[length];
                    longest = Math.Max(longest, length);
                }
                _keys = new float[longest];
            }

            /// <summary>
            /// Each variant's instances nearest <paramref name="lens"/> first (#1099), so a near tree's depth is written before the
            /// trees it hides are drawn and the GPU turns their pixels away before shading them. Allocation-free.
            /// </summary>
            public void SortFrom(Vector3 lens)
            {
                for (int v = 0; v < Items.Length; v++)
                {
                    int n = Counts[v];
                    if (n < 2) continue;
                    ModelInstance[] items = Items[v];
                    for (int i = 0; i < n; i++) _keys[i] = Vector3.DistanceSquared(items[i].World.Translation, lens);
                    Array.Sort(_keys, items, 0, n);
                }
            }
        }
    }
}
