using BS3D.Effects;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BS3D.Tests
{
    /// <summary>
    /// What every flight home promises whatever it flies over: it ends on the level's own pose, through the Game's lens and
    /// level, and the ride there stays inside its scene's limits. One copy for the five scenes that have one (#1251); what a
    /// flight keeps clear of and what it shows on the way is each scene's own, and so are its limits, a margin over what its
    /// sweep comes to (<see cref="CitySwingTests"/>, <see cref="MeadowLandingTests"/> and the rest).
    /// </summary>
    internal static class LandingRide
    {
        /// <summary>How densely a ride is walked.</summary>
        private const int POSES = 1500;

        /// <summary>The last half second is the landing, held to <see cref="Limits.LandingSpeed"/>.</summary>
        private const float LANDING_SECONDS = 0.5f;

        internal readonly record struct Limits(float Speed, float YawRate, float PitchRate, float RollDegrees, float LandingSpeed, float MinSeconds, float MaxSeconds);

        /// <summary>A flight that was laid, with the pose it goes home to and what a failure calls it.</summary>
        internal readonly record struct Flight(string Where, Vector3 Pose, IntroShot Shot);

        public static float Yaw(Vector3 position, Vector3 target) => MathF.Atan2(target.Z - position.Z, target.X - position.X);

        public static float Pitch(Vector3 position, Vector3 target) =>
            MathF.Atan2(target.Y - position.Y, new Vector2(target.X - position.X, target.Z - position.Z).Length());

        public static void LandsOnThePose(IEnumerable<Flight> flights, Vector3 gameTarget, float fieldOfView)
        {
            int walked = 0;
            foreach ((string where, Vector3 pose, IntroShot shot) in flights)
            {
                walked++;
                shot.Pose(1f, out Vector3 position, out Vector3 target);
                Assert.True(shot.Lands, $"{where}: does not land");
                Assert.True(Vector3.Distance(position, pose) < 1e-3f, $"{where}: lands {Vector3.Distance(position, pose):F4} off the pose");
                Assert.True(Vector3.Distance(target, gameTarget) < 1e-3f, $"{where}: looks {Vector3.Distance(target, gameTarget):F4} off the pose's look");
                Assert.Equal(fieldOfView, shot.FieldOfViewAt(1f), 4);
                Assert.Equal(0f, shot.RollAt(1f), 4);
            }

            Assert.True(walked > 0, "no flight home was walked");
        }

        /// <summary>Walks every flight against the limits, and answers with what the most extreme of them came to.</summary>
        public static string StaysInside(IEnumerable<Flight> flights, Limits limits)
        {
            float fastest = 0f, fastestYaw = 0f, fastestPitch = 0f, steepestRoll = 0f, fastestLanding = 0f, shortest = float.MaxValue, longest = 0f;
            foreach ((string where, _, IntroShot shot) in flights)
            {
                Assert.True(shot.Seconds >= limits.MinSeconds && shot.Seconds <= limits.MaxSeconds, $"{where}: {shot.Seconds:F2} s");
                shortest = MathF.Min(shortest, shot.Seconds);
                longest = MathF.Max(longest, shot.Seconds);

                float dt = shot.Seconds / POSES;
                shot.Pose(0f, out Vector3 last, out Vector3 lastTarget);
                float lastYaw = Yaw(last, lastTarget), lastPitch = Pitch(last, lastTarget);

                for (int i = 1; i <= POSES; i++)
                {
                    float t = i / (float)POSES;
                    shot.Pose(t, out Vector3 position, out Vector3 target);
                    float speed = Vector3.Distance(position, last) / dt;
                    float yaw = Yaw(position, target), pitch = Pitch(position, target);
                    float yawRate = MathF.Abs(MathHelper.ToDegrees(MathHelper.WrapAngle(yaw - lastYaw))) / dt;
                    float pitchRate = MathF.Abs(MathHelper.ToDegrees(pitch - lastPitch)) / dt;
                    float roll = MathF.Abs(MathHelper.ToDegrees(shot.RollAt(t)));

                    Assert.True(speed <= limits.Speed, $"{where}: {speed:F0} u/s at {t:F2}");
                    if (t > 1f - LANDING_SECONDS / shot.Seconds)
                    {
                        Assert.True(speed <= limits.LandingSpeed, $"{where}: still {speed:F1} u/s at {t:F3}, landing");
                        fastestLanding = MathF.Max(fastestLanding, speed);
                    }

                    Assert.True(yawRate <= limits.YawRate, $"{where}: the view turns {yawRate:F0} deg/s at {t:F2}");
                    Assert.True(pitchRate <= limits.PitchRate, $"{where}: the view pitches {pitchRate:F0} deg/s at {t:F2}");
                    Assert.True(roll <= limits.RollDegrees, $"{where}: banked {roll:F1} degrees at {t:F2}");

                    fastest = MathF.Max(fastest, speed);
                    fastestYaw = MathF.Max(fastestYaw, yawRate);
                    fastestPitch = MathF.Max(fastestPitch, pitchRate);
                    steepestRoll = MathF.Max(steepestRoll, roll);
                    last = position;
                    lastYaw = yaw;
                    lastPitch = pitch;
                }
            }

            Assert.True(longest > 0f, "no flight home was walked");
            return string.Format(CultureInfo.InvariantCulture,
                "{0:F1}-{1:F1} s, {2:F1} u/s, yaw {3:F0} deg/s, pitch {4:F0} deg/s, bank {5:F1} deg, landing {6:F1} u/s",
                shortest, longest, fastest, fastestYaw, fastestPitch, steepestRoll, fastestLanding);
        }
    }
}
