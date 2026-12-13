using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// <b>Where a shot lands</b> — the one answer, asked twice. The contact handler asks it when a ball actually
    /// touches the cluster and attaches with the cell it gets back; the aim preview asks it every frame from the
    /// barrel's own line and draws a ghost in that cell.
    /// <para>
    /// That they are one function is the whole point of the type existing, and it is a correctness requirement
    /// rather than tidiness. #70 was opened because shots landed somewhere other than where they were aimed, and it
    /// records the trap in so many words: a line drawn over behaviour it does not share would disagree with the
    /// outcome and make the frustration <i>worse</i> than showing nothing. A preview that is a second
    /// implementation of the rule is a preview that lies, eventually.
    /// </para>
    /// <para>
    /// <b>There is no answer for the glass, and since #432 that is the rule rather than a gap.</b> A shot that struck
    /// the ceiling used to land on the field's top level (<c>TrySolveAgainstCeiling</c>), which the preview never
    /// asked — it only ever solves against a ball — so a ball could attach where no ghost had been shown, alone,
    /// hanging off the glass by nothing but its ceiling socket at the edge of the plate. A shot now only ever lands
    /// against a ball, which is the one question this type answers.
    /// </para>
    /// </summary>
    public static class ShotPlacement
    {
        /// <summary>
        /// Which cell a shot that touched <paramref name="hitBall"/> at <paramref name="worldContact"/> lands in,
        /// or <c>false</c> when it lands nowhere at all and the shot does not stick.
        /// </summary>
        /// <remarks>
        /// <b>The lattice frame is not a fixed offset from the world</b>, and treating it as one was the second
        /// cause found in #70. The cluster is a soft <c>BallSocket</c> network rather than a rigid body: the ceiling
        /// constraint anchors a ball's top to the plate's underside, which holds the top level a full unit above its
        /// lattice position, and that hangs off towards zero further down — measured on the structure balls
        /// actually hit, +1.10 / +1.03 / +1.02 / +1.00 high in the cluster against −0.04 lower down. It also sways
        /// whenever the cluster is struck. So a contact converted by <paramref name="worldOffset"/> alone is
        /// compared against ideal cells it can be more than a level away from, and no constant could correct it.
        /// <para>
        /// The frame is only true <i>at</i> the ball that was hit, so that is where the contact is anchored: the
        /// drift is measured on that one ball and taken out of the contact. Every candidate cell is one of its
        /// neighbours, so its drift is the right local estimate for all of them, and taking the whole vector rather
        /// than just its Y takes out the sway with it.
        /// </para>
        /// <para>
        /// <b><paramref name="worldOffset"/> cancels out of the decision entirely</b>, and that is worth knowing
        /// rather than tidying away: substitute the drift and the anchored contact reduces to
        /// <c>worldContact − hitBallPose + idealHit</c>. So the cell this answers was already immune to anything
        /// that moves the whole cluster — the descending glass ceiling included, which drags the structure a
        /// <c>CEILING_DESCENT_PER_STEP</c> further off its lattice with every step. What was <i>not</i> immune was
        /// the world position drawn at that cell, which is why the drift is now an output as well: see
        /// <see cref="CellWorldPosition"/>.
        /// </para>
        /// </remarks>
        /// <param name="map">The field. <b>Read only</b> — this decides, it does not place.</param>
        /// <param name="hitBall">The structure ball the shot touched, live pose and all.</param>
        /// <param name="worldContact">Where the touch happened, in world space.</param>
        /// <param name="worldOffset">The lattice-to-world offset the cluster was built with.</param>
        /// <param name="ceilingCentre">The glass plate's centre now, world space (it descends with the glass's steps): what
        /// decides whether the top level is offered at all (<see cref="RefusesTopLevel"/>, #1352).</param>
        /// <param name="cell">The cell, <b>only meaningful when this returns <c>true</c></b>.</param>
        /// <param name="clusterDrift">
        /// How far the cluster hangs off its lattice <i>here, right now</i> — measured on the ball that was hit
        /// and therefore the local truth for every cell around it. Handed back rather than kept private because
        /// it is the only thing that turns the answered cell into a world position: see
        /// <see cref="CellWorldPosition"/>, which is what the ghost, the arrival glide and the landing report
        /// are all placed by. Zero when this returns <c>false</c>.
        /// </param>
        public static bool TrySolveAgainstBall(BallsMap map, PhysicsBall hitBall, Vector3 worldContact,
            Vector3 worldOffset, Vector3 ceilingCentre, out XZLevel cell, out Vector3 clusterDrift)
        {
            cell = new XZLevel(-1, -1, -1);
            clusterDrift = Vector3.Zero;

            if (map == null || hitBall == null) return false;

            Vector3 drift = hitBall.BallReference.Pose.Position.ToXna()
                - (map.GetRealCenteredPosition(hitBall.ArrayPosition) + worldOffset);

            Vector3 anchoredContact = worldContact - worldOffset - drift;

            //NOT THE TOP LEVEL WHEN THE GLASS WOULD HAUL A BALL THERE UP (#1352, the owner's ruling): the shot then takes the
            //nearest free cell on any other level, and bounces when both rings hold none
            int skipLevel = RefusesTopLevel(map, worldOffset, drift, ceilingCentre) ? map.Levels - 1 : -1;

            //The first ring, then one ring further out. Both rings full means the shot does not stick, and that
            //is the answer rather than a failure - see TryFindEmptyCellInSecondRing on why it is not three rings.
            if (!map.TryFindEmptyCellNextTo(anchoredContact, hitBall.ArrayPosition, out cell, skipLevel)
                && !map.TryFindEmptyCellInSecondRing(anchoredContact, hitBall.ArrayPosition, out cell, skipLevel))
                return false;

            //Published only once there is a cell for it to place, so the two out parameters carry the same
            //contract as each other: on a refusal neither means anything. The
            //drift itself is a property of the ball that was hit and would be perfectly well defined here, which
            //is exactly why it is withheld - a caller reading it past a false return would be placing a ghost at
            //a cell of (-1, -1, -1).
            clusterDrift = drift;
            return true;
        }

        /// <summary>
        /// The furthest a landing in the field's top level may start from its glass socket's rest point and still be offered, in
        /// world units: a ball's width (#1352, <see cref="RefusesTopLevel"/>).
        /// </summary>
        public static readonly float MAX_GLASS_HAUL = 2f * BallsConstraintsBuilder.BALL_RADIUS;

        /// <summary>
        /// Whether a shot that struck a ball whose drift off its lattice is <paramref name="clusterDrift"/> is denied the field's
        /// top level (#1352, the owner's ruling of 2026-12-13): a ball landed there would start its glass socket more than
        /// <see cref="MAX_GLASS_HAUL"/> open, and the stiff socket would then haul it, and the group it had just joined, up to
        /// the glass in plain view.
        /// <para>
        /// <b>Why one answer serves every top-level cell round the hit.</b> A landing is put at its cell's lattice place plus the
        /// hit ball's drift (<see cref="CellWorldPosition"/>), and its glass socket is anchored under the plate over that same
        /// lattice X and Z, at the glass rest (<see cref="BallsConstraintsBuilder.CeilingSocketGap"/>). The lattice terms cancel:
        /// what is left is the drift against the plate, and that is the same for every top-level cell, so the level is offered
        /// or refused whole. Most top-level landings start under a tenth of a unit open (the play probe's median over v1.0's
        /// seventy levels); the refusal falls on a struck ball one level under the top that sags or swings well off its place,
        /// as on BigTop's soft lattice or a cluster swinging after a push.
        /// </para>
        /// </summary>
        /// <param name="ceilingCentre">The glass plate's centre now, world space.</param>
        public static bool RefusesTopLevel(BallsMap map, Vector3 worldOffset, Vector3 clusterDrift, Vector3 ceilingCentre)
            => GlassHaul(map, new XZLevel(0, 0, map.Levels - 1), worldOffset, clusterDrift, ceilingCentre) > MAX_GLASS_HAUL;

        /// <summary>
        /// How far open the glass socket of a ball landed in top-level <paramref name="cell"/> would start, for a hit whose drift
        /// is <paramref name="clusterDrift"/>: the attach's own measure (<see cref="BallsConstraintsBuilder.CeilingSocketGap"/>)
        /// asked of the place the landing is put at (<see cref="CellWorldPosition"/>).
        /// </summary>
        public static float GlassHaul(BallsMap map, XZLevel cell, Vector3 worldOffset, Vector3 clusterDrift, Vector3 ceilingCentre)
            => BallsConstraintsBuilder.CeilingSocketGap(CellWorldPosition(map, cell, worldOffset, clusterDrift).ToNumerics(),
                ceilingCentre.ToNumerics(), (map.GetRealCenteredPosition(cell) + worldOffset).ToNumerics());

        /// <summary>
        /// How much farther from the touch than the cell the solve chose a promised cell may stand and still be kept, in world
        /// units (<see cref="KeepsPromise"/>).
        /// </summary>
        public const float PROMISE_SLACK = 0.5f;

        /// <summary>
        /// Whether a shot that struck <paramref name="hitBall"/> keeps the promise its ghost made as it left (#1192): it
        /// lands in <paramref name="promisedCell"/> rather than in <paramref name="solvedCell"/>, the cell
        /// <see cref="TrySolveAgainstBall"/> answered for this touch.
        /// <para>
        /// <b>Why a promise is kept at all.</b> The ghost is the solve asked of the cluster as it stood when the shot left,
        /// and the landing is the same solve asked of the cluster as it stands when the shot arrives, a few steps later. A
        /// cluster that moves in between, swinging under the push a landing gives it (<see cref="ShotPush"/>), moves the touch
        /// across the ball, and a touch near the line between two free cells then picks the other one: one shot in six
        /// landed beside its ghost when shots followed each other 0.3 s apart into a pushed cluster, against one in sixty
        /// without the push. A player aims at the ghost, so when the shot strikes the very ball the ghost was solved against, and the
        /// promised cell is still free, still one the solve may answer for that ball (its first ring, or its second when the
        /// first is full) and within <see cref="PROMISE_SLACK"/> as near the touch as the solve's own cell, the ghost's cell
        /// is where it goes. A shot the swing brings onto another ball lands by the solve alone.
        /// </para>
        /// </summary>
        /// <param name="worldContact">Where the touch happened, in world space.</param>
        /// <param name="clusterDrift">What <see cref="TrySolveAgainstBall"/> measured on <paramref name="hitBall"/>.</param>
        /// <param name="ceilingCentre">The glass plate's centre now: a promised top-level cell the glass would now haul a ball up
        /// to is not kept (<see cref="RefusesTopLevel"/>, #1352).</param>
        public static bool KeepsPromise(BallsMap map, PhysicsBall hitBall, Vector3 worldContact, Vector3 worldOffset,
            Vector3 clusterDrift, Vector3 ceilingCentre, XZLevel solvedCell, XZLevel? promisedCell, PhysicsBall promisedAgainst)
        {
            if (map == null || hitBall == null || promisedCell is not XZLevel promised || !ReferenceEquals(hitBall, promisedAgainst)
                || promised.Equals(solvedCell))
                return false;

            XZLevel size = new(map.StageSizeX, map.StageSizeZ, map.Levels);
            if (promised.X < 0 || promised.Z < 0 || promised.Level < 0
                || promised.X >= size.X || promised.Z >= size.Z || promised.Level >= size.Level) return false;

            StaticBall[,,] cells = map.GetStaticBallsArray();
            if (cells[promised.X, promised.Z, promised.Level] != null) return false;

            //The ghost was solved against the cluster as it stood when the shot left; the haul is the cluster's as it stands now
            if (promised.Level == size.Level - 1 && RefusesTopLevel(map, worldOffset, clusterDrift, ceilingCentre)) return false;

            //One the solve may answer for this ball: beside it, or - only when the solve itself had to go there, its first ring
            //being full - beside a ball beside it
            XZLevel hit = hitBall.ArrayPosition;
            bool inRing = IsNeighbour(hit, promised, size);
            if (!inRing && !IsNeighbour(hit, solvedCell, size))
                foreach (XZLevel neighbour in BallsMap.GetNeighboringCells(hit, size))
                    if (cells[neighbour.X, neighbour.Z, neighbour.Level] != null && IsNeighbour(neighbour, promised, size))
                    {
                        inRing = true;
                        break;
                    }

            if (!inRing) return false;

            //Nearly as near the touch as the solve's own cell, in the frame the solve measured it in
            Vector3 anchored = worldContact - worldOffset - clusterDrift;
            return Vector3.Distance(map.GetRealCenteredPosition(promised), anchored)
                <= Vector3.Distance(map.GetRealCenteredPosition(solvedCell), anchored) + PROMISE_SLACK;
        }

        //By the map's own neighbour rule (GetNeighboringCells), not a second copy of its parity arithmetic
        private static bool IsNeighbour(XZLevel of, XZLevel cell, XZLevel size)
        {
            foreach (XZLevel neighbour in BallsMap.GetNeighboringCells(of, size))
                if (neighbour.Equals(cell)) return true;

            return false;
        }

        /// <summary>
        /// Where a solved cell actually <b>is</b>, in world space, as the cluster hangs this instant: the cell's
        /// ideal lattice position, taken up into the world frame and then corrected by the local drift the solve
        /// measured.
        /// </summary>
        /// <remarks>
        /// It exists because the ideal lattice position is <i>not</i> where a ball in that cell comes to rest, and
        /// treating it as though it were is a defect that grows over a level rather than a small constant error.
        /// Two things move the cluster off its lattice. The structure hangs from the plate by an anchor that holds
        /// the top level a ball diameter under it, so at rest the cluster is already stretched — measured in #70 as
        /// +1.10 at the top decaying to −0.04 deep down. And the glass <b>descends</b>: every step drags the whole
        /// structure a further <c>CEILING_DESCENT_PER_STEP</c> down while the lattice stays exactly where the level
        /// hung it, so by the end of an authored level the two are the better part of ten levels apart.
        /// <para>
        /// Everything a solved cell is drawn or reported at goes through here, for the reason the type exists at
        /// all: the ghost of the landing preview, the glide a landed ball is drawn arriving with, and the world
        /// position the landing is announced at (the thunk's panning, the award's birth point). Placed from the
        /// lattice alone, the ghost floated where the cluster used to hang, the glide launched the ball from
        /// several diameters below its own impact, and the award flew in from above the cluster's roof.
        /// </para>
        /// <para>
        /// <paramref name="worldOffset"/> and the offset folded into <paramref name="clusterDrift"/> cancel, so
        /// this is really "the hit ball's live pose plus the cell's lattice offset from it". Both are taken anyway,
        /// because a caller holding one and not the other would have to know that to be safe.
        /// </para>
        /// </remarks>
        public static Vector3 CellWorldPosition(BallsMap map, XZLevel cell, Vector3 worldOffset, Vector3 clusterDrift)
            => map.GetRealCenteredPosition(cell) + worldOffset + clusterDrift;

        /// <summary>
        /// The first structure ball a shot leaving <paramref name="origin"/> along <paramref name="direction"/>
        /// would touch, and where it would touch it. False when the line reaches none of them.
        /// </summary>
        /// <remarks>
        /// This is a <b>swept sphere</b> and not a ray, which is the difference between a preview that is right and
        /// one that is nearly right: the shot has a radius, so it touches the first ball whose surface the moving
        /// surface reaches, and a thin line down the middle of the bore misses a ball sitting just off to the side
        /// that the ball itself would clip. Testing the line against each structure ball grown by the sum of the two
        /// radii is exactly that question, in closed form.
        /// <para>
        /// It walks the live <c>PhysicsBall</c> array rather than asking the simulation, for two reasons. It is the
        /// same array the attach path consults, so the two cannot disagree about which balls exist. And a Bepu
        /// sweep would need a shape, a pool and a hit handler per frame where this needs a few hundred dot products
        /// and <b>allocates nothing</b> — it is called every frame the gun is aimed, which is the per-frame budget
        /// <c>BestPractices.md</c> §3 is about.
        /// </para>
        /// <para>
        /// The one thing it cannot promise is the stepped simulation's own answer. The shot travels in discrete
        /// steps (1.667 world units at <c>SHOOT_SPEED</c> against a 1/120 s step), and the cluster goes on
        /// swaying during the ~0.1 s of flight. Both are small against a cell of 1.0, and both were measured in
        /// #70 — but this is why the preview is a ghost rather than a promise.
        /// <para>
        /// The step term is the smaller of the two now: the shot's collidable is <b>swept</b>
        /// (<see cref="PhysicsWorld"/>'s constructor, and the measurement that forced it), so the contact is
        /// placed at the solved time of impact inside the step rather than wherever the first overlapping step
        /// happened to leave the ball. #70's figures predate that change and have not been re-measured against
        /// it, so read them as the worst case rather than the current one.
        /// </para>
        /// </para>
        /// </remarks>
        /// <param name="balls">The live structure. Null entries are cells a release has emptied.</param>
        /// <param name="origin">The muzzle, in world space.</param>
        /// <param name="direction">The aim. Need not be normalised.</param>
        /// <param name="radiusSum">The shot's radius plus a structure ball's — the grown sphere's radius.</param>
        /// <param name="hit">The ball reached first, or null.</param>
        /// <param name="worldContact">Where the two surfaces meet, on the line between the centres.</param>
        public static bool TryFindFirstHit(PhysicsBall[,,] balls, Vector3 origin, Vector3 direction,
            float radiusSum, out PhysicsBall hit, out Vector3 worldContact)
        {
            hit = null;
            worldContact = Vector3.Zero;

            if (balls == null) return false;

            //A degenerate aim, guarding the normalise below. The barrel always points somewhere in play, so this
            //is a guard against a caller with nothing aimed yet rather than a case the gun produces.
            float lengthSquared = direction.LengthSquared();
            if (lengthSquared < Constants.THOUSANDTH) return false;

            Vector3 aim = direction / MathF.Sqrt(lengthSquared);

            return TryFindFirstHitOnSegment(balls, origin, aim, float.MaxValue, radiusSum,
                out hit, out worldContact, out _);
        }

        /// <summary>
        /// <see cref="TryFindFirstHit"/> over a <b>bounded</b> run of the line — the same closed-form swept
        /// test, stopped at <paramref name="maxDistance"/> and reporting how far along the touch happened.
        /// <para>
        /// Split out by #332 so the straight solver and the curved one are the same arithmetic rather than two
        /// implementations of it. A curved flight is a polyline, and each of its segments is exactly this
        /// question; if the two ever drifted apart, the ghost and the attach would disagree on the very levels
        /// the curve exists for — which is the one thing this whole class is written to prevent.
        /// </para>
        /// </summary>
        /// <param name="aim">Unit.</param>
        /// <param name="maxDistance">How far along the ray still counts as this segment. <see cref="float.MaxValue"/>
        /// for the unbounded line.</param>
        /// <param name="distance">How far along <paramref name="aim"/> the surfaces first met.</param>
        public static bool TryFindFirstHitOnSegment(PhysicsBall[,,] balls, Vector3 origin, Vector3 aim,
            float maxDistance, float radiusSum, out PhysicsBall hit, out Vector3 worldContact, out float distance)
        {
            hit = null;
            worldContact = Vector3.Zero;
            distance = 0f;

            float grownSquared = radiusSum * radiusSum;
            float nearest = maxDistance;
            Vector3 nearestCentre = Vector3.Zero;

            int sizeX = balls.GetLength(0), sizeZ = balls.GetLength(1), sizeLevel = balls.GetLength(2);

            for (int level = 0; level < sizeLevel; level++)
                for (int x = 0; x < sizeX; x++)
                    for (int z = 0; z < sizeZ; z++)
                    {
                        PhysicsBall candidate = balls[x, z, level];
                        if (candidate == null) continue;

                        Vector3 centre = candidate.BallReference.Pose.Position.ToXna();
                        Vector3 toCentre = centre - origin;

                        //How far along the aim the closest approach is. Behind the muzzle is not a hit: the gun
                        //sits under the cluster and half of it would otherwise be "hit" out of the back of the bore.
                        //
                        //And the closest approach is NOT bounded by the segment: the surfaces meet half a chord before it
                        //(up to the radius sum), so a ball whose closest approach lies past this segment's end can still be
                        //met inside it. Tested against `nearest` itself, such a ball was lost for good - not met in this
                        //segment because its centre was beyond it, and not in the next because the touch had begun before
                        //that one's start (#696). The unbounded straight line never saw it, which is why the preview was
                        //honest until a flight was cut into steps (wells, crates, gravity).
                        float along = Vector3.Dot(toCentre, aim);
                        if (along <= 0f || along - radiusSum >= nearest) continue;

                        //Closest approach, squared. Grown by both radii, so this is the moving surface's touch.
                        float perpendicularSquared = toCentre.LengthSquared() - along * along;
                        if (perpendicularSquared > grownSquared) continue;

                        //Back off to where the surfaces first meet rather than to the closest approach
                        float halfChord = MathF.Sqrt(MathF.Max(grownSquared - perpendicularSquared, 0f));
                        float entry = along - halfChord;
                        if (entry < 0f || entry >= nearest) continue;

                        nearest = entry;
                        nearestCentre = centre;
                        hit = candidate;
                    }

            if (hit == null) return false;

            distance = nearest;

            //The contact is on the line between the two centres, a structure ball's radius in from its centre --
            //which is where the narrow phase would put it, and what the cell search measures against.
            Vector3 shotCentre = origin + aim * nearest;
            Vector3 toShot = shotCentre - nearestCentre;
            float distanceToCentre = toShot.Length();

            worldContact = distanceToCentre < Constants.THOUSANDTH
                ? nearestCentre
                : nearestCentre + toShot * (BallsConstraintsBuilder.BALL_RADIUS / distanceToCentre);

            return true;
        }

        /// <summary>
        /// How far a flight the curved solver will follow before giving up, in world units. A shot crosses the
        /// arena in about 25 units, so this is four times the longest real flight and is there to bound the loop
        /// rather than to be reached. A distance and not a time: a slower shot (the Game's <c>shotspeed=</c>
        /// trial, #1007) is followed as far as the shipped one, where half a second at 50 units a second stopped
        /// the ghost short of a cluster the shot itself reached. At 200 units a second it is the half second it was.
        /// </summary>
        private const float MAX_FLIGHT_DISTANCE = 100f;

        /// <summary>
        /// The step the curved solver integrates at, in seconds — <b>the simulation's own</b>
        /// (<see cref="PhysicsWorld.FIXED_TIMESTEP"/>, read rather than restated since #585), because the two
        /// have to agree and not merely be close.
        /// </summary>
        private const float INTEGRATION_STEP = PhysicsWorld.FIXED_TIMESTEP;

        /// <summary>
        /// <see cref="TryFindFirstHit"/> with the gravity wells of #332 bending the flight: the first structure
        /// ball a shot leaving <paramref name="origin"/> at <paramref name="velocity"/> would touch, following
        /// the curve rather than a line.
        /// </summary>
        /// <remarks>
        /// <b>⚠ IT IS THE SIMULATION'S OWN ARITHMETIC AND THAT IS A REQUIREMENT, NOT A RESEMBLANCE.</b> The step
        /// applies the field's acceleration to a shot's velocity immediately before Bepu integrates the pose
        /// (<see cref="PhysicsWorld.PerStepForces"/>), which is semi-implicit Euler: <c>v += a(p)·dt</c> then
        /// <c>p += v·dt</c>. This loop is those two lines, at the same <see cref="INTEGRATION_STEP"/>, off the
        /// same <see cref="GravityWells"/> snapshot. Anything else — a nicer integrator, a coarser step, a
        /// second copy of the constants — and the ghost drifts from the attach, which is the exact
        /// disagreement this whole class exists to prevent, arriving with a curve on it.
        /// <para>
        /// <b>It stays cheap by not integrating where there is nothing to integrate.</b> The kernel reaches
        /// zero at <c>GravityWells.RANGE</c>, so outside every well the flight is exactly straight and is
        /// jumped in ONE segment (<see cref="GravityWells.DistanceToField"/> says how far that runs). Only
        /// inside the field does it step small. A shot passing one well costs a couple of long segments and
        /// about five short ones, against sixty short ones for a naive fixed-step integration — which is the
        /// difference between an aim path that can afford this every frame and one that cannot. With no wells
        /// standing it is <see cref="TryFindFirstHit"/> and one branch, which is what every level shipped today
        /// pays.
        /// </para>
        /// <para>
        /// <b>World gravity is modelled only when asked for</b> (<paramref name="worldGravity"/>, or a level with crates,
        /// which always steps the flight). It was left out on the reasoning that a shot falls four thousandths of a cell
        /// over its flight; <b>measured in #696 it falls 0.03 to 0.06 of a unit over the 10 to 16 steps it takes to reach
        /// a cluster</b> (the rig's shots, from the barrel's line to the first touch), which is enough to move a graze
        /// from one ball to its neighbour and was a large part of why a shot landed in another cell than its ghost. The
        /// Game's preview asks for it, so the ghost is the flight the simulation integrates (the rig measured the two to
        /// agree to better than a thousandth of a unit at every step); the analysis tools that sweep thousands of
        /// shots (<c>SagProbe</c>) do not, since a hundredth of a unit changes none of what they
        /// ask. #741 will give scenes their own gravity: this then wants the world's, not <c>EARTH_GRAVITY</c>.
        /// </para>
        /// </remarks>
        /// <param name="velocity">The shot's launch velocity — direction times the caller's speed, which is the
        /// thing that decides how far a well can bend it.</param>
        /// <param name="wells">This frame's snapshot. Null or empty takes the straight path.</param>
        /// <param name="crates">The level's crates (#257), which the flight banks off as the simulation's shot does
        /// (<see cref="Crates.BounceShots"/>) — off the same <see cref="Crates.TryFindFirstFace"/> and
        /// <see cref="Crates.Reflect"/>. Null or empty, with no wells and no gravity, takes the straight path.</param>
        /// <param name="worldGravity">Whether the flight falls as the simulation's shot does (#696): stepped at the
        /// simulation's own step, semi-implicit Euler, gravity included. False takes the straight path when nothing else
        /// bends the flight, which is the cheap one.</param>
        /// <param name="path">Filled with the flight's knots — the muzzle first, then the end of every segment
        /// walked, and last the touch. Cleared first; left alone entirely when null, which is every caller that
        /// only wants the answer. <b>It is what lets the aim BEAM follow the curve</b>: a straight line drawn
        /// from the muzzle to a contact the ball reaches by curving is a guide that lies about the middle of
        /// the flight while telling the truth about its end, which is worse than either.</param>
        /// <param name="lead">Whether to lead a moving cluster (#1192): when the ball the flight meets moves faster than
        /// <see cref="LEAD_MIN_SPEED"/>, the flight is flown again at the shot's velocity less that ball's, as the ball sees
        /// it, so the touch is where the shot meets it after the steps it flies and not where it stands now. A level with
        /// crates is never led: they do not move with the cluster. False, every caller but the Game's preview and what solves
        /// as it does, takes the cluster as it stands.</param>
        public static bool TryFindFirstHitCurved(PhysicsBall[,,] balls, Vector3 origin, Vector3 velocity,
            float radiusSum, GravityWells wells, out PhysicsBall hit, out Vector3 worldContact,
            List<Vector3> path = null, Crates crates = null, bool worldGravity = false, bool lead = false)
        {
            if (!TryFindFirstHitCurvedStill(balls, origin, velocity, radiusSum, wells, out hit, out worldContact, path, crates,
                    worldGravity))
                return false;

            //LEADING A MOVING CLUSTER (#1192): the ball the flight meets is asked how fast it is moving, and the flight is
            //flown again as that ball sees it, at the shot's velocity less the ball's, so the touch is where the shot meets
            //it after the few steps it flies rather than where it stands now. Not with crates, which do not move with it
            if (!lead || (crates != null && crates.Count > 0)) return true;

            Vector3 moving = hit.BallReference.Velocity.Linear.ToXna();
            if (moving.LengthSquared() < LEAD_MIN_SPEED * LEAD_MIN_SPEED) return true;

            return TryFindFirstHitCurvedStill(balls, origin, velocity - moving, radiusSum, wells, out hit, out worldContact, path,
                crates, worldGravity);
        }

        /// <summary>
        /// How fast a struck ball has to be moving, in units a second, before the preview leads it (<see cref="TryFindFirstHitCurved"/>'s
        /// <c>lead</c>). A hanging cluster at rest creeps at a few hundredths; a pushed one swings at a unit or more.
        /// </summary>
        public const float LEAD_MIN_SPEED = 0.05f;

        private static bool TryFindFirstHitCurvedStill(PhysicsBall[,,] balls, Vector3 origin, Vector3 velocity,
            float radiusSum, GravityWells wells, out PhysicsBall hit, out Vector3 worldContact,
            List<Vector3> path, Crates crates, bool worldGravity)
        {
            hit = null;
            worldContact = Vector3.Zero;

            path?.Clear();
            path?.Add(origin);

            if (balls == null) return false;

            bool noWells = wells == null || wells.Count == 0;
            if (crates != null && crates.Count == 0) crates = null;
            bool stepped = crates != null || worldGravity;

            //Every level shipped today, and most shots on a level that has wells: no field, no curve, no crate.
            if (noWells && !stepped)
            {
                bool straightHit = TryFindFirstHit(balls, origin, velocity, radiusSum, out hit, out worldContact);
                if (path != null && straightHit) path.Add(worldContact);
                return straightHit;
            }

            float speedSquared = velocity.LengthSquared();
            if (speedSquared < Constants.THOUSANDTH) return false;

            //The flight's budget in seconds at the speed it leaves at (MAX_FLIGHT_DISTANCE's reason)
            float maxFlightSeconds = MAX_FLIGHT_DISTANCE / MathF.Sqrt(speedSquared);

            System.Numerics.Vector3 position = origin.ToNumerics();
            System.Numerics.Vector3 shotVelocity = velocity.ToNumerics();
            float flown = 0f;

            //WITH CRATES, A STEP FAR FROM THE CLUSTER IS NOT ASKED ABOUT IT (#257's review): the stepped flight walks the
            //whole lattice once a step, and a miss flies sixty of them - sixty walks of a thousand balls a frame on the
            //levels where the gun is most often aimed at a wall. The cluster's bounds, grown by both radii, are taken
            //once here, and a step whose segment's box misses them cannot touch a ball.
            System.Numerics.Vector3 near = default, far = default;
            if (stepped) ClusterBounds(balls, radiusSum, out near, out far);

            while (flown < maxFlightSeconds)
            {
                float speed = shotVelocity.Length();
                if (speed < Constants.THOUSANDTH) return false;

                System.Numerics.Vector3 heading = shotVelocity / speed;

                //How far the straight run ahead lasts. Zero means we are inside the field already.
                //
                //⚠ AND A BOUNDARY NEARER THAN ONE STEP COUNTS AS BEING INSIDE, which is a termination
                //requirement before it is an approximation. Jumping "to the boundary" advances the flight
                //clock by `segment / speed`, so a boundary a hair ahead advances it by a hair — and the next
                //pass finds the boundary a hair ahead again. The loop then runs for ever with `flown` never
                //reaching its bound, which is exactly what it did: the harness hung rather than failing.
                //Taking the step instead is also the physically honest reading, since a step of that length
                //crosses the boundary anyway.
                //WITH CRATES THE WHOLE FLIGHT IS STEPPED, AND WORLD GRAVITY WITH IT (#257). A bank shot flies two legs
                //where a plain one flies one, and the test that proved the bounce found the gravity this solver leaves
                //out was a tenth of a unit by the time a 28-unit bank shot reached the cluster - enough to touch the
                //ball under the one promised. So on a level with crates the flight is integrated as the simulation
                //integrates it, gravity included, at the step; on every other level nothing here has changed.
                float toField = stepped ? 0f : noWells ? float.MaxValue : wells.DistanceToField(position, heading);
                float stepReach = speed * INTEGRATION_STEP;

                if (toField > stepReach)
                {
                    //Outside every well the acceleration is exactly zero, so this whole run is one straight
                    //segment and jumping it loses nothing. Bounded by the flight budget so a shot aimed into
                    //empty sky terminates on the same rule everything else here does.
                    float remaining = speed * (maxFlightSeconds - flown);
                    float segment = MathF.Min(toField, remaining);

                    if (TryFindFirstHitOnSegment(balls, position.ToXna(), heading.ToXna(), segment, radiusSum,
                            out hit, out worldContact, out _))
                    {
                        path?.Add(worldContact);
                        return true;
                    }

                    //No well ahead and no ball on the line: the shot is gone. The path still gets its far end,
                    //so an open-ended beam has something to fade along.
                    if (toField >= float.MaxValue)
                    {
                        path?.Add((position + heading * segment).ToXna());
                        return false;
                    }

                    position += heading * segment;
                    flown += segment / speed;
                    path?.Add(position.ToXna());
                    continue;
                }

                //⚠ INSIDE THE FIELD, AND THE ORDER OF THESE THREE LINES IS THE WHOLE AGREEMENT WITH THE
                //SIMULATION. PerStepForces applies the acceleration BEFORE Bepu integrates the pose, so the
                //pose moves at the velocity the force has already changed — semi-implicit Euler. Testing the
                //segment against the velocity as it was BEFORE the force would be a different integrator by
                //one force application per step, and the ghost would sit a little short of the attach on
                //every curved shot: the disagreement is small, systematic, and exactly the kind #70 records.
                System.Numerics.Vector3 acceleration = noWells ? System.Numerics.Vector3.Zero : wells.Acceleration(position);
                if (stepped) acceleration.Y += Constants.EARTH_GRAVITY;
                shotVelocity += acceleration * INTEGRATION_STEP;

                speed = shotVelocity.Length();
                if (speed < Constants.THOUSANDTH) return false;

                heading = shotVelocity / speed;

                //The step's flight, bounced off any crate inside it with no force between the bounces — what
                //Crates.BounceShots does to the ball after the same force (#257). Each leg is asked about the cluster
                //first, since a ball reached before the face is reached at all.
                float stepLeft = INTEGRATION_STEP;
                for (int bounce = 0; bounce <= Crates.MAX_BOUNCES && stepLeft > 0f; bounce++)
                {
                    float legSpeed = shotVelocity.Length();
                    if (legSpeed < Constants.THOUSANDTH) return false;

                    System.Numerics.Vector3 legHeading = shotVelocity / legSpeed;
                    float reach = legSpeed * stepLeft;

                    float toFace = reach;
                    System.Numerics.Vector3 face = System.Numerics.Vector3.Zero;
                    bool facing = bounce < Crates.MAX_BOUNCES && crates != null
                        && crates.TryFindFirstFace(position, legHeading, reach, BallsConstraintsBuilder.BALL_RADIUS, out toFace, out face);

                    float leg = facing ? toFace : reach;
                    if ((!stepped || SegmentNear(position, legHeading * leg, near, far))
                        && TryFindFirstHitOnSegment(balls, position.ToXna(), legHeading.ToXna(), leg,
                            radiusSum, out hit, out worldContact, out _))
                    {
                        path?.Add(worldContact);
                        return true;
                    }

                    if (!facing)
                    {
                        position += legHeading * reach;
                        break;
                    }

                    position += legHeading * toFace;
                    shotVelocity = Crates.Reflect(shotVelocity, face);
                    stepLeft -= toFace / legSpeed;
                    path?.Add(position.ToXna());
                }

                flown += INTEGRATION_STEP;

                //A knot a step where the field bends the flight; with crates alone the flight between two bounces is a
                //line (the world's gravity bends it by a hair the beam cannot show), so the knots are the bounces and the end
                if (!noWells) path?.Add(position.ToXna());
            }

            if (noWells) path?.Add(position.ToXna());
            return false;
        }

        //The structure's bounds, grown by the touch's radius: a segment whose own box misses them cannot meet a ball
        private static void ClusterBounds(PhysicsBall[,,] balls, float radiusSum, out System.Numerics.Vector3 min,
            out System.Numerics.Vector3 max)
        {
            min = new System.Numerics.Vector3(float.MaxValue);
            max = new System.Numerics.Vector3(float.MinValue);

            foreach (PhysicsBall ball in balls)
            {
                if (ball == null) continue;
                System.Numerics.Vector3 at = ball.BallReference.Pose.Position;
                min = System.Numerics.Vector3.Min(min, at);
                max = System.Numerics.Vector3.Max(max, at);
            }

            System.Numerics.Vector3 grow = new(radiusSum);
            min -= grow;
            max += grow;
        }

        private static bool SegmentNear(System.Numerics.Vector3 from, System.Numerics.Vector3 travel,
            System.Numerics.Vector3 min, System.Numerics.Vector3 max)
        {
            System.Numerics.Vector3 to = from + travel;
            System.Numerics.Vector3 low = System.Numerics.Vector3.Min(from, to), high = System.Numerics.Vector3.Max(from, to);

            return low.X <= max.X && high.X >= min.X && low.Y <= max.Y && high.Y >= min.Y && low.Z <= max.Z && high.Z >= min.Z;
        }
    }
}
