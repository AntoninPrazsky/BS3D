using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Prazsky.BS3D.Levels
{
    /// <summary>
    /// The order the levels are played in: which one is first, which one is second. A <see cref="Level"/> (or
    /// a plain map file) says what a level <i>is</i>; this says how they are strung together, and it is the
    /// only place that order lives — a game reads the set, not the directory listing, because the filesystem
    /// has no order worth relying on and a directory would silently promote whatever was dropped into it.
    /// <para>
    /// A set is a JSON object marked by <c>"format": "bs3d-levels"</c>, the same shape of marker
    /// <see cref="Level"/> uses, and its entries name files <b>relative to the set's own directory</b> — so a
    /// set and its levels move together and nothing depends on the working directory. Entries are deliberately
    /// objects rather than bare strings: a level needs a display name now, and par, unlock rules or a preview
    /// later, and adding a field to an object does not break a file that predates it.
    /// </para>
    /// </summary>
    public sealed class LevelSet
    {
        public const string FormatMarker = "bs3d-levels";
        public const int CurrentVersion = 1;

        /// <summary>What a game looks for in its <c>Levels</c> directory when nothing else is specified.</summary>
        public const string DefaultFileName = "Levels.json";

        /// <summary>File-type marker; always <see cref="FormatMarker"/> in a valid level-set file.</summary>
        [JsonPropertyName("format")]
        public string Format { get; set; } = FormatMarker;

        [JsonPropertyName("version")]
        public int Version { get; set; } = CurrentVersion;

        /// <summary>Display name of the whole set — a campaign, an episode, a pack (optional).</summary>
        [JsonPropertyName("name")]
        public string Name { get; set; }

        /// <summary>
        /// The levels, <b>in play order</b>. The first entry is the first level. The campaign's come first and the
        /// <see cref="Extras"/> chapters' after them, so an index names one entry of either part.
        /// </summary>
        [JsonPropertyName("levels")]
        public List<LevelSetEntry> Levels { get; set; } = new();

        /// <summary>
        /// The blocks that are <b>outside the campaign</b> (#1387), by name: the chapters the game lists under Extras as
        /// unfinished. Null, which every set authored before it says, means every block is the campaign's.
        /// <para>
        /// The owner's ruling of 2026-12-19: v1.0's campaign is seven chapters, and the chapters of the scenes it does not
        /// use move to Extras as working versions that are not part of the game. Their levels are all open, their stars
        /// open nothing in the campaign, they finish no chapter and no campaign, and nothing about them is sent to the
        /// score service (<see cref="CampaignRules"/> answers each of those; <see cref="IsExtra"/> is the question).
        /// </para>
        /// <para>
        /// <b>One set and not two</b>, deliberately. The game names the level in play by its index and nothing else (a
        /// session, the save's writes, the menu's preview, a launch argument), so two sets would have made every one of
        /// those an index into "which set?", and a reader left unrouted would not have failed: it would have read the
        /// campaign's entry of the same number. Here an index still names one level.
        /// </para>
        /// <para>
        /// <b>Named by the chapter and not counted</b> (a number of campaign levels would have been one field): the rule is
        /// about these chapters, so a level added to the campaign moves no boundary. <see cref="Load"/> refuses a name no
        /// entry carries, and a campaign entry after an Extras one: the campaign is a prefix, which is what lets
        /// <see cref="CampaignCount"/> be a number.
        /// </para>
        /// </summary>
        [JsonPropertyName("extras")]
        public List<string> Extras { get; set; }

        /// <summary>
        /// The block whose first level the Prism arrives on (#1273), by name: the Tower in the shipped set, the first
        /// chapter of tall levels (the owner's ruling of 2026-11-30). Null means the set hands out no Prism.
        /// <para>
        /// It was a chapter's <i>number</i> until #1387 (<c>PRISM_FROM_BLOCK = 4</c>), which meant the Tower only while
        /// the Gallery stood second: with the Gallery out of the campaign the Tower is third, and the Prism would have
        /// arrived a chapter late, after the Cut. Keyed by the chapter, a reorder moves nothing.
        /// </para>
        /// </summary>
        [JsonPropertyName("prismFrom")]
        public string PrismFrom { get; set; }

        /// <summary>
        /// The directory the set was loaded from, which is what <see cref="ResolvePath"/> makes entry paths
        /// relative to. Not serialized: it is a property of where the file was found, not of the file.
        /// </summary>
        [JsonIgnore]
        public string Directory { get; private set; }

        //Ignored, or STJ serializes the read-only property and every saved set carries a "Count" that the
        //loader then has to shrug off — which is exactly what the generated Levels.json used to do
        [JsonIgnore]
        public int Count => Levels?.Count ?? 0;

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            NewLine = "\n", //The set is a committed file, as a level is: see Level's options (#1417)
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>
        /// Loads and validates a level set. Throws rather than returning a broken set, so a caller can log and
        /// leave its current state untouched — the same contract <see cref="Level.Load"/> has.
        /// </summary>
        public static LevelSet Load(string path)
        {
            using (Stream stream = ShippedFiles.OpenRead(path))
            {
                LevelSet set = JsonSerializer.Deserialize<LevelSet>(stream, Options)
                    ?? throw new InvalidDataException($"'{path}' does not contain a level set");

                if (set.Format != FormatMarker)
                    throw new InvalidDataException($"'{path}' is not a level set (format marker '{set.Format}')");
                if (set.Version > CurrentVersion)
                    throw new InvalidDataException($"'{path}' is a version {set.Version} level set; this build reads up to {CurrentVersion}");
                if (set.Count == 0)
                    throw new InvalidDataException($"'{path}' lists no levels");

                for (int i = 0; i < set.Levels.Count; i++)
                {
                    LevelSetEntry entry = set.Levels[i];

                    if (string.IsNullOrWhiteSpace(entry.File))
                        throw new InvalidDataException($"'{path}': level {i + 1} names no file");

                    //A rule that is present has to mean something. Left to reach the game, a zero budget is a
                    //level that is over before it starts and a zero ceiling step is a division by zero or an
                    //infinite descent — both of which would surface as an unplayable level rather than as the
                    //bad file they are. Absent is the way to say "no rule"; zero is not a way to say anything.
                    if (entry.Shots is <= 0)
                        throw new InvalidDataException(
                            $"'{path}': level {i + 1} ('{entry.File}') grants {entry.Shots} shots; omit \"shots\" for unlimited");

                    if (entry.MinStars is < 0)
                        throw new InvalidDataException(
                            $"'{path}': level {i + 1} ('{entry.File}') unlocks at a negative star count ({entry.MinStars})");

                    if (entry.CeilingStep is <= 0)
                        throw new InvalidDataException(
                            $"'{path}': level {i + 1} ('{entry.File}') steps the ceiling every {entry.CeilingStep} shots; omit \"ceilingStep\" to hold it still");

                    //Same rule as the three above (#330): a cadence of zero or less is not a way to say "no
                    //wildcards" — one is a division the game would have to guard and the other is meaningless.
                    //A cadence of 1 is legal and means every ball, which is a real thing to want to look at.
                    if (entry.WildcardEvery is <= 0)
                        throw new InvalidDataException(
                            $"'{path}': level {i + 1} ('{entry.File}') loads a wildcard every {entry.WildcardEvery} balls; omit \"wildcardEvery\" for none");

                    //And the par (#1045): a par of no seconds is a time bonus gone before the level starts
                    if (entry.Par is <= 0)
                        throw new InvalidDataException(
                            $"'{path}': level {i + 1} ('{entry.File}') has a par of {entry.Par} seconds; omit \"par\" for no time bonus");

                    //What a level teaches is a name this build knows (#692): a misspelt one would take the tool out of
                    //the whole campaign without a word, since the tool arrives on its lesson level. And one level
                    //teaches it: a second would be a card that explains a tool the player already has.
                    if (entry.Teaches != null)
                    {
                        if (entry.Teaches != TEACHES_CUT)
                            throw new InvalidDataException(
                                $"'{path}': level {i + 1} ('{entry.File}') teaches '{entry.Teaches}', which is no tool; omit \"teaches\" or name \"{TEACHES_CUT}\"");

                        for (int earlier = 0; earlier < i; earlier++)
                            if (set.Levels[earlier].Teaches == entry.Teaches)
                                throw new InvalidDataException(
                                    $"'{path}': level {i + 1} ('{entry.File}') teaches '{entry.Teaches}', "
                                    + $"which level {earlier + 1} already does; a tool has one lesson level");
                    }

                    //A block is a STRETCH of the campaign, so the same name may not open a second run later on:
                    //that is either a typo or a milestone that fires twice, and both are better refused at the
                    //file than explained in play. Checked against the entry two back and beyond rather than by
                    //collecting names, because what is illegal is specifically a name RETURNING after it stopped.
                    if (!string.IsNullOrWhiteSpace(entry.Block) && i > 0 && set.Levels[i - 1].Block != entry.Block)
                        for (int earlier = 0; earlier < i - 1; earlier++)
                            if (set.Levels[earlier].Block == entry.Block)
                                throw new InvalidDataException(
                                    $"'{path}': level {i + 1} ('{entry.File}') reopens block '{entry.Block}', "
                                    + $"which already ran at level {earlier + 1}; a block must be consecutive");
                }

                set.ValidateParts(path);

                //Captured here rather than at each use: the entries are relative to the set, and the set is
                //the only thing that knows where it came from
                set.Directory = Path.GetDirectoryName(Path.GetFullPath(path));

                return set;
            }
        }

        /// <summary>
        /// What <see cref="Load"/> asks of <see cref="Extras"/> and <see cref="PrismFrom"/> (#1387). Each refusal is a
        /// file that would otherwise play wrong without a word: a misspelt chapter in <c>extras</c> stays in the
        /// campaign and on the boards, a campaign chapter behind an Extras one is counted out of the campaign with it,
        /// and a misspelt <c>prismFrom</c> takes the Prism out of every level.
        /// </summary>
        private void ValidateParts(string path)
        {
            if (Extras != null)
            {
                for (int i = 0; i < Extras.Count; i++)
                {
                    string name = Extras[i];

                    if (string.IsNullOrWhiteSpace(name))
                        throw new InvalidDataException($"'{path}': \"extras\" names an empty block");
                    if (Extras.IndexOf(name) != i)
                        throw new InvalidDataException($"'{path}': \"extras\" names block '{name}' twice");
                    if (!NamesBlock(name))
                        throw new InvalidDataException($"'{path}': \"extras\" names block '{name}', which no level is in");
                }

                int campaign = CampaignCount;

                if (campaign == 0)
                    throw new InvalidDataException($"'{path}': every block is in \"extras\", so the set has no campaign");

                for (int i = campaign; i < Count; i++)
                {
                    LevelSetEntry entry = Levels[i];

                    if (!IsExtra(i))
                        throw new InvalidDataException(
                            $"'{path}': level {i + 1} ('{entry.File}') is in the campaign but follows the Extras block "
                            + $"'{Levels[campaign].Block}'; the campaign's levels come first");

                    //Absent is the way to say "no rule", as for the rules above: an Extras level is open whatever the
                    //player holds, so a price on it would be a number nothing reads, and the Cut's lesson is the campaign's
                    if (entry.MinStars is > 0)
                        throw new InvalidDataException(
                            $"'{path}': level {i + 1} ('{entry.File}') is in an Extras block and unlocks at {entry.MinStars} stars; "
                            + "an Extras level is always open, omit \"minStars\"");
                    if (entry.Teaches != null)
                        throw new InvalidDataException(
                            $"'{path}': level {i + 1} ('{entry.File}') is in an Extras block and teaches '{entry.Teaches}'; "
                            + "a tool's lesson level is in the campaign");
                }
            }

            if (PrismFrom != null)
            {
                int from = PrismFromIndex;

                if (from < 0)
                    throw new InvalidDataException($"'{path}': \"prismFrom\" names block '{PrismFrom}', which no level is in");
                if (IsExtra(from))
                    throw new InvalidDataException($"'{path}': \"prismFrom\" names the Extras block '{PrismFrom}'; the Prism arrives in the campaign");
            }
        }

        private bool NamesBlock(string name)
        {
            for (int i = 0; i < Count; i++)
                if (Levels[i].Block == name) return true;

            return false;
        }

        //Atomically, as Level.Save (#571)
        public void Save(string path) => AtomicFile.WriteText(path, JsonSerializer.Serialize(this, Options), backupSuffix: null);

        /// <summary>The full path of one entry's level file, resolved against <see cref="Directory"/>.</summary>
        public string ResolvePath(int index) => Path.Combine(Directory ?? string.Empty, Levels[index].File);

        /// <summary>
        /// What to call the level at <paramref name="index"/>: its own name if it carries one, otherwise the
        /// file's name without the extension, so an unnamed entry still says something useful in a log or a HUD.
        /// </summary>
        public string DisplayName(int index) =>
            string.IsNullOrWhiteSpace(Levels[index].Name)
                ? Path.GetFileNameWithoutExtension(Levels[index].File)
                : Levels[index].Name;

        #region Blocks (#184)

        //A block is a run of consecutive entries sharing LevelSetEntry.Block, and these five queries are the
        //whole of reading one. They WALK the run on every call rather than caching a table, for one reason worth
        //stating: a set is built in memory as often as it is loaded (LevelGen writes one it never loads back
        //through Load), so anything computed in Load would be absent exactly where a tool needs it and present
        //where the game does. A block is ten entries in the shipped set and these are called at a level's end
        //and when the picker is built, never per frame.

        /// <summary>
        /// Whether this set is chaptered at all — whether any entry names a block. A set that does not is played
        /// exactly as it was before #184, with no milestone anywhere.
        /// </summary>
        [JsonIgnore]
        public bool HasBlocks
        {
            get
            {
                for (int i = 0; i < Count; i++)
                    if (!string.IsNullOrWhiteSpace(Levels[i].Block)) return true;

                return false;
            }
        }

        /// <summary>The block <paramref name="index"/> belongs to, or null when it is in none.</summary>
        public string BlockName(int index) =>
            string.IsNullOrWhiteSpace(Levels[index].Block) ? null : Levels[index].Block;

        /// <summary>
        /// The bounds of the block <paramref name="index"/> sits in, both inclusive. An entry naming no block is
        /// its own run of one, which is what makes every caller's arithmetic hold without a special case.
        /// </summary>
        public void BlockRange(int index, out int first, out int last)
        {
            first = index;
            while (first > 0 && SameBlock(first - 1, index)) first--;

            last = index;
            while (last + 1 < Count && SameBlock(last + 1, index)) last++;
        }

        /// <summary>Which block <paramref name="index"/> is in, counting from 1, and how many there are.</summary>
        public int BlockNumber(int index)
        {
            int number = 1;

            for (int i = 1; i <= index; i++)
                if (!SameBlock(i, i - 1)) number++;

            return number;
        }

        /// <summary>
        /// Where <paramref name="index"/> stands in its chapter, counting from 0: its distance from the chapter's first
        /// entry, or its place in the whole set when it names no chapter. Which recording of its family a level plays
        /// (#1200, <c>GameMusic.SetTheme</c>): a function of the level, so a retry or a level picked out of order hears the
        /// same recording, and no two levels of a chapter share one while the family has a recording for each.
        /// </summary>
        public int PlaceInChapter(int index)
        {
            if (BlockName(index) == null) return index;

            BlockRange(index, out int first, out _);
            return index - first;
        }

        /// <summary>
        /// Every chapter's scene, in campaign order: the index of the chapter's first entry and the scene that level names.
        /// The Extras scene list captions its scenes with these (#773) and the front end draws its launch scene from the
        /// chapters the player has played (#1202, #1371). A chapter's scene is its first level's, which is how the set is authored (every level of
        /// a chapter names the same one).
        /// <para>
        /// An entry naming no block is no chapter, and a chapter whose first file cannot be read or names no scene is left
        /// out, so a set with no blocks yields nothing. Reads one level file per chapter: for a page's build or the launch,
        /// never for a frame.
        /// </para>
        /// </summary>
        public List<(int First, SceneKind Scene)> ChapterScenes()
        {
            var scenes = new List<(int First, SceneKind Scene)>();

            for (int index = 0; index < Count; index++)
            {
                BlockRange(index, out int first, out int last);
                if (BlockName(index) == null) continue;

                index = last;

                try
                {
                    string path = ResolvePath(first);
                    if (Level.IsLevelFile(path) && Level.Load(path).Scene is SceneKind scene) scenes.Add((first, scene));
                }
                catch (Exception)
                {
                    //Unreadable or unparseable: that chapter has no scene to offer, and the rest still do
                }
            }

            return scenes;
        }

        /// <summary>
        /// Whether two entries are in the <b>same</b> block. Both must NAME one and name the same one — an unnamed
        /// entry is in no block, so it is never in the same one as anything, not even as the next unnamed entry
        /// beside it.
        /// <para>
        /// That last clause is the whole of this method, and it is here because the obvious spelling was wrong. A
        /// plain <c>Levels[i].Block == Levels[j].Block</c> makes <c>null == null</c> true, so every entry of a set
        /// naming no blocks at all merged into <b>one</b> run: <see cref="BlockRange"/> handed back the whole
        /// campaign for level 1 of a two-level set, and <see cref="BlockCount"/> said 1 where the comment on it
        /// says a set naming none has as many blocks as levels. Nothing live read it — both callers in the game
        /// are gated on <see cref="HasBlocks"/> — which is exactly why it would have sat there: the contract was
        /// wrong while the game was right by luck.
        /// </para>
        /// </summary>
        private bool SameBlock(int a, int b) =>
            !string.IsNullOrWhiteSpace(Levels[a].Block) && Levels[a].Block == Levels[b].Block;

        /// <summary>How many blocks the set is in — runs of entries, so a set naming none has as many as levels.</summary>
        [JsonIgnore]
        public int BlockCount => Count == 0 ? 0 : BlockNumber(Count - 1);

        #endregion

        #region The campaign and the Extras (#1387)

        //Everything here walks, for the reason the block queries give: a set built in memory is never passed through
        //Load. The walks are short (Extras names seven blocks) and none is asked per frame.

        /// <summary>
        /// Whether the entry is in an <see cref="Extras"/> block: outside the campaign. False for an index outside the
        /// set. Read off the entry's own block, so it is right for a set built in memory too.
        /// </summary>
        public bool IsExtra(int index) =>
            Extras != null && index >= 0 && index < Count && Levels[index].Block != null && Extras.Contains(Levels[index].Block);

        /// <summary>
        /// How many entries the campaign holds: the entries ahead of the first Extras one, and the whole set where it
        /// names no <see cref="Extras"/>. The campaign's indices are <c>0 .. CampaignCount - 1</c>, which
        /// <see cref="Load"/> guarantees by refusing a campaign entry behind an Extras one.
        /// </summary>
        [JsonIgnore]
        public int CampaignCount
        {
            get
            {
                if (Extras == null || Extras.Count == 0) return Count;

                for (int i = 0; i < Count; i++)
                    if (IsExtra(i)) return i;

                return Count;
            }
        }

        /// <summary>How many blocks the campaign is in: what "chapter 3 of 7" counts to.</summary>
        [JsonIgnore]
        public int CampaignBlockCount
        {
            get
            {
                int campaign = CampaignCount;
                return campaign == 0 ? 0 : BlockNumber(campaign - 1);
            }
        }

        /// <summary>
        /// The part of the set <paramref name="index"/> stands in, the campaign or the Extras: its first entry and how many
        /// it holds. What a count shown to the player, a level's number and "is there a next level" are taken in, so the
        /// campaign ends on its own last level and an Extras level is not "level 71".
        /// </summary>
        public void PartRange(int index, out int first, out int count)
        {
            int campaign = CampaignCount;

            if (IsExtra(index)) { first = campaign; count = Count - campaign; }
            else { first = 0; count = campaign; }
        }

        /// <summary>Where <paramref name="index"/> stands in its part (<see cref="PartRange"/>), counting from 0.</summary>
        public int PlaceInPart(int index)
        {
            PartRange(index, out int first, out _);
            return index - first;
        }

        /// <summary>
        /// Whether a level follows <paramref name="index"/> <b>in its own part</b>: the campaign's last level has none, so
        /// its result offers no "next" and play never runs on from the campaign into the Extras.
        /// </summary>
        public bool HasNextInPart(int index)
        {
            if (index < 0 || index >= Count) return false;

            PartRange(index, out int first, out int count);
            return index + 1 < first + count;
        }

        /// <summary>Which block of its part <paramref name="index"/> is in, counting from 1, as <see cref="BlockNumber"/> does for the whole set.</summary>
        public int BlockNumberInPart(int index) =>
            IsExtra(index) ? BlockNumber(index) - CampaignBlockCount : BlockNumber(index);

        /// <summary>How many blocks the part <paramref name="index"/> stands in holds.</summary>
        public int BlockCountInPart(int index) =>
            IsExtra(index) ? BlockCount - CampaignBlockCount : CampaignBlockCount;

        #endregion

        #region The tools' grants

        /// <summary>
        /// The first entry of the block <see cref="PrismFrom"/> names: the level the Prism arrives on (#1273), or -1 in a set
        /// that names none. The Prism turns the loaded ball into a rainbow ball, which takes the colour that completes a
        /// group where it lands. It stands where the Swap stood until 2026-11-30: a second outside player called the Swap
        /// useless ("a ball with nowhere to go is not wanted next turn either"), and the owner's own wish for it was a tool
        /// that picks the colour that is best now.
        /// </summary>
        [JsonIgnore]
        public int PrismFromIndex
        {
            get
            {
                if (string.IsNullOrWhiteSpace(PrismFrom)) return -1;

                for (int i = 0; i < Count; i++)
                    if (Levels[i].Block == PrismFrom) return i;

                return -1;
            }
        }

        /// <summary>How many Prism charges a level that offers it starts with (the owner, 2026-11-30: three for now).</summary>
        public const int PRISM_CHARGES = 3;

        /// <summary>
        /// How many Prism charges the level at <paramref name="index"/> starts with (#1273): <see cref="PRISM_CHARGES"/>
        /// from <see cref="PrismFromIndex"/> on, none before it, and none in an index outside the set or in a set that
        /// names no <see cref="PrismFrom"/>. A rule of the campaign's shape rather than a property of each level file, so
        /// no level was touched and a level file can still be moved between chapters. Never carried over to the next level.
        /// <para>
        /// ⚠ <b>What the set grants, not what a session holds</b>: an Extras level stands behind the whole campaign, so
        /// this hands it every tool, and <see cref="CampaignRules.PrismChargesAt"/> is what a session asks, which hands
        /// an Extras level only the tools the player has reached in the campaign.
        /// </para>
        /// </summary>
        public int PrismChargesAt(int index)
        {
            int from = PrismFromIndex;
            return from >= 0 && index >= from && index < Count ? PRISM_CHARGES : 0;
        }

        /// <summary>What an entry's <see cref="LevelSetEntry.Teaches"/> says on the Cut's lesson level (#692).</summary>
        public const string TEACHES_CUT = "cut";

        /// <summary>
        /// The Cut's <b>lesson level</b> (#692): the entry whose <see cref="LevelSetEntry.Teaches"/> is
        /// <see cref="TEACHES_CUT"/>, or -1 in a set that names none. The owner's ruling of 2026-12-09: the Cut is explained
        /// on one tall, dense level where a cut plainly pays, and <b>it arrives there</b>, its chip and its card together, so
        /// no level shows a Cut before the one that explains it. Until then it arrived with a chapter (the Tower's first
        /// level, #1269), which did not ask whether a cut pays on that level: two players called the tool useless.
        /// </summary>
        [JsonIgnore]
        public int CutLessonIndex
        {
            get
            {
                for (int i = 0; i < Count; i++)
                    if (Levels[i].Teaches == TEACHES_CUT) return i;
                return -1;
            }
        }

        /// <summary>
        /// How many Cut charges the level at <paramref name="index"/> starts with (#213): one from the Cut's lesson level
        /// on (<see cref="CutLessonIndex"/>), none before it, and none outside the set or in a set that names no lesson
        /// level. Never carried over to the next level. As <see cref="PrismChargesAt"/>, this is what the set grants: a
        /// session asks <see cref="CampaignRules.CutChargesAt"/>.
        /// <para>
        /// ⚠ <b>The lesson level's own Cut is that level's, not the campaign's</b>: whatever later decides how many Cuts a
        /// player holds (a stock chosen before a level, #990) may change every level after it and must leave the lesson
        /// level at least this one, or the card there explains a tool the player does not have.
        /// </para>
        /// </summary>
        public int CutChargesAt(int index)
        {
            int lesson = CutLessonIndex;
            return lesson >= 0 && index >= lesson && index < Count ? 1 : 0;
        }

        #endregion

        /// <summary>
        /// One level's rules as a line for a log — what the file actually says, with each absent rule spelled
        /// out as the thing it means rather than left blank. It lives here so the vocabulary ("unlimited
        /// shots", "ceiling holds") is written once instead of at every place that reports a level.
        /// <para>
        /// It reports only what was <b>authored</b>. Whether an authored budget and an authored ceiling step
        /// agree with each other cannot be told from here — see <see cref="LevelSetEntry.CeilingStep"/>.
        /// </para>
        /// </summary>
        public string DescribeRules(int index)
        {
            LevelSetEntry entry = Levels[index];

            string shots = entry.Shots.HasValue ? $"{entry.Shots.Value} shots" : "unlimited shots";
            string ceiling = entry.CeilingStep.HasValue ? $"ceiling every {entry.CeilingStep.Value}" : "ceiling holds";
            string par = entry.Par.HasValue ? $"par {entry.Par.Value} s" : "no par";

            //The unlock gate is deliberately not in this line: these are the rules a level is PLAYED under,
            //and the gate is over by the time one is — the picker presents it on the locked entry itself. Nor what the
            //level teaches (#692): the picker's panel and the level card show this line a clause a row
            return $"{shots}, {ceiling}, {par}";
        }

        /// <summary>
        /// Cheap probe, mirroring <see cref="Level.IsLevelFile"/>: true when the file is a JSON object carrying
        /// the level-set marker. A level, a plain map or anything unreadable returns false.
        /// </summary>
        public static bool IsLevelSetFile(string path)
        {
            try
            {
                using (Stream stream = ShippedFiles.OpenRead(path))
                using (JsonDocument doc = JsonDocument.Parse(stream))
                {
                    return doc.RootElement.ValueKind == JsonValueKind.Object
                        && doc.RootElement.TryGetProperty("format", out JsonElement format)
                        && format.ValueKind == JsonValueKind.String
                        && format.GetString() == FormatMarker;
                }
            }
            //Best-effort, exactly as Level.IsLevelFile is: a directory, an ACL-denied path, an invalid path or
            //malformed JSON all mean "not a level set" rather than an exception out of a probe
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// One level in a <see cref="LevelSet"/>: the file it lives in, what to call it, and the rules it is
    /// played under.
    /// <para>
    /// The rules live here rather than in the level file because this is the only place that can annotate a
    /// <b>plain map file</b> — a hand-drawn <c>.json</c> map has nowhere to put metadata of its own, and
    /// putting the rules in the <see cref="Level"/> format would force every such map to be converted first.
    /// They are all <b>nullable</b>, and null means "no rule" rather than zero: a set authored before rules
    /// existed has to keep playing exactly as it did, and a sentinel number cannot say the difference between
    /// "unlimited" and "none". What each null falls back to is documented at the point it is <i>read</i>, not
    /// here — the game decides what an absent rule means, and this only records that it is absent.
    /// </para>
    /// </summary>
    public sealed class LevelSetEntry
    {
        /// <summary>
        /// The level's file, relative to the set's own directory. Either a full <see cref="Level"/> file or a
        /// plain map file — both are <c>.json</c> and the loader probes, so a set can mix them.
        /// </summary>
        [JsonPropertyName("file")]
        public string File { get; set; }

        /// <summary>Display name (optional; the file name stands in when it is missing).</summary>
        [JsonPropertyName("name")]
        public string Name { get; set; }

        /// <summary>
        /// Which <b>block</b> — chapter, if you like — this level belongs to (#184). A run of
        /// <i>consecutive</i> entries carrying the same name is one block; null on every entry, which is what
        /// every set authored before this said, means the set has no blocks and nothing celebrates one.
        /// <para>
        /// <b>A name on the entry rather than a size on the set</b>, and there were three candidates. A
        /// <c>blockSize</c> would have been cheapest, but it can only make blocks that are all the same length
        /// and it gives the player's milestone nothing to be called — "BLOCK 3 COMPLETE" is a number, where
        /// "THE TOWER COMPLETE" is a place. Grouping by the levels' own <c>scene</c> would need no new field at
        /// all, but a scene is a property of the level <i>file</i> and the grouping is a property of the
        /// <i>order</i>, so two sets sharing a level could not chapter it differently — and it would name a
        /// block after its backdrop, which is a coincidence of this campaign rather than a rule. The name here
        /// says what the grouping is <b>for</b>, sits with the other per-entry rules for the reason this type's
        /// own remarks give, and needs no arithmetic to read.
        /// </para>
        /// <para>
        /// <b>Consecutive is enforced</b> by <see cref="LevelSet.Load"/>: the same name may not open a second
        /// run later in the set. A block is a stretch of the campaign, so a name appearing in two places is
        /// either a typo or a milestone that would fire twice, and both are worth refusing at the file rather
        /// than explaining in play.
        /// </para>
        /// </summary>
        [JsonPropertyName("block")]
        public string Block { get; set; }

        /// <summary>
        /// How many balls the level grants. <b>Null means unlimited</b> — the sandbox the game has today, and
        /// what every set authored before rules existed keeps. Running out with the field uncleared is one of
        /// the two ways to lose; the other is <see cref="CeilingStep"/>.
        /// </summary>
        [JsonPropertyName("shots")]
        public int? Shots { get; set; }

        /// <summary>
        /// The <b>total stars</b> the campaign must have collected before <i>this</i> level unlocks
        /// (see <c>PlayerProgress.TotalStars</c>). Null (or zero) means the level is open from the start.
        /// <para>
        /// It replaced a per-level <c>minScore</c> gate that no shipped set ever authored: a raw score is
        /// meaningless to a player as a target, while stars are the very thing the result screen headlines —
        /// and gating on the campaign's <i>total</i> makes every level played contribute, instead of one
        /// number on one level deciding everything (#111). On the entry it locks rather than on the entry
        /// before it, so the picker can read each level's own gate straight off it.
        /// </para>
        /// </summary>
        [JsonPropertyName("minStars")]
        public int? MinStars { get; set; }

        /// <summary>
        /// Shots between two descents of the glass ceiling. <b>Null means the ceiling holds still.</b>
        /// <para>
        /// This and <see cref="Shots"/> are <b>not independent</b>: the descent is driven by shots and the
        /// death line is fixed, so the geometry already implies a shot limit of its own. Authoring both
        /// carelessly leaves one of them dead — either the budget runs out with the ceiling still high, or the
        /// ceiling arrives with shots to spare. Nothing here can check that, because the implied limit depends
        /// on the ceiling's travel and the death line, which are the game's geometry and not the set's data;
        /// the cross-check belongs with whoever moves the ceiling.
        /// </para>
        /// </summary>
        [JsonPropertyName("ceilingStep")]
        public int? CeilingStep { get; set; }

        /// <summary>
        /// One in how many balls loaded into the magazine is a <c>BallKind.Wildcard</c> (#330).
        /// <b>Null — which every shipped entry is — means the level hands out none.</b>
        /// <para>
        /// It sits here rather than in the level file because it is a <b>difficulty</b> rule and not a property
        /// of the picture: a wildcard is a free match, so how often one arrives is most of how hard the level
        /// is, which is exactly what <see cref="Shots"/> and <see cref="CeilingStep"/> are and why they live
        /// here too. The same map can then be an easy level and a hard one.
        /// </para>
        /// <para>
        /// The cadence is counted, not diced, and it counts balls <i>dealt</i> — so a level with <c>4</c> here
        /// starts with a wildcard already in the visible queue, which is the point: the player is meant to see
        /// the rule rather than be surprised by it.
        /// </para>
        /// <para>
        /// It carries no format bump, on the ball style's argument (#258): an older build ignores an unknown
        /// property and plays the level with an ordinary magazine. Unlike a ball style that is a degraded
        /// <i>look</i>, that is a degraded <i>difficulty</i> — the level is harder, not broken — and the
        /// campaign ships none, so no shipped file changes meaning on an older build.
        /// </para>
        /// </summary>
        [JsonPropertyName("wildcardEvery")]
        public int? WildcardEvery { get; set; }

        /// <summary>
        /// The level's <b>par time</b> in seconds of the play clock (#1045): the time bonus is whole at the start, half gone
        /// at par and gone at twice par (<c>ScoreKeeper.TimeBonusAt</c>). <b>Null means no par and no time bonus</b>, which a
        /// set authored before it keeps (a plain map, a hand-made set).
        /// <para>
        /// <c>Tools/LevelGen</c> writes it for every level of the campaign: 10 s and 2.5 s for every shot LevelGen's casual
        /// player takes to clear the level (<c>DropProbe</c>, the player the owner's own clears were fitted to), rounded up to
        /// 5 s. A difficulty rule like <see cref="Shots"/>, so it sits here and is in the <c>LevelIdentity</c>: a retuned par
        /// is a fresh board. No format bump: an older build ignores it and pays no time bonus.
        /// </para>
        /// </summary>
        [JsonPropertyName("par")]
        public int? Par { get; set; }

        /// <summary>
        /// The tool this level <b>teaches</b> (#692): <see cref="LevelSet.TEACHES_CUT"/> on the Cut's lesson level, null on
        /// every other. The tool arrives on this level (<see cref="LevelSet.CutChargesAt"/>), so its card comes up here and
        /// no earlier level shows its chip, and this level always grants it. A property of the entry and not of the
        /// campaign's shape, because the level is chosen for what a cut does on it (<c>LevelGen --cuts</c>), not for where
        /// it stands. Not in the <c>LevelIdentity</c>, as no tool's grant is: a board does not ask which tools were held.
        /// </summary>
        [JsonPropertyName("teaches")]
        public string Teaches { get; set; }
    }
}
