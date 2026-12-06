using Microsoft.Xna.Framework;
using System;

namespace BS3D.Screens
{
    /// <summary>
    /// <b>How the result page celebrates a new best</b>, as pure functions of the page's clock so the tests hold them without a window
    /// (<c>NewBestCelebrationTests</c>) and <see cref="NewBestBanner"/> only draws them.
    /// <list type="bullet">
    /// <item><description><b>It strikes with a bounce</b> (<see cref="Scale"/>, #926): an under-damped spring from <see cref="BIRTH_FROM"/>
    /// of its size through about a <b>1.4 times overshoot</b> to rest, in about 0.6 s, so the badge is struck onto the page and not faded
    /// in.</description></item>
    /// <item><description><b>It is a gold badge</b> (#1307, the owner, 2026-12-05: the rainbow word with its black outline fought the rest of
    /// the page; calm it into a cleaner style, a badge in gold). Its metal is <see cref="Gold"/>, light at the top and deep at the foot with
    /// a bright line where the top edge turns, and a soft <see cref="Sheen"/> crosses it now and then. Gold is the stars' own colour of
    /// success, which the badge stands right under.</description></item>
    /// <item><description><b>Its sparkles are few, large and smooth</b> (#1307: the old ones were tiny, blinked, and read as least effort).
    /// A handful are thrown off the badge's rim as it lands (<see cref="Burst"/>), and then a glint at a time catches the light on its upper
    /// rim (<see cref="Glint"/>), rising and falling over <see cref="GLINT_LIFE"/> seconds, for as long as the page is up.</description></item>
    /// </list>
    /// Sparkles are placed in units of the badge's own height, from its centre, so they follow it at any resolution.
    /// </summary>
    internal static class NewBestCelebration
    {
        /// <summary>
        /// The gap, in seconds, between the last earned star settling and the badge striking. Short enough to read as the rating's
        /// last beat and long enough that the star's chime has rung before the badge's own begins.
        /// </summary>
        public const float STAR_GAP = 0.1f;

        /// <summary>Where the badge starts from, as a share of its size: near nothing, so it bursts in.</summary>
        public const float BIRTH_FROM = 0.1f;

        /// <summary>The spring's damping ratio: 0.28 overshoots a little over 40 % of the way travelled and rings once more, softly.</summary>
        public const float DAMPING = 0.28f;

        /// <summary>The spring's natural frequency, in hertz: the first peak lands about 0.2 s in.</summary>
        public const float SPRING_HERTZ = 2.6f;

        /// <summary>How long the badge takes to fade in at the start of the spring, so its first frame is not a hard-edged speck.</summary>
        public const float FADE_IN = 0.07f;

        /// <summary>The gold at the badge's top, its middle and its foot, as sRGB in 0 to 1 (not premultiplied).</summary>
        public static readonly Vector3 GOLD_TOP = new(1.00f, 0.90f, 0.60f);
        public static readonly Vector3 GOLD_MIDDLE = new(0.96f, 0.76f, 0.30f);
        public static readonly Vector3 GOLD_FOOT = new(0.76f, 0.52f, 0.14f);

        /// <summary>Where down the badge the gold is at its middle tone, as a share of its height.</summary>
        public const float GOLD_MIDDLE_AT = 0.48f;

        /// <summary>The bright line where the top edge turns: how far down it runs, how wide it is and how far towards white it goes.</summary>
        public const float RIM_LIGHT_AT = 0.15f, RIM_LIGHT_WIDTH = 0.06f, RIM_LIGHT_STRENGTH = 0.55f;

        /// <summary>The time between two crossings of the sheen, in seconds: now and then, calm.</summary>
        public const float SHEEN_PERIOD = 4.5f;

        /// <summary>How long one crossing takes.</summary>
        public const float SHEEN_SWEEP = 1.3f;

        /// <summary>The sheen's half width, as a share of the badge's width.</summary>
        public const float SHEEN_WIDTH = 0.12f;

        /// <summary>How bright the sheen is at its middle, as a share of the warm white it adds.</summary>
        public const float SHEEN_STRENGTH = 0.45f;

        /// <summary>How many sparkles the arrival throws: a handful, each large enough to be seen as what it is.</summary>
        public const int BURST_COUNT = 10;

        /// <summary>The longest any of the burst's sparkles lives, in seconds, delay included: the page may stop thinking about them after it.</summary>
        public const float BURST_END = 1.6f;

        /// <summary>How many glints take turns on the badge once the burst is over.</summary>
        public const int GLINT_COUNT = 4;

        /// <summary>How long one glint lasts, in seconds: long enough to rise and fall softly rather than blink.</summary>
        public const float GLINT_LIFE = 1.8f;

        /// <summary>When the glints begin, after the arrival: the burst has the badge to itself first.</summary>
        public const float GLINT_FROM = 1.0f;

