//THE SUN'S SHADOW ON OPEN GROUND UNDER A LOW SUN (#1435): the map of Shadows.fxh read the way a long shadow looks. The
//savanna's grass alone reads it so far; every other receiver reads SunShadow, whose edge is three texels wide wherever
//its caster stands. That edge is right on the island and wrong on a hillside a hundred units behind the tree: a hard
//outline drawn that far across a slope reads as paint running down it, or as a picture stretched over it (the owner).
//
//Three things change with the way the light has come past whatever cast the shadow (the gap):
//  - THE EDGE WIDENS. The sun is a disc, so a point at the edge sees part of it, over a band as wide as the gap times
//    the sun's width. SOFT_SHADOW_SPREAD draws it wider than the bare disc: the low sun stands in a bright haze that
//    lights the edge too, and the tips of the grass stand at every height in it.
//  - THE SHADOW THINS, for the same haze: SoftShadowThins.
//  - IT TAKES ONLY LIGHT THE GROUND HAD. That one is the receiver's: see SoftShadowGrip.
//
//Include after Shadows.fxh. The receiver calls it under the same [branch] on ShadowStrength as SunShadow.

//How much of the map's UV (x and y) and of its depth (z) a world unit across the light and along it is
//(SunShadowMap.PerUnit), pushed with the map's casters.
float3 SoftShadowPerUnit;

//How the shadow thins with its gap: x the share of it gone with every unit, y the most that goes. Savanna's config picks
//the two (SavannaSceneConfig.ShadowThins): half gone for a shadow come from far off, or all of it for a clean hill.
float2 SoftShadowThins;

//Half the sun's angular width, in radians (GLASS_SHADOW_SUN_WIDTH is the whole), and how many times wider the edge is drawn.
static const float SOFT_SHADOW_SPREAD = 4.0;
static const float SOFT_SHADOW_SLOPE = 0.5 * GLASS_SHADOW_SUN_WIDTH * SOFT_SHADOW_SPREAD;

//How far round a point its casters are looked for, in world units across the light: the edge of a shadow come some 190
//units, farther than any gap the map holds on ground the savanna's play camera sees.
static const float SOFT_SHADOW_SEARCH = 3.5;

//The edge's half width, in texels, where the wide read begins to take over from the map's own box, and where it has.
static const float SOFT_SHADOW_FROM_TEXELS = 1.0;
static const float SOFT_SHADOW_WHOLE_TEXELS = 2.5;

//SunShadow's own place in the map and its own 4 x 4 read, said again here. Shadows.fxh says why each is as it is, and a
//change to either there belongs here too (SoftShadowSourceTests holds the two to each other): written as functions both
//files call, they changed the compiled programs of the thirteen other effects that read the map.
//The place: its UV, its own depth, and in w the depth a caster has to stand nearer the sun than to shade it.
float4 SoftShadowLookup(float3 worldPosition, float3 normal, float ndotl)
{
    float3 lookup = worldPosition + normal * (ShadowTexelWorld * SHADOW_NORMAL_OFFSET_TEXELS * sqrt(1.0 - ndotl * ndotl));
    float4 lp = mul(float4(lookup, 1.0), ShadowViewProjection);
    float bias = ShadowBias * (1.0 + 2.5 * (1.0 - ndotl));
    return float4(lp.x * 0.5 + 0.5, 0.5 - lp.y * 0.5, lp.z, lp.z - bias);
}

