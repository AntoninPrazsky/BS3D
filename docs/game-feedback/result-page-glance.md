# The result page's camera: one look at the celebration, then a wandering lens

Part of [The game: feedback](../game-feedback.md).

While the picture is sharp the page's camera turns on the front end's wide orbit and looks up once at the celebration (`Game/Screens/OpeningLook.cs`): at the fireworks, in the big top [over the stage](#over-the-stage-1401) and up, or in the cavern [over the lake](#over-the-lake-1402) and up. `CelebrationChoice.Look` says which scene is looked at how. As [the frame goes out of focus](level-end-defocus.md) it begins to wander, after a win and after a loss. How it is let go of the gun first: [the result page](../game-shell/level-picker-and-result.md#the-result-page).

## The glance

`Fireworks` bursts its shells 44 to 122 units over the island, a height tuned against the play camera, which looks up at the cluster (anything lower falls behind it). But the shells are launched on the clear while that camera is still up, and then the result page hands the camera to the menu orbit, which looks level across the arena at the trophy, so the rest of the show goes off above the frame. The fix is that the page glances up (`ResultPage`), not that the shells come down: lowering the burst zone would spoil the camera it was tuned for, and a player who has just won should be shown the arena and the sky.

- **Once, as the page opens** (#1300): the aim is lifted `HEIGHT` (28 units) over `RISE` (3.2 s), held for `HOLD` (3.2 s) and taken back the same way. The lens widens by `FOV_WIDEN_DEGREES` on the lift's own smoothstep, so the pitch stays comfortable and most of the burst zone stays in shot; the price is that the highest shells leave the top of the frame.
- ⚠ **Do not lift further to catch the high shells.** Lifted 46 units on a 60 degree lens the pitch was 52 degrees at the top, which puts the frame's top edge at 82 degrees ("as if we had fallen on our backs"); the orbit's own pitch at rest is under 4 degrees, so it is the glance and only the glance. A 1.6 s rise read the same way; the rise was doubled.
- **It begins only with something in the air** (`VictoryCelebration.Active`: the fireworks, or a scene's own show): a camera that pitches up at an empty sky reads as a fault. ⚠ Once begun it is flown to its end. It used to come round every 12.7 s and to be dropped the moment the last shell died, which was a fall of 35 degrees in one frame.
- **Folded into the orbit's target before the release blend**, so the first seconds, while the page is still easing off the gun's pose, are not yanked upward too.
- Smoothstep at both ends: a linear rise starts with a lurch, which reads as the frame being dragged rather than somebody looking.

The fireworks themselves are in [The victory fireworks](victory-fireworks.md).

## Over the stage (#1401)

**In the big top the page keeps the stage in the frame while it looks up**, because the show there burns on the stage as well as under the roof. With the plain glance the owner found that "the gold sparks are hardly seen, because the camera rises at once and looks up; perhaps it should pull back a little, so that they are seen longer". The big top alone is watched this way.

- **Further out and low.** The lens stands `STAGE_RADIUS` 42 from the axis (the orbit's 38 at 16:9) and four units over the cap (`STAGE_LENS_Y`), 12 degrees wider (`STAGE_FOV_WIDEN_DEGREES`). From so low the whole rim lies within a few degrees of the horizon, so it stays along the bottom of the frame while the crown, 60 degrees up, comes in at the top.
- **It waits `STAGE_WAIT` (1.2 s), then rises less**: to a pitch of 29 degrees against the glance's 38, over the same `RISE`, `HOLD` and fall. The whole look is 10.8 s against 9.6, and the wandering begins that much later.
- **What it holds** (1920x1080): the show's second burst of sparks from its start to its end with the rim under it, four jets or more standing clear of the score plate and its buttons, and in the same frame the confetti leaving the crown. `OpeningLookTests` checks it from every bearing, after a win and after the launch words, which open the page 1.65 s apart in the show.
- ⚠ **Not past the king poles.** They stand 46 out: from further than that a pole would sweep across the lens as the orbit turns.
- ⚠ **Not steeper without a look at the bottom of the frame**: at the glance's 38 degrees the rim is gone and only the tips of the jets show between the buttons and the frame's edge.

## Over the lake (#1402)

**In the cavern the page stands out over the lake and looks a little down before it looks up**, because the show's beams of light run along the shore and are mirrored in the water. With the plain glance the owner found that "the prismatic refraction is hardly seen: the camera should pull back more, so that the rainbow is seen for longer, ideally with that reflection in the lake too, which looks good but is not seen at all now". No lens that looks up sees water, and the shore left the frame as the beams opened.

- **As far out as the hall's open air goes**: `LAKE_RADIUS`, two units inside `CavernChamber.ARENA_AIR_RADIUS` (52). Nothing of the rock comes inside that, and no beam does, which matters as much: the beams are drawn behind the island, so a lens further out could have one pass before it. The lake lies all round the island, so no bearing has to be sought and the look never turns the orbit; what hides the water is the island, and from there it takes up half of the frame's width at the most.
- **At the orbit's own height, 7 degrees down** (`LAKE_LENS_Y`, `LAKE_AIM`), 12 degrees wider. That puts the beams across the middle of the frame at the sides, their image under them, and the climbing fireflies in at the top. ⚠ Not higher: a lens at 18 or 26 sees as much water, but into it more steeply, where the mirror is duller, and more of the picture is the island.
- **It waits `LAKE_WAIT` (4 s), then rises 34 degrees to 27**, over the glance's own `RISE`, stays `LAKE_HOLD` (2 s, where the last of the swarm goes out) and comes back: 12.4 s in all. From so far out the shore's crystals stay along the bottom edge at the top. The beams [burn for as long as the wait](../scenes/cavern.md#a-won-level-1402).
- **What it holds** (1920x1080, clear of the plates, the cup and the island): after a win the opened beams for 6 s and their image for 4, with the launch words 7 and 4.5. Over six halls and eight bearings in each, 43 of the 48 give the beams four seconds and more, and all 48 their image three and more; the other five have few beams on that shore. `OpeningLookTests` checks it in three halls, and the lens's clearance from the rock in six.
- **No faster than the glance**: the view turns by 17 degrees a second at the most in the rise, and by 24 while the page is let go of the gun.
- On Low the lake mirrors nothing, so there is the same look with the beams alone.

## The wandering lens (#1300)

The owner's brief: under the blur nothing matters any more and nothing is deterministic, so the camera follows the scene "randomly, fluidly and artistically, like a cameraman who is bored". `Game/Screens/WanderingLens.cs`, laid over the orbit's pose from the look's end (`OpeningLook.Seconds`: 9.6 s, also after a loss, which gets no look; 10.8 and 12.4 for the two looks above); it sets out from rest, so it is seen to move as the blur arrives.

- **Seven axes, each on a rhythm of its own**: bearing, pitch, bank, how wide, how near, how high the lens stands, and the share of its own speed the orbit goes round at (`Pace`). Two random points are 9.3 to 16 s apart on an axis, and each ending stretches or shortens an axis's rhythm by up to 15 % (8 to 18 s in all); the next point lies well away from the last unless the lens lingers (a quarter of the time), and every ending rolls its own.
- **Each is a uniform cubic B-spline through random points, not a row of eased moves.** An eased move stops at its end, and stopping and starting is what reads as a machine. The spline has no corner even in its acceleration, never leaves its range, and begins on three points at rest, so nothing is blended in.
- **It stays slow**: in played endings the view turned by 1 to 4 degrees a second under the blur (the orbit alone is a steady 4). The glance on its timetable, over the flight's passes at the gun, reached 64 degrees of pitch and peaks over 100 degrees a second there. ⚠ That is why the page holds the flight on its wide leg (`BackdropScreen.HoldWideLeg`): the aim's 28 units are 38 degrees from the wide orbit and far more from beside the gun.
- **Up while shells fly, about the horizon once the sky is empty**, by the range the next points are rolled in, so nothing turns at the moment the last one dies. The wandering adds no pitch past `TOP_PITCH` (38, the glance's own).
- **Only wider than the orbit's lens, never narrower**: the cup is a size in the world held before the lens, and a narrower one pushes it out of the frame. Coming nearer is the lens's own move.
- **Main Menu eases off it**: the front end's flight has kept its angle, and `BackdropScreen.TakeLens` blends from where the lens wandered to over `RETURN_SECONDS`.

`WanderingLensTests` holds the words of the brief as numbers (slow, no jerk, never still, no two alike, the same at any frame rate). To watch it: `result celebrate`, where ⚠ the orbit goes round at its own 4 degrees a second on top of the page's, because the front end updates under a page with no session; a played ending does not. `loglens` prints the path.
