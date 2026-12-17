using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Druse</b> (#1278), a prototype in no set while the owner plays it in Grotto's place: Grotto's crate and the cave of
    /// stalactites inside it, the walls in narrower stripes of four colours, with glass windows any colour opens.
    /// </summary>
    internal static partial class Program
    {
        //GROTTO AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-17): 628 balls, 22 groups, five colours, cleared in 25 shots
        //(22 to 36) of 52, and 15 % of the rounds with nowhere to send the ball: the cave's cyan and magenta are two of five
        //colours, sealed and dealt from the first round, and its walls are thirteen stripes three cells wide.
        //WHAT IS KEPT: the crate, one cell thick with an open bottom, and the cave inside it (GrottoPart), a cap on the glass
        //in nine squares and a stalactite under each, cyan and magenta.
        //WHAT IS NEW:
        //  - THE STRIPES ARE TWO CELLS WIDE, twenty round the crate, in four colours by turns (red, yellow, green, white), so
        //    the sealed colours are two of six. Each reaches the glass.
        //  - GLASS WINDOWS, a column on each side at three places (DRUSE_WINDOW_AT), between the window courses, wherever a pane
        //    touches nothing of the cave: the door any colour opens.
        //  ⚠ WINDOWS ALONE DID NOT CURE IT while the sealed colours were half of four: two windows a side left 10 % of the
        //    rounds with nowhere to go; four wall colours took it to 6 %, three windows a side to 4 % (five a side, 4 %).
        //  ⚠ ONE-CELL STRIPES (in two colours, before the windows) were 50 groups and 52 shots, 12 of 16 deals out of shots:
        //    too long for one level. Under three windows a side they leave two-ball stubs the repair pass has to join.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 628 balls (80 of them glass), 28 groups, six colours. At 52 shots and
        //the glass every 10, all 16 cleared in 38 (33 to 46), nowhere 4 %. At 41 and every 8 (the probe's median 38 and
        //three; the glass a fifth of the budget, rounded): 13 of 16 cleared in 37 (35 to 41), three out of shots, none lost at the line, the
        //line never nearer than 2.4. Sag 0 of 5.

        //The walls' stripes: their width in cells round the perimeter, and their colours by turns (the perimeter's 40 cells
        //are a whole number of rounds of them)
        private const int DRUSE_STRIPE = 2;
        private static readonly BallType[] DRUSE_WALL = { BallType.Type1, BallType.Type7, BallType.Type2, BallType.Type4 };   //red, yellow, green, white

        //The windows: where along each side of the crate (cells from its corner), and between which courses
        private static readonly int[] DRUSE_WINDOW_AT = { 3, 5, 7 };
        private const int DRUSE_WINDOW_LOW = 2;
        private const int DRUSE_WINDOW_HIGH = 8;

        private static Design Druse() => new()
        {
            File = "Druse.json",
            Name = "Druse",
            Grid = GROTTO_GRID,
            Depth = GROTTO_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 41,
            CeilingStep = 8,
            Payoff = (x, z, r, ang, i, depth) => GrottoPart(x, z, i, depth) >= 2,   //the cap and its spires
            OccupiedBlock = (x, z, i, depth) => GrottoPart(x, z, i, depth) != 0,
            BlockKind = (x, z, i, depth) => DruseWindow(x, z, i) ? BallKind.Transparent : BallKind.Normal,
            BlockColour = DruseColour,
        };

        /// <summary>A glass window: a wall cell at one of <see cref="DRUSE_WINDOW_AT"/> along its side, between the window
        /// courses, and touching nothing of the cave inside, which a pane would unseal.</summary>
        private static bool DruseWindow(int x, int z, int i)
        {
            if (i < DRUSE_WINDOW_LOW || i > DRUSE_WINDOW_HIGH || GrottoPart(x, z, i, GROTTO_DEPTH) != 1) return false;

            int along = GrottoPerimeter(x, z) % (GROTTO_HI - GROTTO_LO);
            if (System.Array.IndexOf(DRUSE_WINDOW_AT, along) < 0) return false;

            return !AnyNeighbour(x, z, i, (nx, nz, ni) => ni >= 0 && ni < GROTTO_DEPTH && GrottoPart(nx, nz, ni, GROTTO_DEPTH) >= 2);
        }

        private static BallType DruseColour(int x, int z, int i)
        {
            if (GrottoPart(x, z, i, GROTTO_DEPTH) == 1) return Band(GrottoPerimeter(x, z) / DRUSE_STRIPE, DRUSE_WALL);

            return GrottoColour(x, z, i, GROTTO_DEPTH);   //the cap and the spires, cyan and magenta as Grotto's
        }
    }
}
