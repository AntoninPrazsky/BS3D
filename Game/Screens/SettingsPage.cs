using BS3D.Online;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using FontStashSharp.RichText;
using HorizontalAlignment = Myra.Graphics2D.UI.HorizontalAlignment;
using Label = Myra.Graphics2D.UI.Label;

namespace BS3D.Screens
{
    /// <summary>
    /// The settings. Every value is a button that cycles it rather than a slider or a drop-down: one widget
    /// kind, one click, and nothing that can be left half-dragged — and each change takes effect where it is
    /// made, so what the scene behind the panel looks like <i>is</i> the preview.
    /// <para>
    /// <b>Pages by category since #686, ONLINE first and open whenever the page is.</b> The rows stood in one
    /// column, then two (#138, when thirteen ran Back off the bottom: every size here is a 2160p design figure
    /// scaled by the viewport's <i>height</i>, so a page that overruns the design height overruns it at every
    /// resolution alike), then three (#548, when the right one had run off again). The third column is where the
    /// online rows went — top right, read last, third in the pad's walk, a dim heading like every other over rows
    /// that looked like every display toggle — and the owner, opting in for the first online test, did not find
    /// them. The answer was not a fourth column: the rows a player comes to change are a handful at a time, and
    /// twenty-six on one plate made every one of them a search. So a tab row now picks one category's page —
    /// ONLINE · SCREEN · PICTURE · AUDIO · CONTROLS · GAME — and the page under it is one column again. DISPLAY was one
    /// page until #869, and its twelve rows were the whole vertical budget (Back stood 24 px clear at 1600×900): it is two
    /// along the seam the owner's UI review drew, how big and how fast the game draws (SCREEN) and how the picture looks
    /// (PICTURE), six rows each. Two tabs rather than two columns, because left and right already turn the tabs and a
    /// grid would have needed them for its columns.
    /// </para>
    /// <para>
    /// <b>The tabs are not in the pad's walk.</b> The walk is one line down the page, and five tabs ahead of the
    /// first row would be five presses before anything could be changed. They are turned sideways instead — the
    /// arrows, the D-pad or the left stick (<see cref="PageSideways"/>), the pad's shoulder buttons (the host reads
    /// them as the same axis), the mouse wheel over the tab row — and clicked. That they are buttons for the mouse
    /// and not entries for the pad is the host's rule: a button with no action on its <c>Tag</c> is not walked.
    /// </para>
    /// <para>
    /// <b>Every page stands in the same frame</b>: the page area is as tall as the tallest page and, on a monitor, every page as wide as the tab row, its caption column filling what the value buttons leave (#770; on the phone layout the caption column and the values beside the rail, <see cref="BuildRailTree"/>), so a
    /// tab changes what the rows say and not where they, the plate's edge or Back stand. Still no scroller (<see cref="MenuPage.MenuScroll"/>):
    /// the pad can reach a row inside one since #245, but a page that fits needs none, and every page here fits.
    /// </para>
    /// <para>
    /// <b>Within a page the order the rows were added is the order the pad steps through them</b>, since
    /// <c>CollectNavEntries</c> follows the order widgets were added rather than where they landed — then Back.
    /// The destructive rows are each the last of their page: "Remove scores" on ONLINE, the campaign pair on GAME.
    /// </para>
    /// <para>
    /// <b>The nickname is the one value that is typed rather than cycled</b> (#548), and it is still a button:
    /// activating it puts the page into typing, where the row shows what is being typed and the keyboard is the
    /// page's (<see cref="CapturesKeyboard"/>) — so a Space, an arrow or a letter types rather than walking the
    /// cursor. Enter or the pad's A keeps it, Escape or B drops it, and since #687 moving on — another row, or off
    /// the page — keeps it too when it is a name, because the owner typed one, did not know Enter was wanted and
    /// lost it. While typing, the value reads as a field (the draft from the left, a blinking caret) and the line
    /// under the rows leads with the keys in the bright face. A pad cannot type, and that line says so ("typed on
    /// the keyboard") rather than leaving a pad player to discover it.
    /// </para>
    /// </summary>
    internal sealed class SettingsPage : MenuPage
    {
        //The value column's least width. One column again since #686, so back to the 560 the single column had before
        //#138 split it (420 was what a third column on a 4:3 viewport left) — no value is long ("Unlimited" is the
        //widest), and a nickname too long for it drops to the small face (see ShowNickname). Since #833 the column is
        //half the page less the spacing, which at every size here is wider than this (BuildTree).
        private const int VALUE_WIDTH = 560;

        private const int COLUMN_SPACING = 58;

        //Between two rows: 20 again since #869 split DISPLAY's twelve rows over two tabs of six. It was cut to 12 while
        //those twelve stood on one page (#801), the tallest there has been, which left the plate about 16 px clear of a
        //1600x900 client's top and bottom; no page here has more than six rows now. Every size here is a design figure
        //scaled by height, so that is the margin at every resolution.
        private const int ROW_SPACING = 20;

        //The value buttons' own padding: the menu button's own 43 across and 18 above and below. 18 again since #869, for
        //the reason ROW_SPACING is: the 12 it was cut to (#808) paid for a twelfth row on one page.
        private const int ROW_PADDING_X = 43, ROW_PADDING_Y = 18;

        //Above Back, under the page area
        private const int PAGE_GAP = 24;

        //Above a heading inside a page, so "CAMPAIGN" separates from the rows above it rather than reading as one
        //more of them.
        private const int GROUP_HEADING_GAP = 40;

        //The phone layout (#1151), in design units: between two rows, each a touch target tall (PHONE_TARGET), a gap that
        //still parts two slabs and lets six rows and the heading fit the phone's height at the menus' size; the value
        //column's width on ONLINE and GAME, whose values are a box, a name or a word (the other tabs' holds the widest
        //value and a cycling row's − and +, BuildRailTree); and the gap between the rows and what stands beside them
        //(ONLINE's note, GAME's campaign pair)
        private const int PHONE_ROW_SPACING = 6;
        private const int PHONE_VALUE_WIDTH = 480;
        private const int PHONE_SIDE_GAP = 80;

        //Between a cycling row's − or + and its value, in design units (#1151)
        private const int STEP_GAP = 8;


        //The tab row (#686), in the section face the group headings were set in, since a tab is what those headings
        //became. Every tab is cut to the widest name's width so the row reads as one bar of equal parts.
        private const int TAB_ONLINE = 0, TAB_SCREEN = 1, TAB_PICTURE = 2, TAB_AUDIO = 3, TAB_CONTROLS = 4, TAB_GAME = 5;
        private static readonly string[] TAB_NAMES = { "ONLINE", "SCREEN", "PICTURE", "AUDIO", "CONTROLS", "GAME" };

        private Label _resolutionValue, _qualityValue, _exposureValue, _skyValue, _fpsLimitValue;
        private Label _volumeValue, _effectsValue, _musicValue, _ambienceValue, _rumbleValue, _sensitivityValue, _aimSensitivityValue;
        private Label _progressValue;

        //The rows with two states, On and Off, as checkboxes (#816)
        private CheckRow _keyboardLightsCheck;

        //Precise aim's mode (#1054): Toggle or Hold
        private Label _preciseModeValue;

        //The touch screen's two rows (#1051), built only where there is a touch screen: null everywhere else
        private Label _touchSensitivityValue;
        private CheckRow _touchSidesCheck;
        private CheckRow _fullscreenCheck, _adaptiveQualityCheck, _sceneryCheck, _fpsCheck, _aberrationCheck, _grainCheck, _motionBlurCheck, _tenBitCheck;
        private CheckRow _tutorialCheck, _introLogoCheck, _dropCinematicCheck, _unlockAllCheck;

        //Online scores (#1034): a box since the owner asked for one, its third state the reason beside it (ShowCallToAction)
        private CheckRow _onlineCheck;

        /// <summary>
        /// A two-state row's checkbox (#816): its tick, and the dim word beside the box when the tier or the build holds
        /// the row where it is, whatever it is set to ("(tier)", "(locked)"), the box dimmed with it. The tick says what the
        /// word "On" said, so a row the tier holds off is unticked with its reason, as it read "Off (tier)" - and a row the
        /// build holds ON is ticked and dimmed with its reason the same way (#832: Auto quality "On (resolution)" on the
        /// Pi, where the probe is running and resolution is what it may lower).
        /// </summary>
        private sealed record CheckRow(CheckGlyph Glyph, Label Note)
        {
            /// <summary>
            /// A row whose state the game words itself (#808's <c>AdaptiveQualityLabel</c>, <c>SceneryLabel</c>): "On"
            /// ticks the box, "Off" leaves it empty, and "On (why)" or "Off (why)" does the same dimmed with the reason
            /// beside it, so the reasons stay written in one place.
            /// </summary>
            public void Show(string label)
            {
                int reason = label.IndexOf(" (", StringComparison.Ordinal);
                string state = reason < 0 ? label : label[..reason];
                string heldBy = reason >= 0 && label.EndsWith(')') ? label[(reason + 2)..^1] : null;

                Show(state == "On", heldBy);
            }

            public void Show(bool on, string heldBy = null)
            {
                Glyph.Checked = on;
                Glyph.Tint = heldBy == null ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM;
                Note.Text = heldBy == null ? string.Empty : $"({heldBy})";
                Note.Visible = heldBy != null;
            }

            /// <summary>
            /// The Online row (#1034), the one box that is a call to action (#687): off, it is empty and red, never dimmed
            /// as a held row is, because ticking it is what the page is asking for; on with nowhere to send, it is ticked
            /// with <paramref name="problem"/> beside it in the same red. Written here so the reason has the one place
            /// a held row's has.
            /// </summary>
            public void ShowCallToAction(bool on, string problem)
            {
                Glyph.Checked = on;
                Glyph.Tint = on ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_ALERT;
                Note.Text = problem == null ? string.Empty : $"({problem})";
                Note.TextColor = BS3DGame.MENU_TEXT_ALERT;
                Note.Visible = problem != null;
            }
        }
        private Label _nicknameValue, _removeValue, _onlineNote;

