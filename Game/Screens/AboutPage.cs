using BS3D.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Myra.Graphics2D;
using Myra.Graphics2D.TextureAtlases;
using Myra.Graphics2D.UI;
using HorizontalAlignment = Myra.Graphics2D.UI.HorizontalAlignment;
using Label = Myra.Graphics2D.UI.Label;

namespace BS3D.Screens
{
    /// <summary>
    /// What the game is, what it is built on and what it was made with, and on the last page the game's original procedural
    /// score, kept as a small player since #443 once generated recordings replaced it as the level music (play and pause,
    /// the next piece, and a spectrum).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Five pages behind one menu entry (#807, #1034)</b>, the owner's "nobody reads that much text": the two columns of
    /// #463 had grown to some 160 words of running text plus the privacy sentence, in one face, one colour, with nothing to
    /// say where to start. About opens on what the game is and the address to write to (#1400); then what online scores
    /// send (#1034), what it is built on and what it was made with; and <b>the player last</b>, the owner's ruling
    /// (2026-10-12): it is a small easter egg, waiting at the end for whoever turns that far. <b>What each page holds, in
    /// what order, is <see cref="AboutCopy.Pages(string)"/></b>, and this page sets every block it is handed
    /// (<see cref="BuildBody"/>), so the test that holds the words to the typesetting rules, the credits to the full list and
    /// the player to the last page reads what is drawn.
    /// </para>
    /// <para>
    /// <b>The pages turn the way the picker's chapters and High Scores' do</b>: an arrow either side of the page's name with
    /// the pad's shoulder under it (<see cref="MenuPage.ArrowWithShoulder"/>, #848), and the arrow keys, the D-pad and the
    /// stick (<see cref="PageSideways"/>). <b>Across the player's row they walk it</b> (and across the two logos', which are
    /// links, #1399): Play and Next stand side by side, so
    /// ◀ ▶ walk the two (the host's row rule, #805) — the issue's "decide it once" — and past the row's ends turn the page as
    /// anywhere else. The keyboard has no shoulders: with the turn left to them alone on that row, the arrow keys would have
    /// nothing to turn back with from Play, and nothing on screen says to go up to ◀. The shoulders turn it from anywhere
    /// (<see cref="ShoulderTurn"/>).
    /// </para>
    /// <para>
    /// <b>Every page stands in the same frame</b>, the biggest page's, measured (<see cref="BuildFrame"/>, Help's pattern
    /// since #729), so the arrows, Back and the plate's edges stay where they are as the pages turn. No scroller: the
    /// tallest page with the heading, the pager and Back fits the design height with room to spare.
    /// </para>
    /// </remarks>
    internal sealed class AboutPage : MenuPage
    {
        //The arrows: the level picker's figures (#847) - a square plate of the picker's size round a triangle 1.2 of the
        //heading's capitals, drawn as a shape so it sits on its plate to the pixel
        private const int ARROW_SIZE = 160;
        private const float ARROW_OF_CAP = 1.2f;
        private const int ARROW_GAP = 20;

        //An arrow's square in design units: on the phone a touch target's (#1181), 9 mm where ARROW_SIZE's are 6.9
        private int ArrowUnits => PhoneLayout ? PHONE_TARGET : ARROW_SIZE;

        //Between the page's name and the "2 of 5" under it: ArrowWithShoulder's own gap between an arrow and its shoulder,
        //so the counter stands level with the two shoulders
        private const int COUNTER_GAP = 10;

        //Between a credit's name and what it does, in a credit list: a little over two spaces of the small face, so the two
        //columns read as columns and not as one line
        private const int CREDIT_GAP = 60;

        //Two entries side by side where every other entry on a page is one column wide, so each is a little under half of
        //one - the size of Help's walking buttons
        private const int PLAYER_BUTTON_WIDTH = 490;
        private const int PLAYER_BUTTON_GAP = 20;

        //The spectrum is the page's mass now that it has a page of its own: the prose measure wide and nearly twice as tall
        //as it was in its column (240 there)
        private const int VISUALIZER_HEIGHT = 440;
        private const int VISUALIZER_BAR_GAP = 10;

