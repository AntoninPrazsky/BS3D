using BS3D.Platform;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;

namespace BS3D
{
    /// <summary>
    /// The <b>adaptive-quality probe</b> and the tier it settles on: the frame-rate floor taken from the
    /// monitor the window is actually on, the warmup that skips the opening hitch, the <b>ramp gate</b> that
    /// holds the verdict until the frame rate has stopped climbing (a GPU spinning its clocks up reads slow),
    /// the two latches that stop it oscillating, and what a tier actually changes.
    /// </summary>
    /// <remarks>
    /// Split out of <c>BS3DGame.cs</c> in #71, where it was a region nested inside the menu's — which is what
    /// the file outgrowing its own map looks like. The Win32 side of the refresh reading left with it, to
    /// <see cref="DisplayRefresh"/>.
    /// </remarks>
    public partial class BS3DGame
    {
        #region Adaptive quality

        /// <summary>
        /// Which bundle of detail the frame is being drawn at, and the setting the player sees. It starts at
        /// <see cref="QualityLevel.High"/> — the look the game is authored at; Medium on a phone (<see cref="PhoneTiers"/>) — and only ever comes down, either
        /// because the player asked or because <see cref="TuneQualityToFrameRate"/> measured this machine. The one
        /// way up is the player's: <see cref="QualityLevel.Ultra"/> (#484) is reached only through the Quality row
        /// or <c>quality=ultra</c>, both of which pin the tier and so shut the probe.
        /// </summary>
        private QualityLevel _quality = PhoneTiers.StartingTier;

        internal QualityLevel Quality => _quality;

        /// <summary>
        /// What the Settings page's Auto quality row shows (#390): whether the probe may still lower the tier.
        /// Read off <see cref="_qualityPinnedByPlayer"/> rather than kept as a flag of its own, so the row cannot
        /// say anything the probe is not doing — a tier picked on the Quality row, or named on the command line,
        /// reads as Off, because for this run it is.
        /// </summary>
        internal bool IsAdaptiveQualityEnabled => !_qualityPinnedByPlayer;

        /// <summary>
        /// Whether this build holds one tier the player cannot change (#788): GamePi, at Potato, and a Windows run started
        /// with <c>potato</c>. The Quality and Auto quality rows still stand on the page, so it keeps its shape, and say so
        /// instead of cycling. Not a run on Potato the player chose on the Quality row (#808): that row stays theirs. See
        /// <see cref="QualityLock"/>.
        /// </summary>
        internal bool IsQualityLocked => QualityLock.Tier.HasValue && !QualityLock.ChosenInSettings;

        /// <summary>
        /// Whether the tier stored for the next start needs the other renderer (#808): Potato picked on the desktop path, or a
        /// desktop tier picked on a Potato run. Until a start the run draws what it drew, so the benchmark measures nothing it
        /// could name (#1275: its own Potato offer leads straight here).
        /// </summary>
        internal bool QualityAwaitsRestart =>
            !IsQualityLocked && _settings.Quality is QualityLevel stored && (stored == QualityLevel.Potato) != PotatoPath;

        /// <summary>The Quality row's words in a sentence: the tier waiting for a restart by its name alone, where the page around it says the rest.</summary>
        internal string QualityInProse => QualityAwaitsRestart ? _settings.Quality.ToString() : QualityLabel;

        /// <summary>
        /// What the Quality row says (#808). A locked build says so. A tier stored for the next start that needs the other
        /// renderer - Potato picked on the desktop path, or a desktop tier picked on a Potato run - says "(restart)",
        /// since the renderer is chosen when the process starts. The desktop path with its scenery turned off reads
        /// "Custom" (the owner's word): the tier is still in force, but the look is no longer the tier's own.
        /// </summary>
        internal string QualityLabel
        {
            get
            {
                if (IsQualityLocked) return $"{_quality} (locked)";

                if (QualityAwaitsRestart) return $"{_settings.Quality} (restart)";

                if (PotatoPath) return QualityLevel.Potato.ToString();

                return SceneryShown ? _quality.ToString() : "Custom";
            }
        }

        /// <summary>
        /// What the Auto quality row says. On the Potato path the tier probe never steps a tier, chosen or held (#808) - but
        /// on a locked run it is the very probe that steps the Pi's resolution (#801), so while the Resolution row stands at
        /// Auto the row says what the probe governs here, "On (resolution)", and "Off (locked)" only once the player has
        /// pinned a resolution, which is the one state where the probe has nothing left to do (#832: it read "Off (locked)"
        /// while the resolution was being lowered under it, the owner's choice of wording). Either way the row does nothing
        /// when clicked.
        /// </summary>
        internal string AdaptiveQualityLabel =>
            IsQualityLocked ? (IsResolutionAutomatic ? "On (resolution)" : "Off (locked)")
            : PotatoPath ? "Off (Potato)"
            : IsAdaptiveQualityEnabled ? "On" : "Off";

        /// <summary>
        /// True once the quality tier is not to be touched again: the player named one on the command line, the
        /// player set one in Settings or turned Auto quality off, the machine proved fast enough, or there is
        /// nothing left to lower. It is a one-way latch on purpose — a dial that keeps moving under the player is
        /// worse than one that is merely wrong once.
        /// </summary>
        private bool _qualitySettled;

        /// <summary>
        /// Whether the tier was fixed by the player (the command line, the Quality row, or Auto quality turned
        /// off) rather than reached by the probe. A player-fixed tier is the player's decision and is never
        /// re-measured; a probe-reached one is only this machine's answer for <i>this</i> back-buffer size, so a
        /// fullscreen switch — which moves the back buffer from 1600×900 to the display's native resolution and
        /// back, a fill-rate change of several times — re-opens it (see <see cref="ToggleFullscreen"/>).
        /// </summary>
        private bool _qualityPinnedByPlayer;

        private float _qualityWarmupLeft = QUALITY_WARMUP_SECONDS;
        private float _qualityWindowSeconds;
        private int _qualityWindowFrames;

