//GamePi's SM 3.0 port of Prazsky.Shaders' Blast.fx (#789): a bomb going off (#389). The flash, the fireball and the
//sparks of every live blast are in one static vertex buffer and one draw, animated in the vertex shader off two small
//per-blast uniform arrays, compiled for OpenGL through vs_3_0/ps_3_0 and MojoShader. What changed, and why:
//  - POSITION0 on the vertex output, because SM 3.0 has no SV_POSITION, and a pixel input without it, because a
//    ps_3_0 shader may not read POSITION.
//  - The part is compared as a float. The blast's index is the one integer left, and it is used only to index the
//    per-blast arrays, which a vs_3_0 vertex shader does through its address register.
//  - The spark's streak direction divides by a clamped screen speed. vs_3_0 has no select instruction, so a ternary
//    can come out as a blend of both sides, and the unused side's 0/0 would put a NaN into the position.
//  - The pixel shader has one exit instead of three returns, so the display curve (PotatoOutput.fxh) is written
//    once. The flash and the spark profiles are cheap, so both are worked out and the part picks one; only the
//    fireball's noise sits behind a branch, so that flash and spark pixels do not pay for it.
//The motion, the palette, the radiances and the uniforms Blasts.cs fetches are the desktop's, plus PotatoOutput's
//Exposure.
//
//Three parts to a blast, told apart by the part index each vertex carries:
//  0  the FLASH    - one billboard at the centre, a white-hot core that swells and is gone in a sixth of a second
//  1  the FIREBALL - one billboard whose outline and body are torn by noise, burning from white through orange to a
//                    dull red and breaking up into rags as it cools
//  2  the SPARKS   - streaks thrown out of the centre and stalled by drag; Fireworks' streak, smaller and faster
//
//And a BLADE (#767), the desktop's second style: a power-up round's cut (the Cutter severing a storey), whose part 1 is
//the SLASH - one long streak along the storey it cut, level through the struck ball and square to the shot (the
//desktop's, figure for figure, its depth pulled towards the lens) - and whose flash and sparks are white-hot cooling to
//amber, the sparks thrown off the cut along it and towards the gun, part 3 the blade's extra half of them, which a bomb
//collapses. The style is a float weight here (0 or 1) where the desktop branches on a bool, for vs_3_0's reason above: a
//ternary may come out as both sides blended.
//
//And a PRISM (#1273), the desktop's third style: a rainbow ball's impact, a burst of rainbow plasma. Its part 1 is the
//PLASMA in the fireball's place (a body torn by noise, bright filaments winding through it, its hue turning with the
//angle, the distance and the time) and its sparks are motes thrown every way, each its own hue, lighter than fragments;
//part 3 is its extra half of them. A second 0/1 weight beside the blade's; never both.
//
//Drawn with BlendState.Additive, depth-read and writing no depth. The radiances are driven well over 1 so the
//desktop's glare would bloom the flash; Potato has no glare, so here they only buy the curve's white-hot core.

#include "PotatoOutput.fxh"

#define MAX_BLASTS 8

float4x4 View;
float4x4 Projection;
float3 CameraPosition;
float3 CameraRight;   //view basis, handed over rather than derived: the billboards face the lens squarely
float3 CameraUp;

//Per blast, indexed by the blast number carried on the vertex. MAX_BLASTS must match Blasts.MAX_BLASTS.
//  BlastCentre.xyz  where the bomb's body was when it went off, world space
//  BlastCentre.w    its AGE in seconds - the C# side never sends a negative one (a chain link still waiting is sent
//                   as a dead slot instead), so zero is the instant it went off
//  BlastShape.x     size 0..1, from how much the blast took
//  BlastShape.y     1 for a live slot, 0 for a dead one - which collapses all its quads and costs no pixels
//  BlastShape.z     the style: 0 a bomb, 1 a blade (#767)
//  BlastShape.w     a blade's half-length in world units
//  BlastAxis.xyz    a blade's line: level, unit, square to the shot, cross(up, it) pointing back at the gun
//  BlastAxis.w      where the slash's middle is along that line from the struck ball's centre
//
//ONE array here, where the desktop's Blast.fx has three (#789's review): BlastData[blast * 3] is the centre,
//BlastData[blast * 3 + 1] the shape and BlastData[blast * 3 + 2] the axis (Blasts.cs fills it when the effect has this
//parameter). With two dynamically indexed arrays, mgfxc's layout of the uniform block and MojoShader's GLSL disagree
//about which is where - they were seen swapped, so every blast froze at full white in the wrong place. See Fireworks.fx;
//compile.ps1 refuses two.
float4 BlastData[MAX_BLASTS * 3];

