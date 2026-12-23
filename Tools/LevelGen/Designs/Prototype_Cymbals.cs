using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Cymbals</b> (#1389), a prototype in no set, drawn for Trapeze's place in the Big Top: a ball cut into five plates
    /// standing on edge with air between them, every plate hung on threads of its own.
    /// </summary>
    internal static partial class Program
    {
        //THE IDEA: five bodies side by side, each free to swing towards its neighbours. A plate hit on its face swings and
        //knocks the next one; a plate with a thread cut tips on the ones left. From the stand it is five upright blades with
        //gaps a shot can fly through, from a quarter of the round away five rings one behind another: the player walks to
        //see what hangs where. The colours run from cold at the ends (blue, cyan) to warm in the middle (yellow, magenta),
        //each plate sharing one with the next.
        //
        //⚠ WHAT WAS TRIED FIRST (2026-12-23), so nobody draws it again:
        //  - The plates facing the stand, small before large: one compact ball of patches, and the front plate hides the rest.
        //  - Threads in two colours and small sectors (47 to 51 groups): a jumble from every side.
        //  - Two threads of one plate tied to one sector: that sector shot, the plate falls whole, and the best five shots
        //    take 57 to 74 % of the level. Every thread hangs from a sector no other thread of its plate touches.
        //  - 13 and 20 Hz: the largest plate left on one thread opened a socket by 0.23 of a ball at 20. The swing is the
        //    threads' length and not the spring's, so a stiffer spring costs none of it.
        //
        //MEASURED: 384 balls, 34 groups, five colours. The play probe (16 deals) takes 33 shots (31 to 35) with no budget, hence
        //36 by the rule of 2026-12-06; at 36 and the glass every 7 it clears 15 and runs out in one, with 1.1 close calls a
        //deal and the lowest ball never nearer the line than 2.2. The best one to five shots take 12, 24, 28, 33 and 43 %.
        //At 24 Hz no socket stands a twentieth of a ball open, not even with every plate left on its outermost thread (0.042).

        private const byte CYMBALS_GRID = 19;
        private const byte CYMBALS_DEPTH = 14;

        /// <summary>
        /// The plates from the middle outwards, the outer two twice: how far from the axis along x, the centre's drop under the
        /// glass, the radius, the sectors and by how much of one they are turned, the white hub's radius (0 for none), the
        /// two colours the sectors take in turn, and the threads' offsets along z.
        /// </summary>
        private static readonly (float Out, float Drop, float Radius, int Sectors, float Turn, float Hub, BallType First, BallType Second, float[] Threads)[] CYMBALS =
        {
            (0f, 5.6f, 4.0f, 6, 0f, 1.5f, BallType.Type7, BallType.Type6, new[] { -3f, 0f, 3f }),           //yellow, magenta
            (3.5f, 5.2f, 3.4f, 4, 0.5f, 1.2f, BallType.Type5, BallType.Type7, new[] { -2.6f, 0f, 2.6f }),   //cyan, yellow
            (7f, 4.8f, 2.4f, 2, 0.5f, 0f, BallType.Type3, BallType.Type5, new[] { -1.3f, 1.3f }),           //blue, cyan
        };

        /// <summary>The plate a cell belongs to, or -1; whether it is one of its threads, and which.</summary>
        private static int CymbalsPart(int x, int z, int i, out float dx, out float dz, out float down, out int thread)
        {
            Centred(x, z, i, CYMBALS_GRID, out dx, out dz);
            int k = CYMBALS_DEPTH - 1 - i;
            float y = k * MathF.Sqrt(0.5f);
            down = 0f;
            thread = -1;

            for (int p = 0; p < CYMBALS.Length; p++)
            {
                var plate = CYMBALS[p];
                float off = MathF.Abs(MathF.Abs(dx) - plate.Out);

                //One cell thick where the plate's plane runs through the course's cells, two where it runs between them
                if (off > HALF + 0.01f) continue;

                down = y - plate.Drop;
                if (dz * dz + down * down <= plate.Radius * plate.Radius) return p;
                if (down > 0f) return -1;

                //A thread is one ball a course: of the two cells beside the plane the one nearer the axis, and along z the
                //nearest to its line, down to the plate's rim
                bool nearer = plate.Out > 0f ? MathF.Abs(dx) <= plate.Out + 0.01f : dx >= 0f;
                for (int t = 0; nearer && t < plate.Threads.Length; t++)
                    if (dz == CymbalsThread(plate.Threads[t], k)) { thread = t; return p; }

                return -1;
            }

            return -1;
        }

        /// <summary>The cell nearest a thread's line on a course counted from the glass, mirrored so both sides of the axis hang alike.</summary>
        private static float CymbalsThread(float at, int k)
        {
            float a = MathF.Abs(at);
            float cell = k % 2 == 0 ? MathF.Floor(a + HALF) : MathF.Floor(a) + HALF;
            return at < 0f ? -cell : cell;
        }

        private static BallType CymbalsColour(int x, int z, int i)
        {
            int p = CymbalsPart(x, z, i, out float dx, out float dz, out float down, out int thread);
            if (p < 0 || thread >= 0) return BallType.Type4;

            var plate = CYMBALS[p];
            if (plate.Hub > 0f && dz * dz + down * down <= plate.Hub * plate.Hub) return BallType.Type4;

            float turns = MathF.Atan2(down, dz) / MathF.Tau + 0.5f + plate.Turn / plate.Sectors;
            int sector = (int)((turns - MathF.Floor(turns)) * plate.Sectors) % 2;

            //The plates on the far side of the axis wear their two colours the other way round, so no two sides are alike
            return (sector == 0) == (dx <= HALF) ? plate.First : plate.Second;
        }

        private static Design Cymbals() => new()
        {
            File = "Cymbals.json",
            Name = "Cymbals",
            Grid = CYMBALS_GRID,
            Depth = CYMBALS_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 24f, Damping = 0.6f },
            Shots = 36,
            CeilingStep = 7,
            OccupiedBlock = (x, z, i, d) => CymbalsPart(x, z, i, out _, out _, out _, out _) >= 0,
            BlockColour = CymbalsColour,
        };
    }
}
