# The warning at the last three shots

Part of [The game: feedback](../game-feedback.md). Its parts are told where they live too: [the HUD](hud.md), [the keyboard](keyboard-lighting.md), [the pad](pad-rumble.md), [the sounds](sound-effects.md).

A player runs out of balls without having noticed (the owner, 2026-12-02, #1292): the count in the corner grows at five and takes the accent at two, and nobody who is aiming looks at the corner. So **once a level, when the budget first falls to three** (`LastShotsWarning.SHOTS`), five things say so at once.

| Part | What it is | Where |
|---|---|---|
| The toast | `3 BALLS LEFT` over `Run out and the level is lost`, over the aim point | `PlayHud.DrawLastShots` |
| The glance | the camera dips to the balls in the barrel and goes back, 1.16 s in all | `Game/Effects/BarrelGlance.cs` |
| The keyboard | the board flashes red three times | `KeyLightModel.Compose` |
| The pad | one long buzz of the light motor | `LAST_SHOTS_RUMBLE_*` |
| The sound | one note struck three times | `Game/Audio/LastShotsSynth.cs` |

`Game/Screens/LastShotsWarning.cs` is the rule and the one clock: the sound's strikes, the keyboard's flashes and the toast's swell are all `STRIKE_SECONDS` (0.4) apart, one for each ball that is left. `GameplayScreen.StepLastShots` feeds it and fires the parts, and prints one `[lastshots]` line a level. `LastShotsWarningTests` and `LastShotsSynthTests` hold the figures here.

## When it is given

- **On the shot that leaves three, once.** A level with no budget never gives it, nor one whose budget is three or less, which never falls to it. The shortest budget in the shipped set is twenty (Tightrope).
- **After that shot is over, not on the trigger.** Told on the trigger, the glance would take the eye off the ball the player has just fired, the buzz would be lost under the shot's own, and a shot that clears the level would be warned about. A ball lands within a tenth of a second of being fired, so it waits until nothing else has been speaking for `SETTLE_SECONDS` (0.8): the ball in the air, STREAK LOST, the glass stepping down.
- **But for at most `QUIET_SECONDS` (2)**, with the lens free. A player who fires without pausing is exactly the one it is for, and is told the count as it stands: `2 BALLS LEFT`, `LAST BALL`.
- **A camera takeover is waited out whatever it takes**, so a drop worth watching plays first.
- Never on a decided level, and never once the last ball is spent: the loss is the news.

## The glance

The owner asked for it with a "maybe". It is built so it can be judged both ways: `barrelglance=off` gives the warning without it.

- **It is a camera takeover** (`CameraTakeoverEngaged`), so it obeys the takeovers' rules. For its 1.16 s (0.32 down, 0.5 on the balls, 0.34 back) the gun does not answer, the aim stays exactly where it was, the play clock and the time bonus stand still and the readout says `paused` (#1045, #1197), and the endings wait.
- **And the level's world stands still under it, as in a pause, while the camera moves** (#1358, the owner's note of 2026-12-12, which replaces #1292's "a camera move at the game's own pace, not a freeze"): a world that ran on while the gun could not answer could swing a cluster through the net and lose a rescue to the interruption. `GameplayScreen.WorldHeldByGlance` gates every call that moves the world, as the held release does, never by a time scale: the step (the cluster, the shots in the air, the falling balls, the glass's slide), the cut's glows and shots, the blasts, the wormhole, the smears and the sparks; the net's clock (`WorldClock`) stands with them, and so does the balls' motion blur (`BallShutterSeconds`: a held body keeps its velocity, and the blur read off it kept the frozen balls smeared for the glance's first quarter second). Everything goes on from the same state when the lens is back. The line's window stands too, and its cutting sound is held where it was, so the silence does not read as the cluster cut free. **The scene is not the level's world**: the sky, the water, the birds and the music go on. `RealTimeSourceTests` reads the gates, and a run's log says `[glance] the world held` and `let go` with the cluster's centre and lowest ball at each end.
- **It still picks its moment without the line**: it can begin while the cluster is in the net's rescue window. The window does not run while the world is held, so the rescue loses no time to it, only the eye.
- **Fire lets go of it**, as of every takeover: the press that skips does not fire, the next one does. Presses in its first 0.2 s are the shot the player was already making and do nothing.
- **It yields.** A drop worth watching takes the lens from it, and a level decided under it lets it go. It is the only takeover another may begin over, which is why it is first in `UpdateCamera`'s chain.
- **It looks down, not round.** The lens keeps the player's side and heading and stands off the *tube*, out of its open side tipped back (`STAND_OFF`, `TIP_BACK`). ⚠ A lens at a fixed height over the gun looked past a raised barrel into the drain. `The_glance_shows_all_three_balls_under_the_toast` holds the framing at every elevation the gun has: three whole balls in a row, under the toast and over the frame's foot.
- **The Drop camera row turns it off too**: a player who has switched that off has said the lens is theirs.

## The toast

- Where a lost streak is said (#875), clear of the crosshair at its most swollen, in the tutorial card's two faces. They never stand together: the warning waits for STREAK LOST.
- **White, with a red halo** (`HUD_WARNING`) that flares on each strike. It is the one red in the HUD, and it belongs to the one readout that says the level can be lost.
- It goes by itself after `STAND_SECONDS` (2.4), or in a quarter of a second at the next shot.

## Testing it

`shotsleft=<n>` starts every level with that many balls, the rest of its budget counted as fired, so the warning is one shot away:

```
BS3D.exe level=Diabolo shotsleft=4
BS3D.exe level=Diabolo shotsleft=4 barrelglance=off
```

The budget itself stays, so what an unused ball is worth does too. With `capture=` add `capturehud`, `fire=3.2` and `skiptakeover=1`.
