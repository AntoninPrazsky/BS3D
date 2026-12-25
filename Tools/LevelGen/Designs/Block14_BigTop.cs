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
    /// <b>The Big Top</b> (#690): ten levels that hang like rope, cloth and rubber in the circus tent. Its designs, and
    /// the helpers no other block's designs use; the play order is <see cref="Main"/>'s and the block's name, music and
    /// ball style are in <see cref="CampaignSet"/>'s tables, as every other block file states.
    /// </summary>
    internal static partial class Program
    {
        #region The big top (#690)

        //THE CHAPTER'S IDEA IS THE PHYSICS, the Coil's (#207) one step further. The Coil hung its machines on slender
        //links at the builder's stiff spring, so a strand swings but does not stretch; every level here states a
        //SOFTER spring of its own (Design.Softness, the level file's "softness"), so its spans sag into catenaries,
        //bounce when they are hit and ripple along their length - the owner's "rope, cloth or rubber" (#690). The
        //prototype measured why it is per level and not per chapter: a strand is springs in series, so one figure
        //that lets a sheet breathe drops a chain through the line. Each design states the spring its own shape was
        //probed at, and the sag gate hangs it at exactly that.
        //
        //EVERY SHAPE IS DRAWN ALREADY HANGING. The menu's preview and the picker hang a level still, before any
        //simulation, so a rope drawn straight would read as a rod until the level starts. A span is drawn as the
        //catenary it will settle into, and the softness then adds the bounce and the ripple round that rest pose.
        //
        //THE FRAME AND THE PARITY RULE ARE THE COIL'S (RigCentre, RigRow): every table here is in centred indices,
        //members are two cells deep in z on the field's axis rows, and a sloped member steps one column at a time so
        //it touches the next level on both parities. Layout level 0 is the bottom of a design, Depth - 1 the course
        //against the glass.

        //NO SPAN LONGER THAN SEVEN COLUMNS BETWEEN TWO ANCHORS, and it is a rule about what is LEFT. A span cut free at
        //one end swings down and hangs from the other, and a nine-column rope of the chapter's first drawing, let go of by
        //one post, would have hung most of the way to the line and stayed there - a loss no player could see coming from
        //the shot that caused it. Seven columns and the posts' own length keep any such remnant above the line with
        //the stretch the chapter's springs give it.

        /// <summary>The chapter's grid: odd, so the middle column is a cell, and wide enough for a span with posts.</summary>
        private const byte BIGTOP_GRID = 15;

        /// <summary>
        /// The chapter's field: two levels deeper than the standard, so every design hangs 1.4 units further above the
        /// death line. A soft span bounces below its rest pose when the level starts and again when it is hit, and the
        /// first probe of the chapter's spans had their bounce reaching the line inside the swing allowance at the
        /// standard depth. Deeper rather than a lower line (#690's open question): the line stays the rule the rest of
        /// the campaign plays by, and the room is bought where a level is drawn.
        /// </summary>
        private const byte BIGTOP_FIELD_LEVELS = 18;

        /// <summary>
        /// Inert: the big top replaces the sky and states its own light rig, so the dome number changes nothing. Every
        /// level names the same one anyway, so DescribeBlock has something to agree with - the Grid's practice.
        /// </summary>
        private const byte BIGTOP_SKY = 13;

        /// <summary>
        /// One big top level: the chapter's scene, music, material and the level's own spring round a drawing in
        /// centred indices (<paramref name="occupied"/> and <paramref name="colour"/> take cx, cz and the layout level).
        /// </summary>
        private static Design BigTop(string name, byte depth, int shots, int ceilingStep, float hz, float damping,
            Func<int, int, int, bool> occupied, Func<int, int, int, BallType> colour,
            Func<int, int, int, BallKind> kind = null, byte fieldLevels = FIELD_LEVELS, byte grid = BIGTOP_GRID)
        {
            Design design = new()
            {
                File = name + ".json",
                Name = name,
                Grid = grid,
                Depth = depth,
                FieldLevels = fieldLevels,
                Scene = SceneKind.Circus,
                Sky = BIGTOP_SKY,
                Music = MUSIC_BIGTOP,
                Balls = BALLS_BIGTOP,
                Softness = new SoftnessSpec { Frequency = hz, Damping = damping },
                Shots = shots,
                CeilingStep = ceilingStep,
                OccupiedBlock = (x, z, i, d) =>
                {
                    RigCentre(x, z, grid, out int cx, out int cz);
                    return occupied(cx, cz, i);
                },
                BlockColour = (x, z, i) =>
                {
                    RigCentre(x, z, grid, out int cx, out int cz);
                    return colour(cx, cz, i);
                },
            };

            if (kind != null)
            {
                design.BlockKind = (x, z, i, d) =>
                {
                    RigCentre(x, z, grid, out int cx, out int cz);
                    return kind(cx, cz, i);
                };
            }

            return design;
        }

        /// <summary>
        /// A post: a 2x2 column on the axis rows from the glass down to <paramref name="bottom"/>, standing at
        /// <paramref name="x0"/> and the column beside it outward.
        /// </summary>
        private static bool BigTopPost(int cx, int cz, int i, int x0, int bottom, int depth) =>
            RigRow(cz) && (cx == x0 || cx == x0 + Math.Sign(x0)) && i >= bottom && i <= depth - 1;

        /// <summary>
        /// Which ink a cell of a post is, 0 or 1: <b>by its row in z</b>, so each ink is one row of the post's section -
        /// cells side by side on their level and straight above one another, one connected group up the whole post on
        /// either parity. A post in two inks then takes exactly two shots to cut, and what one shot leaves is a row,
        /// two chains side by side. In one ink a post went in one shot and a level of two posts cleared in two, which
        /// the shortest-clear gate refuses.
        /// <para>
        /// ⚠ It split the posts by DIAGONAL first, the Coil's rope trick, and the review of the chapter's merge counted
        /// what that does to a post: the lattice's next level never sits at the other diagonal's offset, so one of the
        /// two inks was two separate one-cell columns - three groups a post, and two single chains of springs in
        /// series left standing once the connected ink was gone. Rows have neither fault.
        /// </para>
        /// </summary>
        private static int PostInk(int cz) => cz & 1;

        //--- 1. TWINE: two hoops woven through one another, the opener -------------------------------------------
        //In Tightrope's place since 2026-12-24 (#1389), the chapter's fourth redraw to the length target. The owner promoted it
        //after four plays (cleared in 16, 18, 20 and 18 shots of 31): "very beautiful and original. The tension is rather lower and
        //after a swing through the net the rescue is fairly easy. Whether the last hanging ropes are a threat depends on how
        //long they are. Every colour is easy to aim at. I had no feeling of cleaning up. An easier level, I would put it near the
        //start of the chapter." It was drawn for the second half: its close calls a deal are as many
        //as Whirligig's, but a player who never looks at the line loses 6 deals of 96 to it and 18 to Whirligig.
        //Tightrope (two posts and one rope between them) shipped with 76 balls and 7 groups, cleared in 6.
        //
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
        //THE BUDGET IS 25: three over the play probe's median clear of 22 (19 to 24; at 25 and every five 9 of 16 deals clear, 5
        //are lost at the line and 2 run out), and seven over the 18 the owner's four clears come to.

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
            Shots = 25,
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

        //--- 2. DRAPE: a drum with a cloth folded under it ------------------------------------------------------
        //In Hammock's place since 2026-12-23 (#1389), the chapter's first redraw to the length target. A hollow drum of
        //three tiers hung by its whole top, a cloth one ball thick under it, and a pole that stands free inside the drum
        //and pins the cloth's middle. The drum shot away from over it, the cloth folds down and hangs from the pole as a
        //tent. The owner promoted it as drawn: good to look at, fun and interesting, the sag seen to some degree in every
        //play; neither very hard nor large, so near the start of the chapter. He cleared it in 25, 19 and 17 shots of 28.
        //Hammock (a striped sheet two balls thick on eight posts) shipped with 314 balls and 23 groups, cleared in 23.
        //
        //THE OWNER'S PICTURE (2026-12-17, #1290, of the Big Top): "something hidden that starts to move once released,
        //as if something were covered with a cloth: the thing vanishes and the cloth sags".
        //
        //WHAT CAN SAG IN THIS LATTICE IS A SHEET ON ONE COURSE. A ball's neighbours on its own course are the four along
        //x and z, with no diagonal, so a flat sheet is a square mesh that shears and folds. A skin that runs across
        //courses is braced by the diagonal links between them and holds its shape (the Onion's emptied skins, #1290).
        //
        //THE FORM:
        //  - THE DRUM, a ring wall two balls thick (DRAPE_WALL_INNER to DRAPE_WALL_OUTER) from the glass down, in three
        //    tiers of DRAPE_TIER courses: eight blue and yellow blocks, eight red and white ones turned half a block
        //    against them (a brick bond), and four blue and yellow quarters against the glass.
        //  - THE POLE, a yellow column from the glass down the middle of the hollow with air all round it. Nothing of
        //    it shows until a block is gone, and one yellow ball then takes it whole.
        //  - THE CLOTH (DrapeCloth), the one course under both, in red and white squares of four: held up by the
        //    wall's lowest course all round and pinned at its middle by the pole's.
        //WHAT IT DOES (photographed in the Game, state by state): a block or two of the lowest tier gone, the cloth
        //under them is still held on three sides and by the pole and hardly moves, and the pole shows through the gap;
        //a run of three gone and its rim dips, or folds down as a flap where the pole was shot first; the whole tier
        //gone and it hangs from the pole as a tent, well under where it was drawn. Cut the pole and what hangs on it
        //falls.
        //
        //⚠ THE SPRING IS STIFF, WHERE THE CHAPTER'S ARE SOFT, AND THAT IS THE POINT. The sag is the mesh folding, not a
        //spring stretching, so nothing here needs a soft socket, and the owner's rule is that a link must look shut
        //(2026-12-02: under a twentieth of a ball). A socket opens with the inverse square of the frequency. Measured
        //with the two-tier form at 13 Hz, the chapter's stiffest: the cloth alone on the pole 0.039 of a ball, and the
        //lower ring hanging on the cloth and the pole once the tier over it was shot first 0.112, 96 sockets over a
        //twentieth. At 30 Hz the same two read 0.013 and 0.025.
        //
        //⚠ WHAT IS LEFT HANGS ON THE CLOTH'S PIN, so count it: the cloth is 84 balls and its pin is the sixteen cells
        //under the pole's foot. Whatever else can end up on the cloth (a ring whose tier above was shot first) hangs on
        //those too.
        //⚠ THE TOP TIER IS FOUR QUARTERS, NOT EIGHT BLOCKS: the last block of a tier holds everything under it, and one
        //eighth held the lower ring and the cloth by a few links (0.091 at 30 Hz with the pole gone, 0.053 as a quarter
        //in the two-tier form).
        //⚠ UPRIGHT BLOCKS, NOT SLANTED STRIPES. Twelve stripes turning half a stripe a course looked the part and no
        //stripe could be cut off from the glass, but a slanted member hangs from its top cells with its weight to one
        //side of them. At the builder's 15 Hz the last stripe left beside the pole stood 0.060 open at its top, and
        //with the pole gone and the cloth on it 0.189.
        //
        //MEASURED (the rest report at the level's own spring, BS3D_REST_STRETCH; the states are written by
        //Research/Level-Length/drape/variants.py): fifteen states of the drum, 617 balls. With the pole standing none
        //opens a socket by more than 0.045 (the two lower tiers hanging on the cloth and the pole). With the pole shot
        //first, the cloth on one lowest block 0.047; ⚠ and the two states a player can make on purpose, everything on
        //ONE block of the middle tier (0.088, 4 sockets over a twentieth) or on one quarter (0.103, 20 sockets, at the
        //glass, whose sockets keep the builder's spring), stand until the next shot at that block drops the lot.
        //PLAYED (LevelGen --playfile=, 16 deals): 42 groups. Under a 28 and a 31 shot entry with the glass every 6,
        //9 deals cleared in 26 shots (19 to 28), 6 were lost at the line and 1 ran out; under 36 shots and the glass
        //every 8, 13 cleared in 26 (22 to 29), 2 at the line, 1 out. A shot's aftermath took the lowest ball down by up
        //to 7.9 balls, eight such swings a deal: the line is where this level is lost. The sag gate at 31 shots and the
        //glass every 6: 0 of 5.

        private const byte DRAPE_GRID = 15;

        //The cloth's course and three tiers of DRAPE_TIER: even, so the field's depth less it keeps the level parity
        private const byte DRAPE_DEPTH = 10;

        //The drum's wall, between these radii (world units), the courses of a tier and the blocks of each tier from the
        //lowest up
        private const float DRAPE_WALL_INNER = 3.0f;
        private const float DRAPE_WALL_OUTER = 5.0f;
        private const int DRAPE_TIER = 3;
        private static readonly int[] DRAPE_BLOCKS = { 8, 8, 4 };

        //The pole's half-width (two cells across on an even course, three on an odd one), and the cloth's reach
        private const float DRAPE_POLE = 1.1f;
        private const float DRAPE_CLOTH = 5.7f;

        private static readonly BallType[] DRAPE_CLOTH_COLOURS = { BallType.Type1, BallType.Type4 };   //red, white
        private static readonly BallType[] DRAPE_DRUM_COLOURS = { BallType.Type3, BallType.Type7 };    //blue, yellow
        private const BallType DRAPE_POLE_COLOUR = BallType.Type7;                                      //yellow

        /// <summary>The cloth's square a cell is in, by its centred offsets: two cells a side, one square on the axis.</summary>
        private static (int X, int Z) DrapeSquare(float dx, float dz) =>
            ((int)MathF.Floor((dx + 1f) * HALF), (int)MathF.Floor((dz + 1f) * HALF));

        /// <summary>Whether a cell of the cloth's course is cloth: its whole square lies within the cloth's reach.</summary>
        private static bool DrapeCloth(float dx, float dz)
        {
            (int sx, int sz) = DrapeSquare(dx, dz);
            for (int a = 0; a < 2; a++)
                for (int b = 0; b < 2; b++)
                {
                    float x = sx * 2 - HALF + a, z = sz * 2 - HALF + b;
                    if (x * x + z * z > DRAPE_CLOTH * DRAPE_CLOTH) return false;
                }
            return true;
        }

        /// <summary>What a cell is: 0 nothing, 1 the pole, 2 the wall, 3 the cloth.</summary>
        private static int DrapePart(int x, int z, int i)
        {
            Centred(x, z, i, DRAPE_GRID, out float dx, out float dz);
            if (i == 0) return DrapeCloth(dx, dz) ? 3 : 0;
            if (MathF.Max(MathF.Abs(dx), MathF.Abs(dz)) <= DRAPE_POLE) return 1;
            float r2 = dx * dx + dz * dz;
            return r2 >= DRAPE_WALL_INNER * DRAPE_WALL_INNER && r2 <= DRAPE_WALL_OUTER * DRAPE_WALL_OUTER ? 2 : 0;
        }

        private static BallType DrapeColour(int x, int z, int i)
        {
            Centred(x, z, i, DRAPE_GRID, out float dx, out float dz);
            switch (DrapePart(x, z, i))
            {
                case 1:
                    return DRAPE_POLE_COLOUR;
                case 3:
                    (int sx, int sz) = DrapeSquare(dx, dz);
                    return DRAPE_CLOTH_COLOURS[((sx + sz) % 2 + 2) % 2];
                default:
                    //Tier 0 is the lowest. The middle tier is turned half a block against the two it lies between, and
                    //wears the cloth's colours, which it does not touch
                    int tier = (i - 1) / DRAPE_TIER;
                    int blocks = DRAPE_BLOCKS[tier];
                    float turns = (MathF.Atan2(dz, dx) + MathF.PI) / MathF.Tau + (tier == 1 ? HALF / blocks : 0f);
                    int block = (int)MathF.Floor(turns * blocks) % blocks;
                    return (tier == 1 ? DRAPE_CLOTH_COLOURS : DRAPE_DRUM_COLOURS)[block % 2];
            }
        }

        private static Design Drape() => new()
        {
            File = "Drape.json",
            Name = "Drape",
            Grid = DRAPE_GRID,
            Depth = DRAPE_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 30f, Damping = 0.6f },

            //The play probe's median of 26 and three, the glass every budget over five (the rule of 2026-12-06)
            Shots = 29,
            CeilingStep = 6,
            OccupiedBlock = (x, z, i, depth) => DrapePart(x, z, i) != 0,
            BlockColour = DrapeColour,
        };

        //--- 3. SANDBAGS: buckshot on ropes ----------------------------------------------------------------------
        //A beam between two posts with three ropes hanging from it, a sandbag of buckshot at the end of each. A
        //sandbag never matches; it comes down only when the rope it hangs by is cut. Three ropes of three colours,
        //and the order they are cut in is the level.

        private const byte SANDBAGS_DEPTH = 10;
        private const int SANDBAGS_BEAM = 7;
        private static readonly int[] SANDBAGS_ROPES = { -3, 0, 3 };
        private static readonly int[] SANDBAGS_ROPE_BOTTOM = { 3, 2, 3 };

        private static int SandbagRope(int cx)
        {
            for (int r = 0; r < SANDBAGS_ROPES.Length; r++)
                if (cx == SANDBAGS_ROPES[r] || cx == SANDBAGS_ROPES[r] + 1) return r;
            return -1;
        }

        private static bool SandbagsOccupied(int cx, int cz, int i)
        {
            if (BigTopPost(cx, cz, i, -5, SANDBAGS_BEAM, SANDBAGS_DEPTH) || BigTopPost(cx, cz, i, 5, SANDBAGS_BEAM, SANDBAGS_DEPTH)) return true;
            if (!RigRow(cz)) return false;

            //The beam, two levels under the glass from post to post
            if (Math.Abs(cx) <= 4 && (i == SANDBAGS_BEAM || i == SANDBAGS_BEAM + 1)) return true;

            //And tied to the glass at its middle too (the chapter's review): from post to post it ran nine columns, past
            //the chapter's seven, and a post cut late in the level let the beam swing its far sandbag under the line
            if (Math.Abs(cx) <= 1 && i == SANDBAGS_BEAM + 2) return true;

            int rope = SandbagRope(cx);
            if (rope < 0) return false;

            //The rope down from the beam, then the bag: two levels of buckshot under it
            int bottom = SANDBAGS_ROPE_BOTTOM[rope];
            return i >= bottom - 2 && i < SANDBAGS_BEAM;
        }

        private static Design Sandbags() => BigTop("Sandbags", SANDBAGS_DEPTH, shots: 24, ceilingStep: 8,
            hz: 9f, damping: 0.6f, fieldLevels: BIGTOP_FIELD_LEVELS,
            occupied: SandbagsOccupied,
            colour: (cx, cz, i) =>
            {
                //The posts white; the beam in three lengths, so no one colour carries the whole rig; the ropes red,
                //yellow and blue; the bags' own colour is never read (a buckshot cell carries one like any cell)
                if (Math.Abs(cx) >= 5) return PostInk(cz) == 0 ? BallType.Type4 : BallType.Type11;
                int rope = SandbagRope(cx);
                if (i < SANDBAGS_BEAM && rope >= 0)
                {
                    if (i < SANDBAGS_ROPE_BOTTOM[rope]) return BallType.Type10;
                    return rope == 0 ? BallType.Type1 : rope == 1 ? BallType.Type7 : BallType.Type3;
                }
                return Math.Abs(cx) >= 2 ? BallType.Type2 : BallType.Type9;
            },
            kind: (cx, cz, i) =>
            {
                int rope = SandbagRope(cx);
                return rope >= 0 && i < SANDBAGS_BEAM && i < SANDBAGS_ROPE_BOTTOM[rope] ? BallKind.Buckshot : BallKind.Normal;
            });


        //--- 4. JUGGLER: five balls in the air ------------------------------------------------------------------
        //Five juggling balls caught mid-throw, each a round body of its own colour on a chain of another, hung at five
        //heights round the field. Each has a core of buckshot: take the ball's colour and the shell goes, the pellets
        //inside pour out after it - and a chain cut first takes the whole ball, pellets and all. The core is the ball's
        //whole middle storey, a band of shot round its equator between a coloured cap above and one below (#257, the
        //owner's verdict of 2026-10-07: "in Juggler I did not see them - hidden by the other balls"): one cell in the very
        //middle was all of it until then, walled in on every side by the shell, so the level's whole idea could not be
        //seen from anywhere. A cross through the middle storey was tried first and left its four corners each a colour
        //standing alone, which no one shot can take (LevelGen's "reachable in one ball" refused it). Take the upper cap's
        //colour and the band and the lower cap fall with it.

        private const byte JUGGLER_DEPTH = 10;

        /// <summary>The five balls: centre column and row, the level of the ball's middle, its colour and its chain's.</summary>
        private static readonly (int X, int Z, int Mid, BallType Body, BallType Chain)[] JUGGLER_BALLS =
        {
            (-4, -3, 6, BallType.Type1, BallType.Type4),
            (-3, 3, 3, BallType.Type3, BallType.Type7),
            (0, 0, 1, BallType.Type7, BallType.Type6),
            (3, -3, 4, BallType.Type2, BallType.Type1),
            (4, 3, 2, BallType.Type6, BallType.Type3),
        };

        /// <summary>Which ball a cell belongs to and whether it is the body (true) or the chain (false); -1 for neither.</summary>
        private static int JugglerPart(int cx, int cz, int i, out bool body, out bool core)
        {
            body = false;
            core = false;

            for (int b = 0; b < JUGGLER_BALLS.Length; b++)
            {
                var ball = JUGGLER_BALLS[b];
                int dx = cx - ball.X, dz = cz - ball.Z, dy = i - ball.Mid;

                //The body: three cells across and three levels tall, its eight corners off so it reads as round
                if (Math.Abs(dx) <= 1 && Math.Abs(dz) <= 1 && Math.Abs(dy) <= 1
                    && !(Math.Abs(dx) == 1 && Math.Abs(dz) == 1 && Math.Abs(dy) == 1))
                {
                    body = true;
                    core = dy == 0;
                    return b;
                }

                //The chain: two by two from the ball's top up to the glass
                if (i > ball.Mid + 1 && i <= JUGGLER_DEPTH - 1 && (dx == 0 || dx == 1) && (dz == 0 || dz == -1)) return b;
            }

            return -1;
        }

        private static Design Juggler() => BigTop("Juggler", JUGGLER_DEPTH, shots: 26, ceilingStep: 8,
            hz: 9f, damping: 0.6f, fieldLevels: BIGTOP_FIELD_LEVELS,
            occupied: (cx, cz, i) => JugglerPart(cx, cz, i, out _, out _) >= 0,
            colour: (cx, cz, i) =>
            {
                int b = JugglerPart(cx, cz, i, out bool body, out _);
                if (b < 0) return BallType.Type4;
                return body ? JUGGLER_BALLS[b].Body : JUGGLER_BALLS[b].Chain;
            },
            kind: (cx, cz, i) =>
            {
                JugglerPart(cx, cz, i, out _, out bool core);
                return core ? BallKind.Buckshot : BallKind.Normal;
            });

        //--- 5. WHIRLIGIG: four sails that swirl round an empty middle --------------------------------------------
        //In Trapeze's place since 2026-12-24 (#1389), the chapter's fifth redraw to the length target: four striped sails, each
        //slung from the glass by its gold hem and by a white rope from its toe. The owner promoted it after four plays (cleared in
        //25, 22, 16 and 28 shots of 33): "the shape is very sophisticated! The tension is higher than in Twine, a piece hanging
        //through the net is a little harder to save, but not impossible. I had no feeling of cleaning up. Aiming is harder, but
        //not impossible. I would put it at the end of the chapter's first half." What he saw at its start, the sails bending to
        //and fro, was the opening spring tipping them over the glass, and is mended there (ClusterStartSwing.TIP_LIMIT).
        //Trapeze (a bar on two ropes with a flyer under it) shipped with 84 balls and 9 groups, cleared in 8, and was the one
        //level with crates (#257): they come back after 1.0 with the other special balls (the owner, 2026-12-23).
        //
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
        //THE BUDGET IS 30: six over the 23 to 24 the owner's four clears come to; the play probe clears 11 of 16 deals in 25
        //(21 to 30), loses 5 at the line and runs none out.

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
            Shots = 30,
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

        //--- 6. MAYPOLE: a ball on eight cords, and a small ball on a thread under every cord ----------------------
        //In Bunting's place since 2026-12-23 (#1389), the chapter's third redraw to the length target. The owner promoted it
        //as drawn, after four plays (lost at the line after 13 and 16 shots, then cleared in 26 and 29 of 36): "very good:
        //spatially interesting, not drawn out, the player has to think now and then where to shoot; a swing under the net
        //can be saved. I did not notice the joints opening. I would put it somewhere around the middle of the chapter."
        //Bunting (two swags of pennants on three posts) shipped with 112 balls and 10 groups, cleared in 9.
        //
        //THE IDEA: a weight in the middle that every cord pulls to its own side. A cord cut, the ball leans away from it and
        //swings, further with each one, and the last ones carry it out from under the axis. The small balls sway after every
        //shot near them, and the low four hang close over the net, as Bulb's do (Block05_Reveal.cs), which the owner likes.
        //
        //⚠ WHAT WAS TRIED FIRST (2026-12-23), so nobody draws it again:
        //  - Swags between the cords, a small ball in the middle of each: a jumble from the stand. They hang before the
        //    cords and hide them, and no air is left between.
        //  - Cords a full ball thick (1.0): eight of them hold the ball like a frame, the play probe read no close call at
        //    all. At 0.8 it swings.
        //  - Every cord banded alike: their lowest bands meet round the ball in one ring, and one shot takes 43 %. So the
        //    neighbours' bands are swapped, and the best one to five shots take 8, 16, 25, 35 and 44 %
        //    (cheapest-shots.py --beam=100).
        //
        //ONE KIND OF THING, ONE LOOK: cords red and white, small balls and their threads yellow, the ball blue and cyan
        //round a white core. All eight cords have one geometry: their ring stands an eighth of a turn apart, half of that
        //off the axes, and the lattice maps each onto the others.
        //
        //MEASURED: 493 balls, 41 groups, five colours. The play probe (16 deals) takes 33 shots (29 to 44) with no budget and
        //the glass at rest, hence 36 by the rule of 2026-12-06; at 36 and the glass every 7 it clears 12, runs out in 3 and
        //loses one at the line, with 1.4 close calls a deal. At 16 Hz the widest socket stands 0.037 of a ball open as drawn;
        //with three neighbouring cords gone 0.111, five 0.156, two opposite ones left 0.122, one left 0.142. A thicker neck
        //under the knob changed none of these.

        private const byte MAYPOLE_GRID = 19;
        private const byte MAYPOLE_DEPTH = 14;

        //The ring of anchors on the glass and the knob each cord hangs from, one ball and a bit across and two courses deep
        private const float MAYPOLE_RING = 6.2f;
        private const float MAYPOLE_KNOB = 1.2f;
        private const int MAYPOLE_KNOB_COURSES = 2;

        //Where a cord meets the ball: how far from the axis and how far under the glass; its half-thickness and its bands
        private const float MAYPOLE_CORD_IN = 2.4f;
        private const float MAYPOLE_CORD_DROP = 4.6f;
        private const float MAYPOLE_CORD = 0.8f;
        private const int MAYPOLE_BANDS = 3;

        //The ball: its middle under the glass, its radius, and the white core that keeps opposite gores apart
        private const float MAYPOLE_BALL_DROP = 6.0f;
        private const float MAYPOLE_BALL = 3.2f;
        private const float MAYPOLE_CORE = 1.3f;

        //The threads: how far from the axis, the course the first ball hangs on, and how many balls long, a long one under
        //every other cord. A small ball is the lattice's own octahedron: a ball, the four under it and the one under those
        private const float MAYPOLE_THREAD_OUT = 6.01f;
        private const int MAYPOLE_THREAD_TOP = 2;
        private const int MAYPOLE_LONG = 8;
        private const int MAYPOLE_SHORT = 5;

        private const int MAY_AIR = 0, MAY_KNOB = 1, MAY_CORD = 2, MAY_GORE = 3, MAY_CORE = 4, MAY_SMALL = 5;

        /// <summary>What a cell is, the cord it belongs to (0 to 7, by its eighth of the round) and that cord's band.</summary>
        private static int MaypolePart(int x, int z, int i, out int cord, out int band)
        {
            Centred(x, z, i, MAYPOLE_GRID, out float dx, out float dz);
            int k = MAYPOLE_DEPTH - 1 - i;
            float y = k * MathF.Sqrt(0.5f), axis = MathF.Sqrt(dx * dx + dz * dz);

            cord = SilWedge(dx, dz, 8);
            band = 0;

            float down = y - MAYPOLE_BALL_DROP;
            if (axis * axis + down * down <= MAYPOLE_BALL * MAYPOLE_BALL)
                return axis <= MAYPOLE_CORE ? MAY_CORE : MAY_GORE;

            //The cord's own frame: how far out along its bearing and how far to the side of it. SectorIndex counts the
            //eighths from the far side of the round (minus half a turn)
            (float sin, float cos) = MathF.SinCos((cord + 0.5f) * MathF.Tau / 8f - MathF.PI);
            float outward = dx * cos + dz * sin, side = dz * cos - dx * sin;

            float ring = outward - MAYPOLE_RING;
            if (k < MAYPOLE_KNOB_COURSES && ring * ring + side * side <= MAYPOLE_KNOB * MAYPOLE_KNOB) return MAY_KNOB;

            //The cord is a straight rod from the ring to the ball: the nearest point of it, and how far along that stands
            const float RUN = MAYPOLE_CORD_IN - MAYPOLE_RING;
            float t = Math.Clamp((ring * RUN + y * MAYPOLE_CORD_DROP) / (RUN * RUN + MAYPOLE_CORD_DROP * MAYPOLE_CORD_DROP), 0f, 1f);
            float a = ring - RUN * t, b = y - MAYPOLE_CORD_DROP * t;
            if (a * a + b * b + side * side <= MAYPOLE_CORD * MAYPOLE_CORD)
            {
                band = Math.Min(MAYPOLE_BANDS - 1, (int)(t * MAYPOLE_BANDS));
                return MAY_CORD;
            }

            //The thread hangs straight down: on every course the one cell nearest its line
            float ax = MathF.Abs(dx - MAYPOLE_THREAD_OUT * cos), az = MathF.Abs(dz - MAYPOLE_THREAD_OUT * sin);
            int under = k - MAYPOLE_THREAD_TOP - (cord % 2 == 0 ? MAYPOLE_LONG : MAYPOLE_SHORT);
            if (k < MAYPOLE_THREAD_TOP || under > 2) return MAY_AIR;
            if (under != 1) return ax < HALF && az < HALF ? MAY_SMALL : MAY_AIR;

            //The small ball's middle course: the four cells round the one over them
            float overX = NearestCell(MAYPOLE_THREAD_OUT * cos, k - 1), overZ = NearestCell(MAYPOLE_THREAD_OUT * sin, k - 1);
            return MathF.Abs(MathF.Abs(dx - overX) - HALF) < 0.01f && MathF.Abs(MathF.Abs(dz - overZ) - HALF) < 0.01f ? MAY_SMALL : MAY_AIR;
        }

        /// <summary>The centred offset of the cell nearest a line on a course counted from the glass: whole on even ones, a half over on odd.</summary>
        private static float NearestCell(float at, int k) => k % 2 == 0 ? MathF.Round(at) : MathF.Floor(at) + HALF;

        private static BallType MaypoleColour(int x, int z, int i)
        {
            int part = MaypolePart(x, z, i, out int cord, out int band);
            return part switch
            {
                MAY_KNOB or MAY_CORD => (cord + band) % 2 == 0 ? BallType.Type1 : BallType.Type4,   //red, white
                MAY_GORE => cord % 2 == 0 ? BallType.Type3 : BallType.Type5,                        //blue, cyan
                MAY_SMALL => BallType.Type7,                                                        //yellow
                _ => BallType.Type4,
            };
        }

        private static Design Maypole() => new()
        {
            File = "Maypole.json",
            Name = "Maypole",
            Grid = MAYPOLE_GRID,
            Depth = MAYPOLE_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 16f, Damping = 0.6f },
            Shots = 36,
            CeilingStep = 7,
            OccupiedBlock = (x, z, i, d) => MaypolePart(x, z, i, out _, out _) != MAY_AIR,
            BlockColour = MaypoleColour,
        };

        //--- 7. BELLOWS: a stack of four plates with panes of glass between them -----------------------------------
        //In Chandelier's place since 2026-12-23 (#1389), the chapter's second redraw to the length target. A stack of four
        //square plates, each hung from the one above by cords and chains a little longer than the gap, with a pane of glass
        //in every side of every gap. A pane shot out lets one side of what hangs under it go, so the body leans and swings.
        //The owner promoted it after five plays (cleared in 23, 24, 21 and 25 shots of 37, lost once at the line): "it can no
        //longer be brought down quickly by aiming high; I did part larger pieces, but that is fine, and a swing under the
        //net threatened. It still swings and is not too long. Rather longer, so I would put it in the chapter's second half."
        //
        //Chandelier (a flat ring on four chains with a pendant in the middle) shipped with 192 balls and 18 groups, cleared
        //in 16.
        //
        //THE IDEA IS THE CONCERTINA'S (#1290, Prototype_Concertina.cs has the owner's three rulings on it): rigid plates two
        //courses thick, glass between them flush with the lower one's rim, and chains one ball thick that hang slack until
        //the glass is gone.
        //
        //⚠ THE SECOND FORM, AND WHAT WAS WRONG WITH THE FIRST. That was the Concertina's own drawing (DrawStack) with a
        //fourth plate. The owner (2026-12-23) liked its look, its swing and one rescue from under the net, but "in several
        //plays I brought down a substantial part of the map at once in a few shots, aiming high, so that only the ceiling
        //was left and the level felt too simple"; he cleared it in 19, 16, 12 and 8 shots of 26. Measured
        //(Research/Level-Length/cheapest-shots.py, the share of the balls the best one, two, three and four shots take):
        //32, 76, 86 and 93 %. A red ball into the top ring took the whole ring and the red petals over and under it, and a
        //yellow one into the ring below then took the rest of the second plate, with everything that hung on it. SO:
        //  - THE GLASS IS FOUR PANES A GAP, not a ring: glass is one body to a shot, and a pane is one side.
        //  - TWO PLATES THAT SHARE A GAP SHARE NO COLOUR (red and yellow, cyan and magenta, red and yellow), so a shot into
        //    a pane takes petals of one plate only. The chains (blue) and the corner cords (white) wear neither's.
        //  - THE TWO LARGE PLATES ARE EIGHT PETALS, not four.
        //  - A CORD IN EVERY CORNER of the two upper gaps, where the ring's corner was: a plate hangs on four sides and four
        //    corners.
        //The same measure now reads 9, 21, 29 and 38 %, which is Bulb's and Frond's (both promoted by him); with --beam=100,
        //which misses fewer lines, 9, 22, 34 and 43 %.
        //
        //⚠ NO CORD DOWN THE MIDDLE. Four threads from hub to hub were tried, out of sight behind the panes: the shortest way
        //between two plates, so they took nearly all the weight and stood 0.11 to 0.13 of a ball open (at 13 Hz) as soon as
        //a gap's glass was gone, where the corners alone share it with the chains.
        //
        //THE SPRING IS 18 Hz, softer than the first form's 24: the owner wants the chapter's redraws soft (2026-12-23).
        //Hung as drawn, the widest socket stands 0.010 of a ball open. With the top gap's glass gone the plates under it
        //hang on what is left there: on chains and cords 0.032, on the chains of one side and the cords 0.129, on the four
        //cords alone 0.104, on two of them 0.107 (Research/Level-Length/glass-core/bellows-states.py). 20 Hz closed only
        //the one-sided state (0.058).
        //
        //THE BUDGET, by the rule of 2026-12-06: the play probe's median of 34 (27 to 47, no budget and the glass at rest)
        //and three. At 37 and the glass every 7: 11 of 16 deals cleared, 3 out of shots, 2 lost at the line.

        private const byte BELLOWS_GRID = 17;

        //A plate's half-width, from the glass down, and its hub's; the foot is all hub
        private static readonly float[] BELLOWS_PLATES = { 4.6f, 3.6f, 2.6f, 1.6f };
        private static readonly float[] BELLOWS_HUBS = { 1.6f, 1.6f, 0.6f, 1.6f };

        //Petals a plate, and the turn that puts a boundary on the axes (eight) or a petal's middle on them (four)
        private static readonly int[] BELLOWS_PETALS = { 8, 8, 4, 1 };

        //The gaps that have a cord in each corner: the third is too narrow for one beside its panes
        private const int BELLOWS_CORDED_GAPS = 2;

        //Four plates of PLATE_COURSES and three gaps of CORE_COURSES: even, as the field's depth is
        private const byte BELLOWS_DEPTH = 14;

        private const int BEL_AIR = 0, BEL_HUB = 1, BEL_PETAL = 2, BEL_PANE = 3, BEL_CHAIN = 4, BEL_CORD = 5;

        /// <summary>What a cell is, by its offsets from the axis and its course from the glass; and the plate it belongs to or hangs from.</summary>
        private static int BellowsPart(int x, int z, int i, out float dx, out float dz, out int plate)
        {
            Centred(x, z, i, BELLOWS_GRID, out dx, out dz);
            float ax = MathF.Abs(dx), az = MathF.Abs(dz), r = MathF.Max(ax, az), side = MathF.Min(ax, az);

            int k = BELLOWS_DEPTH - 1 - i, course = k % (PLATE_COURSES + CORE_COURSES);
            plate = k / (PLATE_COURSES + CORE_COURSES);

            if (course < PLATE_COURSES)
            {
                if (r <= BELLOWS_PLATES[plate]) return r <= BELLOWS_HUBS[plate] ? BEL_HUB : BEL_PETAL;

                //A chain's last ball stands beside the lower plate's rim, on that plate's first course
                if (course > 0 || plate == 0) return BEL_AIR;
                plate--;
                return BellowsChain(dx, dz, plate, false) ? BEL_CHAIN : BEL_AIR;
            }

            float rim = BELLOWS_PLATES[plate + 1];
            if (r <= rim && r > rim - CONCERTINA_GLASS)
            {
                if (side <= rim - CONCERTINA_GLASS) return BEL_PANE;
                return plate < BELLOWS_CORDED_GAPS ? BEL_CORD : BEL_AIR;
            }

            return BellowsChain(dx, dz, plate, course == PLATE_COURSES + 1) ? BEL_CHAIN : BEL_AIR;
        }

        /// <summary>
        /// Whether a cell is one of a gap's chains: three balls down from under the upper plate's rim, in every other row
        /// of a side, the middle one bowed half a cell out and half a cell along. One side is stated and the others are its
        /// quarter turns, so every chain has the same length and takes the same share.
        /// </summary>
        private static bool BellowsChain(float dx, float dz, int plate, bool middle)
        {
            float ax = MathF.Abs(dx), az = MathF.Abs(dz);
            if (ax == az) return false;

            float outward = MathF.Max(ax, az);
            float along = ax > az ? (dx < 0f ? dz : -dz) : (dz < 0f ? -dx : dx);
            if (middle) along -= HALF;

            float edge = MathF.Floor(BELLOWS_PLATES[plate]) + (middle ? HALF : 0f);
            return outward == edge && along % 2f == 0f && MathF.Abs(along) < BELLOWS_PLATES[plate + 1];
        }

        private static BallType BellowsColour(int x, int z, int i)
        {
            switch (BellowsPart(x, z, i, out float dx, out float dz, out int plate))
            {
                case BEL_CHAIN: return BallType.Type3;      //blue
                case BEL_PETAL:
                    bool first = SilWedge(dx, dz, BELLOWS_PETALS[plate], BELLOWS_PETALS[plate] == 4 ? 0.125f : 0f) % 2 == 0;
                    return plate == 1
                        ? first ? BallType.Type5 : BallType.Type6       //cyan, magenta
                        : first ? BallType.Type1 : BallType.Type7;      //red, yellow
                default: return BallType.Type4;     //white: the hubs, the foot, the corner cords; glass is unread
            }
        }

        private static Design Bellows() => new()
        {
            File = "Bellows.json",
            Name = "Bellows",
            Grid = BELLOWS_GRID,
            Depth = BELLOWS_DEPTH,
            FieldLevels = BIGTOP_FIELD_LEVELS,
            Scene = SceneKind.Circus,
            Sky = BIGTOP_SKY,
            Music = MUSIC_BIGTOP,
            Balls = BALLS_BIGTOP,
            Softness = new SoftnessSpec { Frequency = 18f, Damping = 0.6f },
            Shots = 37,
            CeilingStep = 7,
            OccupiedBlock = (x, z, i, d) => BellowsPart(x, z, i, out _, out _, out _) != BEL_AIR,
            BlockColour = BellowsColour,
            BlockKind = (x, z, i, d) => BellowsPart(x, z, i, out _, out _, out _) == BEL_PANE ? BallKind.Transparent : BallKind.Normal,
        };

        //--- 8. HARP: one ribbon that winds down round an empty middle, slung on strings -------------------------
        //In Footbridge's place since 2026-12-25 (#1389), the chapter's sixth redraw to the length target: a ribbon cut by air into
        //five lengths, each slung from the glass on three strings. The owner promoted it after two plays (cleared in 33 and 25
        //shots of 33): "where I am to shoot is readable. The rescue is harder" (than Twine's). "The ceiling's coming down is right, I do
        //not take it as unfair. In the final clean-up there need not be tension, it only must not be drawn out, and here it is not."
        //Footbridge (a deck on two handrails between two towers) shipped with 208 balls and 21 groups.
        //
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

        //--- 9. SAFETY NET: the net under the flyers ----------------------------------------------------------------
        //The safety net: a square mesh of rope on eight posts, bellying in the middle, its squares in a check of three
        //colours so it is cut a tile at a time. Holes everywhere: a shot through a hole flies on to the far side.

        private const byte NET_DEPTH = 8;
        private const int NET_HALF = 6;

        /// <summary>
        /// The eight posts, every one two by two: the four corners and the middle of each side. The corner posts were a
        /// single cell once - one chain of springs in series - and under the finer mesh they stretched until the net's
        /// corners hung under the line with the glass at rest, three probe runs in five.
        /// </summary>
        private static bool NetPost(int cx, int cz)
        {
            int ax = Math.Abs(cx), az = Math.Abs(cz);
            bool atEdgeX = ax == NET_HALF || ax == NET_HALF - 1, atEdgeZ = az == NET_HALF || az == NET_HALF - 1;
            bool atMidX = cx == 0 || cx == -1, atMidZ = cz == 0 || cz == -1;
            return (atEdgeX && (atEdgeZ || atMidZ)) || (atEdgeZ && atMidX);
        }

        private static int NetLow(int cx, int cz)
        {
            int edge = Math.Max(Math.Abs(cx), Math.Abs(cz));
            return edge >= 5 ? 4 : edge >= 3 ? 3 : 2;
        }

        /// <summary>
        /// The mesh: a rope on every other row and column, so each hole is one cell. A rope every third cell was a net of
        /// long single strands, springs in series, and a piece of it left on one post stretched down to the line in one
        /// probe run in five; the finer mesh carries every piece on several paths at once.
        /// </summary>
        private static bool NetStrand(int cx, int cz) =>
            Math.Abs(cx) <= NET_HALF && Math.Abs(cz) <= NET_HALF
            && ((cx + 100) % 2 == 0 || (cz + 100) % 2 == 0 || Math.Abs(cx) == NET_HALF || Math.Abs(cz) == NET_HALF);

        private static Design SafetyNet() => BigTop("SafetyNet", NET_DEPTH, shots: 44, ceilingStep: 10,
            hz: 13f, damping: 0.6f, fieldLevels: BIGTOP_FIELD_LEVELS,
            occupied: (cx, cz, i) =>
            {
                if (NetPost(cx, cz)) return i >= NetLow(cx, cz);
                if (!NetStrand(cx, cz)) return false;
                int low = NetLow(cx, cz);
                return i == low || i == low + 1;
            },
            colour: (cx, cz, i) =>
            {
                //The posts in two inks each (PostInk's reason): with one ink a post went in a single shot, a corner of the
                //net was left on the posts beside it, and the probe hung it under the line four runs in five
                if (NetPost(cx, cz) && i > NetLow(cx, cz) + 1)
                    return PostInk(cz) == 0 ? BallType.Type4 : BallType.Type11;

                //The mesh in a check of nine tiles, four cells a side, in three colours: a third of the groups the
                //three-cell tiles made, which left the level more groups than shots
                int tx = Math.Clamp((cx + NET_HALF) / 4, 0, 2), tz = Math.Clamp((cz + NET_HALF) / 4, 0, 2);
                return ((tx + 2 * tz) % 3) switch { 0 => BallType.Type1, 1 => BallType.Type5, _ => BallType.Type7 };
            });

        //--- 10. BIG TOP: the tent itself, the finale ----------------------------------------------------------------
        //The tent the chapter plays in, hung upside down from the glass: a cone of canvas round a king post, its panels
        //striped red and cream like the canvas overhead, held at its rim by four quarter poles. Each panel is a group;
        //take them and the canvas that is left swings on the king post like an umbrella. Under it, a ring of bulbs.

        private const byte TENT_DEPTH = 12;
        private const int TENT_RIM = 5;

        /// <summary>The canvas's level at a radius: never more than one level a cell, so the two-level canvas stays one
        /// body from the king post to the rim on both parities.</summary>
        private static int TentLevelAt(float r) => (int)MathF.Round(10f - r * 0.9f);

        private static bool TentCanvas(int cx, int cz, int i, out float r)
        {
            r = MathF.Sqrt((cx + 0.5f) * (cx + 0.5f) + (cz + 0.5f) * (cz + 0.5f));
            if (r > TENT_RIM + 0.6f) return false;
            int level = TentLevelAt(r);
            return i == level || i == level + 1;
        }

        private static bool TentKingPost(int cx, int cz) => (cx == 0 || cx == -1) && (cz == 0 || cz == -1);

        private static bool TentQuarterPole(int cx, int cz) =>
            (Math.Abs(cx + 0.5f) >= 3.4f && Math.Abs(cx + 0.5f) <= 4.6f) && (Math.Abs(cz + 0.5f) >= 3.4f && Math.Abs(cz + 0.5f) <= 4.6f);

        private static Design BigTopTent() => BigTop("BigTop", TENT_DEPTH, shots: 36, ceilingStep: 8,
            hz: 9f, damping: 0.6f, fieldLevels: BIGTOP_FIELD_LEVELS,
            occupied: (cx, cz, i) =>
            {
                if (TentKingPost(cx, cz)) return i >= TentLevelAt(0f);
                if (TentQuarterPole(cx, cz)) return i >= TentLevelAt(MathF.Sqrt(2f) * 4f);
                return TentCanvas(cx, cz, i, out _);
            },
            colour: (cx, cz, i) =>
            {
                if (TentKingPost(cx, cz)) return PostInk(cz) == 0 ? BallType.Type7 : BallType.Type9;
                //The quarter poles in inks the canvas does not use (brown, silver): in the canvas's cream, a pole's row
                //joined the panel beside it, and a shot at the panel took half the pole with it (the review of #690)
                if (TentQuarterPole(cx, cz) && i > TentLevelAt(MathF.Sqrt(2f) * 4f) + 1)
                    return PostInk(cz) == 0 ? BallType.Type10 : BallType.Type11;
                float angle = MathF.Atan2(cz + 0.5f, cx + 0.5f);
                int panel = (int)MathF.Floor((angle + MathF.PI) / (MathF.PI / 4f)) % 8;
                return panel % 2 == 0 ? BallType.Type1 : BallType.Type4;
            });

        #endregion
    }
}
