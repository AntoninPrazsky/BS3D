using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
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
        //to the one above by CHAINS that are a little longer than the gap: while the glass stands the chains hang
        //slack, and the glass taken, the plate under it drops until they are taut. A shot into glass lets out one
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
        //⚠ A CHAIN ONE BALL THICK IS RUBBER UNDER A HEAVY LOAD, AND IT HAS TO LOOK TIGHT (the owner, on the second
        //form, whose every plate hung on four chains): his first shot went into the top glass and the rest "hung on a
        //few balls so that the stretch of the joints was extremely visible, large gaps between balls that were still
        //tied to each other ... as if the simulation were breaking"; "better to tighten it, add more balls that hold
        //those under them. It is a physics game and we do want the tiers to come apart, but it should look believable."
        //The sockets are springs (BallsConstraintsBuilder.SPRING_SETTINGS, 15 Hz), so a link opens by about 0.0022 of
        //a ball for every ball that hangs on it: his was 50 to 100 balls a chain, a gap of a tenth to a fifth of a
        //ball in every link. So the plates are SQUARE, which gives every chain along an edge the same length and so
        //the same share of the load (round a circle no two rows are alike), a chain hangs from every other cell of
        //the edge, and the body is three plates, each a cell smaller.
        //Under the top ring hang 118 balls on twelve chains, ten a chain, and twenty a chain on the six that are left
        //when a shot takes two sides with the glass: a link opens by a twentieth of a ball at the worst. Photographed
        //in both states (Research/Level-Length/glass-core/firstshot.py writes them): the chains hang closed.
        //
        //IT CANNOT FALL TO ONE SHOT INTO GLASS. The top plate is against the ceiling's glass with its whole top course.
        //The glass touches the petals of the plate over it and under it and the chains that pass it, so a shot's
        //colour may take some of those with it: red or yellow takes two opposite sides' petals and the chains on
        //them, and a chain colour takes two opposite sides' chains. The chains are of two colours for that, the sides
        //along x and the sides along z, so whatever one shot takes, the plate under the glass still hangs on two
        //opposite sides, half its chains. And every plate has a hub in a third colour: a frame of four petals with
        //two opposite ones shot away is two flaps.
        //
        //WHY THE PLATES STAY LEVEL AND DROP ONLY A LITTLE: a landed ball is tied to its lattice neighbours at the
        //lattice's own offsets, wherever those bodies are by then (BallsConstraintsBuilder.ConnectBalls takes the
        //cells' ideal places). A part that has turned or gone far is strained by every ball that lands on it; a level
        //plate a ball lower than drawn is not.
        //
        //MEASURED (LevelGen --playfile=, 8 deals): 303 balls, 27 groups and 56 glass balls, the lowest ball on level 6
        //of 16; cleared in 14 shots (9 to 19) in every deal; the line never nearer than 1.3. At 28 shots and the glass
        //every 6 (Anchor's budget, the entry it is played under) it hung 0 times in 5, the line never nearer than 1.6.
        //It is short on purpose: a toy to put the mechanism in the owner's hands, not a level.

        private const byte CONCERTINA_GRID = 17;

        //Three plates of two courses and two rings of glass of two
        private const byte CONCERTINA_DEPTH = 10;

        //An even number more than the depth, so the layout's parity is the field's. No more than a level of the
        //chapter has under it: room bought here for the drop is a hole in front of the gun
        private const byte CONCERTINA_FIELD = 16;

        private const int PLATE_COURSES = 2;          //two, or a plate is a cloth: one course of balls folds
        private const int CORE_COURSES = 2;           //of glass between two plates
        private const float CONCERTINA_HUB = 1.6f;    //the top plate's hub
        private const float CONCERTINA_PIN = 0.6f;    //a hanging plate's: the least that ties its petals, it is weight

        //A plate's half-width, from the glass down: a cell less every time, so every ring of glass shows under the
        //plate over it
        private static readonly float[] CONCERTINA_PLATES = { 3.6f, 2.6f, 1.6f };

        //How thick a ring of glass is. One ball: every ball of glass has an empty cell beside it to shoot into (the
        //Mirage's law, FindStrandedSpecials), which a rod or a thicker ring walls in
        private const float CONCERTINA_GLASS = 1f;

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
            float axis = (CONCERTINA_GRID - 1) * HALF + HALF;

            DrawStack(parts, CONCERTINA_DEPTH, axis, axis, CONCERTINA_PLATES, CONCERTINA_HUB);
            return parts;
        }

        /// <summary>
        /// Draws one stack into a table of parts (by plan cell and course from the glass): square plates of the given
        /// half-widths from the glass down, a ring of glass between each two flush with the lower one's rim, and the
        /// chains. It stands about the plan point (<paramref name="cx"/>, <paramref name="cz"/>), given as an even
        /// level's cells count it; the point has to be a cell's corner there (a whole number and a half), which is a
        /// cell's middle on an odd level, or the stack is not the same seen from its four sides.
        /// </summary>
        /// <param name="depth">The layout's depth, which says which courses stand half a cell over.</param>
        /// <param name="hub">How far out the top plate's hub reaches; the hanging plates' is <see cref="CONCERTINA_PIN"/>.</param>
        private static void DrawStack(byte[,,] parts, int depth, float cx, float cz, float[] plates, float hub)
        {
            int grid = parts.GetLength(0);
            int period = PLATE_COURSES + CORE_COURSES;
            int courses = plates.Length * period - CORE_COURSES;

            for (int k = 0; k < courses; k++)
            {
                int tier = k / period;
                bool plate = k % period < PLATE_COURSES;
                float shift = (depth - 1 - k) % 2 * HALF;

                for (int x = 0; x < grid; x++)
                    for (int z = 0; z < grid; z++)
                    {
                        //Square plates: how far out a cell is, is the larger of its two offsets
                        float r = MathF.Max(MathF.Abs(x + shift - cx), MathF.Abs(z + shift - cz));

                        if (plate)
                        {
                            float rim = plates[tier];

                            //A hub in the middle of every plate ties its four petals: a shot may take two opposite
                            //ones with the glass, and without a hub the other two would be two flaps. The foot is all
                            //hub: petals round a plate that small would be a ball or two each
                            if (r > rim) continue;
                            bool foot = tier == plates.Length - 1;
                            parts[x, z, k] = foot || r <= (tier == 0 ? hub : CONCERTINA_PIN) ? CON_HUB : CON_PETAL;
                        }
                        else
                        {
                            //The ring of glass, flush with the rim of the plate under it
                            float rim = plates[tier + 1];
                            if (r <= rim && r > rim - CONCERTINA_GLASS) parts[x, z, k] = CON_GLASS;
                        }
                    }
            }

            //The chains: one from every other cell of each edge. One edge's are drawn, the -x one's, and the other
            //three edges' are those turned by quarter turns about the axis. ⚠ Drawn edge by edge from the same rule
            //they came out different lengths (odd levels stand half a cell over, so a rim that is the same cell on
            //two courses on one side is a cell apart on the other), and a plate on chains of two lengths hangs askew
            //on the shorter ones
            List<(int X, int Z, int K)> hung = new();

            for (int tier = 0; tier + 1 < plates.Length; tier++)
            {
                int above = tier * period + PLATE_COURSES - 1;      //the upper plate's last course
                int below = (tier + 1) * period;                    //the lower plate's first
                int middle = (int)MathF.Floor(cz - HALF);           //the row whose odd-level cell stands on the axis

                //From the middle row outwards by twos: two chains in neighbouring rows are tied to each other by
                //the lattice into a sheet, and a sheet does not hang slack
                for (int off = 0; off < grid; off += 2)
                    foreach (int row in off == 0 ? new[] { middle } : new[] { middle - off, middle + off })
                    {
                        if (row < 0 || row >= grid) continue;

                        int upper = Edge(parts, above, row, cx);
                        int lower = Edge(parts, below, row, cx);

                        //Only where the lower plate's edge stands one cell in from the upper one's: down from
                        //under the upper plate's rim past the glass, and one ball in to the lower plate's rim
                        if (upper < 0 || lower != upper + 1) continue;

                        List<(int X, int Z, int K)> chain = new();
                        for (int k = above + 1; k <= below; k++) Turned(chain, upper, row, k, depth, cx, cz);

                        //Not where it would touch a chain already hung, which happens at the corners
                        if (Touches(chain, hung, depth)) continue;

                        for (int n = 0; n < chain.Count; n++)
                            parts[chain[n].X, chain[n].Z, chain[n].K] = n % 2 == 0 ? CON_CHAIN_X : CON_CHAIN_Z;

                        hung.AddRange(chain);
                    }
            }
        }

        /// <summary>The first cell a plate fills in one plan row of one course, coming in from -x as far as the axis; -1 for none.</summary>
        private static int Edge(byte[,,] parts, int k, int row, float cx)
        {
            for (int x = 0; x <= (int)cx; x++)
                if (parts[x, row, k] == CON_HUB || parts[x, row, k] == CON_PETAL) return x;

            return -1;
        }

        /// <summary>
        /// Adds one cell of a chain and its three quarter turns about the stack's axis, in the order the sides along x,
        /// then the sides along z, twice: an even index is a cell of a chain on a side along x.
        /// </summary>
        private static void Turned(List<(int X, int Z, int K)> cells, int x, int z, int k, int depth, float cx, float cz)
        {
            //A level's cells count from where its first cell stands: half a cell over on an odd level. A quarter turn
            //takes the offsets (dx, dz) to (-dz, dx)
            float shift = (depth - 1 - k) % 2 * HALF;
            float dx = x + shift - cx, dz = z + shift - cz;

            for (int turn = 0; turn < 4; turn++)
            {
                cells.Add(((int)MathF.Round(cx + dx - shift), (int)MathF.Round(cz + dz - shift), k));
                (dx, dz) = (-dz, dx);
            }
        }

        /// <summary>Whether any cell of one set is a lattice neighbour of a cell of the other, or the same cell.</summary>
        private static bool Touches(List<(int X, int Z, int K)> cells, List<(int X, int Z, int K)> others, int depth)
        {
            foreach ((int x, int z, int k) in cells)
                foreach ((int ox, int oz, int ok) in others)
                {
                    if (Math.Abs(k - ok) > 1) continue;

                    //Neighbours are one ball apart: a cell beside it on its level, or one of the four it rests in
                    float shift = (depth - 1 - k) % 2 * HALF, otherShift = (depth - 1 - ok) % 2 * HALF;
                    float dx = x + shift - (ox + otherShift), dz = z + shift - (oz + otherShift), dy = (k - ok) * INV_SQRT_TWO;

                    if (dx * dx + dy * dy + dz * dz < 1.1f) return true;
                }

            return false;
        }

        //Petals in red and yellow by turns round a white hub; the chains cyan on the sides along x and magenta on the
        //sides along z, which no plate wears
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
