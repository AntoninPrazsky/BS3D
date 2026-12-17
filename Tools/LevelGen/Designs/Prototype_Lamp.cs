using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Lamp</b> (#1278), a prototype in no set while the owner plays it in Lantern's place: Lantern's drum plugged at both
    /// ends round a hidden bore, the wall cut into staves from the glass, each a skin and a bulk, with glass windows low on
    /// the skin.
    /// </summary>
    internal static partial class Program
    {
        //LANTERN AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-17): 454 balls in 34 groups and five colours, cleared in 32
        //shots (27 to 43) of 58, 3 of 16 deals lost at the line and 11 % of the rounds with nowhere to send the ball. Its wall
        //is panes, six wedges rolled by the course, and a pane does not reach the glass: an eaten wall hangs in ropes that
        //swing 7 world units down.
        //WHAT IS KEPT: the drum plugged at both ends round a hidden bore (Lantern's Occupied, on a larger drum), the plugs
        //diced in two colours of their own, so the top plug is reached up the bore once the bottom one is gone.
        //WHAT IS NEW:
        //  - TWELVE STAVES from the glass, each a skin and a bulk, yellow over red and cyan over blue by turns: every
        //    group of the wall hangs from the glass.
        //  - THE PLUGS IN GREEN AND MAGENTA, which the wall does not wear: Lantern's blue plugs welded the blue staves
        //    together through them (25 groups where 24 staves and the plugs should be 34).
        //  - GLASS WINDOWS low on the skin, two in the middle of each stave (courses 0 and 2; the shifted courses between have
        //    no cell that near the middle): the door any colour opens.
        //  ⚠ EIGHT STAVES were 19 groups, and three skin and bulk pairs on twelve 27 (with the blue plugs).
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 714 balls (24 of them glass), 34 groups, six colours. At 58 shots and
        //the glass every 7, all 16 cleared in 38 (32 to 44), nowhere 2 %. At 41 (the probe's median 38 and three) and every
        //8: all 16 cleared in 38 (33 to 41), nowhere 1 %, none lost at the line, the swing at most 4.2 world units (Lantern's
        //7.1 at its own budget). The margin is thin at the entry: in the worst deal the lowest ball reached the line, and
        //0.9 shots a deal brought it within 1.0. Sag 0 of 5 with the glass at rest, the line never nearer than 2.9.
        //The drum: its grid, its outer and bore radii, the radius the skin starts at, and its courses (the plugs are
        //Lantern's LANTERN_CAP)
        private const byte LAMP_GRID = 15;
        private const float LAMP_OUTER = 5.3f;
        private const float LAMP_BORE = 3.0f;
        private const float LAMP_SKIN = 4.3f;
        private const byte LAMP_DEPTH = 10;

        //The staves, and their skin and bulk colours by turns
        private const int LAMP_STAVES = 12;
        private static readonly BallType[] LAMP_SKINS = { BallType.Type7, BallType.Type5 };   //yellow, cyan
        private static readonly BallType[] LAMP_BULKS = { BallType.Type1, BallType.Type3 };   //red, blue

        //The windows: how near a stave's middle (a fraction of the stave) and up to which course
        private const float LAMP_WINDOW_HALF = 0.12f;
        private const int LAMP_WINDOW_HIGH = 3;

        private static Design Lamp() => new()
        {
            File = "Lamp.json",
            Name = "Lamp",
            Grid = LAMP_GRID,
            Depth = LAMP_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 41,
            CeilingStep = 8,
            Occupied = (r, ang, i, depth) => r <= LAMP_OUTER && (r >= LAMP_BORE || i < LANTERN_CAP || i >= depth - LANTERN_CAP),
            Kind = (r, ang, i, depth) => LampWindow(r, ang, i) ? BallKind.Transparent : BallKind.Normal,
            Colour = LampColour,
        };

        /// <summary>Whether a wall cell is glass: on the skin, low, and near the middle of its stave.</summary>
        private static bool LampWindow(float r, float ang, int i)
        {
            if (r < LAMP_SKIN || i > LAMP_WINDOW_HIGH) return false;
            float turns = (ang / MathF.Tau) + 0.5f;
            float along = turns * LAMP_STAVES - MathF.Floor(turns * LAMP_STAVES);   //0..1 across the stave
            return MathF.Abs(along - 0.5f) <= LAMP_WINDOW_HALF;
        }

        /// <summary>The wall by its stave and its layer; the plugs diced in green and magenta, which the wall does not wear.</summary>
        private static BallType LampColour(float r, float ang, int i, int depth)
        {
            if (r < LAMP_BORE) return BandPolar(r, ang, i / 2, new[] { BallType.Type2, BallType.Type6 });

            int stave = SectorIndex(ang, 0f, LAMP_STAVES);
            return r >= LAMP_SKIN ? Band(stave, LAMP_SKINS) : Band(stave, LAMP_BULKS);
        }
    }
}
