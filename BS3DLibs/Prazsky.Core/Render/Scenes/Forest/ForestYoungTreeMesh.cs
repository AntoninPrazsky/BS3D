using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>A young broadleaf of the forest's understorey</b> (#1221), as High and Ultra draw it. The owner: "sometimes in the middle
    /// of the conifers there is a small deciduous tree that hardly fits between them, it is so unnaturally tiny". It was a grown
    /// broadleaf at a fifth of its size: a forked bole on surface roots under a dome of clumps, every leaf shrunk with it. The
    /// references (<c>C:\Users\panrd\AI\sd\out\1221-klein</c>, <c>1221-zimage</c>, <c>1221-flux3</c>) draw a young tree as another
    /// build altogether: <b>one thin straight stem running to the top</b>, a crown that starts a quarter or a third of the way up,
    /// is widest low and ends in a point, and its leaves in <b>open flat layers</b> on the ends of thin branches, the wood's dark
    /// seen between them.
    /// <para>
    /// The stem is grown first and the branches out of it, steeper towards the top; each ends in the old trees' spray
    /// (<see cref="MeadowTreeMesh.AddSpray"/>), flattened. <b>The leaves are a grown tree's size</b> (<see cref="CARD"/>), whatever
    /// the tree's: shrunken leaves are what said "a small copy".
    /// </para>
    /// </summary>
    internal sealed class ForestYoungTreeMesh : IDisposable
    {
        /// <summary>The stem, the branches and the twigs: one material, bark.</summary>
        public IProceduralMesh Wood { get; }

        /// <summary>The broad-leaf cards (<c>Acacia.fx</c>'s leaves 2, <c>BroadLeafMask</c>), drawn <c>CullNone</c>.</summary>
        public IProceduralMesh Leaves { get; }

        /// <summary>The dark scars across a birch's white bark (<see cref="Marks"/>), or null for any other tree.</summary>
        public IProceduralMesh Scars { get; }

        /// <summary>A leaf card's side at scale 1: the grown broadleaves' (a clump's radius of about 1.3 by 0.7, less a young tree's own scale).</summary>
        internal const float CARD = 0.62f;

        //The stem: its radius at the foot against the height (the references' are a hundredth of it, a pole), how deep it goes
        //under the pivot, the sides and the rings, how far it wanders off its line, and what is left of it at the top
        private const float STEM_RADIUS = 0.0105f, STEM_TOP = 0.16f, STEM_SWAY = 0.016f;
        internal const float FOOT_DEPTH = 0.7f;
        internal const int STEM_SIDES = 8, STEM_PIECES = 11;

        //The crown: from this share of the height up, as many branches, how steeply they rise at its foot and at its top (degrees),
        //and where along a branch its leaf layer's middle is
        private const float CROWN_FROM_MIN = 0.24f, CROWN_FROM_MAX = 0.34f, CROWN_TO = 0.93f;
        private const int BRANCHES_MIN = 15, BRANCHES_EXTRA = 4, BRANCH_PIECES = 3;
        private const float RISE_LOW = 14f, RISE_HIGH = 58f, LAYER_AT = 0.72f, BRANCH_TO = 0.5f;

        //A layer of leaves: its radius against its branch, how flat it lies, and how open it is (the old trees' clumps are covered
        //1.5 times over, and round)
        private const float LAYER_RADIUS = 0.44f, LAYER_FLAT = 0.42f, LAYER_COVER = 1.5f;
        private const int TWIGS_MIN = 3, TWIGS_MAX = 5;

        //A branch's radius against its stem's where it leaves it, and a twig's radius against the height: thinner than the thinnest
        //branch's end, so a twig's first ring stays inside the wood
        private const float BRANCH_FROM = 0.5f, BRANCH_END = 0.5f, TWIG_RADIUS = 0.0007f;

        //A birch's scars: how many, from where to where up the stem, how tall a one is (at scale 1), how many of the stem's facets it
        //goes round, and how far it stands off the bark, for the depth buffer
        private const int SCARS = 24, SCAR_FACETS_MIN = 3, SCAR_FACETS_MAX = 6;
        private const float SCARS_FROM = 0.02f, SCARS_TO = 0.75f, SCAR_MIN = 0.05f, SCAR_MAX = 0.24f, SCAR_LIFT = 0.012f;

        public ForestYoungTreeMesh(GraphicsDevice device, float height, float reach, int seed, bool birch = false) : this(device, Build(height, reach, seed))
        {
            if (!birch) return;
            (List<VertexPositionNormalTexture> vertices, List<short> indices) = Marks(height, reach, seed);
            Scars = new UploadedMesh(device, vertices, indices, new BoundingSphere(new Vector3(0f, height * 0.5f, 0f), height * 0.6f));
        }

        /// <summary>
        /// The dark scars of a birch's bark as lists: lens-shaped patches lying across the stem of the very tree <see cref="Build"/> grows from
        /// these arguments, each round a few of its facets and drawn out to a point at both ends. ⚠ Without them the white stem is a plastic
        /// pole: every reference's birch is told by them.
        /// </summary>
        internal static (List<VertexPositionNormalTexture> Vertices, List<short> Indices) Marks(float height, float reach, int seed)
        {
            MeadowShrubGeometry tree = Build(height, reach, seed);
            Vector3[] stem = tree.Stems[0];
            var vertices = new List<VertexPositionNormalTexture>();
            var indices = new List<short>();
            var rng = new Random(seed * 17 + 3);
            float Roll(float from, float to) => MathHelper.Lerp(from, to, (float)rng.NextDouble());

            for (int i = 0; i < SCARS; i++)
            {
                float y = height * MathHelper.Lerp(SCARS_FROM, SCARS_TO, (i + Roll(0f, 1f)) / SCARS);
                int piece = 1;
                while (piece < stem.Length - 2 && stem[piece + 1].Y < y) piece++;
                //All of it on that one piece of the stem: past a ring the bark turns from under it
                y = MathHelper.Clamp(y, stem[piece].Y + SCAR_MAX, stem[piece + 1].Y - SCAR_MAX);

                //On the stem's own edge between its two rings (it is the first thing Build sweeps): a ring is turned with the stem's
                //bend, and a scar laid on a circle round the middle went under the bark
                VertexPositionNormalTexture Bark(float at, int side, Vector2 uv)
                {
                    VertexPositionNormalTexture low = tree.WoodVertices[piece * (STEM_SIDES + 1) + side % STEM_SIDES];
                    VertexPositionNormalTexture high = tree.WoodVertices[(piece + 1) * (STEM_SIDES + 1) + side % STEM_SIDES];
                    float share = (at - low.Position.Y) / (high.Position.Y - low.Position.Y);
                    Vector3 outward = Vector3.Normalize(Vector3.Lerp(low.Normal, high.Normal, share));
                    return new(Vector3.Lerp(low.Position, high.Position, share) + outward * SCAR_LIFT, outward, uv);
                }

                int facets = SCAR_FACETS_MIN + rng.Next(SCAR_FACETS_MAX - SCAR_FACETS_MIN + 1), first = rng.Next(STEM_SIDES), from = vertices.Count;
                float half = 0.5f * Roll(SCAR_MIN, SCAR_MAX), tilt = Roll(-0.02f, 0.02f);
                for (int k = 0; k <= facets; k++)
                {
                    float tall = half * MathF.Sin(MathHelper.Pi * k / facets), middle = y + tilt * k;
                    vertices.Add(Bark(middle + tall, first + k, new Vector2(k / (float)facets, 0f)));
                    vertices.Add(Bark(middle - tall, first + k, new Vector2(k / (float)facets, 1f)));
                }

                for (int k = 0; k < facets; k++)
                {
                    short a = (short)(from + 2 * k), b = (short)(a + 1), c = (short)(a + 2), d = (short)(a + 3);
                    if (k > 0) { indices.Add(a); indices.Add(c); indices.Add(b); }
                    if (k < facets - 1) { indices.Add(b); indices.Add(c); indices.Add(d); }
                }
            }

            return (vertices, indices);
        }

        //The stem's radius at one of its rings
        private static float StemRadius(float height, Vector3[] stem, int ring) => ring switch
        {
            0 => height * STEM_RADIUS * 1.7f,
            1 => height * STEM_RADIUS * 1.4f,
            _ => height * STEM_RADIUS * MathHelper.Lerp(1f, STEM_TOP, MathF.Pow(MathHelper.Clamp(stem[ring].Y / height, 0f, 1f), 0.85f)),
        };

        private ForestYoungTreeMesh(GraphicsDevice device, MeadowShrubGeometry g)
        {
            Wood = new UploadedMesh(device, g.WoodVertices, g.WoodIndices, g.Bounds);
            var leafIndices = new List<short>(g.LeafIndices.Count);
            foreach (int index in g.LeafIndices) leafIndices.Add((short)index);
            Leaves = new UploadedMesh(device, g.LeafVertices, leafIndices, g.Bounds);
        }

        /// <summary>How wide the crown is at <paramref name="up"/> of its own height (0 its lowest branch, 1 its top) against its widest:
        /// full a third of the way up and coming to a point, as a young tree's does while its leader outruns its branches.</summary>
        private static float Outline(float up) => up < 0.3f ? MathHelper.Lerp(0.75f, 1f, up / 0.3f) : MathHelper.Lerp(1f, 0.22f, MathF.Pow((up - 0.3f) / 0.7f, 1.15f));

        /// <summary>The tree as lists, with no device: what the constructor uploads and what a test reads. <paramref name="height"/> tall over its
        /// pivot and <paramref name="reach"/> wide from its axis, both give or take its own rolls.</summary>
        internal static MeadowShrubGeometry Build(float height, float reach, int seed)
        {
            var g = new MeadowShrubGeometry();
            var rng = new Random(seed);
            float Roll(float from, float to) => MathHelper.Lerp(from, to, (float)rng.NextDouble());

            //--- The stem: a pole that wanders a little, once each way
            float bearing = Roll(0f, MathHelper.TwoPi), second = bearing + Roll(1.2f, 2.4f), sway = height * STEM_SWAY;
            Vector3 bendA = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing)), bendB = new(MathF.Cos(second), 0f, MathF.Sin(second));
            Vector3 StemAt(float share) => new Vector3(0f, height * share, 0f)
                + bendA * (sway * MathF.Sin(MathHelper.Pi * MathHelper.Clamp(share, 0f, 1f)))
                + bendB * (0.6f * sway * MathF.Sin(MathHelper.TwoPi * MathHelper.Clamp(share, 0f, 1f)));
            float foot = height * STEM_RADIUS;
            float StemRadiusAt(float share) => foot * MathHelper.Lerp(1f, STEM_TOP, MathF.Pow(MathHelper.Clamp(share, 0f, 1f), 0.85f));

            const float STEM_END = 0.95f;
            var stem = new Vector3[STEM_PIECES + 1];
            var stemRadii = new float[STEM_PIECES + 1];
            stem[0] = new Vector3(0f, -FOOT_DEPTH, 0f);
            stem[1] = StemAt(0.004f);
            for (int k = 2; k <= STEM_PIECES; k++)
            {
                float share = STEM_END * MathF.Pow((k - 1) / (STEM_PIECES - 1f), 1.15f);
                stem[k] = StemAt(share);
            }
            for (int k = 0; k <= STEM_PIECES; k++) stemRadii[k] = StemRadius(height, stem, k);
            TubeGeometry.AddSweep(g.WoodVertices, g.WoodIndices, STEM_SIDES, stem, stemRadii, capStart: true, capEnd: true);
            g.Stems.Add(stem);

            float twig = height * TWIG_RADIUS;
            void Layer(Vector3 from, Vector3 back, Vector3 centre, Vector3 axis, float radius, float flat) =>
                MeadowTreeMesh.AddSpray(g.WoodVertices, g.WoodIndices, g.LeafVertices, g.LeafIndices, from, back, centre, axis, radius, radius * flat,
                    inner: false, twig, rng, LAYER_COVER, CARD / radius, TWIGS_MIN, TWIGS_MAX);

            //--- The branches, round the stem on the golden angle, each on out into its layer
            float crownFrom = Roll(CROWN_FROM_MIN, CROWN_FROM_MAX);
            int branches = BRANCHES_MIN + rng.Next(BRANCHES_EXTRA + 1);
            float golden = MathF.PI * (3f - MathF.Sqrt(5f)), spin = Roll(0f, MathHelper.TwoPi);
            for (int i = 0; i < branches; i++)
            {
                float up = (i + Roll(0.2f, 0.8f)) / branches;
                float share = MathHelper.Lerp(crownFrom, CROWN_TO, up);
                float turn = spin + golden * i + Roll(-0.3f, 0.3f);
                float length = reach * Outline(up) * Roll(0.72f, 1.02f);
                float rise = MathHelper.ToRadians(MathHelper.Lerp(RISE_LOW, RISE_HIGH, up) + Roll(-8f, 8f));
                Vector3 outward = new(MathF.Cos(turn), 0f, MathF.Sin(turn));
                Vector3 from = StemAt(share);

                //Out of the stem's middle at the branch's own rise, easing over towards the level: the layer lies flatter than the branch
                Vector3 At(float s) => from + outward * (length * MathF.Cos(rise) * s) + Vector3.Up * (length * MathF.Sin(rise) * (s - 0.3f * s * s));
                var points = new Vector3[BRANCH_PIECES + 1];
                var radii = new float[BRANCH_PIECES + 1];
                float root = MathF.Max(StemRadiusAt(share) * BRANCH_FROM, twig * 3f);
                for (int k = 0; k <= BRANCH_PIECES; k++)
                {
                    float s = BRANCH_TO * k / BRANCH_PIECES;
                    points[k] = At(s);
                    radii[k] = root * MathHelper.Lerp(1f, BRANCH_END, k / (float)BRANCH_PIECES);
                }
                TubeGeometry.AddSweep(g.WoodVertices, g.WoodIndices, 5, points, radii, capStart: true, capEnd: true);
                g.Branches.Add((from, StemRadiusAt(share)));
                g.SprayBases.Add(points[BRANCH_PIECES]);

                float radius = MathF.Max(length * LAYER_RADIUS, 0.4f);
                Layer(points[BRANCH_PIECES], Vector3.Normalize(points[BRANCH_PIECES - 1] - points[BRANCH_PIECES]), At(LAYER_AT), from, radius, LAYER_FLAT);
            }

            //--- And the leader, its leaves standing up round it
            Vector3 tip = stem[STEM_PIECES];
            float crest = MathF.Max(reach * 0.2f, 0.42f);
            g.SprayBases.Add(tip);
            Layer(tip, Vector3.Normalize(stem[STEM_PIECES - 1] - tip), tip + Vector3.Up * (height * (1f - STEM_END) * 0.5f), tip - Vector3.Up, crest, 1.3f);

            g.TwigRadius = twig;
            g.FootRadius = foot;
            foreach (VertexPositionNormalTexture v in g.LeafVertices)
                g.Reach = MathF.Max(g.Reach, new Vector2(v.Position.X, v.Position.Z).Length());

            Vector3 middle = new(0f, height * 0.5f, 0f);
            float sphere = 0f;
            foreach (List<VertexPositionNormalTexture> list in new[] { g.WoodVertices, g.LeafVertices })
                foreach (VertexPositionNormalTexture v in list) sphere = MathF.Max(sphere, Vector3.Distance(v.Position, middle));
            g.Bounds = new BoundingSphere(middle, sphere);
            return g;
        }

        public void Dispose()
        {
            (Wood as IDisposable)?.Dispose();
            (Leaves as IDisposable)?.Dispose();
            (Scars as IDisposable)?.Dispose();
        }
    }
}
