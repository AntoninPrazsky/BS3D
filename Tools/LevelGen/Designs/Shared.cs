using Prazsky.BS3D.GameStructure;
using System;
using System.Collections.Generic;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// The helpers the designs of <b>more than one block</b> use. Every other helper lives in the one block file
    /// whose designs use it, so a new design looks here first and then in the block it resembles; a helper moves
    /// here the day a second block uses it. Split out of <c>Program.cs</c> in #386.
    /// </summary>
    internal static partial class Program
    {

        //WHICH COLOUR EACH WALL WEARS, indexed by OneWall and turned one step a shell by OneColour. Four
        //walls against three colours means one colour is on two of them, and WHICH two decides whether the
        //player can see all three at once. The gun starts on +Z looking at the axis and the pyramid hangs
        //point-down, so what it faces is the +Z wall with the -X and +X walls falling away on either side
        //and -Z hidden behind the mass: the repeat goes on the pair the player cannot see together (-Z and
        //+Z), which puts the other two colours on the flanks, in view from the first shot. Putting the
        //repeat on the FLANKS instead would show red and green only, which is the fault the banded design
        //was written to fix. Facing pair also means the repeat never meets itself at a corner, where one
        //colour on two adjoining faces would be one group down the whole edge.
        private static readonly int[] ONE_WALLS = { 0, 2, 0, 1 };

        #region Colour helpers

        /// <summary>
        /// The palette entry a band index lands on, wrapping. <b>A NEGATIVE index wraps rather than
        /// throwing</b>, which is <see cref="SectorIndex"/>'s own normalisation arriving where the second
        /// caller needed it (#420): a design whose shape reaches outside its own origin - the Koch island's
        /// bumps stand a unit proud of the square they grow on - produces one, and the alternative is every
        /// such design carrying an offset that means nothing except "do not crash here".
        /// </summary>
        private static BallType Band(int band, BallType[] palette) =>
            palette[((band % palette.Length) + palette.Length) % palette.Length];

        /// <summary>
        /// Reads a bitmap written as text — the <see cref="SYMBOL_INK"/> characters are the symbol's inks and
        /// anything else is background. Rows are top-first, so the array reads in source exactly as the level
        /// reads in the game, which is the whole reason for spelling a picture out rather than solving it from a
        /// formula: a mistake in it is visible in the diff.
        /// </summary>
        private static char PixelAt(string[] bitmap, int column, int row) =>
            row >= 0 && row < bitmap.Length && column >= 0 && column < bitmap[row].Length
                ? bitmap[row][column]
                : '.';

        //Angular wedges. twist shears the boundary with radius, which is what turns a cross into a spiral.
        private static BallType Sector(float ang, float twist, int sectors, BallType[] palette) =>
            palette[SectorIndex(ang, twist, sectors) % palette.Length];

        /// <summary>
        /// Which wedge a point is in, 0 to <paramref name="sectors"/> − 1. Split out of <see cref="Sector"/>,
        /// whose behaviour is unchanged, because a wedge index is also a <i>term</i> a design can add something
        /// to: the shipped Lantern rolled the palette by the course as well as by the wedge, which turns six
        /// vertical staves of dozens into panes of a dozen without a horizontal band anywhere. <b>Its roll was 2 and its
        /// palette four, and neither is free</b>: a cell's cross-level neighbours sit half a cell away in x and z, so the
        /// wedge one along and the course one up TOUCH, and with a roll of ±1 that neighbour is the same colour and the
        /// panes fuse into a helix (460 wall balls in about eight groups on a three-colour first cut). A roll of 2 against
        /// four colours differs by 1 or 3 in every direction that touches.
        /// </summary>
        private static int SectorIndex(float ang, float twist, int sectors)
        {
            float turns = (ang / MathF.Tau) + 0.5f + twist;      //0..1 around the disc, plus the shear
            int index = (int)MathF.Floor(turns * sectors);
            return ((index % sectors) + sectors) % sectors;      //MathF.Floor of a negative turns
        }

        private const float INV_SQRT_TWO = 0.70710678f;

        //A level index's vertical world offset from the layout's own centre, in the same units r is
        //already in (BallsMap.GetRealPosition puts a level at Y = level / sqrt(2)).
        private static float OnionVertical(int i, int depth) => (i - (depth - 1) * HALF) * INV_SQRT_TWO;

        private static float SphereDistance(float r, int i, int depth)
        {
            float dy = OnionVertical(i, depth);
            return MathF.Sqrt(r * r + dy * dy);
        }

        /// <summary>
        /// How far below the <b>anchor layer</b> a level hangs, in the same world units <c>r</c> is already in.
        /// The natural vertical coordinate for a body hung from the glass by its widest section, where
        /// <see cref="OnionVertical"/>'s measure from the layout's own middle is the one for a body centred on its
        /// equator. Both are a level index times <c>1/sqrt(2)</c>, which is the spacing
        /// <c>BallsMap.GetRealPosition</c> puts between levels.
        /// </summary>
        private static float BelowGlass(int i, int depth) => (depth - 1 - i) * INV_SQRT_TWO;

        /// <summary>
        /// Whether any lattice neighbour of a layout cell passes <paramref name="test"/>: its four on its own course, and the
        /// two squares of four on the courses above and below (<c>{0,+1}²</c> from a shifted course, <c>{-1,0}²</c> from an unshifted
        /// one), as <c>BallsMap.GetNeighboringCells</c> has them. A layout course and its field level agree in parity, since
        /// <see cref="LevelEmitter.Emit"/> refuses an odd offset. Cells beyond the field's edge (x or z outside the grid, above the top course), which
        /// <c>GetNeighboringCells</c> omits, are asked too.
        /// </summary>
        private static bool AnyNeighbour(int x, int z, int i, Func<int, int, int, bool> test)
        {
            if (test(x + 1, z, i) || test(x - 1, z, i) || test(x, z + 1, i) || test(x, z - 1, i)) return true;

            int o = i % 2 == 1 ? 0 : -1;
            for (int di = -1; di <= 1; di += 2)
                for (int ox = o; ox <= o + 1; ox++)
                    for (int oz = o; oz <= o + 1; oz++)
                        if (test(x + ox, z + oz, i + di)) return true;
            return false;
        }

        /// <summary>
        /// A design's colours with the lone balls of one body joined to the body beside them. The emitter's own repair
        /// joins a ball in a group of fewer than <see cref="LevelGates.MIN_GROUP"/> to its largest neighbouring group,
        /// and beside a sealed payoff that may be the payoff: a body ball in the payoff's colour, which unseals it. So a
        /// lone ball of <paramref name="body"/> takes, here, the colour of a neighbour in the body that leaves it in the
        /// largest group, and the emitter finds none to repair. Cells outside the body keep <paramref name="colour"/>'s.
        /// </summary>
        /// <param name="grid">The layout's width in x and z.</param>
        /// <param name="depth">The layout's courses.</param>
        /// <param name="body">Whether a layout cell is one of the balls to join (asked of cells in the layout only).</param>
        /// <param name="colour">A cell's own colour.</param>
        private static BallType[,,] JoinLoneBalls(int grid, int depth, Func<int, int, int, bool> body,
            Func<int, int, int, BallType> colour)
        {
            BallType[,,] c = new BallType[grid, grid, depth];
            for (int x = 0; x < grid; x++)
                for (int z = 0; z < grid; z++)
                    for (int i = 0; i < depth; i++)
                        c[x, z, i] = colour(x, z, i);

            bool Body(int x, int z, int i) =>
                x >= 0 && z >= 0 && i >= 0 && x < grid && z < grid && i < depth && body(x, z, i);

            int Group(int x0, int z0, int i0)
            {
                BallType own = c[x0, z0, i0];
                HashSet<(int, int, int)> seen = new() { (x0, z0, i0) };
                Stack<(int, int, int)> open = new();
                open.Push((x0, z0, i0));
                while (open.Count > 0)
                {
                    (int x, int z, int i) = open.Pop();
                    AnyNeighbour(x, z, i, (nx, nz, ni) =>
                    {
                        if (Body(nx, nz, ni) && c[nx, nz, ni] == own && seen.Add((nx, nz, ni))) open.Push((nx, nz, ni));
                        return false;
                    });
                }
                return seen.Count;
            }

            for (int pass = 0; pass < 8; pass++)
            {
                int changed = 0;
                for (int x = 0; x < grid; x++)
                    for (int z = 0; z < grid; z++)
                        for (int i = 0; i < depth; i++)
                        {
                            if (!Body(x, z, i) || Group(x, z, i) >= LevelGates.MIN_GROUP) continue;

                            BallType own = c[x, z, i], best = own;
                            int bestGroup = 0;
                            List<BallType> around = new();
                            AnyNeighbour(x, z, i, (nx, nz, ni) =>
                            {
                                if (Body(nx, nz, ni) && c[nx, nz, ni] != own) around.Add(c[nx, nz, ni]);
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

            return c;
        }

        /// <summary>
        /// The emitter's own centred offsets, rebuilt from the raw lattice indices — the <c>x + shift - axis</c>
        /// line for line, for a design that has to read BOTH a shape and the lattice (see <see cref="CasketPart"/>
        /// and <see cref="LeanRadius"/> for the same rebuild). The shifted-level offset may be taken off the
        /// <i>layout</i> index because <see cref="LevelEmitter.Emit"/> refuses an odd layout offset, so a layout level and its
        /// field level always agree in parity.
        /// </summary>
        private static void Centred(int x, int z, int i, byte grid, out float dx, out float dz)
        {
            float axis = (grid - 1) * HALF + HALF;
            float shift = (i % 2) * HALF;

            dx = x + shift - axis;
            dz = z + shift - axis;
        }

        /// <summary>
        /// A point in a shape's <b>own</b> frame at a given height: the emitter's polar pair read at an angle
        /// rotated back by <paramref name="turns"/> whole turns. The shape stays a plain pair of discs and only
        /// the frame it is measured in turns with the level, so the occupancy and the colouring cannot disagree
        /// about where the shape is pointing.
        /// </summary>
        /// <param name="along">Signed distance along the shape's long axis.</param>
        /// <param name="across">Signed distance across it.</param>
        private static void Untwist(float r, float ang, float turns, out float along, out float across)
        {
            float local = ang - turns * MathF.Tau;
            along = r * MathF.Cos(local);
            across = r * MathF.Sin(local);
        }

        /// <summary>
        /// An angle folded back into −π…π, so a difference between two of them is the <b>short</b> way round.
        /// A shape that turns with the level is a window on an angle, and without this the window silently
        /// stops working the first time the turn passes π.
        /// </summary>
        private static float WrapAngle(float angle)
        {
            float wrapped = angle % MathF.Tau;

            if (wrapped > MathF.PI) wrapped -= MathF.Tau;
            else if (wrapped < -MathF.PI) wrapped += MathF.Tau;

            return wrapped;
        }

        /// <summary>
        /// Squared lateral distance between a cell at polar (<paramref name="r"/>, <paramref name="ang"/>)
        /// and a point at polar (<paramref name="orbit"/>, <paramref name="centre"/>) — the law of cosines,
        /// shared by every design that hangs a body on an orbiting path.
        /// </summary>
        private static float LateralDistanceSquared(float r, float ang, float orbit, float centre) =>
            r * r + orbit * orbit - 2f * r * orbit * MathF.Cos(ang - centre);

        /// <summary>How many lattice levels below the glass plate this layout level sits - the sweep's own axis.</summary>
        private static int LevelsBelowGlass(int i, int depth) => depth - 1 - i;

        #endregion
    }
}
