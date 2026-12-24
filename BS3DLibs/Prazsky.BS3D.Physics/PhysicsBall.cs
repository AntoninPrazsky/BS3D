using BepuPhysics;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System.Collections.Generic;

namespace Prazsky.BS3D.Physics
{
    public class PhysicsBall
    {
        public BodyReference BallReference;

        public ConstraintHandles HandlesTop;
        public ConstraintHandles HandlesMiddle;
        public ConstraintHandles HandlesBottom;

        public BallType Type;

        /// <summary>
        /// What the ball is beside its colour (#323), mirrored off its <see cref="StaticBall"/> when the
        /// structure is built. It is here because <see cref="ClusterCollector"/> walks the physics array alone
        /// and has no map to ask — and what it draws a rock as is decided per ball.
        /// </summary>
        public BallKind Kind;

        public XZLevel ArrayPosition;

        /// <summary>
        /// A shot's promise (#1192): the cell its landing ghost showed as it left the barrel, solved against
        /// <see cref="PromisedAgainst"/>, or null for a shot fired with no ghost (the Testbed's, the sag gate's). The contact
        /// handler keeps it when the shot strikes that very ball and the cell is still one the solve may answer for it, nearly
        /// as near the touch as the cell the solve chose (<see cref="ShotPlacement.KeepsPromise"/>).
        /// </summary>
        public XZLevel? PromisedCell;

        /// <summary>The structure ball the ghost's cell was solved against (<see cref="PromisedCell"/>).</summary>
        public PhysicsBall PromisedAgainst;

        /// <summary>
        /// Whether this shot has been refused once already (both rings full round what it met): its refusal is logged and
        /// pushes the cluster once (#1192, <see cref="BallContactEventHandler"/>). On the shot and not keyed by its body's
        /// handle, which Bepu hands to a later body once this one is gone.
        /// </summary>
        internal bool Refused;

        /// <summary>
        /// Occlusion data of a ball with nothing packed around it.
        /// </summary>
        public static readonly System.Numerics.Vector4 UNOCCLUDED = new(0f, 0f, 0f, 1f);

        /// <summary>
        /// Ambient occlusion the ball is currently rendered with: XYZ = direction towards its occupied
        /// neighboring cells, W = base occlusion factor. It is kept on the ball rather than in the renderer
        /// because it has to survive the ball crossing between the structure and the free balls: the occlusion
        /// is computed from the grid, which the ball joins or leaves in a single step while it has not moved
        /// yet, so the value is eased towards its new target over the following frames instead of popping.
        /// </summary>
        public System.Numerics.Vector4 Occlusion = UNOCCLUDED;

        /// <summary>
        /// Whether <see cref="Occlusion"/> already holds a value the ball has been rendered with. A ball drawn
        /// for the first time takes its occlusion as it is instead of easing into it, so a freshly built
        /// structure is shaded correctly from its first frame rather than fading into its own shading.
        /// </summary>
        public bool OcclusionInitialized;

        /// <summary>
        /// Offset the ball is drawn at relative to its body, decaying to zero. A ball is attached to the nearest
        /// free cell rather than to the spot it hit, so its body crosses up to several ball diameters the
        /// instant it lands; drawing it at its body plus a vanishing offset turns that click into a glide,
        /// without touching the simulation. An offset (rather than a smoothed position) is what decays
        /// to nothing on its own - the ball still follows every bit of the structure's swaying meanwhile, so
        /// there is nothing left over to jump when the glide ends.
        /// </summary>
        public System.Numerics.Vector3 RenderOffset;

        /// <summary>
        /// Starts drawing the ball gliding into <paramref name="attachedTo"/>, the position of the cell it has
        /// been attached to. <b>Called while the body is still at the impact point</b>, since the offset is the
        /// difference between the two; the handler moves the body into the cell on the next line (#265).
        /// </summary>
        public void StartRenderGlide(System.Numerics.Vector3 attachedTo)
        {
            RenderOffset = BallReference.Pose.Position - attachedTo;
        }

        /// <summary>
        /// Seconds since this ball struck as a shot and was put in its cell, while its arrival is drawn (#1007,
        /// <see cref="BallArrival"/>): it squashes along <see cref="ArrivalAxis"/>, rebounds and settles. Negative for every
        /// ball not arriving, which is nearly every ball nearly every frame. Cosmetic on <see cref="RenderOffset"/>'s terms:
        /// advanced by <c>ClusterCollector</c> alone, and nothing that decides play reads it.
        /// </summary>
        public float ArrivalAge = -1f;

