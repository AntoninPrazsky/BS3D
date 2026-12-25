using BS3D;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The meadow's insects by tier (#1421, <see cref="MeadowInsects"/>, <see cref="MeadowInsectMesh"/> and
    /// <c>Meadow/InsectDetail.fxh</c>), with no device: which tier draws which model, that the detailed ones hand over to the simple
    /// ones inside the simple ones' reach, that no insect is lost by the cells the CPU leaves out, and that the two bodies are shut,
    /// stand where the flights hold them and stay as light as they were measured. How they look is the captures' and the owner's.
    /// </summary>
    public class MeadowInsectsTests
    {
        private static readonly string Detail = Repository.WithoutComments(Repository.ShaderText("Meadow", "InsectDetail.fxh"));
        private static readonly string Bees = Repository.WithoutComments(Repository.ShaderText("Meadow", "Bees.fxh"));
        private static readonly string Butterflies = Repository.WithoutComments(Repository.ShaderText("Meadow", "Butterflies.fxh"));

        private static readonly Dictionary<string, MeadowInsectMesh.Geometry> Meshes = new()
        {
            ["bee"] = MeadowInsectMesh.BeeBody(),
            ["bee's wings"] = MeadowInsectMesh.BeeWings(),
            ["butterfly"] = MeadowInsectMesh.ButterflyBody(),
            ["butterfly's wings"] = MeadowInsectMesh.ButterflyWings(),
        };

        /// <summary>
        /// The owner's decision on #1406: the simple models on Medium, the detailed ones on High and Ultra; none on Low, and none on
        /// a phone, whose effect has no programs for them. Asked of the presets themselves. Seen to fail with the finer meshes left
        /// out of the question (Medium drew the detailed ones) and with the programs left out of it (a phone drew them).
        /// </summary>
        [Fact]
        public void EachTierDrawsItsOwnInsects()
        {
            MeadowInsectModel Of(QualityLevel tier, bool hasPrograms) => MeadowInsects.ModelFor(
                QualityLevels.DropsSceneDetail(tier) ? 0f : 1f, QualityPreset.Presets[(int)tier].FineMeshes, hasPrograms);

            Assert.Equal(MeadowInsectModel.None, Of(QualityLevel.Low, true));
            Assert.Equal(MeadowInsectModel.Simple, Of(QualityLevel.Medium, true));
            Assert.Equal(MeadowInsectModel.Detailed, Of(QualityLevel.High, true));
            Assert.Equal(MeadowInsectModel.Detailed, Of(QualityLevel.Ultra, true));
            foreach (QualityLevel tier in new[] { QualityLevel.Low, QualityLevel.Medium, QualityLevel.High, QualityLevel.Ultra })
                Assert.Equal(MeadowInsectModel.None, Of(tier, false));

            //The intro looks at them from beside only where they are the detailed ones, and the backdrop asks this function
            string backdrop = Repository.Code(Repository.CoreSource("MeadowBackdrop.cs"));
            Assert.Contains("private MeadowInsectModel InsectModel => MeadowInsects.ModelFor(_sceneDetail, Services.FineMeshes, _insects != null);", backdrop);
            Assert.Contains("if (MeadowInsects.Has(_meadowEffect)) _insects = new MeadowInsects(", backdrop);
            Assert.Contains("_insectDetailParam?.SetValue(MeadowInsects.Reach(model));", backdrop);
            Assert.Contains("_insects?.Dispose();", backdrop);
        }

        /// <summary>
        /// Only the detailed tier hands anything over, and it hands over inside the simple models' reach, so there is no distance at
        /// which neither is drawn; and of a pixel in the hand-over exactly one of the two draws it, asking the same threshold from
        /// either side. Seen to fail with a hand-over ending past the bees' reach and with the simple bee's side turned round.
        /// </summary>
        [Fact]
        public void TheTwoModelsHandOverToEachOther()
        {
            Assert.Equal(Vector4.Zero, MeadowInsects.Reach(MeadowInsectModel.Simple));
            Assert.Equal(Vector4.Zero, MeadowInsects.Reach(MeadowInsectModel.None));
            Vector4 reach = MeadowInsects.Reach(MeadowInsectModel.Detailed);
            Assert.True(0f < reach.X && reach.X < reach.Y && reach.Y <= 0.8f * MeadowBees.BEE_FAR, $"the bees' hand-over runs {reach.X} to {reach.Y}");
            Assert.True(0f < reach.Z && reach.Z < reach.W && reach.W <= 0.8f * MeadowButterflies.BUTTERFLY_FAR, $"the butterflies' hand-over runs {reach.Z} to {reach.W}");

            foreach (string simple in new[] { Bees, Butterflies })
                Assert.Contains("clip(InsectDither(input.Position.xy) - input.Light.y);", simple);
            Assert.Equal(3, Detail.Split("clip(input.Light.y - InsectDither(input.Position.xy) - 1e-4);").Length - 1);
            Assert.Contains("output.near = InsectNear(range, InsectDetail.xy);", Bees);
            Assert.Contains("output.near = InsectNear(range, InsectDetail.zw);", Butterflies);
        }

        /// <summary>
        /// The cells the CPU leaves out keep none: every flower the field stands, whose roll keeps a bee, is handed over, and every one
        /// of the group's while a close shot gathers it; and a butterfly's cell is asked the shader's first roll. And it does leave
        /// most of them out, which is what it is for. Seen to fail with the flower's roll read from another bit and with the gathered
        /// flowers still asked the bees' share.
        /// </summary>
        [Fact]
        public void NoInsectIsLostByTheCellsLeftOut()
        {
            FlowersConfig flowers = new MeadowSceneConfig().Flowers;
            int kept = 0, asked = 0, bees = 0;
            for (int x = -60; x < 60; x++)
                for (int z = -60; z < 60; z++)
                {
                    asked++;
                    bool keeps = MeadowInsects.KeepsBee(new Vector2(x, z), flowers, gathers: false);
                    if (keeps) kept++;
                    if (MeadowPosyTests.Flower(x, z) is null) continue;
                    Assert.True(MeadowInsects.KeepsBee(new Vector2(x, z), flowers, gathers: true), $"the flower of ({x}, {z}) is left out of a gathering");
                    if (MeadowPosyTests.HashBits(MeadowPosyTests.HashSalt(MeadowPosyTests.HashCell(x, z), 1341u), 0, 10) > MeadowInsects.BEE_SHARE) continue;
                    bees++;
                    Assert.True(keeps, $"the bee of ({x}, {z}) is left out");
                }
            Assert.True(bees > 100, $"only {bees} bees asked after");
            Assert.True(kept < 0.35 * asked, $"{kept} of {asked} cells handed over");

            for (int x = -40; x < 40; x++)
                for (int z = -40; z < 40; z++)
                    Assert.Equal(MeadowPosyTests.HashBits(MeadowPosyTests.HashSalt(MeadowPosyTests.HashCell(x, z), 1340u), 0, 10) <= 2f * MeadowInsects.BUTTERFLY_SHARE,
                        MeadowInsects.KeepsButterfly(new Vector2(x, z)));
        }

        /// <summary>
        /// Where none of the cells is within the models' reach nothing is drawn, asked of each cell's middle: no home in a cell lies
        /// farther from it than the slack allowed for, on the meadow's own ground, so no insect near the lens is skipped with the
        /// rest. Seen to fail with the slack halved.
        /// </summary>
        [Fact]
        public void ACellsMiddleStandsForEveryHomeInIt()
        {
            var meadow = new MeadowSceneConfig();
            foreach (float cell in new[] { meadow.Flowers.Spacing, MeadowButterflies.BUTTERFLY_CELL })
            {
                Vector3 At(float x, float z) => new(x * cell, TerrainMirror.MeadowGround(x * cell, z * cell, meadow), z * cell);
                float farthest = 0f;
                int reach = (int)(240f / cell);
                for (int x = -reach; x < reach; x++)
                    for (int z = -reach; z < reach; z++)
                        for (int corner = 0; corner < 4; corner++)
                            farthest = MathF.Max(farthest, Vector3.Distance(At(x + 0.5f, z + 0.5f), At(x + corner % 2, z + corner / 2)));
                Assert.True(farthest <= MeadowInsects.Slack(cell), $"a home may lie {farthest} from the middle of its {cell}-unit cell, over {MeadowInsects.Slack(cell)}");
            }
        }

        /// <summary>
        /// What they weigh, as measured: a bee and its wings, a butterfly and its wings, in triangles; and that a 16-bit index reaches
        /// every vertex. Seen to fail with a shell more on the bee's fur.
        /// </summary>
        [Fact]
        public void TheyAreAsLightAsTheyWereMeasured()
        {
            Assert.Equal(BEE_TRIANGLES, Meshes["bee"].Triangles);
            Assert.Equal(BEE_WING_TRIANGLES, Meshes["bee's wings"].Triangles);
            Assert.Equal(BUTTERFLY_TRIANGLES, Meshes["butterfly"].Triangles);
            Assert.Equal(BUTTERFLY_WING_TRIANGLES, Meshes["butterfly's wings"].Triangles);
            foreach ((string name, MeadowInsectMesh.Geometry mesh) in Meshes)
            {
                Assert.True(mesh.Vertices.Count <= short.MaxValue, $"the {name} has {mesh.Vertices.Count} vertices");
                Assert.All(mesh.Indices, index => Assert.InRange(index, 0, mesh.Vertices.Count - 1));
            }
        }

        private const int BEE_TRIANGLES = 4144, BEE_WING_TRIANGLES = 450, BUTTERFLY_TRIANGLES = 944, BUTTERFLY_WING_TRIANGLES = 704;

        /// <summary>
        /// The bodies are shut and every triangle winds clockwise seen from where its normals point, so culling the back faces hides
        /// none of them; the wings are sheets, open round their outline. Seen to fail with a ring of the abdomen left out and with one
        /// triangle in the mesh turned over.
        /// </summary>
        [Fact]
        public void TheBodiesAreShutAndWoundOutwards()
        {
            foreach (string body in new[] { "bee", "butterfly" })
                Assert.Empty(MeshOpenness.OpenEdges(Meshes[body].Vertices, Meshes[body].Indices));
            foreach (string wings in new[] { "bee's wings", "butterfly's wings" })
                Assert.NotEmpty(MeshOpenness.OpenEdges(Meshes[wings].Vertices, Meshes[wings].Indices));

            foreach ((string name, MeadowInsectMesh.Geometry mesh) in Meshes)
                for (int i = 0; i < mesh.Indices.Count; i += 3)
                {
                    VertexPositionNormalTexture a = mesh.Vertices[mesh.Indices[i]], b = mesh.Vertices[mesh.Indices[i + 1]], c = mesh.Vertices[mesh.Indices[i + 2]];
                    Vector3 face = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                    Assert.True(face.Length() > 1e-9f, $"triangle {i / 3} of the {name} has no area");
                    Assert.True(Vector3.Dot(face, a.Normal + b.Normal + c.Normal) < 0f, $"triangle {i / 3} of the {name} is wound inside out");
                }
        }

        /// <summary>
        /// They are the simple models' size in the same flights: a bee two units long (its unit is half its length), its feet on the
        /// flower its middle is held BEE_GIRTH over and nothing of it lower, its middle over its feet; a butterfly's wings reach one unit,
        /// the body between them no longer than they are; and every part is one the shader knows, a pair of each. Seen to fail with
        /// the feet a tenth lower and with a butterfly's wing drawn half as long again.
        /// </summary>
        [Fact]
        public void TheyAreTheSizeTheirFlightsHold()
        {
            Assert.Equal(-Repository.Constant(Bees, "BEE_GIRTH"), MeadowInsectMesh.BEE_FEET, 1e-6);
            (Vector3 min, Vector3 max) = Bounds(Meshes["bee"]);
            Assert.InRange(min.Y, MeadowInsectMesh.BEE_FEET - 0.01f, MeadowInsectMesh.BEE_FEET + 0.03f);
            Assert.InRange(min.X, -1.2f, -1f);
            Assert.InRange(max.X, 1f, 1.4f);      //the antennae past its head
            Assert.InRange(max.Z, 0.6f, 0.9f);    //the feet

            (min, max) = Bounds(Meshes["butterfly's wings"]);
            Assert.InRange(max.Z, 0.95f, 1.05f);
            Assert.Equal(-max.Z, min.Z, 1e-5);
            Assert.InRange(max.X - min.X, 1f, 1.3f);
            (min, max) = Bounds(Meshes["butterfly"]);
            Assert.InRange(max.X - min.X, 0.8f, 1.1f);

            //The legs' parts are LEG and the five after it, and the parts are the shader's
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, Meshes["bee"].Vertices.Select(v => (int)v.TextureCoordinate.X).Distinct().OrderBy(p => p));
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, Meshes["butterfly"].Vertices.Select(v => (int)v.TextureCoordinate.X).Distinct().OrderBy(p => p));
            foreach ((string name, int part) in new[] { ("ABDOMEN", MeadowInsectMesh.ABDOMEN), ("THORAX", MeadowInsectMesh.THORAX), ("HEAD", MeadowInsectMesh.HEAD),
                ("EYE", MeadowInsectMesh.EYE), ("ANTENNA", MeadowInsectMesh.ANTENNA), ("LEG", MeadowInsectMesh.LEG) })
                Assert.Equal(part, Repository.Constant(Detail, "INSECT_" + name));
            Vector3 root = MeadowInsectMesh.BEE_WING_ROOT;
            Assert.Contains(FormattableString.Invariant($"BEE_WING_ROOT = float3({root.X:0.00}, {root.Y:0.00}, {root.Z:0.00});"), Detail);
        }

        private static (Vector3 Min, Vector3 Max) Bounds(MeadowInsectMesh.Geometry mesh) =>
            (mesh.Vertices.Select(v => v.Position).Aggregate(Vector3.Min), mesh.Vertices.Select(v => v.Position).Aggregate(Vector3.Max));
    }
}
