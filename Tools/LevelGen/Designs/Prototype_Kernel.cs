using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Kernel</b> (#1278), a prototype in no set while the owner plays it in Mango's place: a shallow pod of twisted staves
    /// under the glass, studded, with a button under it and a two-coloured kernel hung inside on two stalks of its own.
    /// </summary>
    internal static partial class Program
    {
        //MANGO AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-14): 530 balls in 13 groups and five colours, cleared in 16
        //shots (12 to 26, a lottery), 21 % of the rounds with nowhere to send the ball. Its peel is eight strips and its flesh
        //eight more, each strip a whole meridian, so a shot takes a sixteenth of the fruit; and the flesh's two colours and the
        //stone's are three of five sealed, dealt from the first round with nowhere to go.
        //WHAT IS KEPT: the fruit hung from the glass and closing under it, sealed, and a stone inside that hangs on a stalk of
        //its own, so the fruit can go and leave it swinging.
        //WHAT IS NEW:
        //  - THE POD IS FIFTEEN STAVES, from the glass towards the button, turning a tenth of a radian a unit down so the pod
        //    swirls, in cyan, magenta and green by turns. Three colours and not two, because the staves narrow towards the
        //    bottom, and of two colours a stave pinched to nothing let the two beside it, one colour, weld into one group three
        //    staves wide. Every stave but one hangs from the glass (that one's glass cell is a stud's, and the emitter's
        //    lone-ball repair recolours it), so a shot takes one and the rest keep their hold. ⚠ A quarter of a radian a unit
        //    turned each stave across two of its neighbours over the pod's depth, and on the lattice the staves read as
        //    patches, not bands; straight, they read as steps. A tenth reads as bands.
        //    ⚠ A SHELL OF GROUPS THAT DO NOT REACH THE GLASS TEARS INTO ROPES. The first drawing was bricks in a spiral bond,
        //    each brick its own group (57 of them): eaten, it left flaps of bricks hanging from one brick still on the glass,
        //    and a flap swung down past the line, 5 of 16 deals lost (3 of 16 shallower, 4 with ribs cut into it). A stave is
        //    a group that reaches the glass, which a flap never is.
        //  - THE STUDS: two rows of yellow bosses, two courses tall, set into the staves' outer face, the first on the glass
        //    course itself; every other stave in a row and the others in the next. Fifteen is odd, so at the seam two staves
        //    side by side are studded in the first row; the studs' width keeps those two apart. A stud is a small shot that
        //    drops nothing, and it outlives its stave: the glass and the staves beside it hold it.
        //  - THE BUTTON IS GLASS: the bottom course is one disc of glass, the pod's lowest point and its door, where the
        //    staves would meet. Most of them end above it: it touches four staves and no stud. Glass takes the colour of the
        //    ball that lands on it, so the door opens to any colour, and that is what the kernel's own colours are for while
        //    the pod is shut. ⚠ Yellow, it was the owner's complaint (2026-12-17): "if my first ball is blue or orange I
        //    cannot place it", because the deal draws from the sealed colours from the first round; the probe had nowhere to
        //    send the ball in 5 % of the rounds and 3 of 16 deals ran out of shots at 33. Glass took that to 0 % and 16 of
        //    16 (his idea: "a few glass balls"). ⚠ Glass studs instead do not clear: the first row stands on the glass
        //    course, and a pane there with nothing beside it stays on the ceiling (the probe never cleared that variant).
        //  - THE KERNEL is the payoff: a lens split in two, orange on one side and blue on the other (on odd courses the
        //    middle column is blue's, so 21 orange to 25 blue), each half on its own stalk from the glass, a cell apart so the
        //    halves never weld. Two sealed colours of six (Plumb's first draft: three of six had nowhere to go in 11 % of
        //    the rounds; fewer sealed colours alone did not cure it, the glass button below did).
        //  - Six colours: cyan, magenta and green for the staves, yellow for the studs, orange and blue inside; the button is
        //    glass.
        //MEASURED (LevelGen, 16 deals, 2026-12-15): 390 balls, 33 groups. No budget: 30 shots (28 to 41), nowhere 4 %, hidden
        //3 %, all 16 cleared, the line never nearer than 1.3. At 33 shots and the glass every 7 (the probe's median and three,
        //the owner's rule): 13 of 16 cleared in 29 (26 to 33), three ran out of shots, nowhere 5 %. Sag 0 of 5. One storey
        //deeper with a third row of studs it was 35 groups, but a lottery (25 to 53) and the line crossed: kept shallow.
        //WITH THE GLASS BUTTON (2026-12-17): 32 groups. At 33 shots all 16 cleared in 28 (24 to 32), nowhere 0 %, hidden 0 %,
        //the line never nearer than 5.5; at 31 (the probe's median and three) and the glass every 6 (the budget over five)
        //15 of 16 in 28 (24 to 30), one ran out of shots, the line never nearer than 5.4. Sag 0 of 5.
        private const byte KERNEL_GRID = 17;
        private const byte KERNEL_DEPTH = 8;

        //The pod: its radius at the glass, the depth (world units) at which its rim would close, and the shell's thickness
        private const float KERNEL_RADIUS = 6.8f;
        private const float KERNEL_DROP = 5.3f;
        private const float KERNEL_SKIN = 1.5f;

        //The staves: how many (a multiple of three, so the three colours close round the pod) and how far they turn, in
        //radians a world unit down from the glass (see the note on the twist above)
        private const int KERNEL_STAVES = 15;
        private const float KERNEL_TWIST = 0.1f;

        //The studs: the course each row of them starts on, counted down from the glass course (0) (a row is two courses
        //tall), how much of a stave's width one takes (centred on it) and how deep into the shell it goes from outside (world
        //units); a row studs every other stave, the next row the others (at the odd seam see the note above)
        private static readonly int[] KERNEL_STUD_ROWS = { 0, 3 };
        private const int KERNEL_STUD_COURSES = 2;
        private const float KERNEL_STUD_WIDTH = 0.6f;
        private const float KERNEL_STUD_DEPTH = 1.0f;

        //The kernel: its centre's depth under the glass, its horizontal and vertical half-sizes, and each stalk's centre off
        //the axis and its half-width (world units)
        private const float KERNEL_SEED_DEPTH = 2.6f;
        private const float KERNEL_SEED_RADIUS = 1.9f;
        private const float KERNEL_SEED_HALF = 1.2f;
        private const float KERNEL_STALK_OFF = 1.6f;
        private const float KERNEL_STALK = 0.9f;

        private static Design Kernel() => new()
        {
            File = "Kernel.json",
            Name = "Kernel",
            Grid = KERNEL_GRID,
            Depth = KERNEL_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 31,
            CeilingStep = 6,
            Payoff = (x, z, r, ang, i, depth) => KernelPart(x, z, i, depth) is 3 or 4,   //the kernel and its stalks
            OccupiedBlock = (x, z, i, depth) => KernelPart(x, z, i, depth) != 0,
            BlockColour = KernelColour,
            BlockKind = (x, z, i, depth) => KernelPart(x, z, i, depth) == 2 ? BallKind.Transparent : BallKind.Normal,
        };

        /// <summary>The pod's rim at a depth under the glass (world units): its full radius at the glass, closing towards
        /// <see cref="KERNEL_DROP"/>.</summary>
        private static float KernelRim(float d)
        {
            float t = d / KERNEL_DROP;

            return t >= 1f ? 0f : KERNEL_RADIUS * MathF.Sqrt(1f - t * t);
        }

        /// <summary>0 air, 1 a stave, 2 the button, 3 the kernel's orange half and its stalk, 4 its blue half and its stalk, 5 a
        /// stud.</summary>
        private static int KernelPart(int x, int z, int i, int depth)
        {
            Centred(x, z, i, KERNEL_GRID, out float dx, out float dz);
            float r = MathF.Sqrt(dx * dx + dz * dz);
            float d = BelowGlass(i, depth);

            float sr = r / KERNEL_SEED_RADIUS;
            float sy = (d - KERNEL_SEED_DEPTH) / KERNEL_SEED_HALF;
            if (sr * sr + sy * sy <= 1f) return dx < 0f ? 3 : 4;

            if (d < KERNEL_SEED_DEPTH && MathF.Abs(dz) <= KERNEL_STALK)
            {
                if (MathF.Abs(dx + KERNEL_STALK_OFF) <= KERNEL_STALK) return 3;
                if (MathF.Abs(dx - KERNEL_STALK_OFF) <= KERNEL_STALK) return 4;
            }

            float rim = KernelRim(d);
            if (r > rim) return 0;
            if (i == 0) return 2;   //the bottom course, whole: the button

            if (r <= rim - KERNEL_SKIN) return 0;

            int row = KernelStudRow(depth - 1 - i);
            if (row >= 0 && r > rim - KERNEL_STUD_DEPTH)
            {
                float along = KernelAlong(dx, dz, d);
                int stave = KernelStave(along);
                float across = along - MathF.Floor(along) - HALF;

                if ((stave + row) % 2 == 0 && MathF.Abs(across) <= KERNEL_STUD_WIDTH * HALF) return 5;
            }

            return 1;
        }

        /// <summary>Which row of studs a course (counted down from the glass) is in, or -1.</summary>
        private static int KernelStudRow(int k)
        {
            for (int row = 0; row < KERNEL_STUD_ROWS.Length; row++)
                if (k >= KERNEL_STUD_ROWS[row] && k < KERNEL_STUD_ROWS[row] + KERNEL_STUD_COURSES) return row;

            return -1;
        }

        /// <summary>Where a cell stands round the pod in staves, the twist taken off: stave n runs from n to n + 1.</summary>
        private static float KernelAlong(float dx, float dz, float d) =>
            (MathF.Atan2(dz, dx) + KERNEL_TWIST * d) / MathF.Tau * KERNEL_STAVES;

        private static int KernelStave(float along) =>
            ((int)MathF.Floor(along) % KERNEL_STAVES + KERNEL_STAVES) % KERNEL_STAVES;

        private static BallType KernelColour(int x, int z, int i)
        {
            int depth = KERNEL_DEPTH;

            switch (KernelPart(x, z, i, depth))
            {
                case 2:                           //glass, the button: unread (the studs' yellow, so no colour joins)
                case 5: return BallType.Type7;    //yellow, the studs
                case 3: return BallType.Type9;    //orange, the kernel's first half
                case 4: return BallType.Type3;    //blue, its second
            }

            Centred(x, z, i, KERNEL_GRID, out float dx, out float dz);
            int stave = KernelStave(KernelAlong(dx, dz, BelowGlass(i, depth)));

            return (stave % 3) switch
            {
                0 => BallType.Type5,   //cyan
                1 => BallType.Type6,   //magenta
                _ => BallType.Type2,   //green
            };
        }
    }
}
