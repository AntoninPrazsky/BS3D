using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using XVector3 = Microsoft.Xna.Framework.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// <b>A fixed run of shots through the Game's own contact handler, traced shot by shot</b> (#1316): the evidence a
    /// refactor of <c>BallContactEventHandler.ProcessContact</c> is compared by. The tests assert promises, and a refactor
    /// can move a behaviour no test names, so the same run is traced before and after and the two traces must be equal.
    /// <para>
    /// Each line is one shot: what it was, where it landed, what the landing reported (matched, orphaned and destroyed,
    /// the glass coloured and taken, the ice thawed, the bombs fired and their links), how many balls of each special
    /// kind still hang and a digest of the whole cluster afterwards, every cell's colour and kind and every body's
    /// position to a hundredth. Under it stand the lines the handler itself printed for that shot (<c>[shot] …</c>),
    /// which are behaviour too. A behaviour that moved shows in the shot that moved it and in every digest after.
    /// </para>
    /// <para>
    /// <b>It is deterministic because the world steps on one thread</b> (<see cref="HungLevel"/>'s <c>workerThreads</c>
    /// 1), which <see cref="The_same_run_twice_writes_the_same_trace"/> holds. The scenarios are shipped levels with
    /// the kinds a landing arms (rock, glass, bomb, zap, buckshot) and one with acid and ice laid into it, since no
    /// shipped level carries those. The rounds are ordinary balls, wildcards and cutters, fired as the Game fires them
    /// (the ghost's promise stamped on the shot, the lead on a moving cluster); every third is aimed at a special
    /// ball, and every seventh at the ceiling's glass with no ghost at all. Last, a small field filled to its walls,
    /// where every ring is full and each shot is refused (the handler's <c>Refuse</c>: the line, the push it still
    /// gives, and the bounce).
    /// </para>
    /// <para>
    /// The handler prints through <see cref="Console"/>, so the class runs alone (<see cref="ContactTraceCollection"/>)
    /// while the trace holds the console.
    /// </para>
    /// <para>
    /// <c>BS3D_CONTACT_TRACE=&lt;file&gt;</c> writes the whole run there, for a before and after: <c>fc</c> or
    /// <c>git diff --no-index</c> on the two files is the comparison. CI does not set it.
    /// </para>
    /// </summary>
    [Collection(ContactTraceCollection.Name)]
    public class ContactTraceTests(ITestOutputHelper output)
    {
        //What each scenario is, and the cells of a plain level that become acid and ice in the last one
        private static readonly (string Level, string Kinds)[] SCENARIOS =
        {
            ("Obsidian.json", "rock and bomb"),
            ("Rocket.json", "glass"),
            ("Fume.json", "zap"),
            ("Sandbags.json", "buckshot"),
            ("Amphora.json", "acid, ice, bombs and zaps laid in"),
        };

        private const int SHOTS = 18;

        //Every ACID_EVERY-th occupied cell of the last scenario becomes acid, every ICE_EVERY-th ice, and so on: all four
        //in one cluster, so one landing can arm several and the order the handler runs them in shows in the trace
        private const int ACID_EVERY = 17;
        private const int ICE_EVERY = 11;
        private const int BOMB_EVERY = 23;
        private const int ZAP_EVERY = 19;

        //The arranged scenario: ARRANGED_SITES landings on this level, each with the balls round its cell turned into one of
        //each of these kinds first. A shot lands on the cluster's surface, where few specials stand beside it, so the
        //scenarios above almost never arm two kinds with one landing; these do every time, and the order the handler
        //takes them in (the zap, the acid, the blast, #327 #328; the glass the match took, #1302) decides what they say.
        //Every odd site fires a colour no level uses, so the glass it colours completes nothing and is left for the blast
        private const string ARRANGED_LEVEL = "Amphora.json";
        private const int ARRANGED_SITES = 8;
        //The refusals: a FULL_SIDE-cube field filled to its walls, and REFUSED_SHOTS fired at it with no ghost to promise
        private const int FULL_SIDE = 4;
        private const int REFUSED_SHOTS = 4;

        private static readonly BallKind[] ARRANGED_KINDS = { BallKind.Bomb, BallKind.Transparent, BallKind.Zap, BallKind.Acid, BallKind.Frozen };

        /// <summary>The instrument's premise: one scenario played twice, in two worlds, traces the same.</summary>
        [Fact]
        public void The_same_run_twice_writes_the_same_trace()
        {
            string first = Trace(SCENARIOS[0], 8);
            string second = Trace(SCENARIOS[0], 8);

            output.WriteLine(first);
            Assert.Equal(first, second);
        }

        /// <summary>The whole run, written to <c>BS3D_CONTACT_TRACE</c> when it is set.</summary>
        [Fact]
        public void Report()
        {
            string path = Environment.GetEnvironmentVariable("BS3D_CONTACT_TRACE");
            if (string.IsNullOrEmpty(path))
            {
                output.WriteLine("BS3D_CONTACT_TRACE is not set: the trace is not written.");
                return;
            }

            StringBuilder trace = new();
            foreach (var scenario in SCENARIOS)
                trace.Append(Trace(scenario, SHOTS));
            trace.Append(TraceArranged(ARRANGED_LEVEL, ARRANGED_SITES));
            trace.Append(TraceRefused(REFUSED_SHOTS));

            File.WriteAllText(path, trace.ToString().Replace("\r\n", "\n"));
            output.WriteLine($"{SCENARIOS.Length} scenarios of {SHOTS} shots, {ARRANGED_SITES} arranged landings and {REFUSED_SHOTS} refusals, written to {path}");
        }

        private static string Trace((string Level, string Kinds) scenario, int shots) => WithConsole(printed =>
        {
            StringBuilder trace = new();
            trace.Append($"== {scenario.Level} ({scenario.Kinds})\n");

            BallsMap map = Plain(scenario.Level);
            if (scenario.Kinds.Contains("laid in")) LayIn(map);

            using ShotRig rig = Rig(map);

            for (int i = 0; i < shots; i++)
            {
                //The round: a wildcard every fifth from the third, a cutter every fifth from the fifth, else an ordinary ball
                BallKind kind = i % 5 == 2 ? BallKind.Wildcard : i % 5 == 4 ? BallKind.Cutter : BallKind.Normal;
                bool atCeiling = i % 7 == 6;
                if (atCeiling) kind = BallKind.Normal;

                if (!Aim(rig.Hung, i, special: i % 3 == 1, out XVector3 muzzle, out XVector3 target, out BallType colour))
                {
                    trace.Append($"#{i} nothing left to aim at\n");
                    break;
                }

                //Or up at a corner of the glass, past the cluster's side
                if (atCeiling)
                {
                    float half = CeilingPlate.FootprintFor(rig.Hung.Map.StageSizeX) / 2f - 0.25f;
                    float halfZ = CeilingPlate.FootprintFor(rig.Hung.Map.StageSizeZ) / 2f - 0.25f;
                    XVector3 corner = new(i % 2 == 0 ? half : -half, rig.Hung.Ceiling.Pose.Position.Y - CeilingPlate.THICKNESS / 2f,
                        i % 4 < 2 ? halfZ : -halfZ);
                    target = corner;
                    muzzle = new XVector3(corner.X * 3f, corner.Y - 24f, corner.Z * 3f);
                }

                ShotResult result = rig.Fire(muzzle, target, 0f, colour, kind, withoutGhost: atCeiling);
                AppendShot(trace, $"#{i} {(atCeiling ? "ceiling " : "")}{kind} {colour}", result, rig, printed);
            }

            return trace.ToString();
        });

        //Each site: where the i-th shot lands on the plain level, found in a world of its own, then the same shot at the same
        //level hung afresh with the balls round that cell turned into one of each ARRANGED_KINDS
        private static string TraceArranged(string level, int sites) => WithConsole(printed =>
        {
            StringBuilder trace = new();
            trace.Append($"== {level} (one of each kind arranged round the landing)\n");

            for (int i = 0; i < sites; i++)
            {
                XZLevel? landed;
                XVector3 muzzle, target;
                BallType colour;
                using (ShotRig dry = Rig(Plain(level)))
                {
                    if (!Aim(dry.Hung, i, special: false, out muzzle, out target, out colour)) break;
                    if (i % 2 == 1) colour = BallType.Type13;

                    landed = dry.Fire(muzzle, target, 0f, colour).Landed;
                }

                printed.GetStringBuilder().Clear();
                if (landed is not XZLevel cell)
                {
                    trace.Append($"#{i} did not land on the plain level\n");
                    continue;
                }

                BallsMap map = Plain(level);
                string arranged = Arrange(map, cell);

                using ShotRig rig = Rig(map);
                ShotResult result = rig.Fire(muzzle, target, 0f, colour);
                AppendShot(trace, $"#{i} round {Cell(cell)} [{arranged}] Normal {colour}", result, rig, printed);
            }

            return trace.ToString();
        });

        //Shots at a field with no free cell anywhere: every one is refused where it first meets a ball, pushes it once, and
        //bounces off to fly on until the rig gives up on it
        private static string TraceRefused(int shots) => WithConsole(printed =>
        {
            StringBuilder trace = new();
            trace.Append($"== a {FULL_SIDE}-cube field filled to its walls (every shot refused)\n");

            BallsMap map = new(FULL_SIDE, FULL_SIDE, FULL_SIDE);
            for (byte x = 0; x < FULL_SIDE; x++)
                for (byte z = 0; z < FULL_SIDE; z++)
                    for (byte level = 0; level < FULL_SIDE; level++)
                        map.PutBallAt(x, z, level, BallType.Type1);

            using ShotRig rig = Rig(map);

            for (int i = 0; i < shots; i++)
            {
                if (!Aim(rig.Hung, i, special: false, out XVector3 muzzle, out XVector3 target, out _)) break;

                ShotResult result = rig.Fire(muzzle, target, 0f, BallType.Type13, withoutGhost: true);
                AppendShot(trace, $"#{i} Normal {BallType.Type13}", result, rig, printed);
            }

            return trace.ToString();
        });

        private static BallsMap Plain(string level) => new(Level.Load(ShotRig.LevelPath(level)).Map);

        //The rig as the Game fires: one worker thread for the trace's sake, the ghost's promise and its lead (#1192)
        private static ShotRig Rig(BallsMap map) => new(new HungLevel(map, workerThreads: 1)) { StampsPromise = true, Leads = true };

        //The i-th shot from below and to the side, as the gun stands, walking round the cluster shot by shot
        private static bool Aim(HungLevel hung, int i, bool special, out XVector3 muzzle, out XVector3 target, out BallType colour)
        {
            muzzle = default;
            if (!Target(hung, i, special, out target, out colour)) return false;

            float angle = i * 0.9f;
            muzzle = Centre(hung) + new XVector3(30f * MathF.Cos(angle), -14f, 30f * MathF.Sin(angle));
            return true;
        }

        //The balls round the cell, one of each ARRANGED_KINDS in turn and the rest left as they were, before the level hangs;
        //what each became, for the trace
        private static string Arrange(BallsMap map, XZLevel cell)
        {
            StaticBall[,,] cells = map.GetStaticBallsArray();
            List<string> arranged = new();

            foreach (XZLevel at in BallsMap.GetNeighboringCells(cell, map.GetStaticBallsArraySize()))
            {
                StaticBall ball = cells[at.X, at.Z, at.Level];
                if (ball == null || arranged.Count == ARRANGED_KINDS.Length) continue;

                BallKind kind = ARRANGED_KINDS[arranged.Count];
                map.PutBallAt((byte)at.X, (byte)at.Z, (byte)at.Level, ball.Type, kind);
                arranged.Add($"{kind} {Cell(at)}");
            }

            return string.Join(", ", arranged);
        }

        //One shot's line: what it was, where it landed, what the landing reported, the special kinds still hanging and the
        //cluster's digest, and under it what the handler printed for it
        private static void AppendShot(StringBuilder trace, string label, ShotResult result, ShotRig rig, StringWriter printed)
        {
            trace.Append($"{label} -> {result.Outcome} {Cell(result.Landed)}");

            if (result.Landed != null && rig.LastLanding is BallLanding landing)
            {
                trace.Append($" as {landing.Type} M/O/D {landing.Released.Matched}/{landing.Released.Orphaned}/{landing.Released.Destroyed}");
                trace.Append($" glass {landing.Coloured}/{landing.ColouredReleased} thawed {landing.Thawed}");
                trace.Append($" fired {landing.Detonations?.Count ?? 0}");
                if (landing.Detonations is { Count: > 0 } fired)
                    trace.Append(" links " + string.Join(",", fired.Select(d => $"{d.Link}:{d.Destroyed}")));
            }

            trace.Append($" | {Kinds(rig.Hung)} | {Digest(rig.Hung)}\n");

            foreach (string line in printed.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries))
                trace.Append($"    {line}\n");
            printed.GetStringBuilder().Clear();
        }

        //The handler prints through the console: it is held for the body and given back whatever happens
        private static string WithConsole(Func<StringWriter, string> body)
        {
            TextWriter console = Console.Out;
            StringWriter printed = new() { NewLine = "\n" };
            Console.SetOut(printed);
            try
            {
                return body(printed);
            }
            finally
            {
                Console.SetOut(console);
            }
        }

        //Acid, ice, bombs and zaps into an ordinary level, at cells chosen by their order alone, so both runs lay the same
        private static void LayIn(BallsMap map)
        {
            StaticBall[,,] cells = map.GetStaticBallsArray();
            XZLevel size = map.GetStaticBallsArraySize();
            int n = 0;

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        StaticBall ball = cells[x, z, level];
                        if (ball == null) continue;

                        n++;
                        BallKind kind = n % ACID_EVERY == 0 ? BallKind.Acid : n % ICE_EVERY == 0 ? BallKind.Frozen
                            : n % BOMB_EVERY == 0 ? BallKind.Bomb : n % ZAP_EVERY == 0 ? BallKind.Zap : BallKind.Normal;
                        if (kind != BallKind.Normal) map.PutBallAt((byte)x, (byte)z, (byte)level, ball.Type, kind);
                    }
        }

        //The i-th shot's target: a standing ball picked by a stride through the cells in their order (the special ones alone
        //when asked and there are any), and the colour that ball wears when it can match, else the first matchable colour
        //in the field
        private static bool Target(HungLevel hung, int i, bool special, out XVector3 target, out BallType colour)
        {
            List<XZLevel> standing = new();
            List<XZLevel> specials = new();
            StaticBall[,,] cells = hung.Map.GetStaticBallsArray();
            XZLevel size = hung.Map.GetStaticBallsArraySize();
            BallType? anyMatchable = null;

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        if (cells[x, z, level] == null || hung.Balls[x, z, level] == null) continue;

                        standing.Add(new XZLevel(x, z, level));
                        if (cells[x, z, level].Kind != BallKind.Normal) specials.Add(new XZLevel(x, z, level));
                        if (anyMatchable == null && BallKinds.Matchable(cells[x, z, level].Kind)) anyMatchable = cells[x, z, level].Type;
                    }

            target = default;
            colour = BallType.Type1;
            if (standing.Count == 0) return false;

            List<XZLevel> from = special && specials.Count > 0 ? specials : standing;
            XZLevel at = from[(i * 7919 + 13) % from.Count];
            StaticBall aimed = cells[at.X, at.Z, at.Level];
            colour = BallKinds.Matchable(aimed.Kind) ? aimed.Type : anyMatchable ?? BallType.Type1;
            target = hung.Balls[at.X, at.Z, at.Level].BallReference.Pose.Position.ToXna();
            return true;
        }

        //How many balls of each special kind still hang, by the kind's number: what a zap, an acid or a coloured glass took
        private static string Kinds(HungLevel hung)
        {
            SortedDictionary<int, int> counts = new();
            foreach (StaticBall ball in hung.Map.GetStaticBallsArray())
                if (ball != null && ball.Kind != BallKind.Normal)
                    counts[(int)ball.Kind] = counts.GetValueOrDefault((int)ball.Kind) + 1;

            return counts.Count == 0 ? "kinds -" : "kinds " + string.Join(",", counts.Select(c => $"{c.Key}:{c.Value}"));
        }

        private static XVector3 Centre(HungLevel hung)
        {
            XVector3 sum = XVector3.Zero;
            int count = 0;
            foreach (PhysicsBall ball in hung.Balls)
            {
                if (ball == null) continue;

                sum += ball.BallReference.Pose.Position.ToXna();
                count++;
            }

            return count > 0 ? sum / count : XVector3.Zero;
        }

        //Every cell's colour and kind, and every standing body's position to a hundredth, as one short hash
        private static string Digest(HungLevel hung)
        {
            StringBuilder state = new();
            StaticBall[,,] cells = hung.Map.GetStaticBallsArray();
            XZLevel size = hung.Map.GetStaticBallsArraySize();
            int count = 0;

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        StaticBall ball = cells[x, z, level];
                        if (ball == null) continue;

                        count++;
                        state.Append($"{x},{z},{level}:{(int)ball.Type}/{(int)ball.Kind}");
                        PhysicsBall body = hung.Balls[x, z, level];
                        if (body != null)
                        {
                            System.Numerics.Vector3 p = body.BallReference.Pose.Position;
                            state.Append(string.Create(CultureInfo.InvariantCulture, $"@{p.X:F2},{p.Y:F2},{p.Z:F2}"));
                        }

                        state.Append(';');
                    }

            string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state.ToString())))[..12];
            return $"{count} balls {hash}";
        }

        private static string Cell(XZLevel? cell) => cell is XZLevel c ? $"{c.X},{c.Z},{c.Level}" : "-";
    }

    /// <summary>The trace holds the console while it runs, so it runs after every parallel test, alone: see
    /// <see cref="ContactTraceTests"/>.</summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class ContactTraceCollection
    {
        public const string Name = "Contact trace, alone";
    }
}
