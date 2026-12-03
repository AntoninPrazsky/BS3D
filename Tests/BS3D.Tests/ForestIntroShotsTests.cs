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
    /// The forest's chapter-intro prologue (#559, #1286): the wood, a grove in the lamps' light, a lamp with the turbine behind it
    /// and the turbine over the crowns. Held over sixty rolls of the planting, at both woods (Low and Medium's and High and
    /// Ultra's): all four shots are found, inside the ten seconds the three before them took; no lens passes through anything that
    /// stands in the wood High and Ultra draw; the lamp's bulb is in the picture all the way up and the turbine's rotor comes into it
    /// and stands clear of the trees. How it reads is the eye's.
    /// </summary>
    public class ForestIntroShotsTests(ITestOutputHelper output)
    {
        private const int ROLLS = 60, POSES = 120;

        //What the three shots before #1286 came to
        private const float MOST_SECONDS = 10f;

        //The vertical field of view the game hands the intro (GameplayScreen.GAME_FOV)
        private const float FIELD_OF_VIEW = MathF.PI / 4.2f;

        //The narrowest window the game is looked at in, 16:9 and the owner's: the projection is Hor+, so the shape changes the width alone
        private static readonly float[] ASPECTS = { 4f / 3f, 16f / 9f, 2.4f };

        //Inside this share of the picture's half-height or half-width a thing is in it, not cut by its edge
        private const float IN_PICTURE = 0.97f;

        private static readonly ForestSceneConfig Forest = new();
        private static readonly Matrix Turbine = ForestTurbineLayout.World(Forest);
        private static readonly Vector3 Hub = Vector3.Transform(ForestTurbineLayout.HUB, Turbine);

        //The figures the meshes are built with (TreeMesh), which a test has no device to build
        private static readonly ForestIntroShots.TreeFigure[] Conifers = Array.ConvertAll(ForestScatterRenderer.CONIFER_VARIANTS, v =>
            new ForestIntroShots.TreeFigure(
                Forest.Trees.ConiferTrunkHeight * v.Height * (v.Stand ? Forest.Trees.ConiferStandTrunk : 1f) + Forest.Trees.ConiferCrownHeight * v.Height,
                Forest.Trees.ConiferCrownRadius * v.Width));

        private static readonly ForestIntroShots.TreeFigure[] Broadleaves = Array.ConvertAll(ForestScatterRenderer.BROADLEAF_SHAPES, v =>
        {
            (float trunkRadius, float trunkHeight, float crownRadius, float crownHeight) = ForestScatterRenderer.BroadleafFigures(Forest.Trees, v);
            MeadowTreeGeometry tree = MeadowTreeMesh.ForestGeometry(trunkRadius, trunkHeight, crownRadius, crownHeight, v.Seed, inLeaf: false);
            return new ForestIntroShots.TreeFigure(tree.Height, tree.CrownReach);
        });

        private sealed record Flight(int Roll, bool Fine, ForestScatter Planting, ForestLampLayout Lamps, IntroShot[] Shots)
        {
            public string Where => $"roll {Roll}, {(Fine ? "High and Ultra" : "Low and Medium")}";
            public IntroShot Shot(string name) => Shots.Single(s => s.Name == name);
        }

        private static readonly Lazy<Flight[]> Flights = new(() => Enumerable.Range(0, ROLLS).AsParallel().AsOrdered().SelectMany(roll =>
        {
            ForestScatter planting = ForestScatterRenderer.Plant(ForestScatterRenderer.DEFAULT_SEED + roll, Forest, (x, z) => TerrainMirror.Forest(x, z, Forest));
            ForestLampLayout lamps = ForestLampLayout.Plan(Forest, planting);
            planting.Understorey = ForestUnderstorey.Plant(Forest, planting, lamps, ForestScatterRenderer.DEFAULT_SEED + roll);
            return new[] { false, true }.Select(fine => new Flight(roll, fine, planting, lamps,
                ForestIntroShots.Build(planting, Conifers, Broadleaves, Forest, lamps, fine, FIELD_OF_VIEW, new Random(roll))));
        }).ToArray());

        private readonly record struct Standing(string What, Vector3 Root, float Top, float Radius, bool Pointed);

        //Every tree of the wood High and Ultra draw, at its mesh's own size: the builder's columns are wider
        private static IEnumerable<Standing> Wood(ForestScatter planting)
        {
            foreach ((string what, ModelInstance[][] buckets, ForestIntroShots.TreeFigure[] figures) in new[]
                { ("a spruce", planting.FineConifers, Conifers), ("a broadleaf", planting.FineBroadleaves, Broadleaves) })
                for (int v = 0; v < buckets.Length; v++)
                    foreach (ModelInstance tree in buckets[v])
                    {
                        float scale = new Vector3(tree.World.M11, tree.World.M12, tree.World.M13).Length();
                        yield return new Standing(what, tree.World.Translation, figures[v].Height * scale, figures[v].Crown * scale, what == "a spruce");
                    }
            foreach (ForestUnderstorey.Standing plant in planting.Understorey.All) yield return new Standing("the understorey", plant.Foot, plant.Height, plant.Reach, false);
        }

        private static float Plan(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

        private static Vector2 InPicture(IntroShot shot, float t, float aspect, Vector3 point)
        {
            shot.Pose(t, out Vector3 at, out Vector3 look);
            Vector4 clip = Vector4.Transform(point, Matrix.CreateLookAt(at, look, Vector3.Up)
                * Matrix.CreatePerspectiveFieldOfView(shot.FieldOfViewAt(t), aspect, 0.1f, 3000f));
            return clip.W <= 0f ? new Vector2(float.PositiveInfinity) : new Vector2(clip.X, clip.Y) / clip.W;
        }

        private static bool IsIn(Vector2 at) => MathF.Abs(at.X) < IN_PICTURE && MathF.Abs(at.Y) < IN_PICTURE;

        //What stands on the line to a point: walked a quarter of a unit at a time against the trees' own shapes, a spruce's a cone
        private static string Hidden(Standing[] wood, Vector3 from, Vector3 to, float reach)
        {
            float length = Vector3.Distance(from, to) - reach;
            Vector3 along = Vector3.Normalize(to - from);
            for (float d = 0f; d < length; d += 0.25f)
            {
                Vector3 p = from + along * d;
                if (p.Y < TerrainMirror.Forest(p.X, p.Z, Forest)) return $"the hill, {d:F0} off";
                foreach (Standing tree in wood)
                {
                    float up = (p.Y - tree.Root.Y) / tree.Top;
                    if (up is < 0f or > 1f) continue;
                    if (Plan(p, tree.Root) < tree.Radius * (tree.Pointed ? 1f - up : 1f)) return $"{tree.What}, {d:F0} off";
                }
            }

            return null;
        }

        [Fact]
        public void EveryPlantingHasTheFourShotsInsideTheTenSecondsItHad()
        {
            //The lamp found at 21 plantings of 60 while a spruce was a whole column to a sight line (SPRUCE_SIGHT)
            foreach (Flight flight in Flights.Value)
            {
                Assert.Equal(new[] { "the forest", "the grove", "the lamp", "the turbine" }, flight.Shots.Select(s => s.Name));
                Assert.True(flight.Shots.Sum(s => s.Seconds) <= MOST_SECONDS + 1e-3f, $"{flight.Where}: {flight.Shots.Sum(s => s.Seconds):F1} s");
            }
        }

        [Fact]
        public void NoLensPassesThroughTheWood()
        {
            //Through the wood High and Ultra draw, whichever is on screen. Seen to fire with the paths held off the base planting's
            //arrays alone, as they were until #1286 (Conifers for FineConifers and the rest)
            float nearest = float.PositiveInfinity;
            foreach (Flight flight in Flights.Value)
            {
                Standing[] wood = Wood(flight.Planting).ToArray();
                foreach (IntroShot shot in flight.Shots)
                    for (int i = 0; i <= POSES; i++)
                    {
                        shot.Pose(i / (float)POSES, out Vector3 lens, out _);
                        Assert.True(lens.Y > TerrainMirror.Forest(lens.X, lens.Z, Forest) + 1f, $"{flight.Where}, {shot.Name}: in the ground at {lens}");
                        foreach (Standing tree in wood)
                        {
                            if (lens.Y > tree.Root.Y + tree.Top) continue;
                            float off = Plan(lens, tree.Root) - tree.Radius;
                            Assert.True(off > 1f, $"{flight.Where}, {shot.Name}: {off:F1} from {tree.What} at {tree.Root}");
                            nearest = MathF.Min(nearest, off);
                        }

                        foreach (ForestLampLayout.Lamp lamp in flight.Lamps.Lamps)
                            Assert.True(lens.Y > lamp.Foot.Y + ForestLampLayout.POLE_LENGTH + 1f || Plan(lens, lamp.Foot) > ForestLampLayout.SHADE_REACH + 1f,
                                $"{flight.Where}, {shot.Name}: {Plan(lens, lamp.Foot):F1} from a lamp's pole");
                        Assert.True(Vector3.Distance(lens, Hub) > ForestTurbineLayout.ROTOR_RADIUS + 20f, $"{flight.Where}, {shot.Name}: in the rotor");
                        Assert.True(new Vector2(lens.X, lens.Z).Length() > ArenaIsland.RADIUS + 4f, $"{flight.Where}, {shot.Name}: over the island");
                    }
            }

            output.WriteLine($"the nearest a lens comes to a crown: {nearest:F2}");
        }

        [Fact]
        public void TheGroveIsSeenFromTheClearingInTheLampsLight()
        {
            //Seen to fire with every heading round the grove allowed (roll 5's grove from behind), and with the thickest grove of the
            //whole planting taken, as it was until #1286
            int lit = 0;
            foreach (Flight flight in Flights.Value)
            {
                IntroShot shot = flight.Shot("the grove");
                shot.Pose(1f, out Vector3 lens, out Vector3 heart);
                Vector2 toArena = -Vector2.Normalize(new Vector2(heart.X, heart.Z)), toLens = Vector2.Normalize(new Vector2(lens.X - heart.X, lens.Z - heart.Z));
                Assert.True(Vector2.Dot(toArena, toLens) > 0.25f, $"{flight.Where}: the grove at {heart} seen from {lens}, from behind");
                if (new Vector2(heart.X, heart.Z).Length() < ForestLampLayout.RING_RADIUS + ForestLampLayout.RANGE) lit++;
            }

            output.WriteLine($"the grove in the lamps' light in {lit} of {Flights.Value.Length}");
            Assert.Equal(Flights.Value.Length, lit);
        }

        [Fact]
        public void TheLampIsInThePictureAllTheWayUpAndTheTurbineBesideIt()
        {
            int withTurbine = 0, shots = 0;
            foreach (Flight flight in Flights.Value)
            {
                IntroShot shot = flight.Shot("the lamp");
                //The lamp it looks at: two poles walked towards each other can leave the lens nearer the other one's
                shot.Pose(0f, out Vector3 start, out Vector3 ahead);
                Vector3 bulb = flight.Lamps.Lamps.Where(l => Plan(l.Foot, start) < 30f)
                    .MaxBy(l => Vector3.Dot(Vector3.Normalize(l.Bulb - start), Vector3.Normalize(ahead - start))).Bulb;
                foreach (float aspect in ASPECTS)
                    for (int i = 0; i <= POSES; i++)
                        Assert.True(IsIn(InPicture(shot, i / (float)POSES, aspect, bulb)),
                            $"{flight.Where}: the bulb at {InPicture(shot, i / (float)POSES, aspect, bulb)} of a {aspect:F2} picture, {i / (float)POSES:F2} into the shot");

                //The shade's open side to the lens: from under it, or the lamp is a dark cone
                shot.Pose(1f, out Vector3 end, out _);
                Assert.True(end.Y < bulb.Y - 4f, $"{flight.Where}: the lens ends {bulb.Y - end.Y:F1} under the bulb");

                shots++;
                Standing[] wood = Wood(flight.Planting).ToArray();
                if (Hidden(wood, end, Hub, ForestTurbineLayout.ROTOR_RADIUS) == null && Hidden(wood, end, Hub - Vector3.Up * 20f, ForestTurbineLayout.ROTOR_RADIUS) == null)
                {
                    withTurbine++;
                    foreach (float aspect in ASPECTS) Assert.True(IsIn(InPicture(shot, 1f, aspect, Hub)), $"{flight.Where}: the turbine out of a {aspect:F2} picture");
                }
            }

            output.WriteLine($"the turbine stands beside the lamp in {withTurbine} of {shots}");
            Assert.True(withTurbine >= 0.8f * shots, $"the turbine stands beside the lamp in {withTurbine} of {shots}");
        }

        [Fact]
        public void TheWholeRotorStandsOverTheWoodFromAThirdOfItsShot()
        {
            foreach (Flight flight in Flights.Value)
            {
                IntroShot shot = flight.Shot("the turbine");
                Standing[] wood = Wood(flight.Planting).ToArray();
                for (int i = POSES / 3; i <= POSES; i++)
                    for (int blade = 0; blade < 12; blade++)
                    {
                        (float sin, float cos) = MathF.SinCos(blade * MathHelper.TwoPi / 12f);
                        Vector3 tip = Vector3.Transform(ForestTurbineLayout.HUB + new Vector3(sin, cos, 0f) * ForestTurbineLayout.ROTOR_RADIUS, Turbine);
                        Vector2 at = InPicture(shot, i / (float)POSES, ASPECTS[0], tip);
                        Assert.True(IsIn(at), $"{flight.Where}: a blade's tip at {at}, {i / (float)POSES:F2} into the shot");
                    }

                shot.Pose(1f, out Vector3 end, out _);
                Assert.Null(Hidden(wood, end, Hub, ForestTurbineLayout.ROTOR_RADIUS));
                Assert.InRange(Plan(end, Hub), 150f, 340f);
            }

            //And its red light is seen to flash whenever the shot begins: it is dark for a second and a half of every four
            for (float clock = 0f; clock < ForestTurbineLayout.BEACON_PERIOD; clock += 0.05f)
            {
                float brightest = 0f;
                for (float t = 0f; t <= Flights.Value[0].Shot("the turbine").Seconds; t += 0.02f) brightest = MathF.Max(brightest, ForestTurbineLayout.Beacon(clock + t));
                Assert.Equal(1f, brightest, 2);
            }
        }

        [Fact]
        public void TheDistanceBetweenTwoSegmentsIsTheNearestTheirPointsCome()
        {
            var random = new Random(1286);
            Vector3 Roll() => new((float)random.NextDouble() * 20f, (float)random.NextDouble() * 20f, (float)random.NextDouble() * 20f);
            for (int n = 0; n < 400; n++)
            {
                //Every eighth pair parallel, every eighth with a point for one of the two
                Vector3 a = Roll(), b = Roll(), c = Roll(), d = n % 8 == 0 ? c + (b - a) * 0.7f : n % 8 == 1 ? c : Roll();
                float nearest = float.PositiveInfinity;
                for (int i = 0; i <= 2000; i++) nearest = MathF.Min(nearest, IntroPaths.DistanceToSegment(Vector3.Lerp(a, b, i / 2000f), c, d));
                float answer = IntroPaths.DistanceBetweenSegments(a, b, c, d);
                Assert.True(MathF.Abs(answer - nearest) < 0.02f, $"pair {n}: {answer:F3}, and the points come to {nearest:F3}");
            }
        }
    }
}
