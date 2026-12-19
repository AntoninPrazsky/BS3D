using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>Frond</b> (#1278), a prototype in no set while the owner plays it in Fossil's place: four fern fronds curled tight
    /// (fiddleheads) in a stone of irregular patches, on a core from the glass. A frond whose stone is shot away unfurls and
    /// hangs from the core towards the net.
    /// </summary>
    internal static partial class Program
    {
        //FOSSIL AS IT SHIPS (LevelGen --play, 16 deals, 2026-12-17): 562 balls, 16 groups, four colours, cleared in 16 shots
        //(13 to 22) of 36, one deal lost at the line, 9 % of the rounds with nowhere to send the ball.
        //THE SECOND ROUND (2026-12-17), Fossil's fern sealed in a larger stone in twenty straight staves glazed with windows
        //(982 balls, 33 groups), was the owner's "Upravit" (2026-12-18): "I shoot into vertical rags until they fall. No
        //tension, no physical attraction." Bulb's second round, of the same staves, was "boring" for the same reason.
        //WHAT IS NEW:
        //  - FOUR FIDDLEHEADS (FROND_PATH), a fern's young fronds curled tight, each a ribbon two or three balls wide from
        //    the core out and down into a curl that ends in a knob. Their outer turn shows through the stone.
        //  - THE STONE IN PATCHES (FrondPatch), irregular cells of a few dozen balls round jittered seeds, in four colours
        //    no two neighbours share: blobs, not staves.
        //  - THE CORE (black), a column from the glass that the fronds are rooted on.
        //THE IDEA: a curl is held in its shape by the stone round it. Shot free, it unfurls and hangs from the core, its
        //knob a pendulum towards the net (the strand that sways, Bulb's lesson). Each glass step brings the knobs nearer
        //the line, so a frond shot free has to be cleared (one green shot takes it whole) before the glass comes down. A
        //green dealt early can take a curl through the stone, if the gun is brought round to its turn.
        //MEASURED (LevelGen, 16 deals, 2026-12-18, in Fossil's entry at 40 shots and the glass every 8): 911 balls, 38
        //groups, six colours; all 16 cleared in 35 (31 to 39), the line crossed by 0.8 and won back, 0.5 close calls a
        //deal. Sag 0 of 5; the widest socket at rest 0.008 of a ball open. With the field two levels taller (21) the line
        //came no nearer than 0.8 and 0.1 calls a deal: the fronds freed of all their stone hang from the core as a green
        //bell, its foot about twelve world units under the glass, so the field puts the line just under it. In patches
        //of 2.7 (44 groups), 8 of 16 ran out of shots.
        //THE OWNER PLAYED IT (2026-12-19, "Upravit"): good, and tense, since it can sag under the net; for the chapter's
        //second half. But a black loaded at the start has nowhere to go while the core is hidden, so it is thrown away
        //and the streak with it: "add a few transparent balls". The unfurling he never reached in play, "and that does
        //not matter". So FOUR GLASS PAIRS (FrondGlass) sit in the stone's face between the fronds.
        //MEASURED WITH THEM (the same entry, 16 deals, 2026-12-19): 37 groups; 15 of 16 cleared in 34 (31 to 39), one
        //out of shots, the line crossed by 2.1 and won back, 1.2 close calls a deal. Sag 0 of 5; the widest socket at
        //rest 0.008. Eight pairs on two rings (3.6 and 7.2 under the glass) cleared all 16 but in 38 (35 to 40), and
        //1.1 times as many shots as groups instead of 1.3: the glass is a group for any colour, so more of it is a
        //cheaper level, not only a home for the black.

        private const byte FROND_GRID = 17;
        private const byte FROND_DEPTH = 15;
        private const byte FROND_FIELD = 19;

        //The stone: its radius at the glass and the depth (world units) at which its rim would close
        private const float FROND_RADIUS = 5.2f;
        private const float FROND_DROP = 10.2f;

        //The fronds' roots on the core: how many courses under the glass course
        private const int FROND_ROOT = 6;

        //One frond in its own plane, outwards along +x: twice its distance from the axis and its course under the root, from
        //the root on the core to the tip in the curl. The other three are this one turned a quarter at a time.
        private static readonly (int R2, int C)[] FROND_PATH =
        {
            (3, 0), (5, 0), (7, 0), (8, 1), (9, 2), (10, 3), (9, 4), (8, 5), (6, 5), (5, 4), (6, 3),
        };

        //The last FROND_KNOB cells of the path are the knob: wider across the plane than the ribbon
        private const int FROND_KNOB = 2;

        //The stone's patches: the seeds' spacing and how far each may stray from its place (world units)
        private const float FROND_PATCH = 3.0f;
        private const float FROND_JITTER = 1.4f;

        private static readonly BallType[] FROND_STONE = { BallType.Type10, BallType.Type4, BallType.Type3, BallType.Type7 };   //brown, white, blue, yellow
        private const BallType FROND_GREEN = BallType.Type2;
        private const BallType FROND_CORE = BallType.Type8;   //black

        //Pairs of glass in the stone's face, so that a black dealt before the core shows has a group to make: a shot that
        //lands beside a pair colours both, and the three are a group. On a ring at each of these depths under the glass
        //(world units), between the fronds: a quarter turn apart from 45 degrees.
        private static readonly float[] FROND_GLASS_DEPTHS = { 6.0f };
        private const int FROND_GLASS_TURNS = 4;

        private static Design Frond() => new()
        {
            File = "Frond.json",
            Name = "Frond",
            Grid = FROND_GRID,
            Depth = FROND_DEPTH,
            FieldLevels = FROND_FIELD,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 40,
            CeilingStep = 8,
            OccupiedBlock = (x, z, i, depth) => FrondFrond(x, z, i) >= 0 || FrondCoreCell(x, z, i) || FrondStone(x, z, i),
            BlockColour = (x, z, i) => FrondColours()[x, z, i],
            BlockKind = (x, z, i, depth) => (_frondGlass ??= FrondGlass()).Contains((x, z, i)) ? BallKind.Transparent : BallKind.Normal,
        };

        private static HashSet<(int, int, int)> _frondGlass;

        /// <summary>
        /// The glass pairs: on each ring, the stone cell nearest the point of the stone's face at that depth and turn, and
        /// the stone cell beside it nearest the same point.
        /// </summary>
        private static HashSet<(int, int, int)> FrondGlass()
        {
            HashSet<(int, int, int)> glass = new();
            foreach (float depth in FROND_GLASS_DEPTHS)
                for (int k = 0; k < FROND_GLASS_TURNS; k++)
                {
                    float t = depth / FROND_DROP, rim = FROND_RADIUS * MathF.Sqrt(1f - t * t);
                    float angle = (k + HALF) * MathF.Tau / FROND_GLASS_TURNS;
                    float px = rim * MathF.Cos(angle), pz = rim * MathF.Sin(angle);
                    float Distance(int x, int z, int i)
                    {
                        Centred(x, z, i, FROND_GRID, out float dx, out float dz);
                        float dy = BelowGlass(i, FROND_DEPTH) - depth;
                        return (dx - px) * (dx - px) + dy * dy + (dz - pz) * (dz - pz);
                    }

                    (int, int, int) first = (-1, -1, -1);
                    float best = float.MaxValue;
                    for (int x = 0; x < FROND_GRID; x++)
                        for (int z = 0; z < FROND_GRID; z++)
                            for (int i = 0; i < FROND_DEPTH; i++)
                                if (FrondStone(x, z, i) && Distance(x, z, i) < best) { best = Distance(x, z, i); first = (x, z, i); }

                    (int, int, int) second = (-1, -1, -1);
                    best = float.MaxValue;
                    AnyNeighbour(first.Item1, first.Item2, first.Item3, (nx, nz, ni) =>
                    {
                        if (nx >= 0 && nz >= 0 && ni >= 0 && nx < FROND_GRID && nz < FROND_GRID && ni < FROND_DEPTH
                            && FrondStone(nx, nz, ni) && Distance(nx, nz, ni) < best)
                        {
                            best = Distance(nx, nz, ni); second = (nx, nz, ni);
                        }
                        return false;
                    });
                    glass.Add(first);
                    glass.Add(second);
                }
            return glass;
        }

        private static Dictionary<(int, int, int), int> _frondCells;

        /// <summary>Which frond a cell is on, -1 for none.</summary>
        private static int FrondFrond(int x, int z, int i) =>
            (_frondCells ??= FrondCells()).TryGetValue((x, z, i), out int k) ? k : -1;

        private static Dictionary<(int, int, int), int> FrondCells()
        {
            Dictionary<(int, int, int), int> cells = new();
            int root = FROND_DEPTH - 1 - FROND_ROOT;
            for (int n = 0; n < FROND_PATH.Length; n++)
            {
                (int r2, int c) = FROND_PATH[n];
                int i = root - c;
                bool knob = n >= FROND_PATH.Length - FROND_KNOB;
                //Across the plane: two balls on a shifted course, three on an unshifted one (the lattice's own parity), and
                //two more for the knob
                float half = (i % 2 == 0 ? HALF : 1f) + (knob ? 1f : 0f);
                for (float w = -half; w <= half + 0.01f; w += 1f)
                    for (int k = 0; k < 4; k++)
                    {
                        float r = r2 * HALF;
                        (float dx, float dz) = k switch { 0 => (r, w), 1 => (-w, r), 2 => (-r, -w), _ => (w, -r) };
                        //The emitter's centred offsets read backwards (Centred)
                        float axis = FROND_GRID * HALF, shift = (i % 2) * HALF;
                        int x = (int)MathF.Round(dx + axis - shift), z = (int)MathF.Round(dz + axis - shift);
                        cells[(x, z, i)] = k;
                    }
            }
            return cells;
        }

        private static bool FrondCoreCell(int x, int z, int i)
        {
            if (i < FROND_DEPTH - 1 - FROND_ROOT - 1) return false;
            Centred(x, z, i, FROND_GRID, out float dx, out float dz);
            return dx * dx + dz * dz <= 1.05f * 1.05f;
        }

        private static bool FrondStone(int x, int z, int i)
        {
            if (FrondFrond(x, z, i) >= 0 || FrondCoreCell(x, z, i)) return false;
            Centred(x, z, i, FROND_GRID, out float dx, out float dz);
            float t = BelowGlass(i, FROND_DEPTH) / FROND_DROP;
            if (t >= 1f) return false;
            float rim = FROND_RADIUS * MathF.Sqrt(1f - t * t);
            return dx * dx + dz * dz <= rim * rim;
        }

        private static float FrondHash(int a, int b, int c, int k)
        {
            uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791) ^ (uint)k * 2654435761u;
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }

        /// <summary>The seed a stone cell is nearest: its patch.</summary>
        private static (int, int, int) FrondPatch(int x, int z, int i)
        {
            Centred(x, z, i, FROND_GRID, out float dx, out float dz);
            float d = BelowGlass(i, FROND_DEPTH);
            int a0 = (int)MathF.Floor(dx / FROND_PATCH), b0 = (int)MathF.Floor(d / FROND_PATCH), c0 = (int)MathF.Floor(dz / FROND_PATCH);
            (int, int, int) best = (0, 0, 0);
            float bestDistance = float.MaxValue;
            for (int a = a0 - 1; a <= a0 + 2; a++)
                for (int b = b0 - 1; b <= b0 + 2; b++)
                    for (int c = c0 - 1; c <= c0 + 2; c++)
                    {
                        float sx = (a + HALF) * FROND_PATCH + (FrondHash(a, b, c, 1) - HALF) * FROND_JITTER;
                        float sy = (b + HALF) * FROND_PATCH + (FrondHash(a, b, c, 2) - HALF) * FROND_JITTER;
                        float sz = (c + HALF) * FROND_PATCH + (FrondHash(a, b, c, 3) - HALF) * FROND_JITTER;
                        float distance = (dx - sx) * (dx - sx) + (d - sy) * (d - sy) + (dz - sz) * (dz - sz);
                        if (distance < bestDistance) { bestDistance = distance; best = (a, b, c); }
                    }
            return best;
        }

        private static BallType[,,] _frondColours;

        /// <summary>
        /// The level's colours: the fronds green, the core black, and each patch of the stone one of four colours, chosen in
        /// turn so that no two touching patches share one where four allow it. Lone balls are joined to the stone beside them.
        /// </summary>
        private static BallType[,,] FrondColours()
        {
            if (_frondColours != null) return _frondColours;

            //The patches, and which touch which
            Dictionary<(int, int, int), HashSet<(int, int, int)>> touching = new();
            for (int x = 0; x < FROND_GRID; x++)
                for (int z = 0; z < FROND_GRID; z++)
                    for (int i = 0; i < FROND_DEPTH; i++)
                    {
                        if (!FrondStone(x, z, i)) continue;
                        (int, int, int) own = FrondPatch(x, z, i);
                        if (!touching.TryGetValue(own, out HashSet<(int, int, int)> set)) touching[own] = set = new();
                        AnyNeighbour(x, z, i, (nx, nz, ni) =>
                        {
                            if (nx >= 0 && nz >= 0 && ni >= 0 && nx < FROND_GRID && nz < FROND_GRID && ni < FROND_DEPTH
                                && FrondStone(nx, nz, ni) && FrondPatch(nx, nz, ni) != own)
                                set.Add(FrondPatch(nx, nz, ni));
                            return false;
                        });
                    }

            //Coloured most constrained first (the patch whose coloured neighbours already show the most colours, then the one
            //with the most neighbours), so that four colours seldom run out and two touching patches seldom merge
            List<(int, int, int)> open = new(touching.Keys);
            open.Sort();
            Dictionary<(int, int, int), int> colour = new();
            int[] used = new int[FROND_STONE.Length];
            while (open.Count > 0)
            {
                int pick = 0, pickSaturation = -1, pickDegree = -1;
                for (int k = 0; k < open.Count; k++)
                {
                    HashSet<int> seen = new();
                    foreach ((int, int, int) other in touching[open[k]])
                        if (colour.TryGetValue(other, out int c)) seen.Add(c);
                    int degree = touching[open[k]].Count;
                    if (seen.Count > pickSaturation || (seen.Count == pickSaturation && degree > pickDegree))
                    {
                        pick = k; pickSaturation = seen.Count; pickDegree = degree;
                    }
                }
                (int, int, int) patch = open[pick];
                open.RemoveAt(pick);
                int[] around = new int[FROND_STONE.Length];
                foreach ((int, int, int) other in touching[patch])
                    if (colour.TryGetValue(other, out int c)) around[c]++;
                int best = 0;
                for (int c = 1; c < FROND_STONE.Length; c++)
                    if (around[c] < around[best] || (around[c] == around[best] && used[c] < used[best])) best = c;
                colour[patch] = best;
                used[best]++;
            }

            return _frondColours = JoinLoneBalls(FROND_GRID, FROND_DEPTH, FrondStone, (x, z, i) =>
                FrondFrond(x, z, i) >= 0 ? FROND_GREEN
                : FrondCoreCell(x, z, i) ? FROND_CORE
                : FrondStone(x, z, i) ? FROND_STONE[colour[FrondPatch(x, z, i)]]
                : FROND_GREEN);
        }
    }
}
