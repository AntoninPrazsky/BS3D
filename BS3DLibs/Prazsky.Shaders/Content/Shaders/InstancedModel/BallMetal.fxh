//===================================================================================================
//ANODISED METAL (#306): thirteen alloys, not thirteen mirrors. #272 proposed chrome and named its own
//fatal objection in the same breath - a near-mirror dilutes its own tint by construction - and that
//objection is correct AS STATED. A mirror has no albedo, so thirteen chrome balls are thirteen balls
//the same colour, and the game cannot afford that.
//
//BUT IT IS ONLY TRUE OF A WHITE METAL. A metal's colour lives in what it does to the light it
//REFLECTS: its reflectance at normal incidence IS its colour, which is why gold reflects gold. So the
//tint becomes F0 and there is NO DIFFUSE TERM AT ALL - every photon leaving this surface bounced off
//it. Gold, copper, brass, oxidised titanium, gunmetal, thirteen of them, each mirroring the same dome
//in its own colour.
//
//THE SKY IS THE ALBEDO NOW, WHICH IS THE SAME FAULT THE FILM HAS BY ANOTHER ROAD, and it takes the
//same departure from physics. A red metal under a blue sky is tint x sky = nearly black; #258 found
//exactly this for a red film over the meadow and its answer applies unchanged - take the environment
//as a BRIGHTNESS and not as a colour (Rec. 709 luminance, then multiplied by the alloy). What is NOT
//given up is the grazing rim: Fresnel rises to a full mirror there whatever the metal, so the sky's
//real colour comes back at the silhouette, where it is physically right and where it cannot be
//mistaken for the ball's own hue. The blend between the two IS Schlick's own shape, so nothing is
//bolted on: the body is tinted-by-luminance, the rim is the honest mirror.
//
//THE ROTATION CUE IS THE REAL DESIGN PROBLEM OF THIS STYLE and it is not optional (contract point 6). A
//perfect mirror sphere spinning looks IDENTICAL frame to frame - the reflection is view- and
//world-dependent and nothing on the surface turns. So the metal is BRUSHED: fine parallel ridges in
//OBJECT space, which give the highlight something to travel over as the ball turns and read as turned
//metal rather than as a chrome bead. It is also a figure in the NORMAL rather than in the colour,
//which is the lesson #305 and #311 paid for together - see WoolPS's header.
//===================================================================================================

//Wave count of the brush grain over the ball. High: a brushed finish is many fine parallel lines, and
//each octave's band limit fades it out as the ball shrinks, its slope going into the streak instead
//(MetalSkyBrushed, #1216).
float MetalBrushFrequency;

//Peak height of a brush ridge in world units. Very small - this is a polish direction, not a corrugation,
//and anything deep enough to see as ridges stops being brushed metal and becomes a screw thread.
float MetalBrushDepth;

//How much of the environment the surface mirrors. The one figure the C# side states, because it decides
//how bright a cluster of these is against its backdrop and there is no diffuse term underneath to carry
//the ball if it is set too low.
float MetalReflectance;

//The brush direction. The wave runs along it, so the RIDGES run ACROSS it - fine parallel lines, which is
//what brushing leaves - and every octave of the grain shares it (see MetalPS).
static const float3 MetalBrushA = float3(0.31, 0.88, 0.36);

//The four octaves of the brush along it: each one's frequency as a multiple of MetalBrushFrequency and its
//share of MetalBrushDepth (the shares sum to one, so the depth is the peak height).
static const float4 MetalBrushOctaves = float4(1, 1.61, 2.63, 4.27);
static const float4 MetalBrushWeights = float4(0.36, 0.28, 0.21, 0.15);

//And a direction PERPENDICULAR to it, which is a correction and not a tuning (#336). This used to be
//(0.27, 0.91, 0.31) - a few degrees off MetalBrushA - carrying a second octave at 1.73x the frequency.
//TWO NEAR-PARALLEL WAVES OF DIFFERENT FREQUENCY BEAT, and a beat is a row of blobs: that is exactly the
//"small bumps on the ball" the owner reported, and no change of frequency could have fixed it, because
//the fault was the interference and not the scale. Perpendicular, this wave does the one job a second
//direction is good for here - varying how deep the scratches bite ALONG their length.
static const float3 MetalBrushB = float3(0.943, -0.332, 0.0);

