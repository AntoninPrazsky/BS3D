using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// What covers a campfire of the savanna's, and what it covers (#1266). A flame writes no depth, so that is decided by when
    /// it is drawn: with the setting, under the gun and the cluster, or after them, over both. The owner saw the gun painted
    /// over flames that stood in front of it.
    /// </summary>
    public class CampfireOrderTests
    {
        private static readonly SavannaSceneConfig Config = new();

        private static Vector3 Foot(int fire) => SavannaBackdrop.CampfireRingPoint(Config, fire, Config.Campfire.HeightAboveTerrain);

        /// <summary>The plane the split is made by parts the two only while no flame leans over the island's edge.</summary>
        [Fact]
        public void Every_flame_stands_whole_outside_the_island()
        {
            float reach = SavannaBackdrop.FLAME_VOLUME_RADIUS * Config.Campfire.FlameSize;
            for (int fire = 0; fire < SavannaBackdrop.CampfireRingCount(Config); fire++)
            {
                Vector3 foot = Foot(fire);
                float nearest = new Vector2(foot.X, foot.Z).Length() - reach;
                Assert.True(nearest > ArenaIsland.RADIUS, $"fire {fire} reaches in to {nearest:F1}, the island's edge is at {ArenaIsland.RADIUS}");
            }
        }

        /// <summary>
        /// Lenses on the line through a point of the arena and a point of a flame, on either side of the two: where the flame
        /// is the nearer of them, the fire is drawn after the arena, and where the arena is, before it.
        /// </summary>
        [Fact]
        public void A_fire_in_front_of_the_arena_is_drawn_after_it_and_one_behind_before_it()
        {
            Random random = new(1266);
            int[] order = new int[SceneLights.MaxLights];
            float reach = SavannaBackdrop.FLAME_VOLUME_RADIUS * Config.Campfire.FlameSize;
            float height = Config.Campfire.FlameSize * Config.Campfire.FlameHeightScale;

            Vector3 InCylinder(Vector3 foot, float radius, float tall)
            {
                float bearing = random.NextSingle() * MathHelper.TwoPi, out_ = MathF.Sqrt(random.NextSingle()) * radius;
                return foot + new Vector3(MathF.Cos(bearing) * out_, random.NextSingle() * tall, MathF.Sin(bearing) * out_);
            }

            bool In(GroundedPart part, int fire, Vector3 lens) =>
                order.Take(SavannaBackdrop.OrderFires(Config, lens, part, order)).Contains(fire);

            for (int i = 0; i < 20_000; i++)
            {
                int fire = random.Next(SavannaBackdrop.CampfireRingCount(Config));
                Vector3 flame = InCylinder(Foot(fire), reach, height);
                Vector3 arena = InCylinder(new Vector3(0f, ArenaIsland.TOP_Y, 0f), ArenaIsland.RADIUS, 60f);
                float beyond = 0.02f + random.NextSingle() * 4f;

                Vector3 outside = flame + (flame - arena) * beyond, across = arena + (arena - flame) * beyond;
                Assert.True(In(GroundedPart.BeforeArena, fire, outside), $"lens {outside}: fire {fire} covers {arena} and is drawn under it");
                Assert.True(In(GroundedPart.BehindArena, fire, across), $"lens {across}: {arena} covers fire {fire}, which is drawn over it");
            }
        }

        [Fact]
        public void Every_fire_is_drawn_once_and_a_nearer_one_over_a_farther()
        {
            Random random = new(6621);
            int fires = SavannaBackdrop.CampfireRingCount(Config);
            int[] order = new int[SceneLights.MaxLights];

            for (int i = 0; i < 2_000; i++)
            {
                Vector3 lens = new(random.NextSingle() * 160f - 80f, random.NextSingle() * 60f - 10f, random.NextSingle() * 160f - 80f);
                int[] Drawn(GroundedPart part) => order.Take(SavannaBackdrop.OrderFires(Config, lens, part, order)).ToArray();

                int[] behind = Drawn(GroundedPart.BehindArena), before = Drawn(GroundedPart.BeforeArena), all = Drawn(GroundedPart.All);
                Assert.Equal(Enumerable.Range(0, fires), behind.Concat(before).Order());
                Assert.Equal(Enumerable.Range(0, fires), all.Order());

                foreach (int[] drawn in new[] { behind, before, all })
                    for (int k = 1; k < drawn.Length; k++)
                        Assert.True(Vector3.Distance(Foot(drawn[k - 1]), lens) >= Vector3.Distance(Foot(drawn[k]), lens), $"lens {lens}: fire {drawn[k]} is drawn too late");
            }
        }
    }
}
