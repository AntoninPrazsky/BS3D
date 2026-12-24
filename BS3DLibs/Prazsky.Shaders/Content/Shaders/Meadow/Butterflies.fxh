//THE BUTTERFLIES (#1340): life over the meadow on Medium, High and Ultra (#1421). Each of the cells round the lens may keep a butterfly, more
//of them where the flowers stand thick (MeadowFlowerDrift), that flutters low over the grass round a home of its own: a white,
//a yellow or an orange one, beating its wings in bursts and gliding between them. MeadowButterflies.cs lays the cells;
//ButterflyFlight is where one butterfly is, and what follows it the simple model of it, on four quads: Medium's, and on High and
//Ultra the one past InsectDetail's reach, within which InsectDetail.fxh draws the detailed one in the same flight. Nothing is tracked between frames: where it is and how its wings stand are functions of the scene's
//clock, as the birds' are. DirectX only, as the blades (Meadow.fx includes it under !OPENGL).

float2 ButterflyOrigin;   //the butterflies' cell under the lens, in BUTTERFLY_CELL cells

//THE GROUP A CLOSE SHOT GATHERS by the pond (#1406, MeadowPosy): xy its middle, z how far round it, w a clock of its own,
//seconds, that starts where the shot does. While z is over 0 the group alone is drawn, the butterflies' and the bees' (Bees.fxh):
//strewn over the field there is one of either in a frame two units across at the most, and where it is depends on how long the
//game has run. On the shot's clock the same few fly the same way every time it is shown. 0 in every other frame
float4 InsectGather;
static const float GATHER_LOOP = 0.4;        //a gathered butterfly's loops, a share of a free one's: it stays in a close frame
static const float GATHER_SPREAD = 0.6;      //how far round the group's middle their homes lie, a share of its reach

//THE TWO MODELS (#1421): within InsectDetail's reach of the lens High and Ultra draw the detailed insects (InsectDetail.fxh) and past
//it the simple ones: x, y where a bee's hand-over starts and ends and z, w a butterfly's, in units from the lens to the home the
//insect keeps to. 0 on Medium, where the simple ones are drawn at every distance
float4 InsectDetail;

//How much of an insect the detailed model draws, 1 to 0 over its hand-over
float InsectNear(float range, float2 reach)
{
    return reach.y > 0.0 ? 1.0 - smoothstep(reach.x, max(reach.y, reach.x + 1e-3), range) : 0.0;
}

//Which of the two draws a pixel through the hand-over, and how much of a film is there: a threshold a pixel, 0 to 1
float InsectDither(float2 pixel)
{
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

static const float BUTTERFLY_CELL = 6.0;     //world units a side of a cell that may keep one (MeadowButterflies)
static const float BUTTERFLY_FAR = 80.0;     //past this from the lens none is drawn; each shrinks away over the last fifth.
                                             //Far enough for the play camera, behind the gun, to see them over the field
                                             //beyond the island (from about 50 units out)
static const float BUTTERFLY_SHARE = 0.16;   //the share of cells that keep one where the drift (MeadowFlowerDrift) is a third:
                                             //half of it where the flowers are thinnest, twice it where they are thickest
static const float BUTTERFLY_SPAN = 0.2;     //a wing's reach from the body, world units, before its own roll (0.8 to 1.25)
static const float BUTTERFLY_LOOP = 1.6;     //the radius of its wide loop round its home, and of the tight one against it
static const float BUTTERFLY_TWIRL = 0.3;
static const float BUTTERFLY_UP = 1.25;      //the wings' angle over the level at the top of a beat, radians, and at its foot
static const float BUTTERFLY_DOWN = -0.35;
static const float BUTTERFLY_GLIDE = 0.2;    //and held in a glide
static const float BUTTERFLY_PITCH = 0.35;   //its body's tilt nose-up as it flies, radians

struct ButterflyVertexInput
{
    float4 Part : POSITION0;  //x the side (-1, 1) of a wing, 0 the body; y along the body (-1 the tail, 1 the head); z on a wing
                              //how far out (0 the body, 1 the forewing's tip, the quad a little past it) and on the body
                              //across it (-1, 1); w 1 on the body's upright strip
    float2 Cell : TEXCOORD1;  //the instance: its cell, in cells from ButterflyOrigin
};

struct ButterflyVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float4 Local : TEXCOORD1;   //x along the body, y how far out on a wing, z 1 on a wing, w which kind of butterfly
    float3 Normal : TEXCOORD2;  //a wing's upper face, or the body's
    float2 Light : TEXCOORD3;   //x the clouds' sun where it flies; y how much of it the detailed model draws
};