        /// <summary>
        /// The frame rate the previous verdict window came out at, or 0 before there is one. The downward step
        /// is gated on this: a window more than <see cref="QUALITY_RAMP_FRACTION"/> faster than the one before
        /// it is a GPU still spinning up rather than the machine's steady answer, so it only rolls the
        /// measurement forward. Zeroed whenever a fresh measurement phase begins — a tier step re-arming the
        /// warm-up, or the probe being re-opened.
        /// </summary>
        private float _qualityPrevWindowFps;

        /// <summary>
        /// The frame rate below which the probe spends image quality. Derived from the display's refresh rather
        /// than fixed, so the target tracks the monitor the player is actually on: a 75 Hz panel wants ~75, a
        /// 60 Hz one ~60, a 144 Hz one ~144. The probe settles when the machine reaches the refresh less
        /// <see cref="QUALITY_REFRESH_MARGIN"/> of it, not when it merely clears 45 — the old fixed floor was tuned to a 60 Hz laptop and left a fast
        /// card on a 75 Hz panel pinned to High at 37 FPS because 37 was never going to clear a verdict it was
        /// never measured against (a windowed run had settled the latch first).
        /// </summary>
        private float _qualityMinFps = DEFAULT_QUALITY_MIN_FPS;

        /// <summary>
        /// Ignored before this much of the run has passed. The opening frames are shader compiles, the first
        /// touch of every render target and the window settling, and none of them are what this machine costs
        /// to draw. Counted in <b>seconds</b> rather than frames deliberately: a fixed frame count is itself a
        /// function of the frame rate, so on the slow hardware this exists for it would wait the longest. It no
        /// longer has to cover the GPU's clock ramp — that is the ramp gate's job (<see cref="QUALITY_RAMP_FRACTION"/>),
        /// because the ramp is not a fixed length and this is.
        /// </summary>
        private const float QUALITY_WARMUP_SECONDS = 1.5f;

        /// <summary>How long a verdict is averaged over. Long enough that a single hitched frame cannot cause one.</summary>
        private const float QUALITY_WINDOW_SECONDS = 1.5f;

        /// <summary>
        /// Below this, the frame rate is judged bad enough to be worth spending image quality on. Derived from
        /// the display's refresh at startup (see <see cref="SetQualityMinFpsFromRefresh"/>), so it tracks the
        /// monitor the player is actually on rather than a single fixed floor. Comfortably under that refresh,
        /// so a limiter-capped machine (the normal case) never trips it — a 75 Hz panel reads 78, not as "only
        /// just enough". This said "vsync-capped" until #270 replaced the vsync with <see cref="Platform.FrameLimiter"/>,
        /// whose target sits a few per cent <i>above</i> the refresh and so only widens the gap.
        /// </summary>
        private const float DEFAULT_QUALITY_MIN_FPS = 45f;

        /// <summary>
        /// The probe asks for this fraction of the display's refresh. The floor is the refresh <i>minus</i> this
        /// margin: 75 Hz → 67.5, 60 Hz → 54, 144 Hz → 129.6. The margin keeps a limiter-capped machine from
        /// tripping the probe on the jitter of its own cap.
        /// </summary>
        private const float QUALITY_REFRESH_MARGIN = 0.1f;

        /// <summary>
        /// A sanity floor on the refresh-derived target, for an adapter that reports nothing sensible (headless,
        /// a remote session). The number is the old fixed floor — below any common refresh — so behaviour there
        /// is unchanged.
        /// </summary>
        private const float QUALITY_MIN_FPS_FLOOR = 45f;

        /// <summary>
        /// How much faster than the previous verdict window a window may be and still be judged the machine's
        /// steady frame rate rather than a GPU still ramping its clocks. Below this, consecutive windows differ
        /// only by measurement and orbit noise — the plateau; a genuine spin-up climbs far faster (measured at
        /// 10 %+ per window on the desktop this was tuned against, against a plateau noise of about 2 %). The
        /// tier is stepped down only once the frame rate has flattened to within it, so the probe never spends
        /// image quality on a ramp-up window — which a fixed warm-up alone could not prevent, the warm-up being
        /// a fixed length and the ramp not (see <see cref="TuneQualityToFrameRate"/>).
        /// </summary>
        private const float QUALITY_RAMP_FRACTION = 0.03f;

        /// <summary>
        /// The frame rate under which the Raspberry Pi's automatic step lowers the resolution (#801): the refresh less
        /// <see cref="RESOLUTION_REFRESH_MARGIN"/>. Closer to the refresh than the quality floor, by the owner's rule: the
        /// Pi steps down when it is <i>not holding 60</i>, where the desktop spends image quality only when well short.
        /// </summary>
        private float _resolutionMinFps = DEFAULT_QUALITY_MIN_FPS;

        /// <summary>
        /// The share of the refresh the resolution step forgives: 60 Hz gives 57. A machine holding the refresh sits on the
        /// limiter's cap a few per cent above it (<see cref="Platform.FrameLimiter"/>), so its jitter stays above this.
        /// </summary>
        private const float RESOLUTION_REFRESH_MARGIN = 0.05f;

        /// <summary>The height the Pi's automatic step goes to, or the display's rung nearest it (#801).</summary>
        private const int AUTO_RENDER_HEIGHT = 720;

        /// <summary>Whether the automatic step has been taken this run: once, and never back up (#801).</summary>
        private bool _resolutionStepped;

        /// <summary>
        /// How long the frame rate has to stay under <see cref="_resolutionMinFps"/> before the resolution is lowered (#834):
        /// seconds of verdict windows in a row, every one under the floor. One window was enough until then, and one
        /// window is what a window being dragged across the desktop costs - the owner's v0.3.6 run stepped to 720p at 37 FPS
        /// on a level the Pi holds at the refresh fullscreen. The owner's rule: we would rather not lower the resolution at
        /// all, so only a machine that has been short of the refresh for a sustained stretch is answered with the step. A
        /// window at or above the floor ends the stretch (and settles the probe, as it always did: a drop that recovered was
        /// not the machine). The desktop's tier step keeps its own one-window verdict (#298); this is the resolution's rule.
        /// </summary>
        private const float RESOLUTION_SUSTAIN_SECONDS = 10f;

