# Adaptive quality: the probe

Part of [The game: shell](../game-shell.md).

2× supersampling costs four times the shaded pixels, the biggest thing in a weak GPU's frame. `BS3DGame.TuneQualityToFrameRate` (`BS3DGame.Quality.cs`, #62) notices and steps the tier down. What a tier gives up: [The quality tier](quality-tier.md); what the frame costs: [What the frame costs](quality-measurements.md).

## What it does

- **It measures; it does not recognise the adapter** (a name list cannot see 4K, battery or a shared GPU). The front end is its own probe and **so is every level** (#121): `GameplayScreen.Update` calls it on real time, **never during a camera takeover (the drop cinematic or a chapter intro) and only while the window is active**. A menu frame is the lightest of a session, and its preview map (#249) is not the level about to be played.
- ⚠ **Exactly half the refresh is a vsync signature, not a cost** (Onion read 37.5 FPS on 75 Hz and was stepped down; retracted in #209: with the vsync gone, #270, it costs 5.96 ms at `High`).
- **Seconds, not frames** (`QUALITY_WARMUP_SECONDS`, `QUALITY_WINDOW_SECONDS`): a frame count depends on the frame rate.
- **No window while the physics warm-up runs** (`PhysicsWarmup.Running`, #1086): its four seconds of a throwaway world on the other cores are no part of a frame's cost. On a machine whose processor and graphics share one power budget, a window it shared could take a tier off the menu for the whole session. The first window therefore starts about 4 s after the load.
- **No window while the menu camera flies its pass over the glass** (#1214, `TuneQualityToFrameRate`'s `judged`; [The menu camera](menu-camera.md)): the refracting pane fills the frame and the scene is copied at it every frame, and four of the re-opens below come wherever the flight has got to. Its frame at the glass reads 13.4 to 19.1 ms at High on the desktop, against 6.8 to 7.9 on the wide leg, and the meadow's 19.1 is under a 75 Hz display's `floor 68`. The window waits, frames and seconds alike, and the heat is still watched. A start and a return from a level begin on the wide leg ([The wide leg's length is the probe's](menu-camera.md)), so it is the re-opens that come mid-flight it is for.
- **The floor is the display's refresh** less `QUALITY_REFRESH_MARGIN`, clamped to `QUALITY_MIN_FPS_FLOOR` when the adapter reports none (`SetQualityMinFpsFromRefresh`, the *window's own* monitor, #81): 75 Hz logs `floor 68`. The margin keeps a machine on the frame limiter's cap from tripping on jitter.
- **A downward step waits for a plateau** (`QUALITY_RAMP_FRACTION`): a GPU still raising its clocks reads slow. It steps only when a window is no more than that fraction faster than the last, so **a drop takes at least two windows**; a window clearing the floor settles at once.
- **One step per verdict, never upwards, and it latches** (`_qualitySettled`): set by `quality=`/`ssaa=` (`LaunchOptions` keeps them nullable: null means "nobody said"), by the player touching Quality or Auto quality, when the machine is fast enough, or when nothing is left to lower. The step is one rung down and **settles** at `Low`/`Potato` rather than "lowering" `Low` to `Low`.
- **Low is measured too, on every platform** (#1060 a phone, #1275 Windows). Potato is below it, but only from the next start (a renderer chosen when the process starts, #808). So a step to `Low` leaves the probe open, and a `Low` window under the floor makes `SuggestPotato` log `[quality] 35 FPS in the menu at Low (floor 54) — Potato on the Quality row would be smoother` and the main menu say once a run that Potato on the Quality row is smoother. **It stores nothing**: the probe's verdict is never stored (above); the first cut on the phone stored Potato, and the review of #1060 caught it. Only the Potato path settles at once, having nothing under it. ⚠ **Two places carry it and they must agree**: the suggestion in the bottom branch and the latch after the step to `Low` (`TuneQualityToFrameRate`). A latch that closes at `Low` silences the suggestion with no sign of it: the step's line is logged and then nothing. Seen on a Ryzen 7 2700U ("The weakest notebook" in [the measurements](quality-measurements.md)): a first run over the Cavern stepped High → Medium → Low (15, 21 and 35 FPS against 54) and said it.
- **It steps the tier, not supersampling alone** (#63: the factor alone left the neon city at 30 FPS). A step resizes the scene target, so it **re-arms `_qualityWarmupLeft`**, or the next window measures that hitch and steps again.
- Log `[quality] 25 FPS in the menu at High (floor 68) — lowering to Medium`; the main menu explains a drop on its own dark plate (no scrim there).

## When it re-opens

Always through `BS3DGame.ReopenQualityProbe`: every level build, every fullscreen switch **at every tier** (#123), a Resolution-row click ([The resolution](resolution.md)), turning Auto quality on, and a hot phone's re-measure (below). **A tier the player pinned is never re-opened** (`_qualityPinnedByPlayer`).

## ⚠ The probe's verdict is never stored

A measured tier is not written to `%LOCALAPPDATA%\BS3D\Settings.json`: the step is one-way, so a stored verdict is a ratchet, and one unlucky window (a background build, a thermal dip) would pin `Low` for good. Re-measuring costs seconds per launch (the owner's ruling). The tier the **player** picks is stored as `"quality"`.

## The Auto quality row (#390)

It reads `!_qualityPinnedByPlayer`, so it cannot misreport: picking a tier flips it to Off, as does `quality=`/`ssaa=`. **Off** stores the tier shown with `"adaptiveQuality": false` (at startup that key pins as a stored tier does; with none stored the game plays `High`, a phone `Medium`). **On** clears the stored tier and re-opens one window now. A file with a tier and no key reads Off, with neither On.

To test it pass **`userdata=<dir>`** (else the run writes the real `Settings.json`), and `fpscap=40` under a 75 Hz floor to trip it; an A/B must pass `quality=` or `ssaa=`.

## On a phone (#1060)

- **The probe starts at Medium** (`PhoneTiers.StartingTier`) and steps down as on the desktop. It logs `[quality] 46 FPS in the level at Medium (floor 54) — lowering to Low`.
- **It judges nothing in a run's first 13 seconds** (#1336, `PhoneTiers.LAUNCH_BOOST_SECONDS`, counted from `Program.Start`). Android holds the clocks up for a new process's first seconds: on the X300 Ultra the frame stepped down 10–11 s after the run's first log line, cool or hot (Belfry at Medium: 60 FPS, then 50; hot, 60, then 34). A window closed before that held the floor and settled the probe for the level, which then ran under the floor with no `[quality]` line at all. ⚠ A phone's frame read in a run's first seconds is the boosted one, not the game's: measure from the 15th second on.
- **It watches the heat.** `Platform/DeviceHeat` reads the PowerManager's thermal status on Android and 0 elsewhere. The frame rate falls only after the heat has built: Medium at 1080 rows held 53 FPS for five minutes, then 38. So the phone's status is read as well as the frame, while Auto quality is on:
  - At moderate (2) the probe is opened again, and once a minute for as long as the status lasts, so the throttled frame is measured rather than trusted to an old verdict (`[quality] thermal status 2 ... measuring the frame again`). ⚠ Once is not enough: the throttle comes minutes after the status. Nine minutes of Girandole at the defaults reached moderate in minute 5, held 60 FPS to minute 8 and read 46 in minute 9.
  - At severe (3) the tier steps down without waiting for it, one step at a time, at most once in 90 seconds, and no lower than Low. The step re-arms the probe's warmup, as the probe's own step does.
  - Turning Auto quality on over a phone's High brings it down to Medium, the ceiling a next start would have.
  - Seen on the X300 Ultra, started warm (status 2) at the defaults in Girandole: `[quality] thermal status 2 ... measuring the frame again`, then `39 FPS in the level at Medium (floor 54) — lowering to Low`, after which Low held 60 FPS through status 3.
  - ⚠ The phone's first reading is logged (`[heat] thermal status N, from the PowerManager`). Its absence means the status is not being read. The first cut never read it (a `long.MinValue` start time overflowed the once-a-second check) and sat at Medium at 45 FPS for minutes.
