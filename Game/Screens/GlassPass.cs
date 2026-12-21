using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using System;
using System.Collections.Generic;

namespace BS3D.Screens
{
    /// <summary>What the front end does about its pass over the glass, from the <c>menuglass=</c> argument (#1214).</summary>
    internal enum MenuGlassMode
    {
        /// <summary>Now and then, wherever the tier bends what is behind the pane: what a player gets.</summary>
        Normal,

        /// <summary>Never: the menu as it was before #1214, for a before/after pair.</summary>
        Off,

        /// <summary>Every cycle's excursion is the pass over the glass, whatever the tier draws: the way to photograph one.</summary>
        Pass,
    }

    /// <summary>
    /// The geometry of the front end's pass over the glass (#1214): where the lens stands over the plate and what it looks at,
    /// how high it is at each moment of the excursion, and how that pose is mixed with the wide turn's. No device and no
    /// state, so the rules it must keep - never inside the plate or the cluster, never near a cable, never looking exactly
    /// straight down - are held by tests (<c>GlassPassTests</c>) on every shipped level and not by a reader's care.
    /// <para>
    /// <b>The one leg of the menu's flight that looks down.</b> The cluster's pass only ever looks up at the map (#599, the
    /// owner's ruling against a pass that "started too high and looked down on the map"); on 2026-11-20 the owner asked for
    /// this leg in so many words, a deliberate view of the map from above, nearly perpendicular and from a distance, closing
    /// in on the glass until the cut and what it bends are what the eye follows. The crane of the cluster's pass is untouched.
    /// </para>
    /// <para>
    /// <b>Over the plate the lens stands inside the four cables</b> (<c>CeilingRigging</c>: one at each corner, straight up
    /// to the roof or for <c>CeilingRigging.CABLE_RISE</c>), on a small circle about the island's axis, and looks
    /// <see cref="TILT"/> off straight down at the plate's top face. Coming in from the wide turn and going back out to it, it
    /// has to pass between two cables, so it does so through the <b>middle of a side</b>: the pass arrives over the middle of
    /// the side nearest the lens (<see cref="FirstBearing"/>), turns a quarter of the way round while it descends
    /// (<see cref="TURN"/>), and leaves over the middle of the next side, where the nearest cable is half a side away.
    /// </para>
    /// <para>
    /// <b>Then it looks at the glass at an angle</b> (#1372, the owner: once the camera has come close and looks down from above,
    /// it should go back a little and look at the ceiling from an angle as well, so the refraction stands out). From its lowest
    /// point the lens turns up and out through the middle of that side to look <see cref="SLANT"/> off the plate's normal at
    /// its centre, from far enough that the whole plate is in the frame and still most of it (the owner's second note,
    /// 2026-12-14: go further back, so the ceiling stays most of the shot; <see cref="SLANT_FAR_SHARE"/>), drifts along the side
    /// (<see cref="SLANT_DRIFT"/>), so what each facet of the cut bends moves across the cluster, and keeps backing off into
    /// the flight away (<see cref="SLANT_PULL"/>). Straight down the cut is a pattern over the balls; at an angle the shift of
    /// each facet stands out against the island and the cluster below.
    /// </para>
    /// <para>
    /// <b>One movement, not beats</b> (the owner's third note, 2026-12-14: the look at the ceiling read as several animations,
    /// the approach to the close look straight down, a move back to the whole plate, a return to straight down and a climb
    /// away, and it should be one smooth one). Every part of the pose is a smoothstep at rest at its ends, so where one part
    /// ends another is already moving: the descent and the turn begin before the approach arrives (<see cref="LEAD"/>), the
    /// slant before the descent is down (<see cref="SLANT_FROM"/>), the pull before the slant is full (<see cref="PULL_FROM"/>),
    /// and the retreat keeps the slant. The picture never moves at less than 29 % of the wide turn's own pace (<c>GlassPassTests</c>).
    /// </para>
    /// </summary>
    internal static class GlassPass
    {
        /// <summary>
        /// How far off straight down the lens looks over the plate. "Almost straight down" is the ask, and a little tilt
        /// is also what keeps the frame's orientation defined: the camera takes its right-hand side from the look crossed
        /// with the world's up (<c>RecoilCamera.Recalculate</c>), which has no answer for an exactly vertical look and snaps
        /// to a fixed axis there. Tilted towards the axis from the lens's side, the top of the frame is the far side of the
        /// plate, the same way round as the wide turn's, so coming over the top is a tip of the camera and not a roll.
        /// </summary>
        public static readonly float TILT = MathHelper.ToRadians(12f);

