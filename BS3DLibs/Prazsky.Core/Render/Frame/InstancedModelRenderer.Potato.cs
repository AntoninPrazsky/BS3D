using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using System;

namespace Prazsky.Core.Render
{
    //The Potato path in the renderer (#1314): GamePi's PotatoModel.fx, which the Windows build draws with potato too
    //(docs/rendering/potato-path.md). Its techniques and cached uniforms, the balls' rims and the outlines' fins, and
    //InitializePotatoEffect and DrawPotato with all they call. The class, InstancedModel.fx's path and SetLightTint,
    //which serves both, are in InstancedModelRenderer.cs.
    public partial class InstancedModelRenderer
    {
        //The lava on the Potato path (#795): BallLava.fxh's LavaCrustTint and LavaCrustDark, the near-black basalt its seams
        //glow through, and the share of a ball's surface those seams and the hot crust round them light, on average. Potato
        //draws no seams, and the lava's EmissiveStrength is 0 (its seams ARE its glow), so without these a lava ball was a
        //plain lit ball in the scene's dusk and the volcano's cluster near black. The share is matched to the desktop's
        //Caldera captured at the same moment (#795): see "The Potato path" in docs/rendering.md.
        private const float POTATO_LAVA_CRUST_TINT = 0.62f;
        private const float POTATO_LAVA_CRUST_DARK = 0.16f;
        private const float POTATO_LAVA_SEAM_SHARE = 0.3f;

        //The balls' rims on the Potato path (#804): see PotatoModel.fx's PotatoBallRim for what a rim is
        private EffectTechnique _potatoBallRimTechnique, _potatoBallFlatTechnique;
        private EffectParameter _rimShapeParam, _rimSecantParam;

        private EffectTechnique _potatoFinLitTechnique, _potatoFinTexturedTechnique;
        private EffectTechnique _potatoBandTechnique;
        private EffectParameter _potatoBandSeamParam;
        private EffectParameter _finShapeParam;

        /// <summary>
        /// The width of the fins' ramp in pixels of the target (#804), and their switch: 0, the default, draws none; 1
        /// is the exact coverage of a pixel by an edge. One figure for every renderer, like
        /// <see cref="RimRampPixels"/>, which it is the companion of: the balls have rims, everything else has fins.
        /// </summary>
        public static float FinRampPixels { get; set; }

        //What is constant over a Potato draw, multiplied out here and not per pixel (#804): see PotatoModel.fx's uniform
        //block for what each is. DrawPotato computes them; the effect has no uniform for the figures they are made of.
        private EffectParameter _potatoAmbientMidParam, _potatoAmbientTiltParam, _potatoEnvironmentMidParam,
            _potatoEnvironmentTiltParam, _potatoReflectanceParam, _potatoReflectanceRiseParam;
        private EffectParameter _potatoBallCrustParam, _potatoBallEmissionStillParam, _potatoBallEmissionBeatParam,
            _potatoBallGlowStillParam, _potatoBallGlowBeatParam, _potatoBallFlashParam, _potatoBallAlarmParam,
            _potatoPulsePhaseParam;

        //A kind's figure (#863): the technique that paints it and its three uniforms, see PotatoModel.fx's PotatoBallKind; and
        //the Cutter's saw face (#766), a program of its own on the same uniforms, see PotatoBallCutter
        private EffectTechnique _potatoBallKindTechnique, _potatoBallKindDitherTechnique;
        private EffectTechnique _potatoBallCutterTechnique, _potatoBallCutterDitherTechnique;
        private EffectParameter _potatoKindFigureParam, _potatoKindGlowParam, _potatoKindAxisParam;

        //The colour cue on the Potato path (#828): the program that paints it and the crust and glow in each ink, folded
        //here from the paint's inks as DrawPotato folds the plain colour (#804); the figure's own four uniforms are the
        //desktop's, _colourCueAParam and its three siblings
        private EffectTechnique[] _potatoBallCueTechniques;
        private EffectParameter _potatoCueCrustFigureParam, _potatoCueCrustGroundParam, _potatoCueStillFigureParam,
            _potatoCueStillGroundParam, _potatoCueBeatFigureParam, _potatoCueBeatGroundParam;

        /// <summary>
        /// The strip this renderer's balls' rims are drawn on (#804), and the switch: with one set, and
        /// <see cref="RimPass"/> on, <see cref="Draw(ICamera, ModelInstance[], int, BasicEffectParams, Vector3?)"/> on the
        /// Potato path draws the outlines' rings in place of the balls themselves. Null, the default, is no rims; only a
        /// ball renderer is ever given one. The mesh is the caller's to dispose.
        /// </summary>
        public BallRimMesh RimMesh { get; set; }

        /// <summary>
        /// The rock's carved shape on the Potato path (#863), drawn IN PLACE of the sphere when <see cref="Shading"/> is
        /// <see cref="BallShading.Stone"/>: the desktop's <c>StoneVS</c> as a mesh (<see cref="PotatoKindMesh.Rock"/>),
        /// built on this renderer's sphere's resolution. Null, the default, draws the sphere. A ball renderer's on the
        /// Potato path alone; the rims (#804) are not drawn for it, since the ring sits on the sphere's limb and the carve
        /// is inside it.
        /// </summary>
        public PotatoKindMesh PotatoRockMesh { get; set; }

        /// <summary>The ice block (<see cref="PotatoKindMesh.IceBlock"/>) in place of the sphere for <see cref="BallShading.Frozen"/>, as <see cref="PotatoRockMesh"/>.</summary>
        public PotatoKindMesh PotatoIceMesh { get; set; }

        /// <summary>
        /// The mine's eight studs (<see cref="PotatoKindMesh.MineStuds"/>), drawn OVER the sphere for
        /// <see cref="BallShading.Bomb"/> on the Potato path (#863): the same instances, the same technique and uniforms,
        /// one more draw of a few hundred vertices after the casing's. Null, the default, draws the casing alone.
        /// </summary>
        public PotatoKindMesh PotatoStudMesh { get; set; }

        /// <summary>
        /// Whether a draw is the balls' rims and not the balls (#804). The caller - <c>BallRenderSet</c> - draws every
        /// bucket once as it always did and then, with this on, every bucket once more: the same calls with the same
        /// per-bucket uniforms, so a ring is shaded exactly as the ball it finishes, and all of them after all of the
        /// balls, which is what a ring's blend needs to find behind it.
        /// </summary>
        public bool RimPass { get; set; }

        /// <summary>
        /// How far this renderer's mesh may fall short of the true circle, as a share of the radius:
        /// <c>1 - cos(pi / slices)</c> for a sphere of that many slices. The rim's strip reaches that far inside the
        /// outline (and a pixel more), so it fills the slivers a coarse mesh leaves and the outline is a circle.
        /// </summary>
        public float RimMeshShortfall { get; set; }

        /// <summary>The sphere mesh's radius in its own units, which the rim's shader scales by the instance's.</summary>
        public float RimMeshRadius { get; set; } = 0.5f;

        /// <summary>
        /// The width of the rims' ramp in pixels of the target (#804): 1 is the exact coverage of a pixel by an edge,
        /// more is softer. One figure for every renderer, being a property of the picture and not of a mesh.
        /// </summary>
        public static float RimRampPixels { get; set; } = 1f;

        /// <summary>
        /// Testing only (#804): every Potato ball drawn as its flat colour, no light at all - the floor under any cheaper
        /// ball shader, measured on the Pi before one is written.
        /// </summary>
        public static bool PotatoFlatBalls { get; set; }

        private EffectTechnique _potatoTexturedTechnique, _potatoBallTechnique, _potatoBallDitherTechnique;

        //A surface lit at the vertex (#829, PotatoModel.fx's PotatoVertexLit): the backdrop's technique, null on an effect
        //compiled before it existed, when PotatoLit stands in
        private EffectTechnique _potatoVertexLitTechnique;

