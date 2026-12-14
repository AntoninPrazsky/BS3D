using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using System;
using System.Collections.Generic;

namespace BS3D
{
    /// <summary>
    /// A slab with rounded corners, a thin glass edge and, on a plate, a sheen down from its top and a shade up from its foot
    /// (#1305): the menu's plates and every entry. The owner's note on the CLEARED page (2026-12-05) read the square,
    /// borderless grey panels as a debug overlay and asked for softly rounded corners, a thin translucent frame lightly in
    /// the scene's colours, and a glassier, deeper character. Myra 1.6.3 has no rounded brush, and a nine-slice region keeps
    /// its corners at the texture's pixel size whatever the menu's scale, so this draws its own.
    /// <para>
    /// <b>How it is drawn.</b> The fill is <see cref="FlatBrush"/>'s texel over the straight parts and the four quarters of an
    /// antialiased disc at the corners. The edge is a ring of <see cref="EDGE_UNITS"/> round the same outline, lighter along
    /// the top than along the foot, the sides ramping between the two: a rim catching light from above, as a pane does. The
    /// sheen is light ADDED without blocking any (a premultiplied colour of alpha 0), the shade is black that blocks without
    /// adding any; together they make the slab lighter at the top and deeper at the foot. Every colour is premultiplied, as
    /// every brush of the menu is (menu-look.md, "Brushes are premultiplied"), and the textures are white coverage, so the
    /// tint a widget draws with multiplies them exactly as it multiplies <see cref="FlatBrush"/>'s texel.
    /// </para>
    /// <para>
    /// <b>Shared state, set by the host and read as the slab is drawn</b>, so a brush stays one built-once recipe (the focus
    /// highlight swaps the menu's brushes by identity, and a brush per frame is an allocation per entry): <see cref="Scale"/>,
    /// the menu's design units to pixels, so the corners grow with the type; and <see cref="EdgeTintTop"/>,
    /// <see cref="EdgeTintFoot"/> and <see cref="EdgeFootGain"/>, the scene's hues the edges are laid in. A slab smaller
    /// than two radii takes the largest radius it holds.
    /// </para>
    /// </summary>
    internal sealed class RoundedBrush : IBrush
    {
        /// <summary>Pixels per design unit of the menu; set by <c>BS3DGame.ApplyMenuLayout</c> with the menu's scale.</summary>
        internal static float Scale = 0.5f;

        /// <summary>
        /// What the edge along the top is multiplied by, and what the edge along the foot is: white, or the scene's hue laid
        /// lightly over it (<c>BS3DGame.ApplySkyLighting</c>, <see cref="SceneEdgeTint"/>), the sides ramping from one to the
        /// other. One hue on both in every scene but the neon city, which lays its own pair, cyan along the top and magenta
        /// along the foot, as neon tubes come in pairs (#1368). The fill is never tinted: the slab's tone is what the type
        /// is read against.
        /// </summary>
        internal static Color EdgeTintTop = Color.White, EdgeTintFoot = Color.White;

        /// <summary>
        /// What the foot's light is multiplied by before its tint: 1, or more where the foot carries a colour of its own that
        /// has to read (#1368). The foot is a quarter of the top's light, a rim lit from above, and a quarter of a magenta
        /// line is no line; a foot that adds no light (the primary action's dark lip) stays dark at any gain.
        /// </summary>
        internal static float EdgeFootGain = 1f;

        /// <summary>
        /// The edge's width, in design units: 6, three pixels at 1080 lines, four and a half at 1600, six at 2160 (#1326, the
        /// owner's "a little thicker" on #1305's 3; 4.5 measured a quarter of a pixel thicker at 1080 lines, which nobody
        /// could see). Drawn to a quarter of a pixel, its last pixel antialiased: rounded to whole pixels, 3 had come out 2
        /// at 1080 lines and at 1600 alike, so one width read thicker at one height than at another.
        /// </summary>
        internal const float EDGE_UNITS = 6f;

        //How far down a plate the sheen reaches and how far up the shade, as shares of its height
        private const float SHEEN_SHARE = 0.45f;
        private const float SHADE_SHARE = 0.45f;

