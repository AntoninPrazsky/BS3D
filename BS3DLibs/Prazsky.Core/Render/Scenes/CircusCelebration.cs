using Microsoft.Xna.Framework;
using System;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The big top's celebration of a won level (#1401): what every light of the tent does at a second of the show, as pure
    /// functions of that second, so the tests hold the whole of it without a window and <see cref="CircusBackdrop"/> only
    /// draws what they answer. In three beats, the owner's:
    /// <para>
    /// <b>The impulse</b> (<see cref="IMPULSE_SECONDS"/>): the house lights, the bulbs and the lights round the ring drop to
    /// about a quarter and the five spots swing together over the tub, all in one warm gold. <b>The peak</b>, in rounds of
    /// <see cref="ROUND_SECONDS"/>: the spots open and cross over the island in gold, magenta and turquoise, a wave of light
    /// runs down the strings of bulbs from the crown and on round the tent, and a pulse runs round the ring in the same
    /// step. <b>The way back</b> (<see cref="FADE_SECONDS"/>): everything eases to rest, the spots slowing as they go.
    /// </para>
    /// <para>
    /// With the lights go two kinds of particles, <see cref="CircusShowParticles"/>'s, whose times are here too: <b>confetti</b> let go
    /// from the crown each time the spots take new colours, and <b>jets of cold sparks</b> round the edge of the tub as each of the first two rounds begins.
    /// The paper falls slowly and outlasts the lights: the show ends (<see cref="Length"/>) with the last piece, over a tent
    /// already back at rest (<see cref="LightsEnd"/>).
    /// </para>
    /// <para>
    /// <b>TWO rounds, one for each lens that watches.</b> The show begins about a second and a half before the result page
    /// (<c>GameplayScreen.SCENE_SHOW_LEAD</c>): the first round is seen from beside the gun, whose frame holds the tub, the far
    /// seats and the lower half of the strings and never the crown; the second begins as the page's look up brings the crown
    /// into the frame, so its wave is seen from where it starts. One round would have run down the strings before anybody
    /// looked at them. <b>A finished chapter takes a third</b> (<see cref="GRAND_ROUNDS"/>), with more confetti and the jets once more.
    /// </para>
    /// <para>
    /// Every function is at its resting value at 0 and from <see cref="LightsEnd"/> on, and moves in between without a step
    /// (<c>CelebrationTests</c>), so the way back needs no pose handed over: <see cref="SpotWeight"/> blends the show's
    /// aim out over the resting one, which has gone on turning on the wall clock underneath.
    /// </para>
    /// </summary>
    internal readonly struct CircusCelebration
    {
        /// <summary>The show of one win: a finished chapter's (<paramref name="grand"/>) has <see cref="GRAND_ROUNDS"/> rounds.</summary>
        public CircusCelebration(bool grand) => Rounds = grand ? GRAND_ROUNDS : ROUNDS;

        /// <summary>How many rounds this show's peak has.</summary>
        public int Rounds { get; }

        /// <summary>The impulse: the dim, and the spots gathered over the tub.</summary>
        public const float IMPULSE_SECONDS = 0.5f;

        //Within the impulse: how long the lights take to go down, and the spots to swing over the tub. The rest of it is held.
        private const float DIM_SECONDS = 0.2f;
        private const float GATHER_SECONDS = 0.36f;

        /// <summary>One round of the peak: the wave down the strings, its turn round the tent, and <see cref="BEATS"/> beats of the ring's pulse.</summary>
        public const float ROUND_SECONDS = 3f;

        /// <summary>How many rounds the peak has, and after a finished chapter (the class remarks say why).</summary>
        public const int ROUNDS = 2, GRAND_ROUNDS = 3;

        /// <summary>The way back to rest.</summary>
        public const float FADE_SECONDS = 3.2f;

        /// <summary>When the peak ends and the way back begins.</summary>
        public float FadeFrom => IMPULSE_SECONDS + Rounds * ROUND_SECONDS;

        /// <summary>When every light is back at rest. What is left of the show from here is paper in the air.</summary>
        public float LightsEnd => FadeFrom + FADE_SECONDS;

        /// <summary>The whole show: until the last piece of confetti let go in the last round has faded.</summary>
        public float Length => ConfettiFrom(Rounds - 1) + CONFETTI_PUFF_SECONDS + CONFETTI_LIFE_SECONDS;

        //--- The particles (CircusShowParticles) -------------------------------------------------------------------

        /// <summary>How long the crown goes on letting confetti go in one puff, most of it at once.</summary>
        public const float CONFETTI_PUFF_SECONDS = 1.6f;

        /// <summary>The longest a piece is in the air: most reach the tub or the ring first.</summary>
        public const float CONFETTI_LIFE_SECONDS = 10.5f;

        /// <summary>When the crown lets go round <paramref name="round"/>'s confetti: as the spots open, and as they take their next colours.</summary>
        public static float ConfettiFrom(int round) => IMPULSE_SECONDS + round * ROUND_SECONDS;

        /// <summary>How long a jet of cold sparks burns, and how long the longest-lived spark lives past the moment it left.</summary>
        public const float JET_SECONDS = 1.8f, SPARK_LIFE_SECONDS = 1.05f;

        /// <summary>How many times the jets fire in a show: as each of the first two rounds begins, and as a finished chapter's peak ends.</summary>
        public const int JET_BURSTS = 2, GRAND_JET_BURSTS = 3;

        /// <summary>How many times they fire in this one.</summary>
        public int JetBursts => Rounds > ROUNDS ? GRAND_JET_BURSTS : JET_BURSTS;

        /// <summary>
        /// When the jets fire for the <paramref name="burst"/>th time: a breath after a round's confetti. The first burst is watched from
        /// beside the gun, and half of it is gone by the time the result page is up; the second is the page's, whose look keeps the
        /// tub's rim in the frame (<c>OpeningLook</c>): with one burst alone the owner found the sparks "hardly seen". A finished
        /// chapter's third comes as its last round ends, when the lens is on its way back down to the tub.
        /// </summary>
        public static float JetsFrom(int burst) => burst < ROUNDS
            ? IMPULSE_SECONDS + burst * ROUND_SECONDS + 0.15f
            : IMPULSE_SECONDS + GRAND_ROUNDS * ROUND_SECONDS - 0.4f;

        //How low each light goes at the impulse, and where it stands through the peak: the house stays down under the coloured
        //beams and the bulbs under their own wave, because a wave is read by what is dark round it, and the sum of everything at
        //once would burn the tent out
        internal const float HOUSE_DIM = 0.24f, HOUSE_PEAK = 0.50f;
        internal const float RIG_DIM = 0.30f, RIG_PEAK = 0.60f;
        internal const float BULB_DIM = 0.22f, BULB_PEAK = 0.16f;
        internal const float FOOTLIGHT_DIM = 0.25f, FOOTLIGHT_PEAK = 0.45f;

        //The opened beams go the other way, over their resting strength, and are what the peak is made of. ⚠ Not the gathered
        //ones: the lens beside the gun stands among them, and a gathered beam at its full strength is a pale fog over the
        //whole frame, in which there is no dark left to see. Their light is on the stone.
        internal const float BEAM_GATHERED = 0.5f, BEAM_PEAK = 1.9f;

        //How long the lights take from the impulse's dim up to where they stand through the peak
        private const float RISE_SECONDS = 0.6f;

        /// <summary>
        /// A light's level at <paramref name="s"/>, 1 at rest: down to <paramref name="dim"/> with the impulse, up to
        /// <paramref name="peak"/> as the spots open, and back to 1 over the way back.
        /// </summary>
        private float Level(float s, float dim, float peak)
        {
            float level = MathHelper.Lerp(1f, dim, Ease(s / DIM_SECONDS));
            level = MathHelper.Lerp(level, peak, Ease((s - IMPULSE_SECONDS) / RISE_SECONDS));
            return MathHelper.Lerp(level, 1f, Ease((s - FadeFrom) / FADE_SECONDS));
        }

        /// <summary>The house light on the canvas, the seats and the haze, 1 at rest.</summary>
        public float House(float s) => Level(s, HOUSE_DIM, HOUSE_PEAK);

        //The wash's level over the resting light's own luminance, and how much of it is left white, so the canvas keeps its two colours
        private const float WASH_LEVEL = 1.9f, WASH_WHITE = 0.2f;

        //How long one colour of the wash takes to give way to the next
        private const float WASH_TURN_SECONDS = 1.2f;

        /// <summary>
        /// The house light (or the haze it lights), <paramref name="resting"/> at rest, where the pass draws no beams (Low): coloured through the peak, one of the three colours easing into the
        /// next, for the beams are what colours the air there, and without them the peak was only the dark of the impulse going
        /// on with the bulbs in it. Dimmed by <see cref="House"/> through the impulse, as with beams. The colour is the light's own
        /// and not a tint over the resting one, whose warm yellow made mud of the turquoise.
        /// </summary>
        public Vector3 HouseWash(Vector3 resting, float s)
        {
            float weight = Ease((s - IMPULSE_SECONDS) / RISE_SECONDS) * (1f - Ease((s - FadeFrom) / FADE_SECONDS));
            Vector3 house = resting * House(s);
            if (weight <= 0f) return house;

            //Gold and magenta before half the peak is gone, turquoise for the rest of it, and from there to rest: the three go round
            //once however long the peak is, since turquoise on its way back to gold was a swamp green
            float peak = Rounds * ROUND_SECONDS;
            Vector3 wash = Vector3.Lerp(PALETTE[0], PALETTE[1], Ease((s - IMPULSE_SECONDS - peak * 0.1f) / WASH_TURN_SECONDS));
            wash = Vector3.Lerp(wash, PALETTE[2], Ease((s - IMPULSE_SECONDS - peak * 0.45f) / WASH_TURN_SECONDS));
            wash = Vector3.Lerp(wash, Vector3.One, WASH_WHITE);

            float luminance = Vector3.Dot(resting, new Vector3(0.2126f, 0.7152f, 0.0722f));
            return Vector3.Lerp(house, wash * (luminance * WASH_LEVEL), weight);
        }

        /// <summary>The scene's light rig on the island, the gun and the balls, 1 at rest. Not as low as the house: the island is what the spots gather on.</summary>
        public float Rig(float s) => Level(s, RIG_DIM, RIG_PEAK);

        /// <summary>How strongly the dust shows the spots' beams, 1 at rest.</summary>
        public float Beams(float s) => Level(s, BEAM_GATHERED, BEAM_PEAK);

        /// <summary>The strings of bulbs, before the wave that runs down them, 1 at rest.</summary>
        public float Bulbs(float s) => Level(s, BULB_DIM, BULB_PEAK);

        /// <summary>The four footlights, before the ring's pulse, 1 at rest.</summary>
        public float Footlights(float s) => Level(s, FOOTLIGHT_DIM, FOOTLIGHT_PEAK);

        //--- The wave in the strings ------------------------------------------------------------------------------

        //How long the wave takes from the crown to the wall, how far short of the crown it starts (so the first bulb comes on
        //rather than jumping), and how far past the wall it runs on for its tail to follow it out. The turn round the tent
        //begins as the wave reaches the wall and makes one whole turn by the round's end.
        private const float DOWN_SECONDS = 1.1f;
        private const float DOWN_FROM = -0.25f;
        private const float DOWN_REACH = 2.3f;
        private const float TURN_SECONDS = ROUND_SECONDS - DOWN_SECONDS;

        //How much light the wave adds to a bulb at its head, over the bulb's resting light
        internal const float DOWN_GAIN = 2.0f;
        internal const float TURN_GAIN = 1.7f;

        /// <summary>
        /// The wave in the strings at <paramref name="s"/>, as <c>Circus.fx</c>'s <c>BulbChase</c> takes it: how far down the
        /// strings its head has run (0 the crown, 1 the wall), the turn's phase round the tent in turns, and how strong each
        /// of the two is; both strengths 0 with no wave on.
        /// </summary>
        public Vector4 Chase(float s)
        {
            float into = s - IMPULSE_SECONDS;
            if (into <= 0f || s >= FadeFrom) return Vector4.Zero;

            //Both strengths are 0 at a round's two ends, so a round ends dark and the next one starts from the crown
            float round = MathF.Min(MathF.Floor(into / ROUND_SECONDS), Rounds - 1);
            float at = into - round * ROUND_SECONDS;

            float front = MathF.Min(MathHelper.Lerp(DOWN_FROM, 1f, at / DOWN_SECONDS), DOWN_REACH);
            float down = 1f - Ease((front - 1f) / (DOWN_REACH - 1f));
            float turn = MathHelper.Clamp((at - DOWN_SECONDS) / TURN_SECONDS, 0f, 1f);
            float around = Ease(turn / 0.15f) * (1f - Ease((turn - 0.7f) / 0.3f));

            return new Vector4(front, turn, DOWN_GAIN * down, TURN_GAIN * around);
        }

        //--- The pulse round the ring -----------------------------------------------------------------------------

        /// <summary>How many lights run round the ring at once. Whole, or the pattern does not meet itself where the bearing wraps. Matched by <c>RING_LOBES</c> in <c>Circus.fx</c>.</summary>
        public const int RING_LOBES = 3;

        /// <summary>How many of the ring's lights pass a point in a round: the pulse is in step with the wave above it.</summary>
        private const int BEATS = 4;

        /// <summary>The pulse's phase at <paramref name="s"/>, radians: <see cref="RingPulse"/>'s.</summary>
        public static float RingPhase(float s) => MathF.Max(s - IMPULSE_SECONDS, 0f) * MathHelper.TwoPi * BEATS / ROUND_SECONDS;

        /// <summary>How strong the pulse is, 0 at rest to 1 through the peak.</summary>
        public float RingStrength(float s) =>
            Ease((s - IMPULSE_SECONDS) / 0.4f) * (1f - Ease((s - FadeFrom) / (FADE_SECONDS * 0.75f)));

        /// <summary>The pulse at a <paramref name="bearing"/>, 0 to 1: <c>RingPulse</c> in <c>Circus.fx</c>, for the four footlights that are real lights.</summary>
        public float RingPulse(float bearing, float s)
        {
            float lobe = 0.5f + 0.5f * MathF.Cos(bearing * RING_LOBES - RingPhase(s));
            return RingStrength(s) * lobe * lobe * lobe;
        }

        //--- The spots --------------------------------------------------------------------------------------------

        //Where the gathered beams come down, out from the middle on the side ACROSS from their lamp: they cross high over the
        //tub, about where the cluster hung, and land on the stone past the drain's mouth (ArenaIsland.FUNNEL_TOP_RADIUS), five
        //pools round it. Aimed at the middle itself they went down the drain and lit nothing but the funnel's glass
        internal const float GATHER_RADIUS = ArenaIsland.FUNNEL_TOP_RADIUS + 3f;

        //How far out the opened beams come down: the island's three on its cap, nearer the rim, and the roving two up in the seats
        internal const float OPEN_ISLAND = 21f, OPEN_ROVING = 66f;

        //How long the beams take to open, and how far each then swings to either side of straight across, once a round
        private const float OPEN_SECONDS = 0.9f;

        //And to take their own colours: sooner, or the beams were half open and still one pale fog
        private const float COLOUR_SECONDS = 0.45f;
        private const float SWING_ISLAND = 0.85f, SWING_ROVING = 1.15f;

        //Five beams on one spot add up, so each gives less while they are gathered; opened, each is about what it is at rest
        internal const float GATHER_SHARE = 0.55f;
        internal const float OPEN_SHARE_ISLAND = 1.25f, OPEN_SHARE_ROVING = 0.95f;

        /// <summary>The one colour the gathered spots take: a warm gold, near white.</summary>
        internal static readonly Vector3 GATHER_TINT = new(1.00f, 0.80f, 0.46f);

        //Gold, magenta and turquoise. Each has a channel near nothing, or the tonemap brings all three up to white in the
        //lenses and the thick of a beam (the fireworks' lesson, #612)
        private static readonly Vector3[] PALETTE =
        {
            new(1.00f, 0.62f, 0.10f),
            new(1.00f, 0.08f, 0.52f),
            new(0.06f, 0.82f, 0.78f),
        };

        //How long the change of colours between two rounds takes, and how far the spots go down in the middle of it
        private const float DEAL_SECONDS = 0.8f, DEAL_DIP = 0.75f;

        /// <summary>How far spot aim and colour are the show's, 0 at rest to 1 from the gathering until the way back.</summary>
        public float SpotWeight(float s) => Ease(s / GATHER_SECONDS) * (1f - Ease((s - FadeFrom) / FADE_SECONDS));

        /// <summary>
        /// What spot <paramref name="i"/> does in the show at <paramref name="s"/>: the bearing its beam comes down at measured
        /// from straight across the tub from its lamp (radians), how far out from the middle, its colour, and its share of the
        /// spots' intensity. <see cref="SpotWeight"/> says how much of it the lamp takes.
        /// </summary>
        public void Spot(int i, float s, out float swing, out float radius, out Vector3 tint, out float share)
        {
            bool roving = i >= CircusBackdrop.POOL_COUNT;
            float open = Ease((s - IMPULSE_SECONDS) / OPEN_SECONDS);

            //The swing's clock: a turn a round, and slowing to a stop over the way back (the integral of a rate that eases
            //from 1 to 0), so the beams come to rest rather than being pulled off a moving swing
            float x = MathHelper.Clamp((s - FadeFrom) / FADE_SECONDS, 0f, 1f);
            float clock = Math.Clamp(s - IMPULSE_SECONDS, 0f, FadeFrom - IMPULSE_SECONDS) + FADE_SECONDS * (x - x * x * x + 0.5f * x * x * x * x);
            float angle = clock * MathHelper.TwoPi / ROUND_SECONDS;

            //Neighbours swing against each other, so the beams cross and open again rather than turning as one wheel
            swing = open * (roving ? SWING_ROVING : SWING_ISLAND) * MathF.Sin(angle) * (i % 2 == 0 ? 1f : -1f);
            radius = MathHelper.Lerp(GATHER_RADIUS, roving ? OPEN_ROVING : OPEN_ISLAND, open);

            //Each round deals the three colours one spot on, through a dip: two of these colours mixed are a dull pink or grey
            int deal = Math.Clamp((int)MathF.Round((s - IMPULSE_SECONDS) / ROUND_SECONDS), 1, Rounds - 1);
            float dealt = Ease((s - IMPULSE_SECONDS - deal * ROUND_SECONDS + DEAL_SECONDS * 0.5f) / DEAL_SECONDS);
            float dip = 1f - 4f * DEAL_DIP * dealt * (1f - dealt);
            Vector3 colour = Vector3.Lerp(PALETTE[(i + deal - 1) % PALETTE.Length], PALETTE[(i + deal) % PALETTE.Length], dealt);

            tint = Vector3.Lerp(GATHER_TINT, colour, Ease((s - IMPULSE_SECONDS) / COLOUR_SECONDS));
            share = MathHelper.Lerp(GATHER_SHARE, roving ? OPEN_SHARE_ROVING : OPEN_SHARE_ISLAND, open) * dip;
        }

        //A smoothstep that clamps: at rest at both ends, which is what keeps every light here from stepping
        private static float Ease(float t) => MathHelper.SmoothStep(0f, 1f, t);
    }
}
