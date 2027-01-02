using Microsoft.Xna.Framework;
using Prazsky.Core;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;
using static BS3D.Tests.MeadowStrokesSourceTests;

namespace BS3D.Tests
{
    /// <summary>
    /// The shadows on the savanna's grass (#1435, <c>SoftShadow.fxh</c>): a shadow that has come a long way is wide at its edge and
    /// thinner, and a slope turned from the sun shows none of it in the glow of its blades. What no test can run without a device is
    /// the program itself, so this holds the figures it is made of against the ground the player sees, the uniforms the CPU hands it,
    /// and that it stays the savanna's own. Each seen to fail on a mutation, named at the test.
    /// </summary>
    public class SavannaSoftShadowTests
    {
        private static readonly SavannaSceneConfig Savanna = new();
        private static readonly Vector3 Sun = Towards(SkyDome.SunOver(SceneKind.Savanna, SkyDome.SceneDefault(SceneKind.Savanna)));

        private readonly ITestOutputHelper _output;

        public SavannaSoftShadowTests(ITestOutputHelper output) => _output = output;

        private static Vector3 Towards((float Elevation, float Azimuth) sun) => SceneRenderer.DirectionFromElevationAzimuth(sun.Elevation, sun.Azimuth);

        private static float Dial(string name) => (float)Repository.Constant(Code("SoftShadow.fxh"), name);

        private static float Step(float from, float to, float x)
        {
            float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        //SoftShadowGrip, in C#
        private static float Grip(float facing, float gap) => MathF.Max(
            Step(Dial("SOFT_SHADOW_GRIP_FROM"), Dial("SOFT_SHADOW_GRIP_WHOLE"), facing),
            1f - Step(Dial("SOFT_SHADOW_FOOT"), Dial("SOFT_SHADOW_FOOT_GONE"), gap));

        //The sine of the sun's angle over the ground at a place: the N.L of Savanna.fx's base normal
        private static float Facing(float x, float z)
        {
            const float E = 1.5f;
            float h = TerrainMirror.SavannaPlain(x, z, Savanna);
            Vector3 normal = Vector3.Normalize(new Vector3(-(TerrainMirror.SavannaPlain(x + E, z, Savanna) - h) / E, 1f, -(TerrainMirror.SavannaPlain(x, z + E, Savanna) - h) / E));
            return Vector3.Dot(normal, Sun);
        }

        //The ground the play camera sees under the cluster: the hill towards the sun (Hill) and the plain before it
        private static IEnumerable<(Vector3 At, float Facing, bool Hill)> Seen()
        {
            Vector3 lens = new(0f, -7.3f, 30f), ahead = Vector3.Normalize(new Vector3(0f, -1.6f, 0f) - lens);
            Vector3 right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.Up)), up = Vector3.Cross(right, ahead);
            float tangent = MathF.Tan(MathHelper.ToRadians(42.857f) / 2f);
            for (float x = -0.45f; x <= 0.06f; x += 0.05f)
                for (float y = -0.75f; y <= -0.36f; y += 0.02f)
                {
                    Vector3 ray = Vector3.Normalize(ahead + right * (x * tangent * 16f / 9f) + up * (y * tangent));
                    for (float t = 45f; t < 300f; t += 0.5f)
                    {
                        Vector3 at = lens + ray * t;
                        if (at.Y > TerrainMirror.SavannaPlain(at.X, at.Z, Savanna)) continue;
                        yield return (at, Facing(at.X, at.Z), t > 205f);
                        break;
                    }
                }
        }

