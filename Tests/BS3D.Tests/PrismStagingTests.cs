using BS3D.Effects;
using BS3D.Screens;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// #1273: using the Prism is a moment. The press and the flight are the session's own <see cref="PrismStaging"/>, stepped
    /// here as the game steps it at 30, 60, 75 and 144 Hz; the impact is a third style of the blasts' slots
    /// (<see cref="BlastSlots.Prism"/>), whose life, light and hurry are held to <see cref="PrismBeats"/>; and both Blast.fx
    /// files carry the burst's lifetimes as <see cref="PrismBeats"/> states them.
    /// </summary>
    public class PrismStagingTests
    {
        public static TheoryData<float> FrameRates() => new() { 30f, 60f, 75f, 144f };

        /// <summary>
        /// The press charges the round to its top and back to rest, tops out on exactly one frame whatever the frame's
        /// length (the pad's click), and asks the pad to hold only while it rises. Nothing charges without a press.
        /// </summary>
        [Theory]
        [MemberData(nameof(FrameRates))]
        public void The_press_charges_and_tops_out_once_at_any_frame_rate(float hz)
        {
            float dt = 1f / hz;
            PrismStaging staging = new();

            //No press behind it: a rainbow ball the level dealt reaches the muzzle without a flare
            staging.StepWall(dt);
            Assert.Equal(0f, staging.Charge);
            Assert.False(staging.ToppedOut);
            Assert.Equal(default, staging.PadHold);

            staging.Press();
            Assert.True(staging.PadHold.LeftTrigger > 0f, "the hand feels nothing at the press");

            int tops = 0;
            float peak = 0f, heldFor = 0f;
            for (float t = 0f; t < CutBeats.PRESS_SECONDS + 0.25f; t += dt)
            {
                staging.StepWall(dt);
                if (staging.ToppedOut) tops++;
                peak = MathF.Max(peak, staging.Charge);
                if (staging.PadHold.LeftTrigger > 0f) heldFor += dt;
            }

            Assert.Equal(1, tops);
            Assert.True(peak > 0.9f, $"the charge peaked at {peak:F2} at {hz} Hz");
            Assert.Equal(0f, staging.Charge);

            //The hold is the rise and a quick fall, not the whole settle of the flare
            Assert.InRange(heldFor, CutBeats.CHARGE_SECONDS - 2f * dt, CutBeats.CHARGE_SECONDS + 0.2f + 2f * dt);
        }

        /// <summary>
        /// Firing ends the press (its round is gone) and pinches the lens by the Cut's own share, then lets go; a rainbow
        /// ball fired with no press behind it pinches the same.
        /// </summary>
        [Fact]
        public void The_flight_ends_the_press_and_pinches_the_lens()
        {
            PrismStaging staging = new();
            Assert.Equal(1f, staging.FovScale);

            staging.Press();
            staging.StepWall(0.2f);
            Assert.True(staging.Charge > 0f);

            staging.Fired();
            Assert.Equal(0f, staging.Charge);
            Assert.Equal(default, staging.PadHold);

            staging.StepWall(CutBeats.PINCH_IN_SECONDS);
            Assert.Equal(1f - CutBeats.PINCH, staging.FovScale, 3);

            staging.StepWall(CutBeats.PINCH_OUT_SECONDS + 0.01f);
            Assert.Equal(1f, staging.FovScale);

            //A new level puts everything at rest, mid-charge and mid-pinch alike
            staging.Press();
            staging.StepWall(0.1f);
            staging.Reset();
            Assert.Equal(0f, staging.Charge);
            Assert.Equal(1f, staging.FovScale);
            Assert.False(staging.ToppedOut);
        }

        /// <summary>
        /// The burst holds its slot for <see cref="PrismBeats.LIFE_SECONDS"/> of the world's time at any frame rate, is
        /// never a bomb's report (the landing answers with its own sound), and takes the extra sparks a bomb collapses.
        /// </summary>
        [Theory]
        [MemberData(nameof(FrameRates))]
        public void The_burst_holds_its_slot_for_its_life_at_any_frame_rate(float hz)
        {
            float dt = 1f / hz;
            BlastSlots slots = new();
            Assert.False(slots.AnyExtraSparks());

            slots.Prism(new Vector3(1f, 2f, 3f), 0.5f);
            Assert.True(slots[0].Active && slots[0].Prism && !slots[0].Blade);
            Assert.True(slots.AnyExtraSparks());

            float freedAt = -1f;
            for (float t = dt; t < PrismBeats.LIFE_SECONDS + 1f; t += dt)
            {
                Assert.Equal(0, slots.Step(dt));
                if (!slots[0].Active) { freedAt = t; break; }
            }

            Assert.InRange(freedAt, PrismBeats.LIFE_SECONDS - dt, PrismBeats.LIFE_SECONDS + 2f * dt);
            Assert.False(slots.AnyExtraSparks());

            //A bomb alone still draws no extra sparks
            slots.SetOff(new[] { new Detonation(Vector3.Zero, 0, 12) });
            Assert.False(slots.AnyExtraSparks());
        }

        /// <summary>
        /// The burst's light: never under half strength however little the landing let go, gone at
        /// <see cref="PrismBeats.LIGHT_SECONDS"/>, turning through the spectrum as it fades, and with white enough in it that
        /// no channel is ever dark (a ball of any colour is lit by every hue).
        /// </summary>
        [Fact]
        public void The_light_turns_through_the_spectrum_and_leaves_no_channel_dark()
        {
            Assert.True(PrismBeats.LightStrength(0f, 0f) >= 0.5f, "a rainbow ball that completed nothing lights the balls at under half strength");
            Assert.Equal(1f, PrismBeats.LightStrength(0f, 1f), 4);
            Assert.Equal(0f, PrismBeats.LightStrength(PrismBeats.LIGHT_SECONDS, 1f));
            Assert.Equal(0f, PrismBeats.LightStrength(-0.1f, 1f));

            Vector3 first = PrismBeats.LightColour(0f);
            float turned = 0f;
            for (float age = 0f; age <= PrismBeats.LIGHT_SECONDS; age += PrismBeats.LIGHT_SECONDS / 16f)
            {
                Vector3 colour = PrismBeats.LightColour(age);
                Assert.True(MathF.Min(colour.X, MathF.Min(colour.Y, colour.Z)) > 0.2f * MathF.Max(colour.X, MathF.Max(colour.Y, colour.Z)),
                    $"the light at {age:F2} s leaves a channel dark: {colour}");
                turned = MathF.Max(turned, Vector3.Distance(Vector3.Normalize(colour), Vector3.Normalize(first)));
            }

            Assert.True(turned > 0.4f, $"the light keeps one hue: it turned by {turned:F2}");

            //And the slots hand that light on: at the impact, at its place, in the first hue
            BlastSlots slots = new();
            slots.Prism(new Vector3(4f, 5f, 6f), 1f);
            Assert.True(slots.TryGetLight(out Vector3 position, out Vector3 lit, out float range));
            Assert.Equal(new Vector3(4f, 5f, 6f), position);
            Assert.True(range > 0f);
            Assert.Equal(first.X, lit.X, 3);
            Assert.Equal(first.Y, lit.Y, 3);
            Assert.Equal(first.Z, lit.Z, 3);

            slots.Step(PrismBeats.LIGHT_SECONDS);
            Assert.False(slots.TryGetLight(out _, out _, out _));
        }

        /// <summary>
        /// A shot fired while the plasma burns plays the rest of it out fast (#765: skippable), as a blade's is: gone within
        /// what was left of its life over <see cref="CutBeats.HURRY_RATE"/>, and hurried once.
        /// </summary>
        [Theory]
        [InlineData(0f)]
        [InlineData(0.4f)]
        [InlineData(1.0f)]
        public void A_shot_hurries_the_burst(float shotAt)
        {
            BlastSlots slots = new();
            slots.Prism(Vector3.Zero, 0.7f);

            const float fine = 1f / 2000f;
            while (slots[0].Age + fine <= shotAt) slots.Step(fine);

            Assert.True(slots.HurryBlades(), "a burning burst was not hurried");
            Assert.False(slots.HurryBlades(), "a second shot hurried it again");

            const float dt = 1f / 60f;
            float wall = 0f;
            while (slots[0].Active && wall < 5f)
            {
                slots.Step(dt);
                wall += dt;
            }

            float left = (PrismBeats.LIFE_SECONDS - shotAt) / CutBeats.HURRY_RATE;
            Assert.InRange(wall, left - dt, left + 2f * dt);
        }

        /// <summary>The slot outlives every part of the picture, and the award waits half the plasma's life.</summary>
        [Fact]
        public void The_slot_outlives_every_part_and_the_award_waits_for_the_burst()
        {
            Assert.True(PrismBeats.LIFE_SECONDS >= PrismBeats.PLASMA_SECONDS, "the slot is freed before the plasma has thinned out");
            Assert.True(PrismBeats.LIFE_SECONDS >= PrismBeats.SPARK_SECONDS * PrismBeats.SPARK_LIFE_MOST,
                "the slot is freed before the longest-lived mote has died");
            Assert.True(PrismBeats.LIFE_SECONDS >= PrismBeats.LIGHT_SECONDS, "the slot is freed while its light still burns");
            Assert.True(PrismBeats.FLASH_SECONDS < PrismBeats.PLASMA_SECONDS);

            Assert.Equal(PrismBeats.PLASMA_SECONDS * 0.5f, AwardZoom.PRISM_WAIT, 4);
            Assert.True(AwardZoom.PRISM_WAIT < AwardZoom.CUT_WAIT, "a rainbow ball's award waits longer than a cut's");
        }

        /// <summary>The wheel: red, green and blue a third of a turn apart, wrapping, every hue fully saturated.</summary>
        [Fact]
        public void The_spectrum_is_a_wheel()
        {
            Near(new Vector3(1f, 0f, 0f), PrismBeats.Spectrum(0f));
            Near(new Vector3(0f, 1f, 0f), PrismBeats.Spectrum(1f / 3f));
            Near(new Vector3(0f, 0f, 1f), PrismBeats.Spectrum(2f / 3f));
            Near(new Vector3(1f, 1f, 0f), PrismBeats.Spectrum(1f / 6f));
            Near(PrismBeats.Spectrum(0.2f), PrismBeats.Spectrum(1.2f));
            Near(PrismBeats.Spectrum(0.8f), PrismBeats.Spectrum(-0.2f));

            for (float hue = 0f; hue < 1f; hue += 1f / 48f)
            {
                Vector3 colour = PrismBeats.Spectrum(hue);
                Assert.Equal(1f, MathF.Max(colour.X, MathF.Max(colour.Y, colour.Z)), 3);
                Assert.Equal(0f, MathF.Min(colour.X, MathF.Min(colour.Y, colour.Z)), 3);
            }
        }

        private static void Near(Vector3 expected, Vector3 actual) =>
            Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

        /// <summary>
        /// Both Blast.fx files (the desktop's, and GamePi's, which the Pi and the Windows Potato run draw) carry the burst's
        /// lifetimes as <see cref="PrismBeats"/> states them, the jitter of a mote's life and the wheel itself: the shaders
        /// cannot be handed them, so a figure changed on one side alone would cut a slot off mid-fade.
        /// </summary>
        [Theory]
        [InlineData("BS3DLibs/Prazsky.Shaders/Content/Shaders/Blast.fx")]
        [InlineData("GamePi/Shaders/Blast.fx")]
        public void Both_shaders_carry_the_bursts_figures(string relative)
        {
            string shader = File.ReadAllText(FindUnderRepository(relative.Replace('/', Path.DirectorySeparatorChar)));

            float Figure(string name)
            {
                Match match = Regex.Match(shader, @"static const float " + name + @" = ([0-9.]+);");
                Assert.True(match.Success, $"{relative} states no {name}");
                return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            }

            Assert.Equal(PrismBeats.FLASH_SECONDS, Figure("PRISM_FLASH_SECONDS"), 4);
            Assert.Equal(PrismBeats.PLASMA_SECONDS, Figure("PRISM_PLASMA_SECONDS"), 4);
            Assert.Equal(PrismBeats.SPARK_SECONDS, Figure("PRISM_SPARK_SECONDS"), 4);
            Assert.Contains("(0.55 + 0.9 * input.Random.x)", shader);
            Assert.Equal(PrismBeats.SPARK_LIFE_LEAST, 0.55f, 4);
            Assert.Equal(PrismBeats.SPARK_LIFE_MOST, 0.55f + 0.9f, 4);
            Assert.Contains("saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0)", shader);
        }

        private static string FindUnderRepository(string relative)
        {
            for (DirectoryInfo directory = new(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                string candidate = Path.Combine(directory.FullName, relative);
                if (File.Exists(candidate)) return candidate;
            }

            throw new FileNotFoundException($"No {relative} was found above the test assembly.");
        }
    }
}
