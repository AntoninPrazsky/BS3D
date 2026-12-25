//THE INSECTS NEAR THE LENS on High and Ultra (#1421): a bumblebee with a furred body, a head, legs and veined wings, and a
//butterfly with a body between four patterned wings, meshes (MeadowInsectMesh.cs) in the very flights the simple models of
//Bees.fxh and Butterflies.fxh fly (BeeFlight, ButterflyFlight), handed over to those by InsectDetail's reach through a dither.
//MeadowInsects.cs lays their cells and draws them. A model's frame is x towards the head, y its own up, z to its side, which is
//-side of the pose's (side = cross(up, axis)), so a triangle keeps its winding. DirectX only, as the blades (Meadow.fx includes
//it under !OPENGL).

//The parts of a body, as MeadowInsectMesh names them; the six legs are INSECT_LEG and the five after it
static const float INSECT_ABDOMEN = 0.0;
static const float INSECT_THORAX = 1.0;
static const float INSECT_HEAD = 2.0;
static const float INSECT_EYE = 3.0;
static const float INSECT_ANTENNA = 4.0;
static const float INSECT_LEG = 5.0;
static const float HIND_WING = 2.0;                              //what a hindwing's x is over a forewing's
static const float3 BEE_WING_ROOT = float3(0.28, 0.44, 0.17);    //where a bee's wing is rooted, in half lengths
static const float BEE_FAN = 1.15;                               //how far its beat sweeps to either side of straight out, radians
static const float INSECT_VEINS = 8.0;                           //the veins that run out through a butterfly's wing

struct InsectVertexInput
{
    float3 Position : POSITION0;
    float3 Normal : NORMAL0;
    float2 Part : TEXCOORD0;   //x which part, y how far out in the fur or along a limb; on a wing x how far out from the root
                               //(a hindwing's HIND_WING more) and y how far round from its leading edge to its inner one
    float2 Cell : TEXCOORD1;   //the instance: its cell, in cells from its kind's origin
};

struct InsectVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float3 Model : TEXCOORD2;                    //where on the model; on a butterfly's wing its own axis, in the world
    float3 ModelNormal : TEXCOORD3;              //the model's normal; x a butterfly's kind on its wing, y how far a bee's wings beat
    float2 Part : TEXCOORD4;
    nointerpolation float2 Light : TEXCOORD5;    //x the clouds' sun where it is; y how much of it this model draws
};

//The sun on it and how open the sky over it is: the clouds', the planting's shade map at the ground under it, the sun's map
float InsectSun(float3 worldPosition, float clouds, out float open)
{
    float2 planted = float2(1.0, 1.0);
    [branch]
    if (ShadeFrame.z > 0.0)
    {
        float2 shadeUv = (worldPosition.xz - ShadeFrame.xy) * ShadeFrame.z;
        float2 inside = step(abs(shadeUv - 0.5), 0.5);
        planted = lerp(planted, tex2Dlod(ShadeLinear, float4(shadeUv, 0.0, 0.0)).xy, inside.x * inside.y);
    }
    open = planted.x;
    float sunlight = clouds * planted.y * lerp(1.0, planted.x, SHADE_POOL_SUN);
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, float3(0.0, 1.0, 0.0), SunDirection);
    return sunlight;
}

float3 InsectSky(float3 direction)
{
    return lerp(HorizonColor, ZenithColor, saturate(direction.y * 0.5 + 0.5)) * AmbientStrength;
}

//A shiny skin's own light: the sky it mirrors, more of it edge on, and the sun's glint
float3 InsectGloss(float3 normal, float3 toCamera, float sunlight, float sharp)
{
    float edge = 1.0 - saturate(dot(normal, toCamera));
    float mirrored = 0.04 + 0.5 * edge * edge * edge * edge;
    float glint = pow(max(dot(reflect(-toCamera, normal), SunDirection), 1e-4), sharp);
    return InsectSky(reflect(-toCamera, normal)) * mirrored + SunColor * (sunlight * glint * 0.9);
}

float4 InsectColor(float3 color, float3 worldPosition)
{
    float haze = saturate(distance(CameraPosition, worldPosition) / HorizonHazeDistance);
    return float4(FarFadeToSky(lerp(color, HorizonColor, haze * haze), worldPosition), 1.0);
}

