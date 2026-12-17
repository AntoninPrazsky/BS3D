using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Casket</b> (#1278), a prototype in no set while the owner plays it in Chest's place: Chest's box and the pearl on
    /// its cord inside, the box larger and in slats of four colours, with a glass button in its floor any colour opens.
    /// </summary>
    internal static partial class Program
    {
        //CHEST AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-17): 630 balls in 30 groups and four colours, cleared in 23
        //shots (20 to 35) of 56, 9 % of the rounds with nowhere to send the ball. The pearl's white is dealt from the first
        //round, and nothing of the pearl can be reached until a wall is gone.
        //WHAT IS KEPT: the box (its lid, walls and floor two cells thick, ChestPart's shape) and the white pearl hanging inside
        //it on its cord from the glass, the payoff.
        //WHAT IS NEW:
        //  - A LARGER BOX, ten cells across where Chest's is eight (CASKET_HALF), so a wall is five slats and the level 47
        //    groups.
        //  - FOUR SLAT COLOURS where Chest has three (blue added), so the sealed white is one of five.
        //  - A GLASS BUTTON in the middle of the floor (CASKET_BUTTON), the door any colour opens: a white ball has somewhere
        //    to go from the first round, and the hole looks up at the pearl.
        //  - The box's lone balls are joined to the box (JoinLoneBalls): beside the cord the emitter's repair joined one to
        //    the pearl, and the reveal gate refused the level.
        //  ⚠ AT A FIFTH OF THE BUDGET the glass (every 8) lost 2 of 16 deals at the line and 4 out of shots: the box hangs by
        //    its walls and swings. Chest's own every 12 lost 1 and 2; every 10 lost 3 and 4.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 894 balls (21 of them glass), 47 groups, five colours. At 56 shots and the
        //glass every 12: 15 of 16 cleared in 35 (30 to 44), nowhere 3 %. At 38 (the probe's median 35 and three) and every
        //12: 13 of 16 cleared in 34 (30 to 38), one lost at the line, two out of shots, nowhere 3 %. Sag 0 of 5, the
        //line nearest at 0.49 under it, regained within the rescue window.
        //The box: its grid and its half-width (its walls, lid and floor are Chest's)
        private const byte CASKET_GRID = 17;
        private const float CASKET_HALF = 4.6f;

        //The button: the floor's cells within this radius of the axis are glass
        private const float CASKET_BUTTON = 1.6f;

        //The slats' colours by turns
        private static readonly BallType[] CASKET_SLATS = { BallType.Type10, BallType.Type11, BallType.Type9, BallType.Type3 };

        private static Design Casket() => new()
        {
            File = "Casket.json",
            Name = "Casket",
            Grid = CASKET_GRID,
            Depth = CHEST_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 56,
            CeilingStep = 12,
            Payoff = (x, z, r, ang, i, depth) => CasketPart(x, z, i) == 2,   //the pearl and its cord
            OccupiedBlock = (x, z, i, depth) => CasketPart(x, z, i) != 0,
            BlockKind = (x, z, i, depth) => CasketPart(x, z, i) == 3 ? BallKind.Transparent : BallKind.Normal,
            BlockColour = (x, z, i) => CasketColours()[x, z, i],
        };

        private static BallType[,,] _casketColours;

        /// <summary>The pearl white, the box by its slats, with the box's lone balls joined to the box (<see cref="JoinLoneBalls"/>):
        /// beside the cord the emitter's own repair would join one to the pearl.</summary>
        private static BallType[,,] CasketColours() => _casketColours ??= JoinLoneBalls(CASKET_GRID, CHEST_DEPTH,
            (x, z, i) => CasketPart(x, z, i) == 1,
            (x, z, i) => CasketPart(x, z, i) == 2 ? BallType.Type4 : Band((x / 2) + (z / 2), CASKET_SLATS));

        /// <summary>What a cell is: <c>0</c> nothing, <c>1</c> the box, <c>2</c> the pearl or its cord, <c>3</c> the button.
        /// <see cref="ChestPart"/>'s shape on a larger box.</summary>
        private static int CasketPart(int x, int z, int i)
        {
            Centred(x, z, i, CASKET_GRID, out float dx, out float dz);

            float r = MathF.Sqrt(dx * dx + dz * dz);
            float d = BelowGlass(i, CHEST_DEPTH);
            float dy = d - PEARL_DROP;

            if (r * r + dy * dy <= PEARL_RADIUS * PEARL_RADIUS) return 2;
            if (r <= CORD_HALF && d <= PEARL_DROP) return 2;

            float box = MathF.Max(MathF.Abs(dx), MathF.Abs(dz));
            if (box > CASKET_HALF) return 0;

            bool insideWalls = box <= CASKET_HALF - CHEST_WALL;
            if (insideWalls && i < CHEST_FLOOR && r <= CASKET_BUTTON) return 3;

            bool underLid = i >= CHEST_FLOOR && i < CHEST_DEPTH - CHEST_LID;
            return insideWalls && underLid ? 0 : 1;
        }
    }
}