        //Per (radius, edge in quarter pixels): a disc 2r across and a ring of the edge's width round it, white coverage,
        //made on first use. A texture outlives a device reset; the sizes in use are a handful (each radius at the menu's
        //scale, and a small slab's own).
        private static readonly Dictionary<long, (Texture2D Disc, Texture2D Ring)> _corners = new();

        //A vertical ramp of coverage, 1 at its top to 0 at its foot, and its mirror. Long enough that a sub-range of it, cut
        //where a corner ends, is off by under half a percent of the colour it carries.
        private static Texture2D _rampDown, _rampUp;

        private const int RAMP_TEXELS = 256;

        private readonly Color _fill, _edgeTop, _edgeBottom, _sheen, _shade;
        private readonly int _radiusUnits;

        /// <param name="fill">The slab, premultiplied.</param>
        /// <param name="radiusUnits">The corners' radius in design units.</param>
        /// <param name="edgeTop">The edge along the top, premultiplied; default for no edge.</param>
        /// <param name="edgeBottom">The edge along the foot, premultiplied.</param>
        /// <param name="sheen">Light added at the top, fading by <see cref="SHEEN_SHARE"/> of the height (alpha 0: it blocks nothing).</param>
        /// <param name="shade">Black blocked at the foot, fading by <see cref="SHADE_SHARE"/> of the height up.</param>
        public RoundedBrush(Color fill, int radiusUnits, Color edgeTop = default, Color edgeBottom = default,
            Color sheen = default, Color shade = default)
        {
            _fill = fill;
            _radiusUnits = radiusUnits;
            _edgeTop = edgeTop;
            _edgeBottom = edgeBottom;
            _sheen = sheen;
            _shade = shade;
        }

        /// <summary>
        /// The edges' tint for a scene whose accent is <paramref name="accent"/> (linear, its brightest channel 1, as
        /// <c>SkyLightRig.PresentedAccent</c> gives it): white moved <paramref name="share"/> of the way to the accent in
        /// display terms. Lightly, as asked: the rim stays a light line over every backdrop and only leans into the hue.
        /// </summary>
        internal static Color SceneEdgeTint(Vector3 accent, float share)
        {
            Vector3 display = Prazsky.Core.Tools.ColorSpace.LinearToSrgb(Vector3.Clamp(accent, Vector3.Zero, Vector3.One));
            return new Color(Vector3.Lerp(Vector3.One, display, share));
        }

