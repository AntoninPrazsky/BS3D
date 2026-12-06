using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The seats in the forest's floor (#1224): the litter that has gathered round the foot of everything that stands on it or lies
    /// on it, on High and Ultra. A trunk used to end in a flat cut on an even floor, a boulder in a sharp line; the references bank
    /// needles and moss against both, and the ground under them is dark.
    /// <para>
    /// <b>A seat is the floor itself</b> (<c>Forest.fx</c>'s <c>ForestSeat</c>), as the bank round the island is (#983): its mesh rises
    /// against the wood and sinks under the ground at its rim, and everything on it is worked out from the same world point as the
    /// ground's, so where the two meet they are one picture. It is drawn before the grid, so the ground it hides is turned away
    /// unshaded. One mesh for the whole wood, built once off the ground <b>as it is drawn</b> (<see cref="TerrainGridCache.DrawnHeight"/>):
    /// the grid's triangles lie up to 0.09 off the height field in the clearing and 0.37 on the hills, more than a seat is
    /// high at its rim.
    /// </para>
    /// <para>
    /// Every seat has the same number of triangles, so the seats are laid out by cell round the axis and drawn in the runs a frustum
    /// meets, as the dressing's instances are (<see cref="InstanceCells"/>).
    /// </para>
    /// </summary>
    public sealed class ForestSeats : IDisposable
    {
        /// <summary>
        /// One seat: where its wood stands (x, z), the wood's axis on the ground and half its length along it (a log's; 0 for what
        /// stands), the wood's radius at the ground, how high the litter lies against it, how far past it the litter runs, and how
        /// much of it is dug earth rather than litter (a pole's).
        /// </summary>
        internal readonly record struct Seat(Vector2 Centre, Vector2 Axis, float Half, float Wood, float Rise, float Reach, float Earth);

        /// <summary>How far from the arena's axis a foot is seated: past it a seat is under two pixels high from every lens that flies there.</summary>
        public const float REACH = 210f;

        internal const int SIDES = 18;

        //The rings from inside the wood to the rim, as shares of the reach: close at the wood, where the litter is steep
        private static readonly float[] RINGS = { 0f, 0.14f, 0.32f, 0.56f, OVER, 1f };

        internal static int TrianglesPerSeat => (RINGS.Length - 1) * SIDES * 2 + SIDES;

        /// <summary>Where a seat's inner ring stands, as a share of the wood's radius; how sharply the litter falls away from the wood;
        /// how far over the ground it lies up to <see cref="OVER"/> of its reach, and how far under it the rim.</summary>
        internal const float INNER = 0.65f, FALL = 2.2f, LIFT = 0.03f, SINK = 0.08f;

        /// <summary>
        /// The share of its reach a seat lies over the ground to, and where nothing is left on it but the floor: it goes under the ground
        /// past that, so the line where the two meet is drawn in one colour. A seat that sank all the way out met the ground at half its
        /// reach, where it is dark and bare, and stood on the floor as a dark disc with an edge.
        /// </summary>
        internal const float OVER = 0.9f;

        private VertexBuffer _vertices;
        private IndexBuffer _indices;
        private readonly InstanceCells _cells;

        /// <summary>How many feet are seated.</summary>
        public int Count { get; }

        internal ForestSeats(GraphicsDevice device, IReadOnlyList<Seat> seats, Func<float, float, float> drawn, Func<float, float, float> ground)
        {
            Count = seats.Count;
            (List<VertexPositionNormalTexture> vertices, List<int> indices, InstanceCells cells) = Build(seats, drawn, ground);
            _cells = cells;
            if (Count == 0) return;
            (_vertices, _indices) = TubeGeometry.Upload(device, vertices, indices);
        }

        /// <summary>Every seat's mesh in one list, in its cells' order.</summary>
        /// <param name="seats">The seats.</param>
        /// <param name="drawn">The ground as the grid draws it, which the litter lies on.</param>
        /// <param name="ground">The height field, which the ground is lit by (<c>TerrainNormal</c>).</param>
        internal static (List<VertexPositionNormalTexture> Vertices, List<int> Indices, InstanceCells Cells) Build(IReadOnlyList<Seat> seats,
            Func<float, float, float> drawn, Func<float, float, float> ground)
        {
            var indices = new List<int>(seats.Count * TrianglesPerSeat * 3);
            var centres = new Vector3[seats.Count];
            var radii = new float[seats.Count];
            for (int i = 0; i < seats.Count; i++)
            {
                Seat seat = seats[i];
                centres[i] = new Vector3(seat.Centre.X, drawn(seat.Centre.X, seat.Centre.Y), seat.Centre.Y);
                radii[i] = seat.Half + seat.Wood + seat.Reach * MOST_REACH + seat.Rise;
            }
            InstanceCells cells = InstanceCells.Build(centres, radii, out int[] order);

            //Half a million heights: a tenth of a second of every launch on one core
            int perSeat = RINGS.Length * SIDES + 1;
            var points = new VertexPositionNormalTexture[seats.Count * perSeat];
            Parallel.For(0, order.Length, k =>
            {
                for (int ring = 0; ring < RINGS.Length; ring++)
                    for (int s = 0; s < SIDES; s++)
                        points[k * perSeat + ring * SIDES + s] = Point(seats[order[k]], RINGS[ring], s, drawn, ground);
            });
            var vertices = new List<VertexPositionNormalTexture>(points);

            for (int first = 0; first < vertices.Count; first += perSeat)
            {
                for (int ring = 0; ring + 1 < RINGS.Length; ring++)
                    for (int s = 0; s < SIDES; s++)
                    {
                        int next = (s + 1) % SIDES;
                        int a = first + ring * SIDES + s, b = first + ring * SIDES + next, c = a + SIDES, d = b + SIDES;
                        indices.Add(a); indices.Add(c); indices.Add(b);
                        indices.Add(b); indices.Add(c); indices.Add(d);
                    }

                //Shut over the wood, which stands through it: where a log goes under the ground, nothing does
                Vector3 middle = Vector3.Zero, up = Vector3.Zero;
                for (int s = 0; s < SIDES; s++)
                {
                    middle += vertices[first + s].Position / SIDES;
                    up += vertices[first + s].Normal;
                }
                int top = first + perSeat - 1;
                vertices[top] = new VertexPositionNormalTexture(middle, Vector3.Normalize(up), vertices[first].TextureCoordinate);
                for (int s = 0; s < SIDES; s++)
                {
                    indices.Add(top); indices.Add(first + s); indices.Add(first + (s + 1) % SIDES);
                }
            }
            return (vertices, indices, cells);
        }

        //The share of its reach past the wood a seat is more than the floor over: a little under OVER, which is measured from inside the wood
        private const float NEAR = 0.84f;

        //How far past its reach the most uneven seat runs (Uneven's range)
        private const float MOST_REACH = 1.45f;

        //The litter lies unevenly: a few sines round the foot off where it stands, about 1
        private static float Uneven(Seat seat, float angle, float salt)
        {
            float phase = seat.Centre.X * 1.37f + seat.Centre.Y * 2.11f + salt;
            return 1f + 0.24f * MathF.Sin(angle * 2f + phase) + 0.14f * MathF.Sin(angle * 3f + phase * 1.7f) + 0.07f * MathF.Sin(angle * 5f + phase * 2.9f);
        }

        private static VertexPositionNormalTexture Point(Seat seat, float share, int side, Func<float, float, float> drawn, Func<float, float, float> ground)
        {
            //Half a step off the quarter turns, so no point of a log's lies on the line between its two round ends
            float angle = MathHelper.TwoPi * (side + 0.5f) / SIDES;
            (float sin, float cos) = MathF.SinCos(angle);
            var across = new Vector2(-seat.Axis.Y, seat.Axis.X);
            Vector2 way = seat.Axis * cos + across * sin;
            Vector2 from = seat.Centre + seat.Axis * (cos > 0f ? seat.Half : -seat.Half);

            float reach = seat.Reach * Uneven(seat, angle, 0f), rise = seat.Rise * Uneven(seat, angle, 4.1f);
            float inner = seat.Wood * INNER;
            float out_ = inner + (seat.Wood - inner + reach) * share;
            Vector2 at = from + way * out_;

            //The slope of the litter outwards, on the slope of the ground the floor is lit by: where it goes under only the ground's is left
            float left = MathF.Max(0f, 1f - share / OVER);
            float lies = rise * MathF.Pow(left, FALL);
            float steep = -rise * FALL * MathF.Pow(left, FALL - 1f) / ((seat.Wood - inner + reach) * OVER);
            const float E = 1.2f;   //TerrainNormal's own step
            float h = ground(at.X, at.Y);
            float slopeX = (ground(at.X + E, at.Y) - h) / E + steep * way.X, slopeZ = (ground(at.X, at.Y + E) - h) / E + steep * way.Y;

            //How near the wood, 1 against it and 0 where the seat is floor again: what gathers there and how dark it is
            float bark = MathHelper.Clamp((out_ - seat.Wood) / (reach * NEAR), 0f, 1f);
            return new VertexPositionNormalTexture(new Vector3(at.X, drawn(at.X, at.Y) + lies + (share > OVER ? -SINK : LIFT), at.Y),
                Vector3.Normalize(new Vector3(-slopeX, 1f, -slopeZ)), new Vector2(1f - bark, seat.Earth));
        }

        /// <summary>Draws the seats a frustum can meet, with whatever program and states are set.</summary>
        internal void Draw(GraphicsDevice device, BoundingFrustum frustum)
        {
            if (Count == 0) return;
            device.SetVertexBuffer(_vertices);
            device.Indices = _indices;
            int runs = _cells.Runs(frustum);
            for (int r = 0; r < runs; r++)
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, _cells.RunStart[r] * TrianglesPerSeat * 3, _cells.RunCount[r] * TrianglesPerSeat);
        }

        public void Dispose()
        {
            _vertices?.Dispose();
            _vertices = null;
            _indices?.Dispose();
            _indices = null;
        }

        #region What is seated

        /// <summary>
        /// A seat for every foot of <paramref name="planting"/> within <see cref="REACH"/> as High and Ultra plant it: the spruces, the
        /// broadleaves, the boulders, the stumps, the snags, the logs, the understorey and the lamps' poles. The turbine's foot
        /// is on a pad of its own, far past it.
        /// </summary>
        internal static List<Seat> Of(ForestSceneConfig config, ForestScatter planting, ForestLampLayout lamps, Func<float, float, float> drawn)
        {
            var seats = new List<Seat>();

            static float ScaleOf(Matrix world) => new Vector3(world.M11, world.M12, world.M13).Length();
            void Round(Matrix world, float wood, float rise, float reach, float earth = 0f)
            {
                if (world.M41 * world.M41 + world.M43 * world.M43 > REACH * REACH) return;
                seats.Add(new Seat(new Vector2(world.M41, world.M43), Vector2.UnitX, 0f, wood, rise, reach, earth));
            }

            for (int v = 0; v < planting.FineConifers.Length; v++)
                foreach (ModelInstance tree in planting.FineConifers[v])
                {
                    float radius = config.Trees.TrunkBaseRadius * ForestScatterRenderer.CONIFER_VARIANTS[v].Width * ScaleOf(tree.World);
                    Round(tree.World, radius * TREE_WOOD, radius * TREE_RISE, radius * TREE_REACH);
                }
            for (int v = 0; v < planting.FineBroadleaves.Length; v++)
                foreach (ModelInstance tree in planting.FineBroadleaves[v])
                {
                    float radius = ForestScatterRenderer.BroadleafFigures(config.Trees, ForestScatterRenderer.BROADLEAF_SHAPES[v]).TrunkRadius * ScaleOf(tree.World);
                    Round(tree.World, radius * TREE_WOOD, radius * TREE_RISE, radius * TREE_REACH);
                }
            for (int v = 0; v < planting.FineSnags.Length; v++)
                foreach (ModelInstance snag in planting.FineSnags[v])
                {
                    float radius = config.Snags.Radius * ForestScatterRenderer.SNAG_SHAPES[v].Y * ScaleOf(snag.World);
                    Round(snag.World, radius * TREE_WOOD, radius * TREE_RISE, radius * TREE_REACH);
                }
            for (int v = 0; v < planting.FineStumps.Length; v++)
                foreach (ModelInstance stump in planting.FineStumps[v])
                {
                    float radius = config.Stumps.Radius * ForestScatterRenderer.STUMP_SHAPES[v].X * ScaleOf(stump.World);
                    Round(stump.World, radius * TREE_WOOD, radius * TREE_RISE, radius * TREE_REACH);
                }
            for (int v = 0; v < planting.FineRocks.Length; v++)
            {
                Vector2 shape = ForestScatterRenderer.ROCK_SHAPES[v];
                foreach (ModelInstance rock in planting.FineRocks[v])
                {
                    float scale = ScaleOf(rock.World);
                    float radius = config.Rocks.Radius * shape.X * scale, height = config.Rocks.Height * shape.Y * scale;
                    Round(rock.World, radius * 0.6f, height * 0.2f, radius * 1.25f, earth: 0.35f);
                }
            }
            if (planting.Understorey != null)
            {
                //A young stem is a hand wide: its seat is a low heap, wider than it is
                for (int v = 0; v < planting.Understorey.Trees.Length; v++)
                    foreach (ModelInstance tree in planting.Understorey.Trees[v])
                        Round(tree.World, 0.14f * ScaleOf(tree.World), 0.11f, 0.75f);
                for (int v = 0; v < planting.Understorey.Bushes.Length; v++)
                    foreach (ModelInstance bush in planting.Understorey.Bushes[v])
                        Round(bush.World, 0.5f * ScaleOf(bush.World), 0.16f, 1.1f);
            }

            //A log is bent at its middle by up to a tenth of its length, several times its radius: a seat along each half
            for (int v = 0; v < planting.FineLogs.Length; v++)
            {
                Vector2 shape = ForestScatterRenderer.LOG_SHAPES[v];
                float length = config.Logs.Length * shape.X, radius = config.Logs.Radius * shape.Y;
                float bend = DeadwoodMesh.Bend(length, ForestScatterRenderer.LOG_SEEDS[v]);
                foreach (ModelInstance log in planting.FineLogs[v])
                {
                    if (log.World.M41 * log.World.M41 + log.World.M43 * log.World.M43 > REACH * REACH) continue;
                    float thick = radius * ScaleOf(log.World);
                    void Along(Vector3 a, Vector3 b, float wood)
                    {
                        a = Vector3.Transform(a, log.World);
                        b = Vector3.Transform(b, log.World);
                        //Only along what shows: it lies straight where the ground does not, and a seat round wood that is under it heaps litter
                        //against nothing
                        const int STEPS = 12;
                        int from = STEPS + 1, to = -1;
                        for (int i = 0; i <= STEPS; i++)
                        {
                            Vector3 p = Vector3.Lerp(a, b, i / (float)STEPS);
                            if (p.Y - drawn(p.X, p.Z) < wood * LOG_SHOWS) continue;
                            from = Math.Min(from, i);
                            to = i;
                        }
                        if (to <= from) return;
                        (a, b) = (Vector3.Lerp(a, b, from / (float)STEPS), Vector3.Lerp(a, b, to / (float)STEPS));
                        var axis = new Vector2(b.X - a.X, b.Z - a.Z);
                        float half = axis.Length() * 0.5f;
                        seats.Add(new Seat(new Vector2(a.X + b.X, a.Z + b.Z) * 0.5f, axis / (half * 2f), half, wood, thick * LOG_RISE, thick * LOG_REACH, 0f));
                    }
                    //The log's axis lies over its own floor (DeadwoodMesh.Spine), and its seat stops short of its ends by the seat's own round
                    //ones, or the litter rises to a point beyond the cut
                    var middle = new Vector3(0f, radius * 0.7f, bend);
                    Along(new Vector3(radius * LOG_WOOD - length * 0.5f, radius * 0.75f, 0f), middle, thick * LOG_WOOD);
                    Along(middle, new Vector3(length * 0.5f - radius * LOG_WOOD, radius * 0.45f, 0f), thick * LOG_WOOD * 0.8f);
                }
            }

            if (lamps != null)
                foreach (ForestLampLayout.Lamp lamp in lamps.Lamps)
                    Round(Matrix.CreateTranslation(lamp.Foot), ForestLampLayout.POLE_RADIUS, 0.22f, 1.3f, earth: 1f);
            return seats;
        }

        //A trunk's seat, in its radii: the wood it lies against (between the buttresses, RootFoot), how high and how far
        private const float TREE_WOOD = 1.4f, TREE_RISE = 0.34f, TREE_REACH = 3.2f;

        //And a log's: it is sunk, so what shows of it at the ground is nearly its whole width. It has a seat where its axis is no further
        //under the ground than this share of that width
        private const float LOG_WOOD = 0.85f, LOG_RISE = 0.6f, LOG_REACH = 2.2f, LOG_SHOWS = -0.4f;

        #endregion
    }
}
