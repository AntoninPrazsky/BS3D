namespace Prazsky.Core.Render
{
    /// <summary>
    /// The look of a scene's sun shafts (#1340, <see cref="SunShafts"/>): light streaking out of the sun between what hides it. The
    /// figures here are the meadow's, tuned over grass, leaves and bark; the desert (#1434), the mountains (#1442) and
    /// the savanna (#1435) state their own.
    /// </summary>
    public sealed class SunShaftConfig
    {
        /// <summary>
        /// The light of a shaft as wide open as its neighbourhood is shut, beside the sun, as a multiple of the sun's own colour
        /// (<see cref="SceneFrame.SunColor"/>). A way through leaves is a tenth to a third more open than those round it, so a
        /// shaft shows about that much of this. The owner took the shafts at 3 and asked for them a little weaker.
        /// </summary>
        public float Strength { get; set; } = 2.3f;

        /// <summary>
        /// The shafts' own tint over the sun's colour (linear): a gold well short of white in the blue, because light added to
        /// green grass and dark bark turns grey as it nears white and the meadow's colours are to stay saturated.
        /// </summary>
        public Rgb Tint { get; set; } = new(1f, 0.78f, 0.36f);

        /// <summary>
        /// How fast the shafts fall away from the sun: exp(-Focus * (1 - cos)) of the angle to it. At 6 a shaft keeps 0.45 of
        /// its light 30 degrees from the sun, which is where the ground lies under a sun over the frame's top edge.
        /// </summary>
        public float Focus { get; set; } = 6f;

        /// <summary>
        /// The share of a shaft's light that open sky takes: warm light over the blue mixes to a pale grey, so a shaft is
        /// drawn over leaves, wood and grass and only hinted at between them. Over 1 the sky takes more than what stands before
        /// it does: the savanna's, whose light is to show round the balls and not on them.
        /// </summary>
        public float SkyShare { get; set; } = 0.2f;
    }
}
