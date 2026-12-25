using FontStashSharp;
using FontStashSharp.RichText;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using Prazsky.BS3D.Scoring;
using Prazsky.Core.Screens;
using System;
using System.Collections.Generic;
using Label = Myra.Graphics2D.UI.Label;

namespace BS3D.Screens
{
    /// <summary>
    /// One of the game's Myra screens on the <see cref="ScreenManager"/>'s stack: the splash, the main menu,
    /// the level picker, the pause menu, settings, the scene picker, about, the end-of-level result.
    /// <para>
    /// <b>What the stack buys here is the relationships, not the swapping.</b> Settings opened from a pause
    /// used to return to the pause because the code asked <c>_state == Paused</c>, and it dimmed the frame for
    /// the same reason — the screen had to work out where it had come from. On a stack it does not have to:
    /// the pause is literally underneath it, so backing out is a pop and "am I over a stopped game" is a
    /// question about the stack rather than about a state enum somewhere else.
    /// </para>
    /// <para>
    /// The play loop is a screen too now (<see cref="GameplayScreen"/>, #65), and the two flags below are
    /// what the whole stack was built for: every page shows the world behind it — the orbiting scene, or a
    /// stopped game — so it draws what is underneath; and whether what is underneath still <i>runs</i> is
    /// exactly whether that is a scene or a game.
    /// </para>
    /// </summary>
    internal abstract partial class MenuPage : Screen, IFrameBlurSource
    {
        protected readonly BS3DGame Game;

        /// <summary>
        /// Always: a menu page is an overlay, never the whole picture. The front end shows the scene turning
        /// behind it, and a pause shows the game it stopped — the manager goes on drawing down the stack.
        /// </summary>
        public override bool DrawsUnderlying => true;

        /// <summary>
        /// Whether what is underneath keeps running, and the stack itself answers: over the front end's
        /// backdrop the scene goes on turning, while any page over a <see cref="GameplayScreen"/> — the
        /// pause, settings opened over it — freezes it. This is the case the flag exists for: a pause has to
        /// <i>draw</i> the game it stopped while stopping it <i>updating</i>.
        /// <para>
        /// <see cref="ResultPage"/> overrides it back to true (#241), and so does the campaign's finale in front of it
        /// (<see cref="CampaignFinalePage"/>, #880): a level that has ended is not a level put down, and the arena has to
        /// go on living behind the numbers and the lettering.
        /// </para>
        /// </summary>
        public override bool UpdatesUnderlying => Manager != null && !Manager.Contains<GameplayScreen>();

        /// <summary>
        /// The shared menu frame — the pointer, Escape and the display hotkeys, the pad navigation — is the
        /// host's, and exactly one page a frame asks for it: the one the player is actually on. A page under
        /// another (the pause under settings) still updates, but its input has been taken over.
        /// </summary>
        public override void Update(GameTime gameTime)
        {
            if (IsActive) Game.UpdateMenuChrome(gameTime);
        }

        private Widget _root;
        private int _builtForLayout = -1;

        /// <summary>
        /// This page's share of the interface scale (#1052), 1 until it is found not to fit: on a screen that draws the
        /// interface larger (<see cref="BS3DGame.UiScale"/>) a page taller than the screen is laid out smaller, by as much as
        /// it needs and no more (<c>BS3DGame.FitPage</c>), for the viewport it was found for.
        /// </summary>
        internal float LayoutFit = 1f;

        /// <summary>The viewport <see cref="LayoutFit"/> was found for; another one finds it again.</summary>
        internal Point LayoutFitFor;

        /// <summary>
        /// How much of its content this page's scrollers that must not scroll cut off as built (#1052, the picker's chapter
        /// of tiles): a scroller bounded by the screen reads as fitting when Myra measures it, so its cut is added to the
        /// page's height when <c>BS3DGame.FitPage</c> asks whether the page fits.
        /// </summary>
        internal int ScrollShortfall;

        /// <summary>
        /// The scrollers of this page's tree that must show their whole content, with the content's own height (#1052): once
        /// the page is found to fit with all of it, each is let out to that height (<c>BS3DGame.FitPage</c>), since the bound
        /// a scroller takes from a fixed reserve of design units overstates what stands round it on a larger interface.
        /// </summary>
        internal readonly System.Collections.Generic.List<(ScrollViewer Scroller, int Natural)> MustFitScrollers = new();

        /// <summary>
        /// The width this page needs at the layout in force, where its widgets stand side by side in a way a measure does not
        /// sum (a panel's children overlap); 0 for none. <c>BS3DGame.FitPage</c> brings a page down to fit it as it does a
        /// height (#1052).
        /// </summary>
        internal virtual int RequiredWidth => 0;

        /// <summary>
        /// Whether a page with a layout of its own for the screen's width builds it (#1153): on an enlarged interface
        /// (<see cref="BS3DGame.UiScale"/> over 1, a phone's) whose screen is wide enough (<see cref="WideMenuLayout.MIN_ASPECT"/>).
        /// The Scene grid, the Jukebox's three columns, About's and High Scores' rail: each is wider than a stacked page, so a
        /// page that builds one states its width (<see cref="RequiredWidth"/>, <see cref="UnboundedWidth"/>) and
        /// <c>BS3DGame.FitPage</c> brings it inside the screen. Read when the tree is built and kept with it, so what the page
        /// does later (a highlight, a refill) answers to the tree that is up.
        /// </summary>
        protected bool UsesTheWidth
        {
            get
            {
                Microsoft.Xna.Framework.Graphics.Viewport viewport = Game.GraphicsDevice.Viewport;
                return Game.UiScale > 1f && WideMenuLayout.WideEnough(viewport.Width, viewport.Height);
            }
        }

        /// <summary>
        /// The width <paramref name="widget"/> takes laid out with no bound, its margin and padding counted (#1153): what a page
        /// built to the screen's width states as its <see cref="RequiredWidth"/>, measured off the tree so the figure is the
        /// one drawn. <c>FitPage</c> reads a page's measured height and this width, never the measure's width.
        /// </summary>
        protected static int UnboundedWidth(Widget widget) => widget.Measure(new Point(int.MaxValue / 2, int.MaxValue / 2)).X;

        protected MenuPage(BS3DGame game) => Game = game;

        /// <summary>
        /// The widget tree, built on demand and rebuilt when the viewport has changed size enough to matter.
        /// <para>
        /// Lazy rather than eager: every size is a 2160p design figure resolved at build time (see
        /// <see cref="BS3DGame.MenuLayoutGeneration"/>), so a resize invalidates every page — but a page the
        /// player never opens never builds a tree at all, where the old code rebuilt all seven on every step
        /// of a window drag.
        /// </para>
        /// </summary>
        internal Widget Root
        {
            get
            {
                if (_root != null && _builtForLayout == Game.MenuLayoutGeneration) return _root;

                _builtForLayout = Game.MenuLayoutGeneration;
                ScrollShortfall = 0;
                MustFitScrollers.Clear();
                _tallPart = null;
                _tallParent = null;
                _tallScroller = null;
                Game.PageBuilding = this;
                try
                {
                    _root = BuildTree();
                }
                finally
                {
                    Game.PageBuilding = null;
                }

                //A fresh tree starts at its authored defaults, and everything the page writes onto it — the
                //resume entry, the setting values, the marked scene, the score — was written onto the tree
                //that has just been thrown away
                Refresh();

                return _root;
            }
        }

        /// <summary>Whether this page's tree has been built at least once — what a testing lever waits for (#548).</summary>
        internal bool IsBuilt => _root != null;

        /// <summary>Builds this page's widgets at the current layout size. Called again after a resize.</summary>
        protected abstract Widget BuildTree();

        /// <summary>
        /// Throws this page's tree away, so the next read of <see cref="Root"/> builds it again (#427). For a
        /// page whose <b>content</b> changes and not only its size — the Help screen, which is several pages
        /// behind one menu entry and swaps which of them it is showing.
        /// <para>
        /// It goes through the same door a resize does rather than round it: the rebuild re-runs
        /// <see cref="Refresh"/> and re-collects the pad's navigation entries, which a page that merely
        /// hid and showed widgets would have to do for itself and would eventually forget.
        /// </para>
        /// </summary>
        protected void InvalidateTree() => _builtForLayout = -1;

        /// <summary>
        /// Whether Escape and the pad's B leave this page. False where there is nowhere to go back <i>to</i>:
        /// the main menu (quitting is an entry, and a front end that closes on a tapped key closes by
        /// accident) and the result screen (the level has already ended, so "back one level" means nothing).
        /// </summary>
        internal virtual bool CanGoBack => true;

        /// <summary>
        /// Re-reads everything that has to agree with the game's state — whether there is a session to resume,
        /// what each setting says, which scene is marked, the score just earned. Called when the page becomes
        /// the active one, because that is the only time it can change while nobody is looking at it, and
        /// again whenever the tree is rebuilt.
        /// </summary>
        internal virtual void Refresh() { }

