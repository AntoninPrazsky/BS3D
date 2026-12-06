using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// The fine rule over the score card's total (#1308): a line the grid's width, <see cref="Thickness"/> pixels, centred in
    /// its own height. It draws itself through <see cref="FlatBrush.Fill"/> (menu-look.md, "Flat fills use FlatBrush"):
    /// #479 tried a rule here as a background-only Panel, a sized row and an empty Label, and none of them painted a pixel
    /// in Myra 1.6.3, because a widget with no content of its own draws no background there. A widget that renders its own
    /// rectangle does not depend on that.
    /// </summary>
    internal sealed class HairlineRule : Widget
    {
        /// <summary>The line's colour, premultiplied as every brush on the page is.</summary>
        public Color Tint { get; set; } = BS3DGame.MENU_TEXT_DIM;

        /// <summary>How thick the line is, in pixels; the widget's height is at least this.</summary>
        public int Thickness { get; }

        public HairlineRule(int thickness)
        {
            Thickness = Math.Max(1, thickness);
            Height = Thickness;
            HorizontalAlignment = HorizontalAlignment.Stretch;
        }

        public override void InternalRender(RenderContext context)
        {
            Rectangle bounds = ActualBounds;
            int top = bounds.Y + (bounds.Height - Thickness) / 2;
            FlatBrush.Fill(context, new Rectangle(bounds.X, top, bounds.Width, Thickness), Tint);
        }
    }

    /// <summary>
    /// The thin bar under the score card's total, towards the next star (#1308): a track the grid's width in
    /// <see cref="Track"/>, and from its left end <see cref="Fill"/> of it in <see cref="FillTint"/>, the earned rating's own
    /// colour like the total above it (<c>BS3DGame.StarTierColor</c>). Written from the page's reveal clock, so it fills as the
    /// total lands and a rebuild comes up wherever the clock stands.
    /// </summary>
    internal sealed class StarProgressBar : Widget
    {
        /// <summary>How much of the track is filled, 0 to 1.</summary>
        public float Fill { get; set; }

        /// <summary>The filled part's colour.</summary>
        public Color FillTint { get; set; } = BS3DGame.MENU_TEXT;

        /// <summary>The empty track's colour: the unearned stars' grey, the slot the fill moves along.</summary>
        public Color Track { get; set; } = BS3DGame.STAR_EMPTY;

        public StarProgressBar(int thickness)
        {
            Height = Math.Max(1, thickness);
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public override void InternalRender(RenderContext context)
        {
            Rectangle bounds = ActualBounds;
            int filled = (int)MathF.Round(bounds.Width * Math.Clamp(Fill, 0f, 1f));

            if (filled < bounds.Width)
                FlatBrush.Fill(context, new Rectangle(bounds.X + filled, bounds.Y, bounds.Width - filled, bounds.Height), Track);
            if (filled > 0)
                FlatBrush.Fill(context, new Rectangle(bounds.X, bounds.Y, filled, bounds.Height), FillTint);
        }
    }
}
