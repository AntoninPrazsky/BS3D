//InstancedModel.fx: the drain's gold bands (#1287) - a flat ring of brushed gold let into the stone round the funnel, and
//the small one round its hole (FunnelRimsMesh). The owner could not tell what the ring was: metal, plastic or a coat of
//paint on concrete.
//
//WHY IT READ AS PAINT. The band is flat on purpose (#94: a raised lip stood where every released ball crosses), so nothing
//in its shape says metal and the shading has to say all of it. The plain material gave it a yellow diffuse body under a
//mirror of the dome's two-colour ramp: one even tone from end to end, which is what paint looks like. The references drawn
//for the issue put a painted band and a gold one side by side, and four things told them apart:
//
// * THE LIGHT FANS. Metal turned on a lathe is brushed round its circle, and grooves spread a light across themselves and
//   not along: the highlight is a bright streak from the centre outwards, there are two of them, opposite, and between them
//   the metal is dark. They stand where the light and the eye put them, so they glide round the ring as the camera moves;
// * IT IS DARK AS WELL AS BRIGHT. Gold has no body colour: where it mirrors something dark it is brown, near black. A
//   yellow that is never dark is paint;
// * IT IS MADE OF PIECES. Segments with a thin dark joint between them, each lying a hair differently, so each takes the
//   light at its own strength;
// * ITS EDGES AND ITS USE. A line of light along the rim's bevel, dirt in the joint with the stone, the lip the balls roll
//   over rubbed bright, scratches.
//
//No uniform is declared here: where a pixel lies across the band is read from the mesh's texture coordinate (the height off
//the surface and the seam, FunnelRimsMesh's remarks), the alloy is SpecularColor and its polish SpecularAmbientStrength. The
//diffuse colour is the Potato path's alone (PotatoBand) and is not read. After WornMetal.fxh, whose scratches it draws.

//How far the brushing spreads a light: across the grooves and along them, as the half vector's tangent. Along is what makes
//the streak narrow; across is most of a right angle, as brushed metal seen in the references.
static const float GOLD_ACROSS = 0.55;
static const float GOLD_ALONG = 0.13;

//The key light's streak, and the two other lights of the rig's against it
static const float GOLD_KEY_GAIN = 3.2;
static const float GOLD_FILL_GAIN = 1.3;

//The mirrored surroundings: sampled along a fan of normals leaning across the grooves, GOLD_FAN apart
static const float GOLD_FAN = 0.17;

//What a real sky and a real horizon have and the dome's two colours do not: lighter and darker places round the compass.
//How far they move the mirrored light either way, and how many there are (cycles on the unit circle)
static const float GOLD_SURROUNDINGS = 0.8;
static const float GOLD_SURROUNDINGS_SCALE = 1.7;

//How much of their colour the mirrored surroundings keep, on top of PolishedEnvironmentSaturation: gold has almost no blue
//to mirror a blue sky with, and the meadow's made it olive
static const float GOLD_SURROUNDINGS_COLOUR = 0.3;

//And how much the rig's own lights do: the neon city's warm key made the ring copper
static const float GOLD_LIGHT_COLOUR = 0.5;

//What the grooves scatter every way, of the rig's lights and of the sky's and the ground's average: the gold a part of the
//ring shows that no streak and no bright sky falls on. Low, or the ring is one even yellow again.
static const float GOLD_SCATTER_LIGHT = 0.3;
static const float GOLD_SCATTER_SKY = 0.24;

//The alloy seen twice: light that bounced between two grooves has taken the metal's colour twice, so gold's shade is a
//deeper, browner gold and not a grey one. The share of it.
static const float GOLD_DEPTH = 0.28;

//How white it turns edge-on (FresnelSchlick's smoothness, the ceiling a channel rises to): little, being brushed. At 0.6
//the blue rose to the green's height there and the lip went pink.
static const float GOLD_GRAZING = 0.3;

//Old gold, for the three scenes whose stone is as pale and as warm as the metal (the desert, the beach, the savanna:
//ArenaIsland.BLEACHED_SKY_POLISH, as SpecularAmbientStrength): what it is at a polish of nothing. Polished like the others,
//the desert's ring stood 7 dE off its sand where the rest stand 12 and more. The streaks keep their full light, or brown gold
//with a grain along it and no shine is varnished wood.
static const float3 GOLD_OLD = float3(0.50, 0.40, 0.24);