        /// <summary>
        /// The pad/arrow focus cursor has moved onto <paramref name="focused"/> (null: it went down — the
        /// pointer is driving, whose hover the page's own events see). Raised by the host's
        /// <c>ApplyNavHighlight</c>, for the page that presents the focused entry somewhere other than on the
        /// entry itself — the level picker's detail line (#91). Most pages need nothing here.
        /// </summary>
        internal virtual void NavFocusChanged(Button focused) { }

        /// <summary>
        /// The entry the pad's and the arrow keys' cursor arrives on when the page comes up with the cursor already
        /// showing (#740), or null for the top entry. The host reveals it once the page is laid out, scrolling a list
        /// to it if need be.
        /// </summary>
        internal virtual Button NavArrival => null;

        /// <summary>
        /// The mouse wheel turned by <paramref name="delta"/> notches this frame while this page is the active
        /// one (#352, #517) — positive away from the player, negative towards them, the raw
        /// <c>MouseState.ScrollWheelValue</c> delta rather than a sign alone, in case a future page ever wants
        /// to weight a fast flick against a slow one. Called from <c>BS3DGame.UpdateMenuChrome</c>, which holds
        /// it to the same <c>EdgeInputAllowed</c> gate every other edge input here already answers to — a wheel
        /// notch that landed the instant before a refocus must not fire twice. Most pages need nothing here.
        /// </summary>
        internal virtual void OnScrollWheel(int delta) { }

        /// <summary>
        /// The pad's right stick (<paramref name="stick"/>, up positive, zero inside its dead zone) and Page Up/Page
        /// Down this frame (<paramref name="pageSteps"/>, down positive) while this page is the active one — for a
        /// page whose scroller holds text rather than entries, which the focus cursor has nothing in to walk to
        /// (#606, the Help pages). Most pages need nothing here.
        /// </summary>
        internal virtual void OnScrollAxis(float stick, int pageSteps, float elapsed) { }

        /// <summary>
        /// Left or right on the arrow keys, the D-pad or the left stick (−1 / +1) — <b>the page's own axis</b>,
        /// where up and down are always the focus cursor's (on a <see cref="PadWalksGrid"/> page the pad's left and right
        /// are the cursor's too, #848, and only the arrow keys and the shoulders reach this). Six pages claim it: the level picker turns to the
        /// previous or next chapter (#273), Help to its previous or next tab (#606, #857), Settings to its previous or
        /// next tab (#686), High Scores to its previous or next chapter (#685), a level's online boards to their previous
        /// or next ranks (#799) and About to its previous or next page (#807).
        /// Raised by the host's <c>UpdateMenuNavigation</c> with the same fire-once-then-walk treatment a held direction gets
        /// on the other axis. The pad's shoulder buttons, one press a page, reach the page through <see cref="ShoulderTurn"/>,
        /// which is this unless a page says otherwise.
        /// <para>
        /// Returns whether it acted, which is what decides whether the menu ticks: a page that ignores the axis
        /// — every page but those six — must not sound as though something moved, and neither must a picker whose set
        /// has one chapter to turn between. A page that declines leaves the press to the row the cursor stands in (#805).
        /// </para>
        /// </summary>
        internal virtual bool PageSideways(int direction) => false;

        /// <summary>
        /// The pad's left or right shoulder (−1 / +1), one press a page (#686): <see cref="PageSideways"/> by default, so a
        /// page that turns on the arrows turns on the shoulders alike. About's player page is the one that tells them apart
        /// (#807): its arrows walk Play and Next and turn the page only past the row's ends, and its shoulders turn the page
        /// from anywhere.
        /// Returns whether it acted, as <see cref="PageSideways"/> does.
        /// </summary>
        internal virtual bool ShoulderTurn(int direction) => PageSideways(direction);

        /// <summary>
        /// Whether this page draws something into the frame's sharp foreground layer this frame (#856) — the layer the
        /// host composites over everything, the UI included, at the end of its Draw (#242, the cup's and the confetti's):
        /// Help's live balls beside their entries. Asked by the host every frame a page is up; a page that presents is
        /// drawn through <see cref="DrawForeground"/> and keeps the layer allocated (<c>BS3DGame.BeginSceneDraw</c>'s
        /// release count).
        /// </summary>
        internal virtual bool PresentsForeground => false;

        /// <summary>
        /// The back-buffer rectangle the page's foreground is cut to (#856): what it drew outside it is erased before the
        /// composite, so a ball beside an entry scrolled past a frame's edge is clipped as its text is. Empty for no cut.
        /// </summary>
        internal virtual Rectangle ForegroundClip => Rectangle.Empty;

        /// <summary>
        /// Draws the page's foreground (#856). The host has bound the layer and cleared it transparent with its own depth,
        /// stated opaque, depth-tested, counter-clockwise states and restores its own afterwards; on the Potato path, which
        /// has no layer, it is the back buffer after the desktop, on a cleared depth buffer, and nothing is cut.
        /// </summary>
        internal virtual void DrawForeground() { }

        /// <summary>
        /// Draws what the page writes over its own foreground (#827), after the host has composited the layer over everything:
        /// the Top Players' names on the podium's steps, which would otherwise stand under it. Into the host's overlay batch,
        /// which the page begins and ends; asked only of a page that <see cref="PresentsForeground"/>.
        /// </summary>
        internal virtual void DrawOverForeground() { }

        /// <summary>
        /// Draws what the page puts <b>over</b> its own tree (#926), into the host's overlay batch after the desktop has been laid out and
        /// drawn and before the focus prompt: the result page's "NEW BEST", whose rainbow fill is a colour that changes across each letter,
        /// which a Myra label cannot draw, and whose bounce overshoots the lines around it on purpose. Asked every frame the page is the active
        /// one; a page that draws nothing leaves it alone. The positions to draw at are the tree's own (<c>Widget.ToGlobal</c> of a widget's
        /// <c>ActualBounds</c>), which are laid out by then.
        /// </summary>
        internal virtual void DrawOverUi() { }

        /// <summary>
        /// Whether this page is laid out as a grid the pad walks in the direction pressed (#848): the D-pad and the left
        /// stick move the focus cursor to the entry beside, above or below it, and its left and right are the cursor's,
        /// not <see cref="PageSideways"/>' (the shoulders still turn the page). The arrow keys keep walking the list in
        /// order and turning the page. The level picker, where the owner, pad in hand, expected "down" to light the
        /// level under the lit one and found the D-pad turning chapters the prompts gave to LB and RB.
        /// </summary>
        internal virtual bool PadWalksGrid => false;

        /// <summary>
        /// Whether this page has taken the keyboard to type into (#548) — the settings page while a nickname is
        /// being typed. While it has, the host's menu frame reads no key of its own: no Escape back, no arrow walk,
        /// no Enter activation — a Space, an arrow or a letter is the page's, and it arrives through
        /// <see cref="OnTextInput"/>. The pad's A and B still come, through <see cref="TypingButtons"/>, and on Android the
        /// system's back gesture as B.
        /// </summary>
        internal virtual bool CapturesKeyboard => false;

        /// <summary>
        /// A character the window typed, handed to the active page while <see cref="CapturesKeyboard"/> (#548).
        /// Enter, Escape and Backspace arrive here as the characters Windows sends for them.
        /// </summary>
        internal virtual void OnTextInput(char character) { }

        /// <summary>
        /// What a phone's text dialog asks while this page has the keyboard (#1052): its title, a line under it, and the text
        /// it opens on (what is typed so far). <see cref="PhoneTyping"/> hands the answer to <see cref="TakeTypedText"/>.
        /// </summary>
        internal virtual (string Title, string Description, string Text) TypingDialog => ("", "", "");

        /// <summary>
        /// A phone's text dialog's answer (#1052): the field's whole text in place of what was typed, by the same rule of what
        /// a key may put in, as one edit and one <see cref="Refresh"/> (#1141). Then the page's Enter through
        /// <see cref="OnTextInput"/> where OK means it (<see cref="TypingDialogEnters"/>). ⚠ Not typed key by key: that took
        /// 2000 backspaces to clear the field and then each character, a refresh every key, and on the note each re-laid the
        /// field and re-wrapped its hint - measured on the desktop's CPU, 0.7 s in the frame the dialog answered for a note of
        /// 100 characters and 1.3 s for 1000, where one edit takes under a millisecond.
        /// </summary>
        internal virtual void TakeTypedText(string text) { }

        /// <summary>
        /// Whether the dialog's OK is the page's Enter (#1052): a nickname is kept by it; a note is not sent by it, since its
        /// page still offers the screenshot and Send.
        /// </summary>
        internal virtual bool TypingDialogEnters => true;

        /// <summary>
        /// Whether the dialog's Cancel is the page's Esc (#1182): on the nickname plate it dismisses the plate and on the
        /// Settings row it keeps the name there was, which is what a cancel means there; the note's Esc leaves the page, so
        /// there a cancel leaves the page and its text as they were before the dialog opened (<see cref="PhoneTyping"/>), and
        /// the page's own Back, the pad's B or the system's back gesture leaves it.
        /// </summary>
        internal virtual bool TypingDialogEscapes => true;

        /// <summary>The widget the typed text shows in (#1052): a finger on it opens the phone's text dialog again.</summary>
        internal virtual Widget TypingField => null;

