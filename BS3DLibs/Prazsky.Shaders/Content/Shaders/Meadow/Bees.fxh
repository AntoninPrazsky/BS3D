//THE BEES (#1340): bumblebees at the flowers near the lens on Medium, High and Ultra (#1421). A share of the big flowers that
//stand keeps one, which flies from flower to flower among its own cell's and its neighbours', lands on each, crawls about its middle and takes
//off for the next. It finds a head where MeadowFlowersVS draws it (FlowerStemLength, FlowerBend, FlowerFace), so it rides the
//head as the wind nods it, and sits on the paint where the flower lies down. MeadowBees.cs lays the cells; BeeFlight is where one
//bee is, and what follows it the simple model of it, a body and two wings on quads: Medium's, and on High and Ultra the one past
//InsectDetail's reach, within which InsectDetail.fxh draws the detailed one in the same flight. Nothing is tracked
//between frames: where it is and how its wings stand are functions of the scene's clock. DirectX only, as the blades (Meadow.fx
//includes it under !OPENGL).

float2 BeeOrigin;   //the bees' cell under the lens: a big flower's own, in FlowerSpacing cells

static const float BEE_FAR = 20.0;      //past this from the lens none is drawn, shrinking away over the last fifth: the flowers'
                                        //own reach (MeadowFlowers.FAR), past which a flower is only the field's paint
static const float BEE_SHARE = 0.5;     //the share of the big flowers that stand that keep one
static const float BEE_LENGTH = 0.16;   //its body, world units, before its own roll (0.85 to 1.15)
static const float BEE_GIRTH = 0.62;    //its body's width, a share of its length
static const float BEE_STAY = 2.2;      //seconds on a flower, before its own roll (1 to 1.8): hovering in, crawling, hovering out
static const float BEE_FLIGHT = 0.8;    //seconds from one flower to the next
static const float BEE_HOVER = 0.3;     //seconds of a stay it hovers over the head, coming in and going out
static const float BEE_OVER = 0.18;     //how far over the head it hovers, world units
static const float BEE_CRAWL = 0.3;     //how far from the head's middle it crawls, a share of the head's reach
static const float BEE_WING = 0.55;     //a wing's reach, a share of its length
static const float BEE_PITCH = 0.25;    //its body's tilt nose-up as it flies, radians
static const float BEE_ARC = 0.2;       //how high it arcs between two flowers, a share of the way
static const float BEE_WEAVE = 0.1;     //how far it weaves to either side on the way, a share of it

struct BeeVertexInput
{
    float4 Part : POSITION0;  //x 0 the body, -1 or 1 a wing's side; y, z the quad's corner: on the body across it (-1, 1) both
                              //ways, on a wing along the body (-1, 1) and out from its root (0, 1)
    float2 Cell : TEXCOORD1;  //the instance: its cell, in cells from BeeOrigin
};

struct BeeVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float4 Local : TEXCOORD1;                      //xy the quad's corner; z 1 on a wing; w how far its wings beat (0 folded)
    nointerpolation float3 Centre : TEXCOORD2;     //the body's middle
    nointerpolation float3 Axis : TEXCOORD3;       //the body's axis, towards the head
    nointerpolation float3 Along : TEXCOORD4;      //the body's quad: its axis as the lens sees it, and across it
    nointerpolation float3 Across : TEXCOORD5;
    nointerpolation float4 Size : TEXCOORD6;       //x its half length, y its radius, z the quad's half reach along, w its depth
    nointerpolation float2 Light : TEXCOORD7;      //x the clouds' sun where it is; y how much of it the detailed model draws
};

//The bee a cell keeps, before its flight is worked out
struct BeeKept
{
    float drawn;       //1 where the cell keeps one that could be seen, 0 and nothing else where not
    float near;        //how much of it the detailed model draws (InsectNear)
    float2 home;       //its cell, and its own flower's
    HASH seed;
    float size;        //how much of its full size it is drawn at, its own roll in it
};

