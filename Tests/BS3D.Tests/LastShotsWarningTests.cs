using BS3D.Effects;
using BS3D.Screens;
using Microsoft.Xna.Framework;
using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// #1292: the warning at the last three shots. When it is given, once a level and never without a budget; what it waits for and
    /// for how long; what its toast says and when it goes; and the glance of the camera that goes with it, whose time is the time
    /// the gun is out of the player's hands. Whether the five parts together read as a warning is the owner's to judge.
    /// </summary>
    public class LastShotsWarningTests
    {
        private const float FRAME = 1f / 60f;

        //A level fired down from a budget, one shot every few seconds, nothing in the way: the balls left when the warning was given,
        //one entry a time it was
        private static int[] GivenAt(int? budget, int shots, float between = 3f, Func<int, bool> decided = null)
        {
            var warning = new LastShotsWarning();
            warning.BeginLevel();
            var given = new System.Collections.Generic.List<int>();

            int? left = budget;
            for (int shot = 0; shot < shots; shot++)
            {
                left = left is int n ? Math.Max(0, n - 1) : null;
                warning.NoteShot(left);
                for (float t = 0f; t < between; t += FRAME)
                    if (warning.Update(FRAME, left, lensTaken: false, speaking: t < 0.1f, decided: decided?.Invoke(shot) ?? false))
                        given.Add(left.Value);
            }

            return given.ToArray();
        }

        [Fact]
        public void It_is_given_once_at_three()
        {
            Assert.Equal(new[] { 3 }, GivenAt(budget: 20, shots: 20));
            Assert.Equal(new[] { 3 }, GivenAt(budget: 5, shots: 5));
            Assert.Equal(new[] { 3 }, GivenAt(budget: 4, shots: 4));
        }

        [Fact]
        public void It_is_never_given_without_a_budget_nor_on_one_that_never_falls_to_three()
        {
            Assert.Empty(GivenAt(budget: null, shots: 200));
            for (int budget = 1; budget <= LastShotsWarning.SHOTS; budget++) Assert.Empty(GivenAt(budget, shots: budget + 2));
        }

        [Fact]
        public void Every_level_has_its_own()
        {
            var warning = new LastShotsWarning();
            for (int level = 0; level < 3; level++)
            {
                warning.BeginLevel();
                warning.NoteShot(LastShotsWarning.SHOTS);
                Assert.True(GivenWithin(warning, LastShotsWarning.SHOTS, 3f), $"level {level} was not warned");
            }
        }

        [Fact]
        public void A_shot_that_decides_the_level_is_not_warned_about()
        {
            //The seventeenth of twenty, which leaves three, clears it
            Assert.Empty(GivenAt(budget: 20, shots: 17, decided: shot => shot == 16));
        }

        [Fact]
        public void It_waits_for_the_shot_to_settle_and_not_for_ever()
        {
            //Silence from the start: the settling alone
            Assert.Equal(LastShotsWarning.SETTLE_SECONDS, SecondsUntilGiven(speakingFor: 0f), 1);

            //A ball that lands, or a lost streak's words: from when they are over
            Assert.Equal(0.5f + LastShotsWarning.SETTLE_SECONDS, SecondsUntilGiven(speakingFor: 0.5f), 1);

            //A player who fires without pausing: no longer than QUIET_SECONDS
            Assert.Equal(LastShotsWarning.QUIET_SECONDS, SecondsUntilGiven(speakingFor: 60f), 1);
        }

        private static float SecondsUntilGiven(float speakingFor)
        {
            var warning = new LastShotsWarning();
            warning.BeginLevel();
            warning.NoteShot(LastShotsWarning.SHOTS);
            for (float t = FRAME; t < 20f; t += FRAME)
                if (warning.Update(FRAME, LastShotsWarning.SHOTS, lensTaken: false, speaking: t < speakingFor, decided: false)) return t;

            return float.PositiveInfinity;
        }

        private static bool GivenWithin(LastShotsWarning warning, int? left, float seconds, bool lensTaken = false, bool decided = false)
        {
            for (float t = 0f; t < seconds; t += FRAME)
                if (warning.Update(FRAME, left, lensTaken, speaking: false, decided)) return true;

            return false;
        }

        [Fact]
        public void A_camera_takeover_is_waited_out_whatever_it_takes()
        {
            var warning = new LastShotsWarning();
            warning.BeginLevel();
            warning.NoteShot(LastShotsWarning.SHOTS);

            Assert.False(GivenWithin(warning, LastShotsWarning.SHOTS, 30f, lensTaken: true));
            Assert.True(warning.Waiting);
            Assert.True(GivenWithin(warning, LastShotsWarning.SHOTS, LastShotsWarning.SETTLE_SECONDS + 0.1f));
        }

        [Fact]
        public void It_says_the_count_as_it_stands()
        {
            //Fired again while it waited: two, said once, and not three and then two
            var warning = new LastShotsWarning();
            warning.BeginLevel();
            warning.NoteShot(3);
            Assert.False(GivenWithin(warning, 3, LastShotsWarning.SETTLE_SECONDS / 2f));
            warning.NoteShot(2);
            Assert.True(GivenWithin(warning, 2, 3f));
            Assert.Equal("2 BALLS LEFT", warning.Caption);

            //All three fired before it had its moment: nothing is left to warn about
            warning.BeginLevel();
            warning.NoteShot(3);
            warning.NoteShot(2);
            warning.NoteShot(1);
            warning.NoteShot(0);
            Assert.False(GivenWithin(warning, 0, 10f));

            Assert.Equal("3 BALLS LEFT", LastShotsWarning.CaptionFor(3));
            Assert.Equal("LAST BALL", LastShotsWarning.CaptionFor(1));
            Assert.Null(CopyRules.Fault(LastShotsWarning.DETAIL));
        }

        [Fact]
        public void The_toast_goes_by_itself_and_sooner_at_the_next_shot()
        {
            var warning = new LastShotsWarning();
            warning.BeginLevel();
            warning.NoteShot(3);
            Assert.True(GivenWithin(warning, 3, 3f));

            Assert.False(GivenWithin(warning, 3, LastShotsWarning.STAND_SECONDS / 2f));
            Assert.Equal(1f, warning.Presence);
            Assert.False(GivenWithin(warning, 3, LastShotsWarning.STAND_SECONDS / 2f + 0.1f));
            Assert.Equal(0f, warning.Presence);

            //And a shot: gone in the leave time
            warning.BeginLevel();
            warning.NoteShot(3);
            Assert.True(GivenWithin(warning, 3, 3f));
            Assert.False(GivenWithin(warning, 3, 1f));
            warning.NoteShot(2);
            Assert.False(GivenWithin(warning, 2, LastShotsWarning.LEAVE_SECONDS + 0.05f));
            Assert.Equal(0f, warning.Presence);
        }

        [Fact]
        public void There_are_three_strikes_with_dark_between_and_they_end()
        {
            int lit = 0;
            bool was = false;
            for (float age = 0f; age < LastShotsWarning.STAND_SECONDS; age += 0.005f)
            {
                float strike = LastShotsWarning.Strike(age);
                Assert.InRange(strike, 0f, 1f);
                if (strike >= 1f && !was) lit++;
                if (strike >= 1f) was = true;
                else if (strike <= 0f) was = false;
            }

            Assert.Equal(LastShotsWarning.SHOTS, lit);
            Assert.Equal(1f, LastShotsWarning.Strike(0f));
            Assert.Equal(0f, LastShotsWarning.Strike(LastShotsWarning.STRIKES * LastShotsWarning.STRIKE_SECONDS));

            //No more than three flashes in any one second: the limit for a red flash over a large area, which a keyboard is
            Assert.True(LastShotsWarning.STRIKE_SECONDS >= 1f / 3f);
        }

        // ---- The glance ----

        [Fact]
        public void The_glance_is_as_short_as_it_says_and_leaves_the_lens_where_it_was()
        {
            var glance = new BarrelGlance();
            Assert.False(glance.Engaged);

            glance.Begin(new Vector3(0f, -4f, 14f), Aim(50f, 0f));
            float held = 0f, highest = 0f, previous = 0f;
            while (glance.Engaged && held < 10f)
            {
                glance.Update(FRAME);
                held += FRAME;
                highest = MathF.Max(highest, glance.Blend);

                //No step in it: the way to the glass and back is never more than a ninth of itself in a sixtieth of a second
                Assert.True(MathF.Abs(glance.Blend - previous) < 0.11f, $"the lens jumps at {held:F2} s");
                previous = glance.Blend;
            }

            Assert.Equal(1f, highest);
            Assert.Equal(0f, glance.Blend);
            Assert.InRange(held, BarrelGlance.SECONDS - 0.05f, BarrelGlance.SECONDS + 0.05f);

            //"Short" is the owner's word: the whole warning is about two seconds, and the gun is away for less than that
            Assert.True(BarrelGlance.SECONDS <= 1.25f);
        }

        [Fact]
        public void Fire_lets_go_of_the_glance_but_not_the_shot_already_being_made()
        {
            var glance = new BarrelGlance();
            glance.Begin(Vector3.Zero, Aim(50f, 0f));
            glance.Update(FRAME);
            Assert.False(glance.TrySkip());

            for (float t = 0f; t < BarrelGlance.SKIP_LOCKOUT; t += FRAME) glance.Update(FRAME);
            Assert.True(glance.TrySkip());
            Assert.False(glance.TrySkip());

            float back = 0f;
            while (glance.Engaged && back < 5f)
            {
                glance.Update(FRAME);
                back += FRAME;
            }
            Assert.True(back <= BarrelGlance.OUT + 0.05f, $"{back:F2} s to come back");
        }

        /// <summary>
        /// What the glance is for: at every elevation the gun can have, the three balls are whole in the frame, under the toast (whose
        /// foot stands <see cref="StreakCues.LOST_CAPTION_CLEARANCE"/> over the middle) and over the frame's foot, in a row up it.
        /// </summary>
        [Fact]
        public void The_glance_shows_all_three_balls_under_the_toast()
        {
            const float radius = 0.5f, spacing = 1f;
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathF.PI / 4.2f, 16f / 9f, 0.1f, 100f);
            float toast = StreakCues.LOST_CAPTION_CLEARANCE / 1080f;

            for (float elevation = 5f; elevation <= 87f; elevation += 2f)
                for (float bearing = 0f; bearing < 360f; bearing += 45f)
                {
                    Vector3 aim = Aim(elevation, bearing), glass = new(3f, -4f, 12f);
                    var glance = new BarrelGlance();
                    glance.Begin(glass, aim);
                    Matrix view = Matrix.CreateLookAt(glance.Position, glance.Target, Vector3.Up);

                    float above = float.PositiveInfinity;
                    for (int ball = 1; ball >= -1; ball--)
                    {
                        Vector3 centre = Vector3.Transform(glass + aim * (ball * spacing), view);
                        Vector2 at = Ndc(centre, projection);
                        float size = MathF.Abs(Ndc(centre + Vector3.Up * radius, projection).Y - at.Y);

                        string where = $"ball {2 - ball} at {elevation} degrees, bearing {bearing}: {at}, {size:F2} tall";
                        Assert.True(at.Y + size < toast, where + " runs under the toast");
                        Assert.True(at.Y - size > -1f, where + " is cut by the frame's foot");
                        Assert.True(MathF.Abs(at.X) < 0.5f, where + " is off to the side");
                        Assert.True(at.Y < above - size * 0.6f, where + " hides behind the one before it");
                        above = at.Y;
                    }
                }
        }

        private static Vector2 Ndc(Vector3 inView, Matrix projection)
        {
            Vector4 clip = Vector4.Transform(inView, projection);
            return new Vector2(clip.X, clip.Y) / clip.W;
        }

        private static Vector3 Aim(float elevation, float bearing)
        {
            float e = MathHelper.ToRadians(elevation), b = MathHelper.ToRadians(bearing);
            return new Vector3(MathF.Sin(b) * MathF.Cos(e), MathF.Sin(e), -MathF.Cos(b) * MathF.Cos(e));
        }

        /// <summary>
        /// The glance is a takeover, so every gate a takeover has is its own: the gun, the endings and the play clock (#1045). That is
        /// one member's doing, read off the source, since the session cannot be built here.
        /// </summary>
        [Fact]
        public void The_session_counts_the_glance_among_its_takeovers()
        {
            string screen = File.ReadAllText(Path.Combine(FindUnderRepository("Game"), "Screens", "GameplayScreen.cs"));
            Match gate = Regex.Match(screen, @"private bool CameraTakeoverEngaged =>[^;]+;");

            Assert.True(gate.Success);
            Assert.Contains("_barrelGlance.Engaged", gate.Value);
        }

        private static string FindUnderRepository(string relative)
        {
            for (DirectoryInfo directory = new(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                string candidate = Path.Combine(directory.FullName, relative);
                if (Directory.Exists(candidate)) return candidate;
            }

            throw new DirectoryNotFoundException($"No {relative} was found above the test assembly.");
        }
    }
}
