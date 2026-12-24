using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using System;
using System.Collections.Generic;
using System.IO;

namespace BS3D.Tools.LevelGen
{
    /// <summary>
    /// The campaign as a <b>set</b> rather than as designs: the block table, each block's music family and ball
    /// style, the unlock ramp, and <see cref="WriteLevelSet"/>, which writes <c>Levels.json</c> from the designs
    /// in play order and reads it back through the game's own loader. The play order itself is
    /// <see cref="Program.Main"/>'s, because it is a list of the designs; a design names its block's music and
    /// material from the constants here. Split out of <c>Program.cs</c> in #597.
    /// </summary>
    internal static class CampaignSet
    {
        /// <summary>
        /// The campaign's blocks, in order: what each is <b>called</b> — written onto every entry of it as
        /// <c>LevelSetEntry.Block</c> so the game can celebrate finishing one by name (#184) — and how many
        /// levels it holds. The sizes were all <c>BLOCK_SIZE</c> (10) until #295 put a five-level Eruption
        /// between two ten-level chapters, so equality stopped being a construction guarantee and became this
        /// table — and #369 then filled that block to ten, so every entry is 10 again while the table stays,
        /// because a size that is a table is a size that can differ and a size that is a constant cannot; <b>contiguity still is one</b> — names and gates fall out of the entry's position, so a
        /// block cannot reopen later in the set, which is the one thing <c>LevelSet.Load</c> refuses a file
        /// for. Set from the entry's <b>position</b> where <see cref="Design.Music"/> is set on each design,
        /// and the asymmetry is not an oversight: a theme is written into the level <i>file</i>, so it has to
        /// be a property of the design, while a block is written into the <i>set</i>, which is built from
        /// positions.
        /// </summary>
        private static readonly (string Name, int Size)[] BLOCKS =
        {
            //THE CAMPAIGN IS SEVEN CHAPTERS (#1387, the owner's ruling of 2026-11-28 and 2026-12-19): the seven scenes
            //he chose for v1.0, in the order they stood in among the fourteen. The first CAMPAIGN_BLOCKS rows are the
            //campaign and the rows after them are the Extras, in the order THEY stood in: WriteLevelSet names those in
            //the set's "extras", and LevelSet.Load refuses a campaign block behind an Extras one.
            //THE MEADOW IS TEN AGAIN (#649): #603's three sheets made it thirteen, and the owner cut the three
            //levels he named. Every block is ten once more; the table stays a table for #295's reason.
            ("The Meadow", 10), ("The Coil", 10), ("The Tower", 10),
            //THE SILHOUETTES STAND BETWEEN the Tower's violet dusk and the Reveal's cavern (#491): the night the light
            //ramp was missing between the two, under the aurora.
            ("The Silhouettes", 10),
            ("The Reveal", 10),
            //THE BIG TOP AND THE ARCADE CLOSE IT, and the Arcade's last level is the campaign's last word
            //(CampaignRules.WouldCompleteCampaign). Which of the seven comes where by difficulty is #1263's to decide.
            ("The Big Top", 10), ("The Arcade", 10),

            //THE EXTRAS: the chapters of the scenes v1.0 does not use. The notes below are about the order they were
            //given as part of the fourteen, which is the order they keep among themselves.
            ("The Gallery", 10),
            ("The Quarry", 10),
            //THE ORDER AFTER THE QUARRY IS THE OWNER'S OF 2026-10-05: the Nebula and the Eruption stood side by side and
            //read as the same chapter twice - two dark, epic, heavy skies in a row - and the campaign should climb from
            //the gentle to the epic while it keeps stepping back to something lighter or different, a hard chapter
            //followed by a breather. Measured by LevelGen's own figures (standing groups, shots a group, the best single
            //shot's share), the hard ones are the Quarry, the Arcade and the Eruption, and the breathers after them are
            //the Grid's puzzles, the Big Top's small hanging pieces and the Spectrum's dawn. So: the Quarry's moon, the
            //Grid's machine, the Nebula's void, the circus tent's lights between the void and the volcano, the
            //Eruption, and then the old ending untouched - the Spectrum's dawn, the Arcade's night, the Mirage's dream
            //(which kept the campaign's last word until #1387, #420). The Tower is where the Prism arrives (PRISM_FROM)
            //and holds the Cut's lesson level (CUT_LESSON), and the Quarry ends on Colossus. The gates are a function of
            //position (MinStarsAt) and a save survives by file.
            //(The Grid had been inserted eleventh by #420 and the Big Top twelfth by #690.)
            ("The Grid", 10), ("The Nebula", 10), ("The Eruption", 10),
            ("The Spectrum", 10), ("The Mirage", 10),
        };