        /// <summary>The way into the cluster from the shot's cell, a unit vector (<see cref="BallArrival.IntoCluster"/>): what its
        /// arrival squashes along.</summary>
        public System.Numerics.Vector3 ArrivalAxis;

        /// <summary>How strongly the arrival is drawn, the handler's <c>ArrivalScale</c> when it was armed.</summary>
        public float ArrivalScale;

        /// <summary>
        /// Seconds since a shot landed beside this ball, while its give is drawn (#1007, <see cref="BallArrival.Give"/>):
        /// it is drawn <see cref="GiveOffset"/> times the give's shape away from its body. Negative when no give runs.
        /// </summary>
        public float GiveAge = -1f;

        /// <summary>The give at its most: the way from the shot's cell to this ball, scaled by how far it gives.</summary>
        public System.Numerics.Vector3 GiveOffset;

        /// <summary>Where a give still running was drawn when a newer one replaced it, dying away under the new one
        /// (<see cref="BallArrival.Carry"/>) so the ball does not jump back to its body.</summary>
        public System.Numerics.Vector3 GiveCarry;

        /// <summary>
        /// Starts this ball's arrival: it is drawn squashing along <paramref name="axis"/> (any length; nothing is armed for a
        /// zero one), rebounding and settling over <see cref="BallArrival.SECONDS"/>, at <paramref name="scale"/> of the shipped
        /// strength (0 arms nothing).
        /// </summary>
        public void StartArrival(System.Numerics.Vector3 axis, float scale)
        {
            float length = axis.Length();
            if (scale <= 0f || !(length > 1e-4f)) return;

            ArrivalAxis = axis / length;
            ArrivalScale = System.MathF.Min(scale, BallArrival.MAX_SCALE);
            ArrivalAge = 0f;
        }

        /// <summary>
        /// Starts this ball giving <paramref name="offset"/> at the most, away from a shot that landed beside it. A give
        /// already running is carried from where it is drawn (<see cref="GiveCarry"/>).
        /// </summary>
        public void StartGive(System.Numerics.Vector3 offset)
        {
            GiveCarry = DrawnGive();
            GiveOffset = offset;
            GiveAge = 0f;
        }

        /// <summary>Where the give draws this ball from its body now: nothing when no give runs.</summary>
        public System.Numerics.Vector3 DrawnGive() => GiveAge < 0f ? default
            : GiveOffset * BallArrival.Give(GiveAge) + GiveCarry * BallArrival.Carry(GiveAge);

        /// <summary>
        /// The body's pose as it stood before the most recent physics step — the other end of the render
        /// interpolation (#293). The simulation advances in whole fixed steps, so under a slow motion
        /// (a cut's, since #877) a step lands only every few rendered frames and a ball drawn straight off its body
        /// stands still and then jumps; drawn between this pose and the live one by how far the accumulator
        /// has got towards the next step, it moves every frame instead.
        /// </summary>
        public System.Numerics.Vector3 PreviousPosition;

        /// <inheritdoc cref="PreviousPosition"/>
        public System.Numerics.Quaternion PreviousOrientation;

        /// <summary>
        /// Whether <see cref="PreviousPosition"/> holds a pose it is valid to interpolate from. False until
        /// the first snapshot, and reset by <see cref="ResetPoseHistory"/> whenever the body is
        /// <i>placed</i> rather than moved by the solver — interpolating across a teleport would replay the
        /// very drag-in #265 removed. While false the ball is drawn on its live pose exactly.
        /// </summary>
        public bool PoseHistoryValid;

        /// <summary>
        /// Whether this ball has gone into the scene's water (#1361, <see cref="WaterEntry"/>): it splashes once and is not asked again.
        /// </summary>
        public bool Wet { get; internal set; }

        /// <summary>
        /// Records the body's current pose as the interpolation's trailing end. Called once per physics step
        /// per ball, immediately before the step advances the world.
        /// </summary>
        public void SnapshotPose()
        {
            RigidPose pose = BallReference.Pose;
            PreviousPosition = pose.Position;
            PreviousOrientation = pose.Orientation;
            PoseHistoryValid = true;
        }

        /// <summary>Forgets the pose history — see <see cref="PoseHistoryValid"/> for when that is required.</summary>
        public void ResetPoseHistory() => PoseHistoryValid = false;

