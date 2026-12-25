using Prazsky.BS3D.GameStructure;
using Prazsky.BS3D.Physics;
using Prazsky.Core.Render;
using Prazsky.Core.Tools;
using System;
using System.Globalization;
using Xunit;
using Xunit.Abstractions;
using XVector3 = Microsoft.Xna.Framework.Vector3;

namespace BS3D.Tests
{
    /// <summary>
    /// #1325, the owner's note of 2026-12-06: a shot fired past the map did not break the streak when it missed, and "STREAK
    /// LOST" came later at a moment he had fired nothing. A miss was decided only at the kill plane, which a shot that misses
    /// everything reaches many seconds after it was fired; the Game now decides it where the shot leaves the island's area (out
    /// past the island or up over the glass, <see cref="IslandArea"/>, asked by <c>GameplayScreen.WatchForEscapes</c>), through
    /// <see cref="PhysicsWorld.DecideMiss"/>. What the area is and that it takes no shot that lands is <c>IslandAreaTests</c>'.
    /// Shots fired through the real simulation beside a hung level, at the gun's speed, timed to both.
    /// </summary>
    public class MissDecisionTests(ITestOutputHelper output)
    {
        //The Game's own figure: the kill plane (GameplayScreen.KILL_PLANE_Y)
        private const float KILL_PLANE_Y = -42f;

        /// <summary>
        /// A shot fired beside the cluster from the gun's orbit, at three elevations: it escapes the arena within two seconds,
        /// where it reached the kill plane, the only place a miss was decided before, seconds later (14 and 38 seconds when
        /// it flies free; 3 when it strikes the glass on the way).
        /// </summary>
        [Theory]
        [InlineData(20f)]
        [InlineData(45f)]
        [InlineData(70f)]
        public void AShotThatMissesEverythingEscapesLongBeforeItReachesTheKillPlane(float elevation)
        {
            using ShotRig rig = new("Pennant.json");

            float lowest = float.MaxValue;
            foreach (PhysicsBall ball in rig.Hung.Balls)
                if (ball != null) lowest = MathF.Min(lowest, ball.BallReference.Pose.Position.Y);

            //From the gun's orbit in front of the field, across it and well clear of the cluster's side
            XVector3 muzzle = new(0f, lowest - 3f, 17.5f);
            XVector3 across = XVector3.Normalize(new XVector3(20f, 0f, -27.5f));
            float radians = elevation * MathF.PI / 180f;
            XVector3 velocity = (across * MathF.Cos(radians) + XVector3.UnitY * MathF.Sin(radians)) * ShotRig.SHOOT_SPEED;

            PhysicsBall shot = new() { Type = BallType.Type13, BallReference = rig.Hung.World.AddShotBall(muzzle.ToNumerics(), velocity.ToNumerics(), rig.Handler) };

            float escaped = float.NaN, killed = float.NaN;
            for (int step = 1; step <= (int)(50f / HungLevel.TIMESTEP) && float.IsNaN(killed); step++)
            {
                rig.Hung.World.Step(HungLevel.TIMESTEP, () => rig.Handler.ProcessQueuedContacts());
                Assert.True(rig.LastLanding == null, "the shot meant to miss landed in the cluster");

                System.Numerics.Vector3 at = shot.BallReference.Pose.Position, moving = shot.BallReference.Velocity.Linear;
                if (float.IsNaN(escaped) && IslandArea.HasLeft(at, moving, rig.Hung.Ceiling.Pose.Position.Y))
                {
                    escaped = step * HungLevel.TIMESTEP;
                    Assert.True(rig.Hung.World.DecideMiss(shot.BallReference), "the escaping shot was no longer listening");
                }

                if (at.Y < KILL_PLANE_Y) killed = step * HungLevel.TIMESTEP;
            }

            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{elevation} degrees: escaped after {escaped:0.00} s, reached the kill plane after {killed:0.0} s"));

            //Measured: 20 degrees left past the radius after 0.23 s and reached the kill plane after 14.5 s, 70 degrees left over
            //the glass after 0.09 (it passed the radius after 0.61) and reached the plane after 38.5; at 45
            //it struck the glass first and fell, 0.41 and 3.1
            Assert.True(escaped <= 2f, $"the shot escaped only after {escaped:0.00} s");
            Assert.True(killed > escaped + 2f, $"the shot reached the kill plane after {killed:0.0} s, no later than it escaped");

            //Decided once: it flies on no longer listening, and the kill plane's retirement scores nothing a second time
            Assert.False(rig.Hung.World.Events.IsListener(shot.BallReference.CollidableReference));
            Assert.False(rig.Hung.World.DecideMiss(shot.BallReference));
            Assert.False(rig.Hung.World.RetireBall(shot.BallReference));
        }
    }
}
