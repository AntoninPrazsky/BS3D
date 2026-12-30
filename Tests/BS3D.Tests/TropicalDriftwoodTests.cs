using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The driftwood on the tropical beach (#1447): every piece lies in the sand from end to end, as the sand's grid draws it, by the
    /// measure of the forest's and the aurora's logs. Asked of many plantings, because the Game rolls one at every launch and three in
    /// four were worse than the default one. Seen to fail with the pieces left as they were planted, level at the height of their
    /// middles: 17.5 % of the pieces of the beach's own 200 plantings had an end more than 0.05 in the air so, the worst 0.68.
    /// It holds the draw order of what stands in the lagoon too, the driftwood and the waterline's rocks with their moss
    /// (<see cref="WhatStandsInTheWaterIsDrawnBeforeTheLagoon"/>, #1447, #1448).
    /// </summary>
    public class TropicalDriftwoodTests
    {
        private const int PLANTINGS = 64;

        private static readonly TropicalSceneConfig CONFIG = new();

        [Fact]
        public void NoDriftwoodHangsOverTheSand()
        {
            Func<float, float, float> sand = TropicalBackdrop.DrawnGround(CONFIG);
            int pieces = 0;
            float steepest = 0f;

            for (int roll = 0; roll < PLANTINGS; roll++)
            {
                (ModelInstance[][] wood, Slab[][] bodies) = Plant(roll, sand);
                (int logs, float climbs) = ObjectsFromMediumTests.AssertLogsLie(wood, bodies, sand);

                //A roll that lands inland of the band or out in the lagoon plants nothing, so a planting has a few fewer than asked for
                Assert.InRange(logs, CONFIG.Dressing.DriftCount / 2, CONFIG.Dressing.DriftCount);
                pieces += logs;
                steepest = MathF.Max(steepest, climbs);
            }

            Assert.True(steepest > 0.2f, $"the steepest of {pieces} pieces climbs {steepest:0.00} of its length: no slope was asked about");
        }

        [Fact]
        public void APieceLiesWhereItWasPlanted()
        {
            //Laying a piece draws no roll and moves it neither across the beach nor round: against the same planting laid on a level sand.
            //Seen to fail with a piece moved by a tenth of its slope.
            for (int roll = 0; roll < 8; roll++)
            {
                (ModelInstance[][] laid, _) = Plant(roll, TropicalBackdrop.DrawnGround(CONFIG));
                (ModelInstance[][] level, _) = Plant(roll, (_, _) => CONFIG.Terrain.LevelY);

                for (int v = 0; v < laid.Length; v++)
                {
                    Assert.Equal(level[v].Length, laid[v].Length);
                    for (int i = 0; i < laid[v].Length; i++)
                    {
                        Matrix a = laid[v][i].World, b = level[v][i].World;
                        Assert.Equal(b.M41, a.M41);
                        Assert.Equal(b.M43, a.M43);
                        Assert.Equal(CONFIG.Terrain.LevelY, b.M42);
                        Assert.Equal(b.Right.Length(), a.Right.Length(), 4);

                        Vector2 heading = Vector2.Normalize(new Vector2(a.M11, a.M13)), planted = Vector2.Normalize(new Vector2(b.M11, b.M13));
                        Assert.True(Vector2.Dot(heading, planted) > 0.99999f, $"a piece at {a.Translation} was turned");
                    }
                }
            }
        }

        [Theory]
        [InlineData("DrawDriftwood", new[] { "_tropicalDriftMeshes" })]
        [InlineData("DrawTropicalRocks", new[] { "_tropicalRockMeshes", "_tropicalMossMeshes" })]
        public void WhatStandsInTheWaterIsDrawnBeforeTheLagoon(string draw, string[] meshes)
        {
            //A log or a rock at the waterline is partly under the surface, and the water covers only what is in the frame before it
            //(#1447, #1448). Read off the source, for no test has a device to draw it with. Seen to fail for each of the two with it
            //drawn in DrawBlended, after the water
            string code = Repository.Code(Repository.CoreSource("TropicalBackdrop.cs"));
            string Body(string method)
            {
                int start = code.IndexOf(method, StringComparison.Ordinal);
                Assert.True(start >= 0, $"no {method} in TropicalBackdrop.cs; update this test with it");
                return code[start..code.IndexOf("\n        }", start, StringComparison.Ordinal)];
            }
            int Count(string text) => code.Split(text).Length - 1;

            Assert.Contains("DrawAtTheWaterline(frame)", Body("override void Draw("));
            Assert.Contains("DrawTropicalWater(frame)", Body("override void DrawBlended("));
            Assert.Contains($"{draw}()", Body("void DrawAtTheWaterline("));

            //One declaration and one call of each, so none is drawn again after the water; the lagoon likewise
            Assert.Equal(2, Count("DrawAtTheWaterline("));
            Assert.Equal(2, Count("DrawTropicalWater("));
            Assert.Equal(2, Count($"{draw}("));

            //The meshes themselves: in that draw, and nowhere else but in the sun's map
            string casters = Body("override void DrawShadowCasters(");
            foreach (string mesh in meshes)
            {
                string part = $"DrawPalmPart({mesh}[";
                Assert.Contains(part, Body($"void {draw}("));
                Assert.Equal(1 + casters.Split(part).Length - 1, Count(part));
            }
        }

        //The driftwood alone, off a stream of its own: the beach before it draws on the same one, and needs a device
        private static (ModelInstance[][] Wood, Slab[][] Bodies) Plant(int roll, Func<float, float, float> sand)
        {
            Random rng = new(1447 + roll);
            var bodies = new Slab[TropicalBackdrop.DRIFT_VARIANTS][];
            for (int m = 0; m < bodies.Length; m++)
            {
                (float length, float radius) = TropicalBackdrop.RollDriftwood(rng, CONFIG.Dressing);
                bodies[m] = DeadwoodMesh.Body(length, radius, TropicalBackdrop.DRIFT_SEED + m);
            }

            List<ModelInstance>[] planted = TropicalBackdrop.PlantDriftwood(rng, CONFIG, bodies, sand);
            return (Array.ConvertAll(planted, pieces => pieces.ToArray()), bodies);
        }
    }
}
