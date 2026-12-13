using BS3D.Screens;
using System;
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// #1357: the line's alarm at the frame's and the keyboard's edges. Whether its red is too loud is the owner's eye; what a test
    /// can refuse is a brief touch that flashes, an alarm that lingers once the cluster is saved, a swell that goes dark or strobes
    /// while the window runs, and one that does not begin at its trough.
    /// </summary>
    public class LineAlarmTests
    {
        private const float FRAME = 1f / 60f;

        private static LineAlarm HeldFor(float seconds)
        {
            var alarm = new LineAlarm();
            for (float t = 0f; t < seconds - FRAME * 0.5f; t += FRAME) alarm.Update(FRAME, held: true);
            return alarm;
        }

        [Fact]
        public void A_brief_touch_is_a_faint_breath_and_a_held_window_comes_in_whole()
        {
            //A swing that saves itself in a sixth of a second never shows more than a tenth of the red
            Assert.InRange(HeldFor(0.15f).Glow, 0f, 0.1f);

            //Held past its rise, the alarm is wholly in, and its first crest is the red at full
            LineAlarm held = HeldFor(LineAlarm.RISE_SECONDS + 0.05f);
            Assert.Equal(1f, held.Level);
            Assert.InRange(HeldFor(LineAlarm.SWELL_SECONDS * 0.5f).Glow, 0.95f, 1f);
        }

        [Fact]
        public void It_begins_at_its_trough()
        {
            LineAlarm alarm = HeldFor(FRAME);
            Assert.InRange(alarm.Swell, 0f, 0.01f);
        }

        [Fact]
        public void It_goes_the_moment_the_cluster_is_saved()
        {
            LineAlarm alarm = HeldFor(2f);
            Assert.True(alarm.Glow > 0f);

            int frames = 0;
            while (alarm.Glow > 0f && frames < 600)
            {
                alarm.Update(FRAME, held: false);
                frames++;
            }

            Assert.InRange(frames * FRAME, 0f, LineAlarm.FALL_SECONDS + FRAME);

            //And the next crossing starts it again from its trough
            alarm.Update(FRAME, held: true);
            Assert.InRange(alarm.Swell, 0f, 0.01f);
        }

        [Fact]
        public void A_held_window_swells_slowly_and_is_never_dark()
        {
            LineAlarm alarm = HeldFor(LineAlarm.RISE_SECONDS);

            const float SPAN = 6f;
            int crests = 0;
            float last = alarm.Glow;
            bool rising = false;
            for (float t = 0f; t < SPAN; t += FRAME)
            {
                alarm.Update(FRAME, held: true);
                float glow = alarm.Glow;

                //Never dark: at a quarter of its crest or more, so it reads as a state that stands and not as a blink
                Assert.True(glow >= 0.25f, $"the red went down to {glow} while the window ran");
                if (rising && glow < last) crests++;
                rising = glow > last;
                last = glow;
            }

            //Under one swell a second, far under the three flashes a second photosensitivity rules out
            Assert.InRange(crests, (int)(SPAN / LineAlarm.SWELL_SECONDS) - 1, (int)(SPAN / LineAlarm.SWELL_SECONDS) + 1);
            Assert.True(crests / SPAN < 1f, $"{crests / SPAN} swells a second");
        }

        /// <summary>
        /// The alarm stands where the cutting sound does: the screen holds the sound in one place, <c>HoldLineDanger</c>, which holds
        /// the alarm too, so neither can be held on a frame the other is not. <c>GameplayScreen</c> needs the graphics device, so its
        /// source is what is read; the rule is also run over a held sound outside the helper, and refuses it.
        /// </summary>
        [Fact]
        public void The_alarm_and_the_cutting_sound_are_held_in_one_place()
        {
            string rules = Repository.Code("Game", "Screens", "GameplayScreen.Rules.cs");
            Assert.Null(SoundHeldAlone(rules));

            string[] screen = Directory.GetFiles(Path.Combine(Repository.Root, "Game", "Screens"), "GameplayScreen*.cs");
            Assert.All(screen, file => Assert.Null(SoundHeldAlone(Repository.WithoutComments(File.ReadAllText(file)))));

            Assert.NotNull(SoundHeldAlone(rules.Replace("HoldLineDanger(1f);", "Game.Audio.HoldLineCutting(1f);")));
        }

        //The first call that holds the cutting sound outside HoldLineDanger, or null
        private static string SoundHeldAlone(string source)
        {
            int helper = source.IndexOf("private void HoldLineDanger(", StringComparison.Ordinal);
            int helperEnd = helper < 0 ? -1 : source.IndexOf('}', helper);

            for (int at = source.IndexOf(".HoldLineCutting(", StringComparison.Ordinal); at >= 0;
                 at = source.IndexOf(".HoldLineCutting(", at + 1, StringComparison.Ordinal))
            {
                if (at > helper && at < helperEnd) continue;
                int line = source.LastIndexOf('\n', at) + 1;
                return source.Substring(line, source.IndexOf('\n', at) - line).Trim();
            }

            return null;
        }

        [Fact]
        public void A_new_level_starts_dark()
        {
            LineAlarm alarm = HeldFor(2f);
            alarm.Reset();
            Assert.Equal(0f, alarm.Glow);
            Assert.Equal(0f, alarm.Swell);
        }
    }
}
