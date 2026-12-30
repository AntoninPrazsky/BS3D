---
name: benchmark
description: Measure BS3D's frame rate under pinned, repeatable conditions and compare machines or settings. Use before deciding what a quality tier should turn down, or to check whether a rendering change cost anything.
---

# Benchmarking BS3D

Companion to `verify` (build/launch) and `screenshot` (framing a shot). This one is about **numbers**.

```powershell
dotnet build Game.sln
.\benchmark.ps1                                      # the 14-scene sweep at ssaa 1 and 2
.\benchmark.ps1 -Scenes neon -Ssaa 0 -Extra @('quality=low')
.\benchmark.ps1 -Scenes neon -Ssaa 2 -Seconds 20     # longer window on a noisy machine
```

It reads the game's own `[fps]` lines rather than screenshotting a counter, prints the hardware, and averages
the readings after discarding the warm-up. Since #634 the Game writes a `[pace]` line under every `[fps]` line —
the frame's elapsed over that second as mean, standard deviation and min–max, invariant culture — which is what
says whether the world was **stepped evenly**: a run can read a flat 75.0 while its steps run from 10 to 17 ms
(that was #634 before the fix; 13.0–13.8 after). The scripts here ignore it; read it by hand on a judder report,
beside PresentMon, which says what was actually *shown*. `-Ssaa 0` omits `ssaa=` entirely, which is how a `quality=` tier is
measured with the factor **it** chose instead of one forced over the top of it.

**For the tier ladder at real levels** (#540) use `tier-matrix.ps1` beside it: one run per level (or
front-end scene) per tier, every `[fps]`/`[build]` line kept, then `python tier-matrix.py <dir>` prints medians
and flags any run whose `[fps]` line is not what was asked for. The #540 table in `docs/game-shell.md` is its output.
A Testbed `alt=` log is read by `python alt-paired.py <log> [baseline] [drop-cycles]`: whole cycles, each
variant differenced from the baseline within its own cycle, median and how often the sign held. It refuses a
log whose windows did not settle after their switch (an older build's, trap 16) unless given `--unsettled`.

**To find WHEN a cost arrived, use `history-sweep.ps1`** (2026-09-29): it builds the Game at `-Points` evenly
spaced first-parent merges between `-From` and `-To`, each in its own worktree, measures every build round-robin
at one tier — a forward pass, then a reversed one, the minimum of the two — and prints one row per build with its
step from the one before. Run it again inside the window that moved; three rounds took 217 merges to the one that
cost the mountain a millisecond at `Low` (#551). **Compare builds, never afternoons**: a table from a week ago
measured that week's machine (trap 14), and #540's own build run beside today's is the only comparison that says
the code changed. `-Levels` is one comma string. ⚠ An old build has no `userdata=` and plays in the player's own
profile; the script hashes the save before and after and says so loudly if it moved. Any build since #546 takes
`-Extra 'userdata=<dir>'`, and that dir's `Settings.json` should say `"online": false`: a level run counts a start
and a quit in `Stats.json`, which online scores send to the server (#709).
**On the APU pass `-ByLevel`** (#1026): every build, forward then reversed, on one level before the next, so a
build's two runs sit minutes apart. Pass-ordered (the default), a 15-level sweep put each build's two runs 25
minutes apart, and half an hour in the laptop slowed by up to 50 % and stayed slow (cheap levels compressed towards
12–13 ms, trap 14): the steps it read between v0.4.0 and v0.5.0 were up to 2 ms off, three of them with the wrong
sign. By level, the same builds' two runs agreed to 0.1–0.3 ms on most levels. ⚠ **By level still lets a late level's STEP grow** (#1359): in a seven-level sweep the last level, Pendulum, read +0.37 ms with both builds' runs agreeing to 0.02, and +0.14 measured alone in a fresh session, while the third level reproduced. Re-measure a level alone before its step decides anything, and keep a sweep to the levels that question needs. **`-Paths`** (one comma string of pathspecs, `':(glob)**/*Meadow*'`) picks the
`-Points` among only the merges that touched those files, which is how one scene's step is narrowed.

**A Testbed figure standing in for a lower tier** passes that tier's switches itself: the Testbed draws the authored (`High`) look by default, `finemeshes`, the city's window reflections (`cityreflect=1`, #1065) and the gun's worn metal (`wear=1`, #1199; `wear=0` is the lower tiers' plain material) included, so `ssaa=1` alone is not `Medium`.

## The four ways to measure nothing at all

Each of these has actually happened; the first two are the expensive ones.

1. **An unfocused window.** MonoGame sleeps `InactiveSleepTime` before every tick of an unfocused window;
   the Game sets it to **zero** (the owner's ruling on #518: the full frame rate even out of the foreground),
   so a `logfps` run no longer inherits a cap from the sleep — until #518 the default 20 ms capped every
   unfocused run near 50 FPS, and that cap quietly became the measurement. The script still clicks the title
   bar: the quality probe runs only while `IsActive`, and Myra reads a click only then. Do not pass `-NoFocus`
   unless the frame rate is well under the refresh either way.
2. **Letting the adaptive path move under you.** With neither `quality=` nor `ssaa=` named, the game measures
   the machine and steps the tier down once the frame rate settles (a few seconds in, later on a machine that
   ramps slowly) — which reads as a spectacular win for whatever you were testing. Always pin one.
3. **Not pinning the scene.** The backdrop is a different one of the seven every launch and they span 6.8× in
   cost, so two unpinned runs are not comparable at all. `scene=` and `sky=` both matter: the sea and the
   savanna each force a dome of their own, so pin `sky=` after. **Pinning them is not the same as them
   holding** — a level overrides both, silently; see trap 11.
4. **Believing the first seconds.** The opening frames are shader compiles and the first touch of each render
   target; the readings climb for several seconds. `-WarmupLines` (4 by default) drops them.

5. **Forgetting that the front end's camera orbits.** The cost swings with the view: on the neon city one run
   read 43 FPS and then climbed steadily to 74 over the following fifteen seconds, purely because the orbit
   carried the lens to an angle with fewer towers across it. So a fixed window samples one arc of the orbit,
   not the scene — which is fine for an A/B (every run starts from the same angle and samples the same arc, and
   it is the *expensive* arc) but means the absolute figure is a near-worst case rather than an average. Do not
   compare a 12-second run against a 30-second one.
6. **A stray process from an earlier run.** A harness that died between launch and cleanup leaves a BS3D
   competing for the same GPU, and it halves everything measured afterwards without any sign of why. It has
   happened: `Get-Process BS3D` before trusting a surprising number.

7. **Sweeping `ssaa` on the cavern, the dream or the big top, where it moves the pass not at all.** Since
   #155 (the big top since #1096) those three backdrops shade a target the size of the **back buffer** and scale it up, so an `ssaa` 1/2/4 sweep shades
   the same pixels three times and only the resolve over them grows. Measured on the cavern: 23.9 / 25.2 /
   40.0 ms before #250's cut and 13.3 / 16.0 / 31.7 after — **the saving is the same ~9 ms at all three**,
   which is the signature to expect. To scale the *pass*, change `width=`/`height=`. (It is also a useful
   consistency check: an A/B whose delta holds constant across `ssaa` on these three scenes is measuring the
   pass; one whose delta grows with `ssaa` is measuring the resolve.) The Testbed's `bdres=0` draws the three into
   the scene target with its samples, which is what the path saves.
8. **Asking for a back buffer larger than the panel — it is silently clamped.** `width=2560 height=1440` on a
   1920×1080 laptop produced a window Windows resized, and the run reported `958x484` on its own `[fps]` line
   with readings swinging 11.8–32.1 FPS while it settled. The line names the back buffer for exactly this
   reason: **read it back before believing the run**, and throw away anything whose reported size is not what
   was asked for.
9. **A MAXIMIZED window is the same trap from the other side, and it arrives unasked.** Twice in one #151
   sweep a run came back reporting `3840x1529` — the panel, not the pinned `1920x1080` — and read about 3×
   dearer, with nothing else on the line to say why. The mechanism was not pinned down: a *second* click on
   a title bar is what maximizes a window and this harness leaves the cursor sitting on one between runs, so
   that is the suspect rather than the finding. What follows from it is not "read the size when a run looks
   odd" but **compare the reported size against what you asked for on every run, and re-run the ones that
   differ** — a sweep that does it costs one line. Parking the cursor off the title bar after the focus
   click is cheap insurance beside it.
10. **Believing a VSYNC-capped reading is a frame cost. It is not, and it can be wrong by 2× in the
   direction nobody expects.** A vsync-capped run reports the refresh over an integer and nothing else, so
   every reading is a *bracket*: 75.0 means "cheaper than 13.3 ms" and 37.5 means only "dearer than that".
   Worse, #270 measured the Game presenting a frame at **37.5 while that frame cost under 5 ms** — held
   under `fpscap=200`, `150`, `100` and even `76`, which paces it exactly as a 75 Hz vsync does. Paired
   repeats on the same level: vsync **37.5 / 37.5** against `fpscap=75` **75.0 / 75.0**. So a vsync run can
   report half rate for a frame with 8 ms of headroom, and reading that number as a cost sends you hunting a
   10× shader fault that is not there — which is exactly what #270 was filed as. **The tell is
   non-monotonicity**: #270's ssaa sweep read 1 → 75, 2 → 37.5, 3 → 31.8, 4 → 75, and no cost curve is
   V-shaped with its minimum in the middle. Always re-run a surprising vsync number under `fpscap=` before
   believing it.
11. **`scene=` and `sky=` DO NOT hold once a level loads, and nothing warns you.** A `Level` file carries its
   own scene, its own sky dome and its own weather, and `GameplayScreen.Session.cs` applies all three over
   whatever the command line asked for. So `play level=Column scene=meadow` renders the **mountain** — the
   scene the level names — and the run looks perfectly healthy while doing it. This is not hypothetical: five
   of #270's runs were read as a cross-scene comparison and were the *same scene measured twice*, one of them
   the headline table of a document that then had to be corrected. The startup line `[game] scene X` prints
   what was **asked for**, which is what makes it treacherous; **the `[fps]` line prints what is actually
   being drawn, and it is the only authority.** Read the scene and the dome off `[fps]` on every run and
   throw away any that does not match what you asked for, exactly as trap 8 says to do with the back buffer.
   To compare scenes at all, either use the **front end** (no level, so `scene=` holds — see trap 5 about the
   orbit) or use levels that genuinely name the scenes you mean, and then accept that the map and the dome
   differ too and the comparison is no longer clean.
12. **Average the per-second readings with a MEDIAN, not a mean.** Trap 6 does not always take a whole run:
   twice now a run has opened at its neighbours' frame rate exactly, then collapsed to a third of it partway
   through and stayed there, which drags a mean far enough to invert an A/B. A median of the kept readings
   cannot be moved by it, and printing the lowest reading beside the median still shows that it happened.

13. **A CONTROL camera that draws nothing is not the control you think it is.** #151's "sky only" frame was
   `campos=0,0,0 camtarget=0,80,0` — straight up, i.e. along the up vector, which makes `Matrix.CreateLookAt`
   degenerate, and *nothing at all is drawn*. Two different scenes through it give byte-identical flat frames
   of the clear colour (7.8 ms), while tilting the same camera 14° off vertical draws the dome and its clouds
   and costs 30.2. So it bounded the post chain over an empty frame — legitimate for that, since the post
   chain is full-screen and scene-independent, but nothing like the "sky only" it was labelled and used as.
   It also went straight into a subtraction whose remainder was named "the arena". **Screenshot the control
   too**, not only the measurement camera, and look for a frame that is one flat colour.

14. **On the APU a spread across RUNS can be wider than the thing you are measuring, and the fix is to stop
   comparing runs.** The integrated Radeon shares one 15 W package budget with the CPU, so its sustained clock
   moves with whatever else the machine is doing: two 125-second runs of one *unchanged* variant came back
   **33.6 and 25.7 ms**. It is not a scale factor either — under contention every variant compresses towards
   the same number, so a sweep taken then reads as "nothing costs anything", which is a false negative rather
   than a noisy one. Pairing between processes does not help; the drift is *between* the runs. The Testbed's
   `alt=` (below) is the answer: cycle the variants inside one process and difference them within each cycle.
   And on a laptop, **look at what else is running before believing anything** — a stray `find` had been
   pinning a core for three and a half hours here, and killing it moved a fixed pin from 26.7 to 24.5 ms.
   **Where no `alt=` exists — the Game at a level — repeat and take the MINIMUM of the run medians** (#540):
   contention only ever adds time. The first pass of a 36-run tier matrix read up to 25 % high on every
   chapter, with nothing on its `[fps]` lines to say so (Teams' WebView and Defender scanning the fresh build
   were each holding a core); two later passes agreed with each other to 0.1 ms. One pass is an upper bound.

15. **Measuring a build that is not the one you changed.** A shader edit can fail to reach the output
   directory in silence (MGCB skips an `.fx` whose `.xnb` is newer and then copies nothing), and a C# change
   can land in a configuration nobody launches — so a sweep "measures" the previous build and the numbers look
   perfectly ordinary. Since #372 every run opens with three `[build]` lines: the managed assembly's write time
   and hash, then `libraries <n> set <hash>, newest <name> <time>`, then `shaders <n> set <hash>, newest
   <name> <time>`. **Capture all three with every series and quote the `set` hashes beside a figure that will
   be written down** — two halves of an A/B with the same `set` were running the same shaders, whatever their
   timestamps say, and after a rebuild that landed, `newest` is the file you edited.
   **⚠ For a change in `Prazsky.*` the FIRST line is useless and the second is the one that answers.** Most
   of this codebase lives in the libraries, and a library-only change leaves the exe's hash *and* the shader
   `set` identical: measured, one constant changed in one library method came back with `Testbed.dll …
   67ecbe20` byte-identical and at the same write time, while `libraries … set` moved `08f67881` →
   `fe6b0676`. That gap is why the line exists, and it had already cost two runs before it did.

16. **Reading a window that opened on its switch. The CPU runs about 38 frames ahead of the GPU** in an
   uncapped Testbed (`fpscap=`/`nocap`: sync interval 0 through a windowed blt-model swap chain, and frames
   queue that deep before `Present` blocks whatever MonoGame's `MaximumFrameLatency = 1` asks), so the interval the `[fps]` window adds
   up for a frame is the GPU finishing the frame submitted 38 earlier. Printed frame by frame after a switch
   from the volcano to the Moon, frames 0 to 37 of the Moon's window ran at the volcano's 13.2 ms and frame 38
   stepped to the Moon's 6.8; the same 38 the other way. So until #1129 every `alt=` window began with 38 frames
   of the variant before — half the window at 13 ms a frame — and nothing on the log said so: two runs agreed to
   0.07 ms and every sign held. Under the review's pin (`fpscap=1000 width=3840 height=1500 ssaa=2`, `Full.json`)
   the volcano read 10.76 ms after the Moon against 13.34 one scene a process, the Moon 9.14 against 6.74, and
   a pair of scenes all but merged: the outback and Mars, 12.06 and 14.07 ms one scene a process, read **13.12 and
   13.14** alternated. Nor is it always a pull: the queue's depth in frames is the variant's own (about 38 with
   the volcano's sun shadows, about 50 without), so a switch that deepens it hands the window free frames (every
   fourth of the first 48 ran in 0.95 ms) and one that shallows it makes the window wait twice (every third of the
   first 39 took 25 ms). The volcano's `shadow=0;shadow=1`, 12.59 and 13.43 one variant a process, read **11.43
   and 15.09** alternated: a 0.84 ms difference read as 3.66. Only the first window after a switch is touched;
   held three windows a variant, the second and third read 12.61/12.56 and 13.34/13.36.
   **Since #1129 the Testbed drops a marker into the GPU's queue at every switch and opens the next window only
   when it has come back** (and three frames more), and every cycling `[fps]` line says `settled after <n>
   frames`: 40 at the review's pin, 52 after the volcano's `shadow=0`. Every figure of the four-scene list
   above and of the volcano's `shadow=` and `arena=` toggles then reads within 0.06 ms of its one-process
   figure. `alt-paired.py` refuses a cycling log whose lines do not say it (an older build's), loudly;
   `--unsettled` reads it anyway. **Every `alt=` figure taken before #1129 is the switch's as much as the
   variant's**, in either direction: re-take it before it decides anything, one variant a process or on a
   build since. The same queue is why **the window after a `shot=` reads cheap**: the
   readback empties it, and the next 40 frames run at the CPU's pace while it refills (one window read 5.44 ms
   against 6.74); take no reading from the window a shot lands in or the one after.

17. **A cursor a script moves can aim the gun.** While a level plays the Game holds the cursor, so a
   `SetCursorPos` after launch can be read as mouse aim, and the camera follows the gun. On the reference APU a
   probe that parked the cursor at the screen's right edge instead of below the window turned the view to more
   sky and read Amphora at `Low` 13.17–13.23 ms against 15.62–15.73, seven runs each way (#1257).
   `tier-matrix.ps1`'s own park left the view as the level opens it in the twelve runs on Amphora that saved a
   frame. A script that puts the cursor anywhere else measures another view: check it with `shot=`.

Also: keep both halves of an A/B in the **same build configuration**, and remember that lifting the cap is
what makes the number a frame cost rather than the display's refresh. The script always passes `nocap`;
**prefer `fpscap=N` on the desktop**, which does the same job for a measurement without leaving the card flat
out (see the section on it below, and note the Game's default cap is no longer vsync since #270 — it is a
CPU-side limiter at the refresh, so an un-pinned Game run now reads that limiter rather than a vblank).

**Attribution does not travel between the desktop and the APU.** #102 measured every individual cavern
reduction at zero on the 6900 XT (the pass being occupancy-bound there) and #250 then measured one of the same
cuts at **20.7 → 17.9 ms** on the integrated Radeon. A wide desktop part has occupancy to spare; the machine
the tiers exist for does not. So measure on the class you are trying to fix, and label which class produced
every figure that gets written down.

**A wide spread is not automatically a hot machine.** A `level=` run has real variance of its own — the
ceiling descends, the cluster swings, physics spikes — and two runs of the *same* build came 4.4 ms apart. The
cheap discriminator is to re-run a **fixed-camera** Testbed pin after the series: it read 13.3 ms both before
and 20 minutes into a continuous session, which said the spread was the level and not throttling.

## What the game gives you

- `logfps` — one line a second to stdout: the frame rate, the scene, the dome, the supersample factor, the
  back-buffer size, the **frame limit** and where it came from, and in the two city scenes `city N/M` — how many of the city's
  buildings survived the frustum cull from where the camera is standing. Everything that changes what the
  number means is on the line, so two runs — or two machines — can be compared without remembering how each
  was launched. **The Game's line reads `limit N (refresh)` or `limit N (fpscap)` or `limit off`, not
  `vsync on/off`** — since #270 the Game does not vsync at all, and a line still saying so would misreport
  the one setting that decides what the number means. The Testbed still says `vsync`, which is still true of
  the Testbed; do not assume the two lines are identical any more.
- `quality=<low|medium|high|ultra|potato>` — the bundled detail tier (`potato` is the tier's preset row, not the Potato render path, which is the `potato` flag). `ssaa=<n>` then overrides just its supersample entry,
  and **this now works**: `ApplyQuality` ends `SetSupersampleFactor(_supersampleOverride ?? preset.SupersampleFactor)`,
  so a command-line factor survives the tier being applied again in `LoadContent` and on every adaptive step.
  This entry said the opposite for a long time, from the era when `ApplyQuality` wrote the tier's factor over
  it unconditionally; re-checked against `[fps]` in #270, where `quality=high ssaa=1` reported `ssaa 1x` against
  the tier's own 2. Read the line's `ssaa Nx` back anyway — it is on the line so that an A/B varying it can be
  believed, and either half of a pinned pair going astray is the kind of thing that only shows there.
- `msaa=<0|2|4|8>` — **Testbed only**, and the newest of these (#298). How many multisample samples the scene target carries; ignored above `ssaa` 1, where the supersample resolve already averages geometry edges. It exists because **both quality rungs below `High` run at `ssaa` 1 and therefore carry all eight samples**, which nothing had ever charged for. The `[fps]` line prints `msaa Nx (asked M)` — the count the target was **actually created with** beside the one requested, because a driver may clamp a sample count silently and a sweep whose halves are secretly identical is trap 8 in another costume. Measured on the reference desktop at 3840×1600, `ssaa=1`: 8× → none is 1.12 ms on the mountain, 0.61 meadow and 0.58 neon city, and **8× → 4× is free everywhere** (0.04–0.07).
- `render=<height>` — **Game** (#801): the Resolution row as an argument, the 3D drawn at that height and the display's aspect, the UI native; `0` is native. Applied, never written. **On GamePi pass `render=0` for a native figure**: with nothing chosen the Pi's Auto may step to 1280×720 mid-run; the `[fps]` line prints `render WxH` after the back buffer's size.
- `potato` — **the Windows Game** as the Raspberry Pi's renderer for one run (#808): the Potato path and its nine effects, compiled for DirectX. For LOOKING at the Pi's picture on a desktop - it agrees with GamePi's to 1/255 on the sky and the horizon - and never for timing it: a desktop GPU rasterises the Pi's shaders, it does not cost what V3D costs. The run prints a fourth `[build]` line for the effects it drew with. Everything in the next entry works under it.
- `rims=<pixels>`, `fins=<pixels>`, `upscale=<bilinear|soft>`, `ballflat` — **GamePi only** (#804), the Potato path's anti-aliasing as arguments: the balls' rims (on at 1 by default; `rims=0` is the frame without them), the fins of the island's, the plate's and the gun's outlines (on at 1 by default too, since the third cut; `fins=0` is the frame without them), the scale-up below native through the cubic B-spline, and the balls drawn unlit - the floor under any cheaper ball shader, which is how their shading was priced at 4.8 ms of Girandole's native frame. `fins=` also builds the fins at load. `finsall` (with `fins=`) hands the GPU every fin of a mesh instead of the ones the CPU chose for this eye - the first cut, +1.05 to +1.43 ms on the Pi - so the choice can be measured against it; `finsless=<concave,wheels,offset>` leaves out the concave creases' fins, the wheels' or the fins' depth bias, so each of those later parts can be priced apart. **GamePi runs on Windows through DesktopGL** (`dotnet build GamePi\GamePi.csproj`), which is where its picture is judged; what a change costs on the Pi's V3D only the Pi can say, and for a shader `V3D_DEBUG=shaderdb ./BS3D ...` (with `MESA_SHADER_CACHE_DISABLE=true`) prints every program's instruction count as it compiles - a figure with no run-to-run noise in it.
- `rscale=<0.25..1>` — **Testbed only** (#298). Render the scene at this fraction of the back buffer and magnify it back; ignored above `ssaa` 1. The `[fps]` line prints the target's own size beside it, which is what to read back. **It is the only lever that moves the cavern, the dream and the big top**: those three shade a backdrop the size of the back buffer and scale it up (#155) — trap 7 — but that path runs only *above* `ssaa` 1, so below native they draw into the smaller target like everything else. Measured on the reference desktop at 3840×1600: 0.85× saves 0.59–1.05 ms and 0.75× saves 0.92–1.63 across mountain/cavern/neon/meadow. It **stacks with `msaa=`**, 88–95 % additively. Its `rscale=1` column reproduced the `msaa=8` column of a separate sweep to within 0.02 ms on all four scenes, which is the cheapest consistency check either sweep has. **⚠ It is an instrument, not a candidate:** the owner ruled on 2026-08-28, with those figures in hand, that the game always renders at the display's native resolution and **no quality tier may ever lower it** — a tier drops effects, not pixels. Sweep it freely; never ship it. What it is genuinely good for is the question this section's last paragraph asks — whether a pass is pixel-bound — **downwards**, where `ssaa` can only ask upwards, and on the cavern, the dream and the big top `ssaa` cannot ask at all (trap 7).
- `fpscap=<n>` — present immediately but never more than N frames a second (see the section on it below).
  **Both executables**, the Game's since #270. This is what makes a reading a frame cost; a vsync-capped
  number is a bracket, not a cost, and trap 10 is what that has already cost once.
- `scene=<city|sea|savanna|desert|mountain|meadow|neon|forest|space|dream|cavern|moon|outback|tropical|volcano|mars|storm>`, `sky=<1..22>` — pin the backdrop. The scene names are
  the Testbed's, so a script written against one executable drives the other.
- `play` — skip the front end into the **first** level, and `level=<n|name>` into any other (its 1-based place
  in the whole set, 1-140, or its name: `level=Colossus`, `level=11`; the title bar shows that number for a
  campaign level, and numbers an Extras level within the Extras, 70 less). **The front end is not
  the game**: it has no cluster, no gun, no HUD and no simulation, and `docs/game-shell.md` names that blind
  spot for the adaptive probe too. A backdrop that clears 75 FPS empty says nothing about the same backdrop
  with 959 balls hanging over it, which is what #166 and #167 were each left unable to answer.
- **Measure in a WINDOW.** Four back-to-back `fullscreen` runs took the owner's desktop down hard on
  2026-08-22 — a Windows 11 machine whose card runs at a reduced power limit, and which never did this under
  Windows 10. Nothing needs fullscreen: `logfps` reports the size it measured at, so a windowed figure is
  reproducible as long as the size is quoted beside it, and `shot=` saves the game's own back buffer whatever
  that size is. Quote the resolution with every number — they are not comparable across resolutions.
- `preview=<n|name>` — pin the map the **front end** hangs, named exactly the way `level=` is. The front end
  is not empty since #249 and its camera is framed for whatever is hanging since #254 — a small map is
  watched from a different stand-off than a big one, and once a cycle the lens flies in at it — so two
  front-end runs that did not pin the same preview measured two different scenes from two different places.
- `balls=<beach|bubble|marble|wool|metal|ice|gem|plasma|lava|porcelain>` (`vinyl` is `beach`) — pin what every
  ball is **made of** (#258), overriding what each level file names, and `colourcue=<motif|none>` whether its
  colour's figure is painted on (`motif`, each style its own set, is the default and what a player gets). It
  is the *map* that decides the style, so a run that did not pin it measured whatever the level was authored
  in, and two styles are a real difference: the bubble puts its shell out **twice** (two walls, opposite cull
  modes) and the ice runs a crack net of 1233 slots. In the Game at `Ultra`, 3840×1500, Girandole's 1204 balls,
  against the vinyl with the cue on (8.50 ms): bubble **+1.82 ms**, ice **+1.28**, plasma −0.90, the other six
  within the Game's noise of 0.3 ms (#1215). Both arguments are Testbed `alt=` dials too, and alternated they read
  what one form a process reads, within 0.02 ms (checked on the vinyl, the bubble and the ice, the cue on and
  off). ⚠ The Game's frame drifts between sessions (Girandole's vinyl 8.32 to 8.61 ms), so pair each run with a
  vinyl run of its own round, and a build or another agent's game beside a run loads it unseen: drop a run whose
  seconds spread more than about 0.6 ms. The whole table, its cameras and its method: "Cost" in
  `docs/rendering/ball-styles.md`.

## The Testbed measures too, and it is the one that can aim

`logfps` is the Testbed's as well now (#151), writing the same `[fps]` line, so `benchmark.ps1 -Exe …\Testbed.exe`
works unchanged. Before that the Testbed's only frame-rate line came out of `autoshoot`, which fires a ball a
second to produce it, and the overlay's own counter stops advancing while the overlay is hidden — which a
benchmark run does. **An argument the Testbed does not take, or a value out of its range, starts nothing**: the
run says each one on an `[args] Refused` line and exits with 2, and `benchmark.ps1` throws with those lines. Put
`checkargs` beside a long line to have it read and checked without a run.

What the Testbed has and the Game has not is `campos=x,y,z` / `camtarget=x,y,z` — a **fixed** camera. The
Game's front end orbits, so its absolute figures are one arc of an orbit (above); pin the camera and an A/B is
the same pixels twice. It also has `width=`/`height=`, and `ssaa=` up to 4: 1600×900 at ssaa 4 shades 23.0 Mpix,
within 7 % of fullscreen 3840×1600 at ssaa 2, so a small window can carry a 4K-class `High` load. That matters
because at 1600×900 ssaa 2 the reference desktop runs the arena view at ~550 FPS, which measures what the CPU
can submit and nothing about the frame.

- `arena=<list>` — which members of the arena are drawn: `cap`, `drum`, `pit`, `rims`, `glass`, plus `all` and
  `none`, comma-separated, a leading `-` removing. `arena=all,-cap` is the form an isolation wants. The `[fps]`
  line names the surviving members for the same reason it names everything else on it. **⚠ A run that isolates
  the arena (`arena=` not `all`, or `capprobe=`, on the line or in any `alt=` variant) draws the environment
  first** in every window (`envorder first` on the `[fps]` line, #1098): the island's depth, laid before the
  environment, is the members drawn, so taking the cap out under it would also give back the ground the cap
  hides, and the cap would read as a saving. `envorder=island` pins the depth back on for a reader who wants the
  member's price in the shipped frame, ground included. #151's whole answer came
  out of this one argument — the stone cap is ~80–88 % of the arena's cost at a play camera on both classes of
  machine, and the translucent drain everyone suspected is nothing. **⚠ The members are a flags enum, so the
  `[fps]` line's arena field is itself comma-separated** (`arena Drum, Pit, Rims, Glass`): a harness regex that
  stops the field at the first comma silently matches nothing on every multi-member run, and reports it as "no
  output" rather than as a parse failure. That cost a whole sweep here before the logs were re-read — and
  re-reading them was enough, because the readings were in them all along.
- `alt=<pins>;<pins>;…` — draw the scene a **different way on every `[fps]` window**, cycling the listed
  variants. **A variant is a little command line** (#374): a comma-separated list of the same `<dial>=<value>`
  pins the arguments themselves use, so there is no second vocabulary —

  ```powershell
  alt=scene=meadow;scene=savanna;scene=forest      # a backdrop sweep in ONE process
  alt=ssaa=1;ssaa=2;ssaa=4                          # the pixel-count discriminator below, in one process
  alt=arena=all,capprobe=0;arena=all,capprobe=6     # #151's own sweep, in the general spelling
  alt=all;all,-cap;none                             # the old arena-only spelling, still read
  ```

  The dials are `arena`, `capprobe`, `scene`, `sky`, `balls`, `ssaa`, `msaa`, `rscale`, `detail`, `exposure`,
  `nopost`, `aurora` (the aurora's layers, #1027: `aurora=all/-farstand`, `…/-nearstand`, `…/-sky`, `…/-wood`, and
  the grids, collars and snow), `cavern` (#1029: `cavern=all/-rock`, `…/-formations`, …), `meadow` (#1028: `meadow=all/-field`, `…/-farring`, `…/-plants`, …), `mountain` (#1035: `mountain=all/-range`, `…/-snow`, …), `forest` (#1099: `forest=all/-spruces`, `…/-leaves`, `…/-woodshadow`, and since #1102 `…/-floor`, `…/-farring`, `…/-bank` apart), `mars` (#1102: `mars=all/-ground`, `…/-bake`, `…/-moons`, …), `outback` (#1102: `outback=all/-formations`, `…/-spinifex`, `…/-sunbake`, …) and `volcano` (the volcano's layers, #540: `volcano=all/-plume`, `…/-jets/-glow`, `…/-ash`,
  `…/-terrain`, and since #1037 `…/-planting`, `…/-country`, since #1038 `…/-steam` — `/` separates them because `,` separates pins). The rest of the list (`fardetail`, `shadowmap`, `cityreflectreach` and more) is in
  `docs/testbed/capture-and-measurement.md`. **Every dial is a plain argument too**, so what all variants share, and none of
  them moves, goes on the line once. **⚠ A dial a variant does not name keeps the last variant's value, the line's own value lost once
  a variant has moved it**: `finemeshes=1 alt=finemeshes=0;shafts=0` draws `finemeshes=0` in every window, and
  nothing on the `[fps]` line says so. Once one variant names a dial, name it in all of them. **Twelve are the exception**, those the
  Testbed has no other option for: `fardetail`, `shadowmap`, `cityreflectreach`, `cityreflectsteps` and the eight scenes' layers. Named on
  the line, each is a pin every variant starts from and goes back to, a variant's own wins in its window alone, and the `[fps]` line
  names them (`pins fardetail=1 shadowmap=8192`). So give the line or every variant `volcano=all` when one of them takes a layer out, or every cycle
  after the first measures the frame without it — which is how #540's first probe run read seven variants alike. **A dial must leave nothing behind
  at a switch**, or the window after it measures the transition: `nooverc` is no dial for exactly that (the overcast lerp carries across),
  and a scene switch snaps its weather instead of fading it. The run prints its plan on an `[alt]` line, and a
  variant that is not exact refuses the launch, so a mistyped pin cannot quietly turn a sweep into one build measured twice —
  which would read as "the change costs nothing".

  Every `[fps]` line ends with `variant <spec>` in your own words, and the switch happens after the line is
  written so no window is a mixture of two. **The next window opens only once the GPU has drawn the variant
  before** (trap 16: the CPU is about 38 frames ahead of it), and the line says how long that took, `settled
  after <n> frames`; a cycle therefore takes about half a second a variant longer than its windows. **This is the only way the APU can be measured** (trap 14): the variants share one process,
  one clock and the same neighbours, so what is left between two readings a second apart is what the two
  variants cost. Analyse it **paired**: group the readings into whole cycles, take each variant's difference
  from the baseline *within its own cycle*, then median those differences — and report **how often the sign
  held**, not only the size. Real effects come out cheaper in 92–100 % of cycles; noise sits at 42–71 %, and
  that column is what tells the two apart when the machine is drifting under both.

The measurement is wall-clock and cannot split CPU from GPU (MonoGame exposes no GPU timer queries). The cheap
discriminator is to run the same pin at two `ssaa` values: if the frame time does not scale with the pixel
count, the candidate is CPU- or draw-call-bound and turning pixel work off will not help it. **That
discriminator is now one run**: `alt=ssaa=1;ssaa=2;ssaa=4` puts all three under one clock.

**Both `[fps]` lines carry the frame time beside the rate since #374** (`[fps] 148.9 (6.72 ms) — …`). Quote the
millisecond figure, not the rate: every number in `docs/` and the journal is in milliseconds, and converting by
hand is an arithmetic step between the instrument and the record. Measured that way on the reference desktop
(6900 XT, meadow, dome 13, `nopost`, fixed camera, 1600×900, `fpscap=400`, nine cycles, medians): **ssaa 4 =
6.69 ms, while ssaa 1 and ssaa 2 both sit on the 2.5 ms cap** — i.e. cheaper than the cap, which is what a
capped reading means and not a cost. Under `fpscap=150` all three read the cap and the sweep says nothing:
**set the cap under the frame rate you are trying to measure, or the instrument measures itself.**


## `fpscap=N`: measuring without leaving the card flat out

`nocap` is what turns an FPS reading into a frame cost. In a cheap scene it also leaves the GPU rendering
thousands of frames a second. The desktop's hard resets (#250, August to October 2026) were blamed on that,
wrongly. Capped runs, builds and an idle machine tripped them too, and each one left `Kernel-Power 41` and
`EventLog 6008` and nothing else. The cause was the power supply, which the owner replaced on 2026-10-14. So a
benchmark needs neither permission nor a cap to be safe: the cap is a measuring tool.

The instrument is `fpscap=N`, and **both executables have it** — the Testbed's `TestOptions.FpsCap` since
#250, the Game's since #270, which needed it because the Game is the only one that can load a **level** and a
vsync-capped level can only ever say "dearer than one refresh" (trap 10 above). It presents immediately, so nothing
quantizes the reading, and idles out the rest of each frame's period, so a frame **cheaper** than the cap never
runs away while a frame **dearer** than it is never delayed and still reads its true cost. Set the cap under
the frame rate being measured — at 150 anything dearer than 6.7 ms comes out exact — and read the plateau
itself as "cheaper than this", never as a cost. It implies `nocap`'s presentation, and the `[fps]` line carries
`(cap N)` so a capped run cannot be mistaken for a free one later.

The idle is a **spin**, never `Thread.Sleep`: at Windows' default 15.6 ms timer resolution `Sleep(1)` returns at
the next tick and costs about six milliseconds, which measured a 300 FPS cap down to 143 and a 400 FPS cap to
209 — the instrument reading its own idle. Spun, the plateau sits exactly on the cap (60.0, 200.0, 300.0
measured flat).

**One agent on the GPU at a time.** Two agents work this repo on the same desktop; a `BS3D.exe` belonging to
the other one was alive through the runs above, which both doubles the load and invalidates every number.
`Get-Process BS3D, Testbed` before a sweep, and say in `docs/agent-notes.md` that you are taking the card.

## Reference numbers

Front end, windowed 1600×900, vsync off, dome 13, **integrated Radeon (Ryzen 7 5700U)** — the reference APU, the class of hardware the tiers
exist for (the weakest machine on the desk is now a Ryzen 7 2700U whose `Low` costs 1.6–2.0× this one's: "The weakest
notebook" in `docs/game-shell/quality-measurements.md`):

| Scene | High (ssaa 2) | Medium (ssaa 1) | Low |
|---|---|---|---|
| neon city | 36.4 FPS / 27.5 ms | 95.6 | 103.7 |
| city | 43.4 / 23.0 ms | 108.0 | 119.2 |
| mountain | 52.3 / 19.1 ms | 80 | — |
| desert | 59 / 16.9 ms | 92.8 | — |
| savanna | 60.3 / 16.6 ms | 105.2 | — |
| meadow | 64.6 / 15.5 ms | 119 | — |
| sea | 68.5 / 14.6 ms | 125 | 124.5 |

The city rows are measured **after** the front-to-back sort (20 s runs; they read 9.9/30.0/43.4 and
13.1/38.4/55.4 before it — see "Drawing the city near to far" in `docs/rendering.md`); the terrain rows predate
it and are unaffected, there being no city in them. The five terrain scenes are within 15–19 ms of each other
and never needed a tier. The two city scenes are still the dearest, and `docs/game-shell.md`'s "The quality
tier" section has the block-by-block breakdown.
