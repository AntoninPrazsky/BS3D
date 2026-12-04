# Builds the game's logo as a Blender scene: "BUBBLE / SHOOTER" in glossy balloon tubes over the "3D" badge.
#
#   blender --background --factory-startup --python build_logo.py -- --blend logo.blend --render logo.png --width 2048
#
# (render-logo.cmd beside this file finds Blender and does that; the arguments are in arguments() and in README.md.)
#
# Everything is made here, from the figures below, so the scene can be rebuilt on any machine with a stock Blender
# 4.2 LTS: every letter is a Bezier curve (its skeleton) carrying one Geometry Nodes modifier that draws the
# balloon's skin round it, smooth across its joints, and lays the dark keyline round that; one material colours
# all of them through a colour ramp per line; the violet contour is cut in the compositor from a mask of plates
# off the same curves, and the glow and the backdrop are laid on there. Frame 0 is the still; from frame 1 a
# second camera and three spot lamps make the animation (see THE ANIMATION among the figures): a camera's move,
# the lamps', and one wave of swelling that runs through the letters.
# The saved .blend is an ordinary scene: open it, move a curve's points, change a ramp, render at any size. It is
# a build product all the same: what is to last is changed HERE, and the scene is built again.
#
# The alphabet started as a copy of Prazsky.Core's LetterShapes (the game's 3D title sweeps the same skeletons), and
# the colours are the ones TitleWordmark sampled off Images/logo/bs3d-logo-2048.png. From here on they are this
# file's own: the logo is drawn fatter here than the game can afford to.

import itertools
import math
import os
import sys

import bmesh
import bpy
import numpy
from mathutils import Quaternion, Vector

# === THE FIGURES ===

# The lines of the logo, top to bottom. The last one sits on the disc.
WORDS = ["BUBBLE", "SHOOTER"]
BADGE = "3D"

# Half the stroke weight, in cap heights (one cap height is one Blender unit). The PNG's strokes are about 0.35 of
# a cap height across.
TUBE_RADIUS = 0.17

# The gap left between two letters' tubes, and between the two lines' tubes. The lines stand far enough apart for
# each to keep a contour of its own with clear paper between the two (see CONTOUR_CLOSING).
DAYLIGHT = 0.04
LINE_GAP = 0.26
# KERNING, in cap heights: what is added to the distance between two neighbours of a line (negative draws them
# together). The layout stands every two letters so that their skeletons' facing edges are a tube and the
# daylight apart, which leaves DAYLIGHT between their ink where the two face each other at one height. A round O
# and a T's arm never do: the O is widest at its middle and the T at its top, so their ink stood 0.159 apart at
# its nearest, four times every other pair's 0.040, and the line read as SHOO TER (the owner, 2026-12-03). With
# this the end of the T's arm sits over the O's shoulder 0.040 from it, as its other end sits by the E. A line
# is centred as it is set, so a kern moves every letter of it. There is little further to go: at -0.185 the two
# letters' ink touches.
KERNING = {("O", "T"): -0.137}

# The dark rim hugging every letter, from the letter's surface, and how flat its shell is against the letter's
# own depth (it is a fatter skin off the same skeleton, squashed towards the letter's middle plane, so from the
# front only the ring outside the letter shows).
KEYLINE_WIDTH = 0.030
KEYLINE_FLATNESS = 0.30

# The badge: its letters' size against the lines', how much flatter than round they are, their gap, their thick
# dark rim, and the disc (its radius, its half thickness, how far it rises behind the line above it, how far
# behind the lines' plane its face stands and how far in front of that face the badge's letters stand).
BADGE_SCALE = 0.64
BADGE_FLATNESS = 0.70
BADGE_DAYLIGHT = 0.06
BADGE_KEYLINE_WIDTH = 0.085
DISC_RADIUS = 0.86
DISC_HALF_THICKNESS = 0.07
DISC_RIM = 0.022
DISC_OVERLAP = 0.15
DISC_BEHIND = 0.32
BADGE_LIFT = 0.10

# The Bezier resolution along a bowl, and the facets round the section of a contour plate's tube (a letter's own
# skin is drawn on a grid: see THE JOINTS).
CURVE_RESOLUTION = 32
TUBE_SIDES = 64

# THE JOINTS. A letter is several strokes pushed into one another, and where two tubes meet they leave a crease:
# a sharp line that a balloon does not have. So a letter is not tubes but ONE SKIN (see Sweep.one_skin): balls
# along its strokes made one solid on a grid of JOINT_VOXEL, skinned, and the skin drawn smooth JOINT_SMOOTHING
# times over, which is what a stretched membrane does to a crease and turns each into a shallow valley. The
# smoothing reaches about JOINT_VOXEL * sqrt(0.4 * JOINT_SMOOTHING) to either side (0.042 as it stands).
# HOW WIDE THE VALLEY IS DECIDES HOW A THIN REFLECTION CROSSES A CORNER (the owner, 2026-12-03: one corner of two
# had a tooth, in the B's counters, under the E's bars, in the T's right bend). The fill band's streak is a thin
# line along the underside of a bar and down the right flank of a stem, not as far from the edge on the one as
# on the other; where the two meet the line has to run along the valley from one to the other, and in a valley
# 0.03 wide (35 steps) it does so in a few pixels and turns back on itself: a tooth. The other corner of each
# pair is the same shape exactly and carries the key's broad streak, which just ends there. At 70 steps the line
# goes round the corner in a bow. More fills the counters: a B's are plainly smaller at 100 steps and small
# ovals at 140. The keyline's grid is coarser by KEYLINE_VOXELS (it is flat and dark and only its outline shows)
# and it is smoothed as far, in fewer steps.
# The letter's skin is then made four faces for one (JOINT_SUBDIVISION levels of Catmull-Clark): on the grid's
# own faces the streaks show the grid, as a weave of fine lines, from about 4000 px of width on.
JOINT_VOXEL = 0.008
JOINT_SMOOTHING = 70
JOINT_SUBDIVISION = 1
KEYLINE_VOXELS = 2.0

# Every letter's own colour, in reading order (sRGB, 0-255): each line its own sweep of the wheel.
WORD_COLOURS = [
    [(251, 58, 194), (253, 102, 65), (252, 105, 20), (255, 217, 41), (159, 252, 77), (59, 228, 73)],
    [(243, 45, 96), (253, 115, 34), (255, 195, 50), (189, 237, 62), (31, 219, 186), (0, 198, 255), (139, 61, 255)],
]
BADGE_COLOURS = [(254, 166, 57), (98, 228, 254)]

KEYLINE_COLOUR = (45, 5, 85)
BADGE_RIM_COLOUR = (50, 0, 100)
DISC_COLOUR_A = (215, 45, 255)      # upper left
DISC_COLOUR_B = (105, 50, 255)      # lower right
DISC_RIM_COLOUR = (60, 10, 120)

# How much of a drawn line's colour is its own light rather than the lamps' (see build_ink_material).
INK_OWN_LIGHT = 0.7

# THE FINISH, one for the letters and the disc: a rubbery body under a clear wet coat (the owner, 2026-12-03: the
# badge and its disc read as soft and half matt beside letters with hard, foil-like mirrorings, and all of it is
# to be a candy balloon). The body's roughness and the coat's, each as the two ends of a fine grain (FINISH_GRAIN
# is how many of its spots lie along one cap height), so a close look at the badge is not at a sterile surface;
# how much of the letters' colour is light scattered inside them rather than off their surface, which softens
# the shade in a joint's valley, and how far it travels there (in cap heights, by the letter's own colour).
FINISH_ROUGHNESS = (0.235, 0.265)
FINISH_COAT = 1.0
FINISH_COAT_ROUGHNESS = (0.040, 0.052)
FINISH_GRAIN = 40.0
BALLOON_SUBSURFACE = 0.2
SUBSURFACE_REACH = 0.06

# The violet contour, in cap heights: how far outside the ink (the keyline's outer edge) its middle runs, how wide
# it is, and how wide a gap it steps over instead of running into (twice the closing: a pocket between an E's bar
# ends and the next letter is narrower, the paper between the two lines is wider). In the saved scene the three
# are the scene's custom properties, and both the plates and the compositor follow them (see build_plate_group).
CONTOUR_COLOUR = (160, 60, 195)
CONTOUR_OFFSET = 0.055
CONTOUR_WIDTH = 0.020
CONTOUR_CLOSING = 0.025
# How flat a contour plate is against a round tube, and whether the contour runs round the disc as well.
PLATE_FLATNESS = 0.01
DISC_IN_CONTOUR = False
# Two of the three render layers (the stage's is further down), each named after the collection it alone renders,
# and the samples a pixel the mask gets: it is flat light, but the line is cut from its edge, and that edge's
# noise would be the line's.
LOGO_LAYER, MASK_LAYER = "Logo", "Contour mask"
MASK_SAMPLES = 32

# The glow: its spread is the deviation of a blur of the finished logo's alpha. Off in a still unless asked for,
# because a glow drawn as light over dark is a purple smudge over a bright picture; the animation ends on
# MOVE_GLOW, because it ends on the backdrop.
GLOW_COLOUR = (170, 70, 255)
GLOW_RADIUS = 0.22
MOVE_GLOW = 0.6

# The light, in two halves that do not see each other's work. THE STREAKS are two bands round the axis to the
# lens (see add_light_arc) that only mirror-like rays see: how far off that axis each stands and how thick it is,
# in degrees (a streak sits at half the first and is half the second wide, on the tube's section), how much of
# the circle it runs round, and its radiance. THE COLOUR is lit by one wide soft lamp up and to the left that no
# mirror-like ray sees (degrees off the axis, its size and its power) and by the room. Kept apart because a band
# bright and wide enough to draw the logo's streak would, as a lamp, bleach every letter to a pastel.
KEY_POLAR, KEY_THICKNESS, KEY_SPAN, KEY_RADIANCE = 66.0, 34.0, 230.0, 24.0
SHEEN_POLAR, SHEEN_THICKNESS, SHEEN_SPAN, SHEEN_RADIANCE = 30.0, 36.0, 230.0, 2.5
FILL_POLAR, FILL_THICKNESS, FILL_SPAN, FILL_RADIANCE = 76.0, 10.0, 130.0, 4.0
SOFT_POLAR, SOFT_SIZE, SOFT_POWER = 42.0, 8.0, 1250.0
WORLD_STRENGTH = 0.30
# WHAT THE TUBES MIRROR BESIDES THE BANDS: a room that only mirror-like rays see, lit from below and a little
# from above (each a colour and a radiance), and a dim lilac between, so that nothing mirrors black: without
# it the underside of every tube mirrors nothing, and the low camera looks at the undersides (the owner,
# 2026-12-03: there the red S and the orange H carried dark stripes). IT IS A GENTLE LIFT, AND NOT WHAT CURED
# THE FOIL: measured on two frames of the reveal it raises the letters by 3 of 255 and the darkest tenth of
# them from 41 to 44. What bleached those letters was the key band (see the bands' rig below). How much of the
# room there is while the camera moves and in the still, as shares: the still keeps some, so the move does not
# end on a different material.
MIRROR_FLOOR = ((1.00, 0.80, 1.00), 0.55)
MIRROR_SKY = ((0.85, 0.88, 1.00), 0.35)
MIRROR_BETWEEN = ((0.50, 0.36, 0.78), 0.12)
MOVE_MIRROR, STILL_MIRROR = 1.0, 0.3

# The stage: a wall behind the logo, which is the backdrop. Its own light is the poster's plum, brightest behind
# the logo's middle and fallen to the corners' colour WALL_GLOW_RADIUS out (both colours are measured off
# Images/logo/logo-9110-x4.png); what the lamps add to that is its paint's, WALL_PAINT. It is a render layer of
# its own, laid under the contour and the glow. THE LOGO IS NOT IN IT: the letters' shadows on a wall close
# behind them made the logo read as lying on a board (the owner, 2026-12-03), so the wall stands well back and
# takes the lamps' pools and no shadow. The layer is blurred in the compositor (STAGE_BLUR, a share of the
# frame's width), which is the lens's depth of field at no cost, and its corners are darkened by VIGNETTE.
STAGE_LAYER = "Stage"
STAGE_SAMPLES = 32
WALL_BEHIND = 4.5
WALL_CENTRE_COLOUR = (72, 22, 105)
WALL_EDGE_COLOUR = (42, 14, 70)
WALL_GLOW_RADIUS = 7.5
WALL_PAINT = (0.16, 0.035, 0.26)
STAGE_BLUR = 0.008
VIGNETTE = 0.25
# THE BUBBLES between the logo and the wall, which give the room its depth while the camera moves: each is where
# it stands across and up from the logo's middle, how far behind the letters' plane, and its radius. They are
# their own light (nothing a lamp does shows on them), brighter at the rim, and they float up by BUBBLE_RISE
# cap heights over the whole animation, the near ones faster. Not in the still.
BUBBLES = [
    (-4.6, 2.1, 2.6, 0.55), (-3.3, -1.9, 1.5, 0.36), (-1.3, 2.7, 3.4, 0.30), (0.8, -2.6, 2.2, 0.44),
    (2.7, 2.4, 3.0, 0.34), (4.7, 0.7, 2.4, 0.60), (3.8, -2.2, 1.4, 0.27), (-5.2, -0.5, 3.6, 0.30),
    (1.9, 0.3, 3.2, 0.24), (-2.2, 0.4, 2.9, 0.26), (0.3, 1.3, 3.8, 0.20), (5.3, -2.7, 3.1, 0.42),
    (-0.6, -0.9, 3.5, 0.33), (-3.9, 0.9, 1.9, 0.22),
]
BUBBLE_RISE = 0.8
BUBBLE_LIGHT = 0.35

# THE RIMS: three wide soft lamps behind the letters' plane, above and to either side, which light the logo
# alone and draw its outline while the camera moves (the owner, 2026-12-03). Each is where it stands from the
# logo's middle, its size across and up, its colour and its power at full. Dark in the still. THEY STAND FAR
# OFF: a lamp's light falls with the square of the distance, so a side lamp 6 from the logo's middle, which is
# 2.6 from the outer letters, lights those nearly six times as hard as the middle of the line. From 9 off it
# is under three times.
RIMS = {
    "Rim top": ((0.0, 2.2, 4.6), (9.0, 2.0), (1.00, 0.95, 1.00), 320.0),
    "Rim left": ((-9.0, 2.0, 0.5), (2.0, 6.0), (0.84, 0.90, 1.00), 420.0),
    "Rim right": ((9.0, 2.0, 0.2), (2.0, 6.0), (1.00, 0.85, 0.95), 420.0),
}
# THE GLINT: a narrow upright lamp in front of the badge that crosses it while the animation opens, so the first
# thing seen is a streak sliding along the edges of the 3, the D and the disc, and not a lamp struck all at once
# (the owner, 2026-12-03: the opening came on in a jump and burnt the disc's upper edge out). Where it stands
# from the badge when it is across from it, how far to either side it travels, its size, its colour, its power.
# IT IS SEEN IN MIRRORINGS ONLY: this close, a lamp of a few hundred watts that also lit would give the badge
# more light than the still's lamp does, and the disc is to come out of the dark, not go pale. AND IT IS
# NARROW AND WEAK: the body under the coat mirrors it too, as a wide pale band round the streak, and at 0.26
# wide and 420 W the pale part of the frame was 6.3 % at its most during the medal; as it stands, 2.8 %.
GLINT = ((0.0, -2.6, 1.2), 3.2, (0.12, 2.6), (1.00, 0.96, 0.92), 130.0)

# The animation's three spot lamps, which are dark in the still: where each stands from the logo's middle, its
# colour, its cone in degrees and its power at full. One low and warm in front; a blue one high on the left and
# a magenta one level on the right. A spot lights about a quarter of what the soft lamp does watt for watt, and
# one bright enough to read on the wall bleaches a letter, which is why the three never share one part of the
# logo (see the sweeps in animate).
SPOTS = {
    "Spot warm": ((-2.8, -4.2, -3.4), (1.00, 0.84, 0.66), 36.0, 1700.0),
    "Spot blue": ((-7.0, -1.5, 3.5), (0.36, 0.52, 1.00), 28.0, 3200.0),
    "Spot magenta": ((7.0, -1.2, 0.5), (1.00, 0.28, 0.80), 28.0, 3200.0),
}
SPOT_RADIUS = 0.15
# A spot that is out keeps this share of its power while the animation runs, and is at nothing only in the
# still. A lamp at nothing at all drops out of the renderer's choice of lamps, the picture's grain falls anew
# from that frame on, and every edge shifts by a hair on the one frame where it happens. Measured at 640 px
# where two spots go out on the frame the last letter comes to rest: frame to frame the picture changed by 0.13
# of 255 before it, 0.49 on it and 0.01 after; with this, 0.13, 0.07 and 0.01.
SPOT_OUT = 1e-6
# What the move starts on, as shares of the still's: the soft lamp, the room's light and the wall's own. Dark
# enough that the spots are what is seen, and that their pools show on the wall.
MOVE_SOFT, MOVE_WORLD, MOVE_WALL = 0.0, 0.15, 0.30
# THE BANDS TURN AGAINST THE ANIMATION'S CAMERA: they hang on a rig (see build_studio) whose axis follows that
# camera's axis MIRRORED in the letters' plane, because a letter's face is a mirror: when the lens goes down
# and looks up, what the face shows it goes up. A band is placed for one lens: seen through it, a tube mirrors
# the key along one flank, as a streak. Left standing while the camera went low, the key was mirrored in the
# middle of every tube's face and of the disc's. At its full radiance that bleached the red S and the orange H
# to a pale pink with dark flecks, which read as foil, and burnt the disc's upper edge out in the opening (the
# owner, 2026-12-03, of both); turned down to a fifth it still left the S pale (on a frame of the settle 12.4 %
# of the letters' pixels were pale with it and 3.2 % without). TURNED WITH THE CAMERA INSTEAD OF AGAINST IT,
# the same frame was 39.4 % pale.
# How far up from those towards the still's the three are when the camera comes to stand. Not all the way: the
# lamps move until the last letter is at rest (the owner, 2026-12-02: lit and moving for the whole of it, until
# the end that copies the bitmap), and what the spots do can only be seen while the soft lamp is short of full.
SETTLE_LIGHT = 0.8

