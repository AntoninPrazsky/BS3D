using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.Constraints;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// The cluster in Bepu: builds the constrained ball structure from a map, attaches a shot to it, and releases what a
    /// landing takes: the match rule, and <see cref="ResolveDisconnected"/>, the pass every removal ends in.
    /// <para>
    /// <b>Where the special kinds stand (#1316).</b> Each kind's rule is a partial file of its own,
    /// <c>BallsConstraintsBuilder.&lt;Kind&gt;.cs</c>: Bomb, Zap, Acid, Frozen, Infectious and Cutter, named as
    /// <see cref="BallKind"/> is and as the kind's look in <c>BallRenderSet.&lt;Kind&gt;.cs</c>. This file keeps what has to
    /// stay in one place. That is the building and connecting, which are the only writers of the handle bookkeeping
    /// <see cref="ClusterInvariants"/> checks, and the release. A new kind that removes balls adds its file, ends in
    /// <see cref="ResolveDisconnected"/>, and is called from where the contact handler resolves a landing.
    /// </para>
    /// </summary>
    public static partial class BallsConstraintsBuilder
    {
        public static readonly float BALL_RADIUS = Constants.HALF;
        public static readonly float BALL_MASS = Constants.ONE;

        /// <summary>
        /// What a <see cref="BallKind.Heavy"/> ball weighs, as a multiple of <see cref="BALL_MASS"/> (#333) —
        /// <b>the one dial of that kind, and it was measured rather than picked</b>.
        /// <para>
        /// A <c>BallSocket</c> between two bodies of very different mass is the classic case that jitters or
        /// explodes, and this lattice was tuned against a uniform mass, so the figure that matters is not "how
        /// dramatic" but "how far from the cliff". The sweep that found it hung two fixtures headlessly in this
        /// very simulation — a bare strand (a 7×7 slab with an eight-deep column under it, the heavy ball at
        /// its tip: the most load a single socket chain ever carries) and a shipped level with its lowest ball
        /// made heavy — and ran each until the cluster slept or 20 s had passed. Two readings say where the
        /// cliff is, and neither is the sag:
        /// </para>
        /// <para>
        /// <b>Stretch</b> — the longest distance between two constrained neighbours, nominally 1 ball diameter.
        /// A real cluster's own figure is <b>1.044</b> (Kiln hanging untouched, every ball at
        /// <see cref="BALL_MASS"/>), so that is the envelope the mass has to stay inside. The strand reads
        /// 1.021 at ×6, <b>1.027 at ×12</b>, 1.031 at ×20, then 1.057 at ×25, 1.069 at ×30, 1.083 at ×35,
        /// 1.154 at ×60 and <b>1.402 at ×100 — a lattice visibly torn open</b>.
        /// </para>
        /// <para>
        /// <b>Whether the cluster can still come to rest.</b> A dense level sleeps at every ratio up to ×100
        /// (Kiln: 8.8 s untouched, 11.1 s at ×12, 13.0 s at ×100) and <b>stops sleeping at ×200</b>, where the
        /// strand's peak speed also leaves the rails entirely (40 u/s against ~2.7 at every ratio below ×35).
        /// </para>
        /// <para>
        /// <b>×12 is therefore a factor of two below where the lattice starts to deform</b> and an order of
        /// magnitude below where it breaks. What it buys is legible: the strand's tip hangs <b>0.46 units</b>
        /// lower than the same strand of ordinary balls (0.786 → 0.322), which is two-thirds of a lattice
        /// level — a branch that visibly droops, from a ball whose neighbours are not being pulled apart.
        /// </para>
        /// <para>
        /// <b>⚠ If a design wants a deeper droop, it hangs more off the ball rather than raising this.</b> The
        /// sag is a property of the load, not of the mass alone: the same ×12 inside a dense cluster (Kiln's
        /// lowest cell, braced on every side) moves it 0.02 units and is invisible, which is the mechanic
        /// behaving correctly rather than a shortfall. Raising the ratio is the one change here that trades
        /// the cluster's own physical honesty for drama.
        /// </para>
        /// <para>
        /// ⚠ <b>The figure is dt-insensitive across the band</b>, which is the second thing #333 asked for: the
        /// same sweep at 1/240, 1/120 and 1/60 s agrees to about 0.01 units at every ratio up to ×30 (×12 reads
        /// 0.324 / 0.322 / 0.313). The game steps a fixed <c>GameplayScreen.PHYSICS_TIMESTEP</c> of 1/120 s out
        /// of an accumulator whatever the display does, so a refresh rate cannot reach this at all — the sweep
        /// is the margin, not the mechanism.
        /// </para>
        /// </summary>
        public const float HEAVY_MASS_RATIO = 12f;

        /// <summary>
        /// How far apart two collidables may still be and have a contact generated between them, so the
        /// solver can start resisting before they actually touch rather than after they overlap.
        /// <para>
        /// A tenth of a unit here — a fifth of a ball's radius — which is the structure's figure and, since
        /// the shot was swept, the shot's as well: <see cref="PhysicsWorld"/> bounds the shot's margin to
        /// this instead of leaving it unbounded, because an unbounded margin is what let a contact be
        /// generated a whole step of travel before the ball arrived.
        /// </para>
        /// </summary>
        public const float SPECULATIVE_MARGIN = 0.1f;

        /// <summary>
        /// Threshold of squared velocity under which the body is allowed to go to sleep.
        /// </summary>
        private static readonly float SLEEP_THRESHOLD = Constants.HUNDREDTH;

        /// <summary>
        /// The spring every socket is built at, ball to ball and ball to glass: stiff and critically damped, so a dense
        /// lattice hangs as one rigid body. A structure may soften its ball-to-ball sockets after the build
        /// (<see cref="LatticeSoftness"/>, #690); the glass's anchors always keep this.
        /// </summary>
        public static readonly SpringSettings SPRING_SETTINGS = new(frequency: 15f, dampingRatio: 1f);

        /// <summary>
        /// Minimum number of touching same-type balls required for the cluster to be released.
        /// </summary>
        public static readonly int MINIMUM_CLUSTER_SIZE = 3;

        /// <summary>
        /// The ball sphere's shape index, one per <see cref="Simulation"/>, held <b>weakly</b> (#585). It used to
        /// be two statics keyed on the last simulation asked about, which kept that simulation reachable after
        /// its world was disposed and would have added a fresh sphere on every alternation the day two worlds
        /// coexisted (a parallel probe, the logic tests' own runner). A <see cref="ConditionalWeakTable{TKey,TValue}"/>
        /// keeps each simulation's index exactly as long as the simulation lives and is safe to read from
        /// several threads at once — each building its <i>own</i> world; one simulation is still driven from one
        /// thread, as Bepu requires.
        /// </summary>
        private static readonly ConditionalWeakTable<Simulation, StrongBox<TypedIndex>> _sphereShapes = new();

        /// <summary>
        /// Shape index of the shared ball sphere (<see cref="BALL_RADIUS"/>) in the given simulation.
        /// The shape is added on first use and reused by every ball afterwards — adding a fresh one
        /// per <see cref="BuildBallsStructure"/> call would leak a shape on every map load.
        /// Each simulation gets its own, remembered for as long as it lives (<see cref="_sphereShapes"/>).
        /// </summary>
        public static TypedIndex GetSphereShapeIndex(Simulation simulation) =>
            _sphereShapes.GetValue(simulation,
                s => new StrongBox<TypedIndex>(s.Shapes.Add(new Sphere(BALL_RADIUS)))).Value;

        /// <param name="worldOffset">
        /// Added to every body's position, and to nothing else. A <see cref="BallsMap"/> lives in its own grid
        /// frame, and a caller may draw that frame somewhere other than the world origin — the game offsets it
        /// in Y so the empty field levels below the layout do not raise the cluster. The bodies then have to be
        /// created where they are <i>drawn</i>, because everything else the simulation touches (the floor, the
        /// ceiling, the muzzle a shot leaves from, the kill plane) is in world coordinates.
        /// <para>
        /// A ball-to-ball anchor survives any translation, because <see cref="ConnectBalls"/> builds it from the
        /// <i>difference</i> of two positions read in the same frame. <b>The ceiling anchor does not</b>: it is
        /// the ball's world X and Z written into the plate's frame, so it has to be read in the world frame.
        /// The build pass below does that by handing <see cref="ConnectBallToCeiling(PhysicsBall, BodyReference, Simulation)"/> the body's position,
        /// and <see cref="AttachBallToStructure"/> by taking this same offset. It used to take the raw centred
        /// grid position instead, on the documented assumption that this offset is vertical — which the Game
        /// had not honoured since <see cref="Prazsky.BS3D.Levels.ClusterHang.FitWorldOffset"/> was given its X and Z: it is
        /// −6.5 to −8.5 across the shipped levels, and a ball landing in a free top-level cell was anchored
        /// that far off its cell and settled about five units from where its neighbours hold it.
        /// </para>
        /// <para>
        /// The other anchors take no offset, and adding it to them is a bug rather than consistency: applying
        /// it twice tears the structure apart on the first timestep.
        /// </para>
        /// </param>
        //By value, not by ref: the simulation is only ever read here (it is a class, so the reference is all
        //that is needed), and the ref it used to take was what stopped a caller passing a property — which
        //PhysicsWorld's Simulation is, since #76.
        public static PhysicsBall[,,] BuildBallsStructure(StaticBall[,,] staticBalls, Simulation simulation, BodyReference ceilingReference, Vector3 worldOffset = default)
        {
            if (staticBalls == null) throw new NullReferenceException(nameof(staticBalls));
            if (simulation == null) throw new NullReferenceException(nameof(simulation));
            if (staticBalls.Rank != 3) throw new ArgumentOutOfRangeException(nameof(staticBalls.Rank));

            XZLevel size = XZLevel.FromArray(staticBalls);

            //Same [x, z, level] dimensions as the static balls array
            PhysicsBall[,,] physicsBalls = new PhysicsBall[size.X, size.Z, size.Level];

            #region Create physical representation for each ball (without connecting them)

            //Two inertias and not one per ball: the shape is the same sphere either way, only the mass differs
            //(#333), and ComputeInertia is arithmetic nobody needs to repeat some nine hundred times.
            Sphere ballShape = new(BALL_RADIUS);
            BodyInertia bodyInertia = ballShape.ComputeInertia(BALL_MASS);
            BodyInertia heavyInertia = ballShape.ComputeInertia(BALL_MASS * HEAVY_MASS_RATIO);

            CollidableDescription collidableDescription = new(GetSphereShapeIndex(simulation), SPECULATIVE_MARGIN);
            BodyActivityDescription bodyActivityDescription = new(SLEEP_THRESHOLD);

            for (byte level = 0; level < size.Level; level++)
            {
                for (byte x = 0; x < size.X; x++)
                {
                    for (int z = 0; z < size.Z; z++)
                    {
                        if (staticBalls[x, z, level] != null) //Is there even a ball here?
                        {
                            //⚠ THE ONE PLACE A HEAVY BALL IS HEAVY (#333). The kind travels on the StaticBall
                            //and nothing else in the simulation reads it: the mass IS the mechanic, so it is
                            //applied where a body is made and never asked about again. The shot's own body is
                            //built in PhysicsWorld against BALL_MASS and stays there — a heavy ball is placed
                            //by a level and is never loaded into the gun (specials never are), so there is no
                            //second door for this to be missed at.
                            BodyDescription bodyDescription = BodyDescription.CreateDynamic(
                                staticBalls[x, z, level].GetPosition() + worldOffset,
                                staticBalls[x, z, level].Kind == BallKind.Heavy ? heavyInertia : bodyInertia,
                                collidableDescription,
                                bodyActivityDescription);

                            BodyHandle bodyHandle = simulation.Bodies.Add(in bodyDescription);

                            BodyReference bodyReference = new(bodyHandle, simulation.Bodies);

                            PhysicsBall ball = new()
                            {
                                BallReference = bodyReference,
                                Type = staticBalls[x, z, level].Type,
                                Kind = staticBalls[x, z, level].Kind,
                                ArrayPosition = new(x, z, level)
                            };

                            physicsBalls[x, z, level] = ball;
                        }
                    }
                }
            }

            #endregion Create physical representation for each ball (without connecting them)

            for (byte level = 0; level < size.Level; level++)
            {
                for (byte x = 0; x < size.X; x++)
                {
                    for (int z = 0; z < size.Z; z++)
                    {
                        if (staticBalls[x, z, level] == null) continue; //Is there a ball?

                        PhysicsBall currentPhysicsBall = physicsBalls[x, z, level];

                        //Same level: connect only towards +X and +Z, so every pair is connected exactly once
                        if (x + 1 < size.X && physicsBalls[x + 1, z, level] != null)
                            ConnectOnSameLevel(currentPhysicsBall, physicsBalls[x + 1, z, level], simulation);
                        if (z + 1 < size.Z && physicsBalls[x, z + 1, level] != null)
                            ConnectOnSameLevel(currentPhysicsBall, physicsBalls[x, z + 1, level], simulation);

                        //Cross-level connections are created only from even (unshifted) levels: adjacent levels always
                        //differ in parity, so every cross-level pair has exactly one even endpoint and is connected exactly once
                        if ((level % 2) == 0)
                            ConnectToNeighborsOnOtherLevels(currentPhysicsBall, physicsBalls, simulation, size);

                        //Highest level - also attach to ceiling
                        if (level == size.Level - 1)
                            Store(ref currentPhysicsBall.HandlesTop, ConnectBallToCeiling(currentPhysicsBall, ceilingReference, simulation),
                                currentPhysicsBall, nameof(PhysicsBall.HandlesTop));
                    }
                }
            }

            return physicsBalls;
        }

        //The System.Numerics wrapper around BallsMap.CountOccupiedNeighbors that used to stand here is gone with
        //#76. It was the two executables' entry point into the occlusion count, and once BallRenderSet took that
        //walk over it had no callers left — but the reason to delete it rather than leave it sitting is sharper
        //than tidiness: it handed back the occluder direction as the raw SUM of unit vectors, and handing that to
        //the shader undivided is the mistake that cost the cluster its whole look once already. There is now no
        //public path to an undivided sum anywhere: BallRenderSet.OcclusionTarget is the only thing that builds
        //that vector, and it divides.

        /// <summary>
        /// Checks whether the freshly attached ball completed a cluster of at least <see cref="MINIMUM_CLUSTER_SIZE"/>
        /// touching balls of the same <see cref="BallType"/> and if so, releases the whole cluster: removes all constraints
        /// of its balls (so they fall freely) and removes the balls from both the logical map and <paramref name="physicsBalls"/>.
        /// Balls that lose their connection to the ceiling by that are then released the same way, so everything that
        /// falls, falls as individual unconstrained balls.
        /// </summary>
        /// <param name="releasedInto">Released balls are added here so the caller can keep drawing (and later dispose of) them.</param>
        /// <param name="thawedInto">Filled with the cells whose ice this release broke (#329), cleared first;
        /// left alone entirely when null, which is every caller that does not care. See the remarks on why the
        /// thaw is <b>in here</b> rather than repeated by each caller the way the glass and the bombs are.</param>
        /// <returns>
        /// The kinds of released ball, kept apart rather than summed (see <see cref="BallsReleased"/>): a
        /// scorer has to be able to tell the group the player aimed at from everything that fell because they
        /// cut its support. Zero of all of them when the cluster is below the minimum size.
        /// <para>
        /// <b>A match can now report <c>Destroyed</c> too</b> (#396), which it never could before: a bomb the
        /// release orphans goes off where it hangs, and a blast that reaches cluster still standing takes it
        /// out. Zero on every release that orphans no bomb, which is every release on all but three of the
        /// shipped levels.
        /// </para>
        /// </returns>
        /// <remarks>
        /// <b>THE THAW OF #329 LIVES HERE, and that is the one design decision in this method worth arguing.</b>
        /// A frozen ball's ice breaks when the player clears a group beside it — and this is the only place in
        /// the whole game where a group is cleared, so it is the only place the rule can be stated once. Every
        /// earlier special was collected and fired by the <i>caller</i> (the contact handler collects the armed
        /// bombs, the zaps and the acids and sets them off around this call), and the cost of that shape is on
        /// the record: <c>Tools/LevelGen/SagProbe</c> had to learn the glass colouring, then the bombs, then
        /// the zaps, then the acids, one by one, and the Mirage's five glass levels were measured wrong for a
        /// release because it had not yet learned the first of them. A rule keyed to <i>the release itself</i>
        /// has no such seam: the probe, the Testbed and the Game all thaw by calling this, and none of them had
        /// a line added.
        /// <para>
        /// It runs <b>before</b> the disconnection pass, and the order does not change any count — a kind never
        /// affects what hangs from what, so the walk below sees the same field either way. It is stated in this
        /// order because it is the honest one: the ice broke because of the match, and what falls afterwards
        /// falls because of the match too. A frozen ball that thaws and is then orphaned by the same release is
        /// reported in both, which is exactly what happened to it.
        /// </para>
        /// <para>
        /// <b>Only the matched group thaws — never the orphans</b> (#329's second ruling). A region that falls
        /// because it lost its support passes plenty of ice on the way down; if that broke ice, a thaw would be
        /// something the physics did rather than something the player aimed at, and the whole point of this
        /// kind is that it is a plan.
        /// </para>
        /// </remarks>
        public static BallsReleased ReleaseSameTypeCluster(PhysicsBall attachedBall, PhysicsBall[,,] physicsBalls,
            BallsMap map, Simulation simulation, List<PhysicsBall> releasedInto, List<XZLevel> thawedInto = null,
            List<Detonation> detonationsInto = null)
        {
            //Emptied HERE and not inside the thaw, because the early return below is the common case and a
            //caller reading a stale list would report the ice the shot BEFORE this one broke. It is the same
            //trap the armed-bomb lists avoid by clearing at the top of their own collect.
            thawedInto?.Clear();

            List<XZLevel> cluster = map.GetConnectedSameTypeCells(attachedBall.ArrayPosition);
            if (cluster.Count < MINIMUM_CLUSTER_SIZE) return default;

            XZLevel size = map.GetStaticBallsArraySize();
            _handleScratch.Clear();

            foreach (XZLevel cell in cluster)
                ReleaseBall(cell, physicsBalls, map, simulation, size, _handleScratch, releasedInto);

            ThawFrozen(cluster, physicsBalls, map, thawedInto);

            //Balls no longer connected to the ceiling would fall as chains still constrained to each other;
            //releasing them explicitly cuts those constraints so they fall as individual balls. Since #396 the
            //walk also sets off any BOMB it finds hanging on nothing, which is why this is one shared method
            //rather than the four copies of the same foreach it used to be — see ResolveDisconnected.
            BallsReleased fell = ResolveDisconnected(null, physicsBalls, map, simulation, size, _handleScratch,
                releasedInto, detonationsInto);

            return new BallsReleased(cluster.Count, fell.Orphaned, fell.Destroyed);
        }

        //More of the same idea (#513), for the same reason _thawScratch is one: a match's release, a
        //blast, a zap and a shaft all used to allocate their own working lists fresh, on the one call sequence
        //in this class that has otherwise gone out of its way to be allocation-free per event. Not per frame —
        //ReleaseBall.CollectConstraintHandles runs on a landing that actually completed something, a handful
        //of times a level — so this is a consistency fix, not a measured hot-path one; see #513 for why it is
        //still worth doing. Cleared at the top of every method that uses one, exactly where the old `new()`
        //sat, so nothing here depends on a callee's own clearing as an implicit contract. Per thread, like
        //_thawScratch, and created on a thread's first use: a [ThreadStatic] initialiser runs on one thread only.
        //The handle list is shared by every removal; the zap's and the shaft's lists are in their parts.
        private static List<ConstraintHandle> _handleScratch => t_handleScratch ??= new();

        [ThreadStatic] private static List<ConstraintHandle> t_handleScratch;

        /// <summary>
        /// <b>The one pass that answers "what is hanging on nothing now?" — and, since #396, sets off any bomb
        /// the answer contains.</b> Every removal in this game ends here: a match
        /// (<see cref="ReleaseSameTypeCluster"/>), a blast (<see cref="DetonateBombs"/>), a zap
        /// (<see cref="ZapColour"/>) and a shaft (<see cref="DissolveAcids"/>) all choose a set of cells their
        /// own way, take them, and then hand the field over to this.
        /// <para>
        /// <b>It is one method because the rule has to be stated once</b>, and that is #329's lesson taken at
        /// face value rather than admired: the four callers used to carry a verbatim copy of
        /// <c>foreach (cell in GetCellsDisconnectedFromCeiling()) ReleaseBall(cell)</c>, so a rule about what a
        /// disconnected cell does would have had to be written four times — and a fifth time in
        /// <c>Tools/LevelGen/SagProbe</c>, which plays the landing itself. The thaw avoided exactly that seam by
        /// living inside the release; this does the same for the walk. <b>No caller was given a line.</b>
        /// </para>
        /// <para>
        /// <b>A BOMB IS NOT RELEASED, IT IS FIRED</b> (#396). "It is separated, so it goes off" is the rule the
        /// bomb always meant — a shot landing beside it and another bomb's radius were merely the two cases
        /// that happened to be implemented, and both are geometric. Losing the last path to the glass is the
        /// third, and it is the structural one: cut the right support and a bomb the player never aimed at
        /// still goes off. This <b>reverses</b> a rule that was stated twice in comments (the contact handler's
        /// and the sag probe's "a bomb the release orphans has already fallen and must not go off in mid-air"),
        /// so both of those were rewritten in the same change rather than left standing as a wrong "why".
        /// </para>
        /// <para>
        /// <b>Why the walk runs INSIDE the loop rather than once at the end.</b> An orphan-triggered blast can
        /// cut a support of its own, which orphans a bomb that was standing perfectly well a moment ago — so
        /// the question has to be asked again after every round of blasts. The loop ends on the first walk that
        /// finds no bomb, and what that walk found is then released as ordinary orphans.
        /// </para>
        /// <para>
        /// <b>It terminates, and the argument is the map's:</b> <paramref name="armed"/> apart, a bomb only ever
        /// enters <c>pending</c> through <c>queued</c>, which never forgets — so there can be at most one round
        /// per bomb in the field, plus the final one that finds none. The map only shrinks (a popped bomb
        /// destroys itself, being at distance zero from its own centre), so a cell can never be taken twice.
        /// </para>
        /// <para>
        /// <b>⚠ AN ORPHAN-TRIGGERED BLAST CAN ONLY EVER ADD TO WHAT A SHOT IS WORTH</b>, and that invariant is
        /// what <paramref name="armed"/>-less calls are counted against: a ball the walk had ALREADY found
        /// hanging on nothing left because its support was cut, and the blast only chose which way it flew, so
        /// it stays <see cref="BallsReleased.Orphaned"/> — at the orphan's double rate — even though a blast is
        /// what physically took it. Only what the blast takes from cluster that was still STANDING is
        /// <see cref="BallsReleased.Destroyed"/>. Counting the whole radius as destroyed would have paid a
        /// player <i>less</i> for the better-looking outcome (#326 set Destroyed at the matched rate and
        /// Orphaned at double), which is the one result this rule must not produce. The bomb itself is in that
        /// falling set too, so it is still worth exactly what it was worth before #396.
        /// </para>
        /// <para>
        /// <b>Nothing about the existing paths moved.</b> On the first round of a
        /// <see cref="DetonateBombs"/> call the falling set is empty — the walk has not run yet — so every
        /// victim of a landing-armed blast counts as destroyed exactly as it did before, and a removal that
        /// orphans no bomb at all runs one walk and one release, which is what all four callers used to do
        /// inline.
        /// </para>
        /// </summary>
        /// <param name="armed">Bombs to set off before the first walk — the cells beside a landing, for
        /// <see cref="DetonateBombs"/>. <b>Null for every other caller</b>, which is the whole difference
        /// between "a blast, then its consequences" and "just the consequences".</param>
        /// <param name="detonationsInto">Every bomb that actually went off is added here, in the order it fired.
        /// See the same parameter on <see cref="DetonateBombs"/> for what a record carries, why the count cannot
        /// be read off <see cref="BallsReleased"/> and why this list is <b>not</b> cleared here.</param>
        /// <returns>No matches (this pass completes no group), what the blasts destroyed and what fell.</returns>
        private static BallsReleased ResolveDisconnected(
            IReadOnlyList<XZLevel> armed,
            PhysicsBall[,,] physicsBalls,
            BallsMap map,
            Simulation simulation,
            XZLevel size,
            List<ConstraintHandle> handleBuffer,
            List<PhysicsBall> releasedInto,
            List<Detonation> detonationsInto)
        {
            StaticBall[,,] cells = map.GetStaticBallsArray();

            //The worklist and the set that keeps a bomb from being queued twice — two bombs whose radii cover
            //each other would otherwise put each other back on it for as long as the loop ran, and since #396
            //the walk is a second way onto it, so the set is also what stops a bomb already queued by a radius
            //from being queued again the moment it is found disconnected. Beside the worklist, how many blasts
            //it took to reach each entry (Detonation.Link, #389).
            List<XZLevel> pending = new();
            List<int> links = new();
            HashSet<int> queued = new();

            //Every point that went off, in world space: what the orphans are thrown away from once the chain has
            //run out (BLAST_ORPHAN_MIN_SPEED).
            List<Vector3> blasts = new();

            //The deepest link fired so far, or -1 before anything has gone off. A bomb the WALK fires was cut
            //loose by what went before it, so it comes one link after all of that (and at link 0 when nothing
            //has gone off yet — a match, a zap or a shaft that orphaned it is the landing's own event, exactly
            //as a bomb armed beside the landing is). This is what staggers it in the Game's chain playback.
            int deepestLink = -1;

            int Key(XZLevel cell) => (cell.Level * size.X + cell.X) * size.Z + cell.Z;

            bool IsBomb(XZLevel cell) =>
                cells[cell.X, cell.Z, cell.Level] != null
                && cells[cell.X, cell.Z, cell.Level].Kind == BallKind.Bomb;

            if (armed != null)
                foreach (XZLevel cell in armed)
                {
                    if (!IsBomb(cell) || !queued.Add(Key(cell))) continue;

                    pending.Add(cell);
                    links.Add(0);
                }

            //How far to look, in indices. Sideways the cell pitch is one, so the radius IS the reach; upwards
            //the levels sit 1/sqrt(2) apart, so the same distance spans sqrt(2) times as many of them.
            int reach = (int)MathF.Ceiling(BLAST_RADIUS);
            int reachLevels = (int)MathF.Ceiling(BLAST_RADIUS * Constants.SQRT_TWO);

            List<XZLevel> victims = new();

            //What the last walk found hanging on nothing — the cells a blast may take but must not CHARGE for,
            //see the remarks. Empty on the first round, so a landing-armed blast counts exactly as it did
            //before #396.
            HashSet<int> falling = new();

            int destroyed = 0;
            int orphaned = 0;

            //Kept outside the loop: `pending` grows in both halves of a round, and a bomb already fired must
            //not be popped a second time when the next walk adds to the list behind it.
            int next = 0;

            while (true)
            {
                for (; next < pending.Count; next++)
                {
                    XZLevel bomb = pending[next];

                    //Already gone: an earlier blast in this same chain reached it as a victim before it was
                    //popped. Not possible today, since a chained bomb is skipped as a victim - but the guard is
                    //what lets that rule change without this loop becoming a use-after-free.
                    if (!IsBomb(bomb)) continue;

                    //TWO CENTRES, ONE PER FRAME, and #389 was the two being mixed. The radius is a rule about the
                    //lattice, so it is measured between grid positions and cannot move with the cluster's swing;
                    //the throw is a velocity handed to bodies, so it is measured from the bomb's own body. See
                    //BLAST_SPEED.
                    Vector3 centre = BallsMap.GetRealPosition((byte)bomb.X, (byte)bomb.Z, (byte)bomb.Level).ToNumerics();

                    //The map and the physics array move together (#323), so a bomb still standing in the map has
                    //a body. Skipped rather than thrown from a guess if that ever stops being true: a blast
                    //centred on the wrong frame is precisely the fault this line exists to end.
                    PhysicsBall bombBall = physicsBalls[bomb.X, bomb.Z, bomb.Level];
                    if (bombBall == null) continue;

                    Vector3 blast = bombBall.BallReference.Pose.Position;
                    int link = links[next];

                    victims.Clear();

                    for (int level = bomb.Level - reachLevels; level <= bomb.Level + reachLevels; level++)
                    {
                        if (level < 0 || level >= size.Level) continue;

                        for (int x = bomb.X - reach; x <= bomb.X + reach; x++)
                        {
                            if (x < 0 || x >= size.X) continue;

                            for (int z = bomb.Z - reach; z <= bomb.Z + reach; z++)
                            {
                                if (z < 0 || z >= size.Z) continue;
                                if (cells[x, z, level] == null) continue;

                                XZLevel cell = new(x, z, level);

                                Vector3 at = BallsMap.GetRealPosition((byte)x, (byte)z, (byte)level).ToNumerics();
                                if (Vector3.DistanceSquared(at, centre) > BLAST_RADIUS * BLAST_RADIUS) continue;

                                //A bomb inside the blast is a CHAIN and not a victim: queued so it gets to go
                                //off itself, and left standing until it does. It destroys itself when it is
                                //popped, being at distance zero from its own centre.
                                if (cells[x, z, level].Kind == BallKind.Bomb && Key(cell) != Key(bomb))
                                {
                                    if (queued.Add(Key(cell)))
                                    {
                                        pending.Add(cell);
                                        links.Add(link + 1);
                                    }

                                    continue;
                                }

                                victims.Add(cell);
                            }
                        }
                    }

                    foreach (XZLevel cell in victims)
                    {
                        PhysicsBall ball = physicsBalls[cell.X, cell.Z, cell.Level];

                        //Which number it goes on is decided BEFORE the release, because ReleaseBall empties the
                        //cell and the key would then name nothing.
                        bool wasFalling = falling.Contains(Key(cell));

                        ReleaseBall(cell, physicsBalls, map, simulation, size, handleBuffer, releasedInto);

                        if (wasFalling) orphaned++;
                        else destroyed++;

                        if (ball != null) Throw(ball, blast);
                    }

                    //Recorded where it is decided that the bomb WENT OFF, past both guards above (#396's rule) —
                    //a cell queued by one round and eaten by the next one's blast before it was popped never
                    //fired, and a record of it would be a fireball over a hole. ⚠ This is also the line that
                    //gives a bomb the WALK fired its flash and its report (#389 meeting #396): without it an
                    //orphaned bomb would throw its victims in silence.
                    blasts.Add(blast);
                    deepestLink = Math.Max(deepestLink, link);
                    detonationsInto?.Add(new Detonation(blast.ToXna(), link, victims.Count));
                }

                //And the half every removal in this game shares: what was only held up by what just went takes
                //the same path down — unless it is a bomb, which goes off where it hangs instead.
                List<XZLevel> disconnected = map.GetCellsDisconnectedFromCeiling();

                falling.Clear();
                bool firedByTheWalk = false;

                foreach (XZLevel cell in disconnected)
                {
                    falling.Add(Key(cell));

                    if (IsBomb(cell) && queued.Add(Key(cell)))
                    {
                        pending.Add(cell);
                        links.Add(deepestLink + 1);
                        firedByTheWalk = true;
                    }
                }

                //Round again: the bombs this walk found go off over a field that still holds everything else it
                //found, so a blast in the middle of a falling region throws that region apart instead of
                //watching it drop. Then the walk asks once more, over whatever the blasts left.
                if (firedByTheWalk) continue;

                //What is left falls as ordinary orphans — thrown on its way from the nearest blast when anything
                //went off in this pass (#389), rather than dropped as a slab around a thrown ring.
                foreach (XZLevel cell in disconnected)
                {
                    PhysicsBall ball = physicsBalls[cell.X, cell.Z, cell.Level];

                    ReleaseBall(cell, physicsBalls, map, simulation, size, handleBuffer, releasedInto);
                    orphaned++;

                    if (ball != null && blasts.Count > 0) ThrowOrphan(ball, blasts);
                }

                return new BallsReleased(0, orphaned, destroyed);
            }
        }

        /// <summary>
        /// Releases every ball of the structure at once (the End debug action): all constraints are removed
        /// and the balls move out of the map and <paramref name="physicsBalls"/> into <paramref name="releasedInto"/>,
        /// so the caller keeps drawing them and its fallen-ball cleanup can cull them once they come to rest.
        /// (Merely removing the constraints while leaving the balls in <paramref name="physicsBalls"/> kept the
        /// pile on the ground alive forever, generating contact constraints.)
        /// </summary>
        /// <returns>Number of released balls.</returns>
        public static int ReleaseAllBalls(PhysicsBall[,,] physicsBalls, BallsMap map, Simulation simulation, List<PhysicsBall> releasedInto)
        {
            XZLevel size = map.GetStaticBallsArraySize();
            List<ConstraintHandle> handleBuffer = new();
            int released = 0;

            for (byte level = 0; level < size.Level; level++)
                for (byte x = 0; x < size.X; x++)
                    for (byte z = 0; z < size.Z; z++)
                    {
                        if (physicsBalls[x, z, level] == null) continue;

                        ReleaseBall(new XZLevel(x, z, level), physicsBalls, map, simulation, size, handleBuffer, releasedInto);
                        released++;
                    }

            return released;
        }

        /// <summary>
        /// Releases a single ball from the structure: removes all its constraints, clears their handles from the
        /// neighboring balls' slots (a stale value could alias a different constraint once the solver reuses the index),
        /// wakes the body up so it starts falling and removes the ball from the logical map and <paramref name="physicsBalls"/>.
        /// </summary>
        private static void ReleaseBall(
            XZLevel cell,
            PhysicsBall[,,] physicsBalls,
            BallsMap map,
            Simulation simulation,
            XZLevel size,
            List<ConstraintHandle> handleBuffer,
            List<PhysicsBall> releasedInto)
        {
            PhysicsBall ball = physicsBalls[cell.X, cell.Z, cell.Level];
            if (ball == null) return;

            handleBuffer.Clear();
            ball.CollectConstraintHandles(handleBuffer);
            ball.RemoveAllConstraints(simulation);

            foreach (XZLevel neighborCell in BallsMap.GetNeighboringCells(cell, size))
            {
                PhysicsBall neighbor = physicsBalls[neighborCell.X, neighborCell.Z, neighborCell.Level];
                if (neighbor == null) continue;

                foreach (ConstraintHandle handle in handleBuffer) neighbor.ClearStoredHandle(handle);
            }

            simulation.Awakener.AwakenBody(ball.BallReference.Handle); //Make sure the released ball starts falling even if it was asleep

            //And back to the ordinary threshold: a cluster kept awake for a wind (PhysicsWorld.KeepClusterAwake) has every
            //ball at a negative one, which would let a released ball that props against the drain's rim stay in the
            //active set, stepped and pushed by the wind, for as long as the level lasts instead of coming to rest.
            simulation.Bodies.GetBodyReference(ball.BallReference.Handle).Activity.SleepThreshold = SLEEP_THRESHOLD;

            physicsBalls[cell.X, cell.Z, cell.Level] = null;
            map.RemoveBallAt((byte)cell.X, (byte)cell.Z, (byte)cell.Level);

            releasedInto?.Add(ball);
        }

        /// <summary>
        /// Attaches a freshly placed ball to everything it should be connected to: the ceiling (when on the top level),
        /// neighbors on the same level and neighbors on the levels directly above and below.
        /// The ball must already have its <see cref="PhysicsBall.ArrayPosition"/> set, be present in the static map and in <paramref name="physicsBalls"/>.
        /// </summary>
        /// <param name="worldOffset">The offset the structure was built with (<see cref="BuildBallsStructure"/>).
        /// Only the ceiling anchor reads it, and it has to: see that method's own parameter.</param>
        /// <returns>For a cell on the top level, how far open its glass socket stands as it is made
        /// (<see cref="CeilingSocketGap"/>, #1352); null for any other cell, which has no glass socket.</returns>
        public static float? AttachBallToStructure(PhysicsBall physicsBall, PhysicsBall[,,] physicsBalls, BallsMap map, Simulation simulation, BodyReference ceilingReference, Vector3 worldOffset)
        {
            XZLevel size = map.GetStaticBallsArraySize();
            float? glassGap = null;

            //The cell's IDEAL place in the world, not the body's live one: the cluster may be swinging, and
            //an anchor taken off a swung pose would hold the new ball to that swing for the rest of the level
            if (physicsBall.ArrayPosition.Level == size.Level - 1)
            {
                Vector3 ideal = map.GetRealCenteredPosition(physicsBall.ArrayPosition).ToNumerics() + worldOffset;
                Store(ref physicsBall.HandlesTop, ConnectBallToCeiling(physicsBall, ceilingReference, simulation, ideal),
                    physicsBall, nameof(PhysicsBall.HandlesTop));

                glassGap = CeilingSocketGap(physicsBall.BallReference.Pose.Position, ceilingReference.Pose.Position, ideal);
            }

            ConnectToNeighborsOnSameLevel(physicsBall, physicsBalls, simulation, size, map);
            ConnectToNeighborsOnOtherLevels(physicsBall, physicsBalls, simulation, size, map);

            return glassGap;
        }

        /// <summary>
        /// Connects a ball to the occupied neighboring cells on its own level in all four directions.
        /// Meant for a freshly attached ball, which has no same-level constraints yet, so every neighbor needs a new constraint.
        /// (The build-time pass instead connects only towards +X/+Z from each ball so pairs are not visited twice.)
        /// </summary>
        public static void ConnectToNeighborsOnSameLevel(PhysicsBall physicsBall, PhysicsBall[,,] physicsBalls, Simulation simulation, XZLevel size, BallsMap map = null)
        {
            XZLevel position = physicsBall.ArrayPosition;

            if (position.X - 1 >= 0 && physicsBalls[position.X - 1, position.Z, position.Level] != null)
                ConnectOnSameLevel(physicsBall, physicsBalls[position.X - 1, position.Z, position.Level], simulation, map);

            if (position.X + 1 < size.X && physicsBalls[position.X + 1, position.Z, position.Level] != null)
                ConnectOnSameLevel(physicsBall, physicsBalls[position.X + 1, position.Z, position.Level], simulation, map);

            if (position.Z - 1 >= 0 && physicsBalls[position.X, position.Z - 1, position.Level] != null)
                ConnectOnSameLevel(physicsBall, physicsBalls[position.X, position.Z - 1, position.Level], simulation, map);

            if (position.Z + 1 < size.Z && physicsBalls[position.X, position.Z + 1, position.Level] != null)
                ConnectOnSameLevel(physicsBall, physicsBalls[position.X, position.Z + 1, position.Level], simulation, map);
        }

        /// <summary>
        /// Creates a constraint between two balls on the same level and stores its handle on both of them.
        /// </summary>
        private static void ConnectOnSameLevel(PhysicsBall ballA, PhysicsBall ballB, Simulation simulation, BallsMap map = null)
        {
            ConstraintHandle handle = ConnectBalls(ballA, ballB, simulation, map);

            Store(ref ballA.HandlesMiddle, handle, ballA, nameof(PhysicsBall.HandlesMiddle));
            Store(ref ballB.HandlesMiddle, handle, ballB, nameof(PhysicsBall.HandlesMiddle));
        }

        /// <summary>
        /// Stores a new constraint's handle in one of a ball's slot groups, and <b>throws when the group is
        /// full</b> (#585). By construction it never is — a ball has at most four lattice neighbours in each
        /// group, and only the top level, which has nothing above it, adds the ceiling to its top group — so a
        /// full group means the bookkeeping itself is wrong: a pair connected twice, or a handle a release left
        /// behind. The result of <see cref="ConstraintHandles.TryStore"/> used to be dropped at every call
        /// site, and what a dropped store leaves is a constraint no release can remove (a ball that never
        /// falls) — and, once the solver reuses the handle, a stale slot through which
        /// <see cref="PhysicsBall.RemoveAllConstraints"/> quietly removes an unrelated constraint. Failing here
        /// is failing at the fault instead of shots later. <see cref="ClusterInvariants"/> checks the rest of
        /// the bookkeeping.
        /// </summary>
        private static void Store(ref ConstraintHandles slots, ConstraintHandle handle, PhysicsBall ball, string group)
        {
            if (slots.TryStore(handle)) return;

            XZLevel at = ball.ArrayPosition;
            throw new InvalidOperationException(
                $"Constraint {handle.Value} found no free slot in {group} of the ball at ({at.X}, {at.Z}, {at.Level}): " +
                "all four are taken, which the lattice cannot cause - a pair was connected twice or a released " +
                "ball's handle was never cleared.");
        }

        /// <summary>
        /// Connects a ball to the occupied neighboring cells on the levels directly above and below.
        /// Takes level parity into account: odd levels are shifted by +0.5 in X and Z, so their neighbors on adjacent
        /// levels sit towards +X/+Z indices, while even levels neighbor towards -X/-Z.
        /// Used both by the build-time pass (from even levels only, so every cross-level pair is visited exactly once)
        /// and when attaching a freshly shot ball (which has no constraints yet).
        /// </summary>
        public static void ConnectToNeighborsOnOtherLevels(PhysicsBall physicsBall, PhysicsBall[,,] physicsBalls, Simulation simulation, XZLevel size, BallsMap map = null)
        {
            XZLevel position = physicsBall.ArrayPosition;
            int diagonalShift = (position.Level % 2) > 0 ? 0 : -1;

            for (int levelOffset = -1; levelOffset <= 1; levelOffset += 2)
            {
                int level = position.Level + levelOffset;
                if (level < 0 || level >= size.Level) continue;

                for (int dX = 0; dX <= 1; dX++)
                {
                    for (int dZ = 0; dZ <= 1; dZ++)
                    {
                        int x = position.X + dX + diagonalShift;
                        int z = position.Z + dZ + diagonalShift;

                        if (x < 0 || z < 0 || x >= size.X || z >= size.Z) continue;

                        PhysicsBall neighbor = physicsBalls[x, z, level];
                        if (neighbor == null) continue;

                        ConstraintHandle handle = ConnectBalls(physicsBall, neighbor, simulation, map);

                        //Constraints to balls below are stored in HandlesBottom, to balls above in HandlesTop, on both sides
                        if (levelOffset < 0)
                        {
                            Store(ref physicsBall.HandlesBottom, handle, physicsBall, nameof(PhysicsBall.HandlesBottom));
                            Store(ref neighbor.HandlesTop, handle, neighbor, nameof(PhysicsBall.HandlesTop));
                        }
                        else
                        {
                            Store(ref physicsBall.HandlesTop, handle, physicsBall, nameof(PhysicsBall.HandlesTop));
                            Store(ref neighbor.HandlesBottom, handle, neighbor, nameof(PhysicsBall.HandlesBottom));
                        }
                    }
                }
            }
        }

        private static ConstraintHandle ConnectBalls(
            PhysicsBall physicsBallA,
            PhysicsBall physicsBallB,
            Simulation simulation,
            BallsMap map)
        {
            Vector3 ballAPosition = map == null ? physicsBallA.BallReference.Pose.Position : map.GetRealCenteredPosition(physicsBallA.ArrayPosition).ToNumerics();
            Vector3 ballBPosition = map == null ? physicsBallB.BallReference.Pose.Position : map.GetRealCenteredPosition(physicsBallB.ArrayPosition).ToNumerics();

            //The constraint anchor sits halfway between the (ideal) positions of both balls
            Vector3 anchor = (ballAPosition + ballBPosition) / 2;

            BallSocket ballSocket = new()
            {
                LocalOffsetA = WorldToLocalOffset(physicsBallA.BallReference.Pose.Orientation, anchor - ballAPosition),
                LocalOffsetB = WorldToLocalOffset(physicsBallB.BallReference.Pose.Orientation, anchor - ballBPosition),
                SpringSettings = SPRING_SETTINGS
            };

            return simulation.Solver.Add(physicsBallA.BallReference.Handle, physicsBallB.BallReference.Handle, ballSocket);
        }

        private static ConstraintHandle ConnectBallToCeiling(PhysicsBall physicsBall, BodyReference ceilingReference, Simulation simulation)
        {
            return ConnectBallToCeiling(physicsBall, ceilingReference, simulation, physicsBall.BallReference.Pose.Position);
        }

        /// <summary>
        /// World Y a ball held by <see cref="ConnectBallToCeiling(PhysicsBall, BodyReference, Simulation, Vector3)"/> comes to rest at, given the plate's centre Y.
        /// The anchor pair below is what decides it: the ball's own top (local <c>+BALL_RADIUS</c>) is tied to a
        /// point <c>BALL_RADIUS</c> under the plate's <i>centre</i> — under its centre and not its underside, so
        /// the plate's thickness has no say — which leaves the ball's centre a whole diameter below that centre.
        /// <para>
        /// Exposed because it is the only way to know where the top level of a hanging cluster actually is without
        /// asking a body. A caller that walks the plate down over a level (the Game's descending ceiling) needs it
        /// to place anything at a top-level cell: the lattice does not move with the glass, and the structure does.
        /// </para>
        /// </summary>
        public static float CeilingRestY(float ceilingCentreY) => ceilingCentreY - 2f * BALL_RADIUS;

        /// <summary>
        /// How far open the glass socket <see cref="AttachBallToStructure"/> makes for a top-level cell stands at the moment it
        /// is made, for a ball put at <paramref name="ballPosition"/> (#1352): the distance between its two anchors, the
        /// ball's north pole and the point <see cref="BALL_RADIUS"/> under the plate's centre over the cell's lattice
        /// <paramref name="cellIdeal"/> X and Z. Zero for a ball put exactly at its glass rest point.
        /// <para>
        /// It is not zero in general. A landing is put where the cluster hangs round the ball it struck
        /// (<c>ShotPlacement.CellWorldPosition</c>), so a struck ball that sags or is swung aside hands the new ball a glass
        /// socket already stretched by that much, and the solver then hauls the ball, and the group it has just joined, up to
        /// the glass. The landing's own sockets to its neighbours start near their length; this one is the odd one out, which is
        /// why the solve offers no top-level cell it would start more than <c>ShotPlacement.MAX_GLASS_HAUL</c> open
        /// (<c>ShotPlacement.RefusesTopLevel</c>, which asks this very measure).
        /// </para>
        /// </summary>
        /// <param name="ballPosition">Where the landed ball's body is put, world frame.</param>
        /// <param name="ceilingPosition">The plate's centre now, world frame (it descends with the glass's steps).</param>
        /// <param name="cellIdeal">The cell's lattice place in the world, the anchor's X and Z (as the attach is handed it).</param>
        public static float CeilingSocketGap(Vector3 ballPosition, Vector3 ceilingPosition, Vector3 cellIdeal)
        {
            Vector3 north = ballPosition + new Vector3(0f, BALL_RADIUS, 0f);
            Vector3 anchor = ceilingPosition + new Vector3(cellIdeal.X, -BALL_RADIUS, cellIdeal.Z);

            return (north - anchor).Length();
        }

        public static ConstraintHandle ConnectBallToCeiling(PhysicsBall physicsBall, BodyReference ceilingReference, Simulation simulation, Vector3 ceilingPosition)
        {
            Vector3 offsetBall = WorldToLocalOffset(physicsBall.BallReference.Pose.Orientation, new Vector3(0f, BALL_RADIUS, 0f));
            Vector3 offsetCeiling = WorldToLocalOffset(ceilingReference.Pose.Orientation, new Vector3(ceilingPosition.X, -BALL_RADIUS, ceilingPosition.Z));

            BallSocket ballSocket = new()
            {
                LocalOffsetA = offsetBall,
                LocalOffsetB = offsetCeiling,
                SpringSettings = SPRING_SETTINGS
            };

            return simulation.Solver.Add(physicsBall.BallReference.Handle, ceilingReference.Handle, ballSocket);
        }

        /// <summary>
        /// Rotates a world-space anchor offset into the body's local space. <see cref="BallSocket"/> offsets are local to the body,
        /// so a world-space offset is only usable directly while the body still has identity orientation (before the simulation has run).
        /// </summary>
        private static Vector3 WorldToLocalOffset(Quaternion orientation, Vector3 worldOffset)
        {
            return Vector3.Transform(worldOffset, Quaternion.Conjugate(orientation));
        }
    }
}

// Level is built from left back to right front
// 1 2 3
// 4 5 6
// 7 8 9
