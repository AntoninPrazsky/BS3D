using System;
using Android.Content;

namespace BS3D.Platform
{
    /// <summary>
    /// The Android build's namesake of <c>Game/Platform/AddressOpener.cs</c> (#1399): the address handed to the system as a
    /// "view" intent, which the phone's browser takes, or its mail program for a <c>mailto:</c>. The desktop's way finds
    /// nothing here: .NET looks for <c>xdg-open</c>, which Android has not got.
    /// </summary>
    internal static class AddressOpener
    {
        /// <summary>
        /// Whether something took the address; <paramref name="problem"/> says why not. Never throws: a phone with nothing to
        /// open the address raises <see cref="ActivityNotFoundException"/>, which is an answer and not a fault.
        /// </summary>
        internal static bool TryOpen(string address, out string problem)
        {
            try
            {
                //Started from the application's context and not an activity's, so it needs a task of its own; the game stays
                //where it was, behind it, and the back gesture comes back to it
                Intent intent = new(Intent.ActionView, Android.Net.Uri.Parse(address));
                intent.AddFlags(ActivityFlags.NewTask);
                Android.App.Application.Context.StartActivity(intent);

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
