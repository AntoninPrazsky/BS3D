using FontStashSharp;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// A menu entry that leaves the game for the browser (#1399): text that reads as a link, or a picture over such text,
    /// where every other entry is a slab. <b>A slab acts in the game and a link opens something outside it</b>, on every page
    /// that has one, so a player can tell the two apart before pressing either.
    /// <para>
    /// It is a menu entry in everything else (<c>BS3DGame.MenuLink</c>): the click, the press sound, the pad's and the arrow
    /// keys' walk, which finds it as it finds any button. What differs is that it has no slab at rest, and that the slab it
    /// is lifted onto under the pointer or the cursor is drawn here, round what it shows, rather than by Myra as the button's
    /// background: a link in a line of text is reached over more than its letters (<see cref="MenuPage.LinkInLine"/>), and a
    /// background would cover the lines beside it. The slab itself is the menu's own hover and pressed brush, so the focus
    /// is one gesture across the menu.
    /// </para>
    /// </summary>
    internal sealed class MenuLink : Button
    {
        /// <summary>How far the slab stands clear of what the link shows, in pixels at the layout in force.</summary>
        internal Point SlabReach { get; init; }

        /// <summary>The link's words, which the cursor's prompt stands beside (<c>BS3DGame.DrawFocusPrompt</c>).</summary>
        internal LinkText Words { get; set; }

        /// <summary>
        /// Whether the pad's and the arrow keys' cursor stands on the link, and whether the pointer over it lights it, which it
        /// does only while that cursor is down: one device drives at a time. Both written by <c>BS3DGame.ApplyNavHighlight</c>,
        /// which swaps every other entry's brushes for the same two answers.
        /// </summary>
        internal bool CursorOn { get; set; }

        /// <inheritdoc cref="CursorOn"/>
        internal bool HoverLights { get; set; } = true;

        /// <summary>Whether the link is lifted: under the cursor, under the pointer, or held down.</summary>
        internal bool IsLit => CursorOn || IsPressed || (HoverLights && IsMouseInside);

        /// <summary>The slab's rectangle in the link's own space: what the link shows, and <see cref="SlabReach"/> round it.</summary>
        internal Rectangle SlabBounds
        {
            get
            {
                Point corner = ToLocal(Content.ToGlobal(Point.Zero));
                return new Rectangle(corner.X - SlabReach.X, corner.Y - SlabReach.Y,
                    Content.Bounds.Width + 2 * SlabReach.X, Content.Bounds.Height + 2 * SlabReach.Y);
            }
        }

        public override void InternalRender(RenderContext context)
        {
            if (IsLit)
                (IsPressed ? BS3DGame.MENU_BUTTON_PRESSED_BRUSH : BS3DGame.MENU_BUTTON_OVER_BRUSH).Draw(context, SlabBounds, Color.White);

            base.InternalRender(context);
        }
    }

    /// <summary>
    /// A link's words (#1399): the reading face, underlined, with an arrow leaving up and to the right after them, the
    /// web's own sign for a page that opens elsewhere. <b>The shape says it and no colour does</b>: the menu is greyscale by
    /// rule (menu-look.md), and a blue link would fight half the backdrops the plate lets through. At rest the words are the
    /// loud white with the line and the arrow in the aside's grey; lit, all three are white on the slab.
    /// </summary>
    internal sealed class LinkText : Widget
    {
        private const string ARROW = "↗";

        //Inter's own tables, as shares of its line (ascent 1984 and descent 494 of 2048 units an em, no line gap): the em,
        //the baseline's depth, and the underline the face asks for - its middle 0.17 em under the baseline, 0.068 em thick
        private const float EM_OF_LINE = 2048f / (1984f + 494f);
        private const float BASELINE_OF_LINE = 1984f / (1984f + 494f);
        private const float UNDERLINE_DEPTH_EM = 0.17f;
        private const float UNDERLINE_THICKNESS_EM = 0.068f;

        //Between the words and the arrow: a space of the face
        private const float ARROW_GAP_EM = 0.25f;

        private readonly MenuLink _link;
        private readonly SpriteFontBase _font;
        private readonly string _text;
        private readonly int _textWidth, _arrowAt, _underlineTop, _underlineThickness;

        /// <param name="link">The entry the words stand in, which says whether they are lit.</param>
        /// <param name="font">The reading face at the size of the text round it.</param>
        /// <param name="text">What the link says (<see cref="PageLink.Shown"/>).</param>
        public LinkText(MenuLink link, SpriteFontBase font, string text)
        {
            _link = link;
            _font = font;
            _text = text;

            float em = font.LineHeight * EM_OF_LINE;
            _textWidth = (int)MathF.Ceiling(font.MeasureString(text).X);
            _arrowAt = _textWidth + (int)MathF.Round(em * ARROW_GAP_EM);
            _underlineThickness = Math.Max(1, (int)MathF.Round(em * UNDERLINE_THICKNESS_EM));
            _underlineTop = (int)MathF.Round(font.LineHeight * BASELINE_OF_LINE + em * UNDERLINE_DEPTH_EM - _underlineThickness * 0.5f);

            Width = _arrowAt + (int)MathF.Ceiling(font.MeasureString(ARROW).X);
            Height = font.LineHeight;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public override void InternalRender(RenderContext context)
        {
            Rectangle bounds = ActualBounds;
            Color aside = _link.IsLit ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM;

            FlatBrush.Fill(context, new Rectangle(bounds.X, bounds.Y + _underlineTop, _textWidth, _underlineThickness), aside);
            context.DrawString(_font, _text, new Vector2(bounds.X, bounds.Y), BS3DGame.MENU_TEXT, 0f);
            context.DrawString(_font, ARROW, new Vector2(bounds.X + _arrowAt, bounds.Y), aside, 0f);
        }
    }
}