        /// <summary>
        /// The stretch so far: seconds of consecutive verdict windows under the resolution floor, ramp windows included,
        /// since they are under it too (#834). Zero outside a stretch. Only meaningful on a pinned tier, where the probe's
        /// verdict is the resolution (#801).
        /// </summary>
        private float _resolutionLowSeconds;

        #endregion

        /// <summary>
        /// Sets the probe's frame-rate floor from the display's refresh, less <see cref="QUALITY_REFRESH_MARGIN"/>
        /// so a limiter-capped machine does not trip it on the jitter of its own cap. The floor is clamped to
        /// <see cref="QUALITY_MIN_FPS_FLOOR"/> so a headless or remote adapter that reports no refresh keeps the
        /// old fixed number rather than settling at zero (which would make every run "fast enough" instantly).
        /// On a phone the floors come off at most <see cref="PhoneTiers.TARGET_FPS"/> (<see cref="PhoneTiers.FloorRefresh(float)"/>),
        /// while the limiter still follows the display.
        /// </summary>
        private void SetQualityMinFpsFromRefresh()
        {
            //The window's own monitor, not the primary one: passing null asks a different question on any
            //machine with two monitors, which is #81. The Win32 side of it is DisplayRefresh's (#71); a window
            //that cannot be resolved yet reads as Zero there and falls back to the primary display.
            float refresh = 0f;
            if (DisplayRefresh.TryGetForWindow(Window?.Handle ?? IntPtr.Zero, out int hz)) refresh = hz;

            //A phone's floors stop at its target (#1070): a display at 120 Hz raises the limiter below, never these
            refresh = PhoneTiers.FloorRefresh(refresh);
            _qualityMinFps = Math.Max(refresh * (1f - QUALITY_REFRESH_MARGIN), QUALITY_MIN_FPS_FLOOR);
            _resolutionMinFps = Math.Max(refresh * (1f - RESOLUTION_REFRESH_MARGIN), QUALITY_MIN_FPS_FLOOR);

            //The frame limiter's target comes off the SAME reading (#270), so there is one place that answers
            //"what is this monitor's refresh" and the two cannot drift apart. Kept raw rather than floored the
            //way the probe's number is: a floor is right for a verdict about the machine and wrong for a cap,
            //where an adapter reporting nothing must mean "do not limit" and not "limit to 45".
            //TryGetForWindow leaves hz at 0 when it has no answer, which is exactly the "do not limit" value
            _displayRefreshHz = hz;
        }

