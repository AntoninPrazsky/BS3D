//The sun's shafts over a scene (#1340): light streaking out of the sun between what hides it (a crown's leaves, blades of
//grass at the lens, the cluster, the island), over what lies in front of the sky. SunShafts.cs runs the passes at a quarter of
//the back buffer per axis and adds the last into the head of the glare's pyramid, so the light joins the frame in linear
//radiance, before the curve, and the resolve reads nothing it did not read already.
//
//The mask is the scene target's own ALPHA, which costs the scene nothing. Over open sky the dome writes 0 (Sky.fx, OpenSky),
//every opaque surface drawn writes 1, and a premultiplied translucent thing leaves what it lets through; so no depth is read
//(MonoGame's cannot be) and nothing is drawn twice. The glare's bright pass, which reads the whole scene anyway, leaves it in the
//alpha of the pyramid's head (Glare.fx, BrightPassSky). Four steps:
//  OpenSky  that alpha brought down to the working size: how much of the sky each texel shows.
//  March    how open the way from a texel to the sun is. A step keeps a fixed RATIO of the way still left, so a pass whose
//           ratio is the whole of the pass before it carries on exactly where that one ended: three passes of 12 taps read
//           1728 places with no gap to band and no jitter to lie still on the screen while the picture moves. (Even strides do
//           not nest: what is left shortens them, and near the sun they left holes that showed as blots on a trunk.)
//  Turn     that openness averaged over the directions round the sun, twice over: what the neighbourhood of a ray is like.
//  Shafts   the light: how much MORE open a texel's own way is than its neighbours'. Under a whole sky the two are the same
//           number and there is no light at all, which is what keeps an unhidden sun from fogging the picture.
//
//With the sun off the frame, the end of every way to it is off the frame too, and what stands there is not known: only the part on
//the frame is read, its share of the way goes along with it, and a shaft is as strong as that share. (The frame's edge carried on
//outwards instead made one row of pixels the greater part of every way, and a shaft under the willows blinked with each leaf that
//crossed it.) A place beyond any edge has its way read as far as the frame goes (ReadableWay).
//
//Every offset is a share of the way to the sun or an angle round it, never a pixel: the shafts hang on the sun and on the
//silhouettes, and nothing in them is fixed to the frame.

#include "ShaderTarget.fxh"

texture SourceTexture;
sampler2D SourceSampler = sampler_state
{
    Texture = <SourceTexture>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

//Where the sun stands on the frame, in texcoords. It may lie outside the frame.
float2 SunAt;

//The frame's width over its height, so that a turn round the sun is a turn on the screen
float Aspect;

//March: the ratio of the way to the sun one step leaves. Turn: one step, in radians round it.
float Stride;

//A texel's view ray is (ndc * RayScale, -1), and the sun stands along SunView, both in view space
float2 RayScale;
float3 SunView;

//The light of a whole shaft beside the sun, over the glare's intensity (the resolve multiplies the head by it)
float3 ShaftColor;

//How fast the light falls away from the sun: exp(-ShaftFocus * (1 - cos)) of the angle to it
float ShaftFocus;

//What open sky takes of a shaft that crosses it
float SkyShare;

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD0;
};

VertexShaderOutput MainVS(float3 position : POSITION0, float2 texCoord : TEXCOORD0)
{
    VertexShaderOutput output;

    output.Position = float4(position, 1);
    output.TexCoord = texCoord;

    return output;
}

//Whether a place is on the frame
float OnFrame(float2 at)
{
    return all(abs(at - 0.5) <= 0.5) ? 1.0 : 0.0;
}

//One tap on the corner four of the head's texels share. A solid texel takes a shaft whole, open sky its share.
float4 OpenSkyPS(VertexShaderOutput input) : COLOR
{
    float open = tex2Dlod(SourceSampler, float4(input.TexCoord, 0, 0)).a;

    return float4(1, lerp(1.0, SkyShare, open), open, 1);
}

technique OpenSky
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL OpenSkyPS();
    }
};

