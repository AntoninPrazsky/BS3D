using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>The "NEW BEST" of the result page: a gold badge struck onto the page</b> (#926's moment, #1307's look). The word is engraved in a
    /// dark tone on a pill of polished gold with a thin dark rim; a soft sheen crosses the metal now and then; a handful of large sparkles
    /// leave its rim as it lands, and one glint at a time catches the light on it after. What it does and when is
    /// <see cref="NewBestCelebration"/>'s, pure and tested; this draws it.
    /// <para>
    /// <b>It stands where a widget reserves its place and is drawn over the page</b> (<see cref="MenuPage.DrawOverUi"/>), not by Myra: the
    /// bounce overshoots a neighbouring line on purpose. The tree holds an empty widget of exactly the badge's size (<see cref="SlotWidth"/>,
    /// <see cref="SlotHeight"/>), so the layout under it is the finished one from the first frame and nothing shuffles when it lands.
    /// </para>
    /// <para>
    /// <b>The metal is a texture baked once for the badge's size</b>: the pill's edge antialiased from its exact distance, the gold of
    /// <see cref="NewBestCelebration.Gold"/> down it and the rim. A frame draws it, the sheen as narrow slices of the pill's own mask (so the
    /// band stops at the pill's edge with no stencil), the word twice and the sparkles, all through <c>SpriteBatch</c>: no shader, so Potato and
    /// GamePi draw it as they draw the rest of the page, and no allocation.
    /// </para>
    /// </summary>
    internal sealed class NewBestBanner
    {
        /// <summary>
        /// The word's size, in design units (the menu's 2160 scale): the heading role, 124, where #926's rainbow word was 200. A badge says
        /// it in its metal and its place, not in its size (#1307: calmer).
        /// </summary>
        public const int FONT_DESIGN = 124;

        /// <summary>The metal round the word, across and down, in design units.</summary>
        public const int PAD_X_DESIGN = 46, PAD_Y_DESIGN = 22;

        /// <summary>The dark rim's width, in design units: what keeps the gold's edge over a bright sky.</summary>
        public const int RIM_DESIGN = 3;

        /// <summary>How far the engraving's light lip sits under the word, in design units.</summary>
        public const int EMBOSS_DESIGN = 2;

        //The word, engraved: a deep brown, and a pale lip under it where the cut catches the light (premultiplied)
        private static readonly Color INK = new(62, 38, 6, 255);
        private static readonly Color EMBOSS = new(118, 110, 84, 120);

        //The rim, a darker gold than the foot
        private static readonly Vector3 RIM = new(0.36f, 0.22f, 0.04f);

        //The sheen's and the sparkles' warm white, premultiplied with alpha under the colour so they lighten what they cross more than
        //they cover it
        private static readonly Color SHEEN = new(255, 250, 232, 120);
        private static readonly Color SPARK = new(255, 248, 226, 190);

        //The sheen is drawn as this many slices of the pill's mask, each at the band's strength at its middle
        private const int SHEEN_SLICES = 32;

        //The sparkle texture's edge in pixels: drawn up to about one and three quarter badge heights, a little over its size at 2160 rows
        private const int SPARK_SIZE = 160;

        private static Texture2D _spark, _badge, _mask;
        private static int _bakedWidth, _bakedHeight, _bakedRim;

        private readonly BS3DGame _game;
        private readonly SpriteFontBase _font;
        private readonly string _text;
        private readonly int _rim, _emboss;
        private readonly Vector2 _inkCentre;

        /// <param name="game">The host, for its device.</param>
        /// <param name="text">The word.</param>
        /// <param name="font">The face at the word's size.</param>
        /// <param name="padX">The metal either side of the word, in pixels.</param>
        /// <param name="padY">The metal above and below the capitals, in pixels.</param>
        /// <param name="rim">The dark rim's width, in pixels.</param>
        /// <param name="emboss">How far the engraving's lip sits under the word, in pixels.</param>
        public NewBestBanner(BS3DGame game, string text, SpriteFontBase font, int padX, int padY, int rim, int emboss)
        {
            _game = game;
            _font = font;
            _text = text;
            _rim = Math.Max(1, rim);
            _emboss = Math.Max(1, emboss);

            //The ink of the word itself, the capitals: the badge and the bounce are about its middle and not the line box's. Whole pixels,
            //so the word at rest stands on the pixel grid
            Bounds ink = font.TextBounds(text, Vector2.Zero);
            _inkCentre = new Vector2(MathF.Round((ink.X + ink.X2) * 0.5f), MathF.Round((ink.Y + ink.Y2) * 0.5f));

            SlotHeight = (int)MathF.Ceiling(ink.Y2 - ink.Y) + 2 * padY;

            //At least a circle, so the ends are always half circles of the badge's height
            SlotWidth = Math.Max(SlotHeight, (int)MathF.Ceiling(ink.X2 - ink.X) + 2 * padX);
        }

        /// <summary>The badge's width, and the place it reserves in the page's layout, in pixels.</summary>
        public int SlotWidth { get; }

        /// <summary>The badge's height, and the place it reserves in the page's layout, in pixels.</summary>
        public int SlotHeight { get; }

        /// <summary>
        /// Draws the badge, and its sparkles, about the middle of <paramref name="slot"/> (in the frame's pixels), <paramref name="age"/>
        /// seconds after it struck; nothing before. <paramref name="clock"/> is the page's own seconds, which moves the sheen.
        /// </summary>
        public void Draw(SpriteBatch batch, Rectangle slot, float age, float clock)
        {
            float scale = NewBestCelebration.Scale(age);
            float alpha = NewBestCelebration.Alpha(age);
            if (alpha <= 0f || scale <= 0f) return;

            EnsureResources();

            //Rounded, so the badge at rest (a scale of one) lands on whole pixels
            Vector2 centre = new(MathF.Round(slot.X + slot.Width * 0.5f), MathF.Round(slot.Y + slot.Height * 0.5f));
            Vector2 size = new(scale, scale);
            int width = _bakedWidth, height = _bakedHeight;

            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);

            batch.Draw(_badge, centre, null, Color.White * alpha, 0f, new Vector2(width * 0.5f, height * 0.5f), size, SpriteEffects.None, 0f);

            //The sheen: a slice of the pill's own mask at a time, each at the band's strength there, so the band ends at the edge exactly
            for (int i = 0; i < SHEEN_SLICES; i++)
            {
                int left = i * width / SHEEN_SLICES, right = (i + 1) * width / SHEEN_SLICES;
                float sheen = NewBestCelebration.Sheen((left + right) * 0.5f / width, clock);
                if (sheen < 0.004f || right <= left) continue;

                batch.Draw(_mask, centre, new Rectangle(left, 0, right - left, height), SHEEN * (sheen * alpha), 0f,
                    new Vector2(width * 0.5f - left, height * 0.5f), size, SpriteEffects.None, 0f);
            }

            //The word, engraved: the lip that catches the light under the cut, then the cut
            _font.DrawText(batch, _text, centre + new Vector2(0f, _emboss * scale), EMBOSS * alpha, 0f, _inkCentre, size);
            _font.DrawText(batch, _text, centre, INK * alpha, 0f, _inkCentre, size);

            DrawSparkles(batch, centre, age, (float)width / height, height * scale);

            batch.End();
        }

        private void DrawSparkles(SpriteBatch batch, Vector2 centre, float age, float aspect, float badgeHeight)
        {
            if (age <= NewBestCelebration.BURST_END)
                for (int i = 0; i < NewBestCelebration.BURST_COUNT; i++)
                    DrawSparkle(batch, centre, NewBestCelebration.Burst(i, age, aspect), badgeHeight);

            for (int i = 0; i < NewBestCelebration.GLINT_COUNT; i++)
                DrawSparkle(batch, centre, NewBestCelebration.Glint(i, age, aspect), badgeHeight);
        }

        //One sparkle: a four-point star of long soft arms and a bright core, and a smaller one turned half a quarter inside it
        private static void DrawSparkle(SpriteBatch batch, Vector2 centre, NewBestCelebration.Sparkle sparkle, float badgeHeight)
        {
            float strength = sparkle.Strength;
            if (strength < 0.01f) return;

            Vector2 at = new(centre.X + sparkle.X * badgeHeight, centre.Y + sparkle.Y * badgeHeight);
            Vector2 origin = new(SPARK_SIZE * 0.5f, SPARK_SIZE * 0.5f);
            float fit = sparkle.Size * badgeHeight / SPARK_SIZE;

            batch.Draw(_spark, at, null, SPARK * strength, sparkle.Spin, origin, fit, SpriteEffects.None, 0f);
            batch.Draw(_spark, at, null, SPARK * (strength * 0.6f), sparkle.Spin + MathHelper.PiOver4, origin, fit * 0.55f,
                SpriteEffects.None, 0f);
        }

        //The sparkle and the badge's two textures, built on the first frame the badge is drawn and kept until its size changes (a resize
        //rebuilds the page and this banner with it): a device-bound resource is not made per page
        private void EnsureResources()
        {
            GraphicsDevice device = _game.GraphicsDevice;

            if (_spark == null || _spark.IsDisposed || !ReferenceEquals(_spark.GraphicsDevice, device))
            {
                _spark?.Dispose();
                _spark = BakeSpark(device);
            }

            if (_badge == null || _badge.IsDisposed || !ReferenceEquals(_badge.GraphicsDevice, device)
                || _bakedWidth != SlotWidth || _bakedHeight != SlotHeight || _bakedRim != _rim)
            {
                _badge?.Dispose();
                _mask?.Dispose();
                (_badge, _mask) = BakeBadge(device, SlotWidth, SlotHeight, _rim);
                _bakedWidth = SlotWidth;
                _bakedHeight = SlotHeight;
                _bakedRim = _rim;
            }
        }

        /// <summary>
        /// The badge and its mask at <paramref name="width"/> by <paramref name="height"/> pixels, premultiplied. A pixel's coverage is how far
        /// inside the pill its centre is, from the pill's exact distance (a segment's, less the radius), so the round ends are as smooth as
        /// the straight edges at any size. The badge is <see cref="NewBestCelebration.Gold"/> down its height, turning to <see cref="RIM"/>
        /// over the last <paramref name="rim"/> pixels in; the mask is the metal inside the rim in white, for the sheen.
        /// </summary>
        private static (Texture2D Badge, Texture2D Mask) BakeBadge(GraphicsDevice device, int width, int height, int rim)
        {
            Color[] badge = new Color[width * height];
            Color[] mask = new Color[width * height];

            float radius = height * 0.5f;
            float from = radius, to = width - radius;

            for (int y = 0; y < height; y++)
            {
                float down = (y + 0.5f) / height;
                Vector3 gold = NewBestCelebration.Gold(down);

                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float dx = px - Math.Clamp(px, from, to), dy = py - radius;
                    float inside = radius - MathF.Sqrt(dx * dx + dy * dy);

                    float coverage = Math.Clamp(inside + 0.5f, 0f, 1f);
                    float rimShare = 1f - Math.Clamp(inside - rim + 0.5f, 0f, 1f);
                    Vector3 colour = Vector3.Lerp(gold, RIM, rimShare);

                    badge[y * width + x] = new Color(colour.X * coverage, colour.Y * coverage, colour.Z * coverage, coverage);

                    float metal = Math.Clamp(inside - rim + 0.5f, 0f, 1f);
                    mask[y * width + x] = new Color(metal, metal, metal, metal);
                }
            }

            Texture2D badgeTexture = new(device, width, height);
            badgeTexture.SetData(badge);
            Texture2D maskTexture = new(device, width, height);
            maskTexture.SetData(mask);
            return (badgeTexture, maskTexture);
        }

        /// <summary>
        /// A square of premultiplied white (the coverage in all four channels, so a tint multiplies it into a premultiplied colour): four long,
        /// thin arms falling off softly from the middle, a bright core and a faint round bloom. Nothing at the border and no hard edge
        /// anywhere, so it can be drawn large: a glint off polished metal, not a speck.
        /// </summary>
        private static Texture2D BakeSpark(GraphicsDevice device)
        {
            Texture2D texture = new(device, SPARK_SIZE, SPARK_SIZE);
            Color[] pixels = new Color[SPARK_SIZE * SPARK_SIZE];

            for (int y = 0; y < SPARK_SIZE; y++)
                for (int x = 0; x < SPARK_SIZE; x++)
                {
                    float u = Math.Abs((x + 0.5f) / SPARK_SIZE * 2f - 1f);
                    float v = Math.Abs((y + 0.5f) / SPARK_SIZE * 2f - 1f);
                    float radius2 = u * u + v * v;

                    float arms = MathF.Exp(-u * 2.6f) * MathF.Exp(-v * v * 260f) + MathF.Exp(-v * 2.6f) * MathF.Exp(-u * u * 260f);
                    float core = MathF.Exp(-radius2 * 40f);
                    float bloom = 0.3f * MathF.Exp(-radius2 * 8f);
                    float coverage = Math.Clamp(arms + core + bloom, 0f, 1f) * MathHelper.SmoothStep(1f, 0.82f, MathF.Max(u, v));

                    byte c = (byte)MathF.Round(coverage * 255f);
                    pixels[y * SPARK_SIZE + x] = new Color(c, c, c, c);
                }

            texture.SetData(pixels);
            return texture;
        }
    }
}
