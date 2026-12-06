using Prazsky.BS3D.GameStructure;
using Prazsky.Core.Render;
using System;

namespace Prazsky.BS3D
{
    //The ball styles in the renderer (#1313): every style's figures, ApplyStyle, which hands them to the shader, and
    //ShadingOf. Each style's shader is Shaders/InstancedModel/Ball<Style>.fxh; the look every ball shares is in
    //BallRenderSet.cs.
    public sealed partial class BallRenderSet
    {
        /// <summary>
        /// Optical thickness of the bubble's film seen face-on, in whole waves of the reference wavelength —
        /// the pitch of the soap rainbow. Under about 1 the film sits in its first interference order and shows
        /// broad single-colour washes; over about 4 the fringes crowd into a fine oily marbling that a distant
        /// ball cannot resolve and that the shader's band-limit then has to throw away. Just over 2 is where a
        /// bubble the size of a played ball shows two or three clean bands across its rim, which is what reads
        /// as soap rather than as an oil slick.
        /// </summary>
        private const float BUBBLE_FILM_THICKNESS = 2.2f;

        /// <summary>
        /// How much of its type colour a bubble's film carries into the light it passes. Over 1 deliberately:
        /// real soap is very nearly colourless and this game cannot afford that — thirteen types have to stay
        /// apart at a glance across a whole cluster, and a bubble showing the sky faithfully would show it in
        /// every colour at once. It is the one figure to move if a colour stops being nameable, and the pair
        /// to check it against is <see cref="BUBBLE_EMISSION"/>, which carries the same hue where no sky
        /// reaches the ball at all.
        /// </summary>
        private const float BUBBLE_TINT = 3.2f;

        /// <summary>
        /// What a bubble's film hides where the eye meets it face-on, before its rim adds its own — <b>the one
        /// figure that decides whether a colour is nameable</b>, and the reason is arithmetic rather than taste.
        /// What a film does not hide is the backdrop, arriving <i>untinted</i>: the two walls together cover
        /// <c>1 − (1 − f/2)(1 − f)</c> of the pixel, so at the 0.26 this shipped with, <b>64 % of a bright sky
        /// stood behind every ball</b> and the campaign's opening block — a red pyramid over the meadow's blue
        /// sky — read pink. 0.84 left 9 %, and this leaves 5 %. The owner's word for the first version was that
        /// the balls were so transparent their colour could hardly be seen at all, and this is the number that
        /// was; the second was that they read as unnaturally see-through, which brought it here.
        /// <para>
        /// It does <b>not</b> cost the style, which is the thing to re-check before anyone lowers it again: a
        /// bubble reads as glass through its rim, its pinpoint, its iridescence, the second rim of its own far
        /// wall showing inside the first, and the fact that its brightness follows whatever is behind it — none
        /// of which this touches. Photographed at 0.26, 0.55, 0.62, 0.72, 0.84 and 0.90 on the meadow (the
        /// hardest case, the brightest sky in the campaign) and on space (the darkest).
        /// </para>
        /// <para>
        /// Raising it was <b>half</b> of what the see-through complaint needed and the smaller half. The other
        /// half is the shader's <c>BubbleScreenFade</c>: a ball with the pile in front of it was not fading at
        /// all, so four layers of shells showed through one another with equal clarity. Neither figure fixes
        /// what the other one is about — check both before moving either.
        /// </para>
        /// </summary>
        private const float BUBBLE_BODY_OPACITY = 0.9f;

        /// <summary>
        /// How much of its own colour a bubble radiates, the transparent counterpart of <see cref="EMISSION"/>.
        /// Lower than the vinyl ball's, and that is not a smaller glow but the same one: emission is added to a
        /// premultiplied output and a film covers a fraction of its pixel where a skin covers all of it, so at
        /// the skin's figure a bubble reads as a paper lantern rather than as glass with a light in it.
        /// </summary>
        private const float BUBBLE_EMISSION = 0.42f;

        /// <summary>
        /// The near wall of the shell, and the far one. They are drawn as two passes with opposite cull modes
        /// — see <see cref="Draw"/>, which carries the whole argument — and the shader turns its normal by this
        /// sign so both go through one piece of arithmetic.
        /// </summary>
        private const float BUBBLE_NEAR_WALL = 1f;

