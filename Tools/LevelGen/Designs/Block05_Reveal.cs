using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>The Reveal</b>, the campaign's fifth chapter: its designs, and the helpers no other block's designs use, in
    /// the order <c>Program.cs</c> held them — the play order is <see cref="Main"/>'s, and the block's name, music
    /// and ball style are in <see cref="CampaignSet"/>'s tables. Split out of <c>Program.cs</c> in #386.
    /// </summary>
    internal static partial class Program
    {

        //BULB, IN ONION'S PLACE SINCE 2026-12-19 (#1278): the owner played its third round and promoted it: interesting, fun
        //and bigger, for the second half of the chapter.
        //ONION AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-17): 959 balls, 15 groups, four colours, cleared in 13
        //shots (10 to 15) of 48, the line never nearer than 5.2. The Reveal's original: a whole sphere coloured like a halved
        //onion (a yellow skin, a white and silver bulk, a green heart), each course ringed by its own radius so that the
        //anchor course carried every layer, and the outer boundary swung round the axis into six staves to the glass. A
        //sphere hangs from its top pole: 16 cells on the glass carried 959 balls, 60 each.
        //THE SECOND ROUND (2026-12-17), half of Onion's bulb hung by its cut face, its layers wound into ten spiral staves
        //(1,113 balls, 41 groups, 15 of 16 cleared in 35), was the owner's "Upravit" (2026-12-18): "it looks nice, but it
        //is not fun at all - it is boring ... only boring shooting of colour into vertical slanted stripes ... nothing
        //interesting happens physically, there is no threat of a swing into the net". The one moment he liked: a green
        //came early and he had to move the gun in to hit the bulb's tip.
        //⚠ THE PLAY PROBE DOES NOT SEE IT: at its own budget the second round came within the line's reach as often as
        //Lamp does (0.8 close calls a deal, the line crossed by 2.8 and won back), and the owner felt no swing. What came
        //near the line was the whole body lowered by the glass. What sways is a STRAND: the sockets are critically damped
        //at 15 Hz, so a dense lattice moves as one rigid body and stops dead (ClusterStartSwing's measurement), and a bulb
        //on a neck two balls thick does not visibly lean when a scale goes (tried: 684 balls on a neck of radius 2.2).
        //⚠ A HOLLOW BULB ON EIGHT LEAVES (strips three balls wide from a ring on the glass) reads from the stand as
        //slanted stripes again: the camera frames the field's lowest courses, and the leaves fill the top of the frame.
        //WHAT IS KEPT: Onion's layers (a skin of scales, a white inside, a green heart) and the green tip at the bottom.
        //WHAT IS NEW:
        //  - THE BULB HANGS ON A NECK (BULB_NECK), its core the heart's green up to the glass, its ring in quarters of the
        //    lower scales' colours turned an eighth of a turn from the upper ones: four small groups high over the
        //    shoulder, the bulb's hinge.
        //  - THE SKIN IN EIGHT SCALES, an upper and a lower tier of four turned an eighth of a turn apart (a brick bond),
        //    not staves to the glass.
        //  - ROOTS under it, one-ball threads towards the net from the lower scales, which drop with their scale.
        //  - EIGHT SMALL BULBS ON ONE-BALL STRINGS round it (BULBLET_COUNT), every other one hung low, near the net: the
        //    strands that sway. Each is a skin of one colour round a green heart, the high ones in the upper scales'
        //    colours and the low ones in the lower scales', so the skin or the string drops one whole.
        //MEASURED (LevelGen, 16 deals, 2026-12-18, in Onion's entry at 38 shots and the glass every 8): 739 balls, 44
        //groups, six colours; 12 of 16 cleared in 33 (28 to 35), four out of shots, none lost at the line, which was
        //crossed by 2.1 and won back, 2.4 close calls a deal (Casket's 3.1, Lamp's 0.9; the second round's 0.8 came from
        //the glass lowering it, these from the low bulbs swinging: the glass every 7 or 9 moved them by a tenth). With
        //the low bulbs a course lower, 5.3 calls a deal. Sag 0 of 5. At rest the widest socket stands 0.057 of a ball
        //open, at the top of a high bulb's string (Brig's 0.050, the owner's rule a twentieth).

        private const byte BULB_GRID = 21;
        private const byte BULB_DEPTH = 20;
        private const byte BULB_FIELD = 24;

        //The bulb: its centre under the glass, its horizontal and vertical radii, the neck's radius, and the green core
        //up the axis (from the glass to the heart, and on to the bottom pole)
        private const float BULB_CENTRE = 5.6f;
        private const float BULB_RH = 4.3f;
        private const float BULB_RV = 3.2f;
        private const float BULB_NECK = 2.2f;
        private const float BULB_CORE = 0.8f;

        //Its layers, as a share of the ellipsoid's own radius: the heart inside this, the white inside that
        private const float BULB_HEART = 0.33f;
        private const float BULB_BULK = 0.68f;

        //The roots: how many, how far out from the axis, and how far under the glass they reach
        private const int BULB_ROOTS = 8;
        private const float BULB_ROOT_RING = 2.4f;
        private const float BULB_ROOT_END = 11.0f;

        //The small bulbs: how many round the bulb, how far out, their radius, the depths of their centres (high and low by
        //turns), and the share of their radius their heart fills
        private const int BULBLET_COUNT = 8;
        private const float BULBLET_OUT = 7.4f;
        private const float BULBLET_RADIUS = 1.7f;
        private static readonly float[] BULBLET_DEPTH = { 4.6f, 11.3f };
        private const float BULBLET_HEART = 0.56f;

        private static readonly BallType[] BULB_UPPER = { BallType.Type7, BallType.Type6 };   //yellow, magenta
        private static readonly BallType[] BULB_LOWER = { BallType.Type5, BallType.Type3 };   //cyan, blue
        private const BallType BULB_HEART_COLOUR = BallType.Type2;                           //green
        private const BallType BULB_BULK_COLOUR = BallType.Type4;                            //white

        /// <summary>
        /// <b>Bulb</b> (level 50, in Onion's place since 2026-12-19, #1278): a whole bulb hung on a neck, roots under it, and
        /// eight small bulbs round it on one-ball strings, four high and four low, each a pendulum.
        /// </summary>
        private static Design Bulb() => new()
        {
            File = "Bulb.json",
            Name = "Bulb",
            Grid = BULB_GRID,
            Depth = BULB_DEPTH,
            FieldLevels = BULB_FIELD,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            //The budget the owner played and promoted it at, Onion's entry's while it was a prototype: his two clears took 65
            //shots between them, and a clear of 32 or 33 and six is 38 or 39. At 39 the play probe ran the same four deals of
            //16 out of shots as at 38
            Shots = 38,
            CeilingStep = 8,
            OccupiedBlock = (x, z, i, depth) => BulbCell(x, z, i) != 0,
            BlockColour = BulbColour,
        };

        /// <summary>The bulb's horizontal radius at a depth under the glass, 0 above or under it.</summary>
        private static float BulbRadiusAt(float d)
        {
            float v = (d - BULB_CENTRE) / BULB_RV;
            return v * v < 1f ? BULB_RH * MathF.Sqrt(1f - v * v) : 0f;
        }

        /// <summary>A point a quarter cell off the lattice in x and z, so a string through it is one ball on every course.
        /// </summary>
        private static (float x, float z) OnString(float x, float z) => (MathF.Round(x) + 0.25f, MathF.Round(z) + 0.25f);

        private static (float x, float z) BulbRootAxis(int k)
        {
            float a = (k + HALF) * MathF.Tau / BULB_ROOTS;
            return OnString(BULB_ROOT_RING * MathF.Cos(a), BULB_ROOT_RING * MathF.Sin(a));
        }

        private static (float x, float z) BulbletAxis(int k)
        {
            float a = (k + HALF) * MathF.Tau / BULBLET_COUNT;
            return OnString(BULBLET_OUT * MathF.Cos(a), BULBLET_OUT * MathF.Sin(a));
        }

        /// <summary>
        /// What a cell is: 0 nothing, 1 the bulb or its neck, 2 a root, 3 a small bulb, 4 a small bulb's string. The small
        /// bulb's index comes out in <paramref name="which"/>.
        /// </summary>
        private static int BulbCell(int x, int z, int i, out int which)
        {
            which = -1;
            Centred(x, z, i, BULB_GRID, out float dx, out float dz);
            float d = BelowGlass(i, BULB_DEPTH);
            float r = MathF.Sqrt(dx * dx + dz * dz);

            float rb = BulbRadiusAt(d);
            if (rb > 0f && r <= rb) return 1;
            if (d <= BULB_CENTRE && r <= BULB_NECK) return 1;

            for (int k = 0; k < BULB_ROOTS; k++)
            {
                (float ax, float az) = BulbRootAxis(k);
                float ex = dx - ax, ez = dz - az;
                if (ex * ex + ez * ez <= 0.4f * 0.4f && d > BULB_CENTRE && d <= BULB_ROOT_END) return 2;
            }

            for (int k = 0; k < BULBLET_COUNT; k++)
            {
                (float bx, float bz) = BulbletAxis(k);
                float ex = dx - bx, ez = dz - bz, ey = d - BULBLET_DEPTH[k % 2];
                which = k;
                if (ex * ex + ez * ez + ey * ey <= BULBLET_RADIUS * BULBLET_RADIUS) return 3;
                if (ex * ex + ez * ez <= 0.4f * 0.4f && d <= BULBLET_DEPTH[k % 2]) return 4;
            }

            which = -1;
            return 0;
        }

        private static int BulbCell(int x, int z, int i) => BulbCell(x, z, i, out _);

        private static BallType BulbColour(int x, int z, int i)
        {
            int part = BulbCell(x, z, i, out int k);
            Centred(x, z, i, BULB_GRID, out float dx, out float dz);
            float d = BelowGlass(i, BULB_DEPTH);
            float r = MathF.Sqrt(dx * dx + dz * dz);

            if (part == 2 || part == 4) return BULB_BULK_COLOUR;   //a root, a string

            if (part == 3)
            {
                //A small bulb: a green heart in a skin of one colour, the high ones in the upper scales' colours and the low
                //ones in the lower scales', so the whole reads as one bulb's two tiers
                (float bx, float bz) = BulbletAxis(k);
                float ex = dx - bx, ez = dz - bz, ey = d - BULBLET_DEPTH[k % 2];
                if (ex * ex + ez * ez + ey * ey <= BULBLET_HEART * BULBLET_HEART * BULBLET_RADIUS * BULBLET_RADIUS)
                    return BULB_HEART_COLOUR;
                return k % 2 == 0 ? BULB_UPPER[(k / 2) % 2] : BULB_LOWER[(k / 2) % 2];
            }

            //The bulb: the green core up the axis and the heart, the white inside, the skin in scales
            if (r <= BULB_CORE) return BULB_HEART_COLOUR;
            float v = (d - BULB_CENTRE) / BULB_RV;
            float rho = MathF.Sqrt((r / BULB_RH) * (r / BULB_RH) + v * v);
            if (rho <= BULB_HEART) return BULB_HEART_COLOUR;
            if (rho <= BULB_BULK) return BULB_BULK_COLOUR;

            //The neck's ring and the lower scales in the lower tier's colours, an eighth of a turn round from the upper scales
            float turns = MathF.Atan2(dz, dx) / MathF.Tau + 0.5f;
            int lower = (int)MathF.Floor(turns * 4f + 0.5f) % 2;
            if (BulbRadiusAt(d) <= 0f || r > BulbRadiusAt(d)) return BULB_LOWER[lower];
            if (d <= BULB_CENTRE) return BULB_UPPER[(int)MathF.Floor(turns * 4f) % 2];
            return BULB_LOWER[lower];
        }

        #region The reveals (#161)

        //Onion (level 41 until #1278) was the family's original and these are the answer to what #161 actually asked
        //for: an inside that is a DIFFERENT SHAPE, "a mango, or a kinder surprise", and not a smaller sphere of another
        //colour. Four facts decide how one is built, and three of them are things Onion did not do.
        //
        //THE UNDERSIDE IS THE FACE THE PLAYER SEES. The cluster hangs from the glass and the gun stands on the
        //island below it, so anything open at the bottom shows its inside from the first frame. A bell with a
        //clapper in it is not a reveal at all; every body here is closed underneath.
        //
        //A BODY HUNG FROM ITS WIDEST SECTION HAS NO ANCHOR PROBLEM. The anchor layer is the layout's top level
        //and nothing else touches the glass, so whatever that layer is made of decides the level: one colour
        //there and the first matching ball takes everything. A sphere narrows to a point up there, which is the
        //trap Onion answered by RE-COLOURING each level by its own radius - measured, its anchor layer was 16 cells
        //in two colours. Answer it with the SILHOUETTE instead and the colouring is free: the shipped
        //Chest's lid was 49 cells in four colours.
        //
        //THE PAYOFF MUST HANG ON ITS OWN, and this is the one no gate can see, because Validate only reads the
        //layout as authored. Measured off the emitted files: keep only Onion's green heart and all 161 balls of
        //it fell - it was held up by the white around it, so the thing the level is named for cannot outlive the
        //peel. Every payoff here reaches the glass through its own cord, stalk or stem and measures 0 balls
        //falling when everything else is taken away.
        //
        //AND IT MUST BE SEALED. A payoff a shot can already touch is not a reveal; 20 of Onion's 161 heart balls
        //were on the outside at the start. Sealed costs something worth naming: the magazine draws evenly among
        //the colours still ALIVE, so part of the draw cannot clear anything until the shell is breached. It is
        //not a dead shot - a payoff-coloured ball lands on the shell and becomes a seed of its own colour out
        //there - but it is a slow one, and it is why these budgets are generous against their clears.

        //CASKET, IN CHEST'S PLACE SINCE 2026-12-18 (#1278): the owner played it and promoted it: good, for the first half of
        //the chapter, nearer the start; a swing through into the net can happen, and the aim has to be precise to keep the
        //streak.
        //CHEST AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-17): 630 balls in 30 groups and four colours, cleared in 23
        //shots (20 to 35) of 56, 9 % of the rounds with nowhere to send the ball. The pearl's white is dealt from the first
        //round, and nothing of the pearl can be reached until a wall is gone.
        //WHAT IS KEPT: the box (its lid, walls and floor two cells thick) and the white pearl hanging inside it on its cord
        //from the glass, the payoff.
        //WHAT IS NEW:
        //  - A LARGER BOX, ten cells across where Chest's was eight (CASKET_HALF), so a wall is five slats and the level 47
        //    groups.
        //  - FOUR SLAT COLOURS where Chest had three (blue added), so the sealed white is one of five.
        //  - A GLASS BUTTON in the middle of the floor (CASKET_BUTTON), the door any colour opens: a white ball has somewhere
        //    to go from the first round, and the hole looks up at the pearl.
        //  - The box's lone balls are joined to the box (JoinLoneBalls): beside the cord the emitter's repair joined one to
        //    the pearl, and the reveal gate refused the level.
        //  ⚠ AT A FIFTH OF THE BUDGET the glass (every 8) lost 2 of 16 deals at the line and 4 out of shots: the box hangs by
        //    its walls and swings. Chest's own every 12 lost 1 and 2; every 10 lost 3 and 4.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 894 balls (21 of them glass), 47 groups, five colours. At 56 shots and the
        //glass every 12: 15 of 16 cleared in 35 (30 to 44), nowhere 3 %. At 38 (the probe's median 35 and three) and every
        //12: 13 of 16 cleared in 34 (30 to 38), one lost at the line, two out of shots, nowhere 3 %. Sag 0 of 5, the
        //line nearest at 0.49 under it, regained within the rescue window.
        //The box: its grid and its half-width (its walls, lid and floor are the crate's figures below)
        private const byte CASKET_GRID = 17;
        private const float CASKET_HALF = 4.6f;

        //The button: the floor's cells within this radius of the axis are glass
        private const float CASKET_BUTTON = 1.6f;

        //The slats' colours by turns: brown, silver, orange and blue. ⚠ The slats come off the play camera as broad
        //VERTICAL BANDS across the front face, and in black, red and gold the shipped Chest read as a national flag (the
        //owner, #418); timber, iron, brass and blue read as a crate's materials. The banding, (x / 2) + (z / 2), is
        //Mosaic's rule with the level term dropped, and is what keeps two same-coloured columns from merging across levels:
        //constant sums run along the one diagonal a cell never touches across levels (its cross-level neighbours are the
        //+1,+1 pair, never +1,-1)
        private static readonly BallType[] CASKET_SLATS = { BallType.Type10, BallType.Type11, BallType.Type9, BallType.Type3 };

        /// <summary>
        /// <b>Casket</b>, level 43, in Chest's place (#1278): Chest's box and the pearl on its cord inside, the box larger and
        /// in slats of four colours, with a glass button in its floor any colour opens.
        /// <para>
        /// Square where every other reveal here is turned: the box is cut on the <b>Chebyshev</b> extent, taken straight off
        /// the offsets (<see cref="CasketPart"/> works in the lattice frame), so its faces are straight in WORLD space and
        /// carry the packing's half-cell stagger, a brick bond. <b>The pearl hangs from the lid, not from the box</b>: the
        /// cord is a column of the pearl's own colour up the axis and through the lid to the glass, so the pearl stays when
        /// the box is gone, and the cavity is sealed, so nothing of it is on the outside at the start.
        /// </para>
        /// </summary>
        private static Design Casket() => new()
        {
            File = "Casket.json",
            Name = "Casket",
            Grid = CASKET_GRID,
            Depth = CHEST_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            //Inert in the cavern (SceneRenderer.ReplacesSky, #142); the block's number, as Bulb states it
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            //The probe's median 35 and three. The glass every 12, not a fifth of the budget: the line is what loses Casket
            //(at every 8, 2 of 16 deals lost at it; at every 12, 1). Twelve is also the block's difficulty CURVE (#239): the
            //shipped Chest at nine stood tightest in the block directly behind the roomiest, a threefold drop in the margin
            //between two neighbours, which the owner reported as a difficulty spike
            Shots = 38,
            CeilingStep = 12,
            Payoff = (x, z, r, ang, i, depth) => CasketPart(x, z, i) == 2,   //the pearl and its cord
            OccupiedBlock = (x, z, i, depth) => CasketPart(x, z, i) != 0,
            BlockKind = (x, z, i, depth) => CasketPart(x, z, i) == 3 ? BallKind.Transparent : BallKind.Normal,
            BlockColour = (x, z, i) => CasketColours()[x, z, i],
        };

        private static BallType[,,] _casketColours;

        /// <summary>The pearl white, the box by its slats, with the box's lone balls joined to the box (<see cref="JoinLoneBalls"/>):
        /// beside the cord the emitter's own repair would join one to the pearl.</summary>
        private static BallType[,,] CasketColours() => _casketColours ??= JoinLoneBalls(CASKET_GRID, CHEST_DEPTH,
            (x, z, i) => CasketPart(x, z, i) == 1,
            (x, z, i) => CasketPart(x, z, i) == 2 ? BallType.Type4 : Band((x / 2) + (z / 2), CASKET_SLATS));

        /// <summary>
        /// What a cell of the casket is: <c>0</c> nothing, <c>1</c> the box, <c>2</c> the pearl or its cord, <c>3</c> the
        /// button. One function for the shape and the colouring both, as <see cref="HelixStrand"/> is for its strands: a
        /// hollow body and its contents cannot be cut in one frame and coloured in another.
        /// </summary>
        private static int CasketPart(int x, int z, int i)
        {
            Centred(x, z, i, CASKET_GRID, out float dx, out float dz);

            float r = MathF.Sqrt(dx * dx + dz * dz);
            float d = BelowGlass(i, CHEST_DEPTH);
            float dy = d - PEARL_DROP;

            //The pearl and its cord are tested FIRST, so the lid is pierced by the cord rather than the cord
            //being clipped by the lid - which is the difference between a pearl bonded to the glass in its own
            //colour and a pearl that falls with the box
            if (r * r + dy * dy <= PEARL_RADIUS * PEARL_RADIUS) return 2;
            if (r <= CORD_HALF && d <= PEARL_DROP) return 2;

            //The square extent Chebyshev recovers from the polar pair, taken straight off the offsets
            float box = MathF.Max(MathF.Abs(dx), MathF.Abs(dz));
            if (box > CASKET_HALF) return 0;

            bool insideWalls = box <= CASKET_HALF - CHEST_WALL;
            if (insideWalls && i < CHEST_FLOOR && r <= CASKET_BUTTON) return 3;

            bool underLid = i >= CHEST_FLOOR && i < CHEST_DEPTH - CHEST_LID;
            return insideWalls && underLid ? 0 : 1;
        }

        //FROND, IN FOSSIL'S PLACE SINCE 2026-12-20 (#1278): the owner played it with the glass pairs and promoted it. Of the
        //round before he said it is good, and tense, since it can sag under the net: for the chapter's second half.
        //FOSSIL AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-17): 562 balls, 16 groups, four colours, cleared in 16
        //shots (13 to 22) of 36, one deal lost at the line, 9 % of the rounds with nowhere to send the ball. A plain
        //boulder in 3x3x3 blocks of black, blue and white with a fern frond pressed flat inside it: a picture drawn off a
        //bitmap, held a cell and a half inside the rim so that none of it showed, on a stem that reached the glass.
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
        //HE PLAYED IT WITH THEM (2026-12-20) and promoted it without a note: cleared in 33 shots of the 40. At the rule's 39
        //the play probe reads as at 40: 15 of 16 cleared in 34 (31 to 39), one out of shots; sag 0 of 5.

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

        /// <summary>
        /// <b>Frond</b> (level 49, in Fossil's place since 2026-12-20, #1278): four fern fronds curled tight (fiddleheads) in a
        /// stone of irregular patches, on a core from the glass. A frond whose stone is shot away unfurls and hangs from the
        /// core towards the net.
        /// </summary>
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
            //The owner's clear, 33 shots, and six (the play probe's median and three is 37), the glass every budget over
            //five. He played and promoted it in Fossil's entry, at 40 and the glass every 8
            Shots = 39,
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

        //MANGO AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-14): 530 balls in 13 groups and five colours, cleared in 16
        //shots (12 to 26, a lottery), 21 % of the rounds with nowhere to send the ball. Its peel is eight strips and its flesh
        //eight more, each strip a whole meridian, so a shot takes a sixteenth of the fruit; and the flesh's two colours and the
        //stone's are three of five sealed, dealt from the first round with nowhere to go.
        //WHAT IS KEPT: the fruit hung from the glass and closing under it, sealed, and a stone inside that hangs on a stalk of
        //its own, so the fruit can go and leave it swinging.
        //WHAT IS NEW:
        //  - THE POD IS FIFTEEN STAVES, from the glass towards the button, turning a tenth of a radian a unit down so the pod
        //    swirls, in cyan, magenta and green by turns. Three colours and not two, because the staves narrow towards the
        //    bottom, and of two colours a stave pinched to nothing let the two beside it, one colour, weld into one group three
        //    staves wide. Every stave but one hangs from the glass (that one's glass cell is a stud's, and the emitter's
        //    lone-ball repair recolours it), so a shot takes one and the rest keep their hold. ⚠ A quarter of a radian a unit
        //    turned each stave across two of its neighbours over the pod's depth, and on the lattice the staves read as
        //    patches, not bands; straight, they read as steps. A tenth reads as bands.
        //    ⚠ A SHELL OF GROUPS THAT DO NOT REACH THE GLASS TEARS INTO ROPES. The first drawing was bricks in a spiral bond,
        //    each brick its own group (57 of them): eaten, it left flaps of bricks hanging from one brick still on the glass,
        //    and a flap swung down past the line, 5 of 16 deals lost (3 of 16 shallower, 4 with ribs cut into it). A stave is
        //    a group that reaches the glass, which a flap never is.
        //  - THE STUDS: two rows of yellow bosses, two courses tall, set into the staves' outer face, the first on the glass
        //    course itself; every other stave in a row and the others in the next. Fifteen is odd, so at the seam two staves
        //    side by side are studded in the first row; the studs' width keeps those two apart. A stud is a small shot that
        //    drops nothing, and it outlives its stave: the glass and the staves beside it hold it.
        //  - THE BUTTON IS GLASS: the bottom course is one disc of glass, the pod's lowest point and its door, where the
        //    staves would meet. Most of them end above it: it touches four staves and no stud. Glass takes the colour of the
        //    ball that lands on it, so the door opens to any colour, and that is what the kernel's own colours are for while
        //    the pod is shut. ⚠ Yellow, it was the owner's complaint (2026-12-17): "if my first ball is blue or orange I
        //    cannot place it", because the deal draws from the sealed colours from the first round; the probe had nowhere to
        //    send the ball in 5 % of the rounds and 3 of 16 deals ran out of shots at 33. Glass took that to 0 % and 16 of
        //    16 (his idea: "a few glass balls"). ⚠ Glass studs instead do not clear: the first row stands on the glass
        //    course, and a pane there with nothing beside it stays on the ceiling (the probe never cleared that variant).
        //  - THE KERNEL is the payoff: a lens split in two, orange on one side and blue on the other (on odd courses the
        //    middle column is blue's, so 21 orange to 25 blue), each half on its own stalk from the glass, a cell apart so the
        //    halves never weld. Two sealed colours of six (Plumb's first draft: three of six had nowhere to go in 11 % of
        //    the rounds; fewer sealed colours alone did not cure it, the glass button below did).
        //  - Six colours: cyan, magenta and green for the staves, yellow for the studs, orange and blue inside; the button is
        //    glass.
        //MEASURED (LevelGen, 16 deals, 2026-12-15): 390 balls, 33 groups. No budget: 30 shots (28 to 41), nowhere 4 %, hidden
        //3 %, all 16 cleared, the line never nearer than 1.3. At 33 shots and the glass every 7 (the probe's median and three,
        //the owner's rule): 13 of 16 cleared in 29 (26 to 33), three ran out of shots, nowhere 5 %. Sag 0 of 5. One storey
        //deeper with a third row of studs it was 35 groups, but a lottery (25 to 53) and the line crossed: kept shallow.
        //WITH THE GLASS BUTTON (2026-12-17): 32 groups. At 33 shots all 16 cleared in 28 (24 to 32), nowhere 0 %, hidden 0 %,
        //the line never nearer than 5.5; at 31 (the probe's median and three) and the glass every 6 (the budget over five)
        //15 of 16 in 28 (24 to 30), one ran out of shots, the line never nearer than 5.4. Sag 0 of 5.
        private const byte KERNEL_GRID = 17;
        private const byte KERNEL_DEPTH = 8;

        //The pod: its radius at the glass, the depth (world units) at which its rim would close, and the shell's thickness
        private const float KERNEL_RADIUS = 6.8f;
        private const float KERNEL_DROP = 5.3f;
        private const float KERNEL_SKIN = 1.5f;

        //The staves: how many (a multiple of three, so the three colours close round the pod) and how far they turn, in
        //radians a world unit down from the glass (see the note on the twist above)
        private const int KERNEL_STAVES = 15;
        private const float KERNEL_TWIST = 0.1f;

        //The studs: the course each row of them starts on, counted down from the glass course (0) (a row is two courses
        //tall), how much of a stave's width one takes (centred on it) and how deep into the shell it goes from outside (world
        //units); a row studs every other stave, the next row the others (at the odd seam see the note above)
        private static readonly int[] KERNEL_STUD_ROWS = { 0, 3 };
        private const int KERNEL_STUD_COURSES = 2;
        private const float KERNEL_STUD_WIDTH = 0.6f;
        private const float KERNEL_STUD_DEPTH = 1.0f;

        //The kernel: its centre's depth under the glass, its horizontal and vertical half-sizes, and each stalk's centre off
        //the axis and its half-width (world units)
        private const float KERNEL_SEED_DEPTH = 2.6f;
        private const float KERNEL_SEED_RADIUS = 1.9f;
        private const float KERNEL_SEED_HALF = 1.2f;
        private const float KERNEL_STALK_OFF = 1.6f;
        private const float KERNEL_STALK = 0.9f;

        /// <summary>
        /// <b>Kernel</b>, level 47, in Mango's place (#1278; the owner promoted it without a note, 2026-12-17): a shallow pod
        /// of twisted staves under the glass, studded, with a glass button under it and a two-coloured kernel hung inside on
        /// two stalks of its own.
        /// </summary>
        private static Design Kernel() => new()
        {
            File = "Kernel.json",
            Name = "Kernel",
            Grid = KERNEL_GRID,
            Depth = KERNEL_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 31,
            CeilingStep = 6,
            Payoff = (x, z, r, ang, i, depth) => KernelPart(x, z, i, depth) is 3 or 4,   //the kernel and its stalks
            OccupiedBlock = (x, z, i, depth) => KernelPart(x, z, i, depth) != 0,
            BlockColour = KernelColour,
            BlockKind = (x, z, i, depth) => KernelPart(x, z, i, depth) == 2 ? BallKind.Transparent : BallKind.Normal,
        };

        /// <summary>The pod's rim at a depth under the glass (world units): its full radius at the glass, closing towards
        /// <see cref="KERNEL_DROP"/>.</summary>
        private static float KernelRim(float d)
        {
            float t = d / KERNEL_DROP;

            return t >= 1f ? 0f : KERNEL_RADIUS * MathF.Sqrt(1f - t * t);
        }

        /// <summary>0 air, 1 a stave, 2 the button, 3 the kernel's orange half and its stalk, 4 its blue half and its stalk, 5 a
        /// stud.</summary>
        private static int KernelPart(int x, int z, int i, int depth)
        {
            Centred(x, z, i, KERNEL_GRID, out float dx, out float dz);
            float r = MathF.Sqrt(dx * dx + dz * dz);
            float d = BelowGlass(i, depth);

            float sr = r / KERNEL_SEED_RADIUS;
            float sy = (d - KERNEL_SEED_DEPTH) / KERNEL_SEED_HALF;
            if (sr * sr + sy * sy <= 1f) return dx < 0f ? 3 : 4;

            if (d < KERNEL_SEED_DEPTH && MathF.Abs(dz) <= KERNEL_STALK)
            {
                if (MathF.Abs(dx + KERNEL_STALK_OFF) <= KERNEL_STALK) return 3;
                if (MathF.Abs(dx - KERNEL_STALK_OFF) <= KERNEL_STALK) return 4;
            }

            float rim = KernelRim(d);
            if (r > rim) return 0;
            if (i == 0) return 2;   //the bottom course, whole: the button

            if (r <= rim - KERNEL_SKIN) return 0;

            int row = KernelStudRow(depth - 1 - i);
            if (row >= 0 && r > rim - KERNEL_STUD_DEPTH)
            {
                float along = KernelAlong(dx, dz, d);
                int stave = KernelStave(along);
                float across = along - MathF.Floor(along) - HALF;

                if ((stave + row) % 2 == 0 && MathF.Abs(across) <= KERNEL_STUD_WIDTH * HALF) return 5;
            }

            return 1;
        }

        /// <summary>Which row of studs a course (counted down from the glass) is in, or -1.</summary>
        private static int KernelStudRow(int k)
        {
            for (int row = 0; row < KERNEL_STUD_ROWS.Length; row++)
                if (k >= KERNEL_STUD_ROWS[row] && k < KERNEL_STUD_ROWS[row] + KERNEL_STUD_COURSES) return row;

            return -1;
        }

        /// <summary>Where a cell stands round the pod in staves, the twist taken off: stave n runs from n to n + 1.</summary>
        private static float KernelAlong(float dx, float dz, float d) =>
            (MathF.Atan2(dz, dx) + KERNEL_TWIST * d) / MathF.Tau * KERNEL_STAVES;

        private static int KernelStave(float along) =>
            ((int)MathF.Floor(along) % KERNEL_STAVES + KERNEL_STAVES) % KERNEL_STAVES;

        private static BallType KernelColour(int x, int z, int i)
        {
            int depth = KERNEL_DEPTH;

            switch (KernelPart(x, z, i, depth))
            {
                case 2:                           //glass, the button: unread (the studs' yellow, so no colour joins)
                case 5: return BallType.Type7;    //yellow, the studs
                case 3: return BallType.Type9;    //orange, the kernel's first half
                case 4: return BallType.Type3;    //blue, its second
            }

            Centred(x, z, i, KERNEL_GRID, out float dx, out float dz);
            int stave = KernelStave(KernelAlong(dx, dz, BelowGlass(i, depth)));

            return (stave % 3) switch
            {
                0 => BallType.Type5,   //cyan
                1 => BallType.Type6,   //magenta
                _ => BallType.Type2,   //green
            };
        }

        //LAMP, IN LANTERN'S PLACE SINCE 2026-12-18 (#1278): the owner played it and promoted it: a nice simple level; the
        //cluster can swing into the net, but it is easy to rescue; near the start of the chapter.
        //LANTERN AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-17): 454 balls in 34 groups and five colours, cleared in 32
        //shots (27 to 43) of 58, 3 of 16 deals lost at the line and 11 % of the rounds with nowhere to send the ball. Its wall
        //was panes, six wedges rolled by the course (SectorIndex's rule), and a pane does not reach the glass: an eaten wall
        //hung in ropes that swung 7 world units down.
        //WHAT IS KEPT: the drum plugged at both ends round a hidden bore (Lantern's, on a larger drum), the plugs diced in two
        //colours of their own, so the top plug is reached up the bore once the bottom one is gone.
        //WHAT IS NEW:
        //  - TWELVE STAVES from the glass, each a skin and a bulk, yellow over red and cyan over blue by turns: every
        //    group of the wall hangs from the glass.
        //  - THE PLUGS IN GREEN AND MAGENTA, which the wall does not wear: Lantern's blue plugs welded the blue staves
        //    together through them (25 groups where 24 staves and the plugs should be 34).
        //  - GLASS WINDOWS low on the skin, two in the middle of each stave (courses 0 and 2; the shifted courses between have
        //    no cell that near the middle): the door any colour opens.
        //  ⚠ EIGHT STAVES were 19 groups, and three skin and bulk pairs on twelve 27 (with the blue plugs).
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 714 balls (24 of them glass), 34 groups, six colours. At 58 shots and
        //the glass every 7, all 16 cleared in 38 (32 to 44), nowhere 2 %. At 41 (the probe's median 38 and three) and every
        //8: all 16 cleared in 38 (33 to 41), nowhere 1 %, none lost at the line, the swing at most 4.2 world units (Lantern's
        //7.1 at its own budget). The margin is thin: in the worst deal the lowest ball reached the line, and 0.9 shots a
        //deal brought it within 1.0. Sag 0 of 5 with the glass at rest, the line never nearer than 2.9.
        //The drum: its grid, its outer and bore radii, the radius the skin starts at, and its courses. The bore is hidden by
        //plugs of LANTERN_CAP courses at each end
        private const byte LAMP_GRID = 15;
        private const float LAMP_OUTER = 5.3f;
        private const float LAMP_BORE = 3.0f;
        private const float LAMP_SKIN = 4.3f;
        private const byte LAMP_DEPTH = 10;

        //The staves, and their skin and bulk colours by turns
        private const int LAMP_STAVES = 12;
        private static readonly BallType[] LAMP_SKINS = { BallType.Type7, BallType.Type5 };   //yellow, cyan
        private static readonly BallType[] LAMP_BULKS = { BallType.Type1, BallType.Type3 };   //red, blue

        //The windows: how near a stave's middle (a fraction of the stave) and up to which course
        private const float LAMP_WINDOW_HALF = 0.12f;
        private const int LAMP_WINDOW_HIGH = 3;

        /// <summary>
        /// <b>Lamp</b>, level 41, in Lantern's place (#1278): a drum with a <b>shaft up the middle that nothing outside it
        /// shows</b>, solid at both ends and hollow between, so it reads as a whole vessel until the bottom plug goes and the
        /// drain opens up under it; the wall cut into twelve staves from the glass, each a skin and a bulk, with glass windows
        /// low on the skin.
        /// <para>
        /// <b>The plugs carry colours of their own, and that is the mechanic.</b> Green and magenta are in the two plugs and
        /// nowhere else, so they leave the draw when the plugs do, and half of them are in the TOP plug, which cannot be
        /// touched until the shaft is open: the level keeps handing the player a colour whose only remaining home is up the
        /// bore, a new line of fire, the reveal changing the magazine and not just the view. The plugs are two courses
        /// each (<see cref="LANTERN_CAP"/>): at one, Lantern's first draft, they were a sixth of the draw for 4 % of the
        /// cluster, a tax rather than a mechanic.
        /// </para>
        /// </summary>
        private static Design Lamp() => new()
        {
            File = "Lamp.json",
            Name = "Lamp",
            Grid = LAMP_GRID,
            Depth = LAMP_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            //The probe's median 38 and three, the glass a fifth of the budget, rounded
            Shots = 41,
            CeilingStep = 8,
            //A tube, plugged at both ends. The bore is the reveal and the plugs are what hide it.
            Occupied = (r, ang, i, depth) => r <= LAMP_OUTER && (r >= LAMP_BORE || i < LANTERN_CAP || i >= depth - LANTERN_CAP),
            Kind = (r, ang, i, depth) => LampWindow(r, ang, i) ? BallKind.Transparent : BallKind.Normal,
            Colour = LampColour,
        };

        /// <summary>Whether a wall cell is glass: on the skin, low, and near the middle of its stave.</summary>
        private static bool LampWindow(float r, float ang, int i)
        {
            if (r < LAMP_SKIN || i > LAMP_WINDOW_HIGH) return false;
            float turns = (ang / MathF.Tau) + 0.5f;
            float along = turns * LAMP_STAVES - MathF.Floor(turns * LAMP_STAVES);   //0..1 across the stave
            return MathF.Abs(along - 0.5f) <= LAMP_WINDOW_HALF;
        }

        /// <summary>The wall by its stave and its layer; the plugs diced in green and magenta, which the wall does not wear.</summary>
        private static BallType LampColour(float r, float ang, int i, int depth)
        {
            if (r < LAMP_BORE) return BandPolar(r, ang, i / 2, new[] { BallType.Type2, BallType.Type6 });

            int stave = SectorIndex(ang, 0f, LAMP_STAVES);
            return r >= LAMP_SKIN ? Band(stave, LAMP_SKINS) : Band(stave, LAMP_BULKS);
        }

        #endregion

        #region The Reveal's second hang (#255)

        //THE REVEAL'S SECOND FIVE (#255). The block's rule is unchanged - an outer body with a
        //DIFFERENTLY-SHAPED thing standing inside it, and clearing the outside is the payoff (#161) - and
        //what the five add is WHAT is found in there. The first hang's payoffs are all objects at rest: a
        //nested shell, a ball in a box, a picture in a rock, a stone on a stalk, an open shaft. These five
        //are payoffs that DO something, which is the owner's physics ask arriving inside this block's own
        //grammar: a star whose light is the colour the level withheld (Spark, cut as a gem since #1278:
        //Brilliant), a roof of hanging spires (Grotto, a geode whose petals fall open since #1278: Druse), a balance frozen mid-tip that springs when a pan is
        //cut (Scales, in a striped tube with glass windows since #1278: Plumb), a ship riding at anchor (Ship, in one-cell stripes with glass windows since #1278: Brig), and a weight on two coils that swings the moment the
        //barrel opens (Spring, staved and hooped since #1278: Cask).
        //
        //THE ONE STRUCTURAL RULE ALL FIVE OBEY is the block's own: the outer body and the thing inside it
        //are coloured out of DISJOINT palettes, so no group can ever span both and a shot that opens the
        //shell cannot take the payoff with it. Each design's doc states its two sets. The second rule is
        //the cavern's: the scene replaces the sky and drives its own dim light rig, so an inner payoff is
        //painted in something that reads hot in the dark (yellow, red, orange) against an outer shell that
        //does not.
        //
        //NUMBERS BELOW ARE THE DRAWINGS', except where a doc says a figure was measured. Each design's doc
        //names the checks its judged spec flagged and what was found when they were run.

        //BRILLIANT, IN SPARK'S PLACE SINCE 2026-12-17 (#1278): the owner played it and promoted it.
        //SPARK AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-14): 390 balls in 7 groups and five colours, cleared in 9
        //shots (6 to 13, a lottery), 18 % of the rounds with nowhere to send the ball. Its shell is four facets in two
        //colours, so four shots open it, and the star's yellow and the threads' orange are dealt from the first round with
        //nowhere to go until it is open.
        //
        //WHAT IS KEPT: the crystal and the star, cell for cell (SparkPart, two cells further in on a wider field), so the
        //reveal is the one the chapter has: a cold stone, and the only warm thing in it sealed inside on two threads.
        //
        //WHAT IS NEW:
        //  - THE CRYSTAL IS CUT AS A GEM. Its widest two courses are a white GIRDLE, the courses over it a CROWN of eight
        //    facets and the courses under it a PAVILION of eight, cyan and magenta by turns, the pavilion's turned a facet
        //    from the crown's, and the solid point white. Eight facets because the lattice is four-fold and a facet of the
        //    diamond is a quadrant: each is cut in two at its middle. The girdle keeps the crown's and the pavilion's like
        //    colours apart, and a shot that takes it drops the pavilion and the point: the gem's one big release.
        //  - FOUR SMALL CRYSTALS hang at the field's corners, where the diamond leaves the most air: a white thread from the
        //    glass and the lattice's octahedron of three balls an edge (1, 4, 9, 4, 1), cyan above, a waist of eight glass
        //    round its middle ball, magenta below: Coronet's crystal in the gem's own colours, a cluster of one kind of
        //    thing. Two hang long and two short, by diagonal. The glass is the chapter's: the player has met it in the
        //    Aurora, and a landing beside a waist colours it.
        //    ⚠ They cannot wear the star's yellow and orange, which would give the sealed colours somewhere to go: the
        //    chapter's gate refuses a payoff colour anywhere in the body (LevelGates.RevealFaults, "NOT A REVEAL").
        //  - The palette is five colours: cyan and magenta (the cavern's own crystals), white (its calcite), yellow and
        //    orange (the star). Silver, the shipped point's, is gone: it reads as dull grey in the dark.
        private const byte BRILLIANT_GRID = 19;

        //How far the shipped crystal stands in on the wider field: SparkPart is asked at (x - SHIFT, z - SHIFT)
        private const int BRILLIANT_SHIFT = 2;

        //The gem's courses: the girdle is the diamond's two widest, the point SparkPart's solid tip
        private const int BRILLIANT_GIRDLE_LOW = 5;
        private const int BRILLIANT_GIRDLE_HIGH = 6;

        //The small crystals, by the plan cell their thread hangs from, and how many courses of thread above the octahedron.
        //A crystal's top course has to be a shifted one (an odd level: the field's offset is 6 and the top course 11), so
        //the thread is two or four courses long.
        private static readonly (int X, int Z, int Thread)[] BRILLIANT_PENDANTS =
            { (3, 3, 4), (15, 15, 4), (15, 3, 2), (3, 15, 2) };

        /// <summary>
        /// <b>Brilliant</b>, level 45, in Spark's place (#1278): Spark's crystal and its star kept cell for cell
        /// (<see cref="SparkPart"/>), cut as a gem, among four small crystals.
        /// </summary>
        private static Design Brilliant() => new()
        {
            File = "Brilliant.json",
            Name = "Brilliant",
            Grid = BRILLIANT_GRID,
            Depth = SPARK_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            //The play probe clears it in 25 (19 to 34), and a budget is the probe's median and three (#1278), the glass
            //stepping five times over it; 42 and 8 were Spark's
            Shots = 28,
            CeilingStep = 6,
            Payoff = (x, z, r, ang, i, depth) => BrilliantPart(x, z, i) is 2 or 3,   //the star and its threads, as Spark's
            OccupiedBlock = (x, z, i, depth) => BrilliantPart(x, z, i) != 0,
            BlockColour = BrilliantColour,
            BlockKind = (x, z, i, depth) => BrilliantPart(x, z, i) == 6 ? BallKind.Transparent : BallKind.Normal,
        };

        /// <summary>
        /// 0 air, 1 the gem's shell, 2 the star, 3 a thread of the star (SparkPart's own), 4 a small crystal's thread, 5 its
        /// upper half, 6 its waist of glass, 7 its lower half.
        /// </summary>
        private static int BrilliantPart(int x, int z, int i)
        {
            int core = SparkPart(x - BRILLIANT_SHIFT, z - BRILLIANT_SHIFT, i);
            if (core == 1 && TouchesTheStar(x, z, i)) return 0;
            if (core != 0) return core;

            int k = SPARK_DEPTH - 1 - i;   //courses down from the glass; k even is a shifted course

            foreach ((int px, int pz, int thread) in BRILLIANT_PENDANTS)
            {
                bool axis = x == px && z == pz;
                bool four = x >= px && x <= px + 1 && z >= pz && z <= pz + 1;
                bool nine = Math.Abs(x - px) <= 1 && Math.Abs(z - pz) <= 1;

                if (k < thread)
                {
                    if (axis) return 4;
                    continue;
                }

                int part = (k - thread) switch
                {
                    0 => axis ? 5 : 0,
                    1 => four ? 5 : 0,
                    2 => axis ? 5 : nine ? 6 : 0,
                    3 => four ? 7 : 0,
                    4 => axis ? 7 : 0,
                    _ => 0,
                };
                if (part != 0) return part;
            }

            return 0;
        }

        /// <summary>
        /// Whether a cell has a lattice neighbour on the star or its threads. ⚠ SparkPart measures its daylight in index
        /// units, where a neighbour on the next level is up to a cell off in both x and z, so its shell touched the star at
        /// the arms, the spike and the girdle: with the crown shot away, the girdle and the pavilion hung on the star's two
        /// one-ball threads. The gem leaves such a cell empty, inside the shell, so the star is still sealed.
        /// </summary>
        private static bool TouchesTheStar(int x, int z, int i)
        {
            bool Star(int cx, int cz, int ci) =>
                ci >= 0 && ci < SPARK_DEPTH && SparkPart(cx - BRILLIANT_SHIFT, cz - BRILLIANT_SHIFT, ci) >= 2;

            if (Star(x - 1, z, i) || Star(x + 1, z, i) || Star(x, z - 1, i) || Star(x, z + 1, i)) return true;

            //The field's offset is even, so a course's parity is its level's: an odd level stands half a cell on, and
            //its neighbours on the levels either side are the cell and the one on in x and z; an even level's the cell
            //and the one before
            int lo = i % 2 != 0 ? 0 : -1;
            for (int dx = lo; dx <= lo + 1; dx++)
                for (int dz = lo; dz <= lo + 1; dz++)
                    if (Star(x + dx, z + dz, i - 1) || Star(x + dx, z + dz, i + 1)) return true;

            return false;
        }

        private static BallType BrilliantColour(int x, int z, int i)
        {
            switch (BrilliantPart(x, z, i))
            {
                case 2: return BallType.Type7;          //yellow: the star
                case 3: return BallType.Type9;          //orange: the star's threads
                case 4: return BallType.Type4;          //white: a small crystal's thread
                case 5: return BallType.Type5;          //cyan: its upper half
                case 7: return BallType.Type6;          //magenta: its lower half
                case 6: return BallType.Type5;          //glass: unread
            }

            //The gem: the point and the girdle white, the facets cyan and magenta by turns
            if (i <= SPARK_SOLID_TO || (i >= BRILLIANT_GIRDLE_LOW && i <= BRILLIANT_GIRDLE_HIGH)) return BallType.Type4;

            float dx = x - BRILLIANT_SHIFT - SPARK_AXIS;
            float dz = z - BRILLIANT_SHIFT - SPARK_AXIS;
            int facet = SectorIndex(MathF.Atan2(dz, dx), 0.01f, 8);
            bool crown = i > BRILLIANT_GIRDLE_HIGH;

            return (facet % 2 == 0) == crown ? BallType.Type5 : BallType.Type6;   //cyan, magenta
        }

        //THE SHIPPED SPARK'S CRYSTAL AND STAR, which Brilliant keeps cell for cell (SparkPart): a taxicab diamond
        //hollow two cells thick, its top four courses a chimney the star's two threads climb to the glass, and the star a
        //plus sign in three dimensions (a 2x2x2 core, four two-ball arms on one level and a spike under it).

        //THE CRYSTAL'S OWN FIGURES. Twelve courses in the block's eighteen-level field: the offset is 6 and
        //even, which is what keeps every course's parity where it was drawn.
        private const byte SPARK_GRID = 15;
        private const byte SPARK_DEPTH = 12;

        //The taxicab profile: WIDE at the middle course, drawing in TAPER a course either way, and the
        //shell SHELL cells thick. MIDDLE is between courses 5 and 6, so the crystal is a true mirror.
        private const float SPARK_WIDE = 6.4f;
        private const float SPARK_TAPER = 0.8f;
        private const float SPARK_MIDDLE = 5.5f;
        private const float SPARK_SHELL = 2f;

        //The chimney: the top SPARK_CHIMNEY_FROM courses are clamped to this half-width instead of tapering,
        //which is what leaves a shaft for the star's threads. Its inner face is therefore at 2.0 and the
        //threads run at a taxicab radius of 1, a clear cell inside it - the judged spec's first check, and
        //the reason the clamp is not simply the taper continued.
        private const float SPARK_CHIMNEY = 4f;
        private const int SPARK_CHIMNEY_FROM = 8;

        //Where the shell stops being hollow: the bottom two courses are solid, so the crystal has a point
        //rather than a hole in its underside.
        private const int SPARK_SOLID_TO = 1;

        //How far the star reaches from the axis. Against the chimney's 2.0 inner face and the taper's
        //narrowest 3.6, that is a whole cell of daylight at every course the star occupies.
        private const float SPARK_STAR_REACH = 3f;

        /// <summary>
        /// The crystal's taxicab half-width at a course: <see cref="SPARK_WIDE"/> less
        /// <see cref="SPARK_TAPER"/> for every course away from the middle, clamped to
        /// <see cref="SPARK_CHIMNEY"/> over the top four so the threads have a shaft to climb.
        /// </summary>
        private static float SparkWidth(int i) =>
            i >= SPARK_CHIMNEY_FROM
                ? SPARK_CHIMNEY
                : SPARK_WIDE - SPARK_TAPER * MathF.Abs(i - SPARK_MIDDLE);

        /// <summary>
        /// What a cell is: 0 nothing, 1 the crystal shell, 2 the star, 3 a thread. Written as one function
        /// because the star has to be tested first - it lives inside the shell's own hollow, and a cell
        /// that is both is the star.
        /// </summary>
        private static int SparkPart(int x, int z, int i)
        {
            float dx = x - SPARK_AXIS;
            float dz = z - SPARK_AXIS;
            float m = MathF.Abs(dx) + MathF.Abs(dz);

            //THE STAR, and its threads. A plus sign in three dimensions: the core is the 2x2 pair of
            //columns nearest the axis over two courses, the arms reach two cells out from it on one course,
            //and the spike hangs under it. The threads are two single columns climbing the chimney to the
            //glass, which is the whole load path - the star hangs off them and off nothing else.
            if (i >= SPARK_THREAD_FROM && (SparkThread(x, z, 0) || SparkThread(x, z, 1))) return 3;

            if (i >= SPARK_CORE_LOW && i <= SPARK_CORE_HIGH && m <= SPARK_CORE_REACH) return 2;
            if (i == SPARK_ARM_LEVEL && m <= SPARK_STAR_REACH) return 2;
            if (i >= SPARK_SPIKE_LOW && i < SPARK_CORE_LOW && m <= SPARK_CORE_REACH) return 2;

            //THE SHELL. Solid over the bottom courses so the crystal has a tip, two cells thick above them.
            float width = SparkWidth(i);
            if (m > width) return 0;

            return i <= SPARK_SOLID_TO || m > width - SPARK_SHELL ? 1 : 0;
        }

        //The axis the crystal is cut about, in the same real units the lattice shifts odd levels by - the
        //centre of the field's top level, One's own arithmetic.
        private const float SPARK_AXIS = (SPARK_GRID - 1) * 0.5f + 0.5f;

        //THE STAR'S COURSES. The core is two courses of a 2x2 column pair, the arms reach out on the upper
        //of them, and the spike hangs two courses under it - fused to the core rather than free, which is
        //the judged spec's second check and the reason SPARK_SPIKE_LOW is not lower.
        private const int SPARK_CORE_LOW = 5;
        private const int SPARK_CORE_HIGH = 6;
        private const int SPARK_ARM_LEVEL = 6;
        private const int SPARK_SPIKE_LOW = 3;
        private const float SPARK_CORE_REACH = 1f;

        //Where the threads start, which is the course above the star's arms: they climb from there to the
        //glass through the chimney.
        private const int SPARK_THREAD_FROM = 7;

        /// <summary>
        /// Whether a cell is one of the star's two threads - the columns either side of the axis, a taxicab
        /// unit out, which is a whole cell inside the chimney's 2.0 face at every course they climb.
        /// </summary>
        private static bool SparkThread(int x, int z, int which)
        {
            float dx = x - SPARK_AXIS;
            float dz = z - SPARK_AXIS;

            return which == 0
                ? MathF.Abs(dx + 0.5f) < 0.01f && MathF.Abs(dz + 0.5f) < 0.01f
                : MathF.Abs(dx - 0.5f) < 0.01f && MathF.Abs(dz - 0.5f) < 0.01f;
        }

        //DRUSE, IN GROTTO'S PLACE SINCE 2026-12-19 (#1278): the owner played its third round and promoted it: good and fun,
        //it shows the physics well, the sides wave as the glass comes down and as they are shot; for the first half of the
        //chapter.
        //GROTTO AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-17): 628 balls, 22 groups, five colours, cleared in 25
        //shots (22 to 36) of 52, and 15 % of the rounds with nowhere to send the ball. A crate of one-cell walls round a
        //cave, its roof a cap of three-cell squares on the glass, nine stalactites hanging from it.
        //THE SECOND ROUND (2026-12-17), Grotto's crate in twenty stripes two cells wide glazed with windows round its cave of
        //stalactites (628 balls, 28 groups), was the owner's "Upravit" (2026-12-18): no physics. Bulb and Frond, of the same
        //staves, were "boring": vertical stripes shot until they fall, no tension, nothing swinging.
        //WHAT IS NEW:
        //  - A GEODE: a ball of stone cut flat by the glass, its lid (DRUSE_LID) solid on the glass in squares of two colours.
        //  - ITS SHELL IN SIX PETALS, one ball thick and parted by slits (DRUSE_SLIT) through which the crystals glint,
        //    each petal in four bands across it, three colours by turns: patches, not staves.
        //  - A KEYSTONE at the bottom (DRUSE_KEYSTONE), where the petals meet and hold one another closed.
        //  - CRYSTALS INSIDE, cyan and magenta, each a bead on a one-ball thread from the lid.
        //THE IDEA: a geode cracked open. While the keystone holds, the petals are a closed shell. Shot away, it lets every
        //petal hang from the lid by its own weight: they fall open and down towards the net, and sway, and what was a ball
        //is a flower of hanging petals the glass brings down. Shoot the keystone early for the crystals, or late, once the
        //petals are thinned.
        //MEASURED (LevelGen, 16 deals, 2026-12-18, in Grotto's entry at 41 shots and the glass every 8): 781 balls, 37 groups,
        //seven colours; all 16 cleared in 28 (24 to 32), the line crossed by 2.7 and won back, 0.4 close calls a deal. Sag 0
        //of 5; the widest socket at rest 0.049 of a ball open, where a petal meets the lid. Freed of the keystone, the
        //petals hang from the lid as a flower of tongues.
        //AT THE RULE'S BUDGET (31 shots and the glass every 6, 2026-12-20; the owner cleared it in 19, 21 and 22 of the 41):
        //15 of 16 cleared in 28 (25 to 31), one out of shots, the line crossed by 2.8 and won back, 0.3 close calls a deal.
        //Sag 0 of 5, the dearest order spending all 31.
        //  ⚠ A PETAL ONE BALL THICK FALLS APART ON THE LATTICE: a shell 0.95 thick on a ball of 5.5 in eight petals was
        //    groups of two to seven balls; the slits took half the round. Six petals on a ball of 6.5, 1.25 thick, hold.
        //  ⚠ LONG PETALS ON A SHALLOW LID HANG OPEN: with the lid 1.5 deep, each petal hung on two or three cells of its rim,
        //    the widest socket stood 0.073 open at rest, and a keystone shot after 11 shots left the petals over the line
        //    (sag 1 of 5, one of 16 deals lost there). A lid 2.5 deep shortens the petals and widens their rim.

        private const byte DRUSE_GRID = 17;
        private const byte DRUSE_DEPTH = 17;
        private const byte DRUSE_FIELD = 25;

        //The ball: its radius and the depth (world units) of its centre under the glass, which cuts it flat
        private const float DRUSE_RADIUS = 6.5f;
        private const float DRUSE_CENTRE = 5.0f;

        //The lid: the solid top of the ball down to this depth, and its squares
        private const float DRUSE_LID = 2.5f;
        private const int DRUSE_LID_SQUARE = 3;

        //The shell: how thick, how many petals, and the slits' width between them (world units)
        private const float DRUSE_SHELL = 1.25f;
        private const int DRUSE_PETALS = 6;
        private const float DRUSE_SLIT = 1.5f;

        //The keystone: the shell's bottom beyond this angle from the top (degrees), thicker than the petals
        private const float DRUSE_KEYSTONE = 150f;
        private const float DRUSE_KEYSTONE_SHELL = 1.6f;

        //The petals' bands, as angles from the top (degrees): each petal's shell between one and the next is one band
        private static readonly float[] DRUSE_BANDS = { 80f, 105f, 128f };

        //The crystals: a thread from the lid at each of these places (world offsets, a quarter cell off the lattice so the
        //thread is one ball a course), down to DRUSE_CRYSTAL_END, where a bead of DRUSE_BEAD hangs
        private static readonly (float X, float Z)[] DRUSE_CRYSTALS =
        {
            (0.25f, 0.25f), (3.25f, 0.25f), (-2.75f, 0.25f), (0.25f, 3.25f), (0.25f, -2.75f),
        };
        private const float DRUSE_CRYSTAL_END = 7.4f;
        private const float DRUSE_BEAD = 0.95f;

        private static readonly BallType[] DRUSE_PETAL = { BallType.Type1, BallType.Type7, BallType.Type4 };   //red, yellow, white
        //Brown and silver, never black and silver: the cavern's gems merge those two (ChapterPaletteTests), which the
        //prototype hung until its promotion
        private static readonly BallType[] DRUSE_LID_COLOURS = { BallType.Type10, BallType.Type11 };        //brown, silver
        private static readonly BallType[] DRUSE_CRYSTAL = { BallType.Type5, BallType.Type6 };              //cyan, magenta

        /// <summary>
        /// <b>Druse</b> (level 44, in Grotto's place since 2026-12-19, #1278): a geode, a ball of stone cut flat by the glass,
        /// whose shell is six petals parted by slits, closed at the bottom by a keystone, with crystals hanging inside from its
        /// lid. Shoot the keystone and the petals fall open towards the net.
        /// </summary>
        private static Design Druse() => new()
        {
            File = "Druse.json",
            Name = "Druse",
            Grid = DRUSE_GRID,
            Depth = DRUSE_DEPTH,
            FieldLevels = DRUSE_FIELD,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            //The play probe's median of 28 and three, the glass every budget over five (the rule of 2026-12-06), since
            //2026-12-20. The owner played and promoted it in Grotto's entry, at 41 and the glass every 8, and cleared it in 19,
            //21 and 22 shots
            Shots = 31,
            CeilingStep = 6,
            OccupiedBlock = (x, z, i, depth) => DrusePart(x, z, i, out _) != 0,
            BlockColour = DruseColour,
        };

        /// <summary>
        /// What a cell is: 0 nothing, 1 the lid, 2 a petal, 3 the keystone, 4 a crystal. A petal's index and band come out
        /// in <paramref name="which"/> (petal * 10 + band), a crystal's index likewise.
        /// </summary>
        private static int DrusePart(int x, int z, int i, out int which)
        {
            which = 0;
            Centred(x, z, i, DRUSE_GRID, out float dx, out float dz);
            float d = BelowGlass(i, DRUSE_DEPTH);
            float dy = d - DRUSE_CENTRE;
            float rho = MathF.Sqrt(dx * dx + dz * dz + dy * dy);

            for (int k = 0; k < DRUSE_CRYSTALS.Length; k++)
            {
                (float cx, float cz) = DRUSE_CRYSTALS[k];
                float ex = dx - cx, ez = dz - cz, ey = d - DRUSE_CRYSTAL_END;
                which = k;
                if (ex * ex + ez * ez + ey * ey <= DRUSE_BEAD * DRUSE_BEAD) return 4;
                if (ex * ex + ez * ez <= 0.4f * 0.4f && d > DRUSE_LID && d <= DRUSE_CRYSTAL_END) return 4;
            }
            which = 0;

            if (rho > DRUSE_RADIUS) return 0;
            if (d <= DRUSE_LID) return 1;

            float theta = MathF.Acos(Math.Clamp(-dy / MathF.Max(rho, 1e-4f), -1f, 1f)) * 180f / MathF.PI;
            if (theta >= DRUSE_KEYSTONE) return rho >= DRUSE_RADIUS - DRUSE_KEYSTONE_SHELL ? 3 : 0;
            if (rho < DRUSE_RADIUS - DRUSE_SHELL) return 0;

            //Which petal, and whether the cell lies in a slit between two
            float phi = MathF.Atan2(dz, dx);
            float slice = MathF.Tau / DRUSE_PETALS;
            float turned = (phi + MathF.PI) / slice;
            int petal = ((int)MathF.Floor(turned) % DRUSE_PETALS + DRUSE_PETALS) % DRUSE_PETALS;
            float fromSeam = MathF.Min(turned - MathF.Floor(turned), MathF.Ceiling(turned) - turned) * slice;
            float across = MathF.Sqrt(dx * dx + dz * dz) * MathF.Sin(MathF.Min(fromSeam, MathF.PI / 2f));
            if (across < DRUSE_SLIT * HALF) return 0;

            int band = 0;
            while (band < DRUSE_BANDS.Length && theta > DRUSE_BANDS[band]) band++;
            which = petal * 10 + band;
            return 2;
        }

        private static BallType DruseColour(int x, int z, int i)
        {
            switch (DrusePart(x, z, i, out int which))
            {
                case 1:
                    return DRUSE_LID_COLOURS[(x / DRUSE_LID_SQUARE + z / DRUSE_LID_SQUARE) % 2];
                case 2:
                    return DRUSE_PETAL[(which / 10 + which % 10) % DRUSE_PETAL.Length];
                case 3:
                    return DRUSE_LID_COLOURS[1];
                case 4:
                    return DRUSE_CRYSTAL[which == 0 ? 1 : 0];   //the middle one magenta, the four round it cyan
                default:
                    return DRUSE_PETAL[0];
            }
        }

        //SCALES AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-14): 548 balls in 7 groups and five colours, cleared in 8
        //shots (5 to 13, a lottery), 12 % of the rounds with nowhere to send the ball. Its tube is four facets in two
        //colours, so four shots open it, and the balance's three colours are dealt from the first round with nowhere to go.
        //WHAT IS KEPT: the tube's shape and the balance in it, cell for cell (ScalesPart, two cells further in on a wider
        //field): the post from the glass, the beam, the heavy arm hanging low and the light one high, so a shot on the beam
        //still drops both arms.
        //WHAT IS NEW:
        //  - THE TUBE IS WOUND WITH STRIPES: eight, magenta and green by turns, each turning an eighth of the way round as
        //    it climbs the tube's twelve courses, so a stripe is one long slanted band a player can follow round the tube.
        //  - EIGHT WINDOWS OF GLASS are cut into it, one cell wide, on the axes and on the diagonals, over the six courses
        //    the balance hangs at. A window is a door any colour opens: whatever lands on it colours its glass and falls
        //    with it, so the balance's yellow and cyan have somewhere to go from the first round, and the hole looks
        //    straight at the balance. The pair on the x axis looks along the beam at an arm end on, the pair on z across
        //    it.
        //  - FOUR PLUMB LINES hang round it on the diagonals, long and short by turns: a magenta thread from the glass and
        //    a green bob of three under it. A shot on a thread drops its bob. They touch nothing (a line stands two cells
        //    off a diagonal window in both x and z, past the lattice's reach of one), so they swing, and each hangs in
        //    front of a window. The axes are left clear in front of their windows.
        //  - The palette is four colours: magenta and green outside, the balance's yellow and cyan inside, disjoint as the
        //    chapter's gate asks (LevelGates.RevealFaults). Both arms are cyan: they touch only the beam, so they are still
        //    two groups.
        //THE OWNER (2026-12-17, the first draft at 31 shots): a first ball in yellow had nowhere to go and had to be thrown
        //away; the level was dull and too white, and some games ended in shooting the last white clusters without a
        //thought. That draft had no windows, white stripes and eight lines with white threads.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 576 balls, 19 groups, 72 of them glass. At 26 shots and the glass every
        //5 (the probe's median and three; the budget over five): all 16 cleared in 23 (19 to 26), 1 % of the rounds with
        //nowhere to go and none of them yellow or cyan (the first draft: 8 %, 28 of 33 such rounds yellow or cyan), 0.9
        //rounds a deal rescued at the line, the swing after a shot up to 6.5. Sag 0 of 5.
        //  ⚠ Four windows three cells wide on the axes alone did not do it: the outer colours spent them early, being the
        //    largest releases in reach, and the white threads then had nowhere to go in 31 rounds of 16 deals. Glass
        //    panes between thin ribs all round the tube put glass on the glass course, where a pane with nothing beside it
        //    stays. The balance hung three or four courses lower stood within a shot's reach at the start (not a reveal).
        private const byte PLUMB_GRID = 19;

        //How far the shipped tube stands in on the wider field: ScalesPart is asked at (x - SHIFT, z - SHIFT)
        private const int PLUMB_SHIFT = 2;

        //The tube's stripes: how many round it, and how far one turns a course (in turns: an eighth over the tube's twelve)
        private const int PLUMB_STRIPES = 8;
        private const float PLUMB_TWIST = 1f / (PLUMB_STRIPES * (SCALES_DEPTH - 1));

        //The windows: the courses they span, from the heavy pan's foot (4) to the beam (9), ScalesPart's own, so a window
        //looks straight at the balance
        private const int PLUMB_WINDOW_LOW = 4;
        private const int PLUMB_WINDOW_HIGH = 9;

        //The plumb lines, by the plan cell each hangs from and how many courses of thread above its bob: on the
        //diagonals, long and short by turns
        private static readonly (int X, int Z, int Thread)[] PLUMB_LINES =
        {
            (4, 4, 5), (14, 4, 3), (14, 14, 5), (4, 14, 3),
        };

        //A bob's length in courses
        private const int PLUMB_BOB = 3;

        /// <summary>
        /// <b>Plumb</b>, level 46, in Scales' place (#1278; the owner promoted its second round, with the windows and no white,
        /// without a note, 2026-12-17): Scales' balance kept cell for cell inside its tube, the tube wound with stripes and
        /// glazed with eight narrow windows, and four plumb lines round it.
        /// </summary>
        private static Design Plumb() => new()
        {
            File = "Plumb.json",
            Name = "Plumb",
            Grid = PLUMB_GRID,
            Depth = SCALES_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            Shots = 26,
            CeilingStep = 5,
            Payoff = (x, z, r, ang, i, depth) => PlumbPart(x, z, i) is >= 2 and <= 4,   //the beam, the post and the arms
            OccupiedBlock = (x, z, i, depth) => PlumbPart(x, z, i) != 0,
            BlockColour = PlumbColour,
            BlockKind = (x, z, i, depth) => PlumbPart(x, z, i) == 7 ? BallKind.Transparent : BallKind.Normal,
        };

        /// <summary>
        /// 0 air, 1 the tube, 2 the beam and its post, 3 the heavy arm, 4 the light one (ScalesPart's own), 5 a plumb
        /// line's thread, 6 its bob, 7 a window.
        /// </summary>
        private static int PlumbPart(int x, int z, int i)
        {
            int core = ScalesPart(x - PLUMB_SHIFT, z - PLUMB_SHIFT, i);
            if (core == 1 && i >= PLUMB_WINDOW_LOW && i <= PLUMB_WINDOW_HIGH)
            {
                //A window is the tube's cells on an axis (dx or dz zero) or on a diagonal (|dx| = |dz|)
                int dx = Math.Abs(x - PLUMB_SHIFT - SCALES_AXIS);
                int dz = Math.Abs(z - PLUMB_SHIFT - SCALES_AXIS);
                if (dx == 0 || dz == 0 || dx == dz) return 7;
            }
            if (core != 0) return core;

            int k = SCALES_DEPTH - 1 - i;   //courses down from the glass

            foreach ((int lx, int lz, int thread) in PLUMB_LINES)
            {
                if (x != lx || z != lz) continue;
                if (k < thread) return 5;
                if (k < thread + PLUMB_BOB) return 6;
            }

            return 0;
        }

        private static BallType PlumbColour(int x, int z, int i)
        {
            switch (PlumbPart(x, z, i))
            {
                case 2: return BallType.Type7;    //yellow, the beam and post: Scales' own
                case 3: return BallType.Type5;    //cyan, the heavy arm
                case 4: return BallType.Type5;    //cyan, the light arm: the two arms touch only the beam, so they are two groups
                case 5: return BallType.Type6;    //magenta, a plumb line's thread
                case 6: return BallType.Type2;    //green, its bob
            }

            float dx = x - PLUMB_SHIFT - SCALES_AXIS;
            float dz = z - PLUMB_SHIFT - SCALES_AXIS;
            int stripe = SectorIndex(MathF.Atan2(dz, dx), PLUMB_TWIST * i, PLUMB_STRIPES);

            return stripe % 2 == 0 ? BallType.Type6 : BallType.Type2;   //magenta / green stripes (a window's type is never read)
        }

        //THE SCALE'S OWN FIGURES (Plumb keeps the balance and its tube, cell for cell). Twelve courses in the eighteen-level field: offset 6, even.
        private const byte SCALES_GRID = 15;
        private const byte SCALES_DEPTH = 12;

        //The tube's taxicab band, and the axis it is cut about. The inner face at 4 is what the weights are
        //kept clear of - see the design's own gate note about the pinch on the axes.
        private const float SCALES_INNER = 4f;
        private const float SCALES_OUTER = 6f;
        private const int SCALES_AXIS = 7;

        //THE SCALE ITSELF, course by course: the post hangs from the glass, the beam crosses under it, and
        //the two arms hang from the beam's ends at different lengths - which is what makes it a scale
        //caught mid-tip rather than a level one.
        private const int SCALES_POST_LOW = 10;
        private const int SCALES_BEAM_LEVEL = 9;
        private const int SCALES_BEAM_HALF = 2;
        private const int SCALES_LEFT_ARM = 5;
        private const int SCALES_RIGHT_ARM = 9;

        /// <summary>
        /// What a cell is: 0 nothing, 1 the tube, 2 the beam and its post, 3 the heavy arm, 4 the light
        /// one. The scale is tested first, living inside the tube's own hollow.
        /// </summary>
        private static int ScalesPart(int x, int z, int i)
        {
            if (z == SCALES_AXIS)
            {
                //The post: a single column from the glass down to the beam.
                if (x == SCALES_AXIS && i >= SCALES_POST_LOW) return 2;

                //The beam: one course, crossing under the post.
                if (i == SCALES_BEAM_LEVEL
                    && x >= SCALES_AXIS - SCALES_BEAM_HALF && x <= SCALES_AXIS + SCALES_BEAM_HALF) return 2;

                //The heavy arm - a longer thread and a pan two courses lower than its opposite. THE PANS
                //HANG INWARD from their threads and not outward, which is measured rather than drawn: a
                //taxicab tube pinches exactly on the axes, where this scale lies, and a pan reaching out to
                //m = 3 gains a wall neighbour through the (-1, -1) parity diagonal - m jumps by two across
                //one diagonal step, so a cell three out touches a wall five out. The arms were then hanging
                //off the CRYSTAL rather than off the beam, and cutting the beam orphaned nothing: the level
                //said "cut a pan loose and the beam springs" and did not do it. Tucked inward nothing of
                //the scale passes m = 2, whose diagonal reach is m = 4, a clear cell inside the wall.
                if (x == SCALES_LEFT_ARM && i >= 6 && i <= 8) return 3;
                if ((x == SCALES_LEFT_ARM || x == SCALES_LEFT_ARM + 1) && i >= 4 && i <= 5) return 3;

                //The light arm.
                if (x == SCALES_RIGHT_ARM && i >= 7 && i <= 8) return 4;
                if ((x == SCALES_RIGHT_ARM - 1 || x == SCALES_RIGHT_ARM) && i >= 5 && i <= 6) return 4;
            }

            float dx = x - SCALES_AXIS;
            float dz = z - SCALES_AXIS;
            float m = MathF.Abs(dx) + MathF.Abs(dz);

            return m > SCALES_INNER && m <= SCALES_OUTER ? 1 : 0;
        }

        //BRIG, IN SHIP'S PLACE SINCE 2026-12-18 (#1278): the owner played it and promoted it: a nice, easier level, the
        //strands of balls nice to watch as they wave once their neighbours are shot away; not very demanding, for the first
        //third of the chapter.
        //SHIP AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-14): 523 balls in 22 groups and five colours, cleared in 25
        //shots (22 to 37) of 54, 12 % of the rounds with nowhere to send the ball. Its tank was sixteen two-cell stripes in
        //two colours, and the ship's red sail and white rigging were dealt from the first round with no way in.
        //WHAT IS KEPT: the tank (an oblong one cell thick, open at the top and the bottom, ShipPart) and the ship at anchor
        //in it, cell for cell and in its own colours: the brown hull, the red sail and the white rigging that carries it.
        //WHAT IS NEW:
        //  - ONE-CELL STRIPES in four colours (cyan, yellow, green, magenta) where Ship had two-cell ones in two, so the tank
        //    is thirty-two stripes, each a column from the glass (to the bottom, or to the window under it), and the level 38
        //    groups. Four colours by turns keep apart the stripes two apart that meet across a corner.
        //  - EIGHT WINDOWS OF GLASS from the tank's bottom course up to course 5, a little into the sail's foot (the deck is
        //    course 2): three on each broad side, one facing each stay and the mast, and one in the middle of each end. A
        //    window is the door any colour opens, and the column above it still hangs from the glass.
        //  ⚠ WINDOWS IN THE MIDDLE OF A ONE-CELL STRIPE cut it in two, and the stub under them hangs on its neighbours: at
        //    courses 4 to 8 the level was 46 groups and 51 shots, 8 of 16 deals out of shots and one lost at the line.
        //  ⚠ TWO-CELL STRIPES in four colours took nowhere to 0 % but left the level 22 groups and 27 shots.
        //MEASURED (LevelGen, 16 deals, 2026-12-17): 523 balls (48 of them glass), 38 groups, seven colours. At 54 shots and
        //the glass every 10, all 16 cleared in 43 (40 to 53), nowhere 2 %. At 46 (the probe's median 43 and three) and every
        //10: 14 of 16 cleared in 43 (40 to 46), two out of shots, none lost at the line, nowhere 1 %. At every 9 (a fifth of
        //the budget), 2 of 16 were lost at the line and 3 ran out. It runs near the line: in play the lowest ball went 2.7
        //under it and was regained within the rescue window (Ship's own 1.1). The unshot sag test, whose Bepu is threaded and
        //varies, came from 3.0 clear to 1.75 under it over 18 runs, and one run sagged one order of five.
        //The stripes: their width round the tank's perimeter, and their colours by turns
        private const int BRIG_STRIPE = 1;
        private static readonly BallType[] BRIG_WALL = { BallType.Type5, BallType.Type7, BallType.Type2, BallType.Type6 };   //cyan, yellow, green, magenta

        //The windows: where round the perimeter, and between which courses
        private static readonly int[] BRIG_WINDOW_AT = { 2, 5, 8, 13, 18, 21, 24, 29 };
        private const int BRIG_WINDOW_LOW = 0;
        private const int BRIG_WINDOW_HIGH = 5;

        /// <summary>
        /// <b>Brig</b>, level 42, in Ship's place (#1278): a ship in a bottle, the little red-sailed ship riding at anchor in an
        /// oblong glass tank, the tank in one-cell stripes of four colours with glass windows.
        /// <para>
        /// The tank is an oblong rather than a square, eleven cells by seven, which is what makes the ship read broadside on
        /// from where the gun starts. Its walls are one cell thick and it is open at the top and the bottom, so the reveal is
        /// the walls coming away rather than a lid. <b>The ship is drawn the way a child draws one</b>: a keel, a deck tapered
        /// at bow and stern, a mast running the whole height to the glass, two stays either side of it, and a square sail. The
        /// mast and the stays hold the whole thing up, so the rigging is its own colour and releasing it drops the ship
        /// entire. Disjoint palettes: four stripe colours outside against brown, red and white inside.
        /// </para>
        /// </summary>
        private static Design Brig() => new()
        {
            File = "Brig.json",
            Name = "Brig",
            Grid = SHIP_GRID,
            Depth = SHIP_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            //The probe's median 43 and three. The glass every 10, not a fifth of the budget: at every 9 Brig lost 2 of 16
            //deals at the line, at every 10 none
            Shots = 46,
            CeilingStep = 10,
            Payoff = (x, z, r, ang, i, depth) => ShipPart(x, z, i, depth) >= 2,   //the hull, the sail and the rigging
            //The tank is open below, so the keel and the deck's ends are in sight - and in reach of a shot - from the start
            PayoffInSight = true,
            OccupiedBlock = (x, z, i, depth) => ShipPart(x, z, i, depth) != 0,
            BlockKind = (x, z, i, depth) => BrigWindow(x, z, i) ? BallKind.Transparent : BallKind.Normal,
            BlockColour = BrigColour,
        };

        /// <summary>Whether a tank cell is glass: at a window's place round the perimeter, between the window courses, and
        /// touching nothing of the ship.</summary>
        private static bool BrigWindow(int x, int z, int i)
        {
            if (ShipPart(x, z, i, SHIP_DEPTH) != 1 || i < BRIG_WINDOW_LOW || i > BRIG_WINDOW_HIGH) return false;
            if (Array.IndexOf(BRIG_WINDOW_AT, ShipPerimeter(x, z)) < 0) return false;
            return !AnyNeighbour(x, z, i, (nx, nz, ni) => ShipPart(nx, nz, ni, SHIP_DEPTH) >= 2);
        }

        /// <summary>The ship in its own colours (<see cref="ShipColour"/>), the tank by its stripe.</summary>
        private static BallType BrigColour(int x, int z, int i) => ShipPart(x, z, i, SHIP_DEPTH) == 1
            ? Band(ShipPerimeter(x, z) / BRIG_STRIPE, BRIG_WALL)
            : ShipColour(x, z, i, SHIP_DEPTH);

        //THE SHIP'S OWN FIGURES. Fourteen courses in the eighteen-level field: offset 4, even.
        private const byte SHIP_GRID = 15;
        private const byte SHIP_DEPTH = 14;

        //The tank: an oblong perimeter, wide in X and narrow in Z, so the ship inside it is seen broadside
        //from where the gun starts (+Z looking at the origin).
        private const int SHIP_X_LO = 2;
        private const int SHIP_X_HI = 12;
        private const int SHIP_Z_LO = 4;
        private const int SHIP_Z_HI = 10;

        //The hull's own courses and the mast's foot. The keel is one course, the deck the one above it, and
        //everything above that is rigging.
        private const int SHIP_KEEL_LEVEL = 1;
        private const int SHIP_DECK_LEVEL = 2;
        private const int SHIP_MAST_X = 7;
        private const int SHIP_HULL_Z = 7;
        private const int SHIP_STAY_LEFT = 4;
        private const int SHIP_STAY_RIGHT = 10;

        /// <summary>
        /// What a cell is: 0 nothing, 1 the tank, 2 the hull, 3 the sail, 4 the rigging. The ship is tested
        /// first, standing inside the tank's own hollow.
        /// </summary>
        private static int ShipPart(int x, int z, int i, int depth)
        {
            //THE HULL. A keel five cells long and a deck seven wide with its four corners cut, which is
            //what tapers the bow and the stern.
            if (z == SHIP_HULL_Z && i == SHIP_KEEL_LEVEL && x >= 5 && x <= 9) return 2;

            if (i == SHIP_DECK_LEVEL && x >= 4 && x <= 10 && z >= 6 && z <= 8)
            {
                bool corner = (x == 4 || x == 10) && (z == 6 || z == 8);
                if (!corner) return 2;
            }

            //THE RIGGING. The mast runs from the deck to the glass and the two stays flank it, their feet
            //reaching the deck's ends by the parity diagonal - the level's whole load path.
            if (i >= SHIP_DECK_LEVEL + 1 && i <= depth - 1 && z == SHIP_HULL_Z
                && (x == SHIP_MAST_X || x == SHIP_STAY_LEFT || x == SHIP_STAY_RIGHT)) return 4;

            //THE SAIL, hung either side of the mast and touching it at every course.
            if (z == SHIP_HULL_Z && i >= 4 && i <= 8 && (x == 5 || x == 6 || x == 8 || x == 9)) return 3;

            bool onPerimeter =
                (x == SHIP_X_LO || x == SHIP_X_HI) && z >= SHIP_Z_LO && z <= SHIP_Z_HI
                || (z == SHIP_Z_LO || z == SHIP_Z_HI) && x >= SHIP_X_LO && x <= SHIP_X_HI;

            return onPerimeter ? 1 : 0;
        }

        /// <summary>
        /// The ship in three colours of its own: the hull, the sail and the rigging are one group each, and it is the rigging
        /// that carries the ship. The tank is <see cref="BrigColour"/>'s.
        /// </summary>
        private static BallType ShipColour(int x, int z, int i, int depth) => ShipPart(x, z, i, depth) switch
        {
            2 => BallType.Type10,   //brown, the hull
            3 => BallType.Type1,    //red, the sail - it reads in the cavern where white would not
            _ => BallType.Type4,    //white, the rigging
        };

        /// <summary>How far round the tank's perimeter a wall cell sits, counted cell by cell along the walls (the shipped
        /// Grotto's rule for its square crate, level 46 until #1278, on an oblong), so a stripe turning a corner stays one
        /// stripe.</summary>
        private static int ShipPerimeter(int x, int z)
        {
            int wide = SHIP_X_HI - SHIP_X_LO;
            int deep = SHIP_Z_HI - SHIP_Z_LO;

            if (z == SHIP_Z_LO) return x - SHIP_X_LO;
            if (x == SHIP_X_HI) return wide + (z - SHIP_Z_LO);
            if (z == SHIP_Z_HI) return wide + deep + (SHIP_X_HI - x);

            return 2 * wide + deep + (SHIP_Z_HI - z);
        }

        //CASK, IN SPRING'S PLACE SINCE 2026-12-17 (#1278): the owner played it and promoted it.
        //SPRING AS IT SHIPPED (LevelGen --play, 16 deals, 2026-12-14): 982 balls in 10 groups and six colours, cleared in 11
        //shots (9 to 23, a lottery), 20 % of the rounds with nowhere to send the ball. Its barrel is six sectors in three
        //colours, so a few shots open it, and the weight and its two coils are three colours dealt from the first round with
        //nowhere to go.
        //WHAT IS KEPT: the barrel's shape and what hangs in it (Spring's figures, centred on a wider field): the weight
        //on two coils from the glass. ⚠ Spring winds them against each other and they cross once, and the crossing course
        //can only be one coil's: the first's took it and cut the second in two (its top 15 balls a group of their own), so
        //a shot on the first dropped the weight AND the second's lower half. Here they are wound the same way, half a turn
        //apart (CaskCore), and never touch: a coil cut leaves the weight swinging on the other.
        //WHAT IS NEW:
        //  - THE BARREL IS STAVED AND HOOPED: twelve staves, blue and green by turns, each running from the glass to the
        //    bottom rim (each one group), and three white hoops round the outer course. A stave is carried through each
        //    hoop by its inner cells, so a hoop shot away takes an arc off and drops nothing; the staves are what hold the
        //    barrel up, and opening it is a stave at a time. A hoop one course tall is a ring one cell thick, which the
        //    square lattice breaks wherever it runs diagonally (same-level neighbours touch only along x and z), so each
        //    hoop is four to eight white arcs: 20 of the level's groups, each a shot that takes part of a ring. ⚠ Two
        //    courses tall, a hoop is one group, but the staves then hang on their thin inner course alone over two
        //    courses, and an eaten barrel sagged under the line (sag 1 of 5, and 3 of 16 deals lost in play).
        //  - FOUR SMALL SPRINGS hang at the corners, Spring's own idea outside it: a white weight of eight on two strands, a
        //    blue one and a green one, from the glass. Cut one strand and the weight swings on the other; cut the weight's
        //    colour and the strands hang empty. They wear the barrel's colours, never the payoff's (a reveal's sealed colours
        //    must have nowhere to go outside, LevelGates.RevealFaults), and they stand two cells and more off the barrel, so
        //    they swing. ⚠ A quarter turn of the lattice is (x, z) -> (18 - z, x) on odd courses only (19 - z on even ones),
        //    so the corner at 15-16 stood one cell nearer: its weight was 1.4 from a hoop, and one white shot landed between
        //    them welded the hoop and the weight into one group. That corner stands a cell further out (16-17).
        //  - The palette is five colours: blue, green and white outside, orange and magenta inside. The sealed colours are
        //    two (Plumb's first draft: three sealed colours of six had nowhere to go in 11 % of the rounds; fewer sealed
        //    colours alone did not cure it, a door any colour opens did, but Cask's inside can be aimed at from the start,
        //    so it needs none). Each coil wears one
        //    and the weight is split between them, its half on the first coil's side orange and the rest magenta, so a
        //    coil and its half of the weight are one group and cutting one coil is still a move.
        //MEASURED (LevelGen, 16 deals, 2026-12-15): 1,067 balls, 46 groups. No budget: 37 shots (30 to 62), nowhere 9 %,
        //hidden 1 %, flagged LOTTERY by one long deal. At 40 shots and the glass every 8 (the probe's median and three, the
        //owner's rule): all 16 deals cleared in 35 (28 to 38), nowhere 6 %; the line never nearer than 1.8. Sag 0 of 5.
        private const byte CASK_GRID = 19;

        //The staves round the barrel (in fours: the lattice is four-fold about the axis), the lowest course of each hoop and
        //how many courses tall a hoop is
        private const int CASK_STAVES = 12;
        private static readonly int[] CASK_HOOPS = { 2, 6, 10 };
        private const int CASK_HOOP_COURSES = 1;

        //The small springs: the courses of strand under the glass, then the weight's courses under them
        private const int CASK_STRAND = 6;
        private const int CASK_WEIGHT = 2;

        //Each corner's two strands (the blue first) and the 2x2 plan of its weight, one corner drawn and turned a quarter
        //at a time by (x, z) -> (18 - z, x), the third set a cell further out (see the note above)
        private static readonly (int Ax, int Az, int Bx, int Bz, int Wx, int Wz)[] CASK_SPRINGS =
        {
            (3, 2, 2, 3, 2, 2),
            (16, 3, 15, 2, 15, 2),
            (16, 17, 17, 16, 16, 16),
            (2, 15, 3, 16, 2, 15),
        };

        /// <summary>
        /// <b>Cask</b>, level 48, in Spring's place (#1278): Spring's barrel and the weight on its two coils kept, the
        /// barrel cut into staves under three hoops, and four small springs hung at the corners that show what the barrel
        /// holds.
        /// </summary>
        private static Design Cask() => new()
        {
            File = "Cask.json",
            Name = "Cask",
            Grid = CASK_GRID,
            Depth = SPRING_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
            Balls = BALLS_REVEAL,
            //The probe's median and three (the note above); 48 and 9 were Spring's
            Shots = 40,
            CeilingStep = 8,
            Payoff = (x, z, r, ang, i, depth) => CaskCore(r, ang, i, depth) >= 2,   //the weight and its two coils
            OccupiedBlock = (x, z, i, depth) => CaskPart(x, z, i, depth) != 0,
            BlockColour = CaskColour,
        };

        /// <summary>
        /// The cell's round radius and angle about the field's axis, as the emitter hands them to a polar design: odd
        /// courses stand half a cell over, and the field's offset is even, so a course's parity is its field level's.
        /// </summary>
        private static (float R, float Ang) CaskPolar(int x, int z, int i)
        {
            float shift = i % 2 == 1 ? 0.5f : 0f;
            float axis = CASK_GRID * 0.5f;
            float dx = x + shift - axis;
            float dz = z + shift - axis;

            return (MathF.Sqrt(dx * dx + dz * dz), MathF.Atan2(dz, dx));
        }

        /// <summary>
        /// What a cell is: 0 nothing, 1 the barrel, 2 the weight, 3 the first coil, 4 the second, the inside tested first.
        /// Spring's barrel, weight and coils, but with the two coils wound the same way half a turn apart, so that they
        /// never cross (see the design's note).
        /// </summary>
        private static int CaskCore(float r, float ang, int i, int depth)
        {
            if (i >= SPRING_WEIGHT_LOW && i <= SPRING_WEIGHT_HIGH && r <= SPRING_WEIGHT) return 2;

            if (i >= SPRING_COIL_FROM)
            {
                float turn = (i - SPRING_COIL_FROM) * SPRING_TURN * MathF.Tau;

                if (LateralDistanceSquared(r, ang, SPRING_ORBIT, MathF.PI * 0.5f + turn)
                    <= SPRING_COIL * SPRING_COIL) return 3;

                if (LateralDistanceSquared(r, ang, SPRING_ORBIT, MathF.PI * 1.5f + turn)
                    <= SPRING_COIL * SPRING_COIL) return 4;
            }

            float outer = SpringRadius(i, depth);

            return r <= outer && r > outer - SPRING_SHELL ? 1 : 0;
        }

        /// <summary>
        /// 0 air, 1 a stave, 2 the weight, 3 the first coil, 4 the second (<see cref="CaskCore"/>'s own), 5 a hoop, 6 a small spring's
        /// blue strand, 7 its green strand, 8 its weight.
        /// </summary>
        private static int CaskPart(int x, int z, int i, int depth)
        {
            (float r, float ang) = CaskPolar(x, z, i);
            int part = CaskCore(r, ang, i, depth);

            if (part == 1)
                return r > SpringRadius(i, depth) - SPRING_SHELL * 0.5f && IsCaskHoop(i) ? 5 : 1;

            if (part != 0) return part;

            int k = depth - 1 - i;   //courses down from the glass

            foreach ((int ax, int az, int bx, int bz, int wx, int wz) in CASK_SPRINGS)
            {
                if (k < CASK_STRAND)
                {
                    if (x == ax && z == az) return 6;
                    if (x == bx && z == bz) return 7;
                }
                else if (k < CASK_STRAND + CASK_WEIGHT && x >= wx && x <= wx + 1 && z >= wz && z <= wz + 1) return 8;
            }

            return 0;
        }

        private static bool IsCaskHoop(int i)
        {
            foreach (int low in CASK_HOOPS)
                if (i >= low && i < low + CASK_HOOP_COURSES) return true;

            return false;
        }

        private static BallType CaskColour(int x, int z, int i)
        {
            int depth = SPRING_DEPTH;
            (float r, float ang) = CaskPolar(x, z, i);

            switch (CaskPart(x, z, i, depth))
            {
                case 2: return MathF.Sin(ang) >= 0 ? BallType.Type9 : BallType.Type6;   //the weight: orange on the first coil's side
                case 3: return BallType.Type9;    //orange, the first coil
                case 4: return BallType.Type6;    //magenta, the second
                case 5: return BallType.Type4;    //white, a hoop
                case 6: return BallType.Type3;    //blue, a small spring's first strand
                case 7: return BallType.Type2;    //green, its second
                case 8: return BallType.Type4;    //white, its weight
            }

            return SectorIndex(ang, 0f, CASK_STAVES) % 2 == 0 ? BallType.Type3 : BallType.Type2;   //blue / green staves
        }

        //THE SHIPPED SPRING'S BARREL, which Cask keeps: a shell bulging at its waist, open at the top and the bottom,
        //with the weight hung inside it on two coils from the glass.

        //THE SPRING'S OWN FIGURES, which Cask keeps. Fourteen courses in the eighteen-level field: offset 4, even.
        private const byte SPRING_DEPTH = 14;

        //The barrel: RIM at both ends, bulging BULGE more at the waist, the shell SHELL cells thick.
        private const float SPRING_RIM = 5.4f;
        private const float SPRING_BULGE = 1f;
        private const float SPRING_SHELL = 2f;

        //The coils: their orbit, their half-thickness and how much of a turn each makes a course. 18
        //degrees at a radius of 2 is a lateral step of 0.63 against the lattice's 0.71 parity reach - see
        //the design's own gate note, which is why the connectivity walk is the first thing run on it.
        private const float SPRING_ORBIT = 2f;
        private const float SPRING_COIL = 1.1f;
        private const float SPRING_TURN = 0.05f;
        private const int SPRING_COIL_FROM = 4;

        //The weight: a solid block hanging under the coils, wide enough to read as heavy.
        private const float SPRING_WEIGHT = 2.2f;
        private const int SPRING_WEIGHT_LOW = 2;
        private const int SPRING_WEIGHT_HIGH = 4;

        /// <summary>
        /// The barrel's outer radius at a course: <see cref="SPRING_RIM"/> plus a half sine of
        /// <see cref="SPRING_BULGE"/>, so both rims are the narrow ends and the waist is the widest part.
        /// </summary>
        private static float SpringRadius(int i, int depth) =>
            SPRING_RIM + SPRING_BULGE * MathF.Sin(MathF.PI * i / (depth - 1f));

        #endregion

        /// <summary>
        /// The 2×2 block a cell belongs to, recovered from the polar pair a <see cref="Design.Colour"/> delegate
        /// is handed — the sibling of <see cref="Chebyshev"/>, and what lets ONE colour rule change its own KIND
        /// at a radius: staves or shells outside, lattice-aligned blocks inside.
        /// <para>
        /// It is needed because the emitter hands exactly one colour delegate the frame it asked for and the three
        /// frames are exclusive, so a design that wants blocks <i>and</i> a radius has to derive one from the
        /// other. The polar pair is the lossless direction — <c>r·cos(ang)</c> and <c>r·sin(ang)</c> are the very
        /// <c>dx</c> and <c>dz</c> the emitter built them from — where a radius cannot be got out of
        /// <see cref="Design.BlockColour"/>'s raw indices without a second copy of the centring arithmetic.
        /// </para>
        /// <para>
        /// <b>The quarter-cell bias is load-bearing.</b> A block boundary lands where the halved coordinate is a
        /// whole number, and the lattice puts <c>dx</c> on a whole cell on the shifted (odd) levels and on a half
        /// cell on the unshifted ones — so an unbiased <c>floor(dx/2)</c> has a boundary exactly ON the cells of
        /// every odd level, where the float noise in <c>r·cos(ang)</c> decides which block a ball is in. Biased by
        /// a quarter, no boundary can coincide with either parity and the nearest one is an eighth of a block away.
        /// </para>
        /// </summary>
        private static void PolarBlock(float r, float ang, out int blockX, out int blockZ)
        {
            blockX = (int)MathF.Floor((r * MathF.Cos(ang) - BLOCK_BIAS) * HALF);
            blockZ = (int)MathF.Floor((r * MathF.Sin(ang) - BLOCK_BIAS) * HALF);
        }

        //A quarter of a cell: the one offset no cell of either level parity can land on. See PolarBlock.
        private const float BLOCK_BIAS = 0.25f;

        /// <summary>
        /// <see cref="Mosaic"/>'s diagonal dice — <see cref="Band"/> over the sum of <see cref="PolarBlock"/>'s
        /// block indices and the block level — for a design whose colour rule is a function of the radius.
        /// <para>
        /// It exists because <see cref="Scatter"/> <b>percolates below five colours</b>, which is the one thing
        /// about the pack's chunky colourings that is invisible until it is measured. A hashed dice puts a block
        /// in a palette entry with probability 1/n and this lattice gives a cell up to twelve neighbours, so at
        /// n = 3 or 4 the same-colour blocks join into a giant component: measured, a three-colour scatter over a
        /// hollow core came out as ONE fused group of 105 — 18 % of the level, on the region that was supposed to
        /// be the fine-grained half of it. <see cref="Prism"/> (5) and <see cref="Hopper"/> (6) are above the
        /// threshold and are the designs <see cref="Scatter"/> is right for. Banded on the block coordinates
        /// instead, no two touching blocks can agree at all, so a group is one block and the grain is the grain
        /// that was authored.
        /// </para>
        /// <para>
        /// Normalised before <see cref="Band"/> sees it: these block indices are CENTRED and go negative, and
        /// <c>Band</c> indexes with a bare <c>%</c> — Mosaic hands it raw lattice indices, which cannot.
        /// </para>
        /// </summary>
        private static BallType BandPolar(float r, float ang, int blockLevel, BallType[] palette)
        {
            PolarBlock(r, ang, out int blockX, out int blockZ);
            return Band(((blockX + blockZ + blockLevel) % palette.Length + palette.Length) % palette.Length, palette);
        }

        #region The reveals' own geometry (#161)

        /// <summary>
        /// The Reveal block's field depth, and the one number in it that is not about how a level LOOKS: <b>the
        /// ceiling's descent has to have somewhere to go, and the room it descends into is the EMPTY levels under
        /// the layout — not the field's size.</b>
        /// <para>
        /// A hollow or nested vessel wants ten levels of height to be one. Ten deep in the pack's ordinary
        /// sixteen-level field leaves an offset of six, and six empty levels is 4.74 world units of air under the
        /// lowest ball against a descent of 0.6 a step — eight steps, which is less pressure than
        /// <see cref="Crown"/> gets and would have left the budget as the only thing on these levels. Eighteen puts
        /// the offset back to eight and the air to 6.16, i.e. 10.3 steps.
        /// </para>
        /// <para>
        /// Eighteen and not twenty, and both facts that pin it are the game's own. <c>FRAMED_LEVELS</c> is 18, so
        /// an 18-level field is the deepest one still framed WHOLE — a twenty would start with the top two levels
        /// of the layout out of shot, which is no way to run a block whose point is a shape being uncovered. And a
        /// field this deep is RAISED off the death line rather than pinned at <c>FIELD_TOP_Y</c> (17 is the first
        /// depth raised), so the cluster hangs 1.36 higher — exactly as the hand-drawn <c>Colossus.json</c>'s eighteen
        /// levels did until #849. A proven configuration, not a new one.
        /// </para>
        /// </summary>
        private const byte REVEAL_FIELD_LEVELS = 18;

        //The lamp's plugs: how many courses each end of the drum is solid. Two, not one: see Lamp's own remarks for what one
        //course cost the draw.
        private const int LANTERN_CAP = 2;

        //The crate's depth and thickness, Chest's as it shipped and Casket's now (CasketPart): walls two cells thick, a lid
        //and a floor two courses each, which still leave a cavity worth hiding something in
        private const byte CHEST_DEPTH = 12;
        private const float CHEST_WALL = 2f;
        private const int CHEST_LID = 2;
        private const int CHEST_FLOOR = 2;

        //The pearl and the cord it hangs from. PEARL_DROP is measured from the glass, so the pearl sits low in
        //the box with air above it and the cord visible through the hole the player opens.
        private const float PEARL_RADIUS = 1.8f;
        private const float PEARL_DROP = 4.2f;
        private const float CORD_HALF = 1.1f;

        #endregion
    }
}
