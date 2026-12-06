//Mars.fx's bake (#1100, #1317): the passes that work the ground out once into textures, and the ground that reads
//them back, with their techniques. DirectX only.

//=====================================================================================================
//THE BAKE (#1100): the ground does not change, so on Medium, High and Ultra what it is at a point - its albedo, its normal, the
//big craters' light, its masks - is worked out once into textures (MarsBakePS, MarsBackdrop.BeforeShadowMaps) and the
//ground reads them (MarsGroundBaked) instead of working it out for every pixel of every frame: a pass bound by the width of
//its program (BestPractices.md section 7), which a texture read does not have. What moves (the clouds' shadow, the sun's
//shadow map), what the lens decides (the haze) and what is finer than a texel near the lens (the fine relief, the small
//craters' relief, the rover's ruts, the fine grain, the gravel, the slabs' cracks, the strata's bands) stay the pixel's.
//THE MAPPING is polar round the arena, the bearing across and the log of the radius down, so a texel is as small near the
//island as the lens there needs and grows with the distance as a pixel's footprint does; the camera that sees Mars orbits
//the arena (the front end, the drop), and one bake then serves every frame. Past MarsBackdrop.BAKE_CAMERA_REACH the lens
//is drawn the exact ground (MarsGroundAt). DirectX only (Shader Model 5's fine derivatives, three targets at once, half
//floats): what OpenGL ES would need is in docs/scenes/mars.md, "The bake".
#if !OPENGL
float4 MarsBakePolar;   //x: MIN + R0, y: R0, z: ln((MAX + R0) / (MIN + R0)), w: its inverse (MarsBackdrop.BakePolar)
float2 MarsBakeTexel;   //one over the bake's width and height

//The albedo (the square root of linear, so the darks of an 8-bit target do not band: the big top's canvas, #976); the
//normal as the height field's slope less the mesas', which averages down the mips as a coarser field's would, and the big
//craters' sun and sky; the stone mounds, the slabs and the grain's share. Anisotropic: the lens looks across the plain.
texture MarsBakeAlbedo;
sampler MarsBakeAlbedoSampler = sampler_state
{
    Texture = <MarsBakeAlbedo>;
    MinFilter = Anisotropic;
    MagFilter = Linear;
    MipFilter = Linear;
    MaxAnisotropy = 16;
    AddressU = Wrap;
    AddressV = Clamp;
};
texture MarsBakeShape;
sampler MarsBakeShapeSampler = sampler_state
{
    Texture = <MarsBakeShape>;
    MinFilter = Anisotropic;
    MagFilter = Linear;
    MipFilter = Linear;
    MaxAnisotropy = 16;
    AddressU = Wrap;
    AddressV = Clamp;
};
texture MarsBakeMasks;
sampler MarsBakeMasksSampler = sampler_state
{
    Texture = <MarsBakeMasks>;
    MinFilter = Anisotropic;
    MagFilter = Linear;
    MipFilter = Linear;
    MaxAnisotropy = 16;
    AddressU = Wrap;
    AddressV = Clamp;
};

static const float TWO_PI = 6.28318531;

//A world point's place in the bake: the bearing (a turn from -pi) and the log of its radius over the span
float2 MarsBakeUV(float2 xz)
{
    float radius = max(length(xz), MarsBakePolar.x - MarsBakePolar.y);
    return float2(atan2(xz.y, xz.x) / TWO_PI + 0.5, log((radius + MarsBakePolar.y) / MarsBakePolar.x) * MarsBakePolar.w);
}

float4 MarsBakeVS(float4 position : POSITION0) : SV_POSITION
{
    return position;
}

struct MarsBakeOutput
{
    float4 Albedo : COLOR0;
    float4 Shape : COLOR1;
    float4 Masks : COLOR2;
};

MarsBakeOutput MarsBakePS(float4 screen : SV_POSITION)
{
    //The texel's centre, back out of the mapping into the world
    float2 uv = screen.xy * MarsBakeTexel;
    float bearing = (uv.x - 0.5) * TWO_PI;
    float radius = MarsBakePolar.x * exp(uv.y * MarsBakePolar.z) - MarsBakePolar.y;
    float2 p = float2(cos(bearing), sin(bearing)) * radius;

    //Its height as the vertex program lifts it, which the rock's face and the normal's tilt read
    float ejectaUnused, rockShapeUnused, mesaUnused;
    float y = MarsHeight(p, ejectaUnused, rockShapeUnused) + MesaField(p, mesaUnused) + BigCraters(p, SunDirection).Height;

    MarsGround ground = MarsGroundFields(float3(p.x, y, p.y), float3(0.0, 1.0, 0.0), false, true, true);

    //The mesas' share of the slope, which the map does not keep (MarsMesaSlope)
    float2 mesaSlope = 0.0;
    float mesaUnusedToo;
    [branch]
    if (MarsNearMesas(p))
        mesaSlope = MarsMesaSlope(p, mesaUnusedToo);

    MarsBakeOutput output;
    output.Albedo = float4(sqrt(saturate(ground.Albedo)), 1.0);
    //The normal over its own height, the mesas' slope taken back out (a normal's x and z over its y are the field's
    //slope, negated): normalize(x, 1, z) gives it back, and what the mips average is the field's slope
    float up = max(ground.Normal.y, 0.05);
    output.Shape = float4(ground.Normal.xz / up + mesaSlope, ground.Sun, ground.Occlusion);
    output.Masks = float4(ground.RockMask, ground.Slab, ground.GrainShare, 0.0);
    return output;
}

