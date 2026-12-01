using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace BS3D
{
    /// <summary>One argument of a launch that is not exact: as it was written, and what is wrong with it.</summary>
    internal readonly record struct LaunchFault(string Argument, string Reason);

    /// <summary>
    /// A launch whose arguments are not exact starts nothing and says what is wrong (#1280, the owner's decision of
    /// 2026-12-01): the arguments are for testing, the owner's and the agents' alone, and are entered exactly, so one
    /// that is not exact is said, where it can be corrected. Until then an argument nothing took was a line in the log
    /// and the run went on without it, and a <c>levelfile=</c> that was not found played the session's fallback pyramid
    /// under another level's name, in a windowed program whose log nobody at the screen sees.
    /// <para>
    /// <b>Weighed and accepted: the message also tells a player.</b> A refusal that says "no such argument" of one
    /// spelling and "not a value width= takes" of another confirms which arguments exist and teaches their values by
    /// trial, and they include power-up charges, any level by number and a pinned deal. The owner raised it himself and
    /// decided for the messages: "the game is not played for prizes or money, it is not that serious", and the messages
    /// serve every later session that starts the game.
    /// </para>
    /// <para>
    /// The faults are gathered before a window opens (<c>Program.Start</c>): each is said in the log, and to a person in a
    /// message box; the exit code is <see cref="EXIT_CODE"/>, a usage error, as LevelGen's is.
    /// </para>
    /// <para>
    /// <b>A run nobody is at gets no message box</b>: it ends at once with its lines in the log, where a box nobody
    /// dismisses would hold a script to its timeout and stand on the owner's desktop. Such a run is told by its own line
    /// (<see cref="UNATTENDED_MARKS"/>: it photographs, films or measures itself, or was started without the focus), read
    /// as written and not as parsed, since the line is the thing in doubt; or by <see cref="UNATTENDED_VARIABLE"/> in
    /// its environment.
    /// </para>
    /// </summary>
    internal static class LaunchRefusal
    {
        /// <summary>The exit code of a refused launch: a usage error, apart from a crash's 1.</summary>
        internal const int EXIT_CODE = 2;

        /// <summary>Set (to anything but nothing) in the environment of a run nobody is at: its refusal is the log's alone.</summary>
        internal const string UNATTENDED_VARIABLE = "BS3D_UNATTENDED";

        internal const string CAPTION = "Bubble Shooter 3D was not started";

        /// <summary>
        /// What a person is told: each argument as it was written on a line of its own with its reason under it (a box
        /// breaks a long line where it likes, and a path is a long line), and what to do about them.
        /// </summary>
        internal static string Message(IReadOnlyList<LaunchFault> faults)
        {
            StringBuilder text = new();
            text.Append(faults.Count == 1 ? "A launch argument is not exact." : $"{faults.Count} launch arguments are not exact.");
            text.Append("\n\n");

            foreach (LaunchFault fault in faults)
                text.Append(fault.Argument).Append('\n').Append("        ").Append(fault.Reason).Append("\n\n");

            text.Append("Launch arguments are for testing and are taken exactly as written.\nNothing was started: correct ");
            text.Append(faults.Count == 1 ? "it" : "them").Append(" and start the game again.");
            return text.ToString();
        }

        //What marks a line as a run nobody is at: a frame saved on a clock (shot=), a capture (capture=), a measurement
        //(logfps), a start without the focus (nofocuspause) and the arguments' own check (checkargs). A name alone, or a
        //name and its "=": the value is not read
        private static readonly string[] UNATTENDED_MARKS = { "shot=", "capture=", "logfps", "nofocuspause", "checkargs" };

        /// <summary>
        /// Whether a launch is a run nobody is at: one of <see cref="UNATTENDED_MARKS"/> on its line as written, or
        /// <paramref name="variable"/> (the value of <see cref="UNATTENDED_VARIABLE"/>) not empty.
        /// </summary>
        internal static bool IsUnattended(IReadOnlyList<string> args, string variable)
        {
            if (!string.IsNullOrEmpty(variable)) return true;

            foreach (string arg in args)
                foreach (string mark in UNATTENDED_MARKS)
                    if (mark.EndsWith('=') ? arg.StartsWith(mark, StringComparison.OrdinalIgnoreCase)
                            : string.Equals(arg, mark, StringComparison.OrdinalIgnoreCase))
                        return true;

            return false;
        }

        /// <summary>
        /// Says the faults: a <c>[args] Refused</c> line each and a closing line in the log, and the message box for a
        /// person on Windows. Sets the exit code; the caller starts nothing.
        /// </summary>
        /// <param name="faults">What is not exact.</param>
        /// <param name="args">The launch's arguments as written, which say whether anybody is at this run.</param>
        internal static void Report(IReadOnlyList<LaunchFault> faults, IReadOnlyList<string> args)
        {
            bool unattended = IsUnattended(args, Environment.GetEnvironmentVariable(UNATTENDED_VARIABLE));

            foreach (LaunchFault fault in faults) Console.WriteLine($"[args] Refused '{fault.Argument}': {fault.Reason}");
            Console.WriteLine($"[args] Nothing was started: {faults.Count} launch argument(s) not exact, exit code {EXIT_CODE}"
                + (unattended ? " (a run nobody is at: no message box)" : string.Empty));

            Environment.ExitCode = EXIT_CODE;

            //A box only where there is one to show and somebody to read it. The other builds are started from a terminal,
            //which has just been told
            if (unattended || !OperatingSystem.IsWindows()) return;

            try
            {
                MessageBoxW(IntPtr.Zero, Message(faults), CAPTION, MB_OK | MB_ICONWARNING);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                //The log has it either way
                Console.WriteLine($"[args] The message box could not be shown: {ex.Message}");
            }
        }

        private const uint MB_OK = 0x0;
        private const uint MB_ICONWARNING = 0x30;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
    }
}
