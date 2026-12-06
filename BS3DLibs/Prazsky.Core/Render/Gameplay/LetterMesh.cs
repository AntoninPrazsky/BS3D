using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// One capital letter as a solid of <b>round tubes</b> (#248): a mono-line skeleton — straight segments and
    /// elliptical arcs — swept as a circular tube with a domed end on every terminal, so a letter reads as a
    /// bent, inflated pipe rather than as a slab of type. It is the geometry the game's 3D wordmark is built
    /// from (see <c>TitleWordmark</c> in the game).
    /// <para>
    /// <b>Why tubes and not extruded font outlines.</b> The obvious road was the real Anton outlines the 2D
    /// title is set in, pulled into depth. Two things ruled against it, and the second is the one that
    /// decided it. First, cost: a closed outline with counters needs a polygon triangulator with hole
    /// merging, which is the only piece of geometry maths in this repository that would have had no
    /// precedent — and a triangulator's failures are invisible in the code and only show as a wrong picture.
    /// Second, and more important: an extruded letter's front face is <b>one flat plane with one constant
    /// normal</b>, so it takes one flat shade from the light rig and its three-dimensionality lives entirely
    /// on the bevel. A round cross-section has every normal in the half-circle facing the lens, so it carries
    /// a light-to-dark gradient, a specular streak down its length and a Fresnel rim on its silhouette — the
    /// same three things that make this game's balls read as spheres rather than as discs. A wordmark whose
    /// whole job is to say "this game is 3D" wants the shape that says it loudest.
    /// </para>
    /// <para>
    /// <b>The letterforms are authored here, not derived from a font.</b> They are a geometric mono-line
    /// alphabet (see <see cref="LetterShapes"/>) — one stroke width throughout, circles for the bowls — which
    /// is the family a tube can actually be: a face with modulated stroke weight cannot be swept with one
    /// radius, and a condensed poster face's flat terminals fight a domed end. Eleven capitals and a space
    /// are authored, which is what the game's name needs; this is a wordmark, not a typesetter.
    /// </para>
    /// <para>
    /// The letter stands on <b>y = 0</b> and is <see cref="LetterShapes.CAP_HEIGHT"/> tall in mesh units, with
    /// its left sidebearing at <b>x = 0</b>, so a caller scales by the cap height it wants and walks the pen by
    /// <see cref="Advance"/>. Nothing here knows how big a title is. The tube is centred on the plane
    /// <b>z = 0</b>, so a letter is as deep as it is thick and turning it about Y shows its round side.
    /// </para>
    /// </summary>
    public sealed class LetterMesh : IProceduralMesh, IDisposable
    {
        //FACETS AROUND THE TUBE. The wordmark stands about an eighth of the frame's height per capital, so a
        //tube is roughly a fortieth of the frame's width across — nothing like the trophy's 64, and nothing
        //like a scattered prop's 12 either, because the silhouette of every stroke is on show against the sky
        //and the specular streak runs along it. Sixteen puts the facet error on a tube of that size well under
        //a pixel at 1600x900 and still under one at 4K, since the wordmark is sized in fractions of the frame
        //rather than in pixels.
        private const int DEFAULT_SIDES = 16;

        //RINGS IN A DOMED END, from the equator to the pole. Three is a dome; two reads as a chamfered cut and
        //one is a cone. It is per TERMINAL rather than per letter, and a letter like E has eight of them, which
        //is why this is not simply raised: see the vertex budget in the class remarks below.
        private const int CAP_RINGS = 3;

        //HOW FAR AN ARC MAY DEPART FROM THE CHORD THAT REPLACES IT, in cap heights. The step count of every
        //arc is solved from this rather than fixed, so a bowl of radius 0.5 and a shoulder of radius 0.25 come
        //out equally round instead of the small one being over-sampled and the large one visibly polygonal.
        //0.0015 of a cap height is a fifth of a pixel at the size the wordmark stands on a 1080p frame, and
        //still about a third of a pixel at 4K.
        private const float ARC_TOLERANCE = 0.0015f;

        /// <summary>The character this mesh draws, as it was resolved (always upper case).</summary>
        public char Character { get; }

        /// <summary>
        /// How far the pen moves after this letter, in cap heights, <b>before</b> tracking and before the tube's
        /// own radius is accounted for. See <see cref="LetterShapes.Advance"/>.
        /// </summary>
        public float Advance { get; }

        /// <summary>The tube's radius in cap heights, as it was built. Half the stroke weight.</summary>
        public float TubeRadius { get; }

        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        /// <summary>
        /// Builds one letter. A character with no strokes (a space) is not a mesh and throws — the caller lays
        /// spaces out by <see cref="LetterShapes.Advance"/> and never asks for geometry it cannot see.
        /// </summary>
        /// <param name="tubeRadius">
        /// Half the stroke weight, in cap heights. It is a parameter rather than a constant because the
        /// wordmark builds every letter twice — once at the stroke weight and once fatter, for the dark
        /// keyline behind it — and the two have to come off the same skeleton or the outline would not
        /// follow the letter.
        /// </param>
        /// <param name="sides">Facets around the tube; the outline pass asks for fewer, being one flat tone.</param>
        public LetterMesh(GraphicsDevice device, char character, float tubeRadius, int sides = DEFAULT_SIDES)
        {
            Character = char.ToUpperInvariant(character);
            TubeRadius = tubeRadius;

            IReadOnlyList<LetterStroke> strokes = LetterShapes.Strokes(Character);
            if (strokes == null || strokes.Count == 0)
                throw new ArgumentException($"'{character}' has no strokes to sweep.", nameof(character));

            //Refused rather than built, for MeshBuilder's reason: a tube this fat folds through itself on the
            //inside of the alphabet's tightest bend, and a fold does not announce itself in the code — it comes
            //out as a flat wrong-facing patch across a counter. See LetterShapes.MIN_BEND_RADIUS, which this
            //cost a defect to learn.
            if (tubeRadius >= LetterShapes.MIN_BEND_RADIUS)
                throw new ArgumentOutOfRangeException(nameof(tubeRadius), tubeRadius,
                    $"A tube swept along this alphabet folds through itself at or above " +
                    $"{LetterShapes.MIN_BEND_RADIUS} (its tightest bend). Take a fraction of that instead.");

            Advance = LetterShapes.Advance(Character);

            MeshBuilder builder = new();
            foreach (LetterStroke stroke in strokes)
                SweepStroke(builder, stroke, tubeRadius, sides);

            (VertexBuffer, IndexBuffer, PrimitiveCount) = builder.Build(device);

            //Conservative and cheap: the letter's own em box grown by the tube, which also covers the domes.
            //Nothing culls against it (no instanced draw in this repository reads IProceduralMesh's sphere) —
            //it is the interface's contract, and a wordmark held against the lens is the last thing that
            //should ever be culled anyway.
            float halfWidth = Advance * 0.5f + tubeRadius;
            float halfHeight = LetterShapes.CAP_HEIGHT * 0.5f + tubeRadius;
            BoundingSphere = new BoundingSphere(
                new Vector3(Advance * 0.5f, LetterShapes.CAP_HEIGHT * 0.5f, 0f),
                MathF.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight + tubeRadius * tubeRadius));
        }

        /// <summary>
        /// One stroke: a circular tube swept along the stroke's own path with a hemispherical dome closing each
        /// end. The sweep's frame is <b>fixed</b> rather than parallel-transported — Z is out of the letter's
        /// plane and every path here is planar, so there is no twist to accumulate and none of a Frenet frame's
        /// flip where the curvature reverses. That is <see cref="TrophyMesh"/>'s handle, and the argument is
        /// the same one.
        /// <para>
        /// The dome is not a separate cap: it is <b>extra rings on the same sweep</b>, prepended and appended,
        /// whose radius shrinks by <c>sin θ</c> while their centre walks out along the tangent by
        /// <c>cos θ</c> and their normal tilts with them. So the wall loop below closes the letter's ends
        /// without knowing they are ends, and the tube meets its dome with no crease and no seam.
        /// </para>
        /// <para>
        /// Where two strokes share an endpoint the two domes simply overlap, and the joint reads as a ball
        /// where the strokes meet — which is what a letter drawn with a round nib looks like, and is the
        /// reason no mitring or welding is done here. The cost of that decision is the terminal count: E has
        /// eight domes and eight overlapping hemispheres, at <see cref="CAP_RINGS"/> rings apiece.
        /// </para>
        /// </summary>
        private static void SweepStroke(MeshBuilder builder, LetterStroke stroke, float radius, int sides)
        {
            const int capRings = CAP_RINGS;

            //The skeleton, then the domes on either end of it. Sampled into a list rather than an array
            //because an arc's step count is solved from its own curvature, so the length is not known until
            //it has been walked; this runs once, at load, so the allocation is not on any frame's path.
            List<(Vector3 Centre, Vector3 Tangent)> path = stroke.Sample(ARC_TOLERANCE);

            int ringCount = path.Count + 2 * capRings;
            Vector3[,] ring = new Vector3[ringCount, sides];
            Vector3[,] ringNormal = new Vector3[ringCount, sides];
            bool[] degenerate = new bool[ringCount];

            for (int r = 0; r < ringCount; r++)
            {
                //Which sample this ring belongs to, and how far round the dome it is. theta is the polar
                //angle away from the equator: 0 on the tube proper, pi/2 at a pole.
                int sample;
                float theta;
                float alongTangent;

                if (r < capRings)
                {
                    sample = 0;
                    theta = (capRings - r) / (float)capRings * MathHelper.PiOver2;
                    alongTangent = -MathF.Sin(theta);        //the entry dome walks BACK along the tangent
                }
                else if (r >= capRings + path.Count)
                {
                    sample = path.Count - 1;
                    theta = (r - (capRings + path.Count) + 1) / (float)capRings * MathHelper.PiOver2;
                    alongTangent = MathF.Sin(theta);
                }
                else
                {
                    sample = r - capRings;
                    theta = 0f;
                    alongTangent = 0f;
                }

                (Vector3 centre, Vector3 tangent) = path[sample];

                float ringRadius = radius * MathF.Cos(theta);
                Vector3 ringCentre = centre + tangent * (radius * alongTangent);

                degenerate[r] = ringRadius <= 1e-5f;

                Vector3 axis1 = Vector3.UnitZ;              //out of the letter's plane
                Vector3 axis2 = Vector3.Normalize(Vector3.Cross(tangent, axis1));

                //The normal tilts with the dome: on the tube it is purely radial, at a pole purely tangential.
                float tilt = MathF.Sign(alongTangent) * MathF.Sin(theta);
                float radial = MathF.Cos(theta);

                for (int i = 0; i < sides; i++)
                {
                    float phi = i / (float)sides * MathHelper.TwoPi;
                    (float sp, float cp) = MathF.SinCos(phi);

                    Vector3 outward = axis1 * cp + axis2 * sp;

                    ring[r, i] = ringCentre + outward * ringRadius;
                    ringNormal[r, i] = Vector3.Normalize(outward * radial + tangent * tilt);
                }
            }

            //The wall, including both domes. A ring that has collapsed to a pole is emitted as triangles
            //rather than as quads with two coincident corners — a degenerate quad is two triangles of which
            //one has no area, and the builder would have to decide the winding of a triangle that has none.
            for (int r = 0; r < ringCount - 1; r++)
            {
                bool lowPole = degenerate[r];
                bool highPole = degenerate[r + 1];
                if (lowPole && highPole) continue;

                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;

                    Vector3 face = Vector3.Normalize(
                        ringNormal[r, i] + ringNormal[r, j] + ringNormal[r + 1, i] + ringNormal[r + 1, j]);

                    Vector2 low = Vector2.Zero, high = Vector2.Zero;

                    if (highPole)
                        builder.AddTriangle(
                            ring[r, i], ring[r, j], ring[r + 1, i],
                            ringNormal[r, i], ringNormal[r, j], ringNormal[r + 1, i], low, low, high, face);
                    else if (lowPole)
                        builder.AddTriangle(
                            ring[r, i], ring[r + 1, j], ring[r + 1, i],
                            ringNormal[r, i], ringNormal[r + 1, j], ringNormal[r + 1, i], low, high, high, face);
                    else
                        builder.AddQuad(
                            ring[r, i], ring[r, j], ring[r + 1, j], ring[r + 1, i],
                            ringNormal[r, i], ringNormal[r, j],
                            ringNormal[r + 1, j], ringNormal[r + 1, i], low, low, high, high, face);
                }
            }
        }

        public void Dispose()
        {
            VertexBuffer?.Dispose();
            IndexBuffer?.Dispose();

            VertexBuffer = null;
            IndexBuffer = null;
        }
    }

    /// <summary>
    /// One stroke of a letter's skeleton: either a straight segment or an elliptical arc, in the letter's own
    /// em plane (<c>x</c> right from the left sidebearing, <c>y</c> up from the baseline, <c>z = 0</c>).
    /// <para>
    /// An arc carries a <b>signed</b> sweep — its end angle may be less than its start (see <see cref="Arc"/>) —
    /// because the direction the pen travels is what an S and a 3 are made of, and reversing one of their two
    /// bowls turns the letter into a spiral. Elliptical rather than circular so a bowl can be wider than it is
    /// tall (D's) or narrower (B's), which is most of what tells one capital's bowl from another's.
    /// </para>
    /// </summary>
    internal readonly struct LetterStroke
    {
        private readonly bool _isArc;
        private readonly Vector2 _a, _b;         //segment: the two ends. Arc: the centre and the two radii.
        private readonly float _from, _to;       //arc only, radians

        private LetterStroke(bool isArc, Vector2 a, Vector2 b, float from, float to)
        {
            _isArc = isArc;
            _a = a;
            _b = b;
            _from = from;
            _to = to;
        }

        /// <summary>True for an elliptical arc, false for a straight segment.</summary>
        public bool IsArc => _isArc;

        /// <summary>A segment's start; an arc's centre.</summary>
        public Vector2 First => _a;

        /// <summary>A segment's end; an arc's two radii (x, y).</summary>
        public Vector2 Second => _b;

        /// <summary>An arc's start and end angles in radians, signed as the pen travels; zero on a segment.</summary>
        public float From => _from;

        /// <inheritdoc cref="From"/>
        public float To => _to;

        /// <summary>A straight segment from (<paramref name="x0"/>, <paramref name="y0"/>) to (<paramref name="x1"/>, <paramref name="y1"/>).</summary>
        public static LetterStroke Line(float x0, float y0, float x1, float y1) =>
            new(false, new Vector2(x0, y0), new Vector2(x1, y1), 0f, 0f);

        /// <summary>
        /// An elliptical arc about (<paramref name="cx"/>, <paramref name="cy"/>) with radii
        /// <paramref name="rx"/>/<paramref name="ry"/>, from <paramref name="fromDegrees"/> to
        /// <paramref name="toDegrees"/> — measured the mathematician's way (0 towards +x, 90 towards +y) and
        /// travelled in the direction the two imply, so a descending sweep is written as the larger angle
        /// first.
        /// </summary>
        public static LetterStroke Arc(float cx, float cy, float rx, float ry, float fromDegrees, float toDegrees) =>
            new(true, new Vector2(cx, cy), new Vector2(rx, ry),
                MathHelper.ToRadians(fromDegrees), MathHelper.ToRadians(toDegrees));

        /// <summary>
        /// The stroke as a chain of ring centres with the exact tangent at each — never a difference of
        /// neighbouring samples, which has nothing on one side of it at the ends and is where a swept frame
        /// goes wrong first.
        /// <para>
        /// A segment is two samples: a straight tube needs no more, and adding rings along it would only
        /// spend vertices. An arc's step count is solved from <paramref name="tolerance"/>: the sagitta of a
        /// circular arc over an angle <c>d</c> is <c>r(1 - cos(d/2))</c>, near enough <c>r d² / 8</c>, so the
        /// step that keeps the chord within the tolerance is <c>sqrt(8 t / r)</c> — taken against the
        /// <b>larger</b> radius of the ellipse, which is where the departure is worst.
        /// </para>
        /// </summary>
        public List<(Vector3 Centre, Vector3 Tangent)> Sample(float tolerance)
        {
            List<(Vector3, Vector3)> samples = new();

            if (!_isArc)
            {
                Vector3 tangent = Vector3.Normalize(new Vector3(_b.X - _a.X, _b.Y - _a.Y, 0f));
                samples.Add((new Vector3(_a.X, _a.Y, 0f), tangent));
                samples.Add((new Vector3(_b.X, _b.Y, 0f), tangent));
                return samples;
            }

            float span = _to - _from;
            float radius = MathF.Max(_b.X, _b.Y);
            float step = MathF.Sqrt(8f * tolerance / MathF.Max(radius, 1e-4f));
            int steps = Math.Max(2, (int)MathF.Ceiling(MathF.Abs(span) / step));

            for (int i = 0; i <= steps; i++)
            {
                float angle = _from + span * i / steps;
                (float sa, float ca) = MathF.SinCos(angle);

                //The ellipse and its own derivative with respect to the parameter, which is exact. The sign of
                //the span carries the direction of travel into the tangent, which is what keeps the domes on
                //the outside of the stroke rather than inside it.
                Vector3 centre = new(_a.X + _b.X * ca, _a.Y + _b.Y * sa, 0f);
                Vector3 tangent = Vector3.Normalize(new Vector3(-_b.X * sa * span, _b.Y * ca * span, 0f));

                samples.Add((centre, tangent));
            }

            return samples;
        }
    }
}
