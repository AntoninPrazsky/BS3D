#include "ShaderTarget.fxh"

//THE GAME'S NAME (#929, every tier but the Potato path's since #981): the 3D wordmark's balloon letters, its badge's disc
//and their rims, shaded as the logo's Blender scene renders them (Tools/logo-blender, #1323) rather than lit by the scene.
//That scene is a studio piece - candy balloons under a clear coat, three bands of light that only their reflections see,
//one soft lamp for their colour - and the game's own rig cannot be that over every dome (a dusk, a night, a black sky). So
//the studio here is fixed in VIEW space, and the colours come out as the picture itself: every opaque pass writes a
//DISPLAY-LINEAR colour with a negative alpha, which the resolve recognises and lays over the mapped frame without the
//curve, the exposure, the grain or the colour fringe (Tonemap.fx, DisplayReferred). The additive glow is the one pass that
//stays light: it writes radiance with an alpha of zero, so the bloom still reaches it.
//
//THE FINISH IS FITTED, NOT GUESSED (#1323): the figures below were solved against the Blender still's own colours across
//twelve strokes of eight letters (a stem left to right or a bar top to bottom, 63 points each), with the scene's light
//rig as the model's frame and its view transform (Khronos PBR Neutral) at the end, and come within about 18 of 255 a
//channel. The lamp's direction came out of the fit where the script puts it, 42 degrees off the lens towards the upper
//left. What is left is light bouncing between the letters, which a studio fixed in view space cannot have.
//
//The eye is taken as straight down the view axis rather than per pixel: the Blender still is drawn by a camera with no
//perspective, and the block hangs in the frame's corner, where the true eye ray would never let a horizontal stroke on
//the frame's right mirror the key band at all. The block's own sway still moves the light over it, since the normals
//turn with the block.

float4x4 WorldView;
float4x4 Projection;

float3 Albedo;          //linear display colour (Body, Disc, Flat); linear RADIANCE for Glow
float3 AlbedoB;         //the disc's second colour, at the far end of its gradient
float2 GradientAxis;    //the disc's gradient direction in its own face plane, over the disc's diameter
float GlowInner;        //the contour's outer edge over the glow shell's radius: where the glow starts, out from the stroke

//THE LAMP the colour is seen by (SOFT_* in the script, a wide disc up and to the left in front of the logo), in view space
//(+x right, +y up, +z towards the lens), and its colour as the fit found it. What it gives a surface whose normal is n is
//a gain times ((n.l + 1) / 2) to a power, over a floor: a soft wide light wrapping round the terminator, which is how the
//scene's lamp and the share of the colour scattered inside a balloon (BALLOON_SUBSURFACE there) come out together. And
//the letters' own faint glow (their Emission Strength there).
static const float3 LAMP = float3(-0.4607, 0.4872, 0.7419);
static const float3 LAMP_COLOUR = float3(1.0, 0.714, 0.74);
static const float LIGHT_GAIN = 1.641;
static const float LIGHT_POWER = 2.68;
static const float LIGHT_FLOOR = 0.129;
static const float OWN_LIGHT = 0.04;

//THE BANDS (KEY_*, SHEEN_*, FILL_* in the script): arcs of light on a sphere round the logo, seen by reflections only.
//Each is the degrees off the lens's axis it stands at and its thickness, the azimuth its middle stands at round that axis
//(0 right, 90 up) and the span it runs round; eased to nothing over a quarter of its thickness at its two edges and over
//22 % of its span at its two ends, as the script's lamp faces are. A tube mirrors a band where its normal stands HALF the
//band's angle off the lens, so the key's crisp white streak runs along the upper left of every stroke whichever way the
//stroke runs, the sheen lies paler inside it and the fill is a faint cool line on the lower right.
static const float4 KEY = float4(66.0, 34.0, 135.0, 230.0);
static const float4 SHEEN = float4(30.0, 36.0, 135.0, 230.0);
static const float4 FILL = float4(76.0, 10.0, 315.0, 130.0);
static const float KEY_RADIANCE = 24.0;
static const float SHEEN_RADIANCE = 2.5;
static const float FILL_RADIANCE = 4.0;
static const float3 FILL_COLOUR = float3(0.80, 0.82, 1.0);
static const float BAND_GAIN = 0.859;

//The body under the coat is rougher (FINISH_ROUGHNESS there): it mirrors the key as a wide pale band round the streak
static const float4 BODY_BAND = float4(66.0, 74.0, 135.0, 230.0);
static const float BODY_BAND_EDGE = 0.45;
static const float BODY_BAND_RADIANCE = 10.07;

//THE ROOM the letters mirror besides the bands (MIRROR_* in the script, at the still's share): a glow from below that the
//undersides take, a paler one from above, and a dim lilac between, so nothing mirrors black
static const float3 ROOM_BELOW = float3(1.00, 0.80, 1.00) * (0.55 * 0.3);
static const float3 ROOM_ABOVE = float3(0.85, 0.88, 1.00) * (0.35 * 0.3);
static const float3 ROOM_BETWEEN = float3(0.50, 0.36, 0.78) * (0.12 * 0.3);
static const float ROOM_GAIN = 2.67;

//The clear coat's reflectance square on (an index of 1.6, its Coat IOR there)
static const float COAT_F0 = 0.053;

struct VertexInput
{
    float3 Position : POSITION0;
    float3 Normal : NORMAL0;
};

