# The planting's programs

Part of [Rendering](../rendering.md).

Everything planted but the forest's and the aurora's spruces goes through one effect, `Acacia.fx`: trees, shrubs, ferns, stones, bales, the scenery's small buildings. `PlantPass` draws it for nine scenes and `SavannaBackdrop` draws its own; `PlantPrograms` says which of its programs a `ScatterBucket` takes, in one copy for both.

- **A bucket runs only the blocks it carries.** `AcaciaShade` is one body under literal flags, compiled into a program a block: the stone (#777), the bark's relief (#980), the straw (#971) and the leaf cards (#1299), the plain program with none of them, and `AcaciaFull` for a bucket with more than one of the first three. A block behind a uniform branch costs its registers even where it is not taken (`BestPractices.md` §7).
- **What a bucket says of its own bark and foot** (`ScatterBucket`, set per bucket by `PlantPass` and put back to zero after it, so a scene that says nothing is drawn as it was): `BarkRelief` (#980) and how much of its pale lichen a dark bark keeps off (`LichenLess`), how a stem darkens up into its crown (`CrownShade`), and whether what stains the foot is an even splash of earth or patches of moss (`FootDust`, `Mossy`), which on a rock also makes the stone granite, rough all over, where it is otherwise smooth between its pits (#1224, [how a foot stands](../scenes/forest.md#how-a-foot-stands-in-the-floor-1224)). ⚠ **A mesh with a bark relief keeps its u at 1 or under**: past 1 it says the surface is a root, and its furrows are laid along its v.
- **A normal goes through the matrix's cofactor** (`CofactorNormal.fxh`, the instanced effect's own rule), not through the matrix: a seated stone is grown taller alone (#1454, up to 1.8), the volcano's spatter cones and the polar camp's drifts are scaled per axis and the forest's roots are sheared along the floor (`RootFoot.Stand`). Through the matrix itself a cone's flank is lit up to 22 degrees off the way it faces and a drift's up to 16.
- ⚠ **Only the leaf cards' program may cut a pixel.** A program that can `clip()` writes its depth only after it has run, so nothing it draws is turned away by what its own draw has already put in front of it. The cards' cut used to sit behind a uniform branch in the one program, and every trunk, bush and boulder was shaded in full under whatever hid it. The sun's map has two casters for the same reason (`ShadowCaster`, `ShadowCasterLeaves`).
- **The leaf cards' depth goes first on High and Ultra** (`BackdropServices.LaysLeafDepth`: where the frame supersamples). A crown is card over card, and every card behind the nearest one was lit in full and painted over. `AcaciaLeafDepth` cuts the cards and writes their depth with no colour, then the buckets are drawn in the order they always had, the cards under an **equal** depth test that writes nothing (`PlantPrograms.ON_LEAF_DEPTH`): each visible pixel is shaded once, and the wood behind a crown is turned away too.
  - ⚠ **The test is equal, not less-or-equal.** A card has no depth where it was cut, so less-or-equal fills its holes back in.
  - ⚠ **`AcaciaLeaves` makes the cut a second time, and it has to.** Without it a card is also shaded where it was cut, and where that part crosses another card at the very depth laid there it wins the pixel: 0.3 % of the forest's pixels changed, by up to 43 of 255. The second cut costs nothing that could be measured.
  - ⚠ **Both programs run `AcaciaVS`**, as a terrain and its depth twin run one vertex program ([the terrain grids](../scenes/terrain-grids-and-mirrors.md)). DirectX only, for the reason the twins are ([the shared effects on OpenGL ES](opengl-es.md)). `TerrainDepthTwinSourceTests` reads the source and holds the vertex program, the one cut and that nothing else cuts.
  - **The picture does not change.** Frames of the build before and after are identical to the pixel at `ssaa=2` in nine scenes (forest, meadow, savanna, outback, tropical beach, volcano, Moon, mountains, icesheet) and differ by one step of 255 in Mars; at `ssaa=1` they differ as two runs of one build do.
- **The Testbed's `leafdepth=0`** shades the cards where they lie, as an argument and as an `alt=` dial ("The dials" in [Capturing and measuring](../testbed/capture-and-measurement.md)). It prices the depth pass alone: what the programs' split saves is there on both sides of it, and on every tier.

## What it saves

The build before and after, alternated twice (each pair of runs agreed within 0.02 ms): desktop (RX 6900 XT), Testbed Release, `Maps/Full.json`, the game-mode camera, 3840x1500, `fpscap=1000`, `sceneseed=1` and `4`. Where single trees stand moves a frame by about half a millisecond, so one planting is no measure.

| ms | `ssaa=2`, planting 1 | `ssaa=2`, planting 4 | `ssaa=1`, 1 | `ssaa=1`, 4 |
|---|---|---|---|---|
| forest | 10.44 → 8.88 | 9.60 → 8.92 | 8.48 → 8.23 | 8.05 → 7.96 |
| savanna | 7.32 → 6.66 | 7.47 → 6.75 | 6.01 → 5.84 | 6.22 → 6.04 |
| meadow | 6.55 → 6.13 | 6.40 → 6.08 | 5.24 → 5.10 | 5.11 → 5.00 |
| volcano | 7.46 → 7.37 | 7.57 → 7.47 | 5.66 → 5.52 | 5.74 → 5.55 |
| outback | 6.53 → 6.50 | 6.53 → 6.50 | 6.48 → 6.34 | 6.44 → 6.30 |
| tropical beach | 6.30 → 6.33 | 6.04 → 6.06 | 6.06 → 6.00 | 5.80 → 5.75 |

The programs' split alone is 0.35 ms of the forest's 1.56 at planting 1, 0.37 of the savanna's 0.66 and 0.17 of the meadow's 0.42; the rest is the depth laid first. The beach is the one scene that gains nothing at `ssaa=2` (its cards lie few deep, and the second pass costs 0.03 ms): it lays the depth like the others, because a switch for 0.03 ms is not worth having. `ssaa=1` here keeps High's meshes, so it is not `Medium`'s or `Low`'s frame.

**On the reference APU**, where `Medium` and `Low` lay no depth first and only the programs' split applies (the Game, Release, 1600x900, `history-sweep.ps1 -ByLevel`, the build before and after, the minimum of two runs each): the meadow's `Medium` Amphora 28.22 → 27.93 ms and Pennant 22.61 → 22.41, its `Low` Pennant 12.80 → 12.50. Amphora's `Low` decides nothing: its two runs of the build before disagree by 0.40 ms.
