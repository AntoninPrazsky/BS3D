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
    /// The scene's physical outline (#1343, #1344): the ground round the island and the island's own outside, and what
    /// stands on that ground or closes it in (a city's towers, a tent's canvas, a hall's rock, trunks and bales), as Bepu
    /// statics, so a ball that leaves the island comes down on what is drawn, or stops against it, instead of passing
    /// through it to the kill plane. Built from <see cref="SceneSolids"/>, which says where things are and knows no
    /// physics; one per world, for as long as the world lives.
    /// <para>
    /// <b>It changes no rule.</b> A static is the island's stone to <see cref="BallContactEventHandler"/>: a shot that
    /// touches one is spent, as it is on the dish. A shot that leaves the island's area, out past the island or up over
    /// the glass, has been decided as a miss before it can touch anything out there (<see cref="IslandArea"/>, the Game's
    /// escape watch), so what these statics add is where the ball is seen to end; <b>a roof over the island</b> (the big
    /// top's canvas and the cavern's vault) brings it back down into the arena, a dead ball. What stands inside the area a
    /// shot can meet undecided, and there the stone's rule is kept by hand: a shot <see cref="Catch"/> stops is named
    /// (<see cref="DecideStruck"/>), since a ball brought exactly into touch under something, with gravity taking it away
    /// again, may never make the contact the handler waits for.
    /// </para>
    /// <para>
    /// <b>Three kinds of static.</b> The ground is a ring of meshes on a polar grid (below). A box or a cylinder of the
    /// scene is a Bepu box or cylinder, one static each. A scene's triangles are sorted into meshes by where they lie:
    /// <see cref="SURFACE_SECTORS"/> wedges round the axis, the bands of <see cref="SURFACE_BANDS"/> out from it, and
    /// over or under <see cref="CLEAR_HEIGHT"/>, so that no mesh's bounds take in the field (the sectors' reason, below).
    /// What lies within <see cref="BAND_RADIUS"/> is built with the world; the rest waits its turn, nearest first
    /// (<see cref="BuildMore"/>).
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
    /// <see cref="FAR_SECTORS"/> wedges no static's bounds come within <see cref="CLEAR_RADIUS"/> of the axis under
    /// <see cref="CLEAR_HEIGHT"/> (a roof's do, over the field, where no ball of the cluster is), which the logic tests
    /// hold (<c>SceneCollidersTests</c>), so a level with nothing lying on the scenery steps exactly as it did.
    /// </para>
    /// <para>
    /// <b>What is far is built over the frames that follow.</b> Four fifths of the ground's triangles lie past
    /// <see cref="BAND_RADIUS"/>, where a ball is a speck, and building them with the rest doubled the first level build
    /// of a launch (measured in the Game on the desktop, the level Pinwheel: 110 ms without the colliders, 226 with). So
    /// <see cref="Build"/> adds the island's outside and whatever lies inside the band, and the host calls
    /// <see cref="BuildMore"/> while <see cref="Pending"/>: a sector of far ground, a mesh of far surface or a batch of
    /// far boxes a call, the nearest first. A shot takes longer than that to reach what is out there, and one that did
    /// not would pass through as every ball used to.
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

        /// <summary>
        /// The height the field rule ends at, in world Y: what stands higher is over the cluster, the glass and its
        /// winches whatever the level (the deepest shipped field hangs its plate under +20), so a roof's static may
        /// reach in over the axis up there, and a ball up there is looked at like any other. The big top's canvas is
        /// 63 over the field and the cavern's vault about 70.
        /// </summary>
        public const float CLEAR_HEIGHT = 40f;

        /// <summary>Wedges round the axis a scene's triangles are sorted into: 22.5 degrees each, as the near ground's.</summary>
        public const int SURFACE_SECTORS = 16;

        /// <summary>
        /// Where a scene's triangles are cut into bands, by their middle's distance from the axis: the first is what
        /// stands over the island's own air, the second ends where the far work begins (<see cref="BAND_RADIUS"/>), and
        /// the rest keep a far mesh small enough to build inside a frame.
        /// </summary>
        public static readonly float[] SURFACE_BANDS = { 30f, BAND_RADIUS, 160f, 320f };

        /// <summary>How many far boxes or cylinders one <see cref="BuildMore"/> adds.</summary>
        public const int PRIMITIVE_BATCH = 256;

        /// <summary>How far under its foot, and under the lowest ground that meets it, the drum's collider is carried.</summary>
        private const float DRUM_SKIRT = 1f;

        /// <summary>
        /// How hard the grass, the sand or the snow brakes a ball rolling on the scenery, per unit of its speed: a drag
        /// that grows with the square of the speed, so a shot that skids in at a grazing angle is braked hard and a ball
        /// rolling down a slope hardly. Bepu's spheres carry no rolling resistance (friction resists sliding, not rolling)
        /// and the integrator no damping, which is right for the dish, where a ball has to reach the drain, and wrong for a
        /// meadow: a ball there rolled until it ran out of ground. A drag in proportion to the speed brakes a slow roll as
        /// hard as a fast one, so whatever stops a skid in time holds the roll down a hillside to a crawl.
        /// <para>
        /// Measured with <see cref="ROLLING_RESISTANCE"/> (#1347): a ball let go on a long slope rolls at 0.8 units a second
        /// after eight seconds down 6°, 2.0 down 10°, 3.5 down 20° and 4.4 down 30°; pushed along level ground it stops
        /// 1.5 units on from 2 units a second, 9.3 from 10 and 37 from a skid at 190, every one within 5.3 seconds.
        /// </para>
        /// </summary>
        public const float ROLLING_DRAG = 0.15f;

        /// <summary>
        /// What the ground takes off a rolling ball's speed besides, as a share of gravity: a constant pull, so a slow
        /// ball stops in a finite time rather than creeping for ever. A ball rolling without slipping is pulled down a
        /// slope at 5/7 of gravity's share along it, so one that has stopped stays only where the slope's sine is under
        /// 7/5 of this, about 4.8°: on anything a player sees as a slope it rolls on down (#1347, where at 0.4 a ball that
        /// rolled up a hillside of up to 34° stayed where it stopped).
        /// </summary>
        public const float ROLLING_RESISTANCE = 0.06f;

        /// <summary>
        /// <see cref="ROLLING_RESISTANCE"/> on steps the scene draws as a smooth slope (<see cref="SceneSolids.Steps"/>,
        /// the big top's seats): a ball that stops there stays, as it would on a step, on a slope of up to 34° (the seats'
        /// rake is 25.5°).
        /// </summary>
        public const float STEP_RESISTANCE = 0.4f;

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

        /// <summary>Triangles in all the meshes together, the far ones included whether or not they are built yet.</summary>
        public int Triangles { get; private set; }

        /// <summary>Statics added to the simulation so far.</summary>
        public int Statics => _statics.Count;

        /// <summary>Whether something far is still to be built (<see cref="BuildMore"/>).</summary>
        public bool Pending => _nextJob < _jobs.Count;

        /// <summary>
        /// How many of the scene's boxes, cylinders and triangles were left out as unusable: a size or a point that is not
        /// a number, a box with no thickness, a triangle with no area. Zero for every scene as shipped; a host says so in
        /// its log when it is not, since a level must still start on bad scene data.
        /// </summary>
        public int Refused { get; private set; }

        private readonly Simulation _simulation;
        private readonly BufferPool _bufferPool;
        private readonly SceneSolids _solids;

        //The polar grid: the rings' radii, the columns' directions (the last column is the first again, exactly: a seam
        //closed on two roundings of the same angle would leave a sliver a ball's contact can catch on) and the ground's
        //height at each vertex, sampled when a sector first asks for it and NaN until then
        private readonly float[] _radii, _cos, _sin, _heights;
        private readonly int _bandRing, _farSectors;

        //What is still to be built, nearest first, and how far down the list the building has come
        private readonly List<Job> _jobs = new();
        private int _nextJob;

        //The scene's triangles sorted by the mesh each belongs to: the triangles' indices in mesh order, and where each
        //mesh's run of them starts (one more entry than there are meshes)
        private int[] _surfaceOrder, _surfaceStart;

        //The scene's boxes and cylinders, nearest the axis first
        private int[] _boxOrder, _cylinderOrder;

        //The balls Catch stopped since DecideStruck last asked
        private readonly List<PhysicsBall> _struck = new(8);

        private enum JobKind { FarGround, Surface, Boxes, Cylinders }

        //One BuildMore's work: a far sector of ground, one mesh of surface, or a run of boxes or cylinders
        private readonly record struct Job(JobKind Kind, int From, int Count, float Radius);

        //The handles of the scene's own statics, which Catch looks ahead at and no other: the island's floor holds what
        //reaches it as it always has, and a crate bounces its shots itself (Crates.BounceShots)
        private readonly HashSet<int> _statics = new();

        private SceneColliders(Simulation simulation, BufferPool bufferPool, SceneSolids solids, float footRadius,
            int outlineSpans, int farSectors)
        {
            _simulation = simulation;
            _bufferPool = bufferPool;
            _solids = solids;
            _radii = RingRadii(footRadius, solids.GroundReach);

            _bandRing = _radii.Length - 1;
            for (int ring = 0; ring < _radii.Length; ring++)
                if (_radii[ring] >= BAND_RADIUS) { _bandRing = ring; break; }

            //No far sectors where the ground ends inside the band
            _farSectors = _bandRing == _radii.Length - 1 ? 0 : farSectors;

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
        /// Builds the island's outside and what of the scene lies within <see cref="BAND_RADIUS"/> and adds them to
        /// <paramref name="simulation"/> as statics; what lies past it follows through <see cref="BuildMore"/> or
        /// <see cref="BuildRest"/>. They live for the simulation's lifetime, as <see cref="FunnelPhysics"/>' floor does:
        /// a new level gets a new simulation, and disposing it and clearing the pool releases the shapes and their
        /// triangle buffers.
        /// </summary>
        /// <param name="simulation">The simulation the statics are added to.</param>
        /// <param name="bufferPool">The pool the triangle buffers are taken from, and the one <see cref="Hold"/>'s ray casts
        /// use, so the pool of the thread that steps the world; the caller keeps ownership.</param>
        /// <param name="solids">What of the scene is solid (<c>SceneRenderer.TryGetSolids</c>, or a host's own for a
        /// scene it draws itself).</param>
        public static SceneColliders Build(Simulation simulation, BufferPool bufferPool, SceneSolids solids) =>
            BuildSectors(simulation, bufferPool, solids, NEAR_SECTORS, FAR_SECTORS);

        //The sector counts are arguments for the tests alone, which build the ground in one piece to see their own
        //check on the statics' bounds fail
        internal static SceneColliders BuildSectors(Simulation simulation, BufferPool bufferPool, SceneSolids solids,
            int nearSectors, int farSectors)
        {
            ArgumentNullException.ThrowIfNull(solids);

            SceneColliders colliders = solids.Ground != null
                ? BuildGround(simulation, bufferPool, solids, nearSectors, farSectors)
                : new SceneColliders(simulation, bufferPool, solids);

            colliders.SortSurfaces();
            colliders.SortPrimitives();

            //Nearest first, and what stands inside the band now. An insertion sort: stable, so the far ground's sectors
            //and a kind's batches keep their order, and the list is a few dozen long
            List<Job> jobs = colliders._jobs;
            for (int i = 1; i < jobs.Count; i++)
            {
                Job job = jobs[i];
                int at = i;
                for (; at > 0 && jobs[at - 1].Radius > job.Radius; at--) jobs[at] = jobs[at - 1];
                jobs[at] = job;
            }

            while (colliders.Pending && jobs[colliders._nextJob].Radius < BAND_RADIUS) colliders.BuildMore();

            return colliders;
        }

        //A scene with no ground: nothing of the polar grid, and no island's outside, which a ground alone could bring a
        //ball back to
        private SceneColliders(Simulation simulation, BufferPool bufferPool, SceneSolids solids)
        {
            _simulation = simulation;
            _bufferPool = bufferPool;
            _solids = solids;
            _radii = _cos = _sin = _heights = Array.Empty<float>();
        }

        private static SceneColliders BuildGround(Simulation simulation, BufferPool bufferPool, SceneSolids solids,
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

            for (int sector = 0; sector < colliders._farSectors; sector++)
                colliders._jobs.Add(new Job(JobKind.FarGround, sector, 1, BAND_RADIUS));

            return colliders;
        }

        /// <summary>
        /// Takes the scenery out of its simulation (#1344; the owner: a scene changed from the pause kept the old scene's
        /// shape): every static this added, each shape's memory back to the pool, and nothing more of what was still to be
        /// built. For a host whose scene changes under a running level, which then builds the new scene's own. Bepu wakes
        /// every sleeping body whose bounds the removed statics' bounds overlap, so a ball that lay on the old ground falls
        /// onto the new one, or to the kill plane where there is none; the cluster's bounds touch no scenery's
        /// (<c>NoStaticsBoundsReachTheField</c>), so it is not woken. This instance is spent afterwards.
        /// </summary>
        public void Remove()
        {
            foreach (int value in _statics)
            {
                StaticHandle handle = new(value);
                TypedIndex shape = _simulation.Statics[handle].Shape;
                _simulation.Statics.Remove(handle);
                _simulation.Shapes.RemoveAndDispose(shape, _bufferPool);
            }

            _statics.Clear();
            _struck.Clear();
            _nextJob = _jobs.Count;
        }

        /// <summary>
        /// Builds one more piece of what is past <see cref="BAND_RADIUS"/>, if any is left, the nearest first: a sector
        /// of ground, a mesh of the scene's surfaces, or <see cref="PRIMITIVE_BATCH"/> of its boxes or cylinders. The
        /// host calls it while <see cref="Pending"/>, between steps (it adds statics): once a frame at the least, and
        /// again inside the same frame for as long as it has the time to give.
        /// </summary>
        public void BuildMore()
        {
            if (!Pending) return;

            Job job = _jobs[_nextJob++];
            switch (job.Kind)
            {
                case JobKind.FarGround: BuildFarGround(job.From); break;
                case JobKind.Surface: BuildSurface(job.From); break;
                case JobKind.Boxes: BuildBoxes(job.From, job.Count); break;
                default: BuildCylinders(job.From, job.Count); break;
            }
        }

        /// <summary>Builds all that is left at once: a check or a measurement that wants the whole of it now.</summary>
        public void BuildRest()
        {
            while (Pending) BuildMore();
        }

        private void BuildFarGround(int sector)
        {
            int from = sector * SEGMENTS / _farSectors, to = (sector + 1) * SEGMENTS / _farSectors;
            int count = (to - from) * 2 * (_radii.Length - 1 - _bandRing);

            _bufferPool.Take<Triangle>(count, out Buffer<Triangle> buffer);
            int written = 0;

            for (int s = from; s < to; s++) GroundStrip(ref buffer, ref written, s, _bandRing, _radii.Length - 1);

            Add(buffer, written, count);
        }

        /// <summary>
        /// Sorts the scene's triangles into the meshes they will be built as (see the class remarks) and queues one job
        /// a mesh. A triangle goes where its middle lies; one with a point that is not a number, or with no area, is
        /// refused (<see cref="Refused"/>), since either would poison its mesh's bounds.
        /// </summary>
        private void SortSurfaces()
        {
            ReadOnlySpan<Microsoft.Xna.Framework.Vector3> points = _solids.Triangles;
            int triangles = points.Length / 3;
            if (triangles == 0) return;

            int bands = SURFACE_BANDS.Length + 1;
            int meshes = SURFACE_SECTORS * bands * 2;
            int[] meshOf = new int[triangles];
            int[] counts = new int[meshes + 1];

            for (int t = 0; t < triangles; t++)
            {
                Vector3 a = points[t * 3].ToNumerics(), b = points[t * 3 + 1].ToNumerics(), c = points[t * 3 + 2].ToNumerics();
                Vector3 middle = (a + b + c) / 3f;
                float area = Vector3.Cross(b - a, c - a).LengthSquared();

                //A NaN fails every comparison, so both tests are written to pass only a number
                if (!(area > 1e-12f) || !float.IsFinite(middle.X + middle.Y + middle.Z))
                {
                    meshOf[t] = -1;
                    Refused++;
                    continue;
                }

                float radius = MathF.Sqrt(middle.X * middle.X + middle.Z * middle.Z);
                int band = 0;
                while (band < SURFACE_BANDS.Length && radius >= SURFACE_BANDS[band]) band++;

                float turn = MathF.Atan2(middle.Z, middle.X) / MathF.Tau;
                int sector = (int)((turn - MathF.Floor(turn)) * SURFACE_SECTORS) % SURFACE_SECTORS;
                int over = middle.Y >= CLEAR_HEIGHT ? 1 : 0;

                meshOf[t] = (band * 2 + over) * SURFACE_SECTORS + sector;
                counts[meshOf[t] + 1]++;
            }

            //Counts into starts, then each triangle into its mesh's run
            for (int m = 0; m < meshes; m++) counts[m + 1] += counts[m];

            _surfaceStart = counts;
            _surfaceOrder = new int[counts[meshes]];
            int[] next = new int[meshes];

            for (int t = 0; t < triangles; t++)
            {
                int mesh = meshOf[t];
                if (mesh >= 0) _surfaceOrder[counts[mesh] + next[mesh]++] = t;
            }

            Triangles += _surfaceOrder.Length;

            for (int m = 0; m < meshes; m++)
            {
                if (counts[m + 1] == counts[m]) continue;

                int band = m / SURFACE_SECTORS / 2;
                _jobs.Add(new Job(JobKind.Surface, m, 1, band == 0 ? 0f : SURFACE_BANDS[band - 1]));
            }
        }

        private void BuildSurface(int mesh)
        {
            ReadOnlySpan<Microsoft.Xna.Framework.Vector3> points = _solids.Triangles;
            int from = _surfaceStart[mesh], count = _surfaceStart[mesh + 1] - from;

            _bufferPool.Take<Triangle>(count, out Buffer<Triangle> buffer);

            for (int i = 0; i < count; i++)
            {
                int t = _surfaceOrder[from + i] * 3;
                buffer[i] = new Triangle(points[t].ToNumerics(), points[t + 1].ToNumerics(), points[t + 2].ToNumerics());
            }

            Add(buffer, count, count);
        }

        /// <summary>
        /// Orders the scene's boxes and cylinders by how near the axis each can reach and queues them in runs of
        /// <see cref="PRIMITIVE_BATCH"/>; what can reach inside <see cref="BAND_RADIUS"/> is a run of its own, built
        /// with the world. One with a size that is not a number, or none, is refused.
        /// </summary>
        private void SortPrimitives()
        {
            ReadOnlySpan<SolidBox> boxes = _solids.Boxes;
            float[] reach = new float[boxes.Length];
            _boxOrder = new int[boxes.Length];
            int kept = 0;

            for (int b = 0; b < boxes.Length; b++)
            {
                Microsoft.Xna.Framework.Vector3 size = boxes[b].Size, centre = boxes[b].Centre;
                if (!(MathF.Min(size.X, MathF.Min(size.Y, size.Z)) > 1e-4f) || !float.IsFinite(size.X + size.Y + size.Z)
                    || !float.IsFinite(centre.X + centre.Y + centre.Z))
                {
                    Refused++;
                    continue;
                }

                //However it is turned, it reaches no nearer than its middle less half its diagonal
                reach[kept] = MathF.Sqrt(centre.X * centre.X + centre.Z * centre.Z) - size.Length() * 0.5f;
                _boxOrder[kept++] = b;
            }

            Queue(JobKind.Boxes, reach, ref _boxOrder, kept);

            ReadOnlySpan<SolidCylinder> cylinders = _solids.Cylinders;
            reach = new float[cylinders.Length];
            _cylinderOrder = new int[cylinders.Length];
            kept = 0;

            for (int c = 0; c < cylinders.Length; c++)
            {
                SolidCylinder cylinder = cylinders[c];
                Microsoft.Xna.Framework.Vector3 centre = cylinder.Centre, axis = cylinder.Axis;
                if (!(cylinder.Radius > 1e-4f) || !(cylinder.Length > 1e-4f) || !float.IsFinite(cylinder.Radius + cylinder.Length)
                    || !float.IsFinite(centre.X + centre.Y + centre.Z) || !(MathF.Abs(axis.LengthSquared() - 1f) < 1e-3f))
                {
                    Refused++;
                    continue;
                }

                reach[kept] = MathF.Sqrt(centre.X * centre.X + centre.Z * centre.Z) - cylinder.Radius - cylinder.Length * 0.5f;
                _cylinderOrder[kept++] = c;
            }

            Queue(JobKind.Cylinders, reach, ref _cylinderOrder, kept);
        }

        //Sorts a kind's primitives by reach and queues them: those inside the band as one run, the rest in batches
        private void Queue(JobKind kind, float[] reach, ref int[] order, int kept)
        {
            Array.Resize(ref order, kept);
            if (kept == 0) return;

            Array.Sort(reach, order, 0, kept);

            int near = 0;
            while (near < kept && reach[near] < BAND_RADIUS) near++;
            if (near > 0) _jobs.Add(new Job(kind, 0, near, 0f));

            for (int from = near; from < kept; from += PRIMITIVE_BATCH)
                _jobs.Add(new Job(kind, from, Math.Min(PRIMITIVE_BATCH, kept - from), reach[from]));
        }

        private void BuildBoxes(int from, int count)
        {
            ReadOnlySpan<SolidBox> boxes = _solids.Boxes;
            for (int i = from; i < from + count; i++)
            {
                SolidBox box = boxes[_boxOrder[i]];
                Microsoft.Xna.Framework.Quaternion turned = box.Orientation;
                Add(box.Centre.ToNumerics(), new Quaternion(turned.X, turned.Y, turned.Z, turned.W),
                    _simulation.Shapes.Add(new Box(box.Size.X, box.Size.Y, box.Size.Z)));
            }
        }

        private void BuildCylinders(int from, int count)
        {
            ReadOnlySpan<SolidCylinder> cylinders = _solids.Cylinders;
            for (int i = from; i < from + count; i++)
            {
                SolidCylinder cylinder = cylinders[_cylinderOrder[i]];
                Add(cylinder.Centre.ToNumerics(), FromUp(cylinder.Axis.ToNumerics()),
                    _simulation.Shapes.Add(new Cylinder(cylinder.Radius, cylinder.Length)));
            }
        }

        //The turn that carries a Bepu cylinder's own axis, Y, onto a unit direction
        private static Quaternion FromUp(Vector3 axis)
        {
            float dot = axis.Y;
            if (dot > 0.99999f) return Quaternion.Identity;
            if (dot < -0.99999f) return new Quaternion(1f, 0f, 0f, 0f);

            Vector3 about = Vector3.Cross(Vector3.UnitY, axis);
            return Quaternion.Normalize(new Quaternion(about.X, about.Y, about.Z, 1f + dot));
        }

        private void Add(Vector3 centre, Quaternion orientation, TypedIndex shape)
        {
            Quaternion unit = Quaternion.Normalize(orientation);
            if (!float.IsFinite(unit.X + unit.Y + unit.Z + unit.W)) unit = Quaternion.Identity;

            StaticHandle handle = _simulation.Statics.Add(new StaticDescription(centre, unit, shape));
            _statics.Add(handle.Value);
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
        /// quads stay about square all the way to <see cref="FAR_RADIUS"/>, or to <paramref name="reach"/> where the
        /// scene's ground ends sooner (a tent's wall), the last ring then standing exactly on it.
        /// </summary>
        internal static float[] RingRadii(float footRadius, float reach = float.PositiveInfinity)
        {
            List<float> radii = new();
            float radius = footRadius;
            float far = MathF.Min(FAR_RADIUS, reach);

            for (; radius < ArenaIsland.RADIUS + NEAR_REACH && radius < far; radius += NEAR_STEP) radii.Add(radius);
            for (float grow = 1f + MathF.Tau / SEGMENTS; radius < far; radius *= grow) radii.Add(radius);

            radii.Add(reach < FAR_RADIUS ? reach : radius);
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
        /// scenery is given its contact (<see cref="Catch"/>); a ball down on it is slowed (<see cref="ROLLING_DRAG"/>,
        /// <see cref="ROLLING_RESISTANCE"/>, <see cref="STEP_RESISTANCE"/> on steps), its spin by the same share as its
        /// speed, so a rolling ball goes on rolling rather than being left to skid. A sleeping ball is skipped, and a ball brought to a stop here is what lets its
        /// body sleep. A ball within <see cref="CLEAR_RADIUS"/> of the axis and under <see cref="CLEAR_HEIGHT"/>, where no
        /// scene static reaches, costs two compares.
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
            float drag = ROLLING_DRAG * dt;
            float shed = ROLLING_RESISTANCE * -gravityY * dt;
            float shedOnSteps = STEP_RESISTANCE * -gravityY * dt;
            Func<float, float, bool> steps = _solids.Steps;

            //Indexed: a List<T> on a per-step path
            for (int i = 0; i < balls.Count; i++)
            {
                BodyReference body = balls[i].BallReference;
                if (!body.Exists || !body.Awake) continue;

                Vector3 at = body.Pose.Position;
                if (at.Y < CLEAR_HEIGHT && at.X * at.X + at.Z * at.Z < CLEAR_RADIUS * CLEAR_RADIUS) continue;

                ref BodyVelocity velocity = ref body.Velocity;
                float speed = velocity.Linear.Length();

                if (speed * dt >= CATCH_TRAVEL && Catch(at, ref velocity, speed, dt)) _struck.Add(balls[i]);

                if (!IsDown(body) || !GroundUnder(at)) continue;

                //The drag's exact step, v / (1 + k v dt), which no speed can overshoot past zero
                speed = velocity.Linear.Length();
                float lost = steps != null && steps(at.X, at.Z) ? shedOnSteps : shed;
                float kept = speed / (1f + drag * speed) - lost;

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
        /// <returns>Whether the ball was stopped: it is against the scenery when this step ends.</returns>
        private bool Catch(Vector3 at, ref BodyVelocity velocity, float speed, float dt)
        {
            NearestScenery nearest = new() { Statics = _statics };
            Vector3 direction = velocity.Linear / speed;
            float reach = speed * dt + CATCH_REACH;

            //And again a hair to each side when nothing was found: a ray along a shared edge is in neither triangle (SEAM_STEP)
            _simulation.RayCast(at, direction, reach, _bufferPool, ref nearest);
            if (!nearest.Hit) _simulation.RayCast(at + SEAM_ASIDE, direction, reach, _bufferPool, ref nearest);
            if (!nearest.Hit) _simulation.RayCast(at + SEAM_ACROSS, direction, reach, _bufferPool, ref nearest);
            if (!nearest.Hit) return false;

            //The face's own normal, on the side the ray came from, whatever length the ray test left it at
            float length = nearest.Normal.Length();
            if (length < 1e-8f) return false;

            Vector3 normal = nearest.Normal / length;
            float nearing = -Vector3.Dot(velocity.Linear, normal);
            if (nearing <= 0f) return false;

            //How far the ball's surface stands off the plane it is nearing, zero or under for one already in touch
            float clearance = nearest.T * -Vector3.Dot(direction, normal) - BallsConstraintsBuilder.BALL_RADIUS;
            float allowed = MathF.Max(clearance, 0f) / dt;
            if (nearing <= allowed) return false;

            float taken = nearing - allowed;
            Vector3 along = velocity.Linear + normal * nearing;
            float alongSpeed = along.Length();

            if (alongSpeed > 1e-5f) along *= MathF.Max(0f, 1f - IMPACT_FRICTION * taken / alongSpeed);

            velocity.Linear = along - normal * allowed;
            return true;
        }

        /// <summary>
        /// Decides as misses the shots <see cref="Hold"/> has stopped against the scenery since this was last asked, and
        /// answers how many of them were still undecided: the host scores each as the miss a shot on the stone is. Called
        /// after the step, when its contacts have been handled, so a shot that landed on the cluster in that step is the
        /// cluster's. See the class remarks for why the handler's own contact cannot be waited for; a ball that is no
        /// shot, or a shot decided already, counts for nothing here.
        /// </summary>
        public int DecideStruck(PhysicsWorld world)
        {
            int decided = 0;

            for (int i = 0; i < _struck.Count; i++)
            {
                BodyReference body = _struck[i].BallReference;
                if (body.Exists && world.DecideMiss(body)) decided++;
            }

            _struck.Clear();
            return decided;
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
