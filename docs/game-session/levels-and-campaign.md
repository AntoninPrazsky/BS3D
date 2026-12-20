# Levels and the campaign

Part of [The game: a session](../game-session.md).

## The set and its files

- **The order lives in the set, never in the directory listing** (a filesystem order would silently promote whatever was dropped in). `Game/Levels/Levels.json` is a `LevelSet` (`"format": "bs3d-levels"`, `Prazsky.BS3D/Levels/LevelSet.cs`): entries in play order, as objects so they can carry rules, paths relative to `LevelSet.Directory`. `LevelSet.Load` validates and throws. Levels are plain `Content` copied beside the exe, not MGCB assets: editable without a rebuild.
- `InstallLevel` probes `Level.IsLevelFile`: a full level's scene and sky are applied; a plain map (`sx`/`sz`/`l`/`b`) leaves the scene the player picked.
- **An entry's rules** (optional): `shots` (budget; null unlimited), `minStars` (the star total it unlocks at), `ceilingStep` (shots between glass descents), `wildcardEvery` ([Special balls: shot and mass](special-balls-shot-and-mass.md)), `par` (the par time the time bonus drains against, #1045: [Scoring](scoring-and-stars.md)). `LoadLevelSet` logs every entry's rules at startup. `shots` and `ceilingStep` are **not independent** and `LevelSet` does not cross-check them ([A level from start to end](level-flow.md) has the sum).
- **Nothing about a missing or broken level is fatal**: a null set or a parse failure falls back to `BuildFallbackMap`, a stepped square pyramid apex down in four colours (`DEFAULT_BALL_TYPES`, fixed seed; half a unit narrower a side per level, because levels are offset by 0.5 and a whole-cell step zig-zags the flank).

## The campaign: 140 levels in fourteen blocks of ten