//THE FUR: of a shell `out01` of its length out, the pixels a hair passes through are kept. The hairs are rooted in cells of the
//body's own directions, `rings` of them from nose to tail and as many round it as fit there, each of a length and a place of its
//own and thinner towards its tip. Returns the hair's roll, or -1 where there is none
float InsectHair(float3 direction, float rings, float out01)
{
    float polar = acos(clamp(direction.x, -1.0, 1.0)) / 3.14159265 * rings;
    float ring = floor(polar);
    float around = max(round(2.0 * rings * sin((ring + 0.5) / rings * 3.14159265)), 3.0);
    float turn = frac(atan2(direction.z, direction.y + 1e-6) / 6.2831853 + 0.618 * ring) * around;
    float2 cell = float2(ring, min(floor(turn), around - 1.0));
    HASH roll = HashSalt(HashCell(cell), 1421u);
    float2 off = float2(polar - cell.x, turn - cell.y) - 0.5 - 0.35 * (float2(HashBits(roll, 0u, 6u), HashBits(roll, 6u, 6u)) - 0.5);
    float tall = 0.55 + 0.45 * HashBits(roll, 12u, 6u);
    float wide = 0.62 * sqrt(saturate(1.0 - out01 / tall));
    return dot(off, off) <= wide * wide ? HashBits(roll, 18u, 8u) : -1.0;
}

//--- The bumblebee ---------------------------------------------------------------------------------------------------------

InsectVertexOutput MeadowBeeBodyVS(InsectVertexInput input)
{
    InsectVertexOutput output = (InsectVertexOutput)0;
    output.Position = BLADE_NONE;
    BeeKept kept = BeeIn(input.Cell);
    [branch]
    if (kept.drawn < 0.5 || kept.near <= 0.0) return output;
    BeePose bee = BeeFlight(kept);

    float3 side = normalize(cross(bee.up, bee.axis));
    float3 back = cross(bee.axis, side);
    float3 at = input.Position;
    float part = round(input.Part.x), along = input.Part.y;
    [branch]
    if (part >= INSECT_LEG)
    {
        //In the air the legs hang drawn up and trailing; on a flower they step, three and three, as it crawls
        float leg = part - INSECT_LEG;
        float step3 = sin(MeadowTime * 14.0 + 3.14159265 * fmod(leg, 2.0) + (leg > 2.5 ? 3.14159265 : 0.0));
        at += float3(0.05 * step3, 0.05 * max(step3, 0.0), 0.0) * (along * (1.0 - bee.lift));
        at = lerp(at, float3(at.x - 0.30 * along, at.y + 0.16 * along, at.z * (1.0 - 0.45 * along)), bee.lift);
    }
    else if (part >= INSECT_ANTENNA)
        at.y += 0.05 * along * sin(MeadowTime * 7.0 + 6.0 * HashBits(kept.seed, 16u, 6u) + sign(at.z));

    float3 worldPosition = bee.centre + (bee.axis * at.x + back * at.y - side * at.z) * bee.halfLength;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Normal = bee.axis * input.Normal.x + back * input.Normal.y - side * input.Normal.z;
    output.Model = input.Position;
    output.ModelNormal = input.Normal;
    output.Part = input.Part;
    output.Light = float2(CloudSunlight(bee.centre, SunDirection), kept.near);
    return output;
}

