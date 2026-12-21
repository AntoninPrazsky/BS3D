using BS3D.Online;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Myra.Graphics2D.UI;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Scoring;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using HorizontalAlignment = Myra.Graphics2D.UI.HorizontalAlignment;
using Label = Myra.Graphics2D.UI.Label;

namespace BS3D.Screens
{
    /// <summary>
    /// What Play opens: one part of the level set's entries (the campaign's, or the Extras' unfinished chapters', #1387) in
    /// <b>play order</b>, as a grid of tiles rather than a scrolling list (#91). A tile carries the number, the name and the player's stars (or the lock); what
    /// does <b>not</b> fit a tile — the entry's rules, a lock's arithmetic — moves to the one detail line
    /// under the grid, spoken for whichever tile the pointer or the focus cursor stands on. On the phone's layout (#1152) a
    /// side panel beside the grid takes the detail line's place and that of the boards plate, spoken for the selected tile,
    /// with the Play button a finger's first tap leaves the level to.
    /// <para>
    /// <b>One chapter to a page since #273, paged left and right</b>, where it used to be the whole campaign
    /// in one vertically scrolled grid. Ninety levels (#255) is over twenty rows of tiles behind one
    /// scrollbar; ten is two rows that fit the window with room to spare. The trade is deliberate and it is
    /// the reverse of #91's own reasoning — "the whole campaign at a glance" becomes "the whole chapter at a
    /// glance" — and it only became the better bargain because chapters (<c>LevelSetEntry.Block</c>, #184)
    /// did not exist when #91 was written. What the paging takes away, the chapter's own readout and the row
    /// of pips under the name give back: how far this chapter has got, and which of the others are finished.
    /// </para>
    /// <para>
    /// <b>A pager, not a strip of tabs</b> — nine clickable chapter <i>headers</i> is a row that stops being
    /// legible the day a set has twenty chapters, and "switch left and right" is a pager's gesture. The arrows
    /// wrap, so the far end of a part's seven chapters is three presses away rather than six, which is also why the pips
    /// have to be there: with wrapping, "where am I" is a question the arrows cannot answer.
    /// </para>
    /// <para>
    /// <b>But the pips are destinations as well as a readout since #348</b>, and that overturns half of the
    /// paragraph above. They were labels, on the argument that keeping them out of the pad's walk kept this
    /// page down to the ten tiles, the two arrows and Back. The owner's verdict is that seeing exactly which
    /// pip you want and still having to page five times to reach it is the worse bargain — so each is built
    /// over <c>MenuTile</c> like the arrows are, and the walk is that much longer. What the objection above
    /// still gets right, and what this does not touch, is that they stay <i>pips</i>: a mark each, not a row
    /// of chapter names, so the row is as legible at twenty chapters as at eleven.
    /// </para>
    /// <para>
    /// <b>An unchaptered set is still one grid</b> — the page it was before #273, four tiles to a row inside
    /// the scroller. A set naming no blocks has every entry in a run of one (see <c>LevelSet.BlockRange</c>),
    /// so paging it would deal ninety chapters of a single level each. Every other block-aware corner of the
    /// game is gated on <c>HasBlocks</c> for the same reason and this is the same gate.
    /// </para>
    /// <para>
    /// A locked entry is shown rather than hidden, because a gate the player cannot see is a campaign that
    /// appears to simply end — and a locked <i>chapter</i> is likewise still a page, with its levels carrying
    /// the same treatment and its readout saying what opens it. It is a page rather than a jump straight into
    /// the first level because a campaign is a list the player chooses from — and because the alternative,
    /// showing it only when the set has more than one entry, makes the flow depend on the data and surprises
    /// the player the day a second level is authored.
    /// </para>
    /// </summary>
    internal sealed class LevelSelectPage : MenuPage
    {
        /// <param name="game">The host.</param>
        /// <param name="extras">Which part of the set the page lists (#1387): the campaign's levels, or the Extras'
        /// unfinished chapters.</param>
        public LevelSelectPage(BS3DGame game, bool extras) : base(game)
        {
            _extras = extras;
        }

        /// <summary>
        /// Whether this is the picker of the <b>unfinished chapters</b> (#1387, <see cref="ExtrasCopy"/>): the same page over
        /// the set's Extras part, reached from Extras. What differs is what the owner's ruling says of those levels:
        /// <list type="bullet">
        /// <item>the explanation stands over the tiles where the campaign's star total stands, so it is read before a
        /// level is chosen;</item>
        /// <item>every level is open (<c>CampaignRules.IsLevelUnlocked</c>), so no lock is ever written, and the page opens
        /// on the first of them rather than on a frontier they do not have;</item>
        /// <item>no board is shown, asked for or offered: no plate, no Leaderboard button, no places in the panel
        /// (<see cref="Boards"/>);</item>
        /// <item>the chapter's readout counts no stars: a star earned here is shown on its level and counted nowhere.</item>
        /// </list>
        /// </summary>
        private readonly bool _extras;

        //The entries the page lists: the first, how many, and one past the last
        private int PartFirst { get { Game.LevelPartRange(_extras, out int first, out _); return first; } }
        private int PartCount { get { Game.LevelPartRange(_extras, out _, out int count); return count; } }
        private int PartEnd { get { Game.LevelPartRange(_extras, out int first, out int count); return first + count; } }
        private bool InPart(int level) => level >= PartFirst && level < PartEnd;

        /// <summary>Whether the page shows the online boards at all: the campaign's picker with online scores on.</summary>
        private bool Boards => !_extras && Game.Online.Enabled;

        //The tile: wide enough for the longest shipped name in the small face with room to spare, tall
        //enough for the number, the name and the star row without crowding — in the menu's 2160p design
        //units, resolved at build time like every other size here.
        //⚠ SMALLER SINCE #472, and the reason is the page's own question. The backdrop hangs the level the
        //cursor is on (#405) and the owner could not see it: a column of 440×300 tiles through the middle of
        //the frame answers "what does this level look like?" behind the widgets asking it. The tile still
        //has to carry the number, the name and the star row without crowding, which is what stops this
        //going smaller still.
        //⚠ AND THE TYPE INSIDE IT HAS TO BE SUMMED AGAINST IT (#496). #472 shrank this box from 300 to 210 and
        //kept the type - a 124 number over two 58 lines, 252 units in 186 of inside - so the star row was cut
        //off the bottom of every tile, the one line the page exists to show. The type is sized to the box now
        //(see BuildTile); change either figure and redo that sum.
        //⚠ AND TALLER AGAIN SINCE #684, by one line: the player's best score under the stars. It could not join the
        //star row: at Fit's floor that row has 195 units of room, which already refused "Locked · 236 ★" at 279 (#496),
        //and four stars and a score are longer still. So it is a fourth line, and the box grew by that line and its
        //gap. The band grew with it, and the preview's lowest rows sit a little further behind the plate
        //(photographed at 1600x900 and 3840x1600); PREVIEW_LIFT was left alone, since at 2.4:1 the glass top is
        //already at the frame's edge.
        private const int TILE_WIDTH = 330;
        private const int TILE_HEIGHT = 260;

        //The gap between the tile's four lines (three until #684), in design units, fitted like every other gap on the page
        private const int TILE_LINE_GAP = 4;

        //Four to a row was cut for a column that scrolled; a chapter of ten wants FIVE, which is two full rows
        //and no scrollbar (#273). The tile itself was re-checked against the wider grid and kept: nothing about
        //a name got longer, and five of these plus the plate's padding still fit the design width at 5:4, which
        //is the narrowest shape a window here is likely to take.
        //And WIDER rows with the smaller tiles (#472): the same ten entries in fewer, shorter rows is what
        //turns the block from a column through the frame into a band along the bottom of it.
        private const int TILE_COLUMNS = 6;
        private const int CHAPTER_COLUMNS = 5;

        /// <summary>
        /// What the page needs around the grid — the heading with the star total, the detail line, the Back
        /// button and the plate's padding — so the scroller only ever gives up what those actually take. The
        /// chaptered page carries more above the grid (the pager row with the chapter's readout in it, and the
        /// pips) and therefore reserves more; both are sums of the figures below them and not guesses.
        /// </summary>
        //How far the band sits off the bottom of the frame (#472). Enough that it reads as a band rather
        //than as something falling off the edge, and no more - every unit of it is cluster the player
        //cannot see.
        private const int PLATE_BOTTOM_MARGIN = 60;

        //How much higher the cluster is asked to ride while this page is up, as a fraction of the frame's
        //half-height (BackdropScreen.FramingLift). Enough to clear the band below it; more would push the
        //island's own top out of the frame, which is the other half of what a preview has to show.
        private const float PREVIEW_LIFT = 0.42f;

        //The page's own factor on top of the menu scale (#496). The menu scales by HEIGHT (MENU_DESIGN_HEIGHT), so
        //this page kept the same share of the frame's height at every aspect - 62 % of it in the chapter view when #496
        //measured it at 1920x1080 and at 3840x1600 alike - and on the owner's 2.4:1 monitor that share read as a
        //tall, narrow block with the preview squeezed above it: "lower and less wide, and more of the map
        //would show". So the page's geometry - tiles, pips, arrows, spacing, the header's width - shrinks by
        //16:9 over the frame's aspect, clamped: exactly 1 at 16:9 and 16:10 (#472's layout untouched), 0.74 at
        //2.4:1. Fonts are the menu's and do not shrink, which is why a tile's HEIGHT is not fitted (see BuildTile).
        private const float FIT_ASPECT = 16f / 9f;
        private const float FIT_FLOOR = 0.7f;

        private int Fit(int designUnits)
        {
            //Not on the panel's layout (#1152): the fit keeps a wide monitor's preview clear above a lower, narrower band,
            //and on a phone the band and the panel take the screen's whole height anyway, where the width the fit would
            //take off is a finger's (a tile 14.4 mm across in the X300 Ultra's layout rather than 11.7)
            if (_panelMode) return Math.Max(1, designUnits);

            Microsoft.Xna.Framework.Graphics.Viewport viewport = Game.GraphicsDevice.Viewport;
            float aspect = viewport.Height > 0 ? viewport.Width / (float)viewport.Height : FIT_ASPECT;
            float fit = Math.Clamp(FIT_ASPECT / aspect, FIT_FLOOR, 1f);
            return Math.Max(1, (int)MathF.Round(designUnits * fit));
        }

        private const int LIST_SURROUNDINGS = 700;

        //⚠ CHAPTER_SURROUNDINGS HOLDS ONLY WHILE THE PAGER'S HEADER IS NO TALLER THAN AN ARROW OVER ITS SHOULDER. The row is
        //as tall as the taller of the two, and the arrow's is 250 on a monitor (the slab's 160, a gap of 10 and the prompt's
        //line of 80, which it keeps whichever hand is showing). The header is the heading's 124, the scene's line lifted
        //under it (SCENE_SUBTITLE_GAP) and the readout's 58: 242 at 16:9 and 236 at 2.4:1, where the gaps are fitted. A
        //header over 250 grows the row and needs the growth here, on a monitor alone: the panel's arrow over its shoulder
        //is taller still (PANEL_ARROW_SIZE's 205, the gap and the prompt at the enlarged body's 108), and reserving room the
        //phone's row does not take cut the grid's scroller by a few pixels, which fitted the page at 1.31x rather than the
        //menus' 1.33x and put its targets under PHONE_TARGET's 9 mm (#1380, measured).
        private const int CHAPTER_SURROUNDINGS = 1010;

        //Between the pager's lines' boxes (the chapter's name, its scene and the readout), in design units (fitted). The
        //scene's line is then lifted towards the name by its own margin (SCENE_SUBTITLE_GAP)
        private const int HEADER_GAP = 8;

        //Between the heading's baseline and the tops of the scene's capitals, in design units (fitted). The owner (#1380,
        //2026-12-17): the scene belongs to the chapter's name, and with the stack's one gap it stood further from the name
        //than from the readout under it, since Anton's line boxes hold the heading's descent and a band over the scene's
        //capitals that a box gap adds to. So the two are set by their ink: a third of the scene's capitals (80 x 0.571),
        //under half of what the readout stands below the scene, and still clear of the heading's one descender, the tail
        //of THE QUARRY's Q, 7.5 units under its baseline.
        private const int SCENE_SUBTITLE_GAP = 16;