        private const float BUBBLE_FAR_WALL = -1f;

        /// <summary>
        /// How many vein bands run over a marble ball before the turbulence bends them (#305). Close to the
        /// beach ball's five gores on purpose: it is the spacing at which a figure on a sphere this size reads
        /// as a figure and not as a stripe, and the vinyl's had already been settled at it. Raised from 3.5 by
        /// #335 — at that figure a ball showed two or three veins on the hemisphere facing the camera, which
        /// is a stone with a couple of hairlines rather than a figured one. The shader lays a finer web across
        /// these at 2.7× on its own axis; this stays the count of the <b>bold</b> seams.
        /// </summary>
        private const float MARBLE_VEIN_FREQUENCY = 4.2f;

        /// <summary>
        /// How far the turbulence bends those bands. Rather more than the frequency, deliberately — under
        /// about the band spacing the veins still read as displaced <i>rings</i>, and it is only once the warp
        /// can carry a vein across a whole band that they wander, split and rejoin the way a real seam does.
        /// </summary>
        private const float MARBLE_VEIN_WARP = 5f;

        /// <summary>
        /// How far a vein carries the type colour towards white, and the one figure of this style the thirteen
        /// colours are spent on. It is a <b>lightening of the tint</b> and never a white overlay: white veins
        /// are a white ball with colour between them, which is the trap the beach ball's gores set for Type4
        /// and Type11 and would be the whole of Type8, whose tint is a 0.045 grey.
        /// <para>
        /// 0.55 leaves a vein plainly lighter than its body at every tint while keeping the hue in it. Well
        /// over that the pale types run together; well under, the stone reads as unfigured and the style loses
        /// its rotation cue, which lives entirely in the veins.
        /// </para>
        /// <para>
        /// <b>#335 left it exactly where it was, and that is the point of the fix.</b> The owner read these
        /// balls as a flat tint, and the lever this constant offers is the one that cannot be pulled: carrying
        /// a vein further towards the mineral <i>lightens the whole ball</i>, which is what runs the pale types
        /// together. So the figure got louder somewhere else — more veins, at a second finer scale, and a
        /// <b>darker stained margin beside each pale core</b>, which takes back the value the core adds. The
        /// local step across a vein roughly doubled while the ball's mean barely moved: measured across the
        /// thirteen, the tightest pair went 7.2 → 6.7 dE against the moulded vinyl's own 6.4.
        /// </para>
        /// </summary>
        private const float MARBLE_VEIN_CONTRAST = 0.6f;

        /// <summary>
        /// How much of its own colour a marble ball radiates, against the vinyl's <see cref="EMISSION"/>.
        /// Lower, because a heavy opaque stone that glows as brightly as an inflatable reads as a lamp cut in
        /// the shape of a ball — and the polish gives this style a brightness of its own that the vinyl has to
        /// find in its emission. Not zero: the heartbeat is what the balls ARE, and a cluster that does not
        /// breathe on a dark dome is a cluster of grey circles.
        /// </summary>
        private const float MARBLE_EMISSION = 0.32f;

        /// <summary>
        /// How many strands are wound across a wool ball (#311), as a wave count over the object-space
        /// direction — so the diameter shows about a third of this many crossings, seven or eight at this
        /// figure. Chosen against the ball's size on screen rather than against a photograph of yarn: at the
        /// stand-off a level is played from a ball is a few dozen pixels across, and a strand has to be several
        /// of them wide or the winding averages into a flat wash and takes the rotation cue with it.
        /// </summary>
        private const float WOOL_STRAND_FREQUENCY = 24f;

        /// <summary>
        /// Peak height of a strand's ridge in world units, against the ball's <see cref="BALL_RADIUS"/> of 0.5
        /// — so a strand stands about 4 % of the radius proud. It only tilts the normal; the silhouette stays
        /// the sphere's, which is what keeps this style free of any geometry and lets it ride the same LOD
        /// ladder as every other.
        /// </summary>
        private const float WOOL_STRAND_DEPTH = 0.02f;

