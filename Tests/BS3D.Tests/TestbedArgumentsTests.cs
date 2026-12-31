using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Testbed.Diagnostics;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The Testbed's launch arguments (#1458): a line that is not exact starts nothing and everything wrong with it is said at
    /// once, every dial <c>alt=</c> switches is a plain argument too, and the names stand in one table the reader, the refusal,
    /// the alternation and the pins all take from. The line is read here by the Testbed's own code, linked in; what the window
    /// does with it is read as source.
    /// </summary>
    public class TestbedArgumentsTests
    {
        private static readonly string Map = Repository.Find("Testbed", "Maps", "Micro.json");
        private static readonly string Level = Repository.Find("Game", "Levels", "Heart.json");

        /// <summary>One exact spelling of every argument, its value off the default so that it is seen to land.</summary>
        private static readonly Dictionary<string, string> Exact = new()
        {
            ["autoshoot"] = null, ["aimcheck"] = null, ["aimshoot"] = null, ["nocap"] = null, ["fpscap"] = "150", ["logfps"] = null,
            ["nopost"] = null, ["nancheck"] = "3", ["nooverc"] = null, ["noovercast"] = null, ["arena"] = "all,-cap", ["capprobe"] = "6",
            ["mirrorcheck"] = null, ["collidercheck"] = null, ["alt"] = "ssaa=1;ssaa=2", ["switchmap"] = Map, ["sky"] = "3",
            ["ssaa"] = "4", ["softness"] = "3:0.2", ["msaa"] = "4", ["rscale"] = "0.5", ["detail"] = "0", ["finemeshes"] = "0",
            ["fardetail"] = "1", ["wear"] = "0", ["wearage"] = "0.9", ["envorder"] = "island", ["skyorder"] = "late", ["skyres"] = "full",
            ["bdres"] = "0", ["terraindepth"] = "0", ["leafdepth"] = "0", ["cityreflect"] = "0.5", ["cityreflectreach"] = "300",
            ["cityreflectsteps"] = "24", ["shadow"] = "0.5", ["shadowmap"] = "8192", ["ballshadow"] = "0", ["glassshadow"] = "0",
            ["sunheight"] = "30", ["sunbearing"] = "-120", ["shafts"] = "0", ["exposure"] = "1.4", ["scene"] = "meadow",
            ["sceneseed"] = "-7", ["clock"] = "95.5", ["clockstill"] = null, ["weather"] = "clear", ["balls"] = "chrome",
            ["colourcue"] = "none", ["width"] = "1920", ["height"] = "1080", ["campos"] = "1,2,3", ["camtarget"] = "0,-1.6,0",
            ["fov"] = "42.857", ["at"] = "2:F10,2.5:f12", ["hold"] = "W:2:4,a:2:4", ["aim"] = "3:22.1:-9.4", ["drop"] = "1:2:3:4,2:1:1:1:0:5:0",
            ["rmb"] = "2.5:4.5", ["shot"] = "2.5,9", ["shotframe"] = "120,240", ["volcano"] = "all/-plume", ["aurora"] = "none",
            ["cavern"] = "all", ["meadow"] = "all/-all", ["mountain"] = "all,-range", ["forest"] = "all/-ferns", ["mars"] = "all/-moons",
            ["outback"] = "all/-spinifex", ["checkargs"] = null,
        };

        private static string Written(string name, string value) => value == null ? name : $"{name}={value}";

        private static TestOptions.Fault[] Faults(params string[] line) => TestOptions.Parse(line).Faults.ToArray();

        private static string ReasonOf(string argument)
        {
            TestOptions.Fault fault = Assert.Single(Faults(argument));
            Assert.Equal(argument, fault.Argument);
            return fault.Reason;
        }

        [Fact]
        public void EveryArgumentOfTheTableIsReadAndNoOtherIs()
        {
            Assert.Equal(Exact.Keys.Order(), TestOptions.Names.Order());
            Assert.Equal(TestOptions.Names.Count(), TestOptions.Names.Distinct().Count());

            foreach ((string name, string value) in Exact)
            {
                Assert.Empty(Faults(Written(name, value)));
                Assert.Empty(Faults(Written(name.ToUpperInvariant(), value)));
            }

            Assert.Empty(Faults(Exact.Select(one => Written(one.Key, one.Value)).Append(Level).ToArray()));
        }

        /// <summary>
        /// The two ways an argument is read past the table: a figure of the options no row sets, and a line compared or cut by
        /// hand beside it. Either would be an argument the refusal calls unknown, or one that lands nowhere.
        /// </summary>
        [Fact]
        public void EveryOptionIsSetByARowOfTheTableAndNothingElseReadsTheLine()
        {
            Dictionary<string, string> unset = State(TestOptions.Parse(Array.Empty<string>()));
            HashSet<string> set = new();

            foreach (string argument in Exact.Select(one => Written(one.Key, one.Value)).Append(Map))
            {
                string[] moved = State(TestOptions.Parse(new[] { argument })).Where(one => one.Value != unset[one.Key]).Select(one => one.Key).ToArray();
                Assert.True(moved.Length > 0, $"'{argument}' is read and lands nowhere");
                set.UnionWith(moved);
            }

            //F11's, and no argument's
            Assert.Equal(unset.Keys.Except(new[] { nameof(TestOptions.Windowed), nameof(TestOptions.Faults) }).Order(), set.Order());

            foreach (string file in Directory.GetFiles(Path.GetDirectoryName(Repository.Find("Testbed", "Testbed.cs")), "*.cs")
                .Concat(Directory.GetFiles(Path.GetDirectoryName(Repository.Find("Testbed", "Diagnostics", "TestOptions.cs")), "*.cs")))
            {
                string code = Repository.WithoutComments(File.ReadAllText(file));
                Assert.DoesNotMatch(@"StartsWith\(""[a-z]+=|GetCommandLineArgs", code);
                if (Path.GetFileName(file) != "Program.cs") Assert.DoesNotMatch(@"\bstring\[\] args\b(?!\))", code);
            }
        }

        /// <summary>
        /// Where the line passes through, no name is compared by hand: such an argument would be taken and stand in no table, no
        /// refusal and no example. A bare lower-case word in quotes is what a comparison needs; a refusal's words have spaces.
        /// </summary>
        [Fact]
        public void WhatReadsTheLineNamesNoArgumentItself()
        {
            string reader = Repository.Code("Testbed", "Diagnostics", "TestOptions.Arguments.cs"), program = Repository.Code("Testbed", "Program.cs");

            foreach (string body in new[]
                     {
                         Repository.Body(reader, "TestOptions Parse(string[] args)"), Repository.Body(reader, "string Read(string arg)"),
                         Repository.Body(reader, "string Read(TestOptions options, string value)"),
                         Repository.Body(reader, "bool LooksLikeAPath("), Repository.Body(program, "void Main("),
                     })
                Assert.DoesNotMatch(@"""[A-Za-z]+=?""", body);

            //Program hands the line on whole and counts it, no more
            foreach (string known in new[] { "Main(string[] args)", "TestOptions.Parse(args)", "{args.Length}", "[args]" })
                program = program.Replace(known, string.Empty);
            Assert.DoesNotMatch(@"\bargs\b", program);
        }

        private static Dictionary<string, string> State(TestOptions options) => typeof(TestOptions)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.Name != nameof(TestOptions.Unattended))
            .ToDictionary(property => property.Name, property => property.GetValue(options) is not string and IEnumerable list
                ? string.Join("|", list.Cast<object>())
                : property.GetValue(options)?.ToString());

        [Theory]
        [InlineData("arean=all", "did you mean arena?")]
        [InlineData("camops=1,2,3", "did you mean campos?")]
        [InlineData("logfp", "did you mean logfps?")]
        [InlineData("shots=2", "did you mean shot?")]
        [InlineData("teleport=1", "no such argument")]
        [InlineData("fardetail", "needs a value")]
        [InlineData("shot=", "needs a value")]
        [InlineData("campos", "<x>,<y>,<z>")]
        [InlineData("logfps=1", "takes no value")]
        [InlineData("nopost=1", "for a variant of alt=")]
        [InlineData("sky=23", "a whole number from 1 to 22")]
        [InlineData("sky=0", "a whole number from 1 to 22")]
        [InlineData("ssaa=x", "a whole number from 1 to 4")]
        [InlineData("rscale=0,5", "a number from 0.25 to 1")]
        [InlineData("clock=NaN", "a number from 0 up")]
        [InlineData("wear=yes", "1 or 0")]
        [InlineData("scene=savana", "savanna")]
        [InlineData("weather=foggy", "overcast")]
        [InlineData("balls=marbel", "marble")]
        [InlineData("colourcue=shape", "motif")]
        [InlineData("shadowmap=100", "from 256 to 8192")]
        [InlineData("cityreflectsteps=65", "from 1 to 64")]
        [InlineData("volcano=all/-plum", "plume")]
        [InlineData("arena=all,-bowl", "glass")]
        [InlineData("envorder=last", "island")]
        [InlineData("skyorder=behind", "late")]
        [InlineData("skyres=half", "display")]
        [InlineData("sunheight=90", "1 to 89")]
        [InlineData("softness=0", "over 0")]
        [InlineData("exposure=0", "over 0")]
        [InlineData("fov=171", "from 1 to 170")]
        [InlineData("campos=1,2", "<x>,<y>,<z>")]
        [InlineData("nancheck=often", "plant")]
        [InlineData("nancheck=", "or nothing where nancheck stands alone")]
        [InlineData("msaa=0,", "0, 2, 4 or 8")]
        [InlineData("msaa=1", "0, 2, 4 or 8")]
        [InlineData("msaa=3", "0, 2, 4 or 8")]
        [InlineData("msaa=7", "0, 2, 4 or 8")]
        [InlineData("msaa=16", "0, 2, 4 or 8")]
        [InlineData("alt=msaa=2;msaa=3", "0, 2, 4 or 8")]
        [InlineData("width=16385", "from 1 to 16384")]
        [InlineData("height=100000", "from 1 to 16384")]
        [InlineData("volcano=-plume", "write what it is taken out of first, volcano=all/-plume")]
        [InlineData("arena=-glass", "arena=all/-glass")]
        [InlineData("alt=volcano=all;volcano=-plume", "volcano=all/-plume")]
        [InlineData("alt=all;-cap", "arena=all/-cap")]
        [InlineData("alt=volcano=all;volcano=all/-plume,-ash", "a list inside one is separated by /")]
        [InlineData("alt=volcano=all;volcano=all/-plume,-cap", "arena=all/-cap")]
        [InlineData("alt=logfps", "'logfps' is no dial alt= switches: give it to the whole run")]
        [InlineData("alt=fov;ssaa=1", "'fov' is no dial alt= switches: give it to the whole run")]
        [InlineData("alt=nooverc", "the overcast lerp carries across a switch")]
        [InlineData("alt=ssaa=1,shadow=0,ssaa=2", "gives ssaa= twice")]
        [InlineData("alt=all/6,none/0", "gives capprobe= twice")]
        [InlineData("at=2:F10,3:F2", "'3:F2' opens a modal dialog")]
        [InlineData("at=2:Q", "'2:Q' names no key with an action")]
        [InlineData("at=F10:2", "<seconds>:<key>")]
        [InlineData("hold=Q:1:2", "W, A, S or D")]
        [InlineData("hold=W:4:2", "<key>:<from>:<to>")]
        [InlineData("aim=3:22.1", "<seconds>:<elevation>:<traverse>")]
        [InlineData("rmb=4:2", "<from>:<to>")]
        [InlineData("drop=1:2:3", "<seconds>:<x>:<y>:<z>")]
        [InlineData("shot=2,x", "seconds from 0 up")]
        [InlineData("shotframe=0", "frame numbers from 1 up")]
        [InlineData("alt=", "needs a value")]
        [InlineData("alt=ssaa=1;", "a variant is empty")]
        [InlineData("alt=ssaa=1,;ssaa=2", "a pin of 'ssaa=1,' is empty")]
        [InlineData("alt=ssaa=1;ssaa=5", "a whole number from 1 to 4")]
        [InlineData("alt=nopost=2", "1 or 0")]
        [InlineData("alt=nooverc=1", "the overcast lerp carries across a switch")]
        [InlineData("alt=fov=40;fov=50", "'fov' is no dial alt= switches: give it to the whole run")]
        [InlineData("alt=shadwo=0;shadow=1", "did you mean shadow?")]
        [InlineData("alt=fardetail;fardetail=1", "'fardetail' needs its value in a variant")]
        [InlineData("alt=all;all,-bowl", "'-bowl' is not a value arena= takes")]
        [InlineData("alt=all/7", "from 0 to 6")]
        [InlineData("nosuch.json", "no such file in")]
        [InlineData("switchmap=nosuch.json", "no such file in")]
        public void AnArgumentThatIsNotExactIsRefusedWithWhatItTakes(string argument, string says) => Assert.Contains(says, ReasonOf(argument));

        [Fact]
        public void EveryFaultOfALineIsSaidAtOnceInItsOrder()
        {
            string[] line = { "scene=meadow", "ssaa=9", "logfps", "logfsp", "alt=ssaa=9;nooverc=1", Map, "checkargs" };

            Assert.Equal(new[] { "ssaa=9", "logfsp", "alt=ssaa=9;nooverc=1" }, Faults(line).Select(fault => fault.Argument));
            Assert.Contains("ssaa=", ReasonOf(line[4]));
            Assert.Contains("overcast", ReasonOf(line[4]));
        }

        /// <summary>The scene's target is the window times ssaa=, on the line or in a variant, and is a texture too.</summary>
        [Fact]
        public void AWindowTooLargeForItsSupersamplingIsRefused()
        {
            Assert.Empty(Faults("width=8192", "height=8192"));
            Assert.Empty(Faults("width=16384", "ssaa=1"));
            Assert.Contains("16386 long at ssaa=2, its default,", ReasonOf("width=8193"));
            Assert.Equal(new[] { "width=8193", "height=9000" }, Faults("width=8193", "height=9000").Select(fault => fault.Argument));
            Assert.Contains("20000 long at ssaa=4 ", Assert.Single(Faults("height=5000", "ssaa=1", "alt=ssaa=1;ssaa=4")).Reason);
            Assert.Equal("alt=ssaa=1;ssaa=99", Assert.Single(Faults("width=8192", "alt=ssaa=1;ssaa=99")).Argument);
        }

        /// <summary>A map is read whole before the launch: a level, a bare map, and what is neither.</summary>
        [Fact]
        public void AMapThatIsNoMapIsRefused()
        {
            string notes = Repository.Find("CLAUDE.md"), otherJson = Repository.Find("global.json");

            foreach (string prefix in new[] { "", "switchmap=" })
            {
                Assert.Empty(Faults(prefix + Map));
                Assert.Empty(Faults(prefix + Level));
                Assert.Contains("not a map or a level", ReasonOf(prefix + notes));
                Assert.Contains("not a map or a level", ReasonOf(prefix + otherJson));
                Assert.Contains("a folder, not a map", ReasonOf(prefix + Path.GetDirectoryName(Map)));
            }
        }

        /// <summary>
        /// A folder named by a bare word (<c>Maps</c>) is said as one, and not as a mistyped <c>mars</c>. The word is a folder of
        /// the directory the tests run in, the shaders' <c>Content</c> or any other without a dot.
        /// </summary>
        [Fact]
        public void AFolderNamedByABareWordIsSaidAsOne()
        {
            string folder = Directory.GetDirectories(Directory.GetCurrentDirectory()).Select(Path.GetFileName).First(name => !name.Contains('.'));
            Assert.Contains("a folder, not a map", ReasonOf(folder));
        }

        /// <summary>
        /// A second list or a second map would drop the first whole, without a word; any other argument may be written over, which
        /// is how a script's own pins are.
        /// </summary>
        [Fact]
        public void ASecondListAndASecondMapAreRefusedAndAnyOtherArgumentIsWrittenOver()
        {
            TestOptions options = TestOptions.Parse(new[] { "alt=shafts=0;shafts=1", Map, "ssaa=2", "alt=ssaa=1;ssaa=2", Level, "ssaa=4" });

            Assert.Equal(new[] { "alt=ssaa=1;ssaa=2", Level }, options.Faults.Select(fault => fault.Argument));
            Assert.Contains("a second alt=", options.Faults[0].Reason);
            Assert.Contains("a second map", options.Faults[1].Reason);
            Assert.Equal(4, options.SupersampleFactor);
        }

        /// <summary>
        /// Every dial of <c>alt=</c> is a plain argument as well, taking the same values, and has a case the Testbed applies it by;
        /// and the Testbed has a case for nothing else.
        /// </summary>
        [Fact]
        public void EveryDialIsAPlainArgumentAndOneTheTestbedApplies()
        {
            foreach (string dial in TestOptions.Dials)
            {
                string value = Exact[dial] ?? "1";
                TestOptions options = TestOptions.Parse(new[] { $"alt={dial}={value.Split(',')[0]}" });

                Assert.Empty(options.Faults);
                Assert.Equal(dial, Assert.Single(Assert.Single(options.Alternation).Pins).Dial);
            }

            string apply = Repository.Body(Repository.Code("Testbed", "Testbed.cs"), "void ApplyPins(");
            Assert.Equal(TestOptions.Dials.Order(), Regex.Matches(apply, @"case ""([a-z]+)"":").Select(match => match.Groups[1].Value).Order());
        }

        /// <summary>The dials the line keeps as pins are all those with no option of their own, applied with a cycle and without.</summary>
        [Fact]
        public void ADialWithNoOptionOfItsOwnIsPinnedForTheWholeRun()
        {
            Dictionary<string, string> unset = State(TestOptions.Parse(Array.Empty<string>()));

            foreach (string dial in TestOptions.Dials)
            {
                TestOptions options = TestOptions.Parse(new[] { Written(dial, Exact[dial]) });
                bool pinned = options.LinePins.Contains(new TestOptions.Pin(dial, Exact[dial]));

                Assert.Equal(TestOptions.RunPins.Contains(dial), pinned);
                Assert.Equal(!pinned, State(options).Any(one => one.Key != nameof(TestOptions.LinePins) && one.Value != unset[one.Key]));
                Assert.Empty(options.Alternation);
            }

            string load = Repository.Body(Repository.Code("Testbed", "Testbed.cs"), "void LoadContent(");
            Assert.True(load.IndexOf("ApplySkyLighting();", StringComparison.Ordinal) is int lit and >= 0
                && load.IndexOf("ApplyPins(_options.LinePins);", StringComparison.Ordinal) > lit, "The line's pins are not applied over the finished state");
        }

        /// <summary>The run of #1435: a dial named on the line and nowhere in alt=, which its [fps] lines have to carry.</summary>
        [Fact]
        public void EveryVariantStartsFromTheLinesPinsAndItsOwnWins()
        {
            foreach (string[] line in new[]
                     {
                         new[] { "fardetail=1", "shadowmap=4096", "alt=shafts=0;shafts=1;shadowmap=8192", "SHADOWMAP= 2048 " },
                         new[] { "alt=shafts=0;shafts=1;shadowmap=8192", "fardetail=1", "shadowmap=2048" },
                     })
            {
                IReadOnlyList<TestOptions.Variant> variants = TestOptions.Parse(line).Alternation;

                Assert.Equal(new[] { "fardetail=1 shadowmap=2048 shafts=0", "fardetail=1 shadowmap=2048 shafts=1", "fardetail=1 shadowmap=8192" },
                    variants.Select(variant => TestOptions.Describe(variant.Pins)));
                Assert.Equal(new[] { "fardetail=1 shadowmap=2048", "fardetail=1 shadowmap=2048", "fardetail=1" }, variants.Select(variant => variant.Held));
                Assert.Equal(new[] { "shafts=0", "shafts=1", "shadowmap=8192" }, variants.Select(variant => variant.Spec));
            }
        }

        /// <summary>
        /// Two cycles as the running Testbed goes through them: the run pin a variant moved comes back in the next window, one that
        /// stood where it was is not set again (a planting would pick its buckets anew for nothing), every other dial is set at
        /// each switch, and what the <c>[fps]</c> line says the window stands on is what does stand.
        /// </summary>
        [Fact]
        public void ALinesPinComesBackAfterAVariantMovedItAndIsNotSetAgainWhereItStood()
        {
            TestOptions options = TestOptions.Parse(new[] { "fardetail=1", "shadowmap=4096", "alt=shafts=0;shadowmap=8192;shafts=1" });
            TestOptions.StandingPins standing = new();
            Dictionary<string, string> drawn = new();
            List<string> applied = new();

            for (int window = 0; window < 6; window++)
            {
                int variant = window % options.Alternation.Count;
                List<TestOptions.Pin> apply = standing.ToApply(options.Alternation[variant].Pins);

                foreach (TestOptions.Pin pin in apply) drawn[pin.Dial] = pin.Value;
                applied.Add(TestOptions.Describe(apply));

                Assert.Equal("1", drawn["fardetail"]);
                Assert.Equal(variant == 1 ? "8192" : "4096", drawn["shadowmap"]);
                Assert.Equal(variant == 1 ? "fardetail=1" : "fardetail=1 shadowmap=4096", options.HeldIn(variant));
            }

            Assert.Equal(new[] { "fardetail=1 shadowmap=4096 shafts=0", "shadowmap=8192", "shadowmap=4096 shafts=1", "shafts=0", "shadowmap=8192", "shadowmap=4096 shafts=1" }, applied);
            Assert.Equal("fardetail=1 shadowmap=4096", TestOptions.Parse(new[] { "fardetail=1", "shadowmap=4096" }).HeldIn(0));

            Assert.Contains("in _standingPins.ToApply(pins))", Repository.Body(Repository.Code("Testbed", "Testbed.cs"), "void ApplyPins("));
            Assert.Contains("string pins = _options.HeldIn(_variant);", Repository.Body(Repository.Code("Testbed", "Testbed.Draw.cs"), "void LogFrameRate("));
        }

        /// <summary>Each dial with no option of its own sets the property it is for, and every dial's case reads the pin's value.</summary>
        [Fact]
        public void EveryRunPinSetsItsOwnProperty()
        {
            Dictionary<string, string> sets = new()
            {
                ["fardetail"] = "_sceneRenderer.FarDetail", ["shadowmap"] = "_sceneRenderer.ShadowMapSizeOverride",
                ["cityreflectreach"] = "_cityRenderer.CityReflectionReach", ["cityreflectsteps"] = "_cityRenderer.CityReflectionSteps",
                ["volcano"] = "_sceneRenderer.VolcanoLayers", ["aurora"] = "_sceneRenderer.AuroraLayers", ["cavern"] = "_sceneRenderer.CavernLayers",
                ["meadow"] = "_sceneRenderer.MeadowLayers", ["mountain"] = "_sceneRenderer.MountainLayers", ["forest"] = "_sceneRenderer.ForestLayers",
                ["mars"] = "_sceneRenderer.MarsLayers", ["outback"] = "_sceneRenderer.OutbackLayers",
            };
            Assert.Equal(sets.Keys.Order(), TestOptions.RunPins.Order());

            string apply = Repository.Body(Repository.Code("Testbed", "Testbed.cs"), "void ApplyPins(");

            foreach (string dial in TestOptions.Dials)
            {
                int from = apply.IndexOf($"case \"{dial}\":", StringComparison.Ordinal);
                string body = apply.Substring(from, apply.IndexOf("break;", from, StringComparison.Ordinal) - from);

                Assert.Contains("pin.Value", body);
                if (sets.TryGetValue(dial, out string property)) Assert.Contains($"{property} = ", body);
            }
        }

        /// <summary>The benchmark skill's reader takes "settled" and "variant" from the line's end, so the pins stand before both.</summary>
        [Fact]
        public void TheFpsLineNamesThePinsBeforeWhatItsReaderTakesFromTheEnd()
        {
            string line = Repository.Body(Repository.Code("Testbed", "Testbed.Draw.cs"), "void LogFrameRate(");
            int pins = line.IndexOf(", pins {pins}", StringComparison.Ordinal);

            Assert.True(pins >= 0 && pins < line.IndexOf(", settled after", StringComparison.Ordinal) && pins < line.IndexOf(", variant {", StringComparison.Ordinal));
        }

        [Fact]
        public void TheOldArenaSpellingIsReadAsItsPins()
        {
            TestOptions options = TestOptions.Parse(new[] { "alt=all/6;none/0;all,-cap;/3" });

            Assert.Empty(options.Faults);
            Assert.Equal(new[] { "arena=all capprobe=6", "arena=none capprobe=0", "arena=all arena=-cap", "capprobe=3" },
                options.Alternation.Select(variant => TestOptions.Describe(variant.Pins)));
        }

        /// <summary>The keys <c>at=</c> may tap are the control table's own, but those that open a dialog.</summary>
        [Fact]
        public void TheTappableKeysAreTheControlTables()
        {
            string table = Repository.Body(Repository.Code("Testbed", "Testbed.cs"), "_actions = new ButtonAction[]");
            string[] bound = Regex.Matches(table, @"new\(mgKeys\.(\w+)").Select(match => match.Groups[1].Value).ToArray();

            Assert.Equal(bound.Order(), InputScript.TappableKeys.Concat(InputScript.ModalKeys).Select(key => key.ToString()).Order());
        }

        /// <summary>The two ranges the table states for figures that are clamped or bounded elsewhere.</summary>
        [Fact]
        public void TheRangesAreThoseTheRendererAndTheShaderHold()
        {
            Assert.Contains("size = Math.Clamp(size, 256, 8192);", File.ReadAllText(Repository.CoreSource("SceneRenderer.cs")));
            Assert.Contains("#define CITY_REFLECT_MAX_STEPS 64",
                Repository.Text("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "InstancedModel", "CityReflection.fxh"));
        }

        /// <summary>The refusal comes before there is a window, with the Game's exit code and no box to answer.</summary>
        [Fact]
        public void ARefusedLaunchStartsNoWindow()
        {
            string program = Repository.Code("Testbed", "Program.cs");
            string refusal = Repository.Body(program, "if (options.Faults.Count > 0)"), check = Repository.Body(program, "if (options.CheckArguments)");

            Assert.Contains("const int REFUSED_EXIT_CODE = 2;", program);
            Assert.Contains("Environment.ExitCode = REFUSED_EXIT_CODE;", refusal);
            Assert.EndsWith("return;", refusal.TrimEnd('}').TrimEnd());
            Assert.EndsWith("return;", check.TrimEnd('}').TrimEnd());
            Assert.True(program.IndexOf(refusal, StringComparison.Ordinal) < program.IndexOf(check, StringComparison.Ordinal)
                && program.IndexOf(check, StringComparison.Ordinal) < program.IndexOf("new(options)", StringComparison.Ordinal));
            Assert.DoesNotContain("MessageBox", program);
        }
    }
}