        //The scene a chapter is played in, under the chapter's name (#1380, the owner: the name heads the page and the scene
        //is its subtitle, "Aurora" under THE SILHOUETTES). The display face at the body's size, 80 under the heading's
        //124, in the shade under the heading's white and above the dim readout beneath it. Not FontBody itself: an
        //enlarged interface sets that at the front end's 108 (#1052), too near the heading to read as a subtitle.
        private const int SCENE_SUBTITLE_SIZE = 80;

        //The chapter arrows: a square slab either side of the name, big enough that the triangle inside it reads
        //at the same weight as the heading beside it. A visible affordance is the point — the page is
        //mouse-first for most players, and a left/right key nobody can see is not discoverable.
        //
        //NOT fitted, and the triangle is a shape sized to the heading (#847): it was Inter's ◀ in FontStars, the
        //menu's unfitted 140 units, on a Fit(ARROW_SIZE) plate, so at 2.4:1 the plate shrank to 118 and the glyph did
        //not — its ink, placed by the font's metrics, stood off the plate down and to the right (photographed at
        //3840×1600, the owner's "the grey backing under the arrows is smaller than the arrows"). #539's pips had
        //the same fault. The triangle is ARROW_OF_CAP of the heading's capitals, and plate and triangle are both
        //font-bound now, so the margin round it is the same at every aspect.
        private const int ARROW_SIZE = 160;

        //Between the arrows and the chapter's name, in design units (fitted)
        private const int PAGER_SPACING = 20;

        //The chapter arrow's triangle against the heading's capitals beside it: a little taller, since a triangle has
        //less ink than a capital of its height (1.2 x 53 px at 3840x1600 is 64; Inter's glyph was 75 and overflowed)
        private const float ARROW_OF_CAP = 1.2f;

        //A pip's clickable square (#348). It has to hold the mark: a box smaller than what is inside it does not
        //clip it — Myra lets it overflow — so the plate the player sees and the rectangle the mouse hits stop
        //being the same thing, silently (at 74 they sat about half a pip apart, #539). The mark is a drawn shape
        //since #847, PIP_DOT across and centred, and both are fitted, so the margin round it is the same at every
        //aspect; the rest of the square is target size.
        private const int PIP_SIZE = 112;

        //The pip's mark across, in design units (#847): the owner found Inter's ●/○ in FontStars "needlessly huge"
        //(a 64 px ring on a 111 px plate at 3840x1600). A drawn ring keeps its hole at any size, so the two states
        //stay apart at a fraction of that: 27 px at 3840x1600 (Fit(50) is 37 units there), 21 px on a 1600x900 window.
        private const int PIP_DOT = 50;

        //The name and its readout sit in a block of FIXED width, so the arrows stand in the same place on
        //every chapter. Without it "The Coil" and "The Spectrum" would shift them, and paging would read as
        //the buttons jumping about under the pointer. Wide enough for the readout line, which is the longer
        //of the two. On the panel's layout (#1152) it is what the grid's width leaves beside the two arrows instead,
        //so the pager, the pips and the tiles stand as one column: 1304 units, over the 1120 Fit's floor gives it.
        private const int CHAPTER_HEADER_WIDTH = 1600;

        //THE PHONE'S LAYOUT (#1152): on a screen that draws the interface larger (BS3DGame.UiScale > 1, a phone held close),
        //the level the finger chose stands in a side panel right of the band - its name, its stars and best, its rules or
        //its lock, its boards' #1s and the player's places on them, and a Play button - and a finger's first tap on a tile
        //selects it (PickerTap) rather than starting it, so a level's rules and boards are seen before it starts. The phone
        //is wide (2.2:1 on the X300 Ultra) and the band left both sides empty (the owner, 2026-11-18: "use the space at the
        //sides rather than scrolling"). A monitor keeps the page as it was: no panel, the detail line, the click that plays.
        //
        //The panel's content width, in design units: the level's name in the heading face and the boards' lines beside their
        //names, with the band beside it inside FIT_ROOM of a 2.2:1 screen (89 % of the X300 Ultra's width, measured)
        private const int PANEL_WIDTH = 960;

        //Between the band and the panel, and between the panel's lines, in design units
        private const int PANEL_GAP = 48;
        private const int PANEL_LINE_GAP = LevelCard.LINE_GAP;

        //Between the panel's two boards, and under them to the status row: more than between a board's own two lines, so
        //each reads as a pair under its name
        private const int PANEL_BOARD_GAP = 24;

        //The Play button's height, and on the panel's layout the footer's beside it (Back, the Leaderboard), in design units:
        //a finger's target of about 9 mm on the X300 Ultra (182 px at its 1.33x, 2.8 in over 1440 rows; 181 measured), where
        //a button sized by its line and padding is 7.3 mm
        private const int PLAY_HEIGHT = 205;

        //The chapter arrows on the panel's layout: 9 mm squares on the X300 Ultra where ARROW_SIZE's are 7
        private const int PANEL_ARROW_SIZE = 205;

        //The pips on the panel's layout: as wide as the grid's width shares out between them (117 units each when a page
        //held fourteen chapters, as it did until #1387 split the set in two parts of seven), never under PIP_SIZE nor over
        //PIP_TOUCH_MAX, and taller than they are wide - fourteen 9 mm squares were 2550 px, more than the band's whole
        //width, so a finger gets the height the column has to spare instead (3.8 mm
        //squares on the X300 Ultra before, 5.1 by 6.9 mm after, in its layout on the desktop). Their marks stay PIP_DOT.
        private const int PIP_TOUCH_HEIGHT = 158;
        private const int PIP_TOUCH_GAP = 8;
        private const int PIP_TOUCH_MAX = 240;

        //A marked tile's asides (#1152): the lock's price and the hollow stars on its inverted slab, where the plate's dim
        //grey and STAR_EMPTY would read at under 3:1 against near-white
        private static readonly Color SELECTED_ASIDE = new(104, 104, 104);

        //One pip per chapter: filled for a chapter whose every level is cleared, hollow otherwise, and the one
        //being shown is the bright one. Two orthogonal bits, each read at a glance, and no hue — emphasis here
        //is brightness (see the palette comment in BS3DGame.Menu.cs). A chapter still locked is deliberately
        //not a third state: the tiles inside it and its own readout line both say so, and a third brightness
        //on a small mark would not survive being looked at. Drawn (PipGlyph, #847): a font's ● and ○ had to be
        //set in the menu's largest face to be told apart at all, and sat off-centre on their plates.

        //The tiles' widgets, kept so the writing pass can put the live state onto them: which entries the star
        //total has unlocked moves between two showings of this page (a level was just cleared), and which
        //LEVELS a tile shows at all moves when the chapter turns — while the tree itself is only rebuilt on a
        //resize. Cleared and refilled by BuildTree, since a rebuild makes new widgets.
        private readonly List<Button> _tiles = new();
        private readonly List<Label> _tileNumbers = new();
        private readonly List<Label> _tileNames = new();
        private readonly List<Label> _tileStarsEarned = new();
        private readonly List<Label> _tileStarsRest = new();
        private readonly List<Label> _tileScores = new();
        private readonly List<PipGlyph> _pips = new();
        private Label _chapterName, _chapterScene, _chapterLine, _totalStars, _detail;

        //The level each tile SLOT is currently showing, -1 for a slot this chapter does not reach (chapters
        //need not be the same length, so the grid is built for the longest and the surplus tiles are hidden).
        //Everything the tiles do goes through this rather than through arithmetic on the chapter's first index:
        //a tile's click, its state and its detail line then all read the same one answer.
        private int[] _slotLevel = Array.Empty<int>();

        //Where each chapter starts, in play order. Walked once per tree rather than per turn — the set does not
        //change while the game runs, and BlockRange walks the run on every call by design.
        private int[] _chapterStart = Array.Empty<int>();

        private bool _chaptered;

        //Which chapter is shown, and whether anything has chosen it yet. The page is held for the life of the
        //game, so this survives leaving and coming back — deliberately: the frontier below is the OPENING
        //guess, not the answer every time. A player who paged back to chapter 2 and played a level should come
        //back to chapter 2, not be thrown to the end of the campaign for having got that far.
        private int _chapter;
        private bool _chapterChosen;

        //Which slot the detail line is speaking for, -1 for none. Held so a MouseLeft can tell "the pointer
        //left the tile being described" from "the pointer left a tile the focus cursor had already replaced".
        private int _detailSlot = -1;

        //The leaderboard button (#547) and the level it opens: the last UNLOCKED level the pointer or the cursor rested
        //on, kept when the cursor moves off the grid onto the button itself — which is the only way a pad reaches it
        private Button _boardButton;
        private Label _boardLabel;
        private int _boardLevel = -1;
        private const int FOOTER_BUTTON_WIDTH = 490;
        private const int FOOTER_GAP = 20;

        //The online boards of that level beside the band (#684), the result page's plate on the result page's side: this
        //month and all time, the top OnlineSession.RESULT_BOARD_ROWS of each and the player's own place. The band is
        //MEASURED rather than summed - its widest row (the pager or the pips, whichever the chapter count makes wider)
        //sets it, and at 16:9 that leaves less either side than the result page's board needs: so where the board does
        //not fit beside a centred band THE BAND MOVES LEFT, by what the board
        //needs and no more. Only where it would not fit even then is it narrowed, and under its floor it is not there -
        //a board laid across the tiles is worse than the Leaderboard button alone. Not fitted: a board is font-bound,
        //and the fonts are the menu's (BoardView's "Nobody is on this board yet" in the body face wants ~700 units).
        //And CENTRED in the strip right of the band (#701's rule, the result page's): the same free width towards the
        //band and towards the edge, where a margin capped at 150 units had leaned it right on a wide screen. BOARD_WIDTH is
        //what it is up to 16:9; on a wider display it grows with the room (#934, BoardLayout.Ceiling), as the result page's does.
        private const int BOARD_WIDTH = 780;
        private const int BOARD_MIN_WIDTH = 520;
        private const int BOARD_MIN_EDGE_MARGIN = 24;
        private const int BOARD_BAND_GAP = 40;
        private const int BOARD_PADDING = 56;
        private const int BOARD_SECTION_GAP = 40;
        private const int SIGNAL_GAP = 22;

        private Panel _boardsPlate;
        private Label _boardsHeading, _boardsStatus;
        private OnlineSignal _boardsSignal;
        private BoardView _boardMonth, _boardAllTime;

        //The level the plate shows, the pair of requests for it and what has come back. One pair on its way at a time:
        //a pointer swept along a row asks for the tile it comes to rest on, not for every tile it crossed, and the
        //online client's one worker never queues behind requests nobody is still waiting for
        private int _boardsLevel = -1;

        //The level the lines were last written for: on the panel's layout the selected one, which may have moved on while the pair
        //for the one before it is still on its way
        private int _boardsWrittenFor = -1;
        private int _boardsFrontier = -1;
        private bool _boardsStale = true;
        private int _boardsMonthTicket = -1, _boardsAllTimeTicket = -1;
        private BoardReply _boardsMonthReply, _boardsAllTimeReply;

        //A level's board key is read off its file and hashed; the set does not change while the game runs, so once each
        private readonly Dictionary<int, LevelIdentity> _identities = new();

        //What the tree was built for besides the menu's layout size, which is the HEIGHT (#684's review): the window's
        //width - the band's shift, the board's width and whether it is there at all are worked out from it, and so is
        //Fit - and whether online scores were on, which decides the plate and the Leaderboard button. A window made
        //narrower with its height kept, or the switch turned in Settings, would otherwise leave the old tree up: the
        //plate laid across the tiles, or a plate of empty boards for a feature the player had turned off.
        private int _builtWidth = -1;
        private bool _builtOnline;

        //The entry the focus cursor stands on, as the host last said. Kept for one job: a chapter turn has to
        //re-read the nav entries (a different chapter is a different set of playable tiles) and the cursor must
        //stay where it was, which means naming the button it was on.
        private Button _focused;

        //Whether the tree stands with the side panel (#1152): the phone's layout, built where the interface is drawn larger
        //than its design (BS3DGame.UiScale > 1) and the set has levels. Decided per tree, as the boards plate is.
        private bool _panelMode;

        //The level the panel speaks for, -1 for none, and whether it was open when chosen (asked every frame by the boards,
        //where IsLevelUnlocked walks the set). The tile showing it is the MARKED one, inverted (SELECTED_BRUSH), the slot
        //below; -1 where it is on no tile of the chapter showing.
        private int _selected = -1;
        private bool _selectedUnlocked;
        private int _markedSlot = -1;

