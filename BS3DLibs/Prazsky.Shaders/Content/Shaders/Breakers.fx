//The water the swell throws up where it strikes the island (#1267): for every strike (BreakerStrikes, worked out on the CPU
//from the same twenty waves Sea.fx draws) one burst of quads, animated here from its age alone. The references draw one
//thing from every side: a wall of white water standing on the waterline, dense and crisp where it was thrown from, torn into
//fingers and drops along its top, with a paler mist blown off it downwind. So a burst is three kinds of quad:
//
//  MIST   few, large, faint, carried off by the wind
//  BODY   the wall of water: puffs whose edge is eaten by noise, so a heap of them is one torn mass and not a heap of discs
//  DROPS  many, small, opaque, each stretched along the way it flies
//
//Everything flies: launched from the waterline at a share of the strike's speed and pulled back by gravity, so the mass rises
//fast, hangs and falls, as water does. Premultiplied, depth-read, no depth written.
//
//White water gathers light from the whole sky, as the whitecaps do, and this is lit as Sea.fx lights those, so a plume is the
//same water as the foam it stands in. Shader Model 5.0, and 3.0 through MojoShader for OpenGL ES.

#include "ShaderTarget.fxh"

#include "Clouds.fxh"
#include "Noise.fxh"

float4x4 View;
float4x4 Projection;

float3 CameraPosition;
float3 CameraRight;
float3 CameraUp;

//The frame's light, as Sea.fx takes it
float3 SunDirection;
float3 SunColor;
float3 ZenithColor;
float3 HorizonColor;

//White water's own colour, and the distance over which the sea fades into the skyline
float3 FoamColor;
float HorizonHazeDistance;

//The sea's mean level, the radius the water is thrown up at, and the way the wind blows (a unit vector in XZ)
float SeaLevelY;
float WallRadius;
float2 WindDirection;

//Two registers a strike: (bearing, age in seconds, speed of the fastest water, its roll 0..1), (half width along the wall,
//strength 0..1, how much of it is seen 0..1, 0)
#define MAX_STRIKES 32
float4 Strikes[2 * MAX_STRIKES];

static const float GRAVITY = 9.81;

//Sea.fx's FOAM_AMBIENT_GAIN and HAZE_DESATURATION, kept in step by hand
static const float FOAM_AMBIENT_GAIN = 1.9;
static const float HAZE_DESATURATION = 0.55;
static const float3 LUMA = float3(0.2126, 0.7152, 0.0722);

//The luminance thrown water goes up to, a little over the glare's threshold
static const float BRIGHTEST = 0.66;

//The mist is seen from the island's rim up, this far over the mean level: in front of the wall it read as smoke off it
static const float RIM_HEIGHT = 4.0;

struct BreakerVertexInput
{
    //xy = the quad's corner, -1..1; z = which strike; w = the kind: 0 mist, 1 body, 2 drop (SeaBreakers.BuildVertices)
    float4 Place : POSITION0;
    //Four rolls, 0..1
    float4 Rolls : TEXCOORD0;
};

struct BreakerVertexOutput
{
    float4 Position : SV_POSITION;
    //xy = the corner, zw = where in the burst's own noise this is, world units
    float4 Corner : TEXCOORD0;
    //rgb = the light of the sky on it, a = its opacity
    float4 Light : TEXCOORD1;
    //rgb = the sun's light on a face square to it, a = how far it has been eaten away
    float4 Sun : TEXCOORD2;
    //xyz = the way the water faces here: mostly the mass's own face, a little the quad's; w = the kind of quad
    float4 Facing : TEXCOORD3;
    //xyz = the sea's haze over it, w = how much of it
    float4 Haze : TEXCOORD4;
};