        //Between Made with's links, and between them and the way to the author under them
        private const int LINK_GAP = 20;
        private const int LINKS_GAP = 34;

        //Between a logo and the address under it, in design units: the logo's clear space, so the address is not read as
        //part of the mark (the owner, 2026-12-23). The logos are drawn 118 (MonoGame) and 183 (Bepu) units tall: this is
        //about a quarter of the taller, and with the ten units the line keeps over its letters the space seen is about
        //half of the shorter. One figure for both, so the two addresses stay on one line; less than what stands between
        //an address and the credits under it, so each address still belongs to its logo
        private const int LOGO_LINK_GAP = 48;

        //The two engines' logos (#951), in design units: MonoGame's wide wordmark and Bepu's tall mark at widths that
        //give them about the same weight. The row with the addresses under them (#1399) stays inside the prose's width:
        //a wider one would widen every page's frame
        private const int LOGO_MONOGAME_WIDTH = 560;
        private const int LOGO_BEPU_WIDTH = 280;
        private const int LOGO_GAP = 76;

        //What the pages hold, in the order they turn: the copy's own list, read once (the title is a constant)
        private static readonly AboutCopy.Page[] PAGES = AboutCopy.Pages(BS3DGame.GAME_TITLE);

        /// <summary>
        /// The page the player stands on, 1-based as the page counts itself — the last since the owner's ruling (2026-10-12),
        /// read off <see cref="AboutCopy.Pages(string)"/> rather than restated — for <c>about=play</c>, whose piece is only worth a
        /// shot on the page that draws it. Declared after <see cref="PAGES"/>, which it reads as the type is initialised.
        /// </summary>
        internal static int PlayerPage { get; } =
            Array.FindIndex(PAGES, page => Array.Exists(page.Blocks, block => block.Kind == AboutCopy.BlockKind.Player)) + 1;

        //Which page is up, 0-based, and a turn waiting for Update to put the rebuilt tree up (+1/-1, 0 for none)
        private int _page;
        private int _pendingTurn;

        //The current tree's entries: the arrows, so a turn can put the focus back on the one that made it, the player's Play,
        //and the two ends of the page's one row of entries side by side (Play and Next, the two logos), null on a page with
        //none, so the arrow keys know when they are the row's
        private Button _previousArrow, _nextArrow, _play, _rowLeft, _rowRight;

        //Where the pad's and the arrow keys' cursor stands (null while the pointer drives)
        private Button _focused;

        private Label _pieceLabel;
        private MediaGlyph _playGlyph;

        //What the two labels last said, as one number, so their text is written when the player's state changes
        //rather than every frame — a Label's Text setter re-measures, and a string built per frame is garbage.
        private int _shownState = -1;

        public AboutPage(BS3DGame game) : base(game) { }

        protected override Widget BuildTree()
        {
            //The frame first: the pager is as wide as it is, so the arrows stand over its edges
            Panel frame = BuildFrame();

            BesideTheRail = UsesTheWidth;
            if (BesideTheRail) return BuildBesideTheRail(frame);

            VerticalStackPanel column = MenuColumn();
            column.Widgets.Add(ScreenHeading("ABOUT"));

            //Added in this order, and that IS the walk's order: the arrows, the page's own entries, Back
            column.Widgets.Add(BuildPager(frame.Width.GetValueOrDefault()));
            column.Widgets.Add(frame);
            column.Widgets.Add(PhoneTarget(BackButton()));

            //An enlarged interface too square for the rail (UsesTheWidth) drags the pages' text rather than draw the whole
            //page smaller (#1052); a monitor's page fits as built and its body never scrolls
            ScrollsWhenTall(column, frame);

            //The same tag, in the same corner, as the front end's — About is where a player looks for which version
            //they run, once they have found the entry
            return ScreenRoot(Plate(column, prose: true), VersionTag());
        }

        //Whether the tree up is the phone's (#1153): the interface drawn larger, as on a phone held close, on a screen wide
        //enough for the rail beside the body (UsesTheWidth)
        private bool BesideTheRail;

        //The rail page's plate and the version tag beside it, as wide as they were built (ClearOfTheTag); read only beside
        //the rail
        private int _railPlateWidth, _tagWidth;

