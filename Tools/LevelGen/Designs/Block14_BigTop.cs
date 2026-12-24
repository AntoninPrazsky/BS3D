using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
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
        //one end swings down and hangs from the other, and the first Tightrope's nine-column rope, let go of by one
        //post, would have hung most of the way to the line and stayed there - a loss no player could see coming from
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

        /// <summary>
        /// A rope two cells deep and two levels tall along x between the posts, its lower level at each column out from
        /// the middle read off <paramref name="lowAt"/> (index |cx|). Consecutive columns may step by one level only:
        /// the two-level section is what keeps a step a same-level neighbour on either parity (the Coil's Bridge cable).
        /// </summary>
        private static bool HangingRope(int cx, int cz, int i, int[] lowAt)
        {
            int a = Math.Abs(cx);
            if (!RigRow(cz) || a >= lowAt.Length) return false;
            return i == lowAt[a] || i == lowAt[a] + 1;
        }

        //--- 1. TIGHTROPE: the opener --------------------------------------------------------------------------
        //Two posts and one rope between them, drawn as the catenary it settles into. Three colours: the posts red,
        //the rope yellow at its ends and blue in the middle. The one idea the chapter teaches here is the release:
        //shoot a post's red away and the rope swings down off the other post like a trapeze let go.

        private const byte TIGHTROPE_DEPTH = 8;
        private static readonly int[] TIGHTROPE_ROPE = { 0, 0, 1, 2 };

        private static Design Tightrope() => BigTop("Tightrope", TIGHTROPE_DEPTH, shots: 20, ceilingStep: 8,
            hz: 8f, damping: 0.6f, fieldLevels: BIGTOP_FIELD_LEVELS,
            occupied: (cx, cz, i) =>
                BigTopPost(cx, cz, i, -4, 2, TIGHTROPE_DEPTH) || BigTopPost(cx, cz, i, 4, 2, TIGHTROPE_DEPTH)
                || HangingRope(cx, cz, i, TIGHTROPE_ROPE),
            colour: (cx, cz, i) =>
            {
                int a = Math.Abs(cx);
                if (a >= 4) return PostInk(cz) == 0 ? BallType.Type1 : BallType.Type9;
                return a >= 2 ? BallType.Type7 : BallType.Type3;
            });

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

        //--- 5. TRAPEZE: a bar on two ropes, and the flyer hanging from it ---------------------------------------
        //The trapeze: a bar slung on two long ropes from the glass, and the flyer hanging from its middle by the hands -
        //a gold body, blue legs. Cut a rope and the bar swings down on the other like the real thing let go; the ropes
        //are two inks each, so it takes two shots to do.

        private const byte TRAPEZE_DEPTH = 10;
        private const int TRAPEZE_ROPE = 3;
        private const int TRAPEZE_BAR = 5;

        private static bool TrapezeFlyer(int cx, int cz, int i) => RigRow(cz) && Math.Abs(cx) <= 1 && i < TRAPEZE_BAR && i >= 1;

        private static Design Trapeze()
        {
            Design design = TrapezeRig();

            //THE TWO PLATFORMS (#257's crate, its first level): the boards a flyer stands on high either side of a
            //trapeze, here two crates level with the bar and out past the field's edge. Out past it so they never stand
            //in the cluster's own cells; level with the bar so a shot banked off the inside face comes back into the rig
            //from the side the player is not standing on. Straight shots pass under them to the bar and the flyer.
            design.Crates = new[]
            {
                new CrateSpec { X = -TRAPEZE_PLATFORM_X, Y = TRAPEZE_PLATFORM_Y, Z = -0.75f, Width = 3f, Height = TRAPEZE_PLATFORM_H, Depth = 3f },
                new CrateSpec { X = TRAPEZE_PLATFORM_X, Y = TRAPEZE_PLATFORM_Y, Z = -0.75f, Width = 3f, Height = TRAPEZE_PLATFORM_H, Depth = 3f },
            };

            return design;
        }

        //Where the platforms stand, in world units from the field's floor on its axis: fourteen out (the field is seven
        //and a half wide either side), and a little over the bar's own height - its layout level plus the field's offset,
        //in levels of one over root two. TEN OUT WAS TOO NEAR, and the review of #690 said why by arithmetic before a
        //capture showed it: from the low play camera at the end-on bearings, the line up to the top of the near rope
        //crossed the near platform, which then hid the rig's top. At fourteen, and two and a half tall, that line passes
        //under it by two units.
        private const float TRAPEZE_PLATFORM_X = 14f;
        private const float TRAPEZE_PLATFORM_H = 2.5f;
        private const float TRAPEZE_PLATFORM_Y = (BIGTOP_FIELD_LEVELS - TRAPEZE_DEPTH + TRAPEZE_BAR + 1.6f) * 0.70710678f;

        private static Design TrapezeRig() => BigTop("Trapeze", TRAPEZE_DEPTH, shots: 22, ceilingStep: 8,
            hz: 7f, damping: 0.5f, fieldLevels: BIGTOP_FIELD_LEVELS,
            occupied: (cx, cz, i) =>
                BigTopPost(cx, cz, i, -TRAPEZE_ROPE, TRAPEZE_BAR, TRAPEZE_DEPTH) || BigTopPost(cx, cz, i, TRAPEZE_ROPE, TRAPEZE_BAR, TRAPEZE_DEPTH)
                || (RigRow(cz) && Math.Abs(cx) <= TRAPEZE_ROPE && (i == TRAPEZE_BAR || i == TRAPEZE_BAR + 1))
                || TrapezeFlyer(cx, cz, i),
            colour: (cx, cz, i) =>
            {
                if (TrapezeFlyer(cx, cz, i)) return i >= 3 ? BallType.Type7 : BallType.Type3;
                if (i > TRAPEZE_BAR + 1)
                    return PostInk(cz) == 0 ? BallType.Type4 : BallType.Type11;
                return Math.Abs(cx) >= 2 ? BallType.Type1 : BallType.Type9;
            });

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
        //in 16. The place proposed first was Trapeze's; that level is the only one with crates (#257), so it stays until a
        //redraw carries them.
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

        //--- 8. BRIDGE: a rope bridge between two towers -------------------------------------------------------
        //A plank deck slung between two towers, a handrail rope either side and a hanger every other plank. The planks
        //alternate two woods, so each is a group: take one and the deck parts there, and what is left hangs on the
        //handrails. Take a handrail's hangers and the deck swings down off it.

        private const byte BRIDGE_TOP_DEPTH = 10;
        private const int BRIDGE_TOWER = 4;
        private static readonly int[] BRIDGE_DECK = { 3, 3, 4, 4 };
        private const int BRIDGE_RAIL_RISE = 3;

        private static bool BridgeTower(int cx, int cz, int i) =>
            (cx == BRIDGE_TOWER || cx == BRIDGE_TOWER + 1 || cx == -BRIDGE_TOWER || cx == -BRIDGE_TOWER - 1)
            && cz >= -3 && cz <= 2 && (cz <= -2 || cz >= 1) && i >= BRIDGE_DECK[3];

        private static bool BridgeDeck(int cx, int cz, int i)
        {
            int a = Math.Abs(cx);
            if (a >= BRIDGE_TOWER || cz < -2 || cz > 1) return false;
            return i == BRIDGE_DECK[a] || i == BRIDGE_DECK[a] + 1;
        }

        private static bool BridgeRail(int cx, int cz, int i)
        {
            int a = Math.Abs(cx);
            if (a >= BRIDGE_TOWER || (cz != -3 && cz != 2)) return false;
            int rail = BRIDGE_DECK[a] + BRIDGE_RAIL_RISE;
            return i == rail || i == rail + 1;
        }

        /// <summary>
        /// A hanger: the rail's row and the deck's edge row beside it, on the level between the two. Two cells and not
        /// one because a single cell under the rail touches the deck below it on one parity only.
        /// </summary>
        private static bool BridgeHanger(int cx, int cz, int i)
        {
            int a = Math.Abs(cx);
            if (a >= BRIDGE_TOWER || a % 2 != 0 || (cz != -3 && cz != -2 && cz != 1 && cz != 2)) return false;
            return i > BRIDGE_DECK[a] + 1 && i < BRIDGE_DECK[a] + BRIDGE_RAIL_RISE;
        }

        private static Design Footbridge() => BigTop("Footbridge", BRIDGE_TOP_DEPTH, shots: 32, ceilingStep: 9,
            hz: 11f, damping: 0.6f, fieldLevels: BIGTOP_FIELD_LEVELS,
            occupied: (cx, cz, i) =>
                BridgeTower(cx, cz, i) || BridgeDeck(cx, cz, i) || BridgeRail(cx, cz, i)
                || BridgeHanger(cx, cz, i) || (BridgeDeckEnd(cx, cz, i)),
            colour: (cx, cz, i) =>
            {
                if (BridgeTower(cx, cz, i)) return PostInk(cz) == 0 ? BallType.Type4 : BallType.Type11;
                if (BridgeRail(cx, cz, i) || BridgeHanger(cx, cz, i)) return cz < 0 ? BallType.Type1 : BallType.Type3;
                return Math.Abs(cx) % 2 == 0 ? BallType.Type10 : BallType.Type7;
            });

        /// <summary>The deck's two ends, carried into the towers' gap so the planks seat on the towers.</summary>
        private static bool BridgeDeckEnd(int cx, int cz, int i)
        {
            int a = Math.Abs(cx);
            return (a == BRIDGE_TOWER || a == BRIDGE_TOWER + 1) && cz >= -1 && cz <= 0
                && (i == BRIDGE_DECK[3] || i == BRIDGE_DECK[3] + 1);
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