BreakerVertexOutput BreakerVS(BreakerVertexInput input)
{
    BreakerVertexOutput output;

    int at = (int)(input.Place.z + 0.5) * 2;
    float4 strike = Strikes[at];
    float4 extent = Strikes[at + 1];
    float kind = input.Place.w;
    float isMist = step(kind, 0.5);
    float isDrop = step(1.5, kind);
    float isBody = 1.0 - isMist - isDrop;

    //No two strikes throw the same quads
    float4 roll = frac(input.Rolls + strike.w * float4(7.13, 3.71, 11.57, 5.29));

    //Where along the struck wall, and how fast: the middle throws highest, and every stretch of the wall its own height, which
    //is what tears the top of the mass into fingers
    float along = roll.x + frac(roll.z * 13.7 + roll.y * 5.3) - 1.0;   //more of it in the middle, thinning out to the ends
    float finger = 0.5 + 0.5 * sin(along * 7.0 + strike.w * 40.0) * sin(along * 17.0 + strike.w * 90.0);
    float crown = lerp(0.42, 1.0, pow(1.0 - abs(along), 0.8)) * lerp(0.7, 1.0, finger);

    //A body is thrown at every speed up to the fastest, so it stands on the water the whole time it lasts; the drops are the
    //fastest of it
    float share = lerp(lerp(0.16, 1.0, pow(roll.y, 0.62)), lerp(0.55, 1.2, roll.y), isDrop);
    share = lerp(share, lerp(0.75, 1.0, roll.y), isMist);
    float speed = strike.z * crown * share;

    //The wave meets the wall at the middle first and runs out along it. The last of it and the fastest drop's share above make a
    //strike's life (BreakerStrike.Life, kept in step by hand)
    float age = strike.y - 0.22 * abs(along) - 0.12 * roll.w;
    float flight = 2.0 * strike.z / GRAVITY;

    //Spray is light: the air holds the mist up and lets the body down a little late
    float pull = GRAVITY * (isDrop + 0.92 * isBody + 0.55 * isMist);
    float risen = speed * age - 0.5 * pull * age * age;
    float rising = speed - pull * age;

    //Off the wall a little, and down the wind: the finer the water the farther
    float bearing = strike.x + along * extent.x / WallRadius;
    float2 outward = float2(cos(bearing), sin(bearing));
    float off = lerp(0.15, 1.1, roll.z) + isDrop * (roll.w * 3.2 - 1.0);
    float blown = (isDrop * 0.55 + isBody * 0.9 + isMist * 2.1) * (0.7 + 0.6 * roll.w);
    //And spread along it, a fan opening from the middle
    float2 tangent = float2(-outward.y, outward.x);
    float fan = along * (1.2 + 1.6 * extent.y) * (1.0 + 0.8 * isDrop) + (roll.w - 0.5) * (0.5 + 2.2 * isDrop);
    float2 drift = (outward * off + tangent * fan) * age + WindDirection * (blown * age * age);

    float3 centre = float3(outward.x * WallRadius + drift.x, SeaLevelY + 0.1 + risen, outward.y * WallRadius + drift.y);
    float2 going = outward * off + tangent * fan + WindDirection * (2.0 * blown * age);
    float3 velocity = float3(going.x, rising, going.y);

    float toEye = distance(centre, CameraPosition);

    //How large: a puff swells as it thins, and the faster the water the finer it is torn, which draws the mass out into points;
    //a drop is never drawn finer than the lens can hold, and pays for it in opacity
    float torn = saturate(share * crown);
    float bodySize = (0.55 + 0.5 * roll.z) * lerp(0.62, 1.35, sqrt(extent.y)) * lerp(1.15, 0.6, torn * torn) * (1.0 + 0.55 * age);
    float mistSize = (0.8 + 0.7 * roll.z) * (0.7 + 0.6 * extent.y) * (1.0 + 0.9 * age);
    float dropSize = 0.03 + 0.055 * roll.z * roll.z;
    float dropDrawn = max(dropSize, toEye * 0.0007);
    float size = isBody * bodySize + isMist * mistSize + isDrop * dropDrawn;

    //Stretched along the way it flies, as that projects onto the screen: a rope of water on its way up, round as it hangs
    float2 flying = float2(dot(velocity, CameraRight), dot(velocity, CameraUp));
    float pace = length(flying);
    float2 axis = pace > 1e-3 ? flying / pace : float2(0.0, 1.0);
    float stretch = 1.0 + pace * (isDrop * 0.4 + isBody * 0.045);
    float2 corner = input.Place.xy * size;
    float2 onScreen = axis * (corner.y * stretch) + float2(axis.y, -axis.x) * corner.x;

    float3 world = centre + CameraRight * onScreen.x + CameraUp * onScreen.y;
    output.Position = mul(mul(float4(world, 1.0), View), Projection);

    //Seen from the moment it is thrown until it has fallen back into the water or thinned away
    float through = saturate(age / flight);
    float begun = saturate(age * 14.0) * step(0.0, age);
    float above = saturate((risen + 0.35) * 2.0);
    float overRim = saturate((risen - RIM_HEIGHT) * 0.5);
    //A weak strike is a slap: most of its body is never thrown, and its drops are what is seen of it
    float thrown = step(frac(roll.z * 7.0 + roll.x), 0.75 + 1.5 * extent.y);
    float thin = isBody * thrown * (1.0 - smoothstep(0.8, 1.05, through))
        + isMist * (0.3 * overRim * (1.0 - smoothstep(0.45, 1.0, through)))
        + isDrop * saturate(dropSize / dropDrawn);
    float opacity = begun * above * thin * extent.z;

    //A quad nobody would see is folded to a point before it costs a pixel
    output.Position = opacity > 0.004 ? output.Position : float4(0.0, 0.0, -2.0, 1.0);

    //THE LIGHT, the whitecaps' own: the sky from all round, less of it on what faces the dark water, the sun where it falls,
    //and the sun coming through the thrown water towards a lens that looks into it
    float3 look = (centre - CameraPosition) / max(toEye, 1e-3);
    float against = pow(saturate(dot(look, SunDirection)), 4.0);
    float3 ambient = (ZenithColor + HorizonColor) * 0.5;
    output.Light = float4(FoamColor * ambient * FOAM_AMBIENT_GAIN, opacity);
    output.Sun = float4(FoamColor * SunColor * (CloudSunlight(centre, SunDirection) * (0.5 + 0.4 * against)),
        isMist * 0.3 + isBody * (lerp(-0.35, 1.15, through * through) + 0.25 * torn));

    //The mass's face: off the wall, round its two ends and over its top. Shaded by its own quads' roundness alone the mass
    //read as a heap of feathers
    float3 outward3 = float3(outward.x, 0.0, outward.y);
    float3 alongWall = float3(tangent.x, 0.0, tangent.y);
    float3 offset = CameraRight * onScreen.x + CameraUp * onScreen.y;
    float3 mass = outward3 * 0.7 + alongWall * along + float3(0.0, torn * 1.1 - 0.35, 0.0);
    output.Facing = float4(mass + offset * (0.45 / max(size, 1e-4)), kind);

    //And the sea's haze
    float haze = saturate(toEye / HorizonHazeDistance);
    output.Haze = float4(lerp(HorizonColor, dot(HorizonColor, LUMA), HAZE_DESATURATION), haze * haze);

    //One noise over the whole burst, read where the water was thrown from and not where it has got to: it rides up with the
    //mass, and two quads that overlap are torn along the same strands. Across the quad it runs with the screen, the way the wall
    //does: read along the wall itself it smeared into streaks wherever the lens looks along the wall
    output.Corner = float4(input.Place.xy,
        along * extent.x + (dot(CameraRight, alongWall) < 0.0 ? -onScreen.x : onScreen.x) + strike.w * 61.0,
        speed * 0.62 + onScreen.y * 0.75 + strike.w * 23.0 + roll.z * 0.8);

    return output;
}