        /// <summary>
        /// The hill under the cluster is turned from the sun or grazed by it, so a shadow come from its crest shows little in its
        /// glow; the plain before it takes its trees' shadows whole. Fails with the grip's two sines at 0.0 and 0.04, which puts the
        /// bands back on the hill, and with them at 0.2 and 0.5, which takes the shadows off the plain.
        /// </summary>
        [Fact]
        public void TheHillUnderTheClusterCarriesNoBands()
        {
            List<(Vector3 At, float Facing, bool Hill)> seen = Seen().ToList();
            float[] hill = seen.Where(s => s.Hill).Select(s => s.Facing).ToArray(), plain = seen.Where(s => !s.Hill).Select(s => s.Facing).ToArray();
            Assert.True(hill.Length > 40 && plain.Length > 40, $"{hill.Length} places on the hill and {plain.Length} on the plain: the view has moved off one of them");

            const float FAR = 100f;
            float onHill = hill.Average(f => Grip(f, FAR)), onPlain = plain.Average(f => Grip(f, FAR));
            _output.WriteLine($"hill N.L {hill.Min():0.000} to {hill.Max():0.000}, grip {onHill:0.00}; plain {plain.Min():0.000} to {plain.Max():0.000}, grip {onPlain:0.00}");
            Assert.True(onHill <= 0.2f, $"the far shadow bites {onHill:0.00} of its strength into the hill's glow");
            Assert.True(onPlain >= 0.75f, $"and only {onPlain:0.00} into the plain's");
        }

        /// <summary>A tree on a slope turned clean away still throws a shadow at its foot. Fails with the foot's gap at 0.</summary>
        [Fact]
        public void ATreeOnATurnedSlopeKeepsTheShadowAtItsFoot()
        {
            Assert.Equal(1f, Grip(-0.2f, 2f));
            Assert.Equal(1f, Grip(-0.2f, 8f));
            Assert.Equal(0f, Grip(-0.2f, 60f));
        }

        /// <summary>
        /// The search finds the casters of the widest edge a shadow is drawn with before it has thinned all it will, and the edge is
        /// wider than a bare sun's and under a tree's trunk at the tree. Fails with the search at 1 unit and with the spread at 40.
        /// </summary>
        [Fact]
        public void TheSearchReachesAsFarAsTheEdge()
        {
            float half = 0.5f * (float)Repository.Constant(Code("Shadows.fxh"), "GLASS_SHADOW_SUN_WIDTH") * Dial("SOFT_SHADOW_SPREAD");
            Assert.True(Dial("SOFT_SHADOW_SPREAD") >= 1f);
            Assert.True(half * SavannaSceneConfig.SHADOW_THIN_GAP <= Dial("SOFT_SHADOW_SEARCH"),
                $"a shadow come {SavannaSceneConfig.SHADOW_THIN_GAP} units is {half * SavannaSceneConfig.SHADOW_THIN_GAP:0.00} wide at its edge, the search {Dial("SOFT_SHADOW_SEARCH")}");
            Assert.True(half * 5f <= 0.15f, $"five units from its caster the edge is already {half * 5f:0.00} wide");
        }

        /// <summary>
        /// The one switch is the real shadow, and its dials are what the shader thins by. Fails with the switch at the clean hill,
        /// which the owner may yet ask for: this test is then the second line to change, and the documents the third.
        /// </summary>
        [Fact]
        public void TheHillTakesTheRealShadow()
        {
            Vector2 thins = SavannaSceneConfig.ShadowThins;
            Assert.True(SavannaSceneConfig.HILL_TAKES_SHADOW);
            Assert.Equal(SavannaSceneConfig.SHADOW_THIN_MOST, thins.X * SavannaSceneConfig.SHADOW_THIN_GAP, 5);
            Assert.InRange(thins.Y, 0.3f, 0.7f);
        }

        /// <summary>
        /// The uniform's three figures are the map's own: a unit's step along each light axis moves the clip position by them. Fails
        /// with the rows of the matrix taken for its columns, and without the half of x and y.
        /// </summary>
        [Fact]
        public void AUnitIsTheMapsOwn()
        {
            SunShadowWindow window = SunShadowMap.FitWindow(4096, new Vector3(12f, 0f, -48f), Sun, 260f, -30f, 56f, wholeThrow: true);
            Vector3 per = SunShadowMap.PerUnit(window.ViewProjection);

            Assert.Equal(1f / (4096f * window.TexelWorld), per.X, per.X * 1e-4f);
            Assert.Equal(1f / window.DepthRange, per.Z, per.Z * 1e-4f);

            //Up the map: the light's own up, square to the sun and to the level
            Vector3 up = Vector3.Normalize(Vector3.Cross(Sun, Vector3.Normalize(Vector3.Cross(Vector3.Up, Sun))));
            float step = MathF.Abs(Vector3.Transform(up * 10f, window.ViewProjection).Y - Vector3.Transform(Vector3.Zero, window.ViewProjection).Y) / 20f;
            Assert.Equal(step, per.Y, per.Y * 1e-3f);
        }