        /// <summary>
        /// When the badge strikes, in seconds since the page opened: right after the last <i>earned</i> star settles, so the rating
        /// is read first and the new best is its last beat. <paramref name="lastStarLandsAt"/> is when that star lands and
        /// <paramref name="punchSeconds"/> how long it takes to seat.
        /// </summary>
        public static float Arrival(float lastStarLandsAt, float punchSeconds) =>
            lastStarLandsAt + punchSeconds * 0.55f + STAR_GAP;

        /// <summary>
        /// The badge's size at <paramref name="age"/> seconds after it struck, as a multiple of its resting size: zero before it strikes
        /// and one a little after the spring has rung out.
        /// </summary>
        public static float Scale(float age)
        {
            if (age < 0f) return 0f;

            //The step response of an under-damped spring: 0 at the start, up through 1 to its first peak, back under it, and still
            float omega = MathF.Tau * SPRING_HERTZ;
            float decay = DAMPING * omega;
            float damped = omega * MathF.Sqrt(1f - DAMPING * DAMPING);
            float response = 1f - MathF.Exp(-decay * age) * (MathF.Cos(damped * age) + DAMPING / MathF.Sqrt(1f - DAMPING * DAMPING) * MathF.Sin(damped * age));

            return BIRTH_FROM + (1f - BIRTH_FROM) * response;
        }

        /// <summary>The badge's opacity at <paramref name="age"/> (<see cref="Scale"/>'s own clock): a quick fade-in, then solid.</summary>
        public static float Alpha(float age) => age <= 0f ? 0f : MathF.Min(1f, age / FADE_IN);

        /// <summary>
        /// The badge's metal at <paramref name="down"/> of its height (0 at the top, 1 at the foot), as sRGB in 0 to 1, not premultiplied:
        /// <see cref="GOLD_TOP"/> through <see cref="GOLD_MIDDLE"/> to <see cref="GOLD_FOOT"/>, with the bright line where the top edge
        /// turns. A polished band reads as metal where one flat gold reads as a sticker.
        /// </summary>
        public static Vector3 Gold(float down)
        {
            down = Math.Clamp(down, 0f, 1f);
            Vector3 metal = down < GOLD_MIDDLE_AT
                ? Vector3.Lerp(GOLD_TOP, GOLD_MIDDLE, MathHelper.SmoothStep(0f, 1f, down / GOLD_MIDDLE_AT))
                : Vector3.Lerp(GOLD_MIDDLE, GOLD_FOOT, MathHelper.SmoothStep(0f, 1f, (down - GOLD_MIDDLE_AT) / (1f - GOLD_MIDDLE_AT)));

            float line = (down - RIM_LIGHT_AT) / RIM_LIGHT_WIDTH;
            return Vector3.Lerp(metal, Vector3.One, RIM_LIGHT_STRENGTH * MathF.Exp(-line * line));
        }

        /// <summary>
        /// How much warm white the sheen adds at <paramref name="across"/> of the badge's width (0 at its left end, 1 at its right) at the
        /// page's <paramref name="clock"/>: a soft band that crosses the badge in <see cref="SHEEN_SWEEP"/> seconds once every
        /// <see cref="SHEEN_PERIOD"/>, and nothing between.
        /// </summary>
        public static float Sheen(float across, float clock)
        {
            float into = clock % SHEEN_PERIOD / SHEEN_SWEEP;
            if (into > 1f) return 0f;

            //From a band's width off the left end to as far off the right, so it enters and leaves rather than appears
            float centre = -2f * SHEEN_WIDTH + into * (1f + 4f * SHEEN_WIDTH);
            float distance = (across - centre) / SHEEN_WIDTH;
            return SHEEN_STRENGTH * MathF.Exp(-distance * distance);
        }

        /// <summary>One sparkle: where it is, how big, how bright and how turned, all in units of the badge's height.</summary>
        /// <param name="X">Across, from the badge's centre, in heights.</param>
        /// <param name="Y">Down, from the badge's centre, in heights.</param>
        /// <param name="Size">How wide it is, in heights.</param>
        /// <param name="Spin">How far turned, in radians.</param>
        /// <param name="Strength">How bright, 0 for not there and up to 1.</param>
        internal readonly record struct Sparkle(float X, float Y, float Size, float Spin, float Strength);

