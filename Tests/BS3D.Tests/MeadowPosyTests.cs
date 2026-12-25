using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The butterflies and the bees gathered on the pond's bank for the meadow's intro (#1406, <see cref="MeadowPosy"/>,
    /// <c>InsectGather</c> in <c>Meadow/Butterflies.fxh</c> and <c>Meadow/Bees.fxh</c>). They fly on the shot's own clock, so what
    /// the three seconds show is worked out here: the shaders' rolls are carried over (<see cref="Flower"/>, <see cref="Butterfly"/>,
    /// <see cref="Bee"/>), the lines they are carried from are held by <see cref="TheFlightsHereAreTheShaders"/>,
    /// <see cref="MeadowBeesTests"/> and <see cref="MeadowButterfliesTests"/>, and the picture is asked of them: four flowers and no
    /// fifth, every butterfly in the frame for the whole shot, a bee in the air through most of it, every bee landing in it and never
    /// two on one flower. How it looks is
    /// the captures' and the owner's.
    /// </summary>
    public class MeadowPosyTests
    {
        private static readonly string Butterflies = Repository.WithoutComments(Repository.ShaderText("Meadow", "Butterflies.fxh"));
        private static readonly string Bees = Repository.WithoutComments(Repository.ShaderText("Meadow", "Bees.fxh"));
        private static readonly string Surface = Repository.WithoutComments(Repository.ShaderText("Meadow", "Surface.fxh"));
        private static readonly MeadowSceneConfig Config = new();

        private static readonly string Noise = Repository.WithoutComments(Repository.ShaderText("Noise.fxh"));

        private const float FULL_TURN = 6.2831853f;

        //How finely the shot is walked: thirty poses a second
        private const int POSES = 90;

        //---- Noise.fxh's integer hash
        private static uint Mix(uint h)
        {
            unchecked { h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16; return h; }
        }

        internal static uint HashCell(int x, int y) => unchecked(Mix((uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u));
        internal static uint HashSalt(uint seed, uint salt) => unchecked(Mix(seed ^ salt * 0xcb1ab31fu));
        internal static float HashBits(uint h, int first, int count) => ((h >> first) & ((1u << count) - 1u)) / (float)(1u << count);

        private static float Of(string shader, string name) => (float)Repository.Constant(shader, name);

        /// <summary>The big flower a cell carries, where it carries one and it stands (<c>MeadowFlowerIn</c>, <c>MeadowFlowerStands</c>
        /// on this bank, which the path, the island and the oak are far from): its root and its reach.</summary>
        internal static (Vector2 Root, float Reach)? Flower(int x, int z)
        {
            float spacing = Config.Flowers.Spacing;
            var middle = new Vector2((x + 0.5f) * spacing, (z + 0.5f) * spacing);
            float drift = Math.Clamp(ShaderMath.Noise(middle * 0.045f + new Vector2(3.7f)) * 0.5f + 0.5f, 0f, 1f);
            uint seed = HashCell(x, z), seed2 = HashSalt(seed, 1u);
            if (HashBits(seed, 0, 12) < 1f - Config.Flowers.Density * (0.35f + 2.4f * drift * drift)) return null;

            float speciesSize = new[] { 1f, 0.75f, 1.35f, 0.85f, 0.6f }[FlowerSpecies(x, z)], roll = HashBits(seed2, 0, 10);
            float smallest = Of(Surface, "FLOWER_SMALLEST"), largest = Of(Surface, "FLOWER_LARGEST");
            float size = MathF.Min(Config.Flowers.Size * speciesSize * (smallest + (largest - smallest) * roll * roll * roll), 0.45f);
            Vector2 centre = new Vector2(size) + new Vector2(HashBits(seed2, 10, 8), HashBits(seed2, 18, 8)) * (1f - 2f * size);
            Vector2 root = (new Vector2(x, z) + centre) * spacing;

            float cut = TerrainMirror.Meadow(root.X, root.Y, Config), field = TerrainMirror.MeadowGround(root.X, root.Y, Config);
            bool stands = cut - MeadowCarve.PondWaterLevel(Config) >= 0.45f && field - cut <= 0.05f;
            return stands ? (root, size * spacing) : null;
        }

        /// <summary>The species of the big flower of a cell (<c>MeadowFlowerIn</c>): its patch's, or for some its own.</summary>
        internal static int FlowerSpecies(int x, int z)
        {
            float spacing = Config.Flowers.Spacing, patch = Of(Surface, "FLOWER_PATCH"), species = Of(Surface, "FLOWER_SPECIES");
            uint seed = HashCell(x, z);
            if (HashBits(seed, 20, 6) < 0.4f) return (int)(HashBits(seed, 12, 8) * species);
            uint of = HashCell((int)MathF.Floor((x + 0.5f) * spacing / patch), (int)MathF.Floor((z + 0.5f) * spacing / patch));
            return (int)((HashSalt(of, 41u) >> 8) / 16777216f * species);
        }

        /// <summary>The group's flowers, by the cell each stands in: <c>BeeRoams</c>.</summary>
        private static Dictionary<(int X, int Z), Vector2> Posy()
        {
            var posy = new Dictionary<(int, int), Vector2>();
            int x0 = (int)MathF.Floor(MeadowPosy.CENTRE.X / Config.Flowers.Spacing), z0 = (int)MathF.Floor(MeadowPosy.CENTRE.Y / Config.Flowers.Spacing);
            for (int x = x0 - 3; x <= x0 + 3; x++)
                for (int z = z0 - 3; z <= z0 + 3; z++)
                    if (Flower(x, z) is (Vector2 root, _) && Vector2.Distance(root, MeadowPosy.CENTRE) < MeadowPosy.REACH) posy.Add((x, z), root);
            return posy;
        }

        /// <summary>Where a gathered butterfly is <paramref name="t"/> on the group's clock (<c>MeadowButterfliesVS</c>), and its kind.</summary>
        internal static Vector3 Butterfly(Vector2 cell, float t, out int kind)
        {
            uint seed = HashSalt(HashCell((int)cell.X, (int)cell.Y), 1340u), seed2 = HashSalt(seed, 2u), seed3 = HashSalt(seed, 3u), seed4 = HashSalt(seed, 4u);
            Vector2 home = MeadowPosy.CENTRE + (2f * new Vector2(HashBits(seed, 10, 8), HashBits(seed, 18, 8)) - Vector2.One)
                * (Of(Butterflies, "GATHER_SPREAD") * MeadowPosy.REACH);
            float w1 = 0.6f + 0.3f * HashBits(seed2, 0, 6), w2 = -(1.6f + 0.6f * HashBits(seed2, 6, 6));
            float a1 = w1 * t + FULL_TURN * HashBits(seed2, 12, 6), a2 = w2 * t + FULL_TURN * HashBits(seed2, 18, 6);
            Vector2 at = home + (Of(Butterflies, "BUTTERFLY_LOOP") * new Vector2(MathF.Cos(a1), MathF.Sin(a1))
                + Of(Butterflies, "BUTTERFLY_TWIRL") * new Vector2(MathF.Cos(a2), MathF.Sin(a2))) * Of(Butterflies, "GATHER_LOOP");
            float over = 0.45f + 0.9f * HashBits(seed2, 24, 6) + 0.35f * MathF.Sin((0.7f + 0.4f * HashBits(seed4, 0, 8)) * t + FULL_TURN * HashBits(seed4, 8, 8));
            kind = (int)MathF.Floor(HashBits(seed3, 24, 8) * 2.999f);
            return new Vector3(at.X, TerrainMirror.Meadow(at.X, at.Y, Config) + over, at.Y);
        }

        /// <summary>The flower a gathered bee is at on the group's clock, and the one it flies to next; and whether it is in the
        /// air (<c>MeadowBeesVS</c>, <c>BeeVisit</c>).</summary>
        private static (Vector2 At, Vector2 Next, bool Flying) Bee((int X, int Z) home, float t, Dictionary<(int X, int Z), Vector2> posy)
        {
            uint seed = HashSalt(HashCell(home.X, home.Z), 1341u), seed2 = HashSalt(seed, 2u);
            float stay = Of(Bees, "BEE_STAY") * (1f + 0.8f * HashBits(seed2, 0, 6)), period = stay + Of(Bees, "BEE_FLIGHT");
            float clock = t + period * HashBits(seed2, 6, 8), visit = MathF.Floor(clock / period);

            Vector2 Visit(float call)
            {
                uint roll = HashSalt(seed, (uint)(call + 8f));
                for (int k = 0; k < 3; k++)
                {
                    int dx = (int)MathF.Floor(HashBits(roll, 10 * k, 5) * 3f) - 1, dz = (int)MathF.Floor(HashBits(roll, 10 * k + 5, 5) * 3f) - 1;
                    if (posy.TryGetValue((home.X + dx, home.Z + dz), out Vector2 root)) return root;
                }
                return posy[home];
            }

            return (Visit(visit), Visit(visit + 1f), clock - visit * period >= stay);
        }

        private static IntroShot Shot(float drift) =>
            MeadowIntroShots.Insects(Config, null, drift, MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, _ => { });

        //Where a point is in the shot's frame at `t` of its seconds, -1 to 1 each way
        private static Vector2 InFrame(IntroShot shot, float t, float aspect, Vector3 point)
        {
            shot.Pose(t, out Vector3 lens, out Vector3 target);
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), Matrix.CreateLookAt(lens, target, Vector3.Up)
                * Matrix.CreatePerspectiveFieldOfView(shot.FieldOfViewAt(t), aspect, 0.05f, 1000f));
            Assert.True(clip.W > 0f, $"{point} is behind the lens");
            return new Vector2(clip.X, clip.Y) / clip.W;
        }

        /// <summary>
        /// The group is the four flowers it was framed on: the field's rolls put them there on every scene seed, so a change to the
        /// flowers' density, size or spacing, or to the pond's place, that takes one away is told here and not by an empty picture.
        /// Seen to fail with the reach at 3.4, which takes a fifth.
        /// </summary>
        [Fact]
        public void FourFlowersOfTheFieldStandInTheGroup()
        {
            Vector2[] roots = Posy().Values.OrderBy(root => root.X).ToArray();
            Assert.Equal(4, roots.Length);
            Vector2[] framed = { new(-18.88f, -66.25f), new(-16.26f, -67.25f), new(-14.56f, -65.28f), new(-14.09f, -66.35f) };
            for (int i = 0; i < 4; i++)
                Assert.True(Vector2.Distance(framed[i], roots[i]) < 0.02f, $"flower {i} stands at {roots[i]}, framed at {framed[i]}");
        }

        /// <summary>
        /// Every butterfly of the group is in the frame from the shot's first pose to its last, whichever way the lens drifts, at the
        /// narrowest window the game is played in, clear of the frame's edges by more than its wing and over the skip hint; none
        /// comes so near that it fills the picture, and none sinks into the grass before the lens, whose tips stand a little over the
        /// frame's middle; and all three kinds are there. Seen to fail with the shot's clock run from 0, and with the two seconds'
        /// butterflies of #1406 (41, 4), (42, 3), (42, 11), (4, 1) kept for the three.
        /// </summary>
        [Fact]
        public void EveryButterflyIsInTheFrameForTheWholeShot()
        {
            var kinds = new HashSet<int>();
            foreach (float drift in new[] { -1f, 1f })
            {
                IntroShot shot = Shot(drift);
                foreach (Vector2 cell in MeadowPosy.BUTTERFLY_CELLS)
                    for (int pose = 0; pose <= POSES; pose++)
                    {
                        float t = pose / (float)POSES;
                        Vector3 at = Butterfly(cell, MeadowPosy.CLOCK + t * shot.Seconds, out int kind);
                        kinds.Add(kind);
                        shot.Pose(t, out Vector3 lens, out _);
                        Vector2 seen = InFrame(shot, t, 16f / 9f, at);
                        Assert.True(MathF.Abs(seen.X) <= 0.85f && seen.Y <= 0.85f && seen.Y >= -0.12f,
                            $"drift {drift}, the butterfly of {cell} at {t:F2}: {seen} in the frame");
                        Assert.InRange(Vector3.Distance(lens, at), 2.6f, 5.5f);
                    }
            }
            Assert.Equal(3, kinds.Count);
        }

        /// <summary>
        /// Every flower of the group is in the frame for the whole shot with its head over the skip hint, so whichever one a bee is
        /// at or on its way to, it is seen; and the pond's water is behind them. Seen to fail with the lens turned back to the west.
        /// </summary>
        [Fact]
        public void TheFlowersAreInTheFrameAndTheWaterBehindThem()
        {
            foreach (float drift in new[] { -1f, 1f })
            {
                IntroShot shot = Shot(drift);
                for (int pose = 0; pose <= POSES; pose += 10)
                {
                    float t = pose / (float)POSES;
                    foreach (Vector2 root in Posy().Values)
                    {
                        //A head stands 0.6 to 0.9 over the ground (FlowerStemLength at these rolls)
                        Vector2 seen = InFrame(shot, t, 16f / 9f, new Vector3(root.X, TerrainMirror.Meadow(root.X, root.Y, Config) + 0.7f, root.Y));
                        Assert.True(MathF.Abs(seen.X) <= 0.85f && seen.Y >= -0.7f && seen.Y <= 0.5f, $"the flower at {root} is at {seen} in the frame");
                    }

                    (float pondX, float pondZ) = MeadowPath.PondCentre(Config);
                    Vector2 water = InFrame(shot, t, 16f / 9f, new Vector3(pondX, MeadowCarve.PondWaterLevel(Config), pondZ));
                    Assert.True(MathF.Abs(water.X) <= 0.35f && MathF.Abs(water.Y) <= 0.6f, $"the pond's middle is at {water} in the frame");
                }
            }
        }

        /// <summary>
        /// The bees' three seconds: one at each flower's own cell, all four of them landing while the shot runs, one in the air
        /// through all but 0.6 s of it (#1406, the owner: the shot "a little longer", and nothing in it may stand still for
        /// that), and never two sitting on one flower, where their bodies would run into each other. Seen to fail with the clock five
        /// seconds on, and with the two seconds' own clock, 63.2: carried on for a third, it put two bees on one flower.
        /// </summary>
        [Fact]
        public void EveryBeeLandsInTheShotAndNoTwoShareAFlower()
        {
            Dictionary<(int X, int Z), Vector2> posy = Posy();
            float seconds = MeadowIntroShots.INSECTS_SECONDS;
            int landings = 0;
            float still = 0f;
            foreach ((int X, int Z) home in posy.Keys)
                for (int pose = 1; pose <= POSES; pose++)
                {
                    (_, _, bool flew) = Bee(home, MeadowPosy.CLOCK + (pose - 1) * seconds / POSES, posy);
                    (_, _, bool flies) = Bee(home, MeadowPosy.CLOCK + pose * seconds / POSES, posy);
                    if (flew && !flies) landings++;
                }
            Assert.Equal(4, landings);

            for (int pose = 0; pose <= POSES; pose++)
            {
                var sitting = posy.Keys.Select(home => Bee(home, MeadowPosy.CLOCK + pose * seconds / POSES, posy)).Where(bee => !bee.Flying).ToArray();
                Assert.Equal(sitting.Length, sitting.Select(bee => bee.At).Distinct().Count());
                if (sitting.Length == posy.Count) still += seconds / POSES;
            }
            Assert.True(still <= 0.7f, $"for {still:F2} s of the shot no bee is in the air");
        }

        /// <summary>
        /// The shaders gather what is worked out here: while the group is on, every cell handed to the butterflies is one of it, its
        /// home, its loops and its clock the group's; a bee is drawn at every flower of the group and at no other, on that clock,
        /// and visits the group's flowers alone. Without one both are as they were. And every roll the copies above make is the
        /// shaders', line by line, down to the hash: a changed one leaves the copies' picture good and the game's empty. Seen to fail
        /// with the bees left on the scene's clock, and with a species' size, a salt and a butterfly's height changed in the shader.
        /// </summary>
        [Fact]
        public void TheFlightsHereAreTheShaders()
        {
            foreach (string line in new[]
            {
                "h ^= h >> 16;\n    h *= 0x7feb352du;\n    h ^= h >> 15;\n    h *= 0x846ca68bu;\n    h ^= h >> 16;",
                "return (h >> 8) * (1.0 / 16777216.0);",
                "return ((h >> first) & ((1u << count) - 1u)) * (1.0 / (1u << count));",
                "return HashMix(asuint(c.x) * 0x8da6b343u ^ asuint(c.y) * 0xd8163841u);",
                "return HashMix(seed ^ salt * 0xcb1ab31fu);",
            })
                Assert.Contains(line, Noise);

            foreach (string line in new[]
            {
                "return saturate(CloudNoise(at * 0.045 + 3.7) * 0.5 + 0.5);",
                "float2 middle = (cell + 0.5) * FlowerSpacing;",
                "float drift = MeadowFlowerDrift(middle);",
                "float density = FlowerDensity * (0.35 + 2.4 * drift * drift);",
                "flower.seed = HashCell(cell);",
                "HASH seed2 = HashSalt(flower.seed, 1u);",
                "flower.present = step(1.0 - density, HashBits(flower.seed, 0u, 12u));",
                "float patchSpecies = floor(HashUnit(HashSalt(HashCell(floor(middle / FLOWER_PATCH)), 41u)) * FLOWER_SPECIES);",
                "float ownSpecies = floor(HashBits(flower.seed, 12u, 8u) * FLOWER_SPECIES);",
                "float species = HashBits(flower.seed, 20u, 6u) < 0.4 ? ownSpecies : patchSpecies;",
                "float speciesSize = species < 0.5 ? 1.0 : (species < 1.5 ? 0.75 : (species < 2.5 ? 1.35 : (species < 3.5 ? 0.85 : 0.6)));",
                "float sizeRoll = HashBits(seed2, 0u, 10u);",
                "* (FLOWER_SMALLEST + (FLOWER_LARGEST - FLOWER_SMALLEST) * sizeRoll * sizeRoll * sizeRoll), 0.45);",
                "flower.centre = flower.size + float2(HashBits(seed2, 10u, 8u), HashBits(seed2, 18u, 8u)) * (1.0 - 2.0 * flower.size);",
                "bare = carved - water < 0.45 ||",
                "return bare <= 0.0 && sunk <= 0.05;",
            })
                Assert.Contains(line, Surface);

            foreach (string line in new[]
            {
                "bool gathered = InsectGather.z > 0.0;",
                "HASH seed = HashSalt(HashCell(cell), 1340u);",
                "HASH seed2 = HashSalt(seed, 2u);",
                "HASH seed3 = HashSalt(seed, 3u);",
                "HASH seed4 = HashSalt(seed, 4u);",
                "float over = 0.45 + 0.9 * HashBits(seed2, 24u, 6u)",
                "if (!gathered && roll > 2.0 * BUTTERFLY_SHARE) return output;",
                "home = InsectGather.xy + (2.0 * float2(HashBits(seed, 10u, 8u), HashBits(seed, 18u, 8u)) - 1.0) * (GATHER_SPREAD * InsectGather.z);",
                "float t = gathered ? InsectGather.w : MeadowTime;",
                "float w1 = 0.6 + 0.3 * HashBits(seed2, 0u, 6u);",
                "float w2 = -(1.6 + 0.6 * HashBits(seed2, 6u, 6u));",
                "float a1 = w1 * t + 6.2831853 * HashBits(seed2, 12u, 6u);",
                "float a2 = w2 * t + 6.2831853 * HashBits(seed2, 18u, 6u);",
                "if (gathered) at = home + (at - home) * GATHER_LOOP;",
                "+ 0.35 * sin((0.7 + 0.4 * HashBits(seed4, 0u, 8u)) * t + 6.2831853 * HashBits(seed4, 8u, 8u));",
                "output.kind = floor(HashBits(seed3, 24u, 8u) * 2.999);",
            })
                Assert.Contains(line, Butterflies);

            foreach (string line in new[]
            {
                "HASH seed = HashSalt(HashCell(home), 1341u);",
                "HASH seed2 = HashSalt(seed, 2u);",
                "call = HashSalt(seed, HASH_SALT(visit + 8.0));",
                "return InsectGather.z <= 0.0 || distance(root, InsectGather.xy) < InsectGather.z;",
                "if (flower.present > 0.5 && stands && BeeRoams(at))",
                "if (!gathered && HashBits(seed, 0u, 10u) > BEE_SHARE) return output;",
                "if (!BeeRoams(ownRoot)) return output;",
                "float clock = (gathered ? InsectGather.w : MeadowTime) + period * HashBits(seed2, 6u, 8u);",
            })
                Assert.Contains(line, Bees);
        }

        /// <summary>
        /// The group is drawn only while the lens is beside it, and let go once it is not, so it never shows in play, however the
        /// shot ended (skipped, or paused on, when nothing cues it any more); the lens stands well inside that reach and inside the ground
        /// the planting keeps bare for it. Seen to fail with the cue never dropped.
        /// </summary>
        [Fact]
        public void TheGroupIsLetGoWhenTheLensLeaves()
        {
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Assert.Matches(@"if \(Vector2\.Distance\(new Vector2\(lens\.X, lens\.Z\), MeadowPosy\.CENTRE\) <= MeadowPosy\.LENS_WITHIN\)\s*\{[^}]*return _gatherBound = true;\s*\}\s*_insectCue = null;", backdrop);
            Assert.Contains("if (_gatherBound) _insectGatherParam?.SetValue(Vector4.Zero);", backdrop);
            Assert.Contains("if (butterflies && gathered) _butterflies.DrawGathered(_graphicsDevice);", backdrop);
            Assert.Contains("public bool DrawsInsects => InsectModel == MeadowInsectModel.Detailed && DrawsButterflies && DrawsBees && DrawsFlowers;", backdrop);

            foreach (float drift in new[] { -1f, 1f })
                for (int pose = 0; pose <= POSES; pose++)
                {
                    Shot(drift).Pose(pose / (float)POSES, out Vector3 lens, out _);
                    float off = Vector2.Distance(new Vector2(lens.X, lens.Z), MeadowPosy.CENTRE);
                    Assert.True(off < MeadowPosy.CLEARING - 0.5f && off < MeadowPosy.LENS_WITHIN, $"the lens stands {off:F1} from the group's middle");
                }
            //No nearer to it does play's camera or the island come
            Assert.True(MeadowPosy.CENTRE.Length() - MeadowPosy.LENS_WITHIN > IntroGround.ARENA_KEEP_OUT, "the play camera could stand within the group's reach");

            string planting = Repository.Code(Repository.CoreSource("MeadowScatter.cs"));
            Assert.Contains("occupied.Add((MeadowPosy.CENTRE.X, MeadowPosy.CENTRE.Y, MeadowPosy.CLEARING));", planting);
            Assert.Contains("if (!inTheShot) tuftInstances[tuftKind].Add(tuft);", planting);
        }
    }
}
