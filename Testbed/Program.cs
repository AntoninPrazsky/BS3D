using Prazsky.Core.Tools;
using System;
using Testbed.Diagnostics;

namespace Testbed
{
    public static class Program
    {
        //What a launch refused over its arguments exits with, the Game's own (LaunchRefusal.EXIT_CODE, #1280): the scripts
        //that drive either tell a refusal from a crash by it
        private const int REFUSED_EXIT_CODE = 2;

        [STAThread]
        private static void Main(string[] args)
        {
            //Two lines saying what this run IS, before anything else it prints (#372): the exe's own write
            //time and hash, and the compiled shaders beside it. A capture or a measurement filed with the log
            //then carries its own proof of which shader took it, which is the thing three rounds of
            //"measurement" once could not be asked and were wrong about.
            BuildStamp.Report();

            //Every switch and its spelling is TestOptions' (#73). The argument surface is a contract:
            //.claude/skills/verify and .claude/skills/screenshot drive this executable by those exact strings.
            TestOptions options = TestOptions.Parse(args);

            //A line that is not exact starts nothing (#1458): everything wrong with it is said at once, before there is a
            //window or a graphics device, and there is no message box, nobody being there to answer one
            if (options.Faults.Count > 0)
            {
                foreach (TestOptions.Fault fault in options.Faults)
                    Console.WriteLine($"[args] Refused '{fault.Argument}': {fault.Reason}");

                Console.WriteLine($"[args] Nothing was started: {options.Faults.Count} launch argument(s) not exact, exit code {REFUSED_EXIT_CODE}");
                Environment.ExitCode = REFUSED_EXIT_CODE;
                return;
            }

            if (options.CheckArguments)
            {
                Console.WriteLine($"[args] checkargs: every one of the {args.Length} argument(s) is exact; nothing was started");
                return;
            }

            using (Testbed game = new(options)) game.Run();
        }
    }
}
