//The outback's formations' cast shadows (#967), baked once per sun into a square of the world round the arena by Outback.fx's
//OutbackSunBake technique (OutbackBackdrop.BakeSunShadows). One copy of the reader for the two effects that stand things in
//them: the land itself (Outback.fx) and what is planted on it (Acacia.fx, #1226: a bush in a hill's shadow used to be as
//bright as one in the open). xy: the square's lowest corner in world XZ, z: one over its side, w: how dark a full shadow is
//(0 = none baked: the map editor's first frame, a sun under the horizon, and every scene but the outback). Separate from the
//sun's shadow MAP (Shadows.fxh), which is fitted round the camera and holds what stands on the island; this holds the land
//itself, out to the far ring.
texture TerrainShadowMap;
sampler TerrainShadowSampler = sampler_state
{
    Texture = <TerrainShadowMap>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = NONE;
    AddressU = Clamp;
    AddressV = Clamp;
};

float4 TerrainShadowArea;

//How much of the sun reaches the ground at a world XZ. A thing standing over the ground asks for the point of the ground its
//own sun ray falls on (GroundUnderSunRay): the two are on one ray, so one formation shades them both, and a tree at a
//shadow's edge is lit from the height the shadow passes it at.
float TerrainSunShadow(float2 ground)
{
    float shadow = 1.0;

    [branch]
    if (TerrainShadowArea.w > 0.0)
    {
        float2 uv = (ground - TerrainShadowArea.xy) * TerrainShadowArea.z;
        float lit = tex2Dlod(TerrainShadowSampler, float4(uv, 0.0, 0.0)).r;

        //Past the baked square the land is lit, rather than clamped to its edge texel's shadow
        float inside = all(saturate(uv) == uv) ? 1.0 : 0.0;

        shadow = 1.0 - TerrainShadowArea.w * inside * (1.0 - lit);
    }

    return shadow;
}

//Where the sun ray through a point above the ground comes down: groundY is the ground's height under the point, which on the
//outback's plain is near enough the ground's height there too. No shadow is baked for a sun too low to divide by.
float2 GroundUnderSunRay(float3 worldPosition, float groundY, float3 towardsSun)
{
    return worldPosition.xz - towardsSun.xz * (max(worldPosition.y - groundY, 0.0) / max(towardsSun.y, 0.05));
}
