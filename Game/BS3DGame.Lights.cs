using BS3D.Lighting;
using BS3D.Platform;
using BS3D.Screens;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using System;

namespace BS3D
{
    public partial class BS3DGame
    {
        //The keyboard's lights (#987): what was composed last, the colours of the balls after the loaded one, and the mode the board
        //is in and since when
        private Vector3[] _lightLamps = Array.Empty<Vector3>();
        private readonly Vector3[] _lightQueue = new Vector3[Magazine.READOUT_SIZE - 1];
        private KeyLightMode _lightMode = KeyLightMode.Idle;
        private float _lightModeSince;
        private bool _lightsWereShown;

        //When a Won ending's stars became known (#1258): the rainbow sweeps its last RAINBOW_SECONDS from here. NaN while they are not
        private float _lightCupSince = float.NaN;

        //Testing only (#1333, "keytest"): the keyboard shows its calibration board instead of the game, and the screen names its colour
        private bool _keyTest;

        //The thirteen ball colours' names, by BallType's byte, for the calibration board's legend (BallType's own comments)
        private static readonly string[] KEY_TEST_NAMES =
            { "", "red", "green", "blue", "white (beige)", "cyan", "magenta", "yellow", "black", "orange", "brown", "silver", "navy", "olive" };

        /// <summary>
        /// The backlit keyboard's frame (#987): what the stack is showing, composed into one colour a lamp
        /// (<see cref="KeyLightModel.Compose"/>, no allocation) and handed to the backend, which sends it off the frame at the
        /// device's pace. Started the first time it is wanted, so a player who has turned the lights off never has the keyboard
        /// opened at all, and never in a capture run, which films the game and has no hands on the keyboard. Only while the window
        /// is active: Windows gives the lamps to the app in the foreground and drops anyone else's writes, and the board is sent
        /// whole again the frame the window comes back.
        /// </summary>
        private void UpdateKeyboardLights()
        {
            bool wanted = _effective.KeyboardLighting && _capture == null;
            if (wanted) KeyboardLights.Start();
            KeyboardLights.SetWanted(wanted);

            KeyLightLayout layout = KeyboardLights.Layout;
            if (!wanted || layout == null || !IsActive)
            {
                _lightsWereShown = false;
                return;
            }

            //A new array only when a keyboard with another number of lamps has been found
            if (_lightLamps.Length != layout.LampCount) _lightLamps = new Vector3[layout.LampCount];

            //The calibration board (#1333) in place of whatever the game is showing, on the clock its legend reads
            if (_keyTest)
            {
                KeyLightModel.ComposeTest(_wallClock, layout, _lightLamps);
                KeyboardLights.Submit(_lightLamps, resend: !_lightsWereShown);
                _lightsWereShown = true;
                return;
            }

            KeyLightInput input = new() { Clock = _wallClock };
            KeyLightMode mode = KeyLightMode.Idle;
            bool cupKnown = false;

            //The ending is the result page's own figures (a page the `result` argument stages too), or, before that page, the
            //level's own ending from the moment it is decided (#1258: the cleared beat, its spare volley, the line loss's hold),
            //with its stars once its record is made (the campaign's finale stands in front of the page). Play is the level itself
            //on top: a pause or the note page over it is the menus' board
            if (_screens.Contains<ResultPage>())
            {
                LevelResult result = _resultPage.Result;
                mode = result.Cleared ? KeyLightMode.Won : KeyLightMode.Lost;
                input.Stars = result.Stars;
                cupKnown = true;
            }
            else if (_gameplayScreen is { IsBuilt: true } play && _screens.Contains<GameplayScreen>() && !_screens.Contains<PausePage>())
            {
                if (play.KeyLightEnding(out bool cleared, out int stars, out bool final))
                {
                    mode = cleared ? KeyLightMode.Won : KeyLightMode.Lost;
                    input.Stars = stars;
                    cupKnown = final;
                }
                else if (_screens.Active is GameplayScreen)
                {
                    mode = KeyLightMode.Playing;
                    play.FillKeyLights(ref input, _lightQueue);
                }
            }

            if (mode != _lightMode)
            {
                _lightMode = mode;
                _lightModeSince = _wallClock;
            }
            input.Mode = mode;
            input.ModeSeconds = _wallClock - _lightModeSince;

            //The cup's clock starts the first frame a Won ending's stars are known, and stops when they are not
            cupKnown &= mode == KeyLightMode.Won;
            if (!cupKnown) _lightCupSince = float.NaN;
            else if (float.IsNaN(_lightCupSince)) _lightCupSince = _wallClock;
            input.CupKnown = cupKnown;
            input.CupSeconds = cupKnown ? _wallClock - _lightCupSince : 0f;

            KeyLightModel.Compose(input, _lightQueue, layout, _lightLamps);
            KeyboardLights.Submit(_lightLamps, resend: !_lightsWereShown);
            _lightsWereShown = true;
        }