//Where one bee is this frame, whichever model draws it
struct BeePose
{
    float3 centre;     //its body's middle, its axis towards the head and its own up
    float3 axis;
    float3 up;
    float halfLength;
    float radius;      //of its girth: its middle stands so far over the flower
    float lift;        //1 in the air, 0 landed
};

//How far over its head a hover holds it, 0 to 1: up as it comes in (the stay's first BEE_HOVER seconds) and as it leaves (its
//last), down between
float BeeLift(float into, float stay)
{
    return max(1.0 - smoothstep(0.0, BEE_HOVER, into), smoothstep(stay - BEE_HOVER, stay, into));
}

//The shorter way round from one heading to another, a share `amount` of it
float BeeTurn(float from, float to, float amount)
{
    float by = to - from;
    by -= 6.2831853 * round(by / 6.2831853);
    return from + by * amount;
}

//The heading of a way from one root to another. ⚠ A call may be the flower it is on again, and that way is nothing but the
//rounding of two roots worked out apart: its angle is any, and another in each program that flies the same bee, which would part
//the wings from the body. Such a call has a heading of its own
float BeeCourse(float2 way)
{
    return dot(way, way) > 1e-4 ? atan2(way.y, way.x) : 0.0;
}

//Whether a bee may be at a flower rooted here: anywhere, or at the group's own flowers while a close shot gathers one
bool BeeRoams(float2 root)
{
    return InsectGather.z <= 0.0 || distance(root, InsectGather.xy) < InsectGather.z;
}

//The flower it visits on its `visit`th call: the first of three cells round its own (a step either way) that carries a flower
//that stands, or its own. Its root, its reach, the ground under it and the call's own roll (its crawl there). One of the
//group a close shot gathers (InsectGather, Butterflies.fxh) visits the group's flowers alone, so it stays in the frame
MeadowFlower BeeVisit(float2 home, HASH seed, float visit, out float2 root, out float reach, out float ground, out HASH call)
{
    //Salted past the bee's own rolls on its seed (seed2 is 2u), so no call reads its stay or its clock: the call before the
    //first (visit -1) is salt 7
    call = HashSalt(seed, HASH_SALT(visit + 8.0));
    float2 chosen = home;
    //⚠ A loop, and the flower it settles on read once more after it: unrolled, with a return in each turn, this program was over
    //a megabyte and took the shader compiler seven minutes, and it is compiled for each part of each model of a bee
    [loop]
    for (uint k = 0u; k < 3u; k++)
    {
        //Five bits a step, so a step either way and none are a third each to a thirty-second (four bits leaned 6:5:5)
        float2 cell = home + floor(float2(HashBits(call, 10u * k, 5u), HashBits(call, 10u * k + 5u, 5u)) * 3.0) - 1.0;
        MeadowFlower flower = MeadowFlowerIn(cell);
        float2 at = (cell + flower.centre) * FlowerSpacing;
        float unread;
        bool stands = MeadowFlowerStands(at, flower.size * FlowerSpacing, unread);
        [branch]
        if (flower.present > 0.5 && stands && BeeRoams(at))
        {
            chosen = cell;
            break;
        }
    }
    MeadowFlower flower = MeadowFlowerIn(chosen);
    root = (chosen + flower.centre) * FlowerSpacing;
    reach = flower.size * FlowerSpacing;
    MeadowFlowerStands(root, reach, ground);
    return flower;
}

