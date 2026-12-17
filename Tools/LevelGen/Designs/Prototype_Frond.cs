using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Frond</b> (#1278), a prototype in no set while the owner plays it in Fossil's place: Fossil's fern sealed in a
    /// larger stone hung by its widest section, the stone in twenty staves of a bulk and a skin, glazed with narrow glass
    /// windows any colour opens.
    /// </summary>
    internal static partial class Program
    {
        //FOSSIL AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-17): 562 balls, 16 groups, four colours, cleared in 16 shots
        //(13 to 22) of 36, one deal lost at the line, 9 % of the rounds with nowhere to send the ball (the frond's green,
        //sealed and dealt from the first round). Its stone is an ellipsoid on a 29-cell crown, coloured in 3x3x3 bands that
        //percolate into fifteen groups of 51 to 80.
        //WHAT IS KEPT: the fern (FERN, FOSSIL_SLAB, FOSSIL_BURY), a picture of 107 balls sealed in the stone on its own stem
        //from the glass, so it hangs when the stone has gone.
        //WHAT IS NEW:
        //  - THE STONE HANGS BY ITS WIDEST SECTION and narrows under it (a radius of FROND_RADIUS at the glass, closing towards
        //    FROND_DROP), on 97 cells of the glass, 10.1 balls each.
        //  - TWENTY STRAIGHT STAVES, each a bulk (blue and black by turns) and a skin over it (brown and white by turns), so
        //    every group reaches the glass and a shot takes one and leaves the rest their hold.
        //  - GLASS WINDOWS on the skin, one cell wide on the axes and the diagonals, from FROND_WINDOW_LOW to FROND_WINDOW_HIGH:
        //    the door any colour opens (Kernel's button, Plumb's windows), so the frond's green has somewhere to go.
        //  ⚠ A STONE IN SMALL BLOCKS TEARS INTO ROPES. Drawn first as Fossil's ellipsoid in 2x2x2 blocks of four colours on a
        //    hash (37 groups), it hung 954 balls on 49 cells, and an eaten stone left limbs that hinged down 12 world units:
        //    2 of 16 deals lost at the line at 33 shots and the glass every 7, sag 1 of 5. Hung by its widest section and
        //    still in blocks, 4 of 16 were lost. Staves that reach the glass took the losses to 0 and the swing to 5.
        //  ⚠ A TWIST WELDS STAVES OF ONE COLOUR: 0.12 radians a unit turned each stave across its neighbour over the stone's
        //    depth, and the staves two apart, one colour, joined (14 staves gave 28 groups, 18 gave 27); straight, 20 give 33.
        //  ⚠ THE EMITTER'S REPAIR GREENS A LONE STONE BALL BESIDE THE FROND: it joins a lone ball to its largest neighbouring
        //    group, which there is the frond, and the reveal gate refused the stone (a payoff colour in the body).
        //    FrondColours joins the stone's lone balls to the stone first.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 982 balls (56 of them glass), 33 groups, five colours. At 45 shots and the
        //glass every 9, all 16 cleared in 36 (32 to 38), nowhere 0 %, the line never crossed. At 40 and every 8 (the probe's
        //median 37 and three; the budget over five): 14 of 16 cleared in 37 (33 to 40), one lost at the line, one out of
        //shots, nowhere 2 %. Sag 0 of 5.

        //The stone: its grid, its radius at the glass and the depth (world units) at which its rim would close
        private const byte FROND_GRID = 17;
        private const float FROND_RADIUS = 5.6f;
        private const float FROND_DROP = 11.5f;

        //The stone's staves: how many round it, and how far out the bulk gives way to the skin (a share of the rim at that
        //depth)
        private const int FROND_STAVES = 20;
        private const float FROND_BULK = 0.62f;

        //The windows: glass on the stone's skin, on the axes and the diagonals, from FROND_WINDOW_LOW to
        //FROND_WINDOW_HIGH (layout courses, the glass course being FOSSIL_DEPTH - 1)
        private const int FROND_WINDOW_LOW = 2;
        private const int FROND_WINDOW_HIGH = 8;

        private static Design Frond() => new()
        {
            File = "Frond.json",
            Name = "Frond",
            Grid = FROND_GRID,
            Depth = FOSSIL_DEPTH,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 40,
            CeilingStep = 8,
            Payoff = (x, z, r, ang, i, depth) => FrondFern(x, z, i),   //the frond
            OccupiedBlock = (x, z, i, depth) => FrondRim(x, z, i) >= 0f,
            BlockKind = (x, z, i, depth) => FrondWindow(x, z, i) ? BallKind.Transparent : BallKind.Normal,
            BlockColour = (x, z, i) => FrondColours()[x, z, i],
        };

        /// <summary>The stone's radius on a course: <see cref="FROND_RADIUS"/> at the glass, closing towards
        /// <see cref="FROND_DROP"/>.</summary>
        private static float FrondRimAt(int i)
        {
            float t = BelowGlass(i, FOSSIL_DEPTH) / FROND_DROP;
            return t >= 1f ? 0f : FROND_RADIUS * MathF.Sqrt(1f - t * t);
        }

        /// <summary>How far inside the stone's rim a cell is, negative outside it.</summary>
        private static float FrondRim(int x, int z, int i)
        {
            Centred(x, z, i, FROND_GRID, out float dx, out float dz);
            return FrondRimAt(i) - MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Fossil's frond (<see cref="FERN"/>) in the larger stone, held <see cref="FOSSIL_BURY"/> inside its rim.</summary>
        private static bool FrondFern(int x, int z, int i)
        {
            Centred(x, z, i, FROND_GRID, out _, out float dz);
            if (MathF.Abs(dz) > FOSSIL_SLAB || FrondRim(x, z, i) < FOSSIL_BURY) return false;

            int column = x - (FROND_GRID - FERN[0].Length) / 2;
            return PixelAt(FERN, column, FOSSIL_DEPTH - 1 - i) == '#';
        }

        /// <summary>A glass window: a cell of the skin on an axis or a diagonal, between the window courses.</summary>
        private static bool FrondWindow(int x, int z, int i)
        {
            if (i < FROND_WINDOW_LOW || i > FROND_WINDOW_HIGH) return false;
            if (FrondRim(x, z, i) < 0f) return false;
            //On the skin, where a shot can land beside it, and never touching the frond, which a pane would unseal
            if (!FrondNeighbour(x, z, i, (nx, nz, ni) => FrondRim(nx, nz, ni) < 0f)) return false;
            if (FrondNeighbour(x, z, i, FrondFern)) return false;

            Centred(x, z, i, FROND_GRID, out float dx, out float dz);
            float ax = MathF.Abs(dx), az = MathF.Abs(dz);
            return ax <= 0.5f || az <= 0.5f || MathF.Abs(ax - az) <= 0.5f;
        }

        /// <summary>
        /// Whether any lattice neighbour of a cell passes <paramref name="test"/>: its four on its own course, and the two
        /// pairs on the courses above and below (<c>{0,+1}²</c> from a shifted course, <c>{-1,0}²</c> from an unshifted one).
        /// </summary>
        private static bool FrondNeighbour(int x, int z, int i, Func<int, int, int, bool> test)
        {
            if (test(x + 1, z, i) || test(x - 1, z, i) || test(x, z + 1, i) || test(x, z - 1, i)) return true;

            int o = i % 2 == 1 ? 0 : -1;
            for (int di = -1; di <= 1; di += 2)
                for (int ox = o; ox <= o + 1; ox++)
                    for (int oz = o; oz <= o + 1; oz++)
                        if (test(x + ox, z + oz, i + di)) return true;
            return false;
        }

        private static BallType[,,] _frondColours;

        /// <summary>
        /// The stone's colours with its lone balls joined to the stone beside them. The emitter's own repair joins a lone ball
        /// to its largest neighbouring group, and beside the frond that is the frond: a stone ball in the payoff's colour,
        /// which unseals it. So a stone ball in a group of fewer than <see cref="LevelGates.MIN_GROUP"/> takes the colour of
        /// the stone beside it that leaves it in the largest stone group, here, before the emitter sees it.
        /// </summary>
        private static BallType[,,] FrondColours()
        {
            if (_frondColours != null) return _frondColours;

            BallType[,,] c = new BallType[FROND_GRID, FROND_GRID, FOSSIL_DEPTH];
            for (int x = 0; x < FROND_GRID; x++)
                for (int z = 0; z < FROND_GRID; z++)
                    for (int i = 0; i < FOSSIL_DEPTH; i++)
                        c[x, z, i] = FrondColour(x, z, i);

            bool Stone(int x, int z, int i) =>
                x >= 0 && z >= 0 && i >= 0 && x < FROND_GRID && z < FROND_GRID && i < FOSSIL_DEPTH
                && FrondRim(x, z, i) >= 0f && !FrondWindow(x, z, i) && !FrondFern(x, z, i);

            int Group(int x0, int z0, int i0)
            {
                BallType colour = c[x0, z0, i0];
                HashSet<(int, int, int)> seen = new() { (x0, z0, i0) };
                Stack<(int, int, int)> open = new();
                open.Push((x0, z0, i0));
                while (open.Count > 0)
                {
                    (int x, int z, int i) = open.Pop();
                    FrondNeighbour(x, z, i, (nx, nz, ni) =>
                    {
                        if (Stone(nx, nz, ni) && c[nx, nz, ni] == colour && seen.Add((nx, nz, ni))) open.Push((nx, nz, ni));
                        return false;
                    });
                }
                return seen.Count;
            }

            for (int pass = 0; pass < 8; pass++)
            {
                int changed = 0;
                for (int x = 0; x < FROND_GRID; x++)
                    for (int z = 0; z < FROND_GRID; z++)
                        for (int i = 0; i < FOSSIL_DEPTH; i++)
                        {
                            if (!Stone(x, z, i) || Group(x, z, i) >= LevelGates.MIN_GROUP) continue;

                            BallType own = c[x, z, i], best = own;
                            int bestGroup = 0;
                            List<BallType> around = new();
                            FrondNeighbour(x, z, i, (nx, nz, ni) =>
                            {
                                if (Stone(nx, nz, ni) && c[nx, nz, ni] != own) around.Add(c[nx, nz, ni]);
                                return false;
                            });
                            foreach (BallType candidate in around)
                            {
                                c[x, z, i] = candidate;
                                int group = Group(x, z, i);
                                if (group > bestGroup) { bestGroup = group; best = candidate; }
                            }
                            c[x, z, i] = best;
                            if (best != own) changed++;
                        }
                if (changed == 0) break;
            }

            return _frondColours = c;
        }

        /// <summary>A cell's own colour, before <see cref="FrondColours"/> joins the lone ones: the frond green, the stone by
        /// its stave and its layer.</summary>
        private static BallType FrondColour(int x, int z, int i)
        {
            if (FrondFern(x, z, i)) return BallType.Type2;   //the frond

            Centred(x, z, i, FROND_GRID, out float dx, out float dz);
            float r = MathF.Sqrt(dx * dx + dz * dz);

            float turns = (MathF.Atan2(dz, dx) + MathF.PI) / MathF.Tau;
            int stave = ((int)MathF.Floor(turns * FROND_STAVES) % FROND_STAVES + FROND_STAVES) % FROND_STAVES;
            bool odd = (stave & 1) == 1;

            if (r <= FrondRimAt(i) * FROND_BULK) return odd ? BallType.Type8 : BallType.Type3;   //black / blue bulk
            return odd ? BallType.Type4 : BallType.Type10;                           //white / brown skin
        }
    }
}