        /// <summary>
        /// The pose the ball is drawn at: the live body pose, or — when a history stands and the frame sits
        /// between two steps — the blend between the previous step's pose and the live one. <paramref
        /// name="alpha"/> is how far the physics accumulator has got towards the next step (0..1); at 1, or
        /// with no valid history, this is the live pose bit for bit.
        /// </summary>
        public void InterpolatedPose(float alpha, out System.Numerics.Vector3 position,
            out System.Numerics.Quaternion orientation)
        {
            RigidPose pose = BallReference.Pose;

            if (!PoseHistoryValid || alpha >= 1f)
            {
                position = pose.Position;
                orientation = pose.Orientation;
                return;
            }

            position = System.Numerics.Vector3.Lerp(PreviousPosition, pose.Position, alpha);
            orientation = System.Numerics.Quaternion.Slerp(PreviousOrientation, pose.Orientation, alpha);
        }

        /// <summary>
        /// Seconds into this ball's own flare as the ripple passes through it. It starts <b>negative</b> — a
        /// countdown to its turn, one step per ball between it and the impact — runs up through the flare, and
        /// is done once it passes the flare's length.
        /// <para>
        /// Kept on the ball for the reason <see cref="Occlusion"/> is: a ball crosses between the structure
        /// and the falling balls in a single step, and a group cut loose while it was lit should keep glowing
        /// on its way down rather than snapping dark at the moment it stops being part of the cluster.
        /// </para>
        /// </summary>
        public float RippleTime;

        /// <summary>
        /// How brightly this ball flares at the peak of its turn, 0 = not lit at all (which is the resting
        /// state, and what everything the ripple never reached carries). Falls off with distance from the
        /// impact, so the wave dies away instead of stopping at a hard edge.
        /// </summary>
        public float RippleAmplitude;

        /// <summary>
        /// How brightly this ball is lit as one a loaded cutter would cut off (#692, the owner's ask: show what will go
        /// before the shot), 0 for every other ball. The gun sets it each frame it previews a cut and zeroes it the next,
        /// and the draw reads it through the ripple's own channel, so it brightens a ball the way the wave does.
        /// </summary>
        public float CutPreviewGlow;

        /// <summary>
        /// How brightly this ball is lit as one the round in the bore would join where its ghost stands (#1014: the match
        /// counts lattice neighbours, not balls that touch on screen, so the game shows its own answer), 0 for every other
        /// ball. Set and zeroed by the gun's preview each frame as <see cref="CutPreviewGlow"/> is, and read through the same
        /// channel, the brighter of the two: the next round can aim over balls a fired cutter's held preview or its cut's heat
        /// still lights.
        /// </summary>
        public float JoinPreviewGlow;

        /// <summary>
        /// Seconds left of this ball's clear-to-colour crossing (#325), counting down to zero — nonzero only
        /// on a <see cref="BallKind.Transparent"/> ball that a landing has just coloured, and only for
        /// <c>ClusterCollector.COLOUR_FADE_SECONDS</c>.
        /// <para>
        /// Kept on the ball for the reason <see cref="RippleTime"/> is, and advanced by the same walk: the ball
        /// may be released mid-crossing (the colouring can complete the very group that removes it), and a ball
        /// that snapped to full colour the instant it stopped being cluster would flash on its way down. The
        /// <b>logical</b> colour changed the moment the shot landed and this timer has no say in it — it is
        /// cosmetic, exactly as the magazine's transmute dissolve is, and for the same reason: firing at a
        /// half-faded ball must match the colour it already is.
        /// </para>
        /// </summary>
        public float ColourFadeRemaining;

        /// <summary>
        /// Seconds left of this ball's ice-to-colour crossing (#329), counting down to zero — nonzero only on a
        /// ball whose <see cref="BallKind.Frozen"/> ice a released group has just broken, and only for
        /// <c>BallsConstraintsBuilder.THAW_FADE_SECONDS</c>.
        /// <para>
        /// A second field rather than a second use of <see cref="ColourFadeRemaining"/>, and that is forced
        /// rather than chosen: both are cross-fades out of one look and into the ball's own colour, but they
        /// cross out of <b>different</b> ones — the glass fades from the hollow region and this one from the
        /// frozen region, and which second bucket a crossing draws into cannot be inferred from a number of
        /// seconds. Sharing the field would have drawn every thawing ball as a ghost of clear glass.
        /// </para>
        /// <para>
        /// Cosmetic, on <see cref="ColourFadeRemaining"/>'s own terms: the ball is logically an ordinary ball
        /// of its colour from the instant the ice broke, and a shot fired at a half-thawed one matches the
        /// colour it already is.
        /// </para>
        /// </summary>
        public float ThawFadeRemaining;

