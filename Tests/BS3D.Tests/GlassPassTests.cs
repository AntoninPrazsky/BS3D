using BS3D.Screens;
using Microsoft.Xna.Framework;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.GameStructure.DataBags;
using Prazsky.BS3D.Levels;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The front end's pass over the glass (#1214): the rules <see cref="GlassPass"/> keeps by construction, held where a
    /// reader's care could not hold them. Over the plate the lens looks a fixed tilt off straight down and keeps its air off the
    /// four cables; the excursion's heights run far, down, at the glass, and back up on the closeness's own curve; and on every
    /// shipped level, at three window shapes, from every bearing the wide turn can begin it at and at both ends of every roll,
    /// the whole flight - the blend with the wide turn included - stays clear of the plate, the cluster and the cables, never
    /// jumps, and never looks straight down or flips the frame.
    /// </summary>
    public class GlassPassTests(ITestOutputHelper output)
    {
        //The menu camera's own figures, which live in BackdropScreen (a screen the tests cannot build): its lens, the wide
        //turn's rate, and the wide leg's stand-off rules (ISLAND_FRAME_SHARE, WIDE_MAP_SHARE, WIDE_LENS_DROP, LENS_FLOOR_Y)
        internal static readonly float Fov = MathF.PI / 3f;
        internal const float WideRate = MathHelper.TwoPi / 90f;
        private const float IslandShare = 0.95f, WideMapShare = 0.72f, WideLensDrop = 2f;
        private static readonly float LensFloorY = ArenaIsland.TOP_Y + 4f;

        //The rolls' floors and ceilings (BackdropScreen's GLASS_* figures and their jitters: the first entry and the last), and
        //between them Medium's higher near height (GLASS_NEAR_HEIGHT_MEDIUM, Low's too), which takes the slanted look furthest
        //out (#1372). The last entry's near height is the highest the roll draws, which is what BeginGlassPass asks room under
        //a roof for; Medium's is not asked room for, and under a roof flies capped at the far height as any other
        private static readonly (float Approach, float Close, float Retreat, float Near)[] Rolls =
        {
            (5f, 19f, 6f, 3.5f),
            (5f, 19f, 6f, 12f),
            (7f, 25f, 9f, 6f),
        };

        [Theory]
        [InlineData(40f, 20f)]
        [InlineData(3.5f, 20f)]
        [InlineData(40f, 4f)]
        public void TheLookIsTheTiltOffStraightDownWhereverTheLensStands(float height, float cableReach)
        {
            for (int i = 0; i < 16; i++)
            {
                float bearing = i * MathHelper.TwoPi / 16f;
                GlassPass.Pose(8f, cableReach, height, bearing, out Vector3 lens, out Vector3 target);

                Vector3 look = Vector3.Normalize(target - lens);
                float offVertical = MathF.Acos(MathHelper.Clamp(-look.Y, -1f, 1f));

                Assert.Equal(GlassPass.TILT, offVertical, 3);
                Assert.Equal(8f, target.Y, 4);
                Assert.Equal(8f + height, lens.Y, 4);

                //Inwards, from the lens's side of the axis: the top of the frame is the far side of the plate
                Assert.True(look.X * MathF.Cos(bearing) + look.Z * MathF.Sin(bearing) < 0f, $"bearing {bearing}: the look points outwards");
            }
        }

        [Fact]
        public void OverThePlateTheLensKeepsItsAirOffEveryCable()
        {
            //A small field's plate and a large one's, at every bearing and from the near height to well past the far one
            foreach (float stage in new[] { 10f, 12f, 20f })
            {
                Vector2 cable = CeilingRigging.CableOffset(stage, stage);
                float reach = cable.Length();

                for (int i = 0; i < 72; i++)
                    for (float height = 3.5f; height <= 80f; height *= 1.25f)
                    {
                        GlassPass.Pose(0f, reach, height, i * MathHelper.TwoPi / 72f, out Vector3 lens, out _);

                        float nearest = NearestCable(lens, cable.X, cable.Y);
                        Assert.True(nearest >= GlassPass.CABLE_AIR - 1e-3f,
                            $"field {stage}, bearing step {i}, height {height}: {nearest:F2} off a cable");
                    }
            }
        }

        [Theory]
        [InlineData(0.2f, 0f)]
        [InlineData(0.9f, MathHelper.PiOver2)]
        [InlineData(2.5f, MathHelper.Pi)]
        [InlineData(6.1f, MathHelper.TwoPi)]
        public void ThePassArrivesOverTheMiddleOfTheNearestSide(float bearing, float side)
        {
            Assert.Equal(side, GlassPass.FirstBearing(bearing), 4);
        }

        [Fact]
        public void TheHeightComesDownFromBeforeTheApproachEndsAndStaysDownThroughTheRetreat()
        {
            const float approach = 5f, close = 19f;

            //Far until the lead, still on its way down where the closeness arrives, and down by the descent's share
            for (float since = 0f; since <= approach * (1f - GlassPass.LEAD); since += 0.25f)
                Assert.Equal(0f, GlassPass.Depth(since, approach, close));
            float atArrival = GlassPass.Depth(approach, approach, close);
            Assert.True(atArrival > 0f && atArrival < 0.2f, $"{atArrival} down where the closeness arrives");
            Assert.Equal(1f, GlassPass.Depth(approach + close * GlassPass.DESCENT_SHARE, approach, close), 4);
            Assert.Equal(1f, GlassPass.Depth(approach + close + 6f, approach, close), 4);

            //Geometric between the heights: halfway down is the geometric mean
            Assert.Equal(MathF.Sqrt(40f * 4f), GlassPass.HeightAt(40f, 4f, 0.5f), 3);
        }

        /// <summary>
        /// The slanted look (#1372): the lens turns out of its lowest point, near straight down over the cut, up and out to look
        /// <see cref="GlassPass.SLANT"/> off the plate's normal (the 35 to 55 degrees the issue asked for) at its centre, drifts
        /// along the side and keeps backing off into the retreat, which flies out of the slant with no return to straight down
        /// (the owner's third note). The move up and out lies inside the close leg, where the closeness is 1, which is what
        /// holds the glass clear (<c>BS3DGame.SetMenuCeilingClarity</c> on the closeness). A twelve-wide field's plate and
        /// cables, over the rolls.
        /// </summary>
        [Fact]
        public void TheLensTurnsOutOfItsLowestPointIntoTheSlantedLookAndFliesAwayFromIt()
        {
            const float plateTop = 20f, cableX = 6.5f, cableZ = 6.5f, far = 40f;

            foreach (var roll in Rolls)
            {
                float a = roll.Approach, c = roll.Close, r = roll.Retreat;
                string at = $"roll {roll.Close} s / near {roll.Near}";

                //At the lowest point the look is still near straight down, the slant already begun and the turn not over
                float lowest = a + c * GlassPass.DESCENT_SHARE;
                Assert.True(OffNormal(lowest) < MathHelper.ToRadians(25f), $"{at}: {MathHelper.ToDegrees(OffNormal(lowest)):F1} deg off the normal at the lowest point");
                Assert.InRange(GlassPass.Slant(lowest, a, c), 0.01f, 0.5f);
                Assert.InRange(GlassPass.Turn(lowest, a, c), 0.5f, 0.99f);

                //The slanted look at its fullest: the slant off the normal, further from the plate's centre than the near height
                //and higher over the face, the glass held clear
                float full = a + c * GlassPass.SLANT_TO;
                Assert.Equal(1f, GlassPass.Slant(full, a, c), 4);
                float slant = OffNormal(full);
                Assert.True(slant >= MathHelper.ToRadians(35f) && slant <= MathHelper.ToRadians(55f),
                    $"{at}: {MathHelper.ToDegrees(slant):F1} deg off the normal");
                Fly(full, out Vector3 lens, out _, out _);
                Assert.True(lens.Y - plateTop > roll.Near, $"{at}: not up from the near height");
                Assert.True(new Vector2(lens.X, lens.Z).Length() > roll.Near, $"{at}: not out");
                for (float t = a + c * GlassPass.SLANT_FROM; t < a + c; t += 0.25f)
                    Assert.Equal(1f, GlassPass.Closeness(t, a, c, r));

                //It drifts along the side, and backs off further, into the retreat
                Fly(full, out _, out _, out float bearing);
                Vector3 along = new(-MathF.Sin(bearing), 0f, MathF.Cos(bearing));
                Fly(a + c, out Vector3 late, out _, out _);
                Assert.True(Vector3.Dot(late - lens, along) > 0.5f, $"{at}: no drift along the side");
                Fly(a + c + r, out Vector3 away, out _, out _);
                Assert.True(away.Length() > late.Length() + 1f, $"{at}: not backing off in the retreat");

                //The retreat keeps the slant: it never returns to the look straight down
                for (float t = a + c; t <= a + c + r; t += 0.25f)
                    Assert.True(OffNormal(t) >= MathHelper.ToRadians(35f), $"{at}: {MathHelper.ToDegrees(OffNormal(t)):F1} deg off the normal {t - a - c:F2} s into the retreat");

                float OffNormal(float since)
                {
                    Fly(since, out Vector3 l, out Vector3 aim, out _);
                    Vector3 dir = Vector3.Normalize(aim - l);
                    return MathF.Acos(MathHelper.Clamp(-dir.Y, -1f, 1f));
                }

                void Fly(float since, out Vector3 l, out Vector3 aim, out float b) =>
                    GlassPass.Fly(since, a, c, r, far, roll.Near, plateTop, cableX, cableZ, 0f, out l, out aim, out b);
            }
        }

        [Fact]
        public void ClearAboveWantsTheFaceAndTheCables()
        {
            Assert.True(GlassPass.ClearAbove(new Vector3(1f, 10f + GlassPass.HANG_ABOVE + 0.1f, -2f), 10f, 6f, 6f));
            Assert.False(GlassPass.ClearAbove(new Vector3(1f, 10f + GlassPass.HANG_ABOVE - 0.1f, -2f), 10f, 6f, 6f));

            //On a cable, high over the face
            Assert.False(GlassPass.ClearAbove(new Vector3(-6.2f, 30f, 5.9f), 10f, 6f, 6f));
            Assert.True(GlassPass.ClearAbove(new Vector3(-6f + 1.2f, 30f, 6f), 10f, 6f, 6f));
        }

        [Fact]
        public void TheExcursionsShapeIsTheFlightsOwn()
        {
            Assert.Equal(0f, GlassPass.Closeness(-1f, 5f, 14f, 6f));
            Assert.Equal(0.5f, GlassPass.Closeness(2.5f, 5f, 14f, 6f), 4);
            Assert.Equal(1f, GlassPass.Closeness(10f, 5f, 14f, 6f));
            Assert.Equal(0.5f, GlassPass.Closeness(22f, 5f, 14f, 6f), 4);
            Assert.Equal(0f, GlassPass.Closeness(30f, 5f, 14f, 6f));
        }

        /// <summary>
        /// The whole flight, blend and all, over every shipped level: the lens never enters the box everything the map hangs
        /// stands in (the footprint, from the cluster's lowest ball to the winches on the glass) with the cluster's own pass's
        /// air round it (CLOSE_CLEARANCE, 1.5); over the face it keeps its air off every cable; it moves no faster than a
        /// flight should, so nothing jumps; it never looks within the tilt of straight down nor turns the frame round; and it
        /// stays <see cref="GlassPass.ROOF_AIR"/> under a roof. The framing is <c>BackdropScreen.SolveFraming</c>'s (the same
        /// lines over the same helpers), the wide pose its <c>WideRadius</c>'s (both held to the source by
        /// <see cref="TheMirroredFiguresAreBackdropScreensOwn"/>), and the far height is <c>GlassFarHeight</c>'s: under an open
        /// sky, and under a roof low enough that the cap binds on every level (<see cref="LowRoofOver"/>; the Big Top's canvas,
        /// 73.5 over the axis, caps none of them, the highest far lens being Organ's at 60.8), with <c>BeginGlassPass</c>'s
        /// refusal where there is no room under it for the near height.
        /// </summary>
        [Theory]
        [InlineData(1.7778f)]
        [InlineData(2.4f)]
        [InlineData(1.25f)]
        public void ShippedLevelsFlyThePassClearOfThePlateTheClusterAndTheCables(float aspect)
        {
            const float clusterAir = 1.5f, dt = 1f / 30f, fastest = 40f;

            float vertical = Fov * Constants.HALF;
            float horizontal = MathF.Atan(MathF.Tan(vertical) * aspect);

            List<string> failures = new();
            float tightestCluster = float.MaxValue, tightestCable = float.MaxValue, steepest = float.MaxValue, fastestSeen = 0f;

            foreach (string file in Shipped.LevelFiles())
            {
                Framing f = FramingFor(file);
                Vector3 gun = GunFor(file, aspect);

                foreach (float roof in new[] { float.PositiveInfinity, LowRoofOver(f) })
                    foreach (var roll in Rolls)
                        for (int start = 0; start < 12; start++)
                        {
                            //BeginGlassPass: no pass where the roof leaves no room for the highest near height
                            float ceiling = roof - GlassPass.ROOF_AIR;
                            if (ceiling - f.PlateTopY < Rolls[^1].Near) continue;

                            //GlassFarHeight: framed, capped under the roof, never under the near height's floor
                            float framedFar = GlassPass.FarHeight(f.SpanXZ, MathF.Min(vertical, horizontal));
                            float far = MathF.Max(MathF.Min(framedFar, ceiling - f.PlateTopY), Rolls[0].Near);
                            if (float.IsFinite(roof) && framedFar <= ceiling - f.PlateTopY)
                                failures.Add($"{Path.GetFileName(file)}: the low roof does not cap the far height, so it tests nothing");

                            float angle = start * MathHelper.TwoPi / 12f + 0.13f;
                            float near = MathF.Min(roll.Near, far);
                            float bearing0 = GlassPass.FirstBearing(angle + WideRate * roll.Approach);
                            float swing = 0f;
                            bool swingSet = false;
                            Vector3 previous = default;

                            for (float since = 0f; since <= roll.Approach + roll.Close + roll.Retreat; since += dt)
                            {
                                float closeness = GlassPass.Closeness(since, roll.Approach, roll.Close, roll.Retreat);
                                GlassPass.Fly(since, roll.Approach, roll.Close, roll.Retreat, far, near, f.PlateTopY, f.CableX, f.CableZ,
                                    bearing0, out Vector3 lens, out Vector3 aim, out float bearing);

                                float raw = bearing - angle;
                                swing = swingSet ? GlassPass.Unwrap(swing, raw) : MathHelper.WrapAngle(raw);

                                WidePose(f, aspect, gun, angle, out Vector3 position, out Vector3 target);
                                float fov = Fov;
                                GlassPass.Blend(closeness, angle, swing, lens, aim, Fov, ref position, ref target, ref fov);

                                string at = $"{Path.GetFileName(file)} at {aspect}, start {start}, roll near {roll.Near}, roof {roof:F0}, {since:F2} s";

                                //Out of the box the map stands in: over the winches, under the lowest ball, or beside the footprint
                                float clusterMargin = MathF.Max(
                                    MathF.Max(position.Y - (f.PlateTopY + GlassPass.HANG_ABOVE), f.BottomY - clusterAir - position.Y),
                                    MathF.Max(MathF.Abs(position.X) - (f.HalfX + clusterAir), MathF.Abs(position.Z) - (f.HalfZ + clusterAir)));
                                tightestCluster = MathF.Min(tightestCluster, clusterMargin);
                                if (clusterMargin < 0f) failures.Add($"{at}: {clusterMargin:F2} inside the box the map stands in");

                                //Under the roof by its air, the whole way
                                if (position.Y > ceiling + 1e-3f) failures.Add($"{at}: {position.Y - ceiling:F2} over the roof's air");

                                //Off every cable while over the face
                                if (position.Y > f.PlateTopY)
                                {
                                    float cable = NearestCable(position, f.CableX, f.CableZ);
                                    tightestCable = MathF.Min(tightestCable, cable);
                                    if (cable < GlassPass.CABLE_AIR * 0.5f) failures.Add($"{at}: {cable:F2} off a cable");
                                }

                                //Never within the tilt of straight down, and never looking outwards (the frame would turn over)
                                Vector3 look = Vector3.Normalize(target - position);
                                float offVertical = MathF.Acos(MathHelper.Clamp(-look.Y, -1f, 1f));
                                steepest = MathF.Min(steepest, offVertical);
                                if (offVertical < GlassPass.TILT - 1e-3f) failures.Add($"{at}: {MathHelper.ToDegrees(offVertical):F1} deg off straight down");
                                if (look.X * position.X + look.Z * position.Z > 1e-3f) failures.Add($"{at}: the look points outwards");

                                //No jump
                                if (swingSet)
                                {
                                    float speed = Vector3.Distance(previous, position) / dt;
                                    fastestSeen = MathF.Max(fastestSeen, speed);
                                    if (speed > fastest) failures.Add($"{at}: {speed:F1} units/s");
                                }

                                swingSet = true;
                                previous = position;
                                angle += WideRate * dt;
                                if (angle >= MathHelper.TwoPi) angle -= MathHelper.TwoPi;
                            }
                        }
            }

            Assert.True(failures.Count == 0,
                $"{failures.Count} failures (tightest: cluster {tightestCluster:F2}, cable {tightestCable:F2}, steepest {MathHelper.ToDegrees(steepest):F1} deg, fastest {fastestSeen:F1}/s); first: {(failures.Count > 0 ? failures[0] : "")}");
        }

        /// <summary>
        /// The pass is one movement (#1372, the owner's third note: the look at the ceiling read as several animations, and it
        /// should be one smooth one): from half a second into the approach to half a second before the retreat ends, the camera
        /// is never at rest. Each beat that began and ended at rest (the approach, the descent, the look straight down, the
        /// slant's rise, the return to straight down) met the next at a standstill; the beats now overlap, so one is still
        /// moving where the other starts. Flown over every shipped level as the front end flies it, the wide turn included.
        /// </summary>
        [Theory]
        [InlineData(1.7778f)]
        [InlineData(2.4f)]
        public void ThePassIsOneMovementWithNoStandstill(float aspect)
        {
            const float dt = 1f / 30f, edge = 0.5f;
            float slowest = 2f * WideRate / 4f;

            float vertical = Fov * Constants.HALF, horizontal = MathF.Atan(MathF.Tan(vertical) * aspect);
            float least = float.MaxValue;
            string where = "";

            foreach (string file in Shipped.LevelFiles())
            {
                Framing f = FramingFor(file);
                Vector3 gun = GunFor(file, aspect);
                float far = MathF.Max(GlassPass.FarHeight(f.SpanXZ, MathF.Min(vertical, horizontal)), Rolls[0].Near);

                foreach (var roll in Rolls)
                {
                    float angle = 0.13f, swing = 0f, total = roll.Approach + roll.Close + roll.Retreat;
                    float bearing0 = GlassPass.FirstBearing(angle + WideRate * roll.Approach);
                    bool swingSet = false;
                    Vector3 previous = default, previousForward = default, previousRight = default;

                    for (float since = 0f; since <= total; since += dt)
                    {
                        float closeness = GlassPass.Closeness(since, roll.Approach, roll.Close, roll.Retreat);
                        GlassPass.Fly(since, roll.Approach, roll.Close, roll.Retreat, far, MathF.Min(roll.Near, far), f.PlateTopY,
                            f.CableX, f.CableZ, bearing0, out Vector3 lens, out Vector3 aim, out float bearing);

                        float raw = bearing - angle;
                        swing = swingSet ? GlassPass.Unwrap(swing, raw) : MathHelper.WrapAngle(raw);

                        WidePose(f, aspect, gun, angle, out Vector3 position, out Vector3 target);
                        float fov = Fov;
                        GlassPass.Blend(closeness, angle, swing, lens, aim, Fov, ref position, ref target, ref fov);

                        Vector3 forward = Vector3.Normalize(target - position);
                        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
                        if (swingSet && since > edge && since < total - edge)
                        {
                            //What moves on the screen: the lens's travel over its distance to what it looks at, and the frame's
                            //own turn (its look and its side, so a turn about the look counts)
                            float flow = Vector3.Distance(previous, position) / Vector3.Distance(position, target) / dt
                                + MathF.Max(Angle(previousForward, forward), Angle(previousRight, right)) / dt;
                            if (flow < least)
                            {
                                least = flow;
                                where = $"{Path.GetFileName(file)}, roll near {roll.Near}, {since:F2} s of {total:F0}";
                            }
                        }

                        swingSet = true;
                        previous = position;
                        previousForward = forward;
                        previousRight = right;
                        angle += WideRate * dt;
                    }
                }
            }

            Assert.True(least >= slowest, $"the picture slows to {least:F4} a second ({where}); the wide turn's own is {2f * WideRate:F4}");

            static float Angle(Vector3 a, Vector3 b) => MathF.Acos(MathHelper.Clamp(Vector3.Dot(a, b), -1f, 1f));
        }

        /// <summary>
        /// The slanted look at its fullest frames the whole plate (#1372, the owner's second note: back further, so the ceiling
        /// stays most of the shot): over every shipped level under open sky, at every roll and side, the four corners of the
        /// plate's top face, where its cables stand, are inside a frame as wide as 16:9 or wider where the slant is full
        /// (<see cref="GlassPass.SLANT_TO"/>), the pull already begun. At <see cref="GlassPass.SLANT_FAR_SHARE"/> 0.31 they reach
        /// 0.95 of the half-height; at 0.30 one touched the frame's edge, and without the pull at 0.35 the near corners fell to
        /// 1.07, under it. A 5:4 window cuts the sides. A low roof caps the distance (<see cref="GlassPass.SlantDistance"/>), so
        /// it is left out: the lens stands nearer there.
        /// </summary>
        [Theory]
        [InlineData(1.7778f)]
        [InlineData(2.4f)]
        public void TheSlantFramesTheWholePlate(float aspect)
        {
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(Fov, aspect, 0.1f, 1000f);
            float vertical = Fov * Constants.HALF, horizontal = MathF.Atan(MathF.Tan(vertical) * aspect);
            List<string> failures = new();
            float furthest = 0f;

            foreach (string file in Shipped.LevelFiles())
            {
                Framing f = FramingFor(file);
                float far = MathF.Max(GlassPass.FarHeight(f.SpanXZ, MathF.Min(vertical, horizontal)), Rolls[0].Near);

                foreach (var roll in Rolls)
                    for (int side = 0; side < 4; side++)
                    {
                        float a = roll.Approach, c = roll.Close, r = roll.Retreat;
                        float full = a + c * GlassPass.SLANT_TO;
                        GlassPass.Fly(full, a, c, r, far, MathF.Min(roll.Near, far), f.PlateTopY, f.CableX, f.CableZ,
                            side * MathHelper.PiOver2, out Vector3 lens, out Vector3 aim, out _);

                        Matrix viewProjection = Matrix.CreateLookAt(lens, aim, Vector3.Up) * projection;
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 corner = new(i is 0 or 3 ? -f.CableX : f.CableX, f.PlateTopY, i < 2 ? -f.CableZ : f.CableZ);
                            Vector4 clip = Vector4.Transform(new Vector4(corner, 1f), viewProjection);
                            float edge = clip.W > 0f ? MathF.Max(MathF.Abs(clip.X / clip.W), MathF.Abs(clip.Y / clip.W)) : float.PositiveInfinity;
                            furthest = MathF.Max(furthest, edge);
                            if (edge > 1f)
                                failures.Add($"{Path.GetFileName(file)} at {aspect}, roll near {roll.Near}, side {side}: a corner at {edge:F3} of the frame");
                        }
                    }
            }

            Assert.True(failures.Count == 0, $"{failures.Count} failures (the furthest corner at {furthest:F3}); first: {(failures.Count > 0 ? failures[0] : "")}");
        }

        /// <summary>
        /// Every shipped level has enough of the cluster under the close frame (#1324) that the pass flies over all of them:
        /// at least <see cref="GlassPass.COVER_LEAST"/> of the disc about the axis has a ball under it at some level. The thinnest,
        /// Twine at 0.25 and the flat pictures at 0.28, are what the guard's figure is set under.
        /// </summary>
        [Fact]
        public void EveryShippedLevelHasTheClusterUnderTheCloseFrame()
        {
            List<(float Cover, string Name)> covers = new();
            List<string> failures = new();
            float least = 1f;
            string leastName = "";

            foreach (string file in Shipped.LevelFiles())
            {
                BallsMap map = new(Level.Load(file).Map);
                map.Center();
                Vector3 offset = ClusterHang.FitWorldOffset(map, out _);

                float cover = GlassPass.Cover(GlassPass.Columns(map, offset));
                string name = Path.GetFileNameWithoutExtension(file);
                covers.Add((cover, name));
                if (cover < least) (least, leastName) = (cover, name);
                if (cover < GlassPass.COVER_LEAST) failures.Add($"{name}: {cover:P0}");
            }

            covers.Sort();
            output.WriteLine($"the thinnest: {string.Join(", ", covers.Take(12).Select(c => $"{c.Name} {c.Cover:F2}"))}");

            Assert.True(failures.Count == 0, $"{failures.Count} levels with too little under the glass: {string.Join(", ", failures)}");
            Assert.True(least < 0.3f, $"the thinnest level ({leastName}) covers {least:P0}: the figures the guard is set under are stale");
        }

        /// <summary>
        /// The cover is what a straight-down look meets: a full layer covers about pi/4 of the disc, a single row of balls across
        /// the middle falls short of <see cref="GlassPass.COVER_LEAST"/> (the refusal, seen to fire), and nothing covers nothing.
        /// </summary>
        [Fact]
        public void TheCoverIsWhatAStraightDownLookMeets()
        {
            List<Vector2> full = new(), row = new();
            for (int x = -8; x <= 8; x++)
            {
                row.Add(new Vector2(x, 0f));
                for (int z = -8; z <= 8; z++) full.Add(new Vector2(x, z));
            }

            //A square lattice of unit balls touching covers pi/4 of the plane between their centres
            float fullCover = GlassPass.Cover(full);
            Assert.InRange(fullCover, 0.7f, 0.82f);

            float rowCover = GlassPass.Cover(row);
            Assert.True(rowCover < GlassPass.COVER_LEAST, $"a single row across the middle covers {rowCover:P0}");

            Assert.Equal(0f, GlassPass.Cover(new List<Vector2>()));
        }

        /// <summary>
        /// The plate's top face is a plate's thickness over the top level's crowns, which is how <c>BackdropScreen.SolveFraming</c>
        /// finds it from the framing's figures: the ceiling socket hangs the top level with its crowns at the underside
        /// (<see cref="BallsConstraintsBuilder.CeilingRestY"/>).
        /// </summary>
        [Theory]
        [InlineData(0f)]
        [InlineData(12.5f)]
        [InlineData(-3f)]
        public void ThePlatesTopFaceIsAThicknessOverTheTopLevelsCrowns(float ceilingCentreY)
        {
            float crowns = BallsConstraintsBuilder.CeilingRestY(ceilingCentreY) + BallRenderSet.BALL_RADIUS;

            Assert.Equal(CeilingPlate.TopFaceY(ceilingCentreY), crowns + CeilingPlate.THICKNESS, 4);
        }

        /// <summary>
        /// <b>The figures this file flies the pass on are BackdropScreen's own</b>, read off its source: the screen cannot be
        /// built here, so the wide turn's rules and the glass pass's rolls are mirrored above, and a change to either there
        /// would leave the flight test passing against a flight the game no longer flies. Each declaration (and the lines
        /// that use the wide figures and find the plate's top face) must stand in the source as this file assumes it.
        /// </summary>
        [Fact]
        public void TheMirroredFiguresAreBackdropScreensOwn()
        {
            string source = Squeezed(File.ReadAllText(Path.Combine(Repository.Find("Game/Screens"), "BackdropScreen.cs")));

            List<string> missing = new();
            foreach (string expected in MirroredSource)
                if (!source.Contains(Squeezed(expected), StringComparison.Ordinal)) missing.Add(expected);

            Assert.True(missing.Count == 0, "BackdropScreen.cs no longer says what GlassPassTests mirrors:\n" + string.Join("\n", missing));
        }

        /// <summary>
        /// What <see cref="TheMirroredFiguresAreBackdropScreensOwn"/> looks for: the declarations behind <see cref="Fov"/>,
        /// <see cref="WideRate"/>, <see cref="IslandShare"/>, <see cref="WideMapShare"/>, <see cref="WideLensDrop"/>,
        /// <see cref="LensFloorY"/> and <see cref="Rolls"/>, and the lines of <c>WideRadius</c>, <c>SolveFraming</c> and
        /// <c>GlassFarHeight</c> that <see cref="FramingFor"/> and the flight re-state.
        /// </summary>
        private static readonly string[] MirroredSource =
        {
            "private static readonly float FOV = MathF.PI / 3f;",
            "private const float WIDE_ROTATION_SPEED = MathHelper.TwoPi / 90f;",
            "private const float ISLAND_FRAME_SHARE = 0.95f;",
            "private const float WIDE_MAP_SHARE = 0.72f;",
            "private const float WIDE_LENS_DROP = 2f;",
            "private static readonly float LENS_FLOOR_Y = ArenaIsland.TOP_Y + 4f;",
            "MathF.Max(LENS_FLOOR_Y, _framing.CentreY - WIDE_LENS_DROP)",
            "return GunPass.AimDrop(lens, _framing.CentreY, _framing.PlateTopY, _framing.SpanXZ * Constants.HALF, gun.Position, fieldOfView);",
            ": frontEnd ? WideAimDrop(wideRadius) * (1f - clusterCloseness) : 0f;",
            "target = new Vector3(0f, _framing.CentreY - lift, 0f);",
            "private const float GLASS_APPROACH_SECONDS = 5f, GLASS_APPROACH_JITTER_SECONDS = 2f;",
            "private const float GLASS_CLOSE_SECONDS = 19f, GLASS_CLOSE_JITTER_SECONDS = 6f;",
            "private const float GLASS_NEAR_HEIGHT_MEDIUM = 12f;",
            "private const float GLASS_RETREAT_SECONDS = 6f, GLASS_RETREAT_JITTER_SECONDS = 3f;",
            "private const float GLASS_NEAR_HEIGHT = 3.5f, GLASS_NEAR_JITTER = 2.5f;",
            "StandOffFor(ArenaIsland.RADIUS, horizontal, ISLAND_FRAME_SHARE),",
            "StandOffFor(framing.HalfHeight, vertical, WIDE_MAP_SHARE),",
            "StandOffFor(framing.SpanXZ, horizontal, WIDE_MAP_SHARE)));",
            "float halfX = CeilingPlate.FootprintFor(map.StageSizeX) * Constants.HALF;",
            "float halfZ = CeilingPlate.FootprintFor(map.StageSizeZ) * Constants.HALF;",
            "Vector2 cable = CeilingRigging.CableOffset(map.StageSizeX, map.StageSizeZ);",
            "topY + CeilingPlate.THICKNESS,",
            "float far = MathF.Min(GlassPass.FarHeight(_framing.SpanXZ, MathF.Min(vertical, horizontal)), _glassCeilingY - _glassPlateTop);",
            "return MathF.Max(far, GLASS_NEAR_HEIGHT);",
            "if (_glassRoofY - GlassPass.ROOF_AIR - _hungFraming.PlateTopY < GLASS_NEAR_HEIGHT + GLASS_NEAR_JITTER)",
        };

        //A roof that caps the far height over every shipped plate and still leaves the near height room: twelve units for the
        //lens over the face, well under the lowest framed far height (about 32, over a twelve-wide field)
        private static float LowRoofOver(in Framing f) => f.PlateTopY + GlassPass.ROOF_AIR + 12f;

        //Whitespace run together, so a re-wrapped line is the same line
        private static string Squeezed(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ");

        //The horizontal distance from the lens to the nearest of the four cables at (+-x, +-z)
        private static float NearestCable(Vector3 lens, float x, float z)
        {
            float dx = MathF.Abs(lens.X) - x, dz = MathF.Abs(lens.Z) - z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        private static float StandOff(float reach, float halfAngle, float share) => reach / MathF.Sin(halfAngle * share);

        //The wide turn's pose at a bearing (AdvanceOrbit's, off WideRadius), its aim lowered for a gun on the near rim (#1398)
        internal static void WidePose(in Framing f, float aspect, Vector3 gun, float angle, out Vector3 position, out Vector3 target)
        {
            float vertical = Fov * Constants.HALF, horizontal = MathF.Atan(MathF.Tan(vertical) * aspect);
            float wide = MathF.Max(StandOff(ArenaIsland.RADIUS, horizontal, IslandShare),
                MathF.Max(StandOff(f.HalfHeight, vertical, WideMapShare), StandOff(f.SpanXZ, horizontal, WideMapShare)));

            position = new Vector3(MathF.Cos(angle) * wide, MathF.Max(LensFloorY, f.CentreY - WideLensDrop), MathF.Sin(angle) * wide);
            target = new Vector3(0f, f.CentreY - GunPass.AimDrop(position, f.CentreY, f.PlateTopY, f.SpanXZ * Constants.HALF, gun, Fov), 0f);
        }

        //The trunnions of the menu's gun under a shipped level (MenuGun.Place): a session's fit for it, where a gun is made. The
        //barrel's reach is the rig's own (a graphics device builds it), the figure of the [menu] gun placed line
        internal static Vector3 GunFor(string file, float aspect)
        {
            BallsMap map = new(Level.Load(file).Map);
            map.Center();

            Vector3 offset = ClusterHang.FitWorldOffset(map, out float fieldTopY);
            float halfX = CeilingPlate.FootprintFor(map.StageSizeX) * Constants.HALF;
            float halfZ = CeilingPlate.FootprintFor(map.StageSizeZ) * Constants.HALF;
            float framedTop = MathF.Min(CeilingPlate.TopFaceY(CeilingPlate.CentreYAbove(fieldTopY)), offset.Y + 17f / Constants.SQRT_TWO);

            Cannon cannon = new(new Vector3(0f, 5f, 0f), 20f);
            cannon.OrbitRadius = GameCameraFit.Solve(cannon, 3.4f, halfX, halfZ, offset.Y, framedTop, MathF.PI / 4.2f, aspect).CannonOrbitRadius;

            return cannon.Position;
        }

        internal readonly record struct Framing(float HalfX, float HalfZ, float HalfHeight, float CentreY, float PlateTopY, float CableX, float CableZ)
        {
            public float SpanXZ => MathF.Sqrt(HalfX * HalfX + HalfZ * HalfZ);
            public float BottomY => CentreY - HalfHeight;
            public float CableReach => MathF.Sqrt(CableX * CableX + CableZ * CableZ);
        }

        //BackdropScreen.SolveFraming over a shipped level, hung where the front end hangs it (SolveHang)
        internal static Framing FramingFor(string file)
        {
            BallsMap map = new(Level.Load(file).Map);
            map.Center();

            ClusterHang.FitWorldOffset(map, out float fieldTopY);
            float topLevelY = BallsConstraintsBuilder.CeilingRestY(CeilingPlate.CentreYAbove(fieldTopY));

            XZLevel size = map.GetStaticBallsArraySize();
            byte topLevel = (byte)(size.Level - 1);
            float topY = topLevelY + BallRenderSet.BALL_RADIUS;
            float bottomY = topLevelY - (topLevel - map.GetLowestOccupiedLevel()) / Constants.SQRT_TWO - BallRenderSet.BALL_RADIUS;
            float halfX = CeilingPlate.FootprintFor(map.StageSizeX) * Constants.HALF;
            float halfZ = CeilingPlate.FootprintFor(map.StageSizeZ) * Constants.HALF;
            Vector2 cable = CeilingRigging.CableOffset(map.StageSizeX, map.StageSizeZ);

            return new Framing(halfX, halfZ, (topY - bottomY) * Constants.HALF, (topY + bottomY) * Constants.HALF,
                topY + CeilingPlate.THICKNESS, cable.X, cable.Y);
        }
    }
}