        /// <summary>
        /// The fuzz at the silhouette: loose fibres lit from behind, in the ball's own colour. The one figure
        /// of this style that has to be defended against a whole cluster rather than one ball — it adds light
        /// to every rim at once, and rims are most of what is visible of a ball in a pile, so what reads as
        /// softness on a single ball can read as a glow on four hundred.
        /// </summary>
        private const float WOOL_HALO = 0.15f;

        /// <summary>
        /// How much of its own colour a wool ball radiates. Between the vinyl's <see cref="EMISSION"/> and the
        /// marble's: a fibre surface scatters its own light out through a soft edge rather than off a hard one,
        /// so it carries a glow convincingly — but it has no polish to be bright with either, and at the
        /// vinyl's figure the strand relief washes out under its own emission.
        /// </summary>
        private const float WOOL_EMISSION = 0.24f;

        /// <summary>
        /// Base wave count of the brush grain over a metal ball (#306) — the coarsest of the four octaves the
        /// shader lays along one direction. Far finer than the wool's winding, because a brushed finish is many
        /// lines and not a few: what has to survive at the stand-off a level is played from is not an
        /// individual line — it is the <i>direction</i> the highlight streaks along, and that reads even once
        /// the lines themselves are below a pixel and the per-octave band-limit has faded them, because the
        /// slope a faded octave loses is handed to the reflection as that streak (#1216).
        /// <para>
        /// Raised from 26 by #336, but the number was never the fault. It was <b>two waves along directions a
        /// few degrees apart</b>: near-parallel waves of different frequency <i>beat</i>, and a beat is a row
        /// of blobs — which is exactly the "small bumps" the owner reported. The octaves are collinear now, so
        /// they sum into a one-dimensional profile, which is what a set of parallel grooves is.
        /// </para>
        /// </summary>
        private const float METAL_BRUSH_FREQUENCY = 34f;

        /// <summary>
        /// Peak height of a brush ridge in world units — a fifth of the wool strand's, against a ball radius of
        /// 0.5. A polish direction, not a corrugation. Cut with #336's frequency rise so the slope, which is
        /// what the eye actually reads, stayed where it was.
        /// </summary>
        private const float METAL_BRUSH_DEPTH = 0.007f;

        /// <summary>
        /// How much of the environment a metal ball mirrors. Over 1 deliberately, and it is the figure this
        /// style cannot do without: there is <b>no diffuse term underneath</b> to carry the ball, so unlike
        /// every other style's reflection dial this one is the whole of what makes it visible. Under about 1.2
        /// a cluster goes dark against everything but the brightest domes.
        /// </summary>
        private const float METAL_REFLECTANCE = 1.6f;

        /// <summary>
        /// How much of its own colour a metal ball radiates. The lowest of any style, and for a reason that is
        /// the style's own logic: a metal is the one surface here that has no inside for light to come out of,
        /// so a strong self-glow reads as the thing not being metal at all. It is not zero only because the
        /// heartbeat is what the balls ARE.
        /// </summary>
        private const float METAL_EMISSION = 0.18f;

        /// <summary>
        /// How many fracture cells an ice ball is broken into (#307, rebuilt by #337) — the plate size. Cells
        /// sit one unit apart in the fracture field's own space and the ball is a unit sphere scaled by this,
        /// so the count goes as its <b>area</b>: about 4·π·f² over the whole ball, a dozen or so on the
        /// hemisphere facing the camera. Reading that as a <i>great circle</i> (2·π·f) is what put fifty
        /// pebbles on a ball in this change's first tuning pass — it is a count over a surface, not round a
        /// waist. Deliberately low: this is a ball frozen through, not a dropped one, and a dense net reads as
        /// shattered.
        /// <para>
        /// It used to be 10 and it used to mean a <i>wave count</i>, when the net was three straight sine
        /// bands crossing. That construction is what the owner's playtest read as <b>quilted leather</b>, and
        /// the fault was its regularity rather than its size — so the number moved because what it counts did.
        /// </para>
        /// </summary>
        private const float ICE_CRACK_FREQUENCY = 1.8f;

