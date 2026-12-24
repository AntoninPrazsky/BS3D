# The result page's camera: one look at the fireworks, then a wandering lens

Part of [The game: feedback](../game-feedback.md).

While the picture is sharp the page's camera turns on the front end's wide orbit and looks up once at the fireworks. As [the frame goes out of focus](level-end-defocus.md) it begins to wander, after a win and after a loss. How it is let go of the gun first: [the result page](../game-shell/level-picker-and-result.md#the-result-page).

## The glance

`Fireworks` bursts its shells 44 to 122 units over the island, a height tuned against the play camera, which looks up at the cluster (anything lower falls behind it). But the shells are launched on the clear while that camera is still up, and then the result page hands the camera to the menu orbit, which looks level across the arena at the trophy, so the rest of the show goes off above the frame. The fix is that the page glances up (`ResultPage`), not that the shells come down: lowering the burst zone would spoil the camera it was tuned for, and a player who has just won should be shown the arena and the sky.

- **Once, as the page opens** (#1300): the aim is lifted `GLANCE_HEIGHT` (28 units) over `GLANCE_RISE` (3.2 s), held for `GLANCE_HOLD` (3.2 s) and taken back the same way. The lens widens by `GLANCE_FOV_WIDEN_DEGREES` on the lift's own smoothstep, so the pitch stays comfortable and most of the burst zone stays in shot; the price is that the highest shells leave the top of the frame.
- ⚠ **Do not lift further to catch the high shells.** Lifted 46 units on a 60 degree lens the pitch was 52 degrees at the top, which puts the frame's top edge at 82 degrees ("as if we had fallen on our backs"); the orbit's own pitch at rest is under 4 degrees, so it is the glance and only the glance. A 1.6 s rise read the same way; the rise was doubled.
- **It begins only with something in the air** (`VictoryCelebration.Active`: the fireworks, or a scene's own show): a camera that pitches up at an empty sky reads as a fault. ⚠ Once begun it is flown to its end. It used to come round every 12.7 s and to be dropped the moment the last shell died, which was a fall of 35 degrees in one frame.
- **Folded into the orbit's target before the release blend**, so the first seconds, while the page is still easing off the gun's pose, are not yanked upward too.
- Smoothstep at both ends: a linear rise starts with a lurch, which reads as the frame being dragged rather than somebody looking.

The fireworks themselves are in [The victory fireworks](victory-fireworks.md). ⚠ The big top's show and the cavern's are timed to this look up ([the one](../scenes/circus.md#a-won-level-1401), [the other](../scenes/cavern.md#a-won-level-1402)): the crown and the vault are in the frame from about 3.4 to 8 s of the show, and a change to `GLANCE_RISE` or `GLANCE_HOLD` moves that under both.

## The wandering lens (#1300)

The owner's brief: under the blur nothing matters any more and nothing is deterministic, so the camera follows the scene "randomly, fluidly and artistically, like a cameraman who is bored". `Game/Screens/WanderingLens.cs`, laid over the orbit's pose from `WANDER_FROM_SECONDS` (the glance's end); it sets out from rest, so it is seen to move as the blur arrives.

- **Seven axes, each on a rhythm of its own**: bearing, pitch, bank, how wide, how near, how high the lens stands, and the share of its own speed the orbit goes round at (`Pace`). Two random points are 9.3 to 16 s apart on an axis, and each ending stretches or shortens an axis's rhythm by up to 15 % (8 to 18 s in all); the next point lies well away from the last unless the lens lingers (a quarter of the time), and every ending rolls its own.
- **Each is a uniform cubic B-spline through random points, not a row of eased moves.** An eased move stops at its end, and stopping and starting is what reads as a machine. The spline has no corner even in its acceleration, never leaves its range, and begins on three points at rest, so nothing is blended in.
- **It stays slow**: in played endings the view turned by 1 to 4 degrees a second under the blur (the orbit alone is a steady 4). The glance on its timetable, over the flight's passes at the gun, reached 64 degrees of pitch and peaks over 100 degrees a second there. ⚠ That is why the page holds the flight on its wide leg (`BackdropScreen.HoldWideLeg`): the aim's 28 units are 38 degrees from the wide orbit and far more from beside the gun.
- **Up while shells fly, about the horizon once the sky is empty**, by the range the next points are rolled in, so nothing turns at the moment the last one dies. The wandering adds no pitch past `TOP_PITCH` (38, the glance's own).
- **Only wider than the orbit's lens, never narrower**: the cup is a size in the world held before the lens, and a narrower one pushes it out of the frame. Coming nearer is the lens's own move.
- **Main Menu eases off it**: the front end's flight has kept its angle, and `BackdropScreen.TakeLens` blends from where the lens wandered to over `RETURN_SECONDS`.

`WanderingLensTests` holds the words of the brief as numbers (slow, no jerk, never still, no two alike, the same at any frame rate). To watch it: `result celebrate`, where ⚠ the orbit goes round at its own 4 degrees a second on top of the page's, because the front end updates under a page with no session; a played ending does not. `loglens` prints the path.
