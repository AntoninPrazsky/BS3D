//THE TROPICAL BEACH'S LAND (#968): its profile's uniforms and its height, in one copy for the two shaders that need it.
//Tropical.fx draws the land off it; Sea.fx's lagoon reads the same bed under the water, so the shallows know how deep
//they are and the waterline is where the land says it is. TerrainMirror.Tropical on the CPU mirrors TropicalHeight
//term for term (mirrorcheck); keep the three in one change.

//The land's profile (Tropical.fx's header): the dry sand's level and undulation, the waterline's mean radius
//and wiggle, the beach's rise and run either side of it, the lagoon bed, and the far shore ridge's
//radius, wiggle, width, its two ranges' heights, and the channel.
float TropicalLevelY;
float ClearingRelief;
float ShoreRadius;
float CoastNoise;
float BeachRise;
float BeachRun;
float SeabedY;
float RingRadius;
float RingNoise;
float RingWidth;
float HillHeight;
float BackHeight;
float ChannelBearing;
float ChannelSharpness;

//The lagoon's mean level. The terrain shader reads it to know where the waterline is (the wet sand band, and the
//sand fringe on the far shore), and the lagoon's own shore its depth (Sea.fx; its surface is SeaLevelY, the same value).
float WaterLevelY;

//The waterline's radius at a bearing: the mean wobbled by three sine octaves (integer multipliers of
//the bearing, so the wobble comes back round the circle continuous). The weights sum to 1, so
//CoastNoise is the full peak wiggle in world units.
float CoastRadius(float b)
{
    return ShoreRadius + CoastNoise * (0.45 * sin(2.0 * b + 0.7)
        + 0.35 * sin(3.0 * b + 1.3)
        + 0.20 * sin(5.0 * b + 4.1));
}

//The far shore's own coastline, on its own octaves and phases so the two coasts share no lines.
float ShoreRingRadius(float b)
{
    return RingRadius + RingNoise * (0.40 * sin(2.0 * b + 2.9)
        + 0.34 * sin(3.0 * b + 0.6)
        + 0.26 * sin(7.0 * b + 3.4));
}

//The one channel through the far ridge: a cosine bump of the bearing, sharp enough to read as a pass
//rather than a dip, that takes the ridge's rise back out of the ground inside it. pow(max(0, cos))
//is continuous and zero almost everywhere — no pole, no seam, and the open sea shows through to the
//horizon in the gap.
float ChannelMask(float b)
{
    return pow(max(0.0, cos(b - ChannelBearing)), ChannelSharpness);
}

//THE FAR SHORE'S HILLS (#1218). Two ranges, one behind the other, as every reference of a jungle coast draws them
//(1218-zimage, 1218-klein, 1218-flux3): a front one rising from the beach over RingWidth, and a higher one behind its
//valley, seen over the front one's saddles. Along each range summits and saddles follow one another by a noise of the
//bearing's own direction (so it comes round the circle continuous), and down its flanks run spurs with gullies between
//them: a ridged noise, two scales of it on the front range, bent by the warp. It was four warped sines until #1218, and a
//sine has no spur: the ridge was one smooth swell, a fortieth of a radian high, with nothing for the sun to shade.
static const float HILL_VALLEY = 80.0;         //how far past its crest the front range falls to the valley
static const float HILL_VALLEY_DEPTH = 0.5;    //and by how much of its height
static const float HILL_SPURS = 0.5;           //how much of the front range's height its gullies take
static const float BACK_SPURS = 0.4;           //and of the back one's
static const float BACK_BEGINS = 10.0;         //where the back range begins to rise, past the front one's crest
static const float BACK_RISES = 140.0;         //and over how far

//How tall the two ranges stand at a bearing: the front one's summits and the back one's
float2 TropicalSummits(float2 p)
{
    float2 along = p / length(p);
    return float2(0.5 + 0.5 * saturate(0.5 + GradientNoise2(along * 3.1 + 11.7)),
        0.45 + 0.55 * saturate(0.5 + 1.2 * GradientNoise2(along * 2.3 + 37.1)));
}

float TropicalHills(float2 p, float inland, float2 summits)
{
    float qx = p.x + 26.0 * sin(p.y * 0.011 + 2.0);
    float qz = p.y + 26.0 * sin(p.x * 0.013 + 5.0);

    float broad = 1.0 - 2.2 * abs(GradientNoise2(float2(qx, qz) * 0.0155));
    float fine = 1.0 - 2.2 * abs(GradientNoise2(float2(qx, qz) * 0.037 + 5.3));

    float front = HillHeight * summits.x * smoothstep(0.0, RingWidth, inland)
        * (1.0 - HILL_VALLEY_DEPTH * smoothstep(RingWidth, RingWidth + HILL_VALLEY, inland));

    float back = BackHeight * summits.y * smoothstep(RingWidth + BACK_BEGINS, RingWidth + BACK_BEGINS + BACK_RISES, inland);

    return front * (1.0 - HILL_SPURS * (1.0 - saturate(0.66 * broad + 0.34 * fine)))
        + max(0.0, back * (1.0 - BACK_SPURS * (1.0 - saturate(0.85 * broad + 0.15 * fine))) - 0.6 * front);
}

//The land's height at a world point. TerrainMirror.Tropical on the CPU mirrors this term for term to plant the scatter:
//sines, hermite ramps and, on the far shore alone, Noise.fxh's gradient noise, whose hash the CPU rolls bit for bit
//(ShaderMath.Noise). Keep the two in one change.
//`summits` is TropicalSummits at p or a step from it: a normal's three taps take one between them, for their slope along the
//range is a tenth of a spur's and the two noises were a third of what a tap costs out there.
float TropicalHeightUnder(float2 p, float2 summits)
{
    float r = length(p);
    float b = atan2(p.y, p.x);

    //The dry sand's gentle undulation — a beach is not a snooker table. Amplitudes are kept well under
    //the sand's height above water, so no dip ever puddles below a waterline it is not at.
    float gentle = ClearingRelief * 0.5 * (sin(p.x * 0.043 + p.y * 0.031)
        + 0.6 * sin(-p.x * 0.052 + p.y * 0.046 + 2.1));

    //The beach, as two hermite ramps meeting at the coast: the first takes the flat sand down THROUGH
    //the water level exactly at the coast radius (the waterline is where the coast is, by construction
    //rather than by tuning), the second carries the slope on to the bed. Past the second ramp the
    //ground is under the lagoon's own colour (Sea.fx's shore shows only the shallows, #968).
    float d = r - CoastRadius(b);

    float toWaterline = smoothstep(-BeachRise, 0.0, d);
    float toBed = smoothstep(0.0, BeachRun, d);

    float h = lerp(TropicalLevelY + gentle, WaterLevelY, toWaterline);
    h = lerp(h, SeabedY, toBed);

    //The far shore's hills, rising out of the bed past their own wiggling coastline and pierced by the one channel. Behind
    //a branch, so the beach and the lagoon's bed never run their noise.
    float inland = r - ShoreRingRadius(b);
    [branch]
    if (inland > 0.0)
        h += TropicalHills(p, inland, summits) * (1.0 - ChannelMask(b));

    return h;
}

float TropicalHeight(float2 p)
{
    float2 summits = 0.0;
    [branch]
    if (length(p) > RingRadius - RingNoise)
        summits = TropicalSummits(p);

    return TropicalHeightUnder(p, summits);
}
