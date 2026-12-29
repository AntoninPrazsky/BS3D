using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Testbed.Diagnostics
{
    /// <summary>
    /// Everything the Testbed's command line can say, parsed once. It was fourteen locals in <c>Program.Main</c>
    /// handed to fourteen constructor parameters by name (#73), which is one list of the same thing written
    /// three times — the parse, the argument list and the fields it lands in — and a new switch had to be added
    /// to all three.
    /// <para>
    /// <b>Every string here is a contract, not a convenience.</b> <c>.claude/skills/verify</c>,
    /// <c>.claude/skills/screenshot</c> and its <c>screenshot.ps1</c> drive this executable by these exact
    /// argument spellings, so the surface is documented there as much as here and renaming one silently breaks
    /// a script rather than failing a build. What the parse does with an argument it cannot read is leave the
    /// default standing, deliberately: a mistyped <c>ssaa=x</c> should still open a window to look at.
    /// </para>
    /// </summary>
    public sealed class TestOptions
    {
        /// <summary>Map or level to load right after startup — the one bare argument, taken last.</summary>
        public string StartupMapPath { get; private set; }

        /// <summary>
        /// <c>switchmap=&lt;path&gt;</c>: load this on top of the running map after
        /// <see cref="SwitchMapDriver.DELAY_SECONDS"/>, which is what exercises the re-load path F2 and
        /// drag-and-drop take.
        /// </summary>
        public string SwitchMapPath { get; private set; }

        /// <summary><c>autoshoot</c>: fire at a random spot of the structure once a second and log a line.</summary>
        public bool AutoShoot { get; private set; }

        /// <summary><c>aimcheck</c>: log, per loaded map, whether the clamps let the gun aim at every cell.</summary>
        public bool AimCheck { get; private set; }

        /// <summary>
        /// <c>aimshoot</c>: enter game mode and fire a scan up the field's centre column and at its top corners.
        /// It <b>implies <see cref="AimCheck"/></b> — the sweep is only worth reading against the clamp report.
        /// </summary>
        public bool AimShoot { get; private set; }

        /// <summary><c>nocap</c>: no vsync, so real rendering headroom can be measured.</summary>
        public bool UncappedFps { get; private set; }

        /// <summary>
        /// <c>fpscap=N</c>: vsync off, but never more than N frames a second — the way to measure on a machine
        /// that must not be left rendering flat out. <see cref="UncappedFps"/> on its own lets a cheap scene run
        /// at thousands of frames a second, and that load is what the owner reported crashing his desktop
        /// outright and forcing a restart (docs/agent-notes.md, and #250's own "to the edge of a BSOD"). Under a
        /// cap a frame LIGHTER than the period idles between presents; a frame HEAVIER than it is never delayed
        /// and still reads its true cost. So set the cap under the frame rate being measured — at 150 anything
        /// dearer than 6.7 ms comes out exact — and read the cap itself as "cheaper than this", not as a cost.
        /// <para>
        /// Implies <see cref="UncappedFps"/>: a capped run still has to present immediately, or the vsync wait
        /// quantizes every reading to the refresh over an integer and the cap has nothing left to measure.
        /// </para>
        /// </summary>
        public int FpsCap { get; private set; }

        /// <summary>
        /// <c>logfps</c>: one <c>[fps]</c> line a second to stdout, in the Game's own wording — so
        /// <c>.claude/skills/benchmark</c>'s script drives either executable and their numbers are comparable.
        /// Until this existed the Testbed's only frame-rate line came out of <c>autoshoot</c>, which fires a
        /// ball a second to produce it, and the overlay's counter freezes whenever the overlay is hidden.
        /// </summary>
        public bool LogFrameRate { get; private set; }

        /// <summary>
        /// <c>nopost</c>: zero the film grain and the chromatic aberration, so a screenshot shows what the
        /// scene shaders actually drew. Both sit on top of every pixel after the tonemap — the grain re-rolls
        /// per output pixel every frame, which makes two captures of an unchanged scene differ almost
        /// everywhere, and the aberration splits high-contrast edges towards the frame's periphery. They are
        /// part of the authored image, so judge the <i>final</i> look with them back on.
        /// </summary>
        public bool NoPostEffects { get; private set; }

        /// <summary>
        /// <c>nancheck</c>, <c>nancheck=&lt;frames&gt;</c> or <c>nancheck=plant</c> (#1252): the HDR scene read back and its pixels that are
        /// not a number counted (<see cref="NonFiniteCheck"/>). Null without it.
        /// </summary>
        public NonFiniteCheck NonFiniteCheck { get; private set; }

        /// <summary>
        /// <c>nooverc</c>: stop stepping the overcast lerp, so <see cref="SkyLightRig.Overcast"/> stays 0 and
        /// the ambient is the dome's own — <b>which is what the shipping game always draws</b>. It exists for
        /// the same reason <see cref="NoPostEffects"/> does, one layer further in: an A/B has to be taken
        /// through something that does not move between the two captures.
        /// <para>
        /// <b>The Testbed is the only one of the three executables that steps it</b> (#334). The Game
        /// deliberately never does — that palette is authored for a daylight sky and is brighter than a dusk
        /// dome's own, so lerping towards it would <i>lighten</i> a night city as the weather thickened — and
        /// the map editor has no cloud deck to step it with. So the one program every colour judgement in this
        /// project is framed in (<c>campos</c>/<c>camtarget</c> are the Testbed's) was the only one applying
        /// it, by an amount that drifts with the deck from one run to the next.
        /// </para>
        /// <para>
        /// <b>It takes away the ambient lerp and nothing else.</b> The deck still drifts, still draws and
        /// still takes the sun away per pixel where it covers it — the Game has all of that, and removing it
        /// would make the Testbed <i>less</i> like the game rather than more. Named for the term it pins
        /// rather than "noweather", which would claim more than it does. Scenes that state a rig of their own
        /// (space, the dream, the cavern) override the ambient outright, so this changes nothing there.
        /// </para>
        /// </summary>
        public bool NoOvercast { get; private set; }

        /// <summary>
        /// <c>arena=&lt;list&gt;</c>: which members of the arena are drawn (see <see cref="ArenaMembers"/>),
        /// so #151's isolation — take one member out of the frame and measure again — can be run at all.
        /// Everything, as the game draws it, unless the argument says otherwise.
        /// </summary>
        public ArenaMembers Arena { get; private set; } = ArenaMembers.All;

        /// <summary>
        /// <c>capprobe=&lt;1..6&gt;</c>: draws the stone cap through one of the
        /// cut-down copies of its pixel shader instead of the shipped one, so the cap's own per-pixel cost
        /// can be split up (the members sweep can only turn the whole cap off). 0 = the shipped shader.
        /// See the probe's header in <c>InstancedModel.fx</c> for what each number leaves out.
        /// <para>
        /// It carried "#151 PROBE - TEMPORARY" from the day it was written until #374 answered the question
        /// that had been open since #151 closed: it <b>graduates</b>, as one dial of <see cref="Alternation"/>,
        /// together with <see cref="Arena"/>. Isolating one pass inside a single process is not scaffolding
        /// for one issue — it is what made that issue answerable on a machine whose runs cannot be compared.
        /// </para>
        /// </summary>
        public int CapProbe { get; private set; }

        /// <summary>
        /// <c>mirrorcheck</c>: read the current scene's terrain height back off the GPU at a grid of points,
        /// compare it with the CPU mirror the scatter, the lights and the intro cameras stand things on
        /// (<see cref="TerrainMirror"/>), print one <c>[mirrorcheck]</c> verdict and exit — 0 when the two agree
        /// within <see cref="TerrainMirrorCheck.TOLERANCE"/>, 1 when they do not, 2 when the scene has no mirror (#590).
        /// <para>
        /// It is here because those mirrors are hand-kept copies across a CPU/GPU boundary and nothing else can
        /// see them part: a drift plants a tree in the air or a chapter-intro lens inside a hill, and until this
        /// existed there was "nothing to catch it but the eye". See <see cref="TerrainMirrorCheck"/> for how it reads.
        /// </para>
        /// </summary>
        public bool MirrorCheck { get; private set; }

        /// <summary>
        /// <c>collidercheck</c>: build the current scene's colliders (#1343, #1344), drop rings of balls round the island,
        /// let one go over each of the nearest boxes and cylinders, fire shots from the rim all round and, six simulated
        /// seconds on, print where each lot lies and one <c>[collidercheck]</c> verdict; exit code 0 pass, 1 fail, 2 no
        /// collider in this scene. The run goes on, so <c>shot=</c> photographs the balls where they lie. See
        /// <see cref="ColliderCheck"/>.
        /// </summary>
        public bool ColliderCheck { get; private set; }

        /// <summary>
        /// <c>alt=&lt;pins&gt;;&lt;pins&gt;;…</c>: cycles the listed variants, one per <c>[fps]</c> window, so a
        /// sweep's variants are measured <b>inside one process under one clock</b> rather than as separate runs.
        /// <b>Each variant is a little command line</b> — a comma-separated list of the same
        /// <c>&lt;dial&gt;=&lt;value&gt;</c> pins this parser already takes, so there is no second vocabulary to
        /// learn or to keep in step (#374):
        /// <code>
        /// alt=scene=meadow;scene=savanna;scene=forest
        /// alt=ssaa=1;ssaa=2;ssaa=4
        /// alt=arena=all,capprobe=0;arena=all,capprobe=6
        /// alt=all;all,-cap;none                            (the old arena-only spelling, still read)
        /// </code>
        /// <para>
        /// <b>It exists because the weak machine cannot be measured any other way.</b> The reference desktop
        /// can compare two runs — #151's own cap sweep did, and its paired figures agreed to 0.03 ms. This
        /// project's integrated-Radeon laptop cannot: it shares one 15 W package budget between the CPU and
        /// the iGPU, so its sustained clock moves with whatever else the machine is doing, and two runs of the
        /// <i>same</i> variant came 33.6 and 25.7 ms apart — a spread larger than the thing being measured. And
        /// it is not a scale factor: under contention the variants compress towards each other, so a sweep read
        /// that way says "nothing costs anything", which is a false negative rather than a noisy reading.
        /// </para>
        /// <para>
        /// <b>Which dials may be alternated is a decision about hysteresis, not about plumbing</b> — the
        /// switch has to leave nothing behind, or the window after it is measuring the transition. The Testbed
        /// keeps that list (see its <c>ApplyVariant</c>) and prints what it refused; the spelling of a value is
        /// this file's, since every dial here is one this parser already reads. What every switch does leave
        /// behind, the frames of the variant before still queued for the GPU, the Testbed waits out before the
        /// next window opens (#1129, its <c>MarkVariantSwitch</c>).
        /// </para>
        /// </summary>
        public IReadOnlyList<Variant> Alternation { get; private set; } = Array.Empty<Variant>();

        /// <summary>
        /// One entry of <see cref="Alternation"/>: the pins that make up one window's variant, and the text
        /// they were written as — which is what the <c>[fps]</c> line names the reading with, so a log says
        /// which variant a number belongs to in the caller's own words.
        /// </summary>
        public readonly struct Variant
        {
            public readonly string Spec;
            public readonly IReadOnlyList<Pin> Pins;

            public Variant(string spec, IReadOnlyList<Pin> pins)
            {
                Spec = spec;
                Pins = pins;
            }
        }

        /// <summary>One <c>&lt;dial&gt;=&lt;value&gt;</c> of a variant, unparsed: the Testbed applies it.</summary>
        public readonly record struct Pin(string Dial, string Value);

        /// <summary><c>sky=&lt;n&gt;</c>: the starting dome, pinned over a startup level's own. 0 = unset.</summary>
        public byte SkyNumber { get; private set; }

        /// <summary>
        /// <c>softness=&lt;Hz&gt;[:&lt;damping&gt;]</c> (#690, a prototype): the spring of every socket between two balls,
        /// in place of the builder's 15 Hz critically damped - so a map can be hung as rope or cloth and watched. The glass's
        /// own sockets keep theirs. Null for the builder's own. Damping defaults to 0.3, under-damped, so it swings.
        /// </summary>
        public (float Frequency, float Damping)? Softness { get; private set; }

        /// <summary><c>ssaa=&lt;n&gt;</c>: supersample factor, clamped to 1–4 by the game itself.</summary>
        public int SupersampleFactor { get; private set; } = 2;

        /// <summary>
        /// <c>msaa=&lt;n&gt;</c>: how many multisample samples the scene target carries when supersampling is
        /// OFF (0-8; 8 is the default and what every build has always run). Above <c>ssaa</c> 1 it is
        /// ignored - the supersample resolve already averages geometry edges.
        /// <para>
        /// It is here to be MEASURED (#298), not to be shipped as a setting: both rungs of the quality
        /// ladder below <c>High</c> run at <c>ssaa</c> 1 and therefore carry all eight samples, and on a
        /// weak GPU that is bandwidth nobody has priced. -1 leaves the pipeline's own default.
        /// </para>
        /// </summary>
        public int MsaaSamples { get; private set; } = -1;

        /// <summary>
        /// <c>rscale=&lt;f&gt;</c>: render the scene at this fraction of the back buffer and magnify it back
        /// (0.25-1). Ignored above <c>ssaa</c> 1, the two dials being the same dimension. -1 leaves native.
        /// <para>
        /// The other half of #298, and the only lever that reaches the CAVERN and the DREAM (and the big top since #1096): those
        /// three shade a backdrop the size of the back buffer and scale it up (#155), which is why supersampling barely
        /// moves them - but that path runs only above <c>ssaa</c> 1, so below native they draw into the
        /// smaller target like everything else and the pass shrinks with it.
        /// </para>
        /// <para>
        /// <b>⚠ A MEASURING INSTRUMENT AND NOTHING ELSE.</b> The owner ruled on 2026-08-28, with these
        /// figures in front of him, that the game always renders at the display's native resolution and that
        /// no quality tier may ever lower it — a tier drops effects, not pixels. So this may be swept, and it
        /// must not be shipped (the Game's Resolution row, #801, is the player's choice and a lever of its own,
        /// <c>PostProcessPipeline.RenderSize</c>); see
        /// <see cref="Prazsky.Core.Render.PostProcessPipeline.RenderScale"/> for the ruling in full.
        /// </para>
        /// </summary>
        public float RenderScale { get; private set; } = -1f;

        /// <summary>
        /// <c>detail=&lt;0|1&gt;</c>: the scene shaders' expensive extras - <c>SceneRenderer.SceneDetail</c>.
        /// 1 is the authored look, 0 the reduced program each such scene compiles as a second technique
        /// (forest, dream, and since #298 the cavern and the mountain). -1 leaves the authored look, which is
        /// what the Testbed and the editor want by default: they are where a scene is tuned and looked at.
        /// <para>
        /// Here so a reduced program can be MEASURED and PHOTOGRAPHED without going through the Game's tier,
        /// which cannot pin a camera. The lesson these reductions are chosen against is that the passes are
        /// occupancy-bound - a lone cut buys nothing and only a pair crosses back over the threshold - so a
        /// new one has to be measured rather than assumed.
        /// </para>
        /// </summary>
        public float SceneDetail { get; private set; } = -1f;

        /// <summary>
        /// <c>finemeshes=&lt;0|1&gt;</c>: High and Ultra's finer meshes - <c>SceneRenderer.FineMeshes</c> (#758 the savanna
        /// acacias' grown fork, #889 the meadow trees' grown fork, #883 the savanna's thorn bushes, #890 the meadow's shrubs, #733 the spruces' boughs,
        /// #781 the finer mountain range, #958 the cavern's finer hall, #1195 the savanna's scrub and treeline masses as shrubs near the lens).
        /// On by default, the authored look; 0 draws Low and Medium's tubes, lobed domes,
        /// lathes, range and hall, so the two can be photographed from one pinned camera and, through <c>alt=</c>, measured in one
        /// process. ⚠ It is the Game's whole <c>QualityPreset.FineMeshes</c> lever, not only meshes, so a pair prices everything it
        /// switches at once: the cloud heaps (#989) wherever the sky stands as heaps (<c>weather=clear</c> takes them out of both
        /// windows), the savanna fires' volume (#886), the daytime forest's High wood (#962; not its snags and logs, which are Medium's too, #1439), the volcano's flank program
        /// (<c>Volcano</c> against <c>VolcanoMedium</c>), Mars's baked ground (#1100) and the outback's crust (#776).
        /// "The dials" in docs/testbed/capture-and-measurement.md lists them.
        /// </summary>
        public bool? FineMeshes { get; private set; }

        /// <summary>
        /// <c>wear=&lt;0|1&gt;</c>: the gun's metal worn by use, High and Ultra's (#1199, <c>CannonRig.Worn</c>): scratches,
        /// tarnish and grime in the profile's joins, rubbed crests and a patina on the barrel, the carriage and the wheels'
        /// plates. On by default, the authored look; 0 draws Low and Medium's plain material, so the two can be photographed
        /// from one pinned camera and, through <c>alt=wear=0;wear=1</c>, measured in one process.
        /// </summary>
        public bool? Wear { get; private set; }

        /// <summary>
        /// <c>wearage=&lt;0..1&gt;</c>: how old the gun's worn metal looks (#1253, <c>MetalWear.Age</c>): 0 almost new, 1 heavily
        /// scratched and rusty, 0.5 (the default) the figures of #1244. The Game ages it through the campaign; here it is pinned,
        /// and through <c>alt=wearage=0;wearage=0.5;wearage=1</c> three ages are photographed from one camera.
        /// </summary>
        public float? WearAge { get; private set; }

        /// <summary>
        /// <c>envorder=&lt;auto|first|island&gt;</c>: whether the island's depth is laid into the frame before the
        /// environment (the backdrop or the city, the wood), so that the environment is shaded only where the island
        /// leaves it showing (#1098). <c>auto</c>, the default, asks the scene and the target, as the Game does
        /// (<c>SceneRenderer.EnvironmentFollowsIslandDepth</c>: not in the cavern and the dream, and never into a multisampled target,
        /// which is <c>ssaa=1</c> unless <c>msaa=0</c>). The other two <b>pin</b> it whatever that answers:
        /// <c>first</c> draws the environment first with nothing before it, the frame as it was before #1098, and
        /// <c>island</c> lays the depth in every scene and under multisampling too.
        /// <para>
        /// ⚠ <b>A run that isolates the arena</b> (<see cref="Arena"/> not everything, or <see cref="CapProbe"/>, on the
        /// line or in any <c>alt=</c> variant) <b>reads <c>auto</c> as <c>first</c></b> in every window. The depth is
        /// laid by the members drawn, so <c>arena=all,-cap</c> under the depth would also give back the ground the cap
        /// hides, and the cap would read as a saving. A pinned <c>island</c> is obeyed, for a reader who wants the
        /// member's price in the shipped frame, ground included.
        /// </para>
        /// <para>
        /// A per-scene cost comes from <b>one process a figure</b>, the build before against this one or one pin a
        /// process (<c>alt=</c> carries part of a window into the next, #1129). Alternated in one process with the clock
        /// stood still (<c>alt=envorder=first;envorder=auto</c>), two frames are what show the picture is the same. A pin
        /// draws what it is told: <c>island</c> at <c>ssaa=1</c> is the multisampled frame with the depth laid first,
        /// which is not the same picture to the bit, and is the measurement of what the answer guards.
        /// </para>
        /// </summary>
        public EnvironmentOrder EnvironmentOrder { get; private set; } = EnvironmentOrder.Auto;

        /// <summary>
        /// <c>skyorder=&lt;auto|late|first&gt;</c>: where the frame draws the sky dome and the heaps over it (#1104).
        /// <c>auto</c>, the default, asks the target as the Game does (<c>SkyPass.BehindScene</c>: behind the opaque scene,
        /// except into a multisampled target, which is <c>ssaa=1</c> unless <c>msaa=0</c>). The other two <b>pin</b> it:
        /// <c>late</c> draws them behind the opaque scene, depth-read at the far plane, in the gap between the environment's
        /// two halves (<c>SkyPass</c>), under multisampling too; <c>first</c> over the clear with the depth test off, the
        /// frame as it was before #1104 and as a phone still draws it. An <c>alt=</c> dial too:
        /// <c>alt=skyorder=first;skyorder=late</c> with the clock stood still is how the two are shown to be one picture,
        /// and how what the late order saves is read in one process. Null is <c>auto</c>.
        /// </summary>
        public bool? SkyBehindScene { get; private set; }

        /// <summary>
        /// <c>skyres=&lt;display|full&gt;</c>: whether a supersampled frame shades the sky dome once a display pixel into a
        /// target of its own (<c>display</c>) or at every sample of the scene target (<c>full</c>, the look before #1104); the
        /// heaps are laid over it the same way either way. Left out, the Game's own (<c>SkyPass.DISPLAY_RESOLUTION</c>, and the
        /// sky at every sample in the two cities, <c>SkyPass.DisplayResolutionPays</c>); named, obeyed in every scene. Nothing at
        /// <c>ssaa=1</c>, where the two are one. An <c>alt=</c> dial too: <c>alt=skyres=full;skyres=display</c> is the before and the after of the
        /// look in one process, and what it saves read in one.
        /// </summary>
        public bool? SkyAtDisplayResolution { get; private set; }

        /// <summary>
        /// <c>bdres=&lt;0|1&gt;</c>: whether a supersampled frame shades the backdrops that ask for it at the display's
        /// resolution and scales them up (<c>SceneRenderer.BackdropsAtDisplayResolution</c>: the dream, the cavern and the
        /// big top, #155, #1096). 1, the default, is the shipped frame; 0 draws them into the scene target with its
        /// samples: the big top as it drew before #1096, the dream and the cavern in a frame the game has not drawn
        /// since #155 (the cavern's meshes, #958, never). An <c>alt=</c> dial too, so the two can be photographed either side of one
        /// switch. ⚠ A per-scene cost is read one process a figure, not off an <c>alt=</c> list (#1129).
        /// </summary>
        public bool BackdropsAtDisplayResolution { get; private set; } = true;

        /// <summary>
        /// <c>terraindepth=&lt;0|1&gt;</c>: whether a supersampled frame lays the terrains' depth through their depth twins
        /// before shading them (<c>SceneRenderer.TerrainDepthFirst</c>, #1097). 1, the default, is the shipped frame; 0 draws
        /// each ground once with depth writes on. An <c>alt=</c> dial too: a pair either side of the switch is identical
        /// unless a twin and its ground disagree on a cut's edge on this GPU (#1130).
        /// </summary>
        public bool TerrainDepthFirst { get; private set; } = true;

        /// <summary>
        /// <c>leafdepth=&lt;0|1&gt;</c>: whether a supersampled frame lays the depth of the planting's leaf cards before shading them
        /// (<c>SceneRenderer.LeafDepthFirst</c>, #1299). 1, the default, is the shipped frame; 0 shades every card where it lies. An
        /// <c>alt=</c> dial too: the picture is the same either side of the switch.
        /// </summary>
        public bool LeafDepthFirst { get; private set; } = true;

        /// <summary>
        /// <c>cityreflect=&lt;strength&gt;</c>: the city's windows mirroring the towers round them (#1065), the Game's High and
        /// Ultra look - the towers' draw takes <c>InstancedCityReflect</c> over a map of the city. 1 by default; 0 draws the
        /// plain technique (the Game's Low and Medium), so the two can be photographed from one pinned camera and, through
        /// <c>alt=</c>, measured in one process. Over 1 exaggerates the reflection, to see what it hits.
        /// </summary>
        public float CityReflect { get; private set; } = 1f;
        /// <summary>
        /// <c>shadow=&lt;0..1&gt;</c>: a multiplier over whichever scene's <c>ShadowConfig.Strength</c> is up -
        /// <c>SceneRenderer.ShadowScale</c>. 0 is no map at all (no target, no caster pass, no taps), 1 the
        /// authored look. -1 leaves it alone, which is the default.
        /// <para>
        /// <b>It is here so a shadow map can be swept, and the sweep is the whole reason it exists.</b> Until
        /// it there was no way to measure or photograph a shadow against its own absence inside ONE process:
        /// #469, #470 and #471 each had to build a worktree of <c>main</c> and run two executables, which is
        /// exactly the setup that hands back a capture pair differing in more than the thing under test.
        /// <c>alt=shadow=0;shadow=1</c> gives paired <c>[fps]</c> windows on one camera, one scene seed and
        /// one build. <c>detail=0</c> is not a substitute: it skips the map but switches several scenes to a
        /// reduced program with it, so a pair taken across it measures a mixture.
        /// </para>
        /// </summary>
        public float ShadowScale { get; private set; } = -1f;

        /// <summary>
        /// <c>ballshadow=&lt;0|1&gt;</c>: whether the balls cast into the sun's shadow map (#470's own remaining
        /// half). Null leaves the Testbed's own default (on) alone, on <see cref="ShadowScale"/>'s pattern -
        /// this exists so the cluster's own cost can be isolated in an A/B from the island-and-gun-only shadow
        /// #470's base work already shipped, in one process against a fixed camera and scene seed.
        /// </summary>
        public bool? BallShadowCasting { get; private set; }

        /// <summary>
        /// <c>glassshadow=&lt;0|1&gt;</c>: whether the ceiling's glass shades what stands under it (#553). Null leaves
        /// the Testbed's own default (on) alone, on <see cref="BallShadowCasting"/>'s pattern.
        /// </summary>
        public bool? CeilingShadowCasting { get; private set; }

        /// <summary>
        /// <c>sunheight=&lt;degrees&gt;</c>: the height the dome's sun stands at, over the scene's own (#1340,
        /// <see cref="Prazsky.Core.Render.SkyLightRig.SunElevationPin"/>). Null leaves the scene its own.
        /// </summary>
        public float? SunHeight { get; private set; }

        /// <summary>
        /// <c>sunbearing=&lt;degrees&gt;</c>: the bearing the dome's sun stands on, over the scene's own (#1434,
        /// <see cref="Prazsky.Core.Render.SkyLightRig.SunAzimuthPin"/>): from +Z towards +X, 180 straight ahead of a level's
        /// opening view. Null leaves the scene its own.
        /// </summary>
        public float? SunBearing { get; private set; }

        /// <summary><c>shafts=&lt;0|1&gt;</c>: whether the sun's shafts are drawn where the scene has them
        /// (<c>SceneRenderer.DrawsSunShafts</c>, #1434). 1, the default, is the shipped frame.</summary>
        public bool SunShafts { get; private set; } = true;

        /// <summary><c>exposure=&lt;f&gt;</c>: the renderer's shutter speed. 0 = unset, so the default stands.</summary>
        public float Exposure { get; private set; }

        /// <summary><c>scene=&lt;name&gt;</c>: the starting backdrop, through <c>SceneRenderer.TryParseScene</c>.</summary>
        public string Scene { get; private set; }

        /// <summary>
        /// <c>sceneseed=&lt;n&gt;</c>: pins every scene's procedural arrangement. Without it each launch rolls a
        /// new one, which is the point of the feature - <b>and is exactly why this argument exists</b>: a
        /// capture pair or a measured A/B has to be looking at the same city, the same wood and the same
        /// planting on both halves, and after the roll it would not be. <b>0 is the arrangement everything
        /// before the feature was photographed against.</b>
        /// </summary>
        public int? SceneSeed { get; private set; }

        /// <summary>
        /// <c>clock=&lt;seconds&gt;</c>: starts the clock the SCENE runs on this many seconds late (#903).
        /// The Game's scene clock is the seconds since launch, so a session that has been open for ten minutes
        /// draws every <c>Time</c>-driven shader at 600, and the Testbed's, which starts at 0, never reaches it
        /// in a capture: a term that grows with the clock (the sea's fish once turned tail first from about a
        /// minute in) cannot be seen from a fresh launch. One shifted clock (<c>SceneClock</c> in the Testbed) is
        /// handed to everything that draws the scene - the shaders, the scene lights, the clouds, the balls' pulse,
        /// the grain - so a light and the thing it lights stay in step. <c>shot=</c>, <c>at=</c> and every other
        /// schedule keep running on the run's own wall clock, so a script that drives a run does not move. Testing
        /// only; 0 when absent.
        /// </summary>
        public float ClockOffset { get; private set; }

        /// <summary>
        /// <c>clockstill</c>: the scene's clock stands at <see cref="ClockOffset"/> for the whole run instead of running
        /// from it (#1104), so two frames of one process are one instant of the weather, the water and the lights at an
        /// ordinary session time. ⚠ <c>clock=</c> at a large power of two holds the clock still too (a float there steps by
        /// seconds), but the cloud deck's drift (the wind times the clock) is then millions of units, a float carries it in
        /// steps of a unit or more, and the deck's finest grain turns to blocks: <c>clock=600 clockstill</c> is how the
        /// deck itself is photographed. The shot and input schedules keep the wall clock.
        /// </summary>
        public bool ClockStill { get; private set; }

        /// <summary>
        /// <c>weather=&lt;clear|scattered|mixed|broken|overcast|storm&gt;</c>: the sky over the starting scene,
        /// overriding whatever that scene asks for (#221). Testing only, and it exists for one reason the
        /// scene defaults cannot serve: judging the skies means seeing them over the SAME backdrop under
        /// the SAME dome, and every other route ties the weather to the scene that wanted it.
        /// </summary>
        public string Weather { get; private set; }

        /// <summary>
        /// <c>balls=&lt;name&gt;</c>: what the balls are made of, pinned over a startup level's own (#318).
        /// Null leaves whatever the level says, which for a bare map is the moulded vinyl.
        /// <para>
        /// Spelled through <see cref="BallStyles.TryParse"/>, which is the same call <c>Game/Program.cs</c>
        /// makes for its own <c>balls=</c>, so the two executables cannot drift apart on what a style is
        /// called. It is here because the fixed camera is in THIS executable: the screenshot and benchmark
        /// skills frame their captures with <c>campos</c>/<c>camtarget</c>, and until this argument existed
        /// nine of the ten materials could not be put in front of that camera at all.
        /// </para>
        /// </summary>
        public BallStyle? Balls { get; private set; }

        /// <summary>
        /// <c>colourcue=&lt;none|motif|motif:N&gt;</c> (#737): the colour cue, the figure every colour carries painted
        /// beside its hue. On by default, as in the Game: each style its own figure set (<see cref="ColourCues.BY_STYLE"/>,
        /// spelled <c>motif</c>); <c>none</c> draws no figure, <c>motif:N</c> (or the set's own name) puts set N on
        /// every style. Spelled through <see cref="ColourCues.TryParse"/>, which the Game's argument also takes, and
        /// alternable (<c>alt=colourcue=none;colourcue=motif:2</c>): a switch is a technique and a few uniforms chosen
        /// per draw and leaves nothing behind, so a cost sweep may alternate it beside <c>balls=</c>: alternated, the
        /// cue on and off read what one form a process reads ("Cost" in <c>docs/rendering/ball-styles.md</c>).
        /// </summary>
        public int ColourCue { get; private set; } = ColourCues.DEFAULT;

        /// <summary><c>campos=x,y,z</c>: place the free camera at startup, so a shot can be framed from anywhere.</summary>
        public Vector3? CamPos { get; private set; }

        /// <summary><c>camtarget=x,y,z</c>: aim it. Defaults to the arena at the origin.</summary>
        public Vector3? CamTarget { get; private set; }

        /// <summary>
        /// <c>fov=&lt;degrees&gt;</c>: the free camera's vertical field of view, so a shot can be framed to match
        /// another program's camera rather than only another vantage (#367). Null leaves the Testbed's own 72°.
        /// <para>
        /// It exists because <c>campos</c>/<c>camtarget</c> alone <b>cannot</b> match the map editor: the
        /// editor's camera is 45° and the Testbed's free camera 72°, so the same pose puts a ball at a very
        /// different on-screen size in the two — and a ball's own shader band-limits its pattern by screen
        /// footprint, so its sampled colour follows that size. Matching the pose without matching this
        /// compares two different framings and calls the difference a renderer difference.
        /// </para>
        /// <para>
        /// Free camera only. Game mode has its own <c>GAME_FOV</c>, which is a decision about how a level is
        /// played and not a framing lever; a run that presses F10 leaves this behind and returns to it.
        /// </para>
        /// </summary>
        public float? FreeFovDegrees { get; private set; }

        /// <summary>
        /// <c>width=</c>/<c>height=</c>: the windowed back buffer, so a screenshot can be captured at play
        /// resolution from any machine (#141). The 16:9 default is the narrowest aspect the game targets, so
        /// what is framed in a window is the tightest case and a wider display only adds width.
        /// </summary>
        public int WindowWidth { get; private set; } = 1600;

        /// <inheritdoc cref="WindowWidth"/>
        public int WindowHeight { get; private set; } = 900;

        /// <summary>Not a command-line switch — F11 toggles it, and the program starts windowed.</summary>
        public bool Windowed { get; private set; } = true;

        /// <summary>
        /// <c>at=&lt;t&gt;:&lt;key&gt;</c>: press that key's action at that wall-clock second, from inside the
        /// process (#373). Repeatable, and a comma-separated list in one argument is the same thing:
        /// <c>at=2:F10,2.5:F12 at=8:Escape</c>. See <see cref="InputScript"/> for what the external route
        /// costs and why this is not a convenience.
        /// </summary>
        public List<InputScript.Tap> ScriptTaps { get; } = new();

        /// <summary>
        /// <c>hold=&lt;key&gt;:&lt;from&gt;:&lt;to&gt;</c>: hold one of <see cref="InputScript.HoldableKeys"/>
        /// down across that interval of the same clock — the gun's orbit (A/D) and its advance walk (W/S),
        /// the only input this program reads as held. Two entries over one interval are exactly simultaneous.
        /// </summary>
        public List<InputScript.Hold> ScriptHolds { get; } = new();

        /// <summary>
        /// <c>aim=&lt;t&gt;:&lt;elevation&gt;:&lt;traverse&gt;</c>: put the barrel at that pose, in
        /// <b>degrees</b>, at that wall-clock second (#379). Elevation is above horizontal; traverse is off the
        /// heading to the field's centre, so zero means "pointing at the cluster" wherever the carriage stands.
        /// <para>
        /// It <b>sets</b> the pose rather than synthesising a mouse movement, and that is what makes it
        /// repeatable: the aim is a rate integrated from deltas against a re-centred cursor, so a delta-based
        /// pin would be as unrepeatable as the external rig it replaces. It is <c>campos=</c>'s counterpart for
        /// the gun, and <c>C</c> prints the live pose back in this spelling.
        /// </para>
        /// </summary>
        public List<InputScript.AimSet> ScriptAims { get; } = new();

        /// <summary>
        /// <c>rmb=&lt;from&gt;:&lt;to&gt;</c>: hold precise aim across that interval of the same clock (#379) —
        /// the lens leaning in over the barrel, which is the one thing the repo's own rule says to verify with
        /// the button actually held and which no unattended run could drive until this existed.
        /// </summary>
        public List<InputScript.AdsHold> ScriptAdsHolds { get; } = new();

        /// <summary>
        /// <c>drop=&lt;t&gt;:&lt;x&gt;:&lt;y&gt;:&lt;z&gt;</c>: let go a loose ball there at that second of the same clock (#1361),
        /// comma-separated and repeatable, with three more figures for the speed it leaves with (none: at rest). It is a ball like any the
        /// cluster has let go of, so it lands on the scenery, splashes in the water and is culled as those are: what lets a camera be
        /// aimed at the place a ball will come down, which a shot over the island's edge does not.
        /// </summary>
        public List<(float Time, Vector3 At, Vector3 Velocity)> Drops { get; } = new();

        /// <summary>Whether this run is driven by anything but a person: a script, a shot schedule, or the mirror check.</summary>
        public bool Unattended => ScriptTaps.Count > 0 || ScriptHolds.Count > 0 || ScriptAims.Count > 0
            || ScriptAdsHolds.Count > 0 || Drops.Count > 0 || ShotSeconds != null || ShotFrames != null || MirrorCheck || ColliderCheck;

        /// <summary>
        /// <c>shot=&lt;t1,t2,…&gt;</c>: wall-clock seconds after start, one PNG each, written by the program
        /// itself out of its own back buffer (#371). The Game's spelling and the Game's parse
        /// (<see cref="ScreenshotWriter.ParseSeconds"/>), so one script drives either executable and the two
        /// cannot drift apart on what a schedule is.
        /// <para>
        /// <b>This is the only capture of this program that cannot silently be something else.</b> Every
        /// external route copies a rectangle of the SCREEN, so it returns the lock screen on a locked desktop
        /// and whatever window is in front on an unlocked one — see <see cref="ScreenshotWriter"/> for the
        /// three measurements. Prefer it to <c>screenshot.ps1</c>'s <c>CopyFromScreen</c> for anything that
        /// will be reasoned from.
        /// </para>
        /// </summary>
        public float[] ShotSeconds { get; private set; }

        /// <summary>
        /// <c>shotframe=&lt;n1,n2,…&gt;</c>: the same, triggered on frame indices counted from 1 rather than on
        /// the clock — the Testbed's own addition to the facility (#371), because it is the executable that can
        /// hold everything else still.
        /// <para>
        /// It exists because a schedule in seconds measures the SAMPLER whenever the thing being photographed
        /// moves: eight times asked against a 1.6 Hz pulse at ~21 FPS produced three frames, and two attempts
        /// half a period apart moved 4 % and then 2 %, in opposite directions. With <c>F5</c>'s frozen
        /// simulation and a fixed <c>campos</c>/<c>camtarget</c>, frame <i>n</i> of two runs is the same frame,
        /// which is what an A/B needs and what wall-clock cannot promise.
        /// </para>
        /// </summary>
        public int[] ShotFrames { get; private set; }

        /// <summary>
        /// Reads the switches out of <c>argv</c>. Order does not matter and an unreadable value is ignored;
        /// anything that matches no prefix is taken as the startup map path, so the last bare argument wins.
        /// </summary>
        public static TestOptions Parse(string[] args)
        {
            TestOptions options = new();

            foreach (string arg in args)
            {
                if (string.Equals(arg, "autoshoot", StringComparison.OrdinalIgnoreCase)) options.AutoShoot = true;
                //"aimcheck" logs per map whether the cannon can aim at every cell; "aimshoot" auto-enters
                //game mode and fires up the field's centre column so the aim + shoot path is exercised end to end
                else if (string.Equals(arg, "aimcheck", StringComparison.OrdinalIgnoreCase)) options.AimCheck = true;
                else if (string.Equals(arg, "aimshoot", StringComparison.OrdinalIgnoreCase)) { options.AimShoot = true; options.AimCheck = true; }
                else if (string.Equals(arg, "nocap", StringComparison.OrdinalIgnoreCase)) options.UncappedFps = true;
                //"fpscap=N" is nocap with a ceiling: it presents immediately (so nothing quantizes the
                //reading) but idles out the rest of the period, which keeps a cheap scene from running the
                //card flat out at thousands of frames a second. See TestOptions.FpsCap.
                else if (arg.StartsWith("fpscap=", StringComparison.OrdinalIgnoreCase) && int.TryParse(arg.Substring("fpscap=".Length), out int parsedCap) && parsedCap > 0)
                {
                    options.FpsCap = parsedCap;
                    options.UncappedFps = true;
                }
                //"logfps" is the Game's spelling deliberately, so one benchmark script drives either
                //executable. It also has to be read here rather than ignored: an argument this parse does not
                //recognise falls through to StartupMapPath below, so passing it before now made the Testbed
                //try to load a map called "logfps".
                else if (string.Equals(arg, "logfps", StringComparison.OrdinalIgnoreCase)) options.LogFrameRate = true;
                else if (string.Equals(arg, "nopost", StringComparison.OrdinalIgnoreCase)) options.NoPostEffects = true;
                else if ((string.Equals(arg, "nancheck", StringComparison.OrdinalIgnoreCase) || arg.StartsWith("nancheck=", StringComparison.OrdinalIgnoreCase))
                    && NonFiniteCheck.TryParse(arg.Length > "nancheck=".Length ? arg.Substring("nancheck=".Length) : "", out int nanEvery, out bool nanPlant))
                    options.NonFiniteCheck = new NonFiniteCheck(nanEvery, nanPlant);
                else if (string.Equals(arg, "nooverc", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(arg, "noovercast", StringComparison.OrdinalIgnoreCase)) options.NoOvercast = true;
                else if (arg.StartsWith("arena=", StringComparison.OrdinalIgnoreCase)) options.Arena = ParseArenaMembers(arg.Substring("arena=".Length));
                else if (arg.StartsWith("capprobe=", StringComparison.OrdinalIgnoreCase) && int.TryParse(arg.Substring("capprobe=".Length), out int parsedCapProbe) && parsedCapProbe >= 0 && parsedCapProbe <= 6) options.CapProbe = parsedCapProbe;
                else if (string.Equals(arg, "mirrorcheck", StringComparison.OrdinalIgnoreCase)) options.MirrorCheck = true;
                else if (string.Equals(arg, "collidercheck", StringComparison.OrdinalIgnoreCase)) options.ColliderCheck = true;
                else if (arg.StartsWith("alt=", StringComparison.OrdinalIgnoreCase)) options.Alternation = ParseAlternation(arg.Substring("alt=".Length));
                else if (arg.StartsWith("switchmap=", StringComparison.OrdinalIgnoreCase)) options.SwitchMapPath = arg.Substring("switchmap=".Length);
                else if (arg.StartsWith("sky=", StringComparison.OrdinalIgnoreCase) && byte.TryParse(arg.Substring("sky=".Length), out byte parsedSky)) options.SkyNumber = parsedSky;
                else if (arg.StartsWith("ssaa=", StringComparison.OrdinalIgnoreCase) && int.TryParse(arg.Substring("ssaa=".Length), out int parsedSsaa)) options.SupersampleFactor = parsedSsaa;
                else if (arg.StartsWith("softness=", StringComparison.OrdinalIgnoreCase) && TryParseSoftness(arg.Substring("softness=".Length), out (float, float) parsedSoftness)) options.Softness = parsedSoftness;
                else if (arg.StartsWith("msaa=", StringComparison.OrdinalIgnoreCase) && int.TryParse(arg.Substring("msaa=".Length), out int parsedMsaa)) options.MsaaSamples = parsedMsaa;
                else if (arg.StartsWith("rscale=", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring("rscale=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedRscale)) options.RenderScale = parsedRscale;
                else if (arg.StartsWith("detail=", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring("detail=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedDetail)) options.SceneDetail = parsedDetail;
                else if (arg.StartsWith("finemeshes=", StringComparison.OrdinalIgnoreCase)) options.FineMeshes = arg.Substring("finemeshes=".Length) is not ("0" or "false" or "off");
                else if (arg.StartsWith("wear=", StringComparison.OrdinalIgnoreCase)) options.Wear = arg.Substring("wear=".Length) is not ("0" or "false" or "off");
                else if (arg.StartsWith("wearage=", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring("wearage=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedWearAge)) options.WearAge = Math.Clamp(parsedWearAge, 0f, 1f);
                else if (arg.StartsWith("envorder=", StringComparison.OrdinalIgnoreCase)) options.EnvironmentOrder = ParseEnvironmentOrder(arg.Substring("envorder=".Length));
                else if (arg.StartsWith("skyorder=", StringComparison.OrdinalIgnoreCase)) options.SkyBehindScene = ParseSkyBehindScene(arg.Substring("skyorder=".Length));
                else if (arg.StartsWith("skyres=", StringComparison.OrdinalIgnoreCase)) options.SkyAtDisplayResolution = ParseSkyAtDisplayResolution(arg.Substring("skyres=".Length));
                else if (arg.StartsWith("bdres=", StringComparison.OrdinalIgnoreCase)) options.BackdropsAtDisplayResolution = arg.Substring("bdres=".Length) is not ("0" or "false" or "off");
                else if (arg.StartsWith("leafdepth=", StringComparison.OrdinalIgnoreCase)) options.LeafDepthFirst = arg.Substring("leafdepth=".Length) is not ("0" or "false" or "off");
                else if (arg.StartsWith("terraindepth=", StringComparison.OrdinalIgnoreCase)) options.TerrainDepthFirst = arg.Substring("terraindepth=".Length) is not ("0" or "false" or "off");
                else if (arg.StartsWith("cityreflect=", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring("cityreflect=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float cityReflect)) options.CityReflect = MathF.Max(0f, cityReflect);
                else if (arg.StartsWith("shadow=", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring("shadow=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedShadow)) options.ShadowScale = parsedShadow;
                //Read here for the same reason "logfps" is (see the comment above it): an argument this parse
                //does not recognise falls through to StartupMapPath, so "ballshadow=0" before now overwrote
                //whatever level or map path had already been parsed with the literal text "ballshadow=0".
                else if (arg.StartsWith("ballshadow=", StringComparison.OrdinalIgnoreCase)) options.BallShadowCasting = arg.Substring("ballshadow=".Length) is not ("0" or "false" or "off");
                else if (arg.StartsWith("glassshadow=", StringComparison.OrdinalIgnoreCase)) options.CeilingShadowCasting = arg.Substring("glassshadow=".Length) is not ("0" or "false" or "off");
                else if (arg.StartsWith("sunheight=", StringComparison.OrdinalIgnoreCase) && TryParseSunHeight(arg.Substring("sunheight=".Length), out float? sunHeight)) options.SunHeight = sunHeight;
                else if (arg.StartsWith("sunbearing=", StringComparison.OrdinalIgnoreCase) && TryParseSunBearing(arg.Substring("sunbearing=".Length), out float? sunBearing)) options.SunBearing = sunBearing;
                else if (arg.StartsWith("shafts=", StringComparison.OrdinalIgnoreCase)) options.SunShafts = arg.Substring("shafts=".Length) is not ("0" or "false" or "off");
                else if (arg.StartsWith("exposure=", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring("exposure=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedExposure)) options.Exposure = parsedExposure;
                else if (arg.StartsWith("scene=", StringComparison.OrdinalIgnoreCase)) options.Scene = arg.Substring("scene=".Length);
                else if (arg.StartsWith("sceneseed=", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(arg.Substring("sceneseed=".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedSceneSeed))
                    options.SceneSeed = parsedSceneSeed;
                else if (arg.StartsWith("clock=", StringComparison.OrdinalIgnoreCase)
                    && float.TryParse(arg.Substring("clock=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedClock))
                    options.ClockOffset = Math.Max(parsedClock, 0f);
                else if (string.Equals(arg, "clockstill", StringComparison.OrdinalIgnoreCase)) options.ClockStill = true;
                else if (arg.StartsWith("weather=", StringComparison.OrdinalIgnoreCase)) options.Weather = arg.Substring("weather=".Length);
                else if (arg.StartsWith("balls=", StringComparison.OrdinalIgnoreCase) && BallStyles.TryParse(arg.Substring("balls=".Length), out BallStyle parsedBalls)) options.Balls = parsedBalls;
                //Always consumed, so a spelling the parse refuses (the carved prototype's "shape") is named and dropped
                //rather than falling through to StartupMapPath
                else if (arg.StartsWith("colourcue=", StringComparison.OrdinalIgnoreCase))
                {
                    if (ColourCues.TryParse(arg.Substring("colourcue=".Length), out int parsedCue)) options.ColourCue = parsedCue;
                    else Console.WriteLine($"[colourcue] \"{arg}\" is not a figure set: none, motif (each style its own) or motif:1 to motif:{ColourCues.SET_COUNT}");
                }
                else if (arg.StartsWith("width=", StringComparison.OrdinalIgnoreCase) && int.TryParse(arg.Substring("width=".Length), out int parsedWidth) && parsedWidth > 0) options.WindowWidth = parsedWidth;
                else if (arg.StartsWith("height=", StringComparison.OrdinalIgnoreCase) && int.TryParse(arg.Substring("height=".Length), out int parsedHeight) && parsedHeight > 0) options.WindowHeight = parsedHeight;
                //"campos=x,y,z" / "camtarget=x,y,z" place and aim the free camera at startup, so a screenshot
                //can be taken from any vantage (e.g. under the sea, or close in on the drain).
                else if (arg.StartsWith("campos=", StringComparison.OrdinalIgnoreCase) && TryParseVec3(arg.Substring("campos=".Length), out Vector3 parsedPos)) options.CamPos = parsedPos;
                else if (arg.StartsWith("camtarget=", StringComparison.OrdinalIgnoreCase) && TryParseVec3(arg.Substring("camtarget=".Length), out Vector3 parsedTarget)) options.CamTarget = parsedTarget;
                //Bounded on both sides: a zero or a negative degenerates the projection matrix, and past about
                //170 the frame is a fisheye with the near plane through the lens. Out of range is IGNORED
                //rather than clamped, the way an unknown scene name is - this is a diagnostic and must never be
                //the reason a scripted run fails to start.
                else if (arg.StartsWith("fov=", StringComparison.OrdinalIgnoreCase)
                    && float.TryParse(arg.Substring("fov=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFov)
                    && parsedFov >= 1f && parsedFov <= 170f) options.FreeFovDegrees = parsedFov;
                //Both schedules go through ScreenshotWriter's own parse rather than a copy of it here, for the
                //reason balls= goes through BallStyles.TryParse: the Game takes shot= too, and one script has
                //to be able to hand the same list to either executable. A list nothing in it parses comes back
                //null, which is the same as not asking - a mistyped diagnostic must never stop a run starting.
                //Both accumulate rather than replace, so "at=" and "hold=" can be written once per entry or
                //once per list - a timeline is read and edited a line at a time, and an argument that
                //silently replaced the previous one would drop half a script without a word.
                else if (arg.StartsWith("at=", StringComparison.OrdinalIgnoreCase)) ParseTaps(arg.Substring("at=".Length), options.ScriptTaps);
                else if (arg.StartsWith("hold=", StringComparison.OrdinalIgnoreCase)) ParseHolds(arg.Substring("hold=".Length), options.ScriptHolds);
                else if (arg.StartsWith("aim=", StringComparison.OrdinalIgnoreCase)) ParseAims(arg.Substring("aim=".Length), options.ScriptAims);
                else if (arg.StartsWith("drop=", StringComparison.OrdinalIgnoreCase)) ParseDrops(arg.Substring("drop=".Length), options.Drops);
                else if (arg.StartsWith("rmb=", StringComparison.OrdinalIgnoreCase)) ParseAdsHolds(arg.Substring("rmb=".Length), options.ScriptAdsHolds);
                else if (arg.StartsWith("shot=", StringComparison.OrdinalIgnoreCase)) options.ShotSeconds = ScreenshotWriter.ParseSeconds(arg.Substring("shot=".Length));
                else if (arg.StartsWith("shotframe=", StringComparison.OrdinalIgnoreCase)) options.ShotFrames = ScreenshotWriter.ParseFrames(arg.Substring("shotframe=".Length));
                //Only something that looks like a FILE is taken for the map (#574). Everything above tests its
                //value inside the condition, so a mistyped key or a value that did not parse ("sky=abc",
                //"ssaa=x", "logfsp") used to land here, replace any map already named, and - there being no
                //such file - leave the Testbed on its default map without a word: a capture of the wrong thing
                //that looks like a finding, on the one executable whose job is to be measured. Said instead.
                else if (LooksLikeAPath(arg)) options.StartupMapPath = arg;
                else Console.WriteLine($"[args] Ignored '{arg}': not an argument the Testbed takes, or its value did not parse");
            }

            return options;
        }

        /// <summary>
        /// Whether a leftover argument names a file rather than a switch: it has a directory separator or an
        /// extension, and is not a <c>key=value</c> with a plain word for a key.
        /// </summary>
        private static bool LooksLikeAPath(string arg)
        {
            int equals = arg.IndexOf('=');
            if (equals > 0)
            {
                bool wordKey = true;
                for (int i = 0; i < equals; i++) wordKey &= char.IsLetterOrDigit(arg[i]);
                if (wordKey) return false;
            }

            return arg.IndexOfAny(new[] { '\\', '/', '.' }) >= 0;
        }

        //Parses the arena member list: names of ArenaMembers, comma-separated, each added or - with a leading
        //'-' - removed, left to right. So "arena=all,-glass" draws everything but the drain's glass and
        //"arena=cap" only the stone top. Subtraction is the form the isolation actually wants (take ONE member
        //out of an otherwise complete frame and measure again), which is why "all" is a name rather than the
        //implied starting point. Lenient like the rest of the parse: an unreadable name is skipped.
        public static ArenaMembers ParseArenaMembers(string list)
        {
            ArenaMembers members = ArenaMembers.None;

            foreach (string token in list.Split(','))
            {
                string name = token.Trim();
                if (name.Length == 0) continue;

                bool remove = name[0] == '-';
                if (remove) name = name.Substring(1);

                if (!Enum.TryParse(name, ignoreCase: true, out ArenaMembers one)) continue;

                if (remove) members &= ~one;
                else members |= one;
            }

            return members;
        }

        /// <summary><c>sunheight=</c>'s value: degrees over the horizon, 1 to 89, or <c>scene</c>, the scene's own (null).</summary>
        public static bool TryParseSunHeight(string text, out float? degrees)
        {
            degrees = null;
            if (text.Equals("scene", StringComparison.OrdinalIgnoreCase)) return true;
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) || !(parsed >= 1f && parsed <= 89f)) return false;

            degrees = parsed;
            return true;
        }

        /// <summary><c>sunbearing=</c>'s value: degrees from +Z towards +X, -360 to 360, or <c>scene</c>, the scene's own (null).</summary>
        public static bool TryParseSunBearing(string text, out float? degrees)
        {
            degrees = null;
            if (text.Equals("scene", StringComparison.OrdinalIgnoreCase)) return true;
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) || !(parsed >= -360f && parsed <= 360f)) return false;

            degrees = parsed;
            return true;
        }

        //The volcano's layers (#540), the aurora's (#1027), the cavern's (#1029), the meadow's (#1028), the mountain's (#1035), the
        //forest's (#1099), Mars's and the outback's (#1102), in one grammar (LayerDial.Parse, in Prazsky.Core so the tests reach
        //it): names of the flags, each added or, with a leading '-', removed, left to right, separated by '/' as well as ','
        //so a list fits in one alternation pin, where ',' already separates pins: "alt=volcano=all;volcano=all/-plume".
        public static VolcanoLayer ParseVolcanoLayers(string list) => LayerDial.Parse<VolcanoLayer>(list);

        public static ForestLayer ParseForestLayers(string list) => LayerDial.Parse<ForestLayer>(list);

        public static AuroraLayer ParseAuroraLayers(string list) => LayerDial.Parse<AuroraLayer>(list);

        public static CavernLayer ParseCavernLayers(string list) => LayerDial.Parse<CavernLayer>(list);

        public static MeadowLayer ParseMeadowLayers(string list) => LayerDial.Parse<MeadowLayer>(list);

        public static MountainLayer ParseMountainLayers(string list) => LayerDial.Parse<MountainLayer>(list);

        public static MarsLayer ParseMarsLayers(string list) => LayerDial.Parse<MarsLayer>(list);

        public static OutbackLayer ParseOutbackLayers(string list) => LayerDial.Parse<OutbackLayer>(list);

        /// <summary><c>envorder=</c>'s value (<see cref="EnvironmentOrder"/>); anything unread is <c>auto</c>, the scene's answer.</summary>
        public static EnvironmentOrder ParseEnvironmentOrder(string value) => value.Trim().ToLowerInvariant() switch
        {
            "first" => EnvironmentOrder.First,
            "island" => EnvironmentOrder.Island,
            _ => EnvironmentOrder.Auto
        };

        /// <summary><c>skyorder=</c>'s value: <c>first</c> pins the dome first (false), <c>late</c> behind the opaque scene (true);
        /// anything else is <c>auto</c> (null), the target's answer.</summary>
        public static bool? ParseSkyBehindScene(string value) => value.Trim().ToLowerInvariant() switch
        {
            "first" => false,
            "late" => true,
            _ => null
        };

        /// <summary><c>skyres=</c>'s value: <c>full</c> is the sky at every sample; anything else is <c>display</c>, once a display pixel.</summary>
        public static bool ParseSkyAtDisplayResolution(string value) => !value.Trim().Equals("full", StringComparison.OrdinalIgnoreCase);

        //Parses the alternation cycle: variants separated by ';', each an arena member list with an optional
        //'/N' cap probe after it. ';' and '/' are used because ',' and '-' already mean something inside a
        //member list. A variant whose member list is unreadable still contributes ArenaMembers.None, which is
        //a legitimate variant (the arena out of the frame) - so unlike the rest of this parse, an empty result
        //is what says the argument said nothing, and the caller leaves the single-variant path alone.
        /// <summary>
        /// Splits <c>alt=</c> into variants on <c>;</c> and each variant into pins on <c>,</c>. A pin is
        /// <c>&lt;dial&gt;=&lt;value&gt;</c>.
        /// <para>
        /// <b>A token with no <c>=</c> is read as the old arena-only spelling</b> (<c>alt=all;none</c>,
        /// <c>alt=all/6;all/0</c>) and becomes <c>arena=</c> plus, past a <c>/</c>, <c>capprobe=</c>. That is
        /// not politeness towards old scripts: those two spellings are what `.claude/skills/benchmark` and
        /// every #151 sweep in `docs/agent-notes.md` are written in, and a reader reproducing a recorded
        /// measurement must not have to translate it first. There is no ambiguity to trade for it — a general
        /// pin always carries an <c>=</c> and an arena member list never can.
        /// </para>
        /// </summary>
        private static IReadOnlyList<Variant> ParseAlternation(string spec)
        {
            List<Variant> variants = new();

            foreach (string token in spec.Split(';'))
            {
                string one = token.Trim();
                if (one.Length == 0) continue;

                List<Pin> pins = new();

                foreach (string part in one.Split(','))
                {
                    string pin = part.Trim();
                    if (pin.Length == 0) continue;

                    int equals = pin.IndexOf('=');

                    if (equals > 0)
                    {
                        pins.Add(new Pin(pin.Substring(0, equals).Trim().ToLowerInvariant(), pin.Substring(equals + 1).Trim()));
                        continue;
                    }

                    //The legacy arena spelling. The member list is comma-separated too, so it arrives here one
                    //member at a time and each becomes its own arena= pin - which is exactly right, because
                    //ArenaMembers pins accumulate through the same "-" removal grammar either way.
                    int slash = pin.LastIndexOf('/');

                    if (slash >= 0)
                    {
                        string probe = pin.Substring(slash + 1);
                        pin = pin.Substring(0, slash);

                        if (pin.Length > 0) pins.Add(new Pin("arena", pin));

                        pins.Add(new Pin("capprobe", probe));
                        continue;
                    }

                    pins.Add(new Pin("arena", pin));
                }

                if (pins.Count > 0) variants.Add(new Variant(one, pins));
            }

            return variants;
        }

        //Parses "x,y,z" (invariant, so a decimal point) into a Vector3
        /// <summary>
        /// <c>at=</c>: <c>&lt;seconds&gt;:&lt;key&gt;</c> pairs, comma-separated. The key is a
        /// <see cref="Keys"/> name (<c>F10</c>, <c>End</c>, <c>Space</c>, <c>D1</c>, <c>NumPad2</c>) parsed
        /// case-insensitively, which is the spelling the overlay's help and <c>screenshot.ps1</c>'s
        /// <c>-Keys</c> both already use. Whether such an action exists is <see cref="InputScript"/>'s
        /// question, not this one's — it holds the table.
        /// </summary>
        private static void ParseTaps(string list, List<InputScript.Tap> taps)
        {
            foreach (string entry in list.Split(','))
            {
                string[] parts = entry.Split(':');

                if (parts.Length == 2
                    && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float time)
                    && time >= 0f
                    && Enum.TryParse(parts[1], ignoreCase: true, out Keys key))
                    taps.Add(new InputScript.Tap(time, key));
            }
        }

        /// <summary>
        /// <c>hold=</c>: <c>&lt;key&gt;:&lt;from&gt;:&lt;to&gt;</c> triples, comma-separated. Only the four
        /// keys anything reads as held are accepted (<see cref="InputScript.HoldableKeys"/>) and an interval
        /// that ends before it starts is dropped — both would otherwise be a hold that does nothing, which is
        /// the one failure this facility exists to stop producing.
        /// </summary>
        private static void ParseHolds(string list, List<InputScript.Hold> holds)
        {
            foreach (string entry in list.Split(','))
            {
                string[] parts = entry.Split(':');

                if (parts.Length == 3
                    && Enum.TryParse(parts[0], ignoreCase: true, out Keys key)
                    && Array.IndexOf(InputScript.HoldableKeys, key) >= 0
                    && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float from)
                    && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float to)
                    && from >= 0f && to > from)
                    holds.Add(new InputScript.Hold(key, from, to));
            }
        }

        /// <summary>
        /// <c>aim=</c>: <c>&lt;t&gt;:&lt;elevation&gt;:&lt;traverse&gt;</c> triples, comma-separated (#379).
        /// Colon-separated inside an entry like <c>hold=</c>'s, so the comma goes on meaning "next entry"
        /// throughout the timeline rather than meaning one thing in <c>at=</c> and another here.
        /// <para>
        /// The angles are <b>not</b> range-checked here: the clamps are the gun's own
        /// (<c>Cannon.MinElevation</c>/<c>ElevationLimit</c>/<c>MaxTraverse</c>), they depend on the level the
        /// run loaded, and <c>Cannon.AimTo</c> both applies and reports them. Refusing a pose here would be a
        /// second opinion about the gun's reach held by the thing that parses strings.
        /// </para>
        /// </summary>
        private static void ParseAims(string list, List<InputScript.AimSet> aims)
        {
            foreach (string entry in list.Split(','))
            {
                string[] parts = entry.Split(':');

                if (parts.Length == 3
                    && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float time)
                    && time >= 0f
                    && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float elevation)
                    && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float traverse))
                    aims.Add(new InputScript.AimSet(time, elevation, traverse));
            }
        }

        /// <summary>
        /// <c>rmb=</c>: <c>&lt;from&gt;:&lt;to&gt;</c> pairs, comma-separated (#379). An interval that ends
        /// before it starts is dropped, on <see cref="ParseHolds"/>'s reasoning exactly — it would be a lean
        /// that never happens, which is the silent no-op this facility exists to stop producing.
        /// </summary>
        private static void ParseAdsHolds(string list, List<InputScript.AdsHold> holds)
        {
            foreach (string entry in list.Split(','))
            {
                string[] parts = entry.Split(':');

                if (parts.Length == 2
                    && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float from)
                    && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float to)
                    && from >= 0f && to > from)
                    holds.Add(new InputScript.AdsHold(from, to));
            }
        }

        /// <summary><c>&lt;Hz&gt;[:&lt;damping&gt;]</c>, both positive; damping 0.3 when it is left out (see <see cref="Softness"/>).</summary>
        private static bool TryParseSoftness(string value, out (float Frequency, float Damping) softness)
        {
            softness = default;
            string[] parts = value.Split(':');

            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float frequency) || frequency <= 0f) return false;

            float damping = 0.3f;
            if (parts.Length > 1 && (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out damping) || damping <= 0f)) return false;

            softness = (frequency, damping);
            return true;
        }

        private static void ParseDrops(string list, List<(float Time, Vector3 At, Vector3 Velocity)> drops)
        {
            foreach (string entry in list.Split(','))
            {
                string[] parts = entry.Split(':');
                float[] figures = new float[7];
                bool read = parts.Length is 4 or 7;
                for (int i = 0; read && i < parts.Length; i++)
                    read = float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out figures[i]) && float.IsFinite(figures[i]);

                if (read) drops.Add((figures[0], new Vector3(figures[1], figures[2], figures[3]), new Vector3(figures[4], figures[5], figures[6])));
                else Console.WriteLine($"[args] drop: '{entry}' is not <t>:<x>:<y>:<z> or <t>:<x>:<y>:<z>:<vx>:<vy>:<vz>");
            }
            drops.Sort((a, b) => a.Time.CompareTo(b.Time));
        }

        private static bool TryParseVec3(string s, out Vector3 result)
        {
            result = Vector3.Zero;
            string[] parts = s.Split(',');
            if (parts.Length != 3) return false;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) return false;
            if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) return false;
            if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z)) return false;
            result = new Vector3(x, y, z);
            return true;
        }
    }

    /// <summary>
    /// Whether the Testbed's frame lays the island's depth before the environment (#1098): <see cref="Auto"/> asks the
    /// scene, the other two pin it (<c>envorder=</c>, <see cref="TestOptions.EnvironmentOrder"/>).
    /// </summary>
    public enum EnvironmentOrder
    {
        /// <summary>The scene and the target answer (<c>SceneRenderer.EnvironmentFollowsIslandDepth</c>), as in the Game.</summary>
        Auto,

        /// <summary>The environment first, with no island depth laid before it: the order every frame had until #1098. Where the
        /// sky goes, before the environment or behind it, is <c>skyorder=</c>'s (#1104).</summary>
        First,

        /// <summary>The island's depth, then the environment, in every scene and into any target, whatever the answer.</summary>
        Island
    }
}
