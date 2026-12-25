using Prazsky.BS3D.GameStructure;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>What a level is like for somebody who aims by eye</b> (#1389): each level played by two players that see the cluster from
    /// all round, may aim at any height and sometimes miss (<see cref="PersonShooter"/>), one taking any cut and one always the
    /// largest, and by a third who takes any cut and never looks at the line. It prints what <see cref="PlayProbe"/> cannot, whose player shoots only at the lowest courses and never misses:
    /// the colour that costs the streak, whether what hangs low can be saved with the ball in the barrel, and whether aiming high
    /// takes the tension out of a level. Read-only: it writes no level and refuses none.
    /// </summary>
    internal static class PersonProbe
    {
        /// <summary>Deals a level is played by each of the three players when the command line names no count.</summary>
        internal const int DEFAULT_DEALS = 16;

        //Where to look first, and no more: levels the owner promoted raise them too. A quiet level, a long tail and a colour that is
        //often missed are columns and not flags, because most of the campaign, his favourites among it, has one of them
        private const int LOSES_PERCENT = 25;
        private const int WASTED_PERCENT = 25;
        private const float TENSE_CALLS = 1.5f;
        private const float DEFUSED_CALLS = 0.8f;

        /// <summary>
        /// How far over the line, in world units, the lowest ball must hang for a shot at the end to count as quiet. A part as long
        /// as a cord to the glass still hangs nearer once the glass has come down a few times; what lies along the glass does not.
        /// </summary>
        private const float QUIET_OVER = 4.5f;

        /// <summary>What a person calls the colours, in <see cref="BallType"/>'s order, which starts at 1.</summary>
        private static readonly string[] COLOUR_NAMES =
        {
            "red", "green", "blue", "white", "cyan", "magenta", "yellow", "black", "orange", "brown", "silver", "navy", "olive",
        };

        /// <summary>What one player's deals of one level came to.</summary>
        private sealed class Play
        {
            public int Cleared, Lost, Out, Shots, UnderLine, Saveable;
            public float Line = float.NaN, Calls, Tail = float.NaN, Quiet = float.NaN;

            /// <summary>The round of a deal the first close call falls in, the median deal's; NaN when the median deal has none.</summary>
            public float FirstCall;

            /// <summary>
            /// The colour whose rounds most often release nothing, each a lost streak: how many of a hundred, and how many of those
            /// hundred because it found nothing to aim at (the rest were aimed and missed).
            /// </summary>
            public BallType Wasted;
            public int WastedPercent, ParkedPercent;
        }

        internal static void PrintLegend()
        {
            CultureInfo plain = CultureInfo.InvariantCulture;

            Console.WriteLine($"=== person probe (#1389): three players who see the level from all round, aim at any height and are {PersonShooter.AIM_ERROR_DEGREES.ToString("0.0", plain)} degrees off ===");
            Console.WriteLine("    casual: any cut it can hit, and the shot that saves what hangs at the line; high: always the cut that drops the most, and the same");
            Console.WriteLine("    careless: any cut, and never a shot because of the line; its sag, beside casual's, says what the line asks of a player (6 % of the deals on Twine, 48 % on Maypole)");
            Console.WriteLine("    clr sag out = deals cleared, lost at the line, out of shots; shots = the median clear");
            Console.WriteLine($"    calls   = shots a deal that brought the lowest ball within {PlayProbe.CLOSE_CALL.ToString("0.0", plain)} of the line and went on; 1st = the round the first falls in, the median deal's");
            Console.WriteLine("    save    = of the rounds that began with something under the line, those whose loaded ball could drop it");
            Console.WriteLine($"    tail    = shots spent on the level's last {(PlayProbe.TAIL_SHARE * 100f).ToString("0", plain)} % of balls; quiet = the last shots that left nothing within {QUIET_OVER.ToString("0.0", plain)} of the line, the clearing one among them");
            Console.WriteLine("    wasted  = the casual player's worst colour: of a hundred rounds loaded with it, how many released nothing (and in how many it had nothing to aim at)");
            Console.WriteLine("    Three models and not a person: where to look and what to have played, not a verdict. See PersonProbe.");
            Console.WriteLine($"  {"",3} {"",-12} {"",-15} {"",5} {"",3} {"",3} | {"casual",-55} | {"high",-23} | {"careless",-11} |");
            Console.WriteLine($"  {"#",3} {"level",-12} {"block",-15} {"balls",5} {"col",3} {"grp",3} | {"clr",3} {"sag",3} {"out",3} {"shots",5} {"line",6} {"calls",5} {"1st",4} {"save",5} {"tail",5} {"quiet",5}   | {"clr",3} {"sag",3} {"out",3} {"shots",5} {"calls",5} | {"clr",3} {"sag",3} {"out",3} | {"wasted",-15} flags");
        }

        /// <summary>One level played by all three, and its line of the table.</summary>
        internal static void PlayRow(PlayProbe.Subject level, int deals, int from)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            PlayProbe.Structure(level.Path, out int balls, out int colours, out int groups);

            Play casual = Deals(level, deals, from, PersonShooter.Habit.Casual), high = Deals(level, deals, from, PersonShooter.Habit.High),
                careless = Deals(level, deals, from, PersonShooter.Habit.Careless);
            int save = PlayProbe.Percent(casual.Saveable, casual.UnderLine);

            List<string> flags = new();
            if (PlayProbe.Percent(casual.Lost, deals) > LOSES_PERCENT) flags.Add("LOSES");
            if (PlayProbe.Percent(high.Lost, deals) > LOSES_PERCENT) flags.Add("LOSES-HIGH");
            if (casual.Calls >= TENSE_CALLS && high.Calls < DEFUSED_CALLS) flags.Add("HIGH-CALMS");
            if (casual.WastedPercent >= WASTED_PERCENT) flags.Add("COLOUR");

            string wasted = casual.WastedPercent > 0
                ? $"{COLOUR_NAMES[(int)casual.Wasted - 1]} {casual.WastedPercent} ({casual.ParkedPercent})" : "-";
            string Figure(float value, string format) => float.IsNaN(value) ? "-" : value.ToString(format, plain);

            Console.WriteLine(string.Create(plain,
                $"  {level.Number,3} {level.Name.Replace(' ', '_'),-12} {(level.Block ?? "-").Replace(' ', '_'),-15} {balls,5} {colours,3} {groups,3}"
                + $" | {casual.Cleared,3} {casual.Lost,3} {casual.Out,3} {(casual.Cleared > 0 ? casual.Shots.ToString(plain) : "-"),5} {Figure(casual.Line, "0.0"),6} {casual.Calls,5:0.0} {Figure(casual.FirstCall, "0"),4} {(casual.UnderLine > 0 ? save + "%" : "-"),5} {Figure(casual.Tail, "0.0"),5} {Figure(casual.Quiet, "0.0"),5}  "
                + $" | {high.Cleared,3} {high.Lost,3} {high.Out,3} {(high.Cleared > 0 ? high.Shots.ToString(plain) : "-"),5} {high.Calls,5:0.0}"
                + $" | {careless.Cleared,3} {careless.Lost,3} {careless.Out,3}"
                + $" | {wasted,-15} {string.Join(' ', flags)}"));
        }

        private static Play Deals(PlayProbe.Subject level, int deals, int from, PersonShooter.Habit habit)
        {
            SagProbe.Run[] runs = new SagProbe.Run[deals];
            SagProbe.PlayLog[] logs = new SagProbe.PlayLog[deals];
            List<PersonShooter.Round>[] rounds = new List<PersonShooter.Round>[deals];

            TextWriter console = Console.Out;
            SagProbe.Workers = 1;
            Console.SetOut(TextWriter.Null);

            try
            {
                for (int deal = 0; deal < deals; deal++)
                {
                    PersonShooter player = new(habit);
                    logs[deal] = new SagProbe.PlayLog();
                    runs[deal] = SagProbe.PlayLogged(level.Path, level.Budget, level.CeilingStep, from + deal + 1, logs[deal], player);
                    rounds[deal] = player.Rounds;
                }
            }
            finally
            {
                Console.SetOut(console);
            }

            Play play = new()
            {
                Cleared = runs.Count(r => r.Outcome == SagProbe.Outcome.Cleared),
                Lost = runs.Count(r => r.Outcome == SagProbe.Outcome.Sagged),
                Shots = (int)PlayProbe.Median(runs.Where(r => r.Outcome == SagProbe.Outcome.Cleared).Select(r => (float)r.Shots).ToArray()),
                Line = runs.Select(r => r.WorstClearance).Where(c => !float.IsNaN(c)).DefaultIfEmpty(float.NaN).Min(),
                Calls = (float)logs.Average(l => l.CloseCalls),
                Tail = PlayProbe.Median(logs.Where((_, deal) => runs[deal].Outcome == SagProbe.Outcome.Cleared)
                    .Select(l => (float)l.ShotsAfter(PlayProbe.TAIL_SHARE)).ToArray()),
                Quiet = PlayProbe.Median(rounds.Where((_, deal) => runs[deal].Outcome == SagProbe.Outcome.Cleared)
                    .Select(deal => (float)(deal.Count - 1 - deal.FindLastIndex(r => r.Lowest < QUIET_OVER))).ToArray()),
                UnderLine = rounds.Sum(deal => deal.Count(r => r.UnderLine)),
                Saveable = rounds.Sum(deal => deal.Count(r => r.CouldSave)),
            };

            play.Out = deals - play.Cleared - play.Lost;

            //A deal with no close call counts as one whose first never comes, so the median deal may have none
            float first = PlayProbe.Median(rounds.Select(deal => deal.FindIndex(r => r.Lowest < PlayProbe.CLOSE_CALL))
                .Select(i => i < 0 ? float.PositiveInfinity : i + 1f).ToArray());
            play.FirstCall = float.IsInfinity(first) ? float.NaN : first;

            foreach (IGrouping<BallType, PersonShooter.Round> colour in rounds.SelectMany(deal => deal).GroupBy(r => r.Colour))
            {
                int wasted = PlayProbe.Percent(colour.Count(r => r.Released == 0), colour.Count());
                if (wasted <= play.WastedPercent) continue;

                (play.Wasted, play.WastedPercent) = (colour.Key, wasted);
                play.ParkedPercent = PlayProbe.Percent(colour.Count(r => !r.Aimed), colour.Count());
            }

            return play;
        }
    }
}
