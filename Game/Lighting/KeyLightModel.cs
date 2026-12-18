using BS3D.Screens;
using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Tools;
using System;

namespace BS3D.Lighting
{
    /// <summary>The keys the game lights by name (#987): the ones play is driven with, and the four the loaded ball and the queue are shown on.</summary>
    internal enum LitKey { Space, E, Q, R, W, A, S, D, F1, F2, F3, F4 }

    /// <summary>What the keyboard is showing: the menus, the level being played, or the ending on the result page.</summary>
    internal enum KeyLightMode { Idle, Playing, Won, Lost }

    /// <summary>
    /// What one frame asks the keyboard to show (#987), read off the game by <c>BS3DGame.UpdateKeyboardLights</c>. Colours are what the
    /// LEDs are sent, 0 to 1: the rounds are the keyboard's own palette (<see cref="KeyLightModel.BallLed"/>, #1333), not the balls' tints.
    /// </summary>
    internal struct KeyLightInput
    {
        public KeyLightMode Mode;

        /// <summary>The wall clock, in seconds, for what blinks and drifts.</summary>
        public float Clock;

        /// <summary>Seconds since <see cref="Mode"/> began, for what plays once (the ending's rainbow).</summary>
        public float ModeSeconds;

        /// <summary>The round in the bore, while playing. With <see cref="HasLoaded"/> false (no balls left) its keys go dark.</summary>
        public Vector3 Loaded;

        public bool HasLoaded;

        /// <summary>
        /// How many of the queue's colours (the caller's array: the balls after <see cref="Loaded"/>, next first) are real: fewer near
        /// the end of the budget.
        /// </summary>
        public int QueueCount;

        /// <summary>The cup the ending earned, 1 (Bronze) to <see cref="KeyLightModel.CUPS"/> (Diamond), when <see cref="Mode"/> is Won.</summary>
        public int Stars;

        /// <summary>
        /// Whether <see cref="Stars"/> is final (#1258). A clear is Won from the moment the field empties, but its stars are known only
        /// once the record is made, after the spare volley has added its balls: until then the rainbow holds, and the cup waits.
        /// </summary>
        public bool CupKnown;

        /// <summary>Seconds since <see cref="CupKnown"/> became true, for the rainbow's last sweep and the cup's handover.</summary>
        public float CupSeconds;

        /// <summary>The keys a tutorial card is asking for, a bit per <see cref="LitKey"/>: they blink white over the rest.</summary>
        public int TutorialKeys;

        /// <summary>
        /// Whether the warning at the last three shots is striking (#1292), and how long ago it began
        /// (<see cref="LastShotsWarning.Age"/>). Read while <see cref="KeyLightMode.Playing"/> alone.
        /// </summary>
        public bool Warning;
        public float WarningSeconds;

        /// <summary>
        /// The line's alarm (#1357, <see cref="LineAlarm.Glow"/>), 0 to 1: the board's edges swell red while the cluster is under the
        /// line. Read while <see cref="KeyLightMode.Playing"/> alone.
        /// </summary>
        public float LineAlarm;
    }

    /// <summary>
    /// One keyboard's lamps as the model needs them (#987): how many, where each sits across the board (0 at the left edge, 1 at the
    /// right), and which lamps each <see cref="LitKey"/> is. Built once for a device by the platform backend from what the device reports
    /// (<c>Platform/KeyboardLights</c>), and by the tests by hand.
    /// </summary>
    internal sealed class KeyLightLayout
    {
        public readonly int LampCount;

        /// <summary>Each lamp's place across the board, 0 to 1 left to right.</summary>
        public readonly float[] X;

        /// <summary>The lamps of each <see cref="LitKey"/>, indexed by it; empty for a key the device does not have.</summary>
        public readonly int[][] KeyLamps;

        public KeyLightLayout(float[] x, int[][] keyLamps)
        {
            if (keyLamps.Length != KeyLightModel.KEY_COUNT) throw new ArgumentException($"{KeyLightModel.KEY_COUNT} keys expected", nameof(keyLamps));

            LampCount = x.Length;
            X = x;
            KeyLamps = keyLamps;
        }
    }