//Where one butterfly is this frame, whichever model draws it
struct ButterflyPose
{
    float drawn;       //1 where this cell keeps one that could be seen, 0 and nothing else where not
    float near;        //how much of it the detailed model draws (InsectNear)
    float kind;        //0 the white, 1 the yellow, 2 the orange one
    float span;        //a wing's reach, world units
    float angle;       //its wings' over the level, radians
    float bend;        //how the air bends them: over 0 up at the tips (the stroke down), under 0 down
    float3 centre;     //its body's middle, its axis towards the head, its side and its own up
    float3 axis;
    float3 side;
    float3 back;
};

//Its wings' outline (x along the body, y how far out): a forewing swept forwards to its tip and a rounder hindwing behind it;
//over 1 outside them. Also how near the outline a point lies, for the margin the orange one darkens
float ButterflyWing(float2 at, out float margin)
{
    float2 fore = float2((at.x - 0.3 - 0.25 * at.y) / 0.42, (at.y - 0.4) / 0.62);
    float2 hind = float2((at.x + 0.35 + 0.1 * at.y) / 0.48, (at.y - 0.3) / 0.45);
    float inside = min(dot(fore, fore), dot(hind, hind));
    margin = smoothstep(0.8, 0.95, inside);
    return inside;
}

//Its wings' colour, upper side: 0 a white with dark tips and a spot, 1 a yellow with an orange spot on each wing, 2 an orange with
//black bars along the forewing's front edge, a pale spot by its tip, a dark root and a dark margin. Between the flowers' poppy
//and buttercup: an orange any lighter turns yellow in the sun once the tonemap has it
float3 ButterflyColor(float kind, float2 at, float margin)
{
    float root = smoothstep(0.0, 0.15, at.y);
    if (kind < 0.5)
    {
        float tip = smoothstep(0.62, 0.72, at.y) * smoothstep(0.3, 0.42, at.x);
        float spot = 1.0 - smoothstep(0.06, 0.08, distance(at, float2(0.22, 0.55)));
        return lerp(float3(0.94, 0.94, 0.90) * lerp(0.7, 1.0, root), float3(0.12, 0.12, 0.12), max(tip, spot));
    }
    if (kind < 1.5)
    {
        float spot = 1.0 - smoothstep(0.04, 0.06, min(distance(at, float2(0.32, 0.5)), distance(at, float2(-0.38, 0.34))));
        return lerp(float3(0.96, 0.88, 0.30) * lerp(0.8, 1.0, root), float3(0.92, 0.30, 0.03), spot);
    }
    float bars = step(0.45, at.x) * step(frac(at.y * 3.0), 0.45) * step(at.y, 0.8);
    float pale = 1.0 - smoothstep(0.05, 0.07, distance(at, float2(0.52, 0.86)));
    float3 color = float3(0.88, 0.24, 0.03);
    color = lerp(color, float3(0.20, 0.12, 0.06), max(1.0 - root, margin));
    color = lerp(color, float3(0.06, 0.05, 0.05), bars);
    return lerp(color, float3(0.95, 0.93, 0.85), pale);
}

//The ground or the water it flies over, as drawn: the camera grid's own triangle, and where the brook's and the pond's patch
//is drawn the cut eased onto it as the blades stand on it (StandingGround), never under the water
float ButterflyGround(float2 at)
{
    float weight = PatchWeight(at);
    float ground = CoarseGridHeight(at);
    [branch]
    if (weight > 0.0)
    {
        float uncut, water, brook;
        ground = lerp(ground, max(CarvedHeight(at, uncut, water, brook), water), weight);
    }
    return ground;
}

