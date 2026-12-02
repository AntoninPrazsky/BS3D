using BS3D.Audio;
using OggVorbisEncoder;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace BS3D.Tools.MusicBake
{
    /// <summary>
    /// Renders the game's procedural compositions to .wav and measures them, and builds the game's music tracks
    /// out of the generated masters (#443).
    /// <para>
    /// It exists because music is the one part of this game that cannot be judged from a screenshot and cannot
    /// comfortably be judged inside the game either: hearing a piece there means playing a level of the right
    /// chapter for two minutes. This writes every piece to a file that opens in any player, and prints the
    /// numbers the pieces are held to beside it — the loudness a switch between two of them must not jump on,
    /// the low band #264 measured a piece out of the set on, the treble band #201 filed a complaint about, and
    /// the two-second envelope that says WHEN a piece arrives, which is the other half of that complaint.
    /// </para>
    /// <para>
    /// <b>--tracks</b> is the other half since #443: the music a level plays is a generated recording now, and
    /// the procedural pieces are the About page's. The masters in <c>Research/AI-Music</c> are 32-bit float and
    /// louder than anything the game's mix was tuned against, with peaks above full scale; this brings each one
    /// to the loudness the procedural piece in its slot measured, holds its peaks under full scale, and writes
    /// it to <c>Game/Music</c> as the Ogg Vorbis <c>GameMusic</c> decodes (#444) — printing the same table, so
    /// the old and the new sit in one set of numbers. Every track it encodes it also decodes again, through the
    /// game's own <see cref="OggTrack"/>, and says what came back: the length a loop depends on to the frame,
    /// what the codec did at the loop's two edges, how long the game's load of all of them takes, and the largest sample
    /// the codec produced, which has to fit the headroom the game decodes the music with (<see cref="MusicLevels"/>, #919):
    /// the knee keeps the PCM it encodes under full scale, and Ogg Vorbis overshoots it.
    /// </para>
    /// </summary>
    internal static class Program
    {
        private const int SAMPLE_RATE = 44100;

        /// <summary>
        /// How far <see cref="ProceduralMusic.LIMITER_DRIVE"/>'s stored figure may sit from a fresh measurement
        /// before this tool calls it stale (#464). Not zero: two runs of the SAME deterministic render (#229)
        /// should in principle agree exactly, but the summed-square RMS in <c>ComputeDrive</c> is a double
        /// accumulated over several million adds in a different order than whatever produced the stored
        /// figure's own run, so float/double rounding alone earns a hair of slack. A real drift from an edited
        /// composition is orders of magnitude past this.
        /// </summary>
        private const float DRIVE_TOLERANCE = 0.0001f;

        /// <summary>
        /// Where a generated theme is brought to, as combined L+R RMS in dBFS: what the five procedural themes
        /// measure through this tool (−14.9 to −15.2). The game's mix — music under the effects, the fanfare over
        /// the music — was tuned against that level, so a track arriving at it changes nothing about the balance.
        /// </summary>
        private const double THEME_RMS_DB = -15.0;

        /// <summary>The front end's loop measured −19.5: a lobby under a dance floor, and the replacement stays one.</summary>
        private const double MENU_RMS_DB = -19.5;

        /// <summary>
        /// The pause's loop (#668) sits at the lobby's level: it is heard under a menu, as the lobby is, and the owner
        /// asked for calm — the pause must never be louder than the front end it is a page of.
        /// </summary>
        private const double PAUSE_RMS_DB = MENU_RMS_DB;

        /// <summary>
        /// Where the peak shaper starts, −1 dBFS. Above it a sample is bent into the remaining headroom along a
        /// tanh knee, so nothing in the PCM reaches full scale; below it nothing is touched. It is memoryless — the same
        /// curve on every sample — which is what keeps a loop's seam exactly as seamless as the master's.
        /// <b>That holds for the PCM only (#919):</b> Ogg Vorbis overshoots what it is given, up to +0.90 dBFS on the shipped
        /// set, which the game's decode headroom (<see cref="MusicLevels.DECODE_HEADROOM_DB"/>) absorbs and
        /// <see cref="OvershootRefusal"/> holds every encode to.
        /// </summary>
        private const float KNEE = 0.891f;

        /// <summary>
        /// The Vorbis quality the tracks are encoded at, on libvorbis's scale of −0.1 to 1 (oggenc's <c>-q</c> over
        /// ten). <c>--quality</c> overrides it for a trial run, up to <see cref="OGG_QUALITY_LIMIT"/>. The highest the
        /// encoder gets right, rather than a listening choice: under the limit OggVorbisEncoder matched libvorbis at
        /// the same setting in size, in signal-to-noise ratio, and within 0.4 dB of it in each of the six bands the
        /// table reports (#444, all 11 tracks at 0.5 and 0.59, worst track per band).
        /// </summary>
        private const float OGG_QUALITY = 0.59f;

        /// <summary>
        /// Where OggVorbisEncoder 1.2.2 goes wrong, refused rather than written. From quality 0.6 its stereo setup
        /// switches to the coupled high residue, and that table is a copy of the low one (its upstream PR #24, open
        /// as of 2026-09-16): at 0.8 the tracks came back with a median signal-to-noise ratio of 9 dB where
        /// libvorbis gives 32, the damage all under 2 kHz, where this music keeps nearly all of its energy.
        /// </summary>
        private const float OGG_QUALITY_LIMIT = 0.6f;

        /// <summary>How much of a track the encoder is handed at a time: a second of audio.</summary>
        private const int OGG_CHUNK_FRAMES = 48000;

        /// <summary>The rate <c>GameMusic</c> decodes its tracks at (its <c>SAMPLE_RATE</c>), which <c>--shipped</c> reads them back at.</summary>
        private const int TRACK_RATE = 48000;

        //A recording may not fall silent for longer than this (#772): lunar-idm shipped with an 18.25 s breakdown at
        //-40 to -62 dBFS in the middle of its loop, its drums layer silent with it, and a level on the Moon that rotated
        //onto it played a quarter of every minute in silence - "in some levels on the Moon no music plays". Measured in
        //quarter-second windows of the mono fold, round the loop (a quiet tail runs on into a quiet head). The limit sits
        //over the longest deliberate-sounding breaks the rest of the music has (5.75 s at mirage-electronica's opening, 5
        //s near magma-doom's end, both left to the owner's ear in #772) and far under the hole it exists for.
        private const double QUIET_DBFS = -35.0;
        private const double QUIET_WINDOW_SECONDS = 0.25;
        private const double QUIET_LIMIT_SECONDS = 6.0;

        //A loop may not click where its end meets its start (#1289): how far the wave bends there against the most it bends
        //within WRAP_FRAMES either side. Five shipped drums layers had a step of 0.8 to 2.8 % of full scale at their wrap, so
        //the recording clicked once a loop while its drums were turned down, and read 3.7 to 19.1; what the codec alone leaves
        //at a wrap reads 4.1 at the most (nebula-piano).
        private const int WRAP_FRAMES = 960;
        private const double CLICK_LIMIT = 5.0;

        //The limits the refusals read: the constants, unless --gate-scale tightens them for CI's "seen to fire" check
        //(BestPractices §10), which asks the gate to refuse real recordings and fails the build if it does not
        private static double _quietLimitSeconds = QUIET_LIMIT_SECONDS;
        private static float _peakLimit = MusicLevels.MAX_CODEC_PEAK;
        private static double _clickLimit = CLICK_LIMIT;

        //The generated sound effects (#482): the game's effects are baked at 44.1 kHz (ProceduralAudio.SAMPLE_RATE), and
        //a render that is not is refused rather than resampled here. The file is written at a sane peak; the loudness
        //law is the game's own at load, so a chosen sound is stored as it was chosen.
        private const int SFX_RATE = 44100;
        private const float SFX_PEAK = 0.9f;

        /// <summary>
        /// How many frames at each end of a track are held to the rest of it in the loop-edge check, about 43 ms:
        /// the stretch either side of the wrap in which a codec that treats a file's edges worse than its body
        /// would show it.
        /// </summary>
        private const int EDGE_FRAMES = 2048;

        /// <summary>
        /// How much of a track the alignment check matches against its master: a second. A shorter stretch can
        /// lie — 8192 frames of Nocturne's opening, a sustained low note, matched best 726 frames out (a period of
        /// about 66 Hz) on a decode that was exact, as a second-long window then confirmed.
        /// </summary>
        private const int LAG_WINDOW_FRAMES = 48000;

        /// <summary>
        /// Which masters are tracks, by NAME (#486; a table of eleven rows until then): <c>theme-&lt;track&gt;.wav</c>
        /// becomes <c>Game/Music/&lt;track&gt;.ogg</c> at the themes' loudness, and the two masters named here become
        /// the front end's loop and the pause's (#668), both at the lobby's. Anything else in a masters folder — a reference render, a rejected
        /// take — is left alone. The game groups the files it finds into families by the name before the first
        /// dash (<c>ember-punk-03.ogg</c> is <c>ember</c>'s), so a new family or a new variant is a master with the
        /// right name and nothing here or in the game.
        /// </summary>
        private const string THEME_MASTER_PREFIX = "theme-";
        private const string MENU_MASTER = "menu-loop-v2";
        private const string MENU_TRACK = "menu";

        //The pause's loop (#668): the master named here becomes Game/Music/pause.ogg, which GameMusic keeps out of the
        //families and plays under the pause page
        private const string PAUSE_MASTER = "pause-loop";
        private const string PAUSE_TRACK = "pause";

        /// <summary>
        /// The tracks a masters folder holds, by the rule above: the master's path, the track it becomes and the
        /// loudness it is brought to. <c>Research/AI-Music</c> is always read; <c>--masters &lt;dir&gt;</c> adds a
        /// folder outside the repository, which is where the generated families' float masters live (#486) — at
        /// twenty-odd megabytes each, a hundred of them do not belong in a public git history, and the .ogg the
        /// game plays is the artefact. Sorted by track name, so the report and the serials are stable.
        /// </summary>
        private static List<(string Path, string Track, double RmsDb)> FindMasters(IEnumerable<string> folders, string only)
        {
            List<(string Path, string Track, double RmsDb)> found = new();

            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;

                foreach (string path in Directory.GetFiles(folder, "*.wav"))
                {
                    string stem = Path.GetFileNameWithoutExtension(path);

                    //generate-music.ps1 -Loop keeps the untouched render beside the loop as <name>.raw.wav; a dot in
                    //the stem is that file, not a track (the first bake wrote ten bloom-*.raw.ogg beside the ten loops)
                    if (stem.Contains('.')) continue;

                    string track;
                    double rmsDb;

                    if (string.Equals(stem, MENU_MASTER, StringComparison.OrdinalIgnoreCase)) { track = MENU_TRACK; rmsDb = MENU_RMS_DB; }
                    else if (string.Equals(stem, PAUSE_MASTER, StringComparison.OrdinalIgnoreCase)) { track = PAUSE_TRACK; rmsDb = PAUSE_RMS_DB; }
                    else if (stem.StartsWith(THEME_MASTER_PREFIX, StringComparison.OrdinalIgnoreCase) && stem.Length > THEME_MASTER_PREFIX.Length)
                    {
                        track = stem.Substring(THEME_MASTER_PREFIX.Length).ToLowerInvariant();
                        rmsDb = THEME_RMS_DB;
                    }
                    else continue;

                    if (only != null && !track.StartsWith(only, StringComparison.OrdinalIgnoreCase)) continue;

                    found.Add((path, track, rmsDb));
                }
            }

            found.Sort((a, b) => string.CompareOrdinal(a.Track, b.Track));
            return found;
        }

        /// <summary>
        /// The trim a recording's committed sidecar asks of the bake, in dB (0 when it names none):
        /// <c>"bake": { "trim_db": -1.0, "why": "…" }</c> in <c>Research/AI-Music/theme-&lt;track&gt;.json</c>. It is
        /// for a master so peaky that the themes' loudness lifts its peaks over full scale, where the knee can only
        /// press them into runs at the top of its curve and the Vorbis decode overshoots further: <c>mural-mbira</c>
        /// (crest factor 16.2 dB) put 205 samples over full scale that way and decoded to 14 runs at 0.98 of it
        /// (#706). The trim lives in the sidecar rather than here so it belongs to the recording: a regenerated
        /// recording's new sidecar starts without it. Only a cut is accepted (−6 to 0 dB); anything else is reported
        /// and ignored, since a boost would push more of the master into the knee.
        /// </summary>
        private static double SidecarTrimDb(string masters, string track)
        {
            string sidecar = Path.Combine(masters, THEME_MASTER_PREFIX + track + ".json");
            if (!File.Exists(sidecar)) return 0;

            JsonDocument parsed;
            try { parsed = JsonDocument.Parse(File.ReadAllText(sidecar)); }
            catch (JsonException e)
            {
                Console.WriteLine($"  ⚠ {Path.GetFileName(sidecar)}: not valid JSON ({e.Message}) - no trim read");
                return 0;
            }

            using JsonDocument doc = parsed;
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("bake", out JsonElement bake)
                || bake.ValueKind != JsonValueKind.Object
                || !bake.TryGetProperty("trim_db", out JsonElement trim)) return 0;

            if (trim.ValueKind == JsonValueKind.Number && trim.TryGetDouble(out double db) && db is >= -6.0 and <= 0.0) return db;

            Console.WriteLine($"  ⚠ {Path.GetFileName(sidecar)}: bake.trim_db {trim.GetRawText()} is not a cut of at most 6 dB - ignored");
            return 0;
        }

        /// <summary>
        /// A serial the file's bytes can be reproduced from — a string's hash code changes per process in .NET, and
        /// a position in a list changes when a master is added before it, which is what the tracks' serials were
        /// until #486 (so the eleven existing tracks re-encoded once, to bytes that no longer move).
        /// </summary>
        private static int SerialFor(string name)
        {
            int serial = 0x1000;
            foreach (char c in name) serial = unchecked(serial * 31 + c);
            return serial;
        }

        private static int Main(string[] args)
        {
            string outDir = "MusicBake";
            bool write = true;
            bool tracks = false;
            bool shipped = false;
            float quality = OGG_QUALITY;
            string only = null;
            string extraMasters = null;
            string onlyTracks = null;
            string sfxWav = null, sfxName = null;
            string drumsWav = null, drumsTrack = null;
            bool sfxMusic = false;
            int sfxRoot = -1;
            float sfxBpm = 0f;

            //Every argument is read before anything runs: "--tracks --no-write" used to start writing the moment
            //"--tracks" was reached, with the flag after it never seen
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];

                if (Is(arg, "--out") && i + 1 < args.Length) outDir = args[++i];
                else if (Is(arg, "--theme") && i + 1 < args.Length) only = args[++i];
                else if (Is(arg, "--no-write")) write = false;
                else if (Is(arg, "--tracks")) tracks = true;
                else if (Is(arg, "--shipped")) shipped = true;
                else if (Is(arg, "--masters") && i + 1 < args.Length) extraMasters = args[++i];
                else if (Is(arg, "--only") && i + 1 < args.Length) onlyTracks = args[++i];
                else if (Is(arg, "--sfx") && i + 2 < args.Length) { sfxWav = args[++i]; sfxName = args[++i]; }
                else if (Is(arg, "--drums") && i + 2 < args.Length) { drumsWav = args[++i]; drumsTrack = args[++i]; }
                else if (Is(arg, "--music")) sfxMusic = true;
                else if (Is(arg, "--root") && i + 1 < args.Length && int.TryParse(args[++i], out sfxRoot)) continue;
                else if (Is(arg, "--bpm") && i + 1 < args.Length
                    && float.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out sfxBpm)) continue;
                else if (Is(arg, "--quality") && i + 1 < args.Length
                    && float.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out quality)
                    && quality >= -0.1f && quality < OGG_QUALITY_LIMIT) continue;
                else if (Is(arg, "--gate-scale") && i + 1 < args.Length
                    && float.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out float scale)
                    && scale > 0f && scale <= 1f)
                {
                    //Testing only: CI's "seen to fire" check tightens every refusal limit by the factor and expects
                    //real recordings to be refused (BestPractices §10)
                    _peakLimit = MusicLevels.MAX_CODEC_PEAK * scale;
                    _quietLimitSeconds = QUIET_LIMIT_SECONDS * scale;
                    _clickLimit = CLICK_LIMIT * scale;
                    Console.WriteLine(FormattableString.Invariant(
                        $"[gate] limits scaled by {scale}: post-codec peak {Db(_peakLimit):+0.00;-0.00} dBFS, silence {_quietLimitSeconds:0.##} s, click {_clickLimit:0.##}x (a test of the refusals, not a bake)"));
                }
                else
                {
                    Console.WriteLine("usage: MusicBake [--out <dir>] [--theme <name>] [--no-write] | --tracks [--masters <dir>] [--only <prefix>] [--quality <-0.1..0.59>] [--no-write] | --shipped [--only <prefix>] [--gate-scale <0..1>] | --sfx <wav> <name> [--music [--root <midi>] [--bpm <n>]] [--no-write] | --drums <wav> <recording> [--no-write]");
                    return 2;
                }
            }

            //#467: every table carries a loudness column, read off a meter that has just been held to its standard
            if (sfxWav == null && drumsWav == null && !CheckMeter())
            {
                Console.WriteLine("The loudness meter is off its standard (above), so its lufs column would lie.");
                return 5;
            }

            if (shipped) return MeasureShipped(onlyTracks);
            if (tracks) return BuildTracks(write, quality, extraMasters, onlyTracks);
            if (sfxWav != null) return BuildSfx(sfxWav, sfxName, write, quality, sfxMusic, sfxRoot, sfxBpm);
            if (drumsWav != null) return BuildDrums(drumsWav, drumsTrack, write, quality);

            if (write) Directory.CreateDirectory(outDir);

            List<string> names = new();

            foreach (MusicTheme theme in Enum.GetValues<MusicTheme>())
                if (only == null || Is(only, theme.ToString())) names.Add(theme.ToString());

            if (only == null || Is(only, "menu")) names.Add("Menu");

            Console.WriteLine("piece            secs  bake  entry   peak    rms   lufs   bal  mono | <100 100-200 200-500  500-2k   2k-6k    6k+ |  head   tail");

            bool driveOk = true;
            bool streamOk = true;

            foreach (string name in names)
            {
                bool menu = Is(name, "Menu");

                Stopwatch clock = Stopwatch.StartNew();

                float[] mix = menu
                    ? ProceduralMusic.RenderMenu(out float drive)
                    : ProceduralMusic.Render(Enum.Parse<MusicTheme>(name), out drive);

                clock.Stop();

                //Where a LEVEL comes in on the piece (#201). The front end's loop has no entry of its own —
                //it is a lobby, and it plays from the top.
                double entry = menu
                    ? -1
                    : ProceduralMusic.EntryOffset(Enum.Parse<MusicTheme>(name)) / 4.0 / SAMPLE_RATE;

                Report(Console.Out, name, mix, SAMPLE_RATE, clock.Elapsed.TotalMilliseconds, entry);

                //#464: a streamed render cannot compute this live, so it plays back a stored figure instead —
                //here is where that figure gets checked. Menu is baked too, at the table's last slot, for the
                //day someone streams it, even though nothing reads it yet (see BakeMenu's own remarks on why
                //not) — checked all the same, since a stored figure nobody checks is worse than none.
                {
                    int index = menu ? ProceduralMusic.LIMITER_DRIVE.Length - 1 : (int)Enum.Parse<MusicTheme>(name);
                    float stored = ProceduralMusic.LIMITER_DRIVE[index];
                    float driveError = MathF.Abs(drive - stored) / MathF.Max(drive, 1e-6f);

                    if (driveError > DRIVE_TOLERANCE)
                    {
                        Console.WriteLine($"  ⚠ drive: measured {drive:F6}, LIMITER_DRIVE[{index}] stores {stored:F6} ({driveError * 100:F2}% off) — re-bake it");
                        driveOk = false;
                    }
                }

                //#464's other half, checked here too: a STREAMED render of the same piece — driven a bar at a
                //time behind its margin, the tail at the end — has to come out as the one-shot render did, or the
                //About page plays something this tool never measured. To within one 16-bit step rather than to
                //the bit: the streamed render drives by the stored figure and the one-shot by its own fresh one,
                //which agree to DRIVE_TOLERANCE and not exactly. A bar left undriven, driven twice, or published
                //before it was finished would show as whole samples off, never as a single step.
                if (!menu)
                {
                    RenderProgress progress = new();
                    float[] streamed = ProceduralMusic.Render(Enum.Parse<MusicTheme>(name), out _, progress);

                    int worst = 0, differing = 0;
                    if (streamed.Length != mix.Length || progress.SafeFrames != streamed.Length / 2) worst = int.MaxValue;
                    else
                    {
                        byte[] a = ProceduralMusic.ToPcm(mix), b = ProceduralMusic.ToPcm(streamed);
                        for (int i = 0; i < a.Length; i += 2)
                        {
                            int d = Math.Abs((short)(a[i] | (a[i + 1] << 8)) - (short)(b[i] | (b[i + 1] << 8)));
                            if (d == 0) continue;
                            differing++;
                            if (d > worst) worst = d;
                        }
                    }

                    Console.WriteLine(worst == 0
                        ? "  stream: identical to the one-shot render"
                        : worst == int.MaxValue
                            ? $"  ⚠ stream: {streamed.Length} samples against {mix.Length}, {progress.SafeFrames} frames published"
                            : $"  stream: within {worst} step{(worst == 1 ? "" : "s")} of 16-bit on {differing} of {mix.Length} samples");

                    if (worst > 1) streamOk = false;
                }

                if (write) WriteWav(Path.Combine(outDir, $"{name.ToLowerInvariant()}.wav"), mix, SAMPLE_RATE);
            }

            if (!driveOk)
            {
                Console.WriteLine("\nLIMITER_DRIVE is stale against at least one piece above — a streamed render of it would use the wrong gain.");
                return 3;
            }

            if (!streamOk)
            {
                Console.WriteLine("\nA streamed render above is not the one-shot render — the About page would play something this tool never measured.");
                return 4;
            }

            if (write) Console.WriteLine($"\nWritten to {Path.GetFullPath(outDir)}");

            return 0;
        }

        /// <summary>
        /// One generated sound effect (#482) → <c>Game/Sfx/&lt;name&gt;.ogg</c>. The render is read as a master is,
        /// mixed to <b>mono</b> — the game's effects are placed by <c>Apply3D</c>, which takes a mono source — peak-normalised
        /// to <see cref="SFX_PEAK"/>, written through the same encoder as a track and decoded straight back through the
        /// game's decoder, as a track is, so the length is proved to survive. It is stereo on disk with both channels the
        /// one signal, because the encoder and <see cref="OggTrack.Decode(Stream, int)"/> are stereo-only and a second
        /// channel of a two-second sound costs nothing; the game reads one channel back (<c>ProceduralAudio.TryLoadSfx</c>).
        /// </summary>
        private static int BuildSfx(string wavPath, string name, bool write, float quality, bool music, int rootOverride, float bpmOverride)
        {
            string repo = FindRepo();
            if (repo == null)
            {
                Console.WriteLine("MusicBake --sfx: run from inside the repository (no Game.sln with a docs folder above it)");
                return 1;
            }
            if (!File.Exists(wavPath))
            {
                Console.WriteLine($"MusicBake --sfx: missing {wavPath}");
                return 1;
            }

            (float[] mix, int rate) = ReadWav(wavPath);
            if (rate != SFX_RATE)
            {
                Console.WriteLine($"MusicBake --sfx: {wavPath} is {rate} Hz and the game's effects are {SFX_RATE} Hz");
                return 1;
            }

            int frames = mix.Length / 2;
            float[] mono = new float[frames];
            float peak = 0f;
            for (int f = 0; f < frames; f++)
            {
                mono[f] = (mix[f * 2] + mix[f * 2 + 1]) * 0.5f;
                peak = Math.Max(peak, Math.Abs(music ? mix[f * 2] : mono[f]));
                if (music) peak = Math.Max(peak, Math.Abs(mix[f * 2 + 1]));
            }

            //A sound is mono for Apply3D; a piece of MUSIC (--music: the victory fanfare, #482) keeps its stereo image and
            //carries the key and tempo the star chime tunes to, measured here or given on the command line
            float[] dup = new float[frames * 2];
            if (music)
            {
                for (int i = 0; i < dup.Length; i++) dup[i] = peak > 1e-6f ? mix[i] * SFX_PEAK / peak : mix[i];
            }
            else
            {
                if (peak > 1e-6f) for (int f = 0; f < frames; f++) mono[f] *= SFX_PEAK / peak;
                for (int f = 0; f < frames; f++) dup[f * 2] = dup[f * 2 + 1] = mono[f];
            }

            double sum = 0;
            foreach (float s in mono) sum += (double)s * s;
            double rms = Math.Sqrt(sum / Math.Max(1, frames)) * (peak > 1e-6f ? SFX_PEAK / peak : 1f);

            List<(string Name, string Value)> tags = new();
            string shape = "";
            if (music)
            {
                (int root, float bpm, string keys) = EstimateKeyAndTempo(mono, rate);
                if (rootOverride >= 0) root = rootOverride;
                if (bpmOverride > 0f) bpm = bpmOverride;
                tags.Add(("ROOT", root.ToString(CultureInfo.InvariantCulture)));
                tags.Add(("BPM", bpm.ToString("F1", CultureInfo.InvariantCulture)));
                shape = $"  ROOT {root} ({NoteName(root)}) BPM {bpm:F1} [{keys}]";
            }

            byte[] ogg = EncodeOgg(dup, rate, quality, SerialFor(name), title: name, tags);

            string dir = Path.Combine(repo, "Game", "Sfx");
            string path = Path.Combine(dir, name + ".ogg");
            if (write)
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, ogg);
            }

            int back = OggTrack.Decode(new MemoryStream(ogg), rate).Length / 4;
            Console.WriteLine($"{name,-16} {frames / (double)rate,5:F2} s  peak {SFX_PEAK:F2}  rms {Db(rms),6:F1} dBFS  crest {SFX_PEAK / rms,5:F2}"
                + $"  ogg {ogg.Length / 1024.0,6:F1} KB  decoded {back} of {frames} frames"
                + (back == frames ? "" : "  LENGTH DIFFERS") + shape + (write ? "  -> " + path : "  (not written)"));
            return back == frames ? 0 : 1;
        }

        /// <summary>
        /// One recording's drums (#495) -> <c>Game/Music/Drums/&lt;recording&gt;.ogg</c>, the layer the game turns down while
        /// the cluster hangs safely high. The stem comes from <c>Tools/Generation/separate-drums.py</c>, which
        /// separates the SHIPPED recording, so it is aligned to it sample for sample and has to be exactly as long: the
        /// game plays <c>full - (1 - g) * drums</c> and a stem a frame off would leave every hit twice. Nothing is
        /// normalised - its level IS its place in the mix - but it is stored at <see cref="DrumLayer.STORED_SCALE"/>,
        /// because a separated stem can peak over full scale where its mix does not; a peak still over it is refused, and so is
        /// a layer that clicks at its wrap (<see cref="ClickRefusal"/>).
        /// Written through the tracks' encoder and decoded straight back, as a track is, so the length is proved to survive,
        /// and the line says how loud the drums are and how loud the recording is without them.
        /// </summary>
        private static int BuildDrums(string wavPath, string recording, bool write, float quality)
        {
            string repo = FindRepo();
            if (repo == null)
            {
                Console.WriteLine("MusicBake --drums: run from inside the repository (no Game.sln with a docs folder above it)");
                return 1;
            }

            string trackPath = Path.Combine(repo, "Game", "Music", recording + ".ogg");
            if (!File.Exists(trackPath) || !File.Exists(wavPath))
            {
                Console.WriteLine($"MusicBake --drums: missing {(File.Exists(trackPath) ? wavPath : trackPath)}");
                return 1;
            }

            byte[] full = OggTrack.Decode(trackPath, TRACK_RATE);
            int frames = full.Length / 4;

            float[] stem;
            int rate;
            try
            {
                (stem, rate) = ReadWav(wavPath);
            }
            catch (InvalidDataException exception)
            {
                Console.WriteLine($"MusicBake --drums: {exception.Message}");
                return 1;
            }

            if (rate != TRACK_RATE || stem.Length / 2 != frames)
            {
                Console.WriteLine($"MusicBake --drums: {wavPath} is {stem.Length / 2} frames at {rate} Hz, the recording {frames} at {TRACK_RATE}");
                return 1;
            }

            float peak = 0f;
            for (int i = 0; i < stem.Length; i++)
            {
                stem[i] *= DrumLayer.STORED_SCALE;
                peak = Math.Max(peak, Math.Abs(stem[i]));
            }

            if (peak >= 1f)
            {
                Console.WriteLine($"MusicBake --drums: the stem peaks at {peak / DrumLayer.STORED_SCALE:F3}, over even its stored scale");
                return 1;
            }

            byte[] ogg = EncodeOgg(stem, rate, quality, SerialFor("drums-" + recording), title: recording + " (drums)");

            string dir = Path.Combine(repo, "Game", "Music", "Drums");
            string path = Path.Combine(dir, recording + ".ogg");

            //Everything is judged on the encoded bytes in memory, and only a layer that passes is written: a rebake whose
            //calm mix clips must not overwrite the good layer that is there (the review of #495)
            byte[] back = OggTrack.Decode(new MemoryStream(ogg), rate);

            //The recording, its drums and the two told apart, as the decoder hands them to the game - and the calmest
            //mix the game plays, whose peak is the one the layer can push over full scale
            double fullSum = 0, drumSum = 0, restSum = 0, calmPeak = 0;
            int samples = Math.Min(full.Length, back.Length) / 2;
            for (int i = 0; i < samples; i++)
            {
                double f = (short)(full[i * 2] | (full[i * 2 + 1] << 8)) / 32768.0;
                double d = (short)(back[i * 2] | (back[i * 2 + 1] << 8)) / 32768.0 / DrumLayer.STORED_SCALE;
                fullSum += f * f;
                drumSum += d * d;
                restSum += (f - d) * (f - d);
                calmPeak = Math.Max(calmPeak, Math.Abs(f - (1 - DrumLayer.CALM_GAIN) * d));
            }

            double n = Math.Max(1, samples);
            string click = back.Length == full.Length ? ClickRefusal(recording, full, back) : null;
            bool good = back.Length / 4 == frames && calmPeak < 1 && click == null;

            Console.WriteLine($"{recording,-20} {frames / (double)rate,6:F2} s  full {Db(Math.Sqrt(fullSum / n)),6:F1}  drums {Db(Math.Sqrt(drumSum / n)),6:F1}"
                + $"  without {Db(Math.Sqrt(restSum / n)),6:F1} dBFS  peak {peak / DrumLayer.STORED_SCALE:F2}  ogg {ogg.Length / 1024.0,7:F1} KB  decoded {back.Length / 4} of {frames} frames"
                + $"  calm peak {calmPeak:F2}"
                + (back.Length / 4 == frames ? "" : "  LENGTH DIFFERS") + (calmPeak < 1 ? "" : "  CLIPS WHEN CALM")
                + (good && write ? "  -> " + path : "  (not written)"));
            if (click != null) Console.WriteLine("                 " + click);

            if (good && write)
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, ogg);
            }

            return good ? 0 : 1;
        }

        private static readonly string[] NOTE_NAMES = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        private static string NoteName(int midi) => NOTE_NAMES[((midi % 12) + 12) % 12] + (midi / 12 - 1);

        //Krumhansl-Kessler major key profile: how much each scale degree, from the tonic, belongs to a major key
        private static readonly double[] MAJOR_PROFILE = { 6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88 };

        /// <summary>
        /// The key and the tempo of a short piece, for the tags the fanfare's file carries (#482). The key: a chroma
        /// over the whole piece — every FFT bin between 80 Hz and 2 kHz folded onto its pitch class, weighted by its
        /// magnitude — correlated with the major profile at each of the twelve roots, the best taken, written as the
        /// MIDI note in the fourth octave (C4 = 60, where the baked victory sits). The tempo: the onset strength (the
        /// positive spectral flux per hop) autocorrelated over 70–180 BPM, the strongest lag taken. Both are estimates
        /// from a few seconds of brass — the printout names the runners-up, and <c>--root</c>/<c>--bpm</c> override them.
        /// </summary>
        private static (int Root, float Bpm, string Candidates) EstimateKeyAndTempo(float[] mono, int rate)
        {
            const int Window = 4096, Hop = 1024;
            int bins = Window / 2;
            double[] chroma = new double[12];
            double[] re = new double[Window], im = new double[Window], previous = new double[bins];
            List<double> onset = new();

            for (int at = 0; at + Window <= mono.Length; at += Hop)
            {
                for (int i = 0; i < Window; i++)
                {
                    double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (Window - 1));
                    re[i] = mono[at + i] * w;
                    im[i] = 0;
                }
                Spectrum.Fft(re, im);

                double flux = 0;
                for (int k = 1; k < bins; k++)
                {
                    double magnitude = Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
                    double frequency = k * (double)rate / Window;
                    if (frequency >= 80 && frequency <= 2000)
                    {
                        int pitchClass = (((int)Math.Round(12 * Math.Log2(frequency / 440.0)) + 9) % 12 + 12) % 12;
                        chroma[pitchClass] += magnitude;
                    }
                    double rise = magnitude - previous[k];
                    if (rise > 0) flux += rise;
                    previous[k] = magnitude;
                }
                onset.Add(flux);
            }

            //The key: Pearson correlation of the chroma against the profile rotated to each root
            double chromaMean = chroma.Average(), profileMean = MAJOR_PROFILE.Average();
            var scores = new List<(int Root, double Score)>();
            for (int root = 0; root < 12; root++)
            {
                double dot = 0, cc = 0, pp = 0;
                for (int i = 0; i < 12; i++)
                {
                    double c = chroma[(root + i) % 12] - chromaMean, q = MAJOR_PROFILE[i] - profileMean;
                    dot += c * q; cc += c * c; pp += q * q;
                }
                scores.Add((root, cc > 0 ? dot / Math.Sqrt(cc * pp) : 0));
            }
            scores.Sort((a, b) => b.Score.CompareTo(a.Score));

            //The tempo: autocorrelation of the onset strength over the lags of 70–180 BPM
            double hopSeconds = Hop / (double)rate;
            double onsetMean = onset.Count > 0 ? onset.Average() : 0;
            int lagMin = (int)Math.Round(60.0 / 180.0 / hopSeconds), lagMax = (int)Math.Round(60.0 / 70.0 / hopSeconds);
            double bestScore = double.MinValue; int bestLag = lagMin;
            for (int lag = lagMin; lag <= Math.Min(lagMax, onset.Count - 2); lag++)
            {
                double s = 0; int n = 0;
                for (int i = lag; i < onset.Count; i++) { s += (onset[i] - onsetMean) * (onset[i - lag] - onsetMean); n++; }
                s = n > 0 ? s / n : 0;
                if (s > bestScore) { bestScore = s; bestLag = lag; }
            }
            float bpm = (float)(60.0 / (bestLag * hopSeconds));

            string candidates = string.Join(" ", scores.Take(3).Select(s => $"{NOTE_NAMES[s.Root]}:{s.Score:F2}"));
            return (60 + scores[0].Root, bpm, candidates);
        }

        private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The table for the tracks the game ships, read back the way the game reads them (#467): every
        /// <c>Game/Music/*.ogg</c> decoded through <see cref="OggTrack"/> at <see cref="TRACK_RATE"/>, <c>--only</c>
        /// narrowing it by prefix, and under the table the loudness range across them. It needs no masters — since
        /// #486 most of those live outside the repository, on the machine that generated them — so it is the one way
        /// to put every track in one table on any machine. The "bake" column is the decode time.
        /// </summary>
        private static int MeasureShipped(string only)
        {
            string repo = FindRepo();
            if (repo == null)
            {
                Console.WriteLine("MusicBake --shipped: run from inside the repository (no Game.sln with a docs folder above it)");
                return 1;
            }

            string dir = Path.Combine(repo, "Game", "Music");
            List<string> files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.ogg").ToList() : new();
            files.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(a), Path.GetFileName(b)));

            if (only != null) files.RemoveAll(f => !Path.GetFileName(f).StartsWith(only, StringComparison.OrdinalIgnoreCase));
            if (files.Count == 0)
            {
                Console.WriteLine($"MusicBake --shipped: no track in {dir}" + (only != null ? $" for --only {only}" : ""));
                return 1;
            }

            Console.WriteLine("track            secs  bake  entry   peak    rms   lufs   bal  mono | <100 100-200 200-500  500-2k   2k-6k    6k+ |  head   tail");

            List<(string Track, double Lufs)> themes = new();
            bool read = true;
            float highestPeak = 0f;
            string highestTrack = null;
            int overshooting = 0;

            //Each recording by itself, several at once and printed in their order (#1251): the decode is the whole cost, and it
            //is CI's minute twice over. A decoded loop and its layer are about a hundred megabytes, so no more than eight
            foreach ((string track, string lines, bool holds, double lufs, float codecPeak) in files.AsParallel().AsOrdered()
                .WithDegreeOfParallelism(Math.Min(8, Environment.ProcessorCount)).Select(path => MeasureShippedTrack(dir, path)))
            {
                Console.Write(lines);
                read &= holds;

                if (codecPeak > highestPeak)
                {
                    highestPeak = codecPeak;
                    highestTrack = track;
                }

                if (codecPeak > 1f) overshooting++;

                //The front end's loop is a lobby, brought to its own lower level on purpose, so it is not in the range
                if (!Is(track, MENU_TRACK) && !double.IsNegativeInfinity(lufs)) themes.Add((track, lufs));
            }

            if (themes.Count > 0)
            {
                themes.Sort((a, b) => a.Lufs.CompareTo(b.Lufs));
                double median = themes.Count % 2 == 1
                    ? themes[themes.Count / 2].Lufs
                    : (themes[themes.Count / 2 - 1].Lufs + themes[themes.Count / 2].Lufs) / 2;

                Console.WriteLine($"\n{themes.Count} themes: {themes[0].Lufs:0.0} to {themes[^1].Lufs:0.0} LUFS, a spread of "
                    + $"{themes[^1].Lufs - themes[0].Lufs:0.0} LU, median {median:0.0}; the quietest {themes[0].Track}, the loudest {themes[^1].Track}");
            }

            //The post-codec peak (#919): the table's own peak column is the decoded 16 bits, which the decoder's clip cut at full scale
            if (highestTrack != null)
                Console.WriteLine($"Post-codec peak: {overshooting} of {files.Count} over full scale before any gain; the highest {Db(highestPeak):+0.00} dBFS ({highestTrack}), "
                    + $"against the +{Db(MusicLevels.MAX_CODEC_PEAK):0.00} the game's {MusicLevels.DECODE_HEADROOM_DB:0.0} dB decode headroom absorbs");

            return read ? 0 : 1;
        }

        /// <summary>One recording of <see cref="MeasureShipped"/>'s table: its lines, and whether it is fit to ship.</summary>
        private static (string Track, string Lines, bool Holds, double Lufs, float CodecPeak) MeasureShippedTrack(string dir, string path)
        {
            string track = Path.GetFileNameWithoutExtension(path);
            using StringWriter lines = new();

            Stopwatch clock = Stopwatch.StartNew();
            byte[] pcm;
            float codecPeak;

            try
            {
                //At unity, as the table has always read them, and with the peak the codec made (#919)
                using FileStream file = File.OpenRead(path);
                pcm = OggTrack.Decode(file, TRACK_RATE, 1f, out codecPeak);
            }
            catch (Exception exception)
            {
                return (track, $"{track,-14} could not be read: {exception.Message}{Environment.NewLine}", false, double.NegativeInfinity, 0f);
            }

            float[] mix = new float[pcm.Length / 2];
            for (int i = 0; i < mix.Length; i++) mix[i] = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8)) / 32768f;

            clock.Stop();

            double lufs = Report(lines, track, mix, TRACK_RATE, clock.Elapsed.TotalMilliseconds, -1);

            //A shipped track that falls silent too long fails the run (#772), one the game's decode headroom cannot hold
            //(#919), and one that clicks where its loop begins again, by itself or with its drums turned down (#1289)
            string layer = Path.Combine(dir, "Drums", track + ".ogg");
            string click = ClickRefusal(track, pcm, null);
            if (click == null && File.Exists(layer)) click = ClickRefusal(track, pcm, OggTrack.Decode(layer, TRACK_RATE));

            bool holds = true;
            foreach (string refusal in new[] { QuietRefusal(track, mix, TRACK_RATE), OvershootRefusal(track, codecPeak), click })
            {
                if (refusal == null) continue;
                lines.WriteLine("                 " + refusal);
                holds = false;
            }

            return (track, lines.ToString(), holds, lufs, codecPeak);
        }

        /// <summary>
        /// Builds <c>Game/Music</c> from the masters: each brought to its loudness (less any trim its sidecar names,
        /// <see cref="SidecarTrimDb"/>), its peaks shaped under full
        /// scale, encoded as Ogg Vorbis at <paramref name="quality"/> and the master's own rate, then decoded again
        /// through <see cref="OggTrack"/> and checked. <paramref name="write"/> false measures without writing. The
        /// table's "bake" column is the processing time and "entry" is empty — a generated loop is cut from its
        /// render's body, so a level opens on it wherever it opens. Exits 1 if any track decodes to a different
        /// length than its master, since that loop would open a gap at every repeat.
        /// </summary>
        private static int BuildTracks(bool write, float quality, string extraMasters, string only)
        {
            string repo = FindRepo();
            if (repo == null)
            {
                Console.WriteLine("MusicBake --tracks: run from inside the repository (no Game.sln with a docs folder above it)");
                return 1;
            }

            string masters = Path.Combine(repo, "Research", "AI-Music");
            string tracks = Path.Combine(repo, "Game", "Music");
            if (write) Directory.CreateDirectory(tracks);

            List<string> folders = new() { masters };
            if (extraMasters != null) folders.Add(extraMasters);

            List<(string Path, string Track, double RmsDb)> found = FindMasters(folders, only);
            if (found.Count == 0)
            {
                Console.WriteLine($"MusicBake --tracks: no master named {THEME_MASTER_PREFIX}*.wav, {MENU_MASTER}.wav or {PAUSE_MASTER}.wav in {string.Join(", ", folders)}"
                    + (only != null ? $" for --only {only}" : ""));
                return 1;
            }

            Console.WriteLine("track            secs  bake  entry   peak    rms   lufs   bal  mono | <100 100-200 200-500  500-2k   2k-6k    6k+ |  head   tail");

            List<byte[]> encoded = new();
            long wavBytes = 0, oggBytes = 0;
            double seconds = 0, decodeMs = 0;
            int trackRate = 0;
            bool framesHold = true;
            bool quietHold = true;
            bool peakHold = true;

            for (int t = 0; t < found.Count; t++)
            {
                (string path, string track, double rmsDb) = found[t];
                string master = Path.GetFileNameWithoutExtension(path);

                Stopwatch clock = Stopwatch.StartNew();

                (float[] mix, int rate) = ReadWav(path);

                double sum = 0;
                foreach (float s in mix) sum += (double)s * s;
                double trimDb = SidecarTrimDb(masters, track);
                double gainDb = rmsDb - Db(Math.Sqrt(sum / mix.Length)) + trimDb;
                float gain = (float)Math.Pow(10, gainDb / 20);

                int shaped = 0;
                for (int i = 0; i < mix.Length; i++)
                {
                    float x = mix[i] * gain;
                    float a = MathF.Abs(x);

                    if (a > KNEE)
                    {
                        x = MathF.CopySign(KNEE + (1f - KNEE) * MathF.Tanh((a - KNEE) / (1f - KNEE)), x);
                        shaped++;
                    }

                    mix[i] = x;
                }

                clock.Stop();

                Report(Console.Out, track, mix, rate, clock.Elapsed.TotalMilliseconds, -1);
                Console.WriteLine($"                 from {master}.wav at {rate} Hz: gain {gainDb:+0.0;-0.0} dB"
                    + (trimDb != 0 ? $" (the sidecar's trim {trimDb:+0.0;-0.0} dB included)" : "") + ", "
                    + $"{100.0 * shaped / mix.Length:0.000} % of samples shaped above -1 dBFS");

                //The serial is fixed per track rather than random, so an unchanged master rebakes to the same bytes
                byte[] ogg = EncodeOgg(mix, rate, quality, SerialFor(track), title: track);

                //At unity and unclipped, so the peak is what the codec made of the PCM it was given (#919)
                Stopwatch decodeClock = Stopwatch.StartNew();
                byte[] decoded = OggTrack.Decode(new MemoryStream(ogg), rate, 1f, out float codecPeak);
                decodeClock.Stop();

                int frames = mix.Length / 2;

                (int clipped, double edgeRatio, double wrapGrowth, int headLag, int tailLag) = CompareDecoded(mix, decoded);

                //A length can come out right with the audio still shifted, so the two ends are placed as well
                bool fits = decoded.Length / 4 == frames && headLag == 0 && tailLag == 0;
                framesHold &= fits;

                double trackSeconds = frames / (double)rate;
                Console.WriteLine($"                 ogg q{quality.ToString("0.0#", CultureInfo.InvariantCulture)}: "
                    + $"{ogg.Length / 1024.0:0} KiB, {ogg.Length * 8 / trackSeconds / 1000:0} kbps, decoded in {decodeClock.Elapsed.TotalMilliseconds:0} ms "
                    + $"to {decoded.Length / 4} of {frames} frames, head {headLag:+0;-0;0} and tail {tailLag:+0;-0;0} frames out{(fits ? "" : " - DOES NOT FIT")}; "
                    + $"{clipped} samples clipped; coding error at the loop edges {edgeRatio:0.00}x the body's; "
                    + $"step across the wrap {wrapGrowth:+0.0000;-0.0000;0.0000} of full scale");

                //The PCM was kept under full scale and the codec brought it back over (#919): how far, against what the game absorbs
                Console.WriteLine($"                 post-codec peak {Db(codecPeak):+0.00;-0.00} dBFS, against the +{Db(MusicLevels.MAX_CODEC_PEAK):0.00} the game's decode headroom absorbs");

                //A master that falls silent too long is not written (#772), nor one whose encode overshoots more than the
                //game's decode absorbs (#919); the run says so and fails
                string silent = QuietRefusal(track, mix, rate);
                if (silent != null)
                {
                    Console.WriteLine("                 " + silent);
                    quietHold = false;
                }

                string overshoot = OvershootRefusal(track, codecPeak);
                if (overshoot != null)
                {
                    Console.WriteLine("                 " + overshoot);
                    peakHold = false;
                }

                if (silent == null && overshoot == null && write) File.WriteAllBytes(Path.Combine(tracks, track + ".ogg"), ogg);

                encoded.Add(ogg);
                wavBytes += 44 + frames * 4L;
                oggBytes += ogg.Length;
                seconds += trackSeconds;
                decodeMs += decodeClock.Elapsed.TotalMilliseconds;
                trackRate = rate;
            }

            //What GameMusic's constructor does: every track handed to the thread pool at once
            Stopwatch together = Stopwatch.StartNew();
            Task[] loads = new Task[encoded.Count];
            for (int i = 0; i < loads.Length; i++)
            {
                byte[] ogg = encoded[i];
                loads[i] = Task.Run(() => OggTrack.DecodeMusic(new MemoryStream(ogg), trackRate));
            }
            Task.WaitAll(loads);
            together.Stop();

            Console.WriteLine($"\n{encoded.Count} tracks, {seconds:0.0} s: {oggBytes / 1048576.0:0.0} MB of Ogg Vorbis against "
                + $"{wavBytes / 1048576.0:0.0} MB as 16-bit .wav ({100.0 * oggBytes / wavBytes:0} %), {oggBytes * 8 / seconds / 1000:0} kbps on average");
            Console.WriteLine($"Decoding took {decodeMs:0} ms one track after another, and {together.Elapsed.TotalMilliseconds:0} ms "
                + $"all at once on the thread pool as the game loads them ({Environment.ProcessorCount} logical processors)");

            if (!framesHold) Console.WriteLine("A track does not decode to its master's frames in place: its loop would jump or gap at every repeat");
            if (!quietHold) Console.WriteLine("A master falls silent for longer than a recording may, and was not written (#772)");
            if (!peakHold) Console.WriteLine("A track decodes over what the game's decode headroom absorbs: it would be pressed onto the rail in play, and was not written (#919)");
            if (write) Console.WriteLine($"Written to {tracks}");

            return framesHold && quietHold && peakHold ? 0 : 1;
        }

        /// <summary>
        /// A track as Ogg Vorbis at <paramref name="quality"/>, in memory. The three header packets go first, flushed
        /// onto pages of their own so the audio starts on a fresh page as the Vorbis spec requires, then the audio a
        /// second at a time, then the end of stream, which stamps the last page with the frame count a decoder trims
        /// the final block to. Whether the result decodes to the master's frames, and in the right place, is
        /// <see cref="CompareDecoded"/>'s to say — the encoder's own start was a thousand frames out.
        /// </summary>
        private static byte[] EncodeOgg(float[] mix, int rate, float quality, int serial, string title, List<(string Name, string Value)> tags = null)
        {
            int frames = mix.Length / 2;

            float[][] planar = { new float[frames], new float[frames] };
            for (int f = 0; f < frames; f++)
            {
                planar[0][f] = mix[f * 2];
                planar[1][f] = mix[f * 2 + 1];
            }

            VorbisInfo info = VorbisInfo.InitVariableBitRate(2, rate, quality);
            OggStream stream = new(serial);

            Comments comments = new();
            comments.AddTag("TITLE", title);
            if (tags != null) foreach ((string tagName, string value) in tags) comments.AddTag(tagName, value);

            using MemoryStream output = new();

            stream.PacketIn(HeaderPacketBuilder.BuildInfoPacket(info));
            stream.PacketIn(HeaderPacketBuilder.BuildCommentsPacket(comments));
            stream.PacketIn(HeaderPacketBuilder.BuildBooksPacket(info));
            FlushPages(stream, output, force: true);

            ProcessingState state = ProcessingState.Create(info);

            //OggVorbisEncoder 1.2.2 starts its buffer empty where libvorbis starts it half a long block in (its
            //pcm_current = centerW), then extrapolates backwards over that first half-block as libvorbis does over
            //its pre-roll: so the first half-block of the TRACK was overwritten and never decoded, and every track
            //came back exactly that much short at the head (1024 frames at 48 kHz, through NVorbis and libsndfile
            //alike). Half a block is written first, then, for the extrapolation to overwrite instead.
            int preroll = info.CodecSetup.BlockSizes[1] / 2;
            state.WriteData(new[] { new float[preroll], new float[preroll] }, preroll);
            Drain(state, stream, output);

            for (int at = 0; at < frames; at += OGG_CHUNK_FRAMES)
            {
                state.WriteData(planar, Math.Min(OGG_CHUNK_FRAMES, frames - at), at);
                Drain(state, stream, output);
            }

            //Separate from the loop on purpose: the library's own example calls it only when the read index lands
            //exactly on the end, which a track whose length is not a whole number of chunks never does
            state.WriteEndOfStream();
            Drain(state, stream, output);
            FlushPages(stream, output, force: true);

            return output.ToArray();
        }

        private static void Drain(ProcessingState state, OggStream stream, Stream output)
        {
            while (!stream.Finished && state.PacketOut(out OggPacket packet))
            {
                stream.PacketIn(packet);
                FlushPages(stream, output, force: false);
            }
        }

        private static void FlushPages(OggStream stream, Stream output, bool force)
        {
            while (stream.PageOut(out OggPage page, force))
            {
                output.Write(page.Header, 0, page.Header.Length);
                output.Write(page.Body, 0, page.Body.Length);
            }
        }

        /// <summary>
        /// The decoded track against the 16-bit samples the .wav would have held (the same clamp-and-scale):
        /// how many samples the codec pushed onto the rails that were not there, how much larger the coding error
        /// is in the <see cref="EDGE_FRAMES"/> at either end than across the rest (the loop's wrap is those two
        /// stretches back to back), how much bigger the step from the last frame to the first became, as a
        /// fraction of full scale, and how many frames the decoded audio sits away from the master's near each
        /// end. Measured over the shorter of the two if the lengths differ, so everything but the lags means
        /// little until those are zero.
        /// </summary>
        private static (int Clipped, double EdgeRatio, double WrapGrowth, int HeadLag, int TailLag) CompareDecoded(float[] mix, byte[] decoded)
        {
            int frames = Math.Min(mix.Length / 2, decoded.Length / 4);

            short Reference(int sample) => (short)(Math.Clamp(mix[sample], -1f, 1f) * short.MaxValue);
            short Decoded(int sample) => BitConverter.ToInt16(decoded, sample * 2);

            int clipped = 0;
            double headSum = 0, tailSum = 0, bodySum = 0;

            for (int s = 0; s < frames * 2; s++)
            {
                short r = Reference(s), d = Decoded(s);

                //Asked of the rail the decode leaves a clipped sample on, which is not 32767 (#919: the count asked for that, so
                //it read 0 on every track while the codec pressed thousands of samples flat)
                if (Math.Abs((int)d) >= OggTrack.RAIL_SAMPLE && Math.Abs((int)r) < OggTrack.RAIL_SAMPLE) clipped++;

                double e = (d - r) / (double)short.MaxValue;
                int frame = s / 2;

                if (frame < EDGE_FRAMES) headSum += e * e;
                else if (frame >= frames - EDGE_FRAMES) tailSum += e * e;
                else bodySum += e * e;
            }

            double edgeSamples = EDGE_FRAMES * 2.0;
            double bodyRms = Math.Sqrt(bodySum / Math.Max(1, frames * 2 - 2 * edgeSamples));
            double edgeRatio = bodyRms > 0 ? Math.Sqrt(Math.Max(headSum, tailSum) / edgeSamples) / bodyRms : 0;

            double wrapGrowth = double.NegativeInfinity;
            for (int c = 0; c < 2; c++)
            {
                int first = c, last = (frames - 1) * 2 + c;
                double decodedStep = Math.Abs(Decoded(last) - Decoded(first)) / (double)short.MaxValue;
                double referenceStep = Math.Abs(Reference(last) - Reference(first)) / (double)short.MaxValue;
                wrapGrowth = Math.Max(wrapGrowth, decodedStep - referenceStep);
            }

            int headLag = Lag(mix, decoded, 2 * EDGE_FRAMES);
            int tailLag = Lag(mix, decoded, decoded.Length / 4 - 2 * EDGE_FRAMES - LAG_WINDOW_FRAMES);

            return (clipped, edgeRatio, wrapGrowth, headLag, tailLag);
        }

        /// <summary>
        /// Where <see cref="LAG_WINDOW_FRAMES"/> of the decoded track starting at <paramref name="at"/> sit in the
        /// master: the shift, within a long Vorbis block either way, at which the mono folds differ least. Zero is
        /// the answer a sample-exact codec gives. Lag zero is tried first so every other shift can stop summing
        /// the moment it has lost, which is what makes a second-long window affordable.
        /// </summary>
        private static int Lag(float[] mix, byte[] decoded, int at)
        {
            const int REACH = 2048;

            if (at < 0 || (at + LAG_WINDOW_FRAMES) * 4 > decoded.Length) return 0;

            double[] mono = new double[LAG_WINDOW_FRAMES];
            for (int f = 0; f < mono.Length; f++)
                mono[f] = (BitConverter.ToInt16(decoded, (at + f) * 4) + BitConverter.ToInt16(decoded, (at + f) * 4 + 2)) / (2.0 * short.MaxValue);

            int bestLag = 0;
            double bestError = double.PositiveInfinity;

            for (int step = 0; step <= 2 * REACH + 1; step++)
            {
                //0, then -REACH..REACH skipping 0
                int lag = step == 0 ? 0 : step - 1 - REACH;
                if (step > 0 && lag == 0) continue;
                if (at + lag < 0 || (at + lag + mono.Length) * 2 > mix.Length) continue;

                double error = 0;

                for (int f = 0; f < mono.Length && error < bestError; f++)
                {
                    double r = (mix[(at + lag + f) * 2] + mix[(at + lag + f) * 2 + 1]) * 0.5;
                    error += (mono[f] - r) * (mono[f] - r);
                }

                if (error < bestError)
                {
                    bestError = error;
                    bestLag = lag;
                }
            }

            return bestLag;
        }

        //By landmark rather than by counting "..", as SemanticSearch does
        private static string FindRepo()
        {
            for (DirectoryInfo dir = new(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "Game.sln")) && Directory.Exists(Path.Combine(dir.FullName, "docs")))
                    return dir.FullName;

            for (DirectoryInfo dir = new(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "Game.sln")) && Directory.Exists(Path.Combine(dir.FullName, "docs")))
                    return dir.FullName;

            return null;
        }

        /// <summary>
        /// A stereo .wav as interleaved floats: 32-bit IEEE float (what ace-synth's wav32 writes, format tag 3)
        /// or 16-bit PCM. The chunks are walked rather than a 44-byte header assumed, since a writer may put
        /// other chunks before the data.
        /// </summary>
        private static (float[] Mix, int Rate) ReadWav(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 12 || data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F')
                throw new InvalidDataException($"{path} is not a RIFF file");

            int tag = 0, channels = 0, rate = 0, bits = 0, dataAt = -1, dataLength = 0;

            for (int pos = 12; pos + 8 <= data.Length;)
            {
                int size = BitConverter.ToInt32(data, pos + 4);

                if (data[pos] == 'f' && data[pos + 1] == 'm' && data[pos + 2] == 't')
                {
                    tag = BitConverter.ToInt16(data, pos + 8);
                    channels = BitConverter.ToInt16(data, pos + 10);
                    rate = BitConverter.ToInt32(data, pos + 12);
                    bits = BitConverter.ToInt16(data, pos + 22);
                }
                else if (data[pos] == 'd' && data[pos + 1] == 'a' && data[pos + 2] == 't' && data[pos + 3] == 'a')
                {
                    dataAt = pos + 8;
                    dataLength = Math.Min(size, data.Length - dataAt);
                }

                pos += 8 + size + (size & 1);
            }

            if (dataAt < 0 || channels != 2)
                throw new InvalidDataException($"{path}: expected a stereo data chunk (channels {channels})");

            float[] mix;

            if (tag == 3 && bits == 32)
            {
                mix = new float[dataLength / 4];
                Buffer.BlockCopy(data, dataAt, mix, 0, mix.Length * 4);
            }
            else if (tag == 1 && bits == 16)
            {
                mix = new float[dataLength / 2];
                for (int i = 0; i < mix.Length; i++) mix[i] = BitConverter.ToInt16(data, dataAt + i * 2) / 32768f;
            }
            else throw new InvalidDataException($"{path}: format tag {tag} at {bits} bits is neither float32 nor PCM16");

            return (mix, rate);
        }

        /// <summary>
        /// The longest stretch of an interleaved stereo loop under <see cref="QUIET_DBFS"/>, in seconds, and where it
        /// starts (#772). Windows of <see cref="QUIET_WINDOW_SECONDS"/> over the mono fold, walked twice round so a quiet
        /// run across the wrap counts as one, capped at the loop's own length.
        /// </summary>
        private static double LongestQuiet(float[] mix, int rate, out double startsAt)
        {
            startsAt = 0;
            int frames = mix.Length / 2;
            int window = Math.Max(1, (int)(QUIET_WINDOW_SECONDS * rate));
            int windows = frames / window;
            if (windows == 0) return 0;

            double threshold = Math.Pow(10, QUIET_DBFS / 20);
            double longest = 0;
            int run = 0, runStart = 0;

            for (int w = 0; w < 2 * windows; w++)
            {
                int first = (w % windows) * window;
                double sum = 0;
                for (int f = first; f < first + window; f++)
                {
                    double mono = (mix[f * 2] + mix[f * 2 + 1]) * 0.5;
                    sum += mono * mono;
                }

                if (Math.Sqrt(sum / window) >= threshold)
                {
                    run = 0;
                    continue;
                }

                if (run == 0) runStart = w % windows;
                run = Math.Min(run + 1, windows);

                double seconds = run * QUIET_WINDOW_SECONDS;
                if (seconds > longest)
                {
                    longest = seconds;
                    startsAt = runStart * window / (double)rate;
                }
            }

            return longest;
        }

        /// <summary>The line a recording that falls silent too long is refused with (#772), or null when it does not.</summary>
        private static string QuietRefusal(string track, float[] mix, int rate)
        {
            double quiet = LongestQuiet(mix, rate, out double at);
            return quiet > _quietLimitSeconds
                ? FormattableString.Invariant($"{track} falls silent for {quiet:0.00} s from {at:0.0} s (under {QUIET_DBFS:0} dBFS) - over the {_quietLimitSeconds:0.##} s a recording may: REFUSED")
                : null;
        }

        /// <summary>
        /// The line a recording is refused with when the codec brings it back over what the game's decode headroom absorbs
        /// (#919), or null when it does not. <paramref name="codecPeak"/> is <see cref="OggTrack.Decode(Stream, int, float, out float)"/>'s:
        /// the largest sample before any gain or clip, as a fraction of full scale. The knee keeps the PCM under full scale
        /// and Ogg Vorbis overshoots it - the shipped set decodes to +0.90 dBFS at the most - so what is held here is
        /// the file, which is what plays: over <see cref="MusicLevels.MAX_CODEC_PEAK"/> it would be pressed onto the rail in play. The
        /// cure is a trim in the master's sidecar (<see cref="SidecarTrimDb"/>), as for a master too peaky for the loudness.
        /// </summary>
        private static string OvershootRefusal(string track, float codecPeak) =>
            codecPeak > _peakLimit
                ? FormattableString.Invariant($"{track} decodes to {Db(codecPeak):+0.00;-0.00} dBFS - over the {Db(_peakLimit):+0.00;-0.00} dBFS the game's {MusicLevels.DECODE_HEADROOM_DB:0.0} dB decode headroom absorbs, so it would clip in play (trim the master in its sidecar): REFUSED")
                : null;

        /// <summary>
        /// The line a loop is refused with when it clicks at its wrap (#1289), or null when it does not. The wave's second
        /// difference over the two joints of the last frame and the first, against the largest in <see cref="WRAP_FRAMES"/>
        /// either side: a step stands out of it whatever the music is, where the step's own size says nothing beside a loud
        /// treble. With <paramref name="drums"/> it is the calmest mix the game plays of the two (<see cref="DrumLayer.Mix"/>)
        /// that is judged: the click lives in the layer, and at full gain the layer is not heard.
        /// </summary>
        private static string ClickRefusal(string track, byte[] full, byte[] drums)
        {
            int frames = full.Length / 4;
            if (frames < 2 * WRAP_FRAMES) return null;
            if (drums != null && drums.Length != full.Length) return $"{track}'s drums layer is {drums.Length / 4} frames and the recording {frames}: REFUSED";

            double cut = (1 - DrumLayer.CALM_GAIN) / DrumLayer.STORED_SCALE;
            double worst = 0, worstStep = 0;

            for (int channel = 0; channel < 4; channel += 2)
            {
                //A frame counted from the wrap, so -1 is the loop's last
                double At(int frame)
                {
                    int b = (frame < 0 ? frames + frame : frame) * 4 + channel;
                    double value = (short)(full[b] | (full[b + 1] << 8));
                    if (drums != null) value -= cut * (short)(drums[b] | (drums[b + 1] << 8));
                    return value / 32768.0;
                }

                double at = 0, around = 0;
                for (int frame = -WRAP_FRAMES + 1; frame < WRAP_FRAMES - 1; frame++)
                {
                    double bend = Math.Abs(At(frame - 1) - 2 * At(frame) + At(frame + 1));
                    if (frame == -1 || frame == 0) at = Math.Max(at, bend);
                    else around = Math.Max(around, bend);
                }

                //One 16-bit step is the least there is to stand out of
                double ratio = at / Math.Max(around, 1 / 32768.0);
                if (ratio > worst) (worst, worstStep) = (ratio, Math.Abs(At(0) - At(-1)));
            }

            return worst > _clickLimit
                ? FormattableString.Invariant($"{track} clicks at its wrap{(drums != null ? " with its drums turned down" : "")}: a step of {100 * worstStep:0.0} % of full scale, {worst:0.0}x the wave's sharpest bend around it - over the {_clickLimit:0.##}x a loop may: REFUSED")
                : null;
        }

        /// <summary>One line of numbers per rendering, with the envelope under it. Returns the integrated loudness.</summary>
        private static double Report(TextWriter to, string name, float[] mix, int rate, double bakeMs, double entrySeconds)
        {
            int frames = mix.Length / 2;
            double seconds = frames / (double)rate;

            double peak = 0, sumL = 0, sumR = 0, sumMono = 0;

            for (int f = 0; f < frames; f++)
            {
                double l = mix[f * 2], r = mix[f * 2 + 1];

                peak = Math.Max(peak, Math.Max(Math.Abs(l), Math.Abs(r)));
                sumL += l * l;
                sumR += r * r;

                double mono = (l + r) * 0.5;
                sumMono += mono * mono;
            }

            double rmsL = Math.Sqrt(sumL / frames), rmsR = Math.Sqrt(sumR / frames);
            double rms = Math.Sqrt((sumL + sumR) / (2.0 * frames));
            double monoRms = Math.Sqrt(sumMono / frames);

            double[] bands = Bands(mix, frames, rate);

            //Where one playing of the piece joins the next: both ends have to be at silence, or the seam is a
            //click. Half a second at each end, which is longer than any fade this file writes is steep. A
            //generated loop is the other case — cut so its tail runs straight on into its head — so for a
            //track the two figures should instead be close to each other and to the rms.
            double head = WindowRms(mix, frames, 0, rate / 2);
            double tail = WindowRms(mix, frames, frames - rate / 2, rate / 2);

            double lufs = Lufs(mix, frames, rate);
            string lufsText = double.IsNegativeInfinity(lufs) ? "-" : lufs.ToString("0.0");

            to.WriteLine($"{name,-14} {seconds,6:0.0} {bakeMs,5:0} {(entrySeconds < 0 ? "-" : entrySeconds.ToString("0.0")),6} {Db(peak),6:0.0} {Db(rms),6:0.0} {lufsText,6} "
                + $"{Db(rmsL) - Db(rmsR),5:+0.0;-0.0;0.0} {Db(monoRms) - Db(rms),5:+0.0;-0.0;0.0} | "
                + $"{bands[0],4:0.0} {bands[1],7:0.0} {bands[2],7:0.0} {bands[3],7:0.0} {bands[4],7:0.0} {bands[5],6:0.0} | "
                + $"{Db(head),5:0.0} {Db(tail),6:0.0}");

            Envelope(to, mix, frames, rate);

            return lufs;
        }

        /// <summary>
        /// The arrangement as a column of numbers: the RMS of every two seconds of the piece, in dB under its
        /// own loudest two seconds. A section 20 dB down is a hole, and a piece whose first ten readings are
        /// all far down does not start for twenty seconds — which is what #201 reported by ear.
        /// </summary>
        private static void Envelope(TextWriter to, float[] mix, int frames, int rate)
        {
            int bucket = 2 * rate;
            int buckets = Math.Max(1, frames / bucket);

            double[] db = new double[buckets];
            double loudest = double.NegativeInfinity;

            for (int b = 0; b < buckets; b++)
            {
                db[b] = Db(WindowRms(mix, frames, b * bucket, bucket));
                loudest = Math.Max(loudest, db[b]);
            }

            to.Write("               envelope, 2 s a reading, dB under the loudest:");

            for (int b = 0; b < buckets; b++)
            {
                if (b % 20 == 0) to.Write("\n                 ");

                to.Write($"{db[b] - loudest,4:0}");
            }

            to.WriteLine();
        }

        private static double WindowRms(float[] mix, int frames, int from, int count)
        {
            from = Math.Max(0, from);
            count = Math.Min(count, frames - from);

            if (count <= 0) return 0;

            double sum = 0;

            for (int f = from; f < from + count; f++)
            {
                double l = mix[f * 2], r = mix[f * 2 + 1];
                sum += l * l + r * r;
            }

            return Math.Sqrt(sum / (2.0 * count));
        }

        /// <summary>
        /// Where the energy sits, as a percentage of the whole in six bands: under 100 Hz, 100–200, 200–500,
        /// 500–2k, 2k–6k and over 6k. Measured off the mono fold, since that is what a listener on one speaker
        /// hears and the balance #264 held a piece to.
        /// </summary>
        private static double[] Bands(float[] mix, int frames, int rate)
        {
            const int SIZE = 4096;
            const int HOP = 2048;

            double[] edges = { 100, 200, 500, 2000, 6000 };
            double[] power = new double[6];

            double[] window = new double[SIZE];
            for (int i = 0; i < SIZE; i++) window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / SIZE);

            double[] re = new double[SIZE], im = new double[SIZE];

            for (int at = 0; at + SIZE <= frames; at += HOP)
            {
                for (int i = 0; i < SIZE; i++)
                {
                    double mono = (mix[(at + i) * 2] + mix[(at + i) * 2 + 1]) * 0.5;

                    re[i] = mono * window[i];
                    im[i] = 0;
                }

                Spectrum.Fft(re, im);

                for (int bin = 1; bin < SIZE / 2; bin++)
                {
                    double hz = bin * (double)rate / SIZE;
                    double p = re[bin] * re[bin] + im[bin] * im[bin];

                    int band = 0;
                    while (band < edges.Length && hz >= edges[band]) band++;

                    power[band] += p;
                }
            }

            double total = 0;
            foreach (double p in power) total += p;

            double[] percent = new double[6];
            for (int i = 0; i < 6; i++) percent[i] = total > 0 ? 100.0 * power[i] / total : 0;

            return percent;
        }

        /// <summary>
        /// Integrated loudness after ITU-R BS.1770-4, in LUFS (#467): the mix K-weighted (<see cref="KWeighting"/>),
        /// its mean square taken over 400 ms blocks overlapping by three quarters, and averaged over the blocks that
        /// pass both gates — the absolute one at −70 LUFS and the relative one 10 LU under the loudness of the blocks
        /// the first let through. Both channels weigh 1. Negative infinity when no block passes: silence, or a render
        /// shorter than one block.
        /// <para>
        /// It sits beside the RMS because the two disagree on exactly the material this game has: the RMS weighs
        /// every hertz alike, so a piece whose energy is under 100 Hz reads as loud as one whose energy is where the
        /// ear is most sensitive. Matching the generated tracks to the procedural pieces by RMS was not matching
        /// them by loudness, which is what the owner heard in #467.
        /// </para>
        /// </summary>
        private static double Lufs(float[] mix, int frames, int rate)
        {
            (Biquad shelf, Biquad pass) = KWeighting(rate);
            Biquad shelfR = shelf, passR = pass;

            //The K-weighted energy of every 100 ms step, both channels summed; a block is four steps in a row
            int step = rate / 10;
            int steps = frames / step;
            double[] energy = new double[steps];

            for (int f = 0; f < steps * step; f++)
            {
                double l = pass.Run(shelf.Run(mix[f * 2]));
                double r = passR.Run(shelfR.Run(mix[f * 2 + 1]));
                energy[f / step] += l * l + r * r;
            }

            int blocks = steps - 3;
            if (blocks <= 0) return double.NegativeInfinity;

            double[] power = new double[blocks];
            for (int b = 0; b < blocks; b++) power[b] = (energy[b] + energy[b + 1] + energy[b + 2] + energy[b + 3]) / (4.0 * step);

            double Loudness(double meanSquare) => -0.691 + 10 * Math.Log10(meanSquare);

            double sum = 0;
            int passed = 0;
            foreach (double p in power)
                if (p > 0 && Loudness(p) > -70) { sum += p; passed++; }

            if (passed == 0) return double.NegativeInfinity;

            double relative = Loudness(sum / passed) - 10;

            sum = 0;
            passed = 0;
            foreach (double p in power)
                if (p > 0 && Loudness(p) > -70 && Loudness(p) > relative) { sum += p; passed++; }

            return Loudness(sum / passed);
        }

        /// <summary>One second-order section, transposed direct form II, in doubles.</summary>
        private struct Biquad
        {
            public double B0, B1, B2, A1, A2;
            private double _z1, _z2;

            public Biquad(double b0, double b1, double b2, double a1, double a2)
            {
                B0 = b0; B1 = b1; B2 = b2; A1 = a1; A2 = a2;
                _z1 = _z2 = 0;
            }

            public double Run(double x)
            {
                double y = B0 * x + _z1;
                _z1 = B1 * x - A1 * y + _z2;
                _z2 = B2 * x - A2 * y;
                return y;
            }
        }

        /// <summary>
        /// BS.1770-4's K-weighting at one sample rate: the pre-filter's high shelf (about +4 dB above 1.7 kHz, the
        /// acoustic effect of the head) and the RLB high-pass (about 38 Hz). The standard tabulates both at 48 kHz
        /// only; these are derived from the analogue prototypes the table was designed from, the derivation
        /// libebur128 uses, which is what lets one meter read the procedural pieces (44.1 kHz) and the generated
        /// tracks (48 kHz). <see cref="CheckMeter"/> holds the 48 kHz result to the table.
        /// </summary>
        private static (Biquad Shelf, Biquad Pass) KWeighting(int rate)
        {
            double k = Math.Tan(Math.PI * 1681.974450955533 / rate);
            double q = 0.7071752369554196;
            double vh = Math.Pow(10, 3.999843853973347 / 20);
            double vb = Math.Pow(vh, 0.4996667741545416);
            double a0 = 1 + k / q + k * k;

            Biquad shelf = new((vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0,
                2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);

            k = Math.Tan(Math.PI * 38.13547087602444 / rate);
            q = 0.5003270373238773;
            a0 = 1 + k / q + k * k;

            Biquad pass = new(1, -2, 1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);

            return (shelf, pass);
        }

        /// <summary>
        /// The meter held to its standard before a figure is read off it (#467): the 48 kHz K-weighting against the
        /// coefficients BS.1770-4 tabulates, and five of EBU Tech 3341's minimum-requirement signals at both rates the
        /// tool reads — a 1 kHz stereo sine at −23 and at −33 dBFS, and three sequences of sines whose right answer,
        /// −23 LUFS, only the two gates give (without the relative gate the third and fourth read −24.2). Within
        /// 0.1 LU, the tolerance Tech 3341 allows a meter. A meter that is off still prints a plausible column; this
        /// refuses instead. It takes a fraction of a second, so it runs on every table.
        /// </summary>
        private static bool CheckMeter()
        {
            bool ok = true;

            (Biquad shelf, Biquad pass) = KWeighting(48000);
            double[] got = { shelf.B0, shelf.B1, shelf.B2, shelf.A1, shelf.A2, pass.B0, pass.B1, pass.B2, pass.A1, pass.A2 };
            double[] table = { 1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585,
                1.0, -2.0, 1.0, -1.99004745483398, 0.99007225036621 };

            for (int i = 0; i < table.Length; i++)
            {
                if (Math.Abs(got[i] - table[i]) > 1e-12)
                {
                    Console.WriteLine($"  ⚠ loudness meter: K-weighting coefficient {i} at 48 kHz is {got[i]:R}, BS.1770-4 tabulates {table[i]:R}");
                    ok = false;
                }
            }

            (string Name, double Expected, (double Seconds, double Dbfs)[] Parts)[] cases =
            {
                ("3341 #1", -23.0, new[] { (20.0, -23.0) }),
                ("3341 #2", -33.0, new[] { (20.0, -33.0) }),
                ("3341 #3", -23.0, new[] { (10.0, -36.0), (60.0, -23.0), (10.0, -36.0) }),
                ("3341 #4", -23.0, new[] { (10.0, -72.0), (10.0, -36.0), (60.0, -23.0), (10.0, -36.0), (10.0, -72.0) }),
                ("3341 #5", -23.0, new[] { (20.0, -26.0), (20.1, -20.0), (20.0, -26.0) }),
            };

            foreach (int rate in new[] { 48000, SAMPLE_RATE })
            {
                foreach ((string name, double expected, (double, double)[] parts) in cases)
                {
                    float[] tone = Tone(rate, parts);
                    double lufs = Lufs(tone, tone.Length / 2, rate);

                    if (!(Math.Abs(lufs - expected) <= 0.1))
                    {
                        Console.WriteLine($"  ⚠ loudness meter: EBU Tech {name} at {rate} Hz reads {lufs:0.00} LUFS, the right answer is {expected:0.0}");
                        ok = false;
                    }
                }
            }

            return ok;
        }

        /// <summary>A 1 kHz sine on both channels, in phase, as a run of stretches at their own levels in dBFS (peak).</summary>
        private static float[] Tone(int rate, (double Seconds, double Dbfs)[] parts)
        {
            int total = 0;
            foreach ((double seconds, _) in parts) total += (int)Math.Round(seconds * rate);

            float[] mix = new float[total * 2];
            int f = 0;

            foreach ((double seconds, double dbfs) in parts)
            {
                double amplitude = Math.Pow(10, dbfs / 20);

                for (int end = f + (int)Math.Round(seconds * rate); f < end; f++)
                    mix[f * 2] = mix[f * 2 + 1] = (float)(amplitude * Math.Sin(2 * Math.PI * 1000.0 * f / rate));
            }

            return mix;
        }

        private static double Db(double linear) => linear <= 1e-9 ? -180 : 20 * Math.Log10(linear);

        /// <summary>The same 16-bit stereo PCM the game submits, in a .wav wrapper any player opens.</summary>
        private static void WriteWav(string path, float[] mix, int rate)
        {
            int frames = mix.Length / 2;
            int dataBytes = frames * 4;

            using FileStream file = File.Create(path);
            using BinaryWriter writer = new(file);

            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + dataBytes);
            writer.Write(new[] { 'W', 'A', 'V', 'E' });
            writer.Write(new[] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);            //PCM
            writer.Write((short)2);            //stereo
            writer.Write(rate);
            writer.Write(rate * 4);            //bytes a second
            writer.Write((short)4);            //block align
            writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(dataBytes);

            for (int i = 0; i < mix.Length; i++)
                writer.Write((short)(Math.Clamp(mix[i], -1f, 1f) * short.MaxValue));
        }
    }
}
