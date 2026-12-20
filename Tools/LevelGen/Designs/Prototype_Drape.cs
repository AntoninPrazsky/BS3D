using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Drape</b> (#1389), a prototype in no set: a hollow drum of three tiers hung by its whole top, a cloth one ball
    /// thick under it, and a pole that stands free inside the drum and pins the cloth's middle. The drum shot away from
    /// over it, the cloth folds down and hangs from the pole as a tent.
    /// </summary>
    internal static partial class Program
    {
        //THE OWNER'S PICTURE (2026-12-17, #1290, of the Big Top): "something hidden that starts to move once released,
        //as if something were covered with a cloth: the thing vanishes and the cloth sags".
        //
        //WHAT CAN SAG IN THIS LATTICE IS A SHEET ON ONE COURSE. A ball's neighbours on its own course are the four along
        //x and z, with no diagonal, so a flat sheet is a square mesh that shears and folds. A skin that runs across
        //courses is braced by the diagonal links between them and holds its shape (the Onion's emptied skins, #1290).
        //
        //THE FORM:
        //  - THE DRUM, a ring wall two balls thick (DRAPE_WALL_INNER to DRAPE_WALL_OUTER) from the glass down, in three
        //    tiers of DRAPE_TIER courses: eight blue and yellow blocks, eight red and white ones turned half a block
        //    against them (a brick bond), and four blue and yellow quarters against the glass.
        //  - THE POLE, a yellow column from the glass down the middle of the hollow with air all round it. Nothing of
        //    it shows until a block is gone, and one yellow ball then takes it whole.
        //  - THE CLOTH (DrapeCloth), the one course under both, in red and white squares of four: held up by the
        //    wall's lowest course all round and pinned at its middle by the pole's.
        //WHAT IT DOES (photographed in the Game, state by state): a block or two of the lowest tier gone, the cloth
        //under them is still held on three sides and by the pole and hardly moves, and the pole shows through the gap;
        //a run of three gone and its rim dips, or folds down as a flap where the pole was shot first; the whole tier
        //gone and it hangs from the pole as a tent, well under where it was drawn. Cut the pole and what hangs on it
        //falls.
        //
        //⚠ THE SPRING IS STIFF, WHERE THE CHAPTER'S ARE SOFT, AND THAT IS THE POINT. The sag is the mesh folding, not a
        //spring stretching, so nothing here needs a soft socket, and the owner's rule is that a link must look shut
        //(2026-12-02: under a twentieth of a ball). A socket opens with the inverse square of the frequency. Measured
        //with the two-tier form at 13 Hz, the chapter's stiffest: the cloth alone on the pole 0.039 of a ball, and the
        //lower ring hanging on the cloth and the pole once the tier over it was shot first 0.112, 96 sockets over a
        //twentieth. At 30 Hz the same two read 0.013 and 0.025.
        //
        //⚠ WHAT IS LEFT HANGS ON THE CLOTH'S PIN, so count it: the cloth is 84 balls and its pin is the sixteen cells
        //under the pole's foot. Whatever else can end up on the cloth (a ring whose tier above was shot first) hangs on
        //those too.
        //⚠ THE TOP TIER IS FOUR QUARTERS, NOT EIGHT BLOCKS: the last block of a tier holds everything under it, and one
        //eighth held the lower ring and the cloth by a few links (0.091 at 30 Hz with the pole gone, 0.053 as a quarter
        //in the two-tier form).
        //⚠ UPRIGHT BLOCKS, NOT SLANTED STRIPES. Twelve stripes turning half a stripe a course looked the part and no
        //stripe could be cut off from the glass, but a slanted member hangs from its top cells with its weight to one
        //side of them. At the builder's 15 Hz the last stripe left beside the pole stood 0.060 open at its top, and
        //with the pole gone and the cloth on it 0.189.
        //
        //MEASURED (the rest report at the level's own spring, BS3D_REST_STRETCH; the states are written by
        //Research/Level-Length/drape/variants.py): fifteen states of the drum, 617 balls. With the pole standing none
        //opens a socket by more than 0.045 (the two lower tiers hanging on the cloth and the pole). With the pole shot
        //first, the cloth on one lowest block 0.047; ⚠ and the two states a player can make on purpose, everything on
        //ONE block of the middle tier (0.088, 4 sockets over a twentieth) or on one quarter (0.103, 20 sockets, at the
        //glass, whose sockets keep the builder's spring), stand until the next shot at that block drops the lot.
        //PLAYED (LevelGen --playfile=, 16 deals): 42 groups. Under a 28 and a 31 shot entry with the glass every 6,
        //9 deals cleared in 26 shots (19 to 28), 6 were lost at the line and 1 ran out; under 36 shots and the glass
        //every 8, 13 cleared in 26 (22 to 29), 2 at the line, 1 out. A shot's aftermath took the lowest ball down by up
        //to 7.9 balls, eight such swings a deal: the line is where this level is lost. The sag gate at 31 shots and the
        //glass every 6: 0 of 5.

        private const byte DRAPE_GRID = 15;

        //The cloth's course and three tiers of DRAPE_TIER: even, so the field's depth less it keeps the level parity
        private const byte DRAPE_DEPTH = 10;

        //The drum's wall, between these radii (world units), the courses of a tier and the blocks of each tier from the
        //lowest up
        private const float DRAPE_WALL_INNER = 3.0f;
        private const float DRAPE_WALL_OUTER = 5.0f;
        private const int DRAPE_TIER = 3;
        private static readonly int[] DRAPE_BLOCKS = { 8, 8, 4 };

        //The pole's half-width (two cells across on an even course, three on an odd one), and the cloth's reach
        private const float DRAPE_POLE = 1.1f;
        private const float DRAPE_CLOTH = 5.7f;

        private static readonly BallType[] DRAPE_CLOTH_COLOURS = { BallType.Type1, BallType.Type4 };   //red, white
        private static readonly BallType[] DRAPE_DRUM_COLOURS = { BallType.Type3, BallType.Type7 };    //blue, yellow
        private const BallType DRAPE_POLE_COLOUR = BallType.Type7;                                      //yellow

        /// <summary>The cloth's square a cell is in, by its centred offsets: two cells a side, one square on the axis.</summary>
        private static (int X, int Z) DrapeSquare(float dx, float dz) =>
            ((int)MathF.Floor((dx + 1f) * HALF), (int)MathF.Floor((dz + 1f) * HALF));

        /// <summary>Whether a cell of the cloth's course is cloth: its whole square lies within the cloth's reach.</summary>
        private static bool DrapeCloth(float dx, float dz)
        {
            (int sx, int sz) = DrapeSquare(dx, dz);
            for (int a = 0; a < 2; a++)
                for (int b = 0; b < 2; b++)
                {
                    float x = sx * 2 - HALF + a, z = sz * 2 - HALF + b;
                    if (x * x + z * z > DRAPE_CLOTH * DRAPE_CLOTH) return false;
                }
            return true;
        }

        /// <summary>What a cell is: 0 nothing, 1 the pole, 2 the wall, 3 the cloth.</summary>
        private static int DrapePart(int x, int z, int i)
        {
            Centred(x, z, i, DRAPE_GRID, out float dx, out float dz);
            if (i == 0) return DrapeCloth(dx, dz) ? 3 : 0;
            if (MathF.Max(MathF.Abs(dx), MathF.Abs(dz)) <= DRAPE_POLE) return 1;
            float r2 = dx * dx + dz * dz;
            return r2 >= DRAPE_WALL_INNER * DRAPE_WALL_INNER && r2 <= DRAPE_WALL_OUTER * DRAPE_WALL_OUTER ? 2 : 0;
        }

        private static BallType DrapeColour(int x, int z, int i)
        {
            Centred(x, z, i, DRAPE_GRID, out float dx, out float dz);
            switch (DrapePart(x, z, i))
            {
                case 1:
                    return DRAPE_POLE_COLOUR;
                case 3:
                    (int sx, int sz) = DrapeSquare(dx, dz);
                    return DRAPE_CLOTH_COLOURS[((sx + sz) % 2 + 2) % 2];
                default:
                    //Tier 0 is the lowest. The middle tier is turned half a block against the two it lies between, and
                    //wears the cloth's colours, which it does not touch
                    int tier = (i - 1) / DRAPE_TIER;
                    int blocks = DRAPE_BLOCKS[tier];
                    float turns = (MathF.Atan2(dz, dx) + MathF.PI) / MathF.Tau + (tier == 1 ? HALF / blocks : 0f);
                    int block = (int)MathF.Floor(turns * blocks) % blocks;
                    return (tier == 1 ? DRAPE_CLOTH_COLOURS : DRAPE_DRUM_COLOURS)[block % 2];
            }
        }

        private static Design Drape() => new()
        {
            File = "Drape.json",
            Name = "Drape",
            Grid = DRAPE_GRID,
            Depth = DRAPE_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 30f, Damping = 0.6f },

            //The play probe's median of 26 and three, the glass every budget over five (the rule of 2026-12-06)
            Shots = 29,
            CeilingStep = 6,
            OccupiedBlock = (x, z, i, depth) => DrapePart(x, z, i) != 0,
            BlockColour = DrapeColour,
        };
    }
}