        /// <summary>
        /// How many of <see cref="BLOCKS"/>' rows are the campaign (#1387): the rows after them are the Extras, written
        /// into the set's <c>extras</c>. An Extras level carries no unlock gate (it is always open) and is given the same
        /// rules, par and file as it had in the campaign of fourteen, so its board key does not change; it is the game
        /// that sends nothing for it.
        /// </summary>
        private const int CAMPAIGN_BLOCKS = 7;

        /// <summary>
        /// The block the Prism arrives with (#1273, the owner's ruling of 2026-11-30: the first chapter of tall levels),
        /// written into the set as <c>prismFrom</c>. By name, as <see cref="CUT_LESSON"/> is: it was the fourth block's
        /// number until #1387 took the Gallery out from in front of it.
        /// </summary>
        internal const string PRISM_FROM = "The Tower";

        /// <summary>How many levels the block called <paramref name="name"/> holds: what <c>Main</c> cuts its arrays by.</summary>
        internal static int SizeOf(string name)
        {
            foreach ((string block, int size) in BLOCKS)
                if (block == name) return size;

            throw new InvalidOperationException($"No block is called '{name}' (CampaignSet.BLOCKS)");
        }

        /// <summary>
        /// The Cut's <b>lesson level</b> (#692, the owner's ruling of 2026-12-09), by its design's name: the Cut arrives on
        /// it (<c>LevelSet.CutChargesAt</c>), so its card comes up there. <b>Chosen by <c>--cuts</c></b>, for the level
        /// where a cut pays wherever it lands: on the Pagoda nine strikes in ten free at least 111 of its 724 balls and
        /// the typical one 224, where the Tower's other tall levels have strikes that free a handful (Pylon's weak strike
        /// 4, Lean's 22, Column's 6). Named and not placed: a level moved in the order takes its lesson with it. The
        /// logic tests refuse a lesson level whose weak strike frees under a tenth of the cluster, so a redrawn Pagoda
        /// cannot quietly stop paying.
        /// </summary>
        internal const string CUT_LESSON = "Pagoda";

        //THE BLOCKS' THEMES (#194). A block's music is named on every level of it, so the music changes
        //when the chapter does and not when the level does - see Design.Music for what naming it buys and what
        //leaving it null used to cost. Named after the block rather than after the piece because that is the
        //thing being decided: if a block's music is ever changed it is changed HERE, once, and not ten times.
        //
        //EVERY CHAPTER ITS OWN FAMILY SINCE #486, about ten recordings each, on the owner's word: "I like how
        //the desert chapter plays several versions of the soundtrack - I would like this for the other
        //chapters too, ideally around ten tracks per chapter." A name here is a FAMILY in Game/Music - the
        //files whose names start with it - and each level of a chapter plays the family's recording at its place
        //in it (#1200). The Coil's Ember with its five punk variations was the model (#483 confirmed that
        //chapter as the reference point). Until #486 five pieces stood against twelve blocks and seven assignments
        //were reprises argued one by one (the Quarry's Pulse bookend, the Nebula's night jazz over the void,
        //the Arcade closing on the piece the Meadow opened with, the Spectrum's coda form, the Eruption's and
        //the Mirage's tally arguments); the argument that held the set at five - a composition being its own
        //work and a desktop to render it on - went with local generation, which is free.
        //
        //Four chapters keep the piece they had, each the only chapter on it now, and gained variations in its
        //register: the Gallery's Mural (the set's syncopated piece, log drum and marimba - afrobeat, highlife,
        //kora, desert blues around it), the Coil's Ember (the rock ballad and the punk set, plus stoner, surf,
        //rockabilly and garage), the Tower's Bohemia (the Dorian statement with strings and brass - marches,
        //accordion, hurdy-gurdy and a jig beside it) and the Reveal's Nocturne (night jazz - trip-hop, bossa,
        //vibes, noir). Pulse, the original eurodance piece, goes to THE GRID alone: it is the one chapter built
        //out of arithmetic and this is the one piece that sounds like a machine dancing, which the old comment
        //here already called the only defensible reprise. Seven families are new and named for the place
        //rather than the piece: the Meadow's BLOOM (positive and melodic, its own at last - #449), the
        //Quarry's LUNAR (spacious and slow), the Nebula's NEBULA (synthwave and the cosmos), the Eruption's
        //MAGMA (heat, weight and drums), the Spectrum's SKYLINE (a city waking: house, disco, funk), the
        //Arcade's NEON (outrun, chiptune, electro) and the Mirage's MIRAGE (the dream). The briefs are in each
        //recording's sidecar in Research/AI-Music; the masters live outside the repository (see its README).
        //If the ear disagrees with a family, it is one constant here and a folder of files. Every level of the
        //set is a design since #849 rebuilt the hand-drawn Colossus, so every level's music is pinned here.

