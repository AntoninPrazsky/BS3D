using BS3D.Effects;
using BS3D.Screens;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The look the result page takes while its picture is sharp (#430, #1401, #1402): up at the fireworks as it always was, and in the big
    /// top over the stage, with the burning sparks and the crown in one frame. The owner had sent the first version of the
    /// show back because the lens looked up at once and the sparks "are hardly seen", and the cavern's for its beams, whose image in the
    /// lake "is not seen at all" (#1402).
    /// </summary>
    public class OpeningLookTests
    {
        private const float FRAME = 1f / 60f;

        //The orbit's own pose at 16:9 over a bare island
        private const float ORBIT_RADIUS = 37.8f;
        private const float ORBIT_FOV = MathF.PI / 3f, ASPECT = 16f / 9f;
        private static readonly Vector3 AIM = new(0f, 5f, 0f);

        //How far into the show the page opens: with the launch words, and after a real win (GameplayScreen.SCENE_SHOW_LEAD)
        private const float SHORTCUT = 0f, WIN = 1.65f;

        private readonly record struct Pose(float Time, Vector3 Position, Vector3 Target, float FieldOfView, float Widen)
        {
            public float Pitch
            {
                get
                {
                    Vector3 look = Vector3.Normalize(Target - Position);
                    return MathHelper.ToDegrees(MathF.Asin(look.Y));
                }
            }

            /// <summary>Where a point is in the frame, -1 to 1 either way and up, or null behind the lens.</summary>
            public Vector2? See(Vector3 point)
            {
                Matrix view = Matrix.CreateLookAt(Position, Target, Vector3.Up);
                Vector3 at = Vector3.Transform(point, view);
                if (at.Z > -0.5f) return null;
                float tangent = MathF.Tan((FieldOfView + MathHelper.ToRadians(Widen)) * 0.5f);
                return new Vector2(at.X / -at.Z / (tangent * ASPECT), at.Y / -at.Z / tangent);
            }
        }

        private static Vector3 Orbit(float bearing) => new(MathF.Cos(bearing) * ORBIT_RADIUS, 3f, MathF.Sin(bearing) * ORBIT_RADIUS);

        private static IEnumerable<Pose> Look(CelebrationLook kind, float bearing = 0f, float litUntil = 100f, float seconds = 14f)
        {
            OpeningLook look = new();
            look.Reset();
            for (int i = 1; i * FRAME < seconds; i++)
            {
                float time = i * FRAME;
                look.Update(FRAME, time, time < litUntil, kind);
                Vector3 position = Orbit(bearing), target = AIM;
                float fieldOfView = ORBIT_FOV;
                look.Apply(ref position, ref target, ref fieldOfView, out float widen);
                yield return new Pose(time, position, target, fieldOfView, widen);
            }
        }

        /// <summary>
        /// The look at the fireworks is the one the owner approved (#722): the aim 28 units up in 3.2 s, held for 3.2 s and brought
        /// down in 3.2, the lens 8 degrees wider with it, and nothing else of the orbit touched.
        /// </summary>
        [Fact]
        public void TheGlanceAtTheFireworksIsAsItWas()
        {
            static float Ease(float t) => MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t, 0f, 1f));

            foreach (Pose pose in Look(CelebrationLook.Up))
            {
                float lift = 28f * (Ease(pose.Time / 3.2f) - Ease((pose.Time - 6.4f) / 3.2f));
                Assert.Equal(Orbit(0f), pose.Position);
                Assert.Equal(ORBIT_FOV, pose.FieldOfView);
                Assert.True(MathF.Abs(pose.Target.Y - AIM.Y - lift) < 1e-2f, $"at {pose.Time} s the aim is lifted {pose.Target.Y - AIM.Y}, not {lift}");
                Assert.True(MathF.Abs(pose.Widen - 8f * lift / 28f) < 1e-2f, $"at {pose.Time} s the lens is {pose.Widen} degrees wider");
            }

            Assert.Equal(9.6f, new OpeningLook().Seconds, 4);
        }

        /// <summary>No look at an unlit sky, however long the page is up; and one that has begun is flown to its end when the sky goes dark.</summary>
        [Theory]
        [InlineData(nameof(CelebrationLook.Up))]
        [InlineData(nameof(CelebrationLook.OverTheStage))]
        [InlineData(nameof(CelebrationLook.OverTheLake))]
        public void ItIsTakenOnlyAtSomethingAndThenToItsEnd(string look)
        {
            CelebrationLook kind = Enum.Parse<CelebrationLook>(look);
            foreach (Pose pose in Look(kind, litUntil: 0f)) Assert.Equal((Orbit(0f), AIM, ORBIT_FOV), (pose.Position, pose.Target, pose.FieldOfView));

            var whole = new List<Pose>(Look(kind));
            var cut = new List<Pose>(Look(kind, litUntil: 2f));
            Assert.Equal(whole, cut);
        }

        /// <summary>
        /// While the page's round of the jets burns, whichever way the page was come to and whatever bearing it stands at, the tub's
        /// rim is in the frame, sparks of four jets or more stand clear of the page's plates, and the crown the paper falls from is in the
        /// frame as well once the lens is up. The plain glance, which the big top had, holds none of it.
        /// </summary>
        [Theory]
        [InlineData(SHORTCUT)]
        [InlineData(WIN)]
        public void TheSparksBurnInTheFrameOfTheLookOverTheStage(float opened)
        {
            Assert.True(StageSeen(CelebrationLook.OverTheStage, opened, out string fault), fault);
            Assert.False(StageSeen(CelebrationLook.Up, opened, out _));
        }

        private static bool StageSeen(CelebrationLook kind, float opened, out string fault)
        {
            float from = CircusCelebration.JetsFrom(1) + 0.3f, to = CircusCelebration.JetsFrom(1) + CircusCelebration.JET_SECONDS + 0.3f;

            for (int degrees = 0; degrees < 360; degrees += 5)
                foreach (Pose pose in Look(kind, MathHelper.ToRadians(degrees)))
                {
                    float show = pose.Time + opened;
                    if (show < from || show > to) continue;

                    //The rim where it crosses the middle of the frame, on the far side: over the bottom edge
                    Vector3 outwards = Vector3.Normalize(new Vector3(pose.Position.X, 0f, pose.Position.Z));
                    float rim = pose.See(new Vector3(-outwards.X * ArenaIsland.RADIUS, ArenaIsland.TOP_Y, -outwards.Z * ArenaIsland.RADIUS))?.Y ?? -9f;

                    int clear = 0;
                    for (int jet = 0; jet < CircusShowParticles.JETS; jet++)
                    {
                        float at = (jet + 0.5f) * MathHelper.TwoPi / CircusShowParticles.JETS;
                        Vector3 foot = new(MathF.Cos(at) * CircusShowParticles.JET_RADIUS, ArenaIsland.TOP_Y, MathF.Sin(at) * CircusShowParticles.JET_RADIUS);
                        if (Clear(pose.See(foot + 3f * Vector3.Up)) && Clear(pose.See(foot + 5f * Vector3.Up))) clear++;
                    }

                    //By this second the paper of the second puff is leaving the crown, and the lens is up to within a few degrees
                    bool up = pose.Time > OpeningLook.STAGE_WAIT + 0.8f * OpeningLook.RISE;
                    float crown = pose.See(new Vector3(0f, 67f, 0f))?.Y ?? 9f;

                    if (rim < -1f || clear < 4 || (up && crown > 1f))
                    {
                        fault = $"from {degrees} degrees at {show:F2} s of the show: the rim at {rim:F2}, {clear} jets clear, the crown at {crown:F2}";
                        return false;
                    }
                }

            fault = "";
            return true;
        }

        //In the frame and not behind the score plate and the buttons under it (the page's middle column at 16:9)
        private static bool Clear(Vector2? at) => at is Vector2 p && MathF.Abs(p.X) < 1f && MathF.Abs(p.Y) < 1f && MathF.Abs(p.X) > 0.31f;

        /// <summary>
        /// It is one easy move: after the first frame, which the page's release blend covers, the view turns no faster than the glance did,
        /// nothing jumps, and the lens is the orbit's own again at the end. It stands inside the king poles and clear of the cap throughout.
        /// </summary>
        [Fact]
        public void TheLookOverTheStageIsCalmAndComesBackToTheOrbit()
        {
            CircusSceneConfig config = new();
            float glance = Fastest(Look(CelebrationLook.Up)), stage = Fastest(Look(CelebrationLook.OverTheStage));
            Assert.True(stage <= glance, $"the view turns by {stage} degrees a second, the glance by {glance}");

            Pose? last = null;
            foreach (Pose pose in Look(CelebrationLook.OverTheStage))
            {
                float reach = MathF.Sqrt(pose.Position.X * pose.Position.X + pose.Position.Z * pose.Position.Z);
                Assert.True(reach < config.Tent.KingPoleRadius - 3f, $"{reach} out, among the king poles");
                Assert.True(pose.Position.Y > ArenaIsland.TOP_Y + 3f);
                Assert.True(pose.Pitch < 32f, $"up {pose.Pitch} degrees");
                if (last is Pose before) Assert.True(Vector3.Distance(pose.Position, before.Position) / FRAME < 6f);
                last = pose;
            }

            Assert.True(Vector3.Distance(last!.Value.Position, Orbit(0f)) < 1e-3f && Vector3.Distance(last.Value.Target, AIM) < 1e-3f);
            Assert.Equal(ORBIT_FOV, last.Value.FieldOfView, 5);
        }

        /// <summary>
        /// In three halls and from every side of each: the beams with their spectrum stand in the frame clear of the page's plates
        /// for four seconds and more nearly everywhere (one shore in eight has few beams at all), and their image in the
        /// lake for as long as the lens looks down after the page's release, whichever way the page was come to. The plain glance, which the cavern had, never sees the water.
        /// </summary>
        [Fact]
        public void TheBeamsAndTheirImageStandInTheFrameOfTheLookOverTheLake()
        {
            const int BEARINGS = 12;
            for (int seed = 0; seed < 3; seed++)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                List<CavernBeam> beams = CavernBeams.Join(chamber);
                beams.RemoveRange(CavernBeams.OrdinaryCount(beams), beams.Count - CavernBeams.OrdinaryCount(beams));

                foreach (float opened in new[] { SHORTCUT, WIN })
                {
                    int spectrum = 0, image = 0;
                    for (int i = 0; i < BEARINGS; i++)
                    {
                        float bearing = i * MathHelper.TwoPi / BEARINGS;
                        (float seen, float mirrored) = BeamsSeen(CelebrationLook.OverTheLake, bearing, opened, beams, chamber.WaterY);
                        if (seen >= 4f) spectrum++;
                        if (mirrored >= 2.5f) image++;
                        Assert.Equal(0f, BeamsSeen(CelebrationLook.Up, bearing, opened, beams, chamber.WaterY).Mirrored);
                    }

                    Assert.True(spectrum >= BEARINGS - 2, $"hall {seed}, opened at {opened} s: the beams from {spectrum} of {BEARINGS} sides");
                    Assert.True(image >= BEARINGS - 2, $"hall {seed}, opened at {opened} s: their image from {image} of {BEARINGS} sides");
                }
            }
        }

        //How long the opened part of the beams takes up at least 150 pixels of a 1080 line frame, and its image in the lake, which is
        //duller, 250, clear of the page and of the island, once the page's release (2.5 s) has the lens out there: what the lens sees on the way is not counted
        private static (float Seen, float Mirrored) BeamsSeen(CelebrationLook kind, float bearing, float opened, List<CavernBeam> beams, float waterY)
        {
            const float STEP = 0.25f, RELEASE = 2f, OPEN_FROM = 45f, LEAST = 150f / 540f, LEAST_IMAGE = 250f / 540f;
            const int PARTS = 16;
            var show = new CavernCelebration(false);
            float seen = 0f, mirrored = 0f, next = RELEASE;

            foreach (Pose pose in Look(kind, bearing))
            {
                if (pose.Time < next) continue;
                next += STEP;
                if (show.Beams(pose.Time + opened) < 0.2f) continue;

                float direct = 0f, image = 0f;
                foreach (CavernBeam beam in beams)
                    for (int i = 0; i < PARTS; i++)
                    {
                        Vector3 a = Vector3.Lerp(beam.From, beam.To, i / (float)PARTS), b = Vector3.Lerp(beam.From, beam.To, (i + 1f) / PARTS);
                        if (Vector3.Distance(beam.From, a) < OPEN_FROM) continue;
                        direct += Shown(pose, a, b);

                        a.Y = 2f * waterY - a.Y;
                        b.Y = 2f * waterY - b.Y;
                        image += Shown(pose, a, b);
                    }

                if (direct >= LEAST) seen += STEP;
                if (image >= LEAST_IMAGE) mirrored += STEP;
            }

            return (seen, mirrored);
        }

        //The length a stretch of light takes up in the frame, in half heights of it; nothing behind the page, its cup or the island
        private static float Shown(in Pose pose, Vector3 a, Vector3 b)
        {
            Vector3 middle = 0.5f * (a + b);
            if (pose.See(a) is not Vector2 p || pose.See(b) is not Vector2 q || pose.See(middle) is not Vector2 at) return 0f;
            if (MathF.Abs(at.X) > 1f || MathF.Abs(at.Y) > 1f || BehindThePage(at) || BehindTheIsland(pose.Position, middle)) return 0f;
            return new Vector2((p.X - q.X) * ASPECT, p.Y - q.Y).Length();
        }

        //The page at 16:9: its middle column to the frame's foot, the cup's place and the boards'
        private static bool BehindThePage(Vector2 at) =>
            MathF.Abs(at.X) < 0.28f || (at.X < -0.34f && at.X > -0.86f && at.Y < 0.52f && at.Y > -0.44f) || (at.X > 0.38f && at.X < 0.86f && at.Y < 0.3f && at.Y > -0.52f);

        //Through the cap, or through the drum's foot
        private static bool BehindTheIsland(Vector3 lens, Vector3 point)
        {
            foreach (float y in new[] { ArenaIsland.TOP_Y, ArenaIsland.TOP_Y - ArenaIsland.EDGE_HEIGHT })
            {
                float t = (lens.Y - y) / (lens.Y - point.Y);
                if (t is <= 0f or >= 1f) continue;
                Vector3 p = Vector3.Lerp(lens, point, t);
                if (p.X * p.X + p.Z * p.Z < ArenaIsland.RADIUS * ArenaIsland.RADIUS) return true;
            }
            return false;
        }

        /// <summary>
        /// The lens over the lake stands in the hall's open air in every hall and at every bearing, clear of the rock and of the crystals, and
        /// where no beam and no firefly can pass before the island. It moves no faster than the glance did, and is the orbit's own at the end.
        /// </summary>
        [Fact]
        public void TheLookOverTheLakeKeepsToTheOpenAirAndIsCalm()
        {
            var poses = new List<Pose>(Look(CelebrationLook.OverTheLake));
            float glance = Fastest(Look(CelebrationLook.Up)), lake = Fastest(poses);
            Assert.True(lake <= glance, $"the view turns by {lake} degrees a second, the glance by {glance}");

            for (int i = 1; i < poses.Count; i++)
            {
                Assert.InRange(poses[i].Pitch, -8f, 30f);
                if (i > 1) Assert.True(Vector3.Distance(poses[i].Position, poses[i - 1].Position) / FRAME < 6f);
            }

            Assert.True(Vector3.Distance(poses[^1].Position, Orbit(0f)) < 1e-3f && Vector3.Distance(poses[^1].Target, AIM) < 1e-3f);
            Assert.Equal(ORBIT_FOV, poses[^1].FieldOfView, 5);

            for (int seed = 0; seed < 6; seed++)
            {
                var chamber = new CavernChamber(new CavernSceneConfig(), seed);
                for (int degrees = 0; degrees < 360; degrees += 5)
                    for (int i = 0; i < poses.Count; i += 30)
                    {
                        Vector3 lens = Vector3.Transform(poses[i].Position, Matrix.CreateRotationY(MathHelper.ToRadians(degrees)));
                        float reach = new Vector2(lens.X, lens.Z).Length(), clear = chamber.Clearance(lens);
                        Assert.True(clear > 2f, $"hall {seed}, {degrees} degrees: {clear} from the rock");
                        Assert.True(reach < CavernChamber.ARENA_AIR_RADIUS && reach < CavernBeams.KEEP_OFF && lens.Y < CavernSwarm.ABOVE_ARENA, $"{lens}");
                    }
            }
        }

        /// <summary>
        /// The beams burn whole for as long as the page looks over the lake (#1402), after a win, whose page opens into the show, as with
        /// the launch words, and are out before the lens is back from the vault.
        /// </summary>
        [Fact]
        public void TheBeamsBurnForAsLongAsTheLakeIsLookedOver()
        {
            var show = new CavernCelebration(false);
            foreach (float opened in new[] { SHORTCUT, WIN }) Assert.Equal(1f, show.Beams(opened + OpeningLook.LAKE_WAIT));
            Assert.True(show.LightsEnd < WIN + OpeningLook.LAKE_WAIT + OpeningLook.RISE + OpeningLook.LAKE_HOLD);
        }

        private static float Fastest(IEnumerable<Pose> poses)
        {
            float fastest = 0f;
            Pose? last = null;
            foreach (Pose pose in poses)
            {
                if (last is Pose before) fastest = MathF.Max(fastest, MathF.Abs(pose.Pitch - before.Pitch) / FRAME);
                last = pose;
            }

            return fastest;
        }
    }
}
