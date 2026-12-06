using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The mono-line capital alphabet the 3D wordmark is set in (#248): eleven letters and a space, which is what
    /// "Bubble Shooter 3D" needs. Authored rather than read out of a font — see <see cref="LetterMesh"/>'s remarks for
    /// why a tube alphabet cannot be a text face's outlines.
    /// <para>
    /// <b>The glyphs are not written here: they are read from <c>LetterGlyphs.json</c> beside this file</b>, an embedded
    /// resource, and the logo's Blender scene (<c>Tools/logo-blender/build_logo.py</c>) reads the same file (#1323). It
    /// is the one copy of the skeletons, the kerning and the counters, so a change to a letter lands in the menu's logo
    /// and in the rendered one at once; the file's own "notes" say how a glyph is written. Until then the script held a
    /// copy of its own that had drifted (its O was 0.80 wide where this one's was 0.66).
    /// </para>
    /// <para>
    /// Every glyph is drawn on one grid: the baseline at <c>y = 0</c>, the cap height at <see cref="CAP_HEIGHT"/> = 1,
    /// the left sidebearing at <c>x = 0</c>, and the advance the letter's own <b>skeleton</b> width — the stroke's radius
    /// stands <i>outside</i> that on both sides, which is why a caller's tracking has to clear two radii before any of
    /// it is read as letter spacing (see <see cref="WordWidth"/>). A glyph is a list of <b>splines</b>, each a chain of
    /// strokes that leave one another tangentially; a corner is two splines sharing the corner's point, and <b>a stroke
    /// that meets another runs to that stroke's axis</b> (the owner, 2026-12-03), so one balloon skin over the letter
    /// has a ridge that branches rather than two sausages glued together (<see cref="BalloonSkin"/>).
    /// </para>
    /// <para>
    /// The bowls are <b>circles and half-ellipses, not curves fitted to a drawing</b>, so the family is geometric — the
    /// Futura/DIN corner of the type world rather than the poster faces the 2D title is set in. <b>S and 3 are the two
    /// that had to be constructed rather than sketched</b>: both are two arcs meeting at the waist <i>with a common
    /// horizontal tangent</i>, each bowl's centre one bowl-radius above or below the waist. What then separates an S from
    /// a 3 is only which way each bowl is travelled — the S opens its upper bowl to the left and its lower to the right,
    /// the 3 opens both to the left. A sweep written in the wrong direction does not make a wrong-looking letter, it makes
    /// a spiral, and that is what the first pass of both of them was.
    /// </para>
    /// </summary>
    public static class LetterShapes
    {
        /// <summary>The height of a capital in mesh units. Every figure in the alphabet is a fraction of it.</summary>
        public const float CAP_HEIGHT = 1f;

        /// <summary>
        /// The tightest bend any glyph in this alphabet makes: the smallest <b>radius of curvature</b> anywhere on any
        /// stroke, in cap heights. A tube swept along a path curves as the path does, so a <see cref="LetterMesh"/> tube
        /// whose radius reaches this <b>folds through itself</b> on the inside of that bend — the surface turns inside out
        /// over a patch, and what shows there is a flat wrong-facing sheet where the hole should be.
        /// <para>
        /// <b>It binds the swept tubes only.</b> A <see cref="BalloonSkin"/> is the surface of a distance field, which
        /// cannot fold: a skin fatter than this fills a counter as a balloon would, it never turns inside out. It is
        /// enforced: <see cref="LetterMesh"/>'s constructor refuses a tube this fat rather than build one that folds. It
        /// cost a real defect to learn — the wordmark's glow shell was swept at 0.215 and the fold filled the counters of
        /// B, O, D and 3 with flat coloured patches, which the owner reported as looking like a hole or a gap.
        /// </para>
        /// <para>
        /// The bend that sets it is <b>U's bowl</b> (an ellipse 0.31 by 0.25, whose radius of curvature at the end of its
        /// major axis is <c>0.25² / 0.31</c>). Re-derive it if any arc in <c>LetterGlyphs.json</c> is re-drawn: for an
        /// ellipse of semi-axes <c>a</c> and <c>b</c> the minimum is <c>min(a², b²) / max(a, b)</c>, and a straight
        /// segment never bends at all. <c>LetterShapesTests</c> solves it from the file and fails when it moves.
        /// </para>
        /// </summary>
        public const float MIN_BEND_RADIUS = 0.2016f;

        //A space is an advance and nothing else. Narrow for a wordmark whose words are stacked on their own lines anyway:
        //it only ever separates words inside one line, which this title never has.
        private const float SPACE_ADVANCE = 0.30f;

        /// <summary>The embedded resource the alphabet is read from (Prazsky.Core.csproj names it).</summary>
        internal const string RESOURCE = "Prazsky.Core.LetterGlyphs.json";

        /// <summary>One glyph as it was read: its advance, its splines, the same strokes in one list, and its counters.</summary>
        internal sealed class Glyph
        {
            public float Advance;
            public LetterStroke[][] Splines;
            public LetterStroke[] Strokes;
            public Vector2[][] Counters;
        }

        private static readonly Dictionary<char, Glyph> GLYPHS;
        private static readonly Dictionary<(char, char), float> KERNING;

        static LetterShapes()
        {
            using Stream stream = typeof(LetterShapes).Assembly.GetManifestResourceStream(RESOURCE)
                ?? throw new InvalidOperationException($"The alphabet ({RESOURCE}) is not embedded in {typeof(LetterShapes).Assembly.GetName().Name}.");
            (GLYPHS, KERNING) = Parse(stream);
        }

        /// <summary>
        /// Reads the alphabet's file: every glyph's advance, splines and counters, and the kerned pairs. Throws on a segment
        /// it does not know, so a typo in the file is a failure at load rather than a letter with a stroke missing.
        /// </summary>
        internal static (Dictionary<char, Glyph> Glyphs, Dictionary<(char, char), float> Kerning) Parse(Stream json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;

            Dictionary<char, Glyph> glyphs = new();
            foreach (JsonProperty entry in root.GetProperty("glyphs").EnumerateObject())
            {
                char character = Key(entry.Name);
                List<LetterStroke[]> splines = new();
                List<LetterStroke> strokes = new();

                foreach (JsonElement spline in entry.Value.GetProperty("splines").EnumerateArray())
                {
                    List<LetterStroke> chain = new();
                    foreach (JsonElement segment in spline.EnumerateArray())
                    {
                        string kind = segment[0].GetString();
                        float F(int i) => segment[i].GetSingle();

                        chain.Add(kind switch
                        {
                            "L" => LetterStroke.Line(F(1), F(2), F(3), F(4)),
                            "A" => LetterStroke.Arc(F(1), F(2), F(3), F(4), F(5), F(6)),
                            _ => throw new InvalidDataException($"'{character}': a segment of kind \"{kind}\" (L or A)."),
                        });
                    }

                    splines.Add(chain.ToArray());
                    strokes.AddRange(chain);
                }

                glyphs[character] = new Glyph
                {
                    Advance = entry.Value.GetProperty("advance").GetSingle(),
                    Splines = splines.ToArray(),
                    Strokes = strokes.ToArray(),
                    Counters = Array.Empty<Vector2[]>(),
                };
            }

            foreach (JsonProperty entry in root.GetProperty("counters").EnumerateObject())
            {
                List<Vector2[]> counters = new();
                foreach (JsonElement shape in entry.Value.EnumerateArray())
                {
                    if (shape.TryGetProperty("polygon", out JsonElement polygon))
                    {
                        List<Vector2> points = new();
                        foreach (JsonElement point in polygon.EnumerateArray())
                            points.Add(new Vector2(point[0].GetSingle(), point[1].GetSingle()));
                        counters.Add(points.ToArray());
                    }
                    else
                    {
                        //An ellipse, as the script draws it: eighteen corners on it
                        JsonElement e = shape.GetProperty("ellipse");
                        Vector2[] points = new Vector2[18];
                        for (int i = 0; i < points.Length; i++)
                        {
                            (float s, float c) = MathF.SinCos(MathHelper.ToRadians(20f * i));
                            points[i] = new Vector2(e[0].GetSingle() + e[2].GetSingle() * c, e[1].GetSingle() + e[3].GetSingle() * s);
                        }
                        counters.Add(points);
                    }
                }

                glyphs[Key(entry.Name)].Counters = counters.ToArray();
            }

            Dictionary<(char, char), float> kerning = new();
            foreach (JsonElement pair in root.GetProperty("kerning").EnumerateArray())
            {
                string letters = pair.GetProperty("pair").GetString();
                if (letters is not { Length: 2 }) throw new InvalidDataException($"A kerned pair is two letters, not \"{letters}\".");
                kerning[(letters[0], letters[1])] = pair.GetProperty("by").GetSingle();
            }

            return (glyphs, kerning);
        }

        private static char Key(string name) =>
            name.Length == 1 ? char.ToUpperInvariant(name[0]) : throw new InvalidDataException($"A glyph is one character, not \"{name}\".");

        /// <summary>
        /// True when this alphabet can set <paramref name="character"/> — case-insensitively, since the wordmark is set
        /// in capitals whatever case the title string is written in. A space is supported and has no strokes.
        /// </summary>
        public static bool Supports(char character)
        {
            char upper = char.ToUpperInvariant(character);
            return upper == ' ' || GLYPHS.ContainsKey(upper);
        }

        /// <summary>
        /// How far the pen moves after <paramref name="character"/>, in cap heights, before the caller's tracking and the
        /// pair's kerning (see <see cref="WordWidth"/>). Zero for anything this alphabet cannot set, so a caller that has
        /// already checked <see cref="Supports"/> lays out nothing for it.
        /// </summary>
        public static float Advance(char character)
        {
            char upper = char.ToUpperInvariant(character);
            if (upper == ' ') return SPACE_ADVANCE;

            return GLYPHS.TryGetValue(upper, out Glyph glyph) ? glyph.Advance : 0f;
        }

        /// <summary>
        /// What is added to the distance between <paramref name="left"/> and the <paramref name="right"/> after it, in cap
        /// heights, on top of the advance and the tracking: negative draws the two together. Zero for every pair the file
        /// does not kern. The one kerned pair is the O and the T of SHOOTER: a round O is widest at its middle and a T at
        /// its top, so at the tracking every other pair stands at their ink stood four times as far apart and the line
        /// read as SHOO TER (the owner, 2026-12-03).
        /// </summary>
        public static float Kern(char left, char right) =>
            KERNING.TryGetValue((char.ToUpperInvariant(left), char.ToUpperInvariant(right)), out float by) ? by : 0f;

        /// <summary>
        /// The width one word occupies from the left edge of its first letter's skeleton to the right edge of its last, in
        /// cap heights — <b>the skeleton's width, not the ink's</b>: the stroke stands a radius outside it at each end,
        /// which the caller adds because only the caller knows the stroke weight. The kerned pairs are counted, trailing
        /// tracking is not.
        /// <para>
        /// <paramref name="tracking"/> is the caller's and not this class's on purpose. The advances are the skeletons'
        /// widths, so the gap between two letters' <i>ink</i> is the tracking less <b>two radii</b> — one off each
        /// neighbour — and only the caller knows the stroke weight it is drawing at. A tracking figure baked in here would
        /// be daylight at one weight and an overlap at another.
        /// </para>
        /// </summary>
        public static float WordWidth(string word, float tracking)
        {
            if (string.IsNullOrEmpty(word)) return 0f;

            float width = 0f;
            for (int i = 0; i < word.Length; i++)
            {
                width += Advance(word[i]);
                if (i < word.Length - 1) width += tracking + Kern(word[i], word[i + 1]);
            }

            return width;
        }

        /// <summary>The strokes of one glyph in one list, or null for a space and for anything unsupported.</summary>
        internal static IReadOnlyList<LetterStroke> Strokes(char character) =>
            GLYPHS.TryGetValue(char.ToUpperInvariant(character), out Glyph glyph) ? glyph.Strokes : null;

        /// <summary>
        /// The splines of one glyph, each a chain of strokes that leave one another tangentially; null for a space and for
        /// anything unsupported. <see cref="BalloonSkin"/> joins the strokes of one spline hard and two splines softly.
        /// </summary>
        internal static IReadOnlyList<LetterStroke[]> Splines(char character) =>
            GLYPHS.TryGetValue(char.ToUpperInvariant(character), out Glyph glyph) ? glyph.Splines : null;

        /// <summary>
        /// Polygons over the glyph's closed counters (B, O and R), their corners on the strokes' axes: what a contour round
        /// the word fills so it never runs inside a letter. Empty for a glyph with none.
        /// </summary>
        internal static IReadOnlyList<Vector2[]> Counters(char character) =>
            GLYPHS.TryGetValue(char.ToUpperInvariant(character), out Glyph glyph) ? glyph.Counters : Array.Empty<Vector2[]>();
    }
}