        /// <summary>
        /// How wide a crack opens, as a fraction of a plate. The <b>mean</b> and not the width: each stretch of
        /// crack multiplies it by its own wander (0.18× to 1.55× in the shader), so one edge runs from a gap to
        /// a hairline and dies out along its length. A crack at one width all over a ball is a drawn net, which
        /// is half of why the old one read as stitching.
        /// </summary>
        private const float ICE_CRACK_WIDTH = 0.09f;

        /// <summary>
        /// How strongly each of an ice ball's plates differs from its neighbours — the low-frequency half of
        /// the figure, and the half that carries the style at play distance, where the hairline between two
        /// plates has long gone sub-pixel (the lesson #326 paid for on the bomb, in the same shader).
        /// <para>
        /// Judged on a <b>cluster and on both a bright dome and a dark one</b>, like <see cref="ICE_RIM"/>: it
        /// is cool light added to every plate at once, and a pile is a great many plates.
        /// </para>
        /// </summary>
        private const float ICE_PLATE_CONTRAST = 0.22f;

        /// <summary>
        /// How brightly an ice ball's silhouette goes cool and pale. Judged on a <b>cluster</b> and never on
        /// one ball: it is light added to every rim at once and a pile is mostly rims, so what reads as cold on
        /// a single ball reads as a fog over four hundred.
        /// </summary>
        private const float ICE_RIM = 0.45f;

        /// <summary>
        /// How much light an ice ball carries through itself from a source behind it — the whole of what makes
        /// it ice rather than pale marble, and far over the vinyl skin's <see cref="TRANSLUCENCY"/>, which is a
        /// thin shell letting a little light past. This is a solid that scatters all the way through.
        /// </summary>
        private const float ICE_TRANSLUCENCY = 1.1f;

        /// <summary>
        /// How much of its own colour an ice ball radiates. Near the vinyl's <see cref="EMISSION"/>: a
        /// scattering solid is the one surface here that can carry a glow honestly, because light really does
        /// come out of its inside — which is also why the emission does not flatten it the way it flattened the
        /// wool (see <see cref="WOOL_EMISSION"/>).
        /// </summary>
        private const float ICE_EMISSION = 0.44f;

        /// <summary>
        /// How finely a gem's direction is quantized (#308), and so how many faces the stone is cut into. Two
        /// is a chunky brilliant, which is what a ball a few dozen pixels across can actually show: at four the
        /// faces are smaller than the band-limit can resolve and the stone smooths back into a sphere anyway,
        /// so the extra faces cost arithmetic and buy nothing.
        /// </summary>
        private const float GEM_FACET_COUNT = 2f;

        /// <summary>
        /// How hard the height field drives the shading normal onto its own face. Under about 0.5 the faces
        /// only bend the light and the stone reads as dimpled rather than cut; this is as flat as it can be
        /// made without touching the mesh, which #271 forbids.
        /// </summary>
        private const float GEM_FACET_DEPTH = 1.4f;

        /// <summary>
        /// How deeply a gem absorbs its own colour along the view — the figure the thirteen colours are spent
        /// on here. It is what makes the stone read as something with a <i>volume</i> rather than a painted
        /// shell, and the reason it needs defending is the dark end: absorption tuned for the bright hues takes
        /// Type8, Type10, Type12 and Type13 to the same near-black, four of thirteen lost at once. The answer
        /// is <c>GemBodyFloor</c> in the shader, not a smaller figure here.
        /// </summary>
        private const float GEM_ABSORPTION = 1.1f;

        /// <summary>
        /// How much of its own colour a gem radiates. Low, like the metal's: a stone this bright already
        /// carries its hue in the girdle and the absorbed body, and a strong self-glow fills the faces in and
        /// takes the cut with it.
        /// </summary>
        private const float GEM_EMISSION = 0.22f;

        /// <summary>
        /// How far the warp field displaces the filament field on a plasma ball (#309) — the whole character
        /// of the arcs. At zero they are smooth rings; the warp is what makes them writhe, fork and rejoin,
        /// which is the difference between a plasma globe and a marbled sphere.
        /// </summary>
        private const float PLASMA_WARP = 0.9f;

