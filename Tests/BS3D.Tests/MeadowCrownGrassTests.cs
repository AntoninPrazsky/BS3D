using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The intro's look up into a crown stands clear of the grass (#1340, the owner: "a little higher, so that no grass blades clip
    /// through the picture"). The blades of High and Ultra are functions of the world cell alone (<c>Meadow/Blades.fxh</c>), so each
    /// one round the lens is worked out here as the shader does it and thrown through the shot's lens: none may cross the frame,
    /// whatever the wind, at any pose of the shot, over the layouts of <see cref="MeadowIntroShotsTests"/>.
    /// </summary>
    public class MeadowCrownGrassTests
    {
        private static readonly string Blades = Repository.WithoutComments(Repository.ShaderText("Meadow", "Blades.fxh"));
        private static readonly string Flowers = Repository.WithoutComments(Repository.ShaderText("Meadow", "Flowers.fxh"));
        private static readonly MeadowSceneConfig Config = new();

        private static float Of(string name) => (float)Repository.Constant(Blades, name);

        private static readonly float Height = Of("BLADE_HEIGHT"), Width = Of("BLADE_WIDTH"), Sink = Of("BLADE_SINK"), LeanMost = Of("BLADE_LEAN");

        //How far round the arc's middle the blades are laid: past the arc's ends (3 units) by as far as the tallest stalk, a unit over
        //the lens, could stand and still reach over the frame's lower corner, 21 degrees up at 2.4:1
        private const float ROUND = 6f, WITHIN = 2.5f;

        //Under this over its own ground no blade can cross the picture of a lens as low as the walk below is asked for
        private const float LOWEST_ASKED = 0.9f;

        private const int LAYOUTS = 400, POSES = 40;

        //The windows it is asked at: the narrowest the game is played in and the owner's desktop, whose corners look lower
        private static readonly float[] Aspects = { 16f / 9f, 2.4f };

        private readonly record struct Blade(Vector3 Root, float Height, float Width, Vector3 Across, Vector3 Lean);

        /// <summary>The blades of the ring by the lens within <see cref="ROUND"/> of a point that stand taller than
        /// <paramref name="taller"/> (<c>MeadowBladesVS</c>, each at its whole size, which one near the lens has).</summary>
        private static List<Blade> BladesRound(Vector2 at, float taller)
        {
            var blades = new List<Blade>();
            float cell = MeadowBlades.CELL;
            int ox = (int)MathF.Floor(at.X / cell), oz = (int)MathF.Floor(at.Y / cell), r = (int)MathF.Ceiling(ROUND / cell);

            for (int x = ox - r; x <= ox + r; x++)
                for (int z = oz - r; z <= oz + r; z++)
                    for (uint b = 0; b < MeadowBlades.BLADES; b++)
                    {
                        uint seed = MeadowPosyTests.HashSalt(MeadowPosyTests.HashCell(x, z), b);
                        uint seed2 = MeadowPosyTests.HashSalt(seed, 1u), seed3 = MeadowPosyTests.HashSalt(seed, 2u);
                        float stalk = MeadowPosyTests.HashBits(seed3, 12, 4) >= 0.9375f ? 1.9f : 1f;
                        float roll = MeadowPosyTests.HashBits(seed, 28, 4) * 0.75f + MeadowPosyTests.HashBits(seed2, 0, 4) * 0.25f;
                        float whole = Height * (0.5f + 1.1f * roll * roll) * stalk;
                        if (whole * 1.5f <= taller) continue;   //the patches' tallest

                        Vector2 root = (new Vector2(x, z) + new Vector2(MeadowPosyTests.HashBits(seed, 0, 10), MeadowPosyTests.HashBits(seed, 10, 10))) * cell;
                        float height = whole * (0.5f + Math.Clamp(ShaderMath.Noise(root * 0.22f + new Vector2(3.3f)) * 0.6f + 0.5f, 0f, 1f));
                        if (height <= taller) continue;

                        float widthRoll = MeadowPosyTests.HashBits(seed2, 4, 6), yaw = MeadowPosyTests.HashBits(seed2, 10, 10) * MathHelper.TwoPi;
                        Vector3 across = new(MathF.Cos(yaw), 0f, MathF.Sin(yaw)), face = new(-across.Z, 0f, across.X);
                        blades.Add(new Blade(new Vector3(root.X, TerrainMirror.Meadow(root.X, root.Y, Config), root.Y), height,
                            Width * (0.6f + widthRoll * widthRoll), across, face * (LeanMost * (MeadowPosyTests.HashBits(seed3, 0, 4) * 2f - 1f))));
                    }

            return blades;
        }

        /// <summary>Whether any of a blade is in the frame, laid over by the least wind, the most or one between.</summary>
        private static bool Crosses(in Blade blade, in Matrix viewProjection)
        {
            Vector3 downwind = Vector3.Normalize(new Vector3(Config.Wind.X, 0f, Config.Wind.Y));
            foreach (float wind in new[] { 0.06f, 0.19f, 0.32f })
            {
                Vector3 bend = blade.Height * (blade.Lean + downwind * wind);
                float bent = MathF.Min(1f, bend.Length() / blade.Height);
                for (int s = 0; s <= 12; s++)
                {
                    float t = s / 12f, half = 0.5f * blade.Width * MathF.Pow(1f - t, 0.8f);
                    Vector3 spine = blade.Root + new Vector3(0f, (blade.Height + Sink) * t * (1f - 0.3f * bent * t) - Sink, 0f) + bend * (t * t);
                    if (InFrame(spine + blade.Across * half, viewProjection) || InFrame(spine - blade.Across * half, viewProjection)) return true;
                }
            }

            return false;
        }

        private static bool InFrame(Vector3 point, in Matrix viewProjection)
        {
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), viewProjection);
            return clip.W > 0.02f && MathF.Abs(clip.X) <= clip.W && MathF.Abs(clip.Y) <= clip.W;
        }

        /// <summary>How many of the layouts have a blade across the picture at some pose, the lens stood <paramref name="lower"/>
        /// under the shot's own, and one of them told.</summary>
        private static int LayoutsWithGrassInTheFrame(int layouts, float lower, out string told)
        {
            int crossed = 0;
            told = null;
            for (int seed = 1; seed <= layouts; seed++)
            {
                MeadowIntroShotsTests.Planting planting = MeadowIntroShotsTests.Plant(seed);
                IntroShot shot = MeadowIntroShots.Crown(planting.Config, MeadowIntroShotsTests.OutToTheHills(planting, seed), MeadowIntroShotsTests.MeadowSun(),
                    MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, new Random(seed));
                shot.Pose(0.5f, out Vector3 middle, out _);
                List<Blade> blades = BladesRound(new Vector2(middle.X, middle.Z), LOWEST_ASKED);

                bool here = false;
                for (int pose = 0; pose <= POSES && !here; pose++)
                {
                    shot.Pose(pose / (float)POSES, out Vector3 lens, out Vector3 look);
                    lens.Y -= lower;
                    foreach (float aspect in Aspects)
                    {
                        Matrix viewProjection = Matrix.CreateLookAt(lens, look, Vector3.Up)
                            * Matrix.CreatePerspectiveFieldOfView(shot.FieldOfView, aspect, 0.02f, 100f);
                        foreach (Blade blade in blades)
                            if (Vector2.Distance(new Vector2(blade.Root.X, blade.Root.Z), new Vector2(lens.X, lens.Z)) < WITHIN && Crosses(blade, viewProjection))
                            {
                                here = true;
                                told ??= FormattableString.Invariant($"layout {seed}, pose {pose}/{POSES} at {aspect:F2}: a blade {blade.Height:F2} tall at {blade.Root}, the lens at {lens}");
                                break;
                            }
                        if (here) break;
                    }
                }
                if (here) crossed++;
            }

            return crossed;
        }

        /// <summary>
        /// No blade crosses the picture. The same walk sees one in nearly every layout from a lens 1.4 lower, where the shot stood
        /// until the owner's note, so an empty answer is not a blind one. Seen to fail with the shot's band at 0.7 to 1.1 (every
        /// layout) and at 2 to 2.4 (one).
        /// </summary>
        [Fact]
        public void NoBladeCrossesTheLookUpIntoTheCrown()
        {
            Assert.True(LayoutsWithGrassInTheFrame(20, lower: 1.4f, out _) >= 18, "the walk does not see the grass a lens down in it has before it");
            int crossed = LayoutsWithGrassInTheFrame(LAYOUTS, lower: 0f, out string told);
            Assert.True(crossed == 0, $"grass crosses the picture in {crossed} of {LAYOUTS} layouts: {told}");
        }

        /// <summary>Whether any of the head or the stem of a cell's flower is in the frame, laid over by the least wind and nod, the
        /// most or half way (<c>MeadowFlowersVS</c>, the flower at its whole stand, which one near the lens has).</summary>
        private static bool FlowerCrosses(int x, int z, Vector2 root, float reach, Vector3 sunward, in Matrix viewProjection)
        {
            int species = MeadowPosyTests.FlowerSpecies(x, z);
            uint seed3 = MeadowPosyTests.HashSalt(MeadowPosyTests.HashCell(x, z), 3u);
            float tall = 0.5f + Math.Clamp(ShaderMath.Noise(root * 0.22f + new Vector2(3.3f)) * 0.6f + 0.5f, 0f, 1f);
            float stem = MathF.Max(0.6f * new[] { 1f, 1f, 1.2f, 1.1f, 0.45f }[species] * (0.85f + 0.45f * MeadowPosyTests.HashBits(seed3, 0, 8)) * tall,
                species < 4 ? 1.2f * reach : 0f);
            float yaw = MeadowPosyTests.HashBits(seed3, 20, 6) * MathHelper.TwoPi, cup = new[] { 0.12f, 0.6f, 0.45f, 0.22f, 0f }[species];
            Vector3 lean = new(MathF.Cos(yaw), 0f, MathF.Sin(yaw)), downwind = Vector3.Normalize(new Vector3(Config.Wind.X, 0f, Config.Wind.Y));
            Vector3 foot = new(root.X, TerrainMirror.Meadow(root.X, root.Y, Config), root.Y);

            foreach (float wind in new[] { 0.035f, 0.11f, 0.185f })
            {
                Vector3 bend = stem * (lean * (0.12f * MeadowPosyTests.HashBits(seed3, 26, 6)) + downwind * wind);
                for (int s = 0; s <= 12; s++)
                    if (InFrame(foot + new Vector3(0f, stem * s / 12f, 0f) + bend * (s * s / 144f), viewProjection)) return true;

                Vector3 up = Vector3.Normalize(Vector3.Up + 2f * bend / stem + 0.35f * sunward + 0.2f * lean);
                Vector3 bz = Vector3.Normalize(Vector3.Cross(Vector3.UnitX, up)), bx = Vector3.Cross(up, bz), top = foot + new Vector3(0f, stem, 0f) + bend;
                foreach (float rho in new[] { 0.5f, 1f })
                    for (int s = 0; s < 32; s++)
                    {
                        float turn = s / 32f * MathHelper.TwoPi, rise = species < 4 ? cup * reach * rho * MathF.Sqrt(rho) : 0.6f * reach * MathF.Sqrt(1f - rho * rho);
                        if (InFrame(top + (bx * MathF.Cos(turn) + bz * MathF.Sin(turn)) * (1.02f * rho * reach) + up * rise, viewProjection)) return true;
                    }
            }

            return false;
        }

        /// <summary>How many of the layouts have a big flower across the picture at some pose, and one of them told.</summary>
        private static int LayoutsWithAFlowerInTheFrame(int layouts, float lower, out string told)
        {
            int crossed = 0;
            told = null;
            float spacing = Config.Flowers.Spacing;
            Vector3 sun = MeadowIntroShotsTests.MeadowSun(), sunward = Vector3.Normalize(new Vector3(sun.X, 0f, sun.Z));
            for (int seed = 1; seed <= layouts; seed++)
            {
                MeadowIntroShotsTests.Planting planting = MeadowIntroShotsTests.Plant(seed);
                IntroShot shot = MeadowIntroShots.Crown(planting.Config, MeadowIntroShotsTests.OutToTheHills(planting, seed), sun,
                    MeadowIntroShotsTests.INTRO_FIELD_OF_VIEW, new Random(seed));

                bool here = false;
                for (int pose = 0; pose <= POSES && !here; pose += 2)
                {
                    shot.Pose(pose / (float)POSES, out Vector3 lens, out Vector3 look);
                    lens.Y -= lower;
                    int cx = (int)MathF.Floor(lens.X / spacing), cz = (int)MathF.Floor(lens.Z / spacing);
                    Matrix viewProjection = Matrix.CreateLookAt(lens, look, Vector3.Up)
                        * Matrix.CreatePerspectiveFieldOfView(shot.FieldOfView, Aspects[1], 0.02f, 100f);
                    for (int x = cx - 2; x <= cx + 2 && !here; x++)
                        for (int z = cz - 2; z <= cz + 2 && !here; z++)
                            if (MeadowPosyTests.Flower(x, z) is (Vector2 root, float reach) && FlowerCrosses(x, z, root, reach, sunward, viewProjection))
                            {
                                here = true;
                                told ??= FormattableString.Invariant($"layout {seed}, pose {pose}/{POSES}: the flower of cell {x}, {z}, its head {reach:F2} wide, the lens at {lens}");
                            }
                }
                if (here) crossed++;
            }

            return crossed;
        }

        /// <summary>Nor does a flower, over the same layouts. Seen to fail with the band at 0.7 to 1.1.</summary>
        [Fact]
        public void NoFlowerCrossesTheLookUpIntoTheCrown()
        {
            int crossed = LayoutsWithAFlowerInTheFrame(LAYOUTS, lower: 0f, out string told);
            Assert.True(crossed == 0, $"a flower crosses the picture in {crossed} of {LAYOUTS} layouts: {told}");
        }

        /// <summary>The blades and the flowers here are the shaders': every roll and every size they are worked out by, line by line.
        /// Seen to fail with the stalks' share changed there.</summary>
        [Fact]
        public void TheGrassHereIsTheShaders()
        {
            foreach (string line in new[]
            {
                "HASH seed = HashSalt(HashCell(worldCell), HASH_SALT(BladeSalt + input.Blade.x));",
                "HASH seed2 = HashSalt(seed, 1u);",
                "HASH seed3 = HashSalt(seed, 2u);",
                "float2 root = (worldCell + float2(HashBits(seed, 0u, 10u), HashBits(seed, 10u, 10u))) * cell;",
                "float tall = 0.5 + saturate(GradientNoise2(root * 0.22 + 3.3) * 0.6 + 0.5);",
                "tall *= 1.0 + 0.9 * step(0.9375, HashBits(seed3, 12u, 4u));",
                "float heightRoll = HashBits(seed, 28u, 4u) * 0.75 + HashBits(seed2, 0u, 4u) * 0.25;",
                "float height = BLADE_HEIGHT * (0.5 + 1.1 * heightRoll * heightRoll) * tall * lerp(0.3, 1.0, worn) * presence;",
                "float widthRoll = HashBits(seed2, 4u, 6u);",
                "float width = max(BLADE_WIDTH * (0.6 + widthRoll * widthRoll) * presence, BladePixel * range);",
                "float yaw = HashBits(seed2, 10u, 10u) * 6.2831853;",
                "float3 bend = height * (face * (BLADE_LEAN * (HashBits(seed3, 0u, 4u) * 2.0 - 1.0))",
                "+ downwind * (0.1 + 0.18 * (gust * 0.5 + 0.5) + 0.04 * flutter));",
                "+ float3(0.0, (height + BLADE_SINK) * t * (1.0 - 0.3 * bent * t), 0.0) + bend * (t * t)",
                "+ across * (0.5 * width * input.Blade.z * pow(saturate(1.0 - t), 0.8));",
            })
                Assert.Contains(line, Blades);
            foreach (string line in new[]
            {
                "static const float FLOWER_STEM = 0.6;",
                "return species < 0.5 ? 0.12 : (species < 1.5 ? 0.6 : (species < 2.5 ? 0.45 : (species < 3.5 ? 0.22 : 0.0)));",
                "return species < 0.5 ? 1.0 : (species < 1.5 ? 1.0 : (species < 2.5 ? 1.2 : (species < 3.5 ? 1.1 : 0.45)));",
                "return max(FLOWER_STEM * FlowerStemShare(flower.species) * (0.85 + 0.45 * HashBits(seed3, 0u, 8u)) * tall,",
                "float3 bend = stem * (lean * (0.12 * HashBits(seed3, 26u, 6u)) + downwind * (0.06 + 0.1 * (gust * 0.5 + 0.5) + 0.025 * nod));",
                "return normalize(float3(0.0, 1.0, 0.0) + 2.0 * bend / max(stem, 1e-3) + 0.35 * sunward + 0.2 * lean);",
            })
                Assert.Contains(line, Flowers);
            Assert.Contains("_salt.SetValue(ring * 977f);", Repository.Code(Repository.CoreSource("MeadowBlades.cs")));
        }
    }
}
