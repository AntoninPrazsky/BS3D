//The big top's celebration of a won level (#1401), the two things in it that are not light: the confetti the crown lets go,
//tumbling down through the spots' beams, and the jets of cold sparks round the edge of the tub. One static vertex buffer
//each and every particle animated in the vertex shader as a pure function of the show's second, as in Fireworks.fx and
//Confetti.fx: nothing is uploaded in a frame but uniforms, and a show stopped in the middle leaves nothing behind.
//CircusShowParticles.cs bakes what makes one particle differ from the next, owns the counts and draws both.
//
//Drawn inside the HDR pass with the scene's depth, writing none, PREMULTIPLIED: the paper covers what is behind it (alpha 1),
//the sparks only add light (alpha 0), under one blend state.
//
//Nothing vanishes: a piece fades over CONFETTI_FADE_OUT before its life ends, a spark over the whole of its own, and neither
//outlives the show (CircusShowParticles gives every one its life; CelebrationTests holds them to it).
//
//Under OpenGL ES a program may index one uniform array, so the spots are one array of three float4 a spot on both targets.

#include "ShaderTarget.fxh"

float4x4 View;
float4x4 Projection;
float3 CameraPosition;
float3 CameraRight;     //the view's basis: a spark's quad faces the lens
float3 CameraUp;

float ShowSeconds;      //the celebration's clock
float PartSide;         //which side of the tub's middle is drawn: 1 the lens's own, -1 the far one, 0 both (GroundedPart)

//The part a particle belongs to is asked of one point, its own or its jet's, so no particle is cut in two
bool OtherPart(float3 at)
{
    return PartSide * dot(at.xz, CameraPosition.xz) < 0.0;
}

//--- The confetti ---------------------------------------------------------------------------------------

#define SPOT_COUNT 5

//Per spot: where its beam starts and its cone's outer cosine; which way it shines and the inner one; its colour times its intensity,
//and the squared distance a pool has that intensity at. CircusBackdrop's own, this frame's: the paper is lit by the beams that are drawn
float4 Spots[SPOT_COUNT * 3];

float3 PaperLight;      //the light a piece is in outside the beams: the house's, dimmed as it is, and the bulbs'
float2 PaperSize;       //half-extents of a piece: its length, along the axis it tumbles about, and its width (ConfettiPaper.cs)

//How a piece falls: drag on the push the crown gave it, then its own slow terminal speed, wandering sideways as paper does. The
//first is CircusShowParticles' too, which works out from it when each piece comes down
static const float CONFETTI_DRAG = 1.1;
static const float CONFETTI_FLUTTER = 1.5;
static const float CONFETTI_FLUTTER_RATE = 1.7;
static const float CONFETTI_SPIN = 4.2;

static const float CONFETTI_FADE_IN = 0.25;
static const float CONFETTI_FADE_OUT = 1.5;

//Foil: it takes a beam's colour more than its own, and flashes as it turns through the angle that mirrors a lamp at the lens
static const float SPOT_GAIN = 0.85;
static const float SPOT_FOIL = 0.45;
static const float GLINT_POWER = 42.0;
static const float GLINT_GAIN = 5.0;
static const float BULB_GLINT = 2.2;

//A piece this near the lens is a smear across the frame, and is not drawn
static const float CONFETTI_NEAR_BLIND = 1.5;
static const float CONFETTI_NEAR_FULL = 5.0;

struct ConfettiInput
{
    float4 Start : TEXCOORD0;    //where the crown lets it go, and the show's second it does
    float4 Velocity : TEXCOORD1; //the push it is given, and how long it lives
    float4 Axis : TEXCOORD2;     //what it tumbles about (unit), and its phase (radians)
    float4 Tint : TEXCOORD3;     //the paper's colour (linear), and its terminal speed
    float4 Corner : TEXCOORD4;   //the corner (-1 or 1, twice), its size and its spin against the others'
};

struct ConfettiOutput
{
    float4 Position : SV_POSITION;
    float4 Color : TEXCOORD0;    //premultiplied
};

float3 ConfettiPosition(float3 start, float3 push, float terminal, float t)
{
    float slip = (1.0 - exp(-CONFETTI_DRAG * t)) / CONFETTI_DRAG;
    float3 p = start + push * slip;
    p.y -= terminal * (t - slip);
    return p;
}