        /// <summary>
        /// Draw this renderer's non-ball parts lit at the vertex on the Potato path (#829): PotatoLit's light once per
        /// vertex, interpolated, for a backdrop whose pixels are many and whose surfaces are far. Off, the default,
        /// is PotatoLit per pixel, as the island and the gun are drawn.
        /// </summary>
        public bool PotatoVertexLit { get; set; }

        //The cities' towers with their windows (#1044, PotatoModel.fx's PotatoFacade), null on an effect compiled before it
        private EffectTechnique _potatoFacadeTechnique;

        //A ground of two materials (#1044, PotatoModel.fx's PotatoVertexLitBlend), null on an effect compiled before it
        private EffectTechnique _potatoVertexBlendTechnique, _potatoVertexRampTechnique;

        /// <summary>
        /// Draw this renderer's mesh as a ground of two materials on the Potato path (#1044): lit at the vertex as
        /// <see cref="PotatoVertexLit"/>'s, its albedo the blend between <c>BlendLow</c> and <c>BlendHigh</c> by the share its
        /// vertices carry in their texture coordinate's x. The caller sets the two and makes this renderer white. On an
        /// effect without the technique, <see cref="PotatoVertexLit"/> stands in, in white.
        /// </summary>
        public bool PotatoVertexBlend { get; set; }

        /// <summary>
        /// <see cref="PotatoVertexBlend"/> crossed at the vertex rather than the pixel (#1044, <c>PotatoVertexLitRamp</c>): for
        /// a soft ramp, at <see cref="PotatoVertexLit"/>'s price a pixel. On an effect without the technique,
        /// <see cref="PotatoVertexLit"/> stands in, in white.
        /// </summary>
        public bool PotatoVertexRamp { get; set; }

        /// <summary>
        /// Draw this renderer's parts as the cities' towers on the Potato path (#1044): the wall lit at the vertex as
        /// <see cref="PotatoVertexLit"/>'s, with windows laid out per pixel. The facade's uniforms are the caller's to set
        /// (<see cref="PotatoBackdrop"/>). On an effect without the technique, <see cref="PotatoVertexLit"/> stands in.
        /// </summary>
        public bool PotatoFacade { get; set; }

        /// <summary>
        /// Draws through <c>PotatoBand</c> on the Potato path (#804): <c>PotatoLit</c> for a mesh whose vertices carry
        /// their height off the surface they lie on, faded out over one pixel where that height comes down to it, so
        /// the seam where the mesh goes under another is not left to the depth test (the drain's gold band,
        /// <see cref="FunnelRimsMesh"/>). Nothing on the desktop, which multisamples.
        /// </summary>
        public bool PotatoBand { get; set; }

        /// <summary>Whether a <see cref="PotatoBand"/>'s runs of the kind that goes under the pit have the pit under
        /// them this frame: <see cref="FunnelRimsMesh.SEAM_PIT"/>.</summary>
        public bool PotatoBandUnderPit { get; set; }

        /// <summary>
        /// The Potato effect's uniforms (#789): the lighting model's, the island's texture and every ball's colour,
        /// heartbeat, ripple and dissolve - the subset of InstancedModel.fx's that PotatoModel.fx keeps, cached into the
        /// same fields so <see cref="SetLightTint"/> serves both. Each must exist: a uniform the shader compiler found
        /// unused is stripped and comes back null, and that is said here, at load, rather than as a null reference in
        /// the middle of a frame.
        /// </summary>
        private void InitializePotatoEffect()
        {
            EffectParameter Required(string name) => _effect.Parameters[name] ?? throw new InvalidOperationException(
                $"PotatoModel.fx has no uniform \"{name}\", or the compiler stripped it as unused; InstancedModelRenderer's Potato path sets it.");

            EffectTechnique RequiredTechnique(string name) => _effect.Techniques[name] ?? throw new InvalidOperationException(
                $"PotatoModel.fx has no technique \"{name}\", which InstancedModelRenderer's Potato path draws with.");

            _viewParam = Required("View");
            _projectionParam = Required("Projection");
            _eyePositionParam = Required("EyePosition");
            _diffuseColorParam = Required("DiffuseColor");
            _emissiveColorParam = Required("EmissiveColor");
            _specularColorParam = Required("SpecularColor");
            _specularPowerParam = Required("SpecularPower");
            _potatoAmbientMidParam = Required("AmbientMid");
            _potatoAmbientTiltParam = Required("AmbientTilt");
            _potatoEnvironmentMidParam = Required("EnvironmentMid");
            _potatoEnvironmentTiltParam = Required("EnvironmentTilt");
            _potatoReflectanceParam = Required("Reflectance");
            _potatoReflectanceRiseParam = Required("ReflectanceRise");
            _keyLightPositionParam = Required("KeyLightPosition");
            _groundHeightParam = Required("GroundHeight");
            _twoSidedNormalsParam = Required("TwoSidedNormals");
            _specularAlphaWeightParam = Required("SpecularAlphaWeight");
            _dirLightStrengthParam = Required("DirLightStrength");
            _emissiveTintParam = Required("EmissiveTint");

            _textureParam = Required("Texture");
            _detailScaleParam = Required("DetailScale");
            _detailStrengthParam = Required("DetailStrength");
            _detailBoostParam = Required("DetailBoost");

            _potatoBallCrustParam = Required("BallCrust");
            _potatoBallEmissionStillParam = Required("BallEmissionStill");
            _potatoBallEmissionBeatParam = Required("BallEmissionBeat");
            _potatoBallGlowStillParam = Required("BallGlowStill");
            _potatoBallGlowBeatParam = Required("BallGlowBeat");
            _potatoBallFlashParam = Required("BallFlash");
            _potatoBallAlarmParam = Required("BallAlarm");
            _potatoPulsePhaseParam = Required("PulsePhase");
            _potatoKindFigureParam = Required("KindFigure");
            _potatoKindGlowParam = Required("KindGlow");
            _potatoKindAxisParam = Required("KindAxis");

            _colourCueAParam = Required("ColourCueA");
            _colourCueBParam = Required("ColourCueB");
            _colourCueCParam = Required("ColourCueC");
            _colourCueFrameParam = Required("ColourCueFrame");
            _potatoCueCrustFigureParam = Required("CueCrustFigure");
            _potatoCueCrustGroundParam = Required("CueCrustGround");
            _potatoCueStillFigureParam = Required("CueEmissionStillFigure");
            _potatoCueStillGroundParam = Required("CueEmissionStillGround");
            _potatoCueBeatFigureParam = Required("CueEmissionBeatFigure");
            _potatoCueBeatGroundParam = Required("CueEmissionBeatGround");

            Required("DirLight1Direction").SetValue(DefaultLighting.Light1Direction);
            Required("DirLight2Direction").SetValue(DefaultLighting.Light2Direction);
            _dirLight0DiffuseParam = Required("DirLight0DiffuseColor");
            _dirLight0SpecularParam = Required("DirLight0SpecularColor");
            _dirLight1DiffuseParam = Required("DirLight1DiffuseColor");
            _dirLight1SpecularParam = Required("DirLight1SpecularColor");
            _dirLight2DiffuseParam = Required("DirLight2DiffuseColor");
            _dirLight2SpecularParam = Required("DirLight2SpecularColor");

            _mainTechnique = RequiredTechnique("PotatoLit");
            _potatoTexturedTechnique = RequiredTechnique("PotatoTextured");
            _potatoBallTechnique = RequiredTechnique("PotatoBall");
            _potatoBallDitherTechnique = RequiredTechnique("PotatoBallDither");
            _potatoBallKindTechnique = RequiredTechnique("PotatoBallKind");
            _potatoBallKindDitherTechnique = RequiredTechnique("PotatoBallKindDither");
            _potatoBallCutterTechnique = RequiredTechnique("PotatoBallCutter");
            _potatoBallCutterDitherTechnique = RequiredTechnique("PotatoBallCutterDither");
            _potatoVertexLitTechnique = _effect.Techniques["PotatoVertexLit"];
            _potatoFacadeTechnique = _effect.Techniques["PotatoFacade"];
            _potatoVertexBlendTechnique = _effect.Techniques["PotatoVertexLitBlend"];
            _potatoVertexRampTechnique = _effect.Techniques["PotatoVertexLitRamp"];
            _potatoBallCueTechniques = new[]
            {
                RequiredTechnique("PotatoBallCueBands"), RequiredTechnique("PotatoBallCueSpots"),
                RequiredTechnique("PotatoBallCueChecks"), RequiredTechnique("PotatoBallCueEmblems")
            };
            _dissolvePixelSizeParam = Required("DissolvePixelSize");
            _potatoFinLitTechnique = RequiredTechnique("PotatoFinLit");
            _potatoFinTexturedTechnique = RequiredTechnique("PotatoFinTextured");
            _finShapeParam = Required("FinShape");
            _potatoBandTechnique = RequiredTechnique("PotatoBand");
            _potatoBandSeamParam = Required("BandSeam");
            _potatoBallRimTechnique = RequiredTechnique("PotatoBallRim");
            _potatoBallFlatTechnique = RequiredTechnique("PotatoBallFlat");
            _rimShapeParam = Required("RimShape");
            _rimSecantParam = Required("RimSecant");
            _effect.CurrentTechnique = _mainTechnique;

            SetLightTint(Vector3.One, Vector3.One);
        }

