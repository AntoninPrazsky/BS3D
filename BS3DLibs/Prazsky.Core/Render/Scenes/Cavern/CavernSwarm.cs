using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// One firefly of the cavern's celebration: from where it leaves, over a point it is drawn towards, to the glowworm it settles
    /// beside; the second it leaves, how long it climbs and then takes to go out; how wide it spirals, how many turns it makes
    /// (their sign is the way round) and from which; and its size against the others.
    /// </summary>
    internal readonly record struct CavernFirefly(Vector3 From, Vector3 Via, Vector3 To, float Start, float Flight, float Rest,
        float Swirl, float Turns, float Phase, float Size, float Hue);

    /// <summary>
    /// The swarm of the cavern's celebration (#1402): fireflies that burst from round the crystals and out of the cracks at the foot
    /// of the hall's wall, climb in spirals to the vault and go out among its glowworms. The cave's own points of light do not
    /// fly (<see cref="CavernChamber.Glowworms"/>); these do, and there are none but in a show. One static buffer: a firefly's whole
    /// flight is a function of the show's second (<see cref="At"/>, <c>Cavern.fx</c>'s <c>FlyAt</c>), so nothing is simulated,
    /// allocated or uploaded in a frame.
    /// <para>
    /// <b>The counts are the caps</b>: <see cref="FLIES"/> in an ordinary show and <see cref="GRAND_FLIES"/> in a finished
    /// chapter's, whose second wave stands behind the first in the buffer.
    /// </para>
    /// <para>
    /// <b>None is ever nearer the hall's axis than <see cref="KEEP_OFF"/> below <see cref="ABOVE_ARENA"/></b>, the beams' rule
    /// (<see cref="CavernBeams.KEEP_OFF"/>) with a lid: a lens that watches a win stands in that cylinder with the island, the gun
    /// and the cluster, so no firefly is ever between it and one of them and the swarm may be drawn with the hall, behind all
    /// three, which is what puts it in the lake's mirror. Over the arena, where the page looks up, they fly as they like.
    /// </para>
    /// </summary>
    internal static class CavernSwarm
    {
        /// <summary>The fireflies of an ordinary show, and of a finished chapter's.</summary>
        public const int FLIES = 2200, GRAND_FLIES = 3800;

        /// <summary>How near the hall's axis a firefly may pass, and the height over which it may pass anywhere: over the box the
        /// arena stands in.</summary>
        public const float KEEP_OFF = CavernBeams.KEEP_OFF, ABOVE_ARENA = 42f;

        //They fly in streams, each from one place towards one patch of glowworms and all turning the same way round: spread
        //evenly they were a mist of points and not a swarm. So many streams a crystal cluster, and so many cracks round the wall,
        //evenly, so there is a stream wherever the lens beside the gun happens to look (the beams leave some of the shore empty)
        private const int STREAMS_PER_CLUSTER = 3, CRACKS = 18;

        //How far from the stream's own way a firefly's may lie: where it leaves round a cluster (over the cluster's size) and along
        //a crack, at the point it is drawn towards, and at the vault
        private const float ROUND_CLUSTER = 7f, ALONG_CRACK = 5f, VIA_SPREAD = 7f, PATCH = 24f;

        //How far across the hall a stream reaches, how much higher its patch has to be than its foot, and how high a crack is over
        //the lake. Every other stream is first tried for a patch over the arena, out to this far from the axis: that is where the
        //page looks up, and left to themselves the streams climbed the wall beside them
        private const float REACH_SHORTEST = 14f, REACH_LONGEST = 95f, CLIMB = 22f;
        private const float OVERHEAD = 75f, OVERHEAD_REACH = 140f;
        private const int OVERHEAD_TRIES = 120;
        private const float CRACK_LOW = 2f, CRACK_HIGH = 13f, CRACK_HIGHEST = 34f;

        private const float SWIRL_NARROWEST = 2.2f, SWIRL_WIDEST = 8f, TURNS_FEWEST = 2.2f, TURNS_MOST = 4.6f;

        //How far a flight stands clear of rock and formations, over the stretch of the way that is in the open: it leaves from
        //among crystals and ends on the vault. A firefly that ran through a column would go out and come on again
        private const float CLEARANCE = 0.4f, OPEN_FROM = 0.12f, OPEN_TO = 0.9f;
        private const int STREAM_CHECKS = 10, CHECKS = 6, STREAM_TRIES = 160, CRACK_TRIES = 6, OWN_TRIES = 5, AXIS_CHECKS = 40;

        private sealed record Stream(Vector3 Foot, Vector3 Up, float Spread, Vector3 Via, List<Vector3> Patch, float Way);

        /// <summary>
        /// The flights of <paramref name="chamber"/>'s hall, an ordinary show's first (<see cref="OrdinaryCount"/>). Up to a few
        /// hundred milliseconds, so it is worked out off the frame.
        /// </summary>
        public static List<CavernFirefly> Release(CavernChamber chamber)
        {
            var rng = new Random(14021);
            List<Stream> streams = Streams(chamber, rng);
            var flies = new List<CavernFirefly>(GRAND_FLIES);
            if (streams.Count == 0) return flies;

            for (int k = 0; k < GRAND_FLIES; k++)
            {
                Stream stream = streams[k % streams.Count];
                for (int attempt = 0; attempt < OWN_TRIES; attempt++)
                {
                    CavernFirefly fly = One(rng, stream, k < FLIES ? 0f : CavernCelebration.WAVE_SECONDS);
                    if (!Clear(chamber, fly, CHECKS)) continue;
                    flies.Add(fly);
                    break;
                }
            }
            return flies;
        }

        /// <summary>How many of <paramref name="flies"/> an ordinary show has: the ones that leave with the first wave.</summary>
        public static int OrdinaryCount(List<CavernFirefly> flies)
        {
            int count = 0;
            while (count < flies.Count && flies[count].Start < CavernCelebration.WAVE_SECONDS) count++;
            return count;
        }

        /// <summary>
        /// Where <paramref name="fly"/> is <paramref name="t"/> seconds after it left: along a curve that climbs first and
        /// bends over to its place on the vault after, fast and then slower until it stands there, round that curve in a spiral
        /// that opens and closes again. <c>FlyAt</c> in <c>Cavern.fx</c>, term for term.
        /// </summary>
        public static Vector3 At(in CavernFirefly fly, float t)
        {
            float left = 1f - MathHelper.Clamp(t / fly.Flight, 0f, 1f);
            float way = 1f - left * left;
            Vector3 p = Vector3.Lerp(Vector3.Lerp(fly.From, fly.Via, way), Vector3.Lerp(fly.Via, fly.To, way), way);
            float turn = fly.Phase + 6.2831853f * fly.Turns * way;
            float swirl = fly.Swirl * 4f * way * (1f - way);
            return p + new Vector3(MathF.Cos(turn) * swirl, 0f, MathF.Sin(turn) * swirl);
        }

        /// <summary>Whether <paramref name="p"/> can never be between a lens that watches a win and the arena.</summary>
        internal static bool OutOfTheWay(Vector3 p) => p.Y >= ABOVE_ARENA || p.X * p.X + p.Z * p.Z >= KEEP_OFF * KEEP_OFF;

        private static List<Stream> Streams(CavernChamber chamber, Random rng)
        {
            var streams = new List<Stream>();
            foreach (CavernCluster cluster in chamber.Clusters)
                for (int i = 0; i < STREAMS_PER_CLUSTER; i++)
                    TryStream(chamber, rng, cluster.Base + cluster.Up * (2.5f * cluster.Size), cluster.Up, ROUND_CLUSTER * cluster.Size, streams);

            for (int k = 0; k < CRACKS; k++)
                for (int attempt = 0; attempt < CRACK_TRIES; attempt++)
                {
                    //Higher up the wall with each try: where a passage leads off there is no wall at the lake, only over its mouth
                    float highest = MathHelper.Lerp(CRACK_HIGH, CRACK_HIGHEST, attempt / (CRACK_TRIES - 1f));
                    float bearing = MathHelper.TwoPi * (k + (float)rng.NextDouble()) / CRACKS;
                    float y = chamber.WaterY + MathHelper.Lerp(CRACK_LOW, highest, (float)rng.NextDouble());
                    Vector3 outwards = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing));
                    float wall = chamber.FindWall(new Vector2(outwards.X, outwards.Z), y);
                    if (TryStream(chamber, rng, new Vector3(outwards.X * wall, y, outwards.Z * wall), -outwards, ALONG_CRACK, streams)) break;
                }
            return streams;
        }

        private static bool TryStream(CavernChamber chamber, Random rng, Vector3 foot, Vector3 up, float spread, List<Stream> streams)
        {
            float way = rng.NextDouble() < 0.5 ? -1f : 1f;
            for (int attempt = 0; attempt < STREAM_TRIES && chamber.Glowworms.Count > 0; attempt++)
            {
                Vector3 to = chamber.Glowworms[rng.Next(chamber.Glowworms.Count)].Position;
                bool overhead = streams.Count % 2 == 0 && attempt < OVERHEAD_TRIES;
                if (overhead && to.X * to.X + to.Z * to.Z > OVERHEAD * OVERHEAD) continue;
                float across = Vector2.Distance(new Vector2(foot.X, foot.Z), new Vector2(to.X, to.Z));
                if (across < REACH_SHORTEST || across > (overhead ? OVERHEAD_REACH : REACH_LONGEST) || to.Y < foot.Y + CLIMB) continue;

                //Up first, and over to the patch after: steeper for one over the arena, which it may only fly in over from above
                Vector3 via = Vector3.Lerp(foot, to, MathHelper.Lerp(overhead ? 0.05f : 0.15f, overhead ? 0.3f : 0.55f, (float)rng.NextDouble()));
                via.Y = MathHelper.Lerp(foot.Y, to.Y, MathHelper.Lerp(overhead ? 0.8f : 0.6f, overhead ? 1f : 0.95f, (float)rng.NextDouble()));
                if (!Clear(chamber, new CavernFirefly(foot, via, to, 0f, 1f, 1f, 0f, 0f, 0f, 1f, 0f), STREAM_CHECKS)) continue;

                var patch = new List<Vector3>();
                foreach (CavernGlowworm worm in chamber.Glowworms)
                    if (Vector3.DistanceSquared(worm.Position, to) < PATCH * PATCH) patch.Add(worm.Position);
                streams.Add(new Stream(foot, up, spread, via, patch, way));
                return true;
            }
            return false;
        }

        private static CavernFirefly One(Random rng, Stream stream, float wave)
        {
            //Round the foot, in the plane of the rock it stands on: a disc round a cluster, and for a crack the slit it runs along
            Vector3 aside = Ball(rng) * stream.Spread;
            aside -= stream.Up * Vector3.Dot(aside, stream.Up);
            Vector3 from = stream.Foot + aside + stream.Up * (1f + 1.5f * (float)rng.NextDouble());

            //Half of a wave in its first half second, and the last of it two seconds after: a burst, and what follows it
            float late = (float)rng.NextDouble();
            float start = wave + MathHelper.Lerp(CavernCelebration.SWARM_FROM, CavernCelebration.SWARM_LAST, late * late);

            return new CavernFirefly(from, stream.Via + Ball(rng) * VIA_SPREAD, stream.Patch[rng.Next(stream.Patch.Count)], start,
                MathHelper.Lerp(CavernCelebration.FLIGHT_SHORTEST, CavernCelebration.FLIGHT_LONGEST, (float)rng.NextDouble()),
                MathHelper.Lerp(CavernCelebration.REST_SHORTEST, CavernCelebration.REST_LONGEST, (float)rng.NextDouble()),
                MathHelper.Lerp(SWIRL_NARROWEST, SWIRL_WIDEST, (float)rng.NextDouble()),
                stream.Way * MathHelper.Lerp(TURNS_FEWEST, TURNS_MOST, (float)rng.NextDouble()),
                MathHelper.TwoPi * (float)rng.NextDouble(),
                MathHelper.Lerp(0.75f, 1.35f, (float)rng.NextDouble()), (float)rng.NextDouble());
        }

        //A point in the unit ball
        private static Vector3 Ball(Random rng)
        {
            while (true)
            {
                Vector3 p = new((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
                if (p.LengthSquared() <= 1f) return p;
            }
        }

        //The cheap question over the whole flight first: whether it keeps out of the arena's way
        private static bool Clear(CavernChamber chamber, in CavernFirefly fly, int checks)
        {
            if (fly.From.Y < chamber.WaterY + 0.5f) return false;
            for (int i = 0; i <= AXIS_CHECKS; i++)
                if (!OutOfTheWay(At(fly, fly.Flight * i / AXIS_CHECKS))) return false;
            for (int i = 0; i <= checks; i++)
                if (chamber.Clearance(At(fly, fly.Flight * MathHelper.Lerp(OPEN_FROM, OPEN_TO, i / (float)checks))) < CLEARANCE) return false;
            return true;
        }

        //The rows of a firefly's strip, down its trail: a cap ahead of the head, five rows the trail bends at, and a cap behind it
        private static readonly float[] ROWS = { -1f, 0f, 0.25f, 0.5f, 0.75f, 1f, 2f };

        /// <summary>The corners and the triangles of one firefly.</summary>
        internal static readonly int VERTICES_PER_FLY = 2 * ROWS.Length, TRIANGLES_PER_FLY = 2 * (ROWS.Length - 1);

        /// <summary>The fireflies as strips of quads, in the order they came.</summary>
        public static (CavernFlyVertex[] Vertices, int[] Indices) Build(IReadOnlyList<CavernFirefly> flies)
        {
            var vertices = new CavernFlyVertex[flies.Count * VERTICES_PER_FLY];
            var indices = new int[flies.Count * TRIANGLES_PER_FLY * 3];
            int v = 0, i = 0;
            foreach (CavernFirefly fly in flies)
                for (int corner = 0; corner < VERTICES_PER_FLY; corner++)
                {
                    bool left = (corner & 1) == 0;
                    if (left && corner + 2 < VERTICES_PER_FLY)
                    {
                        indices[i++] = v; indices[i++] = v + 1; indices[i++] = v + 2;
                        indices[i++] = v + 2; indices[i++] = v + 1; indices[i++] = v + 3;
                    }
                    vertices[v++] = new CavernFlyVertex
                    {
                        From = new Vector4(fly.From, fly.Start),
                        Via = new Vector4(fly.Via, fly.Flight),
                        To = new Vector4(fly.To, fly.Rest),
                        Swirl = new Vector4(fly.Swirl, fly.Turns, fly.Phase, fly.Size),
                        Corner = new Vector3(left ? -1f : 1f, ROWS[corner / 2], fly.Hue),
                    };
                }
            return (vertices, indices);
        }
    }

    /// <summary>A corner of a firefly's strip (<c>FlyInput</c> in <c>Cavern.fx</c>): the firefly's flight, and which corner this
    /// is, across its trail (-1, 1) and down it (0 to 1, -1 and 2 for the two caps), with its hue.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct CavernFlyVertex
    {
        public Vector4 From, Via, To, Swirl;
        public Vector3 Corner;

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
            new VertexElement(32, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
            new VertexElement(48, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 3),
            new VertexElement(64, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 4));
    }
}