        /// <summary>
        /// Seconds left of this ball's crossing into the kind the infection just made it (#331), counting down
        /// to zero — set on a ball that has just become <see cref="BallKind.Infectious"/> <b>or</b> just
        /// hardened into a <see cref="BallKind.Rock"/>, for
        /// <c>BallsConstraintsBuilder.INFECTION_FADE_SECONDS</c>.
        /// <para>
        /// <b>One field for both directions</b>, where the thaw needed one of its own, and the difference is
        /// worth stating because it is the rule for the next kind that wants a crossing: what a crossing has to
        /// know is which bucket it is coming OUT of, and here the ball's new <see cref="Kind"/> already says —
        /// sick means it was ordinary, stone means it was sick. A thawed ball ends up <see cref="BallKind.Normal"/>,
        /// which says nothing about where it came from, so that one had to carry the answer in a second timer.
        /// </para>
        /// <para>
        /// The two can never collide: a ball hardened by a tick was sick before that tick, so it cannot also be
        /// one the same tick infected — <c>BallsMap.SpreadInfection</c> reads the whole population before any
        /// of it acts, exactly so.
        /// </para>
        /// <para>
        /// Cosmetic, on <see cref="ColourFadeRemaining"/>'s terms: the ball is logically sick, or logically
        /// stone, from the instant the tick ran, and a shot fired at a half-crossed one is answered by what it
        /// already is.
        /// </para>
        /// </summary>
        public float InfectFadeRemaining;

        /// <summary>
        /// Seconds left of this ball's <b>lock-in</b> crossing (#437), counting down to zero — set on a
        /// <see cref="BallKind.Wildcard"/> that has just landed and resolved to a colour it was <i>not</i>
        /// already wearing, for <c>ClusterCollector.LOCK_FADE_SECONDS</c>.
        /// <para>
        /// It needs a second field of its own beside it (<see cref="LockFromType"/>), and it is the first
        /// crossing here that does. Every one before it crosses out of a <b>region</b>, which the kind or a
        /// second timer can name — the hollow glass, the ice, the slime, the ash. This one crosses out of an
        /// ordinary ball's own colour plane into a different ordinary ball's colour plane, so what it has to
        /// remember is not which bucket but <i>which colour</i>, and no timer can carry that.
        /// </para>
        /// <para>
        /// <b>Only when the colour actually changed</b>, which is what makes this a cue rather than
        /// decoration: a wildcard that lands beside nothing matchable keeps the colour the player was already
        /// looking at (see <c>BallContactEventHandler</c>), and a crossing from a colour to itself is two
        /// draws partitioning one ball's pixels between two identical looks — work that shows nothing.
        /// </para>
        /// <para>
        /// Cosmetic, on <see cref="ColourFadeRemaining"/>'s terms: the ball is logically its new colour from
        /// the instant the contact resolved — the cell, the group, the award and the next shot's match all
        /// read it that frame — and a shot fired at a half-locked ball is answered by what it already is.
        /// </para>
        /// </summary>
        public float LockFadeRemaining;

        /// <summary>
        /// The colour a wildcard was wearing at the instant it locked (#437), which is the half of its
        /// crossing that goes <b>out</b>. Meaningless unless <see cref="LockFadeRemaining"/> is above zero.
        /// <para>
        /// It is read off the ball's own <see cref="Type"/> before the resolve overwrites it, and that is the
        /// truest answer available rather than a convenience: the game keeps a wildcard's <c>Type</c> equal to
        /// whatever the shared cycle is showing on every frame it is in the air, so the type it carries into
        /// the contact <i>is</i> the colour the player was looking at when it arrived. Nothing needs to ask
        /// <c>WildcardCycle</c>, which is also what keeps #330's one-clock rule intact — this reads a colour
        /// that has already been decided rather than sampling the cycle a second time.
        /// </para>
        /// </summary>
        public BallType LockFromType;

        /// <summary>
        /// How long this released ball has been standing still, in seconds — the measure of whether it is on
        /// its way to the drain or has simply stopped where it was (#342). Reset the moment it moves again: a
        /// group nudged loose by a later landing is falling once more and is no longer dead weight.
        /// </summary>
        public float StillSeconds;

