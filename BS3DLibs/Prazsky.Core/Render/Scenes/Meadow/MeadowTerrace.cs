using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// <b>The terrace the pond lies on</b> (#1405): a long spur of the brook's hillside run in towards the arena, the brook
    /// coming down it into the pond near its inner end. The CPU copy of the terrace in <c>Meadow.fx</c>'s <c>GroundHeight</c>,
    /// term for term, as <see cref="MeadowPath"/> is of its lines: change the one and the other has to follow, then run the
    /// Testbed's <c>mirrorcheck</c> on the meadow.
    /// <para>
    /// The owner: the pond, its trees and the brook closer to the island, "but only so close that more of it is seen, and not
    /// hidden behind the island again in the default game view behind the cannon". The lens behind the gun looks over the
    /// island's far rim: 1.1 over its top on the frame a level opens on (<c>GameCameraFit</c>), 4.1 once it has settled on the
    /// aim (<c>OverviewFocus.RISE</c>). Of what lies on the meadow's floor behind that rim it sees nothing on the first and
    /// little on the second, and the nearer a thing is the more of it the rim hides, so the water has to stand higher as it
    /// comes nearer (<see cref="MeadowSceneConfig.PondLevelY"/>; <c>MeadowPondViewTests</c> holds the sight line over it).
    /// </para>
    /// <para>
    /// <b>Raised by a spur, not a mound</b>, because the brook has to fall all the way to the pond (#979): between the pond and
    /// the hill lies the valley's foot, five and a half units under the pond's level, so the ground under the whole course is raised, rising
    /// by <see cref="TERRACE_SLOPE"/> a unit until the hill itself is the higher. The higher of the two is rounded
    /// (<see cref="TERRACE_ROUND"/>), so the spur grows out of the hill with no crease. Towards the arena it dips by
    /// <see cref="TERRACE_BRIM"/> under the pond's bank, nearly to the water: a crater's whole bank there would hide it all
    /// from a lens so little over it.
    /// </para>
    /// </summary>
    public static class MeadowTerrace
    {
        /// <summary>How far to the side of the spur's middle line, and round its inner end, the ground is raised whole - as far
        /// as the pond's crater reaches (<see cref="MeadowCarve.POND_CARVE_RADIUS"/>), so the pond lies on level ground - and
        /// over how many units more it falls away to the meadow: this many at the pond, and <see cref="TERRACE_FALL_OUT"/> more
        /// at the far end, where the valley it stands in is deeper.</summary>
        public const float TERRACE_HALF = 19f, TERRACE_FALL = 16f, TERRACE_FALL_OUT = 20f;

        /// <summary>The length of its middle line from the pond's centre, past where the hill has overtaken it.</summary>
        public const float TERRACE_LENGTH = 95f;

        /// <summary>Its rise away from the pond: from this far out of the pond's centre (level until then, past the brook's
        /// mouth, or the two waters would not meet at one level), eased in over about <see cref="TERRACE_EASE"/> units to
        /// <see cref="TERRACE_SLOPE"/> of height a unit.</summary>
        public const float TERRACE_RISE_FROM = 13f, TERRACE_EASE = 8f, TERRACE_SLOPE = 0.05f;

        /// <summary>How far under the pond's level the ground dips towards the arena, and over how many units from the pond's
        /// centre (whole at the near shore): the near bank stands a hand over the water (<see cref="MeadowCarve.POND_DROP"/> less
        /// this, 0.12, and <c>MeadowCarveTests</c> asks 0.1), so the lens behind the gun sees the water over it. Every 0.05 of
        /// bank hides about two and a half units of the water from the lens a level opens on.</summary>
        public const float TERRACE_BRIM = 1.13f, TERRACE_BRIM_RUN = 9f;

        /// <summary>Over how much height the higher of the hill and the terrace is rounded.</summary>
        public const float TERRACE_ROUND = 2f;

        /// <summary>Where on the brook's centreline the spur's middle line points from the pond, as a distance from the arena:
        /// where the hill overtakes the terrace, so the brook runs down the middle of it.</summary>
        public const float TERRACE_TOWARDS = 150f;

        /// <summary>The way the spur's middle line runs from the pond's centre, a unit vector: the shader's <c>TerraceAxis</c>.</summary>
        public static (float X, float Z) Axis(MeadowSceneConfig config)
        {
            (float px, float pz) = MeadowPath.PondCentre(config);
            return AxisFrom(px, pz, config);
        }

        private static (float X, float Z) AxisFrom(float px, float pz, MeadowSceneConfig config)
        {
            (float tx, float tz) = MeadowPath.BrookPoint(TERRACE_TOWARDS, 0f, config);
            float x = tx - px, z = tz - pz, length = MathF.Sqrt(x * x + z * z);
            return (x / length, z / length);
        }

        /// <summary>The meadow's rolling field <paramref name="natural"/> high at (x, z) with the terrace raised over it.</summary>
        public static float Raised(float x, float z, float natural, MeadowSceneConfig config)
        {
            (float height, float side, float foot) = At(x, z, config);
            float whole = 1f - ShaderMath.SmoothStep(TERRACE_HALF, foot, side);

            //The higher of the two, rounded over TERRACE_ROUND, as CarveMin rounds the lower
            float lacks = height - natural;
            float rounding = MathF.Max(TERRACE_ROUND - MathF.Abs(lacks), 0f) / TERRACE_ROUND;
            return natural + whole * (MathF.Max(lacks, 0f) + rounding * rounding * TERRACE_ROUND * 0.25f);
        }

        /// <summary>
        /// Whether (x, z) is on the terrace's flank or within <see cref="FLANK_FOOT"/> of its foot, where the ground bends from
        /// the terrace's top to the meadow within a few units: no hay bale lies there (<see cref="MeadowScatter.BaleCanLie"/>), a
        /// straight thing that would hang over the bend at one end and be buried at the other.
        /// </summary>
        public static bool OnFlank(float x, float z, MeadowSceneConfig config)
        {
            (float height, float side, float foot) = At(x, z, config);
            return side > TERRACE_HALF && side < foot + FLANK_FOOT && height > TerrainMirror.MeadowNatural(x, z, config) - TERRACE_ROUND;
        }

        //A few units past the flank's foot: the Potato path's ground bends there by whole cells of 15, not where the field does
        private const float FLANK_FOOT = 4f;

        //The terrace's own height at a point, how far the point is to the side of its middle line, and how far out its flank's
        //foot is there
        private static (float Height, float Side, float Foot) At(float x, float z, MeadowSceneConfig config)
        {
            (float px, float pz) = MeadowPath.PondCentre(config);
            (float axisX, float axisZ) = AxisFrom(px, pz, config);
            float qx = x - px, qz = z - pz;
            float along = qx * axisX + qz * axisZ;
            float on = Math.Clamp(along, 0f, TERRACE_LENGTH);
            float sideX = qx - axisX * on, sideZ = qz - axisZ * on;

            float past = MathF.Max(along - TERRACE_RISE_FROM, 0f);
            float height = MeadowCarve.PondLevel(config) + TERRACE_SLOPE * past * past / (past + TERRACE_EASE)
                - TERRACE_BRIM * ShaderMath.SmoothStep(0f, TERRACE_BRIM_RUN, -along);
            return (height, MathF.Sqrt(sideX * sideX + sideZ * sideZ), TERRACE_HALF + TERRACE_FALL + TERRACE_FALL_OUT * on / TERRACE_LENGTH);
        }
    }
}