        /// <summary>
        /// How much horizontal air the lens keeps off a cable's axis while it stands over the plate. A cable is a ninth of a
        /// ball across, so a few units off the lens it is a bar across the frame; at this it is a line from the plate's
        /// corner to the frame's edge.
        /// </summary>
        public const float CABLE_AIR = 2.5f;

        /// <summary>
        /// How much of the frame's narrower half-angle the plate's footprint (its circumradius) fills from the far height:
        /// a little over half, so the far view is the map from above with its glass and the island round it, and the
        /// descent has somewhere to go. About 32 units over a twelve-wide field and 52 over a twenty-wide one, the frame's
        /// vertical half-angle being the narrower at any window wider than it is tall.
        /// </summary>
        public const float FAR_SHARE = 0.55f;

        /// <summary>
        /// How far before the approach's end the descent and the quarter turn begin, as a share of the approach (#1372, the
        /// owner's third note: the look at the ceiling read as several animations, each ending at rest before the next began,
        /// and it should be one). The closeness arrives at rest; the pass's own pose is already coming down and round by then,
        /// so the lens goes on over the top and down without a stop.
        /// </summary>
        public const float LEAD = 0.3f;

        /// <summary>
        /// Where in the close leg the descent reaches the near height, as a share of it. The move up and out to the slanted
        /// look has begun before it (<see cref="SLANT_FROM"/>), so the closest look straight down at the cut is the slow turn
        /// of one curve, not a stop.
        /// </summary>
        public const float DESCENT_SHARE = 0.42f;

        /// <summary>Where in the close leg the quarter turn (<see cref="TURN"/>) ends, at rest, half way up to the slanted look.</summary>
        public const float TURN_SHARE = 0.6f;

        /// <summary>
        /// How far off the plate's normal the slanted look looks at its centre (#1372): the middle of the 35 to 55 degrees the
        /// issue asked for. The cut's bend fades only past 78 degrees (<c>Glass.fxh</c>), so at this it is at full strength.
        /// </summary>
        public static readonly float SLANT = MathHelper.ToRadians(45f);

        /// <summary>
        /// How far from the plate's centre the slanted lens stands as it starts to back off (<see cref="PULL_FROM"/>), as a share of
        /// the far height (the height the whole plate is framed from, <see cref="FarHeight"/>): the owner, 2026-12-14, on the
        /// first slant, which stood 1.8 near heights off and filled the frame with a close-up of the cut: the camera should also
        /// go further back, so the ceiling is still most of the frame. Where the slant is full (<see cref="SLANT_TO"/>) the pull
        /// has taken it a fifth further, 14.8 units over a far height of 39.8, and the whole plate is in a frame as wide as 16:9 or
        /// wider, its four corners and their winches in it, at 0.95 of the frame's half-height at the furthest, and still most of
        /// it. At 0.30 a corner touched the frame's edge (GlassPassTests, #1372).
        /// </summary>
        public const float SLANT_FAR_SHARE = 0.31f;

        /// <summary>
        /// The least distance of the slanted lens from the plate's centre, as a multiple of the near height: the first slant's
        /// own (#1372), for a low roof whose far height leaves less. Medium's higher near height (<c>GLASS_NEAR_HEIGHT_MEDIUM</c>)
        /// takes it further, where the frame is the cheaper for it.
        /// </summary>
        public const float SLANT_BACK = 1.8f;