        /// <summary>
        /// Lowers supersampling on a machine that visibly cannot afford it, measured rather than guessed.
        /// Driven by the <see cref="Screens.BackdropScreen"/>, which updates exactly while the front end is what is
        /// being drawn — and the front end is a fair probe on its own: it draws the same city, clouds, glare
        /// and tonemap the game does, at the same factor, and it is the fixed scene cost rather than the ball
        /// count that dominates on the hardware this exists for (#64).
        /// <para>
        /// It notices by <b>timing the frames it is already drawing</b>, not by recognising the adapter. A
        /// name or vendor list is wrong on the first machine nobody tested — plenty of AMD parts are discrete,
        /// plenty of Intel ones now are too — and it cannot see the other reasons a frame is slow: a 4K
        /// display, a laptop on battery, something else eating the GPU.
        /// </para>
        /// <para>
        /// One step per verdict and never upwards. Raising it again on a machine that recovered would put the
        /// player back where they started, and a quality dial that oscillates is worse than one set too low.
        /// </para>
        /// </summary>
        /// <param name="elapsed">The frame's real time.</param>
        /// <param name="where">
        /// What is being judged, for the log line: "menu" or "level". Named by the caller because the probe
        /// cannot see which screen is on top, and the distinction is the whole point of the second caller.
        /// </param>
        /// <param name="judged">
        /// Whether this frame is one a verdict may be taken on. The front end says no for the whole of its pass over the glass
        /// (#1214), which refracts a pane that fills the frame: the verdict is about the wide turn, and four routes reopen the
        /// probe wherever the flight has got to (see <see cref="Screens.BackdropScreen"/>'s cycle). The heat is watched either way.
        /// </param>
        internal void TuneQualityToFrameRate(float elapsed, string where, bool judged = true)
        {
            WatchDeviceHeat(elapsed, where);

            //Nor under a running benchmark (#988), which measures the tier the player has and lets the frame run free
            if (_qualitySettled || _benchmarking) return;

            //Nor inside a phone's launch boost (#1336), the warm-up included: a window closed there judged clocks the level
            //would not keep, and settled at Medium a frame that ran at 50 a few seconds later
            if (PhoneTiers.InLaunchBoost()) return;

            if (_qualityWarmupLeft > 0f)
            {
                _qualityWarmupLeft -= elapsed;
                return;
            }

            //Nor on a frame its caller rules out (#1214): the window waits, its frames and seconds both, so what it averages
            //is the frames it may judge
            if (!judged) return;

            //Nor while the physics warm-up steps its throwaway world on the other cores (#1086): it is no part of what a frame
            //of this game costs, and a window it shared could take a tier off the menu for the whole session
            if (Screens.PhysicsWarmup.Running) return;

            _qualityWindowSeconds += elapsed;
            _qualityWindowFrames++;

            if (_qualityWindowSeconds < QUALITY_WINDOW_SECONDS) return;

            float fps = _qualityWindowFrames / _qualityWindowSeconds;
            float windowSeconds = _qualityWindowSeconds;

            _qualityWindowSeconds = 0f;
            _qualityWindowFrames = 0;

            //On a pinned tier the probe runs at all only for the Pi's resolution (#801), and judges against its floor
            if (fps >= (_qualityPinnedByPlayer ? _resolutionMinFps : _qualityMinFps))
            {
                //Fast enough for what is on screen NOW. The latch closes here rather than the probe watching
                //for ever — a dial that keeps moving under the player is worse than one merely set wrong once
                //— and it is re-opened deliberately, by whoever changes what a frame costs: the fullscreen
                //switch, and the building of a level (see ReopenQualityProbe).
                //
                //It used to close for the whole session, on the reasoning that "the only thing that could trip
                //it is the player alt-tabbing away". That reasoning is still wrong and the re-open still earns
                //its keep: the verdict lands once the frame rate settles, on the MENU, which has no cluster in
                //it, while the heaviest thing the game draws is a level — and the shipped set runs from 225
                //balls to 959.
                //
                //⚠ The MEASUREMENT this used to cite has been retracted (#209). It read "Onion played the
                //whole level at 37.5 FPS on a 75 Hz panel, exactly half refresh, with nothing left watching to
                //take it down to the Medium that holds 75" — and half refresh for a frame that is nowhere near
                //that dear is #270's vsync signature, not a cost. Re-measured after #270 removed the vsync, on
                //the machine it was reported from (5900X / 6900XT, fullscreen 3840×1600, level loaded): Onion
                //costs 5.96 ms at High, so it holds the refresh with better than twice the headroom, and run
                //un-pinned it now draws NO verdict at all — the probe leaves it on High and it sits flat on the
                //limiter. The re-open stays because its argument stands on the shipped ball counts; what does
                //not stand is the idea that this level ever needed a tier.
                //
                //⚠ AND THAT LAST SENTENCE IS A FACT ABOUT THE DESKTOP, WHICH #298 THEN MEASURED THE OTHER WAY
                //ROUND ON THE MACHINE THIS PROBE EXISTS FOR. On the reference APU (5700U + integrated Radeon,
                //nocap, windowed 1600x900) every shipped level measured misses the panel's 16.1 ms at High by
                //1.4x to 2.4x — Ziggurat 37.9, Ten 39.1, Turbine 32.3, One 26.0, Spring 22.3 — and Medium is
                //worth 46 to 58 % of the frame on the scenes whose pass scales with the pixel count. So the
                //probe and the ladder are load-bearing here even though nothing on the desktop needs them, and
                //neither of those two readings can be quoted for the other machine. See "The quality tier" in
                //docs/game-shell.md for the whole matrix and for the hole it found in the ladder.
                _resolutionLowSeconds = 0f;
                _qualitySettled = true;
                return;
            }

            //Under the floor on a pinned tier: the stretch the resolution step waits for (#834) grows by this window, ramp
            //or not - a ramp window is under the floor as well, and the stretch is how long the machine has been short of
            //the refresh, not how many plateaued windows it has shown. Said once, at the stretch's first window, so a run
            //that never steps still says what it watched and why; the step itself has its own line (LowerResolution).
            if (_qualityPinnedByPlayer && CanLowerResolution)
            {
                if (_resolutionLowSeconds == 0f)
                    Console.WriteLine($"[resolution] {fps:F0} FPS in the {where} at {_renderSize.X}x{_renderSize.Y} (floor {_resolutionMinFps:F0}) — under the floor, lowering after {RESOLUTION_SUSTAIN_SECONDS:F0} s of it");

                _resolutionLowSeconds += windowSeconds;
            }

            //Below the floor — but a GPU still spinning its clocks up reads below it too, and stepping the tier
            //on a ramp-up window is the wrong drop this gate exists to stop. Measured on the desktop this was
            //tuned against: the Forest holds High at the 60 FPS vsync cap once warm, yet climbs 46 → 50 → 57 →
            //60 over the first four seconds, and a verdict taken at three read 52 and spent a tier the machine
            //did not need. So a downward step waits until the frame rate has PLATEAUED — a window still more
            //than QUALITY_RAMP_FRACTION faster than the one before it is the ramp, not the machine, and only
            //rolls the measurement forward. The first window has no predecessor (prev is 0), so it always reads
            //as still-climbing: a drop therefore takes at least two windows, never one. The warm-up cannot do
            //this on its own — it is a fixed length and the ramp is not, and the slow hardware this exists for
            //is the slowest to climb.
            if (fps > _qualityPrevWindowFps * (1f + QUALITY_RAMP_FRACTION))
            {
                _qualityPrevWindowFps = fps;
                return;
            }

            //The Raspberry Pi's lever (#801): its tier is locked, so what it spends is resolution, in one step to 1280x720
            //(the display's rung nearest it), and only while the player has chosen none - see GameSettings.RenderHeight -
            //and only once the frame rate has been under the floor for RESOLUTION_SUSTAIN_SECONDS of windows in a row (#834):
            //until then the probe keeps measuring, and a window at or above the floor settles it at native above
            if (_qualityPinnedByPlayer)
            {
                if (CanLowerResolution && _resolutionLowSeconds < RESOLUTION_SUSTAIN_SECONDS) return;

                if (CanLowerResolution) LowerResolution(fps, where);

                _qualitySettled = true;
                return;
            }

            //Nothing left to give, and the step below would "lower" Low to Low — a [quality] line and a notice for
            //a change that never happened. Reachable because a re-open does not ask which tier is in force: a
            //level built at Low, or Auto quality turned back on over a pinned Low (#390). And Potato (#788), which
            //is below Low but LAST in the enum, so the arithmetic step below would "lower" it to Ultra. The probe
            //never runs at Potato - GamePi and the potato argument lock it, pinned and settled, a Potato chosen on the row
            //is pinned too, and turning Auto quality on over it goes back to High (#808) - so this is
            //insurance rather than a live path, like the general step it guards.
            if (_quality is QualityLevel.Low or QualityLevel.Potato)
            {
                //Potato is below Low (#1060 on a phone, #1275 on Windows too), a different renderer that only a start can
                //switch to: said, not stored
                if (_quality == QualityLevel.Low && !PotatoPath) SuggestPotato(fps, where);

                _qualitySettled = true;
                return;
            }

            //Steps the TIER, not supersampling alone, which is the whole point of #63: on the two city scenes
            //supersampling is only the first of three measured levers, and stepping it alone left the neon city
            //at 30 FPS with 40% still on the table. One rung down whatever the rung: this read "High ? Medium :
            //Low" until #484, which would have stepped Ultra straight to Low. The probe should never be running
            //at Ultra (only a pinned tier reaches it, and Auto quality turned on hands it back at High), so the
            //general step is insurance rather than a live path.
            QualityLevel lowered = (QualityLevel)((int)_quality - 1);

            //Named by the caller rather than assumed to be the menu, which is what this line used to say: the
            //probe judges a level's frame too now, and which of the two it caught is the first thing a reader
            //of this line wants — a step taken in play means the level is heavier than the front end, which is
            //a fact about the level and not about the machine.
            Console.WriteLine($"[quality] {fps:F0} FPS in the {where} at {_quality} (floor {_qualityMinFps:F0}) — lowering to {lowered}");

            ApplyQuality(lowered);
            ShowQualityNotice(lowered);

            //A tier step resizes the scene target, which hitches a frame or two (it would also rebuild the
            //city if the tiers still differed in radius — since the sort none does, see QualityLevel). Left
            //unarmed, the very next window would measure that hitch and step again on the strength of it. The
            //ramp tracker is cleared with it, so the new tier's first window is judged from a clean slate
            //rather than against the old tier's plateau.
            _qualityWarmupLeft = QUALITY_WARMUP_SECONDS;
            _qualityPrevWindowFps = 0f;

            //Low is measured too (#1060 on a phone, #1275 on Windows): Potato is below it from the next start, and the bottom
            //branch above says so if Low misses. Only the Potato path has nothing under it, and it never steps to here.
            if (_quality == QualityLevel.Low && PotatoPath) _qualitySettled = true;
        }

