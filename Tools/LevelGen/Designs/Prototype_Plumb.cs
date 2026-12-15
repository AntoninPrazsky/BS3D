using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Plumb</b> (#1278), a prototype in no set while the owner plays it in Scales' place: Scales' balance kept cell
    /// for cell inside its tube, the tube wound with stripes, and eight plumb lines round it.
    /// </summary>
    internal static partial class Program
    {
        //SCALES AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-14): 548 balls in 7 groups and five colours, cleared in 8
        //shots (5 to 13, a lottery), 12 % of the rounds with nowhere to send the ball. Its tube is four facets in two
        //colours, so four shots open it, and the balance's three colours are dealt from the first round with nowhere to go.
        //WHAT IS KEPT: the tube's shape and the balance in it, cell for cell (ScalesPart, two cells further in on a wider
        //field): the post from the glass, the beam, the heavy arm hanging low and the light one high, so a shot on the beam
        //still drops both arms.
        //WHAT IS NEW:
        //  - THE TUBE IS WOUND WITH STRIPES: eight, white and green by turns, each turning an eighth of the way round as it
        //    climbs the tube's twelve courses, so a stripe is one long slanted band a player can follow round the tube.
        //    Like colours are a stripe apart everywhere, so no two stripes are one group. Opening the tube is eight shots
        //    and the balance shows through the gaps as it goes.
        //  - EIGHT PLUMB LINES hang round it, where the field leaves air past the tube: a white thread from the glass and a
        //    magenta bob of three balls under it, four on the axes and four on the diagonals, long and short by turns. A
        //    shot on a thread drops its bob. They touch nothing (a line on an axis stands two cells off the tube's outer
        //    face, one on a diagonal four, past the lattice's reach of one cell in x and in z), so they swing.
        //  - The palette is five colours: white, green and magenta outside, the balance's yellow and cyan inside, disjoint
        //    as the chapter's gate asks (LevelGates.RevealFaults): no colour of the balance anywhere outside it. Both arms
        //    are cyan: they touch only the beam, so they are still two groups, and the sealed colours are two of five, not
        //    three. ⚠ With the arms cyan and magenta, the bobs silver and six colours in all, half the colours dealt
        //    while the tube was closed had nowhere to go: 11 % of the rounds, and no fewer with green bobs (13 %).
        //MEASURED (LevelGen, 16 deals, 2026-12-15): 608 balls, 27 groups. No budget: 28 shots (24 to 53), nowhere 11 %,
        //hidden 2 %, flagged LOTTERY by one long deal. At 31 shots and the glass every 7 (the probe's median and three, the
        //owner's rule): 14 of 16 cleared in 27 (24 to 28), and two deals out of shots, the same at 33. Sag 0 of 5.
        private const byte PLUMB_GRID = 19;

        //How far the shipped tube stands in on the wider field: ScalesPart is asked at (x - SHIFT, z - SHIFT)
        private const int PLUMB_SHIFT = 2;

        //The tube's stripes: how many round it, and how far one turns a course (in turns: an eighth over the tube's twelve)
        private const int PLUMB_STRIPES = 8;
        private const float PLUMB_TWIST = 1f / (PLUMB_STRIPES * (SCALES_DEPTH - 1));

        //The plumb lines, by the plan cell each hangs from and how many courses of thread above its bob: the four on the
        //axes long, the four on the diagonals short, so round the tube they are long and short by turns
        private static readonly (int X, int Z, int Thread)[] PLUMB_LINES =
        {
            (1, 9, 6), (9, 1, 6), (17, 9, 6), (9, 17, 6),
            (4, 4, 3), (14, 4, 3), (14, 14, 3), (4, 14, 3),
        };

        //A bob's length in courses
        private const int PLUMB_BOB = 3;

        private static Design Plumb() => new()
        {
            File = "Plumb.json",
            Name = "Plumb",
            Grid = PLUMB_GRID,
            Depth = SCALES_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 31,
            CeilingStep = 7,
            Payoff = (x, z, r, ang, i, depth) => PlumbPart(x, z, i) is >= 2 and <= 4,   //the beam, the post and the arms
            OccupiedBlock = (x, z, i, depth) => PlumbPart(x, z, i) != 0,
            BlockColour = PlumbColour,
        };

        /// <summary>
        /// 0 air, 1 the tube, 2 the beam and its post, 3 the heavy arm, 4 the light one (ScalesPart's own), 5 a plumb
        /// line's thread, 6 its bob.
        /// </summary>
        private static int PlumbPart(int x, int z, int i)
        {
            int core = ScalesPart(x - PLUMB_SHIFT, z - PLUMB_SHIFT, i);
            if (core != 0) return core;

            int k = SCALES_DEPTH - 1 - i;   //courses down from the glass

            foreach ((int lx, int lz, int thread) in PLUMB_LINES)
            {
                if (x != lx || z != lz) continue;
                if (k < thread) return 5;
                if (k < thread + PLUMB_BOB) return 6;
            }

            return 0;
        }

        private static BallType PlumbColour(int x, int z, int i)
        {
            switch (PlumbPart(x, z, i))
            {
                case 2: return BallType.Type7;    //yellow, the beam and post: Scales' own
                case 3: return BallType.Type5;    //cyan, the heavy arm
                case 4: return BallType.Type5;    //cyan, the light arm: the two arms touch only the beam, so they are two groups
                case 5: return BallType.Type4;    //white, a plumb line's thread
                case 6: return BallType.Type6;    //magenta, its bob
            }

            float dx = x - PLUMB_SHIFT - SCALES_AXIS;
            float dz = z - PLUMB_SHIFT - SCALES_AXIS;
            int stripe = SectorIndex(MathF.Atan2(dz, dx), PLUMB_TWIST * i, PLUMB_STRIPES);

            return stripe % 2 == 0 ? BallType.Type4 : BallType.Type2;   //white / green stripes
        }
    }
}
