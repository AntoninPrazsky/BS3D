"""Writes Game/Loading/ConsoleFont.Glyphs.cs, the 8x16 glyphs of the startup's text-mode loading screen (#1329).

The glyphs are Unscii 2.1's unscii-16 (viznut.fi/unscii), which is in the public domain; only the variant
"unscii-16-full" carries Unifont's GPL, and it is not the one used. The script copies the rows of the characters
below as they are, so the table can be remade from the published file and checked against it:

    curl -o unscii-16.hex http://viznut.fi/unscii/unscii-16.hex
    python Tools/console-font.py unscii-16.hex

Each line of the .hex file is "<code point, hex>:<rows, hex>", 32 hex digits (16 rows of 8 pixels) for a narrow glyph.
"""

import sys
from pathlib import Path

# What the loading screen can print: ASCII, the Czech and Latin-1 letters a name or a word of ours might carry,
# the block elements its logo, shadows and bar are drawn with, the box drawing its frames use and the bubbles.
CHARACTERS = (
    [chr(c) for c in range(0x20, 0x7F)]
    + list("áéíóúýÁÉÍÓÚÝčďěňřšťůžČĎĚŇŘŠŤŮŽ©°·")
    + [chr(c) for c in range(0x2580, 0x25A0)]
    + list("─│┌┐└┘├┤┬┴┼═║╔╗╚╝╟╢")
    + list("•○●◦")
)


def literal(ch: str) -> str:
    """A C# char literal: letters and digits as they are, everything else escaped, so no quote or slash needs care."""
    if ch.isascii() and ch.isalnum():
        return f"'{ch}'"
    return f"'\\u{ord(ch):04X}'"


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    rows = {}
    for line in Path(sys.argv[1]).read_text(encoding="ascii").splitlines():
        code, _, data = line.partition(":")
        if code and len(data) == 32:
            rows[int(code, 16)] = data.upper()

    missing = [ch for ch in CHARACTERS if ord(ch) not in rows]
    if missing:
        print("missing from the file: " + " ".join(f"U+{ord(ch):04X}" for ch in missing))
        return 1

    out = Path(__file__).resolve().parent.parent / "Game" / "Loading" / "ConsoleFont.Glyphs.cs"
    lines = [
        "namespace BS3D.Loading",
        "{",
        "    internal static partial class ConsoleFont",
        "    {",
        "        /// <summary>",
        "        /// The glyphs, Unscii 2.1's unscii-16 (viznut.fi/unscii, public domain), written by <c>Tools/console-font.py</c>:",
        "        /// each is sixteen rows of eight pixels, the top row first and a row's leftmost pixel its highest bit. Remake it with",
        "        /// the script rather than edit it.",
        "        /// </summary>",
        "        private static readonly (char Code, string Rows)[] Glyphs =",
        "        {",
    ]
    for ch in CHARACTERS:
        lines.append(f"            ({literal(ch)}, \"{rows[ord(ch)]}\"),")
    lines += ["        };", "    }", "}", ""]
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text("\n".join(lines), encoding="utf-8", newline="\n")
    print(f"{len(CHARACTERS)} glyphs written to {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
