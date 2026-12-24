using Microsoft.Xna.Framework;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The four big flowers on the pond's bank where the meadow's insects are gathered for a close shot (#1406): a big daisy, a
    /// smaller one, a cornflower and a buttercup, the field's own (<c>MeadowFlowerIn</c>, which the scene seed does not move),
    /// the water behind them seen from the east.
    /// <para>
    /// <b>The group is placed for the shot, not looked for.</b> Free, the butterflies keep to one 6-unit cell in six and a bee to
    /// every other flower, each on the scene's clock, which runs from the launch: a frame two units across holds one or none, and
    /// no spot on the bank is better at every moment. While the shot is on (<see cref="SceneRenderer.CueMeadowInsects"/>) the
    /// group alone is drawn: a bee at each of these flowers, visiting these flowers only, and the butterflies of
    /// <see cref="BUTTERFLY_CELLS"/> over them, on a clock that starts at <see cref="CLOCK"/> with the shot. So the same three
    /// seconds are shown every time (<c>MeadowIntroShots.INSECTS_SECONDS</c>), chosen so that a bee is in the air through most of
    /// them, each lands in it and no two share a flower.
    /// </para>
    /// </summary>
    public static class MeadowPosy
    {
        /// <summary>The group's middle.</summary>
        public static readonly Vector2 CENTRE = new(-16.0f, -66.2f);

        /// <summary>How far round it a flower's root may stand to be one of the group's: the four, and no fifth.</summary>
        public const float REACH = 2.9f;

        /// <summary>The group's clock as the shot starts, seconds.</summary>
        public const float CLOCK = 1194.1f;

        /// <summary>
        /// The ground round the group the planting leaves bare, so that no shrub, stone or tuft of a rolled layout stands in the
        /// shot: from the group's middle out past the lens (<c>MeadowIntroShots</c> stands it 4.5 from there).
        /// </summary>
        internal const float CLEARING = 6f;

        /// <summary>
        /// How far from the middle the lens may be for the group to be drawn. A cue has no end of its own (the shot can be skipped,
        /// or paused on), so the group is let go when the lens is gone.
        /// </summary>
        internal const float LENS_WITHIN = 12f;

        /// <summary>
        /// The butterflies' cells, each a butterfly's own rolls (<c>MeadowButterfliesVS</c>: its kind, its home in the group and
        /// its flight): four that stay in the shot's frame and over its grass for the whole of it, clear of each other; the third
        /// crosses the picture in its last second.
        /// </summary>
        internal static readonly Vector2[] BUTTERFLY_CELLS = { new(7f, 8f), new(26f, 1f), new(36f, 8f), new(46f, 7f) };
    }
}
