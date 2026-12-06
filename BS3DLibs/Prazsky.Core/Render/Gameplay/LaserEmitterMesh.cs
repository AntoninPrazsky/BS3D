using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// One of the four laser emitters mounted inside the drain's funnel (#874), in five parts so that each material is a
    /// draw of its own: the gold <see cref="Part.Seat"/> on the drain's ring (#1296), the iron <see cref="Part.Pedestal"/>
    /// that stands in it with the screws that hold it, the swivel <see cref="Part.Yoke"/> (two arms and a pin through the
    /// housing, the gun's trunnion language), the short ribbed <see cref="Part.Housing"/> and the glass
    /// <see cref="Part.Lens"/> set into its muzzle. The drawn references were a
    /// stubby cast-iron barrel with a thick rimmed lens, a ribbed collar behind it and a swivel on a round foot; every
    /// figure below is read off that.
    /// <para>
    /// <b>The seat is the ring's, and a place made for the emitter.</b> Until #1296 an iron flange stood over the edge of
    /// the gold, half of it on the glass, and nothing said what held it there. Now the ring runs on under all of it, and the
    /// seat is a turned piece of the same gold: a plate screwed to the ring, a raised cup in its middle, and in the cup a
    /// recess with the swivel's hub standing in it, a dark gap round it. What feeds the lamp comes up through the ring.
    /// </para>
    /// <para>
    /// <b>Two frames.</b> The seat, the pedestal and the yoke are modelled in the <i>stand</i> frame: the origin on the foot
    /// (the point on the glass under the middle of the seat), +Y out of the surface it stands on, the pin along +X. The housing
    /// and the lens are modelled in the <i>housing</i> frame: the emission axis is +Y, the rear face at 0, the lens at
    /// <see cref="LENS_APEX_Y"/>; the layout (<c>LaserEmitterRing</c> in the game library) swings that axis about the
    /// pin at <see cref="PIVOT_Y"/> off the foot until it points at its corner of the floor net.
    /// </para>
    /// <para>
    /// <b>The yoke is tall enough for the housing to point straight out of its foot.</b> Set on the funnel's wall, the
    /// emitter aims roughly along the glass's normal (the corners stand up and in from it), so the housing turns on its
    /// pin to within half a right angle of the arms instead of lying across them; with the pin at
    /// <see cref="PIVOT_Y"/> the tail behind it (<see cref="PIVOT_ALONG"/>) clears the pedestal's cup however it is aimed.
    /// </para>
    /// <para>
    /// Wound clockwise from outside, like every procedural mesh: the lathes by their profile direction (a closed
    /// cross-section traced front, outside, back), the yoke through <see cref="MeshBuilder"/>, which corrects each face
    /// against the normal it is meant to show. <c>WindingCheck</c> judges the four.
    /// </para>
    /// </summary>
    public sealed class LaserEmitterMesh : IProceduralMesh, IDisposable
    {
        public enum Part { Seat, Pedestal, Yoke, Housing, Lens }

        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        /// <summary>The seat's outer radius: the footprint the emitter takes of the ring it is fixed to.</summary>
        public const float FOOT_RADIUS = 0.57f;

        /// <summary>
        /// How far off the foot the pin runs through the housing: the tail behind the pin (<see cref="PIVOT_ALONG"/>)
        /// plus the pedestal it has to clear when the housing points straight out of the foot, and a margin.
        /// </summary>
        public const float PIVOT_Y = 0.95f;

        /// <summary>The top of the yoke's saddle, off the foot: what the housing's tail has to clear however it is aimed.</summary>
        public const float PEDESTAL_TOP = 0.30f;

        /// <summary>The radius of the seat's cup, all of which lies under <see cref="PEDESTAL_TOP"/>.</summary>
        public const float CUP_RADIUS = 0.345f;

        /// <summary>Where along the housing's axis (from its rear face) the pin crosses it.</summary>
        public const float PIVOT_ALONG = 0.55f;

        /// <summary>The housing's body radius.</summary>
        public const float BODY_RADIUS = 0.38f;

        /// <summary>The collar's radius at the muzzle end: the widest the housing gets.</summary>
        public const float COLLAR_RADIUS = 0.46f;

        /// <summary>Where the lens's convex face crests on the housing's axis, from its rear face: the point the beam leaves from.</summary>
        public const float LENS_APEX_Y = 1.42f;

        /// <summary>Radius of the glass.</summary>
        public const float LENS_RADIUS = 0.29f;

        private const int SEGMENTS = 24;

        //The seat's: it is the widest, and its edge is seen against the ring
        private const int SEAT_SEGMENTS = 48;

        //The yoke: two arms from the pedestal's top up to the pin, standing just outside the housing's collar-free
        //body, and the pin through the housing with a stub proud of each arm
        private const float ARM_X = 0.48f;
        private const float ARM_HALF_WIDTH = 0.045f;
        private const float PIN_RADIUS = 0.085f;
        private const float PIN_HALF_LENGTH = ARM_X + ARM_HALF_WIDTH + 0.05f;

        //The seat, from the middle of its recess outwards and down, so the normals face out of it: the recess's floor and wall,
        //the cup's rounded lip, its flank running out into the plate, the plate's chamfer and its edge, sunk into the gold
        //under it. The plate stands its edge's height off the glass, over the collar's lift and the little the wall's curve
        //brings the collar up by at the plate's two sides (FunnelRimsMesh)
        private const float RECESS_RADIUS = 0.25f, RECESS_FLOOR = 0.12f, LIP_TOP = 0.215f;
        private const float PLATE_TOP = 0.09f, PLATE_EDGE = 0.068f, PLATE_FOOT = 0.04f;

        private static readonly LathePoint[] SEAT_PROFILE =
        {
            new(0f, RECESS_FLOOR, crease: true),
            new(0.20f, RECESS_FLOOR),
            new(RECESS_RADIUS, RECESS_FLOOR, crease: true),
            new(RECESS_RADIUS, 0.19f),
            new(0.263f, 0.209f),
            new(0.292f, LIP_TOP),
            new(0.322f, 0.205f),
            new(0.338f, 0.18f),
            new(CUP_RADIUS, 0.15f),
            new(0.356f, 0.122f),
            new(0.38f, 0.102f),
            new(0.42f, 0.092f),
            new(0.46f, PLATE_TOP),
            new(0.50f, PLATE_TOP),
            new(FOOT_RADIUS - 0.025f, PLATE_TOP - 0.002f, crease: true),
            new(FOOT_RADIUS, PLATE_EDGE, crease: true),
            new(FOOT_RADIUS, PLATE_FOOT),
            new(FOOT_RADIUS, -0.04f, crease: true),
            new(0f, -0.04f, crease: true),
        };

        //The iron that stands in it: the swivel's hub, its foot on the recess's floor and a gap round it, its head just over
        //the yoke's saddle
        private const float HUB_RADIUS = 0.21f;

        private static readonly LathePoint[] PEDESTAL_PROFILE =
        {
            new(0f, PEDESTAL_TOP + 0.02f, crease: true),
            new(0.09f, PEDESTAL_TOP + 0.02f, crease: true),
            new(0.11f, PEDESTAL_TOP, crease: true),
            new(0.11f, 0.23f, crease: true),
            new(0.19f, 0.22f, crease: true),
            new(HUB_RADIUS, 0.20f, crease: true),
            new(HUB_RADIUS, RECESS_FLOOR - 0.02f, crease: true),
            new(0f, RECESS_FLOOR - 0.02f, crease: true),
        };

        //The screws through the plate: round heads, between the cup and the chamfer, none of them under the saddle (along X)
        private const int SCREWS = 6;
        private const float SCREW_CIRCLE = 0.475f, SCREW_RADIUS = 0.036f, SCREW_HEIGHT = 0.026f;

        private static readonly LathePoint[] SCREW_PROFILE =
        {
            new(0f, SCREW_HEIGHT),
            new(SCREW_RADIUS * 0.55f, SCREW_HEIGHT * 0.88f),
            new(SCREW_RADIUS * 0.9f, SCREW_HEIGHT * 0.45f),
            new(SCREW_RADIUS, 0f, crease: true),
            new(SCREW_RADIUS, -0.01f, crease: true),
            new(0f, -0.01f, crease: true),
        };

        //The saddle the yoke's arms spring from lies across the cup: its half width down the wall and its half height
        private const float SADDLE_HALF_DEPTH = 0.13f, SADDLE_HALF_HEIGHT = 0.04f;

        /// <summary>
        /// How far the seat itself shuts a point of it in, 0 in the open to 1 at the bottom of the recess: what its gold is
        /// darkened by (<c>InstancedInlaidGoldSeat</c>). The recess round the hub, the cup's foot, the line the plate meets the
        /// ring in, and the shade under the yoke's saddle, which stands still with it.
        /// </summary>
        private static float SeatShade(Vector3 at)
        {
            float radius = new Vector2(at.X, at.Z).Length();

            if (radius < RECESS_RADIUS + 0.02f && at.Y < LIP_TOP - 0.002f)
                return MathHelper.Lerp(1f, 0.25f, MathHelper.Clamp((at.Y - RECESS_FLOOR) / (0.209f - RECESS_FLOOR), 0f, 1f));

            float shade = 0f;
            if (at.Y <= PLATE_FOOT + 1e-4f) shade = 1f;
            else if (radius > CUP_RADIUS - 0.01f) shade = 0.4f * MathF.Max(1f - MathF.Abs(radius - 0.37f) / 0.1f, 0f);

            //The saddle's shade: under it and a little to either side
            float beside = MathHelper.Clamp((MathF.Abs(at.Z) - SADDLE_HALF_DEPTH * 0.6f) / 0.14f, 0f, 1f);
            float past = MathHelper.Clamp((MathF.Abs(at.X) - ARM_X) / 0.14f, 0f, 1f);

            return MathHelper.Clamp(shade + 0.6f * (1f - beside) * (1f - past), 0f, 1f);
        }

        //Front to back: the lens seat, the bore wall and the lip, the collar's step and the rib, the body, a second rib, then
        //the taper to the rear face. The seat sits just behind the lens's back
        private static readonly LathePoint[] HOUSING_PROFILE =
        {
            new(0f, 1.28f, crease: true),
            new(LENS_RADIUS + 0.01f, 1.28f, crease: true),
            new(LENS_RADIUS + 0.01f, 1.40f, crease: true),
            new(0.36f, 1.45f, crease: true),
            new(COLLAR_RADIUS, 1.45f, crease: true),
            new(COLLAR_RADIUS, 1.36f, crease: true),
            new(BODY_RADIUS + 0.02f, 1.33f, crease: true),
            new(BODY_RADIUS + 0.02f, 1.22f, crease: true),
            new(BODY_RADIUS, 1.20f, crease: true),
            new(BODY_RADIUS, 0.98f, crease: true),
            new(0.43f, 0.96f, crease: true),
            new(0.43f, 0.86f, crease: true),
            new(BODY_RADIUS, 0.84f, crease: true),
            new(BODY_RADIUS, 0.42f, crease: true),
            new(0.29f, 0.10f, crease: true),
            new(0.29f, 0.0f, crease: true),
            new(0f, 0.0f, crease: true),
        };

        /// <summary>
        /// The corners of a turned part's profile for the metal's wear on High and Ultra (#1199, <see cref="MetalWear"/>),
        /// about its frame's Y: the housing's lens seat, lip, collar and ribs, and the pedestal's hub, with the line where it
        /// stands on the recess's floor as one more join. None for the yoke, which is boxes and a pin, the lens, which is glass,
        /// or the seat, which is the ring's gold.
        /// </summary>
        public static IReadOnlyList<WearCorner> WearCorners(Part part)
        {
            var corners = new List<WearCorner>();

            switch (part)
            {
                case Part.Pedestal:
                    MetalWear.AddLatheCorners(corners, PEDESTAL_PROFILE);
                    corners.Add(new WearCorner(RECESS_FLOOR, HUB_RADIUS, edge: false));
                    break;

                case Part.Housing:
                    MetalWear.AddLatheCorners(corners, HOUSING_PROFILE);
                    break;
            }

            return MetalWear.Merge(corners, MetalWear.MERGE_DISTANCE);
        }

        public LaserEmitterMesh(GraphicsDevice device, Part part)
        {
            switch (part)
            {
                case Part.Seat:
                {
                    MeshBuilder builder = new();
                    builder.AddLathe(SEAT_PROFILE, SEAT_SEGMENTS, Matrix.Identity, Vector2.Zero);

                    List<VertexPositionNormalTexture> seat = builder.Geometry.Vertices;
                    for (int i = 0; i < seat.Count; i++)
                        seat[i] = new VertexPositionNormalTexture(seat[i].Position, seat[i].Normal, new Vector2(SeatShade(seat[i].Position), 0f));

                    (VertexBuffer, IndexBuffer, PrimitiveCount) = builder.Build(device);
                    BoundingSphere = new BoundingSphere(Vector3.Zero, FOOT_RADIUS + 0.1f);
                    return;
                }

                case Part.Pedestal:
                {
                    MeshBuilder builder = new();
                    builder.AddLathe(PEDESTAL_PROFILE, SEGMENTS, Matrix.Identity, Vector2.Zero);

                    for (int i = 0; i < SCREWS; i++)
                    {
                        (float sin, float cos) = MathF.SinCos(MathHelper.TwoPi * (i + 0.5f) / SCREWS);
                        builder.AddLathe(SCREW_PROFILE, 10, Matrix.CreateTranslation(cos * SCREW_CIRCLE, PLATE_TOP, sin * SCREW_CIRCLE), Vector2.Zero);
                    }

                    (VertexBuffer, IndexBuffer, PrimitiveCount) = builder.Build(device);
                    BoundingSphere = new BoundingSphere(Vector3.Zero, FOOT_RADIUS);
                    return;
                }

                case Part.Housing:
                    Adopt(new LatheMesh(device, HOUSING_PROFILE, SEGMENTS));
                    break;

                case Part.Lens:
                    //A plano-convex disc: the dome cresting at LENS_APEX_Y, a short edge, and the flat back inside the seat
                    Adopt(new LatheMesh(device, new[]
                    {
                        new LathePoint(0f, LENS_APEX_Y),
                        new LathePoint(0.14f, LENS_APEX_Y - 0.01f),
                        new LathePoint(0.23f, LENS_APEX_Y - 0.04f),
                        new LathePoint(LENS_RADIUS, LENS_APEX_Y - 0.09f, crease: true),
                        new LathePoint(LENS_RADIUS, 1.26f, crease: true),
                        new LathePoint(0f, 1.26f, crease: true),
                    }, SEGMENTS));
                    break;

                case Part.Yoke:
                {
                    MeshBuilder builder = new();

                    //Two arms from the saddle up to the pin, and the pin through the housing across them
                    float armTop = PIVOT_Y + PIN_RADIUS * 1.6f;
                    float armBottom = PEDESTAL_TOP - 2f * SADDLE_HALF_HEIGHT;

                    for (int side = -1; side <= 1; side += 2)
                        builder.AddBox(new Vector3(side * ARM_X, (armTop + armBottom) * 0.5f, 0f),
                            new Vector3(ARM_HALF_WIDTH, 0f, 0f), new Vector3(0f, (armTop - armBottom) * 0.5f, 0f),
                            new Vector3(0f, 0f, SADDLE_HALF_DEPTH));

                    //A saddle across the hub, just over the seat's lip, that the arms spring from, so they read as one casting
                    builder.AddBox(new Vector3(0f, armBottom + SADDLE_HALF_HEIGHT, 0f), new Vector3(ARM_X + ARM_HALF_WIDTH, 0f, 0f),
                        new Vector3(0f, SADDLE_HALF_HEIGHT, 0f), new Vector3(0f, 0f, SADDLE_HALF_DEPTH));

                    builder.AddTubeX(new Vector3(0f, PIVOT_Y, 0f), PIN_HALF_LENGTH, PIN_RADIUS, 16);

                    (VertexBuffer vertices, IndexBuffer indices, int primitives) = builder.Build(device);
                    VertexBuffer = vertices;
                    IndexBuffer = indices;
                    PrimitiveCount = primitives;
                    BoundingSphere = new BoundingSphere(new Vector3(0f, PIVOT_Y * 0.6f, 0f), 0.9f);
                    return;
                }

                default:
                    throw new ArgumentOutOfRangeException(nameof(part));
            }

            //Adopt filled the buffers of the lathe that was just built
            void Adopt(LatheMesh lathe)
            {
                VertexBuffer = lathe.VertexBuffer;
                IndexBuffer = lathe.IndexBuffer;
                _primitives = lathe.PrimitiveCount;
                _bounds = lathe.BoundingSphere;
            }

            PrimitiveCount = _primitives;
            BoundingSphere = _bounds;
        }

        private int _primitives;
        private BoundingSphere _bounds;

        public void Dispose()
        {
            VertexBuffer?.Dispose();
            IndexBuffer?.Dispose();
            VertexBuffer = null;
            IndexBuffer = null;
        }
    }
}
