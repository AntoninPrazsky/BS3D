using Microsoft.Xna.Framework;
using Prazsky.BS3D.Levels;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// The meadow's pond is seen in the default view behind the gun (#1405, the owner: the pond, its trees and the brook closer
    /// to the island, "but only so close that more of it is seen, and not hidden behind the island again in the default game
    /// view behind the cannon"): on every Meadow level of the campaign, at 16:9 and wider, from each pose the overview holds
    /// (<see cref="PlayViewOpenings"/>), sight lines to the pond's water clear the island's far rim and the ground before it.
    /// At 112 out and -15.2 the water lay under the rim on the pose a level opens on and outside a 16:9 frame on both.
    /// The reeds on that bank (#1405) are no terrain: <see cref="MeadowNearReedsTests"/> holds what they may hide.
    /// </summary>
    public class MeadowPondViewTests
    {
        private static readonly MeadowSceneConfig Config = new();
        private static readonly float[] ASPECTS = { 16f / 9f, 2.4f };

        //The least share of the pond's water a pose sees. On the one a level opens on (held 4 seconds, OverviewFocus) the lens is
        //1.1 over the island's top and looks along the water at a degree, over the pond's near bank: a third of it, a thin
        //bright line (0.33 to 0.35 over the levels and both shapes). On the focused pose, 3 higher, the view the player plays
        //in, all but the strip under the near bank (0.87 to 0.88)
        private const float OPENING_SHARE = 0.3f, FOCUSED_SHARE = 0.8f;

        private readonly ITestOutputHelper _output;

        public MeadowPondViewTests(ITestOutputHelper output) => _output = output;

        private static List<string> MeadowLevels() =>
            LevelSet.Load(Path.Combine(Shipped.LevelsDirectory, LevelSet.DefaultFileName)).Levels
                .Select(entry => Path.Combine(Shipped.LevelsDirectory, entry.File))
                .Where(file => Level.Load(file).Scene == SceneKind.Meadow).ToList();

        [Fact]
        public void ThePondsWaterIsSeenOverTheIslandsRimFromBehindTheGun()
        {
            List<Vector3> water = Water();
            Assert.True(water.Count > 300, $"only {water.Count} points of the pond's water");
            List<string> levels = MeadowLevels();
            Assert.True(levels.Count >= 10, $"only {levels.Count} Meadow levels");

            foreach (string file in levels)
                foreach (float aspect in ASPECTS)
                    foreach ((string pose, Vector3 lens, Vector3 target, float fov) in PlayViewOpenings.Open(file, aspect).Poses)
                    {
                        Matrix viewProjection = Matrix.CreateLookAt(lens, target, Vector3.Up) * Matrix.CreatePerspectiveFieldOfView(fov, aspect, 0.1f, 2000f);
                        int seen = 0;
                        foreach (Vector3 point in water)
                            if (PlayViewOpenings.InFrame(PlayViewOpenings.Project(point, viewProjection, out bool ahead), ahead) && Clear(lens, point)) seen++;

                        float share = seen / (float)water.Count;
                        string where = FormattableString.Invariant($"{Path.GetFileNameWithoutExtension(file)}, {aspect:0.00}:1, {pose}");
                        _output.WriteLine(FormattableString.Invariant($"{where}: {share:0.00}"));
                        Assert.True(share >= (pose == "opening" ? OPENING_SHARE : FOCUSED_SHARE),
                            FormattableString.Invariant($"{where}: {share:0.00} of the pond's water in sight"));
                    }
        }

        //The pond's water so far apart (a unit, or half for the reeds' thin blades), a hand inside its shore
        internal static List<Vector3> Water(float apart = 1f)
        {
            var points = new List<Vector3>();
            (float px, float pz) = MeadowPath.PondCentre(Config);
            float level = MeadowCarve.PondWaterLevel(Config);
            for (float x = -20f; x <= 20f; x += apart)
                for (float z = -20f; z <= 20f; z += apart)
                    if (MeadowPath.PondShore(px + x, pz + z, Config) < -0.5f) points.Add(new Vector3(px + x, level, pz + z));
            return points;
        }

        //Whether the line from the lens to a point of the water passes over the island's top and over the ground
        internal static bool Clear(Vector3 lens, Vector3 point)
        {
            float length = Vector3.Distance(lens, point);
            for (float s = 1f; s < length - 0.5f; s += 0.5f)
            {
                Vector3 at = Vector3.Lerp(lens, point, s / length);
                if (at.X * at.X + at.Z * at.Z < ArenaIsland.RADIUS * ArenaIsland.RADIUS)
                {
                    if (at.Y < ArenaIsland.TOP_Y) return false;
                }
                else if (at.Y < TerrainMirror.Meadow(at.X, at.Z, Config)) return false;
            }

            return true;
        }
    }
}