    /// <summary>
    /// <b>What the player's backlit keyboard shows</b> (#987), as a pure function of the game's state, so the tests hold it without a
    /// device (<c>KeyLightModelTests</c>) and the backend only sends it. The owner's ask (2026-10-22): the colour of the ball about to
    /// be fired, the balls coming after it, a rainbow and the cup's colour at a clear and red at a loss, and the keys a tutorial card
    /// asks for blinking white.
    /// <list type="bullet">
    /// <item><description><b>Playing</b>: the whole board in the loaded ball's colour at <see cref="PLAY_BASE"/>, Space (which fires) at
    /// full, and F1 to F4 the balls the strip on screen shows, in its order and at full (#1385): F1 the loaded one, F2 to F4 the three
    /// after it. A wildcard's keys cycle with it and a cutter's take the Cut's accent, because the tint is the one the muzzle collar and the
    /// aim beam are given.</description></item>
    /// <item><description><b>A tutorial card</b> that asks for a key makes it blink white at <see cref="BLINK_HERTZ"/>.</description></item>
    /// <item><description><b>The last three shots</b> (#1292): the whole board flashes <see cref="LOSS_RED"/> three times, dark between,
    /// on the strikes of the warning's sound, and is the queue again. Dark between and not the loaded ball, so a red round's board
    /// flashes as plainly as a blue one's. Not while a card blinks its keys: the card is asking the player for something.</description></item>
    /// <item><description><b>The line's alarm</b> (#1357): while the cluster is under the line the board's left and right edges swell
    /// towards <see cref="LOSS_RED"/> (<see cref="LineAlarmEdge"/>), as the frame's edges do, over the playing board, and Space and the
    /// queue stay as they are. Never the whole board, which is the loss's, and not while a card blinks its keys.</description></item>
    /// <item><description><b>Won</b>, from the moment the field empties (#1258): a full-brightness pastel rainbow
    /// (<see cref="WonRainbow"/>), sweeps across the board through the clear's beat and the spare volley, and
    /// <see cref="RAINBOW_SECONDS"/> more once the stars are known, then the board settles into the cup's colour
    /// (<see cref="CupColour"/>), breathing, with a Diamond's keys twinkling white. At the loud end on purpose: the owner's standing
    /// ruling on celebrations.</description></item>
    /// <item><description><b>Lost</b>: red, pulsing slowly, with a pale-red beam sweeping across it once a pulse, as a beacon's lamp
    /// turning (<see cref="Siren"/>, #1291), whether the cluster reached the line (from the moment it does, through the camera's hold
    /// at the crossing) or the balls ran out.</description></item>
    /// <item><description><b>Idle</b> (the menus, a pause): a dim rainbow drifting slowly across the board, so the game still owns the
    /// keyboard it took without shouting over a menu.</description></item>
    /// </list>
    /// </summary>
    internal static class KeyLightModel
    {
        public const int KEY_COUNT = 12;

        /// <summary>The keys the loaded ball and the queue stand on, F1 on: one for each ball the strip on screen shows.</summary>
        public const int QUEUE_KEYS = Magazine.READOUT_SIZE;

        /// <summary>The cups, Bronze to Diamond: <c>TrophyPodium.TIERS</c>.</summary>
        public const int CUPS = 4;

        /// <summary>The rest of the board while playing, as a share of the loaded colour: Space and the queue stand out above it.</summary>
        public const float PLAY_BASE = 0.4f;

        /// <summary>How often a key a card asks for blinks, on and off, in hertz.</summary>
        public const float BLINK_HERTZ = 2f;

        /// <summary>
        /// How long the clear's rainbow sweeps on once the stars are known (<see cref="KeyLightInput.CupSeconds"/>) before the cup's
        /// colour takes over, in seconds. It has swept through the clear's beat and the spare volley before that (#1258).
        /// </summary>
        public const float RAINBOW_SECONDS = 3f;

        /// <summary>How long the rainbow takes to hand over to the cup's colour, in seconds.</summary>
        public const float CUP_FADE_SECONDS = 0.6f;