        /// <summary>
        /// Re-opens the latch so the next window is judged afresh, for a change that makes a frame cost
        /// something other than what the last verdict was measured against. <b>A tier the player chose is never
        /// re-opened</b> — that is their decision, and <see cref="_qualityPinnedByPlayer"/> is what says so.
        /// <para>
        /// Called when a <b>level is built</b>, which is the case the probe could not see at all while it only
        /// ran under the front end: the menu has no cluster in it, the shipped set runs from 225 balls to 959,
        /// and the tier that clears the lightest frame of the session was being kept for the heaviest.
        /// </para>
        /// <para>
        /// Deliberately unconditional on the current tier, unlike the fullscreen switch's own re-open, which
        /// takes it only when the tier is already below <see cref="QualityLevel.High"/>. High is precisely the
        /// tier this case has to be able to catch.
        /// </para>
        /// </summary>
        internal void ReopenQualityProbe()
        {
            //A pinned tier is the player's decision; the Pi's resolution step (#801) is the one reason to measure anyway
            if (_qualityPinnedByPlayer && !CanLowerResolution) return;

            _qualitySettled = false;
            _qualityWarmupLeft = QUALITY_WARMUP_SECONDS;
            _qualityWindowSeconds = 0f;
            _qualityWindowFrames = 0;
            _qualityPrevWindowFps = 0f;
            _resolutionLowSeconds = 0f;
        }

        /// <summary>
        /// Whether the probe may still lower the resolution (#801): on the Pi, at the build's own choice, not stepped yet
        /// this run, and above the step's height.
        /// </summary>
        private bool CanLowerResolution =>
            IsResolutionAutomatic && !_resolutionStepped && _renderSize.Y > AutoRenderHeight;

        //The step's height on this display: 720, or the rung nearest it on a ladder without one
        private int AutoRenderHeight => RenderResolution.Nearest(_renderLadder, AUTO_RENDER_HEIGHT);

        /// <summary>
        /// The Pi's one automatic step (#801): the 3D to 1280x720, the menus and the HUD staying at the display's size.
        /// Not stored - a measured verdict that was stored would be a ratchet, the quality probe's own argument - so the
        /// next launch measures again, and a Pi that holds the refresh stays native. Taken only after
        /// <see cref="RESOLUTION_SUSTAIN_SECONDS"/> under the floor (#834).
        /// </summary>
        private void LowerResolution(float fps, string where)
        {
            _resolutionLowSeconds = 0f;
            Point from = _renderSize;
            _renderHeight = AutoRenderHeight;
            _resolutionStepped = true;
            ApplyRenderResolution();

            Console.WriteLine($"[resolution] {fps:F0} FPS in the {where} at {from.X}x{from.Y} (floor {_resolutionMinFps:F0}) — lowering the 3D to {_renderSize.X}x{_renderSize.Y}");

            _mainMenuPage.ShowResolutionNotice(_renderSize);
            _settingsPage.Refresh();
        }

        /// <summary>
        /// Tells the player what was changed and where to change it back. Once per run, on the main menu —
        /// which is where they will see it: the verdict lands once the frame rate settles, a few seconds in on
        /// the front end (longer on a machine that ramps slowly), but a level's own verdict lands while they are
        /// playing and the notice waits on the menu for them.
        /// </summary>
        private void ShowQualityNotice(QualityLevel quality, string reason = null) => _mainMenuPage.ShowQualityNotice(quality, reason);

        //Whether this run has said Potato would be smoother (#1060): once a run, however often Low is measured again
        private bool _potatoSuggested;

        /// <summary>
        /// The probe's last word (#1060 on a phone; #1275 on Windows, where a Ryzen 7 2700U's Low read 34 to 53 FPS on every
        /// level and Potato under 6 ms): Low itself missed the floor, and what is below it is the Potato path, a
        /// different renderer that only a start can switch to. Said on the main menu once a run and never stored: the probe's
        /// verdict is never stored (the owner's ruling, "The probe's verdict is never stored" in
        /// <c>docs/game-shell/adaptive-quality.md</c>), and one hot or heavy minute would otherwise put every later start on
        /// Potato. The Quality row takes the player there.
        /// </summary>
        private void SuggestPotato(float fps, string where)
        {
            if (_potatoSuggested) return;
            _potatoSuggested = true;

            Console.WriteLine($"[quality] {fps:F0} FPS in the {where} at Low (floor {_qualityMinFps:F0}) — Potato on the Quality row would be smoother");
            _mainMenuPage.ShowPotatoSuggestion();
        }

        //The heat watch's state (#1060): the status last seen, the time a step taken for heat keeps the next one off, and
        //the time to the next measurement while the device stays warm
        private int _deviceHeatSeen;
        private float _heatStepHoldLeft;
        private float _heatRemeasureLeft;

        //How long after a step for heat the next may come: the step's own effect on the heat takes minutes to show
        private const float HEAT_STEP_HOLD_SECONDS = 90f;

