//THE FLOWERS STANDING UP (#1340): near the lens on Medium, High and Ultra each of the field's big flowers stands on a stem over the
//rosette the field paints for it, the same flower (MeadowFlowerIn, MeadowFlowerEdge, MeadowFlowerColor), so a low lens sees
//the meadow's colour above the blades and not buried under them. MeadowFlowers.cs lays the cells and says how it hands over;
//this is what one flower is. DirectX only, as the blades (Meadow.fx includes it under !OPENGL).
//
//THE HAND-OVER: within FlowerStand.y of the lens a flower stands whole; by FlowerStand.z its stem has sunk and its head lies
//on the ground over its paint, flat, untilted and uncupped, its outline the paint's to the vertex; from there to FlowerStand.w
//it dithers away and the paint, which the field draws only from FlowerStand.z out, shows through. So the field never paints
//a flower under one standing over it, and the switch to paint is made where the two are one.

float2 FlowerOrigin;   //the flowers' cell under the lens, in FlowerSpacing cells

static const float FLOWER_STEM = 0.6;          //world units, before the species, the roll and the patches of taller grass
static const float FLOWER_STEM_WIDTH = 0.022;  //at the root, tapering to two thirds under the head
static const float FLOWER_LIFT = 0.02;         //how far over its paint a head lies down, so the paint never shows through it
static const float CLOVER_INTO = 0.3;          //how far a clover's stem runs on up into its head, a share of its reach
static const float FLOWER_SEGMENTS = 16.0;     //the head's fan (MeadowFlowers): its rim circumscribes the petals' reach,
                                               //1/cos(pi/16) of it
static const float3 FLOWER_STEM_COLOR = float3(0.20, 0.36, 0.08);
static const float FLOWER_VEINS = 9.0;           //a standing petal's veins, between one crease and the next (whole, so the
                                                 //pattern meets itself across atan2's seam)

struct FlowerVertexInput
{
    float4 Part : POSITION0;  //x 0 the stem, 1 the head; on the stem y how far up it and z which edge (-1, 1); on the head
                              //y the rim's angle as a share of a turn and z how far out (0 the eye, MeadowFlowers.MID_RING, 1
                              //the rim)
    float2 Cell : TEXCOORD1;  //the instance: its cell, in cells from FlowerOrigin
};

struct FlowerVertexOutput
{
    float4 Position : SV_POSITION;
    float3 WorldPosition : TEXCOORD0;
    float4 Local : TEXCOORD1;   //xy where on the head from its middle, a share of the cell (the paint's delta); z 1 on the head,
                                //0 on the stem; w how far up the stem
    float3 Normal : TEXCOORD2;  //the head's face (its upper side), or the stem's
    float4 Light : TEXCOORD3;   //x the clouds' sun at the root, y how much of it is kept (its dither), z how much of it stands,
                                //w unused
    float2 Root : TEXCOORD4;    //its root, where the shade map is read
    nointerpolation float2 Cell : TEXCOORD5;
};

//The species' shape in 3D: how its head cups (the rim's rise over its radius; a clover's head a dome) and how tall it stands.
//0 daisy: a flat face. 1 buttercup: a deep glossy cup. 2 poppy: an open bowl on a long stem. 3 cornflower: a shallow ragged
//cup. 4 clover: a round head low in the grass.
float FlowerCup(float species)
{
    return species < 0.5 ? 0.12 : (species < 1.5 ? 0.6 : (species < 2.5 ? 0.45 : (species < 3.5 ? 0.22 : 0.0)));
}

float FlowerStemShare(float species)
{
    return species < 0.5 ? 1.0 : (species < 1.5 ? 1.0 : (species < 2.5 ? 1.2 : (species < 3.5 ? 1.1 : 0.45)));
}

//The head's height over its middle at a share `rho` of its radius, world units, before the stand flattens it; and its slope
float FlowerProfile(float species, float reach, float rho, out float slope)
{
    [flatten]
    if (species > 3.5)
    {
        //The clover's dome: a quarter ellipse, 0.6 of its radius high
        slope = -0.6 * rho / max(sqrt(max(1.0 - rho * rho, 1e-4)), 0.25);
        return 0.6 * reach * sqrt(max(1.0 - rho * rho, 0.0));
    }
    float cup = FlowerCup(species);
    slope = cup * 1.5 * sqrt(rho);
    return cup * reach * rho * sqrt(rho);
}

