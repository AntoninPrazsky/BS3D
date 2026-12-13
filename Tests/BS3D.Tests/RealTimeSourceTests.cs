using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// <b>The game runs in real time</b> (#1046, the owner's ruling: "the slowing makes no sense and players do not like it")
    /// <b>except through a line loss</b> (#1330, his later ruling: the loss is a breath, slowed like a crash seen through
    /// adrenaline). The drop cinematic gave up its slow motion in #877, and the Cut's hit-stop and slow fall went in #1046.
    /// <c>GameplayScreen</c> needs the graphics device and cannot be compiled into this project, so what is held is the source,
    /// three ways: no file of the Game names a world time scale by any name it has had; every call in the gameplay screen that
    /// moves the world is handed the frame's own <c>elapsed</c> or the loss's <c>worldElapsed</c> and nothing else, whatever a
    /// new factor would be called; and <c>worldElapsed</c> is made in one place, from the line loss's beat
    /// (<c>LineLossCinematic.Slowed</c>, whose own arithmetic <c>LineLossBeatTests</c> holds), so the drop cinematic and the Cut
    /// cannot slow the world through it. And in the frame itself, the frame's own seconds are never written to, every world call
    /// after the making is handed the loss's seconds, and the floor's net, which draws on the world's clock, is stamped on it
    /// (the review of #1330). A check is evidence only once its failing branch has been seen to fire (BestPractices
    /// section 10), so each rule is also run over the text the changes removed and over a factor under a new name.
    /// <para>
    /// <b>And the world stands still under the glance at the barrel</b> (#1358, the owner's later ruling): a hold, gated call by
    /// call as the held release is, never a time scale, so every rule above still holds; the glance's own test reads the gates.
    /// </para>
    /// </summary>
    public class RealTimeSourceTests
    {
        //A world time scale by any of the names it has had: the screen's choice, the cinematic's and the cut's own scales, the
        //hit-stop, the slow motion's timeline and length
        private static readonly Regex ScaleByName = new(
            @"\bWorldTimeScale\b|\bTimeScale\b|\bworldScale\b|HIT_STOP|SlowSeconds|_slowAge|SLOWMO|_slowMotion|slow-mo\b",
            RegexOptions.Compiled);

        //What moves the world: the step, the cut's glows and its shots, the blasts, the wormhole, the smears and the loss's sparks
        private const string WORLD_CALLS = @"(?:StepPhysics|StepCutShots|_blasts\.Update|_cutStaging\.StepWorld|_wormhole\.Update|_smears\.Update|_lineSparks\.Update)";

        //A call that moves the world handed anything but the frame's own seconds or the loss's as its first argument. Not a
        //declaration (`void StepPhysics(float elapsed)`), and only in the gameplay screen's files: the benchmark page steps a
        //world of its own
        private static readonly Regex WorldFedOtherThanElapsed = new(
            @"(?<![\w.])(?<!void )(?:this\.)?" + WORLD_CALLS + @"\((?!(?:elapsed|worldElapsed)[,)])", RegexOptions.Compiled);

        //The loss's seconds made anywhere, a compound assignment included, and the one way they may be made
        private static readonly Regex WorldElapsedMade = new(@"\bworldElapsed\s*(?:[-+*/%]|\?\?)?=(?!=)", RegexOptions.Compiled);
        private const string THE_ONE_MAKING = "float worldElapsed = _lineLoss.Slowed(elapsed);";

        //The frame's own seconds written to after they are read off the clock: a scale applied to `elapsed` itself would pass
        //every call rule above, the calls being handed `elapsed` by name
        private static readonly Regex ElapsedWritten = new(@"\belapsed\s*(?:[-+*/%]|\?\?)?=(?!=)", RegexOptions.Compiled);
        private const string THE_FRAMES_READING = "float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;";

        //The floor's net stamped on the wall's clock: its flare and its ending are read back against the clock it draws on,
        //which is the world's (#1330), so a wall stamp put the net's flare about two seconds out of place after a slowed beat
        private static readonly Regex NetOnTheWallClock = new(@"_laserGrid\.\w+\([^;]*\bWallClock\b", RegexOptions.Compiled);

        /// <summary>Lines the name rule must refuse: the text #877 and #1046 removed.</summary>
        private static readonly string[] RemovedNames =
        {
            //#1046: the screen's choice, the cut's scale, its hit-stop and its timeline
            "private float WorldTimeScale => _cinematic.Engaged ? 1f : _cutStaging.TimeScale;",
            "float worldScale = WorldTimeScale;",
            "public float TimeScale => _slowAge < 0f ? 1f : CutBeats.TimeScale(_slowAge, _size, _freed);",
            "public const float HIT_STOP_SCALE = 0.15f;",
            "if (_slowAge >= CutBeats.SlowSeconds(_size, _freed)) _slowAge = -1f;",
            //#877: the cinematic's own clock
            "public float TimeScale { get; private set; } = 1f;",
            "private const float SLOWMO_DELAY = 0.18f;",
            "_slowMotion = Lerp(random, 0.32f, 0.55f);",
            "tilt {4:F1}deg, slow-mo {5:F2}, {6}",
        };

        /// <summary>Lines the call rule must refuse: the #1046 feeds, and the same under names no list could guess.</summary>
        private static readonly string[] ScaledFeeds =
        {
            "StepPhysics(elapsed * worldScale);",
            "_blasts.Update(elapsed * worldScale, Game.Audio);",
            "_cutStaging.StepWorld(elapsed * worldScale);",
            "_wormhole.Update(elapsed * worldScale, Game.Audio);",
            "StepPhysics(elapsed * _cutStaging.Speed);",
            "float blastJolt = _blasts.Update(dt * slow, Game.Audio);",
            "StepPhysics(Slowed(elapsed));",
            //#1330's own name, scaled again or fed to the wrong call
            "StepPhysics(worldElapsed * 0.5f);",
            "_lineSparks.Update(_lineLoss.Slowed(elapsed));",
            "this.StepPhysics(elapsed * 0.5f);",
        };

        /// <summary>Lines the making rule must refuse: the loss's seconds made from anything but the loss's beat.</summary>
        private static readonly string[] OtherMakings =
        {
            "float worldElapsed = _cinematic.Slowed(elapsed);",
            "worldElapsed = elapsed * _cutStaging.Speed;",
            "float worldElapsed = elapsed;",
            "worldElapsed *= _cutStaging.Speed;",
            "worldElapsed += 0.01f;",
        };

        [Fact]
        public void No_file_of_the_Game_names_a_world_time_scale()
        {
            foreach ((string path, int line, string code) in CodeLines(GameSources()))
            {
                Match match = ScaleByName.Match(code);
                Assert.False(match.Success, $"{Path.GetFileName(path)}:{line} names a world time scale: '{match.Value}' in '{code.Trim()}'");
            }
        }

        [Fact]
        public void Every_call_that_moves_the_world_is_handed_the_frames_own_seconds()
        {
            string[] screen = GameSources().Where(path => Path.GetFileName(path).StartsWith("GameplayScreen", StringComparison.Ordinal)).ToArray();

            int calls = 0;
            System.Collections.Generic.HashSet<string> slowed = new();
            foreach ((string path, int line, string code) in CodeLines(screen))
            {
                Match match = WorldFedOtherThanElapsed.Match(code);
                Assert.False(match.Success, $"{Path.GetFileName(path)}:{line} feeds the world something else than elapsed: '{code.Trim()}'");
                calls += Regex.Matches(code, @"(?<![\w.])(?<!void )" + WORLD_CALLS + @"\((?:elapsed|worldElapsed)[,)]").Count;
                foreach (Match fed in Regex.Matches(code, @"(?<![\w.])(?<!void )(?<call>" + WORLD_CALLS + @")\(worldElapsed[,)]"))
                    slowed.Add(fed.Groups["call"].Value);
            }

            //The frame's seven feeds and the result page's four: a sweep that found none would pass by reading nothing
            Assert.True(calls >= 11, $"only {calls} calls that move the world were found in the gameplay screen");

            //And everything the loss shows slows with it (#1330): a part left on the frame's seconds runs at full speed through
            //a slowed world and gives the trick away
            string[] missing = new[] { "StepPhysics", "StepCutShots", "_blasts.Update", "_cutStaging.StepWorld", "_wormhole.Update",
                "_smears.Update", "_lineSparks.Update" }.Where(call => !slowed.Contains(call)).ToArray();
            Assert.True(missing.Length == 0, "Not fed the loss's seconds anywhere: " + string.Join(", ", missing));
        }

        [Fact]
        public void The_losss_seconds_are_made_once_and_from_the_loss_alone()
        {
            var made = CodeLines(GameSources()).Where(entry => WorldElapsedMade.IsMatch(entry.Code)).ToArray();
            Assert.True(made.Length == 1, $"worldElapsed is made {made.Length} times: "
                + string.Join("; ", made.Select(entry => $"{Path.GetFileName(entry.Path)}:{entry.Line} '{entry.Code.Trim()}'")));
            Assert.Equal(THE_ONE_MAKING, made[0].Code.Trim());
        }

        [Fact]
        public void The_frame_slows_only_through_the_loss_and_slows_everything_it_moves()
        {
            //The frame's own method (Update): from the frame's reading of the clock to the next member at the class's indent
            string screen = GameSources().Single(path => Path.GetFileName(path) == "GameplayScreen.cs");
            string[] lines = File.ReadAllLines(screen).Select(CodeOf).ToArray();
            int making = Array.FindIndex(lines, line => line.Trim() == THE_ONE_MAKING);
            Assert.True(making > 0, "the loss's seconds are not made in GameplayScreen.cs");
            int start = Array.FindLastIndex(lines, making, line => line.Trim() == THE_FRAMES_READING);
            Assert.True(start > 0, "the frame's reading of the clock is not above the loss's seconds");
            int end = Array.FindIndex(lines, making, line => Regex.IsMatch(line, @"^        (?:private|internal|public|protected)\b"));
            Assert.True(end > making, "the frame's method has no end");

            //The beat is stepped before its seconds are asked for, or every frame of it lags a frame behind
            int stepped = Array.FindIndex(lines, start, line => line.Trim() == "StepLineLoss(elapsed);");
            Assert.True(stepped > start && stepped < making, "StepLineLoss(elapsed) does not come before the loss's seconds are made");

            int fed = 0;
            for (int i = start + 1; i < end; i++)
            {
                Assert.False(ElapsedWritten.IsMatch(lines[i]), $"GameplayScreen.cs:{i + 1} writes the frame's own seconds: '{lines[i].Trim()}'");

                //After the making, every call that moves the world is handed the loss's seconds, not one call site of each
                if (i <= making) continue;
                foreach (Match call in Regex.Matches(lines[i], @"(?<![\w.])(?<!void )" + WORLD_CALLS + @"\((?<arg>\w+)"))
                {
                    Assert.True(call.Groups["arg"].Value == "worldElapsed", $"GameplayScreen.cs:{i + 1} moves the world on the frame's seconds: '{lines[i].Trim()}'");
                    fed++;
                }
            }

            Assert.True(fed >= 7, $"only {fed} calls that move the world were found in the frame after the loss's seconds are made");
        }

        /// <summary>
        /// <b>The glance at the barrel holds the world still</b> (#1358, the owner's later ruling): a hold, not a scale. In the
        /// frame, every call that moves the world after the loss's seconds are made stands inside a block gated on
        /// <c>!worldHeld</c>, <c>worldHeld</c> is the glance's own question asked once, and the net's clock stands with the world
        /// (<c>_slowedAway</c> takes the world's seconds under it). Run over a frame with one gate taken away, the rule refuses it.
        /// </summary>
        [Fact]
        public void The_glance_at_the_barrel_holds_every_call_that_moves_the_world()
        {
            string screen = GameSources().Single(path => Path.GetFileName(path) == "GameplayScreen.cs");
            string[] lines = File.ReadAllLines(screen).Select(CodeOf).ToArray();

            string[] ungated = UngatedWorldCalls(lines, out int gated);
            Assert.True(ungated.Length == 0, "Not held under the glance: " + string.Join(", ", ungated));
            Assert.Equal(7, gated);

            string code = string.Join("\n", lines);
            Assert.Matches(@"private bool WorldHeldByGlance => _barrelGlance\.Engaged && !_cinematic\.Engaged && !LevelDecided;", code);
            Assert.Single(Regex.Matches(code, @"\bbool worldHeld = WorldHeldByGlance;"));
            Assert.Matches(@"if \(worldHeld\) _slowedAway \+= worldElapsed;", code);
            Assert.Matches(@"CheckLevelLost\(_simulatedThisFrame, mayLose: !CameraTakeoverEngaged, heldStill: worldHeld\);", code);

            //And the line's cutting sound holds with the window under it, so the silence does not read as the cluster cut free
            string lost = Repository.Body(Repository.Code("Game", "Screens", "GameplayScreen.Rules.cs"), "private void CheckLevelLost(");
            Assert.Matches(@"if \(!mayLose\)\s*\{\s*if \(heldStill && _run\.LineWatch\.Cutting\)\s*HoldLineDanger\(_run\.LineWatch\.BelowLineSeconds / CLUSTER_BELOW_LINE_GRACE\);\s*return;", lost);

            //And the balls' motion smear, which is each body's held velocity over the shutter, stands still with them (review pass
            //25, #400): smeared off the last step alone, the frozen balls stayed blurred for the glance's first quarter second
            string motion = Repository.Code("Game", "Screens", "GameplayScreen.Motion.cs");
            Assert.Matches(@"private float BallShutterSeconds =>\s*!WorldHeldByGlance && ", motion);

            //Seen to fire: the step's gate taken away, and the sparks' block opened up
            string[] stepUngated = lines.Select(line => line.Replace("if (!_releasePending && !worldHeld)", "if (!_releasePending)")).ToArray();
            Assert.Contains("StepPhysics", UngatedWorldCalls(stepUngated, out _));

            int sparks = Array.FindIndex(lines, line => line.Trim().StartsWith("_lineSparks.Update(worldElapsed", StringComparison.Ordinal));
            string[] sparksLoose = lines.Take(sparks).Append("}").Concat(lines.Skip(sparks)).ToArray();
            Assert.Contains("_lineSparks.Update", UngatedWorldCalls(sparksLoose, out _));
        }

        /// <summary>
        /// The world calls in the frame after the loss's seconds are made that no enclosing <c>if</c> gates on <c>!worldHeld</c>;
        /// <paramref name="gated"/> counts the ones that are. A block's condition is the <c>if</c> on the line before its brace.
        /// </summary>
        private static string[] UngatedWorldCalls(string[] lines, out int gated)
        {
            int making = Array.FindIndex(lines, line => line.Trim() == THE_ONE_MAKING);
            int end = Array.FindIndex(lines, making, line => Regex.IsMatch(line, @"^        (?:private|internal|public|protected)\b"));
            System.Collections.Generic.List<string> ungated = new();
            System.Collections.Generic.Stack<bool> holds = new();
            gated = 0;

            for (int i = making + 1; i < end; i++)
            {
                string line = lines[i].Trim();
                if (line == "{") { holds.Push(i > 0 && lines[i - 1].Contains("!worldHeld", StringComparison.Ordinal)); continue; }
                if (line.StartsWith('}')) { if (holds.Count > 0) holds.Pop(); continue; }

                foreach (Match call in Regex.Matches(line, @"(?<![\w.])(?<!void )(?<call>" + WORLD_CALLS + @")\("))
                {
                    bool held = holds.Contains(true) || Regex.IsMatch(line, @"^if \([^)]*!worldHeld[^)]*\)");
                    if (held) gated++;
                    else ungated.Add(call.Groups["call"].Value);
                }
            }

            return ungated.ToArray();
        }

        [Fact]
        public void The_floors_net_is_stamped_on_the_worlds_clock()
        {
            int stamped = 0;
            foreach ((string path, int line, string code) in CodeLines(GameSources()))
            {
                Assert.False(NetOnTheWallClock.IsMatch(code), $"{Path.GetFileName(path)}:{line} stamps the net on the wall's clock: '{code.Trim()}'");
                if (Regex.IsMatch(code, @"_laserGrid\.\w+\([^;]*\bWorldClock\b")) stamped++;
            }

            //SetVisible, SetPreview, IntensityAt, Flare, NoticeLevelEnded and Draw: a sweep that found none would pass by reading nothing
            Assert.True(stamped >= 6, $"only {stamped} of the net's clocked calls were found");
        }

        [Fact]
        public void The_checks_fire_on_the_text_they_replaced()
        {
            foreach (string line in RemovedNames)
                Assert.True(ScaleByName.IsMatch(CodeOf(line)), $"the name rule passes a line it exists to refuse: '{line}'");

            foreach (string line in ScaledFeeds)
                Assert.True(WorldFedOtherThanElapsed.IsMatch(CodeOf(line)), $"the call rule passes a line it exists to refuse: '{line}'");

            foreach (string line in OtherMakings)
                Assert.True(WorldElapsedMade.IsMatch(line) && line.Trim() != THE_ONE_MAKING,
                    $"the making rule passes a line it exists to refuse: '{line}'");

            foreach (string line in new[] { "elapsed *= _cutStaging.Speed;", "elapsed = elapsed * 0.3f;", "elapsed -= _hitStop;" })
                Assert.True(ElapsedWritten.IsMatch(line), $"the frame's-seconds rule passes a line it exists to refuse: '{line}'");

            foreach (string line in new[] { "_laserGrid.NoticeLevelEnded(WallClock);", "_laserGrid.Flare(WallClock);", "_laserGrid.SetVisible(warn, WallClock);" })
                Assert.True(NetOnTheWallClock.IsMatch(line), $"the net's clock rule passes a line it exists to refuse: '{line}'");

            //And what they must let through: the feeds as they stand, the declaration, a comment naming the old scale
            Assert.DoesNotMatch(WorldFedOtherThanElapsed, "StepPhysics(elapsed);");
            Assert.DoesNotMatch(WorldFedOtherThanElapsed, "float blastJolt = _blasts.Update(elapsed, Game.Audio);");
            Assert.DoesNotMatch(WorldFedOtherThanElapsed, "private void StepPhysics(float elapsed)");
            Assert.DoesNotMatch(WorldFedOtherThanElapsed, "StepPhysics(worldElapsed);");
            Assert.DoesNotMatch(WorldElapsedMade, "if (worldElapsed == elapsed) return;");
            Assert.DoesNotMatch(ElapsedWritten, "if (elapsed == 0f) return;");
            Assert.DoesNotMatch(NetOnTheWallClock, "_laserGrid.Flare(WorldClock);");
            Assert.DoesNotMatch(ScaleByName, CodeOf("//the Cut's TimeScale went in #1046"));
        }

        private static string[] GameSources()
        {
            string game = Repository.Find("Game");
            string[] sources = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                    && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                .ToArray();

            //The files the scale lived in are among those read, or the sweep could pass by reading nothing
            Assert.Contains(sources, path => path.EndsWith("GameplayScreen.cs", StringComparison.Ordinal));
            Assert.Contains(sources, path => path.EndsWith("CutStaging.cs", StringComparison.Ordinal));
            Assert.Contains(sources, path => path.EndsWith("DropCinematic.cs", StringComparison.Ordinal));

            return sources;
        }

        private static System.Collections.Generic.IEnumerable<(string Path, int Line, string Code)> CodeLines(string[] paths)
        {
            foreach (string path in paths)
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++) yield return (path, i + 1, CodeOf(lines[i]));
            }
        }

        /// <summary>The line with its <c>//</c> comment cut off, and nothing of a <c>///</c> doc line: the rules are about code.</summary>
        private static string CodeOf(string line)
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            return comment < 0 ? line : line[..comment];
        }
    }
}