//Where a flower's head is drawn this frame, its middle and the way it faces, and how much of it stands: MeadowFlowersVS's own
//stem, bend and face, standing whole near the lens and lying on its paint past FlowerStand.z (and everywhere while the
//flowers are not drawn standing, FlowerStand.x 0, when the field paints them all), facing off the ground's slope as the
//paint lies on it (FlowerGroundSlope), so a bee crawling round a lying head stays on the paint
float3 BeeHead(MeadowFlower flower, float2 root, float reach, float ground, out float3 face, out float stand)
{
    float range = distance(CameraPosition, float3(root.x, ground, root.y));
    stand = FlowerStand.x * (1.0 - smoothstep(FlowerStand.y, FlowerStand.z, range));
    float stem = FlowerStemLength(flower, root, reach);
    float3 lean, sunward;
    float3 bend = FlowerBend(flower, root, stem, range, lean, sunward);
    float3 top = float3(root.x, ground - BLADE_SINK + (stem + BLADE_SINK) * stand, root.y) + bend * stand;
    float3 lying = float3(root.x, ground + FLOWER_LIFT, root.y);
    float2 slope = FlowerGroundSlope(root);
    face = normalize(lerp(normalize(float3(-slope.x, 1.0, -slope.y)), FlowerFace(bend, stem, sunward, lean), stand));
    return lerp(lying, top, stand);
}

//Where it is on a flower `into` seconds into a stay, crawling round the head's middle on its own circle, and the way it faces
//there (`tangent`, its crawl) and the head's face
float3 BeeOnFlower(MeadowFlower flower, float2 root, float reach, float ground, HASH call, float into, float radius,
    out float3 tangent, out float3 face)
{
    float stand;
    float3 head = BeeHead(flower, root, reach, ground, face, stand);
    float3 bz = normalize(cross(float3(1.0, 0.0, 0.0), face));
    float3 bx = cross(face, bz);
    HASH crawl = HashSalt(call, 5u);
    float rate = (0.4 + 0.5 * HashBits(crawl, 8u, 4u)) * (HashBits(crawl, 12u, 1u) > 0.25 ? 1.0 : -1.0);
    float turn = 6.2831853 * HashBits(crawl, 0u, 8u) + rate * into;
    float3 outward = bx * cos(turn) + bz * sin(turn);
    tangent = (bz * cos(turn) - bx * sin(turn)) * sign(rate);
    float unused;
    float rise = FlowerProfile(flower.species, reach, BEE_CRAWL, unused) * stand;
    return head + outward * (BEE_CRAWL * reach) + face * (rise + radius);
}

//The bee of a cell, `offset` cells from BeeOrigin, if it keeps one. ⚠ Apart from its flight: one function that did both and
//returned early took the shader compiler over ten minutes, where the vertex program returning between the two takes it seconds
BeeKept BeeIn(float2 offset)
{
    BeeKept output = (BeeKept)0;

    //Whether this cell's flower keeps one: the roll first, so most cells are done before a flower is read
    float2 home = BeeOrigin + offset;
    HASH seed = HashSalt(HashCell(home), 1341u);
    bool gathered = InsectGather.z > 0.0;   //every flower of the group a close shot gathers keeps one, and no other flower
    [branch]
    if (!gathered && HashBits(seed, 0u, 10u) > BEE_SHARE) return output;
    MeadowFlower own = MeadowFlowerIn(home);
    [branch]
    if (own.present < 0.5) return output;
    float2 ownRoot = (home + own.centre) * FlowerSpacing;
    [branch]
    if (!BeeRoams(ownRoot)) return output;
    float ownGround;
    [branch]
    if (!MeadowFlowerStands(ownRoot, own.size * FlowerSpacing, ownGround)) return output;

    //How much of it is drawn: whole to four fifths of BEE_FAR from its own flower, then shrinking away
    float range = distance(CameraPosition, float3(ownRoot.x, ownGround, ownRoot.y));
    float size = (1.0 - smoothstep(0.8 * BEE_FAR, BEE_FAR, range)) * (0.85 + 0.3 * HashBits(seed, 10u, 6u));
    [branch]
    if (size <= 0.0) return output;

    //Off the lens' frustum: every flower it visits stands in its own cell or one beside it, its root within two cells'
    //diagonal of its own flower's, and every way between two of them is within that too; off the way its arc and its weave
    //(BEE_ARC and BEE_WEAVE of a way three cells' diagonal at the longest), and over it the tallest stem (1.41) and the hover
    float extent = (2.83 + (BEE_ARC + BEE_WEAVE) * 4.25) * FlowerSpacing + 2.0;
    float4 rough = mul(mul(float4(ownRoot.x, ownGround + 0.5, ownRoot.y, 1.0), View), Projection);
    [branch]
    if (rough.w < -extent || abs(rough.x) > rough.w + (Projection[0][0] + 1.0) * extent
        || abs(rough.y) > rough.w + (Projection[1][1] + 1.0) * extent)
        return output;

    output.drawn = 1.0;
    output.near = InsectNear(range, InsectDetail.xy);
    output.home = home;
    output.seed = seed;
    output.size = size;
    return output;
}

