using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>What a level is like to play, in figures</b> (#1264): every level of the set played several deals in the real
    /// simulation by <see cref="SagProbe"/>'s own player, and the counts that player's runs used to throw away printed
    /// one line a level. Read-only: it writes no level and refuses none.
    /// <para>
    /// It exists because the levels of v1.0 are chosen and tuned by measurement and by a person's play (#1263), and an
    /// outside player's report named four things no instrument printed: levels restarted until good balls come, rounds
    /// with nowhere to go, levels one shot empties, and the best levels being those where something may swing into the
    /// line. Each has a column here.
    /// </para>
    /// <para>
    /// ⚠ <b>The player is a model and its figures are the casual player's</b>: it takes the first visible match at
    /// random, plans nothing and uses no power-up, and a tall level's feed is not played (the glass steps on the level's
    /// shot cadence alone). A figure here says where to look and what to ask a person to play; whether a level is fun is
    /// not printed.
    /// </para>
    /// </summary>
    internal static class PlayProbe
    {
        /// <summary>Deals a level is played when the command line names no count: the sag gate's five and three more.</summary>
        internal const int DEFAULT_DEALS = 8;

        /// <summary>
        /// How near the line the lowest ball has to come, in world units, for a shot the run survived to count as a close
        /// call: one ball's width, the margin <see cref="SagProbe.Run.WorstClearance"/>'s own doc calls one shot away.
        /// </summary>
        internal const float CLOSE_CALL = 1f;

        /// <summary>How far down a shot's aftermath has to take the lowest hanging ball to count as a swing: half a ball.</summary>
        internal const float SWING_NOTABLE = 0.5f;

        /// <summary>
        /// How far a top-level landing has to start from its glass socket's rest for the haul to count (#1352): a ball's
        /// width. The ceiling's socket is stiff, so the solver drags the new ball, and the group it has just joined, up to the
        /// glass that far, in plain view. The solve refuses a haul over <c>ShotPlacement.MAX_GLASS_HAUL</c>, the same width,
        /// since the owner's ruling of 2026-12-13, so the flag now says that rule has stopped holding.
        /// </summary>
        internal const float HAUL_NOTABLE = 1f;

        /// <summary>
        /// The share of a level that is its end (#1389): what is left is few and small, and the shots spent on it are
        /// cleaning up. The owner on a prototype whose plates fell and left their threads on the glass: "the end of the level was
        /// always only shooting off the remaining white bits on the ceiling" (2026-12-23).
        /// </summary>
        internal const float TAIL_SHARE = 0.15f;

        //Where to look first, as the sag table's arrow is: none of these is fitted to play yet (#1264), each is where the
        //shipped set's own figures put the outliers an outside player's report described
        private const float LOTTERY_SPREAD = 2f;
        private const int NOWHERE_PERCENT = 25;
        private const int ONE_SHOT_PERCENT = 50;

        /// <summary>One level to play: its number and name in the table, its file, and the budget and glass it is played under.</summary>
        internal readonly record struct Subject(string Number, string Name, string Block, string Path, int Budget, int CeilingStep);

        /// <summary>
        /// Hands every level of the set in <paramref name="levelsDirectory"/> (or only the levels <paramref name="only"/> names) to
        /// <paramref name="row"/>. False only for a file the set names and the disk lacks.
        /// </summary>
        public static bool Run(string levelsDirectory, string[] only, Action<Subject> row)
        {
            LevelSet set = LevelSet.Load(Path.Combine(levelsDirectory, LevelSet.DefaultFileName));

            bool ok = true;
            Stopwatch clock = Stopwatch.StartNew();

            for (int index = 0; index < set.Count; index++)
            {
                LevelSetEntry entry = set.Levels[index];

                if (only.Length > 0 && !only.Any(name => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;

                string path = Path.Combine(levelsDirectory, entry.File);

                if (!File.Exists(path))
                {
                    Console.WriteLine($"  {index + 1,3} {entry.Name,-12} MISSING - {entry.File} is not on disk");
                    ok = false;
                    continue;
                }

                //The set's own pressures, as the sag gate reads them: no budget and a still glass where the entry states none
                row(new Subject((index + 1).ToString(CultureInfo.InvariantCulture), entry.Name, entry.Block, path,
                    entry.Shots ?? int.MaxValue, entry.CeilingStep ?? 0));
            }

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"    played in {clock.Elapsed.TotalMinutes:0.0} min"));

            return ok;
        }

        /// <summary>
        /// Plays level FILES the set has never heard of (#1274), as <c>--sagfile=</c> and <c>--clearfile=</c> ask theirs: a
        /// variant of a level, or one built to try a length, measured without editing the campaign. A file that carries
        /// the name of one of the set's own (in <paramref name="levelsDirectory"/>, which may be null) is played under
        /// that entry's budget and glass, so a recoloured Fish reads beside the shipped Fish; any other with no budget
        /// and the glass at rest. <paramref name="pressure"/>, when given, is the budget and the glass's step for every file
        /// instead (<c>--pressure=33,7</c>): a prototype is measured under what it will be played under. False only for a
        /// file that is not on disk.
        /// </summary>
        public static bool RunFiles(string levelsDirectory, string[] files, (int Shots, int CeilingStep)? pressure, Action<Subject> row)
        {
            LevelSet set = levelsDirectory != null ? LevelSet.Load(Path.Combine(levelsDirectory, LevelSet.DefaultFileName)) : null;

            Console.WriteLine(pressure is (int given, int step)
                ? $"    the named level FILES, each under {given} shots with the glass every {step}. The block column is the file's folder"
                : "    the named level FILES: one named as one of the set's is played under that entry's budget and glass (its number in the"
                    + " first column), any other with no budget and the glass at rest (-). The block column is the file's folder");

            bool ok = true;
            Stopwatch clock = Stopwatch.StartNew();

            foreach (string path in files)
            {
                if (!File.Exists(path))
                {
                    Console.WriteLine($"    - {Path.GetFileName(path),-12} MISSING - not on disk");
                    ok = false;
                    continue;
                }

                int index = -1;
                for (int i = 0; set != null && i < set.Count && index < 0; i++)
                    if (string.Equals(set.Levels[i].File, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) index = i;

                LevelSetEntry entry = index >= 0 ? set.Levels[index] : null;

                row(new Subject(entry != null ? (index + 1).ToString(CultureInfo.InvariantCulture) : "-", entry?.Name ?? Path.GetFileNameWithoutExtension(path),
                    Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(path))), path,
                    pressure?.Shots ?? entry?.Shots ?? int.MaxValue, pressure?.CeilingStep ?? entry?.CeilingStep ?? 0));
            }

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"    played in {clock.Elapsed.TotalMinutes:0.0} min"));

            return ok;
        }

        internal static void PrintLegend(int deals)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;

            Console.WriteLine($"=== play probe (#1264): each level played {deals} deals in the real simulation by the sag probe's player ===");
            Console.WriteLine("    grp     = same-colour groups among the matchable balls: what the shots follow (#1274), about 4 + 0.6 a group");
            Console.WriteLine("    shots   = shots to a clear over the deals that cleared: median [cheapest-dearest]; x = dearest over cheapest");
            Console.WriteLine("    nowhere = rounds that released nothing because no landing in the aim band completed a group for their colour");
            Console.WriteLine("    hidden  = rounds that released nothing although such a landing stood in the band, behind another ball");
            Console.WriteLine("    top     = the largest single release as a share of the level, median deal");
            Console.WriteLine($"    line    = the closest the lowest ball came to the line; calls = shots a deal that brought it within {CLOSE_CALL.ToString("0.0", plain)} and went on");
            Console.WriteLine($"    swing   = the furthest one shot's aftermath swung what was left down; swings = such swings of {SWING_NOTABLE.ToString("0.0", plain)} or more a deal");
            Console.WriteLine("    haul    = the furthest a landing in the field's top level started from its glass socket, which hauls it up that far (#1352)");
            Console.WriteLine($"    tail    = shots spent on the level's last {(TAIL_SHARE * 100f).ToString("0", plain)} % of balls, median of the deals that cleared: the cleaning up at the end (#1389)");
            Console.WriteLine("    A model player, the casual one: where to look and what to have played, not a verdict. See PlayProbe.");
            Console.WriteLine($"  {"#",3} {"level",-12} {"block",-15} {"balls",5} {"col",3} {"grp",3}  {"clr",3} {"sag",3} {"out",3}  {"shots",5} {"[min-max]",9} {"x",4}  {"nowhere",7} {"hidden",6} {"top",4}  {"line",5} {"calls",5} {"swing",5} {"swings",6} {"haul",5} {"tail",5}  flags");
        }

        /// <summary>
        /// One level played <paramref name="deals"/> times under the pressures given, after the first <paramref name="from"/>
        /// deals, and its line of the table.
        /// </summary>
        internal static void PlayRow(Subject level, int deals, int from)
        {
            (string number, string name, string block, string path, int budget, int ceilingStep) = level;
            CultureInfo plain = CultureInfo.InvariantCulture;
            TextWriter console = Console.Out;

            //One thread a run: the simulation then repeats bit for bit (see SagProbe.Workers), so this table is the same
            //table on every run and a figure that moved after a change was moved by the change
            SagProbe.Workers = 1;

            Structure(path, out _, out int colours, out int groups);

            SagProbe.Run[] runs = new SagProbe.Run[deals];
            SagProbe.PlayLog[] logs = new SagProbe.PlayLog[deals];

            //BallsMap.Center prints its bounds on every load, three lines a deal: kept off the table
            Console.SetOut(TextWriter.Null);
            try
            {
                for (int deal = 0; deal < deals; deal++)
                {
                    logs[deal] = new SagProbe.PlayLog();
                    runs[deal] = SagProbe.PlayLogged(path, budget, ceilingStep, from + deal + 1, logs[deal]);
                }
            }
            finally
            {
                Console.SetOut(console);
            }

            int cleared = runs.Count(r => r.Outcome == SagProbe.Outcome.Cleared);
            int sagged = runs.Count(r => r.Outcome == SagProbe.Outcome.Sagged);
            int outOfShots = deals - cleared - sagged;

            int[] clears = runs.Where(r => r.Outcome == SagProbe.Outcome.Cleared).Select(r => r.Shots).OrderBy(s => s).ToArray();
            int totalShots = runs.Sum(r => r.Shots);

            float spread = clears.Length > 0 ? clears[^1] / (float)clears[0] : float.NaN;
            int nowhere = Percent(logs.Sum(l => l.NowhereToGo), totalShots);
            int hidden = Percent(logs.Sum(l => l.MatchHidden), totalShots);
            int top = (int)MathF.Round(Median(logs.Select(l => Percent(l.LargestRelease, l.InitialBalls)).ToArray()));

            float[] clearances = runs.Select(r => r.WorstClearance).Where(c => !float.IsNaN(c)).ToArray();
            float line = clearances.Length > 0 ? clearances.Min() : float.NaN;
            float calls = (float)logs.Average(l => l.CloseCalls);
            float swing = logs.Max(l => l.DeepestSwing);
            float swings = (float)logs.Average(l => l.Swings);

            List<string> flags = new();

            //The sag gate's own threshold, as a share: it names a level at SAG_RUNS_TO_REPORT of its five runs
            if (sagged * 5 >= SagProbe.SAG_RUNS_TO_REPORT * deals) flags.Add("LOSES");
            if (cleared == 0 && sagged * 5 < SagProbe.SAG_RUNS_TO_REPORT * deals) flags.Add("NEVER-CLEARS");
            if (spread >= LOTTERY_SPREAD) flags.Add("LOTTERY");
            if (nowhere >= NOWHERE_PERCENT) flags.Add("NOWHERE");
            if (top >= ONE_SHOT_PERCENT) flags.Add("ONE-SHOT");
            if (logs.All(l => l.CloseCalls == 0 && l.Swings == 0)) flags.Add("STILL");

            //Over the deals that cleared: one lost on the way never came to its end
            float tail = Median(logs.Where((_, deal) => runs[deal].Outcome == SagProbe.Outcome.Cleared)
                .Select(l => l.ShotsAfter(TAIL_SHARE)).ToArray());

            float haul = logs.SelectMany(l => l.GlassGaps).DefaultIfEmpty(0f).Max();
            if (haul >= HAUL_NOTABLE) flags.Add("HAUL");

            string shots = clears.Length > 0 ? Median(clears.Select(c => (float)c).ToArray()).ToString("0", plain) : "-";
            string range = clears.Length > 0 ? $"[{clears[0]}-{clears[^1]}]" : "-";

            Console.WriteLine(string.Create(plain,
                $"  {number,3} {name.Replace(' ', '_'),-12} {(block ?? "-").Replace(' ', '_'),-15} {logs[0].InitialBalls,5} {colours,3} {groups,3}"
                + $"  {cleared,3} {sagged,3} {outOfShots,3}  {shots,5} {range,9} {(float.IsNaN(spread) ? "-" : spread.ToString("0.0", plain)),4}"
                + $"  {nowhere,6}% {hidden,5}% {top,3}%  {(float.IsNaN(line) ? "-" : line.ToString("0.0", plain)),5} {calls,5:0.0} {swing,5:0.0} {swings,6:0.0} {haul,5:0.0} {(float.IsNaN(tail) ? "-" : tail.ToString("0.0", plain)),5}"
                + $"  {string.Join(' ', flags)}"));
        }

        /// <summary>
        /// The balls to clear, the distinct colours among the matchable ones, what the magazine deals from at the start, and the
        /// groups they hang in (<see cref="BallsMap.CountSameTypeGroups"/>).
        /// </summary>
        internal static void Structure(string path, out int balls, out int colours, out int groups)
        {
            BallsMap map = new(Level.Load(path).Map);
            HashSet<BallType> seen = new();

            foreach (StaticBall ball in map.GetStaticBallsArray())
                if (ball != null && BallKinds.Matchable(ball.Kind)) seen.Add(ball.Type);

            balls = map.GetRemovableBallsCount();
            colours = seen.Count;
            groups = map.CountSameTypeGroups();
        }

        internal static int Percent(int part, int whole) => whole <= 0 ? 0 : (int)MathF.Round(100f * part / whole);

        internal static float Median(float[] values)
        {
            if (values.Length == 0) return float.NaN;

            float[] sorted = values.OrderBy(v => v).ToArray();
            int middle = sorted.Length / 2;

            return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) * 0.5f;
        }

        private static float Median(int[] values) => Median(values.Select(v => (float)v).ToArray());
    }
}