        /// <summary>
        /// The one colour a Potato ball is (#789), its desktop technique's look being out of reach: the tint it is drawn
        /// with - flowing into the next colour across a wildcard's crossing, as the desktop's wildcard does, rather than
        /// holding the colour it is leaving while the aim beam already shows the next (#789's review) - and, for the kinds
        /// the desktop draws with no tint at all because their technique supplies the colour (the rock, the bomb, the zap,
        /// the acid, the hollow glass), a stand-in of their own, so they are not every one
        /// a white ball glowing at its own pulse. Authored sRGB, as a tint is. What the kind then does with it - a glow of
        /// another colour, a paler or greyer casing, its gloss, its opacity - is <see cref="PotatoKindLookFor"/>'s (#863).
        /// </summary>
        private Vector3 PotatoBallColor(Vector3? tint)
        {
            if (tint.HasValue)
                return Shading == BallShading.Wildcard
                    ? Vector3.Lerp(tint.Value, PatternSecondaryColor, MathHelper.Clamp(WildcardProgress, 0f, 1f))
                    : tint.Value;

            //The bomb, the zap and the acid are dark bodies here: their colour is their glow (PotatoKindLookFor)
            return Shading switch
            {
                BallShading.Stone => new Vector3(0.55f, 0.53f, 0.50f),
                BallShading.Bomb => new Vector3(0.11f, 0.10f, 0.11f),
                BallShading.Zap => new Vector3(0.15f, 0.17f, 0.27f),
                BallShading.Acid => new Vector3(0.16f, 0.28f, 0.05f),
                BallShading.Hollow => new Vector3(0.80f, 0.86f, 0.92f),
                _ => new Vector3(0.85f, 0.85f, 0.85f),
            };
        }

        /// <summary>
        /// What a kind of ball looks like on the Potato path (#863), where the desktop's technique for it is out of reach:
        /// the casing the light falls on, the colour its emission glows in, the share of that glow that rests and the share
        /// that rides the heartbeat, its gloss (a roughness in place of the material's, or null for the material's own, and
        /// a scale on its reflectance), its opacity, and the tone its casing was pulled towards and by how much - which
        /// <see cref="DrawPotato"/> pulls the ball's AMBIENT towards too, since a tinted kind's ambient is its colour
        /// (<c>BasicEffectParamsProvider</c>) and a paler crust under a red ambient still came out red. Linear, as
        /// <see cref="DrawPotato"/> folds them. An ordinary ball is its colour on both counts, split by
        /// <see cref="PulseDepth"/>, with the material's gloss, opaque, pulled nowhere.
        /// </summary>
        internal readonly record struct PotatoKindLook(Vector3 Casing, Vector3 Emission, float StillShare, float BeatShare,
            float? Roughness, float ReflectanceScale, float Alpha, Vector3 Tone, float ToneWeight, float? EmissionStrength = null,
            float EmissionScale = 1f)
        {
            /// <summary>
            /// <paramref name="ambient"/> pulled towards this look's tone as its casing was: the tone at the ambient's own
            /// peak, so the hue moves and the brightness stays.
            /// </summary>
            internal Vector3 ToneAmbient(Vector3 ambient)
            {
                if (ToneWeight <= 0f) return ambient;

                float peak = MathF.Max(ambient.X, MathF.Max(ambient.Y, ambient.Z));
                return Vector3.Lerp(ambient, Tone * peak, ToneWeight);
            }
        }

        //The kinds' own colours on the Potato path (#863), linear: what each glows in or is lightened or greyed towards
        private static readonly Vector3 POTATO_BOMB_GLOW = new(1.0f, 0.05f, 0.015f);
        private static readonly Vector3 POTATO_ZAP_GLOW = new(0.45f, 0.75f, 1.0f);
        private static readonly Vector3 POTATO_ACID_GLOW = new(0.35f, 1.0f, 0.04f);
        private static readonly Vector3 POTATO_ICE = new(0.72f, 0.88f, 1.0f);
        private static readonly Vector3 POTATO_OLIVE = new(0.14f, 0.17f, 0.02f);
        private static readonly Vector3 POTATO_SPORE_GLOW = new(0.50f, 0.90f, 0.05f);
        private static readonly Vector3 POTATO_IRON = new(0.09f, 0.09f, 0.10f);

        //The Cutter's steel on the Potato path (#766): the ball's polished body and the brighter saw blade, linear
        private static readonly Vector3 POTATO_CUTTER_STEEL = new(0.20f, 0.21f, 0.24f);
        private static readonly Vector3 POTATO_BLADE_STEEL = new(0.42f, 0.44f, 0.47f);

        /// <summary>The Cutter's blade's glow on the Potato path (#766), in place of the renderer's emission: the whole ring glows, where the desktop lights its rim alone.</summary>
        private const float POTATO_BLADE_GLOW = 0.9f;

        //The Cutter's saw face on the Potato path (#766, PotatoBallCutter): the desktop's glow of the teeth and of the slit
        //(BallCutter.fxh's CutterSawGlow, CutterSlitGlow) and its washer's brightness over the steel - the desktop's 1.2 on a
        //reflectance, which here is a diffuse crust under the dome's light, so it took more to read as the same bright washer
        //(photographed side by side, Elephant)
        private const float POTATO_SAW_GLOW = 2.2f;
        private const float POTATO_SLIT_GLOW = 2.4f;
        private const float POTATO_WASHER = 2.2f;

        /// <summary>How much of what is behind the clear glass shows through it on the Potato path (#863).</summary>
        private const float POTATO_HOLLOW_ALPHA = 0.38f;

