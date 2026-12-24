using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// #1361: over the cavern's lake the drop cinematic's lens stays over the water and the water stays in its frame. The owner: "the
    /// camera is most likely under the water, so the surface is not seen and the splash is drawn in the air". The real
    /// <c>DropCinematic</c> is flown as <see cref="DropCinematicPathTests"/> flies it, and against real drops
    /// (<see cref="DropFunnelFlight"/>). Seen to fire: the same flights with no water handed to the shot, which is the shot as it
    /// was, dive under the lake (<see cref="Without_the_water_the_shot_dives_under_it"/>).
    /// </summary>
    public class DropCinematicWaterTests
    {
        private const float LAKE_Y = -34f;

        /// <summary>The least the lens may stand over the lake: <c>DropCinematic.WATER_CLEARANCE_LOW</c>.</summary>
        private const float CLEARANCE = 12f;

        /// <summary>Where the subject is well into the drain's throat and the lens has come round the rim.</summary>
        private const float IN_THE_THROAT_Y = -24f;

        private readonly ITestOutputHelper _output;

        public DropCinematicWaterTests(ITestOutputHelper output) => _output = output;

        private static IEnumerable<(string what, List<DropCinematicFlight.Frame> frames)> Flights(bool dry)
        {
            foreach (int balls in new[] { 12, 64, 300 })
                for (int seed = 1; seed <= 40; seed++)
                    foreach (float underside in new[] { float.PositiveInfinity, 4f, -3f })
                    {
                        yield return ($"{balls} balls seed {seed} under {underside}",
                            DropCinematicFlight.Fly(SceneKind.Cavern, seed, balls, glassUnderside: underside, dry: dry));
                        yield return ($"{balls} lingering balls seed {seed} under {underside}",
                            DropCinematicFlight.Fly(SceneKind.Cavern, seed, balls, subjectAt: DropCinematicFlight.LingeringSubject, glassUnderside: underside, dry: dry));
                    }
        }

        [Fact]
        public void The_flights_lake_is_the_caverns_and_is_under_the_drain()
        {
            Assert.Equal(LAKE_Y, new CavernSceneConfig().Water.LevelY);
            Assert.Equal(LAKE_Y, DropCinematicFlight.Lake.LevelY);
            Assert.True(SceneWater.Lake(new CavernChamber(new CavernSceneConfig(), 0)).OnlySeenFromAbove);
        }

        /// <summary>The flights below hand the shot its water themselves; this is the game doing it.</summary>
        [Fact]
        public void The_game_hands_the_shot_the_scenes_water()
        {
            string rules = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Shipped.LevelsDirectory)!, "Screens", "GameplayScreen.Rules.cs"));
            Assert.Matches(@"\n\s*_cinematic\.Begin\([^;]*, _water\);", rules);
        }

        [Fact]
        public void The_lens_stays_over_the_lake()
        {
            float lowest = float.MaxValue;
            foreach ((string what, List<DropCinematicFlight.Frame> frames) in Flights(dry: false))
                foreach (DropCinematicFlight.Frame frame in frames)
                {
                    float over = frame.Lens.Y - LAKE_Y;
                    lowest = MathF.Min(lowest, over);
                    Assert.True(over >= CLEARANCE - 0.01f, $"{what} t={frame.Time:F2}: the lens is {over:F1} over the lake");
                }

            _output.WriteLine($"lowest {lowest:F2} over the lake");
        }

        [Fact]
        public void Without_the_water_the_shot_dives_under_it()
        {
            int flights = 0, under = 0;
            foreach ((_, List<DropCinematicFlight.Frame> frames) in Flights(dry: true))
            {
                flights++;
                if (frames.Any(frame => frame.Lens.Y < LAKE_Y)) under++;
            }

            _output.WriteLine($"{under} of {flights} dry flights go under the lake's level");
            Assert.True(under >= flights * 9 / 10, $"only {under} of {flights} flights go under y {LAKE_Y}, so the test above measures little");
        }

        [Fact]
        public void The_balls_go_into_the_water_inside_the_frame()
        {
            int measured = 0;
            float steepest = 0f, flattest = float.MaxValue;
            foreach ((string what, List<DropCinematicFlight.Frame> frames) in Flights(dry: false))
                foreach (DropCinematicFlight.Frame frame in frames)
                {
                    if (frame.Subject.Y > IN_THE_THROAT_Y || frame.Blend < 0.99f) continue;
                    measured++;

                    //The drain's foot over the lake and the water under it, on a picture 16:9 rolled as the shot is
                    foreach (Vector3 at in new[] { new Vector3(0f, ArenaIsland.FUNNEL_BOTTOM_Y, 0f), new Vector3(0f, LAKE_Y, 0f), new Vector3(3f, LAKE_Y, 3f), new Vector3(-3f, LAKE_Y, -3f) })
                    {
                        Vector2 seen = OnThePicture(frame, at);
                        Assert.True(MathF.Abs(seen.X) < 0.9f && MathF.Abs(seen.Y) < 0.9f, $"{what} t={frame.Time:F2}: {at} is at {seen} of the picture");
                    }

                    //And the surface looked down on, never edge-on
                    Vector3 down = frame.Lens - new Vector3(0f, LAKE_Y, 0f);
                    float angle = MathHelper.ToDegrees(MathF.Atan2(down.Y, new Vector2(down.X, down.Z).Length()));
                    steepest = MathF.Max(steepest, angle);
                    flattest = MathF.Min(flattest, angle);
                    Assert.True(angle > 18f, $"{what} t={frame.Time:F2}: the lake is seen at {angle:F1} degrees");
                }

            _output.WriteLine($"{measured} frames, the lake seen at {flattest:F1} to {steepest:F1} degrees");
            Assert.True(measured > 10000, $"only {measured} frames had the balls in the throat");
        }

        [Theory]
        [InlineData(SceneKind.Sea)]
        [InlineData(SceneKind.Tropical)]
        [InlineData(SceneKind.Meadow)]
        public void No_other_water_moves_the_shot(SceneKind scene)
        {
            //The sea's shot dives into a sea drawn from below (#193); the lagoon and the pond are off to the side of the island
            SceneWater water = scene switch
            {
                SceneKind.Sea => SceneWater.Sea(new SeaSceneConfig(), SeaSurface.Sea(new SeaSceneConfig())),
                SceneKind.Tropical => SceneWater.Lagoon(new TropicalSceneConfig(), SeaSurface.Lagoon(new TropicalSceneConfig())),
                _ => SceneWater.Pond(new MeadowSceneConfig()),
            };

            Assert.False(water.OnlySeenFromAbove);
            for (int seed = 1; seed <= 20; seed++)
                Assert.Equal(DropCinematicFlight.Fly(scene, seed, 64, dry: true), DropCinematicFlight.Fly(scene, seed, 64, water: water));
        }

        [Fact]
        public void A_real_drop_is_filmed_from_over_the_lake()
        {
            float worst = 0f, city = 0f, lowest = float.MaxValue;
            foreach (string level in new[] { "Pennant", "Helix", "Ziggurat" })
                for (int seed = 1; seed <= 4; seed++)
                {
                    List<DropFunnelFlight.Frame> frames = DropFunnelFlight.Fly(level, SceneKind.Cavern, seed, 12);
                    foreach (DropFunnelFlight.Frame frame in frames) lowest = MathF.Min(lowest, frame.Lens.Y - LAKE_Y);

                    worst = MathF.Max(worst, DropFunnelFlight.WorstViewAcceleration(frames, 1f / 75f).acceleration);
                    city = MathF.Max(city, DropFunnelFlight.WorstViewAcceleration(DropFunnelFlight.Fly(level, SceneKind.NeonCity, seed, 12), 1f / 75f).acceleration);
                }

            _output.WriteLine($"lowest {lowest:F2} over the lake, the view's worst {worst:F1} rad/s^2, {city:F1} in the Neon City");
            Assert.True(lowest >= CLEARANCE - 0.01f, $"the lens is {lowest:F1} over the lake");
            //29 when the rolled dive was caught by the bound over the water instead of ending at its height
            Assert.True(worst < 15f, $"the view accelerates {worst:F1} rad/s^2");
        }

        //Where a world point is on the picture, -1 to 1 each way
        private static Vector2 OnThePicture(DropCinematicFlight.Frame frame, Vector3 at)
        {
            Vector3 forward = Vector3.Normalize(frame.Target - frame.Lens);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up)), up = Vector3.Cross(right, forward);
            Vector3 to = at - frame.Lens;
            float depth = Vector3.Dot(to, forward), half = MathF.Tan(frame.FieldOfView * 0.5f);
            Vector2 flat = new(Vector3.Dot(to, right) / depth / half, Vector3.Dot(to, up) / depth / half);

            float cos = MathF.Cos(frame.Roll), sin = MathF.Sin(frame.Roll);
            return new Vector2((flat.X * cos + flat.Y * sin) * 9f / 16f, -flat.X * sin + flat.Y * cos);
        }
    }
}
