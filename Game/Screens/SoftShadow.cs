using System;

namespace BS3D.Screens
{
    /// <summary>
    /// A letter's soft shadow, made out of the letter's own coverage (#1423): what the front end's entries are read against,
    /// their slab being nearly clear. <see cref="FrontColumn.SHADOW_REACH"/> is how far it goes and why it fits the slab.
    /// <para>
    /// <b>Why not FontStashSharp's own blur</b>, which every backing of the HUD is. That one is cut at the left edge of a
    /// glyph's bitmap at about 5 % of its strength and falls off otherwise on the right than on the left: nothing to see at the
    /// strength the HUD lays it, but dark enough to carry white type over a cloud it draws an upright line beside every word, the
    /// side of a box. This one is even on every side and falls to nothing before the bitmap ends.
    /// </para>
    /// <para>
    /// Run once a letter and size, as the font rasterises it into its atlas (<c>BS3DGame</c>'s shadow font system hands it
    /// over); a frame draws the finished letters. Plain numbers, so the tests run what the menu draws.
    /// </para>
    /// </summary>
    internal static class SoftShadow
    {
        /// <summary>
        /// How dark it is: how many shadows of the plain blur's strength lie over one another. A blur alone is at most half
        /// black at a letter's edge, and it is the edge the letter is read by; two make it up to three quarters and as soft.
        /// <para>
        /// The softness and the darkness are what the owner said yes to on a painted picture (2026-12-24), and 2 is the least
        /// of the strengths tried at which the entries read no worse, over all seven scenes of the campaign, than on a 40 % slab
        /// with no shadow: at 1.5 a quarter of the places measured did (menu-look.md has the figures).
        /// </para>
        /// </summary>
        internal const float STRENGTH = 2f;

        //The blur's deviation as a share of its reach: a bell that is all but over where the reach ends
        private const float DEVIATIONS_IN_REACH = 2.5f;

        /// <summary>
        /// Turns a letter's coverage into its shadow's, in place.
        /// </summary>
        /// <param name="coverage">The letter, 0 to 255 a pixel, in a bitmap that is <paramref name="reach"/> wider than it on
        /// every side.</param>
        /// <param name="width">The bitmap's width.</param>
        /// <param name="height">The bitmap's height.</param>
        /// <param name="reach">How far the shadow goes past the letter, in pixels.</param>
        internal static void Soften(byte[] coverage, int width, int height, int reach)
        {
            if (reach < 1) return;

            //A bell lowered by what is left of it one pixel past its reach, so it meets nothing without a step
            Span<float> kernel = stackalloc float[Math.Min(reach, MAX_REACH) + 1];
            reach = kernel.Length - 1;
            float falloff = DEVIATIONS_IN_REACH / (reach + 1);
            float foot = MathF.Exp(-0.5f * DEVIATIONS_IN_REACH * DEVIATIONS_IN_REACH), sum = 0f;
            for (int d = 0; d <= reach; d++)
            {
                kernel[d] = MathF.Exp(-0.5f * d * falloff * d * falloff) - foot;
                sum += d == 0 ? kernel[d] : 2f * kernel[d];
            }

            for (int d = 0; d <= reach; d++) kernel[d] /= sum;

            //Only the letter's own rows hold anything to spread sideways
            var across = new float[width * height];
            for (int y = reach; y < height - reach; y++)
                for (int x = 0; x < width; x++)
                {
                    float light = 0f;
                    for (int d = Math.Max(-reach, -x); d <= Math.Min(reach, width - 1 - x); d++)
                        light += coverage[y * width + x + d] * kernel[Math.Abs(d)];
                    across[y * width + x] = light;
                }

            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float light = 0f;
                    for (int d = Math.Max(-reach, -y); d <= Math.Min(reach, height - 1 - y); d++)
                        light += across[(y + d) * width + x] * kernel[Math.Abs(d)];

                    float through = 1f - Math.Clamp(light / 255f, 0f, 1f);
                    coverage[y * width + x] = (byte)MathF.Round(255f * (1f - MathF.Pow(through, STRENGTH)));
                }
        }

        //Far over any reach the menu asks for (a 4K phone's), and a bound for the stack
        private const int MAX_REACH = 255;
    }
}