//ITS STEM, in world units: the species' height, its own roll and the blades' patches of taller grass, and never shorter than
//its head is wide, so a big head clears the grass it stands in
float FlowerStemLength(MeadowFlower flower, float2 root, float reach)
{
    HASH seed3 = HashSalt(flower.seed, 3u);
    float tall = 0.5 + saturate(GradientNoise2(root * 0.22 + 3.3) * 0.6 + 0.5);
    return max(FLOWER_STEM * FlowerStemShare(flower.species) * (0.85 + 0.45 * HashBits(seed3, 0u, 8u)) * tall,
        1.2 * reach * step(flower.species, 3.5));
}

//HOW FAR ITS TOP IS LAID OVER, standing whole: the wind lays it over as it lays the grass (WindGust), and it nods on its own;
//and its own lean and the sun's way, both level, which turn its head (FlowerFace)
float3 FlowerBend(MeadowFlower flower, float2 root, float stem, float range, out float3 lean, out float3 sunward)
{
    HASH seed3 = HashSalt(flower.seed, 3u);
    float gust = WindGust(root, WindDirection, MeadowTime, WindRippleFrequency,
        WindRippleSpeed / max(WindRippleFrequency, 1e-4), BladePixel * range);
    float nod = sin(MeadowTime * (1.1 + 0.7 * HashBits(seed3, 8u, 6u)) + 6.2831853 * HashBits(seed3, 14u, 6u));
    float yaw = HashBits(seed3, 20u, 6u) * 6.2831853;
    lean = float3(cos(yaw), 0.0, sin(yaw));
    float3 downwind = float3(WindDirection.x, 0.0, WindDirection.y);
    sunward = float3(SunDirection.x, 0.0, SunDirection.z);
    sunward /= max(length(sunward), 1e-4);
    float3 bend = stem * (lean * (0.12 * HashBits(seed3, 26u, 6u)) + downwind * (0.06 + 0.1 * (gust * 0.5 + 0.5) + 0.025 * nod));
    return bend;
}

//The way its head faces standing whole: up its bent stem, a little to the sun and to its own lean
float3 FlowerFace(float3 bend, float stem, float3 sunward, float3 lean)
{
    return normalize(float3(0.0, 1.0, 0.0) + 2.0 * bend / max(stem, 1e-3) + 0.35 * sunward + 0.2 * lean);
}

//The ground's slope under a flower's root, the drawn grid's (CoarseGridHeight): what a head lying down lies on, as its paint
//does, and what a bee on it crawls on (BeeHead)
float2 FlowerGroundSlope(float2 root)
{
    float e = 0.3;
    return float2(CoarseGridHeight(root + float2(e, 0.0)) - CoarseGridHeight(root - float2(e, 0.0)),
        CoarseGridHeight(root + float2(0.0, e)) - CoarseGridHeight(root - float2(0.0, e))) / (2.0 * e);
}

