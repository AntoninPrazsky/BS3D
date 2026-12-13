using System;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>The line's alarm</b> (#1357): while the cluster is under the line and the rescue window runs (#1334), the frame's edges
    /// (<see cref="PlayHud"/>) and the keyboard's (<see cref="Lighting.KeyLightModel"/>) swell red, slowly, like a siren, so a player
    /// who aims high with the sound off still sees at once that something is wrong, and sees it end when the cluster is saved. This
    /// is the one clock both are read off: pure, so the tests hold it without a session.
    /// <para>
    /// The owner's ask of 2026-12-12: the cutting sound is the one thing that says it today, and a player who aims high, does not
    /// look at the side cut and has the sound off does not know. Red at the screen's edges and on the keyboard, "rather analogue,
    /// like a siren", not too distracting, not blinking too much.
    /// </para>
    /// <para>
    /// <b>It stands where the cutting sound does</b>: the session holds it on every frame it holds the sound
    /// (<c>GameplayScreen.HoldLineDanger</c>), the wait for a shot in the air and a world held still under the glance at the barrel
    /// (#1358) included, and it eases out on the first frame nobody holds it: the cluster cut free, the level decided (the loss
    /// has its own red), or a takeover the world runs on through, where the window is not asked.
    /// </para>
    /// <para>
    /// <b>Eased in, out at once.</b> Every crossing opens a window, a short swing that saves itself included, so the alarm comes in
    /// over <see cref="RISE_SECONDS"/> along a smoothstep and a brief touch is a faint breath, not a flash; it goes in
    /// <see cref="FALL_SECONDS"/>, which is the moment the player is told the cluster is saved.
    /// </para>
    /// <para>
    /// <b>A swell, not a blink</b>: a raised cosine of <see cref="SWELL_SECONDS"/> between <see cref="SWELL_LOW"/> and full, begun at
    /// its trough, so the first thing seen is the red coming in. Under one swell a second, far under the three flashes a second that
    /// photosensitivity rules out, and never dark while the window runs, so it reads as a state and not as a strobe.
    /// </para>
    /// </summary>
    internal sealed class LineAlarm
    {
        /// <summary>How long the alarm takes to come in, in seconds, along a smoothstep.</summary>
        internal const float RISE_SECONDS = 0.6f;

        /// <summary>How long it takes to go once nothing holds it, in seconds, straight down.</summary>
        internal const float FALL_SECONDS = 0.3f;

        /// <summary>One swell, trough to trough, in seconds.</summary>
        internal const float SWELL_SECONDS = 1.4f;

        /// <summary>The swell's trough, as a share of its crest.</summary>
        internal const float SWELL_LOW = 0.35f;

        //How far in it is, 0 to 1 linear, and the swell's own clock since it last came in from nothing
        private float _ramp;
        private float _seconds;

        /// <summary>How far in the alarm is, 0 to 1, along the smoothstep: what a brief touch keeps faint.</summary>
        internal float Level => _ramp * _ramp * (3f - 2f * _ramp);

        /// <summary>Where the swell stands, 0 at its trough to 1 at its crest.</summary>
        internal float Swell => 0.5f - 0.5f * MathF.Cos(MathF.Tau * _seconds / SWELL_SECONDS);

        /// <summary>The red's strength now, 0 to 1: <see cref="Level"/> times the swell between <see cref="SWELL_LOW"/> and full.</summary>
        internal float Glow => Level * (SWELL_LOW + (1f - SWELL_LOW) * Swell);

        /// <summary>
        /// One frame of <paramref name="elapsed"/> seconds, <paramref name="held"/> when the session held the line's danger this frame.
        /// </summary>
        internal void Update(float elapsed, bool held)
        {
            _ramp = held
                ? MathF.Min(1f, _ramp + elapsed / RISE_SECONDS)
                : MathF.Max(0f, _ramp - elapsed / FALL_SECONDS);

            _seconds = _ramp > 0f ? _seconds + elapsed : 0f;
        }

        /// <summary>A level is starting, or the session is gone: dark at once.</summary>
        internal void Reset() => _ramp = _seconds = 0f;
    }
}