//How far the scratch depth swings along a scratch's length, and how quickly. Low frequency on purpose:
//what this expresses is that a brush is not a comb - it bites hard in places and skips in others, so a
//line fades in, runs and dies instead of circling the ball at one depth.
static const float MetalScratchVariation = 0.55;
static const float MetalScratchLengthFrequency = 5.0;

//===================================================================================================
//THE ENVIRONMENT A METAL NEEDS, AND WHY SkyRadiance IS NOT IT (#336). That function is a LINEAR RAMP
//from the ground colour to the sky colour across the whole 180 degrees. That is exactly right for an
//AMBIENT term - it is what a diffuse surface integrates - and it is the reason this style read as a
//flat, softly lit sphere with no gloss in it: a smooth sphere reflecting a smooth gradient has nothing
//anywhere on it that is sharp.
//
//A polished surface does not INTEGRATE its environment, it SHOWS it, and an outdoor scene has exactly
//two hard things in it: the HORIZON, which is an edge and not a ramp, and the SUN, which is a small
//object thousands of times brighter than the sky around it. Neither exists in a gradient, so no amount
//of reflectance was ever going to make one appear - which is why "make it glossier" is answered here
//rather than at MetalReflectance.
//
//It is local to this style DELIBERATELY. SkyRadiance is the ambient every other surface in the game
//integrates, and sharpening it there would draw a horizon line across the ground, the island, the
//cannon and all nine other ball styles.
//===================================================================================================

//How sharp the horizon is in the reflection, in the direction's own y. Not zero: a real horizon at this
//distance is a couple of degrees of haze, and a step function on a curved mirror aliases - and dead
//sharp it stops reading as a reflection and starts reading as a two-tone paint job.
static const float MetalHorizonEdge = 0.075;

//And how far the ground half is taken down. GroundColor is an AMBIENT BOUNCE colour - what the ground
//sends back up into a diffuse integral - which is a good deal brighter than the ground's own face, so
//used raw as a reflection it put the LOWER half of every ball brighter than the sky above it. That is
//upside down: outdoors the sky is the light source and the ground is what it falls on, and a mirror ball
//with a bright bottom and a dark top reads as anything but metal.
static const float MetalGroundDarkening = 0.5;

//The sun in the reflection: a tight core inside a broader lobe, which is what a reflected sun looks like
//on a surface that is polished but not a mirror - and is where most of this style's gloss now comes from.
//The gain is against the key light's own specular colour, so a dusk dome reflects a dusk sun.
static const float MetalSunSharpness = 900.0;
static const float MetalSunHaloSharpness = 45.0;
static const float MetalSunHaloWeight = 0.12;
static const float MetalSunGain = 9.0;

float3 MetalSky(float3 direction)
{
    float3 sky = lerp(GroundColor * MetalGroundDarkening, SkyColor,
        smoothstep(-MetalHorizonEdge, MetalHorizonEdge, direction.y));

    float towards = saturate(dot(direction, SunDirection));
    float disc = pow(towards, MetalSunSharpness) + MetalSunHaloWeight * pow(towards, MetalSunHaloSharpness);

    return sky + DirLight0SpecularColor * disc * MetalSunGain;
}

//===================================================================================================
//THE BRUSH A PIXEL CANNOT HOLD STREAKS THE REFLECTION (#1216). Each brush octave fades out as the ball
//shrinks (ReliefOctave's band limit, which is what keeps the lines from boiling), and before this the
//tilt it took away went with it: the reflection of a far ball was a clean mirror with a pinpoint sun,
//while the same ball close up was brushed. Measured, three of the four octaves are gone at the play
//camera, so a metal cluster in play showed almost none of what made it brushed metal.
//
//A brushed finish seen from afar is what its scratches AVERAGE to, and a pixel over many scratches
//averages their reflections: the highlight is smeared ACROSS the scratches into a streak, which is the
//look a brushed sphere has from across a room. So the slope each octave loses to its band limit is
//handed to the reflection as a spread along the brush's own gradient (the direction the scratch tilts
//the normal), and the sun and the horizon are blurred by exactly that much. What the pixels can hold is
//drawn as lines and what they cannot is drawn as streak, and the two add up to the same surface at
//every size, because the lost and the kept variance sum to the brush's whole.
//
//The streak is per-axis Gaussian: a Phong lobe pow(cos, n) is, near its peak, a Gaussian of variance
//1 / (4n) in the slope of the normal that would reflect the light into the eye, and blurring it by the
//lost slope adds the two variances along the brush and leaves the other axis alone. Scaled by the ratio
//of the widths, so the streak carries the energy the pinpoint did instead of brightening as it grows.
//===================================================================================================