        internal const string MUSIC_RINGS = "bloom";
        internal const string MUSIC_GALLERY = "mural";
        internal const string MUSIC_COIL = "ember";
        //The Tower plays NEBULA (#1270): the owner gave each of v1.0's seven scenes its music on 2026-11-30, the Mountains
        //the family the Nebula chapter was written for, and that chapter, an Extras one since #1387, plays it too.
        //Summit, the Tower's from #280 (bohemia's generated variations read as brass-band folk, a dechovka, to the owner
        //on every mountain level), went to the Aurora: see MUSIC_SILHOUETTES
        internal const string MUSIC_TOWER = "nebula";
        internal const string MUSIC_REVEAL = "nocturne";
        internal const string MUSIC_QUARRY = "lunar";
        internal const string MUSIC_NEBULA = "nebula";
        internal const string MUSIC_VOLCANO = "magma";
        internal const string MUSIC_ARCADE = "neon";
        internal const string MUSIC_SPECTRUM = "skyline";
        //THE GRID'S PULSE (#824): the original eurodance piece and nine dance variations around it. The owner heard
        //the chapter as "sometimes awful and unpleasant", and measured against the desert's ember eight of the nine
        //were tuneless, thin in the mid range or hissing above 6 kHz; they were rendered again on ember's model - a
        //lead line the ear can follow, carried in the mid range, the drive in the arrangement rather than in hats and
        //sub bass - keeping the family's dance styles, with piano house in the place of big room. Vector and the bare
        //pulse stayed as they were.
        internal const string MUSIC_GRID = "pulse";
        internal const string MUSIC_MIRAGE = "mirage";

        //THE BIG TOP'S OWN FAMILY (#690), in Colossus's style on the owner's word: the eurodance Pulse it played when
        //#292 named it the reference (the Grid has that family itself since #486), with a carnival colour over the
        //groove - a calliope hook, a merry-go-round organ, music-box arpeggios - and deliberately no oompah brass,
        //the dechovka the owner turned away twice (#264, #280).
        internal const string MUSIC_BIGTOP = "bigtop";

        //THE SILHOUETTES PLAY SUMMIT (#1270), the family the Mountains had: the owner's assignment of 2026-11-30. The
        //chapter's own puppet family (#558, #732: shadow-puppet theatre under the northern lights) he dropped whole
        //the day before, and its recordings left the game with this line.
        internal const string MUSIC_SILHOUETTES = "summit";