float4 MeadowBeeBodyPS(InsectVertexOutput input) : COLOR
{
    clip(input.Light.y - InsectDither(input.Position.xy) - 1e-4);
    float part = round(input.Part.x);
    float3 worldPosition = input.WorldPosition;
    float3 normal = normalize(input.Normal);
    float3 toCamera = normalize(CameraPosition - worldPosition);
    float open;
    float sunlight = InsectSun(worldPosition, input.Light.x, open);
    float facing = dot(normal, SunDirection);
    float3 color;

    [branch]
    if (part < INSECT_EYE)
    {
        //THE COAT: banded as the simple model's (BeeColor) along the body, each hair straying a little over the band's edge,
        //darker at its root where its neighbours shade it, and let through by the sun at the outline
        float hair = InsectHair(normalize(input.ModelNormal), part == INSECT_ABDOMEN ? 30.0 : (part == INSECT_THORAX ? 24.0 : 15.0), input.Part.y);
        clip(input.Part.y > 0.0 ? hair : 1.0);
        float stray = hair < 0.0 ? 0.5 : hair;
        float3 coat = part == INSECT_HEAD ? float3(0.05, 0.043, 0.037) : BeeColor(input.Model.x + 0.10 * (stray - 0.5));
        coat *= (0.80 + 0.4 * stray) * lerp(0.22, 1.15, input.Part.y);
        float edge = 1.0 - saturate(dot(normal, toCamera));
        float lit = saturate((facing + 0.45) / 1.45);
        float back = saturate(dot(-toCamera, SunDirection) * 0.6 + 0.4) * edge * edge * input.Part.y;
        color = coat * (InsectSky(normal) * open + SunColor * (lit * sunlight))
            + lerp(coat, float3(0.55, 0.50, 0.42), 0.35) * SunColor * (back * 0.7 * sunlight)
            + InsectSky(normal) * (0.05 * edge * edge * open);
    }
    else
    {
        //Its bare parts, a dark horn that shines: the eyes, the antennae and the legs, a hind one with its load of pollen
        float3 horn = part == INSECT_EYE ? float3(0.020, 0.014, 0.012) : float3(0.045, 0.034, 0.028);
        float leg = fmod(part - INSECT_LEG, 3.0);
        float load = part >= INSECT_LEG && leg == 2.0 ? smoothstep(0.34, 0.42, input.Part.y) * (1.0 - smoothstep(0.62, 0.70, input.Part.y)) : 0.0;
        horn = lerp(horn, float3(0.90, 0.46, 0.06), load);
        color = horn * (InsectSky(normal) * open + SunColor * (saturate(facing) * sunlight))
            + InsectGloss(normal, toCamera, sunlight, part == INSECT_EYE ? 60.0 : 24.0) * (1.0 - load);
    }
    return InsectColor(color, worldPosition);
}

InsectVertexOutput MeadowBeeWingsVS(InsectVertexInput input)
{
    InsectVertexOutput output = (InsectVertexOutput)0;
    output.Position = BLADE_NONE;
    BeeKept kept = BeeIn(input.Cell);
    [branch]
    if (kept.drawn < 0.5 || kept.near <= 0.0) return output;
    BeePose bee = BeeFlight(kept);

    float3 side = normalize(cross(bee.up, bee.axis));
    float3 back = cross(bee.axis, side);
    float hind = input.Part.x > 0.5 * (HIND_WING + 1.0) ? 1.0 : 0.0;
    float out01 = input.Part.x - HIND_WING * hind;
    float which = input.Position.z < 0.0 ? -1.0 : 1.0;
    float3 root = float3(BEE_WING_ROOT.xy, BEE_WING_ROOT.z * which);
    float beat = saturate(bee.lift * 4.0);   //as the simple model's: open as soon as it lifts

    //FOLDED, it is turned back over the abdomen, its leading edge outwards and a little lower, the two overlapping behind
    float reach = abs(input.Position.z) - BEE_WING_ROOT.z, chord = input.Position.x - root.x;
    float swept = hind > 0.5 ? 0.30 : 0.22;
    float3 folded = root + float3(-cos(swept) * reach - 0.35 * chord * sin(swept), 0.05 + 0.02 * hind - 0.10 * reach - 0.35 * chord,
        which * (sin(swept) * reach + chord * 0.75));
    //BEATING, two hundred strokes a second, it is the blur it leaves: a fan about its root (MeadowBeeWingsPS)
    float turn = (0.5 - input.Part.y) * 2.0 * BEE_FAN;
    float3 fanned = root + float3(sin(turn), 0.10 + 0.22 * sin(turn), which * cos(turn)) * (out01 * (hind > 0.5 ? 0.80 : 1.18));
    float3 at = lerp(folded, fanned, beat);

    float3 worldPosition = bee.centre + (bee.axis * at.x + back * at.y - side * at.z) * bee.halfLength;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Normal = back;
    output.ModelNormal = float3(0.0, beat, 0.0);
    output.Part = input.Part;
    output.Light = float2(CloudSunlight(bee.centre, SunDirection), kept.near);
    return output;
}

//A line of the wing `at` 0, as wide as `width` and never thinner than a pixel, fading as it falls under one
float InsectLine(float at, float width)
{
    float pixel = max(fwidth(at), 1e-5);
    float wide = max(width, 0.7 * pixel);
    return (1.0 - smoothstep(wide - 0.5 * pixel, wide + 0.5 * pixel, abs(at))) * saturate(width / (0.35 * pixel));
}

