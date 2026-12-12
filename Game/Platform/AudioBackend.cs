using Microsoft.Xna.Framework.Audio;
using System;
using System.Threading;

namespace BS3D.Platform
{
    /// <summary>
    /// What the sound engine under this build does that the game's code has to follow (#790). Here, the Windows build,
    /// it is XAudio2 (MonoGame WindowsDX): a voice can be placed in 3D before it plays, and has to be, because the
    /// placement writes the voice's frequency ratio and a pitch set before it would be wiped (see
    /// <c>ProceduralAudio.Speak</c>). GamePi brings its own file of this name for OpenAL Soft (MonoGame DesktopGL),
    /// which places a voice only while it holds a source - and it takes one at Play.
    /// </summary>
    internal static class AudioBackend
    {
        /// <summary>
        /// Whether a voice must be placed (<c>Apply3D</c>) after <c>Play</c> rather than before it. False here.
        /// </summary>
        internal static bool PlacesAfterPlay => false;

        /// <summary>
        /// How many sounds the engine plays at once (#1077): XAudio2 sets no limit (MonoGame WindowsDX's
        /// <c>MAX_PLAYING_INSTANCES</c> is <see cref="int.MaxValue"/>), so <c>VoiceBudget</c> never takes a voice here.
        /// </summary>
        internal static int VoiceLimit => int.MaxValue;

        /// <summary>
        /// <b>The sound engine made on a thread of its own</b> while the load builds the scenes (#1329), and the thread, for
        /// the load to wait on before it makes its first sound. MonoGame makes its engine once, at the first sound, and
        /// that wakes the output device: on the reference APU (a ThinkPad) 0.92-0.94 s whenever the device had been
        /// silent for more than a few seconds, which is any start of the game, and 0.06 s straight after another run.
        /// Made by the first <c>ProceduralAudio</c> sound on the load's one thread, it held the loading screen still for
        /// 1.05 s at three quarters of the bar and the load took 5.9-6.1 s; made here, the main thread never waited for
        /// it, the longest still frame was the volcano's 0.45 s and the load 4.7-4.8 s.
        /// <para>
        /// ⚠ MonoGame's engine is made unguarded (no lock), so nothing on another thread may make a sound until this
        /// thread has ended: <c>BS3DGame.LoadContent</c> joins it before <c>AudioDirector</c>, the first thing that makes
        /// one. The apartment is stated (MTA), so the device's COM calls have one whatever the runtime's default.
        /// </para>
        /// </summary>
        internal static Thread StartEngine()
        {
            Thread thread = new(MakeEngine) { IsBackground = true, Name = "Sound engine" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            return thread;
        }

        /// <summary>
        /// One silent sound made and thrown away: MonoGame's engine and its output voice are made with it. A machine with
        /// no output device leaves the engine without one, as it would have on the main thread (<c>AudioDevice</c>).
        /// </summary>
        private static void MakeEngine()
        {
            try
            {
                using SoundEffect silence = new(new byte[4], 44100, AudioChannels.Mono);
            }
            catch (Exception exception)
            {
                //An exception out of a thread of its own would end the process: said once, and the main thread's first sound
                //meets the engine in whatever state this left it, as it would have met it had it made it itself
                Console.WriteLine($"[audio] the sound engine could not be started off the load ({exception.GetType().Name}: {exception.Message})");
            }
        }
    }
}
