using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The savanna's tour shots before the grass home (#1156): the plain, the baobab and the acacia keep well off every tree, at
    /// the scene seeds <see cref="SavannaLandingTests"/> lands the levels' poses at and the four whose trees' spheres close every
    /// way in. A class of its own so it runs beside the landing's tests rather than after them: rolling two hundred reels is
    /// most of what it costs.
    /// </summary>
    public class SavannaTourShotsTests
    {
        private readonly ITestOutputHelper _output;

        public SavannaTourShotsTests(ITestOutputHelper output) => _output = output;

        //How far the tour's shots stay off every tree's outline at the least (measured over the test's 204 scene seeds: 5.47), and
        //how far off a tree is asked about at all
        private const float TOUR_TREE_AIR = 5f, TOUR_TREE_SEEN = 2f * TOUR_TREE_AIR;

        //How finely a shot is walked: a few seconds of a slow walk or track, measured at most 0.13 between poses
        private const int TOUR_POSES = 400;

        [Fact]
        public void The_tour_shots_keep_well_off_every_tree()
        {
            //Held by the spheres round every mesh (SavannaScatter.Solids), which are loose round a tree, the lens never comes
            //within TOUR_TREE_AIR of a tree's own outline, let alone under a crown. The three are rolled before the flight home
            //and wherever the pose stands, so the reel is rolled for the menu's crane, which builds no flight home: the home is
            //held by SavannaLandingTests
            var plains = SavannaLandingTests.LevelPlains.Value
                .Concat(SavannaLandingTests.ClosedBySpheres.Select(layout => (layout, SavannaLandingTests.Planted(layout))))
                .ToArray();
            float nearest = float.MaxValue, longestStep = 0f;
            int shots = 0;
            var near = new List<PlantOutline>();
            var track = new Vector3[TOUR_POSES + 1];
            for (int k = 0; k < plains.Length; k++)
            {
                (int layout, SavannaLandingTests.Plain plain) = plains[k];
                SavannaLand land = plain.Land;
                IntroShot[] reel = SavannaIntroShots.Build(land, SavannaLandingTests.Crane, SavannaLandingTests.GameTarget,
                    MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, new Random(k));
                foreach (IntroShot shot in reel)
                {
                    Assert.NotEqual(SavannaLanding.NAME, shot.Name);
                    shots++;

                    //The trees within TOUR_TREE_SEEN of the shot's track: every other stands farther off every pose of it
                    Vector2 low = new(float.MaxValue), high = new(float.MinValue);
                    for (int i = 0; i <= TOUR_POSES; i++)
                    {
                        shot.Pose(i / (float)TOUR_POSES, out track[i], out _);
                        if (i > 0) longestStep = MathF.Max(longestStep, Vector3.Distance(track[i], track[i - 1]));
                        low = Vector2.Min(low, new Vector2(track[i].X, track[i].Z));
                        high = Vector2.Max(high, new Vector2(track[i].X, track[i].Z));
                    }
                    near.Clear();
                    foreach (PlantOutline tree in land.TreeOutlines)
                        if (tree.Bounds.Max.X + TOUR_TREE_SEEN >= low.X && tree.Bounds.Min.X - TOUR_TREE_SEEN <= high.X
                            && tree.Bounds.Max.Z + TOUR_TREE_SEEN >= low.Y && tree.Bounds.Min.Z - TOUR_TREE_SEEN <= high.Y)
                            near.Add(tree);

                    foreach (Vector3 p in track)
                        foreach (PlantOutline tree in near)
                        {
                            float off = tree.Off(p, TOUR_TREE_SEEN);
                            nearest = MathF.Min(nearest, off);
                            Assert.True(off >= TOUR_TREE_AIR, $"sceneseed={layout}: '{shot.Name}' {off:F2} off a tree at {tree.Root}");
                        }
                }
            }

            _output.WriteLine($"{shots} tour shots over {plains.Length} scene seeds; the nearest a tour shot comes to a tree's outline: "
                + $"{nearest:F2} (walked at most {longestStep:F3} apart)");
        }

        //The savanna's sun, as the reel is handed it
        private static readonly Vector3 Sun = SceneRenderer.DirectionFromElevationAzimuth(
            Prazsky.Core.SkyDome.SunOver(SceneKind.Savanna, 14).Elevation, Prazsky.Core.SkyDome.SunOver(SceneKind.Savanna, 14).Azimuth);

        private static IntroShot[] Reel(SavannaLand land, int roll, Func<Vector3, float, float> sunSeen, Vector3? sun = null) =>
            SavannaIntroShots.Build(land, SavannaLandingTests.Crane, SavannaLandingTests.GameTarget,
                MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, new Random(roll), sun ?? Sun, sunSeen);

        /// <summary>
        /// Where the sun is seen past the clouds, the acacia's shot is flown against it (#1435): the disc in the frame through
        /// the middle half of the shot at least, at 16:9 as at 2.4:1 (the track turns some 70 degrees round the tree, so it comes
        /// in and goes out), and behind the tree at some moment of it, the lens as far off every tree as in the other tour shots. In at least nine plantings of ten: in the rest nothing planted leaves a way.
        /// Fails with the track laid on the near side of the tree, and with the look moved off its crown.
        /// </summary>
        [Fact]
        public void The_acacia_is_flown_against_a_sun_that_is_seen()
        {
            int flown = 0, plains = 0;
            float lowest = 1f, highest = -1f, widest = 0f, nearest = float.MaxValue;
            foreach ((int layout, SavannaLandingTests.Plain plain) in SavannaLandingTests.LevelPlains.Value)
            {
                IntroShot shot = Reel(plain.Land, layout, (_, _) => 1f).SingleOrDefault(s => s.Name == SavannaIntroShots.ACACIA_AGAINST_THE_SUN);
                plains++;
                if (shot == null) continue;
                flown++;

                bool behindTheTree = false;
                for (int i = 0; i <= 40; i++)
                {
                    shot.Pose(i / 40f, out Vector3 lens, out Vector3 look);
                    Vector3 seen = Vector3.TransformNormal(Sun, Matrix.CreateLookAt(lens, look, Vector3.Up));
                    float half = MathF.Tan(shot.FieldOfView * 0.5f);
                    float x = -seen.X / seen.Z / half, y = -seen.Y / seen.Z / half;
                    if (i is >= 10 and <= 30)
                    {
                        Assert.True(seen.Z < 0f && MathF.Abs(y) < 0.95f && MathF.Abs(x) < 0.95f * 16f / 9f,
                            FormattableString.Invariant($"sceneseed={layout}: the sun is out of the frame at {i / 40f:F2} of the shot ({x:F2}, {y:F2})"));
                        lowest = MathF.Min(lowest, y);
                        highest = MathF.Max(highest, y);
                        widest = MathF.Max(widest, MathF.Abs(x));
                    }

                    //The tree the lens is held on, seen from above: within its crown's reach of the line to the sun
                    PlantFigure tree = plain.Land.Acacias.MinBy(a => Vector3.DistanceSquared(a.Crown, look));
                    var to = new Vector2(tree.Crown.X - lens.X, tree.Crown.Z - lens.Z);
                    Vector2 way = Vector2.Normalize(new Vector2(Sun.X, Sun.Z));
                    behindTheTree |= Vector2.Dot(to, way) > 0f && MathF.Abs(to.X * way.Y - to.Y * way.X) < 0.5f * tree.Reach;

                    foreach (PlantOutline outline in plain.Land.TreeOutlines) nearest = MathF.Min(nearest, outline.Off(lens, TOUR_TREE_SEEN));
                }

                Assert.True(behindTheTree, $"sceneseed={layout}: the sun never stands behind the tree");
            }

            _output.WriteLine(FormattableString.Invariant($"flown at {flown} of {plains} scene seeds; the sun from {lowest:F2} to {highest:F2} up the half frame and {widest:F2} aside; {nearest:F2} off a tree at the nearest"));
            Assert.True(flown >= 0.9f * plains, $"flown at {flown} of {plains} scene seeds");
            Assert.True(nearest >= TOUR_TREE_AIR, $"{nearest:F2} off a tree");
        }

        /// <summary>
        /// The acacia's shot leaves the roll at the same place whether it is flown against the sun or not, so the flight home after
        /// it is searched off the same numbers whatever stands before the sun. Fails with the track from any side rolled only where
        /// the one against the sun is not flown.
        /// </summary>
        [Fact]
        public void The_roll_is_the_same_whichever_way_the_acacia_is_flown()
        {
            int flown = 0;
            foreach ((int layout, SavannaLandingTests.Plain plain) in SavannaLandingTests.LevelPlains.Value.Take(20))
            {
                var ground = new IntroGround(plain.Land.Height);
                foreach (PlantFigure solid in plain.Land.Solids) ground.Add(solid);

                int After(float sun)
                {
                    var random = new Random(layout);
                    IntroShot shot = SavannaIntroShots.Acacia(ground, plain.Land.Acacias, MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, Sun, (_, _) => sun, 0f, random);
                    Assert.Equal(sun > 0f ? SavannaIntroShots.ACACIA_AGAINST_THE_SUN : SavannaIntroShots.ACACIA, shot?.Name ?? SavannaIntroShots.ACACIA);
                    return random.Next();
                }

                if (Reel(plain.Land, layout, (_, _) => 1f).All(s => s.Name != SavannaIntroShots.ACACIA_AGAINST_THE_SUN)) continue;
                flown++;
                Assert.Equal(After(0f), After(1f));
            }

            Assert.True(flown > 0, "the acacia was flown against the sun nowhere, so nothing was compared");
        }

        /// <summary>
        /// A sun over the top of the shot's frame is not flown against, however clear the sky (a level file may put the scene under
        /// any dome): under dome 11's, 55 degrees up, the shot is flown so only past a tree tall enough to pitch the lens up to
        /// the sun, and from any side everywhere else. Fails with the height not asked.
        /// </summary>
        [Fact]
        public void The_acacia_is_not_flown_against_a_sun_over_the_frame()
        {
            (float elevation, float azimuth) = Prazsky.Core.SkyDome.SunOver(SceneKind.Savanna, 11);
            Vector3 high = SceneRenderer.DirectionFromElevationAzimuth(elevation, azimuth);
            int against = 0, plains = 0;
            foreach ((int layout, SavannaLandingTests.Plain plain) in SavannaLandingTests.LevelPlains.Value.Take(40))
            {
                plains++;
                IntroShot shot = Reel(plain.Land, layout, (_, _) => 1f, high).SingleOrDefault(s => s.Name == SavannaIntroShots.ACACIA_AGAINST_THE_SUN);
                if (shot == null) continue;

                against++;
                shot.Pose(0.5f, out Vector3 lens, out Vector3 look);
                Vector3 seen = Vector3.TransformNormal(high, Matrix.CreateLookAt(lens, look, Vector3.Up));
                float up = -seen.Y / seen.Z / MathF.Tan(shot.FieldOfView * 0.5f);
                Assert.True(seen.Z < 0f && up < 1f, FormattableString.Invariant($"sceneseed={layout}: the sun stands at {up:F2} of the half frame"));
            }

            _output.WriteLine($"flown against a sun {elevation} up at {against} of {plains} scene seeds");
            Assert.True(against < plains, "a sun 55 degrees up was in the frame everywhere, so nothing was refused");
        }

        /// <summary>
        /// With a cloud before the sun at any moment asked, or no shafts drawn at all, the acacia is the shot it was, to the
        /// pose, and so is the rest of the reel; and the sun is asked about the moment the reel comes to the shot, after the
        /// shots before it. Fails with the answer not waited for, and with the shot's start left out of the moments.
        /// </summary>
        [Fact]
        public void The_acacia_is_flown_as_it_was_under_a_hidden_sun()
        {
            foreach ((int layout, SavannaLandingTests.Plain plain) in SavannaLandingTests.LevelPlains.Value.Take(20))
            {
                IntroShot[] asItWas = SavannaIntroShots.Build(plain.Land, SavannaLandingTests.Crane, SavannaLandingTests.GameTarget,
                    MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, new Random(layout));
                float start = asItWas.TakeWhile(s => s.Name != SavannaIntroShots.ACACIA).Sum(s => s.Seconds);
                var asked = new List<float>();

                foreach (IntroShot[] reel in new[]
                {
                    Reel(plain.Land, layout, null),
                    Reel(plain.Land, layout, (_, _) => 0f),
                    Reel(plain.Land, layout, (_, seconds) => { asked.Add(seconds); return seconds > start + 0.1f ? 0f : 1f; })
                })
                {
                    Assert.Equal(asItWas.Select(s => s.Name), reel.Select(s => s.Name));
                    for (int s = 0; s < reel.Length; s++)
                        foreach (float t in new[] { 0f, 0.4f, 1f })
                        {
                            asItWas[s].Pose(t, out Vector3 lens, out Vector3 look);
                            reel[s].Pose(t, out Vector3 lensNow, out Vector3 lookNow);
                            Assert.Equal((lens, look), (lensNow, lookNow));
                        }
                }

                Assert.All(asked, seconds => Assert.InRange(seconds, start - 1e-3f, start + 3.2f + 1e-3f));
            }

            string prologues = Repository.Code("Game", "Effects", "IntroPrologues.cs");
            Assert.Matches(@"SavannaIntroShots\.Build\(renderer, context\.GamePosition, context\.GameTarget, fieldOfView,\s*context\.SunDirection, context\.SunSeen, random\)", prologues);
        }
    }
}
