# The logo as a Blender scene

`build_logo.py` builds the game's logo ("BUBBLE / SHOOTER" over the "3D" badge) as a Blender scene
and renders it: a still at any size, or the animation. `Images/logo/bs3d-logo-2048.png` stays **the**
logo the game draws; this is the same drawing as geometry, for the sizes and the motion a 2048 px
picture cannot give.

**The script is the source and the `.blend` is a build product.** Nothing here is committed but the
script: every run builds the scene again from the figures at the top of `build_logo.py`. Try a change
in Blender, and when it is to last, write it into those figures.

It was made and checked with **Blender 4.2 LTS** and needs nothing else (no add-on, no asset, no font).

## Build and render

```
Tools\logo-blender\render-logo.cmd
```

With no arguments that writes `out\bs3d-logo.blend` and `out\bs3d-logo-2048.png` beside the script
(`out\` is ignored by git). With arguments it does exactly what they say:

```
render-logo.cmd --render out\logo-4096.png --width 4096
render-logo.cmd --render out\poster.png --width 3840 --aspect 16:9 --backdrop 1 --glow 0.6
render-logo.cmd --movie out\logo.mp4 --width 1920
render-logo.cmd --movie out\look.mp4 --width 640 --samples 32 --step 6
render-logo.cmd --blend out\logo-animation.blend --frames out\frames --width 1920 --first 140 --last 367
render-logo.cmd --fit 1
```

| Argument | Default | |
|---|---|---|
| `--blend FILE` | none | Save the scene, set up for whatever else the line asks for. |
| `--render FILE` | none | One PNG (16 bit, straight alpha unless there is a backdrop), of `--frame`. |
| `--movie FILE` | none | Frames `--first` to `--last`, rendered as PNGs into `FILE` less its extension plus `-frames`, then cut into an H.264 `.mp4`. |
| `--frames DIR` | none | Frames `--first` to `--last` as PNGs, `logo-0001.png` on. |
| `--step N` | 1 | Every N-th frame only: a quick look at the whole move, played at its own speed. |
| `--resume 1` | 0 | Keep the frames already in the folder, so a stopped render goes on. Not after the scene changed. |
| `--fit 1` | 0 | Print the space the move leaves round the logo, frame by frame. Renders nothing by itself. |
| `--width N` | 2048 | The picture's width in pixels. Its height follows from the frame. |
| `--aspect W:H` | fitted, 16:9 | The frame's shape. Without it a still is fitted to the logo and the animation is 16:9. |
| `--margin N` | 0.30, 0.75 | Empty space round the ink, in cap heights (the second figure is a frame with an aspect). |
| `--samples N` | 192 | Cycles samples a pixel. 64 is enough for the animation. |
| `--frame N` | 0 | The frame `--render` takes. 0 is the still. |
| `--first N`, `--last N` | 1, 367 | The frames `--movie` and `--frames` take. |
| `--contour 0\|1` | 1 | The violet contour round the words. |
| `--glow S` | 0, 0.6 | The glow's strength, 0 to 1 (the second figure is what the animation ends on). |
| `--backdrop 0\|1` | 0, 1 | The stage's wall behind the logo; without it the picture is transparent (the second figure is the animation's). |
| `--sparkles 0\|1` | 1 | The four stars. |

The glow is off in a still by default for the reason `Images/logo/README.md` gives for cutting it out
of the PNG: it is light over dark plum, and over a bright picture it is a purple smudge. Turn it on
with the backdrop.

## What is in the scene

One Blender unit is one cap height. The letters stand in the XZ plane and the still's camera looks
along +Y, so depth is Y.

| To change | Where |
|---|---|
| A letter's shape | Collections `BUBBLE`, `SHOOTER`, `Badge`: each letter is a Bezier **curve**, its skeleton. Edit its points; the balloon follows. |
| The strokes' weight, how soft the joints are, the dark keyline | The letter's **Balloon Tube** modifier: Radius, Flatness, Joint Smoothing, Keyline Width. Select several letters and hold Alt while dragging a value to change them together. (Inflation is the animation's: 1 at rest.) |
| The colours | Material **BS3D Balloon**: one colour ramp a line (`BUBBLE colours`, `SHOOTER colours`, `3D colours`). A letter's place on its ramp is its custom property `bs3d_u`, its line `bs3d_row`. |
| The gloss | The same material's Principled BSDF (Coat, Roughness). |
| The streaks on the tubes | Collection `Studio`: `Key arc`, `Sheen arc` and `Fill arc` are glowing bands the tubes mirror. Their brightness is the `Radiance` node of each one's material. |
| How bright the colours are | `Soft`, the one lamp of the still, and the world's strength. |
| The contour | Scene properties, Custom Properties: `contour_offset`, `contour_width`, `contour_closing` (cap heights). Its colour and strength are nodes in the compositor. |
| The glow | The compositor: `Glow strength`, `Glow colour`, `Glow: how far it spreads`. |
| The backdrop | Collection `Stage`: the `Wall` and its material's `Wall colours` ramp. The switch before the compositor's output lays the logo on it. |
| The stars | Collection `Sparkles`. |
| The whole logo's pose | The empty `Logo`: every letter and the disc are its children. |

**A letter is one skin, not tubes** (the owner, 2026-12-02: where strokes met there were sharp
edges, and the lettering is to read as blown up like a balloon). The modifier puts a ball of the
stroke's radius every half voxel along the curve, makes the balls one solid on a grid (`JOINT_VOXEL`,
0.008 of a cap height), takes the solid's skin and moves each point of it to the middle of its
neighbours `Joint Smoothing` times over (35). That is what a stretched membrane does: a crease
becomes a shallow valley, about 0.03 to either side as it stands, and the streaks of light run through
a joint instead of breaking at it. The balls are made larger by what the smoothing pulls a stroke in,
so a stroke keeps its weight (measured: a stem's width within 0.002 of twice the radius). 0 leaves
the creases as they were; from roughly four times the steps on, the counters of a B start to fill.

**A stroke that meets another runs to its axis, and a corner is two strokes that share an end**
(the owner, the same day: a letter is to look like a balloon cut in its shape, with its top and its
bottom running through). When drawing or moving a stroke, put its end **on** the other stroke's
curve, not beside it. A stroke that stops short is a sausage laid against the other: the outline dips
between the two round ends and a valley crosses the ridge, and the letter reads as glued together.
The B, L, E, R and D did while their bars started 0.15 beside the stem's end.

**The light is in two halves that do not see each other's work.** The bands are seen by reflections
only, the lamp by everything but reflections. A band bright and wide enough to draw the PNG's streak
bleaches the letters if it also lights them, so change the streaks on the bands and the colours'
brightness on the lamp.

**The contour is geometry, not a blur of the picture.** A render layer of its own, `Contour mask`,
holds a flat plate off every letter's curve (so a plate follows its letter when the curve is edited),
and the compositor cuts the line from that layer's edge. A plate reaches past the letter by the
contour's outer edge and by the closing, and the compositor takes the closing off again: a gap narrower
than twice the closing stays shut, which is what keeps the line out of the pockets between two letters.
The contour runs round the words; the disc stands in front of it (`DISC_IN_CONTOUR` in the script, or
the render switch of `Disc contour plate`).

**The backdrop is a wall, in a render layer of its own** (`Stage`), laid under the glow and the
contour. Its colours are its own light's and are measured off `Images/logo/logo-9110-x4.png`: the
poster's plum, brightest behind the logo's middle. The still's lamp is linked to the logo alone, so
nothing but the animation's spots changes the wall. The logo is in that layer only as what casts
shadows on the wall.

## The animation

30 frames a second, 12.2 seconds, markers on the timeline. Frame 0 is the still, in front of a camera
with no perspective (`Camera`); from frame 1 a second camera (`Camera move`) makes one move:

| Frames | | |
|---|---|---|
| 0 | **Still** | The logo at rest; what `--render` takes. |
| 1 to 60 | **Medal** | Close on the "3D" badge from low in front of it, looking up. It comes out of the dark as a blue rim, then the warm spot is struck. |
| 60 to 140 | **Reveal** | From the same spot the camera looks higher and its lens opens from 50 to 17.5 mm: the whole logo towers over it. The magenta spot comes on and the three sweep up the letters. |
| 128 to 219 | **The first wave** | Every letter in reading order, four frames after the one before it: its strokes swell by a quarter, sink back a little past their own weight and come to rest. |
| 140 to 260 | **Settle** | The camera pulls back and up to the still's own view while its lens lengthens to 100 mm: the logo stays in the middle of the frame and the perspective drains out of it. The spots and the bands go to and fro across the logo, the still's light comes up, and over the last 26 frames the contour and the glow come in and the stars start to come on. |
| 264 to 331 | **The second wave** | The camera stands. The letters swell once more, three frames apart, quicker and further, and each grows by a seventh as it does; the contour, the glow and the stars go with them. The spots sweep off and go out, and the last letter comes to rest in the still's light. |
| 331 to 367 | **Hold** | The still, with its stars twinkling. |

What is keyed, and where to change it:

- **The camera** follows the empty `Camera aim`; its place, the empty's and the lens are keyed. The
  low position is `LOW_CAMERA` in the script: straight in front of the logo's middle on purpose. Off
  to a side, the rows slant across the frame and the logo reads as lying on a floor, not as towering.
  Lower than it is, the top line is squashed flat before the medal reads as any larger.
- **The settle is one share of the way, not three eases** (the owner, 2026-12-02: the centring was
  too sharp and the move robotic; it is to be as fluid as can be). The camera's distance, its aim and
  its lens all follow from one figure that runs from 0 at the low view to 1 at the still's
  (`settle_pose` in the script), and there is a key on every frame. Keyed apart, each with its own
  ease, they arrive apart and every arrival is a jolt: an aim that reached the logo's middle 50
  frames before the camera did pushed the logo's top 3 % of the frame towards the edge and drew it
  back within thirty frames. The share is even in what the eye follows: the perspective (one over
  the camera's distance; even in distance, four fifths of it drain away in the first third of the
  move and the rest looks like standing still), the logo's width in the frame, which the lens is cut
  to, and the logo's place, which the aim holds in the middle. How slowly it lands is
  `SETTLE_LANDING`. To retime it in Blender, scale its keys in the dope sheet; to reshape it, change
  the figures.
- **After changing a figure of the move, run `--fit 1`**: it prints the space left round the logo
  every fifth frame from the reveal's end on, swollen letters and all, and warns when a line leaves
  the frame. As it stands the tightest is 2.7 % of the frame, on the right at frame 140.
- **The waves** (`WAVES`: for each its first frame, the frames between two letters, how far the
  strokes swell, how far the whole letter grows, and the shape of one swelling) are keyed on every
  frame, on three things: the `Inflation` of the letter's Balloon Tube modifier, 1 at rest; the
  letter's scale; and where it stands along its line. The owner, 2026-12-02: under a moving camera a
  swelling is easy to miss, so it comes once more when the camera stands, quicker and further, and
  what is drawn round the letters goes with it.
- **A letter that swells is made room for**: its neighbours move apart by what it gained, so the gap
  between two letters stays what it is at rest, and the line is wider while the wave passes (3 % of
  the frame on either side at the second wave's widest). The gap is a quarter of a stroke's radius;
  two swollen letters with nowhere to go stand inside one another and read as glued.
- **The contour goes with the letters** because each letter's plate is its child, which grows and
  moves with it, and the plate's `Ink Radius` is keyed beside the letter's `Inflation`. The glow is
  made of the picture and the stars are their letters' children, so those follow by themselves.
- **The spots** `Spot warm`, `Spot blue`, `Spot magenta` each follow an empty (`... aim`); the empties'
  places and the lamps' powers are keyed. Their places, colours, cones and full powers are `SPOTS`.
- **The bands** the tubes mirror turn round the still's lens axis, so the streaks slide along the
  tubes, and their radiance is keyed.
- **The lamps move until the last letter is at rest** (the owner, 2026-12-02: lit and moving for the
  whole of it, until the end that copies the bitmap). From the reveal's end the spots cross the logo
  to and fro, each along its own height, and the bands sway about where they stand in the still,
  none turning when another does. **The soft lamp, the room and the wall's own light** start low
  (`MOVE_SOFT`, `MOVE_WORLD`, `MOVE_WALL`), are four fifths of the way up when the camera stands
  (`SETTLE_LIGHT`) and at the still's values when the second wave ends: with the soft lamp at full
  there is nothing left for a spot to show.
- **The stars** are keyed by their light (the custom property `twinkle`), not their size.

Every key at frame 0 is the still's value and holds until frame 1, so the animation never changes what
a still looks like.

**Besides the camera and the lamps only the letters in a wave move, and the render pays for it on
the waves' own frames alone.** The renderer keeps the scene loaded between frames, but a letter whose
modifier is keyed is built again on every frame, swelling or not. So the frames are rendered in
stretches (`render_frames`), and outside the waves' the letters and their plates are rendered with
those keys taken off them.

## What it costs

On the desktop's RX 6900 XT (Cycles through HIP), Blender 4.2.1. The default run, which builds the
scene, saves it and renders the 2048 px still at 192 samples, takes 36 to 38 s, 22 s of it the render.
A frame of the animation, by the files' write times (the middle one of each stretch):

| | 640 px, 32 samples | 1920x1080, 64 samples |
|---|---|---|
| The camera and the lamps moving, nothing else | 4.1 s | 13.3 s |
| The first wave | 5.5 s | 14.5 s |
| The contour's layer in, no wave | 5.6 to 6.3 s | 18.2 to 19.5 s |
| The second wave | 7.0 s | 19.7 s |
| **All 367 frames** | 34 min | 1 h 51 min |

So look at a change in the small one first. The contour's layer adds 5 to 6 s to a frame at
1920x1080, and a wave costs the same second or so at either size: it is the letters built again, not
the picture. In the large run a handful of frames took up to two minutes each; the frames' usual
times add up to 1 h 36 min.

## Traps

- **A letter's solid is made of balls, not of a mesh of its tubes** (Points to Volume, not Mesh to
  Volume). Tubes pushed into one another are full of walls inside the letter, a solid made of a mesh
  measures its depth from those walls too, and its skin comes out torn along every joint and necked
  under every round end. Making the tubes one skin first and swelling that to fill the creases is no
  way round it: the swollen skin crosses itself at every crease and the next solid tears there again.
- **The smoothing softens a joint, it does not move it.** Where the strokes' ends are is the
  alphabet's doing (above): 35 steps left the valley between two strokes that stopped beside each
  other plain to see.
- **The contour's two shrinks are in pixels**, so they are driven by the resolution: change the
  resolution in Blender and they follow. The line's edge can be off by a fraction of a pixel along a
  curve, which shows below roughly 1500 px of width and not above.
- **The contour, the glow and the stars are drawn for the flat view.** The plates are flat and the
  shrinks know one scale for the whole picture, so under the low camera the line would sit wrong: the
  animation keeps them off until the camera is nearly square on.
- **A lamp keyed down to nothing changes the whole picture's grain on the frame it gets there**: it
  drops out of the renderer's choice of lamps, and every edge shifts by a hair for that one frame.
  Under a moving camera nobody sees it; where the picture comes to rest it is a flicker (frame to
  frame 0.49 of 255 against 0.13 before it and 0.01 after). A spot that is out therefore keeps a
  millionth of its power (`SPOT_OUT`) on every frame but the still.
- **A spot's power is not the soft lamp's.** An area lamp lights about four times what a spot of the
  same watts does at the same distance; a spot bright enough to read on the wall bleaches the letters,
  which is why three spots do not share one part of the logo.
- **Blender 4.2 is what this is written against.** The script uses the scene's `node_tree` and an
  action's `fcurves`, both of which later versions replace. **A newer Blender is a port, not a
  switch**: Blender 5.3 rendered the scene 4.2 had saved about 15 % faster (14.6 to 15.8 s a frame
  at 1920x1080 and 64 samples against 16.9 to 18.1, the card's own ray tracing on or off alike), and
  not the same picture: at frame 140 the badge sat elsewhere in the frame although the camera and
  the objects reported the same places in both.
