using System.Text.Json.Serialization;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Configuration of the meadow backdrop: the vivid green "Bliss" hill rolling to a crisp horizon,
    /// combed by wind, scattered with wildflowers.
    /// </summary>
    public sealed class MeadowSceneConfig : SceneConfig
    {
        [JsonIgnore]
        public override SceneKind Kind => SceneKind.Meadow;

        /// <summary>
        /// Fair-weather cumulus over green hills under the one clear blue dome - the game's opening chapter plays here and its sky is the one the whole feature's numbers were tuned against.
        /// </summary>
        public MeadowSceneConfig()
        {
            Weather = WeatherPreset.Scattered;

            //The sun's cast shadows (#471), at the savanna's own figures — 0.9 is a shadow that is dark without
            //reading as a hole, and 260 units at 2048 is 0.13 units a texel. The island and the gun are the
            //only things standing on the hill, and this is the chapter a new player opens the game on — the one
            //cast shadow they see first.
            Shadows = new ShadowConfig(strength: 0.9f);
        }

        /// <summary>Basin the arena sits in, rising into rolling hills with distance; stays below the island
        /// top (<see cref="ArenaIsland.TOP_Y"/>, -8.5 — the old -10.7 referent was the removed recessed glass
        /// bath).</summary>
        public float LevelY { get; set; } = -14f;

        /// <summary>Peak height of the rolling hills that rise with distance.</summary>
        public float HillHeight { get; set; } = 40f;

        /// <summary>Flat clearing radius around the arena centre before the hills begin.</summary>
        public float ClearingRadius { get; set; } = 95f;

        /// <summary>Distance over which the flat clearing ramps up into hills.</summary>
        public float ClearingTransition { get; set; } = 140f;

        /// <summary>Gentle basin relief within the clearing.</summary>
        public float ClearingRelief { get; set; } = 1.5f;

        /// <summary>
        /// Lush green (linear). Two thirds of what it was before #1348: the owner found the meadow "very light, even
        /// overexposed", and the sun is what lit it so - the ambient below halved alone moved the near grass 4 levels of
        /// 255, this and the ambient together 27, and the shade under an old tree went from 0.42 of the sunlit grass beside
        /// it to 0.29 ("The light" in docs/scenes/meadow.md). The Pi's meadow takes it too (<c>PotatoBackdrop.Meadow</c>).
        /// </summary>
        public Rgb GrassColor { get; set; } = new(0.091f, 0.30f, 0.033f);

        /// <summary>Darker green the grass varies towards in patches (linear), two thirds of its old self with <see cref="GrassColor"/>.</summary>
        public Rgb GrassColorDark { get; set; } = new(0.052f, 0.175f, 0.026f);

        /// <summary>
        /// How much more of the sky's light the glass bubbles' dye passes where a shell faces the sun and nothing shades it
        /// (#1374): the meadow's chapter hangs bubbles, and lit by the sky alone they were the one thing under this sun with
        /// no sunlit side, an even pale glow (<c>BallBubble.fxh</c>, "the meadow's sun in the dye"). With
        /// <see cref="BubbleSunSky"/> a ball's light runs from 0.6 of the old even glow on its shaded side and in the
        /// cluster's shade to 1.2 of it full in the sun ("The bubbles in the sun" in docs/scenes/meadow.md).
        /// </summary>
        public float BubbleSun { get; set; } = 0.6f;

        /// <summary>How much of the sky's light the bubbles' dye passes everywhere, beside <see cref="BubbleSun"/> (#1374).</summary>
        public float BubbleSunSky { get; set; } = 0.6f;

        /// <summary>
        /// How much of the dome's light fills what the sun does not reach, in every pass of the meadow's own effect: the
        /// field, the blades, the flowers, the insects and the water. 0.7 before the owner asked for darker shadows (#1348).
        /// It is not what lights a crown's shade most: that is the sun through the leaves, and 0.25 took the shade under an
        /// old tree only from 0.29 to 0.25 of the sunlit grass.
        /// </summary>
        public float AmbientStrength { get; set; } = 0.4f;

        /// <summary>
        /// The distance at which the meadow is wholly the dome's horizon (quadratic to it), its every pass and its planting
        /// (to 1.5 times it). At 580 the hills 300 units out were a quarter the horizon's warm cream, everything past 580
        /// was the horizon outright, and the back of the scene read as fog to the owner (#1348). The last fade into the
        /// drawn sky still begins at <c>FarField.FAR_FADE_START_LATEST</c>. The Pi's meadow keeps its own
        /// (<c>PotatoBackdrop.MEADOW_HAZE_REACH</c>): its ground ends nearer.
        /// </summary>
        public float HorizonHazeDistance { get; set; } = 1100f;

        /// <summary>Wind direction combing the grass and drifting the fine relief.</summary>
        public Vec2 Wind { get; set; } = new(0.82f, 0.57f);

        /// <summary>How fast the bright/dark wind bands travel.</summary>
        public float WindRippleSpeed { get; set; } = 1.4f;

        /// <summary>How far apart the wind bands are.</summary>
        public float WindRippleFrequency { get; set; } = 0.15f;

        /// <summary>How deep the wind bands cut.</summary>
        public float WindRippleStrength { get; set; } = 0.12f;

        /// <summary>Fine grass texture amplitude (a normal-tilting height field).</summary>
        public float GrassReliefStrength { get; set; } = 0.05f;

        /// <summary>Fine grass texture blades-per-world-unit.</summary>
        public float GrassReliefFrequency { get; set; } = 2f;

        /// <summary>
        /// The light, drier colour a blade's tip shows where the relief stands high (#281), linear. Grass that is
        /// one green from root to tip is the "green stone" the issue names.
        /// </summary>
        public Rgb GrassTipColor { get; set; } = new(0.36f, 0.50f, 0.11f);

        /// <summary>How far the tips lighten towards <see cref="GrassTipColor"/> and the hollows between them darken, 0..1.</summary>
        public float GrassTipStrength { get; set; } = 0.7f;

        /// <summary>World units across one clump of grass (#281).</summary>
        public float GrassClumpSize { get; set; } = 0.55f;

        /// <summary>How much one clump's shade differs from the next, in soft patches (no dark seams between them, #944), 0..1.</summary>
        public float GrassClumpStrength { get; set; } = 0.6f;

        /// <summary>How far the broad dry patches pull the grass towards yellow-green, 0..1.</summary>
        public float GrassDryPatchStrength { get; set; } = 0.45f;

        /// <summary>
        /// The velvet (#281): light the field gives back where it is seen edge-on, which is what makes a far slope
        /// read as a soft carpet rather than as a painted hill.
        /// </summary>
        public float GrassSheenStrength { get; set; } = 0.35f;

        /// <summary>The glow of blades lit from behind, looking towards the sun (#281).</summary>
        public float GrassTranslucency { get; set; } = 0.9f;

        /// <summary>The scattered wildflowers.</summary>
        public FlowersConfig Flowers { get; set; } = new();

        /// <summary>
        /// The pollen and the seeds drifting in the air round the lens on a desktop's High and Ultra (#1340): the snow's specks
        /// (<see cref="Snowfall"/>, <c>Snow.fx</c>) held in the world, hardly falling, on the meadow's breeze, dim in a side
        /// light and lit up looking towards the sun. Most are a pixel's speck; those near the lens blur into soft discs.
        /// </summary>
        public SnowConfig Pollen { get; set; } = new()
        {
            FlakeCount = 2500,
            BoxSize = new(36f, 14f, 36f),
            FallSpeed = 0.12f,
            Wind = new(0.45f, 0.31f),
            Sway = 0.25f,
            FlakeSize = 0.018f,
            NearFade = 0.6f,
            Focus = 12f,
            Aperture = 0.12f,
            Shutter = 1f / 90f,
            FarLayerScale = 1f,
            FlakeColor = new(0.20f, 0.13f, 0.03f),
            Opacity = 0.8f,
            Anchored = true,
            Scatter = 2.5f,
        };

        /// <summary>The sun's shafts between the leaves and the blades on a desktop's High and Ultra (#1340,
        /// <see cref="SunShafts"/>).</summary>
        public SunShaftConfig Shafts { get; set; } = new();

        /// <summary>
        /// The footpath's bearing out of the clearing, in radians round the arena (atan2 of z and x) (#609). Behind
        /// the cluster from the play camera, which stands on +Z looking at the arena, so the path is what the
        /// player looks past.
        /// </summary>
        public float PathBearing { get; set; } = -1.25f;

        /// <summary>The trodden width of the footpath, in world units (its verge of worn grass is as wide again).</summary>
        public float PathWidth { get; set; } = 1.2f;

        /// <summary>How far the footpath wanders either side of its bearing, in world units.</summary>
        public float PathMeander { get; set; } = 14f;

        /// <summary>
        /// The brook's bearing out of the clearing (#609, the owner's "maybe even a brook"), in radians round the arena.
        /// Left of the cluster from the play camera, the path being to its right.
        /// </summary>
        public float BrookBearing { get; set; } = -1.93f;

        /// <summary>The brook's water width, in world units.</summary>
        public float BrookWidth { get; set; } = 3.4f;

        /// <summary>How far the brook wanders either side of its bearing, in world units — more than the path, as water does.</summary>
        public float BrookMeander { get; set; } = 22f;

        /// <summary>
        /// The pond the brook runs into (#609's third round), its mean radius in world units. The owner: the brook
        /// "ends abruptly in the middle of the meadow … it should flow into something, a pond for example". It lies
        /// where the brook's inner end was, on a terrace of the hill's (<see cref="MeadowPath.PondCentre"/>,
        /// <see cref="MeadowTerrace"/>).
        /// </summary>
        public float PondRadius { get; set; } = 11f;

        /// <summary>
        /// The height the ground lies at round the pond (#1405), world units: its water stands
        /// <see cref="MeadowCarve.POND_DROP"/> under it, at -9.15. Lower than about -9.35 the lens a level opens on loses more of it
        /// behind the island's far rim, and higher it sees it at too flat an angle, over the near bank
        /// (<c>MeadowPondViewTests</c>).
        /// </summary>
        public float PondLevelY { get; set; } = -7.9f;

        /// <summary>
        /// The knoll the footpath climbs to its old tree (#609's third round): its radius and height in world units.
        /// The owner: "a path leads somewhere, to a tree or a small hill" — this one to both, where it used to
        /// start out of nothing at the clearing's edge (<see cref="MeadowPath.PathEnd"/>).
        /// </summary>
        public float KnollRadius { get; set; } = 22f;

        /// <summary>The knoll's height over the ground round it, world units.</summary>
        public float KnollHeight { get; set; } = 3.5f;
    }

    /// <summary>
    /// Wildflowers scattered through the meadow. Petal count, rotation and the petal colours are driven by
    /// per-cell hashes inside the shader and are not exposed here; these are the named density/size dials.
    /// </summary>
    public sealed class FlowersConfig
    {
        /// <summary>How many of the grid cells carry a wildflower.</summary>
        public float Density { get; set; } = 0.28f;

        /// <summary>How far apart the wildflower grid cells are.</summary>
        public float Spacing { get; set; } = 2.2f;

        /// <summary>
        /// The wildflower size: a daisy's largest radius as a share of its <see cref="Spacing"/> cell, before the
        /// species' own size and the flower's roll (<c>MeadowFlowerIn</c> in <c>Meadow/Surface.fxh</c>). The painted
        /// rosette, the head standing over it and the bumblebee's round on that head all read this one figure. 0.22
        /// until the owner asked for the flowers a little smaller (#1396): the largest poppy was 1.7 units across
        /// beside a ball of 1, and is 1.4.
        /// </summary>
        public float Size { get; set; } = 0.185f;
    }
}
