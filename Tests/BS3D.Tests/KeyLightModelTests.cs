using BS3D.Lighting;
using BS3D.Screens;
using Microsoft.Xna.Framework;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// #987: what the backlit keyboard shows, held as colours a lamp without a device. Whether it looks good is the owner's eye on his
    /// own keyboard; what a test can refuse is a fire key that is not the loaded ball, a queue in the wrong keys or order, a card's key
    /// that does not blink, a clear that is not a rainbow and then its cup, a clear's rainbow that is not the pastel decoded to light (#1201),
    /// and a loss that is not red.
    /// </summary>
    public class KeyLightModelTests
    {
        //A board of 21 lamps: one a named key (0 to 11, in LitKey's order), and nine more across the rest of the board
        private static KeyLightLayout Board()
        {
            const int lamps = 21;
            var x = new float[lamps];
            for (int i = 0; i < lamps; i++) x[i] = i / (float)(lamps - 1);

            var keys = new int[KeyLightModel.KEY_COUNT][];
            for (int key = 0; key < keys.Length; key++) keys[key] = new[] { key };

            return new KeyLightLayout(x, keys);
        }

        private static readonly Vector3 RED = new(1f, 0.1f, 0.1f), GREEN = new(0.1f, 1f, 0.1f), BLUE = new(0.1f, 0.2f, 1f);

        private static Vector3[] Compose(KeyLightInput input, Vector3[] queue = null)
        {
            KeyLightLayout board = Board();
            var lamps = new Vector3[board.LampCount];
            KeyLightModel.Compose(input, queue ?? new Vector3[3], board, lamps);
            return lamps;
        }

        private static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"{expected} != {actual}");

        [Fact]
        public void Playing_lights_the_board_in_the_loaded_ball_and_space_and_the_queue_at_full()
        {
            var queue = new[] { GREEN, BLUE, GREEN };
            Vector3[] lamps = Compose(new KeyLightInput { Mode = KeyLightMode.Playing, HasLoaded = true, Loaded = RED, QueueCount = 3 }, queue);

            Near(RED, lamps[(int)LitKey.Space]);
            Near(RED * KeyLightModel.PLAY_BASE, lamps[(int)LitKey.E]);
            Near(RED * KeyLightModel.PLAY_BASE, lamps[20]);

            //#1385: F1 is the ball about to fire, and the three after it follow on F2 to F4, the last key of the block
            Near(RED, lamps[(int)LitKey.F1]);
            for (int i = 0; i < queue.Length; i++) Near(queue[i], lamps[(int)LitKey.F2 + i]);
            Assert.Equal(KeyLightModel.QUEUE_KEYS, 1 + queue.Length);
            Assert.Equal(LitKey.F4, LitKey.F1 + KeyLightModel.QUEUE_KEYS - 1);
        }

        [Fact]
        public void The_queue_stops_where_the_budget_does_and_no_loaded_ball_is_dark()
        {
            Vector3[] lamps = Compose(new KeyLightInput { Mode = KeyLightMode.Playing, HasLoaded = true, Loaded = RED, QueueCount = 1 },
                new[] { GREEN, BLUE, BLUE });
            Near(RED, lamps[(int)LitKey.F1]);
            Near(GREEN, lamps[(int)LitKey.F2]);
            Near(Vector3.Zero, lamps[(int)LitKey.F3]);
            Near(Vector3.Zero, lamps[(int)LitKey.F4]);

            lamps = Compose(new KeyLightInput { Mode = KeyLightMode.Playing, HasLoaded = false, Loaded = RED });
            Near(Vector3.Zero, lamps[(int)LitKey.Space]);
            Near(Vector3.Zero, lamps[(int)LitKey.F1]);
            Near(Vector3.Zero, lamps[20]);
        }

        [Fact]
        public void A_cards_keys_blink_white_and_nothing_else_does()
        {
            int keys = KeyLightModel.KeysFor(Tutorial.Lesson.Prism, 0);
            var on = new KeyLightInput { Mode = KeyLightMode.Playing, HasLoaded = true, Loaded = BLUE, TutorialKeys = keys, Clock = 0.1f };
            var off = on;
            off.Clock = 0.1f + 0.5f / KeyLightModel.BLINK_HERTZ;

            Near(Vector3.One, Compose(on)[(int)LitKey.E]);
            Near(BLUE * KeyLightModel.PLAY_BASE, Compose(off)[(int)LitKey.E]);
            Near(BLUE * KeyLightModel.PLAY_BASE, Compose(on)[(int)LitKey.Q]);
            Near(BLUE, Compose(on)[(int)LitKey.Space]);
        }

        [Fact]
        public void The_cards_name_the_keys_they_ask_for()
        {
            Assert.Equal(KeyLightModel.Bit(LitKey.Space), KeyLightModel.KeysFor(Tutorial.Lesson.Fire, 0));
            Assert.Equal(KeyLightModel.Bit(LitKey.A) | KeyLightModel.Bit(LitKey.D), KeyLightModel.KeysFor(Tutorial.Lesson.Traverse, 0));
            Assert.Equal(KeyLightModel.Bit(LitKey.W) | KeyLightModel.Bit(LitKey.S), KeyLightModel.KeysFor(Tutorial.Lesson.Walk, 0));
            Assert.Equal(KeyLightModel.Bit(LitKey.R), KeyLightModel.KeysFor(Tutorial.Lesson.Cut, 0));

            //The lean-and-walk card asks for the mouse first and the walk second
            Assert.Equal(0, KeyLightModel.KeysFor(Tutorial.Lesson.Combine, 0));
            Assert.Equal(KeyLightModel.Bit(LitKey.A) | KeyLightModel.Bit(LitKey.D), KeyLightModel.KeysFor(Tutorial.Lesson.Combine, 1));

            Assert.Equal(0, KeyLightModel.KeysFor(Tutorial.Lesson.Aim, 0));
            Assert.Equal(0, KeyLightModel.KeysFor(Tutorial.Lesson.KindBomb, 0));
            Assert.Equal(0, KeyLightModel.KeysFor(null, 0));
        }

        [Fact]
        public void A_clear_sweeps_a_rainbow_and_then_settles_into_its_cup()
        {
            //The rainbow: full brightness, and different colours across the board
            Vector3[] rainbow = Compose(new KeyLightInput { Mode = KeyLightMode.Won, Stars = 3, ModeSeconds = 0.5f });
            Assert.True(Vector3.Distance(rainbow[0], rainbow[10]) > 0.5f, $"{rainbow[0]} and {rainbow[10]} are one colour");
            Assert.All(rainbow, c => Assert.Equal(1f, MathF.Max(c.X, MathF.Max(c.Y, c.Z)), 3));

            //Then the cup: every lamp its colour, at most dimmed by the breath
            for (int stars = 1; stars <= 3; stars++)
            {
                Vector3 cup = KeyLightModel.CupColour(stars);
                float after = KeyLightModel.RAINBOW_SECONDS + KeyLightModel.CUP_FADE_SECONDS + 0.3f;
                Vector3[] settled = Compose(new KeyLightInput
                {
                    Mode = KeyLightMode.Won, Stars = stars, ModeSeconds = after, CupKnown = true, CupSeconds = after,
                });
                foreach (Vector3 c in settled)
                {
                    float share = c.Length() / cup.Length();
                    Assert.InRange(share, KeyLightModel.CUP_BREATH_LOW - 1e-3f, 1f + 1e-3f);
                    Near(cup * share, c);
                }
            }
        }

        /// <summary>
        /// #1258: a clear is Won from the moment the field empties, its stars known only once the spare volley has added its balls.
        /// Until then the rainbow sweeps on however long the beat lasts, and once they are known it sweeps RAINBOW_SECONDS more,
        /// on the clock it has run on all along, before the cup takes over.
        /// </summary>
        [Fact]
        public void The_rainbow_holds_until_the_stars_are_known()
        {
            KeyLightLayout board = Board();
            const float beat = 30f;

            //Stars not known: the rainbow at its own place in the sweep, however long the beat has run
            Vector3[] waiting = Compose(new KeyLightInput { Mode = KeyLightMode.Won, ModeSeconds = beat });
            for (int i = 0; i < waiting.Length; i++)
                Near(KeyLightModel.WonRainbow(board.X[i] * KeyLightModel.RAINBOW_SPAN - beat * KeyLightModel.RAINBOW_SPEED), waiting[i]);

            //Known a moment ago: still the rainbow, still on the sweep's clock
            float since = KeyLightModel.RAINBOW_SECONDS - 0.1f;
            Vector3[] last = Compose(new KeyLightInput
            {
                Mode = KeyLightMode.Won, Stars = 2, ModeSeconds = beat + since, CupKnown = true, CupSeconds = since,
            });
            for (int i = 0; i < last.Length; i++)
                Near(KeyLightModel.WonRainbow(board.X[i] * KeyLightModel.RAINBOW_SPAN - (beat + since) * KeyLightModel.RAINBOW_SPEED), last[i]);

            //And past the sweep and the fade: the cup's colour
            float done = KeyLightModel.RAINBOW_SECONDS + KeyLightModel.CUP_FADE_SECONDS + 0.1f;
            Vector3 cup = KeyLightModel.CupColour(2);
            Vector3[] settled = Compose(new KeyLightInput
            {
                Mode = KeyLightMode.Won, Stars = 2, ModeSeconds = beat + done, CupKnown = true, CupSeconds = done,
            });
            foreach (Vector3 c in settled) Near(cup * (c.Length() / cup.Length()), c);
        }

        //#1201: the band the clear's rainbow keeps, as HSV saturation. Above it is the pure spectrum the owner asked to soften (1); below
        //it a lit key reads near white: the pastel's own sRGB values sent to the keys raw reach only 0.36 to 0.43
        private const float PASTEL_LOWEST = 0.55f, PASTEL_HIGHEST = 0.8f;

        private static float Saturation(Vector3 c)
        {
            float max = MathF.Max(c.X, MathF.Max(c.Y, c.Z));
            return 1f - MathF.Min(c.X, MathF.Min(c.Y, c.Z)) / max;
        }

        //The HSV hue, in turns from red
        private static float Hue(Vector3 c)
        {
            float max = MathF.Max(c.X, MathF.Max(c.Y, c.Z)), min = MathF.Min(c.X, MathF.Min(c.Y, c.Z)), span = max - min;
            float sixths = max == c.X ? (c.Y - c.Z) / span : max == c.Y ? 2f + (c.Z - c.X) / span : 4f + (c.X - c.Y) / span;
            return (sixths / 6f + 1f) % 1f;
        }

        [Fact]
        public void A_clears_rainbow_is_pastel_and_every_key_still_a_colour()
        {
            //Every lamp at every moment of the sweep, before the cup's colour starts to take over: WonRainbow at the lamp's own turn,
            //its place across the board less the distance the sweep has run
            KeyLightLayout board = Board();
            for (float t = 0f; t < KeyLightModel.RAINBOW_SECONDS; t += 0.05f)
            {
                Vector3[] lamps = Compose(new KeyLightInput { Mode = KeyLightMode.Won, Stars = 2, ModeSeconds = t });
                for (int i = 0; i < lamps.Length; i++)
                {
                    Assert.InRange(Saturation(lamps[i]), PASTEL_LOWEST, PASTEL_HIGHEST);
                    Near(KeyLightModel.WonRainbow(board.X[i] * KeyLightModel.RAINBOW_SPAN - t * KeyLightModel.RAINBOW_SPEED), lamps[i]);
                }
            }

            //And the whole wheel, finer than any board's lamps sample it: the hue where the spectrum had it, so the sweep moves as it did
            for (int i = 0; i < 720; i++)
            {
                float turn = i / 720f;
                Vector3 c = KeyLightModel.WonRainbow(turn);
                Assert.InRange(Saturation(c), PASTEL_LOWEST, PASTEL_HIGHEST);
                Assert.Equal(1f, MathF.Max(c.X, MathF.Max(c.Y, c.Z)), 3);

                float off = MathF.Abs((Hue(c) - Hue(KeyLightModel.Hsv(turn, 1f, 1f)) + 1.5f) % 1f - 0.5f);
                Assert.True(off < 1f / 36f, $"turn {turn}: hue {Hue(c)} against the spectrum's {turn}");
            }
        }

        [Fact]
        public void A_clears_rainbow_gives_the_light_a_screen_gives_its_pastel()
        {
            //The pastel's sRGB values as a screen lights them (the sRGB standard's decode, written out here rather than taken from the
            //renderer's helper), scaled to full: the keys are sent that light, channel for channel. The pastel was NEW BEST's fill until
            //#1307 made the word a gold badge; the keyboard's clear keeps it
            static float Light(float srgb) => srgb <= 0.04045f ? srgb / 12.92f : MathF.Pow((srgb + 0.055f) / 1.055f, 2.4f);

            for (int i = 0; i < 360; i++)
            {
                float turn = i / 360f;
                Vector3 fill = KeyLightModel.Pastel(turn);
                Vector3 light = new(Light(fill.X), Light(fill.Y), Light(fill.Z));
                Near(light / MathF.Max(light.X, MathF.Max(light.Y, light.Z)), KeyLightModel.WonRainbow(turn));
            }
        }

        [Fact]
        public void The_four_cups_are_four_colours_and_a_diamond_twinkles()
        {
            for (int a = 1; a <= KeyLightModel.CUPS; a++)
                for (int b = a + 1; b <= KeyLightModel.CUPS; b++)
                    Assert.True(Vector3.Distance(KeyLightModel.CupColour(a), KeyLightModel.CupColour(b)) > 0.2f, $"cups {a} and {b} read alike");

            int white = 0, lamps = 0;
            for (float clock = 0f; clock < 3f; clock += 0.17f)
            {
                Vector3[] board = Compose(new KeyLightInput
                {
                    Mode = KeyLightMode.Won, Stars = 4, ModeSeconds = 10f, CupKnown = true, CupSeconds = 10f, Clock = clock,
                });
                foreach (Vector3 c in board)
                {
                    lamps++;
                    if (c == Vector3.One) white++;
                }
            }
            Assert.InRange(white / (float)lamps, KeyLightModel.TWINKLE_SHARE * 0.4f, KeyLightModel.TWINKLE_SHARE * 2f);
        }

        [Fact]
        public void A_loss_is_red_and_pulses_under_the_beam()
        {
            //The beam is off the board as a pulse begins, and over the middle of it as the red is at its darkest
            Vector3[] bright = Compose(new KeyLightInput { Mode = KeyLightMode.Lost, ModeSeconds = 0f });
            Vector3[] dim = Compose(new KeyLightInput { Mode = KeyLightMode.Lost, ModeSeconds = KeyLightModel.LOSS_PULSE_SECONDS / 2f });

            Assert.All(bright, c => Near(KeyLightModel.LOSS_RED, c));
            Near(KeyLightModel.LOSS_RED * KeyLightModel.LOSS_LOW, dim[0]);
            Near(KeyLightModel.LOSS_RED * KeyLightModel.LOSS_LOW, dim[20]);
            Near(Vector3.Lerp(KeyLightModel.LOSS_RED, Vector3.One, KeyLightModel.SIREN_WHITE), dim[10]);
        }

        /// <summary>
        /// #1291: a beacon's beam. It crosses the board left to right at the stated speed, about one pass a second, and comes round off
        /// the board, so no lamp jumps.
        /// </summary>
        [Fact]
        public void The_losss_beam_crosses_the_board_at_its_speed_and_comes_round_without_a_jump()
        {
            Assert.InRange(KeyLightModel.LOSS_PULSE_SECONDS, 0.7f, 1.5f);

            const float step = 0.005f;
            float firstAt = -1f, lastAt = -1f;
            int previous = -1;

            for (float t = 0f; t < KeyLightModel.LOSS_PULSE_SECONDS; t += step)
            {
                int lightest = -1;
                float white = 0.1f;
                for (int i = 0; i <= 200; i++)
                {
                    Vector3 c = KeyLightModel.Siren(i / 200f, t);
                    if (c.Y > white) (lightest, white) = (i, c.Y);

                    //The wrap included: the last step of the pulse reads the next one
                    Assert.True(Vector3.Distance(c, KeyLightModel.Siren(i / 200f, t + step)) < 0.1f, $"lamp {i} jumps at {t:F3} s");
                }

                //Its middle is between the edges, so the lightest lamp is the beam's middle
                if (lightest is <= 0 or >= 200) continue;
                Assert.True(lightest >= previous, $"the beam goes back at {t:F3} s");
                previous = lightest;
                if (firstAt < 0f) firstAt = t;
                lastAt = t;
            }

            Assert.InRange(lastAt - firstAt, 1f / KeyLightModel.SIREN_SPEED - 0.03f, 1f / KeyLightModel.SIREN_SPEED + 0.03f);
        }

        /// <summary>
        /// #1291, "a little white, a little light", and not pink: the beam is lighter than the red round it, its highest channel at full
        /// as it passes the middle, and the board outside the beam stays the deep red. In the beam red still leads by far, which keeps it
        /// off the salmon that (1, 0.5, 0.45) is on the owner's keyboard.
        /// </summary>
        [Fact]
        public void The_white_is_the_beams_alone_and_the_ground_stays_deep_red()
        {
            float lightest = 0f;
            for (float t = 0f; t < KeyLightModel.LOSS_PULSE_SECONDS; t += 0.01f)
            {
                int deep = 0;
                for (int i = 0; i <= 100; i++)
                {
                    Vector3 c = KeyLightModel.Siren(i / 100f, t);
                    float share = MathF.Max(c.Y, c.Z) / c.X;

                    Assert.True(c.X <= 1f + 1e-4f && share < 0.35f, $"{c} is pink at {t:F2} s");
                    lightest = MathF.Max(lightest, share);
                    if (share < 0.1f) deep++;
                }
                Assert.True(deep >= 60, $"only {deep} of 101 places are the deep red at {t:F2} s");
            }

            Assert.True(lightest > 0.2f, $"the beam is hardly lighter than the red ({lightest:F2})");
            Assert.Equal(1f, KeyLightModel.Siren(0.5f, KeyLightModel.LOSS_PULSE_SECONDS / 2f).X, 3);
        }

        /// <summary>
        /// #1292: the last three shots flash the whole board the loss's red, three times with the dark between them, and it is the
        /// queue again after the last. Over a red round as well, whose own board is red: the dark between is what tells the flash.
        /// </summary>
        [Fact]
        public void The_last_shots_flash_the_board_red_three_times_and_the_queue_comes_back()
        {
            var queue = new[] { GREEN, BLUE, RED };
            foreach (Vector3 loaded in new[] { RED, BLUE })
            {
                var input = new KeyLightInput { Mode = KeyLightMode.Playing, HasLoaded = true, Loaded = loaded, QueueCount = 2, Warning = true };
                int flashes = 0;
                bool lit = false;

                for (float t = 0f; t < LastShotsWarning.STRIKES * LastShotsWarning.STRIKE_SECONDS; t += 0.01f)
                {
                    input.WarningSeconds = t;
                    Vector3[] lamps = Compose(input, queue);
                    Assert.All(lamps, c => Near(lamps[0], c));

                    if (lamps[0].X >= 1f && !lit)
                    {
                        Near(KeyLightModel.LOSS_RED, lamps[0]);
                        flashes++;
                        lit = true;
                    }
                    if (lamps[0] == Vector3.Zero) lit = false;
                }

                Assert.Equal(3, flashes);
                Assert.False(lit);

                input.Warning = false;
                Near(loaded, Compose(input, queue)[(int)LitKey.Space]);
                Near(loaded, Compose(input, queue)[(int)LitKey.F1]);
                Near(GREEN, Compose(input, queue)[(int)LitKey.F2]);
            }
        }

        [Fact]
        public void The_lines_alarm_swells_the_boards_edges_red_and_leaves_space_the_queue_and_the_middle()
        {
            //#1357: lamp 20 stands at the right edge, lamp 16 a fifth in, lamp 12 at 0.6 of the board (past the reach); Space is lamp 0,
            //at the left edge, and keeps the round's colour over the red
            var queue = new[] { GREEN, RED, GREEN };
            var input = new KeyLightInput { Mode = KeyLightMode.Playing, HasLoaded = true, Loaded = BLUE, QueueCount = 3, LineAlarm = 1f };
            Vector3[] lamps = Compose(input, queue);

            Near(KeyLightModel.LOSS_RED, lamps[20]);
            Near(Vector3.Lerp(BLUE * KeyLightModel.PLAY_BASE, KeyLightModel.LOSS_RED, 0.5f), lamps[16]);
            Near(BLUE * KeyLightModel.PLAY_BASE, lamps[12]);
            Near(BLUE, lamps[(int)LitKey.Space]);
            Near(BLUE, lamps[(int)LitKey.F1]);
            for (int i = 0; i < queue.Length; i++) Near(queue[i], lamps[(int)LitKey.F2 + i]);

            //And it follows the alarm's glow: half the glow, half the way at the edge; none, the board of play
            input.LineAlarm = 0.5f;
            Near(Vector3.Lerp(BLUE * KeyLightModel.PLAY_BASE, KeyLightModel.LOSS_RED, 0.5f), Compose(input, queue)[20]);
            input.LineAlarm = 0f;
            Near(BLUE * KeyLightModel.PLAY_BASE, Compose(input, queue)[20]);

            //Symmetric about the middle, and none at or past the reach
            Assert.Equal(KeyLightModel.LineAlarmEdge(0.1f), KeyLightModel.LineAlarmEdge(0.9f), 5);
            Assert.Equal(0f, KeyLightModel.LineAlarmEdge(KeyLightModel.LINE_ALARM_REACH));
            Assert.Equal(1f, KeyLightModel.LineAlarmEdge(0f));
        }

        [Fact]
        public void The_lines_alarm_is_playings_alone_and_gives_way_to_a_cards_keys()
        {
            foreach (KeyLightMode mode in new[] { KeyLightMode.Won, KeyLightMode.Lost, KeyLightMode.Idle })
            {
                var plain = new KeyLightInput { Mode = mode, ModeSeconds = 0.3f, Clock = 0.3f, Stars = 2 };
                var alarmed = plain;
                alarmed.LineAlarm = 1f;
                Assert.Equal(Compose(plain), Compose(alarmed));
            }

            var card = new KeyLightInput
            {
                Mode = KeyLightMode.Playing, HasLoaded = true, Loaded = BLUE, TutorialKeys = KeyLightModel.Bit(LitKey.E), Clock = 0.1f,
                LineAlarm = 1f,
            };
            Near(BLUE * KeyLightModel.PLAY_BASE, Compose(card)[20]);
        }

        [Fact]
        public void The_flash_is_playings_alone_and_gives_way_to_a_cards_keys()
        {
            //An ending's board and the menus' are what they are with or without it
            foreach (KeyLightMode mode in new[] { KeyLightMode.Won, KeyLightMode.Lost, KeyLightMode.Idle })
            {
                var plain = new KeyLightInput { Mode = mode, ModeSeconds = 0.3f, Clock = 0.3f, Stars = 2 };
                var warned = plain;
                warned.Warning = true;
                Assert.Equal(Compose(plain), Compose(warned));
            }

            //A card asking for a key: its blink, over the board of play
            var card = new KeyLightInput
            {
                Mode = KeyLightMode.Playing, HasLoaded = true, Loaded = BLUE, TutorialKeys = KeyLightModel.Bit(LitKey.E), Clock = 0.1f,
                Warning = true,
            };
            Near(Vector3.One, Compose(card)[(int)LitKey.E]);
            Near(BLUE, Compose(card)[(int)LitKey.Space]);
        }

        [Fact]
        public void The_menus_are_dim_and_a_key_the_board_lacks_is_skipped()
        {
            Vector3[] idle = Compose(new KeyLightInput { Mode = KeyLightMode.Idle, Clock = 12f });
            Assert.All(idle, c => Assert.InRange(MathF.Max(c.X, MathF.Max(c.Y, c.Z)), 0f, KeyLightModel.IDLE_VALUE + 1e-4f));

            //A board without F1 to F4 (keys reported with no lamps) composes without throwing, every key asked for, in the blink's dark half
            var keys = new int[KeyLightModel.KEY_COUNT][];
            for (int key = 0; key < keys.Length; key++) keys[key] = key >= (int)LitKey.F1 ? Array.Empty<int>() : new[] { key };
            var board = new KeyLightLayout(new float[8], keys);
            var lamps = new Vector3[8];
            KeyLightModel.Compose(new KeyLightInput { Mode = KeyLightMode.Playing, HasLoaded = true, Loaded = RED, QueueCount = 4, TutorialKeys = -1, Clock = 0.3f },
                new[] { GREEN, GREEN, GREEN, GREEN }, board, lamps);
            Near(RED, lamps[(int)LitKey.Space]);
        }

        //The colours a ball's tint names on the keys (#1333): every one but the three a key cannot show (white drawn beige, black, silver)
        private static readonly Prazsky.BS3D.GameStructure.BallType[] CHROMATIC =
        {
            Prazsky.BS3D.GameStructure.BallType.Type1, Prazsky.BS3D.GameStructure.BallType.Type2, Prazsky.BS3D.GameStructure.BallType.Type3,
            Prazsky.BS3D.GameStructure.BallType.Type5, Prazsky.BS3D.GameStructure.BallType.Type6, Prazsky.BS3D.GameStructure.BallType.Type7,
            Prazsky.BS3D.GameStructure.BallType.Type9, Prazsky.BS3D.GameStructure.BallType.Type10, Prazsky.BS3D.GameStructure.BallType.Type12,
            Prazsky.BS3D.GameStructure.BallType.Type13,
        };

        //The sRGB standard's decode, written out here rather than taken from the renderer's helper
        private static Vector3 Light(Vector3 srgb)
        {
            static float Channel(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
            return new Vector3(Channel(srgb.X), Channel(srgb.Y), Channel(srgb.Z));
        }

        [Fact]
        public void Every_ball_colour_has_a_key_colour_of_its_own_and_none_is_the_raw_tint()
        {
            Assert.Equal(13, KeyLightModel.BallLedCount);

            //Far enough apart on the keys to tell: yellow and orange are the nearest pair, 0.19 apart in green
            for (int a = 1; a <= KeyLightModel.BallLedCount; a++)
                for (int b = a + 1; b <= KeyLightModel.BallLedCount; b++)
                {
                    Vector3 one = KeyLightModel.BallLed((Prazsky.BS3D.GameStructure.BallType)a);
                    Vector3 other = KeyLightModel.BallLed((Prazsky.BS3D.GameStructure.BallType)b);
                    Assert.True(Vector3.Distance(one, other) > 0.15f, $"colours {a} and {b}: {one} and {other}");
                }

            //And the tint as it is is never what the keys are sent: that was #1333's fault, the keys far off their balls
            foreach (Prazsky.BS3D.GameStructure.BallType type in CHROMATIC)
                Assert.True(Vector3.Distance(KeyLightModel.BallLed(type), Prazsky.BS3D.GameStructure.BasicEffectParamsProvider.GetDiffuseTintByType(type)) > 0.05f,
                    $"{type} is sent its raw tint");
        }

        [Fact]
        public void A_chromatic_balls_keys_are_its_hue_as_a_screen_lights_it_and_deep()
        {
            //The hue within 15 degrees of the light a screen gives the ball's tint, and deep: the tint sent raw had blue at 0.55
            foreach (Prazsky.BS3D.GameStructure.BallType type in CHROMATIC)
            {
                Vector3 led = KeyLightModel.BallLed(type);
                Vector3 screen = Light(Prazsky.BS3D.GameStructure.BasicEffectParamsProvider.GetDiffuseTintByType(type));

                float off = MathF.Abs((Hue(led) - Hue(screen) + 1.5f) % 1f - 0.5f);
                Assert.True(off < 1f / 24f, $"{type}: hue {Hue(led) * 360f:F0} against the screen's {Hue(screen) * 360f:F0}");
                Assert.True(Saturation(led) >= 0.89f, $"{type}: saturation {Saturation(led):F2}");
            }
        }

        [Fact]
        public void The_key_test_shows_every_colour_in_turn_as_play_lays_out_a_round_of_it()
        {
            KeyLightLayout board = Board();
            var lamps = new Vector3[board.LampCount];
            var seen = new bool[KeyLightModel.BallLedCount + 1];

            for (int step = 0; step < 2 * KeyLightModel.BallLedCount; step++)
            {
                float seconds = (step + 0.5f) * KeyLightModel.TEST_STEP_SECONDS;
                Prazsky.BS3D.GameStructure.BallType showing = KeyLightModel.TestColour(seconds);
                Assert.Equal(1 + step % KeyLightModel.BallLedCount, (int)showing);
                seen[(int)showing] = true;

                KeyLightModel.ComposeTest(seconds, board, lamps);
                Vector3 led = KeyLightModel.BallLed(showing);
                Near(led, lamps[(int)LitKey.Space]);
                Near(led * KeyLightModel.PLAY_BASE, lamps[(int)LitKey.W]);
                Near(led * KeyLightModel.PLAY_BASE, lamps[20]);

                //The colour itself on F1 and the next three on F2 to F4, round from the last colour to the first
                Near(led, lamps[(int)LitKey.F1]);
                for (int i = 0; i < 3; i++)
                    Near(KeyLightModel.BallLed((Prazsky.BS3D.GameStructure.BallType)(1 + ((int)showing + i) % KeyLightModel.BallLedCount)),
                        lamps[(int)LitKey.F2 + i]);
            }

            for (int i = 1; i < seen.Length; i++) Assert.True(seen[i], $"colour {i} never shown");
        }
    }
}