#define MARCH_TAPS 12

//The mean openness of the way. The places crowd together towards the sun, so each is weighed by the way it stands for, which is
//in proportion to what is left. Blue is the open part of the whole way and alpha the part of it on the frame; red the one over
//the other, the mean openness of what is known.
float4 MarchPS(VertexShaderOutput input) : COLOR
{
    float2 from = input.TexCoord - SunAt;
    float left = 1.0;
    float whole = 0.0;
    float2 way = 0.0;

    [unroll]
    for (int i = 0; i < MARCH_TAPS; i++)
    {
        float2 at = SunAt + from * left;

        way += left * OnFrame(at) * tex2Dlod(SourceSampler, float4(at, 0, 0)).ba;
        whole += left;
        left *= Stride;
    }

    way /= whole;

    return float4(way.x / max(way.y, 1e-4), tex2Dlod(SourceSampler, float4(input.TexCoord, 0, 0)).g, way);
}

technique March
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL MarchPS();
    }
};

#define TURN_TAPS 9

//How much of the way from the sun out to a place is to be read: all of it, 1, for a place on the frame, up to where the way
//leaves the frame for one beyond its edge, and none, 0, where no part of it crosses the frame.
float ReadableWay(float2 way)
{
    float2 to = abs(way) < 1e-5 ? 1e-5 : way;
    float2 low = -SunAt / to;
    float2 high = (1.0 - SunAt) / to;
    float2 enter = min(low, high);
    float2 leave = max(low, high);
    float last = min(min(leave.x, leave.y), 1.0);

    return last > max(max(enter.x, enter.y), 0.0) ? last : 0.0;
}

//The blue and the alpha averaged round the sun, the red and the green carried along. A place the turn carries off the frame is
//read where its way crosses the edge, which is all that is known of that way, and counts for that share of it. (Left out instead,
//a blade straight under the sun dropped out of the average within a few pixels of the frame's foot, and every shaft beside it
//ended in a cut along the arc where it did.)
float4 TurnPS(VertexShaderOutput input) : COLOR
{
    float2 from = (input.TexCoord - SunAt) * float2(Aspect, 1.0);
    float2 around = 0.0;

    [unroll]
    for (int i = 0; i < TURN_TAPS; i++)
    {
        float s, c;
        sincos((i - (TURN_TAPS - 1) * 0.5) * Stride, s, c);

        float2 turned = float2(from.x * c - from.y * s, from.x * s + from.y * c);
        float2 way = turned / float2(Aspect, 1.0);
        float known = ReadableWay(way);
        around += known * tex2Dlod(SourceSampler, float4(SunAt + way * known, 0, 0)).ba;
    }

    float2 here = tex2Dlod(SourceSampler, float4(input.TexCoord, 0, 0)).rg;

    return float4(here, around / TURN_TAPS);
}

technique Turn
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL TurnPS();
    }
};

//The share of the way from a texel to the sun that is on the frame: 1 with the sun on it
float KnownWay(float2 from)
{
    float2 toSun = SunAt - from;
    float2 edge = toSun > 0.0 ? 1.0 - from : from;
    float2 share = edge / max(abs(toSun), 1e-4);

    return saturate(min(share.x, share.y));
}

float4 ShaftsPS(VertexShaderOutput input) : COLOR
{
    float4 way = tex2Dlod(SourceSampler, float4(input.TexCoord, 0, 0));
    float shaft = max(way.r - way.b / max(way.a, 1e-4), 0.0) * KnownWay(input.TexCoord);

    float2 ndc = float2(input.TexCoord.x * 2.0 - 1.0, 1.0 - input.TexCoord.y * 2.0);
    float3 ray = normalize(float3(ndc * RayScale, -1.0));
    float towards = exp((dot(ray, SunView) - 1.0) * ShaftFocus);

    //Alpha 1: MonoGame's additive blend weighs the source by it
    return float4(ShaftColor * (shaft * towards * way.g), 1);
}

technique Shafts
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL ShaftsPS();
    }
};
