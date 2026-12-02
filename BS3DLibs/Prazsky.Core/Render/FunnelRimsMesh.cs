using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Tools;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The two metal rims of the drain funnel: a flat gold band around the wide top circle and another around
    /// the small bottom hole, in one mesh so a single (gold-metal) renderer draws both. Built in the funnel's
    /// own local space — the top rim on the plane y = 0, the bottom rim on y = -<c>height</c> — so
    /// it shares the funnel's world matrix. Meant to be drawn opaque, before the translucent funnel glass, and
    /// with culling off (which is how <c>ArenaIsland</c> draws it): each band is a zero-thickness ribbon, so
    /// <c>CullNone</c> is what lets the top one read from under the island as well as from above it.
    /// <para>
    /// <b>Each band lies ON the surface that actually meets it there, rather than standing proud of it as a
    /// bead (#94).</b> It used to be a torus — revolved around the ring and around its own tube — which put a
    /// raised half-unit lip exactly where a released ball is guaranteed to cross, at the one junction the
    /// drain's whole job funnels balls through. Nothing underneath it agreed: <c>FunnelPhysics.Build</c>
    /// collides the smooth cone and the smooth dished stone and says so in its own class doc, so the bead was
    /// a bump the ball rolled straight through. Laid flat the gold reads the same at a glance — it is the
    /// colour and the metal that make the drain legible, not the cross-section — and it now agrees with the
    /// surface a ball is on.
    /// </para>
    /// <para>
    /// <b>A band is a cross-section of rings, not a plane</b> (#109): its edges sink <see cref="EDGE_SINK"/>
    /// into the surface they lie on and its mid-width crown rises <see cref="SURFACE_LIFT"/> off it, because
    /// a flat band floating at its anti-z-fight lift showed, from the shallow angle the play camera actually
    /// has, a sliver of the surface under its edge. A buried edge cannot be seen under from any angle; the
    /// crown keeps the lift, so nothing is coplanar and the z-fight stays solved; and at a tenth of the old
    /// bead's height it is still nothing a crossing ball shows a step on.
    /// </para>
    /// <para>
    /// <b>⚠ But at the MOUTH that fix bought the very strip it was buying off (#237), and the arithmetic says
    /// why.</b> Burying an edge means the surface is drawn in FRONT of the gold there, so the gold's visible
    /// boundary moves inward from the edge to wherever the crown carries it back above the surface — at
    /// <c>halfWidth * EDGE_SINK / (EDGE_SINK + SURFACE_LIFT)</c>, which for the top band is <b>0.22 units of
    /// bare stone</b>, ringing the mouth between the glass and the gold. #109 saw a stone strip under a
    /// floating edge and buried the edge; burying it drew a stone strip over the edge instead. The two states
    /// look the same and neither is the answer: <b>the stone has to be covered, not hidden behind</b>.
    /// </para>
    /// <para>
    /// So the top band <b>wraps the lip</b>: past its mouth ring it turns the crease and runs
    /// <see cref="COLLAR_DROP"/> on down the glass cone. Nothing stone-coloured can appear between the gold and
    /// the glass any more, because there is no longer a radius at the mouth where stone is the front-most thing.
    /// This is the trim piece #237 asked for in as many words. The outer edge keeps its sink: outside the
    /// band the front-most thing is stone, which is exactly what belongs there.
    /// </para>
    /// <para>
    /// <b>The collar lies OVER the glass, all of it but its last step (#1295).</b> Until then it ran from the lip
    /// to a point under the glass, so where the funnel is open below the glass showed the whole bent edge through
    /// itself, and where it stands in solid ground the dark pit sheath, hugging the glass from below, hid all but
    /// a thread of it: the same ring had a lip in some scenes and none in others. The owner wanted the lip in
    /// every one.
    /// </para>
    /// <para>
    /// <b>Where a band goes under a surface is a seam no edge of either mesh runs along</b> (#804): the stone cuts the
    /// band where the band's rings happen to cross it, pixel by pixel, and on the Potato path, which has no
    /// multisampling, that cut was the longest staircase in the frame. So every vertex carries, in its texture
    /// coordinate, <b>how high it stands off the surface it lies on</b> (the ring's offset, <see cref="BandRing.Offset"/>)
    /// and which kind of seam its run makes (<see cref="SEAM_NONE"/>, <see cref="SEAM_SOLID"/>,
    /// <see cref="SEAM_PIT"/>), and <c>PotatoModel.fx</c>'s <c>PotatoBand</c> fades the band out over one pixel just
    /// above the surface - at <see cref="SEAM_HEIGHT"/>, over the dips of the stone's facets - instead of letting the
    /// depth test cut it.
    /// </para>
    /// <para>
    /// ⚠ <b>The desktop's gold reads the same two values for where it is on the band</b> (#1287,
    /// <c>InstancedModel/InlaidGold.fxh</c>): the seam falls from <see cref="SEAM_PIT"/> at the mouth to
    /// <see cref="SEAM_SOLID"/> at the crown, which is the lip the balls rub bright, and the height comes down from
    /// <see cref="SURFACE_LIFT"/> to the stone, which places the bevel's line and the dirt in the joint. Change a seam's
    /// value, a ring or the lift, and that program's edge figures have to follow.
    /// </para>
    /// </summary>
    public class FunnelRimsMesh : IProceduralMesh, IDisposable
    {
        public VertexBuffer VertexBuffer { get; private set; }
        public IndexBuffer IndexBuffer { get; private set; }
        public int PrimitiveCount { get; }
        public BoundingSphere BoundingSphere { get; }

        /// <summary>
        /// How far a band's <b>crown</b> — its mid-width line — rises off the surface it lies on, along that
        /// surface's own normal. Coplanar geometry z-fights, and the fight is the whole width of the ring
        /// rather than a fringe — so some lift is not optional. It is a tenth of a ball radius: far too
        /// little to read as a bead (the tube it replaced was ten times this), and far too little for a ball
        /// crossing it to show a step.
        /// </summary>
        private const float SURFACE_LIFT = 0.05f;

        /// <summary>
        /// How far a band's <b>buried</b> edges sink below the surface they lie on (#109). A floating edge is
        /// a shelf: seen at the shallow angle the play camera actually has, the parallax under it exposes a
        /// sliver of the surface below. Deep enough that the coarser facets of the surfaces it meets stay
        /// under it everywhere (the island's bore is a finer polygon than the funnel's — chord dips of a few
        /// thousandths).
        /// <para>
        /// It is applied to the edges that have SURFACE to hide under them — the outer edge of the top band
        /// and both of the hole band's. <b>Not to the mouth ring</b>, which is the one edge where
        /// burying it costs more than it buys (see the class remarks and #237).
        /// </para>
        /// </summary>
        private const float EDGE_SINK = 0.04f;

        /// <summary>The texture coordinate's second value: a run of the band that goes under nothing opaque - the hole
        /// band, whose edges sink into the glass and are seen through it - and so never fades.</summary>
        public const float SEAM_NONE = 0f;

        /// <summary>A run that goes under the stone (the top band's outer edge): fades at <see cref="SEAM_HEIGHT"/>.</summary>
        public const float SEAM_SOLID = 1f;

        /// <summary>
        /// The collar, whose end goes under the glass: fades there only in the scenes that draw the dark pit sheath hugging
        /// the glass from below (<c>ArenaIsland.DrawPit</c>, the solid-terrain ones), where that path lays the glass before
        /// the band. Elsewhere the glass is laid over the sunk step and shows it. The shader is told which by a uniform.
        /// </summary>
        public const float SEAM_PIT = 2f;

        /// <summary>
        /// The height above its surface at which a band's fade ends (its alpha is 0 from here down): above the chord
        /// dips of the island's bore (a few thousandths, <see cref="EDGE_SINK"/>'s own remark), so the stone's facets
        /// never cut through what is left, and a sixth of the lip's own lift, so the mouth ring stands clear of it
        /// at any pixel size a level's camera has (the fade is one pixel wide, measured by the shader).
        /// </summary>
        public const float SEAM_HEIGHT = 0.004f;

        /// <summary>
        /// How far the top band's <b>mouth ring</b> stands off the stone at the lip. It is not buried (#237)
        /// and it cannot be flush either: the lip is the crease where the stone dish meets the glass cone, so
        /// a ring sitting exactly on it is coplanar with both and z-fights along the one line the gold exists
        /// to draw. A twentieth of the crown's lift is enough to own the crease and far too little to be a
        /// step under a ball.
        /// </summary>
        private const float LIP_LIFT = 0.012f;

        /// <summary>
        /// How far past the mouth the top band's collar runs on down the glass cone, measured as a drop in
        /// radius (0.63 along the glass). It has to be long enough to read as gold turning the lip rather than as a
        /// fringe, and short enough to stay a trim rather than becoming a bead inside the funnel. About a
        /// third of the band's width across the stone. The laser emitters' flanges stand over it
        /// (<c>LaserEmitterRing.FOOT_SLANT</c>), 0.07 thick at their edge, so it may not stand as high as they do.
        /// </summary>
        private const float COLLAR_DROP = 0.35f;

        /// <summary>
        /// How far the collar stands off the glass down its length (#1295): under the crown's
        /// <see cref="SURFACE_LIFT"/>, so a ball crossing it shows no more of a step than on the stone, and enough that
        /// the glass and the pit sheath behind it stay behind it from the far cameras.
        /// </summary>
        private const float COLLAR_LIFT = 0.032f;

        /// <summary>The collar's lower edge: how far above it, in radius, the rounding starts, and how high the edge
        /// itself stands - below <see cref="COLLAR_LIFT"/>, so the light turns over it.</summary>
        private const float COLLAR_ROUND = 0.05f, COLLAR_EDGE_LIFT = 0.022f;

        /// <summary>
        /// The step down into the glass past that edge: how far in, in radius, and how deep. <b>Steep on purpose</b>
        /// (#423): the line where the gold goes through the glass is its visible inner edge, and where the collar crossed
        /// it at a slope of about 0.15 depth precision drew that grazing crossing as a row of teeth along the whole rim.
        /// This one crosses at about 2.
        /// </summary>
        private const float COLLAR_STEP = 0.02f, COLLAR_SINK = 0.05f;

        /// <summary>
        /// One ring of a band's cross-section: where it sits in the funnel's (radius, y) half-plane, the
        /// grade of the surface it lies on there, how far it stands off that surface along the surface's
        /// own normal — positive out of the material, negative into it — and which seam the run it begins makes.
        /// </summary>
        private readonly struct BandRing
        {
            public readonly float Radius, Y, Grade, Offset, Seam;

            public BandRing(float radius, float y, float grade, float offset, float seam)
            {
                Radius = radius;
                Y = y;
                Grade = grade;
                Offset = offset;
                Seam = seam;
            }

            /// <summary>The upward normal of a surface rising <see cref="Grade"/> per unit of radius:
            /// <c>(-grade, 1)</c> in the (radius, y) plane, normalised.</summary>
            public Vector2 SurfaceNormal
            {
                get
                {
                    float invLength = 1f / (float)Math.Sqrt(1.0 + Grade * (double)Grade);
                    return new Vector2(-Grade * invLength, invLength);
                }
            }

            /// <summary>Where the ring actually lands, once its offset is taken along that normal.</summary>
            public Vector2 Point => new Vector2(Radius, Y) + SurfaceNormal * Offset;
        }

        /// <param name="topRadius">Inner radius of the top band — the funnel mouth, where the stone ends.</param>
        /// <param name="holeRadius">Inner radius of the bottom band — the drain hole.</param>
        /// <param name="height">Vertical drop between the two rims (top at y = 0, hole at y = -height).</param>
        /// <param name="topWidth">Radial width of the top band, outwards from <paramref name="topRadius"/> across the stone.</param>
        /// <param name="holeWidth">Radial width of the bottom band, outwards from <paramref name="holeRadius"/> up the cone.</param>
        /// <param name="dishGrade">
        /// Rise per unit of radius of the stone dish the top band lies on, going outwards from the mouth. It
        /// has to be passed in because it is the one surface here that is not this mesh's own: the bottom
        /// band's grade is the cone's, and the cone is exactly what the three arguments above describe.
        /// </param>
        /// <param name="segments">Facets around each ring (more = rounder circle).</param>
        public FunnelRimsMesh(GraphicsDevice graphicsDevice, float topRadius, float holeRadius, float height,
            float topWidth, float holeWidth, float dishGrade, int segments)
        {
            //The cone's own rise per unit of radius, which is the grade the bottom band lies at and the grade
            //the top band's collar turns on to. Guarded because a funnel whose two radii met would be a
            //cylinder, and this would be the slope of a vertical wall.
            float coneGrade = topRadius > holeRadius ? height / (topRadius - holeRadius) : 0f;

            //The top band, from inside the throat outwards: the collar's step down into the glass, its rounded edge
            //and its run up the glass, the mouth ring standing on the lip, the crown, and the outer edge buried in the
            //stone. The collar is what keeps stone out from between the gold and the glass (#237); everything from the
            //mouth ring outwards is #109's crown.
            float halfTop = topWidth * Constants.HALF;
            //The seam a ring names is the one of the run it shares with the NEXT ring, and the mouth ring's is the
            //collar's: across the top band (mouth to crown) the kind interpolates from the collar's to the stone's,
            //and both fade at the one height, which that run stands clear of by the lip's lift
            BandRing[] topRings =
            {
                OnGlass(COLLAR_DROP + COLLAR_STEP, -COLLAR_SINK),
                OnGlass(COLLAR_DROP, COLLAR_EDGE_LIFT),
                OnGlass(COLLAR_DROP - COLLAR_ROUND, COLLAR_LIFT),
                new(topRadius, 0f, dishGrade, LIP_LIFT, SEAM_PIT),
                new(topRadius + halfTop, halfTop * dishGrade, dishGrade, SURFACE_LIFT, SEAM_SOLID),
                new(topRadius + topWidth, topWidth * dishGrade, dishGrade, -EDGE_SINK, SEAM_SOLID),
            };

            //A ring of the collar, this far in from the mouth and this far off the glass
            BandRing OnGlass(float drop, float offset) => new(topRadius - drop, -drop * coneGrade, coneGrade, offset, SEAM_PIT);

            //The bottom band keeps the plain three-ring crown: inside its inner edge is the drain hole, so
            //there is no surface there for a buried edge to hand to the eye instead of the gold.
            float halfHole = holeWidth * Constants.HALF;
            BandRing[] holeRings =
            {
                new(holeRadius, -height, coneGrade, -EDGE_SINK, SEAM_NONE),
                new(holeRadius + halfHole, -height + halfHole * coneGrade, coneGrade, SURFACE_LIFT, SEAM_NONE),
                new(holeRadius + holeWidth, -height + holeWidth * coneGrade, coneGrade, -EDGE_SINK, SEAM_NONE),
            };

            //Sized from the cross-sections rather than from a literal, so a ring added to either band cannot
            //silently overrun the buffers.
            int ringCount = topRings.Length + holeRings.Length;
            int quadCount = (topRings.Length - 1) + (holeRings.Length - 1);

            var vertices = new VertexPositionNormalTexture[segments * ringCount];
            var indices = new short[segments * quadCount * 6];
            int v = 0, i = 0;

            AddBand(topRings);
            AddBand(holeRings);

            //Revolves one cross-section into a band. The ring normals are taken from the cross-section
            //POLYLINE rather than derived by hand from the surface grade and the crown's slope, so a band's
            //shading cannot disagree with the shape it was actually given — which matters now that the top
            //band turns a crease in the middle of its own run.
            void AddBand(BandRing[] rings)
            {
                int baseV = v;
                int last = rings.Length - 1;

                var points = new Vector2[rings.Length];
                var normals = new Vector2[rings.Length];

                for (int r = 0; r < rings.Length; r++) points[r] = rings[r].Point;

                for (int r = 0; r < rings.Length; r++)
                {
                    //Central difference inside the run, one-sided at the two ends.
                    Vector2 tangent = points[Math.Min(r + 1, last)] - points[Math.Max(r - 1, 0)];
                    tangent.Normalize();

                    //Perpendicular to the cross-section, turned to the side the surface faces.
                    Vector2 normal = new(-tangent.Y, tangent.X);
                    if (Vector2.Dot(normal, rings[r].SurfaceNormal) < 0f) normal = -normal;

                    normals[r] = normal;
                }

                for (int s = 0; s < segments; s++)
                {
                    float u = (float)(s / (double)segments * Math.PI * 2.0);
                    float cosU = (float)Math.Cos(u), sinU = (float)Math.Sin(u);

                    for (int r = 0; r < rings.Length; r++)
                    {
                        //The texture coordinate is the ring's height off its surface and its seam (the class remarks):
                        //nothing maps a texture over the gold
                        vertices[v++] = new VertexPositionNormalTexture(
                            new Vector3(points[r].X * cosU, points[r].Y, points[r].X * sinU),
                            new Vector3(normals[r].X * cosU, normals[r].Y, normals[r].X * sinU),
                            new Vector2(rings[r].Offset, rings[r].Seam));
                    }
                }

                for (int s = 0; s < segments; s++)
                {
                    int here = baseV + s * rings.Length;
                    int next = baseV + (s + 1) % segments * rings.Length;

                    for (int r = 0; r < last; r++)
                    {
                        indices[i++] = (short)(here + r);
                        indices[i++] = (short)(next + r);
                        indices[i++] = (short)(next + r + 1);
                        indices[i++] = (short)(here + r);
                        indices[i++] = (short)(next + r + 1);
                        indices[i++] = (short)(here + r + 1);
                    }
                }
            }

            PrimitiveCount = indices.Length / 3;

            VertexBuffer = new VertexBuffer(graphicsDevice, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
            VertexBuffer.SetData(vertices);

            IndexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            IndexBuffer.SetData(indices);

            //The outline's fins on the Potato path (#804), where a build draws them: the lip is the near edge of the hole
            EdgeFins.Register(graphicsDevice, VertexBuffer, vertices, indices);

            float outer = topRadius + topWidth;
            BoundingSphere = new BoundingSphere(new Vector3(0f, -height * Constants.HALF, 0f),
                new Vector2(outer, height * Constants.HALF).Length());
        }

        public void Dispose()
        {
            VertexBuffer?.Dispose();
            VertexBuffer = null;
            IndexBuffer?.Dispose();
            IndexBuffer = null;
        }
    }
}
