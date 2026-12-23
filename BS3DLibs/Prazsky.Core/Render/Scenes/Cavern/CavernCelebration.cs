using Microsoft.Xna.Framework;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The cavern's celebration of a won level (#1402): what the crystals and the beams between them do at a second of the
    /// show, as pure functions of that second, so the tests hold it without a window and <see cref="CavernBackdrop"/> only
    /// draws what they answer. <b>The impulse</b> (<see cref="IMPULSE_SECONDS"/>): every cluster flares, and with it the light
    /// it throws on the hall. <b>The peak</b>: beams of white light shoot along the shore from crystal to crystal
    /// (<see cref="CavernBeams"/>), each opening into its spectrum once it stands, while the crystals settle to a held glow.
    /// <b>The way back</b> (<see cref="FADE_SECONDS"/>): beams and crystals ease to rest together.
    /// <para>
    /// Every function is at rest at 0 and again at <see cref="Length"/> and moves in between without a step
    /// (<c>CavernCelebrationTests</c>), so nothing has to be put back when a show is stopped in the middle.
    /// </para>
    /// </summary>
    internal static class CavernCelebration
    {
        /// <summary>The impulse: how long the crystals take to flare.</summary>
        public const float IMPULSE_SECONDS = 0.35f;

        //How far the flare falls back from the impulse's height, and how long it takes: held above rest for as long as the
        //beams stand, because they come out of these crystals
        internal const float FLARE_HELD = 0.5f;
        private const float SETTLE_SECONDS = 1.4f;

        /// <summary>When everything begins to go down, and how long the way back takes.</summary>
        public const float FADE_FROM = 4.2f, FADE_SECONDS = 3.2f;

        /// <summary>When the first beam leaves its crystal, and by when the last has: they do not all leave at once.</summary>
        public const float BEAMS_FROM = 0.16f, BEAMS_LAST = 0.75f;

        /// <summary>How long a beam takes to reach the next crystal, and then to open into its spectrum. Both are
        /// <c>Cavern.fx</c>'s too, which works each beam out from the second it leaves.</summary>
        public const float BEAM_SHOOT_SECONDS = 0.45f, BEAM_SPLIT_SECONDS = 1.1f;

        /// <summary>The whole show.</summary>
        public static float Length => FADE_FROM + FADE_SECONDS;

        /// <summary>
        /// How far the crystals are from their own breath (0, at rest) towards the flare (1): the one figure both halves of the
        /// pulse take, <c>CrystalPulse</c> in <c>Cavern.fx</c> for the prisms and <see cref="CavernBackdrop"/>'s for the light
        /// they throw.
        /// </summary>
        public static float Flare(float s) => Ease(s / IMPULSE_SECONDS)
            * MathHelper.Lerp(1f, FLARE_HELD, Ease((s - IMPULSE_SECONDS) / SETTLE_SECONDS)) * Rest(s);

        /// <summary>The strength of every beam together, over each one's own shooting out: whole by the time the first leaves.</summary>
        public static float Beams(float s) => Ease(s / BEAMS_FROM) * Rest(s);

        //1 until the way back, then down to 0
        private static float Rest(float s) => 1f - Ease((s - FADE_FROM) / FADE_SECONDS);

        //A smoothstep that clamps: at rest at both ends, which is what keeps every light here from stepping
        private static float Ease(float t) => MathHelper.SmoothStep(0f, 1f, t);
    }
}