        //WHAT EACH CHAPTER'S BALLS ARE MADE OF. A property of the block exactly as the music is — the
        //material changes when the chapter does and not when the level does — and stated once per block here
        //so a block's ten designs cannot drift apart.
        //
        //Since #272's eight styles landed there are ten materials, and since #295 made the Eruption the
        //tenth chapter every material has a home; the four chapters after it wear four of them a second time
        //(ice, wool, metal, porcelain) — the
        //material is as strong a chapter marker as the scene and the piece of music. Each is placed where
        //it works rather than where it sounds good: two of the eight are scene-bound for reasons measured
        //in their own issues, and both are placed accordingly.
        //
        //The vinyl beach ball is back in the campaign since #295 — the Eruption took the lava its
        //entry always said the volcano had the better claim on — and the Coil wears the vinyl (#1322; the Big
        //Top did from #690). It is
        //still also what everything unauthored draws — the map editor, the Testbed, the front end's own
        //preview, and any level that says nothing.
        //
        //The costs are all measured against the same control and are under "Ball rendering" in
        //docs/rendering.md. Only the bubble is dearer than the vinyl it replaces (about 10 % of a
        //frame at 4K-class fill); every other style here is cheaper, so this table is close to free
        //and in places a saving — which is why the densest chapters can carry what they carry.

        /// <summary>
        /// <b>The Meadow — glass bubbles</b> (#258), and the one entry that predates the rest. The Meadow is
        /// where it goes because it is where a player starts: the game is called Bubble Shooter and its own 3D
        /// wordmark stands in the front end swept in glass, so a first chapter of anything else promises a
        /// different game from the one the title card just showed.
        /// <para>
        /// It is also the honest place for the one expensive style: the transparency costs about 10 % of a
        /// frame at 4K-class fill, and the opening block hangs the smallest clusters in the campaign — 385
        /// balls at the top of it, against the Quarry's 959.
        /// </para>
        /// <para>
        /// <b>A Meadow design hangs no brown beside black or orange</b> (#1194): the bubble's spots draw brown as a
        /// near-black ball with orange-brown dots, and in a cluster it reads as either of the two. The measurement is in
        /// "Decisions already measured" in <c>docs/rendering/ball-palette.md</c>, and <c>BubblePaletteTests</c> refuses
        /// a bubble level that hangs either pair.
        /// </para>
        /// </summary>
        internal const BallStyle BALLS_MEADOW = BallStyle.Bubble;

        /// <summary>
        /// <b>The Gallery — wound wool</b> (#311). The savanna is warm and golden and the block is ten drawn
        /// pictures; wool is the only soft material in the set, and a picture built out of yarn reads as
        /// something made by hand, which is what a wall of drawn symbols already is. It is also the gentlest
        /// step after the opening chapter's glass, which suited the second chapter's place on the ramp it stood in until
        /// #1387 made it an Extras chapter.
        /// </summary>
        internal const BallStyle BALLS_GALLERY = BallStyle.Wool;

        /// <summary>
        /// <b>The Coil — vinyl</b>, the owner's choice for v1.0 (#1322, 2026-12-06), made on a page that showed all ten
        /// styles on one level of the scene from the stand (Web). Until then polished marble (#305), chosen for
        /// <i>mass</i>: the block hangs everything on slender links, and stone made the slenderness alarming rather
        /// than merely thin.
        /// </summary>
        internal const BallStyle BALLS_COIL = BallStyle.Beach;

        /// <summary>
        /// <b>The Tower — frosted ice</b> (#307). Mountains, violet dusk, and a block whose layouts are deeper
        /// than the camera frames. Ice is the obvious material for the altitude, and the one whose read is
        /// light carried <i>through</i> the ball — which the mountains' low sun behind a tall cluster gives it
        /// more of than any other chapter.
        /// </summary>
        internal const BallStyle BALLS_TOWER = BallStyle.Ice;

        /// <summary>
        /// <b>The Reveal — cut gems</b>, the owner's choice for v1.0 (#1322, 2026-12-06), made on a page that showed
        /// all ten styles on one level of the scene from the stand (Spring). Until then polished marble (#419), after
        /// the owner found that a beach ball and a cave do not go together, and on the argument that the block's
        /// statement is its payoff (a thing hidden inside another thing), so the material should stay quiet, which
        /// ruled the gem out. Seeing the ten side by side, he chose the gem.
        /// </summary>
        internal const BallStyle BALLS_REVEAL = BallStyle.Gem;

        /// <summary>
        /// <b>The Quarry — anodised metal</b> (#306). A quarry on the moon is a chapter about extracted ore,
        /// and this is the style whose colour <i>is</i> its reflectance — thirteen alloys rather than thirteen
        /// mirrors. The scene matters and not just the theme: metal goes flat on a bright featureless dome
        /// because a mirror ball has nothing to reflect but a gradient, and the moon's lit surface and hard
        /// shadow give it something. It is also the cheapest style in the set on the densest block in the
        /// campaign, which is not a coincidence worth wasting.
        /// </summary>
        internal const BallStyle BALLS_QUARRY = BallStyle.Metal;

