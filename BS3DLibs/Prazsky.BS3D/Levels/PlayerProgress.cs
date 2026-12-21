using Prazsky.BS3D.Scoring;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Prazsky.BS3D.Levels
{
    /// <summary>
    /// What the player has done with a <see cref="LevelSet"/>, remembered across sessions (#92): each level's
    /// best score and best star rating, keyed by the entry's own <see cref="LevelSetEntry.File"/>. The sum of
    /// the best stars is <see cref="TotalStars"/>, which is the currency level unlocks are gated on (#111).
    /// <para>
    /// It is a JSON file, and <b>where</b> it goes is the caller's to say — <see cref="Load"/> and
    /// <see cref="Save"/> only ever touch the path they were handed. That used to be the level set's own
    /// directory, on the argument that "progress through a set belongs with the set it measures", and #353
    /// overruled it: the set's directory is the build output, so a <c>dotnet clean</c>, a deleted <c>bin</c>
    /// or a fresh clone took the save with it and there was no second copy of it anywhere. <b>A save must
    /// outlive the build output</b>, so the game now hands this a path under the player's own profile.
    /// The bests are <b>best-per-level</b>, not a running sum of every play: replaying a level can only raise
    /// its entry, so the totals reward getting better rather than grinding the same level over.
    /// </para>
    /// <para>
    /// Unlike <see cref="LevelSet.Load"/>, <see cref="Load"/> is <b>lenient</b>: a missing, unreadable or
    /// malformed file comes back as a fresh, empty progress rather than an exception. A save file is the one
    /// piece of level data whose absence is the normal case (a first run), and a corrupt one must cost the
    /// player their stars, never the game.
    /// </para>
    /// <para>
    /// <b>That leniency is also what made the loss silent, so it is no longer silent</b> (#353): a wiped save
    /// and a first run produce the identical empty object, and nothing in the game could tell them apart.
    /// <see cref="Outcome"/> now says which of the two happened — and whether the file that answered was the
    /// backup rather than the save — for the caller to log. The write is atomic besides
    /// (<see cref="Save"/>), so the window where a lost machine can leave a half-written save is closed
    /// rather than merely reported.
    /// </para>
    /// </summary>
    public sealed class PlayerProgress
    {
        public const string FormatMarker = "bs3d-progress";
        public const int CurrentVersion = 1;

        /// <summary>The save's own file name, wherever the caller decides to keep it.</summary>
        public const string DefaultFileName = "Progress.json";

        /// <summary>
        /// What the last good save is kept as while a new one is written (#353) — see
        /// <see cref="AtomicFile.WriteText"/>, which demotes the old file to this in the same operation that
        /// puts the new one in its place. Public because <see cref="Load"/> reads it and the game names it in
        /// the line it logs when a save had to be recovered.
        /// </summary>
        public const string BackupSuffix = ".bak";

        /// <summary>File-type marker; always <see cref="FormatMarker"/> in a valid progress file.</summary>
        [JsonPropertyName("format")]
        public string Format { get; set; } = FormatMarker;

        [JsonPropertyName("version")]
        public int Version { get; set; } = CurrentVersion;

        /// <summary>
        /// Each played level's bests, keyed by the set entry's <see cref="LevelSetEntry.File"/> — the one
        /// identifier that survives a display name being retuned. An entry a set no longer lists goes unread by
        /// the picker and the chapters, so regenerating the set never invalidates the save — but
        /// <see cref="TotalStars"/> and <see cref="TotalScore"/> (when its best is of this build's rules) still sum it,
        /// deliberately: #649 retired three
        /// levels players had cleared, and the stars earned on them stay the player's rather than closing a road
        /// they had already opened.
        /// </summary>
        [JsonPropertyName("levels")]
        public Dictionary<string, LevelBest> Levels { get; set; } = new();

        /// <summary>
        /// The levels the player has explicitly <b>skipped</b> past (#347), keyed like <see cref="Levels"/> by
        /// the set entry's own file. A skip is the campaign's relief valve: since the campaign opens one level
        /// at a time, a level the player cannot finish is a wall across the whole set rather than something
        /// they can route around on stars, and this is the one bounded way past it.
        /// <para>
        /// <b>A skip is not a clear and is never counted as one.</b> It earns no score and no stars, so it adds
        /// nothing to <see cref="TotalStars"/> or <see cref="TotalScore"/> and buys no unlock of its own; all it
        /// does is let the frontier move on. A skipped level stays playable for ever, and clearing it later
        /// records an ordinary best beside this — the two lists are deliberately separate rather than a flag on
        /// <see cref="LevelBest"/>, which is a record of <i>bests</i> and has none to hold for a level nobody
        /// finished.
        /// </para>
        /// <para>
        /// <b>Null until the first skip</b>, so a save with none in it round-trips exactly as it did before this
        /// existed — the same decision, for the same reason, as the map format's optional <c>"k"</c>. An older
        /// build reading a save with skips ignores the key and simply finds those levels unfinished, which is
        /// the safe direction: it under-reports progress rather than inventing it.
        /// </para>
        /// </summary>
        [JsonPropertyName("skipped")]
        public List<string> Skipped { get; set; }

        /// <summary>
        /// The tutorial's lessons the player has completed (#189), by each lesson's own key (<c>"aim"</c>,
        /// <c>"fire"</c>, …, the game's <c>Tutorial</c> class names them). A lesson recorded here is never
        /// offered again — replaying the opener for a better rating is not a second tutorial, and neither is a
        /// second launch — which is why it is the save's and not the settings file's: it is a record of what
        /// the player has <i>done</i>, and the settings row beside it is only whether they want to be shown
        /// the rest.
        /// <para>
        /// <b>Null until the first lesson</b>, on <see cref="Skipped"/>'s own argument: a save with none in it
        /// round-trips exactly as it did before this existed, and an older build ignores the key and simply
        /// teaches again, which is the safe direction. <see cref="Reset"/> clears it with the stars, so a
        /// fresh start is taught afresh.
        /// </para>
        /// </summary>
        [JsonPropertyName("lessons")]
        public List<string> Lessons { get; set; }

        /// <summary>
        /// The levels the player has <b>started</b> (#1371), keyed like <see cref="Levels"/> by the set entry's own file: written
        /// when a level is built for play, so a level lost and never cleared is in it. What the front end's preview map is drawn
        /// from beside the cleared and the skipped ones (<see cref="CampaignRules.IsLevelPreviewable"/>): the menu hangs only a
        /// level the player has seen. A start is not progress: it opens nothing, counts towards nothing and does not turn New Game
        /// into Continue.
        /// <para>
        /// <b>Null until the first start</b>, on <see cref="Skipped"/>'s own argument: a save with none in it round-trips exactly
        /// as it did before this existed, and an older build ignores the key. <see cref="Reset"/> clears it with the stars.
        /// </para>
        /// </summary>
        [JsonPropertyName("started")]
        public List<string> Started { get; set; }

        /// <summary>Where this progress was loaded from and where <see cref="Save"/> writes it back.</summary>
        [JsonIgnore]
        public string Path { get; private set; }

        /// <summary>
        /// Which of the four things <see cref="Load"/> actually did (#353). The caller logs it: leniency means
        /// three of these four return an object that looks exactly alike, and only this says whether the empty
        /// one in hand is a first run or a campaign that was just thrown away.
        /// </summary>
        [JsonIgnore]
        public ProgressLoad Outcome { get; private set; }

        /// <summary>
        /// Where a copy of a save that would not read was kept (#571), or null. See
        /// <see cref="AtomicFile.KeepUnreadable"/>: without it the next two saves destroy what could not be read.
        /// </summary>
        [JsonIgnore]
        public string KeptUnreadable { get; private set; }

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>
        /// Reads the progress at <paramref name="path"/>, or returns a fresh empty one bound to that path when
        /// there is nothing readable there — no file on a first run, a wrong marker, malformed JSON. Lenient
        /// where the set's loader throws, because an absent save is the normal case rather than an error.
        /// <para>
        /// <b>The backup is tried before it gives up</b> (#353). <see cref="Save"/> keeps the previous save as
        /// <see cref="BackupSuffix"/>, so the one failure this is really guarding against — the machine lost
        /// mid-write, which leaves a short but syntactically fine file — costs the player at most the single
        /// clear that was being written. Whichever file answered, the object comes back bound to
        /// <paramref name="path"/>: the next save must go back to the real one, not overwrite the backup.
        /// </para>
        /// </summary>
        public static PlayerProgress Load(string path)
        {
            string backup = path + BackupSuffix;

            //Asked BEFORE anything is read, because it is the whole difference between "a first run" and "the
            //campaign is gone": once the reads have failed, an empty object is all that is left to look at
            bool anythingWasThere = Exists(path) || Exists(backup);

            PlayerProgress progress = TryRead(path);

            if (progress != null)
            {
                progress.Outcome = ProgressLoad.Loaded;
                return progress;
            }

            //The save did not read, and the next write would demote it to the backup (#571). Kept aside first -
            //even when the backup answers below, because a save a NEWER build wrote reads as unreadable here, and
            //it is the backup's older campaign that would then be written over it.
            string kept = AtomicFile.KeepUnreadable(path);

            progress = TryRead(backup);

            if (progress != null)
            {
                //Bound back to the real save: the backup is where the last good copy is kept, never where the
                //next one is written
                progress.Path = path;
                progress.Outcome = ProgressLoad.RecoveredFromBackup;
                progress.KeptUnreadable = kept;

                return progress;
            }

            return new PlayerProgress
            {
                Path = path,
                Outcome = anythingWasThere ? ProgressLoad.Discarded : ProgressLoad.Fresh,
                KeptUnreadable = kept ?? AtomicFile.KeepUnreadable(backup),
            };
        }

        /// <summary>Whether there is a file at <paramref name="path"/>, an unreadable one included.</summary>
        private static bool Exists(string path)
        {
            try
            {
                return File.Exists(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                or NotSupportedException)
            {
                //A path this cannot even be asked about is one nothing was loaded from either
                return false;
            }
        }

        /// <summary>
        /// One readable save from <paramref name="path"/>, or null for anything at all that is not one — no
        /// file, a wrong marker, a version from a later build, malformed JSON, a directory in the way. Null
        /// rather than an exception because both of <see cref="Load"/>'s attempts are allowed to fail.
        /// </summary>
        private static PlayerProgress TryRead(string path)
        {
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    PlayerProgress progress = JsonSerializer.Deserialize<PlayerProgress>(stream, Options);

                    if (progress?.Format == FormatMarker && progress.Version <= CurrentVersion)
                    {
                        progress.Levels ??= new Dictionary<string, LevelBest>();
                        progress.Path = path;

                        return progress;
                    }
                }
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException
                or ArgumentException or NotSupportedException)
            {
                //Whatever was there is not progress
            }

            return null;
        }

        /// <summary>
        /// Writes the progress back where it was loaded from. Throws on an unwritable path, exactly as
        /// <see cref="LevelSet.Save"/> does — whether a failed save is worth more than a log line is the
        /// caller's call, not this file's.
        /// <para>
        /// <b>Never straight over the save</b> (#353). It used to be one <see cref="File.WriteAllText(string,
        /// string)"/>, which opens, truncates and then writes: lose the machine in that window and what is on
        /// disk is a short but syntactically fine file, <see cref="Load"/> takes it for a first run, and the
        /// next clear writes that emptiness out for real. The development desktop hard-reset for months on a
        /// failing power supply (#250), so the window was not hypothetical. <see cref="AtomicFile.WriteText"/> carries the whole discipline and
        /// the settings file shares it.
        /// </para>
        /// </summary>
        public void Save() =>
            AtomicFile.WriteText(Path, JsonSerializer.Serialize(this, Options), BackupSuffix);

        /// <summary>
        /// Every star the save holds, the Extras' unfinished chapters' too. The currency unlocks are gated on is
        /// <see cref="CampaignRules.TotalStars"/>, which leaves what was earned there out (#1387).
        /// </summary>
        [JsonIgnore]
        public int TotalStars
        {
            get
            {
                int total = 0;
                foreach (LevelBest best in Levels.Values) total += best.Stars;

                return total;
            }
        }

        /// <summary>
        /// The career score: the best scores summed over every level cleared under this build's scoring rules
        /// (<see cref="ScoreKeeper.RulesVersion"/>, #1045). Best-per-level rather than every play summed — see the class doc
        /// for why — and never a best of older rules, which is not a figure a score of these rules can be added to. The Extras'
        /// unfinished chapters are summed too (#1387); the Top Players total is the service's, over the boards, where they are not.
        /// </summary>
        [JsonIgnore]
        public int TotalScore
        {
            get
            {
                int total = 0;
                foreach (LevelBest best in Levels.Values)
                    if (best.RulesOrFirst == ScoreKeeper.RulesVersion) total += best.Score;

                return total;
            }
        }

        /// <summary>The best stars earned on one level, or 0 for a level never cleared.</summary>
        public int StarsFor(string levelFile) =>
            levelFile != null && Levels.TryGetValue(levelFile, out LevelBest best) ? best.Stars : 0;

        /// <summary>
        /// The best score reached on one level under the scoring rules of <paramref name="rulesVersion"/> (#1045), or 0 for a
        /// level never cleared under them: a best made under other rules is not a score this one can be compared with.
        /// </summary>
        public int ScoreFor(string levelFile, int rulesVersion = ScoreKeeper.RulesVersion) =>
            levelFile != null && Levels.TryGetValue(levelFile, out LevelBest best) && best.RulesOrFirst == rulesVersion ? best.Score : 0;

        /// <summary>
        /// Records one cleared level. Each best only ever rises — a worse replay changes nothing, which is
        /// what lets a player retry freely.
        /// <para>
        /// <b>A score is compared only with a best made under the same scoring rules</b> (#1045, <paramref name="rulesVersion"/>,
        /// <c>ScoreKeeper.RulesVersion</c>). The first clear under new rules replaces a best made under older ones, whatever
        /// the two figures (a version-2 score holds a time bonus a version-1 one never could, and its unused balls pay a
        /// quarter of what they did), and <b>the stars are kept</b>: a player never loses a star to a rule change, and the
        /// stars are what open the campaign.
        /// </para>
        /// </summary>
        /// <returns>Whether anything improved, which is what a result screen's "new best" wants to know. The first clear under
        /// new rules is one.</returns>
        public bool Record(string levelFile, int score, int stars, int rulesVersion = ScoreKeeper.RulesVersion)
        {
            if (string.IsNullOrEmpty(levelFile)) return false;

            if (!Levels.TryGetValue(levelFile, out LevelBest best))
            {
                Levels[levelFile] = new LevelBest { Score = score, Stars = stars, Rules = rulesVersion };
                return true;
            }

            bool improved = false;

            if (best.RulesOrFirst != rulesVersion)
            {
                best.Score = score;
                best.Rules = rulesVersion;
                improved = true;
            }
            else if (score > best.Score) { best.Score = score; improved = true; }

            if (stars > best.Stars) { best.Stars = stars; improved = true; }

            return improved;
        }

        /// <summary>Whether the player skipped past this level rather than clearing it (#347).</summary>
        public bool WasSkipped(string levelFile) =>
            levelFile != null && Skipped != null && Skipped.Contains(levelFile);

        /// <summary>
        /// Records a skip. Idempotent, and it deliberately does <b>not</b> refuse a level that is already
        /// cleared: whether a skip is allowed at all is a campaign rule (the budget, and the level being one
        /// the player is actually stuck on), and answering it twice in two places is how the two answers drift
        /// apart. This file's job is to remember.
        /// </summary>
        /// <returns>Whether anything changed, so a caller knows whether it needs to save.</returns>
        public bool Skip(string levelFile)
        {
            if (string.IsNullOrEmpty(levelFile) || WasSkipped(levelFile)) return false;

            Skipped ??= new List<string>();
            Skipped.Add(levelFile);

            return true;
        }

        /// <summary>Whether the player has ever started this level (#1371).</summary>
        public bool WasStarted(string levelFile) =>
            levelFile != null && Started != null && Started.Contains(levelFile);

        /// <summary>
        /// Records a level started (#1371). Idempotent, like <see cref="Skip"/>: which runs count as a start is the session's
        /// rule (not the benchmark's play, not a run pinned to a file outside the set), and this file's job is to remember.
        /// </summary>
        /// <returns>Whether anything changed, so a caller knows whether it needs to save.</returns>
        public bool RecordStart(string levelFile)
        {
            if (string.IsNullOrEmpty(levelFile) || WasStarted(levelFile)) return false;

            Started ??= new List<string>();
            Started.Add(levelFile);

            return true;
        }

        /// <summary>Whether the player has completed this tutorial lesson (#189).</summary>
        public bool WasTaught(string lesson) =>
            lesson != null && Lessons != null && Lessons.Contains(lesson);

        /// <summary>
        /// Records a completed lesson (#189). Idempotent, like <see cref="Skip"/>, and for its reason: whether a
        /// lesson is due at all is the tutorial's own rule, and this file's job is to remember.
        /// </summary>
        /// <returns>Whether anything changed, so a caller knows whether it needs to save.</returns>
        public bool Teach(string lesson)
        {
            if (string.IsNullOrEmpty(lesson) || WasTaught(lesson)) return false;

            Lessons ??= new List<string>();
            Lessons.Add(lesson);

            return true;
        }

        /// <summary>
        /// Back to a fresh start: every best gone, <b>and every skip with them</b> — a skip is progress through
        /// the campaign, so a reset that left them standing would hand the player a campaign whose walls were
        /// already spent — and every tutorial lesson too (#189), because a player starting over may be handing
        /// the game to somebody else, and every start (#1371), so the menu again hangs only what the fresh start has seen.
        /// The settings row that offers this saves after it.
        /// </summary>
        public void Reset()
        {
            Levels.Clear();
            Skipped = null;
            Lessons = null;
            Started = null;
        }
    }

    /// <summary>
    /// What <see cref="PlayerProgress.Load"/> found (#353). The loader is lenient by design, so three of
    /// these four hand back an object that is indistinguishable from the others — this is the only thing that
    /// says which one it is, and the distinction that matters is <see cref="Fresh"/> against
    /// <see cref="Discarded"/>: a player with no campaign yet, and a player whose campaign has just been
    /// thrown away, otherwise look identical from inside the game.
    /// </summary>
    public enum ProgressLoad
    {
        /// <summary>Nothing was there at all — the normal first run.</summary>
        Fresh,

        /// <summary>The save read cleanly.</summary>
        Loaded,

        /// <summary>
        /// The save did not read but its backup did, so what is in hand is the state before the last write.
        /// The one clear that was being written when the machine was lost is the whole cost.
        /// </summary>
        RecoveredFromBackup,

        /// <summary>
        /// <b>A file was there and none of it could be used.</b> The player is being handed an empty campaign
        /// they did not start, and the next clear will write it out for real — the one outcome worth saying
        /// out loud.
        /// </summary>
        Discarded,
    }

    /// <summary>One level's bests: the highest score and the most stars any single clear of it earned.</summary>
    public sealed class LevelBest
    {
        /// <summary>The scoring rules every best recorded before #1045 was made under: <c>ScoreKeeper.RulesVersion</c> 1.</summary>
        public const int FirstRules = 1;

        [JsonPropertyName("score")]
        public int Score { get; set; }

        [JsonPropertyName("stars")]
        public int Stars { get; set; }

        /// <summary>
        /// The scoring rules <see cref="Score"/> was made under (#1045, <c>ScoreKeeper.RulesVersion</c>), or null in a save
        /// written before it was recorded, every best of which is version 1 (<see cref="RulesOrFirst"/>). No format bump: an
        /// older build ignores the key, and a save without it loads as it always did.
        /// </summary>
        [JsonPropertyName("rules")]
        public int? Rules { get; set; }

        /// <summary><see cref="Rules"/>, or <see cref="FirstRules"/> for a best recorded before the version was.</summary>
        [JsonIgnore]
        public int RulesOrFirst => Rules ?? FirstRules;
    }
}