//The three lifetimes. The C# side frees a slot at BlastSlots.LIFE_SECONDS, which has to cover the longest-lived part
//below (a spark at the top of its jitter, SPARK_SECONDS * 1.45) or it would be cut off mid-fade.
static const float FLASH_SECONDS = 0.16;
static const float FIRE_SECONDS = 0.5;
static const float SPARK_SECONDS = 0.6;

//Drag on a spark, per second, and gravity. The drag is far harder than a firework's: these are fragments leaving a
//cluster, and they have to stall inside a couple of blast radii or they read as tracer fire.
static const float SPARK_DRAG = 4.6;
static const float GRAVITY = 9.81;

//How fast the fireball's hot gas climbs, world units a second: enough that the rags drift up off the hole as they
//cool rather than hanging where they burnt.
static const float FIRE_RISE = 1.4;

//The palette, from white heat through fire to embers. Hues normalised to a peak of 1 and driven by the radiance
//constants below: a saturated orange at these levels only clips its red channel and reads as a flat coloured disc.
static const float3 HOT = float3(1.0, 0.93, 0.80);
static const float3 FIRE = float3(1.0, 0.42, 0.10);
static const float3 EMBER = float3(0.9, 0.16, 0.04);

static const float FLASH_RADIANCE = 12.0;
static const float FIRE_RADIANCE = 4.5;
static const float SPARK_RADIANCE = 5.0;

//World half-size of a spark at full brightness, and world units of streak per world unit per second of screen speed
static const float SPARK_SIZE = 0.08;
static const float SPARK_STRETCH = 0.035;

//THE BLADE (#767): the desktop's figures (a test holds the lifetimes to CutBeats')
static const float3 BLADE_HOT = float3(1.0, 0.96, 0.88);
static const float3 BLADE_EMBER = float3(1.0, 0.55, 0.22);
static const float BLADE_FLASH_SCALE = 0.9;
static const float BLADE_FLASH_SECONDS = 0.3;
static const float SLASH_SECONDS = 1.8;
static const float SLASH_GROW_RATE = 25.0;
static const float SLASH_HALF_THICK = 1.5;
static const float SLASH_RADIANCE = 16.0;
static const float SLASH_PULL = 0.7;
static const float SLASH_PULL_SHARE = 0.5;
static const float SLASH_PULL_MOST = 4.0;
static const float BLADE_SPARK_ALONG = 1.0;
static const float BLADE_SPARK_TOWARDS = 0.85;
static const float BLADE_SPARK_FLATTEN = 0.3;
static const float BLADE_SPARK_RISE = 0.12;
static const float BLADE_SPARK_REACH = 0.85;
static const float BLADE_SPARK_DRAG = 2.4;
static const float BLADE_SPARK_SECONDS = 1.25;
static const float BLADE_SPARK_RUN = 0.1;
static const float BLADE_SPARK_BOOST = 2.0;
static const float BLADE_SPARK_GROW = 2.2;

//THE PRISM (#1273): the desktop's figures (a test holds the lifetimes to PrismBeats'). Its radiances are a little over
//1 where a bomb's and a blade's are 5 to 16: the desktop's are held there by its tonemap's shoulder, which whitens a hue,
//and PotatoOutput's display curve whitens one the same way.
static const float PRISM_FLASH_SECONDS = 0.28;
static const float PRISM_PLASMA_SECONDS = 1.1;
static const float PRISM_SPARK_SECONDS = 0.95;
static const float PRISM_FLASH_SCALE = 0.8;
static const float PRISM_FLASH_GAIN = 0.18;
static const float PRISM_PLASMA_RADIUS = 4.2;
static const float PRISM_PLASMA_BLOOM_RATE = 6.0;
static const float PRISM_PLASMA_RADIANCE = 2.0;
static const float PRISM_WHITEN = 0.08;
static const float PRISM_RAYS = 9.0;
static const float PRISM_BANDS = 1.15;
static const float PRISM_HOLLOW = 0.3;
static const float PRISM_PLASMA_RAMP = 5.0;
static const float PRISM_SPARK_DRAG = 3.0;
static const float PRISM_SPARK_GRAVITY = 0.25;
static const float PRISM_SPARK_BOOST = 0.44;
static const float PRISM_SPARK_GROW = 2.8;
static const float PRISM_SPARK_RAMP = 8.0;