        //How often the frame is measured again while the device stays at moderate: the throttle comes minutes after the
        //status does (#1061: Medium at 1080 rows reached moderate in minute 5 and fell from 53 to 38 FPS in minute 7, and
        //the run of #1060 held 60 to minute 8 and read 46 in minute 9), so one measurement at the change is not enough
        private const float HEAT_REMEASURE_SECONDS = 60f;

        /// <summary>
        /// Auto quality on a device that says how hot it is (#1060; only a phone does, <see cref="DeviceHeat"/>). The
        /// frame rate falls only after the heat has built (#1061: Medium at 1080 rows held 53 FPS for five minutes, then
        /// 38), so the heat is read as well as the frame. At moderate the probe is opened again, so a throttled frame is
        /// measured rather than trusted to an old verdict; at severe the tier steps down without waiting for it, one step
        /// at a time, no lower than Low. Only while Auto quality is the player's choice, and never on the Potato path.
        /// </summary>
        private void WatchDeviceHeat(float elapsed, string where)
        {
            if (_qualityPinnedByPlayer || PotatoPath || _benchmarking) return;

            if (_heatStepHoldLeft > 0f) _heatStepHoldLeft -= elapsed;

            int heat = DeviceHeat.Status;
            int seen = _deviceHeatSeen;
            _deviceHeatSeen = heat;
            if (heat < DeviceHeat.MODERATE) return;

            _heatRemeasureLeft -= elapsed;
            if (seen < DeviceHeat.MODERATE || (_heatRemeasureLeft <= 0f && _qualitySettled))
            {
                if (seen < DeviceHeat.MODERATE) Console.WriteLine($"[quality] thermal status {heat} in the {where} at {_quality}: measuring the frame again, then once a minute while it lasts");
                ReopenQualityProbe();
                _heatRemeasureLeft = HEAT_REMEASURE_SECONDS;
            }

            if (heat < DeviceHeat.SEVERE || _heatStepHoldLeft > 0f || _quality is QualityLevel.Low or QualityLevel.Potato) return;

            QualityLevel lowered = _quality == QualityLevel.Ultra ? QualityLevel.High : (QualityLevel)((int)_quality - 1);
            Console.WriteLine($"[quality] thermal status {heat} in the {where} at {_quality} — lowering to {lowered}");
            ApplyQuality(lowered);
            ShowQualityNotice(lowered, "while the device is hot");
            _heatStepHoldLeft = HEAT_STEP_HOLD_SECONDS;

            //As the probe's own step does: a window that straddled the change would judge the new tier by the old one's frames
            _qualityWarmupLeft = QUALITY_WARMUP_SECONDS;
            _qualityWindowSeconds = 0f;
            _qualityWindowFrames = 0;
            _qualityPrevWindowFps = 0f;
        }

        /// <summary>
        /// Steps the quality tier, which is the setting the player sees. Wraps Low → Medium → High → Ultra → Potato → Low
        /// (<see cref="QualityLevels.NextOnRow"/>) — and this row is the only thing in the game that reaches Ultra (#484),
        /// which is the owner's ruling: the rung above the authored look costs half a gigabyte of card memory, and that is
        /// the player's to spend. Potato joined it on the owner's verdict of 2026-10-07 (#808): picked here it is stored and
        /// drawn through the Raspberry Pi's renderer from the next start, and the desktop path applies its preset meanwhile.
        /// A tier picked here is the tier's own look, so the scenery comes back on with it.
        /// </summary>
        internal void CycleQuality() => ChooseQuality(0);

        /// <summary>
        /// The Quality row's − and + (#1151): a tier less or more in what it draws (<see cref="QualityLevels.StepOnLadder"/>),
        /// held at Potato and at the top, and otherwise exactly what the row's own press does with the tier it lands on.
        /// </summary>
        internal void StepQuality(int direction) => ChooseQuality(direction);

        internal bool CanStepQuality(int direction) =>
            !IsQualityLocked && QualityOnRow.StepOnLadder(direction) != QualityOnRow;

        //The tier the row stands on: on a Potato run the player chose, the one stored for the next start
        private QualityLevel QualityOnRow => PotatoPath ? _settings.Quality ?? QualityLevel.Potato : _quality;

        /// <param name="direction">0 for the row's own press, the next tier on the row (wrapping); −1 or +1 for its − and +.</param>
        private void ChooseQuality(int direction)
        {
            //The row reads the locked tier and does nothing (#788): GamePi's Potato is not the player's to step
            if (IsQualityLocked) return;

            QualityLevel next = direction == 0 ? QualityOnRow.NextOnRow() : QualityOnRow.StepOnLadder(direction);

            //A Potato run the player chose (#808) cannot change its renderer while it runs: the next tier is stored for the
            //next start, and the row says "(restart)" until then
            if (PotatoPath)
            {
                _settings.Quality = next;
                _settings.Scenery = null;
                _settings.AdaptiveQuality = false;
                SaveSettings();
                _settingsPage.Refresh();
                return;
            }

            _settings.Scenery = null;
            ApplyQuality(next);

            //The player has now said what they want, so the adaptive path stops second-guessing them — and the
            //notice about what it did has been answered and goes away. Marked as pinned, so a later fullscreen
            //switch does not re-open the probe and walk the tier back off their choice.
            _qualityPinnedByPlayer = true;
            _qualitySettled = true;

            //And it outlives the run (#354). The probe's own verdict is deliberately never stored, because the
            //probe can only step a tier DOWN, so a remembered verdict would be a ratchet that one unlucky
            //measurement — a build running in the background, a thermal dip — closed for good. The only other
            //click that writes a tier is Auto quality turned off, and that is the player's answer too (see
            //GameSettings.Quality).
            _settings.Quality = _quality;

            //Picking a tier IS turning the probe off, and has been for as long as the pin above has existed —
            //but nothing on screen said so. The file now says it in words, and the Auto quality row reads Off
            //the moment the click lands (#390).
            _settings.AdaptiveQuality = false;
            SaveSettings();

            _mainMenuPage.ClearQualityNotice();

            //ApplyQuality has refreshed the page already, but before the pin above, which would leave Auto
            //quality reading On under a tier that had just switched it off
            _settingsPage.Refresh();
        }

