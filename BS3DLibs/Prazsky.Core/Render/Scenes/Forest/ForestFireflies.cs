using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The fireflies over the forest floor (#487): a swarm of tiny lights drifting among the trunks (<see cref="ForestFireflySwarm"/>
    /// says where each is and how bright), drawn as small spheres whose <see cref="InstancedModelRenderer.EmissiveTint"/> stands over
    /// <c>GLARE_THRESHOLD</c>, so the bloom pass makes the glow round each. Emissive only: they light nothing round them, which
    /// is why this never touches <see cref="SceneLights"/>.
    /// <para>
    /// <b>The body is black</b> and shows only as the light it gives (#961), so nothing is there between glows. The first build was
    /// a lit sphere, and its own body came up as a hard olive disc the moment a glow began: the owner's "something that flickers
    /// on the ground and I cannot tell what".
    /// </para>
    /// <para>
    /// <b>One draw a level of brightness, not one a firefly</b> (#1284). The emissive is a draw's and not an instance's, so each
    /// glow is rounded up to the next of <see cref="LEVELS"/> steps and its sphere made smaller by what that added: the light
    /// it gives is the light it was rolled, and hundreds of fireflies cost a dozen draws.
    /// </para>
    /// </summary>
    public sealed class ForestFireflies : IDisposable
    {
        /// <summary>The steps of brightness, each <see cref="LEVEL_RATIO"/> times the one above it.</summary>
        private const int LEVELS = 14;
        private const float LEVEL_RATIO = 0.70710678f;

        /// <summary>The smallest radius a firefly is drawn at, as a share of the picture's height, so a swarm reads the same at every
        /// resolution: the far dots of the references are three thousandths of it across, and these are a little more (#1284).</summary>
        private const float MIN_HEIGHT_SHARE = 0.0018f;

        private static readonly Vector4 NO_OCCLUSION = new(0f, 0f, 0f, 1f);

        private readonly GraphicsDevice _device;
        private readonly SphereMesh _mesh;
        private readonly InstancedModelRenderer _renderer;
        private readonly BasicEffectParams _lamp;
        private readonly ForestFireflySwarm _swarm;
        private readonly float _radius;
        private readonly Vector3 _peakColor;

        //This frame's glows and the level of each, and one level's as they are handed to the renderer
        private readonly ModelInstance[] _batch;
        private readonly ModelInstance[] _glows;
        private readonly int[] _glowLevels;

        /// <param name="device">Graphics device the sphere and its instance buffer live on.</param>
        /// <param name="instancingEffect">The shared instancing effect, as every other scene fixture draws through.</param>
        /// <param name="config">The forest scene's configuration, read here only, the same contract
        /// <see cref="ForestScatterRenderer"/> keeps.</param>
        /// <param name="sceneAmbientIntensity">Kept for the three hosts' common call (they pass the figure they
        /// hand <see cref="ForestScatterRenderer"/>); the body is black and takes no ambient, so it is unused.</param>
        /// <param name="seed">Seed for the swarm; the same seed always plants the same one.</param>
        public ForestFireflies(GraphicsDevice device, Effect instancingEffect, ForestSceneConfig config,
            float sceneAmbientIntensity, int seed = ForestScatterRenderer.DEFAULT_SEED)
        {
            ForestFireflyConfig fireflies = config.Fireflies;

            _device = device;
            _radius = MathF.Max(0.01f, fireflies.BodyRadius);
            _peakColor = fireflies.Color.ToVector3() * fireflies.Brightness;
            _mesh = new SphereMesh(device, _radius, 12, 8);

            //A black, matte body: no ambient, no diffuse, and a specular so dim it cannot show (a ZERO specular
            //means "no override", which is the renderer's white one) - so what the pixel holds is the emissive
            //tint and nothing else, and a firefly between glows is not there at all
            _lamp = new BasicEffectParams(Vector3.Zero, new Vector3(0.004f), 8f, Vector3.Zero);
            _renderer = new InstancedModelRenderer(device, _mesh, Vector3.Zero, instancingEffect);

            _swarm = new ForestFireflySwarm(config, seed);
            _batch = new ModelInstance[_swarm.Count];
            _glows = new ModelInstance[_swarm.Count];
            _glowLevels = new int[_swarm.Count];
        }

        /// <summary>
        /// Draws every firefly glowing in front of the lens. Touches no GPU state beyond the renderer's own draws and allocates
        /// nothing.
        /// </summary>
        /// <param name="camera">The camera the scene is drawn from; the bound target's height says how large a firefly is in it.</param>
        /// <param name="wallClock">The wall clock, like the roof beacon's and the campfire's own: a firefly
        /// keeps glowing and wandering while the simulation is paused.</param>
        public void Draw(ICamera camera, float wallClock)
        {
            Matrix view = camera.View;
            float pixelsAtOne = _device.Viewport.Height * 0.5f * camera.Projection.M22;
            float minPixels = _device.Viewport.Height * MIN_HEIGHT_SHARE;
            int glows = 0;

            for (int i = 0; i < _swarm.Count; i++)
            {
                if (!_swarm.Glows(i, wallClock, out Vector3 position, out float swell)) continue;

                float depth = -(position.X * view.M13 + position.Y * view.M23 + position.Z * view.M33 + view.M43);
                if (depth <= camera.NearPlane) continue;

                (float radius, float share) = ForestFireflySwarm.OnScreen(_radius, pixelsAtOne / depth, minPixels);
                (int level, float size) = Level(swell * share);
                if (level < 0) continue;

                float scale = radius / _radius * size;
                var world = new Matrix(scale, 0f, 0f, 0f, 0f, scale, 0f, 0f, 0f, 0f, scale, 0f, position.X, position.Y, position.Z, 1f);
                _glows[glows] = new ModelInstance(world, NO_OCCLUSION);
                _glowLevels[glows++] = level;
            }

            for (int level = 0; level < LEVELS && glows > 0; level++)
            {
                int count = 0;
                for (int i = 0; i < glows; i++)
                    if (_glowLevels[i] == level) _batch[count++] = _glows[i];
                if (count == 0) continue;

                _renderer.EmissiveTint = _peakColor * Step(level);
                _renderer.Draw(camera, _batch, count, _lamp);
            }
        }

        /// <summary>The share of the peak a level is drawn at.</summary>
        internal static float Step(int level) => MathF.Pow(LEVEL_RATIO, level);

        /// <summary>
        /// The step a glow of <paramref name="share"/> of the peak is drawn at, the dimmest that is not dimmer than it, and the
        /// factor on its radius that keeps the light it gives. Level -1 is a glow under the last step: not drawn.
        /// </summary>
        internal static (int Level, float Size) Level(float share)
        {
            for (int level = 0; level < LEVELS; level++)
                if (share > Step(level + 1)) return (level, MathF.Sqrt(share / Step(level)));

            return (-1, 0f);
        }

        public void Dispose()
        {
            _renderer?.Dispose();
            _mesh?.Dispose();
        }
    }
}
