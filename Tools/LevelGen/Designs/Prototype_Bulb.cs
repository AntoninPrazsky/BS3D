using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Bulb</b> (#1278), a prototype in no set while the owner plays it in Onion's place: half of Onion's bulb, cut
    /// across and hung by its cut face, its three layers wound into ten spiral staves, the outer two in two colours by
    /// turns.
    /// </summary>
    internal static partial class Program
    {
        //ONION AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-17): 959 balls, 15 groups, four colours, cleared in 13
        //shots (10 to 15) of 48, the line never nearer than 5.2. A whole sphere hangs from its top pole: 16 cells on the
        //glass carry 959 balls, 60 each.
        //WHAT IS KEPT: Onion's layers and the swing between them (OnionShell): a green heart, a bulk and a skin, ringed by
        //each course's own radius, the boundary swinging round the axis so the bulk breaks the skin at each stave's middle
        //and the skin reaches the heart at its ends. It still opens the chapter on the peel.
        //WHAT IS NEW:
        //  - HALF A BULB, CUT ACROSS AND HUNG BY THE CUT: the sphere it is cut from is centred on the glass course, so the
        //    widest course is on the glass and the bulb rounds off under it. 149 cells carry 1,113 balls, 7.5 each, and every
        //    stave reaches the glass across the cut. The heart shows at the bottom pole, so a green first ball has
        //    somewhere to go.
        //  - TEN STAVES WOUND INTO A SPIRAL (BULB_TWIST, radians a world unit down), where Onion had six straight ones, each
        //    stave's bulk and skin in a pair of colours, cyan and yellow or magenta and blue, by turns.
        //THE ROUND THAT FAILED: the whole sphere on ten or twelve staves. Most staves never reach its 16-cell top course,
        //hang on their neighbours and tear: twisted, 3 to 7 deals of 16 were lost at the line; straight, safe but 19 shots.
        //Twelve staves on the half bulb: 54 groups, 43 shots, 6 of 16 deals lost.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 1,113 balls, 41 groups, five colours. At 38 shots and the glass every 8
        //(the probe's median and three; the budget over five): 15 of 16 cleared in 35 (30 to 38), one lost at the line,
        //0.8 rounds a deal rescued there, 0 % of the rounds with nowhere to go. Sag 0 of 5.

        //The half bulb's radius, the sphere it is cut from centred on the glass course
        private const float BULB_RADIUS = 7f;
        private const int BULB_DEPTH = 10;

        //How many staves round the bulb, and how far the spiral turns them per world unit down
        private const int BULB_STAVES = 10;
        private const float BULB_TWIST = 0.12f;

        private static Design Bulb() => new()
        {
            File = "Bulb.json",
            Name = "Bulb",
            Grid = 17,
            Depth = BULB_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 38,
            CeilingStep = 8,
            Occupied = (r, ang, i, depth) => r * r + BulbDown(i, depth) * BulbDown(i, depth) <= BULB_RADIUS * BULB_RADIUS,
            Colour = BulbShell,
        };

        /// <summary>
        /// Onion's layers (see <see cref="OnionShell"/>), with its swing between them, on ten staves wound into a spiral: the
        /// angle each is read at turns with the depth under the glass.
        /// </summary>
        private static BallType BulbShell(float r, float ang, int i, int depth)
        {
            float dy = BulbDown(i, depth);
            float capRadius = MathF.Sqrt(MathF.Max(0f, BULB_RADIUS * BULB_RADIUS - dy * dy));
            float shell = capRadius > 0f ? r / capRadius * ONION_RADIUS : 0f;

            float turned = ang + BULB_TWIST * dy;
            float swing = MathF.Cos(BULB_STAVES * turned);
            float heart = ONION_HEART + ONION_SWING_HEART * swing;
            float bulk = ONION_BULK + ONION_SWING * swing;

            if (shell <= ONION_RADIUS * heart) return BallType.Type2;   //green heart

            //Which stave a cell is in: a stave runs from one trough of the swing to the next, so its bulk breaks the skin
            //at its middle and its skin reaches the core at its ends
            float turns = (turned + MathF.PI) / MathF.Tau + 0.5f / BULB_STAVES;
            int stave = ((int)MathF.Floor(turns * BULB_STAVES) % BULB_STAVES + BULB_STAVES) % BULB_STAVES;
            bool odd = (stave & 1) == 1;

            //A stave's bulk and skin are cyan and yellow, or magenta and blue, so no two colours that meet are near in
            //brightness on the gem (cyan beside blue would be)
            if (shell <= ONION_RADIUS * bulk) return odd ? BallType.Type5 : BallType.Type6;   //cyan / magenta bulk
            return odd ? BallType.Type7 : BallType.Type3;                                  //yellow / blue skin
        }

        /// <summary>How far a course hangs under the glass course, in world units.</summary>
        private static float BulbDown(int i, int depth) => (depth - 1 - i) * INV_SQRT_TWO;
    }
}
