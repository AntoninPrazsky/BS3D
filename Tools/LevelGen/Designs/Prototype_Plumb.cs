using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Plumb</b> (#1278), a prototype in no set while the owner plays it in Scales' place: Scales' balance kept cell
    /// for cell inside its tube, the tube wound with stripes and glazed with eight narrow windows, and four plumb lines
    /// round it.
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
        //  - THE TUBE IS WOUND WITH STRIPES: eight, magenta and green by turns, each turning an eighth of the way round as
        //    it climbs the tube's twelve courses, so a stripe is one long slanted band a player can follow round the tube.
        //  - EIGHT WINDOWS OF GLASS are cut into it, one cell wide, on the axes and on the diagonals, over the six courses
        //    the balance hangs at. A window is a door any colour opens: whatever lands on it colours its glass and falls
        //    with it, so the balance's yellow and cyan have somewhere to go from the first round, and the hole looks
        //    straight at the balance. The pair on the x axis looks along the beam at an arm end on, the pair on z across
        //    it.
        //  - FOUR PLUMB LINES hang round it on the diagonals, long and short by turns: a magenta thread from the glass and
        //    a green bob of three under it. A shot on a thread drops its bob. They touch nothing (a line stands two cells
        //    off a diagonal window in both x and z, past the lattice's reach of one), so they swing, and each hangs in
        //    front of a window. The axes are left clear in front of their windows.
        //  - The palette is four colours: magenta and green outside, the balance's yellow and cyan inside, disjoint as the
        //    chapter's gate asks (LevelGates.RevealFaults). Both arms are cyan: they touch only the beam, so they are still
        //    two groups.
        //THE OWNER (2026-12-17, the first draft at 31 shots): a first ball in yellow had nowhere to go and had to be thrown
        //away; the level was dull and too white, and some games ended in shooting the last white clusters without a
        //thought. That draft had no windows, white stripes and eight lines with white threads.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 576 balls, 19 groups, 72 of them glass. At 26 shots and the glass every
        //5 (the probe's median and three; the budget over five): all 16 cleared in 23 (19 to 26), 1 % of the rounds with
        //nowhere to go and none of them yellow or cyan (the first draft: 8 %, 28 of 33 such rounds yellow or cyan), 0.9
        //rounds a deal rescued at the line, the swing after a shot up to 6.5. Sag 0 of 5.
        //  ⚠ Four windows three cells wide on the axes alone did not do it: the outer colours spent them early, being the
        //    largest releases in reach, and the white threads then had nowhere to go in 31 rounds of 16 deals. Glass
        //    panes between thin ribs all round the tube put glass on the glass course, where a pane with nothing beside it
        //    stays. The balance hung three or four courses lower stood within a shot's reach at the start (not a reveal).
        private const byte PLUMB_GRID = 19;

        //How far the shipped tube stands in on the wider field: ScalesPart is asked at (x - SHIFT, z - SHIFT)
        private const int PLUMB_SHIFT = 2;

        //The tube's stripes: how many round it, and how far one turns a course (in turns: an eighth over the tube's twelve)
        private const int PLUMB_STRIPES = 8;
        private const float PLUMB_TWIST = 1f / (PLUMB_STRIPES * (SCALES_DEPTH - 1));

        //The windows: the courses they span, from the heavy pan's foot (4) to the beam (9), ScalesPart's own, so a window
        //looks straight at the balance
        private const int PLUMB_WINDOW_LOW = 4;
        private const int PLUMB_WINDOW_HIGH = 9;

        //The plumb lines, by the plan cell each hangs from and how many courses of thread above its bob: on the
        //diagonals, long and short by turns
        private static readonly (int X, int Z, int Thread)[] PLUMB_LINES =
        {
            (4, 4, 5), (14, 4, 3), (14, 14, 5), (4, 14, 3),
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
            Shots = 26,
            CeilingStep = 5,
            Payoff = (x, z, r, ang, i, depth) => PlumbPart(x, z, i) is >= 2 and <= 4,   //the beam, the post and the arms
            OccupiedBlock = (x, z, i, depth) => PlumbPart(x, z, i) != 0,
            BlockColour = PlumbColour,
            BlockKind = (x, z, i, depth) => PlumbPart(x, z, i) == 7 ? BallKind.Transparent : BallKind.Normal,
        };

        /// <summary>
        /// 0 air, 1 the tube, 2 the beam and its post, 3 the heavy arm, 4 the light one (ScalesPart's own), 5 a plumb
        /// line's thread, 6 its bob, 7 a window.
        /// </summary>
        private static int PlumbPart(int x, int z, int i)
        {
            int core = ScalesPart(x - PLUMB_SHIFT, z - PLUMB_SHIFT, i);
            if (core == 1 && i >= PLUMB_WINDOW_LOW && i <= PLUMB_WINDOW_HIGH)
            {
                //A window is the tube's cells on an axis (dx or dz zero) or on a diagonal (|dx| = |dz|)
                int dx = Math.Abs(x - PLUMB_SHIFT - SCALES_AXIS);
                int dz = Math.Abs(z - PLUMB_SHIFT - SCALES_AXIS);
                if (dx == 0 || dz == 0 || dx == dz) return 7;
            }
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
                case 5: return BallType.Type6;    //magenta, a plumb line's thread
                case 6: return BallType.Type2;    //green, its bob
            }

            float dx = x - PLUMB_SHIFT - SCALES_AXIS;
            float dz = z - PLUMB_SHIFT - SCALES_AXIS;
            int stripe = SectorIndex(MathF.Atan2(dz, dx), PLUMB_TWIST * i, PLUMB_STRIPES);

            return stripe % 2 == 0 ? BallType.Type6 : BallType.Type2;   //magenta / green stripes (a window's type is never read)
        }
    }
}
