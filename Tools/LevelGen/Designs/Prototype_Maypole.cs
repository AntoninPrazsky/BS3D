using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Maypole</b> (#1389), a prototype in no set, drawn for Bunting's place in the Big Top: a ball hung on eight cords
    /// from a ring on the glass, and under every cord a small ball on a thread of its own.
    /// </summary>
    internal static partial class Program
    {
        //THE IDEA: a weight in the middle that every cord pulls to its own side. A cord cut, the ball leans away from it and
        //swings, further with each one, and the last ones carry it out from under the axis. The small balls sway after every
        //shot near them, and the low four hang close over the net, as Bulb's do (Block05_Reveal.cs), which the owner likes.
        //
        //⚠ WHAT WAS TRIED FIRST (2026-12-23), so nobody draws it again:
        //  - Swags between the cords, a small ball in the middle of each: a jumble from the stand. They hang before the
        //    cords and hide them, and no air is left between.
        //  - Cords a full ball thick (1.0): eight of them hold the ball like a frame, the play probe read no close call at
        //    all. At 0.8 it swings.
        //  - Every cord banded alike: their lowest bands meet round the ball in one ring, and one shot takes 43 %. So the
        //    neighbours' bands are swapped, and the best one to five shots take 8, 16, 25, 33 and 41 %.
        //
        //ONE KIND OF THING, ONE LOOK: cords red and white, small balls and their threads yellow, the ball blue and cyan
        //round a white core. All eight cords have one geometry: their ring stands an eighth of a turn apart, half of that
        //off the axes, and the lattice maps each onto the others.
        //
        //MEASURED: 493 balls, 41 groups, five colours. The play probe (16 deals) takes 33 shots (29 to 44) with no budget and
        //the glass at rest, hence 36 by the rule of 2026-12-06; at 36 and the glass every 7 it clears 12, runs out in 3 and
        //loses one at the line, with 1.4 close calls a deal. At 16 Hz the widest socket stands 0.037 of a ball open as drawn;
        //with three neighbouring cords gone 0.111, five 0.156, two opposite ones left 0.122, one left 0.142. A thicker neck
        //under the knob changed none of these.

        private const byte MAYPOLE_GRID = 19;
        private const byte MAYPOLE_DEPTH = 14;

        //The ring of anchors on the glass and the knob each cord hangs from, one ball and a bit across and two courses deep
        private const float MAYPOLE_RING = 6.2f;
        private const float MAYPOLE_KNOB = 1.2f;
        private const int MAYPOLE_KNOB_COURSES = 2;

        //Where a cord meets the ball: how far from the axis and how far under the glass; its half-thickness and its bands
        private const float MAYPOLE_CORD_IN = 2.4f;
        private const float MAYPOLE_CORD_DROP = 4.6f;
        private const float MAYPOLE_CORD = 0.8f;
        private const int MAYPOLE_BANDS = 3;

        //The ball: its middle under the glass, its radius, and the white core that keeps opposite gores apart
        private const float MAYPOLE_BALL_DROP = 6.0f;
        private const float MAYPOLE_BALL = 3.2f;
        private const float MAYPOLE_CORE = 1.3f;

        //The threads: how far from the axis, the course the first ball hangs on, and how many balls long, a long one under
        //every other cord. A small ball is the lattice's own octahedron: a ball, the four under it and the one under those
        private const float MAYPOLE_THREAD_OUT = 6.01f;
        private const int MAYPOLE_THREAD_TOP = 2;
        private const int MAYPOLE_LONG = 8;
        private const int MAYPOLE_SHORT = 5;

        private const int MAY_AIR = 0, MAY_KNOB = 1, MAY_CORD = 2, MAY_GORE = 3, MAY_CORE = 4, MAY_SMALL = 5;

        /// <summary>What a cell is, the cord it belongs to (0 to 7, by its eighth of the round) and that cord's band.</summary>
        private static int MaypolePart(int x, int z, int i, out int cord, out int band)
        {
            Centred(x, z, i, MAYPOLE_GRID, out float dx, out float dz);
            int k = MAYPOLE_DEPTH - 1 - i;
            float y = k * MathF.Sqrt(0.5f), axis = MathF.Sqrt(dx * dx + dz * dz);

            cord = SilWedge(dx, dz, 8);
            band = 0;

            float down = y - MAYPOLE_BALL_DROP;
            if (axis * axis + down * down <= MAYPOLE_BALL * MAYPOLE_BALL)
                return axis <= MAYPOLE_CORE ? MAY_CORE : MAY_GORE;

            //The cord's own frame: how far out along its bearing and how far to the side of it. SectorIndex counts the
            //eighths from the far side of the round (minus half a turn)
            (float sin, float cos) = MathF.SinCos((cord + 0.5f) * MathF.Tau / 8f - MathF.PI);
            float outward = dx * cos + dz * sin, side = dz * cos - dx * sin;

            float ring = outward - MAYPOLE_RING;
            if (k < MAYPOLE_KNOB_COURSES && ring * ring + side * side <= MAYPOLE_KNOB * MAYPOLE_KNOB) return MAY_KNOB;

            //The cord is a straight rod from the ring to the ball: the nearest point of it, and how far along that stands
            const float RUN = MAYPOLE_CORD_IN - MAYPOLE_RING;
            float t = Math.Clamp((ring * RUN + y * MAYPOLE_CORD_DROP) / (RUN * RUN + MAYPOLE_CORD_DROP * MAYPOLE_CORD_DROP), 0f, 1f);
            float a = ring - RUN * t, b = y - MAYPOLE_CORD_DROP * t;
            if (a * a + b * b + side * side <= MAYPOLE_CORD * MAYPOLE_CORD)
            {
                band = Math.Min(MAYPOLE_BANDS - 1, (int)(t * MAYPOLE_BANDS));
                return MAY_CORD;
            }

            //The thread hangs straight down: on every course the one cell nearest its line
            float ax = MathF.Abs(dx - MAYPOLE_THREAD_OUT * cos), az = MathF.Abs(dz - MAYPOLE_THREAD_OUT * sin);
            int under = k - MAYPOLE_THREAD_TOP - (cord % 2 == 0 ? MAYPOLE_LONG : MAYPOLE_SHORT);
            if (k < MAYPOLE_THREAD_TOP || under > 2) return MAY_AIR;
            if (under != 1) return ax < HALF && az < HALF ? MAY_SMALL : MAY_AIR;

            //The small ball's middle course: the four cells round the one over them
            float overX = NearestCell(MAYPOLE_THREAD_OUT * cos, k - 1), overZ = NearestCell(MAYPOLE_THREAD_OUT * sin, k - 1);
            return MathF.Abs(MathF.Abs(dx - overX) - HALF) < 0.01f && MathF.Abs(MathF.Abs(dz - overZ) - HALF) < 0.01f ? MAY_SMALL : MAY_AIR;
        }

        /// <summary>The centred offset of the cell nearest a line on a course counted from the glass: whole on even ones, a half over on odd.</summary>
        private static float NearestCell(float at, int k) => k % 2 == 0 ? MathF.Round(at) : MathF.Floor(at) + HALF;

        private static BallType MaypoleColour(int x, int z, int i)
        {
            int part = MaypolePart(x, z, i, out int cord, out int band);
            return part switch
            {
                MAY_KNOB or MAY_CORD => (cord + band) % 2 == 0 ? BallType.Type1 : BallType.Type4,   //red, white
                MAY_GORE => cord % 2 == 0 ? BallType.Type3 : BallType.Type5,                        //blue, cyan
                MAY_SMALL => BallType.Type7,                                                        //yellow
                _ => BallType.Type4,
            };
        }

        private static Design Maypole() => new()
        {
            File = "Maypole.json",
            Name = "Maypole",
            Grid = MAYPOLE_GRID,
            Depth = MAYPOLE_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 16f, Damping = 0.6f },
            Shots = 36,
            CeilingStep = 7,
            OccupiedBlock = (x, z, i, d) => MaypolePart(x, z, i, out _, out _) != MAY_AIR,
            BlockColour = MaypoleColour,
        };
    }
}
