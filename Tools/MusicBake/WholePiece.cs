using System;

namespace BS3D.Tools.MusicBake
{
    /// <summary>
    /// What a WHOLE PIECE is baked by and held to (#1431): a level's recording that plays from its own beginning to its own
    /// end and then simply starts again from its top, as many times as the level lasts. Nothing is cut out of the render but
    /// the silence at its two ends, and nothing joins its end to its start: the owner's ruling is that the seam is not dealt
    /// with, so what is held here is only that the bare restart cannot click and that the piece is about as long as he asked.
    /// Plain arithmetic in a file of its own, so the tests run the same lines. Which recordings are pieces:
    /// <see cref="RecordingSidecar"/>.
    /// </summary>
    internal static class WholePiece
    {
        /// <summary>
        /// The integrated loudness (ITU-R BS.1770-4, gated) a piece is brought to, in LUFS. A loop is brought to an RMS over
        /// the whole file, and a piece cannot be: its quiet beginning and ending pull that figure down, so its body would come
        /// out louder than the loops it plays among. The gate leaves most of the quiet out.
        /// <para>
        /// Set on the game as it shipped (2026-12-29): the campaign's seventy loops decode to a median of −13.3 LUFS (−15.4 to
        /// −11.6). A 95 s stand-in for a piece made of each loop's own render (its first 60 s and its last 35) needs −13.8
        /// here for the median body, the stretch the loop was cut from, to sit at that −13.3, and the whole four-minute
        /// render −13.45. At this figure the median body is within 0.3 dB of the loops either way.
        /// </para>
        /// </summary>
        internal const double LOUDNESS_LUFS = -13.7;

        /// <summary>
        /// The shortest and the longest piece accepted, in seconds. The owner's ruling (2026-12-29) is about 90 s, "rather
        /// longer than shorter", not exact; the band is this tool's reading of it, 10 s of room under and 20 over. Under it lies
        /// what the model does by itself: it may end a song early whatever length it is asked for. Over it a player downloads music
        /// that almost no level is long enough to play.
        /// </summary>
        internal const double SHORTEST_SECONDS = 80.0;
        internal const double LONGEST_SECONDS = 110.0;

        /// <summary>
        /// Where a piece's sound begins and ends: the first and the last <see cref="SILENCE_WINDOW_SECONDS"/> whose peak is over
        /// this, at the level the piece is baked to, with <see cref="SILENCE_MARGIN_SECONDS"/> kept outside either.
        /// </summary>
        internal const double SILENCE_DBFS = -60.0;
        internal const double SILENCE_WINDOW_SECONDS = 0.01;
        internal const double SILENCE_MARGIN_SECONDS = 0.1;

        /// <summary>
        /// The fades that bring a piece's first and last sample to nothing, so its end can meet its start with no step. Short
        /// enough not to be heard as fades: the attack of a first note begins inside the first, and an ending that rings out is
        /// far down by the second. They do not make an ending: a render cut off in the middle of playing still stops there.
        /// </summary>
        internal const double FADE_IN_SECONDS = 0.003;
        internal const double FADE_OUT_SECONDS = 0.05;

        /// <summary>
        /// The most a piece's first or last sample may decode to, as a fraction of full scale. The fades leave both at
        /// nothing and the codec brings a little back: 0.46 % at the most, measured on 140 stretches of 95 s, the first and the
        /// last of each of the seventy renders the campaign's loops were cut from. Left unfaded, the last stretch of
        /// <c>neon-electro</c>'s render, which stops in the middle of playing, ends on 31 %.
        /// </summary>
        internal const double EDGE_LIMIT = 0.01;

        /// <summary>The frames from the first sound to the last, margins included; empty when nothing is over <paramref name="floor"/>.</summary>
        internal static (int Start, int End) Sounding(float[] mix, int rate, double floor)
        {
            int frames = mix.Length / 2, window = Math.Max(1, (int)(SILENCE_WINDOW_SECONDS * rate)), margin = (int)(SILENCE_MARGIN_SECONDS * rate);
            int first = -1, last = -1;

            for (int from = 0; from < frames; from += window)
            {
                int to = Math.Min(from + window, frames);
                for (int i = from * 2; i < to * 2; i++)
                {
                    if (Math.Abs(mix[i]) <= floor) continue;
                    if (first < 0) first = from;
                    last = to;
                    break;
                }
            }

            return first < 0 ? (0, 0) : (Math.Max(0, first - margin), Math.Min(frames, last + margin));
        }

        /// <summary>Raised-cosine fades at the two ends, the first and the last frame exactly zero.</summary>
        internal static void FadeEdges(float[] mix, int rate)
        {
            int frames = mix.Length / 2;
            int fadeIn = Math.Min(frames, (int)(FADE_IN_SECONDS * rate)), fadeOut = Math.Min(frames, (int)(FADE_OUT_SECONDS * rate));

            for (int f = 0; f < fadeIn; f++) Scale(f, f, fadeIn);
            for (int f = 0; f < fadeOut; f++) Scale(frames - 1 - f, f, fadeOut);

            void Scale(int frame, int step, int steps)
            {
                float gain = (float)(0.5 - 0.5 * Math.Cos(Math.PI * step / steps));
                mix[frame * 2] *= gain;
                mix[frame * 2 + 1] *= gain;
            }
        }

        /// <summary>The largest sample of the first frame and of the last, of 16-bit stereo PCM, as fractions of full scale.</summary>
        internal static (double First, double Last) Edges(byte[] pcm)
        {
            if (pcm.Length < 4) return (0, 0);
            return (Frame(0), Frame(pcm.Length - 4));

            double Frame(int at) => Math.Max(Math.Abs((int)BitConverter.ToInt16(pcm, at)), Math.Abs((int)BitConverter.ToInt16(pcm, at + 2))) / 32768.0;
        }

        /// <summary>
        /// The line a piece is refused with when it does not begin and end at silence, or null: its end meets its start with
        /// nothing between them, so a sample left standing at either is a step, which is a click. An absolute limit where a
        /// loop's is relative (its <c>ClickRefusal</c>): that one compares the join with the music round it, and of the same
        /// 140 stretches left unfaded it passes 99 of the 136 whose step at the join is over 1 % of full scale, up to 53 %.
        /// </summary>
        internal static string EdgeRefusal(string track, byte[] pcm, double limit)
        {
            (double first, double last) = Edges(pcm);
            return Math.Max(first, last) > limit
                ? FormattableString.Invariant($"{track} does not start and end at silence: its first sample is {100 * first:0.00} % of full scale and its last {100 * last:0.00} %, over the {100 * limit:0.##} % a whole piece may, so it would click as it starts again: REFUSED")
                : null;
        }

        /// <summary>The line a piece shorter than <paramref name="shortest"/> seconds is refused with, or null.</summary>
        internal static string TooShortRefusal(string track, double seconds, double shortest) =>
            seconds < shortest
                ? FormattableString.Invariant($"{track} lasts {seconds:0.0} s - too short, a whole piece is about 90 s and at least {shortest:0.#}: REFUSED")
                : null;

        /// <summary>The line a piece longer than <paramref name="longest"/> seconds is refused with, or null.</summary>
        internal static string TooLongRefusal(string track, double seconds, double longest) =>
            seconds > longest
                ? FormattableString.Invariant($"{track} lasts {seconds:0.0} s - too long, a whole piece is about 90 s and at most {longest:0.#}: REFUSED")
                : null;
    }
}
