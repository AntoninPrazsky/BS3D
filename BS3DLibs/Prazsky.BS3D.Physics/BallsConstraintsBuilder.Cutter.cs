using BepuPhysics;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;
using System.Collections.Generic;

namespace Prazsky.BS3D.Physics
{
    //The cutter's rule (#213, #692): the storey cut, the one-ball cut for a flight that strayed, and the gun's
    //guard (IsCutProtected). The contact handler's LandCutter chooses between the two cuts; the disconnection
    //pass they end in is in BallsConstraintsBuilder.cs; the round's look is BallRenderSet.Cutter.cs.
    public static partial class BallsConstraintsBuilder
    {
        /// <summary>
        /// <b>The storey cut (#692):</b> destroys the struck ball's whole <b>storey</b> — every ball of its level joined to it
        /// through that level — and lets the disconnection pass find what that was holding up. The shot is the Cut power-up's
        /// round (<see cref="BallKind.Cutter"/>); this is what it does when it lands, in the shape every removal in this game
        /// takes — choose a set of cells, release them, run <see cref="ResolveDisconnected"/> over what is left — so it
        /// needed no new path.
        /// <para>
        /// <b>It cut one ball until #692, and that cut almost never paid</b>: the owner's playtest, "it does nothing, or at
        /// most disconnects a single ball", and `LevelGen --cuts` measured it — on 98 of the 100 levels that grant a Cut no
        /// strike anywhere freed three balls, since every ball hangs by up to twelve neighbours. His rule (2026-10-03): the
        /// whole storey at the place shot, <i>only the attached balls</i> — a flood over the struck level's own neighbours,
        /// so a separate clump on the same level stays. Its balls count as destroyed (his answer of 2026-10-04); what falls
        /// after is released as orphans, as from every removal. The top storeys are the gun's to refuse, not this method's:
        /// see <see cref="IsCutProtected"/>.
        /// </para>
        /// <para>
        /// <b>Anything in the storey goes, the rock included</b>: a rock is a wall no colour removes, and it is very often what
        /// an anchor-starved level hangs from. A <see cref="BallKind.Bomb"/> in it goes off instead of being destroyed
        /// quietly — reached, the rule the kind always meant — through <see cref="DetonateBombs"/>, whose own
        /// disconnection pass does the rest.
        /// </para>
        /// <para>
        /// A cell that holds nothing (the ball was already released by an earlier contact of the same step) is not an
        /// error and cuts nothing: it answers the default, which the landing reports as a shot that did nothing.
        /// </para>
        /// </summary>
        /// <param name="at">The struck ball's cell in the lattice.</param>
        /// <returns>No matches, the storey and anything else destroyed (a bomb's blast), and everything the disconnection
        /// pass then found hanging on nothing.</returns>
        public static BallsReleased CutBall(
            XZLevel at,
            PhysicsBall[,,] physicsBalls,
            BallsMap map,
            Simulation simulation,
            List<PhysicsBall> releasedInto,
            List<Detonation> detonationsInto = null)
        {
            XZLevel size = map.GetStaticBallsArraySize();
            StaticBall[,,] cells = map.GetStaticBallsArray();

            if (at.X < 0 || at.Z < 0 || at.Level < 0 || at.X >= size.X || at.Z >= size.Z || at.Level >= size.Level) return default;
            if (cells[at.X, at.Z, at.Level] == null) return default;

            //The storey: a flood from the struck cell over neighbours on its own level, marked on a grid of the level's
            //columns and rows (one level, so two indices say which cell; XZLevel has no equality of its own to hash)
            List<XZLevel> storey = _storeyScratch;
            if (t_storeySeen == null || t_storeySeen.GetLength(0) < size.X || t_storeySeen.GetLength(1) < size.Z)
                t_storeySeen = new bool[size.X, size.Z];
            bool[,] seen = t_storeySeen;

            storey.Clear();
            storey.Add(at);
            seen[at.X, at.Z] = true;

            for (int i = 0; i < storey.Count; i++)
                foreach (XZLevel neighbour in BallsMap.GetNeighboringCells(storey[i], size))
                {
                    if (neighbour.Level != at.Level || seen[neighbour.X, neighbour.Z]
                        || cells[neighbour.X, neighbour.Z, neighbour.Level] == null) continue;
                    seen[neighbour.X, neighbour.Z] = true;
                    storey.Add(neighbour);
                }

            foreach (XZLevel cell in storey) seen[cell.X, cell.Z] = false;

            //Its balls destroyed, each nudged off the lattice like a zapped ball (see ZAP_SPEED) and drawn falling; its
            //bombs kept for the blast
            _cutBombScratch.Clear();
            int destroyed = 0;

            foreach (XZLevel cell in storey)
            {
                if (cells[cell.X, cell.Z, cell.Level].Kind == BallKind.Bomb)
                {
                    _cutBombScratch.Add(cell);
                    continue;
                }

                PhysicsBall ball = physicsBalls[cell.X, cell.Z, cell.Level];
                ReleaseBall(cell, physicsBalls, map, simulation, size, _handleScratch, releasedInto);
                destroyed++;

                if (ball != null) Loosen(ball);
            }

            //And what was only held up by it, down the one path every removal shares - walked BEFORE the storey's bombs go off,
            //as a landing walks before it blasts: blasted first, a ball the cut had already let go of that stood in a blast's
            //radius was paid as destroyed (10) where it had fallen (20) (the review of #692). A storey bomb the walk itself
            //found hanging on nothing has gone off in it already (#396); the ones still standing go off after.
            BallsReleased fell = ResolveDisconnected(null, physicsBalls, map, simulation, size, _handleScratch, releasedInto,
                detonationsInto);

            for (int i = _cutBombScratch.Count - 1; i >= 0; i--)
                if (cells[_cutBombScratch[i].X, _cutBombScratch[i].Z, _cutBombScratch[i].Level] == null) _cutBombScratch.RemoveAt(i);

            BallsReleased blast = _cutBombScratch.Count > 0
                ? DetonateBombs(_cutBombScratch, physicsBalls, map, simulation, releasedInto, detonationsInto)
                : default;

            return new BallsReleased(0, fell.Orphaned + blast.Orphaned, destroyed + fell.Destroyed + blast.Destroyed);
        }

