namespace BS3D.Platform
{
    /// <summary>
    /// GamePi's <c>Game/Platform/AudioBackend.cs</c>: the sound engine is OpenAL Soft, through MonoGame DesktopGL (#790).
    /// A <c>SoundEffectInstance</c> holds an OpenAL source only while it plays: <c>Apply3D</c> on a stopped one has
    /// nowhere to write and does nothing, and <c>Play</c> takes a fresh source and places it from the instance's Pan -
    /// the centre. So every positional sound, placed before Play as the Windows build must, played centred (read out of
    /// MonoGame's <c>SoundEffectInstance.PlatformApply3D</c> and <c>PlatformPlay</c>, 3.8.5 and 3.8.6.1). Here the placement comes after
    /// Play; OpenAL's placement writes no pitch, so a pitch set before Play survives it.
    /// </summary>
    internal static class AudioBackend
    {
        /// <summary>Whether a voice must be placed after <c>Play</c> rather than before it. True: see the class doc.</summary>
        internal static bool PlacesAfterPlay => true;

        /// <summary>
        /// How many sounds OpenAL plays at once here (#1077): MonoGame DesktopGL's pool and source count, 256, read in its
        /// 3.8.5 and 3.8.6.1 assemblies. Far above what the game asks, so <c>VoiceBudget</c> never takes a voice on the Pi.
        /// </summary>
        internal static int VoiceLimit => 256;

        /// <summary>
        /// The Windows build makes its sound engine on a thread of its own during the load (#1329: waking XAudio2's output
        /// device held the loading screen still for a second on the reference APU). None here: OpenAL's engine is made at
        /// the first sound, on the load's thread, as it always was; its cost on the Pi is not measured.
        /// </summary>
        internal static System.Threading.Thread StartEngine() => null;
    }
}
