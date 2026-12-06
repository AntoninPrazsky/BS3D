using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The water the swell throws up round the island (#1267): the strikes of <see cref="BreakerStrikes"/> drawn as bursts of
    /// white water by <c>Breakers.fx</c>, a burst a strike out of one static buffer.
    /// <para>
    /// <b>Drawn in the grounded slot, in two parts</b> (<see cref="GroundedPart"/>): what the lens looks at past the arena goes
    /// with the setting, before the gun and the cluster and the copy of the frame the ceiling's glass bends, so it never covers
    /// anything a player aims at; what stands between the lens and the arena goes last, over both.
    /// </para>
    /// <para>
    /// ⚠ <b>Nothing near the lens</b> (<see cref="NEAR_BLIND"/>): the play camera stands 2 to 19 units outside the wall and
    /// looks in over it, so a burst on its own side of the island would stand between the player and the gun. What it sees of
    /// the near side is at the frame's two edges, never within 18 degrees of the arena's axis, and all the rest is the far
    /// side's (<c>SeaBreakerTests</c>).
    /// </para>
    /// </summary>
    internal sealed class SeaBreakers : IDisposable
    {
        /// <summary>The most strikes drawn in one part of a frame, <c>Breakers.fx</c>'s <c>MAX_STRIKES</c>.</summary>
        public const int MAX_DRAWN = 32;

        /// <summary>How far out the water goes up: just clear of the platform's widest point and its wander.</summary>
        public const float WALL_RADIUS = ArenaIsland.RADIUS + 0.35f;

        /// <summary>A strike this near the lens is not drawn at all, and one this far off is drawn whole. World units.</summary>
        public const float NEAR_BLIND = 20f, NEAR_FULL = 30f;

        //What a burst is made of, in the order it is drawn: the mist behind, the body, the drops over both
        private const int MIST = 8, BODY = 40, DROPS = 80;
        private const int QUADS = MIST + BODY + DROPS;

        //The same below High and Ultra
        private const int LEAN_MIST = 4, LEAN_BODY = 24, LEAN_DROPS = 28;
        private const int LEAN_QUADS = LEAN_MIST + LEAN_BODY + LEAN_DROPS;

        /// <summary>How far under the mean level the rock under the platform reaches, deeper than the swell's lowest trough (2.68:
        /// <c>SeaBackdrop.SWELL_REACH</c> times its amplitude, and the chop).</summary>
        internal const float STACK_DEPTH = 4.2f;

        private readonly GraphicsDevice _graphicsDevice;
        private readonly Effect _effect;
        private readonly BreakerStrikes _strikes;
        private readonly VertexBuffer _vertices;
        private readonly IndexBuffer _indices, _leanIndices;
        private readonly EffectTechnique _breakers, _stackTechnique;
        private readonly LatheMesh _stack;
        private readonly EffectParameter _view, _projection, _cameraPosition, _cameraRight, _cameraUp, _sunDirection, _sunColor,
            _zenith, _horizon, _registers;
        private readonly Vector4[] _drawn = new Vector4[MAX_DRAWN * 2];
        private readonly float[] _distances = new float[MAX_DRAWN];

        public SeaBreakers(GraphicsDevice graphicsDevice, ContentManager content, SeaSceneConfig config)
        {
            _graphicsDevice = graphicsDevice;
            _strikes = new BreakerStrikes(WALL_RADIUS, config.WaveAmplitude, config.WaveSpeed,
                SeaBackdrop.SEA_EXTENT / (SeaBackdrop.SEA_GRID_N - 1));

            _effect = content.Load<Effect>("Shaders/Breakers");
            _breakers = _effect.Techniques["Breakers"];
            _stackTechnique = _effect.Techniques["Stack"];
            _stack = new LatheMesh(graphicsDevice, StackProfile(config.LevelY), 128, 0.5f, irregularityPhase: 1.7f);
            _view = _effect.Parameters["View"];
            _projection = _effect.Parameters["Projection"];
            _cameraPosition = _effect.Parameters["CameraPosition"];
            _cameraRight = _effect.Parameters["CameraRight"];
            _cameraUp = _effect.Parameters["CameraUp"];
            _sunDirection = _effect.Parameters["SunDirection"];
            _sunColor = _effect.Parameters["SunColor"];
            _zenith = _effect.Parameters["ZenithColor"];
            _horizon = _effect.Parameters["HorizonColor"];
            _registers = _effect.Parameters["Strikes"];

            _effect.Parameters["FoamColor"].SetValue(config.FoamColor.ToVector3());
            _effect.Parameters["HorizonHazeDistance"].SetValue(config.HorizonHazeDistance);
            _effect.Parameters["SeaLevelY"].SetValue(config.LevelY);
            _effect.Parameters["WallRadius"].SetValue(WALL_RADIUS);
            _effect.Parameters["WindDirection"].SetValue(Vector2.Normalize(config.Wind.ToVector2()));

            _vertices = BuildVertices(graphicsDevice);
            _indices = BuildIndices(graphicsDevice, MIST, BODY, DROPS);
            _leanIndices = BuildIndices(graphicsDevice, LEAN_MIST, LEAN_BODY, LEAN_DROPS);
        }

        /// <summary>
        /// The rock the platform stands on, in the world's own heights: a ring from inside the drum's foot down under the swell's
        /// deepest trough and back up beside the drain, closed on itself. Its inner wall stands just outside the drain's bore:
        /// through the drain's glass, past the edge of the pool in it, a look down went under the water to the bright horizon.
        /// </summary>
        internal static LathePoint[] StackProfile(float seaLevelY)
        {
            const float inside = ArenaIsland.FUNNEL_TOP_RADIUS + 0.2f, outside = ArenaIsland.RADIUS - 1f;
            float top = ArenaIsland.TOP_Y - ArenaIsland.EDGE_HEIGHT + 0.2f;
            return new LathePoint[]
            {
                new(inside, top),
                new(outside, top, crease: true),
                new(outside - 0.1f, seaLevelY - 1.5f, wobble: 0.6f),
                new(outside - 0.5f, seaLevelY - 2.9f, wobble: 1f),
                new(outside - 1.8f, seaLevelY - STACK_DEPTH, crease: true, wobble: 1f),
                new(inside, seaLevelY - STACK_DEPTH, crease: true),
                new(inside, top)
            };
        }

        /// <summary>Draws the rock under the platform, opaque and writing depth: before the water, which lies over it.</summary>
        public void DrawStack(in SceneFrame frame)
        {
            _view.SetValue(frame.Camera.View);
            _projection.SetValue(frame.Camera.Projection);
            _cameraPosition.SetValue(frame.Camera.Position);
            _zenith.SetValue(frame.ZenithLinear);
            _horizon.SetValue(frame.HorizonLinear);

            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            _graphicsDevice.SetVertexBuffer(_stack.VertexBuffer);
            _graphicsDevice.Indices = _stack.IndexBuffer;
            _effect.CurrentTechnique = _stackTechnique;
            _stackTechnique.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _stack.PrimitiveCount);

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
        }

        /// <summary>
        /// Draws the strikes of <paramref name="part"/>, the farthest first, with the blend and the depth the scene's other
        /// grounded translucents are drawn with, and leaves the scene block's own states.
        /// </summary>
        /// <param name="fine">High and Ultra's whole bursts, or the lean ones.</param>
        public void Draw(in SceneFrame frame, GroundedPart part, bool fine)
        {
            _strikes.Advance(frame.Time);
            int count = Gather(_strikes, frame.Time, frame.Camera.Position, part, _drawn, _distances);
            if (count == 0) return;

            Matrix inverseView = Matrix.Invert(frame.Camera.View);
            _view.SetValue(frame.Camera.View);
            _projection.SetValue(frame.Camera.Projection);
            _cameraPosition.SetValue(frame.Camera.Position);
            _cameraRight.SetValue(inverseView.Right);
            _cameraUp.SetValue(inverseView.Up);
            _sunDirection.SetValue(frame.SunDirection);
            _sunColor.SetValue(frame.SunColor);
            _zenith.SetValue(frame.ZenithLinear);
            _horizon.SetValue(frame.HorizonLinear);
            _registers.SetValue(_drawn);
            frame.ApplyClouds?.Invoke(_effect);

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            _graphicsDevice.SetVertexBuffer(_vertices);
            _graphicsDevice.Indices = fine ? _indices : _leanIndices;
            _effect.CurrentTechnique = _breakers;
            _breakers.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, count * (fine ? QUADS : LEAN_QUADS) * 2);

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// Writes the strikes of <paramref name="part"/> a lens at <paramref name="lens"/> sees into <paramref name="registers"/>,
        /// two a strike as <c>Breakers.fx</c> reads them, the farthest first, and answers how many. Past what they hold
        /// (<see cref="MAX_DRAWN"/>, all but never reached) the oldest go undrawn: the least of their water is still up.
        /// </summary>
        internal static int Gather(BreakerStrikes strikes, float time, Vector3 lens, GroundedPart part, Vector4[] registers, float[] distances)
        {
            int count = 0;
            for (int i = 0; i < strikes.Count && count < registers.Length / 2; i++)
            {
                ref readonly BreakerStrike strike = ref strikes[i];
                Vector2 outward = BreakerStrikes.Outward(strike.Bearing);
                var position = new Vector3(outward.X * WALL_RADIUS, ArenaIsland.TOP_Y, outward.Y * WALL_RADIUS);
                if (part != GroundedPart.All && (part == GroundedPart.BeforeArena) != GroundedParts.StandsBeforeArena(position, lens)) continue;

                float distance = Vector3.Distance(position, lens);
                float seen = MathHelper.SmoothStep(0f, 1f, Math.Clamp((distance - NEAR_BLIND) / (NEAR_FULL - NEAR_BLIND), 0f, 1f));
                float age = time - strike.Time;
                if (seen <= 0f || age < 0f || age > strike.Life) continue;

                int at = count++;
                for (; at > 0 && distances[at - 1] < distance; at--) Move(registers, distances, at - 1, at);
                distances[at] = distance;
                registers[2 * at] = new Vector4(strike.Bearing, age, strike.Speed, strike.Seed);
                registers[2 * at + 1] = new Vector4(strike.HalfWidth, strike.Strength, seen, 0f);
            }

            return count;
        }

        private static void Move(Vector4[] registers, float[] distances, int from, int to)
        {
            distances[to] = distances[from];
            registers[2 * to] = registers[2 * from];
            registers[2 * to + 1] = registers[2 * from + 1];
        }

        //Every burst the same quads; the shader turns their rolls with the strike's own
        private static VertexBuffer BuildVertices(GraphicsDevice device)
        {
            var vertices = new BreakerVertex[MAX_DRAWN * QUADS * 4];
            var random = new Random(1267);
            var rolls = new Vector4[QUADS];
            for (int q = 0; q < QUADS; q++)
                rolls[q] = new Vector4(random.NextSingle(), random.NextSingle(), random.NextSingle(), random.NextSingle());

            for (int strike = 0, v = 0; strike < MAX_DRAWN; strike++)
                for (int q = 0; q < QUADS; q++)
                {
                    float kind = q < MIST ? 0f : q < MIST + BODY ? 1f : 2f;
                    vertices[v++] = new BreakerVertex(new Vector4(-1f, 1f, strike, kind), rolls[q]);
                    vertices[v++] = new BreakerVertex(new Vector4(1f, 1f, strike, kind), rolls[q]);
                    vertices[v++] = new BreakerVertex(new Vector4(-1f, -1f, strike, kind), rolls[q]);
                    vertices[v++] = new BreakerVertex(new Vector4(1f, -1f, strike, kind), rolls[q]);
                }

            var buffer = new VertexBuffer(device, BreakerVertex.Declaration, vertices.Length, BufferUsage.WriteOnly);
            buffer.SetData(vertices);
            return buffer;
        }

        //The first so many of each kind, burst after burst
        private static IndexBuffer BuildIndices(GraphicsDevice device, int mist, int body, int drops)
        {
            var indices = new short[MAX_DRAWN * (mist + body + drops) * 6];
            int i = 0;
            for (int strike = 0; strike < MAX_DRAWN; strike++)
            {
                Add(strike, 0, mist);
                Add(strike, MIST, body);
                Add(strike, MIST + BODY, drops);
            }

            var buffer = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            buffer.SetData(indices);
            return buffer;

            void Add(int strike, int first, int count)
            {
                for (int q = first; q < first + count; q++)
                {
                    int v = (strike * QUADS + q) * 4;
                    indices[i++] = (short)v; indices[i++] = (short)(v + 1); indices[i++] = (short)(v + 2);
                    indices[i++] = (short)(v + 2); indices[i++] = (short)(v + 1); indices[i++] = (short)(v + 3);
                }
            }
        }

        public void Dispose()
        {
            _stack?.Dispose();
            _vertices?.Dispose();
            _indices?.Dispose();
            _leanIndices?.Dispose();
        }

        private struct BreakerVertex : IVertexType
        {
            public Vector4 Place, Rolls;

            public BreakerVertex(Vector4 place, Vector4 rolls)
            {
                Place = place;
                Rolls = rolls;
            }

            public static readonly VertexDeclaration Declaration = new(
                new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0),
                new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));

            readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
        }
    }
}
