using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Cask</b> (#1278), a prototype in no set while the owner plays it in Spring's place: Spring's barrel and the
    /// weight on its two coils kept cell for cell, the barrel cut into staves under three hoops, and four small springs
    /// hung at the corners that show what the barrel holds.
    /// </summary>
    internal static partial class Program
    {
        //SPRING AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-14): 982 balls in 10 groups and six colours, cleared in 11
        //shots (9 to 23, a lottery), 20 % of the rounds with nowhere to send the ball. Its barrel is six sectors in three
        //colours, so a few shots open it, and the weight and its two coils are three colours dealt from the first round with
        //nowhere to go.
        //WHAT IS KEPT: the barrel's shape and what hangs in it (SpringPart's figures, centred on a wider field): the weight
        //on two coils from the glass. ⚠ Spring winds them against each other and they cross once, and the crossing course
        //can only be one coil's: the first's took it and cut the second in two (its top 15 balls a group of their own), so
        //a shot on the first dropped the weight AND the second's lower half. Here they are wound the same way, half a turn
        //apart (CaskCore), and never touch: a coil cut leaves the weight swinging on the other.
        //WHAT IS NEW:
        //  - THE BARREL IS STAVED AND HOOPED: twelve staves, blue and green by turns, each running from the glass to the
        //    bottom rim (each one group), and three white hoops round the outer course. A stave is carried through each
        //    hoop by its inner cells, so a hoop shot away takes an arc off and drops nothing; the staves are what hold the
        //    barrel up, and opening it is a stave at a time. A hoop one course tall is a ring one cell thick, which the
        //    square lattice breaks wherever it runs diagonally (same-level neighbours touch only along x and z), so each
        //    hoop is four to eight white arcs: 20 of the level's groups, each a shot that takes part of a ring. ⚠ Two
        //    courses tall, a hoop is one group, but the staves then hang on their thin inner course alone over two
        //    courses, and an eaten barrel sagged under the line (sag 1 of 5, and 3 of 16 deals lost in play).
        //  - FOUR SMALL SPRINGS hang at the corners, Spring's own idea outside it: a white weight of eight on two strands, a
        //    blue one and a green one, from the glass. Cut one strand and the weight swings on the other; cut the weight's
        //    colour and the strands hang empty. They wear the barrel's colours, never the payoff's (a reveal's sealed colours
        //    must have nowhere to go outside, LevelGates.RevealFaults), and they stand two cells and more off the barrel, so
        //    they swing. ⚠ A quarter turn of the lattice is (x, z) -> (18 - z, x) on odd courses only (19 - z on even ones),
        //    so the corner at 15-16 stood one cell nearer: its weight was 1.4 from a hoop, and one white shot landed between
        //    them welded the hoop and the weight into one group. That corner stands a cell further out (16-17).
        //  - The palette is five colours: blue, green and white outside, orange and magenta inside. The sealed colours are
        //    two (Plumb's lesson: three sealed colours of six had nowhere to go in 11 % of the rounds). Each coil wears one
        //    and the weight is split between them, its half on the first coil's side orange and the rest magenta, so a
        //    coil and its half of the weight are one group and cutting one coil is still a move.
        //MEASURED (LevelGen, 16 deals, 2026-12-15): 1,067 balls, 46 groups. No budget: 37 shots (30 to 62), nowhere 9 %,
        //hidden 1 %, flagged LOTTERY by one long deal. At 40 shots and the glass every 8 (the probe's median and three, the
        //owner's rule): all 16 deals cleared in 35 (28 to 38), nowhere 6 %; the line never nearer than 1.8. Sag 0 of 5.
        private const byte CASK_GRID = 19;

        //The staves round the barrel (in fours: the lattice is four-fold about the axis), the lowest course of each hoop and
        //how many courses tall a hoop is
        private const int CASK_STAVES = 12;
        private static readonly int[] CASK_HOOPS = { 2, 6, 10 };
        private const int CASK_HOOP_COURSES = 1;

        //The small springs: the courses of strand under the glass, then the weight's courses under them
        private const int CASK_STRAND = 6;
        private const int CASK_WEIGHT = 2;

        //Each corner's two strands (the blue first) and the 2x2 plan of its weight, one corner drawn and turned a quarter
        //at a time by (x, z) -> (18 - z, x), the third set a cell further out (see the note above)
        private static readonly (int Ax, int Az, int Bx, int Bz, int Wx, int Wz)[] CASK_SPRINGS =
        {
            (3, 2, 2, 3, 2, 2),
            (16, 3, 15, 2, 15, 2),
            (16, 17, 17, 16, 16, 16),
            (2, 15, 3, 16, 2, 15),
        };

        private static Design Cask() => new()
        {
            File = "Cask.json",
            Name = "Cask",
            Grid = CASK_GRID,
            Depth = SPRING_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 40,
            CeilingStep = 8,
            Payoff = (x, z, r, ang, i, depth) => CaskCore(r, ang, i, depth) >= 2,   //the weight and its two coils
            OccupiedBlock = (x, z, i, depth) => CaskPart(x, z, i, depth) != 0,
            BlockColour = CaskColour,
        };

        /// <summary>
        /// The cell's round radius and angle about the field's axis, as the emitter hands them to a polar design: odd
        /// courses stand half a cell over, and the field's offset is even, so a course's parity is its field level's.
        /// </summary>
        private static (float R, float Ang) CaskPolar(int x, int z, int i)
        {
            float shift = i % 2 == 1 ? 0.5f : 0f;
            float axis = CASK_GRID * 0.5f;
            float dx = x + shift - axis;
            float dz = z + shift - axis;

            return (MathF.Sqrt(dx * dx + dz * dz), MathF.Atan2(dz, dx));
        }

        /// <summary>
        /// Spring's barrel, weight and coils (<see cref="SpringPart"/>'s parts and figures), but with the two coils wound the
        /// same way half a turn apart, so that they never cross (see the design's note).
        /// </summary>
        private static int CaskCore(float r, float ang, int i, int depth)
        {
            if (i >= SPRING_WEIGHT_LOW && i <= SPRING_WEIGHT_HIGH && r <= SPRING_WEIGHT) return 2;

            if (i >= SPRING_COIL_FROM)
            {
                float turn = (i - SPRING_COIL_FROM) * SPRING_TURN * MathF.Tau;

                if (LateralDistanceSquared(r, ang, SPRING_ORBIT, MathF.PI * 0.5f + turn)
                    <= SPRING_COIL * SPRING_COIL) return 3;

                if (LateralDistanceSquared(r, ang, SPRING_ORBIT, MathF.PI * 1.5f + turn)
                    <= SPRING_COIL * SPRING_COIL) return 4;
            }

            float outer = SpringRadius(i, depth);

            return r <= outer && r > outer - SPRING_SHELL ? 1 : 0;
        }

        /// <summary>
        /// 0 air, 1 a stave, 2 the weight, 3 the first coil, 4 the second (<see cref="CaskCore"/>'s own), 5 a hoop, 6 a small spring's
        /// blue strand, 7 its green strand, 8 its weight.
        /// </summary>
        private static int CaskPart(int x, int z, int i, int depth)
        {
            (float r, float ang) = CaskPolar(x, z, i);
            int part = CaskCore(r, ang, i, depth);

            if (part == 1)
                return r > SpringRadius(i, depth) - SPRING_SHELL * 0.5f && IsCaskHoop(i) ? 5 : 1;

            if (part != 0) return part;

            int k = depth - 1 - i;   //courses down from the glass

            foreach ((int ax, int az, int bx, int bz, int wx, int wz) in CASK_SPRINGS)
            {
                if (k < CASK_STRAND)
                {
                    if (x == ax && z == az) return 6;
                    if (x == bx && z == bz) return 7;
                }
                else if (k < CASK_STRAND + CASK_WEIGHT && x >= wx && x <= wx + 1 && z >= wz && z <= wz + 1) return 8;
            }

            return 0;
        }

        private static bool IsCaskHoop(int i)
        {
            foreach (int low in CASK_HOOPS)
                if (i >= low && i < low + CASK_HOOP_COURSES) return true;

            return false;
        }

        private static BallType CaskColour(int x, int z, int i)
        {
            int depth = SPRING_DEPTH;
            (float r, float ang) = CaskPolar(x, z, i);

            switch (CaskPart(x, z, i, depth))
            {
                case 2: return MathF.Sin(ang) >= 0 ? BallType.Type9 : BallType.Type6;   //the weight: orange on the first coil's side
                case 3: return BallType.Type9;    //orange, the first coil
                case 4: return BallType.Type6;    //magenta, the second
                case 5: return BallType.Type4;    //white, a hoop
                case 6: return BallType.Type3;    //blue, a small spring's first strand
                case 7: return BallType.Type2;    //green, its second
                case 8: return BallType.Type4;    //white, its weight
            }

            return SectorIndex(ang, 0f, CASK_STAVES) % 2 == 0 ? BallType.Type3 : BallType.Type2;   //blue / green staves
        }
    }
}
