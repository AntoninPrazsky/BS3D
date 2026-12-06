using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The whorls of one spruce crown as <see cref="TreeMesh"/> rolled them for its lathe: each tier's skirt edge (its
    /// radius and the height it droops to), the crown's span and the lathe's wobble. What High and Ultra's crown
    /// (<see cref="SpruceCrownGeometry"/>, #733) lays its boughs out by, so the two crowns of one variant are one tree:
    /// the same height, the same width at every height and the same lean of the wobble, where one is a stack of skirts and
    /// the other a stand of boughs.
    /// </summary>
    public sealed class SpruceWhorlPlan
    {
        /// <summary>The crown's authored radius (the widest skirt before its jitter) and height.</summary>
        public float Radius { get; }
        public float Height { get; }

        /// <summary>Where the crown starts: the trunk's top.</summary>
        public float BaseY { get; }

        /// <summary>
        /// The trunk's radius at its top, where the bark stops under the crown: what the boughs' stem
        /// (<see cref="SpruceCrownGeometry.StemRadius"/>, #960) starts from at <see cref="BaseY"/> and tapers up from.
        /// </summary>
        public float StemRadius { get; }

        /// <summary>The lathe's wobble phase and peak amplitude (<see cref="LatheMesh.Irregularity"/>).</summary>
        public float Phase { get; }
        public float WobbleAmplitude { get; }

        /// <summary>How uneven the whorls are (<see cref="ForestTreeConfig.ConiferRaggedness"/>).</summary>
        public float Raggedness { get; }

        /// <summary>Each tier's skirt edge, top tier first: its radius and the height it droops to.</summary>
        public IReadOnlyList<float> SkirtRadii { get; }
        public IReadOnlyList<float> SkirtHeights { get; }

        /// <summary>The crown's tip.</summary>
        public float Top => BaseY + Height;

        /// <summary>
        /// The farthest the lathe reaches from the axis: its widest skirt and the wobble's peak. The boughs reach no further,
        /// so a host keeping a camera out of the tree by the lathe's figures keeps it out of either crown.
        /// </summary>
        public float Reach { get; }

        public SpruceWhorlPlan(float radius, float height, float baseY, float stemRadius, float phase, float wobbleAmplitude,
            float raggedness, float[] skirtRadii, float[] skirtHeights)
        {
            Radius = radius;
            Height = height;
            BaseY = baseY;
            StemRadius = stemRadius;
            Phase = phase;
            WobbleAmplitude = wobbleAmplitude;
            Raggedness = raggedness;
            SkirtRadii = skirtRadii;
            SkirtHeights = skirtHeights;

            float widest = 0f;
            foreach (float r in skirtRadii) widest = MathF.Max(widest, r);
            Reach = widest + wobbleAmplitude;
        }

        /// <summary>
        /// The crown's outline at a height: the hull through the skirt edges, from the tip down, and the lowest skirt's
        /// radius below it. The lathe's tucks run inside it; the boughs reach out to it.
        /// </summary>
        public float Envelope(float y)
        {
            if (y >= Top) return 0f;

            float aboveRadius = 0f, aboveY = Top;
            for (int t = 0; t < SkirtRadii.Count; t++)
            {
                float r = SkirtRadii[t], h = SkirtHeights[t];
                if (y >= h)
                {
                    float span = MathF.Max(aboveY - h, 1e-4f);
                    return MathHelper.Lerp(r, aboveRadius, (y - h) / span);
                }
                aboveRadius = r;
                aboveY = h;
            }
            return aboveRadius;
        }
    }

    /// <summary>
    /// How finely a <see cref="SpruceCrownGeometry"/> is built: how far apart its whorls stand, how many arms each has and
    /// how many rings an arm is made of. Two of them (#733): <see cref="Near"/> for the spruces round the arena, where a
    /// tree stands large on the screen, and <see cref="Far"/> for the rest of the wood. The first build, every spruce of the
    /// aurora's eight hundred at full detail, cost 0.92 ms a frame, and the cost is the triangles: it measured the same at a
    /// quarter of the pixels.
    /// <para>
    /// <b>The far crown is the near one thinned, not another tree</b> (#1282, <see cref="Of"/>): it grows through the near
    /// crown's own rolls and keeps one arm in <see cref="Keep"/> of them, wider, with the snow that arm carries. Rolled on
    /// its own (two rolls, fewer arms by far, lumps of snow three times the size) it was a different tree of the same
    /// height, and the owner saw every swap of the chapter intro's flight as a graphics bug.
    /// </para>
    /// </summary>
    public sealed class SpruceDetail
    {
        /// <summary>World units between two whorls, before the jitter.</summary>
        public float WhorlSpacing { get; init; }

        /// <summary>Arms a whorl rolls, from the first figure up by the second (exclusive), and the same for the smaller
        /// arms between two whorls.</summary>
        public int Arms { get; init; }
        public int ArmsSpread { get; init; }
        public int Between { get; init; }
        public int BetweenSpread { get; init; }

        /// <summary>An arm's half-width as a share of its run.</summary>
        public float Width { get; init; }

        /// <summary>
        /// Where along an arm its rings stand (from the stem, 0, to short of the tip, which closes it), and the foliage's
        /// half-width, the fringe's hang and the ridge's rise at each, as shares of the arm's maxima. The hang rises and
        /// falls ring by ring where there are rings enough: the branchlets' tips seen from the side.
        /// </summary>
        public float[] RingT { get; init; }
        public float[] RingWidth { get; init; }
        public float[] RingHang { get; init; }
        public float[] RingRidge { get; init; }

        /// <summary>The rings an arm shorter than <see cref="SpruceCrownGeometry.SHORT_ARM"/> keeps; null keeps them all.</summary>
        public int[] ShortRings { get; init; }

        /// <summary>
        /// The detail whose rolls this one grows through, arm for arm (#1282): its whorls, its arms' bearings, reaches and
        /// curves and which of them carry snow. Null, the detail's own.
        /// </summary>
        public SpruceDetail Of { get; init; }

        /// <summary>One arm in this many is built, in the order they are rolled (1: every one).</summary>
        public int Keep { get; init; } = 1;

        /// <summary>
        /// Whether an arm grows out of one point in the stem rather than a ring of its own (#1282): eight triangles for a two-ring
        /// arm where the ring takes twelve, off the part of it the crown's interior hides anyway.
        /// </summary>
        public bool PointRoots { get; init; }

        /// <summary>A lump of snow's half-width as a share of its plate's: less than 1 where the plates are widened to stand
        /// in for the arms left out, so the snow stays near the size it has on the near crown's narrow ones.</summary>
        public float SnowWidth { get; init; } = 1f;

        /// <summary>
        /// The interior's radius as a share of the outline (<see cref="SpruceCrownGeometry.ShadeProfileFor"/>): narrow under
        /// the near crown's many arms, fatter under the far crown's few, which alone left a far spruce a pole with a few
        /// sprigs on it — a stand read as a wood of masts.
        /// </summary>
        public float Shade { get; init; }

        /// <summary>
        /// The spruces round the arena: a whorl every unit of six or seven arms and one to three smaller ones between, three
        /// rings an arm (#1120). The references of a spruce at dusk (<c>C:\Users\panrd\AI\sd\out\1120-*</c>) draw a dense cone
        /// of many narrow layered sprays, dark between them, its outline hundreds of tips; five to seven wide arms a whorl every
        /// 1.15 units read as a few paddles on a pole. Three rings an arm where there were five pay for the arms in triangles,
        /// but a fuller crown covers more of the screen, and that is its price: half again as many arms as before cost 0.3 ms
        /// of the Game's frame at Ultra in play, so it has a sixth to two fifths more.
        /// </summary>
        public static readonly SpruceDetail Near = new()
        {
            WhorlSpacing = 1f,
            Arms = 6, ArmsSpread = 2, Between = 1, BetweenSpread = 3,
            Width = 0.115f,
            RingT = new[] { 0f, 0.42f, 0.78f },
            RingWidth = new[] { 0.28f, 1f, 0.6f },
            RingHang = new[] { 0.38f, 1f, 0.8f },
            RingRidge = new[] { 0.32f, 1f, 0.55f },
            ShortRings = new[] { 0, 2 },
            Shade = 0.28f,
        };

        /// <summary>The rest of the wood: every other arm of the near crown, nearly twice as wide and of two rings, its snow
        /// with it (#1282).</summary>
        public static readonly SpruceDetail Far = new()
        {
            Of = Near,
            Keep = 2,
            WhorlSpacing = Near.WhorlSpacing,
            Arms = Near.Arms, ArmsSpread = Near.ArmsSpread, Between = Near.Between, BetweenSpread = Near.BetweenSpread,
            Width = 0.2f,
            RingT = new[] { 0f, 0.5f },
            RingWidth = new[] { 0.35f, 1f },
            RingHang = new[] { 0.4f, 1f },
            RingRidge = new[] { 0.4f, 1f },
            ShortRings = null,
            PointRoots = true,
            SnowWidth = 0.85f,
            Shade = 0.34f,
        };
    }

    /// <summary>
    /// High and Ultra's spruce crown (#733): the whorls as <b>separate boughs</b>, built on the CPU (so a test can read it
    /// without a device) and uploaded by <see cref="TreeMesh"/>. The owner, of the aurora's wood on Ultra: "as they look now
    /// they could pass for Low, maybe Medium, but not High or Ultra" — a lathe of smooth skirts reads as lampshades on a
    /// pole once a tree is large on a 4K screen.
    /// <para>
    /// <b>What the references drew</b> (#733's set, both models): a spruce's silhouette is the tips of its boughs, each
    /// poking out on its own at its own length and height and turned up at the end; a bough is an arm that leaves the stem,
    /// sags and curls its tip up, with a plate of foliage over it and branchlets hanging under it in a fringe; the snow lies
    /// in lumps on the arms; between the arms the crown is dark. So a bough here is an arm of a few rings
    /// (<see cref="SpruceDetail"/>) with a diamond cross-section: a ridge over the arm, two side edges a little below it, and
    /// a keel hanging under it, deeper low in the crown — the fringe. The top and the underside keep normals of their own
    /// across the side edges, so a plate is lit on top and dark beneath. Arms come in whorls of four to seven with a few
    /// smaller arms between the whorls, each reaching the plan's outline at the height its tip ends at, ragged by the
    /// config's raggedness and the lathe's own wobble, so the variant leans the way its coarse crown does. High in the crown
    /// an arm climbs; low down it hangs and curls up harder. A thin leader closes the top.
    /// </para>
    /// <para>
    /// <b>One stem, from the trunk's top into the leader</b> (#960, <see cref="StemRadius"/>, <see cref="TreeMesh.FineStem"/>).
    /// The owner, of both woods on High: the tree tips levitate. The interior opens an eighth of the crown under the tip, so
    /// with the arms rooted a twentieth of the crown's radius off an empty axis, the leader and the top whorls hung over 1.25
    /// to 6 units of nothing; on the aurora's spruces the interior's wobble, as large as its thin top, turned that top inside
    /// out. The #960 references draw a spruce's top as one bark stem, bare between the top whorls: the leader is its last
    /// shoot and the whorls grow out of it. So a stem of the trunk's own bark tapers from the trunk's top radius at the
    /// crown's foot to <see cref="STEM_IN_LEADER"/> of the leader's at the leader's foot and closes inside the leader; an arm
    /// roots no further out than <see cref="ROOT_IN_STEM"/> of the stem at its height and its root ring is no wider than the
    /// stem, so the ring stands inside it; and no ring of the interior is pushed in by the wobble past
    /// <see cref="SHADE_WOBBLE_ROOM"/> of its radius.
    /// </para>
    /// <para>
    /// <b>The snow is geometry</b> (<see cref="SnowVertices"/>): a soft lump on the plate of half the arms, drawn in the
    /// snow's own colour. The lathe takes its snow through the triplanar dust term, which whitens a face by how squarely it
    /// faces up; on a wood of flat plates that whitened every bough, and the near-black spruces #462 stood on the snow went
    /// pale. The boughs keep only a frost of the dust term, and the lumps carry the snow.
    /// </para>
    /// <para>
    /// <b>The interior is a mesh of its own</b> (<see cref="ShadeProfileFor"/>, drawn in a darker tint by the scatter): a
    /// narrow lathe at a share of the outline (<see cref="SpruceDetail.Shade"/>) round the stem. Without it a gap between the
    /// arms opens onto the arms on the far side of the tree, lit as brightly as the near ones, and the crown reads as a wire
    /// frame; with it the gaps are the shaded old needles round the stem.
    /// </para>
    /// <para>
    /// The arms' root rings stand inside the stem and are left open. Every triangle is wound clockwise seen from
    /// outside (CLAUDE.md), checked against the outward direction it is built for as <see cref="MeshBuilder"/> does.
    /// </para>
    /// </summary>
    public sealed class SpruceCrownGeometry
    {
        /// <summary>The interior's facets round the axis.</summary>
        public const int SHADE_SEGMENTS = 10;

        /// <summary>
        /// Where on its bough a vertex of the boughs stands (#751), in its texture coordinate, for the needles High and Ultra
        /// draw on the plates (<c>InstancedModel/Needles.fxh</c>): x is how far along the arm from the stem, in world units;
        /// y is where across the plate, -1 at its left edge, 0 on the ridge and 1 at its right edge on the top, and the same
        /// offset by this underneath (the keel at it), so the shader tells the two surfaces apart; <see cref="PLAIN"/> marks the
        /// leader, which wears no needles of its own.
        /// </summary>
        public const float UNDERSIDE = 4f;
        public const float PLAIN = 10f;

        /// <summary>An arm shorter than this, from the stem to its tip (world units), keeps <see cref="SpruceDetail.ShortRings"/>.</summary>
        public const float SHORT_ARM = 1f;

        //How far past the lathe's outline the arms reach: the tips poke out of the outline the skirts' edges drew, as a
        //spruce's do out of the cone the eye sees it as
        private const float REACH = 1.08f;

        //The share of the arms that carry a lump of snow, whorl arms and the smaller ones between the whorls
        private const float SNOW_ON_ARMS = 0.5f;
        private const float SNOW_ON_SMALL_ARMS = 0.3f;

        /// <summary>The stem's facets round the axis: the bark trunk's eight, which it continues.</summary>
        public const int STEM_SEGMENTS = 8;

        /// <summary>
        /// The stem's radius at the leader's foot as a share of the leader's (#960): inside the leader's five sides, whose
        /// apothem is 0.81 of its radius, so the leader's open foot is a rim round the stem and never a lip over a gap.
        /// </summary>
        public const float STEM_IN_LEADER = 0.75f;

        //How far up the leader the stem runs before it closes on the axis, as a share of the leader's length: well inside it
        private const float STEM_INTO_LEADER = 0.5f;

        /// <summary>
        /// The furthest an arm roots from the axis, as a share of the stem's radius at its height (#960): its open root ring
        /// stands inside the stem. Low in the crown, where the stem is thicker, it is the twentieth of the crown's radius the
        /// arms always rooted at.
        /// </summary>
        public const float ROOT_IN_STEM = 0.5f;

        //How far out an arm's root ring may reach, as a share of the stem's radius: inside its eight facets, whose apothem is
        //0.92 of it
        private const float ROOT_FIT = 0.88f;

        //The most of its own radius a ring of the interior may be pushed in by the wobble: a ring as thin as the wobble is
        //wide turned inside out (the aurora's, near its top, before #960)
        private const float SHADE_WOBBLE_ROOM = 0.5f;

        //The leader, a thin five-sided spike from its foot to the tip: its length, and its radius as a share of the crown's
        //plus a floor. One leader for both details, so one stem fits inside it (#960): it was rolled per detail from the first
        //whorl's height, 1.3 to 1.6 units, which is the range this sits in the middle of.
        private const float LEADER_LENGTH = 1.45f;
        private const float LEADER_RADIUS_SHARE = 0.03f;
        private const float LEADER_RADIUS_FLOOR = 0.04f;

        /// <summary>The boughs and the leader, one draw.</summary>
        public List<VertexPositionNormalTexture> Vertices => _needles.Vertices;
        public List<int> Indices => _needles.Indices;

        /// <summary>
        /// The snow lying in lumps on some of the arms, one draw of its own in the snow's colour: a scene with no crown snow
        /// (<see cref="ForestTreeConfig.CrownSnow"/> 0, the daytime forest) does not draw it.
        /// </summary>
        public List<VertexPositionNormalTexture> SnowVertices => _snow.Vertices;
        public List<int> SnowIndices => _snow.Indices;

        /// <summary>How many arms the crown has, leader excluded, and how many of them carry a lump of snow.</summary>
        public int Boughs { get; private set; }
        public int SnowLumps { get; private set; }

        /// <summary>Round every vertex of the boughs; the snow lies on them.</summary>
        public BoundingSphere Bounds { get; private set; }

        /// <summary>The first vertex of every arm's root ring in <see cref="Vertices"/>: six vertices each, left open.</summary>
        internal IReadOnlyList<int> ArmRoots => _armRoots;

        private readonly Part _needles = new(), _snow = new();
        private readonly List<int> _armRoots = new();
        private readonly SpruceDetail _detail;

        //The arms rolled so far, which SpruceDetail.Keep counts by
        private int _rolled;

        private SpruceCrownGeometry(SpruceDetail detail) => _detail = detail;

        /// <summary>Builds the crown for one plan at one detail. The same plan, seed and detail always build the same crown.</summary>
        public static SpruceCrownGeometry Build(SpruceWhorlPlan plan, int seed, SpruceDetail detail)
        {
            var crown = new SpruceCrownGeometry(detail);
            crown.Grow(plan, new Random(unchecked(seed * 7919 + 733)));
            return crown;
        }

        /// <summary>The height the leader's open five-sided foot stands at, the same at both details.</summary>
        public static float LeaderFoot(SpruceWhorlPlan plan) => plan.Top - LEADER_LENGTH;

        /// <summary>The leader's radius at its foot.</summary>
        public static float LeaderRadius(SpruceWhorlPlan plan) => LEADER_RADIUS_SHARE * plan.Radius + LEADER_RADIUS_FLOOR;

        /// <summary>
        /// The stem's radius at a height (#960): the trunk's top radius (<see cref="SpruceWhorlPlan.StemRadius"/>) at the
        /// crown's foot, tapering straight to <see cref="STEM_IN_LEADER"/> of the leader's radius at the leader's foot, and
        /// from there closing to the axis halfway up the leader, inside it. Zero above that.
        /// </summary>
        public static float StemRadius(SpruceWhorlPlan plan, float y)
        {
            float foot = LeaderFoot(plan);
            float atLeader = STEM_IN_LEADER * LeaderRadius(plan);
            float close = foot + STEM_INTO_LEADER * LEADER_LENGTH;
            if (y >= close) return 0f;
            if (y >= foot) return atLeader * (close - y) / (close - foot);

            float span = MathF.Max(foot - plan.BaseY, 1e-3f);
            return MathHelper.Lerp(atLeader, MathF.Max(plan.StemRadius, atLeader), Math.Clamp((foot - y) / span, 0f, 1f));
        }

        /// <summary>
        /// The stem's profile (#960), top → outside → underside, for <see cref="TreeMesh.FineStem"/> to lathe with
        /// <see cref="STEM_SEGMENTS"/> facets and no wobble: a point inside the leader, the leader's foot, the trunk's top
        /// (its top ring's radius, at its height, so the bark runs on unbroken) and a point a radius down inside the trunk.
        /// Straight between them, as <see cref="StemRadius"/> is.
        /// </summary>
        public static List<LathePoint> StemProfileFor(SpruceWhorlPlan plan)
        {
            float foot = LeaderFoot(plan);
            float trunk = MathF.Max(plan.StemRadius, STEM_IN_LEADER * LeaderRadius(plan));
            return new List<LathePoint>
            {
                new(0f, foot + STEM_INTO_LEADER * LEADER_LENGTH),
                new(StemRadius(plan, foot), foot),
                new(trunk, plan.BaseY),
                new(0f, plan.BaseY - trunk),
            };
        }

        /// <summary>
        /// The interior lathe's profile, top → outside → underside (<see cref="LatheMesh"/>'s direction): from an eighth of
        /// the crown under its tip (above that the stem stands bare between the top whorls, as the references draw it) down
        /// to the lowest skirt, at the detail's share of the outline (<see cref="SpruceDetail.Shade"/>). It takes the same
        /// share of the lathe's wobble, less where a ring is too thin for it: no ring is pushed in by more than
        /// <see cref="SHADE_WOBBLE_ROOM"/> of its radius.
        /// </summary>
        public static List<LathePoint> ShadeProfileFor(SpruceWhorlPlan plan, SpruceDetail detail)
        {
            const int RINGS = 8;
            float bottom = plan.SkirtHeights[plan.SkirtHeights.Count - 1];
            float top = plan.Top - plan.Height * 0.12f;
            float thinnest = plan.Radius * 0.03f;
            float amplitude = plan.WobbleAmplitude * detail.Shade;

            var profile = new List<LathePoint> { new(0f, top) };
            for (int k = 1; k <= RINGS; k++)
            {
                float at = MathHelper.Lerp(top, bottom + 0.3f, k / (float)RINGS);
                float radius = MathF.Max(detail.Shade * plan.Envelope(at), thinnest);
                float wobble = amplitude > 0f ? MathF.Min(1f, SHADE_WOBBLE_ROOM * radius / amplitude) : 1f;
                profile.Add(new LathePoint(radius, at, wobble: wobble));
            }
            profile.Add(new LathePoint(0f, bottom));
            return profile;
        }

        private void Grow(SpruceWhorlPlan plan, Random rng)
        {
            float top = plan.Top;
            float rootRadius = plan.Radius * 0.05f;
            float spacing = _detail.WhorlSpacing;

            //The whorls, from the first round the leader's lower end down to the crown's foot, each turned on from the
            //last by the golden angle so no two stack their arms in one plane
            float firstWhorl = top - MathF.Min(spacing, 1.1f) * (0.9f + 0.3f * (float)rng.NextDouble());
            float y = firstWhorl;
            float turn = (float)rng.NextDouble() * MathHelper.TwoPi;

            while (y > plan.BaseY - spacing * 0.2f)
            {
                float f = Math.Clamp((top - y) / plan.Height, 0f, 1f);

                int arms = _detail.Arms + rng.Next(_detail.ArmsSpread);
                for (int a = 0; a < arms; a++)
                {
                    float bearing = turn + MathHelper.TwoPi * (a + 0.35f * ((float)rng.NextDouble() - 0.5f)) / arms;
                    AddArm(plan, rng, bearing, y + spacing * 0.12f * ((float)rng.NextDouble() - 0.5f), f, 1f, rootRadius);
                }

                //A few smaller arms between this whorl and the next — a spruce's inter-whorl branches
                float step = spacing * (0.8f + 0.4f * (float)rng.NextDouble());
                int between = f > 0.12f ? _detail.Between + rng.Next(_detail.BetweenSpread) : 0;
                for (int a = 0; a < between; a++)
                {
                    float bearing = (float)rng.NextDouble() * MathHelper.TwoPi;
                    float at = y - step * (0.35f + 0.3f * (float)rng.NextDouble());
                    AddArm(plan, rng, bearing, at, Math.Clamp((top - at) / plan.Height, 0f, 1f), 0.62f, rootRadius);
                }

                turn += 2.39996f + 0.4f * ((float)rng.NextDouble() - 0.5f);
                y -= step;
            }

            AddLeader(plan);

            _needles.FinishNormals();
            _snow.FinishNormals();

            //Bounds round every vertex, about the axis
            float lowest = float.MaxValue, highest = float.MinValue, widest = 0f;
            foreach (VertexPositionNormalTexture vertex in Vertices)
            {
                lowest = MathF.Min(lowest, vertex.Position.Y);
                highest = MathF.Max(highest, vertex.Position.Y);
                widest = MathF.Max(widest, new Vector2(vertex.Position.X, vertex.Position.Z).Length());
            }
            Bounds = new BoundingSphere(new Vector3(0f, (lowest + highest) * 0.5f, 0f),
                new Vector2(widest, (highest - lowest) * 0.5f).Length());
        }

        /// <summary>
        /// One arm: from the stem at <paramref name="rootY"/> out along <paramref name="bearing"/> to the outline, its spine a
        /// cubic that climbs or hangs by where in the crown it grows (<paramref name="f"/>, 0 at the top, 1 at the foot), sags
        /// and turns its tip up. Some carry a lump of snow on the middle of their plate. It roots at
        /// <paramref name="rootRadius"/> from the axis, or nearer where the stem is thinner (<see cref="ROOT_IN_STEM"/>).
        /// </summary>
        private void AddArm(SpruceWhorlPlan plan, Random rng, float bearing, float rootY, float f, float lengthShare, float rootRadius)
        {
            float stem = StemRadius(plan, rootY);
            rootRadius = MathF.Min(rootRadius, ROOT_IN_STEM * stem);

            //The root ring's half-width, so its side edges stand inside the stem's facets too: a branch leaves the stem
            //narrow and its plate widens out along it (#960). Only the far crown's wide plates ever meet it.
            float rootWidth = MathF.Sqrt(MathF.Max(ROOT_FIT * ROOT_FIT * stem * stem - rootRadius * rootRadius, 0f));

            //The spine's height as a share of its run, at t along it: s0 t - sag t^2 + curl t^3. High arms climb, low ones
            //hang and curl up harder at the end
            float slope = MathHelper.Lerp(0.55f, -0.5f, MathF.Pow(f, 0.8f)) + 0.24f * ((float)rng.NextDouble() - 0.5f);
            float sag = 0.2f + 0.1f * (float)rng.NextDouble();
            float curl = MathHelper.Lerp(0.1f, 0.34f, f) * (0.7f + 0.6f * (float)rng.NextDouble());
            float rise = slope - sag + curl;

            //The reach: the outline where the tip ends up (twice round, since the tip's height depends on the reach),
            //ragged by the config's raggedness and the lathe's wobble at this bearing, so a variant leans the way its coarse
            //crown does; now and then an arm broken short
            float reach = plan.Envelope(rootY);
            reach = plan.Envelope(rootY + (reach - rootRadius) * rise);
            reach = MathF.Max(reach, plan.Radius * 0.1f);
            float wobble = plan.WobbleAmplitude / MathF.Max(plan.Radius, 1e-3f)
                * LatheMesh.Irregularity(bearing + plan.Phase, rootY + plan.Phase);
            float jitter = 1f + plan.Raggedness * 0.12f * (2f * (float)rng.NextDouble() - 1f);
            if (rng.NextDouble() < 0.06) jitter *= 0.55f;
            reach = MathF.Min(reach * REACH * lengthShare * jitter * (1f + 0.5f * wobble), plan.Reach);

            float run = MathF.Max(reach - rootRadius, plan.Radius * 0.08f);
            float width = run * _detail.Width * (0.85f + 0.3f * (float)rng.NextDouble());
            float hang = run * MathHelper.Lerp(0.18f, 0.4f, f) * (0.8f + 0.4f * (float)rng.NextDouble());
            float ridge = run * 0.15f;

            //The detail whose rolls these are: every roll below is its, whether or not this detail builds the arm (#1282)
            SpruceDetail rolls = _detail.Of ?? _detail;

            //The plate rolls a little about the arm, so the whorl's plates do not all lie in one cone
            float roll = 0.3f * ((float)rng.NextDouble() - 0.5f);

            //Whether the arm carries snow, and how much: on its plate where it is flattest, the ring the middle of the arm
            //is built from
            bool lump = rng.NextDouble() < (lengthShare < 1f ? SNOW_ON_SMALL_ARMS : SNOW_ON_ARMS);
            float lumpSize = 0.8f + 0.5f * (float)rng.NextDouble();

            //The ridge's height at each of the rolled arm's rings
            int rolledRings = run < SHORT_ARM && rolls.ShortRings != null ? rolls.ShortRings.Length : rolls.RingT.Length;
            Span<float> ridgeRolls = stackalloc float[rolledRings];
            for (int r = 0; r < rolledRings; r++) ridgeRolls[r] = (float)rng.NextDouble();

            //An arm this detail leaves out has been rolled whole, so the next one is the near crown's next
            if (_rolled++ % _detail.Keep != 0) return;
            _armRoots.Add(_needles.Count);

            Vector3 outward = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing));
            Vector3 side = new(-outward.Z, 0f, outward.X);

            Vector3 Spine(float t) => new Vector3(0f, rootY + run * t * (slope + t * (-sag + t * curl)), 0f)
                + outward * (rootRadius + run * t);

            int[] rings = run < SHORT_ARM ? _detail.ShortRings : null;
            int ringCount = rings?.Length ?? _detail.RingT.Length;
            int lumpRing = ringCount / 2;

            int previous = -1;
            Vector3 previousCentre = Vector3.Zero, previousCrest = Vector3.Zero;
            float along = 0f;
            for (int r = 0; r < ringCount; r++)
            {
                int k = rings == null ? r : rings[r];
                float t = _detail.RingT[k];

                Vector3 centre = Spine(t);
                Vector3 tangent = Vector3.Normalize(Spine(MathF.Min(t + 0.05f, 1f)) - Spine(MathF.Max(t - 0.05f, 0f)));
                Vector3 up = Vector3.Normalize(Vector3.Cross(side, tangent));
                Vector3 across = side * MathF.Cos(roll) + up * MathF.Sin(roll);
                up = Vector3.Normalize(Vector3.Cross(across, tangent));
                if (r > 0) along += Vector3.Distance(centre, previousCentre);

                float w = width * _detail.RingWidth[k];
                bool point = r == 0 && _detail.PointRoots;
                if (r == 0) w = point ? 0f : MathF.Min(w, rootWidth);
                float h = point ? 0f : hang * _detail.RingHang[k];
                float ridgeHeight = point ? 0f : ridge * _detail.RingRidge[k] * (0.6f + 0.9f * ridgeRolls[Math.Min(r, rolledRings - 1)]);

                Vector3 left = centre - across * w - Vector3.Up * (0.3f * h);
                Vector3 right = centre + across * w - Vector3.Up * (0.3f * h);
                Vector3 crest = centre + up * ridgeHeight;
                Vector3 keel = centre - Vector3.Up * h;

                int at = _needles.Count;
                _needles.Add(left, new Vector2(along, -1f)); _needles.Add(crest, new Vector2(along, 0f)); _needles.Add(right, new Vector2(along, 1f));   //the top: at, at+1, at+2
                _needles.Add(left, new Vector2(along, UNDERSIDE - 1f)); _needles.Add(keel, new Vector2(along, UNDERSIDE)); _needles.Add(right, new Vector2(along, UNDERSIDE + 1f));    //the underside: at+3, at+4, at+5

                if (previous >= 0 && r == 1 && _detail.PointRoots)
                {
                    //Out of the point: of each quad below, the triangle that has not collapsed into it
                    Vector3 axis = (centre + previousCentre) * 0.5f;
                    _needles.Triangle(previous, at + 1, at, axis);
                    _needles.Triangle(previous + 2, at + 2, at + 1, axis);
                    _needles.Triangle(previous + 3, at + 4, at + 3, axis);
                    _needles.Triangle(previous + 5, at + 5, at + 4, axis);
                }
                else if (previous >= 0)
                {
                    Vector3 axis = (centre + previousCentre) * 0.5f;
                    _needles.Quad(previous, previous + 1, at + 1, at, axis);           //the top, left of the ridge
                    _needles.Quad(previous + 1, previous + 2, at + 2, at + 1, axis);   //the top, right of it
                    _needles.Quad(previous + 3, previous + 4, at + 4, at + 3, axis);   //the underside, left of the keel
                    _needles.Quad(previous + 4, previous + 5, at + 5, at + 4, axis);   //and right
                }

                //The lump: a soft mound along the ridge from short of this ring's crest back towards the last ring's to
                //short of the next ring's, spilling over the plate's edges
                if (lump && r == lumpRing && r > 0)
                {
                    //Towards the next ring's crest, or the tip on an arm whose last ring this is
                    Vector3 nextCrest = Spine(1f);
                    if (r + 1 < ringCount)
                    {
                        int next = rings == null ? r + 1 : rings[r + 1];
                        nextCrest = Spine(_detail.RingT[next]) + up * ridge * _detail.RingRidge[next] * 0.8f;
                    }
                    AddLump(previousCrest, crest, nextCrest, across, up, centre, w * _detail.SnowWidth, h, lumpSize);
                }

                previous = at;
                previousCentre = centre;
                previousCrest = crest;
            }

            //The tip: both surfaces close on one point, each with a vertex of its own
            Vector3 tip = Spine(1f);
            along += Vector3.Distance(tip, previousCentre);
            int tipTop = _needles.Count;
            _needles.Add(tip, new Vector2(along, 0f));
            int tipUnder = _needles.Count;
            _needles.Add(tip, new Vector2(along, UNDERSIDE));
            Vector3 tipAxis = (tip + previousCentre) * 0.5f;
            _needles.Triangle(previous, previous + 1, tipTop, tipAxis);
            _needles.Triangle(previous + 1, previous + 2, tipTop, tipAxis);
            _needles.Triangle(previous + 3, previous + 4, tipUnder, tipAxis);
            _needles.Triangle(previous + 4, previous + 5, tipUnder, tipAxis);

            Boughs++;
        }

        /// <summary>
        /// A lump of snow on an arm's plate: a pillow over the crest, pointed at both ends along the arm, its flanks spilling
        /// a little past the plate's edges, and closed underneath (inside the arm) so it is a solid. One cross-section of five
        /// points (the edges, the shoulders, the top) between the two ends; the top shares its normals, so it is lit as one
        /// soft heap rather than as facets.
        /// </summary>
        private void AddLump(Vector3 back, Vector3 crest, Vector3 front, Vector3 across, Vector3 up, Vector3 centre,
            float halfWidth, float hang, float size)
        {
            Vector3 a = Vector3.Lerp(crest, back, 0.45f);
            Vector3 b = Vector3.Lerp(crest, front, 0.5f);
            float spill = halfWidth * 1.1f * size;
            float rise = halfWidth * 0.6f * size;
            Vector3 floor = centre - Vector3.Up * (0.28f * hang);

            int at = _snow.Count;
            _snow.Add(floor - across * spill);
            _snow.Add(crest - across * (spill * 0.6f) + up * (rise * 0.7f));
            _snow.Add(crest + up * rise);
            _snow.Add(crest + across * (spill * 0.6f) + up * (rise * 0.7f));
            _snow.Add(floor + across * spill);
            int ends = _snow.Count;
            _snow.Add(a);
            _snow.Add(b);

            //The heap's inside: under its top, over the plate
            Vector3 inside = (crest + floor) * 0.5f;
            for (int k = 0; k < 4; k++)
            {
                _snow.Triangle(ends, at + k, at + k + 1, inside);       //the back half
                _snow.Triangle(ends + 1, at + k + 1, at + k, inside);   //the front half
            }
            _snow.Triangle(ends, at + 4, at, inside);                   //and the floor
            _snow.Triangle(ends + 1, at, at + 4, inside);

            SnowLumps++;
        }

        //The leader: a thin five-sided spike from its foot, round the top of the stem, to the crown's tip
        private void AddLeader(SpruceWhorlPlan plan)
        {
            const int SIDES = 5;
            float top = plan.Top;
            float baseY = LeaderFoot(plan);
            float radius = LeaderRadius(plan);

            int ring = _needles.Count;
            for (int s = 0; s < SIDES; s++)
            {
                float angle = MathHelper.TwoPi * s / SIDES;
                _needles.Add(new Vector3(radius * MathF.Cos(angle), baseY, radius * MathF.Sin(angle)), new Vector2(0f, PLAIN));
            }
            int tip = _needles.Count;
            _needles.Add(new Vector3(0f, top, 0f), new Vector2(0f, PLAIN));

            Vector3 axis = new(0f, (baseY + top) * 0.5f, 0f);
            for (int s = 0; s < SIDES; s++)
                _needles.Triangle(ring + s, ring + (s + 1) % SIDES, tip, axis);
        }

        /// <summary>One draw's worth of the crown: its vertices, indices and the outward normals summed into them.</summary>
        private sealed class Part
        {
            public readonly List<VertexPositionNormalTexture> Vertices = new();
            public readonly List<int> Indices = new();
            private readonly List<Vector3> _normalSums = new();

            public int Count => Vertices.Count;

            public void Add(Vector3 position) => Add(position, Vector2.Zero);

            /// <summary>A vertex with its place on the bough (<see cref="UNDERSIDE"/>).</summary>
            public void Add(Vector3 position, Vector2 bough)
            {
                Vertices.Add(new VertexPositionNormalTexture(position, Vector3.Up, bough));
                _normalSums.Add(Vector3.Zero);
            }

            //Two triangles; a quad with a repeated corner is the one triangle it really is
            public void Quad(int a, int b, int c, int d, Vector3 inside)
            {
                if (a != b && b != c && a != c) Triangle(a, b, c, inside);
                if (a != c && c != d && a != d) Triangle(a, c, d, inside);
            }

            /// <summary>
            /// A triangle facing away from <paramref name="inside"/>: wound so its <c>(b - a) × (c - a)</c> points inward,
            /// the front face under MonoGame's default culling (CLAUDE.md), and its outward normal summed by area into its
            /// corners.
            /// </summary>
            public void Triangle(int a, int b, int c, Vector3 inside)
            {
                Vector3 pa = Vertices[a].Position, pb = Vertices[b].Position, pc = Vertices[c].Position;
                Vector3 cross = Vector3.Cross(pb - pa, pc - pa);
                Vector3 outward = (pa + pb + pc) / 3f - inside;

                if (Vector3.Dot(cross, outward) > 0f)
                {
                    (b, c) = (c, b);
                    cross = -cross;
                }

                Indices.Add(a);
                Indices.Add(b);
                Indices.Add(c);

                //cross points inward now, and its length is twice the area: the outward normal, area-weighted
                _normalSums[a] -= cross;
                _normalSums[b] -= cross;
                _normalSums[c] -= cross;
            }

            //The summed normals, normalised into the vertices
            public void FinishNormals()
            {
                for (int v = 0; v < Vertices.Count; v++)
                {
                    VertexPositionNormalTexture vertex = Vertices[v];
                    Vector3 n = _normalSums[v];
                    vertex.Normal = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.Up;
                    Vertices[v] = vertex;
                }
            }
        }
    }
}