//The texels round it, block[y][x], and the weight of each column and row in the 3-wide box slid by the place's fraction.
void SoftShadowBlock(float2 uv, out float4 block[4], out float4 weightX, out float4 weightY)
{
    float2 texelPosition = uv / ShadowTexel - 0.5;
    float2 texelBase = floor(texelPosition);
    float2 fraction = texelPosition - texelBase;
    weightX = float4(1.0 - fraction.x, 1.0, 1.0, fraction.x);
    weightY = float4(1.0 - fraction.y, 1.0, 1.0, fraction.y);
#if OPENGL
    [unroll]
    for (int y = 0; y < 4; y++)
    {
        [unroll]
        for (int x = 0; x < 4; x++)
            block[y][x] = tex2Dlod(ShadowSampler, float4((texelBase + float2(x - 1, y - 1) + 0.5) * ShadowTexel, 0.0, 0.0)).r;
    }
#else
    float4 topLeft = ShadowMap.GatherRed(ShadowSampler, texelBase * ShadowTexel);
    float4 topRight = ShadowMap.GatherRed(ShadowSampler, texelBase * ShadowTexel, int2(2, 0));
    float4 bottomLeft = ShadowMap.GatherRed(ShadowSampler, texelBase * ShadowTexel, int2(0, 2));
    float4 bottomRight = ShadowMap.GatherRed(ShadowSampler, texelBase * ShadowTexel, int2(2, 2));
    block[0] = float4(topLeft.w, topLeft.z, topRight.w, topRight.z);
    block[1] = float4(topLeft.x, topLeft.y, topRight.x, topRight.y);
    block[2] = float4(bottomLeft.w, bottomLeft.z, bottomRight.w, bottomRight.z);
    block[3] = float4(bottomLeft.x, bottomLeft.y, bottomRight.x, bottomRight.y);
#endif
}

#if !OPENGL
//Points spread evenly over a unit disc (a sunflower's: the square root of the rank out, the golden angle round), the
//casters' search on 16 and the edge on 24. The same for every pixel: a pattern turned from pixel to pixel is grain that
//crawls as the lens moves, and with every read below blended across its texel there is no step left for it to hide.
static const float2 SOFT_SHADOW_SEARCH_DISC[16] =
{
    float2(0.17678, 0.00000), float2(-0.22577, 0.20683), float2(0.03456, -0.39377), float2(0.28457, 0.37117),
    float2(-0.52222, -0.09237), float2(0.49470, -0.31469), float2(-0.16547, 0.61553), float2(-0.31556, -0.60759),
    float2(0.68464, 0.25003), float2(-0.71226, 0.29401), float2(0.34335, -0.73373), float2(0.25373, 0.80893),
    float2(-0.76475, -0.44318), float2(0.89713, -0.19724), float2(-0.54750, 0.77877), float2(-0.12649, -0.97609)
};
static const float2 SOFT_SHADOW_DISC[24] =
{
    float2(0.14434, 0.00000), float2(-0.18434, 0.16887), float2(0.02822, -0.32151), float2(0.23235, 0.30306),
    float2(-0.42639, -0.07542), float2(0.40392, -0.25694), float2(-0.13510, 0.50257), float2(-0.25766, -0.49610),
    float2(0.55901, 0.20415), float2(-0.58155, 0.24006), float2(0.28035, -0.59909), float2(0.20717, 0.66049),
    float2(-0.62441, -0.36186), float2(0.73251, -0.16104), float2(-0.44704, 0.63587), float2(-0.10328, -0.79697),
    float2(0.63402, 0.53434), float2(-0.85318, 0.03529), float2(0.62233, -0.61931), float2(-0.04163, 0.90043),
    float2(-0.59215, -0.70959), float2(0.93803, 0.12621), float2(-0.79479, 0.55300), float2(0.21718, -0.96540)
};

//The four texels round a place in the map, as a gather returns them (its components' order is in Shadows.fxh), and where
//in them the place lies.
float4 SoftShadowTexels(float2 uv, out float2 fraction)
{
    float2 position = uv / ShadowTexel - 0.5;
    float2 corner = floor(position);
    fraction = position - corner;
    return ShadowMap.GatherRed(ShadowSampler, (corner + 1.0) * ShadowTexel);
}
#endif

