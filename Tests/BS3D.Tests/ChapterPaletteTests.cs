using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// The colours a chapter draws as one (#1349): <b>no level hangs a pair of colours that its scene and its ball style
    /// merge</b>, where <see cref="BubblePaletteTests"/> holds the one style that merges a pair in every scene.
    /// <para>
    /// Measured on the colour rig in each v1.0 chapter's own scene, dome and style ("The seven chapters" in
    /// <c>docs/rendering/ball-palette.md</c>): CIEDE2000 at half weight on lightness, because a cluster's shading and
    /// distance compress lightness while hue survives (#395). The scale is calibrated on what the owner has seen in
    /// play. He could not tell Reel's black and silver apart on the metal in the neon city (2026-12-14), and they
    /// measure 6.9, the tightest of the 78 pairs there. He tells the aurora's black from its brown and from its silver
    /// on the marble (2026-12-17), both at 7.4. A pair at Reel's figure or under it is merged; one at 7.4 or over reads
    /// apart, and one between the two is a question for him.
    /// </para>
    /// </summary>
    public class ChapterPaletteTests
    {
        /// <summary>The pairs each chapter merges, each with what says so.</summary>
        internal static readonly (SceneKind Scene, BallStyle Style, BallType A, BallType B)[] Merged =
        {
            //black, silver: the owner on Reel, 2026-12-14 ("too alike, they can be mistaken"); 6.9
            (SceneKind.NeonCity, BallStyle.Metal, BallType.Type8, BallType.Type11),
            //black, silver: 6.0 over both rows of the rig (#1382's roll, #1384's sparkle), tighter than Reel's
            (SceneKind.Cavern, BallStyle.Gem, BallType.Type8, BallType.Type11),
            //red, orange: 7.0 over both rows (#1384's sparkle), 6.7 on the cavern's own rig: at the line, and kept refused
            (SceneKind.Cavern, BallStyle.Gem, BallType.Type1, BallType.Type9),
        };

        /// <summary>
        /// Levels that hang a merged pair and are being redrawn (#1278): none since Kernel took Mango's place (2026-12-17),
        /// as Cask took Spring's. Each must still be shipped and still hang the pair, so its entry goes when the level
        /// leaves the set; one the owner keeps is recoloured instead.
        /// </summary>
        internal static readonly string[] BeingRedrawn = { };

        [Theory]
        [MemberData(nameof(Shipped.LevelFileNames), MemberType = typeof(Shipped))]
        public void ALevelHangsNoPairItsChapterMerges(string file)
        {
            Level level = Level.Load(Shipped.Level(file));
            List<string> merged = MergedPairs(level.Scene, level.Balls, Colours(level));

            if (BeingRedrawn.Contains(file))
                Assert.NotEmpty(merged);
            else
                Assert.Empty(merged);
        }

        [Fact]
        public void EveryLevelBeingRedrawnIsStillShipped()
        {
            //A level that has left the set no longer needs its entry, and an entry left behind would excuse a level
            //of the same name later
            foreach (string file in BeingRedrawn)
                Shipped.Level(file);
        }

        [Fact]
        public void EveryMergedPairIsAskedOfAChapter()
        {
            //A row whose chapter has changed its scene or its style would ask nothing of any level
            foreach ((SceneKind scene, BallStyle style, BallType a, BallType b) in Merged)
            {
                int levels = Shipped.LevelFiles().Select(Level.Load).Count(l => l.Scene == scene && l.Balls == style);
                Assert.True(levels >= 10, $"{scene}/{style} ({a}/{b}) is hung by {levels} levels, fewer than a chapter");
            }
        }

        /// <summary>The check fires: Reel's colours before 2026-12-14, its ground white and silver.</summary>
        [Fact]
        public void TheCheckFindsReelsOldGround()
        {
            HashSet<BallType> old = new()
            {
                BallType.Type1, BallType.Type4, BallType.Type5, BallType.Type8, BallType.Type11, BallType.Type12,
            };

            Assert.Equal(new[] { "Type8/Type11" }, MergedPairs(SceneKind.NeonCity, BallStyle.Metal, old));
        }

        /// <summary>
        /// The check fires on the Cavern's gem: Mango's colours as it shipped before Kernel took its place (2026-12-17),
        /// its peel red, its flesh orange, and both of the cavern's pairs hung together.
        /// </summary>
        [Fact]
        public void TheCheckFindsTheCavernsPairs()
        {
            HashSet<BallType> mango = new() { BallType.Type1, BallType.Type7, BallType.Type9, BallType.Type10, BallType.Type13 };
            Assert.Equal(new[] { "Type1/Type9" }, MergedPairs(SceneKind.Cavern, BallStyle.Gem, mango));

            HashSet<BallType> blackAndSilver = new() { BallType.Type2, BallType.Type8, BallType.Type11 };
            Assert.Equal(new[] { "Type8/Type11" }, MergedPairs(SceneKind.Cavern, BallStyle.Gem, blackAndSilver));
        }

        private static HashSet<BallType> Colours(Level level)
        {
            HashSet<BallType> colours = new();
            foreach (StaticBall ball in new BallsMap(level.Map).GetStaticBallsArray())
                if (ball != null) colours.Add(ball.Type);

            return colours;
        }

        private static List<string> MergedPairs(SceneKind? scene, BallStyle? style, HashSet<BallType> colours) =>
            Merged.Where(p => p.Scene == scene && p.Style == style && colours.Contains(p.A) && colours.Contains(p.B))
                .Select(p => $"{p.A}/{p.B}")
                .ToList();
    }
}
