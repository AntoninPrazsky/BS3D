using BS3D.Platform;
using BS3D.Screens;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.IO;

namespace BS3D
{
    public static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            LaunchOptions options = Start(args);
            if (options == null) return;

            //Anything the game throws out of its loop ends the run with a report rather than silently (#570):
            //a shipped build has no console, so without this a player's crash left nothing behind
            try
            {
                RunGame();
            }
            catch (Exception ex)
            {
                RunLog.Crash(ex, "the game loop threw");
                Environment.ExitCode = 1;
            }

            void RunGame()
            {
                using var game = new BS3DGame(options);
                game.Run();
            }
        }

        /// <summary>
        /// Everything a run does before the game object exists: the log, the <c>[build]</c> lines, the arguments, the
        /// renderer and the player's folder. Apart from <see cref="Main"/> because the Android build (#1048) has no
        /// <c>Main</c>: its activity calls this, then creates and runs the game itself, since there <c>Run</c> returns
        /// at once and the activity owns the game's life.
        /// </summary>
        /// <returns>The run's options, or null when the run ends here (the exit code says why).</returns>
        internal static LaunchOptions Start(string[] args)
        {
            //The run's first moment, which a phone's launch boost is counted from (#1336)
            PhoneTiers.MarkLaunch();

            //The run's log and its last-chance handlers (#570), before the first line is printed - see RunLog
            RunLog.Install();

            //Two lines saying what this run IS, before anything else it prints (#372) — the exe's own write
            //time and hash, and the compiled shaders beside it, so a shot or an [fps] reading filed with the
            //log carries its own proof of which shader produced it.
            BuildStamp.Report(typeof(Program).Assembly);

            //Every argument, in one object (#583): the table of spellings, kinds and the reasons each exists is
            //LaunchOptions', and it keeps what it did not take: the launch is refused over those below (#1280)
            LaunchOptions options = LaunchOptions.Parse(args);

            //"potato" (#808): the Pi's renderer for this run. Here, before the game object exists, because which
            //renderer a run is gets asked from its first line on (BS3DGame.PotatoPath) - and a fourth [build] line,
            //for the effects such a run draws with are not the ones the third line fingerprinted
            if (options.Potato && QualityLock.HoldAtPotato()) BuildStamp.ReportShaderOverlay(PotatoContent.OVERLAY);

            //"desktop" (#1059): the Android build's way off the Potato path, for the same reason and at the same moment
            if (options.Desktop && !options.Potato && QualityLock.LeavePotato())
                Console.WriteLine("[quality] desktop path: this run draws through the desktop's renderer and its OpenGL ES effects");

            //A GPU that cannot carry the desktop's renderer (#1064, a phone without float render targets) is held at Potato
            //whatever was chosen or named, and the run says what was missing
            if (!GpuCaps.DesktopPath(options.GpuMissing, out string gpuWhy) && QualityLock.HoldForDevice(gpuWhy))
                BuildStamp.ReportShaderOverlay(PotatoContent.OVERLAY);

            if (ScriptedPlay.Current != null) Console.WriteLine(ScriptedPlay.Current.Describe());

            if (!string.IsNullOrWhiteSpace(options.UserDataDirectory))
            {
                UserData.UseForTesting(options.UserDataDirectory);
                Console.WriteLine($"[userdata] Testing: this run keeps the player's files in '{UserData.Directory}', not in %LOCALAPPDATA%");
            }

            //A player who chose Potato on the Quality row (#808): the same renderer as the argument's, read from the file
            //here because the renderer is chosen before the game object exists, and only here because userdata= has to
            //have said where the file lives. The line outranks the file, as quality= outranks a stored tier, and a device held
            //at Potato above outranks both: ChooseAtPotato leaves that hold and its locked rows as they are (#1141)
            if (!options.Potato && !options.Desktop && options.Quality == null
                && GameSettings.ChoosesPotato(UserData.PathTo(GameSettings.DefaultFileName)) && QualityLock.ChooseAtPotato())
                BuildStamp.ReportShaderOverlay(PotatoContent.OVERLAY);

            //Only now, because the log lives in UserData.Directory and userdata= has to have had its say first
            RunLog.Open();

            //A launch whose arguments are not exact starts nothing (#1280): said in the log this run has just opened and,
            //to a person, on the screen, before a window is made
            List<LaunchFault> faults = InexactArguments(options);
            if (faults.Count > 0)
            {
                LaunchRefusal.Report(faults, args);
                return null;
            }

            //A capture whose arguments cannot be taken ends here, before a window opens and with the reason in the log (#946): one
            //that filmed the wrong lens for its whole length, or into a folder of an earlier take, would be found out an hour late
            if (options.CaptureDirectory != null)
            {
                try
                {
                    BS3D.Capture.CaptureRun.Create(options);
                }
                //NotSupportedException is Path.GetFullPath's answer to a colon past the drive (capture=C:\a:b)
                catch (Exception ex) when (ex is FormatException or ArgumentException or System.IO.IOException or UnauthorizedAccessException
                    or NotSupportedException)
                {
                    Console.WriteLine($"[capture] refused: {ex.Message}");
                    Environment.ExitCode = 2;
                    return null;
                }
            }

            //"checkargs": that was the whole run. After the capture's own check, or a line it refuses would be called exact
            if (options.CheckArguments)
            {
                Console.WriteLine($"[args] checkargs: every one of the {args.Length} argument(s) is exact; nothing was started");
                return null;
            }

            return options;
        }

        /// <summary>
        /// Everything about this launch's arguments that is not exact (#1280): what the parser did not take, a
        /// <c>level=</c> or <c>preview=</c> that names no level of the set, a <c>levelfile=</c> that is not found or is
        /// not a level this build reads, and a <c>pressure=</c> with no level file. The three that
        /// name a level used to be answered by playing something else: the first level, a random backdrop, the session's
        /// fallback pyramid.
        /// </summary>
        private static List<LaunchFault> InexactArguments(LaunchOptions options)
        {
            List<LaunchFault> faults = new(options.Faults);

            if (options.Level != null || options.Preview != null)
            {
                //The set the game itself is about to load, read here for its names alone. A set that cannot be read is
                //the game's own matter (it plays its built-in level and says so): nothing can be checked against it
                LevelSet set = null;
                try
                {
                    set = LevelSet.Load(Path.Combine(AppContext.BaseDirectory, BS3DGame.LEVELS_DIRECTORY, LevelSet.DefaultFileName));
                }
                catch (Exception)
                {
                }

                if (set != null)
                {
                    if (options.Level != null && StartupLevel.Find(set, options.Level) < 0)
                        faults.Add(new LaunchFault($"level={options.Level}", $"no level of that number or name in the set of {set.Count}"));

                    if (options.Preview != null && StartupLevel.Find(set, options.Preview) < 0)
                        faults.Add(new LaunchFault($"preview={options.Preview}", $"no level of that number or name in the set of {set.Count}"));
                }
            }

            if (!string.IsNullOrWhiteSpace(options.LevelFile))
            {
                string path = LevelFilePath.Resolve(options.LevelFile);

                if (!File.Exists(path))
                    faults.Add(new LaunchFault($"levelfile={options.LevelFile}", Path.IsPathRooted(options.LevelFile)
                        ? "no such file"
                        : $"no such file in '{Directory.GetCurrentDirectory()}' or in '{AppContext.BaseDirectory}'"));
                else
                {
                    //Read once here as the session will read it, so a file that is not a level is said now and not
                    //played as the fallback map
                    try
                    {
                        if (Level.IsLevelFile(path)) Level.Load(path);
                        else _ = new BallsMap(path);
                    }
                    catch (Exception ex)
                    {
                        faults.Add(new LaunchFault($"levelfile={options.LevelFile}", $"not a level this build reads ({ex.Message})"));
                    }
                }
            }

            //A pressure is a level file's (#1389): over a level of the set it would play that level as it is not
            if (options.Pressure != null && string.IsNullOrWhiteSpace(options.LevelFile))
                faults.Add(new LaunchFault("pressure=" + options.Pressure.Value.Shots + "," + options.Pressure.Value.CeilingStep,
                    "is the budget and the glass ceiling's step of a levelfile=, and none is given"));

            return faults;
        }
    }
}