FlowerVertexOutput MeadowFlowersVS(FlowerVertexInput input)
{
    FlowerVertexOutput output = (FlowerVertexOutput)0;
    output.Position = BLADE_NONE;

    float2 cell = FlowerOrigin + input.Cell;
    output.Cell = cell;
    MeadowFlower flower = MeadowFlowerIn(cell);
    [branch]
    if (flower.present < 0.5) return output;

    float2 root = (cell + flower.centre) * FlowerSpacing;
    float reach = flower.size * FlowerSpacing;

    //Not where the field's paint fades or is none (MeadowFlowerStands, the field's own test of whose paint it takes away)
    float ground;
    [branch]
    if (!MeadowFlowerStands(root, reach, ground)) return output;

    //How far it is, how much of it stands and how much of it is kept (FlowerStand: see the top)
    float range = distance(CameraPosition, float3(root.x, ground, root.y));
    float kept = 1.0 - saturate((range - FlowerStand.z) / max(FlowerStand.w - FlowerStand.z, 1e-3));
    [branch]
    if (kept <= 0.0) return output;
    float stand = 1.0 - smoothstep(FlowerStand.y, FlowerStand.z, range);

    //ITS STEM (FlowerStemLength)
    float stem = FlowerStemLength(flower, root, reach);

    //Off the lens' frustum, as the blades: the point half up its stem further past a side than the flower reaches from it, or
    //behind the lens. From there the head's middle is at most 0.59 of the stem away (half of it up, and its bend, at most 0.31
    //of it), and its rim the fan's 1.02 of its reach out and its dome 0.6 of it up: within the stem and 1.7 reaches
    float extent = stem + 1.7 * reach;
    float4 rough = mul(mul(float4(root.x, ground + 0.5 * stem, root.y, 1.0), View), Projection);
    [branch]
    if (rough.w < -extent || abs(rough.x) > rough.w + (Projection[0][0] + 1.0) * extent
        || abs(rough.y) > rough.w + (Projection[1][1] + 1.0) * extent)
        return output;

    //The wind lays it over, it nods, it leans its own way and turns its head to the sun (FlowerBend)
    float3 lean, sunward;
    float3 bend = FlowerBend(flower, root, stem, range, lean, sunward);

    float3 base = float3(root.x, ground - BLADE_SINK, root.y);
    float height = (stem + BLADE_SINK) * stand;
    float3 top = base + float3(0.0, height, 0.0) + bend * stand;

    //The ground's slope under it, which a head lying down lies on as its paint does
    float2 slope = FlowerGroundSlope(root);

    float3 worldPosition;
    float3 normal;
    float headPart = input.Part.x;
    [branch]
    if (headPart > 0.5)
    {
        //THE HEAD: a fan over the paint's outline, its points the paint's own offsets from the flower's middle. Standing, the
        //fan is cupped by the species' profile and turned to face up the bent stem, the sun and its own lean; lying, it is
        //flat on the ground's slope, so its outline seen from above is the paint's
        float turn = input.Part.y * 6.2831853;
        float rho = input.Part.z;
        float2 offset = float2(cos(turn), sin(turn)) * rho * reach * (1.0 / cos(3.14159265 / FLOWER_SEGMENTS));
        float profileSlope;
        float rise = FlowerProfile(flower.species, reach, rho, profileSlope);

        float3 up = FlowerFace(bend, stem, sunward, lean);
        float3 bz = normalize(cross(float3(1.0, 0.0, 0.0), up));
        float3 bx = cross(up, bz);
        float3 standing = top + bx * offset.x + up * rise + bz * offset.y;
        float3 lying = float3(root.x + offset.x, ground + dot(slope, offset) + FLOWER_LIFT, root.y + offset.y);
        worldPosition = lerp(lying, standing, stand);

        float2 outward = rho > 0.0 ? float2(cos(turn), sin(turn)) : float2(0.0, 0.0);
        float3 standingNormal = normalize(up - profileSlope * (bx * outward.x + bz * outward.y));
        float3 lyingNormal = normalize(float3(-slope.x, 1.0, -slope.y));
        normal = normalize(lerp(lyingNormal, standingNormal, stand));
        output.Local = float4(offset / FlowerSpacing, 1.0, 1.0);
    }
    else
    {
        //THE STEM: a strip from the root to the head's middle, bending as the blades do, never thinner than a pixel
        float t = input.Part.y;
        float3 across = float3(-lean.z, 0.0, lean.x);
        float width = max(FLOWER_STEM_WIDTH * (1.0 - 0.33 * t) * stand, BladePixel * range);
        //A clover's runs on up into its head (CLOVER_INTO): its outline, cut at 0.8 of the fan (MeadowFlowerEdge), leaves its
        //dome's rim 0.24 of its reach over the head's middle, and the stem ended under it in the air
        float run = height + CLOVER_INTO * reach * stand * step(3.5, flower.species);
        worldPosition = base + float3(0.0, run * t, 0.0) + bend * stand * (t * t) + across * (0.5 * width * input.Part.z);
        normal = lean;
        output.Local = float4(0.0, 0.0, 0.0, t);
    }

    output.Position = mul(mul(float4(worldPosition, 1.0), View), Projection);
    output.WorldPosition = worldPosition;
    output.Normal = normal;
    output.Root = root;
    output.Light = float4(CloudSunlight(base, SunDirection), kept, stand, 0.0);
    return output;
}

