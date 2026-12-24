using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Where the water <c>Sea.fx</c> draws stands, worked out on the CPU (#1361): <see cref="SeaSwell"/>'s twenty waves summed
    /// as <c>SeaVS</c> sums them, the sea's own set or the lagoon's calmer one, with what the shader does to them near the
    /// island and over the sand. A splash is thrown where a ball meets the wave that is there, and its ring rides that wave.
    /// <para>
    /// The shader's fades far out (past 260 units) are the arena's own (<c>StillFrom</c>); the ones that hang on the
    /// lens start at 340 and are left out: a ball is under a pixel or two by then.
    /// </para>
    /// </summary>
    internal sealed class SeaSurface
    {
        //Sea.fx's own, under its names (ShaderConstantAgreementTests)
        private const float WAVE_STEEP_WEIGHT = 0.70f;
        private const float CALM_BAND = 4f;
        private const float WALL_FACE = 1.6f;
        private const float WALL_BAND = 11f;
        private const float WALL_LEE = 0.5f;
        private const float SHORE_CALM_DEPTH = 1.5f;

        /// <summary>The most a wave of this swell stands over or under the mean level, in its own amplitude (<c>SeaIntroShots</c>'
        /// bound on a crest, which bounds a trough).</summary>
        private const float SWELL_REACH = 4.2f;

        private readonly Vector2[] _heading = new Vector2[SeaSwell.WAVES];
        private readonly float[] _wavenumber = new float[SeaSwell.WAVES], _frequency = new float[SeaSwell.WAVES],
            _amplitude = new float[SeaSwell.WAVES];
        private readonly float _level, _pinch, _hole, _runUp, _stillFrom, _stillAt;
        private readonly Vector2 _wind;
        private readonly Func<float, float, float> _bed;

        private SeaSurface(float level, float amplitude, float steepness, float waveSpeed, float hole, float runUp, Vector2 wind,
            float stillFrom, float stillAt, Func<float, float, float> bed)
        {
            _level = level;
            _pinch = steepness * WAVE_STEEP_WEIGHT;
            _hole = hole;
            _runUp = runUp;
            _wind = wind;
            _stillFrom = stillFrom;
            _stillAt = stillAt;
            _bed = bed;
            Reach = SWELL_REACH * amplitude * (1f + runUp);

            const float cell = SeaBackdrop.SEA_EXTENT / (SeaBackdrop.SEA_GRID_N - 1);
            for (int i = 0; i < SeaSwell.WAVES; i++)
            {
                _heading[i] = SeaSwell.Heading(i);
                _wavenumber[i] = SeaSwell.Wavenumber(i);
                _frequency[i] = SeaSwell.Frequency(i, waveSpeed);
                _amplitude[i] = amplitude * SeaSwell.Amplitudes[i] * SeaSwell.Carried(i, cell);
            }
        }

        /// <summary>The open sea round the island, and the pool in its drain.</summary>
        public static SeaSurface Sea(SeaSceneConfig config) => new(config.LevelY, config.WaveAmplitude, config.WaveSteepness,
            config.WaveSpeed, ArenaIsland.TERRAIN_HOLE_RADIUS, config.WallRunUp, config.Wind.ToVector2(), config.StillFrom,
            config.StillAt, bed: null);

        /// <summary>The tropical lagoon, whose swell dies over the last of its water on the sand.</summary>
        public static SeaSurface Lagoon(TropicalSceneConfig config) => new(config.Water.LevelY, config.Water.WaveAmplitude,
            config.Water.WaveSteepness, config.Water.WaveSpeed, TropicalBackdrop.WaterClipRadius(config), 0f,
            config.Water.Wind.ToVector2(), 0f, 0f, (x, z) => TerrainMirror.Tropical(x, z, config));

        /// <summary>How far the surface can stand off its mean level, world units.</summary>
        public float Reach { get; }

        /// <summary>Where the piece of water that lies at <paramref name="rest"/> on a flat sea is at <paramref name="time"/>.</summary>
        public Vector3 At(Vector2 rest, float time)
        {
            float fromAxis = rest.Length();
            float scale = 1f - Math.Clamp((_hole - fromAxis) / CALM_BAND, 0f, 1f);
            if (_bed != null) scale *= Math.Clamp((_level - _bed(rest.X, rest.Y)) / SHORE_CALM_DEPTH, 0f, 1f);
            if (_stillAt > 0f) scale *= Math.Clamp((_stillAt - fromAxis) / MathF.Max(_stillAt - _stillFrom, 1f), 0f, 1f);
            if (scale <= 0f) return new Vector3(rest.X, _level, rest.Y);

            Vector2 sway = Vector2.Zero;
            float height = 0f;
            for (int i = 0; i < SeaSwell.WAVES; i++)
            {
                float amplitude = _amplitude[i] * scale;
                (float sine, float cosine) = MathF.SinCos(_wavenumber[i] * Vector2.Dot(_heading[i], rest) - _frequency[i] * time
                    + SeaSwell.Phases[i]);
                sway += _heading[i] * (_pinch * amplitude * cosine);
                height += amplitude * sine;
            }

            if (_runUp > 0f)
            {
                Vector2 outward = rest / MathF.Max(fromAxis, 1e-3f);
                float near = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp(MathF.Abs(fromAxis - _hole - WALL_FACE) / WALL_BAND, 0f, 1f));
                sway -= outward * (Vector2.Dot(sway, outward) * near);
                height += MathF.Max(height, 0f) * _runUp * near
                    * MathHelper.Lerp(WALL_LEE, 1f, Math.Clamp(0.5f - 0.5f * Vector2.Dot(outward, _wind), 0f, 1f));
            }

            return new Vector3(rest.X + sway.X, _level + height, rest.Y + sway.Y);
        }

        /// <summary>
        /// The piece of water that has swayed to the world point (<paramref name="x"/>, <paramref name="z"/>) at
        /// <paramref name="time"/>, as its place on a flat sea: the waves sway it under two units, over lengths of ten and
        /// more, so a few steps back along the sway find it.
        /// </summary>
        public Vector2 RestUnder(float x, float z, float time)
        {
            Vector2 at = new(x, z), rest = at;
            for (int step = 0; step < 5; step++)
            {
                Vector3 swayed = At(rest, time);
                rest += at - new Vector2(swayed.X, swayed.Z);
            }
            return rest;
        }

        /// <summary>The surface's height over a world point.</summary>
        public float HeightAt(float x, float z, float time) => At(RestUnder(x, z, time), time).Y;

        /// <summary>
        /// The surface round a piece of water as a second-order patch, for a ring that lies on it: the height
        /// <c>d</c> away from <paramref name="centre"/> is <c>centre.Y + slope · d + bend · d²</c>, fitted through the
        /// surface <paramref name="reach"/> to each side.
        /// </summary>
        /// <param name="shape">The slope (x, z) and the bend (x, z).</param>
        public void Patch(Vector2 rest, float time, float reach, out Vector3 centre, out Vector4 shape)
        {
            centre = At(rest, time);
            float east = At(rest + new Vector2(reach, 0f), time).Y - centre.Y, west = At(rest - new Vector2(reach, 0f), time).Y - centre.Y;
            float south = At(rest + new Vector2(0f, reach), time).Y - centre.Y, north = At(rest - new Vector2(0f, reach), time).Y - centre.Y;
            shape = new Vector4((east - west) / (2f * reach), (south - north) / (2f * reach),
                (east + west) / (2f * reach * reach), (south + north) / (2f * reach * reach));
        }
    }
}
