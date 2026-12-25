> **The briefs the Big Top's redraws were drawn to (#1389), first to last; where they differ the later one wins.** Written for a scratch folder on another computer, so some paths in them lead nowhere: `person.py` and `fresh.py` are now `LevelGen --personfile=<file> --pressure=<shots>,<step> --deals=96 --from=<n>`, `cuts6.py` and `settle.py` are in `designs/`, and the pictures under `caps/` and the other rounds' folders were not kept (what they taught is in `docs/formats-and-tools/levelgen-design-lessons.md`). Rounds 4 and 5 were about Twine alone, which is in the set. **Newer than all of them**: the owner's rule of 2026-12-25, that the ending need not be tense and only must not be drawn out; what they ask of the last third and of quiet last shots no longer holds.

# Brief: a new hanging level for the Big Top (BS3D, issue #1389)

BS3D is a 3D puzzle-bobble game. A cluster of balls hangs from a glass ceiling; every pair of touching balls is joined by a soft
physical joint, so the cluster swings and sags. The player stands 17.5 out from the axis with a gun, walks all the way round,
and shoots coloured balls UP into it. A ball that joins a same-colour group so that three or more touch releases the whole
group, and everything no longer joined to the glass falls (falling is good and scores). Every few shots the glass steps down.
**The level is lost when a hanging ball stays under the line above the safety net.** The chapter is a circus tent, balls are wool.

You draw ONE level and prove it with measurements and pictures. You write only inside your own folder of the kit.
Never touch C:\Projects (reading is fine), never run git, never build.

## What the owner said (these decide everything)
- Promoted, loved: Maypole ("spatially interesting, not drawn out, the player has to think now and then where to shoot, a swing under
  the net can be saved"), Drape (a cloth that folds down as the drum over it is shot away), Bellows (keeps swinging, bigger parts break off,
  "a swing under the net threatens"). Bulb: small balls hanging close over the net.
- Rejected yesterday, Cymbals (five discs on threads): "I felt NO TENSION. The only challenge is hitting the magenta balls in the middle,
  which are hard to aim at, and I mostly lost my streak because I missed. The end of the level was always only cleaning up the leftover
  white bits on the ceiling. The level did not entertain me much."
- Rejected earlier: shapes cut into random bricks of colour ("only wholly random jumbles of balls ... I just fired at random"); a level where
  a few shots aimed high bring most of it down; a rigid block that is only ground away; links seen hanging open.
- A level is a FORM, NOT A LIKENESS: as abstract, artful and pleasing as the balls allow, something not seen before,
  and good from EVERY side, because the player walks round it. Clear big shapes and AIR between them. One kind of thing, one look.

## What makes tension here
Something must be able to come DOWN towards the net and be saved. What reads in the measurements is a part that loses a support and hinges
or swings down: length stored sideways or folded that hangs lower once an end is cut; a weight that leans away from the cord just cut; small
balls on strings close over the net (course 12-13 of 14). The line stands about 17 courses under the glass before the glass steps, so a piece
18 to 20 balls long hung by one end is deadly, 14 to 16 is a threat. The player must be able to SEE which cut is the dangerous one, and have
a way of saving it (a shot that drops the hanging part), so losses at the line stay at or under 6 of 16 deals.

## Numbers a design must meet (measure.py checks them all)
- 36 to 55 same-colour groups a player can name (a cord, a band, a small ball), none under 3 balls, ideally 5 to 25 balls each; 350 to 600 balls.
- 4 to 6 colours (more colours: harder). No colour only in a narrow or hidden place: each colour is a good target from every stand.
- The best single shot takes at most 15 % of the balls, the best five at most 50 %.
- line: -1 to -5 (UNDER the line); close calls 1 or more a deal; at most 6 of 16 deals lost at the line, at most 3 out of shots.
- tail (shots spent on the last 15 % of the balls): 5 or less. No thread outlives its load on the glass; anchors on the glass are few,
  shared, or of the colour of what they hold, so one shot takes both.
- The budget (--shots) is the probe's median clear + 3, between 28 and 45; the glass steps every fifth of it (--step).
- Joints: at rest no socket over 0.05 of a ball open as drawn, and none over about 0.16 with parts shot away. Hz 14 to 20 is usual;
  higher holds the joints shut, and a limb that swings by its length loses nothing by it.

## Lattice facts
- Coordinates and helpers are in model.py, read it first. Course k is counted down from the glass; courses are 0.707 apart; even k whole x,z, odd k half.
- Balls on ONE course touch only along x and z (no diagonals), so a one-ball diagonal line on a course is not joined; across courses it is.
- A string one ball thick straight down zigzags between (0,0) and (.5,.5): use cell(at, k). A slanted cord needs a half-thickness of about .75 to .85.
- A sheet on ONE course shears and folds like cloth; a sheet that crosses courses is a stiff plate.
- Stay within |x|,|z| <= 7.5. Symmetry: a 90 degree turn (x,z)->(-z,x) maps the lattice onto itself; 45 degrees does not.
- Where two same-colour parts meet they are one group: count groups after every change. Two hung pieces that should swing apart need a free cell between them.
- The gun is below and outside: what hangs outside hides what is inside; the underside is seen well, the top hardly.