//The butterfly of a cell, `offset` cells from ButterflyOrigin
ButterflyPose ButterflyFlight(float2 offset)
{
    ButterflyPose output = (ButterflyPose)0;

    //Whether this cell keeps one: more where the flowers stand thick. The roll is asked against the most any cell keeps
    //first, so most cells are done before the drift's noise is read
    float2 cell = ButterflyOrigin + offset;
    HASH seed = HashSalt(HashCell(cell), 1340u);
    float roll = HashBits(seed, 0u, 10u);
    bool gathered = InsectGather.z > 0.0;   //every cell handed in is one of the group's then (MeadowButterflies.DrawGathered)
    [branch]
    if (!gathered && roll > 2.0 * BUTTERFLY_SHARE) return output;
    [branch]
    if (!gathered && roll > BUTTERFLY_SHARE * (0.5 + 1.5 * MeadowFlowerDrift((cell + 0.5) * BUTTERFLY_CELL))) return output;

    //Its home, off the island, and how much of it is drawn: whole to four fifths of BUTTERFLY_FAR, then shrinking away
    float2 home = (cell + float2(HashBits(seed, 10u, 8u), HashBits(seed, 18u, 8u))) * BUTTERFLY_CELL;
    if (gathered)
        home = InsectGather.xy + (2.0 * float2(HashBits(seed, 10u, 8u), HashBits(seed, 18u, 8u)) - 1.0) * (GATHER_SPREAD * InsectGather.z);
    [branch]
    if (length(home) < IslandHoleRadius + BUTTERFLY_LOOP + BUTTERFLY_TWIRL + 1.0) return output;
    float range = distance(CameraPosition, float3(home.x, CoarseGridHeight(home), home.y));
    float size = (1.0 - smoothstep(0.8 * BUTTERFLY_FAR, BUTTERFLY_FAR, range)) * (0.8 + 0.45 * HashBits(seed, 26u, 6u));
    [branch]
    if (size <= 0.0) return output;

    //ITS FLIGHT: a wide loop round its home and a tighter one turning against it, so its course wavers, and a slow rise and
    //fall over the grass; its nose where it is going. ⚠ The wide loop is always the faster, by 0.3 units a second or more:
    //where the two ran as fast, the course stopped at a cusp and the nose turned about in a frame
    HASH seed2 = HashSalt(seed, 2u);
    float t = gathered ? InsectGather.w : MeadowTime;
    float w1 = 0.6 + 0.3 * HashBits(seed2, 0u, 6u);
    float w2 = -(1.6 + 0.6 * HashBits(seed2, 6u, 6u));
    float a1 = w1 * t + 6.2831853 * HashBits(seed2, 12u, 6u);
    float a2 = w2 * t + 6.2831853 * HashBits(seed2, 18u, 6u);
    float2 at = home + BUTTERFLY_LOOP * float2(cos(a1), sin(a1)) + BUTTERFLY_TWIRL * float2(cos(a2), sin(a2));
    if (gathered) at = home + (at - home) * GATHER_LOOP;
    float2 heading = BUTTERFLY_LOOP * w1 * float2(-sin(a1), cos(a1)) + BUTTERFLY_TWIRL * w2 * float2(-sin(a2), cos(a2));
    heading /= max(length(heading), 1e-4);
    HASH seed4 = HashSalt(seed, 4u);
    float over = 0.45 + 0.9 * HashBits(seed2, 24u, 6u)
        + 0.35 * sin((0.7 + 0.4 * HashBits(seed4, 0u, 8u)) * t + 6.2831853 * HashBits(seed4, 8u, 8u));

    //ITS WINGS beat in bursts, five to eight beats a second, and glide between them held a little up; the body lifts on each
    //downstroke (the stroke falls while the beat's cosine is negative)
    HASH seed3 = HashSalt(seed, 3u);
    float beat = t * 6.2831853 * (5.0 + 3.0 * HashBits(seed3, 0u, 6u)) + 6.2831853 * HashBits(seed3, 6u, 6u);
    float cycle = frac(t * (0.35 + 0.25 * HashBits(seed3, 12u, 6u)) + HashBits(seed3, 18u, 6u));
    float flapping = smoothstep(0.0, 0.08, cycle) * (1.0 - smoothstep(0.7, 0.8, cycle));
    float stroke = 0.5 + 0.5 * sin(beat);
    float angle = lerp(BUTTERFLY_GLIDE, lerp(BUTTERFLY_DOWN, BUTTERFLY_UP, stroke), flapping);
    float span = BUTTERFLY_SPAN * size;
    float3 centre = float3(at.x, ButterflyGround(at) + over - 0.25 * span * cos(beat) * flapping, at.y);

    float3 forward = float3(heading.x, 0.0, heading.y);
    float3 side = float3(heading.y, 0.0, -heading.x);
    float3 axis = forward * cos(BUTTERFLY_PITCH) + float3(0.0, sin(BUTTERFLY_PITCH), 0.0);
    float3 back = cross(axis, side);   //the body's own up

    output.drawn = 1.0;
    output.near = InsectNear(range, InsectDetail.zw);
    output.kind = floor(HashBits(seed3, 24u, 8u) * 2.999);
    output.span = span;
    output.angle = angle;
    output.bend = -cos(beat) * flapping;
    output.centre = centre;
    output.axis = axis;
    output.side = side;
    output.back = back;
    return output;
}