        /// <summary>
        /// The <see cref="PotatoKindLook"/> of <paramref name="shading"/> drawn in the linear colour <paramref name="primary"/>
        /// (the tint, or the stand-in of a tintless kind) at a heartbeat of <paramref name="pulseDepth"/> (#863). The rule
        /// of the issue: a kind's cue is what the uniforms can say for nothing - a colour, a glow, a gloss, an alpha - and
        /// never a pixel of shader for every ball; the kinds whose cue is a shape (the mine's studs, the ice block, the
        /// rock's carve) get it as geometry in a draw of their own, not here.
        /// <list type="bullet">
        /// <item>The bomb is a dark casing that beats RED, the mine's seams and eye as the whole ball's glow (the desktop keeps
        /// the emission on its seam mask so the casing does not strobe; here the ball is one colour, and at the bomb's slow
        /// beat a whole red pulse is a pulse). A tenth of it rests, so between beats the bomb is red-dark, not black (Vent
        /// hangs it beside Type8 black) and not red (Vent hangs red too: the first cut rested three tenths and the bomb
        /// read as a red ball in the Help page and on Vent alike).</item>
        /// <item>The zap is cold: a pale electric glow flickering at the zap's rate over a slate casing, beside Caldera's
        /// navy - and resting at a tenth, or it is a cyan ball (the first cut rested at the zap's own 0.45).</item>
        /// <item>The acid is a dark body with a faint green glow: its pool, the lower half full of glowing liquid, is
        /// the figure <c>PotatoBallKind</c> paints (<see cref="SetPotatoKindFigure"/>).</item>
        /// <item>The clear glass shows what is behind it: pale, glass-smooth and <see cref="POTATO_HOLLOW_ALPHA"/> opaque.</item>
        /// <item>The frozen ball is its colour sealed in ice: a pale, glass-smooth shell, and a pale glow - ⚠ a ball at
        /// play distance is largely its own EMISSION (the desktop's lesson, #737), so a kind that pales or darkens
        /// its casing alone does not change on screen (measured: a red frozen ball with a pink crust and a red glow
        /// stayed red to the pixel); what the eye gets is the glow's colour, and every tinted kind here sets it.</item>
        /// <item>The sick ball keeps its colour (it is matched by it), matte; its one-sided crust is the figure.</item>
        /// <item>The gravity well keeps its colour, glossy, its glow at six tenths; its eye and ring are the figure.</item>
        /// <item>The heavy ball is cast iron with its colour worn into it: darker, greyer, matte, its glow greyed and dimmed.</item>
        /// <item>The Cutter (#766) is polished steel with a trace of its accent (the draw's tint, which is its
        /// <paramref name="primary"/>) as a steady glow - it never beats, as no loaded round does (#252); the saw's face is
        /// its figure (the desktop's ring of hooked teeth, white-hot cooling to amber at their base, round a hub with three
        /// bolts, painted by <c>PotatoBallCutter</c>, <see cref="SetPotatoKindFigure"/>), and its blade
        /// is brighter steel glowing in the accent at a strength of its own, so the teeth read as the hot edge the desktop
        /// draws.</item>
        /// </list>
        /// The rock and the wildcard are their colour, untouched. <b>The ten materials keep their colour and get their
        /// gloss</b> (#828, stage 1): the desktop's styles differ in how they take the light, and <c>PotatoBall</c> has
        /// one material for all of them (the colour's <c>GLOSS_POWER</c> 40, specular 0.6: a roughness of 0.22 and a
        /// reflectance of 0.024). So, from each style's shader: the metal's floor of 0.16 (<c>MetalF0Floor</c>) and a
        /// brushed softness; the porcelain's, marble's, gem's and bubble's glaze (<c>PorcelainGloss</c> 210,
        /// <c>MarbleGloss</c> 190, <c>GemGloss</c> 260, <c>BubbleGloss</c> 220: roughnesses of 0.10, 0.10, 0.09,
        /// 0.09, a roughness being sqrt(2 / (power + 2)) here); the wool matte; the ice glassy; the plasma glowing from
        /// inside, since its desktop emission is nought and its light is its own technique's - here a strength of its
        /// own in place of the renderer's. Vinyl is the baseline and stays as it was, the lava has its crust.
        /// </summary>
        internal static PotatoKindLook PotatoKindLookFor(BallShading shading, Vector3 primary, float pulseDepth)
        {
            float still = 1f - pulseDepth, beat = pulseDepth;

            return shading switch
            {
                BallShading.Metal => new(primary, primary * 0.8f, still, beat, 0.18f, 6f, 1f, Vector3.Zero, 0f, null, 0.8f),
                BallShading.Porcelain => new(primary, primary, still, beat, 0.10f, 2f, 1f, Vector3.Zero, 0f),
                BallShading.Marble => new(primary, primary, still, beat, 0.10f, 1.6f, 1f, Vector3.Zero, 0f),
                BallShading.Gem => new(primary, primary * 1.1f, still, beat, 0.085f, 3f, 1f, Vector3.Zero, 0f, null, 1.1f),
                BallShading.Bubble => new(primary, primary, still, beat, 0.095f, 3f, 1f, Vector3.Zero, 0f),
                BallShading.Wool => new(primary, primary, still, beat, 0.9f, 0.3f, 1f, Vector3.Zero, 0f),
                BallShading.Ice => new(primary, primary, still, beat, 0.12f, 2.5f, 1f, Vector3.Zero, 0f),
                BallShading.Plasma => new(primary, primary * 1.4f, still, beat, 0.35f, 0.5f, 1f, Vector3.Zero, 0f, 0.45f, 1.4f),
                BallShading.Bomb => new(primary, POTATO_BOMB_GLOW, 0.07f, 0.5f, null, 1f, 1f, Vector3.Zero, 0f),
                BallShading.Zap => new(primary, POTATO_ZAP_GLOW, 0.12f, 0.9f, null, 1f, 1f, Vector3.Zero, 0f),
                BallShading.Acid => new(primary, POTATO_ACID_GLOW, 0.08f, 0.3f, null, 1f, 1f, Vector3.Zero, 0f),
                BallShading.Hollow => new(primary, primary, 1f, 0f, 0.15f, 1.5f, POTATO_HOLLOW_ALPHA, Vector3.Zero, 0f),
                //Ice, not the colour in it (the owner on the Pi's help page: a frozen magenta came out pink; "it is ice, it should be
                //white-azure"): the block is almost all ice in casing, glow and tone, the colour a tint through it as the desktop's
                //core shows through its block
                BallShading.Frozen => new(Vector3.Lerp(primary, POTATO_ICE, 0.9f), Vector3.Lerp(primary, POTATO_ICE, 0.85f), still, beat, 0.1f, 2f, 1f, POTATO_ICE, 0.85f),
                BallShading.Infectious => new(primary, primary, still, beat, 0.8f, 0.5f, 1f, Vector3.Zero, 0f),
                BallShading.Gravity => new(primary, primary * 0.6f, still, beat, 0.08f, 2.5f, 1f, Vector3.Zero, 0f),
                BallShading.Heavy => new(Vector3.Lerp(primary, POTATO_IRON, 0.6f), Vector3.Lerp(primary, POTATO_IRON, 0.6f) * 0.6f, still, beat, 1f, 0.25f, 1f, POTATO_IRON, 0.6f),
                BallShading.Cutter => new(POTATO_CUTTER_STEEL, primary, 0.03f, 0f, 0.14f, 6f, 1f, POTATO_CUTTER_STEEL, 1f),
                BallShading.CutterBlade => new(POTATO_BLADE_STEEL, primary, 1f, 0f, 0.12f, 6f, 1f, POTATO_BLADE_STEEL, 1f, POTATO_BLADE_GLOW),
                _ => new(primary, primary, still, beat, null, 1f, 1f, Vector3.Zero, 0f),
            };
        }

        /// <summary>
        /// Whether a ball's <see cref="ModelInstance.Dissolve"/> asks for the dither (#794): anything but a settled ball
        /// (zero) and a ghost (a size, not a cut). The one test that decides which Potato draw a ball goes in.
        /// </summary>
        internal static bool NeedsDither(float dissolve) => dissolve != 0f && !ModelInstance.IsGhost(dissolve);