The `block` field gives the order: the Meadow, Gallery, Coil, Tower, Silhouettes, Reveal, Quarry, Grid, Nebula, Big Top, Eruption, Spectrum, Arcade, Mirage (the owner's ordering: gentle to epic, with a lighter breather after a hard chapter). A block is one scene, dome, music theme, ball material and statable style. `Tools/LevelGen` writes the set (`CampaignSet.BLOCKS` is a table of sizes, not a constant, because a size that can differ is the thing that was learned); see "The campaign is fourteen blocks" in `docs/formats-and-tools.md`.

- **A chapter ends on its hardest level, a boss level** (the owner, 2026-12-07, #1278): the Tower ends on Belfry, which he called one of the best levels he has played and lost at the line five times of seven ("you have to think and watch the level's structure"), with Pylon before it ("strong, dramatic, dense, hard"). A level whose idea is new to the chapter goes early, while it is still new: Lean, a tall level whose interest is its height, is the Tower's third, after Column and the short Crown, so a player meets it while some of the chapter's levels being tall is still news, and a level a player can cut through and clear quickly goes in the first half: Pagoda, which the owner cleared in 8 shots with 70 to spare by aiming high, is fourth (both the owner, 2026-12-08). Pagoda is also the Cut's lesson level, where the Cut arrives ("The grants: where each tool arrives" in `docs/game-session/powerups.md`): redraw it and the logic tests ask again whether a cut still pays there. Neon City (2026-12-14, the owner approved it on 2026-12-15) opens on Ziggurat and its two shortest clears, Trophy and Reel, puts Tetra in the middle, where the owner placed it, and closes on Ghost, which he put "towards the end", and Weave, which he called "rather harder": the longest of the ten and one of the three that lose 4 deals of 16 at the line. The Cavern (2026-12-20, the owner approved it that day) opens on Lamp, Brig, Casket and Druse, which he placed near the start or in the first half as he played them, rests on Brilliant and Plumb, which the play probe cleared in every deal, goes on through Kernel and Cask, which he did not place, and closes on Frond and Bulb, which he put in the second half: Bulb last, which he called the bigger and which is the probe's dearest (12 deals of 16 cleared, four out of shots). Moving a level moves its music, which is picked by its place in the chapter, so the family's order (`MusicOrder.STATED`) moves with it: Belfry kept the recording he praised on it.
- **What the game is: time and space, not only the aim** (the owner, 2026-12-11, #1278, having played the Desert's boss). On Knot a leg shot loose swings through the red line and he takes the rest of it within the line's three seconds; a clear shape lets the player find his way, and the level asks for focus on time and space, for moving the gun quickly. That, in his words, is what sets BS3D apart from a bubble shooter where the aim decides everything once the ball is fired, and where the game is meant to go: a level that hangs pieces able to swing to the line and be rescued (Crane, Knot) is the kind to draw.
- **Colossus** closes the Quarry and is its hardest level (#849): a giant holding the glass up on both arms, the arch between its legs and a crystal buried in its chest on a cord up through its head, in six colours with the glass every four shots.
- **One** (Cannonball), the fourth level of the Meadow and the first pyramid after the three flat sheets (Pennant, Rainbow, Zigzag), is generated, its colours on its four walls (the two facing walls share one: the gun starts on +Z).
- **The Coil swings** (slender links; deliberately not tall): its 12-14-deep layouts sit in **17-18-level** fields (eight of the ten at 18), the empty levels being the swing's clearance.
- **The Mirage is the first block whose subject is a rule**: five levels of glass (met first in the Silhouettes, #736), five of rock, one kind a level (the bomb joins from the third rock level, `Seam`, #879); the campaign-complete moment is a clear of its last entry, `Cairn`.
- The Prism and the Cut arrive in block 4, the Tower, the first chapter of tall levels: the Prism on its first level, the Cut on its lesson level, the fourth ([Power-ups](powerups.md)).
- **v1.0's levels clear, with fun, without a power-up** (the owner, 2026-12-12, #1263): the Prism and the Cut stay as they are and are tuned only after outside players have played. A colour a level also wears where the gun cannot reach it gets glass to go to, which stays in use (Tetra's eight pairs, #1278), not a tool. The play probe never uses either tool, so its figures measure this target.

## Authoring rules (`Tools/LevelGen` gates the first three)

**A level is a form, not a likeness** (the owner's rule for every level drawn from 2026-12-05 on, #1278; he had just played the Rocket, found it fun and not known it for a rocket from any side). It is never important that a level looks like an object of the real world, and at this lattice's size it cannot be made to. What is asked for is the most abstract, artful and eye-pleasing shape the balls can make: something not seen before that still sits with the eye as familiar and pleasant, "what is that? it looks nice!". **And it is judged in the round**: the game has 3D in its name and the player looks at the map from the sides, from other bearings and from further off, so a draft is photographed from several bearings and distances and not from the stand alone.

- **The anchor layer must not be one colour**: a same-colour group spanning the top level is the last anchor for everything beneath, so one lucky ball drops the cluster (colour bands do this). Check *the largest same-colour group plus everything it anchors* as a fraction of the cluster: the pack runs 5-45 %, ~90 % is a firework.
- **The layout must not reach the field's wall**: a flank ball on the wall has no lateral neighbour, so a shot into its pocket sticks nowhere and bounces, costing a ball and the streak. `LevelGen.LateralMargin` makes every field two cells wider than its shape needs.
- **No ball may stand alone**: cells on one level touch only their four orthogonal neighbours, so a one-cell diagonal band touches nothing, and a lone ball needs two landed balls to make a group.
- **The magazine draws evenly among live colours** (`RandomBallType`; on a tall level among the ones hanging in the gun's reach, #1268, [The magazine](magazine-and-transmute.md)), so the colour count *is* the difficulty. **Large standing groups are primed**: a group of `MINIMUM_CLUSTER_SIZE` does nothing until a ball attaches, then all of it goes (why big-plate levels clear in a few shots).

## A level's length is its groups

**The shots a clear takes follow the level's count of same-colour groups, and hardly its balls** (#1274). A group is balls of one colour joined through the lattice: one thing a player has to find a shot for, whatever rides on it. `BallsMap.CountSameTypeGroups` counts them by the match's own rule, and `LevelGen --play` prints the count as `grp` ([the probes](../formats-and-tools/levelgen-probes.md)).

- **Measured on the 140 levels** (`Research/Level-Length/groups-vs-shots.py` over the play table): against the play probe's median shots the groups read Spearman +0.90, the balls +0.31, the colours +0.19; against the second outside player's own clears (97 levels) +0.81, +0.28, +0.06. A straight line is **shots = 3.7 + 0.62 x groups** for the probe (77 % of the variance, median miss 2.0 shots, nine levels in ten within 5.8) and 3.3 + 0.61 x groups for the player (65 %); the ball count explains 5 % and 3 %. A group costs 0.82 of a shot for both.
- **It is a cause**: six shipped four-colour shapes recoloured into bricks of their own colours (`recolour.py` there; 24 variants, `--playfile=`) each ran along a line of its own, 0.50 to 0.84 of a shot a group with 97 to 99 % explained. Variants of 12 groups or fewer took 7 shots (median), those of 30 or more took 27. Cat as shipped is 11 groups and 11 shots; in 26 groups it took 27, in 42 it took 40.
- **So a design's length is in its groups**: the set's median is 19 groups (quartiles 13 to 29; 31 levels have 30 or more, 6 have 45 or more). 30 shots are about 43 groups, 45 shots about 67, 60 shots about 91; at the second player's 1.7 s a shot those are 51, 77 and 102 seconds.
- **The target is 45 to 90 seconds a level from the second chapter on** (the owner's decision, 2026-11-30, #1263): about 26 to 53 shots, so about 36 to 80 groups, where the second outside player's clears lasted 23 seconds and 13 shots. The first chapter is the tutorial's and stays short. **The Desert stays short too, about 15 to 20 shots** (the owner, 2026-12-08, #1278): its levels hang on slender links and spring, and played for 25 shots or more a slender rope's bounce reaches the line in 7 to 15 deals of 16 whatever its length, thickness, core or glass step; he chose to keep the spring over the length. A chapter's fields may differ level to level, and a redrawn level need not keep its ball count (the owner, the same day).
- **Against that target one of the sixty levels of chapters two to seven was long enough as it stood** (Reel, 40 groups; `Research/Level-Length/shortlist.py` over the play table, 2026-11-30), and **The whole Aurora chapter is drawn to it** (Cat, Fish, Umbrella, Bell, Teapot, Key, Rocket, Coronet, Guitar and Anchor), **and the Tower's Column and Crown** (#1278, each played by the owner as a prototype first: Cat 38 groups and 31 shots in the probe's hands where it took 11, 2026-12-01; Fish 40 groups and 33 shots where it took 12, 2026-12-02; Umbrella 33 groups, 40 glass balls and 39 shots where it took 16, 2026-12-02; Bell 39 groups and 43 shots where it took 20, 2026-12-02; Teapot 25 groups, 48 glass balls and 26 shots where it took 18, 2026-12-02; Key 29 groups, 16 glass balls and 28 shots where it took 12, 2026-12-03; Rocket 22 groups, 31 glass balls and 21 shots where it took 11, 2026-12-05; Coronet 24 groups, 32 glass balls and 23 shots where it took 19 and lost two deals of eight to the line, 2026-12-06; Guitar 24 groups, 52 glass balls and 25 shots where it took 15, 2026-12-06; Anchor 34 groups, 12 glass balls and 26 shots where it took 13 and lost two deals of eight to the line, 2026-12-06; Column 36 groups and 29 shots where it took 11 of its 90, 2026-12-06; Crown 30 groups and 26 shots where it took 14, 2026-12-06). The Aurora chapter is finished first, by the owner's choice. Ten have too few balls to hold 36 groups of six (three of the Coil's and seven of the Big Top's, 76 to 208 balls); the other forty-nine have the balls and not the groups (7 to 35). So the seventy are redrawn, and a few grown, not only chosen: of the seventy levels outside v1.0's chapters four are in the target (the Eruption's Plume, Sill, Causeway and Volley).
- ⚠ **The groups have to be ones a player can read, and a shape cut into bricks of its own colours is not** (the owner, 2026-12-01, #1278, having played Cat at 11, 26 and 42 groups): the count and the shots rose as the rule says, and what he saw was "only wholly random jumbles of balls"; at 42 groups "no fun at all, I just fired at random". So length is never a dial turned on a finished shape: each level is redrawn by hand, a group being a thing with a name (a lantern, a thread, a stripe of a curtain), and there is no deadline on it ("it may take a year"). How one is drawn: ["Length from groups a player can read"](../formats-and-tools/levelgen-design-lessons.md#length-from-groups-a-player-can-read-1278).
- **How the groups hang sets the slope**, so the count sets the scale and the probe confirms the level. Groups that fall as passengers of a few read under the line (Caldera 73 groups and 28 shots, Fume 41 and 21); groups that must be dug to read over it (Ship 22 and 30, Causeway 60 and 51). A shipped design can sit a third over its own brick line (Teapot: 17 groups and 18 shots as shipped, 18 groups and 12 shots in bricks).
- ⚠ **Blocks in all three directions do not multiply the groups with three or four colours**: a ball touches the level above across X and Z at once, so same-coloured blocks run together in staircases (Fish in 3-cell blocks of its three colours: 18 groups became 20). Bricks that run the shape's whole depth, slabs along one axis cut into bands of levels, need four colours for no two touching bricks to share one; blocks in three directions would need eight.
- The rules above still hold for every group: a one-colour anchor layer is one group however long the level, and a ball that stands alone is a group no single shot completes.

## A level's budget (#1279)

**A level's budget is the play probe's median and three shots, or the owner's own typical clear and six, whichever is more, and the glass steps five times over it** (`ceilingStep` the budget over five, rounded; a tall level keeps its own faster step, Column's 5 and Horn's 6, since there the descent is what feeds the reach, and a springy Desert level its slower one, Minaret's 8, since there the line is what loses it). The owner's ruling of 2026-12-06, having played every level drawn to its length: he had a great many balls left on all of them, "even when I did not aim much", and the game is to be somewhat stricter, so that the balls are worth sparing and the power-ups worth using. His verdict of 2026-12-07, having played them: far fewer balls are left, the top rating and the crystal cup are no longer a given, so he replays a level to clear it faster or better and minds whether he aims or hurries: "more tense and more challenging, that is what we want".

- **The probe is a greedy player that never looks for a way down**: the owner takes its shots where a level has none (Teapot, Rocket, Anchor) and a half to four fifths of them where a piece falls to one shot on its top (Umbrella, Bell, Coronet). The probe's median and three leaves a careful player a handful, and runs the probe out of balls in its dearest deals, at most three of sixteen.
- **The owner's own clears are the floor where there are any** (from the run's log): his typical clear and six keeps a level he takes more shots on than the probe from going tighter for him than for it (Teapot: 27 against 25).
- ⚠ **A budget set to the probe's dearest deal is generous for everyone**: that rule, tried first, left him twenty balls on Umbrella and Bell.
- ⚠ **Where the deals spread wide, the median and three runs the probe out of balls in more than three of sixteen**, and the budget is then the least that runs it out in at most three: Helix clears in 41 (38 to 48), and 45 ran six deals out where 48 runs three. Measure at the level's own entry, glass and all (`--play=`): a level file played on its own (`--playfile=`) plays without the glass moving, and there Helix took 50.
- **A smaller step is more pressure, so the sag probe is run at every new budget**: none of the levels below hung in five orders but the Tower's last two, Pylon once after 14 shots and Belfry once after 24; the closest the play probe's lowest ball came to the line was Fish's 0.9.

| Level | Budget, glass step | Before | Probe's clear (16 deals) | Probe out of balls | Owner's clears |
|---|---|---|---|---|---|
| 22 Minaret | 19, 8 | 44, 8 | 16 (12 to 19) | 0 | 6, 6, 6, 9, 9; lost once at the line |
| 23 Pendant | 22, 8 | 42, 8 | 19 (13 to 22) | 2 | 6, 10, 12, 14 |
| 24 Basket | 24, 7 | 48, 7 | 21 (18 to 24) | 1 | 17, 18; lost three at the line |
| 25 Pendulum | 24, 7 | 52, 7 | 19 (16 to 23) | 1 | 14, 17, 18, 19 |
| 26 Web | 25, 7 | 46, 7 | 19 (17 to 23) | 0 | 16, 18, 19, 21 |
| 27 Crane | 18, 7 | 46, 7 | 15 (12 to 18) | 3 | 9, 9, 12, 13, 16; lost once at the line |
| 28 Mobile | 19, 7 | 46, 7 | 16 (14 to 19) | 0 | 11, 12, 13, 14, 19 |
| 29 Bridge | 24, 7 | 48, 7 | 19 (13 to 22) | 0 | 17, 19 |
| 30 Knot | 25, 6 | 50, 6 | 19 (14 to 22) | 0 | 17, 21 |
| 31 Column | 33, 5 | 50, 5 | 29 (25 to 33) | 2 | 15, 20, 22, 40 |
| 32 Crown | 29, 6 | 44, 9 | 25 (24 to 28) | 0 | 16, 20, 23 |
| 33 Lean | 35, 6 | 78, 6 | 32 (26 to 35) | 3 | 17, 22, 23, 28 |
| 34 Pagoda | 33, 5 | 78, 5 | 28 (22 to 33) | 3 | 8, 13, 14, 16, 27 |
| 35 Horn | 44, 6 | 80, 6 | 41 (35 to 44) | 2 | 27, 31, 36, 37, 41 |
| 36 Helix | 48, 5 | 66, 5 | 41 (38 to 48) | 3 | 28, 28, 30, 30, 34 |
| 37 Spyglass | 35, 6 | 72, 6 | 31 (26 to 34) | 3 | 18, 20, 20, 21 |
| 38 Organ | 35, 5 | 86, 5 | 32 (23 to 33) | 0 | 22, 24, 26, 31 |
| 39 Pylon | 32, 9 | 74, 9 | 29 (26 to 31) | 3 | 16, 16, 24; lost at the line many times |
| 40 Belfry | 35, 5 | 84, 5 | 31 (28 to 35) | 2 | 20, 24; lost five at the line |
| 41 Fish | 34, 7 | 46, 9 | 29 (27 to 32) | 1 | |
| 42 Umbrella | 40, 8 | 54, 10 | 37 (33 to 39) | 0 | about 22 and 27 |
| 43 Bell | 43, 9 | 54, 10 | 37 (35 to 42) | 3 | about 25 |
| 44 Cat | 34, 7 | 44, 9 | 30 (25 to 34) | 0 | |
| 45 Teapot | 33, 7 | 40, 8 | 25 (21 to 32) | 0 | about 27 |
| 46 Key | 31, 6 | 40, 8 | 28 (24 to 31) | 0 | 24, 25 |
| 47 Rocket | 27, 5 | 40, 8 | 23 (15 to 27) | 0 | 20, 21, 24 |
| 48 Coronet | 26, 5 | 42, 8 | 21 (18 to 25) | 1 | 12, 18 |
| 49 Guitar | 28, 6 | 40, 8 | 24 (21 to 26) | 1 | 18, 21 |
| 50 Anchor | 33, 7 | 46, 9 | 29 (24 to 33) | 2 | 25 to 29 |
| 51 Lamp (Lantern's place) | 41, 8 | 58, 7 | 38 (33 to 41) | 0 | |
| 52 Brig (Ship's place) | 46, 10 | 54, 10 | 43 (40 to 46) | 2 | |
| 53 Casket (Chest's place) | 38, 12 | 56, 12 | 34 (30 to 38) | 2 | |
| 54 Druse (Grotto's place) | 31, 6 | 52, 10 | 28 (25 to 31) | 1 | 19, 21, 22 (at 41 and every 8) |
| 55 Brilliant (Spark's place) | 28, 6 | 42, 8 | 24 (19 to 28) | 0 | |
| 56 Plumb (Scales' place) | 26, 5 | 44, 8 | 23 (19 to 26) | 0 | |
| 57 Kernel (Mango's place) | 31, 6 | 36, 7 | 28 (24 to 30) | 1 | |
| 58 Cask (Spring's place) | 40, 8 | 48, 9 | 35 (28 to 38) | 0 | |
| 59 Frond (Fossil's place) | 39, 8 | 36, 9 | 34 (31 to 39) | 1 | 33 (at 40) |
| 60 Bulb (Onion's place) | 38, 8 | 48, 8 | 33 (28 to 35) | 4 | two clears in 65 shots |
| 121 Ziggurat (kept) | 32, 6 | 52, 7 | 28 (26 to 31) | 0 | two clears and a loss at the line in 71 shots |
| 122 Trophy (kept) | 28, 6 | 58, 8 | 24 (18 to 27) | 2 | two clears in 39 shots |
| 123 Reel (kept, green for silver) | 29, 6 | 60, 8 | 25 (20 to 29) | 3 | 16, 19 |
| 124 Spiral (Cube's place) | 37, 7 | 56, 16 | 34 (31 to 36) | 0 | 29; lost once at the line |
| 125 Tetra | 33, 10 | 58, 10 | 29 (25 to 33) | 2 | 22, 23 |
| 126 Donut (recoloured) | 36, 7 | 52, 10 | 32 (28 to 35) | 1 | 28, on the colouring it shipped with |
| 127 Twist (Cabinet's place) | 38, 16 | 60, 16 | 36 (32 to 38) | 0 | 32; lost once at the line |
| 128 Orb (Globe's place) | 35, 7 | 42, 14 | 30 (22 to 34) | 2 | 24, 29, 30; lost twice at the line, each after 7 shots |
| 129 Ghost | 41, 14 | 56, 14 | 34 (31 to 41) | 1 | 35; out of balls once at 38 |
| 130 Weave (Giza's place) | 43, 11 | 56, 8 | 39 (36 to 43) | 1 | 29, 34, 35, 36, 39; lost once at the line |

A level redrawn under #1278 takes its budget by this rule when it is promoted. The rest of the set keeps the budgets it was generated with (2.8 times the probe's shots in the median) until it is redrawn. Neon City's four kept levels (Ziggurat, Reel, Donut and Trophy, not redrawn) took the rule on 2026-12-14, the probe's half setting all four. Donut was recoloured the same day and re-priced off the probe.
