using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>The Silhouettes</b> (#491, rebuilt with depth in #736): ten black figures hung under the aurora. Its designs,
    /// and the helpers no other block's designs use; the play order is <see cref="Main"/>'s and the block's name, music
    /// and ball style are in <see cref="CampaignSet"/>'s tables, as every other block file states.
    /// </summary>
    internal static partial class Program
    {
        #region The silhouette levels (#491, #736)

        //THE CHAPTER WITH DEPTH (#736). The owner's playtest of 2026-10-03: "The Aurora levels will need refactoring -
        //they are quite boring, similar to one another, flat. They lack pyramid shapes and any spatiality. There could
        //also already be some special balls in an Aurora level." What stood here since #491 were ten picture walls two
        //cells thick, a black image-model silhouette over a pale check: from the gun a poster, and walked round (two
        //seconds of A or D turn the gun about ninety degrees) a wall seen edge-on. His answer of 2026-10-11 was to
        //rebuild all ten at once, not a prototype first, and to make this the chapter the campaign meets glass in.
        //
        //EVERY LEVEL IS A SOLID, AND EACH HANGS FROM THE GLASS A DIFFERENT WAY. The subjects and the names stay:
        //  Fish      a relief: the fish swells out of its lit screen a cell a step in from its outline, front and back;
        //            eight little fish on gold threads round it (#1278, the second level drawn to the length target)
        //  Umbrella  a solid of revolution hung by its own crown, twelve gores, a hooked handle; eight strings of rain
        //            round it, cyan links and glass drops (#1278, the third level drawn to the length target)
        //  Bell      a hollow bell hung by its shoulder, its red clapper sealed behind a floor of four glass panes;
        //            six swags round it, loops hung by both ends (#1278, the fourth level drawn to the length target)
        //  Cat       a black cat puppet in the round before its curtain, hung by its ears too, glass eyes; eight strings
        //            of lanterns hung round it (#1278, the first level drawn to the length target)
        //  Teapot    a pot hung by its lid, striped in twelve staves, with the tea sealed inside on its own cord;
        //            four cakes in the corners, sponge over glass over sponge (#1278, the fifth level drawn to the
        //            length target)
        //  Key       a key hung by its bow under a board, and the bow is the only black
        //  Rocket    flying level with its back against the glass: crossed fins, glass portholes, a sealed core
        //  Coronet   four gold points, an arc of the band under each, a velvet cap, four posts and a crystal
        //  Guitar    a guitar four cells deep set into its screen, its two strings of glass, four cradles round it
        //  Anchor    hung by its stock against the glass, arms and flukes in the stock's own plane, lashed up to it
        //
        //THE CHAPTER'S LOOK IS STILL ONE IDEA, a shadow play under the northern lights: black figures, and where a
        //figure needs a ground to read against, the lit screen behind or round it in pale colours (Fish, Cat, Guitar).
        //A solid in black alone shows no depth from the stand - the eye reads black as a hole whatever its shape - so
        //a body that has to read as round wears its form in two colours (the umbrella's gores, the bell's and the
        //teapot's staves, the rocket's bands), and the black is what the figure is cut from.
        //
        //WHAT READS FROM THE WALK. Ninety degrees round, a flat thing goes edge-on whatever is done to it, so the
        //bodies of revolution (Umbrella, Bell, Teapot, Coronet) are the ones that read the same from everywhere; the
        //others are drawn to read from the stand and at forty-five degrees, and to be a sensible solid from the side
        //(the cat's profile, the rocket nose-on with its fins in a cross). The anchor and the key are pictures in
        //one plane and go edge-on there like any picture.
        //
        //THE CAMPAIGN'S FIRST GLASS IS THE UMBRELLA'S, the second level: the Fish was where the Cut's card came up
        //until #1269 took the Cut to the Tower (LevelSet.CUT_FROM_BLOCK), and one new thing a level still holds. It
        //is the drops of the rain that falls round the umbrella (#1278; until then an icicle under every gore), and
        //each drop is two balls long, so a
        //landing beside one colours both and makes three with itself: the rule states itself on the first shot
        //that meets glass, the Mirage's Facet lesson brought forward. After it, glass is what a thing in the picture
        //is made of: the bell's floor, the cat's eyes, the rocket's portholes, the crown's diamonds, the guitar's
        //strings. GLASS STAYS IN USE FROM HERE ON (the owner, 2026-12-02): not in every level, but not in a few only; it
        //is also where a ball that suits nothing yet can go without breaking the multiplier.
        //Every pane is on the skin and none on the anchor course (the Mirage's law, FindStrandedSpecials),
        //and the kind card (#735) fires on the Umbrella, the first level whose map carries it.
        //
        //WHAT IS SEALED. Three levels take up the Reveal's payoff (#743, Design.Payoff): the bell's clapper behind its
        //glass floor - a glint of red between the staves, opened by colouring a pane - the teapot's tea and the
        //rocket's core, each hung from the glass on a cord of its own, in a colour nothing else in the level wears, and
        //no glass touches any of them: a pane beside a payoff takes the payoff's colour from one shot landed beside it
        //and drops it with the body whole (LevelGates.RevealFaults).
        //
        //WHAT THE LATTICE TAUGHT ON THE WAY, each a draft that passed or failed a gate for a reason worth keeping:
        //  - Wedges of two colours round an axis converge where the radius gets small, and two of a colour touch there:
        //    the teapot's black staves met just under its lid as one 126-ball group. Every body of revolution keeps a
        //    cap or a ring of another colour where its staves would meet (the umbrella's ferrule, the bell's crown,
        //    the teapot's lid and foot).
        //  - A two-colour checker of wedge and course welds along a diagonal through the cross-level contacts, as the
        //    Quarry's tiles do: the rocket's first hull and the basket a cat once sat in came out one spiral of a colour.
        //  - Heavy parts on thin links fold: the first anchor, hung by a ring and two cords one cell thick, swung over
        //    in the start swing and crossed the line with no shot fired, 5 runs of 5. Hung by its stock against the
        //    glass, on a shank three cells square, it reads 0 of 5. The cat leaning on its screen alone came 0.03
        //    from the line once the screen behind it was cut; with its ears to the glass as well, 1.95.
        //  - A body hung from a few groups clears in two or three cuts and the shortest-clear gate passes it (the
        //    matched share is small): a guitar on a bracket emptied in 3 shots, the cat on a moon disc in 2. Read the
        //    line on every level, not only on the refused ones; both now hang from many groups.
        //
        //WHAT THEY MEASURE (LevelGen, 2026-10-12): balls / standing groups / shots, the one shot that drops most,
        //and the glass.
        //  Fish      368 / 18 / 46   51 %, the black body          Umbrella  368 / 13 / 36   13 %, 24 glass
        //  Bell      352 / 15 / 40   39 %, lip, ribs and panes     Cat       331 / 11 / 30   37 %, the cat; 4 glass
        //  (Since #1278: Cat 479 / 38 / 44, 26 %, the cat, 2026-12-01; Fish 484 / 40 / 46, 39 %, the fish, 2026-12-02;
        //  Umbrella 424 / 33 / 54, 11 %, the handle, 40 glass, 2026-12-02; Bell 442 / 39 / 54, 31 %, lip, ribs and
        //  panes, 2026-12-02; Teapot 496 / 25 / 40, 7 %, a cake, 48 glass, 2026-12-02; Key 399 / 29 / 40, 27 %, the
        //  black bow, 16 glass, 2026-12-03; Rocket 376 / 22 / 40, 19 %, the hull, 31 glass, 2026-12-05; Coronet 400 / 24 /
        //  42, 28 %, the cap, 32 glass, 2026-12-06; Guitar 357 / 24 / 40, 37 %, 52 glass, 2026-12-06. The totals under
        //  this table are the ten of 10-12.)
        //  Teapot    344 / 17 / 40    9 %                          Key       223 / 13 / 32   48 %, the black bow
        //  Rocket    242 / 12 / 28   29 %, 11 glass                Coronet   367 / 21 / 42   24 %, the cap; 19 glass
        //  Guitar    269 / 16 / 34   37 %, 28 glass                Anchor    252 / 14 / 28   13 %
        //⚠ THE WEIGHT IS KEPT, THE LENGTH IS NOT. The ten carry 3,116 balls against the 3,254 of the walls they replace
        //(#742's lesson: a rebuild that adds balls changes the difficulty unasked), but a solid comes apart in fewer,
        //larger pieces than a check does: 150 standing groups against 211, so the budgets follow them down, 356 shots
        //against 524, each level keeping roughly its old place on the ramp of shots a group (2.6 to 2.8 on the first
        //four, 2.0 to 2.3 on the last four). Every level hung 0 times in 5 in the sag probe at its own budget and step.
        //
        //THE FILES ARE THE OLD ONES: a save is keyed by the file, and a level that changes under its file keeps the
        //road open. The online boards start again (LevelIdentity hashes the bytes), and the ceilings table changes.

        private const byte SIL_GRID = 17;

        //PICTURE_FIELD_LEVELS' 18, for its reason: the deepest field the camera frames whole, which hangs the layout
        //highest. Every design here is drawn in an even number of courses, so the offset is even.
        private const byte SIL_FIELD = PICTURE_FIELD_LEVELS;

        /// <summary>What every silhouette is cut from: black, the one ink the chapter never changes.</summary>
        private const BallType SILHOUETTE_INK = BallType.Type8;

        /// <summary>
        /// Inert: the aurora replaces the sky and states its own light rig (<c>SceneRenderer.ReplacesSky</c>), so
        /// the dome number changes nothing. Every level names the same one anyway, so DescribeBlock has something
        /// to agree with — the Grid's and the Mirage's own practice.
        /// </summary>
        private const byte SKY_SILHOUETTES = 13;

        /// <summary>
        /// One of the chapter's solids: a part function over the raw lattice (0 for air), the colour of every cell
        /// it fills, and optionally its kinds and a reveal's payoff.
        /// </summary>
        private static Design SilhouetteSolid(string name, byte depth, int shots, int ceilingStep,
            Func<int, int, int, int> part, Func<int, int, int, BallType> colour,
            Func<int, int, int, BallKind> kind = null, Func<int, int, int, bool> payoff = null, bool payoffInSight = false) => new()
        {
            File = name + ".json",
            Name = name,
            Grid = SIL_GRID,
            Depth = depth,
            FieldLevels = SIL_FIELD,
            Scene = SceneKind.Aurora,
            Sky = SKY_SILHOUETTES,
            Music = MUSIC_SILHOUETTES,
            Balls = BALLS_SILHOUETTES,
            Shots = shots,
            CeilingStep = ceilingStep,
            OccupiedBlock = (x, z, i, d) => part(x, z, i) != 0,
            BlockColour = colour,
            BlockKind = kind == null ? null : (x, z, i, d) => kind(x, z, i),
            Payoff = payoff == null ? null : (x, z, r, ang, i, d) => payoff(x, z, i),
            PayoffInSight = payoffInSight,
        };

        /// <summary>How many courses below the glass a layout level is: 0 is the anchor course.</summary>
        private static int SilCourse(int i, byte depth) => depth - 1 - i;

        /// <summary>The cell's centred plan offsets and its round radius from the axis the gun orbits.</summary>
        private static float SilPlan(int x, int z, int i, out float dx, out float dz)
        {
            Centred(x, z, i, SIL_GRID, out dx, out dz);
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Whether a cell is THE one of its course nearest to the plan point (<paramref name="px"/>,
        /// <paramref name="pz"/>). Taken on every course, these are a vertical chain one ball thick: the nearest cells
        /// of two neighbouring courses are always half a cell apart in both x and z, which is a cross-level
        /// neighbour, so the chain is connected whatever the point. Only glass may be drawn so thin (the Mirage's law).
        /// </summary>
        private static bool NearestTo(float dx, float dz, float px, float pz) =>
            dx - px > -HALF && dx - px <= HALF && dz - pz > -HALF && dz - pz <= HALF;

        /// <summary>Which of <paramref name="wedges"/> equal wedges round the axis a plan offset is in, turned by <paramref name="turn"/>.</summary>
        private static int SilWedge(float dx, float dz, int wedges, float turn = 0f) =>
            SectorIndex(MathF.Atan2(dz, dx), turn, wedges);

        /// <summary>
        /// How far inside its ink a bitmap cell is: 1 on the ink's edge, 2 one cell in, and so on — the Chebyshev
        /// distance to the nearest pixel that is not ink, the outside of the bitmap counting as not ink.
        /// </summary>
        private static int InkDepth(string[] bitmap, int column, int row)
        {
            for (int d = 1; d < 8; d++)
                for (int dr = -d; dr <= d; dr++)
                    for (int dc = -d; dc <= d; dc++)
                        if (SYMBOL_INK.IndexOf(PixelAt(bitmap, column + dc, row + dr)) < 0) return d;

            return 8;
        }

        /// <summary>
        /// Whether a background cell of <paramref name="bitmap"/> has ink above it in its own column — the cells a
        /// silhouette's ground leaves empty, so the figure's lower edge is its own outline (#556).
        /// </summary>
        private static bool UnderInk(string[] bitmap, int column, int row)
        {
            if (SYMBOL_INK.IndexOf(PixelAt(bitmap, column, row)) >= 0) return false;

            for (int above = row - 1; above >= 0; above--)
                if (SYMBOL_INK.IndexOf(PixelAt(bitmap, column, above)) >= 0) return true;

            return false;
        }

        private static readonly BallType[] SIL_GROUND = { BallType.Type4, BallType.Type5 };   //white, cyan

        /// <summary>How far a point is from a line segment, in the plane both are given in.</summary>
        private static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float t = Math.Clamp(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy), 0f, 1f);
            float ex = px - (ax + t * vx), ey = py - (ay + t * vy);
            return MathF.Sqrt(ex * ex + ey * ey);
        }

        //=== 1. FISH: a relief, among its shoal ==========================================================

        private const byte FISH_DEPTH = 14;

        //How many cells the body swells out of the screen on each side at most, a cell per step in from its outline
        private const int FISH_SWELL = 2;

        //THE SECOND LEVEL DRAWN TO A LENGTH (#1278: 36 to 80 same-colour groups, each a thing a player can name), by the
        //template the owner approved on Cat: the figure stays cell for cell and what the level gains hangs ROUND it.
        //His choice of 2026-12-02 was to finish this chapter first, "a different kind of hung piece for every level".
        //
        //Cat's pieces are strings of beads. These are FLAT PUPPETS on threads: little fish one ball thick in the plane
        //that faces the stand, as the chapter's shadow play is. A course of the lattice and the one under it stand half
        //a cell apart, so a sheet of them is a triangle mesh, stiff in its own plane, and a picture is drawn in it on
        //half cells (PuppetCell).
        //
        //⚠ WHERE THEY HANG IS SET BY THE PICTURE: THIS ONE FILLS THE FIELD'S WIDTH, and Cat's curtain did not. Anything
        //hung before the screen stands over the picture as the stand sees it, a ball of thread as large as a ball of
        //the fish: the first draft's minnows before the screen, on threads that crossed the head and the tail, left a
        //black blob behind a jumble. What the stand's view has room for is the screen's two margins (two cells of check
        //beside the head and beside the tail) and the air under the belly, where what hangs BEHIND the screen shows
        //while the screen hides its thread. So two threads frame the picture, and the rest is the shadow play's
        //backstage: the walk round finds the threads, and the cheap shots with them.
        //
        //He played it: "it looks good and plays well too. With those tatters added the level is suddenly more varied:
        //before, the player shot down the striped, sail-like background, relatively dull; now he has to move the cannon
        //more and alternate what he shoots at." ⚠ So what a hung piece is FOR: targets of another kind, spread round
        //the picture, so the gun moves and the aim changes. Tatters, not fish: as on Cat, nothing rests on the name.

        /// <summary>
        /// The fish, and the chapter's opener: the picture the chapter used to be, swelling into a solid, among a shoal.
        /// The black fish stands a cell proud of its screen for every step in from its outline, front and back, up to
        /// <see cref="FISH_SWELL"/>, so from the stand it is the picture the player knows and walked round it is a body
        /// with a back. One ink: the whole fish is one group, the attractive shot, and the screen's check (white and
        /// cyan, nothing under the fish, #556) and the eight little fish on gold threads round it are the work.
        /// <para>
        /// 46 shots and the glass every 9, as it had: the play probe clears it in 33 shots (25 to 40 over eight deals)
        /// where the fish alone took 12, in 40 groups where that had 18, and at this budget it hung 0 times in 5 with
        /// the line never nearer than 2.9.
        /// </para>
        /// </summary>
        private static Design Fish() => SilhouetteSolid("Fish", FISH_DEPTH, shots: 46, ceilingStep: 9, FishPart, FishColour);

        private static readonly string[] FISH =
        {
            "...............",
            "...............",
            "......###......",
            ".....####......",
            "...######...#..",
            "..########.##..",
            "..###########..",
            "..###########..",
            "..########.##..",
            "...######...#..",
            ".....###.......",
            "...............",
        };

        /// <summary>
        /// The fish and its screen on course <paramref name="row"/> (0 at the glass), which is the bitmap's row: 0 for
        /// air, 1 for the screen, 2 for the fish. Nothing under the bitmap's last row.
        /// </summary>
        private static int FishFigure(int x, int z, int row)
        {
            int column = x - 1;
            if (column < 0 || column >= FISH[0].Length || row >= FISH.Length) return 0;

            if (SYMBOL_INK.IndexOf(PixelAt(FISH, column, row)) >= 0)
            {
                int swell = Math.Min(InkDepth(FISH, column, row) - 1, FISH_SWELL);
                return z >= 7 - swell && z <= 8 + swell ? 2 : 0;
            }

            return (z == 7 || z == 8) && !UnderInk(FISH, column, row) ? 1 : 0;
        }

        /// <summary>The screen's check on course <paramref name="row"/>: diagonal blocks two cells square.</summary>
        private static BallType FishGround(int x, int row) => Band((x - 1) / 2 + row / 2, SIL_GROUND);

        /// <summary>
        /// A flat puppet on its thread: the plan cell its picture's first column stands on (on the levels of the
        /// picture's second row), the plan row it hangs in, the course (0 at the glass) of its top row, and the course
        /// its thread starts on: the glass, or under the puppet it hangs from.
        /// </summary>
        private readonly record struct Puppet(int X, int Z, int Top, int From = 0);

        //A little fish, nose to the left as the big one's is: a body of seven ('#', the hexagon a ball and its six
        //neighbours in the sheet make) and a tail of three ('>'). A column is HALF a cell, and a row stands half a cell
        //off the rows above and under it, so a row's balls are on every second column and the rows alternate.
        private static readonly string[] MINNOW =
        {
            ".#.#...>",
            "#.#.#.>.",
            ".#.#...>",
        };

        //The same fish hung by its mouth, as one on a line is: the body, and its tail under it.
        private static readonly string[] MINNOW_HOOKED =
        {
            ".#.#.",
            "#.#.#",
            ".#.#.",
            "..>..",
            ".>.>.",
        };

        //Which cell of its plan row a puppet's thread runs down, counted from the puppet's own. A swimming minnow's is
        //over the one top ball that stands nearest the weight's middle (seven balls of body about column 2, three of
        //tail about column 7), so it hangs level and the thread's last ball rests on that ball alone; a hooked one's
        //is over its middle and rests on both balls of its top row.
        private const int MINNOW_THREAD = 2;
        private const int HOOKED_THREAD = 1;

        //Four swim, none over the big fish as the stand sees it: two low behind the screen, which the stand sees under
        //the big fish's belly while the screen hides their threads, and two high behind it for the walk.
        //⚠ Two in one plan row keep a whole cell of air between them, and two rows of them a whole row: PuppetCell's
        //rows reach four cells from X or five, by the level. Research/Level-Length/pieces.py lists a file's hanging
        //pieces: seven here, the fish with its screen and six threads.
        //⚠ A swimmer struck on its tail tips over, and its tail dips well under where it hung: with the two low ones a
        //course lower (their last course the layout's last), one dipped 1.6 in the sag probe, shot 18 of a deal, and
        //came 0.33 from the line with two of the glass's steps taken. A thing that hangs upright cannot (the hooked
        //ones, Cat's strings), so what lies level is kept a course over the layout's last.
        private static readonly Puppet[] SHOAL =
        {
            new(3, 3, 10), new(9, 3, 10),
            new(2, 1, 3), new(8, 1, 5),
        };

        //Four are hooked, two to a thread before each of the screen's margins: the pendulums the stand sees whole, and
        //the gold lines that frame the picture. The lower hangs from the upper's tail by one ball of thread, which is
        //the tail's own colour and so one group with it. ⚠ Two on a thread have tops of one parity, or the lower
        //stands half a cell off the thread.
        private static readonly Puppet[] HOOKED =
        {
            new(1, 12, 3), new(1, 12, 9, From: 8),
            new(13, 12, 3), new(13, 12, 9, From: 8),
        };

        /// <summary><see cref="FishFigure"/>'s 0 to 2, and round it 3 a thread, 4 a minnow's body and 5 its tail.</summary>
        private static int FishPart(int x, int z, int i)
        {
            int k = SilCourse(i, FISH_DEPTH);
            int figure = FishFigure(x, z, k);
            if (figure != 0) return figure;

            foreach (Puppet hung in SHOAL)
            {
                int part = MinnowPart(hung, MINNOW, MINNOW_THREAD, x, z, i, k);
                if (part != 0) return part;
            }

            foreach (Puppet hung in HOOKED)
            {
                int part = MinnowPart(hung, MINNOW_HOOKED, HOOKED_THREAD, x, z, i, k);
                if (part != 0) return part;
            }

            return 0;
        }

        /// <summary>What one minnow holds at a cell: 0 nothing, 3 its thread, 4 its body, 5 its tail.</summary>
        private static int MinnowPart(Puppet hung, string[] picture, int thread, int x, int z, int i, int k)
        {
            if (z != hung.Z) return 0;
            if (k < hung.Top) return k >= hung.From && x == hung.X + thread ? 3 : 0;

            return PuppetCell(hung, picture, x, i, k, FISH_DEPTH) switch
            {
                '#' => 4,
                '>' => 5,
                _ => 0,
            };
        }

        /// <summary>
        /// What a puppet's picture holds at a cell of its plan row, '.' for nothing. The picture's columns are half
        /// cells: its column 0 stands on cell X on the levels of its SECOND row's parity, where a ball stands on the
        /// cell itself or half a cell on by the level's shift, and on the other levels every ball is half a cell off
        /// those, which is the lattice's own offset between a course and the next.
        /// </summary>
        private static char PuppetCell(Puppet hung, string[] picture, int x, int i, int k, byte depth)
        {
            int row = k - hung.Top;
            if (row < 0 || row >= picture.Length) return '.';

            int anchorShift = (depth - 1 - (hung.Top + 1)) & 1;
            int column = 2 * x + (i & 1) - (2 * hung.X + anchorShift);

            return column >= 0 && column < picture[row].Length ? picture[row][column] : '.';
        }

        //ONE KIND OF THING, ONE LOOK (Cat's lesson): every minnow is orange with a gold tail on a gold thread, colours
        //nothing else in the level wears and the aurora's sky does not hold. The thread is the chapter's: gold, as the
        //lanterns' is, so what Cat teaches of a thread (the high thin shot takes all that hangs on it) holds here.
        //A draft with magenta tails and threads was all thread: the loudest colour in the frame on its thinnest part.
        private const BallType MINNOW_BODY = BallType.Type9;     //orange
        private const BallType MINNOW_TAIL = BallType.Type7;     //yellow, and the thread's

        private static BallType FishColour(int x, int z, int i) => FishPart(x, z, i) switch
        {
            2 => SILHOUETTE_INK,
            3 => MINNOW_TAIL,
            4 => MINNOW_BODY,
            5 => MINNOW_TAIL,
            _ => FishGround(x, SilCourse(i, FISH_DEPTH)),
        };

        //=== 2. UMBRELLA: a solid of revolution in the rain, and the campaign's first glass ===============

        private const byte UMBRELLA_DEPTH = 14;

        private const int UMBRELLA_RIM = 5;             //the canopy's last course
        private const float UMBRELLA_CROWN = 3.4f;      //the canopy's radius against the glass
        private const float UMBRELLA_FLARE = 0.6f;      //how much wider each course down
        private const float UMBRELLA_SKIN = 2.0f;       //how deep each course of the canopy is, in plan
        private const float UMBRELLA_TIP = 1.2f;        //the ferrule at the crown, the handle's colour
        private const int UMBRELLA_GORES = 12;
        private const float UMBRELLA_TURN = 0.03f;      //keeps every cell off a gore's edge

        //THE UMBRELLA IN THE RAIN (#1278): the third level drawn to the length target, by the template of Cat and
        //Fish: the figure stays and what the level gains hangs ROUND it, a kind of piece of its own.
        //
        //Here it is RAIN, and the rain is the level's glass, the campaign's first. A string of rain is one column of
        //balls from the glass, links of two cyan balls and drops of two glass balls by turns, a drop at its end. A
        //landing beside a drop colours both its balls and the three fall with all that hangs under them, in any
        //colour: the rule states itself on the first shot that meets glass. Landed in cyan the drop joins the links
        //above and under it, and they go together; and a cyan ball on a string's top link takes the whole string.
        //
        //THE GLASS IS THE RAIN'S ALONE (the owner, on playing the prototype, 2026-12-02). The umbrella had an icicle
        //of glass under every gore, the chapter's first glass before there was rain; with the rain round it he asked
        //for them off the figure: "the glass that is the rain is enough".
        //
        //⚠ GLASS IS LENGTH THE GROUP COUNT DOES NOT SHOW: a drop is no colour group, and each costs the play probe a
        //shot. With the icicles still on the umbrella, twelve strings (41 groups, 28 drops) took it 56 shots, over the
        //target's 53, and eight (33 groups, 20 drops) took 42; these eight round the bare umbrella take 39. Read a
        //glass level's length from the probe, never from its groups.
        //
        //WHERE IT FALLS IS SET BY THE FIGURE: the canopy is round and the field is square, its rim 6.4 from the axis
        //where the field's edge is 7, so the rain falls along the field's edges, clear of the rim (which the lattice
        //would brace it to: an edge's middle cells stand beside the rim's) and never under the canopy.

        /// <summary>One string of rain: the plan cell it falls down and how many courses long it is, from the glass.</summary>
        private readonly record struct RainString(int X, int Z, int Length);

        //How many balls a link is and a drop is: two, so a landing beside a drop makes three with it
        private const int RAIN_LINK = 2;

        //Eight, two on every edge of the field, long and short by turns round it, so every side of the walk has both
        //before it. Off each edge's middle, where a string would stand beside the canopy's rim.
        private static readonly RainString[] RAIN =
        {
            new(4, 15, 8), new(12, 15, 12),
            new(15, 12, 8), new(15, 4, 12),
            new(12, 1, 8), new(4, 1, 12),
            new(1, 4, 8), new(1, 12, 12),
        };

        //The rain's links: cyan, which nothing else in the level wears and the aurora's sky does not hold
        private const BallType RAIN_WATER = BallType.Type5;

        /// <summary>
        /// An umbrella in the rain. The umbrella is a solid of revolution hung by its own crown: a stepped canopy of
        /// twelve gores in black and white, each reaching the glass alone, and a red ferrule, shaft and hook in one
        /// group, the hook hanging lowest and in front of the gun; it reads as an umbrella from every side of the
        /// walk. Round it, along the field's edges, eight strings of rain (<see cref="RAIN"/>), which carry the
        /// campaign's FIRST GLASS.
        /// <para>
        /// 54 shots and the glass every 10: the play probe clears it in 39 shots (36 to 41 over eight deals), and at
        /// this budget it hung 0 times in 5 with the line never nearer than 2.6 and thirteen shots to spare in the
        /// dearest deal. The owner cleared the prototype, which still had its icicles, in about 27 and about 22 (#1279).
        /// </para>
        /// </summary>
        private static Design Umbrella() => SilhouetteSolid("Umbrella", UMBRELLA_DEPTH, shots: 54, ceilingStep: 10,
            UmbrellaPart, UmbrellaColour, UmbrellaKind);

        /// <summary>
        /// 0 for air, 1 for the canopy, 2 for the ferrule, the shaft and the hook, 3 for a link of the rain and 4 for
        /// a drop of it.
        /// </summary>
        private static int UmbrellaPart(int x, int z, int i)
        {
            int k = SilCourse(i, UMBRELLA_DEPTH);
            float r = SilPlan(x, z, i, out float dx, out float dz);

            if (k <= UMBRELLA_RIM)
            {
                float outer = UMBRELLA_CROWN + UMBRELLA_FLARE * k;
                float inner = k == 0 ? 0f : outer - UMBRELLA_SKIN;
                if (k == 0 && r <= UMBRELLA_TIP) return 2;
                if (r <= outer && r >= inner) return 1;
            }

            //The shaft down the middle, and the hook at its foot curling towards +x and up again
            if (MathF.Abs(dx) <= HALF && MathF.Abs(dz) <= HALF && k >= 1 && k <= UMBRELLA_DEPTH - 2) return 2;
            if (MathF.Abs(dz) <= 0.6f)
            {
                if (k >= UMBRELLA_DEPTH - 2 && dx >= 0f && dx <= 3f) return 2;
                if (k >= UMBRELLA_DEPTH - 4 && dx >= 2f && dx <= 3f) return 2;
            }

            foreach (RainString rain in RAIN)
                if (x == rain.X && z == rain.Z && k < rain.Length)
                    return k / RAIN_LINK % 2 == 0 ? 3 : 4;

            return 0;
        }

        private static BallType UmbrellaColour(int x, int z, int i)
        {
            switch (UmbrellaPart(x, z, i))
            {
                case 2: return BallType.Type1;       //red handle
                case 3: return RAIN_WATER;
                case 4: return BallType.Type4;       //glass: unread
            }

            SilPlan(x, z, i, out float dx, out float dz);
            return SilWedge(dx, dz, UMBRELLA_GORES, UMBRELLA_TURN) % 2 == 0 ? SILHOUETTE_INK : BallType.Type4;
        }

        private static BallKind UmbrellaKind(int x, int z, int i) =>
            UmbrellaPart(x, z, i) == 4 ? BallKind.Transparent : BallKind.Normal;

        //=== 3. BELL: a hollow bell with a clapper sealed behind a glass floor ===========================

        private const byte BELL_DEPTH = 10;

        //The bell's outer radius course by course from the glass: a rounded shoulder, a waist, a flared lip
        private static readonly float[] BELL_OUTER = { 2.6f, 3.3f, 3.5f, 3.5f, 3.6f, 3.8f, 4.1f, 4.6f, 5.2f, 5.7f };
        private const float BELL_WALL = 1.3f;
        private const int BELL_LID = 2;               //solid courses against the glass
        private const float BELL_CROWN = 1.6f;        //the crown ring in the lid, round the clapper's cord
        private const int BELL_STAVES = 12;
        private const float BELL_TURN = 0.03f;
        private const int BELL_LIP = 8;               //the lip band's first course
        private const int BELL_CLAPPER = 5;           //the clapper's first course
        private const float BELL_RIB = HALF;          //the floor's cross of ribs

        /// <summary>
        /// A hollow bell hung by its shoulder, staves of black and yellow round a white crown, its mouth closed by a floor
        /// of glass in four panes on a white cross of ribs, and the red clapper sealed inside on its own cord (a reveal,
        /// <see cref="Design.Payoff"/>). ⚠ The glass does not show it: from the stand the floor reads as the dark of the
        /// hollow, and the red is a glint between the staves, clearest from forty-five degrees round. A landing under a
        /// pane colours it; in white it joins the lip band and the ribs and the whole floor drops at once, which is the
        /// way in. The floor is also where a ball that suits nothing yet can go without breaking the multiplier (the
        /// owner's: a red one, while the clapper cannot be reached). Round the bell hang six swags
        /// (<see cref="BELL_SWAGS"/>, #1278).
        /// <para>
        /// 54 shots and the glass every 10: the play probe clears it in 43 shots (36 to 46 over eight deals), and in
        /// the sag probe it hung 0 times in 5 with the line never nearer than 4.9 and eleven shots to spare in the
        /// dearest deal. The owner cleared the prototype in about 25, a shot a swag on its top bar (#1279).
        /// </para>
        /// </summary>
        private static Design Bell() => SilhouetteSolid("Bell", BELL_DEPTH, shots: 54, ceilingStep: 10,
            SwagPart, SwagColour, BellKind, payoff: (x, z, i) => BellPart(x, z, i) == 5);

        /// <summary>0 air, 1 a stave, 2 the crown ring, 3 the lip band and the floor's ribs, 4 the floor's glass, 5 the clapper and its cord.</summary>
        private static int BellPart(int x, int z, int i)
        {
            int k = SilCourse(i, BELL_DEPTH);
            if (k >= BELL_OUTER.Length) return 0;

            float r = SilPlan(x, z, i, out float dx, out float dz);
            float outer = BELL_OUTER[k];
            if (r > outer) return 0;

            bool cord = MathF.Abs(dx) <= HALF && MathF.Abs(dz) <= HALF;

            if (k < BELL_LID) return cord ? 5 : r <= BELL_CROWN ? 2 : 1;

            float inner = outer - BELL_WALL;
            if (r >= inner) return k >= BELL_LIP ? 3 : 1;

            //The floor across the mouth: glass in four panes between a cross of ribs
            if (k == BELL_OUTER.Length - 1)
                return MathF.Abs(dx) <= BELL_RIB || MathF.Abs(dz) <= BELL_RIB ? 3 : 4;

            //The cavity, with the clapper hanging in it on its cord, two courses of air clear of the floor
            if (k < BELL_CLAPPER) return cord ? 5 : 0;
            if (k == BELL_CLAPPER) return r <= 1.3f ? 5 : 0;
            if (k == BELL_CLAPPER + 1) return r <= 0.8f ? 5 : 0;
            return 0;
        }

        private static readonly BallType[] BELL_STAVE_COLOURS = { SILHOUETTE_INK, BallType.Type7 };   //black, yellow

        private static BallType BellColour(int x, int z, int i)
        {
            switch (BellPart(x, z, i))
            {
                case 5: return BallType.Type1;     //red clapper
                case 2: return BallType.Type4;     //white crown
                case 3: return BallType.Type4;     //white lip band and ribs
                case 4: return BallType.Type5;     //glass: unread
            }

            SilPlan(x, z, i, out float dx, out float dz);
            return BELL_STAVE_COLOURS[SilWedge(dx, dz, BELL_STAVES, BELL_TURN) % 2];
        }

        private static BallKind BellKind(int x, int z, int i) =>
            BellPart(x, z, i) == 4 ? BallKind.Transparent : BallKind.Normal;

        //THE BELL AMONG ITS SWAGS (#1278): the fourth level drawn to the length target, by the
        //template of Cat, Fish and Umbrella: the figure stays cell for cell and what the level gains hangs ROUND it, a
        //kind of piece of its own.
        //
        //Here it is a SWAG, the first piece hung by two ends: a bar against the glass, a thread from each of its ends
        //and a second bar joining their feet. A string cut anywhere falls; a swag cut at one thread SWINGS from the
        //other, foot and all, and is still there to shoot ("we want the physics to be seen, it is the core of the
        //game"). And ONE SHOT ON ITS TOP BAR TAKES IT WHOLE: the high thin shot takes four groups, the low wide one
        //takes one.
        //
        //THE TOP BAR AND THE COUNT ARE THE OWNER'S (2026-12-02). He played the first form, eight swags of two threads
        //and a foot, every thread to the glass alone: fun, but "there are too many loops, the level takes quite long
        //to finish", and they should either fall "each also to one shot, a joined top course", or be fewer. He cleared
        //it in about 40 and 37 shots of 54 and ran out once, where the play probe takes 42: with no shortcut to find
        //(a swag was two shots at best) his shots were the probe's. Of the form below: "the length is good now, the top
        //bar is practical", and about 25 shots.
        //
        //⚠ A TOP BAR ALONE MAKES THE LEVEL LONGER IN THE PROBE'S HANDS, NOT SHORTER: it is one more group a swag, and
        //a player who does not aim for it clears four groups where there were three. Eight swags with top bars took
        //the probe 49 shots (38 to 56) where they had taken 42. So both of his ways are taken: SIX swags, each with
        //its top bar, take it 40 (39 to 42), and a player who shoots the top bars spends six shots on all of them.
        //
        //⚠ A SWAG CUT AT ONE END IS A CHAIN AS LONG AS ITS THREAD AND ITS FOOT TOGETHER, and a bar's balls are a whole
        //ball apart where a thread's are 0.71: it reaches 0.71 a course of its drop and 1 a ball of its foot under the
        //glass. Swags a course longer than these (drops of 5 and 6) reached 8.2, where the bell's foot is at 6.4: in one
        //deal of eight a cut swag with unmatched balls stuck on its end swung 4.2 down in one shot's aftermath and came
        //0.8 from the line. At drops of 4 and 5 the line is never nearer than 4.0 (6.1 is the bell at rest), and the
        //deepest swing is 2.3. A piece that can be freed is drawn no longer than the figure is deep.
        //
        //THE THREADS ARE NOT GOLD HERE: the bell's staves are black and yellow, and yellow threads beside them made one
        //yellow jumble of bell and loops from the stand. Cyan and magenta are the two colours the bell does not wear.
        //
        //WHERE THEY HANG IS SET BY THE FIGURE: a bell is narrow at its shoulder and wide at its lip, so the room is
        //high, along the field's edges and above the lip, and none hangs before the middle of the bell. A swag's end
        //stands two cells from the next edge's, or the lattice ties their threads across the corner.

        /// <summary>
        /// One swag: a loop hung from the glass by BOTH its ends: a top bar on the course against the glass, a thread
        /// from each of its ends, and the foot bar that joins their feet. It lies along x in the plan row
        /// <paramref name="Row"/>, or turned, along z in the plan column of that number; its threads stand in the
        /// cells <paramref name="From"/> and <paramref name="To"/>, and the foot is on the course <paramref name="Drop"/>.
        /// </summary>
        private readonly record struct Swag(int From, int To, int Row, int Drop, bool Turned = false);

        //Six: two on the front edge and two on the back, either side of the bell, and one in the middle of each side;
        //a drop of four and of five by turns
        private static readonly Swag[] BELL_SWAGS =
        {
            new(2, 5, 15, 4), new(11, 14, 15, 5),
            new(2, 5, 1, 5), new(11, 14, 1, 4),
            new(7, 10, 1, 5, Turned: true), new(7, 10, 15, 4, Turned: true),
        };

        /// <summary><see cref="BellPart"/>'s 0 to 5, and round it 6 a thread of a swag and 7 a bar of it, the top one or the foot.</summary>
        private static int SwagPart(int x, int z, int i)
        {
            int figure = BellPart(x, z, i);
            if (figure != 0) return figure;

            int k = SilCourse(i, BELL_DEPTH);

            foreach (Swag swag in BELL_SWAGS)
            {
                int along = swag.Turned ? z : x;
                int across = swag.Turned ? x : z;
                if (across != swag.Row || along < swag.From || along > swag.To) continue;

                if (k == 0 || k == swag.Drop) return 7;
                if (k < swag.Drop && (along == swag.From || along == swag.To)) return 6;
            }

            return 0;
        }

        //Neither is in the bell (black, yellow, white, the red clapper), so a swag is told from it at a glance
        private const BallType SWAG_THREAD = BallType.Type5;     //cyan
        private const BallType SWAG_BAR = BallType.Type6;        //magenta

        private static BallType SwagColour(int x, int z, int i) => SwagPart(x, z, i) switch
        {
            6 => SWAG_THREAD,
            7 => SWAG_BAR,
            _ => BellColour(x, z, i),
        };

        //=== 4. CAT: a black cat puppet before its curtain, among strings of lanterns hung round it =====

        private const byte CAT_DEPTH = 14;

        //The curtain behind the puppet: two cells thick, hung from the glass by its top edge
        private const float CAT_SCREEN = 4.6f;
        private const int CAT_SCREEN_COURSES = 11;
        private const int CAT_SCREEN_Z = 5;

        //THE FIRST LEVEL DRAWN TO A LENGTH (#1278). A level lasts 45 to 90 seconds, about 36 to 80 same-colour groups
        //(#1274), and the groups have to be ones a player can read: the owner played this cat cut into bricks of its own
        //colours and saw "only wholly random jumbles of balls". Of the cat he said: "I like that cat and would like to
        //leave it there - the black shape with the transparent eyes; the screen behind it may change as needed."
        //
        //So the cat is what it was, cell for cell (CatFigure), and what the level gained hangs ROUND it: strings of
        //lanterns on threads. A thread is one column of balls from the glass; a lantern is the six-ball octahedron the
        //lattice makes by itself (a ball, the four it rests on, the one under those). Each string is a pendulum that
        //touches nothing ("we want the physics to be seen, it is the core of the game"), and it carries two lanterns, so
        //its top thread holds three groups under it: the high thin shot takes four groups, the low wide one takes one.
        //
        //He played it and called it a good template: "interesting and fun round the black cat, and the level lasts tens
        //of seconds because of them, at least on a first play". ⚠ He did not see lanterns: "the bacon strips, the red and
        //yellow stripes you called lanterns, which would never have occurred to me". A hung piece has to be distinct and
        //fun to shoot; it need not be recognised as what its author named it, and nothing may rest on that it is.

        /// <summary>
        /// A black cat puppet in the round, sitting before its curtain - the chapter's shadow play made solid: a head
        /// with two glass eyes and ears that reach the glass (it hangs by them as well as against the curtain), the body
        /// it sits on, a tail curled round its feet. The curtain is upright stripes in two pale colours, and eight strings
        /// of red lanterns on gold threads hang round the two. The cat is one group, the attractive shot; the strings
        /// and the curtain are the work.
        /// <para>
        /// 44 shots and the glass every 9: the play probe clears it in 31 shots, 29 to 34 over eight deals, so a careful
        /// player ends with about ten left where the levels of #1279 leave dozens, and the four steps a whole budget
        /// brings leave the lowest lantern 1.56 over the line, clear of a swing.
        /// </para>
        /// </summary>
        private static Design Cat() => SilhouetteSolid("Cat", CAT_DEPTH, shots: 44, ceilingStep: 9, CatPart, CatColour, CatKind);

        /// <summary>The cat and its curtain: 0 air, 1 the curtain, 2 the cat, 3 an eye (glass).</summary>
        private static int CatFigure(int x, int z, int i)
        {
            int k = SilCourse(i, CAT_DEPTH);
            float below = k * INV_SQRT_TWO;
            SilPlan(x, z, i, out float dx, out float dz);

            if (z == CAT_SCREEN_Z || z == CAT_SCREEN_Z + 1)
                return k < CAT_SCREEN_COURSES && MathF.Abs(dx) <= CAT_SCREEN ? 1 : 0;

            //Its eyes, a pair of glass balls each on the face
            if ((k == 4 || k == 5) && (NearestTo(dx, dz, -0.8f, 1.8f) || NearestTo(dx, dz, 0.8f, 1.8f))) return 3;

            //The head, its ears, the body it sits on and the tail curled round its feet
            float hy = below - 3.6f;
            if (dx * dx + dz * dz + hy * hy <= 1.9f * 1.9f) return 2;
            //The ears reach the glass: the puppet hangs by them as well as against its curtain, a second load path
            if (k <= 2 && MathF.Abs(MathF.Abs(dx) - 1.2f) <= (k < 2 ? 0.5f : 0.9f) && MathF.Abs(dz) <= 0.6f) return 2;

            float by = (below - 6.5f) / 2.0f;
            if (dx * dx / (2.6f * 2.6f) + dz * dz / (2.0f * 2.0f) + by * by <= 1f) return 2;

            if (MathF.Abs(dz - 0.6f) <= 0.6f
                && (SegmentDistance(dx, below, 2.0f, 8.0f, 4.0f, 8.3f) <= 0.65f
                    || SegmentDistance(dx, below, 4.0f, 8.3f, 4.7f, 6.4f) <= 0.65f))
                return 2;

            return 0;
        }

        /// <summary>
        /// One string of two lanterns: the plan cell its thread runs down, and the course (0 at the glass) each lantern's
        /// top ball stands on.
        /// </summary>
        private readonly record struct LanternString(int X, int Z, int First, int Second);

        //How many courses a lantern takes: its top ball, the four under it, the ball under those
        private const int LANTERN_COURSES = 3;

        //Eight strings round the cat, in mirrored pairs: two at the front that frame it, two at the front corners hung
        //lower, so the lanterns fall away from the cat like a curtain drawn back, and four behind the curtain that only
        //the walk shows whole (from the stand their low lanterns show under the curtain's hem). A lantern whose top ball
        //stands on an even course is centred on X - 8, on an odd course on X - 8.5 (see InLantern), so a pair mirrors
        //across the cat's own plane at 16 - X and 17 - X.
        //⚠ No cell of a string may touch the cat, its curtain or another string: one that does is braced to it by the
        //lattice and does not swing (the first draft's flank strings stood beside the tail and the curtain's edge and
        //were three pieces of the cat's own body). Research/Level-Length/pieces.py lists a file's hanging pieces.
        //⚠ Seen from the stand, strings one behind another are one red and gold lump: a ninth at the left flank, where
        //the right has the tail, put four in a row there and the side stopped reading as strings.
        private static readonly LanternString[] CAT_LANTERNS =
        {
            new(12, 13, 2, 8), new(4, 13, 2, 8),
            new(15, 12, 5, 11), new(2, 12, 5, 11),
            new(14, 3, 3, 9), new(3, 3, 3, 9),
            new(10, 2, 4, 10), new(6, 2, 4, 10),
        };

        /// <summary><see cref="CatFigure"/>'s 0 to 3, and round it 4 a thread and 5 a lantern.</summary>
        private static int CatPart(int x, int z, int i)
        {
            int figure = CatFigure(x, z, i);
            if (figure != 0) return figure;

            int k = SilCourse(i, CAT_DEPTH);

            foreach (LanternString hung in CAT_LANTERNS)
            {
                if (InLantern(hung, hung.First, x, z, i, k) || InLantern(hung, hung.Second, x, z, i, k)) return 5;

                //The thread: from the glass to the first lantern, and from under it to the second
                if (x == hung.X && z == hung.Z && (k < hung.First || (k >= hung.First + LANTERN_COURSES && k < hung.Second)))
                    return 4;
            }

            return 0;
        }

        /// <summary>
        /// Whether a cell is in the lantern whose top ball stands on course <paramref name="top"/> of a string: that ball
        /// on the thread's own cell, the four it rests on a course down, and the ball under those, on the thread's cell
        /// again. The four are the top ball's own lower neighbours, which the lattice's half-cell shift puts to one side
        /// or the other by the top ball's level.
        /// </summary>
        private static bool InLantern(LanternString hung, int top, int x, int z, int i, int k)
        {
            if (k == top || k == top + 2) return x == hung.X && z == hung.Z;
            if (k != top + 1) return false;

            //The top ball is a level up from here: on a shifted (odd) level its four stand at its own cell and the next,
            //on an unshifted one at its own cell and the one before
            int low = (i + 1) % 2 != 0 ? 0 : -1;

            return x >= hung.X + low && x <= hung.X + low + 1 && z >= hung.Z + low && z <= hung.Z + low + 1;
        }

        //ONE KIND OF THING, ONE LOOK: every lantern is red and every thread is gold, colours nothing else in the level
        //wears, so the eye sorts the picture into the cat, its curtain and the strings before it reads a single ball.
        //A draft whose lanterns took two colours and whose threads took the curtain's white, over a curtain of three pale
        //colours in diagonal blocks (the level's first screen), read as nothing: yellow lanterns in front of yellow blocks.
        private const BallType LANTERN = BallType.Type1;           //red
        private const BallType LANTERN_THREAD = BallType.Type7;    //yellow

        //The curtain behind the cat: upright stripes two cells wide in two pale colours. Calm enough to read the black
        //cat and the red lanterns against, and each stripe hangs from the glass by itself.
        private static readonly BallType[] CAT_CURTAIN = { BallType.Type5, BallType.Type4 };   //cyan, white

        private static BallType CatColour(int x, int z, int i) => CatPart(x, z, i) switch
        {
            1 => Band(x / 2, CAT_CURTAIN),
            2 => SILHOUETTE_INK,
            4 => LANTERN_THREAD,
            5 => LANTERN,
            _ => BallType.Type5,      //the eyes' glass: unread
        };

        private static BallKind CatKind(int x, int z, int i) =>
            CatPart(x, z, i) == 3 ? BallKind.Transparent : BallKind.Normal;

        //=== 5. TEAPOT: a sealed pot with the tea in it ==================================================

        private const byte TEAPOT_DEPTH = 10;

        private const float TEAPOT_RADIUS = 4.3f;
        private const float TEAPOT_HEIGHT = 3.3f;
        private const float TEAPOT_CENTRE = 2.2f;
        private const float TEAPOT_CAVITY_RADIUS = 2.6f;
        private const float TEAPOT_CAVITY_HEIGHT = 1.8f;
        private const float TEAPOT_CAVITY_CENTRE = 2.9f;
        private const float TEAPOT_LID = 1.8f;
        private const float TEAPOT_TEA = 1.2f;
        private const float TEAPOT_FOOT = 4.9f;
        private const float TEAPOT_LID_DEPTH = 1.2f;

        /// <summary>
        /// A teapot hung by its lid: a squat round pot in twelve staves of black and white, the lid, spout, handle and a
        /// foot ring red, and the tea sealed inside - orange, hung from the glass on a cord through the lid, in a cavity
        /// no shot reaches until a stave is opened (a reveal). Seventeen groups and no big single shot: the chapter's
        /// middle is worked, not triggered. In the field's four corners hang four cakes (<see cref="CAKES"/>, #1278),
        /// which carry the level's glass.
        /// <para>
        /// 40 shots and the glass every 8, as before the cakes: the play probe clears it in 26 shots (21 to 38 over eight deals), and in the sag
        /// probe it hung 0 times in 5 with the line never nearer than 4.8 and six shots to spare in the dearest deal. The owner cleared the prototype in about
        /// 27 (#1279).
        /// </para>
        /// </summary>
        private static Design Teapot() => SilhouetteSolid("Teapot", TEAPOT_DEPTH, shots: 40, ceilingStep: 8,
            CakePart, CakeColour, (x, z, i) => CakePart(x, z, i) == 7 ? BallKind.Transparent : BallKind.Normal,
            payoff: (x, z, i) => TeapotPart(x, z, i) == 5);

        /// <summary>0 air, 1 the pot, 2 the lid and the foot, 3 the spout, 4 the handle, 5 the tea and its cord.</summary>
        private static int TeapotPart(int x, int z, int i)
        {
            int k = SilCourse(i, TEAPOT_DEPTH);
            float below = k * INV_SQRT_TWO;
            float r = SilPlan(x, z, i, out float dx, out float dz);

            float oy = (below - TEAPOT_CENTRE) / TEAPOT_HEIGHT;
            bool inPot = r * r / (TEAPOT_RADIUS * TEAPOT_RADIUS) + oy * oy <= 1f;

            if (inPot)
            {
                bool cord = MathF.Abs(dx) <= HALF && MathF.Abs(dz) <= HALF;
                float cy = (below - TEAPOT_CAVITY_CENTRE) / TEAPOT_CAVITY_HEIGHT;
                bool inCavity = r * r / (TEAPOT_CAVITY_RADIUS * TEAPOT_CAVITY_RADIUS) + cy * cy <= 1f;

                if (cord && below <= TEAPOT_CAVITY_CENTRE) return 5;
                if (inCavity)
                {
                    float ty = (below - TEAPOT_CAVITY_CENTRE) / 0.8f;
                    return r * r / (TEAPOT_TEA * TEAPOT_TEA) + ty * ty <= 1f ? 5 : 0;
                }

                //The lid against the glass, and a foot ring under the pot where its staves would meet
                return (below <= TEAPOT_LID_DEPTH && r <= TEAPOT_LID) || (below >= TEAPOT_FOOT && r <= 2.2f) ? 2 : 1;
            }

            //The spout: a thick stroke out of the pot's lower left, rising to its lip
            if (dx < 0f) return MathF.Abs(dz) <= 1.1f && SegmentDistance(dx, below, -3.4f, 4.2f, -6.8f, 1.2f) <= 0.9f ? 3 : 0;

            //The handle: a loop out of the pot's right side
            if (MathF.Abs(dz) > 0.6f) return 0;
            float hx = dx - 4.2f, hy = below - 2.6f;
            float d = MathF.Sqrt(hx * hx + hy * hy);
            return d >= 1.2f && d <= 2.1f && dx >= 3.6f ? 4 : 0;
        }

        private static readonly BallType[] TEAPOT_GLAZE = { SILHOUETTE_INK, BallType.Type4 };   //black, white

        private static BallType TeapotColour(int x, int z, int i)
        {
            switch (TeapotPart(x, z, i))
            {
                case 5: return BallType.Type9;     //the tea, orange
                case 2: return BallType.Type1;     //the red lid
                case 3:
                case 4: return BallType.Type1;     //red spout and handle
            }

            SilPlan(x, z, i, out float dx, out float dz);
            return TEAPOT_GLAZE[SilWedge(dx, dz, 12, 0.03f) % 2];
        }

        //THE TEAPOT AMONG ITS CAKES (#1278): the fifth level drawn to the length target, by the
        //template of the four before it: the figure stays cell for cell and what the level gains hangs ROUND it, a
        //kind of piece of its own.
        //
        //Here it is a CAKE: two layers of sponge and a band of glass between them, hung by its upper layer against the
        //glass. It is the owner's word for what he liked in the Concertina (#1290, "a kind of cake, a pastry: it has
        //many dense tiers that differ, as a pastry has layers of different taste and texture"), and the same stack in
        //small (DrawStack). A shot into the glass and the lower layer comes off; a shot on the upper layer takes the
        //cake whole, which is the one-shot way down he asked every hung piece to have (the Bell). Of the level he
        //said: "yes, this level with the little cakes looks good", and cleared it in about 27 shots of the 40.
        //
        //THE GLASS IS THE CAKES' (his ruling of 2026-12-02: glass stays in use from the Umbrella on, and is where a ball
        //that suits nothing yet goes without breaking the multiplier). The Teapot had none: its tea is a sealed payoff
        //and no glass may touch one. Four bands in the corners are in reach from the first shot, on every side of the
        //walk.
        //
        //⚠ AT THIS SIZE THE CAKE HAS NO CHAINS. With a lower layer a cell smaller, hung on chains as the Concertina's
        //plates are, the four chains stood round the middle ball of glass and walled it in (the gate refused it): there
        //is no room for a ring of glass and a row of chains inside three cells. So the two layers are the same size
        //and the glass alone holds the lower one: it falls, where a Concertina's plate drops a notch and hangs.
        //
        //WHERE THEY STAND IS SET BY THE FIGURE: the pot with its spout and its handle fills the field from side to
        //side along x, and before its middle a piece would hide it, so the room is the four corners.

        //A cake's two layers of sponge, half-widths from the glass down. The same, so no chain is drawn between them
        //(DrawStack hangs chains only where the lower plate is the smaller): the lower layer is held by the glass
        private static readonly float[] CAKE_LAYERS = { 1.1f, 1.1f };

        //Where the four cakes stand, as an even level's cells count: one in each corner of the field
        private static readonly (float X, float Z)[] CAKES = { (2.5f, 2.5f), (14.5f, 2.5f), (2.5f, 14.5f), (14.5f, 14.5f) };

        private static readonly Lazy<byte[,,]> TEAPOT_CAKES = new(() =>
        {
            byte[,,] parts = new byte[SIL_GRID, SIL_GRID, TEAPOT_DEPTH];

            foreach ((float cx, float cz) in CAKES)
            {
                //Each on a table of its own: a stack finds its edges by walking in from the field's side
                byte[,,] cake = new byte[SIL_GRID, SIL_GRID, TEAPOT_DEPTH];
                DrawStack(cake, TEAPOT_DEPTH, cx, cz, CAKE_LAYERS, hub: float.MaxValue);

                for (int x = 0; x < SIL_GRID; x++)
                    for (int z = 0; z < SIL_GRID; z++)
                        for (int k = 0; k < TEAPOT_DEPTH; k++)
                            if (cake[x, z, k] != CON_AIR) parts[x, z, k] = cake[x, z, k];
            }

            return parts;
        });

        /// <summary><see cref="TeapotPart"/>'s 0 to 5, and round it 6 a cake's upper layer, 7 its glass and 8 its lower layer.</summary>
        private static int CakePart(int x, int z, int i)
        {
            int figure = TeapotPart(x, z, i);
            if (figure != 0) return figure;

            int k = SilCourse(i, TEAPOT_DEPTH);

            return TEAPOT_CAKES.Value[x, z, k] switch
            {
                CON_GLASS => 7,
                CON_HUB or CON_PETAL => k < PLATE_COURSES ? 6 : 8,
                _ => 0,
            };
        }

        private static BallType CakeColour(int x, int z, int i) => CakePart(x, z, i) switch
        {
            6 => BallType.Type10,     //the upper layer, brown
            7 => BallType.Type4,      //glass: unread
            8 => BallType.Type6,      //the lower layer, magenta
            _ => TeapotColour(x, z, i),
        };

        //=== 6. KEY: hung by its bow under a board =======================================================

        private const byte KEY_DEPTH = 14;

        /// <summary>
        /// A key hung by its bow under a pale board, among eight padlocks (<see cref="PadlockPart"/>): the bow a ring the
        /// board shows through, the shank and the warded bit in bands of red and yellow. The bow is the only black in the
        /// level, so one black ball lets the shank and the bit go - the key colour the Quarry's Hoist plays later - and
        /// the board's check and the locks are the work. ⚠ From the stand and from forty-five degrees round, the barrel
        /// covers the warded bit and the lower shank, the parts that make it a key, so it reads as a black loop over a
        /// red and yellow knot (and ninety degrees round it is edge-on).
        /// <para>
        /// 40 shots and the glass every 8 since #1278 (32 and 7 before it, when it was the key alone): the play probe
        /// clears it in 28 shots (26 to 31 over eight deals) where the key alone took 12 (11 to 19), and it hung 0 times
        /// in 5 with the line never nearer than 3.5 and eight shots to spare in the dearest deal. At 32 shots the
        /// dearest deal had none to spare.
        /// </para>
        /// </summary>
        private static Design Key() => SilhouetteSolid("Key", KEY_DEPTH, shots: 40, ceilingStep: 8,
            PadlockPart, PadlockColour, (x, z, i) => PadlockPart(x, z, i) == 7 ? BallKind.Transparent : BallKind.Normal);

        /// <summary>0 air, 1 the board, 2 the bow, 3 the shank, 4 the bit.</summary>
        private static int KeyPart(int x, int z, int i)
        {
            int k = SilCourse(i, KEY_DEPTH);
            float below = k * INV_SQRT_TWO;
            SilPlan(x, z, i, out float dx, out float dz);

            if (k < 2) return MathF.Abs(dx) <= 5.5f && z >= 6 && z <= 10 ? 1 : 0;
            if (MathF.Abs(dz) > 1.1f) return 0;

            //The bow: a ring in the picture plane, its top against the board
            float by = below - 3.2f;
            float b = MathF.Sqrt(dx * dx + by * by);
            if (b <= 2.6f) return b >= 1.2f ? 2 : 0;

            if (below <= 9.2f && MathF.Abs(dx) <= 1.1f) return 3;

            //The bit, with two wards cut out of it
            if (below >= 6.6f && below <= 9.2f && dx > 1.1f && dx <= 3.8f)
            {
                bool ward = below > 7.3f && below < 8.0f && ((dx > 1.8f && dx < 2.4f) || dx > 3.2f);
                return ward ? 0 : 4;
            }

            return 0;
        }

        private static readonly BallType[] KEY_METAL = { BallType.Type1, BallType.Type7 };   //red, yellow

        private static BallType KeyColour(int x, int z, int i) => KeyPart(x, z, i) switch
        {
            1 => Band(x / 2 + z / 2, SIL_GROUND),
            2 => SILHOUETTE_INK,
            _ => KEY_METAL[(SilCourse(i, KEY_DEPTH) / 2) % 2],
        };

        //THE KEY AMONG ITS PADLOCKS (#1278): the sixth level drawn to the length target, by the template of the five
        //before it: the figure stays cell for cell and what the level gains hangs ROUND it, a kind of piece of its own.
        //
        //Here it is a PADLOCK, a picture one ball thick as the key itself is, in the key's own direction so that it
        //faces the stand: a shackle (a bar against the glass and two legs, one group) and a body with a keyhole of two
        //glass balls. A shot on the shackle anywhere takes the lock whole, the one-shot way down every hung piece has
        //since the Bell; a shot on the body takes the body and its keyhole and leaves the shackle.
        //
        //THE GLASS IS THE KEYHOLES' (the owner's ruling of 2026-12-02: glass stays in use from the Umbrella on, and is
        //where a ball that suits nothing yet goes without breaking the multiplier). The Key had none. Eight keyholes
        //of two balls are in reach from the first shot, and a landing beside one makes three in any colour.
        //
        //WHAT HANGS ON A LEG: a body is ten balls on two legs, five a leg, far under the twenty a link carries before
        //it opens (the Concertina's lesson, #1290).
        //
        //WHERE THEY HANG IS SET BY THE FIGURE: the key is one plane across the field under its board, so the room is
        //before and behind that plane, and a piece before the key's middle would hide it. Two rows before and two
        //behind, at the field's two sides: on a short shackle in the outer row and on a long one in the inner, so the
        //inner lock hangs under the outer and both show from the stand. Two rows of locks stand a row apart, and a
        //ball landed between them touches both shackles: one shot, two locks.

        //A padlock, a picture one ball thick (PuppetCell): S its shackle, a bar against the glass and two legs; B its
        //body; o its keyhole
        private static readonly string[] PADLOCK =
        {
            ".S.S.S.S",
            "..S...S.",
            ".S.....S",
            "..B.B.B.",
            ".B.o.o.B",
            "..B.B.B.",
        };

        //The same on a long shackle, four courses lower
        private static readonly string[] PADLOCK_LONG =
        {
            ".S.S.S.S",
            "..S...S.",
            ".S.....S",
            "..S...S.",
            ".S.....S",
            "..S...S.",
            ".S.....S",
            "..B.B.B.",
            ".B.o.o.B",
            "..B.B.B.",
        };

        /// <summary>One padlock: the plan cell its picture's first column stands in, and whether its shackle is the long one.</summary>
        private readonly record struct Padlock(int X, int Z, bool Long);

        //Eight: at each side of the field a short one in the outer row and a long one in the inner, before the key
        //and behind it
        private static readonly Padlock[] KEY_PADLOCKS =
        {
            new(1, 14, false), new(12, 14, false),
            new(1, 12, true), new(12, 12, true),
            new(1, 2, false), new(12, 2, false),
            new(1, 4, true), new(12, 4, true),
        };

        /// <summary><see cref="KeyPart"/>'s 0 to 4, and round it 5 a padlock's shackle, 6 its body and 7 its keyhole.</summary>
        private static int PadlockPart(int x, int z, int i)
        {
            int figure = KeyPart(x, z, i);
            if (figure != 0) return figure;

            int k = SilCourse(i, KEY_DEPTH);

            foreach (Padlock padlock in KEY_PADLOCKS)
            {
                if (z != padlock.Z) continue;

                switch (PuppetCell(new Puppet(padlock.X, padlock.Z, 0), padlock.Long ? PADLOCK_LONG : PADLOCK, x, i, k, KEY_DEPTH))
                {
                    case 'S': return 5;
                    case 'B': return 6;
                    case 'o': return 7;
                }
            }

            return 0;
        }

        private static BallType PadlockColour(int x, int z, int i) => PadlockPart(x, z, i) switch
        {
            5 => BallType.Type11,     //the shackle, silver
            6 => BallType.Type9,      //the body, orange
            7 => BallType.Type4,      //glass: unread
            _ => KeyColour(x, z, i),
        };

        //=== 7. ROCKET: flying level, crossed fins, glass portholes and a sealed core ====================

        private const byte ROCKET_DEPTH = 12;

        private const float ROCKET_AXIS = 2.0f;          //how far below the glass its long axis lies
        private const float ROCKET_R = 2.3f;
        private const float ROCKET_TAIL = -4.6f, ROCKET_SHOULDER = 1.6f, ROCKET_TIP = 6.8f;
        private const float ROCKET_CABIN = 1.1f;
        private const float ROCKET_CABIN_END = 2.0f;
        private const float ROCKET_FIN_ROOT = -2.2f;

        /// <summary>
        /// A rocket flying level, its back against the glass: a white hull with two black bands, a long red nose, three red fins in a
        /// cross (down, towards the gun and away from it; the glass takes the fourth), an orange flame streaming behind,
        /// and two glass portholes in the side facing the gun with the magenta core sealed behind them on its own cord (a
        /// reveal), hung in the cabin's far half so that no pane touches it. Seen nose-on from the walk, the fins make
        /// the cross. Round it hang five balances (<see cref="BalancePart"/>).
        /// <para>
        /// 40 shots and the glass every 8 since #1278 (28 and 6 before it, when it was the rocket alone): the play probe
        /// clears it in 21 shots (16 to 24 over eight deals) where the rocket alone took 11 (7 to 20), and it hung 0
        /// times in 5 with the line never nearer than 4.0 and eighteen shots to spare in the dearest deal.
        /// </para>
        /// </summary>
        private static Design Rocket() => SilhouetteSolid("Rocket", ROCKET_DEPTH, shots: 40, ceilingStep: 8,
            BalancePart, BalanceColour,
            (x, z, i) => BalancePart(x, z, i) is 5 or 9 ? BallKind.Transparent : BallKind.Normal,
            payoff: (x, z, i) => RocketPart(x, z, i) == 6);

        /// <summary>0 air, 1 the hull, 2 the nose, 3 a fin, 4 the flame, 5 a porthole, 6 the core and its cord.</summary>
        private static int RocketPart(int x, int z, int i)
        {
            int k = SilCourse(i, ROCKET_DEPTH);
            float below = k * INV_SQRT_TWO;
            SilPlan(x, z, i, out float dx, out float dz);
            float dy = below - ROCKET_AXIS;
            float rad = MathF.Sqrt(dz * dz + dy * dy);

            //The hull's radius along its length: a nozzle, a cylinder and a long nose drawn to a point
            float hull = dx < ROCKET_TAIL - HALF ? -1f
                : dx < ROCKET_TAIL ? 1.5f
                : dx <= ROCKET_SHOULDER ? ROCKET_R
                : dx <= ROCKET_TIP ? ROCKET_R * MathF.Pow(1f - (dx - ROCKET_SHOULDER) / (ROCKET_TIP - ROCKET_SHOULDER), 0.6f)
                : -1f;

            //The core and its cord keep to the cabin's far half, away from the portholes: a pane beside the core
            //takes the colour of the shot landed beside it, so one magenta landing there would drop the payoff
            //through the window with the hull whole (LevelGates.RevealFaults counts glass beside a payoff)
            bool back = dz <= 0f;
            bool cord = back && MathF.Abs(dx) <= HALF && MathF.Abs(dz) <= HALF && dy <= 0f;

            if (rad <= hull)
            {
                //The cabin: a sealed cavity with the core hung in it on a cord from the glass
                if (rad < ROCKET_CABIN && MathF.Abs(dx) <= ROCKET_CABIN_END)
                    return cord || (back && dx * dx + dy * dy + dz * dz <= 0.8f * 0.8f) ? 6 : 0;
                if (cord) return 6;

                //Two round portholes in the wall that faces the gun
                if (dz > 0.8f && (Near(dx, dy, -1.5f) || Near(dx, dy, 1.1f))) return 5;

                return dx > ROCKET_SHOULDER ? 2 : 1;
            }

            //The flame streaming out behind
            if (dx < ROCKET_TAIL - HALF && dx >= -7.0f)
            {
                float flame = 1.6f * (dx + 7.2f) / 2.1f;
                if (rad <= flame) return 4;
            }

            //Three fins at the tail, swept back: one down, one towards the gun, one away (the glass cuts the fourth)
            if (dx >= ROCKET_TAIL && dx <= ROCKET_FIN_ROOT)
            {
                float reach = ROCKET_R + 2.4f * (ROCKET_FIN_ROOT - dx) / (ROCKET_FIN_ROOT - ROCKET_TAIL);
                if (MathF.Abs(dz) <= 0.6f && dy > 0f && dy <= reach) return 3;
                if (MathF.Abs(dy) <= 0.75f && MathF.Abs(dz) <= reach) return 3;
            }

            return 0;

            static bool Near(float px, float py, float cx) => (px - cx) * (px - cx) + py * py <= 0.85f * 0.85f;
        }

        /// <summary>Whether a hull cell is in one of its two black bands: round the tail, and between the portholes.</summary>
        private static bool RocketBand(int x, int i)
        {
            SilPlan(x, 0, i, out float dx, out _);
            return (dx >= ROCKET_TAIL && dx < ROCKET_TAIL + 0.9f) || (dx >= -0.6f && dx < 0.4f);
        }

        private static BallType RocketColour(int x, int z, int i) => RocketPart(x, z, i) switch
        {
            6 => BallType.Type6,                                                   //magenta core
            5 => BallType.Type5,                                                   //glass: unread
            4 => BallType.Type9,                                                   //orange flame
            3 => BallType.Type1,                                                   //red fins
            2 => BallType.Type1,                                                   //red nose
            _ => RocketBand(x, i) ? SILHOUETTE_INK : BallType.Type4,               //a white hull with two black bands
        };

        private static BallKind RocketKind(int x, int z, int i) =>
            RocketPart(x, z, i) == 5 ? BallKind.Transparent : BallKind.Normal;

        //THE ROCKET OVER ITS BALANCES (#1278): the seventh level drawn to the length target, by the template of the six
        //before it: the figure stays cell for cell and what the level gains hangs ROUND it, a kind of piece of its own.
        //⚠ The owner played it, found it fun and did not know it for a rocket, from the stand or from the walk, and
        //ruled on it (2026-12-05): a level is a form, not a likeness. Nothing here may rest on the figure being read.
        //
        //Here it is a BALANCE, a picture one ball thick (PuppetCell) along the rocket: a beam hung by its middle, a
        //weight under each end, one of them glass. Take a weight and the beam tips towards the other and swings: the
        //one piece of the chapter that answers a shot by turning, not by falling. A shot on the hanger or the beam (one
        //colour, one group) takes the balance whole, the one-shot way down every hung piece has since the Bell.
        //
        //THE GLASS IS ONE WEIGHT OF EVERY BALANCE (the owner's ruling of 2026-12-02: glass stays in use from the
        //Umbrella on): a ball that suits nothing takes it and tips the beam, so any ball in the gun has a shot worth
        //watching.
        //
        //WHAT TURNS AND WHAT HOLDS.
        //  - A beam of one row is a chain and would hang as two; two rows are a truss that stays straight.
        //  - ⚠ ON A THREAD IT SPINS. A first draft hung the beam on a thread of single links, and every balance turned
        //    about its thread to a bearing of its own (nothing in a ball socket resists it): from the stand one stood
        //    edge on and the next back to front. So the beam hangs on a HINGE: the hanger's last ball (H) has a twin
        //    beside it in the next plan row, and the beam's top ball hangs from both, two sockets on a line across the
        //    picture, which lets the beam tip in its own plane and nothing else. The hanger over it is a truss too (a
        //    ball between two and two cannot turn about the plumb line), and at the glass it is three balls in a row,
        //    which is a hinge the other way: the whole piece swings to and fro under a shot, as a padlock does.
        //  - The hinge's two links carry eighteen balls between them, and the glass's three sockets the piece: far
        //    under the twenty a link holds before it opens (the Concertina's lesson, #1290).
        //
        //WHERE THEY HANG IS SET BY THE FIGURE: the rocket fills the field's length against the glass, so the room is
        //before and behind it and UNDER it. ⚠ From the stand a piece BEFORE the rocket stands large and high in the
        //frame: a draft with three short ones before it showed cyan beams across the hull and no rocket. So the two
        //before it hang on the long hanger, their beams at the hull's belly and their weights under it; the three
        //behind it show under the hull by themselves, being further off. The pictures stand in the field's outermost
        //rows and their twins a row nearer the rocket; the long hanger's hinge is under the side fins' tips, which
        //reach the row beside the twin's. (Read off the file: five pieces of 25 and 28 balls, none nearer a ball of
        //the rocket than 1.7.)
        //
        //⚠ A MIRRORED PICTURE IS DRAWN ABOUT ITS MIDDLE COLUMN, or its mirror stands a cell over: two weights of one
        //colour met across the gap between two balances, and the group count said so (20 where 22 were drawn).

        //A balance: S its hanger and its beam, H the hanger's last ball, which has a twin a plan row nearer the rocket
        //(the hinge), P its weight, G its weight of glass
        private static readonly string[] BALANCE =
        {
            ".....S.S.S...",
            "......S.S....",
            ".......H.....",
            "......S......",
            "...S.S.S.S...",
            "..S.S.S.S.S..",
            ".P.........G.",
            "P.P.......G.G",
            ".P.........G.",
        };

        //The same two courses lower
        private static readonly string[] BALANCE_LONG =
        {
            ".....S.S.S...",
            "......S.S....",
            ".......S.....",
            "......S.S....",
            ".......H.....",
            "......S......",
            "...S.S.S.S...",
            "..S.S.S.S.S..",
            ".P.........G.",
            "P.P.......G.G",
            ".P.........G.",
        };

        private static readonly string[] BALANCE_TURNED = Mirrored(BALANCE);
        private static readonly string[] BALANCE_LONG_TURNED = Mirrored(BALANCE_LONG);

        /// <summary>A picture left for right. Its width is odd, so every ball keeps its column's parity, and a picture
        /// drawn about its middle column stands in the same cells either way.</summary>
        private static string[] Mirrored(string[] picture)
        {
            string[] turned = new string[picture.Length];

            for (int row = 0; row < picture.Length; row++)
            {
                char[] cells = picture[row].ToCharArray();
                Array.Reverse(cells);
                turned[row] = new string(cells);
            }

            return turned;
        }

        /// <summary>One balance: the plan cell its picture's first column stands in, the plan row its hinge's twin
        /// stands in (the row beside its own, towards the rocket), whether it is the long one, and whether its glass
        /// weight is at the left.</summary>
        private readonly record struct Balance(int X, int Z, int TwinZ, bool Long, bool GlassLeft);

        //Five, their glass outwards: two long ones before the rocket at the field's sides, and behind it two short ones
        //at the sides and a long one between them two rows in
        private static readonly Balance[] ROCKET_BALANCES =
        {
            new(1, 15, 14, true, true), new(9, 15, 14, true, false),
            new(1, 1, 2, false, true), new(9, 1, 2, false, false), new(5, 3, 4, true, true),
        };

        /// <summary><see cref="RocketPart"/>'s 0 to 6, and round it 7 a balance's hanger and beam, 8 its weight and 9 its
        /// weight of glass.</summary>
        private static int BalancePart(int x, int z, int i)
        {
            int figure = RocketPart(x, z, i);
            if (figure != 0) return figure;

            int k = SilCourse(i, ROCKET_DEPTH);

            foreach (Balance balance in ROCKET_BALANCES)
            {
                if (z != balance.Z && z != balance.TwinZ) continue;

                string[] picture = balance.Long
                    ? (balance.GlassLeft ? BALANCE_LONG_TURNED : BALANCE_LONG)
                    : (balance.GlassLeft ? BALANCE_TURNED : BALANCE);

                char cell = PuppetCell(new Puppet(balance.X, balance.Z, 0), picture, x, i, k, ROCKET_DEPTH);

                //The twin's row holds the hinge's second ball and nothing else of the picture
                if (z == balance.TwinZ)
                {
                    if (cell == 'H') return 7;
                    continue;
                }

                switch (cell)
                {
                    case 'S' or 'H': return 7;
                    case 'P': return 8;
                    case 'G': return 9;
                }
            }

            return 0;
        }

        private static BallType BalanceColour(int x, int z, int i) => BalancePart(x, z, i) switch
        {
            7 => BallType.Type5,      //the hanger and the beam, cyan
            8 => BallType.Type7,      //the weight, yellow
            9 => BallType.Type5,      //glass: unread
            _ => RocketColour(x, z, i),
        };

        //=== 8. CORONET: four points, an arc of the band under each, four posts and a crystal ==========

        //THE FIRST LEVEL DRAWN AS A FORM IN THE ROUND (#1278, the eighth of the chapter drawn to the length target), under
        //the owner's rule of 2026-12-05: a level is a form, not a likeness, and it is judged from every side. So it
        //stands about the axis the gun walks round, where the pieces of the seven before it are pictures that face the
        //stand. He played it as a prototype: the form looks good, the level is fun, one of the longer ones without
        //lasting too long; "maybe too many colours", so what hangs wears the coronet's own five and no sixth.
        //
        //THE BAND IS FOUR ARCS, each hung from its own point. ⚠ As one ring on five slender points (until 2026-12-06) the
        //coronet lost to the line by itself: with the points of one side cut, the ring's whole weight bent the others
        //and it swung down through the line on the far side (the sag probe lost 1 deal of 5 that way and the play probe
        //2 of 8; with more hung round it, 2 of 5). An arc hangs plumb under its point, swings on it under a shot, and a
        //shot on the point drops the arc and nothing else.
        //
        //AND THE POINTS ARE FOUR, on the field's axes. The lattice turned a quarter about the axis is itself, so four
        //points and four arcs are one piece four times (52 balls, on the axes to the cell); five came out five different
        //lumps, each a staircase of its own. An arc is one colour, black and blue by turns, a ruby under its point and
        //a diamond at each end. ⚠ Five arcs in two wedges each were 35 groups and took 32 shots.
        //
        //ROUND THEM:
        //  - FOUR POSTS at the corners, from the glass: each a twist, two balls a course, a bar along the field's x on
        //    one course and along its z on the next, which is the lattice's own chain of tetrahedra (every ball of a bar
        //    touches both balls of the bars over and under it) and looks the same from four sides. Blue above, red
        //    below and a bar of glass at the foot, as deep as the arcs. A shot on the upper band takes the post whole.
        //  - ONE CRYSTAL on the axis, under the cap's tip and through the arcs' hollow: two balls of thread and the
        //    lattice's octahedron of three balls an edge (1, 4, 9, 4, 1), blue above and red below as the posts are,
        //    its waist a ring of eight glass round its middle ball. A ball that suits nothing takes the waist and
        //    leaves two pyramids tip to tip.
        //
        //WHAT HANGS ON A LINK: the crystal is nineteen balls and its thread's upper link carries twenty, the most a
        //link holds before it opens (the Concertina's lesson, #1290); a post's bars hold each other by four links, and
        //an arc hangs on every link of its point's foot.

        private const byte CORONET_DEPTH = 14;           //ten courses of points and band, four under them for the crystal

        private const int CORONET_POINTS = 4;            //points and arcs: the lattice's own symmetry about the axis
        private const float CORONET_INNER = 4.0f;
        private const float CORONET_OUTER = 5.4f;
        private const int CORONET_BAND = 6;              //the band's first course
        private const int CORONET_FOOT = 9;              //the band's last course, and the course of a post's bar of glass

        //How much of the way round is left out at each end of an arc, in turns. Two of them are a cell of air at the
        //band's radius
        private const float CORONET_GAP = 0.028f;

        private const int POST_BAND = 5;                 //the first course of a post's lower band
        private const int CRYSTAL_THREAD = CORONET_BAND; //the thread's first course, under the cap's tip
        private const int CRYSTAL_TOP = CRYSTAL_THREAD + 2;

        //The four posts, each by the plan cell its bars cross over: symmetric about the axis the gun orbits
        private static readonly (int X, int Z)[] CORONET_POSTS = { (3, 3), (13, 3), (3, 14), (13, 14) };

        /// <summary>
        /// Four gold points from the glass, an arc of the band under each (black and blue by turns, a ruby under the
        /// point, a diamond of glass at each end), a magenta velvet cap in the middle, four twisted posts at the corners
        /// and a crystal under the cap. The same from four sides. 42 shots and the glass every 8, as it had: the play
        /// probe clears it in 23 shots (20 to 28 over eight deals, all eight) where the ring on five points took 19 (18
        /// to 21) and cleared six, and it hung 0 times in 5 with the line never nearer than 4.6 and fourteen shots to
        /// spare in the dearest deal.
        /// </summary>
        private static Design Coronet() => SilhouetteSolid("Coronet", CORONET_DEPTH, shots: 42, ceilingStep: 8,
            CoronetPart, CoronetColour, (x, z, i) => CoronetPart(x, z, i) is 4 or 7 or 10 ? BallKind.Transparent : BallKind.Normal);

        /// <summary>
        /// 0 air, 1 an arc of the band, 2 a point, 3 a ruby, 4 a diamond (glass), 5 the cap, 6 a post's upper band, 7 its
        /// foot of glass, 8 the crystal's thread, 9 its upper half, 10 its waist of glass, 11 a post's lower band and 12
        /// the crystal's lower half.
        /// </summary>
        private static int CoronetPart(int x, int z, int i)
        {
            int k = SilCourse(i, CORONET_DEPTH);

            if (k <= CORONET_FOOT)
            {
                int crown = CrownPart(x, z, i, k);
                if (crown != 0) return crown;

                bool shifted = i % 2 != 0;      //an odd level stands half a cell on in x and z

                foreach ((int px, int pz) in CORONET_POSTS)
                {
                    //A bar along z on a shifted course and along x on the next, both about the same plan point
                    bool bar = shifted ? x == px && (z == pz - 1 || z == pz) : z == pz && (x == px || x == px + 1);
                    if (bar) return k == CORONET_FOOT ? 7 : k < POST_BAND ? 6 : 11;
                }
            }

            //The crystal, about the axis: the cell the axis passes through on a shifted course, the four round it on the next
            int mid = SIL_GRID / 2;
            bool axis = x == mid && z == mid;
            bool four = x >= mid && x <= mid + 1 && z >= mid && z <= mid + 1;
            bool nine = Math.Abs(x - mid) <= 1 && Math.Abs(z - mid) <= 1;

            if (k >= CRYSTAL_THREAD && k < CRYSTAL_TOP) return axis ? 8 : 0;

            return (k - CRYSTAL_TOP) switch
            {
                0 => axis ? 9 : 0,
                1 => four ? 9 : 0,
                2 => axis ? 9 : nine ? 10 : 0,
                3 => four ? 12 : 0,
                4 => axis ? 12 : 0,
                _ => 0,
            };
        }

        /// <summary>The cap, the points and the arcs, on course <paramref name="k"/> of the band's ten: this method's 0 to 5.</summary>
        private static int CrownPart(int x, int z, int i, int k)
        {
            float r = SilPlan(x, z, i, out float dx, out float dz);

            //The velvet cap in the middle, hung from the glass, narrowing as it comes down
            float cap = k switch { 0 => 2.8f, 1 => 2.7f, 2 => 2.5f, 3 => 2.1f, 4 => 1.5f, 5 => 0.8f, _ => -1f };
            if (r <= cap) return 5;

            if (r < CORONET_INNER || r > CORONET_OUTER) return 0;

            //How far round from the nearest point's middle, in turns: the points stand on the axes
            float u = MathF.Atan2(dz, dx) / MathF.Tau * CORONET_POINTS;
            float off = MathF.Abs(u - MathF.Round(u)) / CORONET_POINTS;

            if (k >= CORONET_BAND)
            {
                //An arc reaches half its point's pitch less the gap: nothing stands in the middle between two points
                float reach = 0.5f / CORONET_POINTS - CORONET_GAP;
                if (off > reach) return 0;

                if (k == CORONET_BAND + 1 || k == CORONET_BAND + 2)
                {
                    //A diamond at each end of an arc, through the band's whole thickness: on the outer face alone the
                    //lattice left some of them one ball each, and a glass ball alone only ever makes a pair with the
                    //shot beside it
                    if (off > reach - 0.03f) return 4;

                    //A ruby under the point, on the band's outer face
                    if (r > CORONET_OUTER - 1.0f && off < 0.03f) return 3;
                }

                return 1;
            }

            //The points narrow from the band up to the glass
            float half = 0.032f + 0.003f * k;
            return off <= half ? 2 : 0;
        }

        private static BallType CoronetColour(int x, int z, int i)
        {
            switch (CoronetPart(x, z, i))
            {
                case 6 or 9: return BallType.Type3;      //what hangs is blue above, the blue of two arcs
                case 11 or 12: return BallType.Type1;    //and red below, the rubies' red
                case 8: return BallType.Type7;           //the thread, gold as the points are
                case 5: return BallType.Type6;           //magenta velvet
                case 3: return BallType.Type1;           //ruby
                case 2: return BallType.Type7;           //gold points
                case 4 or 7 or 10: return BallType.Type5;    //glass: unread
            }

            //The band: an arc is one colour, black and blue by turns (the wedges part at the gaps, an eighth of a turn round)
            SilPlan(x, z, i, out float dx, out float dz);
            return SilWedge(dx, dz, CORONET_POINTS, 0.125f) % 2 == 0 ? SILHOUETTE_INK : BallType.Type3;
        }

        //=== 9. GUITAR: a solid guitar in the screen, its strings in glass ==============================

        private const byte GUITAR_DEPTH = 10;

        private const float GUITAR_LINE = 3.3f;          //how far below the glass its long axis lies
        private const float GUITAR_LOWER_X = -4.3f, GUITAR_LOWER = 2.8f;
        private const float GUITAR_UPPER_X = -0.8f, GUITAR_UPPER = 2.2f;
        private const float GUITAR_NECK_END = 5.3f, GUITAR_HEAD_END = 6.6f;
        private const float GUITAR_HOLE = 1.1f;
        private const float GUITAR_SCREEN = 6.8f;        //the screen's half width
        private const int GUITAR_SCREEN_Z = 7;

        /// <summary>
        /// A guitar lying on its back, four cells deep and set into a pale screen: a hollow sound box with the hole in its
        /// face, a brown neck, an orange headstock, a body striped black and red, and two strings of glass from the bridge
        /// to the headstock that touch each other, so one landing colours both, and in the colour of what they lie on it
        /// takes that too. The screen round it holds it at many places, so no handful of cuts drops the guitar. Round it
        /// hang four cradles (<see cref="CradlePart"/>).
        /// <para>
        /// 40 shots and the glass every 8 since #1278 (34 and 7 before it, when it was the guitar alone): the play probe
        /// clears it in 25 shots (21 to 28 over eight deals) where the guitar alone took 15 (12 to 18), and it hung 0
        /// times in 5 with the line never nearer than 6.9 and fourteen shots to spare in the dearest deal. At 34 the
        /// dearest deal of one whole-set pass had none to spare.
        /// </para>
        /// </summary>
        private static Design Guitar() => SilhouetteSolid("Guitar", GUITAR_DEPTH, shots: 40, ceilingStep: 8,
            CradlePart, CradleColour, (x, z, i) => CradlePart(x, z, i) is 5 or 8 ? BallKind.Transparent : BallKind.Normal);

        /// <summary>Whether the guitar's outline, seen from the stand, covers a point of the picture plane.</summary>
        private static int GuitarOutline(float dx, float below)
        {
            float across = below - GUITAR_LINE;
            float lx = dx - GUITAR_LOWER_X, ux = dx - GUITAR_UPPER_X;
            if (lx * lx + across * across <= GUITAR_LOWER * GUITAR_LOWER || ux * ux + across * across <= GUITAR_UPPER * GUITAR_UPPER) return 4;
            if (dx > 0f && dx <= GUITAR_NECK_END && MathF.Abs(across) <= 0.8f) return 3;
            if (dx > GUITAR_NECK_END && dx <= GUITAR_HEAD_END && MathF.Abs(across) <= 1.3f) return 2;
            return 0;
        }

        /// <summary>0 air, 1 the screen, 2 the headstock, 3 the neck, 4 the body, 5 the strings.</summary>
        private static int GuitarPart(int x, int z, int i)
        {
            int k = SilCourse(i, GUITAR_DEPTH);
            float below = k * INV_SQRT_TWO;
            SilPlan(x, z, i, out float dx, out float dz);
            float across = below - GUITAR_LINE;
            float ox = dx - GUITAR_UPPER_X;
            float rz = dz + 1.0f;                        //depth about the guitar's own middle, a cell in front of the screen's

            int outline = GuitarOutline(dx, below);

            //The strings: two courses of glass in front of the face, from the bridge to the headstock
            if (MathF.Abs(across) <= 0.75f && dx >= GUITAR_LOWER_X && dx <= GUITAR_NECK_END && MathF.Abs(rz - 2.0f) <= HALF) return 5;

            if (outline == 4)
            {
                if (MathF.Abs(rz) > 1.6f) return 0;
                //A hollow sound box, the hole in its face over the upper bout
                float lx = dx - GUITAR_LOWER_X;
                bool inside = (MathF.Sqrt(lx * lx + across * across) <= GUITAR_LOWER - 1.1f
                               || MathF.Sqrt(ox * ox + across * across) <= GUITAR_UPPER - 1.1f) && MathF.Abs(rz) <= 0.6f;
                if (inside) return 0;
                if (rz > 0.6f && MathF.Sqrt(ox * ox + across * across) <= GUITAR_HOLE) return 0;
                return 4;
            }

            if (outline != 0) return MathF.Abs(rz) <= 0.6f ? outline : 0;

            //The screen round it: the check, but never under the guitar
            if (z != GUITAR_SCREEN_Z && z != GUITAR_SCREEN_Z + 1) return 0;
            if (MathF.Abs(dx) > GUITAR_SCREEN) return 0;
            for (int above = k - 1; above >= 0; above--)
                if (GuitarOutline(dx, above * INV_SQRT_TWO) != 0) return 0;
            return 1;
        }

        private static readonly BallType[] GUITAR_WOOD = { SILHOUETTE_INK, BallType.Type1 };   //black, red

        private static BallType GuitarColour(int x, int z, int i) => GuitarPart(x, z, i) switch
        {
            1 => Band(x / 2 + SilCourse(i, GUITAR_DEPTH) / 2, SIL_GROUND),
            2 => BallType.Type9,                       //orange headstock
            3 => BallType.Type10,                      //brown neck
            5 => BallType.Type5,                       //glass: unread
            _ => GUITAR_WOOD[(x / 2) % 2],
        };

        private static BallKind GuitarKind(int x, int z, int i) =>
            GuitarPart(x, z, i) == 5 ? BallKind.Transparent : BallKind.Normal;

        //THE GUITAR AMONG ITS CRADLES (#1278): the ninth level drawn to the length target (the owner played it on
        //2026-12-06: "the level was fun", once to look round and once for time). The guitar and its screen stay cell for cell (the level as it stands is sound: the play probe clears it in 15
        //shots, 12 to 18, and it never came near the line), and what it gains is drawn in the round, by the owner's rule
        //of 2026-12-05.
        //
        //A CRADLE is a drop of glass hung on four chains: the lattice's octahedron (1, 4, 1) under an upside-down
        //pyramid of four chains, each a line of the lattice's own cross-level links from an anchor at the glass down and
        //in to the drop, so the four are taut and the piece is the same from four sides.
        //  - The chains are two PAIRS, the two on the field's side of the drop and the two on the middle's side, each
        //    pair one colour and one group (its two chains touch at the foot). Take a pair and the drop swings out
        //    under the other, which hangs it as a V from two anchors: the piece answers a shot by taking a new pose.
        //    Take the second pair and it falls.
        //  - The drop is glass, so a ball that suits nothing takes it, and in a pair's colour takes that pair with it.
        //
        //THE COLOURS ARE THE FIGURE'S (the owner on the Coronet, 2026-12-06: "maybe too many colours"): the neck's brown
        //and the headstock's orange, of which the guitar holds twelve balls and ten, a long way from both.
        //
        //WHAT HANGS ON A LINK: a pair is eight balls and the drop six, so one chain alone carries no more than ten.

        private const int CRADLE_CHAIN = 4;              //courses of chain, and half the pyramid's width at the glass in half cells

        //The four cradles by the plan point their drops hang at, in cells from the axis: before the screen and behind
        //it, at the field's two sides. Whole numbers, which is where a ball stands on the drop's top course. Behind
        //the screen they stand a cell nearer the middle: at five cells out the left one's inner chain touched the
        //lower bout's back on its second course and was part of the guitar (read off the file: one piece of 291)
        private static readonly (int X, int Z)[] CRADLES = { (-5, 5), (5, 5), (-4, -5), (4, -5) };

        /// <summary><see cref="GuitarPart"/>'s 0 to 5, and round it 6 a cradle's outer pair of chains, 7 its inner pair
        /// and 8 its drop of glass.</summary>
        private static int CradlePart(int x, int z, int i)
        {
            int figure = GuitarPart(x, z, i);
            if (figure != 0) return figure;

            int k = SilCourse(i, GUITAR_DEPTH);
            if (k > CRADLE_CHAIN + 2) return 0;

            SilPlan(x, z, i, out float dx, out float dz);

            foreach ((int cx, int cz) in CRADLES)
            {
                float ax = MathF.Abs(dx - cx), az = MathF.Abs(dz - cz);

                if (k < CRADLE_CHAIN)
                {
                    //A chain stands half a cell further out in x and in z on every course up from the drop
                    float reach = 0.5f * (CRADLE_CHAIN - k);
                    if (MathF.Abs(ax - reach) > 0.01f || MathF.Abs(az - reach) > 0.01f) continue;

                    //The pair on the field's side of the drop, or the pair on the middle's
                    return (dx - cx) * cx > 0f ? 6 : 7;
                }

                //The drop: a ball, the four under it, a ball
                float span = k == CRADLE_CHAIN + 1 ? 0.5f : 0f;
                if (MathF.Abs(ax - span) <= 0.01f && MathF.Abs(az - span) <= 0.01f) return 8;
            }

            return 0;
        }

        private static BallType CradleColour(int x, int z, int i) => CradlePart(x, z, i) switch
        {
            6 => BallType.Type9,      //the outer pair, the headstock's orange
            7 => BallType.Type10,     //the inner pair, the neck's brown
            8 => BallType.Type5,      //glass: unread
            _ => GuitarColour(x, z, i),
        };

        //=== 10. ANCHOR: hung by its stock against the glass, its arms and flukes below it ================

        private const byte ANCHOR_DEPTH = 14;

        private const float ANCHOR_STOCK = 5.6f;          //the stock's half length, along x against the glass
        private const int ANCHOR_SHANK_LO = 7, ANCHOR_SHANK_HI = 9;   //the shank's raw x and z: three cells square on every course
        private const float ANCHOR_CROWN = 4.6f;          //how far below the glass the arms' circle is centred
        private const float ANCHOR_ARM_IN = 3.4f, ANCHOR_ARM_OUT = 4.6f;
        private const float ANCHOR_FLUKE_X = 4.7f, ANCHOR_FLUKE_Y = -0.4f;   //each fluke's middle, from the arms' centre

        /// <summary>
        /// An anchor, the chapter's closer, hung by its stock against the glass, the arms and flukes under it in the
        /// stock's own plane: a shank three cells square in bands of black and blue, arms of blue and black, red flukes,
        /// and each fluke lashed up to the stock's end with a yellow rope. Two load paths, so no single cut drops the
        /// arms, and the tightest budget in the chapter, two shots a group.
        /// </summary>
        private static Design Anchor() => SilhouetteSolid("Anchor", ANCHOR_DEPTH, shots: 28, ceilingStep: 6,
            (x, z, i) => AnchorPart(x, z, i), AnchorColour);

        /// <summary>0 air, 2 a lashing, 3 the stock, 4 the shank, 5 the arms, 6 a fluke.</summary>
        private static int AnchorPart(int x, int z, int i)
        {
            int k = SilCourse(i, ANCHOR_DEPTH);
            float below = k * INV_SQRT_TWO;
            SilPlan(x, z, i, out float dx, out float dz);

            //The stock: a bar across the top, against the glass, rounded at its ends
            if (k < 2) return MathF.Abs(dz) <= 1.6f && MathF.Abs(dx) <= ANCHOR_STOCK - (k == 1 ? 0.6f : 0f) ? 3 : 0;

            //The arms and flukes, in the picture plane, and the lashings that tie each fluke up to the stock's end
            float ay = below - ANCHOR_CROWN;
            if (MathF.Abs(dz) <= 1.1f)
            {
                float arm = MathF.Sqrt(dx * dx + ay * ay);
                float spade = MathF.Abs(MathF.Abs(dx) - ANCHOR_FLUKE_X) + MathF.Abs(ay - ANCHOR_FLUKE_Y) * 0.8f;
                if (spade <= 1.5f) return 6;
                if (ay > 0.4f && arm >= ANCHOR_ARM_IN && arm <= ANCHOR_ARM_OUT) return 5;
            }
            if (MathF.Abs(MathF.Abs(dx) - ANCHOR_FLUKE_X) <= 0.6f && MathF.Abs(dz) <= 0.6f && ay < ANCHOR_FLUKE_Y) return 2;

            //The shank, three cells square on every course
            if (x >= ANCHOR_SHANK_LO && x <= ANCHOR_SHANK_HI && z >= ANCHOR_SHANK_LO && z <= ANCHOR_SHANK_HI
                && below <= ANCHOR_CROWN + ANCHOR_ARM_IN + 0.2f) return 4;
            return 0;
        }

        private static readonly BallType[] ANCHOR_STOCK_WOOD = { BallType.Type10, BallType.Type4 };              //brown, white
        private static readonly BallType[] ANCHOR_IRON = { SILHOUETTE_INK, BallType.Type3 };   //black, blue

        private static BallType AnchorColour(int x, int z, int i)
        {
            int part = AnchorPart(x, z, i);
            int k = SilCourse(i, ANCHOR_DEPTH);
            SilPlan(x, z, i, out float dx, out _);

            return part switch
            {
                3 => ANCHOR_STOCK_WOOD[((x + 1) / 3) % 2],
                2 => BallType.Type7,                                     //yellow lashings
                6 => BallType.Type1,                                     //red flukes
                5 => dx < 0f ? BallType.Type3 : SILHOUETTE_INK,
                _ => ANCHOR_IRON[(k / 2) % 2],
            };
        }

        //THE ANCHOR AMONG ITS HOOPS (#1278), A PROTOTYPE IN NO SET: the tenth and last level of the chapter drawn to the
        //length target, under the owner's rule of 2026-12-05 (a level is a form, not a likeness, judged from every side).
        //
        //THE ANCHOR IS A CROSS IN TENSION. ⚠ As it stood it lost to the line by itself: the play probe lost 2 deals of 8 and
        //found nowhere to shoot in a quarter of its rounds (2026-12-06, before anything was added). Its arms are
        //cantilevers carrying the flukes, held up by lashings to the stock's ends, and every second load path left a heavy
        //part hanging by one point once the other was cut, swinging down through the line: four-fold with single-link
        //lashings the sag probe lost 2 deals of 5 and the play probe 4 of 8; with lashings two balls thick an arm cut from
        //the shank swung on its fluke (2 of 5); with no lashings the arms drooped under their flukes into a heap. So
        //nothing here stands out from what holds it: the stock is a cross against the glass, the shank hangs from its
        //middle, and under each of its four ends hangs a pendant, a lashing two balls thick with a red fluke point down.
        //A cut drops what hangs under it whole. It reads the same from four sides, the lattice being four-fold about the
        //axis (the Coronet's lesson).
        //
        //A HOOP hangs in each diagonal: a ring one ball thick on a single link under a small bracket of two at the glass,
        //so it turns on that link when a shot strikes it and is seen from a new side every time, where the pieces of
        //the seven levels before the Coronet were pictures that kept facing the stand. Its left arc and right arc are
        //one colour each, its foot is three balls of glass, and its hanger is one group: a shot on the hanger takes the
        //hoop whole, the one-shot way down. Thirteen balls hang on the single link, under the twenty a link carries
        //before it opens (the Concertina's lesson, #1290).
        //
        //THE COLOURS ARE THE ANCHOR'S (the owner on the Coronet, 2026-12-06: "maybe too many colours"): the hoops' hangers
        //take the lashings' yellow, and the arcs the stock's white and the iron's blue.

        //A hoop, a picture one ball thick (PuppetCell): S its hanger, L and R its arcs, G its foot of glass. ⚠ Its first row
        //stands on odd columns, as the padlock's does: drawn on even ones, no row met the lattice and nothing was drawn
        private static readonly string[] HOOP =
        {
            ".....S.S...",
            "......S....",
            ".......S...",
            "......L.R..",
            ".....L...R.",
            "....L.....R",
            ".....L...R.",
            "......G.G..",
            ".......G...",
        };

        private const float PENDANT_FLUKE = 6.4f;   //how far below the glass a pendant's fluke is centred
        private const float SHANK_FOOT = 8.0f;      //how far below the glass the shank reaches

        //The four hoops, by the plan cell their picture's first column stands in: one in each diagonal, its middle four
        //and a half cells out along x and along z
        private static readonly (int X, int Z)[] ANCHOR_HOOPS = { (1, 4), (10, 4), (1, 13), (10, 13) };

        /// <summary>
        /// The anchor among its hoops. 46 shots and the glass every 9, Fish's budget, the entry it is played under
        /// (<c>level=Fish levelfile=</c>): the play probe clears it in 29 shots (24 to 47 over eight deals, all eight) where
        /// the anchor as it stands takes 13 and loses two deals of eight to the line; the lowest ball never came nearer the
        /// line than 5.4, and the sag probe hung it 0 times in 5 with eleven shots to spare in the dearest deal. At 40 the
        /// dearest deal had five.
        /// </summary>
        private static Design AnchorAmongHoops() => SilhouetteSolid("AnchorHoops", ANCHOR_DEPTH, shots: 46, ceilingStep: 9,
            HoopPart, HoopColour, (x, z, i) => HoopPart(x, z, i) == 9 ? BallKind.Transparent : BallKind.Normal);

        /// <summary>
        /// The cross: 0 air, 2 a lashing, 3 the stock, 4 the shank, 6 a fluke, in both planes; and round it 7 a hoop's hanger,
        /// 8 an arc and 9 its foot of glass.
        /// </summary>
        private static int HoopPart(int x, int z, int i)
        {
            int k = SilCourse(i, ANCHOR_DEPTH);
            float below = k * INV_SQRT_TWO;
            SilPlan(x, z, i, out float dx, out float dz);

            //The stock: a cross against the glass, rounded at its four ends
            if (k < 2)
            {
                float reach = ANCHOR_STOCK - (k == 1 ? 0.6f : 0f);
                if ((MathF.Abs(dz) <= 1.6f && MathF.Abs(dx) <= reach) || (MathF.Abs(dx) <= 1.6f && MathF.Abs(dz) <= reach)) return 3;
            }
            else
            {
                //The shank, three cells square, down the middle
                if (x >= ANCHOR_SHANK_LO && x <= ANCHOR_SHANK_HI && z >= ANCHOR_SHANK_LO && z <= ANCHOR_SHANK_HI
                    && below <= SHANK_FOOT) return 4;

                //The pendants under the stock's four ends, in the plane along x, then in the plane along z
                int plane = GrapnelPlane(dx, dz, below);
                if (plane == 0) plane = GrapnelPlane(dz, dx, below);
                if (plane != 0) return plane;
            }

            foreach ((int hx, int hz) in ANCHOR_HOOPS)
            {
                if (z != hz) continue;

                switch (PuppetCell(new Puppet(hx, hz, 0), HOOP, x, i, k, ANCHOR_DEPTH))
                {
                    case 'S': return 7;
                    case 'L' or 'R': return 8;
                    case 'G': return 9;
                }
            }

            return 0;
        }

        /// <summary>
        /// One plane of the cross, <paramref name="u"/> along it and <paramref name="w"/> across it: the pendant under each end
        /// of the stock, 6 its fluke and 2 its lashing, 0 none.
        /// </summary>
        private static int GrapnelPlane(float u, float w, float below)
        {
            float along = MathF.Abs(MathF.Abs(u) - ANCHOR_FLUKE_X);

            //The fluke: a spade hung point down under the lashing
            float spade = along + MathF.Abs(below - PENDANT_FLUKE) * 0.8f;
            if (MathF.Abs(w) <= 1.1f && spade <= 1.5f) return 6;

            //The lashing, two balls thick each way, a truss: one ball thick a chain stretches under what hangs on it
            if (along <= 0.9f && MathF.Abs(w) <= 1.0f && below < PENDANT_FLUKE) return 2;
            return 0;
        }

        private static BallType HoopColour(int x, int z, int i)
        {
            int part = HoopPart(x, z, i);
            int k = SilCourse(i, ANCHOR_DEPTH);
            SilPlan(x, z, i, out float dx, out float dz);

            //A hoop's left arc is white and its right arc blue, read off the picture's own halves. ⚠ Red arcs, the flukes'
            //colour, stood in front of the side flukes from the stand and read as one red lump with them
            if (part == 8)
            {
                foreach ((int hx, int hz) in ANCHOR_HOOPS)
                    if (z == hz && PuppetCell(new Puppet(hx, hz, 0), HOOP, x, i, k, ANCHOR_DEPTH) == 'L') return BallType.Type4;
                return BallType.Type3;
            }

            return part switch
            {
                3 => ANCHOR_STOCK_WOOD[((int)MathF.Max(MathF.Abs(dx), MathF.Abs(dz)) + 1) / 3 % 2],
                2 or 7 => BallType.Type7,                                //yellow lashings, and the hoops' hangers
                6 => BallType.Type1,                                     //red flukes
                9 => BallType.Type5,                                     //glass: unread
                _ => ANCHOR_IRON[(k / 2) % 2],                           //the shank in bands of black and blue
            };
        }

        #endregion
    }
}
