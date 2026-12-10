using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The shade the meadow's planting lays on its grass that the sun's map does not (#1340; the owner: "the scene seems to
    /// me to lack shadows"), baked once from where everything stands (<see cref="MeadowFigures"/>) and read by the field's
    /// programs on High and Ultra. Two things in two channels:
    /// <list type="bullet">
    /// <item><b>How much of the sky the ground sees</b> (<see cref="Sky"/>): a pool at the foot of everything planted, a
    /// trunk, a shrub, a hedgerow, a bale, a boulder, the fence, the bench, and a wider, fainter one under an old tree's
    /// crown. It dims the dome's light, which a cast shadow leaves alone, so a thing stands <i>on</i> the grass in any
    /// light and from any side; the sun's map can only darken the side away from the sun.</item>
    /// <item><b>How much of the sun an old tree's crown lets through</b> (<see cref="Sun"/>): the crown's shadow as an
    /// ellipse where the sun throws it. A crown is sprays of leaf cards with the sky between them, and its shadow in the
    /// sun's map is dappled, about half the light; the references' oaks stand over a dark pool. This deepens the pool the
    /// dapples lie in, and it is the only shadow a tree has past the sun's map (<see cref="ShadowConfig.Extent"/> across,
    /// about 208 units ahead of the lens), with old trees planted out to 460.</item>
    /// </list>
    /// A map rather than arithmetic in the shader: some four hundred things are planted, and a pixel of grass would have
    /// to ask all of them. Device-free, so <c>MeadowShadeMapTests</c> reads what the shader will; the aurora's mound map
    /// (<see cref="AuroraMoundMap"/>) is the same idea for its snow.
    /// </summary>
    public sealed class MeadowShadeMap
    {
        /// <summary>Texels along a side of the finest level.</summary>
        public const int SIZE = 1024;

        /// <summary>
        /// World units a texel of the finest level: the map reaches 512 from the arena every way, past the planting's outer
        /// edge (<c>MeadowScatter.OUTER</c>, 460) by an old tree's pool and the shadow it throws (<c>MeadowShadeMapTests</c>).
        /// </summary>
        public const float TEXEL = 1f;

        /// <summary>World XZ of the map's corner.</summary>
        public static readonly Vector2 ORIGIN = new(-SIZE * TEXEL * 0.5f, -SIZE * TEXEL * 0.5f);

        //EVERY POOL IS WHOLE OUT TO THE THING'S OWN EDGE and fades over a margin past it (Pool's two radii): the shade that
        //shows is the part outside the thing, and a pool that faded from its middle (a smooth bump, the first try) had lost
        //nine tenths of itself by a shrub's foot, where it is seen.

        //At a trunk's foot: whole out to this many stem radii, gone at this many and this much more, and the share of the sky
        //it takes
        private const float TRUNK_INNER = 1.5f, TRUNK_OUTER = 4f, TRUNK_MARGIN = 1.5f, TRUNK_SHADE = 0.55f;

        //Under an old tree's crown: whole and gone at these shares of the figure's reach (the sphere round the whole crown
        //mesh, loose round its leaves), and the share of the sky it takes
        private const float CROWN_SKY_INNER = 0.35f, CROWN_SKY_OUTER = 0.85f, CROWN_SKY_SHADE = 0.4f;

        //The crown's shadow: gone at this share of the figure's reach across the sun, whole from this share of that in,
        //and the share of the sun it takes besides what the leaf cards take in the sun's map
        private const float CROWN_SUN_OUTER = 0.75f, CROWN_SUN_INNER = 0.5f, CROWN_SUN_SHADE = 0.55f;

        //Round a low thing (a shrub, a boulder, a bale, the bench): whole out to this share of its figure's reach, gone at
        //this share and this much more, and the share of the sky it takes
        private const float SOLID_INNER = 0.9f, SOLID_OUTER = 1.6f, SOLID_MARGIN = 0.6f, SOLID_SHADE = 0.6f;

        //Along a fence: whole this far either side of the span, gone at that, and the share of the sky under the rails
        private const float FENCE_INNER = 0.3f, FENCE_OUTER = 1.2f, FENCE_SHADE = 0.3f;

        //A sun lower than this throws no crown's shadow here: SunShadow's own floor (SceneRenderer.SHADOW_MIN_SUN_HEIGHT),
        //under which the scene draws no sun shadows at all. And a shadow is thrown no farther than a sun this high throws
        //it, so a sun on the horizon does not send every pool off the map.
        private const float MIN_SUN_HEIGHT = 0.08f, LOWEST_THROW = 0.25f;

        private readonly Color[][] _levels;

        private MeadowShadeMap(Color[][] levels) => _levels = levels;

        /// <summary>How many levels the map has, the finest first, down to one texel.</summary>
        public int LevelCount => _levels.Length;

        /// <summary>The texels of one level, rows along X: R the sky's share, G the sun's, 255 the open field.</summary>
        public Color[] Level(int level) => _levels[level];

        /// <summary>How much of the sky the ground at a point sees past what is planted round it, 1 in the open (the finest level, filtered as the sampler filters it).</summary>
        public float Sky(float x, float z) => Sample(x, z).X;

        /// <summary>How much of the sun the crowns let through to a point, 1 in the open.</summary>
        public float Sun(float x, float z) => Sample(x, z).Y;

        private Vector2 Sample(float x, float z)
        {
            float u = (x - ORIGIN.X) / TEXEL - 0.5f, v = (z - ORIGIN.Y) / TEXEL - 0.5f;
            if (u < 0f || v < 0f || u > SIZE - 1 || v > SIZE - 1) return Vector2.One;

            int x0 = Math.Min((int)u, SIZE - 2), z0 = Math.Min((int)v, SIZE - 2);
            float fx = u - x0, fz = v - z0;
            Vector2 At(int tx, int tz)
            {
                Color c = _levels[0][tz * SIZE + tx];
                return new Vector2(c.R / 255f, c.G / 255f);
            }

            return Vector2.Lerp(Vector2.Lerp(At(x0, z0), At(x0 + 1, z0), fx), Vector2.Lerp(At(x0, z0 + 1), At(x0 + 1, z0 + 1), fx), fz);
        }

        /// <summary>
        /// Bakes the map for a planting under a sun. <paramref name="sunDirection"/> is towards the sun; one under the
        /// horizon, or lower than the scene draws sun shadows at, leaves the sun's channel open.
        /// </summary>
        public static MeadowShadeMap Bake(MeadowFigures figures, Vector3 sunDirection)
        {
            var sky = new float[SIZE * SIZE];
            var sun = new float[SIZE * SIZE];
            Array.Fill(sky, 1f);
            Array.Fill(sun, 1f);

            if (figures != null)
            {
                Vector2 flat = new(sunDirection.X, sunDirection.Z);
                bool throws = sunDirection.Y > MIN_SUN_HEIGHT && flat.LengthSquared() + sunDirection.Y * sunDirection.Y > 1e-6f;
                float height = MathF.Max(sunDirection.Y / MathF.Max(sunDirection.Length(), 1e-6f), LOWEST_THROW);
                Vector2 along = flat.LengthSquared() > 1e-8f ? Vector2.Normalize(flat) : Vector2.UnitX;
                float run = MathF.Sqrt(MathF.Max(1f - height * height, 0f)) / height;

                foreach (PlantFigure tree in figures.Trees)
                {
                    Vector2 root = new(tree.Root.X, tree.Root.Z), crown = new(tree.Crown.X, tree.Crown.Z);
                    Pool(sky, root, tree.Stem * TRUNK_INNER, tree.Stem * TRUNK_OUTER + TRUNK_MARGIN, TRUNK_SHADE);
                    Pool(sky, crown, tree.Reach * CROWN_SKY_INNER, tree.Reach * CROWN_SKY_OUTER, CROWN_SKY_SHADE);

                    if (!throws) continue;

                    //A ball's shadow on level ground is an ellipse, as wide as the ball and longer along the sun by one
                    //over the sun's height, its middle thrown the crown's height times the sun's run from under it
                    float radius = tree.Reach * CROWN_SUN_OUTER;
                    Ellipse(sun, crown - along * (MathF.Max(tree.Crown.Y - tree.Root.Y, 0f) * run), along, radius / height, radius,
                        CROWN_SUN_INNER, CROWN_SUN_SHADE);
                }

                foreach (PlantFigure solid in figures.Solids)
                {
                    //The fence's spans are capsules post to post (a stem and no reach); everything else a sphere round its mesh
                    if (solid.Reach <= 0f)
                        Band(sky, new Vector2(solid.Root.X, solid.Root.Z), new Vector2(solid.Crown.X, solid.Crown.Z), FENCE_INNER, FENCE_OUTER, FENCE_SHADE);
                    else
                        Pool(sky, new Vector2(solid.Crown.X, solid.Crown.Z), solid.Reach * SOLID_INNER, solid.Reach * SOLID_OUTER + SOLID_MARGIN, SOLID_SHADE);
                }
            }

            //The levels: each a box of four of the finer one's, which is what the sampler's own chain would be. The outer
            //ring of the finest is left open, so a point off the map (the sampler clamps) is in the open.
            int count = 1;
            for (int size = SIZE; size > 1; size >>= 1) count++;
            var levels = new Color[count][];

            levels[0] = new Color[SIZE * SIZE];
            for (int z = 0; z < SIZE; z++)
                for (int x = 0; x < SIZE; x++)
                {
                    bool edge = x == 0 || z == 0 || x == SIZE - 1 || z == SIZE - 1;
                    int i = z * SIZE + x;
                    levels[0][i] = edge ? Color.White : new Color((byte)MathF.Round(sky[i] * 255f), (byte)MathF.Round(sun[i] * 255f), (byte)255, (byte)255);
                }

            for (int level = 1, size = SIZE >> 1; level < count; level++, size >>= 1)
            {
                Color[] finer = levels[level - 1];
                var coarser = new Color[size * size];
                int finerSize = size << 1;
                for (int z = 0; z < size; z++)
                    for (int x = 0; x < size; x++)
                    {
                        Color a = finer[(z << 1) * finerSize + (x << 1)], b = finer[(z << 1) * finerSize + (x << 1) + 1];
                        Color c = finer[((z << 1) + 1) * finerSize + (x << 1)], d = finer[((z << 1) + 1) * finerSize + (x << 1) + 1];
                        coarser[z * size + x] = new Color((byte)((a.R + b.R + c.R + d.R + 2) >> 2), (byte)((a.G + b.G + c.G + d.G + 2) >> 2), (byte)255, (byte)255);
                    }

                levels[level] = coarser;
            }

            return new MeadowShadeMap(levels);
        }

        //One pool: `shade` of the light gone out to `inner`, none at `outer`, a smoothstep between (no slope at either end,
        //so two pools that touch leave no crease)
        private static void Pool(float[] channel, Vector2 centre, float inner, float outer, float shade) =>
            Ellipse(channel, centre, Vector2.UnitX, outer, outer, MathHelper.Clamp(inner / MathF.Max(outer, 1e-4f), 0f, 0.99f), shade);

        //An ellipse of shade: gone at its rim, whole inside `inner` of the way out to it
        private static void Ellipse(float[] channel, Vector2 centre, Vector2 along, float alongRadius, float acrossRadius, float inner, float shade)
        {
            if (alongRadius <= 0f || acrossRadius <= 0f) return;

            float reach = MathF.Max(alongRadius, acrossRadius);
            Rows(centre.Y - reach, centre.Y + reach, out int z0, out int z1);
            Rows(centre.X - reach, centre.X + reach, out int x0, out int x1);
            Vector2 across = new(-along.Y, along.X);

            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 d = new Vector2(ORIGIN.X + (x + 0.5f) * TEXEL, ORIGIN.Y + (z + 0.5f) * TEXEL) - centre;
                    float a = Vector2.Dot(d, along) / alongRadius, b = Vector2.Dot(d, across) / acrossRadius;
                    Darken(channel, z * SIZE + x, MathF.Sqrt(a * a + b * b), inner, shade);
                }
        }

        private static void Band(float[] channel, Vector2 from, Vector2 to, float inner, float halfWidth, float shade)
        {
            Rows(MathF.Min(from.Y, to.Y) - halfWidth, MathF.Max(from.Y, to.Y) + halfWidth, out int z0, out int z1);
            Rows(MathF.Min(from.X, to.X) - halfWidth, MathF.Max(from.X, to.X) + halfWidth, out int x0, out int x1);
            Vector2 span = to - from;
            float length = span.LengthSquared();

            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new(ORIGIN.X + (x + 0.5f) * TEXEL, ORIGIN.Y + (z + 0.5f) * TEXEL);
                    float t = length > 1e-6f ? MathHelper.Clamp(Vector2.Dot(p - from, span) / length, 0f, 1f) : 0f;
                    Darken(channel, z * SIZE + x, Vector2.Distance(p, from + span * t) / halfWidth, inner / halfWidth, shade);
                }
        }

        //Pools over one another multiply: each takes its share of what the ones before left. `distance` is out of the rim's
        //1, `inner` where the pool is whole
        private static void Darken(float[] channel, int index, float distance, float inner, float shade)
        {
            if (distance >= 1f) return;

            float t = MathHelper.Clamp((1f - distance) / (1f - inner), 0f, 1f);
            channel[index] *= 1f - shade * t * t * (3f - 2f * t);
        }

        private static void Rows(float from, float to, out int first, out int last)
        {
            first = Math.Clamp((int)MathF.Floor((from - ORIGIN.X) / TEXEL), 0, SIZE - 1);
            last = Math.Clamp((int)MathF.Ceiling((to - ORIGIN.X) / TEXEL), 0, SIZE - 1);
        }
    }
}
