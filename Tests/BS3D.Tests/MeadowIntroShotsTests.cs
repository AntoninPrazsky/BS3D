using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The meadow's chapter-intro prologue with its two low shots: the slow orbit round the bench (#893, the owner's playtest
    /// asked for "a detailed low-angle shot of the bench under the tree … the camera moves in a half circle very slowly and
    /// is close to the objects") and the look up into a tree's crown from the ground (#1339: "watch a tree's crown, but from a
    /// steep angle from the ground", in the place of the orbit round the hay bales, which the same note dropped). What is
    /// checked here is what a number can say. The bench's is an arc of <c>MeadowIntroShots.ORBIT_TURN</c> (64 degrees since
    /// #1188, 108 since #1107, a half circle before) round its subject, at the pace #945 set, with the whole bench in frame —
    /// and above the skip hint at the bottom of it — from the first pose to the last at three window shapes. The crown's is
    /// an arc of <c>MeadowIntroShots.CROWN_TURN</c> round a trunk at half that pace, the lens held
    /// <c>MeadowIntroShots.CROWN_PITCH</c> over the horizon on a tree that is neither the knoll's oak nor a willow, towards the
    /// sun where the dome has one. Both stand over the ground by their own band, keep off the old trees' stems and every low
    /// solid and out of the water; and the reel ends on the brook home, which lands (<see cref="MeadowLandingTests"/>). How
    /// either reads, and how slow it feels, is the eye's.
    /// <para>
    /// <b>Two bands over the ground, and they are not one.</b> The owner's is the issue's, <see cref="OWNERS_BAND_FROM"/> to
    /// <see cref="OWNERS_BAND_TO"/> (0.6 to 1.5): a low angle, looking up at the subject, which no shot may leave. The shot's own is
    /// narrower and inside it, <c>MeadowIntroShots.ORBIT_ABOVE_FROM</c> to <c>ORBIT_ABOVE_TO</c> (0.7 rising to 1.1), which is what
    /// the lens stands at and what the test holds it to, give or take <see cref="LENS_SLACK"/> for the ground between the points the
    /// arc is built at. A test of the owner's band alone passes a lens that has wandered anywhere in it; the shot's own range is the
    /// one that says the shot is still the one that was built.
    /// </para>
    /// <para>
    /// The planting needs a graphics device (<see cref="MeadowScatter"/> uploads its meshes), so the planting here is built from
    /// the constants and the geometry it keeps without one: the real bench (its own vertices, where
    /// <see cref="MeadowScatter.BenchWorld"/> puts them), bales laid out as the planting lays them, an oak with the figure
    /// <c>MeadowTreeMesh</c> gives it, the two willows by the pond and the four old trees nearest the clearing at the figures
    /// <c>MeadowTreeMesh</c> builds without a device, and shrubs for the rest. A scene seed is a seed of the layout here, as it
    /// is there.
    /// </para>
    /// </summary>
    public class MeadowIntroShotsTests
    {
        private const int ROLLS = 24;

        //The vertical field of view the game hands the intro (GameplayScreen.GAME_FOV), which every shot widens by a tenth
        internal const float INTRO_FIELD_OF_VIEW = MathF.PI / 4.2f;

        //The gameplay pose a meadow level opens on (the Spectrum's first level's log: the lens 30.6 out on the gun's bearing,
        //90 degrees, at the overview lens's height, looking at the field's aim height), which the brook home lands on
        internal static readonly Vector3 GamePosition = new(0f, -8.2f, 30.6f);
        internal static readonly Vector3 GameTarget = new(0f, -1.2f, 0f);

        //The window shapes the owner plays at and the release is looked at in; the projection is Hor+, so the shape changes
        //the width alone
        private static readonly (int Width, int Height)[] Screens = { (3840, 1600), (1920, 1080), (1600, 900) };

        //How finely a shot is walked, poses per shot
        private const int POSES = 120;

        //The owner's band for the lens over the ground (#893's issue), and the slack allowed on the shot's own band: the arc is
        //built at the ground's height under its points and the lens runs between them
        private const float OWNERS_BAND_FROM = 0.6f;
        private const float OWNERS_BAND_TO = 1.5f;
        private const float LENS_SLACK = 0.02f;

        //How far inside every edge the subject must stay, as a share of the frame, as the city's mast is held (#840)
        private const float FRAME_MARGIN = 0.04f;

        //And over the bottom edge by more than the skip hint reaches up it, 12.2 % of the frame's height (measured on the
        //captures, docs/game-feedback/chapter-intro-prologues.md), which is centred there: held for what stands in its width
        private const float FOOT_CLEAR = 0.13f;
        private const float HINT_HALF_WIDTH = 0.35f;

        //The knoll's oak is planted at this scale
        private const float OAK_SCALE = MeadowScatter.KNOLL_OAK_SCALE;

        //A shrub: the sphere round the three meshes, at a middling instance
        private const float SHRUB_UP = 1.6f;

        internal sealed class Planting
        {
            public MeadowSceneConfig Config;
            public MeadowFigures Figures;
            public List<Vector3> BenchPoints;
            public PlantFigure Oak;
            public List<PlantFigure> Willows;
        }

        //An old tree as MeadowTreeMesh grows an Oak and MeadowScatter plants it, at the middle of its draws and sunk 0.35 into the
        //ground: the sphere round the mesh (the crown's centre 11.8 up, a third of the dome's half height under the dome's, a
        //radius of the larger of the reach and the crown's height by 1.15, 17.8), the stem the flare's radius (2.0)
        private static PlantFigure Tree(float x, float z, float ground, float scale) => new(
            new Vector3(x, ground - 0.35f * scale, z), new Vector3(x, ground - 0.35f * scale + 11.8f * scale, z), 17.8f * scale, 2.0f * scale);

        private static PlantFigure Shrub(float x, float z, float ground, float radius) =>
            new(new Vector3(x, ground, z), new Vector3(x, ground + SHRUB_UP, z), radius, 0f);

        internal static Planting Plant(int seed, bool shrubsOffTheArenaSide = true)
        {
            var config = new MeadowSceneConfig();
            float Height(float x, float z) => TerrainMirror.Meadow(x, z, config);
            var rng = new Random(seed);

            (float knollX, float knollZ) = MeadowPath.PathEnd(config);
            float knollGround = Height(knollX, knollZ);
            PlantFigure oak = Tree(knollX, knollZ, knollGround, OAK_SCALE);
            var trees = new List<PlantFigure> { oak };

            //Three more old trees out on the rise, as the planting keeps them (130 and out)
            for (int i = 0; i < 3; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi, d = 130f + 120f * (float)rng.NextDouble();
                float x = MathF.Cos(a) * d, z = MathF.Sin(a) * d;
                trees.Add(Tree(x, z, Height(x, z), 0.9f + 0.25f * (float)rng.NextDouble()));
            }

            //The bench, with its own vertices where the planting puts them
            (float benchX, float benchZ, _) = MeadowScatter.BenchStand(knollX, knollZ);
            float benchGround = Height(benchX, benchZ);
            PlantFigure bench = MeadowScatter.BenchFigure(knollX, knollZ, benchGround);
            Matrix benchWorld = MeadowScatter.BenchWorld(knollX, knollZ, benchGround);
            var benchPoints = new List<Vector3>();
            foreach (var vertex in MeadowScatter.BenchGeometry().Vertices)
            {
                //The legs go 0.4 under the bench's origin, into the ground, where nothing of them is seen
                Vector3 at = Vector3.Transform(vertex.Position, benchWorld);
                at.Y = MathF.Max(at.Y, Height(at.X, at.Z));
                benchPoints.Add(at);
            }

            var solids = new List<PlantFigure>();

            //The bales, in groups of one to three as the planting lays them, off the path, the brook and the pond, each lying
            //along the ground under it (MeadowScatter.BaleWorld, #1338). On any slope, though: the planting refuses the steeper
            //half of these sites (BaleCanLie), and a roll that refused them here would move every shrub rolled after it, and
            //with them every figure measured over these layouts. So the builder is asked of steeper ground than it is given.
            var bales = new List<PlantFigure>();

            bool BaleFree(float x, float z)
            {
                float r = MeadowScatter.BALE_REACH;
                if (MathF.Abs(MeadowPath.Lateral(x, z, config)) < r + 2.2f) return false;
                if (MathF.Abs(MeadowPath.BrookLateral(x, z, config)) < r + config.BrookWidth) return false;
                if (MeadowPath.PondShore(x, z, config) < r + 4f) return false;
                foreach (PlantFigure other in bales)
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(other.Root.X, other.Root.Z)) < 2f * r) return false;
                return true;
            }

            //A shrub stands off the path, the brook and the pond as the planting keeps it (MeadowScatter's Free, at a shrub's
            //2.5): a layout that put one in the pond or the brook had the brook home refused for a shrub over the water. Its
            //radius is rolled either way, so the layout every other test was written against stays as it was.
            void PlantShrub(float x, float z, float radius)
            {
                if (MathF.Abs(MeadowPath.Lateral(x, z, config)) < 2.5f + 2.2f) return;
                if (MathF.Abs(MeadowPath.BrookLateral(x, z, config)) < 2.5f + config.BrookWidth) return;
                if (MeadowPath.PondShore(x, z, config) < 2.5f + 4f) return;
                solids.Add(Shrub(x, z, Height(x, z), radius));
            }

            for (int i = 0, tries = 0; i < 14 && tries < 600; tries++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi;
                float d = MathF.Sqrt(MathHelper.Lerp(110f * 110f, 280f * 280f, (float)rng.NextDouble()));
                float x = MathF.Cos(a) * d, z = MathF.Sin(a) * d;
                if (!BaleFree(x, z)) continue;

                int groupFirst = bales.Count;
                int group = 1 + rng.Next(3);
                for (int g = 0; g < group && i < 14; g++)
                {
                    float gx = x + g * MeadowScatter.BALE_GROUP_SPACING * MathF.Cos(i), gz = z + g * MeadowScatter.BALE_GROUP_SPACING * MathF.Sin(i);
                    if (!BaleFree(gx, gz)) continue;

                    float scale = 0.95f + 0.1f * (float)rng.NextDouble(), yaw = (float)rng.NextDouble() * MathHelper.TwoPi;
                    Matrix world = MeadowScatter.BaleWorld(Height, gx, gz, scale, yaw);
                    bales.Add(PlantFigure.Of(MeadowScatter.BaleBounds, world, 0f));
                    i++;
                }

                //A shrub or two at a random side of a group, near enough that a half circle round it has to choose its side
                if (bales.Count > groupFirst && rng.NextDouble() < 0.6)
                {
                    PlantFigure first = bales[groupFirst];
                    for (int s = 0; s < 1 + rng.Next(2); s++)
                    {
                        float around = (float)rng.NextDouble() * MathHelper.TwoPi, out0 = 7f + 3f * (float)rng.NextDouble();
                        float sx = first.Crown.X + MathF.Cos(around) * out0, sz = first.Crown.Z + MathF.Sin(around) * out0;
                        PlantShrub(sx, sz, 2.5f + 0.8f * (float)rng.NextDouble());
                    }
                }
            }

            //Shrubs about the field, and on the knoll's far side from the arena (behind the bench, where the arena side's
            //half circle is not: the bench is looked at from the arena side)
            for (int i = 0; i < 80; i++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi, d = MathF.Sqrt(MathHelper.Lerp(100f * 100f, 290f * 290f, (float)rng.NextDouble()));
                float x = MathF.Cos(a) * d, z = MathF.Sin(a) * d;
                PlantShrub(x, z, 2.5f + 0.8f * (float)rng.NextDouble());
            }

            float behind = MathF.Atan2(knollZ, knollX);
            for (int i = 0; i < 6 && shrubsOffTheArenaSide; i++)
            {
                float a = behind + ((float)rng.NextDouble() - 0.5f) * 1.2f, d = 14f + 10f * (float)rng.NextDouble();
                float x = knollX + MathF.Cos(a) * d, z = knollZ + MathF.Sin(a) * d;
                solids.Add(Shrub(x, z, Height(x, z), 2.5f + 0.8f * (float)rng.NextDouble()));
            }

            solids.AddRange(bales);
            solids.Add(bench);

            //The two willows by the pond and the four old trees nearest the clearing, where MeadowScatter plants them, at their
            //own figures. Off a roll of their own, so the layout every other test here was written against stays as it was.
            List<PlantFigure> nearTheWater = TreesNearTheWater(config, seed, Height);
            trees.AddRange(nearTheWater);

            return new Planting
            {
                Config = config, Oak = oak, BenchPoints = benchPoints, Willows = nearTheWater.GetRange(0, 2),
                Figures = new MeadowFigures(trees, bench, solids),
            };
        }

        /// <summary>
        /// The willows on the pond's far side from the arena, where the brook comes in (the first two), and four oaks and limes 95 to 150 out
        /// kept off the path, the brook and the pond by their crown's room, as <c>MeadowScatter</c> plants them (its
        /// <c>WILLOW_FROM_SHORE</c> 3.5, <c>PATH_CLEARANCE</c> 2.2 and <c>POND_CLEARANCE</c> 4), each the figure its mesh gives
        /// (<see cref="MeadowTreeMesh.Build"/>, the meshes' own seeds).
        /// </summary>
        internal static List<PlantFigure> TreesNearTheWater(MeadowSceneConfig config, int seed, Func<float, float, float> height)
        {
            var rng = new Random(seed + 1107);
            var planted = new List<PlantFigure>();
            var occupied = new List<(float X, float Z, float R)>();

            PlantFigure Tree(MeadowTreeGeometry tree, float x, float z, float scale)
            {
                Matrix world = Matrix.CreateScale(scale) * Matrix.CreateRotationY((float)rng.NextDouble() * MathHelper.TwoPi)
                    * Matrix.CreateTranslation(x, height(x, z) - 0.35f * scale, z);
                occupied.Add((x, z, tree.CrownReach * scale * 0.75f));
                return PlantFigure.Of(tree.Bounds, world, tree.BaseRadius);
            }

            (float pondX, float pondZ) = MeadowPath.PondCentre(config);
            float awayFromArena = MathF.Atan2(pondZ, pondX);
            foreach (float turn in new[] { -0.75f, 0.95f })
            {
                float a = awayFromArena + turn, reach = config.PondRadius * MeadowPath.PondOutline(a) + 3.5f;
                planted.Add(Tree(TreeMeshes.Value[4], pondX + MathF.Cos(a) * reach, pondZ + MathF.Sin(a) * reach, 0.9f + 0.2f * (float)rng.NextDouble()));
            }

            for (int i = 0, tries = 0; i < 4 && tries < 600; tries++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi, d = MathF.Sqrt(MathHelper.Lerp(95f * 95f, 150f * 150f, (float)rng.NextDouble()));
                float x = MathF.Cos(a) * d, z = MathF.Sin(a) * d;
                MeadowTreeGeometry tree = TreeMeshes.Value[rng.Next(4)];
                float scale = 0.9f + 0.25f * (float)rng.NextDouble(), room = tree.CrownReach * scale * 0.75f;

                if (MathF.Abs(MeadowPath.Lateral(x, z, config)) < room + 2.2f) continue;
                if (MathF.Abs(MeadowPath.BrookLateral(x, z, config)) < room + config.BrookWidth) continue;
                if (MeadowPath.PondShore(x, z, config) < room + 4f) continue;
                if (occupied.Exists(o => (o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z) < (o.R + room) * (o.R + room))) continue;

                planted.Add(Tree(tree, x, z, scale));
                i++;
            }

            return planted;
        }

        //The planting's five tree meshes, as MeadowScatter grows them: two oaks, two limes and the willow
        private static readonly Lazy<MeadowTreeGeometry[]> TreeMeshes = new(() => new[]
        {
            MeadowTreeMesh.Build(MeadowTreeKind.Oak, 6090), MeadowTreeMesh.Build(MeadowTreeKind.Oak, 6091),
            MeadowTreeMesh.Build(MeadowTreeKind.Lime, 6092), MeadowTreeMesh.Build(MeadowTreeKind.Lime, 6093),
            MeadowTreeMesh.Build(MeadowTreeKind.Willow, 6094),
        });

        private static IntroShot[] Shots(Planting planting, int seed) =>
            MeadowIntroShots.Build(planting.Config, planting.Figures, GamePosition, GameTarget, INTRO_FIELD_OF_VIEW, new Random(seed * 7 + 1));

        //Towards a sun as high as the meadow's own dome stands it, on a bearing rolled off the seed (the shot reads the
        //bearing alone, and every side of every tree is asked for)
        private static Vector3 Sun(int seed)
        {
            float bearing = (float)new Random(seed * 13 + 5).NextDouble() * MathHelper.TwoPi, elevation = MathF.Asin(MeadowSun().Y);
            return new Vector3(MathF.Cos(bearing) * MathF.Cos(elevation), MathF.Sin(elevation), MathF.Sin(bearing) * MathF.Cos(elevation));
        }

        //How many layouts the tests of the crown out on the hills walk: the shot alone is cheap to build
        private const int HILL_ROLLS = 400;

        /// <summary>Towards the sun of the meadow's own dome (<c>SkyDome</c>'s <c>SUNS</c>), as the dome works it out.</summary>
        internal static Vector3 MeadowSun()
        {
            (float elevation, float azimuth) = Prazsky.Core.SkyDome.SunOf(Prazsky.Core.SkyDome.SceneDefault(SceneKind.Meadow));
            float up = MathHelper.ToRadians(elevation), round = MathHelper.ToRadians(azimuth), flat = MathF.Cos(up);
            return new Vector3(flat * MathF.Sin(round), MathF.Sin(up), flat * MathF.Cos(round));
        }

        /// <summary>
        /// <paramref name="planting"/> with its three stand-in trees taken out and the planting's other eight old trees put
        /// where <c>MeadowScatter</c> rolls them: oaks and limes 130 to 460 out (its <c>OUTER</c>), kept off the path, the
        /// brook and the pond, each the figure its mesh gives. Off a roll of their own.
        /// </summary>
        internal static MeadowFigures OutToTheHills(Planting planting, int seed)
        {
            MeadowSceneConfig config = planting.Config;
            var rng = new Random(seed + 4242);
            var trees = new List<PlantFigure>(planting.Figures.Trees);
            trees.RemoveRange(1, 3);

            for (int i = 0, tries = 0; i < 8 && tries < 600; tries++)
            {
                float a = (float)rng.NextDouble() * MathHelper.TwoPi, d = MathF.Sqrt(MathHelper.Lerp(130f * 130f, 460f * 460f, (float)rng.NextDouble()));
                float x = MathF.Cos(a) * d, z = MathF.Sin(a) * d;
                MeadowTreeGeometry tree = TreeMeshes.Value[rng.Next(4)];
                float scale = 0.9f + 0.25f * (float)rng.NextDouble(), room = tree.CrownReach * scale * 0.75f;

                if (MathF.Abs(MeadowPath.Lateral(x, z, config)) < room + 2.2f) continue;
                if (MathF.Abs(MeadowPath.BrookLateral(x, z, config)) < room + config.BrookWidth) continue;
                if (MeadowPath.PondShore(x, z, config) < room + 4f) continue;

                Matrix world = Matrix.CreateScale(scale) * Matrix.CreateRotationY((float)rng.NextDouble() * MathHelper.TwoPi)
                    * Matrix.CreateTranslation(x, TerrainMirror.Meadow(x, z, config) - 0.35f * scale, z);
                trees.Add(PlantFigure.Of(tree.Bounds, world, tree.BaseRadius));
                i++;
            }

            return new MeadowFigures(trees, planting.Figures.Bench, planting.Figures.Solids);
        }

        //The tree a crown shot looks up into: the one whose line from root to figure the look stands on
        private static PlantFigure TreeOf(Planting planting, IntroShot crown) => TreeOf(planting.Figures, crown);

        private static PlantFigure TreeOf(MeadowFigures figures, IntroShot crown)
        {
            Vector3 look = LookOf(crown);
            foreach (PlantFigure tree in figures.Trees)
                if (Vector3.Distance(Vector3.Lerp(tree.Root, tree.Crown, MeadowIntroShots.CROWN_LOOK), look) < 0.01f) return tree;

            throw new InvalidOperationException($"the crown's shot looks at {look}, which is on no tree");
        }

        private static float Tall(PlantFigure tree) => tree.Crown.Y - tree.Root.Y;

        //One and the same tree: a figure is a struct, and no two trees stand on one root
        private static bool Same(PlantFigure a, PlantFigure b) => a.Root == b.Root && a.Crown == b.Crown;

        private static IntroShot Named(IntroShot[] shots, string name) => Array.Find(shots, s => s.Name == name);

        private static Vector2 Plan(Vector3 p) => new(p.X, p.Z);

        //The subject of an orbit shot, as it was handed to the builder: the look every pose holds
        private static Vector3 LookOf(IntroShot shot)
        {
            shot.Pose(0.5f, out _, out Vector3 target);
            return target;
        }

        [Fact]
        public void TheBenchAndTheCrownAreInEveryPrologueAndTheBalesInNone()
        {
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                IntroShot[] shots = Shots(Plant(seed), seed);

                Assert.Equal("the valley", shots[0].Name);
                Assert.NotNull(Named(shots, "the bench"));
                Assert.NotNull(Named(shots, "the crown"));

                //#1339: the hay bales have no shot of their own
                Assert.Null(Named(shots, "the bales"));

                //The reel ends on the brook home, which lands, the bench before it; or, where no flight home is clear, on the
                //bench, the brook a run to the pond earlier
                if (shots[^1].Lands) Assert.Equal(new[] { MeadowLanding.NAME, "the bench" }, new[] { shots[^1].Name, shots[^2].Name });
                else Assert.Equal("the bench", shots[^1].Name);

                for (int i = 0; i + 1 < shots.Length; i++)
                    Assert.NotEqual(shots[i].Name, shots[i + 1].Name);
            }
        }

        [Fact]
        public void TheReelRunsTheOrderThatAlternatesWhatTheLensDoes()
        {
            IntroShot[] shots = Shots(Plant(1), 1);
            string[] names = Array.ConvertAll(shots, s => s.Name);
            Assert.Equal(new[] { "the valley", "the crown", "the path", "the bench", MeadowLanding.NAME }, names);
            Assert.True(shots[^1].Lands);

            //Where no flight home is clear (a pose inside the island's own radius, which none reaches), the reel as it was,
            //ending on the bench for the tour's last leg
            IntroShot[] fallback = MeadowIntroShots.Build(Plant(1).Config, Plant(1).Figures, new Vector3(0f, -2f, 15f), GameTarget,
                INTRO_FIELD_OF_VIEW, new Random(8));
            Assert.Equal(new[] { "the valley", "the crown", "the brook", "the path", "the bench" }, Array.ConvertAll(fallback, s => s.Name));
            Assert.False(fallback[^1].Lands);
        }

        [Fact]
        public void TheOrbitIsAnArcRoundTheBenchAtThePaceTheOwnerAskedFor()
        {
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                IntroShot[] shots = Shots(Plant(seed), seed);

                foreach (string name in new[] { "the bench" })
                {
                    IntroShot shot = Named(shots, name);
                    Assert.NotNull(shot);

                    //A glance of about 2 s (#1188: "shorten the shots on the hay rolls and on the bench further", which
                    //reverses #1107's 108 degrees and 3.4 s, a half circle before that) at the 30-34 degrees a second #945
                    //asked for ("a little more slowly"), so 60-70 degrees round
                    Assert.InRange(shot.Seconds, 1.8f, 2.2f);
                    Assert.InRange(MathHelper.ToDegrees(MeadowIntroShots.ORBIT_TURN) / shot.Seconds, 30f, 34f);
                    Assert.InRange(MathHelper.ToDegrees(MeadowIntroShots.ORBIT_TURN), 60f, 70f);

                    //Walked pose by pose: the lens stays one distance from the look, and goes ORBIT_TURN round it
                    Vector3 look = LookOf(shot);
                    shot.Pose(0f, out Vector3 start, out _);
                    shot.Pose(1f, out Vector3 end, out _);
                    Vector2 first = Plan(start) - Plan(look), last = Plan(end) - Plan(look);
                    float radius = first.Length();

                    Assert.Equal(MathF.Cos(MeadowIntroShots.ORBIT_TURN), Vector2.Dot(Vector2.Normalize(first), Vector2.Normalize(last)), 2);
                    Assert.InRange(last.Length(), radius - 0.05f, radius + 0.05f);

                    float swept = 0f;
                    Vector2 before = first;
                    for (int step = 1; step <= POSES; step++)
                    {
                        shot.Pose(step / (float)POSES, out Vector3 position, out _);
                        Vector2 now = Plan(position) - Plan(look);
                        Assert.InRange(now.Length(), radius - 0.05f, radius + 0.05f);

                        swept += MathF.Atan2(before.X * now.Y - before.Y * now.X, Vector2.Dot(before, now));
                        before = now;
                    }

                    Assert.Equal(MeadowIntroShots.ORBIT_TURN, MathF.Abs(swept), 1);
                }
            }
        }

        [Fact]
        public void TheRadiusIsTheSubjectsOwnFigureAndNotAConstant()
        {
            //The bench was resized once (#891): double its figure and the lens stands farther, by the bench's own growth, with
            //no number in the builder to edit
            Planting planting = Plant(3);
            PlantFigure bench = planting.Figures.Bench;
            var bigger = new PlantFigure(bench.Root, bench.Crown, bench.Reach * 2f, bench.Stem);
            var solids = new List<PlantFigure>(planting.Figures.Solids);
            solids.Remove(bench);
            var resized = new MeadowFigures(planting.Figures.Trees, bigger, solids);

            IntroShot small = MeadowIntroShots.Bench(planting.Config, planting.Figures, INTRO_FIELD_OF_VIEW, new Random(1));
            IntroShot large = MeadowIntroShots.Bench(planting.Config, resized, INTRO_FIELD_OF_VIEW, new Random(1));
            Assert.NotNull(small);
            Assert.NotNull(large);

            Assert.True(Radius(large) >= Radius(small) + bench.Reach * 0.9f,
                $"the lens stands {Radius(small):F2} from a bench of reach {bench.Reach:F2} and {Radius(large):F2} from one of {bench.Reach * 2f:F2}");
        }

        //How far the lens stands from what it looks at, in plan
        private static float Radius(IntroShot shot)
        {
            shot.Pose(0f, out Vector3 start, out _);
            return Vector2.Distance(Plan(start), Plan(LookOf(shot)));
        }

        [Fact]
        public void TheLensBacksOffUntilTheWholeSubjectIsInFrameOverTheSkipHint()
        {
            //A subject two and a half times as tall on the bench's own sphere: from the nearest stand, which the bench itself is
            //filmed from, its foot is under the skip hint, so the lens stands farther though the sphere the search starts
            //from has not grown
            Planting planting = Plant(3);
            PlantFigure bench = planting.Figures.Bench;
            var taller = new PlantFigure(bench.Root, bench.Crown + Vector3.Up * 1.5f, bench.Reach, bench.Stem);
            var raised = new MeadowFigures(planting.Figures.Trees, taller, planting.Figures.Solids);

            IntroShot low = MeadowIntroShots.Bench(planting.Config, planting.Figures, INTRO_FIELD_OF_VIEW, new Random(1));
            IntroShot tall = MeadowIntroShots.Bench(planting.Config, raised, INTRO_FIELD_OF_VIEW, new Random(1));
            Assert.NotNull(low);
            Assert.NotNull(tall);

            Assert.True(Radius(tall) >= Radius(low) + 0.7f,
                $"the lens stands {Radius(low):F2} from the bench and {Radius(tall):F2} from a subject two and a half times as tall");
        }

        [Fact]
        public void AStoneWhereTheLensWouldPassIsKeptOffThoughItHidesNothing()
        {
            //A stone on the arc the lens flies, between two of the stands the view is asked from: it hides nothing of the bench
            //from any of them, so only the lens's own clearance stands the lens off it
            Planting planting = Plant(11);
            IntroShot free = MeadowIntroShots.Bench(planting.Config, planting.Figures, INTRO_FIELD_OF_VIEW, new Random(1));
            Assert.NotNull(free);

            free.Pose(0.25f, out Vector3 on, out _);
            var stone = new PlantFigure(new Vector3(on.X, TerrainMirror.Meadow(on.X, on.Z, planting.Config), on.Z), on, 0.3f, 0f);
            var solids = new List<PlantFigure>(planting.Figures.Solids) { stone };
            var stony = new MeadowFigures(planting.Figures.Trees, planting.Figures.Bench, solids);

            IntroShot shot = MeadowIntroShots.Bench(planting.Config, stony, INTRO_FIELD_OF_VIEW, new Random(1));
            Assert.NotNull(shot);

            float nearest = float.MaxValue;
            for (int step = 0; step <= POSES; step++)
            {
                shot.Pose(step / (float)POSES, out Vector3 p, out _);
                nearest = MathF.Min(nearest, Vector3.Distance(p, on));
            }

            Assert.True(nearest >= 1.2f, $"the lens passes {nearest:F2} from a stone on its arc");
            Assert.True(Radius(shot) > Radius(free) + 0.7f, $"the lens stands {Radius(shot):F2} off the bench, {Radius(free):F2} with no stone");
        }

        [Fact]
        public void TheLensIsLowKeepsOffEverythingAndIsNeverOverTheWater()
        {
            //The shot's own band is inside the owner's, so it cannot be retuned out of what he asked for
            Assert.InRange(MeadowIntroShots.ORBIT_ABOVE_FROM, OWNERS_BAND_FROM, OWNERS_BAND_TO);
            Assert.InRange(MeadowIntroShots.ORBIT_ABOVE_TO, OWNERS_BAND_FROM, OWNERS_BAND_TO);

            for (int seed = 1; seed <= ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                IntroShot[] shots = Shots(planting, seed);
                MeadowSceneConfig config = planting.Config;

                foreach (string name in new[] { "the bench", "the crown" })
                {
                    IntroShot shot = Named(shots, name);
                    Assert.NotNull(shot);

                    for (int step = 0; step <= POSES; step++)
                    {
                        shot.Pose(step / (float)POSES, out Vector3 p, out _);
                        string Where() => $"seed {seed}, '{name}' at {step}/{POSES}, {p}";

                        float above = p.Y - TerrainMirror.Meadow(p.X, p.Z, config);
                        Assert.True(above >= MeadowIntroShots.ORBIT_ABOVE_FROM - LENS_SLACK && above <= MeadowIntroShots.ORBIT_ABOVE_TO + LENS_SLACK,
                            $"{Where()}: the lens is {above:F2} over the ground, the shot's own band {MeadowIntroShots.ORBIT_ABOVE_FROM} to {MeadowIntroShots.ORBIT_ABOVE_TO}");

                        //The arena's column, every old tree by its stem, every solid by its own sphere or capsule
                        Assert.True(Plan(p).Length() >= IntroGround.ARENA_KEEP_OUT, $"{Where()}: inside the arena's column");
                        foreach (PlantFigure tree in planting.Figures.Trees)
                            Assert.True(IntroPaths.DistanceToSegment(p, tree.Root, tree.Crown) - tree.Stem >= 0.5f, $"{Where()}: against a trunk");
                        foreach (PlantFigure solid in planting.Figures.Solids)
                        {
                            Assert.True(IntroPaths.DistanceToSegment(p, solid.Root, solid.Crown) - solid.Stem >= 0.5f
                                && Vector3.Distance(p, solid.Crown) - solid.Reach >= 0.5f, $"{Where()}: against a solid at {solid.Crown}");
                        }

                        Assert.True(MeadowPath.PondShore(p.X, p.Z, config) >= 2f, $"{Where()}: over the pond's edge");
                        Assert.True(MathF.Abs(MeadowPath.BrookLateral(p.X, p.Z, config)) >= config.BrookWidth * 0.5f + 2f, $"{Where()}: over the brook");
                    }
                }
            }
        }

        [Fact]
        public void TheBenchIsHeldAgainstTheOaksStemAndNotItsCrown()
        {
            //The fault this guards: the oak's crown is a sphere round its mesh that reaches below the ground (a centre
            //13.6 up, a radius of 20), so with the tree taken whole every lens point under it is inside a solid and the half
            //circle round the bench is refused in every direction. The oak as a sphere among the solids is that tree taken whole.
            Planting planting = Plant(5);
            MeadowFigures figures = planting.Figures;
            Assert.True(Vector3.Distance(figures.Bench.Crown, planting.Oak.Crown) < planting.Oak.Reach,
                "the bench is not inside the oak's crown sphere, which is the premise");

            IntroShot byStem = MeadowIntroShots.Bench(planting.Config, figures, INTRO_FIELD_OF_VIEW, new Random(1));
            Assert.NotNull(byStem);

            var withCrown = new List<PlantFigure>(figures.Solids) { planting.Oak };
            var whole = new MeadowFigures(figures.Trees, figures.Bench, withCrown);
            Assert.Null(MeadowIntroShots.Bench(planting.Config, whole, INTRO_FIELD_OF_VIEW, new Random(1)));
        }

        [Fact]
        public void ABenchBehindAHedgeIsPassedOverAndNotFilmedThroughIt()
        {
            //A wall of shrubs across the arena's side of the bench, as close as the lens goes: no half circle clears it
            Planting planting = Plant(7);
            PlantFigure bench = planting.Figures.Bench;
            Vector2 toArena = Vector2.Normalize(-Plan(bench.Crown));
            Vector2 along = new(-toArena.Y, toArena.X);

            var solids = new List<PlantFigure>(planting.Figures.Solids);
            for (float s = -12f; s <= 12f; s += 2f)
            {
                Vector2 at = Plan(bench.Crown) + toArena * 6f + along * s;
                solids.Add(Shrub(at.X, at.Y, TerrainMirror.Meadow(at.X, at.Y, planting.Config), 3f));
            }

            var walled = new MeadowFigures(planting.Figures.Trees, bench, solids);
            Assert.Null(MeadowIntroShots.Bench(planting.Config, walled, INTRO_FIELD_OF_VIEW, new Random(1)));

            //And the prologue goes on without it
            IntroShot[] shots = MeadowIntroShots.Build(planting.Config, walled, GamePosition, GameTarget, INTRO_FIELD_OF_VIEW, new Random(1));
            Assert.Null(Named(shots, "the bench"));
            Assert.NotNull(Named(shots, "the valley"));
            Assert.NotNull(Named(shots, "the path"));
        }

        [Fact]
        public void ABoulderBetweenTheLensAndTheBenchBlocksTheViewEvenWhereTheLensClearsIt()
        {
            //A boulder on the line from the arena to the bench, a little outside the bench's sphere: a lens on that line stands
            //two units off it and clears it, and sees nothing but its back. A half circle that crosses it is refused whole, at
            //whatever radius, because the view is the middle of the arc.
            Planting planting = Plant(11);
            PlantFigure bench = planting.Figures.Bench;
            Assert.NotNull(MeadowIntroShots.Bench(planting.Config, planting.Figures, INTRO_FIELD_OF_VIEW, new Random(1)));

            Vector2 at = Plan(bench.Crown) + Vector2.Normalize(-Plan(bench.Crown)) * (bench.Reach + 0.7f);
            var solids = new List<PlantFigure>(planting.Figures.Solids) { Shrub(at.X, at.Y, TerrainMirror.Meadow(at.X, at.Y, planting.Config), 1f) };
            var blocked = new MeadowFigures(planting.Figures.Trees, bench, solids);

            Assert.Null(MeadowIntroShots.Bench(planting.Config, blocked, INTRO_FIELD_OF_VIEW, new Random(1)));
        }

        [Fact]
        public void TheCrownIsTheTallestTreeTheLensCanStandUnderAndNeverTheKnollsOakNorAWillow()
        {
            //The premise the look and the willows' refusal stand on: every kind forks about half way up to its figure's middle
            //(so a look held CROWN_LOOK of the way is over the fork, among the limbs), and a willow is half an oak's height on
            //a trunk as thick
            foreach (MeadowTreeGeometry tree in TreeMeshes.Value)
                Assert.InRange(tree.Fork.Y / tree.Bounds.Center.Y, 0.4f, 0.6f);

            int tallest = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                Planting planting = Plant(seed);
                IntroShot crown = MeadowIntroShots.Crown(planting.Config, planting.Figures, null, INTRO_FIELD_OF_VIEW, new Random(seed));
                Assert.True(crown != null, $"seed {seed}: no tree to look up into");

                PlantFigure tree = TreeOf(planting, crown);
                Assert.False(Same(tree, planting.Oak), $"seed {seed}: the crown is the knoll's oak, which the path and the bench show");
                Assert.False(planting.Willows.Exists(willow => Same(willow, tree)), $"seed {seed}: the crown is a willow's, which the brook home flies between");

                bool taller = false;
                foreach (PlantFigure other in planting.Figures.Trees)
                    taller |= !Same(other, planting.Oak) && Tall(other) > Tall(tree);
                if (!taller) tallest++;
            }

            //400 of 400 as the layouts stand: a tree hedged in is the next one's turn (ATreeHedgedInIsPassedOverForTheNext)
            Assert.True(tallest >= 390, $"the crown was the tallest tree's in only {tallest} of 400 layouts");
        }

        [Fact]
        public void TheWillowsAloneGiveNoCrownToLookUpInto()
        {
            //Too short for their trunk's girth: under one the lens cannot stand CROWN_PITCH steep and keep off the stem
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                var trees = new List<PlantFigure> { planting.Oak };
                trees.AddRange(planting.Willows);
                var willows = new MeadowFigures(trees, planting.Figures.Bench, planting.Figures.Solids);

                Assert.Null(MeadowIntroShots.Crown(planting.Config, willows, null, INTRO_FIELD_OF_VIEW, new Random(seed)));

                //And the reel goes on without the shot
                IntroShot[] shots = MeadowIntroShots.Build(planting.Config, willows, GamePosition, GameTarget, INTRO_FIELD_OF_VIEW, new Random(seed));
                Assert.Null(Named(shots, "the crown"));
                Assert.Equal(new[] { "the valley", "the path" }, new[] { shots[0].Name, shots[1].Name });
            }
        }

        [Fact]
        public void TheCrownIsLookedUpIntoAtASteepAngleFromALensThatTurnsSlowlyRoundTheTrunk()
        {
            //The bales' two seconds and no more (#1339): the owner has asked for a shorter intro, never a longer one
            Assert.True(MeadowIntroShots.CROWN_SECONDS <= 2f);
            Assert.InRange(MathHelper.ToDegrees(MeadowIntroShots.CROWN_PITCH), 60f, 80f);

            //Half the bench's pace or less: looking up, the lens's turn round the trunk is the whole picture turning
            Assert.True(MeadowIntroShots.CROWN_DEGREES_PER_SECOND <= MeadowIntroShots.ORBIT_DEGREES_PER_SECOND * 0.5f);

            float flattest = 90f, steepest = 0f;
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                IntroShot shot = Named(Shots(planting, seed), "the crown");
                Assert.NotNull(shot);
                Assert.Equal(MeadowIntroShots.CROWN_SECONDS, shot.Seconds);

                Vector3 look = LookOf(shot);
                PlantFigure tree = TreeOf(planting, shot);
                shot.Pose(0f, out Vector3 start, out _);
                Vector2 before = Plan(start) - Plan(look);
                float radius = before.Length(), swept = 0f;

                //Clear of the stem, and as far off the trunk as shows the held point CROWN_PITCH up: that point's height over
                //the lens by the pitch's tangent, the lens somewhere in the orbit's band over the ground
                float over = MeadowIntroShots.CROWN_LOOK * Tall(tree);
                float tangent = MathF.Tan(MeadowIntroShots.CROWN_PITCH);
                Assert.InRange(radius, MathF.Max(tree.Stem + 1.5f, (over - 2.5f) / tangent), (over + 1f) / tangent);

                for (int step = 0; step <= POSES; step++)
                {
                    shot.Pose(step / (float)POSES, out Vector3 position, out Vector3 target);
                    Assert.True(Vector3.Distance(target, look) < 0.01f, $"seed {seed} at {step}/{POSES}: the lens leaves the crown");

                    Vector3 to = target - position;
                    float pitch = MathHelper.ToDegrees(MathF.Atan2(to.Y, Plan(to).Length()));
                    flattest = MathF.Min(flattest, pitch);
                    steepest = MathF.Max(steepest, pitch);

                    Vector2 now = Plan(position) - Plan(look);
                    Assert.InRange(now.Length(), radius - 0.05f, radius + 0.05f);
                    swept += MathF.Atan2(before.X * now.Y - before.Y * now.X, Vector2.Dot(before, now));
                    before = now;
                }

                Assert.InRange(MathF.Abs(swept), MeadowIntroShots.CROWN_TURN - 0.01f, MeadowIntroShots.CROWN_TURN + 0.01f);
            }

            //Steep on every layout's slope, and never so near straight up that the view's heading is lost: 66.5 to 72.5 over
            //these layouts, the lens standing higher or lower on a hillside than under the trunk
            float asked = MathHelper.ToDegrees(MeadowIntroShots.CROWN_PITCH);
            Assert.True(flattest >= asked - 6f && steepest <= asked + 6f,
                $"the lens looks up at {flattest:F1} to {steepest:F1} degrees over these layouts, {asked:F0} asked");
        }

        [Fact]
        public void OutOnTheHillsTheCrownIsStillLookedUpIntoSteeplyAndFromNear()
        {
            //The planting's other eight old trees stand 130 to 460 out, most of them past where the hills reach their full
            //height (MeadowSceneConfig's ClearingRadius and ClearingTransition, 235), and the shot takes the tallest tree
            //wherever it stands: so this is the ground the shot is really flown over, which Plant's three trees to 250 are not
            float asked = MathHelper.ToDegrees(MeadowIntroShots.CROWN_PITCH);
            float flattest = 90f, steepest = 0f, farthest = 0f;
            for (int seed = 1; seed <= HILL_ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                MeadowFigures figures = OutToTheHills(planting, seed);
                IntroShot shot = MeadowIntroShots.Crown(planting.Config, figures, MeadowSun(), INTRO_FIELD_OF_VIEW, new Random(seed));
                Assert.True(shot != null, $"seed {seed}: no tree of the planting can be stood under");

                for (int step = 0; step <= POSES; step++)
                {
                    shot.Pose(step / (float)POSES, out Vector3 position, out Vector3 target);
                    Vector3 to = target - position;
                    float pitch = MathHelper.ToDegrees(MathF.Atan2(to.Y, Plan(to).Length()));
                    flattest = MathF.Min(flattest, pitch);
                    steepest = MathF.Max(steepest, pitch);
                    farthest = MathF.Max(farthest, to.Length());
                }
            }

            //64.6 to 72.7 degrees over these: a hillside moves the lens under the look, and the view with it
            Assert.True(flattest >= asked - 6f && steepest <= asked + 6f,
                $"the lens looks up at {flattest:F1} to {steepest:F1} degrees out on the hills, {asked:F0} asked");

            //The look is up to 21.3 from the lens, under a tall tree from a stand downhill of it: just past the distance the
            //near plane is held to (RecoilCamera.TARGET_HOLD_DISTANCE), so the plane is at most a seventh farther there and
            //still far nearer than the lens is to the ground
            Assert.True(farthest <= RecoilCamera.TARGET_HOLD_DISTANCE * 1.1f, $"the lens stands {farthest:F1} from the point it holds");
            float near = RecoilCamera.NearPlaneAt(0.05f, farthest, 1000f);
            Assert.True(near < MeadowIntroShots.ORBIT_ABOVE_FROM * 0.1f, $"the near plane is {near:F3} out, the lens {MeadowIntroShots.ORBIT_ABOVE_FROM} over the ground");
        }

        [Fact]
        public void UnderTheMeadowsOwnSunTheDiscStandsLowInTheFrame()
        {
            //The meadow's dome stands its sun 48 degrees up, and the frame of a lens that looks up 70 reaches down to about 46:
            //so the disc is in the picture, low at its foot, and what is promised about this shot's look is promised with it
            //there (the docs say so). A flatter dome's sun, or a steeper CROWN_PITCH, would leave it out.
            Vector3 sun = MeadowSun();
            Assert.Equal(48f, MathHelper.ToDegrees(MathF.Asin(sun.Y)), 1);

            int towards = 0, inFrame = 0;
            float highest = -1f, lowest = 1f;
            for (int seed = 1; seed <= HILL_ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                IntroShot shot = MeadowIntroShots.Crown(planting.Config, OutToTheHills(planting, seed), sun, INTRO_FIELD_OF_VIEW, new Random(seed));
                Assert.NotNull(shot);

                //The layouts whose first stand was good: the lens on the far side of the trunk from the sun, looking its way
                shot.Pose(0.5f, out Vector3 position, out Vector3 target);
                if (Vector2.Dot(Vector2.Normalize(Plan(target - position)), Vector2.Normalize(Plan(sun))) < 0.9998f) continue;
                towards++;

                Matrix viewProjection = Matrix.CreateLookAt(position, target, Vector3.Up)
                    * Matrix.CreatePerspectiveFieldOfView(shot.FieldOfView, 16f / 9f, 0.1f, 5000f);
                Vector4 clip = Vector4.Transform(new Vector4(position + sun * 1000f, 1f), viewProjection);
                float y = clip.Y / clip.W;
                Assert.True(clip.W > 0f && MathF.Abs(clip.X / clip.W) < 0.01f, $"seed {seed}: the sun is not ahead of the lens that looks its way");

                if (y > -1f) inFrame++;
                highest = MathF.Max(highest, y);
                lowest = MathF.Min(lowest, y);
            }

            //In the rest the first stand was not clear and the lens is a step or more round the trunk, the sun off to a side
            Assert.True(towards >= HILL_ROLLS * 3 / 4, $"the lens looked towards the sun in only {towards} of {HILL_ROLLS} layouts");

            //Looking towards it (391 of 400 as the layouts stand), the disc's middle is in the frame's lowest seventh in 355
            //and just under its edge in the rest, 0.05 of the frame's half height at the most: a hillside that tips the view
            //down lifts it, one that tips it up puts it on the edge
            Assert.True(inFrame >= towards * 17 / 20, $"the sun's disc is in the frame in {inFrame} of the {towards} layouts that look towards it");
            Assert.True(highest < -0.65f && lowest > -1.1f, $"the sun's disc stands {lowest:F2} to {highest:F2} up the frame (-1 its lower edge, 1 its upper)");
        }

        [Fact]
        public void ASunStraightOverheadHasTheSideRolledAsNoSunDoes()
        {
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                IntroShot none = MeadowIntroShots.Crown(planting.Config, planting.Figures, null, INTRO_FIELD_OF_VIEW, new Random(seed));
                IntroShot overhead = MeadowIntroShots.Crown(planting.Config, planting.Figures, Vector3.Up, INTRO_FIELD_OF_VIEW, new Random(seed));
                Assert.NotNull(none);
                Assert.NotNull(overhead);

                //A sun with no bearing names no side of the trunk: the same stand as with no sun at all, pose for pose
                for (int step = 0; step <= 4; step++)
                {
                    none.Pose(step / 4f, out Vector3 a, out _);
                    overhead.Pose(step / 4f, out Vector3 b, out _);
                    Assert.True(Vector3.Distance(a, b) < 0.001f, $"seed {seed} at {step}/4: {a} with no sun, {b} with one overhead");
                }
            }
        }

        [Fact]
        public void ThePrologueHandsTheDomesSunToTheMeadowsReel()
        {
            //No test builds a prologue through IntroPrologues (it needs the live renderer), so the hand-over is read off the
            //source: without the sun the crown's side is rolled and every test of the reel still passes
            string prologues = System.IO.File.ReadAllText(System.IO.Path.Combine(Repository.Root, "Game", "Effects", "IntroPrologues.cs"));
            Assert.Matches(@"SceneKind\.Meadow => MeadowIntroShots\.Build\([^;]*?random, context\.SunDirection\)", prologues);

            string game = System.IO.File.ReadAllText(System.IO.Path.Combine(Repository.Root, "Game", "BS3DGame.Menu.cs"));
            Assert.Matches(@"new BS3D\.Effects\.IntroContext\([^;]*?_auroraScatter, _rig\?\.SunDirection,", game);
        }

        [Fact]
        public void WithASunTheLensLooksThroughTheLeavesTowardsIt()
        {
            int towards = 0;
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                Vector3 sun = Sun(seed);
                IntroShot shot = MeadowIntroShots.Crown(planting.Config, planting.Figures, sun, INTRO_FIELD_OF_VIEW, new Random(seed));
                Assert.NotNull(shot);

                //The middle of the arc is the far side of the trunk from the sun, so the view's heading there is the sun's
                shot.Pose(0.5f, out Vector3 position, out Vector3 target);
                float off = MathHelper.ToDegrees(MathF.Acos(MathHelper.Clamp(
                    Vector2.Dot(Vector2.Normalize(Plan(target - position)), Vector2.Normalize(Plan(sun))), -1f, 1f)));
                if (off < 1f) towards++;

            }

            //22 of 24 as the layouts stand; in the others that stand is not clear, and the lens is a step or more round the trunk
            Assert.True(towards >= ROLLS * 3 / 4, $"the lens looked towards the sun in only {towards} of {ROLLS} layouts");
        }

        [Fact]
        public void ATreeByThePondIsNeverLookedUpIntoFromOverItsWater()
        {
            //A lone lime four units outside the pond's shore on the arena's side, the sun over the arena: the far side of the
            //trunk from the sun is the pond, so the first stand is over the water and the lens has to go round
            Planting planting = Plant(9);
            MeadowSceneConfig config = planting.Config;
            (float pondX, float pondZ) = MeadowPath.PondCentre(config);
            float toArena = MathF.Atan2(-pondZ, -pondX);
            float shore = config.PondRadius * MeadowPath.PondOutline(toArena);
            float x = pondX + MathF.Cos(toArena) * (shore + 4f), z = pondZ + MathF.Sin(toArena) * (shore + 4f);
            MeadowTreeGeometry lime = TreeMeshes.Value[2];
            PlantFigure tree = PlantFigure.Of(lime.Bounds, Matrix.CreateTranslation(x, TerrainMirror.Meadow(x, z, config) - 0.35f, z), lime.BaseRadius);
            var lone = new MeadowFigures(new[] { planting.Oak, tree }, planting.Figures.Bench, Array.Empty<PlantFigure>());
            Vector3 sun = new(MathF.Cos(toArena) * 0.8f, 0.6f, MathF.Sin(toArena) * 0.8f);

            int built = 0;
            for (int roll = 1; roll <= 30; roll++)
            {
                IntroShot shot = MeadowIntroShots.Crown(config, lone, sun, INTRO_FIELD_OF_VIEW, new Random(roll));
                if (shot == null) continue;

                built++;
                shot.Pose(0f, out Vector3 start, out _);
                Vector2 look = Plan(LookOf(shot));
                Vector2 first = look - Vector2.Normalize(Plan(sun)) * Vector2.Distance(Plan(start), look);
                Assert.True(MeadowPath.PondShore(first.X, first.Y, config) < 2.5f,
                    $"the far side of the trunk from the sun is {MeadowPath.PondShore(first.X, first.Y, config):F1} from the shore, which is the premise");

                for (int step = 0; step <= POSES; step++)
                {
                    shot.Pose(step / (float)POSES, out Vector3 p, out _);
                    Assert.True(MeadowPath.PondShore(p.X, p.Z, config) >= 2.5f, $"roll {roll} at {step}/{POSES}: the lens is {MeadowPath.PondShore(p.X, p.Z, config):F1} from the pond's shore");
                }
            }

            Assert.True(built == 30, $"a stand off the water was found on only {built} of 30 rolls");
        }

        [Fact]
        public void ATreeHedgedInIsPassedOverForTheNext()
        {
            //Shrubs all round the tree the lens would stand under, where it would stand: no bearing clears them, and the
            //shot is the next tree's
            int passed = 0;
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                IntroShot free = MeadowIntroShots.Crown(planting.Config, planting.Figures, null, INTRO_FIELD_OF_VIEW, new Random(seed));
                Assert.NotNull(free);

                PlantFigure first = TreeOf(planting, free);
                free.Pose(0f, out Vector3 start, out _);
                Vector2 look = Plan(LookOf(free));
                float radius = Vector2.Distance(Plan(start), look);

                var solids = new List<PlantFigure>(planting.Figures.Solids);
                for (int k = 0; k < 12; k++)
                {
                    Vector2 at = look + IntroGround.Heading(k * MathHelper.TwoPi / 12f) * radius;
                    solids.Add(Shrub(at.X, at.Y, TerrainMirror.Meadow(at.X, at.Y, planting.Config), 1.2f));
                }

                var hedged = new MeadowFigures(planting.Figures.Trees, planting.Figures.Bench, solids);
                IntroShot next = MeadowIntroShots.Crown(planting.Config, hedged, null, INTRO_FIELD_OF_VIEW, new Random(seed));
                if (next == null) continue;

                Assert.False(Same(TreeOf(hedged, next), first), $"seed {seed}: the lens stands among the shrubs round the tree");
                passed++;
            }

            Assert.True(passed >= ROLLS * 3 / 4, $"another tree was found in only {passed} of {ROLLS} layouts");
        }

        [Fact]
        public void ThePrologueWithNoPlantingIsTheLandAlone()
        {
            IntroShot[] shots = MeadowIntroShots.Build(new MeadowSceneConfig(), null, GamePosition, GameTarget, INTRO_FIELD_OF_VIEW, new Random(1));
            Assert.Equal(new[] { "the valley", "the path", MeadowLanding.NAME }, Array.ConvertAll(shots, s => s.Name));
            Assert.Null(MeadowIntroShots.Build(null, null, GamePosition, GameTarget, INTRO_FIELD_OF_VIEW, new Random(1)));
        }

        [Fact]
        public void TheWholePrologueRunsNoLongerThanTwentyOneAndAHalfSeconds()
        {
            //The docs state 11-17 s for a prologue (chapter-intro-prologues.md). The meadow ran 24.9 s with its two half circles
            //(#945); since #1107 the orbits are shorter and the brook home lands, so no tour leg follows it: this holds the whole
            //intro under the meadow's own ceiling, the tour's last leg (4.5 s) counted where the reel has no landing. Since #1188
            //moved the time the orbits gave up into the brook home's glide down the brook and past the willows, the intro runs
            //20.2 to 21.0 s over these rolls (the crown's shot, #1339, as long as the bales' it stands for), where it ran 21.0
            //to 21.7 before: the ceiling stands under the old longest, so the intro cannot grow back to it unnoticed (the owner
            //has asked for a shorter intro, never a longer one)
            for (int seed = 1; seed <= ROLLS; seed++)
            {
                IntroShot[] shots = Shots(Plant(seed), seed);
                float seconds = shots[^1].Lands ? 0f : 4.5f;
                foreach (IntroShot shot in shots) seconds += shot.Seconds;

                Assert.True(seconds <= 21.5f, $"seed {seed}: the meadow's intro runs {seconds:F2} s");
            }
        }

        [Fact]
        public void NoCutLandsOnTheSamePictureNudged()
        {
            //The city's rule (CityIntroShotsTests): across a cut the lens changes where it stands or where it looks. Over 400
            //layouts and not the 24 the other tests roll: the one shot free to stand anywhere is the crown's, under any tree
            //on any side of its trunk, and it is held off a nudge by where it looks (up, where every other shot looks along
            //the ground), which this asks of every layout
            for (int seed = 1; seed <= 400; seed++)
            {
                IntroShot[] shots = Shots(Plant(seed), seed);

                for (int i = 0; i + 1 < shots.Length; i++)
                {
                    shots[i].Pose(1f, out Vector3 fromPosition, out Vector3 fromTarget);
                    shots[i + 1].Pose(0f, out Vector3 toPosition, out Vector3 toTarget);

                    Vector3 before = Vector3.Normalize(fromTarget - fromPosition);
                    Vector3 after = Vector3.Normalize(toTarget - toPosition);
                    float angle = MathHelper.ToDegrees(MathF.Acos(MathHelper.Clamp(Vector3.Dot(before, after), -1f, 1f)));
                    float distance = Vector3.Distance(fromPosition, toPosition);

                    Assert.True(angle >= 22f || distance >= 40f,
                        $"seed {seed}: '{shots[i].Name}' -> '{shots[i + 1].Name}' cuts to a view {angle:F0} degrees and {distance:F0} units from the last");
                }
            }
        }

        /// <summary>
        /// The frame (#893, step 4): the bench's every vertex stays inside every edge of the frame, with room
        /// to read, from the first pose of the arc to the last — and over the skip hint, which stands centred on the
        /// bottom edge for the whole intro, up to 12.2 % of the frame's height — at 3840x1600, 1920x1080 and 1600x900.
        /// </summary>
        [Fact]
        public void TheSubjectStaysInFrameAndOverTheSkipHintAtEveryWindowShape()
        {
            float limit = 1f - 2f * FRAME_MARGIN, floor = -(1f - 2f * FOOT_CLEAR);
            int walked = 0;
            string worst = null;
            float worstOver = 0f;

            for (int seed = 1; seed <= ROLLS; seed++)
            {
                Planting planting = Plant(seed);
                IntroShot[] shots = Shots(planting, seed);

                foreach (string name in new[] { "the bench" })
                {
                    IntroShot shot = Named(shots, name);
                    Assert.NotNull(shot);

                    //What the shot is about: the bench's mesh
                    List<Vector3> points = planting.BenchPoints;
                    Assert.NotEmpty(points);
                    walked++;

                    foreach ((int width, int height) in Screens)
                    {
                        Matrix projection = Matrix.CreatePerspectiveFieldOfView(shot.FieldOfView, width / (float)height, 0.1f, 5000f);

                        for (int step = 0; step <= POSES; step++)
                        {
                            shot.Pose(step / (float)POSES, out Vector3 position, out Vector3 target);
                            Matrix viewProjection = Matrix.CreateLookAt(position, target, Vector3.Up) * projection;

                            foreach (Vector3 point in points)
                            {
                                Vector4 clip = Vector4.Transform(new Vector4(point, 1f), viewProjection);
                                float x = clip.X / clip.W, y = clip.Y / clip.W;

                                float over = clip.W <= 0f ? float.PositiveInfinity : MathF.Max(MathF.Abs(x), MathF.Abs(y)) - limit;
                                if (clip.W > 0f && MathF.Abs(x) <= HINT_HALF_WIDTH) over = MathF.Max(over, floor - y);
                                if (over <= worstOver) continue;

                                worstOver = over;
                                worst = $"seed {seed}, '{name}', {width}x{height}, at {step}/{POSES}: x {x:F2}, y {y:F2} (limit {limit:F2}, hint {floor:F2})";
                            }
                        }
                    }
                }
            }

            Assert.True(walked >= ROLLS, $"only {walked} orbits were walked");
            Assert.True(worst == null, $"the subject leaves the frame or goes under the skip hint; the worst: {worst}");
        }
    }
}
