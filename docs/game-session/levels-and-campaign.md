# Levels and the campaign

Part of [The game: a session](../game-session.md).

## The set and its files

- **The order lives in the set, never in the directory listing** (a filesystem order would silently promote whatever was dropped in). `Game/Levels/Levels.json` is a `LevelSet` (`"format": "bs3d-levels"`, `Prazsky.BS3D/Levels/LevelSet.cs`): entries in play order, as objects so they can carry rules, paths relative to `LevelSet.Directory`. `LevelSet.Load` validates and throws. Levels are plain `Content` copied beside the exe, not MGCB assets: editable without a rebuild.
- `InstallLevel` probes `Level.IsLevelFile`: a full level's scene and sky are applied; a plain map (`sx`/`sz`/`l`/`b`) leaves the scene the player picked.
- **An entry's rules** (optional): `shots` (budget; null unlimited), `minStars` (the star total it unlocks at), `ceilingStep` (shots between glass descents), `wildcardEvery` ([Special balls: shot and mass](special-balls-shot-and-mass.md)), `par` (the par time the time bonus drains against, #1045: [Scoring](scoring-and-stars.md)). `LoadLevelSet` logs every entry's rules at startup. `shots` and `ceilingStep` are **not independent** and `LevelSet` does not cross-check them ([A level from start to end](level-flow.md) has the sum).
- **Nothing about a missing or broken level is fatal**: a null set or a parse failure falls back to `BuildFallbackMap`, a stepped square pyramid apex down in four colours (`DEFAULT_BALL_TYPES`, fixed seed; half a unit narrower a side per level, because levels are offset by 0.5 and a whole-cell step zig-zags the flank).

## The campaign: 140 levels in fourteen blocks of ten

The `block` field gives the order: the Meadow, Gallery, Coil, Tower, Silhouettes, Reveal, Quarry, Grid, Nebula, Big Top, Eruption, Spectrum, Arcade, Mirage (the owner's ordering: gentle to epic, with a lighter breather after a hard chapter). A block is one scene, dome, music theme, ball material and statable style. `Tools/LevelGen` writes the set (`CampaignSet.BLOCKS` is a table of sizes, not a constant, because a size that can differ is the thing that was learned); see "The campaign is fourteen blocks" in `docs/formats-and-tools.md`.

- **Colossus** closes the Quarry and is its hardest level (#849): a giant holding the glass up on both arms, the arch between its legs and a crystal buried in its chest on a cord up through its head, in six colours with the glass every four shots.
- **One** (Cannonball), the fourth level of the Meadow and the first pyramid after the three flat sheets (Pennant, Rainbow, Zigzag), is generated, its colours on its four walls (the two facing walls share one: the gun starts on +Z).
- **The Coil swings** (slender links; deliberately not tall): its 12-14-deep layouts sit in **17-18-level** fields (eight of the ten at 18), the empty levels being the swing's clearance.
- **The Mirage is the first block whose subject is a rule**: five levels of glass (met first in the Silhouettes, #736), five of rock, one kind a level (the bomb joins from the third rock level, `Seam`, #879); the campaign-complete moment is a clear of its last entry, `Cairn`.
- The Prism and the Cut arrive in block 4, the Tower, the first chapter of tall levels ([Power-ups](powerups.md)).

## Authoring rules (`Tools/LevelGen` gates the first three)

- **The anchor layer must not be one colour**: a same-colour group spanning the top level is the last anchor for everything beneath, so one lucky ball drops the cluster (colour bands do this). Check *the largest same-colour group plus everything it anchors* as a fraction of the cluster: the pack runs 5-45 %, ~90 % is a firework.
- **The layout must not reach the field's wall**: a flank ball on the wall has no lateral neighbour, so a shot into its pocket sticks nowhere and bounces, costing a ball and the streak. `LevelGen.LateralMargin` makes every field two cells wider than its shape needs.
- **No ball may stand alone**: cells on one level touch only their four orthogonal neighbours, so a one-cell diagonal band touches nothing, and a lone ball needs two landed balls to make a group.
- **The magazine draws evenly among live colours** (`RandomBallType`; on a tall level among the ones hanging in the gun's reach, #1268, [The magazine](magazine-and-transmute.md)), so the colour count *is* the difficulty. **Large standing groups are primed**: a group of `MINIMUM_CLUSTER_SIZE` does nothing until a ball attaches, then all of it goes (why big-plate levels clear in a few shots).

## A level's length is its groups

**The shots a clear takes follow the level's count of same-colour groups, and hardly its balls** (#1274). A group is balls of one colour joined through the lattice: one thing a player has to find a shot for, whatever rides on it. `BallsMap.CountSameTypeGroups` counts them by the match's own rule, and `LevelGen --play` prints the count as `grp` ([the probes](../formats-and-tools/levelgen-probes.md)).

- **Measured on the 140 levels** (`Research/Level-Length/groups-vs-shots.py` over the play table): against the play probe's median shots the groups read Spearman +0.90, the balls +0.31, the colours +0.19; against the second outside player's own clears (97 levels) +0.81, +0.28, +0.06. A straight line is **shots = 3.7 + 0.62 x groups** for the probe (77 % of the variance, median miss 2.0 shots, nine levels in ten within 5.8) and 3.3 + 0.61 x groups for the player (65 %); the ball count explains 5 % and 3 %. A group costs 0.82 of a shot for both.
- **It is a cause**: six shipped four-colour shapes recoloured into bricks of their own colours (`recolour.py` there; 24 variants, `--playfile=`) each ran along a line of its own, 0.50 to 0.84 of a shot a group with 97 to 99 % explained. Variants of 12 groups or fewer took 7 shots (median), those of 30 or more took 27. Cat as shipped is 11 groups and 11 shots; in 26 groups it took 27, in 42 it took 40.
- **So a design is brought to a length by its colouring**: the set's median is 19 groups (quartiles 13 to 29; 31 levels have 30 or more, 6 have 45 or more). 30 shots are about 43 groups, 45 shots about 67, 60 shots about 91; at the second player's 1.7 s a shot those are 51, 77 and 102 seconds.
- **The target is 45 to 90 seconds a level from the second chapter on** (the owner's decision, 2026-11-30, #1263): about 26 to 53 shots, so about 36 to 80 groups, where the second outside player's clears lasted 23 seconds and 13 shots. The first chapter is the tutorial's and stays short.
- **How the groups hang sets the slope**, so the count sets the scale and the probe confirms the level. Groups that fall as passengers of a few read under the line (Caldera 73 groups and 28 shots, Fume 41 and 21); groups that must be dug to read over it (Ship 22 and 30, Causeway 60 and 51). A shipped design can sit a third over its own brick line (Teapot: 17 groups and 18 shots as shipped, 18 groups and 12 shots in bricks).
- ⚠ **Blocks in all three directions do not multiply the groups with three or four colours**: a ball touches the level above across X and Z at once, so same-coloured blocks run together in staircases (Fish in 3-cell blocks of its three colours: 18 groups became 20). Bricks that run the shape's whole depth, slabs along one axis cut into bands of levels, need four colours for no two touching bricks to share one; blocks in three directions would need eight.
- The rules above still hold for every group: a one-colour anchor layer is one group however long the level, and a ball that stands alone is a group no single shot completes.