        /// <summary>
        /// How brightly a filament burns, and the figure this style cannot do without: its colour is entirely
        /// emissive, so this is the only thing standing between a cluster and darkness. Well over 1 because a
        /// filament covers a small fraction of the ball and has to carry the whole of its hue.
        /// </summary>
        private const float PLASMA_GLOW = 2.4f;

        /// <summary>
        /// How fast the arcs crawl. Deliberately slow — anything quick enough to be noticed as <i>animation</i>
        /// stops reading as something alive and starts reading as a loop, which is the one way this style can
        /// fail while every individual frame of it still looks right.
        /// </summary>
        private const float PLASMA_SPEED = 0.5f;

        /// <summary>
        /// A plasma ball radiates through its filaments and not as a whole, so the flat emission every other
        /// style carries is <b>zero</b> here: the heartbeat is applied to the arcs instead (the shader does
        /// it), which is what keeps the pulse from being a second brightness fighting the first.
        /// </summary>
        private const float PLASMA_EMISSION = 0f;

        /// <summary>
        /// How many plate seams run over a lava ball (#310). Low: a cooling crust breaks into a handful of big
        /// plates, and a dense net reads as gravel rather than a shell. Raised from 3.0 by #338 — more seams is
        /// more glowing length, which is the cheapest of the three places that issue's missing colour came from.
        /// </summary>
        private const float LAVA_SEAM_FREQUENCY = 3.3f;

        /// <summary>
        /// How wide a seam is — several times the ice's crack, and for a reason that is the whole difference
        /// between the two: a crack is a plane seen edge-on, and this is a <b>gap</b> with molten rock at the
        /// bottom of it. The seam is the hot core; the crust for about a plate-width either side of it glows
        /// too (<c>LavaHeatWidth</c> in the shader), which is where most of #338's colour actually came from.
        /// <para>
        /// Raised from 0.36 by #395, on the owner's own words — the bright lines were too thin to carry the
        /// ball's colour across a cluster. ⚠ <b>It cannot be raised alone</b>: the shader's <c>LavaHeatWidth</c>
        /// is a multiple of this, and <c>SeamLine</c> tests |sin| against the width, so their product
        /// approaching 1 makes the whole ball glow. That multiple came down from 1.9 to 1.55 in the same
        /// change to hold the halo where it was measured; read the two together or the plates flood.
        /// </para>
        /// </summary>
        private const float LAVA_SEAM_WIDTH = 0.46f;

        /// <summary>
        /// How brightly the molten interior glows through. The whole of this style's colour: over a near-black
        /// crust there is nothing else to see the ball by, which is why it is well over 1.
        /// </summary>
        private const float LAVA_GLOW = 2.6f;

        /// <summary>
        /// Zero, and for the same reason the plasma's is (see <see cref="PLASMA_EMISSION"/>): this style
        /// radiates through its seams and not as a whole, and the heartbeat is routed into those seams in the
        /// shader. A flat emission beside a breathing seam is a ball that pulses twice as hard as its
        /// neighbours — the double-application this style was most at risk of.
        /// </summary>
        private const float LAVA_EMISSION = 0f;

        /// <summary>
        /// Wave count of a porcelain ball's crazing (#312) — the finest figure of any style here, because
        /// craquelure <i>is</i> fine. Still bounded by what a ball a few dozen pixels across can resolve, which
        /// is the lesson <see cref="METAL_BRUSH_FREQUENCY"/> paid for with an invisible one.
        /// </summary>
        private const float PORCELAIN_CRACK_FREQUENCY = 10f;

        /// <summary>
        /// How wide a hairline is — the thinnest in the set, and a third of the lava's seam. A crack in a glaze
        /// has no area at all; a wide one reads as a broken egg rather than as an antique.
        /// </summary>
        private const float PORCELAIN_CRACK_WIDTH = 0.13f;

        /// <summary>
        /// How deep and wet the glaze looks. It is the figure to watch on a bright dome: a glaze reflection is
        /// a dielectric coat and not a mirror, so the metal's brightness-not-colour departure is probably not
        /// needed here — but a dark glaze under a bright sky is where a strong coat can wash a whole ball to
        /// sky colour, and that is the case to check before raising it.
        /// </summary>
        private const float PORCELAIN_GLAZE = 0.9f;