ButterflyVertexOutput MeadowButterfliesVS(ButterflyVertexInput input)
{
    ButterflyVertexOutput output = (ButterflyVertexOutput)0;
    output.Position = BLADE_NONE;
    ButterflyPose butterfly = ButterflyFlight(input.Cell);
    [branch]
    if (butterfly.drawn < 0.5 || butterfly.near >= 1.0) return output;

    float3 centre = butterfly.centre, axis = butterfly.axis, side = butterfly.side, back = butterfly.back;
    float span = butterfly.span, angle = butterfly.angle;
    float3 worldPosition;
    float3 normal;
    float which = input.Part.x;
    [branch]
    if (which != 0.0)
    {
        //A wing: hinged along the body, out to its side at `angle` over the level
        float3 outward = side * (which * cos(angle)) + back * sin(angle);
        worldPosition = centre + axis * (input.Part.y * 0.6 * span) + outward * (input.Part.z * span);
        normal = cross(axis, outward) * which;
        output.Local = float4(input.Part.y, input.Part.z, 1.0, 0.0);
    }
    else
    {
        //The body: a slim dark strip each way along it
        float3 across = input.Part.w > 0.5 ? back : side;
        worldPosition = centre + axis * (input.Part.y * 0.38 * span) + across * (input.Part.z * 0.035 * span);
        normal = input.Part.w > 0.5 ? side : back;
        output.Local = float4(input.Part.y, 0.0, 0.0, 0.0);
    }
    output.Local.w = butterfly.kind;

    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Normal = normal;
    output.Light = float2(CloudSunlight(centre, SunDirection), butterfly.near);
    return output;
}

float4 MeadowButterfliesPS(ButterflyVertexOutput input) : COLOR
{
    clip(InsectDither(input.Position.xy) - input.Light.y);   //the detailed model's share of it is left to that
    float3 worldPosition = input.WorldPosition;
    float3 toCamera = normalize(CameraPosition - worldPosition);
    float3 normal = normalize(input.Normal);
    float underside = dot(normal, toCamera) < 0.0 ? 1.0 : 0.0;
    normal = underside > 0.5 ? -normal : normal;

    float3 albedo = float3(0.07, 0.06, 0.05);
    float translucent = 0.15;
    [branch]
    if (input.Local.z > 0.5)
    {
        float margin;
        clip(1.0 - ButterflyWing(input.Local.xy, margin));
        albedo = ButterflyColor(input.Local.w, input.Local.xy, margin);
        //The underside is the same wing paler and duller, as a butterfly's is
        albedo = lerp(albedo, dot(albedo, float3(0.3, 0.5, 0.2)) * float3(0.95, 0.93, 0.85), 0.35 * underside);
        translucent = 0.45;
    }

    //The shade the planting lays (the field's ShadeMap), at the ground under it: a crown's shade falls on what flies in it
    float2 planted = float2(1.0, 1.0);
    [branch]
    if (ShadeFrame.z > 0.0)
    {
        float2 shadeUv = (worldPosition.xz - ShadeFrame.xy) * ShadeFrame.z;
        float2 inside = step(abs(shadeUv - 0.5), 0.5);
        planted = lerp(planted, tex2Dlod(ShadeLinear, float4(shadeUv, 0.0, 0.0)).xy, inside.x * inside.y);
    }

    float sunlight = input.Light.x * planted.y * lerp(1.0, planted.x, SHADE_POOL_SUN);
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, float3(0.0, 1.0, 0.0), SunDirection);

    float facing = dot(normal, SunDirection);
    float lit = saturate(facing) + translucent * saturate(-facing);
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));
    float3 color = albedo * (skyAmbient * AmbientStrength * planted.x + SunColor * lit * sunlight);

    float haze = saturate(distance(CameraPosition, worldPosition) / HorizonHazeDistance);
    color = lerp(color, HorizonColor, haze * haze);
    return float4(FarFadeToSky(color, worldPosition), 1.0);
}

technique MeadowButterflies
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowButterfliesVS();
        PixelShader = compile PS_SHADERMODEL MeadowButterfliesPS();
    }
};
