//Resolves the HDR scene target onto the back buffer. Three jobs in one full-screen pass:
//box-filters the supersampled image, maps the open-ended linear radiance the scene shader now writes
//down into the 0-1 the display can show, and encodes the result to sRGB.
//
//This pass is the only place the renderer leaves linear light. Everything drawn before it works in
//linear radiance, where adding two lights or averaging two samples means what it says; everything drawn
//after it (the text overlay, the aimer) is authored in display space and goes straight to the back
//buffer. All three executables build this file out of this directory and resolve their HDR targets
//through it (the editor leaves UnderwaterAmount at zero).

#include "ShaderTarget.fxh"

texture SceneTexture;
sampler2D SceneSampler = sampler_state
{
    Texture = <SceneTexture>;
    //Point sampling on purpose: the box filter below reads exact texel centers, so letting the hardware
    //interpolate would only blur the samples into each other before they are averaged.
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

//The same scene texture read BILINEARLY, for two cases. #298's probe: the target is SMALLER than the back
//buffer and the resolve is magnifying rather than averaging, where point sampling is nearest-neighbour,
//which measures the same and looks like nothing anyone would ship. And a factor of exactly TWO (#591), where
//one bilinear tap is the box filter itself - see SampleScene. A second sampler rather than a second
//technique: the pair of techniques would have to be duplicated whole for one filter state, and the branch
//that picks between them is on a uniform.
sampler2D SceneSamplerLinear = sampler_state
{
    Texture = <SceneTexture>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

//One texel of the HDR source, and how many source texels make up one output pixel along each axis
float2 SourceTexelSize;
int SupersampleFactor;
//The largest factor the Game and the Testbed set (both clamp to it), and so the GL loops' bound (COUNT_LOOP)
#define MAX_SUPERSAMPLE 4

//#298 PROBE: non-zero when the scene target is smaller than the back buffer, so the resolve magnifies.
//A uniform, so the branch below is non-divergent, and there is no gradient op inside it.
float MagnifyScene;

//Linear scale applied before the tonemap curve - the renderer's "shutter speed"
float Exposure;

//Quarter-resolution glare, added back before the tonemap curve so it blows the highlights out through
//the curve the way a real over-bright source does, rather than being pasted on top of a finished image
texture GlareTexture;
sampler2D GlareSampler = sampler_state
{
    Texture = <GlareTexture>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float GlareIntensity;

//Lateral chromatic aberration: the peak displacement of the red/blue channels at the frame CORNERS, in
//texcoord units (resolution-independent, the underwater blur's rule), zero disabling the effect and the
//whole branch with it. It grows with the SQUARE of the distance from the centre, so the middle of the
//frame - where the cluster and the gun live - stays perfectly registered and only the periphery fringes,
//which is what a real lens does and why the effect reads as "shot through glass" rather than "broken".
float ChromaticAberration;

//How many samples the spectrum is walked in below. THREE, which is what the three point samples this
//replaced already cost, so the fix is free: each tap is a full SampleScene, and measured on the sea from a
//fixed camera the resolve runs 1.50 ms at three taps, 1.60 at five and 1.69 at seven. Five and seven are not
//distinguishable from three by eye at the strength this ships at, so the extra 0.10 ms buys nothing.
//Must not go below three: the weights below are triangles centred on 0, 0.5 and 1, so a single tap lands on
//the green centre alone and the red and blue weights come out zero - which divides by zero and renders the
//whole frame green. Measured that way round by accident, which is how it is known.
#define ABERRATION_TAPS 3

//Film grain: a monochrome per-output-pixel modulation re-rolled every frame, applied AFTER the tonemap
//curve and before the sRGB encode - grain lives on the print, not in the light - and weighted by
//4*luma*(1-luma), which peaks in the mid-tones and falls to zero at both ends: blacks stay black (no
//lifted noise floor over the space scene's void) and highlights stay clean, which is where cheap grain
//gives itself away. Monochrome because film grain is silver halide, not three dyes disagreeing. Zero
//disables the effect and its branch.
float GrainStrength;
float GrainSeed;      //advanced per frame off the wall clock, so the grain never freezes
float2 OutputSize;    //back-buffer pixels: one grain per OUTPUT pixel, whatever the supersample factor

//THE DISPLAY-REFERRED LAYER (#929): pixels the scene pass wrote with a NEGATIVE alpha hold a colour that is already
//the picture - display-linear, authored the way a logo is - not light for the curve to map. The Game's 3D wordmark
//on High and Ultra is the one writer: its letters have to come out as the PNG logo's own colours, and through ACES a
//saturated channel at full brightness is infinite radiance; it is also the game's name and is spared the film grain
//and the lens's colour fringe, as the UI is. Nothing else in the scene pass writes a negative alpha (opaque writes
//land in 0..1, alpha blending keeps it there, additive blending only adds), so the sign is the mask; the
//multisample resolve and the supersample filter average it with the frame's positive alpha at the layer's edges,
//which turns the edge into a coverage ramp. Zero (every frame without the layer, and every other executable) skips
//the read altogether.
float DisplayReferred;

//THE TITLE'S VEIL (#1376): a soft shape of one colour mixed into the MAPPED frame, under the display-referred layer, so
//the Game's 3D title stands on a blurred hint of a backdrop rather than on whatever the scene has behind it. Written as the
//picture, as the title is (display-linear): a share of light mixed into a bright sky would vanish in the curve's
//shoulder, and the bright scenes are where the title needs it most. Its weight is TitleVeilColour.a times the shape's own
//(#1433), read from a small texture stretched over the rectangle TitleVeil.zw reaches either way of TitleVeil.xy (uv; zw is
//one over the reach). The texture holds the weight's square root, since the mix is in linear light and a step of 8 bits over
//black would show as bands; it is zero along its edge, which the clamp carries over the rest of the frame. The glare is
//laid over the veil as it is over the title (PictureUnderGlare): the veil replaces the scene's share of a pixel, not the
//light in front of it, so the sun's shafts cross it unweakened however strong it is. A zero strength (every frame without
//the title, and every other executable) skips it.
float4 TitleVeil;
float4 TitleVeilColour;

texture TitleVeilShape;
sampler2D TitleVeilSampler = sampler_state
{
    Texture = <TitleVeilShape>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

//Underwater tint. When the camera dips below the sea surface the whole frame is pulled into a blue-green
//murk so it reads as being submerged rather than showing the world unchanged with a water plane cutting
//through it. Applied in LINEAR light before the curve, as a cheap water column: the scene is absorbed
//towards a tint (red goes first, so it blues) and the water's own in-scattered glow is added, both ramped
//by UnderwaterAmount = how far under the surface the camera is (0 above water, 1 a few units down). There
//is no per-pixel depth here, so it is uniform over the frame - good enough, and it fades in smoothly as you
//dive. Zero in every scene but the sea, where the camera cannot get under the water.
float UnderwaterAmount;
float3 UnderwaterAbsorb;      //linear multiplier < 1: dims and shifts the scene blue-green
float3 UnderwaterInscatter;   //linear add: the ambient water glow, so the murk is never pure black

//Peak radius (in texcoord units, i.e. fraction of the frame) of the underwater peripheral blur, reached in
//the corners. Resolution-independent, so the blur looks the same at 720p and 4K.
static const float UNDERWATER_BLUR_RADIUS = 0.014;

//Where a lens's periphery starts to go soft: the texcoord-distance-from-centre multiplier whose saturate
//reaches 1 two thirds of the way to a corner. ONE figure on purpose, read by both peripheral falloffs -
//the underwater blur's and precise aim's defocus focus (#214) - because they are the same statement about
//the same lens; retune it and both move together.
static const float PERIPHERY_EDGE = 1.5;

//The defocus: a heavily blurred copy of this very scene, built by the pipeline out of the
//target this pass reads (PostProcessPipeline.DrawDefocus) at a quarter of the back buffer per axis. So it
//is the same light, and it is mixed in HERE - in linear radiance, before the curve - which is the whole
//reason a blurred firework stays a glowing orb: averaging tonemapped pixels would spread a spark's clipped
//white into the dark around it and give a grey smudge. The glare is added AFTER, so bright things go on
//blooming through a frame that has gone soft. Zero disables the effect and its branch.
float DefocusAmount;

//How much the defocus is bent into a LENS instead of a wash: 0 = the whole frame takes DefocusAmount
//alike (the result page and the pause, where nothing in the scene is being read), 1 = precise aim's
//periphery-only falloff (#214) - zero dead centre and growing with the square of the distance (the
//aberration's quadratic growth, saturated at PERIPHERY_EDGE's band like the underwater blur), because
//the centre of the frame is where the aimed cluster and its landing ghost live, and the ghost's
//display-pixel dissolve dither does not survive being averaged.
float DefocusFocus;
texture DefocusTexture;
sampler2D DefocusSampler = sampler_state
{
    Texture = <DefocusTexture>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

//The sharp foreground layer (#225): linear radiance in its own target, put there precisely so the
//defocus above cannot reach it — the result page presents the won cup over an arena that is melting
//into bokeh, and the cup is the thing being watched. It is composited AFTER the resolve, over the
//finished frame, by the ForegroundComposite technique at the foot of this file — the whole reason it
//is sampled HERE rather than left to the back buffer's own blend is the coverage: the layer's alpha
//is how much of it covers each pixel, and the box filter below has to average that coverage exactly
//as it averages the scene's colour, or a supersampled cup would grow a hard halo of its own edge.
//Point sampling for the same reason as the scene's own read: the filter walks exact texel centers.
texture ForegroundTexture;
sampler2D ForegroundSampler = sampler_state
{
    Texture = <ForegroundTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD0;
};

//The quad arrives already in clip space, so there is nothing to transform
VertexShaderOutput MainVS(float3 position : POSITION0, float2 texCoord : TEXCOORD0)
{
    VertexShaderOutput output;

    output.Position = float4(position, 1);
    output.TexCoord = texCoord;

    return output;
}

//Krzysztof Narkowicz's fit of the ACES filmic curve. A tonemap curve is what lets the scene hold
//detail in a bright sky and a dark corner at the same time: it compresses the highlights gently
//instead of letting everything above 1 clip flat to white, which is what a linear renderer without
//one does to every lit surface.
float3 ACESFilmic(float3 x)
{
    const float a = 2.51;
    const float b = 0.03;
    const float c = 2.43;
    const float d = 0.59;
    const float e = 0.14;

    return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
}

//Linear radiance to sRGB. The exact piecewise curve rather than a 1/2.2 power: the toe near black is
//where the difference shows, and a night scene lives there.
float3 LinearToSrgb(float3 c)
{
    c = max(c, 0);

    return lerp(c * 12.92, 1.055 * pow(c, 1.0 / 2.4) - 0.055, step(0.0031308, c));
}

//One grain: a sine-free hash of the output pixel's cell (Hoskins), branch-safe - no gradients.
float GrainHash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

//The grain, lifted out of MainPS whole when the foreground composite needed it too: grain lives on the
//PRINT, not in the light, so every pixel that leaves this file through the curve leaves through the
//grain as well - a composited layer with none would read as pasted onto the frame rather than in it.
float3 ApplyGrain(float3 mapped, float2 texCoord)
{
    [branch]
    if (GrainStrength > 0.0)
    {
        float2 cell = floor(texCoord * OutputSize);
        float grain = GrainHash(cell + frac(GrainSeed * float2(0.7013, 0.9127)) * 289.0) - 0.5;
        float luma = dot(mapped, float3(0.2126, 0.7152, 0.0722));

        mapped = saturate(mapped + grain * (GrainStrength * 4.0 * luma * (1.0 - luma)));
    }

    return mapped;
}

//Box filter over the block of source texels one output pixel covers. Offsets run from the block's first
//texel center to its last: for a factor of two that is the pixel center plus and minus half a texel, for
//a factor of one it collapses to a single tap at the center. tex2Dlod rather than tex2D so the aberration
//branch below may call it - there are no mips here, and a gradient instruction inside a branch is not
//allowed even when the branch is on a uniform.
//The box filter itself, split from SampleScene below so that one can choose and return once (#713): a [branch] around an
//early return in an inlined function is what fxc reports as X4000, "use of potentially uninitialized variable".
float3 SampleSceneBox(float2 uv)
{
    float3 color = 0;

    COUNT_LOOP(y, SupersampleFactor, MAX_SUPERSAMPLE)
    {
        COUNT_LOOP(x, SupersampleFactor, MAX_SUPERSAMPLE)
        {
            float2 offset = (float2(x, y) + 0.5 - SupersampleFactor * 0.5) * SourceTexelSize;
            color += tex2Dlod(SceneSampler, float4(uv + offset, 0, 0)).rgb;
        }
    }

    return color / (SupersampleFactor * SupersampleFactor);
}

float3 SampleScene(float2 uv)
{
    //#298 PROBE: magnifying, so one bilinear tap and no box filter — there is no block of source texels
    //under an output pixel to average, there is less than one.
    //
    //And at a factor of TWO (High and Ultra), one bilinear tap IS the box (#591): an output pixel's centre is
    //the corner its block's four texels share, so the filter weights each by exactly a quarter. Four point
    //taps became one - three for twelve under the aberration, whose shifted taps now slide smoothly between
    //texels instead of snapping to the nearest. Measured on the laptop's integrated Radeon (Testbed, meadow,
    //fixed camera, 1600x900, aberration on, the two alternated in one process): 0.74 ms cheaper of a 30.8 ms
    //frame, in 22 of 22 cycles; without the aberration and the grain the two agree to the pixel wherever
    //nothing moved between runs. The game in play at High resolves the motion blur's back-buffer-sized
    //output instead (factor 1), so what this buys is the menus, the pages over a level, and a level played
    //with motion blur off.
    float3 scene = 0;

    [branch]
    if (MagnifyScene > 0 || SupersampleFactor == 2) scene = tex2Dlod(SceneSamplerLinear, float4(uv, 0, 0)).rgb;
    else scene = SampleSceneBox(uv);

    return scene;
}

//The same box filter over the sharp foreground layer, returning the coverage in the alpha the scene's
//own read throws away. The layer rides PREMULTIPLIED alpha — an opaque shader write carries the pixel's
//full colour whatever partial coverage antialiasing leaves it, and averaging premultiplied samples is
//the one averaging that composites correctly afterwards — so the composite keeps the rgb as it stands.
float4 SampleForeground(float2 uv)
{
    float4 layer = 0;

    COUNT_LOOP(y, SupersampleFactor, MAX_SUPERSAMPLE)
    {
        COUNT_LOOP(x, SupersampleFactor, MAX_SUPERSAMPLE)
        {
            float2 offset = (float2(x, y) + 0.5 - SupersampleFactor * 0.5) * SourceTexelSize;
            layer += tex2Dlod(ForegroundSampler, float4(uv + offset, 0, 0));
        }
    }

    return layer / (SupersampleFactor * SupersampleFactor);
}

//The resolve's linear half - everything the frame gets before the curve - for one screen position. Lifted out of
//MainPS whole for #426: the crystal cup's refraction re-resolves the frame under the glass at bent coordinates, and
//a second copy of this would be two resolves that can disagree. Every texture read in it is tex2Dlod (the glare's
//was tex2D, and there are no mips on that target either), so the composite may call it inside a branch.
float3 ResolveLinear(float2 uv)
{
    float3 color;

    [branch]
    if (ChromaticAberration > 0.0)
    {
        //The red channel is sampled a touch OUTWARD of the pixel and the blue a touch inward - a lens
        //magnifies long wavelengths slightly more - along the direction from the frame centre, scaled by
        //the squared distance so the shift vanishes quadratically towards the middle and reaches
        //ChromaticAberration exactly at the corners: |fromCentre|*dot there is 1/(2*sqrt(2)), which the
        //2.828 undoes. Green anchors the geometry: the eye reads luminance mostly from green, so the
        //image never appears to move when the effect toggles.
        float2 fromCentre = uv - 0.5;
        float2 shift = fromCentre * dot(fromCentre, fromCentre) * (ChromaticAberration * 2.828);

        //SPECTRAL, rather than one point sample per channel. Sampling R, G and B at three fixed offsets does
        //not blur an edge into a fringe - it makes THREE DISPLACED COPIES of it, one per channel, and on a
        //line thinner than a pixel that is what the eye reads: three separate coloured lines. The island
        //cap's slab joints are the most regular field of such lines in this game and they read as a
        //flickering rainbow lattice because of it (#126). Four changes to the joint field itself moved that
        //artifact not at all; forcing this effect to zero removed it completely.
        //
        //A real lens disperses a CONTINUUM, so each channel is an integral across its own band rather than
        //one sample from a point. Walking the shift and weighting each tap into RGB by overlapping triangles
        //is that integral. At three taps it costs exactly what the three point samples cost, and it does two
        //things they did not: the red and blue lobes land at 2/3 of the shift instead of all of it, and
        //GREEN - which carries the luminance edge the eye actually reads - is averaged across the whole
        //span instead of being taken from the centre alone.
        float3 spectral = 0.0;
        float3 weightSum = 0.0;

        [unroll]
        for (int c = 0; c < ABERRATION_TAPS; c++)
        {
            //0 at the outward (red) end of the shift, 1 at the inward (blue) end.
            float f = (c + 0.5) / ABERRATION_TAPS;
            float3 weight = saturate(1.0 - abs(f - float3(0.0, 0.5, 1.0)) * 2.0);

            spectral += SampleScene(uv + shift * (1.0 - 2.0 * f)) * weight;
            weightSum += weight;
        }

        color = spectral / weightSum;
    }
    else
    {
        color = SampleScene(uv);
    }

    //Underwater peripheral blur: a diver's vision goes soft towards the edges. A cheap 8-tap spiral disc blur
    //whose radius and blend both grow from 0 at the frame centre out to the corners (edge*edge, so the centre
    //stays crisp), gated by UnderwaterAmount. The branch is on a uniform, so the whole frame takes the same
    //path (no divergence) and it costs nothing above water; tex2Dlod reads level 0 (there are no mips here).
    if (UnderwaterAmount > 0.0)
    {
        float edge = saturate(length(uv - 0.5) * PERIPHERY_EDGE);
        float blend = UnderwaterAmount * edge * edge;
        float radius = blend * UNDERWATER_BLUR_RADIUS;

        float3 disc = 0.0;
        [unroll]
        for (int t = 0; t < 8; t++)
        {
            float f = (t + 0.5) / 8.0;
            float ang = 2.3999632 * t;                    //golden angle -> an even spiral, no hexagonal ghosting
            float2 off = float2(cos(ang), sin(ang)) * (sqrt(f) * radius);
            disc += tex2Dlod(SceneSampler, float4(uv + off, 0, 0)).rgb;
        }

        color = lerp(color, disc * 0.125, blend);
    }

    //The defocus (see the uniforms), over the sharp frame. What GROWS with the effect is the blurred copy's
    //own radius; this is only how much of it shows, and the pipeline has it reach 1 early - so what the eye
    //follows from there is one image going soft rather than two images crossfading. Branch on a uniform, so
    //the whole frame takes the same path and an unblurred frame costs nothing; tex2Dlod for the reason above.
    [branch]
    if (DefocusAmount > 0.0)
    {
        //DefocusFocus (see its declaration) holds the centre of the frame in focus for precise aim; at 0
        //the lerp is the identity and the whole frame takes DefocusAmount, exactly as before #214
        float edge = saturate(length(uv - 0.5) * PERIPHERY_EDGE);
        float blend = DefocusAmount * lerp(1.0, edge * edge, DefocusFocus);

        color = lerp(color, tex2Dlod(DefocusSampler, float4(uv, 0, 0)).rgb, blend);
    }

    //Glare goes in here, in linear light and before the curve. Added after the curve it would look like
    //a decal; added here it pushes the pixels it lands on up the highlight roll-off, so a glaring ball
    //bleaches towards white through the same response as everything else.
    color += tex2Dlod(GlareSampler, float4(uv, 0, 0)).rgb * GlareIntensity;

    //Underwater murk (see the uniforms): absorb the scene towards the water tint and add its in-scattered
    //glow, ramped by how deep the camera is under the surface. In linear light, before the curve, so the
    //submerged scene rolls through the same highlight response as everything else. A no-op above water.
    color = lerp(color, color * UnderwaterAbsorb + UnderwaterInscatter, UnderwaterAmount);

    return color;
}

//The refraction layer (#426): a screen-uv shift per pixel where a presented piece of glass bends the eye, and in blue
//how edge-on that glass is. Drawn by InstancedRefraction in InstancedModel.fx into a target sized and sampled
//exactly like the foreground layer, so the two agree on every edge.
texture RefractionTexture;
sampler2D RefractionSampler = sampler_state
{
    Texture = <RefractionTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

//1 while the frame presents glass that bends light, 0 otherwise - a uniform, so the branch below is non-divergent
float RefractionEnabled;

//How far the three channels part along the bend: a crystal disperses, and a fringe of colour where the bend is
//strongest is most of what separates cut glass from a lens in the eye's reading of it
static const float REFRACTION_DISPERSION = 0.025;

//How dark the glass's own silhouette goes where it is seen edge-on - light meeting a steep inside surface is
//reflected back rather than let through, so real glass draws its outline dark against a bright background
static const float REFRACTION_EDGE_DARK = 0.55;

float4 SampleRefraction(float2 uv)
{
    float4 bend = 0;

    COUNT_LOOP(y, SupersampleFactor, MAX_SUPERSAMPLE)
    {
        COUNT_LOOP(x, SupersampleFactor, MAX_SUPERSAMPLE)
        {
            float2 offset = (float2(x, y) + 0.5 - SupersampleFactor * 0.5) * SourceTexelSize;
            bend += tex2Dlod(RefractionSampler, float4(uv + offset, 0, 0));
        }
    }

    return bend / (SupersampleFactor * SupersampleFactor);
}

//The scene's colour AND alpha at one screen position, filtered exactly as SampleScene filters the colour - for the
//display-referred layer, whose mask is the alpha (see DisplayReferred). Read only inside that layer's branch.
float4 SampleSceneWithAlpha(float2 uv)
{
    float4 scene = 0;

    [branch]
    if (MagnifyScene > 0 || SupersampleFactor == 2) scene = tex2Dlod(SceneSamplerLinear, float4(uv, 0, 0));
    else
    {
        COUNT_LOOP(y, SupersampleFactor, MAX_SUPERSAMPLE)
        {
            COUNT_LOOP(x, SupersampleFactor, MAX_SUPERSAMPLE)
            {
                float2 offset = (float2(x, y) + 0.5 - SupersampleFactor * 0.5) * SourceTexelSize;
                scene += tex2Dlod(SceneSampler, float4(uv + offset, 0, 0));
            }
        }

        scene /= SupersampleFactor * SupersampleFactor;
    }

    return scene;
}

//The glare over a colour that is the picture itself (the title's letters, the veil they stand on): mapped on its own and
//added, so a halo or a shaft of the sun crosses it as brightly as it crosses the scene beside it
float3 PictureUnderGlare(float3 picture, float2 uv)
{
    float3 glare = tex2Dlod(GlareSampler, float4(uv, 0, 0)).rgb * GlareIntensity;

    return saturate(picture + ACESFilmic(glare * Exposure));
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float3 color = ResolveLinear(input.TexCoord);

    //Averaging happens in linear light, before the curve: averaging tonemapped samples would average
    //display values, which is the same mistake as compositing in gamma space.
    float3 mapped = ACESFilmic(color * Exposure);

    //The title's veil (#1376, see TitleVeil), before the grain, which textures it as the rest of the frame
    [branch]
    if (TitleVeilColour.a > 0.0)
    {
        float2 d = (input.TexCoord - TitleVeil.xy) * TitleVeil.zw;
        float shape = tex2Dlod(TitleVeilSampler, float4(d * 0.5 + 0.5, 0, 0)).r;
        mapped = lerp(mapped, PictureUnderGlare(TitleVeilColour.rgb, input.TexCoord), TitleVeilColour.a * shape * shape);
    }

    //The grain, on the tonemapped value (see the uniforms). The seed's fraction shifts the hash lattice
    //to a fresh position every frame, which is what makes grain read as film rather than as a dirty pane.
    mapped = ApplyGrain(mapped, input.TexCoord);

    //The display-referred layer (#929, see DisplayReferred): where the alpha is negative the scene holds the picture
    //itself, read here un-fringed and laid over the mapped frame without the curve, the exposure or the grain. The
    //glare still lands on it, mapped on its own, so a halo round the layer crosses it as it crosses everything. The
    //mask is the alpha's negative half, so a pixel the layer only half covers (alpha 0) keeps the frame's own path.
    [branch]
    if (DisplayReferred > 0.0)
    {
        float4 layer = SampleSceneWithAlpha(input.TexCoord);
        float cover = saturate(-layer.a);

        [branch]
        if (cover > 0.0)
        {
            mapped = lerp(mapped, PictureUnderGlare(layer.rgb, input.TexCoord), cover);
        }
    }

    return float4(LinearToSrgb(mapped), 1);
}

//The sharp foreground layer's own exit from linear light (#225): the same exposure, the same ACES
//curve, the same grain and the same sRGB encode as the frame it lands on, so that all the move out of
//the HDR pass changed about the cup is that the defocus no longer takes it. The output alpha is the
//layer's own box-filtered coverage, and the pipeline draws this through premultiplied blending
//(One / InverseSourceAlpha): tonemapping a premultiplied edge and blending it by its coverage is the
//standard resolve, and it is why the edge stays as soft here as it was inside the HDR pass.
//
//Two things the resolve gives the frame are deliberately NOT here. The glare is not, because the layer
//already fed the bloom pyramid its own bright pass — its halo arrives under and around these pixels
//with the frame's, and adding it again would double it. And the underwater murk is not, because the
//layer exists to hold one presented object out of an effect that belongs to the whole frame; nothing
//the game presents through it ever stands in water.
float4 ForegroundCompositePS(VertexShaderOutput input) : COLOR
{
    float4 layer = SampleForeground(input.TexCoord);

    float3 mapped = ACESFilmic(layer.rgb * Exposure);
    mapped = ApplyGrain(mapped, input.TexCoord);

    float4 result = float4(LinearToSrgb(mapped), layer.a);

    //THE GLASS BENDS WHAT IS BEHIND IT (#426). Under glass that refracts, the frame the resolve already put on the
    //back buffer shows through undisplaced, and nothing can bend a target that is bound for writing - so the frame
    //is resolved again here, at the coordinates the glass sends the eye to, and laid under the layer in place of
    //the one beneath. Three resolves, one per channel along the bend, for the dispersion. Expensive where the glass
    //is and free everywhere else (the inner branch is on the pixel's own coverage), and the only glass that asks
    //for it is the crystal cup on a result page, where the owner ruled the frame time is there to spend.
    //
    //Premultiplied, as the layer is: the blend is One / InverseSourceAlpha, so to replace the undisplaced frame
    //with the bent one under a coverage m the source must carry the bent frame at weight (1 - layer.a) * m and
    //claim alpha layer.a + m - layer.a * m.
    [branch]
    if (RefractionEnabled > 0.0)
    {
        float4 bend = SampleRefraction(input.TexCoord);
        float coverage = saturate(bend.a);

        [branch]
        if (coverage > 0.002)
        {
            float2 shift = bend.xy / coverage * float2(-1.0, 1.0);
            float3 behind = float3(
                ResolveLinear(input.TexCoord + shift * (1.0 + REFRACTION_DISPERSION)).r,
                ResolveLinear(input.TexCoord + shift).g,
                ResolveLinear(input.TexCoord + shift * (1.0 - REFRACTION_DISPERSION)).b);

            float edge = saturate(bend.b / coverage);
            behind *= 1.0 - REFRACTION_EDGE_DARK * edge * edge * edge;

            float3 behindMapped = ApplyGrain(ACESFilmic(behind * Exposure), input.TexCoord);
            float weight = (1.0 - layer.a) * coverage;

            result.rgb += LinearToSrgb(behindMapped) * weight;
            result.a = layer.a + coverage - layer.a * coverage;
        }
    }

    return result;
}

technique Tonemap
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};

technique ForegroundComposite
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL ForegroundCompositePS();
    }
};

//THE GRAB (#541): the scene drawn so far, box-filtered down to the output's own resolution exactly as the resolve
//reads it, into the target a pane of glass then samples at bent coordinates (PostProcessPipeline.GrabScene). Linear
//radiance and nothing else of the resolve's - no glare, no curve: what the glass shows goes back into the scene, which
//is resolved whole afterwards.
float4 SceneGrabPS(VertexShaderOutput input) : COLOR
{
    return float4(SampleScene(input.TexCoord), 1);
}

technique SceneGrab
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL SceneGrabPS();
    }
};

//THE FAR GRAB (#1135): the copy the outback's heat shimmer reads (PostProcessPipeline.GrabSceneFar), the scene drawn so far
//through the resolve's own box, but PREMULTIPLIED BY THE FAR MARK. The shimmer's first pass (HorizonShimmer.fx, technique
//Mark) writes an alpha of 0 wherever its band passes the depth test, which is only beyond where the plain's last fade
//begins, and every other pixel the scene drew holds 1 (an opaque write is 1, and the premultiplied blend the scene draws
//under keeps it there). So each tap counts as far as it is marked: the copy's alpha is how much of the output pixel is far
//and its colour is the far samples' alone. A block of samples straddling a near silhouette lends the shimmer only its far
//share, and a near pixel lends nothing, which is what keeps a near formation's or the island's colour out of the strip.
//⚠ EVERY TAP IS A POINT TAP, weighed by its own mark (FarShare): the hardware's bilinear filter averages the colour and the
//mark first and cannot weigh the one by the other, so a near sample's colour would land in the far share. Two reads:
//  - the box (a scene target exactly the copy times the factor): SampleSceneBox's taps, one at a time, where SampleScene
//    takes one bilinear tap at a factor of two. The resolve's own box, so where nothing moves the shimmer writes every
//    sample back its block's average and the frame comes back as it was.
//  - any other target (MagnifyScene: #298's probe below native, #801's resolution row below the display's, whose
//    supersampled target is no whole multiple of the copy): the resolve's one bilinear tap built by hand from the four
//    texels round the pixel's centre, each weighed by its share of the filter and by its own mark. Near colour stays out
//    as on the box, but the strip is resampled once more than the frame round it, a little softer where nothing moves.
//A multisampled target never reaches this pass (SceneRenderer.DrawHorizonRefraction): leaving it resolves its samples,
//colour and mark averaged together, before any tap here could weigh them.
float4 FarShare(float4 scene)
{
    return float4(scene.rgb, 1.0) * saturate(1.0 - scene.a);
}

float4 SampleSceneFar(float2 uv)
{
    float4 far = 0;

    [branch]
    if (MagnifyScene > 0)
    {
        //The texel whose centre is the nearest under and left of the pixel's, and how far past it the pixel's centre lies:
        //the bilinear filter's own footprint and weights. Point taps at texel centres; the clamp at the target's edge is
        //the sampler's, as the hardware filter's is
        float2 texel = uv / SourceTexelSize - 0.5;
        float2 corner = floor(texel);
        float2 f = texel - corner;
        float2 first = (corner + 0.5) * SourceTexelSize;

        far = FarShare(tex2Dlod(SceneSampler, float4(first, 0, 0))) * ((1.0 - f.x) * (1.0 - f.y))
            + FarShare(tex2Dlod(SceneSampler, float4(first + float2(SourceTexelSize.x, 0.0), 0, 0))) * (f.x * (1.0 - f.y))
            + FarShare(tex2Dlod(SceneSampler, float4(first + float2(0.0, SourceTexelSize.y), 0, 0))) * ((1.0 - f.x) * f.y)
            + FarShare(tex2Dlod(SceneSampler, float4(first + SourceTexelSize, 0, 0))) * (f.x * f.y);
    }
    else
    {
        COUNT_LOOP(y, SupersampleFactor, MAX_SUPERSAMPLE)
        {
            COUNT_LOOP(x, SupersampleFactor, MAX_SUPERSAMPLE)
            {
                float2 offset = (float2(x, y) + 0.5 - SupersampleFactor * 0.5) * SourceTexelSize;
                far += FarShare(tex2Dlod(SceneSampler, float4(uv + offset, 0, 0)));
            }
        }

        far /= SupersampleFactor * SupersampleFactor;
    }

    return far;
}

float4 SceneGrabFarPS(VertexShaderOutput input) : COLOR
{
    return SampleSceneFar(input.TexCoord);
}

technique SceneGrabFar
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL SceneGrabFarPS();
    }
};
