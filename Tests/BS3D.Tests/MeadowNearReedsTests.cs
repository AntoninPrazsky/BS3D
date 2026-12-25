using BS3D.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D.Levels;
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
    /// The reeds on the meadow pond's bank nearer the island (#1405, the owner, of a planting at the two ends of that bank alone:
    /// "more, in the middle too"), held over every planting seed's own roll of them
    /// (<see cref="MeadowScatter.PlantNearReeds"/>), their blades the mesh's own (<see cref="GrassTuftMesh.Geometry"/>): from
    /// behind the gun on every Meadow level the bank is reedy from end to end, the middle too and the ends more, with a gap of
    /// open water and about half of the pond still seen; no stone of the shore stands among them, and neither the chapter
    /// intro's two shots by the pond nor its flight home has a reed across the lens.
    /// </summary>
    public class MeadowNearReedsTests
    {
        private static readonly MeadowSceneConfig Config = new();
        private static readonly float[] ASPECTS = { 16f / 9f, 2.4f };

        //The planting seeds asked, as offsets off the planting's own (a launch rolls one)
        private const int SEEDS = 24;

        //The least share of the pond's water a pose still sees with the reeds standing, or it is no pond any more: the settled
        //view the player plays in (0.87 to 0.88 without them), and the thin bright line a level opens on for four seconds (0.33 to
        //0.35 without them), which a reed half a unit tall already crosses
        private const float FOCUSED_SHARE = 0.48f, OPENING_SHARE = 0.17f;

        //On the settled view the water is asked in thirds across the screen. At least so much of the middle one and of either end
        //is behind a reed: one reads from the gun only where it stands across the water, so a third with less looks like a bare
        //bank; and the middle one is lighter than either end
        private const float MIDDLE_PLANTED = 0.12f, ENDS_PLANTED = 0.25f;

        //And in COLUMNS strips across, with so little behind a reed a strip is open water: the bank has one open stretch at least
        //so wide, or it is a hedge, and none wider, or a part of it is bare
        private const int COLUMNS = 30, GAP_LEAST = 3, GAP_MOST = 8;
        private const float OPEN = 0.05f;

        //How near a reed's blade may come to a flying lens
        private const float FLIGHT_AIR = 0.75f;

        //How near a lens a reed may stand anywhere in the insects' frame: past the insects, which fly 2.5 to 5 units out. The
        //pond's shot stands on the bank among them and is framed by them at its sides: so much of the middle half of its frame at
        //most may be behind one nearer than POND_NEAR
        private const float INSECTS_CLEAR = 5.5f, POND_NEAR = 6f, POND_COVERED = 0.04f;

        private readonly ITestOutputHelper _output;

        public MeadowNearReedsTests(ITestOutputHelper output) => _output = output;

        internal sealed record Reed(BoundingSphere Bounds, Vector3[] Triangles);

        //Every planting seed's near reeds, their blades in the world
        internal static readonly Lazy<List<Reed>[]> Plantings = new(() =>
        {
            (List<VertexPositionNormalTexture> v, List<short> idx, _) =
                GrassTuftMesh.Geometry(MeadowScatter.REED_RADIUS, MeadowScatter.REED_HEIGHT, MeadowScatter.REED_MESH_SEED);

            var plantings = new List<Reed>[SEEDS];
            for (int offset = 0; offset < SEEDS; offset++)
            {
                List<Prazsky.Core.Render.ModelInstance> instances = MeadowScatter.PlantNearReeds(Config, MeadowScatter.DEFAULT_SEED + offset,
                    (x, z) => TerrainMirror.Meadow(x, z, Config));
                var reeds = new List<Reed>(instances.Count);
                foreach (var instance in instances)
                {
                    var triangles = new List<Vector3>();
                    //Each segment of a blade is one quad emitted twice, a face either way: the first of each pair
                    for (int i = 0; i < idx.Count; i += 12)
                        for (int k = 0; k < 6; k++) triangles.Add(Vector3.Transform(v[idx[i + k]].Position, instance.World));
                    reeds.Add(new Reed(BoundingSphere.CreateFromPoints(triangles), triangles.ToArray()));
                }

                plantings[offset] = reeds;
            }

            return plantings;
        });

        //And where each stands
        private static readonly Lazy<List<Vector2>[]> Roots = new(() => Enumerable.Range(0, SEEDS).Select(offset =>
            MeadowScatter.PlantNearReeds(Config, MeadowScatter.DEFAULT_SEED + offset, (_, _) => 0f)
                .Select(instance => new Vector2(instance.World.Translation.X, instance.World.Translation.Z)).ToList()).ToArray());

        [Fact]
        public void EveryPlantingSeedStandsEveryReedOfEveryClump()
        {
            int reeds = MeadowScatter.NEAR_REED_CLUMPS.Sum(clump => clump.Reeds);
            for (int offset = 0; offset < SEEDS; offset++) Assert.Equal(reeds, Plantings.Value[offset].Count);
        }

        //The shore's stones, 0.2 to 0.7 past the water and up to 0.9 of a unit round (MeadowScatter), wherever one is let stand
        [Fact]
        public void NoStoneOfTheShoreStandsAmongTheReeds()
        {
            (float pondX, float pondZ) = MeadowPath.PondCentre(Config);
            int bearings = 0;
            float nearest = float.MaxValue;
            for (float a = 0f; a < MathHelper.TwoPi; a += 0.01f)
            {
                if (MeadowScatter.InNearReedClump(a)) continue;
                bearings++;
                foreach (float past in new[] { 0.2f, 0.45f, 0.7f })
                {
                    float r = Config.PondRadius * MeadowPath.PondOutline(a) + past;
                    var stone = new Vector2(pondX + MathF.Cos(a) * r, pondZ + MathF.Sin(a) * r);
                    foreach (List<Vector2> roots in Roots.Value)
                        foreach (Vector2 root in roots) nearest = MathF.Min(nearest, Vector2.Distance(stone, root));
                }
            }

            _output.WriteLine(FormattableString.Invariant($"{bearings} bearings a stone may stand at, a reed's root {nearest:0.00} from its middle at the nearest"));
            Assert.True(bearings > 300, $"a stone may stand at only {bearings} of 629 bearings");
            Assert.True(nearest >= 0.9f, FormattableString.Invariant($"a reed's root {nearest:0.00} from a stone's middle"));
        }

        [Fact]
        public void TheWaterIsStillSeenPastTheNearBanksReeds()
        {
            List<Vector3> water = MeadowPondViewTests.Water(0.5f);
            Assert.True(water.Count > 1200, $"only {water.Count} points of the pond's water");

            var levels = LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName)).Levels
                .Select(entry => Path.Combine(Shipped.LevelsDirectory, entry.File))
                .Where(file => Level.Load(file).Scene == SceneKind.Meadow).ToList();
            Assert.True(levels.Count >= 10, $"only {levels.Count} Meadow levels");

            //The ground and the island hide the same points from a lens whatever is planted: asked once a lens
            var open = new Dictionary<Vector3, bool[]>();
            var worst = new Dictionary<string, (float Share, float Middle, float Ends, float Fuller, int GapLeast, int GapMost, string Where)>();

            foreach (string file in levels)
                foreach (float aspect in ASPECTS)
                    foreach ((string pose, Vector3 lens, Vector3 target, float fov) in PlayViewOpenings.Open(file, aspect).Poses)
                    {
                        if (!open.TryGetValue(lens, out bool[] clear))
                            open[lens] = clear = water.Select(point => MeadowPondViewTests.Clear(lens, point)).ToArray();

                        Matrix viewProjection = Matrix.CreateLookAt(lens, target, Vector3.Up) * Matrix.CreatePerspectiveFieldOfView(fov, aspect, 0.1f, 2000f);
                        var seen = new List<(Vector3 Point, float ScreenX)>();
                        for (int i = 0; i < water.Count; i++)
                        {
                            Vector3 ndc = PlayViewOpenings.Project(water[i], viewProjection, out bool ahead);
                            if (clear[i] && PlayViewOpenings.InFrame(ndc, ahead)) seen.Add((water[i], ndc.X));
                        }

                        float left = seen.Min(s => s.ScreenX), right = seen.Max(s => s.ScreenX);
                        string kind = pose == "opening" ? "opening" : "focused";
                        for (int offset = 0; offset < SEEDS; offset++)
                        {
                            int[] all = new int[COLUMNS], hidden = new int[COLUMNS];
                            foreach ((Vector3 point, float x) in seen)
                            {
                                int column = Math.Min(COLUMNS - 1, (int)((x - left) / (right - left) * COLUMNS));
                                all[column]++;
                                if (Behind(Plantings.Value[offset], lens, point)) hidden[column]++;
                            }

                            float Third(int third) => hidden.Skip(third * COLUMNS / 3).Take(COLUMNS / 3).Sum()
                                / (float)all.Skip(third * COLUMNS / 3).Take(COLUMNS / 3).Sum();
                            float share = (seen.Count - hidden.Sum()) / (float)water.Count;
                            float middle = Third(1), ends = MathF.Min(Third(0), Third(2));
                            int gap = 0, run = 0;
                            for (int i = 0; i < COLUMNS; i++)
                            {
                                run = hidden[i] <= OPEN * all[i] ? run + 1 : 0;
                                gap = Math.Max(gap, run);
                            }

                            string where = FormattableString.Invariant($"{Path.GetFileNameWithoutExtension(file)}, {aspect:0.00}:1, {pose}, seed +{offset}");
                            if (!worst.TryGetValue(kind, out var w)) w = (1f, 1f, 1f, 1f, COLUMNS, 0, where);
                            worst[kind] = (MathF.Min(w.Share, share), MathF.Min(w.Middle, middle), MathF.Min(w.Ends, ends),
                                MathF.Min(w.Fuller, ends - middle), Math.Min(w.GapLeast, gap), Math.Max(w.GapMost, gap), share < w.Share ? where : w.Where);

                            Assert.True(share >= (kind == "opening" ? OPENING_SHARE : FOCUSED_SHARE),
                                FormattableString.Invariant($"{where}: {share:0.00} of the pond's water in sight past the reeds"));
                            if (kind == "opening") continue;

                            Assert.True(middle >= MIDDLE_PLANTED,
                                FormattableString.Invariant($"{where}: only {middle:0.00} of the middle of the water behind a reed, so the middle of the bank looks bare"));
                            Assert.True(ends >= ENDS_PLANTED,
                                FormattableString.Invariant($"{where}: only {ends:0.00} of the water's barer end behind a reed, so that end of the bank looks bare"));
                            Assert.True(ends > middle,
                                FormattableString.Invariant($"{where}: {middle:0.00} of the middle of the water behind a reed and {ends:0.00} of its barer end"));
                            Assert.True(gap >= GAP_LEAST && gap <= GAP_MOST,
                                FormattableString.Invariant($"{where}: the widest stretch of open water is {gap} of {COLUMNS} strips"));
                        }
                    }

            foreach ((string kind, var w) in worst)
                _output.WriteLine(FormattableString.Invariant(
                    $"{kind}: at least {w.Share:0.000} of the water seen ({w.Where}); behind a reed at least {w.Middle:0.000} of its middle and {w.Ends:0.000} of either end, an end by {w.Fuller:0.000} more at the least; the widest open stretch {w.GapLeast} to {w.GapMost} strips of {COLUMNS}"));
        }

        //The insects' still shot (#1406; High, Ultra), at both ends of its drift: no reed between the lens and the insects
        [Fact]
        public void TheIntrosShotOfTheInsectsHasNoReedAcrossTheLens()
        {
            List<Reed> all = Plantings.Value.SelectMany(reeds => reeds).ToList();
            float nearest = float.MaxValue;
            Shots((planting, drift) => MeadowIntroShots.Insects(planting.Config, planting.Figures, drift, MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, _ => { }),
                (layout, lens, viewProjection) =>
                {
                    //Only what could come nearer than the nearest found so far
                    foreach (Reed reed in all.Where(reed => Vector3.Distance(lens, reed.Bounds.Center) - reed.Bounds.Radius < nearest))
                        foreach (Vector3 point in reed.Triangles)
                        {
                            float away = Vector3.Distance(lens, point);
                            if (away >= nearest) continue;
                            Vector3 ndc = PlayViewOpenings.Project(point, viewProjection, out bool ahead);
                            if (!ahead || MathF.Abs(ndc.X) >= 1f || MathF.Abs(ndc.Y) >= 1f) continue;
                            nearest = away;
                            Assert.True(away >= INSECTS_CLEAR, FormattableString.Invariant(
                                $"layout {layout}: a reed {away:0.0} from the lens in the frame, at {ndc.X:0.00},{ndc.Y:0.00}"));
                        }
                });
            _output.WriteLine(FormattableString.Invariant($"the nearest reed in the frame {nearest:0.0} from the lens"));
        }

        //And the pond's (below High), which stands on that bank: the reeds frame it at the sides, and the water, the lilies and
        //the brook's mouth across the middle stay clear of them
        [Fact]
        public void TheIntrosShotOfThePondLooksOutBetweenTheReeds()
        {
            float most = 0f;
            Shots((planting, drift) => MeadowIntroShots.Pond(planting.Config, planting.Figures, drift, MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW),
                (layout, lens, viewProjection) =>
                {
                    Matrix screen = Matrix.Invert(viewProjection);
                    int asked = 0, covered = 0;
                    for (float x = -0.5f; x <= 0.5f; x += 0.025f)
                        for (float y = -0.975f; y < 1f; y += 0.05f)
                        {
                            Vector4 far = Vector4.Transform(new Vector4(x, y, 0.9f, 1f), screen);
                            Vector3 way = Vector3.Normalize(new Vector3(far.X, far.Y, far.Z) / far.W - lens);
                            asked++;
                            if (Behind(Plantings.Value[layout % SEEDS], lens, lens + way * POND_NEAR)) covered++;
                        }

                    float share = covered / (float)asked;
                    most = MathF.Max(most, share);
                    Assert.True(share <= POND_COVERED, FormattableString.Invariant(
                        $"layout {layout}: {share:0.000} of the middle of the frame behind a reed at the lens"));
                });
            _output.WriteLine(FormattableString.Invariant($"at most {most:0.000} of the middle of the frame behind a reed at the lens"));
        }

        //A still shot over every layout, at both ends and the middle of its drift either way
        private static void Shots(Func<MeadowIntroShotsTests.Planting, float, IntroShot> build, Action<int, Vector3, Matrix> look)
        {
            for (int layout = 1; layout <= SEEDS; layout++)
            {
                MeadowIntroShotsTests.Planting planting = MeadowIntroShotsTests.Plant(layout);
                foreach (float drift in new[] { -1f, 1f })
                {
                    IntroShot shot = build(planting, drift);
                    Assert.NotNull(shot);
                    foreach (float t in new[] { 0f, 0.5f, 1f })
                    {
                        shot.Pose(t, out Vector3 lens, out Vector3 at);
                        look(layout, lens, Matrix.CreateLookAt(lens, at, Vector3.Up)
                            * Matrix.CreatePerspectiveFieldOfView(shot.FieldOfViewAt(t), 16f / 9f, 0.1f, 2000f));
                    }
                }
            }
        }

        //The flight home (#1107) from the poses the game's lens takes: the axes and between, 29, 37 and 45 out
        [Fact]
        public void TheFlightHomeKeepsOffTheNearBanksReeds()
        {
            List<Reed> all = Plantings.Value.SelectMany(reeds => reeds).ToList();
            int flights = 0;
            float nearest = float.MaxValue;
            for (int layout = 1; layout <= 12; layout++)
            {
                MeadowIntroShotsTests.Planting planting = MeadowIntroShotsTests.Plant(layout);
                for (int bearing = 0; bearing < 12; bearing++)
                    foreach (float radius in new[] { 29f, 37f, 45f })
                    {
                        float angle = MathHelper.TwoPi * bearing / 12f;
                        var pose = new Vector3(MathF.Cos(angle) * radius, MeadowIntroShotsTests.GamePosition.Y, MathF.Sin(angle) * radius);
                        IntroShot shot = MeadowLanding.Build(planting.Config, planting.Figures, pose, MeadowIntroShotsTests.GameTarget,
                            MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, new Random(layout * 100 + bearing));
                        if (shot == null) continue;
                        flights++;

                        for (int step = 0; step <= 600; step++)
                        {
                            shot.Pose(step / 600f, out Vector3 lens, out _);
                            float off = Nearest(all, lens, nearest);
                            nearest = MathF.Min(nearest, off);
                            Assert.True(off >= FLIGHT_AIR, FormattableString.Invariant(
                                $"layout {layout}, bearing {bearing}, radius {radius}, at {step}/600: a reed {off:0.00} from the flying lens"));
                        }
                    }
            }

            Assert.True(flights > 400, $"only {flights} flights");
            _output.WriteLine(FormattableString.Invariant($"{flights} flights, the nearest a reed {nearest:0.00} from the lens"));
        }

        //How near a lens a blade's edge comes, asked only of the reeds that could come nearer than the nearest found so far
        private static float Nearest(List<Reed> reeds, Vector3 lens, float sofar)
        {
            float nearest = sofar;
            foreach (Reed reed in reeds)
            {
                if (Vector3.Distance(lens, reed.Bounds.Center) - reed.Bounds.Radius >= nearest) continue;
                Vector3[] t = reed.Triangles;
                for (int i = 0; i < t.Length; i += 3)
                    for (int e = 0; e < 3; e++)
                        nearest = MathF.Min(nearest, IntroPaths.DistanceToSegment(lens, t[i + e], t[i + (e + 1) % 3]));
            }

            return nearest;
        }

        //Whether a blade stands on the line from the lens to the point
        internal static bool Behind(List<Reed> reeds, Vector3 lens, Vector3 point)
        {
            Vector3 way = point - lens;
            float length = way.Length();
            var ray = new Ray(lens, way / length);
            foreach (Reed reed in reeds)
            {
                if (ray.Intersects(reed.Bounds) is not float near || near > length) continue;
                Vector3[] t = reed.Triangles;
                for (int i = 0; i < t.Length; i += 3)
                    if (Crosses(ray, length, t[i], t[i + 1], t[i + 2])) return true;
            }

            return false;
        }

        //Möller and Trumbore's, from either side
        private static bool Crosses(Ray ray, float length, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, p = Vector3.Cross(ray.Direction, ac);
            float det = Vector3.Dot(ab, p);
            if (MathF.Abs(det) < 1e-9f) return false;

            Vector3 from = ray.Position - a;
            float u = Vector3.Dot(from, p) / det;
            if (u < 0f || u > 1f) return false;

            Vector3 q = Vector3.Cross(from, ab);
            float v = Vector3.Dot(ray.Direction, q) / det;
            if (v < 0f || u + v > 1f) return false;

            float along = Vector3.Dot(ac, q) / det;
            return along > 0f && along < length;
        }
    }
}