float4 MeadowFlowersPS(FlowerVertexOutput input) : COLOR
{
    //Dithered away past the point where it lies on its paint: the paint under it shows through the pixels it gives up
    float2 pixel = input.Position.xy;
    clip(input.Light.y - frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 1e-4);

    float3 worldPosition = input.WorldPosition;
    float3 toCamera = normalize(CameraPosition - worldPosition);
    MeadowFlower flower = MeadowFlowerIn(input.Cell);

    float3 albedo;
    float translucent;
    [branch]
    if (input.Local.z > 0.5)
    {
        //The paint's own rosette, its outline cut out of the fan
        float2 delta = input.Local.xy;
        float radius = length(delta);
        float lobes;
        float petalEdge = MeadowFlowerEdge(flower, delta, lobes);
        clip(petalEdge - radius);
        float centreEdge = flower.size * flower.eyeShare;
        float petalProfile = saturate(1.0 - radius / max(petalEdge, 1e-4));
        float eyeDome = 1.0 - smoothstep(0.0, centreEdge * 1.4, radius);
        albedo = MeadowFlowerColor(flower, flower.centre + delta, petalProfile, eyeDome, step(radius, centreEdge));

        //Close up, the detail the paint has no pixels for at its distance: each petal darker at its foot, the creases between
        //petals and fine veins along them, the veins faded out before a pixel holds one of them (FLOWER_VEINS a petal, across
        //an arc the pixel's width at that radius). Only while it stands, so it lies down on its paint as the paint is
        float along = radius / max(petalEdge, 1e-4);
        float veinTurn = (atan2(delta.y, delta.x) + flower.rotation) * flower.petalCount * FLOWER_VEINS;
        float arcPixel = BladePixel * distance(CameraPosition, worldPosition) / max(radius * FlowerSpacing, 1e-3);
        float veins = (0.5 + 0.5 * cos(veinTurn)) * saturate(1.5 - arcPixel * flower.petalCount * FLOWER_VEINS)
            * step(0.001, flower.petalShape);
        float3 near = albedo * lerp(0.78, 1.06, smoothstep(0.0, 0.7, along)) * (0.8 + 0.2 * sqrt(lobes))
            * (1.0 - 0.12 * veins * saturate(2.0 * along - 0.3));
        albedo = lerp(albedo, near, input.Light.z * step(centreEdge, radius));
        translucent = 0.55;
    }
    else
    {
        albedo = FLOWER_STEM_COLOR * lerp(0.7, 1.0, input.Local.w);
        translucent = 0.3;
    }

    //The shade the planting lays (the field's ShadeMap), at the root
    float2 planted = float2(1.0, 1.0);
    [branch]
    if (ShadeFrame.z > 0.0)
    {
        float2 shadeUv = (input.Root - ShadeFrame.xy) * ShadeFrame.z;
        float2 inside = step(abs(shadeUv - 0.5), 0.5);
        planted = lerp(planted, tex2Dlod(ShadeLinear, float4(shadeUv, 0.0, 0.0)).xy, inside.x * inside.y);
    }

    float sunlight = input.Light.x * planted.y * lerp(1.0, planted.x, SHADE_POOL_SUN);
    [branch]
    if (ShadowStrength > 0.0)
        sunlight *= SunShadow(worldPosition, float3(0.0, 1.0, 0.0), SunDirection);

    //Two faces: the one the lens sees takes the sun on its front, and a petal is thin, so a share of the sun behind it comes
    //through
    float3 normal = normalize(input.Normal);
    normal = dot(normal, toCamera) < 0.0 ? -normal : normal;
    float facing = dot(normal, SunDirection);
    float lit = saturate(facing) + translucent * saturate(-facing);
    float3 skyAmbient = lerp(HorizonColor, ZenithColor, saturate(normal.y * 0.5 + 0.5));
    float3 color = albedo * (skyAmbient * AmbientStrength * planted.x + SunColor * lit * sunlight);

    float haze = saturate(distance(CameraPosition, worldPosition) / HorizonHazeDistance);
    color = lerp(color, HorizonColor, haze * haze);
    return float4(FarFadeToSky(color, worldPosition), 1.0);
}

technique MeadowFlowers
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MeadowFlowersVS();
        PixelShader = compile PS_SHADERMODEL MeadowFlowersPS();
    }
};
