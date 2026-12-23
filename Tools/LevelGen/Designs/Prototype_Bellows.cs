using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Bellows</b> (#1389), a prototype in no set: a stack of four square plates, each hung from the one above by cords
    /// and chains a little longer than the gap, with a pane of glass in every side of every gap. A pane shot out lets one
    /// side of what hangs under it go, so the body leans and swings.
    /// </summary>
    internal static partial class Program
    {
        //THE IDEA IS THE CONCERTINA'S (#1290, Prototype_Concertina.cs has the owner's three rulings on it): rigid plates two
        //courses thick, glass between them flush with the lower one's rim, and chains one ball thick that hang slack until
        //the glass is gone.
        //
        //⚠ THE SECOND FORM, AND WHAT WAS WRONG WITH THE FIRST. That was the Concertina's own drawing (DrawStack) with a
        //fourth plate. The owner (2026-12-23) liked its look, its swing and one rescue from under the net, but "in several
        //plays I brought down a substantial part of the map at once in a few shots, aiming high, so that only the ceiling
        //was left and the level felt too simple"; he cleared it in 19, 16, 12 and 8 shots of 26. Measured
        //(Research/Level-Length/cheapest-shots.py, the share of the balls the best one, two, three and four shots take):
        //32, 76, 86 and 93 %. A red ball into the top ring took the whole ring and the red petals over and under it, and a
        //yellow one into the ring below then took the rest of the second plate, with everything that hung on it. SO:
        //  - THE GLASS IS FOUR PANES A GAP, not a ring: glass is one body to a shot, and a pane is one side.
        //  - TWO PLATES THAT SHARE A GAP SHARE NO COLOUR (red and yellow, cyan and magenta, red and yellow), so a shot into
        //    a pane takes petals of one plate only. The chains (blue) and the corner cords (white) wear neither's.
        //  - THE TWO LARGE PLATES ARE EIGHT PETALS, not four.
        //  - A CORD IN EVERY CORNER of the two upper gaps, where the ring's corner was: a plate hangs on four sides and four
        //    corners.
        //The same measure now reads 9, 21, 29 and 38 %, which is Bulb's and Frond's (both promoted by him).
        //
        //⚠ NO CORD DOWN THE MIDDLE. Four threads from hub to hub were tried, out of sight behind the panes: the shortest way
        //between two plates, so they took nearly all the weight and stood 0.11 to 0.13 of a ball open (at 13 Hz) as soon as
        //a gap's glass was gone, where the corners alone share it with the chains.
        //
        //THE SPRING IS 18 Hz, softer than the first form's 24: the owner wants the chapter's redraws soft (2026-12-23).
        //Hung as drawn, the widest socket stands 0.010 of a ball open. With the top gap's glass gone the plates under it
        //hang on what is left there: on chains and cords 0.032, on the chains of one side and the cords 0.129, on the four
        //cords alone 0.104, on two of them 0.107 (Research/Level-Length/glass-core/bellows-states.py). 20 Hz closed only
        //the one-sided state (0.058).
        //
        //THE BUDGET, by the rule of 2026-12-06: the play probe's median of 34 (27 to 47, no budget and the glass at rest)
        //and three. At 37 and the glass every 7: 11 of 16 deals cleared, 3 out of shots, 2 lost at the line.

        private const byte BELLOWS_GRID = 17;

        //A plate's half-width, from the glass down, and its hub's; the foot is all hub
        private static readonly float[] BELLOWS_PLATES = { 4.6f, 3.6f, 2.6f, 1.6f };
        private static readonly float[] BELLOWS_HUBS = { 1.6f, 1.6f, 0.6f, 1.6f };

        //Petals a plate, and the turn that puts a boundary on the axes (eight) or a petal's middle on them (four)
        private static readonly int[] BELLOWS_PETALS = { 8, 8, 4, 1 };

        //The gaps that have a cord in each corner: the third is too narrow for one beside its panes
        private const int BELLOWS_CORDED_GAPS = 2;

        //Four plates of PLATE_COURSES and three gaps of CORE_COURSES: even, as the field's depth is
        private const byte BELLOWS_DEPTH = 14;

        private const int BEL_AIR = 0, BEL_HUB = 1, BEL_PETAL = 2, BEL_PANE = 3, BEL_CHAIN = 4, BEL_CORD = 5;

        /// <summary>What a cell is, by its offsets from the axis and its course from the glass; and the plate it belongs to or hangs from.</summary>
        private static int BellowsPart(int x, int z, int i, out float dx, out float dz, out int plate)
        {
            Centred(x, z, i, BELLOWS_GRID, out dx, out dz);
            float ax = MathF.Abs(dx), az = MathF.Abs(dz), r = MathF.Max(ax, az), side = MathF.Min(ax, az);

            int k = BELLOWS_DEPTH - 1 - i, course = k % (PLATE_COURSES + CORE_COURSES);
            plate = k / (PLATE_COURSES + CORE_COURSES);

            if (course < PLATE_COURSES)
            {
                if (r <= BELLOWS_PLATES[plate]) return r <= BELLOWS_HUBS[plate] ? BEL_HUB : BEL_PETAL;

                //A chain's last ball stands beside the lower plate's rim, on that plate's first course
                if (course > 0 || plate == 0) return BEL_AIR;
                plate--;
                return BellowsChain(dx, dz, plate, false) ? BEL_CHAIN : BEL_AIR;
            }

            float rim = BELLOWS_PLATES[plate + 1];
            if (r <= rim && r > rim - CONCERTINA_GLASS)
            {
                if (side <= rim - CONCERTINA_GLASS) return BEL_PANE;
                return plate < BELLOWS_CORDED_GAPS ? BEL_CORD : BEL_AIR;
            }

            return BellowsChain(dx, dz, plate, course == PLATE_COURSES + 1) ? BEL_CHAIN : BEL_AIR;
        }

        /// <summary>
        /// Whether a cell is one of a gap's chains: three balls down from under the upper plate's rim, in every other row
        /// of a side, the middle one bowed half a cell out and half a cell along. One side is stated and the others are its
        /// quarter turns, so every chain has the same length and takes the same share.
        /// </summary>
        private static bool BellowsChain(float dx, float dz, int plate, bool middle)
        {
            float ax = MathF.Abs(dx), az = MathF.Abs(dz);
            if (ax == az) return false;

            float outward = MathF.Max(ax, az);
            float along = ax > az ? (dx < 0f ? dz : -dz) : (dz < 0f ? -dx : dx);
            if (middle) along -= HALF;

            float edge = MathF.Floor(BELLOWS_PLATES[plate]) + (middle ? HALF : 0f);
            return outward == edge && along % 2f == 0f && MathF.Abs(along) < BELLOWS_PLATES[plate + 1];
        }

        private static BallType BellowsColour(int x, int z, int i)
        {
            switch (BellowsPart(x, z, i, out float dx, out float dz, out int plate))
            {
                case BEL_CHAIN: return BallType.Type3;      //blue
                case BEL_PETAL:
                    bool first = SilWedge(dx, dz, BELLOWS_PETALS[plate], BELLOWS_PETALS[plate] == 4 ? 0.125f : 0f) % 2 == 0;
                    return plate == 1
                        ? first ? BallType.Type5 : BallType.Type6       //cyan, magenta
                        : first ? BallType.Type1 : BallType.Type7;      //red, yellow
                default: return BallType.Type4;     //white: the hubs, the foot, the corner cords; glass is unread
            }
        }

        private static Design Bellows() => new()
        {
            File = "Bellows.json",
            Name = "Bellows",
            Grid = BELLOWS_GRID,
            Depth = BELLOWS_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 18f, Damping = 0.6f },
            Shots = 37,
            CeilingStep = 7,
            OccupiedBlock = (x, z, i, d) => BellowsPart(x, z, i, out _, out _, out _) != BEL_AIR,
            BlockColour = BellowsColour,
            BlockKind = (x, z, i, d) => BellowsPart(x, z, i, out _, out _, out _) == BEL_PANE ? BallKind.Transparent : BallKind.Normal,
        };
    }
}
