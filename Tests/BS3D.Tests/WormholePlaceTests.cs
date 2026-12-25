using BS3D.Effects;
using Microsoft.Xna.Framework;
using Prazsky.BS3D.Physics;
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace BS3D.Tests
{
    /// <summary>
    /// Where the impossible shot's hole opens (#230, #1441; <see cref="WormholePlace"/>): just ahead of a shot that left the
    /// island's area past the island, and out over the island's edge for one that left over the glass, no further than
    /// <see cref="WormholePlace.FURTHEST_ON"/> on. With no more than the first, a steep run opened it large across the cluster.
    /// </summary>
    public class WormholePlaceTests
    {
        private static Vector3 Flight(float elevation, float traverse)
        {
            float e = MathHelper.ToRadians(elevation), t = MathHelper.ToRadians(traverse);
            return new Vector3(-MathF.Sin(t) * MathF.Cos(e), MathF.Sin(e), -MathF.Cos(t) * MathF.Cos(e)) * 200f;
        }

        //Where a shot from the gun's rest in front of the field leaves the area, under a glass whose centre hangs at 7.7
        private static Vector3 Leaves(Vector3 velocity)
        {
            Vector3 at = new Vector3(0f, -6.7f, 17.5f) + Vector3.Normalize(velocity) * 4f;
            for (int step = 0; step < 240; step++, at += velocity / 480f)
                if (IslandArea.HasLeft(at.ToNumerics(), velocity.ToNumerics(), 7.7f)) return at;
            throw new InvalidOperationException("the shot never left the area");
        }

        private static float FromTheAxis(Vector3 at) => MathF.Sqrt(at.X * at.X + at.Z * at.Z);

        /// <summary>Past the island the hole opens where it always has, <see cref="WormholePlace.AHEAD"/> in front of the shot.</summary>
        [Theory]
        [InlineData(10f, 45f)]
        [InlineData(3f, 25f)]
        [InlineData(-4f, 60f)]
        public void AFlatShotsHoleOpensJustAheadOfIt(float elevation, float traverse)
        {
            Vector3 velocity = Flight(elevation, traverse), at = Leaves(velocity);
            Assert.True(FromTheAxis(at) >= IslandArea.RADIUS, "the flat shot left over the top: this asks nothing");

            Assert.Equal(6f, WormholePlace.AHEAD);
            Assert.Equal(WormholePlace.AHEAD, WormholePlace.Ahead(at, velocity));
        }

        /// <summary>
        /// Over the glass it opens where the flight passes out over the island's edge: the same place as if the shot had left there.
        /// </summary>
        [Theory]
        [InlineData(30f, 40f)]
        [InlineData(45f, 30f)]
        [InlineData(55f, 20f)]
        public void AShotOverTheTopHasItsHoleOutOverTheIslandsEdge(float elevation, float traverse)
        {
            Vector3 velocity = Flight(elevation, traverse), at = Leaves(velocity);
            Assert.True(FromTheAxis(at) < IslandArea.RADIUS - 1f, "the shot left past the island: this asks nothing");

            Vector3 edge = at + Vector3.Normalize(velocity) * (WormholePlace.Ahead(at, velocity) - WormholePlace.AHEAD);
            Assert.True(MathF.Abs(FromTheAxis(edge) - IslandArea.RADIUS) < 0.01f, $"the hole is counted from {FromTheAxis(edge):0.00} out");
        }

        /// <summary>
        /// A steep shot's is carried on no further than <see cref="WormholePlace.FURTHEST_ON"/>, and at the steepest the gun fires it
        /// stands there about as deep in the frame as a flat escape's, and so is about as large: within a quarter, seen from the lens
        /// a level opens with (28 out, looking a little up). Just ahead of the shot, as a flat one's, it stood under half as deep.
        /// </summary>
        [Theory]
        [InlineData(70f, 20f, false)]
        [InlineData(78f, 20f, true)]
        [InlineData(80.2f, 0f, true)]
        public void ASteepShotsHoleIsCarriedOnSoFarAndNoFurther(float elevation, float traverse, bool steepest)
        {
            Assert.Equal(75f, WormholePlace.FURTHEST_ON);

            Vector3 velocity = Flight(elevation, traverse), at = Leaves(velocity);
            Assert.Equal(WormholePlace.AHEAD + WormholePlace.FURTHEST_ON, WormholePlace.Ahead(at, velocity));
            if (!steepest) return;

            Vector3 lens = new(0f, -4.4f, 28f), looks = Vector3.Normalize(new Vector3(0f, 5.8f, -30.6f));
            float Deep(Vector3 from, Vector3 along, float ahead) => Vector3.Dot(from + Vector3.Normalize(along) * ahead - lens, looks);

            Vector3 flat = Flight(10f, 45f), flatAt = Leaves(flat);
            float flatDeep = Deep(flatAt, flat, WormholePlace.Ahead(flatAt, flat));
            float steepDeep = Deep(at, velocity, WormholePlace.Ahead(at, velocity)), nearDeep = Deep(at, velocity, WormholePlace.AHEAD);

            Assert.True(MathF.Abs(steepDeep / flatDeep - 1f) < 0.25f, $"{steepDeep:0.0} deep in the frame, a flat escape's {flatDeep:0.0}");
            Assert.True(nearDeep < flatDeep * 0.5f, $"just ahead of the shot it would be {nearDeep:0.0} deep: the check above sees nothing");
        }

        /// <summary>A shot straight up never passes the edge, and one that starts out past it and flies in passes it on the far side.</summary>
        [Fact]
        public void TheWayOutOfTheOddShots()
        {
            Assert.Equal(WormholePlace.AHEAD + WormholePlace.FURTHEST_ON, WormholePlace.Ahead(new Vector3(5f, 12f, 0f), new Vector3(0f, 200f, 0f)));

            Vector3 at = new(31f, 12f, 0f), inward = Vector3.Normalize(new Vector3(-1f, 0.4f, 0f));
            Assert.True(MathF.Abs(WormholePlace.Ahead(at, inward * 200f) - WormholePlace.AHEAD - 60f / 0.92847669f) < 0.01f);
        }

        /// <summary>
        /// The hole must reach back to the shot that completed the run: the swallow is all that decides it, and it takes what lies within
        /// the session's reach of the hole. At the furthest it is carried there is room besides for the shot before it, half a second
        /// earlier at the gun's 200 units a second.
        /// </summary>
        [Fact]
        public void TheSwallowReachesBackToTheShotFromTheFurthestHole()
        {
            string session = Repository.Code("Game", "Screens", "GameplayScreen.Wormhole.cs");
            float reach = float.Parse(Regex.Match(session, @"SWALLOW_REACH = (\d+)f;").Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.True(reach > 2f * (WormholePlace.AHEAD + WormholePlace.FURTHEST_ON), $"a reach of {reach} from a hole carried {WormholePlace.FURTHEST_ON} on");

            Assert.Contains("KeepInView(at + Vector3.Normalize(velocity) * WormholePlace.Ahead(at, velocity), view, Camera.Projection)", session);
        }
    }
}
