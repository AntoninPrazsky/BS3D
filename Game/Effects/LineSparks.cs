using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// The sparks the net throws off where it cuts the cluster (#434, #1354): <b>from every ball of the cluster the net goes
    /// through, each at its own crossing, for as long as it is being cut</b> — through the rescue window (#1334), the wait
    /// for a shot in the air, the loss's slowed beat (#1330) and under the FAILED page while the net that lost the level still
    /// stands. A ball cut free, or swung back up, throws no more. The cut read as something being <b>cut</b> rather than
    /// merely announced, whether or not the player is looking at the net or hearing it.
    /// <para>
    /// <b>The cluster's balls only</b> (the owner, 2026-12-12): released balls falling through the net are not cut and throw
    /// nothing (#1355 gives them a colour of their own). Where the sparks come from, how many and where they fly is
    /// <see cref="LineSparkField"/>'s; this draws them.
    /// </para>
    /// <para>
    /// <b>Built on <c>LaunchSmears</c>'s mechanism rather than on <c>Blasts</c>'s</b>, which was worked out on
    /// the issue before a line of it was written. A blast is bomb-specific — chains, staggered links, reports,
    /// a jolt and a light — and a spark shower wants none of that; what it wants is a lot of short bright
    /// streaks, which is exactly what <c>ShotTrail.fx</c> already draws for the muzzle and the aim beam. So
    /// this is the third component through that effect and it owns nothing but its own quad.
    /// </para>
    /// <para>
    /// ⚠ <b>And being the third is why the two widths go out per draw.</b> The effect's parameters belong to
    /// the effect and not to whoever set them, so a component that set its widths once at load would have
    /// whichever constructor ran last decide how all three look — <c>LaunchSmears</c>'s own constructor
    /// carries that incident at length, from when <c>AimBeam</c> became the second. A spark is far thinner
    /// than either of them, so it would have been the loudest possible way to rediscover it.
    /// </para>
    /// <para>
    /// <b>A spark is drawn as the streak from where it is back along where it came from</b> — its own
    /// velocity, scaled — so it lengthens as it accelerates and shortens as it is thrown up and slows, which
    /// is what makes a shower read as sparks and not as a starburst of fixed rays. The same argument as the
    /// shot's motion stretch (#402) arriving at a different mechanism for a different reason: that one has a
    /// sphere to stretch, this one has nothing to draw but the streak.
    /// </para>
    /// </summary>
    internal sealed class LineSparks : IDisposable
    {
        /// <summary>
        /// How long a spark's streak is drawn, as seconds of its own travel. A streak is therefore its
        /// velocity times this — the faster it is going the longer it is drawn, which is what a real spark's
        /// smear on an eye or a sensor is.
        /// </summary>
        private const float STREAK_SECONDS = 0.12f;

        //Thin, and thinner at the tail: a spark is a filament, not a ribbon. Both are pushed per draw - see
        //the class doc on why that is not optional here.
        //
        //⚠ THE FIRST CUT OF THIS SHOWER WAS INVISIBLE, and finding out why is most of what these four figures
        //cost. At 0.085 and 0.02, with a streak of 0.045 s of travel, the shower was struck, updated and drawn
        //- 44 frames of it, confirmed from a diagnostic line before anything was blamed - and could not be
        //seen at all. It was not occlusion, not timing and not the shared effect's parameters: it was SCALE.
        //Set against the other two users rather than by eye, the widths were five times thinner than the
        //thinnest thing that had ever drawn through ShotTrail.fx (AimBeam's 0.15 then, against LaunchSmears' 0.72),
        //and the streaks were a third of a ball long.
        //
        //What settled them was a deliberately absurd pass - width 1.0, streak 0.25 s, six-second life - which
        //photographed as an unmistakable shower and proved the mechanism whole in one run. These are the step
        //back from it: a spark is thicker than the aim beam it is seen beside and far thinner than a muzzle
        //smear, and its streak runs about a ball and a half at launch. Judge any further move the same way,
        //against the other two and then on the real thing; a figure chosen by eye here is invisible or absurd
        //with nothing in between.
        private const float HEAD_WIDTH = 0.22f;
        private const float TAIL_WIDTH = 0.06f;

        /// <summary>
        /// A spark's colour in linear radiance, pushed well over 1 so it blooms through the glare pass the way
        /// the muzzle's smear does. White-hot at the head of its life and falling towards the net's own red as
        /// it cools, which is the one thing that ties the shower to the thing that struck it.
        /// </summary>
        private static readonly Vector3 HOT = new(6.0f, 4.4f, 2.2f);
        private static readonly Vector3 COOL = new(4.2f, 0.5f, 0.15f);

        private readonly GraphicsDevice _device;

        //What is drawn: the pool, the throw and the flight (#1354)
        private readonly LineSparkField _field = new();

        private readonly EffectParameter _viewParam, _projectionParam, _cameraPositionParam;
        private readonly EffectParameter _headParam, _tailParam, _colorParam, _alphaParam;
        private readonly EffectParameter _headWidthParam, _tailWidthParam;
        private readonly EffectPass _pass;

        private VertexBuffer _vertexBuffer;
        private IndexBuffer _indexBuffer;

        public LineSparks(GraphicsDevice device, Effect shotTrailEffect)
        {
            _device = device;

            _viewParam = shotTrailEffect.Parameters["View"];
            _projectionParam = shotTrailEffect.Parameters["Projection"];
            _cameraPositionParam = shotTrailEffect.Parameters["CameraPosition"];
            _headParam = shotTrailEffect.Parameters["TrailHead"];
            _tailParam = shotTrailEffect.Parameters["TrailTail"];
            _colorParam = shotTrailEffect.Parameters["TrailColor"];
            _alphaParam = shotTrailEffect.Parameters["TrailAlpha"];
            _headWidthParam = shotTrailEffect.Parameters["TrailHeadWidth"];
            _tailWidthParam = shotTrailEffect.Parameters["TrailTailWidth"];

            _pass = shotTrailEffect.CurrentTechnique.Passes[0];

            CreateQuad();
        }

        /// <summary>Whether anything is burning — the gate a caller can skip the whole component on.</summary>
        public bool Active => _field.Active;

        /// <inheritdoc cref="LineSparkField.Update"/>
        public void Update(float elapsedSeconds, ReadOnlySpan<Vector3> crossings, float netY) =>
            _field.Update(elapsedSeconds, crossings, netY);

        /// <inheritdoc cref="LineSparkField.Clear"/>
        public void Clear() => _field.Clear();


        /// <summary>
        /// Every live spark, one additive billboard each, streaked back along its own velocity.
        /// <para>
        /// <b>The GPU-state contract is <c>LaunchSmears</c>'s exactly</b>: it states the three states it needs
        /// and puts back what it found, and on the overwhelming majority of frames — every frame of every
        /// level nobody is losing — it returns before touching anything at all. What follows in the frame is
        /// the drain's glass and the ceiling's, which need the frame's own translucent baseline, so this may
        /// only ever leave that baseline as it was.
        /// </para>
        /// </summary>
        public void Draw(ICamera camera)
        {
            if (!_field.Active) return;

            _viewParam.SetValue(camera.View);
            _projectionParam.SetValue(camera.Projection);
            _cameraPositionParam.SetValue(camera.Position);

            //Reclaimed from whatever else drew through this effect since - see the class doc
            _headWidthParam.SetValue(HEAD_WIDTH);
            _tailWidthParam.SetValue(TAIL_WIDTH);

            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;
            RasterizerState raster = _device.RasterizerState;

            _device.BlendState = BlendState.Additive;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullNone;

            _device.SetVertexBuffer(_vertexBuffer);
            _device.Indices = _indexBuffer;

            foreach (LineSparkField.Spark spark in _field.Sparks)
            {
                if (spark.Age >= LineSparkField.LIFETIME) continue;

                float t = spark.Age / LineSparkField.LIFETIME;

                //The head is where it is; the tail is where it was STREAK_SECONDS ago, which is its velocity
                //backwards. A spark that has been slowed by the drag draws shorter, which is the whole reason
                //the tail is computed rather than placed.
                _headParam.SetValue(spark.Position);
                _tailParam.SetValue(spark.Position - spark.Velocity * STREAK_SECONDS);

                //White-hot to the net's red as it cools, and gone on a square so it holds bright and then
                //drops away rather than dimming from the first frame - the smear's own envelope
                _colorParam.SetValue(Vector3.Lerp(HOT, COOL, t));
                _alphaParam.SetValue(1f - t * t);

                _pass.Apply();
                _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 2);
            }

            _device.BlendState = blend;
            _device.DepthStencilState = depth;
            _device.RasterizerState = raster;
        }

        /// <summary>
        /// The shared quad, which is everything this component made — <c>LaunchSmears</c>'s own billboard, and
        /// the same contract: the vertex positions are unused and the texture channel carries (side in
        /// {−1, 1}, along in {0 tail, 1 head}), so the shader places it in world space from the two ends.
        /// </summary>
        private void CreateQuad()
        {
            VertexPositionTexture[] corners =
            {
                new(Vector3.Zero, new Vector2(-1f, 0f)),
                new(Vector3.Zero, new Vector2(1f, 0f)),
                new(Vector3.Zero, new Vector2(-1f, 1f)),
                new(Vector3.Zero, new Vector2(1f, 1f))
            };

            _vertexBuffer = new VertexBuffer(_device, VertexPositionTexture.VertexDeclaration, corners.Length,
                BufferUsage.WriteOnly);
            _vertexBuffer.SetData(corners);

            short[] indices = { 0, 1, 2, 2, 1, 3 };

            _indexBuffer = new IndexBuffer(_device, IndexElementSize.SixteenBits, indices.Length,
                BufferUsage.WriteOnly);
            _indexBuffer.SetData(indices);
        }

        /// <summary>The quad's two buffers. <b>Not</b> the effect, which the caller's content manager owns.</summary>
        public void Dispose()
        {
            _vertexBuffer?.Dispose();
            _indexBuffer?.Dispose();

            _vertexBuffer = null;
            _indexBuffer = null;
        }
    }
}