//A Phong lobe of exponent `power`, blurred by `spread` (a slope variance) along the axis whose slope is
//`along`; `across` is the slope on the other axis. Equal to exp(-2 power theta^2), which is
//pow(cos(2 theta), power) near its peak, when nothing is spread.
float MetalStreakLobe(float along, float across, float power, float spread)
{
    float own = 0.25 / power;
    float wide = own + spread;

    return sqrt(own / wide) * exp(-0.5 * (along * along / wide + across * across / own));
}

//MetalSky for the brushed ball: the sky with its horizon blurred by `horizonSpread` (a deviation in the
//reflected direction's y) and the sun as two streak lobes. `along` and `across` are the half vector's
//slopes off the normal along the brush's gradient and across it, `spread` the lost slope variance, and
//`horizonEdge` the horizon's own width and `groundDarkening` how far the ground is taken down (MetalHorizonEdge and
//MetalGroundDarkening; the neon city's, MetalSkylineHorizonEdge and MetalSkylineGroundDarkening).
float3 MetalSkyBrushed(float3 direction, float along, float across, float spread, float horizonSpread, float horizonEdge,
    float groundDarkening)
{
    //A smoothstep from -e to e is close to a Gaussian edge of deviation e / 2.3, so the two widths add
    //in quadrature there
    float edge = sqrt(horizonEdge * horizonEdge + 5.29 * horizonSpread * horizonSpread);

    float3 sky = lerp(GroundColor * groundDarkening, SkyColor, smoothstep(-edge, edge, direction.y));

    float disc = MetalStreakLobe(along, across, MetalSunSharpness, spread)
        + MetalSunHaloWeight * MetalStreakLobe(along, across, MetalSunHaloSharpness, spread);

    return sky + DirLight0SpecularColor * disc * MetalSunGain;
}

//===================================================================================================
//THE NEON CITY IN THE REFLECTION (#1353). MetalSky is an outdoor scene's two hard things, the horizon and the sun,
//and under the neon city's dusk dome that left a brushed ball two flat halves: a lit sky over a dark ground, split by
//the one sharp edge on it. The brush is drawn as what it does to a reflection, and a reflection that is flat on
//either side of a step has nothing for the lines to tilt but the step itself, so all of the brush gathered into a
//sawtooth along the horizon and the rest of the ball was one colour (the owner: hard glints, "teeth" in the sharp
//light, the brushing hidden in solid colour).
//
//What surrounds the cluster there is not an outdoor sky but the city: towers on every side whose lit windows fill
//the view from well below the island to well above it, in the two neon colours. So in the neon city the metal
//mirrors that instead: a broad glow round its horizon, strongest a little below it and fading smoothly into the
//night above and the streets below, swinging slowly between the neons and from block to block round the ball, over
//a dome whose horizon is softened to match. A reflection that changes everywhere and steps nowhere is what makes a
//brush show over the whole ball: each line tilts it into a slightly other brightness, close up as lines and from
//afar as the streak, with no edge to break into teeth. Off (0) in every other scene, which keeps MetalSky as it was.
//===================================================================================================

//The glow's radiance; 0 everywhere but the neon city (NeonConfig.MetalSkyline, through BallRenderSet.ApplyScene).
float MetalSkyline;

//The two neon colours it swings between (linear, the city's own pair, each scaled to unit luminance on the C# side so
//the swing is in hue and not in brightness).
float3 MetalSkylineCyan;
float3 MetalSkylineMagenta;

//Where the glow is strongest, in the reflected direction's y, and how far it reaches either side (a Gaussian's
//deviation): the lit faces a little below the island's level, reaching up past the cluster and down to the streets.
static const float MetalSkylineCentre = -0.25;
static const float MetalSkylineReach = 0.4;

