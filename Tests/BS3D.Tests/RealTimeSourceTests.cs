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
    /// cannot slow the world through it. A check is evidence only once its failing branch has been seen to fire (BestPractices
    /// section 10), so each rule is also run over the text the changes removed and over a factor under a new name.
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
            @"(?<![\w.])(?<!void )" + WORLD_CALLS + @"\((?!(?:elapsed|worldElapsed)[,)])", RegexOptions.Compiled);

        //The loss's seconds made anywhere, and the one way they may be made
        private static readonly Regex WorldElapsedMade = new(@"\bworldElapsed\s*=(?!=)", RegexOptions.Compiled);
        private const string THE_ONE_MAKING = "float worldElapsed = _lineLoss.Slowed(elapsed);";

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
        };

        /// <summary>Lines the making rule must refuse: the loss's seconds made from anything but the loss's beat.</summary>
        private static readonly string[] OtherMakings =
        {
            "float worldElapsed = _cinematic.Slowed(elapsed);",
            "worldElapsed = elapsed * _cutStaging.Speed;",
            "float worldElapsed = elapsed;",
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
        public void The_checks_fire_on_the_text_they_replaced()
        {
            foreach (string line in RemovedNames)
                Assert.True(ScaleByName.IsMatch(CodeOf(line)), $"the name rule passes a line it exists to refuse: '{line}'");

            foreach (string line in ScaledFeeds)
                Assert.True(WorldFedOtherThanElapsed.IsMatch(CodeOf(line)), $"the call rule passes a line it exists to refuse: '{line}'");

            foreach (string line in OtherMakings)
                Assert.True(WorldElapsedMade.IsMatch(line) && line.Trim() != THE_ONE_MAKING,
                    $"the making rule passes a line it exists to refuse: '{line}'");

            //And what they must let through: the feeds as they stand, the declaration, a comment naming the old scale
            Assert.DoesNotMatch(WorldFedOtherThanElapsed, "StepPhysics(elapsed);");
            Assert.DoesNotMatch(WorldFedOtherThanElapsed, "float blastJolt = _blasts.Update(elapsed, Game.Audio);");
            Assert.DoesNotMatch(WorldFedOtherThanElapsed, "private void StepPhysics(float elapsed)");
            Assert.DoesNotMatch(WorldFedOtherThanElapsed, "StepPhysics(worldElapsed);");
            Assert.DoesNotMatch(WorldElapsedMade, "if (worldElapsed == elapsed) return;");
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