//The segments of the mouth's ring; the hole's is turned from one piece. How far one lies off the next (a normal's lean) and
//how much more or less polished it is.
static const float GOLD_SEGMENTS = 16.0;
static const float GOLD_SEGMENT_LEAN = 0.06;
static const float GOLD_SEGMENT_TONE = 0.2;

//Where the segments begin, as the cosine and sine of half a segment (11.25 degrees): on the axes a joint ran into each of the
//four laser emitters, which stand on the diagonals on every square level (#1296). From here each stands in the middle of one.
static const float2 GOLD_SEGMENT_START = float2(0.98078528, 0.19509032);

//The sheet itself, not quite flat and not polished evenly: what breaks one streak into several, and the references' soft
//bright and dark fans where no streak falls. Cycles along a unit of the circle, the lean, and the tone either way.
static const float GOLD_RIPPLE_SCALE = 0.55;
static const float GOLD_RIPPLE_LEAN = 0.12;
static const float GOLD_RIPPLE_TONE = 0.75;

//The joint between two, half its width in world units, and the bevel beside it
static const float GOLD_JOINT = 0.022;
static const float GOLD_JOINT_BEVEL = 0.05;

//The outer edge, in height off the stone (the band comes down to it at 0.18 a unit): where the dirt in the joint with the
//stone ends, and where the line of light along the bevel does. And how far the bevel leans out.
static const float GOLD_EDGE_DIRT = 0.007;
static const float GOLD_EDGE_BEVEL = 0.019;
static const float GOLD_BEVEL_LEAN = 0.55;

//The lip the balls roll over, rubbed bright: how far in from the mouth, as a share of the band's inner half
static const float GOLD_LIP = 0.22;

//The grooves themselves, near enough to be seen: how many across a world unit, how long one runs, how far one leans
static const float GOLD_GROOVES = 34.0;
static const float GOLD_GROOVE_RUN = 0.9;
static const float GOLD_GROOVE_LEAN = 0.16;

//The patina: brown gathering in soft patches and by the stone, what it does to the mirrored light
static const float3 GOLD_PATINA_TINT = float3(0.42, 0.30, 0.20);

//A seat (#1296): how dark the metal is where the seat itself shuts the light out (1 in the mesh's figure), in the recess
//its fitting stands in and in the line it meets the ring in
static const float GOLD_SEAT_SHUT = 0.88;

struct InlaidGoldInput
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;

    //FunnelRimsMesh: the height off the surface the band lies on, and the seam's kind
    float2 Band : TEXCOORD0;
};

struct InlaidGoldVSOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    float4 OcclusionData : TEXCOORD2;
    float3 LocalPosition : TEXCOORD3;
    float2 Band : TEXCOORD4;
};

InlaidGoldVSOutput InlaidGoldVS(InlaidGoldInput input, InstanceInput instance)
{
    VertexShaderInput plain;
    plain.Position = input.Position;
    plain.Normal = input.Normal;

    VertexShaderOutput main = MainVS(plain, instance);

    InlaidGoldVSOutput output;
    output.Position = main.Position;
    output.WorldPosition = main.WorldPosition;
    output.WorldNormal = main.WorldNormal;
    output.OcclusionData = main.OcclusionData;
    output.LocalPosition = mul(input.Position, Bone).xyz;
    output.Band = input.Band;

    return output;
}

//One light's streak: an ellipse in the half vector, long across the grooves and narrow along them
float BrushedStreak(float3 towards, float3 eye, float3 normal, float3 along, float3 across)
{
    float3 halfway = normalize(towards + eye);
    float facing = max(dot(normal, halfway), 0.05);
    float2 off = float2(dot(halfway, along) / GOLD_ALONG, dot(halfway, across) / GOLD_ACROSS) / facing;

    return exp(-dot(off, off)) * saturate(dot(normal, towards) * 4.0);
}

