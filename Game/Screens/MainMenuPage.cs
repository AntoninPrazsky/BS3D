using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using HorizontalAlignment = Myra.Graphics2D.UI.HorizontalAlignment;
using Label = Myra.Graphics2D.UI.Label;
using VerticalAlignment = Myra.Graphics2D.UI.VerticalAlignment;

namespace BS3D.Screens
{
    /// <summary>
    /// The front end. No back — quitting is an entry on it, and a menu that closes when a key is tapped is one
    /// that closes by accident. It never dims: the scene turning behind it is the whole point of the screen.
    /// <para>
    /// <b>It is the one page laid out as a composition rather than as a stack (#217)</b>, and that follows from
    /// the line above. Every other page is a centred column, which is right for a panel that has the frame's
    /// attention — but the centre of this frame is where the island, the drain and the turning scene are, and a
    /// centred column of entries with the game's name centred over it covered exactly the thing the page exists
    /// to show. The name is pinned top-right and the entries bottom-left, so the middle is left to the scene
    /// and the two blocks of type balance across the diagonal. The pause and both pickers deliberately stay
    /// centred: what is behind a pause is a stopped game rather than a view worth keeping clear, and a picker is
    /// a grid that wants the whole frame.
    /// </para>
    /// <para>
    /// <b>Half of that composition is no longer in this tree (#248).</b> The name is still pinned top-right at
    /// the same inset, but it is 3D lettering standing in the scene — <see cref="Effects.TitleWordmark"/>, drawn
    /// by <see cref="BackdropScreen"/> — rather than a label laid over it, so what this page holds is the
    /// bottom-left half and the corner the other half is measured from
    /// (<see cref="FRONT_INSET"/>). The composition it describes is unchanged; only which layer draws it is.
    /// </para>
    /// </summary>
    internal sealed class MainMenuPage : MenuPage
    {
        /// <summary>
        /// How far the composition is held off the frame's edges, in the 2160p design units everything else on
        /// the page is authored in. One figure for both corners, so the name's distance from its edges and the
        /// column's from its own are the same measurement rather than two that drifted apart.
        /// <para>
        /// Internal since #248, and for exactly that reason: the game's name left this tree to become 3D
        /// lettering in the scene (<see cref="Effects.TitleWordmark"/>), and it holds the SAME inset off the
        /// top and right edges that the entry column below holds off the bottom and left. The wordmark works
        /// in fractions of the frame rather than in Myra's design units, so the host converts this figure
        /// once when it builds it — it does not restate it.
        /// </para>
        /// </summary>
        internal const int FRONT_INSET = 130;

        /// <summary>
        /// The quality notice's wrap width: two lines of small print, which is as little of the frame as a sentence takes. It
        /// is wider than the entries under it, so they stand against the column's left edge and do not move when it is shown.
        /// </summary>
        private const int NOTICE_WIDTH = 1240;

        //The first entry's two labels (Refresh)
        private const string NEW_GAME = "New Game", CONTINUE = "Continue";

        private Label _firstLabel;
        private Label _qualityNotice;

        //Held across a rebuild: the notice is raised by the adaptive path, which may run long before this page
        //is ever shown and will not run again to re-raise it on the tree built after a resize
        private string _noticeText;

        public MainMenuPage(BS3DGame game) : base(game) { }

        internal override bool CanGoBack => false;
        internal override bool DimsFrame => false;

        //The front end's own rest: the turning scene is what this page is for, so the slab is nearly clear and
        //the words stand on their own soft shadow (#1423). See BS3DGame.MENU_FRONT_BUTTON.
        internal override IBrush EntryRestBrush => BS3DGame.MENU_FRONT_BUTTON_BRUSH;
        internal override bool PromptBesideEntries => true;
        internal override float WordmarkPresence => 1f;

