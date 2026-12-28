using BS3D.Audio;
using BS3D.Online;
using BS3D.Screens;
using FontStashSharp;
using FontStashSharp.RichText;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Myra;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using Prazsky.BS3D;
using Prazsky.BS3D.Input;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Scoring;
using Prazsky.Core.Render;
using Prazsky.Core.Screens;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HorizontalAlignment = Myra.Graphics2D.UI.HorizontalAlignment;
using Label = Myra.Graphics2D.UI.Label;

namespace BS3D
{
    /// <summary>
    /// The <b>front end</b> — the Myra desktop the pages share, the fonts and the greyscale palette, the
    /// widget factories every page is built out of, the page plumbing, and the pad/arrow navigation that
    /// makes the menu operable without a pointer.
    /// </summary>
    /// <remarks>
    /// The read-only surface the pages ask the host about itself through lives here too, all of it, rather
    /// than being dealt out to the partial that owns each field: it is one deliberate interface with one rule
    /// (a page shows state and asks for an action, and cannot write one), and that rule is only visible while
    /// the surface is in one place. The verbs it names are in <c>BS3DGame.Settings.cs</c>. Split out of
    /// <c>BS3DGame.cs</c> in #71.
    /// </remarks>
    public partial class BS3DGame
    {
        #region The menu (Myra)

        //The screens, on a stack (Prazsky.Core.Screens). The BackdropScreen sits at the very bottom for the
        //life of the program and draws the setting; the menu pages sit over it (DrawsUnderlying) and the
        //GameplayScreen goes over it while a level is played. What the stack replaced was a GameState enum
        //and a switch that had to work out where the player had come from: "Settings backs out to the pause
        //it was opened from" and "it dims the frame because that pause is a stopped game" were both asked as
        //_state == Paused, from two places. On a stack the pause is simply UNDERNEATH settings, so backing
        //out is a pop and the dimming is a question about the stack — and "is the game paused" is whether a
        //page that stops the gameplay screen is over it, asked by nobody because the manager's traversal
        //simply stops updating it. (Covered is not the same question since #241: the result page covers this
        //screen and lets it run.)
        //
        //The pages are held rather than made per navigation, so Contains<PausePage>() means something and
        //nothing is allocated on a button press.
        private readonly ScreenManager _screens = new();
        private BackdropScreen _backdrop;
        private GameplayScreen _gameplayScreen;
        private SplashPage _splashPage;
        private MainMenuPage _mainMenuPage;
        private PausePage _pausePage;
        private QuitConfirmPage _quitConfirmPage;
        private SettingsPage _settingsPage;
        private NicknamePage _nicknamePage;
        private WelcomePage _welcomePage;
        private LevelBoardPage _levelBoardPage;
        private HighScoresPage _highScoresPage;
        private TopPlayersPage _topPlayersPage;
        private LevelSelectPage _levelSelectPage;

        //The same page over the set's Extras part (#1387): the unfinished chapters, reached from Extras. A second instance
        //and not a mode of the first, so each keeps the chapter and the level the player left it on
        private LevelSelectPage _unfinishedPage;
        private ScenePage _scenePage;
        private ExtrasPage _extrasPage;
        private JukeboxPage _jukeboxPage;
        private AboutPage _aboutPage;
        private HelpPage _helpPage;
        private ResultPage _resultPage;
        private CampaignFinalePage _finalePage;

        //Testing only: the campaign finale's pinned message (finalemessage=, #880), or null for a random one
        private readonly int? _finaleMessage;

        /// <summary>
        /// The bottom of the stack, exposed for its <b>orbit</b> alone: the result screen flies the camera out
        /// onto it when a level ends, so the two share one orbit and one angle rather than each keeping its
        /// own — see <see cref="BackdropScreen.AdvanceOrbit"/>.
        /// </summary>
        internal BackdropScreen Backdrop => _backdrop;

        /// <summary>What the front end does about its own gun (#1040): the <c>menugun=</c> argument, a gun and a pass at it unless it says otherwise.</summary>
        internal MenuGunMode MenuGunMode { get; private set; }

        /// <summary>What the front end does about its pass over the glass (#1214): the <c>menuglass=</c> argument, now and then unless it says otherwise.</summary>
        internal MenuGlassMode MenuGlassMode { get; private set; }

        //The Myra host. Rendered as the very last thing in Draw (after the tonemap resolve and base.Draw),
        //straight to the back buffer — the same place the map editor puts it. Render() also processes Myra's
        //own mouse/keyboard input, so it is only called while a menu page is the active screen, where the
        //game's own input stands down.
        private Desktop _desktop;

        //Each page owns its own widgets. What is here is the host's share of the menu: the desktop the top
        //page's tree is put into, the fonts, the layout scale and the palette — all of which belong to the
        //frame rather than to any one page.

        //The current screen's entries in the order they are drawn, and which one a pad or the arrow keys have
        //landed on. Collected by walking the shown tree rather than registered per button: a list that has to
        //be kept in step by hand is one an added entry silently falls out of, and the walk is run only on a
        //screen change. -1 means the focus cursor is not up at all — the pointer is driving, and two entries
        //lit at once (one hovered, one focused) reads as a bug.
        private readonly List<Button> _navEntries = new();

        //The scroller each entry lives inside, by the same index, or null for an entry that is not in one
        //(#245). Kept as a parallel list rather than looked up by walking Parent at step time: the walk that
        //fills _navEntries already knows the answer, because it is the thing that descended into the scroller
        //to find the entry at all. A page may hold more than one — the level picker has its grid in a scroller
        //and Back outside it — so this is per entry and not per page.
        private readonly List<ScrollViewer> _navScrollers = new();

        private int _navIndex = -1;

        //Whether the focused entry still has to be brought into its scroller's view (#740): set wherever the focus is SET
        //rather than stepped - a page arriving, a page's entries re-read - and honoured on the first frame the entry has
        //been laid out, since a tree built this frame has no bounds yet. A step reveals its entry itself.
        private bool _navRevealPending;

        //Where the focused entry's scroller stood when the walk last looked, so a scroll the walk did not make (the
        //wheel) can be told from one it did (#740)
        private ScrollViewer _navScrollerSeen;
        private int _navScrollSeen;

        private float _navRepeatDelay;
        private int _navDirection;
        private Point _navMouseAt;

        //The SIDEWAYS axis keeps its own held-direction state, because it is a different action on a different
        //thing: up and down walk this screen's entries, left and right are the page's own — the level picker
        //pages between chapters (#273). One shared pair of fields would let a diagonal push on the stick
        //cancel whichever axis was pressed second.
        private float _navSideRepeatDelay;
        private int _navSideDirection;

        //Which hand the menus draw their prompts for (#799, see PromptsForPad), whether the "pad" argument pinned it, and
        //where the pointer stood when that was last asked - re-baselined on a screen change with the walk's own
        private bool _promptsForPad;
        private bool _promptsPinned;
        private Point _promptMouseAt;

        //A and Enter at the menu's keycap size, measured with the fonts (DrawFocusPrompt)
        private float _focusPromptInkCentre, _focusPromptPadWidth, _focusPromptKeysWidth;

        //The focus prompt's entries are this share of a column wide at least: a level tile, a phone's scene tile (440 of the
        //column's 1000, #1153: the key stood on "The Silhouettes") or a chapter arrow is too small to carry a glyph beside
        //what it already shows, where Help's walking buttons (490) and High Scores' periods (560, and 490 on a phone's rail)
        //have the room
        private const float FOCUS_PROMPT_MIN_SHARE = 0.45f;

        //Between a link's slab, or its words on it, and the prompt beside them (#1399), and past a front-end entry's slab
        //(#1397), in design units
        private const int LINK_PROMPT_GAP = 12;

        //The dark behind a prompt that stands on the scene itself, past a front-end entry's slab (#1397): the HUD's backing
        //(PlayHud.HUD_BACKING_BLUR and its passes), the blur in design units
        private const int FOCUS_PROMPT_BACKING_BLUR = 12;
        private const int FOCUS_PROMPT_BACKING_PASSES = 2;

        //The pad's buttons any one of which says the hand is on the pad (#799). The sticks and the triggers are read past
        //their dead zones beside these.
        private static readonly Buttons[] PROMPT_PAD_BUTTONS =
        {
            Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.LeftShoulder, Buttons.RightShoulder, Buttons.Start,
            Buttons.Back, Buttons.DPadUp, Buttons.DPadDown, Buttons.DPadLeft, Buttons.DPadRight, Buttons.LeftStick,
            Buttons.RightStick,
        };

        //THE KONAMI CODE (#230's menu edition), read on the main menu off the same edges the navigation acts on.
        //Answered with the title's dance and a quick run up the star chime, a fifth under the root to an octave
        //over it: the rating's own triad with a note in front, played fast enough to be a found secret rather than
        //a count. Seconds between the notes; the run is over in under half a second.
        private readonly KonamiCode _konamiCode = new();
        private static readonly int[] KONAMI_JINGLE = { -5, 0, 4, 7, 12 };
        private const float KONAMI_NOTE_GAP = 0.085f;
        private float _konamiJingleClock;
        private int _konamiJingleNote = KONAMI_JINGLE.Length;

        //The left stick as taps for the code (#818): a pad player walks the menu with it, so that is the hand the code is
        //tried with. It taps where the navigation steps (NAV_STICK_DEADZONE) and re-arms inside half of it, where a stick
        //let go always comes back to: the menu's read zeroes a resting stick by its own dead zone
        private readonly StickTap _konamiStick = new(NAV_STICK_DEADZONE, NAV_STICK_DEADZONE * 0.5f);

        //THE GAME'S BIRTHDAY on the front end (#230's calendar surprise, see Birthday): the confetti falls with the
        //party popper's crack the first time the main menu comes up, and the title dances the Konami code's dance
        //every so often while it stands — the first time shortly after it arrives. Seconds.
        private const float BIRTHDAY_DANCE_EVERY = 20f;
        private const float BIRTHDAY_FIRST_DANCE = 1.5f;
        private const float BIRTHDAY_CONFETTI_SECONDS = 8f;
        private float _birthdayDanceClock = BIRTHDAY_DANCE_EVERY - BIRTHDAY_FIRST_DANCE;
        private bool _birthdayGreeted;

        //Anton and Inter (both SIL OFL), through FontStashSharp. Myra's embedded stylesheet carries a small
        //bitmap font that is fine for a tool panel and much too coarse for a game's title, so the menu brings
        //its own; they are embedded in the assembly, so there is no path to get wrong and nothing to install.
        //Each size is a separate rasterized atlas, so they are resolved once at load rather than per label.
        //
        //TWO TYPEFACES BY ROLE, not by weight. Anton is a display face — condensed, black, one weight — and it
        //is what everything meant to be loud is set in: the title, the menu entries and the HUD. It is the
        //shippable form of the Impact look (Impact itself is bundled with Windows and not redistributable,
        //which is the same rule that took Segoe UI out of the FPS line's font, #1084). Inter stays for the small print —
        //About's paragraphs, a level's rules, the adaptive-quality note — because a display face is drawn for
        //headlines and turns to mush at body sizes, which is exactly where those live.
        //
        //Three systems, not three fonts in one: FontStashSharp falls back through a system's fonts glyph by
        //glyph, so a second face added beside the first would never be reached — the first has every glyph.
        //Picking a face means picking a system.
        private FontSystem _menuFontSystem, _menuFontSystemBold, _menuFontSystemDisplay;

        //And a fourth for the prompt font (#189) — the tutorial's keycaps, mouse buttons and triggers — on the
        //rule above: its own system, or Anton's own A would be drawn where a keycap A was asked for.
        private FontSystem _menuFontSystemPrompt;

        //The same display and prompt faces again, for the front end's shadow alone (#1423): their blurred glyphs are SoftShadow's, and
        //a font system makes all of its blurred glyphs one way, so the HUD's backings and halos keep the library's
        private FontSystem _menuFontSystemShadow, _menuFontSystemPromptShadow;
        private SpriteFontBase _menuFontBody, _menuFontSmall, _menuFontHeading, _menuFontTitle, _menuFontStars;
        private SpriteFontBase _menuFontPrompt;

        //The two faces a paragraph may switch to inside its own line (#996), at the small face's size so a line keeps its
        //height: the display face for a lead-in, the reading face's bold cut for a strong word. Reached by name through
        //FontStashSharp's rich-text command (ResolveProseFont); the bold cut is also set on a label of its own, a fact
        //list's label (MenuFontStrong, #1154)
        private SpriteFontBase _menuFontLead, _menuFontStrong;

        /// <summary>The names a paragraph's copy switches face by (<c>/f[lead]</c>, <c>/f[strong]</c>, #996): see <see cref="ResolveProseFont"/>.</summary>
        internal const string PROSE_FONT_LEAD = "lead", PROSE_FONT_STRONG = "strong";
        private SpriteFontBase _menuFontPromptSmall;
        private SpriteFontBase _menuFontSection;
        private SpriteFontBase _menuFontFrontEntry;
        private SpriteFontBase _menuFontFrontShadow, _menuFontPromptShadow;
        private SpriteFontBase _menuFontTile;

        //The menu is deliberately GREYSCALE — no hue anywhere, and no coloured frames. It has to sit over
        //backdrops whose palettes are nothing alike (a neon city, an ochre desert, a blue sea, white
        //peaks, green meadow), and any accent colour that reads as the game's own over one of them fights
        //the next. Neutral black-to-white belongs over all of them equally: emphasis is carried by
        //brightness and by opacity, which is legible against any hue.
        //
        //Display-space sRGB throughout: Myra draws to the back buffer, after the frame's one and only exit
        //from linear light.
        internal static readonly Color MENU_TEXT = new(244, 244, 244);        //the active thing on a screen
        internal static readonly Color MENU_TEXT_BODY = new(208, 208, 208);   //prose, a shade under a heading
        internal static readonly Color MENU_TEXT_DIM = new(146, 146, 146);    //asides, always on a dark plate

        //The SECOND deliberate exception, the owner's call (#687, 2026-10-01): a setting the player has to act on is
        //red. Online scores are opt-in and the boards are a reason to play, so "Off" and a nickname "Not set" must
        //read as a thing left to do rather than as one more value among twenty-six greys - which is how the owner
        //read the page, and he missed the rows entirely. Safe for the stars' second reason: it is only ever drawn
        //on the settings page's own plate, never over a backdrop. Brightness still carries every other emphasis.
        internal static readonly Color MENU_TEXT_ALERT = new(255, 104, 92);

        //ANOTHER, the owner's call too (#813, 2026-10-07): the entry that writes to the author is sea teal, "so a player
        //notices it". It is one entry wherever it stands (the pause, About, Extras) and the hue is what says it is not one
        //more grey control but an invitation. Extras is where it is hardest to read: there it stands on no plate but on the
        //front end's nearly clear slab straight over the sky, and what it is read against is the soft shadow under its own
        //letters (#1423, Screens.SoftShadow). A darker teal would be read there worse.
        internal static readonly Color MENU_TEXT_NOTE = new(86, 226, 210);

        //The ONE deliberate exception to the greyscale rule above: the star rating (#139). Three things make
        //it safe where an accent anywhere else is not. It is a READOUT of what the player earned rather than
        //menu chrome — the hue IS the information, and brightness cannot carry it, because all four tiers have
        //to read as "good" and a scale that dims towards the best one says the opposite. It never floats over
        //a backdrop: the result screen dims the whole frame (ResultPage.DimsFrame) and the picker's stars sit
        //on a tile's own near-opaque slab, so these are read against black in both places rather than against
        //a neon city or a desert. And it is the medal vocabulary the player already knows, which is worth more
        //here than consistency with the chrome — four neutral glyphs cannot say "bronze" or "diamond" at all.
        internal static readonly Color STAR_EMPTY = new(92, 92, 92);          //a slot not earned; recedes under the plate
        private static readonly Color STAR_BRONZE = new(205, 116, 58);
        private static readonly Color STAR_SILVER = new(190, 201, 216);       //cooled off MENU_TEXT, or it reads as plain type
        private static readonly Color STAR_GOLD = new(247, 199, 74);

        //Another deliberate exception, the owner's pick (#739, 2026-10-04): "this is you" on the online boards is magenta.
        //It was the stars' gold until #725 gave a board's top three a cup in gold, silver and bronze, and then a player's
        //own row at first place said "you" and "first" in one colour - the owner read the name as a trophy's. It argues
        //for itself as the stars do: it is a readout (whose row this is), not chrome; it is only drawn on the boards' own
        //plates (the result page's, a level's board page, High Scores), never loose over a backdrop - photographed over
        //the city, the sea and the savanna; and it is the one hue the menu does not already mean something by:
        //not a cup's metal, not the diamond tier's cyan, not the alert red. Picked from violet, magenta and blue on the
        //real plate; the violet read a step darker than the grey rows round it, the blue sat closest to silver and cyan.
        private static readonly Color BOARD_YOU = new(240, 110, 230);

        /// <summary>
        /// The player's own place on an online board (#547, #739): their row, the "You #n of N" line under each board, the
        /// High Scores page's own column, and the online signal once the service has taken their score - every mark on a
        /// board's plate that is about the player, so gold is left on the plate only for the cups.
        /// </summary>
        internal static Color BoardYouColor => BOARD_YOU;

        /// <summary>
        /// The metal of the cup beside a board's top three (#725): gold, silver and bronze in the tints the stars are struck
        /// in, which are the game's own cups' metals (the podium's Gold, Silver and Bronze finishes) cooled or warmed to read
        /// at the size of a line of small print. The shape is the signal and the colour tells the places apart.
        /// </summary>
        internal static Color PlaceColor(int rank) => rank switch
        {
            1 => STAR_GOLD,
            2 => STAR_SILVER,
            _ => STAR_BRONZE,
        };
        private static readonly Color STAR_DIAMOND = new(140, 236, 255);      //above gold: the one cold, bright tier

        /// <summary>
        /// The colour a rating of <paramref name="stars"/> is drawn in — the whole earned row takes it, so the
        /// tier reads at a glance rather than having to be counted. Anything outside 1..<see cref="StarRating.MAX"/>
        /// is not a rating (a failed level is shown no stars at all) and takes the empty slot's grey.
        /// </summary>
        internal static Color StarTierColor(int stars) => stars switch
        {
            1 => STAR_BRONZE,
            2 => STAR_SILVER,
            3 => STAR_GOLD,
            4 => STAR_DIAMOND,
            _ => STAR_EMPTY,
        };

        //Buttons: GLASS at rest since #216, that the pointer fills in a step up the grey ramp — so the
        //highlight is still brightness and not hue, and what the entry gains under the pointer is solidity
        //as well as tone. Each of these REPLACES the one before it rather than being laid over it (Myra picks
        //one brush per state), so the hover has to be opaque on its own account: it is the entry that has to
        //read clearest, and the label on top of it is near-white.
        //
        //THESE ARE PREMULTIPLIED, and the whole block is unreadable until that is said. Myra paints through
        //SpriteBatch's default AlphaBlend, so a brush composites as `rgb + dst * (1 - a/255)`: the RGB is the
        //light the slab ADDS and the alpha is only how much of the scene it BLOCKS. A colour here is therefore
        //not "grey V at opacity A" — it is grey V*A. The figures below are written as that product, and the
        //grey each one means is named, or the next lighter tone gets typed in unmultiplied and comes out milky
        //over a bright sky. (#179 measured this from the other side without naming it: alpha 190 let "a
        //quarter" of a blurred sky through the plate, which is exactly 1 - 190/255.)
        //
        //#216 was "the buttons are too dark", and it has exactly one solution rather than a dial to turn, for a
        //reason that only shows on the SETTINGS page. A control has to be legible in three places at once, and
        //the three pull against each other:
        //
        //  · over a BRIGHT SKY it must still block enough light to hold near-white type (desert, sea, moon);
        //  · over a DARK SCENE it must read as a surface at all (space, cavern);
        //  · on a PLATE it must read as a control — and a plate is a mid-dark panel, so the slab has to stand
        //    a clear step away from MENU_PLATE's own tone, in one direction or the other.
        //
        //That third one is what makes this binary. Every settings value, both pickers' entries and About's
        //link sit ON a plate, and a tone anywhere near the plate's own is invisible there — tried, and the
        //value buttons vanished into the card. So a control is either well BELOW the plate (near-black, which
        //is what #216 was filed about) or well ABOVE it. There is no modest version in between, and the ask
        //is for lighter, so these cross over: the plate is now the recessed panel and the controls are the
        //raised things on it. That INVERTS #179's tone order rather than keeping it — see MENU_PLATE below,
        //where the reversal is argued, and note that #179's own goal (a panel that cannot be mistaken for a
        //control) is served better this way round than it was by making the panel the lighter of the two.
        //
        //Some transparency is spent as well as tone, because the complaint is really the six black bars the
        //front end stacked over its own scene (#217): a quarter of the backdrop comes through the rest state.
        //It cannot be much more than a quarter — the label is near-white, so a slab that stops blocking the
        //scene stops holding its own type, and at a quarter the worst case in the game (white type over a
        //blown sky) still measures about 4:1.
        private static readonly Color MENU_BUTTON = new(55, 55, 55, 191);           //grey 73, 75 % — a quarter through
        private static readonly Color MENU_BUTTON_OVER = new(104, 104, 104, 230);   //grey 116, 90 %
        private static readonly Color MENU_BUTTON_PRESSED = new(132, 132, 132, 240);//grey 140, 94 %

        //The front end's REST slab (the main menu and Extras, #1423): black that blocks 15 % and adds nothing, so the scene is
        //seen through every entry. THE FIGURE IS THE OWNER'S (2026-12-24), chosen for the view: those two pages exist to show
        //the scene turning behind them. MenuFrontSlabTests pins it. The slabs are cut to the page's longest words for the same
        //reason (Screens.FrontColumn).
        //
        //⚠ THE SLAB DOES NOT CARRY THE TYPE, the letters' own soft shadow does (FrontEndShadow): over a white scene it
        //leaves near-white type 1.3:1, so a front-end entry whose words have no shadow is an entry nobody reads over a cloud.
        //menu-look.md has the figures over the scenes themselves.
        //
        //  · Black and not a grey: the slab says where the control is and adds no light of its own to the scene behind it.
        //  · MENU_BUTTON_OVER, which adds light, is 104 grey levels over it on a black scene and level with it where the
        //    backdrop is about 138; over anything brighter the lifted entry is the darker one, by 88 levels over white. Where
        //    the two are near, the pointer, or the cursor's glyph, says which entry it is.
        //
        //Hover and pressed stay the shared tones (the owner, 2026-12-23: leave them).
        private static readonly Color MENU_FRONT_BUTTON = new(0, 0, 0, 38);         //black, 15 %

        //THE GLASS (#1305). ⚠ Declared before every brush made of it: a static field is initialized in the order it is
        //written, so a brush built above its colours is built with them still transparent, and draws no edge at all.
        //
        //The owner, on the CLEARED page (2026-12-05): the dark grey square panels without edges read "a bit like a debug
        //overlay"; softly rounded corners, a thin translucent frame "lightly in the colours of the current
        //scene" and a glassier, deeper character would help. That note replaced two of this palette's rules, "greyscale" and
        //"no drawn frames" (menu-look.md says what holds now). Every slab of the menu is a RoundedBrush since: the tones
        //above and below did not move, so every legibility argument made for them stands; what is added is the shape and
        //the edge.
        //
        //  · The corners: MENU_CONTROL_RADIUS on every entry and tag, MENU_PLATE_RADIUS on the larger plate. Gentle, about a
        //    sixth of an entry's height.
        //  · The edge: RoundedBrush.EDGE_UNITS wide, lighter along the top than the foot, so it reads as a pane's rim catching
        //    light from above rather than as a drawn outline. Light ADDED over the slab and little blocked, so it stays a
        //    light line over the desert's bright sand and the cavern's black alike. Its light is laid in the scene's hue
        //    (RoundedBrush.EdgeTintTop and EdgeTintFoot, from ApplySkyLighting; the neon city lays its own pair, cyan along
        //    the top and magenta along the foot, #1368): the tone carries the line, the hue only leans.
        //  · A plate's depth: a sheen of added light down from its top and a shade of blocked light up from its foot. The
        //    shade only blocks, so the small print at a plate's foot holds better than before, never worse.
        internal const int MENU_CONTROL_RADIUS = 22;
        internal const int MENU_PLATE_RADIUS = 36;

        //How opaque the edge is, the four colours below scaled by it whole (premultiplied, so its light and what it blocks
        //go down together): half, the owner's "more transparent, I can imagine even 50 %" (#1375, 2026-12-14), which
        //leaves the line fainter than before #1326 raised it by a fifth; #1326's width and hue share stay. Declared above
        //the colours it scales.
        private const float MENU_EDGE_OPACITY = 0.5f;