float4 BreakerPS(BreakerVertexOutput input) : COLOR
{
    float2 corner = input.Corner.xy;
    float within = 1.0 - dot(corner, corner);

    //Torn: the burst's noise eats the quad from its rim, and the older the water the deeper it eats, so a puff breaks into
    //shreds instead of fading as a disc. Four octaves, each gone by the time a pixel holds one of its cells: the far rim is sixty
    //units from the play camera and the near side of the weather half under thirty
    float2 domain = input.Corner.zw * float2(1.1, 0.85);
    float footprint = length(fwidth(domain));
    float coarse = GradientNoise2(domain);
    float fine = GradientNoise2(domain * 2.3 + 17.3);
    float finer = GradientNoise2(domain * 5.3 + 5.1) * saturate(1.5 - footprint * 10.0);
    float finest = GradientNoise2(domain * 12.1 + 41.9) * saturate(1.5 - footprint * 23.0);
    float torn = coarse + 0.65 * fine + 0.5 * finer + 0.4 * finest;

    float isDrop = step(1.5, input.Facing.w);
    float isMist = step(input.Facing.w, 0.5);
    float mass = within * 1.15 + torn * 1.9 - input.Sun.a;
    float puff = smoothstep(0.0, lerp(0.45, 2.2, isMist), mass) * saturate(within * lerp(2.2, 1.0, isMist));
    float drop = smoothstep(0.0, 0.5, within);
    float alpha = lerp(puff, drop, isDrop) * input.Light.a;

    clip(alpha - 0.004);

    //Lit as the mass faces, roughened by the noise that tears it: the sky from above, the sun on its own side, the hollows
    //greyer. The sun comes through where the water is thin
    float3 facing = normalize(input.Facing.xyz + float3(fine + finest, coarse + finer, finer - coarse) * 1.3);
    float hollow = lerp(saturate(0.78 + 0.75 * torn), 1.0, isDrop);
    float3 colour = input.Light.rgb * (lerp(0.55, 1.05, saturate(0.5 + 0.5 * facing.y)) * hollow)
        + input.Sun.rgb * (pow(saturate(0.3 + 0.7 * dot(facing, SunDirection)), 1.5) * hollow * hollow);

    //Never brighter than a plume in full light is: a heap of these stacks to opaque, and past the glare's threshold (0.55) all of
    //it would glow
    colour *= min(1.0, BRIGHTEST / max(dot(colour, LUMA), 1e-4));
    colour = lerp(colour, input.Haze.rgb, input.Haze.w);

    return float4(colour * alpha, alpha);
}

