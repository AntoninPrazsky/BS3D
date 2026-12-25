//THE DRAGONFLIES (#1340): over the pond and the brook on Medium, High and Ultra. DRAGONFLY_COUNT of them, the first DRAGONFLY_POND
//round the pond and the rest spread along the brook from past the pond's mouth to where it starts to fade towards its
//spring. Each keeps to its own stretch of water and hunts as a dragonfly does: it hovers, darts to a new point, hovers
//again. Nothing is tracked between frames: the points are rolled per step of the scene's clock. MeadowDragonflies.cs draws
//them all in one instanced draw. DirectX only, as the blades (Meadow.fx includes it under !OPENGL).

static const float DRAGONFLY_COUNT = 22.0;   //MeadowDragonflies.DRAGONFLY_COUNT: how many
static const float DRAGONFLY_POND = 8.0;     //of them round the pond
static const float DRAGONFLY_FAR = 90.0;     //past this from the lens none is drawn; each shrinks away over the last fifth
static const float DRAGONFLY_LENGTH = 0.28;  //its body, head to tail, world units, before its own roll (0.85 to 1.15)
static const float DRAGONFLY_WING = 0.17;    //a wing's reach from the body
static const float DRAGONFLY_PATROL = 2.5;   //how far from its post a hover point lies, along the water
static const float DRAGONFLY_DART = 0.35;    //seconds a dart takes; the rest of a step it hovers
static const float DRAGONFLY_STEP = 1.3;     //the shortest step, seconds; each its own, to DRAGONFLY_STEP + 1.1
static const float DRAGONFLY_TURN = 0.25;    //seconds it turns onto its next dart's line, at the end of a hover
static const float DRAGONFLY_BEAT = 27.0;    //wing beats a second, the fore and hind pairs in turn: faster than a frame can
                                             //follow, so each frame catches the wings somewhere else in their swing
static const float DRAGONFLY_SWING = 0.3;    //the beat's swing either side of the wings' rest, radians
static const float DRAGONFLY_REST = 0.06;    //the wings' rest, a little over the level

struct DragonflyVertexInput
{
    float4 Part : POSITION0;  //the body (w 0 its flat strip, 1 its upright one): x 0, y along it (-1 the tail, 1 the head), z
                              //across it (-1, 1). A wing (w 2 the fore pair, 3 the hind): x its side (-1, 1), y across its
                              //chord (-1 the trailing edge, 1 the leading), z how far out (0 the root, 1 the tip, the quad a
                              //little past it)
    float Index : TEXCOORD1;  //the instance: which of DRAGONFLY_COUNT
};

struct DragonflyVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float4 Local : TEXCOORD1;   //x along the body or across a wing's chord, y across the body or out along a wing, z 1 on a
                                //wing, w which kind
    float3 Normal : TEXCOORD2;
    float2 Light : TEXCOORD3;   //x the clouds' sun where it flies
};

//Its k-th hover point (xz) and the height it hovers at there (y): round the pond within its shore, or along the brook
//within its water, DRAGONFLY_PATROL either way of its post
float3 DragonflyPoint(float index, HASH seed, float k)
{
    HASH roll = HashSalt(seed, HASH_SALT(k + 11.0));
    float u = HashBits(roll, 0u, 10u) * 2.0 - 1.0;
    float v = HashBits(roll, 10u, 10u) * 2.0 - 1.0;
    float over = 0.3 + 0.6 * HashBits(roll, 20u, 8u);
    [branch]
    if (index < DRAGONFLY_POND)
    {
        float a = 6.2831853 * (index + HashBits(seed, 0u, 8u)) / DRAGONFLY_POND;
        float r = PondRadius * PondOutline(a) * (0.55 + 0.25 * HashBits(seed, 8u, 8u));
        a += u * DRAGONFLY_PATROL / r;
        r = clamp(r + v * 0.6 * DRAGONFLY_PATROL, 0.25 * PondRadius, 0.9 * PondRadius * PondOutline(a));
        float2 pond = PondCentre + r * float2(cos(a), sin(a));
        return float3(pond.x, PondLevel - POND_DROP + over, pond.y);
    }
    float start = ClearingRadius * BROOK_START + 1.4 * PondRadius + DRAGONFLY_PATROL;
    float d = lerp(start, BROOK_CARVE_FADE - DRAGONFLY_PATROL,
                   (index - DRAGONFLY_POND + HashBits(seed, 0u, 8u)) / (DRAGONFLY_COUNT - DRAGONFLY_POND));
    d += u * DRAGONFLY_PATROL;
    float2 brook = BrookPointAt(d, v * 0.7 * BrookWaterHalf(d));
    return float3(brook.x, BrookReference(d) - BROOK_DROP * BrookPresence(d) + over, brook.y);
}