        /// <summary>
        /// The Auto quality row (#390): whether the game may lower the tier by itself. It lets a player who would
        /// rather keep a tier — High included — at whatever frame rate it costs say so from the very first run,
        /// rather than only by cycling the Quality row and happening to know that doing so switches the probe off.
        /// <para>
        /// <b>Off</b> pins the tier the Quality row shows and stores it with the switch, so the next launch comes
        /// up the way the page looked when the player decided.
        /// </para>
        /// <para>
        /// <b>On</b> hands the tier back to the probe the way a fresh install has it: the stored tier is cleared,
        /// so the next launch starts at High and measures, and this run re-opens one probe window on the spot
        /// instead of waiting for a restart. That window starts from the tier in force — the probe only ever steps
        /// down, so a machine that holds it keeps it.
        /// </para>
        /// </summary>
        internal void ToggleAdaptiveQuality()
        {
            //Nothing to hand to the probe on a locked build (#788), and nothing to store: the lock is not a choice. Nor on a
            //Potato run the player chose (#808): the probe steps the desktop's tiers, which this renderer does not draw, and
            //the way back is the Quality row
            if (IsQualityLocked || PotatoPath) return;

            if (_qualityPinnedByPlayer)
            {
                //The probe's ceiling is High — it starts there and only steps down — so handing it an Ultra tier
                //would leave this run above anything Auto quality can choose while the next launch starts at
                //High. Brought down to High on the spot instead (#484), so the row means the same thing now as
                //after a restart. Before the pin is released, so ApplyQuality's page refresh is not the last word. And Potato
                //waiting for a restart (#808, the review): the stored choice goes with the pin, so the next start is High
                //and so is this run - left at Potato's preset, the row read a plain "Potato" over the desktop renderer.
                if (_quality is QualityLevel.Ultra or QualityLevel.Potato || (_quality == QualityLevel.High && PhoneTiers.StartingTier != QualityLevel.High))
                    ApplyQuality(PhoneTiers.StartingTier);

                _qualityPinnedByPlayer = false;
                ReopenQualityProbe();

                _settings.AdaptiveQuality = true;
                _settings.Quality = null;
            }
            else
            {
                _qualityPinnedByPlayer = true;
                _qualitySettled = true;

                _settings.AdaptiveQuality = false;
                _settings.Quality = _quality;
            }

            SaveSettings();

            //Either way the notice has been answered: the player is on the page it pointed them at
            _mainMenuPage.ClearQualityNotice();
            _settingsPage.Refresh();
        }

        /// <summary>
        /// Whether the gun's and the drain's emitters' metal is drawn worn by use (#1199): the tier's
        /// <see cref="QualityPreset.MetalWear"/> (High and Ultra) where the device may draw it
        /// (<see cref="GraphicsSupport.MetalWear"/>: not a phone). The one answer the rig is seeded with in LoadContent,
        /// the emitters are given when the session hands them in, and <see cref="ApplyQuality"/> states again.
        /// </summary>
        internal bool MetalWorn => QualityPreset.Presets[(int)_quality].MetalWear && GraphicsSupport.MetalWear;