        /// <summary>
        /// A point of the badge's outline and the way out of it there, in heights from its centre: <paramref name="along"/> 0 to 1 goes once
        /// round it, from the left end of the top edge to the right, down the right end, back along the foot and up the left end.
        /// <paramref name="aspect"/> is the badge's width over its height; its ends are half circles of half its height.
        /// </summary>
        internal static (Vector2 At, Vector2 Out) Rim(float along, float aspect)
        {
            float straight = MathF.Max(0f, aspect - 1f);
            float perimeter = 2f * straight + MathF.PI;
            float s = (along - MathF.Floor(along)) * perimeter;

            if (s < straight) return (new Vector2(-straight * 0.5f + s, -0.5f), -Vector2.UnitY);
            s -= straight;

            if (s < MathF.PI * 0.5f)
            {
                float angle = -MathHelper.PiOver2 + s * 2f;
                Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
                return (new Vector2(straight * 0.5f, 0f) + way * 0.5f, way);
            }
            s -= MathF.PI * 0.5f;

            if (s < straight) return (new Vector2(straight * 0.5f - s, 0.5f), Vector2.UnitY);
            s -= straight;

            float back = MathHelper.PiOver2 + s * 2f;
            Vector2 left = new(MathF.Cos(back), MathF.Sin(back));
            return (new Vector2(-straight * 0.5f, 0f) + left * 0.5f, left);
        }

        /// <summary>
        /// The <paramref name="index"/>th sparkle of the arrival's burst, <paramref name="age"/> seconds after the badge struck (a
        /// <see cref="Sparkle.Strength"/> of zero when it is not there). It leaves the badge's rim straight outward, easing as it goes and
        /// sagging a little, comes up softly in its first tenth of a second and dies away smoothly. Each is drawn from its own index, so a
        /// frame holds no state. <paramref name="aspect"/> is the badge's width over its height.
        /// </summary>
        public static Sparkle Burst(int index, float age, float aspect)
        {
            uint seed = 0x9E3779B1u * (uint)(index + 1);
            float delay = Unit(seed) * 0.15f;
            float life = 0.9f + Unit(seed + 1) * 0.5f;
            float local = age - delay;

            if (local < 0f || local > life) return default;

            //Spread round the rim evenly, each a little off its share, so the burst rings the badge rather than clumping
            (Vector2 at, Vector2 way) = Rim((index + 0.2f + 0.6f * Unit(seed + 2)) / BURST_COUNT, aspect);

            float speed = 0.9f + Unit(seed + 3) * 1.1f;
            float travelled = speed * (1f - MathF.Exp(-local * 3f)) / 3f;

            float share = local / life;
            float rise = MathHelper.SmoothStep(0f, 1f, local / 0.1f);
            float fall = (1f - share) * (1f - share);
            float size = (0.75f + Unit(seed + 4) * 0.5f) * (0.7f + 0.3f * (1f - share));

            return new Sparkle(
                at.X + way.X * travelled,
                at.Y + way.Y * travelled + 0.08f * local * local,
                size,
                Unit(seed + 5) * MathHelper.PiOver4 + local * (Unit(seed + 6) - 0.5f) * 1.2f,
                rise * fall);
        }

        /// <summary>
        /// The <paramref name="index"/>th of the glints that take turns on the badge after the burst (<see cref="GLINT_FROM"/>),
        /// <paramref name="age"/> seconds after it struck: each in its own rhythm, at a new place on the badge's upper rim every time round,
        /// where light off a polished edge would catch. It rises and falls as <c>sin²</c> over <see cref="GLINT_LIFE"/>, so it has no edge in
        /// time, swells a little as it brightens and turns slowly. Nothing about one depends on the others or on a frame before it.
        /// </summary>
        public static Sparkle Glint(int index, float age, float aspect)
        {
            float t = age - GLINT_FROM;
            if (t < 0f) return default;

            float period = 2.2f + 0.47f * index;
            float cycle = t / period + Unit(0xA511E9B3u * (uint)(index + 1)) * 7f;
            float whole = MathF.Floor(cycle);
            float local = (cycle - whole) * period;

            if (local > GLINT_LIFE) return default;

            uint seed = 0x68E31DA4u * (uint)(index + 1) + (uint)whole * 0x1B873593u;
            float share = local / GLINT_LIFE;
            float swell = MathF.Sin(MathF.PI * share);
            float strength = swell * swell;

            //The upper rim: from part way down the left end, over the top edge, to part way down the right end
            float straight = MathF.Max(0f, aspect - 1f);
            float perimeter = 2f * straight + MathF.PI;
            float upper = straight + MathF.PI * 0.5f;
            float from = -MathF.PI * 0.25f;
            float along = (from + Unit(seed) * upper) / perimeter;
            (Vector2 at, _) = Rim(along, aspect);

            return new Sparkle(
                at.X,
                at.Y,
                (1.2f + Unit(seed + 1) * 0.5f) * (0.75f + 0.25f * strength),
                Unit(seed + 2) * MathHelper.PiOver4 + share * 0.35f,
                strength);
        }

        /// <summary>A hash of <paramref name="seed"/> to the unit interval: the sparkles are a function of their index and the clock, and have no random state.</summary>
        internal static float Unit(uint seed)
        {
            seed ^= seed >> 16;
            seed *= 0x7FEB352Du;
            seed ^= seed >> 15;
            seed *= 0x846CA68Bu;
            seed ^= seed >> 16;
            return (seed & 0xFFFFFFu) / (float)0x1000000;
        }
    }
}
