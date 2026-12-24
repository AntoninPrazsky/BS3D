# Map, level and level-set formats

Part of [Formats and tools](../formats-and-tools.md).

Serialization is **System.Text.Json**; STJ has no multidimensional arrays, so `Balls3DArrayJsonConverter` reads and writes the nested `[x][z][level]` shape of the legacy map files. Types carry `[JsonPropertyName]` only. Loaders validate and throw except where noted. Player files: [Player files](player-files.md).

A scene's tunable look is a `SceneConfig` POCO per `SceneKind` in `Prazsky.Core/Render/Config/`, **fixed in code and nowhere else** since format 2: a level names its scene and never carries a config, so a change to a scene's defaults reaches every level of it with no file to regenerate. `SceneRenderer` reads it once, at load; there is no runtime re-apply ([The map editor](map-editor.md)).

## The map

`BallPositionTypes`: field dimensions `sx`/`sz`/`l` stored **separately** from the layout `b`, the nested `[x][z][level]` array of cells `{x, y, z, t, k}`. The array may be smaller than the field, and hangs at its top: every shipped level's is shallower, with the levels below left to grow into. A legacy map without `sx`/`sz`/`l` still loads (`BallsMap` adds the extra bottom levels).

- **`t`** is the colour (`BallType`); **`k`** the `BallKind`, written **only when not `Normal`** (`WhenWritingDefault`), so older maps round-trip byte for byte.
- **A colour or kind this build does not define is refused** with the cell named (`InvalidDataException`, when the map is built; `Level.Load` does not look at colours): it used to hang an undrawn ball that could never match, an unclearable level.
- ⚠ A kind adds no format bump, so **an older build plays a level with kinds using ordinary balls**: a different level, with nothing on screen to say so. A kind is not a fourteenth colour and must never become one ("Special ball kinds" in `docs/game-session.md`).

## The level (`"format": "bs3d-level"`)

A level bundles a map with the **name** of its scene and the sky dome, and nothing derivable. `Level.IsLevelFile` is the cheap probe that tells it from a plain map (both `.json`). Nulls are omitted on write.