//THE ROCK UNDER THE PLATFORM. The platform's foot stands half a unit under the sea's mean level and the swell heaves 2.6, so in
//every deep trough the far horizon showed between the stone and the water. It is drawn before the water, which is painted over it
//(the water writes no depth, so whatever is drawn after it shows through), and is seen only where the water is not

struct StackVertexInput
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
};

struct StackVertexOutput
{
    float4 Position : SV_POSITION;
    float3 World : TEXCOORD0;
    float3 Normal : TEXCOORD1;
};

//About the drum's own dark band at the waterline (ArenaIsland's dressing of the sea), linear
static const float3 STACK_ROCK = float3(0.010, 0.013, 0.009);

StackVertexOutput StackVS(StackVertexInput input)
{
    StackVertexOutput output;
    output.World = input.Position.xyz;
    output.Normal = input.Normal;
    output.Position = mul(mul(float4(input.Position.xyz, 1.0), View), Projection);
    return output;
}

float4 StackPS(StackVertexOutput input) : COLOR
{
    float pitted = GradientNoise3(input.World * 1.3) + 0.5 * GradientNoise3(input.World * 3.1);
    float3 normal = normalize(input.Normal + pitted * 0.35);
    float3 view = normalize(CameraPosition - input.World);

    //Wet: the sky stands in it at a grazing look
    float3 sky = lerp(HorizonColor, ZenithColor, saturate(0.5 + 0.5 * reflect(-view, normal).y));
    float fresnel = 0.03 + 0.5 * pow(1.0 - saturate(dot(normal, view)), 5.0);
    float3 ambient = (ZenithColor + HorizonColor) * (0.3 + 0.2 * normal.y);
    return float4(STACK_ROCK * ambient * (3.0 + 2.0 * pitted) + sky * (fresnel * 0.25), 1.0);
}

technique Breakers
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL BreakerVS();
        PixelShader = compile PS_SHADERMODEL BreakerPS();
    }
};

technique Stack
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL StackVS();
        PixelShader = compile PS_SHADERMODEL StackPS();
    }
};
