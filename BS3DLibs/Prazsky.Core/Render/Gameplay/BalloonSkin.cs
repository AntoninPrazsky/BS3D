using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// One capital as <b>one balloon skin</b> (#1323): the surface of a distance field round the letter's skeleton,
    /// built on the CPU and handed to <see cref="BalloonLetterMesh"/> for the GPU. It is the game's road to what the logo's
    /// Blender scene builds (<c>Tools/logo-blender</c>, "A letter is one skin, not tubes"): there, balls along every stroke
    /// are fused on a grid and the skin is smoothed seventy times, so where two strokes meet there is a shallow valley
    /// rather than the crease two swept tubes cut into each other (<see cref="LetterMesh"/>, which the owner saw as tubes,
    /// not a balloon cut in the letter's shape).
    /// <para>
    /// <b>The field.</b> Each spline of the glyph (<see cref="LetterShapes"/>) is a tube: the distance from a point to the
    /// spline's curve, in the letter's plane, with the depth taken out of the plane over <c>flatness</c>, less the radius
    /// — so its zero set is a tube of that radius, squashed in depth by the flatness. The strokes of ONE spline are joined
    /// by a hard minimum, which is smooth already, since they leave one another tangentially. Two SPLINES are joined by a
    /// <b>smooth minimum</b> over <see cref="JOINT_BLEND"/>, which is the stretched membrane: a crease in an inner corner
    /// becomes a fillet. The normals are the field's own gradient, so the shading is as smooth as the field is, at any
    /// facet count; the Blender scene has to subdivide its skin for the same reason.
    /// </para>
    /// <para>
    /// <b>⚠ The blend is weighed by how far the two tubes' own normals turn from one another, and without that every joint
    /// grew a bump.</b> A smooth minimum adds material wherever the two distances it joins are about equal — which is the
    /// inner corner, where it is wanted, but also everywhere two strokes overlap with the same normal: the outer side of a
    /// corner, where both end on one ball, and the stem of a B or an E beside each bar that ends on its axis. There the
    /// two distances are equal over a whole region, and the plain blend swells the letter by a quarter of the blend width
    /// right where its outline should be straight. Weighed by the turn between the two normals the blend is full in a
    /// crease (the two faces meet at an angle) and nothing where the two surfaces are the same surface.
    /// </para>
    /// <para>
    /// <b>The skin.</b> The field is sampled on a grid of <c>cell</c> and skinned by surface nets: one vertex in every cell
    /// the surface crosses, at the mean of the crossings on its edges, and a quad across every grid edge the surface cuts.
    /// The result is closed by construction. Each vertex is then pulled onto the surface along the gradient (one Newton
    /// step, the grid's linear crossing being within a few thousandths of a cap height already) and given the gradient as
    /// its normal. A shell drawn flat (a rim, a mask) asks for neither: only its outline shows.
    /// </para>
    /// <para>
    /// <b>Pure and thread-safe</b>: it reads <see cref="LetterShapes"/>' tables and nothing else, so the wordmark builds all
    /// its skins at once on the thread pool and hands each to the device on the game's thread.
    /// </para>
    /// </summary>
    public sealed class BalloonSkin
    {
        /// <summary>
        /// The width of the smooth join between two strokes, in cap heights: how far to either side of an inner corner the
        /// fillet reaches. The Blender scene's smoothing reaches about 0.042 (its <c>JOINT_VOXEL</c> and
        /// <c>JOINT_SMOOTHING</c>), and it found the width decides how a thin streak of light crosses a corner: at 0.03
        /// the fill's streak turned back on itself in a tooth, at 0.042 it went round in a bow.
        /// </summary>
        public const float JOINT_BLEND = 0.05f;

        //How far the two tubes' normals must turn from one another before the join blends at all (one less the cosine of
        //the turn), and where it blends in full: nothing below about 11 degrees, everything above about 46.
        private const float BLEND_FROM = 0.02f, BLEND_AT = 0.30f;

        //Points along an arc, for the grid's extent and for the start Segment.Nearest falls back on, and Newton's steps at
        //most from a start to an arc's nearest point (most points arrive in two or three)
        private const int ARC_SAMPLES = 32;
        private const int ARC_NEWTON_STEPS = 6;

        //A Newton step on an arc's parameter shorter than this has arrived: 1e-4 radian moves a point of the widest bowl
        //(the D's, its radius half a cap height) by 0.00005, a five-hundredth of the finest cell the logo is built at
        private const float ARC_SETTLED = 1e-4f;

        //The step of the finite differences the gradient is taken with, as a share of a cell
        private const float GRADIENT_STEP = 0.1f;

        /// <summary>The character, resolved to upper case.</summary>
        public char Character { get; }

        /// <summary>The tube's radius in cap heights: half the stroke weight, or a rim's reach from the skeleton.</summary>
        public float Radius { get; }

        /// <summary>The skin's vertices: position, the field's gradient as the normal, and no texture coordinate.</summary>
        public VertexPositionNormalTexture[] Vertices { get; }

        /// <summary>Three indices a triangle, wound clockwise seen from outside (CLAUDE.md, "Triangle winding").</summary>
        public int[] Indices { get; }

        /// <summary>The skin's extent, for a bounding sphere.</summary>
        public BoundingBox Bounds { get; }

        private BalloonSkin(char character, float radius, VertexPositionNormalTexture[] vertices, int[] indices, BoundingBox bounds)
        {
            Character = character;
            Radius = radius;
            Vertices = vertices;
            Indices = indices;
            Bounds = bounds;
        }

        /// <summary>
        /// Builds one letter's skin.
        /// </summary>
        /// <param name="character">The letter, either case; one <see cref="LetterShapes"/> has strokes for.</param>
        /// <param name="radius">The tube's radius: half the stroke weight for the letter, more for a rim round it.</param>
        /// <param name="flatness">The tube's depth over its width: 1 is round, less is squashed towards the letter's plane.</param>
        /// <param name="cell">The grid's spacing in cap heights. The facets' size; the shading follows the gradient whatever it is.</param>
        /// <param name="fillCounters">Fill the glyph's closed counters (<see cref="LetterShapes.Counters"/>): a mask a contour runs round.</param>
        /// <param name="refine">Pull every vertex onto the surface and give it the gradient's normal: what a lit skin needs and a flat one does not.</param>
        //Compiled optimised from its first call, as are the field's three below: the build runs once, at load, so the
        //runtime's tiering would never get round to recompiling the loops it spends its time in
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public static BalloonSkin Build(char character, float radius, float flatness, float cell, bool fillCounters = false,
            bool refine = true)
        {
            char c = char.ToUpperInvariant(character);
            IReadOnlyList<LetterStroke[]> splines = LetterShapes.Splines(c);
            if (splines == null || splines.Count == 0)
                throw new ArgumentException($"'{character}' has no strokes to skin.", nameof(character));
            if (radius <= 0f) throw new ArgumentOutOfRangeException(nameof(radius));
            if (flatness <= 0f || flatness > 1f) throw new ArgumentOutOfRangeException(nameof(flatness));
            if (cell <= 0f) throw new ArgumentOutOfRangeException(nameof(cell));

            Field field = new(splines, fillCounters ? LetterShapes.Counters(c) : Array.Empty<Vector2[]>(), radius, flatness);

            //=== The grid: the skeleton's extent grown by the tube, the join's swell and two cells, symmetric in depth ===
            float pad = radius + JOINT_BLEND + 2f * cell;
            float depth = radius * flatness + JOINT_BLEND + 2f * cell;
            int nx = (int)MathF.Ceiling((field.Max.X - field.Min.X + 2f * pad) / cell) + 1;
            int ny = (int)MathF.Ceiling((field.Max.Y - field.Min.Y + 2f * pad) / cell) + 1;
            int nz = (int)MathF.Ceiling(2f * depth / cell) + 1;
            Vector3 origin = new(field.Min.X - pad, field.Min.Y - pad, -(nz - 1) * cell * 0.5f);

            float[] values = new float[nx * ny * nz];
            Column column = field.NewColumn();
            for (int j = 0; j < ny; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    float x = origin.X + i * cell, y = origin.Y + j * cell;
                    field.Fill(column, x, y);
                    for (int k = 0; k < nz; k++)
                        values[(k * ny + j) * nx + i] = field.Value(column, x, y, origin.Z + k * cell, out _);
                }
            }

            //=== A vertex in every cell the surface crosses ===
            int cx = nx - 1, cy = ny - 1, cz = nz - 1;
            int[] cellVertex = new int[cx * cy * cz];
            Array.Fill(cellVertex, -1);
            List<VertexPositionNormalTexture> vertices = new();
            Span<float> corner = stackalloc float[8];
            Column[] around = { field.NewColumn(), field.NewColumn(), field.NewColumn(), field.NewColumn(), field.NewColumn() };
            float h = GRADIENT_STEP * cell;
            Vector3 low = new(float.MaxValue), high = new(float.MinValue);

            for (int k = 0; k < cz; k++)
            for (int j = 0; j < cy; j++)
            for (int i = 0; i < cx; i++)
            {
                int inside = 0;
                for (int n = 0; n < 8; n++)
                {
                    corner[n] = values[((k + (n >> 2)) * ny + j + ((n >> 1) & 1)) * nx + i + (n & 1)];
                    if (corner[n] < 0f) inside++;
                }
                if (inside == 0 || inside == 8) continue;

                //The mean of the crossings on the cell's twelve edges, in the cell's own 0-1 frame
                Vector3 sum = Vector3.Zero;
                int crossings = 0;
                for (int n = 0; n < 8; n++)
                {
                    for (int axis = 0; axis < 3; axis++)
                    {
                        int bit = 1 << axis;
                        if ((n & bit) != 0) continue;
                        int m = n | bit;
                        if ((corner[n] < 0f) == (corner[m] < 0f)) continue;

                        float t = corner[n] / (corner[n] - corner[m]);
                        Vector3 a = new(n & 1, (n >> 1) & 1, n >> 2);
                        Vector3 b = new(m & 1, (m >> 1) & 1, m >> 2);
                        sum += a + (b - a) * t;
                        crossings++;
                    }
                }

                Vector3 p = origin + (new Vector3(i, j, k) + sum / crossings) * cell;
                Vector3 normal;

                if (refine)
                {
                    //One Newton step along the gradient, and the gradient for the normal. Five columns serve all seven
                    //values: the depth only enters a column's sums, not its nearest points.
                    field.Fill(around[0], p.X, p.Y);
                    field.Fill(around[1], p.X + h, p.Y);
                    field.Fill(around[2], p.X - h, p.Y);
                    field.Fill(around[3], p.X, p.Y + h);
                    field.Fill(around[4], p.X, p.Y - h);

                    float f = field.Value(around[0], p.X, p.Y, p.Z, out _);
                    Vector3 gradient = new(
                        field.Value(around[1], p.X + h, p.Y, p.Z, out _) - field.Value(around[2], p.X - h, p.Y, p.Z, out _),
                        field.Value(around[3], p.X, p.Y + h, p.Z, out _) - field.Value(around[4], p.X, p.Y - h, p.Z, out _),
                        field.Value(around[0], p.X, p.Y, p.Z + h, out _) - field.Value(around[0], p.X, p.Y, p.Z - h, out _));
                    gradient /= 2f * h;

                    float length2 = gradient.LengthSquared();
                    if (length2 > 1e-8f)
                    {
                        p -= gradient * (f / length2);
                        normal = gradient / MathF.Sqrt(length2);
                    }
                    else normal = Vector3.UnitZ;
                }
                else
                {
                    //The trilinear gradient of the cell's corners is enough for a shell whose shading nobody sees
                    normal = new Vector3(
                        corner[1] - corner[0] + corner[3] - corner[2] + corner[5] - corner[4] + corner[7] - corner[6],
                        corner[2] - corner[0] + corner[3] - corner[1] + corner[6] - corner[4] + corner[7] - corner[5],
                        corner[4] - corner[0] + corner[5] - corner[1] + corner[6] - corner[2] + corner[7] - corner[3]);
                    normal = normal.LengthSquared() > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitZ;
                }

                cellVertex[(k * cy + j) * cx + i] = vertices.Count;
                vertices.Add(new VertexPositionNormalTexture(p, normal, Vector2.Zero));
                low = Vector3.Min(low, p);
                high = Vector3.Max(high, p);
            }

            //=== A quad across every grid edge the surface cuts, between the four cells round it ===
            List<int> indices = new();
            int Cell(int i, int j, int k) => cellVertex[(k * cy + j) * cx + i];

            for (int k = 1; k < nz - 1; k++)
            for (int j = 1; j < ny - 1; j++)
            for (int i = 1; i < nx - 1; i++)
            {
                float here = values[(k * ny + j) * nx + i];
                bool inHere = here < 0f;

                //Along x, y and z: the next node, and the four cells round the edge between, in order round it. Taken in
                //that order the four turn right-handed about +x, -y and +z respectively.
                if ((values[(k * ny + j) * nx + i + 1] < 0f) != inHere)
                    AddQuad(indices, vertices, Cell(i, j - 1, k - 1), Cell(i, j, k - 1), Cell(i, j, k), Cell(i, j - 1, k),
                        turnsOutwards: inHere);
                if ((values[(k * ny + j + 1) * nx + i] < 0f) != inHere)
                    AddQuad(indices, vertices, Cell(i - 1, j, k - 1), Cell(i, j, k - 1), Cell(i, j, k), Cell(i - 1, j, k),
                        turnsOutwards: !inHere);
                if ((values[((k + 1) * ny + j) * nx + i] < 0f) != inHere)
                    AddQuad(indices, vertices, Cell(i - 1, j - 1, k), Cell(i, j - 1, k), Cell(i, j, k), Cell(i - 1, j, k),
                        turnsOutwards: inHere);
            }

            return new BalloonSkin(c, radius, vertices.ToArray(), indices.ToArray(), new BoundingBox(low, high));
        }

        /// <summary>
        /// One quad of the net as two triangles, split along its shorter diagonal. Its winding is the net's own, never the
        /// triangle's geometry: the four cells round a cut edge are taken in a fixed turn about it (<paramref
        /// name="turnsOutwards"/> when that turn's right-hand normal points out of the letter), and the front face is the
        /// one whose <c>(b - a) × (c - a)</c> points AWAY from the outward normal, as <c>MeshBuilder</c> words it. A
        /// triangle turned by its own cross product instead left the skin open wherever a pulled vertex skewed a quad: one
        /// half flipped and the other did not, and the diagonal they share ran the same way twice.
        /// </summary>
        private static void AddQuad(List<int> indices, List<VertexPositionNormalTexture> vertices, int a, int b, int c, int d,
            bool turnsOutwards)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0)
                throw new InvalidOperationException("A cut edge without its four cells: the grid's margin is too thin.");

            if (turnsOutwards) (b, d) = (d, b);

            if (Vector3.DistanceSquared(vertices[a].Position, vertices[c].Position)
                <= Vector3.DistanceSquared(vertices[b].Position, vertices[d].Position))
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(a); indices.Add(c); indices.Add(d);
            }
            else
            {
                indices.Add(a); indices.Add(b); indices.Add(d);
                indices.Add(b); indices.Add(c); indices.Add(d);
            }
        }

        /// <summary>What one point of the letter's plane knows of every spline and counter: the inputs the depth is folded into.</summary>
        private sealed class Column
        {
            public readonly float[] Distance;      //per spline: the distance to its curve in the plane
            public readonly Vector2[] Nearest;     //per spline: the nearest point of its curve
            public readonly float[] Counter;       //per counter: the signed distance to its polygon (negative inside)

            public Column(int splines, int counters)
            {
                Distance = new float[splines];
                Nearest = new Vector2[splines];
                Counter = new float[counters];
            }
        }

        /// <summary>The letter's distance field: its splines and, for a mask, its counters.</summary>
        private sealed class Field
        {
            private readonly Segment[][] _splines;
            private readonly Vector2[][] _counters;
            private readonly float _radius, _flatness;

            public readonly Vector2 Min, Max;

            public Field(IReadOnlyList<LetterStroke[]> splines, IReadOnlyList<Vector2[]> counters, float radius, float flatness)
            {
                _radius = radius;
                _flatness = flatness;
                _splines = new Segment[splines.Count][];
                Min = new Vector2(float.MaxValue);
                Max = new Vector2(float.MinValue);

                for (int s = 0; s < splines.Count; s++)
                {
                    _splines[s] = new Segment[splines[s].Length];
                    for (int n = 0; n < splines[s].Length; n++)
                    {
                        Segment segment = new(splines[s][n]);
                        _splines[s][n] = segment;
                        foreach (Vector2 point in segment.Outline())
                        {
                            Min = Vector2.Min(Min, point);
                            Max = Vector2.Max(Max, point);
                        }
                    }
                }

                _counters = new Vector2[counters.Count][];
                for (int n = 0; n < counters.Count; n++) _counters[n] = counters[n];
            }

            public Column NewColumn() => new(_splines.Length, _counters.Length);

            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            public void Fill(Column column, float x, float y)
            {
                Vector2 p = new(x, y);
                for (int s = 0; s < _splines.Length; s++)
                {
                    float best = float.MaxValue;
                    Vector2 nearest = default;
                    foreach (Segment segment in _splines[s])
                    {
                        float d2 = segment.Nearest(p, out Vector2 q);
                        if (d2 < best)
                        {
                            best = d2;
                            nearest = q;
                        }
                    }

                    column.Distance[s] = MathF.Sqrt(best);
                    column.Nearest[s] = nearest;
                }

                for (int n = 0; n < _counters.Length; n++) column.Counter[n] = PolygonDistance(_counters[n], p);
            }

            /// <summary>The field at a point of the column: the splines' tubes joined, then the counters filled.</summary>
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            public float Value(Column column, float x, float y, float z, out Vector3 gradient)
            {
                float zs = z / _flatness;
                float value = float.MaxValue;
                gradient = Vector3.UnitZ;

                for (int s = 0; s < column.Distance.Length; s++)
                {
                    Vector2 q = column.Nearest[s];
                    Vector3 away = new(x - q.X, y - q.Y, zs);
                    float length = away.Length();
                    float tube = length - _radius;
                    Vector3 normal = length > 1e-6f ? away / length : Vector3.UnitZ;

                    if (s == 0)
                    {
                        value = tube;
                        gradient = normal;
                        continue;
                    }

                    //The join, weighed by how far the two normals turn from one another (see the class remarks)
                    float turn = 1f - Vector3.Dot(gradient, normal);
                    float w = MathHelper.Clamp((turn - BLEND_FROM) / (BLEND_AT - BLEND_FROM), 0f, 1f);
                    float k = JOINT_BLEND * w * w * (3f - 2f * w);

                    if (k < 1e-6f)
                    {
                        if (tube < value)
                        {
                            value = tube;
                            gradient = normal;
                        }
                        continue;
                    }

                    float share = MathHelper.Clamp(0.5f + 0.5f * (tube - value) / k, 0f, 1f);   //1 keeps what was there
                    value = MathHelper.Lerp(tube, value, share) - k * share * (1f - share);
                    Vector3 blended = Vector3.Lerp(normal, gradient, share);
                    gradient = blended.LengthSquared() > 1e-12f ? Vector3.Normalize(blended) : normal;
                }

                //A counter is a slab over its polygon as deep as the tube, joined hard: a mask's fill, never lit
                for (int n = 0; n < column.Counter.Length; n++)
                    value = MathF.Min(value, MathF.Max(column.Counter[n], MathF.Abs(zs) - _radius));

                return value;
            }

            /// <summary>The signed distance to a simple polygon, negative inside (the even-odd rule over its edges).</summary>
            private static float PolygonDistance(Vector2[] polygon, Vector2 p)
            {
                float best = Vector2.DistanceSquared(p, polygon[0]);
                bool inside = false;

                for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i, i++)
                {
                    Vector2 e = polygon[j] - polygon[i];
                    Vector2 w = p - polygon[i];
                    Vector2 b = w - e * MathHelper.Clamp(Vector2.Dot(w, e) / Vector2.Dot(e, e), 0f, 1f);
                    best = MathF.Min(best, b.LengthSquared());

                    if ((polygon[i].Y > p.Y) != (polygon[j].Y > p.Y)
                        && p.X < (polygon[j].X - polygon[i].X) * (p.Y - polygon[i].Y) / (polygon[j].Y - polygon[i].Y) + polygon[i].X)
                        inside = !inside;
                }

                return (inside ? -1f : 1f) * MathF.Sqrt(best);
            }
        }

        /// <summary>One stroke, ready for nearest-point queries: a segment's two ends, or an arc's ellipse, its parameter range and samples.</summary>
        internal readonly struct Segment
        {
            private readonly bool _arc, _full;
            private readonly Vector2 _a, _b;          //a segment's ends; an arc's centre and radii
            private readonly float _low, _high;       //an arc's parameter range, ordered
            private readonly float _evolute;          //an arc's |rx² - ry²|: the half-extents of its evolute times each radius
            private readonly Vector2[] _samples;            //an arc's points, for the field's extent

            public Segment(LetterStroke stroke)
            {
                _arc = stroke.IsArc;
                _a = stroke.First;
                _b = stroke.Second;
                _low = MathF.Min(stroke.From, stroke.To);
                _high = MathF.Max(stroke.From, stroke.To);
                _full = _arc && _high - _low >= MathHelper.TwoPi - 1e-4f;
                _evolute = MathF.Abs(_b.X * _b.X - _b.Y * _b.Y);
                _samples = null;

                if (!_arc) return;

                _samples = new Vector2[ARC_SAMPLES + 1];
                for (int n = 0; n <= ARC_SAMPLES; n++)
                    _samples[n] = At(_low + (_high - _low) * n / ARC_SAMPLES);
            }

            private Vector2 At(float t)
            {
                (float s, float c) = MathF.SinCos(t);
                return new Vector2(_a.X + _b.X * c, _a.Y + _b.Y * s);
            }

            /// <summary>Points along the stroke, for the field's extent.</summary>
            public IEnumerable<Vector2> Outline()
            {
                if (!_arc)
                {
                    yield return _a;
                    yield return _b;
                    yield break;
                }

                foreach (Vector2 sample in _samples) yield return sample;
            }

            /// <summary>The squared distance from <paramref name="p"/> to the stroke, and the stroke's nearest point.</summary>
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            public float Nearest(Vector2 p, out Vector2 nearest)
            {
                if (!_arc)
                {
                    Vector2 ab = _b - _a;
                    float t = MathHelper.Clamp(Vector2.Dot(p - _a, ab) / Vector2.Dot(ab, ab), 0f, 1f);
                    nearest = _a + ab * t;
                    return Vector2.DistanceSquared(p, nearest);
                }

                //The point's own angle in the ellipse's frame scaled to a circle, held inside the arc (outside it, at the
                //nearer end, by distance: the nearer end round the circle is not the nearer one off the circle's centre, and
                //picked the S's far end, #400), then Newton's method on the parameter: the derivative of (e(t) - p) . e'(t),
                //whose zero is the nearest point. The seed is where a circle's nearest point is, and this alphabet's
                //ellipses are nearly circles (their radii differ by 1.4 at most), so two or three steps land on it; it
                //replaced a search over 33 samples, which was most of a lit letter's build.
                float angle = MathF.Atan2((p.Y - _a.Y) / _b.Y, (p.X - _a.X) / _b.X);
                if (!_full)
                {
                    float into = _low + Wrap(angle - _low);
                    angle = into <= _high ? into
                        : Vector2.DistanceSquared(p, At(_high)) < Vector2.DistanceSquared(p, At(_low)) ? _high : _low;
                }

                float best = Descend(p, ref angle, out bool settled);
                Vector2 d = p - _a;
                if (!settled || (MathF.Abs(d.X) * _b.X <= _evolute && MathF.Abs(d.Y) * _b.Y <= _evolute))
                {
                    //Near an ellipse's centre (inside its evolute's bounds, the one place a point has more than one
                    //nearest-looking point on it) the projected angle can be the FARTHEST point, where the distance bends
                    //the wrong way for Newton, a point on a stretch so flat that the steps run out before they arrive, or
                    //the far one of two minima: a shell fatter than the bowl's half-width then had a notch inside it, the
                    //U's mouth, the D's bowl and the O's at the contour's reach (#400, AnArcsNearestPointIsTheNearest).
                    //There alone, start again from the nearest of the samples
                    int closest = 0;
                    float closestDistance = float.MaxValue;
                    for (int n = 0; n <= ARC_SAMPLES; n++)
                    {
                        float distance = Vector2.DistanceSquared(p, _samples[n]);
                        if (distance < closestDistance) { closestDistance = distance; closest = n; }
                    }

                    float again = _low + (_high - _low) * closest / ARC_SAMPLES;
                    float second = Descend(p, ref again, out _);
                    if (second < best) { best = second; angle = again; }
                }

                nearest = At(angle);
                return best;
            }

            //Newton's steps from angle towards the nearest point, angle left where the distance is least of the start and
            //the steps; settled is false unless a step came to rest (moved less than ARC_SETTLED, or pressed against an
            //end of the arc), so a start on a maximum's side or on a stretch too flat to cross in the steps given says so
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private float Descend(Vector2 p, ref float angle, out bool settled)
            {
                float start = angle;
                float best = Vector2.DistanceSquared(p, At(angle));
                settled = false;
                for (int step = 0; step < ARC_NEWTON_STEPS; step++)
                {
                    (float s, float c) = MathF.SinCos(angle);
                    Vector2 offset = new(_b.X * c, _b.Y * s);
                    Vector2 tangent = new(-_b.X * s, _b.Y * c);
                    Vector2 from = _a + offset - p;

                    float f = Vector2.Dot(from, tangent);
                    float slope = Vector2.Dot(tangent, tangent) - Vector2.Dot(from, offset);
                    if (slope <= 1e-6f) break;

                    float next = angle - f / slope;
                    if (!_full) next = MathHelper.Clamp(next, _low, _high);
                    bool rested = MathF.Abs(next - angle) < ARC_SETTLED;
                    angle = next;
                    if (rested)
                    {
                        settled = true;
                        break;
                    }
                }

                float refined = Vector2.DistanceSquared(p, At(angle));
                if (refined <= best) return refined;

                angle = start;
                return best;
            }

            //An angle taken into [0, 2 pi)
            private static float Wrap(float angle)
            {
                angle %= MathHelper.TwoPi;
                return angle < 0f ? angle + MathHelper.TwoPi : angle;
            }
        }
    }

    /// <summary>
    /// A <see cref="BalloonSkin"/> on the GPU (#1323): one letter the wordmark draws, in the frame <see cref="LetterMesh"/>
    /// used (the left sidebearing at <c>x = 0</c>, the baseline at <c>y = 0</c>, centred on <c>z = 0</c>).
    /// </summary>
    public sealed class BalloonLetterMesh : IProceduralMesh, IDisposable
    {
        /// <summary>The character this mesh draws, as it was resolved (always upper case).</summary>
        public char Character { get; }

        /// <summary>The skin's radius in cap heights, as it was built.</summary>
        public float Radius { get; }

        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        public BalloonLetterMesh(GraphicsDevice device, BalloonSkin skin)
        {
            Character = skin.Character;
            Radius = skin.Radius;

            VertexBuffer = new VertexBuffer(device, VertexPositionNormalTexture.VertexDeclaration, skin.Vertices.Length,
                BufferUsage.WriteOnly);
            VertexBuffer.SetData(skin.Vertices);

            if (skin.Vertices.Length <= ushort.MaxValue)
            {
                short[] narrow = new short[skin.Indices.Length];
                for (int n = 0; n < narrow.Length; n++) narrow[n] = unchecked((short)skin.Indices[n]);
                IndexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, narrow.Length, BufferUsage.WriteOnly);
                IndexBuffer.SetData(narrow);
            }
            else
            {
                IndexBuffer = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, skin.Indices.Length, BufferUsage.WriteOnly);
                IndexBuffer.SetData(skin.Indices);
            }

            PrimitiveCount = skin.Indices.Length / 3;
            BoundingSphere = BoundingSphere.CreateFromBoundingBox(skin.Bounds);
        }

        public void Dispose()
        {
            VertexBuffer?.Dispose();
            IndexBuffer?.Dispose();

            VertexBuffer = null;
            IndexBuffer = null;
        }
    }
}
