using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The logo's letters as one balloon skin each (#1323): closed and wound outwards, no bump where a stroke ends on
    /// another's axis, a fillet in every inner corner, and the alphabet read from its one file, which the Blender scene
    /// reads too.
    /// </summary>
    public class BalloonSkinTests
    {
        private const float RADIUS = 0.17f;
        private const float CELL = 0.02f;
        private const string ALPHABET = "BULESHOTR3D";

        private readonly ITestOutputHelper _output;

        public BalloonSkinTests(ITestOutputHelper output) => _output = output;

        /// <summary>
        /// Every directed edge of every triangle has its reverse exactly as often (closed, with one orientation), and every
        /// triangle's front faces the way its vertices' normals point (clockwise seen from outside, CLAUDE.md's winding).
        /// </summary>
        [Fact]
        public void EveryGlyphIsOneClosedSkinWoundOutwards()
        {
            foreach (char c in ALPHABET)
            {
                Stopwatch clock = Stopwatch.StartNew();
                BalloonSkin skin = BalloonSkin.Build(c, RADIUS, 1f, CELL);
                clock.Stop();
                _output.WriteLine($"{c}: {skin.Vertices.Length} vertices, {skin.Indices.Length / 3} triangles, {clock.Elapsed.TotalMilliseconds:F0} ms");

                Dictionary<(int, int), int> edges = new();
                int inward = 0;
                for (int t = 0; t < skin.Indices.Length; t += 3)
                {
                    int a = skin.Indices[t], b = skin.Indices[t + 1], d = skin.Indices[t + 2];
                    foreach ((int from, int to) in new[] { (a, b), (b, d), (d, a) })
                        edges[(from, to)] = edges.GetValueOrDefault((from, to)) + 1;

                    Vector3 pa = skin.Vertices[a].Position, pb = skin.Vertices[b].Position, pd = skin.Vertices[d].Position;
                    Vector3 normal = skin.Vertices[a].Normal + skin.Vertices[b].Normal + skin.Vertices[d].Normal;
                    if (Vector3.Dot(Vector3.Cross(pb - pa, pd - pa), normal) > 0f) inward++;
                }

                int open = edges.Count(e => edges.GetValueOrDefault((e.Key.Item2, e.Key.Item1)) != e.Value);
                Assert.True(open == 0, $"'{c}': {open} edges without their reverse");
                Assert.True(inward == 0, $"'{c}': {inward} of {skin.Indices.Length / 3} triangles face inwards");
            }
        }

        /// <summary>
        /// Where a stroke ends ON another's axis, the two tubes overlap with one normal, and an unweighed smooth minimum
        /// swelled the outline there by a quarter of the blend: the B's and the E's stems bulged beside every bar and every
        /// corner stood proud. The stem's outer side must be straight to a fraction of the blend.
        /// </summary>
        [Theory]
        [InlineData('B')]
        [InlineData('E')]
        [InlineData('L')]
        [InlineData('R')]
        public void NoJointSwellsTheStemsOuterSide(char c)
        {
            BalloonSkin skin = BalloonSkin.Build(c, RADIUS, 1f, CELL);

            //The vertices on the stem's outer (left) side, in the letter's plane, between its ends
            List<float> xs = skin.Vertices
                .Where(v => MathF.Abs(v.Position.Z) < 0.6f * CELL && v.Position.X < -0.1f && v.Position.Y > 0.05f && v.Position.Y < 0.95f)
                .Select(v => v.Position.X).ToList();

            Assert.NotEmpty(xs);
            float widest = -xs.Min();
            Assert.True(widest < RADIUS + 0.004f, $"'{c}': the stem's outer side stands {widest:F4} off its axis, not {RADIUS}");
        }

        /// <summary>
        /// The membrane's fillet: in the L's inner corner, along the corner's bisector in the letter's plane, the skin stands
        /// further from the corner than two tubes meeting hard would put it (at a radius times the square root of two).
        /// </summary>
        [Fact]
        public void AnInnerCornerIsAFillet()
        {
            BalloonSkin skin = BalloonSkin.Build('L', RADIUS, 1f, CELL);

            float hard = RADIUS * MathF.Sqrt(2f);
            float reach = skin.Vertices
                .Where(v => MathF.Abs(v.Position.Z) < 0.6f * CELL && v.Position.X > 0.1f && v.Position.Y > 0.1f
                    && MathF.Abs(v.Position.X - v.Position.Y) < 0.6f * CELL && v.Position.X < 0.35f)
                .Select(v => new Vector2(v.Position.X, v.Position.Y).Length())
                .DefaultIfEmpty(0f).Min();

            Assert.True(reach > hard + 0.004f, $"the inner corner's skin stands {reach:F4} from the corner, a hard join's {hard:F4}");
        }

        /// <summary>A mask's counters are filled: the O's middle is inside it, the plain skin's is not.</summary>
        [Fact]
        public void AMaskFillsTheCounters()
        {
            BalloonSkin plain = BalloonSkin.Build('O', RADIUS, 1f, 0.04f, fillCounters: false, refine: false);
            BalloonSkin mask = BalloonSkin.Build('O', RADIUS, 1f, 0.04f, fillCounters: true, refine: false);

            //The counter's middle, where only a filled mask has skin: its slab's faces, a tube's depth off the plane
            static bool OverMiddle(VertexPositionNormalTexture v) =>
                MathF.Abs(v.Position.X - 0.40f) < 0.1f && MathF.Abs(v.Position.Y - 0.50f) < 0.1f;

            Assert.DoesNotContain(plain.Vertices, v => OverMiddle(v));
            Assert.Contains(mask.Vertices, v => OverMiddle(v) && MathF.Abs(MathF.Abs(v.Position.Z) - RADIUS) < 0.05f);
        }

        /// <summary>
        /// One copy of the letters (#1323): the game reads LetterGlyphs.json, and the Blender scene reads the same file and
        /// keeps no glyph table of its own.
        /// </summary>
        [Fact]
        public void TheAlphabetIsReadFromItsOneFile()
        {
            foreach (char c in "BUBBLESHOOTER3D") Assert.True(LetterShapes.Supports(c), $"'{c}' is not in the alphabet");
            Assert.Equal(0.80f, LetterShapes.Advance('O'), 3);
            Assert.Equal(-0.137f, LetterShapes.Kern('O', 'T'), 3);
            Assert.Equal(0f, LetterShapes.Kern('T', 'O'));

            string script = File.ReadAllText(Path.Combine(Repository.Find("Tools/logo-blender"), "build_logo.py"));
            Assert.Contains("GLYPHS, KERNING, COUNTERS = read_alphabet(ALPHABET_FILE)", script);
            Assert.DoesNotContain("GLYPHS = {", script);
            Assert.Contains("\"BS3DLibs\",\n", script);
            Assert.Contains("\"Prazsky.Core\", \"Render\", \"Gameplay\", \"LetterGlyphs.json\"", script);
        }

        /// <summary>
        /// The tightest bend <see cref="LetterShapes.MIN_BEND_RADIUS"/> states, solved from the file's arcs: a re-drawn bowl
        /// that bends tighter fails here before a tube folds through itself.
        /// </summary>
        [Fact]
        public void TheTightestBendIsTheFilesOwn()
        {
            float tightest = float.MaxValue;
            foreach (char c in ALPHABET)
                foreach (LetterStroke stroke in LetterShapes.Strokes(c))
                    if (stroke.IsArc)
                    {
                        float a = stroke.Second.X, b = stroke.Second.Y;
                        tightest = MathF.Min(tightest, MathF.Min(a * a, b * b) / MathF.Max(a, b));
                    }

            Assert.Equal(LetterShapes.MIN_BEND_RADIUS, tightest, 3);
        }

        /// <summary>
        /// An arc's nearest point is the nearest one, everywhere a shell reaches (#400): against a search over 4096 points
        /// of the arc, on a grid round every arc of the alphabet out to the glow's reach. Newton's method from the
        /// projected angle used to stop on the far side of a bowl whose centre lies inside the shell, where that angle is
        /// the farthest point rather than the nearest (the U's mouth at the contour's reach), and the skin had a notch there.
        /// </summary>
        [Fact]
        public void AnArcsNearestPointIsTheNearest()
        {
            const int SEARCH = 4096;
            const float REACH = 0.45f, STEP = 0.005f, TOLERANCE = 1e-4f;
            float worst = 0f;
            int wrong = 0;
            string where = null;

            foreach (char c in ALPHABET)
                foreach (LetterStroke stroke in LetterShapes.Strokes(c))
                {
                    if (!stroke.IsArc) continue;

                    BalloonSkin.Segment segment = new(stroke);
                    float low = MathF.Min(stroke.From, stroke.To), high = MathF.Max(stroke.From, stroke.To);
                    Vector2 centre = stroke.First, radii = stroke.Second;
                    Vector2[] search = new Vector2[SEARCH + 1];
                    for (int n = 0; n <= SEARCH; n++)
                    {
                        float t = low + (high - low) * n / SEARCH;
                        search[n] = centre + new Vector2(radii.X * MathF.Cos(t), radii.Y * MathF.Sin(t));
                    }

                    for (float x = centre.X - radii.X - REACH; x <= centre.X + radii.X + REACH; x += STEP)
                        for (float y = centre.Y - radii.Y - REACH; y <= centre.Y + radii.Y + REACH; y += STEP)
                        {
                            Vector2 p = new(x, y);
                            float truth = float.MaxValue;
                            foreach (Vector2 point in search) truth = MathF.Min(truth, Vector2.DistanceSquared(p, point));
                            truth = MathF.Sqrt(truth);
                            if (truth > REACH) continue;

                            float error = MathF.Sqrt(segment.Nearest(p, out _)) - truth;
                            if (error <= TOLERANCE) continue;

                            wrong++;
                            if (error > worst) { worst = error; where = $"'{c}' at ({x:F3}, {y:F3}): {truth + error:F4} for {truth:F4}"; }
                        }
                }

            _output.WriteLine($"{wrong} points farther than the nearest, the worst {where ?? "none"}");
            Assert.True(wrong == 0, $"{wrong} points; the worst {where}");
        }
    }
}