        /// <summary>How fast the rainbow runs across the board, in boards a second, and how much of the hue one board spans.</summary>
        public const float RAINBOW_SPEED = 0.9f, RAINBOW_SPAN = 1f;

        /// <summary>The cup's breathing: its period in seconds and the darkest it gets, as a share of full.</summary>
        public const float CUP_BREATH_SECONDS = 2f, CUP_BREATH_LOW = 0.7f;

        /// <summary>A Diamond's twinkles: how many times a second they move on, and the share of keys lit at once.</summary>
        public const float TWINKLE_HERTZ = 6f, TWINKLE_SHARE = 0.1f;

        /// <summary>The loss's red and its pulse: the period in seconds and the darkest it gets.</summary>
        public static readonly Vector3 LOSS_RED = new(1f, 0.04f, 0.02f);
        public const float LOSS_PULSE_SECONDS = 1.25f, LOSS_LOW = 0.35f;

        /// <summary>
        /// The beam turning over the loss's red (#1291): half its width in boards, and how far its very middle goes from
        /// <see cref="LOSS_RED"/> to white. ⚠ Little on purpose: an LED gives light in proportion to its value, so a quarter of the way
        /// is already a plainly lighter red, and (1, 0.5, 0.45) shows on the G513 as a salmon pink.
        /// </summary>
        public const float SIREN_HALF_WIDTH = 0.3f, SIREN_WHITE = 0.25f;

        /// <summary>
        /// How far in from each side of the board the line's alarm reaches (#1357), in boards: full red at the edge, none this far in,
        /// so the middle fifth of the board, Space's, keeps the playing colours and the board never reads as the loss's.
        /// </summary>
        public const float LINE_ALARM_REACH = 0.4f;

        /// <summary>How fast the beam crosses, in boards a second: in from one edge and out over the other once a pulse.</summary>
        public const float SIREN_SPEED = (1f + 2f * SIREN_HALF_WIDTH) / LOSS_PULSE_SECONDS;

        /// <summary>The menus' drifting rainbow: its brightness, its saturation, and how fast it drifts in turns of the hue a second.</summary>
        public const float IDLE_VALUE = 0.22f, IDLE_SATURATION = 0.75f, IDLE_DRIFT = 0.02f;

        /// <summary>
        /// The four cups' colours on a keyboard, Bronze to Diamond. Not the podium's metals (<c>TrophyPodium</c>'s finishes): an LED has
        /// no specular, and a silver and a diamond read as the same white, so each is pushed to a hue of its own that still names its metal.
        /// </summary>
        private static readonly Vector3[] CUP_COLOURS =
        {
            new(1f, 0.42f, 0.1f),   //Bronze: a warm orange
            new(0.7f, 0.78f, 0.9f), //Silver: a cool white
            new(1f, 0.72f, 0.08f),  //Gold
            new(0.45f, 0.85f, 1f),  //Diamond: an icy blue, and twinkles on top
        };

        /// <summary>The colour of the cup <paramref name="stars"/> earns, clamped to Bronze to Diamond.</summary>
        public static Vector3 CupColour(int stars) => CUP_COLOURS[Math.Clamp(stars, 1, CUPS) - 1];