//A fully saturated hue round the wheel, 0..1 and wrapping (the desktop's)
float3 Spectrum(float h)
{
    return saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
}

struct BlastVertexInput
{
    //(blast index, part 0/1/2/3, corner x in {-1,1}, corner y in {-1,1})
    float4 Slot : TEXCOORD0;
    //(direction xyz on the unit sphere, speed 0..1) - read by the sparks only
    float4 Spark : TEXCOORD1;
    //(life jitter, size jitter, heat jitter, where along a blade's slash -1..1)
    float4 Random : TEXCOORD2;
};

struct BlastVertexOutput
{
    float4 Position : POSITION0;
    float3 Corner : TEXCOORD0;   //xy -1..1 across the billboard, z what the pixel draws - constant across a quad:
                                 //0 a flash, 1 a fireball, 2 a spark, 3 a slash, 4 a prism's plasma
    float3 Tint : TEXCOORD1;     //linear radiance at this part's brightness (the flash and the sparks)
    float2 Fire : TEXCOORD2;     //the fireball's, the slash's and the plasma's own: x how far through its life 0..1,
                                 //y a per-blast seed
};

//What the pixel shader reads: the vertex output without its position
struct BlastPixelInput
{
    //Under DirectX the position the vertex output begins with (PotatoProfile.fxh, #808); nothing under OpenGL
    POTATO_PIXEL_HEAD
    float3 Corner : TEXCOORD0;
    float3 Tint : TEXCOORD1;
    float2 Fire : TEXCOORD2;
};

//A degenerate quad behind the far plane: discarded before rasterization, so a dead slot or a spent part costs the
//vertex work and not one pixel.
BlastVertexOutput Collapsed()
{
    BlastVertexOutput output;
    output.Position = float4(0.0, 0.0, 2.0, 1.0);
    output.Corner = float3(0.0, 0.0, 0.0);
    output.Tint = float3(0.0, 0.0, 0.0);
    output.Fire = float2(0.0, 0.0);
    return output;
}