        /// <summary>
        /// <paramref name="source"/>'s first <paramref name="count"/> arranged for the Potato draw (#789, #794) into
        /// <paramref name="ordered"/>: first the balls that need no dither, <b>nearest to <paramref name="eye"/> first</b>,
        /// then the dithered ones in the order they came. Returns how many of the first kind there are, which is where
        /// the second kind begins. A pure function of its arguments so the arrangement can be checked without a device;
        /// the two buffers are the caller's, grown here when <paramref name="count"/> outruns them (no allocation on a
        /// frame that does not).
        /// <para>
        /// Nearest first because a cluster is mostly balls behind other balls, and drawn near to far the GPU rejects their
        /// hidden pixels by depth before shading them (the desktop draws in the order they come, its pixels being cheap
        /// enough; on the Pi the balls were two thirds of a heavy level's frame). The dithered ones last and apart,
        /// because a pixel shader with a <c>clip()</c> forfeits exactly that rejection for every draw that holds one:
        /// the few balls that need it pay for it in a draw of their own, and the rest keep the gain.
        /// </para>
        /// </summary>
        internal static int OrderForPotato(ModelInstance[] source, int count, Vector3 eye,
            ref ModelInstance[] ordered, ref float[] depths)
        {
            if (ordered.Length < count)
            {
                ordered = new ModelInstance[source.Length];
                depths = new float[source.Length];
            }

            int clean = 0;
            for (int i = 0; i < count; i++)
                if (!NeedsDither(source[i].Dissolve)) clean++;

            int cleanAt = 0, ditheredAt = clean;
            for (int i = 0; i < count; i++)
            {
                if (NeedsDither(source[i].Dissolve))
                {
                    ordered[ditheredAt++] = source[i];
                    continue;
                }

                ordered[cleanAt] = source[i];
                depths[cleanAt] = Vector3.DistanceSquared(eye, source[i].World.Translation);
                cleanAt++;
            }

            if (clean > 1) Array.Sort(depths, ordered, 0, clean);

            return clean;
        }

        private ModelInstance[] _sortedInstances = Array.Empty<ModelInstance>();
        private float[] _sortDepths = Array.Empty<float>();