//The surroundings along one direction: the polished metal's sky without its sun, lighter and darker round the compass
float3 BrushedSurroundings(float3 direction)
{
    float2 compass = direction.xz / max(length(direction.xz), 0.05);
    float place = GradientNoise3(float3(compass * GOLD_SURROUNDINGS_SCALE, direction.y * 1.5 + 4.2));

    float3 surroundings = PolishedSurroundings(direction);
    surroundings = lerp(dot(surroundings, float3(0.2126, 0.7152, 0.0722)), surroundings, GOLD_SURROUNDINGS_COLOUR);

    return surroundings * max(1.0 + 2.0 * GOLD_SURROUNDINGS * place, 0.15);
}

//The gold of one point. p is the place in the part's own frame, turned about its Y: the ring's is the world's but for where
//it stands, and a seat's leans with the funnel's wall, so the frame's X and Z come in as axisX and axisZ. `seat` is a constant
//of the compile, so the ring's program pays nothing for the seats.
float3 InlaidGold(float3 worldPosition, float3 worldNormal, float3 p, float2 band, float3 axisX, float3 axisZ, uniform bool seat)
{
    float radius = length(p.xz);
    float2 outwards = p.xz / max(radius, 1e-3);
    //The ring's angle is taken from a joint, so the one place it wraps is under the joint too. A seat's wraps on its own -X,
    //which the yoke's saddle lies over.
    float2 bearing = seat ? outwards : float2(dot(outwards, GOLD_SEGMENT_START),
        outwards.y * GOLD_SEGMENT_START.x - outwards.x * GOLD_SEGMENT_START.y);
    float azimuth = atan2(bearing.y, bearing.x);

    //A seat's mesh says in the first of the two how shut in it is, and has no run that is the ring's
    float height = seat ? 0.0 : band.x;
    float seam = seat ? 0.0 : band.y;
    float shut = seat ? band.x : 0.0;

    //A pixel's size on the band, in world units and in height: what every mark below is band-limited against
    float2 field = float2(azimuth * radius, radius);
    float footprint = max(length(ddx(p)), length(ddy(p)));
    float footprintAcross = fwidth(radius);
    float heightFootprint = fwidth(height);

    //The mouth's ring (its seam is 1 or 2) or the hole's (0), and where across it the pixel is: the lip is the inner run,
    //where the seam goes from 2 at the mouth to 1 at the crown
    float mouth = step(0.5, seam);
    float fromLip = mouth * saturate(2.0 - seam);
    float collar = mouth * step(1.999, seam);
    float outerRun = mouth * step(seam, 1.001);

    //--- The segments ---------------------------------------------------------------------------------------------
    float turn = (azimuth / 6.2831853 + 0.5) * GOLD_SEGMENTS;
    float segment = seat ? 0.0 : floor(turn); //a seat is turned from one piece
    float2 roll = NoiseHash22(float2(segment, 7.3)) * mouth;
    float jointAt = (0.5 - abs(frac(turn) - 0.5)) * 6.2831853 / GOLD_SEGMENTS * radius;
    float jointDrawn = max(GOLD_JOINT, 0.75 * footprint);
    float joint = saturate((jointDrawn - jointAt) / (0.5 * jointDrawn)) * (GOLD_JOINT / jointDrawn) * mouth;
    float jointSide = frac(turn) < 0.5 ? -1.0 : 1.0;
    float jointBevelDrawn = max(GOLD_JOINT_BEVEL, 1.5 * footprint);
    float jointBevel = saturate(1.0 - jointAt / jointBevelDrawn) * (GOLD_JOINT_BEVEL / jointBevelDrawn) * mouth;

    //--- The edge against the stone ---------------------------------------------------------------------------------
    float dirt = outerRun * (1.0 - smoothstep(GOLD_EDGE_DIRT, GOLD_EDGE_DIRT + max(0.004, heightFootprint), height));
    float bevelDrawn = max(GOLD_EDGE_BEVEL - GOLD_EDGE_DIRT, 1.5 * heightFootprint);
    float bevel = outerRun * saturate(1.0 - abs(height - 0.5 * (GOLD_EDGE_DIRT + GOLD_EDGE_BEVEL)) / bevelDrawn)
        * ((GOLD_EDGE_BEVEL - GOLD_EDGE_DIRT) / bevelDrawn);

    //--- The surface's own frame ------------------------------------------------------------------------------------
    float3 normal = normalize(worldNormal);
    float3 along = outwards.x * axisZ - outwards.y * axisX;
    float3 across = normalize(cross(along, normal));
    across *= dot(across, outwards.x * axisX + outwards.y * axisZ) < 0.0 ? -1.0 : 1.0;

    //The grooves, each leaning its own way, gone where a pixel is wider than a pair of them
    float grooves = GradientNoise3(float3(field.x * GOLD_GROOVE_RUN, field.y * GOLD_GROOVES, segment))
        * saturate(1.5 - 2.0 * GOLD_GROOVES * footprintAcross);

    //The sheet's ripple: the same from the lip to the stone, so its light and dark run outwards as the streaks do. On the
    //circle and not along the arc, which would tear where the angle wraps.
    float ripple = GradientNoise3(float3(outwards * (GOLD_RIPPLE_SCALE * radius), segment * 3.1));

    normal = normalize(normal
        + across * (roll.x * GOLD_SEGMENT_LEAN + grooves * GOLD_GROOVE_LEAN + bevel * GOLD_BEVEL_LEAN)
        + along * (roll.y * GOLD_SEGMENT_LEAN + ripple * GOLD_RIPPLE_LEAN + jointBevel * jointSide * GOLD_BEVEL_LEAN));
    along = normalize(along - normal * dot(along, normal));
    across = normalize(across - normal * dot(across, normal));

    float3 eye = normalize(EyePosition - worldPosition);

    //--- The light ----------------------------------------------------------------------------------------------------
    //The surroundings, blurred across the grooves and sharp along them
    float3 surroundings = 0.0;
    float weights = 0.0;

    [unroll]
    for (int i = -2; i <= 2; i++)
    {
        float weight = exp(-0.35 * i * i);
        float3 leaning = normalize(normal + across * (i * GOLD_FAN));
        surroundings += BrushedSurroundings(reflect(-eye, leaning)) * weight;
        weights += weight;
    }

    surroundings /= weights;

    //The rig's three lights as streaks, the key one behind the weather and what the sun casts
    float sunlight = KeySunlight(worldPosition, normal);
    float3 towardsKey = normalize(KeyLightPosition - worldPosition);
    float3 streaks = DirLight0SpecularColor * (GOLD_KEY_GAIN * sunlight
        * BrushedStreak(towardsKey, eye, normal, along, across));
    streaks += GOLD_FILL_GAIN * (DirLight1SpecularColor * BrushedStreak(-DirLight1Direction, eye, normal, along, across)
        + DirLight2SpecularColor * BrushedStreak(-DirLight2Direction, eye, normal, along, across));

    float3 scatter = DirLight0DiffuseColor * (sunlight * saturate(dot(normal, towardsKey)))
        + DirLight1DiffuseColor * saturate(dot(normal, -DirLight1Direction))
        + DirLight2DiffuseColor * saturate(dot(normal, -DirLight2Direction));
    float3 polish = lerp(GOLD_OLD, 1.0, saturate(SpecularAmbientStrength));
    surroundings *= polish;
    streaks = (streaks + scatter * polish * GOLD_SCATTER_LIGHT) * DirLightStrength
        + (SkyColor + GroundColor) * polish * (0.5 * GOLD_SCATTER_SKY);
    streaks = lerp(dot(streaks, float3(0.2126, 0.7152, 0.0722)), streaks, GOLD_LIGHT_COLOUR);

    //The scene's own lamps (fire, neon), their highlight alone: a metal has no diffuse
    float3 lampDiffuse = 0.0;
    float3 lamps = 0.0;
    AddSceneLights(worldPosition, normal, eye, lampDiffuse, lamps);

    float3 alloy = SrgbToLinear(SpecularColor);
    float3 fresnel = FresnelSchlick(alloy, dot(normal, eye), GOLD_GRAZING);
    float3 light = ((surroundings + streaks) * max(1.0 + GOLD_SEGMENT_TONE * roll.x + GOLD_RIPPLE_TONE * ripple, 0.3) + lamps) * fresnel;
    light *= lerp(1.0, alloy, GOLD_DEPTH);

    //--- Its use ------------------------------------------------------------------------------------------------------
    //The lip rubbed bright, in places (the four seats share one frame, so theirs is the world's place)
    float mottle = GradientNoise3((seat ? worldPosition : p) * 0.9 + 5.1);
    float lip = mouth * (1.0 - smoothstep(0.0, GOLD_LIP, fromLip)) * saturate(0.7 + 1.5 * mottle) * (1.0 - 0.6 * collar);

    //Brown in soft patches and gathering towards the stone
    float nearStone = outerRun * saturate(1.0 - height / 0.05);
    float patina = saturate(0.25 + 1.1 * mottle + 0.55 * nearStone * nearStone) * (1.0 - lip) * 0.7;
    float3 soiled = lerp(1.0, GOLD_PATINA_TINT, saturate(patina + dirt + shut));

    //The scratches: the way the grooves run, and the ones the balls leave rolling over the ring into the drain
    float scratchFootprint = max(fwidth(field.x), fwidth(field.y));
    float scratch = WearScratchLayer(field, WEAR_SCRATCH_CELL_GRAIN, WEAR_SCRATCH_SPREAD_GRAIN, 0.3, scratchFootprint, 2.9)
        + WearScratchLayer(field.yx + 0.37, WEAR_SCRATCH_CELL_ANY, 6.2832, 0.3, scratchFootprint, 8.3);

    light *= soiled * (1.0 + 0.5 * lip) * (1.0 + 0.9 * saturate(scratch)) * (1.0 - 0.85 * joint) * (1.0 - 0.6 * dirt)
        * (1.0 - GOLD_SEAT_SHUT * shut);

    return light;
}

