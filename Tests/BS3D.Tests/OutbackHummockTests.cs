using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace BS3D.Tests
{
    /// <summary>
    /// What lies along the outback's plain lies on it (#1225, the owner: "the clumps of sharp green grass clip through the ground a
    /// lot"): every needle of every spinifex hummock and every log, over the plains of the first <see cref="SCENE_SEEDS"/> scene
    /// seeds, against the ground as the scene's grid draws it (<see cref="TerrainMirror.OnGrid"/>). Planted with no device.
    /// </summary>
    public class OutbackHummockTests(ITestOutputHelper output)
    {
        private const int SCENE_SEEDS = 2;

        //A needle starts at the ground: no higher over it than this (in shares of the hummock's radius), or the plant hangs
        private const float ROOT_HANGS = 0.02f;

        //How much of a log's thickness is in the ground at its ends and its middle: it has settled, and it is not swallowed
        private const float LOG_IN_LEAST = 0.05f, LOG_IN_MOST = 0.5f;

        private static readonly OutbackSceneConfig Config = new();

        private static float Exact(float x, float z) => TerrainMirror.Outback(x, z, Config);

        private static float OverGround(Vector3 p) =>
            p.Y - TerrainMirror.OnGrid(Exact, OutbackBackdrop.OUTBACK_GRID_N, OutbackBackdrop.OUTBACK_EXTENT, p.X, p.Z);

        private static IEnumerable<(int Seed, ScatterBucket Bucket)> Planted()
        {
            List<TerrainMirror.Footprint> footprints = TerrainMirror.OutbackFootprints(Config, OutbackBackdrop.PLANTING_REACH);
            for (int seed = 0; seed < SCENE_SEEDS; seed++)
            {
                var planting = new OutbackPlanting(null, Exact, footprints, OutbackBackdrop.PLANTING_SEED + seed);
                foreach (ScatterBucket bucket in planting.Buckets) yield return (seed, bucket);
            }
        }

        [Fact]
        public void No_needle_of_a_hummock_ends_in_the_ground_and_none_starts_over_it()
        {
            int needles = 0;
            float lowest = float.MaxValue, highest = float.MinValue;
            var checkedMeshes = new HashSet<int>();

            foreach ((int seed, ScatterBucket bucket) in Planted())
            {
                if (bucket.Mesh is not OutbackPlanting.HummockMesh hummock) continue;
                //The stand-in that casts its shadow stands where it does (#749)
                foreach (OutbackPlanting.HummockMesh mesh in new[] { hummock, (OutbackPlanting.HummockMesh)bucket.CasterMesh })
                {
                    checkedMeshes.Add(mesh.Needles.Count);
                    foreach (ModelInstance instance in bucket.Placed)
                    {
                        float size = new Vector3(instance.World.M11, instance.World.M12, instance.World.M13).Length();
                        foreach ((Vector3 root, Vector3 tip) in mesh.Needles)
                        {
                            needles++;
                            float tipOver = OverGround(Vector3.Transform(tip, instance.World)), rootOver = OverGround(Vector3.Transform(root, instance.World)) / size;
                            lowest = MathF.Min(lowest, tipOver);
                            highest = MathF.Max(highest, rootOver);
                            if (tipOver < 0f || rootOver > ROOT_HANGS)
                                Assert.Fail(string.Format(CultureInfo.InvariantCulture, "sceneseed={0}: a hummock of {1} needles at ({2:0.0}, {3:0.0}): a needle ends {4:0.000} over the ground and starts {5:0.000} of its radius over it",
                                    seed, mesh.Needles.Count, instance.World.M41, instance.World.M43, tipOver, rootOver));
                        }
                    }
                }
            }

            Assert.Equal(3, checkedMeshes.Count);   //the near band's, the far band's and the stand-in
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} needles: the lowest tip {1:0.0000} over the ground, the highest root {2:0.000} of the radius", needles, lowest, highest));
        }

        [Fact]
        public void A_log_lies_on_the_ground_and_not_in_it()
        {
            int logs = 0;
            float least = 1f, most = 0f;
            foreach ((int seed, ScatterBucket bucket) in Planted())
            {
                if (bucket.Mesh is not DeadwoodMesh log) continue;
                foreach (ModelInstance instance in bucket.Placed)
                {
                    logs++;
                    foreach (Slab part in log.Trunk)
                    {
                        float under = OverGround(Vector3.Transform(new Vector3(part.OffsetX, part.Bottom, part.OffsetZ), instance.World));
                        float over = OverGround(Vector3.Transform(new Vector3(part.OffsetX, part.Top, part.OffsetZ), instance.World));
                        float buried = -under / (over - under);
                        least = MathF.Min(least, buried);
                        most = MathF.Max(most, buried);
                        Assert.True(buried >= LOG_IN_LEAST && buried <= LOG_IN_MOST, string.Format(CultureInfo.InvariantCulture,
                            "sceneseed={0}: a log at ({1:0.0}, {2:0.0}) has {3:0} % of its thickness in the ground", seed, instance.World.M41, instance.World.M43, 100f * buried));
                    }
                }
            }

            Assert.True(logs > SCENE_SEEDS * 50, $"only {logs} logs were planted");
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} logs: {1:0} to {2:0} % of their thickness in the ground", logs, 100f * least, 100f * most));
        }
    }
}
