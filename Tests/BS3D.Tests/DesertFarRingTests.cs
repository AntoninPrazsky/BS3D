using Prazsky.Core.Render;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The far dunes' own program (#1424, <c>DesertReduced</c> in <c>Desert.fx</c>) draws the air and nothing else, and that is
    /// the full program's picture only because the haze has taken the sand whole before the far ring begins. A haze distance
    /// let out past the camera grid's edge, or something drawn over the haze in the full program, would leave a seam round the
    /// lens where the two programs meet, on every tier.
    /// </summary>
    public class DesertFarRingTests
    {
        [Fact]
        public void TheHazeIsWholeBeforeTheFarRingBegins()
        {
            float haze = new DesertSceneConfig().HorizonHazeDistance;

            //The square the ring is clipped to stands round the lens snapped to a cell of the camera grid
            float ringBegins = DesertBackdrop.DESERT_EXTENT * 0.5f - FarField.FAR_RING_OVERLAP
                - DesertBackdrop.DESERT_EXTENT / (DesertBackdrop.DESERT_GRID_N - 1);

            Assert.True(haze < ringBegins, $"the desert's haze is whole {haze} from the lens and its far ring begins {ringBegins:F0} from it");
        }

        [Fact]
        public void TheFarDunesProgramIsWhatTheHazeLeavesOfTheFullOne()
        {
            string code = Regex.Replace(Repository.Shader("Desert.fx"), @"\s+", " ");

            //The full program ends in the haze, whole from HorizonHazeDistance out, and the last fade
            Assert.Contains("float haze = saturate(dist / HorizonHazeDistance); return haze * haze;",
                Regex.Replace(Repository.Shader("DesertAir.fxh"), @"\s+", " "));
            Assert.Contains("float3 murk = DesertMurk();", code);
            Assert.Contains("color = lerp(color, murk, DesertHaze(dist)); return float4(FarFadeToSky(color, worldPosition), 1.0); }", code);

            //And the ring's makes the same cuts and is that murk and that fade, over the same vertices
            Assert.Contains("float4 DesertReducedPS(DesertVertexOutput input) : COLOR { DesertCuts(input.WorldPosition.xz); "
                + "return float4(FarFadeToSky(DesertMurk(), input.WorldPosition), 1.0); }", code);
            Assert.Matches(@"technique DesertReduced \{ pass P0 \{ VertexShader = compile VS_SHADERMODEL DesertVS\(\); "
                + @"PixelShader = compile PS_SHADERMODEL DesertReducedPS\(\); \} \}", code);
        }
    }
}
