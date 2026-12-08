using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BS3D.Loading
{
    /// <summary>
    /// The startup's loading screen (#1329): a DOS game loading in a text console, eighty columns by twenty-five rows of an
    /// eight-by-sixteen face (<see cref="ConsoleFont"/>) in black, grey and white, while <c>LoadContent</c> builds the game.
    /// The game's logo in block letters with a shadow, bubbles rising beside it, a line printed for every part of the game
    /// as it is finished, a blinking cursor and a bar that fills smoothly to the end.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The old world before the new</b>, the owner's picture: an installer shows the old interface because "we are not
    /// there yet", and only after it does "something new come". So the screen is deliberately the old console, and the
    /// splash's logo fading in from black is the new arriving.
    /// </para>
    /// <para>
    /// <b>It draws only when asked</b>, between the steps of the load (<see cref="Done"/>, <see cref="Show"/>), because the
    /// load runs on the one thread there is and nothing else can draw while it does. A step that takes half a second holds
    /// the frame for half a second, so the load is called often: once a scene in <c>SceneRenderer</c>'s constructor (its
    /// <c>backdropBuilt</c> hook) and once a part elsewhere. The <c>[loading]</c> line says how long the longest wait
    /// between two frames was, and after which line.
    /// </para>
    /// <para>
    /// <b>The bar is time, not steps, and it may be a little fake</b> (the owner: the aim is how it feels, not technical
    /// accuracy). Steps are uneven (a scene is a tenth of a second, the audio a whole one), so a bar that counted them would
    /// lurch; a bar that runs on the clock against the expected length moves evenly. The expected length is the last
    /// start's, kept in <see cref="TimelineFile"/> line by line, and it is rescaled as this start's lines come in: a line
    /// finished at twice the time it took last time says this machine (or this cold start) is twice as slow, and the bar
    /// slows to match. The first start ever, with no file, is measured against <see cref="ReferenceTimeline"/> (or
    /// <see cref="PotatoReferenceTimeline"/>), a start measured on the desktop, so even a slow laptop's first start is not a
    /// bar stuck at the end. Past 90 % of the expected end the bar creeps towards <see cref="CAP"/>, slower and slower; the
    /// last frame is the full bar.
    /// <para>
    /// ⚠ <b>The Potato path keeps a timeline of its own</b>: it skips the scenes, the city and the scatter, so its lines and
    /// its length are another load's, and a desktop start measured against a Potato start's file sat at 98 % for half its
    /// load (the review of #1329).
    /// </para>
    /// </para>
    /// <para>
    /// <b>It peeks the message queue, it does not pump it.</b> Windows marks a window hung when its thread has not looked
    /// at its queue for five seconds; <c>PeekMessage</c> with <c>PM_NOREMOVE</c> is that look, and it dispatches nothing,
    /// so no resize or key reaches a game that is still half built (#637). Windows only: GamePi's SDL window and the
    /// phone have no such queue.
    /// </para>
    /// <para>
    /// <b>On a phone a frame needs <see cref="Swap"/> as well as <c>Present</c></b> (#1341): MonoGame's Android
    /// <c>GraphicsDevice.Present</c> swaps nothing (the game loop swaps after a whole <c>Draw</c>), and the load runs inside
    /// the first frame's <c>LoadContent</c>, before any. Without it the phone was black for the whole load.
    /// </para>
    /// <para>
    /// <b>Blinking is kept to small things</b>, the cursor and one word: a whole frame flashing between black and white is a
    /// photosensitivity hazard.
    /// </para>
    /// </remarks>
    internal sealed class LoadingScreen : IDisposable
    {
        /// <summary>
        /// What puts a presented frame on the display where <c>GraphicsDevice.Present</c> does not (#1341): the game view's
        /// <c>SwapBuffers</c>, set by the Android activity before the game runs. Null on Windows and the Pi, whose
        /// <c>Present</c> swaps.
        /// </summary>
        internal static Action Swap;

        #region The screen

        private const int COLUMNS = 80;
        private const int ROWS = 25;

        /// <summary>The console's ordinary text: VGA's light grey.</summary>
        private static readonly Color Ink = new(0xAA, 0xAA, 0xAA);

        /// <summary>Its bright white.</summary>
        private static readonly Color Bright = Color.White;

        /// <summary>Its dark grey: the dots, the empty bar, the logo's shadow.</summary>
        private static readonly Color Dim = new(0x55, 0x55, 0x55);

        private const int LOGO_ROW = 2;
        private const int NAME_ROW = 11;
        private const int LOG_TOP = 14;
        private const int LOG_ROWS = 6;
        private const int BAR_ROW = 22;
        private const int WAIT_ROW = 24;

        /// <summary>Where a finished line's text starts, and where its <c>OK</c> stands.</summary>
        private const int LINE_COLUMN = 4;
        private const int OK_COLUMN = 71;

        /// <summary>The bar's cells; each is filled in two halves, so it has twice as many steps.</summary>
        private const int BAR_CELLS = 60;

        /// <summary>How long the cursor is shown, and then hidden: a DOS cursor's quarter second.</summary>
        private const float CURSOR_BLINK = 0.27f;

        /// <summary>The "Please wait" line's whole blink: shown for <see cref="WAIT_SHOWN"/> of it, then gone.</summary>
        private const float WAIT_PERIOD = 1.1f;

        private const float WAIT_SHOWN = 0.7f;

        /// <summary>The logo's letters, five by seven, each pixel two cells wide so it stands square.</summary>
        private static readonly string[][] LogoLetters =
        {
            new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." }, //B
            new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." }, //S
            new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." }, //3
            new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." }, //D
        };

        private const string NAME = "B U B B L E   S H O O T E R   3 D";

        /// <summary>The bubbles beside the logo: a column, a rise in rows a second and where in its rise it starts.</summary>
        private static readonly (int Column, float Speed, float Phase)[] Bubbles =
        {
            (3, 2.1f, 0.10f), (6, 1.5f, 0.55f), (9, 2.6f, 0.30f), (12, 1.8f, 0.80f), (5, 1.2f, 0.95f),
            (67, 1.9f, 0.20f), (70, 2.4f, 0.65f), (73, 1.4f, 0.40f), (76, 2.2f, 0.90f), (71, 1.1f, 0.05f),
        };

        private const int BUBBLE_TOP = 2;
        private const int BUBBLE_BOTTOM = 11;

        private const string LAST_LINE = "All set. Have fun!";

        #endregion

        #region The bar

        /// <summary>The share of the expected length the bar runs at the clock's own pace before it starts to creep.</summary>
        private const float KNEE = 0.9f;

        /// <summary>Where the creep tends to and never reaches: the bar is only full on the last frame.</summary>
        private const float CAP = 0.99f;

        /// <summary>
        /// A line finished sooner than this into the reference start says little about this machine's pace (a JIT, a disk
        /// cache), so it does not rescale the bar.
        /// </summary>
        private const float MIN_RESCALE_SECONDS = 0.1f;

        /// <summary>
        /// The last start's lines and when each was finished, beside the player's other files: read at the start, written at
        /// the end, one file for each render path (the Potato path's load is another load). Not the player's data; a missing
        /// or broken file is the reference start's numbers.
        /// </summary>
        public static string TimelineFile(bool potato) => potato ? "LoadTimeline.Potato.txt" : "LoadTimeline.txt";

        /// <summary>The key the timeline file keeps the whole length under.</summary>
        private const string TOTAL_KEY = "*";

        /// <summary>
        /// A start on the desktop (RX 6900 XT, Release, a warm start of a default profile, 2026-12-07), each line with the seconds into the load
        /// it was finished at, and the whole length last: the pace the first start of all is measured against.
        /// <c>LoadingScreenTests</c> holds every line the load prints to this table, so a renamed line cannot quietly drop
        /// out of it.
        /// </summary>
        internal static readonly (string Line, float Seconds)[] ReferenceTimeline =
        {
            ("Waking up the pixels", 0.13f),
            ("Hanging the glass ceiling", 0.14f),
            ("Unrolling the logo", 0.14f),
            ("Inflating the bubbles", 0.16f),
            ("Polishing the cannon", 0.18f),
            ("Filling the sea", 0.26f),
            ("Raking the dunes", 0.30f),
            ("Freezing the polar sea", 0.34f),
            ("Baking the outback", 0.55f),
            ("Planting the palms", 0.69f),
            ("Stoking the volcano", 1.23f),
            ("Dusting off Mars", 1.34f),
            ("Brewing the storm", 1.36f),
            ("Waking the savanna", 1.68f),
            ("Piling up the mountains", 1.69f),
            ("Mowing the meadow", 1.85f),
            ("Growing the forest", 2.10f),
            ("Hanging up the stars", 2.15f),
            ("Daydreaming", 2.16f),
            ("Digging the cavern", 2.17f),
            ("Rolling out the moon", 2.37f),
            ("Lighting the aurora", 2.58f),
            ("Drawing the grid", 2.60f),
            ("Raising the big top", 2.61f),
            ("Switching on the city", 2.64f),
            ("Bolting dishes to the roofs", 2.70f),
            ("Paving the streets", 2.70f),
            ("Raising the island", 2.90f),
            ("Scattering stones and stumps", 3.14f),
            ("Planting the spruces", 3.37f),
            ("Catching fireflies", 3.37f),
            ("Lighting the lanterns", 3.46f),
            ("Fluffing up the clouds", 3.46f),
            ("Painting the sky", 3.47f),
            ("Lettering the title", 3.56f),
            ("Polishing the trophies", 3.65f),
            ("Lining up the levels", 3.68f),
            ("Picking a scene", 3.83f),
            ("Tuning the picture", 3.84f),
            ("Setting the stage", 3.88f),
            ("Tuning the instruments", 4.38f),
            ("Cueing the music", 4.43f),
            ("Whistling up the wind", 4.43f),
            ("Packing the fireworks", 4.46f),
            ("Printing the menus", 4.55f),
            (TOTAL_KEY, 4.55f),
        };

        /// <summary>
        /// The same on the Potato path (<c>potato</c>, the desktop, 2026-12-07), which builds no backdrop, city or scatter. A
        /// Pi or a phone is several times slower, and the rescale follows it from the fourth line on, "Inflating the bubbles":
        /// the three before it finish sooner than <see cref="MIN_RESCALE_SECONDS"/>, so until then the bar runs at the desktop's
        /// pace, and a machine far slower than the desktop sees it stand still once its pace is known, on its first start only.
        /// </summary>
        internal static readonly (string Line, float Seconds)[] PotatoReferenceTimeline =
        {
            ("Waking up the pixels", 0.06f),
            ("Hanging the glass ceiling", 0.08f),
            ("Unrolling the logo", 0.08f),
            ("Inflating the bubbles", 0.10f),
            ("Polishing the cannon", 0.28f),
            ("Raising the island", 0.62f),
            ("Painting the sky", 0.64f),
            ("Lettering the title", 0.71f),
            ("Polishing the trophies", 0.79f),
            ("Lining up the levels", 0.82f),
            ("Picking a scene", 1.07f),
            ("Tuning the picture", 1.07f),
            ("Setting the stage", 1.12f),
            ("Tuning the instruments", 1.66f),
            ("Cueing the music", 1.71f),
            ("Whistling up the wind", 1.72f),
            ("Packing the fireworks", 1.80f),
            ("Printing the menus", 1.89f),
            (TOTAL_KEY, 1.89f),
        };

        #endregion

        /// <summary>A frame drawn sooner than this after the last one is skipped: two steps a millisecond apart need one.</summary>
        private const double MIN_FRAME_SECONDS = 1.0 / 60.0;

        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _batch;
        private readonly Texture2D _atlas;
        private readonly Texture2D _texel;
        private readonly Dictionary<char, int> _cells;
        private readonly string _timelinePath;
        private readonly string _version;
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private readonly char[] _chars = new char[COLUMNS * ROWS];
        private readonly Color[] _ink = new Color[COLUMNS * ROWS];
        private readonly Color[] _paper = new Color[COLUMNS * ROWS];

        private readonly List<string> _lines = new();
        private readonly List<(string Line, float Seconds)> _timeline = new();
        private readonly Dictionary<string, float> _reference = new();
        private readonly float _referenceTotal;

        /// <summary>This start's pace against the reference: 2 is twice as slow.</summary>
        private float _pace = 1f;

        private float _shown;
        private bool _finished;
        private bool _disposed;

        private double _lastFrame = double.NaN;
        private double _longestGap;
        private string _longestGapFor = "";
        private int _frames;

        //Testing only (loadingshot=): the moments to save, how far down them the run has got, and the writer's save
        private readonly IReadOnlyList<float> _shots;
        private readonly Action<string> _save;
        private int _nextShot;

        /// <param name="timelinePath">The timeline file (<see cref="TimelineFile"/>) to read the last start from and write this one to.</param>
        /// <param name="potato">Whether this is the Potato path's load, which the first start of all is measured against.</param>
        /// <param name="version">What the build calls itself, for the title bar.</param>
        /// <param name="shots">Testing only: <c>loadingshot=</c>'s seconds into the load, empty for none. A start that is
        /// photographed is slowed by its own saves, so it keeps no timeline.</param>
        /// <param name="save">Saves the back buffer under a label (<c>ScreenshotWriter.SaveNow</c>).</param>
        public LoadingScreen(GraphicsDevice device, string timelinePath, bool potato, string version, IReadOnlyList<float> shots,
            Action<string> save)
        {
            _shots = shots;
            _save = save;
            _device = device;
            _timelinePath = timelinePath;
            _version = version;
            _batch = new SpriteBatch(device);
            _atlas = ConsoleFont.BuildAtlas(device, out _cells);
            _texel = new Texture2D(device, 1, 1);
            _texel.SetData(new[] { Color.White });

            _referenceTotal = ReadReference(_timelinePath, potato ? PotatoReferenceTimeline : ReferenceTimeline, _reference);
        }

        /// <summary>Prints <paramref name="line"/> as finished, with its dots and its OK, and draws.</summary>
        public void Done(string line)
        {
            if (_disposed || _finished) return;
            float now = (float)_clock.Elapsed.TotalSeconds;
            _lines.Add(line);
            _timeline.Add((line, now));

            //This start's pace against the last one's: the bar's expected end moves with it
            if (_reference.TryGetValue(line, out float then) && then >= MIN_RESCALE_SECONDS) _pace = now / then;

            Show();
        }

        /// <summary>Draws and presents one frame, and tells Windows the window is alive.</summary>
        public void Show()
        {
            if (_disposed) return;
            if (OperatingSystem.IsWindows()) PeekMessage(out _, IntPtr.Zero, 0, 0, PM_NOREMOVE);

            double now = _clock.Elapsed.TotalSeconds;
            if (!_finished && now - _lastFrame < MIN_FRAME_SECONDS) return;

            Viewport viewport = _device.Viewport;
            if (viewport.Width <= 0 || viewport.Height <= 0) return;

            _shown = _finished ? 1f : MathF.Max(_shown, Progress((float)now));
            Compose((float)now);
            Render(now);

            //The wait just ended was spent on the line just printed (or on the unnamed work after it)
            if (!double.IsNaN(_lastFrame) && now - _lastFrame > _longestGap)
            {
                _longestGap = now - _lastFrame;
                _longestGapFor = _lines.Count > 0 ? _lines[^1] : "the start";
            }
            _lastFrame = now;
            _frames++;
        }

        /// <summary>
        /// The load is over: the full bar and the last line, drawn once more; this start's timeline written for the next,
        /// and the <c>[loading]</c> line.
        /// </summary>
        public void Finish()
        {
            if (_disposed || _finished) return;
            float total = (float)_clock.Elapsed.TotalSeconds;
            _finished = true;
            Show();

            _timeline.Add((TOTAL_KEY, total));
            WriteTimeline();

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "[loading] {0:F2} s (the start it was measured against {1:F2} s), {2} frames, the longest wait {3:F2} s, for '{4}'",
                total, _referenceTotal, _frames, _longestGap, _longestGapFor));
        }

        /// <summary>The bar's share at <paramref name="seconds"/> into the load: the clock against the expected length, then a creep.</summary>
        private float Progress(float seconds)
        {
            float expected = MathF.Max(_pace * _referenceTotal, 0.5f);
            float share = seconds / expected;
            if (share <= KNEE) return share;

            //Joined at the knee with the clock's own slope, so the bar does not visibly slow at a point, and tending to the cap
            //slowly rather than at once: an exponential stood at 98 % by 1.13 times the expected length
            float reach = CAP - KNEE, past = share - KNEE;
            return KNEE + reach * past / (past + reach);
        }

        #region Composing the text screen

        private void Compose(float seconds)
        {
            Array.Fill(_chars, ' ');
            Array.Fill(_ink, Ink);
            Array.Fill(_paper, Color.Black);

            //The title bar, in reverse
            for (int column = 0; column < COLUMNS; column++) _paper[column] = Ink;
            Print(0, 1, "BUBBLE SHOOTER 3D", Color.Black);
            Print(0, COLUMNS - 1 - _version.Length, _version, Color.Black);

            ComposeBubbles(seconds);
            ComposeLogo();
            Print(NAME_ROW, (COLUMNS - NAME.Length) / 2, NAME, Ink);

            for (int column = 2; column < COLUMNS - 2; column++)
            {
                Put(LOG_TOP - 1, column, '─', Dim);
                Put(BAR_ROW - 1, column, '─', Dim);
            }

            ComposeLog(seconds);
            ComposeBar();

            //"Please wait", blinking, until the end
            string wait = !_finished && seconds % WAIT_PERIOD < WAIT_SHOWN ? "Please wait..." : "";
            Print(WAIT_ROW, (COLUMNS - wait.Length) / 2, wait, Ink);
        }

        private void ComposeLogo()
        {
            const int letterWidth = 10, gap = 2;
            int width = LogoLetters.Length * letterWidth + (LogoLetters.Length - 1) * gap;
            int left = (COLUMNS - width) / 2;

            //The shadow first, one row down and one column right, so the letters print over it: the console's own 3D
            for (int pass = 0; pass < 2; pass++)
                for (int letter = 0; letter < LogoLetters.Length; letter++)
                    for (int row = 0; row < 7; row++)
                        for (int pixel = 0; pixel < 5; pixel++)
                        {
                            if (LogoLetters[letter][row][pixel] != '#') continue;
                            int column = left + letter * (letterWidth + gap) + pixel * 2;
                            if (pass == 0)
                            {
                                Put(LOGO_ROW + row + 1, column + 1, '▒', Dim);
                                Put(LOGO_ROW + row + 1, column + 2, '▒', Dim);
                            }
                            else
                            {
                                Put(LOGO_ROW + row, column, '█', Bright);
                                Put(LOGO_ROW + row, column + 1, '█', Bright);
                            }
                        }
        }

        private void ComposeBubbles(float seconds)
        {
            int height = BUBBLE_BOTTOM - BUBBLE_TOP + 1;
            foreach ((int column, float speed, float phase) in Bubbles)
            {
                float risen = (seconds * speed + phase * height) % height;
                int row = BUBBLE_BOTTOM - (int)risen;

                //A bubble grows as it rises, as a real one does. The largest is two cells, "()": a cell is twice as tall as it
                //is wide, so any one-cell circle (O, a ring) stands as a tall oval and reads as a zero
                float share = risen / height;
                int wobble = (int)MathF.Round(MathF.Sin(seconds * 2.3f + phase * 9f) * 0.7f);
                if (share < 0.3f) Put(row, column + wobble, '.', Dim);
                else if (share < 0.65f) Put(row, column + wobble, 'o', Ink);
                else
                {
                    Put(row, column + wobble, '(', Bright);
                    Put(row, column + wobble + 1, ')', Bright);
                }
            }
        }

        private void ComposeLog(float seconds)
        {
            int count = _lines.Count + (_finished ? 1 : 0);
            int first = Math.Max(0, count - (LOG_ROWS - 1));
            int row = LOG_TOP;
            for (int index = first; index < _lines.Count; index++, row++)
            {
                string line = _lines[index];
                Print(row, LINE_COLUMN, line, Ink);
                for (int column = LINE_COLUMN + line.Length + 1; column < OK_COLUMN - 1; column++) Put(row, column, '.', Dim);
                Print(row, OK_COLUMN, "OK", Bright);
            }

            if (_finished) Print(row++, LINE_COLUMN, LAST_LINE, Bright);

            //The cursor on the next line, blinking, as the console waits for the next thing to say
            if (seconds % (2f * CURSOR_BLINK) < CURSOR_BLINK) Put(row, LINE_COLUMN, '_', Bright);
        }

        private void ComposeBar()
        {
            int halves = (int)(_shown * BAR_CELLS * 2f);
            int left = (COLUMNS - (BAR_CELLS + 8)) / 2;
            Put(BAR_ROW, left, '[', Ink);
            for (int cell = 0; cell < BAR_CELLS; cell++)
            {
                int filled = halves - cell * 2;
                if (filled >= 2) Put(BAR_ROW, left + 1 + cell, '█', Bright);
                else if (filled == 1) Put(BAR_ROW, left + 1 + cell, '▌', Bright);
                else Put(BAR_ROW, left + 1 + cell, '░', Dim);
            }
            Put(BAR_ROW, left + 1 + BAR_CELLS, ']', Ink);

            string percent = ((int)(_shown * 100f)).ToString(CultureInfo.InvariantCulture) + "%";
            Print(BAR_ROW, left + BAR_CELLS + 7 - percent.Length, percent, Bright);
        }

        private void Print(int row, int column, string text, Color ink)
        {
            for (int i = 0; i < text.Length; i++) Put(row, column + i, text[i], ink);
        }

        private void Put(int row, int column, char character, Color ink)
        {
            if (row < 0 || row >= ROWS || column < 0 || column >= COLUMNS) return;
            _chars[row * COLUMNS + column] = character;
            _ink[row * COLUMNS + column] = ink;
        }

        #endregion

        /// <summary>
        /// The text screen, centred at the largest whole multiple of its 640 by 400 pixels the window takes, with point
        /// sampling, so every pixel of the face is a hard square; a window smaller than that gets a fraction instead.
        /// </summary>
        private void Render(double seconds)
        {
            _device.SetRenderTarget(null);
            _device.Clear(Color.Black);

            Viewport viewport = _device.Viewport;
            float fit = MathF.Min(viewport.Width / (float)(COLUMNS * ConsoleFont.CELL_WIDTH),
                viewport.Height / (float)(ROWS * ConsoleFont.CELL_HEIGHT));
            float scale = fit >= 1f ? MathF.Floor(fit) : fit;
            float cellWidth = ConsoleFont.CELL_WIDTH * scale, cellHeight = ConsoleFont.CELL_HEIGHT * scale;
            Vector2 origin = new(MathF.Round((viewport.Width - COLUMNS * cellWidth) * 0.5f),
                MathF.Round((viewport.Height - ROWS * cellHeight) * 0.5f));

            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            for (int row = 0; row < ROWS; row++)
                for (int column = 0; column < COLUMNS; column++)
                {
                    int index = row * COLUMNS + column;
                    Vector2 at = origin + new Vector2(column * cellWidth, row * cellHeight);
                    if (_paper[index] != Color.Black)
                        _batch.Draw(_texel, at, null, _paper[index], 0f, Vector2.Zero, new Vector2(cellWidth, cellHeight),
                            SpriteEffects.None, 0f);

                    char character = _chars[index];
                    if (character == ' ') continue;
                    if (!_cells.TryGetValue(character, out int glyph)) glyph = _cells['?'];
                    _batch.Draw(_atlas, at, ConsoleFont.Source(glyph), _ink[index], 0f, Vector2.Zero, scale,
                        SpriteEffects.None, 0f);
                }
            _batch.End();

            //Testing only (loadingshot=): the drawn frame, before it is presented. A moment past the load's end is its last frame.
            bool due = false;
            while (_nextShot < _shots.Count && (seconds >= _shots[_nextShot] || _finished))
            {
                _nextShot++;
                due = true;
            }
            if (due)
            {
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[loadingshot] +{0:F2} s, the bar at {1:F3}, {2} lines",
                    seconds, _shown, _lines.Count));
                _save("Loading");
            }

            _device.Present();
            //A phone's swap (#1341): its Present leaves the frame in the back buffer
            Swap?.Invoke();
        }

        #region The timeline file

        /// <summary>
        /// Fills <paramref name="reference"/> with the last start's lines from <paramref name="path"/>, or with
        /// <paramref name="table"/> when there is no readable file, and returns the whole length.
        /// </summary>
        private static float ReadReference(string path, (string Line, float Seconds)[] table, Dictionary<string, float> reference)
        {
            try
            {
                if (path != null && File.Exists(path))
                {
                    foreach (string entry in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        int tab = entry.IndexOf('\t');
                        if (tab <= 0) continue;
                        if (float.TryParse(entry.AsSpan(0, tab), NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds)
                            && seconds > 0f && float.IsFinite(seconds))
                            reference[entry[(tab + 1)..]] = seconds;
                    }
                    if (reference.TryGetValue(TOTAL_KEY, out float read)) return read;
                    reference.Clear();
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"[loading] The last start's timeline could not be read ({exception.Message}); the reference start's stands");
                reference.Clear();
            }

            foreach ((string line, float seconds) in table) reference[line] = seconds;
            return reference[TOTAL_KEY];
        }

        private void WriteTimeline()
        {
            if (_timelinePath == null || _shots.Count > 0) return;
            try
            {
                StringBuilder text = new();
                foreach ((string line, float seconds) in _timeline)
                    text.Append(seconds.ToString("F3", CultureInfo.InvariantCulture)).Append('\t').Append(line).Append('\n');
                AtomicFile.WriteText(_timelinePath, text.ToString(), null);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"[loading] This start's timeline could not be kept ({exception.Message})");
            }
        }

        #endregion

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _batch.Dispose();
            _atlas.Dispose();
            _texel.Dispose();
        }

        private const uint PM_NOREMOVE = 0x0000;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeMessage
        {
            public IntPtr Handle;
            public uint Message;
            public IntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int X, Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PeekMessage(out NativeMessage message, IntPtr window, uint filterMin, uint filterMax, uint remove);
    }
}
