using Microsoft.Xna.Framework;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;

namespace Prazsky.BS3D.Levels
{
    /// <summary>
    /// <b>Where a level's field meets the world, and where that world stops forgiving it</b> — the hang
    /// height, the death line, and the rule that decides whether a ball under the line has lost the level.
    /// <para>
    /// It stood in <c>GameplayScreen</c> alone until #301/#302, and it had to come out for one reason: the
    /// level generator now <i>hangs a level in a real simulation</i> to find out whether the remainder sags
    /// after a group is shot off (<c>Tools/LevelGen</c>'s sag gate). A gate that hangs a cluster somewhere
    /// else, or forgives a dip differently, answers a question about a different game — which is exactly the
    /// fault #288 was closed on, an arithmetic that was correct about the wrong moment. So the two callers
    /// share the figures rather than agreeing to keep two copies in step.
    /// </para>
    /// <para>
    /// It lives beside <see cref="Level"/> rather than in <c>Prazsky.Core</c> because it is about <i>this</i>
    /// game's field: a <see cref="BallsMap"/> hung over the arena's island. It reaches into
    /// <see cref="ArenaIsland"/> for the one figure the line is stated against, which is a reference
    /// <c>Prazsky.BS3D</c> already carries.
    /// </para>
    /// </summary>
    public static class ClusterHang
    {
        /// <summary>
        /// The height the field's topmost level hangs at, in lattice levels — for every field shallow enough
        /// that hanging it here keeps its bottom level clear of the death line; a deeper one is raised past it
        /// (see <see cref="FIELD_FLOOR_MARGIN"/>). It is where the game's previously hard-coded field put its
        /// top, kept exactly so the camera, the gun and the ceiling frame a loaded level the way they framed
        /// that one.
        /// </summary>
        public const int FIELD_TOP_LEVELS = 8;

        /// <inheritdoc cref="FIELD_TOP_LEVELS"/>
        public static readonly float FIELD_TOP_Y = FIELD_TOP_LEVELS / Constants.SQRT_TWO;

        /// <summary>
        /// The least the field's <b>bottom</b> level clears the death line by, and what raises a deep field
        /// past <see cref="FIELD_TOP_Y"/>: a ball's radius, so a ball hung in the field's lowest cell rests
        /// its surface exactly on the line — alive, one descent from loss. It makes the whole field playable
        /// by construction however deep it is, and turns the empty levels an author leaves under a layout
        /// into the level's starting clearance instead of dead space past the line.
        /// <para>
        /// Against the line's present seat the two branches of the max meet at a top level of ~17.9, so
        /// <b>every field up to 18 levels is pinned</b> at <see cref="FIELD_TOP_Y"/> — the whole shipped pack
        /// but the tall ones — and 19 is the first raised.
        /// </para>
        /// </summary>
        public const float FIELD_FLOOR_MARGIN = Constants.HALF;

        /// <summary>
        /// <b>The death line.</b> A ball below this has lost the level — stated against the island rather than
        /// as a number of its own: one unit above the drain's rim, which is the island's top surface, so the
        /// line sits just clear of the funnel a lost cluster falls into.
        /// <para>
        /// It was −5.5 until the owner reported the fault that moved it — two units higher, well above the
        /// gun's barrel, where a cluster that merely <i>swung</i> dipped under it a few shots into a level and
        /// ended it. That lever is now spent: it cannot go below <c>ArenaIsland.TOP_Y + 1</c> without the
        /// laser net (half a unit lower again) drawing inside the island cap it is meant to hover over.
        /// </para>
        /// </summary>
        public const float DEATH_Y = ArenaIsland.TOP_Y + 1f;

        /// <summary>
        /// <b>How far past <see cref="DEATH_Y"/> a swing reaches</b> (#239): no longer a clause of the loss (#1334: every
        /// crossing, deep or shallow, has <see cref="BELOW_LINE_GRACE"/> to be rescued in), but the measured depth the net's
        /// touch re-arms against (<c>GameplayScreen.LINE_TOUCH_REARM</c>) and the margin the level generator reads a
        /// clearance against.
        /// <para>
        /// Both are measured, on Chest — the level it was reported on, and the second-heaviest cluster in the
        /// pack — by a probe that fired a shot every 0.7 s and stepped the ceiling every 2 s, then detrended
        /// the lowest ball against a centred moving average (the baseline descends all level, so a raw minimum
        /// reads the whole descent as one dip). 35 swings over 67 s: deepest 0.82 units below the trend,
        /// longest 0.76 s, median 0.40 s, 90th percentile 0.71 s. A dip shallower than a unit AND shorter than
        /// a second is a swing; anything deeper or longer is the cluster genuinely arriving. Until #1334 a ball more
        /// than this past the line lost on the frame it got there, with no window at all.
        /// </para>
        /// <para>
        /// <b>The shot's push (#1192) was measured against the unit and fits under it</b>: a pushed cluster's lowest ball
        /// went at most 0.17 deeper than the same landing's without the push (Pylon; Chest's own at most 0.03, so its
        /// deepest swing stays near 0.85), the deepest of each twin over six seconds compared, 32 landings on eight levels
        /// (<c>ShotPushTests</c>' report). The push swings the cluster sideways far more than down, and its swing is settled
        /// (<c>ShotPush.SETTLE_RATE</c>). A larger push, or one without the settle, is measured again against this.
        /// </para>
        /// </summary>
        public const float SWING_ALLOWANCE = 1f;

