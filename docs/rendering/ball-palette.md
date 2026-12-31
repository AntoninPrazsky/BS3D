# The palette: thirteen colours that must stay apart

Part of [Rendering](../rendering.md).

There are thirteen `BallType`s (`Type1..Type13`; tints and ambient in `BasicEffectParamsProvider`): red/green/blue/white, cyan/magenta/yellow/black, orange/brown/silver/navy/olive. **The constraint the game cannot trade away is thirteen types apart at a glance under every dome.** Deliberate quirks: white is drawn beige, yellow gold and silver slate (so the pattern reads against the white gores); black is near-black with near-zero ambient and radiates nothing.

## Measuring

- **Use CIEDE2000, not dE76** (it scored a pure lightness gap like a hue gap and ranked black/navy ninth). **The heartbeat is a lub-dub, two narrow peaks and a long rest, and a shot can land on a peak**: shots at rest agree to about 0.4 dE, but one on the beat reads every ball far brighter and moves a pair by up to 10 dE (#940: the wool's black/brown on the savanna's dome 14 read 9.6 at rest and 17.3 on the beat; one shot in six, 0.5 s apart, landed there, in the savanna and in cloudless space alike). Take several shots, drop the bright one, and compare like with like. **Measure under a bright dome and a dark one** (olive rides the dome's light harder than its neighbours). Tool: `.claude/skills/screenshot/palette.ps1` on a `Thirteen_Colors` capture (`-Whole` disc average; `-Cores` the brightest quarter/half, right for emissive styles).
- **No style may hold two of the thirteen closer than the vinyl does** (#315): its tightest pair is **7.9 (black/brown)**. Fixes live in `InstancedModel.fx` beside the styles: `TintEmission` scales an emissive style's brightness by the tint's own luminance (square-root compressed, floored at `TintEmissionFloor`), because normalising the tint to its peak (plasma, lava) discards value and black and silver arrive at one near-white; the gem's `SaturateTint` lifts chroma at constant luminance (identity on neutrals).

## Decisions already measured

- **Navy (#246)** differed from black only in blue (0.072 of luminance). ⚠ **Lifting navy alone fails**: it walks into Type3 (black/navy 25.3 to 30.8 but navy/blue 24.4 down to 16.7). Type3 was lifted with it ((0.35,0.45,1.0) to (0.45,0.60,1.0)) and the blue family re-spaced black, navy, blue (30.8 and 33.4). Navy stays blue (Globe's ocean uses it).
- **Olive (#294)** sat on black/brown/silver (24.8-26.0). Fix: lift plus **chroma recovery**, (0.42, 0.52, 0.02) (0.08 of blue was desaturating a colour whose identity is having none): 29.6 / 32.6 / 27.6 under dome 1. ⚠ (0.44, 0.56, 0.025) drops green/olive to 22.5: the stopping point was measured.
- **Lava is inked by hue family, not tint** (#395): [Ball shading styles](ball-styles.md).
- **The bubble drew brown as black with orange dots (#1194)**, and no bubble level hangs brown beside black or orange (`BubblePaletteTests`). Until #1247 its spots set gave brown twelve dots in a paler ink, brown × 2.4, an orange-brown, on a ground darkened to `GROUND_MIN` to pay for them, which is nearly black; the orange's four spots are the orange darkened, a brown. Brown takes the darker ink since #1247 (below), which takes away both causes; the rule stays until a bubble level hanging those pairs is measured again. Measured in a cluster (Amphora in the Game, a close-up of the foot and the belly at 1920x1080, High, the median pixel of each ball as its ground): brown's ground 16.2 from black's with the figure and 31.6 without it, brown's dots 15.8 from the orange's ground. ⚠ **The rig does not see it**: a film shows what is behind it, and `Thirteen_Colors` hangs one row against the sky, so it reads black/brown 28.1, orange/brown 35.7 and black/orange 43.2 (meadow, dome 1, whole disc, the cue on). Amphora's foot and neck are blue and red: of the eight colours the vase did not hang, blue stands furthest on the rig from all four it hangs beside (the white, nearest, 30.5). The rig's tightest bubble pairs under dome 1 are magenta/silver 15.2, blue/silver 16.0 and white/yellow 18.5 (Zigzag and Shuttle hang the last).
- The palette's genuinely tightest pair: red/orange at 4.0 dE on the gem under dome 13. The cavern's levels may not hang it (#1349, below).

## The seven chapters

**A level may not hang a pair its chapter's scene and style merge** (#1349, `ChapterPaletteTests`; the bubble's own pairs, merged in every scene, are `BubblePaletteTests`). Each v1.0 chapter's thirteen colours were measured on the rig under the chapter's own scene, dome and style. Each figure is CIEDE2000 with lightness at half weight (`-Whole -LightnessWeight 2`, #395), because in play a cluster's shading and distance compress lightness while hue survives: black and silver differ by a lightness step on a lit row and by nothing in a shaded pile.

How the figures were taken: `Thirteen_Colors.json scene=<s> sky=<n> balls=<style> nopost nooverc ssaa=2 fpscap=75 width=1600 height=900`, with the camera line above and `shot=6,6.4,6.9,7.3,7.8,8.2`, sampled at `-RowY 416 -Radius 16` with the Xs above. The brightest frame is dropped and the figure is the median of the other five.

**The scale is calibrated on play, at three points:**
- **Merged:** the owner could not tell Reel's black and silver apart on the metal in the neon city (2026-12-14: "too alike, they can be mistaken"). They measure **6.9**, the tightest of the 78 pairs there.
- **Read apart:** he tells the aurora's black from its brown and from its silver on the marble, the silver "markedly lighter" (2026-12-17, asked of Anchor, Guitar, Teapot and Key). Both measure **7.4**.
- **Read apart:** he played eight Desert levels hanging white and yellow on the beach ball, at **11.6**, without a word about them.

**The line lies between 6.9 and 7.4.** A pair at 6.9 or under is merged, and the test refuses it; a pair at 7.4 or over reads apart; one between the two is a question for the owner. The gem's red/orange stands between the lines (below) and stays refused: no level hangs it since Kernel took Mango's place (#1278), and the test still refuses one that would. Its black/brown is between the lines too, and Frond hangs it (a black core in a stone a quarter brown): the owner played three rounds of it and read the two apart, calling a black loaded at the start one with nowhere to go while brown patches stood in sight (2026-12-19).

| Chapter | Scene, dome, style | Tightest three | Levels hanging a merged pair |
|---|---|---|---|
| Meadow | meadow, 1, bubble | black/silver 10.1, magenta/silver 14.0, yellow/olive 14.4 | none (the rig cannot see the bubble's merges, above) |
| Desert | desert, 6, beach | black/silver 7.6, white/yellow 11.6, red/orange 12.6 | none |
| Mountains | mountain, 8, ice | white/silver 12.8, yellow/olive 13.0, red/brown 13.9 | none |
| Aurora | aurora, 13, marble | black/brown 7.4, black/silver 7.4, blue/navy 8.2 | none |
| Cavern | cavern, 13, gem | **black/silver 6.0**, red/orange 7.0, black/brown 7.0 (both rows, below) | none (Mango, which hung red/orange, is Kernel's place since #1278) |
| Neon City | neon, 16, metal | **black/silver 6.9**, blue/silver 12.4, yellow/olive 15.5 | none |
| Big Top | circus, 13, wool | black/silver 8.1, red/orange 8.2, white/yellow 10.7 | none |

- ⚠ **The line is half a unit wide, inside the heartbeat's noise**: under dome 13 one frame in two reads brighter, so the aurora's black/silver spans 7.1 to 9.0 over the five frames kept and its black/brown 7.4 to 12.9, where the neon's black/silver spans 6.7 to 7.6. A recolour that lands a pair near 7 is measured again with more frames before it is called either way.
- ⚠ **A gem reads its own facets, not its colour's** (#1382): which facets a gem lights is rolled per ball, so one ball a colour reads that ball's roll. The cavern's row is every pairing of each colour's two balls over both rows of the rig (top row at `-RowY 368`, each ball half way between two of the bottom row's), twenty frames. The bottom row alone reads black/brown 5.4. The facets' worms are points since #1384, and a point moves a stone's colour less than the whole lit facet did: the same rig read black/brown 9.3, red/orange 7.5 and black/silver 6.5 with the whole facets. The cavern's own rig reads red/orange 6.7 ("The colours the chapter hangs" in [The cavern](../scenes/cavern.md)). Sample both rows before calling a gem pair either way.
- **Full lightness weight cannot order the three points**: it reads the neon's merged black/silver 11.9, the aurora's black/brown, read apart, 7.5, and the Desert's white/yellow 11.6. Half weight puts the merged pair below both pairs read apart.

## Judging colour through the Testbed carries weather the Game never has

The Testbed steps `SkyLightRig.StepOvercast` each frame; the **Game never does** (the palette is authored for daylight and would lighten a dusk city), and neither does the map editor. **`nooverc` pins it** (#334): the ambient is the dome's own, bit-exactly what the Game draws, and the deck still drifts and dims the sun; every run prints one `[overcast]` line saying which regime. **Pass `nooverc` for any colour A/B the way `nopost` is passed for a shader A/B.** The Testbed steps it by default (decided 2026-09-04).

- **Worth** (`Thirteen_Colors`, meadow, dome 1, `weather=overcast`, stepped vs pinned): black/silver 22.8 vs 29.1, red/orange 13.9 vs 17.6, white/yellow 15.0 vs 15.9. **It changes which pair is tightest** (stepped red/orange 13.9; pinned white/yellow 15.9). Under the default scattered sky two runs agree within 1/255.
- Open (#367): a green ball reads 63/113/44 in the Testbed against 31/190/26 in the editor through "comparable" framing; the overcast term does not explain it.