//How many times round the horizon the colour swings from one neon to the other, and the brightness from block to
//block, and how far. Few and smooth: a mirror sphere shows the whole ring in its disc, so a ball at the play view's
//size still shows a handful of lobes, and a sinusoid has no edge to alias.
static const float MetalSkylineHueLobes = 3.0;
static const float MetalSkylineBlockLobes = 7.0;
static const float MetalSkylineBlockSwing = 0.45;

//The dome's own horizon in the neon city: soft, so the step from sky to ground is a slope the brush shows on and not
//an edge it breaks into teeth (against MetalHorizonEdge's day horizon of a couple of degrees), over a ground taken
//down less than by day: below the cluster is the lit city and not a sunlit field's shade, and the play view looks up
//at the balls, so the half of each ball it sees most mirrors what lies below. Halved, as by day, it left the dark
//colours near black in the shaded lower rows.
static const float MetalSkylineHorizonEdge = 0.3;
static const float MetalSkylineGroundDarkening = 0.7;

//The glow in a reflected direction
float3 MetalSkylineGlow(float3 direction)
{
    float height = (direction.y - MetalSkylineCentre) / MetalSkylineReach;
    float band = exp(-0.5 * height * height);

    //Whole lobes round the circle, so the two ends of atan2 meet and its seam draws nothing. Both swings fade with the
    //direction's distance from the vertical, where every lobe meets in a point: unfaded, a ray straight down or up drew a
    //pinwheel of them, and atan2 there is the one place the angle is undefined
    float around = atan2(direction.z, direction.x);
    float ring = length(direction.xz);
    float hue = 0.5 + 0.5 * ring * sin(around * MetalSkylineHueLobes);
    float blocks = 1 + MetalSkylineBlockSwing * ring * sin(around * MetalSkylineBlockLobes + 1.3);

    return lerp(MetalSkylineCyan, MetalSkylineMagenta, hue) * (MetalSkyline * band * blocks);
}

//How bright the direct lights' highlight is on the metal, tinted by the alloy like everything else it
//reflects. Under 1 because the environment is the main event here and a metal that answers the three-light
//rig as strongly as it answers the sky reads as a plastic ball with a lot of gloss.
static const float MetalHighlight = 0.6;

//How far down the alloy's own hue F0 is allowed to go. WITHOUT THIS THE BLACK BALL IS NOT A BALL: Type8's
//tint is a 0.045 grey, and a mirror that reflects 4.5% of a dim sky is a hole in the picture. The floor is
//taken along the tint's OWN HUE at full brightness, so it lifts the dark types into a gunmetal without
//turning any of the coloured ones grey.
static const float MetalF0Floor = 0.16;

//How hard the reflection is crowded into the silhouette on its way from tinted body to honest mirror.
//Schlick's own exponent - this is the standard curve and not a tuned one.
static const float MetalGrazingPower = 5.0;