        private static readonly Color MENU_EDGE_TOP = new Color(72, 72, 72, 20) * MENU_EDGE_OPACITY;
        private static readonly Color MENU_EDGE_BOTTOM = new Color(18, 18, 18, 8) * MENU_EDGE_OPACITY;
        private static readonly Color MENU_PLATE_EDGE_TOP = new Color(84, 84, 84, 24) * MENU_EDGE_OPACITY;
        private static readonly Color MENU_PLATE_EDGE_BOTTOM = new Color(22, 22, 22, 10) * MENU_EDGE_OPACITY;
        private static readonly Color MENU_PLATE_SHEEN = new(12, 12, 12, 0);
        private static readonly Color MENU_PLATE_SHADE = new(0, 0, 0, 40);

        //How far the edges lean into the scene's accent (RoundedBrush.SceneEdgeTint). #1305 asked for it lightly and
        //laid it half way; the owner liked the idea and asked for a little more of the colour (#1326, 2026-12-06): four
        //fifths, with the edges' light (MENU_EDGE_TOP, MENU_PLATE_EDGE_TOP) a fifth up so the hue has light to lean
        private const float MENU_EDGE_SCENE_SHARE = 0.8f;

        //How much the foot's light is lifted where the scene lays a colour pair on the edges (RoundedBrush.EdgeFootGain,
        //the neon city's cyan and magenta, #1368): the top's light over the foot's (MENU_EDGE_TOP over MENU_EDGE_BOTTOM,
        //72 over 18; the plate's 84 over 22), so the magenta foot is as bright a line as the cyan top
        private const float MENU_EDGE_PAIRED_FOOT_GAIN = 4f;

        //THE PRIMARY ACTION (#1305): "the primary action should dominate at a glance". A light slab under dark type, the one
        //control of a page that is not a grey step off the plate: the result page's Next Level (or Retry, where it leads),
        //where the secondary ways on stand side by side under it. Its lip is a light top edge and a dark foot, the glass
        //edge's own reading turned up. Rest, hover and pressed stay about 30 of tone apart, as the grey ramp's do.
        private static readonly Color MENU_PRIMARY = new(204, 204, 204, 236);          //grey 204, 93 %
        private static readonly Color MENU_PRIMARY_OVER = new(240, 240, 240, 250);
        private static readonly Color MENU_PRIMARY_PRESSED = new(172, 172, 172, 250);
        private static readonly Color MENU_PRIMARY_EDGE_TOP = new(60, 60, 60, 0);
        private static readonly Color MENU_PRIMARY_EDGE_BOTTOM = new(0, 0, 0, 70);

        internal static readonly IBrush MENU_PRIMARY_BRUSH =
            new RoundedBrush(MENU_PRIMARY, MENU_CONTROL_RADIUS, MENU_PRIMARY_EDGE_TOP, MENU_PRIMARY_EDGE_BOTTOM);
        internal static readonly IBrush MENU_PRIMARY_OVER_BRUSH =
            new RoundedBrush(MENU_PRIMARY_OVER, MENU_CONTROL_RADIUS, MENU_PRIMARY_EDGE_TOP, MENU_PRIMARY_EDGE_BOTTOM);
        internal static readonly IBrush MENU_PRIMARY_PRESSED_BRUSH =
            new RoundedBrush(MENU_PRIMARY_PRESSED, MENU_CONTROL_RADIUS, MENU_PRIMARY_EDGE_TOP, MENU_PRIMARY_EDGE_BOTTOM);

        //The type on the primary slab: the inverted reading's dark grey (MenuPage.SELECTED_TEXT's)
        internal static readonly Color MENU_PRIMARY_TEXT = new(30, 30, 30);

        //Built once and shared by every entry. A brush holds no per-widget state, and the focus highlight
        //swaps an entry between the first two of these rather than minting a brush per frame. MENU_BUTTON_BRUSH
        //is internal because the pages name it: it is a page's default EntryRestBrush, the tone the pad-focus
        //highlight rests every unfocused entry to.
        internal static readonly IBrush MENU_BUTTON_BRUSH = new RoundedBrush(MENU_BUTTON, MENU_CONTROL_RADIUS, MENU_EDGE_TOP, MENU_EDGE_BOTTOM);
        internal static readonly IBrush MENU_BUTTON_PRESSED_BRUSH =
            new RoundedBrush(MENU_BUTTON_PRESSED, MENU_CONTROL_RADIUS, MENU_EDGE_TOP, MENU_EDGE_BOTTOM);

        //The front end's own rest brush, named by MainMenuPage as its EntryRestBrush so the focus highlight
        //rests each unfocused entry to it instead of the shared grey. See MENU_FRONT_BUTTON.
        //With the glass edge every other slab has (#1305): over a dark scene (the cavern) black on black is no shape at all,
        //and the edge is what says there is a control; the hover then lifts the same outline rather than growing one.
        internal static readonly IBrush MENU_FRONT_BUTTON_BRUSH =
            new RoundedBrush(MENU_FRONT_BUTTON, MENU_CONTROL_RADIUS, MENU_EDGE_TOP, MENU_EDGE_BOTTOM);

        //The one of the three that is not a button's alone: the focus cursor rests the entry it stands on in this same
        //wash (ApplyNavHighlight), so the pointer's hover and the pad's focus read as one gesture rather than two inventions.
        internal static readonly IBrush MENU_BUTTON_OVER_BRUSH =
            new RoundedBrush(MENU_BUTTON_OVER, MENU_CONTROL_RADIUS, MENU_EDGE_TOP, MENU_EDGE_BOTTOM);

        //The High Scores page's rows of levels the player has NOT finished rest in this slab (#898), and the rows they have
        //cleared in MENU_BUTTON's own. Greyscale like everything here: brightness and opacity carry it, and the deliberate
        //colours (gold, the player's magenta, red, cyan) are not spent on it.
        //
        //It is a RECESS, well BELOW the plate, the way MENU_BUTTON is well above it (the binary argued above). The first
        //version, (34, 34, 34, 128), stood 5 grey levels above the plate and 13 under a cleared row over the one backdrop it
        //was photographed on (the meadow), and the premultiplied model, which that capture and the new ones agree with, says
        //plate = 42 + 0.161 x backdrop and that slab = 34 + 0.498 x plate, so its step over the plate falls from +13 behind a
        //black frame to -8 behind a white one, and its distance under MENU_BUTTON's slab (55 + 0.251 x plate) from 11 to
        //about 1: a tint that is lost over a bright scene, which the meadow cannot show. Pure
        //transparency (RGB 0) is the one tone whose step from the plate does not shrink as the backdrop brightens: it takes a
        //FRACTION of the plate away (plate x 100/255). Measured over eight scenes (meadow, desert, sea, polar, moon, storm,
        //space, mountain; the slab against the plate beside it): 18 to 40 grey levels under the plate and 28 to 42 under
        //MENU_BUTTON's slab. The row's type is MENU_TEXT_BODY on it, a step under the cleared rows' MENU_TEXT.
        private static readonly Color MENU_ROW_UNFINISHED = new(0, 0, 0, 100);
        internal static readonly IBrush MENU_ROW_UNFINISHED_BRUSH = new RoundedBrush(MENU_ROW_UNFINISHED, MENU_CONTROL_RADIUS);

        //The same recess as a band across an online board's row (#977), square: the bands are a table's rows inside a plate,
        //not controls, and a row of rounded bands reads as a column of pills
        internal static readonly IBrush MENU_ROW_UNFINISHED_BAND_BRUSH = new FlatBrush(MENU_ROW_UNFINISHED);

        //A pause dims the whole frame, because what is behind it is a stopped game and the menu is the thing
        //to look at. The front end does NOT: there the rotating scene is the point of the screen, and a
        //full-screen wash over it throws away the one thing that screen exists to show. Its legibility comes
        //from the widgets instead — the entries carry their own glass and the prose sits on a plate.
        //
        //Drawn by the HOST's own batch since #114, not as the Myra root's background: Myra's paint stops a
        //couple of rows short of the viewport's bottom edge (see the scrim block in Draw for the measurement),
        //which left a thin strip of undimmed arena across the bottom of every dimmed page.
        internal static readonly Color PAUSE_SCRIM = new(0, 0, 0, 176);

        //Behind prose, where a slab alone cannot hold a line of small text steady over a moving scene — and
        //NOT a control's weight, which is the rule rather than the taste (#179): a plate only informs. It was
        //near-black at 190, a step off MENU_BUTTON's own (11, 11, 11, 212) of the time, and on the result
        //screen — the one page where a plate is a SIBLING of the buttons rather than the card they sit on —
        //the score table read as a fourth, unclickable button in the stack.
        //
        //#179 bought that by making the PLATE the lighter of the two (11 < 42 < 72 hover < 120 pressed), and
        //#216 turns that order upside down: a control is grey 73 now and this is grey 50, so the panel is the
        //RECESSED surface and the controls are raised on it. The rule survives the inversion and is better
        //served by it — what #179 actually wanted is a panel that cannot be mistaken for a control, and "the
        //card is darker than the things on it" is the reading every player already has, where "the card is
        //lighter" only worked as long as a button was near-black. The step is what matters and not its sign:
        //about 20 of tone, measured on the card rather than assumed, in both directions from the plate.
        //
        //The figure below did NOT move for it, and that is the point of stating this here: the tone is #179's
        //and the reason it can stay is that the controls moved past it rather than towards it.
        //
        //The opacity stays where #179 measured it, and that is the half of this constant that is load-bearing:
        //the panel has to be its own surface, because the result screen carries no scrim and the small print
        //on it is the one type here that is not near-white Anton. At 190 a quarter of a bright blurred sky came
        //through the numbers — see the premultiplied note above for why that fraction is exactly 1 - 190/255.
        internal static readonly Color MENU_PLATE = new(42, 42, 42, 214);

        //The plate under a page that is read rather than picked from (#867): About, Settings and Help. MENU_PLATE's tone at a
        //higher opacity, 94 % against 84 %. At 84 % a bright sky no longer came through the small print, but a dark, sharp,
        //high-contrast thing behind it still did - the hanging cluster's red, green and blue balls and the glass's rim, read
        //right under a paragraph (the owner's UI review, photographed on About, Settings ONLINE and Help BASICS). The
        //picture behind still shows as a pane, not a black card, and it is a step DARKER than MENU_PLATE over a bright
        //scene (premultiplied: less of the sky is added), which only widens the controls' step above it. The boards, the
        //result page and the pause keep MENU_PLATE: what is read on them is short and set large
        internal static readonly Color MENU_PROSE_PLATE = new(42, 42, 42, 240);

        internal static readonly IBrush MENU_PLATE_BRUSH = new RoundedBrush(MENU_PLATE, MENU_PLATE_RADIUS,
            MENU_PLATE_EDGE_TOP, MENU_PLATE_EDGE_BOTTOM, MENU_PLATE_SHEEN, MENU_PLATE_SHADE);
        private static readonly IBrush MENU_PROSE_PLATE_BRUSH = new RoundedBrush(MENU_PROSE_PLATE, MENU_PLATE_RADIUS,
            MENU_PLATE_EDGE_TOP, MENU_PLATE_EDGE_BOTTOM, MENU_PLATE_SHEEN, MENU_PLATE_SHADE);

        //A line of small print on its own backing (the version tag, the front end's quality notice): the plate's tone in a
        //control's shape, since it is the size of one
        internal static readonly IBrush MENU_TAG_BRUSH = new RoundedBrush(MENU_PLATE, MENU_CONTROL_RADIUS, MENU_EDGE_TOP, MENU_EDGE_BOTTOM);

        /// <summary>
        /// The height the menu is laid out for, in the same spirit as <see cref="InfoRenderer"/>'s overlay:
        /// every size in the menu is a 2160p figure put through <see cref="Scaled"/> at build time. Myra
        /// measures in pixels, so without this the menu would keep its pixel size and shrink to a postage
        /// stamp on a 4K screen — against the game's own resolution policy, and against the FPS line beside
        /// it, which is authored exactly this way.
        /// <para>
        /// It is done by re-resolving the sizes rather than by <c>Desktop.Scale</c>: scaling the desktop also
        /// scales the full-screen scrim, which then stops covering the frame.
        /// </para>
        /// </summary>
        private const int MENU_DESIGN_HEIGHT = 2160;

        /// <summary>
        /// The narrowest width the menu's design figures fit at full scale, in the same 2160p units (#593). The
        /// pages are laid out for a landscape screen, and the widest is the settings page's three columns: measured
        /// in a 900×1400 window, 2160 (square) still cut its third column and 2560 is the first that holds it. A
        /// window narrower than that used to keep its height's scale and push the level picker's tiles and the
        /// settings' columns off the right edge; below this the menu scales by width instead, and at any aspect
        /// wider than 2560:2160 (about 1.19) nothing changes.
        /// <para>
        /// Since #686 the settings page is one column under a tab row, its plate about 1880 units across, so it no
        /// longer sets this. Since #685 the widest stacked page is High Scores: its rows and the plate's padding come to about
        /// 2590 units by their own figures (2380 + 2 × 106), which 2560 clipped by some fifteen units a side below about 1.2:1
        /// (found by review). 2600 holds it; at any aspect wider than 2600:2160 (about 1.2) nothing changes.
        /// </para>
        /// <para>
        /// It does not hold the layouts an enlarged interface builds on a wide screen (#1153: the Scene grid, the Jukebox's
        /// three columns, About and High Scores beside a rail), up to 3448 units across. Those are built only on a screen at
        /// least <see cref="Screens.WideMenuLayout.MIN_ASPECT"/> wide, and each states its width
        /// (<see cref="Screens.MenuPage.RequiredWidth"/>), which <see cref="FitPage"/> brings it down to.
        /// </para>
        /// </summary>
        private const int MENU_MIN_DESIGN_WIDTH = 2600;

        /// <summary>
        /// The height the menu is laid out for: the viewport's own, or less where the window is too narrow for the
        /// design (<see cref="MENU_MIN_DESIGN_WIDTH"/>). Every scale and every rebuild decision is taken off this
        /// rather than off the raw height, so a narrow window rebuilds when its width changes too.
        /// </summary>
        private int MenuLayoutHeight
        {
            get
            {
                Microsoft.Xna.Framework.Graphics.Viewport viewport = GraphicsDevice.Viewport;
                //A screen held close draws the interface larger (#1052, UiScale), but never wider than the widest stacked page
                //holds; the wider layouts of a wide screen state their own width (#1153, MenuPage.RequiredWidth, FitPage)
                return Math.Min((int)(viewport.Height * UiScale), viewport.Width * MENU_DESIGN_HEIGHT / MENU_MIN_DESIGN_WIDTH);
            }
        }

        /// <summary>
        /// The physical height, in inches, of the screen the interface is sized for at the design's own size (#1052): about
        /// a laptop's. A shorter screen, which is held closer, gets the interface larger in proportion
        /// (<see cref="UiScale"/>).
        /// </summary>
        private const float UI_REFERENCE_HEIGHT_INCHES = 4.5f;

        /// <summary>The most a small screen enlarges the interface (#1052).</summary>
        private const float UI_SCALE_MAX = 1.8f;

        private float _uiScale = -1f;

        /// <summary>
        /// How much larger than its design the interface is drawn on this display (#1052): 1 on a monitor, a television or
        /// any display whose physical size is not known, and on a phone held landscape the reference height over the
        /// screen's own, at most <see cref="UI_SCALE_MAX"/>. The vivo X300 Ultra's screen is about 2.8 inches tall, so its
        /// menus and HUD are drawn about 1.6 times their design size: what reads at arm's length on a monitor reads at a
        /// phone's distance. It multiplies the layout height every size is resolved from, so the menus, the HUD and the
        /// fonts grow together; a page that then overruns the screen is laid out for the width instead.
        /// </summary>
        internal float UiScale
        {
            get
            {
                if (_uiScale < 0f)
                {
                    _uiScale = 1f;
                    //The command line's height first (inches=, #1073): a phone's on a monitor shows the phone's layout
                    float inches = _screenInches;
                    if (inches > 0f || Platform.DisplayRefresh.TryGetPhysicalHeightInches(out inches))
                    {
                        _uiScale = Math.Clamp(UI_REFERENCE_HEIGHT_INCHES / inches, 1f, UI_SCALE_MAX);
                        _uiInches = inches;
                    }
                    Console.WriteLine(_uiScale > 1f
                        ? $"[ui] the screen is {inches:0.0} in tall: the interface is drawn at {_uiScale:0.00}x"
                        : "[ui] the interface is drawn at its design size");
                }

                return _uiScale;
            }
        }

        //The screen's physical height the interface was sized for (UiScale), 0 where none is known
        private float _uiInches;

        //The tree the [touch] line was last written for (ReportTouchTargets)
        private Widget _touchReportedFor;