        /// <summary>
        /// <see cref="Draw(ICamera, ModelInstance[], int, BasicEffectParams, Vector3?)"/> through the Potato effect (#789):
        /// the same instance upload, the same material arithmetic (the tint's luminance, BasicEffect's premultiply) and
        /// the same per-draw restatement of every shared uniform, with four techniques in place of InstancedModel.fx's
        /// thirty-five - a ball of any <see cref="BallShading"/> is <c>PotatoBall</c> (and, for the few being dithered,
        /// <c>PotatoBallDither</c> in a run of its own, #794), a detail-textured part is <c>PotatoTextured</c>,
        /// everything else (city, glass, metal, crystal) is <c>PotatoLit</c>. Its own method
        /// rather than branches through the desktop draw, so the desktop path reads exactly as it did.
        /// </summary>
        private void DrawPotato(ICamera camera, ModelInstance[] instances, int instanceCount, BasicEffectParams effectParams, Vector3? diffuseTint)
        {
            //The rims' pass (#804) draws a ring for every ball of a bucket in place of the bucket: only a ball renderer
            //that was given the strip has any
            bool rims = RimPass;
            if (rims && (RimMesh == null || PatternGoreCount <= 0)) return;

            EnsureInstanceBufferCapacity(instances.Length);

            //Balls nearest first, and the dithered ones apart at the end (#789, #794): see OrderForPotato. Arranged
            //into this renderer's own buffer, so the caller's array keeps its order. Everything that is not a ball
            //renderer's is one run, in the order it came - and so are the rims, whose shader drops the ring of a ball
            //being dithered and whose blend, depth-tested against every ball already drawn, needs no order.
            int clean = instanceCount;
            ModelInstance[] ordered = instances;

            if (PatternGoreCount > 0 && !rims)
            {
                clean = OrderForPotato(instances, instanceCount, camera.Position, ref _sortedInstances, ref _sortDepths);
                ordered = _sortedInstances;
            }

            _instanceBuffer.SetData(ordered, 0, instanceCount, SetDataOptions.Discard);

            _viewParam.SetValue(camera.View);
            _projectionParam.SetValue(camera.Projection);
            _eyePositionParam.SetValue(camera.Position);

            Vector3 ambientLightColor = DefaultLighting.AmbientLightColor;
            bool overrideSpecular = false;
            Vector3 specularColor = DEFAULT_SPECULAR_COLOR;
            float specularPower = DEFAULT_SPECULAR_POWER;
            Vector3 emissiveColor = Vector3.Zero;

            if (effectParams != null)
            {
                if (effectParams.AmbientLightColor != Vector3.Zero) ambientLightColor = effectParams.AmbientLightColor;
                if (effectParams.SpecularColor != Vector3.Zero)
                {
                    overrideSpecular = true;
                    specularColor = effectParams.SpecularColor;
                    specularPower = effectParams.SpecularPower;
                }
                if (effectParams.EmissiveColor != Vector3.Zero) emissiveColor = effectParams.EmissiveColor;
            }

            //Every shared uniform, every draw, for the desktop draw's reason: the effect is one object under every
            //renderer, and a value one renderer left standing would show on the next
            _keyLightPositionParam.SetValue(KeyLightPosition);
            _groundHeightParam.SetValue(GroundHeight);
            _twoSidedNormalsParam.SetValue(TwoSidedNormals);
            _specularAlphaWeightParam.SetValue(SpecularAlphaWeight);
            _emissiveTintParam.SetValue(EmissiveTint);
            _dirLightStrengthParam.SetValue(DirLightStrength);

            //The dome as its middle and half its range: what lerp(Ground, Sky, y / 2 + 1 / 2) is, as a + b * y
            Vector3 domeMid = (SkyColor + GroundColor) * 0.5f;
            Vector3 domeTilt = (SkyColor - GroundColor) * 0.5f;

            for (int i = 0; i < _parts.Length; i++)
            {
                ref MeshPartData part = ref _parts[i];

                Vector3 diffuse = new(part.DiffuseColor.X, part.DiffuseColor.Y, part.DiffuseColor.Z);
                bool ball = PatternGoreCount > 0 && part.DiffuseColor.W >= 1f;

                if (diffuseTint.HasValue && !ball)
                {
                    float luminance = diffuse.X * 0.299f + diffuse.Y * 0.587f + diffuse.Z * 0.114f;
                    diffuse = diffuseTint.Value * (luminance * 1.25f);
                }

                //The material, decoded and multiplied out HERE (#804): what the pixel shader did with these for every
                //pixel, done once a draw, in its order and with its constants - see PotatoModel.fx's uniform block
                float alpha = part.DiffuseColor.W;
                Vector3 ambient = PotatoSrgbToLinear(ambientLightColor * diffuse * alpha);
                Vector3 specular = PotatoSrgbToLinear(overrideSpecular ? specularColor : part.SpecularColor);
                float power = overrideSpecular ? specularPower : part.SpecularPower;

                //A rough surface reflects the dome's average, a sharp one the dome at its mirror direction
                float roughness = MathHelper.Clamp(MathF.Sqrt(2f / (power + 2f)), 0f, 1f);
                Vector3 reflectance = Vector3.Lerp(0.04f * specular, specular, Metalness);

                //A ball's kind may have a tone and a gloss of its own (#863): the frozen ball's ice is pale and glass-smooth,
                //the heavy ball's iron grey and matte, whatever the level's material and the colour's ambient say
                PotatoKindLook look = default;
                if (ball)
                {
                    look = PotatoKindLookFor(Shading, PotatoSrgbToLinear(PotatoBallColor(diffuseTint)), PulseDepth);
                    ambient = look.ToneAmbient(ambient);
                    roughness = look.Roughness ?? roughness;
                    reflectance *= look.ReflectanceScale;
                }

                _diffuseColorParam.SetValue(new Vector4(PotatoSrgbToLinear(diffuse * alpha), alpha));
                _emissiveColorParam.SetValue(PotatoSrgbToLinear((part.EmissiveColor + emissiveColor) * alpha));
                _specularColorParam.SetValue(specular);
                _specularPowerParam.SetValue(power);

                _potatoAmbientMidParam.SetValue(domeMid * ambient);
                _potatoAmbientTiltParam.SetValue(domeTilt * ambient);

                _potatoEnvironmentMidParam.SetValue(domeMid);
                _potatoEnvironmentTiltParam.SetValue(domeTilt * (1f - roughness));
                _potatoReflectanceParam.SetValue(reflectance * SpecularAmbientStrength);
                _potatoReflectanceRiseParam.SetValue((Vector3.Max(Vector3.One, reflectance) - reflectance) * SpecularAmbientStrength);

                //A kind whose desktop look is a figure on the ball (#863): its own program paints it, see SetPotatoKindFigure;
                //the Cutter's saw face (#766) is a program of its own on the same uniforms
                bool saw = ball && !PotatoFlatBalls && Shading == BallShading.Cutter;
                bool figure = ball && !PotatoFlatBalls && Shading is BallShading.Acid or BallShading.Infectious or BallShading.Gravity;

                //A colour's figure (#737, #828): the cue program paints it on an ordinary ball whose paint is not empty
                //(a special kind's draw leaves the paint empty, so the rock's and the ice's meshes never meet it; a
                //dithered ball goes without it)
                bool cue = ball && !PotatoFlatBalls && !figure && !saw && !ColourCue.IsNone;

                if (ball && look.Alpha < 1f)
                {
                    //The clear glass (#863): a ball that shows what is behind it, drawn through PotatoLit's own alpha - the
                    //surface over the share it covers, the glints at full over the rest (ToScreen) - under the alpha blend
                    //DrawHollow set. No heartbeat and no ripple, which the Lit shader has none of: it has no colour to
                    //flash in. Its glow is PotatoLit's emissive, steady.
                    _effect.CurrentTechnique = _mainTechnique;
                    _diffuseColorParam.SetValue(new Vector4(look.Casing * look.Alpha, look.Alpha));
                    _emissiveColorParam.SetValue(look.Emission * (EmissiveStrength * StillEmission));
                    _specularAlphaWeightParam.SetValue(0f);

                    //And the ball uniforms its ring is shaded by (#897): the rims' pass draws a glass ball's ring through
                    //BallColour like any ball's, and with nothing stated here it took the crust and glow of whichever
                    //colour drew last, so every glass ball was outlined in that colour. Its own pale casing and steady
                    //glow make the ring the glass's outline, as the desktop's cavity draws a grazing wall line round it;
                    //no flash and no alarm on it, as the body has none
                    SetPotatoBallUniforms(look);
                    _potatoBallFlashParam.SetValue(Vector3.Zero);
                    _potatoBallAlarmParam.SetValue(Vector4.Zero);
                }
                else if (ball)
                {
                    //The cue's program by the paint's kind of figure (a.x: 1 bands, 2 spots, 3 checks, 4 emblems)
                    _effect.CurrentTechnique = PotatoFlatBalls ? _potatoBallFlatTechnique
                        : saw ? _potatoBallCutterTechnique
                        : figure ? _potatoBallKindTechnique
                        : cue ? _potatoBallCueTechniques[Math.Clamp((int)MathF.Round(ColourCue.A.X), 1, 4) - 1]
                        : _potatoBallTechnique;
                    SetPotatoBallUniforms(look);
                    if (figure || saw) SetPotatoKindFigure(camera, look);
                    if (cue) SetPotatoCueUniforms(look);
                }
                else if (DetailTexture != null && alpha >= 1f)
                {
                    _effect.CurrentTechnique = _potatoTexturedTechnique;
                    _textureParam.SetValue(DetailTexture);
                    _detailScaleParam.SetValue(DetailScale);
                    _detailStrengthParam.SetValue(DetailStrength);
                    _detailBoostParam.SetValue(DetailBoost);
                }
                else if (PotatoBand)
                {
                    //The seams' height, and whether the runs that go under the pit have it under them (#804)
                    _effect.CurrentTechnique = _potatoBandTechnique;
                    _potatoBandSeamParam.SetValue(new Vector2(FunnelRimsMesh.SEAM_HEIGHT, PotatoBandUnderPit ? 1f : 0f));
                }
                else if (PotatoFacade && _potatoFacadeTechnique != null) _effect.CurrentTechnique = _potatoFacadeTechnique;
                else if (PotatoVertexBlend && _potatoVertexBlendTechnique != null) _effect.CurrentTechnique = _potatoVertexBlendTechnique;
                else if (PotatoVertexRamp && _potatoVertexRampTechnique != null) _effect.CurrentTechnique = _potatoVertexRampTechnique;
                else if (PotatoVertexLit && _potatoVertexLitTechnique != null) _effect.CurrentTechnique = _potatoVertexLitTechnique;
                else _effect.CurrentTechnique = _mainTechnique;

                //A kind with a shape of its own (#863): the rock's carve and the ice block stand in for the sphere, the
                //mine's studs come after it, all through the instance buffer just uploaded
                PotatoKindMesh replacement = ball ? Shading switch
                {
                    BallShading.Stone => PotatoRockMesh,
                    BallShading.Frozen => PotatoIceMesh,
                    _ => null,
                } : null;
                PotatoKindMesh addition = ball && Shading == BallShading.Bomb ? PotatoStudMesh : null;

                MeshPartData ballPart = part;
                if (replacement != null)
                {
                    ballPart.VertexBuffer = replacement.VertexBuffer;
                    ballPart.IndexBuffer = replacement.IndexBuffer;
                    ballPart.VertexOffset = 0;
                    ballPart.StartIndex = 0;
                    ballPart.PrimitiveCount = replacement.PrimitiveCount;
                }

                //A ball part is two runs of the one instance buffer: the balls with no dither (nearest first), then the
                //dithered ones through the technique that has the clip. Anything else is one run. In the rims' pass a ball
                //part is its rings, under the very uniforms just set for it, and anything else is nothing - and a kind
                //whose shape is not the sphere gets no ring: the ring sits on the sphere's limb, and the shape is inside it.
                if (rims)
                {
                    if (ball && replacement == null) DrawPotatoRims(camera, instanceCount);
                }
                else if (!ball)
                {
                    DrawPotatoRun(part, 0, instanceCount);

                    //And its outline's fins (#804), under the uniforms just set and by the pixel shader just used
                    if (_fins != null && FinRampPixels > 0f)
                        DrawPotatoFins(_effect.CurrentTechnique == _potatoTexturedTechnique, camera.Position, ordered, instanceCount);
                }
                else
                {
                    if (clean > 0)
                    {
                        DrawPotatoRun(ballPart, 0, clean);
                        if (addition != null) DrawPotatoKindRun(addition, 0, clean);
                    }

                    if (clean < instanceCount)
                    {
                        _effect.CurrentTechnique = saw ? _potatoBallCutterDitherTechnique
                            : figure ? _potatoBallKindDitherTechnique : _potatoBallDitherTechnique;
                        _dissolvePixelSizeParam.SetValue(DissolvePixelSize);
                        DrawPotatoRun(ballPart, clean, instanceCount - clean);
                        if (addition != null) DrawPotatoKindRun(addition, clean, instanceCount - clean);
                    }
                }
            }

            _effect.CurrentTechnique = _mainTechnique;
        }

        /// <summary>
        /// One instanced draw of <paramref name="part"/> through the effect's current technique, for
        /// <paramref name="count"/> instances of the instance buffer starting at <paramref name="firstInstance"/>
        /// (the binding's offset, in instances: DesktopGL has no base-instance draw on the Pi's GL 3.1).
        /// </summary>
        private void DrawPotatoRun(in MeshPartData part, int firstInstance, int count)
        {
            InstanceBinding.Set(_graphicsDevice, part.VertexBuffer, part.VertexOffset, _instanceBuffer, firstInstance);
            _graphicsDevice.Indices = part.IndexBuffer;

            _effect.CurrentTechnique.Passes[0].Apply();

            _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, part.StartIndex, part.PrimitiveCount, count);
        }

