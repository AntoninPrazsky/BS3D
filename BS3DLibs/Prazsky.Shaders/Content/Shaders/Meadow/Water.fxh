//Meadow.fx's water pass (#892, #1317): the surface at the water's level in the brook's groove and the pond's crater.
//The MeadowWater technique stays in Meadow.fx.

//--- The water in the cut (#892) ---------------------------------------------------------------------------------
//A surface of its own at the water's level, inside the groove and the crater, drawn after everything opaque that stands
//on the ground (the reeds' feet in it) with the translucent things (Backdrop.DrawGrounded): blended over the cut's bed
//and reading the depth without writing it, so the banks hide its edge and the bed shows through the shallows.

struct WaterVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    //x: 1 the pond, 0 the brook; y: how much of the groove there is (the brook's water fades out with it); z: the
    //groove's sun; w: how steeply the brook falls here, 0..1 (#979)
    float4 Water : TEXCOORD1;
};

//The water mesh (MeadowPatch.cs) carries world XZ and in Y which water a vertex is: the level is set here, the pond's
//one plane, the brook's falling with its bed
WaterVertexOutput MeadowWaterVS(MeadowVertexInput input)
{
    WaterVertexOutput output;

    float2 xz = input.Position.xz;
    float pond = input.Position.y;
    float level = PondLevel - POND_DROP, presence = 1.0, sun = 1.0, steep = 0.0;
    [branch]
    if (pond < 0.5)
    {
        float d = length(xz);
        presence = BrookPresence(d);
        level = BrookReference(d) - BROOK_DROP * presence;
        sun = GrooveSun(xz, level);

        //Its fall over the two units about here, as the level is worked out
        float fall = (BrookReference(d + 1.0) - BROOK_DROP * BrookPresence(d + 1.0)
            - BrookReference(d - 1.0) + BROOK_DROP * BrookPresence(d - 1.0)) * 0.5;
        steep = smoothstep(BROOK_FAST_FROM, BROOK_FAST_AT, fall);
    }

    float3 worldPosition = float3(xz.x, level, xz.y);
    output.WorldPosition = worldPosition;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.Water = float4(pond, presence, sun, steep);

    return output;
}

float4 MeadowWaterPS(WaterVertexOutput input) : COLOR
{
    float3 worldPosition = input.WorldPosition;
    float pond = input.Water.x;
    float3 toCamera = normalize(CameraPosition - worldPosition);
    float footprint = length(fwidth(worldPosition.xz));

    //The shore: the brook's water gives way to the pond's there, so the two never lie one over the other at the mouth
    float a;
    float e = PondShore(worldPosition.xz, a);
    clip(pond > 0.5 ? -e : e);

    //How deep it is, off the cut's own profile: the bed is drawn under it, and this is how much of the bed shows. And how
    //still it is. Both as the ground and the current are at this point, whichever mesh drew it (#970, THE MOUTH): near the
    //mouth the pond's water lies over the brook's channel where that is the deeper, and the brook's over the crater's
    float d = length(worldPosition.xz);
    float still = pond, current = 0.0;
    float depth;
    float grooveSun = input.Water.z;
    float2 flow = 0.0;
    [branch]
    if (pond > 0.5)
    {
        depth = -PondCrater(e, PondBankWidth(a));
        [branch]
        if (d > BrookMouth - MOUTH_INTO)
        {
            float lateral = BrookLateral(worldPosition.xz);
            flow = float2(d, lateral);
            current = MouthCurrent(d, lateral);
            still = 1.0 - current;
            float s = abs(lateral) - BrookWaterHalf(d);
            [flatten]
            if (s < 0.0)
                depth = max(depth, -BrookBed(s, BROOK_MARGIN_MAX));
        }
    }
    else
    {
        float lateral = BrookLateral(worldPosition.xz);
        flow = float2(d, lateral);
        depth = -BrookBed(abs(lateral) - BrookWaterHalf(d), BROOK_MARGIN_MAX);
        [branch]
        if (d < BrookMouth + MOUTH_UP)
        {
            still = 1.0 - MouthCurrent(d, lateral);
            depth = max(depth, worldPosition.y - (PondLevel - POND_DROP) - PondCrater(e, PondBankWidth(a)));
        }
        grooveSun = MouthGrooveSun(grooveSun, e);
    }
    depth = max(depth, 0.0);

    float sunlight = CloudSunlight(worldPosition, SunDirection) * grooveSun;
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, float3(0.0, 1.0, 0.0), SunDirection);
    float3 light = ZenithColor * AmbientStrength + SunColor * 0.4 * sunlight;

    float fresnel, foam;
    float3 reflection = WaterReflection(worldPosition, toCamera, still, flow, input.Water.w, sunlight, fresnel, foam);

    //Premultiplied, as BlendState.AlphaBlend takes it: the reflection and the water's own body are the colour, and alpha
    //is how much of the bed they cover - the more, the deeper the water and the flatter it is seen. The brook clear and
    //green, the pond murky and dark (#979). Then the foam, white and opaque where it runs.
    float through = exp(-depth * lerp(BROOK_MURK, POND_MURK, still) / max(toCamera.y, 0.12));
    float cover = 1.0 - (1.0 - fresnel) * through;
    float3 color = reflection + (1.0 - fresnel) * (1.0 - through) * lerp(BROOK_BODY, POND_BODY, still) * light;
    color = lerp(color, FOAM * light, foam);
    cover = lerp(cover, 1.0, foam);

    [branch]
    if (pond > 0.5)
    {
        float3 padColor;
        float pad = LilyPad(worldPosition.xz, saturate(-e / POND_SHELF) * (1.0 - current), footprint, padColor);
        color = lerp(color, padColor * (ZenithColor * AmbientStrength + SunColor * saturate(SunDirection.y) * sunlight), pad);
        cover = lerp(cover, 1.0, pad);
    }

    //The haze and the far fade on the colour as seen, not on its premultiplied share; then the brook's last stretch fades
    //out with its groove, into the field at its spring
    float3 seen = color / max(cover, 1e-4);
    float haze = saturate(distance(CameraPosition, worldPosition) / HorizonHazeDistance);
    seen = FarFadeToSky(lerp(seen, HorizonColor, haze * haze), worldPosition);
    float alpha = cover * input.Water.y;
    return float4(seen * alpha, alpha);
}
