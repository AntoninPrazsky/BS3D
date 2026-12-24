using Microsoft.Xna.Framework;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The paper the game's confetti is cut from, one shape for all of it: what the big top's crown lets go over a won level
    /// (<see cref="CircusShowParticles"/>, #1401) and what falls round the lens at the campaign's end (the Game's
    /// <c>Confetti</c>, #215, #1404). They differ in colour, light and number.
    /// <para>
    /// <b>A strip, not a chip.</b> Stage confetti is tissue about two centimetres by five, and it is the length that is read as
    /// paper: a piece turns about its long side (<c>Axis</c> in both effects' vertices), so it stays as long as it is while its
    /// width opens and closes. At 1.6 or 1.7 to 1 a piece caught half turned was a square.
    /// </para>
    /// <para>
    /// <b>Two lengths, because it is watched from two distances</b>: the campaign's fall is a box round the lens, the tent's comes
    /// down from a crown seventy units up. Cut to one length, either the tent's is dots or the campaign's is as large as the
    /// owner sent back. As they are, a middling piece in view is 5 to 8 pixels long in the tent and 8 to 10 round the lens, in a
    /// frame of 1080 lines.
    /// </para>
    /// </summary>
    public static class ConfettiPaper
    {
        /// <summary>How many times longer than wide a piece is.</summary>
        public const float LENGTH_TO_WIDTH = 3f;

        /// <summary>The length of a middling piece falling round the lens, in world units (a ball is 1 across): the campaign's.</summary>
        public const float LENGTH_ROUND_THE_LENS = 0.26f;

        /// <summary>The length of a middling piece falling through the big top.</summary>
        public const float LENGTH_ACROSS_THE_TENT = 0.38f;

        /// <summary>Half-extents of a piece of <paramref name="length"/>, as both effects take them: x along the axis it turns about, which is its length, y its width.</summary>
        public static Vector2 HalfSize(float length) => new(length * 0.5f, length * 0.5f / LENGTH_TO_WIDTH);

        /// <summary>One piece's size against the middling one's, from a <paramref name="random"/> of 0 to 1: no two alike, as cut paper is.</summary>
        public static float Scale(float random) => 0.7f + 0.6f * random;
    }
}