        //Under the online rows (#1034): the place the note stands in, as tall as the tallest thing it can say, and the two
        //things it shows - the privacy list, or a line of prose while that is more use (OnlineNote)
        private Panel _noteArea;
        private Grid _privacyList;

        //The privacy list has been shown or hidden since the last frame, and its link with it (#1399, Refresh)
        private bool _entriesChanged;

        //What the note was last set to say, before its lines were chosen (Refresh)
        private string _noteSource;

        //The tab row's width in pixels, which every page is cut to (#770); set by BuildTabRow
        private int _tabRowWidth;

        //The reset row asks twice. One click on a row that erases every star is an accident waiting beside
        //ten rows that are safe to click freely — so the first click only arms it and shows "Sure?", the
        //second wipes, and opening the page anew (Enter) stands it down again.
        private bool _resetArmed;

        //"Remove scores" asks twice for the reset row's reason, and it is worse than a reset: it cannot be undone
        //at all, because the server forgets the player and the id is never reused.
        private bool _removeArmed;

        //Typing a nickname (#548): whether the page has the keyboard, and whether the edit began from the Online row
        //(so keeping a name also turns the boards on). The draft, the caret that blinks after it (#687) and what was
        //wrong with the last attempt to keep it are the entry's, shared with the first-launch plate (#763).
        private bool _typing;
        private bool _turnOnAfterName;
        private readonly NicknameEntry _entry = new();

        //Every row's own button, in build order (#517) — cleared and refilled by AddRow each time BuildTree
        //runs, since a resize rebuilds the whole tree and a stale reference here would still answer
        //IsMouseInside for a button no longer on screen. Kept apart from Game's own _navEntries: that list
        //also carries the Back button, which is not a value to cycle and must not answer to the wheel.
        private readonly List<Button> _rows = new();

        /// <summary>The value column's width at the last build (#833): what a row's button is sized to, and what a nickname has to fit.</summary>
        private int _valueWidth;

        //The tabs, their labels and the pages they pick (#686), rebuilt with the tree; which page is up, and a pick
        //waiting for Update to put it up (-1 for none — see SelectTab).
        //The tab row (MenuPage.TabRow, shared with Help since #857), built with the tree
        private TabRow _tabRow;
        private readonly Grid[] _pages = new Grid[TAB_NAMES.Length];
        private readonly List<Label> _captions = new();
        private int _tab = TAB_ONLINE;
        private int _pendingTab = -1;

        //What the page area shows for each tab (#1151): the tab's grid, or on the phone layout the grid with what stands
        //beside it (ONLINE's note, GAME's campaign pair)
        private readonly Widget[] _shown = new Widget[TAB_NAMES.Length];

        //The tab each of _rows stands on, and the tab being built while AddValue runs (#1151): a row's value may stand in a
        //cell with its − and +, so the wheel cannot ask the tab's grid whether it holds the row
        private readonly List<int> _rowTabs = new();
        private int _buildingTab;

        //The layout the tree was built for (#1151): the phone's rail, rows a touch target tall and the note beside them, or
        //a monitor's row of tabs over the rows and the note under them
        private bool _phone;

        //GAME's campaign pair on the phone layout (#1151): a grid of its own beside the switches, where the six rows and the
        //heading under one another did not fit the phone's height at a touch target a row
        private Grid _campaign;

        /// <summary>
        /// A cycling row's − and + (#1151; on every input since #1189): the two ends' buttons and glyphs, and what they ask and
        /// do. A press on the row itself walks the row's ladder one way and wraps; the ends and the wheel step it either way
        /// and hold at its ends, dimmed there.
        /// </summary>
        private sealed record Stepper(Func<int, bool> CanStep, Action<int> Step)
        {
            public Button Less, More, Value;
            public MediaGlyph LessGlyph, MoreGlyph;
            public HorizontalStackPanel Cell;

            public void Show()
            {
                bool less = CanStep(-1), more = CanStep(1);
                Less.Enabled = less;
                More.Enabled = more;
                LessGlyph.Tint = less ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM;
                MoreGlyph.Tint = more ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM;
            }
        }

        private readonly List<Stepper> _steppers = new();

        //Back, and the entry the pad's cursor stands on - so a tab turned with the cursor on Back leaves it there
        private Button _back;
        private Button _focused;

        public SettingsPage(BS3DGame game) : base(game) { }

        public override void Enter()
        {
            //ONLINE whenever the page opens (#686): the boards are the rows a player has a reason to come back to,
            //and the ones the owner could not find
            _tab = TAB_ONLINE;
            _pendingTab = -1;
            _resetArmed = false;
            _removeArmed = false;
            _typing = false;
            _turnOnAfterName = false;
            _entry.Begin(null);
            Game.Online.ForgetRemovalOutcome();
        }

        public override void Leave()
        {
            //A page that is not on top must not keep the keyboard - and a name typed and not yet confirmed is kept
            //when it is one (#687): leaving the page is not Escape
            KeepOrDropTyping();
            _typing = false;
            base.Leave();
        }

        /// <summary>
        /// A tab asked for since the last frame (#686, see <see cref="SelectTab"/>), and the caret's blink while typing
        /// (#687) - a label's text written twice a second, never per frame.
        /// </summary>
        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (_pendingTab >= 0)
            {
                int tab = _pendingTab;
                _pendingTab = -1;
                ShowTab(tab);
            }

            if (_entriesChanged)
            {
                _entriesChanged = false;
                if (IsActive && IsBuilt) Game.RefreshNavEntries(_focused);
            }

            if (!_typing || _nicknameValue == null) return;

            if (_entry.Tick((float)gameTime.ElapsedGameTime.TotalSeconds)) ShowNickname();
        }

        internal override bool CapturesKeyboard => _typing;

        /// <summary>
        /// Whether the AUDIO tab is up: over a pause, the one place the level's theme and the scene's bed are heard, for its
        /// rows to be set against (#1281, <c>BS3DGame.PauseMusicWanted</c>).
        /// </summary>
        internal bool ShowsAudio => _tab == TAB_AUDIO;

        protected override Widget BuildTree()
        {
            //Rebuilt below by every AddRow call this tree's build makes — cleared first so a resize does not
            //leave a stale button from the tree just thrown away still answering the wheel.
            _rows.Clear();
            _rowTabs.Clear();
            _captions.Clear();
            _steppers.Clear();
            _campaign = null;
            _phone = PhoneLayout;

            //Back is the rail's foot on the phone layout (#1151), so the rail is built with it
            _back = BackButton();
            if (_phone) _tabRow = new TabRow(this, TAB_NAMES, SelectTab, railFoot: _back);

            BuildPages();

            if (_phone) return BuildRailTree();

            VerticalStackPanel column = MenuColumn();
            column.Widgets.Add(ScreenHeading("SETTINGS"));
            column.Widgets.Add(BuildTabRow());

            //Two columns of one width, the seam between them on the page's centre line (#833, the owner's call): every
            //caption ends at the seam, right-aligned, and every value starts from it, left-aligned in a button as wide as
            //the column - so the eye reads one line down the middle with the names on its left and the values on its
            //right, the same line on every tab. The page stays as wide as the tab row (#770), so the rows still read as
            //one block with the tabs; #770 had the captions start under the row's left edge and the values centred in a
            //560 button, two ragged edges with a gap of a different width in every row. A column is never narrower than
            //the widest caption or the value button's design width, though at these figures the tab row is the wider at
            //every size. The note under the online rows is as wide as the page.
            int captionWidth = 0;
            foreach (Label caption in _captions)
                captionWidth = Math.Max(captionWidth, (int)MathF.Ceiling(FontBody.MeasureString(caption.Text).X));

            int columnWidth = Math.Max(captionWidth, Scaled(VALUE_WIDTH));
            int pageWidth = Math.Max(_tabRowWidth, 2 * columnWidth + Scaled(COLUMN_SPACING));
            columnWidth = (pageWidth - Scaled(COLUMN_SPACING)) / 2;
            pageWidth = 2 * columnWidth + Scaled(COLUMN_SPACING);
            _valueWidth = columnWidth;

            foreach (Grid page in _pages)
            {
                page.ColumnsProportions[0] = new Proportion(ProportionType.Pixels, columnWidth);
                page.ColumnsProportions[1] = new Proportion(ProportionType.Pixels, columnWidth);
                page.Width = pageWidth;
            }

            SizeValues(columnWidth);

            SizeOnlineNote(pageWidth);

            column.Widgets.Add(PageArea());

            _back.Margin = ScaledThickness(0, PAGE_GAP, 0, 0);
            column.Widgets.Add(_back);

            return ScreenRoot(Plate(column, prose: true));
        }

        /// <summary>Every tab's grid, each knowing which tab it is while its rows are added (<see cref="AddValue"/>).</summary>
        private void BuildPages()
        {
            _buildingTab = TAB_ONLINE; _pages[TAB_ONLINE] = BuildOnlinePage();
            _buildingTab = TAB_SCREEN; _pages[TAB_SCREEN] = BuildScreenPage();
            _buildingTab = TAB_PICTURE; _pages[TAB_PICTURE] = BuildPicturePage();
            _buildingTab = TAB_AUDIO; _pages[TAB_AUDIO] = BuildAudioPage();
            _buildingTab = TAB_CONTROLS; _pages[TAB_CONTROLS] = BuildControlsPage();
            _buildingTab = TAB_GAME; _pages[TAB_GAME] = BuildGamePage();

            for (int t = 0; t < _pages.Length; t++)
                _shown[t] = _pages[t];
        }