| Field | Meaning |
|---|---|
| `format`, `version` | `"bs3d-level"`, `Level.CurrentVersion` (2) |
| `name`, `author` | display name, author |
| `sky` | sky dome number (default 1) |
| `scene` | the scene's name |
| `music` | a music family or one recording's stem |
| `balls` | the ball material |
| `weather` | `"clear"`, `"scattered"`, `"mixed"`, `"broken"`, `"overcast"`, `"storm"`; absent or unknown means the scene's own |
| `map` | the ball map |
| `crates` | `{x, y, z, w, h, d}` boxes in world units (centre from the field's floor on its axis, full sizes) a shot banks off ("Crates" in `docs/game-session.md`) |
| `softness` | `{"hz", "damping"}`, the lattice spring |

**Not stored**: ceiling, physics statics and cannon and camera placement are derived from the map size at load.

- **`scene`** is a plain name, the `scene=` command line's own keys (`SceneCatalog.TryParse`/`ParseKey`; `"neon"` is the neon city), read by `SceneNameJsonConverter`. **Lenient**: an unknown name is a null scene and the consumer keeps its backdrop. A **version-1** file (`"scene"` a whole `SceneConfig` on a `"kind"` discriminator) still loads: only `kind` and `Neon` are read.
- **Readers and writers.** The Testbed and editor probe a file and route a level through the scene and sky switch, a plain map through the layout-only path; a broken file logs and leaves the running program untouched. A level opened and saved unedited by the editor is the same file ([Saving a level](map-editor.md#saving-a-level-1418)). `Level.Save` and `LevelSet.Save` state LF themselves (#1417), since both files are committed and System.Text.Json would write CRLF on Windows; `Load` takes either ending.
- **`sky` is inert for the seven sky-replacing scenes** (space, dream, cavern, Moon, aurora, Grid, big top; `SceneRenderer.ReplacesSky`): no dome is drawn and the scene's own `*LightingConfig` overrides the rig. It only pins `_skyDomeNumber`, what B/NumPad1 cycle *from*.
- **`music`** is a **family** in `Game/Music` (`"pulse"`, `"summit"`, `"nocturne"`, `"mural"`, `"ember"`, …) or **one recording** by file stem (`"ember-punk-03"`), which pins it (of a family, each level of a chapter plays the recording at its place, #1200); `"dechovka"` aliases `mural`, `"bohemia"` `summit`. Absent hands the choice to the set's positional rotation, where a level's *position* picks the family. **Every level in `Game/Levels` names its theme** (a positional rotation would silently rescore the campaign when the order changes). A string, not an enum, because the music lives in the game executable: resolved by `GameMusic.SetTheme`, case- and whitespace-insensitively. ⚠ **An unknown spelling falls back without an error (a `[music]` line is all), not to Pulse but to whatever the level's position gives**, so it reads as if the field were absent; LevelGen echoes each level's theme off the *loaded* file ("A level's place picks its recording" in `docs/game-feedback/music.md`).
- **`balls`** is one of ten `BallStyle` names, lowercase (`BallStyles.ToName`): `beach`, `bubble`, `marble`, `wool`, `metal`, `ice`, `gem`, `plasma`, `lava`, `porcelain`. Absent is the beach ball, an unknown spelling reads as absent, `Level.Save` writes whatever is set (LevelGen states `beach` for the levels that wear it; the editor leaves the default out unless the file stated it), and nothing in the simulation or score reads it ("Ball rendering" in `docs/rendering.md`). No bump (an older build draws vinyl).
- **`softness`** (`SoftnessSpec`) is the spring every socket **between two balls** gets once the cluster is built and on every ball landing after (`LatticeSoftness`; the Game's `ReleaseCluster`, the contact handler's `LatticeSpring`); the glass's anchors keep the builder's critically damped spring. Absent is the stiff spring (a dense lattice hangs as one rigid body); `hz` alone is critically damped (`damping` 1). **`Level.Load` refuses a spring the solver cannot hold**: frequency `SoftnessSpec.MIN_FIGURE` to `MAX_FREQUENCY` (half the simulation step rate), damping `MIN_FIGURE` to `MAX_DAMPING`. It is per **level** (a strand is springs in series and sags far more than a block), and the sag gate and Testbed hang a level at its own spring (`softness=` pins another). No bump (an older build hangs it stiff: a different level, with its own board).

## The level set (`"format": "bs3d-levels"`)

`LevelSet` (`Levels.json`, `CurrentVersion` 1) lists level files **in play order**; each `LevelSetEntry`'s `file` is relative to the set's directory and may name a level or a plain map. Two optional fields beside the list say which part of it is the game and where the Prism arrives (#1387):

| Set field | Meaning |
|---|---|
| `extras` | the names of the blocks that are **outside the campaign**, the game's unfinished chapters; absent means every block is the campaign's |
| `prismFrom` | the name of the block whose first level the Prism arrives on; absent means the set hands out no Prism |

| Entry field | Meaning |
|---|---|
| `file` | the level file (the key a save uses) |
| `name` | display name; the file name when absent |
| `block` | the chapter the entry belongs to |
| `shots` | ball budget; null is unlimited |
| `minStars` | the campaign **star total** at which it unlocks; absent on every entry of an Extras block, which is always open |
| `ceilingStep` | shots between two descents of the glass; null holds still |
| `wildcardEvery` | one in every N dealt balls is a wildcard (a free match); null is none |
| `par` | the par time in seconds of the play clock the time bonus is measured against (#1045); null is no par and no time bonus |
| `teaches` | the tool this level teaches (#692): `"cut"` on the Cut's lesson level, absent on every other. The Cut arrives on that level (`LevelSet.CutChargesAt`) and that level always grants it; `Load` rejects any other word, a second lesson level and a lesson level in an Extras block |

- The rules sit on the entry because the set is the only place that can annotate a **plain map**, and because they are difficulty, not picture. **Null means "no rule", not zero**, so older sets keep playing as they did. `Load` rejects a rule present but meaningless: a zero budget, a zero ceiling step, a negative star gate, a wildcard cadence of zero, a par of zero seconds. `wildcardEvery` adds no bump (an older build ignores it and plays a *harder* level), and neither does `par` (an older build pays no time bonus). `Tools/LevelGen` writes `par` for every level ([LevelGen](levelgen.md#the-par)); a hand-made set without it plays with no time bonus, where four stars are out of reach.
- **Blocks**: a run of **consecutive** entries with the same `block` name; null everywhere means no blocks. **`LevelSet.Load` refuses a name that opens a second run later in the set.** `HasBlocks`, `BlockName`, `BlockRange`, `BlockNumber` and `BlockCount` walk the run on every call, not from a table built in `Load` (a set is built in memory as often as it is loaded).
- **One set, two parts** (#1387). The campaign's blocks come first and the Extras' blocks after them, `extras` names the latter, and the shipped `Levels.json` holds 140 entries: the campaign's seventy, then the Extras' seventy. **Why one set and not two:** the game names the level in play by a bare index everywhere (a session, the save's writes, the menu's preview, a launch argument), so with two sets a reader left unrouted would not fail, it would silently read the campaign's entry of the same number. With one set an index names one level, `level=<n or name>` resolves all 140, and the save (keyed by file) and each level's board key (`LevelIdentity`) are unchanged. The Extras are named by **block** and not counted, so a level added to the campaign moves no boundary: `CampaignCount` is the index of the first Extras entry. What a player is shown is numbered within the entry's own part (`PartRange`, `PlaceInPart`, `BlockNumberInPart`, `BlockCountInPart`: level 1 to 70 and "chapter 3 of 7" in each part), and `HasNextInPart` is false on the campaign's last level, so play never runs on from one part into the other.
- **`Load` refuses**, each for a file that would otherwise play wrong without a word: an `extras` name no level carries, one named twice or an empty one (a misspelt chapter would stay in the campaign and on the boards); a set whose every block is in `extras` (no campaign); **a campaign entry after an Extras one**, because the campaign is a prefix (every walk of it is `0 .. CampaignCount - 1`, so a campaign chapter behind an Extras one would be counted out with it); **an Extras entry with a `minStars` above 0** (an Extras level is always open, so a price would be a number nothing reads: omit it) or **with `teaches`** (a tool's lesson level is in the campaign); and **a `prismFrom` no level carries** (a misspelt one would take the Prism out of every level) or **that names an Extras block** (the Prism arrives in the campaign). `prismFrom` is a block's name and not its number because a chapter's number moves whenever one is taken out or put in.
- **What the set grants and what a session holds.** `PrismChargesAt(index)` is `PRISM_CHARGES` (3) from the first level of the `prismFrom` block on, and `CutChargesAt(index)` is 1 from the Cut's lesson level (`teaches: "cut"`) on, none before: **what the set grants by position**, so every Extras level, standing behind the whole campaign, has both. A session asks `CampaignRules.PrismChargesAt` and `CutChargesAt`: the set's grant for a campaign level, and for an Extras level a tool only once the player has **reached** it in the campaign (started or finished the level it arrives on, or any campaign level after it; the debug unlock has reached everything), else 0. The Extras are open from the first launch, and no level shows a Cut before the one that explains it (#692).
- **An Extras level is open, earns stars that count nowhere, completes nothing and sends nothing** (the owner's ruling of 2026-12-19). The save records its stars and best like any level's and its tile shows them, but `CampaignRules.TotalStars` leaves them out ([Player files](player-files.md)); it has no skip and finishes no chapter; the campaign completes on its seventieth level whatever the Extras hold; and nothing of it goes online (its start, ending and play counts are handed to nothing, no board is asked for it, and [ScoreSim](score-sim.md)'s ceilings table has no row for it). The game lists these chapters under Extras > Unfinished Chapters, over a line that says they are work in progress, not part of the game and counted nowhere (`ExtrasCopy`, `docs/game-shell/front-end-pages.md`); `unfinished[=<chapter 1 to 7>]` opens that page at boot (testing only).

### `LevelIdentity`: which online board a clear belongs to (#549)

An entry's `file` plus a hash: SHA-256 over the level file's bytes **with every carriage return dropped and nothing else normalized**, then one rules line `\nshots=30;ceilingStep=5;wildcardEvery=-;par=40` (an absent rule is `-`), cut to `HashLength` (16) hex characters. **That layout is the contract: change it and every board starts again.** The par joined it with rules v2 (#1045), whose version bump started every board again anyway.

- A regenerated level or a retuned `shots`, `ceilingStep`, `wildcardEvery` or `par` changes the hash (a new board); a renamed `name`, re-chaptered `block`, moved `minStars` or moved `teaches` does not (no tool's grant is in the hash), and neither does naming a block in `extras`: a level's key is the same in either part, though one of an Extras block is on no board. Scoring rules are `ScoreKeeper.RulesVersion`, sent beside the hash and bumped in the same commit as any rate or rule change.
- ⚠ CRs are dropped because a checkout from before the repository went LF kept CRLF level files and hashed 51 of 120 levels differently: every submission for them would have been refused as unknown, silently.
- The game prints the identity as the last word of the `[levels] Loaded` line (`board One.json#113e5b5cdc39b7a9`; an Extras level's says `an Extras level on no board (its file's key ...)`); [ScoreSim](score-sim.md)'s ceiling table uses the same function.
