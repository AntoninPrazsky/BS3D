using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Brilliant</b> (#1278), a prototype in no set while the owner plays it in Spark's place: Spark's crystal and its
    /// star kept cell for cell, cut as a gem, among four small crystals.
    /// </summary>
    internal static partial class Program
    {
        //SPARK AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-14): 390 balls in 7 groups and five colours, cleared in 9
        //shots (6 to 13, a lottery), 18 % of the rounds with nowhere to send the ball. Its shell is four facets in two
        //colours, so four shots open it, and the star's yellow and the threads' orange are dealt from the first round with
        //nowhere to go until it is open.
        //
        //WHAT IS KEPT: the crystal and the star, cell for cell (SparkPart, two cells further in on a wider field), so the
        //reveal is the one the chapter has: a cold stone, and the only warm thing in it sealed inside on two threads.
        //
        //WHAT IS NEW:
        //  - THE CRYSTAL IS CUT AS A GEM. Its widest two courses are a white GIRDLE, the courses over it a CROWN of eight
        //    facets and the courses under it a PAVILION of eight, cyan and magenta by turns, the pavilion's turned a facet
        //    from the crown's, and the solid point white. Eight facets because the lattice is four-fold and a facet of the
        //    diamond is a quadrant: each is cut in two at its middle. The girdle keeps the crown's and the pavilion's like
        //    colours apart, and a shot that takes it drops the pavilion and the point: the gem's one big release.
        //  - FOUR SMALL CRYSTALS hang at the field's corners, where the diamond leaves the most air: a white thread from the
        //    glass and the lattice's octahedron of three balls an edge (1, 4, 9, 4, 1), cyan above, a waist of eight glass
        //    round its middle ball, magenta below: Coronet's crystal in the gem's own colours, a cluster of one kind of
        //    thing. Two hang long and two short, by diagonal. The glass is the chapter's: the player has met it in the
        //    Aurora, and a landing beside a waist colours it.
        //    ⚠ They cannot wear the star's yellow and orange, which would give the sealed colours somewhere to go: the
        //    chapter's gate refuses a payoff colour anywhere in the body (LevelGates.RevealFaults, "NOT A REVEAL").
        //  - The palette is five colours: cyan and magenta (the cavern's own crystals), white (its calcite), yellow and
        //    orange (the star). Silver, the shipped point's, is gone: it reads as dull grey in the dark.
        private const byte BRILLIANT_GRID = 19;

        //How far the shipped crystal stands in on the wider field: SparkPart is asked at (x - SHIFT, z - SHIFT)
        private const int BRILLIANT_SHIFT = 2;

        //The gem's courses: the girdle is the diamond's two widest, the point SparkPart's solid tip
        private const int BRILLIANT_GIRDLE_LOW = 5;
        private const int BRILLIANT_GIRDLE_HIGH = 6;

        //The small crystals, by the plan cell their thread hangs from, and how many courses of thread above the octahedron.
        //A crystal's top course has to be a shifted one (an odd level: the field's offset is 6 and the top course 11), so
        //the thread is two or four courses long.
        private static readonly (int X, int Z, int Thread)[] BRILLIANT_PENDANTS =
            { (3, 3, 4), (15, 15, 4), (15, 3, 2), (3, 15, 2) };

        private static Design Brilliant() => new()
        {
            File = "Brilliant.json",
            Name = "Brilliant",
            Grid = BRILLIANT_GRID,
            Depth = SPARK_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 28,
            CeilingStep = 7,
            Payoff = (x, z, r, ang, i, depth) => BrilliantPart(x, z, i) is 2 or 3,   //the star and its threads, as Spark's
            OccupiedBlock = (x, z, i, depth) => BrilliantPart(x, z, i) != 0,
            BlockColour = BrilliantColour,
            BlockKind = (x, z, i, depth) => BrilliantPart(x, z, i) == 6 ? BallKind.Transparent : BallKind.Normal,
        };

        /// <summary>
        /// 0 air, 1 the gem's shell, 2 the star, 3 a thread of the star (SparkPart's own), 4 a small crystal's thread, 5 its
        /// upper half, 6 its waist of glass, 7 its lower half.
        /// </summary>
        private static int BrilliantPart(int x, int z, int i)
        {
            int core = SparkPart(x - BRILLIANT_SHIFT, z - BRILLIANT_SHIFT, i);
            if (core == 1 && TouchesTheStar(x, z, i)) return 0;
            if (core != 0) return core;

            int k = SPARK_DEPTH - 1 - i;   //courses down from the glass; k even is a shifted course

            foreach ((int px, int pz, int thread) in BRILLIANT_PENDANTS)
            {
                bool axis = x == px && z == pz;
                bool four = x >= px && x <= px + 1 && z >= pz && z <= pz + 1;
                bool nine = Math.Abs(x - px) <= 1 && Math.Abs(z - pz) <= 1;

                if (k < thread)
                {
                    if (axis) return 4;
                    continue;
                }

                int part = (k - thread) switch
                {
                    0 => axis ? 5 : 0,
                    1 => four ? 5 : 0,
                    2 => axis ? 5 : nine ? 6 : 0,
                    3 => four ? 7 : 0,
                    4 => axis ? 7 : 0,
                    _ => 0,
                };
                if (part != 0) return part;
            }

            return 0;
        }

        /// <summary>
        /// Whether a cell has a lattice neighbour on the star or its threads. ⚠ SparkPart measures its daylight in index
        /// units, where a neighbour on the next level is up to a cell off in both x and z, so its shell touched the star at
        /// the arms, the spike and the girdle: with the crown shot away, the girdle and the pavilion hung on the star's two
        /// one-ball threads. The gem leaves such a cell empty, inside the shell, so the star is still sealed.
        /// </summary>
        private static bool TouchesTheStar(int x, int z, int i)
        {
            bool Star(int cx, int cz, int ci) =>
                ci >= 0 && ci < SPARK_DEPTH && SparkPart(cx - BRILLIANT_SHIFT, cz - BRILLIANT_SHIFT, ci) >= 2;

            if (Star(x - 1, z, i) || Star(x + 1, z, i) || Star(x, z - 1, i) || Star(x, z + 1, i)) return true;

            //The field's offset is even, so a course's parity is its level's: an odd level stands half a cell on, and
            //its neighbours on the levels either side are the cell and the one on in x and z; an even level's the cell
            //and the one before
            int lo = i % 2 != 0 ? 0 : -1;
            for (int dx = lo; dx <= lo + 1; dx++)
                for (int dz = lo; dz <= lo + 1; dz++)
                    if (Star(x + dx, z + dz, i - 1) || Star(x + dx, z + dz, i + 1)) return true;

            return false;
        }

        private static BallType BrilliantColour(int x, int z, int i)
        {
            switch (BrilliantPart(x, z, i))
            {
                case 2: return BallType.Type7;          //yellow: the star
                case 3: return BallType.Type9;          //orange: the star's threads
                case 4: return BallType.Type4;          //white: a small crystal's thread
                case 5: return BallType.Type5;          //cyan: its upper half
                case 7: return BallType.Type6;          //magenta: its lower half
                case 6: return BallType.Type5;          //glass: unread
            }

            //The gem: the point and the girdle white, the facets cyan and magenta by turns
            if (i <= SPARK_SOLID_TO || (i >= BRILLIANT_GIRDLE_LOW && i <= BRILLIANT_GIRDLE_HIGH)) return BallType.Type4;

            float dx = x - BRILLIANT_SHIFT - SPARK_AXIS;
            float dz = z - BRILLIANT_SHIFT - SPARK_AXIS;
            int facet = SectorIndex(MathF.Atan2(dz, dx), 0.01f, 8);
            bool crown = i > BRILLIANT_GIRDLE_HIGH;

            return (facet % 2 == 0) == crown ? BallType.Type5 : BallType.Type6;   //cyan, magenta
        }
    }
}
