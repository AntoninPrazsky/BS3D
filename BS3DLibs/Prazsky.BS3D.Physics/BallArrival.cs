using System;

namespace Prazsky.BS3D.Physics
{
    /// <summary>
    /// How a shot arrives in its cell (#1007, the owner's decision of 2026-12-07): the ball squashes against what it
    /// struck, rebounds a little and settles, and the balls round its cell give and come back. Until then a landed ball
    /// glided into its cell over <c>ClusterCollector.ATTACH_GLIDE_SECONDS</c> and stopped dead, a sphere throughout, and
    /// the first outside player read that as the balls catching onto each other "strangely, sometimes only halfway".
    /// <para>
    /// <b>A look and nothing else.</b> The cell, the rules, the sockets and the push a shot gives the cluster (#1192) are
    /// decided before any of this and do not read it: it is an offset and a squash on the drawn ball over its body, like
    /// the glide it rides on, advanced on the draw clock in <c>ClusterCollector</c> (visited once per ball per frame) and
    /// over in <see cref="SECONDS"/>, after which every ball is drawn exactly on its body again.
    /// </para>
    /// <para>
    /// The curves are damped springs, functions of the time since the landing alone, so the frame rate cannot change
    /// them (the hardware universality rule). The shot's squashes into the cluster (<see cref="IntoCluster"/>) from its
    /// deepest at the strike through one rebound (longer that way than across) to rest; the neighbours' give starts from where they stand, as a struck
    /// body does, and swings back through. Each ends multiplied by <see cref="Window"/>, which takes the last of it to
    /// exactly nothing by <see cref="SECONDS"/> instead of cutting it off.
    /// </para>
    /// </summary>
    public static class BallArrival
    {
        /// <summary>How long an arrival lasts, the shot's and its neighbours' alike. Both springs are under a hundredth
        /// of their start by then; the window takes the rest.</summary>
        public const float SECONDS = 0.6f;

        /// <summary>How much shorter the shot is drawn into the cluster the instant it strikes, as a fraction of its
        /// diameter. Across it bulges to keep its volume (<see cref="BallDrawFrame.AcrossFor"/>), 1.2 times as wide at this
        /// depth.</summary>
        public const float SQUASH_DEPTH = 0.3f;

        /// <summary>The squash's swing: squashed, longer, squashed a little, still, at this many swings a second.</summary>
        public const float SQUASH_HERTZ = 5f;

        /// <summary>How fast the squash dies away: a time constant, so a third of it is left after this long.</summary>
        public const float SQUASH_DECAY_SECONDS = 0.1f;

        /// <summary>How far the shot rebounds back out of the cluster at the most, in world units (a ball is 1 across).
        /// On the squash's swing, so it bounces back out of its cell as it lengthens again.</summary>
        public const float RECOIL = 0.12f;

        /// <summary>How far the neighbour straight ahead of the shot gives at the most, in world units.</summary>
        public const float GIVE = 0.1f;

        /// <summary>The share of <see cref="GIVE"/> a neighbour beside or behind the shot's flight still gives: the ball it
        /// struck head-on is pushed hardest, but the whole ring round the cell answers.</summary>
        public const float GIVE_BESIDE = 0.35f;

        /// <summary>The give's swing, slower than the squash: the neighbours are heavier than one ball's skin.</summary>
        public const float GIVE_HERTZ = 4.5f;

        /// <summary>How fast the give dies away, a time constant as <see cref="SQUASH_DECAY_SECONDS"/> is.</summary>
        public const float GIVE_DECAY_SECONDS = 0.12f;

        /// <summary>The most an arrival may be scaled (the Game's <c>arrival=</c>): half as much again as the shipped one squashes
        /// the shot to 0.55 of its diameter, short of folding it.</summary>
        public const float MAX_SCALE = 1.5f;

        private const float WINDOW_FROM = 0.6f * SECONDS;

        /// <summary>
        /// How much longer than round the shot is drawn into the cluster <paramref name="age"/> seconds after it struck, as
        /// a fraction of its diameter: <c>-SQUASH_DEPTH × scale</c> at the strike, above zero on the rebound, exactly zero
        /// from <see cref="SECONDS"/> on.
        /// </summary>
        public static float Squash(float age, float scale)
        {
            if (age < 0f || age >= SECONDS) return 0f;

            return -SQUASH_DEPTH * scale * MathF.Exp(-age / SQUASH_DECAY_SECONDS) * MathF.Cos(2f * MathF.PI * SQUASH_HERTZ * age)
                * Window(age);
        }

