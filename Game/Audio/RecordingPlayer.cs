using Microsoft.Xna.Framework.Audio;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BS3D.Audio
{
    /// <summary>
    /// The Jukebox's player (#704): the game's generated recordings (<c>Game/Music</c>), the one chosen played round and
    /// round until the player picks another or leaves the page — the owner's "play all the time until the user switches
    /// manually to another one or leaves the Jukebox" (#899) — with pause, next and previous, and the spectrum the
    /// About page's visualizer draws.
    /// <para>
    /// <b>It never moves on by itself.</b> Next, Previous and a click on a recording all go through <see cref="PlayAt"/>,
    /// and leaving the page is <see cref="Stop"/>; nothing else ends a recording. Once the whole of it is queued the next
    /// chunk is its first again (<see cref="RecordingLoop"/>), so the voice is fed across the seam as it is within the
    /// recording; the recordings are cut as loops (#704), the cut <see cref="GameMusic"/> chains for ever. An unreadable
    /// recording is the one that is still stepped past (<see cref="Open"/>).
    /// </para>
    /// <para>
    /// <b>Not <see cref="GameMusic"/>.</b> That one is level-shaped: a level states a family and plays the recording at its
    /// place in its chapter (#1200), a loop chained for ever with no pause in place. This is the About page's player's
    /// pattern (<see cref="ProceduralJukebox"/>): its own <see cref="DynamicSoundEffectInstance"/>, its own PCM fed in
    /// half-second chunks, its own position clock for the analyser, and the game's music steps aside while it holds a
    /// recording (<see cref="GameMusic.Yielding"/>, asked by the audio director every frame).
    /// </para>
    /// <para>
    /// <b>One recording decoded at a time, and the next one ahead of it.</b> A decoded recording is 10–20 MB of 16-bit
    /// PCM, which is why <see cref="GameMusic"/> decodes a family only when a level asks for it; here the one playing is
    /// held, and the next in the list is decoded on the thread pool as soon as it starts, so a press on Next waits for
    /// nothing. The decode is <see cref="OggTrack.DecodeMusic(string, int)"/>, the game's own, headroom and all: the voice
    /// plays at <see cref="MusicLevels.THEME_VOICE"/> (#919), the theme's authored level over that headroom, so a recording
    /// sounds exactly as loud here as under a level and is not pressed onto the rail by the codec's overshoot.
    /// </para>
    /// </summary>
    internal sealed class RecordingPlayer : IBandSource, IDisposable
    {
        /// <summary>One recording in the list: its file, the title the page shows, and the group it is listed under.</summary>
        internal sealed class Track
        {
            public string Path { get; init; }
            public string Title { get; init; }
            public string Group { get; init; }
        }

        //GameMusic's rate: every track in Game/Music is 48 kHz stereo, and OggTrack refuses anything else
        private const int SAMPLE_RATE = 48000;
        private const int BYTES_PER_FRAME = 4;

        //Half a second a chunk and three queued at most, as GameMusic and the About player feed theirs
        private const int CHUNK_FRAMES = SAMPLE_RATE / 2;
        private const int QUEUE_DEPTH = 3;

        private readonly SpectrumAnalyser _analyser = new(SAMPLE_RATE);

        private IReadOnlyList<Track> _tracks = Array.Empty<Track>();
        private int _index = -1;

        private Task<byte[]> _load;
        private int _loadIndex = -1;
        private Task<byte[]> _ahead;
        private int _aheadIndex = -1;

        //How many recordings in a row could not be read (the review of #704): a broken one is stepped past, and once every
        //recording in the list has failed the player stops rather than going round for ever
        private int _unreadable;

        private byte[] _pcm;
        private int _totalFrames;

        //The frame the next chunk starts at: back at 0 each time the last frame has been queued (RecordingLoop.NextStart)
        private int _submittedFrames;
        private DynamicSoundEffectInstance _voice;

        //Where each chunk in the voice's queue starts, oldest first: the head is what is sounding, and the clock below is
        //pinned to it whenever the voice finishes a chunk (#899, Feed)
        private readonly ChunkQueue _chunks = new(QUEUE_DEPTH);

        //The visualizer's clock, in seconds into the recording: wall time between chunk boundaries, the audible chunk's
        //start at each of them
        private double _position;
        private float _gain = 1f;

        /// <inheritdoc/>
        public ReadOnlySpan<float> Bands => _analyser.Bands;

        /// <summary>The list the player walks, in the order Next takes it.</summary>
        public IReadOnlyList<Track> Tracks => _tracks;

        /// <summary>The recording chosen, −1 before the first — kept when the player stops, so the page still says where it was.</summary>
        public int Index => _index;

        /// <summary>True from asking for a recording until its first chunk sounds: the decode, a fraction of a second.</summary>
        public bool IsLoading => _load != null && _voice == null;

        public bool IsPlaying => _voice != null && _voice.State == SoundState.Playing;

        /// <summary>True while a recording is chosen at all — loading, playing or paused: what the game's music steps aside for.</summary>
        public bool HoldsTrack => _load != null || _voice != null;

        /// <summary>The player's volume settings (master × music), pushed onto the sounding recording.</summary>
        public float Gain
        {
            get => _gain;
            set
            {
                _gain = value;
                if (_voice != null) _voice.Volume = MusicLevels.THEME_VOICE * _gain;
            }
        }

        /// <summary>Hands the player its list (the page builds it from the music folder and the level set). Stops what was playing.</summary>
        public void SetTracks(IReadOnlyList<Track> tracks)
        {
            Stop();
            _tracks = tracks ?? Array.Empty<Track>();
            _index = -1;
        }

        /// <summary>Plays the list's recording <paramref name="index"/> from its top, at once.</summary>
        public void PlayAt(int index)
        {
            //No audio device (#923): said once at start, and nothing is decoded for a voice that cannot exist
            if (_tracks.Count == 0 || !AudioDevice.Present) return;

            ReleaseVoice();
            _index = ((index % _tracks.Count) + _tracks.Count) % _tracks.Count;

            Track track = _tracks[_index];
            Console.WriteLine($"[jukebox] {track.Group}: {track.Title} ({_index + 1} of {_tracks.Count})");

            //One decode at a time (the review of #704): a press while one is still running leaves it to finish, and Update
            //starts this recording's when it lands, so a pad held on Next walks the list instead of starting a decode a press
            if (_load != null && !_load.IsCompleted) return;

            StartLoad();
        }

        /// <summary>The chosen recording's decode: the one decoded ahead when it is that one, its own otherwise.</summary>
        private void StartLoad()
        {
            _load = _ahead != null && _aheadIndex == _index ? _ahead : Decode(_index);
            _loadIndex = _index;
            _ahead = null;
            _aheadIndex = -1;
        }

        /// <summary>Plays, or pauses and resumes. With nothing chosen yet it starts the list's first recording.</summary>
        public void PlayPause()
        {
            if (_voice == null)
            {
                if (_load == null) PlayAt(Math.Max(0, _index));
                return;
            }

            if (_voice.State == SoundState.Playing) _voice.Pause();
            else VoiceBudget.TryResume(_voice, VoiceClass.Music, "jukebox");
        }

        /// <summary>The list's next recording from its top, across chapters and round to the first after the last: a manual switch, the only way on from a playing one.</summary>
        public void Next() => PlayAt(_index + 1);

        /// <summary>The list's previous recording from its top (the first when none is chosen yet), round to the last before the first.</summary>
        public void Previous() => PlayAt(_index < 0 ? 0 : _index - 1);

        /// <summary>Lets go of the recording — called when the page is left. The list and the index are kept.</summary>
        public void Stop()
        {
            ReleaseVoice();
            _load = null;
            _ahead = null;
            _aheadIndex = -1;
        }

        /// <summary>
        /// Once a frame from the audio director: takes a finished decode, keeps the clock, which wraps with the recording,
        /// keeps the queue topped up (round the seam, for ever) and puts the clock right by what the voice has played, and
        /// moves the bars.
        /// </summary>
        public void Update(float elapsed)
        {
            if (_load != null && _load.IsCompleted && _voice == null)
            {
                //A decode that landed for a recording the player has since moved on from: start the one now chosen
                if (_loadIndex != _index) StartLoad();
                else Open();
            }

            //The clock moves first and the feed may then pin it (#899): the other way round a pin would at once be
            //pushed on by a frame that stalled, by the whole of the stall
            if (IsPlaying && _pcm != null)
                _position = RecordingLoop.WrapPosition(_position + elapsed, _totalFrames / (double)SAMPLE_RATE);

            Feed();

            bool playing = IsPlaying;

            if (playing && _pcm != null)
            {
                //A loop, so a window past either end is the other end of the recording, and the bars cross the seam as the music does
                _analyser.Analyse(_pcm, _totalFrames, _totalFrames, _position, loops: true, MusicLevels.DECODE_HEADROOM);
            }

            _analyser.Step(elapsed, playing);
        }

        //A file that cannot be read comes back as null rather than as a faulted task, so one decoded ahead and then dropped
        //does not end up as an unobserved exception (the review of #704); Open says what failed
        private Task<byte[]> Decode(int index)
        {
            string path = _tracks[index].Path;
            return Task.Run(() =>
            {
                try
                {
                    using System.IO.Stream file = ShippedFiles.OpenRead(path);
                    return OggTrack.DecodeMusic(file, SAMPLE_RATE);
                }
                catch (Exception exception)
                {
                    Console.WriteLine($"[jukebox] '{path}' could not be read: {exception.Message}");
                    return null;
                }
            });
        }

        /// <summary>The decode is in: opens the voice on it and starts decoding the next one, so a press on Next waits for nothing.</summary>
        private void Open()
        {
            Task<byte[]> done = _load;
            _load = null;

            if (done.IsFaulted || done.Result == null || done.Result.Length < BYTES_PER_FRAME)
            {
                //A broken recording is stepped past, as a jukebox skips a scratched record - not the end of the music; but
                //once every one has failed, it stops
                ReleaseVoice();
                if (++_unreadable < _tracks.Count) PlayAt(_index + 1);
                return;
            }

            _unreadable = 0;

            try
            {
                _voice = new DynamicSoundEffectInstance(SAMPLE_RATE, AudioChannels.Stereo);
                //A recycled OpenAL source keeps the last voice's pitch (GameMusic's arrival says how, #790).
                _voice.Pitch = 0f;
                _voice.Volume = MusicLevels.THEME_VOICE * _gain;
            }
            catch (Exception exception)
            {
                //The audio device, not the file (no endpoint at all on a machine whose outputs are off): the next recording
                //would fail the same way, so the player stops here
                Console.WriteLine($"[jukebox] the recording could not be played: {exception.Message}");
                ReleaseVoice();
                return;
            }

            _pcm = done.Result;
            _totalFrames = _pcm.Length / BYTES_PER_FRAME;
            _submittedFrames = 0;
            _chunks.Clear();
            _position = 0;

            if (_tracks.Count > 1)
            {
                _aheadIndex = (_index + 1) % _tracks.Count;
                _ahead = Decode(_aheadIndex);
            }
        }

        /// <summary>
        /// Tops the voice's queue up in chunks, for ever: the chunk after the recording's last is its first again
        /// (<see cref="RecordingLoop.NextStart"/>), so the queue never runs dry at the seam and nothing here ends a
        /// recording (#899). A voice paused by the player keeps its full queue and is left alone.
        /// <para>
        /// <b>It also puts the visualizer's clock right.</b> The clock adds up wall time, which parts from what is audible
        /// the moment a frame stalls (a window drag, a suspend) or the queue runs dry and the voice stands silent, and
        /// would stay parted for as long as the recording loops. The voice has no play position, but it does say how many
        /// buffers it still holds, and a buffer leaves when it has been played: so each chunk's start frame is written down
        /// (<see cref="ChunkQueue"/>), and when a chunk has left, or a chunk is queued onto an empty voice, the clock is
        /// pinned to the start of the chunk that is now sounding. Between two chunk boundaries it is the wall clock again,
        /// so it is off by at most the time since the last boundary was seen, and the next boundary, half a second on at
        /// most, makes it right.
        /// </para>
        /// </summary>
        private void Feed()
        {
            if (_voice == null || _pcm == null) return;

            //Whether the chunk that sounds is not the one the clock was last pinned to
            bool pin = false;

            //Bounded by the depth: the recording is queued over and over, so a voice that did not count a buffer it was
            //handed must not keep this loop going until the end of time
            for (int queued = 0; queued < QUEUE_DEPTH; queued++)
            {
                int pending = _voice.PendingBufferCount;

                //The chunks the voice has played are struck off first, each pass, so the book never holds more than the
                //voice does
                if (_chunks.Retire(pending) > 0) pin = true;
                if (pending >= QUEUE_DEPTH) break;

                int count = RecordingLoop.ChunkFrames(_submittedFrames, _totalFrames, CHUNK_FRAMES);

                try
                {
                    _voice.SubmitBuffer(_pcm, _submittedFrames * BYTES_PER_FRAME, count * BYTES_PER_FRAME);
                }
                catch (Exception exception)
                {
                    Console.WriteLine($"[jukebox] the recording could not be queued: {exception.Message}");
                    ReleaseVoice();
                    return;
                }

                _chunks.Push(_submittedFrames);

                //The only chunk queued is the one that sounds next: a voice that has just opened, or that ran dry
                if (_chunks.Count == 1) pin = true;

                _submittedFrames = RecordingLoop.NextStart(_submittedFrames, count, _totalFrames);
            }

            if (pin && _chunks.Count > 0) _position = _chunks.HeadStart / (double)SAMPLE_RATE;

            //A voice not yet playing: its first chunks are queued
            if (_voice.State == SoundState.Stopped) VoiceBudget.TryPlay(_voice, VoiceClass.Music, "jukebox");
        }

        //The sounding recording and its PCM; a decode in flight is left alone (PlayAt, Stop)
        private void ReleaseVoice()
        {
            _voice?.Dispose();
            _voice = null;

            _pcm = null;
            _totalFrames = 0;
            _submittedFrames = 0;
            _chunks.Clear();
            _position = 0;
        }

        public void Dispose() => Stop();
    }
}