//Where the bee a cell keeps is, and how it stands
BeePose BeeFlight(BeeKept bee)
{
    BeePose output = (BeePose)0;
    float2 home = bee.home;
    HASH seed = bee.seed;
    bool gathered = InsectGather.z > 0.0;
    float halfLength = 0.5 * BEE_LENGTH * bee.size;
    float radius = halfLength * BEE_GIRTH;

    //ITS ROUND: a stay on one flower (BEE_STAY, its own roll), then a flight to the next (BEE_FLIGHT)
    HASH seed2 = HashSalt(seed, 2u);
    float stay = BEE_STAY * (1.0 + 0.8 * HashBits(seed2, 0u, 6u));
    float period = stay + BEE_FLIGHT;
    float clock = (gathered ? InsectGather.w : MeadowTime) + period * HashBits(seed2, 6u, 8u);
    float visit = floor(clock / period);
    float into = clock - visit * period;

    float2 rootA, rootB;
    float reachA, reachB, groundA, groundB;
    HASH callA, callB;
    MeadowFlower flowerA = BeeVisit(home, seed, visit, rootA, reachA, groundA, callA);
    //And the flower it came from through a stay's first half, or goes to from there on, in the air too. Both are read once, before
    //the two halves of its round part, and so is where it sits: a second call of either is the program's length again
    bool leaving = into > 0.5 * stay;
    MeadowFlower flowerB = BeeVisit(home, seed, leaving ? visit + 1.0 : visit - 1.0, rootB, reachB, groundB, callB);
    float3 tangent, face;
    float3 landed = BeeOnFlower(flowerA, rootA, reachA, groundA, callA, min(into, stay), radius, tangent, face);

    float3 centre, axis, up;
    float lift;
    [branch]
    if (into < stay)
    {
        //ON A FLOWER: hovering in, crawling round its middle, hovering out. Its nose turns from the way it flew in to its crawl,
        //and from its crawl to the way it flies out, as it hovers
        float2 way = leaving ? rootB - rootA : rootA - rootB;
        float flown = BeeCourse(way);

        lift = BeeLift(into, stay);
        centre = landed + face * (BEE_OVER * lift);

        float crawl = atan2(tangent.z, tangent.x);
        float turned = leaving ? smoothstep(stay - BEE_HOVER, stay, into) : 1.0 - smoothstep(0.0, BEE_HOVER, into);
        float yaw = BeeTurn(crawl, flown, turned);
        float3 heading = float3(cos(yaw), 0.0, sin(yaw));
        float3 airborne = heading * cos(BEE_PITCH) + float3(0.0, sin(BEE_PITCH), 0.0);
        axis = normalize(lerp(tangent, airborne, lift));
        up = normalize(lerp(face, float3(0.0, 1.0, 0.0), lift));
    }
    else
    {
        //IN FLIGHT: from over one flower to over the next, in an arc and weaving, its nose the way it goes
        float3 unread, faceB;
        float3 to = BeeOnFlower(flowerB, rootB, reachB, groundB, callB, 0.0, radius, unread, faceB);
        float3 from = landed + face * BEE_OVER;
        to += faceB * BEE_OVER;
        float s = (into - stay) / BEE_FLIGHT;
        float2 way = rootB - rootA;
        float span = length(to - from);
        float3 aside = normalize(float3(-way.y, 0.0, way.x + 1e-6));
        centre = lerp(from, to, smoothstep(0.0, 1.0, s)) + float3(0.0, BEE_ARC * span * sin(3.14159265 * s), 0.0)
            + aside * (BEE_WEAVE * span * sin(6.2831853 * s));
        float yaw = BeeCourse(way);
        float3 heading = float3(cos(yaw), 0.0, sin(yaw));
        axis = heading * cos(BEE_PITCH) + float3(0.0, sin(BEE_PITCH), 0.0);
        up = float3(0.0, 1.0, 0.0);
        lift = 1.0;
    }

    //A hover is never still
    centre.y += 0.012 * lift * sin(MeadowTime * 9.0 + 6.2831853 * HashBits(seed2, 14u, 6u));

    output.centre = centre;
    output.axis = axis;
    output.up = up;
    output.halfLength = halfLength;
    output.radius = radius;
    output.lift = lift;
    return output;
}

