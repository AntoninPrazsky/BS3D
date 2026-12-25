using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// <b>How far ahead of the shot that completed the run its <see cref="Wormhole"/> opens</b> (#230, #1441), along the shot's
    /// flight. Apart from the effect, which needs a device, so that a test can ask it.
    /// <para>
    /// A shot leaves the island's area (<see cref="IslandArea"/>) out past the island, where the hole opens just in front of it,
    /// <see cref="AHEAD"/> on, or up over the glass, a few units from the cluster, where a hole that near would stand large across
    /// the balls the player is aiming at. <b>So for one that left over the top the hole stands where the flight passes out over the
    /// island's edge</b>, as if the shot had left there, and at the most <see cref="FURTHEST_ON"/> on: a steep shot passes that edge
    /// hundreds of units up, where the hole would be a speck.
    /// </para>
    /// </summary>
    internal static class WormholePlace
    {
        /// <summary>How far ahead of where the shot passes out over the island's edge the hole opens, in world units: just in front
        /// of it, so it flies into it.</summary>
        public const float AHEAD = 6f;

        /// <summary>
        /// The furthest a hole is carried on along the flight of a shot that left over the top, in world units. At the steepest the
        /// gun fires, the hole then stands about as deep in the frame as after a flat escape, and so about as large, held at the
        /// frame's top over the cluster (<c>WormholePlaceTests</c>).
        /// </summary>
        public const float FURTHEST_ON = 75f;

        /// <summary>How far ahead of a shot leaving the area at <paramref name="at"/> with <paramref name="velocity"/> the hole
        /// opens: <see cref="AHEAD"/>, and what is left of its way out over the island's edge up to <see cref="FURTHEST_ON"/>.</summary>
        public static float Ahead(Vector3 at, Vector3 velocity) => AHEAD + MathF.Min(WayOut(at, Vector3.Normalize(velocity)), FURTHEST_ON);

        /// <summary>
        /// How far along a straight flight a ball passes out over <see cref="IslandArea.RADIUS"/>: nothing for one already out past
        /// it and flying outward, and without end for one flying straight up inside it.
        /// </summary>
        private static float WayOut(Vector3 at, Vector3 direction)
        {
            float level = direction.X * direction.X + direction.Z * direction.Z;
            float outward = at.X * direction.X + at.Z * direction.Z;
            float past = at.X * at.X + at.Z * at.Z - IslandArea.RADIUS * IslandArea.RADIUS;

            if (past >= 0f && outward >= 0f) return 0f;
            if (level < 1e-6f) return float.PositiveInfinity;

            //The further of the two places the flight crosses the circle; a flight in from outside that misses it turns outward
            //where it is nearest the axis
            return MathF.Max(0f, (-outward + MathF.Sqrt(MathF.Max(0f, outward * outward - level * past))) / level);
        }
    }
}