# The sparkles: four-pointed stars on a letter's shoulder, as (line, letter in the line, x and y on the glyph's
# grid, tip length in cap heights), and how far in front of the tube's face they float.
SPARKLES = [
    (0, 0, -0.07, 1.07, 0.20),
    (0, 2, -0.07, 1.07, 0.24),
    (0, 3, -0.07, 1.07, 0.17),
    (1, 6, 0.50, 0.94, 0.13),
]
SPARKLE_LIFT = 0.05

# THE ANIMATION, in frames at FPS. Frame 0 is the still: the logo at rest in front of a lens with no perspective,
# which is what a single picture is rendered at. From frame 1 a second camera makes one move in three parts:
#   THE MEDAL    close on the "3D" badge from low in front of it, looking up
#   THE REVEAL   from the same spot the camera looks higher and its lens opens, and the whole logo towers over it
#   THE SETTLE   it pulls back and up to the still's own view, its lens lengthening as it goes so the logo keeps
#                its size while the perspective drains out of it
# and then stands: the second of THE WAVES (below) runs through the letters, and the picture holds for HOLD
# frames as the still. Each part is (first frame, last frame). SIX AND A HALF SECONDS IN ALL (the owner,
# 2026-12-03: twelve were long for a logo; the medal under a second, the move under three, the rest under three).
# THE SETTLE STARTS BEFORE THE REVEAL IS OVER, so the camera never stands between the two: the reveal is what is
# left of the medal's view, going out of the settle's pose (see the camera in animate).
FPS = 30
SHOT_MEDAL = (1, 27)
SHOT_REVEAL = (27, 62)
SHOT_SETTLE = (50, 113)
HOLD = 36
# The contour and the glow are drawn for the flat view: they come in over the settle's last frames, this many.
CONTOUR_FADE = 14
# THE CHARGE. The glow does not fade in to where it stays: it overshoots, GLOW_PULSE times as strong on the frame
# after the camera comes to stand, and for a few frames round that one the logo's own light blooms over the
# picture (FLASH is how much of a wide blur of the logo is added at its height, FLASH_SPREAD the blur's
# deviation as a share of the frame's width). The change from the moving lamps' mirrorings to the still's
# happens under it (the owner, 2026-12-03: there the logo is to be charged with energy).
GLOW_PULSE = 2.2
FLASH = 0.45
FLASH_SPREAD = 0.012
# Where the low camera stands: across from the logo's middle, in front of the letters' plane, and below the disc's
# lowest point. Straight in front on purpose: from off to a side the rows slant across the frame, and the logo
# reads as lying on a floor instead of towering. Then the lens at the medal shot's two ends, at the reveal's end
# and at the settle's end (mm on a 36 mm sensor).
LOW_CAMERA = (0.0, -3.0, -0.47)
MEDAL_LENS = (58.0, 50.0)
REVEAL_LENS = 17.5
SETTLE_LENS = 100.0
# THE SETTLE IS ONE SHARE OF THE WAY, from 0 at the low camera to 1 at the still's view, and everything the lens
# shows follows that one figure (see settle_pose): how near the camera is, where it looks and how long its lens
# is. Keyed apart, each with its own ease, they do not arrive together, and the eye reads every arrival as a
# jolt: an aim that reached the logo's middle 50 frames before the camera did pushed the logo's top 3 % of the
# frame towards the edge and drew it back within thirty frames, and what the lens saw move slowed to a third and
# sped up again (the owner, 2026-12-02: the centring was too sharp, the move robotic; it is to be as fluid as
# can be). The share's own ease is slow at both ends and slower into the end than out of the start:
# SETTLE_LANDING is how much (1 is the same at both ends; the owner, 2026-12-03: a plainer gathering of speed
# and a longer landing, and the logo is to sit down on its last size at once, with no coming back to it).
SETTLE_LANDING = 1.7
# THE WAVES. Every letter is there from the first frame; twice they swell one after another in reading order,
# past their own weight and back, like a breath passing down the lines (the owner, 2026-12-02: playful, this is
# a fun game). The first passes while the camera pulls back, and under a moving camera a swelling alone is lost
# (the owner, 2026-12-03), so there a letter also comes towards the lens and nods at it, which slides the
# streaks along it; FIRST_WAVE switches that wave off, for a look at the move with the last wave alone. The
# second starts as the camera comes to stand, with nothing between, quicker and springier: up fast, back past
# rest, a small rebound. It ends on THE BADGE: when the words' last letter is at its fullest the 3 and the D pop
# together, further than any letter, and the disc behind them pulses with them.
# A wave is:
#   first      its first frame
#   stagger    the frames from one letter's turn to the next one's
#   swell      how much of their radius the strokes swell by
#   growth     how much the whole letter grows
#   forward    how far it comes towards the lens, in cap heights
#   nod        how far its top tips towards the lens, in degrees
#   shape      one letter's swelling as (frames, share of the full swell) from rest
#   badge      None when the 3 and the D just take their turns after the words' last letter; or (frames after
#              that letter's turn, swell, growth, the disc's growth) for a pop of the two together
# A LETTER THAT SWELLS IS MADE ROOM FOR: its neighbours along the line move apart by what it gained, so the gap
# between two letters stays what it is at rest (see the waves in animate). That gap is a quarter of a stroke's
# radius, and two swollen letters with nowhere to go stand inside one another: glued, which a row of balloons
# never is. AND ITS NEIGHBOURS LEAN AWAY FROM IT, by WAVE_LEAN degrees at its fullest, as rubber letters pressed
# together do (the owner, 2026-12-03); a letter that leans is made room for as well.
FIRST_WAVE = True
WAVE_LEAN = 2.5
WAVES = (
    {"first": 62, "stagger": 2, "swell": 0.35, "growth": 0.0, "forward": 0.08, "nod": 3.0,
     "shape": ((7, 1.0), (7, -0.15), (5, 0.0)), "badge": None},
    {"first": 111, "stagger": 2, "swell": 0.28, "growth": 0.16, "forward": 0.0, "nod": 0.0,
     "shape": ((5, 1.0), (5, -0.25), (4, 0.10), (4, 0.0)), "badge": (5, 0.32, 0.22, 0.09)},
)


def wave_turns(wave):
    """The frame each letter's turn comes on in a wave, in reading order, the badge's letters last."""
    turns = [wave["first"] + wave["stagger"] * order for order in range(len("".join(WORDS)))]
    if wave["badge"]:
        return turns + [turns[-1] + wave["badge"][0]] * len(BADGE)
    return turns + [turns[-1] + wave["stagger"] * (order + 1) for order in range(len(BADGE))]


# Each wave's first frame, and the last one on which a letter is anything but at rest.
WAVE_SPANS = [(wave["first"], max(wave_turns(wave)) + sum(frames for frames, _ in wave["shape"]))
              for wave in WAVES]
LAST_FRAME = WAVE_SPANS[-1][1] + HOLD
# THE STARS come on as the glow does, one SPARKLE_STAGGER frames after another: each grows from nothing past its
# size and back (SPARKLE_POP, as (frames, size)) while it turns SPARKLE_TURN degrees into place. From then on it
# never stands: its size and its light go gently down and up again (SPARKLE_BREATH: the frames one way, how much
# smaller, how much dimmer), so the hold is not a frozen picture (the owner, 2026-12-03).
SPARKLE_STAGGER = 3
SPARKLE_POP = ((4, 1.25), (3, 0.85), (3, 1.0))
SPARKLE_TURN = 45.0
SPARKLE_BREATH = (7, 0.10, 0.45)
# The frame the animation is fitted to when no aspect is asked for, and the space it leaves round the ink.
MOVE_ASPECT = 16.0 / 9.0
MOVE_MARGIN = 0.75

# Empty space left round the ink in a still's frame, in cap heights.
MARGIN = 0.30

# === THE ALPHABET ===
#
# Every glyph on one grid: the baseline at y = 0, the cap height at 1, the left edge of the skeleton at x = 0. A
# glyph is its advance and its splines; a spline is a chain of segments that leave each other tangentially, so a
# corner (the L's, the stem meeting a bar) is two splines that share the corner's point.
#   ("L", x0, y0, x1, y1)                 a straight segment
#   ("A", cx, cy, rx, ry, from, to)       an elliptical arc in degrees, 0 towards +x, 90 towards +y, travelled
#                                         in the direction the two angles imply
#
# A STROKE THAT MEETS ANOTHER RUNS TO ITS AXIS, and a corner is two strokes that share an end. The letter is then
# exactly what a balloon cut in its shape would be: the skin of every ball of the stroke's radius along the
# skeleton, one ridge that branches, flat along the top of a bar from the stem's corner on (the owner, 2026-12-02).
# A stroke that stops short of the other's axis is a sausage laid against it: its round end stands beside the
# other's, the outline dips between the two and a valley crosses the ridge there, which is what made the B, the L,
# the E, the R and the D read as glued together while their strokes started 0.15 beside the stem's end. (That
# short stop was for tubes, which cut each other along a mitre when their axes meet. One skin has no mitre: the
# two strokes leave only a groove in the inner corner, and the smoothing makes a fillet of it, see THE JOINTS.)

def L(x0, y0, x1, y1):
    return ("L", x0, y0, x1, y1)


def A(cx, cy, rx, ry, a0, a1):
    return ("A", cx, cy, rx, ry, a0, a1)


GLYPHS = {
    "B": (0.62, [
        [L(0.00, 0.00, 0.00, 1.00)],
        [L(0.00, 1.00, 0.30, 1.00), A(0.30, 0.75, 0.26, 0.25, 90, -90), L(0.30, 0.50, 0.00, 0.50)],
        [A(0.32, 0.25, 0.30, 0.25, 90, -90), L(0.32, 0.00, 0.00, 0.00)],
    ]),
    "U": (0.62, [
        [L(0.00, 1.00, 0.00, 0.25), A(0.31, 0.25, 0.31, 0.25, 180, 360), L(0.62, 0.25, 0.62, 1.00)],
    ]),
    "L": (0.50, [
        [L(0.00, 1.00, 0.00, 0.00)],
        [L(0.00, 0.00, 0.50, 0.00)],
    ]),
    "E": (0.54, [
        [L(0.00, 0.00, 0.00, 1.00)],
        [L(0.00, 1.00, 0.54, 1.00)],
        [L(0.00, 0.50, 0.48, 0.50)],
        [L(0.00, 0.00, 0.54, 0.00)],
    ]),
    # Two bowls flowing through the waist (0.29, 0.50) with a common horizontal tangent: one spline, from the
    # upper right terminal to the lower left one.
    "S": (0.58, [
        [A(0.29, 0.75, 0.29, 0.25, 20, 270), A(0.29, 0.25, 0.29, 0.25, 90, -160)],
    ]),
    "H": (0.62, [
        [L(0.00, 0.00, 0.00, 1.00)],
        [L(0.62, 0.00, 0.62, 1.00)],
        [L(0.00, 0.50, 0.62, 0.50)],
    ]),
    "O": (0.80, [
        [A(0.40, 0.50, 0.40, 0.50, 90, 450)],
    ]),
    "T": (0.58, [
        [L(0.00, 1.00, 0.58, 1.00)],
        [L(0.29, 0.00, 0.29, 1.00)],
    ]),
    # The leg leaves the bowl's lower bar from that bar's axis.
    "R": (0.60, [
        [L(0.00, 0.00, 0.00, 1.00)],
        [L(0.00, 1.00, 0.30, 1.00), A(0.30, 0.75, 0.28, 0.25, 90, -90), L(0.30, 0.50, 0.00, 0.50)],
        [L(0.24, 0.50, 0.60, 0.00)],
    ]),
    # The 3's waist is a cusp (both bowls open to the left), so its two bowls are two splines.
    "3": (0.56, [
        [A(0.28, 0.75, 0.28, 0.25, 160, -90)],
        [A(0.28, 0.25, 0.28, 0.25, 90, -160)],
    ]),
    "D": (0.64, [
        [L(0.00, 0.00, 0.00, 1.00)],
        [L(0.00, 1.00, 0.28, 1.00), A(0.28, 0.50, 0.36, 0.50, 90, -90), L(0.28, 0.00, 0.00, 0.00)],
    ]),
}

# The glyphs' counters, for the contour: it runs round a letter and never inside one, so a letter's counter is
# shut in the contour's mask by a polygon over it. A polygon's corners lie on the strokes' axes, so its edge is
# under the ink all the way round and it may cut a bowl's corner.
COUNTERS = {
    "B": [[(0.00, 0.50), (0.30, 0.50), (0.56, 0.75), (0.30, 1.00), (0.00, 1.00)],
          [(0.00, 0.00), (0.32, 0.00), (0.62, 0.25), (0.32, 0.50), (0.00, 0.50)]],
    "O": [[(0.40 + 0.40 * math.cos(math.radians(a)), 0.50 + 0.50 * math.sin(math.radians(a)))
           for a in range(0, 360, 20)]],
    "R": [[(0.00, 0.50), (0.30, 0.50), (0.58, 0.75), (0.30, 1.00), (0.00, 1.00)]],
}

CAP_HEIGHT = 1.0