        //The calibration board's legend (#1333), built once: "3 of 13: blue" for each colour and the numbers under the swatches
        private static readonly string[] KEY_TEST_LABELS = KeyTestStrings(label: true);
        private static readonly string[] KEY_TEST_NUMBERS = KeyTestStrings(label: false);
        private const string KEY_TEST_TITLE = "Keyboard test (#1333): which colour is off on the keys?";
        private const string KEY_TEST_NOTE = "As in play: the board at 0.4, Space and F1 at full, F2 to F4 the next three.";

        private static string[] KeyTestStrings(bool label)
        {
            string[] strings = new string[KEY_TEST_NAMES.Length];
            for (int i = 1; i < strings.Length; i++)
                strings[i] = label ? $"{i} of {strings.Length - 1}: {KEY_TEST_NAMES[i]}" : i.ToString(System.Globalization.CultureInfo.InvariantCulture);

            return strings;
        }

        /// <summary>
        /// The calibration board's legend over the frame (#1333, the <c>keytest</c> argument): the colour the keys are showing now,
        /// large, by number and name, and the thirteen in a row with it marked, each in the colour the HUD's strip gives it
        /// (<see cref="PlayHud.TypeColor"/>), so the owner can say "7 is too green" looking from the keys to the screen. On the
        /// clock the board itself runs on (<see cref="KeyLightModel.TestColour"/>), so the two never disagree.
        /// </summary>
        private void DrawKeyTest()
        {
            BallType showing = KeyLightModel.TestColour(_wallClock);
            int count = KeyLightModel.BallLedCount;
            int width = GraphicsDevice.PresentationParameters.BackBufferWidth;

            SpriteFontBase big = MenuFontHeading, small = MenuFontSmall;
            int swatch = Scaled(110), gap = Scaled(18), pad = Scaled(40), mark = Scaled(8);
            int rowWidth = count * swatch + (count - 1) * gap;
            int plateWidth = rowWidth + 2 * pad;
            int left = (width - plateWidth) / 2, top = Scaled(40);
            int bigSwatch = (int)big.LineHeight;
            int plateHeight = 2 * pad + (int)(small.LineHeight * 3 + big.LineHeight) + swatch + 4 * gap;

            _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
            _spriteBatch.Draw(_scrimTexel, new Rectangle(left, top, plateWidth, plateHeight), new Color(0, 0, 0, 210));

            float y = top + pad;
            small.DrawText(_spriteBatch, KEY_TEST_TITLE, new Vector2(left + pad, y), MENU_TEXT_BODY);
            y += small.LineHeight + gap;

            _spriteBatch.Draw(_scrimTexel, new Rectangle(left + pad, (int)y, bigSwatch, bigSwatch), PlayHud.TypeColor(showing));
            big.DrawText(_spriteBatch, KEY_TEST_LABELS[(int)showing], new Vector2(left + pad + bigSwatch + gap, y), MENU_TEXT);
            y += big.LineHeight + gap;

            for (int i = 1; i <= count; i++)
            {
                int x = left + pad + (i - 1) * (swatch + gap);
                if (i == (int)showing)
                    _spriteBatch.Draw(_scrimTexel, new Rectangle(x - mark, (int)y - mark, swatch + 2 * mark, swatch + 2 * mark), Color.White);

                _spriteBatch.Draw(_scrimTexel, new Rectangle(x, (int)y, swatch, swatch), PlayHud.TypeColor((BallType)i));

                Vector2 size = small.MeasureString(KEY_TEST_NUMBERS[i]);
                small.DrawText(_spriteBatch, KEY_TEST_NUMBERS[i], new Vector2(x + (swatch - size.X) * 0.5f, y + swatch + mark), MENU_TEXT);
            }

            y += swatch + gap + small.LineHeight + gap;
            small.DrawText(_spriteBatch, KEY_TEST_NOTE, new Vector2(left + pad, y), MENU_TEXT_BODY);
            _spriteBatch.End();
        }
    }
}
