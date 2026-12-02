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
        //the body here is a stack of rigid PLATES with a ring of GLASS between each two, and each plate is also tied
        //to the one above by four CHAINS that are a little longer than the gap: while the glass stands the chains
        //hang slack, and the glass taken, the plate under it drops until they are taut. A shot into glass lets out one
        //layer and the body grows longer by one notch.
        //
        //IT STARTS WHERE A LEVEL STARTS, AND THE DROP IS THE PLAYER'S TO RECKON WITH (the owner, on the first form,
        //2026-12-02). That one hung sixteen levels over the floor so that no drop could reach the line, and its glass
        //was a tube inside the plates: "I do not understand why it starts so terribly high ... probably to protect the
        //player from the swing, but that is for the player to think about", he "had to aim terribly high nearly all the
        //time" and "could not hit into the gaps between the plates at all". So the field is an ordinary level's, the
        //plates grow smaller towards the foot, and the glass is a ring FLUSH WITH THE LOWER PLATE'S RIM, a band a shot
        //from the stand meets.
        //
        //IT CANNOT FALL TO ONE SHOT INTO GLASS. The top plate is against the ceiling's glass with its whole top course.
        //The glass touches the petals of the plate over it and under it and the two chains that pass it, so a shot's
        //colour may take some of those with it: red or yellow takes two opposite petals of each plate and the chains
        //on them, and the chains' own colour takes two chains. The chains are of two colours for that, the pair along
        //x and the pair along z, so whatever one shot takes, the plate under the glass still hangs on two.
        //
        //⚠ A CHAIN ONE BALL THICK IS RUBBER UNDER A HEAVY LOAD: the sockets are springs
        //(BallsConstraintsBuilder.SPRING_SETTINGS) and a link stretches with what hangs under it. Four plates of one
        //size let one shot into glass lower the foot by 9 units. So the plates grow SMALLER towards the foot, and what
        //a chain carries is light.
        //
        //WHY THE PLATES STAY LEVEL AND DROP ONLY A LITTLE: a landed ball is tied to its lattice neighbours at the
        //lattice's own offsets, wherever those bodies are by then (BallsConstraintsBuilder.ConnectBalls takes the
        //cells' ideal places). A part that has turned or gone far is strained by every ball that lands on it; a level
        //plate a ball lower than drawn is not.
        //
        //MEASURED (LevelGen --playfile=, 8 deals): 400 balls, 28 groups and 80 glass balls; cleared in 17 shots (14 to
        //21) in every deal; no round with nowhere to go; the furthest one shot's aftermath swung the rest down is 6.1,
        //and once the lowest ball went 0.2 under the line and came back. At 28 shots and the glass every 6 (Anchor's
        //budget, the entry it is played under) one deal of five was lost to the line, after ten shots. That is the
        //drop the player is to reckon with, left in on purpose. It is short on purpose too: a toy to put the mechanism
        //in the owner's hands, not a level.

        private const byte CONCERTINA_GRID = 17;
        private const byte CONCERTINA_DEPTH = 14;

        //An even number more than the depth, so the layout's parity is the field's. No more than a level of the
        //chapter has under it: room bought here for the drop is a hole in front of the gun
        private const byte CONCERTINA_FIELD = 20;

        private const int PLATE_COURSES = 2;          //two, or a plate is a cloth: one course of balls folds
        private const int CORE_COURSES = 2;           //of glass between two plates
        private const float CONCERTINA_HUB = 1.6f;    //a plate's hub

        //A plate's radius, from the glass down: a cell smaller every time, so no chain carries much and every ring of
        //glass shows under the plate over it; the foot is a knob
        private static readonly float[] CONCERTINA_PLATES = { 4.6f, 3.6f, 2.6f, 1.6f };

        //How thick a ring of glass is. One ball: every ball of glass has an empty cell beside it to shoot into (the
        //Mirage's law, FindStrandedSpecials), which a rod or a thicker ring walls in
        private const float CONCERTINA_GLASS = 1f;

        //How far past the upper plate's rim a chain's arc bulges, which adds to its slack: a level link is a whole
        //ball long and hangs straight once the glass is gone. None: the step between two plates is slack enough
        private const int CONCERTINA_SLACK = 0;

        private const byte CON_AIR = 0, CON_HUB = 1, CON_PETAL = 2, CON_GLASS = 3, CON_CHAIN_X = 4, CON_CHAIN_Z = 5;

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

                        if (plate)
                        {
                            //The foot is all hub: petals round a plate that small would be a ball or two each
                            bool knob = tier == CONCERTINA_PLATES.Length - 1;
                            parts[x, z, k] = r > CONCERTINA_PLATES[tier] ? CON_AIR : knob || r <= CONCERTINA_HUB ? CON_HUB : CON_PETAL;
                        }
                        else
                        {
                            //The ring of glass, flush with the rim of the plate under it
                            float rim = CONCERTINA_PLATES[tier + 1];
                            if (r <= rim && r > rim - CONCERTINA_GLASS) parts[x, z, k] = CON_GLASS;
                        }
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
                int row = CONCERTINA_GRID / 2;

                int upper = Rim(parts, above, row);
                int lower = Rim(parts, below, row);

                //Out past both rims, down beside them, and back in to the lower plate's rim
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

        /// <summary>One cell of a chain and its three quarter turns about the axis: the pair along x, the pair along z.</summary>
        private static void Chains(byte[,,] parts, int x, int z, int k)
        {
            int mx = Across(x, k), mz = Across(z, k);

            parts[x, z, k] = CON_CHAIN_X;
            parts[mx, mz, k] = CON_CHAIN_X;
            parts[mz, x, k] = CON_CHAIN_Z;
            parts[z, mx, k] = CON_CHAIN_Z;
        }

        /// <summary>
        /// The cell as far on the other side of the axis, on a course: the axis runs through a cell's corner on an even
        /// level and through a cell's middle on an odd one (which stands half a cell over), so the two count differently.
        /// </summary>
        private static int Across(int cell, int k) =>
            ((CONCERTINA_DEPTH - 1 - k) % 2 == 0 ? CONCERTINA_GRID : CONCERTINA_GRID - 1) - cell;

        //Petals in red and yellow by turns round a white hub; the chains cyan along x and magenta along z, which no
        //plate wears
        private static BallType ConcertinaColour(int x, int z, int i)
        {
            switch (ConcertinaPart(x, z, i))
            {
                case CON_HUB: return BallType.Type4;
                case CON_GLASS: return BallType.Type4;      //glass: unread
                case CON_CHAIN_X: return BallType.Type5;
                case CON_CHAIN_Z: return BallType.Type6;
            }

            Centred(x, z, i, CONCERTINA_GRID, out float dx, out float dz);
            return SilWedge(dx, dz, 4, 0.125f) % 2 == 0 ? BallType.Type1 : BallType.Type7;
        }
    }
}
