using Microsoft.Xna.Framework;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The cavern's celebration of a won level (#1402): what the crystals, the beams between them, the swarm and the glowworms do
    /// at a second of the show, as pure functions of that second, so the tests hold it without a window and
    /// <see cref="CavernBackdrop"/> only draws what they answer. <b>The impulse</b> (<see cref="IMPULSE_SECONDS"/>): every
    /// cluster flares, and with it the light it throws on the hall; fireflies burst from round the crystals and out of the
    /// cracks at the wall's foot (<see cref="CavernSwarm"/>). <b>The peak</b>: beams of white light shoot along the shore from
    /// crystal to crystal (<see cref="CavernBeams"/>), each opening into its spectrum once it stands, while the crystals settle to
    /// a held glow and the swarm climbs. <b>The way back</b>: beams and crystals ease to rest together (<see cref="FADE_SECONDS"/>),
    /// and after them the swarm, whose lights reach the vault one by one, slow down and go out among the glowworms.
    /// <para>
    /// <b>Two lenses watch</b>: the one beside the gun looks at the shore, where the beams stand, and the result page looks over
    /// the lake for as long as they burn and then up at the vault, where the swarm settles (<c>OpeningLook</c>).
    /// </para>
    /// <para>
    /// Every function is at rest at 0 and again at <see cref="Length"/> and moves in between without a step
    /// (<c>CavernCelebrationTests</c>), so nothing has to be put back when a show is stopped in the middle.
    /// </para>
    /// </summary>
    internal readonly struct CavernCelebration
    {
        private readonly bool _grand;

        /// <summary>The show of one win: a finished chapter's (<paramref name="grand"/>) is held <see cref="WAVE_SECONDS"/>
        /// longer, with more beams and a second wave of the swarm.</summary>
        public CavernCelebration(bool grand) => _grand = grand;

        /// <summary>The impulse: how long the crystals take to flare.</summary>
        public const float IMPULSE_SECONDS = 0.35f;

        /// <summary>How long after the first impulse a finished chapter's second one comes, and with it its second wave of
        /// fireflies: they reach the vault while the page still looks at it.</summary>
        public const float WAVE_SECONDS = 3f;

        //How far the flare falls back from the impulse's height, and how long it takes: held above rest for as long as the
        //beams stand, because they come out of these crystals
        internal const float FLARE_HELD = 0.5f;
        private const float SETTLE_SECONDS = 1.4f;

        //A finished chapter's second flare: under the first, which had a dark cave to rise out of
        private const float SECOND_FLARE = 0.85f;

        /// <summary>When an ordinary show's beams begin to go down: held until the result page's look over the lake, which begins 1.65 s
        /// into the show after a win, has had them for its whole wait (<c>OpeningLook.LAKE_WAIT</c>), so they go out as it rises.</summary>
        internal const float FADE_FROM = 5.8f;

        /// <summary>How long the crystals and the beams take back to rest.</summary>
        public const float FADE_SECONDS = 3.2f;

        /// <summary>When the first beam leaves its crystal, and by when the last has: they do not all leave at once. A finished
        /// chapter's further beams leave after these, by <see cref="GRAND_BEAMS_LAST"/>.</summary>
        public const float BEAMS_FROM = 0.16f, BEAMS_LAST = 0.75f, GRAND_BEAMS_LAST = 1.4f;

        /// <summary>How long a beam takes to reach the next crystal, and how long to open into its spectrum, which begins on the way. Both are
        /// <c>Cavern.fx</c>'s too, which works each beam out from the second it leaves.</summary>
        public const float BEAM_SHOOT_SECONDS = 0.45f, BEAM_SPLIT_SECONDS = 1.1f;

        /// <summary>When the first firefly of a wave leaves, after the wave's impulse, and by when the last has.</summary>
        public const float SWARM_FROM = 0.12f, SWARM_LAST = 2.2f;

        /// <summary>How long a firefly climbs, and how long it then takes to go out among the glowworms: each has its own.</summary>
        public const float FLIGHT_SHORTEST = 4.6f, FLIGHT_LONGEST = 7f, REST_SHORTEST = 1.2f, REST_LONGEST = 3f;

        //How bright the glowworms are at the peak, against 1 at rest; how long they take to come up, and to go back down; and how many
        //breaths they take in the show over the ones they would have. ⚠ Whole: their breath is a turn, and only a whole number
        //of turns ends where it began
        internal const float WORMS_ROUSED = 1.9f;
        private const float WORMS_RISE_SECONDS = 1.6f, WORMS_FADE_SECONDS = 4f;
        private const int WORMS_EXTRA_BREATHS = 4;

        /// <summary>When the beams and the crystals begin to go down.</summary>
        public float FadeFrom => FADE_FROM + (_grand ? WAVE_SECONDS : 0f);

        /// <summary>When the beams are gone and the crystals back on their own breath: from here the show is the swarm's.</summary>
        public float LightsEnd => FadeFrom + FADE_SECONDS;

        /// <summary>The whole show: until the last firefly there can be has gone out.</summary>
        public float Length => (_grand ? WAVE_SECONDS : 0f) + SWARM_LAST + FLIGHT_LONGEST + REST_LONGEST;

        /// <summary>
        /// How far the crystals are from their own breath (0, at rest) towards the flare (1): the one figure both halves of the
        /// pulse take, <c>CrystalPulse</c> in <c>Cavern.fx</c> for the prisms and <see cref="CavernBackdrop"/>'s for the light
        /// they throw.
        /// </summary>
        public float Flare(float s)
        {
            float held = Ease(s / IMPULSE_SECONDS) * MathHelper.Lerp(1f, FLARE_HELD, Settled(s));
            if (_grand) held = MathHelper.Lerp(held, SECOND_FLARE, Ease((s - WAVE_SECONDS) / IMPULSE_SECONDS) * (1f - Settled(s - WAVE_SECONDS)));
            return held * Rest(s);
        }

        /// <summary>The strength of every beam together, over each one's own shooting out: whole by the time the first leaves.</summary>
        public float Beams(float s) => Ease(s / BEAMS_FROM) * Rest(s);

        /// <summary>How bright the glowworms on the vault are, 1 at rest: roused at the impulse, and calm again as the last of the
        /// swarm goes out among them.</summary>
        public float Worms(float s) => MathHelper.Lerp(1f, WORMS_ROUSED,
            Ease(s / WORMS_RISE_SECONDS) * (1f - Ease((s - (Length - WORMS_FADE_SECONDS)) / WORMS_FADE_SECONDS)));

        /// <summary>How far on in their breath the glowworms are, radians: they breathe faster through the show, and a whole number
        /// of breaths faster, so their light is where it would have been when it ends.</summary>
        public float WormsTurn(float s) => MathHelper.TwoPi * WORMS_EXTRA_BREATHS * Ease(s / Length);

        //How far the flare has settled from an impulse at 0 to where it is held
        private static float Settled(float s) => Ease((s - IMPULSE_SECONDS) / SETTLE_SECONDS);

        //1 until the way back, then down to 0
        private float Rest(float s) => 1f - Ease((s - FadeFrom) / FADE_SECONDS);

        //A smoothstep that clamps: at rest at both ends, which is what keeps every light here from stepping
        private static float Ease(float t) => MathHelper.SmoothStep(0f, 1f, t);
    }
}