float4 InlaidGoldPS(InlaidGoldVSOutput input, FRONT_FACE(isFrontFace)) : COLOR
{
    FRONT_FACE_BEGIN(isFrontFace)

    //The mesh's normals look up, out of the surface, and its triangles are wound the other way round (it is drawn with
    //culling off, WindingCheck's named exception): the back face is the one seen from above
    float3 light = InlaidGold(input.WorldPosition, isFrontFace ? -input.WorldNormal : input.WorldNormal, input.LocalPosition,
        input.Band, float3(1.0, 0.0, 0.0), float3(0.0, 0.0, 1.0), false);

    return ApplySeaSubmerge(float4(light, 1.0), input.WorldPosition);
}

technique InstancedInlaidGold
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL InlaidGoldVS();
        PixelShader = compile PS_SHADERMODEL InlaidGoldPS();
    }
};

//THE SEATS OF THE FOUR LASER EMITTERS (#1296, LaserEmitterMesh.Part.Seat): small turned pieces of the same gold, screwed to
//the ring's inner run. Wound as every mesh is, so the front face is the one seen, and turned about an axis of their own.
struct InlaidGoldSeatVSOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 WorldNormal : TEXCOORD1;
    float4 OcclusionData : TEXCOORD2;
    float3 LocalPosition : TEXCOORD3;
    float2 Band : TEXCOORD4;
    float3 AxisX : TEXCOORD5;
    float3 AxisZ : TEXCOORD6;
};

InlaidGoldSeatVSOutput InlaidGoldSeatVS(InlaidGoldInput input, InstanceInput instance)
{
    InlaidGoldVSOutput ring = InlaidGoldVS(input, instance);

    InlaidGoldSeatVSOutput output;
    output.Position = ring.Position;
    output.WorldPosition = ring.WorldPosition;
    output.WorldNormal = ring.WorldNormal;
    output.OcclusionData = ring.OcclusionData;
    output.LocalPosition = ring.LocalPosition;
    output.Band = ring.Band;
    output.AxisX = instance.WorldRow1.xyz;
    output.AxisZ = instance.WorldRow3.xyz;

    return output;
}

float4 InlaidGoldSeatPS(InlaidGoldSeatVSOutput input) : COLOR
{
    float3 light = InlaidGold(input.WorldPosition, input.WorldNormal, input.LocalPosition, input.Band, input.AxisX, input.AxisZ, true);

    return ApplySeaSubmerge(float4(light, 1.0), input.WorldPosition);
}

technique InstancedInlaidGoldSeat
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL InlaidGoldSeatVS();
        PixelShader = compile PS_SHADERMODEL InlaidGoldSeatPS();
    }
};