        protected override Widget BuildTree()
        {
            //THE GAME'S NAME IS NOT IN THIS TREE ANY MORE (#248). It was a Label pinned to this corner in the
            //display face at 240 design units — no plate, no frame, no effect — and the owner's complaint was
            //that at that it whispered: the title has to be the loudest thing on the screen. It is now 3D
            //lettering standing in the scene itself (Effects.TitleWordmark, drawn by BackdropScreen), which
            //Myra cannot do at all: a widget is a sprite over the frame, and a wordmark that turns, drifts and
            //catches the scene's light is geometry in it. The corner and the inset are unchanged, so the
            //composition this class exists to describe is the same one — the name is still pinned top-right
            //and the entries bottom-left, and the middle is still left to the scene.

            VerticalStackPanel column = MenuColumn();

            //MenuColumn is centred, which is what every other page wants; this one hangs off the bottom-left
            //corner instead. Set here rather than as another argument on the shared helper — one page does
            //this, and a knob nobody else turns is a knob that goes stale.
            column.HorizontalAlignment = HorizontalAlignment.Left;
            column.VerticalAlignment = VerticalAlignment.Bottom;
            column.Margin = ScaledThickness(FRONT_INSET, 0, 0, FRONT_INSET);

            //Hidden unless the adaptive path actually lowered something (see TuneQualityToFrameRate). A player
            //whose machine copes never learns this exists, which is the point: it explains a change they did
            //not ask for, and is not itself a setting.
            //
            //ABOVE the entries rather than under them, which it was while the column was centred. The stack
            //hangs off the bottom now, so height added anywhere in it pushes everything above that point up:
            //as the last child this would have shifted all six entries the moment the probe spoke, and a menu
            //that moves under the pointer is worse than a notice in an odd place.
            _qualityNotice = new Label
            {
                Text = string.Empty,
                Font = FontSmall,
                TextColor = BS3DGame.MENU_TEXT_BODY,
                Wrap = true,
                Width = Scaled(NOTICE_WIDTH),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = ScaledThickness(0, 0, 0, 40),

                //Its own backing, because the front end deliberately has no scrim — the rotating scene is the
                //point of that screen — and a line of small text over open water or a lit skyline is exactly
                //what a plate exists for. Buttons carry their own; this is the only prose here that does not.
                Background = BS3DGame.MENU_TAG_BRUSH,
                Padding = ScaledThickness(34, 18),

                Visible = false,
            };

            //Not on the phone (#1184), where the entries take the screen's height and the notice above them stood over the FPS
            //line in the top left corner: it stands over the version tag there instead (below)
            if (!PhoneLayout) column.Widgets.Add(_qualityNotice);

            //THE FIRST ENTRY IS THE ONE A PLAYER WANTS (#607): New Game on a fresh save, straight into level 1
            //and its tutorial, and Continue once there is anything to continue — a session standing, or a save
            //with progress in it. One slot whose label changes, the owner's "New Game / Continue". The level
            //picker is the second entry, for the player who wants a particular level; it was the first ("Play")
            //and a first-time player's first choice was a screen of 130 tiles where the campaign's own ladder
            //puts them on level 1 anyway, and a player who relaunched never saw Continue at all — it was a
            //session's, not a save's. What Continue opens is BS3DGame.NewGameOrContinue's to decide.
            column.Widgets.Add(FrontEndEntry(NEW_GAME, Game.NewGameOrContinue, out _firstLabel));
            column.Widgets.Add(FrontEndEntry("Select Level", Game.OpenLevelSelect));
            //Every level's board at a glance (#685), beside the picker it is the other half of: one chooses a level, the
            //other shows who leads each one and where the player stands
            column.Widgets.Add(FrontEndEntry("High Scores", Game.OpenHighScores));
            //Extras (#704) holds the Scene picker that stood here and the Jukebox: the owner wanted no ninth entry
            column.Widgets.Add(FrontEndEntry("Extras", Game.OpenExtras));
            column.Widgets.Add(FrontEndEntry("Settings", Game.OpenSettings));
            //Before About and after the rest: a player who wants to know HOW should not have to read what
            //the game is built on first (#427).
            column.Widgets.Add(FrontEndEntry("Help", Game.OpenHelp));
            column.Widgets.Add(FrontEndEntry("About", Game.OpenAbout));
            //Asks first (#826): a player wrote that the game should always ask before it quits
            column.Widgets.Add(FrontEndEntry("Quit", Game.AskQuit));
            Game.CutToLongestWords(column, NEW_GAME, CONTINUE);

            //The build's name, bottom-right — after the column, so it is nowhere in the pad's walk (a label is no entry,
            //and this one stays a footnote to it)
            Label tag = VersionTag();
            if (!PhoneLayout) return ScreenRoot(column, tag);

            //The phone's notice (#1184): in the bottom right corner over the version tag, its right edge on the tag's. The
            //entries' column fills the phone's height, so above it the notice stood in the top left corner over the FPS line.
            //⚠ The column keeps the height the hidden notice gave it, one spacing (a hidden child still costs a stack its
            //spacing), as a top margin: the front end's fit is found by fitting this page and every page on the phone starts
            //from it, so without it every page was laid out 1.5 % larger and Settings' tallest tab no longer fit at it
            Thickness inset = column.Margin;
            column.Margin = new Thickness(inset.Left, inset.Top + column.Spacing, inset.Right, inset.Bottom);
            _qualityNotice.HorizontalAlignment = HorizontalAlignment.Right;
            _qualityNotice.VerticalAlignment = VerticalAlignment.Bottom;
            int tagHeight = tag.Measure(new Microsoft.Xna.Framework.Point(int.MaxValue / 2, int.MaxValue / 2)).Y;
            _qualityNotice.Margin = new Thickness(0, 0, Scaled(FRONT_INSET), tagHeight + Scaled(NOTICE_GAP));
            return ScreenRoot(column, _qualityNotice, tag);
        }

