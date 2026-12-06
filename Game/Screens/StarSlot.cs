using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// One slot of the result page's star rating (#1306): an earned star in its tier's colour over a soft glow of the same
    /// colour, or an empty slot. A <c>Label</c> draws one flat colour and its own line box, which is why this is a widget of
    /// its own (the owner, 2026-12-05: the stars were small and flat, and the empty fourth slot hard to read).
    /// <para>
    /// <b>The slot is the star's ink wide and the caller's height tall</b>, not the face's line box: Inter's line box is
    /// nearly twice the star's ink, so a label held the row at 85 px for a 45 px star at 1080 rows. Drawn at the old
    /// row's height, a star half as large again costs the page no height, which is its budget (level-picker-and-result.md).
    /// </para>
    /// <para>
    /// <b>The empty slot is a dark star with a light edge</b>: the dark fill reads over a bright sky (the aurora's, where the
    /// old grey outline all but vanished) and the edge over a dark one. The punch is the widget's own <c>Scale</c>, as the
    /// labels' was, so the glow punches with its star.
    /// </para>
    /// </summary>
    internal sealed class StarSlot : Widget
    {
        /// <summary>Whether this slot holds an earned star, drawn in <see cref="Tint"/>, or is the empty slot.</summary>
        public bool Earned { get; set; }

        /// <summary>The earned star's colour, the tier's (<c>BS3DGame.StarTierColor</c>).</summary>
        public Color Tint { get; set; } = BS3DGame.MENU_TEXT;

        /// <summary>How strong the glow behind an earned star is: 0 none, 1 at rest, more at the strike.</summary>
        public float Glow { get; set; }

        /// <summary>The glow's side over the star's: it reaches about half a star past each tip, softly.</summary>
        internal const float GLOW_SPAN = 2.2f;

        /// <summary>The glow's strength at rest, as a share of the tier's colour; soft, the owner's word ("jemný glow").</summary>
        internal const float GLOW_STRENGTH = 0.42f;

        /// <summary>
        /// How much of the glow covers what is behind it rather than adding to it: under 1, so over a bright sky the glow
        /// brightens a little rather than painting the sky the tier's colour (premultiplied colour over a smaller alpha).
        /// </summary>
        private const float GLOW_COVER = 0.6f;

        /// <summary>The empty slot's fill: black at this share, premultiplied, so a bright sky behind it darkens to a socket.</summary>
        private static readonly Color SLOT_FILL = new(0, 0, 0, 110);

        /// <summary>The empty slot's edge: the aside grey, a step over <c>STAR_EMPTY</c>, so it reads over a dark scene too.</summary>
        private static readonly Color SLOT_EDGE = BS3DGame.MENU_TEXT_DIM;

        /// <summary>The glow's texture side in pixels: soft enough that a scale up to several hundred pixels shows no steps.</summary>
        private const int GLOW_TEXTURE_SIDE = 128;

        private static Texture2D _glow;

        private readonly SpriteFontBase _font;
        private readonly string _filled, _hollow;
        private readonly Vector2 _filledInk, _hollowInk;
        private readonly int _inkSide;

        /// <param name="font">The face the star is drawn in (Inter: the display face has no ★).</param>
        /// <param name="filled">The filled star's glyph.</param>
        /// <param name="hollow">The hollow star's glyph, the empty slot's edge.</param>
        /// <param name="height">The slot's height: the row's, whatever the star's size.</param>
        public StarSlot(SpriteFontBase font, char filled, char hollow, int height)
        {
            _font = font;
            _filled = filled.ToString();
            _hollow = hollow.ToString();

            Bounds filledInk = font.TextBounds(_filled, Vector2.Zero);
            Bounds hollowInk = font.TextBounds(_hollow, Vector2.Zero);
            _filledInk = new Vector2((filledInk.X + filledInk.X2) * 0.5f, (filledInk.Y + filledInk.Y2) * 0.5f);
            _hollowInk = new Vector2((hollowInk.X + hollowInk.X2) * 0.5f, (hollowInk.Y + hollowInk.Y2) * 0.5f);
            _inkSide = (int)MathF.Ceiling(MathF.Max(filledInk.X2 - filledInk.X, filledInk.Y2 - filledInk.Y));

            Width = _inkSide;
            Height = Math.Max(height, 1);
            VerticalAlignment = VerticalAlignment.Center;

            //About its own centre, or a star punching in from 2.4x would swing in from its top-left corner and shoulder the
            //row along instead of growing in place
            TransformOrigin = new Vector2(0.5f, 0.5f);
        }

        /// <summary>The star's ink side in pixels: what the slot is wide, and what the glow is measured from.</summary>
        public int InkSide => _inkSide;

        public override void InternalRender(RenderContext context)
        {
            Rectangle bounds = ActualBounds;
            Vector2 centre = new(bounds.X + bounds.Width * 0.5f, bounds.Y + bounds.Height * 0.5f);

            if (!Earned)
            {
                context.DrawString(_font, _filled, Snap(centre - _filledInk), SLOT_FILL, 0f);
                context.DrawString(_font, _hollow, Snap(centre - _hollowInk), SLOT_EDGE, 0f);
                return;
            }

            if (Glow > 0f)
            {
                EnsureGlow();
                float k = GLOW_STRENGTH * Glow;
                Color glow = new(
                    (int)MathF.Min(255f, Tint.R * k),
                    (int)MathF.Min(255f, Tint.G * k),
                    (int)MathF.Min(255f, Tint.B * k),
                    (int)MathF.Min(255f, 255f * k * GLOW_COVER));

                int side = (int)MathF.Round(_inkSide * GLOW_SPAN);
                context.Draw(_glow, new Rectangle((int)MathF.Round(centre.X - side * 0.5f), (int)MathF.Round(centre.Y - side * 0.5f),
                    side, side), glow);
            }

            context.DrawString(_font, _filled, Snap(centre - _filledInk), Tint, 0f);
        }

        private static Vector2 Snap(Vector2 at) => new(MathF.Round(at.X), MathF.Round(at.Y));

        /// <summary>
        /// The glow's texture, made once: premultiplied white whose coverage falls from the centre to nothing at the edge as
        /// <c>(1 - r²)³</c>, a bump with no visible rim at any scale. A texture outlives a device reset, as FlatBrush's texel does.
        /// </summary>
        private static void EnsureGlow()
        {
            if (_glow != null && !_glow.IsDisposed) return;

            Color[] pixels = new Color[GLOW_TEXTURE_SIDE * GLOW_TEXTURE_SIDE];
            float half = GLOW_TEXTURE_SIDE * 0.5f;
            for (int y = 0; y < GLOW_TEXTURE_SIDE; y++)
                for (int x = 0; x < GLOW_TEXTURE_SIDE; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float fall = MathF.Max(0f, 1f - (dx * dx + dy * dy));
                    byte a = (byte)MathF.Round(255f * fall * fall * fall);
                    pixels[y * GLOW_TEXTURE_SIDE + x] = new Color(a, a, a, a);
                }

            _glow = new Texture2D(MyraEnvironment.GraphicsDevice, GLOW_TEXTURE_SIDE, GLOW_TEXTURE_SIDE);
            _glow.SetData(pixels);
        }
    }
}
