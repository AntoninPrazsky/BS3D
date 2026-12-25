using System.Text.Json.Serialization;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Configuration of the desert backdrop: rolling sand dunes rising beyond a flat clearing, fine wind
    /// ripples, a veil of blown dust, and the shared flock of birds circling overhead.
    /// </summary>
    public sealed class DesertSceneConfig : SceneConfig
    {
        [JsonIgnore]
        public override SceneKind Kind => SceneKind.Desert;

        /// <summary>
        /// A desert sky is empty, and that is the whole of why the scene reads as one - dunes under unbroken sun. It is also the honest use of Clear: a scene that wants no weather rather than a scene that cannot have any.
        /// </summary>
        public DesertSceneConfig()
        {
            Weather = WeatherPreset.Clear;

            //The sun's cast shadows (#471), at the savanna's own figures — 0.9 is a shadow that is dark without
            //reading as a hole, and 260 units at 2048 is 0.13 units a texel. A clear dome and raking sun: the
            //dunes already read as lit and shadowed sides, and what was missing was the island's own shadow
            //lying across them.
            Shadows = new ShadowConfig(strength: 0.9f);
        }

        /// <summary>Mean sand level in the clearing (the island's foot).</summary>
        public float LevelY { get; set; } = -13.5f;

        /// <summary>Roughly the peak dune height above the mean level out in the far field.</summary>
        public float DuneAmplitude { get; set; } = 14f;

        /// <summary>Radius of the flat clearing the island stands in, before dunes rise.</summary>
        public float ClearingRadius { get; set; } = 80f;

        /// <summary>Transition band over which the flat clearing rises into dunes.</summary>
        public float ClearingTransition { get; set; } = 120f;

        /// <summary>Fine wind ripples: peak height (world units).</summary>
        public float RippleAmplitude { get; set; } = 0.10f;

        /// <summary>Fine wind ripples: ripples per world unit.</summary>
        public float RippleFrequency { get; set; } = 1.6f;

        //RippleSpeed went with #276: a sand ripple is a ridge carved into the dune, so scrolling the field
        //slid every ridge across the surface it is cut into, and no speed the eye can see is right for it.
        //The scene's motion is the dust veil below, which is the part of a desert that actually moves.

        /// <summary>Blown dust veil: strength.</summary>
        public float DustStrength { get; set; } = 0.3f;

        /// <summary>Blown dust veil: drift speed.</summary>
        public float DustSpeed { get; set; } = 6f;

        /// <summary>Blown dust veil: distance over which it thickens towards the horizon.</summary>
        public float DustStart { get; set; } = 240f;

        /// <summary>Warm sand reflectance (linear) — the ochre of the ripple troughs. Also reused in-shader as the dust colour.</summary>
        public Rgb SandColor { get; set; } = new(0.48f, 0.24f, 0.085f);

        /// <summary>
        /// The bleached pale tone (linear) the sand mixes towards in patches — the colour of a sun-scoured
        /// crest. Sand is never one colour, and one colour is exactly what this scene looked like before:
        /// a broad noise field mixes the two, so the dunes carry patches instead of reading as a lit floor.
        /// Warmer than white on purpose, so a patch of it is still sand rather than a bald spot.
        /// <para>
        /// Both colours were paler until the dune pass that took its look from locally rendered references (0.55/0.38/0.18
        /// and 0.82/0.68/0.44): under a noon dome the crests tonemapped to near white and the erg read as snow. Real
        /// erg sand is orange-tan in full sun; these are those references' crest and trough tones, linearised.
        /// </para>
        /// </summary>
        public Rgb SandColorPale { get; set; } = new(0.68f, 0.42f, 0.2f);

        /// <summary>
        /// How hard the sun glints off the sand at a grazing angle. Quartz grains are little mirrors, so sand
        /// is near-matte rather than matte: with the sun low, a dune's crest lines carry a sheen. A wide lobe,
        /// because the reflection is off a million grains facing every way — 0 is the old flat-matte look.
        /// </summary>
        public float SheenStrength { get; set; } = 0.35f;

        /// <summary>How much of the sky's hemisphere light fills the flats.</summary>
        public float AmbientStrength { get; set; } = 0.65f;

        /// <summary>
        /// Sunlight thrown back off the lit sand onto the faces the sun does not reach, as a fraction of the sun. It
        /// is why a slip face reads warm brown rather than sky-blue: the shadowed side of a dune is lit mostly by
        /// the dune beside it.
        /// </summary>
        public float SandBounce { get; set; } = 0.22f;

        /// <summary>
        /// How bright the sunlit dunes are in the gloss round a beach ball's lower rim (#1374), in <see cref="SandColorPale"/>:
        /// the half of what a glossy ball mirrors out on the sand that the sky's reflection does not give it.
        /// <c>BallVinyl.fxh</c> holds the why.
        /// </summary>
        public float BallDunes { get; set; } = 0.8f;

        /// <summary>
        /// How far the distance haze leans from the dome's horizon colour towards the sand's own hue (0 = straight to
        /// the horizon). The air over an erg carries its dust, so the far dunes fade warm; under the purple and teal
        /// domes they used to fade cyan - which never matched the sky either, since the dome's horizon uniform and the
        /// horizon the dome draws differ (see Desert.fx).
        /// </summary>
        public float HazeWarmth { get; set; } = 0.85f;

        /// <summary>The wind, a direction in the XZ plane.</summary>
        public Vec2 Wind { get; set; } = new(0.86f, 0.51f);

        /// <summary>World distance over which the dunes melt into the skyline haze. ⚠ Short of the camera grid's edge (under 490): the
        /// far dunes are drawn with the air alone, which is their picture only where the haze is whole (<c>DesertFarRingTests</c>).</summary>
        public float HorizonHazeDistance { get; set; } = 420f;

        /// <summary>
        /// The sun's shafts past the pyramids, the island and the cluster on a desktop's High and Ultra (#1434,
        /// <see cref="SunShafts"/>): light in dusty air. Weaker than the meadow's and more amber: there a shaft comes through
        /// leaves and is a tenth to a third open, here it comes past a pyramid's edge whole, straight across the cluster, and at
        /// the meadow's figures a red ball in it went salmon and a cyan one grey. Less of the sky's share, because the whole sky
        /// over the dunes is open and warm light over its blue mixes to grey.
        /// </summary>
        public SunShaftConfig Shafts { get; set; } = new() { Strength = 1.6f, Tint = new(1f, 0.66f, 0.26f), SkyShare = 0.12f };

        /// <summary>The shared flock of birds circling overhead.</summary>
        public BirdsConfig Birds { get; set; } = new();
    }
}