        /// <summary>
        /// The pad's A (<paramref name="keep"/>) and B (<paramref name="drop"/>) while the page is typing (#548); on Android the
        /// system's back gesture is B.
        /// </summary>
        internal virtual void TypingButtons(bool keep, bool drop) { }

        /// <summary>
        /// Whether the page has stepped out of the way of something playing over the frame (#861: the Scene page while the
        /// scene's own tour flies). The host then draws none of it — the focus prompt (#799) included, which the host draws
        /// itself and which hiding the page's plate left standing — feeds Myra nothing, and hands the page no walk, no Enter,
        /// no wheel and no Back: a press of a skip key goes to <see cref="SkipPressed"/>, so the press that skips cannot also
        /// choose the entry the cursor stood on. The display keys still work. The click is disarmed on the frame the page is
        /// drawn again, as for a page that has just arrived, until the button is seen up.
        /// </summary>
        internal virtual bool StandsAside => false;

        /// <summary>
        /// A skip key while the page <see cref="StandsAside"/> (#861): Space, Enter, Escape, the left button, or the pad's A,
        /// B or right trigger — the takeover's own skips (Space, the click, A and the trigger) and the menu's yes and back.
        /// </summary>
        internal virtual void SkipPressed() { }

        /// <summary>What the page draws instead of itself while it <see cref="StandsAside"/> (#861), into the host's overlay
        /// batch after the frame: the Scene page's skip hint.</summary>
        internal virtual void DrawAside() { }

        /// <summary>
        /// The brush a <b>resting</b> entry on this page is painted with — the one the host's
        /// <c>ApplyNavHighlight</c> rests every unfocused entry to. It has to be asked here rather than assumed,
        /// because that highlight repaints each entry's background every pass and would otherwise paint the one
        /// shared grey over any page that wanted something else. The front end overrides it to a light
        /// black slab, since the scene behind its entries is what those pages show (#1397), where every other page keeps
        /// <see cref="BS3DGame.MENU_BUTTON_BRUSH"/>, the slab a control needs to read as one on a plate.
        /// </summary>
        internal virtual IBrush EntryRestBrush => BS3DGame.MENU_BUTTON_BRUSH;

        /// <summary>
        /// The brush <b>this</b> resting entry is painted with (#898), where <see cref="EntryRestBrush"/> is the page's one.
        /// <c>ApplyNavHighlight</c> asks it of every unfocused entry on each pass, because a page that tints its entries
        /// one by one (the High Scores page's rows of levels the player has not finished) would otherwise have every tint
        /// painted over with the page-wide rest the moment the pad or the pointer moved. The default is the page's
        /// <see cref="EntryRestBrush"/>, so no other page changes. It runs on a change of focus or of entries, never per
        /// frame, and must answer with a brush built once (a static, or one the page holds): no allocation here.
        /// </summary>
        internal virtual IBrush EntryRestBrushFor(Button entry) => EntryRestBrush;

        /// <summary>
        /// Whether the focus cursor's A or Enter stands just past an entry's slab instead of at its inner edge: the main menu and
        /// Extras, whose slabs are cut to their longest words (#1397, <see cref="FrontColumn"/>) and have no room for it there.
        /// </summary>
        internal virtual bool PromptBesideEntries => false;

        /// <summary>
        /// How much of the game's 3D logo stands over the scene while this page is on top, from 0 (none of it) to 1 (whole),
        /// read by <c>BackdropScreen.DrawWordmark</c> every frame. None, except on the pages that wear the front end's own
        /// composition, entries off the bottom-left inset straight over the scene: the main menu and Extras (#1432), which
        /// answer 1, and the splash, under which the logo grows in as the picture leaves. A further page of that composition
        /// keeps the logo by overriding this in one line. <c>TitleLogoPagesTests</c> lists every page, so a new one is
        /// decided there too.
        /// </summary>
        internal virtual float WordmarkPresence => 0f;

        /// <summary>
        /// Whether <paramref name="entry"/> is the page's primary action (#1305), the one that rests on the light primary slab
        /// under dark type: <c>ApplyNavHighlight</c> rests and lifts it in the primary brushes instead of the page's, and the
        /// focus prompt is drawn on it in the dark type's colour. The result page's leading way on; false everywhere else.
        /// </summary>
        internal virtual bool IsPrimaryEntry(Button entry) => false;

        /// <summary>
        /// Whether this page dims the frame behind it. A pause dims hard, because what is behind it is a
        /// stopped game; the front end does not dim at all, because the rotating scene is the point of that
        /// screen. A page shared between the two — settings, scene, about — asks the <b>stack</b> whether a
        /// pause is underneath it, which is the question it was really asking all along.
        /// </summary>
        internal virtual bool DimsFrame => Manager != null && Manager.Contains<PausePage>();

        /// <summary>
        /// How far the scene behind this page has gone <b>out of focus</b>, 0–1 — the frame's own defocus,
        /// mixed in by the tonemap (<see cref="Prazsky.Core.Render.PostProcessPipeline.Resolve"/>). Two pages
        /// answer with something: the result screen, which lets the arena go soft a few seconds after a level
        /// ends, and the pause, which does it at once (#178).
        /// <para>
        /// The default is <b>the pause's own answer if a pause is underneath</b> — the shape
        /// <see cref="DimsFrame"/> already uses, and the same question: Settings or the scene picker opened
        /// from a pause is still standing over a stopped game, and a frame that snapped back into focus as
        /// the panel opened would undo the point of blurring it. It reads the pause's ramp rather than a flat
        /// 1 so that opening a panel <i>during</i> that third of a second does not skip it.
        /// </para>
        /// <para>
        /// <b>And the result page's, if one is underneath</b> (#1304): its offer to turn online scores on opens Settings over it,
        /// and the arena it had let go soft came back sharp behind the panel. Its ramp is frozen while covered, since a page over
        /// a session stops the page updating, so it holds where the page left it.
        /// </para>
        /// <para>
        /// Asked of the <b>active</b> screen only, at resolve time. That is why the two ramps that exist are
        /// clocked the way they are: the result screen is the only screen still updating while it is up, and
        /// the pause is stamped against the wall clock precisely because a panel over it stops it updating.
        /// </para>
        /// </summary>
        internal virtual float FrameBlur =>
            Manager?.Find<PausePage>()?.FrameBlur ?? Manager?.Find<ResultPage>()?.FrameBlur ?? 0f;

        //The IFrameBlurSource surface: a page's blur is the virtual above, and a page always blurs the
        //whole frame alike — the periphery-only shape is the session's (see GameplayScreen's own answer)
        float IFrameBlurSource.FrameBlur => FrameBlur;
        float IFrameBlurSource.FrameBlurFocus => 0f;

        /// <summary>
        /// Putting the tree into the shared Myra desktop is done here, on <see cref="Screen.CoveredChanged"/>
        /// alone, and that is enough for every transition: the manager raises it on whichever page ends up on
        /// top after a frame's pushes and pops have been applied, so a push, a pop, a replace and a reset all
        /// arrive through the one path. There is one desktop and it holds one root, so only the top page's
        /// tree is ever in it.
        /// </summary>
        public override void CoveredChanged() => Game.ShowPage(this);

        #region The shared look, forwarded so a page's own build reads as its own

        //Every page is built out of the same handful of pieces, and they live on BS3DGame because the fonts,
        //the layout scale and the palette are the frame's rather than any one page's. Forwarding them here is
        //what lets a page's BuildTree read as a description of that page instead of as calls through a host.

        protected int Scaled(int designUnits) => Game.Scaled(designUnits);

        protected Thickness ScaledThickness(int horizontal, int vertical) => Game.ScaledThickness(horizontal, vertical);

        protected Thickness ScaledThickness(int left, int top, int right, int bottom) =>
            Game.ScaledThickness(left, top, right, bottom);

        protected Button MenuButton(string text, Action onClick) => Game.MenuButton(text, onClick);

        protected Button MenuButton(string text, Action onClick, out Label label) => Game.MenuButton(text, onClick, out label);

        protected Button MenuButton(Widget content, Action onClick) => Game.MenuButton(content, onClick);

        /// <summary>
        /// A link (#1399): <paramref name="link"/>'s words underlined with the arrow that leaves the game, a menu entry the
        /// pointer, the pad, the arrow keys and a finger reach as they reach a button, opening its address in the browser
        /// (<see cref="BS3DGame.OpenAddress"/>). For a page's entry that leaves the game; what acts in it is a button.
        /// Standing on its own, centred, with its slab's reach for its padding.
        /// </summary>
        protected MenuLink Link(PageLink link) => Game.MenuLink(link, picture: null, pictureGap: 0);

        /// <summary>A picture that is a link (#1399), its address in words under it <paramref name="gap"/> pixels down: the two are one entry.</summary>
        protected MenuLink PictureLink(PageLink link, Widget picture, int gap) => Game.MenuLink(link, picture, gap);