        /// <summary>
        /// How far back out of the cluster the shot is drawn <paramref name="age"/> seconds after it struck: nothing at the
        /// strike, out of its cell as it lengthens, and a little into it on the way back.
        /// </summary>
        public static float Recoil(float age, float scale)
        {
            if (age < 0f || age >= SECONDS) return 0f;

            return RECOIL * scale * MathF.Exp(-age / SQUASH_DECAY_SECONDS) * MathF.Sin(2f * MathF.PI * SQUASH_HERTZ * age)
                * Window(age);
        }

        /// <summary>
        /// The give's shape <paramref name="age"/> seconds after the strike, 0 at the strike and at its end, at most 1: a
        /// neighbour is drawn this times its own give away from the shot's cell.
        /// </summary>
        public static float Give(float age)
        {
            if (age < 0f || age >= SECONDS) return 0f;

            return GiveScale * MathF.Exp(-age / GIVE_DECAY_SECONDS) * MathF.Sin(2f * MathF.PI * GIVE_HERTZ * age) * Window(age);
        }

        /// <summary>
        /// What a carried give keeps <paramref name="age"/> seconds into the one that replaced it: a neighbour struck again
        /// before its give is over starts the new one from where it was drawn, and what it carried dies away on the give's
        /// own decay rather than jumping back to its body.
        /// </summary>
        public static float Carry(float age) =>
            age < 0f || age >= SECONDS ? 0f : MathF.Exp(-age / GIVE_DECAY_SECONDS) * Window(age);

        /// <summary>
        /// How much a ball the shot joined, <paramref name="away"/> from its cell (a unit vector), counts towards the way the
        /// shot squashes (<see cref="IntoCluster"/>): the balls ahead of its flight <paramref name="along"/> most, as they are
        /// what it struck, and those beside or behind a quarter as much, so a shot that slid into a pocket squashes into it.
        /// </summary>
        public static float IntoClusterWeight(System.Numerics.Vector3 away, System.Numerics.Vector3 along) =>
            0.25f + MathF.Max(0f, System.Numerics.Vector3.Dot(away, along));

        /// <summary>
        /// The way a landed shot squashes: <paramref name="into"/>, the sum of the ways to the balls it joined each weighted by
        /// <see cref="IntoClusterWeight"/>, made a unit vector; its flight <paramref name="along"/> when it joined nothing, or
        /// when they stand round it so evenly that they cancel.
        /// </summary>
        public static System.Numerics.Vector3 IntoCluster(System.Numerics.Vector3 into, System.Numerics.Vector3 along)
        {
            float length = into.Length();
            return length > 0.2f ? into / length : along;
        }

        /// <summary>
        /// How much of a neighbour's <see cref="GIVE"/> it takes, from <paramref name="ahead"/>, the cosine between the
        /// shot's flight and the way from the cell to the neighbour: all of it straight ahead, <see cref="GIVE_BESIDE"/>
        /// beside or behind.
        /// </summary>
        public static float GiveShare(float ahead) => GIVE_BESIDE + (1f - GIVE_BESIDE) * MathF.Max(0f, ahead);

        //1 until WINDOW_FROM, then down to exactly 0 at SECONDS without a corner at either end (a smoothstep)
        private static float Window(float age)
        {
            if (age <= WINDOW_FROM) return 1f;

            float t = (age - WINDOW_FROM) / (SECONDS - WINDOW_FROM);
            return 1f - t * t * (3f - 2f * t);
        }

        //What makes the give's peak 1: the damped sine's own top, found once, where its slope is zero
        private static readonly float GiveScale = 1f / GivePeak();

        private static float GivePeak()
        {
            float omega = 2f * MathF.PI * GIVE_HERTZ;
            float peakAge = MathF.Atan(omega * GIVE_DECAY_SECONDS) / omega;
            return MathF.Exp(-peakAge / GIVE_DECAY_SECONDS) * MathF.Sin(omega * peakAge);
        }
    }
}
