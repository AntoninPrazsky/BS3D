# Driving a run without a keyboard

Part of [The Testbed](../testbed.md).

The Testbed drives its own input from the command line (`Diagnostics/InputScript.cs`), on the wall clock `shot=` counts, so a whole session runs unattended, minimised and without focus:

```powershell
Testbed.exe Maps\Full.json scene=meadow at=8:F10 at=9:F12 hold=A:10:14 shot=11,13 at=16:Escape
Testbed.exe Maps\Full.json scene=meadow at=2:F10 at=2.5:F12 aim=6:30:20 at=6.5:C rmb=8:14 shot=7,10,16 at=18:Escape
```

Use it instead of sending input from another process, which fails silently: wrong scan codes, a refused `SetForegroundWindow`, numpad keys without NumLock, a locked desktop, and a focus click after which the game takes the cursor and the frame comes back in another pose.

## Keys: `at=` and `hold=`

- **`at=<t>:<key>`** runs one of the key table's actions (`ButtonAction[]`) at a wall-clock second. The key is a case-insensitive `Keys` name (`F10`, `End`, `Space`, `D1`, `NumPad2`, `C`, `Escape`), the spelling of the overlay help and `screenshot.ps1`'s `-Keys`, one of `InputScript.TappableKeys`, which a test holds to the table: a key added to one is added to both. `Escape` ends the run.
- **`hold=<key>:<from>:<to>`** holds `W`, `A`, `S` or `D` (`InputScript.HoldableKeys`), the only input read as held (the orbit and the walk, game mode only).
- **An entry that would do nothing refuses the launch** ([nothing is started](capture-and-measurement.md#a-launch-whose-arguments-are-not-exact-starts-nothing)): a key with no action, any other key held, an interval that ends before it starts, an entry with a part missing.
- Both accumulate and take comma-separated lists. Holds over one interval are exactly simultaneous, and are ORed with the real keyboard.
- One `[script]` line states the whole plan first, then every tap and hold edge is logged.
- ⚠ **`at=<t>:F2` is refused** (`'2:F2' opens a modal dialog a script cannot dismiss`), because the Win32 load dialog would stall the run. `InputScript.ModalKeys` is the list.
- A tap calls the action's delegate directly, bypassing the one-frame skip after focus returns that exists for a human's click.

## The mouse: `aim=` and `rmb=`

- **`aim=<t>:<elevation>:<traverse>`** sets the barrel's pose in degrees: elevation above horizontal, traverse off the heading to the field's centre (0 points at the cluster). It **sets** the pose (`Cannon.AimTo`) because the mouse aim integrates deltas against a re-centred cursor and cannot repeat. It is `campos=`'s counterpart for the gun.
- **`rmb=<from>:<to>`** holds precise aim, through the same `PreciseAim.ButtonHeld` decision the mouse and pad feed.
- `C` in game mode prints `[aimpin] elevation 30.0 deg, traverse 20.0 deg  ->  aim=<t>:30.0:20.0`; the time stays `<t>` because an aim pin is an event.
- The gun's clamps (`Cannon.MinElevation`/`ElevationLimit`/`MaxTraverse`) apply and are **reported**: `aim=9:95:70` prints `[script] aim clamped to 80.2/45.0 deg`, because a clipped pose will not reproduce the framing it was copied from.
- A lean outside game mode prints `[script] precise aim asked for outside game mode; it needs F10 (at=<t>:F10)`.
- Angles are degrees everywhere a reader sees them and become radians only in the delegate handed to `InputScript`.
- Fire with `at=<t>:Space`; a shot pressed into the elevation clamp leaves at the clamp ([The elevation clamp](camera-and-aim.md#the-elevation-clamp)).

## A loose ball: `drop=` (#1361)

**`drop=<t>:<x>:<y>:<z>`** lets a loose ball go at that point at that second, with `:<vx>:<vy>:<vz>` after it for the speed it leaves with (none: at rest). Comma-separated and repeatable. It is a ball like any the cluster has let go of: it lands on the scenery, splashes in the water, and is culled as those are. It is for aiming a camera at the place a ball will come down, which a shot over the island's edge does not let you do. A splash prints `[water] <type> in at <t> s: (x, y, z), <speed> u/s`.

⚠ **Read the time off that line, not off the `drop=`.** The simulation's steps are capped a frame, so a stall (a shader's first draw, another `shot=`) is time the ball does not fall: 14 units took from 0.7 to over 2 s of the wall clock. One shot a run lands on the moment it was asked for; four in one run do not.

## Why it works minimised

- **The timeline ticks outside both gates**: the simulation gate (so it runs against a world its own F5 paused) and `IsActive` (a run nobody sits at is the whole case).
- ⚠ **The scripted lean is ORed in outside the `IsActive` gate, which stays on the devices**, because XInput reports a held trigger to an unfocused window. Inside the gate it compiles and does nothing on exactly the run it exists for.
- **An unattended run** (`at=`, `hold=`, `aim=`, `rmb=`, `shot=`, `shotframe=`, `mirrorcheck`, `collidercheck`) sets `InactiveSleepTime` to zero, because MonoGame idles an unfocused window at ~50 FPS and `shotframe=` indices and `hold=` ramps come out of the frame rate.

## The Game's timeline

`Game/ScriptedPlay.cs` (#402) takes `sweep=` (the traverse on a sine), `aim=`, `rmb=`, `fire=`, `prism=` and `cut=` on its `shot=` clock, so leaned-in looks such as the motion blur ("Motion blur" in `docs/rendering.md`) can be judged in the Game with the button held, plus `padrt=` and `padpress=` (written into the frame's pad state), `mbflip=` (the blur off and on) and `walk=<from>:<to>[:in|out]` and `turn=<from>:<to>[:left|right]` (#560), which drive `Cannon.Advance`/`Orbit` and, unlike the rest, run outside the focus gate, and while either holds a key print a `[gun]` line every tenth of a second (bearing, orbit radius, position and the lens's position), so a run shows the walk and the orbit are continuous (#874). `skiptakeover=` (#1106) presses the skip of a camera takeover through `SkipCameraTakeover`, outside the focus gate too. The ScriptedPlay doc comment lists every argument.

⚠ **`fire=`, `aim=`, `sweep=`, `rmb=`, `prism=` and `cut=` need the window to be the active one**, `nofocuspause` or not: they run beside the mouse and the pad in the focused frame (`StepScriptedHands`), and otherwise only in a capture run (#946). `padrt=` and `padpress=` need it too, being written into the pad state that an unfocused frame does not read. With `nofocuspause` or `shot=`, a run whose window another one has taken the activation from plays on, photographs and ends with exit code 0, and its gun never fires; without either, the level pauses itself. `Tools/quiet-capture.ps1`'s hidden desktop has no other window to take it, so `fire=` works there. `logshots` says what came of each shot (`[shotlog] landed` or `missed`), which is how CI's smoke run knows its gun fired ([CI starts the Game](../build-and-release.md#ci-starts-the-game-1413)).
