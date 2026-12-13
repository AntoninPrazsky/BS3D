using BS3D.Effects;
using Microsoft.Xna.Framework;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The line loss's slowed beat (#1330): the world eases from real time down to <see cref="LineLossCinematic.SLOW_PACE"/>,
    /// holds and eases back as the page goes up, and the session feeds the world <see cref="LineLossCinematic.Slowed"/>
    /// seconds. What is held: the world lives the same seconds whatever the frame rate (the hardware universality rule), the
    /// pace has no corner a frame could catch, the beat is real time on both ends, and a press skips it only after its
    /// first second.
    /// </summary>
    public class LineLossBeatTests
    {
        private static LineLossCinematic Begun()
        {
            LineLossCinematic beat = new();
            beat.Begin(new Vector3(3f, 0.3f, -2f), new Vector3(3f, 0.3f, -2f), new Vector3(0f, 6f, 30f), Vector3.Zero, MathHelper.ToRadians(50f),
                float.PositiveInfinity);
            return beat;
        }

        /// <summary>The world's seconds over the whole beat, fed the way the session feeds them: one Update, one Slowed, a frame.</summary>
        private static float LivedThrough(Func<int, float> frame, out float wall, out int frames)
        {
            LineLossCinematic beat = Begun();
            float lived = 0f;
            wall = 0f;
            frames = 0;
            while (!beat.HoldExpired)
            {
                float elapsed = frame(frames++);
                beat.Update(elapsed);
                lived += beat.Slowed(elapsed);
                wall += elapsed;
                Assert.True(frames < 100_000, "the beat never ended");
            }
            //The frame that ends it overshoots the beat by up to a frame of real time
            lived -= wall - beat.BeatSeconds;
            return lived;
        }

        [Fact]
        public void The_world_lives_the_same_seconds_at_any_frame_rate()
        {
            float expected = Begun().WorldAt(Begun().BeatSeconds);
            Random random = new(1330);

            foreach (Func<int, float> frame in new Func<int, float>[]
            {
                _ => 1f / 30f,
                _ => 1f / 75f,
                _ => 1f / 144f,
                _ => 1f / 20f + 0.01f,
                _ => (float)(0.004 + random.NextDouble() * 0.06),
            })
            {
                float lived = LivedThrough(frame, out float wall, out int frames);
                Assert.True(MathF.Abs(lived - expected) < 2e-3f, $"{frames} frames over {wall:F3} s lived {lived:F4} s of the world, not {expected:F4}");
            }

            //And it is a slowing: the beat's world is a fraction of its wall
            Assert.InRange(expected / Begun().BeatSeconds, LineLossCinematic.SLOW_PACE, 0.6f);
        }

        [Fact]
        public void The_pace_is_real_time_at_both_ends_and_slow_between_without_a_corner()
        {
            LineLossCinematic beat = Begun();
            Assert.Equal(1f, beat.PaceAt(0f), 4);
            Assert.Equal(1f, beat.PaceAt(beat.BeatSeconds), 4);
            Assert.Equal(LineLossCinematic.SLOW_PACE, beat.PaceAt(beat.BeatSeconds * 0.5f), 4);

            //Continuous and eased (no step a frame could catch), and WorldAt is its integral
            const float h = 1e-3f;
            for (float t = h; t < beat.BeatSeconds; t += 0.013f)
            {
                Assert.True(MathF.Abs(beat.PaceAt(t + h) - beat.PaceAt(t)) < 0.01f, $"the pace jumps at {t:F3} s");
                float slope = (beat.WorldAt(t + h) - beat.WorldAt(t - h)) / (2f * h);
                Assert.True(MathF.Abs(slope - beat.PaceAt(t)) < 0.01f, $"WorldAt's slope {slope:F4} is not the pace {beat.PaceAt(t):F4} at {t:F3} s");
            }
        }

        [Fact]
        public void A_press_skips_only_after_the_first_second_and_puts_the_world_back_at_once()
        {
            LineLossCinematic beat = Begun();
            beat.Update(LineLossCinematic.SKIP_AFTER * 0.9f);
            Assert.False(beat.TrySkip());
            Assert.False(beat.HoldExpired);
            Assert.True(beat.Depth > 0.5f);

            beat.Update(LineLossCinematic.SKIP_AFTER * 0.2f);
            Assert.True(beat.TrySkip());
            Assert.True(beat.HoldExpired);
            Assert.Equal(0f, beat.Depth);
            Assert.Equal(1f / 75f, beat.Slowed(1f / 75f));
            Assert.False(beat.TrySkip());
        }

        [Theory]
        [InlineData(float.PositiveInfinity, 3.2f)]   //no glass to speak of: RISE over the net
        [InlineData(-4f, 2f)]                        //a plate pressed low: GLASS_CLEARANCE under its underside
        [InlineData(-5.6f, 0.8f)]                    //lower still: never under MIN_RISE over the crossing
        public void The_lens_stands_under_the_glass(float underside, float rise)
        {
            //#1327: the crossing at the line, the lens come to rest at the stand-off; the net half a unit under it
            Vector3 crossing = new(3f, -7.5f, -2f);
            LineLossCinematic beat = new();
            beat.Begin(crossing - new Vector3(0f, 0.5f, 0f), crossing, new Vector3(0f, -4f, 27f), new Vector3(0f, crossing.Y, 0f),
                MathHelper.ToRadians(50f), underside);
            for (int i = 0; i < 60; i++) beat.Update(0.05f);

            Assert.Equal(crossing.Y + rise, beat.Position.Y, 3);
            if (float.IsFinite(underside)) Assert.True(beat.Position.Y < underside - 1f, $"the lens at {beat.Position.Y:F2} under a plate at {underside}");

            //And the check seen to fire: the same stand under no glass is over the low plate
            if (rise < 3f) Assert.True(crossing.Y + 3.2f > underside - 1f);
        }

        [Fact]
        public void No_beat_is_real_time()
        {
            LineLossCinematic beat = new();
            Assert.Equal(1f / 60f, beat.Slowed(1f / 60f));
            Assert.Equal(0f, beat.Depth);

            //And the frame the beat begins on, whose step ran before the crossing was found
            beat = Begun();
            Assert.Equal(1f / 60f, beat.Slowed(1f / 60f), 5);

            //And once the page has released it
            beat.Update(beat.BeatSeconds + 0.1f);
            beat.Release();
            Assert.Equal(1f / 60f, beat.Slowed(1f / 60f));
        }
    }
}