def srgb_to_linear(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def linear_rgba(colour, alpha=1.0):
    return (srgb_to_linear(colour[0]), srgb_to_linear(colour[1]), srgb_to_linear(colour[2]), alpha)


def set_ramp(ramp, stops):
    """A colour ramp's stops, as (position, colour) in rising order, read back: a ramp keeps its stops sorted."""
    elements = ramp.elements
    while len(elements) < len(stops):
        elements.new(0.0)
    # All to the bottom, then placed from the top down, so no stop ever passes another on its way.
    for element in elements:
        element.position = 0.0
    for index in range(len(stops) - 1, -1, -1):
        elements[index].position = stops[index][0]
    for index, (position, colour) in enumerate(stops):
        elements[index].color = colour
        if abs(elements[index].position - position) > 1e-5:
            raise SystemExit("[logo] A colour ramp did not keep its stops in the order they were given")


# === CURVES ===

def bezier_segments(segment):
    """One authored segment as cubic Beziers: a list of (p0, p1, p2, p3) in glyph space."""
    if segment[0] == "L":
        _, x0, y0, x1, y1 = segment
        p0, p3 = Vector((x0, y0)), Vector((x1, y1))
        third = (p3 - p0) / 3.0
        return [(p0, p0 + third, p3 - third, p3)]

    _, cx, cy, rx, ry, a0, a1 = segment
    a0, a1 = math.radians(a0), math.radians(a1)
    count = max(1, math.ceil(abs(a1 - a0) / (math.pi / 2.0) - 1e-6))
    step = (a1 - a0) / count
    # The handle length that puts a cubic within 0.03 % of a quarter circle; it carries the sweep's sign.
    k = 4.0 / 3.0 * math.tan(step / 4.0)
    cubics = []
    for i in range(count):
        t0, t1 = a0 + step * i, a0 + step * (i + 1)
        p0 = Vector((cx + rx * math.cos(t0), cy + ry * math.sin(t0)))
        p3 = Vector((cx + rx * math.cos(t1), cy + ry * math.sin(t1)))
        d0 = Vector((-rx * math.sin(t0), ry * math.cos(t0)))
        d3 = Vector((-rx * math.sin(t1), ry * math.cos(t1)))
        cubics.append((p0, p0 + d0 * k, p3 - d3 * k, p3))
    return cubics


def add_spline(curve, chain, origin):
    """A chain of segments as one Bezier spline, standing in the XZ plane about origin."""
    cubics = [c for segment in chain for c in bezier_segments(segment)]
    closed = (cubics[0][0] - cubics[-1][3]).length < 1e-6
    count = len(cubics) if closed else len(cubics) + 1

    spline = curve.splines.new("BEZIER")
    spline.bezier_points.add(count - 1)
    spline.use_cyclic_u = closed
    spline.resolution_u = CURVE_RESOLUTION

    def place(p):
        return Vector((p.x - origin.x, 0.0, p.y - origin.y))

    for i in range(count):
        point = spline.bezier_points[i]
        after = cubics[i] if i < len(cubics) else None
        before = cubics[i - 1] if i > 0 else (cubics[-1] if closed else None)
        co = after[0] if after else before[3]
        right = after[1] if after else co + (co - before[2])
        left = before[2] if before else co - (after[1] - co)
        point.co = place(co)
        point.handle_left = place(left)
        point.handle_right = place(right)
        point.handle_left_type = "ALIGNED"
        point.handle_right_type = "ALIGNED"


def kern(word, index):
    """What KERNING adds between a word's letter at that index and the next."""
    return KERNING.get((word[index], word[index + 1]), 0.0) if index + 1 < len(word) else 0.0


def word_width(word, tracking):
    return (sum(GLYPHS[c][0] for c in word) + tracking * (len(word) - 1)
            + sum(kern(word, index) for index in range(len(word))))


# === GEOMETRY NODES: the balloon's skin, its keyline and its contour plates ===

def new_socket(tree, name, kind, in_out="INPUT", default=None, minimum=None):
    socket = tree.interface.new_socket(name=name, in_out=in_out, socket_type=kind)
    if default is not None:
        socket.default_value = default
    if minimum is not None:
        socket.min_value = minimum
    return socket


class Sweep:
    """
    A modifier's node tree in the making, and the one thing both of this file's modifiers are made of: a SHELL,
    which is what stands a given radius from the object's curve, round at every open end, squashed in depth. A
    letter's and its keyline's are ONE SKIN each (see one_skin); a contour plate's is tubes and spheres as they
    come (see tubes), because a plate is flat and matte and only its outline is ever seen.
    """

    def __init__(self, name, tubes=False):
        self.tree = bpy.data.node_groups.new(name, "GeometryNodeTree")
        self.tree.is_modifier = True
        new_socket(self.tree, "Geometry", "NodeSocketGeometry")
        new_socket(self.tree, "Geometry", "NodeSocketGeometry", in_out="OUTPUT")
        self.links = self.tree.links
        self.source = self.node("NodeGroupInput")
        self.result = self.node("NodeGroupOutput")
        self.point_radius = self.node("GeometryNodeInputRadius")
        if tubes:
            new_socket(self.tree, "Sides", "NodeSocketInt", default=TUBE_SIDES, minimum=8)
            # The ends that want a dome: both ends of every spline that is not closed.
            ends = self.node("GeometryNodeCurveEndpointSelection")
            cyclic = self.node("GeometryNodeInputSplineCyclic")
            open_spline = self.node("FunctionNodeBooleanMath", operation="NOT")
            self.domed = self.node("FunctionNodeBooleanMath", "Open ends", operation="AND")
            self.links.new(cyclic.outputs["Cyclic"], open_spline.inputs[0])
            self.links.new(ends.outputs["Selection"], self.domed.inputs[0])
            self.links.new(open_spline.outputs["Boolean"], self.domed.inputs[1])
            self.half_sides = self.math("DIVIDE", self.source.outputs["Sides"], 2.0)

    def input(self, name, kind, default=None, minimum=None):
        new_socket(self.tree, name, kind, default=default, minimum=minimum)
        return self.source.outputs[name]

    def node(self, kind, label=None, **properties):
        n = self.tree.nodes.new(kind)
        if label:
            n.label = label
        for key, value in properties.items():
            setattr(n, key, value)
        return n

    def math(self, operation, a, b, label=None):
        n = self.node("ShaderNodeMath", label, operation=operation)
        for socket, value in zip(n.inputs, (a, b)):
            if isinstance(value, (int, float)):
                socket.default_value = value
            else:
                self.links.new(value, socket)
        return n.outputs[0]

    def tubes(self, radius, label):
        """A tube of this radius along every spline and a sphere on every open end: a shell with its creases."""
        links, source = self.links, self.source
        section = self.node("GeometryNodeCurvePrimitiveCircle", label + ": section")
        links.new(source.outputs["Sides"], section.inputs["Resolution"])
        links.new(radius, section.inputs["Radius"])

        tube = self.node("GeometryNodeCurveToMesh", label + ": tube")
        links.new(source.outputs["Geometry"], tube.inputs["Curve"])
        links.new(section.outputs["Curve"], tube.inputs["Profile Curve"])

        dome = self.node("GeometryNodeMeshUVSphere", label + ": dome")
        links.new(source.outputs["Sides"], dome.inputs["Segments"])
        links.new(self.half_sides, dome.inputs["Rings"])
        links.new(radius, dome.inputs["Radius"])

        domes = self.node("GeometryNodeInstanceOnPoints", label + ": a dome on every open end")
        links.new(source.outputs["Geometry"], domes.inputs["Points"])
        links.new(self.domed.outputs["Boolean"], domes.inputs["Selection"])
        links.new(dome.outputs["Mesh"], domes.inputs["Instance"])
        links.new(self.point_radius.outputs["Radius"], domes.inputs["Scale"])
        realized = self.node("GeometryNodeRealizeInstances")
        links.new(domes.outputs["Instances"], realized.inputs["Geometry"])

        joined = self.node("GeometryNodeJoinGeometry")
        links.new(tube.outputs["Mesh"], joined.inputs["Geometry"])
        links.new(realized.outputs["Geometry"], joined.inputs["Geometry"])
        return joined.outputs["Geometry"]

    def one_skin(self, radius, smoothing, voxel, label, subdivision=0):
        """
        The same shell as ONE SKIN, its joints smooth (see THE JOINTS among the figures). A ball of the tube's
        radius every half voxel along every stroke, the balls made one solid, the solid skinned: that is the
        tubes and their round ends with nothing inside them, and every crease still in it. Then each point of the
        skin is moved to the middle of its neighbours, `smoothing` times over, and with `subdivision` every face
        is made four that many times.

        Balls, and not the tubes' own mesh made a solid: tubes pushed into one another are full of walls inside
        the letter, a solid made of a mesh measures its depth from those walls too, and its skin comes out torn
        along every joint and necked under every round end.

        Smoothing also pulls a tube in, by the square of its reach over twice the tube's radius, and the skin
        lies half a voxel inside the balls: the balls are made larger by both, so a stroke keeps its weight.
        """
        links, source = self.links, self.source
        strokes = self.node("GeometryNodeResampleCurve", label + ": a point every half voxel", mode="LENGTH")
        strokes.inputs["Length"].default_value = voxel / 2.0
        links.new(source.outputs["Geometry"], strokes.inputs["Curve"])
        points = self.node("GeometryNodeCurveToPoints", mode="EVALUATED")
        links.new(strokes.outputs["Curve"], points.inputs["Curve"])

        reach_squared = self.math("MULTIPLY", smoothing, 0.4 * voxel * voxel, label + ": smoothing's reach, squared")
        pulled_in = self.math("DIVIDE", reach_squared, self.math("MULTIPLY", radius, 2.0))
        ball = self.math("ADD", self.math("ADD", radius, 0.5 * voxel), pulled_in, label + ": ball's radius")
        solid = self.node("GeometryNodePointsToVolume", label + ": one solid", resolution_mode="VOXEL_SIZE")
        solid.inputs["Voxel Size"].default_value = voxel
        links.new(points.outputs["Points"], solid.inputs["Points"])
        links.new(self.math("MULTIPLY", ball, self.point_radius.outputs["Radius"]), solid.inputs["Radius"])
        skin = self.node("GeometryNodeVolumeToMesh", label + ": its skin", resolution_mode="GRID")
        skin.inputs["Threshold"].default_value = 0.5
        links.new(solid.outputs["Volume"], skin.inputs["Volume"])

        position = self.node("GeometryNodeInputPosition")
        among = self.node("GeometryNodeBlurAttribute", label + ": the middle of its neighbours",
                          data_type="FLOAT_VECTOR")
        among.inputs["Weight"].default_value = 1.0
        links.new(position.outputs["Position"], among.inputs["Value"])
        links.new(smoothing, among.inputs["Iterations"])
        smoothed = self.node("GeometryNodeSetPosition", label + ": joints drawn smooth")
        links.new(skin.outputs["Mesh"], smoothed.inputs["Geometry"])
        links.new(among.outputs["Value"], smoothed.inputs["Position"])
        if not subdivision:
            return smoothed.outputs["Geometry"]
        finer = self.node("GeometryNodeSubdivisionSurface", label + ": four faces for one")
        finer.inputs["Level"].default_value = subdivision
        links.new(smoothed.outputs["Geometry"], finer.inputs["Mesh"])
        return finer.outputs["Mesh"]

    def shell(self, radius, flatness, material, label, towards_lens=0.0, smoothing=None, voxel=JOINT_VOXEL,
              subdivision=0):
        links = self.links
        if smoothing is None:
            body = self.tubes(radius, label)
        else:
            body = self.one_skin(radius, smoothing, voxel, label, subdivision)
        smooth = self.node("GeometryNodeSetShadeSmooth")
        links.new(body, smooth.inputs["Geometry"])

        # Depth is the object's own Y (the letters stand in XZ), and the lens is on its negative side.
        squash = self.node("ShaderNodeCombineXYZ")
        squash.inputs["X"].default_value = 1.0
        squash.inputs["Z"].default_value = 1.0
        if isinstance(flatness, (int, float)):
            squash.inputs["Y"].default_value = flatness
        else:
            links.new(flatness, squash.inputs["Y"])
        placed = self.node("GeometryNodeTransform", label + ": depth")
        placed.inputs["Translation"].default_value = (0.0, -towards_lens, 0.0)
        links.new(smooth.outputs["Geometry"], placed.inputs["Geometry"])
        links.new(squash.outputs["Vector"], placed.inputs["Scale"])

        painted = self.node("GeometryNodeSetMaterial", label + ": material")
        links.new(placed.outputs["Geometry"], painted.inputs["Geometry"])
        links.new(material, painted.inputs["Material"])
        return painted.outputs["Geometry"]

    def finish(self, *geometries):
        joined = self.node("GeometryNodeJoinGeometry")
        for geometry in geometries:
            self.links.new(geometry, joined.inputs["Geometry"])
        self.links.new(joined.outputs["Geometry"], self.result.inputs["Geometry"])
        # Laid out in the order they were made, so the tree can be read when it is opened.
        for i, n in enumerate(self.tree.nodes):
            n.location = (220 * (i // 4), -200 * (i % 4))
        self.result.location = (220 * (len(self.tree.nodes) // 4 + 1), 0)
        return self.tree


def build_tube_group(balloon, keyline):
    """A letter: the balloon's skin and, round it, the dark keyline (a fatter, flatter skin off the same curve)."""
    sweep = Sweep("BS3D Balloon Tube")
    weight = sweep.input("Radius", "NodeSocketFloat", TUBE_RADIUS, 0.0)
    flatness = sweep.input("Flatness", "NodeSocketFloat", 1.0, 0.01)
    keyline_width = sweep.input("Keyline Width", "NodeSocketFloat", KEYLINE_WIDTH, 0.0)
    keyline_flatness = sweep.input("Keyline Flatness", "NodeSocketFloat", KEYLINE_FLATNESS, 0.01)
    smoothing = sweep.input("Joint Smoothing", "NodeSocketInt", JOINT_SMOOTHING, 0)
    material = sweep.input("Material", "NodeSocketMaterial", balloon)
    keyline_material = sweep.input("Keyline Material", "NodeSocketMaterial", keyline)
    # What the animation's wave keys: 1 is the letter at its own weight. The keyline swells with it.
    swelling = sweep.input("Inflation", "NodeSocketFloat", 1.0, 0.0)
    radius = sweep.math("MULTIPLY", weight, swelling, "Swollen radius")

    letter = sweep.shell(radius, flatness, material, "Letter", smoothing=smoothing, subdivision=JOINT_SUBDIVISION)
    # The keyline's depth is a share of the letter's own, so a flat letter keeps its rim behind its face. Its
    # joints are smoothed as far as the letter's, so the rim is as wide in a letter's corners as along its
    # strokes: on a grid KEYLINE_VOXELS coarser, that is the square of it fewer steps.
    rim = sweep.shell(sweep.math("ADD", radius, keyline_width, "Keyline radius"),
                      sweep.math("MULTIPLY", flatness, keyline_flatness, "Keyline depth"),
                      keyline_material, "Keyline", voxel=JOINT_VOXEL * KEYLINE_VOXELS,
                      smoothing=sweep.math("DIVIDE", smoothing, KEYLINE_VOXELS ** 2, "Keyline smoothing"))
    return sweep.finish(letter, rim)


def drive(owner, path, expression, **variables):
    """
    A driver on owner's property at path. A variable is (ID, the ID's kind, a property's path on it). The
    expression is kept to what Blender evaluates itself, without Python, so the file needs no leave to run scripts.
    """
    driver = owner.driver_add(path).driver
    driver.type = "SCRIPTED"
    for name, (target, kind, target_path) in variables.items():
        variable = driver.variables.new()
        variable.name = name
        variable.type = "SINGLE_PROP"
        variable.targets[0].id_type = kind
        variable.targets[0].id = target
        variable.targets[0].data_path = target_path
    driver.expression = expression
    if not driver.is_simple_expression:
        raise SystemExit("[logo] A driver Blender would need Python for: " + expression)


def contour_figures(scene):
    """The contour's three figures as the scene's custom properties, and how a driver names them."""
    figures = (("contour_offset", CONTOUR_OFFSET, "From the ink to the middle of the contour, in cap heights"),
               ("contour_width", CONTOUR_WIDTH, "The contour's width, in cap heights"),
               ("contour_closing", CONTOUR_CLOSING, "Half the widest gap the contour steps over, in cap heights"))
    for name, value, tip in figures:
        scene[name] = value
        scene.id_properties_ui(name).update(min=0.0, max=1.0, soft_min=0.0, soft_max=0.2, precision=3,
                                            description=tip)
    return {name.split("_")[1]: (scene, "SCENE", '["%s"]' % name) for name, _, _ in figures}


def build_plate_group(mask, scene):
    """
    THE CONTOUR is the outline of one mask, and the mask is a render layer of its own (see build_layers) holding a
    flat plate off every letter's curve, a polygon over every counter and a plate behind the disc. A plate reaches
    past the letter's ink by the contour's outer edge AND BY THE CLOSING, and the compositor takes the closing off
    again (see build_compositor): a gap narrower than twice the closing is shut by the plates and stays shut, so
    the line steps over a pocket between two letters instead of leaving a scrap of itself inside it. Everywhere
    else the mask's edge comes back to exactly where the line's outer edge belongs.

    Geometry and not a blur of the picture's alpha: a line cut from a blur at some level leaves scraps wherever a
    gap's middle happens to lie at that level, and which gaps those are changes with every figure.

    How far a plate reaches is one node inside the group, driven by the scene's three contour properties.
    """
    sweep = Sweep("BS3D Contour Plate", tubes=True)
    ink = sweep.input("Ink Radius", "NodeSocketFloat", TUBE_RADIUS + KEYLINE_WIDTH, 0.0)
    material = sweep.input("Material", "NodeSocketMaterial", mask)

    reach = sweep.node("ShaderNodeValue", "Past the ink: the contour's outer edge and the closing (driven)")
    reach.name = "Reach"
    reach.outputs[0].default_value = CONTOUR_OFFSET + CONTOUR_WIDTH / 2.0 + CONTOUR_CLOSING
    drive(sweep.tree, 'nodes["Reach"].outputs[0].default_value', "offset + width / 2 + closing",
          **contour_figures(scene))
    return sweep.finish(sweep.shell(sweep.math("ADD", ink, reach.outputs[0], "Plate's radius"), PLATE_FLATNESS,
                                    material, "Plate"))


# === MATERIALS ===

def principled(material):
    material.use_nodes = True
    return material.node_tree.nodes["Principled BSDF"]


def build_balloon_material():
    """One material for every letter: the colour comes off a ramp per line, read at the letter's own place in it."""
    material = bpy.data.materials.new("BS3D Balloon")
    shader = principled(material)
    nodes, links = material.node_tree.nodes, material.node_tree.links

    place = nodes.new("ShaderNodeAttribute")
    place.attribute_type = "OBJECT"
    place.attribute_name = "bs3d_u"
    place.label = "Letter's place in its line (0-1)"
    place.location = (-1100, 300)
    row = nodes.new("ShaderNodeAttribute")
    row.attribute_type = "OBJECT"
    row.attribute_name = "bs3d_row"
    row.label = "Line (0, 1, 2 = badge)"
    row.location = (-1100, -200)

    ramps = []
    palettes = WORD_COLOURS + [BADGE_COLOURS]
    names = WORDS + [BADGE]
    for index, palette in enumerate(palettes):
        ramp = nodes.new("ShaderNodeValToRGB")
        ramp.label = ramp.name = names[index] + " colours"
        ramp.location = (-800, 500 - 300 * index)
        set_ramp(ramp.color_ramp, [(i / (len(palette) - 1), linear_rgba(colour)) for i, colour in enumerate(palette)])
        links.new(place.outputs["Fac"], ramp.inputs["Fac"])
        ramps.append(ramp)

    colour = ramps[0].outputs["Color"]
    for index in range(1, len(ramps)):
        past = nodes.new("ShaderNodeMath")
        past.operation = "GREATER_THAN"
        past.inputs[1].default_value = index - 0.5
        past.location = (-500, 300 - 300 * index)
        links.new(row.outputs["Fac"], past.inputs[0])
        mix = nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.location = (-300, 400 - 300 * index)
        links.new(past.outputs[0], mix.inputs[0])
        links.new(colour, mix.inputs[6])
        links.new(ramps[index].outputs["Color"], mix.inputs[7])
        colour = mix.outputs[2]

    links.new(colour, shader.inputs["Base Color"])
    links.new(colour, shader.inputs["Emission Color"])
    links.new(colour, shader.inputs["Subsurface Radius"])
    shader.inputs["Emission Strength"].default_value = 0.04
    shader.inputs["Subsurface Weight"].default_value = BALLOON_SUBSURFACE
    shader.inputs["Subsurface Scale"].default_value = SUBSURFACE_REACH
    balloon_finish(material, shader)
    return material


def balloon_finish(material, shader):
    """The finish the letters and the disc share (see THE FINISH among the figures): body, coat and their grain."""
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader.inputs["IOR"].default_value = 1.45
    shader.inputs["Coat Weight"].default_value = FINISH_COAT
    shader.inputs["Coat IOR"].default_value = 1.6

    place = nodes.new("ShaderNodeTexCoord")
    place.location = (-900, -700)
    grain = nodes.new("ShaderNodeTexNoise")
    grain.label = grain.name = "Finish grain"
    grain.location = (-700, -700)
    grain.inputs["Scale"].default_value = FINISH_GRAIN
    grain.inputs["Detail"].default_value = 2.0
    links.new(place.outputs["Object"], grain.inputs["Vector"])
    for name, (low, high), y in (("Roughness", FINISH_ROUGHNESS, -600), ("Coat Roughness", FINISH_COAT_ROUGHNESS,
                                                                        -850)):
        spread = nodes.new("ShaderNodeMapRange")
        spread.label = spread.name = name + " (the grain's two ends)"
        spread.location = (-450, y)
        # The noise keeps to the middle of 0-1: these two are where nearly all of it lies.
        spread.inputs["From Min"].default_value = 0.3
        spread.inputs["From Max"].default_value = 0.7
        spread.inputs["To Min"].default_value = low
        spread.inputs["To Max"].default_value = high
        links.new(grain.outputs["Fac"], spread.inputs["Value"])
        links.new(spread.outputs["Result"], shader.inputs[name])


def build_ink_material(name, colour):
    """
    A drawn line's material: most of its colour is its own (emitted), a little is lit, and it mirrors nothing. A
    glossy rim catches the key band along its upper left and comes out a pale lilac there, which reads as a glow
    round the letters instead of a dark line.
    """
    material = bpy.data.materials.new(name)
    shader = principled(material)
    shader.inputs["Base Color"].default_value = linear_rgba(colour)
    shader.inputs["Roughness"].default_value = 1.0
    shader.inputs["Specular IOR Level"].default_value = 0.0
    shader.inputs["Emission Color"].default_value = linear_rgba(colour)
    shader.inputs["Emission Strength"].default_value = INK_OWN_LIGHT
    return material


def build_mask_material():
    """What a contour plate is made of: plain light, so a mask layer's alpha is the plates' cover and no more."""
    material = bpy.data.materials.new("BS3D Contour mask")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    output.location = (200, 0)
    emission = nodes.new("ShaderNodeEmission")
    links.new(emission.outputs["Emission"], output.inputs["Surface"])
    return material


def build_sparkle_material():
    """A sparkle: white light, full at the star's heart and gone by the tip of a ray."""
    material = bpy.data.materials.new("BS3D Sparkle")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    output.location = (600, 0)
    mix = nodes.new("ShaderNodeMixShader")
    mix.location = (400, 0)
    clear = nodes.new("ShaderNodeBsdfTransparent")
    clear.location = (200, 100)
    light = nodes.new("ShaderNodeEmission")
    light.location = (200, -100)
    light.inputs["Strength"].default_value = 3.0
    # The star is modelled with its tips one unit from its middle, so the object's own coordinates are the share.
    place = nodes.new("ShaderNodeTexCoord")
    place.location = (-600, 0)
    distance = nodes.new("ShaderNodeVectorMath")
    distance.operation = "LENGTH"
    distance.location = (-400, 0)
    fade = nodes.new("ShaderNodeMapRange")
    fade.label = "Fade along a ray"
    fade.interpolation_type = "SMOOTHSTEP"
    fade.location = (-200, 0)
    fade.inputs["From Min"].default_value = 0.05
    fade.inputs["From Max"].default_value = 0.95
    fade.inputs["To Min"].default_value = 1.0
    fade.inputs["To Max"].default_value = 0.0
    # How lit the star is, which the animation keys: the object's own "twinkle", 1 in the still.
    lit = nodes.new("ShaderNodeAttribute")
    lit.attribute_type = "OBJECT"
    lit.attribute_name = "twinkle"
    lit.location = (-200, -250)
    shown = nodes.new("ShaderNodeMath")
    shown.operation = "MULTIPLY"
    shown.location = (0, -100)
    links.new(place.outputs["Object"], distance.inputs[0])
    links.new(distance.outputs["Value"], fade.inputs["Value"])
    links.new(fade.outputs["Result"], shown.inputs[0])
    links.new(lit.outputs["Fac"], shown.inputs[1])
    links.new(shown.outputs[0], mix.inputs["Fac"])
    links.new(clear.outputs["BSDF"], mix.inputs[1])
    links.new(light.outputs["Emission"], mix.inputs[2])
    links.new(mix.outputs["Shader"], output.inputs["Surface"])
    return material


def build_disc_material():
    """The disc's face: a gradient across the object, upper left to lower right, on its own ramp."""
    material = bpy.data.materials.new("BS3D Disc")
    shader = principled(material)
    nodes, links = material.node_tree.nodes, material.node_tree.links

    coordinates = nodes.new("ShaderNodeTexCoord")
    coordinates.location = (-1100, 0)
    along = nodes.new("ShaderNodeVectorMath")
    along.operation = "DOT_PRODUCT"
    along.label = "Across the disc (upper left to lower right)"
    along.location = (-900, 0)
    direction = Vector((1.0, 0.0, -1.0)).normalized()
    along.inputs[1].default_value = direction
    links.new(coordinates.outputs["Object"], along.inputs[0])
    spread = nodes.new("ShaderNodeMapRange")
    spread.location = (-700, 0)
    spread.inputs["From Min"].default_value = -DISC_RADIUS
    spread.inputs["From Max"].default_value = DISC_RADIUS
    links.new(along.outputs["Value"], spread.inputs["Value"])
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.label = ramp.name = "Disc colours"
    ramp.location = (-500, 0)
    ramp.color_ramp.elements[0].color = linear_rgba(DISC_COLOUR_A)
    ramp.color_ramp.elements[1].color = linear_rgba(DISC_COLOUR_B)
    links.new(spread.outputs["Result"], ramp.inputs["Fac"])

    links.new(ramp.outputs["Color"], shader.inputs["Base Color"])
    links.new(ramp.outputs["Color"], shader.inputs["Emission Color"])
    shader.inputs["Emission Strength"].default_value = 0.10
    balloon_finish(material, shader)
    return material


# === OBJECTS ===

def new_collection(name, parent):
    collection = bpy.data.collections.new(name)
    parent.children.link(collection)
    return collection


def add_modifier(item, name, group, **inputs):
    """A Geometry Nodes modifier with its inputs set by their names (spaces as underscores)."""
    modifier = item.modifiers.new(name, "NODES")
    modifier.node_group = group
    wanted = {key.replace("_", " "): value for key, value in inputs.items()}
    for socket in group.interface.items_tree:
        if socket.item_type == "SOCKET" and socket.in_out == "INPUT" and socket.name in wanted:
            modifier[socket.identifier] = wanted.pop(socket.name)
    if wanted:
        raise SystemExit("[logo] %s has no input named %s" % (group.name, ", ".join(wanted)))
    return modifier


class Logo:
    """What build_logo leaves behind for the camera, the layers and the animation."""

    def __init__(self):
        self.root = None
        self.letters = []           # (object, line index, index in the line), in reading order; the badge's last
        self.plates = {}            # a letter's name: its plate in the contour's mask (the badge's have none)
        self.sparkles = []
        self.disc = None
        self.bounds = [0.0, 0.0, 0.0, 0.0]      # left, right, bottom, top of the ink

    def grow(self, left, right, bottom, top):
        self.bounds[0], self.bounds[1] = min(self.bounds[0], left), max(self.bounds[1], right)
        self.bounds[2], self.bounds[3] = min(self.bounds[2], bottom), max(self.bounds[3], top)


def add_letter(character, name, centre, scale, collection, group, u, row, radius, flatness, keyline_width,
               keyline_material):
    advance, splines = GLYPHS[character]
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    origin = Vector((advance / 2.0, CAP_HEIGHT / 2.0))
    for chain in splines:
        add_spline(curve, chain, origin)

    letter = bpy.data.objects.new(name, curve)
    letter.location = centre
    letter.scale = (scale, scale, scale)
    # What the one balloon material reads to colour this letter: its place along its line's ramp, and the line.
    letter["bs3d_u"] = float(u)
    letter["bs3d_row"] = float(row)
    collection.objects.link(letter)
    add_modifier(letter, "Balloon Tube", group, Radius=radius, Flatness=flatness, Keyline_Width=keyline_width,
                 Keyline_Material=keyline_material)
    return letter


def add_plate(logo, letter, character, ink_radius, plate_group, mask, collection):
    """
    The letter's part in the contour's mask: a plate that is an object on the letter's own curve, so it follows
    the curve point for point, and a polygon over each of its counters. Both are the letter's children.
    """
    plate = bpy.data.objects.new(letter.name + " contour plate", letter.data)
    plate.parent = letter
    plate.hide_select = True
    collection.objects.link(plate)
    add_modifier(plate, "Contour Plate", plate_group, Ink_Radius=ink_radius)
    logo.plates[letter.name] = plate

    counters = COUNTERS.get(character)
    if counters:
        advance = GLYPHS[character][0]
        vertices, faces = [], []
        for polygon in counters:
            faces.append(tuple(range(len(vertices), len(vertices) + len(polygon))))
            vertices += [(x - advance / 2.0, 0.0, y - CAP_HEIGHT / 2.0) for x, y in polygon]
        mesh = bpy.data.meshes.new(letter.name + " counters")
        mesh.from_pydata(vertices, [], faces)
        mesh.materials.append(mask)
        mesh.update()
        shut = bpy.data.objects.new(letter.name + " counters", mesh)
        shut.parent = letter
        shut.hide_select = True
        collection.objects.link(shut)


def lathe(name, profile, segments, materials, collection):
    """A solid of revolution about the object's Y axis (depth): profile is (radius, y, material index) rings."""
    vertices, faces, face_materials = [], [], []
    for radius, y, _ in profile:
        for s in range(segments):
            angle = 2.0 * math.pi * s / segments
            vertices.append((radius * math.cos(angle), y, radius * math.sin(angle)))
    for ring in range(len(profile) - 1):
        for s in range(segments):
            a = ring * segments + s
            b = ring * segments + (s + 1) % segments
            c = (ring + 1) * segments + (s + 1) % segments
            d = (ring + 1) * segments + s
            faces.append((a, d, c, b))
            face_materials.append(profile[ring][2])
    # The two ends are closed by a face each.
    faces.append(tuple(range(segments)))
    face_materials.append(profile[0][2])
    last = (len(profile) - 1) * segments
    faces.append(tuple(reversed(range(last, last + segments))))
    face_materials.append(profile[-1][2])

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    for material in materials:
        mesh.materials.append(material)
    for polygon, index in zip(mesh.polygons, face_materials):
        polygon.material_index = index
        polygon.use_smooth = True
    mesh.update()
    item = bpy.data.objects.new(name, mesh)
    collection.objects.link(item)
    return item


def build_disc(collection, face_material, rim_material, plate_group, mask_collection):
    """The badge's disc: a flat face with a half-round edge, a dark plate a little wider behind it, its plate."""
    t = DISC_HALF_THICKNESS
    steps = 24
    profile = [(DISC_RADIUS - t, -t, 0)]
    for i in range(1, steps + 1):
        angle = -math.pi / 2.0 + math.pi * i / steps
        profile.append((DISC_RADIUS - t + t * math.cos(angle), t * math.sin(angle), 0))
    disc = lathe("Disc", profile, 256, [face_material], collection)

    plate = [(DISC_RADIUS + DISC_RIM - 0.01, 0.0, 0)]
    for i in range(1, 9):
        angle = math.pi / 2.0 * i / 8
        plate.append((DISC_RADIUS + DISC_RIM - 0.01 + 0.01 * math.sin(angle), 0.01 - 0.01 * math.cos(angle), 0))
    plate.append((DISC_RADIUS + DISC_RIM, t, 0))
    rim = lathe("Disc rim", plate, 256, [rim_material], collection)
    rim.parent = disc

    # The disc's part in the contour's mask is a letter's plate too (see build_plate_group), off a curve too short
    # to see: the two round ends of a tube as wide as the disc and its rim are one sphere, and flat it is a disc.
    dot = bpy.data.curves.new("Disc contour plate", "CURVE")
    dot.dimensions = "3D"
    spline = dot.splines.new("POLY")
    spline.points.add(1)
    spline.points[0].co = (-0.0005, 0.0, 0.0, 1.0)
    spline.points[1].co = (0.0005, 0.0, 0.0, 1.0)
    plate = bpy.data.objects.new("Disc contour plate", dot)
    plate.parent = disc
    plate.hide_select = True
    mask_collection.objects.link(plate)
    add_modifier(plate, "Contour Plate", plate_group, Ink_Radius=DISC_RADIUS + DISC_RIM, Sides=256)
    # The contour is the words' in the PNG and the disc stands in front of it: its plate is made and switched off.
    plate.hide_render = not DISC_IN_CONTOUR
    return disc


def build_logo(scene):
    logo = Logo()
    collection = new_collection(LOGO_LAYER, scene.collection)
    plates = new_collection(MASK_LAYER, scene.collection)

    balloon = build_balloon_material()
    keyline = build_ink_material("BS3D Keyline", KEYLINE_COLOUR)
    badge_rim = build_ink_material("BS3D Badge rim", BADGE_RIM_COLOUR)
    disc_rim = build_ink_material("BS3D Disc rim", DISC_RIM_COLOUR)
    disc_face = build_disc_material()
    mask = build_mask_material()
    tube = build_tube_group(balloon, keyline)
    plate = build_plate_group(mask, scene)

    # Everything hangs off one empty, so the whole logo can be turned and moved as one thing.
    logo.root = bpy.data.objects.new("Logo", None)
    logo.root.empty_display_size = 0.5
    collection.objects.link(logo.root)

    tracking = 2.0 * TUBE_RADIUS + DAYLIGHT
    ink = CAP_HEIGHT + 2.0 * TUBE_RADIUS

    # The lines, centred over one another, the first line's top ink edge at z = 0.
    top = 0.0
    for row, word in enumerate(WORDS):
        line = new_collection(word, collection)
        width = word_width(word, tracking)
        pen = -width / 2.0
        centre_z = top - TUBE_RADIUS - CAP_HEIGHT / 2.0
        for i, character in enumerate(word):
            advance = GLYPHS[character][0]
            letter = add_letter(character, "%s %d %s" % (word, i + 1, character),
                                Vector((pen + advance / 2.0, 0.0, centre_z)), 1.0, line, tube,
                                i / (len(word) - 1), row, TUBE_RADIUS, 1.0, KEYLINE_WIDTH, keyline)
            add_plate(logo, letter, character, TUBE_RADIUS + KEYLINE_WIDTH, plate, mask, plates)
            logo.letters.append((letter, row, i))
            pen += advance + tracking + kern(word, i)
        logo.grow(-width / 2.0 - TUBE_RADIUS - KEYLINE_WIDTH, width / 2.0 + TUBE_RADIUS + KEYLINE_WIDTH,
                  top - ink - KEYLINE_WIDTH, top + KEYLINE_WIDTH)
        top -= ink + LINE_GAP
    words_bottom = top + LINE_GAP

    # The badge: the disc tucked up behind the last line, its letters standing in front of its face.
    badge = new_collection("Badge", collection)
    disc_z = words_bottom + DISC_OVERLAP - DISC_RADIUS
    logo.disc = build_disc(badge, disc_face, disc_rim, plate, plates)
    logo.disc.location = (0.0, DISC_BEHIND + DISC_HALF_THICKNESS, disc_z)
    logo.grow(-DISC_RADIUS - DISC_RIM, DISC_RADIUS + DISC_RIM, disc_z - DISC_RADIUS - DISC_RIM, disc_z)

    badge_tracking = 2.0 * TUBE_RADIUS + BADGE_DAYLIGHT
    width = word_width(BADGE, badge_tracking) * BADGE_SCALE
    pen = -width / 2.0
    for i, character in enumerate(BADGE):
        advance = GLYPHS[character][0] * BADGE_SCALE
        letter = add_letter(character, "%s %d %s" % (BADGE, i + 1, character),
                            Vector((pen + advance / 2.0, DISC_BEHIND - BADGE_LIFT, disc_z)), BADGE_SCALE, badge,
                            tube, i / max(1, len(BADGE) - 1), len(WORDS), TUBE_RADIUS, BADGE_FLATNESS,
                            BADGE_KEYLINE_WIDTH, badge_rim)
        logo.letters.append((letter, len(WORDS), i))
        pen += advance + (badge_tracking + kern(BADGE, i)) * BADGE_SCALE

    # The sparkles, each its letter's child: a star in the letters' plane, floating just in front of the tube.
    sparkles = new_collection("Sparkles", collection)
    star = build_star_mesh(build_sparkle_material())
    for row, index, x, y, size in SPARKLES:
        letter = next(item for item, r, i in logo.letters if r == row and i == index)
        advance = GLYPHS[WORDS[row][index]][0]
        sparkle = bpy.data.objects.new("Sparkle on " + letter.name, star)
        sparkle.parent = letter
        sparkle.location = (x - advance / 2.0, -(TUBE_RADIUS + SPARKLE_LIFT), y - CAP_HEIGHT / 2.0)
        sparkle.scale = (size, size, size)
        sparkle["twinkle"] = 1.0
        sparkles.objects.link(sparkle)
        logo.sparkles.append(sparkle)

    # The empty goes to the middle of the ink, which is what the logo turns about, and takes everything with it.
    left, right, bottom, top = logo.bounds
    logo.root.location = ((left + right) / 2.0, 0.0, (bottom + top) / 2.0)
    for item in [letter for letter, _, _ in logo.letters] + [logo.disc]:
        item.location = Vector(item.location) - Vector(logo.root.location)
        item.parent = logo.root
    return logo


def build_star_mesh(material):
    """A four-pointed star in XZ, its tips one unit from its middle and its waist drawn well in."""
    waist = 0.09
    vertices = [(0.0, 0.0, 0.0)]
    for i in range(8):
        angle = math.pi / 4.0 * i
        reach = 1.0 if i % 2 == 0 else waist * math.sqrt(2.0)
        vertices.append((reach * math.cos(angle), 0.0, reach * math.sin(angle)))
    faces = [(0, 1 + (i + 1) % 8, 1 + i) for i in range(8)]
    mesh = bpy.data.meshes.new("Sparkle")
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(material)
    mesh.update()
    return mesh


def build_layers(scene, contour, backdrop, sparkles):
    """
    Three render layers. THE LOGO. THE CONTOUR'S MASK (see build_plate_group): plates of one flat material and
    nothing else, so a handful of samples is all it needs. THE STAGE: the wall and the bubbles in front of it,
    and nothing of the logo, not even its shadow (see the stage among the figures). A layer nothing asks for is
    not rendered.
    """
    names = (LOGO_LAYER, MASK_LAYER, STAGE_LAYER)
    scene.view_layers[0].name = names[0]
    for name in names[1:]:
        scene.view_layers.new(name)
    for layer in scene.view_layers:
        for child in layer.layer_collection.children:
            if child.name in names:
                child.exclude = child.name != layer.name
        logo = layer.layer_collection.children[LOGO_LAYER]
        if layer.name == LOGO_LAYER:
            logo.children["Sparkles"].exclude = not sparkles
        elif layer.name == MASK_LAYER:
            layer.samples = MASK_SAMPLES
            layer.use = contour
        else:
            layer.samples = STAGE_SAMPLES
            layer.use = backdrop


# === LIGHT, CAMERA, WORLD ===

def aim(item, target):
    direction = Vector(target) - item.location
    item.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def add_area_light(name, collection, location, target, shape, size, power, colour=(1.0, 1.0, 1.0)):
    data = bpy.data.lights.new(name, "AREA")
    data.shape = shape
    data.size = size[0]
    if shape in ("RECTANGLE", "ELLIPSE"):
        data.size_y = size[1]
    data.energy = power
    data.color = colour
    light = bpy.data.objects.new(name, data)
    light.location = location
    collection.objects.link(light)
    aim(light, target)
    return light


def build_arc_material(name, colour, radiance):
    """A lamp's face: its radiance, eased to nothing at the band's two ends and softened at its two edges."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    output.location = (400, 0)
    emission = nodes.new("ShaderNodeEmission")
    emission.location = (200, 0)
    emission.inputs["Color"].default_value = (colour[0], colour[1], colour[2], 1.0)
    links.new(emission.outputs["Emission"], output.inputs["Surface"])

    uv = nodes.new("ShaderNodeTexCoord")
    uv.location = (-1000, 0)
    split = nodes.new("ShaderNodeSeparateXYZ")
    split.location = (-800, 0)
    links.new(uv.outputs["UV"], split.inputs["Vector"])

    def bell(socket, edge, y):
        """1 in the middle of 0-1, eased to 0 over the given share at either end."""
        centred = nodes.new("ShaderNodeMath")
        centred.operation = "SUBTRACT"
        centred.inputs[1].default_value = 0.5
        centred.location = (-600, y)
        links.new(socket, centred.inputs[0])
        distance = nodes.new("ShaderNodeMath")
        distance.operation = "ABSOLUTE"
        distance.location = (-450, y)
        links.new(centred.outputs[0], distance.inputs[0])
        ease = nodes.new("ShaderNodeMapRange")
        ease.interpolation_type = "SMOOTHSTEP"
        ease.location = (-300, y)
        ease.inputs["From Min"].default_value = 0.5
        ease.inputs["From Max"].default_value = 0.5 - edge
        ease.inputs["To Min"].default_value = 0.0
        ease.inputs["To Max"].default_value = 1.0
        links.new(distance.outputs[0], ease.inputs["Value"])
        return ease.outputs["Result"]

    along = bell(split.outputs["X"], 0.22, 150)
    across = bell(split.outputs["Y"], 0.25, -150)
    shape = nodes.new("ShaderNodeMath")
    shape.operation = "MULTIPLY"
    shape.location = (-100, 0)
    links.new(along, shape.inputs[0])
    links.new(across, shape.inputs[1])
    strength = nodes.new("ShaderNodeMath")
    strength.operation = "MULTIPLY"
    strength.label = strength.name = "Radiance"
    strength.inputs[1].default_value = radiance
    strength.location = (50, 0)
    links.new(shape.outputs[0], strength.inputs[0])
    links.new(strength.outputs[0], emission.inputs["Strength"])
    return material


def add_light_arc(name, collection, centre, polar, thickness, azimuth_from, azimuth_to, material, distance=14.0):
    """
    A band of light on a sphere about the logo: polar degrees off the axis to the lens, azimuth degrees round that
    axis (0 right, 90 up). A tube mirrors a lamp only where the lamp crosses the plane square to the tube's own
    axis, so one lamp cannot streak a stem, a bar and a bowl alike: a band that runs round the lens does, and every
    stroke carries its streak on the side the band is on.
    """
    steps = 128
    vertices, faces, uvs = [], [], []
    for i in range(steps + 1):
        u = i / steps
        azimuth = math.radians(azimuth_from + (azimuth_to - azimuth_from) * u)
        for v in (0.0, 1.0):
            theta = math.radians(polar + thickness * (v - 0.5))
            direction = Vector((math.sin(theta) * math.cos(azimuth), -math.cos(theta),
                                math.sin(theta) * math.sin(azimuth)))
            vertices.append(direction * distance)
            uvs.append((u, v))
    for i in range(steps):
        a = 2 * i
        faces.append((a, a + 1, a + 3, a + 2))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    layer = mesh.uv_layers.new(name="UVMap")
    for loop in mesh.loops:
        layer.data[loop.index].uv = uvs[loop.vertex_index]
    mesh.materials.append(material)
    mesh.update()
    arc = bpy.data.objects.new(name, mesh)
    arc.location = centre
    # A streak and nothing else: the lens does not see the band and it lights no colour (see the figures).
    arc.visible_camera = False
    arc.visible_diffuse = False
    collection.objects.link(arc)
    return arc


def frame_size(bounds, margin, aspect):
    """The frame at the letters' plane, in cap heights: the ink and its margin, widened or raised to the aspect."""
    left, right, bottom, top = bounds
    width = right - left + 2.0 * margin
    height = top - bottom + 2.0 * margin
    if aspect:
        width, height = max(width, height * aspect), max(height, width / aspect)
    return width, height


def follow(item, target):
    """Keeps a camera or a lamp pointed at target, its top up."""
    constraint = item.constraints.new("TRACK_TO")
    constraint.target = target
    constraint.track_axis = "TRACK_NEGATIVE_Z"
    constraint.up_axis = "UP_Y"


class Studio:
    """What build_studio leaves behind for the animation."""

    def __init__(self):
        self.centre = None
        self.still_camera = None
        self.move_camera = None
        self.move_aim = None
        self.band_rig = None    # what the bands hang on (see the figures)
        self.soft = None
        self.room = None        # the socket the world's strength is on
        self.wall_glow = None   # the socket the strength of the wall's own light is on
        self.mirror = None      # the socket the strength of the room the tubes mirror is on
        self.bubbles = None     # the socket the bubbles' light is on
        self.bubble_items = []  # (a bubble, how far behind the letters' plane it floats)
        self.arcs = {}          # name: (the band, the socket its radiance is on, its radiance in the still)
        self.spots = {}         # name: (the lamp, what it is pointed at, its power at full)
        self.rims = {}          # name: (the lamp, its power at full)
        self.glint = None       # (the lamp, what it is pointed at, its power at full)


def build_studio(scene, logo, frame_width):
    studio = Studio()
    collection = new_collection("Studio", scene.collection)
    left, right, bottom, top = logo.bounds
    centre = Vector(((left + right) / 2.0, 0.0, (bottom + top) / 2.0))
    studio.centre = centre

    def arc(name, colour, radiance, polar, thickness, middle, span):
        material = build_arc_material("BS3D %s light" % name, colour, radiance)
        band = add_light_arc(name + " arc", collection, centre, polar, thickness, middle - span / 2.0,
                             middle + span / 2.0, material)
        studio.arcs[name] = (band, material.node_tree.nodes["Radiance"].inputs[1], radiance)

    # The key: a band up and to the left, which lays the crisp white streak along every stroke's upper left side.
    arc("Key", (1.0, 1.0, 1.0), KEY_RADIANCE, KEY_POLAR, KEY_THICKNESS, 135.0, KEY_SPAN)
    # The sheen: a wide dim band inside the key, the pale band that lies beside the streak.
    arc("Sheen", (1.0, 1.0, 1.0), SHEEN_RADIANCE, SHEEN_POLAR, SHEEN_THICKNESS, 135.0, SHEEN_SPAN)
    # The fill: a dimmer, cooler band opposite it, for the faint second streak down the shaded side.
    arc("Fill", (0.80, 0.82, 1.0), FILL_RADIANCE, FILL_POLAR, FILL_THICKNESS, 315.0, FILL_SPAN)

    # The soft lamp: the light the colour is seen by, from the same side as the key so every stroke is round.
    polar = math.radians(SOFT_POLAR)
    towards = Vector((-math.sin(polar) * math.sqrt(0.5), -math.cos(polar), math.sin(polar) * math.sqrt(0.5)))
    studio.soft = add_area_light("Soft", collection, centre + towards * 9.0, centre, "DISK", (SOFT_SIZE,), SOFT_POWER)
    studio.soft.visible_glossy = False
    studio.soft.visible_camera = False
    # It lights the logo and nothing else: the wall's colours are its own light's, measured off the poster, and
    # a lamp bright enough for the letters would wash them out.
    studio.soft.light_linking.receiver_collection = bpy.data.collections[LOGO_LAYER]

    # The animation's spots, dark until it lights them. Each follows an empty, which is what the animation moves.
    for name, (place, colour, cone, power) in SPOTS.items():
        target = bpy.data.objects.new(name + " aim", None)
        target.empty_display_size = 0.3
        target.location = centre
        collection.objects.link(target)
        data = bpy.data.lights.new(name, "SPOT")
        data.color = colour
        data.spot_size = math.radians(cone)
        data.spot_blend = 0.55
        data.shadow_soft_size = SPOT_RADIUS
        data.energy = 0.0
        lamp = bpy.data.objects.new(name, data)
        lamp.location = centre + Vector(place)
        lamp.visible_camera = False
        follow(lamp, target)
        collection.objects.link(lamp)
        studio.spots[name] = (lamp, target, power)

    # The rims and the glint, dark until the animation lights them. They light the logo and nothing else.
    for name, (place, size, colour, power) in RIMS.items():
        lamp = add_area_light(name, collection, centre + Vector(place), centre, "RECTANGLE", size, 0.0, colour)
        lamp.visible_camera = False
        lamp.light_linking.receiver_collection = bpy.data.collections[LOGO_LAYER]
        studio.rims[name] = (lamp, power)
    _, _, size, colour, power = GLINT
    target = bpy.data.objects.new("Glint aim", None)
    target.empty_display_size = 0.3
    target.location = centre
    collection.objects.link(target)
    lamp = add_area_light("Glint", collection, centre + Vector((0.0, -3.0, 0.0)), centre, "RECTANGLE", size, 0.0,
                          colour)
    lamp.rotation_euler = (0.0, 0.0, 0.0)
    lamp.visible_camera = False
    lamp.visible_diffuse = False
    lamp.light_linking.receiver_collection = bpy.data.collections[LOGO_LAYER]
    follow(lamp, target)
    studio.glint = (lamp, target, power)

    # The room: plum light on everything, and for mirror-like rays alone a glow from below and a paler one from
    # above (see the figures). A world's own coordinates are the direction a ray looks in.
    world = bpy.data.worlds.new("BS3D Studio")
    world.use_nodes = True
    nodes, links = world.node_tree.nodes, world.node_tree.links
    background = nodes["Background"]
    background.inputs["Color"].default_value = (0.20, 0.12, 0.34, 1.0)
    background.inputs["Strength"].default_value = WORLD_STRENGTH
    studio.room = background.inputs["Strength"]
    looking = nodes.new("ShaderNodeTexCoord")
    looking.location = (-1100, -300)
    parts = nodes.new("ShaderNodeSeparateXYZ")
    parts.location = (-900, -300)
    links.new(looking.outputs["Generated"], parts.inputs["Vector"])
    zones = []
    for label, (colour, radiance), low, high, y in (("Mirrored: the glow below", MIRROR_FLOOR, 0.0, -0.70, -200),
                                                    ("Mirrored: the glow above", MIRROR_SKY, 0.30, 0.95, -500)):
        share = nodes.new("ShaderNodeMapRange")
        share.label = label
        share.interpolation_type = "SMOOTHSTEP"
        share.location = (-700, y)
        share.inputs["From Min"].default_value = low
        share.inputs["From Max"].default_value = high
        links.new(parts.outputs["Z"], share.inputs["Value"])
        light = nodes.new("ShaderNodeVectorMath")
        light.operation = "SCALE"
        light.location = (-500, y)
        light.inputs[0].default_value = tuple(part * radiance for part in colour)
        links.new(share.outputs["Result"], light.inputs["Scale"])
        zones.append(light.outputs["Vector"])
    two = nodes.new("ShaderNodeVectorMath")
    two.operation = "ADD"
    two.location = (-300, -350)
    links.new(zones[0], two.inputs[0])
    links.new(zones[1], two.inputs[1])
    glow = nodes.new("ShaderNodeVectorMath")
    glow.operation = "ADD"
    glow.label = "Mirrored: the room between"
    glow.location = (-150, -350)
    links.new(two.outputs["Vector"], glow.inputs[0])
    glow.inputs[1].default_value = tuple(part * MIRROR_BETWEEN[1] for part in MIRROR_BETWEEN[0])
    ray = nodes.new("ShaderNodeLightPath")
    ray.location = (-500, -800)
    seen = nodes.new("ShaderNodeMath")
    seen.operation = "MULTIPLY"
    seen.label = seen.name = "Mirror strength"
    seen.location = (-300, -700)
    seen.inputs[1].default_value = STILL_MIRROR
    links.new(ray.outputs["Is Glossy Ray"], seen.inputs[0])
    mirrored = nodes.new("ShaderNodeBackground")
    mirrored.label = "What the tubes mirror"
    mirrored.location = (-100, -400)
    links.new(glow.outputs["Vector"], mirrored.inputs["Color"])
    links.new(seen.outputs[0], mirrored.inputs["Strength"])
    both = nodes.new("ShaderNodeAddShader")
    both.location = (150, 0)
    links.new(background.outputs["Background"], both.inputs[0])
    links.new(mirrored.outputs["Background"], both.inputs[1])
    links.new(both.outputs["Shader"], nodes["World Output"].inputs["Surface"])
    studio.mirror = seen.inputs[1]
    scene.world = world

    # The still's camera: no perspective, square on to the letters.
    data = bpy.data.cameras.new("Camera")
    data.type = "ORTHO"
    data.sensor_fit = "HORIZONTAL"
    data.ortho_scale = frame_width
    data.clip_end = 200.0
    studio.still_camera = bpy.data.objects.new("Camera", data)
    studio.still_camera.location = centre + Vector((0.0, -20.0, 0.0))
    studio.still_camera.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    collection.objects.link(studio.still_camera)
    scene.camera = studio.still_camera

    # The animation's camera, built where its move ends: far enough back for its longest lens to see exactly the
    # still's frame at the letters' plane, which is also what keeps the contour's pixel distances true for it.
    data = bpy.data.cameras.new("Camera move")
    data.sensor_fit = "HORIZONTAL"
    data.sensor_width = 36.0
    data.lens = SETTLE_LENS
    data.clip_start = 0.05
    data.clip_end = 500.0
    studio.move_aim = bpy.data.objects.new("Camera aim", None)
    studio.move_aim.empty_display_size = 0.3
    studio.move_aim.location = centre
    collection.objects.link(studio.move_aim)
    studio.move_camera = bpy.data.objects.new("Camera move", data)
    studio.move_camera.location = centre + Vector((0.0, -frame_width * SETTLE_LENS / data.sensor_width, 0.0))
    follow(studio.move_camera, studio.move_aim)
    collection.objects.link(studio.move_camera)

    # The bands' rig (see the figures): an empty at the logo's middle, which the animation turns. Left alone it
    # leaves the bands where they were built, which is where the still wants them.
    studio.band_rig = bpy.data.objects.new("Band rig", None)
    studio.band_rig.empty_display_size = 0.5
    studio.band_rig.location = centre
    studio.band_rig.rotation_mode = "QUATERNION"
    collection.objects.link(studio.band_rig)
    for band, _, _ in studio.arcs.values():
        band.parent = studio.band_rig
        band.location = (0.0, 0.0, 0.0)
    return studio


def build_bubble_material():
    """A bubble: its own light and nothing a lamp does, faint across its face and brighter at its rim."""
    material = bpy.data.materials.new("BS3D Bubble")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    output.location = (600, 0)
    mix = nodes.new("ShaderNodeMixShader")
    mix.location = (400, 0)
    clear = nodes.new("ShaderNodeBsdfTransparent")
    clear.location = (200, 100)
    light = nodes.new("ShaderNodeEmission")
    light.location = (200, -100)
    light.inputs["Strength"].default_value = BUBBLE_LIGHT
    # Each bubble its own tint, between lilac, pink and a pale blue.
    which = nodes.new("ShaderNodeObjectInfo")
    which.location = (-400, -250)
    tint = nodes.new("ShaderNodeValToRGB")
    tint.label = tint.name = "Bubble colours"
    tint.location = (-200, -250)
    set_ramp(tint.color_ramp, [(0.0, (0.75, 0.45, 1.0, 1.0)), (0.5, (1.0, 0.55, 0.9, 1.0)),
                               (1.0, (0.55, 0.7, 1.0, 1.0))])
    links.new(which.outputs["Random"], tint.inputs["Fac"])
    links.new(tint.outputs["Color"], light.inputs["Color"])
    rim = nodes.new("ShaderNodeLayerWeight")
    rim.location = (-400, 100)
    rim.inputs["Blend"].default_value = 0.35
    shown = nodes.new("ShaderNodeMapRange")
    shown.label = "How much of it shows: face to rim"
    shown.location = (-200, 100)
    shown.inputs["To Min"].default_value = 0.06
    shown.inputs["To Max"].default_value = 0.45
    links.new(rim.outputs["Facing"], shown.inputs["Value"])
    strength = nodes.new("ShaderNodeMath")
    strength.operation = "MULTIPLY"
    strength.label = strength.name = "Bubbles strength"
    strength.location = (0, 100)
    strength.inputs[1].default_value = 0.0
    links.new(shown.outputs["Result"], strength.inputs[0])
    links.new(strength.outputs[0], mix.inputs["Fac"])
    links.new(clear.outputs["BSDF"], mix.inputs[1])
    links.new(light.outputs["Emission"], mix.inputs[2])
    links.new(mix.outputs["Shader"], output.inputs["Surface"])
    return material, strength.inputs[1]


def build_stage(scene, studio):
    """
    The wall behind the logo (see the figures): its own light is the backdrop, its paint is what the lamps find.
    And the bubbles between the two.
    """
    centre = studio.centre
    stage = new_collection(STAGE_LAYER, scene.collection)

    material = bpy.data.materials.new("BS3D Stage wall")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    output.location = (400, 0)
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    shader.location = (100, 0)
    shader.inputs["Base Color"].default_value = (WALL_PAINT[0], WALL_PAINT[1], WALL_PAINT[2], 1.0)
    shader.inputs["Roughness"].default_value = 1.0
    shader.inputs["Specular IOR Level"].default_value = 0.0
    shader.inputs["Emission Strength"].default_value = 1.0
    links.new(shader.outputs["BSDF"], output.inputs["Surface"])
    # The wall's origin is behind the logo's middle, so its own coordinates measure from there.
    place = nodes.new("ShaderNodeTexCoord")
    place.location = (-800, 0)
    distance = nodes.new("ShaderNodeVectorMath")
    distance.operation = "LENGTH"
    distance.location = (-600, 0)
    fall = nodes.new("ShaderNodeMapRange")
    fall.label = "From the middle out"
    fall.interpolation_type = "SMOOTHSTEP"
    fall.location = (-400, 0)
    fall.inputs["From Min"].default_value = 0.0
    fall.inputs["From Max"].default_value = WALL_GLOW_RADIUS
    fall.inputs["To Min"].default_value = 1.0
    fall.inputs["To Max"].default_value = 0.0
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.label = ramp.name = "Wall colours (edge to middle)"
    ramp.location = (-200, 0)
    set_ramp(ramp.color_ramp, [(0.0, linear_rgba(WALL_EDGE_COLOUR)), (1.0, linear_rgba(WALL_CENTRE_COLOUR))])
    links.new(place.outputs["Object"], distance.inputs[0])
    links.new(distance.outputs["Value"], fall.inputs["Value"])
    links.new(fall.outputs["Result"], ramp.inputs["Fac"])
    # The corners of the PICTURE are darker than its middle, whatever the lens sees of the wall there: the
    # window's own coordinates run 0-1 across the frame and up it.
    centred = nodes.new("ShaderNodeVectorMath")
    centred.operation = "SUBTRACT"
    centred.location = (-600, -300)
    centred.inputs[1].default_value = (0.5, 0.5, 0.0)
    links.new(place.outputs["Window"], centred.inputs[0])
    off_middle = nodes.new("ShaderNodeVectorMath")
    off_middle.operation = "LENGTH"
    off_middle.location = (-400, -300)
    links.new(centred.outputs["Vector"], off_middle.inputs[0])
    shade = nodes.new("ShaderNodeMapRange")
    shade.label = "Vignette: the picture's middle to its corners"
    shade.interpolation_type = "SMOOTHSTEP"
    shade.location = (-200, -300)
    shade.inputs["From Min"].default_value = 0.30
    shade.inputs["From Max"].default_value = 0.72
    shade.inputs["To Min"].default_value = 1.0
    shade.inputs["To Max"].default_value = 1.0 - VIGNETTE
    links.new(off_middle.outputs["Value"], shade.inputs["Value"])
    lit = nodes.new("ShaderNodeVectorMath")
    lit.operation = "SCALE"
    lit.location = (-50, -150)
    links.new(ramp.outputs["Color"], lit.inputs[0])
    links.new(shade.outputs["Result"], lit.inputs["Scale"])
    links.new(lit.outputs["Vector"], shader.inputs["Emission Color"])

    # Wide enough that no lens of the animation's sees past its edge.
    reach = 200.0
    mesh = bpy.data.meshes.new("Wall")
    mesh.from_pydata([(-reach, 0.0, -reach), (reach, 0.0, -reach), (reach, 0.0, reach), (-reach, 0.0, reach)], [],
                     [(0, 1, 2, 3)])
    mesh.materials.append(material)
    mesh.update()
    wall = bpy.data.objects.new("Wall", mesh)
    wall.location = centre + Vector((0.0, WALL_BEHIND, 0.0))
    stage.objects.link(wall)
    studio.wall_glow = shader.inputs["Emission Strength"]

    bubbles = new_collection("Bubbles", stage)
    material, studio.bubbles = build_bubble_material()
    ball = bmesh.new()
    bmesh.ops.create_uvsphere(ball, u_segments=48, v_segments=24, radius=1.0)
    mesh = bpy.data.meshes.new("Bubble")
    ball.to_mesh(mesh)
    ball.free()
    for polygon in mesh.polygons:
        polygon.use_smooth = True
    mesh.materials.append(material)
    for index, (x, z, behind, radius) in enumerate(BUBBLES):
        bubble = bpy.data.objects.new("Bubble %d" % (index + 1), mesh)
        bubble.location = centre + Vector((x, behind, z))
        bubble.scale = (radius, radius, radius)
        # Light with no shadow: a lamp's pool on the wall behind a bubble is whole.
        bubble.visible_shadow = False
        bubbles.objects.link(bubble)
        studio.bubble_items.append((bubble, behind))


# === THE ANIMATION ===

def outline_points(scene, logo):
    """
    The points of the logo at rest that can be on the edge of a picture of it, in the scene's own space: of every
    vertex of the letters with their keylines and of the disc, those that are the furthest one in some direction.
    """
    scene.frame_set(0)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    items = [letter for letter, _, _ in logo.letters] + [logo.disc]
    items += [child for child in logo.disc.children if child.type == "MESH"]
    clouds = []
    for item in items:
        evaluated = item.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        points = numpy.empty(len(mesh.vertices) * 3, dtype=numpy.float64)
        mesh.vertices.foreach_get("co", points)
        world = numpy.array(evaluated.matrix_world)
        clouds.append(points.reshape(-1, 3) @ world[:3, :3].T + world[:3, 3])
        evaluated.to_mesh_clear()
    cloud = numpy.concatenate(clouds)
    # 600 directions are some 8 degrees apart, and a skin as round as these falls short of its true edge by a
    # few ten-thousandths of a cap height between two of them.
    directions = numpy.random.default_rng(7).normal(size=(600, 3)).astype(numpy.float32)
    single = cloud.astype(numpy.float32)
    furthest = set()
    for start in range(0, len(directions), 100):
        furthest.update(numpy.argmax(single @ directions[start:start + 100].T, axis=0).tolist())
    return cloud[sorted(furthest)]


def swollen(since, shape):
    """
    How swollen a letter is that many frames after its turn in a wave came, as a share of the wave's full swell.
    Between two of the shape's points it eases as a key with flat handles does.
    """
    before = 0.0
    for frames, share in shape:
        if since <= 0:
            break
        if since < frames:
            time = since / frames
            return before + (share - before) * time * time * (3.0 - 2.0 * time)
        since -= frames
        before = share
    return before


def input_path(modifier, name):
    """The path of one of a Geometry Nodes modifier's inputs on it, by the input's name."""
    return '["%s"]' % next(socket.identifier for socket in modifier.node_group.interface.items_tree
                           if socket.item_type == "SOCKET" and socket.name == name)


def key(owner, path, frame, value, index=-1):
    """
    One keyframe on anything Blender animates: an object, a lamp, a lens, a node's socket, a ["property"]. With an
    index, on that one part of a value that has several.
    """
    if path.startswith("["):
        owner[path[2:-2]] = value
    elif index < 0:
        setattr(owner, path, value)
    else:
        getattr(owner, path)[index] = value
    owner.keyframe_insert(data_path=path, index=index, frame=frame)


def key_run(owner, path, frames, values, index=-1):
    """A key on each of a run of frames, bar those in the middle of a stretch where the value stands."""
    for at, (frame, value) in enumerate(zip(frames, values)):
        if not (0 < at < len(values) - 1 and values[at - 1] == value == values[at + 1]):
            key(owner, path, frame, value, index)


def put_at_rest(item, action):
    """Everything an action keys on an item, put as the still has it: for a render without the action."""
    for curve in action.fcurves:
        value = curve.evaluate(0.0)
        if curve.data_path.endswith('"]'):
            owner, name = curve.data_path.rsplit('["', 1)
            item.path_resolve(owner)[name[:-2]] = value
        else:
            item.path_resolve(curve.data_path)[curve.array_index] = value
    item.update_tag()


def animate(scene, logo, studio, contour, still_glow, move_glow, first_wave):
    """
    The camera's move and everything that goes with it (see the figures). Everything the move changes is keyed
    at frame 0 as the still has it and from frame 1 as the move wants it, and the move ends on the still's own
    light: the lamps start low, a glint crosses the badge, the spots come on one by one and sweep up the letters
    with the camera, the bands the tubes mirror turn round the lens so the streaks slide along the tubes, the
    rims draw the logo's outline, and from the reveal on spots and bands go to and fro across the logo, dimming
    as the soft lamp comes up, until the last letter of the last wave is at rest. The contour, the glow and the
    stars belong to the flat view and come in with it, under the charge.
    """
    scene.render.fps = FPS
    scene.frame_start, scene.frame_end = 1, LAST_FRAME
    still = 0
    medal, medal_end = SHOT_MEDAL
    reveal_end = SHOT_REVEAL[1]
    settle_start, settle_end = SHOT_SETTLE
    # Where everything comes to rest: the last letter of the last wave. The lamps move until then.
    finale = WAVE_SPANS[-1][1]
    for name, frame, camera in (("Still", still, studio.still_camera), ("Medal", medal, studio.move_camera),
                                ("Reveal", medal_end, None), ("Settle", settle_start, None),
                                ("Stand", settle_end, None), ("Hold", finale, None)):
        marker = scene.timeline_markers.new(name, frame=frame)
        if camera:
            marker.camera = camera

    # Where things are. The low camera's reveal aims at the middle of what it has to hold, measured in angle: the
    # logo's top edge is far up the frame and far away, the disc's lowest point near and almost level.
    centre = studio.centre
    disc = Vector(logo.root.location) + Vector(logo.disc.location)
    disc_bottom = disc.z - DISC_RADIUS - DISC_RIM
    badge = Vector((disc.x, DISC_BEHIND - BADGE_LIFT, disc.z))
    low = Vector((centre.x + LOW_CAMERA[0], LOW_CAMERA[1], disc_bottom + LOW_CAMERA[2]))

    def across(x, z):
        return centre + Vector((x, 0.0, z))

    def smoother(time):
        # 0 to 1 with no speed and no gathering of speed at either end.
        time = min(1.0, max(0.0, time))
        return time * time * time * (time * (6.0 * time - 15.0) + 10.0)

    camera, lens, aim_at = studio.move_camera, studio.move_camera.data, studio.move_aim
    final = Vector(camera.location)
    key(camera, "location", still, final)
    key(aim_at, "location", still, centre)
    key(lens, "lens", still, SETTLE_LENS)

    outline = outline_points(scene, logo)
    half_sensor = lens.sensor_width / 2.0

    def centred(place):
        # The aim that keeps the logo's top edge and the disc's foot as far from the frame's middle as each other.
        up = math.atan2(logo.bounds[3] - place.z, -place.y)
        down = math.atan2(disc_bottom - place.z, disc.y - place.y)
        return place.z - place.y * math.tan((up + down) / 2.0)

    def width(place, aim_z, length):
        # How much of the frame's width the logo takes, seen from place through a lens of that length.
        forward = (Vector((centre.x, 0.0, aim_z)) - place).normalized()
        right = forward.cross(Vector((0.0, 0.0, 1.0))).normalized()
        offset = outline - numpy.array(place)
        sideways = (offset @ numpy.array(right)) / (offset @ numpy.array(forward))
        return float(sideways.max() - sideways.min()) * length / (2.0 * half_sensor)

    width_low = width(low, centred(low), REVEAL_LENS)
    width_final = width(final, centre.z, SETTLE_LENS)
    off_centre = centre.z - centred(final)

    def settle_pose(share):
        """
        The camera at a share of the way from the low view to the still's: where it stands, the height it looks
        at, its lens. What the eye follows is what the share is even in: the perspective, which is one over the
        camera's distance (even in distance instead, four fifths of the perspective would drain away in the
        first third of the move and the rest of it would look like standing still); the logo's width in the
        frame, which the lens is cut to; and the logo's place in the frame, which the aim holds in the middle.
        """
        nearness = (1.0 - share) / -low.y + share / -final.y
        along = (1.0 / nearness + low.y) / (low.y - final.y)
        place = low.lerp(final, along)
        aim_z = centred(place) + off_centre * share
        wanted = width_low + (width_final - width_low) * share
        return place, aim_z, wanted / width(place, aim_z, 1.0)

    # THE CAMERA, a key on every frame. The medal is a slow drift up the badge with the lens opening a little,
    # and it does not stop: it runs on at its own pace, and the reveal is that view going out of the settle's
    # pose, so there is no frame between the three parts on which the camera stands. The settle's pose is
    # settle_pose at that frame's share of the way, which is nothing until the settle starts.
    # The bands' rig goes with it (see the figures): its axis to the still's lens is laid along the camera's own
    # axis mirrored in the letters' plane, and its top stays up.
    close = (badge + Vector((0.0, 0.0, -0.04)), badge + Vector((0.0, 0.0, 0.10)))
    rig = studio.band_rig
    key(rig, "rotation_quaternion", still, Quaternion())
    for frame in range(medal, settle_end + 1):
        drift = (frame - medal) / (medal_end - medal)
        looked = smoother((frame - medal_end) / (reveal_end - medal_end))
        time = min(1.0, max(0.0, (frame - settle_start) / (settle_end - settle_start)))
        place, aim_z, length = settle_pose(smoother(1.0 - (1.0 - time) ** SETTLE_LANDING))
        close_aim = close[0] + (close[1] - close[0]) * drift
        close_lens = MEDAL_LENS[0] * (MEDAL_LENS[1] / MEDAL_LENS[0]) ** drift
        aim = close_aim.lerp(Vector((centre.x, 0.0, aim_z)), looked)
        back = place - aim
        key(camera, "location", frame, place)
        key(aim_at, "location", frame, aim)
        key(lens, "lens", frame, close_lens ** (1.0 - looked) * length ** looked)
        key(rig, "rotation_quaternion", frame, Vector((-back.x, back.y, -back.z)).to_track_quat("-Y", "Z"))

    # THE WAVES. A letter's strokes swell and the letter grows, comes forward and nods, each by its share of the
    # wave's full swell on that frame; its neighbours lean away from it; and the letters of its line stand where
    # the gaps between them are what they are at rest: the line's two ends move out by the same, and every
    # letter by what the ones on either side of it gained. The contour's plate swells with its letter (it is the
    # letter's child, so it grows, moves and leans with it already). A key on every frame, as for the camera:
    # where a letter stands follows from all its line's swellings.
    names = WORDS + [BADGE]
    tall = CAP_HEIGHT / 2.0 + TUBE_RADIUS
    lines = {}
    for order, (letter, row, index) in enumerate(logo.letters):
        modifier = letter.modifiers["Balloon Tube"]
        plate = logo.plates.get(letter.name)
        member = {"order": order, "letter": letter, "modifier": modifier, "of_badge": row == len(WORDS),
                  "swelling": input_path(modifier, "Inflation"), "size": letter.scale.x,
                  "place": Vector(letter.location), "half": GLYPHS[names[row][index]][0] / 2.0,
                  "plate": plate and plate.modifiers["Contour Plate"]}
        key(modifier, member["swelling"], still, 1.0)
        key(letter, "scale", still, tuple(letter.scale))
        for axis in (0, 1):
            key(letter, "location", still, member["place"][axis], axis)
            key(letter, "rotation_euler", still, 0.0, axis)
        if plate:
            member["ink"] = input_path(member["plate"], "Ink Radius")
            key(member["plate"], member["ink"], still, TUBE_RADIUS + KEYLINE_WIDTH)
        lines.setdefault(row, []).append(member)
    key(logo.disc, "scale", still, (1.0, 1.0, 1.0))
    for wave, (_, last) in zip(WAVES, WAVE_SPANS):
        if wave is WAVES[0] and not first_wave:
            continue
        turns = wave_turns(wave)
        frames = range(wave["first"], last + 1)
        for members in lines.values():
            runs = []
            for member in members:
                swell, growth = wave["swell"], wave["growth"]
                if member["of_badge"] and wave["badge"]:
                    swell, growth = wave["badge"][1], wave["badge"][2]
                runs.append((member, swell, growth,
                             [swollen(frame - turns[member["order"]], wave["shape"]) for frame in frames]))
            # A letter leans away from the neighbour that is swollen: towards the right for the one on its left.
            rest = [0.0] * len(frames)
            leans = [[math.radians(WAVE_LEAN) * (left - right)
                      for left, right in zip(runs[at - 1][3] if at else rest,
                                             runs[at + 1][3] if at + 1 < len(runs) else rest)]
                     for at in range(len(runs))]
            # What each letter gained in half its width, in the line's own measure, frame by frame: its tube's
            # swelling, its own growth, and what its lean swings its top and its foot out by.
            gains = [[member["size"] * ((member["half"] + TUBE_RADIUS * (1.0 + swell * share))
                                        * (1.0 + growth * share) - member["half"] - TUBE_RADIUS
                                        + tall * abs(math.sin(angle)))
                      for share, angle in zip(shares, lean)]
                     for (member, swell, growth, shares), lean in zip(runs, leans)]
            shifts = [[gains[0][at] - sum(gain[at] for gain in gains) for at in range(len(frames))]]
            for before, after in zip(gains, gains[1:]):
                shifts.append([shift + left + right for shift, left, right in zip(shifts[-1], before, after)])
            for (member, swell, growth, shares), lean, shift in zip(runs, leans, shifts):
                letter, place = member["letter"], member["place"]
                key_run(member["modifier"], member["swelling"], frames, [1.0 + swell * share for share in shares])
                for axis in range(3):
                    key_run(letter, "scale", frames, [member["size"] * (1.0 + growth * share) for share in shares],
                            axis)
                key_run(letter, "location", frames, [place.x + moved for moved in shift], 0)
                # The lens is on the letters' negative Y, and a turn about X brings a letter's top towards it.
                key_run(letter, "location", frames, [place.y - wave["forward"] * share for share in shares], 1)
                key_run(letter, "rotation_euler", frames, [math.radians(wave["nod"]) * share for share in shares], 0)
                key_run(letter, "rotation_euler", frames, lean, 1)
                if member["plate"]:
                    key_run(member["plate"], member["ink"], frames,
                            [TUBE_RADIUS * (1.0 + swell * share) + KEYLINE_WIDTH for share in shares])
        if wave["badge"]:
            # The disc pulses with its two letters.
            frames = range(turns[-1], last + 1)
            for axis in range(3):
                key_run(logo.disc, "scale", frames,
                        [1.0 + wave["badge"][3] * swollen(frame - turns[-1], wave["shape"]) for frame in frames],
                        axis)

    # The soft lamp, the room and the wall's own light, each as a share of what it is in the still.
    for owner, path, full, low_share in ((studio.soft.data, "energy", SOFT_POWER, MOVE_SOFT),
                                         (studio.room, "default_value", WORLD_STRENGTH, MOVE_WORLD),
                                         (studio.wall_glow, "default_value", 1.0, MOVE_WALL)):
        for frame, share in ((still, 1.0), (medal, low_share), (reveal_end, low_share + (1.0 - low_share) * 0.35),
                             (settle_end, low_share + (1.0 - low_share) * SETTLE_LIGHT), (finale, 1.0)):
            key(owner, path, frame, full * share)
    # What the tubes mirror of the room: all of it while the camera moves, the still's share from the rest on.
    for frame, share in ((still, STILL_MIRROR), (medal, MOVE_MIRROR), (settle_end, MOVE_MIRROR),
                         (finale, STILL_MIRROR)):
        key(studio.mirror, "default_value", frame, share)
    # The bubbles are the animation's alone, and float up for the whole of it, the near ones faster.
    key(studio.bubbles, "default_value", still, 0.0)
    key(studio.bubbles, "default_value", medal, 1.0)
    floating = set()
    for index, (bubble, behind) in enumerate(studio.bubble_items):
        start = Vector(bubble.location)
        rise = BUBBLE_RISE * (1.6 - behind / WALL_BEHIND)
        sway = 0.25 * rise * (1.0 if index % 2 else -1.0)
        for frame, place in ((still, start), (medal, start), (LAST_FRAME, start + Vector((sway, 0.0, rise)))):
            key(bubble, "location", frame, place)
        floating.add(bubble.animation_data.action)

    def on_the_way(share):
        # A frame between the reveal's end and the rest, at that share of the way.
        return round(reveal_end + (finale - reveal_end) * share)

    # The bands: (frame, share of the still's radiance, degrees turned round the axis to the still's lens). They
    # come up through the medal, softly; from the reveal's end to the rest each sways to and fro about where it
    # is in the still, a little less each time and none in step with another, so the streaks it lays along the
    # tubes never stand. (That axis goes with the camera: see the bands' rig.) THE KEY IS LOW UNTIL THE LENS IS
    # LONG: the rig is right for the letter the lens is aimed at, and under the low camera's wide lens the S and
    # the R are seen from 33 to 38 degrees to the side of that (6 where the camera lands), so their faces still
    # mirror part of the band. On frame 57 at 1280 px, of the lit pixels: at half the still's radiance 10.5 %
    # pale and 2.6 % white, at 0.3 of it 7.7 % and 1.2 % (9.7 % and 0.5 % before the rig, as the foil look). And
    # 0.15 where the medal ends keeps the opening what it was: at 0.35 the disc's edge was a wide pale band
    # (10.0 % of the lit pixels pale on frame 27 against 7.0 %).
    turns = {
        "Key": ((still, 1.0, 0.0), (medal, 0.0, -80.0), (medal_end, 0.15, -40.0),
                (reveal_end, 0.3, 20.0), (on_the_way(0.30), 0.8, -14.0), (on_the_way(0.62), 1.0, 10.0),
                (finale, 1.0, 0.0)),
        "Sheen": ((still, 1.0, 0.0), (medal, 0.0, -40.0), (medal_end, 0.4, -25.0), (reveal_end, 0.8, 10.0),
                  (on_the_way(0.40), 1.0, -12.0), (on_the_way(0.75), 1.0, 7.0), (finale, 1.0, 0.0)),
        "Fill": ((still, 1.0, 0.0), (medal, 0.0, 60.0), (medal_end, 0.5, 40.0), (reveal_end, 1.0, 15.0),
                 (on_the_way(0.25), 1.0, -12.0), (on_the_way(0.55), 1.0, 12.0), (on_the_way(0.80), 1.0, -6.0),
                 (finale, 1.0, 0.0)),
    }
    for name, steps in turns.items():
        band, radiance, full = studio.arcs[name]
        for frame, share, degrees in steps:
            key(radiance, "default_value", frame, full * share)
            key(band, "rotation_euler", frame, (0.0, math.radians(degrees), 0.0))

    def lit(share, frame):
        # A lamp that is out keeps a breath of its power on every frame but the still (see SPOT_OUT).
        return share if frame == still else max(share, SPOT_OUT)

    # The spots: (frame, share of full power, what it is pointed at). The blue one is on from the first frame, so
    # the medal comes out of the dark as a rim; the warm one comes up through the medal and on through the
    # reveal, not struck (at the medal's end the two together light the badge about as the still does); the magenta
    # one comes with the reveal. At the reveal's end each has its own part of the logo, so no part is lit by all
    # three and bleached, and the warm one still reaches the medal. From there to the rest they cross the logo
    # to and fro, each along its own height and none turning when another does, dimming as the soft lamp comes
    # up; over the last wave they sweep off to the sides and go out.
    sweeps = {
        "Spot blue": ((still, 0.0, centre), (medal, 0.5, badge), (medal_end, 0.75, badge + Vector((0.3, 0.0, 0.3))),
                      (reveal_end, 0.8, across(-1.6, 1.4)), (on_the_way(0.33), 0.7, across(1.7, 1.1)),
                      (on_the_way(0.66), 0.45, across(-1.5, 0.9)), (finale, 0.0, across(-4.5, 2.8))),
        "Spot warm": ((still, 0.0, centre), (medal, 0.0, badge + Vector((-0.3, 0.0, 0.0))),
                      (medal_end, 0.5, badge), (reveal_end, 0.9, across(0.0, -0.9)),
                      (on_the_way(0.30), 0.75, across(1.2, -1.5)), (on_the_way(0.60), 0.5, across(-1.1, -1.1)),
                      (finale - 3, 0.0, across(0.0, 0.2))),
        "Spot magenta": ((still, 0.0, centre), (medal, 0.0, across(2.6, -1.2)),
                         (medal_end - 4, 0.0, across(2.6, -1.2)), (medal_end + 10, 1.0, across(2.2, -0.9)),
                         (reveal_end, 0.8, across(1.8, 0.4)), (on_the_way(0.40), 0.7, across(-1.6, -0.2)),
                         (on_the_way(0.72), 0.45, across(1.5, 0.1)), (finale, 0.0, across(4.5, 2.6))),
    }
    for name, steps in sweeps.items():
        lamp, target, power = studio.spots[name]
        for frame, share, place in steps:
            key(lamp.data, "energy", frame, power * lit(share, frame))
            key(target, "location", frame, place)

    # The rims come up with the reveal, when there is an outline to draw, and go out with the spots.
    for lamp, power in studio.rims.values():
        for frame, share in ((still, 0.0), (medal, 0.0), (medal_end, 0.15), (reveal_end, 1.0), (settle_end, 0.6),
                             (finale, 0.0)):
            key(lamp.data, "energy", frame, power * lit(share, frame))
    # The glint crosses the badge from left to right while the medal is on, and is gone as the reveal gets going.
    lamp, target, power = studio.glint
    (x, y, z), travel = GLINT[0], GLINT[1]
    out = medal_end + 10
    for frame in (still, medal, out):
        key(target, "location", frame, badge)
    for frame, share in ((still, 0.0), (medal, 0.0), (medal + 5, 1.0), (medal_end, 1.0), (out, 0.0)):
        key(lamp.data, "energy", frame, power * lit(share, frame))
    key(lamp, "location", still, badge + Vector((x - travel, y, z)))
    key(lamp, "location", medal, badge + Vector((x - travel, y, z)))
    key(lamp, "location", out, badge + Vector((x + travel, y, z)))
    floating.add(lamp.animation_data.action)

    # The contour and the glow are drawn for the flat view: they come in as the camera reaches it, the glow past
    # where it stays and back, with the logo's own light blooming over the picture for those frames (the charge).
    nodes = scene.node_tree.nodes
    line = nodes["Contour strength"].inputs[1]
    halo = nodes["Glow strength"].inputs[1]
    charge = nodes["Charge"].inputs[0]
    full = 1.0 if contour else 0.0
    for frame, share in ((still, full), (medal, 0.0), (settle_end - CONTOUR_FADE, 0.0), (settle_end, full)):
        key(line, "default_value", frame, share)
    for frame, share in ((still, still_glow), (medal, 0.0), (settle_end - CONTOUR_FADE, 0.0),
                         (settle_end + 1, move_glow * GLOW_PULSE), (settle_end + 16, move_glow)):
        key(halo, "default_value", frame, share)
    for frame, share in ((still, 0.0), (medal, 0.0), (settle_end - 7, 0.0), (settle_end, FLASH),
                         (settle_end + 12, 0.0)):
        key(charge, "default_value", frame, share)

    # The stars are flat cards, which only the flat view can show: they pop on with the glow, one after another,
    # turning into place, and from then on they breathe, each out of step with the next.
    beat, smaller, dimmer = SPARKLE_BREATH
    for order, sparkle in enumerate(logo.sparkles):
        size = sparkle.scale.x
        frame = settle_end - 8 + SPARKLE_STAGGER * order
        popped = frame + sum(frames for frames, _ in SPARKLE_POP)
        key(sparkle, '["twinkle"]', still, 1.0)
        key(sparkle, "scale", still, (size, size, size))
        key(sparkle, "rotation_euler", still, 0.0, 1)
        for at in (medal, frame):
            key(sparkle, '["twinkle"]', at, 0.0)
            key(sparkle, "scale", at, (0.001 * size, 0.001 * size, 0.001 * size))
            key(sparkle, "rotation_euler", at, math.radians(-SPARKLE_TURN), 1)
        key(sparkle, '["twinkle"]', frame + 3, 1.0)
        key(sparkle, "rotation_euler", popped, 0.0, 1)
        for frames, share in SPARKLE_POP:
            frame += frames
            key(sparkle, "scale", frame, (size * share, size * share, size * share))
        frame = popped + beat + 2 * order
        low_tide = True
        while frame <= LAST_FRAME + beat:
            share = 1.0 - smaller if low_tide else 1.0
            key(sparkle, "scale", frame, (size * share, size * share, size * share))
            key(sparkle, '["twinkle"]', frame, 1.0 - dimmer if low_tide else 1.0)
            low_tide = not low_tide
            frame += beat

    # Frame 0 holds until the move starts; everything after it eases from key to key without overshooting one,
    # bar what floats or crosses at one pace from its first key to its last.
    for action in bpy.data.actions:
        for curve in action.fcurves:
            steady = action in floating and curve.data_path == "location"
            for point in curve.keyframe_points:
                point.interpolation = "CONSTANT" if point.co[0] < 0.5 else ("LINEAR" if steady else "BEZIER")
                point.handle_left_type = point.handle_right_type = "AUTO_CLAMPED"
            curve.update()
    scene.frame_set(0)


def report_fit(scene, logo):
    """
    How much of the frame is left round the logo, every third frame from the reveal's end to the last wave's:
    every vertex of the letters with their keylines and of the disc, swollen and moved as that frame has them,
    through that frame's camera. A figure of the move or of a wave that is changed can put a line of the logo
    outside the frame for a dozen frames; this says so. And how wide the logo is in the frame, which is what
    says whether it lands on its last size at once or comes back to it.
    """
    # The disc's dark rim is a mesh of its own, the disc's child, and reaches further than the disc.
    items = [letter for letter, _, _ in logo.letters] + [logo.disc]
    items += [child for child in logo.disc.children if child.type == "MESH"]
    tightest = (9.0, 0, "")
    for frame in range(SHOT_REVEAL[1], WAVE_SPANS[-1][1] + 1, 3):
        scene.frame_set(frame)
        depsgraph = bpy.context.evaluated_depsgraph_get()
        camera = scene.camera.evaluated_get(depsgraph)
        # The frame's corners one unit in front of the lens: top right, bottom right, bottom left.
        corners = camera.data.view_frame(scene=scene)
        depth = -corners[0].z
        right, top = corners[0].x / depth, corners[0].y / depth
        left, bottom = corners[2].x / depth, corners[2].y / depth
        low = [9.0, 9.0]
        high = [-9.0, -9.0]
        for item in items:
            evaluated = item.evaluated_get(depsgraph)
            mesh = evaluated.to_mesh()
            points = numpy.empty(len(mesh.vertices) * 3, dtype=numpy.float32)
            mesh.vertices.foreach_get("co", points)
            to_camera = numpy.array(camera.matrix_world.normalized().inverted() @ evaluated.matrix_world)
            seen = points.reshape(-1, 3) @ to_camera[:3, :3].T + to_camera[:3, 3]
            evaluated.to_mesh_clear()
            across = (seen[:, 0] / -seen[:, 2] - left) / (right - left)
            up = (seen[:, 1] / -seen[:, 2] - bottom) / (top - bottom)
            low = [min(low[0], float(across.min())), min(low[1], float(up.min()))]
            high = [max(high[0], float(across.max())), max(high[1], float(up.max()))]
        margins = {"left": low[0], "right": 1.0 - high[0], "top": 1.0 - high[1], "bottom": low[1]}
        print("[logo] fit, frame %3d: %s  wide %5.1f %%" % (
            frame, "  ".join("%s %5.1f %%" % (side, 100.0 * share) for side, share in margins.items()),
            100.0 * (high[0] - low[0])))
        side = min(margins, key=margins.get)
        if margins[side] < tightest[0]:
            tightest = (margins[side], frame, side)
    print("[logo] fit: the tightest is %.1f %% of the frame, on the %s at frame %d" % (
        100.0 * tightest[0], tightest[2], tightest[1]))
    if tightest[0] < 0.0:
        print("[logo] Warning: the logo leaves the frame during the move")
    scene.frame_set(0)


# === RENDER ===

def setup_render(scene, frame_width, frame_height, pixels, samples):
    scene.render.engine = "CYCLES"
    preferences = bpy.context.preferences.addons["cycles"].preferences
    scene.cycles.device = "CPU"
    for kind in ("OPTIX", "HIP", "CUDA", "METAL", "ONEAPI"):
        try:
            preferences.compute_device_type = kind
        except TypeError:
            continue
        preferences.get_devices()
        devices = [d for d in preferences.devices if d.type == kind]
        if devices:
            for d in preferences.devices:
                d.use = d.type == kind
            scene.cycles.device = "GPU"
            break
    print("[logo] Cycles on", scene.cycles.device, preferences.compute_device_type)

    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.01
    scene.cycles.use_denoising = True
    # The graphics card denoises too where it can: on the processor that is a second or two of every layer.
    if hasattr(scene.cycles, "denoising_use_gpu"):
        scene.cycles.denoising_use_gpu = True
    # What the picture is made of is a first bounce and the tubes' mirrorings of one another: light that has
    # bounced off paint more than twice changes nothing a frame can show, and is most of what the wall costs.
    scene.cycles.max_bounces = 6
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 4
    scene.cycles.transmission_bounces = 0
    scene.cycles.volume_bounces = 0
    scene.cycles.transparent_max_bounces = 8
    scene.cycles.filter_width = 1.5

    scene.render.film_transparent = True
    # Even on both sides: a video codec takes nothing else.
    scene.render.resolution_x = pixels + pixels % 2
    scene.render.resolution_y = 2 * round(pixels * frame_height / frame_width / 2.0)
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "16"
    scene.render.image_settings.compression = 60

    scene.display_settings.display_device = "sRGB"
    scene.view_settings.view_transform = "Khronos PBR Neutral"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0


# === THE COMPOSITOR: the violet contour, the glow and the backdrop ===

def build_compositor(scene, frame_width, contour, glow, backdrop):
    """
    Bottom to top: the backdrop (the stage's layer, when there is one), the glow, the contour, the logo. The
    contour comes from the mask layer (see build_plate_group); the glow is the finished logo's alpha blurred, its
    size a share of the frame's width. Both are the same picture at any resolution.
    """
    scene.use_nodes = True
    tree = scene.node_tree
    nodes, links = tree.nodes, tree.links
    nodes.clear()

    def node(kind, label, x, y, **properties):
        n = nodes.new(kind)
        n.label = label
        n.location = (x, y)
        for key, value in properties.items():
            setattr(n, key, value)
        return n

    def layer(name, y):
        n = node("CompositorNodeRLayers", name, 0, y)
        n.layer = name
        return n

    render = layer(LOGO_LAYER, 400)
    mask = layer(MASK_LAYER, -100)

    # The contour is the band just inside the mask's edge once the closing is taken off it again (see
    # build_plate_group): the mask shrunk by the closing is the shape the line runs round, the mask shrunk by the
    # closing and the line's width is what is inside the line. Both distances are in pixels, so each is driven:
    # by the scene's contour properties, the resolution and how much the camera sees across.
    figures = contour_figures(scene)
    pixels = dict(figures, x=(scene, "SCENE", "render.resolution_x"),
                  share=(scene, "SCENE", "render.resolution_percentage"),
                  across=(scene.camera.data, "CAMERA", "ortho_scale"))
    del pixels["offset"]
    scale = " * x * share / 100 / across"
    closing = "max(1, round(closing%s))" % scale
    shape = node("CompositorNodeDilateErode", "Contour: the closing taken off again (driven)", 300, -100,
                 mode="DISTANCE", name="Contour shape")
    inside = node("CompositorNodeDilateErode", "Contour: inside the line (driven)", 300, -300,
                  mode="DISTANCE", name="Contour inside")
    # The mask's edge is made steeper first. Where two plates draw together the gap between them thins to nothing
    # over a long way, and at its soft edge that tail is a long stretch of pixels a little short of full, which
    # the shrinking spreads into a pale smear across the line: cut steeper, the gap ends where it is half a pixel
    # wide. Not cut to a step, because the edge's slope is the line's own anti-aliasing.
    crisp = node("CompositorNodeMapRange", "Contour: the mask's edge, steeper", 150, -100, use_clamp=True)
    crisp.inputs["From Min"].default_value = 0.3
    crisp.inputs["From Max"].default_value = 0.7
    links.new(mask.outputs["Alpha"], crisp.inputs["Value"])
    links.new(crisp.outputs["Value"], shape.inputs["Mask"])
    links.new(crisp.outputs["Value"], inside.inputs["Mask"])
    drive(tree, 'nodes["Contour shape"].distance', "-" + closing, **pixels)
    drive(tree, 'nodes["Contour inside"].distance', "-(%s + max(1, round(width%s)))" % (closing, scale), **pixels)

    ring = node("CompositorNodeMath", "The line", 500, -200, operation="SUBTRACT", use_clamp=True)
    links.new(shape.outputs["Mask"], ring.inputs[0])
    links.new(inside.outputs["Mask"], ring.inputs[1])
    strength = node("CompositorNodeMath", "Contour strength (0 = none)", 700, -200, operation="MULTIPLY",
                    name="Contour strength")
    strength.inputs[1].default_value = 1.0 if contour else 0.0
    links.new(ring.outputs[0], strength.inputs[0])
    contour_colour = node("CompositorNodeRGB", "Contour colour", 700, -400)
    contour_colour.outputs[0].default_value = linear_rgba(CONTOUR_COLOUR)
    line = node("CompositorNodeSetAlpha", "Contour", 900, -200, mode="APPLY")
    links.new(contour_colour.outputs[0], line.inputs["Image"])
    links.new(strength.outputs[0], line.inputs["Alpha"])

    logo = node("CompositorNodeAlphaOver", "Logo over its contour", 1100, 200)
    links.new(line.outputs["Image"], logo.inputs[1])
    links.new(render.outputs["Image"], logo.inputs[2])

    # The glow: the logo's alpha, contour and all, blurred wide. The Gauss filter's deviation is a third of the
    # node's size, and both sizes are taken off the WIDTH (the aspect correction), the side the camera is fitted to.
    alpha = node("CompositorNodeSeparateColor", "", 1300, -100)
    links.new(logo.outputs["Image"], alpha.inputs["Image"])
    size = 100.0 * 3.0 * GLOW_RADIUS / frame_width
    spread = node("CompositorNodeBlur", "Glow: how far it spreads", 1500, -100, filter_type="GAUSS",
                  use_relative=True, aspect_correction="X", factor_x=size, factor_y=size)
    links.new(alpha.outputs["Alpha"], spread.inputs["Image"])
    glow_strength = node("CompositorNodeMath", "Glow strength (0 = none)", 1700, -100, operation="MULTIPLY",
                         name="Glow strength")
    glow_strength.inputs[1].default_value = glow
    links.new(spread.outputs["Image"], glow_strength.inputs[0])
    glow_colour = node("CompositorNodeRGB", "Glow colour", 1700, -300)
    glow_colour.outputs[0].default_value = linear_rgba(GLOW_COLOUR)
    halo = node("CompositorNodeSetAlpha", "Glow", 1900, -100, mode="APPLY")
    links.new(glow_colour.outputs[0], halo.inputs["Image"])
    links.new(glow_strength.outputs[0], halo.inputs["Alpha"])
    lit = node("CompositorNodeAlphaOver", "Logo over its glow", 2100, 200)
    links.new(halo.outputs["Image"], lit.inputs[1])
    links.new(logo.outputs["Image"], lit.inputs[2])

    # The backdrop, for a picture that is not to be laid over anything: the stage's layer, out of focus.
    stage = layer(STAGE_LAYER, -600)
    size = 100.0 * 3.0 * STAGE_BLUR
    far = node("CompositorNodeBlur", "Stage: out of focus", 2100, -600, filter_type="GAUSS", use_relative=True,
               aspect_correction="X", factor_x=size, factor_y=size)
    links.new(stage.outputs["Image"], far.inputs["Image"])
    on_backdrop = node("CompositorNodeAlphaOver", "On the backdrop", 2300, 0)
    links.new(far.outputs["Image"], on_backdrop.inputs[1])
    links.new(lit.outputs["Image"], on_backdrop.inputs[2])
    # The charge (see the figures): the logo's own light spread wide and added over the picture, which the
    # animation does for a few frames as the glow comes in. Nothing in a still.
    size = 100.0 * 3.0 * FLASH_SPREAD
    bloom = node("CompositorNodeBlur", "Charge: the logo's light, spread wide", 2300, -300, filter_type="GAUSS",
                 use_relative=True, aspect_correction="X", factor_x=size, factor_y=size)
    links.new(lit.outputs["Image"], bloom.inputs["Image"])
    charged = node("CompositorNodeMixRGB", "Charge (0 = none)", 2500, -100, blend_type="ADD", name="Charge")
    charged.inputs[0].default_value = 0.0
    links.new(on_backdrop.outputs["Image"], charged.inputs[1])
    links.new(bloom.outputs["Image"], charged.inputs[2])
    choice = node("CompositorNodeSwitch", "Backdrop (ticked) or transparent", 2700, 200, check=backdrop)
    links.new(lit.outputs["Image"], choice.inputs[0])
    links.new(charged.outputs["Image"], choice.inputs[1])

    output = node("CompositorNodeComposite", "", 2900, 200)
    links.new(choice.outputs[0], output.inputs["Image"])
    viewer = node("CompositorNodeViewer", "", 2900, 0)
    links.new(choice.outputs[0], viewer.inputs["Image"])


def render_frames(scene, logo, folder, first, last, step, resume, first_wave, rate):
    """
    The animation's pictures, as PNGs in folder, rendered in stretches that each pay only for what they show.
    The contour's mask is a render layer, and the contour is not drawn until the settle's last CONTOUR_FADE
    frames: the stretches before those are rendered without that layer. The renderer keeps the scene loaded
    between frames, but a letter whose swelling is keyed is built again on every frame, swelling or not: outside
    the waves' own frames the letters and their plates are rendered with those keys taken off them.
    With resume, a picture already in the folder is kept: a render that was stopped goes on where it stopped.
    THE TIMELINE STAYS IN FRAMES AT FPS, WHATEVER THE PICTURES' RATE: rate is how many pictures are made of one
    frame, the first on the frame itself and the others between it and the next, where every key is eased into
    the next one. A picture between two frames needs what either of them needs (the contour's mask from the
    frame before the first one it is drawn on, a wave's keys up to the frame after its last). Those pictures
    are rendered one at a time, each under another name until it is whole: a render that is stopped leaves no
    half-written picture for resume to keep. They are numbered as the pictures of the whole timeline, so with
    two to a frame, frame 50 is logo-0099.png.
    """
    scene.render.use_persistent_data = True
    scene.render.use_overwrite = not resume
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.compression = 15
    scene.frame_step = step
    mask = scene.view_layers[MASK_LAYER]
    drawn = mask.use
    shown_from = SHOT_SETTLE[1] - CONTOUR_FADE + 1
    letters = [letter for letter, _, _ in logo.letters]
    keyed = [(item, item.animation_data.action, item in letters) for item in letters + list(logo.plates.values())
             if item.animation_data and item.animation_data.action]
    spans = WAVE_SPANS if first_wave else WAVE_SPANS[1:]

    def needs(picture):
        """Whether a picture is in a wave, and whether the contour's mask is drawn in it."""
        frame, part = picture
        near = (frame, frame + 1) if part else (frame,)
        swelling = any(wave_first <= at <= wave_last for at in near for wave_first, wave_last in spans)
        return swelling, drawn and near[-1] >= shown_from

    pictures = [(frame, part) for frame in range(first, last + 1, step) for part in range(rate)]
    names = {(frame, part): "logo-%04d.png" % ((frame - 1) * rate + part + 1) for frame, part in pictures}
    os.makedirs(folder, exist_ok=True)
    for (swelling, masked), stretch in itertools.groupby(pictures, needs):
        stretch = list(stretch)
        mask.use = masked
        for item, action, is_letter in keyed:
            # A plate is in the mask and nowhere else: where the mask is not drawn it has no keys to follow.
            moving = swelling and (is_letter or mask.use)
            item.animation_data.action = action if moving else None
            if not moving:
                put_at_rest(item, action)
        if rate == 1:
            # (The first frame before the last: Blender moves each of the two to keep them in order.)
            scene.render.filepath = os.path.join(folder, "logo-")
            scene.frame_start = stretch[0][0]
            scene.frame_end = stretch[-1][0]
            bpy.ops.render.render(animation=True)
            continue
        scene.render.filepath = os.path.join(folder, "unfinished")
        for frame, part in stretch:
            picture = os.path.join(folder, names[frame, part])
            if not (resume and os.path.exists(picture)):
                scene.frame_set(frame, subframe=part / rate)
                bpy.ops.render.render(write_still=True)
                os.replace(scene.render.filepath + ".png", picture)
    for item, action, _ in keyed:
        item.animation_data.action = action
    mask.use = drawn
    return [names[picture] for picture in pictures]


def encode(folder, names, movie, width, height, rate):
    """
    The pictures as an H.264 .mp4 of rate pictures a second, cut in the sequencer of a scene of its own (which
    renders nothing).
    IT IS A LOOK, NOT A MASTER: Blender 4.2 turns the pictures into YUV with the BT.601 matrix and tags the
    stream with nothing, and a player takes an untagged stream of this size for BT.709, so it shows every colour
    off (on the last picture of the 3840 px movie the green letters' G went from 204 to 185 and the wall's from
    4 to 12). The pictures are right: a colour is judged on a picture, and a movie to keep is cut from them by
    Tools/web-capture-encode.py, which converts and tags BT.709 (main prints the line).
    """
    cut = bpy.data.scenes.new("BS3D Logo movie")
    cut.render.resolution_x, cut.render.resolution_y, cut.render.resolution_percentage = width, height, 100
    cut.render.fps = rate
    # The frames are finished pictures: nothing is to be done to their colours a second time.
    cut.display_settings.display_device = "sRGB"
    cut.view_settings.view_transform = "Standard"
    cut.view_settings.look = "None"
    strip = cut.sequence_editor_create().sequences.new_image("Frames", os.path.join(folder, names[0]), 1, 1)
    for name in names[1:]:
        strip.elements.append(name)
    cut.frame_start, cut.frame_end = 1, len(names)
    cut.render.image_settings.file_format = "FFMPEG"
    cut.render.image_settings.color_mode = "RGB"
    cut.render.ffmpeg.format = "MPEG4"
    cut.render.ffmpeg.codec = "H264"
    cut.render.ffmpeg.constant_rate_factor = "HIGH"
    cut.render.ffmpeg.gopsize = max(1, rate // 2)
    cut.render.ffmpeg.audio_codec = "NONE"
    cut.render.filepath = movie
    bpy.ops.render.render(animation=True, scene=cut.name)


def arguments():
    """
    --blend FILE     save the scene, set up for whatever else the line asks for
    --render FILE    render one picture (PNG; with alpha unless there is a backdrop), at --frame (0, the still)
    --movie FILE     render frames --first to --last and cut them into an H.264 .mp4 (the frames stay beside it);
                     the .mp4 is a look, not a master: a player shows its colours off (see encode)
    --frames DIR     render frames --first to --last as PNGs
    --step N         every N-th frame only, for a quick look at the whole move
    --fps N          pictures a second, a multiple of FPS: the frames stay what they are, with pictures between
    --resume 1       keep the frames already rendered (a stopped render goes on; a CHANGED scene must not use it)
    --fit 1          print the space the move leaves round the logo, frame by frame (after moving a camera key)
    --width N        the picture's width in pixels; its height follows from the frame
    --aspect W:H     the frame's shape; without it a still is fitted to the logo and the animation is 16:9
    --margin N       empty space left round the ink, in cap heights
    --samples N      Cycles samples a pixel
    --contour 0|1    the violet contour
    --glow 0..1      the glow's strength (the animation ends on MOVE_GLOW without it)
    --backdrop 0|1   the stage's wall behind the logo (on for the animation without it, off for a still)
    --sparkles 0|1   the stars
    --first-wave 0|1 the wave of swelling that passes while the camera pulls back (FIRST_WAVE without it)
    """
    values = {"blend": None, "render": None, "movie": None, "frames": None, "width": 2048, "samples": 192,
              "frame": 0, "first": 1, "last": LAST_FRAME, "step": 1, "fps": FPS, "resume": 0, "fit": 0,
              "contour": 1, "sparkles": 1, "first-wave": int(FIRST_WAVE)}
    unset = {"aspect": str, "margin": float, "glow": float, "backdrop": int}
    paths = ("blend", "render", "movie", "frames")
    values.update(dict.fromkeys(unset))
    tail = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(tail) % 2:
        raise SystemExit("[logo] Every argument takes a value: " + " ".join(tail))
    for name, value in zip(tail[0::2], tail[1::2]):
        option = name.lstrip("-")
        if option not in values:
            raise SystemExit("[logo] Unknown argument: " + name)
        values[option] = value if option in paths else unset.get(option, type(values[option]))(value)
    if values["fps"] < FPS or values["fps"] % FPS:
        raise SystemExit("[logo] --fps takes a multiple of %d: the timeline is in frames at that rate" % FPS)
    if values["fps"] > FPS and (values["step"] != 1 or values["first"] < 1):
        raise SystemExit("[logo] Pictures between the frames go with every frame from 1 on: no --step, no frame 0")
    if values["aspect"]:
        across, _, up = values["aspect"].partition(":")
        values["aspect"] = float(across) / float(up or 1.0)
    for name in paths:
        if values[name]:
            values[name] = os.path.abspath(values[name])
    return values


def main():
    options = arguments()
    moving = bool(options["movie"] or options["frames"])
    # The fit that is asked about is the animation's, so the scene is set up as for the animation.
    as_moving = moving or bool(options["fit"])
    aspect = options["aspect"] or (MOVE_ASPECT if as_moving else None)
    backdrop = as_moving if options["backdrop"] is None else bool(options["backdrop"])
    still_glow = options["glow"] or 0.0
    move_glow = MOVE_GLOW if options["glow"] is None else options["glow"]
    margin = options["margin"]
    if margin is None:
        # A frame fitted to the logo has to hold what is laid round the ink: the contour, and the glow if any.
        margin = MOVE_MARGIN if aspect else MARGIN + (3.0 * GLOW_RADIUS if still_glow > 0.0 else 0.0)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.name = "BS3D Logo"

    logo = build_logo(scene)
    frame_width, frame_height = frame_size(logo.bounds, margin, aspect)
    studio = build_studio(scene, logo, frame_width)
    build_stage(scene, studio)
    build_layers(scene, bool(options["contour"]), backdrop, bool(options["sparkles"]))
    setup_render(scene, frame_width, frame_height, options["width"], options["samples"])
    build_compositor(scene, frame_width, bool(options["contour"]), still_glow, backdrop)
    animate(scene, logo, studio, bool(options["contour"]), still_glow, move_glow, bool(options["first-wave"]))
    if options["fit"]:
        report_fit(scene, logo)

    if options["blend"]:
        os.makedirs(os.path.dirname(options["blend"]), exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=options["blend"])
        print("[logo] Saved", options["blend"])

    if options["render"]:
        scene.frame_set(options["frame"])
        scene.render.filepath = options["render"]
        bpy.ops.render.render(write_still=True)
        print("[logo] Rendered", scene.render.filepath)

    if moving:
        if options["movie"] and not backdrop:
            print("[logo] Warning: a .mp4 holds no alpha, so without the backdrop the logo stands on black")
        folder = options["frames"] or os.path.splitext(options["movie"])[0] + "-frames"
        names = render_frames(scene, logo, folder, options["first"], options["last"], options["step"],
                              bool(options["resume"]), bool(options["first-wave"]), options["fps"] // FPS)
        print("[logo] Rendered %d frames into %s" % (len(names), folder))
        if options["movie"]:
            # A quick look at every step-th frame still plays at the animation's own speed.
            encode(folder, names, options["movie"], scene.render.resolution_x, scene.render.resolution_y,
                   max(1, round(options["fps"] / options["step"])))
            print("[logo] Cut the movie", options["movie"])
            print("[logo] That .mp4 is a look: a player shows its colours off (see encode). For a movie to keep,")
            print('[logo] with a Python that has PyAV: python -I Tools/web-capture-encode.py --frames "%s"' % folder
                  + ' --pattern "logo-*.png" --fps %d --out <path> --master'
                  % max(1, round(options["fps"] / options["step"])))


main()