        public void Draw(RenderContext context, Rectangle dest, Color color)
        {
            int x = dest.X, y = dest.Y, w = dest.Width, h = dest.Height;
            if (w <= 0 || h <= 0) return;

            Color fill = Tint(_fill, color);
            int r = Math.Min((int)MathF.Round(_radiusUnits * Scale), Math.Min(w, h) / 2);

            if (r < 2)
            {
                FlatBrush.Fill(context, dest, fill);
                return;
            }

            //The edge to a quarter pixel: e whole pixels and a last one of coverage part, drawn as the same colour scaled
            int quarters = Math.Clamp((int)MathF.Round(EDGE_UNITS * Scale * 4f), 4, 4 * r - 4);
            int e = quarters / 4;
            float part = (quarters % 4) / 4f;
            (Texture2D disc, Texture2D ring) = Corners(r, quarters);

            bool edged = _edgeTop != default || _edgeBottom != default;
            Color top = Tint(EdgeLight(_edgeTop, EdgeTintTop, 1f), color), bottom = Tint(EdgeLight(_edgeBottom, EdgeTintFoot, EdgeFootGain), color);
            Color sheen = Tint(_sheen, color), shade = Tint(_shade, color);
            int sheenReach = _sheen == default ? 0 : (int)(h * SHEEN_SHARE);
            int shadeReach = _shade == default ? 0 : (int)(h * SHADE_SHARE);

            //Drawn texture by texture (the texel, the disc, the two ramps, the ring): SpriteBatch starts a new draw call on
            //every change of texture, so a slab is at most five calls where drawn part by part it was a dozen and more, on every
            //entry of a page. The order inside each pass keeps every overlap that matters (the fill under everything, the
            //ring last); the sheen and the shade are faint enough over the edge's straight runs that which lies on top does
            //not show.

            //The texel: the fill's middle full height and its two sides between the corners, then the edge's straight runs
            FlatBrush.Fill(context, new Rectangle(x + r, y, w - 2 * r, h), fill);
            FlatBrush.Fill(context, new Rectangle(x, y + r, r, h - 2 * r), fill);
            FlatBrush.Fill(context, new Rectangle(x + w - r, y + r, r, h - 2 * r), fill);

            if (edged)
            {
                FlatBrush.Fill(context, new Rectangle(x + r, y, w - 2 * r, e), top);
                FlatBrush.Fill(context, new Rectangle(x + r, y + h - e, w - 2 * r, e), bottom);

                if (part > 0f)
                {
                    FlatBrush.Fill(context, new Rectangle(x + r, y + e, w - 2 * r, 1), Scaled(top, part));
                    FlatBrush.Fill(context, new Rectangle(x + r, y + h - e - 1, w - 2 * r, 1), Scaled(bottom, part));
                }
            }

            //The disc: the fill's corners, then the sheen's and the shade's at their ramp's value half-way into a corner
            Quarters(context, disc, x, y, w, h, r, fill, fill, upper: true, lower: true);
            if (sheenReach > r) Quarters(context, disc, x, y, w, h, r, Scaled(sheen, 1f - 0.5f * r / sheenReach), default, upper: true, lower: false);
            if (shadeReach > r) Quarters(context, disc, x, y, w, h, r, default, Scaled(shade, 1f - 0.5f * r / shadeReach), upper: false, lower: true);

            if (sheenReach > 0 || shadeReach > 0 || edged) EnsureRamps();

            //The ramp down: the sheen from the top (the sides off the sub-range under the corners), the edge's sides in the top's tone
            if (sheenReach > 0)
            {
                context.Draw(_rampDown, new Rectangle(x + r, y, w - 2 * r, sheenReach), sheen);

                if (sheenReach > r)
                {
                    int from = RAMP_TEXELS * r / sheenReach;
                    var range = new Rectangle(0, from, 1, RAMP_TEXELS - from);
                    context.Draw(_rampDown, new Rectangle(x, y + r, r, sheenReach - r), range, sheen);
                    context.Draw(_rampDown, new Rectangle(x + w - r, y + r, r, sheenReach - r), range, sheen);
                }
            }

            var left = new Rectangle(x, y + r, e, h - 2 * r);
            var right = new Rectangle(x + w - e, y + r, e, h - 2 * r);
            var leftPart = new Rectangle(x + e, y + r, 1, h - 2 * r);
            var rightPart = new Rectangle(x + w - e - 1, y + r, 1, h - 2 * r);

            if (edged)
            {
                context.Draw(_rampDown, left, top);
                context.Draw(_rampDown, right, top);

                if (part > 0f)
                {
                    context.Draw(_rampDown, leftPart, Scaled(top, part));
                    context.Draw(_rampDown, rightPart, Scaled(top, part));
                }
            }

            //The ramp up: the shade from the foot, the edge's sides in the foot's tone
            if (shadeReach > 0)
            {
                context.Draw(_rampUp, new Rectangle(x + r, y + h - shadeReach, w - 2 * r, shadeReach), shade);

                if (shadeReach > r)
                {
                    var range = new Rectangle(0, 0, 1, RAMP_TEXELS - RAMP_TEXELS * r / shadeReach);
                    context.Draw(_rampUp, new Rectangle(x, y + h - shadeReach, r, shadeReach - r), range, shade);
                    context.Draw(_rampUp, new Rectangle(x + w - r, y + h - shadeReach, r, shadeReach - r), range, shade);
                }
            }

            if (!edged) return;

            context.Draw(_rampUp, left, bottom);
            context.Draw(_rampUp, right, bottom);

            if (part > 0f)
            {
                context.Draw(_rampUp, leftPart, Scaled(bottom, part));
                context.Draw(_rampUp, rightPart, Scaled(bottom, part));
            }

            //The ring: the edge's corners
            Quarters(context, ring, x, y, w, h, r, top, bottom, upper: true, lower: true);
        }