        /// <summary>
        /// The soft read places a point in the map, biases it and weighs its 4 x 4 texels exactly as <c>SunShadow</c> does: the two are
        /// written apart so that no other scene's compiled program moves. Fails with either header's bias or a weight changed.
        /// </summary>
        [Fact]
        public void TheSoftReadPlacesAPointWhereTheSharpOneDoes()
        {
            string sharp = Bare("Shadows.fxh"), soft = Bare("SoftShadow.fxh");
            foreach (string line in new[]
            {
                "float3lookup=worldPosition+normal*(ShadowTexelWorld*SHADOW_NORMAL_OFFSET_TEXELS*sqrt(1.0-ndotl*ndotl));",
                "float4lp=mul(float4(lookup,1.0),ShadowViewProjection);",
                "floatbias=ShadowBias*(1.0+2.5*(1.0-ndotl));",
                "float2texelPosition=uv/ShadowTexel-0.5;float2texelBase=floor(texelPosition);float2fraction=texelPosition-texelBase;",
                "weightX=float4(1.0-fraction.x,1.0,1.0,fraction.x);",
                "weightY=float4(1.0-fraction.y,1.0,1.0,fraction.y);",
                "float4topLeft=ShadowMap.GatherRed(ShadowSampler,texelBase*ShadowTexel);",
                "float4topRight=ShadowMap.GatherRed(ShadowSampler,texelBase*ShadowTexel,int2(2,0));",
                "float4bottomLeft=ShadowMap.GatherRed(ShadowSampler,texelBase*ShadowTexel,int2(0,2));",
                "float4bottomRight=ShadowMap.GatherRed(ShadowSampler,texelBase*ShadowTexel,int2(2,2));",
                "float4(topLeft.w,topLeft.z,topRight.w,topRight.z)",
                "float4(topLeft.x,topLeft.y,topRight.x,topRight.y)",
                "float4(bottomLeft.w,bottomLeft.z,bottomRight.w,bottomRight.z)",
                "float4(bottomLeft.x,bottomLeft.y,bottomRight.x,bottomRight.y)",
                "saturate(min(edge.x,edge.y)/0.06)",
            })
            {
                Assert.Contains(line, sharp);
                Assert.Contains(line, soft);
            }
        }

        /// <summary>
        /// The savanna's ground alone reads the soft shadow, and its sheen and glow read it by the grip. Fails with the header included
        /// from Acacia.fx, and with the glow back on <c>sunlight</c>.
        /// </summary>
        [Fact]
        public void TheGrassAloneReadsItAndItsGlowByTheGrip()
        {
            string shaders = Path.GetDirectoryName(Repository.Find("BS3DLibs", "Prazsky.Shaders", "Content", "Shaders", "Savanna.fx"));
            string[] readers = Directory.GetFiles(shaders, "*.fx*").Where(path => Path.GetFileName(path) != "SoftShadow.fxh" && Repository.Code(path).Contains("SoftShadow.fxh"))
                .Select(Path.GetFileName).ToArray();
            Assert.Equal(new[] { "Savanna.fx" }, readers);

            string field = Regex.Replace(Repository.Body(Code("Savanna.fx"), "float4 SavannaField("), @"\s+", string.Empty);
            Assert.Contains("bladelight*=lerp(1.0,shadow.x,SoftShadowGrip(baseNormal,SunDirection,shadow.y));", field);
            Assert.Contains("SunColor*(0.35*bladelight)", field);
            Assert.Contains("backlit*bladelight*", field);
            Assert.Contains("SunColor*ndotl*sunlight", field);
        }

        private static string Bare(string header) => Regex.Replace(Code(header), @"\s+", string.Empty);
    }
}
