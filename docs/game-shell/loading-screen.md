# The loading screen

Part of [The game: shell](../game-shell.md).

Before the splash, while `LoadContent` builds the game, the window shows a DOS game loading in a text console (#1329, after #637's "Loading..."): eighty columns by twenty-five rows of an 8x16 face in black, grey and white, the logo `BS3D` in block letters with a shadow, bubbles rising beside it, a line for every part of the game as it is finished ("Raking the dunes ..... OK"), a blinking cursor, a blinking "Please wait..." and a bar that fills to the end. `Game/Loading/LoadingScreen.cs`.

- **The old world before the new** (the owner's picture): an installer shows the old interface because "we are not there yet", and only after it does something new come. The screen is deliberately the old console; the splash's logo fading in from black is the new arriving ([The splash](help-about-splash.md)).
- **The game's words, not the engine's.** The player is not technical and does not want to be, so a line says what the game is getting ready ("Mowing the meadow", "Catching fireflies"), never what the code does. The scenes' lines are `LoadingLines.Scene`.
- **Blinking is kept to small things**, the cursor and one word: a whole frame flashing between black and white is a photosensitivity hazard.

## How it draws

- **Only when asked, between the steps of the load.** The load runs on the one thread there is, so nothing else can draw while it does. `LoadingDone("<line>")` prints a finished line and draws; `ShowLoading()` draws without a line. A frame sooner than a sixtieth of a second after the last is skipped.
- **The load is cut into about forty steps for it**, so the bar moves. `SceneRenderer`'s constructor builds the nineteen backdrops in one call, two and a half seconds on the desktop, so it takes a `backdropBuilt` hook and the Game prints a line after each; `AudioDirector` prints its three parts and `ProceduralAudio` calls a `working` hook four times inside its half second. ⚠ A hook may draw on the device, so nothing a backdrop's build leaves bound may be relied on by the next.
- **What it costs, measured on the desktop** (Release, windowed, warm, three runs each): the load took 4.55 to 4.57 s with 41 or 42 frames drawn, against 5.6 s for the old screen's single measured run, so the frames add nothing measurable. **The longest wait between two frames is the volcano's backdrop, 0.54 s** (`VolcanoBackdrop`'s one `BuildVolcanoBuffers`); everything else is under 0.35 s. `[loading] 4.55 s (the start it was measured against 4.57 s), 42 frames, the longest wait 0.54 s, for 'Stoking the volcano'` says it on every start.
- **A text screen at a whole multiple**: the 640 by 400 pixels are scaled by the largest whole number the window takes (2 at 1080 lines, 4 at 1600), centred, with point sampling, so every pixel of the face is a hard square. A window smaller than 640 by 400 gets a fraction.
- **It peeks the message queue, it does not pump it**: `PeekMessage` with `PM_NOREMOVE` is the look Windows needs not to call the window *Not Responding* after five seconds, and it dispatches nothing, so no resize or key reaches a game still half built. Windows only; GamePi and the phone have no such queue.
- ⚠ **On a phone a frame is swapped as well as presented** (#1341). MonoGame's Android `GraphicsDevice.Present` swaps nothing: the game loop swaps (`MonoGameAndroidGameView.SwapBuffers`) after a whole `Draw`, and the load runs inside the first frame's `LoadContent`, before any. So `Render` calls the static `LoadingScreen.Swap` after `Present`, and `MainActivity` sets it to the game view's `SwapBuffers` before the game runs (the view is the game's `View` service). Null on Windows and the Pi, whose `Present` swaps. Without it the phone was black for the whole load, about 1.5 s; with it the X300 Ultra shows the console from its first frame and the load takes the same 1.5 s. The launch animation's card, still in portrait, shows the console turned on its side for a fifth of a second: that is the system's rotation, not the game.

## The bar is time, and it may be a little fake

The owner: the aim is how it feels, not technical accuracy. Steps are uneven (a scene is a tenth of a second, the audio half a second), so a bar that counted them would lurch; the bar runs on the clock against the expected length, which moves evenly. Only between frames, though: a step that holds the thread holds the bar, and the next frame jumps by the step's share (the volcano's half second is a still bar and then twelve per cent).

- **The expected length is the last start's**, kept line by line in `LoadTimeline.txt` beside the player's files (not the player's data: a missing or broken file is the reference start's numbers). A start that is photographed (`loadingshot=`) keeps none: its own saves slow it.
- It is **rescaled as this start's lines come in**: a line finished at twice the time it took last time says this machine, or this cold start, is twice as slow, and the bar slows to match. A line finished sooner than 0.1 s into the reference (`MIN_RESCALE_SECONDS`) does not rescale it: on the Potato path that is the first three, so its rescale starts at the fourth.
- ⚠ **The Potato path keeps its own, `LoadTimeline.Potato.txt`**, and its own reference table. It builds no backdrop, city or scatter, so its lines are a subset and its length less than half; a desktop start measured against a Potato start's file rescaled on none of its scene lines and sat at 98 % for half its load.
- **The first start of all** has no file and is measured against `LoadingScreen.ReferenceTimeline` (`PotatoReferenceTimeline` on the Potato path), a start measured on the desktop, so even a slow laptop's first start is not a bar stuck at the end. `LoadingScreenTests` holds every line the load prints to the desktop table and both tables to the lines, so a renamed line cannot quietly drop out of them, and every backdrop to a line of its own; re-measure a table (copy a fresh timeline file) when the load's steps change much.
- **Past 90 % of the expected length the bar creeps** towards 99 %, slower and slower (a hyperbola joined at the knee with the clock's slope: 95 % at the expected length, 98 % at twice it); it is full only on the last frame, which prints "All set. Have fun!".

## The face

Unscii 2.1's `unscii-16` (viznut.fi/unscii), **public domain** (only its `-full` variant carries Unifont's GPL). `Tools/console-font.py` copies the rows of the characters the screen can print into `Game/Loading/ConsoleFont.Glyphs.cs`; remake the table with it rather than edit it. A bitmap of our own and not a TrueType face through FontStashSharp, because a rasterised face smooths its edges and the point is the hard square pixel. `THIRD-PARTY-NOTICES.txt` names it anyway.

- ⚠ **A cell is twice as tall as it is wide**, so any one-cell circle (`O`, `○`) stands as a tall oval and reads as a zero. The largest bubble is two cells, `()`.

## Photographing it

`loadingshot=<s1,...>` saves the frame drawn at or after each of those seconds into the load, and a moment past the load's end at its last frame, the full bar; each says `[loadingshot] +2.20 s, the bar at 0.481, 17 lines`. `shot=` cannot reach the screen: its clock is the game's, which starts after the load. `windowed width=1920 height=1080 userdata=<dir> loadingshot=0.15,2.2,99 shot=1` frames the start, the middle and the end (the `shot=1` gives `quiet-capture.ps1` a frame of the menu to end on).
