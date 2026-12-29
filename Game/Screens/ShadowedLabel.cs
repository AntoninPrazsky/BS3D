using FontStashSharp;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace BS3D.Screens
{
    /// <summary>
    /// A Myra <see cref="Label"/> that carries its own backing under the type (#521): a second draw of the same
    /// text in a dark colour, through one of FontStashSharp's glyph effects — <see cref="FontSystemEffect.Stroked"/>
    /// makes an outline round the letters out of four copies of every glyph, shifted <see cref="Style.Amount"/> pixels
    /// left, right, up and down (the result page's lines, #1443), <see cref="FontSystemEffect.Blurry"/> softens it
    /// into a shadow on every side of the letters (the front end's entries, #1423),
    /// <see cref="FontSystemEffect.None"/> is a plain copy. Any of the three can be
    /// displaced by <see cref="Style.Offset"/> for a drop shadow. One widget, one <c>Text</c>, one <c>Visible</c>: the backing
    /// is drawn from the same string the type is (<see cref="TextBacking"/>), so nothing has to copy a line's text and
    /// visibility down onto a second label after the page has written it.
    /// <para>
    /// The backing is laid out by the same class Myra's own label lays its text out with, at the label's own
    /// origin and width, so the two agree line for line. Meant for unwrapped, left-aligned lines; a wrapping label
    /// hands its width to the backing too, but <c>TextAlign</c>'s horizontal offsets are not reproduced here.
    /// </para>
    /// </summary>
    internal sealed class ShadowedLabel : Label
    {
        /// <summary>How the backing is drawn: the glyph effect and its size in atlas pixels (a stroke's width, a
        /// blur's reach — already scaled by the caller, since fonts here are sized in pixels), the displacement
        /// of the whole backing under the type, and its colour.</summary>
        internal readonly record struct Style(FontSystemEffect Effect, int Amount, Point Offset, Color Color)
        {
            /// <summary>The rich-text command that asks FontStashSharp for this effect, or nothing for a plain copy.</summary>
            internal string Command => Effect switch
            {
                FontSystemEffect.Stroked => "/es" + Amount,
                FontSystemEffect.Blurry => "/eb" + Amount,
                _ => string.Empty,
            };
        }

        private readonly TextBacking _backing;

        /// <param name="style">How the backing is drawn.</param>
        /// <param name="face">The face it is drawn in where it is not the type's own (<see cref="TextBacking"/>).</param>
        internal ShadowedLabel(in Style style, SpriteFontBase face = null) => _backing = new TextBacking(style, face);

        public override void InternalRender(RenderContext context)
        {
            string text = Text;
            if (!string.IsNullOrEmpty(text) && Font != null)
            {
                //A wrapping label wraps against the width it was given, and its backing must break the same lines
                Rectangle bounds = ActualBounds;
                _backing.Draw(context, Font, text, new Vector2(bounds.X, bounds.Y), Wrap ? bounds.Width : null, VerticalSpacing);
            }

            base.InternalRender(context);
        }
    }
}
