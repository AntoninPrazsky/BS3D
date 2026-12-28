using Microsoft.Xna.Framework;
using Prazsky.Core.Render;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// The mountains' own shots for a chapter intro's prologue (#559): the range round the basin from high over
    /// the arena's end of it, a flight up a valley and over the lowest saddle the range offers, and a slow turn
    /// round the highest summit — cut together, then cut to the tour's last leg.
    /// <para>
    /// <b>Every height is read off <see cref="TerrainMirror.Mountain"/></b>, the CPU mirror of
    /// <c>Mountain.fx</c>'s <c>TerrainHeight</c> — the ridged field, the massifs and the basin — so the summit is
    /// the field's own highest point, the saddle its own lowest crossing, and the lens clears the rock by a stated
    /// height along every path (<see cref="AridIntroPaths.Hug"/>). The range is not seeded by
    /// <c>sceneseed=</c>, so every roll chooses among the same peaks. Built once when the intro begins: the
    /// summit search is some thirteen thousand samples of a five-octave field, once — nothing here runs per frame.
    /// </para>
    /// </summary>
    internal static class MountainIntroShots
    {
        //The range: the lens inside the basin, high over one side of the arena, trucking sideways, looking
        //across the island at the range on the far side — the island in the lower frame, the peaks behind it.
        private const float WIDE_STAND = 80f;
        private const float WIDE_TRUCK = 40f;
        private const float WIDE_FROM_HEIGHT = 48f;
        private const float WIDE_TO_HEIGHT = 62f;
        private const float WIDE_LOOK_OUT = 300f;
        private const float WIDE_LOOK_HEIGHT = 30f;
        internal const float WIDE_CLEARANCE = 12f;
        private const float WIDE_SECONDS = 3.1f;

        //The pass: of PASS_BEARINGS radial runs from the basin out into the range, the one whose highest ground
        //is LOWEST — the saddle — flown outward this high over the rock, looking along the travel.
        //
        //⚠ SLOW AND SMOOTH, NOT A ROLLER COASTER (#645). The first cut flew 105 units in 3.3 s (33 u/s) with a
        //five-point window: measured over sixteen rolls, the lens's vertical acceleration was 62 u/s² rms and up
        //to 436, and the view pitched 29 degrees a second rms and up to 103. The owner's word was "jerky, bumpy
        //and too fast". Now 85 units in 4.2 s (20 u/s), and the height is rounded like a drone's flight
        //(`AridIntroPaths.Hug`, #1112), so the lens rises before a crest and settles after it instead of tracing it.
        private const int PASS_BEARINGS = 36;
        private const float PASS_FROM = 160f;
        private const float PASS_TO = 245f;
        internal const float PASS_CLEARANCE = 14f;
        private const float PASS_PITCH_DOWN_DEGREES = 3f;
        private const float PASS_PITCH_DAMPING = 0.4f;
        private const float PASS_SECONDS = 4.2f;

        //The summit: the highest ground within SUMMIT_INNER..SUMMIT_OUTER of the arena, sampled every
        //SUMMIT_STEP units; the lens turns round it this far out, this far UNDER the summit (the ground only
        //lifts it), so the peak stands over the lens. ⚠ Ten units OVER it, the first cut looked level across a
        //row of crests of one height, and which of them was the summit could not be told.
        //The look is on the peak's axis SUMMIT_LOOK_UNDER under the highest sample, so the view tilts up only a little and the
        //rock is what is seen (#1159, the owner: "half of the picture is sky, which is not necessary; the rock should be what is
        //seen"): the drawn tip, which stands up to a few units over the highest sample and beside it, high in the frame, the
        //summit whole against the sky over it, and more than half the frame rock (MountainIntroShotsTests holds both).
        //⚠ Looking at the apex itself tilts the view up 22 degrees and leaves some 70 % of the frame sky.
        private const float SUMMIT_INNER = 170f;
        private const float SUMMIT_OUTER = 420f;
        private const float SUMMIT_STEP = 6f;
        private const float SUMMIT_ORBIT = 70f;
        private const float SUMMIT_UNDER = 28f;
        internal const float SUMMIT_LOOK_UNDER = 16f;
        private const float SUMMIT_SWEEP_RADIANS = 0.55f;
        internal const float SUMMIT_CLEARANCE = 10f;
        private const float SUMMIT_SECONDS = 3.2f;

        //Under a sun that stands behind the summit's body from there, the lens turns on the far side of the peak from it, so that
        //the sun's shafts stand out in the shot (#1442): from this far round off the line that has the disc straight behind the
        //peak to this, degrees. That carries the disc across the gap between the summit and the needle beside it and down behind
        //the summit's shoulder, its light coming through the gap over the dark flanks under it. ⚠ From farther round the disc
        //crosses the needle's tip, which then reads as made of light; from nearer it is behind the summit and there are no shafts.
        internal const float SUMMIT_SUN_FROM = 18f, SUMMIT_SUN_TO = 11.5f;
        private const float SUMMIT_SUN_SECONDS = 3.8f;

        /// <summary>The prologue for the range being drawn, or null when there is no mountain config.</summary>
        /// <param name="sun">Towards the sun (<see cref="IntroContext.SunDirection"/>), which the summit's shot is flown
        /// against; null where there is no rig.</param>
        public static IntroShot[] Build(SceneRenderer scenes, float fieldOfView, Vector3? sun, Random random)
        {
            if (scenes?.GetSceneConfig(SceneKind.Mountain) is not MountainSceneConfig mountain) return null;

            float Ground(float x, float z) => TerrainMirror.Mountain(x, z, mountain);

            return new[]
            {
                Range(mountain, Ground, fieldOfView, random),
                Pass(Ground, fieldOfView, random),
                Summit(Ground, fieldOfView, AgainstTheSun(scenes.FineMeshes, sun), random),
            };
        }

        /// <summary>The sun the summit's shot is flown against, on High and Ultra alone. ⚠ Below them there are no shafts and the
        /// flat deck hides the disc, so against the sun the summit was a black shape with the coarse grid's cut tip.</summary>
        internal static Vector3? AgainstTheSun(bool fineMeshes, Vector3? sun) => fineMeshes ? sun : null;

        /// <summary>The establishing view: across the island at the range on the basin's far side.</summary>
        internal static IntroShot Range(MountainSceneConfig mountain, Func<float, float, float> ground, float fieldOfView, Random random)
        {
            float bearing = AridIntroPaths.Roll(random, 0f, MathHelper.TwoPi);
            Vector2 stand = AridIntroPaths.Bearing(bearing) * WIDE_STAND;
            Vector2 across = AridIntroPaths.Bearing(bearing + MathHelper.PiOver2) * (random.Next(2) == 0 ? 1f : -1f);

            Vector2[] plan = AridIntroPaths.Line(stand - across * (WIDE_TRUCK * 0.5f), stand + across * (WIDE_TRUCK * 0.5f));
            Vector3[] path = AridIntroPaths.Hug(plan, ground, WIDE_CLEARANCE, 4f, WIDE_SECONDS,
                i => mountain.LevelY + MathHelper.Lerp(WIDE_FROM_HEIGHT, WIDE_TO_HEIGHT, i / (float)(plan.Length - 1)));

            Vector2 far = -AridIntroPaths.Bearing(bearing) * WIDE_LOOK_OUT;
            return new IntroShot("the range", path, WIDE_SECONDS, fieldOfView * 1.2f,
                lookAt: new Vector3(far.X, mountain.LevelY + WIDE_LOOK_HEIGHT, far.Y));
        }

        /// <summary>Up a valley and over the lowest saddle: the radial run whose highest ground is least.</summary>
        internal static IntroShot Pass(Func<float, float, float> ground, float fieldOfView, Random random)
        {
            float offset = AridIntroPaths.Roll(random, 0f, MathHelper.TwoPi / PASS_BEARINGS);
            float bestBearing = offset, bestHigh = float.MaxValue;

            for (int b = 0; b < PASS_BEARINGS; b++)
            {
                float bearing = offset + b * MathHelper.TwoPi / PASS_BEARINGS;
                Vector2 direction = AridIntroPaths.Bearing(bearing);

                float high = float.MinValue;
                for (float r = PASS_FROM; r <= PASS_TO; r += 5f)
                    high = MathF.Max(high, ground(direction.X * r, direction.Y * r));

                if (high >= bestHigh) continue;

                bestHigh = high;
                bestBearing = bearing;
            }

            Vector2 outward = AridIntroPaths.Bearing(bestBearing);
            Vector3[] path = AridIntroPaths.Hug(AridIntroPaths.Line(outward * PASS_FROM, outward * PASS_TO), ground,
                PASS_CLEARANCE, 4f, PASS_SECONDS);

            return new IntroShot("the pass", path, PASS_SECONDS, fieldOfView * 1.15f,
                lookAhead: 24f, pitchDownDegrees: PASS_PITCH_DOWN_DEGREES, pitchDamping: PASS_PITCH_DAMPING);
        }

        /// <summary>Round the highest summit, a little under it, the look on the peak's axis under its apex
        /// (<see cref="SUMMIT_LOOK_UNDER"/>), so the apex stands high in the frame over its own rock: against the sun, whose disc
        /// goes down behind the summit's shoulder (<see cref="SUMMIT_SUN_FROM"/>), or from the arena's side of the peak where
        /// there is no sun, or one that would stand over the apex.</summary>
        internal static IntroShot Summit(Func<float, float, float> ground, float fieldOfView, Vector3? sun, Random random)
        {
            Vector3 apex = Peak(ground);
            Vector2 peak = new(apex.X, apex.Z);
            float peakY = apex.Y;

            //From the arena's side of the peak, turning to one side, so the summit stands against the sky beyond.
            float towardsArena = MathF.Atan2(-peak.Y, -peak.X);
            float sign = random.Next(2) == 0 ? 1f : -1f;
            float from = towardsArena - sign * SUMMIT_SWEEP_RADIANS * 0.5f, to = from + sign * SUMMIT_SWEEP_RADIANS;
            float seconds = SUMMIT_SECONDS;

            //Or from the far side of the peak from the sun, one way round alone: the needle stands on the one side of the summit
            if (sun is { Y: > 0f } towards && towards.Y / new Vector2(towards.X, towards.Z).Length() < SUMMIT_UNDER / SUMMIT_ORBIT)
            {
                float awayFromSun = MathF.Atan2(-towards.Z, -towards.X);
                from = awayFromSun + MathHelper.ToRadians(SUMMIT_SUN_FROM);
                to = awayFromSun + MathHelper.ToRadians(SUMMIT_SUN_TO);
                seconds = SUMMIT_SUN_SECONDS;
            }

            Vector2[] plan = AridIntroPaths.Arc(peak, from, to, SUMMIT_ORBIT, SUMMIT_ORBIT);

            Vector3[] path = AridIntroPaths.Hug(plan, ground, SUMMIT_CLEARANCE, 4f, seconds, _ => peakY - SUMMIT_UNDER);

            return new IntroShot("the summit", path, seconds, fieldOfView * 1.1f,
                lookAt: new Vector3(peak.X, peakY - SUMMIT_LOOK_UNDER, peak.Y));
        }

        /// <summary>The summit the shot turns round: the highest ground within <see cref="SUMMIT_INNER"/> to
        /// <see cref="SUMMIT_OUTER"/> of the arena, sampled every <see cref="SUMMIT_STEP"/> units.</summary>
        internal static Vector3 Peak(Func<float, float, float> ground)
        {
            Vector2 peak = new(SUMMIT_INNER, 0f);
            float peakY = float.MinValue;

            for (float x = -SUMMIT_OUTER; x <= SUMMIT_OUTER; x += SUMMIT_STEP)
            {
                for (float z = -SUMMIT_OUTER; z <= SUMMIT_OUTER; z += SUMMIT_STEP)
                {
                    float r2 = x * x + z * z;
                    if (r2 < SUMMIT_INNER * SUMMIT_INNER || r2 > SUMMIT_OUTER * SUMMIT_OUTER) continue;

                    float h = ground(x, z);
                    if (h <= peakY) continue;

                    peakY = h;
                    peak = new Vector2(x, z);
                }
            }

            return new Vector3(peak.X, peakY, peak.Y);
        }
    }
}