        /// <summary>
        /// <b>The rescue window: how long a crossing may be held under the line before the level is lost</b> (#239, #710,
        /// #1334), however deep it is. It is the player's <b>last chance</b>, the time to notice the cluster is under, aim and
        /// fire the shot that cuts the low part off, while the net is heard cutting (<c>ProceduralAudio.HoldLineCutting</c>);
        /// a frame back above the line closes it, and a swing (<see cref="SWING_ALLOWANCE"/>, at most 0.76 s) is forgiven
        /// with room to spare.
        /// <para>
        /// <b>Three seconds, the owner's figure</b> (2026-12-08, #1334): a part of the basket stretched under the line and
        /// he cut it loose with his next shot, which had left before the verdict and landed after it. It was a second
        /// (the longest swing on Chest and a little), 1.5 s from #710, and until #1334 a ball more than a unit under lost
        /// on that frame with no window at all, which is how he lost it.
        /// </para>
        /// <para>
        /// When it runs out the game locks the gun and waits for a shot already in the air before it asks the line
        /// again (<c>GameplayScreen.CheckLevelLost</c>), so no shot lands after a loss. The level generator's probes run
        /// this very rule (<c>SagProbe</c>), their player shooting every <c>SHOT_SECONDS</c> (1.6 s) through the window
        /// as a player does.
        /// </para>
        /// </summary>
        public const float BELOW_LINE_GRACE = 3f;

        /// <summary>
        /// <b>The field's floor where the glass has taken it</b>, in world Y: the height above which a released ball that
        /// has stopped is dead weight (#342, <c>ClusterCollector</c>'s mark) and is on the loose timeout (#1191,
        /// <c>LooseBallTimeout</c>), one figure for both so a ball that wears the mark is a ball the timeout takes. The
        /// lattice's lowest level as the load hung it (<see cref="FitWorldOffset"/>'s Y), lowered as far as the glass now
        /// hangs under its rest, since the bodies are dragged down with it, a step at a time.
        /// <para>
        /// <b>It follows the hang</b>: the load's floor alone stays put while every step takes the cluster lower, so late
        /// in a level a ball wedged on the cluster's lowest balls sat under it, never wore the mark and never went (on a
        /// 16-level field the load's floor is 2.5 units over the line, about four steps). <b>Never under the death
        /// line</b>: a field whose empty bottom levels the glass has dragged under the line would otherwise reach down to
        /// the island's stone, where a resting ball's centre is half a unit under the line (<see cref="ArenaIsland.TOP_Y"/>
        /// plus a radius at the highest, the line a unit over it), and time the balls on their way into the drain. Between
        /// the two only the cluster, or a crate a level stands there, can hold a ball up: the island's collider is the stone
        /// and the funnel (<c>FunnelPhysics</c>).
        /// </para>
        /// </summary>
        /// <param name="loadFloorY">Where the load hung the field's lowest level (<see cref="FitWorldOffset"/>'s Y).</param>
        /// <param name="glassBelowRest">How far the glass hangs under its rest now: every descent since the load.</param>
        public static float FieldFloorY(float loadFloorY, float glassBelowRest) =>
            MathF.Max(DEATH_Y, loadFloorY - glassBelowRest);

