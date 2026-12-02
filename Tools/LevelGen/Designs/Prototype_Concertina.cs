using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>The concertina</b> (#1290), a prototype in no set: the owner's idea of a core of glass inside a dense level,
    /// emptied shot by shot, after which the body changes shape under gravity.
    /// </summary>
    internal static partial class Program
    {
        //WHAT THE IDEA NEEDED DRAWN. The owner's picture is an onion whose inner layers are let out and whose skin then
        //stretches. Measured on the Onion itself, an emptied body does not stretch: anything two balls thick is a rigid
        //truss and the balls collide, so a skin keeps its shape with or without what was inside it (the bodies and the
        //pictures are in Research/Level-Length/glass-core). What moves in this lattice is a chain one ball thick. So
        //the body here is a stack of rigid PLATES with a tube of GLASS between each two, and each plate is also tied
        //to the one above by four CHAINS that are longer than the gap, arcs that bulge out past the rims: while the
        //glass stands the chains hang slack, and the glass taken, the plate under it drops until they are taut. A shot
        //into glass lets out one layer and the body grows longer by one notch; with all three out it hangs some three
        //balls longer, level and straight.
        //
        //IT CANNOT FALL TO ONE SHOT INTO GLASS: every plate hangs on its chains, the top one is against the glass plate
        //of the ceiling with every ball of its top course, and a plate is a white hub and four petals, so a shot whose
        //colour joins the glass to a hub takes the hub and leaves the ring of petals, which is what the chains hold.
        //
        //⚠ A CHAIN ONE BALL THICK IS RUBBER UNDER A HEAVY LOAD. Four plates of one size (426 balls) hung so far on their
        //chains that one shot into glass lowered the foot by 9 units, and the cluster went under the line in one deal
        //of eight; with every glass out the body stood on the line at rest. The sockets are springs
        //(BallsConstraintsBuilder.SPRING_SETTINGS) and a link stretches with what hangs under it. So the plates grow
        //SMALLER towards the foot: what a chain carries is light, and the line is never nearer than 4.2.
        //
        //WHY THE PLATES STAY LEVEL AND DROP ONLY A LITTLE: a landed ball is tied to its lattice neighbours at the
        //lattice's own offsets, wherever those bodies are by then (BallsConstraintsBuilder.ConnectBalls takes the
        //cells' ideal places). A part that has turned or gone far is strained by every ball that lands on it; a level
        //plate a ball or two lower than drawn is not.
        //
        //MEASURED (LevelGen --playfile=, 8 deals): 308 balls, 28 groups and 48 glass balls; cleared in 16 shots (12 to
        //24, a lottery: which deal brings a colour for the hubs early decides it); no round with nowhere to go; the
        //furthest one shot's aftermath swung the rest down is 8.2. At 28 shots and the glass every 6 (Anchor's budget,
        //the entry it is played under) it hung 0 times in 5, the line never nearer than 5.4. It is short on purpose:
        //a toy to put the mechanism in the owner's hands, not a level.

        private const byte CONCERTINA_GRID = 17;
        private const byte CONCERTINA_DEPTH = 14;

        //Sixteen levels under the layout, an even number so the layout's parity is the field's: the body grows longer
        //when its layers are out and swings further down on the way, and the shots still need room under it
        private const byte CONCERTINA_FIELD = 30;

        private const int PLATE_COURSES = 2;          //two, or a plate is a cloth: one course of balls folds
        private const int CORE_COURSES = 2;           //of glass between two plates
        private const float CONCERTINA_HUB = 1.6f;    //a plate's hub, and the glass between two hubs

        //The glass is a tube, not a rod: a ball of glass with no empty cell beside it cannot be shot at (the Mirage's
        //law, FindStrandedSpecials), and a rod this thick walls its own middle in
        private const float CONCERTINA_BORE = 0.9f;

        //A plate's radius, from the glass down: smaller every time, so no chain carries much, and a knob at the foot
        private static readonly float[] CONCERTINA_PLATES = { 3.6f, 3.1f, 2.6f, 2.0f };

        //How far past the rims a chain's arc bulges, which is its slack: a level link is a whole ball long and hangs
        //straight once the glass is gone. One cell is a drop of nearly two balls a gap; two put the cluster on the line
        private const int CONCERTINA_SLACK = 1;

        private const byte CON_AIR = 0, CON_HUB = 1, CON_PETAL = 2, CON_GLASS = 3, CON_CHAIN = 4;

        private static readonly Lazy<byte[,,]> CONCERTINA = new(BuildConcertina);

        private static Design Concertina() => new()
        {
            File = "Concertina.json",
            Name = "Concertina",
            Grid = CONCERTINA_GRID,
            Depth = CONCERTINA_DEPTH,
            FieldLevels = CONCERTINA_FIELD,
            Scene = SceneKind.Aurora,
            Sky = SKY_SILHOUETTES,
            Music = MUSIC_SILHOUETTES,
            Balls = BALLS_SILHOUETTES,
            Shots = 28,
            CeilingStep = 6,
            OccupiedBlock = (x, z, i, d) => ConcertinaPart(x, z, i) != CON_AIR,
            BlockColour = ConcertinaColour,
            BlockKind = (x, z, i, d) => ConcertinaPart(x, z, i) == CON_GLASS ? BallKind.Transparent : BallKind.Normal,
        };

        private static byte ConcertinaPart(int x, int z, int i) => CONCERTINA.Value[x, z, CONCERTINA_DEPTH - 1 - i];

        /// <summary>Every cell's part, by plan cell and course from the glass.</summary>
        private static byte[,,] BuildConcertina()
        {
            byte[,,] parts = new byte[CONCERTINA_GRID, CONCERTINA_GRID, CONCERTINA_DEPTH];
            int period = PLATE_COURSES + CORE_COURSES;

            for (int k = 0; k < CONCERTINA_DEPTH; k++)
            {
                int tier = k / period;
                bool plate = k % period < PLATE_COURSES;

                for (int x = 0; x < CONCERTINA_GRID; x++)
                    for (int z = 0; z < CONCERTINA_GRID; z++)
                    {
                        Centred(x, z, CONCERTINA_DEPTH - 1 - k, CONCERTINA_GRID, out float dx, out float dz);
                        float r = MathF.Sqrt(dx * dx + dz * dz);

                        //The foot is all hub: petals round a plate that small would be a ball or two each
                        bool knob = tier == CONCERTINA_PLATES.Length - 1;

                        if (plate) parts[x, z, k] = r > CONCERTINA_PLATES[tier] ? CON_AIR : knob || r <= CONCERTINA_HUB ? CON_HUB : CON_PETAL;
                        else if (r <= CONCERTINA_HUB && r >= CONCERTINA_BORE) parts[x, z, k] = CON_GLASS;
                    }
            }

            //The chains: four to a gap. One is drawn, out towards -x, and the other three are that one turned by
            //quarter turns about the axis. ⚠ Drawn side by side from the same rule they came out different lengths
            //(odd levels stand half a cell over, so a rim that is the same cell on two courses on one side is a cell
            //apart on the other), and a plate on four chains of two lengths hangs askew
            for (int tier = 0; tier + 1 < CONCERTINA_PLATES.Length; tier++)
            {
                int above = tier * period + PLATE_COURSES - 1;      //the upper plate's last course
                int below = (tier + 1) * period;                    //the lower plate's first

                //Every other gap's chain stands two rows off the axis, so the four turn round like a pinwheel: on
                //the axis too, the chains over a plate and under it would lie side by side on its two courses, and
                //the lattice would tie them into one rib from glass to foot
                int row = CONCERTINA_GRID / 2 - (tier % 2 == 0 ? 0 : 2);

                int upper = Rim(parts, above, row);
                int lower = Rim(parts, below, row);

                //Out past both rims, down beside them, and back in: an arc that bulges, slack while the glass stands
                int column = Math.Min(upper, lower) - CONCERTINA_SLACK;

                for (int x = upper - 1; x >= column; x--) Chains(parts, x, row, above);
                for (int k = above + 1; k < below; k++) Chains(parts, column, row, k);
                for (int x = lower - 1; x >= column; x--) Chains(parts, x, row, below);
            }

            return parts;
        }

        /// <summary>The last cell a plate fills towards -x in one plan row of one course, walking out from the middle.</summary>
        private static int Rim(byte[,,] parts, int k, int row)
        {
            int last = CONCERTINA_GRID / 2;

            for (int x = last; x >= 0; x--)
            {
                if (parts[x, row, k] != CON_HUB && parts[x, row, k] != CON_PETAL) break;
                last = x;
            }

            return last;
        }

        /// <summary>One cell of a chain and its three quarter turns about the axis.</summary>
        private static void Chains(byte[,,] parts, int x, int z, int k)
        {
            int mx = Across(x, k), mz = Across(z, k);

            parts[x, z, k] = CON_CHAIN;
            parts[mz, x, k] = CON_CHAIN;
            parts[mx, mz, k] = CON_CHAIN;
            parts[z, mx, k] = CON_CHAIN;
        }

        /// <summary>
        /// The cell as far on the other side of the axis, on a course: the axis runs through a cell's corner on an even
        /// level and through a cell's middle on an odd one (which stands half a cell over), so the two count differently.
        /// </summary>
        private static int Across(int cell, int k) =>
            ((CONCERTINA_DEPTH - 1 - k) % 2 == 0 ? CONCERTINA_GRID : CONCERTINA_GRID - 1) - cell;

        //Petals in red and yellow by turns round a white hub; the chains cyan, which no plate wears
        private static BallType ConcertinaColour(int x, int z, int i)
        {
            switch (ConcertinaPart(x, z, i))
            {
                case CON_HUB: return BallType.Type4;
                case CON_GLASS: return BallType.Type4;      //glass: unread
                case CON_CHAIN: return BallType.Type5;
            }

            Centred(x, z, i, CONCERTINA_GRID, out float dx, out float dz);
            return SilWedge(dx, dz, 4, 0.125f) % 2 == 0 ? BallType.Type1 : BallType.Type7;
        }
    }
}
