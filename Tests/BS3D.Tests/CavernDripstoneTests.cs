using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The formations High and Ultra draw (#1460, <see cref="CavernDripstone"/>) are another mesh over the same bodies, so what
    /// was settled for the plain lathes has to hold of them: each ends on the ring <see cref="CavernFormationSeatTests"/> asks
    /// about, each is shut and faces outward, and none stands off the body the physics has for it.
    /// </summary>
    public class CavernDripstoneTests
    {
        private static readonly CavernGeometry.Detail Fine = CavernGeometry.Detail.Fine;
        private static readonly int[] Seeds = { 0, 7, 16, 33 };

        private sealed record Body(string Name, CavernDripstone.Part Sculpted, List<VertexPositionNormalTexture> Plain, int Around);

        private static IEnumerable<Body> Bodies(int seed)
        {
            var chamber = new CavernChamber(new CavernSceneConfig(), seed);
            var rock = new CavernDrawnRock(chamber, Fine);
            foreach ((CavernHanging s, bool standing) in chamber.Stalactites.Select(s => (s, false)).Concat(chamber.Stalagmites.Select(s => (s, true))))
            {
                var part = new CavernDripstone.Part();
                CavernDripstone.AddCone(s, standing, Fine.Around, rock, part);
                var plain = new List<VertexPositionNormalTexture>();
                CavernGeometry.AddCone(s, Fine.Around, standing, Fine.ColumnRings, plain, new List<int>());
                yield return new Body($"sceneseed {seed}, the {(standing ? "stalagmite" : "stalactite")} at {s.Root}", part, plain, Fine.Around);
            }
            foreach (CavernColumn c in chamber.Columns)
            {
                var part = new CavernDripstone.Part();
                CavernDripstone.AddColumn(c, CavernGeometry.ColumnAround(Fine), rock, part);
                var plain = new List<VertexPositionNormalTexture>();
                CavernGeometry.AddColumn(c, CavernGeometry.ColumnAround(Fine), Fine.ColumnRings, plain, new List<int>());
                yield return new Body($"sceneseed {seed}, the column at {c.Axis}", part, plain, CavernGeometry.ColumnAround(Fine));
            }
        }

        [Fact]
        public void Every_end_lies_on_the_ring_it_was_seated_by()
        {
            foreach (int seed in Seeds)
                foreach (Body body in Bodies(seed))
                {
                    //The plain mesh's last cap is the end in the rock, its middle the last vertex
                    Vector3[] seat = body.Plain.Skip(body.Plain.Count - body.Around - 1).Take(body.Around).Select(v => v.Position).ToArray();
                    float[] off = body.Sculpted.Vertices.Select(v => FromPolygon(seat, v.Position)).ToArray();

                    //Every corner of the seat is a vertex, and a whole ring of vertices is on the polygon
                    foreach (Vector3 corner in seat)
                        Assert.True(body.Sculpted.Vertices.Any(v => Vector3.Distance(v.Position, corner) < 1e-3f), $"{body.Name}: no vertex on the seat's corner {corner}");
                    Assert.True(off.Count(d => d < 1e-3f) >= 2 * body.Around, $"{body.Name}: its end is off the seat's ring");

                    //And nothing of it goes on past that end, where the rock was never asked
                    Vector3 end = seat.Aggregate(Vector3.Zero, (sum, p) => sum + p) / seat.Length;
                    Vector3 outward = Vector3.Normalize(body.Plain[^2].Normal);
                    float past = body.Sculpted.Vertices.Where(v => Vector3.Distance(v.Position, end) < 12f).Max(v => Vector3.Dot(v.Position - end, outward));
                    float seatPast = seat.Max(p => Vector3.Dot(p - end, outward));
                    Assert.True(past <= seatPast + 0.25f, $"{body.Name}: {past - seatPast:0.00} of it goes past its end");
                }
        }

        [Fact]
        public void Every_formation_is_shut_and_faces_outward()
        {
            foreach (Body body in Bodies(0))
            {
                List<CavernDripstoneVertex> vertices = body.Sculpted.Vertices;
                List<int> indices = body.Sculpted.Indices;
                var ids = new Dictionary<Vector3, int>();
                int Id(int vertex)
                {
                    Vector3 p = vertices[vertex].Position;
                    if (!ids.TryGetValue(p, out int id)) ids[p] = id = ids.Count;
                    return id;
                }

                var open = new Dictionary<(int, int), int>();
                double volume = 0;
                Vector3 origin = vertices[0].Position;
                for (int t = 0; t < indices.Count; t += 3)
                {
                    int a = Id(indices[t]), b = Id(indices[t + 1]), c = Id(indices[t + 2]);
                    foreach ((int from, int to) in new[] { (a, b), (b, c), (c, a) })
                    {
                        if (from == to) continue;
                        open[(from, to)] = open.GetValueOrDefault((from, to)) + 1;
                    }
                    Vector3 pa = vertices[indices[t]].Position - origin, pb = vertices[indices[t + 1]].Position - origin, pc = vertices[indices[t + 2]].Position - origin;
                    volume += Vector3.Dot(pa, Vector3.Cross(pb, pc));
                }
                int unmatched = open.Count(e => open.GetValueOrDefault((e.Key.Item2, e.Key.Item1)) != e.Value);
                Assert.True(unmatched == 0, $"{body.Name}: {unmatched} edges are not shared by two triangles wound the same way");
                //Clockwise seen from outside (CLAUDE.md): the volume the other winding would make positive is negative
                Assert.True(volume < 0, $"{body.Name}: wound inside out");

                foreach (CavernDripstoneVertex v in vertices)
                    Assert.True(MathF.Abs(v.Normal.Length() - 1f) < 1e-3f, $"{body.Name}: a normal of length {v.Normal.Length()}");
            }
        }

        [Fact]
        public void The_relief_stays_on_the_body_the_physics_has()
        {
            //How far the sculpted outline's mean is from the plain one's, over the plain radius: 1.5 % at the most in these halls
            const float WIDEST_MEAN = 0.05f;
            foreach (int seed in Seeds)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                var rock = new CavernDrawnRock(chamber, Fine);
                Vector3[] ring = new Vector3[CavernGeometry.ColumnAround(Fine)];
                foreach (CavernColumn c in chamber.Columns)
                {
                    var part = new CavernDripstone.Part();
                    CavernDripstone.AddColumn(c, ring.Length, rock, part);
                    double off = 0;
                    int count = 0;
                    foreach (CavernDripstoneVertex v in part.Vertices)
                    {
                        float t = (v.Position.Y - c.Bottom) / (c.Top - c.Bottom);
                        //Between the skirts, where the body is the column's own
                        if (t < 0.25f || t > 0.75f) continue;
                        CavernGeometry.ColumnRing(c, t, 0f, ring);
                        Vector3 centre = ring.Aggregate(Vector3.Zero, (sum, p) => sum + p) / ring.Length;
                        float plain = ring.Average(p => Flat(p - centre));
                        off += (Flat(v.Position - centre) - plain) / plain;
                        count++;
                    }
                    Assert.True(count > 1000, $"sceneseed {seed}: the column at {c.Axis} was hardly asked");
                    Assert.True(Math.Abs(off / count) < WIDEST_MEAN, $"sceneseed {seed}: the column at {c.Axis} stands {off / count:P0} off its body");
                }
            }

            static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();
        }

        [Fact]
        public void Only_the_fine_mesh_is_sculpted()
        {
            Assert.True(CavernGeometry.Detail.Fine.Dripstone);
            Assert.False(CavernGeometry.Detail.Coarse.Dripstone);
            Assert.False(CavernGeometry.Detail.Potato.Dripstone);
        }

        private static float FromPolygon(Vector3[] polygon, Vector3 p)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector3 a = polygon[i], ab = polygon[(i + 1) % polygon.Length] - a;
                float along = Math.Clamp(Vector3.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-12f), 0f, 1f);
                best = MathF.Min(best, Vector3.Distance(p, a + ab * along));
            }
            return best;
        }
    }
}
