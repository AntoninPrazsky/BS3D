using Prazsky.Core.Tools;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BS3D
{
    /// <summary>
    /// The player's answers, remembered across runs (#354): <c>%LOCALAPPDATA%\BS3D\Settings.json</c>, beside
    /// the campaign save. Until this existed the settings page's entire effect was one session long — the
    /// four volumes, the exposure ladder, the sky, the quality tier and every toggle were back to default at
    /// the next launch. Audio is the setting people change <b>once</b> and expect to stay changed; a game
    /// that forgets it reads as broken rather than as unconfigured.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The rule that decides what lands here, stated once so a later row cannot get it wrong: a value that
    /// arrived from <see cref="Program"/> is applied but never written back; a value that arrived from a click
    /// is written.</b> It is enforced structurally rather than per row — this object <i>is</i> the player's
    /// answers, the game's own fields are what this run is doing, and only the settings verbs
    /// (<c>BS3DGame.Settings.cs</c>) ever write back into it. So a benchmark run pinned with <c>quality=</c>
    /// or muted with <c>mute</c> can click any other row without its arguments leaking into the file.
    /// </para>
    /// <para>
    /// <b>Two things deliberately do not persist.</b> <c>Unlock all</c> (#349), by its own ruling: a
    /// development switch that survives a restart is one that is eventually left on, and the single thing it
    /// must never do is make a real save look further along than it is. And the command-line pins
    /// (<c>quality=</c>, <c>ssaa=</c>, <c>scene=</c>, <c>sky=</c>, <c>exposure=</c>, <c>mute</c>,
    /// <c>fullscreen</c>, <c>nocap</c>, <c>render=</c>), which are a <i>run's</i> arguments and not the player's answers.
    /// </para>
    /// <para>
    /// Lenient like <c>PlayerProgress</c> and for a stronger reason: an unreadable save costs a campaign, but
    /// an unreadable settings file costs nothing worth refusing to start over. Anything that is not a settings
    /// file comes back as the defaults, and the backup is tried first — the write is
    /// <see cref="AtomicFile.WriteText"/>'s, the same discipline the save uses.
    /// </para>
    /// </remarks>
    internal sealed class GameSettings
    {
        internal const string FormatMarker = "bs3d-settings";
        internal const int CurrentVersion = 1;

        internal const string DefaultFileName = "Settings.json";
        internal const string BackupSuffix = ".bak";

        [JsonPropertyName("format")]
        public string Format { get; set; } = FormatMarker;

        [JsonPropertyName("version")]
        public int Version { get; set; } = CurrentVersion;

        //The four volume rows (#46), each 0..1. They are the reason this file exists at all: a player who
        //turns the music down turns it down again every single launch without one.
        [JsonPropertyName("master")]
        public float MasterVolume { get; set; } = 1f;

        [JsonPropertyName("sfx")]
        public float SfxVolume { get; set; } = 1f;

        [JsonPropertyName("music")]
        public float MusicVolume { get; set; } = 1f;

        [JsonPropertyName("ambience")]
        public float AmbienceVolume { get; set; } = 1f;

        /// <summary>
        /// The pad's two body motors (#378), 0 for off, on the same quarter-step ladder as the volumes above —
        /// it is the mix's fourth channel to the player (how hard the game hits back) rather than a control
        /// rate like <see cref="Sensitivity"/>, so it sits with what the volumes already are and not with what
        /// the sensitivities are.
        /// </summary>
        [JsonPropertyName("rumble")]
        public float RumbleStrength { get; set; } = 1f;

        /// <summary>
        /// Whether a backlit keyboard shows the game (#987): the loaded ball, the queue, the ending, the keys a card asks for. On by
        /// default, as the pad's motors are; a keyboard Windows' Dynamic Lighting does not list is never touched either way.
        /// </summary>
        [JsonPropertyName("keyboardLighting")]
        public bool KeyboardLighting { get; set; } = true;

        /// <summary>The tonemap's shutter, off the exposure ladder. Zero means the game's own default.</summary>
        [JsonPropertyName("exposure")]
        public float Exposure { get; set; }

        /// <summary>
        /// The player's multiplier over <c>MouseAim.SENSITIVITY</c>, off the sensitivity ladder (#384). 1 is the
        /// shipped feel, which is why it is the default rather than 0: unlike the exposure row above, there is
        /// no sentinel here, because there is no command-line argument that could want to mean "whatever the
        /// game thinks". Clamped on the way in by the game, so a hand-edited file cannot pin the aim at zero.
        /// </summary>
        [JsonPropertyName("sensitivity")]
        public float Sensitivity { get; set; } = 1f;

        /// <summary>
        /// The player's multiplier on the cursor's rate <b>while precisely aiming</b>, over the general one and
        /// over the lens's own FOV-ratio slowing (#384), off the same ladder (#497). Snapped onto the ladder by
        /// the game like <see cref="Sensitivity"/>.
        /// <para>
        /// <b>It ships at 1.25 since #477, and the figure is not a taste.</b> <c>PreciseAim.CursorRateScale</c>
        /// slows the leaned cursor by the ratio of the two fields' half-angle tangents — 0.828 on this game's
        /// pair, a <b>17.2 %</b> slowdown — which is geometrically right and which the owner's playtest read as
        /// simply too slow. 1.25 puts the leaned rate back at <b>1.035 ×</b> the overview's, parity to within
        /// 3.5 %, so out of the box the hand moves in precise aim at about the speed it moves outside it. A
        /// player who wants #384's geometric answer sets the row to 100 %.
        /// </para>
        /// <para>
        /// <b>The default is the next rung, 1.5, since #644</b>: once the lean stopped stepping pixel by pixel, the
        /// owner asked for it "a little faster by default" than parity. 0.828 × 1.5 = <b>1.24 ×</b> the overview's
        /// rate. 1.25 stays on the ladder for a player who wants parity.
        /// </para>
        /// <para>
        /// ⚠ <b>An existing save keeps whatever it stored</b>, since this default only fills a missing value —
        /// so the machine that raised #477 has to touch the row once, or delete the key. That is the right way
        /// round: a settings file is the player's, and a new default silently rewriting one would be worse than
        /// the complaint it answers.
        /// </para>
        /// </summary>
        [JsonPropertyName("aimSensitivity")]
        public float AimSensitivity { get; set; } = 1.5f;

        /// <summary>
        /// The touch screen's dial on a finger's aim (#1051): a rung of the mouse's ladder, multiplying
        /// <c>TouchControls.AIM_RADIANS_PER_HEIGHT</c>. Its own row and not the mouse's, because a drag across glass and a
        /// mouse's counts share no unit.
        /// </summary>
        [JsonPropertyName("touchSensitivity")]
        public float TouchSensitivity { get; set; } = 1f;

        /// <summary>
        /// Whether the touch screen aims on its right side and fires and moves on its left (#1050, the owner: "maybe someone
        /// will want to aim on the right side of the screen").
        /// </summary>
        [JsonPropertyName("touchAimOnRight")]
        public bool TouchAimOnRight { get; set; }

        /// <summary>
        /// Whether precise aim toggles (#1054): the right button or the pad's left trigger pressed once leans in and the
        /// lean stays until the next press. The owner's ask, after the touch screen's toggle (#1051). False is the hold it
        /// was, the pad's lean following the trigger's pull (#520).
        /// </summary>
        [JsonPropertyName("preciseAimToggle")]
        public bool PreciseAimToggle { get; set; } = true;

        /// <summary>
        /// The sky the front end comes up under, or 0 for "whatever the scene wants". It is seeded
        /// <b>before</b> <c>SetScene</c> runs rather than after, which is what keeps it from overriding the
        /// scenes that state a dome of their own (<c>SkyDome.SceneDefault</c>: the sea, the savanna, the tropics,
        /// the volcano, Mars, the storm, the icesheet, the forest, the outback, the meadow, the desert and the mountains) — those replace it, every other scene keeps it. This is therefore exactly as
        /// durable as the dome ever is: a scene change or a level still says what sky it stands under, which
        /// is the dome's nature and not this file failing to hold it.
        /// </summary>
        [JsonPropertyName("sky")]
        public byte SkyDome { get; set; }

        /// <summary>
        /// <b>True by default, so a first launch fills the screen</b> (#455). It is the one default that is
        /// about people who have never run this game: until #453 made the build downloadable, every machine
        /// that ran it had a settings file, and the `false` this used to inherit from <c>bool</c> was an
        /// omission rather than an answer — a stranger's first impression was a 1600×900 window on a 4K panel.
        /// Fullscreen here costs nothing it would not cost anyway: <c>SetGraphics</c> is borderless at
        /// <c>CurrentDisplayMode</c> (#157), so it is the panel's own resolution with nothing scaled (on a display
        /// scaled above 100 % only since the game declared itself DPI-aware, #825) and no display mode to lose (the 3D alone is drawn smaller when the player's <see cref="RenderHeight"/> says so,
        /// #801). The moment the player answers — F11 or the Settings row, both of which write
        /// through <c>ToggleFullscreen</c> — this default never speaks again.
        /// </summary>
        [JsonPropertyName("fullscreen")]
        public bool Fullscreen { get; set; } = true;

        /// <summary>
        /// Whether the back buffer may be 10 bits a channel where the window's monitor reports 10 (#859). <b>True by
        /// default</b>: the setting is the way back to 8 bits, the owner's rule — on, it changes nothing but the last
        /// quantisation of the frame, and only on a panel that reports deep colour; a panel that reports 8 bits, the
        /// Potato path and a driver that refuses the swap chain all hold it at 8 with the row saying why. Read once
        /// at startup and applied again through a device reset when the row is clicked (<c>ToggleTenBitColour</c>).
        /// </summary>
        [JsonPropertyName("tenBitColour")]
        public bool TenBitColour { get; set; } = true;

        /// <summary>
        /// <b>True by default, because that is what the game already did</b> — <c>InfoRenderer</c> is a
        /// <c>DrawableGameComponent</c> and nothing ever set its <c>Visible</c>, so the overlay has always
        /// come up on. A default of false here would have turned it off for everyone as a side effect of
        /// making it persist, which is not what "remember what the player chose" means.
        /// </summary>
        [JsonPropertyName("fpsOverlay")]
        public bool FpsOverlay { get; set; } = true;

        /// <summary>
        /// The height the 3D is drawn at (#801), the menus and the HUD staying the display's. <b>Null (absent) until the
        /// player chooses</b>, and the build's default answers: native on Windows; on the Raspberry Pi native too, with one
        /// automatic step down to 1280x720 when the game measures that it is not holding the refresh (the owner's rule, so
        /// a faster Pi simply stays native). <b>0 is native, chosen</b>, which switches that step off as surely as any
        /// height does. A height rather than a share of the display, because the cost follows pixels: a Pi moved to a 4K
        /// television keeps its 720 rows. Snapped in memory to the display's own ladder (<c>RenderResolution</c>), never in
        /// the file; a negative value reads as not chosen.
        /// </summary>
        [JsonPropertyName("renderHeight")]
        public int? RenderHeight { get; set; }

        [JsonPropertyName("uncappedFps")]
        public bool UncappedFps { get; set; }

        /// <summary>
        /// A phone's own 60 Hz (#1074, the owner's choice): the FPS limit row there asks the display for its 60 Hz mode in
        /// place of its fastest, a cooler phone and a clean frame under vsync where a tier cannot hold 120. Nothing on a
        /// monitor, where the row is Monitor or Unlimited.
        /// </summary>
        [JsonPropertyName("phoneSixtyHz")]
        public bool PhoneSixtyHz { get; set; }

        [JsonPropertyName("aberration")]
        public bool Aberration { get; set; } = true;

        [JsonPropertyName("grain")]
        public bool Grain { get; set; } = true;

        /// <summary>
        /// Whether what moves is smeared along its motion (#402) — the barrel as it is swung, the shot, a falling
        /// group, the frame under the recoil's kick. On by default, like the lens's other looks, and a taste toggle
        /// like them; a quality tier that cannot afford it leaves it off whatever this says.
        /// </summary>
        [JsonPropertyName("motionBlur")]
        public bool MotionBlur { get; set; } = true;

        /// <summary>
        /// Whether a big collapse still takes the camera (#290). On by default and turned off by the player,
        /// which is the shape the request asked for: the flourish is part of the game and every player who has
        /// not opened this page has seen it — this is an opt-<i>out</i> for the ones who would rather keep
        /// shooting. Nothing else about a drop changes when it is off; only the camera stays where it was.
        /// </summary>
        [JsonPropertyName("dropCinematic")]
        public bool DropCinematic { get; set; } = true;

        /// <summary>
        /// Whether the tutorial's cards are shown — the first two chapters' since #666 (#189). On by default, for the player the
        /// tutorial exists for — the one who has just downloaded the game and read nothing — and turned off by
        /// the player who does not want to be told; the same opt-out shape as <see cref="DropCinematic"/>.
        /// What has already been <i>taught</i> is the save's business (<c>PlayerProgress.Lessons</c>), not
        /// this file's: this is a preference, that is a record.
        /// </summary>
        [JsonPropertyName("tutorial")]
        public bool Tutorial { get; set; } = true;

        /// <summary>
        /// Whether the game opens on the 2D logo (#621) — the splash that fades up out of black and then gives
        /// way to the menu — or straight on the main menu. On by default, because that is what the game already
        /// did and a file written before the row existed says nothing; the same opt-out shape as
        /// <see cref="DropCinematic"/> and <see cref="Tutorial"/>, and no format bump, since a missing key reads
        /// as that default. Read once, when the stack is built at boot, so a click on the row takes effect at the
        /// next launch. The <c>nosplash</c> launch argument skips it for one run and is never written here.
        /// </summary>
        [JsonPropertyName("introLogo")]
        public bool IntroLogo { get; set; } = true;

        /// <summary>
        /// The tier the <b>player chose</b>, and null until they have chosen one — which is the whole of the
        /// owner's ruling on this row. The adaptive probe's verdict is deliberately <b>not</b> stored: it is
        /// measured rather than chosen, and the probe can only ever step a tier <i>down</i>, so a verdict that
        /// survived the session would be a ratchet — one unlucky window (a build running in the background, a
        /// thermal dip) would pin the game to Low for good and nothing but this row would ever raise it again.
        /// Re-measuring every launch costs a few seconds of one scene and cannot get stuck.
        /// <para>
        /// When it is set it behaves exactly as <c>quality=</c> does: the tier is applied and the probe is
        /// told not to second-guess it (<c>_qualityPinnedByPlayer</c>).
        /// </para>
        /// <para>
        /// Two clicks write it, both of them the player's (#390): the Quality row stores the tier it cycled to,
        /// and turning <see cref="AdaptiveQuality"/> off stores the tier that row is showing. The second can be a
        /// tier the probe reached, and it is still not the ratchet above — the player turned the probe off while
        /// looking at it, with the Quality row beside the switch to raise it again.
        /// </para>
        /// <para>
        /// Stored by name. <c>"Ultra"</c> joined the three in #484 without a format bump, and a file from before
        /// it loads unchanged. The one direction that does not survive is backwards: a build older than #484 fails
        /// to parse <c>"Ultra"</c> (an unknown name is a <c>JsonException</c>) and falls to the backup and then to
        /// the defaults, so every setting in the file is lost to it, not only this one. Accepted — nobody
        /// downgrades a game on purpose. A bare number the converter also accepts is range-checked in
        /// <see cref="TryRead"/> and read as none chosen when this build has no such tier.
        /// </para>
        /// </summary>
        [JsonPropertyName("quality")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public QualityLevel? Quality { get; set; }

        /// <summary>
        /// Whether the scene's scenery is drawn (#808): null or true, its default on every desktop tier; false, turned off on a
        /// dev build's Scenery row - the island, the cluster, the gun and the sky stand alone. Absent from a file unless turned
        /// off. <b>A release does not obey a stored false</b> (#1441, <see cref="Screens.SceneryRow.Shown"/>), and leaves it as it
        /// found it: it changes nothing there, and a dev build on the same profile still finds the answer given in it.
        /// </summary>
        [JsonPropertyName("scenery")]
        public bool? Scenery { get; set; }

        /// <summary>
        /// Whether the game may lower the tier on its own (#390), for the player who would rather keep one —
        /// High included — at whatever frame rate it costs. <b>True by default, because that is what the game
        /// already did</b>, so nobody who never opens the page sees a change.
        /// <para>
        /// False pins the tier at startup exactly as a stored <see cref="Quality"/> does, and wins when none is
        /// stored too: the tier is then High, the authored look. A stored tier switched the probe off before
        /// this existed, so a file written back then — a tier and no key — still pins, and the row reads Off
        /// over it. The two clicks keep the pair honest from here on: picking a tier writes this false, and
        /// turning this back on clears the tier.
        /// </para>
        /// </summary>
        [JsonPropertyName("adaptiveQuality")]
        public bool AdaptiveQuality { get; set; } = true;

        /// <summary>
        /// Whether the player's cleared levels go to the online score boards (#546, #542). <b>Nothing is sent
        /// unless the player turned it on</b> — the boards are opt-in — and since #763 there are <b>three
        /// states</b>, because the first-launch nickname question has to tell a player who never decided from one
        /// who said no: <b>null</b> (the key absent) is "never decided", and is what a fresh install holds until the
        /// question is answered; <b>true</b> is on, by a confirmed nickname or the Settings row; <b>false</b> is a
        /// decision to stay off, by Skip, by the Settings row, by a second Esc on the question
        /// (<see cref="NicknameDismissed"/>) or by removing the scores. Only null is ever asked about, so the
        /// question stops for good once it is false. Everything that sends reads this as <c>== true</c>.
        /// <para>
        /// <b>A file written since #546 that says <c>"online": false</c> reads as a decision</b>: the key was written
        /// for every player whether they had touched the row or not (a plain bool is never null), so such a file cannot
        /// be told from an untouched one, and not asking is the safe way to be wrong. The identity it sends under is
        /// not here but in <c>Online.json</c> (<see cref="Online.OnlineIdentity"/>): this file is rewritten by every
        /// settings click and restored by hand after test runs, and a token has to survive both. The settings row that
        /// sets this is #548's.
        /// </para>
        /// </summary>
        [JsonPropertyName("online")]
        public bool? Online { get; set; }

        /// <summary>
        /// How many times the player has closed the first-launch nickname question with Esc and no answer (#763). The
        /// first leaves <see cref="Online"/> undecided so the next launch asks again; the second is taken as Skip and
        /// writes <see cref="Online"/> false (<see cref="Online.NicknamePrompt.Dismiss"/>). Absent while zero, so a
        /// player who never saw the question has no trace of it in the file, and cleared by any answer.
        /// </summary>
        [JsonPropertyName("nicknameDismissed")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int NicknameDismissed { get; set; }

        /// <summary>
        /// Whether the author's note every build shows on its first launch has been shown and left (#1083, #1255,
        /// <c>WelcomePage</c>). Absent while false, so a file from before the note, or from a Windows or Android version
        /// that never showed it, puts it up once.
        /// </summary>
        [JsonPropertyName("welcomeShown")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool WelcomeShown { get; set; }

        /// <summary>
        /// The score service to submit to, overriding the built-in one (#546). <b>No settings row shows it,
        /// deliberately</b>: it is for pointing a build at a local run of the API
        /// (<c>http://localhost:5000</c>) or at a test host, and a player has no reason to see it. It is also
        /// the only way a <b>local</b> build submits at all — a build that did not come out of a release has no
        /// server unless this names one, so a developer's runs never land on the public boards by accident.
        /// Null means the built-in one. <see cref="Online.OnlineScores"/> refuses anything but <c>https://</c>,
        /// or <c>http://</c> to this machine.
        /// </summary>
        [JsonPropertyName("server")]
        public string Server { get; set; }

        [JsonIgnore]
        internal string Path { get; private set; }

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>
        /// Reads the settings at <paramref name="path"/>, falling back to the backup and then to the
        /// defaults. Never throws: there is no state of this file that is worth not starting the game over.
        /// </summary>
        internal static GameSettings Load(string path)
        {
            GameSettings settings = TryRead(path);

            //A file that did not read is kept aside before the first settings click demotes it to the backup and
            //the second destroys it (#571), and said once - this used to fall to the defaults without a word
            if (settings == null)
            {
                string kept = AtomicFile.KeepUnreadable(path);
                settings = TryRead(path + BackupSuffix);
                kept ??= settings == null ? AtomicFile.KeepUnreadable(path + BackupSuffix) : null;

                if (kept != null)
                    Console.WriteLine($"[settings] '{path}' would not read (damaged, or a newer build's);"
                        + $" {(settings != null ? "using its backup" : "using the defaults")}, and the file is kept as '{kept}'");
            }

            settings ??= new GameSettings();

            //Bound to the real file whichever one answered — a recovered backup must not become where the
            //next write goes
            settings.Path = path;

            return settings;
        }

        /// <summary>
        /// Whether the file at <paramref name="path"/> (or its backup) names Potato on the Quality row (#808): what
        /// <c>Program.Main</c> asks before the game object exists, since the renderer is chosen there. Read only, with none
        /// of <see cref="Load"/>'s keeping of an unreadable file, which the game's own load does a moment later.
        /// </summary>
        internal static bool ChoosesPotato(string path) =>
            (TryRead(path) ?? TryRead(path + BackupSuffix))?.Quality == QualityLevel.Potato;

        private static float UnitRow(float value) => float.IsNaN(value) ? 1f : Math.Clamp(value, 0f, 1f);

        private static GameSettings TryRead(string path)
        {
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    GameSettings settings = JsonSerializer.Deserialize<GameSettings>(stream, Options);

                    if (settings?.Format == FormatMarker && settings.Version <= CurrentVersion)
                    {
                        //A tier this build does not have reads as "none chosen" rather than as an index off the
                        //end of QualityPreset.Presets: the string converter also accepts a bare number (#484)
                        if (settings.Quality.HasValue && !Enum.IsDefined(settings.Quality.Value)) settings.Quality = null;
                        if (settings.RenderHeight < 0) settings.RenderHeight = null;

                        //The mix's rows are 0..1 and go straight to SoundEffectInstance.Volume, which refuses
                        //anything outside that - a hand-edited "master": 4 must not be the reason a click throws
                        //(#571). NaN falls to full, the row's default.
                        settings.MasterVolume = UnitRow(settings.MasterVolume);
                        settings.SfxVolume = UnitRow(settings.SfxVolume);
                        settings.MusicVolume = UnitRow(settings.MusicVolume);
                        settings.AmbienceVolume = UnitRow(settings.AmbienceVolume);
                        settings.RumbleStrength = UnitRow(settings.RumbleStrength);

                        return settings;
                    }
                }
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException
                or ArgumentException or NotSupportedException)
            {
                //Whatever is there is not settings
            }

            return null;
        }

        /// <summary>
        /// Writes the answers back, atomically. Every row is a discrete click — there is no slider to
        /// debounce — so this is called from the settings verbs directly rather than on a timer.
        /// </summary>
        internal void Save() => AtomicFile.WriteText(Path, JsonSerializer.Serialize(this, Options), BackupSuffix);
    }
}
