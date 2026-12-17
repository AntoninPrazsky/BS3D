using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using static BS3D.Tools.LevelGen.CampaignSet;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// <b>The Reveal</b>, block 5 of the campaign: its designs, and the helpers no other block's designs use, in
    /// the order <c>Program.cs</c> held them — the play order is <see cref="Main"/>'s, and the block's name, music
    /// and ball style are in <see cref="CampaignSet"/>'s tables. Split out of <c>Program.cs</c> in #386.
    /// </summary>
    internal static partial class Program
    {

        /// <summary>
        /// A sphere hanging whole from the glass - the roundest shape the lattice can make - coloured like a
        /// halved onion: a yellow skin around a white bulk around a small green heart, peeled from the
        /// outside in as the player clears it.
        /// <para>
        /// <see cref="SphereDistance"/> is true 3D distance from the sphere's own centre, with the level
        /// index scaled by <c>1/sqrt(2)</c> to match <c>BallsMap.GetRealPosition</c>'s vertical spacing - a
        /// radius built from <c>i</c> and <c>r</c> untouched comes out an egg, stretched along Y, because a
        /// level is not one lattice unit tall. <see cref="Design.Depth"/> and the field's own centre are chosen so
        /// the sphere's north and south poles land exactly on the layout's top and bottom levels.
        /// </para>
        /// <para>
        /// The skin cannot wrap the whole sphere: the top layer is the one bonded to the glass, and a top
        /// layer of one colour anchors everything under it to that colour's single group (the rule every
        /// design here answers - see <see cref="LevelGates.Validate"/>). A true 3D shell also narrows to a single point
        /// at each pole, so whichever colour that point falls in becomes the entire cap. <see cref="OnionShell"/>
        /// answers both at once: it rings each level by its <b>own</b> radius rather than by distance from
        /// the sphere's centre, so every level - however small its own cap is - shows the same green-centre,
        /// white-ring, yellow-rim proportions the equator does. That is also just what a real onion's rings
        /// look like at any height: narrower near the root and stem, never absent.
        /// </para>
        /// </summary>
        private static Design Onion() => new()
        {
            File = "Eleven.json",
            Name = "Onion",
            Grid = 15,
            //One short of the true round number (see SphereDistance's own remarks): a mathematically exact
            //sphere at this radius wants Depth 16, whose top and bottom layers are then single points too
            //narrow to reliably carry all three colours (the annulus a lattice this coarse needs to land a
            //ball in it). Fifteen trims a hair off each pole instead - a slightly flattened onion, which is
            //closer to a real one's shape than a mathematical sphere is anyway.
            Depth = 15,
            //At the generous end of the pack's usual growth room (12, matching Bullseye/Pinwheel/Static):
            //the sphere's own bottom pole already reaches the layout's own floor, unlike every stepped-cone
            //design here, which tapers to its point several levels above the layout ends - so this design
            //has no such margin built in above the field's own growth room and wants the full amount of it.
            FieldLevels = 27,
            //The cavern since #194, where this opens the Reveal block: it is the family's original, so it
            //teaches the peel before the four levels that hide something other than a smaller sphere. The forest
            //it came from was never argued for, and the cavern is the one scene the pack documents as chosen for
            //being dark and enclosed — which is what a reveal wants, since it makes the cluster the only lit
            //thing in the frame. It inherits that pairing from Mosaic, which vacated it for the Moon.
            Scene = SceneKind.Cavern,
            //Inert here: the cavern is one of the sky-replacing scenes, so this number pins nothing but
            //what the settings row cycles from (SceneRenderer.ReplacesSky, #142).
            Sky = 13,
            Music = MUSIC_REVEAL,
                Balls = BALLS_REVEAL,
            //The budget Bulb (Prototype_Bulb.cs, #1278) is played at in this entry's place; Onion clears in 13 of 48
            Shots = 38,
            CeilingStep = 8,
            Occupied = (r, ang, i, depth) => SphereDistance(r, i, depth) <= ONION_RADIUS,
            Colour = (r, ang, i, depth) => OnionShell(r, ang, i, depth),
        };

        #region The reveals (#161)

        //Onion was the family's original and these are the answer to what #161 actually asked for: an inside
        //that is a DIFFERENT SHAPE, "a mango, or a kinder surprise", and not a smaller sphere of another colour.
        //Four facts decide how one is built, and three of them are things Onion does not do.
        //
        //THE UNDERSIDE IS THE FACE THE PLAYER SEES. The cluster hangs from the glass and the gun stands on the
        //island below it, so anything open at the bottom shows its inside from the first frame. A bell with a
        //clapper in it is not a reveal at all; every body here is closed underneath.
        //
        //A BODY HUNG FROM ITS WIDEST SECTION HAS NO ANCHOR PROBLEM. The anchor layer is the layout's top level
        //and nothing else touches the glass, so whatever that layer is made of decides the level: one colour
        //there and the first matching ball takes everything. A sphere narrows to a point up there, which is the
        //trap OnionShell answers by RE-COLOURING each level by its own radius - measured, Onion's anchor layer is
        //16 cells in two colours. Answer it with the SILHOUETTE instead and the colouring is free: Chest's lid is
        //49 cells in four colours, Mango's shoulder 66 in five.
        //
        //THE PAYOFF MUST HANG ON ITS OWN, and this is the one no gate can see, because Validate only reads the
        //layout as authored. Measured off the emitted files: keep only Onion's green heart and all 161 balls of
        //it fall - it is held up by the white around it, so the thing the level is named for cannot outlive the
        //peel. Every payoff here reaches the glass through its own cord, stalk or stem and measures 0 balls
        //falling when everything else is taken away.
        //
        //AND IT MUST BE SEALED. A payoff a shot can already touch is not a reveal; 20 of Onion's 161 heart balls
        //are on the outside at the start. Sealed costs something worth naming: the magazine draws evenly among
        //the colours still ALIVE, so part of the draw cannot clear anything until the shell is breached. It is
        //not a dead shot - a payoff-coloured ball lands on the shell and becomes a seed of its own colour out
        //there - but it is a slow one, and it is why these budgets are generous against their clears.

        /// <summary>
        /// A flat-faced box with a <b>ball in it</b> — the family's plainest statement, and the one that teaches
        /// the block. A crate of dark iron, red paint and brass in chunky two-cell slats; six closed faces, so
        /// what the player sees at the start is a solid box and nothing else. It is <b>hollow</b>, and the first
        /// slat that comes away opens onto a dark cavity with a pearl hanging in it on a short cord.
        /// <para>
        /// Square where every other reveal here is turned: the box is cut on the <b>Chebyshev</b> extent (the
        /// square half-extent <see cref="Chebyshev"/> recovers from the polar pair, taken straight off the offsets
        /// here because <see cref="ChestPart"/> already works in the lattice frame), so its faces are straight in
        /// WORLD space and alternate 8 cells and 7 with the packing's half-cell stagger — a brick bond, which is
        /// what a crate should look like anyway.
        /// </para>
        /// <para>
        /// <b>The pearl hangs from the lid, not from the box.</b> A ball resting in a cavity is connected for the
        /// validator and gone the moment the shell is cleared, which is the defect the family's original carries;
        /// the cord is a column of the pearl's own colour up the axis and through the lid to the glass, so
        /// measured, keeping only the pearl leaves 61 balls with <b>0 falling</b>. At the start 0 of those 61 are
        /// on the outside — the cavity is sealed, so it floods to nothing from outside the field.
        /// </para>
        /// <para>
        /// Slats colour by <c>(x / 2) + (z / 2)</c>, which is <see cref="Mosaic"/>'s rule with the level term
        /// dropped: constant sums run along the one diagonal a cell never touches across levels (its cross-level
        /// neighbours are the <c>+1,+1</c> pair, never <c>+1,−1</c>), so no two same-coloured columns merge.
        /// </para>
        /// <para>
        /// Measured: 630 balls — the heaviest reveal here — margin 3, nothing alone, 12 in pairs (box cells
        /// clipped by the pearl; the Quarry's <c>Static</c> shipped 14 until #742), nothing recoloured, and the flattest report in
        /// the block: best single shots 48, 48, 48 and 61, i.e. 7 %, 7 %, 7 % and 9 %. <b>The grain is not as
        /// even as "one 2x2 column each" suggests, and the budget is set from the measurement rather than from
        /// that model.</b> There are 30 groups, sized 2, 2, 2, 2, 2, 2, 3, 3, 3, 4, 8, 8, 8, 8, 8, 8, 10, 30, 36,
        /// 36, 36, 36, 36, 36, 48, 48, 48, 48, 48 and 61 — the cavity splits the four centre columns into a lid
        /// fragment and a floor fragment that never touch, which is where the eights, threes and twos come from.
        /// So the shell is 29 groups and the pearl one, i.e. <b>30 perfect landings minimum</b>, not the thirteen
        /// a uniform-column model predicts. 56 shots is <see cref="Mosaic"/>'s budget for a comparable count;
        /// at the 40 this was first authored with it would have been tighter than the hand-drawn Colossus (until
        /// #849), which the docs called the wall, on the level that teaches the block.
        /// </para>
        /// </summary>
        private static Design Chest() => new()
        {
            File = "Chest.json",
            Name = "Chest",
            Grid = CHEST_GRID,
            Depth = CHEST_DEPTH,
            Scene = SceneKind.Cavern,
            //Inert in the cavern (SceneRenderer.ReplacesSky, #142); the block's number, as Onion states it
            Sky = 13,
            Music = MUSIC_REVEAL,
                Balls = BALLS_REVEAL,
            Shots = 56,
            //TWELVE since #239, where it was nine, and it is the block's difficulty CURVE rather than this
            //level's own taste. Measured on the running game - the cluster's lowest ball at the start against
            //the death line, less what the budget's own descents spend - the Reveal block reads 5.38, 1.77,
            //2.98, 3.83 and 1.99 units of margin across Onion, Chest, Fossil, Mango and Lantern. Chest was the
            //tightest in the block AND stood directly behind the roomiest, a threefold drop between two
            //neighbours, which is what the owner reported as a difficulty spike. Nine steps to twelve costs the
            //level two of its six descents and puts it at 2.97, alongside Fossil - the level it is compared
            //against. The shape and its 630 balls are untouched: what was wrong here was the clock.
            CeilingStep = 12,
            Payoff = (x, z, r, ang, i, depth) => ChestPart(x, z, i) == 2,   //the pearl and its cord
            OccupiedBlock = (x, z, i, depth) => ChestPart(x, z, i) != 0,
            BlockColour = (x, z, i) => ChestPart(x, z, i) == 2
                ? BallType.Type4
                : Band((x / 2) + (z / 2), CHEST_SLATS),
        };

        /// <summary>
        /// A plain boulder of masonry-blocked stone with a <b>fern frond pressed flat inside it</b> — the one
        /// reveal here whose payoff is a PICTURE, drawn off a bitmap in the source the way the Gallery block's
        /// walls are (#130) and buried in the middle of a solid of revolution. Outside it is a rock and gives
        /// nothing away; halfway there is green showing through a hole; the payoff is a flat frond hanging in the
        /// dark, facing the gun.
        /// <para>
        /// The picture plane is <c>(x, level)</c> and the slab is <see cref="FOSSIL_SLAB"/> thick in Z, for the
        /// reasons the pictures region states in full: the gun starts at +Z looking at the origin, so X runs
        /// across the screen and the level axis up it, and a slab one cell thick in Z has half its cross-level
        /// neighbours reaching to a Z that is not there. Two to three cells is what makes it a solid plate at
        /// either parity.
        /// </para>
        /// <para>
        /// <b>The frond is clipped to <see cref="FOSSIL_BURY"/> inside the rim, and that one rule does three
        /// jobs.</b> It seals the picture — measured 0 of its 92 balls on the outside, where the first draft
        /// showed 12 at the leaflet tips, any one of which is a green ball away from dropping the payoff before it
        /// has been seen. It tapers the frond for free, since the rim narrows towards the crown and the floor, so
        /// the leaflets shorten exactly where a real frond's do. And it makes the bitmap safe to redraw: whatever
        /// is drawn, the stone wins at the surface.
        /// </para>
        /// <para>
        /// The stem is in columns 4 and 5 of <b>every</b> row, so the frond is one connected group reaching the
        /// anchor layer — measured, keeping only the frond leaves 92 balls with 0 falling, and the anchor layer is
        /// 29 cells in four colours (9 dark, 9 sandstone, 5 blue, 6 fern).
        /// </para>
        /// <para>
        /// Stone in 3×3×3 blocks — <see cref="Mosaic"/>'s rule, the one colouring in the pack that reads as a
        /// <b>built</b> thing rather than a turned one, which is what rubble wants. A hashed <see cref="Scatter"/>
        /// was the first try and it is the wrong tool here: three colours over 3×3 blocks percolate, and one of
        /// them came out as a single connected group of 190 — a <b>33 %</b> single shot, measured.
        /// </para>
        /// <para>
        /// Measured: 562 balls, margin 3, nothing alone, 2 in pairs, nothing recoloured, best single shots 51
        /// (9 %), 72 (12 %), 80 (14 %) and the frond's own 92 (16 %). A picture is one group by construction, and
        /// on a level whose point is being recognised its coming away in one piece is the reward — the shipped
        /// pictures sit at 40 to 52 % for the same reason. <b>The block rule does not make 27-ball blocks</b>, and
        /// that is worth knowing before the budget is retuned: constant values of <c>(x/3)+(z/3)+(i/3)</c>
        /// percolate along the <c>(+x, −level)</c> diagonal, because a cell's cross-level neighbours are the
        /// <c>{0,+1}²</c> pair on odd levels and <c>{−1,0}²</c> on even ones, so the stone comes out as 15 groups
        /// of 51 to 80 rather than dozens of 27. Sixteen standing groups in all, on 36 shots.
        /// </para>
        /// </summary>
        private static Design Fossil() => new()
        {
            File = "Fossil.json",
            Name = "Fossil",
            Grid = FOSSIL_GRID,
            Depth = FOSSIL_DEPTH,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
                Balls = BALLS_REVEAL,
            //The slowest ceiling in the block, because this is the one level whose payoff has to be LOOKED at to
            //be got: the picture is the reward and it arrives late. Fifteen stone groups and the frond, so 36
            //shots is a little over two a group.
            Shots = 36,
            CeilingStep = 9,
            Payoff = (x, z, r, ang, i, depth) => FossilFern(x, z, i),   //the frond
            OccupiedBlock = (x, z, i, depth) => FossilRock(x, z, i),
            BlockColour = (x, z, i) => FossilFern(x, z, i)
                ? BallType.Type2
                : Band((x / 3) + (z / 3) + (i / 3), new[] { BallType.Type8, BallType.Type3, BallType.Type4 }),
        };

        /// <summary>
        /// A lopsided fruit with an <b>off-centre stone</b> in it: red and olive peel in eight vertical strips,
        /// gold and orange flesh in eight more half a strip out of phase, and a flat brown stone hanging off the
        /// axis on its own stalk. It is #161's own word made into a level. Three acts, and the middle one is the point
        /// — <b>the flesh cannot be touched until the peel is broken</b>, so the level plays peel, eat, then the
        /// stone.
        /// <para>
        /// <b>It hangs from its widest section and that is the whole answer to the anchor rule.</b> The profile is
        /// widest at the glass and tapers to a blunt nose (<see cref="MANGO_DROP"/> is where it would close to
        /// nothing, well below where the layout ends, which is what leaves the nose six cells across instead of a
        /// point with nothing to touch). So the anchor layer is a full cross-section of the fruit: measured 66
        /// cells carrying all five colours — 18 red, 18 olive, 14 gold, 10 orange, 6 stone — where Onion hangs
        /// 959 balls off 16 cells in two colours. No colouring trick is needed on top of it.
        /// </para>
        /// <para>
        /// <b>The stone hangs on a stalk of its own colour</b>, up the same off-centre column to the glass.
        /// Measured, keeping only the stone leaves 52 balls with 0 falling: the peel and the flesh can both go and
        /// it is still hanging, which is the property the family's original does not have (keep only Onion's green
        /// heart and all 161 balls of it fall).
        /// </para>
        /// <para>
        /// <b>The peel is tested before the stone and that is load-bearing.</b> A cell within
        /// <see cref="MANGO_SKIN"/> of the surface is peel whatever the stone's numbers say, so the stone cannot
        /// break the surface however it is retuned — measured 0 of its 52 balls on the outside. Where it would poke
        /// out it is simply clipped, which is what a real stone lying against the belly of a mango looks like. The
        /// 8 flesh balls of 165 that ARE reachable at the start are the lattice rounding the peel thin on the
        /// flanks, and they are the level's only early foothold.
        /// </para>
        /// <para>
        /// Strips rather than shells for the 90 % rule: a shell wrapping a body is one group, which is what cost
        /// Onion 604 balls in one before its boundary was made to swing. Eight strips of two colours means
        /// neighbours never agree. Measured: 530 balls, margin 2, nothing alone, nothing in a pair, 2 recoloured,
        /// thirteen standing groups from 3 to 81, and best single shots 41 (7 %), 45 (8 %), 52 (9 %), 78 (14 %)
        /// and 81 (15 %). The two flesh figures are the higher ones because the wedges all meet on the axis above
        /// and below the stone, so each flesh colour is one piece — the stone standing off-centre is what keeps it
        /// to two rather than one.
        /// </para>
        /// </summary>
        private static Design Mango() => new()
        {
            File = "Mango.json",
            Name = "Mango",
            Grid = 15,
            //Ten, so the fruit is wider than it is tall and the field keeps six levels of growth room under it -
            //which is also the descent room: five ceiling steps at 0.6 each against the 4.79 world units the
            //lowest ball starts above the death line.
            Depth = 10,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
                Balls = BALLS_REVEAL,
            //31 and the glass every 7 since #1278 (36 and 7 before), while the prototype Kernel is played under this entry:
            //the play probe clears it in 28 (24 to 32) since its button is glass, and a budget is the probe's median and three,
            //the glass stepping five times over it
            Shots = 31,
            CeilingStep = 6,
            //The stone and its stalk, inside the peel (which MangoInside paints over whatever stands under the skin)
            Payoff = (x, z, r, ang, i, depth) => MangoRim(ang, i, depth) - r > MANGO_SKIN && MangoStone(r, ang, i, depth),
            Occupied = (r, ang, i, depth) => r <= MangoRim(ang, i, depth),
            Colour = MangoInside,
        };

        /// <summary>
        /// A drum of coloured panes with a <b>shaft up the middle that nothing outside it shows</b>: solid at both
        /// ends, hollow between, so it reads as a whole vessel until the bottom plug goes and the drain opens up
        /// under it. <see cref="Crown"/> does its hole in the open and the player aims around it from the first
        /// shot; hiding it makes the hole a reward — and, the part worth having, <b>a new line of fire</b>: with
        /// the bore open, a shot up the axis reaches the INSIDE of the top plug, which is the layer bonded to the
        /// glass. It is the block's one reveal whose payoff is not a thing but an absence.
        /// <para>
        /// <b>The plugs carry a colour of their own, and that is the mechanic.</b> Magenta is in the two plugs and
        /// nowhere else, so it leaves the draw when the plugs do, and half of it is in the TOP plug, which cannot
        /// be touched until the shaft is open. The level therefore keeps handing the player a colour whose only
        /// remaining home is up the bore, which is what makes the reveal change the magazine and not just the
        /// view. Blue is in both the plugs and the panes on purpose, so the bottom plug's other half comes away
        /// with the wall rather than having to be picked out of it.
        /// </para>
        /// <para>
        /// <b>The plugs are two levels each, and the first draft's one level was a tax rather than a mechanic.</b>
        /// At one level the plugs were 20 balls of 417 in groups of 4, 4, 4, 4, 4, 2 and 2 — a sixth of the draw
        /// for 4 % of the cluster, on the longest budget in the block, which is exactly the pattern
        /// <see cref="Helix"/>'s own remarks reject in writing for its rungs. Two levels doubles the plugs without
        /// touching the wall or the palette, at the cost of two levels of bore. Measured after: magenta is 40 balls
        /// in groups of 10 rather than 20 in groups of 4, which is a colour worth drawing.
        /// </para>
        /// <para>
        /// Measured: 454 balls, margin 2, nothing alone, nothing in a pair, 2 recoloured, and the <b>flattest
        /// colour spread in the pack</b> — the largest standing group of any colour is 29 and every other one is
        /// 14 or less, so best single shots are 3 %, 6 %, 3 %, 2 % and 3 %. There is no plate anywhere on it, which
        /// is why it takes the block's longest budget and closes it.
        /// </para>
        /// <para>
        /// The wall is <b>panes, not staves</b>: six wedges rolled by the course, which is what keeps a
        /// two-cell-thick tube from being six groups of seventy. <b>The roll is 2 and the palette is four, and
        /// neither is free.</b> A cell's cross-level neighbours sit half a cell away in x and z, so the wedge one
        /// along and the course one up TOUCH — with a roll of ±1 that neighbour is the same colour and the panes
        /// fuse into a helix. Measured on the three-colour first cut: 460 wall balls in about eight groups, two of
        /// them 78. A roll of 2 against four colours differs by 1 or 3 in every direction that touches and repeats
        /// only at the opposite wedge and two courses away, neither of which is adjacent.
        /// </para>
        /// </summary>
        private static Design Lantern() => new()
        {
            File = "Lantern.json",
            Name = "Lantern",
            Grid = 13,
            Depth = 10,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
                Balls = BALLS_REVEAL,
            //The finest grain in the block - panes of a dozen rather than plates - so the longest budget of the
            //five, and it closes the block on it
            Shots = 58,
            CeilingStep = 7,
            //A tube, plugged at both ends. The bore is the reveal and the caps are what hide it.
            Occupied = (r, ang, i, depth) => r <= LANTERN_OUTER
                && (r >= LANTERN_BORE || i < LANTERN_CAP || i >= depth - LANTERN_CAP),
            //Panes on the wall, diced plugs at the ends. The plug palette is deliberately NOT the wall's:
            //magenta lives only there, so clearing the plugs takes a colour out of the draw.
            Colour = (r, ang, i, depth) => r >= LANTERN_BORE
                ? Band(SectorIndex(ang, 0f, LANTERN_PANES) + 2 * (i / LANTERN_COURSE),
                       new[] { BallType.Type7, BallType.Type1, BallType.Type5, BallType.Type3 })
                : BandPolar(r, ang, i / 2, new[] { BallType.Type3, BallType.Type6 }),
        };

        #endregion

        #region The Reveal's second hang (#255)

        //THE REVEAL'S SECOND FIVE (#255). The block's rule is unchanged - an outer body with a
        //DIFFERENTLY-SHAPED thing standing inside it, and clearing the outside is the payoff (#161) - and
        //what the five add is WHAT is found in there. The first hang's payoffs are all objects at rest: a
        //nested shell, a ball in a box, a picture in a rock, a stone on a stalk, an open shaft. These five
        //are payoffs that DO something, which is the owner's physics ask arriving inside this block's own
        //grammar: a star whose light is the colour the level withheld (Spark, cut as a gem since #1278:
        //Brilliant), a roof of hanging spires (Grotto), a balance frozen mid-tip that springs when a pan is
        //cut (Scales), a ship riding at anchor (Ship), and a weight on two coils that swings the moment the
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
        /// <b>Brilliant</b>, level 55 in Spark's place (#1278): Spark's crystal and its star kept cell for cell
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

        /// <summary>
        /// A plain crate with <b>a whole cave hanging inside it</b>: shoot the walls away and what is in
        /// there is a roof of stalactites, every one of them a point-down stack of courses nesting into the
        /// pockets of the course above - the lattice's own close packing standing upside down.
        /// <para>
        /// The box is <see cref="Chest"/>'s precedent taken to a room: one-cell walls, which a closed
        /// rectangle may have because its own corners brace it, over twelve courses with an open bottom.
        /// What it carries is the thing the Chest does not have - a CAP filling the interior at the top
        /// course, bonded to the glass cell by cell, which is what the spires hang from.
        /// </para>
        /// <para>
        /// <b>Every spire is built the packing's way</b>: a 3x3 course, a 2x2 nested into its pockets, then
        /// a single cell, then a tail. Nine of them - one at the centre reaching lowest, four in the
        /// corners and four on the edges - and the gaps between their footings are genuinely empty columns,
        /// which is the judged spec's second check and what stops the roof reading as one lump.
        /// </para>
        /// <para>
        /// <b>⚠ The cap is checked on the SPIRE GRID since #416, and it was a 2x2 check before that.</b> The
        /// check itself is not the question - the cap is bonded to the glass cell by cell, so same-colour
        /// squares have to meet only at their diagonals or the ceiling is one group holding the whole level.
        /// Its SIZE was: at two cells the nine-by-nine cap came out as twenty-five blocks, nine of them
        /// hanging a stalactite and sixteen hanging nothing, so the level finished on sixteen four-ball
        /// squares stuck to the glass at one shot each. The owner played it and said so: <i>"at the end it
        /// takes a while to shoot down the magenta squares on the ceiling."</i> At three the squares are the
        /// spire grid - nine of them, one stalactite each - so the roof comes down with the spires and the
        /// level ends on its own release rhythm instead of trailing off into pot-shots.
        /// </para>
        /// <para>
        /// Gate watch: the unshot sag test was the first thing run, the twelve-level one-cell walls being
        /// the batch's nearest thing to the Ziggurat's eight-second death - they hold, the corners doing
        /// what the Chest's do. Disjoint palettes: {red, yellow, green} outside against {cyan, magenta}
        /// inside.
        /// </para>
        /// </summary>
        private static Design Grotto() => new()
        {
            File = "Grotto.json",
            Name = "Grotto",
            Grid = GROTTO_GRID,
            Depth = GROTTO_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
                Balls = BALLS_REVEAL,
            Shots = 52,
            CeilingStep = 10,
            Payoff = (x, z, r, ang, i, depth) => GrottoPart(x, z, i, depth) >= 2,   //the cap and its spires
            OccupiedBlock = (x, z, i, depth) => GrottoPart(x, z, i, depth) != 0,
            BlockColour = (x, z, i) => GrottoColour(x, z, i, GROTTO_DEPTH),
        };

        //THE GROTTO'S OWN FIGURES. Twelve courses in the eighteen-level field: offset 6, even.
        private const byte GROTTO_GRID = 15;
        private const byte GROTTO_DEPTH = 12;

        //The box: the perimeter of this inclusive index range, one cell thick, with corners.
        private const int GROTTO_LO = 2;
        private const int GROTTO_HI = 12;

        //The width of a wall stripe, in cells, around the perimeter. Three cells against a palette of three
        //makes every stripe a tall sheet reaching the glass and no two neighbouring stripes alike.
        private const int GROTTO_STRIPE = 3;

        //HOW BIG A SQUARE OF THE CAP IS (#416), and three rather than two is the whole of that issue. The
        //cap is the interior of the crate at the top course - nine by nine - bonded to the glass cell by
        //cell, and it is checked so that same-colour squares touch only at their diagonals, which the
        //lattice does not join: without that the cap would be one group holding the whole level and one
        //lucky ball would end it. At two cells a square that check cut the ceiling into TWENTY-FIVE blocks
        //(the first row of each axis only one cell wide), of which nine hang a stalactite and sixteen hang
        //nothing - so the level ended with sixteen four-ball squares stuck to the glass, one shot each,
        //which is what the owner played: "at the end it takes a while to shoot down the magenta squares on
        //the ceiling".
        //
        //THREE IS THE SPIRE GRID ITSELF. Nine cells divide into three squares exactly, and the nine
        //footings in GROTTO_SPIRES fall one to a square - so every square of the roof is one stalactite's
        //own square, the cap comes down WITH the spires, and there is no ceiling left over to pick off. The
        //check is untouched as a check: a 3x3 square still meets its own colour only corner to corner.
        private const int GROTTO_CAP_BLOCK = 3;

        /// <summary>
        /// What a cell is: 0 nothing, 1 the crate's wall, 2 the cap, 3 a stalactite. The cap and the spires
        /// are tested before the wall because they live in the interior the wall encloses.
        /// </summary>
        private static int GrottoPart(int x, int z, int i, int depth)
        {
            bool inside = x > GROTTO_LO && x < GROTTO_HI && z > GROTTO_LO && z < GROTTO_HI;

            if (inside)
            {
                if (i == depth - 1) return 2;

                return GrottoSpire(x, z, i, depth) ? 3 : 0;
            }

            bool onPerimeter = (x == GROTTO_LO || x == GROTTO_HI) && z >= GROTTO_LO && z <= GROTTO_HI
                || (z == GROTTO_LO || z == GROTTO_HI) && x >= GROTTO_LO && x <= GROTTO_HI;

            return onPerimeter ? 1 : 0;
        }

        //THE SPIRES' FOOTINGS, as the (x, z) of each one's near corner: the centre, four corners and four
        //edges. Every pair of neighbouring footings is separated by at least one column that no spire
        //occupies, which is the judged spec's second check - x = 5 and x = 9 stay empty by construction.
        private static readonly int[][] GROTTO_SPIRES =
        {
            new[] { 6, 6, 1 },   //the centre one, which reaches lowest (the 1 is its tail's length in courses)
            new[] { 3, 3, 0 }, new[] { 3, 10, 0 }, new[] { 10, 3, 0 }, new[] { 10, 10, 0 },
            new[] { 3, 6, 1 }, new[] { 10, 7, 1 }, new[] { 6, 3, 1 }, new[] { 7, 10, 1 },
        };

        /// <summary>
        /// Whether a cell is on a stalactite. Each is drawn from the cap down as a point-down stack: a 3x3
        /// course, a 2x2 <b>nested into its pockets</b>, a single cell, and for the longer ones a tail of
        /// that single column - which is the opener's cannonball packing read upside down and the reason
        /// the courses shrink by exactly one cell a side.
        /// </summary>
        private static bool GrottoSpire(int x, int z, int i, int depth)
        {
            int below = depth - 1 - i;   //courses below the cap, 1 being the first course under it

            foreach (int[] spire in GROTTO_SPIRES)
            {
                int ox = spire[0];
                int oz = spire[1];
                int tail = spire[2];

                bool centre = ox == 6 && oz == 6;

                //The wide course under the cap: 3x3 for the centre spire, 2x2 for the rest, so the middle
                //of the roof reads as the heavy one.
                int wide = centre ? 3 : 2;

                if (below == 1 && x >= ox && x < ox + wide && z >= oz && z < oz + wide) return true;

                //The nested course: one cell narrower a side, seated in the pockets of the course above.
                if (below == 2)
                {
                    int narrow = wide - 1;
                    if (x >= ox && x < ox + narrow && z >= oz && z < oz + narrow) return true;
                }

                //The single cell the stack comes to, and the tail hanging under it.
                if (tail > 0 && below >= 3 && below <= 3 + tail && x == ox && z == oz) return true;
                if (tail == 0 && below == 3 && x == ox && z == oz) return true;
            }

            return false;
        }

        /// <summary>
        /// The crate in three tall stripes and the cave inside it in two. A wall stripe is a sheet running
        /// from the floor to the glass, so every stripe reaches the anchor course on its own; the cap is a
        /// 2x2 check, and <b>a spire wears the colour of the block it hangs under</b>, which is what makes
        /// each spire and its block one modest group instead of the whole roof being two.
        /// </summary>
        private static BallType GrottoColour(int x, int z, int i, int depth)
        {
            int part = GrottoPart(x, z, i, depth);

            if (part == 1)
            {
                //Distance round the perimeter, so a stripe is a band of the wall rather than a band of the
                //index - a stripe crossing a corner stays one stripe.
                int around = GrottoPerimeter(x, z);

                return Band(around / GROTTO_STRIPE,
                    new[] { BallType.Type1, BallType.Type7, BallType.Type2 });   //red, yellow, green
            }

            //The cap's check, and the spires read it at their own footing so a spire matches its block
            int bx = (part == 3 ? GrottoSpireOrigin(x, z, 0) : x) / GROTTO_CAP_BLOCK;
            int bz = (part == 3 ? GrottoSpireOrigin(x, z, 1) : z) / GROTTO_CAP_BLOCK;

            return ((bx + bz) & 1) == 0 ? BallType.Type5 : BallType.Type6;   //cyan / magenta
        }

        /// <summary>
        /// How far round the crate's perimeter a wall cell sits, counted clockwise from one corner. The
        /// stripes are cut on this rather than on x or z, so a stripe that turns a corner is still one
        /// stripe and no two stripes meet in the same colour.
        /// </summary>
        private static int GrottoPerimeter(int x, int z)
        {
            int side = GROTTO_HI - GROTTO_LO;

            if (z == GROTTO_LO) return x - GROTTO_LO;
            if (x == GROTTO_HI) return side + (z - GROTTO_LO);
            if (z == GROTTO_HI) return 2 * side + (GROTTO_HI - x);

            return 3 * side + (GROTTO_HI - z);
        }

        /// <summary>
        /// Which spire a cell belongs to, as that spire's own footing - so every cell of a stalactite reads
        /// the same cap block and the whole spire comes out one colour.
        /// </summary>
        private static int GrottoSpireOrigin(int x, int z, int axis)
        {
            foreach (int[] spire in GROTTO_SPIRES)
            {
                if (x >= spire[0] - 1 && x <= spire[0] + 2 && z >= spire[1] - 1 && z <= spire[1] + 2)
                    return axis == 0 ? spire[0] : spire[1];
            }

            return axis == 0 ? x : z;
        }

        /// <summary>
        /// A faceted crystal tube with <b>a balance scale standing inside it, frozen mid-tip</b> - one pan
        /// hanging two courses lower than the other, which is the whole story of the level told in a
        /// silhouette. Cut the heavy pan loose and the beam springs.
        /// <para>
        /// The outer is a taxicab tube - four flat faces, open at both ends - so the reveal is not a lid
        /// coming off but a wall being opened: the player can see something is in there from the first
        /// shot and cannot see what until the facets go.
        /// </para>
        /// <para>
        /// <b>The scale is three groups and the drop order is the design.</b> The beam and its post are one
        /// colour, each arm another: cutting an arm orphans nothing, because the beam still stands on the
        /// post - but cutting the BEAM takes both arms with it, which is the finale and the only cascade in
        /// the level. The two arms differ in length, so the left pan hangs low and the right high.
        /// </para>
        /// <para>
        /// Gate watch: the judged spec's first check is the diamond's axis pinch - a taxicab tube is
        /// narrowest exactly where the weights sit, so the weights are 2x1 along X rather than 2x2 and were
        /// verified clear of the wall after rounding. Disjoint palettes: {white, green} outside against
        /// {yellow, cyan, magenta} inside.
        /// </para>
        /// </summary>
        private static Design Scales() => new()
        {
            File = "Scales.json",
            Name = "Scales",
            Grid = SCALES_GRID,
            Depth = SCALES_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
                Balls = BALLS_REVEAL,
            //The budget Plumb (Prototype_Plumb.cs, #1278) is played at in this entry's place: its probe's median 23 and
            //three, the glass every 5 (the budget over five). Scales clears in 8
            Shots = 26,
            CeilingStep = 5,
            Payoff = (x, z, r, ang, i, depth) => ScalesPart(x, z, i) >= 2,   //the beam, the post and the two arms
            OccupiedBlock = (x, z, i, depth) => ScalesPart(x, z, i) != 0,
            BlockColour = ScalesColour,
        };

        //THE SCALE'S OWN FIGURES. Twelve courses in the eighteen-level field: offset 6, even.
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

        /// <summary>
        /// The tube in two facet colours and the scale in three of its own. The facets are cut by the SIGNS
        /// of dx and dz with opposite facets sharing a colour, the rule Spark's facets were cut by and for its
        /// reason: two sheets of a colour that touch nowhere are two groups, and neither is load-bearing
        /// for the other.
        /// </summary>
        private static BallType ScalesColour(int x, int z, int i)
        {
            switch (ScalesPart(x, z, i))
            {
                case 2: return BallType.Type7;   //yellow, the beam and post - the finale
                case 3: return BallType.Type5;   //cyan, the heavy arm
                case 4: return BallType.Type6;   //magenta, the light arm
            }

            bool diagonal = (x - SCALES_AXIS > 0) == (z - SCALES_AXIS > 0);

            return diagonal ? BallType.Type4 : BallType.Type2;   //white / green facets
        }

        /// <summary>
        /// A ship in a bottle: a plain glass tank with <b>a little red-sailed ship riding at anchor</b>
        /// inside it. It is the block's most literal reveal and its longest, the tank being fourteen
        /// courses deep, and the payoff is a silhouette every player already knows.
        /// <para>
        /// The tank is an oblong rather than a square - eleven cells by seven - which is what makes the
        /// ship read broadside on from where the gun starts: a square tank would show it end-on from half
        /// the orbit. Its walls are one cell thick with corners, the Chest's own bracing, and it is open at
        /// the top and bottom so the reveal is the walls coming away rather than a lid.
        /// </para>
        /// <para>
        /// <b>The ship is drawn the way a child draws one</b>: a keel, a deck tapered at bow and stern, a
        /// mast running the whole height to the glass, two stays either side of it, and a square sail. The
        /// mast and the stays are what hold the whole thing up, so the rigging is its own colour and
        /// releasing it drops the ship entire - the intended splash, measured well inside the gate.
        /// </para>
        /// <para>
        /// Gate watch: the unshot sag test first, this being an open-TOP one-cell tank at fourteen courses
        /// and so the batch's nearest thing to the Ziggurat; it holds. Then the stay feet, which reach the
        /// deck's ends by the parity diagonal - the deck's corners are cut for the taper, so those two
        /// contacts are the whole load path and were verified after rounding. Disjoint palettes: {cyan,
        /// yellow} outside against {brown, red, white} inside.
        /// </para>
        /// </summary>
        private static Design Ship() => new()
        {
            File = "Ship.json",
            Name = "Ship",
            Grid = SHIP_GRID,
            Depth = SHIP_DEPTH,
            FieldLevels = REVEAL_FIELD_LEVELS,
            Scene = SceneKind.Cavern,
            Sky = 13,
            Music = MUSIC_REVEAL,
                Balls = BALLS_REVEAL,
            Shots = 54,
            CeilingStep = 10,
            Payoff = (x, z, r, ang, i, depth) => ShipPart(x, z, i, depth) >= 2,   //the hull, the sail and the rigging
            //The tank is open below, so the keel and the deck's ends are in sight - and in reach of a shot - from the start
            PayoffInSight = true,
            OccupiedBlock = (x, z, i, depth) => ShipPart(x, z, i, depth) != 0,
            BlockColour = (x, z, i) => ShipColour(x, z, i, SHIP_DEPTH),
        };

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
        /// The tank in two-cell stripes and the ship in three colours of its own. The stripes run round the
        /// perimeter rather than along an axis, so each is a tall sheet reaching the glass; the hull, the
        /// sail and the rigging are one group each, and it is the rigging that carries the ship.
        /// </summary>
        private static BallType ShipColour(int x, int z, int i, int depth)
        {
            switch (ShipPart(x, z, i, depth))
            {
                case 2: return BallType.Type10;  //brown, the hull
                case 3: return BallType.Type1;   //red, the sail - it reads in the cavern where white would not
                case 4: return BallType.Type4;   //white, the rigging
            }

            return Band(ShipPerimeter(x, z) / 2, new[] { BallType.Type5, BallType.Type7 });  //cyan / yellow
        }

        /// <summary>How far round the tank's perimeter a wall cell sits - <see cref="GrottoPerimeter"/>'s
        /// rule on an oblong, so a stripe turning a corner stays one stripe.</summary>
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
        /// <b>Cask</b>, level 58 in Spring's place (#1278): Spring's barrel and the weight on its two coils kept, the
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

        //The onion's own geometry. See Onion() for why the two distances differ.
        private const float ONION_RADIUS = 5.5f;

        //Where the two colour boundaries sit, as a share of the level's own radius, and how far the outer one
        //swings with the angle around the axis. See OnionShell for why the swing exists and what it has to
        //cross at both ends to work.
        private const float ONION_HEART = 0.28f;
        private const float ONION_BULK = 0.60f;
        private const float ONION_STAVES = 6f;
        private const float ONION_SWING = 0.50f;

        //BOTH boundaries swing, and the inner one has to go negative at the trough or the white simply wraps
        //around the heart and is one piece again: an angular gap a couple of cells wide out at the rim is
        //no gap at all by the time it has narrowed to the axis, so a rib that stops at the heart's edge
        //never actually separates anything. Measured: swinging the outer boundary alone cut the skin from
        //604 to 158 and left the white one group of 408 (42 % of the cluster).
        private const float ONION_SWING_HEART = 0.42f;

        /// <summary>
        /// Green heart, white bulk, yellow skin - ringed by <b>each level's own radius</b> rather than by
        /// true 3D distance from the sphere's centre. The two agree at the equator, where a level's own
        /// radius already is the sphere's, and it is everywhere else that the difference matters: a true
        /// 3D shell narrows to nothing at the poles, so whichever ring the pole's own tiny point happens to
        /// fall in becomes the ENTIRE top layer - the one bonded to the glass - and a single-colour anchor
        /// is the trap every design in this pack has to answer (see <see cref="LevelGates.Validate"/>). Ringed by its
        /// own radius instead, every level, however small, shows the same green-centre/white-ring/yellow-rim
        /// proportions the equator does, which is also just what a real onion's rings look like from any
        /// height - narrower near the root and stem, never absent. It is what keeps the heart's own colour
        /// standing in one piece straight up the middle from pole to pole, directly bonded to the glass at
        /// the top without ever having to pass through the white around it - and the same for the skin at
        /// its own rim - so peeling any one layer off never stands the other two on nothing.
        /// <para>
        /// <b>The boundary between the outer two SWINGS with the angle around the axis, and that is what makes
        /// this a level rather than one shot.</b> Ringed by radius alone each layer is a single connected
        /// piece from pole to pole - the skin measured 604 balls in one group, 62 % of the cluster, so the
        /// first lucky yellow ball ended it. <b>Played, three runs each, 24 shots a run with the aim spread
        /// between shots: ringed by radius alone the level was cleared every run, in 2, 4 and 8 shots of 48;
        /// with the swing, two of the three runs were still going at 24.</b> (A first attempt at that
        /// measurement spread the aim so wide that every shot missed the field outright - 24 shots, zero
        /// contacts of any kind - which any level survives. A scripted play-through is only a datum once the
        /// shots are confirmed to be landing.)
        /// <see cref="ONION_SWING"/> carries the boundary past the surface at <see cref="ONION_STAVES"/>
        /// angles and back inside the heart's own radius between them, so the two outer layers interlock as
        /// <i>staves</i>: white reaches daylight where the boundary swings out, cutting the skin there, and
        /// yellow reaches the core where it swings in, cutting the white. Each stave still runs the full
        /// height, so each is bonded to the glass on its own and the anchor rule above is untouched - and a
        /// bulb of interlocking segments is what an onion actually looks like cut across.
        /// </para>
        /// </summary>
        private static BallType OnionShell(float r, float ang, int i, int depth)
        {
            float dy = OnionVertical(i, depth);
            float capRadius = MathF.Sqrt(MathF.Max(0f, ONION_RADIUS * ONION_RADIUS - dy * dy));
            float shell = capRadius > 0f ? r / capRadius * ONION_RADIUS : 0f;

            //One swing drives both boundaries. Past 1 the white breaks the surface and cuts the skin; below 0
            //BOTH boundaries vanish and the yellow runs from rim to axis, which is the only thing that cuts
            //the white - and the heart with it, into wedges that each still stand the full height.
            float swing = MathF.Cos(ONION_STAVES * ang);
            float heart = ONION_HEART + ONION_SWING_HEART * swing;
            float bulk = ONION_BULK + ONION_SWING * swing;

            if (shell <= ONION_RADIUS * heart) return BallType.Type2; //green heart

            //THE BULK ALTERNATES BY STAVE SINCE #474. The swing above already cuts it into wedges that each
            //stand the full height - but they all wore one white, so the bulk was ONE standing group of 300
            //balls and the level went in three matched shots: skin, bulk, skin, with the heart falling
            //behind them, 616 of 959 matched away. Two whites turn the same wedges into groups that meet
            //only through the skin, and the level asks four shots where it asked three. The wedges are the
            //ones the swing was already drawing; nothing about the shape moved.
            if (shell <= ONION_RADIUS * bulk)
                return ((int)MathF.Floor((ang + MathF.PI) / MathF.Tau * ONION_STAVES) & 1) == 0
                    ? BallType.Type4      //white bulk
                    : BallType.Type11;    //silver bulk, the alternate stave
            return BallType.Type7;                                    //yellow skin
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

        //The lantern's drum. The bore is hidden by plugs of LANTERN_CAP levels at each end - two, not one: see
        //the design's own remarks for what one level cost the draw.
        private const float LANTERN_OUTER = 4.3f;
        private const float LANTERN_BORE = 2.3f;
        private const int LANTERN_CAP = 2;
        private const int LANTERN_PANES = 6;
        private const int LANTERN_COURSE = 2;

        /// <summary>
        /// A boulder's radius at one height: an ellipsoid of semi-axes <paramref name="radius"/> and
        /// <paramref name="tall"/>, measured from its own middle. <paramref name="tall"/> larger than the layout
        /// is deep is the point rather than a mistake — it cuts the poles off and leaves a flat crown, which is
        /// what gives the anchor layer a disc of cells to carry several colours in.
        /// </summary>
        private static float BoulderRim(float dyc, float radius, float tall)
        {
            float taper = 1f - (dyc / tall) * (dyc / tall);
            return taper <= 0f ? 0f : radius * MathF.Sqrt(taper);
        }

        //The crate. CHEST_HALF at 3.6 is the one half-extent that comes out 8 cells on the unshifted levels and 7
        //on the shifted ones - the evenest brick bond the stagger allows, and the narrowest box whose walls can be
        //two cells thick and still leave a cavity worth hiding something in. The grid and the depth are constants
        //beside it because ChestPart needs all three, and two copies of a number are two places for it to be
        //wrong (LEAN_GRID is stated for the same reason).
        private const byte CHEST_GRID = 15;
        private const byte CHEST_DEPTH = 12;
        private const float CHEST_HALF = 3.6f;
        private const float CHEST_WALL = 2f;
        private const int CHEST_LID = 2;
        private const int CHEST_FLOOR = 2;

        //THE CRATE'S MATERIALS (#419's block, recoloured by #421's sibling #418). It was black, red and yellow
        //- dark iron, red paint and brass, which is what the design doc above still asks for - and the owner
        //played it and asked why a level called Chest looks like a national flag. He is right, and the
        //photograph says so plainly: the slats come off the play camera as three BROAD VERTICAL BANDS across
        //the front face, and black-red-gold in broad vertical bands is a flag before it is anything else.
        //
        //⚠ The banding is not the fault and must not be touched: (x / 2) + (z / 2) is Mosaic's rule with the
        //level term dropped, and it is what keeps two same-coloured columns from ever merging across levels
        //(see the design doc). The colours are the fault, and the fix is to make the same three bands read as
        //a crate's own materials - because broad vertical bands ARE what a crate looks like, once they are
        //the colours of one. Timber, iron banding and brass fittings, which is also the first thing on this
        //level that answers the second half of the owner's question: why it is called Chest.
        //
        //None of the three is a flag colour beside the other two, and all three are far apart to play with:
        //brown (0.42, 0.24, 0.11), silver (0.50, 0.53, 0.58) and orange (1.00, 0.50, 0.03). The pearl keeps
        //Type4, which is the palette's white and still the lightest thing in the box.
        private static readonly BallType[] CHEST_SLATS = { BallType.Type10, BallType.Type11, BallType.Type9 };

        //The pearl and the cord it hangs from. PEARL_DROP is measured from the glass, so the pearl sits low in
        //the box with air above it and the cord visible through the hole the player opens.
        private const float PEARL_RADIUS = 1.8f;
        private const float PEARL_DROP = 4.2f;
        private const float CORD_HALF = 1.1f;

        /// <summary>
        /// What a cell of the chest is: <c>0</c> nothing, <c>1</c> the box, <c>2</c> the pearl or its cord. One
        /// function for the shape and the colouring both, as <see cref="HelixStrand"/> is for its strands: a
        /// hollow body and its contents cannot be cut in one frame and coloured in another.
        /// </summary>
        private static int ChestPart(int x, int z, int i)
        {
            Centred(x, z, i, CHEST_GRID, out float dx, out float dz);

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
            if (box > CHEST_HALF) return 0;

            bool insideWalls = box <= CHEST_HALF - CHEST_WALL;
            bool underLid = i >= CHEST_FLOOR && i < CHEST_DEPTH - CHEST_LID;

            return insideWalls && underLid ? 0 : 1;
        }

        //The fossil's stone. FOSSIL_TALL is larger than the layout is deep so the poles are cut off and the crown
        //is a disc rather than a point (see BoulderRim). FOSSIL_SLAB is the picture's thickness in Z (two cells on
        //the unshifted levels, three on the shifted ones - the thinnest plate that holds at either parity, see the
        //pictures region). FOSSIL_BURY is how far inside the rim the frond is held and it is the number that seals
        //the payoff: raise it if a leaflet is ever reported showing through the flank, lower it and the frond
        //fills out and starts to leak.
        private const byte FOSSIL_GRID = 15;
        private const byte FOSSIL_DEPTH = 12;
        private const float FOSSIL_RADIUS = 4.3f;
        private const float FOSSIL_TALL = 5.6f;
        private const float FOSSIL_SLAB = 1.1f;
        private const float FOSSIL_BURY = 1.5f;

        /// <summary>
        /// A fern frond, 9 columns by 12 rows: a stem in columns 4 and 5 of <b>every</b> row with leaflets
        /// alternating either side of it. Two rules shape it and both are about where it may not go.
        /// <list type="bullet">
        /// <item><b>The stem is in every row</b>, so the frond is one connected group and its top row reaches the
        /// anchor layer — which is what lets it hang when the stone around it has gone. A leaflet may be one row
        /// thick because it hangs off that stem: the lonely-ball rule is about a ball's own colour GROUP, and the
        /// frond is one group.</item>
        /// <item><b>The bottom row is blank.</b> The layout's lowest level faces open air underneath, so a frond
        /// reaching it is exposed there however deeply <see cref="FOSSIL_BURY"/> buries it — measured, 4 balls of
        /// it were on the outside before this row was cleared, and a green ball landing on one of them takes the
        /// whole payoff before it has been seen.</item>
        /// </list>
        /// </summary>
        private static readonly string[] FERN =
        {
            "....##...",
            "....##...",
            "..####...",
            "..####...",
            "....####.",
            "....####.",
            ".#####...",
            ".#####...",
            "....####.",
            "....####.",
            "..####...",
            ".........",
        };

        private static bool FossilRock(int x, int z, int i)
        {
            Centred(x, z, i, FOSSIL_GRID, out float dx, out float dz);

            float rim = BoulderRim(OnionVertical(i, FOSSIL_DEPTH), FOSSIL_RADIUS, FOSSIL_TALL);
            return dx * dx + dz * dz <= rim * rim;
        }

        /// <summary>
        /// Whether a cell is on the frond: inside the slab, at least <see cref="FOSSIL_BURY"/> inside the rock's
        /// own rim, and drawn as <c>#</c> in <see cref="FERN"/>. Row 0 is the TOP of the picture, which is layout
        /// level <c>depth - 1</c>, so the bitmap reads in source the way the fossil reads in the game — the
        /// convention <see cref="OnWall"/> already keeps for the Gallery's walls.
        /// <para>
        /// The burial test is what makes the bitmap safe to redraw: the stone wins at the surface, so a leaflet
        /// drawn too long is trimmed rather than exposed. It also means a redraw changes the frond's ball count by
        /// less than the bitmap suggests, so re-measure rather than counting the hashes.
        /// </para>
        /// </summary>
        private static bool FossilFern(int x, int z, int i)
        {
            Centred(x, z, i, FOSSIL_GRID, out float dx, out float dz);
            if (MathF.Abs(dz) > FOSSIL_SLAB) return false;

            float rim = BoulderRim(OnionVertical(i, FOSSIL_DEPTH), FOSSIL_RADIUS, FOSSIL_TALL) - FOSSIL_BURY;
            if (rim <= 0f || dx * dx + dz * dz > rim * rim) return false;

            int column = x - (FOSSIL_GRID - FERN[0].Length) / 2;

            return PixelAt(FERN, column, FOSSIL_DEPTH - 1 - i) == '#';
        }

        //The fruit's own profile. MANGO_DROP is where the taper would close to nothing and it is well below where
        //the layout ends, which is what leaves the bottom a blunt nose instead of a point. MANGO_BULGE fattens the
        //+X flank, so the fruit is lopsided on the axis that runs ACROSS THE SCREEN (the gun starts at +Z looking
        //at the origin) and the stone's own offset reads as the fruit's fat side rather than as an error.
        //MANGO_SKIN is the peel, thick enough that the flesh is sealed but for eight cells of 165.
        private const float MANGO_RADIUS = 4.6f;
        private const float MANGO_DROP = 8.5f;
        private const float MANGO_BULGE = 0.45f;
        private const float MANGO_SKIN = 1.5f;
        private const int MANGO_STRIPS = 8;

        //The stone: off the axis in X, flattened in Z so its broad face is the one the gun sees, and generous on
        //purpose - MangoInside tests the peel first, so wherever it would break the surface it is simply clipped.
        private const float MANGO_STONE_X = 1.6f;
        private const float MANGO_STONE_Y = 3.4f;
        private const float MANGO_STONE_LONG = 2.1f;
        private const float MANGO_STONE_FLAT = 1.15f;
        private const float MANGO_STONE_TALL = 2.3f;

        private static float MangoRim(float ang, int i, int depth)
        {
            float d = BelowGlass(i, depth);
            float taper = 1f - (d / MANGO_DROP) * (d / MANGO_DROP);

            return taper <= 0f ? 0f : (MANGO_RADIUS + MANGO_BULGE * MathF.Cos(ang)) * MathF.Sqrt(taper);
        }

        /// <summary>
        /// The stone and the stalk it hangs from, as one shape. <see cref="Untwist"/> at zero turns is the
        /// emitter's polar pair read back as plain offsets — the tall levels' helper doing the un-rotated case,
        /// rather than a second copy of <c>r cos θ</c> here.
        /// </summary>
        private static bool MangoStone(float r, float ang, int i, int depth)
        {
            Untwist(r, ang, 0f, out float dx, out float dz);

            float d = BelowGlass(i, depth);
            float ex = (dx - MANGO_STONE_X) / MANGO_STONE_LONG;
            float ez = dz / MANGO_STONE_FLAT;
            float ey = (d - MANGO_STONE_Y) / MANGO_STONE_TALL;

            if (ex * ex + ez * ez + ey * ey <= 1f) return true;

            //The stalk: the same off-centre column, from the glass down into the stone's own top. It is what bonds
            //the stone to the ceiling in its OWN colour, so the flesh and the peel can both go and leave it
            //hanging - the property Onion's heart does not have.
            return d <= MANGO_STONE_Y
                   && MathF.Abs(dx - MANGO_STONE_X) <= MANGO_STONE_FLAT
                   && MathF.Abs(dz) <= MANGO_STONE_FLAT;
        }

        /// <summary>
        /// Peel, stone, flesh — <b>in that order</b>, which is the design's own safety catch: a cell within
        /// <see cref="MANGO_SKIN"/> of the surface is peel whatever the stone's numbers say, so the stone cannot
        /// break the surface and be seen before the fruit is opened. The flesh's strips are half a strip out of
        /// phase with the peel's, so the two sets of seams do not line up and the fruit reads as woven rather than
        /// as one set of cuts through both.
        /// <para>
        /// <b>The palette is chosen against measured CIEDE2000, not by eye (#286).</b> It shipped as a
        /// red-and-MAGENTA peel over a gold-and-GREEN flesh around a WHITE stone, which reads as a beach ball:
        /// magenta is nowhere on a mango, and green is the unripe skin rather than the flesh. Worse, the two
        /// figures at the heart of the design were the palette's own confusions — <c>white/yellow</c> measures
        /// <b>14.5 / 15.5</b> (dome 1 / dome 13) and is the second-tightest pair there is, and it stood between
        /// the STONE and half the FLESH touching it, which is to say between the level's payoff and its
        /// surroundings.
        /// </para>
        /// <para>
        /// What ships now, with every contact the geometry actually makes, measured under the bright dome and
        /// under dome 13 — <b>this level's own</b>, so the second figure is the one that decides:
        /// <list type="bullet">
        /// <item>peel mates <c>red/olive</c> <b>49.0 / 51.3</b> — a crimson blush over a dark green shoulder,
        /// and the widest pair anywhere in the design</item>
        /// <item>flesh mates <c>yellow/orange</c> <b>30.2 / 28.2</b></item>
        /// <item>flesh against the stone: <c>yellow/brown</c> <b>48.9 / 45.2</b>, <c>orange/brown</c>
        /// <b>28.6 / 27.2</b> — against the 14.5 / 15.5 the white stone had</item>
        /// <item>across the skin: <c>olive/yellow</c> <b>34.7 / 28.0</b>, <c>olive/orange</c> <b>39.3 / 39.7</b>,
        /// <c>red/yellow</c> <b>44.8 / 44.4</b></item>
        /// </list>
        /// </para>
        /// <para>
        /// <b>One contact is knowingly tight and it is the price of the fruit being a mango: <c>red/orange</c>
        /// at 14.1 / 15.9, the tightest pair in the whole palette</b>, where the peel's red strips meet the
        /// flesh's orange ones. It cannot be designed away — orange flesh is the single most identifying thing
        /// about a mango and a red-blushed skin is the second, and the flesh's strips are half a strip out of
        /// phase, so BOTH flesh colours touch BOTH peel colours whatever the phase. It is paid for by the
        /// geometry rather than by the palette: the fruit starts SEALED, so the two are never both on show until
        /// the player has opened it, and then only along the breach. That is a far better bargain than the
        /// white stone, which was tight against the flesh from the moment it was uncovered and stayed that way.
        /// Five colours either way, so the block's hardest draw is unchanged.
        /// </para>
        /// </summary>
        private static BallType MangoInside(float r, float ang, int i, int depth)
        {
            float rim = MangoRim(ang, i, depth);

            //Peel: a crimson blush over a dark green shoulder, which is what a ripe mango's skin actually is.
            if (rim - r <= MANGO_SKIN)
                return Sector(ang, 0f, MANGO_STRIPS, new[] { BallType.Type1, BallType.Type13 });

            //Stone: the woody pit.
            if (MangoStone(r, ang, i, depth)) return BallType.Type10;

            //Flesh: gold shading into orange — the one colour that says "mango" before the shape does.
            return Sector(ang, HALF / MANGO_STRIPS, MANGO_STRIPS, new[] { BallType.Type7, BallType.Type9 });
        }

        #endregion
    }
}