        /// <summary>
        /// <b>The keyboard's own colour for each ball colour</b> (#1333), indexed by the <see cref="BallType"/>'s byte (0 unused), as the
        /// LED is sent it. Not the ball's tint (<c>BasicEffectParamsProvider.GetDiffuseTintByType</c>), which until #1333 was sent as it
        /// is: an sRGB multiplier for the ball's shader, paler than the light a screen gives it (blue at HSV saturation 0.55 against 0.83,
        /// the beige ball 0.27), and the keys were "far off" their balls (the owner).
        /// <para>
        /// Each began as the tint decoded to light with its brightest channel raised to full, as the clear's rainbow is (<see cref="WonRainbow"/>),
        /// moved where a key cannot show the colour (a key has no beige, silver or black, and brown, olive and navy are their neighbours'
        /// hues darker, so those stand in at a lower brightness), and was then judged by the owner's eye on his G513 against the screen
        /// (<c>keytest</c>, 2026-12-08, twice). Eight were right as decoded. The other five showed two things. <b>A second channel well
        /// under the first shows less on the keys than its share</b>, and the more so the dimmer the key: orange at 0.2 of green read red,
        /// brown at 0.27 and still at 0.4 of its red read red, the warm white at 0.4 of blue a light yellow. <b>And near-equal channels read
        /// green</b>: the silver at (0.44, 0.45, 0.42) read green-cyan, the warm white at (1, 0.84, 0.62) a little green, and at 0.6 of
        /// blue over 0.45 of red the silver was the blue ball's light blue. So a white here is red over green over blue. Another keyboard may
        /// want a table of its own; <c>keytest</c> is how to find it.
        /// </para>
        /// </summary>
        private static readonly Vector3[] BALL_LEDS =
        {
            Vector3.Zero,                  //0: no colour
            new(1f, 0.03f, 0.03f),         //red
            new(0.05f, 1f, 0.05f),         //green
            new(0.1f, 0.25f, 1f),          //blue: the tint's sky-leaning blue, decoded
            new(1f, 0.78f, 0.64f),         //white, drawn beige: a warm white, blue enough not to read yellow, green low enough not to read green
            new(0.02f, 0.85f, 1f),         //cyan
            new(1f, 0.02f, 0.8f),          //magenta
            new(1f, 0.55f, 0f),            //yellow
            new(0.07f, 0.07f, 0.09f),      //black: a key cannot be black, so a dim cool glow, still a key that is lit
            new(1f, 0.36f, 0f),            //orange: green enough to leave red, short of yellow's
            new(0.5f, 0.25f, 0.03f),       //brown: orange's hue, darker, and with more of its green, which a dim key shows less
            new(0.46f, 0.4f, 0.36f),       //silver: a dim white, red over green over blue; equal channels read green-cyan
            new(0.08f, 0.04f, 0.7f),       //navy: a deeper, more violet blue than blue's, darker
            new(0.45f, 0.56f, 0f),         //olive: a yellow-green, darker than green
        };

        /// <summary>The Cutter's accent on the keys (#766's <c>CutterAccent</c>, a warm white, decoded): a cutter's colour is never seen.</summary>
        public static readonly Vector3 CUTTER_LED = new(1f, 0.9f, 0.72f);

        /// <summary>The keyboard's colour for <paramref name="type"/> (<see cref="BALL_LEDS"/>); none for a type past the table.</summary>
        public static Vector3 BallLed(BallType type) => (byte)type < BALL_LEDS.Length ? BALL_LEDS[(byte)type] : Vector3.Zero;

        /// <summary>How many ball colours the keyboard knows: <see cref="BALL_LEDS"/> but its empty first entry.</summary>
        public static int BallLedCount => BALL_LEDS.Length - 1;

        /// <summary>
        /// How long the <c>keytest</c> board (#1333, <see cref="ComposeTest"/>) shows each ball colour, in seconds: long enough to look
        /// from the keys to the screen and back.
        /// </summary>
        public const float TEST_STEP_SECONDS = 3f;

        /// <summary>The ball colour the <c>keytest</c> board is showing <paramref name="seconds"/> into its run, 1 to <see cref="BallLedCount"/>.</summary>
        public static BallType TestColour(float seconds) =>
            (BallType)(1 + (int)MathF.Floor(Math.Max(0f, seconds) / TEST_STEP_SECONDS) % BallLedCount);

        /// <summary>
        /// <b>The keyboard's calibration board</b> (#1333, the <c>keytest</c> argument): each ball colour in turn for
        /// <see cref="TEST_STEP_SECONDS"/>, laid out exactly as play lays out a loaded round of it (the board at <see cref="PLAY_BASE"/>,
        /// Space and F1 at full) with the next three colours on F2 to F4, so what the owner judges on his keyboard is what play shows him.
        /// The screen names the colour (<c>BS3DGame.DrawKeyTest</c>). Allocates nothing.
        /// </summary>
        public static void ComposeTest(float seconds, KeyLightLayout layout, Vector3[] lamps)
        {
            int count = Math.Min(layout.LampCount, lamps.Length);
            BallType showing = TestColour(seconds);
            Vector3 loaded = BallLed(showing);

            Fill(lamps, count, loaded * PLAY_BASE);
            Paint(layout, LitKey.Space, loaded, lamps);
            for (int i = 0; i < QUEUE_KEYS; i++)
                Paint(layout, LitKey.F1 + i, BallLed((BallType)(1 + ((byte)showing - 1 + i) % BallLedCount)), lamps);
        }

