using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.Trees;
using BepuUtilities.Memory;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// The scene's physical outline (#1343): the ground round the island and the island's own outside, as Bepu statics,
    /// so a ball that leaves the island comes down on what is drawn instead of passing through it to the kill plane.
    /// Built from <see cref="SceneSolids"/>, which says where the ground is and knows no physics; one per world, for as
    /// long as the world lives.
    /// <para>
    /// <b>It changes no rule.</b> A static is the island's stone to <see cref="BallContactEventHandler"/>: a shot that
    /// touches one is spent, as it is on the dish. And a shot that flies out past the island has been decided as a miss
    /// before it can touch the ground (the Game's escape watch), so what these statics add is where the ball is seen to
    /// end.
    /// </para>
    /// <para>
    /// <b>The ground is a ring of triangle meshes on a polar grid</b>, <see cref="SEGMENTS"/> round, from the drum's
    /// foot out to <see cref="FAR_RADIUS"/>: rings <see cref="NEAR_STEP"/> apart for the first <see cref="NEAR_REACH"/>
    /// units, where the scene banks its ground against the drum and a ball is seen closest, then each ring as far out
    /// again as its own facets are wide. Under the island there is none: the drain's shaft stays open and a ball that
    /// goes down it reaches the kill plane as before. Past the last ring there is none either, and a ball that comes
    /// down out there, under a few pixels of the frame, falls through as every ball did.
    /// </para>
    /// <para>
    /// <b>⚠ Cut into sectors, and that is the performance of it.</b> A static costs nothing until an awake body's bounds
    /// overlap its own, and one mesh round the island would have bounds that hold the whole field: every ball of the
    /// hanging cluster would be tested against it on every step. In <see cref="NEAR_SECTORS"/> and
    /// <see cref="FAR_SECTORS"/> wedges no static's bounds come within <see cref="CLEAR_RADIUS"/> of the axis, which the
    /// logic tests hold (<c>SceneCollidersTests</c>), so a level with nothing lying on the scenery steps exactly as it
    /// did.
    /// </para>
    /// <para>
    /// <b>The far ground is built a sector a frame.</b> Four fifths of the triangles lie past <see cref="BAND_RADIUS"/>,
    /// where a ball is a speck, and building them with the rest doubled the first level build of a launch (measured in
    /// the Game on the desktop, the level Pinwheel: 110 ms without the colliders, 226 with). So <see cref="Build"/>
    /// adds the island's outside and the ground out to the band, and the host calls <see cref="BuildMore"/> once a
    /// frame while <see cref="Pending"/>: <see cref="FAR_SECTORS"/> frames. A shot takes longer than that to come
    /// down out there, and one that did not would fall through as every ball used to.
    /// </para>
    /// <para>
    /// <b>One-sided, facing up and out.</b> A Bepu triangle collides on the face that sees it wound clockwise; the
    /// ground is wound to be met from above and the drum from outside, so a ball that ever got under the ground falls
    /// away to the kill plane rather than hanging against its underside.
    /// </para>
    /// <para>
    /// <b>The island's outside</b> is <see cref="IslandMesh.SolidOutline"/> turned round the axis: the coping the physics
    /// floor stops short of (<see cref="FunnelPhysics"/>'s ring ends at the floor's arris) and the drum under it, carried
    /// down past the ground so a ball on the bank cannot roll in under the stone.
    /// </para>
    /// <para>
    /// <b>⚠ The statics alone do not stop a shot</b>, and <see cref="Hold"/> is the other half: the host calls it before
    /// every step. A shot's collidable is swept, but Bepu sweeps convex pairs, not a ball against a mesh, and the shot's
    /// speculative margin is held to a tenth of a unit so that it lands on the cluster where it arrives
    /// (<see cref="PhysicsWorld"/>'s constructor). Against a mesh that leaves discrete detection: measured on a flat
    /// mesh, a ball fired straight down at 150 units a second or more (1.25 units a step, over its own diameter) went
    /// through without a contact, and one that happened to end a step half sunk was thrown 16 units back up. So a fast
    /// ball is given its contact by hand (<see cref="Catch"/>), and what rolls is slowed, since nothing in Bepu slows it.
    /// </para>
    /// </summary>
    public sealed class SceneColliders
    {
        /// <summary>
        /// Facets round the island. At the drum's foot one is 0.85 of a unit wide, under two ball diameters, and the bank
        /// the scenes draw there has 128; the ground's rings grow with it (see the class remarks), so the count is also
        /// what decides how many rings reach <see cref="FAR_RADIUS"/>. Divisible by both sector counts.
        /// </summary>
        public const int SEGMENTS = 192;

        /// <summary>How far apart the ground's rings stand near the island, in world units: the bank's own detail.</summary>
        public const float NEAR_STEP = 0.5f;

        /// <summary>How far out from the island's radius the rings stay <see cref="NEAR_STEP"/> apart: past every bank
        /// (<c>IslandBerm</c> reaches 4.4 times its spread, the desert's drift 6.5).</summary>
        public const float NEAR_REACH = 8f;

        /// <summary>
        /// Where the ground ends, in world units from the island's axis: about where the terrain scenes' own grids end
        /// (500 to 600 from the camera), and a ball out there is under two pixels of a 1080-line frame.
        /// </summary>
        public const float FAR_RADIUS = 600f;

        /// <summary>The radius the near sectors end and the far ones begin at (the first ring at or past it).</summary>
        public const float BAND_RADIUS = 80f;

        /// <summary>Wedges the ground is cut into inside <see cref="BAND_RADIUS"/>, each with its share of the island's
        /// outside: 22.5° each, so none reaches in past the last five units of the dish.</summary>
        public const int NEAR_SECTORS = 16;

        /// <summary>
        /// Wedges the ground is cut into past <see cref="BAND_RADIUS"/>: as many frames as the far ground takes to
        /// build (<see cref="BuildMore"/>), so the more of them, the less each of those frames pays.
        /// </summary>
        public const int FAR_SECTORS = 16;

        /// <summary>
        /// How close to the island's axis a scene static's bounds may come, in world units: the drain's mouth is 14 across
        /// and no field's corner hangs further out, so a static that keeps this far off is never tested against a ball of
        /// the cluster or one going down the drain. The tests hold every static to it, and <see cref="Hold"/> skips a ball
        /// inside it without a look.
        /// </summary>
        public const float CLEAR_RADIUS = 19f;

        /// <summary>How far under its foot, and under the lowest ground that meets it, the drum's collider is carried.</summary>
        private const float DRUM_SKIRT = 1f;

        /// <summary>
        /// The time a ball rolling on the scenery loses 63 % of its speed in, in seconds. Bepu's spheres carry no rolling
        /// resistance (friction resists sliding, not rolling) and the integrator no damping, which is right for the dish,
        /// where a ball has to reach the drain, and wrong for a meadow: a ball there rolled until it ran out of ground.
        /// </summary>
        public const float DRAG_SECONDS = 0.5f;

        /// <summary>
        /// What the ground takes off a rolling ball's speed besides, as a share of gravity: a constant pull, so a slow
        /// ball stops in a finite time rather than creeping for ever, and stays where it stopped on any slope whose sine
        /// is under this (about 24°). On a steeper one it rolls on down, slowly.
        /// </summary>
        public const float ROLLING_RESISTANCE = 0.4f;

        /// <summary>
        /// How far a ball has to travel in one step for <see cref="Catch"/> to look ahead of it, in world units: half its
        /// radius. Slower than that it cannot cross a surface between two steps, and the solver's own contact holds it.
        /// At the world's 120 steps a second that is 30 units a second: every shot in flight, and no ball that merely
        /// fell off the island.
        /// </summary>
        public const float CATCH_TRAVEL = 0.25f;

        /// <summary>
        /// How far past the step's own travel the look ahead reaches, in world units: four radii. The ray is the centre's
        /// path, and a ball meets a surface it comes at aslant before its centre's path does; with this much more the ray
        /// finds every surface the ball can reach this step unless it comes in under about 15°, where it nears the
        /// surface by under half a radius a step and the solver's contact is in time.
        /// </summary>
        public const float CATCH_REACH = 2f;

        /// <summary>
        /// The friction of a caught impact: how much of the speed taken off a ball across the surface it also loses along
        /// it. The solver's own friction is 1 (<c>Callbacks</c>), and this is that, so a ball that comes down steeper than
        /// 45° stops where it lands and a grazing one skids on with what the angle leaves it.
        /// </summary>
        public const float IMPACT_FRICTION = 1f;

        /// <summary>
        /// How far to each side the look ahead looks again when it found nothing, in world units. The ray test is strict:
        /// a ray that runs exactly along the edge two triangles share is in neither, and the ground's radial edges are
        /// where a shot fired in the plane of the island's axis comes down (6 of 1152 shots straight down on a grid line
        /// passed through the ground). A fiftieth of a radius moves the ray off any edge and the hit by nothing a ball
        /// could show.
        /// </summary>
        public const float SEAM_STEP = 0.01f;

        //The two sides: level, at right angles to each other, so no edge runs along both, and along no grid line
        private static readonly Vector3 SEAM_ASIDE = new Vector3(0.8507f, 0f, 0.5257f) * SEAM_STEP;
        private static readonly Vector3 SEAM_ACROSS = new Vector3(-0.5257f, 0f, 0.8507f) * SEAM_STEP;

        /// <summary>
        /// How far under a ball's centre the scenery may be for the ball to be on it, in world units: two and a half
        /// radii, which is a ball on a slope of up to 66° (its centre stands off the slope along the normal, so further
        /// straight down the steeper it is). <see cref="Hold"/> slows nothing further off the ground than this.
        /// </summary>
        public const float GROUND_REACH = 1.25f;

        /// <summary>Triangles in all the meshes together, the far ground's included whether or not it is built yet.</summary>
        public int Triangles { get; }

        /// <summary>Statics added to the simulation so far.</summary>
        public int Statics => _statics.Count;

        /// <summary>Whether some of the far ground is still to be built (<see cref="BuildMore"/>).</summary>
        public bool Pending => _farBuilt < _farSectors;

        private readonly Simulation _simulation;
        private readonly BufferPool _bufferPool;
        private readonly SceneSolids _solids;

        //The polar grid: the rings' radii, the columns' directions (the last column is the first again, exactly: a seam
        //closed on two roundings of the same angle would leave a sliver a ball's contact can catch on) and the ground's
        //height at each vertex, sampled when a sector first asks for it and NaN until then
        private readonly float[] _radii, _cos, _sin, _heights;
        private readonly int _bandRing, _farSectors;
        private int _farBuilt;

        //The handles of the scene's own statics, which Catch looks ahead at and no other: the island's floor holds what
        //reaches it as it always has, and a crate bounces its shots itself (Crates.BounceShots)
        private readonly HashSet<int> _statics = new();

        private SceneColliders(Simulation simulation, BufferPool bufferPool, SceneSolids solids, float footRadius,
            int outlineSpans, int farSectors)
        {
            _simulation = simulation;
            _bufferPool = bufferPool;
            _solids = solids;
            _farSectors = farSectors;
            _radii = RingRadii(footRadius);

            _bandRing = _radii.Length - 1;
            for (int ring = 0; ring < _radii.Length; ring++)
                if (_radii[ring] >= BAND_RADIUS) { _bandRing = ring; break; }

            if (_bandRing == _radii.Length - 1) _farBuilt = farSectors;

            Triangles = SEGMENTS * 2 * (outlineSpans + _radii.Length - 1);

            _cos = new float[SEGMENTS + 1];
            _sin = new float[SEGMENTS + 1];
            for (int s = 0; s <= SEGMENTS; s++)
            {
                float angle = (s % SEGMENTS) / (float)SEGMENTS * MathF.Tau;
                _cos[s] = MathF.Cos(angle);
                _sin[s] = MathF.Sin(angle);
            }

            _heights = new float[_radii.Length * SEGMENTS];
            Array.Fill(_heights, float.NaN);
        }

        /// <summary>
        /// Builds the island's outside and the scene's ground out to <see cref="BAND_RADIUS"/> and adds them to
        /// <paramref name="simulation"/> as statics; the ground past it follows through <see cref="BuildMore"/> or
        /// <see cref="BuildRest"/>. They live for the simulation's lifetime, as <see cref="FunnelPhysics"/>' floor does:
        /// a new level gets a new simulation, and disposing it and clearing the pool releases the shapes and their
        /// triangle buffers.
        /// </summary>
        /// <param name="simulation">The simulation the statics are added to.</param>
        /// <param name="bufferPool">The pool the triangle buffers are taken from, and the one <see cref="Hold"/>'s ray casts
        /// use, so the pool of the thread that steps the world; the caller keeps ownership.</param>
        /// <param name="solids">Where the scene's ground is (<c>SceneRenderer.TryGetSolids</c>).</param>
        public static SceneColliders Build(Simulation simulation, BufferPool bufferPool, SceneSolids solids) =>
            BuildSectors(simulation, bufferPool, solids, NEAR_SECTORS, FAR_SECTORS);

        //The sector counts are arguments for the tests alone, which build the ground in one piece to see their own
        //check on the statics' bounds fail
        internal static SceneColliders BuildSectors(Simulation simulation, BufferPool bufferPool, SceneSolids solids,
            int nearSectors, int farSectors)
        {
            (float Radius, float Y)[] outline = IslandMesh.SolidOutline(ArenaIsland.RADIUS, ArenaIsland.EDGE_HEIGHT);
            SceneColliders colliders = new(simulation, bufferPool, solids, outline[^1].Radius, outline.Length, farSectors);

            //The drum, carried down under its own foot and under the lowest ground that meets it
            float lowestAtFoot = float.MaxValue;
            for (int s = 0; s < SEGMENTS; s++) lowestAtFoot = MathF.Min(lowestAtFoot, colliders.Height(0, s));

            float drumBottom = MathF.Min(ArenaIsland.TOP_Y + outline[^1].Y, lowestAtFoot) - DRUM_SKIRT;
            float[] cos = colliders._cos, sin = colliders._sin;

            for (int sector = 0; sector < nearSectors; sector++)
            {
                int from = sector * SEGMENTS / nearSectors, to = (sector + 1) * SEGMENTS / nearSectors;
                int count = (to - from) * 2 * (outline.Length + colliders._bandRing);

                bufferPool.Take<Triangle>(count, out Buffer<Triangle> buffer);
                int written = 0;

                for (int s = from; s < to; s++)
                {
                    //The island's outside: the outline's spans, and one more from the foot down to the skirt
                    for (int point = 0; point < outline.Length; point++)
                    {
                        float lowerRadius = point + 1 < outline.Length ? outline[point + 1].Radius : outline[point].Radius;
                        float lowerY = point + 1 < outline.Length ? ArenaIsland.TOP_Y + outline[point + 1].Y : drumBottom;
                        float upperY = ArenaIsland.TOP_Y + outline[point].Y;

                        Quad(ref buffer, ref written,
                            Around(outline[point].Radius, upperY, cos[s], sin[s]),
                            Around(outline[point].Radius, upperY, cos[s + 1], sin[s + 1]),
                            Around(lowerRadius, lowerY, cos[s], sin[s]),
                            Around(lowerRadius, lowerY, cos[s + 1], sin[s + 1]));
                    }

                    colliders.GroundStrip(ref buffer, ref written, s, 0, colliders._bandRing);
                }

                colliders.Add(buffer, written, count);
            }

            return colliders;
        }

        /// <summary>
        /// Builds one more sector of the ground past <see cref="BAND_RADIUS"/>, if any is left: the host calls it once a
        /// frame while <see cref="Pending"/>, between steps (it adds a static).
        /// </summary>
        public void BuildMore()
        {
            if (!Pending) return;

            int sector = _farBuilt++;
            int from = sector * SEGMENTS / _farSectors, to = (sector + 1) * SEGMENTS / _farSectors;
            int count = (to - from) * 2 * (_radii.Length - 1 - _bandRing);

            _bufferPool.Take<Triangle>(count, out Buffer<Triangle> buffer);
            int written = 0;

            for (int s = from; s < to; s++) GroundStrip(ref buffer, ref written, s, _bandRing, _radii.Length - 1);

            Add(buffer, written, count);
        }

        /// <summary>Builds all that is left of the far ground at once: a check or a measurement that wants the whole of it now.</summary>
        public void BuildRest()
        {
            while (Pending) BuildMore();
        }

        //The ground's height at a vertex of the grid, sampled once: the scenes' fields are the dear part of the build
        private float Height(int ring, int s)
        {
            ref float height = ref _heights[ring * SEGMENTS + s % SEGMENTS];
            if (!float.IsNaN(height)) return height;

            float x = _radii[ring] * _cos[s], z = _radii[ring] * _sin[s];
            float y = _solids.Ground(x, z);

            if (!float.IsFinite(y))
                throw new InvalidOperationException(FormattableString.Invariant(
                    $"The scene's ground has no height at ({x:0.##}, {z:0.##}): a collider cannot be built on it."));

            return height = y;
        }

        /// <summary>
        /// The radii of the ground's rings, from the drum's foot out: <see cref="NEAR_STEP"/> apart for
        /// <see cref="NEAR_REACH"/> past the island's radius, then each a facet's width past the last, so the ground's
        /// quads stay about square all the way to <see cref="FAR_RADIUS"/>.
        /// </summary>
        internal static float[] RingRadii(float footRadius)
        {
            List<float> radii = new();
            float radius = footRadius;

            for (; radius < ArenaIsland.RADIUS + NEAR_REACH; radius += NEAR_STEP) radii.Add(radius);
            for (float grow = 1f + MathF.Tau / SEGMENTS; radius < FAR_RADIUS; radius *= grow) radii.Add(radius);

            radii.Add(radius);
            return radii.ToArray();
        }

        //One segment's strip of ground between two rings' indices
        private void GroundStrip(ref Buffer<Triangle> buffer, ref int written, int s, int fromRing, int toRing)
        {
            for (int ring = fromRing; ring < toRing; ring++)
                Quad(ref buffer, ref written,
                    Around(_radii[ring], Height(ring, s), _cos[s], _sin[s]),
                    Around(_radii[ring], Height(ring, s + 1), _cos[s + 1], _sin[s + 1]),
                    Around(_radii[ring + 1], Height(ring + 1, s), _cos[s], _sin[s]),
                    Around(_radii[ring + 1], Height(ring + 1, s + 1), _cos[s + 1], _sin[s + 1]));
        }

        private static Vector3 Around(float radius, float y, float cos, float sin) => new(radius * cos, y, radius * sin);

        /// <summary>
        /// One span of a surface turned round the Y axis, as the two triangles that face <b>up and out</b>: the a pair is
        /// the ring nearer the axis or the higher one, the b pair the ring past it, and 0 and 1 the span's two angles in
        /// the order they grow. The winding is the load-bearing part: the other one makes a ground balls fall through.
        /// </summary>
        private static void Quad(ref Buffer<Triangle> buffer, ref int written, Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            buffer[written++] = new Triangle(a0, b0, b1);
            buffer[written++] = new Triangle(a0, b1, a1);
        }

        private void Add(Buffer<Triangle> buffer, int written, int count)
        {
            if (written != count) throw new InvalidOperationException("A scene collider's sector was not filled.");

            //In world coordinates under an identity pose: the sectors share their edge vertices bit for bit
            StaticHandle handle = _simulation.Statics.Add(new StaticDescription(Vector3.Zero,
                _simulation.Shapes.Add(new Mesh(buffer, Vector3.One, _bufferPool))));

            _statics.Add(handle.Value);
        }

        /// <summary>
        /// Whether a loose ball has come down on the scenery: out past the island's radius and touching something. A ball
        /// in the air carries no constraint (a released ball's sockets went with its release), so one that does is on the
        /// ground, against the drum's foot or on a ball that is; what stands inside the radius is the island's own floor,
        /// where a ball must stay free to roll into the drain.
        /// <para>
        /// It is the count's question (<see cref="SceneryLitter"/>) and not the hold's. Two balls knocked together in the
        /// air out there answer true for the few steps they touch, a second before they land: nothing sees a ball counted
        /// that early, but one slowed that early falls behind the rest, so <see cref="Hold"/> asks for the ground itself.
        /// </para>
        /// </summary>
        public static bool IsDown(BodyReference body)
        {
            Vector3 at = body.Pose.Position;
            return at.X * at.X + at.Z * at.Z > ArenaIsland.RADIUS * ArenaIsland.RADIUS && body.Constraints.Count > 0;
        }

        /// <summary>
        /// The scenery's hold on the loose balls, for one step: the host's <c>PhysicsWorld.PerStepForces</c> calls it with
        /// its shots and with its released balls, before the step integrates them. A fast ball about to reach the
        /// scenery is given its contact (<see cref="Catch"/>); a ball down on it is slowed (<see cref="DRAG_SECONDS"/>,
        /// <see cref="ROLLING_RESISTANCE"/>), its spin by the same share as its speed, so a rolling ball goes on rolling
        /// rather than being left to skid. A sleeping ball is skipped, and a ball brought to a stop here is what lets its
        /// body sleep. A ball within <see cref="CLEAR_RADIUS"/> of the axis costs one compare.
        /// <para>
        /// <b>Slowed only with the ground under it</b> (<see cref="GROUND_REACH"/>, one ray straight down, cast for a
        /// ball that touches something and no other): a ball in the air is not held, whatever it knocks against on the
        /// way down, and neither is one lying on other balls, which the solver's friction holds as it does on the stone.
        /// </para>
        /// </summary>
        /// <param name="balls">Loose balls: shots or released ones, never the hanging cluster.</param>
        /// <param name="dt">The step's length in seconds.</param>
        /// <param name="gravityY">The world's gravity, negative.</param>
        public void Hold(List<PhysicsBall> balls, float dt, float gravityY = Constants.EARTH_GRAVITY)
        {
            float keep = MathF.Exp(-dt / DRAG_SECONDS);
            float shed = ROLLING_RESISTANCE * -gravityY * dt;

            //Indexed: a List<T> on a per-step path
            for (int i = 0; i < balls.Count; i++)
            {
                BodyReference body = balls[i].BallReference;
                if (!body.Exists || !body.Awake) continue;

                Vector3 at = body.Pose.Position;
                if (at.X * at.X + at.Z * at.Z < CLEAR_RADIUS * CLEAR_RADIUS) continue;

                ref BodyVelocity velocity = ref body.Velocity;
                float speed = velocity.Linear.Length();

                if (speed * dt >= CATCH_TRAVEL) Catch(at, ref velocity, speed, dt);

                if (!IsDown(body) || !GroundUnder(at)) continue;

                speed = velocity.Linear.Length();
                float kept = speed * keep - shed;

                if (kept <= 0f)
                {
                    velocity.Linear = Vector3.Zero;
                    velocity.Angular = Vector3.Zero;
                    continue;
                }

                float share = kept / speed;
                velocity.Linear *= share;
                velocity.Angular *= share;
            }
        }

        /// <summary>
        /// A speculative contact made by hand, for a ball too fast for the solver's own (see the class remarks): a ray
        /// along the ball's path, <see cref="CATCH_REACH"/> past where this step would carry it, against the scene's
        /// statics alone. If the ball would be through the surface it finds by the step's end, the speed it nears the
        /// surface at is cut to what brings it exactly into touch, and the speed along the surface is cut by
        /// <see cref="IMPACT_FRICTION"/> of what was taken off across it. The step then lands the ball on the surface
        /// and the solver has it from there; nothing is moved by hand.
        /// </summary>
        private void Catch(Vector3 at, ref BodyVelocity velocity, float speed, float dt)
        {
            NearestScenery nearest = new() { Statics = _statics };
            Vector3 direction = velocity.Linear / speed;
            float reach = speed * dt + CATCH_REACH;

            //And again a hair to each side when nothing was found: a ray along a shared edge is in neither triangle (SEAM_STEP)
            _simulation.RayCast(at, direction, reach, _bufferPool, ref nearest);
            if (!nearest.Hit) _simulation.RayCast(at + SEAM_ASIDE, direction, reach, _bufferPool, ref nearest);
            if (!nearest.Hit) _simulation.RayCast(at + SEAM_ACROSS, direction, reach, _bufferPool, ref nearest);
            if (!nearest.Hit) return;

            //The face's own normal, on the side the ray came from, whatever length the ray test left it at
            float length = nearest.Normal.Length();
            if (length < 1e-8f) return;

            Vector3 normal = nearest.Normal / length;
            float nearing = -Vector3.Dot(velocity.Linear, normal);
            if (nearing <= 0f) return;

            //How far the ball's surface stands off the plane it is nearing, zero or under for one already in touch
            float clearance = nearest.T * -Vector3.Dot(direction, normal) - BallsConstraintsBuilder.BALL_RADIUS;
            float allowed = MathF.Max(clearance, 0f) / dt;
            if (nearing <= allowed) return;

            float taken = nearing - allowed;
            Vector3 along = velocity.Linear + normal * nearing;
            float alongSpeed = along.Length();

            if (alongSpeed > 1e-5f) along *= MathF.Max(0f, 1f - IMPACT_FRICTION * taken / alongSpeed);

            velocity.Linear = along - normal * allowed;
        }

        //Whether the scenery itself is within GROUND_REACH under a point
        private bool GroundUnder(Vector3 at)
        {
            NearestScenery nearest = new() { Statics = _statics };
            _simulation.RayCast(at, -Vector3.UnitY, GROUND_REACH, _bufferPool, ref nearest);
            return nearest.Hit;
        }

        //The nearest of the scene's own statics along a ray: every other collidable is refused before it is tested
        private struct NearestScenery : IRayHitHandler
        {
            public HashSet<int> Statics;
            public bool Hit;
            public float T;
            public Vector3 Normal;

            public readonly bool AllowTest(CollidableReference collidable) =>
                collidable.Mobility == CollidableMobility.Static && Statics.Contains(collidable.StaticHandle.Value);

            public readonly bool AllowTest(CollidableReference collidable, int childIndex) => true;

            public void OnRayHit(in RayData ray, ref float maximumT, float t, Vector3 normal, CollidableReference collidable,
                int childIndex)
            {
                //Shortening the ray is what makes the last hit reported the nearest
                maximumT = t;
                Hit = true;
                T = t;
                Normal = normal;
            }
        }
    }
}