        /// <summary>
        /// How far this ball has crossed to its <b>dead weight</b> look, 0 alive and 1 fully marked (#342) —
        /// a released ball that has come to rest against its neighbours, so nothing a shot can do reaches it.
        /// Eased rather than switched, so nothing pops. It eases back if the ball moves again, but not once the ball has
        /// begun its last dissolve (<see cref="Vanish"/>), which is drawn carried on from it.
        /// <para>
        /// Kept on the ball for the reason <see cref="RippleTime"/> and <see cref="ColourFadeRemaining"/> are,
        /// and advanced by the same once-per-frame walk. It is <b>cosmetic</b>: what a ball is worth to the
        /// rules was settled when it was released, and this only says so on screen.
        /// </para>
        /// </summary>
        public float DeadWeight;

        /// <summary>
        /// How long ago the cluster let this ball go, in seconds of the <b>world's</b> clock (#1191): advanced by the Game's
        /// cull for as long as the ball is among its released ones, through <see cref="LooseBallTimeout.Advance"/>, so a
        /// pause holds it and the steps the world really took move it. Zero on every ball that was never released.
        /// </summary>
        public float LooseSeconds;

        /// <summary>
        /// How far this released ball is through its <b>last</b> dissolve, 0 whole and 1 gone (#1191): the dither the dead
        /// weight is drawn with (<see cref="DeadWeight"/>), carried the whole way, after which the ball is retired. Raised by
        /// <see cref="LooseBallTimeout.Advance"/> once the ball has outstayed its time and never lowered, so a ball that has
        /// begun to go goes, wherever it rolls meanwhile. Unlike the dead weight it is not cosmetic alone: it ends the
        /// body. What the ball was worth was settled when it was released, and its going counts nothing.
        /// </summary>
        public float Vanish;

        /// <summary>
        /// Whether <see cref="LooseBallTimeout"/> leaves this ball alone (#1191): a ball the Game keeps among the released
        /// ones without the cluster having let it go, the spare volley's (#881). Its flight is the count the player is
        /// watching and it drains by itself; no clock is advanced on it.
        /// </summary>
        public bool Untimed;

        /// <summary>
        /// How long this ball has been down on the scenery, in seconds of the world's clock (#1343): zero for as long as
        /// it has not come down past the island's edge onto the scene's ground, and counting from then on, whatever it
        /// does next. Advanced by <see cref="SceneryLitter.Visit"/>, which sweeps the longest down first when more lie out
        /// there than <see cref="SceneryLitter.CAP"/>. Zero on every ball of a scene with no collider.
        /// </summary>
        public float GroundSeconds;

        /// <summary>
        /// Whether this ball, as a shot, has been above the death line: set by the game on the step it is seen there,
        /// and never cleared (#822). A shot under the line that has been above it has crossed it on its way down —
        /// it missed, or came off the glass — where one that has not is still climbing from the gun, which stands
        /// under the line. The side cut's cull turns on it. It read the sign of the vertical velocity on every frame
        /// before, and in the funnel every contact turns that sign over: a ball there blinked.
        /// </summary>
        public bool RoseAboveDeathLine;

        public void SetEmptyConstraints()
        {
            HandlesTop.Handle1.Value = -1;
            HandlesTop.Handle2.Value = -1;
            HandlesTop.Handle3.Value = -1;
            HandlesTop.Handle4.Value = -1;

            HandlesMiddle.Handle1.Value = -1;
            HandlesMiddle.Handle2.Value = -1;
            HandlesMiddle.Handle3.Value = -1;
            HandlesMiddle.Handle4.Value = -1;

            HandlesBottom.Handle1.Value = -1;
            HandlesBottom.Handle2.Value = -1;
            HandlesBottom.Handle3.Value = -1;
            HandlesBottom.Handle4.Value = -1;
        }

        public PhysicsBall()
        {
            SetEmptyConstraints();
        }

        /// <summary>
        /// Adds all stored constraint handles (slots with a non-negative value) into <paramref name="into"/>.
        /// </summary>
        public void CollectConstraintHandles(List<ConstraintHandle> into)
        {
            HandlesTop.CollectStored(into);
            HandlesMiddle.CollectStored(into);
            HandlesBottom.CollectStored(into);
        }

        /// <summary>
        /// Clears every slot holding the given handle (without touching the simulation).
        /// Used when the constraint was removed through the other ball of the pair, so the stale
        /// handle value cannot alias a different constraint once the solver reuses the index.
        /// </summary>
        public void ClearStoredHandle(ConstraintHandle handle)
        {
            HandlesTop.ClearStored(handle);
            HandlesMiddle.ClearStored(handle);
            HandlesBottom.ClearStored(handle);
        }