        //Between the phone's quality notice and the version tag under it, in design units
        private const int NOTICE_GAP = 24;

        internal override void Refresh()
        {
            if (_firstLabel == null) return;

            _firstLabel.Text = Game.HasSession || Game.HasProgress ? CONTINUE : NEW_GAME;

            //As prose (#855): the notice wraps at the width its plate allows, and a wrapping label is never handed raw text
            SetProse(_qualityNotice, _noticeText ?? string.Empty);
            _qualityNotice.Visible = _noticeText != null;
        }

        /// <summary>
        /// Explains a quality change the player did not ask for. Kept as text rather than written straight
        /// onto the label, because the adaptive path raises it while the front end may not have been built or
        /// shown yet — and because a resize throws the label away.
        /// </summary>
        internal void ShowQualityNotice(QualityLevel quality, string reason = null)
        {
            //Names the tier rather than the supersample factor it used to name: a tier step turns down more than
            //antialiasing now, and saying "antialiasing" would be telling the player the wrong thing. The reason is the
            //frame rate's unless the caller says otherwise: a phone's heat (#1060).
            _noticeText = $"Quality lowered to {quality} {reason ?? "for a smoother frame rate"} — change it in Settings.";

            Refresh();
        }

        /// <summary>
        /// A machine where even Low misses the frame rate (#1060 a phone, #1275 Windows too): the step below is the Potato renderer, which only a start
        /// can switch to, so it is offered rather than taken (the probe's verdict is never stored).
        /// </summary>
        internal void ShowPotatoSuggestion()
        {
            _noticeText = "Even Low is not smooth here — Potato on the Quality row is, from the next start.";

            Refresh();
        }

        /// <summary>
        /// The Raspberry Pi's automatic step (#801), said where the quality notice is said on the desktop: what changed,
        /// and the row that changes it back.
        /// </summary>
        internal void ShowResolutionNotice(Microsoft.Xna.Framework.Point size)
        {
            _noticeText = $"Resolution lowered to {size.X} x {size.Y} for a smoother frame rate — change it in Settings.";

            Refresh();
        }

        /// <summary>The notice has been answered: the player has set the dial themselves.</summary>
        internal void ClearQualityNotice()
        {
            _noticeText = null;

            Refresh();
        }
    }
}