//x: the sunlight factor SunShadow returns, the ceiling's glass and ShadowStrength in it. y: the gap, in world units, 0
//where nothing stands between the point and the sun.
float2 SoftSunShadow(float3 worldPosition, float3 normal, float3 sunDirection)
{
    float glass = CeilingGlassShadow(worldPosition, sunDirection);
    float ndotl = saturate(dot(normal, sunDirection));
    float4 at = SoftShadowLookup(worldPosition, normal, ndotl);

    if (any(at.xy < 0.0) || any(at.xy > 1.0) || at.z > 1.0) return float2(1.0 - (1.0 - glass) * ShadowStrength, 0.0);

    //The map's own box first, SunShadow's: the whole of the shadow close to its caster, where the edge is narrower than it
    float4 block[4];
    float4 weightX, weightY;
    SoftShadowBlock(at.xy, block, weightX, weightY);

    //found: how many texels hold a caster, and how far before the point they stand, summed
    float lit = 0.0;
    float2 found = float2(0.0, 0.0);
    [unroll]
    for (int y = 0; y < 4; y++)
    {
        float4 open = step(at.w, block[y]);
        lit += dot(open, weightX) * weightY[y];
        found += float2(dot(1.0 - open, 1.0), dot(1.0 - open, at.z - block[y]));
    }
    lit /= 9.0;

#if !OPENGL
    //The casters round the point, at the widest the edge can be
    [unroll]
    for (int i = 0; i < 16; i++)
    {
        float2 fraction;
        float4 texels = SoftShadowTexels(at.xy + SOFT_SHADOW_SEARCH_DISC[i] * SOFT_SHADOW_SEARCH * SoftShadowPerUnit.xy, fraction);
        float4 shut = 1.0 - step(at.w, texels);
        found += float2(dot(shut, 1.0), dot(shut, at.z - texels));
    }
#endif

    if (found.x < 0.5) return float2(1.0 - (1.0 - glass) * ShadowStrength, 0.0);
    float gap = found.y / (found.x * SoftShadowPerUnit.z);

#if !OPENGL
    //And the edge as wide as their gap makes it. Under GL the box stands alone: Shader Model 3.0 has no gather, and forty
    //more point taps are not a phone's to pay, so a long shadow there thins and keeps its edge.
    float halfWidth = gap * SOFT_SHADOW_SLOPE;
    float wide = smoothstep(SOFT_SHADOW_FROM_TEXELS, SOFT_SHADOW_WHOLE_TEXELS, halfWidth / ShadowTexelWorld);
    [branch]
    if (wide > 0.0)
    {
        float soft = 0.0;
        [unroll]
        for (int j = 0; j < 24; j++)
        {
            float2 fraction;
            float4 texels = SoftShadowTexels(at.xy + SOFT_SHADOW_DISC[j] * halfWidth * SoftShadowPerUnit.xy, fraction);
            float4 open = step(at.w, texels);
            soft += lerp(lerp(open.w, open.z, fraction.x), lerp(open.x, open.y, fraction.x), fraction.y);
        }
        lit = lerp(lit, soft / 24.0, wide);
    }
#endif

    lit = lerp(lit, 1.0, min(gap * SoftShadowThins.x, SoftShadowThins.y));

    //The map's edge, the glass and the strength as SunShadow has them
    float2 edge = min(at.xy, 1.0 - at.xy);
    lit = lerp(1.0, lit, saturate(min(edge.x, edge.y) / 0.06));
    return float2(1.0 - (1.0 - lit * glass) * ShadowStrength, gap);
}

//The sines of the angles between the sun's rays and the ground over which a shadow comes to bite: 2 and 15 degrees.
static const float SOFT_SHADOW_GRIP_FROM = 0.035;
static const float SOFT_SHADOW_GRIP_WHOLE = 0.26;

//The gap up to which a shadow bites whatever way the ground faces, and the one past which the ground alone decides: a
//tree on a turned slope keeps the shadow at its own foot, or it stands on nothing.
static const float SOFT_SHADOW_FOOT = 8.0;
static const float SOFT_SHADOW_FOOT_GONE = 32.0;

//HOW MUCH OF A SHADOW THE GROUND SHOWS in the light that does not ask which way it faces: the grass's sheen and the glow
//of its blades against the sun (the plain sun term does ask, by its own N.L). A slope turned away from the sun gets no
//sun for a shadow to take, though its blades are drawn glowing; cutting that glow is what laid dark bands over a hill
//whose lit part was no lighter for the sun than its shaded part. 1 the whole shadow, 0 none.
float SoftShadowGrip(float3 normal, float3 sunDirection, float gap)
{
    return max(smoothstep(SOFT_SHADOW_GRIP_FROM, SOFT_SHADOW_GRIP_WHOLE, dot(normal, sunDirection)),
        1.0 - smoothstep(SOFT_SHADOW_FOOT, SOFT_SHADOW_FOOT_GONE, gap));
}
