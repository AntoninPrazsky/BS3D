using BepuPhysics;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// The one walk over a simulated cluster that turns it into ball instances: every hanging ball, every shot
    /// in flight and every released ball on its way down, each read off its own body's pose, shaded by what is
    /// packed around it, and offset by whatever is left of its arrival glide and its arrival (#1007). It stood in both playing
    /// executables — the Testbed's <c>CollectBallInstances</c> and the Game's — until #76.
    /// <para>
    /// <b>Its whole reason for existing is that each ball must be visited exactly once per frame.</b> This walk
    /// does not only read state, it <i>advances</i> pieces of it on the ball itself: the occlusion ease, the arrival,
    /// the attach glide and (through the injected hook) the ripple. Visit a ball twice and all of them run at
    /// double speed while the drawn frame looks perfectly correct; miss it and all of them freeze. Neither fails
    /// loudly, so the loops are in here rather than in each caller's <c>Draw</c>, and
    /// <see cref="BallRenderSet.BeginFrame"/> refuses to open a second frame before the first has been drawn.
    /// See the remarks there.
    /// </para>
    /// <para>
    /// <b>Why the occlusion is re-derived for every ball every frame</b> rather than for a new arrival alone: a
    /// ball that attaches also boxes in each neighbour it arrived next to, and a matched group that lets go
    /// opens up every ball that was touching it. It is the neighbours' shading that changes most visibly, and
    /// tracking which of them to touch is a harder question than asking the grid.
    /// </para>
    /// <para>
    /// <b>What deliberately stayed with the callers.</b> The <i>ripple</i>: whether there is one at all, where
    /// a wave starts, how far it carries and what colour it is are questions about a cluster and its rules, and
    /// only the Game asks them — so what arrives here is one hook that advances one ball's flare and answers how
    /// brightly it burns, handed over <b>once</b> at construction rather than per frame (a method group written
    /// at a per-frame call site builds a fresh delegate every time it is evaluated, and this one would be
    /// evaluated on the draw path). The <i>magazine</i>: its queue goes into the same open frame through
    /// <see cref="BallDrawFrame.Add"/>, but the Testbed draws a plain queue and the Game cross-fades transmuted
    /// colours, so the loop over the bore is each caller's. And the <i>free lists</i> are passed in rather than
    /// owned, because what puts a ball into them — a shot fired, a group released, a pile culled — is the
    /// caller's own game.
    /// </para>
    /// </summary>
    public sealed class ClusterCollector
    {
        //The burial field this walk reads (#303): how many shells stand between each cell and open air,
        //recomputed from the grid once per frame before the per-ball loop — the same cadence, and for the
        //same reason, as the occlusion count itself (see the class remarks). The static-map walk's twin
        //lives on BallRenderSet for BallDrawFrame.AddMap.
        private readonly AirDepthField _airDepth = new();

        /// <summary>
        /// Time constant of the occlusion easing, in seconds (roughly three times this to arrive). The occlusion
        /// is computed from the grid, which changes in a single step — a ball is released, another one attaches —
        /// while the balls involved have not moved yet, so without the easing they would pop brighter (a released
        /// ball and the neighbours it leaves behind) or darker (an attached ball and the neighbours it joins) a
        /// whole frame before anything visibly happened. Most visible when a matched group lets go and every ball
        /// around the new hole brightens at once.
        /// </summary>
        private const float OCCLUSION_EASE_SECONDS = 1f;

        /// <summary>
        /// Time constant of the glide a freshly attached ball is drawn with. A landed ball is snapped to the
        /// nearest free cell rather than to where it hit, so its body crosses up to several diameters the
        /// instant it lands; drawing it gliding in from where it actually hit turns that click into a
        /// movement, and costs the simulation nothing.
        /// </summary>
        private const float ATTACH_GLIDE_SECONDS = 0.08f;

        //Offset below which the glide is dropped and the ball drawn on its body exactly: a twentieth of a ball
        //radius, which is under a pixel at any distance the ball is drawn from. Squared once, because what is
        //compared is a squared length.
        private const float ATTACH_GLIDE_SETTLED = 0.025f;

        private const float ATTACH_GLIDE_SETTLED_SQUARED = ATTACH_GLIDE_SETTLED * ATTACH_GLIDE_SETTLED;

        /// <summary>
        /// How long a transparent ball is drawn crossing from clear glass to its new colour (#325). Long enough
        /// that the change is a thing the eye follows rather than a swap between two frames, and short enough
        /// to be over before the group it may have completed has finished falling - a ball still visibly
        /// becoming red while red balls rain past it reads as two events rather than one. The magazine's own
        /// transmute cross-fade is the pattern and its neighbour in length.
        /// <para>
        /// Public because the crossing is <b>armed</b> where the colouring happens (the contact handler) and
        /// <b>spent</b> here, and one figure in two places would be one figure until somebody tuned it.
        /// </para>
        /// </summary>
        public const float COLOUR_FADE_SECONDS = 0.35f;

        /// <summary>
        /// How long a wildcard is drawn crossing from the colour it was wearing into the colour it locked
        /// into on landing (#437). Half again as long as <see cref="COLOUR_FADE_SECONDS"/>, and the reason is
        /// what the two crossings have to overcome: the glass one starts from a look nothing else in the
        /// frame has - clear - so it is legible the moment it begins, while this one starts and ends on an
        /// ordinary ball of an ordinary colour, so what the eye has to catch is a colour travelling rather
        /// than a material changing.
        /// <para>
        /// Still under half a second, because it is competing with the very group it may have just completed:
        /// a ball still visibly becoming blue while blue balls rain past it reads as two events rather than
        /// one, which is <see cref="COLOUR_FADE_SECONDS"/>'s own argument and binds here too.
        /// </para>
        /// <para>
        /// Public for its neighbour's reason: the crossing is <b>armed</b> in the contact handler and
        /// <b>spent</b> here, and one figure in two places would be one figure until somebody tuned it.
        /// </para>
        /// </summary>
        public const float LOCK_FADE_SECONDS = 0.5f;

        /// <summary>
        /// How slowly a released ball has to be moving to count as standing still, in world units a second
        /// (#342). Well under the speed a ball rolling down the island's dish keeps, and well over the jitter
        /// a solver leaves in a body that is resting on its neighbours.
        /// </summary>
        public const float DEAD_WEIGHT_SPEED = 0.35f;

        /// <summary>
        /// How long it has to hold that still before the mark begins. It is the difference between a group
        /// that has <b>stopped</b> and one that is merely slow at the top of its fall, and it is deliberately
        /// long enough that a released group on its way to the drain never flashes it.
        /// </summary>
        public const float DEAD_WEIGHT_HOLD_SECONDS = 0.6f;

        /// <summary>
        /// How long the ease into the dead look takes once it has started, and how long the way back takes
        /// if the ball moves again. Eased for the reason the magazine's transmute is: a ball switching between
        /// two looks on one frame reads as a glitch rather than as a state (#342 asks for exactly this; since #620 the
        /// look is the dither dissolve turned up to <c>BallRenderSet.DEAD_DISSOLVE</c> over this ramp).
        /// </summary>
        public const float DEAD_WEIGHT_FADE_SECONDS = 0.55f;

        private readonly Func<PhysicsBall, float, float> _advanceRipple;

        /// <param name="advanceRipple">Advances one ball's flare by the frame's elapsed seconds and answers how
        /// brightly it is burning, 0 at rest — the Game hands over <see cref="ClusterRipple.Advance"/>. Null for a
        /// caller with no ripple (the Testbed), and the test for that is <b>per ball</b>: it sits in the per-ball path, so a null hook
        /// costs one branch on a readonly field per ball — perfectly predicted, and measured against nothing
        /// because there is nothing here to measure. Hoisting it out of the walk would mean either duplicating
        /// the three loops or passing a flag down them, and BestPractices.md §9 is explicit that an inefficiency
        /// has to clear measured impact against regression risk before it is worth that. Handed over at
        /// construction rather than per call, for the reason the class remarks give — which <i>is</i> about
        /// allocation, and is the part that mattered.</param>
        public ClusterCollector(Func<PhysicsBall, float, float> advanceRipple = null) => _advanceRipple = advanceRipple;

        /// <summary>
        /// Walks the whole simulated population into <paramref name="frame"/>'s buckets, advancing each ball's
        /// eased shading, its arrival glide and its ripple as it goes — exactly once each.
        /// </summary>
        /// <param name="frame">This frame's open collection, from <see cref="BallRenderSet.BeginFrame"/>. Taken
        /// as <c>in</c> so the caller can add its own magazine balls to the same frame afterwards.</param>
        /// <param name="elapsedSeconds">The frame's own elapsed time. Both eases are framed in seconds, so
        /// neither changes with the frame rate, and both are correct at zero: a frame that took no time advances
        /// nothing. <b>The draw clock, not the simulation's step</b> — a paused simulation still eases its
        /// shading and still slides a landing ball home, because both are purely about what is on screen.</param>
        /// <param name="cluster">The hanging structure, or null before one is built.</param>
        /// <param name="shot">Balls in flight, or null. A free-flying ball has nothing packed around it, so it
        /// eases towards <see cref="PhysicsBall.UNOCCLUDED"/> — a shot one never had anything around it, and the
        /// easing is what keeps it that way rather than snapping it there.</param>
        /// <param name="falling">Released balls on their way down, or null. They advance their ripple too: a
        /// group cut loose while the wave was passing through it keeps glowing on its way down rather than
        /// snapping dark the instant it stops being cluster.</param>
        /// <param name="interpolationAlpha">How far the caller's physics accumulator has got towards its next
        /// fixed step, 0..1 — the render interpolation factor of #293. The default 1 draws every ball on its
        /// live body pose, which is the Testbed's whole behaviour (its one variable step per frame leaves no
        /// gap to interpolate across); the Game passes its accumulator fraction, so a world stepping less than
        /// once per rendered frame — a slow motion above all — still moves every frame
        /// instead of standing and jumping. Balls with no snapshot yet draw live whatever this says.</param>
        /// <param name="shutterSeconds">How much simulated time the motion blur's shutter covers this frame (#402):
        /// <c>MotionBlur.SHUTTER_SECONDS</c> times however fast the world is running — scaled down under a slow-motion
        /// cinematic, zero while the simulation is not stepping — so a ball's smear is the distance it really covers on
        /// screen. Zero, the default, records no motion and keeps the shot's velocity <b>stretch</b>, which is the
        /// stand-in for motion blur a caller without it still draws; above zero the stretch is dropped, since the blur
        /// is the real thing and the two together would double the smear.</param>
        /// <returns>How many bodies were visited — the count the Testbed reports against the number of instances
        /// drawn, the two differing by the magazine preview and not by any cull.</returns>
        public int Collect(in BallDrawFrame frame, float elapsedSeconds, PhysicsBall[,,] cluster,
            List<PhysicsBall> shot, List<PhysicsBall> falling, float interpolationAlpha = 1f,
            float deadWeightAboveY = float.MaxValue, float shutterSeconds = 0f)
        {
            _shutterSeconds = shutterSeconds;

            //How far towards its target each ball's occlusion moves this frame, and how much of a ball's arrival
            //offset SURVIVES it. Both exponential and framed in seconds, so neither changes with the frame rate
            //(the same idiom as Magazine.Slide and SkyLightRig.StepOvercast), and both are already right at
            //elapsed == 0 - exp(0) is 1, so nothing eases and nothing decays - which is why neither needs the
            //special case the two copies carried. The Game's linear ramp and its "snap to the target on a
            //zero-length frame" were the pair being replaced here.
            float ease = 1f - MathF.Exp(-elapsedSeconds / OCCLUSION_EASE_SECONDS);
            float glideRetained = MathF.Exp(-elapsedSeconds / ATTACH_GLIDE_SECONDS);

            int visited = 0;

            if (cluster != null)
            {
                //Hoisted: the array's dimensions do not change, and this is the innermost loop in the frame
                XZLevel size = XZLevel.FromArray(cluster);

                //Burial first, in one BFS over the whole grid (#303) — the per-ball loop then reads each
                //cell's depth out of the finished field. Measured: 117 µs a call on a 1,789-cell blob
                //(denser than the 959-ball stress level), and the pinned FPS run on that level read the
                //same median before and after (48.8 → 48.7 at high/nocap/1600×900 on the reference APU) —
                //noise against the walk it precedes.
                _airDepth.Compute(cluster, size);

                for (int level = 0; level < size.Level; level++)
                    for (int x = 0; x < size.X; x++)
                        for (int z = 0; z < size.Z; z++)
                        {
                            PhysicsBall ball = cluster[x, z, level];
                            if (ball == null) continue;

                            //The cell is taken from the loop and not from ball.ArrayPosition: the ball IS at
                            //(x, z, level), so the indices are the truth and no field has to be in step for the
                            //shading to be read off the right cell. XZLevel is a struct, so this allocates
                            //nothing 3000 times a frame.
                            //
                            //The ceiling plate deliberately does NOT occlude: it is translucent glass, so it
                            //lets the light through (what keeps a released ball from flashing brighter is the
                            //occlusion easing, not this).
                            int occluders = BallsMap.CountOccupiedNeighbors(cluster, new XZLevel(x, z, level), size,
                                out Vector3 occluderDirectionSum);

                            //OcclusionTarget is what divides the direction sum by the occluder maximum, and it
                            //is the only thing that can build this vector at all - see BallRenderSet's remarks
                            //on what handing it over raw did to the cluster's look.
                            Collect(frame, ball,
                                BallRenderSet.OcclusionTarget(occluders, occluderDirectionSum,
                                    _airDepth.DepthAt(x, z, level)),
                                ease, glideRetained, elapsedSeconds, interpolationAlpha);

                            visited++;
                        }
            }

            //Indexed rather than foreach: these are List<T> on a per-frame path
            //A shot's vanish is zero until it lies on the scenery, one too many there (#1343, SceneryLitter): read here
            //and not advanced, for the reason the released balls' is below
            if (shot != null)
                for (int i = 0; i < shot.Count; i++)
                {
                    Collect(frame, shot[i], BallRenderSet.UNOCCLUDED, ease, glideRetained, elapsedSeconds,
                        interpolationAlpha, stretched: true, vanish: shot[i].Vanish);
                    visited++;
                }

            //The released balls, and the only population that can be DEAD WEIGHT (#342): a ball still in the
            //lattice is by definition connected, and one in flight is a shot. Both of those pass 0 below.
            if (falling != null)
                for (int i = 0; i < falling.Count; i++)
                {
                    //⚠ AND THE ONLY POPULATION THAT MUST NOT BREATHE (#473). The heartbeat is what says a ball
                    //is part of the hanging map — the owner's report was that released balls "keep playing that
                    //blinking effect" on the way down, which reads as the cluster still owning what it has just
                    //let go of. It is #252's rule one place over: the rounds in the magazine do not breathe
                    //either, for the same reason and by the same mechanism (the still plane).
                    //And the population that GOES (#1191; a shot only once it lies on the scenery, above): its last
                    //dissolve is read here and not advanced, since it ends a body and so runs on the world's clock in
                    //the caller's cull (LooseBallTimeout.Advance); zero for every ball of a caller with no timeout, the
                    //Testbed's.
                    Collect(frame, falling[i], BallRenderSet.UNOCCLUDED, ease, glideRetained, elapsedSeconds,
                        interpolationAlpha, AdvanceDeadWeight(falling[i], elapsedSeconds, deadWeightAboveY),
                        released: true, vanish: falling[i].Vanish);
                    visited++;
                }

            return visited;
        }

        //This frame's shutter, held for the per-ball Collect below rather than threaded through its long signature
        private float _shutterSeconds;

        //One ball, drawn from its body: where the pose puts it — read between the last step and the live one
        //by the caller's accumulator fraction (#293) — plus whatever is left of its arrival glide, turned the
        //way the pose turns it, shaded by the eased occlusion and lit by however far its flare has got.
        private void Collect(in BallDrawFrame frame, PhysicsBall ball, Vector4 occlusionTarget, float ease,
            float glideRetained, float elapsedSeconds, float interpolationAlpha, float deadWeight = 0f,
            bool released = false, bool stretched = false, float vanish = 0f)
        {
            ball.InterpolatedPose(interpolationAlpha, out System.Numerics.Vector3 position,
                out System.Numerics.Quaternion orientation);

            System.Numerics.Vector3 drawnAt = GlidePosition(ball, position, glideRetained);

            //And the arrival over the glide (#1007): the landed shot's squash and rebound, its neighbours' give
            float squash = AdvanceArrival(ball, elapsedSeconds, ref drawnAt);

            //Both crossings out of Bepu's vector types are the shared named ones (Prazsky.Core.Tools), which
            //this walk used to write out component by component
            Quaternion turned = orientation.ToXna();

            //A rock is drawn turned by a fixed face of its own (#356), applied INSIDE the body's pose so the
            //ball still turns normally on top of it. The cell comes off the BALL here and not off the walk's
            //loop indices — the opposite of the occlusion above, for the opposite reason: that one asks where
            //the ball IS, this one asks which ball it IS, and it has to give one answer for a rock hanging in
            //the lattice, for that same rock in the frame it is released, and for it again halfway down
            //the drain.
            //A clump of buckshot takes the same table (#257): twenty pellets at a dodecahedron's corners are one stamp
            //repeated unless each clump stands at a turn of its own.
            if (ball.Kind == BallKind.Rock || ball.Kind == BallKind.Buckshot)
                turned = Quaternion.Concatenate(RockTurns.For(ball.ArrayPosition), turned);

            frame.AddOriented(ball.Type, drawnAt.ToXna(), turned,
                EaseOcclusion(ball, occlusionTarget, ease),
                _advanceRipple == null ? 0f : _advanceRipple(ball, elapsedSeconds),
                ball.Kind, AdvanceColourFade(ball, elapsedSeconds), deadWeight,
                AdvanceThawFade(ball, elapsedSeconds), AdvanceInfectFade(ball, elapsedSeconds), released,
                AdvanceLockFade(ball, elapsedSeconds), ball.LockFromType,
                stretched && _shutterSeconds <= 0f ? MotionStretch(ball) : Vector3.Zero,
                //The body's own motion over the shutter, off the velocity the solver holds (MotionStretch's reason
                //below): what the motion blur winds the ball's pose back by (#402). Every body, the hanging ones
                //included — a cluster swinging after a hit is motion too, and BallRenderSet decides what is worth
                //drawing.
                _shutterSeconds > 0f ? (ball.BallReference.Velocity.Linear * _shutterSeconds).ToXna() : Vector3.Zero,
                _shutterSeconds > 0f ? (ball.BallReference.Velocity.Angular * _shutterSeconds).ToXna() : Vector3.Zero,
                vanish, squash != 0f ? ball.ArrivalAxis.ToXna() : Vector3.Zero, squash,
                //Which ball it is (#1382): its body, the one thing about it that does not change from the muzzle to
                //the drain (in the magazine a round is its Magazine.Serial, so its look changes once, as it is fired).
                //Never its position: a look rolled off where a ball is rolls again as it moves.
                ball.BallReference.Handle.Value);
        }

        /// <summary>
        /// Advances a ball's arrival and its give (#1007, <see cref="BallArrival"/>) and draws them: the shot's rebound and
        /// a neighbour's give move <paramref name="drawnAt"/>, and what comes back is how much longer than round the shot is
        /// drawn along its <see cref="PhysicsBall.ArrivalAxis"/>, 0 for every ball not arriving. The sixth piece of per-ball
        /// state this walk owns, for the reason the others are here: visited once per frame, exactly. Read at the age it has
        /// and then aged, so a landing is drawn at its deepest squash on the frame it happens.
        /// </summary>
        private static float AdvanceArrival(PhysicsBall ball, float elapsedSeconds, ref System.Numerics.Vector3 drawnAt)
        {
            float squash = 0f;

            //The resting case, which is nearly every ball nearly every frame: two compares
            if (ball.ArrivalAge >= 0f)
            {
                squash = BallArrival.Squash(ball.ArrivalAge, ball.ArrivalScale);
                drawnAt -= ball.ArrivalAxis * BallArrival.Recoil(ball.ArrivalAge, ball.ArrivalScale);

                ball.ArrivalAge += elapsedSeconds;
                if (ball.ArrivalAge >= BallArrival.SECONDS) ball.ArrivalAge = -1f;
            }

            if (ball.GiveAge >= 0f)
            {
                drawnAt += ball.DrawnGive();

                ball.GiveAge += elapsedSeconds;
                if (ball.GiveAge >= BallArrival.SECONDS)
                {
                    ball.GiveAge = -1f;
                    ball.GiveCarry = System.Numerics.Vector3.Zero;
                }
            }

            return squash;
        }

        /// <summary>
        /// How far a ball in flight is drawn stretched, as its direction of travel scaled by how much longer
        /// it is drawn (#402). Zero below <see cref="STRETCH_FLOOR_SPEED"/>, which is what keeps every ball
        /// that is not moving fast — and the frame after a shot lands, and a shot at the top of a lob —
        /// exactly the sphere it has always been.
        /// <para>
        /// <b>Only a shot in flight is offered it</b>, and that is a rule rather than a saving. A released
        /// ball falls just as fast and must NOT smear: its fall is the payoff the player is watching, and a
        /// cluster raining stretched ellipsoids reads as the frame rate having collapsed. The shot is the one
        /// ball whose speed is a thing the player aimed, so it is the one ball whose speed is worth drawing.
        /// </para>
        /// <para>
        /// It reads the body's own <b>velocity</b> rather than differencing poses between frames, for
        /// <see cref="AdvanceDeadWeight"/>'s reason one step over: the pose is already being interpolated for
        /// the draw, so a difference taken from it would carry the interpolation's own smoothing, while the
        /// velocity is the number the solver actually holds.
        /// </para>
        /// </summary>
        private static Vector3 MotionStretch(PhysicsBall ball)
        {
            System.Numerics.Vector3 velocity = ball.BallReference.Velocity.Linear;

            float speed = velocity.Length();
            if (speed <= STRETCH_FLOOR_SPEED) return Vector3.Zero;

            //Capped, and the cap is most of what makes this readable rather than silly: a shot leaves the
            //muzzle fast enough that an uncapped proportional stretch draws a streak several balls long, which
            //stops reading as a ball at all. The growth is also taken from the speed ABOVE the floor, so the
            //effect arrives from nothing instead of stepping in at full strength the instant a ball qualifies.
            float over = (speed - STRETCH_FLOOR_SPEED) * STRETCH_PER_UNIT_SPEED;

            return (velocity / speed).ToXna() * MathF.Min(over, STRETCH_CEILING);
        }

        /// <summary>
        /// The speed a ball has to be doing before it is drawn stretched at all, in world units a second.
        /// Above a released ball's terminal fall through the field and well under a shot's muzzle speed, so
        /// the population it selects is the one the doc on <see cref="MotionStretch"/> describes even before
        /// the caller's own gate.
        /// </summary>
        private const float STRETCH_FLOOR_SPEED = 18f;

        /// <summary>How much longer a ball is drawn per world unit a second over the floor, and the most it may
        /// ever be. At the ceiling the ball is half again as long as it is wide — enough to read as speed at
        /// the distance a shot crosses, and short of the streak that stops reading as a ball.</summary>
        private const float STRETCH_PER_UNIT_SPEED = 0.010f;
        private const float STRETCH_CEILING = 0.5f;

        /// <summary>
        /// Advances a released ball's ease into the <b>dead weight</b> look and answers how far through it
        /// is, 0 for every ball that is still falling (#342).
        /// <para>
        /// The rule is two measurements and not one: the ball has to be standing still
        /// (<see cref="DEAD_WEIGHT_SPEED"/>) for long enough that it is clearly not merely slow
        /// (<see cref="DEAD_WEIGHT_HOLD_SECONDS"/>), <b>and</b> it has to be resting above
        /// <paramref name="aboveY"/> — up in the field where the player is shooting, rather than lying on the
        /// island's stone on its way into the drain. The second half is what keeps a normal release from
        /// flashing the mark at the bottom of its fall, and it is the caller's figure because only the caller
        /// knows where its field's floor is. A caller that passes nothing marks nothing.
        /// </para>
        /// <para>
        /// It reads the body's <b>velocity</b> rather than comparing poses between frames: the pose is already
        /// being read here for the draw, but a resting body that the solver still jitters by a hair would come
        /// out moving, while the velocity it reports for that is exactly the small number this threshold is
        /// set against.
        /// </para>
        /// </summary>
        internal static float AdvanceDeadWeight(PhysicsBall ball, float elapsedSeconds, float aboveY)
        {
            //The disabled case - the Testbed, the editor, anything with no field floor to speak of - is one
            //compare, and it also decays a mark left over from a caller that changed its mind
            bool eligible = aboveY != float.MaxValue
                && ball.BallReference.Exists
                && ball.BallReference.Pose.Position.Y > aboveY
                && ball.BallReference.Velocity.Linear.LengthSquared() < DEAD_WEIGHT_SPEED * DEAD_WEIGHT_SPEED;

            if (eligible) ball.StillSeconds += elapsedSeconds;
            else ball.StillSeconds = 0f;

            //Towards 1 while it holds still, back towards 0 the moment it moves again - one ramp read in both
            //directions, so a group knocked loose mid-fade does not have a second timer to disagree with. But never
            //back once the ball has begun its last dissolve (#1191, PhysicsBall.Vanish): the going is drawn carried on
            //from the mark (BallRenderSet.ReleasedDissolve), so a mark easing out under it would hand a going ball
            //pixels back, the glitch the going's own once-begun rule is there to prevent
            float step = elapsedSeconds / DEAD_WEIGHT_FADE_SECONDS;
            float back = ball.Vanish > 0f ? 0f : -step;

            ball.DeadWeight = MathF.Max(0f, MathF.Min(1f,
                ball.DeadWeight + (ball.StillSeconds >= DEAD_WEIGHT_HOLD_SECONDS ? step : back)));

            return ball.DeadWeight;
        }

        /// <summary>
        /// Advances a freshly coloured transparent ball's crossing and answers how far through it is, 0 at rest
        /// and 1 the instant it is done (#325) — the third piece of per-ball state this walk owns, and it is
        /// here for the reason the other two are: visited once per frame, exactly.
        /// <para>
        /// It counts <b>down</b> in seconds on the ball and is reported as a fraction <i>up</i>, because those
        /// are the two natural forms: the handler knows how long the crossing lasts and nothing else has to,
        /// while the renderer wants "how much of the new colour is there" and nothing else.
        /// </para>
        /// </summary>
        private static float AdvanceColourFade(PhysicsBall ball, float elapsedSeconds)
        {
            //The resting case, which is every ball of every level that has no glass in it: one compare.
            if (ball.ColourFadeRemaining <= 0f) return 0f;

            ball.ColourFadeRemaining -= elapsedSeconds;

            if (ball.ColourFadeRemaining <= 0f)
            {
                ball.ColourFadeRemaining = 0f;
                return 0f;
            }

            return 1f - ball.ColourFadeRemaining / COLOUR_FADE_SECONDS;
        }

        /// <summary>
        /// Advances a freshly locked wildcard's crossing into its new colour and answers how far through it
        /// is (#437) - <see cref="AdvanceColourFade"/> in every respect, and deliberately so: the same
        /// countdown on the ball, the same fraction reported up, the same once-a-frame visit.
        /// <para>
        /// It cannot collide with the other three. A ball that has just locked was a wildcard, and a wildcard
        /// is never glass, never ice and never sick - the kinds are exclusive by construction - so no ball can
        /// be halfway through two of these at once whatever order the walk runs them in.
        /// </para>
        /// </summary>
        private static float AdvanceLockFade(PhysicsBall ball, float elapsedSeconds)
        {
            //The resting case, which is every ball of every level that hands out no wildcards: one compare.
            if (ball.LockFadeRemaining <= 0f) return 0f;

            ball.LockFadeRemaining -= elapsedSeconds;

            if (ball.LockFadeRemaining <= 0f)
            {
                ball.LockFadeRemaining = 0f;
                return 0f;
            }

            return 1f - ball.LockFadeRemaining / LOCK_FADE_SECONDS;
        }

        /// <summary>
        /// Advances a freshly thawed ball's crossing out of its ice and answers how far through it is (#329) —
        /// <see cref="AdvanceColourFade"/> in every respect, down to counting down in seconds and reporting a
        /// fraction up, and it is the <b>fourth</b> piece of per-ball state this walk owns for the reason the
        /// other three are here: visited once per frame, exactly.
        /// <para>
        /// The duration is <c>BallsConstraintsBuilder.THAW_FADE_SECONDS</c> and not this file's
        /// <see cref="COLOUR_FADE_SECONDS"/>, even though the two are the same number: the timer is started
        /// where the ice breaks, and a fade read against a duration other than the one it was started with
        /// would run past 1 or stop short. They are equal deliberately and each says why.
        /// </para>
        /// </summary>
        private static float AdvanceThawFade(PhysicsBall ball, float elapsedSeconds)
        {
            //The resting case, which is every ball of every level that has no ice in it: one compare.
            if (ball.ThawFadeRemaining <= 0f) return 0f;

            ball.ThawFadeRemaining -= elapsedSeconds;

            if (ball.ThawFadeRemaining <= 0f)
            {
                ball.ThawFadeRemaining = 0f;
                return 0f;
            }

            return 1f - ball.ThawFadeRemaining / BallsConstraintsBuilder.THAW_FADE_SECONDS;
        }

        /// <summary>
        /// Advances a ball's crossing into whatever kind the infection just made it (#331) — sick, or stone —
        /// and answers how far through it is. <see cref="AdvanceThawFade"/> in every respect, and the fifth
        /// piece of per-ball state this walk owns for the reason the other four are here: visited once per
        /// frame, exactly.
        /// <para>
        /// One advance for both directions, because the ball's own <see cref="PhysicsBall.Kind"/> already says
        /// which one it is in — see that field's remarks for why the thaw could not do the same.
        /// </para>
        /// </summary>
        private static float AdvanceInfectFade(PhysicsBall ball, float elapsedSeconds)
        {
            //The resting case, which is every ball of every level with no infection in it: one compare.
            if (ball.InfectFadeRemaining <= 0f) return 0f;

            ball.InfectFadeRemaining -= elapsedSeconds;

            if (ball.InfectFadeRemaining <= 0f)
            {
                ball.InfectFadeRemaining = 0f;
                return 0f;
            }

            return 1f - ball.InfectFadeRemaining / BallsConstraintsBuilder.INFECTION_FADE_SECONDS;
        }

        /// <summary>
        /// Moves a ball's drawn occlusion towards what its surroundings now call for, and hands it back in the
        /// form the instance data wants. The <i>first</i> frame a ball is drawn takes the target straight — only
        /// changes happening in front of the player are worth easing, and a freshly built cluster has to be
        /// shaded right from its first frame rather than fading into its own shading.
        /// <para>
        /// The eased value is kept on the <see cref="PhysicsBall"/> and in its own vector space, which is why
        /// this converts at both ends: it has to survive the ball crossing between the structure and the free
        /// balls, since the grid it is derived from is something the ball joins or leaves in a single step while
        /// it has not moved at all.
        /// </para>
        /// </summary>
        private static Vector4 EaseOcclusion(PhysicsBall ball, Vector4 target, float ease)
        {
            System.Numerics.Vector4 want = new(target.X, target.Y, target.Z, target.W);

            ball.Occlusion = ball.OcclusionInitialized
                ? System.Numerics.Vector4.Lerp(ball.Occlusion, want, ease)
                : want;

            ball.OcclusionInitialized = true;

            return new Vector4(ball.Occlusion.X, ball.Occlusion.Y, ball.Occlusion.Z, ball.Occlusion.W);
        }

        /// <summary>
        /// Where a ball is drawn: on its body, plus a vanishing offset for one that has just arrived. Every
        /// other ball is drawn exactly where its body is.
        /// <para>
        /// An <i>offset</i> from the body rather than a smoothed position, which is what decays to nothing on its
        /// own: the ball still follows every bit of the structure's swaying meanwhile, so there is nothing left
        /// over to jump when the glide ends.
        /// </para>
        /// </summary>
        /// <param name="glideRetained">How much of the offset survives this frame — <c>exp(−dt/τ)</c>. The two
        /// copies named this opposite ways round (the Testbed's <c>glide</c> was the fraction <i>travelled</i>
        /// and it multiplied by <c>1 − glide</c>; the Game's was the fraction retained), which is harmless until
        /// a frame reports zero elapsed time: then the travelled form correctly leaves the offset alone while
        /// the retained form, as the Game guarded it, zeroed the glide outright. The retained form needs no
        /// complement and no guard, so it is the one kept.</param>
        private static System.Numerics.Vector3 GlidePosition(PhysicsBall ball, System.Numerics.Vector3 bodyPosition,
            float glideRetained)
        {
            //There was a one-frame skip here, and #265 deleted the reason for it rather than the symptom. The
            //body used to be left at the impact point for the new constraints to drag in, so on the first
            //frame body + offset drew the ball as far PAST the impact as the cell was short of it, and the
            //skip suppressed exactly that frame. The handler puts the body IN its cell now, so on that same
            //frame body + offset is the impact point itself - which is where the glide is supposed to start.
            //Keeping the skip would snap the ball to its cell for one frame and then jump it back.

            //The resting case, which is nearly every ball nearly every frame: three compares and out.
            if (ball.RenderOffset == System.Numerics.Vector3.Zero) return bodyPosition;

            ball.RenderOffset *= glideRetained;

            if (ball.RenderOffset.LengthSquared() < ATTACH_GLIDE_SETTLED_SQUARED)
            {
                ball.RenderOffset = System.Numerics.Vector3.Zero;
                return bodyPosition;
            }

            return bodyPosition + ball.RenderOffset;
        }
    }
}
