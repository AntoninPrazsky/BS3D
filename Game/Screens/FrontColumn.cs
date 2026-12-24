using System;
using System.Collections.Generic;

namespace BS3D.Screens
{
    /// <summary>
    /// How wide the slabs of the front end's column are (the main menu and Extras, #1397): one width for the whole column, what
    /// the page's longest entry needs and no more. The scene behind the menu is what those pages show, and a slab far wider
    /// than its words only stands in its way (the owner, 2026-12-23). One width, so the slabs still read as a column.
    /// <para>
    /// The slab is also what a click and a finger hit, so this is the target's width too: at its narrowest about twice
    /// a finger's 9 mm on a phone. Plain numbers over whatever an entry is, so the tests run the same cut the pages do.
    /// </para>
    /// </summary>
    internal static class FrontColumn
    {
        /// <summary>The slab's padding round its words, in design units.</summary>
        internal const int PADDING_X = 56, PADDING_Y = 22;

        /// <summary>The least between an entry's words and its own key or pad glyph (Back's Esc), in design units.</summary>
        internal const int GLYPH_GAP = 36;

        /// <summary>
        /// How far the soft dark shadow under an entry's words goes past the letters (#1423, <see cref="SoftShadow"/>), and past an
        /// entry's own key or pad glyph, in design units. It carries the type's reading over a bright scene, so the slab can be
        /// nearly clear. No more than either padding, so no slab cuts it and the column is no wider for it.
        /// </summary>
        internal const int SHADOW_REACH = 22;

        /// <summary>
        /// Gives every entry the one width: the most any of them <paramref name="needs"/>, or <paramref name="others"/> (words an
        /// entry may come to say) where that is more, between two paddings. Returns it.
        /// </summary>
        internal static int Cut<T>(IReadOnlyCollection<T> entries, int others, int padding, Func<T, int> needs, Action<T, int> cut)
        {
            int longest = others;
            foreach (T entry in entries) longest = Math.Max(longest, needs(entry));

            int width = longest + 2 * padding;
            foreach (T entry in entries) cut(entry, width);

            return width;
        }
    }
}