//The metal's whole shading, with the colour cue's switch (#737) passed as a literal, as PatternShade takes it:
//MetalPS below compiles to what it was before the cue existed.
float4 MetalShade(PatternVertexShaderOutput input, bool motifCue, ColourCuePaint cue)
{
    float radius = max(length(input.ObjectPosition), 1e-5);
    float3 direction = input.ObjectPosition / radius;

    //Contract point 1.
    float dissolveNoise = DissolveNoise(floor(input.Position.xy / DissolvePixelSize));
    clip(input.Dissolve >= 0 ? dissolveNoise - input.Dissolve : -input.Dissolve - dissolveNoise);

    float footprint = (length(ddx(input.WorldPosition)) + length(ddy(input.WorldPosition))) / radius;

    //Contract point 6: the brush, in object space, so it turns with the ball.
    //
    //FOUR OCTAVES ALONG ONE DIRECTION, which is what makes them LINES. Collinear sines sum into a
    //one-dimensional profile, and a one-dimensional profile on a surface is a set of parallel grooves of
    //unequal depth and spacing - a wire brush's own signature. Put the octaves on DIFFERENT directions,
    //as this did, and they interfere into blobs instead (see MetalBrushB). The ratios are irrational-ish
    //so the profile never repeats, and each octave band-limits itself as ReliefOctave does, so the finest
    //drop out as the ball recedes - and what they drop is handed to the reflection as a streak below
    //(#1216), so the ball stays brushed at every size.
    //
    //Written as four lanes of one vector rather than four ReliefOctave calls (the same arithmetic) so the
    //octaves the grain keeps and the octaves the streak takes are one list and cannot drift apart.
    float4 brushFrequency = MetalBrushFrequency * MetalBrushOctaves;
    float4 brushKept = saturate(1 - footprint * brushFrequency / 3.14159265);
    float brushCoordinate = dot(direction, MetalBrushA);

    float grain = dot(MetalBrushWeights * brushKept, sin(brushCoordinate * brushFrequency));

    //How hard the brush bit, varying ACROSS the scratches so it varies along their length.
    float bite = lerp(1 - MetalScratchVariation, 1,
        0.5 + 0.5 * ReliefOctave(direction, MetalBrushB, MetalScratchLengthFrequency, footprint));

    grain *= bite;

    float3 smoothNormal = normalize(input.WorldNormal);
    float3 worldNormal = PerturbNormalFromHeightAtAnySize(smoothNormal, input.WorldPosition, grain * MetalBrushDepth);
    float3 eyeVector = normalize(EyePosition - input.WorldPosition);

    //THE SLOPE THE BAND LIMIT TOOK (#1216, see MetalSkyBrushed's header): each octave's slope variance
    //(amplitude times frequency, squared, halved for a sine) times the share its fade removed, 1 - kept^2,
    //so what the grain keeps above and what is lost here add up to the whole brush.
    float4 brushSlope = MetalBrushWeights * brushFrequency;
    float lostOctaves = 0.5 * dot(brushSlope * brushSlope, 1 - brushKept * brushKept);

    //Into world slope: the octaves are waves in the brush coordinate s = dot(direction, MetalBrushA),
    //whose gradient over the surface is the tangential part of MetalBrushA over the radius - known in
    //object space without a rotation (its length), while its DIRECTION in world space is read off the
    //screen the way PerturbNormalFromHeight reads a height's. Where the gradient vanishes (the brush's two
    //poles, which the scratches circle) nothing is spread, so the direction's own breakdown there is moot.
    float gradientSquared = saturate(1 - brushCoordinate * brushCoordinate) / (radius * radius);
    float spread = lostOctaves * gradientSquared * (MetalBrushDepth * bite) * (MetalBrushDepth * bite);

    float3 dpdx = ddx(input.WorldPosition);
    float3 dpdy = ddy(input.WorldPosition);
    float3 r1 = cross(dpdy, smoothNormal);
    float3 r2 = cross(smoothNormal, dpdx);
    float3 brushAxis = sign(dot(dpdx, r1)) * (ddx(brushCoordinate) * r1 + ddy(brushCoordinate) * r2);
    brushAxis -= worldNormal * dot(brushAxis, worldNormal);
    brushAxis *= rsqrt(max(dot(brushAxis, brushAxis), 1e-30));
    float3 brushAcross = cross(worldNormal, brushAxis);

    //The sun's half vector as slopes off the normal along and across that axis, and how far the spread
    //swings the reflected direction's height, which is what blurs the horizon: a tilt e along the axis
    //turns the mirror direction by 2e((axis.eye)n + (n.eye)axis).
    float3 sunHalfway = SunDirection + eyeVector;
    sunHalfway *= rsqrt(max(dot(sunHalfway, sunHalfway), 1e-12));
    float sunFacing = max(dot(sunHalfway, worldNormal), 1e-3);
    float sunAlong = dot(sunHalfway, brushAxis) / sunFacing;
    float sunAcross = dot(sunHalfway, brushAcross) / sunFacing;
    float horizonSpread = 2 * sqrt(spread)
        * abs(dot(brushAxis, eyeVector) * worldNormal.y + dot(worldNormal, eyeVector) * brushAxis.y);

    float3 primary = SrgbToLinear(PatternPrimaryColor);

    //The alloy: the tint as reflectance at normal incidence, floored along its own hue so the dark types
    //are gunmetal rather than holes. See MetalF0Floor.
    float peak = max(primary.r, max(primary.g, primary.b));
    float3 f0 = max(primary, primary / max(peak, 1e-3) * MetalF0Floor);

    //A painted cue (#737) is ENAMEL in the alloy: the figure and the ground are the reflectance scaled, a darker or a
    //brighter metal, because a metal's colour is what it reflects and there is no body under it to dye. Scaled from
    //the FLOORED reflectance, not dyed before the floor: floored afterwards, the dark types' figure and ground would
    //both come up to the one gunmetal and the figure would be gone. The scales average to 1 over the ball, and the
    //glow takes the same scale, so the ball as a whole reflects and radiates what it did.
    float3 glowDye = primary;

    if (motifCue)
    {
        float cueScale = ColourCueInkScale(ColourCueMotif(direction, footprint, cue), cue);

        glowDye = primary * cueScale;
        f0 = min(f0 * cueScale, 1);
    }

    //The three-light rig and the scene's own point lights, accumulated exactly as ShadePixel does it so a
    //campfire or the city's neon lights a metal ball the way it lights everything else. Only the SPECULAR
    //half is kept: a metal has no diffuse, which is the single biggest cue that it is one.
    float3 diffuse = 0;
    float3 specular = 0;

    AddLight(normalize(KeyLightPosition - input.WorldPosition), DirLight0DiffuseColor, DirLight0SpecularColor, worldNormal, eyeVector, diffuse, specular);

    specular *= KeySunlight(input.WorldPosition, worldNormal);

    AddLight(-DirLight1Direction, DirLight1DiffuseColor, DirLight1SpecularColor, worldNormal, eyeVector, diffuse, specular);
    AddLight(-DirLight2Direction, DirLight2DiffuseColor, DirLight2SpecularColor, worldNormal, eyeVector, diffuse, specular);

    specular *= DirLightStrength;

    AddSceneLights(input.WorldPosition, worldNormal, eyeVector, diffuse, specular);

    //The environment, along the mirror direction. Tinted by LUMINANCE at the body and left honest at the
    //rim, blended on Schlick's own curve - see the header for why that is not a compromise but the whole
    //design.
    //In the neon city (#1353) over a soft horizon and with the city's glow round it, see MetalSkylineGlow's header
    float3 mirrored = reflect(-eyeVector, worldNormal);
    bool neonCity = MetalSkyline > 0;
    float3 environment = MetalSkyBrushed(mirrored, sunAlong, sunAcross, spread, horizonSpread,
        neonCity ? MetalSkylineHorizonEdge : MetalHorizonEdge, neonCity ? MetalSkylineGroundDarkening : MetalGroundDarkening);

    [branch]
    if (neonCity)
        environment += MetalSkylineGlow(mirrored);
    float grazing = pow(1 - saturate(dot(worldNormal, eyeVector)), MetalGrazingPower);

    float3 reflection = lerp(f0 * dot(environment, float3(0.2126, 0.7152, 0.0722)), environment, grazing);

    float occlusion = SurfaceOcclusion(input.WorldPosition, worldNormal, input.OcclusionData);

    float4 shaded = float4((reflection * MetalReflectance + specular * f0 * MetalHighlight) * occlusion, 1);

    //Contract point 2, through BallEmission (#303): the resting glow follows the occlusion, the beat's
    //swing punches through. A painted cue glows in its inks (#737), as on the wool: see WoolShade.
    shaded.rgb += BallEmission(glowDye, input.WorldPosition, occlusion);

    //Contract point 3, both meanings, PatternPS's arithmetic.
    [branch]
    if (RippleStrength > 0)
    {
        float amount = abs(input.Ripple);

        float3 lit = shaded.rgb + lerp(primary / max(peak, 1e-3), 1.0, RippleWhiten) * (RippleStrength * amount);
        float3 alarmed = lerp(shaded.rgb, RippleAlarmColor * RippleAlarmBrightness, amount * RippleAlarmCoverage);

        shaded.rgb = input.Ripple < 0 ? alarmed : lit;
    }

    //Contract point 5.
    shaded = ApplySeaSubmerge(shaded, input.WorldPosition);

    return ApplyKillPlaneFade(shaded, input.WorldPosition);
}

float4 MetalPS(PatternVertexShaderOutput input) : COLOR
{
    return MetalShade(input, false, (ColourCuePaint)0);
}

technique InstancedModelMetal
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL PatternVS();
        PixelShader = compile PS_SHADERMODEL MetalPS();
    }
};