        public void RemoveAllConstraints(Simulation simulation)
        {
            if (HandlesTop.Handle1.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesTop.Handle1)) simulation.Solver.Remove(HandlesTop.Handle1);
                HandlesTop.Handle1.Value = -1;
            }
            if (HandlesTop.Handle2.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesTop.Handle2)) simulation.Solver.Remove(HandlesTop.Handle2);
                HandlesTop.Handle2.Value = -1;
            }
            if (HandlesTop.Handle3.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesTop.Handle3)) simulation.Solver.Remove(HandlesTop.Handle3);
                HandlesTop.Handle3.Value = -1;
            }
            if (HandlesTop.Handle4.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesTop.Handle4)) simulation.Solver.Remove(HandlesTop.Handle4);
                HandlesTop.Handle4.Value = -1;
            }

            if (HandlesMiddle.Handle1.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesMiddle.Handle1)) simulation.Solver.Remove(HandlesMiddle.Handle1);
                HandlesMiddle.Handle1.Value = -1;
            }
            if (HandlesMiddle.Handle2.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesMiddle.Handle2)) simulation.Solver.Remove(HandlesMiddle.Handle2);
                HandlesMiddle.Handle2.Value = -1;
            }
            if (HandlesMiddle.Handle3.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesMiddle.Handle3)) simulation.Solver.Remove(HandlesMiddle.Handle3);
                HandlesMiddle.Handle3.Value = -1;
            }
            if (HandlesMiddle.Handle4.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesMiddle.Handle4)) simulation.Solver.Remove(HandlesMiddle.Handle4);
                HandlesMiddle.Handle4.Value = -1;
            }

            if (HandlesBottom.Handle1.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesBottom.Handle1)) simulation.Solver.Remove(HandlesBottom.Handle1);
                HandlesBottom.Handle1.Value = -1;
            }
            if (HandlesBottom.Handle2.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesBottom.Handle2)) simulation.Solver.Remove(HandlesBottom.Handle2);
                HandlesBottom.Handle2.Value = -1;
            }
            if (HandlesBottom.Handle3.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesBottom.Handle3)) simulation.Solver.Remove(HandlesBottom.Handle3);
                HandlesBottom.Handle3.Value = -1;
            }
            if (HandlesBottom.Handle4.Value >= 0)
            {
                if (simulation.Solver.ConstraintExists(HandlesBottom.Handle4)) simulation.Solver.Remove(HandlesBottom.Handle4);
                HandlesBottom.Handle4.Value = -1;
            }
        }
    }

    /// <summary>
    /// Four constraint handle slots. A ball touches at most four neighbors in each group
    /// (same level, level above incl. ceiling, level below), so four slots always suffice.
    /// Slots are filled in no particular order (removal iterates all of them anyway).
    /// </summary>
    public struct ConstraintHandles
    {
        public ConstraintHandle Handle1;
        public ConstraintHandle Handle2;
        public ConstraintHandle Handle3;
        public ConstraintHandle Handle4;

        /// <summary>
        /// Stores the handle into the first free slot.
        /// Returns false when all four slots are already taken — which the lattice never causes, so
        /// <see cref="BallsConstraintsBuilder"/> throws on it rather than leave a constraint no release can remove (#585).
        /// </summary>
        public bool TryStore(ConstraintHandle handle)
        {
            if (Handle1.Value < 0) { Handle1 = handle; return true; }
            if (Handle2.Value < 0) { Handle2 = handle; return true; }
            if (Handle3.Value < 0) { Handle3 = handle; return true; }
            if (Handle4.Value < 0) { Handle4 = handle; return true; }
            return false;
        }

        /// <summary>
        /// Adds all stored handles (slots with a non-negative value) into <paramref name="into"/>.
        /// </summary>
        public void CollectStored(List<ConstraintHandle> into)
        {
            if (Handle1.Value >= 0) into.Add(Handle1);
            if (Handle2.Value >= 0) into.Add(Handle2);
            if (Handle3.Value >= 0) into.Add(Handle3);
            if (Handle4.Value >= 0) into.Add(Handle4);
        }

        /// <summary>
        /// Resets every slot holding the given handle back to the empty (-1) value.
        /// </summary>
        public void ClearStored(ConstraintHandle handle)
        {
            if (Handle1.Value == handle.Value) Handle1.Value = -1;
            if (Handle2.Value == handle.Value) Handle2.Value = -1;
            if (Handle3.Value == handle.Value) Handle3.Value = -1;
            if (Handle4.Value == handle.Value) Handle4.Value = -1;
        }
    }
}