        /// <summary>
        /// The keys a tutorial card asks for on a keyboard, as <see cref="KeyLightInput.TutorialKeys"/>' bits: what the card's own
        /// glyph and words name for the keyboard and mouse (<c>Tutorial</c>'s definitions), at its <paramref name="step"/> - the
        /// lean-and-walk card asks for the right button first and A and D second. Fire's card shows the mouse and says "Space fires
        /// too", so Space blinks. A card about the mouse, the rules or a ball's kind lights nothing.
        /// </summary>
        public static int KeysFor(Tutorial.Lesson? lesson, int step) => lesson switch
        {
            Tutorial.Lesson.Fire => Bit(LitKey.Space),
            Tutorial.Lesson.Traverse => Bit(LitKey.A) | Bit(LitKey.D),
            Tutorial.Lesson.Walk => Bit(LitKey.W) | Bit(LitKey.S),
            Tutorial.Lesson.Combine when step > 0 => Bit(LitKey.A) | Bit(LitKey.D),
            Tutorial.Lesson.Prism => Bit(LitKey.E),
            Tutorial.Lesson.Cut => Bit(LitKey.R),
            _ => 0,
        };

        public static int Bit(LitKey key) => 1 << (int)key;

        /// <summary>
        /// Fills <paramref name="lamps"/> (one colour a lamp of <paramref name="layout"/>, 0 to 1 a channel) with what
        /// <paramref name="input"/> asks for. <paramref name="queue"/> holds the balls after the loaded one, next first. Allocates nothing.
        /// <para>
        /// A lamp holds the value its LED is sent, as it is (<c>KeyboardLights.ToColour</c>: 8 bits a channel, no gamma). The loaded round
        /// and the queue are the keyboard's own palette (<see cref="BallLed"/>, #1333), and the clear's rainbow (<see cref="WonRainbow"/>) is
        /// decoded to light; the cups, the loss's red, the idle drift and a card's white are authored for the keys as they are.
        /// </para>
        /// </summary>
        public static void Compose(in KeyLightInput input, Vector3[] queue, KeyLightLayout layout, Vector3[] lamps)
        {
            int count = Math.Min(layout.LampCount, lamps.Length);

            switch (input.Mode)
            {
                case KeyLightMode.Playing:
                    Vector3 loaded = input.HasLoaded ? input.Loaded : Vector3.Zero;
                    Fill(lamps, count, loaded * PLAY_BASE);

                    //The line's alarm (#1357) under Space and the queue, which stay readable over it
                    if (input.LineAlarm > 0f && input.TutorialKeys == 0)
                        for (int i = 0; i < count; i++)
                            lamps[i] = Vector3.Lerp(lamps[i], LOSS_RED, input.LineAlarm * LineAlarmEdge(layout.X[i]));

                    //F1 the ball about to fire and the queue from F2 (#1385), the strip's own balls in the strip's order
                    Paint(layout, LitKey.Space, loaded, lamps);
                    Paint(layout, LitKey.F1, loaded, lamps);
                    for (int i = 0; i < QUEUE_KEYS - 1; i++)
                        Paint(layout, LitKey.F2 + i, i < input.QueueCount && i < queue.Length ? queue[i] : Vector3.Zero, lamps);

                    if (input.Warning && input.TutorialKeys == 0)
                        Fill(lamps, count, LOSS_RED * LastShotsWarning.Strike(input.WarningSeconds));
                    break;

                case KeyLightMode.Won:
                    ComposeWon(input, layout, lamps, count);
                    break;

                case KeyLightMode.Lost:
                    for (int i = 0; i < count; i++) lamps[i] = Siren(layout.X[i], input.ModeSeconds);
                    break;

                default:
                    for (int i = 0; i < count; i++)
                        lamps[i] = Hsv(layout.X[i] * RAINBOW_SPAN * 0.5f + input.Clock * IDLE_DRIFT, IDLE_SATURATION, IDLE_VALUE);
                    break;
            }

            //A card's keys blink over whatever the mode drew, on for the first half of each beat
            if (input.TutorialKeys != 0 && Fraction(input.Clock * BLINK_HERTZ) < 0.5f)
                for (int key = 0; key < KEY_COUNT; key++)
                    if ((input.TutorialKeys & (1 << key)) != 0) Paint(layout, (LitKey)key, Vector3.One, lamps);
        }

