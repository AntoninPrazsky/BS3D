using Microsoft.Xna.Framework;
using System;
using System.Runtime.CompilerServices;

namespace BS3D.Screens
{
    /// <summary>
    /// The power-ups' pictograms (#991): one picture a power-up, so the stock reads at a glance anywhere it is shown, drawn
    /// procedurally as a signed distance at whatever pixel size it is asked for, so a chip at 40 pixels and a card at 400 are
    /// both crisp and are the same drawing. Each tells its kind by shape before colour: the Prism a glass prism with one
    /// beam going in and a fan of beams coming out (#1273), the Cut the Cutter's own saw blade.
    /// <para>
    /// Coordinates run 0 to 1 across the picture and 0 to 1 down it; a distance is in the same units, negative inside.
    /// </para>
    /// <para>
    /// <b>Written for cold code</b> (#1146): plain floats and <see cref="MathF"/> only, nothing worked out per sample that
    /// can be worked out once,
    /// and the loops <see cref="MethodImplOptions.AggressiveOptimization"/>, so they are compiled optimised at their first call.
    /// The bake runs once a size, so it never runs warm: on the desktop a version written with MonoGame's
    /// <see cref="Vector2"/> took 24 ms for three pairs (the set had three pictures then) at 3840x1581 at tier 0 and 12-14 ms
    /// from ReadyToRun code (the kind the Pi runs), which cannot inline MonoGame's methods, against 6-8 ms warm; written this
    /// way it took about 3 ms in all three cases. It draws the same pixels as the <see cref="Vector2"/> form:
    /// the same float operations in the same order (<c>PowerupPictogramTests</c> keeps that form and holds this one to it).
    /// </para>
    /// </summary>
    internal static class PowerupPictograms
    {
        /// <summary>
        /// The drawing's version, which names every pictogram kept on disk (<see cref="PictogramCache"/>): <b>raise it with any
        /// change to what the raster draws</b> (a shape, a constant, the falloff, the sampling), or a player's cache keeps
        /// showing the old pictures. <c>PowerupPictogramTests</c> pins the drawing's coverage to it and fails on such a change.
        /// </summary>
        internal const int RASTER_VERSION = 2;

        //Half the thickness of the prism's outline, and half a beam's
        private const float STROKE = 0.055f;
        private const float BEAM = 0.03f;

        //Samples a pixel, a side
        private const int SUB = 4;

        /// <summary>The signed distance from (<paramref name="x"/>, <paramref name="y"/>) to <paramref name="kind"/>'s picture.</summary>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        internal static float Distance(PowerupKind kind, float x, float y) => kind switch
        {
            PowerupKind.Prism => Prism(x, y),
            PowerupKind.Cut => Cut(x, y),
            _ => 1f,
        };

        /// <summary>
        /// The picture as premultiplied white coverage, <paramref name="size"/> pixels across with <paramref name="pad"/>
        /// clear pixels round it. <paramref name="soft"/> pixels of falloff outside the outline make the backing a chip's text
        /// stands on (its blur), 0 the crisp picture itself. Sampled four by four inside every pixel.
        /// </summary>
        internal static Color[] Raster(PowerupKind kind, int size, int pad, float soft)
        {
            int side = size + 2 * pad;
            var pixels = new Color[side * side];
            if (soft > 0f) Bake(kind, size, pad, soft, null, pixels);
            else Bake(kind, size, pad, 0f, pixels, null);
            return pixels;
        }

        /// <summary>
        /// The crisp picture and its backing of <paramref name="soft"/> pixels at once (#1095), each exactly what
        /// <see cref="Raster"/> gives: they are drawn from the same distances, which are the whole of the cost.
        /// </summary>
        internal static (Color[] Picture, Color[] Backing) RasterWithBacking(PowerupKind kind, int size, int pad, float soft)
        {
            int side = size + 2 * pad;
            var picture = new Color[side * side];
            var backing = new Color[side * side];
            Bake(kind, size, pad, soft, picture, backing);
            return (picture, backing);
        }