        /// <summary>
        /// Where in the close leg the move up and out to the slanted look begins, as a share of it: before the descent is over
        /// (<see cref="DESCENT_SHARE"/>), so the lens turns out of its lowest point instead of stopping in it.
        /// </summary>
        public const float SLANT_FROM = 0.32f;

        /// <summary>Where in the close leg the lens is wholly in the slanted look (<see cref="SLANT"/>), smoothstepped from <see cref="SLANT_FROM"/>.</summary>
        public const float SLANT_TO = 0.8f;

        /// <summary>
        /// How much further than <see cref="SlantDistance"/> the slanted lens has backed off by the retreat's end, as a share of
        /// it, smoothstepped from <see cref="PULL_FROM"/> (<see cref="Pull"/>). The flight away grows out of the slanted look, so
        /// the retreat, whose closeness leaves the close leg at rest, never meets a camera standing still; and the retreat keeps
        /// the slant, with no climb back to the look straight down. Under a roof the far height caps the lens, and the pull
        /// takes it out instead of up: from a nearer lens the closeness's fall cut the rim of Helix's plate under a low roof in
        /// a 2.4:1 window at a pull of 0.35 (<c>GlassPassTests</c>). At 0.8 the camera keeps 1.46 off the box the map stands
        /// in, and the picture never moves at less than 29 % of the wide turn's own pace, the slowest at the retreat's start,
        /// where the closeness leaves at rest; at 0.5 that was 21 %.
        /// </summary>
        public const float SLANT_PULL = 0.8f;

        /// <summary>
        /// Where in the close leg the slanted lens begins to back off (<see cref="SLANT_PULL"/>): while it is still rising into the
        /// slant, so the end of the rise, which comes to rest, is carried by the pull.
        /// </summary>
        public const float PULL_FROM = 0.55f;

        /// <summary>
        /// How far each way along the side the slanted lens drifts, in units: from one side of the middle to the other across
        /// the slanted look and the retreat, held <see cref="CABLE_AIR"/> off the side's cables.
        /// </summary>
        public const float SLANT_DRIFT = 2.5f;

        /// <summary>How far round the axis the lens turns across the close leg: a quarter, from the middle of one side to the next.</summary>
        public static readonly float TURN = MathHelper.PiOver2;

        /// <summary>
        /// How far under a roof (the cavern's vault, the Big Top's canvas; <c>SceneRenderer.RoofAbove</c>) the lens stays:
        /// the far height is capped there.
        /// </summary>
        public const float ROOF_AIR = 8f;

        /// <summary>
        /// How far over a plate's top face a lens has to stand to be clear of everything hung from it (<see cref="ClearAbove"/>):
        /// over the winches at its corners, which stand a little short of a unit on the glass.
        /// </summary>
        public const float HANG_ABOVE = 1.5f;

        /// <summary>And how far off each cable's axis, horizontally, for <see cref="ClearAbove"/>.</summary>
        public const float HANG_CABLE_AIR = 1f;

        /// <summary>
        /// Where in an excursion the camera is, as one reversible scalar: 0 out on the wide turn, 1 at the pass. Smoothstepped
        /// at both ends, so the flight leaves the wide leg at rest and arrives at rest. <paramref name="since"/> is the time
        /// since the wide leg ended. Every excursion's shape, the cluster's and the gun's as well (<c>BackdropScreen.Closeness</c>).
        /// </summary>
        public static float Closeness(float since, float approach, float close, float retreat)
        {
            if (since <= 0f) return 0f;
            if (since < approach) return MathHelper.SmoothStep(0f, 1f, since / approach);

            since -= approach;
            if (since < close) return 1f;

            return MathHelper.SmoothStep(1f, 0f, MathHelper.Clamp((since - close) / retreat, 0f, 1f));
        }

        //A smoothstep from 0 at from to 1 at to, held at either end
        private static float Ease(float since, float from, float to) =>
            MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((since - from) / (to - from), 0f, 1f));

