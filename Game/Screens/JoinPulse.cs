using System;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>How the balls the loaded round would join are lit</b> (#1014): a pulse from each ball's own colour up to the lit
    /// one and back, never a light switched on. The owner on the first build (2026-12-08): the balls lit at once and only
    /// dipped with the ghost's beat, and he wanted them to pulse from their original colour into the lighter one.
    /// <para>
    /// <b>The pulse</b> is a raised cosine on the wall clock, at half the ghost's rate (<see cref="HZ"/>), with its crest on
    /// the ghost's hold at a whole ball (<see cref="CREST_SECONDS"/>) every second beat, so the lit balls and the ghost still
    /// read as one thing. Once a pulse it is back at 0, the ball's own colour. At the ghost's own rate a rise from nothing
    /// took a quarter of a second, which reads as a light switched on again.
    /// </para>
    /// <para>
    /// <b>The onset.</b> A ball newly lit eases in over <see cref="ONSET_SECONDS"/> from the moment it joined the preview, so
    /// a group the ghost lands on at the pulse's crest still rises from its own colour rather than appearing lit. A ball that
    /// stays in the group as the ghost moves keeps the moment it was first lit, so sweeping the aim over one group does not
    /// restart it (<c>GameplayScreen.LightJoinPreview</c>).
    /// </para>
    /// A pure function of the wall clock and that moment, like <see cref="GhostBeat"/>: the same curve at every frame rate.
    /// </summary>
    internal static class JoinPulse
    {
        /// <summary>Pulses a second: half the ghost's beat, so every second one of its holds at a whole ball is a crest.</summary>
        public const float HZ = GhostBeat.HZ / 2f;

        /// <summary>Where in a ghost's beat the crest falls: the middle of its hold at a whole ball, which starts when the rise
        /// first lands on the ceiling (<see cref="GhostBeat.LAND_SECONDS"/>) and ends at three times that, when it sags.</summary>
        public const float CREST_SECONDS = 2f * GhostBeat.LAND_SECONDS;

        /// <summary>How long a newly lit ball takes to come in from its own colour: half a pulse, so its first rise is never
        /// quicker than every rise after it.</summary>
        public const float ONSET_SECONDS = 0.5f / HZ;

        /// <summary>The pulse at <paramref name="seconds"/> on the wall clock: 1 at the crest, 0 (the ball's own colour) half
        /// a pulse from it.</summary>
        public static float Pulse(float seconds) =>
            0.5f + 0.5f * MathF.Cos(2f * MathF.PI * HZ * (seconds - CREST_SECONDS));

        /// <summary>How far a ball lit <paramref name="litFor"/> seconds ago has come in: 0 at the moment it is lit, 1 from
        /// <see cref="ONSET_SECONDS"/> on, a smoothstep between.</summary>
        public static float Onset(float litFor)
        {
            float x = Math.Clamp(litFor / ONSET_SECONDS, 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        /// <summary>
        /// The glow of a ball lit at <paramref name="litAt"/> on the wall clock, now <paramref name="seconds"/>, for a preview
        /// whose crest is <paramref name="peak"/>: from 0 at the moment it is lit, never above the crest.
        /// </summary>
        public static float Glow(float peak, float seconds, float litAt) =>
            peak * Pulse(seconds) * Onset(seconds - litAt);
    }
}