BlastVertexOutput BlastVS(BlastVertexInput input)
{
    //The slot's blast number, rounded, used only as the arrays' index (see the header)
    int blast = (int)(input.Slot.x + 0.5);
    float part = input.Slot.y;

    float4 centre = BlastData[blast * 3];
    float4 shape = BlastData[blast * 3 + 1];
    float4 axis = BlastData[blast * 3 + 2];

    float age = centre.w;

    if (shape.y <= 0.0 || age < 0.0) return Collapsed();

    //The blast's own scale: a bomb that took next to nothing still goes off plainly, one that took a full sphere
    //goes off at not quite twice the size.
    float scale = 0.55 + 0.45 * shape.x;

    //A blade's impact (#767) or a prism's (#1273), as 0/1 weights (see the header): the style is 0, 1 or 2
    float prism = step(1.5, shape.z);
    float blade = step(0.5, shape.z) * (1.0 - prism);

    //What the pixel shader draws this quad as: its part, a spark for part 3, and 4 for a prism's plasma (set below)
    float pixelPart = min(part, 2.0);

    float2 corner = input.Slot.zw;
    float2 along = float2(1.0, 0.0);
    //Every path that is drawn sets these, but fxc may flatten the branches below, and a flattened path must not read a
    //value nothing wrote
    float halfAlong = 0.0;
    float halfAcross = 0.0;
    float3 position = centre.xyz;
    float3 radiance = float3(0.0, 0.0, 0.0);
    float2 fire = float2(0.0, blast * 7.31);

    //A bomb has no part 3: those are the blade's and the prism's extra sparks
    if (part > 2.5 && blade + prism < 0.5) return Collapsed();

    if (part < 0.5)
    {
        float flashSeconds = lerp(lerp(FLASH_SECONDS, BLADE_FLASH_SECONDS, blade), PRISM_FLASH_SECONDS, prism);
        if (age > flashSeconds) return Collapsed();

        float fade = 1.0 - age / flashSeconds;
        fade = fade * fade * fade;

        //Swells almost at once and stops: most of its size is there on the first frame, which is what a flash is.
        float radius = scale * lerp(1.0, 3.0, 1.0 - exp(-age * 25.0))
            * lerp(lerp(1.0, BLADE_FLASH_SCALE, blade), PRISM_FLASH_SCALE, prism);

        //PULLED TOWARDS THE LENS by its own radius. A billboard left at the centre is cut by the balls round the rim
        //of the hole the blast has just opened, along hard flat lines that read as a sprite rather than as light.
        //In front of the hole it is only ever hidden by what is genuinely nearer the camera than the blast.
        position = centre.xyz + normalize(CameraPosition - centre.xyz) * radius;

        //A prism's is white, with a hue of the spectrum in its last light (the desktop's)
        float3 prismFlash = lerp(Spectrum(fire.y * 0.137 + age * 3.0), float3(1.0, 1.0, 1.0), fade * fade) * PRISM_FLASH_GAIN;

        radiance = lerp(lerp(lerp(FIRE, HOT, fade), lerp(BLADE_EMBER, BLADE_HOT, fade), blade), prismFlash, prism) * (FLASH_RADIANCE * fade);
        halfAlong = radius;
        halfAcross = radius;
    }
    else if (part < 1.5 && blade > 0.5)
    {
        //THE SLASH (#767): along the storey the blade cut, level through the struck ball and square to the shot (see the
        //desktop's), shooting out from the struck ball to both its ends, its ribbon facing the lens about the line. The
        //direction across is divided by a clamped length and the screen's up blended in by a weight rather than selected,
        //so a lens straight along the line never puts a NaN into the position.
        if (age > SLASH_SECONDS) return Collapsed();

        float reach = 0.12 + 0.88 * (1.0 - exp(-age * SLASH_GROW_RATE));
        float3 onLine = centre.xyz + axis.xyz * (lerp(axis.w - shape.w, axis.w + shape.w, corner.x * 0.5 + 0.5) * reach);

        float3 toLens = normalize(CameraPosition - onLine);
        float3 acrossLine = cross(toLens, axis.xyz);
        float acrossLength = length(acrossLine);
        float3 thickAxis = lerp(CameraUp, acrossLine / max(acrossLength, 1e-3), step(1e-3, acrossLength));

        float halfThick = SLASH_HALF_THICK * scale * lerp(1.0, 0.35, saturate(age / SLASH_SECONDS));
        float3 onSlash = onLine + thickAxis * (corner.y * halfThick);

        //Drawn where it is, depth-tested where it would be pulled towards the lens (see the desktop's SLASH_PULL)
        float lensDistance = max(length(CameraPosition - onSlash), 1e-3);
        float pull = min(min(SLASH_PULL + SLASH_PULL_SHARE * shape.w, SLASH_PULL_MOST), 0.5 * lensDistance);
        float4 drawn = mul(mul(float4(onSlash, 1.0), View), Projection);
        float4 pulled = mul(mul(float4(onSlash + (CameraPosition - onSlash) * (pull / lensDistance), 1.0), View), Projection);
        drawn.z = pulled.z / pulled.w * drawn.w;

        BlastVertexOutput slash;
        slash.Position = drawn;
        slash.Corner = float3(corner, 3.0);
        slash.Tint = float3(0.0, 0.0, 0.0);
        slash.Fire = float2(age / SLASH_SECONDS, blast * 7.31);
        return slash;
    }
    else if (part < 1.5 && prism > 0.5)
    {
        //THE PLASMA (#1273): in the fireball's place, blooming out fast and hanging where the ball landed (no rise),
        //pulled towards the lens by its whole radius, as the flash is (the desktop's)
        if (age > PRISM_PLASMA_SECONDS) return Collapsed();

        float radius = scale * lerp(0.9, PRISM_PLASMA_RADIUS, 1.0 - exp(-age * PRISM_PLASMA_BLOOM_RATE));

        position = centre.xyz + normalize(CameraPosition - centre.xyz) * radius;

        fire.x = age / PRISM_PLASMA_SECONDS;
        halfAlong = radius;
        halfAcross = radius;
        pixelPart = 4.0;
    }
    else if (part < 1.5)
    {
        if (age > FIRE_SECONDS) return Collapsed();

        //Billows out fast and then hangs, climbing a little as it burns out.
        float radius = scale * lerp(0.7, 2.4, 1.0 - exp(-age * 7.0));

        //Pulled forward by half its radius, not all of it: a little of the fireball going behind the rim is what
        //sits it IN the cluster rather than on the glass of the lens.
        position = centre.xyz + normalize(CameraPosition - centre.xyz) * (radius * 0.5);
        position.y += FIRE_RISE * age;

        fire.x = age / FIRE_SECONDS;
        halfAlong = radius;
        halfAcross = radius;
    }
    else
    {
        float life = lerp(lerp(SPARK_SECONDS, BLADE_SPARK_SECONDS, blade), PRISM_SPARK_SECONDS, prism) * (0.55 + 0.9 * input.Random.x);

        //A blade's spark comes off the slash where Random.w puts it, once the slash has shot out that far (the desktop's)
        float place = input.Random.w * blade;
        float3 origin = centre.xyz + axis.xyz * ((axis.w + place * shape.w) * BLADE_SPARK_REACH * blade);
        age -= abs(place) * BLADE_SPARK_RUN;
        if (age < 0.0 || age > life) return Collapsed();

        float u = age / life;

        //A blade's spray is a grinder's (#767): along the cut and towards the gun, flat, lifted a little, thrown harder,
        //with less drag
        float3 towards = cross(float3(0.0, 1.0, 0.0), axis.xyz);
        float3 grinder = normalize(axis.xyz * (input.Spark.x * BLADE_SPARK_ALONG) + towards * (abs(input.Spark.z) * BLADE_SPARK_TOWARDS)
            + float3(0.0, input.Spark.y * BLADE_SPARK_FLATTEN + BLADE_SPARK_RISE, 0.0));
        float3 direction = lerp(input.Spark.xyz, grinder, blade);
        float drag = lerp(lerp(SPARK_DRAG, BLADE_SPARK_DRAG, blade), PRISM_SPARK_DRAG, prism);

        //A prism's motes are light: they fall at a quarter of what a fragment does
        float gravity = GRAVITY * lerp(1.0, PRISM_SPARK_GRAVITY, prism);

        //Exponential drag in closed form, so a spark's path and its VELOCITY - which the streak needs - are a pure
        //function of its age, which is what lets the buffer be static.
        float speed = scale * lerp(lerp(7.0 + 13.0 * input.Spark.w, 9.0 + 15.0 * input.Spark.w, blade), 6.0 + 10.0 * input.Spark.w, prism);
        float decay = exp(-drag * age);

        position = origin + direction * (speed * (1.0 - decay) / drag);
        position.y -= 0.5 * gravity * age * age;

        float3 velocity = direction * (speed * decay);
        velocity.y -= gravity * age;

        //Through fire to a dull ember as it dies, and only the hottest few are white: a spray of white streaks reads
        //as glitter rather than as something burning. A blade's are hot metal, white-hot cooling to amber.
        float fade = (1.0 - u) * (1.0 - u);
        float heat = saturate(fade * (0.9 + 0.5 * input.Random.z) - 0.35);

        //A blade's spark holds its light most of the way and goes at the end (the desktop's), its colour still cooling;
        //a prism's mote holds its light the same way
        float shine = lerp(fade, 1.0 - u * u, saturate(blade + prism));

        //A prism's mote keeps one hue of the spectrum all its life, whitened a little (the desktop's)
        float3 moteHue = lerp(Spectrum(input.Random.z + fire.y * 0.137), float3(1.0, 1.0, 1.0), saturate(PRISM_WHITEN + heat * 0.3));

        radiance = lerp(lerp(lerp(EMBER, lerp(FIRE, HOT, heat), saturate(fade * 1.5)), lerp(BLADE_EMBER, BLADE_HOT, saturate(heat * 1.4)), blade),
                moteHue, prism)
            * (SPARK_RADIANCE * lerp(lerp(1.0, BLADE_SPARK_BOOST, blade), PRISM_SPARK_BOOST, prism) * shine)
            //A prism's mote lights up as it leaves the one point they are all born at (the desktop's PRISM_SPARK_RAMP)
            * lerp(1.0, saturate(age * PRISM_SPARK_RAMP), prism);

        float size = SPARK_SIZE * scale * (0.7 + 0.6 * input.Random.y) * (0.5 + 0.5 * shine)
            * lerp(lerp(1.0, BLADE_SPARK_GROW, blade), PRISM_SPARK_GROW, prism);

        //Stretched along its own screen-projected motion: a fragment crossing the frame faster than a shutter
        //resolves is a line, and lines radiating from a point read as something blowing apart. A spark coming
        //straight at the lens has no screen motion and stays a round dot. The divisor is clamped although the
        //select guards it (see the header).
        float2 screenVelocity = float2(dot(velocity, CameraRight), dot(velocity, CameraUp));
        float screenSpeed = length(screenVelocity);

        along = screenSpeed > 1e-4 ? screenVelocity / max(screenSpeed, 1e-4) : float2(1.0, 0.0);
        halfAlong = size + screenSpeed * SPARK_STRETCH;
        halfAcross = size;
    }

    float2 across = float2(-along.y, along.x);
    float2 offset = along * (corner.x * halfAlong) + across * (corner.y * halfAcross);
    position += CameraRight * offset.x + CameraUp * offset.y;

    BlastVertexOutput output;
    output.Position = mul(mul(float4(position, 1.0), View), Projection);
    //Part 3 is a spark like part 2 (the slash returned above with its own 3), and a prism's part 1 is its plasma
    output.Corner = float3(corner, pixelPart);
    output.Tint = radiance;
    output.Fire = fire;

    return output;
}