//The body's half-width along it, a share of its widest: the eyes round at the head, the thorax, and the abdomen tapering to
//the tail
float DragonflyBody(float along)
{
    float eye = (along - 0.86) / 0.14;
    float eyes = 0.8 * sqrt(saturate(1.0 - eye * eye));
    float abdomen = lerp(0.3, 0.45, saturate((along + 1.0) / 1.36));
    return along > 0.74 ? max(eyes, 0.5) : (along > 0.36 ? 0.8 : abdomen);
}

//Its colour: 0 a blue chaser (a powder-blue abdomen, a brown thorax), 1 an emerald (green all over), 2 a red darter; the
//abdomen ringed darker at each segment, the eyes dark
float3 DragonflyColor(float kind, float along)
{
    float3 abdomen = kind < 0.5 ? float3(0.22, 0.45, 0.90) : (kind < 1.5 ? float3(0.05, 0.42, 0.14) : float3(0.78, 0.09, 0.03));
    float3 thorax = kind < 0.5 ? float3(0.22, 0.13, 0.06) : (kind < 1.5 ? float3(0.06, 0.34, 0.12) : float3(0.45, 0.10, 0.04));
    float3 eyes = kind < 1.5 ? float3(0.05, 0.10, 0.10) : float3(0.25, 0.06, 0.04);
    float ring = step(frac(along * 5.0 + 0.3), 0.14);
    float3 color = along > 0.74 ? eyes : (along > 0.36 ? thorax : abdomen * (1.0 - 0.6 * ring));
    return color;
}

DragonflyVertexOutput MeadowDragonfliesVS(DragonflyVertexInput input)
{
    DragonflyVertexOutput output = (DragonflyVertexOutput)0;
    output.Position = BLADE_NONE;

    HASH seed = HashSalt(HashCell(float2(input.Index, 1340.0)), 7u);

    //ITS HUNT: each step it darts from one point to the next in DRAGONFLY_DART and hovers there for the rest of the step, a
    //little unsteady
    float t = MeadowTime;
    float stride = DRAGONFLY_STEP + 1.1 * HashBits(seed, 16u, 8u);
    float clock = t / stride + HashBits(seed, 24u, 8u);
    float k = floor(clock);
    float into = frac(clock) * stride;
    float3 from = DragonflyPoint(input.Index, seed, k);
    float3 to = DragonflyPoint(input.Index, seed, k + 1.0);
    float dart = smoothstep(0.0, DRAGONFLY_DART, into);
    HASH seed2 = HashSalt(seed, 2u);
    float phase = 6.2831853 * HashBits(seed2, 0u, 8u);
    float3 centre = lerp(from, to, dart)
        + float3(0.04 * sin(2.3 * t + phase), 0.03 * sin(3.1 * t + 2.0 * phase), 0.04 * cos(1.7 * t + phase));

    float range = distance(CameraPosition, centre);
    float size = (1.0 - smoothstep(0.8 * DRAGONFLY_FAR, DRAGONFLY_FAR, range)) * (0.85 + 0.3 * HashBits(seed2, 8u, 8u));
    [branch]
    if (size <= 0.0) return output;

    //Its nose along this step's dart, wandering a little as it hovers, and dipped while it darts. In the last DRAGONFLY_TURN of
    //a hover it turns onto the next step's dart, the shorter way round, so it ends the step facing where the next starts and
    //the nose never turns about in a frame
    float3 next = DragonflyPoint(input.Index, seed, k + 2.0);
    float2 now = to.xz - from.xz, onward = next.xz - to.xz;
    float facing = atan2(now.y, now.x + 1e-6);
    float turnBy = atan2(onward.y, onward.x + 1e-6) - facing;
    turnBy -= 6.2831853 * round(turnBy / 6.2831853);
    float yaw = facing + turnBy * smoothstep(stride - DRAGONFLY_TURN, stride, into) + 0.12 * sin(0.8 * t + phase);
    float2 heading = float2(cos(yaw), sin(yaw));
    float pitch = -0.6 * dart * (1.0 - dart);
    float3 forward = float3(heading.x, 0.0, heading.y);
    float3 side = float3(heading.y, 0.0, -heading.x);
    float3 axis = forward * cos(pitch) + float3(0.0, sin(pitch), 0.0);
    float3 back = cross(axis, side);   //the body's own up

    float body = DRAGONFLY_LENGTH * size;
    float which = input.Part.x;
    float3 worldPosition;
    float3 normal;
    [branch]
    if (input.Part.w > 1.5)
    {
        //A wing, hinged at the thorax, the fore pair ahead of the hind, beating in turn round a rest a little over the level
        float hind = input.Part.w > 2.5 ? 1.0 : 0.0;
        float beat = 6.2831853 * DRAGONFLY_BEAT * t + phase + 1.5707963 * hind;
        float angle = DRAGONFLY_REST + DRAGONFLY_SWING * sin(beat);
        float3 outward = side * (which * cos(angle)) + back * sin(angle);
        float span = DRAGONFLY_WING * size;
        float root = (hind > 0.5 ? 0.21 : 0.30) * body;
        worldPosition = centre + axis * (root + input.Part.y * 0.12 * span - hind * 0.08 * span * input.Part.z)
            + outward * (input.Part.z * span);
        normal = cross(axis, outward) * which;
        output.Local = float4(input.Part.y, input.Part.z, 1.0, 0.0);
    }
    else
    {
        //The body: a slim strip each way along it, cut to its outline in the pixel shader
        float3 across = input.Part.w > 0.5 ? back : side;
        worldPosition = centre + axis * (input.Part.y * 0.5 * body) + across * (input.Part.z * 0.06 * body);
        normal = input.Part.w > 0.5 ? side : back;
        output.Local = float4(input.Part.y, input.Part.z, 0.0, 0.0);
    }
    output.Local.w = floor(HashBits(seed2, 16u, 8u) * 2.999);

    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Normal = normal;
    output.Light = float2(CloudSunlight(centre, SunDirection), 0.0);
    return output;
}

