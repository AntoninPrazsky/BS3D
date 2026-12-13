using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;
using System.Collections.Generic;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// What a shot did when it landed in the lattice — everything the game needs to answer for one attach, in
    /// one payload.
    /// <para>
    /// A struct rather than a longer and longer parameter list on <see cref="BallContactEventHandler.BallLanded"/>:
    /// the event started as "what fell", grew a world position for the floating score, then a ball type for its
    /// tint, then the cell for the ripple. Four positional arguments of which two are three-component vectors
    /// is a signature nobody can read at the call site, and the next thing this moment needs would make it five.
    /// </para>
    /// </summary>
    public readonly struct BallLanding
    {
        /// <summary>The group the shot completed and everything that fell with it. Zero of both means it stuck.</summary>
        public readonly BallsReleased Released;

        /// <summary>
        /// Where the ball came to rest, in <b>world</b> space — the cell it was snapped into, not the raw
        /// contact point a diameter off it and not the body position the constraints are about to drag. It is
        /// what a floating score rises from.
        /// </summary>
        public readonly Vector3 World;

        /// <summary>
        /// The shot ball's type, which is also the colour of whatever group it completed — a match is three or
        /// more of <i>one</i> colour touching, so there is only ever one colour to report.
        /// </summary>
        public readonly BallType Type;

        /// <summary>
        /// The same place in the <b>lattice</b> frame. The ripple walks outwards from here over the balls that
        /// touch each other, which is a question about the grid and cannot be asked of a world position.
        /// </summary>
        public readonly XZLevel Cell;

        /// <summary>
        /// How many <see cref="BallKind.Transparent"/> balls this landing coloured (#325) — zero on every
        /// landing that touched no glass, which is nearly all of them.
        /// <para>
        /// It is here because the colouring is <b>part of what the shot did</b>, and everything downstream that
        /// answers for a shot reads this struct. What reads it is the record: the count goes on the handler's
        /// own landing line, so a level whose glass is not being coloured says so in the log instead of being
        /// diagnosed from screenshots.
        /// </para>
        /// <para>
        /// <b>The score reads <see cref="ColouredReleased"/>, not this</b>. A colouring is worth points exactly when it
        /// <i>releases</i> something (the owner's ruling of 2026-09-01, which stands): the glass balls this landing coloured
        /// are ordinary balls of that colour by the time the group check runs, so a group they complete arrives in
        /// <c>Released.Matched</c> with them in it. A colouring that completes nothing scores <b>nothing</b>: one glass ball
        /// turned red beside no red is a shot that stuck, and <c>ScoreKeeper.Landed</c> reads it as one through the
        /// <c>matched &lt;= 0</c> door. What changed with #1302 is the price of the glass that does leave.
        /// </para>
        /// </summary>
        public readonly int Coloured;

        /// <summary>
        /// How many of the <see cref="Coloured"/> left with the group the shot completed (#1302): they are counted in
        /// <c>Released.Matched</c> and paid at <c>ScoreKeeper.GlassBallPoints</c>, the falling rate, instead of the
        /// matched one, so a shot through glass never pays less than the shot beside it. Zero when the colouring completed
        /// nothing. Counted off the cells as the match left them, before the zap, the acid or a blast could take
        /// anything, so it is the match's glass and nothing else's.
        /// </summary>
        public readonly int ColouredReleased;

        /// <summary>
        /// How many <see cref="BallKind.Frozen"/> balls this landing thawed (#329) — the ice its released
        /// group broke, and zero on every landing that completed no group or stood next to none, which is
        /// nearly all of them.
        /// <para>
        /// It rides beside <see cref="Coloured"/> because it is the same sort of fact — part of what the shot
        /// <b>did</b>, needed by everything downstream that answers for a shot — but the two are not
        /// interchangeable and a caller must not read one for the other: a colouring happens on the landing and
        /// <i>before</i> the group is counted, a thaw happens on the release and after it. That is why one can
        /// grow the group the shot completes and the other never can.
        /// </para>
        /// <para>
        /// <b>The score does not read it</b>, on <see cref="Coloured"/>'s ruling exactly and by the same
        /// arithmetic: the balls this thawed are not in <see cref="Released"/>, so the shot is paid for the
        /// group it actually completed and the ice it opened pays on the shot that takes it. Paying for a thaw
        /// here would pay the player twice for the same wall.
        /// </para>
        /// </summary>
        public readonly int Thawed;

        /// <summary>
        /// Every bomb this landing set off (#389), in the order the chain reached them — empty on every landing
        /// that armed none, which is nearly all of them. Never null.
        /// <para>
        /// It is here because <see cref="World"/> cannot answer a blast: that is the cell the shot stuck to, which
        /// stands <i>beside</i> a bomb and never on one, and a chain goes off up to several radii away from it.
        /// </para>
        /// <para>
        /// <b>⚠ It is the handler's own list, and it is valid for the duration of the <c>BallLanded</c> call and
        /// not a frame longer</b>: the next landing clears and refills it. Everything that answers a blast reads it
        /// inside that call, and anything that has to outlast it — a chain staggered over a few hundred
        /// milliseconds — copies what it needs. Handed out rather than copied here because a landing is the one
        /// moment in the game that must not stall, and a fresh array per shot would be an allocation on it for a
        /// list that is empty almost every time.
        /// </para>
        /// </summary>
        public readonly IReadOnlyList<Detonation> Detonations;

        /// <summary>
        /// What the shot was fired as (#766, #1273): <see cref="BallKind.Cutter"/> for a cutter's strike, whose
        /// <see cref="Type"/> is the colour dealt into its slot and must not be shown (it completes no group);
        /// <see cref="BallKind.Wildcard"/> for a rainbow ball, whose <see cref="Type"/> is the colour it took where it landed
        /// (the ball itself is an ordinary one by now); <see cref="BallKind.Normal"/> else.
        /// </summary>
        public readonly BallKind Kind;

        /// <summary>
        /// Which way the shot was flying when it struck, unit, world space (#767's verdict): the velocity the striking step
        /// began with, before any contact of that step turned it. A cutter's strike draws its slash square to it. Zero where
        /// nothing needs it, which is every landing but a cutter's.
        /// </summary>
        public readonly Vector3 ShotDirection;

        /// <summary>
        /// The push the shot gave the balls still hanging round where it struck (#1192, <see cref="ShotPush"/>): how many it
        /// reached and the momentum it handed them. <see cref="ShotPush.Result.None"/> when nothing was left to take it.
        /// </summary>
        public readonly ShotPush.Result Push;

        /// <summary>
        /// For a landing on the field's top level, how far open its glass socket stood as it was made (#1352,
        /// <see cref="BallsConstraintsBuilder.CeilingSocketGap"/>): the haul the solver then makes, up to the glass, of the
        /// ball and the group it joined, never more than <see cref="ShotPlacement.MAX_GLASS_HAUL"/> since the solve refuses a
        /// longer one (<see cref="ShotPlacement.RefusesTopLevel"/>). Null for any other cell. What the shot log prints; nothing
        /// plays off it.
        /// </summary>
        public readonly float? GlassGap;

        public BallLanding(BallsReleased released, Vector3 world, BallType type, XZLevel cell, int coloured = 0,
            int thawed = 0, IReadOnlyList<Detonation> detonations = null, BallKind kind = BallKind.Normal,
            Vector3 shotDirection = default, ShotPush.Result push = default, int colouredReleased = 0, float? glassGap = null)
        {
            GlassGap = glassGap;
            ColouredReleased = colouredReleased;
            Push = push;
            Released = released;
            World = world;
            Type = type;
            Cell = cell;
            Coloured = coloured;
            Thawed = thawed;
            Detonations = detonations ?? Array.Empty<Detonation>();
            Kind = kind;
            ShotDirection = shotDirection;
        }
    }
}
