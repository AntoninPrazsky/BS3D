# Other drivers: WARP, the D3D11 debug layer and numbers that are not numbers (#1252)

Part of [Rendering](../rendering.md).

The game has been drawn on an RX 6900 XT, an AMD APU, a GTX 1060, a GTX 1650 SUPER and the Pi's V3D, and never on an Intel GPU, which is what many a player's laptop has. No Intel machine is on the desk, so the Game carries two levers that put its Direct3D 11 device somewhere stricter than the Radeon's driver, and a script that collects what the stricter place says.

## The two levers

Both are launch arguments, set on MonoGame's statics before the device is made (`BS3DGame.AskForStrictDevice`), and both say so on a `[gpu]` line. The OpenGL builds (GamePi, GameAndroid) ignore them.

- **`warp`** makes the device on **WARP**, Microsoft's software rasteriser (`GraphicsAdapter.DriverType.FastSoftware`): a second, complete Direct3D 11 implementation, written to the specification rather than to one vendor's hardware, on any Windows machine. A frame takes the CPU's time: the City's menu at Low in 960x540 draws at about 17 FPS on the desktop's Ryzen 9 5900X, where the Radeon holds the display's 75 Hz cap.
- **`d3ddebug`** asks for the **D3D11 debug layer** (`GraphicsAdapter.UseDebugLayers`, WindowsDX's alone, so it is set by name and the OpenGL builds still compile). The layer checks every call against the specification and reports what it finds through `OutputDebugString`: input layouts that do not match the vertex shader's inputs, a texture bound for reading while it is a render target, a format a sampler or a blend cannot use, a resource leaked at exit. Those are the places where a lenient driver draws anyway and a strict one draws garbage, or ends the device.
  - ⚠ **The layer is Windows' optional feature "Graphics Tools"** (`d3d11_3SDKLayers.dll` on Windows 11; older systems carried `d3d11_1sdklayers.dll`, so the game looks for any `d3d11*sdklayers.dll`). Without it Direct3D refuses a debug device outright, so the run would end before its first frame: the game looks for the library first and, missing, says `[gpu] d3ddebug refused` and makes a plain device. Installing it takes an administrator: `Add-WindowsCapability -Online -Name Tools.Graphics.DirectX~~~~0.0.1.0`.
  - The two combine: `warp d3ddebug` is the layer over the software device.

## Collecting what the layer says

`Tools/d3d-debug-capture.ps1 -OutFile <report>` listens to `OutputDebugString` the way DebugView does, through the session's DBWIN buffer, with no debugger and no administrator. It counts every line one process (`BS3D` by default) writes and reports each distinct line once, with how many times and when it first came, errors first: a layer that objects to one draw objects every frame, and thousands of one line would bury the one that matters.

- ⚠ **Start it before the game**, or the messages of the device's creation are lost. It waits for the process, and stops when the process ends.
- ⚠ **A report without the swap chain's one warning (below) lost its beginning**: the layer says that line in every run, as the device is made. What it says once, it says there; a line that comes with every draw would still be read.
- ⚠ **One listener at a time**: close DebugView. A program started under a debugger sends its output there instead.

A run that photographs and listens (the scene and tier pinned, a scratch profile):

```powershell
Start-Process powershell -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File','Tools\d3d-debug-capture.ps1','-OutFile','C:\temp\city-ultra.txt'
Tools\quiet-capture.ps1 -Exe Game\bin\net10.0-windows\BS3D.exe -Arguments 'warp d3ddebug nosplash windowed width=960 height=540 quality=ultra scene=City sceneseed=1 mute logfps userdata=C:/temp/ud shot=25' -Shots 1 -Timeout 120 -OutDir C:\temp -Tag city-ultra
```

## What the check found (2026-11-26, v0.7.0's code)

The sweep: every one of the twenty-one scenes behind the main menu (`scene=<key>`, `sceneseed=1`; Neon City's key is `neon`), at Low and at Ultra, one frame each; the Potato path on the City and the Aurora; and `benchmarkplay` at Low and Ultra, the city's biggest level played by the benchmark's gun (shots, cuts, drops, the swarm), three frames each. 960x540 windowed, a scratch profile, through `quiet-capture.ps1`, on the desktop (Ryzen 9 5900X, RX 6900 XT).

- **On WARP every run drew and nothing threw**: 46 runs, every frame written, no exception or failure in any run log, and every frame a plausible picture of its scene (looked at on contact sheets). A WARP frame took 47 to 210 ms at Low and 90 to 465 ms at Ultra in that window (the last `[fps]` line of each run's menu orbit; the Aurora the dearest at Low, the Forest at Ultra), and the Potato path about 14.5 ms.
- **The noise hash rounds differently.** The `[hash]` probe (`HashRoundingProbe`, ["Terrain grids and mirrors"](../scenes/terrain-grids-and-mirrors.md)) reads `fused` on the Radeon and `unfused` on WARP (3104 of 4096 samples agree fused). The terrain's mirrors follow the probe, so the two draw the same land: the kind of difference the probe exists for, seen on a second implementation.
- **Under the debug layer, on the Radeon, the same 46 runs: no D3D11 error in any.** One warning in each, and it is MonoGame's, not the game's: `DXGI WARNING: IDXGIFactory::CreateSwapChain: Blt-model swap effects ... are legacy`. MonoGame's WindowsDX (3.8.5 and 3.8.6.1) makes its swap chain with a blt-model swap effect, which Windows 10 and 11 still support; flip-model presentation would be MonoGame's change to make, not this repository's.
  - The warning is also the proof the check can speak: a message from the layer, out of the game's own process, through the listener, on real data. A layer error would come the same way, as a line the report puts first.
- **What the layer calls INFO, and why it is no finding.** At Low (and in a few scenes at Ultra) thousands of lines a second read *"The Pixel Shader unit expects a Shader Resource View at Slot N, but none is bound. This is OK, as reads of an unbound Shader Resource View are defined to return 0."* A shader declares a texture a tier or a scene does not bind (the sun's shadow map with shadows off, a scene's own maps) and reads it behind a branch that is not taken. Direct3D 11 defines the read as 0 on every implementation, so a strict driver draws it the same. The report counts INFO lines by second and kind, and in the Savanna at Low, the run read that way, no object was made or destroyed in the steady seconds after the loading but three textures, once, about when `shot=` saved its frame: the per-frame hygiene of `BestPractices.md`, holding under the layer.
- **The effects the menu does not draw, under the layer: no error either.** Eleven more runs, each looked at: the victory fireworks (`celebrate`, Ultra and Potato), the floor's laser net in play (`level=Rope lasers`), the result page and its trophy cup (`result`), the campaign's finale (`campaigndone`), Help's ODD BALLS with its live balls (`help=4`, Ultra and Potato), the desert's chapter intro into play with the HUD (`level=Rope`, Ultra), a city level's intro into play at Low (`level=Icicle`), and Help's SCORING tab. The one warning in each is the swap chain's.

## A second driver: GCN 5 on AMD's legacy branch (2026-11-30, the v0.7.0 release)

The same menu sweep on the Ryzen 7 2700U's **Radeon Vega 10** (GCN 5, device `15DD`, driver 31.0.21921.1000 of 2024-08-19 — the branch AMD keeps for its pre-RDNA parts), the v0.7.0 release zip itself rather than a build: every one of the twenty-one scenes at `Low` and at `Ultra`, the Potato path on the City and the Aurora, `d3ddebug` with the listener, `nosplash windowed width=960 height=540 scene=<key> sceneseed=1 mute logfps shot=25`, a scratch profile, through `quiet-capture.ps1`.

- **44 runs, 44 frames written, no exception in any run log, and every frame a plausible picture of its scene** (looked at on contact sheets): a driver two architectures and a support branch away from the 6900 XT's draws the same game.
- **Under the debug layer: 0 D3D11 errors in all 44**, and the one warning is the same swap-chain line as on the 6900 XT. The INFO volume follows the tier as it did there (3–4 thousand lines at `Ultra`, 25–145 thousand at `Low`: the unbound-slot reads).
- `[hash]` reads **unfused** (3104 of 4096 agree fused), as on WARP and on the reference APU, and unlike the 6900 XT.
- The benchmark's own probe agrees (`benchmark` at `Low` and Potato, full screen 1080p): every tour's frame `Ok`, every HDR patch at `Low` finite.
- ⚠ **`[audio] no audio device ... (NullReferenceException)` in every run** was this machine, not the game: Windows listed no active playback endpoint (only a disconnected monitor's HDMI audio), and the game played on without sound as it says it does.

## A third driver: NVIDIA's Turing (2026-12-22, v0.8.0's code before its tag)

The same sweep on a **GTX 1650 SUPER** (driver 32.0.16.1088 of 2026-07-22, Windows 11 build 26300), a Release build of `main` at `996e88bb` (shader set `0c327888`): the twenty-one scenes at `Low` and at `Ultra`, the Potato path on the City and the Aurora, the effects the menu does not draw, and `benchmarkplay` at `Low` and `Ultra`, one frame each.

- **55 runs under the debug layer: 0 D3D11 errors**, and in each the one swap-chain warning. Every frame was written, no run log holds an exception, and every frame is a plausible picture of its scene (looked at on contact sheets).
- `[hash]` reads **fused** (4096 of 4096), as on the 6900 XT.
- **`nancheck=5` over the 42 menu runs at `Low` and `Ultra`: no texel that was not a number** in 5460 frames, 6.2 thousand million texels, the glare included.

## A pixel that is not a number

A shader that divides by zero, normalizes nothing or raises a negative number to a power draws a NaN. Which cards do it differs, because the specification leaves room: a sine may come back 0.0008 past 1.

**One such pixel was a black octagon half the screen tall.** The glare's pyramid averages the scene down to a thirty-second of its size and back up, and an average with a NaN in it is a NaN: one planted texel of a 2560x1440 scene became 27 140 of the 230 400 in the glare. The motion blur by itself spread it over up to 13 pixels where something moved fast.

- **The barrier is `Finite()` in `Finite.fxh`**, `min(max(x, 0), 1000)`, at the three passes that spread the scene: the glare's bright pass, the downsample (the defocus's first step) and every tap of the motion blur. The bad pixel stays one black pixel. **A new pass that reads the scene into more than one pixel takes it through `Finite()` too.** The limit is ten times the brightest the game was measured to draw (96, the victory fireworks at Ultra; the scenes alone reach 22).
- ⚠ **Never `isnan()` or `isfinite()`: the compiler takes them away without a word** (`isfinite(x) ? x : 0` compiles to a `mov`). `max` stays, and Direct3D defines `max(NaN, 0)` as 0.
- ⚠ **`saturate()` round a sine is taken away too.** The compiler holds `sin` and `cos` to be within 1, so `saturate(0.5 + 0.5 * sin(x))`, `saturate(1 - abs(sin(x)))` and `max(.., 0)` round either vanish, and a `pow` with a fractional exponent gets the hair under zero. Two places had the guard in the source, one with a comment saying why, and neither had it in the program. **A limit above zero stays: `max(.., 1e-6)`.** `python Tools/shader-sine-guards.py` finds them: it compiles every entry point (400 programs, about two minutes) and walks the bytecode with the range each register can hold. It named nine in the shaders as they were (the gravity ball, the marble, the wormhole twice, Potato's dream sky) and none now. A `pow` with a small whole exponent is multiplies and needs no guard.
- ⚠ **With MSAA an interpolated 0 to 1 is not in 0 to 1.** A pixel a triangle covers but whose centre it does not is shaded at that centre, outside the triangle, so a power of a texture coordinate needs its `saturate` (`Flame.fx`).
- A floor that keeps a `normalize` off zero must have a square the GPU keeps: 1e-20 squared is under float's smallest normal number and Direct3D flushes it to zero (`RELIEF_FLOOR_LEAST` in `Noise.fxh`).

### Counting them: `nancheck`

`nancheck` (every tenth frame), `nancheck=<n>` (every n-th) and `nancheck=plant`, in the Testbed and the Game. The whole HDR scene is read back before anything reads it, and so is the glare made of it; the first twelve faulty frames are reported with the place and the value, and every twenty looks a summary:

```text
[nan] frame 1: 1 of 3686400 texels are not finite, the first at 1280,720 of 2560x1440: NaN NaN NaN 1
[nan] 20 frames, 73728000 texels: 0 not finite in 0 frame(s), 0 in the glare; 0 negative (least 0), brightest 3.4
```

- **`plant`** draws one NaN into the middle of every frame's scene: the check seen to fire, and a picture of what one bad texel does to a pass.
- Negative light is counted beside it and is no fault: the barrier stops it at the glare.
- An instrument: a look takes tens of milliseconds. Potato's path has no HDR scene and ignores it. It does not read the shadow maps, the velocities, the cloud and the sky's own targets or a mirror's: a NaN made there is seen once it reaches the scene.

**The count (2026-12-02, RX 6900 XT and WARP): no texel that was not a number.**

About 23 900 frames, 43 thousand million texels, some before the guards and some after:

- **The Testbed**: every scene from ten cameras and samplings (ssaa 1 and 2, `rscale=0.6`, straight up, straight down, far out, under the island), 1280x720; the ten ball materials over the maps of every special kind.
- **The Game on the Radeon**: every scene behind the main menu at Low and at Ultra; the victory fireworks, two bomb chains, a line loss with the laser net, the benchmark's gun on the city's biggest level, the finale and Help's balls, all at Ultra.
- **The Game on WARP**: every scene behind the menu at Low, the benchmark's gun at High, and the gravity ball with marble at Ultra.

So the guards above are for a card that was not here. What was there: **light under zero**, a few texels a frame at ssaa 1 in the meadow and the aurora (down to -0.14 on the Radeon and -0.19 on WARP); on the GTX 1650 SUPER in the aurora (-0.32), the cavern (-0.30) and the meadow (-0.11), at `Low` alone, one to nine texels in a whole run. It draws as a dark speck and was not traced.

### Gradients inside a branch

A `ddx`, a `ddy` or a `tex2D` is undefined where the four pixels of a quad take different ways. In the 252 pixel programs' bytecode (764 gradient operations) one place is left where they can: the ceiling glass's exit facets (`GlassPS`). The source takes their footprints before the branch and the compiler moves them into it, so along the seam between two exit faces a facet's edge may be softened over a wrong width. Nothing else depends on it, and flattening the branch would cost every glass pixel. The palm's and the rig's are moved the same way, and harmlessly: what they branch on is one value across a triangle. Potato's `FxaaPS` samples a texture with one level after an early return, where the gradient picks nothing.

## What the check cannot say

- **It is not an Intel GPU.** The layer checks what the game asks of Direct3D, and WARP draws it a second way, but neither runs an Intel driver's own shader compiler, where a vendor's bugs live. A run on a real Intel machine stays the only proof of that, and `d3ddebug` there adds nothing the Radeon's did not: the layer's checks are the runtime's, not the driver's.
- **OpenGL is not covered.** GamePi and GameAndroid draw through MojoShader's GLSL, checked by their own builds ([The shared effects on OpenGL ES](opengl-es.md)), not by this. GLSL leaves `max()` of a NaN to the driver, so there `Finite()` is likely to help and not certain to.
- **A frame was looked at, not compared.** The sweep's frames were judged as plausible pictures of their scenes on contact sheets, not diffed against the Radeon's.
