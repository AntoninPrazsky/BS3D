using Microsoft.Xna.Framework.Audio;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace BS3D.Audio
{
    /// <summary>
    /// The game's music since #443: generated recordings (ACE Music V1 Flash and ACE-Step 1.5, see <c>Research/AI-Music</c>)
    /// read from <c>Music/*.ogg</c> beside the executable, plus the front end's own loop. The procedural
    /// compositions that played here until then are the About page's now (<see cref="ProceduralJukebox"/>); the
    /// fanfares stayed procedural and are still baked by <see cref="ProceduralMusic"/>, which this class owns and
    /// forwards to, so the rest of the game keeps asking one object for its music.
    /// <para>
    /// <b>The recordings are FAMILIES, keyed by name and found on disk (#486).</b> Until then a level's music
    /// named one of five <see cref="MusicTheme"/> slots and each slot's files were its own name plus
    /// <c>name-*.ogg</c> variants — which held for five pieces and one chapter with five variations, and not for
    /// the owner's ask of about ten recordings a chapter, every chapter its own. Now every <c>*.ogg</c> in the
    /// folder belongs to the family its name starts with (<c>ember.ogg</c> and <c>ember-punk-03.ogg</c> are both
    /// <c>ember</c>'s), a level's <c>music</c> string names a family — or one recording by its file's stem, which
    /// pins it — and a family with more than one recording gives each level of its chapter the one at its place
    /// (<see cref="RecordingChoice"/>, #1200). A new family is a set of files and a name in <c>Tools/LevelGen</c>; nothing here
    /// counts them, and <see cref="MusicTheme"/> is the About page's catalogue of the procedural pieces only.
    /// </para>
    /// <para>
    /// <b>A recording is decoded when its family is first asked for, not at the splash.</b> Eleven loops were
    /// ~117 MB of PCM decoded side by side while the splash was up; a hundred would be a gigabyte, most of it
    /// for chapters the session never reaches. So a family's recordings are decoded on demand — the one about to
    /// play and the one after it, so a chapter's second level finds its next recording ready — and let go when
    /// another family takes over. The first level of a session opens its theme a fraction of a second late on
    /// the desktop, under the chapter intro's tour, and the arrival fade (#456) covers the rest.
    /// </para>
    /// <para>
    /// <b>What changed is where a buffer comes from, and nothing about how it is played.</b> The theme still runs
    /// through one <see cref="DynamicSoundEffectInstance"/> whose queue is fed the same buffer again while it is
    /// still sounding (#212), a change of piece still retires the sounding chain into a fading slot (#211), and
    /// the menu is still a framework-looped instance. There is no entry offset (#201) any more: a level opens on its
    /// recording at its top.
    /// </para>
    /// <para>
    /// <b>A recording is a LOOP or a WHOLE PIECE, and nothing here asks which (#1431).</b> A loop is cut sample-exact at
    /// whole bars out of its render's body (<c>loop_crossfade.py</c>, recorded in its sidecar), so its end runs straight on
    /// into its start. A piece is the render from its own beginning to its own end, and when it has ended it starts again
    /// from its top, as many times as the level lasts (the owner, 2026-12-29: the seam is not dealt with). Both are the
    /// same buffer queued again, so they need no code to tell them apart; what the join sounds like is the file's, and
    /// <c>Tools/MusicBake</c> holds each kind to its own rules there. The menu, the pause and the Extras' older recordings are
    /// loops; the campaign's seventy become pieces of about 90 seconds as their chapters are picked, the sidecar saying which
    /// are.
    /// </para>
    /// <para>
    /// The files are Ogg Vorbis at <see cref="SAMPLE_RATE"/> (#444; .wav until then), decoded on a background
    /// thread into the 16-bit stereo PCM the voice consumes (<see cref="OggTrack"/>), so the chain plays exactly
    /// the kind of buffer it always has. Not content: the pipeline's
    /// <see cref="SoundEffect"/> gives its samples back to no one, and the feed has to submit them itself. They are
    /// written by <c>Tools/MusicBake --tracks</c> from the float masters, brought to the loudness the procedural
    /// piece in the same slot measured, which is why <see cref="MUSIC_VOLUME"/> and <see cref="MENU_VOLUME"/> kept
    /// their values: the mix the effects were tuned against did not move — until #467 raised the music, see
    /// <see cref="MUSIC_VOLUME"/>.
    /// <b>The voices play them at that level over <see cref="MusicLevels.DECODE_HEADROOM"/> (#919):</b> a recording is
    /// decoded with that headroom (<see cref="OggTrack.DecodeMusic(string, int)"/>) so Vorbis's overshoot is not pressed
    /// onto the rail, and the volume of every voice that plays one is raised by the same factor, so the loudness is the
    /// authored one and nothing got quieter.
    /// </para>
    /// <para>
    /// <b>A recording always plays whole, as it was rendered</b> (the owner's ruling, #1303). From #495 to #1303 a
    /// recording's drums, separated out of it by Demucs, were turned down to a fifth while the cluster hung high, which
    /// is most of a level: the owner heard the thinned mix as "low-res" and "without bass". Nothing here varies the
    /// music with the play any more.
    /// </para>
    /// </summary>
    public sealed class GameMusic : IDisposable
    {
        private const string MUSIC_DIRECTORY = "Music";
        private const string MENU_TRACK = "menu";

        /// <summary>The pause's own loop (#668): <c>Music/pause.ogg</c>, kept out of the families like the menu's.</summary>
        private const string PAUSE_TRACK = "pause";
        private const string TRACK_EXTENSION = ".ogg";

        /// <summary>The rate ACE-Step renders at and every track is written at; the procedural pieces are 44.1 kHz.</summary>
        private const int SAMPLE_RATE = 48000;

        /// <summary>
        /// The authored level of the music, under the effects — a soundtrack is not an event. A constant so the
        /// balance keeps its tuning; the player's settings rows scale it through <see cref="Gain"/>.
        /// <para>
        /// <b>0.34 → 0.5 (+3.4 dB) in #467</b>, on the owner's ear: the music sat noticeably under the effects with
        /// every row at 100 %, and the rows only attenuate, so he had no lever. The 0.34 was tuned against the
        /// procedural score, and the generated tracks (#443) were brought to the same RMS — but a full-band mix
        /// cut from a render and a sparse synthetic piece at one RMS are not one loudness, and RMS is all the
        /// bakery measures. The first of the two steps the issue proposes (0.5, then 0.7); the ear decides the
        /// second. A theme peaks under full scale — since #919, when the decode got its headroom: until then the
        /// codec's overshoot was pressed onto the rail on more than half of the recordings (78 of 140 when #919 measured it) —
        /// so it cannot clip alone at any gain up to 1; the sum with a big release is what to listen for.
        /// </para>
        /// </summary>
        /// <remarks>
        /// <b>The authored loudness, not the number a recording's voice is given (#919):</b> the voices play a decoded
        /// recording at <see cref="MusicLevels.THEME_VOICE"/>, this over the decode's headroom. This figure itself is what
        /// the About page's procedural pieces play at, which never pass through the decoder.
        /// </remarks>
        public const float MUSIC_VOLUME = MusicLevels.THEME_LEVEL;

        /// <summary>The front end's loop, under even the theme: a lobby, not a dancefloor. Raised with the theme in
        /// #467 by the same ratio (0.2 → 0.29), so the lobby-to-level step #456 fades is what it was. Authored, like
        /// <see cref="MUSIC_VOLUME"/>: the voice plays it over the headroom (<see cref="MusicLevels.MENU_VOICE"/>).</summary>
        public const float MENU_VOLUME = MusicLevels.MENU_LEVEL;

        /// <summary>
        /// The pause's loop (#668), at the lobby's level: the owner asked for "calming lobby/elevator music", and the
        /// lobby is the one piece already tuned to sit under a menu rather than to carry a level. Authored, like
        /// <see cref="MUSIC_VOLUME"/> (the voice: <see cref="MusicLevels.PAUSE_VOICE"/>).
        /// </summary>
        public const float PAUSE_VOLUME = MusicLevels.PAUSE_LEVEL;

        /// <summary>
        /// How long the level's theme takes to step aside for the pause, and the pause's loop to arrive — and the
        /// same back again on resume (#668). The lobby's own lengths: a pause is a menu opening, and it should feel
        /// as prompt as one. The theme is not stopped, only faded: it carries on unheard and returns where it was,
        /// exactly as it does for the About page's player (<see cref="Yielding"/>).
        /// </summary>
        private const float PAUSE_FADE_SECONDS = MENU_FADE_SECONDS;

        //How long a piece the player is walking away from takes to leave (#211): the theme can be left mid-chorus
        //and is the widest thing here to put down gently, while leaving the lobby should feel prompt — it is a
        //level starting.
        private const float THEME_FADE_SECONDS = 0.9f;
        private const float MENU_FADE_SECONDS = 0.5f;

        /// <summary>
        /// How long the theme takes to go when its level ends (<see cref="EndTheme"/>, #1431): long enough to be heard as a
        /// fade and not as a cut, short enough to be gone before the fanfare over it has said much, and far inside the
        /// <c>CELEBRATION_DELAY</c> the fireworks' first report waits. Squared like every fade here, so half the amplitude
        /// is gone in the first tenth of a second. A starting point: the owner's ear decides.
        /// </summary>
        private const float LEVEL_END_FADE_SECONDS = 0.35f;

        //How long the ARRIVING side ramps in (#456). Until this the arrival never ramped at all — "fading the
        //outgoing side alone already is the crossfade" — which was true only of a HAND-OVER between two
        //pieces; the first level's own arrival has nothing leaving under it to make the switch read as one,
        //and a loop (#443) is cut from a render's body with no prelude, so what a fresh chain's
        //first sample gave was a full-band groove at once. A whole piece (#1431) has a beginning of its own and arrives
        //under the same ramp, for the menu loop leaving under it. The theme's own arrival runs a little LONGER than
        //the lobby's leaving, so the two overlap as a real cross-fade rather than meeting at a gap; the
        //lobby's own arrival is about as long as its own leaving. Lengths are a starting point, not a
        //measurement — the owner's ear decides (#456).
        private const float THEME_ARRIVAL_SECONDS = 1.2f;
        private const float MENU_ARRIVAL_SECONDS = 0.5f;

        /// <summary>
        /// How long the game's music takes to step aside for the About page's player, and to come back after it.
        /// A little longer than the lobby's leaving: it is a record being lifted off, not a level starting.
        /// </summary>
        private const float YIELD_FADE_SECONDS = 0.7f;


        private readonly ProceduralMusic _fanfares = new();

        //The victory fanfare as a recording (#482), from the effects' folder rather than the music's: it is one of the
        //owner's chosen renders, at the effects' 44.1 kHz
        private const string SFX_DIRECTORY = "Sfx";
        private const string VICTORY_FILE = "victory-fanfare";
        private Task<float[]> _victoryLoad;

        //The defeat's, the owner's pick of nine renders (#446), the same way
        private const string DEFEAT_FILE = "defeat-fanfare";
        private Task<float[]> _defeatLoad;

        /// <summary>
        /// One family of recordings (#486): the files that share a name before the first dash, in the order its chapter
        /// plays them (<see cref="MusicOrder"/>), each decoded on demand into <see cref="Loads"/>
        /// (null until asked for; a task that finished with null is a file that could not be read, already logged).
        /// <see cref="Choice"/> is which recording the next chain head plays. <b>A level states it</b> (#1200): its place
        /// in its chapter (<see cref="SetTheme(string, int, int)"/>), so each level of a chapter plays its own recording
        /// and always the same one, a retry, a Continue and a level picked out of order included.
        /// <para>
        /// The counter alone decided it until #1200, moving on at every level start, retries included, and starting at the
        /// bare file on every launch: the owner heard one track twice in a chapter (his log: the Gallery's ten
        /// recordings over twelve starts).
        /// </para>
        /// </summary>
        private sealed class Family
        {
            public string Name;
            public string[] Files;
            public string[] Names;
            public Task<byte[]>[] Loads;
            public RecordingChoice Choice;
        }

        private readonly Dictionary<string, Family> _families = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The families on disk, in the order the positional rotation walks them (<see cref="SetTheme"/>: a level that
        /// names none, or one with no recordings, takes the family at its index): the five pieces the game shipped with
        /// first, in the order their <see cref="MusicTheme"/> slots had (so such a level at the head of a set opens on
        /// Pulse) — <c>summit</c> in the slot of the <c>bohemia</c> family it replaced (#280) — then every other family
        /// by name.
        /// </summary>
        public string[] Families { get; }

        private static readonly string[] FIRST_FAMILIES = { "pulse", "summit", "nocturne", "mural", "ember" };

        /// <summary>
        /// The family playing, and the recording the level pinned within it — or −1, when the family's
        /// <see cref="Family.Choice"/> picks: the recording at the level's place in its chapter (#1200).
        /// </summary>
        private Family _family;
        private int _pinned = -1;

        private DynamicSoundEffectInstance _voice;

        /// <summary>The recording the sounding chain was built from, which the feed submits again — never a sibling variant.</summary>
        private Task<byte[]> _sounding;

        /// <summary>How many times the sounding chain has been given its recording, for the log's word of each new pass.</summary>
        private int _passesQueued;

        private bool _wanted;
        private bool _failed;

        /// <summary>A chain on its way out (#211), faded and disposed at silence; see <see cref="RetireVoice"/>.</summary>
        private DynamicSoundEffectInstance _retiring;
        private readonly MusicFade _retiringFade = new();

        /// <summary>
        /// The SOUNDING chain's own arrival (#456) — <see cref="Advance"/> sets it running every time it builds
        /// a fresh <see cref="_voice"/>, and only then: the feed's resubmit path in <see cref="Update"/> never
        /// touches it, so a loop's own wrap and a whole piece's restart (#1431) are both played as the file holds them.
        /// </summary>
        private readonly MusicFade _themeFade = new();

        private Task<byte[]> _menuLoad;
        private SoundEffect _menuTrack;
        private SoundEffectInstance _menu;
        private readonly MusicFade _menuFade = new();

        //The front end's loops start through these (#1415): one wanted while a fanfare sounds waits for its end
        private readonly LoopCue _menuCue = new();
        private readonly LoopCue _pauseCue = new();

        //The pause's loop (#668), shaped exactly like the lobby's above, and the fade the level's theme is put under
        //while it plays — the theme's own, so the lobby and the About page's yielding are left alone
        private Task<byte[]> _pauseLoad;
        private SoundEffect _pauseTrack;
        private SoundEffectInstance _pause;
        private bool _pausing;
        private readonly MusicFade _pauseFade = new();
        private readonly MusicFade _pauseDuck = new();

        /// <summary>Everything this class plays, stepping aside while the About page's player holds a piece.</summary>
        private readonly MusicFade _yield = new();

        private float _gain = 1f;

        /// <summary>The pieces of music, one bit each, for <see cref="ReportSounding"/>.</summary>
        [Flags]
        private enum Piece { None = 0, Theme = 1, ThemeFading = 2, MenuLoop = 4, PauseLoop = 8, Fanfare = 16 }

        private Piece _reported;
        private float _clock;

        public GameMusic()
        {
            string directory = Path.Combine(AppContext.BaseDirectory, MUSIC_DIRECTORY);

            //No audio device (#923): nothing below could ever be played, so nothing is decoded - the family list is still
            //built, which reads file names only, and every later call returns at _failed
            bool audible = AudioDevice.Present;
            _failed = !audible;
            if (!audible) _fanfares.Disable();

            //The lobby first: it is what the splash hands over to, and every load below queues on the same pool —
            //on a machine with fewer cores than tracks, whatever is handed over last decodes last
            if (audible) _menuLoad = Load(Path.Combine(directory, MENU_TRACK + TRACK_EXTENSION));

            //The pause's loop after it (#668). A missing file is not an error: the pause then keeps the theme, as it
            //always did, rather than falling silent
            string pause = Path.Combine(directory, PAUSE_TRACK + TRACK_EXTENSION);
            if (audible && ShippedFiles.Exists(pause)) _pauseLoad = Load(pause);

            string victory = Path.Combine(AppContext.BaseDirectory, SFX_DIRECTORY, VICTORY_FILE + TRACK_EXTENSION);
            if (audible && ShippedFiles.Exists(victory)) _victoryLoad = LoadVictory(victory);

            string defeat = Path.Combine(AppContext.BaseDirectory, SFX_DIRECTORY, DEFEAT_FILE + TRACK_EXTENSION);
            if (audible && ShippedFiles.Exists(defeat)) _defeatLoad = LoadVictory(defeat);

            //Every recording in the folder, grouped into families by the name before its first dash (#486): the
            //file names only — nothing is decoded until a family is asked for.
            if (ShippedFiles.DirectoryExists(directory))
            {
                string[] files = ShippedFiles.GetFiles(directory, "*" + TRACK_EXTENSION);
                Array.Sort(files, StringComparer.Ordinal);

                Dictionary<string, List<string>> grouped = new(StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    string stem = Path.GetFileNameWithoutExtension(file);
                    if (string.Equals(stem, MENU_TRACK, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(stem, PAUSE_TRACK, StringComparison.OrdinalIgnoreCase)) continue;

                    int dash = stem.IndexOf('-');
                    string family = dash < 0 ? stem : stem.Substring(0, dash);

                    if (!grouped.TryGetValue(family, out List<string> members)) grouped[family] = members = new List<string>();
                    members.Add(file);
                }

                foreach ((string family, List<string> members) in grouped)
                {
                    //The order its chapter plays them in: the family's bare file, then its variants by name, unless
                    //the family states another (#1270)
                    MusicOrder.Sort(family, members);

                    string[] names = new string[members.Count];
                    for (int i = 0; i < names.Length; i++) names[i] = Path.GetFileName(members[i]);

                    _families[family] = new Family
                    {
                        Name = family.ToLowerInvariant(),
                        Files = members.ToArray(),
                        Names = names,
                        Loads = new Task<byte[]>[members.Count],
                        Choice = new RecordingChoice(members.Count),
                    };
                }
            }

            if (_families.Count == 0) Console.WriteLine($"[music] no recordings in '{directory}'");

            List<string> order = new();
            foreach (string first in FIRST_FAMILIES) if (_families.ContainsKey(first)) order.Add(first);
            List<string> rest = new();
            foreach (Family family in _families.Values) if (!order.Contains(family.Name)) rest.Add(family.Name);
            rest.Sort(StringComparer.Ordinal);
            order.AddRange(rest);
            Families = order.ToArray();
        }

        /// <summary>True while a fanfare is sounding; the host ducks the fireworks under it.</summary>
        public bool IsFanfarePlaying => _fanfares.IsFanfarePlaying;

        /// <summary>
        /// The player's volume settings (master × music), 1 for the authored level. Pushed onto whatever is already
        /// sounding — a recording of a minute and more is long enough that "on the next play" would mean a minute late.
        /// </summary>
        public float Gain
        {
            get => _gain;
            set
            {
                _gain = value;
                _fanfares.Gain = value;
                WriteVolumes();
            }
        }

        /// <summary>
        /// Steps the game's music aside while the About page's player holds a piece, and brings it back when it
        /// lets go. A fade on everything here rather than a stop, so the theme under a pause and the lobby loop both
        /// carry on silently and return where they are; the fanfare is left alone.
        /// </summary>
        public bool Yielding
        {
            set => _yield.To(value ? 0f : 1f, YIELD_FADE_SECONDS);
        }

        /// <summary>
        /// The pause's music (#668): true puts the level's theme under a fade and brings the pause's own calm loop in,
        /// false the reverse. Asked every frame from the stack, like <see cref="Yielding"/>, so every way into and out
        /// of the pause — Escape, the page's Resume, a Restart, a Main Menu — reaches it without anyone remembering to
        /// say so. The theme is only faded, never stopped, so it carries on unheard and a Resume finds it where it stood;
        /// a Restart and a Main Menu retire the chain, and the level's recording then starts from its top. The
        /// loop starts from its head each time: a fully faded stop rewinds it. Without the file the theme simply plays
        /// on under the pause, as it did before #668. Over a level just won the loop waits for the fanfare to end
        /// (<see cref="LoopCue"/>, #1415).
        /// </summary>
        public bool Pausing
        {
            set
            {
                if (value == _pausing) return;
                _pausing = value;

                if (_pauseTrack == null && _pauseLoad == null) return;

                _pauseDuck.To(value ? 0f : 1f, PAUSE_FADE_SECONDS);

                if (!value)
                {
                    _pauseCue.Withdraw();
                    _pauseFade.To(0f, PAUSE_FADE_SECONDS);
                    return;
                }

                if (_pause != null && _pause.State == SoundState.Playing) _pauseFade.To(1f, PAUSE_FADE_SECONDS);
                else
                {
                    _pauseCue.Ask();
                    StartCuedLoops();
                }
            }
        }

        /// <summary>
        /// What a level plays: a family and, within it, a recording. <paramref name="named"/> is the level's <c>music</c>
        /// word: a <b>family</b> (<c>ember</c>), or one <b>recording</b> by its file's stem (<c>ember-punk-03</c>), which
        /// pins that file and is how a level gets music of its own. Where nothing is pinned the recording of whichever
        /// family plays is picked by <paramref name="place"/>, the level's place in its chapter
        /// (<c>LevelSet.PlaceInChapter</c>, #1200); −1, a run with no level set, leaves it to the family's rotation
        /// (<see cref="RecordingChoice"/>).
        /// <para>
        /// Resolved rather than cast: the level file is hand-editable, and an unknown spelling has to mean "the default",
        /// not an exception. A level that names nothing, or a family with no recordings, takes the <b>positional
        /// rotation</b>: the family at <paramref name="index"/> (the level's index in its set) in <see cref="Families"/>.
        /// A pinned recording that is not there is passed over: its family plays, the recording picked by the place.
        /// </para>
        /// </summary>
        public void SetTheme(string named, int index, int place)
        {
            if (Families.Length == 0) return;

            string name = named?.Trim().ToLowerInvariant();

            //The old name of Mural's slot — #264 replaced the piece, not the slot, and a hand-edited file still
            //naming the polka gets the family rather than whatever its position happens to rotate to. The bohemia
            //family went the same way in #280 (it read as brass-band folk): a file naming it gets summit.
            //A level that names no music at all (a map saved by the editor, a test level) reaches here with null, and
            //StartsWith on it threw out of the game loop from 7a8ff7ce until the null was checked
            if (name == "dechovka") name = "mural";
            else if (name == "bohemia" || name?.StartsWith("bohemia-", StringComparison.Ordinal) == true) name = "summit";

            if (!string.IsNullOrEmpty(name))
            {
                int dash = name.IndexOf('-');
                string familyName = dash < 0 ? name : name.Substring(0, dash);

                if (_families.TryGetValue(familyName, out Family family))
                {
                    int pinned = -1;
                    if (dash >= 0)
                    {
                        for (int i = 0; i < family.Names.Length; i++)
                            if (string.Equals(Path.GetFileNameWithoutExtension(family.Names[i]), name, StringComparison.OrdinalIgnoreCase))
                                pinned = i;

                        //A pinned recording that is not there: the family plays as if the level had named it alone, and the
                        //log says so
                        if (pinned < 0) Console.WriteLine($"[music] no recording '{name}', playing the {familyName} family instead");
                    }

                    SetFamily(family, pinned, place);
                    return;
                }

                Console.WriteLine($"[music] no family '{familyName}', falling back to the rotation");
            }

            SetFamily(_families[Families[((index % Families.Length) + Families.Length) % Families.Length]], -1, place);
        }

        /// <summary>
        /// Which family plays, and which of its recordings if one is pinned. The sounding chain is retired by a
        /// fade (#211) — what is queued on it belongs to the piece being left — and the next <see cref="Update"/>
        /// builds the new one underneath it. The family being left lets go of its decoded recordings (#486): the
        /// retiring chain already holds the buffer it is fading out, and a chapter come back to decodes again.
        /// </summary>
        private void SetFamily(Family family, int pinned, int place = -1)
        {
            if (_failed) return;

            //The level's own recording (#1200), stated even when the family is the one already playing. Every chain built
            //from here until the next statement reads it: the level's opening, and a Continue's, which builds no level (#1407)
            family.Choice.State(place);

            //The same family with the same pin: nothing to switch, so a chain that is up plays on with the recording it was
            //built from. A level's build has faded the last one out before it gets here (TearDown) and calls Play only after,
            //so its own chain is built from the place just stated
            if (family == _family && pinned == _pinned) return;

            if (_family != null && _family != family) Array.Clear(_family.Loads);

            _family = family;
            _pinned = pinned;
            RetireVoice(THEME_FADE_SECONDS);
        }

        /// <summary>Starts the theme, or does nothing if a chain is already up.</summary>
        public void Play()
        {
            if (_failed) return;

            _wanted = true;
            if (_voice == null) Advance();
        }

        /// <summary>
        /// Lets the theme go because the level is over: over <see cref="LEVEL_END_FADE_SECONDS"/>, under the fanfare that
        /// begins at once. Until #1431 the endings stopped it dead, so that the fireworks' reports landed in silence; the
        /// owner asked for the cut to be smooth (2026-12-29), and the reports still do, since the display waits far longer
        /// than this. There is no dead stop any more. After a line loss the theme is already dying away
        /// (<see cref="WindDown"/>): over the beat's end nothing is left of it, and out of a beat the player skipped the rest
        /// goes in this fade.
        /// </summary>
        public void EndTheme()
        {
            _wanted = false;

            if (RetireVoice(LEVEL_END_FADE_SECONDS))
                Console.WriteLine(FormattableString.Invariant(
                    $"[music] {_clock:F2} s the theme fades out over {_retiringFade.SecondsLeft:F2} s, the level being over"));
            else HurryRetiring(LEVEL_END_FADE_SECONDS);
        }

        /// <summary>
        /// Stops the theme by fading it (#211) — leaving to the main menu, or a retry from the pause. A theme already
        /// winding down under a line loss's beat (#1330) is hurried to the same fade: left on its own 3.2 s it went on
        /// dragged under the next level's theme or the menu loop for the rest of the beat it no longer belonged to.
        /// </summary>
        public void FadeOut()
        {
            _wanted = false;

            //Nothing handed over means the theme had already been retired, so the chain fading is the wind-down's, or a
            //level's end pressed past within its own shorter fade, which keeps it
            if (!RetireVoice(THEME_FADE_SECONDS)) HurryRetiring(THEME_FADE_SECONDS);
        }

        /// <summary>
        /// Lets the theme die away over <paramref name="seconds"/> (#1330): a line loss's slowed beat, under which the owner
        /// chose to hear the music slow like a tape and fade rather than stop dead (2026-12-07). The tape's drag is
        /// <see cref="SetTapeDrop"/>, asked every frame of the beat; <see cref="EndTheme"/> and the defeat piece follow as the
        /// page goes up.
        /// </summary>
        public void WindDown(float seconds)
        {
            _wanted = false;
            Console.WriteLine(RetireVoice(seconds)
                ? FormattableString.Invariant($"[music] the theme winds down over {seconds:F2} s")
                : "[music] no theme sounding to wind down");
        }

        /// <summary>
        /// How far under its pitch the theme dying away plays, in octaves (0 or less): the tape dragged down with the world
        /// (#1330). Only the chain fading out hears it; a fresh chain is built at 0 (see <see cref="Advance"/>).
        /// </summary>
        public void SetTapeDrop(float octaves)
        {
            if (_retiring != null && !_retiring.IsDisposed) _retiring.Pitch = Math.Clamp(octaves, -1f, 0f);
        }

        /// <summary>
        /// Starts the front end's loop, or cues it: until its file has loaded, and after a level just won or lost
        /// until the fanfare has ended (<see cref="LoopCue"/>, #1415).
        /// </summary>
        public void PlayMenu()
        {
            if (_failed) return;

            if (_menu != null && _menu.State == SoundState.Playing)
            {
                //A stop caught mid-fade: the same loop is still sounding, so it ramps back rather than snapping
                _menuFade.To(1f, MENU_FADE_SECONDS);
            }
            else
            {
                _menuCue.Ask();
                StartCuedLoops();
            }
        }

        /// <summary>Stops the front end's loop by fading — it only ever stops for a level starting over it.</summary>
        public void StopMenu()
        {
            _menuCue.Withdraw();
            _menuFade.To(0f, MENU_FADE_SECONDS);
        }

        /// <summary>
        /// Starts the loops that are due, once their file has loaded and no fanfare is sounding or on its way. An arrival
        /// (#456): a fully faded stop rewound the loop, which restarts at its head and ramps up rather than snapping to
        /// full. The ramp is begun here, at the actual Play(): begun when the loop was first asked for, it would have run
        /// out under a slow load or a fanfare, and the loop would open at full anyway.
        /// </summary>
        private void StartCuedLoops()
        {
            bool announcing = _fanfares.IsAnnouncing;

            if (_menu != null && _menuCue.TakeStart(announcing))
            {
                _menuFade.Arrive(MENU_ARRIVAL_SECONDS);
                _menu.Volume = MenuVolume;
                VoiceBudget.TryPlay(_menu, VoiceClass.Music, "menu-music");
            }

            if (_pause != null && _pauseCue.TakeStart(announcing))
            {
                _pauseFade.Arrive(PAUSE_FADE_SECONDS);
                _pause.Volume = PauseVolume;
                VoiceBudget.TryPlay(_pause, VoiceClass.Music, "pause-music");
            }
        }

        /// <summary>The victory fanfare, still procedural — see <see cref="ProceduralMusic.PlayVictory"/>.</summary>
        public void PlayVictory(int score, bool grand = false) => _fanfares.PlayVictory(score, grand);

        /// <summary>The defeat fanfare: the recording when the file is there (#446), else the bake — see <see cref="ProceduralMusic.PlayDefeat"/>.</summary>
        public void PlayDefeat(int score) => _fanfares.PlayDefeat(score);

        /// <summary>Retires whatever fanfare is sounding — see <see cref="ProceduralMusic.StopFanfare"/>.</summary>
        public void StopFanfare() => _fanfares.StopFanfare();

        /// <summary>
        /// Called once a frame, above the stack. The feed (#212): the sounding recording is put on the voice's
        /// queue again while fewer than two buffers sit on it — the count includes the one playing — so XAudio2
        /// starts the repeat the sample the current pass ends. It also realizes the menu loop the frame its file
        /// has loaded, walks the fades, and drives the fanfare player.
        /// </summary>
        public void Update(float elapsed)
        {
            if (_failed) return;

            _fanfares.Update(elapsed);
            AdvanceFades(elapsed);

            if (_victoryLoad != null && _victoryLoad.IsCompleted)
            {
                Task<float[]> ready = _victoryLoad;
                _victoryLoad = null;
                if (ready.Result != null) _fanfares.SetVictoryRecording(ready.Result);
            }

            if (_defeatLoad != null && _defeatLoad.IsCompleted)
            {
                Task<float[]> ready = _defeatLoad;
                _defeatLoad = null;
                if (ready.Result != null) _fanfares.SetDefeatRecording(ready.Result);
            }

            if (_menuLoad != null && _menuLoad.IsCompleted)
            {
                Task<byte[]> ready = _menuLoad;
                _menuLoad = null;

                //Guarded like the fanfare: a lobby that cannot play must not take the game down with it
                try
                {
                    if (ready.Result != null)
                    {
                        _menuTrack = new SoundEffect(ready.Result, SAMPLE_RATE, AudioChannels.Stereo);
                        _menu = _menuTrack.CreateInstance();
                        _menu.IsLooped = true;

                        //A splash clicked through fast can have a ramp already in flight before the file landed
                        _menu.Volume = MenuVolume;
                    }
                }
                catch (Exception exception)
                {
                    Console.WriteLine($"[music] the menu loop could not be realized: {exception.Message}");
                }
            }

            if (_pauseLoad != null && _pauseLoad.IsCompleted)
            {
                Task<byte[]> ready = _pauseLoad;
                _pauseLoad = null;

                //Guarded like the lobby: a pause loop that cannot play leaves the theme to play under the pause
                try
                {
                    if (ready.Result != null)
                    {
                        _pauseTrack = new SoundEffect(ready.Result, SAMPLE_RATE, AudioChannels.Stereo);
                        _pause = _pauseTrack.CreateInstance();
                        _pause.IsLooped = true;
                        _pause.Volume = 0f;
                    }
                    else _pauseDuck.To(1f, PAUSE_FADE_SECONDS);
                }
                catch (Exception exception)
                {
                    _pause = null;
                    _pauseDuck.To(1f, PAUSE_FADE_SECONDS);
                    Console.WriteLine($"[music] the pause loop could not be realized: {exception.Message}");
                }
            }

            //The loops that were cued: a file that has just landed, or a fanfare that has just ended (#1415)
            StartCuedLoops();

            _clock += elapsed;
            ReportSounding();

            if (!_wanted) return;

            if (_voice == null)
            {
                Advance();
                return;
            }

            if (_sounding != null && _voice.PendingBufferCount < 2)
            {
                try
                {
                    _voice.SubmitBuffer(_sounding.Result);

                    //The second pass is queued the frame after the chain is built, with the first still sounding; every one
                    //after it because a pass has just ended, so the recording has just started again from its top (#1431).
                    //A muted run has no other way of showing that it does
                    if (++_passesQueued > 2)
                        Console.WriteLine(FormattableString.Invariant(
                            $"[music] {_clock:F2} s the theme starts again from its top, pass {_passesQueued - 1}"));
                }
                catch (Exception exception)
                {
                    Console.WriteLine($"[music] the theme could not be queued again, playing on without it: {exception.Message}");
                    _failed = true;
                }
            }
        }

        /// <summary>
        /// One <c>[music]</c> line each time the set of sounding pieces changes (#1415), with the seconds this player has run:
        /// the only record of what plays over what, when a run is muted. It asks the voices, not the wishes, and
        /// a theme under the pause's or the Jukebox's full fade is not listed. It runs after the fanfare and the loops and
        /// before the theme's chain, so a theme built this frame, or a change the stack makes later in it, is written the
        /// frame after.
        /// </summary>
        private void ReportSounding()
        {
            Piece now = Piece.None;
            bool themeHeard = !_pauseDuck.Silent && !_yield.Silent;

            if (themeHeard && _voice != null && _voice.State == SoundState.Playing) now |= Piece.Theme;
            if (themeHeard && _retiring != null && _retiring.State == SoundState.Playing) now |= Piece.ThemeFading;
            if (!_yield.Silent && _menu != null && _menu.State == SoundState.Playing) now |= Piece.MenuLoop;
            if (!_yield.Silent && _pause != null && _pause.State == SoundState.Playing) now |= Piece.PauseLoop;
            if (_fanfares.IsFanfarePlaying) now |= Piece.Fanfare;

            if (now == _reported) return;
            _reported = now;

            List<string> pieces = new();
            if ((now & Piece.Theme) != 0) pieces.Add("theme");
            if ((now & Piece.ThemeFading) != 0) pieces.Add("theme fading out");
            if ((now & Piece.MenuLoop) != 0) pieces.Add("menu loop");
            if ((now & Piece.PauseLoop) != 0) pieces.Add("pause loop");
            if ((now & Piece.Fanfare) != 0) pieces.Add(_fanfares.SoundingName);

            Console.WriteLine(FormattableString.Invariant(
                $"[music] {_clock:F2} s sounding: {(pieces.Count == 0 ? "nothing" : string.Join(" + ", pieces))}"));
        }

        //Every voice here plays a recording OggTrack.DecodeMusic made, so each is given its authored level over the
        //decode's headroom (#919), and every other factor is at most 1
        private float ThemeVolume => MusicLevels.THEME_VOICE * _gain * _themeFade.Applied * _yield.Applied * _pauseDuck.Applied;
        private float MenuVolume => MusicLevels.MENU_VOICE * _gain * _menuFade.Applied * _yield.Applied;
        private float RetiringVolume => MusicLevels.THEME_VOICE * _gain * _retiringFade.Applied * _yield.Applied * _pauseDuck.Applied;
        private float PauseVolume => MusicLevels.PAUSE_VOICE * _gain * _pauseFade.Applied * _yield.Applied;

        private void WriteVolumes()
        {
            if (_voice != null) _voice.Volume = ThemeVolume;
            if (_menu != null) _menu.Volume = MenuVolume;
            if (_retiring != null) _retiring.Volume = RetiringVolume;
            if (_pause != null) _pause.Volume = PauseVolume;
        }

        /// <summary>
        /// The fades, walked once a frame. Volumes are written only on the frames a fade moved them, and an
        /// instance that has arrived at silence is stopped — or, for a retired chain, disposed — right here.
        /// </summary>
        private void AdvanceFades(float elapsed)
        {
            bool yieldMoved = _yield.Advance(elapsed);
            bool duckMoved = _pauseDuck.Advance(elapsed);

            //The pause's loop, on the lobby's shape: stopped (and so rewound) once it has faded to silence
            if ((_pauseFade.Advance(elapsed) | yieldMoved) && _pause != null)
            {
                _pause.Volume = PauseVolume;
                if (_pauseFade.Silent) _pause.Stop();
            }

            //A non-short-circuit | so every fade walks its frame whatever the other one did
            if ((_menuFade.Advance(elapsed) | yieldMoved) && _menu != null)
            {
                _menu.Volume = MenuVolume;
                if (_menuFade.Silent) _menu.Stop();
            }

            //Same shape as the menu's block above, for the sounding chain's own arrival (#456)
            if ((_themeFade.Advance(elapsed) | yieldMoved | duckMoved) && _voice != null) _voice.Volume = ThemeVolume;

            if ((_retiringFade.Advance(elapsed) | yieldMoved | duckMoved) && _retiring != null)
            {
                _retiring.Volume = RetiringVolume;

                //Disposed rather than stopped: the feed only ever submits to _voice, so a retired chain has no way back
                if (_retiringFade.Silent)
                {
                    _retiring.Dispose();
                    _retiring = null;
                }
            }
        }

        /// <summary>
        /// Hands the sounding chain to <see cref="_retiring"/> to fade out and leaves <see cref="_voice"/> null, so
        /// the next <see cref="Advance"/> builds a fresh chain under it (#211). A chain that is not actually
        /// sounding is disposed outright — there is nothing to fade.
        /// </summary>
        /// <returns>Whether a sounding chain was handed over, so its fade has just begun.</returns>
        private bool RetireVoice(float seconds)
        {
            //One at silence yet (built and let go before its first fade step) has nothing to fade either
            bool sounding = _voice != null && _voice.State == SoundState.Playing && _themeFade.Level > 0f;

            if (sounding)
            {
                //One slot is enough for the flows the menus have: a previous occupant is let go where it stands
                _retiring?.Dispose();

                _retiring = _voice;
                _retiringFade.LeaveFrom(_themeFade, seconds);
            }
            else
            {
                _voice?.Dispose();
            }

            _voice = null;
            _sounding = null;
            return sounding;
        }

        /// <summary>
        /// Hurries a chain already on its way out to a fade of <paramref name="seconds"/> (<see cref="MusicFade.HurryOut"/>:
        /// never slows it) and says so; nothing where none is sounding.
        /// </summary>
        private void HurryRetiring(float seconds)
        {
            if (_retiring == null || _retiringFade.Level <= 0f) return;

            _retiringFade.HurryOut(seconds);
            Console.WriteLine(FormattableString.Invariant(
                $"[music] {_clock:F2} s the theme already fading goes in {_retiringFade.SecondsLeft:F2} s"));
        }

        /// <summary>
        /// Builds the chain's head from the family's chosen recording (<see cref="RecordingChoice"/>) and starts it. Reached
        /// by a level's opening and by a Continue, whose chain was retired under the front end: both must get the
        /// level's own, so a head built twice without a new statement is the same recording. A recording still loading
        /// (the first seconds of a session only) leaves the head unbuilt and the choice unmoved, and Update
        /// retries every frame; an unreadable one is skipped for the next.
        /// </summary>
        private void Advance()
        {
            Family family = _family;
            if (family == null) return;

            try
            {
                for (int tried = 0; tried < family.Files.Length; tried++)
                {
                    //A pinned recording is always the one; otherwise the family's choice says which
                    int variant = _pinned >= 0 ? _pinned : family.Choice.Head;

                    Task<byte[]> track = family.Loads[variant] ??= Load(family.Files[variant]);

                    if (!track.IsCompleted) return;

                    //And the one after it starts decoding once this one is decoded, so the chapter's next level finds it
                    //ready (#486). After and not beside it (#1147): on a Raspberry Pi 5 each decode is a core's work for
                    //one to two seconds, and decodes side by side took every core as the level opened, which held the
                    //level's own music back; the next level is minutes away
                    if (_pinned < 0 && family.Files.Length > 1)
                    {
                        int following = (variant + 1) % family.Files.Length;
                        family.Loads[following] ??= Load(family.Files[following]);
                    }

                    //And every other recording of the family is let go - all but this one and the one after it (the
                    //review of #495): nothing else freed a variant once it had played, so a chapter of ten levels on one
                    //family ended up holding all ten decoded. A chain that is still sounding keeps nothing of these:
                    //SubmitBuffer copied what it played.
                    for (int other = 0; other < family.Files.Length; other++)
                    {
                        if (other == variant || (_pinned < 0 && other == (variant + 1) % family.Files.Length)) continue;
                        family.Loads[other] = null;
                    }

                    if (track.Result == null)
                    {
                        if (_pinned >= 0) return;   //a pinned file that cannot be read stays silent, as logged
                        family.Choice.Skip(variant);
                        continue;
                    }

                    if (_pinned < 0) family.Choice.Played(variant);

                    //Once per level opening, beside the "[levels] Loaded" line — the only way to tell from a log
                    //which of a family's recordings a level got. Before the voice is built rather than after it
                    //plays, so the record stands even on a machine whose audio device is missing (the desktop's
                    //monitor asleep takes its HDMI endpoint with it, and XAudio2 then has no device to make a
                    //voice on) — the one case the catch below exists for.
                    Console.WriteLine($"[music] {family.Name}: {family.Names[variant]}");

                    DynamicSoundEffectInstance old = _voice;

                    //Arrived before the volume is read (#456), so the first sample this chain ever plays is
                    //already at the ramp's own start rather than at ThemeVolume's full figure — a fresh chain
                    //is exactly what an arrival is, whether it is level one's own or a switch's (RetireVoice
                    //has already moved whatever was sounding off to _retiring, which fades on its own terms).
                    _voice = new DynamicSoundEffectInstance(SAMPLE_RATE, AudioChannels.Stereo);
                    //Said outright, not left to the default: on OpenAL (GamePi, #790) a new stream is handed a recycled
                    //source that still holds the last voice's AL_PITCH (a pitched-down shot left 0.616 on it, measured),
                    //and the theme would play that much slower and lower. XAudio2's new voice is at 0 anyway.
                    _voice.Pitch = 0f;
                    _themeFade.Arrive(THEME_ARRIVAL_SECONDS);
                    _voice.Volume = ThemeVolume;
                    _sounding = track;
                    _voice.SubmitBuffer(track.Result);
                    _passesQueued = 1;

                    //Disposed only once the replacement exists, so a failure part-way leaves the old chain playable
                    old?.Dispose();

                    VoiceBudget.TryPlay(_voice, VoiceClass.Music, "theme");
                    return;
                }
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[music] the theme could not be realized, playing on without it: {exception.Message}");
                _failed = true;
            }
        }

        /// <summary>
        /// The recording as the fanfare player takes it: interleaved stereo floats at <see cref="ProceduralMusic.SAMPLE_RATE"/>
        /// (the effects' rate, not the tracks'). Null when the file cannot be read, and the bake stands. The ROOT and
        /// BPM tags <c>Tools/MusicBake --sfx --music</c> writes are no longer read: they tuned the star chime to the
        /// recording (#158), and the chime has had a fixed key of its own since #613.
        /// </summary>
        private static Task<float[]> LoadVictory(string path) => Task.Run(() =>
        {
            try
            {
                byte[] pcm;
                using (Stream file = ShippedFiles.OpenRead(path)) pcm = OggTrack.Decode(file, ProceduralMusic.SAMPLE_RATE);
                float[] samples = new float[pcm.Length / 2];
                for (int i = 0; i < samples.Length; i++)
                    samples[i] = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8)) / 32768f;
                return samples;
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[music] the fanfare recording could not be read: {exception.Message}");
                return null;
            }
        });

        /// <summary>
        /// Decodes one track on a background thread; null, logged, when the file cannot be played. Every track is
        /// started at construction, so they decode side by side while the splash is up — see
        /// <c>Tools/MusicBake --tracks</c> for what that costs. With the music's headroom (#919).
        /// </summary>
        private static Task<byte[]> Load(string path) => Task.Run(() =>
        {
            try
            {
                using Stream file = ShippedFiles.OpenRead(path);
                return OggTrack.DecodeMusic(file, SAMPLE_RATE);
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[music] '{Path.GetFileName(path)}' could not be read: {exception.Message}");
                return null;
            }
        });

        public void Dispose()
        {
            _failed = true;   //so a late Update cannot resurrect it
            _wanted = false;
            _menuCue.Withdraw();
            _pauseCue.Withdraw();

            _voice?.Dispose();
            _retiring?.Dispose();
            _menu?.Dispose();
            _menuTrack?.Dispose();
            _pause?.Dispose();
            _pauseTrack?.Dispose();
            _fanfares.Dispose();
        }
    }
}