        /// <summary>
        /// How much of its own colour a porcelain ball radiates. Between the marble's and the vinyl's: a glaze
        /// carries a glow better than bare stone because the coat scatters it, but it has a bright specular of
        /// its own and does not need the emission to be seen.
        /// </summary>
        private const float PORCELAIN_EMISSION = 0.36f;

        /// <summary>
        /// How much light a porcelain ball carries through itself from a source behind it (#339) — the tell
        /// nobody mistakes, because a held-up teacup glows and no plastic does. About a third of
        /// <see cref="ICE_TRANSLUCENCY"/>: this is a dense fired body, not a scattering solid, and it goes
        /// through the <b>clay's</b> colour rather than the glaze's, because what the light crosses is the
        /// white body — a red cup lit from behind glows warm white and not red.
        /// </summary>
        private const float PORCELAIN_TRANSLUCENCY = 0.38f;

        /// <summary>
        /// The per-renderer figures that differ between the styles. Everything a ball IS — its colour, its
        /// heartbeat, its ripple, its dissolve, its occlusion — is the same in all of them and is set once in
        /// the constructor; what is set here is only what the surface does with light.
        /// <para>
        /// <b>One case per style, each setting what its own shading reads</b> (#304). It was two assignments
        /// against a <c>bool</c>, which pushed the bubble's three film figures at a vinyl renderer that has no
        /// use for them — harmless with two styles and the wrong shape for eight, where every style's dials
        /// would be pushed at every other style's technique on every switch.
        /// </para>
        /// </summary>
        private void ApplyStyle()
        {
            if (_renderers == null) return;

            foreach (InstancedModelRenderer renderer in _renderers)
            {
                renderer.Shading = ShadingOf(_style);

                switch (_style)
                {
                    case BallStyle.Bubble:
                        renderer.EmissiveStrength = BUBBLE_EMISSION;
                        renderer.BubbleFilmThickness = BUBBLE_FILM_THICKNESS;
                        renderer.BubbleTintStrength = BUBBLE_TINT;
                        renderer.BubbleBodyOpacity = BUBBLE_BODY_OPACITY;
                        break;

                    case BallStyle.Porcelain:
                        renderer.EmissiveStrength = PORCELAIN_EMISSION;
                        renderer.PorcelainCrackFrequency = PORCELAIN_CRACK_FREQUENCY;
                        renderer.PorcelainCrackWidth = PORCELAIN_CRACK_WIDTH;
                        renderer.PorcelainGlaze = PORCELAIN_GLAZE;
                        renderer.TranslucencyStrength = PORCELAIN_TRANSLUCENCY;
                        break;

                    case BallStyle.Lava:
                        renderer.EmissiveStrength = LAVA_EMISSION;
                        renderer.LavaSeamFrequency = LAVA_SEAM_FREQUENCY;
                        renderer.LavaSeamWidth = LAVA_SEAM_WIDTH;
                        renderer.LavaGlow = LAVA_GLOW;
                        break;

                    case BallStyle.Plasma:
                        renderer.EmissiveStrength = PLASMA_EMISSION;
                        renderer.PlasmaWarp = PLASMA_WARP;
                        renderer.PlasmaGlow = PLASMA_GLOW;
                        renderer.PlasmaSpeed = PLASMA_SPEED;
                        break;

                    case BallStyle.Gem:
                        renderer.EmissiveStrength = GEM_EMISSION;
                        renderer.GemFacetCount = GEM_FACET_COUNT;
                        renderer.GemFacetDepth = GEM_FACET_DEPTH;
                        renderer.GemAbsorption = GEM_ABSORPTION;
                        break;

                    case BallStyle.Ice:
                        renderer.EmissiveStrength = ICE_EMISSION;
                        renderer.TranslucencyStrength = ICE_TRANSLUCENCY;
                        renderer.IceCrackFrequency = ICE_CRACK_FREQUENCY;
                        renderer.IceCrackWidth = ICE_CRACK_WIDTH;
                        renderer.IceRim = ICE_RIM;
                        renderer.IcePlateContrast = ICE_PLATE_CONTRAST;
                        break;

                    case BallStyle.Metal:
                        renderer.EmissiveStrength = METAL_EMISSION;
                        renderer.MetalBrushFrequency = METAL_BRUSH_FREQUENCY;
                        renderer.MetalBrushDepth = METAL_BRUSH_DEPTH;
                        renderer.MetalReflectance = METAL_REFLECTANCE;
                        break;

                    case BallStyle.Wool:
                        renderer.EmissiveStrength = WOOL_EMISSION;
                        renderer.WoolStrandFrequency = WOOL_STRAND_FREQUENCY;
                        renderer.WoolStrandDepth = WOOL_STRAND_DEPTH;
                        renderer.WoolHalo = WOOL_HALO;
                        break;

                    case BallStyle.Marble:
                        renderer.EmissiveStrength = MARBLE_EMISSION;
                        renderer.MarbleVeinFrequency = MARBLE_VEIN_FREQUENCY;
                        renderer.MarbleVeinWarp = MARBLE_VEIN_WARP;
                        renderer.MarbleVeinContrast = MARBLE_VEIN_CONTRAST;
                        break;

                    case BallStyle.Beach:
                        renderer.EmissiveStrength = EMISSION;

                        //STATED, not inherited, and it is the ice that makes this necessary (#307). The
                        //translucency is a shared renderer property that the vinyl technique also reads, and
                        //the ice sets it to three times the skin's figure — so a set that had drawn ice and
                        //switched back would light every vinyl ball as a lantern until something else moved
                        //it. This is the same trap the shot trail's two callers paid for once.
                        renderer.TranslucencyStrength = TRANSLUCENCY;
                        break;
                }
            }
        }

