using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The number a tower's windows and lamps are rolled from is floored where the instance's anchor is still exact, in the
    /// vertex shader, and only rounded per pixel (#1436). Floored per pixel it was read off an interpolated copy of the
    /// anchor, which not every card hands back exact: on a GTX 1650 SUPER a tower whose number lay near a whole one was
    /// drawn in stripes of two towers' windows, and the stripes changed with every move of the lens.
    /// </summary>
    public class CityTowerNumberTests
    {
        private static string City() => Squeezed(Repository.Shader("InstancedModel", "City.fxh"));

        private static string Squeezed(string code) => Regex.Replace(code, @"\s+", " ");

        [Fact]
        public void TheVertexShaderFloorsTheTowersNumber()
        {
            Assert.Contains("output.Style = float4(instance.Custom.xy, floor(instance.Custom.zw * 0.37));", City());
        }

        [Fact]
        public void APixelShaderOnlyRoundsIt()
        {
            string code = City();
            MatchCollection numbers = Regex.Matches(code, @"float2 buildingId = ([^;]+);");

            //The near program's shading and the far program's
            Assert.Equal(2, numbers.Count);
            Assert.All(numbers, number => Assert.Equal("floor(input.Style.zw + 0.5)", number.Groups[1].Value));

            //And nothing else reads the pair after the interpolator
            Assert.Equal(2, Regex.Matches(code, @"input\.Style\.zw").Count);
        }

        [Fact]
        public void TheReflectionMapAndThePotatoPathTakeTheSameNumber()
        {
            //A tower mirrored in a window wears its own lamps, and Potato's towers roll off the same number
            Assert.Contains("MathF.Floor(style.Z * 0.37f)", Repository.Code(Repository.CoreSource("CityReflectionMap.cs")));
            Assert.Contains("MathF.Floor(style.W * 0.37f)", Repository.Code(Repository.CoreSource("CityReflectionMap.cs")));
            Assert.Contains("floor(instance.Custom.zw * 0.37)",
                Squeezed(Repository.WithoutComments(Repository.Text("GamePi", "Shaders", "PotatoModel.fx"))));
        }
    }
}