        //The panel's level card (its caption, name, stars, best and rules) and Play, written by WritePanel
        private LevelCard _card;
        private Button _playButton;
        private Label _playLabel;

        //The selected level's two boards (online only): the month's and all time's, each the player's place over the board's
        //#1 and their score, with the boards' status row beside the signal (the plate's own _boardsStatus and _boardsSignal)
        private Widget _panelPlaces;
        private PanelBoard _panelMonth, _panelAllTime;

        /// <summary>One board's lines in the side panel (#1152): the player's place, the board's #1 and the #1's score.</summary>
        private sealed class PanelBoard
        {
            public Label You, Leader, LeaderScore;
        }

        //Play's Enabled followed the selection off or onto a locked level: the pad's walk collects enabled entries only,
        //so it is collected again on the next Update rather than from inside the host's highlight pass that selected it
        private bool _navStale;

        //How wide the band and the panel stand side by side, in pixels at the layout the tree was built for: what
        //BS3DGame.FitPage has to fit across the screen (RequiredWidth), since the measure it takes counts heights
        private int _rowWidth;

        protected override Widget BuildTree()
        {
            _tiles.Clear();
            _tileNumbers.Clear();
            _tileNames.Clear();
            _tileStarsEarned.Clear();
            _tileStarsRest.Clear();
            _tileScores.Clear();
            _pips.Clear();
            _detailSlot = -1;
            _focused = null;
            _markedSlot = -1;
            _navStale = false;
            _playButton = null;
            _panelPlaces = null;
            _boardsSignal = null;
            _boardsStatus = null;

            int count = PartCount;

            _builtWidth = Game.GraphicsDevice.PresentationParameters.BackBufferWidth;
            _builtOnline = Boards;

            //Before anything is sized: Fit answers differently on the panel's layout
            _panelMode = Game.UiScale > 1f && count > 0;

            //A chaptered set pages; anything else is the one grid it always was. Blocks are the same gate every
            //other block-aware corner of the game reads, and for the same reason: a set naming none has as many
            //runs as it has levels.
            _chaptered = count > 0 && Game.CampaignHasBlocks;

            _chapterStart = _chaptered ? FindChapterStarts() : Array.Empty<int>();
            _chapter = _chapterStart.Length == 0 ? 0 : Math.Clamp(_chapter, 0, _chapterStart.Length - 1);

            VerticalStackPanel page = MenuColumn();

            if (_chaptered) page.Widgets.Add(BuildPagerRow());
            else page.Widgets.Add(ScreenHeading("LEVEL"));

            if (_chaptered && _chapterStart.Length > 1) page.Widgets.Add(BuildPips());

            //The campaign's star total: the currency the locks below are weighed in, so the number to compare
            //their price against is on the same screen. Named in words since #273, because the chapter's own
            //readout above it now states a star figure too and the two must not be mistaken for each other.
            //Inter, for the glyph.
            //On the panel's layout (#1152) it heads the panel instead, opposite the level's number (BuildPanel): still on
            //the screen the prices are, and its line and margin went to the tiles, whose number the enlarged interface sets
            //at the front end's size
            _totalStars = new Label
            {
                Font = FontSmall,
                TextColor = BS3DGame.MENU_TEXT_DIM,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = ScaledThickness(0, 0, 0, 26),
            };
            //The unfinished chapters' picker has no star total: its place is the explanation's (#1387, ExtrasCopy.LEAD), two
            //lines as wide as the tiles, in the body's colour because it is to be read, not glanced at
            if (_extras)
            {
                _totalStars.TextColor = BS3DGame.MENU_TEXT_BODY;
                _totalStars.Wrap = true;
                _totalStars.Width = Scaled(_panelMode ? PANEL_WIDTH : GridWidth(count));
                _totalStars.TextAlign = _panelMode ? FontStashSharp.RichText.TextHorizontalAlignment.Left
                    : FontStashSharp.RichText.TextHorizontalAlignment.Center;
                _totalStars.VerticalSpacing = ProseLeading;
            }

            if (!_panelMode) page.Widgets.Add(_totalStars);

            if (count == 0)
            {
                //A missing or broken set is not fatal anywhere else either — the game falls back to the
                //built-in cluster — so the picker offers that rather than an empty grid and no way forward.
                //Not the unfinished chapters' page, which is offered only by a set that names some
                _slotLevel = Array.Empty<int>();
                if (!_extras) page.Widgets.Add(MenuButton("Built-in level", () => Game.StartGameAt(0)));
            }
            else
            {
                page.Widgets.Add(BuildGrid(count));
            }

            //The one detail line (#91): the rules a tile has no room for, spoken for the tile under the
            //pointer or under the focus cursor. A fixed height, so the page does not jump as it fills and
            //empties — and since #539 a fixed WIDTH too, the grid's own, so it cannot jump sideways either:
            //without one the line was measured at its text's extent, and a beyond-reach tile's sentence ran
            //past the grid and widened the whole plate under the pointer (photographed at 3840×1600). The
            //height is NOT fitted: FontSmall is the menu's unfitted 58 units, and Fit(70) at 2.4:1 was 52 —
            //the line drew into the Back button below it. Whatever still will not fit the width is cut with an
            //ellipsis rather than let overflow, the same choice as clipping over a widening page - the one character,
            //not FontStashSharp's default of three full stops (#806)
            //Not on the panel's layout (#1152), where the panel says all of it and more, at the height the line took
            _detail = _panelMode ? null : new Label
            {
                Font = FontSmall,
                TextColor = BS3DGame.MENU_TEXT_DIM,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlign = FontStashSharp.RichText.TextHorizontalAlignment.Center,
                AutoEllipsisMethod = FontStashSharp.RichText.AutoEllipsisMethod.Character,
                AutoEllipsisString = "…",
                Width = Scaled(GridWidth(count)),
                Height = Scaled(70),
                Margin = ScaledThickness(0, 13, 0, 13),
            };
            if (_detail != null) page.Widgets.Add(_detail);

            //The online boards of the level last looked at (#547), beside Back rather than under it — the page is pulled
            //into a band and has no height to spare — and only while the player can see the boards. A button rather than
            //a key of its own, so the pointer, the arrows and the pad all reach it the way they reach everything else.
            //On the panel's layout both stand as tall as Play beside them (#1152), so the two plates end on one row of
            //finger-sized buttons.
            if (Boards)
            {
                HorizontalStackPanel footer = new() { Spacing = Scaled(FOOTER_GAP), HorizontalAlignment = HorizontalAlignment.Center };
                _boardButton = MenuButton("Leaderboard", OpenBoard, out _boardLabel);
                _boardButton.Width = Scaled(FOOTER_BUTTON_WIDTH);
                Button back = BackButton();
                back.Width = Scaled(FOOTER_BUTTON_WIDTH);
                if (_panelMode) _boardButton.Height = back.Height = Scaled(PLAY_HEIGHT);
                footer.Widgets.Add(_boardButton);
                footer.Widgets.Add(back);
                page.Widgets.Add(footer);
                ShowBoardButton();
            }
            else
            {
                _boardButton = null;
                Button back = BackButton();
                if (_panelMode) back.Height = Scaled(PLAY_HEIGHT);
                page.Widgets.Add(back);
            }

            //⚠ PULLED DOWN INTO A BAND rather than centred like every other page (#472). This is the one
            //page whose backdrop is part of the answer - it hangs the level the cursor is on - so the
            //widgets get the bottom of the frame and the cluster gets the rest. Every other page is centred
            //and stays so: they have nothing behind them the player is trying to read.
            Panel plate = Plate(page);
            plate.VerticalAlignment = VerticalAlignment.Bottom;
            plate.Margin = ScaledThickness(0, 0, 0, PLATE_BOTTOM_MARGIN);

            _boardsStale = true;

            //The phone's layout (#1152): the band and the panel side by side, the pair centred and as tall as the taller,
            //so the two plates read as one piece of furniture and their buttons end on one row. No boards plate: the
            //panel gives each board's #1 and the player's place on it, and the Leaderboard button opens the whole board.
            if (_panelMode)
            {
                _boardsPlate = null;
                plate.Margin = new Myra.Graphics2D.Thickness(0);
                plate.VerticalAlignment = VerticalAlignment.Stretch;

                Panel panel = BuildPanel();

                //Centred, not pulled down into a band with a margin under it: the pair takes the phone's whole height,
                //where the preview a monitor keeps clear above the band cannot be seen anyway, and the margin was 53 px of
                //the 1440 the page has to fit at the front end's size (#1052's rule)
                HorizontalStackPanel row = new()
                {
                    Spacing = Scaled(PANEL_GAP),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                row.Widgets.Add(plate);
                row.Widgets.Add(panel);

                _rowWidth = row.Measure(new Point(int.MaxValue / 2, int.MaxValue / 2)).X;

                return ScreenRoot(row);
            }

            _rowWidth = 0;

            int shift = 0;
            _boardsPlate = Boards && count > 0 ? BuildBoards(plate, out shift) : null;

            //Off-centre by the board's need, through the margin: a centred child is centred in what its margin leaves
            if (_boardsPlate != null) plate.Margin = new Myra.Graphics2D.Thickness(0, 0, 2 * shift, Scaled(PLATE_BOTTOM_MARGIN));

            return _boardsPlate != null ? ScreenRoot(plate, _boardsPlate) : ScreenRoot(plate);
        }

        /// <summary>
        /// The plate of online boards right of the band (#684), or null where the window leaves no room for it. Bottom-
        /// aligned with the band, so the two read as one row of furniture under the preview. <paramref name="shift"/> is
        /// how far left of centre the band has to stand to make that room, in pixels.
        /// </summary>
        private Panel BuildBoards(Panel band, out int shift)
        {
            shift = 0;

            int screen = Game.GraphicsDevice.PresentationParameters.BackBufferWidth;
            int bandWidth = band.Measure(new Point(int.MaxValue / 2, int.MaxValue / 2)).X;
            int padding = 2 * Scaled(BOARD_PADDING);
            int edgeFloor = Scaled(BOARD_MIN_EDGE_MARGIN);
            int sideFloor = Math.Max(Scaled(BOARD_BAND_GAP), edgeFloor);

            //The widest the board can be with the band pushed to the left edge's floor and the plate centred in what is
            //left right of it, the larger floor on both its sides
            int most = screen - bandWidth - edgeFloor - padding - 2 * sideFloor;
            if (most < Scaled(BOARD_MIN_WIDTH)) return null;

            //BOARD_WIDTH up to 16:9, and past it what the wider display adds (#934, "Boards" in BoardLayout)
            var presentation = Game.GraphicsDevice.PresentationParameters;
            int ceiling = BoardLayout.Ceiling(screen, presentation.BackBufferHeight, Scaled(BOARD_WIDTH),
                BoardView.FullWidth(FontSmall, Game.MenuFontPromptSmall, Scaled));
            int width = Math.Min(ceiling, most);
            int outer = width + padding;

            //Centred in the strip a centred band leaves (#701); where that strip is short, the band moves left and the
            //three gaps - left of the band, band to plate, plate to edge - share what is free alike
            int strip = (screen - bandWidth) / 2;
            int margin;
            if ((strip - outer) / 2 >= sideFloor)
            {
                margin = (strip - outer) / 2;
            }
            else
            {
                margin = Math.Max((screen - bandWidth - outer) / 3, sideFloor);
                int bandLeft = screen - bandWidth - outer - 2 * margin;
                shift = strip - bandLeft;
            }

            VerticalStackPanel stack = new() { Spacing = Scaled(10), Width = width, ClipToBounds = true };

            //Which level the boards are of: the plate follows the cursor, so unlike the result page's it has to say
            _boardsHeading = new Label { Font = FontBody, TextColor = BS3DGame.MENU_TEXT };
            stack.Widgets.Add(_boardsHeading);

            _boardMonth = new BoardView(FontBody, FontSmall, Game.MenuFontPromptSmall, Scaled, OnlineSession.RESULT_BOARD_ROWS, width);
            _boardAllTime = new BoardView(FontBody, FontSmall, Game.MenuFontPromptSmall, Scaled, OnlineSession.RESULT_BOARD_ROWS, width);
            _boardMonth.Root.Margin = ScaledThickness(0, BOARD_SECTION_GAP / 2, 0, 0);
            _boardAllTime.Root.Margin = ScaledThickness(0, BOARD_SECTION_GAP, 0, 0);
            stack.Widgets.Add(_boardMonth.Root);
            stack.Widgets.Add(_boardAllTime.Root);

            //The result page's status row (#683), whose signal moves while a board is on its way. It always holds its
            //line, as the boards' own lines do while they wait: the plate stands on the band's bottom edge, so anything
            //that changed its height would move its top under the pointer each time the cursor moved to another tile.
            //Only the failure wraps to a second line (at 1080p "The score server did not answer." is wider than the
            //plate), and a failure is a state the page stays in, not one it passes through between two tiles
            int signalSize = FontSmall.LineHeight;
            _boardsSignal = new OnlineSignal(signalSize);
            _boardsStatus = new Label
            {
                Font = FontSmall,
                TextColor = BS3DGame.MENU_TEXT_BODY,
                Width = width - signalSize - Scaled(SIGNAL_GAP),
                VerticalAlignment = VerticalAlignment.Center,
                Wrap = true,
                //Prose when it wraps, so at the prose leading (#806)
                VerticalSpacing = ProseLeading,
            };
            HorizontalStackPanel statusRow = new() { Spacing = Scaled(SIGNAL_GAP) };
            statusRow.Widgets.Add(_boardsSignal);
            statusRow.Widgets.Add(_boardsStatus);
            stack.Widgets.Add(statusRow);

            Panel plate = Plate(stack);
            plate.HorizontalAlignment = HorizontalAlignment.Right;
            plate.VerticalAlignment = VerticalAlignment.Bottom;
            plate.Padding = ScaledThickness(BOARD_PADDING, BOARD_PADDING);
            plate.Margin = new Myra.Graphics2D.Thickness(0, 0, margin, Scaled(PLATE_BOTTOM_MARGIN));
            plate.Visible = false;
            return plate;
        }

        #region The side panel (#1152)

        /// <summary>
        /// The side panel of the phone's layout: what a tile has no room for, for the level the finger chose — which level of
        /// the set it is, its name, its stars and best, its rules (or what keeps it locked), its boards' #1s and the player's
        /// places on them when online — and the Play button that starts it, at the foot, level with Back. Written by
        /// <see cref="WritePanel"/>.
        /// <para>
        /// A grid of three rows, the middle one taking whatever height the band beside it gives the pair, so Play stands at
        /// the plate's foot whichever level is shown and however many lines its rules or its lock take.
        /// </para>
        /// </summary>
        private Panel BuildPanel()
        {
            int width = Scaled(PANEL_WIDTH);

            Grid grid = new() { Width = width, VerticalAlignment = VerticalAlignment.Stretch };
            grid.RowsProportions.Add(new Proportion(ProportionType.Auto));
            grid.RowsProportions.Add(new Proportion(ProportionType.Fill));
            grid.RowsProportions.Add(new Proportion(ProportionType.Auto));

            //Which level of the set it is with the campaign's star total opposite (which the band gives up on this layout), its
            //name, stars, best and rules (or its lock, WritePanel): the card the pause stands beside its entries on the phone too
            //(The unfinished chapters' picker has no total to put there, #1387: its explanation stands under the card, where
            //the campaign's picker has the level's boards.)
            _card = new LevelCard(this, width, _extras ? null : _totalStars);
            VerticalStackPanel info = _card.Root;

            if (Boards) info.Widgets.Add(BuildPanelPlaces(width));
            else if (_extras)
            {
                _totalStars.Margin = ScaledThickness(0, PANEL_GAP, 0, 0);
                info.Widgets.Add(_totalStars);
            }

            Grid.SetRow(info, 0);
            grid.Widgets.Add(info);

            //Play, as tall as a finger's target and as wide as the panel; a locked level's is disabled, on the rest slab
            //rather than Myra's fallback for a disabled button, the hover's lighter one
            _playButton = MenuButton("Play", PlaySelected, out _playLabel);
            _playButton.Width = width;
            _playButton.Height = Scaled(PLAY_HEIGHT);
            _playButton.DisabledBackground = BS3DGame.MENU_BUTTON_BRUSH;
            _playButton.VerticalAlignment = VerticalAlignment.Bottom;
            Grid.SetRow(_playButton, 2);
            grid.Widgets.Add(_playButton);

            Panel plate = Plate(grid);
            plate.VerticalAlignment = VerticalAlignment.Stretch;
            return plate;
        }

        /// <summary>
        /// The selected level's two boards, each under its name: the player's place on it and, under that, its #1 and their
        /// score - the two figures the boards plate's rows give a player to measure a run against, where the panel has no
        /// room for the plate's five rows of each (the whole board is the Leaderboard button's). Then the status row the
        /// boards plate carries (loading, or the service not answering) with its signal.
        /// </summary>
        private Widget BuildPanelPlaces(int width)
        {
            VerticalStackPanel places = new() { Spacing = Scaled(PANEL_BOARD_GAP), Margin = ScaledThickness(0, PANEL_GAP, 0, 0) };

            //The boards' names in a column as wide as the wider of them, the lines beside them in what that leaves
            int gap = Scaled(PANEL_GAP);
            int names = (int)MathF.Ceiling(Math.Max(FontSmall.MeasureString(PickerCopy.PANEL_MONTH).X,
                FontSmall.MeasureString(PickerCopy.PANEL_ALL_TIME).X));
            int lines = width - names - gap;

            _panelMonth = AddPanelBoard(places, PickerCopy.PANEL_MONTH, names, lines, gap);
            _panelAllTime = AddPanelBoard(places, PickerCopy.PANEL_ALL_TIME, names, lines, gap);

            //The boards plate's status row (#683), as the plate builds it: it holds its line, and only the failure wraps
            int signalSize = FontSmall.LineHeight;
            _boardsSignal = new OnlineSignal(signalSize);
            _boardsStatus = new Label
            {
                Font = FontSmall,
                TextColor = BS3DGame.MENU_TEXT_BODY,
                Width = width - signalSize - Scaled(SIGNAL_GAP),
                VerticalAlignment = VerticalAlignment.Center,
                Wrap = true,
                VerticalSpacing = ProseLeading,
            };
            HorizontalStackPanel statusRow = new() { Spacing = Scaled(SIGNAL_GAP) };
            statusRow.Widgets.Add(_boardsSignal);
            statusRow.Widgets.Add(_boardsStatus);
            places.Widgets.Add(statusRow);

            _panelPlaces = places;
            return places;
        }

        /// <summary>
        /// One board in the panel: its name on the left, beside it the player's place in the boards' own "you" colour and
        /// under that the board's #1 with their score flush right. Every line holds its height while it is empty, so the
        /// panel does not move as the replies come in. A name too long for its line ends in an ellipsis rather than run
        /// into the score (High Scores' cells, #1004).
        /// </summary>
        private PanelBoard AddPanelBoard(VerticalStackPanel places, string name, int names, int lines, int gap)
        {
            Grid board = new() { ColumnSpacing = gap, RowSpacing = Scaled(PANEL_LINE_GAP) };
            board.ColumnsProportions.Add(new Proportion(ProportionType.Pixels, names));
            board.ColumnsProportions.Add(new Proportion(ProportionType.Pixels, lines));
            board.RowsProportions.Add(new Proportion(ProportionType.Auto));
            board.RowsProportions.Add(new Proportion(ProportionType.Auto));

            board.Widgets.Add(new Label { Text = name, Font = FontSmall, TextColor = BS3DGame.MENU_TEXT_BODY });

            PanelBoard panel = new()
            {
                You = PanelBoardLine(BS3DGame.BoardYouColor, HorizontalAlignment.Stretch),
                Leader = PanelBoardLine(BS3DGame.MENU_TEXT_BODY, HorizontalAlignment.Stretch),
                LeaderScore = PanelBoardLine(BS3DGame.MENU_TEXT_BODY, HorizontalAlignment.Right),
            };

            panel.You.Width = lines;
            Grid.SetColumn(panel.You, 1);
            board.Widgets.Add(panel.You);

            Grid leader = new() { Width = lines, ColumnSpacing = gap };
            leader.ColumnsProportions.Add(new Proportion(ProportionType.Fill));
            leader.ColumnsProportions.Add(new Proportion(ProportionType.Auto));
            leader.RowsProportions.Add(new Proportion(ProportionType.Auto));
            leader.Widgets.Add(panel.Leader);
            Grid.SetColumn(panel.LeaderScore, 1);
            leader.Widgets.Add(panel.LeaderScore);
            Grid.SetRow(leader, 1);
            Grid.SetColumn(leader, 1);
            board.Widgets.Add(leader);

            places.Widgets.Add(board);
            return panel;
        }

        /// <summary>A line of a board in the panel: one that fills its cell ends in an ellipsis where it would not fit.</summary>
        private Label PanelBoardLine(Color color, HorizontalAlignment alignment) => new()
        {
            Text = " ",
            Font = FontSmall,
            TextColor = color,
            HorizontalAlignment = alignment,
            AutoEllipsisMethod = alignment == HorizontalAlignment.Stretch
                ? FontStashSharp.RichText.AutoEllipsisMethod.Character
                : FontStashSharp.RichText.AutoEllipsisMethod.None,
            AutoEllipsisString = "…",
        };

        /// <summary>
        /// What the panel speaks for: the level, whether it is open, the backdrop's preview and the Leaderboard's level with
        /// it, and Play's Enabled. Writes neither the tiles nor the panel - <see cref="Select"/> does, and a chapter put up
        /// writes both itself.
        /// </summary>
        private void SetSelection(int level)
        {
            _selected = level;
            _selectedUnlocked = level >= 0 && Game.IsLevelUnlocked(level);

            //The backdrop hangs it and the boards are its, as a tile looked at always has (#405); never a locked one (#266)
            if (_selectedUnlocked)
            {
                Game.Backdrop?.RequestPreview(level);
                _boardLevel = level;
            }

            ShowBoardButton();

            if (_playButton != null && _playButton.Enabled != _selectedUnlocked)
            {
                _playButton.Enabled = _selectedUnlocked;
                _navStale = true;
            }
        }

        /// <summary>Makes <paramref name="level"/> the one the panel speaks for and writes the tiles and the panel, if it changed.</summary>
        private void Select(int level)
        {
            if (level < 0 || level == _selected) return;

            SetSelection(level);
            WriteTiles();
            WritePanel();
        }

        /// <summary>
        /// The level the panel speaks for when the levels <paramref name="first"/> to <paramref name="last"/> are written
        /// (<see cref="PickerTap.SelectionOnShow"/>): on every showing of the page and on a chapter turn. The one chosen
        /// before, while it is on them and has not been locked since; otherwise the frontier if it is on them, else the first.
        /// Set again even when it is kept, so its lock, Play and the Leaderboard button are read afresh.
        /// </summary>
        private void SelectOnShow(int first, int last)
        {
            if (!_panelMode) return;

            bool isOpen = InPart(_selected) && Game.IsLevelUnlocked(_selected);
            SetSelection(PickerTap.SelectionOnShow(first, last, Game.FirstUnfinishedLevel, _selected, _selectedUnlocked, isOpen));
        }

        /// <summary>
        /// The panel's lines for the selected level. A locked one is named and says what opens it; its stars stay hollow
        /// and it shows no best and no boards, so it hints at nothing ahead (#266). Called on a change only: a Label's
        /// Text setter re-measures.
        /// </summary>
        private void WritePanel()
        {
            if (_playButton == null || _selected < 0) return;

            int level = _selected;
            bool open = _selectedUnlocked;

            //A lock's arithmetic as prose where an open level's rules stand
            _card.Show(level, open, open ? null
                : Game.IsLevelBeyondReach(level)
                    ? PickerCopy.PanelSequence(Game.FirstUnfinishedLevel + 1, Game.LevelDisplayName(Game.FirstUnfinishedLevel))
                    : PickerCopy.PanelPrice(Game.LevelMinStars(level), Game.TotalStars));

            _playLabel.TextColor = open ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM;
        }

        /// <summary>What Play does: the selected level, if it is open. A locked one's Play is disabled; this is the guard behind it.</summary>
        private void PlaySelected()
        {
            if (_selected >= 0 && _selectedUnlocked) Game.StartGameAt(_selected);
        }

        /// <summary>
        /// The width the band and the panel take side by side (#1152), which <c>BS3DGame.FitPage</c> brings the page down to
        /// fit; nothing off the panel's layout.
        /// </summary>
        internal override int RequiredWidth => _panelMode ? _rowWidth : 0;

        /// <summary>
        /// The marked tile rests inverted (#1152), as a choice does on every page (<see cref="MenuPage.SELECTED_BRUSH"/>), so
        /// the host's highlight pass, which rests every entry it repaints, does not take the mark off it.
        /// </summary>
        internal override Myra.Graphics2D.IBrush EntryRestBrushFor(Button entry) =>
            _markedSlot >= 0 && _markedSlot < _tiles.Count && entry == _tiles[_markedSlot] ? SELECTED_BRUSH : EntryRestBrush;

        /// <summary>
        /// Paints the marked tile inverted, the pointer's and the cursor's brushes included, and gives the one marked before
        /// it back what the host's highlight pass gives an entry. After that pass, which lights the focused entry a step up
        /// the grey ramp: on the panel's layout the cursor's tile IS the marked one, and grey under the marked tile's dark
        /// type would not read.
        /// </summary>
        private void PaintMark(int previous)
        {
            if (previous >= 0 && previous < _tiles.Count && previous != _markedSlot)
            {
                //As BS3DGame.ApplyNavHighlight paints it: lit if the cursor stands on it, and while the cursor is up (the host
                //names a focused entry only then) no hover, or a pointer resting on the tile the cursor just left would light
                //it beside the focused one. A locked tile is drawn with its over brush (Myra's fallback for a disabled
                //button), so it keeps the hover's slab, the look every locked tile has.
                Button tile = _tiles[previous];
                bool cursorUp = _focused != null;
                Myra.Graphics2D.IBrush rest = cursorUp && tile == _focused ? BS3DGame.MENU_BUTTON_OVER_BRUSH : EntryRestBrush;

                tile.Background = rest;
                tile.OverBackground = cursorUp && tile.Enabled ? rest : BS3DGame.MENU_BUTTON_OVER_BRUSH;
            }

            if (_markedSlot >= 0 && _markedSlot < _tiles.Count)
            {
                //A locked tile is drawn with its over brush, Myra's fallback for a disabled one
                _tiles[_markedSlot].Background = SELECTED_BRUSH;
                _tiles[_markedSlot].OverBackground = SELECTED_BRUSH;
            }
        }

        #endregion

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            //A tree built for another width (the height rebuilds every page by itself) or another online switch
            if (IsActive && IsBuilt && TreeIsStale())
            {
                InvalidateTree();
                Game.RebuildPage(this, () => null);
                return;
            }

            //Play came on or went off with the selection (#1152): the walk is collected again, keeping the cursor where it is
            if (_navStale && IsActive && IsBuilt)
            {
                _navStale = false;
                Game.RefreshNavEntries(_focused);
            }

            //The boards plate, or on the panel's layout the panel's places (#1152)
            Widget boards = (Widget)_boardsPlate ?? _panelPlaces;
            if (boards == null) return;

            UpdateBoards();
            if (boards.Visible) _boardsSignal.Advance((float)gameTime.ElapsedGameTime.TotalSeconds);
        }

