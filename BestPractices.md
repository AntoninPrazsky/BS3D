# Best practices

What a full-codebase performance-and-comments review (July 2026) established, written down so new code
follows it from the start instead of being fixed to it later. Every rule here earned its place: each one
names the incident that taught it, in this codebase, and most were verified by measurement — applying the
lot took the Testbed's dense stress map (`Dense20x10x15`, 3000 balls, `autoshoot nocap`) from ~242 to
~294 FPS on the development laptop with zero visual change.

The scene-specific lore lives in `CLAUDE.md` and the documents it points at — the winding conventions in
`CLAUDE.md` itself, colour management and the cloud architecture in `docs/rendering.md`, the per-scene dials
in `docs/scenes.md`. This file is the *general* discipline for frame-loop code and shaders.

## 1. Effect parameters and techniques are looked up once, at load

MonoGame's `Effect.Parameters["name"]` hashes the name on every call and `Techniques["name"]` walks the
techniques comparing strings. Measured for 3.8.5 on the desktop, with `InstancedModel.fx`'s names (198
parameters, 59 techniques): **about 25 ns a parameter, 75 ns a technique**. A lookup at load is fine, and one
left in a draw is a habit to keep out of new code rather than a cost to hunt in old: a frame's worth only shows
where it multiplies (the worst case found: `SetLightTint` re-tinting ~9 renderers every frame through the shared
effect, ~54 lookups).

- **Cache `EffectParameter`/`EffectTechnique` references in fields, resolved once at load.**
  `InstancedModelRenderer.InitializeEffect` and `CloudField.ApplyTo` (a per-`Effect` slot cache that
  preserves null-skip semantics for shaders declaring only part of the field) are the two patterns to copy.
- **Set never-changing values exactly once, at load.** A parameter's value persists on the effect between
  frames — re-sending a compile-time constant (`GlareThreshold`, `Exposure`, trail widths…) every frame
  buys nothing.
- **Keep texture parameters and texel sizes per-frame** (through the cached references): render targets
  are recreated on every resize/fullscreen switch, and a cached *value* would go stale where a cached
  *reference* cannot.

## 2. GPU state objects are native resources — never `new` one per frame

`DepthStencilState`, `SamplerState`, `BlendState` and `RasterizerState` wrap native D3D11 state objects
and are finalizable. Constructing them per frame is a steady leak of finalizer-queue objects and native
state creation — `SkyDome.Draw` was making three of them every frame, in all three executables, for years.
The framework's cached statics (`DepthStencilState.Default`/`.None`, `SamplerState.LinearClamp`,
`BlendState.AlphaBlend`…) express nearly every combination the project needs; a custom state that is
genuinely needed gets built once and kept in a field.

## 3. No managed allocations in the frame loop

GC pressure is frame hitches. The offenders found were all small and all per-frame, which is exactly the
kind that accumulates unnoticed. **The Game measures it**: under `logfps` an `[alloc]` line follows `[fps]` with
the frame thread's bytes a frame over that second and the gen0 collections it caused; between events it should
read a few dozen bytes. The offenders:

- **Iterator methods (`yield return`) allocate their enumerator on every call.** `SkyLitRenderers()` was
  fine when it ran on dome switches; the overcast lerp made it per-frame and the allocation went with it.
  The fix that survives renderer recreation: fill and return one reused `List<>` field, keeping the method
  the single source of truth (no rebuild bookkeeping to forget).
