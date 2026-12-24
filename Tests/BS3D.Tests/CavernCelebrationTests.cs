using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The cavern's celebration of a won level (#1402): its light at rest at both ends with no step between, and its beams
    /// and fireflies where they may be. The game rolls the hall at every launch, so both are asked of many halls.
    /// </summary>
    public class CavernCelebrationTests
    {
        private const float FRAME = 1f / 60f;

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheLightIsAtRestAtBothEndsAndNeverSteps(bool grand)
        {
            var show = new CavernCelebration(grand);
            foreach (float s in new[] { 0f, show.Length, show.Length + 1f })
            {
                Assert.Equal(0f, show.Flare(s));
                Assert.Equal(0f, show.Beams(s));
                Assert.Equal(1f, show.Worms(s));

                //Whole breaths, so a worm shines at the show's end as it would have without one
                Assert.Equal(1f, MathF.Cos(show.WormsTurn(s)), 5);
            }

            for (float s = 0f; s < show.Length; s += FRAME)
            {
                //The impulse, the fastest thing here: 1.5 / 21 of its range a frame
                Assert.InRange(MathF.Abs(show.Flare(s + FRAME) - show.Flare(s)), 0f, 0.075f);
                Assert.InRange(MathF.Abs(show.Worms(s + FRAME) - show.Worms(s)), 0f, 0.02f);

                //The breath quickens and never runs back, and at its quickest is under a turn a second
                Assert.InRange(show.WormsTurn(s + FRAME) - show.WormsTurn(s), 0f, MathHelper.TwoPi * FRAME);

                //The beams come in before any has left its crystal; from there on they only go down, slowly
                if (s < CavernCelebration.BEAMS_FROM) continue;
                Assert.InRange(show.Beams(s) - show.Beams(s + FRAME), 0f, 0.01f);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheCrystalsFlareAndHoldWhileTheBeamsStand(bool grand)
        {
            var show = new CavernCelebration(grand);
            Assert.InRange(show.Flare(CavernCelebration.IMPULSE_SECONDS), 0.99f, 1f);
            Assert.InRange(show.Flare(show.FadeFrom), CavernCelebration.FLARE_HELD - 0.01f, CavernCelebration.FLARE_HELD + 0.01f);

            //The last beam to leave is there and open before the way back
            float last = grand ? CavernCelebration.GRAND_BEAMS_LAST : CavernCelebration.BEAMS_LAST;
            Assert.True(last + CavernCelebration.BEAM_SHOOT_SECONDS + CavernCelebration.BEAM_SPLIT_SECONDS < show.FadeFrom);
            Assert.Equal(1f, show.Beams(CavernCelebration.BEAMS_FROM));

            //And everything the beams and the crystals do is over before the swarm's last light
            Assert.True(show.LightsEnd < show.Length);
        }

        /// <summary>A finished chapter's show is held longer, flares a second time, and has more beams and a second wave of the swarm.</summary>
        [Fact]
        public void AFinishedChapterTakesMoreOfIt()
        {
            CavernCelebration one = new(false), chapter = new(true);
            Assert.Equal(one.FadeFrom + CavernCelebration.WAVE_SECONDS, chapter.FadeFrom);
            Assert.Equal(one.Length + CavernCelebration.WAVE_SECONDS, chapter.Length, 3);

            float second = CavernCelebration.WAVE_SECONDS + CavernCelebration.IMPULSE_SECONDS;
            Assert.True(chapter.Flare(second) > chapter.Flare(CavernCelebration.WAVE_SECONDS) + 0.25f);
            for (float s = 0f; s < CavernCelebration.WAVE_SECONDS; s += FRAME) Assert.Equal(one.Flare(s), chapter.Flare(s));

            int beams = 0, further = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                List<CavernBeam> joined = CavernBeams.Join(new CavernChamber(new CavernSceneConfig(), seed));
                beams += CavernBeams.OrdinaryCount(joined);
                further += joined.Count - CavernBeams.OrdinaryCount(joined);
            }
            Assert.True(further > beams / 4, $"{further} further beams to {beams} in six halls");
        }

        /// <summary>
        /// The swarm (<see cref="CavernSwarm"/>) in every hall: no more than the caps and not much less, none of it ever between
        /// a lens that watches and the arena, out of the lake and to a glowworm of the vault, and none in the air when the show ends.
        /// </summary>
        [Fact]
        public void TheSwarmClimbsToTheGlowwormsAndKeepsOutOfTheArenasWay()
        {
            for (int seed = 0; seed < 8; seed++)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                var worms = new HashSet<Vector3>(chamber.Glowworms.Select(w => w.Position));
                List<CavernFirefly> flies = CavernSwarm.Release(chamber);
                int ordinary = CavernSwarm.OrdinaryCount(flies);
                Assert.InRange(ordinary, CavernSwarm.FLIES * 3 / 4, CavernSwarm.FLIES);
                Assert.InRange(flies.Count, CavernSwarm.GRAND_FLIES * 3 / 4, CavernSwarm.GRAND_FLIES);

                var bearings = new int[12];
                for (int k = 0; k < flies.Count; k++)
                {
                    CavernFirefly fly = flies[k];
                    string what = $"hall {seed}, firefly {k}";
                    Assert.True(fly.From.Y > chamber.WaterY, $"{what} leaves from under the lake");
                    Assert.Contains(fly.To, worms);
                    Assert.True(Vector3.Distance(CavernSwarm.At(fly, fly.Flight), fly.To) < 1e-2f, $"{what} does not settle where it goes");

                    float wave = k < ordinary ? 0f : CavernCelebration.WAVE_SECONDS;
                    Assert.InRange(fly.Start - wave, CavernCelebration.SWARM_FROM, CavernCelebration.SWARM_LAST);
                    Assert.True(fly.Start + fly.Flight + fly.Rest <= new CavernCelebration(k >= ordinary).Length + 1e-3f, $"{what} is still in the air when the show ends");
                    if (k < ordinary) bearings[(int)((MathF.Atan2(fly.From.Z, fly.From.X) / MathHelper.TwoPi + 1f) * bearings.Length) % bearings.Length]++;

                    //Fast and then slower, all the way
                    float climbed = 0f;
                    Vector3 before = fly.From;
                    for (int i = 0; i <= 60; i++)
                    {
                        Vector3 p = CavernSwarm.At(fly, fly.Flight * i / 60f);
                        Assert.True(p.Y > CavernSwarm.ABOVE_ARENA - 1f || new Vector2(p.X, p.Z).Length() > CavernChamber.ARENA_AIR_RADIUS + 2f, $"{what} comes between the lens and the arena at {p}");
                        Assert.True(p.Y > chamber.WaterY, $"{what} dives into the lake at {p}");
                        climbed += Vector3.Distance(p, before);
                        before = p;
                    }
                    Assert.True(Vector3.Distance(CavernSwarm.At(fly, fly.Flight * 0.9f), fly.To) < 0.04f * climbed, $"{what} does not slow down");
                }

                //Something of it on every side of the hall, passages included
                Assert.True(bearings.Count(b => b > 0) >= 10, $"hall {seed}: {string.Join(" ", bearings)}");
            }
        }

        [Fact]
        public void EveryCornerOfTheSwarmIsANumberAndTheBuffersHoldAllOfIt()
        {
            List<CavernFirefly> flies = CavernSwarm.Release(new CavernChamber(new CavernSceneConfig(), 0));
            (CavernFlyVertex[] vertices, int[] indices) = CavernSwarm.Build(flies);

            Assert.Equal(flies.Count * CavernSwarm.VERTICES_PER_FLY, vertices.Length);
            Assert.Equal(flies.Count * CavernSwarm.TRIANGLES_PER_FLY * 3, indices.Length);
            Assert.Equal(vertices.Length - 1, indices.Max());
            Assert.Equal(CavernFlyVertex.Declaration.VertexStride, System.Runtime.InteropServices.Marshal.SizeOf<CavernFlyVertex>());
            Assert.Equal(CavernBeamVertex.Declaration.VertexStride, System.Runtime.InteropServices.Marshal.SizeOf<CavernBeamVertex>());

            //No triangle joins two fireflies
            for (int i = 0; i < indices.Length; i += 3)
                Assert.Equal(indices[i] / CavernSwarm.VERTICES_PER_FLY, indices[i + 2] / CavernSwarm.VERTICES_PER_FLY);

            foreach (CavernFlyVertex v in vertices)
            {
                float all = v.From.LengthSquared() + v.Via.LengthSquared() + v.To.LengthSquared() + v.Swirl.LengthSquared() + v.Corner.LengthSquared();
                Assert.True(float.IsFinite(all));
                Assert.InRange(v.Via.W, CavernCelebration.FLIGHT_SHORTEST, CavernCelebration.FLIGHT_LONGEST);
                Assert.InRange(v.To.W, CavernCelebration.REST_SHORTEST, CavernCelebration.REST_LONGEST);
            }
        }

        /// <summary>
        /// No beam between a lens and the arena (<see cref="CavernBeams.KEEP_OFF"/>), none through rock, a formation or the
        /// lake, no more than the cap, and a show in every hall.
        /// </summary>
        [Fact]
        public void TheBeamsKeepToTheShoreOfEveryHall()
        {
            for (int seed = 0; seed < 12; seed++)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                List<CavernBeam> beams = CavernBeams.Join(chamber);
                Assert.InRange(CavernBeams.OrdinaryCount(beams), 6, CavernBeams.MAX_BEAMS);
                Assert.InRange(beams.Count, CavernBeams.OrdinaryCount(beams), CavernBeams.GRAND_MAX_BEAMS);
                Assert.Equal(beams.Count, beams.Select(b => (Math.Min(b.FromCluster, b.ToCluster), Math.Max(b.FromCluster, b.ToCluster))).Distinct().Count());

                foreach (CavernBeam beam in beams)
                {
                    string what = $"hall {seed}, beam {beam.FromCluster} to {beam.ToCluster}";
                    CavernCluster from = chamber.Clusters[beam.FromCluster], to = chamber.Clusters[beam.ToCluster];
                    Assert.InRange(beam.Start, CavernCelebration.BEAMS_FROM, CavernCelebration.GRAND_BEAMS_LAST);

                    //Out of the crystal and into the next: inside the prism at either end
                    foreach ((CavernCluster cluster, Vector3 end) in new[] { (from, beam.From), (to, beam.To) })
                    {
                        CavernPrism main = cluster.Prisms[0];
                        float along = Vector3.Dot(end - main.Base, main.Axis);
                        Assert.InRange(along, 0f, main.Length + 1e-3f);
                        Assert.True(Vector3.Distance(end, main.Base + main.Axis * along) < 0.01f, what);
                    }

                    for (int i = 0; i <= 200; i++)
                    {
                        Vector3 p = Vector3.Lerp(beam.From, beam.To, i / 200f);
                        Assert.True(new Vector2(p.X, p.Z).Length() > CavernChamber.ARENA_AIR_RADIUS + 3f, $"{what} comes in over the arena at {p}");
                        Assert.True(p.Y > chamber.WaterY, $"{what} runs under the lake at {p}");

                        //Past the crystals' own rock
                        if (Vector3.Distance(p, beam.From) < 10f * from.Size || Vector3.Distance(p, beam.To) < 10f * to.Size) continue;
                        Assert.True(chamber.Clearance(p) > 0f, $"{what} runs through the rock at {p}");
                    }
                }
            }
        }

        [Fact]
        public void EveryCornerOfTheStripsIsANumber()
        {
            List<CavernBeam> beams = CavernBeams.Join(new CavernChamber(new CavernSceneConfig(), 0));
            (CavernBeamVertex[] vertices, int[] indices) = CavernBeams.Build(beams);

            Assert.Equal(vertices.Length - 1, indices.Max());
            Assert.Equal(0, indices.Length % 6);
            foreach (CavernBeamVertex v in vertices)
            {
                Vector3 opens = new(v.Opens.X, v.Opens.Y, v.Opens.Z), way = new(v.To.X - v.From.X, v.To.Y - v.From.Y, v.To.Z - v.From.Z);
                Assert.InRange(opens.Length(), 0.999f, 1.001f);
                Assert.InRange(MathF.Abs(Vector3.Dot(opens, Vector3.Normalize(way))), 0f, 1e-3f);
                Assert.InRange(v.From.W, 0f, 1f);
                Assert.Equal(1f, MathF.Abs(v.To.W));
            }
        }
    }
}