ConfettiOutput ConfettiVS(ConfettiInput input)
{
    ConfettiOutput output;
    output.Position = float4(0.0, 0.0, 2.0, 1.0);   //behind the far plane: a piece not let go yet, or down, costs no pixel
    output.Color = 0.0;

    float t = ShowSeconds - input.Start.w;
    float life = input.Velocity.w;
    float phase = input.Axis.w;
    float3 center = ConfettiPosition(input.Start.xyz, input.Velocity.xyz, input.Tint.w, max(t, 0.0));

    //The wander: two sways at unrelated rates, growing out of the push as the push is spent
    float sway = CONFETTI_FLUTTER * (1.0 - exp(-max(t, 0.0)));
    float turn = max(t, 0.0) * CONFETTI_FLUTTER_RATE * (0.7 + 0.3 * input.Corner.z) + phase * 5.0;
    center.x += sin(turn) * sway;
    center.z += cos(turn * 0.83 + phase) * sway;

    if (t <= 0.0 || t >= life || OtherPart(center)) return output;

    //The tumble, Confetti.fx's: the quad holds its axis, and its other direction swings round it, so it is seen broadside,
    //then edge on, then broadside
    float3 axis = input.Axis.xyz;
    float3 pick = abs(axis.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
    float3 ref0 = normalize(cross(axis, pick));
    float3 ref1 = cross(axis, ref0);
    float s, c;
    sincos(t * CONFETTI_SPIN * input.Corner.w + phase, s, c);
    float3 inPlane = ref0 * c + ref1 * s;
    float3 normal = ref1 * c - ref0 * s;

    float2 half2 = PaperSize * input.Corner.z;
    float3 world = center + axis * (input.Corner.x * half2.x) + inPlane * (input.Corner.y * half2.y);

    float3 toLens = CameraPosition - center;
    float away = max(length(toLens), 1e-3);
    toLens /= away;

    //The house and the bulbs, which are all round it: two-sided, and a warm flash where it mirrors the crown's lamps at the lens
    float3 light = input.Tint.rgb * PaperLight * (0.45 + 0.55 * abs(normal.y));
    float3 half0 = normalize(toLens + float3(0.0, 1.0, 1e-3));
    light += PaperLight * (BULB_GLINT * pow(abs(dot(normal, half0)), GLINT_POWER));

    //And the beams it falls through, each its cone's own soft edge
    float3 foil = lerp(input.Tint.rgb, float3(1.0, 1.0, 1.0), SPOT_FOIL);
    [unroll]
    for (int i = 0; i < SPOT_COUNT; i++)
    {
        float4 apex = Spots[i * 3], beam = Spots[i * 3 + 1], lamp = Spots[i * 3 + 2];
        float3 from = center - apex.xyz;
        float reach2 = max(dot(from, from), 1.0);
        float3 ray = from / sqrt(reach2);
        float inside = smoothstep(apex.w, beam.w, dot(ray, beam.xyz)) * min(lamp.w / reach2, 2.0);

        float3 halfway = normalize(toLens - ray + float3(0.0, 1e-3, 0.0));
        float glint = pow(abs(dot(normal, halfway)), GLINT_POWER);
        light += lamp.rgb * inside * (SPOT_GAIN * foil * (0.3 + 0.7 * abs(dot(normal, ray))) + GLINT_GAIN * glint);
    }

    float left = saturate((life - t) / CONFETTI_FADE_OUT);
    float alpha = saturate(t / CONFETTI_FADE_IN) * left * left * (3.0 - 2.0 * left)
        * smoothstep(CONFETTI_NEAR_BLIND, CONFETTI_NEAR_FULL, away);

    output.Position = mul(mul(float4(world, 1.0), View), Projection);
    output.Color = float4(light, 1.0) * alpha;
    return output;
}

float4 ConfettiPS(ConfettiOutput input) : COLOR
{
    return input.Color;
}

//--- The cold sparks ------------------------------------------------------------------------------------

float PixelAngle;       //world units a pixel spans per unit of distance, for the trail's one-pixel floor

//Fast and stopped by the air, so a jet is a tall thin plume that hangs at its top rather than a fountain that comes down again
static const float SPARK_DRAG = 2.3;
static const float SPARK_GRAVITY = 20.0;
static const float SPARK_TRAIL = 0.055;       //how far back along its own path a spark is drawn, in seconds
static const float SPARK_WIDTH = 0.036;      //a trail's half-width, in world units

//Gold with next to no blue, or the tonemap's shoulder bleaches it white (Fireworks.fx, #612); hotter as it leaves the nozzle
static const float3 SPARK_GOLD = float3(1.0, 0.50, 0.10);
static const float3 SPARK_HOT = float3(1.0, 0.78, 0.42);
static const float SPARK_GAIN = 3.8;

//The light at a jet's foot, over the nozzle nobody has built: one soft quad a jet
static const float GLOW_RADIUS = 5.5;
static const float GLOW_LIFT = 1.4;
static const float GLOW_GAIN = 0.36;
static const float GLOW_RISE = 0.35;         //how long it takes to come up, and to go down with the last sparks
static const float GLOW_FALL = 0.7;

//A jet the lens stands beside would be a wall of light
static const float SPARK_NEAR_BLIND = 5.0;
static const float SPARK_NEAR_FULL = 13.0;

struct SparkInput
{
    float4 Origin : TEXCOORD0;   //the nozzle, and the show's second it leaves
    float4 Velocity : TEXCOORD1; //how it leaves, and how long it lives
    float4 Corner : TEXCOORD2;   //the corner (-1 or 1, twice), a random of its own, and 1 for a jet's glow
};

struct SparkOutput
{
    float4 Position : SV_POSITION;
    float3 Corner : TEXCOORD0;   //-1..1 over the quad, x from the tail to the head, and the segment's half-length in half-widths
    float3 Light : TEXCOORD1;
};

float3 SparkPosition(float3 origin, float3 velocity, float t)
{
    float slip = (1.0 - exp(-SPARK_DRAG * t)) / SPARK_DRAG;
    float3 p = origin + velocity * slip;
    p.y -= SPARK_GRAVITY * (t - slip) / SPARK_DRAG;
    return p;
}

SparkOutput SparkVS(SparkInput input)
{
    SparkOutput output;
    output.Position = float4(0.0, 0.0, 2.0, 1.0);
    output.Corner = 0.0;
    output.Light = 0.0;

    float t = ShowSeconds - input.Origin.w;
    float life = input.Velocity.w;
    float rand = input.Corner.z;
    if (t <= 0.0 || t >= life || OtherPart(input.Origin.xyz)) return output;

    float u = t / life;
    float3 head, tail, light;
    float halfWidth;

    if (input.Corner.w > 0.5)
    {
        head = input.Origin.xyz + float3(0.0, GLOW_LIFT, 0.0);
        tail = head;
        halfWidth = GLOW_RADIUS;
        float up = smoothstep(0.0, GLOW_RISE, t) * smoothstep(0.0, GLOW_FALL, life - t);
        light = SPARK_GOLD * (GLOW_GAIN * up * (0.88 + 0.12 * sin(t * 41.0 + rand * 40.0)));
    }
    else
    {
        head = SparkPosition(input.Origin.xyz, input.Velocity.xyz, t);
        tail = SparkPosition(input.Origin.xyz, input.Velocity.xyz, max(t - SPARK_TRAIL * (0.7 + 0.6 * rand), 0.0));
        halfWidth = SPARK_WIDTH * (0.7 + 0.6 * rand) * (1.0 - 0.5 * u);

        float fade = (1.0 - u) * (1.0 - u);
        float twinkle = 0.8 + 0.2 * sin(t * 52.0 + rand * 90.0);
        light = lerp(SPARK_GOLD, SPARK_HOT, fade * fade) * (SPARK_GAIN * fade * twinkle * saturate(t / 0.03));
    }

    //Never narrower than a pixel, its light scaled by how much it was widened, or a far trail crawls (Fireworks.fx)
    float3 centre = 0.5 * (head + tail);
    float away = distance(centre, CameraPosition);
    float drawnWidth = max(halfWidth, PixelAngle * away);
    light *= halfWidth / drawnWidth * smoothstep(SPARK_NEAR_BLIND, SPARK_NEAR_FULL, away);

    float3 path = head - tail;
    float2 onScreen = float2(dot(path, CameraRight), dot(path, CameraUp));
    float screenLength = length(onScreen);
    float2 along = screenLength > 1e-4 ? onScreen / screenLength : float2(1.0, 0.0);
    float2 across = float2(-along.y, along.x);

    float2 offset = along * (input.Corner.x * (0.5 * screenLength + drawnWidth)) + across * (input.Corner.y * drawnWidth);
    float3 world = centre + CameraRight * offset.x + CameraUp * offset.y;

    output.Position = mul(mul(float4(world, 1.0), View), Projection);
    output.Corner = float3(input.Corner.xy, 0.5 * screenLength / drawnWidth);
    output.Light = light;
    return output;
}

float4 SparkPS(SparkOutput input) : COLOR
{
    //A capsule round the segment, brightest at its head: a glow has no length and is a soft round one
    float segmentHalf = input.Corner.z;
    float x = input.Corner.x * (segmentHalf + 1.0);
    float2 toLine = float2(max(abs(x) - segmentHalf, 0.0), input.Corner.y);
    float profile = saturate(1.0 - dot(toLine, toLine));
    profile *= profile;

    //The glow falls off as a light in dusty air does, with no edge to see: the capsule's own profile drew it as a disc
    float trail = segmentHalf > 1e-3 ? 0.25 + 0.75 * saturate((x + segmentHalf) / (2.0 * segmentHalf)) : profile * profile;

    return float4(input.Light * (profile * trail), 0.0);
}

technique CircusConfetti
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL ConfettiVS();
        PixelShader = compile PS_SHADERMODEL ConfettiPS();
    }
};

technique CircusSparks
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL SparkVS();
        PixelShader = compile PS_SHADERMODEL SparkPS();
    }
};
