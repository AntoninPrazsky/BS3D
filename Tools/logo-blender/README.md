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
render-logo.cmd --movie out\logo-4k60.mp4 --width 3840 --samples 64 --fps 60
render-logo.cmd --movie out\look.mp4 --width 640 --samples 32 --step 6
render-logo.cmd --blend out\logo-animation.blend --frames out\frames --width 1920 --first 50 --last 194
render-logo.cmd --movie out\one-wave.mp4 --width 640 --samples 32 --first-wave 0
render-logo.cmd --fit 1
```

| Argument | Default | |
|---|---|---|
| `--blend FILE` | none | Save the scene, set up for whatever else the line asks for. |
| `--render FILE` | none | One PNG (16 bit, straight alpha unless there is a backdrop), of `--frame`. |
| `--movie FILE` | none | Frames `--first` to `--last`, rendered as PNGs into `FILE` less its extension plus `-frames`, then cut into an H.264 `.mp4`. That `.mp4` is a look, not a master: a player shows its colours off (see Traps). |
| `--frames DIR` | none | Frames `--first` to `--last` as PNGs, `logo-0001.png` on. |
| `--step N` | 1 | Every N-th frame only: a quick look at the whole move, played at its own speed. |
| `--fps N` | 30 | Pictures a second, a multiple of 30. The timeline stays in frames at 30 a second and the pictures between two frames are rendered between their keys. They are numbered as the whole timeline's pictures: at 60, frame 50 is `logo-0099.png`. Not with `--step`. |
| `--resume 1` | 0 | Keep the frames already in the folder, so a stopped render goes on. Not after the scene changed. |
| `--fit 1` | 0 | Print the space the move leaves round the logo, frame by frame. Renders nothing by itself. |
| `--width N` | 2048 | The picture's width in pixels. Its height follows from the frame. |
| `--aspect W:H` | fitted, 16:9 | The frame's shape. Without it a still is fitted to the logo and the animation is 16:9. |
| `--margin N` | 0.30, 0.75 | Empty space round the ink, in cap heights (the second figure is a frame with an aspect). |
| `--samples N` | 192 | Cycles samples a pixel. 64 is enough for the animation. |
| `--frame N` | 0 | The frame `--render` takes. 0 is the still. |
| `--first N`, `--last N` | 1, 194 | The frames `--movie` and `--frames` take. |
| `--contour 0\|1` | 1 | The violet contour round the words. |
| `--glow S` | 0, 0.6 | The glow's strength, 0 to 1 (the second figure is what the animation ends on). |
| `--backdrop 0\|1` | 0, 1 | The stage's wall behind the logo; without it the picture is transparent (the second figure is the animation's). |
| `--sparkles 0\|1` | 1 | The four stars. |
| `--first-wave 0\|1` | 1 | The wave of swelling that passes while the camera pulls back (`FIRST_WAVE` in the script). 0 is the move with the last wave alone. |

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
| The finish | Materials **BS3D Balloon** and **BS3D Disc** share it: the Principled BSDF's coat and subsurface, and the two `... (the grain's two ends)` nodes, which spread the body's and the coat's roughness over the `Finish grain` noise. |
| The streaks on the tubes | Collection `Studio`: `Key arc`, `Sheen arc` and `Fill arc` are glowing bands the tubes mirror. Their brightness is the `Radiance` node of each one's material. They hang on the empty `Band rig`, which the animation turns. |
| What the tubes mirror besides the bands | The world's nodes: a room only mirror-like rays see, with a glow below, a paler one above and a dim lilac between. `Mirror strength` is how much of it there is. |
| How bright the colours are | `Soft`, the one lamp of the still, and the world's strength. |
| The contour | Scene properties, Custom Properties: `contour_offset`, `contour_width`, `contour_closing` (cap heights). Its colour and strength are nodes in the compositor. |
| The glow | The compositor: `Glow strength`, `Glow colour`, `Glow: how far it spreads`. |
| The backdrop | Collection `Stage`: the `Wall` and its material's `Wall colours` ramp, and the `Bubbles` in front of it (material **BS3D Bubble**; `Bubbles strength` is 0 in the still). The switch before the compositor's output lays the logo on it. |
| The stars | Collection `Sparkles`. |
| The whole logo's pose | The empty `Logo`: every letter and the disc are its children. |

**A letter is one skin, not tubes** (the owner, 2026-12-02: where strokes met there were sharp
edges, and the lettering is to read as blown up like a balloon). The modifier puts a ball of the
stroke's radius every half voxel along the curve, makes the balls one solid on a grid (`JOINT_VOXEL`,
0.008 of a cap height), takes the solid's skin and moves each point of it to the middle of its
neighbours `Joint Smoothing` times over (70). That is what a stretched membrane does: a crease
becomes a shallow valley, about 0.04 to either side as it stands, and the streaks of light run through
a joint instead of breaking at it. The balls are made larger by what the smoothing pulls a stroke in,
so a stroke keeps its weight. The skin is then made four faces for one (`JOINT_SUBDIVISION`): on the
grid's own faces the streaks show the grid, as a weave of fine lines, from about 4000 px of width on.
0 steps leave the creases as they were; a B's counters are plainly smaller at 100 and small ovals at
140.