        /// <summary>
        /// Destroys the ONE ball at <paramref name="at"/> and lets the disconnection pass find what it held up — what the
        /// Cut did until #692 made it a storey. Kept for a cutter whose flight strayed into a protected storey (the contact
        /// handler's <c>LandCutter</c>), and for the tests that need exactly one ball taken out of a lattice (a freed
        /// anchor's handle, LatticeSoftnessTests). A bomb there goes off, as under the cutter.
        /// </summary>
        internal static BallsReleased DestroyBall(
            XZLevel at,
            PhysicsBall[,,] physicsBalls,
            BallsMap map,
            Simulation simulation,
            List<PhysicsBall> releasedInto)
        {
            XZLevel size = map.GetStaticBallsArraySize();
            StaticBall[,,] cells = map.GetStaticBallsArray();

            if (at.X < 0 || at.Z < 0 || at.Level < 0 || at.X >= size.X || at.Z >= size.Z || at.Level >= size.Level) return default;

            StaticBall struck = cells[at.X, at.Z, at.Level];
            if (struck == null) return default;

            if (struck.Kind == BallKind.Bomb)
            {
                _cutBombScratch.Clear();
                _cutBombScratch.Add(at);
                return DetonateBombs(_cutBombScratch, physicsBalls, map, simulation, releasedInto);
            }

            PhysicsBall ball = physicsBalls[at.X, at.Z, at.Level];
            ReleaseBall(at, physicsBalls, map, simulation, size, _handleScratch, releasedInto);
            if (ball != null) Loosen(ball);

            BallsReleased fell = ResolveDisconnected(null, physicsBalls, map, simulation, size, _handleScratch, releasedInto, null);
            return new BallsReleased(0, fell.Orphaned, 1 + fell.Destroyed);
        }

        /// <summary>
        /// Whether a cutter may not be fired at <paramref name="cell"/> (#692): whether the storey there and everything
        /// under it would be more than half the cluster's height, from its lowest ball to its highest
        /// (<see cref="CutReach.IsProtected"/>, the owner's rule of 2026-10-07). Until then it was the four storeys under
        /// the glass, his guard of 2026-10-05: unguarded, one strike on the top storey dropped the whole cluster on 88 of
        /// the 110 levels that grant a Cut (`LevelGen --cuts`), and four of them guarded matched half of an eight-storey
        /// cluster but let a cut take two thirds of a twelve-storey one and left a four-storey one nothing to cut.
        /// <b>The gun's rule, not <see cref="CutBall"/>'s</b>: the aim that would strike there is refused the way an aim past
        /// the elevation clamp is — the marks blink and the trigger answers with the dry "no" — so a cutter never leaves for
        /// one of these storeys. A flight that strays into one anyway (the cluster swung while it flew) takes the one ball it
        /// struck (<see cref="DestroyBall"/>, chosen by the contact handler) and not its storey.
        /// </summary>
        public static bool IsCutProtected(XZLevel cell, BallsMap map) => CutReach.IsProtected(cell, map);

        //Per thread like the other scratch lists (#585): a cut is asked of one landing at a time today, but the sag probe and the
        //tests run whole worlds side by side
        [ThreadStatic] private static List<XZLevel> t_cutBombScratch;
        private static List<XZLevel> _cutBombScratch => t_cutBombScratch ??= new(4);
        [ThreadStatic] private static List<XZLevel> t_storeyScratch;
        private static List<XZLevel> _storeyScratch => t_storeyScratch ??= new(64);
        [ThreadStatic] private static bool[,] t_storeySeen;

        /// <summary>How fast the cutter round is sent down once it has struck (#213): the released balls' own nudge, not a blast's shove.</summary>
        public const float CUT_DROP_SPEED = 1.6f;
    }
}