        /// <summary>
        /// How far down towards the glass the pass is: 0 at the far height, 1 at the near height, from <see cref="LEAD"/> of the
        /// approach before its end to <see cref="DESCENT_SHARE"/> of the close leg, and held there: from then on the slanted
        /// look (<see cref="Slant"/>) stands the lens off the glass, and the retreat flies out of that.
        /// </summary>
        public static float Depth(float since, float approach, float close) =>
            Ease(since, approach * (1f - LEAD), approach + close * DESCENT_SHARE);

        /// <summary>
        /// How far through its quarter turn the pass is (<see cref="TURN"/>): from where the descent begins to
        /// <see cref="TURN_SHARE"/> of the close leg, at rest at both ends, so the lens backs off through the middle of a side.
        /// </summary>
        public static float Turn(float since, float approach, float close) =>
            Ease(since, approach * (1f - LEAD), approach + close * TURN_SHARE);

        /// <summary>
        /// How far into the slanted look the pass is (#1372): 0 until <see cref="SLANT_FROM"/> of the close leg, 1 from
        /// <see cref="SLANT_TO"/>, and held through the retreat, which flies out of it.
        /// </summary>
        public static float Slant(float since, float approach, float close) =>
            Ease(since, approach + close * SLANT_FROM, approach + close * SLANT_TO);

        /// <summary>
        /// Where along the side the slanted lens is, from -1 to 1 (#1372): from <see cref="SLANT_FROM"/> of the close leg to the
        /// retreat's end, at rest at both ends.
        /// </summary>
        public static float Drift(float since, float approach, float close, float retreat) =>
            Ease(since, approach + close * SLANT_FROM, approach + close + retreat) * 2f - 1f;

        /// <summary>
        /// How far the slanted lens has backed off past <see cref="SlantDistance"/>, as a multiple of it (#1372): 1 until
        /// <see cref="PULL_FROM"/> of the close leg, smoothstepped to 1 + <see cref="SLANT_PULL"/> at the retreat's end.
        /// </summary>
        public static float Pull(float since, float approach, float close, float retreat) =>
            1f + SLANT_PULL * Ease(since, approach + close * PULL_FROM, approach + close + retreat);

        /// <summary>
        /// The lens's height over the plate's top face at <paramref name="depth"/>: geometric between the two heights rather
        /// than linear, so the glass grows in the frame at a steady rate all the way down instead of rushing at the end.
        /// </summary>
        public static float HeightAt(float far, float near, float depth) => far * MathF.Pow(near / far, depth);

        /// <summary>
        /// The far height over the plate's top face: <paramref name="plateReach"/> (the footprint's circumradius) framed to
        /// <see cref="FAR_SHARE"/> of <paramref name="narrowHalfAngle"/>, so the plate is whole at any bearing and any window shape.
        /// </summary>
        public static float FarHeight(float plateReach, float narrowHalfAngle) =>
            plateReach / MathF.Sin(narrowHalfAngle * FAR_SHARE);

        /// <summary>
        /// The bearing the pass arrives over: the middle of the plate's side nearest <paramref name="bearing"/>. The plate is
        /// never turned, so its sides face the axes and their middles are the multiples of a right angle.
        /// </summary>
        public static float FirstBearing(float bearing) =>
            MathF.Round(bearing / MathHelper.PiOver2) * MathHelper.PiOver2;