- **It happened a second time, in the same shape, and this rule was already written down (#381).**
  `BallsMap.GetNeighboringCells` was a `yield return` walked once per landing until #70 let the aim preview
  ask the identical question — from then on it ran once a frame from `TryFindEmptyCellNextTo` and, whenever
  the first ring was full, from `TryFindEmptyCellInSecondRing`, whose walk is **nested**. Measured on a
  13×13×34 field: **104 B per walk, 1 456 B (14 enumerators) per frame** in the both-rings-full case, and
  nothing in the frame said so. **What to take from having it twice:** the danger is never the iterator, it
  is a *caller* moving to the frame path — so when a per-event method starts being asked every frame, that
  is the moment to look at what it allocates, and the review is of the new call site, not of the old method.
  The fix was a `Span`-filling method with a small struct enumerable over it (`NeighboringCells`), which
  suits a fixed, tiny, reentrant answer better than a reused `List<>` field would: the second-ring walk is
  nested inside the first, and one shared buffer would have been clobbered by its own inner loop.
- **String building belongs behind the change, not the frame.** The FPS overlay built `"FPS: " + n` every
  frame for a value that changes once a second.
- **A `params` array is an allocation the call site does not show.** `GraphicsDevice.SetVertexBuffers` takes
  `params VertexBufferBinding[]`, and every instanced draw passed its two bindings inline, so each draw built a
  new array: about seventy-five a frame, **4.2 KB a frame on an idle main menu and 2.3 to 4.2 KB in play**, all
  but a sliver of the frame thread's steady allocation (an allocation-tick listener named the type; 2026-10-17).
  `InstanceBinding.Set` reuses one array (MonoGame copies the bindings out of it), and a source test refuses any
  other caller. After it: 24 B a frame on the menu and 27 to 100 B in play between shots.
- **A method group handed over is a new delegate every call, and an enum's `ToString` boxes it.** After the
  `params` fix the Game still allocated 88 B a frame in play (scaling with the frame rate: 6.4 KB a second at
  72 FPS, 12.7 KB at 145), and the allocation-tick listener named both (2026-10-25): the shadow casters passed to
  `SceneRenderer.DrawShadowMaps` as `DrawShadowCasters`, a fresh 64-byte `Action<Matrix>` each frame, and
  `ScreenshotWriter.Service` labelled with `_scene.ToString()` on every frame for a shot almost never due, 24 B of
  boxed `SceneKind`. The delegate is built once (`_drawShadowCasters ??= DrawShadowCasters`), and `Service` takes the
  scene and spells it only when a shot is due; both executables had both. After it: 0 B a frame in play and on the
  menu; 40 to 72 B a second remain, flat whatever the frame rate, so no frame's.
- **A lambda that captures a parameter costs its closure on every call, even one that returns before reaching
  it.** C# makes the closure object where the captured variable comes into scope, and a parameter is in scope from
  the method's first line. `CavernBackdrop.StartDetail` is asked every frame and returns at once once its build has
  started, but its `ContinueWith` lambda captured `fine`, so the cavern allocated **48 B a frame** in play on every
  tier (2026-10-27, #1026: the `[alloc]` line read 48 B in the cavern against 4–9 B everywhere else, and an EventPipe
  trace's AllocationTick named `<>c__DisplayClass` under `CavernBackdrop.Meshes`). The lambda moved into a method of
  its own (`BuildDetail`), called only when a build starts. A capture declared inside the guarded block is safe
  (`Prepare` does that); a captured parameter or a local declared above the guard is not.
- Watch also: LINQ in Update/Draw, other `params` methods, boxing structs through interfaces. None were found hot —
  keep it that way.

**One knowing exception, bounded and written down so the next reader finds the exception rather than the
violation.** `SoundEffectInstance.Apply3D` allocates inside the framework — MonoGame calls SharpDX's
allocating `Calculate` overload, and the allocation-free one is not reachable from game code. Measured at
~430 B per call (mono into stereo). It is accepted because it is bounded to **one call per sound event and
never per frame**: a handful a second in play, and — from the fireworks' own constants, two calls per shell —
a peak of ~28 a second through the 2.2 s opening barrage, settling to ~12/s and then ~4/s, about 390 calls
over a whole 60 s display; and the unused balls' volley at a clear (#881), one shot sound a ball, at most one a
`SpareVolley.MIN_INTERVAL` (40 a second) and for at most its `MAX_SECONDS` (2.2 s). That bound is the whole of its safety, and it holds only while nothing tracks a
*moving* emitter —
the moment something calls `Apply3D` every frame to follow a source, this becomes a per-frame allocation
like any other and the rule applies again. `ProceduralAudio.Speak` is the only call site in the process,
deliberately, so there is one place to check.

## 4. No console I/O on load or gameplay paths

A console `WriteLine` with an attached console is a synchronized, formatted OS call — around a millisecond.
`BallsMap.PutBallAt` logged every placement: ~3000 lines on a dense map load (seconds of Debug load time)
and one line on every landed shot, mid-gameplay. `SerializeAsJson` dumped the entire serialized map to the
console on every save, in Release too. `BasicCamera3D.MoveCircular` wrote four lines per frame while the
free camera orbited, distorting every orbit-related perf observation made on this machine.

Diagnostics that are worth keeping go behind an opt-in flag or a once-per-second throttle. `#if DEBUG` is
not the answer — Debug is the configuration development actually runs in.

## 5. One input snapshot per device per frame

`Keyboard.GetState()` rebuilds the state from the platform key list on every call; `GamePad.GetState()` is
a real XInput OS query. Beyond the wasted calls, two reads in one frame can *disagree* about a key pressed
between them — and if edge detection (pressed-this-frame) compares against a different snapshot than the
one the action read, an input can be double-fired or lost.

Take one `KeyboardState`/`MouseState`/`GamePadState` snapshot at the top of the frame and pass it down
(the Game's `Update` → `UpdateInput`/`UpdateAim` is the pattern). Found and removed: nine keyboard queries
per frame in `CameraInputHelper`, double pad polls in both the Testbed's and the Game's frame.

## 6. Matrix composition in per-instance loops

Composing `rotation × Matrix.CreateTranslation(p)` is a full scalar 4×4 multiply (64 mul + 48 add) plus a
second matrix construction — and `R × T` is *exactly* `R` with its fourth row set to the translation,
because R's fourth row is `(0,0,0,1)`. In a once-per-ball-per-frame loop (3000 balls on the stress map),
build the rotation once and write `world.M41/M42/M43 = p.X/Y/Z`. Bit-exact, not an approximation. The same
applies to `Identity × T` (just use the translation) and to any orientation known to carry zero translation
(`Matrix.CreateWorld(Vector3.Zero, …)`) — but say so in a comment, since the substitution silently breaks
if someone later gives the orientation a translation.

## 7. Shader work a scene never uses goes behind a `[branch]` on a uniform

A branch on a **uniform** is non-divergent — every pixel takes the same path — so it costs almost nothing
on DX11 and is derivative-safe as long as no `ddx`/`ddy`/`fwidth`/implicit-gradient sample sits inside it.
Two cases found:

- `CityPS` computed the entire neon block (~7 hashes per pixel) on every city pixel and lerped it away by
  `CityNeon = 0` — in the *default* scene. Now `[branch] if (CityNeon > 0.0)`, with the plain-city defaults
  in the else path and the lerps kept inside so a fractional `CityNeon` stays bit-identical.
- `CloudSunlight` evaluated eight hash calls per lit pixel only to multiply the result by a coverage gain
  of zero in the MapEditor (which then never set the cloud uniforms; today the same zero stands wherever
  no deck is drawn). One early-out line.

**But a branch not taken still costs its registers.** The GPU allocates a program for its widest path, so a big
optional block behind a uniform branch lowers the occupancy of every pixel the program shades, taken or not, and a
pixel-bound pass pays it. `Acacia.fx` draws every plant, and three blocks of noise octaves went into its one program
behind uniform branches: the stone (#777), the bark's relief (#980) and the straw (#971), each for one kind of bucket.
On the reference APU at `Low`, where none of the three is drawn, compiling them out of the plain program
(`AcaciaShade`'s literal flags, one technique per block, #1028) took **1.95 ms** off the meadow and **1.41** off the
savanna, and nothing off the desert, which draws no plants through it. So when a block is big and only some draws
take it, give those draws a program of their own (the `MeadowReduced` pattern: one body, literal flags) rather than a
branch in the program everything else runs.

**And a `clip()` behind a branch not taken still costs the early depth test.** A program that may discard writes its depth only
after it has run, whatever the branch decides, so nothing it draws is turned away by its own draw. The leaf cards' cut sat in the
plants' one program too, and every trunk, bush and boulder was shaded in full behind whatever hid it. A program of its own for the
cards (#1299) took 0.35 ms off the forest and 0.37 off the savanna on the desktop at High, with the picture the same to the pixel. So **the cut is the first
thing to give a program of its own**, and where the cut things themselves lie many deep, lay their depth first
(`docs/rendering/plant-programs.md`).

The counter-lesson matters equally: know *why* a "branchless on purpose" comment exists before overruling
it. Both of these functions sit near derivative-driven code, and the original comments guarded real
derivative-coherence concerns — which a uniform branch does not violate, but a data-dependent one would.

## 8. Comments are load-bearing — keep them true

This codebase's comments carry the *why*; a wrong one actively misleads, and the review found several that
would have re-taught documented mistakes:

- The launch-smear field comment said "brightest and widest at the muzzle" — the exact bug the feature's
  history records being fixed, stated as the design.
- `CreateGridMesh`'s doc said "16-bit indices, keep n at 256 or below" — the precise constraint whose
  violation caused the mountain sky-band hunt, surviving as advice *after* the code went 32-bit.
- A snow-flake colour doc claimed it sat "under the glare threshold" when its luminance is over it — a
  designer tuning against that guardrail had none.
- `SkyDome` claimed the palette "gets linearized in the shader" when it is decoded on the CPU — in the one
  area (color management) where wrong claims have already caused bugs twice.

The discipline:

- **Update comments in the same change as the behaviour.** A retuned constant, a removed feature, a shared
  file gaining a second consumer ("Testbed-only") — the comment is part of the diff.
- **Reference constants instead of repeating their values** where staleness would mislead: "tops out at
  `MaxElevation` (~80°)" survives a retune; "tops out at 45°" did not.
- **Never leave a wrong *why* standing.** A comment asserting a mechanism ("kept under the threshold so it
  does not bloom") must state the actual mechanism or no mechanism at all.
- XML docs are part of the API: a `<param>` for a parameter that no longer exists is a compiler-visible lie.

## 9. Judgment: not every confirmed inefficiency is worth fixing

Three verified findings were deliberately *not* applied, and the reasons are the practice:

- Caching ~70 scene-shader parameters across ten draw methods: verified win ~1–5 µs/frame — churn and
  regression surface out of all proportion to the gain.
- Deduplicating a ~10-ALU occlusion call in the ball shader: requires touching a function shared by every
  technique, for a win under the noise floor.
- Caching the editor's per-ball occlusion between edits: a missed invalidation draws silently stale AO — a
  visual bug traded for microseconds at realistic map sizes.

A performance fix must clear the bar of **measured impact against regression risk**. Measure before and
after (`autoshoot nocap` on the dense map is the standing benchmark), and verify visually in every scene
the change can touch — the review's rule of thumb was: byte-identical output or a screenshot proving the
difference is intended.

## 10. Count a check's firings on real data before treating its answer as evidence

**A guard that cannot fail looks exactly like a guard that works.** Both print PASS, both sit green in the
gate, and the only way to tell them apart is to ask how often the failing branch has ever run. Three
instances turned up inside one week (#527), each found the same way and none by reading the check:

- `AimReachability` asks whether the barrel can be laid on a cell. On a tall field the clamp it is compared
  against is **that same function's own answer plus a margin** (`SolveElevationLimit`), so the comparison is
  arithmetic against itself; on every other field the pack's steepest cell has never come near
  `Cannon.MaxElevation`. Its own class doc now says so.
- `ClearProbe`'s open-space flood asks whether a cell is connected to the outside through empty neighbours.
  A flood has no direction in it, so the ring of empty cells round a cluster joins every wall to every
  other and everything is connected. It passed every level of the pack.
- The chapter intro's radius floor (#519) clamps a camera curve that a probe then showed can never reach it.

The discipline, and it costs one run:

- **Run the check against the worst case in the repository and see whether it can fail at all.** That test
  belongs *before* the report is written, not after it. Both #457 tools were built, run, believed and only
  then found to be tautologies — the second one because the first had already taught the smell.
- **A check that cannot fire is not automatically deleted.** The cheap repair is a line in the log the day
  it *does* fire, and a doc comment saying what a pass is worth; #519 took exactly that shape. Deleting it
  throws away the guard against the geometry changing under it.
- **A pass is evidence only of the question actually asked.** Write that question into the check's own doc
  in the terms that make its limits obvious — "whether the barrel can be *pointed* at a cell", not
  "whether the level is finishable" — so the next reader cannot take one for the other.
- This is the same bar §9 sets for a performance fix, turned on correctness: **measure the thing before
  believing what it says about itself.**
