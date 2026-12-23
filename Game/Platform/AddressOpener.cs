using System;
using System.Diagnostics;

namespace BS3D.Platform
{
    /// <summary>
    /// Hands an address, a page's or a <c>mailto:</c>, to whatever the desktop registered for it (#463, #1399). The one caller
    /// is <c>BS3DGame.OpenAddress</c>. Windows asks the shell and Linux (GamePi, the same file) .NET's own search for
    /// <c>xdg-open</c> and its kin; GameAndroid brings a file of this name, since a phone has neither and opens an address by
    /// an intent.
    /// </summary>
    internal static class AddressOpener
    {
        /// <summary>
        /// Whether something took the address; <paramref name="problem"/> says why not. Never throws: a machine with no
        /// handler registered throws out of the shell, and a link is no reason to take the game down.
        /// </summary>
        internal static bool TryOpen(string address, out string problem)
        {
            try
            {
                //UseShellExecute hands the address to whatever the desktop registered for it; without it .NET would try to
                //run the URL as an executable and throw every time. What it returns is the program it started, or null where
                //one already running took the address, and the game keeps neither
                using Process started = Process.Start(new ProcessStartInfo { FileName = address, UseShellExecute = true });

                problem = null;
                return true;
            }
            catch (Exception exception)
            {
                problem = exception.Message;
                return false;
            }
        }
    }
}