        /// <summary>
        /// Every page in one place, only the chosen one shown (Refresh) - and the place as tall as the tallest page,
        /// measured with every page laid out, so Back stands still as the tabs turn. Myra lays out only what is
        /// visible, so without the fixed height the plate would shrink round a short page and Back would jump.
        /// ⚠ No margin on it: Myra counts a widget's Margin INSIDE an explicit Height, so the gap under the page area
        /// came out of the tallest page's own rows and cut the then DISPLAY's last one short by exactly the gap (photographed
        /// at two gaps, short by each). The gap is Back's, above it.
        /// </summary>
        private Panel PageArea()
        {
            Panel pageArea = new()
            {
                HorizontalAlignment = _phone ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            };

            Point pageSize = Point.Zero;
            foreach (Widget page in _shown)
            {
                page.HorizontalAlignment = _phone ? HorizontalAlignment.Left : page.HorizontalAlignment;
                Point size = page.Measure(new Point(int.MaxValue / 2, int.MaxValue / 2));
                pageSize = new Point(Math.Max(pageSize.X, size.X), Math.Max(pageSize.Y, size.Y));
                pageArea.Widgets.Add(page);
            }

            pageArea.Width = pageSize.X;
            pageArea.Height = pageSize.Y;

            return pageArea;
        }

        /// <summary>
        /// Every value button cut to the value column's width (#833), and on a row with − and + (#1151) the cell cut to it,
        /// its value button what the two ends leave.
        /// </summary>
        private void SizeValues(int columnWidth)
        {
            _valueWidth = columnWidth;

            foreach (Button row in _rows)
                row.Width = columnWidth;

            foreach (Stepper stepper in _steppers)
            {
                int end = stepper.Less.Width.GetValueOrDefault();
                stepper.Value.Width = columnWidth - 2 * (end + stepper.Cell.Spacing);
            }
        }