//A film laid over what is behind it (premultiplied): the folded wing's smoky membrane and its dark veins, or the beat's blur
float4 MeadowBeeWingsPS(InsectVertexOutput input) : COLOR
{
    float hind = input.Part.x > 0.5 * (HIND_WING + 1.0) ? 1.0 : 0.0;
    float s = input.Part.x - HIND_WING * hind, m = input.Part.y;
    float beat = input.ModelNormal.y;
    float3 toCamera = normalize(CameraPosition - input.WorldPosition);
    float3 normal = normalize(input.Normal);
    normal = dot(normal, toCamera) < 0.0 ? -normal : normal;

    //The veins: the leading edge's double one, three that run out and fork, the cross veins that shut the cells, and the rim
    float veins = InsectLine(m - 0.03, 0.035);
    veins = max(veins, InsectLine(m - 0.15 - 0.05 * s, 0.018) * step(s, 0.85));
    veins = max(veins, InsectLine(m - 0.42 - 0.12 * s * s, 0.020) * step(s, 0.88));
    veins = max(veins, InsectLine(m - 0.42 + 0.35 * (s - 0.42), 0.016) * step(0.42, s) * step(s, 0.82));
    veins = max(veins, InsectLine(m - 0.70 - 0.10 * s, 0.018) * step(s, 0.80));
    veins = max(veins, InsectLine(s - 0.44 - 0.10 * m, 0.010) * step(m, 0.75));
    veins = max(veins, InsectLine(s - 0.68 + 0.08 * m, 0.010) * step(m, 0.60));
    veins = max(veins, InsectLine(s - 0.84, 0.010) * step(m, 0.72) * step(0.12, m));
    float stigma = smoothstep(0.60, 0.64, s) * (1.0 - smoothstep(0.74, 0.78, s)) * (1.0 - smoothstep(0.10, 0.15, m)) * (1.0 - hind);
    float dark = max(veins, stigma) * (1.0 - 0.4 * hind);

    //The blur: thickest where the stroke turns, thinner out towards the tip, which passes fastest, and gone softly at every edge: a
    //fan cut off sharp reads as a sheet of glass laid over the bee. The hindwing goes with the fore
    float turned = abs(2.0 * m - 1.0);
    float blur = (0.15 + 0.27 * turned * turned) * (1.0 - smoothstep(0.62, 1.0, turned)) * (1.0 - 0.35 * s) * smoothstep(0.05, 0.35, s) * (1.0 - smoothstep(0.70, 1.0, s));
    blur = hind > 0.5 ? 0.0 : blur;

    float open;
    float sunlight = InsectSun(input.WorldPosition, input.Light.x, open);
    float3 light = InsectSky(normal) * open + SunColor * (0.45 * sunlight * (0.35 + 0.65 * abs(dot(normal, SunDirection))));
    float cover = lerp(lerp(0.20, 0.85, dark), blur, beat);
    float3 film = lerp(lerp(float3(0.42, 0.36, 0.28), float3(0.07, 0.045, 0.03), dark), float3(0.55, 0.53, 0.50), beat);
    //The membrane mirrors the sky and glints where it mirrors the sun, whatever shows through it
    float3 gloss = InsectGloss(normal, toCamera, sunlight, 40.0) * (1.0 - beat);
    float3 color = film * light * cover + gloss * (0.6 * (1.0 - dark));
    float share = input.Light.y;
    return float4(color * share, saturate(cover) * share);
}

//--- The butterfly --------------------------------------------------------------------------------------------------------

InsectVertexOutput MeadowButterflyBodyVS(InsectVertexInput input)
{
    InsectVertexOutput output = (InsectVertexOutput)0;
    output.Position = BLADE_NONE;
    ButterflyPose butterfly = ButterflyFlight(input.Cell);
    [branch]
    if (butterfly.drawn < 0.5 || butterfly.near <= 0.0) return output;

    //The abdomen swings a little against the wings' beat
    float3 at = input.Position;
    at.y += 0.35 * min(at.x + 0.02, 0.0) * butterfly.bend * 0.35;
    float3 worldPosition = butterfly.centre + (butterfly.axis * at.x + butterfly.back * at.y - butterfly.side * at.z) * butterfly.span;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Normal = butterfly.axis * input.Normal.x + butterfly.back * input.Normal.y - butterfly.side * input.Normal.z;
    output.Model = float3(input.Position.x, input.Position.y, butterfly.kind);
    output.ModelNormal = input.Normal;
    output.Part = input.Part;
    output.Light = float2(CloudSunlight(butterfly.centre, SunDirection), butterfly.near);
    return output;
}