struct VertexOutput
{
    float4 Position : SV_POSITION;
    float3 Normal : TEXCOORD0;
    float2 Face : TEXCOORD1;        //the disc's own face-plane position (a lathe about its Y axis)
    float Depthward : TEXCOORD2;    //the normal's share out of the letter's plane, in the mesh's own frame (the glow's fade)
};

VertexOutput MainVS(VertexInput input)
{
    VertexOutput output;

    float4 view = mul(float4(input.Position, 1.0), WorldView);
    output.Position = mul(view, Projection);

    //The world matrix scales uniformly, so the upper 3x3 carries a direction faithfully up to its length
    output.Normal = mul(input.Normal, (float3x3)WorldView);
    output.Face = input.Position.xz;
    output.Depthward = input.Normal.z;

    return output;
}

//One band: 1 inside it, eased to 0 at its edges and its ends. The edge is never narrower than a pixel's change, so a thin
//streak on a small letter is antialiased rather than crawling as the block sways.
float StudioBand(float polar, float azimuth, float4 band, float edge)
{
    float across = (polar - (band.x - band.y * 0.5)) / band.y;
    float a = saturate((0.5 - abs(across - 0.5)) / max(edge, fwidth(across)));

    float along = fmod(azimuth - (band.z - band.w * 0.5) + 720.0, 360.0) / band.w;
    float b = along > 1.0 ? 0.0 : saturate((0.5 - abs(along - 0.5)) / 0.22);

    return a * a * (3.0 - 2.0 * a) * b * b * (3.0 - 2.0 * b);
}

//Khronos PBR Neutral, the Blender scene's view transform: what it does to the radiance is part of the look it shows
float3 PbrNeutral(float3 c)
{
    const float START = 0.76;
    const float DESATURATION = 0.15;
    const float D = 1.0 - START;

    float low = min(c.r, min(c.g, c.b));
    c -= low < 0.08 ? low - 6.25 * low * low : 0.04;

    float peak = max(c.r, max(c.g, c.b));
    float newPeak = 1.0 - D * D / (peak + D - START);
    float3 squeezed = c * (newPeak / max(peak, 1e-4));
    float g = 1.0 - 1.0 / (DESATURATION * (peak - newPeak) + 1.0);
    squeezed = lerp(squeezed, newPeak.xxx, g);

    return peak < START ? c : squeezed;
}

//The candy finish on a surface of one colour: the lamp on the colour, the coat's mirror of the bands and the room, the
//body's wider mirror of the key, and the view transform
float3 BalloonShade(float3 albedo, float3 normal)
{
    float3 N = normalize(normal);
    float nz = saturate(N.z);

    float light = LIGHT_GAIN * pow(saturate((dot(N, LAMP) + 1.0) * 0.5), LIGHT_POWER) + LIGHT_FLOOR;
    float3 radiance = albedo * (light * LAMP_COLOUR + OWN_LIGHT);

    //The eye ray mirrored: how far off the lens's axis it leaves and which way round, which places it among the bands
    float3 R = float3(2.0 * nz * N.xy, 2.0 * nz * nz - 1.0);
    float polar = degrees(acos(clamp(R.z, -1.0, 1.0)));
    float azimuth = degrees(atan2(N.y, N.x));
    float fresnel = COAT_F0 + (1.0 - COAT_F0) * pow(1.0 - nz, 5.0);

    float3 bands = StudioBand(polar, azimuth, KEY, 0.25) * KEY_RADIANCE
        + StudioBand(polar, azimuth, SHEEN, 0.25) * SHEEN_RADIANCE
        + StudioBand(polar, azimuth, FILL, 0.25) * FILL_RADIANCE * FILL_COLOUR;

    float3 room = smoothstep(0.0, 1.0, saturate(R.y / -0.70)) * ROOM_BELOW
        + smoothstep(0.0, 1.0, saturate((R.y - 0.30) / 0.65)) * ROOM_ABOVE + ROOM_BETWEEN;

    radiance += fresnel * (BAND_GAIN * bands + ROOM_GAIN * room
        + StudioBand(polar, azimuth, BODY_BAND, BODY_BAND_EDGE) * BODY_BAND_RADIANCE);

    return PbrNeutral(radiance);
}

float4 BodyPS(VertexOutput input) : COLOR
{
    return float4(BalloonShade(Albedo, input.Normal), -1.0);
}

//One finish for the letters and the disc, as the scene's
float4 DiscPS(VertexOutput input) : COLOR
{
    float3 albedo = lerp(Albedo, AlbedoB, saturate(0.5 + dot(input.Face, GradientAxis)));

    return float4(BalloonShade(albedo, input.Normal), -1.0);
}

float4 FlatPS(VertexOutput input) : COLOR
{
    return float4(Albedo, -1.0);
}

//Additive light, not picture: an alpha of zero leaves the frame's own alpha, and with it the frame's own resolve. Drawn by
//the glow shell's far surface, a tube round the stroke, so how far out from the stroke a pixel of it lies, over the
//shell's radius, is the sine of its normal's angle to the letter's plane: the glow falls from full at the contour to
//nothing at the shell's own outline, and reads as light round the words, not as a second ring
float4 GlowPS(VertexOutput input) : COLOR
{
    float outward = sqrt(saturate(1.0 - input.Depthward * input.Depthward));
    float fade = 1.0 - saturate((outward - GlowInner) / (1.0 - GlowInner));

    return float4(Albedo * fade * fade, 0.0);
}

technique Body
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL BodyPS();
    }
};

technique Disc
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL DiscPS();
    }
};

technique Flat
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL FlatPS();
    }
};

technique Glow
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL GlowPS();
    }
};
