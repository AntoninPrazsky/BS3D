using BS3D.Screens;
using Prazsky.BS3D.Physics;
using Prazsky.BS3D.Scoring;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

//What LaunchOptions names of the game's that needs a device and so is not compiled here: the parser, the session's test
//options and the attempt are the game's own sources.
namespace BS3D.Screens
{
    internal enum MenuGunMode { Normal, Off, Pass }
}

namespace BS3D
{
    internal static class BS3DGame
    {
        internal const byte SKY_DOME_COUNT = byte.MaxValue;
    }

    internal static class StartupScript
    {
        internal static bool IsNextLock(string lockName) => true;
    }
}

namespace BS3D.Tests
{
    /// <summary>
    /// Every launch word is said to change what is played or to leave the level as dealt (#1440), and a run under one of the
    /// first kind is kept off the online boards: the owner's rule that two players on one board have played the same level
    /// (#1427). Each word is parsed by the game's parser and its mark is read off the game's own attempt.
    /// <para>
    /// <b>A new word goes into one of the two lists below</b>, with a way of saying it. One that changes the deal, the gun, the
    /// physics, the rules, the clock or the level's content goes into the first, and into <c>PlayChangingWords</c>.
    /// </para>
    /// </summary>
    public class PlayChangingWordsTests
    {
        private static readonly (string Word, string Said)[] CHANGES_PLAY =
        [
            ("wildcard", "wildcard=3"),
            ("powerups", "powerups=bomb:2"),
            ("seed", "seed=5"),
            ("shotspeed", "shotspeed=80"),
            ("shotpush", "shotpush=0"),
            ("pushfeel", "pushfeel=3"),
            ("shotsleft", "shotsleft=3"),
            ("pressure", "pressure=20,5"),
            ("wind", "wind=1"),
            ("detonate", "detonate=3"),
            ("lineloss", "lineloss=5"),
            ("levelfile", "levelfile=Prototype.json"),
            ("nocolliders", "nocolliders"),
            ("fpscap", "fpscap=20"),
            ("capture", "capture=frames"),
        ];

