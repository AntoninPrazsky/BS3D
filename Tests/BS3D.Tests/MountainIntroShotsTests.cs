using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The mountains' summit shot shows the rock, not the sky (#1159, the owner: "in the close-up of the mountain's peak the
    /// camera should look up somewhat less - as it is, half of the picture is sky, which is not necessary; the rock should be
    /// what is seen"). Held over the real builder and the shipped range (<see cref="TerrainMirror.Mountain"/>, the CPU mirror
    /// of the drawn field) at every roll: the summit's tip as drawn (not the highest point of the grid the shot finds it by,
    /// which can stand several units under it and beside it) stands high in the frame through the whole turn, and rays cast through the frame
    /// meet the rock for more than half of it. The ride itself is <see cref="IntroShotSmoothnessTests"/>'.
    /// </summary>
    public class MountainIntroShotsTests
    {
        private const float FieldOfView = DesertLandingTests.FieldOfView;
        private static readonly MountainSceneConfig Mountain = new();

        //The shot's one roll is which way round it turns, so a few seeds cover both
        private const int ROLLS = 6;

        //The scene's own sun, which the shot is flown against (#1442), and none, with which it turns on the arena's side
        internal static readonly Vector3 Sun = SceneRenderer.DirectionFromElevationAzimuth(
            Prazsky.Core.SkyDome.SunOver(SceneKind.Mountain, Prazsky.Core.SkyDome.SceneDefault(SceneKind.Mountain)).Elevation,
            Prazsky.Core.SkyDome.SunOver(SceneKind.Mountain, Prazsky.Core.SkyDome.SceneDefault(SceneKind.Mountain)).Azimuth);

        private static Vector3? SunOf(bool against) => against ? Sun : null;

        //The drawn tip's height in the frame, -1 at the bottom edge to 1 at the top, through the whole shot: high, so the flanks
        //under it fill the frame, and short of the top so the summit stands whole against the sky over it; and how far across
        //the middle it may stand (the shot turns round the highest 6-unit sample, and the tip stands a little aside of it)
        private const float APEX_LOWEST = 0.5f, APEX_HIGHEST = 0.75f, APEX_ACROSS = 0.1f;

        //The tip is found round the summit the shot turns round (MountainIntroShots.Peak, the highest of a grid SUMMIT_STEP
        //apart) this far each way, in steps this fine: the drawn tip stands up to a step's diagonal off the highest sample
        private const float TIP_SEARCH = 10f, TIP_STEP = 0.1f;

        //More than this share of a 16:9 frame is rock (rays through a grid over it meeting the ground within ROCK_REACH), at the
        //shot's start, middle and end
        private const float ROCK_SHARE = 0.5f;
        private const float ROCK_REACH = 1500f;
        private const int RAYS_ACROSS = 48, RAYS_DOWN = 27;

        private readonly ITestOutputHelper _output;

        public MountainIntroShotsTests(ITestOutputHelper output) => _output = output;

        private static float Rock(float x, float z) => TerrainMirror.Mountain(x, z, Mountain);

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_summit_stands_high_in_the_frame_through_the_whole_turn(bool against)
        {
            Vector3? sun = SunOf(against);
            Vector3 sampled = MountainIntroShots.Peak(Rock), tip = Tip(sampled);
            float lowest = float.MaxValue, highest = float.MinValue, aside = 0f;
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                IntroShot shot = MountainIntroShots.Summit(Rock, FieldOfView, sun, new Random(seed));
                for (int k = 0; k <= 120; k++)
                {
                    float t = k / 120f;
                    shot.Pose(t, out Vector3 lens, out Vector3 look);
                    Vector2 screen = DesertLandingTests.Screen(lens, look, tip, shot.FieldOfViewAt(t), 16f / 9f);
                    Assert.True(MathF.Abs(screen.X) < APEX_ACROSS, $"roll {seed}: the tip {screen.X:F2} across the frame at {t:F2}");
                    Assert.True(screen.Y >= APEX_LOWEST && screen.Y <= APEX_HIGHEST, $"roll {seed}: the tip {screen.Y:F2} up the frame at {t:F2}");
                    lowest = MathF.Min(lowest, screen.Y);
                    highest = MathF.Max(highest, screen.Y);
                    aside = MathF.Max(aside, MathF.Abs(screen.X));
                }
            }

            _output.WriteLine(FormattableString.Invariant(
                $"the tip {tip.Y - sampled.Y:F2} over the highest sample; {lowest:F2} to {highest:F2} up the frame (-1 to 1), at most {aside:F3} across"));
        }

        //The summit as drawn: the highest ground within TIP_SEARCH of the highest sample, TIP_STEP apart
        private static Vector3 Tip(Vector3 sampled)
        {
            Vector3 tip = sampled;
            for (float x = sampled.X - TIP_SEARCH; x <= sampled.X + TIP_SEARCH; x += TIP_STEP)
            {
                for (float z = sampled.Z - TIP_SEARCH; z <= sampled.Z + TIP_SEARCH; z += TIP_STEP)
                {
                    float h = Rock(x, z);
                    if (h > tip.Y) tip = new Vector3(x, h, z);
                }
            }

            return tip;
        }

        /// <summary>
        /// The sun's shafts stand out in the shot (#1442): the disc opens in the gap between the needle and the summit, hidden by
        /// neither, stays in the frame, and goes down behind the summit's shoulder, more than half of it hidden at the end, over
        /// dark rock the whole way. Off the CPU mirror, which stands a few units off High's drawn field, so the edges are the
        /// captures' to confirm. Fails with the turn begun 26 degrees round, where the needle's tip stands before the disc, ended
        /// at 14, where the disc is not behind the shoulder yet, and flown on the arena's side.
        /// </summary>
        [Fact]
        public void The_sun_goes_down_behind_the_summits_shoulder()
        {
            for (int seed = 1; seed <= 2; seed++)
            {
                IntroShot shot = MountainIntroShots.Summit(Rock, FieldOfView, Sun, new Random(seed));
                float before = 0f;
                foreach (float t in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
                {
                    shot.Pose(t, out Vector3 lens, out Vector3 look);
                    Vector2 screen = DesertLandingTests.Screen(lens, look, lens + Sun * 1000f, shot.FieldOfViewAt(t), 16f / 9f);
                    float hidden = DiscHidden(lens);
                    _output.WriteLine(FormattableString.Invariant($"at {t:F2}: the disc at {screen.X:F2},{screen.Y:F2}, {hidden:P0} of it behind rock"));

                    Assert.True(MathF.Abs(screen.X) < 0.7f && MathF.Abs(screen.Y) < 0.8f, $"the sun at {screen} at {t:F2}");
                    Assert.True(hidden >= before - 0.05f, $"{hidden:P0} of the disc hidden at {t:F2}, {before:P0} before: it comes out again");
                    if (t <= 0.25f) Assert.True(hidden < 0.15f, $"{hidden:P0} of the disc hidden at {t:F2}");
                    for (float under = 8f; under <= 20f; under += 4f)
                        Assert.True(MeetsRock(lens, Lowered(Sun, under)), $"no rock {under} degrees under the sun at {t:F2}");
                    before = hidden;
                }

                Assert.True(before > 0.5f, $"{before:P0} of the disc hidden at the end");
            }
        }

        /// <summary>
        /// The shot is flown against the sun only where it will be seen: from the arena's side with nothing to ask (no shafts on
        /// the tier or the device) and with a cloud before the disc at the shot's start, on the way or late in it; and it asks
        /// about its own lens at its own moments, after the two shots ahead of it. Fails with the answer unread, with the start
        /// alone asked about, and with the reel's seconds left out.
        /// </summary>
        [Fact]
        public void The_summit_is_flown_against_the_sun_only_where_it_will_be_seen()
        {
            IntroShot arena = MountainIntroShots.Summit(Rock, FieldOfView, null, new Random(3));
            IntroShot against = MountainIntroShots.Summit(Rock, FieldOfView, Sun, new Random(3));
            Assert.False(Same(arena, against));

            IntroShot Flown(Func<Vector3, float, float> seen) => MountainIntroShots.Summit(Rock, FieldOfView, Sun, seen, new Random(3));
            Assert.True(Same(arena, Flown(null)), "against the sun where no shafts are drawn");
            Assert.True(Same(arena, MountainIntroShots.Summit(Rock, FieldOfView, null, (_, _) => 1f, new Random(3))), "against a sun there is none of");
            Assert.True(Same(against, Flown((_, _) => 1f)), "not against a sun in open sky");
            Assert.True(Same(arena, Flown((_, _) => 0.4f)), "against a sun more than half behind a cloud");

            float starts = MountainIntroShots.Range(Mountain, Rock, FieldOfView, new Random(3)).Seconds
                + MountainIntroShots.Pass(Rock, FieldOfView, new Random(3)).Seconds;
            Assert.True(Same(arena, Flown((_, later) => later > starts + 0.5f * against.Seconds ? 0f : 1f)), "a cloud over the sun half way through is not asked about");

            float first = float.MaxValue, last = 0f;
            Flown((lens, later) =>
            {
                against.Pose((later - starts) / against.Seconds, out Vector3 its, out _);
                Assert.True(Vector3.Distance(its, lens) < 0.01f, $"asked from {lens}, where the shot's lens is at {its} {later:F1} s on");
                (first, last) = (MathF.Min(first, later), MathF.Max(last, later));
                return 1f;
            });
            Assert.Equal(starts, first, 3);
            Assert.InRange(last, starts, starts + against.Seconds);
        }

        private static bool Same(IntroShot a, IntroShot b)
        {
            a.Pose(0.4f, out Vector3 lensA, out _);
            b.Pose(0.4f, out Vector3 lensB, out _);
            return a.Name == b.Name && a.Seconds == b.Seconds && Vector3.Distance(lensA, lensB) < 0.001f;
        }

        /// <summary>
        /// Under the scene's own sky, over twenty hours of it (a short stretch says little of the share: two hours read anywhere
        /// from about 40 % to 53 %): whenever the shot is flown against the sun, the lens does see the
        /// disc past the heaps until the shoulder takes it, and that is about half of the intros. Fails with the heaps' figure
        /// taken now instead of when the shot is flown, and, on the share, with the config's sky back on Broken.
        /// </summary>
        [Fact]
        public void The_clouds_leave_half_of_the_intros_against_the_sun()
        {
            float[] noise = ProxyVolumes.GradientNoiseTexels(CloudVolumes.NOISE_PERIOD, CloudVolumes.NOISE_TEXELS_PER_UNIT, CloudVolumes.NOISE_SEED);
            var heaps = new CloudVolumes.Heap[CloudVolumes.CAPACITY];
            var order = new float[CloudVolumes.CAPACITY];
            var lattice = new CloudVolumes.Lattice();
            float starts = MountainIntroShots.Range(Mountain, Rock, FieldOfView, new Random(3)).Seconds
                + MountainIntroShots.Pass(Rock, FieldOfView, new Random(3)).Seconds;
            IntroShot against = MountainIntroShots.Summit(Rock, FieldOfView, Sun, new Random(3));

            var clouds = new CloudField();
            clouds.SetWeatherImmediately(Mountain.Weather);
            int intros = 0, flown = 0;
            for (float begun = 0f; begun < 72000f; begun += 200f)
            {
                clouds.Time = begun;
                IntroShot shot = MountainIntroShots.Summit(Rock, FieldOfView, Sun,
                    (lens, later) => CloudVolumes.SunAhead(lens, Sun, clouds, later, heaps, order, noise, lattice), new Random(3));
                Assert.Equal(begun, clouds.Time);
                intros++;
                if (!Same(shot, against)) continue;

                flown++;
                for (float t = 0f; t <= 0.6f; t += 0.1f)
                {
                    against.Pose(t, out Vector3 lens, out _);
                    var then = new CloudField();
                    then.SetWeatherImmediately(Mountain.Weather);
                    then.Time = begun + starts + t * against.Seconds;
                    float seen = CloudVolumes.SunPast(lens, Sun, then.Time, heaps, CloudVolumes.Place(lens, then, heaps, order, lattice), noise);
                    Assert.True(seen > 0.5f, $"begun at {begun:F0} s: {seen:P0} of the sun seen at {t:F1} of a shot flown against it");
                }
            }

            _output.WriteLine($"{flown} of {intros} intros fly the summit against the sun");
            Assert.InRange(flown / (float)intros, 0.45f, 0.6f);
        }

        /// <summary>
        /// The field asked about a moment to come stands as it will: its wind run on, a fade under way finished, and the field
        /// itself left as it was. Fails with the fade left where it stands.
        /// </summary>
        [Fact]
        public void The_clouds_ahead_have_finished_their_fade()
        {
            var clouds = new CloudField { Time = 100f };
            clouds.SetWeatherImmediately(WeatherPreset.Overcast);
            clouds.SetWeather(Mountain.Weather);
            clouds.Step(1f);
            float bias = clouds.CoverageBias;

            CloudField then = clouds.Ahead(20f);
            Assert.Equal(120f, then.Time);
            Assert.Equal(WeatherLooks.Of(Mountain.Weather).CoverageBias, then.CoverageBias, 5);
            Assert.Equal((100f, bias), (clouds.Time, clouds.CoverageBias));
        }

        /// <summary>
        /// What no test of the reel reaches, read off the source: the game answers only where the shafts are drawn (null on a
        /// phone, where High has the finer meshes and no shafts, and where no heaps stand), and the reel is built with that
        /// answer. Fails with the device's gate left out, and with null handed on.
        /// </summary>
        [Fact]
        public void The_game_tells_the_reel_what_of_the_sun_is_seen()
        {
            string game = Repository.Code("Game", "BS3DGame.Menu.cs");
            Assert.Contains("if (!GraphicsSupport.SunShafts || !CloudVolumesShown || _rig == null) return null;", game);
            Assert.Contains("_cityReflection?.Field, SunSeenAhead)", game);
            Assert.Contains("MountainIntroShots.Build(renderer, fieldOfView, context.SunDirection, context.SunSeen, random)",
                Repository.Code("Game", "Effects", "IntroPrologues.cs"));
            Assert.Contains("Summit(Ground, fieldOfView, sun, sunSeen, random)", Repository.Code("Game", "Effects", "MountainIntroShots.cs"));
        }

        private static Vector3 Lowered(Vector3 direction, float degrees)
        {
            float elevation = MathF.Asin(direction.Y) - MathHelper.ToRadians(degrees);
            Vector2 level = Vector2.Normalize(new Vector2(direction.X, direction.Z)) * MathF.Cos(elevation);
            return new Vector3(level.X, MathF.Sin(elevation), level.Y);
        }

        //The share of the sun's disc behind the range from a lens
        private static float DiscHidden(Vector3 lens)
        {
            Vector3 right = Vector3.Normalize(Vector3.Cross(Sun, Vector3.Up)), up = Vector3.Cross(right, Sun);
            float radius = MathF.Tan(MathHelper.ToRadians(MountainSunTests.DISC));
            int hidden = 0, all = 0;
            for (float x = -0.9f; x < 1f; x += 0.2f)
                for (float y = -0.9f; y < 1f; y += 0.2f)
                {
                    if (x * x + y * y > 1f) continue;
                    all++;
                    if (MeetsRock(lens, Vector3.Normalize(Sun + (right * x + up * y) * radius))) hidden++;
                }

            return hidden / (float)all;
        }

        private static bool MeetsRock(Vector3 lens, Vector3 ray)
        {
            for (float d = 1f; d < ROCK_REACH; d += MathF.Max(0.25f, d * 0.004f))
            {
                Vector3 p = lens + ray * d;
                if (p.Y < Rock(p.X, p.Z)) return true;
            }

            return false;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Rock_fills_most_of_the_summit_shot(bool against)
        {
            Vector3? sun = SunOf(against);
            float least = float.MaxValue, most = 0f;
            for (int seed = 1; seed <= 2; seed++)
            {
                IntroShot shot = MountainIntroShots.Summit(Rock, FieldOfView, sun, new Random(seed));
                foreach (float t in new[] { 0f, 0.5f, 1f })
                {
                    shot.Pose(t, out Vector3 lens, out Vector3 look);
                    float share = RockShare(lens, look, shot.FieldOfViewAt(t), 16f / 9f);
                    Assert.True(share > ROCK_SHARE, $"roll {seed}: {share:P0} of the frame is rock at {t:F2}");
                    least = MathF.Min(least, share);
                    most = MathF.Max(most, share);
                }
            }

            _output.WriteLine(FormattableString.Invariant($"{least:P0} to {most:P0} of the frame is rock"));
        }

        //The share of a frame whose rays meet the ground: each marched from the lens in steps of half a unit, growing as a
        //hundredth of the distance past fifty, until it is under the ground, past ROCK_REACH, or climbing over the highest the
        //field can stand (TerrainMirror.Mountain's basin and its tallest massif at full height)
        private static float RockShare(Vector3 lens, Vector3 look, float fieldOfView, float aspect)
        {
            Vector3 forward = Vector3.Normalize(look - lens);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
            Vector3 up = Vector3.Cross(right, forward);
            float tan = MathF.Tan(fieldOfView * 0.5f);
            float ceiling = Mountain.LevelY + Mountain.ClearingRelief * 1.6f + Mountain.Height * 1.6f;

            int rock = 0;
            for (int j = 0; j < RAYS_DOWN; j++)
            {
                for (int i = 0; i < RAYS_ACROSS; i++)
                {
                    float x = (2f * (i + 0.5f) / RAYS_ACROSS - 1f) * tan * aspect;
                    float y = (1f - 2f * (j + 0.5f) / RAYS_DOWN) * tan;
                    Vector3 ray = Vector3.Normalize(forward + right * x + up * y);
                    for (float d = 1f; d < ROCK_REACH; d += MathF.Max(0.5f, d * 0.01f))
                    {
                        Vector3 p = lens + ray * d;
                        if (p.Y < Rock(p.X, p.Z)) { rock++; break; }
                        if (ray.Y >= 0f && p.Y > ceiling) break;
                    }
                }
            }

            return rock / (float)(RAYS_ACROSS * RAYS_DOWN);
        }
    }
}