        private static void ComposeWon(in KeyLightInput input, KeyLightLayout layout, Vector3[] lamps, int count)
        {
            float t = input.ModeSeconds;
            Vector3 cup = CupColour(input.Stars);
            float breath = CUP_BREATH_LOW + (1f - CUP_BREATH_LOW) * Wave(t / CUP_BREATH_SECONDS);

            //0 while the rainbow runs, 1 once the cup's colour has taken over: never before the stars are known (#1258), and the sweep
            //keeps its own clock across that moment, so it runs on without a jump
            float cupShare = input.CupKnown ? Math.Clamp((input.CupSeconds - RAINBOW_SECONDS) / CUP_FADE_SECONDS, 0f, 1f) : 0f;
            int twinkleBeat = (int)MathF.Floor(input.Clock * TWINKLE_HERTZ);

            for (int i = 0; i < count; i++)
            {
                Vector3 settled = cup * breath;
                if (input.Stars >= CUPS && Hash(i, twinkleBeat) < TWINKLE_SHARE) settled = Vector3.One;

                lamps[i] = cupShare >= 1f
                    ? settled
                    : Vector3.Lerp(WonRainbow(layout.X[i] * RAINBOW_SPAN - t * RAINBOW_SPEED), settled, cupShare);
            }
        }

        /// <summary>
        /// The clear's rainbow at <paramref name="turn"/> (any value, one rainbow a turn, red at 0 and then yellow, green, cyan, blue
        /// and violet, as <see cref="Hsv"/> runs): the <see cref="Pastel"/> (#1201, once NEW BEST's fill, which is a gold badge since #1307),
        /// sent as the light a screen gives off for it, with its brightest channel at full.
        /// <para>
        /// The pastel's colours are sRGB values, which a screen decodes before it lights a pixel. The keyboard is sent its values as they
        /// are (<c>KeyboardLights.ToColour</c>, no gamma), and a key's LED is taken to give light in proportion to them, so the pastel's
        /// values sent raw would light every channel of every key at no less than <see cref="PASTEL_LIFT"/> of full: near white, which
        /// the owner ruled out. Decoded first, the values keep HSV saturation 0.63 to 0.72 round the wheel against the pure spectrum's 1:
        /// on an LED that lights in proportion, the keys give the light a screen gives for the pastel, a soft colour and never white.
        /// A keyboard that applies a gamma of its own would show them deeper, never paler (at 2.2, saturation 0.89 to 0.94, close to the
        /// spectrum).
        /// </para>
        /// </summary>
        public static Vector3 WonRainbow(float turn)
        {
            Vector3 light = ColorSpace.SrgbToLinear(Pastel(turn));
            return light / MathF.Max(light.X, MathF.Max(light.Y, light.Z));
        }

        /// <summary>The darkest any channel of <see cref="Pastel"/> gets: the rainbow lifted this far towards white, which makes it pastel.</summary>
        public const float PASTEL_LIFT = 0.52f;

        /// <summary>
        /// One whole pastel rainbow in the turn from 0 to 1 and round again, as sRGB in 0 to 1: red at 0, then yellow, green, cyan, blue and
        /// violet. Three raised cosines a third of a turn apart, which sum to a constant, so the lightness never swings as the hue goes
        /// round, each channel from <see cref="PASTEL_LIFT"/> to 1.
        /// </summary>
        public static Vector3 Pastel(float turn) => new(
            PastelChannel(turn, 0f),
            PastelChannel(turn, 1f / 3f),
            PastelChannel(turn, 2f / 3f));

