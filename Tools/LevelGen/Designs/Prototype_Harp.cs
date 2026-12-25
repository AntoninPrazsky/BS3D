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
    /// <b>The harp</b> (#1389), a prototype in no set, drawn for Footbridge's place in the Big Top: one ribbon that winds down
    /// round an empty middle, cut by air into five lengths, each slung from the glass on three strings.
    /// </summary>
    internal static partial class Program
    {
        //THE DANGER IS THE SECOND STRING OF A LENGTH, and the player chooses it. With one string gone a length only sags: no single
        //cut brings anything nearer the line than 2.2 before the glass has stepped. With two gone it hangs on the third. On its
        //middle string it droops to both sides and stays 1.7 over the line at the least; on an end string it swings down on end. Of
        //the 630 pairs of cuts those ten, the middle string and one beside it, are the only ones that come within a ball of the
        //line: seven go under it, by 1.9 at most, and none is lost with no shot fired in answer, nor is any of the 398 third cuts
        //tried after the worst pairs.
        //
        //WHAT SAVES. The last string drops the length, and so does cutting it through. A string runs on along the ribbon's outer
        //edge, half the way to the next one, and the two are one group: the edge goes with its string, and any band there then parts
        //the ribbon. Where the edge still stands a band shot away parts nothing, so the place counts and not the colour alone. Of the 47
        //states measured under the line 18 were tried with every next cut: until the glass has stepped four times each has a saving
        //one in two colours or more; after four steps one of them has none, after five steps five.
        //
        //THE HIGHER A LENGTH HANGS THE LONGER IT IS, 11.3 balls at the top and 5.8 at the foot, because on end it reaches down by
        //its string and itself together. So every one of the five comes to about the line, and lower with each step of the glass: the
        //danger grows towards the end. Up to the third step eleven pairs at most go under, at the fourth about a hundred.
        //
        //THE COLOURS. The strings and their edge are one warm line, yellow, orange and red, over a ribbon banded blue and cyan. The
        //order moves on by one from length to length: the string that is safe to leave, the middle one, is another colour in each
        //neighbour, and every string colour the gun deals can save somewhere.
        //
        //THE GLASS EVERY FOUR, oftener than the usual fifth of the budget. The player who never looks at the line (the model players
        //LevelGen's --person was made from, on 288 deals it does not play, at 32 shots) loses 63 with it every five, the share he
        //loses to Whirligig (41 of 192), and this level is for a later place; every four he loses 84, and the player who aims by eye
        //14. THE BUDGET is the play probe's median of 30 over 16 deals, and three.
        //
        //THE SPRING IS 24 Hz: hung as drawn the widest socket stands 0.023 of a ball open, with two strings gone from every length
        //0.075.
        //
        //IT SWAYS AS IT OPENS, with the game's opening spring and without it alike. The two lowest lengths come to rest 2.0 from where
        //they are drawn (a sail of Whirligig 1.3), and after twelve seconds still swing up to 1.5 from there (0.6): they are the
        //shortest and the flattest, and their weight hangs inside the strings, which hold them by the outer edge.

        private const byte HARP_GRID = 19;
        private const byte HARP_DEPTH = 14;

        //The ribbon's outer edge: the bearing it starts from and how far it winds, in degrees; its distance from the axis at the
        //start and from HARP_GROWN of the way on; its depth under the glass's course at the start and at the end
        private const double HARP_START = 66, HARP_TURN = 435;
        private const double HARP_RADIUS = 6, HARP_RADIUS_LOW = 7.5, HARP_GROWN = 0.5;
        private const double HARP_EDGE = 1.9, HARP_EDGE_LOW = 8.2;

        //How steeply the ribbon falls inwards from that edge, in degrees: steep at the top and nearly flat at the end, so that one
        //sees through its middle and the low strings pass outside its first round
        private const double HARP_BANK = 45, HARP_BANK_LOW = 14;

        //Its width from half a ball outside that edge, how much of the width goes with the strings, and half its thickness (two courses)
        private const double HARP_WIDTH = 3.6, HARP_HEM = 1.0, HARP_THICK = 0.72;

        //The air between two lengths, and how far from a length's ends its outer strings stand
        private const double HARP_GAP = 0.85, HARP_INSET = 1.0;

        //How far from the place it is wanted at a string may meet the ribbon, and the farthest a cell may stand from the axis along
        //x or z, twice over
        private const double HARP_ASTRAY = 1.6;
        private const int HARP_REACH2 = 15;

        //The ribbon's line in so many steps
        private const int HARP_STEPS = 900;

        //Every length of ribbon from the top: how long, how many bands, and its strings' colours from its higher end to its lower
        private static readonly (double Length, int Bands, BallType[] Strings)[] HARP_LENGTHS =
        {
            (11.3, 5, new[] { BallType.Type7, BallType.Type9, BallType.Type1 }),        //yellow, orange, red
            (9.4, 5, new[] { BallType.Type9, BallType.Type1, BallType.Type7 }),
            (7.9, 4, new[] { BallType.Type1, BallType.Type7, BallType.Type9 }),
            (6.7, 4, new[] { BallType.Type7, BallType.Type9, BallType.Type1 }),
            (5.8, 3, new[] { BallType.Type9, BallType.Type1, BallType.Type7 }),
        };

        //What a cell is, one number: the length it belongs to in tens, and in it a band (from 0) or a string with its edge (from
        //HARP_STRING). Every part is one group of the level
        private const int HARP_PARTS = 10, HARP_STRING = 5;

        private static Dictionary<(int, int, int), int> _harpCells;

        private static Design Harp() => new()
        {
            File = "Harp.json",
            Name = "Harp",
            Grid = HARP_GRID,
            Depth = HARP_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 24f, Damping = 0.6f },
            Shots = 33,
            CeilingStep = 4,
            OccupiedBlock = (x, z, i, d) => HarpCells().ContainsKey((x, z, i)),
            BlockColour = (x, z, i) =>
            {
                int part = HarpCells()[(x, z, i)], length = part / HARP_PARTS, within = part % HARP_PARTS;
                if (within >= HARP_STRING) return HARP_LENGTHS[length].Strings[within - HARP_STRING];

                //The bands take turns down the whole ribbon, across the air between two lengths too
                int band = HARP_LENGTHS.Take(length).Sum(l => l.Bands) + within;
                return band % 2 == 0 ? BallType.Type3 : BallType.Type5;                 //blue, cyan
            },
        };

        /// <summary>The whole level in the layout's own indices, with the part each cell belongs to.</summary>
        private static Dictionary<(int, int, int), int> HarpCells()
        {
            if (_harpCells != null) return _harpCells;

            (double Angle, double Radius, double Depth, double Way)[] line = HarpLine();
            Dictionary<(int X2, int Z2, int K), int> parts = HarpRibbon(line);

            double start = 0;
            for (int n = 0; n < HARP_LENGTHS.Length; n++)
            {
                (double length, _, BallType[] strings) = HARP_LENGTHS[n];
                for (int s = 0; s < strings.Length; s++)
                {
                    double way = start + HARP_INSET + (length - 2 * HARP_INSET) * s / (strings.Length - 1);
                    int part = n * HARP_PARTS + HARP_STRING + s;
                    foreach ((int, int, int) q in HarpString(parts, part, line.MinBy(p => Math.Abs(p.Way - way)))) parts[q] = part;
                }
                start += length + HARP_GAP;
            }

            HarpAir(parts);

            //No band's ball on fewer than four of its own length's: loose ends hang ragged under the inner edge, and they are what
            //sinks as the level opens
            while (true)
            {
                (int, int, int)[] loose = parts.Keys.Where(q => !HarpIsString(parts[q])
                    && WhirlNeighbours(q).Count(u => parts.TryGetValue(u, out int part) && HarpOneLength(part, parts[q])) < 4).ToArray();
                if (loose.Length == 0) break;
                foreach ((int, int, int) q in loose) parts.Remove(q);
            }

            Dictionary<(int, int, int), int> cells = new();
            foreach (((int x2, int z2, int k), int part) in parts)
            {
                //The emitter's centred offsets read backwards (Centred), twice the offset so that a cell is whole numbers; and the
                //level half a turn round, so that it opens on its clearest side
                int i = HARP_DEPTH - 1 - k, shift = i % 2;
                cells.Add(((HARP_GRID - shift - x2) / 2, (HARP_GRID - shift - z2) / 2, i), part);
            }

            return _harpCells = cells;
        }

        /// <summary>The ribbon's outer edge: the angle wound, the distance from the axis, the depth, and the way along the ribbon's middle.</summary>
        private static (double Angle, double Radius, double Depth, double Way)[] HarpLine()
        {
            //How far inside its outer edge the ribbon's middle runs
            double inside = HARP_WIDTH / 2 * Math.Cos(double.DegreesToRadians((HARP_BANK + HARP_BANK_LOW) / 2));

            var line = new (double Angle, double Radius, double Depth, double Way)[HARP_STEPS + 1];
            for (int j = 0; j <= HARP_STEPS; j++)
            {
                double f = j / (double)HARP_STEPS;
                line[j] = (f * double.DegreesToRadians(HARP_TURN), HARP_RADIUS + (HARP_RADIUS_LOW - HARP_RADIUS) * Math.Min(1, f / HARP_GROWN),
                    HARP_EDGE + (HARP_EDGE_LOW - HARP_EDGE) * f, 0);
                if (j == 0) continue;

                (double angle, double radius, double depth, double way) = line[j - 1];
                double round = ((radius + line[j].Radius) / 2 - inside) * (line[j].Angle - angle), down = line[j].Depth - depth, wider = line[j].Radius - radius;
                line[j].Way = way + Math.Sqrt(round * round + down * down + wider * wider);
            }
            return line;
        }

        /// <summary>
        /// The five lengths, without their strings, as twice a cell's offsets from the axis and its course counted from the glass,
        /// with the part each cell belongs to: by how far it stands across the banked ribbon from its outer edge, and through it.
        /// </summary>
        private static Dictionary<(int X2, int Z2, int K), int> HarpRibbon((double Angle, double Radius, double Depth, double Way)[] line)
        {
            double turn = double.DegreesToRadians(HARP_TURN);
            Dictionary<(int X2, int Z2, int K), int> parts = new();
            for (int k = 0; k < HARP_DEPTH; k++)
                for (int x2 = -HARP_REACH2; x2 <= HARP_REACH2; x2++)
                    for (int z2 = -HARP_REACH2; z2 <= HARP_REACH2; z2++)
                    {
                        //Whole offsets on an even course, a half over on an odd one
                        if ((x2 & 1) != k % 2 || (z2 & 1) != k % 2) continue;

                        double x = x2 / 2.0, y = k * Math.Sqrt(0.5), z = z2 / 2.0, far = Math.Sqrt(x * x + z * z);
                        double first = (Math.Atan2(z, x) - double.DegreesToRadians(HARP_START)) % Math.Tau;
                        if (first < 0) first += Math.Tau;

                        //The ribbon passes a bearing once or twice; its last length runs on a little past the line's end
                        for (double angle = first; angle <= turn + 0.25; angle += Math.Tau)
                        {
                            (double at, double radius, double depth, double way) = line[Math.Min(HARP_STEPS, (int)Math.Round(angle / turn * HARP_STEPS))];
                            double bank = double.DegreesToRadians(HARP_BANK + (HARP_BANK_LOW - HARP_BANK) * angle / turn);
                            double inwards = radius - far, down = y - depth;
                            double across = inwards * Math.Cos(bank) + down * Math.Sin(bank), through = down * Math.Cos(bank) - inwards * Math.Sin(bank);
                            if (across < -0.5 || across > HARP_WIDTH - 0.5 || Math.Abs(through) > HARP_THICK) continue;

                            double along = way + (angle - at) * radius;
                            for (int n = 0; n < HARP_LENGTHS.Length && along >= 0; along -= HARP_LENGTHS[n].Length + HARP_GAP, n++)
                            {
                                (double length, int bands, BallType[] strings) = HARP_LENGTHS[n];
                                if (along > length) continue;

                                bool edge = across < HARP_HEM - 0.5;
                                int count = edge ? strings.Length : bands;
                                parts[(x2, z2, k)] = n * HARP_PARTS + (edge ? HARP_STRING : 0) + Math.Min(count - 1, (int)(along / length * count));
                            }
                        }
                    }

            //A band's ball with more neighbours in the next band goes over to it, so that the bands' edges run clean
            foreach ((int X2, int Z2, int K) q in parts.Keys.OrderBy(q => q).ToArray())
            {
                if (HarpIsString(parts[q])) continue;

                int[] beside = WhirlNeighbours(q).Where(parts.ContainsKey).Select(u => parts[u])
                    .Where(part => !HarpIsString(part) && HarpOneLength(part, parts[q])).ToArray();
                if (beside.Length == 0) continue;

                IGrouping<int, int> most = beside.GroupBy(part => part).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First();
                if (most.Count() > beside.Count(part => part == parts[q])) parts[q] = most.Key;
            }

            return parts;
        }

        private static bool HarpIsString(int part) => part % HARP_PARTS >= HARP_STRING;

        private static bool HarpOneLength(int part, int other) => part / HARP_PARTS == other / HARP_PARTS;

        /// <summary>
        /// The cells of one string: single file from the glass straight down to its own stretch of the ribbon's edge, near the
        /// place it is wanted at and clear of everything else.
        /// </summary>
        private static List<(int X2, int Z2, int K)> HarpString(Dictionary<(int X2, int Z2, int K), int> parts, int part,
            (double Angle, double Radius, double Depth, double Way) wanted)
        {
            double bearing = double.DegreesToRadians(HARP_START) + wanted.Angle;
            double best = double.MaxValue;
            List<(int X2, int Z2, int K)> taken = null;

            //A string zigzags between a cell of the even courses and one of the odd: half way between two such stands a quarter of a
            //ball off a whole offset, along x and along z
            for (int x4 = -2 * HARP_REACH2 - 1; x4 <= 2 * HARP_REACH2 + 1; x4 += 2)
                for (int z4 = -2 * HARP_REACH2 - 1; z4 <= 2 * HARP_REACH2 + 1; z4 += 2)
                {
                    double dx = x4 / 4.0 - wanted.Radius * Math.Cos(bearing), dz = z4 / 4.0 - wanted.Radius * Math.Sin(bearing);
                    double astray = Math.Sqrt(dx * dx + dz * dz);
                    if (astray > HARP_ASTRAY) continue;

                    List<(int X2, int Z2, int K)> run = new();
                    bool lands = false;
                    for (int k = 0; k < HARP_DEPTH && !lands; k++)
                    {
                        (int X2, int Z2, int K) q = (HarpNearest(x4, k), HarpNearest(z4, k), k);
                        lands = parts.TryGetValue(q, out int there);
                        if ((lands && there != part) || Math.Max(Math.Abs(q.X2), Math.Abs(q.Z2)) > HARP_REACH2)
                        {
                            lands = false;
                            break;
                        }
                        run.Add(q);
                    }
                    if (!lands) continue;

                    //Nothing of another length beside it, little of its own but the edge it holds
                    int other = 0, own = 0, held = 0;
                    foreach ((int, int, int) u in run.SkipLast(1).SelectMany(WhirlNeighbours))
                    {
                        if (!parts.TryGetValue(u, out int touched)) continue;
                        if (touched == part) held++;
                        else if (HarpOneLength(touched, part)) own++;
                        else other++;
                    }

                    double score = astray + 3 * other + 0.15 * own - 0.12 * held;
                    if (score < best) (best, taken) = (score, run);
                }

            return taken ?? throw new InvalidOperationException($"Harp: no clear way from the glass to part {part}");
        }

        /// <summary>Twice the offset of the cell of course <paramref name="k"/> nearest a line that stands <paramref name="at4"/> quarters off the axis.</summary>
        private static int HarpNearest(int at4, int k) => k % 2 == 0 ? 2 * (int)Math.Floor((at4 + 2) / 4.0) : 2 * (int)Math.Floor(at4 / 4.0) + 1;

        /// <summary>
        /// A free cell wherever two lengths still touch, so that none ever hangs from the next: the ball that touches the most of
        /// the other goes first, and never one of a string's single file.
        /// </summary>
        private static void HarpAir(Dictionary<(int X2, int Z2, int K), int> parts)
        {
            HashSet<(int, int, int)> file = parts.Keys.Where(q => HarpIsString(parts[q]) && WhirlNeighbours(q).Count(parts.ContainsKey) <= 3).ToHashSet();
            while (true)
            {
                ((int, int, int) Cell, int Touching)[] bad = parts.Keys.Where(q => !file.Contains(q))
                    .Select(q => (q, WhirlNeighbours(q).Count(u => parts.TryGetValue(u, out int part) && !HarpOneLength(part, parts[q]))))
                    .Where(b => b.Item2 > 0).OrderByDescending(b => b.Item2).ThenBy(b => b.q).ToArray();
                if (bad.Length == 0) return;
                parts.Remove(bad[0].Cell);
            }
        }
    }
}
