using BS3D.Audio;
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// How the level's theme leaves when its level ends (#1431): not at a cut but in <c>GameMusic.EndTheme</c>'s short fade,
    /// under the fanfare that begins at once, and gone well before the fireworks' first report. The fade is held as arithmetic;
    /// which call each ending makes is held on the gameplay screen's source, which the tests do not compile.
    /// </summary>
    public class LevelEndingMusicTests
    {
        #region The fade

        private static float SecondsToSilence(MusicFade fade, float step = 1f / 240f)
        {
            float seconds = 0f;
            while (!fade.Silent && seconds < 10f)
            {
                fade.Advance(step);
                seconds += step;
            }

            return seconds;
        }

        [Fact]
        public void A_piece_hurried_out_never_goes_slower_than_it_was_going()
        {
            //A line loss's wind-down skipped early: what is left goes in the ending's fade
            MusicFade windingDown = new();
            windingDown.To(0f, 3.2f);
            windingDown.Advance(0.8f);
            windingDown.HurryOut(0.35f);
            Assert.Equal(0.75f * 0.35f, windingDown.SecondsLeft, 3);
            Assert.InRange(SecondsToSilence(windingDown), 0.25f, 0.28f);

            //The menu reached while the ending's own fade runs: it keeps its pace
            MusicFade ending = new();
            ending.To(0f, 0.35f);
            ending.Advance(0.1f);
            ending.HurryOut(0.9f);
            Assert.InRange(SecondsToSilence(ending), 0.24f, 0.26f);

            //One at rest or still arriving takes the pace asked for
            MusicFade arriving = new();
            arriving.Arrive(0.2f);
            arriving.Advance(0.1f);
            arriving.HurryOut(0.9f);
            Assert.InRange(SecondsToSilence(arriving), 0.44f, 0.46f);
        }

        [Fact]
        public void A_piece_let_go_while_it_arrives_leaves_from_the_level_it_has_reached()
        {
            MusicFade arrival = new(), leaving = new();
            arrival.Arrive(1.2f);
            arrival.Advance(0.3f);

            leaving.LeaveFrom(arrival, 0.35f);
            Assert.Equal(arrival.Level, leaving.Level);

            float before = leaving.Applied;
            leaving.Advance(0.01f);
            Assert.True(leaving.Applied < before);
        }

        #endregion

        #region Which call each ending makes

        private static string Rules => Repository.Code("Game", "Screens", "GameplayScreen.Rules.cs").Replace("\r\n", "\n");

        private const string FADE_AT_THE_CLEAR = "Game.Music?.EndTheme();\n";

        private static string ClearFault(string rules)
        {
            string clear = Repository.Body(rules, "private void BeginClearedBeat()");
            return Order(clear, "Game.Music?.EndTheme();", "Game.Music?.PlayVictory(") ? null : "a clear does not fade the theme and then play the victory";
        }

        private static string LossFault(string rules)
        {
            string over = Case(rules, "case LevelPhase.Over when previous == LevelPhase.Playing:");
            return over.Contains("case LevelPhase.Over when previous == LevelPhase.LossHold:", StringComparison.Ordinal)
                && Order(over, "Game.Music?.EndTheme();", "Game.Music?.PlayDefeat(") ? null : "a loss does not fade the theme and then play the defeat";
        }

        private static string LineLossFault(string rules)
        {
            string hold = Case(rules, "case LevelPhase.LossHold:");
            return hold.Contains("Game.Music?.WindDown(_lineLoss.BeatSeconds);", StringComparison.Ordinal)
                && !hold.Contains("EndTheme", StringComparison.Ordinal) ? null : "a line loss does not wind the theme down over its beat";
        }

        private static string DeadStopFault(string rules) =>
            Regex.IsMatch(rules, @"\bMusic\??\.Stop\(") ? "an ending stops the music dead" : null;

        //One case of EnterPhase's switch, up to its break
        private static string Case(string rules, string label)
        {
            string body = Repository.Body(rules, "private void EnterPhase(LevelPhase next)");
            int start = body.IndexOf(label, StringComparison.Ordinal);
            Assert.True(start >= 0, $"EnterPhase has no {label}");
            return body[start..body.IndexOf("break;", start, StringComparison.Ordinal)];
        }

        private static bool Order(string code, string first, string second)
        {
            int at = code.IndexOf(first, StringComparison.Ordinal);
            return at >= 0 && code.IndexOf(second, at, StringComparison.Ordinal) > at;
        }

        [Fact]
        public void Every_ending_lets_the_theme_go_its_own_way_and_none_cuts_it()
        {
            Assert.Null(ClearFault(Rules));
            Assert.Null(LossFault(Rules));
            Assert.Null(LineLossFault(Rules));
            Assert.Null(DeadStopFault(Rules));
        }

        [Fact]
        public void Each_check_fires_on_the_old_ending()
        {
            string rules = Rules;
            Assert.Equal(2, Regex.Matches(rules, Regex.Escape(FADE_AT_THE_CLEAR)).Count);

            string old = rules.Replace("Game.Music?.EndTheme();", "Game.Music?.Stop();", StringComparison.Ordinal);
            Assert.NotNull(ClearFault(old));
            Assert.NotNull(LossFault(old));
            Assert.NotNull(DeadStopFault(old));
            Assert.NotNull(LineLossFault(rules.Replace("Game.Music?.WindDown(_lineLoss.BeatSeconds);", "Game.Music?.EndTheme();", StringComparison.Ordinal)));

            //The fanfare before the fade is not the order either
            Assert.NotNull(ClearFault(rules.Replace("Game.Music?.PlayVictory(", "Game.Music?.PlayNothing(", StringComparison.Ordinal)));
        }

        [Fact]
        public void The_fade_is_heard_as_one_and_is_over_long_before_the_first_report()
        {
            float fade = Constant(Repository.Code("Game", "Audio", "GameMusic.cs"), "LEVEL_END_FADE_SECONDS");
            float delay = Constant(Repository.Code("Game", "Screens", "GameplayScreen.cs"), "CELEBRATION_DELAY");

            Assert.InRange(fade, 0.2f, 0.6f);
            Assert.True(fade * 3f < delay, $"the theme takes {fade} s to go and the display waits only {delay} s");
        }

        [Fact]
        public void The_ending_fades_and_disposes_nothing_itself()
        {
            string end = Repository.Body(Repository.Code("Game", "Audio", "GameMusic.cs"), "public void EndTheme()");

            Assert.Contains("_wanted = false;", end);
            Assert.Contains("RetireVoice(LEVEL_END_FADE_SECONDS)", end);
            Assert.DoesNotContain("Dispose", end);
        }

        private static float Constant(string code, string name)
        {
            Match match = Regex.Match(code, $@"const float {name} = ([0-9.]+)f;");
            Assert.True(match.Success, $"no const float {name}");
            return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        #endregion
    }
}
