---
name: shaders
description: How to add and wire custom HLSL effects (.fx) in BS3D — content pipeline, instancing, matching BasicEffect lighting. Load before any shader/graphics work (issues #8, #39, #40, #41).
---

# Custom shaders in BS3D (MonoGame WindowsDX)

## Adding an effect

1. Put the `.fx` under `BS3DLibs/Prazsky.Shaders/Content/Shaders/` and register it in
   `BS3DLibs/Prazsky.Shaders/Content/Shaders.mgcb`: `importer:EffectImporter`, `processor:EffectProcessor`,
   `processorParam:DebugMode=Auto`, `/build:Shaders/<Name>.fx`. That is the only place a shader is registered
   (#618): the library compiles every effect **once**, and its `.xnb` files are Content items that MSBuild
   copies into the output (and the publish folder) of every project referencing `Prazsky.Shaders` — the
   Testbed, the MapEditor, the Game and `Tools/WindingCheck` — under `Content/Shaders/`. The executables'
   own `Content.mgcb` files carry no shaders. (Until #618 the sources lived in `Testbed/Content/Shaders`
   and each executable compiled them itself.)
2. It compiles during `dotnet build` (MonoGame.Content.Builder.Task, run by the library). Load with
   `Content.Load<Effect>("Shaders/<Name>")`.
3. All three executables are on **WindowsDX**, so everything builds for DirectX at **Shader Model 5.0**
   (`vs_5_0` / `ps_5_0`), and **the Android build compiles the same sources for OpenGL ES** at Shader Model 3.0
   through MojoShader (#1057). So a new `.fx` includes `ShaderTarget.fxh` first instead of defining its
   profiles, and what SM 3.0 refuses or silently breaks (integers' bitwise operators, a branch with a derivative inside,
   **any loop to a uniform `int` count** — it compiles and runs no times on a phone —, two indexed arrays in one
   program, a sampler in a vertex shader, more than 224 constants) is written under `#if OPENGL` so the DirectX build compiles to the same bytes — read "The shared
   effects on OpenGL ES" in `docs/rendering.md`. Check a pixel shader for ps_3_0 in seconds through
   `d3dcompiler_47` with `OPENGL` defined; the GameAndroid build is the full check. They run with
   `GraphicsProfile.HiDef`. `Prazsky.Shaders.csproj` sets
   `MonoGamePlatform` to `Windows` itself (it references no MonoGame platform package, and the libraries'
   private DesktopGL one would compile OpenGL effects). Every effect reaches every executable, used or not
   (the MapEditor draws `Sky.fx` only with its game sky switched on, G). MSAA is off while supersampling is on
   (the scene renders into an HDR target).
4. **Do not copy a helper out of another shader — include it.** `Noise.fxh` (noise, hashes incl. `Hash21` — and for
   anything rolled once per CELL the integer `HashCell`/`HashSalt`/`HashBits`, since `Hash21` repeats exactly every
   50 × 100 whole cells (#674) —
   `PerturbNormalFromHeight`), `Clouds.fxh`, `Shadows.fxh`, `FarField.fxh`, `HeightProbe.fxh`, `Stars.fxh`,
   and since #581 `Craters.fxh`, `Rocks.fxh`, `Grass.fxh` and `ForestGround.fxh` hold what two scenes share.
   A shared header carries functions and static constants only; the uniforms it reads are declared by each
   includer before the `#include`, so the includer's constant buffer does not move. Copies that were meant
   to stay in step drifted apart within days (#579) — that is why these exist. An `.fxh` edit rebuilds
   every `.fx` that includes it. **A field a C# copy must reproduce is built on `NoiseHash22`** (or its
   `Clouds.fxh` twin): `ShaderMath.Hash22` rounds it as the GPU does because `HashRoundingProbe` asks the GPU at
   load (#1134); any other hash copied to C# has no such probe, and on a GPU that rounds a multiply-add otherwise
   it is quanta off. Do not make it `precise` to fix that: it spreads through the whole noise and cost the
   reference APU up to 1.2 ms ("The terrain mirrors" in `docs/scenes/terrain-grids-and-mirrors.md`).
   **A helper's name belongs to one effect** (`ShaderHelperNamesTests`): a second, different function under the same
   name in another effect is named for whose it is (`MarsCraterLayer`), a same one moves into a header. **A constant
   or a function C# copies from a shader keeps the shader's name and is entered in `ShaderConstantAgreementTests`**
   (its `Mirrors`, `Renamed` or `Transcriptions`) in the same change ("One name, one function" and "Agreements
   between a shader and C#" in `docs/rendering/noise-and-shared-headers.md`, #1318).
5. **Guard a `pow`, a `sqrt` and a `normalize`, and know which guards the compiler keeps** (#1252, "A pixel that is not
   a number" in `docs/rendering/strict-drivers.md`). It takes `isfinite()` away always, and `saturate()` and `max(.., 0)`
   round anything made of a sine or a cosine: write `max(0.5 + 0.5 * sin(x), 1e-6)`. `python Tools/shader-sine-guards.py
   <effect>` says whether a guard reached the program. A pass that reads the scene into more than one pixel takes it
   through `Finite()` (`Finite.fxh`); `nancheck` counts what is not a number in a running scene.

## Existing shader

`BS3DLibs/Prazsky.Shaders/Content/Shaders/InstancedModel.fx` + `BS3DLibs/Prazsky.Core/Render/Frame/InstancedModelRenderer.cs`
draw all balls (see the "Ball rendering" section in `docs/rendering.md`). Since #581 the `.fx` is a thin list
of includes — `Shaders/InstancedModel/*.fxh`, one file per concern (`Common`, `Lighting`, `SceneRelief`,
`BallCommon`, one `Ball<Style>` per shading, `Triplanar`, `City`, `Depth`, `Glass`); still ONE Effect. **The
include order is the `$Globals` layout**: never reorder the includes or move a uniform between files in a change
meant to be pure, and check such a change by comparing the compiled bytecode (see "The instanced effect's
files" in `docs/rendering.md`). A new ball style is a new `Ball<Style>.fxh` after `BallHeavy.fxh`. Four scene
effects are cut the same way (#1317): `Mars`, `Meadow`, `Outback` and `Volcano` keep `Field.fxh` and `Surface.fxh`,
and what else each has, in a folder named for them. A change to `MarsHeight` is in `Mars/Field.fxh`, and a test
that reads `Mars.fx` sees it there ("An effect's own parts" in `docs/rendering/noise-and-shared-headers.md`).
Facts that took effort to get right:

- **Instancing**: per-instance world matrix rides in a second vertex stream as four `Vector4`
  with `VertexElementUsage.TextureCoordinate`, usage indices 1–4 → HLSL `TEXCOORD1..4`.
  Rows are stored in XNA row-major layout, so `float4x4(r1,r2,r3,r4)` needs **no transpose**
  and `mul(vec, world)` matches `Vector3.Transform`. Bind with
  `SetVertexBuffers(new VertexBufferBinding(modelVB, vertexOffset, 0), new VertexBufferBinding(instanceVB, 0, 1))`
  and `DrawInstancedPrimitives`. To add per-instance data (e.g. an AO factor for #40), append a fifth
  `Vector4` element (usage index 5) to `INSTANCE_VERTEX_DECLARATION` and a matching struct/`TEXCOORD5` input.
- **Lighting parity**: the shader replicates `BasicEffect.EnableDefaultLighting()`; the exact
  three-light rig values live as constants in `InstancedModelRenderer`. BasicEffect folds
  `ambientLight * materialDiffuse + materialEmissive` into the emissive uniform on the CPU — the renderer
  does the same, so ambient changes (hemisphere ambient for #39) belong on the C# side or need a new uniform.
- **Materials**: the ball model (`Balls/DebugSphere.dae`) has ~6 mesh parts with different material
  diffuse colors (beach-ball patches); the renderer reads them from the model's `BasicEffect`s at load.
  Per-type tint (thirteen types: red/green/blue/white + cyan/magenta/yellow/black + orange/brown/silver/navy/olive) comes from `BasicEffectParamsProvider` (ambient+specular only).
- **Beach-ball pattern**: balls use the `InstancedModelPattern` technique — procedural gores +
  polar discs evaluated in *object space* (so the pattern turns with the ball; rotation stays
  readable), antialiased with `fwidth` so distant balls don't shimmer. Enabled by
  `PatternGoreCount > 0` on the renderer (untextured opaque parts only); the `diffuseTint` passed
  to `Draw` becomes the primary gore color, `PatternSecondaryColor`/`PatternCapExtent`/
  `PatternGoreWidth` are renderer properties. `PatternGoreWidth` is the fraction of each pair of
  segments the color takes (0.5 = even); the shader thresholds `sin(azimuth)` at `-cos(pi * width)`,
  which is exact and, unlike a fraction-of-period coordinate, stays continuous across the atan2
  branch cut. The white type (tint = white) intentionally renders plain.
- **Inflatable-ball surface** (same technique): a height field — four summed sines along mixed
  directions for the molded micro-relief, plus a groove along every gore boundary and disc rim for
  the panel welds — tilts the normal via `PerturbNormalFromHeightAtAnySize` (Schueler's tangent-free bump,
  the height-field sibling of his normal-mapping cotangent frame), so the highlight breaks up instead of reading as a
  perfect sphere. ⚠ **Every ball style calls the `AtAnySize` entry, never the scenes' `PerturbNormalFromHeight`**:
  the scenes' floor is a world-unit area that flattens a ball's relief as the ball grows on screen (a seventh of
  itself on the menu's close pass, #1216), and `BallReliefSizeSourceTests` refuses a ball file that calls it. The grazing-angle sky sheen is `ShadePixel`'s specular ambient, scaled by `SurfaceOcclusion` so
  balls buried in the pile stay dark. Two traps, both hit while building it: *multiplying* sines
  lays down a regular crosshatch (sum them instead), and any wave approaching pixel size aliases
  into a hard checkerboard, because the perturbation is driven by `ddx/ddy`.
- **Band-limiting is per octave, not global.** `ReliefOctave` fades each wave against *its own*
  wavelength (`saturate(1 - footprint * f / pi)`), where `footprint` is the screen pixel size in
  surface-distance-over-ball-radius units — the object-space radius comes free from
  `length(ObjectPosition)`, so nothing has to be told how big a ball is. A single global fade has to
  be tuned for the finest octave and therefore flattens the whole surface at arm's length; per-octave
  attenuation lets fine detail stay fully present while the pixels resolve it and drop out silently
  when they cannot. Measuring the *footprint* rather than camera distance is what makes it hold at
  any resolution, FOV or ball size — and it is what makes supersampling pay off (below): more samples
  shrink the footprint, so the fine octaves survive further out instead of the same mush getting
  smoother. Keep the height branchless — `ddx/ddy` need every pixel of a quad on the same path.
- The scene objects (island, drain, ceiling, cannon, trees, trophies) render through the same effect as
  single-instance draws (`InstancedModelRenderer.Draw(camera, world, effectParams)`). Every renderer is built
  from a procedural `IProceduralMesh` with one material colour and alpha, premultiplied by alpha like
  BasicEffect does. `ModelRenderer` + `BasicEffect` remains only for the MapEditor's selector gizmo (its balls
  go through the instanced path like the game's). **There is no loaded-model or UV path any more** (#581): the
  `Model` constructor had no caller, so the `InstancedModelTextured`, `InstancedModelDetailUV` and
  `InstancedModelDetailUVNormal` techniques, the normal map, `DetailMapping.ModelUVs` and the parallax and
  relief self-shadow marches (`ParallaxScale`, `ReliefShadowStrength`) were unreachable and are deleted. If a
  loaded model with UVs ever comes back, it comes back with its own technique and a reason.
- A renderer can set `DetailTexture` (+`DetailScale`/`DetailStrength`/`DetailBoost`): it only modulates the
  material colour, and it is projected along the three world axes (`InstancedModelTriplanar`, plus its coarse
  copy and the `capprobe=` probes), so it needs no UVs — but it is fixed in world space, so it only suits
  objects that never move (the island, the forest's trunks and boulders). `SurfaceTexture` builds those tiles
  procedurally; tiles must be seamless — integer-frequency sine waves, mixed directions (waves along a single
  axis show up as a plaid once tiled). Sky domes are procedural since #113 — one shared dome geometry and
  twenty stored palettes in `SkyDome`/`SkyDome.Data.cs` (Prazsky.Core), switched with NumPad1.

## Procedural surface relief on the scene objects

`SurfaceReliefWorld` is the ball relief's world-space sibling, driven by `SurfaceReliefStrength` (peak
height in world units) and `SurfaceReliefFrequency` (base waves per world unit) on the renderer, and fed
through the same `PerturbNormalFromHeight`. The triplanar paths read it through `SceneSurfaceHeightGroove`,
together with the slab joints (`SlabSize`/`SlabJointWidth`/`SlabJointDepth`, `SlabGroove`), which are cut into
the same height field so they are real recesses that light and shade from the side.

- **It is noise, not a sum of waves (#674).** It was seven sines, and seven waves weave on a FLAT face —
  only each direction's projection into the plane survives, and the island's cap wore a fine woven cloth
  in every stone scene until a capture with the relief off found it. Now four octaves of `GradientNoise2`,
  projected on the three planes the triplanar texture uses (a plane under `RELIEF_PLANE_FLOOR` skipped),
  rotated between octaves. **3D noise was tried first and cost +0.83 ms** in the Game at High, 3840 × 1600,
  on Pennant (over the 75 Hz budget); the projected 2D field is +0.24. The city's facades and the stone ball
  (#623) had each learned the same: on a plane, no number of sines is enough. Slope ≈
  `strength × frequency × 3.0`, which is the number to reason with when tuning: ~0.2 reads as believable
  stone, past ~0.4 it looks like crumpled foil.
- **Joints are recesses, not paint**, with a world-space bevel widened against the pixel's footprint
  (`SlabGrooveAxis` carries the #351 story). Give them a real width — collapsed to a one-pixel crease they
  just alias.

## Supersampling

The Testbed renders the 3D scene into a `_supersampleFactor`× `RenderTarget2D` and box-filters it onto
the back buffer (`PostProcessPipeline.EnsureTarget` / `.Resolve`, shared from Prazsky.Core), factor 2 by default, `ssaa=<n>` to override.
MSAA would not do instead: it antialiases geometry edges only, and the ball relief is *shading*. At factor 2
a bilinear tap lands exactly on the corner shared by four source pixels, so the resolve is an exact box
filter; higher factors reach only four of the source pixels and would want a real downsample pass. The
back-buffer MSAA is switched off whenever supersampling is on — the scene never touches the back buffer
then, and 8x at 4K is hundreds of megabytes for nothing. Draw the overlay and any 2D sprite **after** the
resolve (`base.Draw` already runs last) or the downsample softens the text. Recreate the target on
`ClientSizeChanged` *and* in `SetGraphics`, or a resize or F11 leaves it at the old size.

## Verifying shader work

Use the `verify` project skill (launch recipe, autoshoot logging, window screenshots). Lighting changes
are best judged from screenshots across several sky domes — NumPad1 cycles them, or temporarily set
`_skyModelNumber` in `Testbed.cs`.
