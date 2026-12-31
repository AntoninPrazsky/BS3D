using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System.Collections.Generic;
using System.Linq;

namespace Testbed.Diagnostics
{
    /// <summary>
    /// Everything the Testbed's command line can say, parsed once: this half is what each argument means, and
    /// <c>TestOptions.Arguments.cs</c> the table they are read by.
    /// <para>
    /// <b>Every string here is a contract, not a convenience.</b> The skills in <c>.claude/skills</c> and their
    /// scripts drive this executable by these exact argument spellings, so the surface is documented there as much
    /// as here, and renaming one breaks a script rather than failing a build.
    /// <c>.claude/skills/verify/check-command-lines.py</c> puts every command line they write through <c>checkargs</c>.
    /// </para>
    /// <para>
    /// <b>A line that is not exact starts nothing</b> (#1458, the Game's rule since #1280): every fault is in
    /// <see cref="Faults"/>, and <c>Program</c> says them and exits with 2 before there is a window. This executable's job is
    /// to be measured and photographed, and a run on another state than the one asked for looks like a finding.
    /// </para>
    /// </summary>
    public sealed partial class TestOptions
    {
        /// <summary>Map or level to load right after startup — the one argument with no name, and one a run.</summary>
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
        /// not a number counted: the two figures a <see cref="NonFiniteCheck"/> is built from. Null without it.
        /// </summary>
        public (int Every, bool Plant)? NanCheck { get; private set; }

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
        /// <c>&lt;dial&gt;=&lt;value&gt;</c> pins the line itself takes, read by the same rows of the table, so there is no
        /// second vocabulary to learn or to keep in step (#374):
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
        /// <b>Which dials may be alternated is a decision about hysteresis, not about plumbing</b> (<see cref="Dials"/>):
        /// the switch has to leave nothing behind, or the window after it is measuring the transition. A variant naming
        /// anything else is refused with the rest of the line. What every switch does leave behind, the frames of the
        /// variant before still queued for the GPU, the Testbed waits out before the next window opens (#1129, its
        /// <c>MarkVariantSwitch</c>).
        /// </para>
        /// <para>
        /// ⚠ <b>A dial a variant does not name keeps the value the last variant that named it left</b>, so a list names the
        /// same dials in every variant. The line's own pins are the exception (<see cref="LinePins"/>): each variant starts
        /// from them.
        /// </para>
        /// </summary>
        public IReadOnlyList<Variant> Alternation => _alternation;

        private readonly List<Variant> _alternation = new();

        /// <summary>
        /// The dials named plainly on the line that have no option of their own (<see cref="RunPins"/>), as written: pins of
        /// the whole run, applied over the finished startup state by the same code as a variant's. Beside <c>alt=</c> every
        /// variant carries them, its own pin of the same dial winning in its window, and the <c>[fps]</c> line names them
        /// (#1458).
        /// </summary>
        public IReadOnlyList<Pin> LinePins => _linePins;

        private readonly List<Pin> _linePins = new();

        /// <summary>
        /// One entry of <see cref="Alternation"/>: the pins that make up one window's variant, the line's own
        /// (<see cref="LinePins"/>) before those it names, and the text it was written as — which is what the <c>[fps]</c>
        /// line names the reading with, so a log says which variant a number belongs to in the caller's own words.
        /// </summary>
        public readonly struct Variant
        {
            public readonly string Spec;
            public readonly IReadOnlyList<Pin> Pins;

            /// <summary>The line's pins this variant stands on, those it does not itself name, in the line's spelling.</summary>
            public readonly string Held;

            public Variant(string spec, IReadOnlyList<Pin> pins, string held)
            {
                Spec = spec;
                Pins = pins;
                Held = held;
            }
        }

        /// <summary>One <c>&lt;dial&gt;=&lt;value&gt;</c> pin, already checked but unparsed: the Testbed applies it.</summary>
        public readonly record struct Pin(string Dial, string Value);

