using BS3D.Effects;
using Microsoft.Xna.Framework;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The net's other colours (#1355), without a frame: a dark net burns blue, the whole of it, for a released ball falling
    /// through it, coming up as the ball nears and going as it falls away; a net the red lights takes the blue only round
    /// the ball; the cluster's cut is spotted hot, spread over a wide sheet; and the spots never pass the shader's array.
    /// </summary>
    public class LaserNetSpotsTests
    {
        private const float NET_Y = -8f;
        private const float CORNER = 6f;

        private static LaserNetSpots Spots(float redLight, Vector3[] falling, Vector3[] cuts = null)
        {
            LaserNetSpots spots = new();
            spots.Begin(NET_Y, CORNER, CORNER);
            foreach (Vector3 ball in falling) spots.AddFalling(ball);
            spots.End(cuts ?? Array.Empty<Vector3>(), redLight);
            return spots;
        }

        [Fact]
        public void A_dark_net_burns_blue_for_a_ball_falling_through_it_and_comes_up_and_goes_down_with_it()
        {
            //A ball falling from four units over the net to four under it, a step at a time
            float last = -1f;
            float peak = 0f;
            bool rising = true;
            for (float y = NET_Y + 4f; y >= NET_Y - 4f; y -= 0.25f)
            {
                float cool = Spots(0f, new[] { new Vector3(1f, y, -2f) }).Cool;
                if (rising && cool < last) rising = false;
                Assert.True(rising || cool <= last + 1e-5f, $"the blue rose again at y {y:F2} on the way down");
                peak = MathF.Max(peak, cool);
                last = cool;
            }

            Assert.Equal(1f, peak, 3);
            Assert.Equal(0f, Spots(0f, new[] { new Vector3(1f, NET_Y + 4f, -2f) }).Cool, 3);
            Assert.Equal(0f, Spots(0f, new[] { new Vector3(1f, NET_Y - 4f, -2f) }).Cool, 3);
        }

        [Fact]
        public void A_net_the_red_lights_takes_the_blue_only_round_the_ball()
        {
            Vector3 ball = new(1f, NET_Y, -2f);
            LaserNetSpots lit = Spots(LaserNetSpots.RED_LIT, new[] { ball });

            Assert.Equal(0f, lit.Cool);
            Assert.Equal(new Vector4(ball, -1f), lit.Spots[0]);

            //And a net half lit takes half the whole blue
            Assert.Equal(0.5f, Spots(LaserNetSpots.RED_LIT * 0.5f, new[] { ball }).Cool, 3);
        }

        [Fact]
        public void A_ball_off_the_nets_rectangle_lights_nothing()
        {
            LaserNetSpots spots = Spots(0f, new[] { new Vector3(CORNER + 1f, NET_Y, 0f), new Vector3(0f, NET_Y, -CORNER - 1f) });

            Assert.Equal(0f, spots.Cool);
            foreach (Vector4 spot in spots.Spots) Assert.Equal(0f, spot.W);
        }

        [Fact]
        public void The_cut_is_spotted_hot_and_spread_over_a_wide_sheet()
        {
            //A sheet of 7 x 7 balls in the net: more than the cut's spots
            Vector3[] sheet = new Vector3[49];
            for (int i = 0; i < sheet.Length; i++) sheet[i] = new Vector3(i % 7 - 3f, NET_Y + 0.1f, i / 7 - 3f);

            LaserNetSpots spots = Spots(1f, Array.Empty<Vector3>(), sheet);

            int hot = 0;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (Vector4 spot in spots.Spots)
            {
                if (spot.W <= 0f) continue;
                hot++;
                minX = MathF.Min(minX, spot.X); maxX = MathF.Max(maxX, spot.X);
                minZ = MathF.Min(minZ, spot.Z); maxZ = MathF.Max(maxZ, spot.Z);
            }

            Assert.Equal(LaserNetSpots.MAX_CUT_SPOTS, hot);

            //Across the whole sheet, both ways, and not along one row of the walk
            Assert.True(maxX - minX >= 5f && maxZ - minZ >= 5f, $"the hot spots span {maxX - minX} by {maxZ - minZ}");
        }

        [Fact]
        public void A_ball_entering_the_net_brings_its_hot_spot_up_without_a_step()
        {
            float Weight(float y) => Spots(1f, Array.Empty<Vector3>(), new[] { new Vector3(0f, y, 0f) }).Spots[0].W;

            Assert.Equal(0f, Weight(NET_Y + 0.5f), 3);
            Assert.InRange(Weight(NET_Y + 0.45f), 0.1f, 0.3f);
            Assert.Equal(1f, Weight(NET_Y), 3);
        }

        [Fact]
        public void A_block_falling_through_is_spotted_blue_across_its_whole_width()
        {
            //A 5 x 5 block of four layers falling through the net, its lowest layer at the net
            Vector3[] block = new Vector3[100];
            for (int i = 0; i < block.Length; i++) block[i] = new Vector3(i % 5 - 2f, NET_Y + (i / 25) * 0.7f, (i / 5) % 5 - 2f);

            LaserNetSpots spots = Spots(1f, block);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            int cool = 0;
            foreach (Vector4 spot in spots.Spots)
            {
                if (spot.W >= 0f) continue;
                cool++;
                minX = MathF.Min(minX, spot.X); maxX = MathF.Max(maxX, spot.X);
                minZ = MathF.Min(minZ, spot.Z); maxZ = MathF.Max(maxZ, spot.Z);
            }

            Assert.Equal(LaserNetSpots.MAX_SPOTS, cool);
            Assert.True(maxX - minX >= 3.9f && maxZ - minZ >= 3.9f, $"the blue spots span {maxX - minX} by {maxZ - minZ}");
        }

        [Fact]
        public void A_layer_wider_than_the_kept_falling_through_the_band_is_spotted_across_its_whole_width()
        {
            //A 9 x 9 layer (81 balls, more than MAX_FALLING_KEPT) in the net's own band, every ball as near as can be, met row by
            //row: kept as the first 48 it met, the blue spots stood over its first five rows alone (review pass 25, #400)
            Vector3[] layer = new Vector3[81];
            for (int i = 0; i < layer.Length; i++) layer[i] = new Vector3(i / 9 - 4f, NET_Y + 0.1f, i % 9 - 4f);
            Assert.True(layer.Length > LaserNetSpots.MAX_FALLING_KEPT);

            LaserNetSpots spots = Spots(1f, layer);
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (Vector4 spot in spots.Spots)
            {
                if (spot.W >= 0f) continue;
                minX = MathF.Min(minX, spot.X);
                maxX = MathF.Max(maxX, spot.X);
            }

            Assert.True(maxX - minX >= 7f, $"the blue spots span {maxX - minX} of the layer's 8 across its rows");
        }

        [Fact]
        public void The_cut_and_the_falling_balls_share_the_array_and_the_nearest_falling_balls_are_kept()
        {
            Vector3[] cuts = new Vector3[20];
            for (int i = 0; i < cuts.Length; i++) cuts[i] = new Vector3(i * 0.3f - 3f, NET_Y, 0f);

            //Thirty falling balls at every height through the band; the nearest the net must be among those kept
            Vector3[] falling = new Vector3[30];
            for (int i = 0; i < falling.Length; i++) falling[i] = new Vector3(2f, NET_Y + 3.4f - i * 0.23f, 2f);

            LaserNetSpots spots = Spots(1f, falling, cuts);

            int hot = 0, cool = 0;
            float nearestKept = 0f;
            foreach (Vector4 spot in spots.Spots)
            {
                if (spot.W > 0f) hot++;
                if (spot.W < 0f) { cool++; nearestKept = MathF.Max(nearestKept, -spot.W); }
            }

            Assert.Equal(LaserNetSpots.MAX_CUT_SPOTS, hot);
            Assert.Equal(LaserNetSpots.MAX_SPOTS - LaserNetSpots.MAX_CUT_SPOTS, cool);
            Assert.Equal(1f, nearestKept, 3);
            Assert.Equal(LaserNetSpots.MAX_SPOTS, spots.Spots.Length);
        }
    }
}