float4 MeadowDragonfliesPS(DragonflyVertexOutput input) : COLOR
{
    float3 worldPosition = input.WorldPosition;
    float3 toCamera = normalize(CameraPosition - worldPosition);
    float3 normal = normalize(input.Normal);
    normal = dot(normal, toCamera) < 0.0 ? -normal : normal;

    float3 albedo;
    float translucent;
    float glint = 0.0;
    [branch]
    if (input.Local.z > 0.5)
    {
        //A wing: a long clear blade, its leading edge and veins dark, a dark spot (the pterostigma) near its tip; the clear
        //membrane is a fifth of its pixels, grey, so the scene's samples blend it into a glassy veil (a third, pale, read as
        //paper close up)
        float2 at = input.Local.xy;
        float2 blade = float2(at.x / 0.95, (at.y - 0.52) / 0.5);
        clip(1.0 - dot(blade, blade));
        float stigma = step(0.78, at.y) * step(at.y, 0.88) * step(0.45, at.x);
        float vein = max(step(0.82, at.x), step(frac(at.y * 9.0), 0.07));
        float solid = max(stigma, 0.6 * vein);
        float2 pixel = input.Position.xy;
        clip(max(solid, 0.2) - frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 1e-4);
        albedo = lerp(float3(0.60, 0.65, 0.68), float3(0.10, 0.08, 0.06), max(stigma, 0.5 * vein));
        translucent = 0.7;
        glint = 1.0 - stigma;
    }
    else
    {
        clip(DragonflyBody(input.Local.x) - abs(input.Local.y));
        albedo = DragonflyColor(input.Local.w, input.Local.x);
        translucent = 0.1;
    }

    //The shade the planting lays (the field's ShadeMap), at the ground under it: a crown's shade falls on the water's edge too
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
    //A wing catches the sun where it mirrors it to the lens
    float mirror = saturate(dot(reflect(-SunDirection, normal), toCamera));
    color += glint * 0.5 * SunColor * sunlight * pow(max(mirror, 1e-4), 24.0);

    float haze = saturate(distance(CameraPosition, worldPosition) / HorizonHazeDistance);
    color = lerp(color, HorizonColor, haze * haze);
    return float4(FarFadeToSky(color, worldPosition), 1.0);
}

technique MeadowDragonflies
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowDragonfliesVS();
        PixelShader = compile PS_SHADERMODEL MeadowDragonfliesPS();
    }
};
