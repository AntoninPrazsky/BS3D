using BepuPhysics;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Prazsky.BS3D.Physics
{
    //The bomb's rule (#326, #389, #396): its figures, DetonateBombs, and how a blast throws what it takes and what
    //it orphans. The blast's walk itself (the radius, the chain, the counting) is ResolveDisconnected's, in
    //BallsConstraintsBuilder.cs: every removal ends in it, and a bomb found hanging on nothing goes off there. Its
    //look is BallRenderSet.Bomb.cs.
    public static partial class BallsConstraintsBuilder
    {
        /// <summary>
        /// How far a blast reaches, <b>in world units</b> (#326). Two, which is two rings of cells sideways and
        /// — the lattice being 1/√2 apart vertically — nearly three levels up and down.
        /// <para>
        /// World units and not a cell count, deliberately, and it is the one number a level author reasons
        /// about: the lattice is anisotropic, so "two cells" means two different distances depending on which
        /// way you count, and a radius stated in the grid's own indices would be a different shape in the two
        /// axes. Stated as a distance it is a <b>sphere</b>, which is what the player sees and what the rule
        /// says. The arithmetic that turns it into candidate cells lives in <see cref="DetonateBombs"/> and
        /// nowhere else.
        /// </para>
        /// </summary>
        public const float BLAST_RADIUS = 2f;

        /// <summary>
        /// How hard a blast throws its victims, in units a second at the centre, tapering to
        /// <see cref="BLAST_EDGE_SPEED_FRACTION"/> of it at the rim.
        /// <para>
        /// The throw is the whole reason the victims <i>fall</i> rather than vanish. A ball that pops out of
        /// existence throws away the best feedback this game has — the fall, the drain, the sound, the drop
        /// cinematic all already exist — and a ball that merely starts falling reads as a ball whose support
        /// went, which is a different event and one the player already knows. It is added as a velocity rather
        /// than applied as an impulse because the body is unconstrained and awake by the time this runs, and a
        /// velocity is what the release path leaves it at anyway (zero).
        /// </para>
        /// <para>
        /// <b>⚠ Thrown from where the bomb's BODY is, in world space — and until #389 it was thrown from its grid
        /// cell.</b> <see cref="BallsMap.GetRealPosition"/> answers in the raw lattice frame, before
        /// <see cref="BallsMap.Center"/> and before the offset <see cref="BuildBallsStructure"/> places the bodies
        /// by, and on the shipped bomb levels those two frames stand (−7.5, −5.4, −7.5) apart: twelve units,
        /// against a radius of two. So every victim measured as past the rim and took the rim's speed, and every
        /// one of them took it in very nearly the same direction — measured on all nineteen bombs of Vent, Sill
        /// and Paroxysm, 2.46 u/s for every victim, a direction coherence of 0.99–1.00 and a mean outward cosine
        /// near zero. The blast was a slab of balls drifting towards one corner of the arena, which is what was
        /// reported as "it just falls". The <b>radius</b> is still measured in the grid frame, where both of its
        /// ends are: which cells a blast takes is a rule about the lattice and must not move with the swing.
        /// </para>
        /// </summary>
        private const float BLAST_SPEED = 7f;

        /// <inheritdoc cref="BLAST_SPEED"/>
        private const float BLAST_EDGE_SPEED_FRACTION = 0.35f;

        /// <summary>
        /// The slowest a blast throws the balls it <b>orphans</b>, in units a second (#389).
        /// <para>
        /// What the disconnection pass finds after a detonation used to start from rest, and a blast that orphaned
        /// much read as two events: a ring of balls thrown out and, around it, an ordinary collapse. So an orphan
        /// is thrown too, away from the <b>nearest</b> detonation of the chain, on the victims' own taper carried
        /// on past the rim — the rim's speed scaled down by how much further out the ball stands — and this is
        /// where that taper stops falling, so that a far orphan still parts from its neighbours on the way down
        /// instead of dropping as a slab. It cannot throw an orphan harder than the rim throws a victim: an orphan
        /// is outside every radius of the chain by definition, or the blast would have taken it.
        /// </para>
        /// </summary>
        private const float BLAST_ORPHAN_MIN_SPEED = 0.8f;

        /// <summary>
        /// Sets off every bomb in <paramref name="armed"/> and everything their blasts reach (#326) — <b>the
        /// game's second removal path</b>, and the one #327 (Zap) and #328 (Acid) are built on.
        /// <para>
        /// Everything the game took away before this left through <see cref="ReleaseSameTypeCluster"/>: a group
        /// of one colour, plus whatever the disconnection walk then reported. A blast's victims were never a
        /// group, so the shape here is <b>choose a set of cells by geometry, remove them, and run the
        /// disconnection pass over what is left</b>. That last step is not optional and is why this cannot be a
        /// loop at the call site: a blast that opens a hole under half the cluster orphans it, and nothing else
        /// would notice.
        /// </para>
        /// <para>
        /// <b>Since #396 the whole of it lives in <see cref="ResolveDisconnected"/></b>, which the other three
        /// removals also end in — this is that pass with a list of bombs to fire before the first walk, and
        /// they are that pass with nothing to fire. It reads as a demotion and is not one: the walk had to
        /// learn that a bomb it finds hanging on nothing goes off rather than falls, and a rule stated in four
        /// copies is a rule three of them will eventually be missing. Everything below still describes what
        /// happens to <paramref name="armed"/>; the loop, the radius, the chain and the counting are documented
        /// where they now are.
        /// </para>
        /// <para>
        /// <b>The radius is a lattice walk, not an index range.</b> Odd levels are shifted half a cell in X and
        /// Z and the levels sit 1/√2 apart, so "within two units of this ball" is not a box of indices. The
        /// index range is used only to <i>bound</i> the walk — <see cref="BLAST_RADIUS"/> cells sideways and as
        /// many levels as that distance can span — and every candidate is then measured with
        /// <see cref="BallsMap.GetRealPosition"/>, which is the one copy of where a cell actually is.
        /// </para>
        /// <para>
        /// <b>Blasts CHAIN, through a worklist rather than through recursion</b> — the issue's own warning, and
        /// the worklist is also what makes termination obvious: a bomb reached by another blast is queued and
        /// deliberately <i>not</i> destroyed as a victim, so that it still gets to go off; when it is popped it
        /// destroys itself, being inside its own radius at distance zero. The map only ever shrinks and a cell
        /// popped after it has already been destroyed is skipped, so the loop cannot revisit anything. Since
        /// #396 the disconnection walk is a <i>second</i> way onto that same worklist, and one bomb can be
        /// reached both ways — which is why the queued set, not the list, is what decides.
        /// </para>
        /// <para>
        /// The victims of one detonation are <b>collected before any of them is released</b>, because
        /// <see cref="ReleaseBall"/> empties the cell it takes and a walk that released as it went would stop
        /// seeing its own neighbours. Each detonation then runs on the field the previous one left, which is
        /// what makes a chain read as a sequence rather than as one simultaneous erasure.
        /// </para>
        /// </summary>
        /// <param name="armed">The bombs to set off — the cells beside the landing, already filtered to the
        /// ones still standing. Cells that no longer hold a bomb are skipped rather than refused.</param>
        /// <param name="releasedInto">Every destroyed and orphaned ball is added here, exactly as a match's
        /// releases are, so the caller keeps drawing them and its cleanup culls them when they settle.</param>
        /// <param name="detonationsInto">Every bomb that actually went off, appended in firing order as a
        /// <see cref="Detonation"/> — where its body was, how far down a chain it came and what it took (#389),
        /// which is what a flash, a report and a jolt answer a blast with. Left alone entirely when null, which
        /// is every caller that does not care: the sag probe has nothing to draw.
        /// <para>
        /// <b>It is also the count, because the count cannot be read off <see cref="BallsReleased"/> any
        /// more</b> (#396). Before
        /// #396 a detonation always showed up there — nothing else produced a <c>Destroyed</c> — so
        /// <c>Destroyed &gt; 0</c> was a sound test for "a bomb went off", and the contact handler's landing
        /// line used it as one. An orphan-triggered blast in the middle of a region that was already falling
        /// destroys <i>nothing</i> (see the remarks on <see cref="ResolveDisconnected"/> for why its victims
        /// stay orphans), so that test now answers no to a bomb that visibly exploded. A level whose bombs are
        /// not going off has to be able to say so in the log rather than be diagnosed from a screenshot, which
        /// is the same argument the glass (#325) and the ice (#329) made for their own counts.
        /// </para>
        /// <para>
        /// <b>⚠ It is NOT cleared here</b>, and that is the one way it differs from <c>thawedInto</c> on
        /// <see cref="ReleaseSameTypeCluster"/>. A thaw belongs to one release; a detonation belongs to one
        /// <i>landing</i>, and a landing runs all four removals in turn — any of which can now orphan a bomb.
        /// So the list accumulates across the four calls and the caller empties it once, where it empties the
        /// armed lists. (#389 had cleared it here, before #396 gave the other three removals a way to fire a
        /// bomb; a caller that reads one call on its own, like the Game's <c>detonate=</c> lever, clears it
        /// itself.)
        /// </para>
        /// </param>
        /// <returns>What the blast cost the field: no matches (a blast completes no group), the balls it
        /// destroyed by geometry, and everything the disconnection pass then found hanging on nothing.</returns>
        public static BallsReleased DetonateBombs(
            IReadOnlyList<XZLevel> armed,
            PhysicsBall[,,] physicsBalls,
            BallsMap map,
            Simulation simulation,
            List<PhysicsBall> releasedInto,
            List<Detonation> detonationsInto = null)
        {
            if (armed == null || armed.Count == 0) return default;

            _handleScratch.Clear();
            return ResolveDisconnected(armed, physicsBalls, map, simulation, map.GetStaticBallsArraySize(),
                _handleScratch, releasedInto, detonationsInto);
        }

        /// <summary>
        /// Throws one freed ball away from <paramref name="centre"/> — the bomb's <b>body</b>, in world space. See
        /// <see cref="BLAST_SPEED"/> for why a blast's victims are thrown rather than merely dropped, and for what
        /// a centre in any other frame did.
        /// <para>
        /// The bomb itself is at distance zero and has no outward direction to take, so it goes <b>down</b>:
        /// the thing that exploded drops out of the hole it made, which is both the only defined answer and
        /// the one that reads.
        /// </para>
        /// </summary>
        private static void Throw(PhysicsBall ball, Vector3 centre)
        {
            Vector3 delta = ball.BallReference.Pose.Position - centre;
            float distance = delta.Length();

            float speed = BLAST_SPEED * (distance >= BLAST_RADIUS
                ? BLAST_EDGE_SPEED_FRACTION
                : 1f - (1f - BLAST_EDGE_SPEED_FRACTION) * (distance / BLAST_RADIUS));

            //A hair off zero rather than exactly zero: the bomb's own body sits at the centre, and normalising
            //a zero vector is a NaN velocity, which Bepu carries straight into the pose and never recovers from.
            Vector3 direction = distance > 1e-4f ? delta / distance : new Vector3(0f, -1f, 0f);

            ball.BallReference.Velocity.Linear += direction * speed;
        }

        /// <summary>
        /// Throws one ball a blast <b>orphaned</b> away from the nearest of <paramref name="blasts"/> — see
        /// <see cref="BLAST_ORPHAN_MIN_SPEED"/> for why it is thrown at all.
        /// <para>
        /// The nearest detonation and not the chain's centroid: a chain can run several radii across a cluster,
        /// and a ball hanging off its far end was cut loose by the bomb beside it, not by an average of five.
        /// </para>
        /// </summary>
        private static void ThrowOrphan(PhysicsBall ball, List<Vector3> blasts)
        {
            Vector3 position = ball.BallReference.Pose.Position;

            Vector3 nearest = blasts[0];
            float nearestSquared = Vector3.DistanceSquared(position, nearest);

            for (int i = 1; i < blasts.Count; i++)
            {
                float squared = Vector3.DistanceSquared(position, blasts[i]);
                if (squared >= nearestSquared) continue;

                nearestSquared = squared;
                nearest = blasts[i];
            }

            float distance = MathF.Sqrt(nearestSquared);

            //The rim's own speed, falling off as one over the distance beyond it — so an orphan standing just
            //outside the radius leaves at the speed the outermost victim did, and the two read as one shove.
            float rim = BLAST_SPEED * BLAST_EDGE_SPEED_FRACTION;
            float speed = MathF.Max(BLAST_ORPHAN_MIN_SPEED, rim * BLAST_RADIUS / MathF.Max(distance, BLAST_RADIUS));

            //Throw's guard, kept for Throw's reason, although an orphan can never stand on a centre.
            Vector3 direction = distance > 1e-4f ? (position - nearest) / distance : new Vector3(0f, -1f, 0f);

            ball.BallReference.Velocity.Linear += direction * speed;
        }
    }
}