        /// <summary>
        /// A link in a line of text (#1399), such as a fact list's: it takes the line's own height and starts where the text
        /// would, so a page with no height to spare is no taller for it. What it is pressed on reaches past the words by its
        /// padding, which a margin as far the other way takes out of the layout; on the phone layout by as much as makes it a
        /// touch target tall (<see cref="PHONE_TARGET"/>).
        /// </summary>
        protected MenuLink LinkInLine(PageLink link)
        {
            MenuLink entry = Link(link);
            entry.HorizontalAlignment = HorizontalAlignment.Left;
            entry.VerticalAlignment = VerticalAlignment.Top;

            int reach = entry.SlabReach.Y;
            if (PhoneLayout) reach = Math.Max(reach, (Scaled(PHONE_TARGET) - FontSmall.LineHeight + 1) / 2);

            entry.Padding = new Thickness(entry.SlabReach.X, reach);
            entry.Margin = new Thickness(-entry.SlabReach.X, -reach);
            return entry;
        }

        /// <summary>A prompt (#799): what a pad player and a keyboard player press, drawn for whichever hand is on the menus.</summary>
        protected PromptGlyph Prompt(string pad, string keys) => Game.Prompt(pad, keys);

        /// <summary>
        /// A worded button with its prompt at one end of the slab (#799) - see <c>BS3DGame.MenuButton</c>'s prompted form.
        /// </summary>
        protected Button MenuButton(string text, Action onClick, PromptGlyph prompt, HorizontalAlignment side) =>
            Game.MenuButton(text, onClick, prompt, side, out _);

        /// <summary>
        /// What turns a page, standing beside the entry that turns it rather than in it (#799): LB or ← beside Previous, RB
        /// or → beside Next, dimmed with the entry when there is no page that way.
        /// </summary>
        protected PromptGlyph PageTurnPrompt(string pad, string keys, Widget entry)
        {
            PromptGlyph prompt = Prompt(pad, keys);
            prompt.StandsFor = entry;
            return prompt;
        }

        /// <summary>Between a page-turn arrow's slab and the shoulder under it, in design units.</summary>
        private const int ARROW_SHOULDER_GAP = 10;

        /// <summary>
        /// A page-turn arrow with the pad's shoulder that turns it drawn under its slab (#848): the owner's answer, the
        /// button glyph in or under the arrow's plate so it reads as that arrow's key. <b>No key for the keyboard</b>
        /// (the owner, 2026-10-12): an arrow key beside an arrow only repeated it. The glyph keeps its place while the
        /// keyboard is the hand, drawing nothing, so nothing moves when the hand changes; it dims with an arrow that has
        /// nowhere to go. Stacked from the top, so a row aligned to its top keeps the slab level with what stands beside it.
        /// </summary>
        protected Widget ArrowWithShoulder(Button arrow, string shoulder) => PageTurnUnder(arrow, shoulder, string.Empty);

        /// <summary>
        /// A page-turn entry with what turns it drawn under it (#848): <see cref="ArrowWithShoulder"/>'s layout for an entry
        /// that is a word rather than an arrow — the level boards' Previous and Next, too narrow to carry a shoulder's pill
        /// beside their word inside them — where the arrow keys repeat nothing and keep their prompt.
        /// </summary>
        protected Widget PageTurnUnder(Button entry, string pad, string keys)
        {
            VerticalStackPanel stack = new()
            {
                Spacing = Scaled(ARROW_SHOULDER_GAP),
                VerticalAlignment = VerticalAlignment.Top,
            };

            stack.Widgets.Add(entry);

            PromptGlyph prompt = PageTurnPrompt(pad, keys, entry);
            prompt.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Widgets.Add(prompt);

            return stack;
        }

        /// <summary>
        /// The Back entry every sub-page ends on, with B and Escape on it (#799), the two presses that do what it does
        /// from anywhere on the page.
        /// </summary>
        protected Button BackButton() => BackButton("Back", GoBack);

        /// <summary>
        /// An entry that does what B and Escape do on this page, worded for it: the pause's Resume, the Quit confirm's
        /// Cancel (#799).
        /// </summary>
        protected Button BackButton(string text, Action onClick) =>
            MenuButton(text, onClick, Prompt(PromptGlyph.PAD_B, PromptGlyph.KEY_ESCAPE), HorizontalAlignment.Left);

        /// <summary>
        /// A media symbol (#784) sized to stand in for a word on a menu button: the display face's cap height in a widget
        /// as tall as the face's line, so the button keeps a worded one's height.
        /// </summary>
        protected MediaGlyph ButtonGlyph(MediaGlyph.Symbol symbol) =>
            new(symbol, (int)MathF.Round(FontBody.LineHeight * ANTON_CAP_OF_LINE), FontBody.LineHeight);

        /// <summary>
        /// The height of a display-face font's capitals in pixels (Anton's, off its own tables): what a drawn shape standing
        /// beside a word of that face is sized to so it reads at the word's weight. Measured on the level picker's heading
        /// at 3840×1600 (#847): 53 px, which is this.
        /// </summary>
        protected static int CapHeightOf(FontStashSharp.SpriteFontBase font) => (int)MathF.Round(font.LineHeight * ANTON_CAP_OF_LINE);

        /// <summary>
        /// The empty bands of a display-face line in pixels (Anton's, off its own tables, as <see cref="CapHeightOf"/>):
        /// above its capitals' tops, and below its baseline. A line's box holds both and its ink neither, so a stack whose gap
        /// is between boxes sets two lines of this face further apart than their gap says: the level picker's scene under
        /// its chapter's name is set by the gap their ink leaves instead (#1380).
        /// </summary>
        protected static float SpaceAboveCapsOf(FontStashSharp.SpriteFontBase font) => font.LineHeight * ANTON_ABOVE_CAPS_OF_LINE;

        /// <inheritdoc cref="SpaceAboveCapsOf"/>
        protected static float SpaceBelowBaselineOf(FontStashSharp.SpriteFontBase font) => font.LineHeight * ANTON_BELOW_BASELINE_OF_LINE;