        /// <summary>
        /// The one place the tier changes — <see cref="SetScene"/>'s rule applied to quality: everything a tier
        /// touches is written here and nowhere else, so the adaptive probe, the settings row and the command line
        /// cannot disagree about what a tier means.
        /// <para>
        /// The city's dials are pushed to the shader on every city draw (the renderer holds the config by
        /// reference), so writing them is enough; only the block radius is baked into the generated buildings and
        /// needs the city rebuilt. The renderer itself is <b>not</b> recreated, so its sky palette survives and no
        /// <see cref="ApplySkyLighting"/> is owed here.
        /// </para>
        /// </summary>
        internal void ApplyQuality(QualityLevel quality)
        {
            _quality = quality;

            QualityPreset preset = QualityPreset.Presets[(int)quality];

            _cityConfig.FacadeGrainStrength = preset.FacadeGrainStrength;
            _cityConfig.WindowFrameWidth = preset.WindowFrameWidth;

            //Rebuilt only when the count actually changes: the generator walks a block grid and the instance
            //array is re-uploaded, which is a frame's hitch and not something a tier step should pay for twice.
            //Null until BuildScene has run, which is the case when the command line pins a tier at startup.
            if (_city != null && _cityConfig.RadiusBlocks != preset.CityRadiusBlocks)
            {
                _cityConfig.RadiusBlocks = preset.CityRadiusBlocks;
                _city = new City(_cityConfig, _cityIsNeon, ArenaIsland.RADIUS);

                //The roofs follow the buildings: a piece's placement is a function of its own tower, so the
                //towers the two cities share keep exactly the equipment they had
                _rooftops?.Rebuild(_city, _cityConfig);
                _streets?.Rebuild(_city);
                RebuildCityReflection();
            }
            else _cityConfig.RadiusBlocks = preset.CityRadiusBlocks;

            //The windows mirroring the towers round them (#1065): High and Ultra, the technique picked per draw. The map is
            //built the first time a tier wants it and dropped when one does not, 12 MB the lower tiers would never read
            if (_cityRenderer != null)
            {
                _cityRenderer.CityReflectionStrength = preset.CityReflections ? 1f : 0f;
                if ((_cityReflection != null) != (preset.CityReflections && GraphicsSupport.CityReflections)) RebuildCityReflection();
            }

            //The forest floor's two expensive extras: the authored look at High, and given up below it. The
            //first thing in this project a tier changes INSIDE a scene shader rather than around it — until
            //now the tier reached the frame only through supersampling and the city's two per-pixel dials, and
            //the one per-scene switch the docs mention (QualityPreset.CloudSlices) belonged to a cloud
            //experiment that was rejected and never existed in the code. See SceneRenderer.SceneDetail for
            //the measurement, and why it is one switch over both extras rather than a dial per feature.
            //Null until BuildScene has run, exactly like the city above.
            //⚠ LOW ALONE since #298, and it used to be everything below High. That was the hole: with the
            //extras already gone at Medium there was nothing left between the two lower rungs but the city's
            //two dials, worth nothing at all in thirteen of the sixteen scenes. Spent here instead, Medium
            //keeps every scene's authored look and Low is where the detail goes — which is also the shape the
            //owner asked for, a tier that drops effects.
            //Potato gives it up too (#788), being below Low: QualityLevels.DropsSceneDetail is the one copy of that rule.
            if (_sceneRenderer != null) _sceneRenderer.SceneDetail = quality.DropsSceneDetail() ? 0f : 1f;

            //And the sun shadow map's size (#484): a factor and a cap over every scene's ShadowConfig.MapSize —
            //8192 at Ultra, 4096 at High, 2048 below it — rebuilt on the next shadowed frame when it changes. The
            //one entry the tier owns that costs memory rather than time (268 MB at Ultra, 67 at High, 16.8
            //below), which is why the Ultra rung is the player's alone. See QualityPreset.ShadowMapScale/Cap.
            if (_sceneRenderer != null)
            {
                _sceneRenderer.ShadowMapSizeScale = preset.ShadowMapScale;
                _sceneRenderer.ShadowMapSizeCap = preset.ShadowMapCap;

                //And the finer meshes (#758, #733, #781): High and Ultra draw the acacias' grown fork, the spruces' boughs and
                //the finer range, Low and Medium the tubes, the lathes and the coarser range. Read per draw, so nothing is
                //rebuilt (the range's finer grid is built on its first draw and kept). See QualityPreset.FineMeshes
                _sceneRenderer.FineMeshes = preset.FineMeshes;

                //And Ultra's farther reach (#1208): the aurora stand's spruces out to 300 where High stops at 200, the savanna's
                //treeline masses as shrubs out to 600 where High stops at 240 (#1195); read per draw. See QualityPreset.FarDetail
                _sceneRenderer.FarDetail = preset.FarDetail;

                //And the outback's heat shimmer at the skyline (#1135), High and Ultra; read per frame. See QualityPreset.HorizonShimmer
                _sceneRenderer.HorizonShimmer = preset.HorizonShimmer;
            }

            //And the title (#981): every tier draws the PNG logo, Low and Medium its lean copy without the halo
            if (_titleWordmark != null) _titleWordmark.Lean = !preset.FineMeshes;

            //And the gun's and the emitters' metal worn by use (#1199), High and Ultra off a phone; a switch of technique read
            //per draw. Null until LoadContent has made the rig, which states it there. See MetalWorn
            if (_cannonRig != null) _cannonRig.Worn = MetalWorn;
            if (SessionEmitters != null) SessionEmitters.Worn = MetalWorn;

            //And the arena's stone cap, which is the first thing the tier reaches that is NOT a scene — it is
            //in all fifteen of them and under the gun in every frame of every level, and #151 measured it at
            //88 % of the arena's cost on the desktop (44-69 % on the weak machine). Reduced, its height field is
            //two relief octaves instead of four (three sines of seven until #674, which measured 0.336 ms of a
            //10.971 ms frame on the reference desktop). See ArenaIsland.SurfaceDetail. Null until BuildScene
            //has run, exactly like the two above.
            //Low alone since #298, for the reason above. Safe to hand back to Medium, and that was checked
            //rather than assumed: at Medium's own resolution and supersampling this measures 0.16 ms of a
            //23.4 ms frame on the weak machine ("What the arena costs (#151)" in docs/scenes/island-surface-and-cost.md),
            //so returning it costs that rung nothing it can feel.
            if (_island != null) _island.SurfaceDetail = quality.DropsSceneDetail() ? 0f : 1f;

            //The samples the scene target carries below High (#298) — the first entry that reaches every scene
            //without touching a pixel count, which is the one thing a tier may never do (see QualityLevel).
            //BEFORE the factor below, because both size or rebuild the same target and the last writer wins:
            //SetSupersampleFactor ends by asking the pipeline for a target, so the sample count has to be
            //standing by then or the rebuild happens twice on every tier step.
            //No scene target on the Potato path (#789), so nothing to sample: the back buffer's own count is the device's
            if (_pipeline != null) _pipeline.MsaaSamples = preset.MsaaSamples;

            //The tier owns supersampling unless the command line pinned it, which is the one case the tier must
            //not write over — see _supersampleOverride. A tier step still changes everything else it owns, so a
            //pinned factor does not freeze the rest of the ladder.
            SetSupersampleFactor(_supersampleOverride ?? preset.SupersampleFactor);
        }

        /// <summary>
        /// The one place the factor changes: the scene target's size is derived from it, and the tonemap has to
        /// be told how many samples its box filter is averaging.
        /// </summary>
        private void SetSupersampleFactor(int factor)
        {
            _supersampleFactor = Math.Clamp(factor, 1, PhoneTiers.MaxSupersample);

            //The pipeline's setter writes the tonemap uniform and recreates the scene target in one move —
            //the factor is the target's size, so changing it is exactly what makes the recreate happen
            //No scene target on the Potato path (#789), and its tier's factor is 1
            if (_pipeline != null) _pipeline.SupersampleFactor = _supersampleFactor;

            //The space scene sizes its stars in OUTPUT pixels rather than in texels, so it has to be told the
            //factor too — sized in texels a star would come out four times dimmer on High than on Medium.
            //Guarded only as insurance against a future caller: every path that reaches here today
            //(LoadContent's ApplyQuality, the settings row, the adaptive step) runs after the renderer is
            //constructed. Unlike the settings page below, this is not a live case.
            if (_sceneRenderer != null) _sceneRenderer.SupersampleFactor = _supersampleFactor;

            //And the balls, for the dissolve's dither: its cell is authored in DISPLAY pixels and the shader can
            //only measure the target it draws into, so a cell that is not scaled by the factor is averaged
            //straight back into a smooth fade by the tonemap's box filter — which is the whole effect gone at
            //exactly the quality tier that turns supersampling up. Guarded like the renderer above, and for the
            //same reason: every path that reaches here today runs after the set is constructed.
            if (_balls != null) _balls.SupersampleFactor = _supersampleFactor;

            //Null-conditional because the tier is applied during LoadContent, before the menu pages exist — a
            //command-line quality= reaches here well before there is a settings row to write the value onto.
            _settingsPage?.Refresh();
        }
    }
}