        /// <summary>
        /// Takes what has come back and, once nothing is on its way, asks for the level the cursor rests on now. Never
        /// waits: a slow board is a board that is late, not a page that is.
        /// </summary>
        private void UpdateBoards()
        {
            bool changed = TakeBoards();

            int wanted = BoardsLevel();

            if ((wanted != _boardsLevel || _boardsStale) && _boardsMonthTicket < 0 && _boardsAllTimeTicket < 0)
            {
                _boardsLevel = wanted;
                _boardsStale = false;
                _boardsMonthReply = _boardsAllTimeReply = null;

                LevelIdentity identity = IdentityOf(wanted);
                _boardsMonthTicket = Game.Online.RequestLevelBoard(identity, allTime: false, 0, OnlineSession.RESULT_BOARD_ROWS);
                _boardsAllTimeTicket = Game.Online.RequestLevelBoard(identity, allTime: true, 0, OnlineSession.RESULT_BOARD_ROWS);

                //A page asked for in the last minute is in the cache and is there at once
                TakeBoards();
                changed = true;
            }

            if (changed || BoardsShown != _boardsWrittenFor) WriteBoards();
        }

        /// <summary>
        /// The level the boards' lines stand under. The plate names its own (<see cref="_boardsHeading"/>), so it keeps the last
        /// answer until the next one is asked for; the panel's stand under the selected level's name (#1152) and are its or
        /// empty, never the board of the level chosen before it.
        /// </summary>
        private int BoardsShown => _panelMode ? BoardsLevel() : _boardsLevel;