        /// <summary>
        /// The phone layout (#1151): the tabs down a rail at the plate's left with Back at its foot, and beside it the heading
        /// and the rows, each a touch target tall (<see cref="MenuPage.PHONE_TARGET"/>), the reading across the width rather
        /// than scrolled. ONLINE's note stands beside its heading and rows rather than under them, unscrolled, and GAME's
        /// campaign pair beside its switches. The captions end at one seam on every
        /// tab and the values start from it (#833), as on a monitor; on the tabs with nothing beside their rows the values
        /// reach across the width, with a cycling row's − and + at their ends.
        /// </summary>
        private Widget BuildRailTree()
        {
            int captionWidth = 0;
            foreach (Label caption in _captions)
                captionWidth = Math.Max(captionWidth, (int)MathF.Ceiling(FontBody.MeasureString(caption.Text).X));

            //Two value widths and one seam: ONLINE's and GAME's values are a box, a name or a word, and their tabs fill the width
            //with what stands beside the rows (the note, the campaign pair); the other tabs' values reach across the width
            //that leaves, at least the widest value there is (the Resolution row's display size, native) between a cycling
            //row's − and +. ONLINE's narrow column is what leaves its note the width it needs
            int spacing = Scaled(COLUMN_SPACING);
            int plain = Scaled(PHONE_VALUE_WIDTH);
            int ends = _steppers.Count > 0 ? 2 * (RowHeight + Scaled(STEP_GAP)) : 0;
            int widest = (int)MathF.Ceiling(FontBody.MeasureString(WIDEST_VALUE).X) + 2 * Scaled(ROW_PADDING_X);
            int wide = Math.Max(Math.Max(plain, widest + ends), RailContentWidth(_tabRow) - captionWidth - spacing);

            int[] valueWidths = new int[TAB_NAMES.Length];
            for (int t = 0; t < _pages.Length; t++)
            {
                valueWidths[t] = t is TAB_ONLINE or TAB_GAME ? plain : wide;
                _pages[t].ColumnsProportions[0] = new Proportion(ProportionType.Pixels, captionWidth);
                _pages[t].ColumnsProportions[1] = new Proportion(ProportionType.Pixels, valueWidths[t]);
                _pages[t].Width = captionWidth + spacing + valueWidths[t];
            }

            _valueWidth = plain;
            for (int i = 0; i < _rows.Count; i++)
                _rows[i].Width = valueWidths[_rowTabs[i]];

            foreach (Stepper stepper in _steppers)
                stepper.Value.Width = wide - ends;

            //GAME's campaign pair beside its switches, on the same seam and in a column of the same width
            int plainRows = captionWidth + spacing + plain;
            int sideGap = Scaled(PHONE_SIDE_GAP);
            if (_campaign != null)
            {
                _campaign.ColumnsProportions[0] = new Proportion(ProportionType.Pixels, captionWidth);
                _campaign.ColumnsProportions[1] = new Proportion(ProportionType.Pixels, plain);
                _campaign.Width = plainRows;

                HorizontalStackPanel pair = new() { Spacing = sideGap, VerticalAlignment = VerticalAlignment.Top };
                _pages[TAB_GAME].VerticalAlignment = VerticalAlignment.Top;
                pair.Widgets.Add(_pages[TAB_GAME]);
                pair.Widgets.Add(_campaign);
                _shown[TAB_GAME] = pair;
            }

            Panel pageArea = PageArea();

            //The heading centred on the seam the rows read down, where the eye starts
            Label heading = ScreenHeading("SETTINGS");
            heading.HorizontalAlignment = HorizontalAlignment.Left;
            heading.Width = 2 * captionWidth + spacing;
            heading.TextAlign = TextHorizontalAlignment.Center;

            VerticalStackPanel main = new()
            {
                Spacing = 0,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            };
            main.Widgets.Add(heading);
            main.Widgets.Add(pageArea);
            Point mainSize = main.Measure(new Point(int.MaxValue / 2, int.MaxValue / 2));

            //ONLINE's note beside its rows and the heading, from the top of the page: the whole height and what the rail and
            //ONLINE's rows leave of the width, where under the rows it was a four-line scroller. It overlaps the page area's
            //empty right on ONLINE and is hidden on every other tab (ShowTabState), so the content keeps one size
            int noteLeft = plainRows + sideGap;
            int noteWidth = Math.Max(Scaled(PHONE_VALUE_WIDTH), RailContentWidth(_tabRow) - noteLeft);
            SizeOnlineNote(noteWidth);

            //Placed by a slot's margin rather than its own: Myra counts a margin inside an explicit size, and the note's is
            Panel noteSlot = new()
            {
                Margin = new Thickness(noteLeft, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            };
            noteSlot.Widgets.Add(_noteArea);

            Panel content = new()
            {
                Width = Math.Max(mainSize.X, noteLeft + noteWidth),
                Height = Math.Max(mainSize.Y, _noteArea.Height.GetValueOrDefault()),
            };
            content.Widgets.Add(main);
            content.Widgets.Add(noteSlot);

            return RailPage(_tabRow, content);
        }

        //The widest value a row shows (#1151): the Resolution row at the display's own size, measured as the face sets it
        private const string WIDEST_VALUE = "0000 x 0000 (native)";

        /// <summary>
        /// The tab row (#686): the shared <see cref="MenuPage.TabRow"/>, one button per page, all cut to the widest name's
        /// width, the shoulders' and the arrow keys' prompts at its ends, nothing on the buttons' <c>Tag</c> so the host's
        /// walk stays off them (see the class remarks).
        /// </summary>
        private Widget BuildTabRow()
        {
            _tabRow = new TabRow(this, TAB_NAMES, SelectTab);
            _tabRowWidth = _tabRow.Width;

            return _tabRow.Root;
        }

        /// <summary>
        /// Asks for a tab - a click, the sideways axis, the wheel. Put up by <see cref="Update"/> rather than here,
        /// because a click arrives from inside Myra's own processing of the tree whose pages it would be swapping.
        /// </summary>
        private void SelectTab(int tab) => _pendingTab = tab;

        /// <summary>
        /// Puts a page up (#686). A name being typed is kept or dropped first, as moving to another row would, and
        /// the two armed rows stand down: a "Sure?" left behind on a page the player turned away from would still
        /// be waiting for them on the way back. The pad's cursor stays on Back if it was there, and otherwise goes
        /// to the new page's first row.
        /// </summary>
        private void ShowTab(int tab)
        {
            if (tab == _tab || tab < 0 || tab >= TAB_NAMES.Length) return;

            KeepOrDropTyping();
            _resetArmed = false;
            _removeArmed = false;
            _tab = tab;

            Refresh();

            if (IsActive && IsBuilt) Game.RefreshNavEntries(_focused == _back ? _back : null);
        }

        /// <summary>Left or right on the arrows, the D-pad, the left stick or the pad's shoulders turns the tab, wrapping round (#686).</summary>
        internal override bool PageSideways(int direction)
        {
            if (_typing) return false;

            SelectTab((_tab + direction + TAB_NAMES.Length) % TAB_NAMES.Length);
            return true;
        }

        /// <summary>Where the pad's cursor stands, so a tab turn can leave it on Back (see <see cref="ShowTab"/>).</summary>
        internal override void NavFocusChanged(Button focused) => _focused = focused;

        /// <summary>
        /// How big and how fast the game is drawn (#869): the window, the 3D's resolution, the quality tier and what changes
        /// it, the frame cap. The first half of what DISPLAY was, in the order its rows were in. The drop camera stood on
        /// DISPLAY until #686 and is on GAME now, with the other switches about what the game does round play.
        /// </summary>
        private Grid BuildScreenPage()
        {
            Grid grid = NewGroupGrid();

            int row = 0;
            //Not on a phone (#1052), which has no window to make fullscreen, nor in the phone layout the desktop emulates one
            //in (#1151, inches=), so the emulation shows the phone's page
            if (!PhoneOnly) AddCheckRow(grid, row++, "Fullscreen", Game.ToggleFullscreen, out _fullscreenCheck);
            //The height the 3D is drawn at (#801), the menus and the HUD staying the display's: under Fullscreen, the other
            //half of what size the game is. Every rung keeps the display's aspect; on the Raspberry Pi it starts at Auto.
            AddRow(grid, row++, "Resolution", Game.CycleRenderResolution, out _resolutionValue,
                stepper: new Stepper(Game.CanStepRenderResolution, Game.StepRenderResolution));
            //One bundled tier rather than the antialiasing dial it replaces (#63). Supersampling was never a
            //performance setting — it is tied to a look decision — and it was the only thing here that reached
            //the rest of the frame at all; the tier reaches the city's per-pixel work and its skyline too.
            AddRow(grid, row++, "Quality", Game.CycleQuality, out _qualityValue,
                stepper: new Stepper(Game.CanStepQuality, Game.StepQuality));
            //Whether the game may lower that tier by itself (#390). Directly under it, because it is the other
            //half of the same answer — and because picking a tier above turns it off, which the player should
            //see happen rather than have to know.
            AddCheckRow(grid, row++, "Auto quality", Game.ToggleAdaptiveQuality, out _adaptiveQualityCheck);
            //Whether the scene's scenery is drawn (#808): under the two rows it changes the meaning of, since turning it
            //off makes the Quality row read Custom. DEV BUILDS ONLY since #1441, by the same word as Unlock all below: no
            //player turns the scenery off, he lowers Quality. On the Potato path the row says the path draws its own
            if (SceneryRow.Available(BuildVersion.Release))
                AddCheckRow(grid, row++, "Scenery", Game.ToggleScenery, out _sceneryCheck);
            //The presentation cap (#124): synced to the monitor's refresh (frames nobody can see cost only
            //heat) or unlimited — the "nocap" launch argument's toggle, in the menu so a benchmarking session
            //is not the only way to lift it. Two states, but not On and Off, so it keeps its words (#816)
            AddRow(grid, row, "FPS limit", Game.ToggleFpsLimit, out _fpsLimitValue);

            return grid;
        }

        /// <summary>
        /// How the picture looks (#869): its brightness, the sky, the colour depth and the lens's looks - the second half of
        /// what DISPLAY was, in the order its rows were in, every one instant where it is made: the scene behind the panel
        /// is the preview.
        /// </summary>
        private Grid BuildPicturePage()
        {
            Grid grid = NewGroupGrid();

            //The tonemap's exposure, said as the brightness it is (#711): a percent of the authored look, 100 % the default
            int row = 0;
            AddRow(grid, row++, "Brightness", Game.CycleExposure, out _exposureValue,
                stepper: new Stepper(Game.CanStepExposure, Game.StepExposure));
            AddRow(grid, row++, "Sky", Game.CycleSkyDome, out _skyValue, stepper: new Stepper(Game.CanStepSkyDome, Game.StepSkyDome));
            //The back buffer's depth where the window's monitor takes 10 bits (#859), the way back to 8. Held, and saying
            //why, on an 8-bit panel, on the Potato path and after a driver's refusal (TenBitHeldBy), as the lens looks say "tier".
            //Not on a phone (#1151), whose panel the game cannot ask, so the row only ever said "(panel)"
            if (!PhoneOnly) AddCheckRow(grid, row++, "10-bit colour", Game.ToggleTenBitColour, out _tenBitCheck);
            //The lens's colour fringing at the frame edges — a taste toggle
            AddCheckRow(grid, row++, "Aberration", Game.ToggleAberration, out _aberrationCheck);
            AddCheckRow(grid, row++, "Film grain", Game.ToggleGrain, out _grainCheck);
            //What moves smeared along its motion (#402). With the lens's looks, being one; a tier that cannot
            //afford it says so on the row rather than leaving an "On" that does nothing.
            AddCheckRow(grid, row, "Motion blur", Game.ToggleMotionBlur, out _motionBlurCheck);

            return grid;
        }

        /// <summary>
        /// The mix: the master and the three parts under it. The pad's rumble stood here until #686 and is on CONTROLS
        /// now, where a player looking for it looks; the Track row (#279's piece picker) stood under the volumes until
        /// the owner, who had never come across it, had it removed (#704) — the Jukebox (#704, not built yet) is to be where
        /// the music is played by name.
        /// </summary>
        private Grid BuildAudioPage()
        {
            Grid grid = NewGroupGrid();

            //The three volume rows (#46) scale the authored mix rather than replacing it — 100 % is the game
            //as tuned, and effects and music each sit under the master. See "The sound" in
            //docs/game-feedback.md for the split.
            AddRow(grid, 0, "Volume", Game.CycleMasterVolume, out _volumeValue,
                stepper: new Stepper(d => RowStep.CanStepGain(Game.MasterVolume, d), Game.StepMasterVolume));
            AddRow(grid, 1, "Effects", Game.CycleSfxVolume, out _effectsValue,
                stepper: new Stepper(d => RowStep.CanStepGain(Game.SfxVolume, d), Game.StepSfxVolume));
            AddRow(grid, 2, "Music", Game.CycleMusicVolume, out _musicValue,
                stepper: new Stepper(d => RowStep.CanStepGain(Game.MusicVolume, d), Game.StepMusicVolume));
            AddRow(grid, 3, "Ambience", Game.CycleAmbienceVolume, out _ambienceValue,
                stepper: new Stepper(d => RowStep.CanStepGain(Game.AmbienceVolume, d), Game.StepAmbienceVolume));

            return grid;
        }

        /// <summary>
        /// The hands: the aim's two rates and how hard the pad answers. A page of its own since #686; the tutorial and
        /// the intro logo stood under this heading in the middle column only because that column had room (#621), and
        /// are on GAME now.
        /// </summary>
        private Grid BuildControlsPage()
        {
            Grid grid = NewGroupGrid();
            int row = 0;

            //The touch screen's rows first on a phone (#1183), as Help's CONTROLS puts the Touch paragraph first there (#1151):
            //they are the rows a finger plays by, and the mouse's and the pad's are for a pad plugged into the phone. Elsewhere
            //they stay last, where a touch screen answers beside a mouse and keys. Added first, so the pad's walk goes down
            //the page in the order it reads
            bool touchFirst = PhoneOnly && Game.TouchScreenPresent;
            if (touchFirst) AddTouchRows(grid, ref row);

            //The aim dial (#384) — neither a look nor a sound, which is why CONTROLS exists. The pad's own rate is a
            //separate quantity that may earn a row of its own (see MouseAim.PAD_RATE), and this is where it would go.
            AddRow(grid, row++, "Sensitivity", Game.CycleSensitivity, out _sensitivityValue,
                stepper: new Stepper(Game.CanStepSensitivity, Game.StepSensitivity));

            //The lean's own dial (#497): a second rung over the first, read as precise aim blends in. The same
            //ladder and the same percentages, so the two rows read as one family; 100 % is #384's feel.
            AddRow(grid, row++, "Aim sensitivity", Game.CycleAimSensitivity, out _aimSensitivityValue,
                stepper: new Stepper(Game.CanStepAimSensitivity, Game.StepAimSensitivity));

            //The pad's motors (#378), on the volume rows' quarter-step-with-off ladder. It stood among them in the
            //columns as "how hard the game hits back"; on pages it is with the pad's other row, which is where a
            //player with a pad in hand looks for vibration.
            AddRow(grid, row++, "Rumble", Game.CycleRumbleStrength, out _rumbleValue,
                stepper: new Stepper(d => RowStep.CanStepGain(Game.RumbleStrength, d), Game.StepRumbleStrength));

            //The keyboard's lights (#987): with the hands, like the pad's motors, because a backlit keyboard is the other thing in
            //them that answers the game. The reason beside it says when Windows lists no keyboard to light. Not on a phone
            //(#1052), which has no keyboard to light, nor in its emulation (#1151)
            if (!PhoneOnly) AddCheckRow(grid, row++, "Keyboard lights", Game.ToggleKeyboardLighting, out _keyboardLightsCheck);

            //How the right button and the left trigger lean in (#1054): a press that stays, the owner's ask, or a hold
            AddRow(grid, row++, "Precise aim", Game.TogglePreciseAimMode, out _preciseModeValue);

            if (Game.TouchScreenPresent && !touchFirst) AddTouchRows(grid, ref row);

            return grid;
        }

        /// <summary>
        /// The touch screen's two rows (#1051): how far a finger's drag turns the gun, and the two sides swapped for a player
        /// who aims with the other thumb (#1050). Only where a touch screen answers (or the "touch" argument stands in for one,
        /// <see cref="BS3DGame.TouchScreenPresent"/>): a row with nothing to touch is a dead row.
        /// </summary>
        private void AddTouchRows(Grid grid, ref int row)
        {
            AddRow(grid, row++, "Touch sensitivity", Game.CycleTouchSensitivity, out _touchSensitivityValue,
                stepper: new Stepper(Game.CanStepTouchSensitivity, Game.StepTouchSensitivity));
            AddCheckRow(grid, row++, "Aim on the right", Game.ToggleTouchSides, out _touchSidesCheck);
        }

        /// <summary>
        /// Whether a row the phone does not have is left out (#1052): on a phone, and in the phone layout the desktop emulates
        /// one in (#1151, <c>inches=</c>), so the emulation shows the page the phone does. Windows answers no screen height,
        /// so a monitor's page keeps every row.
        /// </summary>
        private bool PhoneOnly => BS3DGame.OnPhone || _phone;

        /// <summary>
        /// The boards (#548): the switch, the name they show, removal, and the note under them. The first tab since
        /// #686 and the one the page opens on. "Remove scores" is the page's last row, since it cannot be undone.
        /// </summary>
        private Grid BuildOnlinePage()
        {
            Grid grid = NewGroupGrid();

            //Opt-in (#548): off until the player turns it on, and turning it on the first time asks for the nickname
            //the boards will show. Off keeps the identity, so on again later is the same player. A box since #1034, the
            //last two-state row to keep its words: "No server", the third state that kept them, is the reason beside it
            AddCheckRow(grid, 0, "Online scores", OnOnline, out _onlineCheck, typingRow: true);

            //Typed, not cycled — see the class remarks
            AddRow(grid, 1, "Nickname", OnNickname, out _nicknameValue, typingRow: true);

            //Two-step, like the reset (see _removeArmed); the server is asked first and nothing here goes until it
            //has said yes — OnlineSession.RemoveScores
            AddRow(grid, 2, "Remove scores", OnRemove, out _removeValue);

            //What is sent and what is kept, the About page's own list (one source) — or, while it is more use, what the
            //player is doing: typing, or a removal's outcome. The area is the page's width and the height of the tallest
            //thing it can say, set in BuildTree once the page's width is known (SizeOnlineNote), which also puts the list
            //in. The prose is set as prose (#806): the prose leading, the lines chosen by SpaceWrap. The gap above in true
            //pixels: ScaledThickness makes each zero side a pixel, and the list is cut to the area's width exactly. On the
            //phone layout it stands beside the heading and the rows rather than under them (#1151, BuildRailTree), from the
            //top of the page, level with the heading
            _noteArea = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, _phone ? 0 : Scaled(GROUP_HEADING_GAP), 0, 0),
            };
            _onlineNote = new Label
            {
                Font = FontSmall,
                TextColor = BS3DGame.MENU_TEXT_DIM,
                Wrap = true,
                VerticalSpacing = ProseLeading,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            };
            _noteArea.Widgets.Add(_onlineNote);

