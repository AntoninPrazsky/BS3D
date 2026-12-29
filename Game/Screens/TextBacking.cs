using FontStashSharp;
using FontStashSharp.RichText;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;

namespace BS3D.Screens
{
    /// <summary>
    /// A dark copy of a line of type, drawn under it (#521): the string a second time through one of FontStashSharp's glyph
    /// effects. <see cref="ShadowedLabel"/> puts it under a label (the result page's outline, the front end's soft shadow,
    /// #1423), <see cref="PromptGlyph"/> under a key or pad glyph.
    /// <para>
    /// <b>Why rich text.</b> In FontStashSharp 1.5.6 an effect is an argument of each <c>DrawText</c> call, and Myra's
    /// <c>RenderContext.DrawString</c> does not pass one. What Myra does expose is <see cref="RenderContext.DrawRichText"/>,
    /// and FontStashSharp's rich text takes the effect as a command in the string (<c>/es&lt;n&gt;</c> strokes,
    /// <c>/eb&lt;n&gt;</c> blurs), so the backing is one <see cref="RichTextLayout"/> whose text is the line's with that command
    /// in front.
    /// </para>
    /// <para>
    /// <b>What it costs.</b> The glyph variants are rasterised, and blurred, into the font's atlas once; after that it is
    /// one more string draw a line. A string is built when the text changes and
    /// never per draw.
    /// </para>
    /// </summary>
    internal sealed class TextBacking
    {
        private readonly ShadowedLabel.Style _style;
        private readonly string _command;
        private readonly SpriteFontBase _face;
        private readonly RichTextLayout _layout = new() { SupportsCommands = true };

        //The text the backing was last built from, compared by reference: a page writes its lines once per
        //refresh, so this is a pointer compare per frame and a string concatenation per change, never per draw.
        private string _source;

        /// <param name="style">The effect, its size, its displacement and its colour.</param>
        /// <param name="face">The face the backing is drawn in where it is not the type's own: the same letters at the same
        /// size out of a font system that makes its blurred glyphs another way (<see cref="SoftShadow"/>). Null for the type's.</param>
        internal TextBacking(in ShadowedLabel.Style style, SpriteFontBase face = null)
        {
            _style = style;
            _face = face;
            _command = style.Command;
        }

        /// <summary>
        /// Draws the backing of <paramref name="text"/>, which the caller draws over it with <paramref name="font"/> at
        /// <paramref name="at"/>.
        /// </summary>
        /// <param name="width">What the line wraps at, or null for no wrapping: a width of 0 wraps at every glyph, which
        /// photographed as the result page's heading's backing standing in a column down the page.</param>
        /// <param name="verticalSpacing">Between the lines of a wrapped one, as the caller's.</param>
        internal void Draw(RenderContext context, SpriteFontBase font, string text, Vector2 at, int? width = null, int verticalSpacing = 0)
        {
            if (!ReferenceEquals(text, _source))
            {
                _source = text;
                _layout.Text = _command + text;
            }

            font = _face ?? font;
            if (!ReferenceEquals(_layout.Font, font)) _layout.Font = font;
            if (_layout.VerticalSpacing != verticalSpacing) _layout.VerticalSpacing = verticalSpacing;
            if (_layout.Width != width) _layout.Width = width;

            at += _style.Offset.ToVector2();

            //⚠ A glyph with either effect is a larger bitmap, the effect's amount wider on every side, and FontStashSharp 1.5.6
            //hangs it by the same corner as the plain one: left alone the whole backing stands that far right of and under its
            //letters. A blurred shadow is then off centre (#1423), and a stroke is no outline but a drop shadow, twice its
            //width to the lower right and nothing over or left of a letter (#1443)
            if (_style.Effect != FontSystemEffect.None) at -= new Vector2(_style.Amount);

            context.DrawRichText(_layout, at, _style.Color, null, 0f, 0f, TextHorizontalAlignment.Left);
        }
    }
}