//Cheap value noise for the fireball's outline and body. No gradient ops anywhere in it, so it is safe inside the
//branch below.
float Hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ValueNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);

    float a = Hash(cell);
    float b = Hash(cell + float2(1.0, 0.0));
    float c = Hash(cell + float2(0.0, 1.0));
    float d = Hash(cell + float2(1.0, 1.0));

    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float4 BlastPS(BlastPixelInput input) : COLOR
{
    float2 corner = input.Corner.xy;
    float r2 = dot(corner, corner);
    float part = input.Corner.z;

    //THE FLASH: a gaussian, so it is a hot core inside a wide glow rather than a disc with an edge, and cut to nothing
    //at the quad's rim so no square is ever seen.
    float flash = exp(-r2 * 4.0) * saturate(1.0 - r2);

    //A SPARK: Fireworks' profile - a small hot core in a wide halo, stretched into a streak by the quad, and brightest
    //at its leading end so it reads as a comet and not as a stick.
    float spark = saturate(1.0 - r2);
    spark *= spark;
    spark *= 0.45 + 0.55 * saturate(corner.x * 0.5 + 0.5);

    //The flash and the sparks carry their radiance in Tint; the fireball's is made per pixel below
    float3 radiance = input.Tint;
    float a = part < 0.5 ? flash : spark;

    //THE FIREBALL. Three octaves of noise, the middle one churning with the cooling, decide both how far out the body
    //reaches at each angle (so the outline is torn rather than round) and where it has burnt through: as it cools the
    //threshold climbs, the thin parts go first and what is left is rags. Branched on the part, which is constant
    //across a quad, so the branch never diverges inside one.
    [branch]
    if (abs(part - 1.0) < 0.5)
    {
        float cool = input.Fire.x;
        float seed = input.Fire.y;

        float billow = 0.55 * ValueNoise(corner * 2.6 + seed)
                     + 0.30 * ValueNoise(corner * 5.5 - seed * 1.7 + cool * 2.5)
                     + 0.15 * ValueNoise(corner * 11.0 + seed * 3.1);

        float r = sqrt(r2);
        float body = saturate(1.0 - r / (0.45 + 0.55 * billow));

        float intact = saturate((billow - cool * 0.75) * 4.0);
        float falloff = pow(body, 0.7) * intact;

        //Hot in the thick of it and at the start; the edges and the end are fire and then embers.
        float heat = (1.0 - cool) * (0.55 + 0.45 * body);
        float3 colour = lerp(EMBER, lerp(FIRE, HOT, saturate(heat * 1.6 - 0.7)), saturate(heat * 2.2));

        //X3571 left on purpose (#713): cool is the fireball's age over its life, 0..1 from the CPU, so 1 - cool is not
        //negative. A cool over 1 would be the CPU's fault and would surface as a NaN here.
        float strength = FIRE_RADIANCE * pow(1.0 - cool, 1.5);

        radiance = colour * strength;
        a = falloff;
    }

    //THE SLASH (#767): a thin white-hot core in a soft glow, tapered to points, torn along its length as it cools (see
    //the desktop's). Branched like the fireball, on the part, constant across a quad.
    [branch]
    if (part > 2.5 && part < 3.5)
    {
        float cool = input.Fire.x;
        float seed = input.Fire.y;
        float x = corner.x;
        float y = corner.y;

        float taper = saturate(1.0 - x * x);
        taper = sqrt(taper) * taper;

        float torn = 0.65 * ValueNoise(float2(x * 7.0 + seed, seed * 0.37))
                   + 0.35 * ValueNoise(float2(x * 19.0 - seed * 1.3, seed * 2.1));
        float intact = saturate((torn - cool * 0.95 + 0.25) * 4.0);

        float core = exp(-y * y * 16.0);
        float glow = exp(-y * y * 3.0) * saturate(1.0 - y * y);

        float heat = 1.0 - cool;
        radiance = lerp(BLADE_EMBER, BLADE_HOT, saturate(heat * 1.6 - 0.3)) * (SLASH_RADIANCE * saturate(1.0 - cool));
        a = saturate((core + 0.4 * glow) * taper * intact);
    }

    //THE PLASMA (#1273): a starburst of the spectrum, broad rays out of the impact with each angle its own hue, bright
    //filaments winding through and across them, its outline torn by noise and tearing into rags of colour as it thins
    //(see the desktop's). Branched like the other two, on the part.
    [branch]
    if (part > 3.5)
    {
        float cool = input.Fire.x;
        float seed = input.Fire.y;
        float r = sqrt(r2);

        //(The small offsets keep atan2 off (0, 0), the quad's exact centre, where it has no answer)
        float angle = atan2(corner.y + 1.0e-6, corner.x + 1.7e-6);

        float billow = 0.6 * ValueNoise(corner * 2.2 + seed)
                     + 0.4 * ValueNoise(corner * 5.0 - seed * 1.7 + cool * 2.0);

        float body = saturate(1.0 - r / (0.5 + 0.5 * billow));

        float winding = ValueNoise(corner * 3.0 + float2(seed, -seed) + cool * float2(1.3, -0.9));
        float fine = ValueNoise(corner * 7.0 - seed * 2.3 - cool * float2(0.8, 2.0));
        float ridge = 1.0 - abs(2.0 * winding - 1.0);
        float fineRidge = 1.0 - abs(2.0 * fine - 1.0);
        ridge *= ridge * ridge;
        fineRidge *= fineRidge;
        fineRidge *= fineRidge;
        float filaments = max(ridge, 0.7 * fineRidge);

        float broad = 0.5 + 0.5 * cos(angle * PRISM_RAYS + seed + winding * 2.5);
        float thin = 0.5 + 0.5 * cos(angle * (PRISM_RAYS * 2.6) - seed * 2.0 + fine * 3.0);
        broad *= broad;
        thin *= thin * thin;
        float rays = max(broad, 0.6 * thin);

        //The hue runs out from the impact in bands, twisted by the angle and a noise, and the heart is hollow, more so
        //as it ages (the desktop's)
        float hue = r * PRISM_BANDS - cool * 0.8 + angle / 6.2831853 * 0.35 + winding * 0.25 + seed * 0.137;
        float hollow = smoothstep(0.0, PRISM_HOLLOW, r - PRISM_HOLLOW * cool);

        float white = saturate(PRISM_WHITEN + 0.3 * filaments * filaments * (1.0 - cool));
        float intact = saturate((billow - cool * 0.8 + 0.1) * 4.0) * hollow;
        float left = saturate(1.0 - cool);

        //It comes up over its first fifth, under the flash (the desktop's PRISM_PLASMA_RAMP)
        radiance = lerp(Spectrum(hue), float3(1.0, 1.0, 1.0), white)
            * (PRISM_PLASMA_RADIANCE * left * sqrt(left) * saturate(cool * PRISM_PLASMA_RAMP));

        //The desktop adds this part's radiance times its falloff ONCE (it does not fold the falloff into the colour as
        //the fireball does), and the output below squares a, so a is the falloff's root here
        a = sqrt(saturate(pow(body, 0.6) * (0.2 + 0.8 * max(rays, filaments))) * intact);
    }

    //No clip anywhere: additive blending makes a dark pixel free, so every part fades to nothing smoothly.
    //
    //THE OUTPUT. The desktop's Additive state (SourceAlpha/One) adds radiance * a * a for every part, so that is the
    //light that goes through the curve, and alpha 1 makes the same state add it unchanged. ShotTrail.fx's port explains
    //why the curve takes the light this pixel adds and not the colour alone.
    return float4(ToDisplay(radiance * (a * a)), 1.0);
}

technique Blast
{
    pass P0
    {
        VertexShader = compile POTATO_VS BlastVS();
        PixelShader = compile POTATO_PS BlastPS();
    }
};