        /// <summary>
        /// <b>The Nebula — plasma orbs</b> (#309). Deep space is where a style whose colour lives entirely in
        /// emission belongs: the dome contributes nothing, so a material that makes its own light is the only
        /// one that gains from being out there rather than merely surviving it. It is also the one style that
        /// is <i>alive</i> without anything happening, which is the right note for the chapter the campaign
        /// now ends on.
        /// <para>
        /// Note the inverse trap: the metal must NOT go here. A mirror in deep space reflects nothing and every
        /// ball comes out a flat coloured circle, which is the same fault #258 measured on the film.
        /// </para>
        /// </summary>
        internal const BallStyle BALLS_NEBULA = BallStyle.Plasma;

        /// <summary>
        /// <b>The Eruption — molten crust</b> (#295, from #310's own hand-over sentence). The volcano is the
        /// scene the style was designed for: dark crusted balls whose glowing seams read as cooling lava over
        /// the one backdrop where the ground itself glows, under the darkest dome (9), where an emissive
        /// material is the block's whole light. It also serves the block's statement literally — the glow is
        /// the load, and on these balls the glow is drawn as seams in dark crust.
        /// </summary>
        internal const BallStyle BALLS_VOLCANO = BallStyle.Lava;

        /// <summary>
        /// <b>The Arcade — anodised metal</b>, the owner's choice for v1.0 (#1322, 2026-12-06), made on a page that
        /// showed all ten styles on one level of the scene from the stand (Cabinet). The neon city is the one scene
        /// that carries its own point lights, which gives a mirror finish signs to reflect (the Nebula's entry says
        /// what metal does with nothing to reflect). Until then cut gems (#308), for facets that catch the street's
        /// colours.
        /// </summary>
        internal const BallStyle BALLS_ARCADE = BallStyle.Metal;

        /// <summary>
        /// <b>The Spectrum — crackled porcelain</b> (#312). This block sweeps one hue family through a whole
        /// level, so it wants the material that shows a hue best, and a deep glaze over a body is exactly
        /// that: the colour sits under a coat rather than on a surface, which is what makes a single family
        /// read as a range instead of as one flat note. The city at dawn is cool and hard, and so is this.
        /// </summary>
        internal const BallStyle BALLS_SPECTRUM = BallStyle.Porcelain;

        /// <summary>
        /// <b>The Mirage — crackled porcelain again</b>, and it is the table's <b>first reprise</b> (#325).
        /// Ten styles against eleven chapters ends the one-each era by arithmetic, so the only decision left
        /// is which one comes back, and this block decides it differently from every other entry above:
        /// <b>the choice is made against the two ball KINDS, not against the scene</b>.
        /// <para>
        /// Neither special takes the level's material — the granite ignores the tint outright and the clear
        /// glass has no dye in it — so a Mirage level is its style standing next to two things that are not
        /// it, and the style's whole job here is to be told apart from both. The glaze wins that twice: it is
        /// the deepest colour in the set (the tint sits <i>under</i> a coat rather than on a surface), which
        /// is the widest gap there is from a ball with no colour at all; and it is the most <i>worked</i>
        /// surface in the set — fired, glazed, crazed — against the one material in the game that has not
        /// been worked at all. Clear, coloured, and rough: three readings, no two alike.
        /// </para>
        /// <para>
        /// <b>What each of the others would have done instead is why this is not simply the leftover.</b> The
        /// bubble is the trap in one word: a level of transparent film with a transparent KIND in it says
        /// nothing at all. The ice is the same trap softened. The marble is the mirror image — a stone style
        /// beside a stone kind, and the rock's own header says its separation from a grey marble is its
        /// ROUGHNESS, which is exactly the distinction a marble level spends. The plasma and the lava make
        /// their own light, and the dream is already full of luminous orbs breathing through the murk
        /// (<c>docs/scenes.md</c>), so the cluster would sink into the backdrop. The metal is the documented
        /// inverse trap from the Nebula's entry — the dream replaces the sky with a slow marbled flow and a
        /// mirror ball in it reads as a smear. The wool and the gem would both have served; the glaze serves
        /// better on the second half, where matte-against-matte (wool) and facet-against-fleck (gem) are the
        /// two comparisons the granite is hardest to win.
        /// </para>
        /// </summary>
        //ICE for the Grid (#420), the owner's pick of the three reprises offered, and the argument is the
        //scene's light: the backdrop is black, the rig is cool cyan-blue, and a translucent ball refracting
        //that rig is the closest thing this game has to a hologram. The Tower wears the same material under
        //a violet dusk over mountains, which is far enough away that neither chapter reads as the other.
        internal const BallStyle BALLS_GRID = BallStyle.Ice;