        /// <summary>
        /// The lattice-to-world offset a field is hung by, and the Y its topmost level ends up at.
        /// <para>
        /// Y hangs the top of the field at <see cref="FIELD_TOP_Y"/> — or higher, when the field is deep
        /// enough that its bottom level would start past the death line: a cell's height is its level index
        /// over √2, so without an offset every map would hang at its own depth rather than in one frame. The
        /// depth that matters is the <b>field's</b>, not the layout's: every cell has to be reachable without
        /// ending the level, or the empty levels an author left as growth room are a trap instead of a
        /// clearance.
        /// </para>
        /// <para>
        /// X and Z put the middle of the field's top level on the axis the gun orbits and the camera looks
        /// down, measured off the centred top level rather than assumed. <see cref="BallsMap.Center"/> centres on
        /// the top level's <i>balls</i>, so what is left here is how far the layout sits off the middle of its
        /// field — small, but not zero, and more than half a unit where a layout is inset unevenly. Until #561
        /// <c>Center</c> subtracted half the top level's extent rather than its midpoint and this was −6.5 to −8.5
        /// on the shipped levels. Everything that places a body has to add it, whatever its size — the ceiling
        /// anchor of a ball that attaches to the top level included (<c>BallsConstraintsBuilder.AttachBallToStructure</c>,
        /// which did not until #561).
        /// </para>
        /// </summary>
        public static Vector3 FitWorldOffset(BallsMap map, out float fieldTopY)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));

            XZLevel size = map.GetStaticBallsArraySize();
            byte topLevel = (byte)(size.Level - 1);

            //The residual the centring leaves: the midpoint of the top level's own cells, measured through
            //the map's public centred-position accessor rather than re-deriving its arithmetic here
            Vector3 nearCorner = map.GetRealCenteredPosition(new XZLevel(0, 0, topLevel));
            Vector3 farCorner = map.GetRealCenteredPosition(new XZLevel(size.X - 1, size.Z - 1, topLevel));

            fieldTopY = MathF.Max(FIELD_TOP_Y, DEATH_Y + FIELD_FLOOR_MARGIN + topLevel / Constants.SQRT_TWO);

            return new Vector3(
                -(nearCorner.X + farCorner.X) * Constants.HALF,
                fieldTopY - topLevel / Constants.SQRT_TWO,
                -(nearCorner.Z + farCorner.Z) * Constants.HALF);
        }
    }

    /// <summary>
    /// What the death line has to say about one frame's lowest ball. See
    /// <see cref="ClusterHang.BELOW_LINE_GRACE"/> for why a crossing is not immediately a loss.
    /// </summary>
    public enum ClusterLineVerdict
    {
        /// <summary>Above the line, or under it for less than the rescue window — the level goes on.</summary>
        Alive,

        /// <summary>Under the line, held there for the whole rescue window without once coming back up.</summary>
        HeldTooLong,
    }

    /// <summary>
    /// The death line's verdict as a <b>rule over time</b> rather than over one frame — the state the
    /// <see cref="ClusterHang.BELOW_LINE_GRACE"/> half of the pair needs, in the one copy the game and the
    /// level generator's sag gate both run.
    /// <para>
    /// A struct with one float in it: the game holds it in a field beside the rest of its per-level state,
    /// and the gate holds one per simulated run. Nothing here allocates or formats — the caller decides what
    /// a verdict is worth saying, which is what keeps this callable from a per-frame path.
    /// </para>
    /// </summary>
    public struct ClusterLineWatch
    {
        /// <summary>
        /// How long the cluster's lowest ball has been at or below the death line without once coming back
        /// up. Reset by the rule itself the moment it does, so it measures a <b>held</b> crossing rather than
        /// a total.
        /// </summary>
        public float BelowLineSeconds { get; private set; }

        /// <summary>Whether the cluster is under the line now, its rescue window running: what the net's cut is heard for.</summary>
        public readonly bool Cutting => BelowLineSeconds > 0f;

        /// <summary>Whether the rescue window has run out: the game's gun is locked from here until the line is asked again.</summary>
        public readonly bool WindowSpent => BelowLineSeconds >= ClusterHang.BELOW_LINE_GRACE;

        /// <summary>
        /// Reads this frame's lowest ball against the line and advances the rescue window.
        /// </summary>
        /// <param name="lowestBallY">World Y of the lowest ball still in the structure.</param>
        /// <param name="elapsed">
        /// <b>Real</b> seconds this frame — not a scaled simulation step. A swing takes the time it takes
        /// whatever the world is doing, so the grace it is measured against has to be wall time.
        /// </param>
        public ClusterLineVerdict Update(float lowestBallY, float elapsed)
        {
            //The line has to be HELD rather than merely touched, however deep (#1334). No reset is needed when a level
            //starts: every level begins with its cluster far above the line, so the first frame zeroes this.
            BelowLineSeconds = lowestBallY <= ClusterHang.DEATH_Y ? BelowLineSeconds + elapsed : 0f;

            return WindowSpent ? ClusterLineVerdict.HeldTooLong : ClusterLineVerdict.Alive;
        }
    }
}