        private bool TreeIsStale() =>
            _builtWidth != Game.GraphicsDevice.PresentationParameters.BackBufferWidth || _builtOnline != Boards;

        private bool TakeBoards()
        {
            bool taken = false;

            if (_boardsMonthTicket >= 0 && Game.Online.TryTakeLevelBoard(_boardsMonthTicket, out BoardReply month))
            {
                _boardsMonthReply = month;
                _boardsMonthTicket = -1;
                taken = true;
            }

            if (_boardsAllTimeTicket >= 0 && Game.Online.TryTakeLevelBoard(_boardsAllTimeTicket, out BoardReply allTime))
            {
                _boardsAllTimeReply = allTime;
                _boardsAllTimeTicket = -1;
                taken = true;
            }

            return taken;
        }

        /// <summary>
        /// The level whose boards the plate shows and the Leaderboard button opens: the last unlocked one the cursor rested
        /// on, and before it has rested on any, the frontier - the level the player is most likely about to play. Never a
        /// locked one (#266). Asked every frame, so the frontier is the one <see cref="Refresh"/> read, not a fresh walk.
        /// On the panel's layout (#1152) the selected level's, while it is open: the panel speaks for one level at a time.
        /// </summary>
        private int BoardsLevel() =>
            _panelMode ? (_selectedUnlocked ? _selected : -1)
            : _boardLevel >= 0 ? _boardLevel : _boardsFrontier;

        private LevelIdentity IdentityOf(int level)
        {
            if (level < 0) return null;
            if (_identities.TryGetValue(level, out LevelIdentity known)) return known;

            //A file that will not read is asked again next time rather than remembered as boardless
            LevelIdentity identity = Game.LevelIdentityOf(level);
            if (identity != null) _identities[level] = identity;
            return identity;
        }

        /// <summary>Writes the plate - only when something changed, because a Label's Text setter re-measures.</summary>
        private void WriteBoards()
        {
            //The plate, or the panel's places (#1152): neither for a locked level, nor before any level is chosen
            Widget boards = (Widget)_boardsPlate ?? _panelPlaces;
            int shown = _boardsWrittenFor = BoardsShown;
            boards.Visible = shown >= 0;
            if (shown < 0) return;

            //What has come back is another level's: this one's is asked for as soon as that pair is in (UpdateBoards)
            bool notYetAsked = shown != _boardsLevel;
            BoardPageBody month = notYetAsked ? null : _boardsMonthReply?.Page, allTime = notYetAsked ? null : _boardsAllTimeReply?.Page;
            bool waiting = notYetAsked || _boardsMonthTicket >= 0 || _boardsAllTimeTicket >= 0;

            //Nothing asked is a level without a board key (its file would not read) or a client that has gone offline
            //since the page was built; a reply without a page is the service not answering
            bool failed = !waiting && (month == null || allTime == null);

            if (_boardsPlate != null)
            {
                _boardsHeading.Text = PickerCopy.BoardsHeading(Game.LevelNumber(_boardsLevel), Game.LevelDisplayName(_boardsLevel));

                _boardMonth.Fill("THIS MONTH", BoardView.MonthName(month?.Month), month, month?.Me?.Rank ?? 0, month?.Total ?? 0);
                _boardAllTime.Fill("ALL TIME", BoardView.AllTimePeriod, allTime, allTime?.Me?.Rank ?? 0, allTime?.Total ?? 0);

                //"Nobody is on this board yet" is the answer of a board that came back empty, not of one still on its way
                if (month == null) _boardMonth.You.Text = " ";
                if (allTime == null) _boardAllTime.You.Text = " ";
            }
            else
            {
                WritePanelBoard(_panelMonth, month, waiting);
                WritePanelBoard(_panelAllTime, allTime, waiting);
            }

            //As prose (#855): the failure wraps at 1080p, and a wrapping label is never handed raw text. The single space
            //that holds the line's height comes back from the breaker as it is
            SetProse(_boardsStatus, waiting ? "Loading the boards…"
                : failed ? "The score server did not answer."
                : " ");
            _boardsSignal.Visible = waiting || failed;
            _boardsSignal.Show(waiting ? OnlineSignal.SignalMode.Working : OnlineSignal.SignalMode.Idle);
        }

        /// <summary>
        /// One board as the panel shows it (#1152): the player's place, with an ellipsis while the board is on its way and a
        /// dash where it did not come back (the status row under the boards says which), and the board's #1 with their
        /// score, empty until it has come and on a board nobody is on. The #1 is the first row of the page asked from the
        /// top, in the player's colour where it is theirs (as the plate's rows are) and dim for an unfinished attempt (#716,
        /// a row with no stars, which the service ranks under every clear).
        /// </summary>
        private void WritePanelBoard(PanelBoard panel, BoardPageBody board, bool waiting)
        {
            panel.You.Text = board != null
                ? PickerCopy.PanelPlace(board.Me?.Rank ?? 0, board.Total, board.Me is { Rank: > 0, Stars: 0 })
                : waiting ? "…" : "—";

            BoardEntryBody top = board?.Entries is { Count: > 0 } entries ? entries[0] : null;

            panel.Leader.Text = top != null ? PickerCopy.Leader(top.Name, top.Stars == 0) : " ";
            panel.LeaderScore.Text = top != null ? FontFigures.Tabular(ScoreText.Of(top.Score), FontSmall) : " ";

            Color colour = top == null ? BS3DGame.MENU_TEXT_BODY
                : board.Me is { Rank: > 0 } me && me.Rank == top.Rank ? BS3DGame.BoardYouColor
                : top.Stars == 0 ? BS3DGame.MENU_TEXT_DIM
                : BS3DGame.MENU_TEXT_BODY;
            panel.Leader.TextColor = panel.LeaderScore.TextColor = colour;
        }

        /// <summary>
        /// How wide the grid comes out, in design units: the tiles and the gaps between them as
        /// <see cref="BuildGrid"/> lays them out (the tile's width is fitted, the gap is fitted, #496). The
        /// detail line under the grid is cut to this so it can never widen the plate (#539).
        /// </summary>
        private int GridWidth(int count)
        {
            int columns = Math.Min(Math.Max(count, 1), _chaptered ? CHAPTER_COLUMNS : TILE_COLUMNS);
            return columns * Fit(TILE_WIDTH) + (columns - 1) * Fit(26);
        }

