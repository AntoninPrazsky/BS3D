using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;
using System.Collections.Generic;

namespace Prazsky.BS3D.Physics
{
    //The frozen ball's rule (#329): the ring of ice round a matched group thaws. ReleaseSameTypeCluster calls it;
    //that, the building, the handle bookkeeping and ResolveDisconnected, the pass every removal ends in, are in
    //BallsConstraintsBuilder.cs. Its look is BallRenderSet.Frozen.cs.
    public static partial class BallsConstraintsBuilder
    {
        /// <summary>
        /// How long a thawing ball takes to cross from ice to its own colour, in seconds (#329). The glass
        /// colouring's <c>ClusterCollector.COLOUR_FADE_SECONDS</c> exactly, and deliberately so: they are the
        /// same event seen twice — a ball stopping being one kind and becoming an ordinary one — and two
        /// different durations for that would read as two different mechanics.
        /// </summary>
        public const float THAW_FADE_SECONDS = 0.35f;

        /// <summary>
        /// <see cref="ReleaseSameTypeCluster"/>'s thaw, split out so the rule reads as one thing: the map
        /// decides <b>which</b> cells (<see cref="BallsMap.ThawFrozenBesideGroup"/>, one ring around the group),
        /// and this mirrors each of them onto the physics side and starts its crossing.
        /// <para>
        /// <b>The map and the physics array have to move together</b> — that is #323's own rule and it is not a
        /// nicety here: the flood fill reads the map and the draw reads the physics ball, so a cell thawed in
        /// one and not the other is a ball that matches but is still drawn in ice, for the rest of the level.
        /// </para>
        /// <para>
        /// The scratch list is reused, so a release with no ice near it allocates nothing after the first one.
        /// It is <b>per thread</b> (#585): a landing is resolved inside one simulation step and one simulation
        /// is driven from one thread, so one list per thread is enough — and a second world stepped on another
        /// thread (a parallel probe, the logic tests' runner) gets lists of its own instead of corrupting this
        /// one's. They were plain statics until #585, which was safe only while there was one world at a time.
        /// </para>
        /// </summary>
        private static List<XZLevel> _thawScratch => t_thawScratch ??= new(12);

        [ThreadStatic] private static List<XZLevel> t_thawScratch;

        /// <inheritdoc cref="_thawScratch"/>
        private static void ThawFrozen(List<XZLevel> cluster, PhysicsBall[,,] physicsBalls, BallsMap map,
            List<XZLevel> thawedInto)
        {
            List<XZLevel> thawed = thawedInto ?? _thawScratch;

            if (map.ThawFrozenBesideGroup(cluster, thawed) == 0) return;

            for (int i = 0; i < thawed.Count; i++)
            {
                XZLevel at = thawed[i];
                PhysicsBall ball = physicsBalls[at.X, at.Z, at.Level];
                if (ball == null) continue;

                ball.Kind = BallKind.Normal;
                ball.ThawFadeRemaining = THAW_FADE_SECONDS;
            }
        }
    }
}
