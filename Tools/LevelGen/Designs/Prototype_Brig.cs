using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Brig</b> (#1278), a prototype in no set while the owner plays it in Ship's place: Ship's tank and the ship at anchor
    /// in it, the tank in narrower stripes of four colours with glass windows.
    /// </summary>
    internal static partial class Program
    {
        //SHIP AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-14): 523 balls in 22 groups and five colours, cleared in 25
        //shots (22 to 37) of 54, 12 % of the rounds with nowhere to send the ball. Its tank is sixteen stripes in two
        //colours, and the ship's red sail and white rigging are dealt from the first round with no way in.
        //WHAT IS KEPT: the tank (an oblong one cell thick, open at the top and the bottom, ShipPart) and the ship at anchor
        //in it, cell for cell and in its own colours: the brown hull, the red sail and the white rigging that carries it.
        //WHAT IS NEW:
        //  - ONE-CELL STRIPES in four colours (cyan, yellow, green, magenta) where Ship has two-cell ones in two, so the tank is
        //    thirty-two stripes, each a column from the glass (to the bottom, or to the window under it), and the level 38
        //    groups. Four colours by turns
        //    keep apart the stripes two apart that meet across a corner.
        //  - EIGHT WINDOWS OF GLASS from the tank's bottom course up to course 5, a little into the sail's foot (the deck is
        //    course 2): three on each broad side, one
        //    facing each stay and the mast, and one in the middle of each end. A window is the door any colour opens, and the
        //    column above it still hangs from the glass.
        //  ⚠ WINDOWS IN THE MIDDLE OF A ONE-CELL STRIPE cut it in two, and the stub under them hangs on its neighbours: at
        //    courses 4 to 8 the level was 46 groups and 51 shots, 8 of 16 deals out of shots and one lost at the line.
        //  ⚠ TWO-CELL STRIPES in four colours took nowhere to 0 % but left the level 22 groups and 27 shots.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 523 balls (48 of them glass), 38 groups, seven colours. At 54 shots and
        //the glass every 10, all 16 cleared in 43 (40 to 53), nowhere 2 %. At 46 (the probe's median 43 and three) and every
        //10: 14 of 16 cleared in 43 (40 to 46), two out of shots, none lost at the line, nowhere 1 %. At every 9 (a fifth of
        //the budget), 2 of 16 were lost at the line and 3 ran out. It runs near the line: in play the lowest ball went 2.7
        //under it and was regained within the rescue window (Ship's own 1.1). The unshot sag test, whose Bepu is threaded and
        //varies, came from 3.0 clear to 1.75 under it over 18 runs, and one run sagged one order of five.
        //The stripes: their width round the tank's perimeter, and their colours by turns
        private const int BRIG_STRIPE = 1;
        private static readonly BallType[] BRIG_WALL = { BallType.Type5, BallType.Type7, BallType.Type2, BallType.Type6 };   //cyan, yellow, green, magenta

        //The windows: where round the perimeter, and between which courses
        private static readonly int[] BRIG_WINDOW_AT = { 2, 5, 8, 13, 18, 21, 24, 29 };
        private const int BRIG_WINDOW_LOW = 0;
        private const int BRIG_WINDOW_HIGH = 5;

        private static Design Brig() => new()
        {
            File = "Brig.json",
            Name = "Brig",
            Grid = SHIP_GRID,
            Depth = SHIP_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 46,
            CeilingStep = 10,
            Payoff = (x, z, r, ang, i, depth) => ShipPart(x, z, i, depth) >= 2,   //the hull, the sail and the rigging
            PayoffInSight = true,
            OccupiedBlock = (x, z, i, depth) => ShipPart(x, z, i, depth) != 0,
            BlockKind = (x, z, i, depth) => BrigWindow(x, z, i) ? BallKind.Transparent : BallKind.Normal,
            BlockColour = BrigColour,
        };

        /// <summary>Whether a tank cell is glass: at a window's place round the perimeter, between the window courses, and
        /// touching nothing of the ship.</summary>
        private static bool BrigWindow(int x, int z, int i)
        {
            if (ShipPart(x, z, i, SHIP_DEPTH) != 1 || i < BRIG_WINDOW_LOW || i > BRIG_WINDOW_HIGH) return false;
            if (System.Array.IndexOf(BRIG_WINDOW_AT, ShipPerimeter(x, z)) < 0) return false;
            return !AnyNeighbour(x, z, i, (nx, nz, ni) => ShipPart(nx, nz, ni, SHIP_DEPTH) >= 2);
        }

        /// <summary>The ship in Ship's colours, the tank by its stripe.</summary>
        private static BallType BrigColour(int x, int z, int i) => ShipPart(x, z, i, SHIP_DEPTH) == 1
            ? Band(ShipPerimeter(x, z) / BRIG_STRIPE, BRIG_WALL)
            : ShipColour(x, z, i, SHIP_DEPTH);
    }
}
