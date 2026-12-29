using Prazsky.Core.Render;
using System;

namespace BS3D
{
    /// <summary>
    /// How much of the frame's detail the machine is being asked to pay for. One bundled dial rather than the
    /// single antialiasing setting it replaces (#63), because supersampling was never a performance dial: it is
    /// tied to a look decision (it is what keeps the balls' procedural relief sharp), and it was the only thing
    /// that reached the rest of the frame at all.
    /// </summary>
    /// <remarks>
    /// <b>Ultra is last, and only a player picks it</b> (#484, the owner's ruling of 2026-09-25: "someone with a
    /// faster card than a 6900 XT may play this"). It sits above the look the game is authored at, so the
    /// adaptive probe — which starts at High and only ever steps down — can never reach it, and turning Auto
    /// quality back on over it hands the tier back at High. Appended rather than inserted so the numeric
    /// values of the three older tiers do not move; <c>Settings.json</c> stores the name anyway.
    /// <para>
    /// <b>Potato is last in the list and BELOW Low in what it draws</b> (#788, the owner's decision of 2026-10-05,
    /// #785): the tier of the Raspberry Pi build, GamePi, where it is the only tier and cannot be changed
    /// (<c>Platform/QualityLock</c>). Appended for Ultra's reason, so the numbers of the four do not move — which
    /// means the enum's order is NOT the ladder's order: nothing may compare tiers by number or step one by
    /// arithmetic past Low. On Windows the Quality row reaches it after Ultra (#808, <see cref="QualityLevels.NextOnRow"/>)
    /// and the probe stops at Low, saying once that Potato would be smoother when Low misses (#1275). <c>quality=potato</c> applies its preset there and nothing more: what Potato DRAWS
    /// (its own shader set and forward path, #789) is a renderer chosen when the process starts, from the
    /// <c>potato</c> argument or from a Potato the row stored (#808, <c>Platform/QualityLock</c>), never mid-run.
    /// </para>
    /// </remarks>
    public enum QualityLevel
    {
        Low,
        Medium,
        High,
        Ultra,
        Potato,
    }

    /// <summary>What a tier means beyond its row of <see cref="QualityPreset.Presets"/>.</summary>
    internal static class QualityLevels
    {
        /// <summary>
        /// Whether the tier gives up the scene detail <c>BS3DGame.ApplyQuality</c> owns outside the preset
        /// table: the reduced scene programs (<c>SceneRenderer.SceneDetail</c>) and the stone cap's coarse relief
        /// (<c>ArenaIsland.SurfaceDetail</c>). Low alone since #298, and Potato below it (#788). One question
        /// asked in one place, because it was four copies of <c>== QualityLevel.Low</c> and a fifth tier would
        /// have had to find all of them.
        /// </summary>
        internal static bool DropsSceneDetail(this QualityLevel quality) =>
            quality is QualityLevel.Low or QualityLevel.Potato;

        /// <summary>
        /// The Quality row's next tier on the Windows build: Low, Medium, High, Ultra, Potato, and round again (#808, the
        /// owner's verdict of 2026-10-07: Potato is to be chosen in the menu too). The enum's order is not the ladder's
        /// (Potato was appended), so the row steps by name and never by number. A phone's row has no Ultra (#1060, PhoneTiers).
        /// </summary>
        internal static QualityLevel NextOnRow(this QualityLevel quality) => quality switch
        {
            QualityLevel.Low => QualityLevel.Medium,
            QualityLevel.Medium => QualityLevel.High,
            QualityLevel.High => PhoneTiers.OffersUltra ? QualityLevel.Ultra : QualityLevel.Potato,
            QualityLevel.Ultra => QualityLevel.Potato,
            _ => QualityLevel.Low,
        };

        /// <summary>
        /// The tier one step less or more in what it draws (#1151, the Quality row's − and + on a touch screen): Potato, Low,
        /// Medium, High, then Ultra where the build offers it, held at both ends. Not the row's own walk, which comes to
        /// Potato after Ultra, so a + never lands on the lightest tier.
        /// </summary>
        internal static QualityLevel StepOnLadder(this QualityLevel quality, int direction)
        {
            int top = PhoneTiers.OffersUltra ? LADDER.Length - 1 : LADDER.Length - 2;
            int at = Math.Min(Array.IndexOf(LADDER, quality), top);

            return LADDER[Math.Clamp(at + Math.Sign(direction), 0, top)];
        }

        /// <summary>
        /// The tier's place on the ladder, Potato 0 to Ultra 4: what to compare two tiers by, since the enum's numbers put
        /// Potato above Ultra (#1275: a benchmark's "Low, then Potato" read as a step up by number).
        /// </summary>
        internal static int Rank(this QualityLevel quality) => Array.IndexOf(LADDER, quality);

