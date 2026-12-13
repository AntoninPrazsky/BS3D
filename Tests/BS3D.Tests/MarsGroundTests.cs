using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using System;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Mars's ground on the CPU (#1362): <see cref="OffworldGround.MarsGround"/>, the copy of the height <c>Mars.fx</c>
    /// displaces its grid by, and what a ball is told it lands on. The copy itself is checked against the shader by the
    /// Testbed's <c>mirrorcheck scene=mars</c>, which needs a GPU; these hold what follows from it without one.
    /// </summary>
    public class MarsGroundTests
    {
        private const float FAR = 600f;

        /// <summary>
        /// The exact ground never stands above <see cref="OffworldGround.MarsCeiling"/>, the bound the intro's lenses are
        /// kept clear of the ground by: the crater field at its bound, the boulders and the pebbles at their full height.
        /// One of the two is wrong where it does. Seen to fail with the crater field doubled.
        /// </summary>
        [Fact]
        public void TheGroundNeverStandsAboveItsCeiling()
        {
            MarsTerrainConfig terrain = new MarsSceneConfig().Terrain;
            Random rng = new(1362);
            float closest = float.MaxValue;
            for (int i = 0; i < 200_000; i++)
            {
                float r = MathF.Sqrt((float)rng.NextDouble()) * FAR, a = (float)rng.NextDouble() * MathF.Tau;
                float x = r * MathF.Cos(a), z = r * MathF.Sin(a);
                float under = OffworldGround.MarsCeiling(x, z, terrain) - OffworldGround.MarsGround(x, z, terrain);
                Assert.True(under >= -1e-4f, $"the ground stands {-under:0.000} above its ceiling at ({x:0.0}, {z:0.0})");
                closest = MathF.Min(closest, under);
            }

            //And the ceiling is a bound, not a lid far over it: somewhere the ground comes within the stones' allowance of
            //it (2.40 of the 2.7, measured), since the boulders and the pebbles at full height and the crater field at its
            //bound never all meet at one point
            float allowance = terrain.RockHeight + terrain.PebbleHeight;
            Assert.True(closest < allowance, $"the ground never comes within {closest:0.00} of its ceiling");
        }

        /// <summary>
        /// Past the island's bank a ball is told the ground the near grid draws, out to the colliders' reach (past about 494
        /// round the camera the far ring draws it, on coarser cells): at a vertex of the full program's grid, exactly the
        /// height the vertex is displaced to. Seen to fail with the ground cut off at
        /// the clearing as it was, and with the field in place of the grid (off a vertex, where the two part).
        /// </summary>
        [Fact]
        public void ABallIsToldTheGroundTheGridDraws()
        {
            MarsTerrainConfig terrain = new MarsSceneConfig().Terrain;
            SceneSolids solids = SceneSolids.Mars(terrain, MarsBackdrop.BERM_SEED);
            Assert.True(solids.GroundReach >= SceneColliders.FAR_RADIUS, $"the ground ends at {solids.GroundReach}");

            float step = MarsBackdrop.MARS_EXTENT / (MarsBackdrop.MARS_GRID_N - 1);
            float phase = (MarsBackdrop.MARS_GRID_N - 1) * 0.5f % 1f;
            Random rng = new(62);
            float parted = 0f;
            for (int i = 0; i < 20_000; i++)
            {
                float r = 30f + (float)rng.NextDouble() * (SceneColliders.FAR_RADIUS - 40f), a = (float)rng.NextDouble() * MathF.Tau;
                float vx = (MathF.Round(r * MathF.Cos(a) / step - phase) + phase) * step;
                float vz = (MathF.Round(r * MathF.Sin(a) / step - phase) + phase) * step;

                //Clear of the bank, which stands over the plain round the island
                if (MathF.Sqrt(vx * vx + vz * vz) < 40f) continue;
                //To the float rounding of finding the vertex again (2e-5 measured)
                float off = solids.Ground(vx, vz) - OffworldGround.MarsGround(vx, vz, terrain);
                Assert.True(MathF.Abs(off) < 1e-3f, $"the ground stands {off:0.0000} off the vertex at ({vx:0.00}, {vz:0.00})");

                //Half a cell off the vertex the triangle and the field part, so a ground that is the field is caught too
                float mx = vx + step * 0.5f, mz = vz + step * 0.25f;
                parted = MathF.Max(parted, MathF.Abs(solids.Ground(mx, mz) - OffworldGround.MarsGround(mx, mz, terrain)));
            }
            Assert.True(parted > 0.05f, $"between the vertices the ground is the field itself (it parts from it by {parted:0.000} at most)");
        }
    }
}