        private static float PastelChannel(float turn, float shift) =>
            PASTEL_LIFT + (1f - PASTEL_LIFT) * (0.5f + 0.5f * MathF.Cos(MathF.Tau * (turn - shift)));

        /// <summary>
        /// The loss's board at <paramref name="x"/> across it, <paramref name="seconds"/> into the loss (#1291): the slow red pulse, and
        /// over it a beam of lighter red going from left to right.
        /// <para>
        /// <b>One lamp turning, not two effects.</b> The beam passes once a pulse and is over the middle as the red is at its darkest,
        /// and the red is full again while the beam is off the board, turned away. With a period of its own it would drift against the
        /// pulse, and be lost on the red whenever it crossed at full.
        /// </para>
        /// <para>
        /// <b>The white is the beam's alone</b>, and its middle's more than its edges': mixed into the whole board it is a pink board.
        /// Red is the highest channel everywhere, and full at the beam's middle.
        /// </para>
        /// </summary>
        public static Vector3 Siren(float x, float seconds)
        {
            float turn = seconds / LOSS_PULSE_SECONDS;
            float pulse = LOSS_LOW + (1f - LOSS_LOW) * Wave(turn);

            float centre = Fraction(turn) * (1f + 2f * SIREN_HALF_WIDTH) - SIREN_HALF_WIDTH;
            float off = MathF.Abs(x - centre) / SIREN_HALF_WIDTH;
            float beam = off < 1f ? Wave(off * 0.5f) : 0f;

            return Vector3.Lerp(LOSS_RED, Vector3.One, SIREN_WHITE * beam * beam) * MathHelper.Lerp(pulse, 1f, beam);
        }

        /// <summary>
        /// How much of the line's alarm a lamp at <paramref name="x"/> across the board takes (#1357): 1 at either edge, down along a
        /// smoothstep to none at <see cref="LINE_ALARM_REACH"/> in, the keyboard's own frame edges.
        /// </summary>
        public static float LineAlarmEdge(float x)
        {
            float t = Math.Clamp(MathF.Min(x, 1f - x) / LINE_ALARM_REACH, 0f, 1f);
            return 1f - t * t * (3f - 2f * t);
        }

        private static void Fill(Vector3[] lamps, int count, Vector3 colour)
        {
            for (int i = 0; i < count; i++) lamps[i] = colour;
        }

        private static void Paint(KeyLightLayout layout, LitKey key, Vector3 colour, Vector3[] lamps)
        {
            int[] indices = layout.KeyLamps[(int)key];
            for (int i = 0; i < indices.Length; i++)
                if ((uint)indices[i] < (uint)lamps.Length) lamps[indices[i]] = colour;
        }

        //0 to 1 and back, a cosine, once per unit of t; 1 at t = 0
        private static float Wave(float t) => 0.5f + 0.5f * MathF.Cos(MathHelper.TwoPi * t);

        private static float Fraction(float x) => x - MathF.Floor(x);

        //A fixed scatter in 0 to 1 per lamp and beat, so the twinkles are the same on every run
        private static float Hash(int lamp, int beat)
        {
            uint h = (uint)lamp * 0x9E3779B1u ^ (uint)beat * 0x85EBCA77u;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }

        /// <summary>A hue (in turns, any value), saturation and value to sRGB 0 to 1.</summary>
        public static Vector3 Hsv(float hue, float saturation, float value)
        {
            float h = Fraction(hue) * 6f;
            float c = value * saturation;
            float x = c * (1f - MathF.Abs(h % 2f - 1f));
            float m = value - c;

            Vector3 rgb = h < 1f ? new Vector3(c, x, 0f)
                : h < 2f ? new Vector3(x, c, 0f)
                : h < 3f ? new Vector3(0f, c, x)
                : h < 4f ? new Vector3(0f, x, c)
                : h < 5f ? new Vector3(x, 0f, c)
                : new Vector3(c, 0f, x);

            return rgb + new Vector3(m);
        }
    }
}
