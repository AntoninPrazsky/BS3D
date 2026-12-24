using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The confetti and the cold sparks of the big top's celebration (#1401): what <c>Circus.fx</c>, one full-screen pass behind the
    /// arena, cannot draw. Two static buffers built at load and at most two draw calls a part (<c>CircusShow.fx</c>), every
    /// particle a pure function of the show's second, so nothing is simulated, allocated or uploaded in a frame.
    /// <para>
    /// <b>The counts are the caps.</b> A show draws <see cref="PIECES"/> pieces and <see cref="SPARKS_PER_JET"/> sparks a jet, a finished
    /// chapter's <see cref="GRAND_PIECES"/> and the jets once more, and there is no more in the buffers. When each lives is
    /// <see cref="CircusCelebration"/>'s, and none outlives <see cref="CircusCelebration.Length"/>.
    /// </para>
    /// <para>
    /// <b>The paper is lit by the beams that are drawn</b>: the spots' own positions, directions and colours this frame, so it
    /// takes a beam's colour where it falls through one and flashes as it turns. There is no real light in it: the scene's
    /// eighth <see cref="SceneLights"/> slot stays a blast's.
    /// </para>
    /// </summary>
    internal sealed class CircusShowParticles : IDisposable
    {
        /// <summary>
        /// The pieces of confetti of an ordinary show, and of a finished chapter's. Few enough that the beams and the jets are
        /// seen through the fall and the result page's lettering stands clear before it: at 2600 and 5000 the owner found it
        /// needlessly many.
        /// </summary>
        internal const int PIECES = 1700, GRAND_PIECES = 3300;

        //How many of a puff's pieces leave in the first round, which is seen from under it as they arrive in the frame, against
        //the later ones, which the page's lens is looking at the crown for
        private const float FIRST_PUFF_SHARE = 0.42f;

        /// <summary>The jets round the tub, and the sparks one of them throws in a burst.</summary>
        internal const int JETS = 8, SPARKS_PER_JET = 560;

        //One quad a jet for the light at its foot
        private const int QUADS_PER_JET = SPARKS_PER_JET + 1;

        internal const int MAX_SPARK_QUADS = JETS * QUADS_PER_JET * CircusCelebration.GRAND_JET_BURSTS;

        /// <summary>How far out the jets stand: on the tub's cap, just inside its rim (<see cref="ArenaIsland.RADIUS"/>).</summary>
        internal const float JET_RADIUS = ArenaIsland.RADIUS - 1.4f;

        //How fast a spark leaves, and how far off straight up (the tangent)
        private const float SPARK_SPEED_MIN = 25f, SPARK_SPEED_MAX = 47f;
        private const float SPARK_SPREAD = 0.11f;
        private const float SPARK_LIFE_MIN = 0.45f;

        //A jet comes up to its height over the first of its burst and sinks over the last of it, rather than being cut
        private const float JET_RISE = 0.14f, JET_SINK = 0.3f, JET_LOW = 0.4f;

        //Where the crown lets the paper go: just inside its ring, under the band of lamps
        private const float RELEASE_INSET = 1.2f, RELEASE_DROP = 2.5f;

        //The push outwards, and how much of it is downwards with it. ⚠ The canvas falls away from the crown two units for every
        //three out and writes no depth, so paper thrown any flatter than that is seen outside the tent.
        private const float PUSH_OUT_MIN = 2f, PUSH_OUT_MAX = 27f;
        private const float PUSH_DOWN_SHARE = 0.85f, PUSH_DOWN = 1.5f;

        //A piece's terminal speed: from the crown to the tub in ten seconds or so
        private const float FALL_MIN = 5.6f, FALL_MAX = 8.6f;

        //The path's drag, CircusShow.fx's: the lives are worked out from it
        private const float CONFETTI_DRAG = 1.1f;

        //How far over what it falls to a piece is gone
        private const float LANDING_CLEARANCE = 0.4f;

        /// <summary>Half-extents of a piece of the size 1 (<see cref="ConfettiPaper"/>).</summary>
        internal static Vector2 PieceHalfSize => ConfettiPaper.HalfSize(ConfettiPaper.LENGTH_ACROSS_THE_TENT);

        //The light on the paper outside the beams, over the house's and of the bulbs' warm colour
        private const float PAPER_HOUSE = 1.9f;
        private static readonly Vector3 PAPER_BULBS = new(0.15f, 0.095f, 0.045f);

        //Gold twice, so half the paper is
        private static readonly Vector3[] PAPERS =
        {
            new(1.00f, 0.60f, 0.12f),
            new(0.86f, 0.05f, 0.04f),
            new(1.00f, 0.60f, 0.12f),
            new(0.92f, 0.88f, 0.80f),
        };

        private readonly GraphicsDevice _device;
        private readonly Effect _effect;
        private readonly EffectTechnique _confettiTechnique, _sparksTechnique;
        private readonly EffectParameter _view, _projection, _cameraPosition, _cameraRight, _cameraUp;
        private readonly EffectParameter _showSeconds, _partSide, _pixelAngle, _spots, _paperLight;

        private readonly VertexBuffer _confettiVertices, _sparkVertices;
        private readonly IndexBuffer _indices;

        //The spots as the shader takes them, written in place
        private readonly Vector4[] _spotData = new Vector4[CircusBackdrop.SPOT_COUNT * 3];
        private readonly float _cosOuter, _cosInner, _reachSquared;

        public CircusShowParticles(GraphicsDevice device, Effect effect, CircusSceneConfig config, float cosOuter, float cosInner, float spotReach)
        {
            _device = device;
            _effect = effect;
            _cosOuter = cosOuter;
            _cosInner = cosInner;
            _reachSquared = spotReach * spotReach;

            _confettiTechnique = effect.Techniques["CircusConfetti"];
            _sparksTechnique = effect.Techniques["CircusSparks"];
            _view = effect.Parameters["View"];
            _projection = effect.Parameters["Projection"];
            _cameraPosition = effect.Parameters["CameraPosition"];
            _cameraRight = effect.Parameters["CameraRight"];
            _cameraUp = effect.Parameters["CameraUp"];
            _showSeconds = effect.Parameters["ShowSeconds"];
            _partSide = effect.Parameters["PartSide"];
            _pixelAngle = effect.Parameters["PixelAngle"];
            _spots = effect.Parameters["Spots"];
            _paperLight = effect.Parameters["PaperLight"];
            effect.Parameters["PaperSize"].SetValue(PieceHalfSize);

            _confettiVertices = Vertices(BuildConfetti(config), ConfettiVertex.Declaration);
            _sparkVertices = Vertices(BuildSparks(), SparkVertex.Declaration);
            _indices = BuildIndices(Math.Max(GRAND_PIECES, MAX_SPARK_QUADS));
        }

        /// <summary>
        /// Draws what of the show at <paramref name="show"/> seconds belongs to <paramref name="part"/>: the far side of the tub's middle
        /// <see cref="GroundedPart.BehindArena"/>, the lens's own side <see cref="GroundedPart.BeforeArena"/>, each particle in one of
        /// the two. The device's states are left as they were found.
        /// </summary>
        public void Draw(in SceneFrame frame, GroundedPart part, float show, bool grand, Vector3 house,
            Vector3[] spotPositions, Vector3[] spotDirections, Vector3[] spotColors)
        {
            Matrix view = frame.Camera.View;
            _view.SetValue(view);
            _projection.SetValue(frame.Camera.Projection);
            _cameraPosition.SetValue(frame.Camera.Position);
            _showSeconds.SetValue(show);
            _partSide.SetValue(part switch { GroundedPart.BehindArena => -1f, GroundedPart.BeforeArena => 1f, _ => 0f });

            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;
            RasterizerState raster = _device.RasterizerState;
            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.Indices = _indices;

            if (JetsBurn(show, grand))
            {
                _cameraRight.SetValue(new Vector3(view.M11, view.M21, view.M31));
                _cameraUp.SetValue(new Vector3(view.M12, view.M22, view.M32));
                _pixelAngle.SetValue(2f / MathF.Max(frame.Camera.Projection.M22 * _device.Viewport.Height, 1f));
                DrawQuads(_sparkVertices, _sparksTechnique, SparkQuads(grand));
            }

            for (int i = 0; i < CircusBackdrop.SPOT_COUNT; i++)
            {
                _spotData[i * 3] = new Vector4(spotPositions[i], _cosOuter);
                _spotData[i * 3 + 1] = new Vector4(spotDirections[i], _cosInner);
                _spotData[i * 3 + 2] = new Vector4(spotColors[i], _reachSquared);
            }

            _spots.SetValue(_spotData);
            _paperLight.SetValue(house * PAPER_HOUSE + PAPER_BULBS);
            DrawQuads(_confettiVertices, _confettiTechnique, grand ? GRAND_PIECES : PIECES);

            _device.BlendState = blend;
            _device.DepthStencilState = depth;
            _device.RasterizerState = raster;
        }

        /// <summary>How many quads of the spark buffer a show draws: a burst's jets, then the next one's.</summary>
        internal static int SparkQuads(bool grand) => JETS * QUADS_PER_JET * new CircusCelebration(grand).JetBursts;

        /// <summary>Whether a spark is in the air: between the bursts, and after them, the sparks are not drawn at all.</summary>
        internal static bool JetsBurn(float show, bool grand)
        {
            for (int burst = 0; burst < new CircusCelebration(grand).JetBursts; burst++)
            {
                float into = show - CircusCelebration.JetsFrom(burst);
                if (into > 0f && into < CircusCelebration.JET_SECONDS + CircusCelebration.SPARK_LIFE_SECONDS) return true;
            }

            return false;
        }

        private void DrawQuads(VertexBuffer vertices, EffectTechnique technique, int quads)
        {
            _device.SetVertexBuffer(vertices);
            _effect.CurrentTechnique = technique;
            technique.Passes[0].Apply();
            _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, quads * 2);
        }

        /// <summary>
        /// Every piece's constants, four alike vertices a piece but for the corner. The ordinary show's <see cref="PIECES"/> come first; what
        /// follows is the finished chapter's: the third round's puff, and more in the first two.
        /// </summary>
        internal static ConfettiVertex[] BuildConfetti(CircusSceneConfig config)
        {
            CircusTentConfig tent = config.Tent;
            ConfettiVertex[] vertices = new ConfettiVertex[GRAND_PIECES * 4];
            Random random = new(1401);
            float Next() => (float)random.NextDouble();

            int first = (int)(PIECES * FIRST_PUFF_SHARE);
            int second = PIECES - first;

            for (int piece = 0; piece < GRAND_PIECES; piece++)
            {
                int round = piece < first ? 0 : piece < PIECES ? 1 : piece < PIECES + second ? 2 : piece % 2;

                //Squared, so most of a puff leaves at once and the rest trickles after it
                float late = Next();
                float birth = CircusCelebration.ConfettiFrom(round) + CircusCelebration.CONFETTI_PUFF_SECONDS * late * late;

                float bearing = Next() * MathHelper.TwoPi;
                float out0 = tent.CrownRadius - RELEASE_INSET * (1f + 2f * Next());
                Vector3 outwards = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing));
                Vector3 start = outwards * out0 + Vector3.Up * (tent.CrownY - RELEASE_DROP);

                float push = MathHelper.Lerp(PUSH_OUT_MIN, PUSH_OUT_MAX, Next());
                Vector3 velocity = outwards * push + Vector3.Down * (push * PUSH_DOWN_SHARE + PUSH_DOWN);
                float fall = MathHelper.Lerp(FALL_MIN, FALL_MAX, Next());

                //Held off the vertical, or it would never turn its edge to the lens (Confetti.cs)
                Vector3 axis = new(Next() * 2f - 1f, (Next() * 2f - 1f) * 0.35f, Next() * 2f - 1f);
                axis = axis.LengthSquared() < 1e-4f ? Vector3.UnitX : Vector3.Normalize(axis);
                float phase = Next() * MathHelper.TwoPi;
                float size = ConfettiPaper.Scale(Next()), spin = 0.55f + 0.9f * Next();
                Vector3 paper = PAPERS[random.Next(PAPERS.Length)];

                float life = MathF.Min(LandsAfter(start, velocity, fall, config.Ring.FloorY), CircusCelebration.CONFETTI_LIFE_SECONDS);

                for (int corner = 0; corner < 4; corner++)
                    vertices[piece * 4 + corner] = new ConfettiVertex
                    {
                        Start = new Vector4(start, birth),
                        Velocity = new Vector4(velocity, life),
                        Axis = new Vector4(axis, phase),
                        Tint = new Vector4(paper, fall),
                        Corner = new Vector4(corner is 0 or 3 ? -1f : 1f, corner < 2 ? 1f : -1f, size, spin)
                    };
            }

            return vertices;
        }

        /// <summary>When a piece comes down to the tub's cap, or past it to the sawdust, by bisection of its path: it only ever falls.</summary>
        private static float LandsAfter(Vector3 start, Vector3 push, float terminal, float floorY)
        {
            float early = 0f, late = 60f;
            for (int i = 0; i < 24; i++)
            {
                float t = 0.5f * (early + late);
                Vector3 at = ConfettiPosition(start, push, terminal, t);
                bool overTub = at.X * at.X + at.Z * at.Z < ArenaIsland.RADIUS * ArenaIsland.RADIUS;
                if (at.Y > (overTub ? ArenaIsland.TOP_Y : floorY) + LANDING_CLEARANCE) early = t;
                else late = t;
            }

            return early;
        }

        /// <summary>Where a piece is <paramref name="t"/> seconds after the crown let it go, before its wander: <c>ConfettiPosition</c> in <c>CircusShow.fx</c>.</summary>
        internal static Vector3 ConfettiPosition(Vector3 start, Vector3 push, float terminal, float t)
        {
            float slip = (1f - MathF.Exp(-CONFETTI_DRAG * t)) / CONFETTI_DRAG;
            Vector3 p = start + push * slip;
            p.Y -= terminal * (t - slip);
            return p;
        }

        /// <summary>Every spark's constants, a burst after a burst and in it a jet after a jet, each jet's glow last.</summary>
        internal static SparkVertex[] BuildSparks()
        {
            SparkVertex[] vertices = new SparkVertex[MAX_SPARK_QUADS * 4];
            Random random = new(14010);
            float Next() => (float)random.NextDouble();

            int quad = 0;
            for (int burst = 0; burst < CircusCelebration.GRAND_JET_BURSTS; burst++)
                for (int jet = 0; jet < JETS; jet++)
                {
                    float bearing = (jet + 0.5f) * MathHelper.TwoPi / JETS;
                    Vector3 nozzle = new(MathF.Cos(bearing) * JET_RADIUS, ArenaIsland.TOP_Y, MathF.Sin(bearing) * JET_RADIUS);
                    float from = CircusCelebration.JetsFrom(burst);

                    for (int spark = 0; spark < SPARKS_PER_JET; spark++)
                    {
                        float into = (spark + Next()) / SPARKS_PER_JET;
                        float height = MathHelper.Lerp(JET_LOW, 1f, MathHelper.SmoothStep(0f, 1f, into / JET_RISE)
                            * MathHelper.SmoothStep(0f, 1f, (1f - into) / JET_SINK));

                        float turn = Next() * MathHelper.TwoPi, off = SPARK_SPREAD * MathF.Sqrt(Next());
                        Vector3 way = Vector3.Normalize(new Vector3(MathF.Cos(turn) * off, 1f, MathF.Sin(turn) * off));
                        float speed = MathHelper.Lerp(SPARK_SPEED_MIN, SPARK_SPEED_MAX, Next()) * height;
                        float life = MathHelper.Lerp(SPARK_LIFE_MIN, CircusCelebration.SPARK_LIFE_SECONDS, Next());

                        AddSpark(vertices, quad++, new Vector4(nozzle, from + into * CircusCelebration.JET_SECONDS),
                            new Vector4(way * speed, life), Next(), glow: 0f);
                    }

                    AddSpark(vertices, quad++, new Vector4(nozzle, from),
                        new Vector4(0f, 0f, 0f, CircusCelebration.JET_SECONDS + 0.5f * CircusCelebration.SPARK_LIFE_SECONDS), Next(), glow: 1f);
                }

            return vertices;
        }

        private static void AddSpark(SparkVertex[] vertices, int quad, Vector4 origin, Vector4 velocity, float random, float glow)
        {
            for (int corner = 0; corner < 4; corner++)
                vertices[quad * 4 + corner] = new SparkVertex
                {
                    Origin = origin,
                    Velocity = velocity,
                    Corner = new Vector4(corner is 0 or 3 ? -1f : 1f, corner < 2 ? 1f : -1f, random, glow)
                };
        }

        private VertexBuffer Vertices<T>(T[] data, VertexDeclaration declaration) where T : struct
        {
            VertexBuffer buffer = new(_device, declaration, data.Length, BufferUsage.WriteOnly);
            buffer.SetData(data);
            return buffer;
        }

        //One index buffer for both: two triangles a quad. Four vertices a quad in 16 bits, so no buffer here may pass 16 384 quads
        private IndexBuffer BuildIndices(int quads)
        {
            ushort[] indices = new ushort[quads * 6];
            for (int quad = 0; quad < quads; quad++)
            {
                int v = quad * 4, n = quad * 6;
                indices[n] = (ushort)v;
                indices[n + 1] = (ushort)(v + 1);
                indices[n + 2] = (ushort)(v + 2);
                indices[n + 3] = (ushort)v;
                indices[n + 4] = (ushort)(v + 2);
                indices[n + 5] = (ushort)(v + 3);
            }

            IndexBuffer buffer = new(_device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            buffer.SetData(indices);
            return buffer;
        }

        public void Dispose()
        {
            _confettiVertices.Dispose();
            _sparkVertices.Dispose();
            _indices.Dispose();
        }

        /// <summary>One corner of a piece of confetti; the fields are <c>ConfettiInput</c>'s in <c>CircusShow.fx</c>.</summary>
        internal struct ConfettiVertex
        {
            public Vector4 Start, Velocity, Axis, Tint, Corner;
            public static readonly VertexDeclaration Declaration = DeclarationOf(5);
        }

        /// <summary>One corner of a spark; the fields are <c>SparkInput</c>'s in <c>CircusShow.fx</c>.</summary>
        internal struct SparkVertex
        {
            public Vector4 Origin, Velocity, Corner;
            public static readonly VertexDeclaration Declaration = DeclarationOf(3);
        }

        private static VertexDeclaration DeclarationOf(int vectors)
        {
            VertexElement[] elements = new VertexElement[vectors];
            for (int i = 0; i < vectors; i++)
                elements[i] = new VertexElement(i * 16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, i);
            return new VertexDeclaration(elements);
        }
    }
}