float4 MeadowButterflyBodyPS(InsectVertexOutput input) : COLOR
{
    clip(input.Light.y - InsectDither(input.Position.xy) - 1e-4);
    float part = round(input.Part.x);
    float kind = round(input.Model.z);
    float3 worldPosition = input.WorldPosition;
    float3 normal = normalize(input.Normal);
    float3 toCamera = normalize(CameraPosition - worldPosition);
    float open;
    float sunlight = InsectSun(worldPosition, input.Light.x, open);
    float facing = dot(normal, SunDirection);

    //Dark above and pale below, the thorax's hair the wings' own colour greyed
    float3 pale = kind < 0.5 ? float3(0.62, 0.62, 0.58) : (kind < 1.5 ? float3(0.70, 0.62, 0.30) : float3(0.48, 0.27, 0.12));
    float below = smoothstep(0.1, -0.5, input.ModelNormal.y);
    float3 albedo = lerp(float3(0.07, 0.06, 0.05), pale * 0.7, below);
    float gloss = 0.35;
    [branch]
    if (part == INSECT_THORAX)
    {
        float hair = InsectHair(normalize(input.ModelNormal), 14.0, input.Part.y);
        clip(input.Part.y > 0.0 ? hair : 1.0);
        albedo = lerp(float3(0.10, 0.085, 0.07), pale * 0.75, 0.45 + 0.35 * below) * lerp(0.35, 1.2, input.Part.y);
        gloss = 0.0;
    }
    else if (part == INSECT_ABDOMEN)
        albedo *= 0.65 + 0.35 * smoothstep(0.10, 0.30, abs(frac(input.Model.x * 22.0) - 0.5) * 2.0);   //its rings
    else if (part == INSECT_EYE)
        albedo = float3(0.10, 0.05, 0.03);
    else if (part == INSECT_ANTENNA)
        albedo = lerp(float3(0.09, 0.07, 0.055), float3(0.50, 0.34, 0.12), smoothstep(0.90, 1.0, input.Part.y));

    float3 color = albedo * (InsectSky(normal) * open + SunColor * (saturate((facing + 0.2) / 1.2) * sunlight))
        + InsectGloss(normal, toCamera, sunlight, 30.0) * gloss;
    return InsectColor(color, worldPosition);
}

InsectVertexOutput MeadowButterflyWingsVS(InsectVertexInput input)
{
    InsectVertexOutput output = (InsectVertexOutput)0;
    output.Position = BLADE_NONE;
    ButterflyPose butterfly = ButterflyFlight(input.Cell);
    [branch]
    if (butterfly.drawn < 0.5 || butterfly.near <= 0.0) return output;

    //Hinged along the body and out to its side at the beat's angle, as the simple model's, its outer half bent back by the air
    float which = input.Position.z < 0.0 ? 1.0 : -1.0;   //the pose's side: the model's z is -side
    float outwards = abs(input.Position.z);
    float bent = 0.30 * butterfly.bend * outwards * outwards;
    float angle = butterfly.angle + bent;
    float3 outward = butterfly.side * (which * cos(angle)) + butterfly.back * sin(angle);
    float3 worldPosition = butterfly.centre + (butterfly.axis * input.Position.x + butterfly.back * input.Position.y + outward * outwards) * butterfly.span;
    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Normal = cross(butterfly.axis, outward) * which;
    output.Model = butterfly.axis;
    output.ModelNormal = float3(butterfly.kind, 0.0, 0.0);
    output.Part = input.Part;
    output.Light = float2(CloudSunlight(butterfly.centre, SunDirection), butterfly.near);
    return output;
}

