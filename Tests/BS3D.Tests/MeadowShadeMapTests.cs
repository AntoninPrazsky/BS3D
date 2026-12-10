using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The shade the meadow's planting lays on its grass (#1340, <see cref="MeadowShadeMap"/>), read as the field's programs read
    /// it, over the stand-in planting the intro's tests lay (<see cref="MeadowIntroShotsTests.Plant"/>) under the meadow's own
    /// dome's sun.
    /// </summary>
    public class MeadowShadeMapTests
    {
        private static readonly MeadowIntroShotsTests.Planting Planting = MeadowIntroShotsTests.Plant(1);
        private static readonly Vector3 Sun = MeadowIntroShotsTests.MeadowSun();
        private static readonly MeadowShadeMap Map = MeadowShadeMap.Bake(Planting.Figures, Sun);

        //The bake's own throw: how far a crown's shadow goes per unit of its height, and which way
        private static (Vector2 along, float height, float run) Throw(Vector3 sun)
        {
            float height = MathF.Max(sun.Y / sun.Length(), 0.25f);
            return (Vector2.Normalize(new Vector2(sun.X, sun.Z)), height, MathF.Sqrt(1f - height * height) / height);
        }

        //How far a point lies from a fence's span, which the figure states as its two ends
        private static float SpanDistance(Vector2 at, PlantFigure span)
        {
            Vector2 a = new(span.Root.X, span.Root.Z), b = new(span.Crown.X, span.Crown.Z), ab = b - a;
            float t = ab.LengthSquared() > 0f ? MathHelper.Clamp(Vector2.Dot(at - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
            return Vector2.Distance(at, a + ab * t);
        }

        private static Vector2 ShadowOf(PlantFigure tree, Vector3 sun)
        {
            (Vector2 along, _, float run) = Throw(sun);
            return new Vector2(tree.Crown.X, tree.Crown.Z) - along * ((tree.Crown.Y - tree.Root.Y) * run);
        }

        /// <summary>
        /// Every low thing stands in a pool of its own: at its figure's edge, all round, the ground sees under 0.55 of the sky.
        /// The pool is seen outside the thing, so it has to be whole out to there. Seen to fail with the pools fading from their
        /// middle as a smooth bump (the first version): 0.88 at a shrub's foot, which no capture showed.
        /// </summary>
        [Fact]
        public void EveryLowThingStandsInAPoolOfItsOwn()
        {
            int read = 0;
            foreach (PlantFigure solid in Planting.Figures.Solids)
            {
                if (solid.Reach <= 0f) continue;

                for (int k = 0; k < 8; k++)
                {
                    float a = k * MathHelper.TwoPi / 8f;
                    float x = solid.Crown.X + MathF.Cos(a) * solid.Reach, z = solid.Crown.Z + MathF.Sin(a) * solid.Reach;
                    float sky = Map.Sky(x, z);
                    Assert.True(sky < 0.55f, FormattableString.Invariant(
                        $"the ground at the edge of a thing of reach {solid.Reach:0.0} at ({x:0.0}, {z:0.0}) sees {sky:0.00} of the sky"));
                    read++;
                }
            }

            Assert.True(read > 400, $"only {read} points round the planting were read: the test shows little");
        }

        /// <summary>
        /// The open field is untouched: wherever nothing stands within twice its own reach and thirty units, and no crown's
        /// shadow lies near, both channels read exactly 1, so the grass the player sees most of is shaded as it was.
        /// </summary>
        [Fact]
        public void TheOpenFieldIsUntouched()
        {
            (_, float height, _) = Throw(Sun);
            int open = 0;

            for (float x = -400f; x <= 400f; x += 37f)
                for (float z = -400f; z <= 400f; z += 37f)
                {
                    var at = new Vector2(x, z);
                    bool near = false;

                    foreach (PlantFigure solid in Planting.Figures.Solids)
                        near |= solid.Reach <= 0f
                            ? SpanDistance(at, solid) < 30f
                            : Vector2.Distance(at, new Vector2(solid.Crown.X, solid.Crown.Z)) < 2f * solid.Reach + 30f;
                    foreach (PlantFigure tree in Planting.Figures.Trees)
                    {
                        near |= Vector2.Distance(at, new Vector2(tree.Crown.X, tree.Crown.Z)) < 2f * tree.Reach + 30f;
                        near |= Vector2.Distance(at, ShadowOf(tree, Sun)) < tree.Reach / height + 30f;
                    }

                    if (near) continue;

                    Assert.Equal(1f, Map.Sky(x, z));
                    Assert.Equal(1f, Map.Sun(x, z));
                    open++;
                }

            Assert.True(open > 100, $"only {open} open points were read: the test shows little");
        }

        /// <summary>
        /// An old tree's crown darkens the ground where the sun throws its shadow and not on the sun's side: under 0.6 of the
        /// sun at the shadow's middle, and that much darker than the point as far towards the sun. Seen to fail with the
        /// shadow thrown towards the sun.
        /// </summary>
        [Fact]
        public void AnOldTreesShadowFallsAwayFromTheSun()
        {
            (Vector2 along, _, float run) = Throw(Sun);

            foreach (PlantFigure tree in Planting.Figures.Trees)
            {
                Vector2 shadow = ShadowOf(tree, Sun);
                Vector2 sunward = new Vector2(tree.Crown.X, tree.Crown.Z) + along * ((tree.Crown.Y - tree.Root.Y) * run);

                float under = Map.Sun(shadow.X, shadow.Y), opposite = Map.Sun(sunward.X, sunward.Y);
                Assert.True(under < 0.6f, FormattableString.Invariant($"the crown at ({tree.Crown.X:0}, {tree.Crown.Z:0}) lets {under:0.00} of the sun through to its shadow"));
                Assert.True(under < opposite - 0.3f, FormattableString.Invariant(
                    $"the crown at ({tree.Crown.X:0}, {tree.Crown.Z:0}) darkens its shadow to {under:0.00} and the sun's side to {opposite:0.00}"));
            }
        }

        /// <summary>
        /// A sun lower than the scene draws sun shadows at throws no crown's shadow here either, while the pools stay: they are
        /// the sky's, not the sun's.
        /// </summary>
        [Fact]
        public void ASunTooLowForShadowsThrowsNone()
        {
            MeadowShadeMap low = MeadowShadeMap.Bake(Planting.Figures, Vector3.Normalize(new Vector3(1f, 0.05f, 0.3f)));

            foreach (Color texel in low.Level(0)) Assert.Equal(255, texel.G);

            PlantFigure first = Planting.Figures.Solids[0];
            Assert.Equal(Map.Sky(first.Crown.X + first.Reach, first.Crown.Z), low.Sky(first.Crown.X + first.Reach, first.Crown.Z));
        }

        /// <summary>
        /// The coarser levels are the finer's average down to one texel, as the sampler's own chain would be, so a distant
        /// pixel reads the shade of all the ground it covers: every texel of every level, both channels, within half a step
        /// of the four under it. And the outer ring of the finest is open, so the ground past the map (the sampler clamps)
        /// reads none. Seen to fail with a level taken from one of the four.
        /// </summary>
        [Fact]
        public void TheCoarserLevelsAreTheFinersAverage()
        {
            Assert.Equal(11, Map.LevelCount);

            double mean = 0.0;
            foreach (Color texel in Map.Level(0)) mean += texel.R;
            mean /= MeadowShadeMap.SIZE * MeadowShadeMap.SIZE;

            double worst = 0.0, sunMean = 0.0;
            foreach (Color texel in Map.Level(0)) sunMean += texel.G;
            sunMean /= MeadowShadeMap.SIZE * MeadowShadeMap.SIZE;

            for (int level = 1; level < Map.LevelCount; level++)
            {
                int size = MeadowShadeMap.SIZE >> level;
                Color[] coarser = Map.Level(level), finer = Map.Level(level - 1);
                Assert.Equal(size * size, coarser.Length);

                for (int z = 0; z < size; z++)
                    for (int x = 0; x < size; x++)
                    {
                        Color a = finer[2 * z * 2 * size + 2 * x], b = finer[2 * z * 2 * size + 2 * x + 1];
                        Color c = finer[(2 * z + 1) * 2 * size + 2 * x], d = finer[(2 * z + 1) * 2 * size + 2 * x + 1];
                        Color texel = coarser[z * size + x];
                        worst = Math.Max(worst, Math.Abs(texel.R - (a.R + b.R + c.R + d.R) / 4.0));
                        worst = Math.Max(worst, Math.Abs(texel.G - (a.G + b.G + c.G + d.G) / 4.0));
                    }
            }

            Assert.True(worst <= 0.5, FormattableString.Invariant($"a coarser texel lies {worst:0.00} from the average of the four under it"));
            Assert.True(sunMean < 254.5, FormattableString.Invariant($"the finest level's sun averages {sunMean:0.0}: no crown threw a shadow, the check sees nothing of it"));

            Assert.True(Math.Abs(Map.Level(Map.LevelCount - 1)[0].R - mean) <= 2.0,
                FormattableString.Invariant($"the last level reads {Map.Level(Map.LevelCount - 1)[0].R} where the finest averages {mean:0.0}"));
            Assert.True(mean < 254.5, FormattableString.Invariant($"the finest level averages {mean:0.0}: nothing was shaded, the check above sees nothing"));

            Color[] finest = Map.Level(0);
            for (int i = 0; i < MeadowShadeMap.SIZE; i++)
            {
                Assert.Equal(Color.White, finest[i]);
                Assert.Equal(Color.White, finest[i * MeadowShadeMap.SIZE]);
            }
        }

        /// <summary>
        /// The map holds the whole planting with its shade: every old tree, stood at the planting's edge
        /// (<see cref="MeadowScatter.OUTER"/>) on the side away from the sun, has its pool and the shadow it throws inside the
        /// map, so no shadow is cut by the map's edge. Seen to fail with the map 480 across the radius (a texel of 0.9375).
        /// </summary>
        [Fact]
        public void TheMapHoldsThePlantingsShade()
        {
            MeadowFigures hills = MeadowIntroShotsTests.OutToTheHills(Planting, 7);
            (Vector2 along, float height, _) = Throw(Sun);
            float half = MeadowShadeMap.SIZE * MeadowShadeMap.TEXEL * 0.5f - MeadowShadeMap.TEXEL;

            foreach (PlantFigure tree in hills.Trees)
            {
                Vector2 root = -along * MeadowScatter.OUTER, lean = new(tree.Crown.X - tree.Root.X, tree.Crown.Z - tree.Root.Z);
                var edge = new PlantFigure(new Vector3(root.X, tree.Root.Y, root.Y), new Vector3(root.X + lean.X, tree.Crown.Y, root.Y + lean.Y),
                    tree.Reach, tree.Stem);

                Vector2 shadow = ShadowOf(edge, Sun);
                float reach = MathF.Max(shadow.Length() + tree.Reach * 0.75f / height, root.Length() + lean.Length() + tree.Reach);
                Assert.True(reach < half, FormattableString.Invariant($"a tree of reach {tree.Reach:0.0} at the planting's edge shades the ground {reach:0} out, past the map's {half:0}"));
            }
        }

        /// <summary>
        /// What the field's programs do with the map is what this class bakes it for: the sky's channel takes the dome's light
        /// and a share of the sun's, the sun's channel the sun's, one tap at the level the pixel's footprint asks for, over the
        /// frame the backdrop states from the map's own constants, and only where the finer meshes are drawn (High and Ultra).
        /// No test draws the field, so the hand-over is read off the source.
        /// </summary>
        [Fact]
        public void TheFieldReadsTheMapAsItIsBaked()
        {
            string surface = System.IO.File.ReadAllText(System.IO.Path.Combine(Repository.Root,
                "BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Meadow", "Surface.fxh"));
            Assert.Contains("float2 shadeUv = (worldPosition.xz - ShadeFrame.xy) * ShadeFrame.z;", surface);
            Assert.Contains("tex2Dlod(ShadeLinear, float4(shadeUv, 0.0, log2(max(footprint / ShadeFrame.w, 1.0)))).xy", surface);
            Assert.Matches(@"float sunlight = CloudSunlight\(worldPosition, SunDirection\) \* carve\.z \* planted\.y \* lerp\(1\.0, planted\.x, SHADE_POOL_SUN\);", surface);
            Assert.Matches(@"float occlusion = \(1\.0 - saturate\(carve\.x / 1\.6\) \* lerp\(0\.25, BROOK_OCCLUSION, carve\.w\)\) \* planted\.x;", surface);

            string backdrop = System.IO.File.ReadAllText(System.IO.Path.Combine(Repository.Root,
                "BS3DLibs", "Prazsky.Core", "Render", "Scenes", "Meadow", "MeadowBackdrop.cs"));
            Assert.Contains("new Vector4(MeadowShadeMap.ORIGIN, 1f / (MeadowShadeMap.SIZE * MeadowShadeMap.TEXEL), MeadowShadeMap.TEXEL)", backdrop);
            Assert.Contains("bool shaded = Services.FineMeshes && (Layers & MeadowLayer.Shade) != 0 && _scatter?.Figures != null;", backdrop);
        }
    }
}