        internal const BallStyle BALLS_MIRAGE = BallStyle.Porcelain;

        //WOOL FOR THE BIG TOP, the owner's choice for v1.0 (#1322, 2026-12-06), made on a page that showed all ten
        //styles on one level of the scene from the stand (Chandelier, since redrawn). Until then vinyl (#690), the circus's own ball,
        //the one a seal balances, a toy under the tent's warm spots.
        internal const BallStyle BALLS_BIGTOP = BallStyle.Wool;

        //MARBLE FOR THE SILHOUETTES, the owner's choice for v1.0 (#1322, 2026-12-06), made on a page that showed all
        //ten styles on one level of the scene from the stand (Key). Until then wool (#491), chosen by photograph when
        //the levels were black figures to be read as cut-outs: on the Fish, wool alone made the black shape one
        //silhouette, where the glazed, faceted and gored styles put a highlight on every black ball. The chapter's
        //levels are forms now, not likenesses (the owner's rule of 2026-12-05), and he chose the marble seeing the ten
        //side by side.
        internal const BallStyle BALLS_SILHOUETTES = BallStyle.Marble;

        /// <summary>
        /// Rewrites the set that orders the levels — since #194 as the <b>blocks of the <see cref="BLOCKS"/>
        /// table</b> rather than one flat ramp of fourteen, six of them since #207 added the desert, seven
        /// since #182 appended the Nebula, and ten since the Arcade, #253's Spectrum and #295's Eruption.
        /// <b>The three flat sheets open the campaign (#603), Colossus closes the Quarry, and the campaign closes on its last
        /// block's finale</b> — the campaign-complete celebration rides the campaign's last entry and moves with
        /// it: Colossus's until #182, Garland's then (the owner moved the last word deliberately), Globe's,
        /// Turbine's at #253, Globe's again since #300 put the two cities in day order, Cairn's from #420 and Weave's
        /// since #1387, when the Mirage left the campaign for the Extras.
        /// <para>
        /// <b>Every entry is a design</b> since #849 rebuilt Colossus, the one level this tool used to leave alone
        /// (hand-drawn, its file authored and only its entry placed here), so every level's rules, scene, music and
        /// material are stated by its design. The arrays are the blocks in play order and an entry's position
        /// runs on across them: the campaign's seven, then the Extras' seven (#1387), each block an array of its own, so
        /// the order of the blocks is the order of the arguments — the owner's reorder of 2026-10-05 was a reorder of
        /// arguments (see <see cref="BLOCKS"/>, which must agree).
        /// </para>
        /// <para>
        /// The printout is grouped by block, because the block boundaries are the thing that has to be checked
        /// by eye: a block that is not one scene, one dome and one theme is the defect this whole change can
        /// have, and no gate anywhere refuses it.
        /// </para>
        /// </summary>
        internal static LevelSet WriteLevelSet(params Design[][] blocks)
        {
            LevelSet set = new() { Name = "Bubble Shooter 3D", PrismFrom = PRISM_FROM, Extras = new List<string>() };
            for (int b = CAMPAIGN_BLOCKS; b < BLOCKS.Length; b++) set.Extras.Add(BLOCKS[b].Name);

            bool cutTaught = false;

            //Positions run on from one array to the next, so the block name and the unlock gate fall out of the
            //same two position functions for every entry
            List<string> parSources = new();
            foreach (Design[] block in blocks)
                foreach (Design d in block)
                {
                    int index = set.Levels.Count;

                    //The par (#1045) of the level as written, the file the game will load: ParTime plays it. Never of the
                    //position, so a level moved in the order keeps its par and its board
                    int? par = ParTime.Of(Path.Combine(LevelEmitter.OutDir, d.File), d.File, out string parSource);
                    if (par == null) Console.WriteLine($"  WARNING {d.File}: no par ({parSource}), so no time bonus and no four stars");
                    parSources.Add(parSource);

                    set.Levels.Add(new LevelSetEntry
                    {
                        File = d.File,
                        Name = d.Name,
                        Block = BlockNameAt(index),
                        Shots = d.Shots,
                        CeilingStep = d.CeilingStep,
                        WildcardEvery = d.WildcardEvery,
                        //No gate on an Extras level: every one of them is open (LevelSet.Load refuses one that has a price)
                        MinStars = InCampaign(index) ? MinStarsAt(index) : null,
                        Par = par,
                        Teaches = d.Name == CUT_LESSON ? LevelSet.TEACHES_CUT : null,
                    });
                    cutTaught |= d.Name == CUT_LESSON;
                }

            //A renamed or dropped lesson level would take the Cut out of the whole campaign without a word
            if (!cutTaught) throw new InvalidOperationException($"No design is named '{CUT_LESSON}', the Cut's lesson level (CUT_LESSON)");

            string path = Path.Combine(LevelEmitter.OutDir, LevelSet.DefaultFileName);
            set.Save(path);

            //Read back through the game's own validating loader, which is the only thing that can say the
            //set is well formed — it is what refuses a zero budget or a level that names no file
            LevelSet loaded = LevelSet.Load(path);

            Console.WriteLine();
            Console.WriteLine($"=== {LevelSet.DefaultFileName}: {loaded.CampaignCount} levels in {loaded.CampaignBlockCount} blocks,"
                              + $" and {loaded.Count - loaded.CampaignCount} in {loaded.BlockCount - loaded.CampaignBlockCount} Extras blocks ===");
            for (int i = 0; i < loaded.Count; i++)
            {
                if (BlockAt(i).Start == i)
                    Console.WriteLine($"  --- {(loaded.IsExtra(i) ? "Extras block" : "block")} {loaded.BlockNumberInPart(i)}/{loaded.BlockCountInPart(i)}"
                                      + $" '{loaded.BlockName(i) ?? "unnamed"}' {DescribeBlock(loaded, i)}");

                int gate = loaded.Levels[i].MinStars.GetValueOrDefault();

                string teaches = loaded.Levels[i].Teaches == LevelSet.TEACHES_CUT ? ", teaches the Cut" : "";
                Console.WriteLine($"  {i + 1,2}. {loaded.DisplayName(i),-12} {loaded.DescribeRules(i)}{teaches} ({parSources[i]})"
                    + (gate > 0 ? $", unlocks at {gate} star(s)" : loaded.IsExtra(i) ? ", always open" : ", open from the start"));
            }

            //The set as the game will read it, handed back for the sag gate — which is priced off each
            //entry's own budget and ceiling step as the set states them, the numbers the game will play.
            return loaded;
        }