**How wide that valley is decides how a thin streak crosses a corner** (the owner, 2026-12-03: one
corner of two carried a tooth, in the B's counters, under the E's bars, in the T's right bend). The
two corners of such a pair are the same shape to the last digit. What differs is what they mirror:
the fill band's streak is a thin line along the underside of a bar and down a stem's right flank, at
different distances from the edge, and where the two meet it has to run along the valley from one to
the other. In a valley 0.03 wide (35 steps) it does that in a few pixels and turns back on itself.
At 70 steps it goes round the corner in a bow. So judge a change of the joints or of a band in the
corners' mirrorings, not in the outline.

**The letters are the game's own** (#1323): the skeletons, the kerning and the counters are read
from `BS3DLibs/Prazsky.Core/Render/Gameplay/LetterGlyphs.json`, the one copy the game's 3D title is
built from too, so a letter changed there changes in both. The file's own `notes` say how a glyph
is written.

**A stroke that meets another runs to its axis, and a corner is two strokes that share an end**
(the owner, the same day: a letter is to look like a balloon cut in its shape, with its top and its
bottom running through). When drawing or moving a stroke in the alphabet's file, put its end **on**
the other stroke's curve, not beside it. A stroke that stops short is a sausage laid against the other: the outline dips
between the two round ends and a valley crosses the ridge, and the letter reads as glued together.
The B, L, E, R and D did while their bars started 0.15 beside the stem's end.

**Two letters stand `DAYLIGHT` apart, and one pair is kerned** (`kerning` in the alphabet's file:
the layout here and the game's are built from it, so change it there and build again; the owner,
2026-12-03: the line read as SHOO TER). The layout stands two neighbours with their skeletons' facing edges a tube and
the daylight apart, which leaves 0.040 between their ink where the two face each other at one
height. A round O and a T's arm never do: the O is widest at its middle and the T at its top, so
their ink stood 0.159 apart at its nearest, four times every other pair's. The kern of -0.137
puts the end of the T's arm over the O's shoulder 0.040 from it, as its other end sits by the E.
A line is centred as it is set, so the whole of SHOOTER moved and the still's frame, which is cut
to the widest line, is a little narrower. **A kern is checked on the swollen letters, not at
rest**: a swelling letter grows towards its neighbour. `check_kerning.py` reads the two skins off
the meshes Blender renders, frame by frame, and ends with an error when a face of one crosses a
face of the other:

```
render-logo.cmd --aspect 16:9 --backdrop 1 --blend out\anim.blend
blender --background out\anim.blend --python check_kerning.py -- 62 160
```

As it stands the O's and the T's skins are 0.042 apart at rest (the T's and the E's 0.043), and on
no frame of the two waves nearer: 0.044 to 0.097 while either is swollen, since a letter that
swells is made room for. At a kern of -0.20 the check finds 250 faces crossing at rest, and at
-0.185 the two letters' ink touches.

**The light is in two halves that do not see each other's work.** The bands are seen by reflections
only, the lamp by everything but reflections. A band bright and wide enough to draw the PNG's streak
bleaches the letters if it also lights them, so change the streaks on the bands and the colours'
brightness on the lamp. The room the tubes mirror (above) belongs to the first half: without it the
underside of a tube mirrors nothing, and the animation's low camera looks at the undersides (the
owner, 2026-12-03: there the red S and the orange H carried dark stripes). It is a gentle lift:
on two frames of the reveal it raises the letters by 3 of 255 and the darkest tenth of them from 41
to 44.