        //The corners of a 2r texture: the upper two in one colour and the lower two in another, each pair only where asked
        private static void Quarters(RenderContext context, Texture2D texture, int x, int y, int w, int h, int r,
            Color upperColor, Color lowerColor, bool upper, bool lower)
        {
            if (upper)
            {
                context.Draw(texture, new Rectangle(x, y, r, r), new Rectangle(0, 0, r, r), upperColor);
                context.Draw(texture, new Rectangle(x + w - r, y, r, r), new Rectangle(r, 0, r, r), upperColor);
            }

            if (lower)
            {
                context.Draw(texture, new Rectangle(x, y + h - r, r, r), new Rectangle(0, r, r, r), lowerColor);
                context.Draw(texture, new Rectangle(x + w - r, y + h - r, r, r), new Rectangle(r, r, r, r), lowerColor);
            }
        }

        //An edge's colour in the scene's hue: its light (RGB) multiplied by the gain and the tint, its blocking (alpha) left as
        //it is. At a gain of 1 the integer arithmetic every scene's edges were measured with (menu-look.md)
        private static Color EdgeLight(Color edge, Color tint, float gain)
        {
            if (gain != 1f) edge = new Color((int)MathF.Min(255f, edge.R * gain), (int)MathF.Min(255f, edge.G * gain),
                (int)MathF.Min(255f, edge.B * gain), edge.A);

            return tint == Color.White
                ? edge
                : new Color(edge.R * tint.R / 255, edge.G * tint.G / 255, edge.B * tint.B / 255, edge.A);
        }

        //FlatBrush's arithmetic: the brush's colour scaled channel by channel by the tint the widget draws with
        private static Color Tint(Color brush, Color tint) => tint == Color.White
            ? brush
            : new Color(brush.R * tint.R / 255, brush.G * tint.G / 255, brush.B * tint.B / 255, brush.A * tint.A / 255);

        private static Color Scaled(Color c, float share) =>
            new((int)(c.R * share), (int)(c.G * share), (int)(c.B * share), (int)(c.A * share));

        //The ring's width is in quarter pixels, as the edge is drawn
        private static (Texture2D, Texture2D) Corners(int r, int quarters)
        {
            long key = ((long)r << 16) | (uint)quarters;
            float e = quarters / 4f;

            if (_corners.TryGetValue(key, out var pair)) return pair;

            int size = 2 * r;
            var disc = new Color[size * size];
            var ring = new Color[size * size];

            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float d = Vector2.Distance(new Vector2(i + 0.5f, j + 0.5f), new Vector2(r, r));
                    float outer = Coverage(r - d);
                    float inner = Coverage(r - e - d);
                    disc[j * size + i] = White(outer);
                    ring[j * size + i] = White(Math.Max(0f, outer - inner));
                }

            pair = (Texture(size, size, disc), Texture(size, size, ring));
            _corners[key] = pair;

            return pair;
        }

        //A pixel's share inside an edge this far from its centre, over one pixel of antialiasing
        private static float Coverage(float inside) => Math.Clamp(inside + 0.5f, 0f, 1f);

        private static Color White(float coverage)
        {
            byte c = (byte)MathF.Round(coverage * 255f);
            return new Color(c, c, c, c);
        }

        private static void EnsureRamps()
        {
            if (_rampDown != null) return;

            var down = new Color[RAMP_TEXELS];
            var up = new Color[RAMP_TEXELS];

            for (int i = 0; i < RAMP_TEXELS; i++)
            {
                float t = (i + 0.5f) / RAMP_TEXELS;
                down[i] = White(1f - t);
                up[i] = White(t);
            }

            _rampDown = Texture(1, RAMP_TEXELS, down);
            _rampUp = Texture(1, RAMP_TEXELS, up);
        }

        private static Texture2D Texture(int width, int height, Color[] texels)
        {
            var texture = new Texture2D(MyraEnvironment.GraphicsDevice, width, height);
            texture.SetData(texels);
            return texture;
        }
    }
}
