using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>The twine</b> (#1389), a prototype in no set, drawn for the second half of the Big Top: two large hoops woven through
    /// one another, a warm one of red and orange and a cool one of blue and cyan.
    /// </summary>
    internal static partial class Program
    {
        //TWO HOOPS AND NOTHING ELSE. Each touches the glass at two opposite crests and hangs between them in two deep swags, a
        //quarter of a turn from the other hoop's. In an earlier drawing the hoops touched where they cross, and after the worst two
        //cuts what was shot loose hung on as a chain of swags that no next shot brought back over the line. Here one passes outside
        //and the other inside by turns, a free cell between, so a swag hangs from its own two ends and never from the other hoop.
        //
        //WHAT THE COLOURS SAY. A leg is two strands. The inner one, the KEY, runs from the glass to the foot and closes the whole
        //cord there: the belly hangs on the two keys. The outer one, the COVER, holds only itself. The belly is five bands, by
        //turns in the hoop's two colours. A key or an upper band shot, the swag swings down and hangs on end, 1.3 over the line
        //at the least before the glass has stepped; the other leg's cover gone as well, it is up to 1.9 under. Then a band
        //above the low end, or the other key, brings it back, in either of the hoop's colours.
        //
        //THE ENDING IS THE LEGS. One of the owner's complaints about Cymbals was that it ended in shooting white bits off the
        //ceiling, and another earlier drawing of this level, its hoops lined in gold and its crests flat arcs along the glass, ended
        //the same way. Nothing here lies on the glass alone: every group that touches it is a whole leg long, so the last strands
        //still hang low. The covers are what makes it last: they are the largest groups and drop nothing but themselves, and the
        //player who always takes the largest cut needs 20 shots, where the lined drawing took 15.
        //
        //NO THIRD COLOUR. The gold kept long parts hanging, and in it warm and cool ran together at the bellies. Four colours, and
        //each has 9 groups and 123 balls.
        //
        //THE GLASS EVERY FIVE, NOT FOUR. Over 192 deals the drawing was not tuned on, at 31 shots (the model players LevelGen's
        //--person was made from, on deals it does not play), the player who aims by eye loses 1 at the line, the one who takes the
        //largest cut 7 and one who never looks at the line 9; every four shots, 12, 12 and 37, for less than one close call a deal
        //more.

        private const byte TWINE_GRID = 19;
        private const byte TWINE_DEPTH = 14;

        //A hoop's distance from the axis, and how far out of it one hoop passes outside the other, and in of it inside
        private const double TWINE_RADIUS = 6.3, TWINE_WEAVE = 1.5;

        //A swag: half the angle it hangs through, how deep, how full its curve is (2 a parabola), and the depth of what runs
        //along the glass on either side of it
        private const double TWINE_SPAN = 57, TWINE_DROP = 7.8, TWINE_ROUND = 2.2, TWINE_TOP = 0.1;

        //Half the cord's thickness: a leg, the belly, and along the glass (up, and across)
        private const double TWINE_CORD = 1.0, TWINE_BELLY = 1.1, TWINE_CREST_UP = 0.6, TWINE_CREST_ACROSS = 1.05;

        //How far down a leg the key and the cover reach from where the leg leaves the glass, along the cord; how far back along
        //the glass the key begins
        private const double TWINE_KEY = 7.9, TWINE_COVER = 6.7, TWINE_LAP = 0.8;

        //What a cell of a swag is: a band of the belly (0 to 4, from one foot to the other), the key or the cover of a leg
        private const int TWINE_BANDS = 5, TWINE_KEY_PART = 5, TWINE_COVER_PART = 6;

        //The farthest a cell may stand from the axis along x or z
        private const double TWINE_REACH = 7.5;

        private static Dictionary<(int, int, int), (int Swag, int Part)> _twineCells;

        private static Design Twine() => new()
        {
            File = "Twine.json",
            Name = "Twine",
            Grid = TWINE_GRID,
            Depth = TWINE_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 26f, Damping = 0.6f },
            Shots = 31,
            CeilingStep = 5,
            OccupiedBlock = (x, z, i, d) => TwineCells().ContainsKey((x, z, i)),
            BlockColour = (x, z, i) =>
            {
                (int swag, int part) = TwineCells()[(x, z, i)];

                //The keys wear the one colour, the covers the other and the bands take turns; a hoop's second swag has them
                //exchanged, so that two colours meet at every crest and no shot takes both sides of it
                bool first = (part == TWINE_COVER_PART || (part < TWINE_BANDS && part % 2 == 0)) == (swag < 2);
                return swag % 2 == 0 ? (first ? BallType.Type1 : BallType.Type9)            //red, orange
                                     : (first ? BallType.Type3 : BallType.Type5);           //blue, cyan
            },
        };

        /// <summary>The four swags, one drawn and turned by quarters, in the layout's own indices: 0 and 2 are the warm hoop.</summary>
        private static Dictionary<(int, int, int), (int Swag, int Part)> TwineCells()
        {
            if (_twineCells != null) return _twineCells;

            Dictionary<(int, int, int), (int, int)> cells = new();
            foreach (((int x2, int z2, int k), int part) in TwineSwag())
            {
                (int X2, int Z2) at = (x2, z2);
                for (int swag = 0; swag < 4; swag++, at = (-at.Z2, at.X2))
                {
                    //The emitter's centred offsets read backwards (Centred): twice the offset, so that a cell is whole numbers
                    int i = TWINE_DEPTH - 1 - k, shift = i % 2;
                    cells.Add(((at.X2 + TWINE_GRID - shift) / 2, (at.Z2 + TWINE_GRID - shift) / 2, i), (swag, part));
                }
            }

            return _twineCells = cells;
        }

        /// <summary>
        /// One swag, half a hoop from the middle of one crest to the middle of the next, as twice a cell's offsets from the axis
        /// and its course counted from the glass, with what the cell is. A cell belongs to the cord by how far it stands from
        /// its line, up and across, as a share of its thickness there.
        /// </summary>
        private static Dictionary<(int X2, int Z2, int K), int> TwineSwag()
        {
            const int N = 240;
            double[] xs = new double[N + 1], ys = new double[N + 1], zs = new double[N + 1], ways = new double[N + 1];
            double start = 0, end = 0;
            for (int j = 0; j <= N; j++)
            {
                double degrees = 180.0 * j / N - 90, a = double.DegreesToRadians(degrees);
                double r = TWINE_RADIUS + TWINE_WEAVE * Math.Sin(2 * a);
                xs[j] = r * Math.Cos(a);
                ys[j] = TWINE_TOP + TWINE_DROP * Math.Max(0, 1 - Math.Pow(Math.Abs(degrees / TWINE_SPAN), TWINE_ROUND));
                zs[j] = r * Math.Sin(a);
                if (j > 0) ways[j] = ways[j - 1] + TwineLength(xs[j] - xs[j - 1], ys[j] - ys[j - 1], zs[j] - zs[j - 1]);
                if (degrees <= -TWINE_SPAN) start = ways[j];
                if (degrees <= TWINE_SPAN) end = ways[j];
            }
            double low = start + TWINE_KEY, high = end - TWINE_KEY;     //the belly's two ends, along the cord

            Dictionary<(int X2, int Z2, int K), int> cells = new();
            int reach = (int)(2 * TWINE_REACH);
            for (int k = 0; k < TWINE_DEPTH; k++)
                for (int x2 = 0; x2 <= reach; x2++)
                    for (int z2 = -reach; z2 <= reach; z2++)
                    {
                        //Whole offsets on an even course, a half over on an odd one; and this swag's half of the plan alone
                        if ((x2 & 1) != k % 2 || (z2 & 1) != k % 2 || (x2 == 0 && z2 >= 0)) continue;

                        double x = x2 / 2.0, y = k * Math.Sqrt(0.5), z = z2 / 2.0;
                        double far = double.MaxValue, dx = 0, dy = 0, dz = 0, way = 0;
                        bool crest = false;
                        for (int j = 0; j < N; j++)
                        {
                            double ax = xs[j + 1] - xs[j], ay = ys[j + 1] - ys[j], az = zs[j + 1] - zs[j];
                            double t = Math.Clamp(((x - xs[j]) * ax + (y - ys[j]) * ay + (z - zs[j]) * az) / (ax * ax + ay * ay + az * az), 0, 1);
                            double ex = x - xs[j] - t * ax, ey = y - ys[j] - t * ay, ez = z - zs[j] - t * az;
                            double distance = TwineLength(ex, ey, ez);
                            if (distance >= far - 1e-9) continue;
                            (far, dx, dy, dz) = (distance, ex, ey, ez);
                            way = ways[j] + t * (ways[j + 1] - ways[j]);
                            crest = ys[j] < TWINE_TOP + 0.02;
                        }

                        bool belly = way >= low && way < high;
                        double across = (dx * x + dz * z) / Math.Sqrt(x * x + z * z);       //outward from the axis
                        double up = Math.Sqrt(Math.Max(0, far * far - across * across));
                        double tall = crest ? TWINE_CREST_UP : belly ? TWINE_BELLY : TWINE_CORD;
                        double wide = crest ? TWINE_CREST_ACROSS : tall;
                        if (TwineLength(up / tall, across / wide, 0) >= 1) continue;

                        //The key is the leg's inner strand and closes the whole cord under the cover's end
                        double down = way < low ? way - start : end - way;
                        cells[(x2, z2, k)] = belly ? Math.Min(TWINE_BANDS - 1, (int)((way - low) / (high - low) * TWINE_BANDS))
                            : down > TWINE_COVER || (across <= 0 && down > -TWINE_LAP) ? TWINE_KEY_PART
                            : TWINE_COVER_PART;
                    }

            return cells;
        }

        private static double TwineLength(double x, double y, double z) => Math.Sqrt(x * x + y * y + z * z);
    }
}
