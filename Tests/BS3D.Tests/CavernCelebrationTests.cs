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
    /// where they may be. The game rolls the hall at every launch, so the beams are asked of many halls.
    /// </summary>
    public class CavernCelebrationTests
    {
        private const float FRAME = 1f / 60f;

        [Fact]
        public void TheLightIsAtRestAtBothEndsAndNeverSteps()
        {
            foreach (float s in new[] { 0f, CavernCelebration.Length, CavernCelebration.Length + 1f })
            {
                Assert.Equal(0f, CavernCelebration.Flare(s));
                Assert.Equal(0f, CavernCelebration.Beams(s));
            }

            for (float s = 0f; s < CavernCelebration.Length; s += FRAME)
            {
                //The impulse, the fastest thing here: 1.5 / 21 of its range a frame
                Assert.InRange(MathF.Abs(CavernCelebration.Flare(s + FRAME) - CavernCelebration.Flare(s)), 0f, 0.075f);

                //The beams come in before any has left its crystal; from there on they only go down, slowly
                if (s < CavernCelebration.BEAMS_FROM) continue;
                Assert.InRange(CavernCelebration.Beams(s) - CavernCelebration.Beams(s + FRAME), 0f, 0.01f);
            }
        }

        [Fact]
        public void TheCrystalsFlareAndHoldWhileTheBeamsStand()
        {
            Assert.InRange(CavernCelebration.Flare(CavernCelebration.IMPULSE_SECONDS), 0.99f, 1f);
            Assert.InRange(CavernCelebration.Flare(CavernCelebration.FADE_FROM), CavernCelebration.FLARE_HELD - 0.01f, CavernCelebration.FLARE_HELD + 0.01f);

            //The last beam to leave is there and open before the way back
            Assert.True(CavernCelebration.BEAMS_LAST + CavernCelebration.BEAM_SHOOT_SECONDS + CavernCelebration.BEAM_SPLIT_SECONDS < CavernCelebration.FADE_FROM);
            Assert.Equal(1f, CavernCelebration.Beams(CavernCelebration.BEAMS_FROM));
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
                Assert.InRange(beams.Count, 6, CavernBeams.MAX_BEAMS);
                Assert.Equal(beams.Count, beams.Select(b => (Math.Min(b.FromCluster, b.ToCluster), Math.Max(b.FromCluster, b.ToCluster))).Distinct().Count());

                foreach (CavernBeam beam in beams)
                {
                    string what = $"hall {seed}, beam {beam.FromCluster} to {beam.ToCluster}";
                    CavernCluster from = chamber.Clusters[beam.FromCluster], to = chamber.Clusters[beam.ToCluster];
                    Assert.InRange(beam.Start, CavernCelebration.BEAMS_FROM, CavernCelebration.BEAMS_LAST);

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
