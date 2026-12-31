<#
.SYNOPSIS
    Runs BS3D.exe or Testbed.exe without taking the keyboard, waits for the frames its shot= asked for, ends it and
    copies the frames out.

.DESCRIPTION
    A capture an agent takes while the owner works at the desktop. A normal launch, or PowerShell's -WindowStyle
    Minimized, activates the new window, and whatever the owner types goes into the game. A minimized window wrote
    0-byte PNGs. So the program is started through CreateProcess with SW_SHOWNOACTIVATE, and on a desktop of its own
    that is never shown (CreateDesktop, the startup info's lpDesktop): it draws and saves its frames, but no window
    appears over the owner's work and nothing he types or clicks can reach it. Shown with SW_SHOWNOACTIVATE alone, a
    window came up on top of his, and a click that landed on it took his keyboard and mouse (the owner, 2026-12-10).
    A Testbed frame taken there was byte for byte the one taken in a shown window (1600x900, the meadow, post on).
    -Visible starts it on the owner's desktop as before. Its console is not shown, and its output goes to -StdOut's file,
    not here.

    Exit code 0 with every frame there, 1 without, and 2 when the launch was refused because its arguments are not exact:
    the program starts nothing then, and its [args] lines, which name each argument and why, are printed here.

    BS3D.exe is given `mute` and `windowed` unless its arguments name them (or `fullscreen`), or -Sound is passed: a
    Game run without them played its sound to the owner's speakers and opened over the whole panel.

    The game's shot= saves frames into Screenshots\ beside the exe. This waits until -Shots new PNGs are there whole,
    or -Timeout seconds pass, then ends the process. Whole is a file that opens and ends in the IEND chunk: the
    ScreenshotWriter encodes straight into the file, so a frame half written has a length and no trailer. The process
    is ended in a finally, so a run stopped by Ctrl+C or an error leaves no program behind. A shot lands 12 to 16 seconds into a Game run on the
    desktop (the scene's load varies), so a fixed sleep either wastes time or misses the frame. The frames are copied
    to -OutDir as <Tag>-1.png, <Tag>-2.png and so on, in the order they were written.

    The Game's shot= implies nofocuspause, so an unfocused run draws as a focused one does. A scripted Testbed run (any
    at=) does the same, and measures identically without the focus.

    What the arguments need:
      * userdata=<dir> on every Game run, or the run writes the player's own save and settings. A Settings.json there
        needs "format": "bs3d-settings", "version": 1 beside its keys, or the game rejects it.
      * levelfile= and userdata= paths with forward slashes when this is called from bash. A backslash before a
        bash variable ("...\\$name") stays literal.
      * a window that pops up under the owner's click can take a stray click: re-take an odd capture once before
        suspecting the code.

.PARAMETER Exe
    The program, a full path: Game\bin\net10.0-windows\BS3D.exe or Testbed\bin\net10.0-windows\Testbed.exe.

.PARAMETER Arguments
    Its command line, shot= included.

.PARAMETER Shots
    How many frames to wait for.

.PARAMETER Timeout
    The most seconds to wait before ending the program anyway.

.PARAMETER OutDir
    Where the frames are copied. Created if missing.

.PARAMETER Tag
    The copies' name before the number.

.PARAMETER StdOut
    A file the program's standard output and error go to, for a run whose lines are the point: a Testbed or Game
    `logfps` run, where every [fps] line is a reading. Without it the output is read here alone and dropped. With
    -Shots 1, a shot= late in the run and an at=...:Escape after it (the Testbed), the run measures, photographs and
    ends itself.

.PARAMETER Visible
    Start the program on the owner's desktop, shown but not activated, as this did before 2026-12-10. For a run
    somebody wants to watch.

.PARAMETER Sound
    Do not add `mute` to a BS3D.exe run.

.PARAMETER WorkingDirectory
    The folder the program is started from. The program's own folder when not given, which is where play-latest starts
    the Game; name another to start it as a shortcut or a script elsewhere would (a relative levelfile= is read against
    this folder first, #1278).

.EXAMPLE
    .\Tools\quiet-capture.ps1 -Exe C:/src/BS3D/Game/bin/net10.0-windows/BS3D.exe -OutDir C:/tmp/caps -Tag help1 `
        -Arguments 'nosplash windowed width=1600 height=900 preview=1 help=1 userdata=C:/tmp/ud shot=16'
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Arguments,
    [ValidateRange(1, 64)][int]$Shots = 1,
    [ValidateRange(5, 900)][int]$Timeout = 90,
    [Parameter(Mandatory)][string]$OutDir,
    [string]$Tag = 'shot',
    [string]$StdOut = '',
    [string]$WorkingDirectory = '',
    [switch]$Visible,
    [switch]$Sound
)

. "$PSScriptRoot\PathGuard.ps1"
. "$PSScriptRoot\RefusedLaunch.ps1"
Assert-SanePath -Name Exe -Value $Exe -Full
Assert-SanePath -Name OutDir -Value $OutDir -Full
if ($StdOut) { Assert-SanePath -Name StdOut -Value $StdOut -Full }

if (-not (Test-Path $Exe)) { throw "-Exe '$Exe' does not exist; build it first." }
New-Item -ItemType Directory -Force $OutDir | Out-Null

if (-not ('QuietCapture.Launcher4' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Runtime.InteropServices;
namespace QuietCapture
{
    public static class Launcher4
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct StartupInfo
        {
            public int cb; public string reserved, desktop, title;
            public int x, y, xSize, ySize, xChars, yChars, fillAttribute, flags;
            public short showWindow, reserved2;
            public IntPtr reserved3, stdInput, stdOutput, stdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInfo { public IntPtr process, thread; public int processId, threadId; }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string application, string commandLine, IntPtr processAttributes,
            IntPtr threadAttributes, bool inheritHandles, int creationFlags, IntPtr environment, string directory,
            ref StartupInfo startupInfo, out ProcessInfo processInfo);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetHandleInformation(IntPtr handle, int mask, int flags);

        private const int HANDLE_FLAG_INHERIT = 1;
        private static FileStream _output;

        private const int STARTF_USESHOWWINDOW = 0x1, STARTF_USESTDHANDLES = 0x100;
        private const short SW_SHOWNOACTIVATE = 4;
        private const int CREATE_NO_WINDOW = 0x08000000;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr devMode, int flags, uint access,
            IntPtr attributes);

        //The desktop the program draws on, never switched to: opened once and held until this process ends, so it
        //outlives the program it was made for
        private const string HIDDEN_DESKTOP = "bs3d-quiet";
        private const uint GENERIC_ALL = 0x10000000;
        private static IntPtr _desktop;

        //The process id, or minus the Win32 error. The application name is passed explicitly: without it
        //CreateProcess searches for the program and fails with error 3 on a path it would find this way
        //With stdOut, the file is the program's output and error, its handle made inheritable and handed over in the
        //startup info; kept open until CloseOutput, after the program has ended
        public static int Start(string exe, string arguments, string directory, string stdOut, bool hidden)
        {
            StartupInfo info = new StartupInfo();
            info.cb = Marshal.SizeOf(typeof(StartupInfo));
            if (hidden)
            {
                if (_desktop == IntPtr.Zero)
                    _desktop = CreateDesktop(HIDDEN_DESKTOP, IntPtr.Zero, IntPtr.Zero, 0, GENERIC_ALL, IntPtr.Zero);
                if (_desktop == IntPtr.Zero) return -Marshal.GetLastWin32Error();
                info.desktop = "winsta0\\" + HIDDEN_DESKTOP;
            }
            info.flags = STARTF_USESHOWWINDOW;
            info.showWindow = SW_SHOWNOACTIVATE;

            bool inherit = !string.IsNullOrEmpty(stdOut);
            if (inherit)
            {
                _output = new FileStream(stdOut, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                IntPtr handle = _output.SafeFileHandle.DangerousGetHandle();
                SetHandleInformation(handle, HANDLE_FLAG_INHERIT, HANDLE_FLAG_INHERIT);
                info.flags |= STARTF_USESTDHANDLES;
                info.stdOutput = handle;
                info.stdError = handle;
            }

            ProcessInfo process;
            if (!CreateProcess(exe, "\"" + exe + "\" " + arguments, IntPtr.Zero, IntPtr.Zero, inherit, CREATE_NO_WINDOW,
                IntPtr.Zero, directory, ref info, out process))
            {
                int error = Marshal.GetLastWin32Error();
                CloseOutput();
                return -error;
            }

            return process.processId;
        }

        public static void CloseOutput()
        {
            if (_output != null) _output.Dispose();
            _output = null;
        }
    }
}
"@
}

#Whether a PNG is written to its end: it opens (the writer holds it shut while it encodes) and its last 12 bytes are
#the IEND chunk, a zero length, the type and its fixed CRC
function Test-PngReady([string]$Path) {
    try {
        $bytes = [System.IO.File]::ReadAllBytes($Path)
        return $bytes.Length -ge 12 -and
            ([BitConverter]::ToString($bytes, $bytes.Length - 12, 12) -eq '00-00-00-00-49-45-4E-44-AE-42-60-82')
    } catch { return $false }
}

$directory = Split-Path $Exe
$screenshots = Join-Path $directory 'Screenshots'
$started = Get-Date
$startedFrom = if ($WorkingDirectory) { $WorkingDirectory } else { $directory }
#The Game's own switches for a run nobody watches, where its command line does not already say
if ((Split-Path $Exe -Leaf) -ieq 'BS3D.exe') {
    $named = " $Arguments "
    if (-not $Sound -and $named -notmatch '\s(mute|captureaudio)\s') { $Arguments += ' mute' }
    if ($named -notmatch '\s(windowed|fullscreen)\s') { $Arguments += ' windowed' }
}
$output = if ($StdOut) { $StdOut } else { [System.IO.Path]::GetTempFileName() }
$id = [QuietCapture.Launcher4]::Start($Exe, $Arguments, $startedFrom, $output, -not $Visible)
if ($id -le 0) { throw "CreateProcess failed with Win32 error $(-$id)." }

#The whole PNGs this run has written so far, oldest first
function Get-Frames {
    if (-not (Test-Path $screenshots)) { return @() }
    return @(Get-ChildItem $screenshots -Filter *.png |
        Where-Object { $_.LastWriteTime -gt $started -and (Test-PngReady $_.FullName) } | Sort-Object LastWriteTime)
}

$frames = @()
$endedByItself = $false
try {
    while (((Get-Date) - $started).TotalSeconds -lt $Timeout) {
        Start-Sleep -Milliseconds 500
        $frames = @(Get-Frames)
        if ($frames.Count -ge $Shots) { break }
        if (-not (Get-Process -Id $id -ErrorAction SilentlyContinue)) {
            #Listed once more: a run that ends itself (a shot, then Escape) can write its last frame and exit between the
            #listing above and this look at the process, and that frame would be missed and the run called a failure
            #(review pass 25, #400)
            $frames = @(Get-Frames)
            $endedByItself = $frames.Count -lt $Shots
            break
        }
    }
}
finally {
    #Waited for, so a capture taken right after this one does not start beside a dying window
    try { Stop-Process -Id $id -Force -ErrorAction Stop; Wait-Process -Id $id -Timeout 15 -ErrorAction Stop } catch { }
    [QuietCapture.Launcher4]::CloseOutput()
}

$refused = @(Get-RefusedLaunch $output)
if (-not $StdOut) { Remove-Item -LiteralPath $output -ErrorAction SilentlyContinue }
if ($refused.Count -gt 0) {
    Write-Output ('{0}: the launch was refused' -f $Tag)
    Write-Output $refused
    exit 2
}

$n = 0
foreach ($frame in $frames) {
    $n++
    Copy-Item $frame.FullName (Join-Path $OutDir ('{0}-{1}.png' -f $Tag, $n))
}

$seconds = ((Get-Date) - $started).TotalSeconds
Write-Output ('{0}: {1} of {2} frame(s) in {3:N0} s' -f $Tag, $n, $Shots, $seconds)
if ($n -lt $Shots) {
    if ($endedByItself) { Write-Output ('{0}: the program ended by itself before its frames; -StdOut keeps what it said' -f $Tag) }
    exit 1
}
#Said, or a caller reads the code of whatever ran before this
exit 0