        //The picture into `sharp` and the backing into `blurred`, either of them null for none: rows in parallel, each pixel's
        //samples in the same order as ever, so the result does not depend on how the rows were shared out
        private static void Bake(PowerupKind kind, int size, int pad, float soft, Color[] sharp, Color[] blurred) =>
            System.Threading.Tasks.Parallel.For(0, size + 2 * pad, y => BakeRow(kind, size, pad, soft, sharp, blurred, y));

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void BakeRow(PowerupKind kind, int size, int pad, float soft, Color[] sharp, Color[] blurred, int y)
        {
            int side = size + 2 * pad;
            for (int x = 0; x < side; x++)
            {
                float sharpCover = 0f, blurredCover = 0f;
                for (int sy = 0; sy < SUB; sy++)
                    for (int sx = 0; sx < SUB; sx++)
                    {
                        float px = (x - pad + (sx + 0.5f) / SUB) / size, py = (y - pad + (sy + 0.5f) / SUB) / size;
                        float d = Distance(kind, px, py) * size;
                        sharpCover += Clamp01(0.5f - d);
                        if (blurred != null) blurredCover += 1f - Smooth(-0.5f, soft, d);
                    }
                if (sharp != null) sharp[x + side * y] = Coverage(sharpCover / (SUB * SUB));
                if (blurred != null) blurred[x + side * y] = Coverage(blurredCover / (SUB * SUB));
            }
        }

        private static Color Coverage(float cover)
        {
            byte a = (byte)MathF.Round(cover * 255f);
            return new Color(a, a, a, a);
        }

        //--- The pictures -------------------------------------------------------------------------------------------------

        //A prism seen end-on: a triangle's outline, one beam meeting its left face and a fan of three leaving its right.
        //An outline and not a solid: at chip size the hole is what tells glass from an arrowhead, and the fan's three
        //beams are spread far enough at their ends to stay three (a third of the square apart at the right edge).
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static float Prism(float x, float y)
        {
            float d = MathF.Abs(Triangle(x, y, 0.40f, 0.16f, 0.12f, 0.80f, 0.68f, 0.80f)) - STROKE;
            d = MathF.Min(d, Segment(x, y, 0.05f, 0.62f, 0.26f, 0.52f) - BEAM);
            d = MathF.Min(d, Segment(x, y, 0.56f, 0.50f, 0.94f, 0.33f) - BEAM);
            d = MathF.Min(d, Segment(x, y, 0.57f, 0.53f, 0.95f, 0.52f) - BEAM);
            d = MathF.Min(d, Segment(x, y, 0.58f, 0.56f, 0.94f, 0.71f) - BEAM);
            return d;
        }

        //A saw blade: a disc with ten hooked teeth and a hole for its arbor
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static float Cut(float x, float y)
        {
            float qx = x - 0.5f, qy = y - 0.5f;
            float r = MathF.Sqrt((qx * qx) + (qy * qy));
            float angle = MathF.Atan2(qy, qx);
            const int TEETH = 10;
            float tooth = angle / MathHelper.TwoPi * TEETH;
            tooth -= MathF.Floor(tooth);
            float outer = 0.33f + 0.11f * tooth;
            //The outline's distance, shrunk where it slopes, so the antialiasing is even along the teeth's long edges
            float d = (r - outer) / MathF.Sqrt(1f + MathF.Pow(0.11f * TEETH / MathHelper.TwoPi / MathF.Max(r, 0.05f), 2f) * 0.35f);
            return MathF.Max(d, 0.1f - r);
        }

        //--- Primitives ---------------------------------------------------------------------------------------------------

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Length(float x, float y) => MathF.Sqrt((x * x) + (y * y));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Segment(float x, float y, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Clamp01((((x - ax) * abx) + ((y - ay) * aby)) / ((abx * abx) + (aby * aby)));
            return Length(x - (ax + abx * t), y - (ay + aby * t));
        }

        //A triangle's signed distance: negative inside
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Triangle(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d = MathF.Min(Segment(x, y, ax, ay, bx, by), MathF.Min(Segment(x, y, bx, by, cx, cy), Segment(x, y, cx, cy, ax, ay)));
            float s0 = Cross(bx - ax, by - ay, x - ax, y - ay), s1 = Cross(cx - bx, cy - by, x - bx, y - by), s2 = Cross(ax - cx, ay - cy, x - cx, y - cy);
            bool inside = (s0 >= 0f && s1 >= 0f && s2 >= 0f) || (s0 <= 0f && s1 <= 0f && s2 <= 0f);
            return inside ? -d : d;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Cross(float ax, float ay, float bx, float by) => ax * by - ay * bx;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Clamp01(float value)
        {
            value = value > 1f ? 1f : value;
            return value < 0f ? 0f : value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
