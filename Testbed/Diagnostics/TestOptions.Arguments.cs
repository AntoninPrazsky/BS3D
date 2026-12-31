using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Testbed.Diagnostics
{
    /// <summary>
    /// The reading half of <see cref="TestOptions"/>: the table of every argument the Testbed takes, the reader of a line
    /// over it, and what is said of an argument that is not exact (#1458). What each argument means is its property's own
    /// doc in <c>TestOptions.cs</c>.
    /// <para>
    /// <b>The table is the one place a name stands</b>: the reader walks it, the refusal takes its names and what each takes
    /// from it, and <c>alt=</c>'s dials are its rows marked <see cref="Argument.AsDial()"/>. An argument compared by hand would
    /// be one the refusal's names leave out, so <see cref="Parse"/> and <see cref="Read"/> name none, and
    /// <c>TestbedArgumentsTests</c> holds them and <c>Program</c> to that.
    /// </para>
    /// </summary>
    public sealed partial class TestOptions
    {
        /// <summary>One argument of a launch that is not exact: as it was written, and what is wrong with it.</summary>
        public readonly record struct Fault(string Argument, string Reason);

        /// <summary>
        /// Every argument of the line that is not exact, in the line's order. <c>Program</c> says them and starts nothing
        /// when there is one.
        /// </summary>
        public IReadOnlyList<Fault> Faults => _faults;

        private readonly List<Fault> _faults = new();

        #region The table

        /// <summary>
        /// Every argument the Testbed takes but the bare map path. A row is the name, what it takes in the words a refusal
        /// says them, and the setter, which answers whether the value was one; the ranges are the row's, so a value the
        /// program would clamp or drop is refused instead. <c>AsDial</c> marks what <c>alt=</c> may switch between two
        /// <c>[fps]</c> windows, <c>ForRun</c> a dial with no option of its own, which is kept as a pin
        /// (<see cref="LinePins"/>).
        /// <para>
        /// <b>Which arguments are dials is a decision about hysteresis</b>: a variant switch must leave nothing behind, or
        /// the window after it measures the transition rather than the variant. Every dial is either a plain assignment or a
        /// setter whose whole effect lands in the same frame. That is the program's half; the GPU's is the forty-odd frames
        /// of the variant before still queued for it at the switch, which every dial leaves behind alike and the Testbed's
        /// <c>MarkVariantSwitch</c> waits out (#1129). A dial needs its <c>case</c> in the Testbed's <c>ApplyPins</c>.
        /// </para>
        /// </summary>
        private static readonly Argument[] ARGUMENTS =
        {
            Flag("autoshoot", o => o.AutoShoot = true),
            Flag("aimcheck", o => o.AimCheck = true),
            Flag("aimshoot", o => { o.AimShoot = true; o.AimCheck = true; }),
            Flag("nocap", o => o.UncappedFps = true),
            //A ceiling over nocap: it presents immediately, so nothing quantizes the reading, and idles out the rest of the
            //period, which keeps a cheap scene from running the card flat out (see FpsCap)
            Whole("fpscap", 1, int.MaxValue, (o, v) => { o.FpsCap = v; o.UncappedFps = true; }),
            Flag("logfps", o => o.LogFrameRate = true),
            Flag("nopost", o => o.NoPostEffects = true)
                .AsDial(value => TryParseSwitch(value, out _) ? null : NotTaken(value, "nopost", SWITCH_TAKES)),
            FlagOrValue("nancheck", "a number of frames or plant, or nothing where nancheck stands alone", (o, v) =>
            {
                if (!NonFiniteCheck.TryParse(v, out int every, out bool plant)) return false;
                o.NanCheck = (every, plant);
                return true;
            }),
            Flag("nooverc", o => o.NoOvercast = true),
            Flag("noovercast", o => o.NoOvercast = true),
            //In a variant the list may come in several pins, split at its commas (ReadAlternation), so a pin alone may start by
            //taking a member out
            Layers<ArenaMembers>("arena", (o, v) => o.Arena = ParseArenaMembers(v))
                .AsDial(value => LayerDial.Unread<ArenaMembers>(value) == null ? null : NotTaken(value, "arena", LayersTake<ArenaMembers>())),
            Whole("capprobe", 0, 6, (o, v) => o.CapProbe = v).AsDial(),
            Flag("mirrorcheck", o => o.MirrorCheck = true),
            Flag("collidercheck", o => o.ColliderCheck = true),
            new Argument("alt", Kind.Value, "<dial>=<value>,<dial>=<value>;<dial>=<value>", (o, v) => o.ReadAlternation(v)),
            new Argument("switchmap", Kind.Value, "the path of a map or a level file", (o, v) => { o.SwitchMapPath = v; return WrongMap(v); }),
            Whole("sky", 1, SkyDome.Count, (o, v) => o.SkyNumber = (byte)v).AsDial(),
            Whole("ssaa", 1, 4, (o, v) => o.SupersampleFactor = v).AsDial(),
            Value("softness", "<Hz> or <Hz>:<damping>, both over 0", (o, v) =>
            {
                if (!TryParseSoftness(v, out (float, float) softness)) return false;
                o.Softness = softness;
                return true;
            }),
            //The counts a target can carry: the device rounds any other down without a word
            Value("msaa", "0, 2, 4 or 8", (o, v) =>
            {
                if (!TryParseWhole(v, out int samples) || samples is not (0 or 2 or 4 or 8)) return false;
                o.MsaaSamples = samples;
                return true;
            }).AsDial(),
            Number("rscale", 0.25f, 1f, (o, v) => o.RenderScale = v).AsDial(),
            Number("detail", 0f, 1f, (o, v) => o.SceneDetail = v).AsDial(),
            Switch("finemeshes", (o, v) => o.FineMeshes = v).AsDial(),
            Switch("fardetail").ForRun(),
            Switch("wear", (o, v) => o.Wear = v).AsDial(),
            Number("wearage", 0f, 1f, (o, v) => o.WearAge = v).AsDial(),
            Value("envorder", "auto, first or island", (o, v) =>
            {
                if (!TryParseEnvironmentOrder(v, out EnvironmentOrder order)) return false;
                o.EnvironmentOrder = order;
                return true;
            }).AsDial(),
            Value("skyorder", "auto, late or first", (o, v) =>
            {
                if (!TryParseSkyBehindScene(v, out bool? behind)) return false;
                o.SkyBehindScene = behind;
                return true;
            }).AsDial(),
            Value("skyres", "display or full", (o, v) =>
            {
                if (!TryParseSkyAtDisplayResolution(v, out bool atDisplay)) return false;
                o.SkyAtDisplayResolution = atDisplay;
                return true;
            }).AsDial(),
            Switch("bdres", (o, v) => o.BackdropsAtDisplayResolution = v).AsDial(),
            Switch("terraindepth", (o, v) => o.TerrainDepthFirst = v).AsDial(),
            Switch("leafdepth", (o, v) => o.LeafDepthFirst = v).AsDial(),
            Number("cityreflect", 0f, float.MaxValue, (o, v) => o.CityReflect = v).AsDial(),
            Number("cityreflectreach", 0f, float.MaxValue).ForRun(),
            Whole("cityreflectsteps", 1, CITY_REFLECT_MAX_STEPS).ForRun(),
            Number("shadow", 0f, 1f, (o, v) => o.ShadowScale = v).AsDial(),
            Value("shadowmap", $"0 for the scene's own size, or a whole number from {SHADOW_MAP_MIN} to {SHADOW_MAP_MAX}",
                (o, v) => TryParseShadowMap(v, out _)).ForRun(),
            Switch("ballshadow", (o, v) => o.BallShadowCasting = v).AsDial(),
            Switch("glassshadow", (o, v) => o.CeilingShadowCasting = v).AsDial(),
            Value("sunheight", "degrees from 1 to 89, or scene", (o, v) =>
            {
                if (!TryParseSunHeight(v, out float? height)) return false;
                o.SunHeight = height;
                return true;
            }).AsDial(),
            Value("sunbearing", "degrees from -360 to 360, or scene", (o, v) =>
            {
                if (!TryParseSunBearing(v, out float? bearing)) return false;
                o.SunBearing = bearing;
                return true;
            }).AsDial(),
            Switch("shafts", (o, v) => o.SunShafts = v).AsDial(),
            Value("exposure", "a number over 0", (o, v) =>
            {
                if (!TryParseNumber(v, out float exposure) || exposure <= 0f) return false;
                o.Exposure = exposure;
                return true;
            }).AsDial(),
            Value("scene", string.Join(", ", SceneCatalog.All.Select(scene => scene.ParseKey)), (o, v) =>
            {
                if (!SceneCatalog.TryParse(v, out _)) return false;
                o.Scene = v;
                return true;
            }).AsDial(),
            Whole("sceneseed", int.MinValue, int.MaxValue, (o, v) => o.SceneSeed = v),
            Number("clock", 0f, float.MaxValue, (o, v) => o.ClockOffset = v),
            Flag("clockstill", o => o.ClockStill = true),
            Value("weather", string.Join(", ", Enum.GetValues<WeatherPreset>().Select(WeatherLooks.NameOf)), (o, v) =>
            {
                if (WeatherLooks.TryParse(v) == null) return false;
                o.Weather = v;
                return true;
            }),
            Value("balls", string.Join(", ", Enum.GetValues<BallStyle>().Select(BallStyles.ToName)), (o, v) =>
            {
                if (!BallStyles.TryParse(v, out BallStyle style)) return false;
                o.Balls = style;
                return true;
            }).AsDial(),
            Value("colourcue", $"none, motif (each style its own set) or motif:1 to motif:{ColourCues.SET_COUNT}", (o, v) =>
            {
                if (!ColourCues.TryParse(v, out int cue)) return false;
                o.ColourCue = cue;
                return true;
            }).AsDial(),
            Whole("width", 1, TEXTURE_SIDE_MAX, (o, v) => o.WindowWidth = v),
            Whole("height", 1, TEXTURE_SIDE_MAX, (o, v) => o.WindowHeight = v),
            Value("campos", "<x>,<y>,<z>", (o, v) =>
            {
                if (!TryParseVec3(v, out Vector3 position)) return false;
                o.CamPos = position;
                return true;
            }),
            Value("camtarget", "<x>,<y>,<z>", (o, v) =>
            {
                if (!TryParseVec3(v, out Vector3 target)) return false;
                o.CamTarget = target;
                return true;
            }),
            //Bounded on both sides: a zero or a negative degenerates the projection matrix, and past about 170 the frame is a
            //fisheye with the near plane through the lens
            Number("fov", 1f, 170f, (o, v) => o.FreeFovDegrees = v),
            //The timeline's five accumulate rather than replace, so "at=" and "hold=" can be written once per entry or once per
            //list: a timeline is read and edited a line at a time, and an argument that silently replaced the previous one would
            //drop half a script without a word
            Entries("at", "<seconds>:<key>", (o, entry) => o.ReadTap(entry)),
            Entries("hold", "<key>:<from>:<to>, the key W, A, S or D", (o, entry) => o.ReadHold(entry) ? null : string.Empty),
            Entries("aim", "<seconds>:<elevation>:<traverse>, in degrees", (o, entry) => o.ReadAim(entry) ? null : string.Empty),
            Entries("drop", "<seconds>:<x>:<y>:<z> or <seconds>:<x>:<y>:<z>:<vx>:<vy>:<vz>", (o, entry) => o.ReadDrop(entry) ? null : string.Empty),
            Entries("rmb", "<from>:<to>", (o, entry) => o.ReadAdsHold(entry) ? null : string.Empty),
            //Both schedules are kept through ScreenshotWriter's own parse, the Game taking shot= too: one script hands the same
            //list to either executable. The writer drops an entry it cannot read, so each is asked about here first
            Schedule("shot", "seconds from 0 up, separated by commas", entry => TryParseNumber(entry, out float seconds) && seconds >= 0f,
                (o, v) => o.ShotSeconds = ScreenshotWriter.ParseSeconds(v)),
            Schedule("shotframe", "frame numbers from 1 up, separated by commas", entry => TryParseWhole(entry, out int frame) && frame >= 1,
                (o, v) => o.ShotFrames = ScreenshotWriter.ParseFrames(v)),
            Layers<VolcanoLayer>("volcano"),
            Layers<AuroraLayer>("aurora"),
            Layers<CavernLayer>("cavern"),
            Layers<MeadowLayer>("meadow"),
            Layers<MountainLayer>("mountain"),
            Layers<ForestLayer>("forest"),
            Layers<MarsLayer>("mars"),
            Layers<OutbackLayer>("outback"),
            Flag("checkargs", o => o.CheckArguments = true),
        };

        //The bound of the march's own loop, InstancedModel/CityReflection.fxh's CITY_REFLECT_MAX_STEPS
        private const int CITY_REFLECT_MAX_STEPS = 64;

        //What SceneRenderer clamps the sun's map to
        private const int SHADOW_MAP_MIN = 256, SHADOW_MAP_MAX = 8192;

        //The longest side of a Direct3D 11 texture, a back buffer's too: over it the device is not made at all
        private const int TEXTURE_SIDE_MAX = 16384;

        private const string SWITCH_TAKES = "1 or 0 (on, off, true and false are read too)";

        /// <summary>Every argument's name.</summary>
        public static IEnumerable<string> Names => ARGUMENTS.Select(argument => argument.Name);

        /// <summary>The names <c>alt=</c> may switch, every one of them a plain argument too.</summary>
        public static IEnumerable<string> Dials => ARGUMENTS.Where(argument => argument.IsDial).Select(argument => argument.Name);

        /// <summary>The dials with no option of their own: named on the line, each is a pin of the whole run (<see cref="LinePins"/>).</summary>
        public static IEnumerable<string> RunPins => ARGUMENTS.Where(argument => argument.IsRunPin).Select(argument => argument.Name);

        /// <summary>What an argument is written with.</summary>
        private enum Kind
        {
            /// <summary>The bare word.</summary>
            Flag,
            /// <summary><c>name=value</c>.</summary>
            Value,
            /// <summary>Either: the bare word stands for a value of its own.</summary>
            FlagOrValue,
        }

        /// <summary>One row of <see cref="ARGUMENTS"/>.</summary>
        private sealed class Argument
        {
            private readonly Kind _kind;
            private readonly string _takes;

            //Keeps a value on the options and answers null, or says why it is not one and has kept nothing worth keeping
            private readonly Func<TestOptions, string, string> _read;

            //What is wrong with a value inside alt=, where that is not what is wrong with it on the line: a flag's 1 or 0
            private Func<string, string> _wrongPin;

            public Argument(string name, Kind kind, string takes, Func<TestOptions, string, string> read)
            {
                Name = name;
                _kind = kind;
                _takes = takes;
                _read = read;
            }

            public string Name { get; }

            public bool IsDial { get; private set; }

            public bool IsRunPin { get; private set; }

            public Argument AsDial()
            {
                IsDial = true;
                return this;
            }

            /// <summary>
            /// A dial read otherwise inside <c>alt=</c> than on the line, <paramref name="wrongPin"/> answering null or the reason:
            /// a flag, which there takes a value, having no other way to be put back.
            /// </summary>
            public Argument AsDial(Func<string, string> wrongPin)
            {
                _wrongPin = wrongPin;
                return AsDial();
            }

            public Argument ForRun()
            {
                IsRunPin = true;
                return AsDial();
            }

            /// <summary>Reads this argument off the line: null, or what is wrong with it.</summary>
            /// <param name="value">What stands after the <c>=</c>, null where there is none.</param>
            public string Read(TestOptions options, string value)
            {
                if (_kind == Kind.Flag && value != null)
                    return $"{Name} takes no value" + (IsDial ? $" on the line; {Name}=<value> is for a variant of alt=" : string.Empty);

                if (value == null && _kind == Kind.Value || value != null && value.Trim().Length == 0)
                    return $"needs a value{(_kind == Kind.FlagOrValue ? " after its =" : string.Empty)}, {Name}=<value>: {_takes}";

                string wrong = _read(options, value ?? string.Empty);

                //The pin is kept as it was written, a later one of the same dial over an earlier, as every argument's value is
                if (wrong == null && IsRunPin)
                {
                    options._linePins.RemoveAll(pin => pin.Dial == Name);
                    options._linePins.Add(new Pin(Name, value.Trim()));
                }

                return wrong;
            }

            /// <summary>What is wrong with <paramref name="value"/> as a variant's pin of this dial, or null.</summary>
            public string WrongPin(string value)
            {
                if (_wrongPin != null) return _wrongPin(value);
                return value.Length == 0 ? $"{Name}= needs a value: {_takes}" : _read(new TestOptions(), value);
            }
        }

        private static string NotTaken(string value, string name, string takes) => $"'{value}' is not a value {name}= takes: {takes}";

        private static Argument Flag(string name, Action<TestOptions> set) =>
            new(name, Kind.Flag, null, (o, _) => { set(o); return null; });

        private static Argument FlagOrValue(string name, string takes, Func<TestOptions, string, bool> take) =>
            new(name, Kind.FlagOrValue, takes, (o, v) => take(o, v) ? null : NotTaken(v, name, takes));

        private static Argument Value(string name, string takes, Func<TestOptions, string, bool> take) =>
            new(name, Kind.Value, takes, (o, v) => take(o, v) ? null : NotTaken(v, name, takes));

        private static Argument Whole(string name, int min, int max, Action<TestOptions, int> set = null) =>
            Value(name, "a whole number" + Range(min == int.MinValue ? null : min, max == int.MaxValue ? null : max), (o, v) =>
            {
                if (!TryParseWhole(v, out int number) || number < min || number > max) return false;
                set?.Invoke(o, number);
                return true;
            });

        private static Argument Number(string name, float min, float max, Action<TestOptions, float> set = null) =>
            Value(name, "a number" + Range(min, max == float.MaxValue ? null : max), (o, v) =>
            {
                if (!TryParseNumber(v, out float number) || number < min || number > max) return false;
                set?.Invoke(o, number);
                return true;
            });

        private static string Range(float? min, float? max) => (min, max) switch
        {
            (null, null) => string.Empty,
            (_, null) => FormattableString.Invariant($" from {min} up"),
            _ => FormattableString.Invariant($" from {min} to {max}"),
        };

        private static Argument Switch(string name, Action<TestOptions, bool> set = null) => Value(name, SWITCH_TAKES, (o, v) =>
        {
            if (!TryParseSwitch(v, out bool on)) return false;
            set?.Invoke(o, on);
            return true;
        });

        //A scene's layers, a dial with no option of its own
        private static Argument Layers<T>(string name) where T : struct, Enum => Layers<T>(name, null).ForRun();

        private static Argument Layers<T>(string name, Action<TestOptions, string> set) where T : struct, Enum =>
            new(name, Kind.Value, LayersTake<T>(), (o, v) =>
            {
                if (LayerDial.Unread<T>(v) != null) return NotTaken(v, name, LayersTake<T>());
                if (StartsByRemoving(v)) return OutOfNothing(name, v);
                set?.Invoke(o, v);
                return null;
            });

        private static string LayersTake<T>() where T : struct, Enum =>
            "names added to an empty list from the left, a leading - taking one out again, separated by / (or, outside alt=, by ,), as all/-"
            + Enum.GetNames<T>()[1].ToLowerInvariant() + ": " + string.Join(", ", Enum.GetNames<T>().Select(layer => layer.ToLowerInvariant()));

        //"volcano=-plume" reads as everything but the plume and draws no volcano at all
        private static bool StartsByRemoving(string list) => list.TrimStart().StartsWith('-');

        private static string OutOfNothing(string name, string list) =>
            $"'{list}' starts by taking out of an empty list: write what it is taken out of first, {name}=all/{list.Trim()}";

        /// <summary>
        /// A list of entries, every one of which has to be read. <paramref name="read"/> answers null for a read entry, a reason
        /// of its own, or an empty one for the common "is not".
        /// </summary>
        private static Argument Entries(string name, string form, Func<TestOptions, string, string> read) =>
            new(name, Kind.Value, form, (o, v) =>
            {
                List<string> wrong = new();
                foreach (string entry in v.Split(','))
                    if (read(o, entry) is string reason)
                        wrong.Add(reason.Length > 0 ? reason : NotTaken(entry, name, form));
                return wrong.Count == 0 ? null : string.Join("; ", wrong);
            });

        private static Argument Schedule(string name, string takes, Func<string, bool> reads, Action<TestOptions, string> set) =>
            Value(name, takes, (o, v) =>
            {
                if (!v.Split(',').All(reads)) return false;
                set(o, v);
                return true;
            });

        #endregion

        #region Reading a line

        /// <summary>
        /// Reads the switches out of <c>argv</c>. Order does not matter, and a later argument of one name wins over an earlier
        /// one, so a script's own pins can be written over (the timeline's five add up). Whatever is not exact is in
        /// <see cref="Faults"/>, all of it at once: a name no argument has, a value its argument does not take, a flag given a
        /// value, an argument that needs one given none, a variant of <c>alt=</c> naming what is no dial or a value its dial does
        /// not take, a map that is no file or no map, and a second <c>alt=</c> or a second map, the first of which would be
        /// dropped whole.
        /// </summary>
        public static TestOptions Parse(string[] args)
        {
            TestOptions options = new();

            foreach (string arg in args)
                if (options.Read(arg) is string reason) options._faults.Add(new Fault(arg, reason));

            options.RefuseAWindowTooLargeToSupersample();
            options.Drops.Sort((a, b) => a.Time.CompareTo(b.Time));

            //Once the whole line is read, the line's pins standing before alt= or after it: every variant starts from them, its own
            //pin of the same dial winning inside its window
            for (int i = 0; i < options._alternation.Count; i++)
            {
                Variant variant = options._alternation[i];
                List<Pin> held = options._linePins.Where(pin => variant.Pins.All(own => own.Dial != pin.Dial)).ToList();
                options._alternation[i] = new Variant(variant.Spec, held.Concat(variant.Pins).ToList(), Describe(held));
            }

            return options;
        }

        /// <summary>
        /// The scene's target is the window times <c>ssaa=</c>, the line's or a variant's, and has a texture's longest side too: the
        /// one thing two arguments get wrong together, each being exact alone.
        /// </summary>
        private void RefuseAWindowTooLargeToSupersample()
        {
            //A variant's factor that is no factor is refused with its list
            int factor = _alternation.SelectMany(variant => variant.Pins).Where(pin => pin.Dial == "ssaa" && WrongPin(pin.Dial, pin.Value) == null)
                .Select(pin => TryParseWhole(pin.Value, out int pinned) ? pinned : 1).Append(SupersampleFactor).Max();

            foreach ((string name, int side) in new[] { ("width", WindowWidth), ("height", WindowHeight) })
                if (side * factor > TEXTURE_SIDE_MAX)
                    _faults.Add(new Fault($"{name}={side}", $"the scene's target would be {side * factor} long at ssaa={factor}"
                        + $"{(factor == new TestOptions().SupersampleFactor ? ", its default," : string.Empty)} and a texture's longest side is {TEXTURE_SIDE_MAX}"));
        }

        /// <summary>Pins in the spelling they were given in, for a log line.</summary>
        public static string Describe(IEnumerable<Pin> pins) => string.Join(" ", pins.Select(pin => $"{pin.Dial}={pin.Value}"));

        private string Read(string arg)
        {
            int equals = arg.IndexOf('=');
            string name = equals < 0 ? arg : arg.Substring(0, equals);

            if (Named(name) is Argument argument) return argument.Read(this, equals < 0 ? null : arg.Substring(equals + 1));

            //Only something that looks like a file is taken for the map (#574); a bare word beside the program is a mistyped switch
            if (!LooksLikeAPath(arg)) return Directory.Exists(arg) ? A_FOLDER : "no such argument" + Meant(name, ARGUMENTS);

            if (StartupMapPath != null) return $"a second map: the run opens on '{StartupMapPath}' (switchmap=<path> loads another over it)";

            StartupMapPath = arg;
            return WrongMap(arg);
        }

        private static Argument Named(string name) =>
            Array.Find(ARGUMENTS, argument => string.Equals(argument.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Whether a leftover argument names a file rather than a switch: it has a directory separator or an
        /// extension, and is not a <c>key=value</c> with a plain word for a key.
        /// </summary>
        private static bool LooksLikeAPath(string arg)
        {
            int equals = arg.IndexOf('=');
            if (equals > 0 && arg.Take(equals).All(char.IsLetterOrDigit)) return false;

            return arg.IndexOfAny(new[] { '\\', '/', '.' }) >= 0;
        }

        private const string A_FOLDER = "a folder, not a map or a level file";

        /// <summary>
        /// What is wrong with a map's path, or null: read whole here, as the Testbed will read it, because a map that is not there
        /// or is no map otherwise leaves the run on an empty field that measures and photographs like a finding.
        /// </summary>
        private static string WrongMap(string path)
        {
            if (Directory.Exists(path)) return A_FOLDER;
            if (!File.Exists(path)) return Path.IsPathRooted(path) ? "no such file" : $"no such file in '{Directory.GetCurrentDirectory()}'";

            try
            {
                BallsMap map = Level.IsLevelFile(path) ? new BallsMap(Level.Load(path).Map) : new BallsMap(path);

                //A JSON object of another kind reads as a map with nothing in it
                return map.Levels == 0 ? "not a map or a level: it has no layout of balls" : null;
            }
            catch (Exception ex)
            {
                return $"not a map or a level this build reads ({ex.Message})";
            }
        }

        /// <summary>"; did you mean ...?" where a name of <paramref name="among"/> is one edit away, or nothing.</summary>
        private static string Meant(string name, IEnumerable<Argument> among)
        {
            string near = among.Select(argument => argument.Name).FirstOrDefault(known => IsOneEdit(name.ToLowerInvariant(), known));
            return near == null ? string.Empty : $"; did you mean {near}?";
        }

        /// <summary>Whether one letter added, left out or changed, or two neighbours swapped, makes one word the other.</summary>
        private static bool IsOneEdit(string a, string b)
        {
            int head = 0;
            while (head < a.Length && head < b.Length && a[head] == b[head]) head++;

            int tail = 0;
            while (tail < a.Length - head && tail < b.Length - head && a[a.Length - 1 - tail] == b[b.Length - 1 - tail]) tail++;

            int left = a.Length - head - tail, right = b.Length - head - tail;
            return left <= 1 && right <= 1 || left == 2 && right == 2 && a[head] == b[head + 1] && a[head + 1] == b[head];
        }

        /// <summary>
        /// Splits <c>alt=</c> into variants on <c>;</c> and each variant into pins on <c>,</c>. A pin is
        /// <c>&lt;dial&gt;=&lt;value&gt;</c>, read by the dial's own row of the table, so a variant takes exactly what the line does.
        /// <para>
        /// <b>A token with no <c>=</c> is read as the old arena-only spelling</b> (<c>alt=all;none</c>,
        /// <c>alt=all/6;all/0</c>) and becomes <c>arena=</c> plus, past a <c>/</c>, <c>capprobe=</c>. That is
        /// not politeness towards old scripts: those two spellings are what `.claude/skills/benchmark` and
        /// every #151 sweep in `docs/agent-notes.md` are written in, and a reader reproducing a recorded
        /// measurement must not have to translate it first. There is no ambiguity to trade for it — a general
        /// pin always carries an <c>=</c> and an arena member list never can.
        /// </para>
        /// <para>
        /// A variant naming one dial twice is refused, the first of the two being lost; <c>arena=</c> alone joins its pins.
        /// </para>
        /// </summary>
        /// <returns>Null, or everything wrong with the list, each fault once.</returns>
        private string ReadAlternation(string spec)
        {
            if (_alternation.Count > 0) return "a second alt=: one run cycles one list, its variants separated by ;";

            List<string> wrong = new();

            void Add(List<Pin> pins, string dial, string value)
            {
                if (WrongPin(dial, value) is string reason) wrong.Add(reason);
                pins.Add(new Pin(dial, value));
            }

            foreach (string token in spec.Split(';'))
            {
                string one = token.Trim();
                List<Pin> pins = new();

                foreach (string part in one.Split(','))
                {
                    string pin = part.Trim();
                    int equals = pin.IndexOf('=');

                    if (pin.Length == 0) wrong.Add(one.Length == 0 ? "a variant is empty" : $"a pin of '{one}' is empty");
                    else if (equals >= 0) Add(pins, pin.Substring(0, equals).Trim().ToLowerInvariant(), pin.Substring(equals + 1).Trim());
                    else if (Named(pin) is Argument named)
                        wrong.Add(named.IsDial ? $"'{pin}' needs its value in a variant, {pin}=<value>" : WrongPin(pin.ToLowerInvariant(), string.Empty));
                    else
                    {
                        //The old arena spelling. The member list is comma-separated too, so it arrives here one member at a time and
                        //each becomes its own arena= pin, which is exactly right: ApplyPins puts them back together
                        int slash = pin.LastIndexOf('/');
                        string members = slash < 0 ? pin : pin.Substring(0, slash);

                        //Beside a pin with its = it is more likely the rest of that pin's list, cut off at a comma
                        if (one.Contains('=') && slash != 0 && LayerDial.Unread<ArenaMembers>(members) != null)
                        {
                            wrong.Add($"'{pin}' is no <dial>=<value> and no member of the arena; a , starts the variant's next pin, so a list inside one is separated by /");
                            continue;
                        }

                        if (slash != 0) Add(pins, "arena", members);
                        if (slash >= 0) Add(pins, "capprobe", pin.Substring(slash + 1));
                    }
                }

                string arena = string.Join("/", pins.Where(pin => pin.Dial == "arena").Select(pin => pin.Value));
                if (StartsByRemoving(arena)) wrong.Add(OutOfNothing("arena", arena));

                foreach (string twice in pins.Where(pin => pin.Dial != "arena").GroupBy(pin => pin.Dial).Where(same => same.Count() > 1).Select(same => same.Key))
                    wrong.Add($"'{one}' gives {twice}= twice");

                _alternation.Add(new Variant(one, pins, string.Empty));
            }

            return wrong.Count == 0 ? null : string.Join("; ", wrong.Distinct());
        }

        private static string WrongPin(string dial, string value)
        {
            Argument argument = Named(dial);

            if (argument is { IsDial: true }) return argument.WrongPin(value);

            //Refused on principle rather than for want of plumbing, and the one a reader will reach for: the overcast lerp carries
            //its position across the switch, so a variant that turned it off would still be sliding towards the dome's own ambient
            //through the window that followed
            if (dial is "nooverc" or "noovercast")
                return "the overcast lerp carries across a switch, so nooverc cannot be alternated honestly: pin it for the whole run instead";

            if (argument != null) return $"'{dial}' is no dial alt= switches: give it to the whole run, beside alt=";

            return $"'{dial}' is no dial alt= switches" + (Meant(dial, ARGUMENTS.Where(known => known.IsDial)) is { Length: > 0 } meant
                ? meant
                : ": they are " + string.Join(", ", Dials));
        }

        #endregion

        #region Values

        /// <summary>A number with a decimal point whatever the machine's language, and a finite one.</summary>
        private static bool TryParseNumber(string text, out float number) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && float.IsFinite(number);

        private static bool TryParseWhole(string text, out int number) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);

        /// <summary>A switch's value on the line and in a variant alike: <c>1</c>, <c>on</c> or <c>true</c>; <c>0</c>, <c>off</c> or <c>false</c>.</summary>
        public static bool TryParseSwitch(string text, out bool on)
        {
            string word = text.Trim().ToLowerInvariant();
            on = word is "1" or "on" or "true";
            return on || word is "0" or "off" or "false";
        }

        /// <summary><see cref="TryParseSwitch"/> for a value already read as one: a variant's pin.</summary>
        public static bool IsOn(string value) => TryParseSwitch(value, out bool on) && on;

        /// <summary>
        /// The arena's members in <see cref="LayerDial"/>'s grammar: names, each added or, with a leading '-', removed, left to
        /// right, so <c>arena=all,-glass</c> draws everything but the drain's glass and <c>arena=cap</c> only the stone top.
        /// Subtraction is the form the isolation actually wants (take ONE member out of an otherwise complete frame and measure
        /// again), which is why "all" is a name rather than the implied starting point.
        /// </summary>
        public static ArenaMembers ParseArenaMembers(string list) => LayerDial.Parse<ArenaMembers>(list);

        /// <summary><c>sunheight=</c>'s value: degrees over the horizon, 1 to 89, or <c>scene</c>, the scene's own (null).</summary>
        public static bool TryParseSunHeight(string text, out float? degrees) => TryParseDegreesOrScene(text, 1f, 89f, out degrees);

        /// <summary><c>sunbearing=</c>'s value: degrees from +Z towards +X, -360 to 360, or <c>scene</c>, the scene's own (null).</summary>
        public static bool TryParseSunBearing(string text, out float? degrees) => TryParseDegreesOrScene(text, -360f, 360f, out degrees);

        private static bool TryParseDegreesOrScene(string text, float min, float max, out float? degrees)
        {
            degrees = null;
            if (text.Equals("scene", StringComparison.OrdinalIgnoreCase)) return true;
            if (!TryParseNumber(text, out float parsed) || parsed < min || parsed > max) return false;

            degrees = parsed;
            return true;
        }

        /// <summary><c>shadowmap=</c>'s value: 0, the scene's own size, or the texels a side <c>SceneRenderer</c> would not clamp.</summary>
        public static bool TryParseShadowMap(string text, out int size) =>
            TryParseWhole(text, out size) && (size == 0 || size >= SHADOW_MAP_MIN && size <= SHADOW_MAP_MAX);

        //The volcano's layers (#540), the aurora's (#1027), the cavern's (#1029), the meadow's (#1028), the mountain's (#1035), the
        //forest's (#1099), Mars's and the outback's (#1102), in one grammar (LayerDial.Parse, in Prazsky.Core so the tests reach
        //it): names of the flags, each added or, with a leading '-', removed, left to right, separated by '/' as well as ','
        //so a list fits in one alternation pin, where ',' already separates pins: "alt=volcano=all;volcano=all/-plume".
        public static VolcanoLayer ParseVolcanoLayers(string list) => LayerDial.Parse<VolcanoLayer>(list);

        public static ForestLayer ParseForestLayers(string list) => LayerDial.Parse<ForestLayer>(list);

        public static AuroraLayer ParseAuroraLayers(string list) => LayerDial.Parse<AuroraLayer>(list);

        public static CavernLayer ParseCavernLayers(string list) => LayerDial.Parse<CavernLayer>(list);

        public static MeadowLayer ParseMeadowLayers(string list) => LayerDial.Parse<MeadowLayer>(list);

        public static MountainLayer ParseMountainLayers(string list) => LayerDial.Parse<MountainLayer>(list);

        public static MarsLayer ParseMarsLayers(string list) => LayerDial.Parse<MarsLayer>(list);

        public static OutbackLayer ParseOutbackLayers(string list) => LayerDial.Parse<OutbackLayer>(list);

        /// <summary><c>envorder=</c>'s value (<see cref="EnvironmentOrder"/>), <c>auto</c> being the scene's answer.</summary>
        public static bool TryParseEnvironmentOrder(string value, out EnvironmentOrder order)
        {
            string word = value.Trim().ToLowerInvariant();
            order = word switch
            {
                "first" => EnvironmentOrder.First,
                "island" => EnvironmentOrder.Island,
                _ => EnvironmentOrder.Auto
            };
            return order != EnvironmentOrder.Auto || word == "auto";
        }

        /// <summary><c>skyorder=</c>'s value: <c>first</c> pins the dome first (false), <c>late</c> behind the opaque scene (true);
        /// <c>auto</c> (null) is the target's answer.</summary>
        public static bool TryParseSkyBehindScene(string value, out bool? behind)
        {
            string word = value.Trim().ToLowerInvariant();
            behind = word switch
            {
                "first" => false,
                "late" => true,
                _ => null
            };
            return behind != null || word == "auto";
        }

        /// <summary><c>skyres=</c>'s value: <c>full</c> is the sky at every sample, <c>display</c> once a display pixel.</summary>
        public static bool TryParseSkyAtDisplayResolution(string value, out bool atDisplay)
        {
            string word = value.Trim().ToLowerInvariant();
            atDisplay = word == "display";
            return atDisplay || word == "full";
        }

        /// <summary>
        /// One entry of <c>at=</c>: <c>&lt;seconds&gt;:&lt;key&gt;</c>. The key is a <see cref="Keys"/> name (<c>F10</c>,
        /// <c>End</c>, <c>Space</c>, <c>D1</c>, <c>NumPad2</c>) read case-insensitively, which is the spelling the overlay's help
        /// and <c>screenshot.ps1</c>'s <c>-Keys</c> both already use, and one of <see cref="InputScript.TappableKeys"/>.
        /// </summary>
        /// <returns>Null, a reason, or an empty one where the entry is not an entry at all.</returns>
        private string ReadTap(string entry)
        {
            string[] parts = entry.Split(':');

            if (parts.Length != 2 || !TryParseNumber(parts[0], out float time) || time < 0f) return string.Empty;

            string name = parts[1].Trim();
            if (InputScript.ModalKeys.Any(modal => Is(modal, name)))
                return $"'{entry}' opens a modal dialog a script cannot dismiss";

            if (!InputScript.TappableKeys.Any(tappable => Is(tappable, name)))
                return $"'{entry}' names no key with an action: they are {string.Join(", ", InputScript.TappableKeys)}";

            ScriptTaps.Add(new InputScript.Tap(time, Enum.Parse<Keys>(name, ignoreCase: true)));
            return null;
        }

        private static bool Is(Keys key, string name) => string.Equals(key.ToString(), name, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// One entry of <c>hold=</c>: <c>&lt;key&gt;:&lt;from&gt;:&lt;to&gt;</c>. Only the four keys anything reads as held are
        /// taken (<see cref="InputScript.HoldableKeys"/>), and an interval that ends before it starts is not one: both would be a
        /// hold that does nothing, which is the one failure this facility exists to stop producing.
        /// </summary>
        private bool ReadHold(string entry)
        {
            string[] parts = entry.Split(':');

            if (parts.Length != 3 || !InputScript.HoldableKeys.Any(holdable => Is(holdable, parts[0].Trim()))
                || !TryParseInterval(parts[1], parts[2], out float from, out float to)) return false;

            ScriptHolds.Add(new InputScript.Hold(Enum.Parse<Keys>(parts[0], ignoreCase: true), from, to));
            return true;
        }

        /// <summary>
        /// One entry of <c>aim=</c>: <c>&lt;t&gt;:&lt;elevation&gt;:&lt;traverse&gt;</c> (#379). Colon-separated inside an entry
        /// like <c>hold=</c>'s, so the comma goes on meaning "next entry" throughout the timeline rather than meaning one thing in
        /// <c>at=</c> and another here.
        /// <para>
        /// The angles are <b>not</b> range-checked here: the clamps are the gun's own
        /// (<c>Cannon.MinElevation</c>/<c>ElevationLimit</c>/<c>MaxTraverse</c>), they depend on the level the
        /// run loaded, and <c>Cannon.AimTo</c> both applies and reports them. Refusing a pose here would be a
        /// second opinion about the gun's reach held by the thing that parses strings.
        /// </para>
        /// </summary>
        private bool ReadAim(string entry)
        {
            string[] parts = entry.Split(':');

            if (parts.Length != 3 || !TryParseNumber(parts[0], out float time) || time < 0f
                || !TryParseNumber(parts[1], out float elevation) || !TryParseNumber(parts[2], out float traverse)) return false;

            ScriptAims.Add(new InputScript.AimSet(time, elevation, traverse));
            return true;
        }

        /// <summary>One entry of <c>rmb=</c>: <c>&lt;from&gt;:&lt;to&gt;</c> (#379), an interval as <see cref="ReadHold"/>'s is.</summary>
        private bool ReadAdsHold(string entry)
        {
            string[] parts = entry.Split(':');
            if (parts.Length != 2 || !TryParseInterval(parts[0], parts[1], out float from, out float to)) return false;

            ScriptAdsHolds.Add(new InputScript.AdsHold(from, to));
            return true;
        }

        private static bool TryParseInterval(string first, string last, out float from, out float to)
        {
            to = 0f;
            return TryParseNumber(first, out from) && TryParseNumber(last, out to) && from >= 0f && to > from;
        }

        /// <summary>One entry of <c>drop=</c>: a time, a place and, or not, a velocity (see <see cref="Drops"/>).</summary>
        private bool ReadDrop(string entry)
        {
            string[] parts = entry.Split(':');
            if (parts.Length is not (4 or 7)) return false;

            float[] figures = new float[7];
            for (int i = 0; i < parts.Length; i++)
                if (!TryParseNumber(parts[i], out figures[i])) return false;
            if (figures[0] < 0f) return false;

            Drops.Add((figures[0], new Vector3(figures[1], figures[2], figures[3]), new Vector3(figures[4], figures[5], figures[6])));
            return true;
        }

        /// <summary><c>&lt;Hz&gt;[:&lt;damping&gt;]</c>, both positive; damping 0.3 when it is left out (see <see cref="Softness"/>).</summary>
        private static bool TryParseSoftness(string value, out (float Frequency, float Damping) softness)
        {
            softness = (0f, 0.3f);
            string[] parts = value.Split(':');

            return parts.Length <= 2
                && TryParseNumber(parts[0], out softness.Frequency) && softness.Frequency > 0f
                && (parts.Length == 1 || TryParseNumber(parts[1], out softness.Damping) && softness.Damping > 0f);
        }

        private static bool TryParseVec3(string text, out Vector3 result)
        {
            result = Vector3.Zero;
            string[] parts = text.Split(',');
            return parts.Length == 3
                && TryParseNumber(parts[0], out result.X) && TryParseNumber(parts[1], out result.Y) && TryParseNumber(parts[2], out result.Z);
        }

        #endregion
    }
}