BeeVertexOutput MeadowBeesVS(BeeVertexInput input)
{
    BeeVertexOutput output = (BeeVertexOutput)0;
    output.Position = BLADE_NONE;
    BeeKept kept = BeeIn(input.Cell);
    [branch]
    if (kept.drawn < 0.5 || kept.near >= 1.0) return output;
    BeePose bee = BeeFlight(kept);

    float3 centre = bee.centre, axis = bee.axis;
    float halfLength = bee.halfLength, radius = bee.radius, lift = bee.lift;
    float3 side = normalize(cross(bee.up, axis));
    float3 back = cross(axis, side);   //the body's own up

    float3 worldPosition;
    float which = input.Part.x;
    float2 corner = input.Part.yz;
    [branch]
    if (which == 0.0)
    {
        //THE BODY: a quad turned to the lens over the outline of an ellipsoid, BEE_LENGTH long and BEE_GIRTH of it wide, a
        //little past it for the fur (MeadowBeesPS draws the ellipsoid)
        float3 view = normalize(centre - CameraPosition);
        float3 seen = axis - view * dot(axis, view);
        float sine = length(seen);
        float3 along = sine > 1e-3 ? seen / sine : normalize(cross(view, float3(0.0, 1.0, 0.0) + 1e-3));
        float3 across = normalize(cross(view, along));
        float cosine = dot(axis, view);
        float reachAlong = sqrt(halfLength * halfLength * sine * sine + radius * radius * cosine * cosine);
        float depth = sqrt(halfLength * halfLength * cosine * cosine + radius * radius * sine * sine);
        worldPosition = centre + (along * (corner.x * reachAlong) + across * (corner.y * radius)) * 1.15;
        output.Local = float4(corner * 1.15, 0.0, 0.0);
        output.Along = along;
        output.Across = across;
        output.Size = float4(halfLength, radius, reachAlong, depth);
    }
    else
    {
        //A WING from its root on the back over the thorax: beating, a blur fanned out to its side in the stroke's plane;
        //landed, folded back along the body
        float beat = saturate(lift * 4.0);
        float wing = BEE_WING * 2.0 * halfLength;
        float3 rootW = centre + axis * (0.25 * halfLength) + back * (0.8 * radius);
        float3 folded = normalize(-axis * 0.96 + side * (which * 0.28));
        float3 foldedAcross = normalize(cross(back, folded));
        float3 fanned = rootW + axis * (corner.x * 0.95 * wing) + side * (which * corner.y * wing);
        float3 lying = rootW + folded * (corner.y * wing) + foldedAcross * (corner.x * 0.22 * wing) + back * 0.004;
        worldPosition = lerp(lying, fanned, beat);
        output.Local = float4(corner, 1.0, beat);
    }

    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Centre = centre;
    output.Axis = axis;
    output.Light = float2(CloudSunlight(centre, SunDirection), kept.near);
    return output;
}

