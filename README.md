# BS3D

A 3D take on the Puzzle-Bobble/bubble-shooter formula: a cluster of coloured balls hangs above a stone
island, jiggling under real physics, and you fire balls up at it from a cannon to match three-or-more of
the same colour and bring pieces of it down. It's a solo project, built in the open.

## Screenshot

![Screenshot](/Images/screenshot3.jpg)

*Cannonball, a level of the meadow chapter, captured in game at 2560×1080 on v0.7.0.*

## Download and play

For **Windows**, **Android** and the **Raspberry Pi 5**, from the newest
[release](https://github.com/AntoninPrazsky/BS3D/releases/latest) or from
[itch.io](https://ap3dplay.itch.io/bubble-shooter-3d), free or for what you choose to pay. The game is developed and
playtested on Windows; the Android and Raspberry Pi 5 builds are previews, the whole game with more tuning and
playtesting of their own still to come. The .NET runtime and everything else the game needs travel inside each
download.

**Windows** (10 or 11, 64-bit, a DirectX 11 graphics card). Download `BS3D-…-win-x64.zip`, right-click it →
Properties → tick **Unblock** (Windows marks everything it downloads), extract it and run `BS3D.exe`. The exe is
not code-signed, so SmartScreen says "Windows protected your PC" the first time: **More info → Run anyway**.
Progress and settings live in `%LOCALAPPDATA%\BS3D`, so the game's folder can be replaced or deleted without
losing a save.

**Android, a preview** (7 or newer, a phone or tablet with a 64-bit ARM chip and OpenGL ES 3.0). Download
`BS3D-…-android-arm64.apk` on the device and open it. It does not come from a store, so Android asks once to allow
the browser or the file manager to install apps. Played by touch or with a gamepad. A newer release installed over
it keeps your progress; uninstalling the app deletes it.

**Raspberry Pi 5, a preview** (64-bit Raspberry Pi OS). Download `BS3D-…-linux-arm64.tar.gz`, extract it
(`tar xzf BS3D-*-linux-arm64.tar.gz`) and, from the desktop, run `./BS3D` in the extracted folder. It draws at one
plainer graphics tier, Potato: no shadows and no post effects, but every chapter keeps its scenery and its clouds.
Progress and settings live in `~/.local/share/BS3D`. Older Raspberry Pi models have not been tried.

**Online scores.** Every level of the campaign has an online leaderboard, this month's and all time. They are optional: the game
asks for a nickname on its first launch, and entering one turns them on; **Skip** leaves them off, and nothing is
sent while they are off. **Settings** > ONLINE turns them on or off at any time, and **Remove scores** there deletes
your scores from the server. What is sent, where it is kept, for how long and how to remove it is in
[PRIVACY.md](PRIVACY.md).

The game's website is **https://bs3d.winphonew.eu**.

Everything below is about building the game yourself.

## What's in the repo

- **`Game`** — the game itself (`BS3D.exe` on Windows): the menus, a campaign of 70 levels in seven chapters,
  seven unfinished chapters more under Extras, a star rating and a score for each, and 21 backdrops (a sea, a desert,
  mountains, a neon city, a volcano, deep space, a circus big top and more) the levels play against.
- **`GameAndroid`** and **`GamePi`** — the same sources built for Android and for the Raspberry Pi 5 (Linux
  ARM64), with only the platform's own parts replaced.
- **`Testbed`** — the development instrument: it holds a camera still, isolates a rendering pass, compares variants
  and photographs itself, for tuning the shot, the physics and the look of the game.
- **`MapEditor`** — a visual editor for the JSON files the levels are stored in, drawing them with the same
  shaders, lighting and scenes as the game.
- **`BS3DLibs`** — what they all share: the 3D rendering and the scenes (`Prazsky.Core`), every shader
  (`Prazsky.Shaders`), the game's rules, levels and scoring (`Prazsky.BS3D`), and the
  [BepuPhysics](https://github.com/bepu/bepuphysics2) simulation that turns a grid of balls into a structure that
  can be shot at, break apart and fall (`Prazsky.BS3D.Physics`).
- **`Tools`** — command-line tools. `LevelGen` writes the game's levels and checks that they can be played,
  `ScoreSim` plays every level through the real scoring code to check the star rating, and `MusicBake` prepares the
  music and the sound effects.
- **`Tests`** — the automated tests, run on every push.
- **`Web`** — the game's website ([how it is built and published](docs/website.md)).

Very little in the game is a hand-made asset: the balls, the cannon, the island, the skies and the scenery of every
backdrop are generated in code rather than imported from a modelling tool, and so are most of the sound effects.
The music and a few of the main effects are recordings, generated locally: the newer music with
[ACE Music](https://acemusic.ai) (ACE Music V1 Flash), the earlier music with ACE-Step 1.5 and the effects with
Stable Audio 3. The original procedurally composed score still plays on the About page.

## Building and running

Built with [MonoGame](https://www.monogame.net/) and BepuPhysics 2 on .NET 10. The three Windows programs need
Windows and the .NET 10 SDK (10.0.200 or newer); everything else is in the repo or restored through NuGet.

```powershell
# Build and run the game
dotnet run --project Game\Game.csproj

# The other two programs
dotnet run --project Testbed\Testbed.csproj
dotnet run --project MapEditor\MapEditor.csproj

# The automated tests
dotnet test Tests\BS3D.Tests -c Release
```

The Android and Raspberry Pi builds need a little more setup, described in
[`docs/build-and-release.md`](docs/build-and-release.md).

## More detail

[`CLAUDE.md`](CLAUDE.md) is a fuller overview of the architecture, and [`docs/`](docs/) goes into each part in depth:
the rendering, the backdrops, the menus, the simulation and the levels, the HUD, the sound and the effects, the
Testbed and the file formats.

## License

The code is under the [MIT License](LICENSE). The game's logo, its music and its recorded sound effects are not
covered by it. The libraries and typefaces the game is built on keep their own licences, listed in
[`Game/THIRD-PARTY-NOTICES.txt`](Game/THIRD-PARTY-NOTICES.txt).