//The ground read off the bake, and what the bake leaves to the pixel laid over it
float4 MarsGroundBaked(float3 worldPosition)
{
    float footprint = length(fwidth(worldPosition.xz));

    //The bearing wraps where it meets itself behind the arena: its derivative across that seam is a whole turn, which
    //would take the coarsest mip there, so the step is taken the short way round
    float2 uv = MarsBakeUV(worldPosition.xz);
    float2 du = ddx(uv), dv = ddy(uv);
    du.x -= round(du.x);
    dv.x -= round(dv.x);

    float4 albedo = tex2Dgrad(MarsBakeAlbedoSampler, uv, du, dv);
    float4 shape = tex2Dgrad(MarsBakeShapeSampler, uv, du, dv);
    float4 masks = tex2Dgrad(MarsBakeMasksSampler, uv, du, dv);

    //The mesas' slope and share at the pixel itself (MarsMesaSlope)
    MarsGround ground;
    float2 slope = shape.xy;
    ground.Mesa = 0.0;
    [branch]
    if (MarsNearMesas(worldPosition.xz))
        slope -= MarsMesaSlope(worldPosition.xz, ground.Mesa);

    ground.BaseNormal = normalize(float3(slope.x, 1.0, slope.y));
    ground.Sun = shape.z;
    ground.Occlusion = shape.w;
    ground.RockMask = masks.x;
    ground.Slab = masks.y;
    ground.GrainShare = masks.z;

    //The fine relief, the small craters' and the rover's ruts, off the stone mounds (whose face the bake holds), as
    //MarsGroundFields tilts them: there the plain's share is lerped against the face by the mound's mask, and the ruts'
    //share is the plain's once more
    float plain = 1.0 - ground.RockMask;
    float relief = Fbm2BandLimited(worldPosition.xz * 1.7, 3, footprint * 1.7);
    float smallEjectaUnused;
    float smallCraters = SmallCraterLayer(worldPosition.xz, smallEjectaUnused) * saturate(1.0 - footprint * (2.0 / 5.0));
    TrackPrint track = RoverTrack(worldPosition.xz, footprint);
    ground.Normal = PerturbNormalFromHeight(ground.BaseNormal, worldPosition,
        (smallCraters * (MicroReliefStrength * 3.0) + relief * MicroReliefStrength + track.Height * plain) * plain);

    //The ground the wheels turned over and the fine grain, where the rust they darken still shows through the sand and
    //the slabs (both come before them in MarsGroundFields)
    float3 rust = albedo.rgb * albedo.rgb;
    float grainFine = saturate(1.0 - footprint * 96.0);
    rust *= (1.0 - TRACK_DARKEN * track.Disturbed * plain * ground.GrainShare)
        * (1.0 + GrainStrength * NoiseHash22(floor(worldPosition.xz * 48.0)).x * grainFine * ground.GrainShare);

    //The slabs' cracks, as MarsGroundFields' lerp to the slab lays them, times the share of the rust the stone mounds'
    //lerp leaves (its last)
    [branch]
    if (ground.Slab > 0.001)
        rust -= SlabColor * (MARS_CRACK_DARKEN * MarsSlabCrack(worldPosition.xz, footprint) * ground.Slab
            * lerp(1.0, MARS_MOUND_DIM * (1.0 - MARS_MOUND_BASALT), ground.RockMask));

    //The gravel, as MarsGroundFields lays it (#775), off the slabs
    [branch]
    if (footprint < 1.0 / 6.0)
    {
        float2 pebbleCell = floor(worldPosition.xz * 1.3);
        float2 pebbleRoll = NoiseHash22(pebbleCell + 41.0);
        float pebbleSize = 0.05 + 0.16 * pebbleRoll.y * pebbleRoll.y;
        float2 pebbleAt = (pebbleCell + 0.5 + 0.22 * NoiseHash22(pebbleCell + 7.0)) / 1.3;
        float pebble = step(0.62, pebbleRoll.x) * (1.0 - smoothstep(pebbleSize * 0.6, pebbleSize, length(worldPosition.xz - pebbleAt)))
            * saturate(1.0 - footprint * 6.0) * (1.0 - ground.Slab);
        rust = lerp(rust, BoulderColorDeep * 1.6, pebble * 0.85);
    }

    //The mesas' bands by the pixel's own height
    [branch]
    if (ground.Mesa > 0.001)
        rust = MarsStrata(rust, worldPosition, ground.BaseNormal, ground.Mesa, true);

    ground.Albedo = rust;
    return MarsLight(worldPosition, ground);
}

float4 MarsTerrainBakedPS(MarsTerrainVertexOutput input) : COLOR
{
    MarsCuts(input.WorldPosition.xz);
    return MarsGroundBaked(input.WorldPosition);
}

technique MarsBake
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsBakeVS();
        PixelShader = compile PS_SHADERMODEL MarsBakePS();
    }
};

technique MarsTerrainBaked
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsTerrainVS();
        PixelShader = compile PS_SHADERMODEL MarsTerrainBakedPS();
    }
};

technique MarsTerrainBakedDepth
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MarsTerrainVS();
        PixelShader = compile PS_SHADERMODEL MarsGroundDepthPS();
    }
};
#endif