        //What each tier draws, least first: the order StepOnLadder walks (the enum's is not it, Potato was appended)
        private static readonly QualityLevel[] LADDER =
            { QualityLevel.Potato, QualityLevel.Low, QualityLevel.Medium, QualityLevel.High, QualityLevel.Ultra };
    }

    /// <summary>
    /// What one tier turns down, and the measured reason for each entry.
    /// <para>
    /// <b>⚠ A TIER CHANGES WHAT IS DRAWN AND NEVER WHAT IS PLAYED</b> (the owner, 2026-12-24, #1427: "the graphics quality
    /// must never affect the gameplay"). The simulation, the rules, the aim, the timers and the score must be the same on
    /// every tier and on both render paths, so that two players on one board have played the same level. So nothing the simulation
    /// or a rule reads may be a field here, whatever it would save: a load on the processor that not every machine can carry
    /// is a load no session has. <c>TierNeverPlaysTests</c> holds the one that was here, a wind on the hanging cluster.
    /// </para>
    /// <para>
    /// One reading by the simulation is allowed, because it is not play: the scenery's outline round the island
    /// (<c>SceneColliders</c>) follows what the tier draws, so that a ball which has left the island lands on what is seen
    /// (#1344), and <see cref="FineMeshes"/> picks which of the forest's trees stand in it, as the line under Medium does its snags (#1439). A shot out there is already a miss
    /// and never attaches (<c>IslandArea</c>, #1441), so the outline decides where a lost ball comes to rest and nothing else.
    /// </para>
    /// <para>
    /// <b>⚠ ONE THING A TIER MAY NEVER TURN DOWN: THE RESOLUTION.</b> The scene is always drawn at the
    /// display's native size, and a tier lowers <i>what is drawn</i> — a specular highlight may go, a relief
    /// octave may go, a scene's own extras may go — never how many pixels it is drawn into. That is the
    /// owner's standing ruling (#298, 2026-08-28) and it was given with the measurement in hand and against
    /// it: rendering at 0.85× of native is the cheapest lever this frame has (0.59–1.05 ms across four scenes
    /// on the reference desktop) and the only one that moves the cavern at all, and it is refused anyway,
    /// because the magnified picture looks ugly and no frame rate buys that back.
    /// <see cref="Prazsky.Core.Render.PostProcessPipeline.RenderScale"/> exists as a measuring instrument and
    /// must stay one. <b>Note the direction</b>: supersampling ABOVE native is a legitimate entry and
    /// <see cref="QualityLevel.High"/> carries one — it is only below 1× that is shut.
    /// </para>
    /// <para>
    /// <b>What the ruling does not cover since 2026-10-05 (#801) is the PLAYER.</b> The owner asked for a Resolution row
    /// in every build: the 3D drawn at a height the player picks, every rung at the display's own aspect, the menus and
    /// the HUD staying native (<c>BS3DGame.ApplyRenderResolution</c>,
    /// <see cref="Prazsky.Core.Render.PostProcessPipeline.RenderSize"/>). A tier still never lowers it, and neither does
    /// the desktop's probe. <b>The one automatic step is the Raspberry Pi's</b>: there the tier is locked at
    /// <see cref="QualityLevel.Potato"/>, so the probe's only lever is that row's Auto, which drops the 3D once to
    /// 1280×720 when the refresh is not held. Potato's own row below draws at native, as every tier does.
    /// </para>
    /// <para>
    /// Every figure below was measured on this
    /// project's weakest development machine — a Ryzen 7 5700U with integrated Radeon graphics, windowed
    /// 1600×900, vsync off, on the front end (#64) — and the numbers quoted are the <b>neon city</b>, which is
    /// the most expensive of the scenes and therefore the one a tier has to be chosen against. The two
    /// city scenes sat at 77 and 103 ms when the tiers were chosen, and since the front-to-back sort (see
    /// "Drawing the city near to far" in docs/rendering.md) sit at 23.0 and 27.5 — still the two dearest
    /// scenes, and still under the probe's floor at <c>High</c> on this machine, so the tier stays. Of the ten
    /// non-city scenes, the <b>five</b> that existed when this was measured — sea, savanna, desert, mountains,
    /// meadow — all sat between 15 and 19 ms a frame at <c>High</c> and never needed a tier; forest, space,
    /// dream, cavern and the Moon arrived later and have not been through the same measurement, so nothing here
    /// claims a figure for them (the Moon's own measured cost is in "The Moon (Game)" in docs/scenes.md).
    /// </para>
    /// <para>
    /// <b>The order of magnitude is the scene, not the tier</b>: the neon city against the sea was a spread of
    /// 6.8× on identical settings when the tiers were chosen, and is 1.9× since the sort. That is why the
    /// adaptive probe measures rather than assuming, and why it steps this tier rather than supersampling alone.
    /// </para>
    /// </summary>
    internal readonly struct QualityPreset
    {
        /// <summary>
        /// Supersampling, and by far the biggest single lever: it is the whole frame's shaded pixel count. On the
        /// neon city 2× → 1× is 27.5 ms → 10.5 (it was 103 → 33 before the city's draw order was fixed). At 1×
        /// the scene target falls back to 8× MSAA, so geometry edges stay clean and it is shading detail that is
        /// given up rather than antialiasing as such.
        /// <para>
        /// <b>Two is the look this game is authored for</b>, which is why <c>High</c> carries it and why the
        /// probe exists to take it away rather than the reverse: the balls' procedural relief is *shading*,
        /// which MSAA does not touch, so the extra samples are what keep the fine octaves alive. It is also, on
        /// a weak GPU, by far the most expensive thing in the frame — measured on an integrated Vega 10,
        /// dropping it to 1 nearly tripled the frame rate, while cutting the ball count threefold barely moved
        /// it. Hence <see cref="BS3DGame.TuneQualityToFrameRate"/>. (This paragraph was the doc on a
        /// <c>DEFAULT_SUPERSAMPLE_FACTOR</c> constant in the host that nothing read — the tier has been what
        /// sets the factor for some time. #71 deleted the constant and kept the reasoning here, where the
        /// number it was documenting actually lives.)
        /// </para>
        /// </summary>
        public readonly int SupersampleFactor;

        /// <summary>
        /// The city's plaster grain — three noise octaves per city pixel. Measured at 11.3 ms of the 103 ms
        /// pre-sort neon frame (11%); the front-to-back sort then removed the overdraw that was multiplying
        /// every per-pixel term, and the grain and the moulding <b>together</b> now measure 0.9 ms at 1×
        /// (<c>Low</c> against <c>Medium</c> at the same skyline). Kept in the tier: on machines weaker than
        /// the reference APU the same fraction is real milliseconds. Band-limited to nothing on the skyline
        /// already, so what is lost is the mottling on the near ring of towers and the distant city is
        /// untouched.
        /// </summary>
        public readonly float FacadeGrainStrength;

        /// <summary>
        /// The raised moulding around every window pane, its lit crest and its cast shadow — four profile
        /// evaluations per city pixel. Measured at 9.1 ms of the same pre-sort frame (9%); see
        /// <see cref="FacadeGrainStrength"/> for what the sort did to both. Zeroed, a pane is cut flat into the
        /// wall, which the shader's own comment warns "reads as a hole in it" — so this is the second thing to
        /// give up, not the first. Since #435 it takes the pane's surround with it but not the sill, its shadow,
        /// the reveal or the glazing bars, which draw on every tier (see "The city's windows" in docs/rendering.md).
        /// </summary>
        public readonly float WindowFrameWidth;

        /// <summary>
        /// The city's radius in blocks. It was a tier entry once: before the city was drawn near to far,
        /// <b>overdraw</b> — not per-pixel complexity — was the city's largest cost, and pulling the skyline in
        /// to the measured knee at 10 blocks saved 19.4 ms of hidden facades (12 → 10 alone). The front-to-back
        /// sort removed exactly that cost, and the re-measured sweep on the same machine is flat: 14/12/10/8
        /// blocks → 27.5/28.6/28.3/26.4 ms at <c>High</c>, run-to-run noise and nothing else (it read
        /// 102.9/101.2/83.5/67.3 before). So every tier draws the authored skyline now, and the dial stays only
        /// as the mechanism a future tier would use — <c>ApplyQuality</c> still rebuilds the city when it
        /// changes.
        /// </summary>
        public readonly int CityRadiusBlocks;

        /// <summary>
        /// Multisample samples on the scene target, and the <b>first entry that reaches every scene without
        /// touching a pixel count</b> (#298). It only bites below <c>High</c>: at <c>ssaa</c> 2 the supersample
        /// resolve averages geometry edges itself and the pipeline builds the target with none, so the figure
        /// here is ignored there and stated as the default for honesty rather than effect.
        /// <para>
        /// <b>Measured</b> on the reference desktop, 3840×1600, <c>ssaa</c> 1, a level's worth of balls: 8× →
        /// none is 1.12 ms on the mountain, 0.61 meadow, 0.58 neon city, 0.30 cavern — and 8× → 4× is free
        /// everywhere there (0.04–0.07).
        /// </para>
        /// <para>
        /// <b>⚠ 8× → 4× is NOT free on the machine the rungs exist for (#540)</b>, which is why <c>Medium</c>
        /// carries 4. Measured on the reference APU (Ryzen 7 5700U + integrated Radeon) in the Testbed at
        /// <c>Medium</c>'s other settings, the play camera over <c>Maps/Full.json</c>'s 1000 balls, 1600×900, the
        /// three counts alternated inside one process in settled windows (#1129) and differenced within each
        /// cycle, 83 and 84 cycles: the mountain 8× → 4× −0.31 ms (cheaper in 99 % of them) → 2× −4.73; the neon
        /// city −0.61 → −2.88 ("What the scene and each lever cost" in docs/game-shell/quality-measurements.md).
        /// The desktop's "free" was a wide part with bandwidth to spare, the benchmark skill's "attribution does
        /// not travel" once more. What 4 gives up against 8 is edge gradation a pixel wide.
        /// </para>
        /// <para>
        /// <b><c>Low</c> takes 2 rather than 0, and that is a judgement call worth knowing about.</b> This
        /// game's frame is a thousand SPHERES: their silhouettes are most of the geometry edges in it, and with
        /// no supersampling and no multisampling at all they crawl as the cluster swings — <c>Low</c> is meant
        /// to look plainer, not to shimmer. Two samples keep the silhouettes stable and still collect a little
        /// over half of what dropping them all would (mountain 0.61 of the 1.12). Zero is one constant away if
        /// the owner ever wants the rest of it.
        /// </para>
        /// </summary>
        public readonly int MsaaSamples;

        /// <summary>
        /// The most texels a side the sun shadow map may have on this rung, or 0 for a scene's own
        /// <c>ShadowConfig.MapSize</c> (#484). <c>High</c> takes the authored 4096 (0.063 units a texel over the
        /// 260-unit extent); <c>Medium</c> and <c>Low</c> hold it at the 2048 the map shipped with, which is a
        /// quarter of the memory (16.8 MB against 67, four bytes a texel) and the same sixteen texels a pixel.
        /// <para>
        /// <b>Measured</b> in the Testbed on the reference desktop, the savanna's play vantage at 1920×1080, ssaa
        /// 2, alternating in one process: 2048 2.91 ms, 4096 +0.04, 8192 +0.18 — the receiver's reads cost the
        /// same whatever the map, so a size costs its rasterisation and its cache and neither shows much until 8192. <c>Low</c> skips the map through <c>SceneDetail</c> anyway; its figure is stated for
        /// honesty. A cap rather than a size because a tier only takes away (#298): a scene authored small must not
        /// come out larger on a lower rung. See "Sun shadows" in docs/rendering.md.
        /// </para>
        /// </summary>
        public readonly int ShadowMapCap;

        /// <summary>
        /// What a scene's <c>ShadowConfig.MapSize</c> is multiplied by on this rung before
        /// <see cref="ShadowMapCap"/> applies, and 1 everywhere but <c>Ultra</c> (#484), which doubles the
        /// authored 4096 to <b>8192</b> — 0.032 units a texel over the 260-unit extent, half High's step.
        /// A factor rather than a size so a scene authored small stays proportionally small.
        /// <para>
        /// <b>What it costs is memory first</b>: four bytes a texel is <b>268 MB</b> of card memory against
        /// High's 67, which is why only the player can ask for it and the probe never does. The time is small on
        /// a fast card: +0.03 ms (desert) and +0.17 (savanna) over High at 3840×1600 in the Testbed on the
        /// reference desktop, paired in one process — see "The map" in docs/rendering/sun-shadows.md. The 3 x 3 box stays three texels wide, so the edge gets finer, not softer.
        /// </para>
        /// </summary>
        public readonly int ShadowMapScale;

        /// <summary>
        /// Whether the ceiling's glass bends what is behind it (#541) - a copy of the frame taken mid-scene and a
        /// ray traced through the cut slab per pixel of glass - or is drawn as the plain translucent pane it was.
        /// <para>
        /// <b>Measured</b> on the reference APU (Ryzen 7 5700U + integrated Radeon, on AC), the Game at 1600×900,
        /// <c>nocap</c>, 45 s runs with the first eight readings dropped, the refracting pane against
        /// <c>plainceiling</c> alternated in two cycles, the better of each pair's medians: Heart (the savanna, the
        /// plate across the top of the frame) Low 13.61 → 14.90 ms, Medium 19.10 → 20.67, High 34.03 → 35.29;
        /// Ziggurat (the neon city) 12.95 → 14.29, 15.52 → 17.02, 37.41 → 38.86. <b>About 1.3–1.6 ms on every
        /// rung</b>, and nearly flat across them although High shades four times the pane's pixels — which points at
        /// the copy (the mid-frame resolve of a multisampled target, or the supersampled one's box filter) rather
        /// than at the pane, though the two were not separated by a measurement. Paid only while the plate is in frame (<c>BS3DGame.CeilingInView</c>): over a tall cluster the
        /// play camera frames it out, and then nothing is copied.
        /// </para>
        /// <para>
        /// <b>Every rung but <c>Low</c> carries it</b> (Medium since the owner's word of
        /// 2026-09-25, "ať má lom i medium"). <c>Low</c> is the rung for a machine like that APU, already short of
        /// its budget on the volcano (#540), so a millisecond and a half there is spent where the frame has none, and a
        /// bend is exactly the kind of thing a tier gives up (#298: a tier lowers what is drawn). <c>Medium</c> on the
        /// APU pays the 1.5 ms above; on the reference desktop (RX 6900 XT, 1920×1080, <c>nocap</c>, three alternated
        /// cycles, the eight first readings dropped, after the finer cut) it costs about 0.1 ms: Heart 1.77–1.81 →
        /// 1.85–1.96 ms, Ziggurat 1.53–1.54 → 1.61–1.62.
        /// </para>
        /// </summary>
        public readonly bool CeilingRefraction;

        /// <summary>
        /// Whether this rung can afford the motion blur (#402) — the velocity pass over the gun and whatever balls
        /// are moving, the four passes over the tiles and the reconstruction over the whole frame. The player's
        /// Settings row is the other half (<c>BS3DGame.MotionBlurActive</c> is the two together).
        /// <para>
        /// <b>Measured</b> on the reference desktop at 3840×1600 on Paroxysm, inside ONE process: <c>mbflip=4</c> turns
        /// it off and on every four seconds and the <c>[fps]</c> lines are split by state, because the machine was
        /// shared with other sessions' renders all afternoon and separate runs drifted by a factor of two. With the
        /// barrel sweeping (the velocity pass and the reconstruction both working): <c>Low</c> +0.42 ms, <c>Medium</c>
        /// +1.14 and +3.51 on two passes, <c>High</c> −0.30 and −0.35 (noise). Leaned in and sweeping, where the whole
        /// frame reconstructs: +0.50, +4.11, +1.29. Nothing moving: +0.54, −0.97, +1.05. So about a millisecond on a
        /// wide part, spent where something moves; the Medium figures are the least stable of the set.
        /// </para>
        /// <para>
        /// <b><c>Low</c> gives it up</b> (#298's rule, a tier drops effects): the rung exists for a machine like the
        /// reference APU, where it is short already. <c>Medium</c> keeps it, <c>High</c> and <c>Ultra</c> carry it.
        /// </para>
        /// <para>
        /// <b>On the reference APU</b> (2026-09-29, the Game at 1600×900, <c>quality=medium</c>, <c>mbflip=5</c> — off and on
        /// every five seconds inside one process, six pairs a run, the second after each flip dropped), it costs
        /// <c>Medium</c> <b>+0.68 to +0.78 ms at rest and +0.86 to +0.91 with the barrel sweeping</b> (<c>sweep=</c>), the sign
        /// holding in every pair: Amphora, Balloon, Colossus and Pendulum, frames of 17–25 ms. Not the "several
        /// milliseconds" #540's multisample ratio had suggested; about 4 % of the frame there.
        /// </para>
        /// </summary>
        public readonly bool MotionBlur;

        /// <summary>
        /// Whether the scenes draw their finer meshes (<c>SceneRenderer.FineMeshes</c>): the savanna acacias' wood, the fork
        /// grown as one surface out of a swollen, lobed crotch where Low and Medium keep the seven-sided tubes poking out of
        /// the trunk's cut end (#758), the meadow's old trees grown the same way (#889), the savanna's bushes as thorn shrubs
        /// of stems, twigs and leaf cards where Low and Medium keep the lobed dome (#883), the meadow's free-standing shrubs as
        /// stems and clumps of broad-leaf cards where Low and Medium, and every hedgerow, keep the lobed loaf (#890), the spruces' crowns as separate
        /// boughs with lumps of snow where Low and Medium keep the lathe of smooth skirts (#733), the daytime forest's wood twice as thick
        /// with young spruces, an understorey of young broadleaves and hazels (#1221), its broadleaves in leaf, ferns at its feet and a far stand on its hills where Low and Medium keep
        /// the wood they had (#962; its snags and logs stand from Medium, #1439), the mountain range on a
        /// grid twice as fine with crags and the rock shaded in three dimensions (#781), and the cavern's hall in 176 cells
        /// along a cube face's edge with every stalactite where Low and Medium use 104 and leave the short ones out (#958), the Moon's
        /// and the volcano's rocks as fractured blocks and worn boulders with a stone surface where Low and Medium keep twenty flat
        /// facets and the lathes (#777), the outback's near formations on a polar disc of 160 by 80 where Low and Medium lay
        /// the far ones' 96 by 40 (#967), the savanna's scrub and treeline masses near the lens as shrubs of stems and broad-leaf
        /// cards where Low and Medium keep the domes everywhere (#1195), the meadow's grass standing in blades and its bumblebees and
        /// butterflies near the lens as detailed meshes where Medium keeps the simple models and Low has none (#1421).
        /// The same lever draws more than meshes, among them: the cloud heaps over the deck wherever the sky stands as heaps (#989,
        /// <c>BS3DGame.CloudVolumesShown</c>), the savanna's fires as volumes (#886), the volcano's authored flank program on its
        /// full grid where Medium draws <c>VolcanoMedium</c> (#1037) and the outback's crust (#776); what each tier
        /// draws in each scene is in docs/game-shell/tier-inventory.md. Mars's ground read from its baked maps (#1100) is not
        /// this lever's: every tier that draws the full ground reads them, Medium included (<c>MarsBackdrop.BakeWanted</c>).
        /// <b>High and Ultra only</b>: the owner asked for the detail there ("on High / Ultra this
        /// transition should have more detail"; of the spruces, "they could pass for Low, maybe Medium, but not High or
        /// Ultra"; of the range, "how they look now could be the look of low/medium, but on high/ultra they must have more
        /// detail"), and Medium is the weak machine's rung. What it costs is in "The fork, grown for High and Ultra (#758)",
        /// "The bush (#883)" and "The scrub and the treeline near the lens (#1195)" in docs/scenes/savanna-trees.md, "Two woods (#889)" and "The shrubs (#890)" in docs/scenes/meadow.md, "The spruces on
        /// High and Ultra" in docs/scenes/aurora.md, "High and Ultra's range" in docs/scenes/mountains.md, "Built off the frame" in docs/scenes/cavern.md,
        /// "High and Ultra's rocks" in docs/scenes/moon.md and "High and Ultra's wood" in docs/scenes/forest.md; the heaps' in "The clouds
        /// as volumes on High and Ultra (#989)" in docs/rendering/weather.md, and the lever's as a whole in "What the scene and each lever
        /// cost" in docs/game-shell/quality-measurements.md.
        /// </summary>
        public readonly bool FineMeshes;

        /// <summary>
        /// Whether the city's windows mirror the towers round them (#1065): the towers' draw takes <c>InstancedCityReflect</c>
        /// over a map of the city, and a pane within <c>InstancedModelRenderer.CityReflectionReach</c> of the lens shows
        /// the tower across the street where it showed only the sky. <b>High and Ultra only</b>, as the owner asked. It is
        /// near the lens that it reads and that it costs: a view down a street +0.5 to +0.75 ms at 3840x1600 with
        /// supersampling 2, the play camera nothing (no pane is that close). See "Window reflections" in
        /// docs/rendering/city.md.
        /// </summary>
        public readonly bool CityReflections;

        /// <summary>
        /// Whether the outback's skyline shimmers with heat (#1135, <c>SceneRenderer.HorizonShimmer</c>): a ring round the
        /// lens marks the far horizon, a strip of the frame is copied and the ring reads it again at wavering angles, with a
        /// sliver of mirage under the skyline. <b>High and Ultra only.</b> What it costs and why Medium gives it up is in
        /// "The heat shimmer" in docs/scenes/outback.md.
        /// </summary>
        public readonly bool HorizonShimmer;

        /// <summary>
        /// Whether the distance rules reach farther than High's (<c>SceneRenderer.FarDetail</c>, #1208). Four follow it: the aurora
        /// stand's spires are spruces out to <c>StandSpruces.FAR_DETAIL_SWAP_RADIUS</c> (300) where High swaps them within 200,
        /// the savanna's treeline masses are shrubs out to <c>SavannaScatter.TREELINE_FAR_DETAIL_SWAP_RADIUS</c> (600) where
        /// High stops at <c>TREELINE_SWAP_RADIUS</c> (240, #1195), the forest's far stand keeps its near detail out to its
        /// edge where High draws it coarser past 420 (<c>ForestFarStand</c>, #1223), and the trees on the lagoon's far shore are
        /// in their near detail, which High draws in their far one (<c>TropicalFarStand</c>, #1218).
        /// <b>Ultra only</b>: the owner, of the post that compared the tiers, "High has fewer detailed trees than Ultra, and Max
        /// has every tree in detail", where Ultra had drawn High's trees to the tree. What it costs is in "The stand's spruces"
        /// in docs/scenes/aurora.md and "The scrub and the treeline near the lens (#1195)" in docs/scenes/savanna-trees.md.
        /// </summary>
        public readonly bool FarDetail;

        /// <summary>
        /// Whether the gun's metal and the drain's laser emitters are drawn worn by use (#1199, <c>CannonRig.Worn</c>,
        /// <c>LaserEmitters.Worn</c>): scratches, tarnish and grime in the profile's joins, rubbed crests and a patina, the
        /// <c>InstancedWornMetal</c> technique where Low and Medium keep the plain material. <b>High and Ultra only</b>, as
        /// the owner asked ("this will probably be only for High/Ultra"), and never on a phone (<c>GraphicsSupport.MetalWear</c>,
        /// which <c>BS3DGame.MetalWorn</c> applies over this). What it costs is in "The metal's wear on High and Ultra" in
        /// docs/testbed/cannon.md.
        /// </summary>
        public readonly bool MetalWear;

        public QualityPreset(int supersampleFactor, float facadeGrainStrength, float windowFrameWidth, int cityRadiusBlocks,
            int msaaSamples, int shadowMapCap, bool ceilingRefraction, bool motionBlur, int shadowMapScale = 1,
            bool fineMeshes = false, bool cityReflections = false, bool horizonShimmer = false,
            bool farDetail = false, bool metalWear = false)
        {
            MetalWear = metalWear;
            FarDetail = farDetail;
            HorizonShimmer = horizonShimmer;
            CityReflections = cityReflections;
            FineMeshes = fineMeshes;
            ShadowMapScale = shadowMapScale;
            CeilingRefraction = ceilingRefraction;
            MotionBlur = motionBlur;
            SupersampleFactor = supersampleFactor;
            FacadeGrainStrength = facadeGrainStrength;
            WindowFrameWidth = windowFrameWidth;
            CityRadiusBlocks = cityRadiusBlocks;
            MsaaSamples = msaaSamples;
            ShadowMapCap = shadowMapCap;
        }

        /// <summary>
        /// The four tiers, indexed by <see cref="QualityLevel"/>. The two city figures at <c>High</c> and
        /// <c>Medium</c> are <see cref="Prazsky.Core.Render.CitySceneConfig"/>'s own defaults restated, so
        /// those tiers reproduce today's look exactly rather than approximately — which is the same rule every
        /// <c>SceneConfig</c> default follows.
        /// <para>
        /// Measured on the neon city since the city's draw-order fix: <c>High</c> 36.4 FPS, <c>Medium</c> 95.6,
        /// <c>Low</c> 103.7. On the ordinary city: 43.4, 108.0, 119.2. (When the tiers were chosen, before the
        /// sort, the same runs read 9.7/30.5/43.1 and 13.1/38.4/55.4.) On the five terrain scenes <c>Medium</c>
        /// alone already gives 80–124 FPS, so <c>Low</c> is there for the cities and for machines weaker than
        /// this one.
        /// </para>
        /// </summary>
        internal static readonly QualityPreset[] Presets =
        {
            //Low — ~104 FPS on the worst scene since the sort (43 when the tier was chosen). Supersampling and
            //the city's two per-pixel luxuries off. The skyline is the authored 14 again: the reduced radius
            //existed to cut overdraw, and the sort cut it instead (see CityRadiusBlocks).
            //
            //⚠ THIS RUNG USED TO BE THE CITY'S TWO DIALS AND LITERALLY NOTHING ELSE, which is the hole #298
            //was opened on: measured on the machine the ladder exists for, it was worth 0.90-0.93 ms in the
            //two city scenes and NOTHING at all in the other thirteen (mountain +0.02 ms, cavern +0.04,
            //meadow -0.02 — noise, to two decimal places, on 70 s medians). It read as three rungs and was
            //two for most of the game, so a machine that could not hold Medium had nowhere to go — and two of
            //five shipped levels measured were in exactly that position.
            //
            //It is now a real rung, and everything in it reaches EVERY scene:
            //  · 2 multisample samples instead of 8 (this array)
            //  · the scene extras and the stone cap's fine relief, which ApplyQuality now gives up HERE
            //    rather than at Medium — see the note on Medium below for what moved and why
            //  · and the reduced programs the mountain and the cavern grew for it
            //The city's two dials stay, being the only entries that were ever worth anything here.
            new(supersampleFactor: 1, facadeGrainStrength: 0f, windowFrameWidth: 0f, cityRadiusBlocks: 14, msaaSamples: 2, shadowMapCap: 2048, ceilingRefraction: false, motionBlur: false),

            //Medium — 30 FPS on the worst scene. Supersampling is what this STRUCT gives up, and it is the one
            //change that reaches every scene: on the weak machine it is worth 46 to 58 % of the frame
            //(#298), which is the whole ladder.
            //
            //⚠ THIS TABLE IS NOT THE WHOLE TIER, and that is the thing to read before adding anything to it:
            //ApplyQuality also owns SceneRenderer.SceneDetail (the reduced scene programs) and
            //ArenaIsland.SurfaceDetail (the stone cap's coarse relief). Both used to be spent at ANYTHING
            //below High, which is what left nothing between Medium and Low; both are now spent at LOW ALONE,
            //so Medium runs every scene's authored detail and the full stone cap.
            //
            //What that costs Medium is bounded and was checked before it was done, not after (#298):
            //SurfaceDetail measures 0.16 ms of a 23.4 ms frame on the weak machine at this rung's own resolution
            //and supersampling ("What the arena costs (#151)" in docs/scenes/island-surface-and-cost.md), and
            //SceneDetail reached only the forest and the dream, neither of which is among the levels that fail
            //to hold Medium there. So the rung that was already over budget on that hardware did not get
            //dearer where it was hurting.
            //
            //4 samples rather than the pipeline's 8 since #540: on the weak machine the step is 0.31-0.61 ms
            //(see MsaaSamples), where the desktop had priced it at nothing and it had been left at 8 for that.
            new(supersampleFactor: 1, facadeGrainStrength: 0.018f, windowFrameWidth: 0.1f, cityRadiusBlocks: 14, msaaSamples: 4, shadowMapCap: 2048, ceilingRefraction: true, motionBlur: true),

            //High — the look the game was authored at, the finer meshes (#758, #733) and the gun's worn metal (#1199).
            new(supersampleFactor: 2, facadeGrainStrength: 0.018f, windowFrameWidth: 0.1f, cityRadiusBlocks: 14, msaaSamples: PostProcessPipeline.MSAA_SAMPLES, shadowMapCap: 0, ceilingRefraction: true, motionBlur: true, fineMeshes: true, cityReflections: true, horizonShimmer: true, metalWear: true),

            //Ultra (#484) — High, the sun shadow map at twice the scene's authored size (8192), and the farther reach of
            //the distance rules that trade a far thing's detail for frame time (#1208, FarDetail: the aurora stand's spruces
            //out to 300 where High stops at 200, the savanna's treeline masses as shrubs out to 600 where High stops at 240, the
            //forest's far stand and the lagoon's far trees in their near detail).
            //The one rung ABOVE the authored look, so it is the player's alone: the probe
            //starts at High and only steps down. Every other entry is already at the authored maximum
            //on High (full scene detail, full stone cap, full city, the ceiling's refraction), and the one dial
            //that could go further — supersampling 3 — is 2.25x High's shaded pixels at 3840x1600, the whole
            //frame's biggest cost bought for relief detail High already resolves. See ShadowMapScale.
            new(supersampleFactor: 2, facadeGrainStrength: 0.018f, windowFrameWidth: 0.1f, cityRadiusBlocks: 14, msaaSamples: PostProcessPipeline.MSAA_SAMPLES, shadowMapCap: 0, ceilingRefraction: true, motionBlur: true, shadowMapScale: 2, fineMeshes: true, cityReflections: true, horizonShimmer: true, farDetail: true, metalWear: true),
            //Potato (#788): Low without its multisampling. GamePi, a "potato" run and Potato chosen in Settings hold this
            //tier and draw the Potato path (#789), a renderer of its own with no PostProcessPipeline, no SceneRenderer and no
            //shadow map, so most of these dials have nothing to act on there. The row is read whole by "quality=potato"
            //alone, which sets it on the desktop renderer. It is last in this table because it is last in the enum; see
            //QualityLevel for why that is not its place on the ladder.
            new(supersampleFactor: 1, facadeGrainStrength: 0f, windowFrameWidth: 0f, cityRadiusBlocks: 14, msaaSamples: 0, shadowMapCap: 2048, ceilingRefraction: false, motionBlur: false),
        };
    }
}
