using System;
using System.IO;
using System.Text.Json;

namespace BS3D.Tools.MusicBake
{
    /// <summary>
    /// What a recording's sidecar asks of the bake, its <c>"bake"</c> object: <c>{ "piece": true, "trim_db": -1.0, "why": "…" }</c>
    /// in <c>Research/AI-Music/theme-&lt;track&gt;.json</c>, and what it says of the loop it describes. A file of its own so the
    /// tests read the committed sidecars through the very lines the tool does.
    /// <para>
    /// <b><c>piece</c> is the recording's kind (#1431).</b> True is a WHOLE PIECE: it plays from the beginning the model
    /// gave it to its own end and then starts again from its top. False or absent is a LOOP, cut so its end runs on into
    /// its start. It is stated per recording, and not per family in the tool, because the campaign's recordings turn from loops
    /// into pieces chapter by chapter, and the Extras' older recordings, the menu's and the pause's stay loops. The menu
    /// and the pause have no <c>theme-</c> sidecar, so nothing can make a piece of them.
    /// </para>
    /// <para>
    /// <b><c>trim_db</c></b> is for a master so peaky that the bake's loudness lifts its peaks over full scale, where the knee
    /// can only press them into runs at the top of its curve and the Vorbis decode overshoots further: <c>mural-mbira</c>
    /// (crest factor 16.2 dB) put 205 samples over full scale that way and decoded to 14 runs at 0.98 of it
    /// (#706). Only a cut is accepted (<see cref="DEEPEST_TRIM_DB"/> to 0 dB); anything else is reported and ignored,
    /// since a boost would push more of the master into the knee.
    /// </para>
    /// Both live here rather than in the tool so they belong to the recording: a regenerated recording's new sidecar starts
    /// without them.
    /// <para>
    /// <b><c>loop_seconds</c></b> (top level, the generator's record of its cut; <see cref="LoopSeconds"/>) is not a request but
    /// the proof that the sidecar is this recording's: see <see cref="LengthProblem"/>.
    /// </para>
    /// </summary>
    internal readonly record struct RecordingSidecar(bool IsPiece, double TrimDb, string KindProblem, string TrimProblem, double? LoopSeconds = null)
    {
        internal const double DEEPEST_TRIM_DB = -6.0;

        /// <summary>
        /// How far a loop's length may lie from its sidecar's <c>loop_seconds</c>, which is written to a tenth of a second: the
        /// committed loops lie within half of that, and no piece is likely to come this near the loop it replaces.
        /// </summary>
        internal const double LOOP_LENGTH_SLACK_SECONDS = 0.1;

        /// <summary>
        /// What is wrong when a loop does not last what its sidecar says, or null (#1431): the sidecar is then another
        /// recording's. It is what a whole piece brought in without its own sidecar looks like. The old loop's is still the
        /// committed one, and by it the piece would be baked and passed as a loop, its ends unfaded and its length never
        /// asked for. A sidecar that names no length (the Extras' older recordings) is not asked.
        /// </summary>
        internal string LengthProblem(double seconds) =>
            !IsPiece && LoopSeconds is double loop && Math.Abs(seconds - loop) > LOOP_LENGTH_SLACK_SECONDS
                ? FormattableString.Invariant($"it lasts {seconds:0.0} s and its sidecar describes a loop of {loop:0.0} s, so the sidecar is another recording's (a whole piece needs its own beside it)")
                : null;

        /// <summary>
        /// Reads a sidecar; a file that is not there, or that says nothing of the bake, is a loop with no trim. A kind that
        /// cannot be read is a <see cref="KindProblem"/>, which refuses the recording: guessed, a piece would be held to a
        /// loop's rules, and none of them asks for its length. An unreadable trim only warns.
        /// </summary>
        internal static RecordingSidecar Read(string path)
        {
            if (path == null || !File.Exists(path)) return default;

            JsonDocument parsed;
            try { parsed = JsonDocument.Parse(File.ReadAllText(path)); }
            catch (JsonException e)
            {
                string invalid = $"not valid JSON ({e.Message})";
                return new RecordingSidecar(false, 0, invalid, invalid + " - no trim read");
            }

            using JsonDocument doc = parsed;
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return default;

            double? loopSeconds = doc.RootElement.TryGetProperty("loop_seconds", out JsonElement loop)
                && loop.ValueKind == JsonValueKind.Number && loop.TryGetDouble(out double lasts) ? lasts : null;

            if (!doc.RootElement.TryGetProperty("bake", out JsonElement bake) || bake.ValueKind != JsonValueKind.Object)
                return new RecordingSidecar(false, 0, null, null, loopSeconds);

            bool piece = false;
            string kindProblem = null;
            if (bake.TryGetProperty("piece", out JsonElement kind))
            {
                piece = kind.ValueKind == JsonValueKind.True;
                if (!piece && kind.ValueKind != JsonValueKind.False) kindProblem = $"bake.piece {kind.GetRawText()} is neither true nor false";
            }

            double trimDb = 0;
            string trimProblem = null;
            if (bake.TryGetProperty("trim_db", out JsonElement trim))
            {
                if (trim.ValueKind == JsonValueKind.Number && trim.TryGetDouble(out double db) && db is >= DEEPEST_TRIM_DB and <= 0.0) trimDb = db;
                else trimProblem = $"bake.trim_db {trim.GetRawText()} is not a cut of at most {-DEEPEST_TRIM_DB:0} dB - ignored";
            }

            return new RecordingSidecar(piece, trimDb, kindProblem, trimProblem, loopSeconds);
        }
    }
}