        /// <summary>
        /// The block the entry at <paramref name="index"/> belongs to — its name, its first entry's index and
        /// its size. A walk over <see cref="BLOCKS"/>' cumulative sizes rather than a division, since #295's
        /// five-level Eruption ended the era of equal blocks (and #369 restored it without restoring the
        /// assumption); contiguity is still by construction. It throws
        /// rather than wrapping if the catalogue outgrows the table: a set whose last block silently reopened
        /// the first one is a file <c>LevelSet.Load</c> refuses, and finding that out here is cheaper.
        /// </summary>
        private static (string Name, int Start, int Size) BlockAt(int index)
        {
            int start = 0;

            foreach ((string name, int size) in BLOCKS)
            {
                if (index < start + size) return (name, start, size);
                start += size;
            }

            throw new InvalidOperationException(
                $"entry {index + 1} falls past the {BLOCKS.Length} stated blocks ({start} entries); add an "
                + "entry to BLOCKS for every group the catalogue grows by");
        }

        /// <inheritdoc cref="BlockAt"/>
        private static string BlockNameAt(int index) => BlockAt(index).Name;

        /// <summary>Whether the entry at <paramref name="index"/> falls in one of the first <see cref="CAMPAIGN_BLOCKS"/> blocks.</summary>
        private static bool InCampaign(int index)
        {
            int end = 0;
            for (int b = 0; b < CAMPAIGN_BLOCKS; b++) end += BLOCKS[b].Size;

            return index < end;
        }

