using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The aurora's far stand drawn as the planted wood's own spruces wherever the lens comes near it (#1163). Each spire of
    /// the stand's near ring (<see cref="StandSpruceMesh"/>, the silhouette the hills' skylines are made of) has a spruce of
    /// the planting's kind in reserve: one of <see cref="ForestScatterRenderer.CONIFER_VARIANTS"/> (<see cref="VariantFor"/>),
    /// standing where the spire stands, in its proportions, turned and leaning as it does (<see cref="Standing"/> says how
    /// both do). On High a spire within <see cref="SWAP_RADIUS"/> of the lens, on Ultra within
    /// <see cref="FAR_DETAIL_SWAP_RADIUS"/>, gives way to it: over the radius's outer <see cref="FADE_WIDTH"/> the two cross in
    /// a dither (#1282, <see cref="SpruceShare"/>), and nearer than that the spire is not drawn
    /// (<c>Aurora.fx</c>'s <c>StandVS</c> puts it to a point, <see cref="SwapRadiusFor"/>) and the hosts'
    /// <see cref="ForestScatterRenderer"/> draws its spruce in its place (<see cref="ForestPasses"/>), in the crown its
    /// distance gives it. So what a tree is drawn as follows its distance from the lens frame by frame, wherever the lens
    /// flies: a chapter intro's run through the wood ends a dozen units short of the stand, where a spire is plainly the few
    /// triangles it is.
    /// The spruces cast nothing, as the spires never did: a shadow thrown from two hundred units off would sweep in across
    /// the snow each time the swap reached its tree.
    /// <para>
    /// Device-free: the instances are made once from the stand's planting (<c>AuroraBackdrop</c>, which hands it to the
    /// planting as <see cref="ForestScatter.Stand"/>), and a pass only picks among them.
    /// </para>
    /// </summary>
    public sealed class StandSpruces
    {
        /// <summary>
        /// How near the lens (horizontally, from the foot) a spire of the stand is drawn as a spruce. Past it the spire is a
        /// silhouette on a ridge, under the mist's haze; this side of it the spire's few arms read as the spikes they are.
        /// <c>Aurora.fx</c>'s <c>StandVS</c> applies the same test to the same floats (<see cref="Swaps"/>).
        /// </summary>
        public const float SWAP_RADIUS = 200f;

        /// <summary>
        /// The swap's radius on Ultra (<see cref="FarDetail"/>, #1208): the owner, of the post that compared the tiers, "High has
        /// fewer detailed trees than Ultra, and Max has every tree in detail". Half again as far as High, so the play view's
        /// slopes behind the wood carry spruces where High keeps spires. 300 is the widest the reserve's room stays under half the
        /// ring for (<see cref="MostTaken"/>, 3 348 of 9 000 at the default seed; 350 takes 4 657), and what it costs is in
        /// "The stand's spruces" in docs/scenes/aurora.md.
        /// </summary>
        public const float FAR_DETAIL_SWAP_RADIUS = 300f;

        /// <summary>
        /// The swap's radius under <see cref="RenderDetail.Maximum"/> (the trailer, #1178): past the near ring's whole width
        /// (<c>FarStandConfig.NearRadius</c>, 600) from a lens a tour flies 100 to 200 units out, so no spire with a spruce in
        /// reserve turns into it in the frame. The far ring's spires have none and stay spires, under the haze.
        /// </summary>
        public const float MAXIMUM_SWAP_RADIUS = 1000f;

        /// <summary>
        /// Over how many units inside the swap's radius a spire crosses to its spruce (#1282). The intro's lens flies some 20
        /// units a second, so a tree it flies at takes a second, and one beside its way longer. High's whole band stands
        /// nearer than any spire the play camera sees, so only Ultra's play view has trees in the crossing, at 280 to 300 off,
        /// and the width is what they cost it: a tree in the band is drawn twice, through programs that clip. Twice as wide
        /// cost that view 0.2 ms more, and a filmed flight measured no smoother.
        /// Narrower than what would reach a near crown (<see cref="ForestScatterRenderer.FAR_LENS_RADIUS"/>): a spruce is
        /// whole before it changes its crown, so no instance is ever in two crossings (<c>StandSprucesTests</c>).
        /// </summary>
        public const float FADE_WIDTH = 20f;

        /// <summary>The widest this stand swaps from, which <see cref="MostTaken"/> is sized for: <see cref="MAXIMUM_SWAP_RADIUS"/>
        /// under <see cref="RenderDetail.Maximum"/> as it stood when the stand was built, <see cref="FAR_DETAIL_SWAP_RADIUS"/>
        /// otherwise, since a tier can change under a built stand. What it swaps from this frame is <see cref="SwapRadius"/>.</summary>
        public float Radius { get; }

        /// <summary>
        /// Whether the tier draws far detail (Ultra's <c>SceneRenderer.FarDetail</c>), read at every use, so a tier change needs
        /// no hook: the backdrop hands the stand its services' flag (<c>AuroraBackdrop</c>). None, false, for a stand built
        /// without one (the tests).
        /// </summary>
        private readonly Func<bool> _farDetail;

        /// <summary>Whether this frame swaps at Ultra's radius (see <see cref="SwapRadius"/>).</summary>
        public bool FarDetail => _farDetail?.Invoke() ?? false;

        /// <summary>The radius the stand swaps from this frame: <see cref="MAXIMUM_SWAP_RADIUS"/> under
        /// <see cref="RenderDetail.Maximum"/>, <see cref="FAR_DETAIL_SWAP_RADIUS"/> on Ultra, <see cref="SWAP_RADIUS"/> on High.
        /// Never wider than <see cref="Radius"/>.</summary>
        public float SwapRadius => RenderDetail.Maximum ? Radius : FarDetail ? FAR_DETAIL_SWAP_RADIUS : SWAP_RADIUS;

        /// <summary>Each spire's spruce, by the conifer variant it wears (indexed as <see cref="ForestScatter.Conifers"/>' buckets).</summary>
        public ModelInstance[][] Spruces { get; }

        /// <summary>Each spruce's foot (x, z) as <see cref="Spruces"/> holds them, the very floats <see cref="Swaps"/> is
        /// asked about, packed apart so a pass's test of every spire stays in the cache (nine thousand of them, a pass).</summary>
        public Vector2[][] Feet { get; }

        /// <summary>
        /// The most of each variant's spruces (indexed as <see cref="Spruces"/>) a lens anywhere can be within
        /// <see cref="Radius"/> of, bounded from above (<see cref="MostWithinSwap"/>): a pass takes no more, so the arrays
        /// it fills, and the instance buffers they are drawn from, need room for the planting and this many
        /// (<see cref="ForestPasses"/>), not for every spruce of the ring.
        /// </summary>
        public int[] MostTaken { get; }

        /// <summary>The nearest any of them stands to the arena's axis, horizontally: a lens further than
        /// <see cref="Radius"/> inside it swaps none (<see cref="Reaches"/>).</summary>
        public float InnerRadius { get; }

        /// <summary>
        /// Whether the swap is made at all: a measurement dial (<see cref="AuroraLayer.StandSpruces"/>, the Testbed's
        /// <c>aurora=</c>), read through <see cref="SwapRadiusFor"/> by the backdrop and the passes both, so a spire is drawn
        /// one way or the other and never both. True for every other caller.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// The spruces in reserve for <paramref name="count"/> spires of a stand, each given as its foot (sunk by
        /// <paramref name="sink"/> of its scale under the ground it stands on) with its scale in <c>w</c>, and its look: the
        /// yaw's sine and cosine, the height's stretch over <paramref name="spireHeight"/> at scale 1, and its tint.
        /// <paramref name="farDetail"/> says whether the tier is Ultra (<see cref="FarDetail"/>).
        /// </summary>
        public StandSpruces(Vector4[] places, Vector4[] looks, int count, float spireHeight, float sink, ForestTreeConfig trees,
            Func<bool> farDetail = null)
        {
            _farDetail = farDetail;
            Radius = RenderDetail.Maximum ? MAXIMUM_SWAP_RADIUS : FAR_DETAIL_SWAP_RADIUS;
            int variants = ForestScatterRenderer.CONIFER_VARIANTS.Length;
            var variantOf = new int[count];
            var worlds = new Matrix[count];
            var perVariant = new int[variants];
            for (int i = 0; i < count; i++)
            {
                (variantOf[i], worlds[i]) = Standing(i, places[i], looks[i], spireHeight, sink, trees);
                perVariant[variantOf[i]]++;
            }

            Spruces = new ModelInstance[variants][];
            Feet = new Vector2[variants][];
            for (int v = 0; v < variants; v++)
            {
                Spruces[v] = new ModelInstance[perVariant[v]];
                Feet[v] = new Vector2[perVariant[v]];
            }

            var filled = new int[variants];
            float inner = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Vector4 place = places[i];
                int v = variantOf[i];
                Feet[v][filled[v]] = new Vector2(place.X, place.Z);
                Spruces[v][filled[v]++] = new ModelInstance(worlds[i], new Vector4(0f, 0f, 0f, 1f));
                inner = MathF.Min(inner, MathF.Sqrt(place.X * place.X + place.Z * place.Z));
            }

            MostTaken = new int[variants];
            for (int v = 0; v < variants; v++) MostTaken[v] = MostWithinSwap(Feet[v], Radius);
            InnerRadius = count > 0 ? inner : float.MaxValue;
        }

        /// <summary>
        /// How the <paramref name="index"/>th tree of a stand stands, given as the constructor's are: the spruce variant it is and
        /// its world. <b>Both of its drawings stand by it</b> (#1282), the spruce in reserve and the stand's own mesh
        /// (<c>AuroraBackdrop</c>, the far ring's too, which have no spruce), so a spire has the very trunk, crown and lean of the
        /// spruce it crosses to. Until then every spire was one funnel of one shape, and a fifth of them turned into a crown a third
        /// of its width on a long bare stem.
        /// </summary>
        public static (int Variant, Matrix World) Standing(int index, Vector4 place, Vector4 look, float spireHeight, float sink, ForestTreeConfig trees)
        {
            float tall = spireHeight * place.W * look.Z;
            int variant = VariantFor(index, tall, trees);

            //As tall as the stand rolled it, trunk and crown together, its foot on the spire's ground and planted as a planted
            //spruce is (ForestScatter.PlantedWorld)
            float scale = tall / SpruceHeight(trees, ForestScatterRenderer.CONIFER_VARIANTS[variant]);
            float ground = place.Y + sink * place.W;
            float yaw = -MathF.Atan2(look.X, look.Y);

            //A lean from the tint, which the planting rolled independently of everything here
            float lean = ForestScatter.TREE_LEAN * Math.Clamp((look.W - 0.8f) / 0.4f, 0f, 1f);
            float leanAzimuth = yaw * 1.7f + 0.9f;
            return (variant, ForestScatter.PlantedWorld(place.X, ground, place.Z, scale, yaw, lean, leanAzimuth));
        }

        /// <summary>
        /// Which variant the spruce of the <paramref name="index"/>th spire wears, <paramref name="tall"/> units tall: the
        /// variants in turn from the index's, the first that stands that tall at a scale the planting itself rolls
        /// (<see cref="ForestTreeConfig.MinScale"/> to <see cref="ForestTreeConfig.MaxScale"/>), so the stand mixes them as a
        /// grove does and none is blown up past any planted tree (strictly in turn, a third of them stood outside that range, a
        /// squat variant matched to a tall spire at twice its planted size).
        /// The index's own where none fits.
        /// </summary>
        public static int VariantFor(int index, float tall, ForestTreeConfig trees)
        {
            int variants = ForestScatterRenderer.CONIFER_VARIANTS.Length;
            for (int k = 0; k < variants; k++)
            {
                int v = (index + k) % variants;
                float scale = tall / SpruceHeight(trees, ForestScatterRenderer.CONIFER_VARIANTS[v]);
                if (scale >= trees.MinScale && scale <= trees.MaxScale) return v;
            }
            return index % variants;
        }

        /// <summary>How tall a spruce of <paramref name="variant"/> stands at scale 1: its trunk and its crown, as
        /// <see cref="ForestScatterRenderer"/> builds them.</summary>
        public static float SpruceHeight(ForestTreeConfig trees, ForestScatterRenderer.SpruceVariant variant) =>
            trees.ConiferTrunkHeight * variant.Height * (variant.Stand ? trees.ConiferStandTrunk : 1f)
            + trees.ConiferCrownHeight * variant.Height;

        /// <summary>Whether a spire whose foot is at (<paramref name="x"/>, <paramref name="z"/>) is drawn as its spruce from
        /// <paramref name="lens"/> where the swap is made (<see cref="SwapRadiusFor"/>), whole or arriving
        /// (<see cref="SpruceShare"/>): within <paramref name="radius"/> (the stand's <see cref="SwapRadius"/>) of it
        /// horizontally. <c>StandVS</c> keeps the spire whole on exactly the other side of the same test.</summary>
        public static bool Swaps(float x, float z, Vector3 lens, float radius)
        {
            float dx = x - lens.X, dz = z - lens.Z;
            return dx * dx + dz * dz < radius * radius;
        }

        /// <summary>
        /// How far a spire's spruce has arrived (#1282): 0 at <paramref name="radius"/> from the lens and beyond, where the
        /// spire stands whole, 1 a <see cref="FADE_WIDTH"/> nearer and all the way in, where the spruce does. Between them
        /// the spruce is drawn at a <see cref="ModelInstance.Dissolve"/> of minus this and the spire at plus this, which
        /// together cover each pixel once. Under <see cref="RenderDetail.Maximum"/> nothing crosses: every spruce in reserve
        /// is whole.
        /// </summary>
        public static float SpruceShare(float x, float z, Vector3 lens, float radius)
        {
            if (!Swaps(x, z, lens, radius)) return 0f;
            if (RenderDetail.Maximum) return 1f;
            float dx = x - lens.X, dz = z - lens.Z;
            return Math.Clamp((radius - MathF.Sqrt(dx * dx + dz * dz)) / FADE_WIDTH, 0f, 1f);
        }

        /// <summary>
        /// How near the lens a spire is drawn as its spruce: <see cref="SwapRadius"/> on High and Ultra
        /// (<paramref name="fineMeshes"/>, the caller's <c>SceneRenderer.FineMeshes</c>) with the dial on
        /// (<see cref="Enabled"/>), and 0, none, otherwise. The backdrop hands it to <c>StandVS</c> as <c>StandSwapRadius</c>
        /// and the passes take the spruces only where it is not 0, so a spire is drawn one way or the other, never both and
        /// never neither.
        /// </summary>
        public float SwapRadiusFor(bool fineMeshes) => fineMeshes && Enabled ? SwapRadius : 0f;

        /// <summary>Whether a lens at <paramref name="lens"/> can be within <see cref="SwapRadius"/> of any spire: it stands
        /// within it of the ring's inside.</summary>
        public bool Reaches(Vector3 lens) => MathF.Sqrt(lens.X * lens.X + lens.Z * lens.Z) + SwapRadius > InnerRadius;

        //The cells MostWithinSwap counts the feet in: a quarter of the swap's radius wide
        private const int CELLS_IN_RADIUS = 4;

        /// <summary>
        /// At least as many of <paramref name="feet"/> as a lens anywhere is within <paramref name="radius"/> of: the feet
        /// counted by cells a quarter of the radius wide, and of every cell a lens can stand in, the most the cells within the
        /// radius of it hold. A cell is within it when the gap between it and the lens's cell, a whole number of cells along
        /// each axis, is no wider than the radius; a foot in any other cell is further than the radius from every point of the
        /// lens's cell, by at least a tenth of a cell, which no rounding of a coordinate comes near.
        /// </summary>
        internal static int MostWithinSwap(Vector2[] feet, float radius)
        {
            if (feet.Length == 0) return 0;
            float cell = radius / CELLS_IN_RADIUS;

            int x0 = int.MaxValue, z0 = int.MaxValue, x1 = int.MinValue, z1 = int.MinValue;
            foreach (Vector2 foot in feet)
            {
                int cx = (int)MathF.Floor(foot.X / cell), cz = (int)MathF.Floor(foot.Y / cell);
                x0 = Math.Min(x0, cx); x1 = Math.Max(x1, cx);
                z0 = Math.Min(z0, cz); z1 = Math.Max(z1, cz);
            }
            int width = x1 - x0 + 1, depth = z1 - z0 + 1;
            var counts = new int[width, depth];
            foreach (Vector2 foot in feet)
                counts[(int)MathF.Floor(foot.X / cell) - x0, (int)MathF.Floor(foot.Y / cell) - z0]++;

            //A cell (dx, dz) cells off the lens's leaves a gap of |dx| - 1 and |dz| - 1 whole cells between them
            int reach = CELLS_IN_RADIUS + 1, most = 0;
            for (int lx = -reach; lx < width + reach; lx++)
                for (int lz = -reach; lz < depth + reach; lz++)
                {
                    int sum = 0;
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int cx = lx + dx;
                        if (cx < 0 || cx >= width) continue;
                        int gx = Math.Max(Math.Abs(dx) - 1, 0);
                        for (int dz = -reach; dz <= reach; dz++)
                        {
                            int cz = lz + dz;
                            if (cz < 0 || cz >= depth) continue;
                            int gz = Math.Max(Math.Abs(dz) - 1, 0);
                            if (gx * gx + gz * gz <= CELLS_IN_RADIUS * CELLS_IN_RADIUS) sum += counts[cx, cz];
                        }
                    }
                    most = Math.Max(most, sum);
                }
            return most;
        }
    }
}
