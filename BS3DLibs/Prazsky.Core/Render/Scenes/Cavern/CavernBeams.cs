using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Prazsky.Core.Render
{
    /// <summary>One beam of the cavern's celebration: from the crystal it leaves to the one it reaches, and the second of the
    /// show it leaves at.</summary>
    internal readonly record struct CavernBeam(int FromCluster, int ToCluster, Vector3 From, Vector3 To, float Start);

    /// <summary>
    /// The prismatic beams of the cavern's celebration (#1402): which crystals they join, and the static buffer they are drawn
    /// from. Each is a strip of quads round one line; <c>Cavern.fx</c> turns it to the lens and draws the light in it as seven
    /// colours leaving the crystal together, so a beam is white where it leaves and a spectrum where it arrives.
    /// <para>
    /// <b>No beam comes nearer the hall's axis than <see cref="KEEP_OFF"/></b>, over <see cref="CavernChamber.ARENA_AIR_RADIUS"/>.
    /// Every lens that watches a win (beside the gun, the result page's orbit) stands inside that radius with the arena, and what
    /// lies between two points of a cylinder lies in the cylinder: a beam outside it can never pass between the lens and the
    /// island, the gun or the cluster. That is why the beams may be drawn with the hall, behind all three, which is what puts
    /// them in the lake's mirror (<c>CavernBackdrop.DrawHall</c>). It also leaves the clusters on opposite shores unjoined.
    /// </para>
    /// </summary>
    internal static class CavernBeams
    {
        /// <summary>The most beams an ordinary show has, and the most a finished chapter's: with the strip each one is, the cap
        /// on what they overdraw.</summary>
        public const int MAX_BEAMS = 14, GRAND_MAX_BEAMS = 20;

        /// <summary>How near the hall's axis a beam may pass.</summary>
        public const float KEEP_OFF = CavernChamber.ARENA_AIR_RADIUS + 4f;

        //The longest reach, the most beams at one crystal (and in a finished chapter's show), and how far a beam's line stands clear of rock and formations: it opens
        //to a few units, and one that runs through a stalactite ends on it as a cut
        private const float REACH = 280f;
        private const int PER_CLUSTER = 3, GRAND_PER_CLUSTER = 5;
        private const float CLEARANCE = 0.6f;

        //How far up its main prism a beam may leave a cluster, as shares of the length to the shoulder, in the order they are
        //tried at either end: high, because the lens beside the gun sees over the island's rim, and at more than one height,
        //because the hall is hung full of stalactites and a line a few units lower often passes under a curtain of them.
        //Round a seat, this many sizes out, the line is the cluster's own
        private static readonly float[] SEATS = { 0.8f, 1f, 0.6f, 0.4f };
        private const float OWN_CRYSTAL = 9f;

        private const int CHECKS = 80;

        //Where a beam leaves a cluster, or reaches it: inside its main prism
        private static Vector3 SeatOf(CavernCluster cluster, float share)
        {
            CavernPrism main = cluster.Prisms[0];
            return main.Base + main.Axis * (main.Length * share);
        }

        /// <summary>
        /// The beams of <paramref name="chamber"/>'s hall, among the clusters that see each other along the shore: first the pair
        /// that fills the most of the shore still empty over the island's rim, because the gun walks all the way round and a
        /// win is watched from wherever it stands, and of equals the nearest. An ordinary show's come first
        /// (<see cref="OrdinaryCount"/>), a finished chapter's further ones after them. Up to a few hundred milliseconds, so it
        /// is worked out off the frame.
        /// </summary>
        public static List<CavernBeam> Join(CavernChamber chamber)
        {
            var pairs = new List<(float Length, int A, int B, Vector3 From, Vector3 To)>();
            for (int a = 0; a < chamber.Clusters.Count; a++)
                for (int b = a + 1; b < chamber.Clusters.Count; b++)
                    if (TryJoin(chamber, chamber.Clusters[a], chamber.Clusters[b], out Vector3 from, out Vector3 to))
                        pairs.Add((Vector3.Distance(from, to), a, b, from, to));
            pairs.Sort((p, q) => p.Length.CompareTo(q.Length));

            var rng = new Random(1402);
            var beams = new List<CavernBeam>();
            var joined = new int[chamber.Clusters.Count];
            var filled = new bool[BEARINGS];
            bool further = false;
            while (beams.Count < GRAND_MAX_BEAMS)
            {
                further |= beams.Count == MAX_BEAMS;
                int perCluster = further ? GRAND_PER_CLUSTER : PER_CLUSTER;
                int best = -1, most = -1;
                for (int i = 0; i < pairs.Count; i++)
                {
                    if (joined[pairs[i].A] >= perCluster || joined[pairs[i].B] >= perCluster) continue;
                    int fills = Fill(filled, pairs[i].From, pairs[i].To, mark: false);
                    if (fills > most) (best, most) = (i, fills);
                }
                if (best < 0)
                {
                    if (further) break;
                    further = true;
                    continue;
                }
                (float _, int a, int b, Vector3 pa, Vector3 pb) = pairs[best];
                pairs.RemoveAt(best);
                Fill(filled, pa, pb, mark: true);
                joined[a]++;
                joined[b]++;

                //All the same way round the lake
                bool onwards = pa.X * pb.Z - pa.Z * pb.X > 0f;
                float start = further
                    ? MathHelper.Lerp(CavernCelebration.GRAND_BEAMS_LAST, CavernCelebration.BEAMS_LAST, (float)rng.NextDouble())
                    : MathHelper.Lerp(CavernCelebration.BEAMS_FROM, CavernCelebration.BEAMS_LAST, (float)rng.NextDouble());
                beams.Add(onwards ? new CavernBeam(a, b, pa, pb, start) : new CavernBeam(b, a, pb, pa, start));
            }
            return beams;
        }

        /// <summary>How many of <paramref name="beams"/> an ordinary show has: the ones that leave by <see cref="CavernCelebration.BEAMS_LAST"/>.</summary>
        public static int OrdinaryCount(List<CavernBeam> beams)
        {
            int count = 0;
            while (count < beams.Count && beams[count].Start <= CavernCelebration.BEAMS_LAST) count++;
            return count;
        }

        /// <summary>How near the hall's axis the line from <paramref name="a"/> to <paramref name="b"/> passes.</summary>
        internal static float AxisDistance(Vector3 a, Vector3 b)
        {
            Vector2 p = new(a.X, a.Z), d = new(b.X - a.X, b.Z - a.Z);
            float t = Math.Clamp(-Vector2.Dot(p, d) / MathF.Max(d.LengthSquared(), 1e-6f), 0f, 1f);
            return (p + d * t).Length();
        }

        //The shore in tens of degrees round the hall, and the line of sight over the island's far rim from beside the gun: a
        //beam below it is in the frame of nobody who has just won
        private const int BEARINGS = 36;
        private const float RIM_FROM_Y = -5.5f, RIM_SLOPE = -0.055f, RIM_LENS = 28f;

        //How many of the bearings still empty the line from a to b would fill, seen over the rim; and fills them
        private static int Fill(bool[] filled, Vector3 a, Vector3 b, bool mark)
        {
            int fills = 0, last = -1;
            for (int i = 0; i <= CHECKS; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)CHECKS);
                float radius = MathF.Sqrt(p.X * p.X + p.Z * p.Z);
                if (p.Y < RIM_FROM_Y + RIM_SLOPE * (radius + RIM_LENS)) continue;
                int bearing = (int)((MathF.Atan2(p.Z, p.X) / MathHelper.TwoPi + 1f) * BEARINGS) % BEARINGS;
                if (bearing == last || filled[bearing]) continue;
                last = bearing;
                fills++;
                if (mark) filled[bearing] = true;
            }
            return fills;
        }

        //The first pair of seats with nothing between them
        private static bool TryJoin(CavernChamber chamber, CavernCluster a, CavernCluster b, out Vector3 from, out Vector3 to)
        {
            foreach (float up in SEATS)
                foreach (float upThere in SEATS)
                {
                    from = SeatOf(a, up);
                    to = SeatOf(b, upThere);
                    if (Vector3.Distance(from, to) <= REACH && AxisDistance(from, to) >= KEEP_OFF
                        && Clear(chamber, from, OWN_CRYSTAL * a.Size, to, OWN_CRYSTAL * b.Size)) return true;
                }

            from = to = default;
            return false;
        }

        private static bool Clear(CavernChamber chamber, Vector3 from, float ownFrom, Vector3 to, float ownTo)
        {
            for (int i = 0; i <= CHECKS; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)CHECKS);
                if (Vector3.Distance(p, from) < ownFrom || Vector3.Distance(p, to) < ownTo) continue;
                if (chamber.Clearance(p) < CLEARANCE) return false;
            }
            return true;
        }

        //Quads along a beam: the strip is turned to the lens at each row, and a long beam passes the lens at a changing angle
        private const int ROWS = 16;

        /// <summary>The triangles of one beam.</summary>
        internal const int TRIANGLES_PER_BEAM = 2 * ROWS;

        /// <summary>The beams' strips, <see cref="ROWS"/> quads each.</summary>
        public static (CavernBeamVertex[] Vertices, int[] Indices) Build(IReadOnlyList<CavernBeam> beams)
        {
            var vertices = new CavernBeamVertex[beams.Count * (ROWS + 1) * 2];
            var indices = new int[beams.Count * ROWS * 6];
            var rng = new Random(14020);
            int v = 0, i = 0;
            foreach (CavernBeam beam in beams)
            {
                //Which way the spectrum opens: red upwards, leaning to one side or the other, so no two open alike
                Vector3 axis = Vector3.Normalize(beam.To - beam.From);
                Vector3 up = Vector3.Normalize(Vector3.Up - axis * axis.Y);
                float lean = MathHelper.Lerp(-0.6f, 0.6f, (float)rng.NextDouble());
                Vector3 opens = up * MathF.Cos(lean) + Vector3.Cross(axis, up) * MathF.Sin(lean);

                for (int row = 0; row <= ROWS; row++)
                    for (int side = 0; side < 2; side++)
                    {
                        if (row < ROWS && side == 0)
                        {
                            indices[i++] = v; indices[i++] = v + 1; indices[i++] = v + 2;
                            indices[i++] = v + 2; indices[i++] = v + 1; indices[i++] = v + 3;
                        }
                        vertices[v++] = new CavernBeamVertex
                        {
                            From = new Vector4(beam.From, row / (float)ROWS),
                            To = new Vector4(beam.To, side == 0 ? -1f : 1f),
                            Opens = new Vector4(opens, beam.Start),
                        };
                    }
            }
            return (vertices, indices);
        }
    }

    /// <summary>A corner of a beam's strip (<c>BeamInput</c> in <c>Cavern.fx</c>): the beam's two ends with the corner's place
    /// along and across it, and the way its spectrum opens with the second it leaves.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct CavernBeamVertex
    {
        public Vector4 From, To, Opens;

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
            new VertexElement(32, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));
    }
}