## Forms the campaign already has (do not repeat): picture caps/set.png, one row of eight each
Drape, Maypole, Bellows, Tightrope, Juggler, Trapeze, Sandbags, Footbridge / SafetyNet, BigTop, Pendant, Pendulum, Web, Mobile, Bridge, Basket /
Lamp, Casket, Druse, Plumb, Bulb, Frond, Twist, Orb. Real-game references: caps/ref-maypole.png, caps/ref-bellows.png.

## The tools (run from the kit folder; quote paths; Python has no numpy or PIL)
- `python -B sketch.py <level.json>`: eight bearings in 2 s, beside the file as .sketch.png. LOOK AT IT (Read) before measuring anything.
- `python -B measure.py <level.json> --shots=36 --step=7`: shape, best shots, play probe, GATES. About a minute; use --deals=6 for a first look
  and 16 for a figure you report. Add `--rest=` for the joints of the level as drawn, `--rest=a.json,b.json` with states (parts removed) too.
  Give Bash a timeout of 600000: agents share six measuring places and may queue. Never run more than two measurements at once yourself.
- In the PowerShell tool (not Bash): `& '<kit>/look.ps1' -Level '<level.json>' -Out <yourname-something>`: the real game from four bearings into caps/<out>.png, 35 s and a queue; for the best two or three only.
- Lessons with their reasons: C:\Projects\docs\formats-and-tools\levelgen-design-lessons.md, sections "A cloth that folds down", "A weight on many
  cords", "A ball cut into hung plates", "Length from groups a player can read". The three promoted levels' code and what was tried first: C:\Projects\Tools\LevelGen\Designs\Block14_BigTop.cs.

## How to work
Draw, look, throw away, draw again: five to ten drafts by sketch, before measuring two or three. Fix the form first (is it something to walk round and wonder at?),
then the physics, then the colours. When a gate fails, understand why before turning a dial. Stop when all gates pass and you like the picture,
or after about twelve measured variants; report honestly what fails. A form that is dull but passes is worth less than a fine one that fails one gate narrowly.

# Round 2 (read BRIEF.md first; this file wins where they differ)

Round 1 made five designs; three judges measured them. What was learnt:
- **The kit's play probe flatters a level**: its player aims only at the lowest five courses and never misses. `person.py` (new) plays like a person:
  from 16 stands, at any height, with aim error, one player taking any cut and saving what hangs low, one always taking the largest cut. It
  reproduces the owner's complaint about the rejected Cymbals (magenta missed 21 times in 100, no close call) and passes Maypole, Bellows and Drape.
  `python -B person.py <level.json> --shots=33 --step=7` (32 deals, a minute alone, longer when shared; --deals=16 first). **It is the judge now**;
  measure.py is still needed for joints (`--rest=`), groups and the budget.
- **Whirligig** (designs/sail/whirligig.py, picture caps/sail-whirligig.png): the best looking of all, above Maypole: four large thin striped blades with a gold hem swirling
  round an empty middle. It LOSES: 16 of 32 for the casual player, 23 of 32 for the high aimer. A blade whose corner on the glass is gone hangs by its low toe from
  its neighbour, 10 to 14 under the line, and in only 37 % of those rounds can the loaded ball save it. Also: the string of one blade ends on the next one's stripes, so
  a toe shot leaves half a blade hanging. Yellow hem beside the khaki white is the weakest border (magenta hem reads better: caps/judgelook-sail-magentahem.png).