//A round spot of the wing's pattern at (`s`, `m`), `size` across in the share of the wing's reach, over 0 inside it
float InsectSpot(float2 at, float s, float m, float size)
{
    float2 off = float2(at.x - s, (at.y - m) * 0.95 * max(at.x, 0.2));
    float beyond = length(off) - size;
    return 1.0 - smoothstep(-0.5, 0.5, beyond / max(fwidth(beyond), 1e-5));
}

float InsectEdge(float at)
{
    return smoothstep(-0.5, 0.5, at / max(fwidth(at), 1e-5));
}

//A wing's colour at `at` (x how far out, y how far round) of the fore or the hind wing: the three kinds' own grounds, marks and
//margins, the simple model's colours; `vein` how much of a vein is there, `cell` how far round the space between two veins
float3 ButterflyScales(float kind, float hind, float2 at, float under, float vein, float cell)
{
    float s = at.x, m = at.y;
    float root = smoothstep(0.02, 0.28, s);
    //The margin follows the veins: it reaches in along each one and draws back between them
    float reach = 0.05 * abs(cell - 0.5) * 2.0;
    if (kind < 0.5)
    {
        //THE WHITE: a black tip running down the forewing's margin, two spots on it, one at the hindwing's front; its underside
        //creamy, the hindwing's dusted green
        float3 scales = float3(0.94, 0.94, 0.90) * lerp(0.55, 1.0, root);
        float tip = InsectEdge(s + reach - 0.78 - 0.42 * m) * (1.0 - hind);
        float spots = hind > 0.5 ? InsectSpot(at, 0.66, 0.10, 0.045) : max(InsectSpot(at, 0.62, 0.40, 0.055), InsectSpot(at, 0.58, 0.74, 0.050));
        float3 above = lerp(scales, float3(0.09, 0.085, 0.085), max(tip, spots));
        float3 below = lerp(scales * float3(1.0, 0.97, 0.80), hind > 0.5 ? float3(0.72, 0.74, 0.42) : float3(0.90, 0.88, 0.66), hind > 0.5 ? 0.75 : 0.6 * tip);
        below = lerp(below, float3(0.16, 0.15, 0.13), 0.8 * spots * (1.0 - hind));
        return lerp(lerp(above, below, under), float3(0.34, 0.33, 0.28), 0.55 * vein);
    }
    if (kind < 1.5)
    {
        //THE YELLOW: a brimstone's leaf, an orange spot in the middle of each wing, a brown dot where each vein meets the rim
        float3 scales = float3(0.96, 0.88, 0.30) * lerp(0.72, 1.0, root);
        scales = lerp(scales, float3(0.93, 0.74, 0.14), 0.5 * smoothstep(0.55, 1.0, s));
        float spot = InsectSpot(at, 0.52, hind > 0.5 ? 0.42 : 0.40, 0.050);
        float dots = InsectEdge(s - 0.965) * smoothstep(0.30, 0.42, abs(cell - 0.5));
        float3 above = lerp(lerp(scales, float3(0.92, 0.30, 0.03), spot), float3(0.45, 0.20, 0.05), dots);
        float3 below = lerp(scales * float3(0.86, 0.95, 0.95), float3(0.55, 0.28, 0.12), max(0.7 * spot, dots));
        return lerp(lerp(above, below, under), float3(0.66, 0.52, 0.10), 0.6 * vein);
    }
    //THE ORANGE: a tortoiseshell. Black bars and yellow ones by turns along the forewing's front edge and a white mark by its tip, two
    //dots and a blot behind them; the hindwing dark to its middle; and round all four a black margin with a blue half moon between
    //every two veins. Its underside is bark: brown, dark to the middle, a paler band outside
    float3 orange = lerp(float3(0.88, 0.24, 0.03), float3(0.90, 0.33, 0.04), smoothstep(0.4, 0.9, s));
    float3 black = float3(0.045, 0.035, 0.03);
    float3 above;
    if (hind < 0.5)
    {
        float front = 1.0 - InsectEdge(m - 0.27 + 0.10 * s);
        float bar = InsectEdge(0.090 - abs(s - 0.32)) + InsectEdge(0.060 - abs(s - 0.57)) + InsectEdge(0.050 - abs(s - 0.78));
        above = lerp(orange, lerp(float3(0.92, 0.66, 0.16), black, saturate(bar)), front);
        above = lerp(above, float3(0.94, 0.92, 0.86), InsectSpot(at, 0.865, 0.10, 0.034));
        float blots = max(max(InsectSpot(at, 0.63, 0.46, 0.036), InsectSpot(at, 0.60, 0.62, 0.032)), InsectSpot(at, 0.44, 0.86, 0.075));
        above = lerp(above, black, blots);
        above *= lerp(0.45, 1.0, root);
    }
    else
        above = lerp(float3(0.13, 0.075, 0.04), orange, InsectEdge(s - 0.50 - 0.05 * sin(m * 9.0)));
    float margin = InsectEdge(s + reach - 0.885);
    above = lerp(above, black, margin);
    float moon = InsectEdge(0.026 - length(float2(s - 0.925, (cell - 0.5) * 0.075)));
    above = lerp(above, float3(0.16, 0.34, 0.80), moon);
    float3 below = lerp(float3(0.12, 0.085, 0.055), float3(0.42, 0.29, 0.17), InsectEdge(s - 0.56 - 0.05 * sin(m * 11.0)) * (1.0 - 0.7 * margin));
    below *= 0.85 + 0.3 * frac(sin(floor(s * 26.0) * 12.99 + floor(m * 34.0) * 78.23) * 43758.5);
    return lerp(lerp(above, below, under), black, 0.65 * vein);
}