            if (!_phone)
            {
                grid.RowsProportions.Add(new Proportion(ProportionType.Auto));
                Grid.SetColumn(_noteArea, 0);
                Grid.SetColumnSpan(_noteArea, 2);
                Grid.SetRow(_noteArea, 3);
                grid.Widgets.Add(_noteArea);
            }

            return grid;
        }

        /// <summary>
        /// What the game does round play — the switches about what it puts in front of the player — and under them
        /// the campaign, the destructive pair every layout of this page has kept last.
        /// </summary>
        private Grid BuildGamePage()
        {
            Grid grid = NewGroupGrid();

            //The tutorial's opt-out (#189): what the first chapter's cards teach is how the game is played.
            AddCheckRow(grid, 0, "Tutorial", Game.ToggleTutorial, out _tutorialCheck);

            //Whether the game opens on the 2D logo (#621), beside the tutorial because the two are the same kind of
            //switch — what the game puts in front of the player before letting them get on with it. It takes effect
            //at the next launch, since the splash is decided when the stack is built.
            AddCheckRow(grid, 1, "Intro logo", Game.ToggleIntroLogo, out _introLogoCheck);

            //Whether a big collapse takes the camera (#290). #290 kept it among the looks rather than under a
            //"GAMEPLAY" heading over a single row; with a page for what the game does round play it has one.
            AddCheckRow(grid, 2, "Drop camera", Game.ToggleDropCinematic, out _dropCinematicCheck);

            //The frame-rate overlay, here since #859 took its DISPLAY slot for the 10-bit row: a readout the game puts in
            //front of the player, which is what this page's switches are, and DISPLAY's rows were its whole budget
            AddCheckRow(grid, 3, "FPS counter", Game.ToggleFpsOverlay, out _fpsCheck);

            //On the phone layout the campaign pair stands beside the switches under its heading (#1151): six rows a touch
            //target tall and the heading between them do not fit the phone's height, and the destructive pair stands apart
            //from the switches by that as well as by its heading, its rows on the switches' lines (AddGroupHeading).
            //BuildRailTree puts it there; the walk reaches it after them
            Grid switches = grid;
            int row = 4;
            if (_phone)
            {
                grid = _campaign = NewGroupGrid();
                row = 0;
            }

            AddGroupHeading(grid, row++, "CAMPAIGN", first: _phone);

            //The campaign back to zero stars (#92) — for testing as much as for a fresh start. The resting
            //value shows the campaign's star total, the one that counts; the click erases every record of the save, the
            //Extras levels' stars and bests too (#1387), and is two-step (see _resetArmed).
            AddRow(grid, row++, "Reset progress", OnResetProgress, out _progressValue);

            //The debug unlock (#349). Under the campaign heading because it is the same kind of thing the row above
            //is - the player's record - and it is a DEVELOPMENT convenience: it is off at every launch and writes
            //nothing, so it can never make a real save read further along than it is. DEV BUILDS ONLY since #854:
            //a release (a tag build, BuildVersion.Release set) does not draw the row, because a player who finds it
            //opens the whole campaign and spoils it. The test is the build's own word, not the Debug/Release
            //configuration: the owner plays Release-configuration builds of main, and those keep the row. The
            //switch itself is inert in a release too (ToggleUnlockAll), so no caller can turn on what no row shows.
            //The grid simply ends at Reset progress there; a row is added per call, so nothing is left blank.
            if (BuildVersion.Release is null)
                AddCheckRow(grid, row, "Unlock all", Game.ToggleUnlockAll, out _unlockAllCheck);

            return switches;
        }

        /// <summary>
        /// One page's grid: a caption column (the room the value buttons leave in a page as wide as the tab row, set in
        /// <see cref="BuildTree"/>) and a value column, topped out rather than centred so a short page's first row stands where a tall one's does
        /// instead of floating half way down the page area.
        /// </summary>
        private Grid NewGroupGrid()
        {
            Grid grid = new()
            {
                ColumnSpacing = Scaled(COLUMN_SPACING),
                RowSpacing = Scaled(_phone ? PHONE_ROW_SPACING : ROW_SPACING),
                VerticalAlignment = VerticalAlignment.Top,
            };

            grid.ColumnsProportions.Add(new Proportion(ProportionType.Auto));
            grid.ColumnsProportions.Add(new Proportion(ProportionType.Auto));

            return grid;
        }

        /// <summary>
        /// A group's name over its rows, spanning both of the grid's columns. Still subordinate to those rows,
        /// but **by brightness alone** since #243 — the palette's aside grey, which is what this menu uses for
        /// emphasis everywhere and never hue.
        /// <para>
        /// It used to be quiet by SIZE and by FACE as well, and that half is reversed: it was the small face at
        /// 58 over rows in the display face at 80, so the heading was smaller than the rows it headed and set in
        /// the small-print family while they were not. A heading smaller than its own content is a heading
        /// upside down, which is what the owner was reading when they called it too small. It is
        /// <see cref="MenuPage.FontSection"/> now — the display face at 96, above the rows and well under the
        /// page heading's 124, which it shares a screen with and must not compete against.
        /// </para>
        /// </summary>
        /// <param name="first">Whether it heads its page. A later heading takes
        /// <see cref="GROUP_HEADING_GAP"/> of air above it to break from the rows before.</param>
        private void AddGroupHeading(Grid grid, int row, string text, bool first)
        {
            //On the phone layout (#1151) the heading's row is a row's height: it heads GAME's campaign pair beside the
            //switches, so the heading stands level with the first switch and the pair's rows with the next two, where an
            //Auto row left them half a row off the switches' lines
            grid.RowsProportions.Add(_phone ? new Proportion(ProportionType.Pixels, RowHeight) : new Proportion(ProportionType.Auto));

            //Centred over the seam between the two columns (#833): a heading at the page's left edge stood over the empty
            //half of the caption column once the captions moved to the seam
            Label heading = new()
            {
                Text = text,
                Font = FontSection,
                TextColor = BS3DGame.MENU_TEXT_DIM,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = ScaledThickness(0, first ? 0 : GROUP_HEADING_GAP, 0, 0),
            };

            Grid.SetColumn(heading, 0);
            Grid.SetColumnSpan(heading, 2);
            Grid.SetRow(heading, row);
            grid.Widgets.Add(heading);
        }

        /// <param name="typingRow">The nickname's own row, whose click keeps or starts typing. Every other row's
        /// click first keeps a name being typed when it is one, and drops it when it is not (#687) — the player has
        /// moved on, and only Escape says "not this name".</param>
        /// <param name="stepper">A cycling row's − and + (#1151), drawn at the value's two ends. A touch screen's alone until
        /// #1189: the owner, with a mouse, clicked Sensitivity's 100 % to lower it and read 125 %, and the way down was five
        /// more clicks round the ladder. The pad and the keys keep their walk, which does not land on the ends. Null for a
        /// row with two states or one that is not a ladder.</param>
        private void AddRow(Grid grid, int row, string caption, Action onClick, out Label value, bool typingRow = false,
            Stepper stepper = null)
        {
            AddCaption(grid, row, caption);

            //"Off" until Refresh writes the real value: the page area is measured as soon as the tree is built
            //(BuildTree), and a button round an empty label measures a line shorter than it will stand - ten of those
            //cut the then DISPLAY's last row in half (photographed at 1600x900, #686)
            Button button = MenuButton("Off", typingRow ? onClick : () =>
            {
                KeepOrDropTyping();
                onClick();
            }, out value);

            //From the seam, not centred in the slab (#833): every value begins at the same x
            value.HorizontalAlignment = HorizontalAlignment.Left;

            if (stepper != null)
            {
                AddStepped(grid, row, button, stepper);
                return;
            }

            AddValue(grid, row, button);
        }

        /// <summary>
        /// A cycling row's value between its − and + (#1151): each end a square of the row's height, with nothing on its
        /// <c>Tag</c>, so the mouse and a finger press it and the pad's walk does not land on it (the walk keeps the row
        /// itself, whose press walks the ladder as it always has). Each end keeps a name being typed or drops it, as any
        /// other row's press does, and dims at the ladder's end (<see cref="Stepper.Show"/>).
        /// </summary>
        private void AddStepped(Grid grid, int row, Button value, Stepper stepper)
        {
            AddValue(grid, row, value, inCell: true);

            int side = RowHeight;
            stepper.Value = value;
            stepper.Less = StepEnd(MediaGlyph.Symbol.Minus, -1, stepper, side, out stepper.LessGlyph);
            stepper.More = StepEnd(MediaGlyph.Symbol.Plus, 1, stepper, side, out stepper.MoreGlyph);

            stepper.Cell = new HorizontalStackPanel { Spacing = Scaled(STEP_GAP), HorizontalAlignment = HorizontalAlignment.Left };
            stepper.Cell.Widgets.Add(stepper.Less);
            stepper.Cell.Widgets.Add(value);
            stepper.Cell.Widgets.Add(stepper.More);

            Grid.SetColumn(stepper.Cell, 1);
            Grid.SetRow(stepper.Cell, row);
            grid.Widgets.Add(stepper.Cell);

            _steppers.Add(stepper);
        }

        private Button StepEnd(MediaGlyph.Symbol symbol, int direction, Stepper stepper, int side, out MediaGlyph glyph)
        {
            glyph = ButtonGlyph(symbol);
            Button end = MenuButton(glyph, () =>
            {
                KeepOrDropTyping();
                stepper.Step(direction);
            });
            end.Tag = null;
            end.Width = side;
            end.Height = side;
            end.Padding = new Thickness(0);
            //At the ladder's end its slab stays and only the sign dims (Stepper.Show), as About's arrows do: Myra's own
            //disabled slab reads as a lock, not as "no further this way"
            end.DisabledBackground = BS3DGame.MENU_BUTTON_BRUSH;
            return end;
        }

        /// <summary>
        /// A row's height in pixels: a touch target's on the phone layout (#1151), and otherwise a line of the body face in the
        /// rows' padding, as a value button stands.
        /// </summary>
        private int RowHeight => _phone ? Scaled(PHONE_TARGET) : FontBody.LineHeight + 2 * Scaled(ROW_PADDING_Y);

        /// <summary>
        /// A row with two states, On and Off, as a checkbox (#816): the box in the value column where the word stood, and
        /// the whole row toggling it — a press on the caption is a press on the box, the caption being what the tick says.
        /// The box is as tall as a worded button's line, so the page measures the same with either kind of row.
        /// </summary>
        /// <param name="typingRow">A row whose click deals with a name being typed itself, as <see cref="AddRow"/>'s does: the
        /// Online row, whose first turn-on starts the typing (<see cref="OnOnline"/>).</param>
        private void AddCheckRow(Grid grid, int row, string caption, Action onClick, out CheckRow check, bool typingRow = false)
        {
            Label captionLabel = AddCaption(grid, row, caption);

            Button button = CheckBox(string.Empty, typingRow ? onClick : () =>
            {
                KeepOrDropTyping();
                onClick();
            }, out CheckGlyph glyph, out Label note);
            note.TextColor = BS3DGame.MENU_TEXT_DIM;
            check = new CheckRow(glyph, note);

            //The box from the seam, where a worded value's first letter stands (#833)
            button.Content.HorizontalAlignment = HorizontalAlignment.Left;

            AddValue(grid, row, button);

            //Through the button's own press (its Tag), so the caption sounds and acts as the box does. Stretched across
            //its column, so the whole caption column answers too; its words stay at the seam (AddCaption's TextAlign)
            captionLabel.HorizontalAlignment = HorizontalAlignment.Stretch;
            captionLabel.TouchDown += (_, _) => (button.Tag as Action)?.Invoke();
        }

        private Label AddCaption(Grid grid, int row, string caption)
        {
            grid.RowsProportions.Add(new Proportion(ProportionType.Auto));

            //Right against the seam (#833), and the text as well, for the check rows' captions stretched across the column
            Label captionLabel = new()
            {
                Text = caption,
                Font = FontBody,
                TextColor = BS3DGame.MENU_TEXT,
                HorizontalAlignment = HorizontalAlignment.Right,
                TextAlign = TextHorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };

            Grid.SetColumn(captionLabel, 0);
            Grid.SetRow(captionLabel, row);
            grid.Widgets.Add(captionLabel);
            _captions.Add(captionLabel);

            return captionLabel;
        }

        /// <param name="inCell">The value stands in a cell with its − and + (#1151), which is what goes into the grid.</param>
        private void AddValue(Grid grid, int row, Button button, bool inCell = false)
        {
            button.Width = Scaled(VALUE_WIDTH);
            button.Padding = ScaledThickness(ROW_PADDING_X, ROW_PADDING_Y);

            //A touch target's height on the phone layout (#1151): the rows were 5.3 mm there
            if (_phone) button.Height = Scaled(PHONE_TARGET);

            if (!inCell)
            {
                Grid.SetColumn(button, 1);
                Grid.SetRow(button, row);
                grid.Widgets.Add(button);
            }

            //Cut to the value column in SizeValues, or between a − and a + to what they leave of it
            _rows.Add(button);
            _rowTabs.Add(_buildingTab);
        }

        /// <summary>
        /// The wheel cycles whichever row it is over (#352, #517), the same one step a click already does —
        /// there being only the one direction any row's own action performs, an up-notch and a down-notch do
        /// the same thing. <c>Tag</c> rather than the row's own click handler directly, so the wheel plays the
        /// same click sound a mouse press or a pad activation already does (see <c>MenuClickable</c>) instead
        /// of silently skipping it. <b>A row with − and + steps the way the wheel turns</b> (#1189): away from the
        /// player raises, towards lowers, and it holds at the ladder's ends as the two ends do, ticking only when it moved.
        /// <para>
        /// Over the tab row it turns the tab (#686), the way the level picker's wheel turns its chapter — away from the
        /// player is the next one. A row is asked only when it is on the page that is up: a page hidden under the
        /// pointer is not one the player is pointing at, whatever hover its buttons were left holding.
        /// </para>
        /// </summary>
        internal override void OnScrollWheel(int delta)
        {
            if (_tabRow != null && _tabRow.IsMouseOver)
            {
                if (!_typing && PageSideways(delta > 0 ? 1 : -1)) Game.Audio?.PlayUiTick();
                return;
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                if (!_rows[i].IsMouseInside || _rowTabs[i] != _tab) continue;

                Stepper stepper = StepperOf(_rows[i]);
                if (stepper != null)
                {
                    int direction = delta > 0 ? 1 : -1;
                    if (!stepper.CanStep(direction)) return;

                    KeepOrDropTyping();
                    stepper.Step(direction);
                    Game.Audio?.PlayUiTick();
                    return;
                }

                (_rows[i].Tag as Action)?.Invoke();
                return;
            }
        }

        /// <summary>The − and + standing either side of <paramref name="value"/>, or null for a row without them.</summary>
        private Stepper StepperOf(Button value)
        {
            foreach (Stepper stepper in _steppers)
                if (stepper.Value == value) return stepper;

            return null;
        }

        /// <summary>Writes the current value onto each setting's button. Cheap, and only run on a change.</summary>
        internal override void Refresh()
        {
            //A display hotkey works before this page has ever been opened, so there may be nothing to write onto. Not read
            //off the Fullscreen row, which a phone does not build (#1052)
            if (_resolutionValue == null) return;

            _fullscreenCheck?.Show(Game.IsFullscreen);
            _resolutionValue.Text = Game.RenderResolutionLabel;
            //A locked build (GamePi, #788) says so on both rows rather than offering a click that does nothing
            _qualityValue.Text = Game.QualityLabel;
            _adaptiveQualityCheck.Show(Game.AdaptiveQualityLabel);
            //Null in a release build, which draws no such row (#1441)
            _sceneryCheck?.Show(Game.SceneryLabel);
            //Percent of the authored look, 100 % the default (#711), not the raw multiplier
            _exposureValue.Text = Game.BrightnessPercent.ToString(CultureInfo.InvariantCulture) + " %";
            _skyValue.Text = Game.SkyDomeNumber.ToString(CultureInfo.InvariantCulture);
            _fpsCheck.Show(Game.IsFpsOverlayVisible);
            //Ticked only where the back buffer really is 10-bit: held off by the panel, the path or the driver, the box
            //is empty with the reason beside it, whatever the setting says (#859)
            _tenBitCheck?.Show(Game.IsTenBitColourEnabled && Game.TenBitHeldBy == null, Game.TenBitHeldBy);
            //"Monitor", not a number: the cap is whatever the panel refreshes at, and naming the rate here
            //would go stale the moment the window lands on another monitor. A phone names its one display's rate, and
            //says when the phone itself is what holds it at 60 (#1070, PhoneTiers.FpsLimitLabel)
            _fpsLimitValue.Text = Game.FpsLimitLabel;
            //A build with no resolve (the Potato path, #796) has neither look, and says so as the motion blur's row does
            //rather than reading "On" over a click that changes nothing
            _aberrationCheck.Show(BS3DGame.HasLensLooks && Game.IsAberrationEnabled, BS3DGame.HasLensLooks ? null : "tier");
            _grainCheck.Show(BS3DGame.HasLensLooks && Game.IsGrainEnabled, BS3DGame.HasLensLooks ? null : "tier");
            _motionBlurCheck.Show(Game.IsMotionBlurEnabled && Game.MotionBlurActive,
                Game.IsMotionBlurEnabled && !Game.MotionBlurActive ? "tier" : null);
            _dropCinematicCheck.Show(Game.IsDropCinematicEnabled);
            _introLogoCheck.Show(Game.IsIntroLogoEnabled);
            _tutorialCheck.Show(Game.IsTutorialEnabled);
            //Null in a release build, which draws no such row (#854)
            _unlockAllCheck?.Show(Game.IsUnlockAllEnabled);
            _volumeValue.Text = FormatVolume(Game.MasterVolume);
            _effectsValue.Text = FormatVolume(Game.SfxVolume);
            _musicValue.Text = FormatVolume(Game.MusicVolume);
            _ambienceValue.Text = FormatVolume(Game.AmbienceVolume);
            _rumbleValue.Text = FormatVolume(Game.RumbleStrength);
            _keyboardLightsCheck?.Show(Game.IsKeyboardLightingEnabled, Game.IsKeyboardLightingEnabled && BS3D.Platform.KeyboardLights.NoneFound ? "none found" : null);
            //As a percentage of the shipped feel, the volume rows' own idiom, and exact at every rung — the
            //ladder is written so that it is (0.75 is "75 %", where a multiplier would have to print "0.8×"
            //and lie, or "0.75×" and read as arithmetic).
            _sensitivityValue.Text = FormatSensitivity(Game.MouseSensitivity);
            _aimSensitivityValue.Text = FormatSensitivity(Game.AimSensitivity);
            _preciseModeValue.Text = Game.PreciseAimToggles ? "Toggle" : "Hold";
            if (_touchSensitivityValue != null) _touchSensitivityValue.Text = FormatSensitivity(Game.TouchSensitivity);
            _touchSidesCheck?.Show(Game.TouchAimOnRight);
            //In words, not the ★ glyph the picker uses: the value column is set in the display face like
            //every row here, and Anton simply has no star glyph — FontStashSharp would drop it and leave a
            //bare number (which is exactly how this line first rendered).
            _progressValue.Text = _resetArmed ? "Sure?"
                : Game.TotalStars == 1 ? "1 star" : $"{Game.TotalStars} stars";

            //The − and + of the cycling rows (#1151), dimmed at their ladders' ends
            foreach (Stepper stepper in _steppers)
                stepper.Show();

            //What is left for the player to do is red (#687, BS3DGame.MENU_TEXT_ALERT): the boards off, and on with
            //nowhere to send - a local build whose settings name no server, or one the client refused. A release
            //always has OnlineScores.DefaultServer, so a player meets the second only on a server they typed in. The box
            //shows the switch alone, so turning it on the first time leaves it empty until a name is kept (#1034)
            bool online = Game.Online.IsOn;
            bool noServer = online && Game.Online.Nickname != null && !Game.Online.Enabled;
            _onlineCheck.ShowCallToAction(online, noServer ? "no server" : null);
            ShowNickname();
            _removeValue.Text = Game.Online.Removal == OnlineRemovalState.Removing ? "Removing…"
                : _removeArmed ? "Sure?"
                : Game.Online.Nickname == null ? "Nothing" : "Remove";
            //Broken into lines only when what it says changes: a typed key refreshes the page, and the note's lines are a few
            //hundred measures (SpaceWrap). Null is the privacy list, set once with the tree
            string note = OnlineNote();
            if (note != _noteSource)
            {
                _noteSource = note;
                if (note != null) SetProse(_onlineNote, note);
            }
            _onlineNote.Visible = note != null;
            //The list holds an entry, its link (#1399), so showing or hiding it changes what the pad walks; the walk is read
            //again from Update, since this runs from inside a click and before the page is the desktop's as well
            if (_privacyList.Visible != (note == null))
            {
                _privacyList.Visible = note == null;
                _entriesChanged = true;
            }
            //The instruction while typing is the thing to read on the page, so it is not set as an aside (#687)
            _onlineNote.TextColor = _typing ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM;

            ShowTabState(onlineAlert: !online || noServer);
        }

        /// <summary>
        /// Which page is up, and how each tab reads (#686): the chosen one inverted, the rest a control's slab with
        /// type a shade under the rows'. ONLINE stays red from another page while the boards still want something
        /// done (#687's call to action), so turning to another tab does not hide that there is something left on ONLINE.
        /// Written with the values, which is also every time the page is shown, before the host walks its entries.
        /// </summary>
        private void ShowTabState(bool onlineAlert)
        {
            for (int t = 0; t < TAB_NAMES.Length; t++)
                _shown[t].Visible = t == _tab;

            //On the phone layout the note stands beside the page area rather than in ONLINE's grid (#1151, BuildRailTree)
            if (_phone) _noteArea.Visible = _tab == TAB_ONLINE;

            _tabRow.Show(_tab, t => t == TAB_ONLINE && onlineAlert ? BS3DGame.MENU_TEXT_ALERT : BS3DGame.MENU_TEXT_BODY);
        }

        /// <summary>
        /// The nickname in the display face like every other value — or in the small face when it would not fit
        /// the button, which sixteen wide letters in Anton do not. Measured rather than counted: letters differ.
        /// <para>
        /// While typing (#687) it reads as a field: the draft from the button's left edge with a blinking caret after
        /// it, so the letters stand still as the caret comes and goes (centred, each blink moved them half a caret).
        /// The face is chosen with the caret in, so a blink cannot flip it. Not set, it is red: a thing to type.
        /// </para>
        /// </summary>
        private void ShowNickname()
        {
            if (_typing)
            {
                _nicknameValue.Text = _entry.Field;
                _nicknameValue.Font = FontBody.MeasureString(_entry.FieldWithCaret).X <= _valueWidth * 0.9f ? FontBody : FontSmall;
                _nicknameValue.HorizontalAlignment = HorizontalAlignment.Left;
                _nicknameValue.TextColor = BS3DGame.MENU_TEXT;
                return;
            }

            string text = Game.Online.Nickname ?? "Not set";
            _nicknameValue.Text = text;
            _nicknameValue.Font = FontBody.MeasureString(text).X <= _valueWidth * 0.9f ? FontBody : FontSmall;
            //Left at rest as well since #833: every value starts from the seam
            _nicknameValue.HorizontalAlignment = HorizontalAlignment.Left;
            _nicknameValue.TextColor = Game.Online.Nickname == null ? BS3DGame.MENU_TEXT_ALERT : BS3DGame.MENU_TEXT;
        }

        /// <summary>
        /// What the line under the online rows says, most pressing first: what typing needs, a refusal of the name,
        /// how a removal went, that nothing can be sent — and otherwise null, for the list of what is sent and kept.
        /// </summary>
        private string OnlineNote()
        {
            //The keys first (#687): the owner typed a name, did not know Enter was wanted, and left it behind. Moving
            //on keeps it now as well, and the line says so
            if (_typing)
                return _entry.Problem ?? TYPING_NOTE;

            if (Game.Online.NameProblem != null)
                return $"The server refused the nickname ({Game.Online.NameProblem}). Choose another.";

            switch (Game.Online.Removal)
            {
                case OnlineRemovalState.Removing:
                    return "Asking the server to remove your scores…";
                case OnlineRemovalState.Removed:
                    return "Removed from the server and from this machine.";
                case OnlineRemovalState.RemovedHere:
                    return REMOVED_HERE_NOTE;
                case OnlineRemovalState.Failed:
                    string problem = Game.Online.RemovalProblem ?? string.Empty;
                    return "Nothing was removed: " + (problem.StartsWith("the server refused", StringComparison.Ordinal)
                        ? problem : "the server did not answer") + ". Try again when it is in reach.";
            }

            //On with a name and still not enabled: no server resolved - a local build whose settings name none (a
            //release has OnlineScores.DefaultServer), or a server the client refused. Said alone: with the privacy
            //sentence after it, it ran past the nine lines the note had then and was cut mid-sentence (#687), and
            //the sentence is for deciding to opt in, which this player has done
            if (Game.Online.IsOn && !Game.Online.Enabled && Game.Online.Nickname != null)
                return NO_SERVER_NOTE;

            return null;
        }

        //The note's longer texts, named so SizeOnlineNote can measure them beside the privacy list. The rest (a
        //refusal, a removal under way or failed) are a line or two as the score server words its reasons today; a reason
        //the server sent at length would be cut, since what it says cannot be measured ahead of it.
        private static readonly string TYPING_NOTE = "Press Enter to keep the name, or Esc to cancel. Moving to another row keeps it too. "
            + $"{Nickname.MinLength}\u00A0to\u00A0{Nickname.MaxLength} letters, digits, spaces, _ or -, typed on the keyboard.";

        private const string REMOVED_HERE_NOTE =
            "Removed from this machine. No score server was in reach, so nothing had been sent from here.";

        private const string NO_SERVER_NOTE =
            "No score server: this build has none to send to, so nothing is sent. A release sends to the game’s own server.";

        /// <summary>
        /// The note's area: the page's width, and a height that holds the tallest thing it can say (#769), so what it says
        /// can change without the rows above it moving and none of it is ever cut. Measured, as each will be laid out,
        /// rather than counted: the height was nine of the face's <c>LineHeight</c>s, but the drawn pitch is more than that
        /// and Myra counts a top margin inside an explicit height, so eight lines showed, and once #716 lengthened the
        /// privacy sentence its last clause was cut after "Remove" (photographed at 1920x1080). Every text goes through
        /// <see cref="SpaceWrap"/> first, exactly as <see cref="Refresh"/> sets it (<see cref="MenuPage.ProseHeight"/>).
        /// <para>
        /// The privacy list across the whole page (#1034: the owner found it short of the width), its text's column well
        /// inside the 45 to 75 characters; the prose notes as wide as the page up to the prose measure (#806). The list
        /// is built here because its columns need the page's width, and set once: what it says changes only with the
        /// settings' server, which a run does not change.
        /// </para>
        /// </summary>
        private void SizeOnlineNote(int pageWidth)
        {
            _onlineNote.Width = Math.Min(pageWidth, ProseMeasure);
            //The six lines and, under them, where the same is said in full (#1392): the public page's address, a link to it
            //(#1399) in a line no taller than the text was, since the page has no height to spare
            _privacyList = FactList(Game.Online.PrivacyList(PhoneWords), pageWidth, BS3DGame.MENU_TEXT_DIM,
                last: (OnlineScores.PrivacyPageLabel, PageLinks.Privacy));
            _noteArea.Widgets.Add(_privacyList);

            int tallest = Math.Max(ProseHeight(_onlineNote, TYPING_NOTE, REMOVED_HERE_NOTE, NO_SERVER_NOTE),
                _privacyList.Measure(new Point(pageWidth, int.MaxValue / 2)).Y);

            _noteArea.Width = pageWidth;
            _noteArea.Height = _noteArea.Margin.Top + tallest;

            //A new tree's note is empty, whatever the last one said
            _noteSource = null;
        }

        /// <summary>
        /// The Online row (#548): off from on at once; on from off at once when there is a nickname, and otherwise
        /// only once one has been typed — an empty nickname keeps it off.
        /// <para>
        /// A press on the box while the name its own first turn-on asked for is being typed confirms that name, as Enter
        /// would, which turns the boards on (#1034). The box stays empty while the name is typed, so it is what a player
        /// clicks to say "done"; kept by the usual "moving on" and then toggled, the click turned the boards on and at once
        /// off again, and left a kept name under an empty box. A name begun on the Nickname row is kept by the press and
        /// the boards turn on as from any other state.
        /// </para>
        /// </summary>
        private void OnOnline()
        {
            _removeArmed = false;

            if (_typing && _turnOnAfterName)
            {
                KeepTyping();
                return;
            }

            KeepOrDropTyping();

            if (Game.Online.IsOn) Game.Online.SetOn(false);
            else if (Game.Online.Nickname != null) Game.Online.SetOn(true);
            else StartTyping(turnOnAfter: true);

            Refresh();
        }

        /// <summary>The nickname's row: keeps what is being typed, or starts typing.</summary>
        private void OnNickname()
        {
            if (_typing) KeepTyping();
            else StartTyping(turnOnAfter: false);
        }

        /// <summary>
        /// The two-step removal, like the reset: armed by the first click, done by the second. Nothing to remove
        /// without an identity, and nothing to do while one is already on its way.
        /// </summary>
        private void OnRemove()
        {
            if (Game.Online.Nickname == null || Game.Online.Removal == OnlineRemovalState.Removing)
            {
                _removeArmed = false;
            }
            else if (_removeArmed)
            {
                _removeArmed = false;
                Game.Online.RemoveScores();
            }
            else _removeArmed = true;

            Refresh();
        }

        private void StartTyping(bool turnOnAfter)
        {
            _typing = true;
            _turnOnAfterName = turnOnAfter;
            _entry.Begin(Game.Online.Nickname);
            _removeArmed = false;

            Refresh();
        }

        /// <summary>
        /// The player moved on from a name being typed - another row, or off the page (#687). A name that is one is
        /// kept, as Enter would keep it (and turns the boards on when the edit began from the Online row); anything
        /// else is dropped quietly, since there is no longer a field to say what is wrong with it under. Only Escape
        /// drops a good name.
        /// </summary>
        private void KeepOrDropTyping()
        {
            if (!_typing) return;

            if (_entry.IsKeepable) KeepTyping();
            else CancelTyping();
        }

        /// <summary>
        /// Keeps the name if it is one (<see cref="Nickname.TryNormalize"/>), and says what is wrong if it is not -
        /// the page stays in typing, so the player can fix it rather than start over.
        /// </summary>
        private void KeepTyping()
        {
            if (!_entry.TryKeep(out string name))
            {
                Refresh();
                return;
            }

            bool turnOn = _turnOnAfterName;

            _typing = false;
            _turnOnAfterName = false;

            Game.Online.SetNickname(name);
            if (turnOn) Game.Online.SetOn(true);

            Refresh();
        }

        private void CancelTyping()
        {
            if (!_typing) return;

            _typing = false;
            _turnOnAfterName = false;
            _entry.ClearProblem();

            Refresh();
        }

        internal override (string Title, string Description, string Text) TypingDialog =>
            ("Nickname", "The name the online boards show for your scores", _entry.Draft);

        internal override Widget TypingField => _nicknameValue;

        internal override void TakeTypedText(string text)
        {
            if (!_typing) return;

            _entry.Replace(text);
            Refresh();
        }

        /// <summary>
        /// A character the window typed (#548), while this page has the keyboard. Enter and Escape come through
        /// here as the characters Windows sends for them, not as key edges, so one press cannot act twice; a
        /// character no nickname may hold does nothing, and nothing past the longest name is taken
        /// (<see cref="NicknameEntry.Type"/>).
        /// </summary>
        internal override void OnTextInput(char character)
        {
            if (!_typing) return;

            switch (_entry.Type(character))
            {
                case NicknameKey.Enter:
                    KeepTyping();
                    break;

                case NicknameKey.Escape:
                    CancelTyping();
                    break;

                case NicknameKey.Edited:
                    Refresh();
                    break;
            }
        }

        /// <summary>The pad's half of typing: A keeps, B drops (#548). A pad cannot type the name itself.</summary>
        internal override void TypingButtons(bool keep, bool drop)
        {
            if (drop) CancelTyping();
            else if (keep) KeepTyping();
        }

        /// <summary>
        /// Testing only (<c>settings=&lt;row,...&gt;</c>, #548): activates the named rows in order, through the very
        /// handlers a click runs, so a run nobody is sitting at can reach the online rows' states. "remove" is
        /// refused outside a <c>userdata=</c> folder — it would remove the player's own scores from the server.
        /// Since #687 also <c>type:&lt;text&gt;</c>, <c>enter</c> and <c>esc</c>, typed through
        /// <see cref="OnTextInput"/>: <c>settings=online,type:Novak,intro</c> types a name and moves on.
        /// Since #686 a row puts up the page that holds it first, as a player would have to, and <c>tab:&lt;name&gt;</c>
        /// puts up a page by its tab's name (<c>settings=tab:audio</c>) for a picture of it.
        /// </summary>
        internal void ActivateForTesting(string rows)
        {
            foreach (string row in rows.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                //"type:<text>" feeds the characters through OnTextInput, the window's own path, and "enter"/"esc" the
                //two keys that end typing (#687) - so a run nobody is sitting at can type a name and then move on
                if (row.StartsWith("type:", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (char c in row[5..]) OnTextInput(c);
                    System.Console.WriteLine($"[settings] Testing: typed '{row[5..]}'");
                    continue;
                }

                if (row.StartsWith("tab:", StringComparison.OrdinalIgnoreCase))
                {
                    //"display" still names the first of the two tabs DISPLAY became (#869), so an older script's picture comes out
                    string wanted = row[4..].Equals("display", StringComparison.OrdinalIgnoreCase) ? TAB_NAMES[TAB_SCREEN] : row[4..];
                    int tab = Array.FindIndex(TAB_NAMES, name => name.Equals(wanted, StringComparison.OrdinalIgnoreCase));
                    if (tab < 0)
                    {
                        System.Console.WriteLine($"[settings] Testing: no tab '{row[4..]}' to show");
                        continue;
                    }

                    ShowTab(tab);
                    System.Console.WriteLine($"[settings] Testing: showing tab {TAB_NAMES[tab]}");
                    continue;
                }

                //Every row but the nickname's goes through what its click does first (AddRow): a name being typed is
                //kept when it is one, dropped when not (#687)
                switch (row.ToLowerInvariant())
                {
                    case "enter": OnTextInput('\r'); break;
                    case "esc": OnTextInput('\x1b'); break;
                    case "online": ShowTab(TAB_ONLINE); OnOnline(); break;
                    case "intro": ShowTab(TAB_GAME); KeepOrDropTyping(); Game.ToggleIntroLogo(); break;
                    case "brightness": ShowTab(TAB_PICTURE); KeepOrDropTyping(); Game.CycleExposure(); break;
                    case "resolution": ShowTab(TAB_SCREEN); KeepOrDropTyping(); Game.CycleRenderResolution(); break;
                    case "quality": ShowTab(TAB_SCREEN); KeepOrDropTyping(); Game.CycleQuality(); break;
                    case "auto": ShowTab(TAB_SCREEN); KeepOrDropTyping(); Game.ToggleAdaptiveQuality(); break;
                    //The FPS limit (#1074): on a phone the display asked for its 60 Hz mode, which only a run on the phone can show
                    case "fps": ShowTab(TAB_SCREEN); KeepOrDropTyping(); Game.ToggleFpsLimit(); break;
                    //A dev build's row (#1441): in a release there is none, and the line below says so
                    case "scenery" when SceneryRow.Available(BuildVersion.Release): ShowTab(TAB_SCREEN); KeepOrDropTyping(); Game.ToggleScenery(); break;
                    case "nickname": ShowTab(TAB_ONLINE); OnNickname(); break;
                    case "remove" when UserData.IsTestingDirectory: ShowTab(TAB_ONLINE); KeepOrDropTyping(); OnRemove(); break;
                    case "remove":
                        System.Console.WriteLine("[settings] Testing: 'remove' refused outside a userdata= folder — it would remove the player's own scores");
                        continue;
                    default:
                        System.Console.WriteLine($"[settings] Testing: no row '{row}' to activate");
                        continue;
                }

                System.Console.WriteLine($"[settings] Testing: activated '{row}'");
            }
        }

        /// <summary>
        /// The two-step reset: armed by the first click, done by the second. The page-local state is the
        /// whole mechanism — the host's <see cref="BS3DGame.ResetProgress"/> is only ever called once the
        /// player has said it twice.
        /// </summary>
        private void OnResetProgress()
        {
            if (_resetArmed)
            {
                _resetArmed = false;
                Game.ResetProgress();
            }
            else _resetArmed = true;

            Refresh();
        }

        /// <summary>"Off" at zero rather than "0 %": silence is a state, not a quantity.</summary>
        private static string FormatVolume(float gain)
            => gain <= 0f ? "Off" : ((int)MathF.Round(gain * 100f)).ToString(CultureInfo.InvariantCulture) + " %";

        /// <summary>
        /// The aim dial as a percentage of the shipped feel (#384). No "Off" case, unlike the volume above:
        /// there is no rung at zero and there must not be one — a mouse that cannot turn the gun is a game that
        /// looks broken, and the row that did it is the one row the player then cannot find.
        /// </summary>
        private static string FormatSensitivity(float scale)
            => ((int)MathF.Round(scale * 100f)).ToString(CultureInfo.InvariantCulture) + " %";
    }
}