//Its fur's colour along it (`along` -1 the tail, 1 the head): a buff-tailed bumblebee's black with a yellow collar on the
//thorax, a yellow band at the abdomen's front and a white tail
float3 BeeColor(float along)
{
    float3 black = float3(0.035, 0.03, 0.028);
    float3 yellow = float3(0.95, 0.66, 0.08);
    float3 white = float3(0.92, 0.88, 0.80);
    float collar = smoothstep(0.38, 0.44, along) * (1.0 - smoothstep(0.70, 0.76, along));
    float band = smoothstep(-0.42, -0.36, along) * (1.0 - smoothstep(-0.16, -0.10, along));
    float tail = 1.0 - smoothstep(-0.72, -0.64, along);
    float3 color = lerp(black, yellow, max(collar, band));
    return lerp(color, white, tail);
}

float4 MeadowBeesPS(BeeVertexOutput input) : COLOR
{
    clip(InsectDither(input.Position.xy) - input.Light.y);   //the detailed model's share of it is left to that
    float3 worldPosition = input.WorldPosition;
    float3 normal;
    float3 albedo;
    float fur = 0.0;
    float rim = 0.0;
    [branch]
    if (input.Local.z < 0.5)
    {
        //THE BODY: the ellipsoid seen from the lens, its outline ragged with fur
        float2 at = input.Local.xy;
        float r2 = dot(at, at);
        float ragged = 1.0 + 0.07 * sin(atan2(at.y, at.x) * 11.0 + 3.0 * at.x);
        clip(ragged * ragged - r2);
        float w = sqrt(saturate(1.0 - r2));
        float3 view = cross(input.Along, input.Across);
        float3 surface = input.Centre + input.Along * (at.x * input.Size.z) + input.Across * (at.y * input.Size.y)
            - view * (w * input.Size.w);
        normal = normalize(input.Along * (at.x / max(input.Size.z, 1e-4)) + input.Across * (at.y / max(input.Size.y, 1e-4))
            - view * (w / max(input.Size.w, 1e-4)));
        float along = dot(surface - input.Centre, input.Axis) / max(input.Size.x, 1e-4);
        albedo = BeeColor(along);
        worldPosition = surface;
        fur = 1.0;
        float edge = 1.0 - w;
        rim = edge * edge * edge * saturate(dot(view, SunDirection) * 0.6 + 0.4);
    }
    else
    {
        //A WING, as much of it drawn as it is there: a beating wing is a faint blur, densest where the stroke turns at either
        //end of its fan; a folded one a pale film. The rest is dithered away, so the frame's samples average it
        float2 at = input.Local.xy;
        float beat = input.Local.w;
        float2 fan = float2(at.x * 0.95, at.y);
        float sweep = abs(atan2(fan.x, max(fan.y, 1e-4)));
        float inFan = step(length(fan), 1.0) * step(sweep, 1.2);
        float blur = 0.16 + 0.3 * pow(saturate(sweep / 1.2), 4.0);
        float2 leaf = float2(at.x, 2.0 * at.y - 1.0);
        float inLeaf = step(dot(leaf, leaf), 1.0);
        float cover = lerp(0.45 * inLeaf, blur * inFan, step(0.5, beat));
        clip(cover - InsectDither(input.Position.xy) - 1e-4);
        albedo = float3(0.72, 0.74, 0.78);
        normal = float3(0.0, 1.0, 0.0);
    }

    //The shade the planting lays (the field's ShadeMap), at the ground under it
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

    //Fur takes the light round its edge (a wrapped diffuse) and glows at its outline in a backlight
    float facing = dot(normal, SunDirection);
    float lit = lerp(saturate(facing) + 0.3 * saturate(-facing), saturate((facing + 0.45) / 1.45), fur);
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));
    float3 color = albedo * (skyAmbient * AmbientStrength * planted.x + SunColor * lit * sunlight)
        + rim * 0.5 * lerp(albedo, float3(1.0, 0.95, 0.85), 0.5) * SunColor * sunlight;

    float haze = saturate(distance(CameraPosition, worldPosition) / HorizonHazeDistance);
    color = lerp(color, HorizonColor, haze * haze);
    return float4(FarFadeToSky(color, worldPosition), 1.0);
}

technique MeadowBees
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowBeesVS();
        PixelShader = compile PS_SHADERMODEL MeadowBeesPS();
    }
};
