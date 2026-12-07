using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace BS3D.Loading
{
    /// <summary>
    /// The text-mode face the startup's loading screen prints in (#1329): eight by sixteen pixels a character, the cell of a
    /// VGA text screen, so eighty columns and twenty-five rows are 640 by 400 pixels before they are scaled. The glyphs are
    /// <see cref="Glyphs"/>; this builds them into one small atlas, white on transparent, which the screen tints per cell.
    /// </summary>
    /// <remarks>
    /// A bitmap of our own and not a TrueType face through FontStashSharp: a rasterised face smooths its edges at any size,
    /// and the point of the screen is the hard square pixel of the old console, drawn with point sampling at a whole
    /// multiple. Public domain, so it needs no licence beside the game; <c>THIRD-PARTY-NOTICES.txt</c> names it anyway.
    /// </remarks>
    internal static partial class ConsoleFont
    {
        /// <summary>A character cell's width in pixels.</summary>
        public const int CELL_WIDTH = 8;

        /// <summary>A character cell's height in pixels.</summary>
        public const int CELL_HEIGHT = 16;

        /// <summary>Cells across the atlas; sixteen rows of them make it 128 by 256, a power of two both ways.</summary>
        private const int ATLAS_COLUMNS = 16;

        private const int ATLAS_ROWS = 16;

        /// <summary>
        /// Builds the atlas and the map from a character to its cell. Every glyph's set pixels are opaque white and the rest
        /// transparent black, which is premultiplied as it stands, so <see cref="BlendState.AlphaBlend"/> and a tint colour
        /// print it in that colour.
        /// </summary>
        public static Texture2D BuildAtlas(GraphicsDevice device, out Dictionary<char, int> cells)
        {
            if (Glyphs.Length > ATLAS_COLUMNS * ATLAS_ROWS)
                throw new InvalidOperationException($"{Glyphs.Length} glyphs do not fit a {ATLAS_COLUMNS}x{ATLAS_ROWS} atlas");

            int width = ATLAS_COLUMNS * CELL_WIDTH, height = ATLAS_ROWS * CELL_HEIGHT;
            Color[] pixels = new Color[width * height];
            cells = new Dictionary<char, int>(Glyphs.Length);

            for (int glyph = 0; glyph < Glyphs.Length; glyph++)
            {
                cells[Glyphs[glyph].Code] = glyph;
                Rectangle cell = Source(glyph);
                string rows = Glyphs[glyph].Rows;
                for (int y = 0; y < CELL_HEIGHT; y++)
                {
                    int bits = Convert.ToInt32(rows.Substring(y * 2, 2), 16);
                    for (int x = 0; x < CELL_WIDTH; x++)
                        if ((bits & (0x80 >> x)) != 0) pixels[(cell.Y + y) * width + cell.X + x] = Color.White;
                }
            }

            Texture2D atlas = new(device, width, height, false, SurfaceFormat.Color);
            atlas.SetData(pixels);
            return atlas;
        }

        /// <summary>Where glyph number <paramref name="glyph"/> stands in the atlas.</summary>
        public static Rectangle Source(int glyph) =>
            new(glyph % ATLAS_COLUMNS * CELL_WIDTH, glyph / ATLAS_COLUMNS * CELL_HEIGHT, CELL_WIDTH, CELL_HEIGHT);

        /// <summary>Whether the face has <paramref name="character"/>; the screen prints <c>?</c> for one it has not.</summary>
        public static bool Has(char character)
        {
            foreach ((char code, string _) in Glyphs)
                if (code == character) return true;
            return false;
        }
    }
}
