using Microsoft.Xna.Framework;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// The shape of the violet veil behind the game's 3D logo (#1433): <b>the logo's own outline, blurred, and strongest at
    /// its middle</b>. The lines and the badge's disc are laid as flat shapes in the block's space, softened by a Gaussian
    /// of <see cref="BLUR"/> cap heights, and weighed by a second, wide one about the block's middle (<see cref="CENTRE"/>).
    /// <see cref="TitleWordmark"/> bakes it into a texture once, at load, and both render paths lay that one texture: the
    /// desktop's resolve through <c>PostProcessPipeline.TitleVeil</c>, the Potato path as a sprite.
    /// <para>
    /// <b>Why not an ellipse over the block's box</b>: the lines differ in width, so an ellipse is at its strongest beside the
    /// badge, where the box is empty. Its strong part lay on the scene there, on the hanging cluster and the horizon, and
    /// read as fog, while the letters covered most of what was meant to stand behind them.
    /// </para>
    /// <para>No graphics device in it, so <c>VeilShapeTests</c> holds the shape itself.</para>
    /// </summary>
    internal static class VeilShape
    {
        /// <summary>
        /// The blur, a Gaussian's sigma in cap heights: how close round the letters the veil ends. At one line's height of
        /// blur the outline is no longer readable as one (a tighter blur read as a glow round the letters, which the logo
        /// does not wear, #1376), and the veil is gone about a letter and a half from the ink.
        /// </summary>
        internal const float BLUR = 0.65f;

        /// <summary>
        /// The radius, in the block's half-extents, of the Gaussian exp(-d²) that carries the strength to the middle: half of
        /// it is left at the block's edge, so the ends of the lines fade before their outline does.
        /// </summary>
        internal const float CENTRE = 1.2f;

        /// <summary>Texels a side. The narrowest feature is <see cref="BLUR"/>, about eight texels here, so bilinear steps do not show.</summary>
        internal const int SIZE = 128;

        /// <summary>How many sigmas past the block the square reaches, where the blur has nothing left.</summary>
        private const float MARGIN = 3f;

        /// <summary>
        /// The veil's weight over a square <see cref="SIZE"/> texels a side, row by row from the top: 1 where it is strongest,
        /// falling smoothly to exactly 0 at the square's edge, so the quad never shows.
        /// </summary>
        /// <param name="lines">The lines' ink as rectangles in block space (cap heights, x right, y up, about the block's
        /// middle): minimum corner in X and Y, maximum in Z and W.</param>
        /// <param name="disc">The badge's disc: its centre in X and Y, its radius in Z; zero for none.</param>
        /// <param name="halfBlock">The block's half-extents.</param>
        /// <param name="halfSquare">Half of what the square covers of block space.</param>
        internal static float[] Weights(ReadOnlySpan<Vector4> lines, Vector3 disc, Vector2 halfBlock, out Vector2 halfSquare)
        {
            halfSquare = halfBlock + new Vector2(MARGIN * BLUR);
            Vector2 texel = 2f * halfSquare / SIZE;

            float[] weights = new float[SIZE * SIZE];
            for (int row = 0; row < SIZE; row++)
                for (int column = 0; column < SIZE; column++)
                {
                    Vector2 p = At(column, row, halfSquare, texel);
                    bool ink = Vector2.DistanceSquared(p, new Vector2(disc.X, disc.Y)) < disc.Z * disc.Z;
                    foreach (Vector4 line in lines)
                        ink |= p.X > line.X && p.Y > line.Y && p.X < line.Z && p.Y < line.W;

                    weights[row * SIZE + column] = ink ? 1f : 0f;
                }

            Blur(weights, BLUR / texel.X, 1);
            Blur(weights, BLUR / texel.Y, SIZE);

            float peak = 0f, edge = 0f;
            for (int row = 0; row < SIZE; row++)
                for (int column = 0; column < SIZE; column++)
                {
                    Vector2 d = At(column, row, halfSquare, texel) / (halfBlock * CENTRE);
                    float weight = weights[row * SIZE + column] *= MathF.Exp(-d.LengthSquared());

                    peak = MathF.Max(peak, weight);
                    if (row == 0 || column == 0 || row == SIZE - 1 || column == SIZE - 1) edge = MathF.Max(edge, weight);
                }

            for (int i = 0; i < weights.Length; i++)
                weights[i] = MathF.Max(0f, (weights[i] - edge) / (peak - edge));

            return weights;
        }

        /// <summary>The middle of a texel in block space.</summary>
        private static Vector2 At(int column, int row, Vector2 halfSquare, Vector2 texel) =>
            new((column + 0.5f) * texel.X - halfSquare.X, halfSquare.Y - (row + 0.5f) * texel.Y);

        /// <summary>One pass of a separable Gaussian over the square, along its rows (a stride of 1) or its columns.</summary>
        private static void Blur(float[] weights, float sigma, int stride)
        {
            int reach = (int)MathF.Ceiling(MARGIN * sigma);
            float[] kernel = new float[reach + 1];
            float sum = 0f;
            for (int k = 0; k <= reach; k++)
            {
                kernel[k] = MathF.Exp(-0.5f * k * k / (sigma * sigma));
                sum += k == 0 ? kernel[k] : 2f * kernel[k];
            }

            float[] line = new float[SIZE];
            int across = stride == 1 ? SIZE : 1;
            for (int l = 0; l < SIZE; l++)
            {
                for (int i = 0; i < SIZE; i++) line[i] = weights[l * across + i * stride];

                for (int i = 0; i < SIZE; i++)
                {
                    float total = 0f;
                    for (int k = -reach; k <= reach; k++)
                        if (i + k >= 0 && i + k < SIZE) total += line[i + k] * kernel[Math.Abs(k)];

                    weights[l * across + i * stride] = total / sum;
                }
            }
        }
    }
}
