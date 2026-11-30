using BS3D;
using BS3D.Screens;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>The benchmark's recommendation (#988): one step, read from the numbers.</summary>
    public class BenchmarkVerdictTests
    {
        private const float BUDGET = 1000f / 75f;

        private static FrameStats.Summary Scene(float p99, float overShare) =>
            new(1000, p99 * 0.8f, p99 * 0.8f, p99 * 0.9f, p99, 1000f / p99, p99 * 1.2f, overShare, BUDGET);

        [Fact]
        public void ATierThatDropsFramesInAnySceneStepsDown()
        {
            var results = new[] { Scene(6f, 0f), Scene(15f, 0.2f), Scene(7f, 0f) };
            Assert.Equal(QualityLevel.Medium, BenchmarkVerdict.Recommend(QualityLevel.High, results, 3, out int by));
            Assert.Equal(1, by);
        }

        [Fact]
        public void LowDroppingFramesRecommendsPotato()
        {
            //#1275: under Low is Potato, never Low again (a 2700U at Low dropped 82-99.9 % and was told "Low")
            var results = new[] { Scene(30f, 0.998f), Scene(24f, 0.999f), Scene(34f, 0.818f) };
            Assert.Equal(QualityLevel.Potato, BenchmarkVerdict.Recommend(QualityLevel.Low, results, 3, out int by));
            Assert.Equal(1, by);
            //And it ranks below Low, though the enum appends it after Ultra
            Assert.True(QualityLevel.Potato.Rank() < QualityLevel.Low.Rank());
            Assert.True(QualityLevel.Ultra.Rank() > QualityLevel.High.Rank());
        }

        [Fact]
        public void RoomEverywhereStepsUpOnce()
        {
            var results = new[] { Scene(3f, 0f), Scene(5f, 0f), Scene(7.5f, 0f) };
            Assert.Equal(QualityLevel.Ultra, BenchmarkVerdict.Recommend(QualityLevel.High, results, 3, out _));
            //Ultra has nowhere higher
            Assert.Equal(QualityLevel.Ultra, BenchmarkVerdict.Recommend(QualityLevel.Ultra, results, 3, out _));
        }

        [Fact]
        public void HoldingTheRefreshWithoutRoomKeepsTheTier()
        {
            //One scene's 99th percentile past 0.6 of the budget: no room for the tier above, and no dropped frames
            var results = new[] { Scene(3f, 0f), Scene(11f, 0.01f) };
            Assert.Equal(QualityLevel.High, BenchmarkVerdict.Recommend(QualityLevel.High, results, 2, out int by));
            Assert.Equal(-1, by);
            Assert.Equal(QualityLevel.Potato, BenchmarkVerdict.Recommend(QualityLevel.Potato, results, 2, out _));
            Assert.Equal(QualityLevel.High, BenchmarkVerdict.Recommend(QualityLevel.High, results, 0, out _));
        }
    }
}
