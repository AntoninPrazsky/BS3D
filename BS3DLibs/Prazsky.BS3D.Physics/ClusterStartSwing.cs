using BepuPhysics;
using BepuPhysics.Constraints;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// <b>The cluster springs from the glass when a level starts, and this is what makes it visible</b> (#617). The
    /// owner's note: <i>"I like how, when a new level starts, the map swings, as if it were springing from the
    /// ceiling before it settles — you can see we use a physics simulation. Emphasise it."</i>
    /// <para>
    /// <b>What that motion is.</b> The lattice is built a unit under where it hangs (the ceiling socket rests a
    /// diameter under the plate), so the first steps pull the whole cluster up into its seat. Measured over the
    /// shipped pack with the level's own hang (a scratch probe doing what <c>Tools/LevelGen/SagProbe</c> does): a
    /// dense block — One, and Colossus while it was hand-drawn (until #849) — made that move in under a quarter of a
    /// second and stopped dead, because the sockets are critically damped at 15 Hz and a dense lattice is effectively
    /// one rigid body; a strand — Pendant, Crane — went on swaying by its own weight for seconds. So what the owner
    /// saw was mostly the strands, and a snap on everything else.
    /// </para>
    /// <para>
    /// <b>The lever is the sockets to the glass, and only those.</b> Softening every socket was tried first and
    /// is wrong: a strand is a chain of them in series, and at 4 Hz Pendant and Amphora sagged eight to thirteen
    /// units, far through the line, while that dense Colossus barely moved. Under-damping them alone at 15 Hz changed
    /// nothing measurable on a dense block. The top row's sockets carry the whole cluster, so softening just them is a
    /// bungee on the block — the lattice stays as stiff as it is and the cluster rises, overshoots and settles on
    /// them. <b>Their frequency is solved per level from the load each carries</b>, because that runs tenfold
    /// across the pack (Prism about 2.4 balls a socket, Amphora 25, Saturn 42): a spring of angular frequency
    /// ω stretches g·L/ω² under L balls, so asking every level for the same <see cref="TARGET_STRETCH"/> gives
    /// every level a swing of the same size rather than a wobble on one and a collapse on another.
    /// </para>
    /// <para>
    /// <b>⚠ A piece hung to one side of its own weight tips instead of stretching</b> (#1389), and the load says nothing
    /// about it: soft sockets give under one edge, the whole piece leans over them, and its far end swings as a
    /// pendulum that nothing damps. Whirligig's four sails (12 sockets for 150 balls each, the weight 4.1 off the middle of
    /// what holds it) went 3.9 from their rest and were still 1.6 off it after eight seconds, where the sockets left stiff
    /// gave 1.0 and 0.5: the owner saw a map that "bends to and fro as if the physics had a problem with the shape". So each
    /// piece's lean is worked out before it is let go (<see cref="Piece.Tip"/>) and the sockets of one that would take
    /// a ball farther than <see cref="TIP_LIMIT"/> are kept as much stiffer as that takes; every other piece springs as before.
    /// </para>
    /// <para>
    /// <b>Measured when it came in (#617), on the 130 levels of then, the first four seconds</b>: no level dipped
    /// under the line (none did before); the tightest start clearance went from 1.71 above the line to 1.20, on a
    /// picture wall the pack no longer carries (#736 rebuilt the Silhouettes), so it is the size of the change and
    /// not today's tightest level; the cluster's mean distance from its rest pose two seconds in, median over the
    /// pack, went from 0.02 to 0.07 — a dense block now rebounds once or twice and settles by about 1.5 s where it
    /// stopped at 0.25 s. The resting pose is the same by construction: the sockets are handed back their own
    /// <see cref="BallsConstraintsBuilder.SPRING_SETTINGS"/>.
    /// </para>
    /// <para>
    /// <b>A pure function of simulated time</b>, advanced by <see cref="PhysicsWorld.Step"/> on the fixed step, so
    /// it is the same motion at any refresh rate; and <b>in the world rather than in the Game</b>, so every
    /// caller that hangs a level hangs it the same way — the Game, the Testbed and the sag gate, which would
    /// otherwise be measuring a start the game no longer has (#301/#302). The Game begins it when it lets the cluster
    /// go, which on a chapter's first level waits for the establishing tour's last leg, the world held unstepped and the
    /// cluster as built until then (#690, #1283) — so it is seen on every start and every Retry.
    /// </para>
    /// </summary>
    public sealed class ClusterStartSwing
    {
        /// <summary>
        /// How far the glass's sockets stretch under their load while soft, in world units — what sizes their
        /// frequency per level. 0.4 was tried too: bigger, and Amphora swung 3.2 units; this is the gentler one.
        /// </summary>
        public const float TARGET_STRETCH = 0.25f;

        /// <summary>
        /// The farthest a piece's lean on its softened sockets may take any ball of it, in world units, beyond where the
        /// sockets as built would let it lean. The spring moves a dense block about half a unit past its rest at the first
        /// rebound, and this keeps a leaning piece's far end near that. It stands just over the 0.44 of Pennant, the game's first
        /// level, whose sheet sways as the owner liked it. It holds few of the campaign's levels, and two of them far:
        /// Whirligig from 2.9 and Lean from 2.4, the others from 0.9 or less. With it Whirligig's sails go 1.7 from their rest
        /// where they went 3.9, and after four seconds 1.2 where it was 2.7.
        /// </summary>
        public const float TIP_LIMIT = 0.45f;

        /// <summary>The soft sockets' damping ratio: well under critical, so the block rebounds instead of stopping.</summary>
        public const float DAMPING_RATIO = 0.2f;

        /// <summary>How long the sockets stay soft before they start to stiffen.</summary>
        public const float HOLD_SECONDS = 0.8f;

        /// <summary>
        /// How long they take to stiffen back to <see cref="BallsConstraintsBuilder.SPRING_SETTINGS"/> — an ease and
        /// not a switch, since a sudden return to 15 Hz while the block is still moving would snap it to rest.
        /// </summary>
        public const float EASE_SECONDS = 1.0f;

        private readonly ConstraintHandle[] _sockets;
        private readonly float _softFrequency;

        //What each socket starts at: _softFrequency, or stiffer on a piece that would tip (TIP_LIMIT)
        private readonly float[] _frequencies;
        private float _clock;

        /// <summary>Whether the sockets have been handed back their own settings.</summary>
        public bool Finished { get; private set; }

        /// <summary>The frequency the level's load asks the glass's sockets to be softened to, for the <c>[swing]</c> line.</summary>
        public float SoftFrequency => _softFrequency;

        /// <summary>How many pieces of the cluster would have tipped too far at that and are held stiffer (<see cref="TIP_LIMIT"/>).</summary>
        public int HeldPieces { get; private init; }

        /// <summary>The stiffest any piece's sockets start at: <see cref="SoftFrequency"/> when none is held.</summary>
        public float StiffestFrequency { get; private init; }

        /// <summary>How many sockets hold the cluster to the glass.</summary>
        public int SocketCount => _sockets.Length;

        //The top-level ball each socket belongs to, beside it: what Apply checks a handle against (see there)
        private readonly BodyHandle[] _owners;

        private ClusterStartSwing(ConstraintHandle[] sockets, BodyHandle[] owners, float[] frequencies, float softFrequency)
        {
            _sockets = sockets;
            _owners = owners;
            _frequencies = frequencies;
            _softFrequency = softFrequency;
        }

        /// <summary>
        /// Softens the sockets a freshly built cluster hangs from the glass by — the top level's
        /// <see cref="PhysicsBall.HandlesTop"/>, which on that level hold nothing else. Null when there is nothing
        /// to soften (an empty field, or one that hangs from nothing).
        /// </summary>
        internal static ClusterStartSwing Begin(Simulation simulation, PhysicsBall[,,] balls)
        {
            List<ConstraintHandle> sockets = new();
            List<BodyHandle> owners = new();
            int top = balls.GetLength(2) - 1;
            float mass = 0f;

            for (int x = 0; x < balls.GetLength(0); x++)
                for (int z = 0; z < balls.GetLength(1); z++)
                {
                    if (top >= 0 && balls[x, z, top] != null)
                    {
                        int before = sockets.Count;
                        balls[x, z, top].HandlesTop.CollectStored(sockets);
                        for (int i = before; i < sockets.Count; i++) owners.Add(balls[x, z, top].BallReference.Handle);
                    }

                    for (int l = 0; l <= top; l++)
                    {
                        PhysicsBall ball = balls[x, z, l];
                        if (ball == null) continue;

                        //By mass and not by count: a heavy ball (#333) is twelve of the others on the glass
                        float inverse = ball.BallReference.LocalInertia.InverseMass;
                        if (inverse > 0f) mass += 1f / inverse;
                    }
                }

            if (sockets.Count == 0 || mass <= 0f) return null;

            float load = mass / BallsConstraintsBuilder.BALL_MASS / sockets.Count;
            float omega = MathF.Sqrt(MathF.Abs(Prazsky.Core.Tools.Constants.EARTH_GRAVITY) * load / TARGET_STRETCH);
            float frequency = MathF.Min(BallsConstraintsBuilder.SPRING_SETTINGS.Frequency, omega / (2f * MathF.PI));

            //And a piece that would lean over its sockets keeps them stiffer
            Dictionary<BodyHandle, float> held = new();
            int heldPieces = 0;
            float stiffest = frequency;
            foreach (Piece piece in Piece.Of(balls))
            {
                float own = piece.FrequencyWithin(TIP_LIMIT, frequency);
                if (own <= frequency) continue;

                heldPieces++;
                stiffest = MathF.Max(stiffest, own);
                foreach (BodyHandle anchor in piece.Anchors) held[anchor] = own;
            }

            float[] frequencies = new float[sockets.Count];
            for (int i = 0; i < frequencies.Length; i++) frequencies[i] = held.TryGetValue(owners[i], out float own) ? own : frequency;

            ClusterStartSwing swing = new(sockets.ToArray(), owners.ToArray(), frequencies, frequency) { HeldPieces = heldPieces, StiffestFrequency = stiffest };
            swing.Apply(simulation, 0f);
            return swing;
        }

        /// <summary>
        /// One step of the ease: nothing while the sockets hold soft, then their frequency climbs geometrically
        /// and their damping linearly back to the builder's own, smoothstepped over <see cref="EASE_SECONDS"/>.
        /// </summary>
        internal void Advance(Simulation simulation, float dt)
        {
            if (Finished) return;

            _clock += dt;
            if (_clock < HOLD_SECONDS) return;

            float k = Math.Clamp((_clock - HOLD_SECONDS) / EASE_SECONDS, 0f, 1f);
            k = k * k * (3f - 2f * k);

            Apply(simulation, k);
            if (k >= 1f) Finished = true;
        }

        /// <summary>Whether <paramref name="owner"/> still exists and still takes part in <paramref name="socket"/>.</summary>
        private static bool Owns(Simulation simulation, BodyHandle owner, ConstraintHandle socket)
        {
            if (!simulation.Bodies.BodyExists(owner)) return false;

            ref var constraints = ref simulation.Bodies[owner].Constraints;
            for (int i = 0; i < constraints.Count; i++)
                if (constraints[i].ConnectingConstraintHandle.Value == socket.Value) return true;

            return false;
        }

        /// <summary>
        /// Re-describes each socket in place with new spring settings, its anchors untouched. A socket a shot has
        /// already cut in the first two seconds is skipped — its handle may even have been reused by a new one,
        /// which is why the type is checked and not only the existence, and then whether the socket is still its
        /// ball's (<see cref="Owns"/>): a handle another pair's socket has taken is left alone.
        /// </summary>
        /// <param name="k">How far back to the builder's own spring: 0 as soft as it starts, 1 the builder's exactly.</param>
        private void Apply(Simulation simulation, float k)
        {
            SpringSettings rest = BallsConstraintsBuilder.SPRING_SETTINGS;
            float damping = DAMPING_RATIO + (rest.DampingRatio - DAMPING_RATIO) * k;
            Solver solver = simulation.Solver;

            for (int i = 0; i < _sockets.Length; i++)
            {
                ConstraintHandle handle = _sockets[i];
                if (!solver.ConstraintExists(handle)) continue;
                if (solver.HandleToConstraint[handle.Value].TypeId != BallSocket.ConstraintTypeId) continue;

                //⚠ AND STILL THIS BALL'S (#690's review). Bepu hands a freed handle to the next constraint made, so a match in
                //the swing's two seconds that releases a top-level ball can put the next landing's ball-to-ball socket on its
                //anchor's handle - and this would soften that socket and then hand it the builder's spring, a stiff knot in a
                //lattice LatticeSoftness had softened. Harmless while every socket was the builder's; not since #690.
                if (!Owns(simulation, _owners[i], handle)) continue;

                solver.GetDescription(handle, out BallSocket socket);
                socket.SpringSettings = k >= 1f ? rest
                    : new SpringSettings(_frequencies[i] * MathF.Pow(rest.Frequency / _frequencies[i], k), damping);
                solver.ApplyDescription(handle, socket);
            }
        }

        /// <summary>
        /// One piece of the cluster: balls joined to each other and to nothing else, with the top-level ones it hangs by. Taken as
        /// rigid, which a dense piece nearly is, it says how far it would lean on sockets of a given spring.
        /// </summary>
        internal sealed class Piece
        {
            private readonly List<Vector3> _arms = new();     //each ball from the middle of the anchors
            private readonly List<BodyHandle> _anchors = new();
            private float _xx, _zz, _xz;                      //the anchors' spread about their middle: Σz², Σx², -Σxz
            private Vector3 _centre;                          //the centre of mass from there
            private float _load;                              //the piece's mass, in balls

            /// <summary>The top-level balls it hangs from the glass by.</summary>
            public IReadOnlyList<BodyHandle> Anchors => _anchors;

            /// <summary>How many balls it is.</summary>
            public int Count => _arms.Count;

            /// <summary>The pieces of a cluster as it was built, those that hang from the glass.</summary>
            public static List<Piece> Of(PhysicsBall[,,] balls)
            {
                XZLevel size = XZLevel.FromArray(balls);
                int top = size.Level - 1;
                bool[,,] seen = new bool[size.X, size.Z, size.Level];
                Queue<XZLevel> toVisit = new();
                List<Piece> pieces = new();

                //From the glass down: a piece that touches it nowhere is not hung, and nothing here holds it
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        if (balls[x, z, top] == null || seen[x, z, top]) continue;

                        List<PhysicsBall> members = new();
                        seen[x, z, top] = true;
                        toVisit.Enqueue(new XZLevel(x, z, top));
                        while (toVisit.Count > 0)
                        {
                            XZLevel cell = toVisit.Dequeue();
                            members.Add(balls[cell.X, cell.Z, cell.Level]);
                            foreach (XZLevel next in BallsMap.GetNeighboringCells(cell, size))
                            {
                                if (balls[next.X, next.Z, next.Level] == null || seen[next.X, next.Z, next.Level]) continue;
                                seen[next.X, next.Z, next.Level] = true;
                                toVisit.Enqueue(next);
                            }
                        }

                        pieces.Add(new Piece(members, top));
                    }

                return pieces;
            }

            private Piece(List<PhysicsBall> members, int top)
            {
                Vector3 middle = Vector3.Zero;
                foreach (PhysicsBall ball in members)
                    if (ball.ArrayPosition.Level == top)
                    {
                        middle += ball.BallReference.Pose.Position;
                        _anchors.Add(ball.BallReference.Handle);
                    }
                middle /= _anchors.Count;

                foreach (PhysicsBall ball in members)
                {
                    Vector3 arm = ball.BallReference.Pose.Position - middle;
                    _arms.Add(arm);

                    float balls = 1f / (ball.BallReference.LocalInertia.InverseMass * BallsConstraintsBuilder.BALL_MASS);
                    _load += balls;
                    _centre += arm * balls;

                    if (ball.ArrayPosition.Level != top) continue;
                    _xx += arm.Z * arm.Z;
                    _zz += arm.X * arm.X;
                    _xz -= arm.X * arm.Z;
                }
                _centre /= _load;
            }

            /// <summary>
            /// How far the piece's lean takes its farthest ball on glass sockets of <paramref name="frequency"/>, beyond where it
            /// leans on the builder's own, in world units. The weight turns the piece about the middle of its anchors; the sockets'
            /// spread and the weight itself, hanging under them, turn it back. A piece on one ball leans the same on any spring (it
            /// hangs as a plumb line does), so its answer is 0.
            /// </summary>
            public float Tip(float frequency)
            {
                Vector2 soft = Lean(frequency), stiff = Lean(BallsConstraintsBuilder.SPRING_SETTINGS.Frequency);
                float x = soft.X - stiff.X, z = soft.Y - stiff.Y, far = 0f;
                foreach (Vector3 arm in _arms)
                    far = MathF.Max(far, new Vector3(-z * arm.Y, z * arm.X - x * arm.Z, x * arm.Y).LengthSquared());
                return MathF.Sqrt(far);
            }

            //The turn about x and about z, small angles: (ω²·spread + g·load·depth)·turn = g·load·offset. The anchors share a
            //course, so nothing turns it about the vertical
            private Vector2 Lean(float frequency)
            {
                float omega = 2f * MathF.PI * frequency, spring = omega * omega;
                float weight = MathF.Abs(Prazsky.Core.Tools.Constants.EARTH_GRAVITY) * _load, hang = MathF.Max(0f, -_centre.Y) * weight;
                float xx = spring * _xx + hang, zz = spring * _zz + hang, xz = spring * _xz;
                float determinant = xx * zz - xz * xz;
                if (determinant <= 0f) return Vector2.Zero;

                float turnX = weight * _centre.Z, turnZ = -weight * _centre.X;
                return new Vector2((turnX * zz - turnZ * xz) / determinant, (turnZ * xx - turnX * xz) / determinant);
            }

            /// <summary>
            /// The softest spring from <paramref name="soft"/> up at which <see cref="Tip"/> stays within
            /// <paramref name="limit"/>. The builder's own always does, so there is one.
            /// </summary>
            public float FrequencyWithin(float limit, float soft)
            {
                if (Tip(soft) <= limit) return soft;

                float low = soft, high = BallsConstraintsBuilder.SPRING_SETTINGS.Frequency;
                for (int i = 0; i < 16; i++)
                {
                    float middle = (low + high) / 2f;
                    if (Tip(middle) > limit) low = middle;
                    else high = middle;
                }
                return high;
            }
        }
    }
}