        /// <summary>
        /// The <c>[touch]</c> line (#1181): on an enlarged interface (a phone, or the desktop's <c>inches=</c> emulation of one),
        /// once a page's tree has been laid out, every button on it a finger can press, by its words, with its height in
        /// millimetres on the screen the interface is sized for, and the least of them. What makes "every target is about
        /// 9 mm" a measurement rather than a design figure: it is the height Myra laid the slab out at, after the page's fit.
        /// Once per tree put up, never per frame; nothing on a monitor, whose physical height is not known.
        /// </summary>
        private void ReportTouchTargets(MenuPage page)
        {
            Widget root = _desktop.Root;
            if (_uiInches <= 0f || UiScale <= 1f || root == null || ReferenceEquals(root, _touchReportedFor)) return;
            _touchReportedFor = root;

            float millimetresPerPixel = _uiInches * 25.4f / GraphicsDevice.Viewport.Height;
            System.Text.StringBuilder line = new();
            float least = float.MaxValue;
            string leastName = null;
            int count = 0;

            void Walk(Widget widget)
            {
                if (widget == null || !widget.Visible) return;

                if (widget is Button button)
                {
                    string name = TargetName(button.Content) ?? "button";
                    //The slab as drawn: the bounds less the margin, which Myra counts inside an explicit height (the menu's
                    //buttons have no border)
                    float mm = (button.Bounds.Height - button.Margin.Top - button.Margin.Bottom) * millimetresPerPixel;
                    line.Append(count++ == 0 ? " " : ", ").Append(name).Append(' ')
                        .Append(mm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(" mm");
                    if (mm < least)
                    {
                        least = mm;
                        leastName = name;
                    }
                    return;
                }

                if (widget is ScrollViewer scroller) Walk(scroller.Content);
                else if (widget is IContainer container)
                    foreach (Widget child in container.Widgets) Walk(child);
            }

            Walk(root);
            if (count == 0) return;

            Console.WriteLine($"[touch] {page.GetType().Name} at {(UiScale * page.LayoutFit).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}x,"
                + $" {count} targets:{line}; the least {least.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} mm ({leastName})");
        }

        /// <summary>What a target says, for the <c>[touch]</c> line: its first words, or the media symbol it draws; null for neither.</summary>
        private static string TargetName(Widget widget)
        {
            switch (widget)
            {
                case Label { Text: { Length: > 0 } text }:
                    //A label's own line breaks would break the log's line
                    return text.Replace('\n', ' ');
                //Bracketed, so About's page arrow (the Back triangle) is not read as the page's Back
                case Screens.MediaGlyph glyph:
                    return "[" + glyph.Shape + "]";
                case IContainer container:
                    foreach (Widget child in container.Widgets)
                        if (child.Visible && TargetName(child) is string name) return name;
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>
        /// How much the viewport has to change before the widget tree is rebuilt at the new size, in pixels
        /// of height. A live window drag reports a new size every frame, and each rebuild asks the font
        /// system for glyphs at another size; quantizing bounds a drag across the whole screen to a couple of
        /// dozen rebuilds instead of hundreds, and the sizes are never more than this far out meanwhile.
        /// </summary>
        private const int MENU_REBUILD_QUANTUM = 32;

        private float _menuScale = 1f;
        private int _menuBuiltForHeight = -1;

        /// <summary>
        /// The game's name, as the player sees it — on the menu and in the window's title bar. <c>BS3D</c>
        /// stays the shorthand the repository, the assembly and this file's namespace are named for; it is
        /// not what the game is called.
        /// </summary>
        internal const string GAME_TITLE = "Bubble Shooter 3D";

        private const int MENU_BUTTON_WIDTH = 1000;
        internal const int MENU_COLUMN_SPACING = 26;

        /// <summary>
        /// The width of a menu column in <b>pixels at the layout in force</b> — the figure every entry is cut
        /// to (<see cref="MenuButton(string, Action, out Label)"/> sets it as an explicit <c>Width</c>), exposed so anything else that has
        /// to line up in the same stack can be cut to the same one rather than to a second copy of the number.
        /// The result screen's score panel is what asked for it (#179): it is the only plate that stands beside
        /// the buttons instead of under them, and auto-sizing to a few short numbers left it visibly narrower.
        /// </summary>
        internal int MenuColumnWidth => Scaled(MENU_BUTTON_WIDTH);

        //A plate's inset around what it holds (see Plate), in design units.
        private const int MENU_PLATE_PADDING_X = 106;
        private const int MENU_PLATE_PADDING_Y = 67;

        /// <summary>
        /// How wide the content of a plate cut to <see cref="MenuColumnWidth"/> may be, in pixels at the layout in
        /// force — the result screen's, the one plate pinned to the column (#179). Wrapping text inside it has to
        /// know, because a Myra label wraps only against a width it is given (#397).
        /// </summary>
        internal int MenuColumnPlateContentWidth => MenuColumnWidth - 2 * Scaled(MENU_PLATE_PADDING_X);

        /// <summary>The space added between two lines of prose (#806), in pixels at the layout in force.</summary>
        internal int ProseLeading => Scaled(MENU_PROSE_LEADING);

        /// <summary>The space between two paragraphs (#806), one em of the small face, in pixels at the layout in force.</summary>
        internal int ParagraphGap => Scaled(MENU_PARAGRAPH_GAP);

        /// <summary>The widest a paragraph is set (#806), about 67 characters, in pixels at the layout in force.</summary>
        internal int ProseMeasure => Scaled(MENU_PROSE_MEASURE);

        //Held direction repeats: one step, a pause long enough that a deliberate single press stays single,
        //then a steady walk. Both are wall-clock seconds and not frame counts, or the list would run faster on
        //a faster machine — the same rule the rattle's phase and the menu's orbit follow.
        private const float NAV_REPEAT_DELAY = 0.42f;
        private const float NAV_REPEAT_INTERVAL = 0.11f;

        //Well past a resting stick's drift, and far enough in that a diagonal push does not step the list
        private const float NAV_STICK_DEADZONE = 0.55f;

        //A pointer has to move by more than its own jitter before it takes the focus back off the pad
        private const int NAV_MOUSE_WAKE_PIXELS = 6;

        //Entries are read at a glance and from across a room, so the type is set large. This used to say how
        //the TITLE was sized as well; the game's name is not set as type on any page since #248, so what is
        //left here is the sizes of everything else.
        private const int MENU_FONT_SMALL = 58;
        private const int MENU_FONT_BODY = 80;

        //A SECTION label, over rows set in the body face — added by #243, whose complaint was that the settings
        //headings were too small. They were smaller than the rows they head (58 against 80), which is a heading
        //upside down, and they were in the SMALL-PRINT face while those rows are in the display one. Above the
        //body size and well under the page heading's 124, which it must not compete with: one page has both.
        //MENU_FONT_SMALL could not simply be raised - eight other sites share it (About's paragraphs, four
        //picker labels, the scene list, the quality note, the unlock note), and every one of them IS small print.
        private const int MENU_FONT_SECTION = 96;
        private const int MENU_FONT_HEADING = 124;
        private const int MENU_FONT_TITLE = 170;

        //PROSE (#806, "Typesetting" in docs/game-shell/menu-look.md): a paragraph is the small face, and three figures
        //more set it. FontStashSharp sizes a face by its ascent-to-descent, so Inter at 58 has a line of 58 and an em of
        //48 (2048 of its 2478 units): a pitch of 1.21 em, tight for light type on a dark plate. MENU_PROSE_LEADING is
        //added between lines (Label.VerticalSpacing) for a pitch of 70, 1.46 em. MENU_PARAGRAPH_GAP is one em of the
        //face, two thirds of a line, between paragraphs. MENU_PROSE_MEASURE is the widest a paragraph is set: 67
        //characters of Inter at this size (22.3 units a character over the game's own copy, off the face's advance
        //widths), inside the 45 to 75 a reader's eye finds the next line from.
        private const int MENU_PROSE_LEADING = 12;
        private const int MENU_PARAGRAPH_GAP = 48;
        private const int MENU_PROSE_MEASURE = 1500;

        //The front end gets its own two sizes rather than growing the shared pair, and that is a constraint
        //rather than tidiness (#217). MENU_FONT_BODY is every button in the game, and the SETTINGS page is
        //what bounds it: thirteen rows once ran off the bottom of the window and took Back with them (#138),
        //and its column already stands close to the design height at the size above. MENU_FONT_TITLE is
        //shared too — the splash's card and the result screen's headings, one of which is the whole of
        //"CAMPAIGN COMPLETE". So the one page that wants to be loud is loud by itself, and the pages that
        //have a height budget keep theirs.
        //
        //THE FRONT END'S SECOND SIZE IS GONE WITH #248. It was MENU_FONT_GAME_TITLE = 240, the game's name
        //set as a Myra label in this corner, and the name is now 3D lettering in the scene instead
        //(Effects.TitleWordmark) — so the constant, the font it built and the accessor that handed it out went
        //with the label. It was not free to leave standing: a size is its own glyph ATLAS, rasterized out of
        //the display face on every menu rebuild, and the rebuild runs on every window resize past
        //MENU_REBUILD_QUANTUM. Its one lesson is worth keeping though, because it applies to every figure
        //below: the 30 %-of-a-16:9-frame width it was chosen for was MEASURED off a 1600x900 capture (483 of
        //1600 px), not estimated from an em box — Myra neither shrinks text to fit nor wraps it here, so type
        //too wide for its frame clips silently and no amount of reasoning about letter counts catches it.
        private const int MENU_FONT_FRONT_ENTRY = 108;

        //The result screen's star rating — a headline, but set in INTER at a heading's size rather than in
        //the display face like every other loud thing here: Anton carries no ★/☆ glyphs at all (checked in
        //the font, not assumed), and FontStashSharp would draw blanks where the rating should be. A size is
        //its own atlas, hence its own constant and its own GetFont below. Above HEADING now (#199): at 116
        //the rating read as body text wearing star glyphs — it is the headline a player reads at a glance
        //(#111), and at play distance four glyphs need title-adjacent weight to be read as one.
        private const int MENU_FONT_STARS = 140;

        //The level picker's tile, the one place a name and a rating have to share a box whose height is fixed
        //(#496, the owner at 3840x1600: "I don't see the stars on the levels any more"). The tile is 210 units
        //tall since #472, 186 inside MenuTile's padding, and it stacked a heading-size number (124), a small
        //name (58) and a small star row (58) - 252 units in a box of 186, so the star row was cut off the
        //bottom of every tile at every resolution for six days and nobody saw it go. Inter, for the glyphs;
        //its own size because MENU_FONT_SMALL is shared by eight other sites that are not boxed. 46 is where
        //the longest shipped name ("Phyllotaxis", 191) still fits the tile's narrowest inside (195 at Fit's
        //floor) - MEASURED with MeasureString, since Myra clips rather than shrinks. See LevelSelectPage.BuildTile.
        private const int MENU_FONT_TILE = 46;

        //The brightness ladder the settings button walks is Prazsky.Core.Render.BrightnessLadder (#711): percent of the
        //authored look, 70 to 130 with the default 100 in the middle, which says why it exists and why it walks up. It
        //lives in Core so the tests can state its promises; this file only shows it

        //The ladder the three volume rows walk: quarters from the authored mix down to silence, then back to
        //full. 100 % is the mix as tuned (the BASE/MUSIC/FANFARE constants in ProceduralAudio, GameMusic and
        //ProceduralMusic), and the player's gains only ever scale it — so retuning the mix never invalidates
        //what a setting means.
        private const float VOLUME_STEP = 0.25f;

        //The ladder the sensitivity rows walk is SensitivityLadder (#384), which says why it is written out, why it spans
        //what it does and why 1.25 is on it. Its own file so the tests can state its promises; this file only walks it

        //The player's rung, as the multiplier itself rather than an index - it is what the aim path wants every
        //frame, and an index would have to be resolved there instead.
        private float _mouseSensitivity = 1f;

        //The lean's own rung (#497), the same shape for the same reason
        private float _aimSensitivity = 1f;

        //The touch screen's rung (#1051), the same again
        private float _touchSensitivity = 1f;

        //The four volumes and the pad's row (#378) are read off _effective since #583: 1 is the authored mix,
        //and the "mute" argument holds the master at 0 without writing it (see EffectiveSettings).

        #endregion

        #region The menu's screens

        /// <summary>
        /// Boots Myra and builds the pages. Called once at the end of <see cref="LoadContent"/>: the menu is
        /// drawn over the live scene, so everything it stands on has to exist first. Each page is built once
        /// here; its tree is swapped into <see cref="_desktop"/>.Root as the player navigates, which is what
        /// keeps the menu out of the frame loop's allocation path.
        /// </summary>
        private void BuildMenu()
        {
            MyraEnvironment.Game = this;

            //Anton and Inter (both SIL OFL 1.1), embedded in the assembly so there is no path to get wrong and
            //nothing to install. Myra's own stylesheet carries a small bitmap font, which is fine for a tool
            //panel and far too coarse for a title. Each size is rasterized into its own atlas by GetFont, so
            //they are resolved once here rather than per label.
            _menuFontSystemDisplay ??= LoadEmbeddedFont("BS3D.Content.Fonts.Anton-Regular.ttf");  //loaded already for the HUD (#1146)
            _menuFontSystem ??= LoadEmbeddedFont("BS3D.Content.Fonts.Inter-Regular.ttf");  //loaded already for "Loading..." (#637)
            _menuFontSystemBold = LoadEmbeddedFont("BS3D.Content.Fonts.Inter-Bold.ttf");
            _menuFontSystemPrompt ??= LoadEmbeddedFont("BS3D.Content.Fonts.PromptFont.ttf");  //loaded already for the HUD (#1146)

            _menuFontSystemShadow = LoadEmbeddedFont("BS3D.Content.Fonts.Anton-Regular.ttf", new FontSystemSettings { GlyphRenderer = ShadowGlyph });
            //Two glyphs in it at most, Back's Esc and B
            _menuFontSystemPromptShadow = LoadEmbeddedFont("BS3D.Content.Fonts.PromptFont.ttf",
                new FontSystemSettings { GlyphRenderer = ShadowGlyph, TextureWidth = 512, TextureHeight = 512 });

            //What a /f[name] command in a label's text switches to (#996). FontStashSharp's rich text asks this for every
            //such command; Myra sets nothing here, so without it the command throws inside the layout
            RichTextDefaults.FontResolver = ResolveProseFont;

            _desktop = new Desktop();

            //Every finger that goes down is a gesture of its own (#1052): a drag of a list swallows only its own press
            _desktop.TouchDown += (_, _) => MenuScrollViewer.NewGesture();

            //Held for the life of the game rather than made per navigation: nothing is allocated on a button
            //press, and Contains<PausePage>() — which is how a shared page knows it is over a stopped game —
            //means something only if there is one pause page rather than a new one each time.
            _splashPage = new SplashPage(this);
            _mainMenuPage = new MainMenuPage(this);
            _pausePage = new PausePage(this);
            _quitConfirmPage = new QuitConfirmPage(this);
            _settingsPage = new SettingsPage(this);
            _nicknamePage = new NicknamePage(this);
            _welcomePage = new WelcomePage(this);
            _levelSelectPage = new LevelSelectPage(this, extras: false);
            _unfinishedPage = new LevelSelectPage(this, extras: true);
            _scenePage = new ScenePage(this);
            _extrasPage = new ExtrasPage(this);
            _jukeboxPage = new JukeboxPage(this);
            _aboutPage = new AboutPage(this);
            _levelBoardPage = new LevelBoardPage(this);
            _highScoresPage = new HighScoresPage(this);
            _topPlayersPage = new TopPlayersPage(this);
            _helpPage = new HelpPage(this);
            _resultPage = new ResultPage(this);
            _finalePage = new CampaignFinalePage(this);

            EnsureMenuLayout();

            //The backdrop is the bottom of the stack for the life of the program — the world every menu page
            //shows behind itself — and the game opens on the title card over it, which replaces itself with
            //the front end once its beat is up. Pushed after the trees exist, since a page puts its own tree
            //into the desktop the moment the stack makes it active.
            //
            //Or straight on the front end, when the player turned the intro off or the run said "nosplash"
            //(#621): the menu then stands where the splash would have, exactly as the splash's own Replace
            //leaves it, so nothing downstream can tell which way it arrived — and IsSplashUp is false from the
            //first frame, so the startup script's pages open on its first Update rather than waiting.
            _screens.Push(_backdrop);
            _screens.Push(ShowsSplash ? _splashPage : _mainMenuPage);
        }

        /// <summary>
        /// Builds the widget tree at the viewport's current size, and rebuilds it when that size has moved
        /// far enough to matter. Called from <see cref="Draw"/> right before the menu is rendered rather than
        /// hooked onto the resize event, so there is one place it can be out of date and it is the frame that
        /// is about to draw it — a fullscreen switch, a window drag and the first frame all come through here.
        /// </summary>
        private void EnsureMenuLayout()
        {
            MenuPage page = _screens.Active as MenuPage;
            if (ApplyMenuLayout(page?.LayoutFit ?? 1f) && page != null) ShowPage(page);

            //And the HUD's fonts for the same height, so a window resized in the menu has the chips' pictograms for its new
            //size read or baked on a worker before a level is built (#1146); nothing when the height has not moved
            EnsureHudFonts();
        }

        /// <summary>
        /// Resolves the menu's scale and fonts for the layout height times <paramref name="fit"/>, the page's own share
        /// (#1052). True when it changed anything, which is what a tree is rebuilt on (<see cref="MenuLayoutGeneration"/>).
        /// </summary>
        private bool ApplyMenuLayout(float fit)
        {
            int height = (int)(MenuLayoutHeight * fit);
            int quantized = height / MENU_REBUILD_QUANTUM;

            if (quantized == _menuBuiltForHeight) return false;

            _menuBuiltForHeight = quantized;
            _menuScale = height / (float)MENU_DESIGN_HEIGHT;

            //The slabs' corners and edges are design units too (#1305), resolved as they are drawn
            RoundedBrush.Scale = _menuScale;

            //Each size is its own rasterized atlas, so they are asked for once per rebuild and not per label.
            //Quantizing the rebuild is what keeps a drag from asking for a hundred slightly different sizes.
            //
            //Split by role, not by weight: the title, the entries a player picks from and a result's headings
            //are the loud type and are set in the display face; SMALL stays in Inter, because it is the size
            //About's paragraphs and a level's rules are read at and a condensed display face closes up there.
            _menuFontSmall = _menuFontSystem.GetFont(Scaled(MENU_FONT_SMALL));
            _menuFontLead = _menuFontSystemDisplay.GetFont(Scaled(MENU_FONT_SMALL));
            _menuFontStrong = _menuFontSystemBold.GetFont(Scaled(MENU_FONT_SMALL));
            //On an enlarged interface every entry and value is set at the front end's size (#1052, the owner: "the options on
            //the sub-screens as large as on the main menu, so the size does not jump"); at the design's size the pages keep
            //the body size their height budgets were measured against
            int body = UiScale > 1f ? MENU_FONT_FRONT_ENTRY : MENU_FONT_BODY;
            _menuFontBody = _menuFontSystemDisplay.GetFont(Scaled(body));
            _menuFontPrompt = _menuFontSystemPrompt.GetFont(Scaled(body * 6 / 5));
            _focusPromptInkCentre = PromptGlyph.InkCentreY(_menuFontPrompt);
            _focusPromptPadWidth = _menuFontPrompt.MeasureString(PromptGlyph.PAD_A).X;
            _focusPromptKeysWidth = _menuFontPrompt.MeasureString(PromptGlyph.KEY_ENTER).X;
            _menuFontPromptSmall = _menuFontSystemPrompt.GetFont(Scaled(MENU_FONT_SMALL));
            _menuFontHeading = _menuFontSystemDisplay.GetFont(Scaled(MENU_FONT_HEADING));
            //The DISPLAY face, not the small one it replaced: a section label over display-face rows belongs to them.
            _menuFontSection = _menuFontSystemDisplay.GetFont(Scaled(MENU_FONT_SECTION));
            _menuFontTitle = _menuFontSystemDisplay.GetFont(Scaled(MENU_FONT_TITLE));
            _menuFontStars = _menuFontSystem.GetFont(Scaled(MENU_FONT_STARS));
            _menuFontTile = _menuFontSystem.GetFont(Scaled(MENU_FONT_TILE));

            //The front end's own, for the one page with no height budget to keep (#217). It was two until
            //#248 took the game's name out of the widget tree — see MENU_FONT_FRONT_ENTRY's own note.
            _menuFontFrontEntry = _menuFontSystemDisplay.GetFont(Scaled(MENU_FONT_FRONT_ENTRY));
            _menuFontFrontShadow = _menuFontSystemShadow.GetFont(_menuFontFrontEntry.FontSize);
            _menuFontPromptShadow = _menuFontSystemPromptShadow.GetFont(_menuFontPrompt.FontSize);

            //The trees themselves are NOT rebuilt here: each page rebuilds its own the next time it is asked
            //for one, against this generation (MenuLayoutGeneration). A page the player never opens never
            //builds a tree at all, where this used to rebuild all eight on every step of a window drag.
            //
            //The caller re-asserts the page the player was on (EnsureMenuLayout), which is what pulls its tree through
            //at the new size, and with it everything ShowPage keeps in step.
            return true;
        }

        /// <summary>The page whose tree is being built, so a scroller can tell it what it cuts (#1052); null otherwise.</summary>
        internal Screens.MenuPage PageBuilding { get; set; }

        /// <summary>
        /// The share of the screen's height a fitted page may fill (#1052): a little short of all of it, so a page brought down
        /// to fit does not stand against the screen's edges with its heading and Back. The share of its width too. The phone
        /// layout's rail pages keep a little under it (<c>MenuPage.RAIL_ROOM</c>), so they are never brought down.
        /// </summary>
        internal const float FIT_ROOM = 0.96f;

        /// <summary>
        /// Whether the game runs on a phone (#1052): no window to make fullscreen, no keyboard with keys F10 to F12 or lamps to
        /// light. What the menus leave out there rather than show as a row that does nothing.
        /// </summary>
        internal static bool OnPhone => OperatingSystem.IsAndroid();

        //A phone's typing (#1052): the system's text dialog, behind the seam its step is tested through (#1182)
        private Screens.PhoneTyping _phoneTyping;

        /// <summary>
        /// A phone's typing (#1052): a page that takes the keyboard gets the system's own text dialog
        /// (<c>KeyboardInput.Show</c>), opening on what is typed so far. What its answer and its cancel do to the page, and when
        /// it is asked again, is <see cref="Screens.PhoneTyping"/>'s: a cancel is the page's Esc only where the page says so
        /// (<c>MenuPage.TypingDialogEscapes</c>), so on the note it leaves the page and its text as they were (#1182).
        /// </summary>
        private void StepPhoneTyping()
        {
            if (!OnPhone) return;

            _phoneTyping ??= new Screens.PhoneTyping(
                (title, description, text) => Microsoft.Xna.Framework.Input.KeyboardInput.Show(title, description, text),
                () => Microsoft.Xna.Framework.Input.KeyboardInput.IsVisible, page => TouchOnTypingField((MenuPage)page));
            _phoneTyping.Step(_screens.Active as MenuPage);
        }

        /// <summary>Whether a finger is down on the page's typing field (#1052).</summary>
        private static bool TouchOnTypingField(MenuPage page)
        {
            if (page.TypingField is not Widget field || !field.Visible) return false;

            Microsoft.Xna.Framework.Input.Touch.TouchCollection touches = Microsoft.Xna.Framework.Input.Touch.TouchPanel.GetState();
            if (touches.Count == 0) return false;

            Rectangle box = field.ActualBounds;
            Point corner = field.ToGlobal(new Point(box.X, box.Y));
            Rectangle global = new(corner.X, corner.Y, box.Width, box.Height);
            foreach (Microsoft.Xna.Framework.Input.Touch.TouchLocation touch in touches)
                if (global.Contains((int)touch.Position.X, (int)touch.Position.Y)) return true;
            return false;
        }

        /// <summary>The least a page's fit may take the interface down to: the design's own size, which every page fits.</summary>
        private float FitFloor => 1f / UiScale;

        /// <summary>
        /// Lays <paramref name="page"/> out at the interface scale and, where that makes it taller than the screen or the width
        /// it states (<see cref="Screens.MenuPage.RequiredWidth"/>) wider, at the smaller scale it fits (#1052): the page
        /// measured as Myra lays it out, its share brought down by the overrun, at
        /// most three passes since a font's sizes round. Only where the interface is drawn larger than its design
        /// (<see cref="UiScale"/>): at the design's size every page fits by construction, and a monitor's menus are left
        /// exactly as they were.
        /// </summary>
        private void FitPage(MenuPage page)
        {
            Microsoft.Xna.Framework.Graphics.Viewport viewport = GraphicsDevice.Viewport;
            Point size = new(viewport.Width, viewport.Height);
            if (page.LayoutFitFor != size)
            {
                //Every page starts from the front end's scale, so a page that fits is drawn at the size the main menu is and
                //none jumps above it; only a page that does not fit goes below (#1052, the owner's "as consistent as
                //possible")
                page.LayoutFit = page == _mainMenuPage ? 1f : MenuFit;
                page.LayoutFitFor = size;
            }

            for (int pass = 0; pass < FIT_PASSES; pass++)
            {
                ApplyMenuLayout(page.LayoutFit);
                if (UiScale <= 1f || page.LayoutFit <= FitFloor) return;

                //Measured with what this visit shows (a result's clear or fail, the resume entry), not the last visit's: a
                //tree kept from before still carries what Refresh wrote onto it then. Refresh before the tree is read: a
                //Refresh that finds its tree built for another width or switch throws it away (the picker, the benchmark
                //page), and the tree measured and let out must be the one put up, not the one thrown away (a fresh tree is
                //refreshed by its build)
                page.Refresh();
                Widget root = page.Root;

                Point need = root.Measure(new Point(viewport.Width, viewport.Height * 4));
                need.Y += page.ScrollShortfall;
                int room = (int)(viewport.Height * FIT_ROOM);
                int wide = page.RequiredWidth, roomWide = (int)(viewport.Width * FIT_ROOM);
                if (need.Y <= room && wide <= roomWide)
                {
                    //It fits with every must-fit scroller's whole content: let each out to it. Myra counts a widget's margin
                    //inside its height, so the scroller's own bands go on top of its content. Let out, they cut nothing: a
                    //tree kept for the next visit must not be measured with this one's cut added again
                    foreach ((ScrollViewer scroller, int natural) in page.MustFitScrollers)
                    {
                        int whole = natural + scroller.Margin.Top + scroller.Margin.Bottom;
                        if (scroller.MaxHeight is int bound && whole > bound) scroller.MaxHeight = whole;
                    }
                    page.ScrollShortfall = 0;
                    return;
                }

                //A page with a long part scrolls it first and keeps the menus' size (#1052); only what that cannot take is shrunk
                if (wide <= roomWide && page.ScrollTallPart(need.Y - room))
                {
                    pass--;
                    continue;
                }

                float share = Math.Min(need.Y > room ? room / (float)need.Y : 1f, wide > roomWide ? roomWide / (float)wide : 1f);
                float fit = Math.Max(FitFloor, page.LayoutFit * share);

                //A step inside the layout's rebuild quantum would change nothing, and the same tree measured again would be
                //shrunk again: the next quantum down at least
                int layout = MenuLayoutHeight;
                if ((int)(layout * fit) / MENU_REBUILD_QUANTUM == (int)(layout * page.LayoutFit) / MENU_REBUILD_QUANTUM)
                    fit = Math.Max(FitFloor, ((int)(layout * page.LayoutFit) / MENU_REBUILD_QUANTUM * MENU_REBUILD_QUANTUM - 1)
                        / (float)layout);

                Console.WriteLine($"[ui] {page.GetType().Name} is {need.Y} px tall and needs {wide} px across on a "
                    + $"{viewport.Width}x{viewport.Height} screen: laid out at {UiScale * fit:0.00}x");
                page.LayoutFit = fit;
            }

            //The last pass's fit, laid out now rather than at the next Draw
            ApplyMenuLayout(page.LayoutFit);
        }

        //How many times a page is measured and brought down at most: a font's sizes round, so one step can fall short
        private const int FIT_PASSES = 4;

        //The front end's fit, and the viewport it was found for (#1052)
        private float _menuFit = 1f;
        private Point _menuFitFor;

        /// <summary>
        /// The share of the interface scale the menus are drawn at on an enlarged interface (#1052): the front end's own fit,
        /// which every other page starts from. Found by fitting the front end, once per viewport, whichever page asks first.
        /// </summary>
        private float MenuFit
        {
            get
            {
                Point size = new(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
                if (_menuFitFor == size || UiScale <= 1f) return UiScale <= 1f ? 1f : _menuFit;

                _menuFitFor = size;
                FitPage(_mainMenuPage);
                _menuFit = _mainMenuPage.LayoutFit;
                return _menuFit;
            }
        }

        /// <summary>
        /// Bumped whenever the menu is laid out at a new size. A page holds the generation its tree was built
        /// for and rebuilds when they differ — which is how a rebuild reaches a page that is not on screen at
        /// the moment the window is resized.
        /// </summary>
        internal int MenuLayoutGeneration => _menuBuiltForHeight;

        /// <summary>A 2160p design figure at the viewport's actual size. Never below one pixel.</summary>
        internal int Scaled(int designUnits) => Math.Max(1, (int)MathF.Round(designUnits * _menuScale));

        internal Thickness ScaledThickness(int horizontal, int vertical) =>
            new(Scaled(horizontal), Scaled(vertical));

        internal Thickness ScaledThickness(int left, int top, int right, int bottom) =>
            new(Scaled(left), Scaled(top), Scaled(right), Scaled(bottom));

        /// <summary>
        /// Reads one TTF out of the assembly's own resources into a <see cref="FontSystem"/>. Throws with the
        /// resource name in the message if it is not there, rather than letting the copy below fault on a null
        /// stream: the name is a string that has to agree with the .csproj's <c>EmbeddedResource</c> items and
        /// with the file's own path, and a bare <see cref="NullReferenceException"/> on startup says nothing
        /// about which of the three moved.
        /// </summary>
        private static FontSystem LoadEmbeddedFont(string resourceName, FontSystemSettings settings = null)
        {
            FontSystem system = settings == null ? new() : new(settings);

            using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
                ?? throw new FileNotFoundException($"Embedded font resource not found: {resourceName}", resourceName);
            using MemoryStream buffer = new();

            stream.CopyTo(buffer);
            system.AddFont(buffer.ToArray());

            return system;
        }

        /// <summary>
        /// How the shadow font systems put a glyph into their atlas (#1423): its coverage softened by
        /// <see cref="Screens.SoftShadow"/>, written as premultiplied white, as the library's own renderer writes one.
        /// </summary>
        private static void ShadowGlyph(byte[] coverage, byte[] texels, GlyphRenderOptions options)
        {
            Point size = options.Size;
            if (options.Effect == FontSystemEffect.Blurry) Screens.SoftShadow.Soften(coverage, size.X, size.Y, options.EffectAmount);

            for (int i = 0; i < size.X * size.Y; i++)
                texels[i * 4] = texels[i * 4 + 1] = texels[i * 4 + 2] = texels[i * 4 + 3] = coverage[i];
        }

        /// <summary>
        /// The face a <c>/f[name]</c> command in a paragraph switches to (#996, <see cref="Screens.MenuPage"/>'s
        /// <c>LeadIn</c> and <c>Strong</c>): the display face for a lead-in, Inter Bold for a strong word, both at the small
        /// face's size, so a paragraph that carries one is set and measured as one label of one line height. Read at the
        /// moment a label lays its text out, so it always hands over the fonts of the layout in force. An unknown name
        /// throws: it is a typo in copy, and a run that drew it in the plain face would hide it.
        /// </summary>
        private SpriteFontBase ResolveProseFont(string name) => name.Trim() switch
        {
            PROSE_FONT_LEAD => _menuFontLead,
            PROSE_FONT_STRONG => _menuFontStrong,
            _ => throw new ArgumentException($"No prose face is named '{name}'", nameof(name)),
        };

        /// <summary>
        /// The display face at any size, for lettering that fits itself to the frame instead of taking a step of the menu's
        /// scale (the campaign finale's headline, #880).
        /// </summary>
        internal SpriteFontBase DisplayFontAt(float pixelSize) => _menuFontSystemDisplay.GetFont(pixelSize);

        /// <summary>The reading face (Inter) at any size, for the same lettering's message.</summary>
        internal SpriteFontBase ReadingFontAt(float pixelSize) => _menuFontSystem.GetFont(pixelSize);

        /// <summary>The page the splash hands over to when its beat is up.</summary>
        internal MainMenuPage MainMenuPage => _mainMenuPage;

        //The fonts and the palette are the frame's, not any one page's — every page is set in the same type
        internal SpriteFontBase MenuFontBody => _menuFontBody;

        /// <summary>
        /// PromptFont at the menu's own body size, for a page that draws real keycaps (#427's Help).
        /// <para>
        /// ⚠ It is resolved HERE and not taken from <c>HudFontPrompt</c>, which is the trap this answers: the
        /// HUD's fonts follow the HUD's own scale (<see cref="HudScaled"/>, the layout height alone) and are sized
        /// for the tutorial card's caption, so keycaps set in them stand far larger than the menu's line beside
        /// them and never follow a page's fit (<c>LayoutFit</c>) or the enlarged interface (<see cref="UiScale"/>).
        /// They do exist on a menu page (<see cref="EnsureHudFonts"/> runs from the load and from
        /// <c>EnsureMenuLayout</c>, #1146), so nothing fails to draw: the keys are only the wrong size.
        /// </para>
        /// <para>
        /// A fifth over the body size, because PromptFont fills its em with a rounded keycap while a line of
        /// the display face stands well short of one — the same relation <c>HUD_FONT_PROMPT</c> holds to the
        /// tutorial card's caption, and arrived at the same way, by looking at it.
        /// </para>
        /// </summary>
        internal SpriteFontBase MenuFontPrompt => _menuFontPrompt;

        /// <summary>
        /// Whether the menus draw the pad's prompts rather than the keyboard's (#799): B rather than Escape on Back, LB and
        /// RB rather than the arrow keys beside a page turn, A rather than Enter on the focused entry. The last device that
        /// gave a menu any input decides (<see cref="NotePromptHand"/>), so the prompts follow the hand the way the
        /// tutorial's cards do, and a pad lying beside a keyboard player changes nothing until it is touched (#817's rule).
        /// A pause starts from the session's hand and a level starts from this one, so the menus and the cards agree about
        /// what the player is holding. The <c>pad</c> argument pins it for the run.
        /// </summary>
        internal bool PromptsForPad => _promptsForPad;

        /// <summary>
        /// Whether the menus' last input was a finger on the screen (#1052): then no key and no button is drawn beside an
        /// entry, since the entry itself is what a finger presses. Set by the same note as <see cref="PromptsForPad"/>.
        /// </summary>
        internal bool PromptsForTouch => _promptsForTouch;

        private bool _promptsForTouch;

        //The "touch" argument (testing only): the hand pinned to the screen, and a touch screen said to be there
        private bool _touchPinned;

        /// <summary>
        /// Whether the <c>touch</c> argument pins the hand to the screen (testing only): the phone's hand on a monitor, so
        /// what only a phone tells a finger (the note's tap-to-type line, #1149) is laid out where it can be photographed.
        /// </summary>
        internal bool TouchPinned => _touchPinned;

        /// <summary>
        /// Whether there is a touch screen to play on: the panel the window reports, or the <c>touch</c> argument standing
        /// in for one on a monitor, so the rows and the Help paragraph only a finger gets (<i>Touch sensitivity</i>, <i>Aim
        /// on the right</i>, Help's touch scheme) are laid out where they can be photographed without the phone (#1073).
        /// </summary>
        internal bool TouchScreenPresent => _touchPinned || Microsoft.Xna.Framework.Input.Touch.TouchPanel.GetCapabilities().IsConnected;

        /// <summary>
        /// Whether play's hand was the screen on its last frame (#1052), written by the session while it runs: a page that
        /// opens over play (the pause, the result) is then drawn for a finger from its first frame, where the menus' own note
        /// would wait for the next touch and show a keyboard's Esc meanwhile.
        /// </summary>
        internal bool PlayHandIsTouch { get; set; }

        /// <summary>
        /// Moves <see cref="PromptsForPad"/> to whichever device gave input this frame: a pad button, a stick or a trigger
        /// past its dead zone is the pad; a key held, a mouse button or the pointer moving further than the walk's own
        /// wake distance is the keyboard and mouse. The pad is asked first, so a frame with both says pad - the one that
        /// shows the player the buttons they cannot otherwise find. Nothing is allocated.
        /// </summary>
        private void NotePromptHand(KeyboardState keyboard, GamePadState pad, MouseState mouse)
        {
            bool pointerMoved = Math.Abs(mouse.X - _promptMouseAt.X) > NAV_MOUSE_WAKE_PIXELS
                || Math.Abs(mouse.Y - _promptMouseAt.Y) > NAV_MOUSE_WAKE_PIXELS;
            if (pointerMoved) _promptMouseAt = new Point(mouse.X, mouse.Y);

            if (_promptsPinned) return;

            bool padTouched = Math.Abs(pad.ThumbSticks.Left.X) > NAV_STICK_DEADZONE || Math.Abs(pad.ThumbSticks.Left.Y) > NAV_STICK_DEADZONE
                || Math.Abs(pad.ThumbSticks.Right.X) > NAV_STICK_DEADZONE || Math.Abs(pad.ThumbSticks.Right.Y) > NAV_STICK_DEADZONE
                || pad.Triggers.Left > NAV_STICK_DEADZONE || pad.Triggers.Right > NAV_STICK_DEADZONE;

            for (int i = 0; !padTouched && i < PROMPT_PAD_BUTTONS.Length; i++)
                //On Android the pad's Back is the system's back gesture (#1052), a finger's as often as a pad's
                padTouched = pad.IsButtonDown(PROMPT_PAD_BUTTONS[i]) && !(OperatingSystem.IsAndroid() && PROMPT_PAD_BUTTONS[i] == Buttons.Back);

            if (padTouched)
            {
                _promptsForPad = true;
                _promptsForTouch = false;
            }
            else if (pointerMoved || keyboard.GetPressedKeyCount() > 0
                     || mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed)
            {
                _promptsForPad = false;
                _promptsForTouch = false;
            }
            //A finger on the screen (#1052). Myra reads the touches too and only asks whether one is down, so a second read
            //here takes nothing from it (TouchPanel ages a press to a move on every read)
            else if (Microsoft.Xna.Framework.Input.Touch.TouchPanel.GetState().Count > 0)
            {
                _promptsForPad = false;
                _promptsForTouch = true;
            }
        }

        /// <summary>
        /// PromptFont at the small face's size (#725), for a glyph that stands in a line of small print: the cup beside a
        /// board's top three. Not <see cref="MenuFontPrompt"/>, which is a fifth over the body size for a keycap.
        /// </summary>
        internal SpriteFontBase MenuFontPromptSmall => _menuFontPromptSmall;
        internal SpriteFontBase MenuFontSmall => _menuFontSmall;

        /// <summary>
        /// The reading face's bold cut at the small face's size: what a strong word switches to inside a line
        /// (<see cref="PROSE_FONT_STRONG"/>), and a fact list's labels beside their prose (<c>MenuPage.FactList</c>, #1154).
        /// </summary>
        internal SpriteFontBase MenuFontStrong => _menuFontStrong;
        internal SpriteFontBase MenuFontHeading => _menuFontHeading;
        internal SpriteFontBase MenuFontSection => _menuFontSection;
        internal SpriteFontBase MenuFontTitle => _menuFontTitle;
        internal SpriteFontBase MenuFontStars => _menuFontStars;
        internal SpriteFontBase MenuFontTile => _menuFontTile;

        /// <summary>The display face at the small face's size, a lead-in's (#996): Help's odd-ball cards name their ball in it (#1183).</summary>
        internal SpriteFontBase MenuFontLead => _menuFontLead;

        //What the pages ask the game about itself. Read-only: a page shows state and asks for an action, and
        //nothing here lets it write one directly.
        internal bool HasSession => _gameplayScreen != null && _gameplayScreen.IsBuilt;

        /// <summary>The level the session standing plays (0-based), for the pause's level card (#1184); read only with a session.</summary>
        internal int SessionLevel => _gameplayScreen.LevelIndex;

        /// <summary>The session's attempt so far, for the pause's level card (#1184): see <see cref="GameplayScreen.RunSoFar"/>.</summary>
        internal (int? BallsLeft, int Score, int LevelBalls) SessionRun => _gameplayScreen.RunSoFar;

        internal bool IsFullscreen => _fullscreen;
        internal int SupersampleFactor => _supersampleFactor;
        internal float Exposure => _exposure;

        /// <summary>The brightness the row shows (#711): the exposure as a whole percent of the authored look.</summary>
        internal int BrightnessPercent => BrightnessLadder.PercentOf(_exposure);
        internal byte SkyDomeNumber => _skyDome;
        internal bool IsFpsOverlayVisible => _info.Visible;

        /// <summary>What the FPS limit row reads: "Monitor" or "Unlimited", and on a phone the display's rate or its own 60 Hz (#1070, #1074).</summary>
        internal string FpsLimitLabel => PhoneTiers.FpsLimitLabel(_uncappedFps, PhoneTiers.Phone, _displayRefreshHz, Platform.DisplayRefresh.FastestHz, _phoneSixtyHz);

        internal float MasterVolume => _effective.MasterVolume;
        internal float SfxVolume => _effective.SfxVolume;
        internal float MusicVolume => _effective.MusicVolume;
        internal float AmbienceVolume => _effective.AmbienceVolume;
        internal float RumbleStrength => _effective.RumbleStrength;
        internal bool IsKeyboardLightingEnabled => _effective.KeyboardLighting;

        /// <summary>
        /// The player's aim dial (#384), read by <c>GameplayScreen</c> straight into
        /// <c>MouseAim.ApplyCursor</c>'s rate scale. <b>Read where it is used and never pushed</b>, which is
        /// <see cref="IsDropCinematicEnabled"/>'s pattern and matters more here: this page can be opened from
        /// the pause, so the row can move under a level that is already running and a copy handed to the
        /// session at its start would be the stale one.
        /// </summary>
        internal float MouseSensitivity => _mouseSensitivity;

        /// <summary>
        /// The player's dial on the lean's own rate (#497): what the session multiplies the cursor's rate by
        /// as precise aim blends in, on top of <see cref="MouseSensitivity"/> and of the lens's FOV-ratio
        /// slowing — so 100 % is #384's feel exactly and the row is the player's number over it. Read where it
        /// is used, as the general one is, for the same reason.
        /// </summary>
        internal float AimSensitivity => _aimSensitivity;

        /// <summary>The player's dial on a finger's aim (#1051), read where it is used as the others are.</summary>
        internal float TouchSensitivity => _touchSensitivity;

        /// <summary>Whether the touch screen aims on its right side (#1050), read where it is used.</summary>
        internal bool TouchAimOnRight => _settings.TouchAimOnRight;

        /// <summary>Whether precise aim toggles rather than holds (#1054), read where it is used.</summary>
        internal bool PreciseAimToggles => _settings.PreciseAimToggle;

        internal bool IsAberrationEnabled => _effective.Aberration;
        internal bool IsGrainEnabled => _effective.Grain;

        /// <summary>
        /// Whether this build has the resolve the lens's two looks (the aberration and the grain) are made in. The Potato
        /// path has none (#789): it draws straight into the back buffer, so its two Settings rows show "(tier)" by an unticked box and do
        /// nothing, as the Quality rows do when locked (#796).
        /// </summary>
        internal static bool HasLensLooks => !PotatoPath;
        internal bool IsMotionBlurEnabled => _effective.MotionBlur;

        /// <summary>
        /// Whether this frame is motion-blurred (#402): the player's row AND the tier's entry, since a rung that
        /// cannot afford the passes gives them up whatever the row says. Read by the session each frame.
        /// </summary>
        internal bool MotionBlurActive => _effective.MotionBlur && QualityPreset.Presets[(int)_quality].MotionBlur
            && ScriptedPlay.Current?.MotionBlurFlippedOff(_wallClock) != true;
        internal bool IsDropCinematicEnabled => _effective.DropCinematic && !_launchNoDropCinematic;

        //The tutorial's switch (#189), read by the session every frame on MouseSensitivity's argument: the row
        //can move under a level standing paused behind the settings page. Never in a capture run (#946): a card is a HUD.
        internal bool IsTutorialEnabled => _effective.Tutorial && _capture == null;

        /// <summary>The Settings row "Intro logo" (#621): the player's answer, as the file holds it.</summary>
        internal bool IsIntroLogoEnabled => _effective.IntroLogo;

        /// <summary>
        /// Whether this boot opens on the splash (#621): the player's row, unless the run said <c>nosplash</c>.
        /// Asked once, by <see cref="BuildMenu"/>; a click on the row afterwards is for the next launch.
        /// </summary>
        private bool ShowsSplash => (_effective.IntroLogo || CaptureFilmsSplash) && !_noSplash;
        internal SceneKind Scene => _scene;

        //DropCinematic's own submerge pull (#193) reads this once at Begin rather than holding a
        //SceneRenderer reference — meaningless off the sea, where nothing asks for it.
        internal float SeaLevelY => _sceneRenderer?.SeaLevelY ?? POTATO_NO_SEA_Y;

        /// <summary>
        /// What the scene has over (<paramref name="x"/>, <paramref name="z"/>) - the cavern's vault, the Big Top's canvas - or
        /// infinity under an open sky (<see cref="SceneRenderer.RoofAbove"/>): what the front end's pass over the glass stays
        /// under (#1214).
        /// </summary>
        internal float RoofAbove(float x, float z) => _sceneRenderer?.RoofAbove(_scene, x, z) ?? float.PositiveInfinity;

        /// <summary>
        /// <see cref="SeaLevelY"/> on the Potato path (#789), which has no sea to stand a level on: far enough below
        /// anything a camera reaches that the drop cinematic's pull under the water never starts.
        /// </summary>
        private const float POTATO_NO_SEA_Y = -10000f;

        /// <summary>
        /// Where the live scene would have a camera look to show itself off, and null when it has no such
        /// point, there is no renderer yet (#289), or the scenery is not drawn (#808: the tours aimed at a landmark that is
        /// not there). Forwarded one answer at a time the way
        /// <see cref="SeaLevelY"/> is, rather than handing the renderer out: what the chapter intro wants is
        /// a viewpoint, not a scene renderer, and the scene it wants it for is this game's own.
        /// </summary>
        /// <param name="bearing">The caller's rolled bearing — half the scenes build their point out of it.</param>
        internal SceneViewpoint? SceneViewpointAt(float bearing) =>
            SceneryShown && _sceneRenderer != null && _sceneRenderer.TryGetViewpoint(_scene, bearing, out SceneViewpoint viewpoint)
                ? viewpoint
                : null;

        /// <summary>
        /// How much of the sun a lens will see past the clouds that many seconds from now, or null where no sun's shafts are
        /// drawn: on Low and Medium, which draw no heaps either, and on a phone at any tier (<see cref="GraphicsSupport.SunShafts"/>).
        /// </summary>
        private Func<Vector3, float, float> SunSeenAhead
        {
            get
            {
                if (!GraphicsSupport.SunShafts || !CloudVolumesShown || _rig == null) return null;
                Vector3 sun = _rig.SunDirection;
                return (lens, seconds) =>
                {
                    //The frame's own statement of it (BeginSceneDraw) is not made yet when a level opens
                    _clouds.Time = _wallClock;
                    return _cloudVolumes.SunSeenAhead(lens, sun, _clouds, seconds);
                };
            }
        }

        /// <summary>
        /// The live scene's own shots to cut together ahead of its chapter tour, or null for a scene with none —
        /// see <see cref="BS3D.Effects.IntroPrologues"/>, where the dispatch and its reasons live since #596.
        /// </summary>
        /// <param name="fieldOfView">The frame the tour ends on, which each shot widens from.</param>
        /// <param name="random">The intro's own roll.</param>
        /// <param name="gamePosition">Where the lens stands when the intro hands the camera back.</param>
        /// <param name="gameTarget">What it looks at there.</param>
        internal BS3D.Effects.IntroShot[] IntroPrologue(float fieldOfView, Random random, Vector3 gamePosition, Vector3 gameTarget) =>
            //None where no scenery is drawn (the Potato path, #789, and the Scenery row off, #808): the shots are of the
            //backdrop's own features
            !SceneryShown ? null : BS3D.Effects.IntroPrologues.For(_scene,
                new BS3D.Effects.IntroContext(_sceneRenderer, _city, _rooftops, _forestScatter, _auroraScatter, _rig?.SunDirection, _wallClock,
                    () => _wallClock, gamePosition, gameTarget, _cityReflection?.Field, SunSeenAhead),
                fieldOfView, random);

        /// <summary>
        /// How many levels the <b>campaign</b> holds (#1387): what every page that lists the game's levels walks to (the
        /// picker, High Scores, Help). The set's Extras chapters stand behind the campaign's and are in none of those;
        /// <see cref="SetLevelCount"/> counts them too.
        /// <para>
        /// There is deliberately no member called <c>LevelCount</c> any more: with two parts in the one set, a count has to
        /// say which it is, and a reader who took "the levels" for the wrong one would list unfinished chapters on the
        /// boards' page or stop a launch argument short of half the set.
        /// </para>
        /// </summary>
        internal int CampaignLevelCount => _levelSet?.CampaignCount ?? 0;

        /// <summary>How many entries the set holds, the Extras chapters' with the campaign's: what an index is valid against.</summary>
        internal int SetLevelCount => _levelSet?.Count ?? 0;

        /// <summary>
        /// Whether the entry is one of the Extras chapters' (#1387, <see cref="LevelSet.Extras"/>): an unfinished level that
        /// is no part of the game. False off the set.
        /// </summary>
        internal bool IsExtraLevel(int index) => _levelSet != null && _levelSet.IsExtra(index);

        /// <summary>
        /// The entries of one part of the set, the campaign's or the Extras': the first and how many. What a picker lists
        /// (<see cref="LevelSelectPage"/> is built for one part).
        /// </summary>
        internal void LevelPartRange(bool extras, out int first, out int count)
        {
            int campaign = CampaignLevelCount;

            first = extras ? campaign : 0;
            count = extras ? SetLevelCount - campaign : campaign;
        }

        /// <summary>
        /// The number the player is shown for the entry: its place in its own part counted from 1, so the campaign's levels
        /// are 1 to 70 and an unfinished chapter's first level is not "level 71". 0 off the set. The run log keeps the
        /// entry's place in the whole set, which is what <c>level=</c> takes.
        /// </summary>
        internal int LevelNumber(int index) => LevelInSet(index) ? _levelSet.PlaceInPart(index) + 1 : 0;

        /// <summary>
        /// Whether a level follows the entry <b>in its own part</b>: the campaign's last level has none (the first Extras
        /// level stands behind it in the set, and play never runs on into it), and neither has the set's last.
        /// </summary>
        internal bool HasNextLevel(int index) => _levelSet != null && _levelSet.HasNextInPart(index);

        /// <summary>
        /// What the level a game plays without a set is called (<see cref="LoadLevelSet"/>: no set could be read, and the
        /// built-in pyramid plays), wherever a level's name is written: the run log, the result page, the pause's card (#1184).
        /// </summary>
        internal const string BUILT_IN_LEVEL_NAME = "the built-in level";

        /// <summary>
        /// Whether <paramref name="index"/> is an entry of the set: false with no set and for an index outside it, which is
        /// the built-in level's case. The reads below are total on it, so a page showing the level being played never has to
        /// ask first.
        /// </summary>
        internal bool LevelInSet(int index) => _levelSet != null && index >= 0 && index < _levelSet.Count;

        /// <summary>The entry's name, or <see cref="BUILT_IN_LEVEL_NAME"/> off the set.</summary>
        internal string LevelDisplayName(int index) => LevelInSet(index) ? _levelSet.DisplayName(index) : BUILT_IN_LEVEL_NAME;

        /// <summary>The entry's rules as <c>LevelSet.DescribeRules</c> words them, or nothing off the set.</summary>
        internal string LevelRulesText(int index) => LevelInSet(index) ? _levelSet.DescribeRules(index) : string.Empty;

        /// <summary>
        /// What the campaign has open, finished and left to skip: the rules are <see cref="CampaignRules"/>' (#1251), where the logic
        /// tests reach them, over the set that is loaded, the player's save and the debug unlock. The members below ask it.
        /// </summary>
        private CampaignRules Campaign => new(_levelSet, _progress, _unlockAll);

        /// <inheritdoc cref="CampaignRules.TotalStars"/>
        internal int TotalStars => Campaign.TotalStars;

        /// <inheritdoc cref="CampaignRules.LevelStars"/>
        internal int LevelStars(int index) => Campaign.LevelStars(index);

        /// <summary>
        /// The best score one clear of the entry earned under this build's scoring rules, or 0 for a level never cleared under
        /// them - the picker's tile (#684). A best made under older rules (#1045) is not shown (the 0 leaves the tile's score
        /// empty, <c>PickerCopy.TileScore</c>): it is not a score this build's clears can be held against, and the level's stars,
        /// which are kept, still say it was cleared.
        /// </summary>
        internal int LevelBestScore(int index) =>
            _progress != null && _levelSet != null && index >= 0 && index < _levelSet.Count
                ? _progress.ScoreFor(_levelSet.Levels[index].File, ScoreKeeper.RulesVersion)
                : 0;

        /// <inheritdoc cref="CampaignRules.LevelMinStars"/>
        internal int LevelMinStars(int index) => Campaign.LevelMinStars(index);

        /// <inheritdoc cref="CampaignRules.LevelSkipped"/>
        internal bool LevelSkipped(int index) => Campaign.LevelSkipped(index);

        /// <inheritdoc cref="CampaignRules.LevelFinished"/>
        internal bool LevelFinished(int index) => Campaign.LevelFinished(index);

        /// <inheritdoc cref="CampaignRules.FirstUnfinishedLevel"/>
        internal int FirstUnfinishedLevel => Campaign.FirstUnfinishedLevel;

        /// <inheritdoc cref="CampaignRules.IsLevelBeyondReach"/>
        internal bool IsLevelBeyondReach(int index) => Campaign.IsLevelBeyondReach(index);

        /// <inheritdoc cref="CampaignRules.IsLevelUnlocked"/>
        internal bool IsLevelUnlocked(int index) => Campaign.IsLevelUnlocked(index);

        /// <summary>Whether the debug unlock is on — the settings row's readout. See <see cref="_unlockAll"/>.</summary>
        internal bool IsUnlockAllEnabled => _unlockAll;

        #region The campaign's blocks (#184)

        /// <summary>What the block containing <paramref name="index"/> is called, or null when it is in none.</summary>
        internal string LevelBlockName(int index) =>
            _levelSet != null && index >= 0 && index < _levelSet.Count ? _levelSet.BlockName(index) : null;

        /// <summary>
        /// Which block of its part the entry is in, counting from 1 — the "4" of "block 4 of 7": the campaign's chapters
        /// count from 1 and so do the Extras' (#1387).
        /// </summary>
        internal int LevelBlockNumber(int index) =>
            _levelSet != null && index >= 0 && index < _levelSet.Count ? _levelSet.BlockNumberInPart(index) : 0;

        /// <summary>How many blocks the entry's part is in — the "7".</summary>
        internal int LevelBlockCount(int index) =>
            _levelSet != null && index >= 0 && index < _levelSet.Count ? _levelSet.BlockCountInPart(index) : 0;

        /// <summary>How many blocks the campaign is in: what Help counts its chapters to.</summary>
        internal int CampaignBlockCount => _levelSet?.CampaignBlockCount ?? 0;

        /// <summary>
        /// The first and last entry of the block containing <paramref name="index"/>, both inclusive — which is
        /// what a whole <i>chapter</i> of the picker is (#273), where every other reader here only ever needed
        /// one level's answer. An index outside the set hands back an <b>empty</b> range (last before first), so
        /// a caller's loop over it runs no levels at all rather than one nonexistent one.
        /// </summary>
        internal void LevelBlockRange(int index, out int first, out int last)
        {
            if (_levelSet == null || index < 0 || index >= _levelSet.Count)
            {
                first = 0;
                last = -1;
                return;
            }

            _levelSet.BlockRange(index, out first, out last);
        }

        /// <inheritdoc cref="CampaignRules.WouldCompleteBlock"/>
        internal bool WouldCompleteBlock(int index) => Campaign.WouldCompleteBlock(index);

        /// <inheritdoc cref="CampaignRules.PrismChargesAt"/>
        internal int LevelPrismCharges(int index) => Campaign.PrismChargesAt(index);

        /// <inheritdoc cref="CampaignRules.CutChargesAt"/>
        internal int LevelCutCharges(int index) => Campaign.CutChargesAt(index);

        /// <summary>Whether the set is chaptered at all; false leaves the game playing exactly as it did.</summary>
        internal bool CampaignHasBlocks => _levelSet?.HasBlocks ?? false;

        /// <inheritdoc cref="CampaignRules.WouldCompleteCampaign"/>
        internal bool WouldCompleteCampaign(int index) => Campaign.WouldCompleteCampaign(index);

        #region The bounded skip (#347)

        /// <inheritdoc cref="CampaignRules.CanSkipLevel"/>
        internal bool CanSkipLevel(int index) => Campaign.CanSkipLevel(index);

        /// <inheritdoc cref="CampaignRules.SkipsLeftIn"/>
        internal int SkipsLeftIn(int index) => Campaign.SkipsLeftIn(index);

        /// <summary>
        /// Spends the chapter's skip on this level and writes it to the save, then drops into the next entry —
        /// <see cref="AdvanceLevel"/>'s move, which is exactly what a skip is: the road forward without the
        /// clear.
        /// <para>
        /// <b>Guarded by <see cref="CanSkipLevel"/> here as well as at the button that offers it.</b> The
        /// button is the only caller today, and a rule about spending the player's progress is not one to
        /// leave standing on a widget's visibility.
        /// </para>
        /// </summary>
        internal void SkipLevel()
        {
            int index = _gameplayScreen.LevelIndex;

            if (!CanSkipLevel(index)) return;

            if (_progress.Skip(_levelSet.Levels[index].File)) SaveProgress();

            //Counted on the board of the attempt the skip was offered over (#709), and kept here when that attempt was
            _playStats?.Skipped(_gameplayScreen.LevelIdentity, online: !_gameplayScreen.KeptOffline);

            Console.WriteLine($"[progress] Skipped level {index + 1} '{LevelDisplayName(index)}'"
                              + $" — {SkipsLeftIn(index)} skip(s) left in this chapter");

            AdvanceLevel();
        }

        #endregion

        #endregion

        /// <summary>
        /// Names the level being played in the window's title bar, and restores the plain
        /// <see cref="GAME_TITLE"/> when there is none. Numbered as the picker numbers it, so "the fourth
        /// one" means the same thing in both places.
        /// <para>
        /// It is for <b>talking about</b> a level rather than for playing one: the HUD deliberately carries
        /// no level name — a name is not something a player reads mid-shot — but a title bar is legible in a
        /// screenshot and in a window list, which is exactly what is wanted when a level is being reported on.
        /// </para>
        /// <para>
        /// Out-of-range falls back to the plain title, which is the fallback pyramid's case: no set was read,
        /// so there is no entry to name and the picker's own "Built-in level" wording is not repeated here.
        /// A level whose <i>file</i> failed to parse still shows its entry's name while the pyramid plays,
        /// and that is the level the player chose — the failure has its own <c>[levels]</c> line.
        /// </para>
        /// </summary>
        internal void ShowLevelInTitle(int index) =>
            Window.Title = LevelInSet(index)
                ? $"{GAME_TITLE} — {(IsExtraLevel(index) ? ExtrasCopy.TITLE_BAR_TAG : string.Empty)}{LevelNumber(index)}. {LevelDisplayName(index)}"
                : GAME_TITLE;

        //The actions a page's entries invoke. Named for what the player asked for rather than for how it is
        //done, so a page reads as a list of choices.
        internal void OpenLevelSelect() => OpenPage(_levelSelectPage);
        internal void OpenSceneSelect() => OpenPage(_scenePage);

        /// <summary>The main menu's Extras (#704): the Scene picker and the Jukebox.</summary>
        internal void OpenExtras() => OpenPage(_extrasPage);

        /// <summary>
        /// The Extras' unfinished chapters (#1387): the picker over the set's Extras part, which says what they are before
        /// a level is chosen. Offered only where the set has any (<see cref="HasExtraLevels"/>).
        /// </summary>
        internal void OpenUnfinishedChapters() => OpenPage(_unfinishedPage);

        /// <summary>Whether the set names any Extras chapter: what the Extras page asks before it offers them.</summary>
        internal bool HasExtraLevels => SetLevelCount > CampaignLevelCount;

        internal void OpenJukebox() => OpenPage(_jukeboxPage);

        /// <summary>The Jukebox on a stated chapter (1-based), playing its first recording if asked - the <c>jukebox=</c> argument's (#704).</summary>
        internal void OpenJukeboxAt(int chapter, bool play)
        {
            _jukeboxPage.Pin(chapter, play);
            OpenPage(_jukeboxPage);
        }
        internal void OpenSettings() => OpenPage(_settingsPage);
        internal void OpenHighScores() => OpenPage(_highScoresPage);

        /// <summary>Opens Extras > Top Players (#827).</summary>
        internal void OpenTopPlayers() => OpenPage(_topPlayersPage);

        /// <summary>Opens Top Players on a stated period - the <c>topplayers</c> argument's (#827).</summary>
        internal void OpenTopPlayersAt(bool allTime)
        {
            _topPlayersPage.Pin(allTime);
            OpenPage(_topPlayersPage);
        }

        /// <summary>Opens High Scores on a stated chapter (1-based) and period - the <c>highscores=</c> argument's (#685).</summary>
        internal void OpenHighScoresAt(int chapter, bool allTime)
        {
            _highScoresPage.Pin(chapter, allTime);
            OpenPage(_highScoresPage);
        }
        /// <summary>About (#807), on its first page, what the game is, whatever page it was left on: the player waits on the last.</summary>
        internal void OpenAbout() => OpenAbout(1);

        /// <summary>About on a stated page, 1-based — the <c>about=&lt;n&gt;</c> argument's entry (#807).</summary>
        internal void OpenAbout(int page)
        {
            _aboutPage.ShowPage(page);
            OpenPage(_aboutPage);
        }

        /// <summary>
        /// What the Quit entries do, on the pause page and the main menu (#826): ask first, over the page the player is on.
        /// The game closes only from the confirm page's own Quit.
        /// </summary>
        internal void AskQuit() => OpenPage(_quitConfirmPage);

        /// <summary>
        /// One of <c>actions=</c>' verbs (#709), through the call its button makes, and an <c>[actions]</c> line saying what was
        /// up when it was made: <c>retry</c> (the result page's), <c>restart</c> (the pause page's, the same call made over the
        /// pause), <c>skip</c>, <c>next</c>, <c>menu</c> (the result page's with one up, else the pause page's, which keeps the
        /// session) and <c>level&lt;n&gt;</c> (the picker's tile); and the pause itself (#1281): <c>pause</c> (Escape in play),
        /// <c>settings</c> (the pause page's), <c>tab:&lt;name&gt;</c> (a tab of the settings page) and <c>back</c> (Escape on a
        /// page, which over the pause resumes); and the result page's offer (#1304): <c>onlinesettings</c> (its Online Settings)
        /// and <c>row:&lt;row&gt;</c> (a settings row, as <c>settings=</c> names it: <c>row:online</c>, <c>row:type:&lt;name&gt;</c>,
        /// <c>row:enter</c>). A verb whose button is not up does nothing and says so. Testing only.
        /// </summary>
        internal void ActForTesting(string verb)
        {
            string over = ActiveScreenName;
            bool result = _screens.Contains<ResultPage>();

            switch (verb)
            {
                case "retry" when HasSession && result:
                    RetryLevel();
                    break;

                case "restart" when HasSession && !result:
                    if (_screens.Active is GameplayScreen) PauseGame();
                    RetryLevel();
                    break;

                case "pause" when _screens.Active is GameplayScreen:
                    PauseGame();
                    break;

                case "settings" when _screens.Active is PausePage:
                    OpenSettings();
                    break;

                case var tab when tab.StartsWith("tab:", StringComparison.Ordinal) && IsSettingsPageReady:
                    ActivateSettingsRowsForTesting(tab);
                    break;

                //A row of the settings page, as settings= presses it (#1304): row:online, row:type:<name>, row:enter
                case var row when row.StartsWith("row:", StringComparison.Ordinal) && IsSettingsPageReady:
                    ActivateSettingsRowsForTesting(row[4..]);
                    break;

                //The result page's way to the switch when online scores are off (#1304)
                case "onlinesettings" when _screens.Active is ResultPage { OffersOnline: true }:
                    OpenSettings();
                    break;

                case "back" when _screens.Active is MenuPage { CanGoBack: true }:
                    MenuBack();
                    break;

                //Skip Level guards its own rule (CanSkipLevel), as the button's handler does
                case "skip" when HasSession && result:
                    SkipLevel();
                    break;

                case "next" when HasSession && result && HasNextLevel(_gameplayScreen.LevelIndex):
                    AdvanceLevel();
                    break;

                case "menu" when result:
                    EndSessionAndReturnToMainMenu();
                    break;

                case "menu" when HasSession:
                    ReturnToMainMenu();
                    break;

                //The main menu's first entry over a session that stands: its Continue, back into the level (#1330's review)
                case "continue" when HasSession && _screens.Active is MainMenuPage:
                    NewGameOrContinue();
                    break;

                case var tile when tile.StartsWith("level", StringComparison.Ordinal)
                    && int.TryParse(tile.AsSpan(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int place)
                    && place >= 1 && place <= SetLevelCount:
                    StartGameAt(place - 1);
                    break;

                default:
                    Console.WriteLine($"[actions] Testing: '{verb}' over {over}: nothing to do");
                    return;
            }

            Console.WriteLine($"[actions] Testing: {verb} over {over}");
        }

        /// <summary>
        /// <c>quitconfirm</c>'s page (#826), over whatever is up - a level being played is paused first, as Escape would, so
        /// the page stands over the pause the way the pause's own Quit puts it there. Testing only.
        /// </summary>
        internal void AskQuitForTesting()
        {
            if (_screens.Active is GameplayScreen) PauseGame();
            AskQuit();
            Console.WriteLine($"[quit] Testing: the confirm page is up over {(HasSession ? "a session" : "the front end")}");
        }

        /// <summary>Whether the Quit confirm page is the one up, with its tree built - what <c>quitconfirm=</c>'s steps wait for.</summary>
        internal bool IsQuitConfirmReady => _screens.Active is QuitConfirmPage { IsBuilt: true };

        /// <summary>
        /// Runs one of <c>quitconfirm=</c>'s steps (#826) through the handler the page's input runs: <c>back</c> is Escape's
        /// and the pad's B (<see cref="MenuBack"/>), <c>cancel</c> and <c>quit</c> the two entries' own. One a frame, because
        /// the stack takes a pop on its next update and a second step in the same frame would still find this page up.
        /// Testing only.
        /// </summary>
        internal void StepQuitConfirmForTesting(string step)
        {
            if (_screens.Active is not QuitConfirmPage page) return;

            Console.WriteLine($"[quit] Testing: doing '{step}'");
            switch (step.ToLowerInvariant())
            {
                case "back": MenuBack(); break;
                case "cancel": page.Cancel(); break;
                case "quit": page.Quit(); break;
                default: Console.WriteLine($"[quit] Testing: no step '{step}' (back, cancel, quit)"); break;
            }
        }

        /// <summary>
        /// <c>menucursor=</c>'s lever (#799): raises the pad's and the arrow keys' cursor on the page that is up and steps it
        /// <paramref name="steps"/> entries on, through the walk's own step, so the focus prompt can be photographed on a
        /// desktop nobody is sitting at - without the window's focus the menus read no input at all. Testing only.
        /// </summary>
        internal void RaiseMenuCursorForTesting(int steps)
        {
            if (_navEntries.Count == 0)
            {
                Console.WriteLine($"[cursor] Testing: {ActiveScreenName} has no entries to put the cursor on");
                return;
            }

            _navIndex = -1;
            for (int i = 0; i <= steps; i++) StepNavFocus(1);

            Console.WriteLine($"[cursor] Testing: the cursor is up on entry {_navIndex + 1} of {_navEntries.Count} on {ActiveScreenName}");
        }

        /// <summary>The type of the screen up, for a testing lever's log line (#826).</summary>
        internal string ActiveScreenName => _screens.Active?.GetType().Name ?? "none";

        /// <summary>
        /// The first-launch nickname question (#763): put up over the front end, once a run, the first time it is the
        /// page the player is on - which is the frame the title card hands over, or the first one when there is none. It
        /// is asked of <see cref="OnlineSession.DecideNicknameQuestion"/>, which says in the log why it did or did not
        /// come; a run that a script drives never gets it unless it said <c>nickprompt</c>.
        /// <para>
        /// Latched whatever the answer, so a player who answered, skipped or was not asked is never asked later in the
        /// same run, however many times they come back to the front end. A run a script drives is decided by the same call
        /// and gets <c>Scripted</c> (said in the log), so the latch changes nothing for it but where the verdict is written.
        /// </para>
        /// </summary>
        private void AskForNicknameOnce()
        {
            if (_nicknameDecided || _screens.Active != _mainMenuPage) return;

            _nicknameDecided = true;

            bool scripted = !_nickPrompt && (UserData.IsTestingDirectory || _startupScript.Drives);

            if (_online.DecideNicknameQuestion(scripted, _noInternet) == NicknameAsk.Ask) OpenPage(_nicknamePage);
        }

        /// <summary>
        /// The author's note on the game's first launch (#1083; every build since #1255): put up over the front end once a
        /// run, the first time it is the page the player is on, before <see cref="AskForNicknameOnce"/>. When it shows is
        /// <see cref="WelcomeNote.ShouldShow"/>'s answer, said in the log either way.
        /// <para>
        /// ⚠ <b>Returns true on the frame it opens the note, and that frame must not ask the question.</b>
        /// <c>ScreenManager.Push</c> is applied on the next frame. Until then the main menu is still <c>Active</c>, and
        /// <see cref="AskForNicknameOnce"/> would push the question over the note: seen on a build with a server, where
        /// the NICKNAME plate came up first. From the next frame on, the note is on top, and the question waits for the
        /// main menu to come back.
        /// </para>
        /// </summary>
        /// <returns>Whether the note was opened on this frame.</returns>
        private bool ShowWelcomeOnce()
        {
            if (_welcomeDecided || _screens.Active != _mainMenuPage) return false;

            _welcomeDecided = true;

            bool scripted = UserData.IsTestingDirectory || _startupScript.Drives;

            if (WelcomeNote.ShouldShow(_settings.WelcomeShown, scripted, _welcomeForced))
            {
                OpenPage(_welcomePage);
                return true;
            }

            Console.WriteLine($"[welcome] Not shown: {(_settings.WelcomeShown ? "shown on an earlier launch" : "a scripted run")}");
            return false;
        }

        /// <summary>The note has been read and left (#1083): written once, so it never shows again.</summary>
        internal void MarkWelcomeShown()
        {
            if (_settings.WelcomeShown) return;

            _settings.WelcomeShown = true;
            SaveSettings();
        }

        //What StartupScript asks of the stack (#583), which it does not hold: whether the title card is still up
        //(every page it opens at boot waits for it to go), and whether the Settings page is on top with its tree
        //built (settings=<rows> activates its rows only then)
        internal bool IsSplashUp => _screens.Contains<SplashPage>();
        internal bool IsSettingsPageReady => _screens.Active == _settingsPage && _settingsPage.IsBuilt;

        /// <summary>Whether the nickname question is the page up, built and past its grace - what <c>nickprompt=&lt;steps&gt;</c> waits for (#763).</summary>
        internal bool IsNicknamePageReady => _screens.Active == _nicknamePage && _nicknamePage.IsBuilt && !_nicknamePage.InGrace;

        /// <summary>Runs <c>nickprompt=&lt;steps&gt;</c> on the question - testing only (#763).</summary>
        internal void ActivateNicknamePageForTesting(string steps) => _nicknamePage.ActivateForTesting(steps);

        /// <summary>Pins the level picker to a chapter (1-based) before it opens - the <c>pick=</c> argument's (#273).</summary>
        internal void PinLevelSelectChapter(int chapter) => _levelSelectPage.PinChapter(chapter);

        /// <summary>Pins the unfinished chapters' picker to a chapter (1-based) before it opens - the <c>unfinished=</c> argument's (#1387).</summary>
        internal void PinUnfinishedChapter(int chapter) => _unfinishedPage.PinChapter(chapter);

        //The picker that is up, of the two (#1387): the testing levers below reach whichever the script opened
        private LevelSelectPage PickerUp => _screens.Active == _unfinishedPage ? _unfinishedPage : _levelSelectPage;

        /// <summary>Rests the picker's pointer on a level's tile - the <c>pickfocus=</c> argument's (#684).</summary>
        internal void PointPickerAtForTesting(int level) => PickerUp.PointAtForTesting(level);

        /// <summary>A finger's tap on a level's tile in the picker - the <c>picktap=</c> argument's (#1152).</summary>
        internal void TapPickerForTesting(int level) => PickerUp.TapForTesting(level);

        /// <summary>Whether a level picker is the page up, with its tree built - what <c>pickfocus=</c> waits for.</summary>
        internal bool IsLevelSelectReady => _screens.Active is LevelSelectPage && PickerUp.IsBuilt;

        /// <summary>Activates the Settings page's rows by name - the <c>settings=</c> argument's (#548).</summary>
        internal void ActivateSettingsRowsForTesting(string rows) => _settingsPage.ActivateForTesting(rows);

        /// <summary>
        /// A level's two online boards, over the picker (#547). Nothing opens for a run that cannot see the boards or a
        /// level whose file will not read — the picker only offers the button when it can. Nor for an Extras level (#1387),
        /// which is on no board.
        /// </summary>
        internal void OpenLevelBoard(int level, int page = 0)
        {
            Prazsky.BS3D.Levels.LevelIdentity identity = LevelIdentityOf(level);
            if (!_online.Enabled || identity == null || IsExtraLevel(level)) return;

            _levelBoardPage.Show(level, identity, page);
            OpenPage(_levelBoardPage);
        }

        /// <summary>The board key of a set entry, read off its file — null when there is no set or the file will not read.</summary>
        internal Prazsky.BS3D.Levels.LevelIdentity LevelIdentityOf(int level)
        {
            if (_levelSet == null || level < 0 || level >= _levelSet.Count) return null;

            try
            {
                return Prazsky.BS3D.Levels.LevelIdentity.Of(_levelSet, level);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>The Help screen (#427): the controls, the basics, the scoring, the odd balls, the campaign and the glass, as tabs (#857), Controls first.</summary>
        internal void OpenHelp() => OpenPage(_helpPage);

        /// <summary>The Help screen on a stated tab, 1-based in the row's order (1 = Controls) — the <c>help=</c> argument's entry (#427, #857).</summary>
        internal void OpenHelp(int page)
        {
            _helpPage.ShowPage(page);
            OpenPage(_helpPage);
        }

        /// <summary>
        /// What the main menu's first entry does (#607), which is also what it is called
        /// (<see cref="MainMenuPage"/>): <b>resume</b> a session that stands, as Continue always did; on a save
        /// with no progress, <b>a new game</b> — level 1, the tutorial's own; and otherwise <b>continue the
        /// campaign</b> where the save says the player is (<see cref="ContinueLevel"/>). When no unfinished level
        /// is open — the frontier shut by the star gate, or the whole campaign behind them — it opens the level
        /// picker, which is where a locked level says what it wants and where a finished campaign is replayed.
        /// </summary>
        internal void NewGameOrContinue()
        {
            if (HasSession)
            {
                StartGame(newGame: false);
                return;
            }

            if (!HasProgress)
            {
                StartGameAt(0);
                return;
            }

            //The saved campaign continued: the scene's intro first, to settle a player back in (#870)
            int next = ContinueLevel;
            if (next >= 0)
            {
                _gameplayScreen.RequestWelcomeTour();
                StartGameAt(next);
            }
            else OpenLevelSelect();
        }

        /// <inheritdoc cref="CampaignRules.HasProgress"/>
        internal bool HasProgress => Campaign.HasProgress;

        /// <inheritdoc cref="CampaignRules.ContinueLevel"/>
        internal int ContinueLevel => Campaign.ContinueLevel;

        /// <summary>
        /// What the result screen's "Main Menu" does. The session is torn down, not kept: a level that has
        /// ended is not one to resume, so the front end's first entry goes back to continuing the campaign from
        /// the save (<see cref="NewGameOrContinue"/>) rather than into a level that is already finished.
        /// </summary>
        internal void EndSessionAndReturnToMainMenu()
        {
            _gameplayScreen.TearDown();
            ReturnToMainMenu();
        }

        /// <summary>
        /// The result page's clear, sent once the player has turned online scores on from it (#1304,
        /// <see cref="GameplayScreen.SubmitEndingLate"/>). False with no session under the page: the staged <c>result</c> page.
        /// </summary>
        internal bool SubmitEndingLate() => HasSession && _gameplayScreen.SubmitEndingLate();

        /// <summary>
        /// Puts a page's tree into the shared Myra desktop and brings it up to date. Called by the page itself
        /// when the stack makes it the active one — which covers a push, a pop, a replace and a reset alike,
        /// so there is one path here rather than a branch per way of arriving.
        /// </summary>
        internal void ShowPage(MenuPage page)
        {
            //At the scale it fits (#1052), before anything reads its tree
            FitPage(page);

            //Over play that a finger was playing, the menus are a finger's too (#1052), once
            if (PlayHandIsTouch && !_promptsPinned)
            {
                _promptsForTouch = true;
                _promptsForPad = false;
            }
            PlayHandIsTouch = false;

            //Everything that has to agree with the game's state — the resume entry, the setting values, the
            //marked scene, the score just earned — is re-read here rather than per frame, because a page can
            //only change while nobody is looking at it.
            page.Refresh();

            //Whether the frame behind is dimmed still belongs to where the page was opened from, and the
            //stack is still what knows (DimsFrame) — but the scrim itself is the host's quad since #114,
            //asked per frame in Draw rather than set onto the root here: Myra's own background paint stops
            //short of the viewport's bottom edge, and the strip it left undimmed is the very bug.
            _desktop.Root = page.Root;

            //Last: Refresh above has finished deciding which entries this page actually shows — the resume
            //entry, Next Level — and the walk reads what is up rather than what was built.
            CollectNavEntries();
        }

        /// <summary>Opens a page over whatever is up. Backing out of it is a pop; nothing has to remember where it came from.</summary>
        private void OpenPage(MenuPage page) => _screens.Push(page);

        /// <summary>
        /// One level back, wherever Escape or the pad's B is pressed: out of a sub-screen to the screen that
        /// opened it, out of the pause menu into the game.
        /// <para>
        /// The main menu has no back — quitting is a menu item, and a front end that closes when a key is
        /// tapped is one that closes by accident. The result screen has none either, and for a different
        /// reason: the level has already ended, so there is nothing to resume into and "back one level" has no
        /// meaning; Retry, Next Level and Main Menu are the only ways off it.
        /// </para>
        /// </summary>
        /// <returns>Whether it went back: false on a screen with no back.</returns>
        private bool MenuBack()
        {
            if (_screens.Active is not MenuPage page || !page.CanGoBack) return false;

            //After the guard, so a screen with no back stays silent as well as still.
            _audioDirector.Sfx.PlayUiBack();

            //The pause's own back is not a plain pop but a resume: the game underneath has to start running
            //again, and ResumeGame is the one door back into it. Everything else is one level off the stack,
            //whatever opened it.
            if (page is PausePage) ResumeGame();
            else _screens.Pop();

            return true;
        }

        #region Menu navigation (pad and arrow keys)

        /// <summary>
        /// Re-reads the entries of the screen that is up, in the order they are drawn. Walking the shown tree
        /// is deliberate: a list registered per button is one that an entry added later silently falls out of,
        /// and a screen whose entries come and go — the resume entry, Next Level — would need the registration
        /// repeating anyway. It runs on a screen change and on a layout rebuild, never per frame.
        /// </summary>
        private void CollectNavEntries()
        {
            //The INDEX does not survive a screen change — entry 3 of the settings screen is not entry 3 of the
            //one it returns to — but whether the cursor was up does. A pad player who opens Settings and backs
            //out again would otherwise land on a screen with no cursor and have to press a direction to get one
            //back, every time; and putting it up unconditionally would light an entry for a player who is
            //using the pointer and never asked for one.
            bool cursorWasUp = _navIndex >= 0;

            _navEntries.Clear();
            _navScrollers.Clear();
            _navIndex = -1;
            _navDirection = 0;

            CollectNavEntries(_desktop.Root, null);

            //At the entry the page names (the Scene page: the scene in use, #740), or else at the top. Set rather than
            //stepped, so it is revealed once the page has been laid out - a page's tree is kept between visits and so
            //is its scroller's offset, and the top entry of a list left scrolled down was lit out of sight (#740).
            if (cursorWasUp && _navEntries.Count > 0)
                _navIndex = Math.Max(0, (_screens.Active as MenuPage)?.NavArrival is Button arrival ? _navEntries.IndexOf(arrival) : 0);

            _navRevealPending = _navIndex >= 0;

            //Re-baseline the pointer, or the very next frame reads a move the PLAYER did not make and takes
            //the cursor straight back down: the game recentres the mouse every frame while it is being played,
            //so a pause always arrives with the pointer somewhere other than where the menu last saw it. One
            //poll on a screen change, which is not a per-frame path.
            MouseState mouse = Mouse.GetState();
            _navMouseAt = new Point(mouse.X, mouse.Y);

            //And the prompts' hand for the same reason (#799): the session's recentring is not the player taking the mouse
            _promptMouseAt = _navMouseAt;

            ApplyNavHighlight();
        }

        /// <summary>
        /// Puts a page's rebuilt tree up <b>without a screen change</b> (About's page turn, the picker's rebuild for another
        /// width, Top Players' for another shape, the note and benchmark pages' changed content), keeping the focus cursor on
        /// the entry <paramref name="keepFocusOn"/> names in the NEW tree: a rebuild replaces every widget, so the entry to
        /// keep is only known once the tree has been built again.
        /// <para>
        /// Fitted first, as <see cref="ShowPage"/> fits (#1139): what <see cref="FitPage"/> did to a tree is gone with it
        /// (About's text put in a scroller, the picker's must-fit scroller let out), and a rebuild for another window size
        /// needs that viewport's <see cref="MenuPage.LayoutFit"/>. Unfitted, About's next page stood on a phone at the
        /// menus' size, taller than the screen, with Back under its bottom edge.
        /// </para>
        /// </summary>
        internal void RebuildPage(MenuPage page, Func<Widget> keepFocusOn)
        {
            FitPage(page);
            page.Refresh();
            _desktop.Root = page.Root;
            RefreshNavEntries(keepFocusOn());
        }

        /// <summary>
        /// Re-reads the entries of the page that is up <b>without a screen change</b>, for a page whose own
        /// entries come and go while it stands there: the level picker turns to another chapter (#273), whose
        /// tiles are a different ten levels — a different number of them, and a different set of them locked,
        /// and a locked tile is not an entry at all.
        /// <para>
        /// <paramref name="keepFocusOn"/> is the entry the focus cursor should stay on if it is still one, since
        /// <see cref="CollectNavEntries()"/> deliberately drops the index (entry 3 of one screen is not entry 3
        /// of the next) — which is right across a screen change and wrong across a page turn, where the player
        /// has not gone anywhere. Null, or an entry the turn has taken away, leaves the cursor at the top.
        /// </para>
        /// </summary>
        internal void RefreshNavEntries(Widget keepFocusOn)
        {
            //The held-direction state has to survive this, because the very input that turned the page is
            //likely still down: a reset makes the next frame read "a new direction" and fire again at once, so
            //a held Right would page the whole campaign in a few frames rather than at the repeat rate.
            int heldDirection = _navDirection;
            float heldDelay = _navRepeatDelay;

            CollectNavEntries();

            _navDirection = heldDirection;
            _navRepeatDelay = heldDelay;

            if (_navIndex < 0 || keepFocusOn is not Button button) return;

            int at = _navEntries.IndexOf(button);

            if (at < 0) return;

            _navIndex = at;
            ApplyNavHighlight();
        }

        /// <param name="enclosing">The scroller this branch of the tree is inside, or null above them all —
        /// carried down the walk so an entry can be scrolled into view later (#245) without a second search
        /// for the scroller that holds it.</param>
        private void CollectNavEntries(Widget widget, ScrollViewer enclosing)
        {
            //An entry that is not shown is not an entry — this is what keeps the focus off the resume entry
            //before there is a session, and off Next Level when the level was not passed
            if (widget == null || !widget.Visible) return;

            if (widget is Button button)
            {
                //A button with no action on its Tag for the pad to press is not an entry: the settings page's tabs
                //(#686), which the sideways axis and the shoulders turn instead - in a walk that is one line down the
                //page, five tabs ahead of the first row would be five presses before anything could be changed
                if (button.Enabled && button.Tag is Action)
                {
                    _navEntries.Add(button);
                    _navScrollers.Add(enclosing);
                }

                //A button's content is its label, never another entry
                return;
            }

            //A scroller's content is not among an IContainer's Widgets, so it has to be descended into by
            //name — without this the level picker's entries were invisible to the pad and the arrow keys,
            //and the first Down landed on Back, the one button outside the scroller (#91 is where that was
            //finally SEEN, on a page whose focus is spelled out in a detail line; the scrolling list before
            //it had the same hole and nothing that made it visible).
            if (widget is ScrollViewer scroller)
            {
                //From here down the entries belong to THIS scroller. Nested scrollers are not a thing this
                //menu builds, but if one ever appeared the inner one would win, which is the right answer:
                //it is the innermost viewport that has to show the entry.
                CollectNavEntries(scroller.Content, scroller);
                return;
            }

            //Myra keeps a container's real child list internal, so the walk goes through the public
            //multiple-items interface — which is every container this menu is built from (Panel,
            //VerticalStackPanel, Grid). A Label or an Image simply has no children and ends the branch.
            if (widget is IContainer container)
                foreach (Widget child in container.Widgets) CollectNavEntries(child, enclosing);
        }

        /// <summary>
        /// Lights the focused entry with the pointer's own hover brush, so a pad-driven menu reads exactly as a
        /// moused one rather than growing a second visual language. Myra will not do this on its own — its
        /// <c>OverBackground</c> follows the pointer and nothing else — so the focused entry's resting
        /// background is swapped instead, which the hover brush then still overrides for the pointer.
        /// </summary>
        private void ApplyNavHighlight()
        {
            //Exactly one device drives at a time. While the cursor is up the pointer's own hover is switched
            //OFF, because the pointer does not have to move to sit over an entry — a pause recentres it, and
            //it lands wherever the column happens to be, lighting a second entry beside the focused one. That
            //reads as a bug, not as two input devices. Moving the pointer puts the cursor down again (see
            //UpdateMenuNavigation), which restores the hover in the same pass.
            bool cursorUp = _navIndex >= 0;

            //The resting tone is the PAGE's, not a fixed grey: the front end rests its entries on a black slab of its own
            //(MainMenuPage.EntryRestBrush → MENU_FRONT_BUTTON_BRUSH), every other page to the shared slab. This
            //loop repaints every nav entry each pass, so without asking the page it would paint the shared grey
            //straight back over the front end's own rest the moment the pad or the pointer moved.
            MenuPage activePage = _screens.Active as MenuPage;

            for (int i = 0; i < _navEntries.Count; i++)
            {
                //A link rests on no slab and draws the one that lifts it (#1399): it is told the same two things the brushes
                //below say to every other entry
                if (_navEntries[i] is Screens.MenuLink link)
                {
                    link.CursorOn = i == _navIndex;
                    link.HoverLights = !cursorUp;
                    continue;
                }

                //A page's primary action rests and lifts on the primary slab (#1305), so the cursor on it is a step up the
                //same light slab rather than the grey one every other entry lifts to
                bool primary = activePage != null && activePage.IsPrimaryEntry(_navEntries[i]);
                IBrush over = primary ? MENU_PRIMARY_OVER_BRUSH : MENU_BUTTON_OVER_BRUSH;

                //Per entry (#898): a page may rest its entries in different tones (High Scores tints the rows of levels the
                //player has not finished), and this pass would otherwise overwrite that with one page-wide brush
                IBrush rest = i == _navIndex ? over
                    : primary ? MENU_PRIMARY_BRUSH
                    : activePage?.EntryRestBrushFor(_navEntries[i]) ?? MENU_BUTTON_BRUSH;

                _navEntries[i].Background = rest;
                _navEntries[i].OverBackground = cursorUp ? rest : over;
            }

            //A page may present the focused entry somewhere other than on the entry itself — the level
            //picker's detail line spells out the tile the cursor stands on (#91) — so the active page is told
            //which button that is. Null when the pointer took over; the page's own hover events carry that
            //half, so between the two exactly one device feeds the detail at a time, like the highlight.
            if (_screens.Active is MenuPage page)
                page.NavFocusChanged(cursorUp && _navIndex < _navEntries.Count ? _navEntries[_navIndex] : null);
        }

        /// <summary>
        /// A or Enter on the entry the pad's or the arrow keys' cursor stands on (#799): what presses it, at the slab's right
        /// inner edge, past the slab on the front end (<see cref="Screens.MenuPage.PromptBesideEntries"/>, #1397), and beside a
        /// link's words (#1399). Drawn by the host's batch after the desktop, the scrim's way, so no
        /// page's tree changes with the cursor and a walk down a column moves one glyph rather than relaying a page. Only while
        /// the cursor is up - the pointer clicks, and a prompt under it would be one more thing on the slab it is already
        /// pointing at - and not on an entry that carries its own prompt (<see cref="PromptedContent"/>: Back already says B) or one too small to
        /// hold a glyph beside what it shows.
        /// </summary>
        private void DrawFocusPrompt()
        {
            if (_navIndex < 0 || _navIndex >= _navEntries.Count) return;
            if (_screens.Active is MenuPage { CapturesKeyboard: true }) return;

            Button entry = _navEntries[_navIndex];
            if (entry.Content is PromptedContent || !entry.Enabled) return;

            //A finger presses the entry itself (#1052): no key, no button
            if (_promptsForTouch) return;

            bool pad = _promptsForPad;
            string glyph = pad ? PromptGlyph.PAD_A : PromptGlyph.KEY_ENTER;
            float width = pad ? _focusPromptPadWidth : _focusPromptKeysWidth;

            Point right;
            bool overScene = false;
            if (entry is Screens.MenuLink link)
            {
                //A link's slab ends where its words do (#1399), so the glyph stands just past it instead of in it. Under a
                //picture wider than the words it stands beside them on the slab: past it, MonoGame's stood against Bepu's address
                Point words = link.Words.ToGlobal(new Point(link.Words.Bounds.Width, link.Words.Bounds.Height / 2));
                Rectangle slab = link.SlabBounds;
                int slabRight = link.ToGlobal(new Point(slab.Right, 0)).X;
                int room = Scaled(LINK_PROMPT_GAP) + (int)MathF.Ceiling(width);

                right = new Point((words.X + room <= slabRight ? words.X : slabRight) + room, words.Y);
            }
            else if (_screens.Active is MenuPage { PromptBesideEntries: true })
            {
                //The front end's slabs end where the longest words do (#1397), so the glyph stands just past them, in one place
                //for the whole column
                Rectangle slab = entry.ActualBounds;
                right = entry.ToGlobal(new Point(entry.Bounds.Width, slab.Y + slab.Height / 2));
                right.X += Scaled(LINK_PROMPT_GAP) + (int)MathF.Ceiling(width);
                overScene = true;
            }
            else
            {
                if (entry.Bounds.Width < Scaled(MENU_BUTTON_WIDTH) * FOCUS_PROMPT_MIN_SHARE) return;

                Rectangle content = entry.ActualBounds;
                right = entry.ToGlobal(new Point(content.Right, content.Y + content.Height / 2));
            }

            //In the dark type on a primary action's light slab (#1305), where the near-white glyph would be lost
            Color ink = _screens.Active is MenuPage page && page.IsPrimaryEntry(entry) ? MENU_PRIMARY_TEXT : MENU_TEXT;

            Vector2 at = new(MathF.Round(right.X - width), MathF.Round(right.Y - _focusPromptInkCentre));

            OverlayBatch.Begin();
            if (overScene)
            {
                //No slab under it there, and a near-white key over a cloud is not seen at all: the HUD's own blurred black
                //backing, which every glyph that stands on the scene has (PlayHud). Centred by its own measure, a blurred
                //glyph being the larger bitmap
                int blur = Math.Max(1, Scaled(FOCUS_PROMPT_BACKING_BLUR));
                Vector2 margin = (_menuFontPrompt.MeasureString(glyph)
                    - _menuFontPrompt.MeasureString(glyph, null, 0f, 0f, FontSystemEffect.Blurry, blur)) * 0.5f;
                for (int i = 0; i < FOCUS_PROMPT_BACKING_PASSES; i++)
                    OverlayBatch.DrawString(_menuFontPrompt, glyph, at + margin, Color.Black, 0f, Vector2.Zero, Vector2.One,
                        0f, 0f, 0f, TextStyle.None, FontSystemEffect.Blurry, blur);
            }

            OverlayBatch.DrawString(_menuFontPrompt, glyph, at, ink);
            OverlayBatch.End();
        }

        /// <summary>
        /// The menu's directional input: the D-pad, the left stick and the arrow keys move the focus, A or
        /// Enter presses the focused entry, B backs out exactly as Escape does. <b>Left and right are the
        /// page's own</b> (#273) — the level picker pages between chapters on them — and nothing happens on a
        /// page that does not claim them.
        /// <para>
        /// This is what makes the game shippable on a pad at all — it is otherwise fully playable on one (aim
        /// on the right stick, fire on the right trigger, precise aim on the left), and <c>Buttons.Back</c>
        /// already opens the pause menu, so without this the pad could open a menu it could not then use.
        /// </para>
        /// <para>
        /// Called only while the window is focused, since a pad reports through XInput whether it is or not —
        /// the same gate the precise-aim trigger has.
        /// </para>
        /// </summary>
        private void UpdateMenuNavigation(float elapsed, KeyboardState keyboard, GamePadState pad, MouseState mouse,
            bool edgeInputAllowed)
        {
            if (_navEntries.Count == 0) return;

            //Moving the pointer puts the focus cursor away again: the hover and the cursor use the same
            //highlight, and two entries lit at once reads as a bug rather than as two input devices

            if (Math.Abs(mouse.X - _navMouseAt.X) > NAV_MOUSE_WAKE_PIXELS
                || Math.Abs(mouse.Y - _navMouseAt.Y) > NAV_MOUSE_WAKE_PIXELS)
            {
                _navMouseAt = new Point(mouse.X, mouse.Y);

                if (_navIndex >= 0)
                {
                    _navIndex = -1;
                    ApplyNavHighlight();
                }
            }

            KeepNavFocusInView();

            int direction = 0;

            if (keyboard.IsKeyDown(Keys.Down) || pad.IsButtonDown(Buttons.DPadDown)
                || pad.ThumbSticks.Left.Y < -NAV_STICK_DEADZONE) direction = 1;
            else if (keyboard.IsKeyDown(Keys.Up) || pad.IsButtonDown(Buttons.DPadUp)
                || pad.ThumbSticks.Left.Y > NAV_STICK_DEADZONE) direction = -1;

            //Which of the two hands moved it: the pad answers its own steps (#800), never the arrow keys' — a pad lying on
            //the desk beside a keyboard player stays still
            bool padVertical = pad.IsButtonDown(Buttons.DPadDown) || pad.IsButtonDown(Buttons.DPadUp)
                || Math.Abs(pad.ThumbSticks.Left.Y) > NAV_STICK_DEADZONE;

            //On a page laid out as a grid (#848, the level picker), the pad moves the cursor to the entry in the direction
            //pressed — down from a tile is the tile under it — where the arrow keys keep walking the list in order, so a
            //keyboard player, whose left and right turn the chapter there, can still reach every entry
            bool padWalksGrid = _screens.Active is MenuPage { PadWalksGrid: true };

            if (HeldDirectionFires(direction, ref _navDirection, ref _navRepeatDelay, elapsed))
            {
                if (padVertical && padWalksGrid && _navIndex >= 0)
                {
                    if (StepNavToward(0, direction)) _audioDirector.Rumble.UiStep();
                }
                else
                {
                    StepNavFocus(direction);
                    if (padVertical) _audioDirector.Rumble.UiStep();
                }
            }

            int sideways = 0;

            if (keyboard.IsKeyDown(Keys.Right) || pad.IsButtonDown(Buttons.DPadRight)
                || pad.ThumbSticks.Left.X > NAV_STICK_DEADZONE) sideways = 1;
            else if (keyboard.IsKeyDown(Keys.Left) || pad.IsButtonDown(Buttons.DPadLeft)
                || pad.ThumbSticks.Left.X < -NAV_STICK_DEADZONE) sideways = -1;

            //Sideways is the page's first and the row's when the page declines (PressSideways says why)
            bool padSideways = pad.IsButtonDown(Buttons.DPadRight) || pad.IsButtonDown(Buttons.DPadLeft)
                || Math.Abs(pad.ThumbSticks.Left.X) > NAV_STICK_DEADZONE;

            if (HeldDirectionFires(sideways, ref _navSideDirection, ref _navSideRepeatDelay, elapsed))
            {
                //The pad on a grid page walks it sideways too (#848): its left and right are the cursor's, and the page is
                //turned by the shoulders, as the prompts under the page's arrows say. The first press only raises the cursor.
                if (padSideways && padWalksGrid)
                {
                    if (_navIndex < 0)
                    {
                        StepNavFocus(1);
                        _audioDirector.Rumble.UiStep();
                    }
                    else if (StepNavToward(sideways, 0)) _audioDirector.Rumble.UiStep();
                }
                else PressSideways(sideways, padSideways);
            }

            if (!edgeInputAllowed) return;

            //The pad's shoulders page sideways too (#686): one press, one page, never a held walk - they are the keys a
            //pad player turns a tab with, and the picker's chapters and Help's pages turn on them alike
            int shoulder = (IsPadEdge(pad, Buttons.RightShoulder) ? 1 : 0) - (IsPadEdge(pad, Buttons.LeftShoulder) ? 1 : 0);

            if (shoulder != 0) PressShoulder(shoulder);

            //The Konami code, before B and A are acted on: the A that completes it must not also press the entry
            //the cursor is on, and up-up-down-down leaves that on the first — New Game / Continue, which starts
            //a level. Everywhere but the main menu it forgets what it has seen.
            if (_screens.Active == _mainMenuPage)
            {
                if (FeedKonamiCode(keyboard, pad)) return;
            }
            else
            {
                _konamiCode.Reset();
                _konamiStick.Reset();
            }

            //B is Escape. Read before A, since backing out changes the screen the accept below would act on. On the pause
            //the Menu button that paused the game resumes it as well (#799) - a pad player's pause is one button, both ways.
            //And on Android the system's back gesture, which MonoGame reports as the pad's Back (#1052): one page back, as on
            //every phone; the main menu has no back, so the gesture there does nothing rather than close the game
            if ((pad.IsButtonDown(Buttons.B) && !_previousPad.IsButtonDown(Buttons.B))
                || (_screens.Active is PausePage && IsPadEdge(pad, Buttons.Start))
                || (OperatingSystem.IsAndroid() && IsPadEdge(pad, Buttons.Back)))
            {
                _audioDirector.Rumble.UiBack();
                MenuBack();
                return;
            }

            bool padAccept = pad.IsButtonDown(Buttons.A) && !_previousPad.IsButtonDown(Buttons.A);

            if (padAccept || IsKeyEdge(keyboard, Keys.Enter))
            {
                //Pressing accept with the cursor down only raises it. Firing the top entry instead would make
                //the pad's first press mean whatever happened to be first — a level started on the press that
                //only meant to wake the menu (#607 made the top entry New Game / Continue, which starts one).
                //Felt as what it did (#800): a raised cursor is a step, a press is a press.
                if (_navIndex < 0)
                {
                    StepNavFocus(1);
                    if (padAccept) _audioDirector.Rumble.UiStep();
                }
                else
                {
                    if (padAccept) _audioDirector.Rumble.UiAccept();
                    ActivateNavEntry();
                }
            }
        }

        /// <summary>
        /// The treatment a <b>held</b> direction gets on either axis: it fires once, waits long enough that a
        /// deliberate single press stays single, then walks at a steady rate. A stick read per frame would
        /// cross the whole list — or the whole campaign — before the player let go.
        /// <para>
        /// Shared by the two axes rather than written twice (#273), because the timing is the same rule and
        /// only the action differs; each axis brings its own pair of fields, so a diagonal push holds both.
        /// </para>
        /// </summary>
        /// <param name="held">The direction this axis is already holding, updated here.</param>
        /// <param name="delay">Time left before this axis fires again, in seconds, updated here.</param>
        /// <returns>Whether the caller should act on <paramref name="direction"/> this frame.</returns>
        private static bool HeldDirectionFires(int direction, ref int held, ref float delay, float elapsed)
        {
            if (direction == 0)
            {
                held = 0;
                return false;
            }

            if (direction != held)
            {
                held = direction;
                delay = NAV_REPEAT_DELAY;
                return true;
            }

            delay -= elapsed;

            if (delay > 0f) return false;

            delay = NAV_REPEAT_INTERVAL;
            return true;
        }

        /// <summary>
        /// Hands this frame's presses of the code's ten keys to <see cref="KonamiCode"/> and answers a completed
        /// code (#230): the arrow keys, the D-pad or the left stick for the directions, the B and A keys or the pad's face
        /// buttons. Presses, never a held key's repeats - a code is spelled in taps, so the stick counts once a push from
        /// rest (<see cref="StickTap"/>, #818: the owner tried the code on a pad, where the stick is the hand that walks
        /// this menu, and nothing happened).
        /// </summary>
        /// <returns>True on the frame the code is completed, so the caller can swallow the press that did it.</returns>
        private bool FeedKonamiCode(KeyboardState keyboard, GamePadState pad)
        {
            KonamiKey? stick = _konamiStick.Feed(pad.ThumbSticks.Left.X, pad.ThumbSticks.Left.Y);

            //| and not ||: every press this frame is recorded, in the code's own order, whichever completes it
            bool found =
                KonamiPress(IsKeyEdge(keyboard, Keys.Up) || IsPadEdge(pad, Buttons.DPadUp) || stick == KonamiKey.Up, KonamiKey.Up)
                | KonamiPress(IsKeyEdge(keyboard, Keys.Down) || IsPadEdge(pad, Buttons.DPadDown) || stick == KonamiKey.Down,
                    KonamiKey.Down)
                | KonamiPress(IsKeyEdge(keyboard, Keys.Left) || IsPadEdge(pad, Buttons.DPadLeft) || stick == KonamiKey.Left,
                    KonamiKey.Left)
                | KonamiPress(IsKeyEdge(keyboard, Keys.Right) || IsPadEdge(pad, Buttons.DPadRight) || stick == KonamiKey.Right,
                    KonamiKey.Right)
                | KonamiPress(IsKeyEdge(keyboard, Keys.B) || IsPadEdge(pad, Buttons.B), KonamiKey.B)
                | KonamiPress(IsKeyEdge(keyboard, Keys.A) || IsPadEdge(pad, Buttons.A), KonamiKey.A);

            if (!found) return false;

            //One line for a found secret, so a scripted run (padpress=) can be read for it rather than photographed
            Console.WriteLine($"[konami] The code is complete at {WallClock.ToString("0.00", CultureInfo.InvariantCulture)} s: the title dances");

            _titleWordmark?.Celebrate(WallClock);
            _konamiJingleClock = 0f;
            _konamiJingleNote = 0;

            return true;
        }

        private bool KonamiPress(bool pressed, KonamiKey key) => pressed && _konamiCode.Record(key);

        private bool IsPadEdge(GamePadState pad, Buttons button) =>
            pad.IsButtonDown(button) && !_previousPad.IsButtonDown(button);

        //The left button as the menu frame last saw it, for a click's edge while a page stands aside (#861) - Myra reads
        //clicks itself, but it is fed nothing then
        private bool _menuMouseWasDown;

        //Whether a finger was on the screen at the menus' last frame (#1067): a landing finger skips a page standing aside
        private bool _menuTouchWasDown;

        //How far the right trigger is pulled before it counts as a press in the menus (#861: it skips a tour, as it skips
        //the chapter's own flythrough in play)
        private const float NAV_TRIGGER_PULL = 0.5f;

        //A pointer over the game's own client area: Mouse.GetState reads positions over the title bar and other windows too
        private bool IsInsideViewport(MouseState mouse) =>
            mouse.X >= 0 && mouse.X < GraphicsDevice.Viewport.Width && mouse.Y >= 0 && mouse.Y < GraphicsDevice.Viewport.Height;

        /// <summary>
        /// One frame of the birthday on the front end (see <see cref="BIRTHDAY_DANCE_EVERY"/>): nothing unless the main
        /// menu is the page on top, the one place the title stands.
        /// </summary>
        private void StepBirthday(float elapsed)
        {
            if (_screens.Active != _mainMenuPage) return;

            if (!_birthdayGreeted)
            {
                _birthdayGreeted = true;
                _confetti?.Celebrate(BIRTHDAY_CONFETTI_SECONDS);
                _audioDirector.Sfx.PlayPartyPopper();
            }

            _birthdayDanceClock += elapsed;
            if (_birthdayDanceClock < BIRTHDAY_DANCE_EVERY) return;

            _birthdayDanceClock = 0f;
            _titleWordmark?.Celebrate(WallClock);
        }

        /// <summary>Sounds the Konami jingle's notes as their time comes; nothing once the last has played.</summary>
        private void StepKonamiJingle(float elapsed)
        {
            if (_konamiJingleNote >= KONAMI_JINGLE.Length) return;

            _konamiJingleClock += elapsed;

            while (_konamiJingleNote < KONAMI_JINGLE.Length && _konamiJingleClock >= _konamiJingleNote * KONAMI_NOTE_GAP)
            {
                _audioDirector.Sfx.PlayStarEarned(_konamiJingleNote, KONAMI_JINGLE.Length, KONAMI_JINGLE[_konamiJingleNote]);
                _konamiJingleNote++;
            }
        }

        /// <summary>
        /// One sideways press of the arrow keys, or of the pad's D-pad or stick off a grid page, and what it did: turned the
        /// page, walked the row, or nothing. Sideways is the PAGE's first: a page that wants it says so and says whether it
        /// acted, so the tick sounds where something moved. The sound is played here rather than in the page for the same
        /// reason MenuClickable owns the click: the audio is the frame's, and a page reaching for it would be a second copy of
        /// that rule. What a page leaves is the ROW's (#805): the focus moves to the entry beside it in the same row, so
        /// About's Play and Next, the Jukebox's controls and any other row a page lays out side by side are walked with the
        /// arrows the player sees them in - one rule for every page rather than an override each page has to remember.
        /// </summary>
        private SidewaysResult PressSideways(int sideways, bool padSideways)
        {
            if (_screens.Active is MenuPage sidewaysPage && sidewaysPage.PageSideways(sideways))
            {
                _audioDirector.Sfx.PlayUiTick();
                if (padSideways) _audioDirector.Rumble.UiPage(sideways);
                return SidewaysResult.Turned;
            }

            if (!StepNavAcrossRow(sideways)) return SidewaysResult.Nothing;

            if (padSideways) _audioDirector.Rumble.UiStep();
            return SidewaysResult.Walked;
        }

        /// <summary>
        /// One press of a pad shoulder (−1 / +1), through the page's own door for it (<see cref="MenuPage.ShoulderTurn"/>,
        /// which is <see cref="MenuPage.PageSideways"/> unless a page tells the two apart, as About's player row does, #807).
        /// </summary>
        private SidewaysResult PressShoulder(int shoulder)
        {
            if (_screens.Active is not MenuPage shoulderPage || !shoulderPage.ShoulderTurn(shoulder)) return SidewaysResult.Nothing;

            _audioDirector.Sfx.PlayUiTick();
            _audioDirector.Rumble.UiPage(shoulder);
            return SidewaysResult.Turned;
        }

        private enum SidewaysResult { Nothing, Turned, Walked }

        /// <summary>
        /// <c>menucursor=</c>'s presses (#807): <c>left</c>/<c>right</c> as the arrow keys, <c>lb</c>/<c>rb</c> as
        /// the pad's shoulders, <c>enter</c> as Enter or A on the entry the cursor stands on (#1399), through the same calls
        /// the menu's frame makes, with a line saying what each did and where the cursor stands after it. Testing
        /// only: a page turned or a row walked cannot be seen on a desktop nobody is at.
        /// </summary>
        internal void PressSidewaysForTesting(string press)
        {
            SidewaysResult result;
            switch (press.ToLowerInvariant())
            {
                case "enter":
                    Console.WriteLine($"[cursor] Testing: enter on {ActiveScreenName}, entry {_navIndex + 1} of {_navEntries.Count}");
                    ActivateNavEntry();
                    return;
                case "left": result = PressSideways(-1, false); break;
                case "right": result = PressSideways(1, false); break;
                case "lb": result = PressShoulder(-1); break;
                case "rb": result = PressShoulder(1); break;
                default:
                    Console.WriteLine($"[cursor] Testing: no press '{press}' (left, right, lb, rb, enter)");
                    return;
            }

            //A turn is rebuilt on the next update, so where the cursor lands after one is ReportMenuCursorForTesting's to say
            Console.WriteLine(result == SidewaysResult.Turned
                ? $"[cursor] Testing: {press} on {ActiveScreenName}: turned the page"
                : $"[cursor] Testing: {press} on {ActiveScreenName}: {(result == SidewaysResult.Walked ? "walked the row" : "nothing")}, the cursor on entry {_navIndex + 1} of {_navEntries.Count}");
        }

        /// <summary>Where the menus' cursor stands, once <c>menucursor=</c>'s presses have been acted on (#807). Testing only.</summary>
        internal void ReportMenuCursorForTesting() =>
            Console.WriteLine($"[cursor] Testing: after the presses the cursor is on entry {_navIndex + 1} of {_navEntries.Count} on {ActiveScreenName}");

        /// <summary>
        /// The row rule (#805): moves the focus to the nearest entry beside the focused one on the side asked - an entry
        /// whose middle stands within the focused one's height, so the two are one row as the player reads it - and says
        /// whether there was one. Nothing moves at a row's end or with no cursor up; the press is then simply nothing, as
        /// it was on every such page before. Read off where the entries stand on screen, so it is the layout the player
        /// sees and not the order the tree was walked in.
        /// </summary>
        private bool StepNavAcrossRow(int direction)
        {
            if (_navIndex < 0 || _navIndex >= _navEntries.Count) return false;

            Button here = _navEntries[_navIndex];
            Point at = here.ToGlobal(Point.Zero);
            int top = at.Y, bottom = at.Y + here.Bounds.Height, middle = at.X + here.Bounds.Width / 2;

            int found = -1, nearest = int.MaxValue;
            for (int i = 0; i < _navEntries.Count; i++)
            {
                if (i == _navIndex) continue;

                Button other = _navEntries[i];
                Point corner = other.ToGlobal(Point.Zero);
                int otherMiddleY = corner.Y + other.Bounds.Height / 2;
                if (otherMiddleY < top || otherMiddleY > bottom) continue;

                int ahead = (corner.X + other.Bounds.Width / 2 - middle) * direction;
                if (ahead > 0 && ahead < nearest)
                {
                    nearest = ahead;
                    found = i;
                }
            }

            if (found < 0) return false;

            _navIndex = found;
            _audioDirector.Sfx.PlayUiTick();
            ApplyNavHighlight();
            _navRevealPending = !ScrollNavEntryIntoView();
            return true;
        }

        /// <summary>
        /// Moves the focus cursor to the entry that lies in the direction pressed (#848), measured on the screen
        /// (<see cref="NavWalk.Toward"/>, which says how). <see cref="StepNavAcrossRow"/>'s geometry in two dimensions, for a
        /// page that says it is a grid (<see cref="MenuPage.PadWalksGrid"/>); every other page keeps the list's order on up
        /// and down. False, and nothing moved, when there is no entry that way. On a press, never per frame; the rectangles
        /// go into a list kept for it, so a press allocates nothing once the list has grown.
        /// </summary>
        private bool StepNavToward(int dx, int dy)
        {
            if (_navIndex < 0 || _navIndex >= _navEntries.Count) return false;

            _navWalkBounds.Clear();
            foreach (Button entry in _navEntries)
            {
                Point corner = entry.ToGlobal(Point.Zero);
                _navWalkBounds.Add(new Rectangle(corner.X, corner.Y, entry.Bounds.Width, entry.Bounds.Height));
            }

            int found = NavWalk.Toward(_navWalkBounds, _navIndex, dx, dy);
            if (found < 0) return false;

            _navIndex = found;
            _audioDirector.Sfx.PlayUiTick();
            ApplyNavHighlight();
            _navRevealPending = !ScrollNavEntryIntoView();
            return true;
        }

        //The entries' rectangles for StepNavToward, refilled on each press
        private readonly List<Rectangle> _navWalkBounds = new();

        private void StepNavFocus(int direction)
        {
            //The first press only shows the cursor, at the top of the list, rather than stepping off nothing
            _navIndex = _navIndex < 0
                ? (direction > 0 ? 0 : _navEntries.Count - 1)
                : (_navIndex + direction + _navEntries.Count) % _navEntries.Count;

            //Only user input reaches here — a screen change restores the cursor in CollectNavEntries by
            //assignment, deliberately, so arriving on a page does not tick.
            _audioDirector.Sfx.PlayUiTick();

            ApplyNavHighlight();
            _navRevealPending = !ScrollNavEntryIntoView();
        }

        /// <summary>
        /// Keeps the focused entry inside its scroller's view whatever moved (#740), once a frame before the walk reads
        /// its input, so what it reads was laid out by the frame just drawn. A focus that was set rather than stepped -
        /// a page arriving with its list still scrolled where the player left it - is revealed by scrolling to it. A
        /// list the walk did not scroll - the wheel - takes the focus with it instead, onto the first entry wholly in view
        /// on the side it left by: the player moved the list, so the list stays where they put it. (Dragging the scroll
        /// bar is the pointer moving, which puts the cursor away after a few pixels, so the wheel is the case.)
        /// </summary>
        private void KeepNavFocusInView()
        {
            ScrollViewer scroller = _navIndex >= 0 && _navIndex < _navScrollers.Count ? _navScrollers[_navIndex] : null;

            //Off every list (Back, the headings), or no cursor up: nothing to keep in view
            if (scroller == null)
            {
                _navRevealPending = false;
                _navScrollerSeen = null;
                return;
            }

            if (_navRevealPending)
            {
                _navRevealPending = !ScrollNavEntryIntoView();
                return;
            }

            if (scroller == _navScrollerSeen && scroller.ScrollPosition.Y != _navScrollSeen
                && NavViewport(scroller, out Rectangle window) && !InView(_navEntries[_navIndex], window))
            {
                FocusNavEntryInView(scroller, window);
            }

            _navScrollerSeen = scroller;
            _navScrollSeen = scroller.ScrollPosition.Y;
        }

        /// <summary>
        /// Moves the focus onto an entry of <paramref name="scroller"/> wholly inside <paramref name="window"/>: the first
        /// in walk order when the list has been scrolled down past the one it was on, the last when up. On a grid that is
        /// the top visible row's leftmost tile or the bottom row's rightmost, not the same column. Silent, as an arrival
        /// is: the player turned the wheel, not the cursor.
        /// </summary>
        private void FocusNavEntryInView(ScrollViewer scroller, Rectangle window)
        {
            bool leftAbove = _navEntries[_navIndex].ToGlobal(Point.Zero).Y < window.Top;
            int found = -1;

            for (int i = 0; i < _navEntries.Count; i++)
            {
                if (_navScrollers[i] != scroller || !InView(_navEntries[i], window)) continue;

                found = i;
                if (leftAbove) break;
            }

            if (found < 0) return;

            _navIndex = found;
            ApplyNavHighlight();
        }

        /// <summary>
        /// A scroller's viewport in GLOBAL coordinates, false before it has been laid out. Myra's
        /// <c>ActualBounds</c> is in the widget's own space - measured at (0, 0) on the level picker, whose grid stood
        /// at (462, 325) on the screen (#740) - so only its size is taken, and the corner comes from
        /// <c>ToGlobal</c>, the same space an entry's own position is read in.
        /// </summary>
        private static bool NavViewport(ScrollViewer scroller, out Rectangle window)
        {
            Rectangle local = scroller.ActualBounds;
            Point corner = scroller.ToGlobal(new Point(local.X, local.Y));

            window = new Rectangle(corner.X, corner.Y, local.Width, local.Height);
            return local.Height > 0;
        }

        /// <summary>Whether <paramref name="entry"/> lies wholly inside <paramref name="window"/>, top to bottom.</summary>
        private static bool InView(Button entry, Rectangle window)
        {
            int top = entry.ToGlobal(Point.Zero).Y;
            return entry.Bounds.Height > 0 && top >= window.Top && top + entry.Bounds.Height <= window.Bottom;
        }

        /// <summary>
        /// Brings the focused entry inside its scroller's viewport, so walking the list with a pad or the arrow
        /// keys can leave the first screenful (#245). Until this existed the focus walked on past the bottom of
        /// the window and the highlight went with it: the level picker's set has been longer than one screen
        /// since thirty entries, and at forty the campaign's finale sits two screens down, reachable only with
        /// the mouse wheel. Both pickers scroll (<see cref="MenuScroll"/> is used by the level list and the
        /// scene list), so both are fixed by this.
        /// <para>
        /// It works in GLOBAL coordinates and moves the scroll by a DIFFERENCE, which is what makes it robust:
        /// the entry's own on-screen position already has whatever scroll offset is in force folded into it, so
        /// there is no need to know how Myra composes the two — and no second copy of that arithmetic to get
        /// out of step with the library. An entry already fully in view is left alone, which is what keeps a
        /// step inside the visible rows from nudging the list.
        /// </para>
        /// <para>
        /// ⚠ <b>Both sides have to be global, and until #740 the viewport was not:</b> it was the scroller's
        /// <c>ActualBounds</c>, which Myra keeps in the widget's own space, (0, 0) at its corner. The window was read
        /// as high up the screen as the list stands below its top edge (about 90 pixels on the Scene page at 1600x900),
        /// so walking down scrolled that much too far and walking up stopped scrolling while the lit entry was still
        /// that far out of sight above the list - photographed: twelve steps up the Scene list lit Desert, hidden
        /// above it. Where a list stands lower than it is tall, every step sent it to its bottom.
        /// <see cref="NavViewport"/> is the global one.
        /// </para>
        /// </summary>
        /// <returns>False only when nothing has been laid out yet to measure, so the caller can try again on a later
        /// frame (<see cref="KeepNavFocusInView"/>); true once the entry is in view or has no scroller to be in.</returns>
        private bool ScrollNavEntryIntoView()
        {
            if (_navIndex < 0 || _navIndex >= _navScrollers.Count) return true;

            ScrollViewer scroller = _navScrollers[_navIndex];

            //Null for every entry outside a scroller — the headings and Back, which are outside on purpose
            //(the way out of a page must not be the thing that scrolled away). Nothing to do for those, and
            //deliberately NOT "scroll the list back": the list stays where the player left it.
            if (scroller == null) return true;

            int entryHeight = _navEntries[_navIndex].Bounds.Height;

            //Before the first layout pass a widget's bounds are zero, and a zero-height window would make
            //every entry read as out of view and send the scroll to a nonsense place. CollectNavEntries can
            //run on the frame a page is built, so this is reachable rather than theoretical.
            if (!NavViewport(scroller, out Rectangle window) || entryHeight <= 0) return false;

            int top = _navEntries[_navIndex].ToGlobal(Point.Zero).Y;
            int bottom = top + entryHeight;

            //A row of context on the side being approached, so the focused tile is not flush against the edge
            //with nothing beyond it — walking a grid reads better when the next row is already showing.
            int margin = Scaled(MENU_SCROLL_INTO_VIEW_MARGIN);

            int shift = 0;
            if (top - margin < window.Top) shift = top - margin - window.Top;            //negative: scroll up
            else if (bottom + margin > window.Bottom) shift = bottom + margin - window.Bottom;

            if (shift != 0)
            {
                Point at = scroller.ScrollPosition;
                int limit = scroller.ScrollMaximum.Y;

                scroller.ScrollPosition = new Point(at.X, Math.Clamp(at.Y + shift, 0, Math.Max(0, limit)));
            }

            //The walk's own scroll, so KeepNavFocusInView does not take it for the player's
            _navScrollerSeen = scroller;
            _navScrollSeen = scroller.ScrollPosition.Y;
            return true;
        }

        /// <summary>
        /// How much of the row beyond the focused entry <see cref="ScrollNavEntryIntoView"/> keeps showing, in
        /// the same 2160p design units as the rest of the menu. Sized to about half a level tile, which is
        /// enough to say "there is more this way" without spending a whole row of the viewport on it.
        /// </summary>
        private const int MENU_SCROLL_INTO_VIEW_MARGIN = 60;

        /// <summary>
        /// Presses the focused entry. The action is carried on the button's own <c>Tag</c> because the entries
        /// are found by walking the widget tree, which has no way back to the delegate handed to
        /// <see cref="MenuButton(string, Action, out Label)"/> — and reaching into Myra's own click plumbing would tie this to a version
        /// of it. Returns immediately after: the action may swap the screen or tear the session down, and
        /// <see cref="_navEntries"/> is not the same list afterwards.
        /// </summary>
        private void ActivateNavEntry()
        {
            if (_navIndex < 0 || _navIndex >= _navEntries.Count) return;

            (_navEntries[_navIndex].Tag as Action)?.Invoke();
        }

        #endregion

        /// <summary>
        /// A plate behind a column that carries actual prose. A scrim alone is not enough for small text
        /// over a moving scene — every line lands on a different background — and darkening the whole scrim
        /// would throw away the scene the screen is standing in. No frame: the edge of the plate is the tone
        /// step itself, which is all it takes, and a drawn border is one more shape to fight the backdrop.
        /// The button screens need no plate at all — a button carries its own background.
        /// <para>
        /// It comes out <b>wider than the column it holds</b> everywhere but one page, and that is what makes
        /// its width worth a word: About, Settings, the scene picker and the level picker wrap their <i>whole
        /// page</i> in one — buttons included — so the plate is the card and is wider than everything on it by
        /// its own padding. The result screen is the exception: there it holds only the score table and stands
        /// as a <b>sibling</b> of the buttons in the same stack, which is why that one call site pins its width
        /// to <see cref="MenuColumnWidth"/> (#179). The tone step that separates a plate from a control is
        /// <see cref="MENU_PLATE"/>'s own business.
        /// </para>
        /// </summary>
        /// <param name="prose">A page of reading (About, Settings, Help): the more opaque <see cref="MENU_PROSE_PLATE"/>, so the
        /// cluster behind cannot be read through a paragraph (#867).</param>
        internal Panel Plate(Widget content, bool prose = false)
        {
            Panel plate = new()
            {
                Background = prose ? MENU_PROSE_PLATE_BRUSH : MENU_PLATE_BRUSH,
                Padding = ScaledThickness(MENU_PLATE_PADDING_X, MENU_PLATE_PADDING_Y),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };

            plate.Widgets.Add(content);

            return plate;
        }

        /// <summary>
        /// A screen: the page's widgets over the whole frame. It carries <b>no background</b> — the scrim a
        /// dimming page wants is the host's own quad since #114 (see the scrim block in Draw) — but the panel
        /// still stretches, because it is what places its children and what Myra hit-tests.
        /// <para>
        /// One child is the usual case and it is a centred column. Several is the front end since #217, which
        /// is laid out as a <b>composition</b> instead of a stack: a Myra <c>Panel</c> arranges every child
        /// against the full client rectangle by that child's own alignment, so a title pinned top-right and a
        /// column pinned bottom-left are two children here rather than a grid. They are added in the order the
        /// <b>pad and the arrow keys</b> should step through, since <c>CollectNavEntries</c> follows the order
        /// widgets were added and not where they landed.
        /// </para>
        /// </summary>
        internal static Panel ScreenRoot(params Widget[] content)
        {
            Panel panel = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };

            foreach (Widget child in content) panel.Widgets.Add(child);

            return panel;
        }

        /// <summary>
        /// Wraps a column that may be taller than the window in a scroller, bounded to what is left of the
        /// viewport once the things around it have their room. Everything else on a page is short by
        /// construction; a level list is as long as the campaign, and the tenth level made the picker overrun
        /// the window — its last two entries <i>and the Back button</i> were off the bottom with no way to
        /// reach any of them.
        /// <para>
        /// The heading and Back deliberately stay <b>outside</b> it: the way out of a page must not be the
        /// thing that scrolled away. Bounded at build time off the live viewport, which is correct because a
        /// resize rebuilds the tree (see <c>MenuPage.Root</c>).
        /// </para>
        /// <para>
        /// <b>The pad and the arrow keys reach into it and scroll it.</b> They reach the entries because
        /// <see cref="CollectNavEntries(Widget, ScrollViewer)"/> descends into the scroller's content by name,
        /// which it did not until #91 (the content is not among an <c>IContainer</c>'s <c>Widgets</c>, so
        /// everything in here was simply invisible to the walk and the first Down landed on Back); and the
        /// focused entry is brought into view by <see cref="ScrollNavEntryIntoView"/> since #245, which is
        /// where that arithmetic lives — with the navigation rather than here, because this method knows
        /// nothing about which entry has the focus. Before it, the mouse wheel was the only way through an
        /// overlong page: at forty levels the walk went two screens past the bottom with the list unmoved and
        /// nothing highlighted anywhere on screen.
        /// </para>
        /// <para>
        /// <b>The mouse wheel moves it a fifth of its height a notch, up to four times that in a fast spin</b> (<see cref="MenuScrollViewer"/>, #952): the
        /// scroller is that subclass, because Myra's own step was about twenty pixels whatever the list or the
        /// resolution. "The mouse wheel over a list" in <c>docs/game-shell/menu-navigation.md</c> has the figures.
        /// </para>
        /// <para>
        /// <b>A list that is cut stands its cut clear of what is above and below it</b> (#1002): a margin of
        /// <see cref="MENU_SCROLL_EDGE_GAP"/> at both ends, inside the bound (Myra counts a margin in <c>MaxHeight</c>), so the
        /// list is cut a gap away from the tabs or the heading over it and from Back under it, and the scroller clips at its
        /// own box rather than at the margin's edge (<see cref="MenuScrollViewer"/>). Before, the cut was the neighbours' own
        /// edge: a line of Help sliced mid-sentence sat right on Back and the Jukebox's last chapter right on it, which read
        /// as the page overlapping itself rather than as more to scroll. Only where the content is taller than the bound,
        /// since a list that fits is never cut: the level picker's two rows of tiles fit, and the gap would only have grown
        /// its plate over the foot of the cluster the camera frames above it (photographed).
        /// </para>
        /// </summary>
        /// <param name="reservedDesignUnits">Height the page needs around the scroller — its heading, its
        /// Back button and the plate's padding — in the same 2160p design units everything else here uses.</param>
        /// <param name="clearEdges">Whether the clear band is kept whether or not the content is cut: a page whose
        /// scrollers stand in one frame (Help's six tabs, #729) keeps it on all of them, or a tab that fits would start its
        /// text a band higher than one that scrolls. Help on the phone layout then keeps the top band alone, setting the
        /// margin itself (<c>HelpPage.BuildRailTree</c>, #1183).</param>
        internal ScrollViewer MenuScroll(Widget content, int reservedDesignUnits, bool clearEdges = false, bool mustFit = false)
        {
            //Floored, so a window too short for the reserve gives a usable scroller rather than a zero-height
            //one that hides the list completely
            int available = GraphicsDevice.Viewport.Height - Scaled(reservedDesignUnits);
            int bound = Math.Max(Scaled(MENU_SCROLL_MIN_HEIGHT), available);

            //The content's own height, laid out unbounded: once, when the tree is built
            int natural = content.Measure(new Point(int.MaxValue / 2, int.MaxValue / 2)).Y;
            bool cut = clearEdges || natural > bound;

            //A scroller that is meant to show its whole content tells the page how much it cuts (#1052), so a page laid out
            //larger than its design can find it does not fit (FitPage), and is let out to its content once it does
            if (mustFit && natural > bound && PageBuilding != null)
                PageBuilding.ScrollShortfall += natural + 2 * Scaled(MENU_SCROLL_EDGE_GAP) - bound;

            MenuScrollViewer scroller = new()
            {
                Content = content,
                ShowHorizontalScrollBar = false,
                MaxHeight = bound,
                //Not ScaledThickness, whose zero is a pixel (Scaled never returns less than 1): a cut scroller would stand a
                //pixel in from the text's left edge and two wider than one that fits
                Margin = cut ? new Thickness(0, Scaled(MENU_SCROLL_EDGE_GAP), 0, Scaled(MENU_SCROLL_EDGE_GAP)) : new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };

            if (mustFit) PageBuilding?.MustFitScrollers.Add((scroller, natural));

            return scroller;
        }

        /// <summary>The least a <see cref="MenuScroll"/> may be bounded to, however short the window.</summary>
        private const int MENU_SCROLL_MIN_HEIGHT = 400;

        /// <summary>
        /// The clear band between a <see cref="MenuScroll"/>'s clip and its neighbours at each end, in design units (#1002):
        /// the review's 15 to 20 pixels at 1080p, on top of the column's own spacing.
        /// </summary>
        internal const int MENU_SCROLL_EDGE_GAP = 36;

        internal VerticalStackPanel MenuColumn() => new()
        {
            Spacing = Scaled(MENU_COLUMN_SPACING),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        internal Label ScreenHeading(string text) => new()
        {
            Text = text,
            Font = _menuFontHeading,
            TextColor = MENU_TEXT,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = ScaledThickness(0, 0, 0, 43),
        };

        /// <summary>
        /// Which build this is (<see cref="BuildVersion.DisplayName"/>: <c>v0.2.1</c>, or <c>dev-&lt;sha&gt;</c> off a
        /// local build, and <c>ARM64</c> after either on the Raspberry Pi build, #788), in small type in the frame's
        /// bottom-right corner. Two pages carry it, the front end and About — the
        /// places a player looks when they want to say which version they are running — and both add the same widget,
        /// so the tag is in the same place on each.
        /// <para>
        /// It stands on a plate for the reason the quality notice does: the front end has no scrim, and a line of
        /// small print over open water or a lit skyline needs one (see <see cref="Plate"/>). The corner is
        /// <see cref="Screens.MainMenuPage.FRONT_INSET"/> in from both edges — the front end's own inset, which puts
        /// its right edge under the 3D title's and its bottom edge level with the entries' — and its colour is
        /// <see cref="MENU_TEXT_DIM"/>, the aside's, because nothing about it is to be read before the entries.
        /// </para>
        /// </summary>
        internal Label VersionTag() => new()
        {
            Text = BuildVersion.DisplayName,
            Font = _menuFontSmall,
            TextColor = MENU_TEXT_DIM,
            Background = MENU_TAG_BRUSH,
            Padding = ScaledThickness(24, 10),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = ScaledThickness(0, 0, Screens.MainMenuPage.FRONT_INSET, Screens.MainMenuPage.FRONT_INSET),
        };

        internal Button MenuButton(string text, Action onClick) => MenuButton(text, onClick, out _);

        /// <summary>
        /// A menu button around content of the caller's own (#784: a media symbol instead of a word) — the worded
        /// button's width, padding, brushes, click sound and pad entry, so it stands in a row of worded ones as one of them.
        /// </summary>
        internal Button MenuButton(Widget content, Action onClick)
        {
            Button button = MenuClickable(content, onClick);

            button.Width = Scaled(MENU_BUTTON_WIDTH);
            button.Padding = ScaledThickness(43, 18);

            return button;
        }

        /// <summary>
        /// A prompt for the menus (#799): <paramref name="pad"/> drawn for a pad player and <paramref name="keys"/> for a
        /// keyboard one (<see cref="PromptsForPad"/>), at the keycap size, as tall as a line of the body face.
        /// </summary>
        internal PromptGlyph Prompt(string pad, string keys) => new(this, _menuFontPrompt, pad, keys, _menuFontBody.LineHeight);

        /// <summary>
        /// A worded menu button with the key or pad button that presses it at one end of its slab (#799): B on Back, LB on
        /// Previous. The word stays centred where every other entry's is, so a column of entries still reads as one, and
        /// the glyph stands at the slab's inner edge on <paramref name="side"/>. The content is a
        /// <see cref="PromptedContent"/>, which is how the focus cursor knows not to draw A over an entry that already
        /// says what presses it.
        /// </summary>
        internal Button MenuButton(string text, Action onClick, PromptGlyph prompt, HorizontalAlignment side, out Label label)
        {
            label = EntryWords(new Label(), text);

            return MenuButton(label, onClick, prompt, side);
        }

        private Button MenuButton(Label label, Action onClick, PromptGlyph prompt, HorizontalAlignment side)
        {
            prompt.HorizontalAlignment = side;

            PromptedContent content = new();
            content.Widgets.Add(label);
            content.Widgets.Add(prompt);

            Button button = MenuClickable(content, onClick);

            button.Width = Scaled(MENU_BUTTON_WIDTH);
            button.Padding = ScaledThickness(43, 18);

            return button;
        }

        /// <summary>
        /// <see cref="FrontEndEntry(string, Action, out Label)"/> with its prompt at the slab's right end (#799) - the front
        /// end's words stand at the left, so the right is where nothing is.
        /// </summary>
        internal Button FrontEndEntry(string text, Action onClick, PromptGlyph prompt)
        {
            Label label = FrontEndWords(text);
            prompt.Backing = new Screens.TextBacking(FrontEndShadow(), _menuFontPromptShadow);

            return AsFrontEndEntry(MenuButton(label, onClick, prompt, HorizontalAlignment.Right), label);
        }

        internal Button FrontEndEntry(string text, Action onClick) => FrontEndEntry(text, onClick, out _);

        /// <summary>
        /// A front-end entry: <see cref="MenuButton(string, Action, out Label)"/>'s behaviour in the main menu's own larger type, with its
        /// label against the <b>left</b> edge of the slab (#217). Everything that makes it a menu entry rather
        /// than a button — the shared brushes the focus highlight swaps by identity, the click sound, the
        /// <c>Tag</c> the pad activates through — comes from the same <see cref="MenuClickable(Button, Widget, Action)"/> core, so this
        /// cannot drift away from the entries on every other page.
        /// <para>
        /// Its own method rather than parameters on <see cref="MenuButton(string, Action, out Label)"/>: only the main menu and
        /// Extras are laid out this way, and an alignment argument on the call every other page makes would be a knob nobody
        /// turns. The slab's width is the page's to set, once its column is whole (<see cref="CutToLongestWords"/>, #1397);
        /// <see cref="MENU_BUTTON_WIDTH"/>, which it carries until then, is every other page's and what the result screen's
        /// score plate is pinned to (#179), and must not become "the front end's width".
        /// </para>
        /// </summary>
        internal Button FrontEndEntry(string text, Action onClick, out Label label)
        {
            label = FrontEndWords(text);

            return AsFrontEndEntry(MenuButton(label, onClick), label);
        }

        /// <summary>A front-end entry's words, on their own soft shadow (#1423): its slab is too clear to read them against.</summary>
        private Label FrontEndWords(string text) => EntryWords(new Screens.ShadowedLabel(FrontEndShadow(), _menuFontFrontShadow), text);

        /// <summary>
        /// The shadow under every front-end entry's words (<see cref="Screens.FrontColumn.SHADOW_REACH"/>), at the menu's present
        /// scale: black, its strength the letters' own (<see cref="Screens.SoftShadow"/>). Asked as a page's tree is
        /// built, which a new scale does again.
        /// </summary>
        private Screens.ShadowedLabel.Style FrontEndShadow() => new(FontSystemEffect.Blurry,
            Scaled(Screens.FrontColumn.SHADOW_REACH), Point.Zero, Color.Black);

        /// <summary>
        /// Cuts every slab of a front-end column to one width: what the page's longest words need between the slab's paddings,
        /// and nothing over (#1397, <see cref="Screens.FrontColumn"/>). Called by the page once its last entry is in, so an entry
        /// that stands there only sometimes counts when it does.
        /// </summary>
        /// <param name="column">The page's column; what in it is no button (the quality notice) keeps its own width.</param>
        /// <param name="otherWords">What an entry may come to say while the tree stands (the first entry's Continue), so the
        /// column does not change width when it does.</param>
        internal void CutToLongestWords(VerticalStackPanel column, params string[] otherWords)
        {
            int others = 0;
            foreach (string words in otherWords)
                others = Math.Max(others, Unbounded(new Label { Text = words, Font = _menuFontFrontEntry }));

            List<Button> entries = new();
            foreach (Widget child in column.Widgets)
                if (child is Button entry) entries.Add(entry);

            Screens.FrontColumn.Cut(entries, others, Scaled(Screens.FrontColumn.PADDING_X), EntryNeeds,
                (entry, width) => entry.Width = width);
        }

        /// <summary>What a front-end entry holds, in pixels: its words, and beside them its own key or pad glyph where it has one.</summary>
        private int EntryNeeds(Button entry)
        {
            if (entry.Content is not PromptedContent prompted) return Unbounded(entry.Content);

            //The panel lays the word and the glyph over one another, so its own measure is the wider of the two, not both
            int needs = 0;
            foreach (Widget part in prompted.Widgets)
                needs += Unbounded(part) + (part is PromptGlyph ? Scaled(Screens.FrontColumn.GLYPH_GAP) : 0);
            return needs;
        }

        private static int Unbounded(Widget widget) => widget.Measure(new Point(int.MaxValue / 2, int.MaxValue / 2)).X;

        /// <summary>A worded menu button turned into a front-end entry: the larger type, set flush left, on the front end's own rest.</summary>
        private Button AsFrontEndEntry(Button entry, Label label)
        {
            label.Font = _menuFontFrontEntry;
            label.HorizontalAlignment = HorizontalAlignment.Left;

            //Opened up with the type: MenuButton's padding is cut for the shared body size, and at this one the
            //label sat tight against the slab's edges.
            entry.Padding = ScaledThickness(Screens.FrontColumn.PADDING_X, Screens.FrontColumn.PADDING_Y);

            //Against the column's left edge and not its middle: the quality notice in the same column is wider than the slabs,
            //and would carry every entry to the right the moment it is shown
            entry.HorizontalAlignment = HorizontalAlignment.Left;

            //The front end's entries alone rest at MENU_FRONT_BUTTON, a black slab cut for a bare sky, where every other page's
            //MenuButton keeps the shared grey. Set here so the first frame is right; ApplyNavHighlight then keeps
            //it, reading the brush off the active page (MainMenuPage.EntryRestBrush) rather than assuming grey.
            entry.Background = MENU_FRONT_BUTTON_BRUSH;

            return entry;
        }

        /// <summary>
        /// One menu entry. Myra's default button style is a framed grey tool button, so every brush is stated
        /// here instead: a mid-grey slab with a quarter of the scene through it at rest, which the pointer
        /// <b>lifts</b> rather than tinting — see the palette above for why nothing in this menu carries a hue
        /// and why a control is now the lighter of it and a plate. No border either:
        /// the tone step at the button's edge is enough to read it as a control, and a drawn frame over seven
        /// different backdrops is a shape competing with all of them.
        /// </summary>
        internal Button MenuButton(string text, Action onClick, out Label label)
        {
            label = EntryWords(new Label(), text);

            return MenuButton(label, onClick);
        }

        private Button MenuButton(Label label, Action onClick)
        {
            Button button = MenuClickable(label, onClick);

            button.Width = Scaled(MENU_BUTTON_WIDTH);
            button.Padding = ScaledThickness(43, 18);

            return button;
        }

        /// <summary>A menu entry's words: the shared body type, centred on the slab, on whichever label they are said by.</summary>
        private Label EntryWords(Label label, string text)
        {
            label.Text = text;
            label.Font = _menuFontBody;
            label.TextColor = MENU_TEXT;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;

            return label;
        }

        /// <summary>
        /// A tile-shaped menu entry (#91): <see cref="MenuButton(string, Action, out Label)"/>'s behaviour around the caller's own
        /// content, sized by the caller — the level picker's grid is built out of these. What makes it a menu
        /// entry rather than merely a button is everything <see cref="MenuClickable(Button, Widget, Action)"/> carries: the shared
        /// brushes the focus highlight swaps by identity, the click sound, and the <c>Tag</c> the pad
        /// activates through.
        /// </summary>
        internal Button MenuTile(Widget content, Action onClick, int designWidth, int designHeight)
        {
            Button button = MenuClickable(content, onClick);

            button.Width = Scaled(designWidth);
            button.Height = Scaled(designHeight);
            button.Padding = ScaledThickness(18, 12);

            return button;
        }

        //How far a link's slab stands clear of its words, in design units: enough that a lifted link reads as the menu's own
        //slab round them, and in a line of text (MenuPage.LinkInLine) not so far that it covers the letters of the line over it;
        //a picture's stands clear by more above and below, or its top edge runs along the picture's
        private const int LINK_SLAB_X = 20, LINK_SLAB_Y = 8, LINK_PICTURE_SLAB_Y = 20;

        /// <summary>
        /// A link (#1399, <see cref="Screens.MenuLink"/>): a menu entry that opens <paramref name="link"/>'s address outside the
        /// game. It is a menu entry for the reason every other is (<see cref="MenuClickable(Button, Widget, Action)"/>), so the
        /// press sound, the pad's walk and a finger's drag treat it as one, but it rests on no slab: none of the three brushes,
        /// and the slab that lifts it is its own to draw.
        /// </summary>
        /// <param name="link">What it says and what it opens.</param>
        /// <param name="picture">A picture over the words, one entry with them; null for the words alone.</param>
        /// <param name="pictureGap">Between the picture and the words, in pixels.</param>
        internal Screens.MenuLink MenuLink(Screens.PageLink link, Widget picture, int pictureGap)
        {
            Screens.MenuLink entry = new() { SlabReach = new Point(Scaled(LINK_SLAB_X), Scaled(picture == null ? LINK_SLAB_Y : LINK_PICTURE_SLAB_Y)) };
            Screens.LinkText words = new(entry, _menuFontSmall, link.Shown);
            entry.Words = words;

            Widget content = words;
            if (picture != null)
            {
                VerticalStackPanel both = new()
                {
                    Spacing = pictureGap,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                both.Widgets.Add(picture);
                both.Widgets.Add(words);
                content = both;
            }

            MenuClickable(entry, content, () => OpenAddress(link.Address));
            entry.Background = null;
            entry.OverBackground = null;
            entry.PressedBackground = null;
            entry.Padding = new Thickness(entry.SlabReach.X, entry.SlabReach.Y);

            return entry;
        }

        //"links=log" (#1399): what a link opens is said in the log and not opened. Read once, by the constructor
        private readonly bool _linksLoggedOnly;

        /// <summary>
        /// Opens a page of the web, or a message to an address, in the player's own browser or mail program (#463, #1399): the
        /// one door out of the game, for every link of the menus. The system opens it (<see cref="Platform.AddressOpener"/>), over
        /// the game whether the game is in a window or fills the screen, since fullscreen is a borderless window; the game goes
        /// on behind it. With no program for it the system answers in its own way, by refusing or by its own offer to find one: the
        /// game goes on either way, and the link's own words are the address. A line of the run's log says whether it was taken.
        /// </summary>
        internal void OpenAddress(string address)
        {
            if (_linksLoggedOnly) Console.WriteLine($"[link] Testing: {address} pressed, not opened (links=log)");
            else if (Platform.AddressOpener.TryOpen(address, out string problem)) Console.WriteLine($"[link] opened {address}");
            else Console.WriteLine($"[link] nothing here opens {address}: {problem}");
        }

        private Button MenuClickable(Widget content, Action onClick) => MenuClickable(new Button(), content, onClick);

        /// <summary>
        /// The behaviour every clickable menu entry shares, whatever its shape: the palette's brushes, the
        /// cleared border, and one press wrapper for every input device.
        /// </summary>
        private Button MenuClickable(Button button, Widget content, Action onClick)
        {
            button.Content = content;
            button.HorizontalAlignment = HorizontalAlignment.Center;

            //Shared rather than one brush per button: a brush is a paint recipe with no state of its own,
            //and the focus highlight swaps between these two by identity (see ApplyNavHighlight)
            button.Background = MENU_BUTTON_BRUSH;
            button.OverBackground = MENU_BUTTON_OVER_BRUSH;
            button.PressedBackground = MENU_BUTTON_PRESSED_BRUSH;

            //Myra's stylesheet gives a button a border of its own, so it has to be explicitly cleared
            button.Border = null;
            button.BorderThickness = new Thickness(0);

            //One wrapper for every input device (#46): the mouse reaches it through Myra's Click, the pad and
            //the arrow keys through the Tag that ActivateNavEntry invokes — so the press sounds once wherever
            //it came from, and an entry added later cannot forget its click.
            Action pressed = () =>
            {
                _audioDirector.Sfx.PlayUiClick();
                onClick();
            };

            //Not after a finger dragged a list (#1052): the press the drag began on was a hold of the list, not a choice
            button.Click += (_, _) =>
            {
                if (!MenuScrollViewer.SwallowsClick) pressed();
            };

            //The pad and the arrow keys find their entries by walking the widget tree, which has no way back
            //to this delegate — so it rides on the widget itself. See ActivateNavEntry.
            button.Tag = pressed;

            return button;
        }

        #endregion

        /// <summary>
        /// The menu's shared frame, run by the <b>active</b> page from its <see cref="MenuPage.Update"/>: the
        /// pointer, the keys the menu does not carry as buttons — Escape, and the two display toggles that are
        /// useful from anywhere — and the pad navigation. Myra consumes the mouse and the keyboard itself (in
        /// <c>Desktop.Render</c>, at the end of <see cref="Draw"/>), so this owes it nothing else.
        /// <para>
        /// The keyboard snapshot is stored into the very same <see cref="_previousKeyboard"/> the play loop
        /// uses, which is what makes the two hand over cleanly: the Escape that paused the game is still down
        /// on the first menu frame and is correctly not seen as a second press, and the Escape that resumed it
        /// is likewise not seen again by the play loop.
        /// </para>
        /// </summary>
        internal void UpdateMenuChrome(GameTime gameTime)
        {
            //The cursor is the pointer here, not the aim; nothing recentres it while a menu is up
            IsMouseVisible = true;

            if (!IsActive) return;

            float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;

            StepKonamiJingle(elapsed);

            KeyboardState keyboard = Keyboard.GetState();
            GamePadState pad = GamePad.GetState(PlayerIndex.One);

            //Testing only: scripted pad presses, written into the state itself so the menu reads them as a real pad's
            //(ScriptedPlay's padpress=, #818)
            if (ScriptedPlay.Current is ScriptedPlay padScript) pad = padScript.WithPadPresses(WallClock, pad);

            //One mouse snapshot for the navigation's wake test and the wheel below (#400 found them polling it
            //twice a frame, BestPractices.md #5)
            MouseState mouse = Mouse.GetState();

            //Before anything acts on them, so a press that changes the page is drawn with the hand that made it (#799)
            NotePromptHand(keyboard, pad, mouse);

            //A phone types through the system's own text dialog (#1052)
            StepPhoneTyping();

            //A page standing aside for a takeover (#861) is handed no menu input at all: a skip key goes to it, the
            //display keys still work, and the snapshots advance so nothing held through it fires when it comes back
            bool clicked = mouse.LeftButton == ButtonState.Pressed && !_menuMouseWasDown;
            _menuMouseWasDown = mouse.LeftButton == ButtonState.Pressed;

            //A finger landing (#1067): a phone has no mouse and no keys, and MonoGame reports touches only through TouchPanel.
            //Read by the count, not a touch's Pressed state, which an earlier read this frame has already aged to Moved
            bool fingerDown = Microsoft.Xna.Framework.Input.Touch.TouchPanel.GetState().Count > 0;
            bool tapped = fingerDown && !_menuTouchWasDown;
            _menuTouchWasDown = fingerDown;
            if (_screens.Active is MenuPage { StandsAside: true } aside)
            {
                if (EdgeInputAllowed)
                {
                    if (IsKeyEdge(keyboard, Keys.Space) || IsKeyEdge(keyboard, Keys.Enter) || IsKeyEdge(keyboard, Keys.Escape)
                        || IsPadEdge(pad, Buttons.A) || IsPadEdge(pad, Buttons.B)
                        || (pad.Triggers.Right > NAV_TRIGGER_PULL && _previousPad.Triggers.Right <= NAV_TRIGGER_PULL)
                        || (clicked && IsInsideViewport(mouse)) || tapped)
                        aside.SkipPressed();

                    if (IsKeyEdge(keyboard, Keys.F10)) ToggleFpsOverlay();
                    if (IsKeyEdge(keyboard, Keys.F11)) ToggleFullscreen();
                    if (IsKeyEdge(keyboard, Keys.F12)) RequestScreenshot();
                }

                _previousScrollWheelValue = mouse.ScrollWheelValue;
                _previousKeyboard = keyboard;
                _previousPad = pad;
                return;
            }

            //Whether Escape went back this frame - see the walk below, which then sits the frame out
            bool backedOut = false;

            //A page typing into itself has the keyboard (#548): no key of the menu's own is read, only the pad's A
            //and B are handed over, and the snapshots below still advance so nothing fires on the way out. On Android the
            //system's back gesture (the pad's Back, #1052) is B here as on every other page, so the note, which keeps the
            //keyboard after its text dialog's Cancel (#1182), is left on it with its draft kept. Not while the dialog is up:
            //the gesture there is the dialog's own cancel
            if (_screens.Active is MenuPage { CapturesKeyboard: true } typing)
            {
                if (EdgeInputAllowed)
                {
                    bool keep = pad.IsButtonDown(Buttons.A) && !_previousPad.IsButtonDown(Buttons.A);
                    bool drop = (pad.IsButtonDown(Buttons.B) && !_previousPad.IsButtonDown(Buttons.B))
                        || (OperatingSystem.IsAndroid() && IsPadEdge(pad, Buttons.Back)
                            && !Microsoft.Xna.Framework.Input.KeyboardInput.IsVisible);

                    //The same two words as everywhere else in the menus (#800)
                    if (keep) _audioDirector.Rumble.UiAccept();
                    else if (drop) _audioDirector.Rumble.UiBack();

                    if (keep || drop) typing.TypingButtons(keep, drop);
                }
            }
            else if (EdgeInputAllowed)
            {
                //Escape backs out one level; MenuBack owns which screens have a back at all
                if (IsKeyEdge(keyboard, Keys.Escape)) backedOut = MenuBack();

                //The same three display keys the game has, because a player who wants windowed mode, no FPS
                //line or a picture of the title card wants them before pressing Play as much as after.
                //F10/F11/F12 = overlay, fullscreen, shot; F12 took the shot and moved the overlay down (#191).
                if (IsKeyEdge(keyboard, Keys.F10)) ToggleFpsOverlay();
                if (IsKeyEdge(keyboard, Keys.F11)) ToggleFullscreen();
                if (IsKeyEdge(keyboard, Keys.F12)) RequestScreenshot();
            }

            //After the keys above and before the snapshots below, which are what its own edge tests are read against.
            //Not on a frame Escape went back on: the stack takes a pop on its next update, so the page that was left is
            //still the active one here, and a B or (on the pause) a Start in the same frame went back a second time -
            //the pause and the game under it both popped, leaving the backdrop with no page (#799's review). Not while
            //a page is typing either: its arrows, Enter and Space are text, and a walking cursor would take them (#548).
            if (!backedOut && _screens.Active is not MenuPage { CapturesKeyboard: true })
                UpdateMenuNavigation(elapsed, keyboard, pad, mouse, EdgeInputAllowed);

            //The wheel, the one mouse input nothing here read before #517. ScrollWheelValue is cumulative
            //over the process's whole life, so the edge is this minus a frame ago - exactly IsKeyEdge's shape,
            //not the pad's, since there is only one wheel and no "which one" to ask. Handed to whichever page
            //is actually on top: a page under another (the pause under settings) must not also turn a chapter
            //behind it.
            int scrollDelta = mouse.ScrollWheelValue - _previousScrollWheelValue;
            _previousScrollWheelValue = mouse.ScrollWheelValue;

            if (EdgeInputAllowed && scrollDelta != 0 && _screens.Active is MenuPage activePage)
                activePage.OnScrollWheel(scrollDelta);

            //The right stick and Page Up/Down, for a page that scrolls text (#606). The stick is continuous and
            //read past its dead zone; the keys are edges, one page a press. Not while a page is typing.
            if (_screens.Active is MenuPage { CapturesKeyboard: false } scrolling)
            {
                float stick = pad.ThumbSticks.Right.Y;
                if (Math.Abs(stick) < NAV_STICK_DEADZONE) stick = 0f;

                int pageSteps = !EdgeInputAllowed ? 0
                    : (IsKeyEdge(keyboard, Keys.PageDown) ? 1 : 0) - (IsKeyEdge(keyboard, Keys.PageUp) ? 1 : 0);

                if (stick != 0f || pageSteps != 0) scrolling.OnScrollAxis(stick, pageSteps, elapsed);
            }

            _previousKeyboard = keyboard;
            _previousPad = pad;
        }
    }
}