        /// <summary>
        /// The lens over the plate and its aim, <paramref name="height"/> over the top face at <paramref name="plateTopY"/>,
        /// on the side of <paramref name="bearing"/>. The lens stands out along the bearing far enough to look
        /// <see cref="TILT"/> down at the plate's centre - or, where that would bring it within <see cref="CABLE_AIR"/> of a
        /// cable (<paramref name="cableReach"/>, how far the cables stand off the axis), no further out than that, and the aim
        /// moves past the centre by the rest so the tilt is the same.
        /// </summary>
        public static void Pose(float plateTopY, float cableReach, float height, float bearing, out Vector3 lens, out Vector3 target)
        {
            Vector3 outward = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing));

            float reach = height * MathF.Tan(TILT);
            float offset = MathF.Min(reach, MathF.Max(cableReach - CABLE_AIR, 0f));

            lens = outward * offset + Vector3.Up * (plateTopY + height);
            target = -outward * (reach - offset) + Vector3.Up * plateTopY;
        }

        /// <summary>
        /// The slanted look's lens and aim (#1372): <paramref name="distance"/> from the plate's centre at <see cref="SLANT"/>
        /// off its normal, out over the middle of the side at <paramref name="bearing"/> (a multiple of a right angle, as
        /// <see cref="FirstBearing"/> and <see cref="TURN"/> keep it), and <paramref name="drift"/> (-1 to 1) of
        /// <see cref="SLANT_DRIFT"/> along that side, held <see cref="CABLE_AIR"/> inside its cables (<paramref name="cableX"/>,
        /// <paramref name="cableZ"/>). The aim follows half the drift, so the lens moves along the side and the look turns a
        /// little with it.
        /// </summary>
        public static void SlantPose(float plateTopY, float cableX, float cableZ, float distance, float bearing, float drift,
            out Vector3 lens, out Vector3 target)
        {
            Vector3 outward = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing));
            Vector3 along = new(-outward.Z, 0f, outward.X);

            //The side's own cables stand this far along it either way of its middle
            float halfSide = MathF.Abs(outward.X) > MathF.Abs(outward.Z) ? cableZ : cableX;
            float slide = drift * MathF.Min(SLANT_DRIFT, MathF.Max(halfSide - CABLE_AIR, 0f));

            lens = outward * (distance * MathF.Sin(SLANT)) + along * slide + Vector3.Up * (plateTopY + distance * MathF.Cos(SLANT));
            target = along * (slide * 0.5f) + Vector3.Up * plateTopY;
        }

        /// <summary>
        /// How far from the plate's centre the slanted lens stands (#1372): <see cref="SLANT_FAR_SHARE"/> of the far height,
        /// never nearer than <see cref="SLANT_BACK"/> near heights, and never higher over the face than the far height, which
        /// is under the roof.
        /// </summary>
        public static float SlantDistance(float far, float near) =>
            MathF.Min(MathF.Max(far * SLANT_FAR_SHARE, near * SLANT_BACK), far / MathF.Cos(SLANT));

        /// <summary>
        /// The lens over the plate and its aim at <paramref name="since"/> into the excursion, and the lens's own bearing about
        /// the axis, which <see cref="Blend"/> steers by: the descent and the quarter turn (<see cref="Pose"/> at
        /// <see cref="Depth"/>'s height between <paramref name="far"/> and <paramref name="near"/>), mixed by
        /// <see cref="Slant"/> with the slanted look (<see cref="SlantPose"/>) over the side the turn has reached. The slanted
        /// lens stands <see cref="SlantDistance"/> from the centre times <see cref="Pull"/>. The one composition the front end
        /// flies and the tests fly.
        /// </summary>
        public static void Fly(float since, float approach, float close, float retreat, float far, float near, float plateTopY,
            float cableX, float cableZ, float firstBearing, out Vector3 lens, out Vector3 target, out float lensBearing)
        {
            float height = HeightAt(far, near, Depth(since, approach, close));
            float bearing = firstBearing + TURN * Turn(since, approach, close);
            Pose(plateTopY, MathF.Sqrt(cableX * cableX + cableZ * cableZ), height, bearing, out lens, out target);

            float slant = Slant(since, approach, close);
            if (slant > 0f)
            {
                float distance = SlantDistance(far, near) * Pull(since, approach, close, retreat);
                SlantPose(plateTopY, cableX, cableZ, distance, bearing, Drift(since, approach, close, retreat),
                    out Vector3 slantLens, out Vector3 slantTarget);

                //Never lower than the lens over the glass while the two mix, and never over the far height, which is under
                //the roof: backing off at the slant's angle would otherwise take it into the cavern's vault
                slantLens.Y = MathHelper.Clamp(slantLens.Y, lens.Y, plateTopY + far);

                lens = Vector3.Lerp(lens, slantLens, slant);
                target = Vector3.Lerp(target, slantTarget, slant);
            }

            //The lens's own bearing, read off the side's: Pose stands it out along the bearing and the drift moves it along the
            //side, never past the axis, so it is within a quarter turn of the side's
            Vector3 outward = new(MathF.Cos(bearing), 0f, MathF.Sin(bearing));
            Vector3 along = new(-outward.Z, 0f, outward.X);
            lensBearing = bearing + MathF.Atan2(Vector3.Dot(lens, along), Vector3.Dot(lens, outward));
        }

        /// <summary>
        /// How far about the axis <see cref="Cover"/> looks (#1324): what the close frame takes in. A lens at the near heights
        /// sees 2.6 to 4 units either way of the frame's middle at the top level's crowns, wider down the cluster and wider
        /// across a landscape frame than up it, and the frame turns a quarter round. At 5 the cover put seven captured close
        /// frames (Harlequin, Six, Juggler, Elephant, Sierpinski, Ship, Trellis over the meadow) in the order of how much of each
        /// was balls; at 3 it ranked Harlequin, whose middle is an open shaft with balls all round it, last.
        /// </summary>
        public const float COVER_REACH = 5f;

        /// <summary>
        /// The least <see cref="Cover"/> for the pass to be flown: under it the close frame is the cut over the floor with next to
        /// nothing of the cluster's colour behind it, and the cluster's pass flies instead. A guard below every shipped level: the
        /// thinnest are the flat pictures of the Gallery (an Extras chapter since #1387) at 0.28 (Elephant, Heart, Star), whose close frame is a band of
        /// balls across the floor, and Trapeze at 0.26; a level a ball thick in a single row covers about a tenth.
        /// </summary>
        public const float COVER_LEAST = 0.2f;

        //The disc is sampled on a grid this fine: a quarter of a ball's radius
        private const float COVER_STEP = 0.125f;

        /// <summary>
        /// Where a map has a ball under the plate (#1324): the horizontal centre of every ball at any level, hung at
        /// <paramref name="offset"/> (a centred map's positions plus its hang are where the front end draws them,
        /// <c>BallDrawFrame.AddMap</c>), the balls of one column given once.
        /// </summary>
        public static List<Vector2> Columns(BallsMap map, Vector3 offset)
        {
            List<Vector2> columns = new();
            StaticBall[,,] balls = map?.GetStaticBallsArray();
            if (balls == null) return columns;

            XZLevel size = map.GetStaticBallsArraySize();
            HashSet<(int, int)> seen = new();
            for (int level = 0; level < size.Level; level++)
                for (int x = 0; x < size.X; x++)
                    for (int z = 0; z < size.Z; z++)
                    {
                        StaticBall ball = balls[x, z, level];
                        if (ball == null) continue;

                        Vector2 at = new(ball.Position.X + offset.X, ball.Position.Z + offset.Z);
                        if (seen.Add(((int)MathF.Round(at.X * 2f), (int)MathF.Round(at.Y * 2f)))) columns.Add(at);
                    }

            return columns;
        }

        /// <summary>
        /// The share of the disc <see cref="COVER_REACH"/> about the axis under which a straight-down ray meets a ball of
        /// <paramref name="columns"/> (<see cref="Columns"/>) at some level: how much of what the close frame looks down at
        /// through the cut is the cluster's colour and how much the floor. Every level counts, not the top ones alone: down a
        /// nearly vertical look the lens sees the lower levels through an open middle, and a descent moved over the top three
        /// levels' balls instead put the plate's edge and the floor into the frames of Breach, Trophy, Solitaire and Web, which
        /// the axis had filled with balls. Once per hung map, not per frame.
        /// </summary>
        public static float Cover(IReadOnlyList<Vector2> columns)
        {
            List<Vector2> near = new();
            float within = COVER_REACH + BallRenderSet.BALL_RADIUS;
            for (int i = 0; i < columns.Count; i++)
                if (columns[i].LengthSquared() <= within * within) near.Add(columns[i]);

            int samples = 0, covered = 0;
            int steps = (int)MathF.Ceiling(COVER_REACH / COVER_STEP);
            float radius2 = BallRenderSet.BALL_RADIUS * BallRenderSet.BALL_RADIUS;

            for (int i = -steps; i <= steps; i++)
                for (int j = -steps; j <= steps; j++)
                {
                    Vector2 at = new(i * COVER_STEP, j * COVER_STEP);
                    if (at.LengthSquared() > COVER_REACH * COVER_REACH) continue;

                    samples++;
                    for (int k = 0; k < near.Count; k++)
                        if (Vector2.DistanceSquared(near[k], at) <= radius2)
                        {
                            covered++;
                            break;
                        }
                }

            return samples == 0 ? 0f : covered / (float)samples;
        }

        /// <summary>
        /// Mixes the wide pose (<paramref name="position"/>, <paramref name="target"/>, <paramref name="fieldOfView"/>, the lens
        /// at bearing <paramref name="angle"/>) with the pass's (<paramref name="lens"/>, <paramref name="aim"/>,
        /// <paramref name="fov"/>) by <paramref name="closeness"/>. <b>Polar about the island's axis</b>, as the gun's pass is:
        /// the reach, the bearing and the height each linearly, the bearing by <paramref name="swing"/> (the pass's bearing
        /// less the wide turn's, carried unwrapped so it never jumps the other way round). A straight line from the wide
        /// stand-off to the lens over the plate would be no different here, but the bearing has to be steered between the
        /// cables, and a polar blend is what steers it.
        /// </summary>
        public static void Blend(float closeness, float angle, float swing, Vector3 lens, Vector3 aim, float fov,
            ref Vector3 position, ref Vector3 target, ref float fieldOfView)
        {
            float wideReach = MathF.Sqrt(position.X * position.X + position.Z * position.Z);
            float glassReach = MathF.Sqrt(lens.X * lens.X + lens.Z * lens.Z);
            float reach = MathHelper.Lerp(wideReach, glassReach, closeness);
            float bearing = angle + closeness * swing;

            position = new Vector3(MathF.Cos(bearing) * reach, MathHelper.Lerp(position.Y, lens.Y, closeness), MathF.Sin(bearing) * reach);
            target = Vector3.Lerp(target, aim, closeness);
            fieldOfView = MathHelper.Lerp(fieldOfView, fov, closeness);
        }

        /// <summary>The reading of <paramref name="raw"/> nearest <paramref name="previous"/> among its 2-pi-apart readings.</summary>
        public static float Unwrap(float previous, float raw) =>
            raw + MathHelper.TwoPi * MathF.Round((previous - raw) / MathHelper.TwoPi);

        /// <summary>
        /// Whether <paramref name="lens"/> stands clear of a plate whose top face is at <paramref name="plateTopY"/> from
        /// above: <see cref="HANG_ABOVE"/> over the face, and <see cref="HANG_CABLE_AIR"/> off each of the four cables
        /// (<paramref name="cableX"/>, <paramref name="cableZ"/> off the axis, mirrored). Everything a map hangs is under the
        /// face but the winches on it and the cables over it, so a lens that clears those is not inside the map - which is
        /// what the front end asks before it hangs one (#408), and the one way a lens over the glass is clear of it.
        /// </summary>
        public static bool ClearAbove(Vector3 lens, float plateTopY, float cableX, float cableZ)
        {
            if (lens.Y < plateTopY + HANG_ABOVE) return false;

            float dx = MathF.Abs(lens.X) - cableX, dz = MathF.Abs(lens.Z) - cableZ;

            //The nearest of the four cables is the one in the lens's own quadrant
            return dx * dx + dz * dz >= HANG_CABLE_AIR * HANG_CABLE_AIR;
        }
    }
}
