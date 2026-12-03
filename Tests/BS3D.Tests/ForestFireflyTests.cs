using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The forest's swarm of fireflies (#1284): many small lights, each on its own rhythm over the ground. What can be held
    /// without a frame is where they are, that they do not beat together, and that neither the steps they are drawn in nor the
    /// smallest size on the screen changes the light a glow was rolled. How large they look is the owner's eye.
    /// </summary>
    public class ForestFireflyTests
    {
        private static readonly ForestSceneConfig Config = new();

        [Fact]
        public void AFireflyNeverTouchesTheGround()
        {
            //The wander carries one a unit and a half sideways, over ground that rises: seen to fire with each hung off the ground at
            //its middle (0.12 over it)
            for (int seed = 0; seed < 5; seed++)
            {
                var swarm = new ForestFireflySwarm(Config, seed);
                for (float clock = 0f; clock < 60f; clock += 0.5f)
                    for (int i = 0; i < swarm.Count; i++)
                    {
                        if (!swarm.Glows(i, clock, out Vector3 at, out _)) continue;
                        float over = at.Y - TerrainMirror.Forest(at.X, at.Z, Config);
                        Assert.True(over > 2f * Config.Fireflies.BodyRadius, $"seed {seed}, firefly {i} at {clock:F1} s: {over:F2} over the ground");
                    }
            }
        }

        [Fact]
        public void TheSwarmGlowsAllTheTimeAndNeverTogether()
        {
            //A swarm that beat as one would go from every firefly to none. Seen to fire with one period and one phase for all
            var swarm = new ForestFireflySwarm(Config, 0);
            float expected = swarm.Count * Config.Fireflies.OnFraction;
            for (float clock = 0f; clock < 120f; clock += 0.25f)
            {
                int glowing = 0;
                for (int i = 0; i < swarm.Count; i++)
                    if (swarm.Glows(i, clock, out _, out _)) glowing++;
                Assert.InRange(glowing, expected * 0.6f, expected * 1.4f);
            }
        }

        [Fact]
        public void AStepOfBrightnessKeepsTheLightAGlowGives()
        {
            //Radiance times area: the step it is drawn at, and the sphere made smaller by what the step added
            int last = 0;
            for (float share = 1f; share > 0.01f; share *= 0.97f)
            {
                (int level, float size) = ForestFireflies.Level(share);
                Assert.True(level >= last, $"{share:F3} is drawn at level {level}, after {last}");
                Assert.InRange(size, 0.83f, 1f);
                Assert.Equal(share, ForestFireflies.Step(level) * size * size, 4);
                last = level;
            }

            Assert.Equal(-1, ForestFireflies.Level(0.001f).Level);
        }

        [Fact]
        public void AFarFireflyIsNeverSmallerThanTheScreenCanShow()
        {
            const float MIN_PIXELS = 3f;
            float radius = Config.Fireflies.BodyRadius;
            for (float pixelsPerUnit = 400f; pixelsPerUnit > 2f; pixelsPerUnit *= 0.9f)
            {
                (float drawn, float share) = ForestFireflySwarm.OnScreen(radius, pixelsPerUnit, MIN_PIXELS);
                Assert.True(drawn * pixelsPerUnit > MIN_PIXELS - 1e-3f, $"{drawn * pixelsPerUnit:F2} pixels at {pixelsPerUnit:F1} a unit");
                Assert.InRange(share, 0f, 1f);
                Assert.Equal(radius, drawn * share, 5);
            }
        }
    }
}