        //What is drawn, heard, logged or filmed, where files go and which page opens; a player's own setting or button said
        //from the command line; and the scripted inputs, which are another hand on the same gun
        private static readonly (string Word, string Said)[] LEAVES_PLAY =
        [
            //The window, the device and what the frame costs or shows
            ("fullscreen", "fullscreen"), ("windowed", "windowed"), ("width", "width=1280"), ("height", "height=720"),
            ("render", "render=720"), ("nocap", "nocap"), ("tenbit", "tenbit"), ("ramp", "ramp"), ("ssaa", "ssaa=2"),
            ("exposure", "exposure=1.2"), ("inches", "inches=2.8"), ("motionview", "motionview=1"), ("upscale", "upscale=soft"),
            ("rims", "rims=1"), ("fins", "fins=1"), ("finsall", "finsall"), ("finsless", "finsless=a"), ("ballflat", "ballflat"),
            ("quality", "quality=low"), ("potato", "potato"), ("desktop", "desktop"), ("warp", "warp"), ("d3ddebug", "d3ddebug"),
            ("nancheck", "nancheck"), ("gpumissing", "gpumissing=x"), ("maxdetail", "maxdetail"), ("nograin", "nograin"),
            ("scene", "scene=meadow"), ("sky", "sky=1"), ("sceneseed", "sceneseed=4"), ("balls", "balls=beach"),
            ("colourcue", "colourcue=off"), ("wearage", "wearage=1"), ("plainceiling", "plainceiling"), ("keytest", "keytest"),
            ("arrival", "arrival=0"), ("streak", "streak=5"), ("lasers", "lasers"),
            //Heard, said and logged
            ("mute", "mute"), ("nofps", "nofps"), ("logfps", "logfps"), ("logshots", "logshots"), ("logtilt", "logtilt"),
            ("loglens", "loglens"), ("checkargs", "checkargs"),
            //A player's own settings and buttons
            ("nodropcinematic", "nodropcinematic"), ("barrelglance", "barrelglance=off"), ("tutorial", "tutorial"),
            ("pad", "pad"), ("touch", "touch"), ("nosplash", "nosplash"), ("birthday", "birthday"), ("play", "play"),
            ("level", "level=3"), ("actions", "actions=1:restart"), ("continue", "continue"), ("tomenu", "tomenu=5"),
            ("nofocuspause", "nofocuspause"), ("linelosshold", "linelosshold=2"),
            //Where the files go and what leaves them
            ("userdata", "userdata=scratch"), ("nointernet", "nointernet"), ("links", "links=log"),
            //A page put up, with no play behind it
            ("result", "result"), ("lost", "lost"), ("blockdone", "blockdone"), ("campaigndone", "campaigndone"),
            ("finalemessage", "finalemessage=1"), ("stars", "stars=4"), ("nextlocked", "nextlocked=stars"),
            ("celebrate", "celebrate"), ("confetti", "confetti"), ("tour", "tour"), ("pick", "pick"),
            ("pickfocus", "pickfocus=3"), ("picktap", "picktap=3"), ("about", "about"), ("extras", "extras"),
            ("unfinished", "unfinished"), ("benchmark", "benchmark"), ("benchmarkplay", "benchmarkplay"), ("jukebox", "jukebox"),
            ("settings", "settings"), ("board", "board=1"), ("highscores", "highscores"), ("topplayers", "topplayers"),
            ("help", "help"), ("scenes", "scenes"), ("preview", "preview=1"), ("menugun", "menugun=off"),
            ("menuglass", "menuglass=off"), ("nickprompt", "nickprompt"), ("welcome", "welcome"), ("note", "note=1:ok"),
            ("quitconfirm", "quitconfirm"), ("menucursor", "menucursor=1"),
            //Photographs and film; the film itself is capture=, which keeps its run offline
            ("shot", "shot=1"), ("cutshot", "cutshot=1"), ("revealshot", "revealshot=1"), ("introshot", "introshot=1"),
            ("splashshot", "splashshot=1"), ("loadingshot", "loadingshot=1"), ("capturefps", "capturefps=30"),
            ("capturefrom", "capturefrom=1"), ("captureseconds", "captureseconds=1"), ("campos", "campos=1,2,3"),
            ("camtarget", "camtarget=1,2,3"), ("fov", "fov=60"), ("campath", "campath=path.json"), ("captureshake", "captureshake"),
            ("captureaim", "captureaim"), ("capturedemo", "capturedemo"), ("capturedemonocuts", "capturedemonocuts"),
            ("capturesize", "capturesize=1280x720"), ("capturehud", "capturehud"), ("capturehudawards", "capturehudawards"),
            ("capturesplash", "capturesplash"), ("captureaudio", "captureaudio"),
            //The scripted inputs
            ("sweep", "sweep=-10:10"), ("aim", "aim=1:20:0"), ("rmb", "rmb=1:2"), ("padrt", "padrt=1:2"),
            ("padpress", "padpress=1:1:a"), ("walk", "walk=1:2"), ("turn", "turn=1:2"), ("mbflip", "mbflip=2"),
            ("fire", "fire=1,2"), ("prism", "prism=1"), ("cut", "cut=1"), ("skiptakeover", "skiptakeover=1"),
        ];

        public static TheoryData<string> Changing => Sayings(CHANGES_PLAY);

        public static TheoryData<string> Leaving => Sayings(LEAVES_PLAY);

        private static TheoryData<string> Sayings((string Word, string Said)[] list)
        {
            TheoryData<string> data = new();
            foreach ((string _, string said) in list) data.Add(said);
            return data;
        }

        [Fact]
        public void Every_word_the_parser_knows_is_in_one_of_the_two_lists()
        {
            string[] listed = CHANGES_PLAY.Concat(LEAVES_PLAY).Select(entry => entry.Word).ToArray();

            Assert.Empty(LaunchOptions.Words.Except(listed));
            Assert.Empty(listed.Except(LaunchOptions.Words));
            Assert.Empty(listed.GroupBy(word => word).Where(group => group.Count() > 1).Select(group => group.Key));

            //A saying under a word that is not its own would hold nothing about that word
            Assert.All(CHANGES_PLAY.Concat(LEAVES_PLAY), entry => Assert.Equal(entry.Word, entry.Said.Split('=')[0]));
        }

        /// <summary>The scripted inputs are parsed by hand, so the list of their names is held to what is parsed.</summary>
        [Fact]
        public void Every_scripted_input_that_is_parsed_is_among_the_words()
        {
            string[] parsed = Regex.Matches(Repository.Code("Game", "ScriptedPlay.cs"), @"arg\.StartsWith\(""(\w+)=""")
                .Select(match => match.Groups[1].Value).ToArray();

            Assert.Equal(parsed.OrderBy(name => name), ScriptedPlay.Inputs.OrderBy(name => name));
        }