        /// <summary>
        /// The rail page's plate and the version tag right of it, with the clearance between (#1153): the plate stands left
        /// of the tag (<see cref="ClearOfTheTag"/>), and on a screen too narrow for both at the menus' scale <c>FitPage</c>
        /// brings the page down until they fit rather than squeeze the plate under its body or the body under the tag.
        /// </summary>
        internal override int RequiredWidth => BesideTheRail ? _railPlateWidth + Scaled(TAG_CLEARANCE) + _tagWidth : 0;

        /// <summary>
        /// The phone's page (#1153): the heading and the pager down a rail with Back at its foot, and the page's body beside
        /// it, so the body has the plate's whole height. Stacked, the heading, the pager and Back left a phone's body about
        /// half a page, so every page scrolled and the player's Play and Next stood under the fold.
        /// <para>
        /// One grid row, the rail's top and Back in its first cell and the body in the second, added in that order so the walk
        /// is the arrows, the page's own entries, then Back, as it is stacked. The body's frame stands in a box of its own,
        /// so the scroller a screen too short for it puts it in (<see cref="MenuPage.ScrollsWhenTall"/>) takes its place in
        /// that box and not the grid's first cell; the box is at least as tall as the rail's two ends.
        /// </para>
        /// </summary>
        private Widget BuildBesideTheRail(Panel frame)
        {
            int railWidth = ColumnWidth;

            VerticalStackPanel top = MenuColumn();
            top.VerticalAlignment = VerticalAlignment.Top;
            top.Widgets.Add(ScreenHeading("ABOUT"));
            top.Widgets.Add(BuildPager(railWidth));

            Button back = PhoneTarget(BackButton());
            back.VerticalAlignment = VerticalAlignment.Bottom;

            Point huge = new(int.MaxValue / 2, int.MaxValue / 2);
            Panel body = new()
            {
                MinHeight = top.Measure(huge).Y + Scaled(RAIL_BACK_GAP) + back.Measure(huge).Y,
                VerticalAlignment = VerticalAlignment.Top,
            };
            body.Widgets.Add(frame);

            Grid grid = new() { ColumnSpacing = Scaled(WideMenuLayout.RAIL_GAP) };
            grid.ColumnsProportions.Add(new Proportion(ProportionType.Pixels, railWidth));
            grid.ColumnsProportions.Add(new Proportion(ProportionType.Auto));
            grid.RowsProportions.Add(new Proportion(ProportionType.Auto));

            Grid.SetColumn(top, 0);
            grid.Widgets.Add(top);
            Grid.SetColumn(body, 1);
            grid.Widgets.Add(body);
            Grid.SetColumn(back, 0);
            grid.Widgets.Add(back);

            //On a screen too short even for this, the page's text is dragged rather than the whole page drawn smaller
            ScrollsWhenTall(body, frame);

            Panel plate = Plate(grid, prose: true);
            Label tag = VersionTag();
            ClearOfTheTag(plate, grid, tag);
            return ScreenRoot(plate, tag);
        }

        //The least between the pager and Back on the phone's rail, in design units: a menu column's own spacing
        private const int RAIL_BACK_GAP = 26;

        //The least between the plate's right edge and the version tag beside it, in design units
        private const int TAG_CLEARANCE = 30;

        /// <summary>
        /// Moves the phone's plate left of the version tag where it would stand under it (#1153): the tag is in the frame's
        /// bottom-right corner, as on the front end, and the plate beside the rail is as tall as the screen allows and wider
        /// than the stacked page, so centred its corner ran under the tag. A right margin on a centred widget shifts it by half
        /// the margin, so the plate moves by as much as it overlaps and no more, and stays centred where there is room.
        /// <para>
        /// Never further than the screen's left edge: a margin larger than the room left of the plate made Myra squeeze the
        /// plate narrower than its body, which then ran out of it. The page states both widths (<see cref="RequiredWidth"/>),
        /// so <c>FitPage</c> brings it down until the shift clears the tag; only at the design's own size, where it can come
        /// down no further, would the tag stand over the plate's corner.
        /// </para>
        /// </summary>
        private void ClearOfTheTag(Panel plate, Widget content, Label tag)
        {
            int screen = Game.GraphicsDevice.Viewport.Width;
            _railPlateWidth = UnboundedWidth(content) + plate.Padding.Left + plate.Padding.Right;
            //Myra's measure counts a widget's margin, which for the tag is its inset from the corner
            _tagWidth = UnboundedWidth(tag);
            int tagLeft = screen - _tagWidth;

            int overlap = (screen + _railPlateWidth) / 2 - (tagLeft - Scaled(TAG_CLEARANCE));
            overlap = Math.Min(overlap, (screen - _railPlateWidth) / 2);
            if (overlap > 0) plate.Margin = new Thickness(0, 0, 2 * overlap, 0);
        }