        /// <summary>
        /// The grid of tiles, in the scroller both shapes of the page keep. <b>The chaptered page does not
        /// scroll in practice</b> — ten tiles in two rows sit well inside what <see cref="CHAPTER_SURROUNDINGS"/>
        /// leaves, so no bar appears — but the scroller stays, because a chapter is as long as an author makes
        /// it and a set with thirty in one run must still be reachable. It costs nothing when it is not needed
        /// and it is what the pad's own scroll-into-view (#245) hangs off.
        /// </summary>
        private ScrollViewer BuildGrid(int count)
        {
            int columns = _chaptered ? CHAPTER_COLUMNS : TILE_COLUMNS;

            //Chapters need not be the same length, so the grid is built for the longest one and the surplus
            //tiles are hidden on the shorter ones. Building for the current chapter instead would mean a fresh
            //tree on every turn, where this page's whole design is a tree written onto rather than rebuilt.
            int slots = _chaptered ? LongestChapter() : count;

            _slotLevel = new int[slots];

            //Unchaptered, a slot IS a level and stays one; chaptered, the writing pass fills this in per turn.
            for (int i = 0; i < slots; i++) _slotLevel[i] = _chaptered ? -1 : i;

            Grid grid = new()
            {
                ColumnSpacing = Scaled(Fit(26)),
                RowSpacing = Scaled(Fit(26)),
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            for (int c = 0; c < columns; c++)
                grid.ColumnsProportions.Add(new Proportion(ProportionType.Auto));

            for (int i = 0; i < slots; i++)
            {
                if (i % columns == 0)
                    grid.RowsProportions.Add(new Proportion(ProportionType.Auto));

                Button tile = BuildTile(i);

                Grid.SetColumn(tile, i % columns);
                Grid.SetRow(tile, i / columns);
                grid.Widgets.Add(tile);
            }

            //The grid scrolls; the heading, the detail line and Back do not — a campaign is as long as it is,
            //and the way out of the page must not be the thing that scrolled off the bottom
            //A chapter's ten tiles are meant to stand whole (#1052): on a screen that draws the interface larger, the page is
            //laid out as much smaller as their scroller would otherwise cut
            return MenuScroll(grid, _chaptered ? CHAPTER_SURROUNDINGS : LIST_SURROUNDINGS, mustFit: _chaptered);
        }

        /// <summary>
        /// The pager: an arrow either side of a fixed-width block holding the chapter's name, the scene it is
        /// played in (#1380) and its own readout. The name is the page's heading — it stands where the generic
        /// "LEVEL" used to, since a chapter has a name of its own and two headings over one grid is one too many.
        /// </summary>
        private Widget BuildPagerRow()
        {
            _chapterName = new Label
            {
                Font = FontHeading,
                TextColor = BS3DGame.MENU_TEXT,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            //The scene the chapter is played in, its subtitle (#1380). One size is one atlas: on a monitor this is the body's
            //own size, an atlas the menus already hold
            SpriteFontBase sceneFont = Game.DisplayFontAt(Scaled(SCENE_SUBTITLE_SIZE));

            //Lifted under the name by what the stack's box gap would leave over SCENE_SUBTITLE_GAP between their ink: a
            //negative top margin, which Myra takes as it stands (its label is drawn that much higher, and takes that much
            //less of the stack), so the readout follows it up and the header is that much shorter
            int boxGap = Scaled(Fit(HEADER_GAP)) + (int)MathF.Round(SpaceBelowBaselineOf(FontHeading) + SpaceAboveCapsOf(sceneFont));
            _chapterScene = new Label
            {
                Font = sceneFont,
                TextColor = BS3DGame.MENU_TEXT_BODY,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Myra.Graphics2D.Thickness(0, Scaled(Fit(SCENE_SUBTITLE_GAP)) - boxGap, 0, 0),
            };

            //Where the chapter's position and its progress are stated — "Chapter 3 of 9 · 7 of 10 cleared ·
            //★ 22 of 30". Attached to the name rather than given a line of its own further down, because it is
            //a fact about THIS chapter and reads as one only next to the name it belongs to.
            _chapterLine = new Label
            {
                Font = FontSmall,
                TextColor = BS3DGame.MENU_TEXT_DIM,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            VerticalStackPanel header = new()
            {
                //On the panel's layout (#1152) what the grid leaves beside the arrows, so the pager is the grid's width
                Width = Scaled(_panelMode
                    ? GridWidth(PartCount) - 2 * (PANEL_ARROW_SIZE + PAGER_SPACING)
                    : Fit(CHAPTER_HEADER_WIDTH)),
                Spacing = Scaled(Fit(HEADER_GAP)),
                VerticalAlignment = VerticalAlignment.Center,
            };
            header.Widgets.Add(_chapterName);
            header.Widgets.Add(_chapterScene);
            header.Widgets.Add(_chapterLine);

            HorizontalStackPanel row = new()
            {
                Spacing = Scaled(Fit(PAGER_SPACING)),
                HorizontalAlignment = HorizontalAlignment.Center,
                //None under it on the panel's layout (#1152): its taller arrows' shoulder prompts already stand well under
                //the readout, and the 18 px went to the pips
                Margin = _panelMode ? new Myra.Graphics2D.Thickness(0) : ScaledThickness(0, 0, 0, 20),
            };

            //Aligned to the top, so the arrows' slabs stand level with the heading while the shoulders hang under them
            header.VerticalAlignment = VerticalAlignment.Top;

            //Added in the order the pad's list walk would step through them, left to right across the row as it is drawn.
            //What turns the chapter, under the two arrows (#799, #848): the pad's shoulders, nothing for the keyboard —
            //an arrow key beside an arrow only repeated it (the owner, 2026-10-12). The arrows never disable here - the
            //pager wraps - so neither does a prompt.
            row.Widgets.Add(ArrowWithShoulder(ChapterArrow(MediaGlyph.Symbol.Back, -1), PromptGlyph.PAD_LB));
            row.Widgets.Add(header);
            row.Widgets.Add(ArrowWithShoulder(ChapterArrow(MediaGlyph.Symbol.Play, 1), PromptGlyph.PAD_RB));

            return row;
        }

        /// <summary>
        /// One chapter arrow. Built over <c>MenuTile</c> like the level tiles are, so it is a real menu entry
        /// — same brushes, same click sound, same pad activation — around a triangle drawn as a shape
        /// (<see cref="MediaGlyph"/>, #847) and centred on the plate to the pixel: the display face carries no
        /// triangle, and Inter's, set in a font, was placed by the font's metrics rather than on its plate.
        /// </summary>
        private Button ChapterArrow(MediaGlyph.Symbol symbol, int direction)
        {
            int height = (int)MathF.Round(CapHeightOf(FontHeading) * ARROW_OF_CAP);
            MediaGlyph triangle = new(symbol, height, height);

            //A finger's size on the panel's layout (#1152); the triangle is the heading's, so it is the same on both
            int size = _panelMode ? PANEL_ARROW_SIZE : ARROW_SIZE;
            return Game.MenuTile(triangle, () => TurnChapter(direction), size, size);
        }

        /// <summary>
        /// The row of chapter pips — the campaign at a glance, which is what paging otherwise costs, and since
        /// #348 the way to <b>reach</b> a chapter rather than only to count them. They were plain labels: a
        /// readout beside two arrows, so the far end of an eleven-chapter campaign was five presses away even
        /// though the player could see exactly which pip they wanted.
        /// <para>
        /// Each is built over <c>MenuTile</c> the way <see cref="ChapterArrow"/> is, which is the whole of what
        /// makes it a real menu entry — the same brushes, the same click sound and the same pad activation, none
        /// of which a <c>Label</c> has. The label itself stays and stays in <c>_pips</c>: the writing pass fills
        /// or hollows it and marks the current one, and that has nothing to do with being clickable.
        /// </para>
        /// <para>
        /// A locked chapter is clickable like any other, deliberately — the arrows have always paged into one
        /// and its header says "locked · opens at N ★" when it holds nothing open, which is a better answer
        /// than a pip that refuses. What must not be reachable is a locked <i>level</i>, and that is the tiles'
        /// own gate (see <see cref="WriteTiles"/>), untouched here.
        /// </para>
        /// </summary>
        private Widget BuildPips()
        {
            //On the panel's layout (#1152) the pips share the grid's width out between them and stand taller than wide, a
            //finger's target as big as the row can give a part's seven of them (PIP_TOUCH_HEIGHT); elsewhere the square of #348
            int count = _chapterStart.Length;
            int gap = _panelMode ? PIP_TOUCH_GAP : Fit(18);
            int width = _panelMode
                ? Math.Clamp((GridWidth(PartCount) - (count - 1) * gap) / count, PIP_SIZE, PIP_TOUCH_MAX)
                : Fit(PIP_SIZE);
            int height = _panelMode ? PIP_TOUCH_HEIGHT : Fit(PIP_SIZE);

            HorizontalStackPanel row = new()
            {
                Spacing = Scaled(gap),
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            for (int c = 0; c < count; c++)
            {
                PipGlyph pip = new(Scaled(Fit(PIP_DOT)));

                _pips.Add(pip);

                //The index is captured per iteration, which is what makes seven pips seven destinations
                //rather than seven closures over the loop variable's last value.
                int chapter = c;

                //Fitted with its mark (#847): until the mark was drawn it was a 140-unit font glyph, and #539 had to
                //keep the square unfitted so the ring stayed on it. A drawn mark shrinks with its plate.
                row.Widgets.Add(Game.MenuTile(pip, () => GoToChapter(chapter), width, height));
            }

            return row;
        }

        /// <summary>
        /// Jumps straight to a chapter (#348). Everything after the assignment is <see cref="TurnChapter"/>'s
        /// and has to be: a different chapter is a different set of playable tiles, so the entries the pad
        /// walks are re-read, and the cursor is kept on what it stood on because the player has not gone
        /// anywhere. The two differ only in how the destination is arrived at — one steps and wraps, this one
        /// is told — so the guard against a single-chapter set is shared and the no-op case is caught here
        /// rather than costing a rebuild.
        /// </summary>
        private void GoToChapter(int chapter)
        {
            if (!_chaptered || _chapterStart.Length <= 1) return;
            if (chapter < 0 || chapter >= _chapterStart.Length || chapter == _chapter) return;

            _chapter = chapter;

            Button focused = _focused;

            ShowChapter();
            Game.RefreshNavEntries(focused);
        }

        /// <summary>
        /// One tile: the number loud, the name under it, the player's stars (or the lock's price), and since #684
        /// the player's best score at the bottom. Built over the host's <see cref="MenuPage.Game"/>.<c>MenuTile</c>, so it is a real menu
        /// entry — same brushes, same click sound, same pad activation — merely tile-shaped.
        /// <para>
        /// It is built for a <b>slot</b> and not for a level: which level the slot shows changes with the
        /// chapter, so every one of the three things a tile does — starting a level, describing it, saying
        /// whether it is locked — reads <see cref="_slotLevel"/> at the moment it is asked.
        /// </para>
        /// </summary>
        private Button BuildTile(int slot)
        {
            //THE SUM THAT HAS TO HOLD (#496): number + name + star row + score + three gaps <= TILE_HEIGHT minus
            //MenuTile's 12 + 12 of padding. 80 + 46 + 46 + 46 + 3 x 4 = 230 of 236, the six left for each size's own
            //rounding (the score line is #684's, and the box grew by exactly it and its gap).
            //It did not hold from #472 to #496 and nothing said so: Myra clips a stack that overflows its box, so
            //the LAST line - the stars - simply was not there. Heights only; Fit shrinks the gap, never the type.
            VerticalStackPanel content = new()
            {
                Spacing = Scaled(Fit(TILE_LINE_GAP)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };

            //The body size of the display face rather than the heading's: the number is what the player reads the
            //tile BY, but a heading-size numeral left no room for the rating under the name
            Label number = new()
            {
                Font = FontBody,
                TextColor = BS3DGame.MENU_TEXT,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            content.Widgets.Add(number);

            Label name = new()
            {
                Font = FontTile,
                TextColor = BS3DGame.MENU_TEXT_BODY,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            content.Widgets.Add(name);

            //Stars, the lock's price, or empty — written by the writing pass. Inter for the ★/☆ glyphs, which
            //the display face above does not carry.
            //
            //Two labels rather than one string, because since #139 a rating's earned run and its hollow
            //remainder are different colours — the tier's and the empty grey — and one Label is one colour.
            //The lock's price goes in the first and leaves the second empty: it is a sentence, not a rating.
            HorizontalStackPanel starRow = new() { HorizontalAlignment = HorizontalAlignment.Center };

            Label starsEarned = new() { Font = FontTile, TextColor = BS3DGame.MENU_TEXT_DIM };
            Label starsRest = new() { Font = FontTile, TextColor = BS3DGame.STAR_EMPTY };

            starRow.Widgets.Add(starsEarned);
            starRow.Widgets.Add(starsRest);
            content.Widgets.Add(starRow);

            //The player's own best score (#684), under the rating it earned - or empty, which still holds its line,
            //so every tile's number stands at the same height whichever of them has a score
            Label score = new()
            {
                Font = FontTile,
                TextColor = BS3DGame.MENU_TEXT_BODY,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            content.Widgets.Add(score);

            //The width fits, the HEIGHT does not: a tile's number over its name is font-bound, and the fonts are
            //the menu's - fitting the height clipped every name at 2.4:1 (photographed, #496)
            Button tile = Game.MenuTile(content, () => StartSlot(slot), Fit(TILE_WIDTH), TILE_HEIGHT);

            //⚠ ON THE PANEL'S LAYOUT THE SUM ABOVE DOES NOT HOLD (#1152): an enlarged interface sets FontBody at the front
            //end's 108 rather than 80 (#1052), 258 units of type and gaps in 236 of room, and the score line was cut off the
            //bottom of the second row's tiles (photographed in the phone's layout). The box grows to what it holds there.
            if (_panelMode)
                tile.Height = Math.Max(tile.Height ?? 0, FontBody.LineHeight + 3 * FontTile.LineHeight + 3 * content.Spacing
                    + tile.Padding.Top + tile.Padding.Bottom);

            //The pointer's half of the detail line; the focus cursor's half is NavFocusChanged. Leaving only
            //clears a description this tile still owns — the cursor may already have replaced it.
            //On the panel's layout (#1152) the pointer selects instead, unless the hand is a finger (PickerTap.HoverSelects:
            //a phone's touch moves no pointer, and the desktop's stand-in for it must answer as the phone does), and leaving
            //takes nothing back: the panel keeps speaking for the level last chosen, which Play starts.
            tile.MouseEntered += (_, _) =>
            {
                if (!_panelMode || PickerTap.HoverSelects(Game.PromptsForTouch)) ShowDetail(slot);
            };
            tile.MouseLeft += (_, _) => { if (!_panelMode && _detailSlot == slot) ShowDetail(-1); };

            //A locked tile is never pressed (Myra presses no disabled button), so on the panel's layout a finger landing on
            //one selects it here, and the panel says what opens it. Myra raises TouchDown on a disabled widget, and a mouse
            //press is a touch to it too.
            tile.TouchDown += (_, _) => { if (_panelMode && !tile.Enabled) Select(LevelAt(slot)); };

            _tiles.Add(tile);
            _tileNumbers.Add(number);
            _tileNames.Add(name);
            _tileStarsEarned.Add(starsEarned);
            _tileStarsRest.Add(starsRest);
            _tileScores.Add(score);

            return tile;
        }

        /// <summary>
        /// A tile pressed: the click, the tap, Enter or the pad's A. The level starts, as it always has - but a finger's first
        /// tap on the panel's layout only selects the tile (#1152, <see cref="PickerTap.OnTile"/>), so its rules and boards
        /// are seen in the panel before anything starts, and a second tap on it or Play starts it.
        /// </summary>
        private void StartSlot(int slot) => PressTile(slot, Game.PromptsForTouch);

        private void PressTile(int slot, bool finger)
        {
            int level = LevelAt(slot);

            if (level < 0) return;

            if (PickerTap.OnTile(_panelMode, finger, _selected, level) == PickerTap.Outcome.Select) Select(level);
            else Game.StartGameAt(level);
        }

        #region The chapters

        /// <summary>
        /// Where every chapter starts, walked once per tree. It goes through <c>BlockRange</c> rather than
        /// asking each level which block number it is in: the range hands back the end of the run, so the next
        /// chapter's start is one past it and the whole walk is one pass over the set.
        /// </summary>
        private int[] FindChapterStarts()
        {
            List<int> starts = new();
            int end = PartEnd;

            //The chapters of the page's own part of the set (#1387): the campaign's, or the Extras'
            for (int index = PartFirst; index < end;)
            {
                starts.Add(index);
                Game.LevelBlockRange(index, out _, out int last);
                index = last + 1;
            }

            return starts.ToArray();
        }

        /// <summary>
        /// The scene the chapter starting at <paramref name="first"/> is played in (#1380), from the game's copy of
        /// <see cref="LevelSet.ChapterScenes"/>, which the front end's launch roll has usually read already: it opens one
        /// level file a chapter and is read once a set. False for a chapter whose first level names no scene.
        /// </summary>
        private bool TryChapterScene(int first, out SceneKind scene)
        {
            IReadOnlyList<(int First, SceneKind Scene)> scenes = Game.ChapterScenes;

            for (int i = 0; i < scenes.Count; i++)
                if (scenes[i].First == first)
                {
                    scene = scenes[i].Scene;
                    return true;
                }

            scene = default;
            return false;
        }

        /// <summary>The last entry of chapter <paramref name="chapter"/>, inclusive.</summary>
        private int ChapterLast(int chapter) =>
            chapter + 1 < _chapterStart.Length ? _chapterStart[chapter + 1] - 1 : PartEnd - 1;

        /// <summary>How many levels the longest chapter holds — how many tiles the grid is built for.</summary>
        private int LongestChapter()
        {
            int longest = 0;

            for (int c = 0; c < _chapterStart.Length; c++)
                longest = Math.Max(longest, ChapterLast(c) - _chapterStart[c] + 1);

            return longest;
        }

        /// <summary>
        /// Which chapter to open on the first time the page is shown: the <b>furthest one the player has
        /// reached</b> — the last chapter holding a level the star total has unlocked. A returning player with
        /// five chapters behind them lands where the campaign actually is rather than paging past all of it.
        /// <para>
        /// Deliberately not "the first chapter still holding an uncleared level", which sounds like the same
        /// thing and is not: a player who skipped one level of chapter 1 and has since finished the campaign
        /// would be thrown back to the start of it every time. The frontier only ever moves forward, so it can
        /// never send the player somewhere they have left behind — and every chapter it passes is one press of
        /// ◀ away.
        /// </para>
        /// </summary>
        private int FrontierChapter()
        {
            //The unfinished chapters have no frontier (#1387): every level of them is open, so "the last chapter with an
            //open level" would be the last one. The first is where a list is opened
            if (_extras) return 0;

            for (int c = _chapterStart.Length - 1; c > 0; c--)
                for (int level = _chapterStart[c]; level <= ChapterLast(c); level++)
                    if (Game.IsLevelUnlocked(level)) return c;

            return 0;
        }

        /// <summary>
        /// Testing only (the <c>pick=&lt;chapter&gt;</c> argument): opens on this chapter, 1-based, rather than
        /// on the frontier. It counts as the page having been aimed by hand, so nothing overrides it afterwards
        /// — and the number is clamped where the chapters are actually known, in <see cref="BuildTree"/>, since
        /// this can be called before there is a tree at all.
        /// </summary>
        internal void PinChapter(int number)
        {
            _chapter = Math.Max(0, number - 1);
            _chapterChosen = true;
        }

        /// <summary>
        /// Turns to another chapter — what the arrows and the left/right axis both do. It <b>wraps</b>, which
        /// is what keeps the far end of a seven-chapter part three presses away instead of six, and is why
        /// the arrows are never disabled and the pips have to say where the player is.
        /// </summary>
        private void TurnChapter(int direction)
        {
            int count = _chapterStart.Length;

            if (!_chaptered || count <= 1) return;

            _chapter = (_chapter + direction + count) % count;

            //Read before the walk below: re-collecting the entries raises NavFocusChanged, which writes this
            Button focused = _focused;

            ShowChapter();

            //A different chapter is a different set of playable tiles — a different number of them where
            //chapters differ in length, and a different set of them locked — so the entries the pad walks have
            //to be re-read. The cursor is kept on the entry it stood on, since the player has not gone
            //anywhere: without that it would drop to the ◀ arrow on every turn.
            Game.RefreshNavEntries(focused);
        }

        /// <summary>
        /// Writes the chapter that is showing onto the tree: which level each tile slot holds, the name, the
        /// readout under it, and the pips. Then the tiles' own state, since it is that mapping that just moved.
        /// </summary>
        private void ShowChapter()
        {
            int first = _chapterStart[_chapter];
            int last = ChapterLast(_chapter);
            int length = last - first + 1;

            for (int slot = 0; slot < _slotLevel.Length; slot++)
                _slotLevel[slot] = slot < length ? first + slot : -1;

            _chapterName.Text = (Game.LevelBlockName(first) ?? "LEVEL").ToUpperInvariant();

            //A chapter whose first level names no scene (or cannot be read) has no subtitle, and its line goes
            bool hasScene = TryChapterScene(first, out SceneKind scene);
            _chapterScene.Text = hasScene ? SceneRenderer.SceneName(scene) : string.Empty;
            _chapterScene.Visible = hasScene;

            int cleared = 0, stars = 0;
            bool anyOpen = false;
            int opensAt = int.MaxValue;

            for (int level = first; level <= last; level++)
            {
                int earned = Game.LevelStars(level);

                if (earned > 0) cleared++;

                stars += earned;

                if (Game.IsLevelUnlocked(level)) anyOpen = true;
                else opensAt = Math.Min(opensAt, Game.LevelMinStars(level));
            }

            //A chapter with nothing open in it says what opens it instead of reporting a progress nobody could
            //have made. The price is the CHEAPEST gate in the run — that is the one that lets the chapter be
            //entered at all, and the tiles inside still each carry their own.
            //
            //⚠ AND SINCE #347 THE PRICE IS NOT ALWAYS WHAT SHUTS IT. A chapter the player has not reached yet
            //is shut by the sequence whatever their star total, so quoting a gate they can already afford
            //would say the game was broken. Read off the chapter's FIRST level, which is the one that has to
            //open before any of the others can.
            //The words are PickerCopy's (#806), where a test holds them to the typesetting rules
            //An unfinished chapter's readout (#1387) says that it is one and counts no stars
            _chapterLine.Text = _extras ? ExtrasCopy.ChapterLine(_chapter + 1, _chapterStart.Length, cleared, length)
                : PickerCopy.ChapterLine(_chapter + 1, _chapterStart.Length, anyOpen, cleared, length, stars,
                    length * StarRating.MAX, Game.IsLevelBeyondReach(first), first, opensAt);

            for (int c = 0; c < _pips.Count; c++)
            {
                _pips[c].Filled = IsChapterCleared(c);
                _pips[c].Tint = c == _chapter ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM;
            }

            //The panel speaks for the chapter written (#1152): the level chosen on it, kept across every showing of the page
            //(back from its board, from a level), or else its frontier or its first level
            SelectOnShow(first, last);

            WriteTiles();
            WritePanel();
        }

        /// <summary>Whether every level of a chapter has been cleared — what fills its pip.</summary>
        private bool IsChapterCleared(int chapter)
        {
            for (int level = _chapterStart[chapter]; level <= ChapterLast(chapter); level++)
                if (Game.LevelStars(level) <= 0) return false;

            return true;
        }

        #endregion

        /// <summary>
        /// The picker is a grid (#848): the pad's D-pad and stick move the cursor over the tiles, the pips and the arrows
        /// in the direction pressed, and its shoulders turn the chapter; the arrow keys turn it on left and right.
        /// </summary>
        internal override bool PadWalksGrid => true;

        /// <summary>
        /// Left or right, wherever it came from: the previous or the next chapter. False on a page with nothing
        /// to turn between — an unchaptered set, or a set of one chapter — so the menu does not tick as though
        /// something had moved.
        /// </summary>
        internal override bool PageSideways(int direction)
        {
            if (!_chaptered || _chapterStart.Length <= 1) return false;

            TurnChapter(direction);

            return true;
        }

        /// <summary>
        /// The wheel turns the same page the arrows do (#352, #517): forward (a positive delta, the notch away
        /// from the player) is the next chapter, the same direction scrolling down a list already reads as
        /// everywhere else in the game. <see cref="TurnChapter"/> already guards the unchaptered and
        /// single-chapter cases, so nothing here has to.
        /// </summary>
        internal override void OnScrollWheel(int delta) => TurnChapter(delta > 0 ? 1 : -1);

        /// <summary>
        /// Takes the backdrop's framing while this page is up (#472): the cluster lifted clear of the band
        /// of tiles, and the flight held on its wide leg so every tile is previewed from the same
        /// establishing turn instead of from inside the balls.
        /// </summary>
        public override void Enter()
        {
            base.Enter();
            SetBackdropFraming(PREVIEW_LIFT, hold: true);
        }

        /// <summary>And gives it back, so the main menu's framing is untouched by having been here.</summary>
        public override void Leave()
        {
            SetBackdropFraming(0f, hold: false);
            base.Leave();
        }

        private void SetBackdropFraming(float lift, bool hold)
        {
            BackdropScreen backdrop = Manager?.Find<BackdropScreen>();
            if (backdrop == null) return;

            backdrop.FramingLift = lift;
            backdrop.HoldWideLeg = hold;
        }

        /// <summary>
        /// Re-reads what has moved since the page was last up: a level cleared elsewhere raises the star total,
        /// which can open tiles and change their bottom lines — while the tree they are written onto only
        /// changes on a resize.
        /// </summary>
        internal override void Refresh()
        {
            //The tree may not exist yet: the page is only built when it is first shown
            if (_totalStars == null) return;

            //Opened again on a tree built for another width or online switch: built anew by the Root read that follows
            if (TreeIsStale()) InvalidateTree();

            //A level looked at before, locked again since - the progress reset, or the unlock-all switch off - is not the
            //plate's or the button's any more (#266)
            if (_boardLevel >= 0 && (!InPart(_boardLevel) || !Game.IsLevelUnlocked(_boardLevel))) _boardLevel = -1;

            //And the boards are asked again: coming back here is often coming back from a clear that moved them - and
            //moved the frontier they fall back on
            _boardsStale = true;
            int frontier = Game.FirstUnfinishedLevel;
            _boardsFrontier = InPart(frontier) && Game.IsLevelUnlocked(frontier) ? frontier : -1;
            ShowBoardButton();

            //The campaign's star total, or over the unfinished chapters what they are (#1387)
            //The explanation is prose in a label that wraps (in the phone's panel it does wrap), so it is written as every
            //such label is (#855, SetProse): broken at spaces by its own measure, never by the label's raw wrap
            if (_extras) SetProse(_totalStars, ExtrasCopy.LEAD);
            else _totalStars.Text = PickerCopy.StarsCollected(Game.TotalStars);
            _totalStars.Visible = PartCount > 0;

            ShowDetail(-1);

            if (_chaptered)
            {
                //The frontier is the opening guess and nothing more: from then on the page keeps whichever
                //chapter the player left it on, including the one they just played a level out of.
                if (!_chapterChosen)
                {
                    _chapter = FrontierChapter();
                    _chapterChosen = true;
                }

                //Writes the tiles as its last act, so this is the whole refresh in the chaptered case
                ShowChapter();
            }
            else
            {
                SelectOnShow(PartFirst, PartEnd - 1);
                WriteTiles();
                WritePanel();
            }
        }

        /// <summary>
        /// The state onto the tiles: which are locked, which the player has rated and to how many stars.
        /// Disabling the tile is the whole of a lock's mechanics: Myra does not press a disabled button and the
        /// pad walk skips it (<c>CollectNavEntries</c> collects enabled ones), so there is no path left on
        /// which a locked level can be started. A slot this chapter does not reach is hidden outright, which
        /// takes it out of the walk by the same route (the walk returns on an unshown widget).
        /// </summary>
        private void WriteTiles()
        {
            //The tile the panel speaks for (#1152), on the chapter showing or on none
            int previousMark = _markedSlot;
            _markedSlot = _panelMode && _selected >= 0 ? Array.IndexOf(_slotLevel, _selected) : -1;

            for (int slot = 0; slot < _tiles.Count; slot++)
            {
                int level = LevelAt(slot);

                if (level < 0)
                {
                    _tiles[slot].Visible = false;
                    _tiles[slot].Enabled = false;
                    continue;
                }

                bool unlocked = Game.IsLevelUnlocked(level);
                int stars = Game.LevelStars(level);

                //The marked tile is inverted, near-white with dark type (PaintMark): every line of it is the dark grey, the
                //asides a lighter one, and its stars are counted by their shapes there - the tiers' colours are lost on
                //near-white, and the panel beside it strikes them large
                bool marked = slot == _markedSlot;

                _tiles[slot].Visible = true;
                _tiles[slot].Enabled = unlocked;

                //A locked tile is drawn with its over brush (Myra's fallback for a disabled button), which the host's pass
                //rests to the slab while the cursor is up and the mark inverts (#1152): a tile locked by this chapter turn,
                //or no longer marked, takes back the look every locked tile has
                if (!unlocked && !marked) _tiles[slot].OverBackground = BS3DGame.MENU_BUTTON_OVER_BRUSH;

                _tileNumbers[slot].Text = Game.LevelNumber(level).ToString();
                _tileNames[slot].Text = Game.LevelDisplayName(level);

                //A locked tile is present but visibly not an offer: its type drops to the dim grey the
                //palette keeps for asides, which on this menu IS the disabled state — emphasis is brightness,
                //never hue (see the palette comment in BS3DGame.Menu.cs).
                _tileNumbers[slot].TextColor = marked ? (unlocked ? SELECTED_TEXT : SELECTED_ASIDE)
                    : unlocked ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM;
                _tileNames[slot].TextColor = marked ? (unlocked ? SELECTED_TEXT : SELECTED_ASIDE)
                    : unlocked ? BS3DGame.MENU_TEXT_BODY : BS3DGame.MENU_TEXT_DIM;

                //The star line earns its place or stays empty: stars once there are any (an untouched
                //campaign is not a wall of hollow glyphs), the price on a lock, nothing on an open level
                //not yet cleared. The earned run carries the tier's colour, the same one the result screen
                //struck those stars in — so a level the player took to gold still reads gold here.
                bool rated = unlocked && stars > 0;

                //A LOCK HAS TWO REASONS SINCE #347 and the tile has to name the right one. Beyond the
                //frontier it is the sequence — the campaign opens one level at a time — and quoting a star
                //price the player already holds would read as a bug rather than as a rule; short of the
                //price it is the price, as it always was.
                //A SKIPPED LEVEL SAYS SO (#347), and that is the only place in the game it can be found again.
                //A skip leaves no stars and no score, so without this line it reads exactly like a level the
                //player has simply not got to yet — on a page whose whole job is telling them where they
                //stand, on the one level they still owe.
                //⚠ THE PRICE ALONE, without the "Locked · " it carried until #496: "Locked · 236 ★" is 279 units at
                //the tile's 46 against 195 of room at Fit's floor (measured), so it could never have been read
                //whole - and it never was, because the row was clipped away entirely from #472 on. The tile's dim
                //type already says locked, and the detail line under the grid says the whole sentence.
                _tileStarsEarned[slot].Text = !unlocked
                    ? PickerCopy.TileLock(Game.IsLevelBeyondReach(level), Game.FirstUnfinishedLevel + 1, Game.LevelMinStars(level))
                    : rated ? StarsEarned(stars)
                    : Game.LevelSkipped(level) ? PickerCopy.TILE_SKIPPED
                    : string.Empty;
                _tileStarsEarned[slot].TextColor = marked ? (rated ? SELECTED_TEXT : SELECTED_ASIDE)
                    : rated ? BS3DGame.StarTierColor(stars) : BS3DGame.MENU_TEXT_DIM;

                _tileStarsRest[slot].Text = rated ? StarsRemaining(stars) : string.Empty;
                _tileStarsRest[slot].TextColor = marked ? SELECTED_ASIDE : BS3DGame.STAR_EMPTY;

                //The best score the player has cleared it with (#684), the owner's "highest score, but only for
                //unlocked levels": the player's own, offline and always there, written the way the result page
                //writes it. Only where there is a rating - a lock has none to show and must not hint at one
                //(#266), a skip earned none, and an open level not yet cleared has nothing to report. The online
                //board's top score is not here: the High Scores page (#685) shows every board's #1, from one summary
                //request (GET /v1/boards); a tile here is the player's own record, offline and always there. A level
                //cleared only under older scoring rules (#1045) keeps its stars and shows no score (PickerCopy.TileScore).
                _tileScores[slot].Text = PickerCopy.TileScore(rated, rated ? Game.LevelBestScore(level) : 0);
                _tileScores[slot].TextColor = marked ? SELECTED_TEXT : BS3DGame.MENU_TEXT_BODY;
            }

            PaintMark(previousMark);
        }

        /// <summary>
        /// The focus cursor's half of the detail line, or on the panel's layout (#1152) of the selection: the tile the cursor
        /// stands on is the one the panel speaks for — see <c>BS3DGame.ApplyNavHighlight</c>.
        /// </summary>
        internal override void NavFocusChanged(Button focused)
        {
            _focused = focused;

            //Back, an arrow, or another page's entry should the stack change under the call: all describe
            //nothing, and IndexOf's -1 is exactly the "clear it" the detail line wants then.
            ShowDetail(focused == null ? -1 : _tiles.IndexOf(focused));

            //The host's pass has just rested and lit every entry: the marked tile is inverted again over it (#1152)
            PaintMark(-1);
        }

        /// <summary>
        /// Points the detail line at one tile — the rules the tile has no room for, or a lock's full
        /// arithmetic: the price next to what the player actually holds. On the panel's layout (#1152) the tile is
        /// selected instead, and a slot that is no tile (Back, an arrow, Play) leaves the panel as it is.
        /// </summary>
        private void ShowDetail(int slot)
        {
            _detailSlot = slot;

            if (_panelMode)
            {
                Select(LevelAt(slot));
                return;
            }

            if (_detail == null) return;

            int level = LevelAt(slot);

            if (level < 0)
            {
                _detail.Text = string.Empty;
                return;
            }

            //And the backdrop turns to the level being looked at (#405): its map in its own scene, sky, weather
            //and material, once the focus rests. An unlocked one only — the menu must not show the shape of a
            //level still ahead of the player (#266). Leaving a tile asks nothing, so the last level looked at
            //stays hanging rather than the arena flicking back to whatever was up before.
            if (Game.IsLevelUnlocked(level))
            {
                Game.Backdrop?.RequestPreview(level);
                _boardLevel = level;
                ShowBoardButton();
            }

            //The lock's full arithmetic, and since #347 that means the right arithmetic: the sequence names
            //the level standing in the way, the star gate names the price against what the player holds.
            string name = Game.LevelDisplayName(level);
            _detail.Text = Game.IsLevelUnlocked(level)
                ? PickerCopy.DetailOpen(name, Game.LevelRulesText(level))
                : Game.IsLevelBeyondReach(level)
                    ? PickerCopy.DetailSequence(name, Game.FirstUnfinishedLevel + 1, Game.LevelDisplayName(Game.FirstUnfinishedLevel))
                    : PickerCopy.DetailPrice(name, Game.LevelMinStars(level), Game.TotalStars);
        }

        /// <summary>The button names the level it opens, so a pad player knows which board they are about to see.</summary>
        private void ShowBoardButton()
        {
            if (_boardButton == null) return;

            int level = BoardsLevel();
            _boardButton.Enabled = level >= 0;
            _boardLabel.Text = PickerCopy.BoardButton(level >= 0 ? Game.LevelDisplayName(level) : null);
        }

        private void OpenBoard()
        {
            int level = BoardsLevel();
            if (level >= 0) Game.OpenLevelBoard(level);
        }

        /// <summary>
        /// Rests the pointer on a level's tile, exactly as its <c>MouseEntered</c> does - the <c>pickfocus=</c> argument's
        /// (#684), since no script reaches the Game's pointer. A level not on the chapter showing is named and left. On the
        /// panel's layout it selects the tile whatever the hand, as the pointer of a mouse does there.
        /// </summary>
        internal void PointAtForTesting(int level)
        {
            int slot = Array.IndexOf(_slotLevel, level);

            Console.WriteLine(slot >= 0
                ? $"[pick] Testing: the pointer on {level + 1} '{Game.LevelDisplayName(level)}'"
                : $"[pick] Testing: level {level + 1} is not on the chapter showing");

            if (slot >= 0) ShowDetail(slot);
        }

        /// <summary>
        /// A finger's tap on a level's tile - the <c>picktap=</c> argument's (#1152): what the tile's press does for a finger
        /// (<see cref="PickerTap.OnTile"/>), or for a locked tile what its touch does (it selects on the panel's layout and
        /// nothing elsewhere). Logged with what it did, so a script can tell a selection from a start.
        /// </summary>
        internal void TapForTesting(int level)
        {
            int slot = Array.IndexOf(_slotLevel, level);
            string name = Game.LevelInSet(level) ? Game.LevelDisplayName(level) : "?";

            if (slot < 0)
            {
                Console.WriteLine($"[pick] Testing: a finger on {level + 1} '{name}': not on the chapter showing");
                return;
            }

            if (!_tiles[slot].Enabled)
            {
                if (_panelMode) Select(level);
                Console.WriteLine($"[pick] Testing: a finger on {level + 1} '{name}', locked: "
                    + (_panelMode ? "selected" : "nothing"));
                return;
            }

            PickerTap.Outcome outcome = PickerTap.OnTile(_panelMode, true, _selected, level);
            Console.WriteLine($"[pick] Testing: a finger on {level + 1} '{name}': "
                + (outcome == PickerTap.Outcome.Select ? "selected" : "started"));

            PressTile(slot, finger: true);
        }

        /// <summary>The level a tile slot is showing, or -1 for no tile and for a slot this chapter leaves empty.</summary>
        private int LevelAt(int slot) => slot >= 0 && slot < _slotLevel.Length ? _slotLevel[slot] : -1;
    }
}
