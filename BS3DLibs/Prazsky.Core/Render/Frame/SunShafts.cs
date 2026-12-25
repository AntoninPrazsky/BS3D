using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The sun's shafts over a scene (#1340, <c>SunShafts.fx</c>, which carries the passes' own argument): light streaking out of
    /// the sun between what hides it. A screen-space pass over an occlusion mask the scene has already drawn, the scene target's
    /// alpha, at a quarter of the back buffer per axis; its result is added into the head of the glare's pyramid
    /// (<see cref="PostProcessPipeline.SunShafts"/>), which the resolve adds to the frame in linear radiance before the curve.
    /// See "The sun's shafts" in docs/rendering/post-processing.md and in docs/scenes/meadow.md.
    /// <para>
    /// <b>A frame of it</b>: the scene that has shafts answers <see cref="SceneRenderer.SunShaftsFor"/> before the sky is
    /// drawn, by way of <see cref="Aim(in SceneFrame, float)"/>. Null, which is every other scene, every tier below High, a sun
    /// behind the lens or far outside the frame, and a cloud over the sun, is a frame without a single extra draw. The host
    /// hands the answer to the pipeline and tells the sky to mark itself (<see cref="SkyPass.Prepare"/>).
    /// </para>
    /// </summary>
    public sealed class SunShafts : IDisposable
    {
        /// <summary>
        /// How far outside the frame the sun may stand and still send shafts into it, as a share of the frame's height: their
        /// light falls from whole at the edge to none here (<see cref="TryAim"/>). It is this wide because the lens that wants
        /// them most looks level: the meadow's sun is 32 degrees up, and a level lens of 47 degrees has it 0.22 over the
        /// frame's top edge.
        /// </summary>
        public const float MARGIN = 0.7f;

        /// <summary>The working targets, a quarter of the back buffer per axis: the glare's head is half of it.</summary>
        private const int HEAD_DIVISOR = 2;

        /// <summary>How much of the way to the sun the march leaves unread: a gap nearer the sun than this share of a texel's
        /// distance no longer lights it, so a shaft ends fifty times as far out as the gap it comes through, off any frame.</summary>
        internal const float UNREAD = 0.02f;

        /// <summary>The march's passes and the taps of one (<c>MARCH_TAPS</c> in the shader): each pass takes one step where the
        /// one before took all of its own, so together they read the way at <see cref="MARCH_TAPS"/> to the power of
        /// <see cref="MARCHES"/> places, about a texel apart.</summary>
        internal const int MARCHES = 3, MARCH_TAPS = 12;

        /// <summary>
        /// One step of the turn round the sun, radians, in its two passes: nine taps (<c>TURN_TAPS</c>) of the first span five
        /// degrees with no gap wider than a shaft's edge, and nine of the second stand closer together than that span, so the
        /// two average some 35 degrees of directions smoothly.
        /// </summary>
        private const float TURN_FINE = 0.011f, TURN_WIDE = 0.066f;

        /// <summary>
        /// The premultiplied blend with the target's alpha left alone, for what must not count as hiding the sun though it is
        /// drawn over the sky: the cloud heaps (<see cref="CloudVolumes.Composite"/>) and the ceiling's pane.
        /// The colour written is the plain blend's.
        /// </summary>
        public static readonly BlendState ColourOnlyBlend = new()
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.InverseSourceAlpha,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.InverseSourceAlpha,
            ColorWriteChannels = ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue
        };

        private readonly GraphicsDevice _device;
        private readonly Effect _effect;
        private readonly SunShaftConfig _look;
        private readonly EffectTechnique _openSky, _march, _turn, _shafts;
        private readonly EffectParameter _sourceTexture, _sunAt, _aspect, _stride, _rayScale, _sunView, _shaftColor, _shaftFocus, _skyShare;

        //The two working targets the passes take turns in, half-floats: red the known way's openness, green the light a texel
        //takes, blue and alpha the open and the known part of the way, its own and then those round it. Built on the first frame
        //that has shafts, at the size that frame's glare has.
        private RenderTarget2D _one, _other;

        private Aimed _aim;
        private Vector3 _light;

        /// <summary>
        /// Where the sun stands for one lens: <paramref name="SunAt"/> on the frame in texcoords (outside 0..1 when it is off the
        /// frame), <paramref name="SunView"/> its direction in view space, <paramref name="RayScale"/> what turns a texel's NDC
        /// into its view ray, and <paramref name="Fade"/> how much of the shafts is left.
        /// </summary>
        public readonly record struct Aimed(Vector2 SunAt, Vector3 SunView, Vector2 RayScale, float Fade);

        /// <param name="effect">The compiled <c>Shaders/SunShafts</c>.</param>
        /// <param name="look">The scene's figures.</param>
        public SunShafts(GraphicsDevice device, Effect effect, SunShaftConfig look)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));
            _effect = effect ?? throw new ArgumentNullException(nameof(effect));
            _look = look ?? throw new ArgumentNullException(nameof(look));

            _openSky = effect.Techniques["OpenSky"];
            _march = effect.Techniques["March"];
            _turn = effect.Techniques["Turn"];
            _shafts = effect.Techniques["Shafts"];
            _sourceTexture = effect.Parameters["SourceTexture"];
            _sunAt = effect.Parameters["SunAt"];
            _aspect = effect.Parameters["Aspect"];
            _stride = effect.Parameters["Stride"];
            _rayScale = effect.Parameters["RayScale"];
            _sunView = effect.Parameters["SunView"];
            _shaftColor = effect.Parameters["ShaftColor"];

            _shaftFocus = effect.Parameters["ShaftFocus"];
            _skyShare = effect.Parameters["SkyShare"];
        }

        /// <summary>
        /// Where the sun stands for the lens, or false where it sends no shafts: behind the lens, or <see cref="MARGIN"/> of the
        /// frame's height and more outside the frame. The fade is whole while the sun is on the frame and falls smoothly to
        /// nothing at the margin, so a turning lens never sees the shafts begin or end.
        /// </summary>
        public static bool TryAim(in Matrix view, in Matrix projection, Vector3 sunDirection, out Aimed aim)
        {
            aim = default;

            Vector3 sun = Vector3.TransformNormal(sunDirection, view);
            if (sun.Z > -1e-3f) return false;

            float x = sun.X / -sun.Z * projection.M11, y = sun.Y / -sun.Z * projection.M22;

            //In frame heights: an NDC unit is half the frame's height upwards and half its width across
            float acrossOut = MathF.Max(MathF.Abs(x) - 1f, 0f) * 0.5f * projection.M22 / projection.M11;
            float upOut = MathF.Max(MathF.Abs(y) - 1f, 0f) * 0.5f;
            float outside = MathF.Sqrt(acrossOut * acrossOut + upOut * upOut) / MARGIN;
            if (outside >= 1f) return false;

            aim = new Aimed(new Vector2(0.5f + 0.5f * x, 0.5f - 0.5f * y), sun,
                new Vector2(1f / projection.M11, 1f / projection.M22), MathHelper.SmoothStep(1f, 0f, outside));
            return true;
        }

        /// <summary>
        /// Points the shafts for this frame and says whether there are any. <paramref name="sunlight"/> is how much of the sun
        /// the clouds let through to the lens, 0 to 1: a shaft is the sun's own beam, so under a cloud there is none.
        /// </summary>
        public bool Aim(in SceneFrame frame, float sunlight)
        {
            if (sunlight <= 0f || !TryAim(frame.Camera.View, frame.Camera.Projection, frame.SunDirection, out _aim)) return false;

            _light = frame.SunColor * _look.Tint.ToVector3() * (_look.Strength * sunlight * _aim.Fade);
            return true;
        }

        /// <summary>
        /// Takes the mask out of the glare's head, whose alpha the bright pass has just filled with the open sky
        /// (<c>BrightPassSky</c> in Glare.fx): before anything else is drawn into the head, and before the pyramid is, which adds
        /// alphas of its own. The pipeline's quad and states are on the device.
        /// </summary>
        internal void TakeMask(RenderTarget2D head)
        {
            EnsureTargets(Math.Max(head.Width / HEAD_DIVISOR, 1), Math.Max(head.Height / HEAD_DIVISOR, 1));

            //The look every frame, not once at load: the content manager hands every scene that has shafts the one effect
            _skyShare.SetValue(_look.SkyShare);
            _shaftFocus.SetValue(_look.Focus);
            Pass(_openSky, head, _one);
        }

        /// <summary>
        /// Runs the passes over the mask <see cref="TakeMask"/> took and adds the shafts into <paramref name="head"/>, the
        /// glare's half-size head, once its own pyramid is done. Leaves the head bound under <see cref="BlendState.Opaque"/>, as
        /// the glare does.
        /// </summary>
        /// <param name="glareIntensity">What the resolve multiplies the head by, divided out of the light here.</param>
        internal void Draw(RenderTarget2D head, float glareIntensity)
        {
            _aspect.SetValue((float)head.Width / head.Height);
            _sunAt.SetValue(_aim.SunAt);
            _rayScale.SetValue(_aim.RayScale);
            _sunView.SetValue(_aim.SunView);
            _shaftColor.SetValue(_light / glareIntensity);

            RenderTarget2D from = _one, to = _other;

            //The shortest steps first: each pass then reads what the one before has averaged over one step of its own
            for (int i = MARCHES; i > 0; i--)
            {
                _stride.SetValue(MarchRatio(i));
                Pass(_march, from, to);
                (from, to) = (to, from);
            }

            _stride.SetValue(TURN_FINE);
            Pass(_turn, from, to);
            _stride.SetValue(TURN_WIDE);
            Pass(_turn, to, from);

            _device.BlendState = BlendState.Additive;
            Pass(_shafts, from, head);
            _device.BlendState = BlendState.Opaque;
        }

        /// <summary>The ratio of the way left that one step of the march's <paramref name="pass"/>th pass keeps, the longest steps
        /// first (1): its <see cref="MARCH_TAPS"/> steps make one of the pass before it, and the first pass's make
        /// <see cref="UNREAD"/>.</summary>
        internal static float MarchRatio(int pass) => MathF.Pow(UNREAD, MathF.Pow(MARCH_TAPS, -pass));

        //One full-screen pass, the pipeline's quad and states already on the device
        private void Pass(EffectTechnique technique, Texture2D source, RenderTarget2D target)
        {
            _device.SetRenderTarget(target);
            _sourceTexture.SetValue(source);
            _effect.CurrentTechnique = technique;
            technique.Passes[0].Apply();
            _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        }

        private void EnsureTargets(int width, int height)
        {
            if (_one != null && _one.Width == width && _one.Height == height) return;

            _one?.Dispose();
            _other?.Dispose();
            _one = new RenderTarget2D(_device, width, height, false, SurfaceFormat.HalfVector4, DepthFormat.None);
            _other = new RenderTarget2D(_device, width, height, false, SurfaceFormat.HalfVector4, DepthFormat.None);
        }

        /// <summary>The working targets; the effect is the content manager's.</summary>
        public void Dispose()
        {
            _one?.Dispose();
            _other?.Dispose();
            _one = _other = null;
        }
    }
}