- **Hoopla** (designs/hoops/hoopla.py, light version designs/hoops/light/, pictures caps/hoops-hoopla.png, caps/judgelook-HooplaLight.png): three hoops in one another, another figure from
  every stand. Quiet (2 close calls, none in half the high aimer's deals), five shots take 58 %, five short white cords clutter it and make the ending a clean-up; 7 to 11 shots go on the last 30 %.
- **Cradle** (designs/cradle/cradle.py, caps/cradle-heavy.png): plays best of all (6 to 7 close calls, saved in 58 to 69 %, 5 of 64 lost, tail 3): crescents hung by two threads each, one thread cut and
  the crescent swings down and hangs on end. But it LOOKS like a table on legs: four kinds of thing, the middle crowded, the sheet a patchwork.
- Festoon and Flourish are dropped: a jumble seen from the player's stand; sudden death at the start, then calm.

## The law of depth (use it on paper before drawing)
The line is about 13.2 units under the top course (as the level is loaded) at the start and a ball is one unit. A part of length L held at depth d hangs down to d + L. A part held at the GLASS by both
ends, L of 11 to 13, hangs right at the line when one end is cut: a threat that a shot can end. A part held at a depth of 5 or more by its last support is
death if L is over 9, and so is a chain of parts hanging from each other. So: put the supports high, keep the last support of anything long at the glass, let low
supports carry short things (L 4 to 7).

## Gates of round 2
person.py all passed; measure.py: joints, groups, five-shot and out-of-shots gates passed (its line, calls and 'lost' gates count less than person.py's);
the real game photographed. And the form: worth walking round, big clear shapes, air, one idea.
About ten measured variants at most, and about an hour; report the best honestly if a gate still fails.

# Round 6: the second half of the Big Top (read BRIEF.md, ROUND2.md, then this; this file wins where they differ)

Two more levels are promoted. What the owner said of them (2026-12-24, translated word for word) is the best brief there is:

**Twine** (designs/twine5b/Twine5b.json, picture caps/twine5b-Twine5b.png or draw it): "The level looks very beautiful and original. The tension is rather
lower and after a swing through the net the rescue is fairly easy. Whether the last hanging ropes are a threat depends on how long they are. Every colour is easy to
aim at. I had no feeling of 'cleaning up'. The level is an easier one and I would put it near the START of the chapter." (He cleared it 4 of 4: 16, 18, 20, 18 shots of 31.)

**Whirligig** (designs/lead6/ref/Whirligig.json): "The shape is very sophisticated! ... The tension is higher than in the previous level, saving a piece that hangs through the
net is a little harder, but not impossible (if it happens). No feeling of cleaning up. Aiming is harder than in the previous level, but not impossible. I would put it at the END OF
THE FIRST HALF." (4 of 4: 25, 22, 16, 28 shots of 33.)

So the chapter stands: 51 Twine, 52 Drape, 53 -, 54 Whirligig, 55 Maypole, 56 -, 57 -, 58 Bellows, 59 -, 60 the boss. **What is missing is the harder half: 56, 57 and 59.**

## What a level for the second half must be
1. **As beautiful and as sophisticated as those two, and a new form.** Not a weave of hoops, not swirling sails, not a ball on cords, not a stack of plates, not a cloth
   under a drum, none of the forms in caps/set.png. Something one stops at, from every stand.
2. **More tension than Whirligig, and a rescue one has to think about.** In Twine a hanging swag was saved by both of its hoop's two colours, half of all the balls the gun
   deals, and that was too easy. In Whirligig any stripe of the sail or its rope. Here the shot that saves should ask for the right place, not only the right colour; but there must
   always BE one, in at least two colours the gun deals, and the player must be able to see it.
3. **The player is asked to think before the shot**: which cut first, which side, what will lean. The owner's praise of Maypole was "the player has to think now and then where to shoot".
4. **Danger to the last third, no cleaning up**: what is left at the end hangs low.
5. Aiming may be demanding and not unfair: no colour missed more than 10 times in 100 rounds.

## Figures (the model players on 96 fresh deals, designs/lead6/fresh.py --from=<seed> <file:shots:step>)
| Level (budget/glass) | lost of 96: casual, high aimer, careless | close calls a deal | rounds under the line the loaded colour can save | owner |
|---|---|---|---|---|
| Twine 31/5 | 1, 2, 6 | 5.6, 3.9, 6.4 | 44-64 % | 4 of 4, "tension rather lower, rescue fairly easy" |
| Drape 29/6 | 4, 1, 19 | 2.8, 1.0, 3.3 | 58-66 % | 3 of 3, near the start |
| Bellows 37/7 | 9, 8, 15 | 2.6, 2.4, 2.9 | 44-59 % | 4 of 5, second half: longer |
| Whirligig 33/5 | 5, 4, 20 | 5.7, 3.9, - | about 55 % | 4 of 4, "tension higher, rescue a little harder" |
| Maypole 36/7 | 7, 1, 46 | 3.5, 1.5, 4.1 | 64-70 % | 2 of 4 lost at the line at first, then cleared; "very good, one has to think" |

**The careless player (who never looks at the line) is the thermometer of the tension the owner describes**: 6 is "rather lower", 20 "higher", 46 cost him two games of four and he
called it very good. The close calls and the saving share do not separate the levels, so do not tune on them alone.
Aim for the second half: careless **25 to 45** lost of 96, while the casual player and the high aimer lose at most 10 each: care must pay. Close calls 3 or more a deal for the casual player and
2 or more for the high aimer; quiet last shots (tail4.py in designs/judge5, median) 4 or fewer; under the line the loaded colour can save in 40 % or more;
measure.py's joints and groups (36 to 55); five shots 52 % or less; 340 to 620 balls.
Budget = the kit's probe median + 3, the glass a fifth of it. No single cut and no pair lost at once with the glass as loaded; third cuts from the ten worst pairs: none lost at once
(designs/judge5/cuts6.py; copy it to your folder).

## Traps already paid for
- A part held low falls by its whole length from there and does not swing back. Hold anything long at the glass by both ends.
- Parts that touch are one body: a chain. Keep a free cell between what should swing apart.
- What lies along the glass is what the player is left with: every group touching the glass should be long, and hang.
- A part whose weight hangs beside its anchors settles by itself as the level opens and sways: hang it about under its anchors, or accept 1.5 units of it at most.
- Colours: a shared lining blurs two bodies; white and yellow beside each other are weak; red and orange, blue and cyan read as one body in two inks.
- 32 deals lie. Judge on 96 fresh ones, and the glass's step on two sets.

The machine is shared with its owner and with another agent's work: never raise the slots in measure.py and person.py, one game window at a time and only through look.ps1.
Screen with --deals=16, spend 96 only on a finalist. About ten measured variants.

# Round 7: what is still missing in the Big Top (read BRIEF.md, ROUND2.md, ROUND6.md, then this; this file wins where they differ)

The chapter now: 51 Twine, 52 Drape, 53 -, 54 Whirligig, 55 Maypole, 56 -, 57 Harp (a prototype, goes to the owner now), 58 Bellows, 59 -, 60 the boss.
Wanted: **56** (a little over Whirligig, and not strings and ribbons: its neighbours Maypole and Harp are both yellow and red strings before a blue and cyan body)
and **59** (the hardest before the boss). The owner's words in ROUND6.md are still the best brief.

## What round 6 taught (all measured on 96 deals)
- **Harp** (designs/r6-harp2/Harp.json, pictures caps/r6-harp2-final.png, r6-harp2-third.png): careless lost 29, 30 and 25 of 96 at 32 shots and the glass every 4 (at every 5: 25, 17, 21), casual
  7 at most, high aimer 1. Why it works: every length hangs on three strings; one gone it only sags, two gone on one side it swings down on end; the middle string is the safe one. One cause a
  person can SEE and learn; no single cut is dangerous; a random pick of a shot saves in 55 %, a careful one in 92 %.
- **Scroll** (designs/r6-scroll/): beautiful, and no more demanding than Whirligig (careless 17 to 18). What was wrong: (1) the most dangerous cut was hidden behind other leaves: nobody can think about
  what he cannot see, so **the dangerous cuts belong on the outside**; (2) half of the colours never saved anything: **every colour the gun deals must have something to save**; (3) its many close calls were only the level
  standing low the whole time: **danger comes from a cut, not from standing near the line** (the untouched level 3 units over it or more when it has settled, and not on the line before the fifth glass step).
  (4) A repair that made one early shot the danger moved all losses to shots 5 to 11: sudden, a trap. **Danger is built by two or three choices one can take back.**
- One warm line over a cool body (or one cool over a warm) reads at once; three inks changing along one line read as bits. Two bodies in the same inks standing one behind the other read as a carpet.
- Loose ends: single balls hanging by one or two neighbours under an edge look ragged AND are what sinks as the level opens. Take them off, repeatedly.
- **The first stand counts most**: turn the finished level by quarter turns until it opens on its clearest side.
- A level whose weight hangs beside its anchors sways as it opens; the owner noticed it on Whirligig and disliked it. It may move at most 1.5 units by itself.
- 32 deals said careless 2 where 96 said 18. Screen on 32, decide on 96.

## Figures wanted
| Place | careless lost of 96 | casual, high aimer | shots of a typical clear |
|---|---|---|---|
| 56 | 20 to 32 | 8 at most each | 18 to 28 |
| 59 | 32 to 48 | 12 at most each | 20 to 32 |

Everything else as in ROUND6.md (36 to 55 groups, 340 to 620 balls, five shots 52 % or less, no single and no pair lost at once, no colour missed more than 10 in 100). After three glass steps the worst twenty pairs must still have a saving shot in at least two colours.
Near moments in the last third of the shots: in 60 % of the cleared deals or more; at most 4 quiet last shots.

Tools: fresh.py with --only=<player> is in designs/r6-harp/fresh.py (copy it); cutsave (what saves after each glass step) in designs/r6-check/; danger over time and spells in designs/r6-judge-play/ and designs/r6-harp2/; settle.py (how far it moves by itself) in designs/r6-harp/.
**At most ten played variants and about an hour and a half.** A calmer beautiful level handed back in time is worth more than a perfect one after three hours: say what it lacks.
The machine is shared: at most two measurements at once each, never raise the slots, one game window at a time and only through look.ps1.