        /// <summary>
        /// The page's name between two arrows, with "1 of 5" under it level with the shoulders under the arrows. The arrows
        /// stop at the ends rather than wrap, as Help's Previous and Next do: a page read front to back that silently comes
        /// round to the first reads as having lost the player's place. An arrow with nowhere to go keeps its slab and dims
        /// its triangle, as High Scores' do, and its shoulder dims with it.
        /// </summary>
        private Widget BuildPager(int width)
        {
            HorizontalStackPanel row = new()
            {
                Spacing = Scaled(ARROW_GAP),
                HorizontalAlignment = HorizontalAlignment.Center,
                //A paragraph's gap under it, on top of the column's spacing: with the spacing alone the page's first line
                //stood just under "1 of 5" and read as one block with it (photographed)
                Margin = new Thickness(0, 0, 0, ParagraphGap),
            };

            _previousArrow = PageArrow(MediaGlyph.Symbol.Back, -1, _page > 0);
            _nextArrow = PageArrow(MediaGlyph.Symbol.Play, 1, _page < PAGES.Length - 1);

            //Aligned to the top, so the name stands level with the arrows' slabs and the counter level with the shoulders
            VerticalStackPanel name = new()
            {
                Width = Math.Max(0, width - 2 * (Scaled(ArrowUnits) + Scaled(ARROW_GAP))),
                Spacing = Scaled(COUNTER_GAP),
                VerticalAlignment = VerticalAlignment.Top,
            };

            //A label given a width of its own draws its text from the left, so each is centred in a block of the width
            Panel title = new() { Height = Scaled(ArrowUnits) };
            title.Widgets.Add(new Label
            {
                Text = PAGES[_page].Title,
                Font = FontSection,
                TextColor = BS3DGame.MENU_TEXT,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
            name.Widgets.Add(title);

            //As tall as the shoulder's glyph under an arrow (a prompt is the body face's line tall), the counter centred in it
            Panel counter = new() { Height = FontBody.LineHeight };
            counter.Widgets.Add(new Label
            {
                Text = $"{_page + 1} of {PAGES.Length}",
                Font = FontSmall,
                TextColor = BS3DGame.MENU_TEXT_DIM,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
            name.Widgets.Add(counter);

            //What turns the page, under the two arrows (#799, #848): the pad's shoulders, and nothing for the keyboard — an
            //arrow key beside an arrow only repeated it (the owner, 2026-10-12)
            row.Widgets.Add(ArrowWithShoulder(_previousArrow, PromptGlyph.PAD_LB));
            row.Widgets.Add(name);
            row.Widgets.Add(ArrowWithShoulder(_nextArrow, PromptGlyph.PAD_RB));

            return row;
        }

        /// <summary>
        /// One page arrow, the level picker's (#847): a <c>MenuTile</c>, so a real menu entry with the menu's brushes, click
        /// and pad activation, round a triangle drawn as a shape. Off at an end, with its slab kept and its triangle in the
        /// aside grey: Myra's own disabled slab reads as a lock, which is not what "no further this way" means.
        /// </summary>
        private Button PageArrow(MediaGlyph.Symbol symbol, int direction, bool enabled)
        {
            int height = (int)MathF.Round(CapHeightOf(FontHeading) * ARROW_OF_CAP);
            MediaGlyph triangle = new(symbol, height, height) { Tint = enabled ? BS3DGame.MENU_TEXT : BS3DGame.MENU_TEXT_DIM };

            Button arrow = Game.MenuTile(triangle, () => Turn(direction), ArrowUnits, ArrowUnits);
            arrow.DisabledBackground = BS3DGame.MENU_BUTTON_BRUSH;
            arrow.Enabled = enabled;

            return arrow;
        }

        /// <summary>
        /// The page's body in a frame as big as the biggest page's, every page measured in turn (Help's pattern, #729). Myra
        /// lays out only what is shown, so without this the plate would shrink round a short page and the arrows and Back
        /// would jump on every turn. The page that is up is built last, so the player's labels and buttons the page keeps
        /// are the shown page's and not a measured copy's.
        /// </summary>
        private Panel BuildFrame()
        {
            Point huge = new(int.MaxValue / 2, int.MaxValue / 2);
            Point size = Point.Zero;

            for (int page = 0; page < PAGES.Length; page++)
            {
                if (page == _page) continue;

                Point measured = BuildBody(page).Measure(huge);
                size = new Point(Math.Max(size.X, measured.X), Math.Max(size.Y, measured.Y));
            }

            _pieceLabel = null;
            _playGlyph = null;
            _play = _rowLeft = _rowRight = null;

            Widget body = BuildBody(_page);
            Point shown = body.Measure(huge);
            size = new Point(Math.Max(size.X, shown.X), Math.Max(size.Y, shown.Y));

            Panel frame = new() { Width = size.X, Height = size.Y, HorizontalAlignment = HorizontalAlignment.Center };
            frame.Widgets.Add(body);

            return frame;
        }

        /// <summary>
        /// One page's body: every block <see cref="AboutCopy.Pages(string)"/> gives it, in its order, and nothing else — so what
        /// <c>AboutCopyTests</c> reads is what is drawn. A kind with no way to be set here throws rather than leave its
        /// block off the page unseen: a credit list dropped quietly is the one thing a reader of the old page could not
        /// see was gone.
        /// </summary>
        private Widget BuildBody(int page)
        {
            //Each block carries the space under it (#806), so the stack adds none of its own. Against the frame's left edge
            //and top, so the text stands where it does on every page and the rag runs into the right
            VerticalStackPanel body = new()
            {
                Spacing = 0,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            };

            foreach (AboutCopy.Block block in PAGES[page].Blocks)
            {
                switch (block.Kind)
                {
                    case AboutCopy.BlockKind.Line:
                        body.Widgets.Add(StandingLine(block.Text));
                        break;

                    case AboutCopy.BlockKind.Paragraph:
                        body.Widgets.Add(Paragraph(block.Text, ProseMeasure));
                        break;

                    //The Settings page's own list, from the one place both read it (#548, #868), set as Settings sets it (#1034):
                    //an aside's grey and the space under it, its labels in a column of their own
                    case AboutCopy.BlockKind.Privacy:
                        Grid privacy = FactList(Game.Online.PrivacyList(PhoneWords), ProseMeasure, BS3DGame.MENU_TEXT_DIM);
                        privacy.Margin = new Thickness(0, 0, 0, ParagraphGap);
                        body.Widgets.Add(privacy);
                        break;

                    case AboutCopy.BlockKind.Logos:
                        body.Widgets.Add(LogoRow());
                        break;

                    case AboutCopy.BlockKind.Credits:
                        body.Widgets.Add(CreditList(block.Credits));
                        break;

                    //The player is the page's mass and stands centred, so its page does
                    case AboutCopy.BlockKind.Player:
                        BuildPlayer(body);
                        body.HorizontalAlignment = HorizontalAlignment.Center;
                        break;

                    case AboutCopy.BlockKind.Links:
                        body.Widgets.Add(BuildLinks());
                        break;

                    case AboutCopy.BlockKind.Contact:
                        body.Widgets.Add(ContactEntry(block.Text));
                        break;

                    default:
                        throw new InvalidOperationException($"About has no way to set a {block.Kind} block (page {page + 1})");
                }
            }

            return body;
        }

        /// <summary>
        /// MonoGame's and BepuPhysics' own logos over their credits (#951; the owner's files in Game/Logos, 640 wide, 32-bit
        /// with soft alpha), side by side and centred on the page. Drawn at a sixth to under a half of their size, so the
        /// textures carry mipmaps and the images ask for the anisotropic sampler: Myra draws an image point-sampled
        /// otherwise, and a point-sampled minification steps every edge. MonoGame's is its version for a dark background.
        /// </summary>
        private Widget LogoRow()
        {
            HorizontalStackPanel row = new()
            {
                Spacing = Scaled(LOGO_GAP),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, ParagraphGap),
            };
            row.Widgets.Add(_rowLeft = LogoLink(Game.MonoGameLogo, LOGO_MONOGAME_WIDTH, PageLinks.MonoGame));
            row.Widgets.Add(_rowRight = LogoLink(Game.BepuLogo, LOGO_BEPU_WIDTH, PageLinks.BepuPhysics));
            return row;
        }

        /// <summary>
        /// A logo over the address of its project's own page (#1399), the two one link: a picture alone does not say that it
        /// can be pressed, nor what it opens. The addresses stand on one line, under logos of different heights.
        /// </summary>
        private MenuLink LogoLink(Texture2D texture, int designWidth, PageLink link)
        {
            MenuLink entry = PictureLink(link, LogoImage(texture, designWidth), Scaled(LOGO_LINK_GAP));
            entry.VerticalAlignment = VerticalAlignment.Bottom;
            return entry;
        }

        private Image LogoImage(Texture2D texture, int designWidth)
        {
            int width = Scaled(designWidth);
            return new Image
            {
                Renderable = new TextureRegion(texture),
                Width = width,
                Height = width * texture.Height / texture.Width,
                IsAnisotropicFiltering = true,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        /// <summary>One line that stands alone, so centred (a line on its own is, prose is not): the player's, over the piece.</summary>
        private Label StandingLine(string text) => new()
        {
            Text = text,
            Font = FontSmall,
            TextColor = BS3DGame.MENU_TEXT_BODY,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, ParagraphGap),
        };

        /// <summary>
        /// The original procedural score's player: the piece's name, the spectrum at the prose measure's width, and Play
        /// and Next — the visualizer and its two buttons one unit, as since #463.
        /// </summary>
        private void BuildPlayer(VerticalStackPanel body)
        {
            ProceduralJukebox jukebox = Game.Jukebox;

            //Written now and not only by ShowPlayer, so the page measures at the height it is drawn at (an empty label
            //measures as nothing, and the frame would come out a line short)
            _pieceLabel = new Label
            {
                Text = jukebox != null ? PieceText(jukebox) : string.Empty,
                Font = FontBody,
                TextColor = BS3DGame.MENU_TEXT,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = ScaledThickness(0, 0, 0, 20),
            };
            body.Widgets.Add(_pieceLabel);

            //The LED meter, and on the game's birthday the rainbow (#764, the owner's easter egg): no label and no
            //setting, the day the gun wears its hat (BS3DGame.Birthday), so the game has one birthday and the
            //birthday launch argument shows both
            body.Widgets.Add(new MusicVisualizer(jukebox, ProseMeasure, Scaled(VISUALIZER_HEIGHT), Scaled(VISUALIZER_BAR_GAP))
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = ScaledThickness(0, 0, 0, 24),
                Palette = Game.Birthday ? MusicVisualizer.VisualizerPalette.Spectrum : MusicVisualizer.VisualizerPalette.Led,
            });

            HorizontalStackPanel controls = new()
            {
                Spacing = Scaled(PLAYER_BUTTON_GAP),
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            //Added left to right, the order the pad walks them in (CollectNavEntries follows insertion)
            //Symbols, not words (#784, the owner: "one symbol is enough"): ▶ / ❚❚ on the one, ⏭ on the other
            _playGlyph = ButtonGlyph(MediaGlyph.Symbol.Play);
            _play = MenuButton(_playGlyph, () => Game.Jukebox?.PlayPause());
            _play.Width = Scaled(PLAYER_BUTTON_WIDTH);
            controls.Widgets.Add(PhoneTarget(_play));

            Button next = MenuButton(ButtonGlyph(MediaGlyph.Symbol.Next), () => Game.Jukebox?.Next());
            next.Width = Scaled(PLAYER_BUTTON_WIDTH);
            controls.Widgets.Add(PhoneTarget(next));

            _rowLeft = _play;
            _rowRight = next;

            body.Widgets.Add(controls);
        }

        /// <summary>
        /// The repository and the music model's site, credited by the owner's choice (ACE Music, #1364, #1366), as links
        /// (#1399, the owner: they need not be buttons), and the way to the author under them (#813), a button because it opens
        /// a page of the game: the main menu has no ninth entry (#704), and About is where a player looks for who made the
        /// game. Extras has the note entry too; in a level it is the pause menu's.
        /// </summary>
        private Widget BuildLinks()
        {
            VerticalStackPanel links = new()
            {
                Spacing = Scaled(LINK_GAP),
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            links.Widgets.Add(PhoneTarget(Link(PageLinks.Repository)));
            links.Widgets.Add(PhoneTarget(Link(PageLinks.AceMusic)));

            //The margin in true pixels: ScaledThickness makes each zero side a pixel
            Button note = Game.NoteEntry("about");
            note.Margin = new Thickness(0, Scaled(LINKS_GAP), 0, 0);
            links.Widgets.Add(note);

            return links;
        }

        /// <summary>
        /// The author's e-mail address (#1400), a link as the repository is (#1399): a press opens a message to it in the
        /// player's own mail program and sends nothing, and where nothing opens it the link's text is the address, to be
        /// copied off the screen.
        /// </summary>
        private Widget ContactEntry(string address) => PhoneTarget(Link(PageLink.Mail(address)));

        /// <summary>
        /// A credit list: what is credited in the bright type, what it does beside it in the body grey, two columns at the
        /// small face's prose pitch. The names' column is as wide as the widest name, measured; what it does is set as prose
        /// in what is left of the measure, so a long one breaks as a paragraph does.
        /// </summary>
        private Widget CreditList(AboutCopy.Credit[] credits)
        {
            //A pixel over the widest name, so a name measured to a fraction is never laid out a pixel short of itself
            int nameWidth = 0;
            foreach (AboutCopy.Credit credit in credits)
            {
                nameWidth = Math.Max(nameWidth, (int)MathF.Ceiling(FontSmall.MeasureString(credit.Name).X) + 1);
            }

            int gap = Scaled(CREDIT_GAP);

            VerticalStackPanel list = new()
            {
                Spacing = ProseLeading,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, ParagraphGap),
            };

            foreach (AboutCopy.Credit credit in credits)
            {
                HorizontalStackPanel line = new() { Spacing = gap };

                line.Widgets.Add(new Label
                {
                    Text = credit.Name,
                    Font = FontSmall,
                    TextColor = BS3DGame.MENU_TEXT,
                    Width = nameWidth,
                    VerticalAlignment = VerticalAlignment.Top,
                });
                line.Widgets.Add(Prose(credit.Role, ProseMeasure - nameWidth - gap, BS3DGame.MENU_TEXT_BODY, ProseLeading,
                    new Thickness(0)));

                list.Widgets.Add(line);
            }

            return list;
        }

        /// <summary>
        /// Walks to another page, clamped at the ends, and says whether it moved — what decides whether the menu ticks.
        /// <para>
        /// ⚠ The rebuild is left to <see cref="Update"/>, as Help's is (#606): a click arrives from inside Myra's own
        /// processing of the desktop whose root the rebuild replaces, and invalidating the tree alone puts nothing on
        /// screen until something puts <see cref="MenuPage.Root"/> into the desktop again.
        /// </para>
        /// </summary>
        private bool Turn(int by)
        {
            int wanted = Math.Clamp(_page + by, 0, PAGES.Length - 1);
            if (wanted == _page) return false;

            _page = wanted;
            _pendingTurn = by;
            return true;
        }

        /// <summary>
        /// Opens on a stated page, 1-based as the page counts itself: the host's way in (#807) — page one from the main
        /// menu, so About always opens on what the game is, and any page for the <c>about=&lt;n&gt;</c> argument
        /// (<see cref="PlayerPage"/> for <c>about=play</c>). Out of range is clamped.
        /// </summary>
        internal void ShowPage(int page)
        {
            _pendingTurn = 0;

            int wanted = Math.Clamp(page - 1, 0, PAGES.Length - 1);
            if (wanted == _page) return;

            _page = wanted;
            InvalidateTree();
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (_pendingTurn != 0)
            {
                int by = _pendingTurn;
                _pendingTurn = 0;

                InvalidateTree();

                //The arrow that way keeps the focus, as Help's walking button does — or the other, when the turn reached
                //the end and switched it off
                Game.RebuildPage(this, () => by > 0
                    ? (_nextArrow.Enabled ? _nextArrow : _previousArrow)
                    : (_previousArrow.Enabled ? _previousArrow : _nextArrow));
            }

            ShowPlayer();
        }

        internal override void NavFocusChanged(Button focused) => _focused = focused;

        /// <summary>
        /// The cursor arrives on ▶, as Help's arrives on Next — page one's, where About opens — and on Play on the player's
        /// page, the thing that page is for, when About is opened there (<c>about=&lt;n&gt;</c>); on a last page with no
        /// player, where ▶ is off, it would be ◀. A turn places it itself (<see cref="Update"/>).
        /// </summary>
        internal override Button NavArrival => _play ?? (_nextArrow != null && _nextArrow.Enabled ? _nextArrow : _previousArrow);

        /// <summary>
        /// Left or right on the arrow keys, the D-pad or the stick turns the page — except across a row of two entries, the
        /// player's Play and Next and the two logos (#1399): from the left one rightwards and from the right one leftwards the
        /// page declines, and the host walks the row (#805). Past the row's ends it turns as anywhere else, so the arrow keys,
        /// which have no shoulders, turn back from the row: left from Play is the page before. Right from Next asks for a page
        /// after the last, which is nothing.
        /// </summary>
        internal override bool PageSideways(int direction)
        {
            bool acrossTheRow = _focused != null
                && ((_focused == _rowLeft && direction > 0) || (_focused == _rowRight && direction < 0));

            return !acrossTheRow && Turn(direction);
        }

        /// <summary>The pad's shoulders turn the page from anywhere on it, the player's row included.</summary>
        internal override bool ShoulderTurn(int direction) => Turn(direction);

        internal override void Refresh()
        {
            //A rebuilt tree starts at its authored defaults, so the labels are written again whatever they said
            _shownState = -1;
            ShowPlayer();
        }

        /// <summary>
        /// The piece stops when the page is left: the easter egg belongs to the page, and the game's own music,
        /// which stepped aside for it, comes back (see <see cref="GameMusic.Yielding"/>). Turning to another of About's
        /// pages is not leaving it, so a piece goes on playing under the text.
        /// </summary>
        public override void Leave()
        {
            Game.Jukebox?.Stop();
            base.Leave();
        }

        private void ShowPlayer()
        {
            ProceduralJukebox jukebox = Game.Jukebox;
            if (jukebox == null || _pieceLabel == null || _playGlyph == null) return;

            int action = jukebox.IsComposing ? 1 : jukebox.IsPlaying ? 2 : jukebox.HoldsPiece ? 3 : 0;
            int state = jukebox.PieceNumber * 4 + action;

            if (state == _shownState) return;
            _shownState = state;

            _pieceLabel.Text = PieceText(jukebox);

            //Pause while it sounds, play otherwise (resume is play again). While a piece is still being composed the
            //button cannot act yet (ProceduralJukebox.PlayPause waits for the render), so it shows play in the aside
            //grey - the words "Composing..." it used to say were the one state a symbol has to show by tone
            _playGlyph.Shape = action == 2 ? MediaGlyph.Symbol.Pause : MediaGlyph.Symbol.Play;
            _playGlyph.Tint = action == 1 ? BS3DGame.MENU_TEXT_DIM : BS3DGame.MENU_TEXT;
        }

        private static string PieceText(ProceduralJukebox jukebox) =>
            $"{jukebox.PieceName} · {jukebox.PieceNumber} / {ProceduralJukebox.PieceCount}";
    }
}
