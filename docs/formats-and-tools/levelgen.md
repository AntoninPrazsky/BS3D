# The level generator (Tools/LevelGen): command line, structure and the campaign

Part of [Formats and tools](../formats-and-tools.md).

`Tools/LevelGen` (plain `net10.0`, in `Game.sln`) **writes the campaign's levels and `Levels.json` and refuses a level that is not playable**; it exits non-zero when any level fails and **goes in front of a commit**. **Every level of the campaign is a design** it writes, scene, dome, music, material and the set entry's rules included. See [what it refuses](levelgen-gates.md), [the probes](levelgen-probes.md) and [design lessons](levelgen-design-lessons.md).

```
dotnet run --project Tools\LevelGen\LevelGen.csproj [output directory]
    [--sag[=<name,...>]] [--sagfile=<file,...>] [--clear] [--clearfile=<file,...>]
    [--arrival] [--arrivalfile=<file,...>] [--cuts] [--drops[=levels]]
    [--play[=<name,...>]] [--playfile=<file,...>] [--deals=<n>]
    [--softness=<Hz>[:<damping>]] [--wind=<acceleration>]
```

- With no directory it walks up from its bin directory to the first `Game\Levels`. A plain run writes the **whole** set. `--sagfile=`, `--clearfile=`, `--arrivalfile=`, `--playfile=` probe level files the set has never heard of and generate nothing; `--arrival`, `--cuts`, `--drops`, `--play` are read-only; `--sag` is opt-in (it plays whole levels in physics). `--softness=` and `--wind=` (#95, the game's gusting wind) set the sag probe's conditions.
- **An unknown option, or a second output directory, exits 2 before anything is written** (#574): flags were once read by looking for themselves, so `--sagg` ran a full regeneration and `-sag` became the output directory. The Testbed and Game print `[args] Ignored '…'` instead.
- **Prototypes** (#604) are emitted every run into `Game\Levels\Prototypes` through the same checks but into no set (play with `BS3D.exe levelfile=Levels\Prototypes\Butterfly.json`; `Concertina.json` is the glass core of #1290, a toy for a mechanism); the published download leaves the folder out. A level being redrawn to the length target (#1278) is a prototype first, played under a set entry of about its budget (`level=Crown levelfile=Levels\Prototypes\<file>`), and takes its level's place once the owner has played it: Cat, Fish, Umbrella, Bell, Teapot, Key, Rocket, Coronet, Guitar and Anchor did (the whole Aurora chapter), and the whole Tower (Column, Crown, Lean, Pagoda, Horn, Helix, Spyglass, Organ, Pylon and Belfry), and the whole Desert but Rope, kept as it shipped (Minaret, Pendant, Basket, Pendulum, Web, Crane, Mobile, Bridge and Knot), and in Neon City Ghost, Tetra, Twist (in Cabinet's place), Weave (in Giza's), Spiral (in Cube's) and Orb (in Globe's), and in the Cavern Brilliant (in Spark's), Cask (in Spring's), Kernel (in Mango's, once its button was glass) and Plumb (in Scales', once its tube had glass windows). `Bulb.json` (half of Onion's bulb hung by its cut face, ten spiral staves) is played under Onion's, `Frond.json` (Fossil's fern in a larger stone hung by its widest section, twenty staves, glass windows) under Fossil's, `Druse.json` (Grotto's crate in narrower stripes of four colours, glass windows) under Grotto's, `Casket.json` (Chest's pearl in a larger box of four slat colours, a glass button in its floor) under Chest's, `Brig.json` (Ship's tank in one-cell stripes of four colours, glass windows from its bottom) under Ship's, and `Lamp.json` (Lantern's plugged drum in twelve staves of a skin and a bulk, green and magenta plugs, glass windows) under Lantern's.

## Source layout (#386, #597)

One `partial class Program`: `Program.cs`, `Cli.cs` (`Main`, flag refusal, the **play-order** arrays, runners), `Design.cs`, `LevelEmitter.cs` (`Emit`, `HollowOut`, `RepairLonelyBalls`), `LevelGates.cs` (`Validate` and every gate), `CampaignSet.cs` (`BLOCKS`, `MUSIC_*`, `BALLS_*`, `WriteLevelSet`, `MinStarsAt`), the probes, and `Designs/BlockNN_Name.cs` (numbered by the order blocks were *written*; a helper two blocks use goes in `Designs/Shared.cs`). A new block is a new file plus a row in the tables. ⚠ **A static initialiser must not read a static field declared in another file of the partial class** (the initialisation order of the parts is unspecified).

## The set: fourteen blocks of ten

`CampaignSet.BLOCKS` is a table and `Cli.Main` hands `WriteLevelSet` the design arrays in play order: **the two must agree**. A block is one scene, one dome, one music family, one ball material and one statable style (below: scene with its sky-dome number, where "inert" means the number changes no pixel; music family; ball material; style); its name is written into the *set*, derived from the entry's **position**, while a theme is written into the level *file*.

1. **The Meadow**: meadow (1), `bloom`, bubble balls; three flat sheets, then solids of revolution.
2. **The Gallery**: savanna (14), `mural`, wool balls; flat drawn walls from a bitmap.
3. **The Coil**: desert (6), `ember`, beach balls; slender links: the cluster springs.
4. **The Tower**: mountains (8), `nebula`, ice balls; deeper than the camera frames.
5. **The Silhouettes**: aurora (13, inert), `summit`, marble balls; black figures as solids, each hung its own way, and the campaign's first glass (#736).
6. **The Reveal**: cavern, `nocturne`, gem balls; a body with a payoff inside.
7. **The Quarry**: Moon, `lunar`, metal balls; chunky blocks, then one idea a level the gun can see (#742); Colossus, a giant holding the glass up with a crystal buried in its chest, closes it (#849).
8. **The Grid**: grid (13, inert), `pulse`, ice balls; named mathematical constructions.
9. **The Nebula**: space, `nebula`, plasma balls; tall open levels.
10. **The Big Top**: big top (13, inert), `bigtop`, wool balls; softer springs (7–13 Hz).
11. **The Eruption**: volcano (9), `magma`, lava balls; the glow is the load.
12. **The Spectrum**: city (11), `skyline`, porcelain balls; one hue family a level.
13. **The Arcade**: neon city (16), `neon`, metal balls; pixel art on hollow solids.
14. **The Mirage**: dream (10, inert), `mirage`, porcelain balls; glass and rock kinds. The rock five are kept light (328-433 balls, 14-32 standing groups; Seam's and Cairn's walls stop `SEAM_ROOF`/`CAIRN_ROOF` courses short of the glass), and **bombs stand from Seam on** (the third rock level; the Bomb's card is the Eruption's Vent): on the ends of the wall in Seam and Cairn, on the vein's rim in Obsidian (#879).

- **Order**: after the Quarry it is the owner's (2026-10-05): a hard chapter (by LevelGen's own figures the Quarry, Arcade and Eruption) is followed by a lighter or different one. The Mirage stays last and keeps the campaign's last word, which rides the set's last entry. The Prism is granted from `LevelSet.PRISM_FROM_BLOCK` (4, the Tower) and the Cut from its lesson level, which `CampaignSet.CUT_LESSON` names (Pagoda, the Tower's fourth) and the set carries as that entry's `teaches`.
- **Music**: each chapter has its own family of about ten recordings (#486), one per level opening ("The music (Game)" in `docs/game-feedback.md`; briefs in the sidecars in `Research/AI-Music`). A level that names no family, or one with no recordings, falls back to the set's positional rotation and plays whatever its place gives.
- **Materials** (`BALLS_*`, each constant's doc carries its reasoning) belong to the block like the music; metal goes flat on a dome with nothing to mirror, plasma washes out on a bright one, and the bubble is dearer than vinyl, so it sits on the smallest clusters.
- **A broken block is refused by the logic tests, not by the tool** (its gates are per level). `WriteLevelSet` groups its printout by block and reads scene, dome, theme and ball style back off the **level files the game will load**, printing `MIXED SCENES`, `MIXED`, `MIXED THEMES` or `MIXED BALL STYLES` where they disagree; `ChapterTests` fails on the same disagreement, and on a level naming no music family or one with no recordings in `Game/Music`.
- **The unlock ramp** is `MinStarsAt(position)`: the opener free, the second entry 1 star, then 1.5 × (position − 1) rounded down (`GATE_STARS_PER_LEVEL`, #1045). A function of *position*, so a moved design carries its new place's gate and a reorder rewrites `Levels.json` only (`PlayerProgress` is keyed by file). It holds at any length: a player who two-stars every level ahead holds 2*i* against a gate of about 1.5(*i* − 1), and the last gate is 207 against 556 at the 140th entry. Under rules v2 four stars are hard by design and a newcomer's clear earns 2.2 stars on average, so the ramp is held under ScoreSim's GATE TOO STEEP (1.5 a level).

### The par

**Every entry's `par`** (#1045) is written by `WriteLevelSet` from the level file it has just written: `ParTime.Of` plays it with `ClearProbe`'s casual player (any landing that completes a group, at random; the player the owner's own clears followed) 24 times, seeded by the file name, so a level moved in the order keeps its par and its board, and takes `ParRule.FromShots` of the mean shots rounded to a whole shot: 10 s + 2.5 s a shot, rounded up to 5 s. ⚠ **Not fewer plays**: the drop probe's six are too noisy for a figure that keys a board, where a par moved by one reseeding is a fresh board for nothing (`ParTime.DEALS` says what six cost). It costs about 35 s a run. A level the casual player never clears on the lattice gets no par and a warning (ScoreSim then refuses it). **`ParTime.FromPlay`** is the hook for measured pars: the median of five or more clears from v0.6.0 or newer replaces the formula for its level; it is empty, because no such export exists yet (#1143). The set's listing prints each par and what it came from (`par 40 s (casual 12 shots)`).
