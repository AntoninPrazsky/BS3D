using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.Core.Tools;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// What happens when a shot ball touches something: it is snapped into the free lattice cell nearest the
    /// contact, wired into the hanging structure, and — if that completed a group of at least
    /// <see cref="BallsConstraintsBuilder.MINIMUM_CLUSTER_SIZE"/> of its own colour — the whole group is cut
    /// loose and falls, along with anything it was the last anchor for. What is left hanging round it then takes the
    /// momentum the shot flew in with (<see cref="ShotPush"/>, #1192), and so does the ball a refused shot met.
    /// <para>
    /// <b>The split between the two halves of this class is the whole point of it.</b> Bepu runs contact
    /// callbacks on its worker threads, from inside <c>Simulation.Timestep</c>; touching the simulation, the
    /// constraint set, the ball map or the listener registrations from there corrupts state the solver is in
    /// the middle of using. So <see cref="OnTouching"/> only <i>records</i> the contact, and
    /// <see cref="ProcessQueuedContacts"/> does all the work on the main thread once the step has finished.
    /// </para>
    /// <para>
    /// <b>One copy since #68</b>, and it was two for a long time — this flow, its two helpers and its call
    /// sequence stood in <c>Game/Physics/</c> and again inside <c>Testbed.cs</c>, where #73 at least got it into
    /// a file of its own. The stated cost of that was exact: "a fix or a rule change made in one — the
    /// second-ring search, say — silently misses the other." What made merging them a <i>gameplay</i> change
    /// rather than a file move is that the two were not the same rule, and this copy is the Game's, so the
    /// Testbed's contact path changed rather than moved. The three differences, each of which the Game had right:
    /// </para>
    /// <list type="bullet">
    /// <item><b>It listens on <see cref="OnTouching"/>, not on every <c>OnContactAdded</c></b>, so it never attaches
    /// off a contact a whole step early — see that method, which carries the measurement. (And since #696 a ball
    /// landing is not decided by a contact at all but by the shot's own flight, swept every step against the structure
    /// as the aim preview sweeps it — <see cref="LandSweptShots"/>; the contacts are what is left for the stone, the
    /// glass and the overlap the flight does not explain.)</item>
    /// <item><b><see cref="ShotPlacement"/> decides the cell and this places it</b>, in two steps, where the
    /// Testbed asked <c>BallsMap</c> to decide and write at once. Deciding without writing is what lets the aim
    /// preview ask the identical question every frame (#70), and it is why the two <c>BallsMap</c> methods that
    /// did both — <c>PutBallAtClosestEmptyCeilingPosition</c> and <c>PutBallAtClosestEmptyPositionNextTo</c> —
    /// are gone with this: they had no other caller, and their own remarks recorded the bug the shape invites.</item>
    /// <item><b>A shot resolves exactly once</b>, reported through <see cref="BallLanded"/> and
    /// <see cref="ShotSpent"/>. The Testbed subscribes to neither and nothing there keeps score, so it takes the
    /// events as two null checks per landing.</item>
    /// </list>
    /// <para>
    /// What is <b>not</b> shared, deliberately: the pairing of a <see cref="BallsMap"/> with its
    /// <see cref="PhysicsBall"/> array. #68's "one owner for the map+physics pairing" would mean reshaping
    /// <see cref="BallsConstraintsBuilder"/>'s whole static API and every walk over the structure in both
    /// programs — the ripple, the loss check, the cluster profile, the aim preview, the teardown — and none of
    /// that is where the duplication was. The defect #68 names is fixed by there being one contact rule; the
    /// threading of two parameters is a wider change with nothing broken under it, so it is not made here.
    /// </para>
    /// <para>
    /// Both callers build one <b>per field</b> and let the previous one go — the Game per level, the Testbed per
    /// map load (it swaps maps inside a live simulation). That is why every field here is <c>readonly</c>: #73
    /// had to give the Testbed's copy a settable ceiling, because <c>FitCeilingToMap</c> replaces the
    /// <see cref="KinematicBody"/> wrapper on every load and the handler went on holding the old one. Rebuilding
    /// removes the whole class of staleness instead of pushing each field as it changes, and it is safe because a
    /// map load retires every ball in flight first, so no listener outlives the handler it was registered with.
    /// </para>
    /// </summary>
    public sealed class BallContactEventHandler : IContactEventHandler
    {
        private readonly Simulation _simulation;
        private readonly ContactEvents _contactEvents;
        private readonly KinematicBody _ceiling;
        private readonly List<PhysicsBall> _shotBalls;
        private readonly List<PhysicsBall> _fallingBalls;

        /// <summary>
        /// How far the drawn (and simulated) world sits above the lattice frame the <see cref="BallsMap"/>
        /// reckons in. The bodies live in world coordinates, because everything else the simulation touches —
        /// the floor, the ceiling, the muzzle, the kill plane — does; the map's own positions do not, so a
        /// contact is converted down into the lattice frame before the map is asked about it, and the cell it
        /// answers with is converted back up before anything is drawn at it.
        /// <para>
        /// It is the offset of the <i>frame</i> and not of any particular ball: the hanging cluster does not sit
        /// on its lattice, and how far off it is varies through it and changes as it sways. A contact is
        /// therefore anchored at the ball it was made against as well — see <see cref="ProcessContact"/>.
        /// </para>
        /// <para>
        /// <b>And this offset alone is not enough to bring a cell back up</b>, which is what makes it a snapshot
        /// worth being careful with: it is fixed for the session, while the glass ceiling <i>descends</i> over a
        /// level and drags the whole structure down with it. Nothing here is drawn or announced from
        /// <c>cell + this</c> any more — every such position goes through
        /// <see cref="ShotPlacement.CellWorldPosition"/> with the drift the solve measured, which is the term that
        /// carries the descent.
        /// </para>
        /// <para>
        /// <b>The Testbed passes <see cref="Vector3.Zero"/> here</b>, and that is not a special case to work
        /// around: its lattice frame <i>is</i> the world frame (the field's floor sits at y = 0 and there is no
        /// death line to hang it off), so every conversion below reduces to an identity for it while the code
        /// stays one copy. The Game hangs each field where its own fit decided, so its offset is real.
        /// </para>
        /// </summary>
        private readonly Vector3 _worldOffset;

        private readonly BallsMap _map;
        private readonly PhysicsBall[,,] _physicsBalls;

        /// <summary>
        /// The spring a landed ball's sockets to its neighbours take, when the structure was softened after it was built
        /// (<see cref="LatticeSoftness"/>, #690); null for the builder's own. Set by whoever softened the structure, so a
        /// shot that lands joins the lattice at the lattice's own stiffness rather than as a rigid knot in a soft net.
        /// </summary>
        public BepuPhysics.Constraints.SpringSettings? LatticeSpring { get; set; }

        /// <summary>
        /// What multiplies the push a shot gives the balls it strikes (#1192, <see cref="ShotPush"/>): 1 as shipped, 0 for
        /// none. Set only by the Game's <c>shotpush=</c> testing argument and by the tests that compare a push with none.
        /// </summary>
        public float PushScale { get; set; } = 1f;

        /// <summary>
        /// How hard a hit reads (#1248, <see cref="ShotPush.Feel"/>): its share multiplies every push with
        /// <see cref="PushScale"/>, its kick bounds each ball, and its hold and rate set how the swing is settled.
        /// <see cref="ShotPush.Feel.Default"/> unless the Game's <c>pushfeel=</c> or a test chooses another.
        /// </summary>
        public ShotPush.Feel PushFeel
        {
            get => _pushFeel;
            set
            {
                _pushFeel = value;
                _push.SettleHold = value.SettleHold;
                _push.SettleRate = value.SettleRate;
            }
        }

        private ShotPush.Feel _pushFeel = ShotPush.Feel.Default;

        /// <summary>
        /// Whether the push hands on what the cap refuses (#1301, <see cref="ShotPush.HandsOn"/>): true as shipped. Set only by
        /// the tests that set a push that hands on beside one that does not.
        /// </summary>
        public bool PushHandsOn
        {
            get => _push.HandsOn;
            set => _push.HandsOn = value;
        }

        //What multiplies a shot's momentum into its push: the testing scale and the feel's share
        private float PushFactor => PushScale * _pushFeel.Share;

        /// <summary>
        /// How strongly a shot's arrival is drawn (#1007, <see cref="BallArrival"/>): the squash, rebound and settle of the ball
        /// that lands and the give of the balls round its cell. 1 is the shipped arrival and 0 none, the glide alone, as every
        /// landing was before; capped at <see cref="BallArrival.MAX_SCALE"/>. Set only by the Game's <c>arrival=</c> testing
        /// argument and by the tests. A look: nothing this handler decides reads it.
        /// </summary>
        public float ArrivalScale { get; set; } = 1f;

        /// <summary>What the last push did (#1192): how many balls it reached and the momentum it handed them.</summary>
        public ShotPush.Result LastPush { get; private set; }

        //The landing's glass socket, how far open it was made (#1352): PutInCell's, carried to the landing it reports
        private float? _glassGap;

        //The push's walk and its scratch, one per handler as the handler is one per field
        private readonly ShotPush _push = new();

        public BallContactEventHandler(Simulation simulation, ContactEvents contactEvents, KinematicBody ceiling,
            BallsMap map, PhysicsBall[,,] physicsBalls, List<PhysicsBall> shotBalls, List<PhysicsBall> fallingBalls,
            Vector3 worldOffset)
        {
            _simulation = simulation;
            _contactEvents = contactEvents;
            _ceiling = ceiling;
            _map = map;
            _physicsBalls = physicsBalls;
            _shotBalls = shotBalls;
            _fallingBalls = fallingBalls;
            _worldOffset = worldOffset;
        }

        /// <summary>
        /// Raised once for a shot that landed in the lattice, with what it cut loose (zero of both when it
        /// stuck without completing a group). The handler reports and does not score: what a landing is worth
        /// is a rule, and rules live in <c>ScoreKeeper</c>.
        /// </summary>
        /// <remarks>
        /// Everything one attach has to answer for travels in <see cref="BallLanding"/> — see there for what
        /// each field is and why it is that frame rather than another.
        /// </remarks>
        public event Action<BallLanding> BallLanded;

        /// <summary>
        /// Raised once for a shot that is over without having landed — it hit the island, the drain or the
        /// glass. Together with <see cref="BallLanded"/> and the kill-plane cull in the game, every shot
        /// resolves exactly once, which is what a streak rule needs to be able to rely on.
        /// </summary>
        public event Action ShotSpent;

        /// <summary>
        /// Scratch for <see cref="BallsMap.ColourTransparentGroup"/>, reused by every shot of the level:
        /// the walk fills it with at most the twelve cells that touch a landing, and this is a gameplay path
        /// where a fresh list per shot is a per-landing allocation for nothing (BestPractices.md §5).
        /// </summary>
        private readonly List<XZLevel> _colouredCells = new(12);

        /// <summary>
        /// The bombs standing beside the cell a shot just landed in (#326), collected <b>before</b> the group
        /// release so a bomb that the release orphans is not still on the list when the blast runs. Reused per
        /// shot for <see cref="_colouredCells"/>' reason, and the same size: a cell touches at most twelve
        /// others.
        /// </summary>
        private readonly List<XZLevel> _armedBombs = new(12);

        /// <summary>
        /// The zaps standing beside that same cell (#327), on exactly <see cref="_armedBombs"/>' terms —
        /// collected in the same walk, before the group release, and for the same reason.
        /// </summary>
        private readonly List<XZLevel> _triggeredZaps = new(12);

        //And the acids (#328), off the same walk and on the same trigger. A cell touches at most twelve, so a
        //landing can arm no more than that many of anything.
        private readonly List<XZLevel> _triggeredAcids = new(12);

        /// <summary>
        /// Scratch for the ice this landing's group broke (#329), reused by every shot of the level the way
        /// <see cref="_colouredCells"/> is. It is <b>filled by the release</b> rather than collected here,
        /// which is the whole difference between this kind and the three above it: a thaw is keyed to the
        /// group leaving, not to the landing, so the rule lives in
        /// <c>BallsConstraintsBuilder.ReleaseSameTypeCluster</c> and this list is only how the count gets back
        /// out to the log and to <see cref="BallLanding"/>.
        /// </summary>
        private readonly List<XZLevel> _thawedCells = new(12);

        /// <summary>
        /// Every bomb this landing set off, as a <see cref="Detonation"/> — where its body was, how far down a
        /// chain it came and what it took (#389) — filled by the release, like <see cref="_thawedCells"/> and
        /// unlike the three armed lists, because since #396 a bomb has a trigger the landing cannot see: losing
        /// its last path to the glass. Handed out on <see cref="BallLanding.Detonations"/>, which is why it is
        /// emptied on every landing rather than only on one that arms a bomb, and a field rather than a list per
        /// shot on <see cref="_colouredCells"/>' reasoning: a landing is the one moment that must not stall.
        /// <para>
        /// <b>It is handed to all FOUR removals and emptied once</b>, which is why it is not sized off a
        /// cell's twelve neighbours the way the armed lists are: a match, a zap, a shaft and a blast can each
        /// orphan bombs, and a chain through the disconnection walk has no neighbour count to bound it — its
        /// bound is the number of bombs on the field.
        /// </para>
        /// <para>
        /// <b>Why the count is not read off <c>released.Destroyed</c></b>, which is what the landing line used
        /// before: an orphan-triggered blast in the middle of a region that was already falling destroys
        /// nothing at all (its victims were leaving anyway and stay orphans, see
        /// <c>BallsConstraintsBuilder.ResolveDisconnected</c>), so that test answers "no bomb went off" about a
        /// bomb that visibly exploded.
        /// </para>
        /// <para>
        /// <b>#396 and #389 met here.</b> #396 kept this a list of cells for the log alone and left the record to
        /// #389, which had been handing out a list filled by the blast only; merged, it is one list of
        /// <see cref="Detonation"/>s filled by all four removals, so a bomb the walk fires gets its flash, its
        /// report and its jolt like any other — they come out of the same loop.
        /// </para>
        /// </summary>
        private readonly List<Detonation> _detonations = new(8);

        /// <summary>
        /// The body handle of the last shot that was logged bouncing off the glass (#432), so the line prints once
        /// per shot and not once per step the ball stays in touch. -1 for none. A handle Bepu later recycles for
        /// another shot only costs that shot its log line, which is all this is for.
        /// </summary>
        private int _lastGlassBounce = -1;

        /// <summary>Refused shots to put back at their touch once the step's contacts are done (#696), reused so a refusal allocates nothing.</summary>
        private readonly List<(PhysicsBall Ball, Vector3 Position)> _teleports = new(2);

        private readonly ConcurrentQueue<QueuedContact> _queuedContacts = new();

        private readonly struct QueuedContact
        {
            public readonly CollidableReference EventSource;
            public readonly CollidablePair Pair;
            public readonly Vector3 ContactOffset;

            /// <summary>Penetration depth: at least zero for every contact <see cref="OnTouching"/> queues, which is a touch; the sweep's own
            /// landings (<see cref="LandSweptShots"/>) are queued as zero. Near touches are not recorded any more (#696).</summary>
            public readonly float Depth;

            /// <summary>
            /// How far along the shot's own flight the contact lies, filled in on the main thread when the step's
            /// contacts are ordered (<see cref="ProcessQueuedContacts"/>). Smaller is met first.
            /// </summary>
            public readonly float Along;

            public QueuedContact(CollidableReference eventSource, CollidablePair pair, Vector3 contactOffset, float depth,
                float along = 0f)
            {
                EventSource = eventSource;
                Pair = pair;
                ContactOffset = contactOffset;
                Depth = depth;
                Along = along;
            }

            public QueuedContact WithAlong(float along) => new(EventSource, Pair, ContactOffset, Depth, along);
        }

        //One step's contacts, drained out of the queue so they can be put in an order that does not depend on the
        //worker threads (#578). Reused, and the comparison is cached, so ordering them allocates nothing.
        private readonly List<QueuedContact> _stepContacts = new(16);
        private static readonly Comparison<QueuedContact> ContactOrder = CompareContacts;

        /// <summary>
        /// Runs on a Bepu worker thread, inside the timestep, for every contact a listening shot gains. <b>It records
        /// nothing now</b>: since #696 a shot lands when its own flight meets a ball (<see cref="LandSweptShots"/>), not
        /// when the solver raises a contact, and a near touch the flight does not explain is not a hit.
        /// <para>
        /// It used to queue the contacts <see cref="OnTouching"/> never sees - a shot meeting a <b>ball</b> within the
        /// speculative margin without reaching <c>depth &gt;= 0</c> (#410) - because the landing preview decides a shot
        /// hits a ball when the two surfaces meet while <c>OnTouching</c> waits for an overlap, and a grazing shot sits
        /// between the two: the speculative contact turned it away a fraction of a unit short of the surface, so the
        /// preview drew a ghost and the shot flew on. Measured with the real handler on twelve shipped levels, about 3 % of
        /// the shots the preview promised a cell were refused that way (43 of 1441), 0.8 % once near touches counted. Both
        /// halves of that are gone: the sweep lands the shot at the step its flight meets the ball, overlap or not, and
        /// the narrow phase no longer turns a shot with a contact it has not reached
        /// (<c>NarrowPhaseCallbacks.ConfigureContactManifold</c>).
        /// </para>
        /// </summary>
        public void OnContactAdded<TManifold>(CollidableReference eventSource, CollidablePair pair, ref TManifold contactManifold,
            Vector3 contactOffset, Vector3 contactNormal, float depth, int featureId, int contactIndex, int workerIndex)
            where TManifold : unmanaged, IContactManifold<TManifold>
        {
        }

        /// <summary>
        /// Runs on a Bepu worker thread, inside the timestep. Records and returns — see the class remarks.
        /// <para>
        /// <b>This is <see cref="IContactEventHandler.OnTouching"/> and not <c>OnContactAdded</c>, and the
        /// difference is the whole accuracy of the game.</b> <c>OnContactAdded</c> is edge-triggered on a
        /// feature id appearing and is raised for <i>speculative</i> contacts too, whose <c>depth</c> is simply
        /// negative — so attaching from there put the ball in a cell chosen around a contact that had not
        /// happened, against whichever ball the narrow phase paired first rather than the one the shot would
            /// have reached. (What that measured was an <i>unbounded</i> margin. <see cref="OnContactAdded"/> took the
        /// near-touches the swept shot's bounded margin produces for a time (#410) and records nothing now, #696.)
        /// </para>
        /// <para>
        /// Measured before this changed, in a played level at <c>SHOOT_SPEED</c> 200 with a 1/120 s step
        /// (1.667 units of travel per step): <b>23 of 23</b> attaches fired on a negative depth, mean −1.03 and
        /// worst −1.60 — bounded by that per-step travel, as the mechanism predicts. The ball was placed a mean
        /// 1.34 and a worst <b>3.79</b> units from the contact that chose the cell, in a lattice whose cells are
        /// 1.0 across, with a vertical scatter of −1.8…+2.9 levels. A control run at 60 u/s (0.5 per step) scaled
        /// every one of those figures by the speed almost exactly: worst depth −0.43, worst placement 1.14.
        /// </para>
        /// <para>
        /// <b>Those figures are the reason the shot's collidable is swept rather than merely speculative.</b>
        /// The shot used to be stamped from a bare shape index, i.e. <c>ContinuousDetection.Passive</c> — an
        /// unbounded speculative margin — and on a cluster whose face the shot meets at a glance that margin
        /// turns the ball away with the manifold never reaching <c>depth &gt;= 0</c>, so this method is never
        /// raised and the shot cannot land at all. It is <see cref="PhysicsWorld"/>'s constructor that fixes
        /// it, and the measurement that forced it is recorded there.
        /// </para>
        /// <para>
        /// <see cref="ContactEvents"/> raises this only once a manifold contact has <c>depth &gt;= 0</c>, so the
        /// gate is Bepu's own and there is no tolerance here to tune. It fires every step the pair keeps
        /// touching, which is deliberate: a refusal (see <see cref="ProcessContact"/>) is then retried on the
        /// next step as the ball slides, instead of being the ball's one and only chance.
        /// </para>
        /// </summary>
        public void OnTouching<TManifold>(CollidableReference eventSource, CollidablePair pair, ref TManifold contactManifold,
            int workerIndex)
            where TManifold : unmanaged, IContactManifold<TManifold>
        {
            //The deepest contact is the one that describes the touch. A sphere pair has exactly one, so this
            //is a formality here — but it is the honest way to read a manifold, and the ceiling is a box.
            float deepest = float.MinValue;
            System.Numerics.Vector3 offset = default;

            for (int i = 0; i < contactManifold.Count; i++)
            {
                contactManifold.GetContact(i, out System.Numerics.Vector3 candidate, out _, out float depth, out _);

                if (depth <= deepest) continue;

                deepest = depth;
                offset = candidate;
            }

            _queuedContacts.Enqueue(new QueuedContact(eventSource, pair, offset.ToXna(), deepest));
        }

        /// <summary>
        /// Handles the contacts recorded during the last timestep. Main thread only, after
        /// <see cref="ContactEvents.Flush"/> and while the simulation is not stepping.
        /// </summary>
        /// <returns>How many balls attached to the structure.</returns>
        public int ProcessQueuedContacts()
        {
            //THE SWEEP'S LANDINGS FIRST (#696): a shot whose flight met a ball this step has landed where the preview said,
            //and its contacts below, which describe where the solver left it, find it no longer listening.
            int attached = LandSweptShots();

            //THE CONTACTS LEFT, IN AN ORDER THE WORKER THREADS DO NOT DECIDE (#578). The queue fills in thread-completion
            //order, and a shot sliding into a pocket touches two or three things in one step - two balls, or a ball and the
            //stone - so whichever was enqueued first used to be the ball the cell was solved against: two identical shots
            //could land in different cells, and a machine with another core count could disagree with this one. Ordered
            //instead per shot, then the one met first along the shot's own flight, which is the preview's rule
            //(ShotPlacement.TryFindFirstHitOnSegment asks for the first surface along the barrel's line). The first of a
            //shot's contacts that attaches ends it, exactly as before.

            _stepContacts.Clear();
            while (_queuedContacts.TryDequeue(out QueuedContact queued)) _stepContacts.Add(queued.WithAlong(AlongFlight(queued)));

            if (_stepContacts.Count > 1) _stepContacts.Sort(ContactOrder);

            for (int i = 0; i < _stepContacts.Count; i++)
                if (ProcessContact(_stepContacts[i])) attached++;

            _stepContacts.Clear();

            //Shots whose landing was refused go back to their touch only now (see the refusal in ProcessContact): a contact
            //of the same step still in the queue is read against the pose the solver left, and moving the shot earlier
            //would shift it by the whole move
            for (int i = 0; i < _teleports.Count; i++)
                _teleports[i].Ball.BallReference.Pose.Position = _teleports[i].Position.ToNumerics();

            _teleports.Clear();
            return attached;
        }

        /// <summary>
        /// Where along the shot's flight a contact lies: its world point, relative to the shot's centre, projected
        /// on the shot's velocity. A body the step already took away answers zero, which only costs it its place.
        /// </summary>
        private float AlongFlight(in QueuedContact contact)
        {
            BodyHandle shot = contact.EventSource.BodyHandle;
            if (!_simulation.Bodies.BodyExists(shot)) return 0f;

            //The manifold offset is relative to the pair's FIRST collidable (see ProcessContact), which may be a
            //static - and a static's reference carries no body handle
            CollidableReference first = contact.Pair.A;
            System.Numerics.Vector3 origin;
            if (first.Mobility == CollidableMobility.Static) origin = _simulation.Statics[first.StaticHandle].Pose.Position;
            else if (_simulation.Bodies.BodyExists(first.BodyHandle)) origin = _simulation.Bodies[first.BodyHandle].Pose.Position;
            else return 0f;

            BodyReference body = _simulation.Bodies[shot];
            System.Numerics.Vector3 point = origin + contact.ContactOffset.ToNumerics();

            return System.Numerics.Vector3.Dot(point - body.Pose.Position, body.Velocity.Linear);
        }

        /// <summary>
        /// The step's order (#578): by shot, then first along the flight, and
        /// the other collidable's handle last so that no two contacts ever compare equal and the unstable sort
        /// cannot reorder them between runs.
        /// </summary>
        private static int CompareContacts(QueuedContact a, QueuedContact b)
        {
            int order = a.EventSource.Packed.CompareTo(b.EventSource.Packed);
            if (order != 0) return order;

            order = a.Along.CompareTo(b.Along);
            if (order != 0) return order;

            return Other(a).Packed.CompareTo(Other(b).Packed);

            static CollidableReference Other(in QueuedContact c) =>
                c.Pair.A.Packed == c.EventSource.Packed ? c.Pair.B : c.Pair.A;
        }

        /// <summary>
        /// How far behind the step's start the sweep begins, and how far past its end it runs, in world units: a touch that
        /// lies exactly on a step's boundary (a shot that arrived at a surface the step before) must not be lost to the last
        /// bit of a float.
        /// </summary>
        private const float SWEEP_SLACK = 0.02f;

        /// <summary>
        /// Settles which ball a contact means and where the shot met it, by asking <see cref="ShotPlacement"/> the question
        /// the aim preview asks (#696): the first structure ball the shot's straight flight reaches, over the run of the
        /// step that has just finished - from where the shot stood when the step began, along its velocity then, for as far
        /// as it travelled. <b>That makes the landing the ghost, by construction</b>, wherever the solver put the shot at
        /// the step's end and whichever ball Bepu happened to pair with it.
        /// <para>
        /// A contact the sweep does not explain is kept when it is a real touch (<c>depth &gt;= 0</c>): the shot overlaps a
        /// ball its own line did not reach - the cluster swayed, or the shot was already inside - and the contact is then
        /// the only answer there is. A <b>near</b> touch the sweep does not explain is dropped: the line passes the ball
        /// beside it, which is what the preview says too, and attaching to it was #696's mismatch.
        /// </para>
        /// </summary>
        /// <returns>False when the contact is to be ignored.</returns>
        private bool SweepDecides(in QueuedContact contact, ref PhysicsBall hitBall, ref Vector3 worldContact,
            out bool swept, out Vector3 touchCentre)
        {
            swept = false;
            touchCentre = default;

            //A shot whose landing was refused bounces as a body does and is not swept again: Bepu's contact is all there is
            if (!_contactEvents.IsBounced(contact.EventSource)
                && TrySweep(contact.EventSource, out PhysicsBall sweptHit, out Vector3 sweptContact, out touchCentre))
            {
                hitBall = sweptHit;
                worldContact = sweptContact;
                swept = true;
                return true;
            }

            return contact.Depth >= 0f;
        }

        /// <summary>
        /// The first structure ball a shot's flight met over the step that has just finished: the aim preview's own sweep
        /// (<see cref="ShotPlacement.TryFindFirstHitOnSegment"/>), run over the step's segment - from where the shot stood
        /// when the step began, along its velocity then, for as far as it travelled (<see cref="ContactEvents.TryGetStepStart"/>).
        /// </summary>
        private bool TrySweep(CollidableReference shot, out PhysicsBall hit, out Vector3 worldContact, out Vector3 shotCentre)
        {
            hit = null;
            worldContact = default;
            shotCentre = default;

            if (!_contactEvents.TryGetStepStart(shot, out System.Numerics.Vector3 start, out System.Numerics.Vector3 velocity, out float dt))
                return false;

            float speed = velocity.Length();
            if (speed <= Prazsky.Core.Tools.Constants.THOUSANDTH) return false;

            Vector3 aim = (velocity / speed).ToXna();
            Vector3 from = start.ToXna() - aim * SWEEP_SLACK;

            if (!ShotPlacement.TryFindFirstHitOnSegment(_physicsBalls, from, aim, speed * dt + 2f * SWEEP_SLACK,
                    2f * BallsConstraintsBuilder.BALL_RADIUS, out hit, out worldContact, out float distance))
                return false;

            //Where the shot's centre stood when the surfaces first met - where it would be, touching and not overlapping
            shotCentre = from + aim * distance;
            return true;
        }

        /// <summary>
        /// Lands every shot whose flight met a structure ball over the step that has just finished, <b>whether or not Bepu
        /// raised a contact for it</b> (#696). The solver's contacts arrive a step late for a pair that is first created
        /// already overlapping (the pair's first manifold is raised as an added contact, and only a pair that already stood
        /// is told it is touching), by which time the shot has gone on into the cluster, and a graze that enters and leaves
        /// a ball inside one step is overlapping at neither end of it. The flight does not depend on either: it is the
        /// straight line the preview sweeps, so it is swept, every step, for every shot that is still in the air.
        /// </summary>
        private int LandSweptShots()
        {
            int attached = 0;

            //Backwards, because a landing takes the shot out of the list it is walking
            for (int i = _shotBalls.Count - 1; i >= 0; i--)
            {
                if (i >= _shotBalls.Count) continue;

                PhysicsBall shot = _shotBalls[i];
                CollidableReference source = shot.BallReference.CollidableReference;

                if (!_contactEvents.IsListener(source) || _contactEvents.IsBounced(source)) continue;
                if (!TrySweep(source, out PhysicsBall hit, out Vector3 contactPoint, out _)) continue;

                //Handed to the contact path as the touch it is: the pair is the shot and the ball it met, the offset is
                //relative to the first of them, and a depth of zero is a real touch
                Vector3 offset = contactPoint - shot.BallReference.Pose.Position.ToXna();
                CollidablePair pair = new(source, hit.BallReference.CollidableReference);

                if (ProcessContact(new QueuedContact(source, pair, offset, 0f))) attached++;
            }

            return attached;
        }


        /// <summary>
        /// What a shot did when it touched something, as the list of decisions it is, in the order that is the behaviour
        /// (#1316): the glass decides nothing; anything else static or kinematic ends the listening; a shot already
        /// attached or culled is done; the stone and the drain spend it; a ball the structure does not hold bounces it; the
        /// sweep decides which ball and where; a cutter strikes instead of landing; no free cell refuses it (<see cref="Refuse"/>);
        /// and otherwise it lands (<see cref="Land"/>). True when it took a cell, or a cutter struck.
        /// </summary>
        private bool ProcessContact(in QueuedContact contact)
        {
            CollidablePair pair = contact.Pair;

            //Read BEFORE the unregister below, because that is what makes reporting a spent shot once-only:
            //the same timestep can queue several contacts for one ball, and only the first of them finds it
            //still listening. A ball stops being a listener exactly when its shot is over — on attaching, on
            //touching something it cannot attach to, or on being culled — so this flag is the resolution
            //guard for free, with no per-ball state to keep anywhere.
            bool wasListening = _contactEvents.IsListener(contact.EventSource);

            CollidableReference other = pair.A.Packed == contact.EventSource.Packed ? pair.B : pair.A;

            //THE GLASS DECIDES NOTHING (#432). A shot that strikes the ceiling used to be attached to it, on the
            //field's top level under the point it hit — and where that was open glass it hung there ALONE, off
            //nothing but its ceiling socket, often right at the plate's edge: a ball that dangles and jiggles, can
            //only be cleared by building a group around it, and was never shown by the landing preview, which
            //has only ever solved against a ball. The owner's ruling is that a player's shot attaches to balls
            //and to nothing else; the level's own top course stays hung from the glass exactly as it was built.
            //
            //So the contact is simply not an event: the ball bounces off the plate as the solver already makes it,
            //and it goes on LISTENING — deliberately, and for two reasons. A shot that grazes the glass and meets a
            //ball on the way down has touched a ball, which is what a shot is allowed to stick to; and ending the
            //shot here would make a glass contact and a ball contact queued in the same step race each other, the
            //outcome depending on which the worker threads enqueued first. And the miss is then resolved where
            //every other miss is — on the island's stone below, or at the kill plane — which this path never did:
            //it unregistered the ball on touching the glass, so a shot that bounced off a taken ceiling cell was
            //never reported spent at all.
            if (other.Mobility == CollidableMobility.Kinematic && other.BodyHandle == _ceiling.BodyHandle)
            {
                //Once per shot rather than once per step it stays in touch, in the manner of the rare-event lines
                //below: the only record, when a player reports a shot that "should have stuck", that it met glass.
                if (wasListening && _lastGlassBounce != contact.EventSource.BodyHandle.Value)
                {
                    _lastGlassBounce = contact.EventSource.BodyHandle.Value;
                    Console.WriteLine("[shot] bounced off the glass");
                }

                return false;
            }

            //A ball that has touched anything else static or kinematic has had its shot: it hit the island or
            //the drain, and it is no longer a candidate for attaching. Stop listening to it — the same timestep
            //can queue several contacts for one ball, so the listener may already be gone.
            if (pair.A.Mobility != CollidableMobility.Dynamic || pair.B.Mobility != CollidableMobility.Dynamic)
            {
                if (pair.A.Mobility == CollidableMobility.Dynamic && _contactEvents.IsListener(pair.A)) _contactEvents.Unregister(pair.A);
                if (pair.B.Mobility == CollidableMobility.Dynamic && _contactEvents.IsListener(pair.B)) _contactEvents.Unregister(pair.B);
            }

            //The event source is the registered listener, which is only ever a ball still in flight
            BodyHandle shotHandle = contact.EventSource.BodyHandle;
            PhysicsBall physicsBall = FindShotBall(shotHandle);

            //Already attached by an earlier contact of the same step, or already culled
            if (physicsBall == null) return false;

            //The island's stone and the drain cone are statics, and there is no cell to put a ball into on
            //either — so this is where a shot that missed the cluster ends. It also has to come before the
            //world contact is rebuilt below: a static's CollidableReference carries no meaningful BodyHandle,
            //and indexing Bodies with one reads an unrelated slot of an unchecked buffer.
            if (pair.A.Mobility == CollidableMobility.Static || pair.B.Mobility == CollidableMobility.Static)
            {
                //Resolved here rather than when the ball is finally culled, and that is the point: the player
                //knows they missed the instant the ball strikes the stone, so the streak has to break then and
                //not forty units of falling later. It also closes the case of a shot that comes to rest ON the
                //island and is therefore never culled at all — it touched the stone, so it is already spent.
                if (wasListening) ShotSpent?.Invoke();

                return false;
            }

            //A manifold offset is relative to the position of the pair's FIRST collidable, not to either
            //body's own — so the world contact is pair.A's position plus the offset, whichever of the two
            //the shot ball happens to be
            Vector3 worldContact = _simulation.Bodies[pair.A.BodyHandle].Pose.Position.ToXna() + contact.ContactOffset;

            //WHICH CELL is ShotPlacement's answer, and deliberately not this file's any more (#70): the aim
            //preview asks the very same function from the barrel's line every frame, and a preview that is a
            //second implementation of this rule is a preview that eventually lies about where a shot will go.
            //Deciding and placing are separate steps for the same reason — the preview must decide without
            //writing anything into the map.
            bool solved;
            XZLevel cell;

            //Whether the sweep named the ball, and where the shot's centre was when it first touched it (#696)
            bool swept = false;
            Vector3 touchCentre = default;

            //And WHERE that cell is, which the cell itself does not say: the lattice is where the level hung the
            //field, while the structure hangs stretched under the glass and is dragged further down with every
            //descent. The solve answers it from the hit ball's own pose. (There was a second branch here that
            //answered it from the plate's, for a shot attaching to the glass itself — gone with #432, above.)
            Vector3 clusterDrift;

            //Another loose shot ball, or a released one on its way to the drain: neither is in the
            //structure, so neither has a cell to offer and the shot bounces off it. A rare-event line in
            //the manner of [cinematic] — a refusal happens a handful of times a level at worst, and when
            //one is reported from play this is the only thing that says which of the two kinds it was.
            if (other.Mobility != CollidableMobility.Dynamic || !TryFindStructureBall(other.BodyHandle, out PhysicsBall hitBall))
            {
                Console.WriteLine($"[shot] bounced off a loose ball (mobility {other.Mobility})");
                return false;
            }

            //THE PREVIEW'S OWN ANSWER DECIDES WHICH BALL AND WHERE (#696): not the ball Bepu paired this contact with and
            //the point it put it at, which are wherever the shot happened to be when the step ended, but the first
            //surface the shot's straight flight met over the step - the very sweep the aim preview runs from the barrel.
            //A contact the sweep does not explain keeps Bepu's answer only when it is a real touch.
            if (!SweepDecides(contact, ref hitBall, ref worldContact, out swept, out touchCentre)) return false;

            //THE ANCHOR CUT (#213) does not place a ball at all: what it strikes is destroyed, and it takes its
            //turn before any of the placement below, none of which applies to a round that leaves no ball behind
            if (physicsBall.Kind == BallKind.Cutter) return LandCutter(physicsBall, hitBall, contact);

            Vector3 ceilingCentre = _ceiling.BodyReference.Pose.Position.ToXna();
            solved = ShotPlacement.TrySolveAgainstBall(_map, hitBall, worldContact, _worldOffset, ceilingCentre, out cell,
                out clusterDrift);

            //THE GHOST'S CELL, WHEN THE SHOT STRUCK THE BALL IT WAS SOLVED AGAINST (#1192): a cluster the last shot pushed
            //moves in the few steps this one flies, and a touch near the line between two free cells then picks the
            //other. The drift stays the one measured above: it is the hit ball's, and both cells are placed off it
            if (solved && ShotPlacement.KeepsPromise(_map, hitBall, worldContact, _worldOffset, clusterDrift, ceilingCentre, cell,
                    physicsBall.PromisedCell, physicsBall.PromisedAgainst))
                cell = physicsBall.PromisedCell.Value;

            //Nothing free in either ring around what it hit. The shot does not stick, and that is an answer rather than a fault — see TryFindEmptyCellInSecondRing
            //on why the search is not simply widened until it succeeds.
            if (!solved) return Refuse(physicsBall, hitBall, contact, swept, touchCentre);

            return Land(physicsBall, cell, clusterDrift, contact);
        }

        /// <summary>
        /// No free cell in either ring round the ball the shot met (<see cref="ProcessContact"/>): the shot does not stick, strikes
        /// once all the same (<see cref="PushRefused"/>), and is put back where it first touched to bounce as an ordinary body.
        /// Always false: nothing landed.
        /// </summary>
        private bool Refuse(PhysicsBall physicsBall, PhysicsBall hitBall, in QueuedContact contact, bool swept, Vector3 touchCentre)
        {
            //The "both rings full" refusal, and on a level with empty growth room under the cluster it
            //should be all but impossible — so when it fires it is nearly always saying that the layout
            //reaches the field's WALL, where a flank ball has no lateral neighbour to offer. That is
            //exactly what it said the first time it was switched on: one refusal in 34 varied-angle shots
            //on Pinwheel, whose disc was drawn to the edge of its field. LevelGen refuses that shape now
            //(LateralMargin), and this line is what would catch the next one.
            //Once per shot: a refused shot goes on touching the structure for several steps, and a line a step buried the
            //one that mattered (a Testbed run logged 184 of them for one shot). Marked on the shot itself and not by its
            //body's handle, which Bepu hands to a later shot once this one is culled
            if (!physicsBall.Refused)
            {
                physicsBall.Refused = true;
                Console.WriteLine("[shot] bounced: no free cell in either ring");

                //A REFUSED SHOT STILL STRIKES (#1192, the owner: "even when the ball does not attach, the map should be
                //affected by the impact"), once a shot, as the line above is printed once (PushRefused). Before the
                //bounce below puts the shot back
                LastPush = PushRefused(hitBall, physicsBall, swept ? touchCentre : physicsBall.BallReference.Pose.Position.ToXna());
            }

            //A REFUSED SHOT BOUNCES (#696): it is put back where its surfaces first met the ball - the sweep let it fly the
            //whole step, and it stands overlapping the structure by up to half a ball, which the solver would then push
            //out slowly and badly - and from here it is an ordinary body again, turned by every contact it meets
            //(ContactEvents.MarkBounced). It stays a listener, so a free cell it slides to is still a landing.
            //(Applied at the end of the step's contacts, and marked only while it still listens: a shot that has already
            //touched the stone this step is no longer a listener, and a mark on one would outlive its body.)
            if (swept) _teleports.Add((physicsBall, touchCentre));
            if (_contactEvents.IsListener(contact.EventSource)) _contactEvents.MarkBounced(physicsBall.BallReference.Handle);

            return false;
        }

        /// <summary>
        /// The shot lands in <paramref name="cell"/> (<see cref="ProcessContact"/>), each step a method called in the order that
        /// is the rule (#1316): the wildcard takes its colour, the ball is written into the cell and joined to the structure, the
        /// glass takes the colour, the specials beside the cell are armed, the match and then the zap, the acid and the blast
        /// take what they take, the shot pushes what it hit, what fell is marked loose, and the landing is printed and reported.
        /// </summary>
        private bool Land(PhysicsBall physicsBall, XZLevel cell, Vector3 clusterDrift, in QueuedContact contact)
        {
            //What it was FIRED as, for the push's share (ShotPush.ShareFor), before the line below makes a wildcard Normal
            BallKind shotKind = physicsBall.Kind;

            //A WILDCARD STOPS BEING ONE HERE (#330), and this is the only place it can: everything below reads
            //the shot ball's Type — the cell it is written into, the colour the glass takes, the colour a zap
            //fires on, the group that is counted, the tint the award flies in — so the collapse has to be
            //finished before the first of them. It is #323's seams 1 and 3 in one step, which is what a
            //wildcard is.
            //
            //Beside nothing matchable it keeps the colour it already had, and that is not a fallback so much as
            //the honest answer: the ball's Type IS what the cycle was showing (GameplayScreen keeps it there
            //every frame it is in the air), so a wildcard that completes nothing lands as the colour the player
            //was looking at when it arrived.
            if (physicsBall.Kind == BallKind.Wildcard) ResolveWildcard(physicsBall, cell);

            //Only now is anything written, and the ball is then put in the cell and joined to the structure (PutInCell)
            Vector3 restPosition = PutInCell(physicsBall, cell, clusterDrift, contact, out System.Numerics.Vector3 struckWith,
                out float shotMass);

            //The glass takes the colour that just arrived (#325), BEFORE the group is counted and after the
            //attach above — which is the whole of where this may go. Before, and the ball is not in the lattice
            //yet so there is nothing to be a neighbour of; after the release, and a shot that completes a group
            //THROUGH a transparent ball would have been counted without it, which is precisely the shot the
            //kind exists to make worth aiming. So the colouring is a step of the landing rather than a
            //consequence of it, and the group check that follows sees a cluster the colouring has already
            //finished changing.
            //
            //⚠ AND IT IS THE WHOLE CONNECTED BODY OF GLASS, not the panes touching the landing (#344). That
            //makes this one step of the landing rather more than it was — a pane of a dozen can become a
            //dozen-strong group of one colour here, which the release below then takes in full — but it does
            //not move it: the colouring still finishes before anything is counted, so the census and the group
            //check never see a half-coloured pane.
            int coloured = ColourGlass(physicsBall, cell);

            //WHICH BOMBS THIS LANDING ARMED (#326), read here and set off further down. It is the transparent
            //ball's rule with a different effect on the end of it: a landing is a PLACE, and what goes off is
            //what stands next to that place - which is the only version of "when it is hit" the player can
            //watch happen and aim at, since they aim at the gap beside a ball and never at a ball itself.
            //EVERY bomb beside the cell goes, not a chosen one, for ColourTransparentNeighbours' own reason:
            //choosing among several would be invisible dice, two identical-looking landings doing different
            //things.
            //
            //⚠ Collected BEFORE the release below and detonated AFTER it, and both halves are deliberate. The
            //shot's own match runs FIRST: a player who lands beside a bomb while completing a group has earned
            //that group, and a blast that ate it before it was counted would read as the game refusing a good
            //shot. So the two compose, in the order the player did them. Reading the list afterwards is what
            //lets the detonation re-check each cell, since the release may have taken it.
            //The zaps beside it come off the same walk (#327): same trigger, same "collect before, fire after".
            //
            //⚠ THIS USED TO SAY "a bomb the release ORPHANS has already fallen and must not go off in mid-air",
            //and #396 REVERSED that: a bomb that loses its last path to the glass now goes off where it hangs,
            //because "it is separated, so it goes off" is the rule the kind always meant and a shot landing
            //beside it was only the case that happened to be implemented. The rule is not stated here — the
            //release itself carries it, in BallsConstraintsBuilder.ResolveDisconnected, so none of the four
            //removals below (nor Tools/LevelGen/SagProbe, which repeats this whole sequence) needed a line.
            CollectArmedSpecials(cell);

            //And the game rule: three or more of a colour touching each other let go, and so does anything
            //that was only held up by them
            //THE ICE BREAKS INSIDE THIS CALL (#329), not around it like the three destroyers below. A frozen
            //ball's trigger is the GROUP leaving rather than the landing, and this is the only place in the
            //game where a group leaves — so the rule sits there and this list is only how the count gets back
            //out. Nothing else on this path had to be added, and nothing in the Testbed or the sag probe did
            //either, which is the whole argument for putting it there; see that method's remarks.
            //Where the list of loose balls stood before this landing, so what it releases can be marked below (#410)
            int fallingBefore = _fallingBalls.Count;

            //The shot arrives (#1007), squashing against the balls it joined while they give, before anything leaves: a ball
            //the landing lets go of carries its give down with it
            ArmArrival(physicsBall, cell, restPosition, struckWith);

            //The push's walk (#1192), on the structure as the shot found it and before anything leaves: a shot that
            //completes a group made of all its cell's neighbours would otherwise find nothing round the emptied cell, and
            //what that group hung from would not answer the blow (ShotPush.Prepare; given after the removals, below)
            _push.Prepare(_physicsBalls, cell);

            //The match, then the zap, the acid and the blast, in that order and over what each before it left (Release)
            BallsReleased released = Release(physicsBall, coloured, out int colouredReleased);

            //THE SHOT PUSHES WHAT IT HIT (#1192), and LAST: the cell was decided before anything moved, the body stands in
            //it and its sockets were built with no error, and the four removals above have taken what they take. The balls
            //the walk found take their shares whether they still hang or were just let go of: a group the shot knocked out
            //leaves along its flight with its share, and does not drop as if nothing had hit it (#1249)
            LastPush = _push.Deliver(_simulation, _physicsBalls, ShotPush.ImpulseOf(shotMass, struckWith, shotKind, PushFactor),
                _pushFeel.MaxKick);

            //Everything the four removals just let go of is LOOSE from here on, and a shot still in the air passes
            //through it (#410; the filter is NarrowPhaseCallbacks'). Marked here because this is the one place a
            //player's shot releases anything; PhysicsWorld.RetireBall clears the mark when the ball is culled.
            for (int i = fallingBefore; i < _fallingBalls.Count; i++)
                _contactEvents.MarkLoose(_fallingBalls[i].BallReference.Handle);

            ReportLanding(physicsBall, coloured, colouredReleased, released);

            //Reported whether or not anything fell: a shot that stuck without completing a group is still a
            //resolved shot, and the streak rule has to hear about it. Taken before the release above could
            //have moved anything, and in world frame — where the cell the ball landed in actually is, since
            //everything downstream of this position is heard or seen at it (the thunk's panning, the award's
            //flight) and none of it may be placed where the cluster merely used to hang.
            //What it was fired as goes with it (#1273): a rainbow ball's landing is answered with a burst of its own, and by
            //here the ball itself is an ordinary one of the colour it took
            BallLanded?.Invoke(new BallLanding(released, restPosition, physicsBall.Type, cell, coloured,
                _thawedCells.Count, _detonations, kind: shotKind, push: LastPush, colouredReleased: colouredReleased, glassGap: _glassGap));

            return true;
        }

        /// <summary>
        /// The shot's arrival in <paramref name="cell"/> (#1007, <see cref="BallArrival"/>): it is drawn squashing against the
        /// balls it joined, rebounding off them and settling, and each of them is drawn giving away from the cell and back, the
        /// one straight ahead of its flight by <see cref="BallArrival.GIVE"/> and those beside or behind it by
        /// <see cref="BallArrival.GIVE_BESIDE"/> of that. A look only, on the drawn balls.
        /// <para>
        /// <b>The squash is along the way into the cluster, not along the flight</b> (<see cref="BallArrival.IntoCluster"/>): a
        /// ball is flattened against what it strikes, and the player watches a shot fly away from the lens, so a squash along the
        /// flight was one along the line of sight and measured as a ball a few pixels wider, while the way into a hanging cluster
        /// is mostly up, across the screen.
        /// </para>
        /// </summary>
        private void ArmArrival(PhysicsBall shot, XZLevel cell, Vector3 restPosition, System.Numerics.Vector3 flight)
        {
            float scale = MathF.Min(ArrivalScale, BallArrival.MAX_SCALE);
            float speed = flight.Length();
            if (scale <= 0f || !(speed > 1e-4f)) return;

            System.Numerics.Vector3 along = flight / speed;
            System.Numerics.Vector3 rest = restPosition.ToNumerics();
            XZLevel size = XZLevel.FromArray(_physicsBalls);

            //The glass is what a ball on the top level struck too: up, by the socket's own direction
            System.Numerics.Vector3 into = cell.Level == size.Level - 1
                ? BallArrival.IntoClusterWeight(System.Numerics.Vector3.UnitY, along) * System.Numerics.Vector3.UnitY
                : System.Numerics.Vector3.Zero;

            Span<XZLevel> neighbours = stackalloc XZLevel[BallsMap.MAX_NEIGHBORS];
            int count = BallsMap.FillNeighboringCells(cell, size, neighbours);

            for (int i = 0; i < count; i++)
            {
                PhysicsBall ball = _physicsBalls[neighbours[i].X, neighbours[i].Z, neighbours[i].Level];
                if (ball == null) continue;

                System.Numerics.Vector3 away = ball.BallReference.Pose.Position - rest;
                float distance = away.Length();
                if (!(distance > 1e-4f)) continue;

                away /= distance;
                into += BallArrival.IntoClusterWeight(away, along) * away;
                ball.StartGive(away * (BallArrival.GIVE * scale * BallArrival.GiveShare(System.Numerics.Vector3.Dot(away, along))));
            }

            shot.StartArrival(BallArrival.IntoCluster(into, along), scale);
        }

        /// <summary>
        /// A wildcard stops being one (#330, <see cref="Land"/>): it takes the colour that completes the most beside
        /// <paramref name="cell"/>, or keeps the one it was showing beside nothing matchable, crossing into it over
        /// <c>ClusterCollector.LOCK_FADE_SECONDS</c> (#437).
        /// </summary>
        private void ResolveWildcard(PhysicsBall physicsBall, XZLevel cell)
        {
            bool joined = _map.TryChooseWildcardColour(cell, out BallType wildcardColour, out int wildcardGroup);

            //THE MOMENT IT STOPS BEING ONE IS THE MOMENT WORTH SEEING (#437). Until here the ball has been
            //visibly, continuously dissolving between colours and never settling, which is the whole of how
            //a wildcard says what it is; the instant it resolves, that motion simply stopped wherever the
            //shared cycle happened to be, and an onlooker could not tell it from any other ball landing.
            //So the ball crosses into its new colour the way every other change of look in this game does
            //— two draws of it partitioning one ball's pixels, the colour it was wearing going out while
            //the colour it has become comes in — over ClusterCollector.LOCK_FADE_SECONDS.
            //
            //The outgoing colour is the Type it arrives with, which the comment above already explains is
            //what the cycle was showing, so this asks WildcardCycle nothing and #330's one clock stays the
            //one clock. Only when the colour actually changes: a wildcard that completes nothing keeps
            //what it had, and crossing a colour with itself draws two identical halves of one ball.
            if (joined && wildcardColour != physicsBall.Type)
            {
                physicsBall.LockFromType = physicsBall.Type;
                physicsBall.LockFadeRemaining = ClusterCollector.LOCK_FADE_SECONDS;
            }

            if (joined) physicsBall.Type = wildcardColour;

            physicsBall.Kind = BallKind.Normal;

            //A rare-event line in the manner of the two below it: a handful a level at most, and it is what
            //says whether the wildcards a level hands out are landing on anything worth completing
            Console.WriteLine(joined
                ? $"[shot] wildcard landed as {physicsBall.Type} (was showing {physicsBall.LockFromType}), group of {wildcardGroup}"
                : $"[shot] wildcard landed beside nothing matchable, kept {physicsBall.Type}");
        }

        /// <summary>
        /// Writes the shot into <paramref name="cell"/> (<see cref="Land"/>): the map, the structure array, the glide and the
        /// body put in the cell (#265), its sockets, and the listening ended. Hands back where the ball comes to rest, and what it
        /// struck with and weighs, read before its velocity is zeroed (#1192).
        /// </summary>
        private Vector3 PutInCell(PhysicsBall physicsBall, XZLevel cell, Vector3 clusterDrift, in QueuedContact contact,
            out System.Numerics.Vector3 struckWith, out float shotMass)
        {
            //Only now is anything written. The cell came back valid, so this cannot land out of bounds or on a
            //live ball — which used to be possible: the old ceiling path filled its out-cell in from the rounded
            //contact BEFORE testing bounds and occupancy, so a refused placement handed back a plausible-looking
            //cell, and testing the cell rather than the returned position indexed the structure array out of
            //bounds (a crash) or overwrote a ball that then stayed in the simulation for ever, untracked,
            //undrawn and unreleasable.
            _map.PutBallAt((byte)cell.X, (byte)cell.Z, (byte)cell.Level, physicsBall.Type);

            //Where the ball will actually come to rest, which is the cell taken up into the frame the cluster is
            //hanging in this instant rather than into the one the level hung the lattice in. The map's own returned
            //position (the raw centred lattice cell) used to be offset and used directly for both of the things
            //below, and both drifted with the ceiling: with the glass eleven steps down (the budget the hand-drawn
            //Colossus.json took it, until #849) that is ~6.6 units, so the glide launched the ball from that far BELOW
            //its own impact and the award was born above
            //the cluster's roof. See ShotPlacement.CellWorldPosition.
            Vector3 restPosition = ShotPlacement.CellWorldPosition(_map, cell, _worldOffset, clusterDrift);

            physicsBall.ArrayPosition = cell;

            _shotBalls.Remove(physicsBall);                                  //not in flight any more
            _physicsBalls[cell.X, cell.Z, cell.Level] = physicsBall;         //part of the structure now

            //What the shot carried into the cluster (#1192), read before the velocity is zeroed below and while the shot
            //still listens: it is handed to the balls round the cell once the landing is done (Push, further down)
            struckWith = StrikeVelocity(contact.EventSource, physicsBall);
            shotMass = ShotMass(physicsBall);

            //Both velocities, not just the linear one: residual spin would drag the constraint anchors that
            //are about to be created around with it
            physicsBall.BallReference.Velocity.Linear = default;
            physicsBall.BallReference.Velocity.Angular = default;

            //The ball is snapped to the nearest free cell rather than to where it hit, so it has to cross up
            //to several diameters to get there. Drawing it gliding in from where it actually hit hides that
            //click without touching the simulation. Armed BEFORE the body is moved below — the glide is the
            //difference between the two, so it has to read the body while it is still at the impact point —
            //and in world frame, which is where the body is: the LIVE one, or the glide is measured against a
            //cell the cluster no longer hangs at and moves the ball the wrong way.
            physicsBall.StartRenderGlide(restPosition.ToNumerics());

            //And then the body itself is PUT in the cell, which it was not until #265. Letting the new
            //constraints drag it across instead looks equivalent and is not, because of what the ceiling
            //socket anchors: the ball's own north pole (local +BALL_RADIUS) against a fixed point under the
            //plate. That pair has TWO solutions — the ball hanging under the anchor, and the ball sitting
            //inverted on top of it — and a ball dragged in from above and to one side settles into the wrong
            //one whenever it has too few neighbours to break the tie. It is a perfectly valid solution, so it
            //is stable, and the body goes to SLEEP there: measured at 1.16 units above its cell, which puts a
            //top-level ball's centre above the plate's own centre. That is #265's "attaches visually outside
            //the ceiling plate", and it stays put because nothing is wrong enough to move it.
            //
            //The same drag-in produced the other half of the report as well. A socket anchored on the ball's
            //surface turns the correcting impulse into a TORQUE, and nothing in this simulation damps angular
            //velocity — PoseIntegratorCallbacks.IntegrateVelocity adds gravity and nothing else — so a ball
            //spun up on the way in keeps spinning: 1-3 rad/s still, fifteen seconds later, never sleeping.
            //
            //Placing the body first makes the constraint error zero at the moment it is created, so there is
            //no impulse, no torque and no second solution to fall into. The orientation is deliberately left
            //alone: a shot has no torque on it in flight, so it arrives near identity, and the measured fix
            //needs no reset — while resetting it would snap the drawn ball's procedural pattern in place.
            physicsBall.BallReference.Pose.Position = restPosition.ToNumerics();

            //The pose history must not straddle that placement: the snapshot taken before this step holds the
            //flight pose, and interpolating between it and the cell (#293) would replay the very drag-in the
            //placement above exists to remove. The glide armed above owns the visual journey instead; the
            //history re-arms on the next step's snapshot.
            physicsBall.ResetPoseHistory();

            //Anchors come from the ideal lattice and are rotated into each body's current local frame, so
            //they are right even after the simulation has been running for a while
            _glassGap = BallsConstraintsBuilder.AttachBallToStructure(physicsBall, _physicsBalls, _map, _simulation, _ceiling.BodyReference,
                _worldOffset.ToNumerics());

            if (LatticeSpring is BepuPhysics.Constraints.SpringSettings lattice)
                LatticeSoftness.ApplyToBall(physicsBall, _physicsBalls.GetLength(2) - 1, _simulation, lattice);

            if (_contactEvents.IsListener(contact.EventSource)) _contactEvents.Unregister(contact.EventSource);

            return restPosition;
        }

        /// <summary>
        /// The connected glass beside <paramref name="cell"/> takes the shot's colour (#325, #344, <see cref="Land"/>), in the map
        /// and on its bodies. Hands back how many balls it coloured, listed in <c>_colouredCells</c>.
        /// </summary>
        private int ColourGlass(PhysicsBall physicsBall, XZLevel cell)
        {
            int coloured = _map.ColourTransparentGroup(cell, physicsBall.Type, _colouredCells);

            for (int i = 0; i < coloured; i++)
            {
                XZLevel at = _colouredCells[i];
                PhysicsBall glass = _physicsBalls[at.X, at.Z, at.Level];

                //The map is the truth about what a ball IS and the physics array is its mirror (#323); both
                //have to move together or the flood fill and the draw would disagree about the same cell for
                //as long as the level lasts.
                if (glass == null) continue;

                glass.Type = physicsBall.Type;
                glass.Kind = BallKind.Normal;
                glass.ColourFadeRemaining = ClusterCollector.COLOUR_FADE_SECONDS;
            }

            return coloured;
        }

        /// <summary>
        /// What the landing takes (<see cref="Land"/>): the match first (the ice thawing inside it, #329), then the zap (#327),
        /// the acid (#328) and the blast (#326), each over what the one before it left, and the order is a ruling. Hands back how
        /// much of the glass the landing coloured the match took (#1302).
        /// </summary>
        private BallsReleased Release(PhysicsBall physicsBall, int coloured, out int colouredReleased)
        {
            BallsReleased released = BallsConstraintsBuilder.ReleaseSameTypeCluster(physicsBall, _physicsBalls,
                _map, _simulation, _fallingBalls, _thawedCells, _detonations);

            //How much of the glass this landing coloured the match took with it (#1302: paid at the falling rate). Read off
            //the cells now, before the zap, the acid or a blast can empty any of them, so it is the match's glass alone
            colouredReleased = 0;
            for (int i = 0; i < coloured; i++)
            {
                XZLevel at = _colouredCells[i];
                if (_physicsBalls[at.X, at.Z, at.Level] == null) colouredReleased++;
            }

            //Then the zap, over whatever the match left standing (#327). ⚠ BEFORE the blast, and the order is
            //a ruling: a blast that ate the zap ball first would silently swallow one of the two effects the
            //player armed with one landing, while a zap can never take a bomb (it only takes MATCHABLE balls,
            //and a bomb's colour is one nothing may read). Wide first, then local, so both always happen.
            if (_triggeredZaps.Count > 0)
                released = released.Plus(BallsConstraintsBuilder.ZapColour(
                    _triggeredZaps, physicsBall.Type, _physicsBalls, _map, _simulation, _fallingBalls,
                    _detonations));

            //Then the acid (#328), still ahead of the blast and on the zap's argument exactly: a blast that ate
            //the acid ball first would silently swallow one of the effects the player armed with one landing,
            //and a blast reaches two cells in every direction while a shaft only ever meets a bomb standing
            //DIRECTLY beneath its acid — so this order swallows less, by a wide margin, than the other one.
            //⚠ What it costs is stated rather than hidden: an armed bomb caught in a shaft is dissolved instead
            //of going off. DetonateBombs re-checks each of its cells and skips the ones that have left, so that
            //is safe rather than merely survivable, and it is the acid's own flavour — it eats what is under it.
            if (_triggeredAcids.Count > 0)
                released = released.Plus(BallsConstraintsBuilder.DissolveAcids(
                    _triggeredAcids, _physicsBalls, _map, _simulation, _fallingBalls, _detonations));

            //Then the blast, over whatever the match left standing - and its own disconnection pass runs
            //inside it, so a hole opened under half the cluster brings that half down as well.
            //⚠ _detonations is NOT emptied here, although #389 first did exactly that: since #396 the three
            //removals above can fire bombs too, and a clear at this point would throw their records away — an
            //orphaned bomb would then go off with no flash and no report. It is emptied once per landing, in
            //CollectArmedSpecials.
            if (_armedBombs.Count > 0)
                released = released.Plus(BallsConstraintsBuilder.DetonateBombs(
                    _armedBombs, _physicsBalls, _map, _simulation, _fallingBalls, _detonations));

            return released;
        }

        /// <summary>
        /// The landing's rare-event lines (<see cref="Land"/>): the glass it coloured (#325), the bombs, zaps and acids it set
        /// off (#326, #396), and the ice it thawed (#329), each only when there was any.
        /// </summary>
        private void ReportLanding(PhysicsBall physicsBall, int coloured, int colouredReleased, BallsReleased released)
        {
            //One line for the whole landing, and only when there was glass in it (#325): a level whose
            //transparent balls are not being coloured says so here instead of being diagnosed from
            //screenshots, and printing the release beside the count is what says whether the colouring
            //COMPLETED anything — which is the shot the kind exists to make worth aiming.
            if (coloured > 0) Console.WriteLine($"[shot] coloured {coloured} transparent ball(s) {physicsBall.Type}"
                + $"; released {released.Matched} matched ({colouredReleased} of them glass), {released.Orphaned} orphaned");

            //The blast's own line, on the same terms and for the same reason (#326): a level whose bombs are
            //not going off says so here rather than being diagnosed from a screenshot. How many WENT OFF beside
            //how many the landing armed is what tells a chain apart from a single big radius — which the armed
            //count alone never could (#389): one landing that sets off a chain of five arms exactly one bomb.
            //⚠ The test is the number of bombs that FIRED and no longer "destroyed > 0" (#396): an orphaned
            //bomb going off inside a region that was already falling destroys nothing, so the old test printed
            //nothing for it. Fired beside armed is what tells a chain from a single radius, which is what the
            //armed count was always for — it does NOT say which of the two indirect triggers reached a bomb,
            //since a blast's radius has chained into one since #326 and the walk only since #396. What says
            //the walk fired one is "fired > 0 with nothing armed", and that is the shape of a match, a zap or
            //a shaft that cut a bomb's last support.
            if (_detonations.Count > 0 || released.Destroyed > 0)
                Console.WriteLine($"[shot] {_armedBombs.Count} bomb(s) armed,"
                + $" {_triggeredZaps.Count} zap(s) and {_triggeredAcids.Count} acid(s) triggered at the landing;"
                + $" {_detonations.Count} bomb(s) fired,"
                + $" destroyed {released.Destroyed}, orphaned {released.Orphaned}");

            //And the ice's own line, on the glass's terms and for its reason (#329): a level whose frozen balls
            //are never thawing says so here rather than being diagnosed from screenshots, and printing the
            //MATCHED count beside it is what tells "the group was too far from the ice" apart from "no group
            //completed at all" — the two ways a level of ice fails to open, which look identical on screen.
            if (_thawedCells.Count > 0) Console.WriteLine($"[shot] thawed {_thawedCells.Count} frozen ball(s)"
                + $" beside a group of {released.Matched}");
        }

        /// <summary>
        /// The velocity a shot struck with: the one its striking step began with, the line the sweep landed it along
        /// (<see cref="TrySweep"/>), and not the body's now, which the solve may have turned. The body's only where no record
        /// stands. Asked while the shot still listens, because only a listener keeps that record.
        /// </summary>
        private System.Numerics.Vector3 StrikeVelocity(CollidableReference shot, PhysicsBall ball) =>
            _contactEvents.TryGetStepStart(shot, out _, out System.Numerics.Vector3 stepVelocity, out _)
                ? stepVelocity : ball.BallReference.Velocity.Linear;

        /// <summary>The shot's own mass, off its body (every round leaves at <see cref="BallsConstraintsBuilder.BALL_MASS"/> today).</summary>
        private static float ShotMass(PhysicsBall ball)
        {
            float inverse = ball.BallReference.LocalInertia.InverseMass;
            return inverse > 0f ? 1f / inverse : 0f;
        }

        /// <summary>
        /// A refused shot's push (#1192): what an inelastic touch hands the ball it met, the shot's velocity along the line
        /// between the two centres, goes to the balls round that ball as a landing's push goes (<see cref="ShotPush"/>), and
        /// the shot keeps only what runs across that line. Taken off the shot here, it slides off the ball instead of the
        /// solver bouncing it off as well, so the cluster takes the blow once, and no more than the shot lost.
        /// </summary>
        /// <param name="shotCentre">Where the shot's centre was when it touched, in world space.</param>
        private ShotPush.Result PushRefused(PhysicsBall hitBall, PhysicsBall shot, Vector3 shotCentre)
        {
            System.Numerics.Vector3 normal = shotCentre.ToNumerics() - hitBall.BallReference.Pose.Position;
            if (normal.LengthSquared() <= 1e-8f) return ShotPush.Result.None;
            normal = System.Numerics.Vector3.Normalize(normal);

            System.Numerics.Vector3 velocity = shot.BallReference.Velocity.Linear;
            float closing = System.Numerics.Vector3.Dot(velocity, normal);
            if (closing >= 0f) return ShotPush.Result.None; //moving away already: nothing to hand over

            System.Numerics.Vector3 lost = normal * closing; //along the line, into the ball it met
            shot.BallReference.Velocity.Linear = velocity - lost;

            return _push.Apply(_simulation, _physicsBalls, hitBall.ArrayPosition,
                ShotPush.ImpulseOf(ShotMass(shot), lost, shot.Kind, PushFactor), maxKick: _pushFeel.MaxKick);
        }

        /// <summary>
        /// A cutter round (<see cref="BallKind.Cutter"/>) has struck a ball of the structure: destroy that ball's storey (#692),
        /// let the disconnection pass bring down what hung on it (<see cref="BallsConstraintsBuilder.CutBall"/>), and report
        /// the landing like any other so the score, the sound and the recount answer it as they answer a blast.
        /// <para>
        /// <b>The cutter is spent in the striking and takes no cell.</b> It is put among the falling balls — the list the
        /// released ones go into — and the Game retires it from there on this very step (#823): it waited for a fall that
        /// only exists when the cut orphaned something, and a cut that orphaned nothing left it wedged in the cluster. It is
        /// marked loose so that a shot behind it passes through. It does not arm the bombs and zaps beside
        /// the struck cell, which a landing does: it occupies no cell for them to be beside, and a bomb it strikes
        /// itself goes off (see <c>CutBall</c>).
        /// </para>
        /// </summary>
        private bool LandCutter(PhysicsBall cutter, PhysicsBall struck, in QueuedContact contact)
        {
            XZLevel cell = struck.ArrayPosition;
            Vector3 world = struck.BallReference.Pose.Position.ToXna();

            _detonations.Clear();

            //Which way it was flying, as the slash is drawn square to it (#767's verdict): the velocity the striking step
            //BEGAN with, the line the sweep landed it along (TrySweep). Asked before the listener goes below, because only a
            //listener keeps that record. Not the body's velocity now, which is after the solve: a contact the solver did make
            //(a shot already overlapping a ball's flank as the step began) has turned it towards the tangent. The body's
            //velocity only where no record stands, and either is read before the nudge below overwrites it
            Vector3 shotDirection = Vector3.Zero;
            System.Numerics.Vector3 flying = _contactEvents.TryGetStepStart(contact.EventSource, out _,
                out System.Numerics.Vector3 stepVelocity, out _) ? stepVelocity : cutter.BallReference.Velocity.Linear;
            if (flying.LengthSquared() > 1e-8f) shotDirection = Vector3.Normalize(flying.ToXna());

            //Not in flight any more, and no longer a listener: the shot is over
            _shotBalls.Remove(cutter);
            if (_contactEvents.IsListener(contact.EventSource)) _contactEvents.Unregister(contact.EventSource);

            //Spent, and dropped: the normal landing zeroes both velocities because its ball becomes part of the lattice, and
            //a cutter left at the speed it struck with (the gun's 200 u/s, softened by a soft contact) would plough on
            //through the hole it made, jolt the cluster behind it or fly up to the glass, for what is left of this step. A nudge down, the size of a
            //released ball's (BallsConstraintsBuilder.LOOSEN_SPEED); the Game retires it once the step is over (#823).
            cutter.BallReference.Velocity.Linear = new System.Numerics.Vector3(0f, -BallsConstraintsBuilder.CUT_DROP_SPEED, 0f);
            cutter.BallReference.Velocity.Angular = default;

            //Put among the falling balls BEFORE the cut, not after it: the drop cinematic's subject is the last
            //`Released.Total` entries of this list (TryBeginDropCinematic), which must be the balls the cut let go
            int fallingBefore = _fallingBalls.Count;
            _fallingBalls.Add(cutter);

            //The strike's push is walked before the cut, as a landing's is before its match (#1249): what the cut lets go of
            //near the struck cell carries its share of the blow away with it, and what still hangs answers it
            _push.Prepare(_physicsBalls, cell);

            //A cutter the gun let go of only strikes the storeys it may cut, but a flight is not the preview: a cluster that swung
            //while it flew can put a ball of the upper half it may not cut in its way. Then it takes that ball alone and not its
            //storey (#692, the review), so a stray flight can never do what the gun refuses - a top storey cut drops the whole
            //cluster on most levels - and the charge still does something.
            BallsReleased released = BallsConstraintsBuilder.IsCutProtected(cell, _map)
                ? BallsConstraintsBuilder.DestroyBall(cell, _physicsBalls, _map, _simulation, _fallingBalls)
                : BallsConstraintsBuilder.CutBall(cell, _physicsBalls, _map, _simulation, _fallingBalls, _detonations);

            for (int i = fallingBefore; i < _fallingBalls.Count; i++)
                _contactEvents.MarkLoose(_fallingBalls[i].BallReference.Handle);

            //And the strike's push is given after the cut (#1192), on the landing's own reasoning: the balls still hanging
            //answer the blow, and what the cut let go of leaves with its share (#1249)
            LastPush = _push.Deliver(_simulation, _physicsBalls,
                ShotPush.ImpulseOf(ShotMass(cutter), flying, BallKind.Cutter, PushFactor), _pushFeel.MaxKick);

            Console.WriteLine($"[shot] cutter struck cell ({cell.X},{cell.Z},{cell.Level}):"
                + $" destroyed {released.Destroyed}, orphaned {released.Orphaned}, {_detonations.Count} bomb(s) fired");

            BallLanded?.Invoke(new BallLanding(released, world, cutter.Type, cell, 0, 0, _detonations, BallKind.Cutter,
                shotDirection, LastPush));

            return true;
        }

        /// <summary>
        /// Fills <see cref="_armedBombs"/> and <see cref="_triggeredZaps"/> with every
        /// <see cref="BallKind.Bomb"/> and <see cref="BallKind.Zap"/> touching <paramref name="cell"/> — the
        /// landing's own neighbours, by the map's neighbour rule and not by a second copy of it, which is the
        /// same discipline <see cref="BallsMap.ColourTransparentGroup"/> keeps for the glass.
        /// <para>
        /// <b>One walk for both</b>, because they share a trigger exactly: what sets either off is a shot
        /// landing in a cell beside it. Two walks would be two chances for the two kinds to drift apart about
        /// what "beside" means, which is the whole reason neither of them counts neighbours itself.
        /// </para>
        /// </summary>
        private void CollectArmedSpecials(XZLevel cell)
        {
            _armedBombs.Clear();
            _triggeredZaps.Clear();
            _triggeredAcids.Clear();

            //Emptied HERE although nothing here fills it (#396): it is the one point every landing passes
            //through before any removal runs, and the four removals below all append to it rather than clear
            //it — a detonation belongs to a landing, not to one of its four steps. Clearing it inside any of
            //them would throw away the bombs an earlier step had already set off. And it has to be emptied on
            //EVERY landing, not only on one that arms a bomb (#389): BallLanding hands this list out, and a
            //landing that set nothing off must not report the previous one's blasts.
            _detonations.Clear();

            StaticBall[,,] cells = _map.GetStaticBallsArray();
            XZLevel size = new(_map.StageSizeX, _map.StageSizeZ, _map.Levels);

            foreach (XZLevel neighbour in BallsMap.GetNeighboringCells(cell, size))
            {
                StaticBall ball = cells[neighbour.X, neighbour.Z, neighbour.Level];
                if (ball == null) continue;

                if (ball.Kind == BallKind.Bomb) _armedBombs.Add(neighbour);
                else if (ball.Kind == BallKind.Zap) _triggeredZaps.Add(neighbour);
                else if (ball.Kind == BallKind.Acid) _triggeredAcids.Add(neighbour);
            }
        }

        /// <summary>
        /// The ball in flight with this body, or null. An indexed walk rather than LINQ: this is a gameplay
        /// path, and the list holds at most a handful of balls.
        /// </summary>
        private PhysicsBall FindShotBall(BodyHandle handle)
        {
            for (int i = 0; i < _shotBalls.Count; i++)
                if (_shotBalls[i].BallReference.Handle.Value == handle.Value) return _shotBalls[i];

            return null;
        }

        private bool TryFindStructureBall(BodyHandle handle, out PhysicsBall ball)
        {
            ball = null;
            if (_physicsBalls == null) return false;

            XZLevel size = XZLevel.FromArray(_physicsBalls);

            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        PhysicsBall candidate = _physicsBalls[x, z, level];
                        if (candidate == null || candidate.BallReference.Handle.Value != handle.Value) continue;

                        ball = candidate;
                        return true;
                    }

            return false;
        }

    }
}
