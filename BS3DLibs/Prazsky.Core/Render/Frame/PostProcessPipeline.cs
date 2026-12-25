using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Tools;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The frame's one exit from linear light, shared by all three executables (it existed line-for-line in
    /// each until #74): the supersampled HDR scene target the caller draws into, the five-level bloom
    /// pyramid (#69), and the tonemap resolve — box filter, glare add, exposure, the ACES curve, film grain,
    /// then the sRGB encode. The scene renders into <see cref="SceneTarget"/> in linear radiance and leaves
    /// it exactly once, in <see cref="Resolve"/>; everything drawn after that (overlays, HUD, gizmos) is in
    /// display space. The one optional stage is the <b>defocus</b> — the whole frame taken out of focus by a
    /// caller's amount, built on demand out of the very same target and mixed in by the resolve (see the
    /// DEFOCUS block below) — with one exemption: the <b>sharp foreground</b> layer, a second HDR target for
    /// the one object a caller wants presented over the softening frame rather than softened with it, and
    /// one extension the other way: the <b>overlay layer</b>, a display-space target for what a caller draws
    /// <i>after</i> the resolve and still wants softened with the frame (#438).
    /// <para>
    /// The look values are <c>required</c> on purpose: every one of them is a per-executable decision (the
    /// map editor runs a different glare threshold than the game shipped, the game alone toggles the lens
    /// flaws from Settings), and a pipeline silently running an unset uniform is exactly the black-screen
    /// class of bug the requirement makes uncompilable. Each setter writes its uniform immediately and the
    /// value persists on the effect — never re-sent per frame, per the caching discipline in
    /// BestPractices.md. Only the textures and texel sizes go out per <see cref="Resolve"/>, because the
    /// targets are recreated on every resize.
    /// </para>
    /// <para>
    /// The pipeline owns no content: the caller loads <c>Shaders/Tonemap</c> and <c>Shaders/Glare</c> from
    /// its own <c>ContentManager</c> (the libraries have no content pipeline — see CLAUDE.md) and hands the
    /// compiled effects in.
    /// </para>
    /// </summary>
    public sealed class PostProcessPipeline : IDisposable
    {
        //Half, quarter, eighth, sixteenth and a thirty-second of the back buffer: five levels reach a halo
        //about a quarter of the screen wide around a strong source, which is where a glow stops reading as
        //belonging to the thing that emits it.
        private const int BLOOM_LEVELS = 5;

        /// <summary>
        /// Only used when supersampling is off: multisampling antialiases geometry edges but not shading,
        /// and the balls' procedural relief is shading. Public because a host's device setup makes the same
        /// either/or call for its back buffer.
        /// </summary>
        public const int MSAA_SAMPLES = 8;

        //Being submerged has to read as being submerged, or the frame is the world unchanged with a water
        //plane cutting through it. Applied in linear light before the ACES curve, so the drowned scene rolls
        //through the same highlight response as everything above the surface: the frame is absorbed towards
        //a blue-green (red goes first, so it blues and dims) and the water's own in-scattered glow added,
        //both by the caller's amount. The colours are the pipeline's (they were identical in every copy);
        //how submerged the lens is stays scene knowledge the caller passes to Resolve.
        private static readonly Vector3 UNDERWATER_ABSORB = new(0.10f, 0.42f, 0.52f);
        private static readonly Vector3 UNDERWATER_INSCATTER = new(0.015f, 0.06f, 0.09f);

        //THE DEFOCUS: the whole frame taken out of focus by a caller's amount, for the moment a level ends and
        //for a pause over one (the game's result and pause screens, #178). It is the frame going soft rather
        //than the frame being dimmed, which is the point of it — the fireworks go on flaring and the camera
        //goes on swinging around the island, and the numbers over them are read against an arena that has
        //stopped competing for the eye.
        //
        //Everything about it is sized off the back buffer at a QUARTER per axis, and that divisor is the
        //whole trick: a tap's spacing there reaches four back-buffer pixels, so the thirteen-tap kernel in
        //Glare.fx spans a width no full-resolution blur could afford, and the bilinear upsample the tonemap's
        //read performs costs nothing on an image that is blurred anyway. The scene comes down to it in two
        //dual-filter steps rather than one, so each working texel is an average of the whole block it stands
        //for instead of a sparse sample of it.
        private const int DEFOCUS_DIVISOR = 4;

        //Peak spacing between the blur's taps, in working-resolution texels — so the reach at full effect is
        //6 taps * this * DEFOCUS_DIVISOR back-buffer pixels either side, and the sigma about a third of that.
        //Kept near one texel: the working image already averages a DEFOCUS_DIVISOR-wide block per texel, and
        //taps spread much wider than what each of them covers would show as separate ghosts of a bright point
        //rather than as one smooth spread of it.
        private const float DEFOCUS_MAX_STEP = 1.4f;

        //How far into the ramp the blurred copy has fully taken over. It is deliberately EARLY: a mix held at
        //a middling value is the sharp frame and its own blur visible at once, which reads as a double
        //exposure, so the crossfade is got out of the way while the blur is still narrow and the rest of the
        //ramp is the radius growing — one image going soft, which is what a lens does.
        private const float DEFOCUS_MIX_IN = 0.3f;

        private readonly GraphicsDevice _device;
        private readonly Effect _tonemapEffect;
        private readonly Effect _glareEffect;

        /// <summary>
        /// The scene renders into this instead of the back buffer, and always does: it is where linear
        /// radiance lives. A half-float format because linear light is open-ended — a lit highlight is
        /// genuinely several times brighter than white, and an 8-bit target would clip it flat before the
        /// tonemap curve ever got a chance to roll it off.
        /// </summary>
        private RenderTarget2D _sceneTarget;

        //The bloom pyramid (#69): the bright pass lands in the half-resolution head, is downsampled to the
        //foot and accumulated back up with additive tent upsamples — the wide soft halo that replaced the
        //six-armed streak star.
        private RenderTarget2D[] _bloomChain;

        //The defocus's four targets, all in linear radiance like the scene they hold: the halfway step down,
        //the working copy at DEFOCUS_DIVISOR, and the two halves of the separable blur over it. Created
        //LAZILY (see EnsureDefocusChain) — the effect is one executable's, and the two that never ask for it
        //never pay the memory.
        private RenderTarget2D _defocusHalf, _defocusSmall, _defocusAcross, _defocusBlurred;

        //THE SHARP FOREGROUND: a second HDR layer the defocus cannot reach (#225). The game's result page
        //presents the won cup over an arena the defocus is melting into bokeh, and the cup is the thing
        //being watched — so it draws here instead of into the scene, the blur is built from a scene that
        //does not contain it (no blurred ghost standing behind the sharp cup), and
        // <see cref="CompositeForeground"/> tonemaps it onto the resolved frame after the fact, through the
        //same exposure, curve and grain. Created as LAZILY as the defocus chain, and for the same reason:
        //only one executable's one page ever shows it.
        private RenderTarget2D _foregroundTarget;

        //THE REFRACTION LAYER (#426): where a presented piece of glass bends the eye, drawn beside the foreground layer
        //and read by the same composite. As lazy as the foreground target, and for the same reason.
        private RenderTarget2D _refractionTarget;

        //THE GRAB (#541): a copy of the scene target as drawn so far, for a pane of glass INSIDE the scene to bend -
        //see GrabScene - and, a strip of it, for the outback's heat shimmer to read (GrabSceneFar, #1135). The back
        //buffer's size, linear radiance, no depth. As lazy as the layers above: only those two ask for it.
        private RenderTarget2D _grabTarget;

        //THE OVERLAY LAYER (#438): the foreground's opposite. A display-space layer the caller draws AFTER the
        //frame has left linear light — the game's in-play HUD and its crosshair — held in a transparent
        //target of its own so it can be taken OUT of focus with the frame under a page's blur, rather than
        //staying pixel-sharp over an arena that has gone soft. It goes down through the defocus's own two
        //kernels, borrowing the chain's scratch targets (the halfway step, the working copy and the across
        //pass), and keeps only its blurred result in a target of its own: the scene's blur is rebuilt on
        //every frame the resolve reads it and would overwrite a shared one. CompositeOverlay then lerps the
        //sharp layer into the blurred one over the resolved frame, premultiplied like the foreground's
        //composite. As lazy as that layer, and for the same reason: one executable's one page asks for it.
        private RenderTarget2D _overlayTarget, _overlayBlurred;

        private VertexBuffer _fullScreenQuad;

        //THE MOTION BLUR (#402): null until an executable enables it — only the Game does. When a frame has opened its
        //velocity pass, the resolve runs the reconstruction first and every read of the scene below (the defocus,
        //the glare, the tonemap) takes the blurred frame instead: back-buffer sized and already box-filtered, so
        //the tonemap reads it at a supersample factor of one. See MotionBlur.
        private MotionBlur _motionBlur;

        //Whether this frame's resolve read the motion-blurred frame rather than the scene target — which is what the
        //foreground composite has to know, since it samples with whatever the resolve last told the tonemap.
        private bool _resolvedFromMotion;

        //Cached in the constructor: the resolve runs every frame and the by-name indexer looks the name up
        //on every call. Values that never change after startup are set once through the
        //properties below and never touched again; the textures and texel sizes still go out per frame
        //through these references, because the render targets are recreated on every resize.
        private readonly EffectTechnique _glareBrightPassTechnique, _glareBrightPassSkyTechnique;
        private readonly EffectTechnique _bloomDownTechnique;
        private readonly EffectTechnique _bloomUpTechnique;
        private readonly EffectTechnique _defocusBlurTechnique;
        private readonly EffectTechnique _overlayCompositeTechnique;
        private readonly EffectTechnique _tonemapTechnique;
        private readonly EffectTechnique _foregroundCompositeTechnique;
        private readonly EffectTechnique _sceneGrabTechnique;
        private readonly EffectTechnique _sceneGrabFarTechnique;
        private readonly EffectParameter _glareSourceTextureParam;
        private readonly EffectParameter _glareSourceTexelSizeParam;
        private readonly EffectParameter _glareThresholdParam;
        private readonly EffectParameter _blurStepParam;
        private readonly EffectParameter _glareOverlayTextureParam;
        private readonly EffectParameter _glareOverlayMixParam;
        private readonly EffectParameter _tonemapDefocusTextureParam;
        private readonly EffectParameter _tonemapDefocusAmountParam;
        private readonly EffectParameter _tonemapDefocusFocusParam;
        private readonly EffectParameter _tonemapForegroundTextureParam;
        private readonly EffectParameter _tonemapRefractionTextureParam;
        private readonly EffectParameter _tonemapRefractionEnabledParam;
        private readonly EffectParameter _tonemapGlareTextureParam;
        private readonly EffectParameter _tonemapGlareIntensityParam;
        private readonly EffectParameter _tonemapSceneTextureParam;
        private readonly EffectParameter _tonemapSourceTexelSizeParam;
        private readonly EffectParameter _tonemapMagnifyParam;
        private readonly EffectParameter _tonemapSupersampleFactorParam;
        private readonly EffectParameter _tonemapExposureParam;
        private readonly EffectParameter _tonemapAberrationParam;
        private readonly EffectParameter _tonemapGrainStrengthParam;
        private readonly EffectParameter _tonemapGrainSeedParam;
        private readonly EffectParameter _tonemapOutputSizeParam;
        private readonly EffectParameter _tonemapUnderwaterAmountParam;
        private readonly EffectParameter _tonemapDisplayReferredParam;
        private readonly EffectParameter _tonemapTitleVeilParam;
        private readonly EffectParameter _tonemapTitleVeilColourParam;
        private readonly EffectParameter _tonemapTitleVeilShapeParam;

        private float _glareThreshold;
        private float _glareIntensity;
        private float _exposure;
        private float _chromaticAberration;
        private float _filmGrain;
        private int _supersampleFactor = 1;

        //How many samples the targets below ssaa 2 carry, and what the scene target was last built with —
        //EnsureTarget compares both, so a change of samples alone rebuilds it. See MsaaSamples.
        private int _msaaSamples = GraphicsSupport.MultiSamples(MSAA_SAMPLES);
        private int _sceneTargetMsaa = -1;

        //#298 PROBE: the fraction of the back buffer the scene target is, below 1. See RenderScale.
        private float _renderScale = 1f;

        //The player's resolution (#801): the size the 3D is drawn at before the supersample factor, Zero for the back
        //buffer's own. See RenderSize.
        private Point _renderSize;

        //What the tonemap was last told the defocus mix is. Held so the uniform is written on the frames it
        //actually moves, per the caching discipline in BestPractices.md: a frame with no blur up — most of
        //play — sends nothing, and a held precise aim (#214, the one in-play caller) settles at its peak and
        //stops writing too; only the eases in between move it. The starting value is the zero the
        //constructor sends.
        private float _defocusMix;

        //And what it was last told the focus shape is (see Resolve's defocusFocus), held for the same reason:
        //the figure moves only when the frame's answerer changes — a page's whole-frame blur against precise
        //aim's periphery-only one — which is a handful of frames per session.
        private float _defocusFocus;

        //The composites' blend: the foreground layer rides PREMULTIPLIED alpha (an opaque write's colour is
        //its full colour whatever partial coverage antialiasing left the sample), so covering the frame is
        //source as-is plus destination by what the coverage has not taken. The overlay layer (#438) rides
        //the same, being drawn by SpriteBatch's own AlphaBlend, which is this very blend. Static rather
        //than per frame, like every state object here — see BestPractices.md.
        private static readonly BlendState PremultipliedLayerBlend = new()
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.InverseSourceAlpha,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.InverseSourceAlpha
        };

        public PostProcessPipeline(GraphicsDevice device, Effect tonemapEffect, Effect glareEffect)
        {
            _device = device;
            _tonemapEffect = tonemapEffect;
            _glareEffect = glareEffect;

            _glareBrightPassTechnique = glareEffect.Techniques["BrightPass"];
            _glareBrightPassSkyTechnique = glareEffect.Techniques["BrightPassSky"];
            _bloomDownTechnique = glareEffect.Techniques["BloomDown"];
            _bloomUpTechnique = glareEffect.Techniques["BloomUp"];
            _defocusBlurTechnique = glareEffect.Techniques["DefocusBlur"];
            _overlayCompositeTechnique = glareEffect.Techniques["OverlayComposite"];
            _tonemapTechnique = tonemapEffect.Techniques["Tonemap"];
            _foregroundCompositeTechnique = tonemapEffect.Techniques["ForegroundComposite"];
            _sceneGrabTechnique = tonemapEffect.Techniques["SceneGrab"];
            _sceneGrabFarTechnique = tonemapEffect.Techniques["SceneGrabFar"];
            _glareSourceTextureParam = glareEffect.Parameters["SourceTexture"];
            _glareSourceTexelSizeParam = glareEffect.Parameters["SourceTexelSize"];
            _glareThresholdParam = glareEffect.Parameters["GlareThreshold"];
            _blurStepParam = glareEffect.Parameters["BlurStep"];
            _glareOverlayTextureParam = glareEffect.Parameters["OverlayTexture"];
            _glareOverlayMixParam = glareEffect.Parameters["OverlayMix"];
            _tonemapDefocusTextureParam = tonemapEffect.Parameters["DefocusTexture"];
            _tonemapDefocusAmountParam = tonemapEffect.Parameters["DefocusAmount"];
            _tonemapDefocusFocusParam = tonemapEffect.Parameters["DefocusFocus"];
            _tonemapForegroundTextureParam = tonemapEffect.Parameters["ForegroundTexture"];
            _tonemapRefractionTextureParam = tonemapEffect.Parameters["RefractionTexture"];
            _tonemapRefractionEnabledParam = tonemapEffect.Parameters["RefractionEnabled"];
            _tonemapGlareTextureParam = tonemapEffect.Parameters["GlareTexture"];
            _tonemapGlareIntensityParam = tonemapEffect.Parameters["GlareIntensity"];
            _tonemapSceneTextureParam = tonemapEffect.Parameters["SceneTexture"];
            _tonemapSourceTexelSizeParam = tonemapEffect.Parameters["SourceTexelSize"];
            _tonemapMagnifyParam = tonemapEffect.Parameters["MagnifyScene"];
            _tonemapSupersampleFactorParam = tonemapEffect.Parameters["SupersampleFactor"];
            _tonemapExposureParam = tonemapEffect.Parameters["Exposure"];
            _tonemapAberrationParam = tonemapEffect.Parameters["ChromaticAberration"];
            _tonemapGrainStrengthParam = tonemapEffect.Parameters["GrainStrength"];
            _tonemapGrainSeedParam = tonemapEffect.Parameters["GrainSeed"];
            _tonemapOutputSizeParam = tonemapEffect.Parameters["OutputSize"];
            _tonemapUnderwaterAmountParam = tonemapEffect.Parameters["UnderwaterAmount"];
            _tonemapDisplayReferredParam = tonemapEffect.Parameters["DisplayReferred"];
            _tonemapDisplayReferredParam.SetValue(0f);
            _tonemapTitleVeilParam = tonemapEffect.Parameters["TitleVeil"];
            _tonemapTitleVeilColourParam = tonemapEffect.Parameters["TitleVeilColour"];
            _tonemapTitleVeilShapeParam = tonemapEffect.Parameters["TitleVeilShape"];
            _tonemapTitleVeilColourParam.SetValue(Vector4.Zero);

            //Constant for the run in every executable; the per-frame amount starts at "not submerged"
            tonemapEffect.Parameters["UnderwaterAbsorb"].SetValue(UNDERWATER_ABSORB);
            tonemapEffect.Parameters["UnderwaterInscatter"].SetValue(UNDERWATER_INSCATTER);
            _tonemapUnderwaterAmountParam.SetValue(0f);

            //And the defocus starts off, whole-frame shaped. Stated rather than assumed: an unwritten uniform
            //is whatever the compiled constant buffer happens to hold, and the one it gates is a texture that
            //does not exist yet — the chain is not built until something first asks to blur.
            _tonemapDefocusAmountParam.SetValue(0f);
            _tonemapDefocusFocusParam.SetValue(0f);

            CreateFullScreenQuad();
        }

        /// <summary>
        /// Radiance a pixel has to exceed before it starts to glare. A per-executable taste decision — see
        /// the constant each one passes, and docs/scenes.md for the per-element discipline against it.
        /// </summary>
        public required float GlareThreshold
        {
            get => _glareThreshold;
            set { _glareThreshold = value; _glareThresholdParam.SetValue(value); }
        }

        /// <summary>
        /// How much of the bloom is added back. The pyramid ACCUMULATES on the way up — the half-resolution
        /// head ends carrying its own tight halo plus every wider level's — so the same subjective glow sits
        /// at a far lower intensity than a single-pass glare needs.
        /// </summary>
        public required float GlareIntensity
        {
            get => _glareIntensity;
            set { _glareIntensity = value; _tonemapGlareIntensityParam.SetValue(value); }
        }

        /// <summary>
        /// The exposure the scenes' look was tuned at (#711), one figure for all three executables - each used to
        /// hold its own copy. Chosen so the daylight domes land at roughly the brightness the gamma-space renderer
        /// used to show; it is a starting point for a rig that was lit by eye in the wrong space, not a photometric
        /// value. <b>It is not "neutral" or "off"</b> (1.0 would be a slightly darker picture than the one the game
        /// was made to show), so a player-facing dial states a setting as a share of this: the Game's Brightness row
        /// reads 100 % here and scales it, the way the volume rows scale the authored mix.
        /// </summary>
        public const float DEFAULT_EXPOSURE = 1.1f;

        /// <summary>Linear scale applied before the tonemap curve — the renderer's shutter speed.</summary>
        public required float Exposure
        {
            get => _exposure;
            set { _exposure = value; _tonemapExposureParam.SetValue(value); }
        }

        /// <summary>
        /// Peak red/blue displacement at the frame corners, as a fraction of the frame; the shader grows it
        /// quadratically from zero at the centre. Zero skips the shader's whole branch, so off costs nothing.
        /// </summary>
        public required float ChromaticAberration
        {
            get => _chromaticAberration;
            set { _chromaticAberration = value; _tonemapAberrationParam.SetValue(value); }
        }

        /// <summary>
        /// Peak film-grain modulation at 50% grey, applied after the tonemap curve and before the sRGB
        /// encode — texture on the print, never sensor noise. Zero skips the shader's branch.
        /// </summary>
        public required float FilmGrain
        {
            get => _filmGrain;
            set { _filmGrain = value; _tonemapGrainStrengthParam.SetValue(value); }
        }

        /// <summary>
        /// Whether this frame's scene holds a <b>display-referred layer</b> (#929): pixels written with a negative
        /// alpha, whose colour is already the picture and which the resolve lays over the mapped frame without the
        /// curve, the exposure, the grain or the colour fringe (Tonemap.fx, <c>DisplayReferred</c>). The Game's 3D
        /// wordmark (every tier but the Potato path's) is the one writer, and its host states this every frame before the resolve:
        /// false skips the alpha read, so a frame that drew no such layer pays nothing for it.
        /// </summary>
        public bool DisplayReferredLayer
        {
            get => _displayReferredLayer;
            set
            {
                if (_displayReferredLayer == value) return;

                _displayReferredLayer = value;
                _tonemapDisplayReferredParam.SetValue(value ? 1f : 0f);
            }
        }

        private bool _displayReferredLayer;

        /// <summary>
        /// The veil this frame's resolve lays over the mapped frame, under the display-referred layer (#1376; Tonemap.fx,
        /// <c>TitleVeil</c>): the Game's soft violet backdrop behind its 3D title, which states it every frame it draws the
        /// title and the default (no veil) every other. A zero strength skips the shader's branch.
        /// </summary>
        public ScreenVeil TitleVeil
        {
            get => _titleVeil;
            set
            {
                if (value == _titleVeil) return;

                _titleVeil = value;
                if (value.Strength <= 0f || value.Shape == null)
                {
                    _tonemapTitleVeilColourParam.SetValue(Vector4.Zero);
                    return;
                }

                _tonemapTitleVeilParam.SetValue(new Vector4(value.Centre,
                    1f / MathF.Max(value.Radius.X, 1e-4f), 1f / MathF.Max(value.Radius.Y, 1e-4f)));
                _tonemapTitleVeilShapeParam.SetValue(value.Shape);
                _tonemapTitleVeilColourParam.SetValue(new Vector4(ColorSpace.SrgbToLinear(value.Colour), value.Strength));
            }
        }

        private ScreenVeil _titleVeil;

        /// <summary>
        /// The scene renders into a target this many times larger per axis and is box-filtered down on the
        /// way to the back buffer; the tonemap has to be told how many samples its filter averages, and the
        /// scene target's size is derived from it — so the setter is what makes <see cref="EnsureTarget"/>
        /// recreate the target rather than recognize it as the one already there.
        /// </summary>
        public required int SupersampleFactor
        {
            get => _supersampleFactor;
            set
            {
                _supersampleFactor = Math.Clamp(value, 1, 4);
                _tonemapSupersampleFactorParam.SetValue(_supersampleFactor);
                EnsureTarget();
            }
        }

        /// <summary>
        /// The size the 3D is drawn at before <see cref="SupersampleFactor"/> (#801): the Game's Resolution row, which the
        /// player sets below the display's own, the scene target then being this size times the factor and the resolve
        /// scaling it to the back buffer. <see cref="Point.Zero"/>, or anything not smaller than the back buffer, is the
        /// back buffer's own, exactly as before it existed.
        /// <para>
        /// <b>The player's own choice, and only that.</b> #298 shut the lever below for the tiers and the adaptive probe,
        /// and that stands: a tier lowers what is drawn, never how many pixels. What the owner opened (#801) is a row the
        /// player sets, every rung at the display's own aspect so nothing is stretched. The bloom, the defocus, the motion
        /// blur, the grab and the foreground layers keep the back buffer's size: the cup composited over a scaled scene is
        /// as sharp as it ever was, and the menus and the HUD are drawn after all of it at the display's own resolution.
        /// </para>
        /// <para>
        /// Ahead of <see cref="RenderScale"/>, which stays the Testbed's instrument and applies only while this is unset.
        /// Setting it recreates the target.
        /// </para>
        /// </summary>
        public Point RenderSize
        {
            get => _renderSize;
            set
            {
                if (value == _renderSize) return;

                _renderSize = value;
                EnsureTarget();
            }
        }

        /// <summary>
        /// The fraction of the back buffer the scene target is — <b>1 (native) unless a caller says
        /// otherwise</b>, and only meaningful at <see cref="SupersampleFactor"/> 1: above it the two would be
        /// fighting over the same dimension, so the factor wins and this is ignored.
        /// <para>
        /// It is the other half of #298's question, and the <b>only</b> lever that reaches the cavern and the
        /// dream. Those two shade a backdrop the size of the <i>back buffer</i> and scale it up (#155), which
        /// is why supersampling barely moves them — but that path only runs above <c>ssaa</c> 1, so below
        /// native they draw straight into the smaller target like every other scene and the pass shrinks with
        /// it. Everything else in the frame shrinks too: the whole scene, the arena, the cluster and the gun.
        /// </para>
        /// <para>
        /// The resolve is then <b>magnifying rather than averaging</b>, so it takes one bilinear tap instead of
        /// the box filter — see <c>MagnifyScene</c> in <c>Tonemap.fx</c>. The bloom chain is unaffected, being
        /// sized off the back buffer already; so is the sharp foreground layer, deliberately — a cup drawn at
        /// full size over a magnified scene is the one thing this must not soften, and the composite reads its
        /// coverage at the output's own resolution either way.
        /// </para>
        /// <para>
        /// <b>⚠ IT MUST NEVER REACH A QUALITY TIER, AND THAT IS THE OWNER'S STANDING RULING (#298,
        /// 2026-08-28), not a preference to be re-argued with a better figure.</b> The scene is always drawn
        /// at the display's native resolution; <b>a tier lowers what is drawn, never how many pixels it is
        /// drawn into</b> — highlights and suchlike may go, resolution may not. The ruling was given with the
        /// measurement already in hand and against it: this is by a distance the cheapest lever the frame has
        /// (0.85× saved 0.59–1.05 ms across four scenes on the reference desktop, and it is the only thing
        /// that moved the cavern at all), and it is refused anyway, because a magnified frame looks ugly and
        /// no frame rate buys that back. Do not read the numbers in <c>docs/game-shell.md</c> as a case for
        /// it; they are the record of a lever that was priced and turned down. The player's own Resolution row
        /// (#801) is not this lever and does not reopen it for a tier: see <see cref="RenderSize"/>.
        /// </para>
        /// <para>
        /// What it is still good for is <b>measurement</b>, which is why it survives at all: it is the clean
        /// way to ask whether a pass is pixel-bound, downwards, where <see cref="SupersampleFactor"/> can only
        /// ask upwards — and the two agreed to 0.02 ms where they overlap. Setting it recreates the target, so
        /// it is a load-time or A/B lever and not a per-frame one. Note the direction: supersampling ABOVE
        /// native is a perfectly good tier entry and <c>High</c> carries one; it is only below 1× that is shut.
        /// </para>
        /// </summary>
        public float RenderScale
        {
            get => _renderScale;
            set
            {
                float wanted = Math.Clamp(value, 0.25f, 1f);
                if (wanted == _renderScale) return;

                _renderScale = wanted;
                EnsureTarget();
            }
        }

        /// <summary>
        /// How many multisample samples the scene target carries <b>when supersampling is off</b> —
        /// <see cref="MSAA_SAMPLES"/> unless a caller says otherwise. Above 1× it is ignored, the supersample
        /// resolve already averaging geometry edges; see <see cref="EnsureTarget"/>.
        /// <para>
        /// It exists to be <b>measured</b> (#298). The quality ladder's rungs below <c>High</c> both run at
        /// <c>ssaa</c> 1, so both carry the full eight samples, and on a weak GPU that is bandwidth nobody has
        /// ever priced — the one candidate for the hole between <c>Low</c> and <c>Medium</c> that reaches all
        /// sixteen scenes without changing what is shaded. Nothing in a tier reads this yet: until the figure
        /// exists on the class of machine the ladder is for, wiring it into <c>QualityPreset</c> would be
        /// tuning against no measurement, which is the fault #298 was opened on.
        /// </para>
        /// <para>
        /// Zero means no multisampling at all. Setting it recreates both targets, so it is a load-time or
        /// A/B lever and not a per-frame one.
        /// </para>
        /// </summary>
        public int MsaaSamples
        {
            get => _msaaSamples;
            set
            {
                int wanted = GraphicsSupport.MultiSamples(Math.Clamp(value, 0, 8));
                if (wanted == _msaaSamples) return;

                _msaaSamples = wanted;

                //The foreground layer is built lazily by its own getter, so dropping it is enough; the scene
                //target is rebuilt by EnsureTarget, which compares the sample count as well as the size.
                _foregroundTarget?.Dispose();
                _foregroundTarget = null;
                _refractionTarget?.Dispose();
                _refractionTarget = null;

                EnsureTarget();
            }
        }

        /// <summary>The linear-radiance HDR target the caller binds and draws the whole scene into.</summary>
        public RenderTarget2D SceneTarget => _sceneTarget;

        /// <summary>
        /// Lets go of the foreground and refraction layers (#591). Each is the back buffer times the supersampling
        /// with its own depth buffer — about 398 MB apiece at 4K on High and Ultra — and both are built lazily on the
        /// first result page, so without this they stayed allocated for the rest of the session, on the very tiers
        /// most likely to run on an 8 GB card. The getters rebuild them the next time a page presents something.
        /// </summary>
        public void ReleasePresentationLayers()
        {
            _foregroundTarget?.Dispose();
            _foregroundTarget = null;
            _refractionTarget?.Dispose();
            _refractionTarget = null;
        }

        /// <summary>
        /// The sharp foreground layer's own HDR target (see the SHARP FOREGROUND block at the top): the
        /// caller binds it, clears it transparent and draws the one object the defocus must not take.
        /// Configured exactly like the scene's own target — supersampled or multisampled by the same rule,
        /// so the object's edges come out as antialiased as they were inside the HDR pass, and the
        /// composite's box filter reads them the same way — and as lazy about existing: the getter builds it
        /// on first use and carries a resize the same way <see cref="EnsureDefocusChain"/> does, so the
        /// executables that never present one never allocate it.
        /// </summary>
        public RenderTarget2D ForegroundTarget
        {
            get
            {
                int width = _device.PresentationParameters.BackBufferWidth * _supersampleFactor;
                int height = _device.PresentationParameters.BackBufferHeight * _supersampleFactor;

                //The minimized-window guard is EnsureTarget's own reasoning: a zero-sized target is a
                //device error, and the restore path asks again anyway.
                if (width <= 0 || height <= 0) return _foregroundTarget;

                if (_foregroundTarget == null || _foregroundTarget.Width != width || _foregroundTarget.Height != height)
                {
                    _foregroundTarget?.Dispose();

                    //MSAA with supersampling off and none with it on, exactly as the scene target: the
                    //layer's silhouette is the one thing the composite's coverage read has to get right,
                    //and the rule's whole point is that geometry edges stay antialiased either way.
                    _foregroundTarget = new RenderTarget2D(_device, width, height, false, SurfaceFormat.HdrBlendable,
                        DepthFormat.Depth24Stencil8, _supersampleFactor > 1 ? 0 : _msaaSamples, RenderTargetUsage.DiscardContents);
                }

                return _foregroundTarget;
            }
        }

        /// <summary>
        /// (Re)creates the scene target and the bloom chain when their dimensions no longer match the back
        /// buffer × <see cref="SupersampleFactor"/>. Call from every path that resizes the back buffer —
        /// load, resize, fullscreen switch — the early-out makes redundant calls free.
        /// </summary>
        public void EnsureTarget()
        {
            //A minimized window can report a zero back buffer; a zero-sized target is a device error, and
            //the restore path calls back here anyway (the map editor's copy learned this first). Tested on
            //the BUFFER rather than on the scaled size below, or the floor that keeps a fractional scale off
            //zero would answer a minimized window with a 1x1 target instead of leaving it alone.
            int bufferWidth = _device.PresentationParameters.BackBufferWidth;
            int bufferHeight = _device.PresentationParameters.BackBufferHeight;

            if (bufferWidth <= 0 || bufferHeight <= 0) return;

            //#298 PROBE: below native the target is a FRACTION of the back buffer, and the two dials cannot
            //both hold — a supersampled target is already larger than the buffer, so the factor wins and the
            //scale is ignored above 1. Floored at one pixel, since a scale on a narrow window can round an
            //axis to zero on its own.
            //#801: the player's resolution, when it is below the buffer, is the base the factor multiplies, and the probe's
            //scale is not consulted - the Testbed's instrument and the player's row are never asked for at once
            bool sized = _renderSize.X > 0 && _renderSize.Y > 0
                && (_renderSize.X < bufferWidth || _renderSize.Y < bufferHeight);
            int baseWidth = sized ? Math.Min(_renderSize.X, bufferWidth) : bufferWidth;
            int baseHeight = sized ? Math.Min(_renderSize.Y, bufferHeight) : bufferHeight;

            int width = _supersampleFactor > 1
                ? baseWidth * _supersampleFactor
                : sized ? baseWidth : Math.Max(1, (int)MathF.Round(bufferWidth * _renderScale));

            int height = _supersampleFactor > 1
                ? baseHeight * _supersampleFactor
                : sized ? baseHeight : Math.Max(1, (int)MathF.Round(bufferHeight * _renderScale));

            //The sample count is part of what the target IS, so it is compared beside the size — a change of
            //samples alone (MsaaSamples) has to rebuild a target whose dimensions have not moved.
            int samples = _supersampleFactor > 1 ? 0 : _msaaSamples;

            if (_sceneTarget != null && _sceneTarget.Width == width && _sceneTarget.Height == height
                && _sceneTargetMsaa == samples) return;

            _sceneTarget?.Dispose();

            //Supersampling already averages its samples per output pixel, geometry edges included, so MSAA
            //only earns its memory with supersampling off — which is exactly the ssaa=1 path this used to
            //leave with no antialiasing of any kind, on the setting a weak machine reaches for first. It
            //goes on the scene target, never the back buffer: nothing but one resolved quad ever reaches
            //that.
            //PRESERVED rather than discarded since #541: binding a DiscardContents target clears it (MonoGame's whole
            //implementation of discard), and two passes leave the scene target mid-frame and come back to it with
            //everything still in it - GrabScene for the ceiling's glass and GrabSceneFar for the outback's heat shimmer
            //(#1135), both in one frame when the plate is in view over the outback at High. The bloom chain below is
            //preserved for its own reason (#565), and the grab target on the desktop for the shimmer's strip (GrabTarget).
            //Each executable clears this target itself as it binds it, so nothing ever relied on the implicit clear.
            _sceneTarget = new RenderTarget2D(_device, width, height, false, SurfaceFormat.HdrBlendable,
                DepthFormat.Depth24Stencil8, samples, RenderTargetUsage.PreserveContents);

            _sceneTargetMsaa = samples;

            //Sized off the back buffer, not the supersampled target: the glare is blurred anyway, so the
            //extra samples buy nothing and would only cost fill rate to produce. Level zero is HALF the
            //back buffer and each level halves again — about a third of a back buffer of HDR memory in all.
            if (_bloomChain != null) foreach (RenderTarget2D level in _bloomChain) level?.Dispose();

            _bloomChain = new RenderTarget2D[BLOOM_LEVELS];
            for (int i = 0; i < BLOOM_LEVELS; i++)
            {
                int levelWidth = Math.Max(_device.PresentationParameters.BackBufferWidth >> (i + 1), 1);
                int levelHeight = Math.Max(_device.PresentationParameters.BackBufferHeight >> (i + 1), 1);
                //⚠ PreserveContents, or the pyramid does not accumulate (#565). MonoGame clears a DiscardContents
                //target every time it is bound, and the way back up binds each level a SECOND time to add the
                //wider halo onto what the way down left there - so from #69 until #565 each level was wiped
                //first and the tonemap read only the foot, a thirty-second of the frame upsampled four times:
                //no tight halo round anything, and the trophy's glints fed into the head thrown away.
                _bloomChain[i] = new RenderTarget2D(_device, levelWidth, levelHeight, false, SurfaceFormat.HdrBlendable,
                    DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            }
        }

        /// <summary>
        /// Box-filters the supersampled HDR scene onto the back buffer, tonemaps it from linear radiance
        /// into display range and encodes it to sRGB — the frame's one and only exit from linear light. Runs
        /// the glare first, by construction, because the bright pass reads the scene target and has to
        /// happen before the back buffer is bound. Leaves the back buffer bound with
        /// <see cref="BlendState.Opaque"/>, <see cref="DepthStencilState.None"/> and
        /// <see cref="RasterizerState.CullNone"/> — callers drawing 3D after the resolve restate their own
        /// states, exactly as they did when this lived in each executable.
        /// </summary>
        /// <param name="clockSeconds">A wall clock for the film grain's per-frame re-roll. The modulo keeps
        /// the seed small: the shader takes its fraction, and a float that has grown for an hour has little
        /// left to give.</param>
        /// <param name="underwaterAmount">How submerged the lens is, 0–1; zero is a no-op in the shader.
        /// Scene knowledge (which scene has water, where its surface is) stays with the caller.</param>
        /// <param name="defocusAmount">How far the frame has gone out of focus, 0–1; zero is a no-op in the
        /// shader and skips the blur's passes entirely, so a frame that is not blurring pays nothing. Whose
        /// moment it is and how it is timed stays with the caller — see the DEFOCUS block at the top.</param>
        /// <param name="defocusFocus">How much the blur is bent into a lens instead of a wash, 0–1: at 0 the
        /// whole frame takes <paramref name="defocusAmount"/> alike (the result page and the pause), at 1 the
        /// mix is zero dead centre and grows with the square of the distance out to the frame's edge —
        /// precise aim's shape (#214), which softens the gun's near body and the sky while the aimed cluster
        /// and its landing ghost stay perfectly registered. Which shape a moment wants belongs to the caller,
        /// like the amount itself; meaningless while the amount is zero.</param>
        /// <param name="foreground">The sharp foreground layer this frame's <see cref="ForegroundTarget"/>
        /// holds, or null when nothing is being presented. Not the defocus's business — the layer is never
        /// in the scene the blur reads — but the glare's: the pass below feeds the layer's own bright pass
        /// into the bloom pyramid, so the object keeps the glints it was lit for. Null, which is every
        /// frame of every executable but one page of the game's, skips it and costs nothing.</param>
        public void Resolve(float clockSeconds, float underwaterAmount, float defocusAmount, float defocusFocus = 0f, Texture2D foreground = null)
        {
            //The scene as it is complete, before anything reads it (nancheck, #1252)
            NonFiniteCheck?.LookAtScene(_sceneTarget);

            //The motion blur first, when a velocity pass was opened this frame (#402): everything below reads the
            //frame it returns instead of the scene target — the defocus blurs the blurred frame, the glare blooms
            //the smeared highlights, and the tonemap resolves it. Null, which is every frame of the two executables
            //that never enable it and every frame the Game opens no pass, leaves the resolve exactly as it was.
            Texture2D blurred = _motionBlur?.Reconstruct(_sceneTarget);
            Texture2D source = blurred ?? _sceneTarget;
            _resolvedFromMotion = blurred != null;

            //Before the glare, though either order would do: both read the scene target and neither writes
            //the other's, and all that is required of both is that they run while the back buffer is still
            //unbound. The glare is left to go last so it is the pass that leaves the states the resolve wants.
            if (defocusAmount > 0f) DrawDefocus(defocusAmount, source);

            DrawGlare(foreground, source);

            _device.SetRenderTarget(null);
            NonFiniteCheck?.LookAtGlare(_bloomChain[0]);

            //The constants (exposure, glare intensity, supersample factor, the underwater colours) were set
            //once through the properties and persist on the effect; only what can change goes out per frame
            _tonemapGlareTextureParam.SetValue(_bloomChain[0]);
            _tonemapSceneTextureParam.SetValue(source);
            _tonemapSourceTexelSizeParam.SetValue(new Vector2(1f / source.Width, 1f / source.Height));

            //The motion-blurred frame is the back buffer's own size and already box-filtered, so the tonemap reads it
            //one texel a pixel; put back straight after the draw below, since the scene grab and the next frame's
            //resolve read the scene target by the factor as set
            if (_resolvedFromMotion) _tonemapSupersampleFactorParam.SetValue(1);

            //Whether the resolve takes one bilinear tap rather than the box (#298's probe, #801's resolution): whenever the
            //scene is not exactly the back buffer times the factor it is read at, there is no whole block of texels under
            //an output pixel to average. Read off the TARGET, so it is true of what was actually built - a rounded scale
            //on an odd window can leave the two the same size, and a box filter is right whenever they are. Written per
            //resolve like the texel size above and for the same reason: both follow a target any resize recreates.
            _tonemapMagnifyParam.SetValue(ScaledScene(source, _resolvedFromMotion ? 1 : _supersampleFactor));

            //The grain re-rolls every frame and lands one grain per OUTPUT pixel, so the seed and the
            //back-buffer size go out here
            _tonemapGrainSeedParam.SetValue(clockSeconds % 64f);
            _tonemapOutputSizeParam.SetValue(new Vector2(
                _device.PresentationParameters.BackBufferWidth,
                _device.PresentationParameters.BackBufferHeight));

            _tonemapUnderwaterAmountParam.SetValue(underwaterAmount);

            //How much of the blurred copy shows. Reached early on purpose (see DEFOCUS_MIX_IN), and written
            //only when it moves — so an unblurred frame, which is every frame of play, sends nothing at all.
            //The texture itself is bound where it can change, in EnsureDefocusChain, and not here.
            float defocusMix = defocusAmount > 0f ? Math.Min(1f, defocusAmount / DEFOCUS_MIX_IN) : 0f;

            if (defocusMix != _defocusMix)
            {
                _defocusMix = defocusMix;
                _tonemapDefocusAmountParam.SetValue(defocusMix);
            }

            //The shape moves only when the answerer changes (a page's whole-frame wash against precise aim's
            //periphery-only lens), so it is written the same way. Left as last told while the amount is zero:
            //the shader never reads it behind a zero amount's branch.
            if (defocusAmount > 0f && defocusFocus != _defocusFocus)
            {
                _defocusFocus = defocusFocus;
                _tonemapDefocusFocusParam.SetValue(defocusFocus);
            }

            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.SetVertexBuffer(_fullScreenQuad);

            DrawFullScreenQuad(_tonemapEffect);

            if (_resolvedFromMotion) _tonemapSupersampleFactorParam.SetValue(_supersampleFactor);
        }

        /// <summary>
        /// Turns the motion blur on for this pipeline (#402) and returns it; the same instance on every later call.
        /// The caller then opens its velocity pass on the frames it wants blurred — see <see cref="Render.MotionBlur"/>.
        /// </summary>
        /// <param name="effect">The compiled <c>Shaders/MotionBlur</c>, from the executable's own content.</param>
        public MotionBlur EnableMotionBlur(Effect effect) =>
            _motionBlur ??= new MotionBlur(_device, effect, _fullScreenQuad);

        /// <summary>
        /// The sun's shafts this frame's resolve adds (#1340), or null for none: the host states it every frame it draws a scene,
        /// off <see cref="SceneRenderer.SunShaftsFor"/>, together with the mark they need on the sky
        /// (<see cref="SkyPass.Prepare"/>). Not this class's to dispose.
        /// </summary>
        public SunShafts SunShafts { get; set; }

        /// <summary>
        /// The count of the scene's pixels that are not a number (#1252, the <c>nancheck</c> argument), or null, which is every
        /// ordinary run: it reads the whole scene back. Disposed with the pipeline.
        /// </summary>
        public NonFiniteCheck NonFiniteCheck { get; set; }

        /// <summary>The motion blur, or null in an executable that never enabled it.</summary>
        public MotionBlur MotionBlur => _motionBlur;

        /// <summary>
        /// The refraction layer's target (#426): where a presented piece of glass in the foreground layer bends the eye,
        /// as a screen-uv shift per pixel (see <c>InstancedRefraction</c> in InstancedModel.fx). Configured exactly
        /// like <see cref="ForegroundTarget"/> - the same size, supersampling and multisampling - so the composite reads
        /// both with the same box filter and their edges agree, with a depth buffer of its own because only the nearest
        /// surface's bend may survive. Signed values, so a float format. The caller binds it, clears it to zero and
        /// draws the glass; built on first use, so nothing that never presents glass allocates it.
        /// </summary>
        public RenderTarget2D RefractionTarget
        {
            get
            {
                int width = _device.PresentationParameters.BackBufferWidth * _supersampleFactor;
                int height = _device.PresentationParameters.BackBufferHeight * _supersampleFactor;

                if (width <= 0 || height <= 0) return _refractionTarget;

                if (_refractionTarget == null || _refractionTarget.Width != width || _refractionTarget.Height != height)
                {
                    _refractionTarget?.Dispose();
                    _refractionTarget = new RenderTarget2D(_device, width, height, false, SurfaceFormat.HdrBlendable,
                        DepthFormat.Depth24Stencil8, _supersampleFactor > 1 ? 0 : _msaaSamples, RenderTargetUsage.DiscardContents);
                }

                return _refractionTarget;
            }
        }

        /// <summary>
        /// The grab's target (#541): the back buffer's own size, linear radiance, no depth and no multisampling —
        /// written whole by one full-screen pass in <see cref="GrabScene"/>, or a strip of its rows by
        /// <see cref="GrabSceneFar"/>. Built on first use and carrying a resize the way <see cref="ForegroundTarget"/>
        /// does, and null while the window is minimized.
        /// <para>
        /// <b>Preserved wherever the heat shimmer may be drawn</b> (#1135, <see cref="GraphicsSupport.HorizonShimmer"/>),
        /// though nothing reads what a frame before left in it: binding a <see cref="RenderTargetUsage.DiscardContents"/>
        /// target clears the whole of it (MonoGame's discard), and the shimmer's strip is a tenth of the rows or less, so the
        /// clear would have cost several times the copy. Each reader reads only what its own grab wrote: the glass the whole
        /// frame, the shimmer its strip. Where the shimmer is never drawn (a phone) it stays discarded, as it was: there the
        /// glass alone binds it, and the clear tells a tiler not to load the old contents into its tile memory first.
        /// </para>
        /// </summary>
        private RenderTarget2D GrabTarget
        {
            get
            {
                int width = _device.PresentationParameters.BackBufferWidth;
                int height = _device.PresentationParameters.BackBufferHeight;

                if (width <= 0 || height <= 0) return _grabTarget;

                if (_grabTarget == null || _grabTarget.Width != width || _grabTarget.Height != height)
                {
                    _grabTarget?.Dispose();
                    _grabTarget = new RenderTarget2D(_device, width, height, false, SurfaceFormat.HdrBlendable,
                        DepthFormat.None, 0, GrabUsage);
                }

                return _grabTarget;
            }
        }

        /// <summary>The grab target's usage (<see cref="GrabTarget"/>): preserved where the heat shimmer's strip may be
        /// copied into it, discarded where only the glass's whole-frame copy ever is.</summary>
        public static RenderTargetUsage GrabUsage =>
            GraphicsSupport.HorizonShimmer ? RenderTargetUsage.PreserveContents : RenderTargetUsage.DiscardContents;

        /// <summary>The grab target's size in texels, (0, 0) while the window is minimized: what a reader of
        /// <see cref="GrabSceneFar"/>'s strip sizes its rows by before it asks for them.</summary>
        public Point GrabSize => new(Math.Max(_device.PresentationParameters.BackBufferWidth, 0),
            Math.Max(_device.PresentationParameters.BackBufferHeight, 0));

        //The copy's rasterizer when only a strip of rows is wanted: no culling, as the full-screen quad's, and the scissor on
        private static readonly RasterizerState ScissoredQuad = new()
        {
            CullMode = CullMode.None,
            ScissorTestEnable = true
        };

        /// <summary>
        /// Copies what the scene target holds so far into a target of its own and binds the scene target again with
        /// everything still in it (#541) — for a pane of glass drawn INSIDE the scene that bends what is behind it:
        /// the pane cannot sample the target it is being drawn into, so it samples this copy at bent coordinates.
        /// The copy is box-filtered to the back buffer's size exactly as the resolve reads the scene (the
        /// <c>SceneGrab</c> technique, <c>SampleScene</c> in Tonemap.fx), in linear radiance.
        /// <para>
        /// <b>Call it with the scene target bound, and only then.</b> It and <see cref="GrabSceneFar"/> are the two passes
        /// that leave the scene target mid-frame and come back (both in one frame when the plate is in view over the
        /// outback at High), which is why that target is <see cref="RenderTargetUsage.PreserveContents"/> (see
        /// <see cref="EnsureTarget"/>), and the grab target on the desktop too, which the two may bind once each in a frame
        /// (<see cref="GrabTarget"/>). The other targets in this class keep the rule that each is bound once a frame,
        /// the bloom chain apart (#565). Leaving a multisampled scene target resolves it,
        /// which is most of what this costs below <see cref="SupersampleFactor"/> 2 — the frame's close resolves it
        /// again as it always did. The blend, depth and rasterizer states are put back as they were found, so the
        /// caller's scene pass goes on under its own.
        /// </para>
        /// </summary>
        /// <returns>The copy, valid until the next grab; null while the window is minimized and there is none.</returns>
        public Texture2D GrabScene()
        {
            RenderTarget2D grab = GrabTarget;
            if (grab == null || _sceneTarget == null) return null;

            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;
            RasterizerState raster = _device.RasterizerState;

            _device.SetRenderTarget(grab);

            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.SetVertexBuffer(_fullScreenQuad);

            //The resolve's own reading of the scene - the same texel size and the same magnify test - since the box
            //filter the copy runs is the resolve's. Sent here too because the resolve that last sent them was the
            //previous frame's, and a resize in between would have left them describing a disposed target.
            _tonemapSceneTextureParam.SetValue(_sceneTarget);
            _tonemapSourceTexelSizeParam.SetValue(new Vector2(1f / _sceneTarget.Width, 1f / _sceneTarget.Height));
            _tonemapMagnifyParam.SetValue(ScaledScene(_sceneTarget, _supersampleFactor));

            _tonemapEffect.CurrentTechnique = _sceneGrabTechnique;
            DrawFullScreenQuad(_tonemapEffect);
            _tonemapEffect.CurrentTechnique = _tonemapTechnique;

            _device.SetRenderTarget(_sceneTarget);

            _device.BlendState = blend;
            _device.DepthStencilState = depth;
            _device.RasterizerState = raster;

            return grab;
        }

        /// <summary>
        /// <see cref="GrabScene"/> for the outback's heat shimmer (#1135): the rows from <paramref name="firstRow"/> for
        /// <paramref name="rowCount"/> of the scene as drawn so far, into the same target, each pixel premultiplied by how
        /// much of it the shimmer's first pass marked far (the <c>SceneGrabFar</c> technique, Tonemap.fx, which has the
        /// argument): its alpha the far share, its colour the far samples' alone. The rest of the target is not written.
        /// The same contract as <see cref="GrabScene"/> otherwise: the scene target bound, left and bound again with
        /// everything in it, the caller's states put back. The vertex buffer is the full-screen quad's on the way out.
        /// ⚠ <b>Not on a multisampled scene target</b>: leaving one resolves it, colour and mark averaged together before
        /// the copy can weigh them, so <c>SceneRenderer.DrawHorizonRefraction</c> draws nothing there. The copy is exact
        /// (every far sample written back its own block's average where nothing moves) on a target that is the back buffer
        /// times the factor; on any other (a resolution below the display's) it is a hand-built bilinear read, near colour
        /// still kept out but the strip resampled once more than the frame.
        /// </summary>
        /// <returns>The copy, valid in those rows until the next grab; null while the window is minimized, or when the
        /// rows hold none of the target.</returns>
        public Texture2D GrabSceneFar(int firstRow, int rowCount)
        {
            RenderTarget2D grab = GrabTarget;
            if (grab == null || _sceneTarget == null) return null;

            int top = Math.Clamp(firstRow, 0, grab.Height);
            int bottom = Math.Clamp(firstRow + rowCount, 0, grab.Height);
            if (bottom <= top) return null;

            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;
            RasterizerState raster = _device.RasterizerState;

            _device.SetRenderTarget(grab);

            //After the bind, which sets the scissor to the whole target
            _device.ScissorRectangle = new Rectangle(0, top, grab.Width, bottom - top);
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = ScissoredQuad;
            _device.SetVertexBuffer(_fullScreenQuad);

            _tonemapSceneTextureParam.SetValue(_sceneTarget);
            _tonemapSourceTexelSizeParam.SetValue(new Vector2(1f / _sceneTarget.Width, 1f / _sceneTarget.Height));
            _tonemapMagnifyParam.SetValue(ScaledScene(_sceneTarget, _supersampleFactor));

            _tonemapEffect.CurrentTechnique = _sceneGrabFarTechnique;
            DrawFullScreenQuad(_tonemapEffect);
            _tonemapEffect.CurrentTechnique = _tonemapTechnique;

            //The bind sets the scissor back to the whole scene target
            _device.SetRenderTarget(_sceneTarget);

            _device.BlendState = blend;
            _device.DepthStencilState = depth;
            _device.RasterizerState = raster;

            return grab;
        }

        //1 when the scene target is not exactly the back buffer times the factor it is read at (#298, #801): the tonemap
        //then reads it with one bilinear tap, there being no whole block of texels under an output pixel to average
        private float ScaledScene(Texture2D scene, int factor) =>
            scene.Width != _device.PresentationParameters.BackBufferWidth * factor
            || scene.Height != _device.PresentationParameters.BackBufferHeight * factor ? 1f : 0f;

        /// <summary>
        /// Composites the sharp foreground layer over the resolved frame — the layer's own exit from linear
        /// light, run by the same effect and the same figures (exposure, ACES, grain, sRGB) as the resolve
        /// itself, so all the move out of the HDR pass changed about the object is that the defocus no
        /// longer takes it. Call immediately after <see cref="Resolve"/> handed it the layer: the composite
        /// reuses the resolve's figures and states the layer's own texel size (the layer is the back buffer times the
        /// factor; the scene is the same size only at native, #801), and it draws on top of everything the resolve left
        /// behind.
        /// </summary>
        /// <param name="foreground">The layer this frame drew into <see cref="ForegroundTarget"/>. What is
        /// being presented is the caller's knowledge; where it lives is the pipeline's.</param>
        /// <param name="refraction">The layer this frame drew into <see cref="RefractionTarget"/>, or null when nothing
        /// presented bends light. Where it is set, the composite re-resolves the frame under the glass at the bent
        /// coordinates instead of letting the undisplaced frame show through (#426).</param>
        public void CompositeForeground(Texture2D foreground, Texture2D refraction = null)
        {
            _device.SetRenderTarget(null);

            //The technique goes back to the resolve's own afterwards, and for a real reason rather than
            //tidiness: nothing else in this class ever sets it, so a composite that left its own behind
            //would have the next frame's resolve quietly resolving with it.
            _device.BlendState = PremultipliedLayerBlend;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.SetVertexBuffer(_fullScreenQuad);

            //The layer is the scene target's size and read by its factor, like the scene the refraction re-resolves
            //under it — so a resolve that read the motion-blurred frame (#402) left the wrong figures standing, and
            //they are stated again here. Only then: on every other frame the resolve's own are the right ones.
            if (_resolvedFromMotion)
            {
                _tonemapSceneTextureParam.SetValue(_sceneTarget);
                _tonemapMagnifyParam.SetValue(ScaledScene(_sceneTarget, _supersampleFactor));
            }

            //The box filter below reads the LAYERS, which are the back buffer times the factor whatever the scene is: their
            //own texel size, then. The same figure as the scene's at native, so nothing changes there; under a player's
            //lower resolution (#801) the scene is read with one bilinear tap that needs none (ScaledScene).
            _tonemapSourceTexelSizeParam.SetValue(new Vector2(1f / foreground.Width, 1f / foreground.Height));

            _tonemapForegroundTextureParam.SetValue(foreground);
            _tonemapRefractionEnabledParam.SetValue(refraction != null ? 1f : 0f);
            if (refraction != null) _tonemapRefractionTextureParam.SetValue(refraction);
            _tonemapEffect.CurrentTechnique = _foregroundCompositeTechnique;
            DrawFullScreenQuad(_tonemapEffect);
            _tonemapEffect.CurrentTechnique = _tonemapTechnique;

            //The blend especially: the resolve leaves Opaque behind on purpose, and every caller after
            //this draws expecting it
            _device.BlendState = BlendState.Opaque;
        }

        /// <summary>
        /// The overlay layer's own target (see the OVERLAY LAYER block at the top, #438): the caller binds it,
        /// clears it <b>transparent</b> and draws its display-space overlay into it exactly as it would draw
        /// it onto the back buffer — <c>SpriteBatch</c>'s default <c>AlphaBlend</c> is the premultiplied blend
        /// the composite expects — then hands the frame's amount to <see cref="DefocusOverlay"/>. The back
        /// buffer's own size in an 8-bit format, because what it holds is finished, sRGB-encoded display
        /// colour and never radiance; no depth and no multisampling, a 2D layer having no edges to resolve.
        /// Built on first use and carrying a resize the way <see cref="ForegroundTarget"/> does, so the
        /// executables that never soften an overlay never allocate it; and, like that one, left as it is
        /// while the window is minimized, where there is nothing to draw into.
        /// </summary>
        public RenderTarget2D OverlayTarget
        {
            get
            {
                int width = _device.PresentationParameters.BackBufferWidth;
                int height = _device.PresentationParameters.BackBufferHeight;

                if (width <= 0 || height <= 0) return _overlayTarget;

                if (_overlayTarget == null || _overlayTarget.Width != width || _overlayTarget.Height != height)
                {
                    _overlayTarget?.Dispose();
                    _overlayTarget = new RenderTarget2D(_device, width, height, false, SurfaceFormat.Color,
                        DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
                }

                return _overlayTarget;
            }
        }

        /// <summary>
        /// Takes the overlay layer out of focus (#438): the two dual-filter steps down to the defocus's working
        /// resolution and the separable Gaussian across it and down it — the scene's own chain on the scene's
        /// own dial. <paramref name="amount"/> drives the blur's width here and its mix in
        /// <see cref="CompositeOverlay"/>, the two curves off one figure exactly as <see cref="DrawDefocus"/>
        /// and <see cref="Resolve"/> share it, so the layer softens on the very frames the frame under it does.
        /// <para>
        /// <b>Call it BEFORE the scene target is bound for the frame</b>, straight after the layer is drawn.
        /// Every pass here binds a render target, and the discipline the foreground layer learned the
        /// expensive way stands (see the foreground notes in docs/rendering.md): a target is bound once a
        /// frame, the back buffer last of all at the resolve, and nothing is bound twice — binding a discarded
        /// target clears it. The scratch targets borrowed are the scene blur's, which the resolve rebuilds
        /// after this anyway; only the blurred result has to survive to the composite, and it is nobody
        /// else's. A no-op while the window is minimized and there is no layer.
        /// </para>
        /// </summary>
        public void DefocusOverlay(float amount)
        {
            if (_overlayTarget == null) return;

            EnsureDefocusChain();

            int width = Math.Max(_device.PresentationParameters.BackBufferWidth / DEFOCUS_DIVISOR, 1);
            int height = Math.Max(_device.PresentationParameters.BackBufferHeight / DEFOCUS_DIVISOR, 1);

            //Its own result target, sized with the chain and rebuilt with it; 8-bit like the layer it is a
            //blurred copy of, which a premultiplied 0–1 layer fills without loss
            if (_overlayBlurred == null || _overlayBlurred.Width != width || _overlayBlurred.Height != height)
            {
                _overlayBlurred?.Dispose();
                _overlayBlurred = new RenderTarget2D(_device, width, height, false, SurfaceFormat.Color, DepthFormat.None);
            }

            DrawDefocusChain(_overlayTarget, _overlayBlurred, amount);
        }

        /// <summary>
        /// Lays the overlay layer over the resolved frame (#438): the sharp layer crossfaded into the blurred
        /// copy <see cref="DefocusOverlay"/> built, on the resolve's own early takeover
        /// (<see cref="DEFOCUS_MIX_IN"/>), through the premultiplied blend the foreground's composite uses.
        /// Call it after <see cref="Resolve"/> with the back buffer bound, where the caller would otherwise
        /// have drawn the overlay directly: it draws where it is and binds nothing. Leaves
        /// <see cref="BlendState.Opaque"/> behind, as the resolve does.
        /// </summary>
        /// <param name="amount">The frame's defocus amount, 0–1 — the same figure the layer was blurred by.</param>
        public void CompositeOverlay(float amount)
        {
            if (_overlayTarget == null || _overlayBlurred == null) return;

            _device.BlendState = PremultipliedLayerBlend;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.SetVertexBuffer(_fullScreenQuad);

            _glareEffect.CurrentTechnique = _overlayCompositeTechnique;
            _glareSourceTextureParam.SetValue(_overlayBlurred);
            _glareOverlayTextureParam.SetValue(_overlayTarget);
            _glareOverlayMixParam.SetValue(Math.Min(1f, amount / DEFOCUS_MIX_IN));
            DrawFullScreenQuad(_glareEffect);

            _device.BlendState = BlendState.Opaque;
        }

        /// <summary>
        /// The bloom pyramid (#69): the bright pass lands in the half-resolution head, is downsampled level
        /// by level to the foot, and each level is tent-upsampled ADDITIVELY into the one above — the head
        /// ends carrying its own tight halo plus every wider one, and the tonemap reads just the head.
        /// </summary>
        /// <param name="foreground">The sharp foreground layer, if a frame is presenting one: bright-passed
        /// ADDITIVELY into the head the scene's own bright pass has just filled, so its glints ride the same
        /// pyramid with the same threshold as everything that emits. Safe to add because
        /// <c>BrightPassPS</c> keeps only the excess over the threshold, which is never negative.</param>
        private void DrawGlare(Texture2D foreground, Texture2D source)
        {
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.SetVertexBuffer(_fullScreenQuad);

            //In a frame with the sun's shafts the bright pass leaves their mask in the head's alpha on its way (#1340). At no
            //intensity the resolve would show none of them.
            SunShafts shafts = _glareIntensity > 0f ? SunShafts : null;

            _device.SetRenderTarget(_bloomChain[0]);
            _glareEffect.CurrentTechnique = shafts != null ? _glareBrightPassSkyTechnique : _glareBrightPassTechnique;
            _glareSourceTextureParam.SetValue(source);

            //The bright pass takes its taps a quarter of a HEAD texel apart (#591), whatever the source's size
            _glareSourceTexelSizeParam.SetValue(new Vector2(1f / _bloomChain[0].Width, 1f / _bloomChain[0].Height));
            DrawFullScreenQuad(_glareEffect);

            shafts?.TakeMask(_bloomChain[0]);

            //The sharp foreground's glints, before the down pass so they widen through the whole pyramid
            //exactly as the scene's own do — this is the one thing the move out of the HDR pass would
            //otherwise have cost the presented object.
            if (foreground != null)
            {
                if (shafts != null) _device.SetRenderTarget(_bloomChain[0]);
                _device.BlendState = BlendState.Additive;
                _glareEffect.CurrentTechnique = _glareBrightPassTechnique;
                _glareSourceTextureParam.SetValue(foreground);
                DrawFullScreenQuad(_glareEffect);
                _device.BlendState = BlendState.Opaque;
            }

            _glareEffect.CurrentTechnique = _bloomDownTechnique;

            for (int i = 1; i < BLOOM_LEVELS; i++)
            {
                _device.SetRenderTarget(_bloomChain[i]);
                _glareSourceTextureParam.SetValue(_bloomChain[i - 1]);
                _glareSourceTexelSizeParam.SetValue(new Vector2(1f / _bloomChain[i - 1].Width, 1f / _bloomChain[i - 1].Height));
                DrawFullScreenQuad(_glareEffect);
            }

            //Back up the pyramid, ADDING each level into the one above: the down pass's own content still
            //sits in the destination, so the upsample accumulates onto it and no extra target is needed.
            _device.BlendState = BlendState.Additive;
            _glareEffect.CurrentTechnique = _bloomUpTechnique;

            for (int i = BLOOM_LEVELS - 1; i >= 1; i--)
            {
                _device.SetRenderTarget(_bloomChain[i - 1]);
                _glareSourceTextureParam.SetValue(_bloomChain[i]);
                _glareSourceTexelSizeParam.SetValue(new Vector2(1f / _bloomChain[i].Width, 1f / _bloomChain[i].Height));
                DrawFullScreenQuad(_glareEffect);
            }

            _device.BlendState = BlendState.Opaque;

            //The shafts go into the finished head: the resolve adds it to the frame in linear light before the curve, which is
            //what a shaft needs, and reads nothing more for it. The pyramid is behind it, so a shaft does not bloom.
            shafts?.Draw(_bloomChain[0], _glareIntensity);
        }

        /// <summary>
        /// Builds the blurred copy of the scene the tonemap mixes in: two dual-filter steps down to the
        /// working resolution, then the separable Gaussian across it and down it. Reads the same HDR scene
        /// target the glare does and writes only its own four.
        /// </summary>
        /// <param name="amount">How far the effect has come, 0–1. It drives the blur's <b>width</b> here,
        /// where <see cref="Resolve"/> uses it for the mix — two curves off one dial, deliberately, and the
        /// reason is in <see cref="DEFOCUS_MIX_IN"/>.</param>
        private void DrawDefocus(float amount, Texture2D source)
        {
            EnsureDefocusChain();
            DrawDefocusChain(source, _defocusBlurred, amount);
        }

        /// <summary>
        /// The chain itself, in one copy for the scene and for the overlay layer (#438): two dual-filter
        /// steps from <paramref name="source"/> down to the working resolution, then the separable Gaussian
        /// across and down, the blurred result landing in <paramref name="destination"/>. Needs the chain's
        /// scratch targets built (<see cref="EnsureDefocusChain"/>).
        /// </summary>
        private void DrawDefocusChain(Texture2D source, RenderTarget2D destination, float amount)
        {
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.SetVertexBuffer(_fullScreenQuad);

            _glareEffect.CurrentTechnique = _bloomDownTechnique;

            DrawDefocusStepDown(source, _defocusHalf);
            DrawDefocusStepDown(_defocusHalf, _defocusSmall);

            //The separable Gaussian: across, then down. The spacing is what grows with the effect and the tap
            //count is fixed — see Glare.fx's DefocusBlur for why round that way. Each pass reads what the
            //previous one wrote and writes a target of its own, so nothing is ever a pass's source and its
            //destination at once.
            float step = amount * DEFOCUS_MAX_STEP;

            _glareEffect.CurrentTechnique = _defocusBlurTechnique;

            _device.SetRenderTarget(_defocusAcross);
            _glareSourceTextureParam.SetValue(_defocusSmall);
            _blurStepParam.SetValue(new Vector2(step / _defocusSmall.Width, 0f));
            DrawFullScreenQuad(_glareEffect);

            _device.SetRenderTarget(destination);
            _glareSourceTextureParam.SetValue(_defocusAcross);
            _blurStepParam.SetValue(new Vector2(0f, step / _defocusAcross.Height));
            DrawFullScreenQuad(_glareEffect);
        }

        /// <summary>
        /// One step of the way down to the defocus's working resolution, through the bloom's own 5-tap
        /// downsample.
        /// </summary>
        /// <remarks>
        /// The kernel's four corner taps are placed off the <b>destination's</b> texel and not the source's,
        /// which is the one thing this could get wrong: that kernel is written for a source at exactly twice
        /// the destination, where one source texel is half a destination texel — but the scene target is
        /// <see cref="SupersampleFactor"/> times larger again, so offsets sized off it would sample a corner
        /// of the block an output texel stands for and alias the rest of it away. (The overlay layer is the
        /// back buffer's own size, where the two placements coincide.)
        /// </remarks>
        private void DrawDefocusStepDown(Texture2D source, RenderTarget2D destination)
        {
            _device.SetRenderTarget(destination);
            _glareSourceTextureParam.SetValue(source);
            _glareSourceTexelSizeParam.SetValue(new Vector2(0.5f / destination.Width, 0.5f / destination.Height));
            DrawFullScreenQuad(_glareEffect);
        }

        /// <summary>
        /// (Re)creates the defocus chain, sized off the back buffer. Called from <see cref="DrawDefocus"/> and
        /// nowhere else, which is what makes it <b>lazy</b>: the effect belongs to one executable's end-of-level
        /// screen, so the map editor and the testbed never build these targets at all. The size test carries a
        /// resize as well — a window that changed shape while nothing was blurring simply gets a new chain on
        /// the first frame that is, which is also the one frame the allocation could ever be noticed on, and it
        /// is a frame whose blur is still at nothing.
        /// </summary>
        private void EnsureDefocusChain()
        {
            int width = Math.Max(_device.PresentationParameters.BackBufferWidth / DEFOCUS_DIVISOR, 1);
            int height = Math.Max(_device.PresentationParameters.BackBufferHeight / DEFOCUS_DIVISOR, 1);

            if (_defocusBlurred != null && _defocusBlurred.Width == width && _defocusBlurred.Height == height) return;

            _defocusHalf?.Dispose();
            _defocusSmall?.Dispose();
            _defocusAcross?.Dispose();
            _defocusBlurred?.Dispose();

            //Half of the back buffer, whatever the divisor is, since it is only the halfway house the
            //dual-filter kernel wants on the way down
            _defocusHalf = NewDefocusTarget(
                Math.Max(_device.PresentationParameters.BackBufferWidth / 2, 1),
                Math.Max(_device.PresentationParameters.BackBufferHeight / 2, 1));

            _defocusSmall = NewDefocusTarget(width, height);
            _defocusAcross = NewDefocusTarget(width, height);
            _defocusBlurred = NewDefocusTarget(width, height);

            //Bound here, where it can change, rather than per frame in the resolve: this is the only moment
            //the tonemap's defocus texture is ever a different object, and a rebuild that left the shader
            //pointing at the disposed one would show as a blurred frame going black on a resize.
            _tonemapDefocusTextureParam.SetValue(_defocusBlurred);
        }

        /// <summary>
        /// One of the defocus's targets: HDR like the scene it holds — it is the same linear radiance, blurred
        /// — with no depth buffer and no multisampling, every one of them being written whole by a full-screen
        /// quad.
        /// </summary>
        private RenderTarget2D NewDefocusTarget(int width, int height) =>
            new(_device, width, height, false, SurfaceFormat.HdrBlendable, DepthFormat.None);

        private void DrawFullScreenQuad(Effect effect)
        {
            foreach (EffectPass pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
            }
        }

        /// <summary>
        /// The quad the post-processing passes draw. Its corners are already in normalized device
        /// coordinates, so no pass needs a transform of any kind.
        /// </summary>
        private void CreateFullScreenQuad()
        {
            VertexPositionTexture[] corners =
            {
                new(new Vector3(-1f, 1f, 0f), new Vector2(0f, 0f)),
                new(new Vector3(1f, 1f, 0f), new Vector2(1f, 0f)),
                new(new Vector3(-1f, -1f, 0f), new Vector2(0f, 1f)),
                new(new Vector3(1f, -1f, 0f), new Vector2(1f, 1f))
            };

            _fullScreenQuad = new VertexBuffer(_device, VertexPositionTexture.VertexDeclaration, corners.Length, BufferUsage.WriteOnly);
            _fullScreenQuad.SetData(corners);
        }

        /// <summary>The targets and the quad are the pipeline's own; the effects are the content manager's.</summary>
        public void Dispose()
        {
            NonFiniteCheck?.Dispose();
            _sceneTarget?.Dispose();
            if (_bloomChain != null) foreach (RenderTarget2D level in _bloomChain) level?.Dispose();

            //Null in an executable that never blurred — see EnsureDefocusChain. The foreground target's
            //null is the same story in an executable that never presented anything over the defocus
            _defocusHalf?.Dispose();
            _defocusSmall?.Dispose();
            _defocusAcross?.Dispose();
            _defocusBlurred?.Dispose();
            _foregroundTarget?.Dispose();
            _refractionTarget?.Dispose();
            _grabTarget?.Dispose();
            _overlayTarget?.Dispose();
            _overlayBlurred?.Dispose();

            _motionBlur?.Dispose();

            _fullScreenQuad?.Dispose();
        }
    }
}