        /// <summary>
        /// One instanced draw of a kind's own mesh (#863) through the effect's current technique, for <paramref name="count"/>
        /// instances of the instance buffer from <paramref name="firstInstance"/>: <see cref="DrawPotatoRun"/> for a mesh
        /// that is not one of this renderer's parts.
        /// </summary>
        private void DrawPotatoKindRun(PotatoKindMesh mesh, int firstInstance, int count)
        {
            InstanceBinding.Set(_graphicsDevice, mesh.VertexBuffer, 0, _instanceBuffer, firstInstance);
            _graphicsDevice.Indices = mesh.IndexBuffer;

            _effect.CurrentTechnique.Passes[0].Apply();

            _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount, count);
        }

        /// <summary>
        /// The fins of the first <paramref name="instanceCount"/> instances of the instance buffer (#804): one instanced
        /// draw of the mesh's <see cref="EdgeFinMesh"/> through <c>PotatoFinLit</c> or <c>PotatoFinTextured</c> - the
        /// mesh's own pixel shader times the fin's coverage - blended, depth-tested and not depth-written, with no
        /// culling. The states are put back as they were found, and the technique too: a caller's next part reads it.
        /// <para>
        /// A draw of a few instances (<see cref="FIN_INSTANCES_APART"/> at most: the two wheels) is handed, instance by
        /// instance, only the fins that can be open from this eye (<see cref="EdgeFinMesh.SelectLive(Vector3)"/>, and
        /// why it exists); more than that - the rollers, which have none - would be handed every fin, each instance
        /// being seen from a side of its own.
        /// </para>
        /// </summary>
        private void DrawPotatoFins(bool textured, Vector3 eye, ModelInstance[] instances, int instanceCount)
        {
            Viewport viewport = _graphicsDevice.Viewport;
            _finShapeParam.SetValue(new Vector4(viewport.Width * 0.5f, viewport.Height * 0.5f, FinRampPixels, 0f));

            BlendState blend = _graphicsDevice.BlendState;
            DepthStencilState depth = _graphicsDevice.DepthStencilState;
            RasterizerState raster = _graphicsDevice.RasterizerState;
            EffectTechnique technique = _effect.CurrentTechnique;

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = FinDepthBias ? FinRasterizer : RasterizerState.CullNone;

            _effect.CurrentTechnique = textured ? _potatoFinTexturedTechnique : _potatoFinLitTechnique;

            if (instanceCount <= FIN_INSTANCES_APART && EdgeFins.SelectOnCpu)
            {
                for (int i = 0; i < instanceCount; i++)
                {
                    //The eye in the mesh's own space, where its edges and their faces' normals are
                    Matrix.Invert(ref instances[i].World, out Matrix toMesh);
                    Vector3.Transform(ref eye, ref toMesh, out Vector3 eyeInMesh);

                    int primitives = _fins.SelectLive(eyeInMesh);
                    if (primitives == 0) continue;

                    DrawFins(_fins.LiveIndexBuffer, primitives, i, 1);
                }
            }
            else DrawFins(_fins.IndexBuffer, _fins.PrimitiveCount, 0, instanceCount);

            _effect.CurrentTechnique = technique;
            _graphicsDevice.BlendState = blend;
            _graphicsDevice.DepthStencilState = depth;
            _graphicsDevice.RasterizerState = raster;
        }

        //One instanced draw of fins: the fins' vertices with the instance buffer from `firstInstance` on
        private void DrawFins(IndexBuffer indices, int primitives, int firstInstance, int count)
        {
            InstanceBinding.Set(_graphicsDevice, _fins.VertexBuffer, 0, _instanceBuffer, firstInstance);
            _graphicsDevice.Indices = indices;

            _effect.CurrentTechnique.Passes[0].Apply();

            _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, primitives, count);
        }

        /// <summary>
        /// Whether the fins are drawn with <see cref="FinRasterizer"/>'s depth bias: true, unless a run says
        /// "finsless=offset" to measure the polygon offset apart (a concave crease's fin then fights its face).
        /// </summary>
        public static bool FinDepthBias { get; set; } = true;

        /// <summary>
        /// How many instances a draw may have and still get its fins chosen instance by instance (#804): a draw each.
        /// The wheels are two; the rollers, dozens, have no fins.
        /// </summary>
        private const int FIN_INSTANCES_APART = 4;

        /// <summary>
        /// The fins' rasterizer (#804): no culling, since a fin opens whichever way the screen needs, and the depth bias
        /// of a decal, so that a concave crease's fin - which lies IN the plane of the face it covers the first pixel
        /// of (<see cref="EdgeFinMesh"/>) - passes the depth test against that face's own triangles: two steps of the
        /// depth buffer's precision nearer, plus one unit of the triangle's own depth slope. ⚠ <c>DepthBias</c> is in
        /// the depth buffer's [0, 1], NOT in steps: the framework multiplies it by 2^24 for the GL polygon offset (and
        /// for Direct3D's integer bias), so -2 here was two whole depth ranges and every fin stood in front of
        /// everything (seen: fins of hidden edges drawn through the gun). The framework's cached statics for every
        /// other state (BestPractices.md §2); this one is this class's own, made once.
        /// </summary>
        private static readonly RasterizerState FinRasterizer = new()
        {
            CullMode = CullMode.None,
            DepthBias = -2f / (1 << 24),
            SlopeScaleDepthBias = -1f
        };

        /// <summary>
        /// <c>PotatoOutput.fxh</c>'s <c>SrgbToLinear</c> (Jim Hejl's cubic fit), the same arithmetic on the CPU (#804):
        /// what the Potato pixel shader decoded its material colours with, now done once a draw. The same fit and not
        /// the exact curve, so a colour comes out as it did when the shader decoded it.
        /// </summary>
        internal static Vector3 PotatoSrgbToLinear(Vector3 color) =>
            color * (color * (color * 0.305306011f + new Vector3(0.682171111f)) + new Vector3(0.012522878f));

        /// <summary>
        /// A Potato ball's uniforms from its kind's look (#804, #863): the crust the light falls on, the emission at rest
        /// and on the beat in the look's glow colour, the lava's glow, the ripple's flash and alarm and the heartbeat's
        /// phase - everything <c>PotatoModel.fx</c>'s <c>BallColour</c> multiplied out per pixel from the style's figures,
        /// in its order.
        /// </summary>
        private void SetPotatoBallUniforms(in PotatoKindLook look)
        {
            Vector3 primary = look.Casing;
            bool lava = Shading == BallShading.Lava;

            //The lava's crust (#795): a near-black basalt carrying a little of the ball's colour. Every other style's
            //crust is its colour.
            float crustTint = lava ? POTATO_LAVA_CRUST_TINT : 1f;
            float crustDark = lava ? POTATO_LAVA_CRUST_DARK : 1f;
            _potatoBallCrustParam.SetValue(primary * (crustTint * crustDark) + new Vector3(crustDark * (1f - crustTint)));

            Vector3 emission = look.Emission * ((look.EmissionStrength ?? EmissiveStrength) * StillEmission);
            _potatoBallEmissionStillParam.SetValue(emission * look.StillShare);
            _potatoBallEmissionBeatParam.SetValue(emission * look.BeatShare);

            float peak = MathF.Max(primary.X, MathF.Max(primary.Y, primary.Z));
            Vector3 hue = primary / MathF.Max(peak, 1e-3f);

            //The lava's seams as their average (#795), BallLava.fxh's arithmetic without the seams: the hue cut by
            //LavaHuePower, as bright as the tint's luminance lets it (LavaTintEmission)
            Vector3 glow = Vector3.Zero;
            if (lava)
            {
                Vector3 cut = new(MathF.Pow(MathHelper.Clamp(hue.X, 0f, 1f), 1.7f), MathF.Pow(MathHelper.Clamp(hue.Y, 0f, 1f), 1.7f),
                    MathF.Pow(MathHelper.Clamp(hue.Z, 0f, 1f), 1.7f));
                float luminance = MathHelper.Clamp(Vector3.Dot(primary, new Vector3(0.2126f, 0.7152f, 0.0722f)), 0f, 1f);

                glow = cut * (LavaGlow * POTATO_LAVA_SEAM_SHARE * MathHelper.Lerp(0.18f, 1f, luminance) * StillEmission);
            }

            _potatoBallGlowStillParam.SetValue(glow * (1f - PulseDepth));
            _potatoBallGlowBeatParam.SetValue(glow * PulseDepth);

            //Both ripples are nothing when the renderer has no ripple at all (the shader's step(1e-4, RippleStrength))
            float rippling = RippleStrength >= 1e-4f ? 1f : 0f;
            _potatoBallFlashParam.SetValue(Vector3.Lerp(hue, Vector3.One, 0.5f) * (RippleStrength * rippling));
            _potatoBallAlarmParam.SetValue(new Vector4(RippleAlarmColor * 1.7f, 0.95f * rippling));

            Vector3 phase = PulseDirection / MathF.Max(PulseWavelength, 1e-4f);
            _potatoPulsePhaseParam.SetValue(new Vector4(phase, PulseTime * PulseSpeed));
        }

        /// <summary>
        /// The colour cue's uniforms for this draw (#828, <c>PotatoModel.fx</c>'s <c>PotatoBallCue</c>): the figure's four
        /// as the desktop sets them, and the crust and the resting and beating glow in each of the paint's two inks, folded
        /// from the inks exactly as <see cref="SetPotatoBallUniforms"/> folds them from the plain colour, so a pixel the
        /// figure covers is the ball drawn in the figure's ink and the rest the ball drawn in the ground's. The lava's crust
        /// arithmetic is applied to each ink too, though the lava draws no figure by the owner's ruling.
        /// </summary>
        private void SetPotatoCueUniforms(in PotatoKindLook look)
        {
            ColourCuePaint cue = ColourCue;
            _colourCueAParam.SetValue(cue.A);
            _colourCueBParam.SetValue(cue.B);
            _colourCueCParam.SetValue(cue.C);
            _colourCueFrameParam.SetValue(cue.Frame);

            bool lava = Shading == BallShading.Lava;
            float crustTint = lava ? POTATO_LAVA_CRUST_TINT : 1f;
            float crustDark = lava ? POTATO_LAVA_CRUST_DARK : 1f;
            float strength = (look.EmissionStrength ?? EmissiveStrength) * StillEmission * look.EmissionScale;

            _potatoCueCrustFigureParam.SetValue(cue.FigureInk * (crustTint * crustDark) + new Vector3(crustDark * (1f - crustTint)));
            _potatoCueCrustGroundParam.SetValue(cue.GroundInk * (crustTint * crustDark) + new Vector3(crustDark * (1f - crustTint)));
            _potatoCueStillFigureParam.SetValue(cue.FigureInk * (strength * look.StillShare));
            _potatoCueStillGroundParam.SetValue(cue.GroundInk * (strength * look.StillShare));
            _potatoCueBeatFigureParam.SetValue(cue.FigureInk * (strength * look.BeatShare));
            _potatoCueBeatGroundParam.SetValue(cue.GroundInk * (strength * look.BeatShare));
        }

        /// <summary>
        /// The figure <c>PotatoBallKind</c> paints on this draw's kind (#863, <c>PotatoModel.fx</c>'s <c>KindFigure</c>):
        /// the acid's pool just under its equator in acid green with a foam line, the sick ball's crust over the third of
        /// the ball that faces the player (the camera's way, tilted down: the crust the desktop grows "down and forward"
        /// is seen from where the gun stands) in olive with the spores' glow, the gravity well's eye where the ball faces
        /// the eye, darkened, with the whirl's ring in the ball's own colour round it; and for <c>PotatoBallCutter</c> the
        /// Cutter's saw face (#766): the glow of its ring of teeth, of the slit round its outline and how much brighter its
        /// washer is, in its accent.
        /// </summary>
        private void SetPotatoKindFigure(ICamera camera, in PotatoKindLook look)
        {
            Matrix view = camera.View;
            Vector3 towardsCamera = Vector3.Normalize(new Vector3(view.M13, view.M23, view.M33));

            switch (Shading)
            {
                case BallShading.Acid:
                    _potatoKindFigureParam.SetValue(new Vector4(1f, -0.05f, 1.1f, 0.35f));
                    _potatoKindGlowParam.SetValue(POTATO_ACID_GLOW);
                    _potatoKindAxisParam.SetValue(Vector3.Up);
                    break;
                case BallShading.Infectious:
                    _potatoKindFigureParam.SetValue(new Vector4(2f, 0.35f, 0.9f, 0.18f));
                    _potatoKindGlowParam.SetValue(Vector3.Lerp(POTATO_OLIVE, POTATO_SPORE_GLOW, 0.4f));
                    _potatoKindAxisParam.SetValue(Vector3.Normalize(towardsCamera + new Vector3(0f, -0.6f, 0f)));
                    break;
                case BallShading.Cutter:
                    //The saw's face (#766), BallCutter.fxh's figures: the teeth's glow (CutterSawGlow), the slit's
                    //(CutterSlitGlow) and the washer's brightness over the steel; the accent is the draw's tint, so the Cut's
                    //charge surges it here as on the desktop
                    _potatoKindFigureParam.SetValue(new Vector4(POTATO_SAW_GLOW, POTATO_SLIT_GLOW, POTATO_WASHER, 0f));
                    _potatoKindGlowParam.SetValue(look.Emission);
                    _potatoKindAxisParam.SetValue(Vector3.Up);
                    break;
                default:
                    _potatoKindFigureParam.SetValue(new Vector4(3f, 0.86f, 0.9f, 0.35f));
                    _potatoKindGlowParam.SetValue(look.Casing);
                    _potatoKindAxisParam.SetValue(Vector3.Up);
                    break;
            }
        }

        /// <summary>
        /// The rings of the first <paramref name="instanceCount"/> balls of the instance buffer (#804), one instanced draw
        /// of <see cref="RimMesh"/> through <c>PotatoBallRim</c> under the ball uniforms the caller has just set: blended
        /// (premultiplied, as every Potato surface is), depth-tested and not depth-written, with no culling since the
        /// strip has no facing. The states are put back as they were found.
        /// </summary>
        private void DrawPotatoRims(ICamera camera, int instanceCount)
        {
            //What one pixel of the BOUND target spans in the world at a clip w of 1: the scene target's own height below
            //native (#801), the back buffer's otherwise - the viewport is whichever is bound
            float pixel = 2f / (camera.Projection.M22 * _graphicsDevice.Viewport.Height);

            _rimShapeParam.SetValue(new Vector4(pixel, RimMeshRadius, RimMeshShortfall, Math.Max(RimRampPixels, 0.25f)));
            _rimSecantParam.SetValue(RimMesh.Secant);

            BlendState blend = _graphicsDevice.BlendState;
            DepthStencilState depth = _graphicsDevice.DepthStencilState;
            RasterizerState raster = _graphicsDevice.RasterizerState;

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            _effect.CurrentTechnique = _potatoBallRimTechnique;

            InstanceBinding.Set(_graphicsDevice, RimMesh.VertexBuffer, 0, _instanceBuffer, 0);
            _graphicsDevice.Indices = RimMesh.IndexBuffer;

            _effect.CurrentTechnique.Passes[0].Apply();

            _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, RimMesh.PrimitiveCount, instanceCount);

            _graphicsDevice.BlendState = blend;
            _graphicsDevice.DepthStencilState = depth;
            _graphicsDevice.RasterizerState = raster;
        }
    }
}