        [Theory]
        [MemberData(nameof(Changing))]
        public void A_word_that_changes_play_keeps_the_run_offline(string said)
        {
            Assert.True(Attempt(said).KeptOffline, $"'{said}' changes what is played and marks nothing");
        }

        [Theory]
        [MemberData(nameof(Leaving))]
        public void A_word_that_leaves_play_marks_nothing(string said)
        {
            LevelRun run = Attempt(said);
            Assert.False(run.KeptOffline, $"'{said}' is listed as leaving the level as dealt and marks: {run.NotAsDealt}");
        }

        [Theory]
        [InlineData("wind=0")]
        [InlineData("wildcard=0")]
        [InlineData("fpscap=40")]
        [InlineData("fpscap=144")]
        [InlineData("shotsleft=99")]
        public void A_value_that_is_the_level_as_dealt_marks_nothing(string said)
        {
            Assert.False(Attempt(said).KeptOffline);
        }

        /// <summary>The log names the words that did it, and a capture by its own word and not by the seed it pins.</summary>
        [Fact]
        public void The_mark_carries_the_words_that_set_it()
        {
            Assert.Equal("powerups=, shotspeed=", Attempt("powerups=bomb:1", "shotspeed=80").NotAsDealt);
            Assert.Equal("wind=, shotpush=", Attempt("shotpush=2", "wind=1").NotAsDealt);
            Assert.Equal("capture=", Attempt("capture=frames").NotAsDealt);
            Assert.Equal(string.Empty, Attempt("mute").NotAsDealt);
        }

        [Fact]
        public void The_benchmarks_play_is_marked_by_no_word()
        {
            //Some of them reach it (powerups=, nocolliders); it needs no mark, since nothing of it is recorded or sent
            foreach ((string _, string said) in CHANGES_PLAY)
                Assert.False(Attempt(benchmark: true, said).KeptOffline, said);
        }

        /// <summary>The attempt is marked before its start is counted, which is the first thing that would leave the machine.</summary>
        [Fact]
        public void The_game_marks_the_attempt_before_its_start_is_counted()
        {
            string session = Repository.Code("Game", "Screens", "GameplayScreen.Session.cs");
            int benchmark = session.IndexOf("_run.Benchmark = _benchmarkNext;", StringComparison.Ordinal);
            int marked = session.IndexOf("_run.MarkFromLaunch(_test);", StringComparison.Ordinal);
            int started = session.IndexOf("Game.Stats?.Started(", StringComparison.Ordinal);

            Assert.True(benchmark >= 0 && marked > benchmark && started > marked,
                "BuildLevel says whose the attempt is, marks it and only then counts its start");
            Assert.Contains("_run.OpenShort(_test.ShotsLeft);", session);
        }

        /// <summary>The rate under which <c>fpscap=</c> changes play is the step cap's: a frame of more than the cap less one.</summary>
        [Fact]
        public void The_frame_rate_that_loses_time_is_the_step_caps()
        {
            int cap = int.Parse(Regex.Match(Repository.Code("Game", "Screens", "GameplayScreen.cs"),
                @"PHYSICS_MAX_STEPS_PER_FRAME = (\d+);").Groups[1].Value, CultureInfo.InvariantCulture);

            Assert.Equal((int)MathF.Round(1f / ((cap - 1) * PhysicsWorld.FIXED_TIMESTEP)), PlayChangingWords.WORLD_KEEPS_TIME_FPS);
        }

        private static LevelRun Attempt(string said) => Attempt(benchmark: false, said);

        private static LevelRun Attempt(string first, string second) => Attempt(benchmark: false, first, second);

        /// <summary>An attempt at a level of thirty balls, marked as the game marks one launched with these words.</summary>
        private static LevelRun Attempt(bool benchmark, params string[] said)
        {
            LaunchOptions launch = LaunchOptions.Parse(said);
            Assert.Empty(launch.Faults);

            SessionTestOptions test = SessionTestOptions.From(launch);
            LevelRun run = new(0) { Benchmark = benchmark, Score = new ScoreKeeper(shotBudget: 30) };
            run.MarkFromLaunch(test);
            run.OpenShort(test.ShotsLeft);
            return run;
        }
    }
}
