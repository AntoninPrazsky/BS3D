using BS3D.Screens;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The menu flight's choice of excursion (#1324): each kind a third, never one kind twice running, the glass never more than
    /// <see cref="ExcursionBag.MAX_GLASS_GAP"/> excursions away and first on a fresh front end, and from that the longest a menu
    /// left running goes without a pass over the glass. Seen to fail on the independent draw it replaced (one in four over the
    /// glass, one in three to the gun): over 30 000 draws of each seed the gap ran to 25, 27 and 32 excursions, a kind flew
    /// twice running, and the first excursion was the gun.
    /// </summary>
    public class ExcursionBagTests
    {
        private const int DRAWS = 30000;

        [Theory]
        [InlineData(1)]
        [InlineData(7)]
        [InlineData(1324)]
        public void EachKindIsAThirdAndTheGlassIsNeverFarAway(int seed)
        {
            Random random = new(seed);
            ExcursionBag bag = new();

            int[] counts = new int[3];
            int gap = 0, longestGap = 0;
            Excursion? last = null;
            List<string> failures = new();

            for (int i = 0; i < DRAWS; i++)
            {
                Excursion kind = bag.Draw(random);
                counts[(int)kind]++;

                if (i == 0 && kind != Excursion.Glass) failures.Add($"the first excursion is {kind}");
                if (last == kind) failures.Add($"draw {i}: {kind} twice running");
                last = kind;

                if (kind == Excursion.Glass) gap = 0;
                else longestGap = Math.Max(longestGap, ++gap);
            }

            Assert.True(failures.Count == 0, $"{failures.Count} failures; first: {(failures.Count > 0 ? failures[0] : "")}");
            Assert.True(longestGap <= ExcursionBag.MAX_GLASS_GAP, $"{longestGap} excursions between two passes over the glass");

            foreach (Excursion kind in Enum.GetValues<Excursion>())
                Assert.True(Math.Abs(counts[(int)kind] / (double)DRAWS - 1.0 / ExcursionBag.ROUND) < 0.002,
                    $"{kind}: {counts[(int)kind] / (double)DRAWS:P2} of the excursions");
        }

        [Fact]
        public void AFreshFrontEndFliesTheGlassFirstWhereverTheRoundStood()
        {
            Random random = new(5);
            ExcursionBag bag = new();

            for (int opened = 0; opened < 300; opened++)
            {
                int before = random.Next(5);
                for (int i = 0; i < before; i++) bag.Draw(random);

                bag.LeadWithGlass();
                Assert.Equal(Excursion.Glass, bag.Draw(random));
            }
        }

        /// <summary>
        /// The longest a menu left running goes from the end of one pass over the glass to the arrival over the glass of the
        /// next, off the legs' longest rolls in <c>BackdropScreen</c>: <see cref="ExcursionBag.MAX_GLASS_GAP"/> other excursions
        /// (never one kind twice running, so the cluster's longest and the gun's), a wide leg before each and before the glass's
        /// own, and the glass's longest approach. The figure <c>docs/game-shell/menu-camera.md</c> quotes.
        /// </summary>
        [Fact]
        public void TheLongestWaitForTheGlassIsAboutTwoMinutes()
        {
            const float wide = 12f + 8f;
            const float cluster = (3.5f + 1.5f) + (16f + 8f) + (7f + 3f);
            const float gun = (5f + 2f) + (10f + 6f) + (6f + 3f);
            const float glassApproach = 5f + 2f;

            float others = 0f;
            for (int i = 0; i < ExcursionBag.MAX_GLASS_GAP; i++) others += i % 2 == 0 ? cluster : gun;

            float longest = others + (ExcursionBag.MAX_GLASS_GAP + 1) * wide + glassApproach;
            Assert.True(longest <= 140f, $"{longest:F0} s without a pass over the glass");
            Assert.True(longest >= 130f, $"{longest:F0} s: the figure the doc quotes (138 s) is stale");
        }

        [Fact]
        public void TheLegsTheWaitIsSolvedFromAreBackdropScreensOwn()
        {
            string source = File.ReadAllText(Path.Combine(Repository.Find("Game/Screens"), "BackdropScreen.cs"));

            foreach (string expected in new[]
            {
                "private const float WIDE_SECONDS = 12f, WIDE_JITTER_SECONDS = 8f;",
                "private const float APPROACH_SECONDS = 3.5f, APPROACH_JITTER_SECONDS = 1.5f;",
                "private const float CLOSE_SECONDS = 16f, CLOSE_JITTER_SECONDS = 8f;",
                "private const float RETREAT_SECONDS = 7f, RETREAT_JITTER_SECONDS = 3f;",
                "private const float GUN_APPROACH_SECONDS = 5f, GUN_APPROACH_JITTER_SECONDS = 2f;",
                "private const float GUN_CLOSE_SECONDS = 10f, GUN_CLOSE_JITTER_SECONDS = 6f;",
                "private const float GUN_RETREAT_SECONDS = 6f, GUN_RETREAT_JITTER_SECONDS = 3f;",
                "private const float GLASS_APPROACH_SECONDS = 5f, GLASS_APPROACH_JITTER_SECONDS = 2f;",
                "Excursion kind = _excursions.Draw(RANDOM);",
                "_excursions.LeadWithGlass();",
            })
                Assert.True(source.Contains(expected, StringComparison.Ordinal), "BackdropScreen.cs no longer says: " + expected);
        }
    }
}
