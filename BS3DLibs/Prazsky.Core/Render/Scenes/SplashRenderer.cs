using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Draws a water's <see cref="WaterSplashes"/> (#1361): the ring each ball leaves on the surface and the small crown of drops it
    /// throws up, by <c>Breakers.fx</c>, whose white water this is. Each of the four waters owns one, over its own clone of that
    /// effect, so none leaves its light in another's slots; the cavern lays its rings itself, through <c>Cavern.fx</c>, for they
    /// bend its mirror.
    /// <para>
    /// One static buffer for every splash there can be, the splashes' places and ages in the effect's registers. <b>With no
    /// splash live nothing is set and nothing is drawn.</b>
    /// </para>
    /// </summary>
    internal sealed class SplashRenderer : IDisposable
    {
        //What a crown is made of: the torn sheet, then the drops over it
        private const int SHEET = 26, DROPS = 46, QUADS = SHEET + DROPS;

        //A ring's square, in cells a side: enough to lie on the back of a wave
        private const int CELLS = 8;

        /// <summary>The registers a splash takes, <c>SPLASH_REGISTERS</c> in <c>Splash.fxh</c>.</summary>
        internal const int SPLASH_REGISTERS = 4;

        //A splash this near the lens is not drawn, and one this far off is drawn whole, world units
        private const float NEAR_BLIND = 3f, NEAR_FULL = 7f;

        private readonly GraphicsDevice _graphicsDevice;
        private readonly Effect _effect;
        private readonly EffectTechnique _crown, _ring;
        private readonly EffectParameter _view, _projection, _cameraPosition, _cameraRight, _cameraUp, _sunDirection, _sunColor,
            _zenith, _horizon, _registers, _ringHole;
        private readonly VertexBuffer _crownVertices, _ringVertices;
        private readonly IndexBuffer _crownIndices, _ringIndices;
        private readonly float _crownScale;
        private readonly Vector4[] _drawn = new Vector4[WaterSplashes.CAPACITY * SPLASH_REGISTERS];

        /// <param name="foam">White water's own colour there, linear.</param>
        /// <param name="hazeDistance">How far off the water is all haze.</param>
        /// <param name="crownScale">How many times the size a ball throws its crown everywhere else (#1422). The ring keeps its own.</param>
        public SplashRenderer(GraphicsDevice graphicsDevice, ContentManager content, Vector3 foam, float hazeDistance, float crownScale = 1f)
        {
            _crownScale = crownScale;
            _graphicsDevice = graphicsDevice;
            _effect = content.Load<Effect>("Shaders/Breakers").Clone();
            _crown = _effect.Techniques["Splash"];
            _ring = _effect.Techniques["SplashRing"];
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
            _ringHole = _effect.Parameters["RingHole"];
            _effect.Parameters["FoamColor"].SetValue(foam);
            _effect.Parameters["HorizonHazeDistance"].SetValue(hazeDistance);

            BuildCrowns(graphicsDevice, out _crownVertices, out _crownIndices);
            BuildRings(graphicsDevice, out _ringVertices, out _ringIndices);
        }

        /// <summary>Lays the rings on the water of <paramref name="surface"/>, right after it is drawn and before
        /// what is drawn over it. A thing drawn before the water hides by its depth what of a ring is behind it.</summary>
        /// <param name="surface">The water's waves, or null for water that lies still.</param>
        /// <param name="ringHole">The radius of the hole cut out of the water round the island, and the pool's inside it.</param>
        public void DrawRings(in SceneFrame frame, WaterSplashes splashes, SeaSurface surface, Vector2 ringHole)
        {
            int count = Gather(splashes, frame, surface, GroundedPart.All, _drawn);
            if (count == 0) return;

            SetFrame(frame);
            _ringHole.SetValue(ringHole);
            Draw(_ring, _ringVertices, _ringIndices, count * CELLS * CELLS * 2);
        }

        /// <summary>Draws the crowns of <paramref name="part"/>, with the scene's other grounded translucents.</summary>
        public void DrawCrowns(in SceneFrame frame, WaterSplashes splashes, SeaSurface surface, GroundedPart part)
        {
            int count = Gather(splashes, frame, surface, part, _drawn);
            if (count == 0) return;

            SetFrame(frame);
            Draw(_crown, _crownVertices, _crownIndices, count * QUADS * 2);
        }

        /// <summary>
        /// Draws the crowns under a cave's light, for a lens the caller states: the cavern draws them twice, the second time as its
        /// lake mirrors them.
        /// </summary>
        /// <param name="registers">The splashes as the cavern gathered them.</param>
        public void DrawCrowns(in Matrix view, in Matrix projection, Vector3 eye, Vector4[] registers, int count, Vector3 haze)
        {
            Matrix inverseView = Matrix.Invert(view);
            _view.SetValue(view);
            _projection.SetValue(projection);
            _cameraPosition.SetValue(eye);
            _cameraRight.SetValue(inverseView.Right);
            _cameraUp.SetValue(inverseView.Up);
            _sunDirection.SetValue(Vector3.Up);
            _sunColor.SetValue(Vector3.Zero);
            _horizon.SetValue(haze);
            _registers.SetValue(registers);
            Draw(_crown, _crownVertices, _crownIndices, count * QUADS * 2);
        }

        /// <summary>
        /// Lays the rings through a caller's own technique, whose registers it has set: the cavern's, in <c>Cavern.fx</c>. The states
        /// are the caller's too.
        /// </summary>
        public void DrawRings(EffectTechnique technique, int count)
        {
            _graphicsDevice.SetVertexBuffer(_ringVertices);
            _graphicsDevice.Indices = _ringIndices;
            technique.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, count * CELLS * CELLS * 2);
        }

        private void SetFrame(in SceneFrame frame)
        {
            Matrix inverseView = Matrix.Invert(frame.Camera.View);
            _view.SetValue(frame.Camera.View);
            _projection.SetValue(frame.Camera.Projection);
            _cameraPosition.SetValue(frame.Camera.Position);
            _cameraRight.SetValue(inverseView.Right);
            _cameraUp.SetValue(inverseView.Up);
            _sunDirection.SetValue(frame.SunDirection);
            _sunColor.SetValue(frame.SunColor);
            _zenith?.SetValue(frame.ZenithLinear);
            _horizon.SetValue(frame.HorizonLinear);
            _registers.SetValue(_drawn);
            frame.ApplyClouds?.Invoke(_effect);
        }

        //Premultiplied, depth read and none written, and the scene block's own states back
        private void Draw(EffectTechnique technique, VertexBuffer vertices, IndexBuffer indices, int triangles)
        {
            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            _graphicsDevice.SetVertexBuffer(vertices);
            _graphicsDevice.Indices = indices;
            technique.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, triangles);

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        //The live splashes on the wave each was made on, as it stands now. In no order: they are all the same white, and two that
        //overlap look the same either way round
        private int Gather(WaterSplashes splashes, in SceneFrame frame, SeaSurface surface, GroundedPart part, Vector4[] registers)
        {
            Vector3 lens = frame.Camera.Position, light = (frame.ZenithLinear + frame.HorizonLinear) * 0.5f;
            int count = 0;
            for (int i = 0; i < WaterSplashes.CAPACITY; i++)
            {
                if (!splashes.IsLive(i, frame.Time)) continue;
                ref readonly WaterSplash splash = ref splashes[i];
                if (part != GroundedPart.All && (part == GroundedPart.BeforeArena) != GroundedParts.StandsBeforeArena(splash.At, lens)) continue;

                float age = frame.Time - splash.Time;
                Vector3 centre = splash.At;
                Vector4 lie = Vector4.Zero;
                surface?.Patch(new Vector2(splash.At.X, splash.At.Z), frame.Time, 1f + 1.5f * age, out centre, out lie);
                if (Write(registers, count, splash, age, centre, lie, light, lens, _crownScale)) count++;
            }
            return count;
        }

        /// <summary>Writes one splash into place <paramref name="at"/> of <paramref name="registers"/> as the shaders read it; false when
        /// it is too near the lens to be drawn.</summary>
        /// <param name="crownScale">How many times a ball's own size the crown is thrown.</param>
        internal static bool Write(Vector4[] registers, int at, in WaterSplash splash, float age, Vector3 centre, Vector4 lie, Vector3 light,
            Vector3 lens, float crownScale = 1f)
        {
            float seen = Math.Clamp((Vector3.Distance(centre, lens) - NEAR_BLIND) / (NEAR_FULL - NEAR_BLIND), 0f, 1f);
            if (seen <= 0f) return false;

            at *= SPLASH_REGISTERS;
            registers[at] = new Vector4(centre, age);
            registers[at + 1] = new Vector4(splash.Strength, splash.Seed, seen, crownScale);
            registers[at + 2] = lie;
            registers[at + 3] = new Vector4(light, 0f);
            return true;
        }

        //Every crown the same quads, turned by the splash's own roll in the shader
        private static void BuildCrowns(GraphicsDevice device, out VertexBuffer vertexBuffer, out IndexBuffer indexBuffer)
        {
            var vertices = new SplashVertex[WaterSplashes.CAPACITY * QUADS * 4];
            var indices = new short[WaterSplashes.CAPACITY * QUADS * 6];
            var random = new Random(1361);
            var rolls = new Vector4[QUADS];
            for (int q = 0; q < QUADS; q++)
                rolls[q] = new Vector4(random.NextSingle(), random.NextSingle(), random.NextSingle(), random.NextSingle());

            int v = 0, i = 0;
            for (int splash = 0; splash < WaterSplashes.CAPACITY; splash++)
                for (int q = 0; q < QUADS; q++)
                {
                    float kind = q < SHEET ? 1f : 2f;
                    indices[i++] = (short)v; indices[i++] = (short)(v + 1); indices[i++] = (short)(v + 2);
                    indices[i++] = (short)(v + 2); indices[i++] = (short)(v + 1); indices[i++] = (short)(v + 3);
                    vertices[v++] = new SplashVertex(new Vector4(-1f, 1f, splash, kind), rolls[q]);
                    vertices[v++] = new SplashVertex(new Vector4(1f, 1f, splash, kind), rolls[q]);
                    vertices[v++] = new SplashVertex(new Vector4(-1f, -1f, splash, kind), rolls[q]);
                    vertices[v++] = new SplashVertex(new Vector4(1f, -1f, splash, kind), rolls[q]);
                }

            Fill(device, vertices, indices, out vertexBuffer, out indexBuffer);
        }

        private static void BuildRings(GraphicsDevice device, out VertexBuffer vertexBuffer, out IndexBuffer indexBuffer)
        {
            const int side = CELLS + 1;
            var vertices = new SplashVertex[WaterSplashes.CAPACITY * side * side];
            var indices = new short[WaterSplashes.CAPACITY * CELLS * CELLS * 6];

            int v = 0, i = 0;
            for (int splash = 0; splash < WaterSplashes.CAPACITY; splash++)
                for (int row = 0; row < side; row++)
                    for (int column = 0; column < side; column++)
                    {
                        if (row < CELLS && column < CELLS)
                        {
                            indices[i++] = (short)v; indices[i++] = (short)(v + 1); indices[i++] = (short)(v + side);
                            indices[i++] = (short)(v + side); indices[i++] = (short)(v + 1); indices[i++] = (short)(v + side + 1);
                        }
                        vertices[v++] = new SplashVertex(new Vector4(2f * column / CELLS - 1f, 2f * row / CELLS - 1f, splash, 0f), Vector4.Zero);
                    }

            Fill(device, vertices, indices, out vertexBuffer, out indexBuffer);
        }

        private static void Fill(GraphicsDevice device, SplashVertex[] vertices, short[] indices, out VertexBuffer vertexBuffer, out IndexBuffer indexBuffer)
        {
            vertexBuffer = new VertexBuffer(device, SplashVertex.Declaration, vertices.Length, BufferUsage.WriteOnly);
            vertexBuffer.SetData(vertices);
            indexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            indexBuffer.SetData(indices);
        }

        public void Dispose()
        {
            _effect?.Dispose();
            _crownVertices?.Dispose();
            _crownIndices?.Dispose();
            _ringVertices?.Dispose();
            _ringIndices?.Dispose();
        }

        private struct SplashVertex : IVertexType
        {
            public Vector4 Place, Rolls;

            public SplashVertex(Vector4 place, Vector4 rolls)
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
