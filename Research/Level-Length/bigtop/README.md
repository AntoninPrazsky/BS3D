# Drawing the Big Top's levels (#1389)

The tools and briefs the chapter's redraws were made with, and three drawings for its harder half that were begun and are not levels yet. State of 2026-12-25.

| Place | Level | State |
|---|---|---|
| 51 | Twine | in the set |
| 52 | Drape | in the set |
| 53 | Juggler | to be redrawn |
| 54 | Whirligig | in the set |
| 55 | Maypole | in the set |
| 56 | Sandbags | to be redrawn: a little harder than Whirligig, and not strings and ribbons, since both its neighbours are |
| 57 | Harp | in the set |
| 58 | Bellows | in the set |
| 59 | SafetyNet | to be redrawn: the hardest before the boss |
| 60 | BigTop | the boss, to be redrawn last |

What the owner said of each level, what makes tension and the figures wanted for 56 and 59 are in [briefs.md](briefs.md); the last part, round 7, is the newest. **The owner has since changed one thing in them** (2026-12-25, having played Harp): the ending need not be tense, it only must not be drawn out. So "danger to the last third", "at most 4 quiet last shots" and "near moments in the last third" no longer hold; at most 5 shots on the last 15 % of the balls (the probes' `tail`) does.

## The three drawings begun

The model players' figures are over 96 deals nobody tuned on, at 30 shots and the glass every 5; the player is `--person`'s casual one, who aims by eye and saves what hangs at the line. The careless one, whose losses say how tense a level is, has played only the knot.

| Drawing | For | Lost of 96 | What is wrong | What is good |
|---|---|---|---|---|
| **Saddle** (`designs/saddle/e6.json`, [picture](designs/saddle/e6.jpg)) | 59 | 31 | Too hard: 12 at most was wanted. 30 groups (36 wanted). It sinks 2.3 as it opens (1.5 at most). The widest socket stands 0.069 of a ball open as drawn (0.05). | The best looking of the three: one calm curve from every stand, a gold rim that draws it, and danger to the end (the last near moment 4 shots before the clear). **Go on with this one.** |
| **Scroll** (`designs/scroll/L1.json`, [picture](designs/scroll/L1.jpg)) | 56 | 4 | Too calm: 1.2 close calls a deal, none in 54 of the 96, and 33 deals out of shots. Five shots take 67 %. | Fair: no single cut goes under the line and two pairs do. The first dress of it, `ScrollSix.json` ([picture](designs/scroll/ScrollSix.jpg)), is the finer picture, but its dangerous cut is hidden inside. |
| **Knot** (`designs/knot/h1.json`, [picture](designs/knot/h1.jpg)) | 59 | careless: 9 | Too calm (the careless player on deals 300 to 395; 32 to 48 wanted), and a tangle from two of the four stands. | One closed line. The least promising. |

**Why the saddle is too hard**: nothing warns. No single cut and none of the 435 pairs brings it under the line or within a ball of it (the worst 1.4 over), so for ten shots the sheet is a stiff plate; then a lobe is left on its last strip and goes down at once, by up to 11.5 under, more than a shot can answer. A trace of an earlier drawing of it (`d3`) reads 0.9 over, 2.1 under, 6.7 under on three shots running. So it wants the opposite of holding harder: the sheet parted by air into pieces no longer than 11 to 13 balls, each held at the glass at two or three places as Harp's lengths are, so that two cuts on one side swing a corner down to the line, early and by a little, and one more shot takes it off. That also makes more groups of the 30.

## The tools

They need Python 3 and nothing else; the measuring ones run LevelGen, so build it first (`dotnet build Tools\LevelGen -c Release`).

- `model.py`: the lattice, and `write()` for a level file. A drawing imports it and fills cells: `designs/saddle/e2.py`, `designs/scroll/k3.py L1` and `designs/knot/h.py h1` write the three files above again, cell for cell.
- `sketch.py <level.json>`: eight bearings in two seconds, without the game. `look.ps1 -Level <level.json> -Out <name>`: four stands in the real game (its Release build), into `caps/`.
- `measure.py <level.json> --shots=30 --step=5`: groups, the best five shots, the play probe and the gates. `--rest=` adds how far the sockets stand open (build the tests in Release first).
- `designs/cuts6.py <level.json> one|two|three|save`: every cut, pair and third cut by how low it lets the level swing, and what then saves it, by steps of the glass. Up to nine minutes a run; run it again and it goes on.
- `designs/settle.py <level.json>...`: how far the lowest ball sinks by itself as the level opens.
- How it plays for somebody who aims by eye: `LevelGen --personfile=<file> --pressure=30,5 --deals=96 --from=1000`. Pick on 16 or 32 deals, decide on 96 others.