        /// <summary>
        /// A checkbox (#816): a menu button around a <see cref="CheckGlyph"/> and the label beside it, so it is a member of
        /// the menu's button family in all but its content. The slab, the brushes the pad's focus swaps, the click sound,
        /// the pad's entry and #800's haptics all come with <see cref="MenuButton(Widget, Action)"/>. For a row with two
        /// states whose words would be On and Off; a row with more values, or two states of other names, keeps a button
        /// that cycles its words (<c>docs/game-shell/settings.md</c>, "Two kinds of control").
        /// </summary>
        /// <param name="text">What the tick says, beside the box; empty for a row whose caption already says it, and the
        /// label is then hidden until a page writes a qualifier into it.</param>
        protected Button CheckBox(string text, Action onClick, out CheckGlyph glyph, out Label label)
        {
            glyph = new CheckGlyph((int)MathF.Round(FontBody.LineHeight * ANTON_CAP_OF_LINE), FontBody.LineHeight);
            label = new Label
            {
                Text = text,
                Font = FontBody,
                TextColor = BS3DGame.MENU_TEXT,
                VerticalAlignment = VerticalAlignment.Center,
                Visible = !string.IsNullOrEmpty(text),
            };

            //The box a word's space from its label, both centred on the slab as a worded button's label is
            HorizontalStackPanel content = new()
            {
                Spacing = Scaled(CHECK_GAP),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            content.Widgets.Add(glyph);
            content.Widgets.Add(label);

            return MenuButton(content, onClick);
        }

        /// <summary>Between a checkbox's box and its label, in design units: about a space of the body face.</summary>
        private const int CHECK_GAP = 24;

        //Anton's capitals as a fraction of its line, off the face's own tables: sCapHeight 1760 units in a line of
        //ascent 2409 + descent 674 (no line gap). Taken of the line rather than the em, so it holds whichever of the two
        //FontStashSharp sizes a font by. The bands either side of the capitals are the rest of the line: the ascent over
        //the capitals' tops, and the descent under the baseline
        private const float ANTON_LINE = 2409f + 674f;
        private const float ANTON_CAP_OF_LINE = 1760f / ANTON_LINE;
        private const float ANTON_ABOVE_CAPS_OF_LINE = (2409f - 1760f) / ANTON_LINE;
        private const float ANTON_BELOW_BASELINE_OF_LINE = 674f / ANTON_LINE;

        protected Button FrontEndEntry(string text, Action onClick) => Game.FrontEndEntry(text, onClick);

        protected Button FrontEndEntry(string text, Action onClick, out Label label) =>
            Game.FrontEndEntry(text, onClick, out label);

        protected VerticalStackPanel MenuColumn() => Game.MenuColumn();

        /// <summary>
        /// Whether this page is laid out for a screen held close (#1151): the enlarged interface (<see cref="BS3DGame.UiScale"/>
        /// over 1, a phone), where the width is plentiful and the height is not, so a page with tabs stands them down a side
        /// rail (<see cref="TabRow"/>'s rail, <see cref="RailPage"/>) and sets its reading across the width rather than
        /// scrolling it. Only a phone, and the desktop's <c>inches=</c> emulation of one: Windows answers no physical height,
        /// so a monitor's pages are laid out exactly as they were.
        /// </summary>
        protected bool PhoneLayout => Game.UiScale > 1f;

        /// <summary>
        /// Whether the page's copy calls the machine a phone (and a tap what stops a run): a phone, or the desktop's emulation of
        /// one (<see cref="PhoneLayout"/>). The benchmark's page (#1183, <see cref="BenchmarkConsent"/>) and the privacy list
        /// the About and Settings pages show (<see cref="Online.OnlineScores.PrivacyList"/>) read it, so they never name
        /// different machines.
        /// </summary>
        protected bool PhoneWords => BS3DGame.OnPhone || PhoneLayout;

        /// <summary>
        /// The height of a touch target on the phone layout (#1151), in design units: 9 mm on the X300 Ultra at the menus'
        /// fit there (a unit is 0.044 mm at the front end's 1.33×), the size a fingertip hits without looking twice. A
        /// Settings row and its − and + are this tall, and every button handed to <see cref="PhoneTarget"/>.
        /// </summary>
        protected const int PHONE_TARGET = 206;

        /// <summary>
        /// <paramref name="button"/> made a touch target on the phone layout (#1181): <see cref="PHONE_TARGET"/> tall, about
        /// 9 mm on the X300 Ultra at the menus' fit, where a menu entry is about 6.3 mm; nothing on a monitor, whose entries
        /// keep their height. A button with a margin keeps it out of the height (Myra counts a margin inside an explicit
        /// height). The host's <c>[touch]</c> line says what every target on a page came out at in millimetres.
        /// </summary>
        protected T PhoneTarget<T>(T button) where T : Button
        {
            if (PhoneLayout) button.Height = Scaled(PHONE_TARGET) + button.Margin.Top + button.Margin.Bottom;
            return button;
        }

        /// <summary>
        /// A page of reading with its entries beside it rather than under it (#1184, the phone layout): every button
        /// <paramref name="column"/> holds is taken out of it, in its order, and stood in a column of its own right of the
        /// reading, each a touch target tall (<see cref="PhoneTarget"/>), the last at the foot. The reading keeps the column's
        /// whole height, so a page that used to stack its prose over its entries is half as tall. The entries stay in the
        /// order they were added after the reading, so the pad's walk is the one a stacked page has. The Benchmark page.
        /// </summary>
        protected HorizontalStackPanel EntriesBesideReading(VerticalStackPanel column)
        {
            VerticalStackPanel entries = MenuColumn();
            entries.VerticalAlignment = VerticalAlignment.Bottom;

            //One at a time, not by Clear: Myra detaches a removed child through a copy of the list that is current only while
            //no change is pending (JukeboxPage.FillTracks)
            for (int i = 0; i < column.Widgets.Count;)
            {
                if (column.Widgets[i] is Button entry)
                {
                    column.Widgets.RemoveAt(i);
                    entries.Widgets.Add(PhoneTarget(entry));
                }
                else i++;
            }

            column.VerticalAlignment = VerticalAlignment.Top;
            HorizontalStackPanel row = new()
            {
                Spacing = Scaled(WideMenuLayout.RAIL_GAP),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            row.Widgets.Add(column);
            row.Widgets.Add(entries);
            return row;
        }

        //The phone layout's plate (#1151): narrower insets than a monitor's, because the height is what a phone runs out of
        //and the rail and the reading fill the width
        private const int RAIL_PLATE_PADDING_X = 60, RAIL_PLATE_PADDING_Y = 40;

        //Between the rail and the page beside it, in design units
        private const int RAIL_GUTTER = 80;

        /// <summary>
        /// A page with its tabs down a side rail (#1151, the phone layout): <paramref name="rail"/> at the plate's left, Back at
        /// its foot, and <paramref name="content"/> (the heading and what the tabs show) beside it. The content is added to
        /// the tree first and the rail after it, so the pad's walk, which follows the order widgets were added, goes down the
        /// page's entries and ends on Back as it does on a monitor; a grid places them by column, not by that order.
        /// </summary>
        protected Widget RailPage(TabRow rail, Widget content)
        {
            Grid grid = new()
            {
                ColumnSpacing = Scaled(RAIL_GUTTER),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            grid.ColumnsProportions.Add(new Proportion(ProportionType.Auto));
            grid.ColumnsProportions.Add(new Proportion(ProportionType.Auto));
            grid.RowsProportions.Add(new Proportion(ProportionType.Auto));

            content.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(content, 1);
            grid.Widgets.Add(content);

            rail.Root.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(rail.Root, 0);
            grid.Widgets.Add(rail.Root);

            Panel plate = Plate(grid, prose: true);
            plate.Padding = ScaledThickness(RAIL_PLATE_PADDING_X, RAIL_PLATE_PADDING_Y);

            return ScreenRoot(plate);
        }

        /// <summary>
        /// How wide the content beside a rail may be, in pixels at the layout in force (#1151): what is left of
        /// <see cref="RAIL_ROOM"/> of the screen's width once the plate's insets, the rail and the gutter have theirs.
        /// </summary>
        protected int RailContentWidth(TabRow rail) =>
            (int)(Game.GraphicsDevice.Viewport.Width * RAIL_ROOM) - 2 * Scaled(RAIL_PLATE_PADDING_X) - rail.Width - Scaled(RAIL_GUTTER);

        /// <summary>
        /// The height the content beside a rail may take, in pixels at the layout in force (#1151): <see cref="RAIL_ROOM"/>
        /// of the screen's less the plate's insets, so a page that keeps to it is not brought down.
        /// </summary>
        protected int RailContentHeight => PhoneRoomHeight - 2 * Scaled(RAIL_PLATE_PADDING_Y);

        /// <summary>
        /// The height a page on the phone layout may take whole, plate and all, in pixels (#1182): <see cref="RAIL_ROOM"/> of
        /// the screen's, so a page that keeps to it is not brought down. What the note page's field grows into.
        /// </summary>
        protected int PhoneRoomHeight => (int)(Game.GraphicsDevice.Viewport.Height * RAIL_ROOM);

        /// <summary>
        /// The share of the screen's width and height a rail page takes (#1151): nearly all of it, the owner's "it is
        /// widescreen, so use the space at the sides too", and a hundredth under <c>FitPage</c>'s own room
        /// (<see cref="BS3DGame.FIT_ROOM"/>), so rounding in a font's size cannot tip a page that keeps to it over and have it
        /// brought down.
        /// </summary>
        private const float RAIL_ROOM = BS3DGame.FIT_ROOM - 0.01f;

        //The page's long part and the widget it stands in (#1052, ScrollsWhenTall), and the scroller it was put in once it was
        private Container _tallParent;
        private Widget _tallPart;
        private MenuScrollViewer _tallScroller;

        /// <summary>
        /// Names this page's long part (About's text, High Scores' rows), a child of <paramref name="parent"/>, as what scrolls
        /// on an enlarged interface where the page would not fit the screen at the menus' scale (#1052): put in a scroller a
        /// finger drags, as tall as the rest of the page leaves it, so the heading, the switches and Back stay the size the
        /// main menu's entries are rather than the whole page being drawn smaller (the owner: "as consistent as possible").
        /// Done by <c>BS3DGame.FitPage</c> (<see cref="ScrollTallPart"/>), which measures the page with this visit's content.
        /// A rebuilt tree names its part again unscrolled, so a page rebuilt where it stands (About's turn) is fitted again
        /// by <c>BS3DGame.RebuildPage</c> (#1139).
        /// </summary>
        protected void ScrollsWhenTall(Container parent, Widget part)
        {
            _tallParent = parent;
            _tallPart = part;
            _tallScroller = null;
        }

        /// <summary>
        /// Takes <paramref name="overrun"/> pixels off the page's height by scrolling its long part (#1052), keeping at least
        /// a few lines of it showing. False when the page has no such part or it can give no more.
        /// </summary>
        internal bool ScrollTallPart(int overrun)
        {
            if (_tallPart == null || overrun <= 0) return false;

            int floor = TALL_PART_FLOOR_LINES * FontSmall.LineHeight;
            if (_tallScroller == null)
            {
                int index = _tallParent.Widgets.IndexOf(_tallPart);
                if (index < 0) return false;

                int height = _tallPart.Measure(new Point(Game.GraphicsDevice.Viewport.Width, int.MaxValue / 2)).Y;
                if (height <= floor) return false;

                _tallParent.Widgets.RemoveAt(index);
                _tallScroller = new MenuScrollViewer
                {
                    Content = _tallPart,
                    ShowHorizontalScrollBar = false,
                    Height = Math.Max(floor, height - overrun),
                    HorizontalAlignment = _tallPart.HorizontalAlignment,
                    VerticalAlignment = VerticalAlignment.Top,
                };
                _tallParent.Widgets.Insert(index, _tallScroller);
                return true;
            }

            int now = _tallScroller.Height.GetValueOrDefault();
            if (now <= floor) return false;
            _tallScroller.Height = Math.Max(floor, now - overrun);
            return true;
        }

        //The least of a scrolled long part that stays showing, in lines of the small face
        private const int TALL_PART_FLOOR_LINES = 4;

        protected ScrollViewer MenuScroll(Widget content, int reservedDesignUnits, bool clearEdges = false, bool mustFit = false) =>
            Game.MenuScroll(content, reservedDesignUnits, clearEdges, mustFit);

        protected Label ScreenHeading(string text) => Game.ScreenHeading(text);

        /// <summary>
        /// The width a label with a fixed <see cref="Widget.Width"/> lays its text out to: Myra wraps at its
        /// <c>ActualBounds</c>, the width less its margin, border and padding. Not the width itself, even for a label
        /// with no side margin of its own: <see cref="ScaledThickness(int, int, int, int)"/> makes a zero a pixel
        /// (<c>Scaled</c> never returns less than 1), so the privacy note of 473 px laid its text out to 471, and a
        /// line <see cref="SpaceWrap"/> had measured at exactly 473 lost its last word to a line of its own (#769).
        /// </summary>
        protected static int LaidOutWidth(Label label) => label.Width.GetValueOrDefault()
            - label.Margin.Left - label.Margin.Right
            - label.BorderThickness.Left - label.BorderThickness.Right
            - label.Padding.Left - label.Padding.Right;

        /// <summary>
        /// A paragraph of running text (#806): the small face in the body grey, its lines chosen for the paragraph's
        /// shape (<see cref="SpaceWrap"/>), set at the prose leading, with <see cref="ParagraphGap"/> under it. One place
        /// for what a paragraph is, so the pages' paragraphs cannot drift apart again the way they did when each set its own
        /// face, colour and gap. <paramref name="width"/> is the column's: prose wider than <see cref="ProseMeasure"/> is a
        /// measure too long to read, so a page with a wider column sets its paragraphs at that instead ("Typesetting" in
        /// <c>docs/game-shell/menu-look.md</c>). Help is the one exception, set across its whole text width (#865).
        /// </summary>
        protected Label Paragraph(string text, int width) =>
            Prose(text, width, BS3DGame.MENU_TEXT_BODY, Game.ProseLeading, new Thickness(0, 0, 0, ParagraphGap));

        /// <summary>
        /// A paragraph that opens on a lead-in (#996): <paramref name="lead"/> run into its first line (<see cref="LeadIn"/>),
        /// so a player who reads only the leads down a page has its point. Set as <see cref="Paragraph(string, int)"/>
        /// otherwise, and no taller than it.
        /// </summary>
        protected Label Paragraph(string lead, string text, int width) => Paragraph(LeadIn(lead) + " " + text, width);

        /// <summary>
        /// A lead-in (#996): a few words in the display face's capitals and the loud white, the small face's size, with a
        /// little more than a space after them — the way a page's block says what it is about without a heading's line of
        /// its own. One label still: the face and the colour are FontStashSharp's own commands (<c>/f</c>, <c>/c</c>), the
        /// face reached by name (<see cref="BS3DGame.PROSE_FONT_LEAD"/>). The words are tied, so a lead never breaks.
        /// </summary>
        protected string LeadIn(string words) =>
            $"/f[{BS3DGame.PROSE_FONT_LEAD}]/c[{LOUD}]{words.ToUpperInvariant().Replace(' ', SpaceWrap.TIE)}/cd/fd/s[{Scaled(LEAD_GAP)}]";

        /// <summary>
        /// A strong word or phrase inside a sentence (#1001): the reading face's bold cut in the loud white, for the thing on
        /// the screen the sentence tells the player to look at. Each word is marked on its own, so the line breaks between
        /// them as between any words and every line the breaker measures carries its own commands.
        /// </summary>
        protected static string Strong(string words)
        {
            string[] parts = words.Split(' ');
            for (int i = 0; i < parts.Length; i++)
                parts[i] = $"/f[{BS3DGame.PROSE_FONT_STRONG}]/c[{LOUD}]{parts[i]}/cd/fd";

            return string.Join(" ", parts);
        }

        //The lead-in's and the strong word's colour, MENU_TEXT as FontStashSharp's colour command reads one (#RRGGBBAA)
        private static readonly string LOUD =
            $"#{BS3DGame.MENU_TEXT.R:X2}{BS3DGame.MENU_TEXT.G:X2}{BS3DGame.MENU_TEXT.B:X2}{BS3DGame.MENU_TEXT.A:X2}";

        //What a lead-in leaves after itself on top of the space, in design units: a third of the small face's em, so the
        //lead reads as a label for the sentence and not as its first words
        private const int LEAD_GAP = 16;

        /// <summary>
        /// An aside (#806): set as <see cref="Paragraph(string, int)"/> but in the dim grey — a caption over or under a block, a note
        /// beside the rows, what a field wants.
        /// </summary>
        protected Label Aside(string text, int width) =>
            Prose(text, width, BS3DGame.MENU_TEXT_DIM, Game.ProseLeading, new Thickness(0, 0, 0, ParagraphGap));

        /// <summary>
        /// A list of labelled facts (#1034), such as the online privacy list: each label in the text's own face, its bold
        /// cut, at the text's size and as written (#1154), flush right in a column as wide as the widest label, and what it
        /// says set as prose in the column beside it, which takes the rest of <paramref name="width"/>. The owner's verdict
        /// on the run-in lead-ins it replaced (#996) was Help's: a heading too small for its text, sitting oddly at the left,
        /// and a list short of the page's width; and on the display face's big capitals that followed, that the labels
        /// belong to the text beside them, in its face, only bold (#1154). A column of labels adds no line, as a heading on
        /// a line of its own would, and the 45 to 75 characters rule holds for the text's column, not the whole width.
        /// <para>
        /// Each label stands on its text's first baseline with nothing moved: Inter's regular and bold cuts share their
        /// vertical tables (ascent 1984, descent 494 of 2048 units, no line gap), so at one size their lines are the same
        /// height with the baseline at the same depth, and both stand at the top of their row. <c>FactListTests</c> holds
        /// the two faces to that; a label face of other metrics would need the text dropped by the ascents' difference.
        /// </para>
        /// </summary>
        /// <param name="color">The text's grey: <see cref="BS3DGame.MENU_TEXT_DIM"/> for an aside. The labels are the loud white.</param>
        /// <param name="last">A last row whose text is a link (#1399), as tall as a row of one line; null for none.</param>
        protected Grid FactList(IReadOnlyList<(string Label, string Text)> facts, int width, Color color, (string Label, PageLink Link)? last = null)
        {
            int gap = Scaled(FACT_COLUMN_GAP);

            //Measured as drawn: plain words, no commands, so the face's own measure is the label's width
            int labelWidth = 0;
            foreach ((string label, _) in facts)
                labelWidth = Math.Max(labelWidth, (int)MathF.Ceiling(FontStrong.MeasureString(label).X));
            if (last is { } measured)
                labelWidth = Math.Max(labelWidth, (int)MathF.Ceiling(FontStrong.MeasureString(measured.Label).X));

            int textWidth = width - labelWidth - gap;

            Grid list = new()
            {
                ColumnSpacing = gap,
                RowSpacing = ProseLeading + Scaled(FACT_SET_OFF),
                Width = width,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            };
            list.ColumnsProportions.Add(new Proportion(ProportionType.Pixels, labelWidth));
            list.ColumnsProportions.Add(new Proportion(ProportionType.Pixels, textWidth));

            for (int i = 0; i < facts.Count; i++)
            {
                Label text = Prose(facts[i].Text, textWidth, color, ProseLeading, new Thickness(0, 0, 0, 0));
                text.VerticalAlignment = VerticalAlignment.Top;
                AddFact(list, i, facts[i].Label, text);
            }

            if (last is { } row)
            {
                MenuLink entry = LinkInLine(row.Link);
                AddFact(list, facts.Count, row.Label, entry);

                //Myra asks a child for a press only inside its parent, so what a finger's reach takes under the last line has
                //to be the list's own. The phone layout has the room; a monitor's list stays as tall as its lines
                if (PhoneLayout) list.Padding = new Thickness(0, 0, 0, -entry.Margin.Bottom);
            }

            return list;
        }

        /// <summary>One row of a <see cref="FactList"/>: its label, and what stands beside it.</summary>
        private void AddFact(Grid list, int row, string name, Widget beside)
        {
            list.RowsProportions.Add(new Proportion(ProportionType.Auto));

            Label label = new()
            {
                Text = name,
                Font = FontStrong,
                TextColor = BS3DGame.MENU_TEXT,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
            };
            Grid.SetRow(label, row);
            list.Widgets.Add(label);

            Grid.SetColumn(beside, 1);
            Grid.SetRow(beside, row);
            list.Widgets.Add(beside);
        }

        //Between a fact list's labels and its text, in design units: Help's gap after a control's name (#997)
        private const int FACT_COLUMN_GAP = 40;

        //What sets one fact off from the next on top of the prose leading, in design units, so a fact of several lines
        //reads as ended before the next label: about a quarter of the small face's line. Every fact's first baseline
        //stands a line and the leading and this under the last baseline before it, one pitch whatever the facts' lengths.
        //It is the gap the display-face labels' drop (#1034) gave a fact after one of several lines; a fact after a
        //one-line fact stood a little lower then, under the taller label. Settings' ONLINE is the tallest page: twelve
        //more between facts, #1034's first try, left its plate 7 px inside a 1600x900 window
        private const int FACT_SET_OFF = 16;

        /// <summary>
        /// The prose label <see cref="Paragraph(string, int)"/> and <see cref="Aside"/> are made of, for a page that places it otherwise:
        /// its own colour, leading and margin. The margin is set before the lines are measured, and in true pixels rather
        /// than through <see cref="ScaledThickness(int, int, int, int)"/>, whose zero is a pixel (see <see cref="LaidOutWidth"/>).
        /// </summary>
        protected Label Prose(string text, int width, Color color, int leading, Thickness margin)
        {
            Label label = new()
            {
                Font = FontSmall,
                TextColor = color,
                Wrap = true,
                Width = width,
                VerticalSpacing = leading,
                Margin = margin,
                HorizontalAlignment = HorizontalAlignment.Left,
            };

            SetProse(label, text);
            return label;
        }

        /// <summary>
        /// Writes <paramref name="text"/> into a prose label, broken into lines for its face and its laid-out width — also
        /// for a label whose text changes after it is built (the Settings note, the nickname plate's hint, the boards'
        /// status lines). <b>Every label that wraps is written through this, never through <c>Text</c></b> (#855): the
        /// label's own wrap breaks after a full stop as well as at a space, and when the glyph that overflows the line is
        /// the space after a sentence it breaks after the stop and starts the next line with that space (seen with Help's
        /// copy laid out raw in a 1600×900 window). <c>SpaceWrap</c> breaks at spaces only, so a label it has set starts
        /// every line on a word; <c>Wrap</c> stays on as the backstop for a line it left wider than the label.
        /// <c>ProseLabelsTests</c> reads the pages' sources and holds every <c>Wrap = true</c> initializer to it.
        /// </summary>
        protected static void SetProse(Label label, string text) =>
            label.Text = SpaceWrap.Wrap(text, LaidOutWidth(label), line => LineWidth(label.Font, line));

        /// <summary>
        /// A line's width as the label will draw it: the font's own measure for plain copy, and FontStashSharp's rich-text
        /// layout's — the class the label lays its text out with — for a line that carries a command (a lead-in's face and
        /// colour, #996; a doubled slash), whose letters the font's measure would count as glyphs and whose other faces
        /// it would not know. Called while a tree is built, never per frame, so the one layout is reused.
        /// </summary>
        private static float LineWidth(SpriteFontBase font, string line)
        {
            if (line.IndexOf('/') < 0) return font.MeasureString(line).X;

            //A command the layout cannot read throws inside it (an unknown face, a malformed /s[]), where the label itself,
            //drawing the same text, would only show its own error: text the score server sends (a nickname's refusal reason)
            //reaches SetProse, so a slash in it must not take a page down. Measured as plain glyphs then, which is wider
            //than the label will draw it, so the line still fits
            try
            {
                LINE_LAYOUT.Font = font;
                LINE_LAYOUT.Text = line;
                return LINE_LAYOUT.Size.X;
            }
            catch (Exception)
            {
                return font.MeasureString(line).X;
            }
        }

        private static readonly RichTextLayout LINE_LAYOUT = new() { SupportsCommands = true };

        /// <summary>
        /// The height a prose label needs to show the tallest of <paramref name="texts"/> without moving what stands under
        /// it as its text changes (#769): each laid out by a probe with the label's own face, width, margin and leading, as
        /// it will be drawn. Measured rather than counted in <c>LineHeight</c>s, because Myra counts a margin inside an
        /// explicit height (counting cut the Settings note's last clause).
        /// </summary>
        protected static int ProseHeight(Label label, params string[] texts)
        {
            int width = label.Width.GetValueOrDefault();
            int tallest = 0;

            foreach (string text in texts)
            {
                Label probe = new()
                {
                    Font = label.Font,
                    Wrap = true,
                    Width = width,
                    Margin = label.Margin,
                    VerticalSpacing = label.VerticalSpacing,
                };
                SetProse(probe, text);

                tallest = Math.Max(tallest, probe.Measure(new Point(width, int.MaxValue / 2)).Y);
            }

            return tallest;
        }

        /// <summary>The space a paragraph leaves under itself (#806): one em of the small face.</summary>
        protected int ParagraphGap => Game.ParagraphGap;

        /// <summary>The widest prose is set (#806): about 67 characters of the small face.</summary>
        protected int ProseMeasure => Game.ProseMeasure;

        /// <summary>The space added between two lines of prose (#806).</summary>
        protected int ProseLeading => Game.ProseLeading;

        /// <summary>The build's name, small, in the bottom-right corner — on the front end and About only.</summary>
        protected Label VersionTag() => Game.VersionTag();

        protected Panel Plate(Widget content, bool prose = false) => Game.Plate(content, prose);

        /// <summary>
        /// The width every entry in a menu column is cut to, in pixels at the layout in force — for anything a
        /// page puts in that same stack that has to line up with them. See <see cref="BS3DGame.MenuColumnWidth"/>.
        /// </summary>
        protected int ColumnWidth => Game.MenuColumnWidth;

        /// <summary>
        /// The page over the whole frame — one centred column on every page but the front end, which pins
        /// several children by their own alignment instead (#217). It carries no scrim of its own: whether the
        /// frame dims is still <see cref="DimsFrame"/>'s answer, but the wash itself is the host's own quad
        /// since #114 — Myra's background paint stops short of the viewport's bottom edge, and the strip it
        /// left undimmed was the bug.
        /// </summary>
        protected Panel ScreenRoot(params Widget[] content) => BS3DGame.ScreenRoot(content);

        /// <summary>One level back off the stack — what every sub-page's "Back" entry does.</summary>
        protected void GoBack() => Manager.Pop();

        protected SpriteFontBase FontBody => Game.MenuFontBody;

        /// <summary>
        /// The heading size (124 against body's 80). Exposed for #238: the pages had every other size and not
        /// this one, so a line that had to be read as loudly as a heading could only be set at body size.
        /// </summary>
        protected SpriteFontBase FontHeading => Game.MenuFontHeading;

        /// <summary>
        /// The section-label size (96, the display face) — a heading for a group of rows rather than for a page.
        /// Added by #243; see <c>MENU_FONT_SECTION</c> for why the small face's size could not just be raised.
        /// </summary>
        protected SpriteFontBase FontSection => Game.MenuFontSection;
        protected SpriteFontBase FontSmall => Game.MenuFontSmall;

        /// <summary>The small face's bold cut, for a label set beside prose in the prose's own face (<see cref="FactList"/>, #1154).</summary>
        protected SpriteFontBase FontStrong => Game.MenuFontStrong;
        protected SpriteFontBase FontTitle => Game.MenuFontTitle;
        protected SpriteFontBase FontStars => Game.MenuFontStars;

        /// <summary>The level picker's tile face (46, Inter) — see <c>MENU_FONT_TILE</c> for why it is its own size.</summary>
        protected SpriteFontBase FontTile => Game.MenuFontTile;

        //The rating's two glyphs, shared so the picker's small rows and the result's headline cannot drift
        //apart. They must be drawn with FontStars or FontSmall: the glyphs live in Inter, and the display face
        //the loud type is set in carries neither — FontStashSharp would silently draw blanks.
        protected const char STAR_FILLED = '★';
        protected const char STAR_HOLLOW = '☆';

        /// <summary>
        /// The filled run of a rating — one ★ per star earned. It is drawn <b>separately from the hollow
        /// remainder</b> (<see cref="StarsRemaining"/>) rather than as one string, because since #139 the two
        /// halves are different colours everywhere they appear: the earned run carries the tier's colour
        /// (<see cref="BS3DGame.StarTierColor"/>) and the remainder recedes to <see cref="BS3DGame.STAR_EMPTY"/>.
        /// </summary>
        protected static string StarsEarned(int earned) =>
            new(STAR_FILLED, Math.Clamp(earned, 0, StarRating.MAX));

        /// <summary>The hollow remainder of a rating — what is left of <see cref="StarRating.MAX"/>.</summary>
        protected static string StarsRemaining(int earned) =>
            new(STAR_HOLLOW, StarRating.MAX - Math.Clamp(earned, 0, StarRating.MAX));

        #endregion

        //What is chosen reads as unmistakably chosen, inverted: the near-white of the type as the slab and a dark grey as the
        //type. Still the greyscale rule (BS3DGame's palette) — brightness, not hue — and the opposite of a row's focus
        //highlight, which lifts a grey slab a step and so can never be taken for it. The tab that is up (TabRow) and the
        //period High Scores shows (#1003) wear it, so a choice looks the same wherever the player makes one
        protected static readonly IBrush SELECTED_BRUSH = new RoundedBrush(BS3DGame.MENU_TEXT, BS3DGame.MENU_CONTROL_RADIUS);
        protected static readonly Color SELECTED_TEXT = new(30, 30, 30);

        /// <summary>
        /// A row of tabs over a page area (#686, #857): one button per page, all cut to the widest name's width (or each to
        /// its own, Help's, #1356), the chosen one inverted, with what turns them at the row's two ends. Buttons, so the mouse gets the shared hover, press and
        /// click sound — but with nothing on their <c>Tag</c>, which is what keeps the host's walk off them: five tabs ahead
        /// of a page's first row would cost five presses, so the tabs are turned, wrapping, by <see cref="PageSideways"/>
        /// (the arrow keys, the D-pad, the left stick), the shoulders (<see cref="ShoulderTurn"/>) and the wheel over the row
        /// (<see cref="OnScrollWheel"/>, which asks <see cref="IsMouseOver"/>). Settings and Help share it, so a tab looks and
        /// answers the same on both; what each page shows under it, and what it does on a turn, is the page's own.
        /// <para>
        /// <b>Or a rail down the page's left side</b> (#1151, the phone layout, <see cref="RailPage"/>): the same tabs stacked,
        /// each a touch-sized tab (<c>RAIL_TAB_HEIGHT</c>), with the page's Back at the rail's foot and as tall, so the height a row of tabs and a heading took
        /// goes to the page. The tabs turn the same way (the rail is a row stood on end, and its order is the row's), and the
        /// shoulders' prompts stand beside its first and last tab rather than above and below it, where the height is not.
        /// </para>
        /// </summary>
        protected sealed class TabRow
        {
            //The padding round a name, the space between tabs and the gap under the row, in design units
            private const int PADDING_X = 40;
            private const int PADDING_Y = 14;
            private const int SPACING = 16;
            private const int GAP = 20;

            //The rail (#1151), in design units: a tab's height (8.6 mm on the X300 Ultra, a little under a Settings row's
            //PHONE_TARGET so the six tabs and Back fit the phone's height at the menus' size), the space between tabs, the
            //gap above the foot, and the least width, which a Back with the pad's B inside its slab needs
            private const int RAIL_TAB_HEIGHT = 196;
            private const int RAIL_SPACING = 8;
            private const int RAIL_FOOT_GAP = 32;
            private const int RAIL_MIN_WIDTH = 460;

            private readonly Button[] _tabs;
            private readonly Label[] _labels;

            /// <param name="page">The page the row stands on: its faces, its button family and its scale.</param>
            /// <param name="names">The tabs' names, in the display face's capitals.</param>
            /// <param name="select">Asked with the tab's index on a click. A page puts the tab up from its <c>Update</c>
            /// rather than here, because a click arrives from inside Myra's own processing of the tree it would be changing.</param>
            /// <param name="railFoot">The page's Back, for a rail down the page's side (#1151) with it at the foot; null for a
            /// row over the page.</param>
            /// <param name="ownWidths">A row's tabs each as wide as its own name rather than all as the widest (#1356): for a page
            /// whose names differ so much in length that equal tabs would stand the frame far past its text. A rail's tabs are
            /// always one width.</param>
            internal TabRow(MenuPage page, string[] names, Action<int> select, Button railFoot = null, bool ownWidths = false)
            {
                int nameWidth = 0;
                foreach (string name in names) nameWidth = Math.Max(nameWidth, NameWidth(page, name));

                bool rail = railFoot != null;
                int tabWidth = nameWidth + 2 * page.Scaled(PADDING_X), rowWidth = 0;
                if (rail) tabWidth = Math.Max(tabWidth, page.Scaled(RAIL_MIN_WIDTH));

                _tabs = new Button[names.Length];
                _labels = new Label[names.Length];

                for (int t = 0; t < names.Length; t++)
                {
                    //Captured per iteration, so five tabs are five destinations
                    int tab = t;

                    Button button = page.MenuButton(names[t], () => select(tab), out Label label);
                    button.Tag = null;
                    button.Padding = page.ScaledThickness(PADDING_X, PADDING_Y);
                    int width = ownWidths && !rail ? NameWidth(page, names[t]) + 2 * page.Scaled(PADDING_X) : tabWidth;
                    button.Width = width;
                    rowWidth += width;
                    if (rail) button.Height = page.Scaled(RAIL_TAB_HEIGHT);
                    label.Font = page.FontSection;

                    _tabs[t] = button;
                    _labels[t] = label;
                }

                //What turns the tabs (#799, the owner's "LB ◂ AUDIO · CONTROLS ▸ RB"): the shoulders for a pad player, the
                //arrow keys for a keyboard one
                PromptGlyph previous = page.Prompt(PromptGlyph.PAD_LB, PromptGlyph.KEY_LEFT);
                PromptGlyph next = page.Prompt(PromptGlyph.PAD_RB, PromptGlyph.KEY_RIGHT);

                if (rail)
                {
                    Root = BuildRail(page, previous, next, railFoot, tabWidth, out int promptsWidth);
                    Width = promptsWidth + page.Scaled(SPACING) + tabWidth;
                    return;
                }

                HorizontalStackPanel row = new()
                {
                    Spacing = page.Scaled(SPACING),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = page.ScaledThickness(0, 0, 0, GAP),
                };

                //At the row's two ends, outside the tabs, so the pages below stay as wide as the tabs themselves (#770, Width)
                //and only the row reaches past them
                row.Widgets.Add(previous);
                foreach (Button button in _tabs) row.Widgets.Add(button);
                row.Widgets.Add(next);

                Root = row;
                Width = rowWidth + (names.Length - 1) * row.Spacing;
            }

            private static int NameWidth(MenuPage page, string name) => (int)MathF.Ceiling(page.FontSection.MeasureString(name).X);

            /// <summary>
            /// The rail (#1151): the tabs stacked, the foot under them a gap down and as wide, and the shoulders' prompts in a
            /// column at the left, each level with the tab it stands at the end of — LB the first, RB the last. A slot per
            /// tab in that column, so the prompts stay level with their tabs whatever the sizes round to.
            /// </summary>
            private Widget BuildRail(MenuPage page, PromptGlyph previous, PromptGlyph next, Button foot, int tabWidth, out int promptsWidth)
            {
                int spacing = page.Scaled(RAIL_SPACING), height = page.Scaled(RAIL_TAB_HEIGHT);

                VerticalStackPanel tabs = new() { Spacing = spacing, VerticalAlignment = VerticalAlignment.Top };
                foreach (Button button in _tabs) tabs.Widgets.Add(button);

                //The gap above the foot is its own top margin, and Myra counts a margin INSIDE an explicit height: the margin
                //goes on top of the tabs' height, or it comes out of Back's slab and leaves it shorter than the tabs
                int footGap = page.Scaled(RAIL_FOOT_GAP) - spacing;
                foot.Width = tabWidth;
                foot.Height = height + footGap;
                foot.HorizontalAlignment = HorizontalAlignment.Left;
                foot.Margin = new Thickness(0, footGap, 0, 0);
                tabs.Widgets.Add(foot);

                Point free = new(int.MaxValue / 2, int.MaxValue / 2);
                promptsWidth = Math.Max(previous.Measure(free).X, next.Measure(free).X);

                VerticalStackPanel prompts = new() { Spacing = spacing, Width = promptsWidth, VerticalAlignment = VerticalAlignment.Top };
                for (int t = 0; t < _tabs.Length; t++)
                {
                    Panel slot = new() { Height = height };
                    PromptGlyph prompt = t == 0 ? previous : t == _tabs.Length - 1 ? next : null;
                    if (prompt != null)
                    {
                        prompt.HorizontalAlignment = HorizontalAlignment.Right;
                        prompt.VerticalAlignment = VerticalAlignment.Center;
                        slot.Widgets.Add(prompt);
                    }
                    prompts.Widgets.Add(slot);
                }

                HorizontalStackPanel rail = new() { Spacing = page.Scaled(SPACING), VerticalAlignment = VerticalAlignment.Top };
                rail.Widgets.Add(prompts);
                rail.Widgets.Add(tabs);

                return rail;
            }

            /// <summary>The row, prompts included, to add to the page's column; or the rail, foot and prompts included (#1151).</summary>
            internal Widget Root { get; }

            /// <summary>
            /// The tabs' own width in pixels, the prompts at the ends excluded: what a page's area is cut to (#770). For a rail,
            /// the whole rail's, its prompts' column included: what the page beside it is not (#1151).
            /// </summary>
            internal int Width { get; }

            /// <summary>Whether the pointer is over one of the tabs — the wheel there turns them rather than the page.</summary>
            internal bool IsMouseOver
            {
                get
                {
                    foreach (Button tab in _tabs)
                        if (tab.IsMouseInside) return true;

                    return false;
                }
            }

            /// <summary>
            /// Paints the chosen tab inverted and the rest as plain entries, each in <paramref name="restColour"/>'s colour
            /// for its index (the body grey when null) — Settings keeps ONLINE red from any other tab while the boards still
            /// want something done (#687).
            /// </summary>
            internal void Show(int chosen, Func<int, Color> restColour = null)
            {
                for (int t = 0; t < _tabs.Length; t++)
                {
                    bool on = t == chosen;

                    _tabs[t].Background = on ? SELECTED_BRUSH : BS3DGame.MENU_BUTTON_BRUSH;
                    _tabs[t].OverBackground = on ? SELECTED_BRUSH : BS3DGame.MENU_BUTTON_OVER_BRUSH;
                    _labels[t].TextColor = on ? SELECTED_TEXT : restColour?.Invoke(t) ?? BS3DGame.MENU_TEXT_BODY;
                }
            }
        }
    }
}