**One finish for the letters and the disc** (the owner, the same day: the badge read as soft and half
matt beside letters with hard mirrorings; all of it is to be a candy balloon): a body of roughness
0.25 under a full clear coat of 0.045, each spread a little over a fine grain so a close look at the
badge is not at a sterile surface, and a fifth of the letters' colour is light scattered inside them
(`BALLOON_SUBSURFACE`, reaching `SUBSURFACE_REACH` of a cap height), which softens the shade in a
joint's valley.

**The contour is geometry, not a blur of the picture.** A render layer of its own, `Contour mask`,
holds a flat plate off every letter's curve (so a plate follows its letter when the curve is edited),
and the compositor cuts the line from that layer's edge. A plate reaches past the letter by the
contour's outer edge and by the closing, and the compositor takes the closing off again: a gap narrower
than twice the closing stays shut, which is what keeps the line out of the pockets between two letters.
The contour runs round the words; the disc stands in front of it (`DISC_IN_CONTOUR` in the script, or
the render switch of `Disc contour plate`).

**The backdrop is a wall, in a render layer of its own** (`Stage`), laid under the glow and the
contour. Its colours are its own light's and are measured off `Images/logo/logo-9110-x4.png`: the
poster's plum, brightest behind the logo's middle, and the picture's corners are darkened a quarter
(`VIGNETTE`). The still's lamp is linked to the logo alone, so nothing but the animation's spots
changes the wall. **The logo is not in that layer, not even as a shadow**: the letters' shadows on a
wall close behind them made the logo read as lying on a board (the owner, 2026-12-03). The wall
stands 4.5 cap heights back, and between it and the logo float the animation's bubbles, which are
their own light and nothing a lamp does. The compositor blurs the layer (`STAGE_BLUR`, a share of the
frame's width), which is the lens's depth of field at no cost.

## The animation

30 frames a second, 6.5 seconds, markers on the timeline. Frame 0 is the still, in front of a camera
with no perspective (`Camera`); from frame 1 a second camera (`Camera move`) makes one move:

| Frames | | |
|---|---|---|
| 0 | **Still** | The logo at rest; what `--render` takes. |
| 1 to 27 | **Medal** | Close on the "3D" badge from low in front of it, looking up. It comes out of the dark as a blue rim, a glint slides across the 3, the D and the disc, and the warm spot comes up. |
| 27 to 62 | **Reveal** | From the same spot the camera looks higher and its lens opens: the whole logo towers over it. The magenta spot and the rims come on. |
| 50 to 113 | **Settle** | Before the reveal is over the camera starts to pull back and up to the still's own view while its lens lengthens to 100 mm. The logo stays in the middle of the frame, the perspective drains out of it, and it gets smaller in the frame all the way: it lands on its last size once. The spots and the bands go to and fro across it and the still's light comes up. |
| 62 to 109 | **The first wave** | Every letter in reading order, two frames after the one before it: its strokes swell by a third, it comes towards the lens and nods at it, sinks back a little past its own weight and comes to rest. `--first-wave 0` leaves it out. |
| 99 to 129 | **The charge** | Over the settle's last 14 frames the contour and the glow come in and the stars pop on, each growing past its size while it turns into place. The glow overshoots to more than twice its strength on the frame after the camera stands and the logo's own light blooms over the picture; both are back by frame 129. |
| 111 to 158 | **The second wave** | With no pause after the landing the letters swell once more, quicker and springier, and each grows by a sixth as it does; the contour, the glow and the stars go with them. It ends on the badge: the 3 and the D pop together, further than any letter, and the disc pulses with them. The spots sweep off and go out, and the last letter comes to rest in the still's light. |
| 158 to 194 | **Hold** | The still, with its stars breathing and the bubbles floating behind it. |

What is keyed, and where to change it:

- **The camera** follows the empty `Camera aim`; its place, the empty's and the lens have a key on
  every frame from 1 to the settle's end. The low position is `LOW_CAMERA` in the script: straight in
  front of the logo's middle on purpose. Off to a side, the rows slant across the frame and the logo
  reads as lying on a floor, not as towering. Lower than it is, the top line is squashed flat before
  the medal reads as any larger.
- **The three parts are one move, and the camera stands on no frame between them** (the owner,
  2026-12-03: twelve seconds were long for a logo; the medal under a second, the move under three).
  The medal's drift up the badge runs on at its own pace, the reveal is that view going out of the
  settle's pose, and the settle starts 12 frames before the reveal is over.
- **The settle is one share of the way, not three eases** (the owner, 2026-12-02: the centring was
  too sharp and the move robotic; it is to be as fluid as can be). The camera's distance, its aim and
  its lens all follow from one figure that runs from 0 at the low view to 1 at the still's
  (`settle_pose` in the script). Keyed apart, each with its own ease, they arrive apart and every
  arrival is a jolt: an aim that reached the logo's middle 50 frames before the camera did pushed
  the logo's top 3 % of the frame towards the edge and drew it back within thirty frames. The share
  is even in what the eye follows: the perspective (one over the camera's distance; even in
  distance, four fifths of it drain away in the first third of the move and the rest looks like
  standing still), the logo's width in the frame, which the lens is cut to, and the logo's place,
  which the aim holds in the middle. How much longer it lands than it starts is `SETTLE_LANDING`. To
  retime it in Blender, scale its keys in the dope sheet; to reshape it, change the figures.
- **After changing a figure of the move, run `--fit 1`**: it prints, every third frame from the
  reveal's end on, the space left round the logo, swollen letters and all, and how wide the logo is
  in the frame, and it warns when a line leaves the frame. As it stands the tightest is 5.7 % of
  the frame, on the top at frame 68, and with `--first-wave 0` the width falls from 87.2 % at
  frame 62 to 65.5 % by frame 104 and does not rise again until the second wave widens the lines.
- **The waves** (`WAVES`, a record each: its first frame, the frames between two letters, how far
  the strokes swell, how far the whole letter grows, how far it comes forward and nods, the shape of
  one swelling, and the badge's pop) are keyed on every frame: on the `Inflation` of the letter's
  Balloon Tube modifier, 1 at rest, and on the letter's scale, place and tilt. The owner, 2026-12-03:
  under a moving camera a swelling alone is lost, so in the first wave a letter also comes 0.08
  towards the lens and tips 3 degrees at it, which slides the streaks along it; and the second
  starts as the camera lands, up fast, back past rest, a small rebound.
- **A letter that swells is made room for, and its neighbours lean away from it.** They move apart
  by what it gained, so the gap between two letters stays what it is at rest, and the line is wider
  while the wave passes. The gap is a quarter of a stroke's radius; two swollen letters with nowhere
  to go stand inside one another and read as glued. The lean is `WAVE_LEAN` degrees at the
  swelling's fullest, in the letters' own plane: about Y, the axis the still's lens looks along (Z
  is up here, and a turn about it would swing a letter's side at the lens).
- **The contour goes with the letters** because each letter's plate is its child, which grows, moves
  and leans with it, and the plate's `Ink Radius` is keyed beside the letter's `Inflation`. The glow
  is made of the picture and the stars are their letters' children, so those follow by themselves.
- **The spots** `Spot warm`, `Spot blue`, `Spot magenta` each follow an empty (`... aim`); the empties'
  places and the lamps' powers are keyed. Their places, colours, cones and full powers are `SPOTS`.
- **The rims** `Rim top`, `Rim left`, `Rim right` (`RIMS`) are wide soft lamps behind the letters'
  plane that light the logo alone and draw its outline from the reveal on. **The glint** (`GLINT`)
  is a narrow upright lamp that crosses in front of the badge during the medal; it is seen in
  mirrorings only.
- **The bands** the tubes mirror hang on an empty, `Band rig`, and **the rig turns against the
  camera**: its axis follows the camera's own axis mirrored in the letters' plane, so on every frame
  the bands stand, in the letters' faces, where the still's lens sees them, and the key stays a
  streak along one flank. A letter's face is a mirror: when the lens goes down and looks up, what
  the face shows it goes up. Left standing, the key was mirrored in the middle of every face under
  the low camera, which bleached the red S and the orange H to pale pink with dark flecks and burnt
  the disc's upper edge out in the opening (the owner, 2026-12-03, of both): on a frame of the
  settle 12.4 % of the left letters' pixels were pale with the key at a fifth of its radiance, and
  3.2 % with no key at all. Each band also turns round the axis to the lens, so the streaks slide
  along the tubes, and its radiance is keyed. **The key is low until the lens is long**: 0.15 of
  the still's where the medal ends, 0.3 where the reveal ends, full late in the settle. The rig is
  right for the letter the lens is aimed at, and under the low camera's wide lens the S and the R
  are seen from 33 to 38 degrees to the side of that (6 where the camera lands), so their faces
  still mirror part of the band: on frame 57, of the lit pixels, 10.5 % pale and 2.6 % white at
  half the radiance, 7.7 % and 1.2 % at 0.3 of it.
- **The lamps move until the last letter is at rest** (the owner, 2026-12-02: lit and moving for the
  whole of it, until the end that copies the bitmap). From the reveal's end the spots cross the logo
  to and fro, each along its own height, and the bands sway about where they stand in the still,
  none turning when another does. **The soft lamp, the room and the wall's own light** start low
  (`MOVE_SOFT`, `MOVE_WORLD`, `MOVE_WALL`), are four fifths of the way up when the camera stands
  (`SETTLE_LIGHT`) and at the still's values when the second wave ends: with the soft lamp at full
  there is nothing left for a spot to show.
- **The charge** is two keys in the compositor: `Glow strength`, which overshoots (`GLOW_PULSE`),
  and `Charge`, which adds a wide blur of the logo over the picture for a dozen frames (`FLASH`,
  `FLASH_SPREAD`). The change from the moving lamps' mirrorings to the still's happens under it.
  It is a blur and not Blender's Glare node because the node's reach is in pixels of the picture: a
  640 px look and a 1920 px render would not be the same animation.
- **The stars** are keyed by their size, their turn and their light (the custom property
  `twinkle`): `SPARKLE_POP`, `SPARKLE_TURN`, and `SPARKLE_BREATH` for the hold, where each goes a
  tenth smaller and dimmer and back, out of step with the next, so the last second is not a frozen
  picture.
- **The bubbles** float up for the whole animation, the near ones faster (`BUBBLES`, `BUBBLE_RISE`).

Every key at frame 0 is the still's value and holds until frame 1, so the animation never changes what
a still looks like.

**Besides the camera and the lamps only the letters in a wave move, and the render pays for it on
the waves' own frames alone.** The renderer keeps the scene loaded between frames, but a letter whose
modifier is keyed is built again on every frame, swelling or not. So the frames are rendered in
stretches (`render_frames`), and outside the waves' the letters and their plates are rendered with
those keys taken off them. The skin's grid is a fixed size (`JOINT_VOXEL`, in cap heights), not a
count of voxels across the letter, so a swelling letter's faces stay where they are and the streaks
do not swim.

**A higher rate renders the pictures between the frames and re-times nothing** (`--fps`, a multiple
of the timeline's 30). Every key after frame 0 is eased into the next, so the scene between two
frames is the scene between their keys. At 60 a second a picture on a whole frame is the frame the
30-a-second render makes (largest difference 1 of 255, on frames 96 to 112 at 640 px), and a picture
between two frames is half the way from one to the other (0.47 to 0.60 of it by its pixels, and a
third where the charge or a wave sets off, which is their ease), so the change from picture to
picture does not alternate. A picture between two frames is rendered with what either of them needs
(the contour's mask, a wave's keys), one at a time and under another name until it is whole, so a
stopped render leaves nothing half written for `--resume` to keep. Rendered that way a picture in a
wave takes about 2.5 s longer than a frame in a run does (at 640 px and 16 samples 7.9 s against
5.5 s with the contour's layer, 6.2 s against 3.7 s without it).

## What it costs

On the desktop's RX 6900 XT (Cycles through HIP), Blender 4.2.1. The default run, which builds the
scene, saves it and renders the 2048 px still at 192 samples, takes 53 s, 26 to 28 s of it the render.
A frame of the animation, by the files' write times (the middle one of each stretch):

| | 640 px, 32 samples | 1920 px, 64 samples | 3840 px, 64 samples, a picture of `--fps 60` |
|---|---|---|---|
| The camera and the lamps moving, nothing else | 4.6 s | 14.3 s | 48.7 s |
| The first wave | 4.7 s | 13.5 s | 49.0 s |
| The contour's layer coming in, the first wave still passing | 6.8 s | 17.7 s | 65.2 s |
| The second wave | 6.7 s | 18.2 s | 64.9 s |
| The hold | 5.9 s | 17.7 s | 61.9 s |
| **All 194 frames** | 18 min | 53 min | 6.1 h (388 pictures) |

So look at a change in the small one first: eighteen times the work (nine times the pixels, twice
the samples) takes three times as long, not eighteen. The contour's layer adds about 1.3 s to a
frame at the small size and about 4 s at the large one, and a wave a tenth of a second to a second:
it is the letters built again, not the picture. At 3840 px a picture takes 3.4 to 3.7 times what a
1920 px frame does, for four times the pixels, and the 388 pictures are 3.6 GB of PNGs.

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
- **A band placed for the still's lens is a floodlight from anywhere else.** Before blaming a lamp
  for letters that go pale under the moving camera, render the frame once with each band and lamp
  left out: the pale S and H looked like the work of the new rims and of the room, and were the key
  band's alone. **And a band that is to stay where the lens sees it turns against the camera, not
  with it**: turned with the camera, the frame that was 12.4 % pale went to 39.4 %.
- **A lamp close to the logo lights by the square of its distance**: its near letters several times
  as hard as the rest, and a narrow one that is also seen by the body under the coat lays a wide
  pale band round its streak. The glint is weak, narrow and seen in mirrorings only for that.
- **The `.mp4` that `--movie` cuts is a look, not a master: a player shows its colours off.**
  Blender 4.2 turns the pictures into YUV with the BT.601 matrix and tags the stream with nothing,
  and a player takes an untagged stream of this size for BT.709. On the last picture of the 3840 px
  movie the green letters' G went from 204 to 185, the pinks' from 92 to 111 and the wall's from 4
  to 12, and the whole picture was 5.7 of 255 off (read as BT.601, which is what the stream holds,
  two other pictures were 1.7 and 1.8 off). The pictures are right. So judge a colour on a picture,
  and cut a movie to keep from the pictures with the repository's encoder, which converts and tags
  BT.709 (H.264 at crf 16, as the trailer's master is; it wants a Python with PyAV, and
  `docs/website.md` says which). It writes `logo-4k60-master.mp4`, which was 1.6 of 255 off on that
  same picture, every colour within 2:

  ```
  python -I Tools\web-capture-encode.py --frames Tools\logo-blender\out\logo-4k60-frames --pattern "logo-*.png" --fps 60 --out Tools\logo-blender\out\logo-4k60 --master
  ```
- **Blender 4.2 is what this is written against.** The script uses the scene's `node_tree` and an
  action's `fcurves`, both of which later versions replace. **A newer Blender is a port, not a
  switch**: Blender 5.3 rendered the scene 4.2 had saved about 15 % faster (14.6 to 15.8 s a frame
  at 1920x1080 and 64 samples against 16.9 to 18.1, the card's own ray tracing on or off alike), and
  not the same picture: at frame 140 the badge sat elsewhere in the frame although the camera and
  the objects reported the same places in both.