        /// <summary>
        /// Which of the shader's ball techniques a style is drawn by. Two enums and a mapping rather than one
        /// enum, because they answer to different owners: <see cref="BallStyle"/> is what a level FILE names
        /// and cannot change without a format decision, while <see cref="BallShading"/> is what
        /// <c>InstancedModel.fx</c> was compiled with and lives in the game-agnostic library that cannot see
        /// the level format at all. They match one for one today and are not required to — two styles differing
        /// only in their dials would share one technique. Public for the colour cue's check that every style's
        /// shading has a cue program (#737).
        /// </summary>
        public static BallShading ShadingOf(BallStyle style) => style switch
        {
            BallStyle.Beach => BallShading.Vinyl,
            BallStyle.Bubble => BallShading.Bubble,
            BallStyle.Marble => BallShading.Marble,
            BallStyle.Wool => BallShading.Wool,
            BallStyle.Metal => BallShading.Metal,
            BallStyle.Ice => BallShading.Ice,
            BallStyle.Gem => BallShading.Gem,
            BallStyle.Plasma => BallShading.Plasma,
            BallStyle.Lava => BallShading.Lava,
            BallStyle.Porcelain => BallShading.Porcelain,

            //EXHAUSTIVE, AND IT THROWS RATHER THAN FALLING BACK, because the fallback here cost a whole
            //style once (#307): this read "_ => BallShading.Vinyl", the ice was added everywhere else and
            //never listed here, and it drew as a BEACH BALL. Nothing failed — the technique compiled, the
            //uniforms were pushed at a program that does not declare them, and the only symptom was that
            //changing the ice's figures changed nothing on screen, which reads as a shader that does not
            //work rather than as one that is never selected. #304 checks that every SHADING has a technique;
            //this is the same check one level up, for every STYLE having a shading.
            //
            //Throwing is safe where a fallback would not be: only ApplyStyle calls this, on a style CHANGE
            //and never per frame, and every value that reaches it is a real enum member — BallStyles.TryParse
            //cannot produce anything else — so an unmapped one is a programming error and not bad input.
            _ => throw new ArgumentOutOfRangeException(nameof(style), style,
                $"{nameof(BallStyle)}.{style} has no {nameof(BallShading)} beside it. Add one here and a "
                + "technique to InstancedModelRenderer's table, or the style draws as whatever this fell "
                + "back to and nothing reports it.")
        };
    }
}