        /// <summary>
        /// What each of <see cref="RunPins"/>' dials was last pinned at in a running Testbed: what lets a switch pass over a
        /// pin of the line that no variant moved, and bring back one that a variant did.
        /// </summary>
        public sealed class StandingPins
        {
            private readonly Dictionary<string, string> _standing = new();

            /// <summary>
            /// Those of <paramref name="pins"/> that have to be applied, which the caller then does: all of them but a run pin
            /// standing at that very value.
            /// </summary>
            public List<Pin> ToApply(IEnumerable<Pin> pins)
            {
                List<Pin> apply = new();

                foreach (Pin pin in pins)
                {
                    if (RunPins.Contains(pin.Dial))
                    {
                        if (_standing.TryGetValue(pin.Dial, out string value) && value == pin.Value) continue;
                        _standing[pin.Dial] = pin.Value;
                    }

                    apply.Add(pin);
                }

                return apply;
            }
        }

        /// <summary>
        /// The line's pins the run stands on while <paramref name="variant"/> of <see cref="Alternation"/> is drawn, as the
        /// <c>[fps]</c> line names them: not one the variant pins itself, which is in the variant's own text. All of them
        /// without <c>alt=</c>, whatever the number.
        /// </summary>
        public string HeldIn(int variant) => _alternation.Count > 0 ? _alternation[variant].Held : Describe(_linePins);

        /// <summary><c>sky=&lt;n&gt;</c>: the starting dome, 1 to <c>SkyDome.Count</c>, pinned over a startup level's own. The
        /// property is 0 when it is left out.</summary>
        public byte SkyNumber { get; private set; }

        /// <summary>
        /// <c>softness=&lt;Hz&gt;[:&lt;damping&gt;]</c> (#690, a prototype): the spring of every socket between two balls,
        /// in place of the builder's 15 Hz critically damped - so a map can be hung as rope or cloth and watched. The glass's
        /// own sockets keep theirs. Null for the builder's own. Damping defaults to 0.3, under-damped, so it swings.
        /// </summary>
        public (float Frequency, float Damping)? Softness { get; private set; }

        /// <summary><c>ssaa=&lt;n&gt;</c>: supersample factor, 1–4.</summary>
        public int SupersampleFactor { get; private set; } = 2;

        /// <summary>
        /// <c>msaa=&lt;0|2|4|8&gt;</c>: how many multisample samples the scene target carries when supersampling is
        /// OFF (8 is the default and what every build has always run). Above <c>ssaa</c> 1 it is
        /// ignored - the supersample resolve already averages geometry edges.
        /// <para>
        /// It is here to be MEASURED (#298), not to be shipped as a setting: both rungs of the quality
        /// ladder below <c>High</c> run at <c>ssaa</c> 1 and therefore carry all eight samples, and on a
        /// weak GPU that is bandwidth nobody has priced. Left out (the property is -1), the pipeline's own default.
        /// </para>
        /// </summary>
        public int MsaaSamples { get; private set; } = -1;

        /// <summary>
        /// <c>rscale=&lt;f&gt;</c>: render the scene at this fraction of the back buffer and magnify it back
        /// (0.25-1). Ignored above <c>ssaa</c> 1, the two dials being the same dimension. 1 is native, and so is a line
        /// without it (the property is -1).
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
        /// <c>detail=&lt;0..1&gt;</c>: the scene shaders' expensive extras - <c>SceneRenderer.SceneDetail</c>.
        /// 1 is the authored look, 0 the reduced program each such scene compiles as a second technique
        /// (forest, dream, and since #298 the cavern and the mountain). Left out (the property is -1), the authored look, which is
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
        /// authored look, and that of a line without it (the property is -1).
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

        /// <summary><c>exposure=&lt;f&gt;</c>: the renderer's shutter speed, over 0. Left out (the property is 0), the
        /// pipeline's own default.</summary>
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
        /// what is framed in a window is the tightest case and a wider display only adds width. Either side stops at the
        /// longest a texture can have, and the scene's target is <see cref="SupersampleFactor"/> times the window.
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

        /// <summary><c>checkargs</c>: read and check the whole line, say whether it is exact, and start nothing (#1458).</summary>
        public bool CheckArguments { get; private set; }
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