        /// <summary>
        /// One block's scene, dome, theme and ball style, read off the <b>level files the game will actually load</b> rather
        /// than off the designs that wrote them — which is the only reading that can catch the failure worth
        /// catching here. A block whose five levels disagree is reported as a disagreement rather than silently
        /// summarised from the first of them: it is not a thing any gate refuses, and the whole of #194 is that
        /// the five agree.
        /// </summary>
        private static string DescribeBlock(LevelSet set, int first)
        {
            string scene = null, music = null, balls = null;
            int sky = -1;
            bool sameScene = true, sameSky = true, sameMusic = true, sameBalls = true;

            for (int i = first; i < Math.Min(first + BlockAt(first).Size, set.Count); i++)
            {
                Level level = Level.Load(Path.Combine(LevelEmitter.OutDir, set.Levels[i].File));

                string thisScene = level.Scene?.ToString() ?? "(none)";
                string thisMusic = level.Music ?? "(rotation)";

                //Absent and "beach" are the same thing to a reader, and the writer omits the field rather than
                //stating the default — so the two have to read alike here or forty blocks would report a
                //disagreement with themselves (#258).
                string thisBalls = BallStyles.ToName(level.Balls ?? BallStyle.Beach);

                if (scene == null) { scene = thisScene; sky = level.SkyDome; music = thisMusic; balls = thisBalls; }
                else
                {
                    sameScene &= thisScene == scene;
                    sameSky &= level.SkyDome == sky;
                    sameMusic &= thisMusic == music;
                    sameBalls &= thisBalls == balls;
                }
            }

            return $"{(sameScene ? scene : "MIXED SCENES")}, sky {(sameSky ? sky.ToString() : "MIXED")}"
                   + $", {(sameMusic ? music : "MIXED THEMES")}"
                   + $", {(sameBalls ? balls : "MIXED BALL STYLES")}";
        }

        /// <summary>
        /// The unlock ramp, a function of the entry's <b>position in the campaign</b> rather than of any design —
        /// which level a gate guards is a property of the order, and a design moved in the order should carry
        /// its new place's gate, not its old one. In the campaign's star currency (see
        /// <c>Prazsky.BS3D.Scoring.StarRating</c>): the opener is free, the second level asks only that
        /// something was cleared, and from the third on the ramp climbs <see cref="GATE_STARS_PER_LEVEL"/> stars a
        /// level, rounded down. A player who two-stars every level ahead of entry <i>i</i> holds <c>2i</c> against a
        /// gate of about <c>1.5(i − 1)</c>, so the road stays open with no replays and the margin grows as the campaign
        /// goes; a player scraping by on one-star clears goes back for a better one now and then.
        /// <para>
        /// <b>One and a half since #1045 (rules v2), two before.</b> Time in the score made four stars hard on purpose, and
        /// two stars a level is no longer a clear that is merely competent: the #1045 model rates a newcomer's clear 2.2
        /// stars on average (two stars on 77 % of the levels, one on 2 %), so a ramp of two a level left a newcomer 0.2 a
        /// level to spare and a short run of one-star clears would have walled the campaign. <c>Tools/ScoreSim</c> refuses a
        /// gate steeper than <see cref="GATE_STARS_PER_LEVEL"/> a level (GATE TOO STEEP), with the same reason.
        /// </para>
        /// </summary>
        private static int? MinStarsAt(int index) => index switch
        {
            0 => null,
            1 => 1,
            _ => (int)(GATE_STARS_PER_LEVEL * (index - 1)),
        };

        /// <summary>The stars a level the unlock ramp climbs by (#1045): <c>Tools/ScoreSim</c>'s limit, which states the reason.</summary>
        private const float GATE_STARS_PER_LEVEL = 1.5f;
    }
}
