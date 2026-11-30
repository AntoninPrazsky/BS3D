using Microsoft.Xna.Framework;
using System;

namespace BS3D.Effects
{
    /// <summary>
    /// <b>The Prism as a moment</b> (#1273): the figures of a rainbow ball's impact, as pure functions of how long ago it
    /// landed, kept apart from the session's state (<see cref="PrismStaging"/>) so the tests can ask the very curves the game
    /// plays and step them at any frame rate. The owner's ruling (2026-11-30): an effect like the Cut's, in the rainbow's
    /// colours, plasma at the impact.
    /// <para>
    /// <b>The press and the flight are the Cut's own curves</b> (<see cref="CutBeats.Charge"/>, <see cref="CutBeats.FovScale"/>),
    /// on the wall clock: the press plays the Cut's charge sound for now, by the owner's word, and that sound tops out at
    /// <see cref="CutBeats.CHARGE_SECONDS"/>, so the rays' flare, the pad's click and the sound land on one beat only while
    /// the two share the curve. <b>The impact is the world's</b>, on the blasts' clock (#389), and nothing of it slows the
    /// world (#1046).
    /// </para>
    /// <para>
    /// The impact's picture is <c>Blasts</c>' third style (<c>Blast.fx</c> on both paths). Its lifetimes are here so the tests
    /// can hold them; the two <c>Blast.fx</c> files carry the same values under the names in each remark, and a test reads
    /// them back (they cannot be handed over as uniforms without a fourth vector per blast).
    /// </para>
    /// </summary>
    internal static class PrismBeats
    {
        /// <summary>
        /// How big an impact's result is, 0 to 1, from the balls the landing let go: the release rumble's own logarithm
        /// (<see cref="LandingRumble.Size"/>, #810), as a cut's is (<see cref="CutBeats.Size"/>), so the burst, the camera's
        /// heave and the hand grow along one curve. 0 for a rainbow ball that completed nothing, which still bursts.
        /// </summary>
        public static float Size(int released) => LandingRumble.Size(released);

        /// <summary>The burst's flash, simulated seconds (Blast.fx <c>PRISM_FLASH_SECONDS</c>): white, cubed as it fades, so
        /// the one part wide enough to hide the field is gone almost at once.</summary>
        public const float FLASH_SECONDS = 0.28f;

        /// <summary>The plasma's whole life, simulated seconds (Blast.fx <c>PRISM_PLASMA_SECONDS</c>): it blooms out, its
        /// filaments turn through the spectrum, and it tears into rags as it thins.</summary>
        public const float PLASMA_SECONDS = 1.1f;

        /// <summary>A mote's mean life, simulated seconds (Blast.fx <c>PRISM_SPARK_SECONDS</c>), jittered per mote between
        /// <see cref="SPARK_LIFE_LEAST"/> and <see cref="SPARK_LIFE_MOST"/> of it.</summary>
        public const float SPARK_SECONDS = 0.95f;
        public const float SPARK_LIFE_LEAST = 0.55f;
        public const float SPARK_LIFE_MOST = 1.45f;

        /// <summary>The burst's light on the balls round it, simulated seconds (Blasts' <c>SceneLights</c> slot; a bomb's
        /// is 0.45, a blade's 1.0).</summary>
        public const float LIGHT_SECONDS = 0.8f;

        /// <summary>How long a burst holds its slot in the blasts' buffer: past the plasma and the longest mote
        /// (<see cref="SPARK_SECONDS"/> × <see cref="SPARK_LIFE_MOST"/> = 1.38 s).</summary>
        public const float LIFE_SECONDS = 1.45f;

        /// <summary>
        /// How strong the burst's light is <paramref name="age"/> simulated seconds after the impact, as a multiple of its
        /// colour: never under half for a rainbow ball that completed nothing (the landing itself is the event), full for a
        /// full-size one, thinning as the square of what is left of it, the ceiling flash's rule and the blade's.
        /// </summary>
        public static float LightStrength(float age, float size)
        {
            if (age < 0f || age >= LIGHT_SECONDS) return 0f;
            float left = 1f - age / LIGHT_SECONDS;
            return (0.5f + 0.5f * Math.Clamp(size, 0f, 1f)) * left * left;
        }

        //How bright the light is at full strength (linear radiance, well over 1 for the blasts' reason: a point light's term
        //is cut by the square of the distance and by N·L), how many times it turns through the spectrum over its life, and
        //how much white is left in it: a fully saturated light leaves a ball of the opposite hue black
        private const float LIGHT_RADIANCE = 5.5f;
        private const float LIGHT_TURNS = 1.25f;
        private const float LIGHT_WHITE = 0.3f;

        /// <summary>
        /// The burst's light <paramref name="age"/> simulated seconds after the impact, at full strength (linear radiance):
        /// it turns through the spectrum as it fades, so the balls round the impact are washed in the rainbow's colours one
        /// after another, with enough white in it that a ball of any colour is lit by every hue.
        /// </summary>
        public static Vector3 LightColour(float age)
        {
            float turn = Math.Clamp(age / LIGHT_SECONDS, 0f, 1f) * LIGHT_TURNS;
            return Vector3.Lerp(Spectrum(turn), Vector3.One, LIGHT_WHITE) * LIGHT_RADIANCE;
        }

        /// <summary>A fully saturated hue round the wheel, <paramref name="hue"/> 0 to 1 and wrapping: Blast.fx's
        /// <c>Spectrum</c>, red at 0 through yellow, green, cyan, blue and magenta back to red.</summary>
        public static Vector3 Spectrum(float hue)
        {
            hue -= MathF.Floor(hue);
            return new Vector3(Channel(hue), Channel(hue + 2f / 3f), Channel(hue + 1f / 3f));
        }

        private static float Channel(float h)
        {
            h -= MathF.Floor(h);
            return Math.Clamp(MathF.Abs(h * 6f - 3f) - 1f, 0f, 1f);
        }
    }
}
