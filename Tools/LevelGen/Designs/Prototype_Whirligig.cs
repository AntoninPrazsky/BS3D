using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>The whirligig</b> (#1389), a prototype in no set, drawn for Trapeze's place in the Big Top: four striped sails that
    /// swirl round an empty middle, each slung from the glass by its gold hem and by a white rope from its toe.
    /// </summary>
    internal static partial class Program
    {
        //WHAT IT IS FOR. The owner dropped Cymbals, the last prototype for this place, because it had no tension, a middle that
        //was hard to hit and an ending that was cleaning up the ceiling (levelgen-design-lessons.md, "A ball cut into hung
        //plates"). So here the danger is the largest thing in sight: the gold hem runs down the outer edge of a sail almost to
        //its toe, and a shot at it lets the broad end go. The sail swings down on its rope as a striped tongue beside the gun,
        //to 1.1 under the line, and back over it; once the glass has come down it stays under. Any stripe of it but the toe, or
        //the rope, then brings it back over (the toe's shot sends it to 1.6 under).
        //
        //HOW LONG A PART HANGS IS WHAT MAKES IT FAIR. The line stands 13.2 units under the top course as the level is loaded,
        //and a sail is held at the glass at both ends, so with one end gone it reaches the line and little further: before the
        //glass has stepped none of the 324 pairs of cuts drops anything more than 1.2 under it (1.6 on one sail hung alone),
        //and none loses with no shot fired in answer. A part held at a low point falls by its whole length from there.
        //
        //ONE COLOUR, ONE MEANING. Gold is the edge and white the rope; the stripes are a warm pair on two opposite sails and a
        //cool pair on the other two. With the ropes in gold too the middle read as a tangle, and the player who aims high met
        //1.2 close calls a deal instead of 3.9. The yoke, the one row of gold that crosses a sail close under the glass, is
        //what makes the hem's shot free the broad end; what stays on the glass over it is one piece of 22 balls.
        //
        //THE SPRING IS 24 Hz AND NOT SOFTER: hung as drawn the widest socket stands 0.050 of a ball open, the limit; an
        //earlier drawing of the same sails read 0.079 at 20 Hz. With one hem gone it is 0.073, with all four 0.085.
        //
        //THE GLASS EVERY FIVE. Over 96 deals nobody tuned against, at 33 shots (the model players LevelGen's --person was made
        //from, on deals it does not play), the player who aims by eye loses 5 at the line and the one who takes the largest cut
        //4, with 5.7 and 3.9 close calls a deal; Maypole, at its own 36 shots and every seven, 8 and 2, with 3.6 and 1.4. One
        //who never looks at the line loses 20. With the glass every four the first two lose 12 and 5.

        private const byte WHIRL_GRID = 19;
        private const byte WHIRL_DEPTH = 14;

        //The sail's middle line: how far from the axis at the glass and at the toe, how far round, how deep
        private const double WHIRL_OUT = 6.8, WHIRL_IN = 4.2, WHIRL_SWEEP = 124, WHIRL_DROP = 8.3;

        //Half the sail's width: on the glass, at its widest, at the toe
        private const double WHIRL_CORNER = 2.3, WHIRL_BELLY = 2.75, WHIRL_TOE = 1.3;

        //How far the sail is pitched off the bowl its line lies on, scooping outward, in degrees; half its thickness
        private const double WHIRL_PITCH_TOP = -15, WHIRL_PITCH = -45;
        private const double WHIRL_THICK_TOP = 0.85, WHIRL_THICK = 0.72;

        //The hem's width at the glass and at the toe, and the last course it runs to: the last stripe and the toe stand clear
        //under it, so with the rope gone either colour drops the toe
        private const double WHIRL_HEM = 1.6, WHIRL_HEM_LOW = 1.1;
        private const int WHIRL_HEM_END = 8;

        //How far along the sail the piece reaches that stays on the glass, and its edge's slant
        private const double WHIRL_ROOT = 0.26, WHIRL_SLANT = 0.045;

        //The courses, counted from the glass, that part the stripes: the one the first ends on, then those on which each next one
        //starts; the last is the toe
        private static readonly int[] WHIRL_STRIPES = { 4, 5, 6, 7, 8, 10 };

        //The rope: where it meets the glass (distance from the axis, bearing), how far its middle is drawn inwards, half its thickness
        private const double WHIRL_ROPE_TOP = 2.2, WHIRL_ROPE_AT = 90, WHIRL_ROPE_IN = 1.0, WHIRL_ROPE = 0.78;

        //The farthest a cell may stand from the axis along x or z
        private const double WHIRL_REACH = 7.5;

        //What a cell of a sail is: a stripe counted from the glass (0 the piece that stays on it, 6 the toe), its hem or its rope
        private const int WHIRL_HEM_PART = 7, WHIRL_ROPE_PART = 8;

        private static Dictionary<(int, int, int), (int Sail, int Part)> _whirlCells;

        private static Design Whirligig() => new()
        {
            File = "Whirligig.json",
            Name = "Whirligig",
            Grid = WHIRL_GRID,
            Depth = WHIRL_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 24f, Damping = 0.6f },
            Shots = 33,
            CeilingStep = 5,
            OccupiedBlock = (x, z, i, d) => WhirlCells().ContainsKey((x, z, i)),
            BlockColour = (x, z, i) =>
            {
                (int sail, int part) = WhirlCells()[(x, z, i)];
                bool even = part % 2 == 0;
                return part switch
                {
                    WHIRL_HEM_PART => BallType.Type7,                                       //yellow
                    WHIRL_ROPE_PART => BallType.Type4,                                      //white
                    _ => sail % 2 == 0 ? (even ? BallType.Type1 : BallType.Type6)           //red, magenta
                                       : (even ? BallType.Type3 : BallType.Type5),          //blue, cyan
                };
            },
        };

        /// <summary>The four sails, one drawn and turned by quarters, in the layout's own indices.</summary>
        private static Dictionary<(int, int, int), (int Sail, int Part)> WhirlCells()
        {
            if (_whirlCells != null) return _whirlCells;

            Dictionary<(int, int, int), (int, int)> cells = new();
            foreach (((int x2, int z2, int k), int part) in WhirlSail())
            {
                (int X2, int Z2) at = (x2, z2);
                for (int sail = 0; sail < 4; sail++, at = (-at.Z2, at.X2))
                {
                    //The emitter's centred offsets read backwards (Centred): twice the offset, so that a cell is whole numbers
                    int i = WHIRL_DEPTH - 1 - k, shift = i % 2;
                    cells.Add(((at.X2 + WHIRL_GRID - shift) / 2, (at.Z2 + WHIRL_GRID - shift) / 2, i), (sail, part));
                }
            }

            return _whirlCells = cells;
        }

        /// <summary>
        /// One sail as twice a cell's offsets from the axis and its course counted from the glass, with what the cell is. The
        /// middle line sweeps down a bowl; a cell belongs to the sail by how far it stands from the line along it, across the
        /// sail and through it. The rope is a bow from the toe back to the glass inside.
        /// </summary>
        private static Dictionary<(int X2, int Z2, int K), int> WhirlSail()
        {
            const int N = 100;
            double[][] line = new double[N + 1][];
            double[] length = new double[N + 1];
            for (int j = 0; j <= N; j++)
            {
                double t = j / (double)N, a = double.DegreesToRadians(WHIRL_SWEEP * t);
                double r = WHIRL_OUT + (WHIRL_IN - WHIRL_OUT) * Math.Pow(t, 1.3);
                line[j] = new[] { r * Math.Cos(a), WHIRL_DROP * Math.Pow(t, 1.5), r * Math.Sin(a) };
                if (j > 0) length[j] = length[j - 1] + WhirlDistance(line[j - 1], line[j]);
            }

            //The frame along the line: its way, across the sail (away from the hem) and through it
            double[][] ways = new double[N + 1][], acrosses = new double[N + 1][], throughs = new double[N + 1][];
            for (int j = 0; j <= N; j++)
            {
                double[] way = WhirlUnit(WhirlMinus(line[Math.Min(N, j + 1)], line[Math.Max(0, j - 1)]));
                double[] outward = WhirlUnit(new[] { line[j][0], 4.0, line[j][2] });
                double along = WhirlDot(outward, way);
                outward = WhirlUnit(new[] { outward[0] - along * way[0], outward[1] - along * way[1], outward[2] - along * way[2] });
                double[] flat = WhirlCross(way, outward);
                double pitch = double.DegreesToRadians(WHIRL_PITCH_TOP + (WHIRL_PITCH - WHIRL_PITCH_TOP) * Math.Min(1, 2 * length[j] / length[N]));
                double cos = Math.Cos(pitch), sin = Math.Sin(pitch);
                ways[j] = way;
                acrosses[j] = new[] { cos * flat[0] + sin * outward[0], cos * flat[1] + sin * outward[1], cos * flat[2] + sin * outward[2] };
                throughs[j] = WhirlCross(way, acrosses[j]);
            }

            double at = double.DegreesToRadians(WHIRL_ROPE_AT);
            double[] toe = line[N], top = { WHIRL_ROPE_TOP * Math.Cos(at), 0, WHIRL_ROPE_TOP * Math.Sin(at) };
            double[] middle = { (toe[0] + top[0]) / 2, (toe[1] + top[1]) / 2, (toe[2] + top[2]) / 2 };
            double drawn = 1 - WHIRL_ROPE_IN / Math.Sqrt(middle[0] * middle[0] + middle[2] * middle[2]);
            middle[0] *= drawn;
            middle[2] *= drawn;

            Dictionary<(int X2, int Z2, int K), int> cells = new();
            int reach = (int)(2 * WHIRL_REACH);
            for (int k = 0; k < WHIRL_DEPTH; k++)
                for (int x2 = -reach; x2 <= reach; x2++)
                    for (int z2 = -reach; z2 <= reach; z2++)
                    {
                        //Whole offsets on an even course, a half over on an odd one
                        if ((x2 & 1) != k % 2 || (z2 & 1) != k % 2) continue;

                        double[] p = { x2 / 2.0, k * Math.Sqrt(0.5), z2 / 2.0 };
                        int j = 0;
                        for (int n = 1; n <= N; n++)
                            if (WhirlDistance(line[n], p) < WhirlDistance(line[j], p)) j = n;

                        double s = length[j] / length[N];
                        double[] d = WhirlMinus(p, line[j]);
                        double side = -WhirlDot(d, acrosses[j]);         //across the sail, the hem's edge over 0
                        double width = Math.Max(s < 0.5 ? WHIRL_CORNER : WHIRL_TOE, WHIRL_BELLY * Math.Pow(Math.Max(0, Math.Sin(Math.PI * s)), 0.8));
                        double thick = WHIRL_THICK_TOP + (WHIRL_THICK - WHIRL_THICK_TOP) * Math.Min(1, 2.5 * s);

                        if (Math.Abs(WhirlDot(d, ways[j])) <= 0.35 && Math.Abs(side) <= width && Math.Abs(WhirlDot(d, throughs[j])) <= thick)
                            cells[(x2, z2, k)] = k <= WHIRL_HEM_END && side > width - (WHIRL_HEM + (WHIRL_HEM_LOW - WHIRL_HEM) * s) ? WHIRL_HEM_PART
                                : s - WHIRL_SLANT * side < WHIRL_ROOT ? 0
                                : Math.Max(1, WHIRL_STRIPES.Count(course => k >= course));
                        else
                        {
                            (double far, double up) = WhirlRope(p, toe, middle, top);
                            if (far < WHIRL_ROPE && up > 0) cells[(x2, z2, k)] = WHIRL_ROPE_PART;
                        }
                    }

            //The yoke: the row of balls under the piece that stays on the glass, across the whole sail
            foreach ((int X2, int Z2, int K) q in cells.Keys.ToArray())
                if (cells[q] != 0 && cells[q] != WHIRL_ROPE_PART && WhirlNeighbours(q).Any(u => cells.TryGetValue(u, out int part) && part == 0))
                    cells[q] = WHIRL_HEM_PART;

            //The rope keeps a free cell from the other three sails
            HashSet<(int, int, int)> others = new();
            foreach (((int x2, int z2, int k), int part) in cells)
                if (part != WHIRL_ROPE_PART)
                {
                    others.Add((-z2, x2, k));
                    others.Add((-x2, -z2, k));
                    others.Add((z2, -x2, k));
                }
            foreach ((int X2, int Z2, int K) q in cells.Keys.ToArray())
                if (cells[q] == WHIRL_ROPE_PART && (others.Contains(q) || WhirlNeighbours(q).Any(others.Contains))) cells.Remove(q);

            //No ball on fewer than three others
            while (true)
            {
                (int, int, int)[] loose = cells.Keys.Where(q => WhirlNeighbours(q).Count(cells.ContainsKey) < 3).ToArray();
                if (loose.Length == 0) return cells;
                foreach ((int, int, int) q in loose) cells.Remove(q);
            }
        }

        /// <summary>How far a point stands from the rope, a bow of two straight pieces, and how far up it from the toe (0 to 1).</summary>
        private static (double Far, double Up) WhirlRope(double[] p, params double[][] points)
        {
            (double Far, double Up) best = (double.MaxValue, 0);
            for (int n = 0; n < points.Length - 1; n++)
            {
                double[] a = points[n], run = WhirlMinus(points[n + 1], a);
                double t = Math.Clamp(WhirlDot(WhirlMinus(p, a), run) / WhirlDot(run, run), 0, 1);
                double far = WhirlDistance(p, new[] { a[0] + t * run[0], a[1] + t * run[1], a[2] + t * run[2] });
                if (far < best.Far - 1e-9) best = (far, (n + t) / (points.Length - 1));
            }
            return best;
        }

        /// <summary>The twelve cells one touches: four on its own course and four on each course beside it, in twice the offsets.</summary>
        private static IEnumerable<(int X2, int Z2, int K)> WhirlNeighbours((int X2, int Z2, int K) q)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                yield return (q.X2 + 2 * side, q.Z2, q.K);
                yield return (q.X2, q.Z2 + 2 * side, q.K);
                for (int turn = -1; turn <= 1; turn += 2)
                {
                    yield return (q.X2 + side, q.Z2 + turn, q.K - 1);
                    yield return (q.X2 + side, q.Z2 + turn, q.K + 1);
                }
            }
        }

        private static double[] WhirlMinus(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        private static double WhirlDot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        private static double WhirlDistance(double[] a, double[] b) => Math.Sqrt(WhirlDot(WhirlMinus(a, b), WhirlMinus(a, b)));

        private static double[] WhirlCross(double[] a, double[] b) =>
            new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };

        private static double[] WhirlUnit(double[] a)
        {
            double length = Math.Sqrt(WhirlDot(a, a));
            return new[] { a[0] / length, a[1] / length, a[2] / length };
        }
    }
}
