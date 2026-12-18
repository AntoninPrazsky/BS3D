# The backlit keyboard

Part of [The game: feedback](../game-feedback.md).

A backlit keyboard shows the game (#987):
- while playing, the round about to fire and the balls after it;
- at a clear, a pastel rainbow and then the cup's colour; at a loss, red;
- under a tutorial card, the keys the card asks for, blinking white;
- at the last three shots, three red flashes;
- while the cluster is under the line, the board's edges swelling red.

It goes through **Windows' own lighting API, `Windows.Devices.Lights.LampArray`**: the HID LampArray standard behind Windows 11's Dynamic Lighting. There is no vendor SDK and no DLL, so any keyboard Dynamic Lighting lists works the same.

The owner's Logitech G513 reports itself as a LampArray keyboard, measured on 2026-10-28 (`[lights] Keyboard 'G513' (046D:C33C)…` in the run log):
- 104 lamps;
- every key addressable by its virtual key (E is lamp 4, Space 40, F1 53);
- 33 ms between updates.

Logitech's own LED SDK was the first idea. It needs a DLL shipped under its EULA, and the G513 is not in its manual's device list.

## What it shows

`Game/Lighting/KeyLightModel.cs` is a pure function from the game's state to a colour a lamp. `KeyLightModelTests` hold it.

| When | The board |
|---|---|
| Playing | Every key in the loaded round's colour at `PLAY_BASE` (0.4). **Space**, which fires, at full. **F1 to F4**: the balls the strip on screen shows, in its order and at full: F1 the one about to fire, F2 to F4 the three after it (#1385, `Magazine.READOUT_SIZE` for both, so they cannot disagree). Until then F1 was the ball after the loaded one, and the strip showed five: more than the owner plans ahead. The colours are the keyboard's own palette for the colour each slot shows (`GameplayScreen.KeyLed`, below), so a wildcard's keys cycle with it and a cutter's are the Cut's accent. The queue stops where the strip stops, at the shots the budget has left. |
| A tutorial card is asking | Its keys blink white at `BLINK_HERTZ` (2) over whatever else is drawn: Fire's card blinks Space ("Space fires too"), Traverse A and D, Walk W and S, the lean-and-walk card A and D at its second step, Prism E, Cut R. Only while the card is arriving or shown, not while it praises or leaves, and only while the player's hand is on the keyboard and mouse (`Tutorial.AskingLesson`). |
| The last three shots (#1292, [the warning](last-shots.md)) | The whole board flashes the loss's red three times, 0.4 s apart, on the strikes of the warning's sound, and is the queue again. **Dark between the flashes**, not the loaded round: over a red round's board a flash to red alone would barely show. Three in 1.2 s, so never more than three in a second, the limit for a red flash over a large area. Only while playing, and not while a card blinks its keys. |
| The cluster under the line (#1357, [the line's alarm](ceiling-and-floor-alarms.md#the-lines-alarm-at-the-frames-and-the-keyboards-edges-1357)) | Over the playing board, the left and right edges swell towards the loss's red with `LineAlarm`'s siren (`LineAlarmEdge`: full at the edge, none `LINE_ALARM_REACH` (0.4) of the board in), as the screen's rim does. Space and F1 to F4 keep the round and the queue over it, the middle of the board stays in play, so it never reads as the loss's board. Only while playing, not while a card blinks its keys; the last shots' flash goes over it. |
| Won (from the moment the field empties: the cleared beat and its spare volley, the campaign's finale, the result page) | A full-brightness pastel rainbow sweeps across the board (below), through the whole beat and the volley, and `RAINBOW_SECONDS` (3) more once the clear's stars are known. It then hands over in `CUP_FADE_SECONDS` to the cup's colour, breathing between 0.7 and 1. Bronze is orange, Silver a cool white, Gold gold, Diamond an icy blue with a tenth of the keys twinkling white. They are not the podium's metals: an LED has no specular, so a silver and a diamond would be one white. |
| Lost | Red, pulsing between 0.35 and full every 1.25 s, with a **pale-red beam** sweeping across it once a pulse (below), whether the cluster reached the line (from the crossing, through the camera's hold there) or the balls ran out. |
| The menus, a pause, the note page | A dim rainbow (value 0.22) drifting slowly across the board. |

**The rounds have a palette of their own (#1333).** `KeyLightModel.BallLed` gives each of the thirteen ball colours the colour its LEDs are sent, and `CUTTER_LED` the Cutter's.
- ⚠ **Not the ball's tint.** The tint (`GetDiffuseTintByType`) is an sRGB multiplier for the ball's shader, paler than the light a screen gives it (blue at HSV saturation 0.55 against 0.83, the beige ball 0.27 against 0.51), and sent as it was until #1333 the keys were "far off" their balls (the owner).
- Each colour began as its tint decoded to light with its brightest channel raised to full, as the clear's rainbow is, moved where a key cannot show it, and was then judged by the owner's eye on his G513 against the screen. A key has no beige, silver or black: the white ball is a warm white, silver a dim white, black a dim cool glow (still a lit key, unlike no round at all). Brown, navy and olive are their neighbours' hues at a lower brightness.
- ⚠ **On the keys a second channel well under the first shows less than its share, the more so the dimmer the key.** Orange at 0.2 of green read red, brown at 0.27 and still at 0.4 of its red read red, the warm white at 0.4 of blue a light yellow. So orange carries 0.36 of green (yellow is 0.55) and brown 0.5 of its red.
- ⚠ **And near-equal channels read green.** Silver at (0.44, 0.45, 0.42) read green-cyan and the warm white at (1, 0.84, 0.62) a little green; at 0.6 of blue over 0.45 of red the silver was the blue ball's light blue. So a white on these keys is red over green over blue: the white ball (1, 0.78, 0.64), silver (0.46, 0.4, 0.36). Olive has a little less green than decoded, which the owner found too green. The other eight he judged right as decoded.
- `KeyLightModelTests` hold every chromatic colour within 15° of the hue a screen gives its tint and at saturation 0.89 or more, the thirteen apart from one another (yellow and orange are the nearest pair, 0.19), and none sent its raw tint.
- **It is tuned on the owner's G513, and another keyboard may want a table of its own.** `keytest` turns the keyboard into its calibration board (`KeyLightModel.ComposeTest`), kept for that at the owner's word: each colour in turn for `TEST_STEP_SECONDS` (3), laid out as play lays out a loaded round of it (the board at `PLAY_BASE`, Space and F1 at full, F2 to F4 the next three), and the screen names it over everything (`BS3DGame.DrawKeyTest`: the number, the name and the thirteen in the HUD strip's colours). The keyboard lights only while the window is active, as in play.

**The loss's beam is a beacon's lamp turning (#1291).** The owner asked for a little white, a little light, as a light-red siren going round, and not pink. `KeyLightModel.Siren`:
- A band 0.6 of a board wide goes from the left edge to the right at 1.28 boards a second (`SIREN_SPEED`), in from off the board and out of it, so it comes round without a jump.
- **Once a pulse, not at a period of its own.** It is over the middle as the red is at its darkest, and the red is full again while the beam is turned away: one lamp.
- **The white is the beam's alone**, a quarter of the way from the red at its very middle (`SIREN_WHITE`) and falling off faster than its brightness does. ⚠ White mixed into the whole board is a pink board, and (1, 0.5, 0.45) shows on the G513 as salmon: an LED gives light in proportion to its value, so it takes far less white than a screen's colour suggests.

**The clear's rainbow is a pastel as light (#1201).** `KeyLightModel.WonRainbow` takes `KeyLightModel.Pastel` (NEW BEST's fill until #1307 made it a gold badge; the keyboard keeps it), decodes it from sRGB to the light a screen gives off for it, and scales its brightest channel to full:
- The keys are sent values as they are (`ToColour`, 8 bits a channel, no gamma), and an LED is taken to light in proportion to them. The pastel's sRGB values sent raw would put every channel at least `PASTEL_LIFT` (0.52) of the way to white: near white, which the owner ruled out.
- Decoded, they keep HSV saturation 0.63 to 0.72 round the wheel, against the pure spectrum's 1. On an LED that lights in proportion to its value, that is the light a screen gives for the pastel: a soft colour on every key and white on none. `KeyLightModelTests` hold that band (0.55 to 0.8), every lamp at `WonRainbow` of its own turn (`X * RAINBOW_SPAN - t * RAINBOW_SPEED`) and the hue within 10° of the spectrum's, so the sweep crosses the board at `RAINBOW_SPEED` in the spectrum's order of colours.
- A keyboard that applies a gamma of its own shows the keys deeper than the banner, never paler: at a gamma of 2.2, saturation 0.89 to 0.94, close to the pure spectrum.

The ending is the result page's own figures (`ResultPage.Result`), so the keyboard and the page cannot disagree, and a page the `result` argument stages lights it too. Before the page, `GameplayScreen.KeyLightEnding` stands in **from the moment the level is decided** (#1258): the field empties (`LevelPhase.ClearedBeat`) or the cluster crosses the line (`LossHold`).
- ⚠ **The keyboard never shows the magazine after the level is decided.** Read off the level's record alone, it stayed in Playing through the cleared beat, and as the spare volley fired the magazine off, the keys flashed each round in the bore (the owner's note, 2026-11-26).
- **A clear's stars are not known before its record**, since the volley still adds its balls to the score, so the cup waits (`KeyLightInput.CupKnown`, `CupSeconds`): the rainbow runs on its own clock from the clear, and the cup takes over `RAINBOW_SECONDS` after the stars are known. The campaign's finale is in front of the page and lights the same.

## How it reaches the keyboard

- **Windows decides who drives the lamps:** the app in the foreground, unless the player has changed that under Settings > Personalization > Dynamic lighting.
  - The game composes and sends only while its window is active (`BS3DGame.UpdateKeyboardLights`). The player's own effect comes back when it is not, with nothing to do here.
  - Windows drops writes made while another app has the board, so the board is sent whole the frame the window comes back, and again every 0.5 s although nothing changed.
- **Nothing of it runs on the frame:**
  - `Game/Platform/KeyboardLights.cs` finds the keyboard with a `DeviceWatcher`, which also handles one plugged in later or pulled out. The first LampArray of kind Keyboard is the one lit, and another one Windows listed takes over when it is unplugged; a chassis lamp (the desktop's ASUS board has one) or a mouse is left alone.
  - The frame composes into its own array without allocating, and `Submit` copies it under a lock.
  - A worker thread sends it at the device's `MinUpdateInterval`, and only when a lamp changed. One `SetColorsForIndices` allocates 96 bytes, on the worker, measured.
- **The Settings row**, "Keyboard lights" on CONTROLS (`keyboardLighting` in `Settings.json`, on by default):
  - Off closes the device, which hands it back to Windows. A `LampArray` is not IClosable on the 19041 SDK, so its COM reference is released through `IWinRTObject.NativeObject`.
  - A player who turns it off before the keyboard is ever wanted never has it opened.
  - Once Windows has listed its lamps and none is a keyboard, the row reads "On (none found)". It never says so over a keyboard that is merely closed (the switch off).
- A capture run (`capture=`) never touches the keyboard.
- **GamePi** compiles a namesake that finds no keyboard (`GamePi/Platform/KeyboardLights.cs`).

## Seeing it

The game has to be the window in front, which a scripted run started without the focus is not: run these by hand.

```powershell
BS3D.exe play level=Pennant tutorial      # playing, the queue on F1 to F4, and the first cards' keys blinking (tutorial offers every card)
BS3D.exe level=Diabolo shotsleft=4         # fire once: three red flashes, then the queue again
BS3D.exe result stars=4                   # a clear's rainbow, then the Diamond's icy blue twinkling
BS3D.exe result lost                      # the loss's red and its beam
```

The run log says which keyboard was found (`[lights] Keyboard 'G513' …`), or that none was.

## Traps

- **`LampArray.IsEnabled = false` does not hand the keyboard back.** It keeps the colours inside the API and stops sending them. Releasing the object is what gives the board to Windows.
- **`IsAvailable` and `AvailabilityChanged` are Windows 11 SDK members** (22000). The Game's TFM carries 19041, so they are not used; the foreground rule above stands in for them.
- **Background (ambient) control needs a packaged app** with the `com.microsoft.windows.lighting` extension. The game does not drive the keyboard while it is not in front, by design.
- **Black balls light nothing:** an LED cannot show black, so a black round's Space and the board around it go dark.