float4 MeadowButterflyWingsPS(InsectVertexOutput input) : COLOR
{
    clip(input.Light.y - InsectDither(input.Position.xy) - 1e-4);
    float hind = input.Part.x > 0.5 * (HIND_WING + 1.0) ? 1.0 : 0.0;
    float2 at = float2(input.Part.x - HIND_WING * hind, input.Part.y);
    float kind = round(input.ModelNormal.x);

    //The veins run out from the cell in the wing's middle to the rim, and one runs round the cell
    float fan = at.y * INSECT_VEINS;
    float cell = frac(fan);
    float shut = 0.46 + 0.05 * cos((at.y - 0.45) * 6.0);
    float inCell = step(at.x, shut) * step(0.18, at.y) * step(at.y, 0.72);
    float width = 0.0060 * INSECT_VEINS / max(at.x, 0.15);
    float vein = InsectLine((cell > 0.5 ? cell - 1.0 : cell), width) * (1.0 - inCell);
    vein = max(vein, InsectLine(at.x - shut, 0.006) * step(0.18, at.y) * step(at.y, 0.72));

    float3 worldPosition = input.WorldPosition;
    float3 toCamera = normalize(CameraPosition - worldPosition);
    float3 normal = normalize(input.Normal);
    float under = dot(normal, toCamera) < 0.0 ? 1.0 : 0.0;
    //The wing is ribbed: it stands up a little along each vein. Any more of it and the wing reads as pleated paper
    normal = normalize(normal + input.Model * (0.09 * sin(6.2831853 * cell) * smoothstep(0.35, 0.7, at.x)));
    normal = under > 0.5 ? -normal : normal;

    float3 albedo = ButterflyScales(kind, hind, at, under, vein, cell);
    float open;
    float sunlight = InsectSun(worldPosition, input.Light.x, open);
    float facing = dot(normal, SunDirection);
    //The sun comes through the scales, warmed by them, and their dust has a sheen seen along the wing
    float3 color = albedo * (InsectSky(normal) * open + SunColor * (saturate(facing) * sunlight))
        + albedo * lerp(albedo, float3(1.0, 1.0, 1.0), 0.45) * SunColor * (0.55 * saturate(-facing) * sunlight);
    float edge = 1.0 - saturate(dot(normal, toCamera));
    color += InsectSky(reflect(-toCamera, normal)) * (0.10 * edge * edge * edge * open);
    return InsectColor(color, worldPosition);
}

technique MeadowBeeBody
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowBeeBodyVS();
        PixelShader = compile PS_SHADERMODEL MeadowBeeBodyPS();
    }
};

technique MeadowBeeWings
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowBeeWingsVS();
        PixelShader = compile PS_SHADERMODEL MeadowBeeWingsPS();
    }
};

technique MeadowButterflyBody
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowButterflyBodyVS();
        PixelShader = compile PS_SHADERMODEL MeadowButterflyBodyPS();
    }
};

technique MeadowButterflyWings
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowButterflyWingsVS();
        PixelShader = compile PS_SHADERMODEL MeadowButterflyWingsPS();
    }
};
