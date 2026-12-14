"""Writes Game/Loading/ConsoleFont.Glyphs.cs, the 8x16 glyphs of the startup's text-mode loading screen (#1329, #1379).

The glyphs are Modern DOS 8x16 by Jayvee Enaguas (HarvettFox96), version 20190101.02, drawn from the IBM VGA 8x16 and
Verite 8x16 OEM faces and released under Creative Commons Zero 1.0 (the font's own name table says so, and the package
carries the CC0 text; the releases of 2017 were under the OFL, CC0 since 2018.09.29). The script reads the pixels of
the characters below out of the TrueType file, so the table can be remade from the published font and checked against
it:

    curl -L -o modern_dos.zip "https://dl.dafont.com/dl/?f=modern_dos"   (sources: notabug.org/HarvettFox96/ttf-moderndos)
    python Tools/console-font.py ModernDOS8x16.ttf

The face is a pixel font drawn as squares: the cell is the ascent down to the descent in sixteen rows, and the advance
eight columns. A pixel is set where its centre lies inside the outline (fontTools' PointInsidePen), so nothing is
rasterised or smoothed. Needs fontTools (pip install fonttools).

--reference reads a face with a ninth column (Perfect DOS VGA 437 is 9x16, as the real 720x400 text mode is), keeps
its first eight and takes the characters it lacks from the current table: a face to compare the screen against in the
same grid, never one to commit.
"""

import re
import sys
from pathlib import Path

# What the loading screen can print: ASCII, the Czech and Latin-1 letters a name or a word of ours might carry, the
# block elements its logo, shadows and bar are drawn with, the box drawing its frames use and the bubbles. The block
# elements are the eight code page 437 has, which is all the face draws; the screen prints nothing outside this list
# (LoadingScreen draws '?' for a character the table lacks).
CHARACTERS = (
    [chr(c) for c in range(0x20, 0x7F)]
    + list("áéíóúýÁÉÍÓÚÝčďěňřšťůžČĎĚŇŘŠŤŮŽ©°·")
    + list("▀▄█▌▐░▒▓")
    + list("─│┌┐└┘├┤┬┴┼═║╔╗╚╝╟╢")
    + list("•○")
)

OUT = Path(__file__).resolve().parent.parent / "Game" / "Loading" / "ConsoleFont.Glyphs.cs"


def literal(ch: str) -> str:
    """A C# char literal: letters and digits as they are, everything else escaped, so no quote or slash needs care."""
    if ch.isascii() and ch.isalnum():
        return f"'{ch}'"
    return f"'\\u{ord(ch):04X}'"


def read_face(path: str, columns: int) -> dict:
    """The rows of every character the face has, as 32 hex digits (16 rows of 8 pixels, the leftmost the highest bit)."""
    from fontTools.pens.pointInsidePen import PointInsidePen
    from fontTools.ttLib import TTFont

    font = TTFont(path)
    ascent, descent = font["hhea"].ascent, font["hhea"].descent
    pixel = (ascent - descent) / 16
    glyphs = font.getGlyphSet()
    rows = {}
    for code, name in font.getBestCmap().items():
        if abs(font["hmtx"][name][0] / pixel - columns) > 1e-6:
            continue
        data = ""
        for row in range(16):
            y = ascent - (row + 0.5) * pixel
            bits = 0
            for column in range(8):
                pen = PointInsidePen(glyphs, ((column + 0.5) * pixel, y))
                glyphs[name].draw(pen)
                if pen.getResult():
                    bits |= 0x80 >> column
            data += f"{bits:02X}"
        rows[code] = data
    return rows


def current_table() -> dict:
    """The rows the committed table holds, for the characters a reference face lacks."""
    rows = {}
    for code, data in re.findall(r"\('(\\u[0-9A-F]{4}|.)', \"([0-9A-F]{32})\"\)", OUT.read_text(encoding="utf-8")):
        rows[int(code[2:], 16) if code.startswith("\\u") else ord(code)] = data
    return rows


def main() -> int:
    reference = "--reference" in sys.argv[1:]
    args = [a for a in sys.argv[1:] if a != "--reference"]
    if len(args) != 1:
        print(__doc__)
        return 2
    rows = read_face(args[0], 9 if reference else 8)

    missing = [ch for ch in CHARACTERS if ord(ch) not in rows]
    if missing and reference:
        kept = current_table()
        for ch in missing:
            rows[ord(ch)] = kept[ord(ch)]
        print("kept from the current table: " + " ".join(f"U+{ord(ch):04X}" for ch in missing))
    elif missing:
        print("missing from the face: " + " ".join(f"U+{ord(ch):04X}" for ch in missing))
        return 1

    source = (f"of a reference face ({Path(args[0]).name}), NOT to be committed" if reference
              else "Modern DOS 8x16 20190101.02 (Jayvee Enaguas, CC0 1.0)")
    lines = [
        "namespace BS3D.Loading",
        "{",
        "    internal static partial class ConsoleFont",
        "    {",
        "        /// <summary>",
        f"        /// The glyphs, {source}, written by <c>Tools/console-font.py</c>:",
        "        /// each is sixteen rows of eight pixels, the top row first and a row's leftmost pixel its highest bit. Remake it with",
        "        /// the script rather than edit it.",
        "        /// </summary>",
        "        private static readonly (char Code, string Rows)[] Glyphs =",
        "        {",
    ]
    for ch in CHARACTERS:
        lines.append(f"            ({literal(ch)}, \"{rows[ord(ch)]}\"),")
    lines += ["        };", "    }", "}", ""]
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text("\n".join(lines), encoding="utf-8", newline="\n")
    print(f"{len(CHARACTERS)} glyphs written to {OUT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
